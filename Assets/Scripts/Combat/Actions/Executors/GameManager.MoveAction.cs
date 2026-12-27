using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the one move executor of both sides (batch 13 step 9; since step 10 every move is spent before its first step, D3). The PC's move
/// and withdraw (GameManager.ExecuteMovement, through the catalog's move and withdraw entries and RunPlayerAction) and the
/// AI's (the *ForAI move wrappers, through RunAIAction) all run <see cref="ExecuteMoveAction"/>. No UI follow-up here: the
/// entries' UiAfter (ShowChoices) and the runner continue the PC's turn; ActionCatalogTests scans this file.
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// Runs one movement request, in order (D3, batch 13 step 10: a move action is spent when the movement starts, for both
    /// sides; delegated RAW reading of PHB p.138, an action is taken and then resolved):
    /// <list type="number">
    /// <item>the shared movement legality (<see cref="MovementService.CanStartMovement"/>; a refusal is logged, sets
    /// <see cref="MoveAttempt.Refused"/> and spends nothing);</item>
    /// <item>the path: the request's own (the PC's click), or one found to its destination within the move's budget (none,
    /// or nowhere to go: refused with <see cref="MoveAttempt.NoPath"/>, a Debug.Log line only, nothing spent);</item>
    /// <item>on a chosen flight (D15, batch 13 step 20), the destination must end farther from every flight source
    /// (<see cref="FlightRules.DestinationRefusal"/>; refused with nothing spent);</item>
    /// <item>the spend before the first step (the move action, or the standard action converted; the withdraw's own
    /// action; nothing for <see cref="MoveSpend.None"/>); a spend that fails refuses the move;</item>
    /// <item>the request's <see cref="MoveRequest.StartLogLine"/>, then the walk: the PC's per-step loop, or the AI's
    /// segment walker under <see cref="MoveQuirk.AiSegmentLoop"/>; both resolve each attack of opportunity before the step
    /// that provokes it (PHB p.137). A walk stopped on the way (an AoO, a zone, a step hook) stays spent;</item>
    /// <item>a walk stopped where the mover may not end its movement puts it back in a legal space
    /// (<see cref="EndMoveInLegalSpace"/>, PHB p.148).</item>
    /// </list>
    /// It never continues the UI and reads no controller flag: the same request walks the same way for any mover. The
    /// attempt record is <see cref="MoveRequest.Attempt"/> (made here when null). A run (<see cref="MoveRequest.IsRun"/>,
    /// combat basics step 13, CMB-202) takes the same steps with its own: the run legality, a level move only, the straight
    /// line (<see cref="FindRunPath"/>) within the run budget (<see cref="RunRules.BudgetSquares"/>), the Constitution
    /// limit before the spend (<see cref="RunRules.TryKeepRunning"/>), its full-round action, then
    /// <see cref="RunRules.OnRunStarted"/> (the Running condition) before the walk. The 5-foot move of a creature too slow
    /// for a square (<see cref="MoveRequest.IsMinimumMove"/>, batch 17 step 4b, PHB p.163) goes the same way with its one
    /// square (<see cref="MinimumMoveRules.FindPath"/>), whatever it costs.
    /// </summary>
    internal IEnumerator ExecuteMoveAction(MoveRequest req)
    {
        if (req == null)
            yield break;
        // The request's own record is the one attempt (made here when the caller gave none); callers read req.Attempt.
        if (req.Attempt == null)
            req.Attempt = new MoveAttempt();
        MoveAttempt attempt = req.Attempt;
        CharacterController mover = req.Mover;
        if (mover == null || mover.Stats == null)
            yield break;

        bool withdraw = req.IsWithdraw;
        // A run (combat basics step 13, CMB-202; PHB p.144): a straight line within four (or three, or five) times the
        // speed, its own full-round action, the Constitution limit before the spend (RunRules).
        bool run = req.IsRun;
        // The 5-foot full-round move of a creature too slow for a square (batch 17 step 4b, PHB p.163).
        bool minimum = req.IsMinimumMove;
        bool fullRound = run || minimum;
        string what = withdraw ? "withdraw" : run ? "run" : "move";
        bool searchPath = req.Path == null;
        // A move that changes height (batch 16 step 7, DC9): the PC's Up and Down, a scripted fly step. Its own square is
        // somewhere to go then (a climb or dive in place).
        bool changesHeight = req.ChangesHeight;

        // An AI move to nowhere (no grid, no destination, its own square) moves nothing: refused, nothing spent (D3).
        if (searchPath && (Grid == null || !req.Destination.HasValue || (req.Destination.Value == mover.GridPosition && !changesHeight)))
        {
            RecordNoPath(mover, what, "nowhere to go", attempt);
            yield break;
        }

        // 1. The shared movement legality (batch 12 step 22, GRID-019, GRID-022): no ordinary movement after a 5-foot
        // step (PHB p.144), while prone or grappling, or with no action left; a withdraw is a full-round action or a
        // Restricted Withdraw, never blinded (PHB p.143-144).
        MoveKind legalityKind = withdraw ? MovementService.WithdrawKindFor(mover) : fullRound ? req.Kind : MoveKind.Move;
        // The second leg of a split move (combat basics step 18) has its move action paid by the first leg (ActionPaid).
        Legality legal = MovementService.CanStartMovement(mover, legalityKind, actionPaid: req.ActionPaid && !withdraw && !fullRound);
        if (!legal.Ok)
        {
            RecordRefusedMovement(mover, what, legal.Reason, attempt);
            yield break;
        }

        // A height change needs a creature that moves by flying (AerialMovementRules.MovesByFlying, the predicate the PC's Up
        // and Down and the AI's height choice read; batch 16 step 8 review): on the ground a flier whose land speed is the
        // faster moves on land (DR7), so its move budget is its land speed and it has no height to choose.
        if (changesHeight && AerialMovementRules.CanFly(mover.Stats) && !AerialMovementRules.MovesByFlying(mover))
        {
            RecordRefusedMovement(mover, what, "it moves on land here (its land speed is the faster, DR7): no height to choose", attempt);
            yield break;
        }

        // A run is level (R11): a climb or dive would bend its straight line, so a flier runs at its own height (MM p.312).
        if (run && changesHeight)
        {
            RecordRefusedMovement(mover, what, "a run keeps a straight line: no climb or dive while running (MM p.312)", attempt);
            yield break;
        }

        if (minimum && changesHeight)
        {
            RecordRefusedMovement(mover, what, "its 5 ft. as a full-round action are level (PHB p.163)", attempt);
            yield break;
        }

        // Tumble (combat basics step 14, CMB-027; PHB p.84): only an ordinary move by a trained creature that its armor or
        // load does not slow. A named tumble that cannot be made is refused with nothing spent; the AI's choice is made
        // once the path is known (below) and is simply none here.
        TumbleMode tumble = req.Tumble;
        if (req.TumblesExplicitly)
        {
            string tumbleRefusal = TumbleRules.MoveRefusal(mover, legalityKind);
            if (tumbleRefusal != null)
            {
                RecordRefusedMovement(mover, "tumble", tumbleRefusal, attempt);
                yield break;
            }
        }
        else if (tumble == TumbleMode.AiDecides && TumbleRules.MoveRefusal(mover, legalityKind) != null)
            tumble = TumbleMode.None;

        // A landed flier takes off as part of its fly move (batch 16 step 7, DMG p.20), before its route is found; put back
        // down if the move is refused before its first step.
        bool tookOff = AerialMovementRules.TakeOff(mover);

        // 2. The path. The budget is read before anything is spent: a Restricted Withdraw spends the single action.
        int budget = withdraw ? GetWithdrawMoveRangeSquares(mover) : run ? GetRunMoveRangeSquares(mover) : GetCurrentMoveRangeSquares(mover);
        // A leg of a split move (combat basics step 18): its own share of the speed, never more than the move's budget.
        if (req.BudgetSquares.HasValue)
            budget = Mathf.Min(budget, Mathf.Max(0, req.BudgetSquares.Value));
        // The whole move action's budget, before a tumble at half speed halves it (PHB p.84; the AI's choice reads it).
        int fullMoveBudget = budget;
        int oneMoveSquares = GetCurrentMoveRangeSquares(mover); // its speed, before the walk can change it (NoticeRules.PaceOf)
        budget = TumbleRules.BudgetSquares(budget, tumble);
        List<Vector2Int> path = req.Path;
        List<AoOThreatInfo> provokedAoOs = req.ProvokedAoOs;
        FlightPlan plan = req.Plan;
        if (fullRound)
        {
            // The run's straight line (MovementService.FindRunPath, R5, R11), or the one square of a creature too slow for it
            // (MinimumMoveRules), found again for the PC's clicked way too: refused with nothing spent when it is not open.
            Vector2Int fullRoundDestination = path != null && path.Count > 0 ? path[path.Count - 1] : (req.Destination ?? mover.GridPosition);
            AoOPathResult line = FindFullRoundPath(mover, req.Kind, fullRoundDestination, out string lineRefusal);
            if (line == null || line.Path == null || line.Path.Count == 0)
            {
                RecordRefusedMovement(mover, what, lineRefusal, attempt);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
            path = line.Path;
            provokedAoOs = line.ProvokedAoOs;
            plan = null;
            searchPath = false;
            if (minimum)
                budget = MinimumMoveRules.StepCostSquares(mover, path[0]); // its one square, whatever that costs
        }
        if (changesHeight && (searchPath || plan == null))
        {
            // The flight's route, heights and cost (MovementService.FindFlightPath; R12): refused with nothing spent when
            // the height cannot be reached, the flight costs more than the budget or a space is in the way at its height.
            Vector2Int flightDestination = searchPath ? req.Destination.Value : (path != null && path.Count > 0 ? path[path.Count - 1] : mover.GridPosition);
            AoOPathResult flight = _movementService != null && budget > 0
                ? _movementService.FindFlightPath(mover, flightDestination, req.DestinationElevationFeet.Value, budget, avoidThreats: false, suppressFirstSquareAoO: withdraw, out plan)
                : null;
            if (flight == null || flight.Path == null || plan == null || !plan.Ok)
            {
                string flightReason = plan != null && !string.IsNullOrEmpty(plan.Refusal) ? plan.Refusal : (budget > 0 ? "no valid path" : "no movement left this action");
                if (flightReason == "no valid path" || budget <= 0)
                    RecordNoPath(mover, what, flightReason, attempt);
                else
                    RecordRefusedMovement(mover, what, flightReason, attempt);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
            path = flight.Path;
            provokedAoOs = flight.ProvokedAoOs;
            searchPath = false;
        }
        if (searchPath)
        {
            path = null;
            provokedAoOs = null;
            // Prone, entangled in a web or otherwise unable to move (CMB-074): nowhere to go.
            if (budget > 0)
            {
                // A withdraw's start square provokes from no enemy the mover can see (suppressFirstSquareAoO, the startSpace
                // rule in ThreatSystem.AnalyzePathForAoOs, CharacterController.CanVisuallyPerceive, PHB p.143, DMG p.29,
                // GRID-021); the rest provoke as any movement does (PHB p.137, CMB-073).
                // A named tumble may pass through an enemy's space when no other route reaches (MovementService.FindTumblePath,
                // PHB p.84); the AI's route never does (D3).
                AoOPathResult pathResult = _movementService != null
                    ? (withdraw
                        ? _movementService.FindPath(mover, req.Destination.Value, avoidThreats: false, maxRangeOverride: budget,
                            allowThroughAllies: true, allowThroughEnemies: false, suppressFirstSquareAoO: true)
                        : req.TumblesExplicitly
                            ? _movementService.FindTumblePath(mover, req.Destination.Value, avoidThreats: false, maxRange: budget)
                            : _movementService.FindPath(mover, req.Destination.Value, avoidThreats: false, maxRangeOverride: budget))
                    : Grid.FindPathAoOAware(mover.GridPosition, req.Destination.Value, null, budget, mover.GetVisualSquaresOccupied(), mover);
                if (pathResult != null && pathResult.Path != null && pathResult.Path.Count > 0)
                {
                    path = pathResult.Path;
                    provokedAoOs = pathResult.ProvokedAoOs;
                }
                else if (!withdraw)
                {
                    // No valid path (a Wall of Ice or another obstacle): nothing moves.
                    Debug.Log($"[Movement] ExecuteMoveAction: no valid path to {req.Destination.Value} for {mover.Stats.CharacterName}. Movement blocked.");
                }
            }
        }

        // A climb or dive in place has an empty route (batch 16 step 7).
        bool inPlace = changesHeight && plan != null && plan.Ok && path != null && path.Count == 0;
        if ((path == null || path.Count == 0) && !inPlace)
        {
            // Refused before the first step (D3): nothing spent; the caller goes on to its next choice.
            RecordNoPath(mover, what, budget > 0 ? "no valid path" : "no movement left this action", attempt);
            AerialMovementRules.Reland(mover, tookOff);
            yield break;
        }

        // 2b. A chosen flight (D15, batch 13 step 20; FlightRules.DestinationRefusal): every move ends farther from every
        // source of the fear or the turning. Refused before the spend, so nothing is spent.
        string flightRefusal = FlightRules.DestinationRefusal(mover, inPlace ? mover.GridPosition : path[path.Count - 1]);
        if (flightRefusal != null)
        {
            RecordRefusedMovement(mover, what, flightRefusal, attempt);
            AerialMovementRules.Reland(mover, tookOff);
            yield break;
        }

        // 2b'. The AI's choice to tumble (D3, combat basics step 14): past threats on its route, when every check is likely.
        if (tumble == TumbleMode.AiDecides)
        {
            int cost = inPlace || (plan != null && plan.ChangesHeight)
                ? (plan != null ? plan.CostSquares : 0)
                : SquareGridUtils.CalculatePathCost(mover, mover.GridPosition, path);
            tumble = inPlace ? TumbleMode.None
                : AiTumbleChoice.Choose(mover, path, plan != null && plan.ChangesHeight ? plan.ElevationsFeet : null, provokedAoOs, fullMoveBudget, cost);
            budget = TumbleRules.BudgetSquares(fullMoveBudget, tumble);
        }

        // 2c. The run's Constitution limit (PHB p.144, MM p.312): past rounds equal to its Constitution score a check each
        // round; a failure refuses the run with nothing spent and starts the minute's rest (RunRules.TryKeepRunning).
        if (run)
        {
            bool keepsRunning = RunRules.TryKeepRunning(mover, out string runCheckLine);
            if (!keepsRunning)
            {
                RecordRefusedMovement(mover, what, "too tired to run on (a failed Constitution check)", attempt, runCheckLine, preformatted: true);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
            if (!string.IsNullOrEmpty(runCheckLine))
                CombatUI?.ShowCombatLog(runCheckLine);
        }

        // 3. The spend before the first step (D3, for both sides).
        if (fullRound)
        {
            // The run's full-round action (PHB p.144), or the too slow creature's (PHB p.163), re-checked by the shared legality.
            if (!TrySpendFullRoundMove(mover, req.Kind, out string fullRoundRefusal))
            {
                RecordRefusedMovement(mover, what, fullRoundRefusal, attempt,
                    req.PcRefusalText ? $"{mover.Stats.CharacterName} cannot {what}: {fullRoundRefusal}." : null);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
        }
        else if (req.Spend == MoveSpend.ExecutorOwned)
        {
            // The full-round action, or a Restricted Withdraw's standard action (the shared legality, GRID-022).
            if (!TrySpendWithdrawAction(mover, out string withdrawRefusal))
            {
                RecordRefusedMovement(mover, what, withdrawRefusal, attempt,
                    req.PcRefusalText ? $"{mover.Stats.CharacterName} cannot complete Withdraw: {withdrawRefusal}." : null);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
        }
        else if (req.Spend == MoveSpend.MoveAction)
        {
            if (!SpendMoveForMovement(mover, req.AllowConvertStandard))
            {
                RecordRefusedMovement(mover, what, "no action available for movement", attempt,
                    req.PcRefusalText ? $"{mover.Stats.CharacterName} has no action available for movement." : null);
                AerialMovementRules.Reland(mover, tookOff);
                yield break;
            }
        }

        attempt.Started = true;
        if (withdraw)
            mover.IsWithdrawing = true;
        if (run)
        {
            // One more round run in a row, and no Dexterity bonus to AC until its next turn without the Run feat (RunRules).
            RunRules.OnRunStarted(mover, this);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏃", $"{PartyLog.Who(mover)} runs ({RunRules.Multiplier(mover)}x speed, up to {budget * 5} ft. in a straight line){(RunRules.KeepsDexterityWhileRunning(mover) ? " and keeps its Dexterity bonus (Run feat)" : ", losing its Dexterity bonus to AC")}."));
        }
        if (minimum)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🐌", $"{PartyLog.Who(mover)} is too slow for a whole square and takes a full-round action to move 5 ft. (PHB p.163)."));
        if (!string.IsNullOrEmpty(req.StartLogLine))
            CombatUI?.ShowCombatLog(req.StartLogLine);
        // A tumbling move (PHB p.84): its checks are made at the movement attack-of-opportunity point while it walks.
        mover.ActiveTumble = tumble == TumbleMode.HalfSpeed || tumble == TumbleMode.Accelerated ? new TumbleMove(tumble) : null;
        if (mover.ActiveTumble != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🤸", $"{PartyLog.Who(mover)} tumbles {(tumble == TumbleMode.HalfSpeed ? $"at half speed (up to {budget * 5} ft.)" : $"at full speed, -10 on its Tumble checks (up to {budget * 5} ft.)")} (PHB p.84)."));

        // 4. The walk (every exit below clears ActiveTumble).
        Vector2Int walkStart = mover.GridPosition;
        if (inPlace)
        {
            // A climb or dive in place (batch 16 step 7): the attacks of opportunity for leaving the squares it held at the
            // old height resolve first (PHB p.137; ThreatSystem.AnalyzePathForAoOs), then it changes height.
            var inPlaceOutcome = new MovementAoOStepOutcome();
            yield return StartCoroutine(ResolveMovementAoOsBeforeStep(mover, provokedAoOs, 0, req.Label, 0.5f, inPlaceOutcome));
            if (inPlaceOutcome.StopMovement)
            {
                attempt.Incapacitated = inPlaceOutcome.Incapacitated;
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", MovementStopText(mover, inPlaceOutcome.Reason, inPlaceOutcome.NoAttackMade)));
                mover.ActiveTumble = null;
                if (attempt.Incapacitated && !string.IsNullOrEmpty(req.CombatEndContext))
                    EvaluateCombatEnd(req.CombatEndContext);
                yield break;
            }
            mover.ActiveTumble = null;
            mover.FlyInPlace(plan.EndFeet);
            attempt.SpentSquares = SpentSquaresOnRoute(mover, walkStart, path, plan, inPlace: true);
            MovePace pace = NoticeRules.PaceOf(req.Kind, req.EarlierLegSquares + attempt.SpentSquares, oneMoveSquares);
            NoticeRules.Moved(mover, pace);
            HidingRules.AfterMove(mover, pace);
            RecordUnspentFlight(mover, walkStart, path, plan, budget, inPlace: true);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪽", $"{PartyLog.Who(mover)} {(plan.ClimbSquares > 0 ? "climbs" : "dives")}{PartyLog.Place(mover, $" to {plan.EndFeet} ft.")} ({plan.CostSquares * 5} ft. of movement)."));
            UpdateAllStatsUI();
            InvalidatePreviewThreats();
            // A climb or dive in place enters new squares at its new height (combat basics step 16): the readied actions
            // watching it (T1, T4) fire there.
            var inPlaceReady = new MovementAoOStepOutcome();
            yield return StartCoroutine(ResolveReadiedAtMoveEnd(mover, inPlaceReady, 0.5f));
            if (inPlaceReady.StopMovement)
            {
                attempt.Incapacitated = inPlaceReady.Incapacitated;
                if (!string.IsNullOrEmpty(req.CombatEndContext))
                    EvaluateCombatEnd(req.CombatEndContext);
            }
            yield break;
        }
        if (req.Has(MoveQuirk.AiSegmentLoop))
        {
            var moveOutcome = new MovementAoOStepOutcome();
            yield return StartCoroutine(ExecutePathWithMovementAoOs(mover, path, provokedAoOs, req.SecondsPerStep, req.Label, moveOutcome,
                withdraw ? MovementService.WithdrawKindFor(mover) : fullRound ? req.Kind : MoveKind.Move, plan != null && plan.ChangesHeight ? plan.ElevationsFeet : null));
            attempt.Incapacitated = moveOutcome.Incapacitated;

            CheckTurnUndeadProximityBreakingForMover(mover);
            PruneTurnUndeadTrackers();
        }
        else
        {
            IEnumerator walk = ExecuteMovement(req, path, provokedAoOs, budget, attempt, plan != null && plan.ChangesHeight ? plan : null);
            while (walk.MoveNext())
                yield return walk.Current;
        }
        mover.ActiveTumble = null;
        // The movement spent is that of the route walked, so it is read before the mover may be put back.
        attempt.SpentSquares = SpentSquaresOnRoute(mover, walkStart, path, plan != null && plan.ChangesHeight ? plan : null, inPlace: false);
        RecordUnspentFlight(mover, walkStart, path, plan != null && plan.ChangesHeight ? plan : null, budget, inPlace: false);
        // How loud the walk was (PHB p.79): more than half its speed is a full move.
        MovePace walked = NoticeRules.PaceOf(req.Kind, req.EarlierLegSquares + attempt.SpentSquares, withdraw ? fullMoveBudget : oneMoveSquares);
        if (attempt.SpentSquares > 0)
            NoticeRules.Moved(mover, walked);
        // A move that stopped in a square it may not end in (an attack of opportunity, a readied action, a failed Tumble
        // check, a refused step, the budget) goes back to a legal one (PHB p.148), for both walkers alike.
        EndMoveInLegalSpace(mover, walkStart, path);
        if (attempt.SpentSquares > 0)
            HidingRules.AfterMove(mover, walked); // from where it stands now (PHB p.76; batch 17 step 10)
    }

    /// <summary>
    /// The end of every ordinary move, withdraw, run, tumble, overrun, charge and grapple move, for PCs and NPCs alike (PHB
    /// p.148, Accidentally Ending Movement in an Illegal Space; GRID-029): when the mover stopped where its whole space may
    /// not end its movement (<see cref="SharesSpaceIllegally"/>: an ally's square it passed, or an enemy's space it tumbled or
    /// overran into, before an attack of opportunity, a readied action, a refused step, a failed check or the budget stopped
    /// it), it is put in the last legal space of the path it held (the start at the latest), or in the closest legal one when
    /// one is strictly closer; ties go to a space nobody is in, then to open ground (<see cref="FallbackSpaceTier"/>), then to
    /// the space nearest the last legal one. A space behind a wall it could not cross is as far as the way round it. No attack
    /// of opportunity and no movement is spent. A mover still in its start square is left there (the CMB-153 shared start); one
    /// whose start was shared too goes to the closest legal space. A dead mover occupies no square and stays (a charger does not:
    /// its charge ends with no overlap at all).
    /// Its own grapple or hold partners share its space rightly (PHB p.156, MM p.310) and are ignored; a creature outside the
    /// grapple is not, so a mover grabbed inside an ally's space is put back too and its partners come along
    /// (CharacterController.ReturnToLegalSpace; delegated RAW reading 2026-12-23, docs/systems/RULES_COVERAGE.md 4.1).
    /// <paramref name="movesGrapple"/>: the grapple's own move, whose caller drags the partners afterwards.
    /// <paramref name="endsCharge"/>: a charge may not end in a helpless creature's space either (owner interpretation
    /// 2026-10-29). True when the mover was put back.
    /// </summary>
    internal bool EndMoveInLegalSpace(CharacterController mover, Vector2Int walkStart, List<Vector2Int> path, bool movesGrapple = false, bool endsCharge = false)
    {
        if (mover == null || mover.Stats == null || Grid == null || (!endsCharge && (mover.IsDead || mover.Stats.IsDead)))
            return false;
        Vector2Int stoppedAt = mover.GridPosition;
        mover.TryGetActiveGrappleOpponents(out List<CharacterController> partners);
        if (stoppedAt == walkStart || !SharesSpaceIllegally(mover, stoppedAt, partners, endsCharge))
            return false;

        int reached = path != null ? path.LastIndexOf(stoppedAt) : -1;
        Vector2Int lastLegal = walkStart;
        bool heldLegal = false;
        for (int i = reached - 1; i >= 0 && !heldLegal; i--)
        {
            if (IsLegalEndSpace(mover, path[i], partners, endsCharge))
            {
                lastLegal = path[i];
                heldLegal = true;
            }
        }
        heldLegal = heldLegal || IsLegalEndSpace(mover, walkStart, partners, endsCharge);

        // No legal space on the way (the start is shared too): the closest legal one, however far.
        Vector2Int target = lastLegal;
        int lastDistance = heldLegal ? SquareGridUtils.GetDistance(stoppedAt, lastLegal) : 2 * Mathf.Max(Grid.Width, Grid.Height);
        int bestDistance = lastDistance, bestTier = int.MaxValue, bestToLast = int.MaxValue;
        foreach (KeyValuePair<Vector2Int, int> way in StepsToSpacesInReach(mover, stoppedAt, lastDistance - 1))
        {
            Vector2Int square = way.Key;
            int distance = Mathf.Max(SquareGridUtils.GetDistance(stoppedAt, square), way.Value);
            if (distance >= lastDistance || distance > bestDistance || !IsLegalEndSpace(mover, square, partners, endsCharge))
                continue;
            int tier = FallbackSpaceTier(mover, square);
            if (tier < 0)
                continue;
            if (!Grid.CanPlaceCreature(square, mover.GetVisualSquaresOccupied(), mover, additionalIgnoredOccupants: partners))
                tier += 3; // a helpless creature's space, or anyone's under a swarm
            int toLast = SquareGridUtils.GetDistance(lastLegal, square);
            if (distance < bestDistance || tier < bestTier || (tier == bestTier && toLast < bestToLast))
            {
                target = square;
                bestDistance = distance;
                bestTier = tier;
                bestToLast = toLast;
                heldLegal = true;
            }
        }

        if (!heldLegal || !mover.ReturnToLegalSpace(target, carriesGrapple: !movesGrapple))
        {
            Debug.LogWarning($"[Movement] {mover.Stats.CharacterName} stopped in an occupied space at ({stoppedAt.x},{stoppedAt.y}) and no legal space will take it.");
            return false;
        }
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("↩", endsCharge
            ? $"{PartyLog.Who(mover)} cannot end the charge in another creature's space and moves back{PartyLog.Place(mover, $" to ({target.x},{target.y})")} (PHB p.148)."
            : $"{PartyLog.Who(mover)} cannot end its movement in another creature's space and is put back{PartyLog.Place(mover, $" at ({target.x},{target.y})")} (PHB p.148)."));
        Debug.Log($"[Movement] {mover.Stats.CharacterName} moved back from ({stoppedAt.x},{stoppedAt.y}) to ({target.x},{target.y}): no ending movement in an occupied space (PHB p.148)");
        UpdateAllStatsUI();
        InvalidatePreviewThreats();
        return true;
    }

    /// <summary>The spaces <paramref name="mover"/> could reach from <paramref name="from"/> in at most <paramref name="maxSteps"/>
    /// steps if no creature were there, with the steps each takes: no step crosses a barrier (PHB p.148; MovementTerrain) or
    /// enters a space that blocks it.</summary>
    private Dictionary<Vector2Int, int> StepsToSpacesInReach(CharacterController mover, Vector2Int from, int maxSteps)
    {
        var steps = new Dictionary<Vector2Int, int>();
        var seen = new HashSet<Vector2Int> { from };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            Vector2Int at = queue.Dequeue();
            int next = (steps.TryGetValue(at, out int taken) ? taken : 0) + 1;
            if (next > maxSteps)
                break;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    var to = new Vector2Int(at.x + dx, at.y + dy);
                    if (seen.Contains(to) || MovementTerrain.IsStepBlockedByBarrier(mover, at, to) || !IsOpenSpace(mover, to))
                        continue;
                    seen.Add(to);
                    steps[to] = next;
                    queue.Enqueue(to);
                }
            }
        }
        return steps;
    }

    /// <summary>Whether every square of <paramref name="mover"/>'s space at <paramref name="anchor"/> is on the grid and does
    /// not block it (MovementTerrain.Classify); creatures there are not asked.</summary>
    private bool IsOpenSpace(CharacterController mover, Vector2Int anchor)
    {
        List<Vector2Int> squares = mover.GetOccupiedSquaresAt(anchor);
        for (int s = 0; s < squares.Count; s++)
            if (!Grid.IsValidPosition(squares[s]) || MovementTerrain.Classify(mover, squares[s], out _) == SquareHindrance.Blocks)
                return false;
        return true;
    }

    /// <summary>Whether <paramref name="mover"/> may end its movement with its space at <paramref name="anchor"/> (PHB p.148).</summary>
    private bool IsLegalEndSpace(CharacterController mover, Vector2Int anchor, List<CharacterController> partners, bool endsCharge)
        => IsOpenSpace(mover, anchor) && !SharesSpaceIllegally(mover, anchor, partners, endsCharge);

    /// <summary>Whether <paramref name="mover"/>'s whole space at <paramref name="anchor"/> (at its current height) meets a
    /// living creature it may not end its movement with (PHB p.148): any but its grapple <paramref name="partners"/>, a helpless
    /// one, and anyone when the mover is a swarm (MM p.316; SquareGrid.CanTraversePathNode ends a swarm's move by the same
    /// rule). A charge (<paramref name="endsCharge"/>) makes an exception only for the partners (owner interpretation
    /// 2026-10-29).</summary>
    private bool SharesSpaceIllegally(CharacterController mover, Vector2Int anchor, List<CharacterController> partners, bool endsCharge)
    {
        List<Vector2Int> squares = mover.GetOccupiedSquaresAt(anchor);
        for (int s = 0; s < squares.Count; s++)
        {
            SquareCell cell = Grid.GetCell(squares[s]);
            if (cell == null || !cell.IsOccupied)
                continue;
            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int i = 0; i < occupants.Count; i++)
            {
                CharacterController o = occupants[i];
                if (o == null || o == mover || o.Stats == null || o.Stats.IsDead || o.IsDead || partners.Contains(o))
                    continue;
                if (!SquareGrid.SpacesMeetInHeight(mover, mover.ElevationFeet, o))
                    continue;
                if (!endsCharge && (o.IsHelplessLikeConditionState() || mover.Stats.IsSwarm))
                    continue;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// After a flier's move (batch 16 step 7 review, DMG p.20): the movement in squares the move left unspent
    /// (AerialFlightState.UnspentMoveSquares), the budget less the cost of the route up to where the mover stands (the
    /// plan's cost for a flight that changed height, the route's 5-10-5 cost otherwise). FallingRules.LandsAtTurnEnd reads
    /// it: an average or worse flier aloft that missed its minimum forward speed lands when its dive to the ground fits it.
    /// A walker, or a mover no longer flying, records nothing.
    /// </summary>
    private static void RecordUnspentFlight(CharacterController mover, Vector2Int start, List<Vector2Int> path, FlightPlan plan, int budget, bool inPlace)
    {
        if (mover == null || mover.Stats == null || !AerialMovementRules.MovesByFlying(mover))
            return;
        mover.AerialFlight.UnspentMoveSquares = Mathf.Max(0, budget - SpentSquaresOnRoute(mover, start, path, plan, inPlace));
    }

    /// <summary>
    /// The movement in squares a walk spent: the cost of the route up to where the mover stands (the plan's cost for a
    /// flight that changed height, the route's 1-2-1 cost otherwise; a climb or dive in place, the plan's cost). Recorded
    /// on <see cref="MoveAttempt.SpentSquares"/> (a split move's second leg reads it, combat basics step 18) and read by
    /// <see cref="RecordUnspentFlight"/>.
    /// </summary>
    private static int SpentSquaresOnRoute(CharacterController mover, Vector2Int start, List<Vector2Int> path, FlightPlan plan, bool inPlace)
    {
        if (mover == null)
            return 0;
        if (inPlace)
            return plan != null ? plan.CostSquares : 0;
        if (path == null)
            return 0;
        int reached = path.LastIndexOf(mover.GridPosition);
        if (reached >= 0 && plan != null && reached < plan.CumulativeCostSquares.Count)
            return plan.CumulativeCostSquares[reached];
        if (reached >= 0)
            return SquareGridUtils.CalculatePathCost(mover, start, path.GetRange(0, reached + 1));
        return 0;
    }

    /// <summary>
    /// Spends the full-round action of a run (PHB p.144; combat basics step 13) or of the 5-foot move of a creature too slow
    /// for a square (PHB p.163) after the shared legality re-checks it (<see cref="MovementService.CanStartMovement"/> with
    /// <paramref name="kind"/>). False, and nothing spent, when it refuses.
    /// </summary>
    private static bool TrySpendFullRoundMove(CharacterController mover, MoveKind kind, out string reason)
    {
        Legality legal = MovementService.CanStartMovement(mover, kind);
        reason = legal.Reason;
        if (!legal.Ok || mover.Actions == null || !mover.Actions.HasFullRoundAction)
        {
            reason ??= "Requires a full-round action";
            return false;
        }
        mover.Actions.UseFullRoundAction();
        return true;
    }

    /// <summary>A move refused before its first step for want of a path (or of anywhere to go): recorded on
    /// <paramref name="attempt"/> (<see cref="MoveAttempt.NoPath"/>), a Debug.Log line only, nothing spent (D3).</summary>
    private static void RecordNoPath(CharacterController mover, string what, string reason, MoveAttempt attempt)
    {
        if (attempt != null)
        {
            attempt.Refused = true;
            attempt.NoPath = true;
            attempt.Reason = reason ?? string.Empty;
        }
        string name = mover != null && mover.Stats != null ? mover.Stats.CharacterName : "?";
        Debug.Log($"[Movement] {name} does not {what}: {reason} (nothing spent)");
    }

    /// <summary>Spends one move action, or converts the standard action when <paramref name="allowConvertStandard"/>
    /// (PHB p.141), and earns the regular move's free draw (PHB p.142, Table 8-2 note 4; ActionEconomy.FreeDrawsWithMove,
    /// batch 13 step 15, D8). False when neither is left (nothing spent).</summary>
    private static bool SpendMoveForMovement(CharacterController mover, bool allowConvertStandard)
    {
        if (mover == null || mover.Actions == null)
            return false;
        if (mover.Actions.HasMoveAction)
        {
            mover.Actions.UseMoveAction();
            mover.Actions.FreeDrawsWithMove++;
            return true;
        }
        if (allowConvertStandard && mover.Actions.CanConvertStandardToMove)
        {
            mover.Actions.ConvertStandardToMove();
            mover.Actions.FreeDrawsWithMove++;
            return true;
        }
        return false;
    }

    /// <summary>
    /// The per-step walk (the PC's): each step's cost against the budget (diagonals 1-2-1, difficult terrain, fog;
    /// MoveCount and MoveCost.Into, GRID-013), the step refusals, the attacks of opportunity before the step (PHB p.137,
    /// CMB-005), the step, and the drop checks; then the walk's log lines and, for a dropped mover, the combat-end check
    /// (<see cref="MoveRequest.CombatEndContext"/>). Its yields are its caller's (ExecuteMoveAction inlines it). It is named
    /// ExecuteMovement, as the PC's move was before step 9, so the scenario trace's caller frames of a combat ended by a PC
    /// dropped on its own move stay [..., EvaluateCombatEnd, ExecuteMovement] (ScenarioTrace.CallerFrames).
    /// </summary>
    private IEnumerator ExecuteMovement(MoveRequest req, List<Vector2Int> path, List<AoOThreatInfo> provokedAoOs, int movementBudgetSquares, MoveAttempt attempt,
        FlightPlan plan = null)
    {
        CharacterController pc = req.Mover;
        bool isWithdraw = req.IsWithdraw;
        bool interruptedByIncapacitation = false;
        bool stoppedOnTheWay = false;
        string stoppedByAoOReason = null;
        bool stoppedWithoutAttack = false;
        int movementCostConsumed = 0;
        var count = new MoveCount();
        Vector2Int previousCell = pc.GridPosition;
        var aooOutcome = new MovementAoOStepOutcome();

        for (int pathIndex = 0; pathIndex < path.Count; pathIndex++)
        {
            Vector2Int step = path[pathIndex];
            // The one step cost (diagonals 1-2-1, difficult terrain such as Grease 2 or 3, fog; MoveCost.Into, GRID-013),
            // the cost the path search trimmed the path by. The count is committed only once the step is taken.
            MoveCount next = count;
            next.Add(previousCell, step, MoveCost.Into(pc, step));
            int stepCost = next.Squares - movementCostConsumed;
            // A flight that changes height (batch 16 step 7): the plan's cost to this square, climbs double and dives half (R12).
            if (plan != null && pathIndex < plan.CumulativeCostSquares.Count)
                stepCost = plan.CumulativeCostSquares[pathIndex] - movementCostConsumed;
            if (movementCostConsumed + stepCost > movementBudgetSquares)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🛢", $"{PartyLog.Who(pc)} cannot move farther this action (the ground or fog slows its movement)."));
                break;
            }

            // A step the mover cannot take (a barrier, a hold, Grease's failed Balance check, PHB p.237) provokes nothing:
            // it never leaves its square (PHB p.137).
            MoveKind stepKind = isWithdraw ? MovementService.WithdrawKindFor(pc) : req.IsRun || req.IsMinimumMove ? req.Kind : MoveKind.Move;
            if (MovementService.IsStepRefused(pc, pc.GridPosition, step, stepKind))
            {
                stoppedOnTheWay = true;
                break;
            }

            // AoOs for leaving the current square resolve before the step (PHB p.137, CMB-005), with a tumbler's checks past
            // and through enemies (combat basics step 14, PHB p.84).
            int stepArrivalFeet = plan != null && pathIndex < plan.ElevationsFeet.Count ? plan.ElevationsFeet[pathIndex] : pc.ElevationFeet;
            yield return StartCoroutine(ResolveMovementAoOsBeforeStep(pc, provokedAoOs, pathIndex, req.Label, 1.0f, aooOutcome, step, stepArrivalFeet));
            if (aooOutcome.StopMovement)
            {
                if (aooOutcome.Incapacitated)
                    interruptedByIncapacitation = true;
                else
                {
                    stoppedByAoOReason = aooOutcome.Reason;
                    stoppedWithoutAttack = aooOutcome.NoAttackMade;
                }
                break;
            }

            var stepPath = new List<Vector2Int> { step };

            // Only the path's last square is the destination: an ally's square the path passes through is
            // a legal intermediate step (PHB p.148), as in ExecutePathWithMovementAoOs for the segment walker.
            bool stepIsDestination = pathIndex == path.Count - 1;
            List<int> stepFeet = plan != null && pathIndex < plan.ElevationsFeet.Count ? new List<int> { plan.ElevationsFeet[pathIndex] } : null;
            // A tumbler that passed its check may go through an enemy's space (PHB p.84), never end in it.
            bool throughEnemies = pc.ActiveTumble != null;
            if (_movementService != null)
                yield return StartCoroutine(_movementService.ExecuteMovement(pc, stepPath, req.SecondsPerStep, markAsMoved: false, lastStepIsDestination: stepIsDestination, kind: stepKind, allowThroughEnemies: throughEnemies, elevationsFeet: stepFeet));
            else
                yield return StartCoroutine(pc.MoveAlongPath(stepPath, req.SecondsPerStep, markAsMoved: false, lastStepIsDestination: stepIsDestination, allowThroughEnemies: throughEnemies, kind: stepKind, elevationsFeet: stepFeet));

            // Blocked (MoveAlongPath refused the square: a barrier, an occupant, a movement step rule such as Grease's
            // Balance check, PHB p.237, D12): stop here rather than jump to the next square.
            if (pc.GridPosition != step)
            {
                if (!interruptedByIncapacitation && pc.Stats != null && ThreatSystem.IsMoverIncapacitated(pc))
                    interruptedByIncapacitation = true;
                else
                    stoppedOnTheWay = true;
                break;
            }

            movementCostConsumed += stepCost;
            count = next;

            // Area effects (Wall of Fire, etc.) may deal damage when a creature enters their cells (their Update loop).
            // MoveAlongPath already stops on a drop; the flag here ends the walk. A disabled mover (0 hp) keeps moving
            // (PHB p.145, batch 12 D5); dead, dying or unconscious stops.
            if (!interruptedByIncapacitation && pc.Stats != null && ThreatSystem.IsMoverIncapacitated(pc))
            {
                Debug.Log($"🔥 [PCMovement] {pc.Stats.CharacterName} dropped by area damage during movement step {pathIndex + 1} (HP={pc.Stats.CurrentHP})");
                interruptedByIncapacitation = true;
                break;
            }

            previousCell = step;
        }

        // The move's last square (combat basics step 16): the readied actions watching it (T1, T4) fire there.
        if (!interruptedByIncapacitation && movementCostConsumed > 0)
        {
            var readyEnd = new MovementAoOStepOutcome();
            yield return StartCoroutine(ResolveReadiedAtMoveEnd(pc, readyEnd, 1.0f));
            if (readyEnd.Incapacitated)
                interruptedByIncapacitation = true;
        }

        if (movementCostConsumed > 0)
            pc.HasMovedThisTurn = true;

        CheckTurnUndeadProximityBreakingForMover(pc);
        PruneTurnUndeadTrackers();
        UpdateAllStatsUI();

        if (isWithdraw && !interruptedByIncapacitation)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} completes Withdraw."));

        InvalidatePreviewThreats();

        if (interruptedByIncapacitation)
        {
            attempt.Incapacitated = true;
            CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⛔", $"{PartyLog.Who(pc)}'s movement stops immediately due to incapacitation."));
            if (!string.IsNullOrEmpty(req.CombatEndContext))
                EvaluateCombatEnd(req.CombatEndContext);
            yield break;
        }

        if (stoppedOnTheWay)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{PartyLog.Who(pc)}'s movement stops short of the destination."));

        if (!string.IsNullOrEmpty(stoppedByAoOReason))
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", MovementStopText(pc, stoppedByAoOReason, stoppedWithoutAttack)));
    }

    /// <summary>
    /// A refused movement (the shared legality, or the withdraw's spend): recorded on <paramref name="attempt"/> and logged
    /// (Debug.Log and the combat log: "X cannot move: reason.", or <paramref name="combatLogLine"/>: the PC's own wording
    /// of a spend refusal before step 9, <see cref="MoveRequest.PcRefusalText"/>). Nothing was spent.
    /// </summary>
    /// <summary>
    /// Marks <paramref name="attempt"/> refused and logs why: <paramref name="combatLogLine"/> (or "cannot what: reason")
    /// as a warning, or, with <paramref name="preformatted"/>, <paramref name="combatLogLine"/> as it is (a line a rule
    /// already built with CombatLogHelper, such as the run's failed Constitution check).
    /// </summary>
    private void RecordRefusedMovement(CharacterController mover, string what, string reason, MoveAttempt attempt, string combatLogLine = null, bool preformatted = false)
    {
        if (attempt != null)
        {
            attempt.Refused = true;
            attempt.Reason = reason ?? string.Empty;
        }

        string name = mover != null && mover.Stats != null ? mover.Stats.CharacterName : "?";
        Debug.Log($"[Movement] {name} cannot {what}: {reason}");
        if (preformatted && !string.IsNullOrEmpty(combatLogLine))
            CombatUI?.ShowCombatLog(combatLogLine);
        else
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", combatLogLine ?? $"{PartyLog.Who(mover, name)} cannot {what}: {reason}."));
    }
}
