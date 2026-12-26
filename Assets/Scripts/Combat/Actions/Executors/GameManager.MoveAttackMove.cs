using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the split move of Spring Attack and Shot on the Run (combat basics step 18, CMB-023; PHB
/// p.100), one core for PCs and NPCs. The catalog's spring-attack and shot-on-the-run entries
/// (<see cref="MoveAttackMoveActionExecutor"/>) run <see cref="ActionCore_MoveAttackMove"/> with a
/// <see cref="MoveAttackMoveRequest"/>; the PC's three clicks (GameManager.MoveAttackMovePanel.cs), the AI's choice
/// (AiMoveAttackMoveChoice) and the harness's step build the request. No UI follow-up here: the entries' UiAfter and the
/// runner continue the PC's turn; ActionCatalogTests scans this file.
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// Plans <paramref name="req"/> without changing anything (no dice, no spend): the start gate
    /// (<see cref="MoveAttackMoveRules.StartRefusal"/>), the target, the first leg from the mover's square to the attack
    /// square within the speed less the 5 ft a Spring Attack keeps for after the attack (the route the PC's or AI's move
    /// would take, MovementService.FindPath; MovementService.FindFlightPath for a leg that changes height), the attack
    /// from there (<see cref="MoveAttackMoveRules.CanAttackFrom"/>), and the second leg from the attack square to the end
    /// square, the two legs' cost one move's (<see cref="MoveAttackMoveRules.CombinedCost"/>; a leg that changes height
    /// priced by AerialMovementRules.PlanFlight) within the speed, each at least 5 ft for Spring Attack. Null and the plan,
    /// or the refusal. The PC's clicks, the AI's choice and the core all read it.
    /// </summary>
    internal string PlanMoveAttackMove(MoveAttackMoveRequest req, out MoveAttackMovePlan plan)
    {
        // The first leg is steered round threatened squares (MoveAttackMoveRoute); when that detour leaves too little of the
        // speed for the rest, the direct route is planned instead (one AoO per opponent a round, PHB p.137, so the detour
        // saves nothing then).
        string steered = PlanMoveAttackMove(req, steerFirstLeg: true, out plan);
        if (steered == null)
            return null;
        string direct = PlanMoveAttackMove(req, steerFirstLeg: false, out MoveAttackMovePlan directPlan);
        if (direct == null)
        {
            plan = directPlan;
            return null;
        }
        plan = null;
        return steered;
    }

    /// <summary>
    /// The end squares among <paramref name="cells"/> the plan accepts for <paramref name="req"/> (its mover, feat, target
    /// and attack square; <see cref="MoveAttackMoveRequest.EndSquare"/> is set per cell and left at the last one): the
    /// answer <see cref="PlanMoveAttackMove(MoveAttackMoveRequest, out MoveAttackMovePlan)"/> gives for each, with the first
    /// leg (steered and direct) planned once rather than per cell (the PC's end-square highlight; step 18 review).
    /// </summary>
    internal List<SquareCell> MoveAttackMoveAcceptedEndSquares(MoveAttackMoveRequest req, List<SquareCell> cells)
    {
        var result = new List<SquareCell>();
        if (req == null || cells == null || cells.Count == 0)
            return result;
        bool steeredOk = PlanMoveAttackMoveFirstLeg(req, steerFirstLeg: true, out MoveAttackMovePlan steeredFirst) == null;
        bool directOk = PlanMoveAttackMoveFirstLeg(req, steerFirstLeg: false, out MoveAttackMovePlan directFirst) == null;
        if (!steeredOk && !directOk)
            return result;
        for (int i = 0; i < cells.Count; i++)
        {
            SquareCell cell = cells[i];
            if (cell == null)
                continue;
            req.EndSquare = cell.Coords;
            if ((steeredOk && PlanMoveAttackMoveSecondLeg(req, steeredFirst.CopyFirstLeg()) == null)
                || (directOk && PlanMoveAttackMoveSecondLeg(req, directFirst.CopyFirstLeg()) == null))
                result.Add(cell);
        }
        return result;
    }

    private string PlanMoveAttackMove(MoveAttackMoveRequest req, bool steerFirstLeg, out MoveAttackMovePlan plan)
    {
        plan = null;
        string first = PlanMoveAttackMoveFirstLeg(req, steerFirstLeg, out MoveAttackMovePlan p);
        if (first != null)
            return first;
        string second = PlanMoveAttackMoveSecondLeg(req, p);
        if (second != null)
            return second;
        plan = p;
        return null;
    }

    /// <summary>
    /// The plan's gates and first leg, which do not depend on the end square: the start gate, the target and the static
    /// part of the direct-attack gate (<see cref="MoveAttackMoveRules.AttackGateRefusal"/>: the Sphere, the hold bar, a
    /// known failed ward save, the charm link; step 18 review), the first leg's route and cost, and the attack from the
    /// attack square (reach or range and line of effect, <see cref="MoveAttackMoveRules.CanAttackFrom"/>).
    /// </summary>
    private string PlanMoveAttackMoveFirstLeg(MoveAttackMoveRequest req, bool steerFirstLeg, out MoveAttackMovePlan plan)
    {
        plan = null;
        if (req == null || req.Mover == null || req.Mover.Stats == null)
            return "no mover";
        CharacterController mover = req.Mover;
        Legality start = MoveAttackMoveRules.StartRefusal(mover, req.Kind);
        if (!start.Ok)
            return start.Reason;
        string targetRefusal = MoveAttackMoveRules.TargetRefusal(mover, req.Target);
        if (targetRefusal != null)
            return targetRefusal;
        string gateRefusal = MoveAttackMoveRules.AttackGateRefusal(mover, req.Target);
        if (gateRefusal != null)
            return gateRefusal;
        if (Grid == null || _movementService == null)
            return "no grid";

        int speed = GetCurrentMoveRangeSquares(mover);
        int min = MoveAttackMoveRules.MinimumLegSquares(req.Kind);
        var p = new MoveAttackMovePlan { SpeedSquares = speed };
        Vector2Int from = mover.GridPosition;
        int fromFeet = mover.ElevationFeet;
        int attackFeet = req.AttackFeet;
        if (attackFeet != fromFeet && !AerialMovementRules.MovesByFlying(mover))
            return "only a creature that moves by flying changes height";

        bool firstMoves = req.AttackSquare != from || attackFeet != fromFeet;

        // 1. The first leg.
        if (firstMoves)
        {
            int budget1 = speed - min;
            if (budget1 <= 0)
                return "no movement left before the attack";
            if (attackFeet != fromFeet)
            {
                AoOPathResult flight = _movementService.FindFlightPath(mover, req.AttackSquare, attackFeet, budget1, avoidThreats: false,
                    suppressFirstSquareAoO: false, out FlightPlan firstFlight);
                if (flight == null || flight.Path == null || firstFlight == null || !firstFlight.Ok)
                    return firstFlight != null && !string.IsNullOrEmpty(firstFlight.Refusal) ? firstFlight.Refusal : "no route to the attack square within its speed";
                p.FirstLeg = new List<Vector2Int>(flight.Path);
                p.FirstLegProvoked = flight.ProvokedAoOs;
                p.FirstLegFlight = firstFlight;
                p.FirstLegCost = firstFlight.CostSquares;
            }
            else
            {
                AoOPathResult route = MoveAttackMoveRoute(req, from, req.AttackSquare, budget1, null, null, steerFirstLeg);
                if (route == null || route.Path == null || route.Path.Count == 0 || route.Path[route.Path.Count - 1] != req.AttackSquare)
                    return "no route to the attack square within its speed";
                p.FirstLeg = new List<Vector2Int>(route.Path);
                p.FirstLegProvoked = CheckForAoO(mover, p.FirstLeg);
                p.FirstLegCost = SquareGridUtils.CalculatePathCost(mover, from, p.FirstLeg);
            }
        }
        if (p.FirstLegCost < min)
            return "Spring Attack moves at least 5 ft before the attack (PHB p.100)";

        // 2. The attack from the attack square.
        if (!MoveAttackMoveRules.CanAttackFrom(mover, req.Kind, req.Target, req.AttackSquare, attackFeet, req.TargetSquare))
            return req.Kind == MoveAttackMoveKind.SpringAttack
                ? "the target is not within reach or line of effect of the attack square"
                : "the target is not within range or line of effect of the attack square";
        plan = p;
        return null;
    }

    /// <summary>
    /// The plan's second leg on a first-leg plan <paramref name="p"/> (written into it): the route from the attack square to
    /// the end square, its cost as the rest of one move (<see cref="MoveAttackMoveRules.CombinedCost"/>; after a first leg
    /// that changed height, the level second leg's diagonals continue the flight's horizontal 1-2-1 count; a second leg
    /// that changes height priced by AerialMovementRules.PlanFlight), Spring Attack's 5 ft after the attack and the total
    /// within the speed.
    /// </summary>
    private string PlanMoveAttackMoveSecondLeg(MoveAttackMoveRequest req, MoveAttackMovePlan p)
    {
        CharacterController mover = req.Mover;
        int speed = p.SpeedSquares;
        int min = MoveAttackMoveRules.MinimumLegSquares(req.Kind);
        Vector2Int from = mover.GridPosition;
        int fromFeet = mover.ElevationFeet;
        int attackFeet = req.AttackFeet;
        int endFeet = req.EndFeet;
        if (endFeet != attackFeet && !AerialMovementRules.MovesByFlying(mover))
            return "only a creature that moves by flying changes height";
        bool firstMoves = req.AttackSquare != from || attackFeet != fromFeet;
        bool secondMoves = req.EndSquare != req.AttackSquare || endFeet != attackFeet;
        if (!firstMoves && !secondMoves)
            return "no movement before or after the attack (that is the attack action alone)";

        // 3. The second leg, from the attack square.
        if (secondMoves)
        {
            int budget2 = speed - p.FirstLegCost;
            if (budget2 <= 0)
                return "no movement left after the attack";
            bool inPlace = req.EndSquare == req.AttackSquare;
            if (!inPlace)
            {
                AoOPathResult route = MoveAttackMoveRoute(req, req.AttackSquare, req.EndSquare, budget2, Mathf.Max(attackFeet, endFeet), endFeet);
                if (route == null || route.Path == null || route.Path.Count == 0 || route.Path[route.Path.Count - 1] != req.EndSquare)
                    return "no route from the attack square to the end square within the speed left";
                p.SecondLeg = new List<Vector2Int>(route.Path);
            }
            if (endFeet != attackFeet)
            {
                FlightPlan secondFlight = AerialMovementRules.PlanFlight(mover, req.AttackSquare, p.SecondLeg, attackFeet, endFeet);
                if (secondFlight == null || !secondFlight.Ok)
                    return secondFlight != null && !string.IsNullOrEmpty(secondFlight.Refusal) ? secondFlight.Refusal : "the flight after the attack cannot be made";
                p.SecondLegCost = secondFlight.CostSquares;
            }
            else if (p.FirstLegFlight == null)
                p.SecondLegCost = MoveAttackMoveRules.CombinedCost(mover, from, p.FirstLeg, p.SecondLeg) - p.FirstLegCost;
            else
                p.SecondLegCost = MoveAttackMoveRules.LevelCostAfter(mover, from, p.FirstLeg, p.SecondLeg);
        }
        if (p.SecondLegCost < min)
            return "Spring Attack moves at least 5 ft after the attack (PHB p.100)";
        if (p.TotalCost > speed)
            return $"the movement before and after the attack ({p.TotalCost * 5} ft.) is more than its speed ({speed * 5} ft.)";
        return null;
    }

    /// <summary>
    /// Runs one split move (combat basics step 18, CMB-023; PHB p.100), in order, for PCs and NPCs alike:
    /// <list type="number">
    /// <item>the plan (<see cref="PlanMoveAttackMove"/>); a refusal is logged and spends nothing;</item>
    /// <item>Spring Attack's suppression on (<see cref="MoveAttackMoveRules.BeginSuppression"/>: the target gets no attack of
    /// opportunity from the movement, before or after);</item>
    /// <item>the first leg through <see cref="ExecuteMoveAction"/> along the planned route (or the planned flight) with the
    /// leg's budget, spending the move action before its first step (D3); a leg refused before its first step refuses the
    /// whole action with nothing spent; a Spring Attack whose first leg stopped short of 5 ft ends there (its standard
    /// action unspent; delegated RAW reading 2026-12-20);</item>
    /// <item>the attack: the shared direct-attack gate (AttackLegality: the Sphere, the hold bar, the ward, the charm, line
    /// of effect) and the ward break (PHB p.274, p.241), then one step of <see cref="RunAttackSequence"/>
    /// (<see cref="AttackSequenceRequest.ForMoveAttackMove"/>, whose commit spends the standard action); when the target is
    /// no longer within reach or range from where the mover stands, or the gate refuses, no attack is made and the second
    /// leg does not happen (delegated RAW reading 2026-12-20);</item>
    /// <item>the second leg from where the mover stands to the end square through <see cref="ExecuteMoveAction"/> with the
    /// speed left (<see cref="MoveRequest.BudgetSquares"/>, the diagonals counted across both legs) and the move action
    /// already paid (<see cref="MoveRequest.ActionPaid"/>, <see cref="MoveSpend.None"/>); with no first leg (a Shot on the
    /// Run from its own square) it is an ordinary move after the attack;</item>
    /// <item>the suppression off, on every exit.</item>
    /// </list>
    /// Neither leg tumbles (not built: Tumble inside a split move). The results go back on the request.
    /// </summary>
    internal IEnumerator ActionCore_MoveAttackMove(MoveAttackMoveRequest req)
    {
        if (req == null || req.Mover == null || req.Mover.Stats == null)
            yield break;
        CharacterController mover = req.Mover;
        CharacterController target = req.Target;
        string feat = MoveAttackMoveRules.NameOf(req.Kind);
        string refusal = PlanMoveAttackMove(req, out MoveAttackMovePlan plan);
        if (refusal != null)
        {
            req.Refused = true;
            req.Refusal = refusal;
            Debug.Log($"[MoveAttackMove] {mover.Stats.CharacterName} cannot use {feat}: {refusal} (nothing spent)");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{mover.Stats.CharacterName} cannot use {feat}: {refusal}."));
            yield break;
        }

        int speed = plan.SpeedSquares;
        int min = MoveAttackMoveRules.MinimumLegSquares(req.Kind);
        bool firstMoves = plan.FirstLeg.Count > 0 || plan.FirstLegFlight != null;
        bool secondMoves = req.EndSquare != req.AttackSquare || req.EndFeet != req.AttackFeet;
        Vector2Int from = mover.GridPosition;
        MoveAttackMoveRules.BeginSuppression(mover, req.Kind, target);
        try
        {
            // 1. The first leg: the move action, spent before its first step.
            List<Vector2Int> walkedFirst = new List<Vector2Int>();
            if (firstMoves)
            {
                MoveRequest leg1 = BuildMoveAttackMoveLeg(req, plan.FirstLeg, plan.FirstLegProvoked, plan.FirstLegFlight,
                    req.AttackElevationFeet, speed - min, actionPaid: false,
                    $"{mover.Stats.CharacterName} uses {feat} against {target.Stats.CharacterName}: {plan.FirstLegCost * 5} ft. before the attack, {plan.SecondLegCost * 5} ft. after (speed {speed * 5} ft., PHB p.100).");
                yield return ExecuteMoveAction(leg1);
                MoveAttempt a1 = leg1.Attempt;
                if (a1.Refused && !a1.Started)
                {
                    req.Refused = true;
                    req.Refusal = string.IsNullOrEmpty(a1.Reason) ? "the move before the attack was refused" : a1.Reason;
                    yield break;
                }
                req.Started = true;
                req.FirstLegSquares = a1.SpentSquares;
                int reached = plan.FirstLeg.LastIndexOf(mover.GridPosition);
                if (reached >= 0)
                    walkedFirst = plan.FirstLeg.GetRange(0, reached + 1);
                if (a1.Incapacitated || CombatEndRules.IsOutOfFight(mover))
                {
                    req.MoverDown = true;
                    req.StopReason = "the mover was dropped on the way";
                    yield break;
                }
                if (CurrentPhase == TurnPhase.CombatOver)
                    yield break;
                if (req.FirstLegSquares < min)
                {
                    req.StopReason = "it moved less than 5 ft before the attack";
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{mover.Stats.CharacterName}'s {feat} ends: it moved less than 5 ft. before the attack (PHB p.100)."));
                    yield break;
                }
            }

            // 2. The attack.
            string noAttack = MoveAttackMoveRules.TargetRefusal(mover, target);
            if (noAttack == null && !MoveAttackMoveRules.CanAttackFrom(mover, req.Kind, target, mover.GridPosition, mover.ElevationFeet, req.TargetSquare))
                noAttack = req.Kind == MoveAttackMoveKind.SpringAttack ? "the target is not within reach" : "the target is not within range or line of effect";
            if (noAttack == null)
            {
                Legality gate = SquareAttackRules.Check(mover, target, DirectAttackKind.Weapon, null,
                    AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect,
                    stepRange: false, out _, req.TargetSquare);
                if (!gate.Ok)
                    noAttack = gate.Reason;
            }
            if (noAttack != null)
            {
                req.StopReason = noAttack;
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{mover.Stats.CharacterName} makes no {feat} attack: {noAttack}."));
                yield break;
            }
            // Sanctuary and Hide from Undead end when the warded creature attacks (PHB p.274, p.241).
            CombatFlowService.BreakProtectiveWardsOnAttack(mover);
            AttackSequenceRequest attack = AttackSequenceRequest.ForMoveAttackMove(this, mover, target, req.Kind, req.Source);
            if (req.TargetSquare.HasValue)
                attack.InitialSquare = AttackSquare.OfBelievedFoe(req.TargetSquare.Value);
            var seq = new AttackSequenceOutcome();
            yield return RunAttackSequence(attack, seq);
            req.Attacked = seq.AttacksMade > 0 || seq.StepsLostToWard > 0;
            if (seq.CombatEnded || CurrentPhase == TurnPhase.CombatOver)
                yield break;
            if (seq.AttackerOutOfFight || CombatEndRules.IsOutOfFight(mover))
            {
                req.MoverDown = true;
                req.StopReason = "the attacker was dropped";
                yield break;
            }
            if (!req.Attacked)
            {
                req.StopReason = string.IsNullOrEmpty(seq.StopReason) ? "no attack was made" : seq.StopReason;
                yield break;
            }

            // 3. The second leg: the speed left, the move action already paid by the first leg.
            if (!secondMoves)
                yield break;
            int spent = req.FirstLegSquares;
            int left = speed - spent;
            if (left <= 0)
            {
                req.StopReason = "no movement left after the attack";
                yield break;
            }
            List<Vector2Int> path2 = null;
            List<AoOThreatInfo> provoked2 = null;
            bool level2 = req.EndFeet == mover.ElevationFeet;
            if (level2 && req.EndSquare != mover.GridPosition)
            {
                AoOPathResult route = MoveAttackMoveRoute(req, mover.GridPosition, req.EndSquare, left, null, null);
                if (route == null || route.Path == null || route.Path.Count == 0)
                {
                    req.StopReason = "no route to the end square";
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{mover.Stats.CharacterName} cannot move on after the attack: no route to ({req.EndSquare.x},{req.EndSquare.y})."));
                    yield break;
                }
                path2 = new List<Vector2Int>(route.Path);
                // One move (delegated RAW reading 2026-12-20): the second leg's diagonals continue the first leg's 1-2-1
                // count, so the route is cut where the whole move would pass the speed.
                if (plan.FirstLegFlight == null)
                {
                    while (path2.Count > 0 && MoveAttackMoveRules.CombinedCost(mover, from, walkedFirst, path2) > speed)
                        path2.RemoveAt(path2.Count - 1);
                    // A steered detour cut short: the direct route, when it reaches the end square within the speed.
                    if (path2.Count == 0 || path2[path2.Count - 1] != req.EndSquare)
                    {
                        AoOPathResult direct = MoveAttackMoveRoute(req, mover.GridPosition, req.EndSquare, left, null, null, steer: false);
                        if (direct != null && direct.Path != null && direct.Path.Count > 0 && direct.Path[direct.Path.Count - 1] == req.EndSquare
                            && MoveAttackMoveRules.CombinedCost(mover, from, walkedFirst, direct.Path) <= speed)
                            path2 = new List<Vector2Int>(direct.Path);
                    }
                }
                else
                {
                    // After a first leg that changed height: the flight's cost spent, the level leg's diagonals continuing
                    // the flight's horizontal 1-2-1 count (MoveAttackMoveRules.LevelCostAfter; step 18 review).
                    while (path2.Count > 0 && spent + MoveAttackMoveRules.LevelCostAfter(mover, from, walkedFirst, path2) > speed)
                        path2.RemoveAt(path2.Count - 1);
                    if (path2.Count == 0 || path2[path2.Count - 1] != req.EndSquare)
                    {
                        AoOPathResult direct = MoveAttackMoveRoute(req, mover.GridPosition, req.EndSquare, left, null, null, steer: false);
                        if (direct != null && direct.Path != null && direct.Path.Count > 0 && direct.Path[direct.Path.Count - 1] == req.EndSquare
                            && spent + MoveAttackMoveRules.LevelCostAfter(mover, from, walkedFirst, direct.Path) <= speed)
                            path2 = new List<Vector2Int>(direct.Path);
                    }
                }
                if (path2.Count == 0)
                {
                    req.StopReason = "no movement left after the attack";
                    yield break;
                }
                provoked2 = CheckForAoO(mover, path2);
            }
            else if (level2)
                yield break;
            MoveRequest leg2 = BuildMoveAttackMoveLeg(req, path2, provoked2, null, level2 ? (int?)null : req.EndFeet, left,
                actionPaid: firstMoves, null);
            if (!level2)
                leg2.Destination = req.EndSquare;
            leg2.EarlierLegSquares = spent;
            yield return ExecuteMoveAction(leg2);
            req.SecondLegSquares = leg2.Attempt.SpentSquares;
            if (leg2.Attempt.Incapacitated || CombatEndRules.IsOutOfFight(mover))
            {
                req.MoverDown = true;
                req.StopReason = "the mover was dropped on the way";
            }
        }
        finally
        {
            MoveAttackMoveRules.EndSuppression(mover);
            // A flier's movement left unspent is the whole move's (FallingRules' end-of-turn landing reads it), not one
            // leg's: the speed less both legs, also when the run ends before the second leg (step 18 review).
            if ((req.Started || req.Attacked || req.SecondLegSquares > 0) && mover.Stats != null && AerialMovementRules.MovesByFlying(mover)
                && mover.AerialFlight != null)
                mover.AerialFlight.UnspentMoveSquares = Mathf.Max(0, plan.SpeedSquares - req.FirstLegSquares - req.SecondLegSquares);
        }
    }

    /// <summary>
    /// A level leg's route from <paramref name="start"/> to <paramref name="destination"/> within <paramref name="budget"/>
    /// squares, for the PC's clicks, the AI and the core alike: the A* steered around the squares enemies threaten (the
    /// PC click path's rule, MovementService.FindPath; for Spring Attack not the target's, which gets no attack of
    /// opportunity; of an AI choice, and of the player's under fair information, only those of the enemies the mover sees, MoveAttackMoveRequest.Attackers), the direct route when the detour would stop short (GRID-001). The legs' attacks of opportunity are
    /// read after (GameManager.CheckForAoO).
    /// </summary>
    internal AoOPathResult MoveAttackMoveRoute(MoveAttackMoveRequest req, Vector2Int start, Vector2Int destination, int budget, int? moverBottomFeet, int? destinationBottomFeet, bool steer = true)
    {
        CharacterController mover = req.Mover;
        if (Grid == null || mover == null || mover.Stats == null)
            return new AoOPathResult();
        var others = new List<CharacterController>();
        List<CharacterController> all = req.Attackers ?? GetAllCharacters();
        if (all != null)
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !(req.Kind == MoveAttackMoveKind.SpringAttack && ReferenceEquals(all[i], req.Target)))
                    others.Add(all[i]);
        HashSet<Vector2Int> threatened = steer ? ThreatSystem.GetSquaresThreatenedByEnemies(mover, others) : new HashSet<Vector2Int>();
        bool swarm = mover.Stats.IsSwarm;
        int size = mover.GetVisualSquaresOccupied();
        AoOPathResult route = Grid.FindPathAoOAware(start, destination, threatened.Count > 0 ? threatened : null, Mathf.Max(1, budget), size, mover,
            allowThroughEnemies: swarm, allowDestinationEnemyOverlap: swarm, moverBottomFeet: moverBottomFeet, destinationBottomFeet: destinationBottomFeet)
            ?? new AoOPathResult();
        bool reaches = route.Path != null && route.Path.Count > 0 && route.Path[route.Path.Count - 1] == destination;
        if (!reaches && threatened.Count > 0)
        {
            AoOPathResult direct = Grid.FindPathAoOAware(start, destination, null, Mathf.Max(1, budget), size, mover,
                allowThroughEnemies: swarm, allowDestinationEnemyOverlap: swarm, moverBottomFeet: moverBottomFeet, destinationBottomFeet: destinationBottomFeet);
            if (direct != null && direct.Path != null && direct.Path.Count > 0 && direct.Path[direct.Path.Count - 1] == destination)
                route = direct;
        }
        return route;
    }

    /// <summary>
    /// The squares a split move's attack can be made from as far as movement goes (the PC's first highlight, the AI's
    /// candidates): every square the speed reaches less the 5 ft a Spring Attack keeps for after the attack
    /// (MovementService.CalculateMovementRange), and for Shot on the Run the mover's own square. Not checked for a target.
    /// </summary>
    internal List<SquareCell> MoveAttackMoveAttackSquareCandidates(CharacterController mover, MoveAttackMoveKind kind)
    {
        var result = new List<SquareCell>();
        if (_movementService == null || mover == null || mover.Stats == null || Grid == null)
            return result;
        int budget = GetCurrentMoveRangeSquares(mover) - MoveAttackMoveRules.MinimumLegSquares(kind);
        if (budget > 0)
            result.AddRange(_movementService.CalculateMovementRange(mover, budget));
        if (kind == MoveAttackMoveKind.ShotOnTheRun)
        {
            SquareCell own = Grid.GetCell(mover.GridPosition);
            if (own != null && !result.Contains(own))
                result.Add(own);
        }
        else
            result.RemoveAll(c => c == null || c.Coords == mover.GridPosition);
        return result;
    }

    /// <summary>
    /// One leg of a split move as a <see cref="MoveRequest"/>: the PC's per-step walker for a Ui request, the AI's segment
    /// walker for an AI one, the route given (null with <paramref name="feet"/>: the executor plans the flight), the leg's
    /// budget, no tumble; the first leg spends the move action, the second has it paid (<paramref name="actionPaid"/>,
    /// <see cref="MoveSpend.None"/>), or, with no first leg, spends it.
    /// </summary>
    private MoveRequest BuildMoveAttackMoveLeg(MoveAttackMoveRequest req, List<Vector2Int> path, List<AoOThreatInfo> provoked, FlightPlan flight,
        int? feet, int budget, bool actionPaid, string startLogLine)
    {
        CharacterController mover = req.Mover;
        MoveRequest leg;
        if (req.Source == ActorSource.Ui)
        {
            leg = MoveRequest.ForUi(mover, path, provoked, withdraw: false, req.SecondsPerStep);
            leg.AllowConvertStandard = false;
        }
        else
        {
            leg = MoveRequest.ForAI(mover, path != null && path.Count > 0 ? path[path.Count - 1] : req.EndSquare, req.SecondsPerStep, MoveSpend.MoveAction);
            leg.Path = path;
            leg.ProvokedAoOs = provoked;
        }
        leg.Tumble = TumbleMode.None;
        leg.Label = req.Kind == MoveAttackMoveKind.SpringAttack ? "AoO (Spring Attack)" : "AoO (Shot on the Run)";
        leg.BudgetSquares = budget;
        leg.Plan = flight;
        leg.DestinationElevationFeet = feet;
        if (actionPaid)
        {
            leg.Spend = MoveSpend.None;
            leg.ActionPaid = true;
        }
        else
            leg.Spend = MoveSpend.MoveAction;
        if (!string.IsNullOrEmpty(startLogLine))
            leg.StartLogLine = CombatLogHelper.Info("🏃", startLogLine);
        return leg;
    }
}

