using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

/// <summary>What kind of truth about a foe was read (<see cref="TruthProbe"/>).</summary>
public enum TruthKind
{
    HitPoints,
    ArmorClass,
    Save,
    Class,
    Feat,
    Attack,
    Defense,
    /// <summary>A distance measured to the foe's true place.</summary>
    Place,
    /// <summary>A question to the knowledge provider that names no observer, which is answered with the truth.</summary>
    NoObserver
}

/// <summary>
/// The truth probe (batch 17 step 13b, docs/designs/fair_sight_batch17.md "Nets", 2): it reports which AI code reads a
/// foe's true hit points, armor class, saves, class, feats, attack bonuses, defenses or distance while a creature decides,
/// instead of asking KnowledgeService as that creature. The scenario harness turns it on with <c>probe=on</c>, and it
/// writes truth-probe.tsv, one line for each place in the code: the work list of the plan's steps 17 to 21.
/// <para>How it works. The getters of CharacterStats and the two distance helpers call <see cref="Read(CharacterStats, TruthKind)"/>
/// while <see cref="On"/> is set. A read counts when a decision is open (an AiDecisionTimer scope, whose actor is the one
/// that decides) and the creature read is its enemy (TeamUtility.IsEnemy). The read is then charged to the innermost line
/// of AI code on the call stack (<see cref="Classify"/>), with the function that this line called as its "via": a getter for
/// a direct read, a rules function for one that reads the truth on the AI's behalf. A read inside the provider
/// (KnowledgeService, SubjectNumbers) is an answered question and only counted. A choice in a rules partial (the plan's F4)
/// has no AI file on its stack: its read is charged to the innermost line of the file that opened the decision (AiDecision).</para>
/// <para>What it does not see: a choice that opens no decision, a plain field (spell
/// resistance, the grid square, the feat set) and conditions. The lint's counted tables (OmniscienceLintTests) hold those.
/// It is off by default, runs in the editor only, rolls nothing, writes no log line and changes no state the game reads,
/// so a run with it has the same hashes; it walks the stack for each read, so such a run is slow and its decision times
/// mean nothing.</para>
/// </summary>
public static class TruthProbe
{
    /// <summary>One place in the AI's code that reads the truth.</summary>
    public sealed class Site
    {
        public string File;
        public int Line;
        public string Method;
        public string Via;
        public TruthKind Kind;
        /// <summary>Read inside the legal-set check: a rule, which stays true for everyone.</summary>
        public bool LegalSet;
        public long Reads;
    }

    /// <summary>What a stack says about one read.</summary>
    public enum Verdict
    {
        /// <summary>The provider asked: an answered question.</summary>
        Answered,
        /// <summary>AI code read the truth past the provider.</summary>
        PastProvider,
        /// <summary>No AI code on the stack: a rules partial's choice, when that file opened the decision.</summary>
        NoAiCode
    }

    /// <summary>On while a harness run with probe=on goes. The hooks test it first, so a run without it pays one check.</summary>
    public static bool On { get; private set; }

    /// <summary>Reads that the provider made to answer a question with an observer.</summary>
    public static long Answered { get; private set; }

    /// <summary>Reads in a decision that neither AI code nor the file that opened the decision made.</summary>
    public static long Unplaced { get; private set; }

    private readonly struct Place : IEquatable<Place>
    {
        public readonly MethodBase Method;
        public readonly int Offset;
        public Place(MethodBase method, int offset) { Method = method; Offset = offset; }
        public bool Equals(Place other) => ReferenceEquals(Method, other.Method) && Offset == other.Offset;
        public override bool Equals(object obj) => obj is Place p && Equals(p);
        public override int GetHashCode() => (Method != null ? Method.GetHashCode() : 0) * 397 ^ Offset;
    }

    private static readonly Dictionary<string, Site> _sites = new Dictionary<string, Site>();
    private static readonly Dictionary<MethodBase, string> _fileOf = new Dictionary<MethodBase, string>();
    private static readonly Dictionary<Place, int> _lineOf = new Dictionary<Place, int>();
    private static bool _busy;

    /// <summary>While set, reads are not noted: the frame check asks the provider again (KnowledgeFrame).</summary>
    internal static bool Muted { get; set; }

