using System.Collections.Generic;
using DND35.AI.Knowledge;

/// <summary>
/// The AI actions aimed at a foe that their actor does not know of (batch 17 step 15b; docs/designs/fair_sight_batch17.md "Nets", 4).
/// GameManager.RunAIAction reports each action just before it runs; under open information everybody is known and nothing is
/// recorded. The scenario harness empties it for each job and fails the job on an entry. A scripted step or fixture
/// (<see cref="ActionContext.IsProbe"/>) and an area that covers a creature nobody aimed at do not count. On in the editor and
/// in development builds, as <see cref="ActionSetShadow"/>; no dice, no combat-log line and nothing the game reads.
/// </summary>
public static class UnknownTargets
{
    /// <summary>The entries kept verbatim.</summary>
    public const int MaxLines = 20;

    private static readonly List<string> _lines = new List<string>();

    public static int Total { get; private set; }

    /// <summary>The first <see cref="MaxLines"/>: "Goblin 1 aimed attack at Rogue, which it does not know of (round 3)".</summary>
    public static IReadOnlyList<string> Lines => _lines;

    public static void Clear()
    {
        _lines.Clear();
        Total = 0;
    }

    internal static void Check(ActionContext ctx)
    {
        if (!ActionSetShadow.Enabled || ctx == null || ActionContext.IsProbe(ctx))
            return;
        Check(ctx, ctx.Target);
        if (ctx.Opponent != ctx.Target)
            Check(ctx, ctx.Opponent);
    }

    private static void Check(ActionContext ctx, CharacterController target)
    {
        if (KnowledgeService.HasCauseToAimAt(ctx.Actor, target))
            return;
        Total++;
        if (_lines.Count < MaxLines)
            _lines.Add($"{NameOf(ctx.Actor)} aimed {ctx.Definition?.Id ?? "?"} at {NameOf(target)}, which it does not know of (round {(GameManager.Instance != null ? GameManager.Instance.CurrentRound : 0)})");
    }

    private static string NameOf(CharacterController c) => c.Stats != null ? c.Stats.CharacterName : c.name;
}
