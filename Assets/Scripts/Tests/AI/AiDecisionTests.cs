#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DND35.AI.Knowledge;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 17 step 15 (docs/designs/fair_sight_batch17.md, "One decision, one set of answers"): AiDecision and its kept answers.
/// <list type="bullet">
/// <item>One ask for each question while a decision is open, shared by the decisions inside it; nothing kept outside or after it,
/// after StopKeeping, across AiDecisionTimer.Timed or past another provider; the same with the timer off.</item>
/// <item>The frame check: silent while nothing changes, and it names the decision and the question when something does.</item>
/// <item>The source: no decision is held across a pause, and who still opens a bare timing scope.</item>
/// </list>
/// Either mode.
/// </summary>
public static class AiDecisionTests
{
    private static int _passed;
    private static int _failed;

    /// <summary>Open information that counts what it is asked.</summary>
    private sealed class CountingProvider : IKnowledgeProvider
    {
        private readonly OmniscientKnowledgeProvider _truth;
        public int Rosters, Seens, Wheres, Views, NumbersAsked, Facts;

        public CountingProvider(params CharacterController[] fight)
        {
            _truth = new OmniscientKnowledgeProvider(() => new List<CharacterController>(fight));
        }

        public string Counts => Rosters + "/" + Seens + "/" + Wheres + "/" + Views + "/" + NumbersAsked + "/" + Facts;

        public ITargetView GetView(CharacterController observer, CharacterController subject)
        {
            Views++;
            return new CountingView(this, _truth.GetView(observer, subject));
        }

        public List<CharacterController> Roster(CharacterController observer)
        {
            Rosters++;
            return _truth.Roster(observer);
        }

        public Sighting Where(CharacterController observer, CharacterController subject)
        {
            Wheres++;
            return _truth.Where(observer, subject);
        }

        public List<CharacterController> SeenOf(CharacterController observer, IList<CharacterController> list)
        {
            Seens++;
            return _truth.SeenOf(observer, list);
        }

        public SubjectNumbers Numbers(CharacterController observer, CharacterController subject)
        {
            NumbersAsked++;
            return _truth.Numbers(observer, subject);
        }

        private sealed class CountingView : ITargetView
        {
            private readonly CountingProvider _owner;
            private readonly ITargetView _view;
            public CountingView(CountingProvider owner, ITargetView view) { _owner = owner; _view = view; }
            public CharacterController Observer => _view.Observer;
            public CharacterController Subject => _view.Subject;
            public FactValue Get(FactKey key) { _owner.Facts++; return _view.Get(key); }
            public bool Has(FactKey key, string value) => _view.Has(key, value);
        }
    }

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== AI DECISION TESTS (batch 17 step 15) ======");
        IKnowledgeProvider before = KnowledgeService.Provider;
        var made = new List<CharacterController>();
        try
        {
            CharacterController npc = TestHelpers.CreateCharacter(name: "AD Decider", level: 3, str: 14, bab: 3);
            CharacterController foe = TestHelpers.CreateCharacter(name: "AD Foe", level: 3, str: 14, bab: 3);
            made.AddRange(new[] { npc, foe });
            npc.SetTeam(CharacterTeam.Enemy);
            foe.SetTeam(CharacterTeam.Player);
            foreach (bool timer in new[] { false, true })
            {
                AiDecisionTimer.OverrideEnabled(timer);
                AiDecisionTimer.Reset();
                AiDecision.Reset();
                TestKept(npc, foe, timer ? "timer on" : "timer off");
            }
            TestNested(npc, foe);
            TestNotKept(npc, foe);
            TestFrameCheck(npc, foe);
        }
        finally
        {
            KnowledgeService.Provider = before;
            FrameCheck.Start(); // drops what the test recorded
            FrameCheck.Stop();
            AiDecision.Reset();
            AiDecisionTimer.OverrideEnabled(null);
            AiDecisionTimer.Reset();
            TestHelpers.DestroyCharacters(made.ToArray());
        }
        TestSources();
        Debug.Log($"====== AI Decision Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static CountingProvider Counted(params CharacterController[] fight)
    {
        var provider = new CountingProvider(fight);
        KnowledgeService.Provider = provider;
        return provider;
    }

    /// <summary>Asks each question twice, as two options of one list would.</summary>
    private static void AskTwice(CharacterController npc, CharacterController foe)
    {
        for (int i = 0; i < 2; i++)
        {
            KnowledgeService.KnownTo(npc);
            KnowledgeService.RulesRoster(npc);
            KnowledgeService.Where(npc, foe);
            KnowledgeService.Numbers(npc, foe);
            KnowledgeService.ViewOf(npc, foe).Get(FactKey.HpCurrent);
        }
    }

    private static void TestKept(CharacterController npc, CharacterController foe, string name)
    {
        CountingProvider p = Counted(npc, foe);
        AskTwice(npc, foe);
        // RulesRoster asks for the list and who of it is seen, which costs open information no look at anyone.
        Assert(p.Counts == "4/2/2/2/2/2" && AiDecision.Depth == 0, "outside a decision every question is asked (" + name + ")", p.Counts);

        p = Counted(npc, foe);
        using (AiDecision.Open(AiTimeBucket.Target, npc))
            AskTwice(npc, foe);
        Assert(p.Counts == "1/1/1/1/1/1" && AiDecision.Depth == 0, "a decision asks each question once (" + name + ")", p.Counts);

        using (AiDecision.Open(AiTimeBucket.Target, npc))
            AskTwice(npc, foe);
        Assert(p.Counts == "2/2/2/2/2/2", "the next decision asks anew (" + name + ")", p.Counts);
    }

    private static void TestNested(CharacterController npc, CharacterController foe)
    {
        CountingProvider p = Counted(npc, foe);
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            using (AiDecision.Open(AiTimeBucket.Target, npc))
                AskTwice(npc, foe);
            using (AiDecision.Open(AiTimeBucket.Movement, npc))
                AskTwice(npc, foe);
            AskTwice(npc, foe);
        }
        Assert(p.Counts == "1/1/1/1/1/1", "decisions inside another share the outermost one's answers", p.Counts);

        p = Counted(npc, foe);
        AiDecision.Scope outer = AiDecision.Open(AiTimeBucket.Action, npc);
        AiDecision.Open(AiTimeBucket.Target, npc); // left open
        KnowledgeService.Numbers(npc, foe);
        outer.Dispose();
        outer.Dispose();
        KnowledgeService.Numbers(npc, foe);
        Assert(AiDecision.Depth == 0 && p.NumbersAsked == 2, "the outermost scope closes one left open inside it, and closing twice is harmless", p.Counts);
    }