    /// <summary>The places found since <see cref="Start"/>, the most read first.</summary>
    public static List<Site> Sites()
    {
        var list = new List<Site>(_sites.Values);
        list.Sort((a, b) => a.Reads != b.Reads ? b.Reads.CompareTo(a.Reads)
            : string.CompareOrdinal(a.File + a.Line.ToString("D6") + a.Via + a.Kind, b.File + b.Line.ToString("D6") + b.Via + b.Kind));
        return list;
    }

    /// <summary>Clears the record and starts reporting.</summary>
    public static void Start()
    {
        _sites.Clear();
        Answered = 0;
        Unplaced = 0;
        _busy = false;
        On = true;
    }

    /// <summary>Stops reporting; the record stays until the next <see cref="Start"/>.</summary>
    public static void Stop() => On = false;

    /// <summary>A true number of <paramref name="stats"/>' creature is being read.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Read(CharacterStats stats, TruthKind kind)
    {
        if (On && !_busy && !Muted && stats != null)
            Note(stats.OwnerCharacter, kind);
    }

    /// <summary>A distance between the true places of <paramref name="a"/> and <paramref name="b"/> is being measured.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ReadPlace(CharacterController a, CharacterController b)
    {
        if (!On || _busy || Muted)
            return;
        Note(IsFoeOfDecider(a) ? a : b, TruthKind.Place);
    }

    /// <summary>The provider is asked about <paramref name="subject"/> by nobody.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void AskedByNobody(CharacterController subject)
    {
        if (On && !_busy && !Muted)
            Note(subject, TruthKind.NoObserver);
    }

