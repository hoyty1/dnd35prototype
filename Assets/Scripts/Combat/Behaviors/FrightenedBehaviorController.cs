using DND35.AI.Knowledge;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// D&D 3.5e Frightened behavior controller.
/// Frightened and panicked creatures must flee from their fear source when possible, PC or NPC: the AI turn calls it
/// for an NPC, GameManager.TryRunCompulsionTurn for a PC's forced turn (batch 12 step 7, owner decision 2026-10-23, Q1).
/// If they cannot flee, a frightened creature fights defensively (AI-044) and a panicked one cowers without attacking.
/// <see cref="Flee"/> is the one flight search, also used by turned creatures (AIService.ExecuteTurnedTurn).
/// </summary>
public sealed class FrightenedBehaviorController
{
    public sealed class FrightenedTurnDecision
    {
        public CharacterController CasterSource;
        public ConditionService.ActiveCondition Condition;
        public FrightenedConditionData FearData;
    }

    public bool TryBuildDecision(GameManager gameManager, CharacterController actor, out FrightenedTurnDecision decision)
    {
        decision = null;
        if (gameManager == null || actor == null || actor.Stats == null || actor.Stats.IsDead)
            return false;

        if (!actor.HasCondition(CombatConditionType.Frightened) && !actor.HasCondition(CombatConditionType.Panicked))
            return false;

        List<ConditionService.ActiveCondition> active = gameManager.GetActiveConditions(actor);
        if (active == null || active.Count == 0)
            return false;

        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null)
                continue;
            CombatConditionType normalized = ConditionRules.Normalize(condition.Type);
            if (normalized != CombatConditionType.Frightened && normalized != CombatConditionType.Panicked)
                continue;

            CharacterController source = condition.Source;
            FrightenedConditionData data = condition.Data as FrightenedConditionData;
            if (data != null)
            {
                data.RefreshRemainingRounds(condition.RemainingRounds);
                if (source == null)
                    source = data.Caster;
            }

            if (source == null && !string.IsNullOrWhiteSpace(condition.SourceName))
                source = FindCharacterByName(gameManager, condition.SourceName);

