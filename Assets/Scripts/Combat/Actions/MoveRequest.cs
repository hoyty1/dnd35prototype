using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Who pays for a movement run by <see cref="GameManager.ExecuteMoveAction"/> (batch 13 step 9).
/// </summary>
public enum MoveSpend
{
    /// <summary>The executor spends one move action (the standard action converted to a move when
    /// <see cref="MoveRequest.AllowConvertStandard"/> is set and the move action is gone).</summary>
    MoveAction,
    /// <summary>The executor spends nothing: the caller pays otherwise. The second leg of a split move (Spring Attack, Shot
    /// on the Run; combat basics step 18), whose move action the first leg spent, with <see cref="MoveRequest.ActionPaid"/>.</summary>
    None,
    /// <summary>The movement pays its own action in the executor: the withdraw's full-round action, or a Restricted
    /// Withdraw's standard action (PHB p.143-144; GameManager.TrySpendWithdrawAction); the run's full-round action (PHB
    /// p.144), or that of a creature too slow for a square (PHB p.163); GameManager.TrySpendFullRoundMove.</summary>
    ExecutorOwned
}

/// <summary>
/// The kept difference of the AI's move sites from the PC's walk (batch 13 step 9; the migration rule's named quirk bit).
/// <see cref="MoveRequest.ForAI"/> sets it, <see cref="MoveRequest.ForUi"/> does not. It is presentation only: step 10
/// (AI-076, D3: a move action is spent when the movement starts, for both sides) deleted the spend bits, and folding the
/// two walkers waits for a later named step (docs/architecture/combat-and-grid.md, "The two walkers").
/// </summary>
[Flags]
public enum MoveQuirk
{
    None = 0,
    /// <summary>The walk is the AI's segment walker (GameManager.ExecutePathWithMovementAoOs) rather than the PC's per-step
    /// loop. The two apply the same rules (docs/architecture/combat-and-grid.md); they differ in their log lines, their
    /// waits after an attack of opportunity and the trace type of the steps, which the hashes pin.</summary>
    AiSegmentLoop = 4
}

/// <summary>
/// One movement request for the one move executor of both sides (<see cref="GameManager.ExecuteMoveAction"/>, batch 13
/// step 9): the PC's move or withdraw (<see cref="ForUi"/>: the clicked path, and the attacks of opportunity it provokes)
/// and the AI's (<see cref="ForAI"/>, <see cref="ForAIWithdraw"/>: a destination, the path found by the executor). The
/// catalog's move and withdraw entries carry it as <see cref="ActionContext.CoreRequest"/>.
/// </summary>
public sealed class MoveRequest
{
    public CharacterController Mover;
    /// <summary><see cref="MoveKind.Move"/>, <see cref="MoveKind.Withdraw"/>, <see cref="MoveKind.Run"/> or <see cref="MoveKind.MinimumMove"/>; a withdraw walks as
    /// <see cref="MovementService.WithdrawKindFor"/> says (a Restricted Withdraw for a creature limited to one action).</summary>
    public MoveKind Kind = MoveKind.Move;
    /// <summary>The path to walk (the PC's click); null: the executor finds one to <see cref="Destination"/>.</summary>
    public List<Vector2Int> Path;
    /// <summary>The attacks of opportunity <see cref="Path"/> provokes (null: none). Ignored when the executor finds the path.</summary>
    public List<AoOThreatInfo> ProvokedAoOs;
    public Vector2Int? Destination;
    public float SecondsPerStep;
    /// <summary>The attack-of-opportunity log label ("AoO", "AoO (Withdraw)").</summary>
    public string Label = "AoO";
    /// <summary>With no move action left, the standard action is converted to a move (PHB p.141; the PC's move, the compulsion moves, the AI's second move).</summary>
    public bool AllowConvertStandard;
    public MoveSpend Spend = MoveSpend.MoveAction;
    public MoveQuirk Quirks;
    /// <summary>When set, a mover dropped on the way runs the combat-end check with this context (the PC's move).</summary>
    public string CombatEndContext;
    /// <summary>A combat-log line the executor shows once the move starts (spent, before the first step), never for a
    /// refused move (batch 13 step 10): the line a routine used to show before it moved ("X moves to touch Y").</summary>
    public string StartLogLine;
    /// <summary>The one attempt record, which the executor fills (null: the executor makes one and sets it here); callers
    /// read it after the run.</summary>
    public MoveAttempt Attempt;
    /// <summary>A spend refusal is logged in the PC's wording from before step 9 ("X has no action available for
    /// movement.", "X cannot complete Withdraw: reason."); set by <see cref="ForUi"/>. A legality refusal reads "X cannot
    /// move: reason." for every mover.</summary>
    public bool PcRefusalText;
    /// <summary>
    /// The height in feet of the bottom of the mover's space at the end of the move (batch 16 step 7, DC9: the PC's Up and
    /// Down, a scripted fly step); null keeps its current height (level flight or a walk, every AI move until step 8). With
    /// it the executor plans the flight (MovementService.FindFlightPath) unless <see cref="Plan"/> is given, and the
    /// destination may be the mover's own square (a climb or dive in place).
    /// </summary>
    public int? DestinationElevationFeet;
    /// <summary>The heights and cost of <see cref="Path"/> (the PC's click planned them, AerialMovementRules.PlanFlight); null: level.</summary>
    public FlightPlan Plan;
    /// <summary>
    /// Whether the move tumbles (combat basics step 14, CMB-027; PHB p.84): <see cref="TumbleMode.None"/> for the PC's move
    /// unless its Tumble toggle is on, <see cref="TumbleMode.AiDecides"/> for an AI move (<see cref="ForAI"/>: the executor
    /// asks <see cref="AiTumbleChoice.Choose"/> once the path is found, D3), or the mode a scripted Tumble step names. Only
    /// an ordinary move tumbles (TumbleRules.MoveRefusal): a withdraw or run ignores <see cref="TumbleMode.AiDecides"/> and
    /// refuses an explicit mode.
    /// </summary>
    public TumbleMode Tumble = TumbleMode.None;
    /// <summary>
    /// A leg of a split move (combat basics step 18, GameManager.ActionCore_MoveAttackMove): the leg's budget in squares in
    /// place of the action's own (the speed less what the earlier leg spent, or less the 5 ft a Spring Attack keeps for
    /// after the attack); null: the action's budget.
    /// </summary>
    public int? BudgetSquares;
    /// <summary>
    /// The leg's action is already paid (the second leg of a split move, whose move action the first leg spent): the
    /// shared movement legality skips its action check (MovementService.CanStartMovement's actionPaid). Use with
    /// <see cref="MoveSpend.None"/>.
    /// </summary>
    public bool ActionPaid;
    /// <summary>What an earlier leg of the same move spent: how loud the whole move is counts both (NoticeRules.PaceOf).</summary>
    public int EarlierLegSquares;