    private static IEnumerable<int> Steps(CharacterController npc, CharacterController foe)
    {
        for (int i = 0; i < 2; i++)
        {
            KnowledgeService.Numbers(npc, foe);
            yield return i;
        }
    }

    private static void TestNotKept(CharacterController npc, CharacterController foe)
    {
        CountingProvider p = Counted(npc, foe);
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            List<CharacterController> own = KnowledgeService.KnownTo(npc);
            own.Clear();
            KnowledgeService.RulesRoster(npc).Clear();
            Assert(KnowledgeService.KnownTo(npc).Count == 2 && KnowledgeService.RulesRoster(npc).Count == 2, "each caller gets its own list");
        }

        ITargetView view;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            view = KnowledgeService.ViewOf(npc, foe);
            view.Get(FactKey.HpCurrent);
            AiDecision.StopKeeping();
            foe.Stats.CurrentHP--;
            Assert(view.Get(FactKey.HpCurrent).Number == foe.Stats.CurrentHP && KnowledgeService.ViewOf(npc, foe).Get(FactKey.HpCurrent).Number == foe.Stats.CurrentHP,
                "after StopKeeping every answer is live, a view taken before it too");
            int asked = p.NumbersAsked;
            using (AiDecision.Open(AiTimeBucket.Target, npc))
            {
                KnowledgeService.Numbers(npc, foe);
                KnowledgeService.Numbers(npc, foe);
            }
            Assert(p.NumbersAsked == asked + 2, "and a decision opened inside it keeps nothing either", p.Counts);
        }
        foe.Stats.CurrentHP++;
        Assert(view.Get(FactKey.HpCurrent).Number == foe.Stats.CurrentHP, "a view kept past its decision is live");
        using (AiDecision.Open(AiTimeBucket.Action, npc))
            Assert(view.Get(FactKey.HpCurrent).Number == foe.Stats.CurrentHP, "and in the next decision too");

        p = Counted(npc, foe);
        foreach (int i in AiDecisionTimer.Timed(Steps(npc, foe), AiTimeBucket.Spell, npc))
            KnowledgeService.Numbers(npc, foe);
        Assert(p.NumbersAsked == 4, "a timed walk keeps nothing, in its steps or between them", p.Counts);

        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            KnowledgeService.Numbers(npc, foe);
            CountingProvider other = Counted(npc);
            Assert(KnowledgeService.KnownTo(npc).Count == 1 && other.Rosters == 1, "another provider answers for itself", other.Counts);
        }

        Counted(npc, foe);
        using (AiDecision.Open(AiTimeBucket.Action, npc))
            Assert(KnowledgeService.Where(null, foe).Kind == LocationKind.Seen && KnowledgeService.Numbers(null, foe).ArmorClass == foe.Stats.ArmorClass
                   && KnowledgeService.ViewOf(npc, null) == null && KnowledgeService.Where(npc, null).Kind == LocationKind.None,
                "a question with no observer or no subject is answered as outside a decision");

        AiDecision.Scope left = AiDecision.Open(AiTimeBucket.Action, npc);
        AiDecision.Reset();
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            left.Dispose();
            Assert(AiDecision.Depth == 1, "a scope from before a reset closes nothing");
        }
    }

    private static void TestFrameCheck(CharacterController npc, CharacterController foe)
    {
        CountingProvider p = Counted(npc, foe);
        FrameCheck.Start();
        using (AiDecision.Open(AiTimeBucket.Target, npc))
            AskTwice(npc, foe);
        Assert(FrameCheck.Decisions == 1 && FrameCheck.Answers > 5 && FrameCheck.Found().Count == 0, "the frame check is silent when nothing changed", FrameCheck.Tsv());

        FrameCheck.Start();
        using (AiDecision.Open(AiTimeBucket.Target, npc))
        {
            AskTwice(npc, foe);
            foe.Stats.CurrentHP--;
        }
        List<FrameCheck.Stale> found = FrameCheck.Found();
        Assert(found.Exists(s => s.Question == "Fact HpCurrent" && s.AtEnd) && found.Exists(s => s.Question == "Numbers" && s.AtEnd)
               && found.TrueForAll(s => s.Decision == "AiDecisionTests.cs TestFrameCheck") && !found.Exists(s => s.Question == "Roster" || s.Question == "Where"),
            "a change inside a decision is found at its end, with the decision and the question", FrameCheck.Tsv());

        FrameCheck.Start();
        using (AiDecision.Open(AiTimeBucket.Target, npc))
        {
            KnowledgeService.ViewOf(npc, foe).Get(FactKey.HpCurrent);
            foe.Stats.CurrentHP++;
            KnowledgeService.ViewOf(npc, foe).Get(FactKey.HpCurrent);
            foe.Stats.CurrentHP--;
        }
        Assert(FrameCheck.Found().Count == 1 && !FrameCheck.Found()[0].AtEnd, "one that is undone before the end is found when the answer is used", FrameCheck.Tsv());

        FrameCheck.Start();
        using (AiDecision.Open(AiTimeBucket.Target, npc))
        {
            AskTwice(npc, foe);
            AiDecision.StopKeeping();
            foe.Stats.CurrentHP++;
        }
        Assert(FrameCheck.Found().Count == 0 && FrameCheck.Stopped == 1 && FrameCheck.Decisions == 0, "a change after StopKeeping is none", FrameCheck.Tsv());

        FrameCheck.Stop();
        using (AiDecision.Open(AiTimeBucket.Target, npc))
        {
            AskTwice(npc, foe);
            foe.Stats.CurrentHP--;
        }
        foe.Stats.CurrentHP++;
        Assert(FrameCheck.Found().Count == 0 && FrameCheck.Decisions == 0, "off, it checks nothing");
    }

    // ── The source ──

    private static readonly Regex Comments = new Regex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);

    /// <summary>The end of the block that holds <paramref name="from"/>, counted in braces.</summary>
    private static int EndOfBlock(string code, int from)
    {
        int depth = 0;
        for (int i = from; i < code.Length; i++)
        {
            if (code[i] == '{') depth++;
            else if (code[i] == '}' && --depth < 0) return i;
        }
        return code.Length;
    }

    private static void TestSources()
    {
        string root = Path.Combine(Application.dataPath, "Scripts");
        int opened = 0;
        var paused = new List<string>();
        var bare = new List<string>();
        foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string rel = path.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
            if (rel.StartsWith("Tests/", StringComparison.Ordinal))
                continue;
            string code = File.ReadAllText(path);
            if (!code.Contains("AiDecision"))
                continue;
            code = Comments.Replace(code, m => new string('\n', m.Value.Count(c => c == '\n')));
            if (Regex.IsMatch(code, @"\bAiDecisionTimer\.Open\("))
                bare.Add(rel);
            foreach (Match m in Regex.Matches(code, @"\busing\s*(\(\s*)?(AiDecision\.Scope\s+\w+\s*=\s*)?AiDecision\.Open\("))
            {
                opened++;
                int end;
                if (m.Groups[1].Success)
                {
                    int body = code.IndexOf('\n', m.Index) + 1; // the statement or block under using (...)
                    while (char.IsWhiteSpace(code[body])) body++;
                    end = code[body] == '{' ? EndOfBlock(code, body + 1) : code.IndexOf(';', body);
                }
                else
                    end = EndOfBlock(code, m.Index);
                if (Regex.IsMatch(code.Substring(m.Index, end - m.Index), @"\byield\s+return\b"))
                    paused.Add(rel + ":" + (code.Take(m.Index).Count(c => c == '\n') + 1));
            }
            int all = Regex.Matches(code, @"\bAiDecision\.Open\(").Count;
            if (all != Regex.Matches(code, @"\busing\s*(\(\s*)?(AiDecision\.Scope\s+\w+\s*=\s*)?AiDecision\.Open\(").Count)
                paused.Add(rel + ": a decision opened without using");
        }
        Assert(opened >= 60 && paused.Count == 0, "every decision is a using scope that is not held across a yield return", opened + " opened; " + string.Join(", ", paused));
        bare.Sort(StringComparer.Ordinal);
        Assert(string.Join(",", bare) == "AI/Debug/AiDecision.cs,_Core/GameManager.ActionRunner.cs",
            "only the legal set's check opens a bare timing scope: a choice opens an AiDecision", string.Join(", ", bare));
    }
}
}
#endif
