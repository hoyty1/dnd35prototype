using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DND35.AI.Knowledge;

/// <summary>
/// One AI decision (batch 17 step 15, docs/designs/fair_sight_batch17.md). <see cref="Open"/> is the decision's timing scope
/// (<see cref="AiDecisionTimer"/>) and, for as long as it is open, its one set of answers: what KnowledgeService is asked
/// inside it is worked out once (<see cref="KnowledgeFrame"/>). A decision opened inside another shares the answers of the
/// outermost one. It keeps them with the timer off too, so a release build has them.
/// <para><b>The rule:</b> a decision reads and chooses; it runs without a pause and changes nothing on the board, because its
/// answers are true only that long (as a MoveSearch's are). So close it before the action, never hold it across a
/// <c>yield return</c> (<c>AiDecisionTests</c> reads the source for that), and call <see cref="StopKeeping"/> before anything
/// inside it that does change the game: GameManager.RunAIAction does so for every action. The frame check of a
/// <c>probe=on</c> run finds a decision that breaks the rule (<see cref="FrameCheck"/>).</para>
/// <para><see cref="AiDecisionTimer.Timed{T}"/>, whose consumer casts between two steps, and the legal set's check, which is a
/// rule and asks the provider nothing, only time and keep nothing of their own.</para>
/// </summary>
public static class AiDecision
{
    private readonly struct Opener
    {
        public readonly string File, Method;
        public Opener(string file, string method) { File = file; Method = method; }
    }

    private static readonly List<Opener> _open = new List<Opener>();
    private static readonly KnowledgeFrame _frame = new KnowledgeFrame();
    private static int _generation = 1;
    private static bool _keeps;

    /// <summary>How many decisions are open, one inside the other.</summary>
    public static int Depth => _open.Count;

    /// <summary>
    /// The open decision's answers; null outside every decision, after <see cref="StopKeeping"/>, and while the frame check
    /// asks anew.
    /// </summary>
    internal static KnowledgeFrame Frame => _open.Count > 0 && _keeps && !_frame.Suspended ? _frame : null;

    /// <summary>The source file whose code opened the innermost decision; null outside every decision (TruthProbe).</summary>
    internal static string OpenerFile => _open.Count > 0 ? _open[_open.Count - 1].File : null;

    /// <summary>File and method that opened the outermost decision, for the frame check's report.</summary>
    internal static string OutermostOpener => _open.Count > 0 ? System.IO.Path.GetFileName(_open[0].File) + " " + _open[0].Method : "none";

    /// <summary>
    /// Opens a decision of <paramref name="actor"/>, timed in <paramref name="bucket"/> (<see cref="AiDecisionTimer.Open"/>'s
    /// parameters); dispose it with <c>using</c> once the choice is made. The compiler fills in the other two.
    /// </summary>
    public static Scope Open(AiTimeBucket bucket, object actor, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
    {
        if (_open.Count == 0)
            _keeps = true;
        _open.Add(new Opener(file, method));
        return new Scope(AiDecisionTimer.Open(bucket, actor), _open.Count, _generation);
    }

    /// <summary>
    /// Forgets the answers and keeps none until the outermost decision closes: the game is about to change inside it. Does
    /// nothing outside a decision.
    /// </summary>
    public static void StopKeeping()
    {
        if (_open.Count == 0 || !_keeps)
            return;
        Forget(stopped: true);
        _keeps = false;
    }

    /// <summary>Closes every decision (the scenario harness, when a job starts).</summary>
    public static void Reset()
    {
        _open.Clear();
        _frame.Clear();
        _generation++;
    }

    private static void Close(int depth, int generation)
    {
        if (generation != _generation || _open.Count < depth)
            return; // reset since, or already closed by an outer scope
        if (depth == 1 && _keeps)
            Forget(stopped: false);
        _open.RemoveRange(depth - 1, _open.Count - depth + 1);
    }

    private static void Forget(bool stopped)
    {
        try
        {
            if (FrameCheck.On)
            {
                FrameCheck.NoteDecision(stopped);
                _frame.CheckAll();
            }
        }
        finally
        {
            _frame.Clear();
        }
    }

    /// <summary>An open decision; the default value is inert.</summary>
    public readonly struct Scope : IDisposable
    {
        private readonly AiDecisionTimer.Scope _timing;
        private readonly int _depth;
        private readonly int _generation;

        internal Scope(AiDecisionTimer.Scope timing, int depth, int generation)
        {
            _timing = timing;
            _depth = depth;
            _generation = generation;
        }

        public void Dispose()
        {
            if (_depth > 0)
                Close(_depth, _generation);
            _timing.Dispose();
        }
    }
}