    private static bool IsFoeOfDecider(CharacterController c)
        => c != null && AiDecisionTimer.CurrentActor is CharacterController decider && decider != null && decider != c
           && TeamUtility.IsEnemy(decider, c);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Note(CharacterController subject, TruthKind kind)
    {
        _busy = true; // the tests below may read the hooked getters themselves
        try
        {
            if (IsFoeOfDecider(subject))
                Record(kind);
        }
        finally
        {
            _busy = false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Record(TruthKind kind)
    {
        // The three innermost frames are this class: Record, Note and the hook (none of them inlined).
        var trace = new StackTrace(3, false);
        int n = trace.FrameCount;
        var files = new string[n];
        StackTrace named = null;
        for (int i = 0; i < n; i++)
        {
            MethodBase method = trace.GetFrame(i).GetMethod();
            if (method == null)
            {
                files[i] = "";
                continue;
            }
            if (!_fileOf.TryGetValue(method, out string file))
            {
                named ??= new StackTrace(3, true);
                file = Relative(i < named.FrameCount ? named.GetFrame(i).GetFileName() : null);
                _fileOf[method] = file;
            }
            files[i] = file;
        }

        switch (Classify(files, kind == TruthKind.NoObserver, out int at))
        {
            case Verdict.Answered:
                Answered++;
                return;
            case Verdict.NoAiCode:
                string opener = AiDecision.OpenerFile;
                at = string.IsNullOrEmpty(opener) ? -1 : Array.IndexOf(files, Relative(opener));
                if (at >= 0)
                    break;
                Unplaced++;
                return;
        }

        StackFrame frame = trace.GetFrame(at);
        MethodBase reader = frame.GetMethod();
        var place = new Place(reader, frame.GetILOffset());
        if (!_lineOf.TryGetValue(place, out int line))
        {
            named ??= new StackTrace(3, true);
            line = at < named.FrameCount ? named.GetFrame(at).GetFileLineNumber() : 0;
            _lineOf[place] = line;
        }
        string via = at > 0 ? NameOf(trace.GetFrame(at - 1).GetMethod(), true) : "";
        bool legal = AiDecisionTimer.CurrentBucket == AiTimeBucket.LegalSet;
        string key = files[at] + "|" + line.ToString(CultureInfo.InvariantCulture) + "|" + via + "|" + kind + (legal ? "|L" : "");
        if (!_sites.TryGetValue(key, out Site site))
            _sites[key] = site = new Site { File = files[at], Line = line, Method = NameOf(reader, false), Via = via, Kind = kind, LegalSet = legal };
        site.Reads++;
    }

    // ── Whose read it is (pure, for the tests) ──

    /// <summary>The files that answer: a read under one of them is the provider's own.</summary>
    private static bool IsProvider(string file)
        => file == "AI/Knowledge/KnowledgeService.cs" || file == "AI/Knowledge/SubjectNumbers.cs" || file == "AI/Knowledge/KnowledgeFrame.cs"
           || file == "AI/Knowledge/PerceivedKnowledgeProvider.cs" || file == "AI/Knowledge/EstimatedNumbers.cs" || file == "AI/Knowledge/ConditionVisibility.cs"
           || file == "AI/Knowledge/KnownPlace.cs";

    /// <summary>AI files that only pass a question on for their caller, who is the one to name.</summary>
    private static bool PassesOn(string file)
        => file == "AI/Knowledge/KnowledgeFacts.cs" || file == "AI/Valuation/TargetNumbers.cs" || file == "AI/Valuation/AttackValue.cs";

    /// <summary>A file of AI choices: all of AI/, AIService and the compelled turns.</summary>
    private static bool IsAi(string file)
        => file.StartsWith("AI/", StringComparison.Ordinal) || file.StartsWith("Combat/Behaviors/", StringComparison.Ordinal)
           || file == "Services/AIService.cs" || (AiFileForTest != null && file == AiFileForTest);

    /// <summary>Test seam: one more file taken for AI code (null in play).</summary>
    internal static string AiFileForTest;

    /// <summary>
    /// Whose read a stack is, given each frame's file under Assets/Scripts, innermost first ("" when unknown).
    /// <paramref name="askedByNobody"/>: the read is a question with no observer, whose own innermost frame (the
    /// question) says nothing. <paramref name="at"/> is the frame of the AI code to name when the answer is <see cref="Verdict.PastProvider"/>.
    /// </summary>
    public static Verdict Classify(IReadOnlyList<string> files, bool askedByNobody, out int at)
    {
        // The question's own frame, KnowledgeService's, is no answer; a provider frame further out is.
        for (int i = askedByNobody && files.Count > 0 && IsProvider(files[0]) ? 1 : 0; i < files.Count; i++)
        {
            string file = files[i];
            if (IsProvider(file))
            {
                at = -1;
                return Verdict.Answered;
            }
            if (IsAi(file) && !PassesOn(file))
            {
                at = i;
                return Verdict.PastProvider;
            }
        }
        at = -1;
        return Verdict.NoAiCode;
    }

    private static string Relative(string path)
    {
        if (string.IsNullOrEmpty(path))
            return "";
        path = path.Replace('\\', '/');
        const string root = "Assets/Scripts/";
        int i = path.IndexOf(root, StringComparison.OrdinalIgnoreCase);
        return i < 0 ? path : path.Substring(i + root.Length);
    }

    /// <summary>The method's name as the source has it: a lambda, an iterator or a local function is named by the method that holds it.</summary>
    private static string NameOf(MethodBase method, bool withType)
    {
        if (method == null)
            return "?";
        string name = method.Name;
        Type type = method.DeclaringType;
        while (type != null && type.Name.StartsWith("<", StringComparison.Ordinal) && type.DeclaringType != null)
        {
            if (!name.StartsWith("<", StringComparison.Ordinal))
                name = type.Name;
            type = type.DeclaringType;
        }
        int close = name.IndexOf('>');
        if (name.StartsWith("<", StringComparison.Ordinal) && close > 1)
            name = name.Substring(1, close - 1);
        if (name.StartsWith("get_", StringComparison.Ordinal))
            name = name.Substring(4);
        return withType && type != null ? type.Name + "." + name : name;
    }

    // ── The report ──

    public const string FileName = "truth-probe.tsv";

    /// <summary>The report: one line for each place, the most read first.</summary>
    public static string Tsv()
    {
        var sb = new StringBuilder();
        sb.Append("#file\tline\tmethod\tkind\tvia\tlegalSet\treads\n");
        foreach (Site s in Sites())
            sb.Append(s.File).Append('\t').Append(s.Line.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(s.Method).Append('\t')
              .Append(s.Kind).Append('\t').Append(s.Via).Append('\t').Append(s.LegalSet ? '1' : '0').Append('\t')
              .Append(s.Reads.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return sb.ToString();
    }
}