    /// <summary>The move tumbles as <paramref name="mode"/> says (<see cref="Tumble"/>).</summary>
    public MoveRequest WithTumble(TumbleMode mode)
    {
        Tumble = mode;
        return this;
    }

    /// <summary>True when the request names a tumble of its own (half speed or accelerated), not the AI's choice.</summary>
    public bool TumblesExplicitly => Tumble == TumbleMode.HalfSpeed || Tumble == TumbleMode.Accelerated;

    /// <summary>The move ends at <paramref name="feet"/> (<see cref="DestinationElevationFeet"/>).</summary>
    public MoveRequest AtElevation(int? feet)
    {
        DestinationElevationFeet = feet;
        return this;
    }

    /// <summary>True when the move changes the mover's height (or is a climb or dive in place).</summary>
    public bool ChangesHeight => Mover != null && DestinationElevationFeet.HasValue && DestinationElevationFeet.Value != Mover.ElevationFeet;

    public bool IsWithdraw => Kind == MoveKind.Withdraw || Kind == MoveKind.RestrictedWithdraw;

    /// <summary>A run (<see cref="MoveKind.Run"/>; combat basics step 13): a straight line, its own full-round action.</summary>
    public bool IsRun => Kind == MoveKind.Run;

    /// <summary>The 5-foot full-round move of a creature too slow for a square (<see cref="MinimumMoveRules"/>; batch 17 step 4b).</summary>
    public bool IsMinimumMove => Kind == MoveKind.MinimumMove;

    public bool Has(MoveQuirk quirk) => (Quirks & quirk) == quirk;

    /// <summary>The PC's move or withdraw along the clicked <paramref name="path"/>: spent before the first step (the move
    /// action, or the standard action converted; a withdraw's own action), as every move is (D3), walked by the per-step
    /// loop. No quirk bit.</summary>
    public static MoveRequest ForUi(CharacterController pc, List<Vector2Int> path, List<AoOThreatInfo> provokedAoOs, bool withdraw, float secondsPerStep, MoveAttempt attempt = null)
    {
        return new MoveRequest
        {
            Mover = pc,
            Kind = withdraw ? MoveKind.Withdraw : MoveKind.Move,
            Path = path,
            ProvokedAoOs = provokedAoOs,
            Destination = path != null && path.Count > 0 ? path[path.Count - 1] : (Vector2Int?)null,
            SecondsPerStep = secondsPerStep,
            Label = "AoO",
            AllowConvertStandard = true,
            Spend = withdraw ? MoveSpend.ExecutorOwned : MoveSpend.MoveAction,
            Quirks = MoveQuirk.None,
            CombatEndContext = "PCMovement.Incapacitated",
            PcRefusalText = true,
            Attempt = attempt
        };
    }