            decision = new FrightenedTurnDecision
            {
                CasterSource = source,
                Condition = condition,
                FearData = data
            };
            return true;
        }

        return false;
    }

    /// <summary>What a flight did this turn (<see cref="Flee"/>).</summary>
    public enum FlightOutcome
    {
        /// <summary>It moved away, or spent its action on a grapple escape attempt: the turn is used.</summary>
        Fled,
        /// <summary>No flight was possible: no cell farther from the source and no grapple to escape.</summary>
        Cornered,
        /// <summary>The fear's source is gone or dead; the fear ended and nothing was done.</summary>
        SourceGone
    }

    /// <summary>The outcome holder a caller passes to <see cref="ExecuteDecision"/> or <see cref="Flee"/>.</summary>
    public sealed class FlightResult
    {
        public FlightOutcome Outcome = FlightOutcome.Cornered;
    }

    /// <summary>
    /// The frightened or panicked creature's turn, PC or NPC: flee from the source (<see cref="Flee"/>); when cornered a
    /// frightened creature fights defensively (AI-044) and a panicked one cowers, does not attack and takes total defense
    /// (PHB glossary p.311; the catalog's shared action, CMB-179, D2). <paramref name="result"/> reports the outcome,
    /// so a PC's forced turn can give a cornered frightened PC its menu back (PHB p.310: it may fight).
    /// </summary>
    public IEnumerator ExecuteDecision(GameManager gameManager, CharacterController actor, FrightenedTurnDecision decision, FlightResult result = null)
    {
        result ??= new FlightResult();
        if (gameManager == null || actor == null || actor.Stats == null || decision == null)
            yield break;

        CharacterController source = decision.CasterSource;
        if (source == null || source.Stats == null || source.Stats.IsDead)
        {
            // GameManager.EvaluateTurnCompulsion already ends such a fear before the turn is decided (batch 12 step 7);
            // this stays as a safety net (CMB-178: not RAW, a fear outlasts its source).
            EndFearWithoutSource(gameManager, actor);
            result.Outcome = FlightOutcome.SourceGone;
            yield break;
        }

        bool isPanicked = actor.HasCondition(CombatConditionType.Panicked);
        string actorName = actor.Stats.CharacterName;

        // A panicked creature drops anything it holds (PHB glossary p.311): when Panicked is applied (ConditionManager) and,
        // as a backstop for anything it took up since, at the start of its panicked turn (batch 13 step 15, CMB-181): the
        // catalog's drop entry, PC or NPC; a readied shield is worn, not held (PHB p.143).
        if (isPanicked)
            DropHeldItemsInPanic(gameManager, actor);

        yield return gameManager.StartCoroutine(Flee(gameManager, actor, source, isPanicked ? " (Panicked!)" : string.Empty, result));
        if (result.Outcome != FlightOutcome.Cornered)
            yield break;

        if (isPanicked)
        {
            gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😰", $"{PartyLog.Who(actor, actorName)} is cornered and cowers in panic, unable to attack."));
            // It cowers "typically using the total defense action" (PHB p.311): the shared catalog action, PC or NPC, not
            // the Cowering condition (p.307), whose "no actions" would forbid the action the text names (delegated RAW
            // reading 2026-10-29, D2; CMB-179). Refused, with nothing spent, when no standard action is left. "Typically":
            // a disabled creature that the strenuous standard action would drop to dying (PHB p.145) only cowers, since the
            // dodge bonus would be lost at once with its Dexterity bonus (delegated RAW reading 2026-10-29, D2).
            actor.CurrentTurnStart.CorneredInPanic = true;
            if (!actor.StrenuousActWouldLeaveDying())
            {
                var totalDefense = new ActionOutcome();
                yield return gameManager.RunAIAction(ActionContext.For(ActionIds.TotalDefense, actor, ActorSource.AI), totalDefense);
            }
        }
        else
        {
            actor.SetFightingDefensively(true);
            gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🛡", $"{PartyLog.Who(actor, actorName)} is cornered by fear and fights defensively."));
        }
        yield return CombatPacing.Wait(0.25f);
    }

    /// <summary>
    /// The panicked creature's turn-start drop (PHB p.311; CMB-181), a backstop to the drop when Panicked is applied
    /// (ConditionManager.OnConditionApplied): everything it holds, through the drop entry's "all-held" variant
    /// (GameManager.RunAIActionNow; a forced turn's choices are the AI's, C7). A readied shield is strapped on, not held, so
    /// it stays (delegated RAW reading 2026-10-29, PHB p.143). Nothing happens when it holds nothing.
    /// </summary>
    public static void DropHeldItemsInPanic(GameManager gameManager, CharacterController actor)
    {
        if (gameManager == null || actor == null)
            return;
        var ctx = ActionContext.For(ActionIds.DropItem, actor, ActorSource.AI);
        ctx.Variant = EquipmentActionRules.VariantAllHeld;
        if (!ctx.Definition.Executor.CanExecute(ctx).Ok)
            return;
        gameManager.RunAIActionNow(ctx);
    }

    /// <summary>
    /// Ends a fear whose source is gone or dead (the existing shortcut, CMB-178), with its log line. Shared by the turn
    /// start (GameManager.EvaluateTurnCompulsion) and <see cref="ExecuteDecision"/>.
    /// </summary>
    public static void EndFearWithoutSource(GameManager gameManager, CharacterController actor)
    {
        if (gameManager == null || actor == null || actor.Stats == null)
            return;
        gameManager.RemoveCondition(actor, CombatConditionType.Frightened);
        gameManager.RemoveCondition(actor, CombatConditionType.Panicked);
        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("😌", $"{PartyLog.Who(actor)} is no longer frightened."));
    }

    /// <summary>
    /// The one flight of a creature that must flee from <paramref name="source"/>, PC or NPC: frightened, panicked
    /// (PHB glossary p.310-311) or turned (PHB p.159, "by the best and fastest means available"; AIService.ExecuteTurnedTurn).
    /// A grappling creature first tries to escape the grapple (the shared AI escape, GameManager.RunGrappleEscapeForFlight;
    /// PHB p.156: escaping is its only way to flee), then flees with what is left. Otherwise by the fastest means: a run
    /// (the catalog's run, four times speed in a straight line, combat basics step 13, AI-044) when it ends strictly farther
    /// from the source than the best withdraw, else a withdraw (a full-round action, the first square does not provoke),
    /// else one move action (a standard action converted to a move counts, so a creature that stood up still flees). <paramref name="result"/> is Fled when it moved or tried to
    /// escape, Cornered when it could do neither.
    /// </summary>
    public static IEnumerator Flee(GameManager gameManager, CharacterController actor, CharacterController source, string logSuffix, FlightResult result)
    {
        result ??= new FlightResult();
        result.Outcome = FlightOutcome.Cornered;
        if (gameManager == null || actor == null || actor.Stats == null || source == null || source.Stats == null)
            yield break;

        logSuffix ??= string.Empty;
        string actorName = actor.Stats.CharacterName;
        string sourceName = source.Stats.CharacterName;

        if (actor.IsGrappling())
        {
            result.Outcome = FlightOutcome.Fled;
            yield return gameManager.StartCoroutine(gameManager.RunGrappleEscapeForFlight(actor));
            if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || actor.IsGrappling() || !actor.CanTakeTurnActions())
                yield break;
            // Free of the grapple: flee on with the actions left.
        }

        int currentDistance = SquareGridUtils.GetDistance(actor.GridPosition, source.GridPosition);

        // The fastest means (PHB p.159 "best and fastest", p.311 "at top speed", p.310 "as best it can"; combat basics step
        // 13, AI-044): the farthest cell a withdraw reaches and the farthest a run reaches, through the shared movement
        // legality (PHB p.143-144, GRID-019, GRID-022; the run never entangled, fatigued, blinded, limited to one action,
        // resting after its limit or after a 5-foot step). It runs when the run ends strictly farther from the source;
        // otherwise it withdraws (its first square provokes from no seen foe). Delegated RAW reading 2026-12-20.
        SquareCell withdrawCell = null, runCell = null;
        int withdrawDistance = currentDistance, runDistance = currentDistance;
        if (actor.Actions != null && MovementService.CanStartMovement(actor, MovementService.WithdrawKindFor(actor)).Ok)
            withdrawCell = FindBestFleeCellScored(gameManager, actor, source.GridPosition, withdraw: true, running: false, currentDistance, -1, null, out withdrawDistance);
        if (actor.Actions != null && MovementService.CanStartMovement(actor, MoveKind.Run).Ok)
            runCell = FindBestFleeCellScored(gameManager, actor, source.GridPosition, withdraw: false, running: true, currentDistance, -1, null, out runDistance);
        if (withdrawCell != null && withdrawCell.Coords == actor.GridPosition)
            withdrawCell = null;
        if (runCell != null && (runCell.Coords == actor.GridPosition || (withdrawCell != null && runDistance <= withdrawDistance)))
            runCell = null;

        if (runCell != null)
        {
            // The run (a full-round action at four times speed in a straight line, paid by the executor; RunRules).
            var runAttempt = new MoveAttempt();
            yield return gameManager.StartCoroutine(
                gameManager.ExecuteRunMovementForAI(actor, runCell.Coords, gameManager.GetPlayerMoveSecondsPerStepForAI(), runAttempt));
            if (runAttempt.Started)
            {
                result.Outcome = FlightOutcome.Fled;
                if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                    yield break; // dropped by an attack of opportunity on the way (CMB-073)
                gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("", $"😱 {PartyLog.Who(actor, actorName)} runs from {PartyLog.Who(source, sourceName)} in terror.{logSuffix}"));
                yield return CombatPacing.Wait(0.35f);
                yield break;
            }
            if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                yield break;
            // Refused before its first step (the line, the Constitution limit): nothing spent; withdraw or move below.
        }

        if (withdrawCell != null)
        {
            var withdrawAttempt = new MoveAttempt();
            yield return gameManager.StartCoroutine(
                gameManager.ExecuteWithdrawMovementForAI(actor, withdrawCell.Coords, gameManager.GetPlayerMoveSecondsPerStepForAI(), withdrawAttempt));

            if (withdrawAttempt.Started)
            {
                result.Outcome = FlightOutcome.Fled;
                gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("", $"😱 {PartyLog.Who(actor, actorName)} flees in terror from {PartyLog.Who(source, sourceName)}.{logSuffix}"));
                yield return CombatPacing.Wait(0.35f);
                yield break;
            }
            if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                yield break;
        }

        if (HasAnyMoveAction(actor) && !actor.Stats.MovementBlockedByCondition)
        {
            SquareCell fleeCell = FindBestFleeCell(gameManager, actor, source.GridPosition, withdraw: false, running: false, currentDistance);
            if (fleeCell != null && fleeCell.Coords != actor.GridPosition)
            {
                result.Outcome = FlightOutcome.Fled;
                var fleeAttempt = new MoveAttempt();
                yield return gameManager.StartCoroutine(
                    gameManager.MoveCharacterAlongComputedPathForAI(
                        MoveRequest.ForAI(actor, fleeCell.Coords, gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, fleeAttempt)
                            .ConvertingStandard()));
                if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                    yield break; // dropped by an attack of opportunity on the way (CMB-073)

                if (fleeAttempt.Refused)
                {
                    result.Outcome = FlightOutcome.Cornered; // refused before the first step (no path, or the shared legality): nothing spent
                    yield break;
                }

                // The executor spent the move action (or converted the standard action) before the first step (D3); a
                // flight stopped on the way stays spent.
                gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😱", $"{PartyLog.Who(actor, actorName)} runs from {PartyLog.Who(source, sourceName)} in terror!{logSuffix}"));
                yield return CombatPacing.Wait(0.35f);
                yield break;
            }
        }

        // No square within a move action's speed: 5 ft. as a full-round action (PHB p.163; MinimumMoveRules, batch 17 step 4b).
        if (MovementService.CanStartMovement(actor, MoveKind.MinimumMove).Ok)
        {
            Vector2Int? square = MinimumMoveRules.BestSquare(actor,
                c => MoveAttackMoveRules.DistanceFrom(actor, c, actor.ElevationFeet, source, chebyshev: false),
                actor.GetMinimumDistanceToTarget(source, chebyshev: false));
            if (square.HasValue)
            {
                var slowAttempt = new MoveAttempt();
                yield return gameManager.StartCoroutine(
                    gameManager.ExecuteMinimumMoveForAI(actor, square.Value, gameManager.GetPlayerMoveSecondsPerStepForAI(), slowAttempt));
                if (slowAttempt.Started)
                    result.Outcome = FlightOutcome.Fled;
                yield return CombatPacing.Wait(0.35f);
            }
        }
    }

    /// <summary>
    /// The best cell a flight from <paramref name="sourcePos"/> can reach this action: farther from the source than
    /// <paramref name="currentDistance"/>, open, with a path within the move's range (fewest attacks of opportunity among
    /// the farthest). <paramref name="rangeOverride"/> (squares, when 0 or more) replaces the creature's current move range:
    /// the range a prone creature will have once it stands (FlightRules.HasMoveFlight, D15); <paramref name="accept"/>, when
    /// given, must accept the cell too (FlightRules: farther from every flight source). Pure. GrappleDamageRulesTests
    /// reflects on it (TST-006).
    /// </summary>
    internal static SquareCell FindBestFleeCell(
        GameManager gameManager,
        CharacterController actor,
        Vector2Int sourcePos,
        bool withdraw,
        bool running,
        int currentDistance,
        int rangeOverride = -1,
        System.Func<Vector2Int, bool> accept = null)
        => FindBestFleeCellScored(gameManager, actor, sourcePos, withdraw, running, currentDistance, rangeOverride, accept, out _);

    /// <summary>
    /// <see cref="FindBestFleeCell"/>, with the best cell's distance from <paramref name="sourcePos"/> in
    /// <paramref name="bestDistance"/> (<paramref name="currentDistance"/> when none). With <paramref name="running"/> the
    /// cells are those a run reaches (combat basics step 13): the run budget (RunRules.BudgetSquares; or
    /// <paramref name="rangeOverride"/>) and the run's straight line (GameManager.FindRunPath, R5).
    /// </summary>
    internal static SquareCell FindBestFleeCellScored(
        GameManager gameManager,
        CharacterController actor,
        Vector2Int sourcePos,
        bool withdraw,
        bool running,
        int currentDistance,
        int rangeOverride,
        System.Func<Vector2Int, bool> accept,
        out int bestDistance)
    {
        bestDistance = currentDistance;
        if (gameManager == null || gameManager.Grid == null || actor == null || actor.Stats == null)
            return null;

        int moveRange = rangeOverride >= 0 ? rangeOverride : (running ? gameManager.GetRunMoveRangeSquares(actor) : gameManager.GetCurrentMoveRangeSquares(actor));
        int maxRange = withdraw
            ? Mathf.Max(0, gameManager.GetWithdrawMoveRangeSquares(actor)) // speed for a Restricted Withdraw (PHB p.144)
            : Mathf.Max(0, moveRange);

        List<SquareCell> candidates = gameManager.Grid.GetCellsInRange(actor.GridPosition, maxRange);
        SquareCell best = null;
        int bestProvokes = int.MaxValue;
        // Between squares as far away it goes where the fewest creatures it sees strike at it (batch 17 step 18).
        List<CharacterController> seen = KnowledgeService.RulesRoster(actor);
        MoveSearch moves = gameManager.OpenMoveSearch(actor, avoidThreats: false, maxRangeOverride: maxRange, suppressFirstSquareAoO: withdraw, attackers: seen);

        for (int i = 0; i < candidates.Count; i++)
        {
            SquareCell cell = candidates[i];
            if (cell == null || cell.Coords == actor.GridPosition)
                continue;

            int candidateDistance = SquareGridUtils.GetDistance(cell.Coords, sourcePos);
            if (candidateDistance <= currentDistance)
                continue;
            if (accept != null && !accept(cell.Coords))
                continue;

            if (!gameManager.Grid.CanPlaceCreature(cell.Coords, actor.GetVisualSquaresOccupied(), actor))
                continue;

            AoOPathResult pathResult = running
                ? gameManager.FindRunPath(actor, cell.Coords, maxRange, out _, seen)
                : moves.FindPath(cell.Coords);

            if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                continue;

            int provokes = pathResult.ProvokedAoOs != null ? pathResult.ProvokedAoOs.Count : 0;
            if (candidateDistance > bestDistance || (candidateDistance == bestDistance && provokes < bestProvokes))
            {
                best = cell;
                bestDistance = candidateDistance;
                bestProvokes = provokes;
            }
        }

        return best;
    }

    private static CharacterController FindCharacterByName(GameManager gameManager, string characterName)
    {
        if (gameManager == null || string.IsNullOrWhiteSpace(characterName))
            return null;

        List<CharacterController> all = gameManager.GetCombatantsForRules();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (string.Equals(candidate.Stats.CharacterName, characterName, System.StringComparison.Ordinal))
                return candidate;
        }

        return null;
    }

    private static bool HasAnyMoveAction(CharacterController actor)
    {
        if (actor == null || actor.Actions == null)
            return false;

        return actor.Actions.HasMoveAction || actor.Actions.CanConvertStandardToMove;
    }

}