/// <summary>
/// Spring Attack and Shot on the Run (status New; combat basics step 18, CMB-023; PHB p.100): the attack action's one
/// attack with movement before and after it, the total within speed (<see cref="MoveAttackMoveRules"/>). The context's
/// <see cref="ActionContext.CoreRequest"/> is the <see cref="MoveAttackMoveRequest"/>; the executor runs
/// GameManager.ActionCore_MoveAttackMove. CanStart is <see cref="MoveAttackMoveRules.StartRefusal"/> (the gate the PC
/// buttons, the legal set and the AI read); CanExecute adds the plan (GameManager.PlanMoveAttackMove). The PC's buttons
/// (GameManager.OnMoveAttackMoveButtonPressed), the AI (AiMoveAttackMoveChoice, D3) and the harness's steps run it.
/// </summary>
public sealed class MoveAttackMoveActionExecutor : IActionExecutor
{
    private readonly MoveAttackMoveKind _kind;

    public MoveAttackMoveActionExecutor(MoveAttackMoveKind kind) { _kind = kind; }

    /// <summary>Spring Attack or Shot on the Run.</summary>
    public MoveAttackMoveKind Kind => _kind;

    public Legality CanStart(CharacterController actor) => MoveAttackMoveRules.StartRefusal(actor, _kind);

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        var req = ctx.CoreRequest as MoveAttackMoveRequest;
        if (req == null)
            return Legality.Refused(LegalityBar.Other, "no split move named");
        if (req.Kind != _kind)
            return Legality.Refused(LegalityBar.Other, "the request is for the other feat");
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        string refusal = gm.PlanMoveAttackMove(req, out _);
        return refusal == null ? Legality.Allowed() : Legality.Refused(LegalityBar.Terrain, refusal);
    }

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        GameManager gm = ExecutorUtil.Gm;
        var req = ctx != null ? ctx.CoreRequest as MoveAttackMoveRequest : null;
        if (gm == null || req == null)
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, "no split move named"));
            yield break;
        }
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
        {
            o.Refuse(start);
            yield break;
        }
        if (req.Mover == null)
            req.Mover = ctx.Actor;
        req.Source = ctx.Source;
        yield return gm.ActionCore_MoveAttackMove(req);
        o.CoreOutcome = req;
        if (req.MoverDown)
            o.ActorDown = true;
        if (req.Refused)
        {
            // The core logged its refusal; nothing was spent.
            o.Refuse(Legality.Refused(LegalityBar.Other, req.Refusal));
            o.RefusalLogged = true;
            yield break;
        }
        o.Performed = req.Started || req.Attacked;
        o.Provoked = false;
    }
}