    /// <summary>An NPC, summon or compulsion move (one move action's budget) to <paramref name="destination"/>: spent before
    /// the first step as the PC's is (D3, PHB p.138; no path or a legality refusal spends nothing and sets
    /// <see cref="MoveAttempt.Refused"/>), walked by the segment walker (<see cref="MoveQuirk.AiSegmentLoop"/>).
    /// <paramref name="spend"/> None: the caller pays (no site since combat basics step 13).</summary>
    public static MoveRequest ForAI(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveSpend spend, MoveAttempt attempt = null)
    {
        return new MoveRequest
        {
            Mover = mover,
            Kind = MoveKind.Move,
            Destination = destination,
            SecondsPerStep = secondsPerStep,
            Label = "AoO",
            AllowConvertStandard = false,
            Spend = spend,
            Quirks = MoveQuirk.AiSegmentLoop,
            Attempt = attempt,
            // The AI tumbles past threats when its checks are likely (D3; combat basics step 14).
            Tumble = TumbleMode.AiDecides
        };
    }

    /// <summary>An NPC or compulsion withdraw to <paramref name="destination"/>, which pays its own action (<see cref="MoveSpend.ExecutorOwned"/>).</summary>
    public static MoveRequest ForAIWithdraw(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
    {
        MoveRequest r = ForAI(mover, destination, secondsPerStep, MoveSpend.ExecutorOwned, attempt);
        r.Kind = MoveKind.Withdraw;
        r.Label = "AoO (Withdraw)";
        return r;
    }

    /// <summary>
    /// The PC's run along the clicked straight <paramref name="path"/> (combat basics step 13, CMB-202): its own full-round
    /// action (<see cref="MoveSpend.ExecutorOwned"/>), spent before the first step, walked by the per-step loop.
    /// </summary>
    public static MoveRequest ForUiRun(CharacterController pc, List<Vector2Int> path, List<AoOThreatInfo> provokedAoOs, float secondsPerStep, MoveAttempt attempt = null)
        => ForUiFullRound(MoveKind.Run, pc, path, provokedAoOs, secondsPerStep, attempt);

    /// <summary><see cref="ForUiRun"/>, or with <see cref="MoveKind.MinimumMove"/> the PC's 5-foot full-round move.</summary>
    public static MoveRequest ForUiFullRound(MoveKind kind, CharacterController pc, List<Vector2Int> path, List<AoOThreatInfo> provokedAoOs, float secondsPerStep, MoveAttempt attempt = null)
    {
        MoveRequest r = ForUi(pc, path, provokedAoOs, withdraw: false, secondsPerStep, attempt);
        r.Kind = kind;
        r.Spend = MoveSpend.ExecutorOwned;
        r.AllowConvertStandard = false;
        r.Label = FullRoundLabel(kind);
        return r;
    }

    private static string FullRoundLabel(MoveKind kind) => kind == MoveKind.Run ? "AoO (Run)" : "AoO (5-ft move)";

    /// <summary>
    /// An NPC, summon or compulsion run to <paramref name="destination"/> (combat basics step 13: the frightened flight's
    /// run, AI-044): the straight line found by the executor (MovementService.FindRunPath), its own full-round action
    /// (<see cref="MoveSpend.ExecutorOwned"/>), walked by the segment walker.
    /// </summary>
    public static MoveRequest ForAIRun(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
        => ForAIFullRound(MoveKind.Run, mover, destination, secondsPerStep, attempt);

    /// <summary><see cref="ForAIRun"/>, or with <see cref="MoveKind.MinimumMove"/> the creature's 5-foot full-round move.</summary>
    public static MoveRequest ForAIFullRound(MoveKind kind, CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
    {
        MoveRequest r = ForAI(mover, destination, secondsPerStep, MoveSpend.ExecutorOwned, attempt);
        r.Kind = kind;
        r.Label = FullRoundLabel(kind);
        return r;
    }

    /// <summary>The standard action is converted when the move action is gone (the compulsion controllers' moves; the AI's
    /// second move of a turn, AIService.RunSecondMove).</summary>
    public MoveRequest ConvertingStandard()
    {
        AllowConvertStandard = true;
        return this;
    }

    /// <summary>The combat-log line shown once the move starts, never for a refused move (<see cref="StartLogLine"/>).</summary>
    public MoveRequest LoggingOnStart(string combatLogLine)
    {
        StartLogLine = combatLogLine;
        return this;
    }
}
