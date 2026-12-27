using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using DND35.Magic;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>
/// GameManager partial class: NPC Turn Execution
/// 
/// Contains all NPC/AI turn execution logic:
/// - SingleNPCTurnFromInitiative: Main NPC turn coroutine
/// - AI_SummonedCreature: Summoned creature turn execution
/// - NPC attack execution and full attack with adaptive retargeting
/// - NPC spell casting
/// - Special attack evaluation for AI
/// - Improved Grab and free trip resolution
/// - Bombardier beetle acid spray
/// - Giving an unseen foe up after misses at the square where it was last known to be
/// - Attack logging and mode reset utilities
/// 
/// Extracted from main GameManager.cs to reduce file size.
/// </summary>
public partial class GameManager
{
    // ═══════════════════════════════════════════════════════════════════
    //  NPC TURN EXECUTION
    // ═══════════════════════════════════════════════════════════════════


    /// <summary>
    /// Execute a single NPC turn triggered by the initiative system. <paramref name="resumesDelayedTurn"/>: the delayed turn
    /// of a creature that delayed this round (combat basics step 15; only a scripted harness actor delays on this path, the
    /// AI never does, D3): the once-a-round acting-turn checks ran at its own count, so only <see cref="ResumeActingTurn"/>
    /// runs (perception and the compulsion pass, for what changed while it waited; step 15 review).
    /// </summary>
    private IEnumerator SingleNPCTurnFromInitiative(CharacterController npc, bool resumesDelayedTurn = false)
    {
        // A combat that ended before this turn began (for example by a tick at the round boundary) stays ended.
        if (CurrentPhase == TurnPhase.CombatOver)
            yield break;

        CurrentPhase = TurnPhase.NPCTurn;
        CombatUI?.SetActivePC(0, null); // No PC active
        CombatUI?.SetActiveNPC(NPCs.IndexOf(npc), npc); // Highlight active NPC (the creature overload, grouped AI turns step 8)
        if (!PartyView.Of(npc).Draws)
            CombatUI?.SetActiveNPC(-1, null); // the panel's place would tell who acts (batch 17 step 16)
        CombatUI?.SetActionButtonsVisible(false);
        CombatUI?.HideSummonContextMenu();

        // Update initiative UI to highlight current NPC
        UpdateInitiativeUI();

        // The turn-start effects, resets and combat-end check (BeginCombatantTurn, GameManager.TurnStart.cs) already ran in
        // OnTurnStarted, for this NPC as for a PC (D3, CMB-075, CORE-003).

        if (ShouldSkipTurnDueToHPState(npc))
        {
            CombatUI?.SetActiveNPC(-1, null); // Clear NPC highlight
            if (npc != null && npc.Stats != null)
            {
                string reason = GetUnableToActReason(npc);
                CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"⏭ {PartyLog.Who(npc)} {reason} and cannot act this turn."));
            }
            MaintainConcentrationOnSkippedTurn(npc); // a pinned or paralyzed caster still concentrates (ConcentrationRules)
            NextInitiativeTurn();
            yield break;
        }

        // The perception check, the Turn Undead proximity check, the bearer's aura and the compulsion pass of a creature
        // that acts (GameManager.TurnStart.cs), as for a PC (CMB-094, batch 12 step 8; the aura since batch 13 step 19, D13):
        // an NPC's compulsions are stored on CurrentTurnStart and run in its AI turn (batch 12 step 7).
        if (resumesDelayedTurn)
            ResumeActingTurn(npc);
        else
            BeginActingTurn(npc);
        if (CurrentPhase == TurnPhase.CombatOver)
            yield break;

        // Determine AI behavior for this NPC
        NPCAIBehavior behavior = GetNPCBehaviorForAI(npc);
        if (_aiService != null)
            yield return StartCoroutine(_aiService.ExecuteNPCTurn(npc, behavior));
        // A cast deferred for a player's readied-action answer finishes before the turn ends (combat basics step 17).
        while (ReadiedCastDeferred)
            yield return null;

        // Victory or defeat after the NPC turn, whoever this NPC is and whichever side it dropped (CORE-011).
        if (EvaluateCombatEnd("SingleNPCTurnFromInitiative"))
            yield break;

        // Advance to next in initiative
        NextInitiativeTurn();
    }

    private IEnumerator AI_SummonedCreature(CharacterController summon)
    {
        ActiveSummonInstance data = GetActiveSummon(summon);
        if (data == null)
            yield break;

        // ── Death/disable check at summon turn start ──
        if (summon.Stats != null && !summon.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {summon.Stats.CharacterName} cannot act (HP={summon.Stats.CurrentHP}) at summon turn start — turn ended");
            yield break;
        }

        if (data.CurrentCommand != null && data.CurrentCommand.Type == SummonCommandType.ProtectCaster && data.Caster != null && data.Caster.Stats != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SummonRaw($"{PartyLog.Who(summon, GetSummonDisplayName(summon))} protects {PartyLog.Who(data.Caster)}."));
        }

        CharacterController target = SelectSummonTargetByCommand(summon, data);
        // No target but a foe it noticed: it searches as every AI-run creature does, unless it is told to stay by its caster.
        if (target == null && _aiService != null && (data.CurrentCommand == null || data.CurrentCommand.Type != SummonCommandType.ProtectCaster))
        {
            yield return StartCoroutine(_aiService.SearchForSummon(summon, () => SelectSummonTargetByCommand(summon, data)));
            if (CurrentPhase == TurnPhase.CombatOver || !summon.CanTakeTurnActions())
                yield break;
            target = SelectSummonTargetByCommand(summon, data);
        }
        if (target == null)
            yield break;

        bool lowHP = summon.Stats != null && summon.Stats.TotalMaxHP > 0 && summon.Stats.CurrentHP <= Mathf.CeilToInt(summon.Stats.TotalMaxHP * 0.30f);

        bool retreated = false;
        if (lowHP && _aiService != null && AiLegal.CanMoveNow(summon, this))
        {
            SquareCell retreat = _aiService.EvaluateMovementOptions(summon, KnownPlace.SquareOf(summon, target), retreat: true);
            if (!_aiService.IsNoMove(summon, retreat))
            {
                var retreatMove = new MoveAttempt();
                // The executor spends the move before the first step (D3); a refused move spends nothing.
                yield return StartCoroutine(MoveCharacterAlongComputedPathForAI(
                    MoveRequest.ForAI(summon, retreat.Coords, PlayerMoveSecondsPerStep, MoveSpend.MoveAction, retreatMove)));

                // ── Death/disable check after retreat movement ──
                if (!summon.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {summon.Stats.CharacterName} dropped during retreat (HP={summon.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                if (!retreatMove.Refused) // a refused move spends nothing (D3)
                {
                    retreated = true;
                    CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", $"{PartyLog.Who(summon, GetSummonDisplayName(summon))} withdraws to survive."));
                    yield return CombatPacing.Wait(0.45f);
                }
            }
        }

        // A ready breath weapon weighed against the attacks (batch 16 step 11, AI-033): a summoned breather (the hell hound,
        // Summon Monster III; a mephit, Summon Monster IV) breathes as every AI breather does (AIService.TryBreathOptionTurn);
        // its move action follows the breath.
        if (_aiService != null)
        {
            var breathTurn = new AIService.BreathTurnOutcome();
            yield return StartCoroutine(_aiService.TryBreathOptionTurn(summon, target, DND35.AI.CombatStyle.Melee, breathTurn));
            if (breathTurn.TurnDone || CurrentPhase == TurnPhase.CombatOver || !summon.CanTakeTurnActions())
                yield break;
            if (breathTurn.UsedAbility && !summon.Actions.HasStandardAction)
                yield break;

            // Its spell-like abilities (batch 16 step 17, AI-108): weighed as a melee routine's cast-first step, so an AI-run
            // summon has the options a Ui summon has in its spell menu (the lantern archon's aid, a mephit's scorching ray).
            // A summon's summoning, teleportation and planar travel abilities are refused by the rules (PHB p.286).
            var slaTurn = new AIService.BreathTurnOutcome();
            yield return StartCoroutine(_aiService.TrySummonSpellLikeTurn(summon, target, slaTurn));
            if (slaTurn.TurnDone || CurrentPhase == TurnPhase.CombatOver || !summon.CanTakeTurnActions())
                yield break;
            if (slaTurn.UsedAbility && !summon.Actions.HasStandardAction)
                yield break;
        }

        if (!SquareAttackRules.InWeaponRange(summon, target) && AiLegal.CanMoveNow(summon, this) && _aiService != null)
        {
            SquareCell bestCell = _aiService.EvaluateMovementOptions(summon, AIService.PlaceToGo(summon, target), retreat: false, target);
            if (bestCell != null)
            {
                var advanceMove = new MoveAttempt();
                yield return StartCoroutine(MoveCharacterAlongComputedPathForAI(
                    MoveRequest.ForAI(summon, bestCell.Coords, PlayerMoveSecondsPerStep, MoveSpend.MoveAction, advanceMove)));

                // ── Death/disable check after advance movement ──
                if (!summon.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {summon.Stats.CharacterName} dropped during advance (HP={summon.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                if (!advanceMove.Refused) // a refused move spends nothing and the summon goes on to its attack (D3)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.SummonRaw($"{PartyLog.Who(summon, GetSummonDisplayName(summon))} closes in on {PartyLog.Who(target)}."));
                    yield return CombatPacing.Wait(0.4f);
                }
            }
        }

        // ── Death/disable re-check before attack phase ──
        if (!summon.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {summon.Stats.CharacterName} cannot act before summon attack phase (HP={summon.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        target = SelectSummonTargetByCommand(summon, data);
        if (target == null)
            yield break;

        // Only a target the attack guard allows (batch 13 step 5, D1: reach, range, ammunition; C1: melee reach for a
        // throwable weapon, as before step 5), and only with an attack left to declare (AiLegal.CanAttackNow: a nauseated
        // summon declares none, PHB p.310; batch 14 step 10, AI-080).
        if (target.Stats.IsDead || !AiLegal.CanAttackNow(summon, this) || !AiAttackGuard.Passes(summon, target, allowThrow: false))
        {
            // Its move action spent and its target still out of reach: it moves again with the standard action left, unless
            // it moved to get away (AIService.TrySecondApproach).
            if (!retreated && _aiService != null)
                yield return StartCoroutine(_aiService.TrySecondApproach(summon, target));
            yield break;
        }

        // A templated summon's smite is declared by the shared NPC attack sequence below (NPCPerformAttack ->
        // TryNPCDeclareSmite; SmiteRules, CHR-020, AI-056), as for every other creature with a smite.

        // A trip taken as an action (not the free trip after a bite) replaces one melee attack
        // (PHB p.141 Table 8-2 note 7, p.158). It runs as a step of the shared NPC melee sequence
        // (CMB-102): the same step BAB and initiation AoOs (CMB-014, CMB-076) as any NPC
        // substitute, and the summon's remaining steps attack afterwards.
        Func<CharacterController, CharacterController, bool> summonTripStep =
            (actor, stepTarget) => actor.Stats != null && actor.Stats.HasTripAttack
                && stepTarget != null && stepTarget.Stats != null && !stepTarget.Stats.IsProne
                && TryNPCSpecialAttackByTypeForAI(actor, stepTarget, SpecialAttackType.Trip);

        yield return StartCoroutine(NPCPerformAttackForAI(summon, target, summonTripStep));
    }

    /// <summary>Delegates to AIService.SelectSummonTarget for centralized summon targeting.</summary>
    private CharacterController SelectSummonTargetByCommand(CharacterController summon, ActiveSummonInstance summonData)
    {
        SummonCommandType cmd = summonData != null && summonData.CurrentCommand != null
            ? summonData.CurrentCommand.Type
            : SummonCommandType.AttackNearest;
        CharacterController caster = summonData != null ? summonData.Caster : null;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Target, summon);
        return AIService.SelectSummonTarget(summon, caster, cmd, KnowledgeService.KnownTo(summon));
    }

    /// <summary>
    /// The Trip (Ex) free trip after a hit, with its aftermath (the Improved Trip attack; no counter-trip). Used by
    /// the PC attack buttons, the NPC attack sequence, charges, pounces and smites; an AoO calls
    /// <see cref="ResolveFreeTripAfterHit"/> and runs the aftermath after its own log (ThreatSystem.ExecuteAoO).
    /// </summary>
    private void TryResolveFreeTripOnHit(CharacterController attacker, CharacterController target, CombatResult attackResult, RangeInfo attackRange)
    {
        SpecialAttackResult tripResult = ResolveFreeTripAfterHit(attacker, target, attackResult, attackRange);

        // The Improved Trip attack after a free trip that landed (PHB p.96, CMB-079); no counter-trip.
        if (tripResult != null)
            HandleTripAftermath(attacker, target, tripResult, null);
    }

    /// <summary>
    /// The one rule for the Trip (Ex) free trip after a hit, for PCs and NPCs on any attack path (turns, charges,
    /// pounces, smites, AoOs): only a melee hit with the trigger attack the creature's MM entry names (CMB-125), on a
    /// living, standing target the trip rules allow (CanTrip); no touch attack, no AoO and no counter-trip (MM Trip
    /// (Ex), CMB-014). Writes the combat log line and runs the trip's melee reactions. Returns the trip's result, or
    /// null when no trip was attempted; the caller runs <see cref="HandleTripAftermath"/>.
    /// </summary>
    internal SpecialAttackResult ResolveFreeTripAfterHit(CharacterController attacker, CharacterController target, CombatResult attackResult, RangeInfo attackRange)
    {
        if (attacker == null || target == null || attacker.Stats == null || target.Stats == null || attackResult == null)
            return null;

        // MM Trip (Ex): only a hit with the attack the creature's entry names (its bite; the cheetah's claw or bite)
        // allows the free trip, not a weapon, unarmed or other natural attack hit (CMB-125).
        if (!attacker.Stats.IsTripTriggerAttack(attackResult.WeaponName))
            return null;

        bool isMeleeHit = attackRange != null
            ? attackRange.IsMelee
            : !attackResult.IsRangedAttack;
        if (!isMeleeHit)
            return null;

        if (!attackResult.Hit || attacker.IsDead || attacker.Stats.IsDead
            || target.Stats.IsDead || target.HasCondition(CombatConditionType.Prone))
            return null;

        // The trip size limit and the other trip rules apply to a free trip too (PHB p.158, CMB-079).
        if (!attacker.CanTrip(target, out string cannotTripReason))
        {
            Debug.Log($"[NPC Trip Follow-up] {attacker.Stats.CharacterName} makes no free trip: {cannotTripReason}.");
            return null;
        }

        // MM trip (Ex): no touch attack and no AoO (CMB-014); the opponent cannot trip back.
        SpecialAttackResult tripResult = attacker.ResolveFreeTripAttempt(target, attackResult);
        string tripContext = tripResult.Success
            ? "free trip follow-up"
            : "free trip attempt failed";

        CombatUI?.ShowCombatLog(CombatLogHelper.Death("☠", $"{PartyLog.Who(attacker)} follows up with Trip ({tripContext}): {tripResult.Log}"));
        Debug.Log($"[NPC Trip Follow-up] {attacker.Stats.CharacterName} triggered free trip after hit{(attackResult.IsAttackOfOpportunity ? " (AoO)" : "")}. Success={tripResult.Success}");

        // Melee reaction effects (Fire Shield, Thorns, etc.) — free trip follow-up is a melee maneuver
        MeleeReactionService.TriggerReactions(attacker, target, null);

        return tripResult;
    }

    private void TryResolveFreeTripFromAttackResults(CharacterController attacker, CharacterController target, List<CombatResult> attacks, RangeInfo attackRange)
    {
        if (attacker == null || target == null || attacks == null || attacks.Count == 0)
            return;

        for (int i = 0; i < attacks.Count; i++)
        {
            CombatResult attackResult = attacks[i];
            TryResolveFreeTripOnHit(attacker, target, attackResult, attackRange);

            if (target.Stats == null || target.Stats.IsDead || target.HasCondition(CombatConditionType.Prone))
                break;
        }
    }

    /// <summary>
    /// True when a coup de grace is possible for the NPC now by the rules: a helpless enemy is adjacent and the full-round
    /// action is free (PHB p.153). The choice to take it is the caller's (AIService.UsesCoupDeGrace, asked once per step by
    /// DND35.AI.AiManeuverChooser.Decide since batch 14 step 9, AI-025), so the executor does not ask it again.
    /// </summary>
    internal static bool HasNPCCoupDeGraceOption(CharacterController npc, List<CharacterController> coupTargets)
    {
        if (coupTargets == null || coupTargets.Count == 0 || npc.Actions == null)
            return false;
        if (npc.Actions.HasFullRoundAction)
            return true;
        // A standard action completing the coup de grace started last turn on one of them (PHB p.142; combat basics step 22).
        CharacterController startedOn = StartedFullRoundRules.CompletableCoupDeGraceTarget(npc);
        return startedOn != null && coupTargets.Contains(startedOn);
    }

    /// <summary>
    /// The adjacent helpless foes a coup de grace may take (the rule's list) that <paramref name="npc"/> sees: the list goes by a foe's
    /// true place and state, and a foe out of sight would betray both.
    /// </summary>
    internal List<CharacterController> CoupDeGraceTargetsForAI(CharacterController npc)
        => KnowledgeService.SeenOf(npc, GetAdjacentHelplessEnemiesForCoupDeGrace(npc));

    /// <summary>
    /// The no-profile proposer (batch 14 step 9, AI-025: the one copy of the no-profile choice; AIService.ShouldUseManeuver's
    /// gate and the stopgap's peek are gone): the maneuver an AI-run creature with no AI profile proposes against
    /// <paramref name="target"/>: trip, else disarm (STR mod 3+), else grapple (STR mod 4+, not with Improved Grab); null when
    /// none applies. A proposal only: DND35.AI.AiManeuverChooser scores it against the attack (a coup de grace is decided
    /// there first), and whether it can be paid for now is checked by the executor (<c>TryNPCSpecialAttackIfBeneficial</c>).
    /// </summary>
    private SpecialAttackType? ChooseNPCFallbackManeuver(CharacterController npc, CharacterController target)
    {
        if (npc == null || npc.Stats == null || target == null || target.Stats == null)
            return null;

        if (!TargetNumbers.Suffers(npc, target, CombatConditionType.Prone)
            && npc.HasMeleeWeaponEquipped()
            && npc.CanPerformSpecialAttack(SpecialAttackType.Trip)
            && npc.CanTrip(target, out _))
            return SpecialAttackType.Trip;

        if (KnowledgeService.Numbers(npc, target).MainWeapon != null
            && npc.Stats.STRMod >= 3
            && npc.CanPerformSpecialAttack(SpecialAttackType.Disarm))
            return SpecialAttackType.Disarm;

        if (npc.Stats.STRMod >= 4
            && !npc.Stats.HasImprovedGrab
            && npc.CanPerformSpecialAttack(SpecialAttackType.Grapple))
            return SpecialAttackType.Grapple;

        return null;
    }

    /// <summary>
    /// The NPC maneuver executor, the AI side of the maneuver core (batch 12 step 19, CMB-102): it takes the maneuver the AI
    /// chose (DND35.AI.AiManeuverChooser, or a scripted step) and builds the AI request (ManeuverRequest.ForAI: the AI
    /// decider, the item its profile picks, D15, and the two-weapon state of the attack step it replaces), and the one
    /// executor (ExecuteManeuver) does the rest, as for a PC: the legality, the cost of the table paid before the ward and the
    /// AoOs, the resolution and its aftermath. Returns true when it acted (the cost was spent); then
    /// <paramref name="succeeded"/> is its result (false also when a ward save or an initiation AoO foiled the attempt), a
    /// report only: no rule and no AI choice reads it. A coup de grace goes to the chosen target when it is helpless and
    /// adjacent, else to the first such enemy. A failed trip against a controllable defender may leave its counter-trip
    /// prompt open (IsAwaitingCounterTripChoice); the NPC coroutines wait on it before the next step.
    /// </summary>
    private bool TryNPCSpecialAttackIfBeneficial(
        CharacterController npc,
        CharacterController target,
        SpecialAttackType choice,
        out bool succeeded)
    {
        succeeded = false;

        if (npc == null || target == null)
            return false;

        if (npc.IsGrappling() && choice != SpecialAttackType.CoupDeGrace)
            return false;

        if (!npc.CanPerformSpecialAttack(choice))
        {
            string npcName = npc.Stats != null ? npc.Stats.CharacterName : "<unknown>";
            Debug.Log($"[AI][SpecialAttack] {npcName} cannot perform forced {choice} while in {npc.GetPrimaryWeaponType()} mode.");
            return false;
        }


        if (choice == SpecialAttackType.CoupDeGrace)
        {
            using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Maneuver, npc);
            List<CharacterController> coupTargets = CoupDeGraceTargetsForAI(npc);
            if (!HasNPCCoupDeGraceOption(npc, coupTargets))
                return false;

            // Without the full-round action only the coup de grace started last turn can be completed (PHB p.142).
            CharacterController startedOn = npc.Actions.HasFullRoundAction ? null : StartedFullRoundRules.CompletableCoupDeGraceTarget(npc);
            target = startedOn != null ? startedOn
                : (target != null && coupTargets.Contains(target)) ? target : coupTargets[0];
        }

        // A charge bull rush is a charge, not an action here: it goes through
        // NPCExecuteChargeForAI(npc, target, bullRush: true), as the PC's goes through the charge mode.
        if (choice == SpecialAttackType.BullRushCharge)
        {
            Debug.Log($"[AI][SpecialAttack] {npc.Stats.CharacterName}: BullRushCharge is resolved by the charge executor, not as a standing maneuver.");
            return false;
        }

        ManeuverRequest req = ManeuverRequest.ForAI(this, npc, target, choice, _maneuverStepIntent);
        // Through the catalog's maneuver entry (batch 13 step 6): its executor runs ExecuteManeuver and, with NoWait, returns
        // at once as before (a controllable defender's prompt settles later; the callers wait on it themselves).
        ActionDefinition entry = ActionCatalog.ForManeuver(choice);
        ManeuverOutcome outcome;
        if (entry != null && entry.Executor is ManeuverActionExecutor)
        {
            ActionContext ctx = ActionContext.For(entry.Id, npc, ActorSource.AI, target);
            ctx.CoreRequest = req;
            ctx.NoWait = true;
            ActionOutcome ran = RunAIActionNow(ctx);
            outcome = ran.CoreOutcome as ManeuverOutcome
                ?? new ManeuverOutcome { Request = req, Kind = ManeuverOutcomeKind.Refused, Reason = ran.Refusal.Reason };
        }
        else
            outcome = ExecuteManeuver(req, null);
        if (outcome.Kind == ManeuverOutcomeKind.Refused)
        {
            Debug.Log($"[AI][SpecialAttack] {npc.Stats.CharacterName} cannot use {choice} on {target?.Stats?.CharacterName ?? "<null>"}: {outcome.Reason}");
            return false;
        }

        UpdateAllStatsUI();

        if (outcome.MissedAtSquare && req.Type != SpecialAttackType.Feint)
            CountMissAtSquare(npc, target);

        succeeded = outcome.Succeeded;
        return true;
    }

    /// <summary>
    /// Whether a hit lets <paramref name="attacker"/> try Improved Grab on <paramref name="target"/>: the attacker has
    /// it, the attack hit with its trigger attack, the target is alive, neither is already in a grapple link (a holder
    /// with one body part included, CMB-163), and the target is small enough
    /// (CharacterController.CanImprovedGrabTargetBySize, MM p.310). Every Improved Grab path checks this before it
    /// prompts a controllable attacker or rolls, PC and NPC alike (CMB-126). A trigger hit refused only for size logs
    /// one combat log line, so the rule is visible in play; each caller asks once per attack.
    /// </summary>
    private bool CanAttemptImprovedGrabFromAttack(CharacterController attacker, CharacterController target, CombatResult attackResult)
    {
        if (attacker?.Stats == null || target?.Stats == null || attackResult == null)
            return false;

        if (!attacker.Stats.HasImprovedGrab || target.Stats.IsDead || !attackResult.Hit)
            return false;

        // Only a melee hit triggers it (MM p.310: "hits with a melee weapon"), whatever the trigger attack's name.
        if (attackResult.IsRangedAttack)
            return false;

        if (!IsImprovedGrabTriggerAttack(attacker, attackResult))
            return false;

        // A creature in a grapple link starts no new one: a creature that holds another with one body part (not grappling,
        // MM p.310) starts no second hold or grapple with its remaining attacks (a known RAW deviation, CMB-163: RAW allows
        // it). A target already in a grapple is not grabbed: the grab's hold goes through EstablishGrappleLink, which would
        // break the target's grapple, so an Improved Grab cannot join a grapple in progress as a standard grapple now can
        // (combat basics step 20; a known RAW deviation, PHB p.157 and MM p.310, filed in CMB-294). Checked before the PC
        // prompt and the AI choice.
        if (attacker.IsInAnyGrappleLink(out CharacterController attackerLinked) || target.IsInAnyGrappleLink(out _))
        {
            string attackName = !string.IsNullOrWhiteSpace(attackResult.WeaponName) ? attackResult.WeaponName : "trigger attack";
            string why = attackerLinked != null
                ? $"{attacker.Stats.CharacterName} is already in a grapple with {attackerLinked.Stats.CharacterName}"
                : $"{target.Stats.CharacterName} is already in a grapple";
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", $"No Improved Grab after the {attackName} hit: {why}."));
            return false;
        }

        if (!attacker.CanImprovedGrabTargetBySize(target, out string sizeReason))
        {
            string attackName = !string.IsNullOrWhiteSpace(attackResult.WeaponName) ? attackResult.WeaponName : "trigger attack";
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", $"No Improved Grab after the {attackName} hit: {sizeReason}."));
            return false;
        }

        return true;
    }

    /// <summary>The controller's choice after an Improved Grab trigger hit (MM p.310; CMB-148).</summary>
    public enum ImprovedGrabChoice
    {
        Skip,
        GrappleNormally,
        HoldWithBodyPart
    }

    /// <summary>
    /// The AI's Improved Grab choice (MM p.310; owner ruling 2026-10-11, CMB-148): its profile's
    /// (AIProfile.ShouldHoldWithImprovedGrab), else the default, between grappling normally and the -20 hold; or skip the
    /// grab (the creature "can attempt" it, MM p.310; CMB-098, batch 12 step 19) when its profile says the grab is not worth
    /// it (AIProfile.ShouldSkipImprovedGrab; by default only a hopeless one).
    /// </summary>
    internal ImprovedGrabChoice ChooseImprovedGrabForAI(CharacterController attacker, CharacterController target)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Maneuver, attacker);
        List<CharacterController> all = KnowledgeService.KnownTo(attacker);
        bool skip = attacker != null && attacker.aiProfile != null
            ? attacker.aiProfile.ShouldSkipImprovedGrab(attacker, target, all)
            : DND35.AI.AIProfile.DefaultShouldSkipImprovedGrab(attacker, target, all);
        if (skip)
        {
            Debug.Log($"[AI][ImprovedGrab] {attacker.Stats.CharacterName} skips the grab on {target?.Stats?.CharacterName ?? "its target"} (AIProfile.ShouldSkipImprovedGrab).");
            return ImprovedGrabChoice.Skip;
        }
        bool hold = attacker != null && attacker.aiProfile != null
            ? attacker.aiProfile.ShouldHoldWithImprovedGrab(attacker, target, all)
            : DND35.AI.AIProfile.DefaultShouldHoldWithImprovedGrab(attacker, target, all);
        return hold ? ImprovedGrabChoice.HoldWithBodyPart : ImprovedGrabChoice.GrappleNormally;
    }

    /// <summary>
    /// Resolves the controller's Improved Grab choice through the one resolver, PC and NPC alike
    /// (CharacterController.ResolveImprovedGrabFreeAttempt): the natural attack that hit establishes the hold (its damage in
    /// later rounds, CMB-148), and the hold choice decides whether the attacker is grappled (MM p.310, CMB-149).
    /// </summary>
    private SpecialAttackResult ResolveImprovedGrabChoice(CharacterController attacker, CharacterController target, CombatResult attackResult, ImprovedGrabChoice choice)
    {
        NaturalAttackDefinition establishingAttack = attacker != null ? attacker.GetNaturalAttackForAttackResult(attackResult) : null;
        return attacker.ResolveImprovedGrabFreeAttempt(target, establishingAttack, choice == ImprovedGrabChoice.HoldWithBodyPart);
    }

    /// <summary>
    /// The natural attack an AI-run creature uses for Haste's extra attack (PHB p.239; owner decision
    /// 2026-10-07, CMB-106): its profile's choice (AIProfile.ChooseHasteNaturalAttackIndex), or the
    /// shared AI scoring (DND35.AI.NaturalAttackChoice) when it has no profile. A caller that runs the
    /// turn with another profile passes it in <paramref name="profile"/>, so one profile makes every choice.
    /// </summary>
    internal int ChooseHasteNaturalAttackIndexForAI(CharacterController npc, CharacterController target, DND35.AI.AIProfile profile = null)
    {
        if (npc == null || !npc.HasHasteExtraNaturalAttack())
            return -1;

        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        DND35.AI.AIProfile chooser = profile != null ? profile : npc.aiProfile;
        return chooser != null
            ? chooser.ChooseHasteNaturalAttackIndex(npc, target)
            : DND35.AI.NaturalAttackChoice.ChooseHasteExtraAttackIndex(npc, target);
    }

    /// <summary>
    /// The natural attack an AI-run creature makes with a grapple attack action (PHB p.156, CMB-127): among the
    /// options left this turn (CharacterController.GetGrappleNaturalAttackOptions), the best by its profile's natural
    /// attack scoring (AIProfile.ScoreHasteNaturalAttack, by default DND35.AI.NaturalAttackChoice.Score: the highest
    /// bonus unless another natural attack carries a rider that matters against the target).
    /// </summary>
    internal CharacterController.GrappleNaturalAttackOption ChooseGrappleNaturalAttackForAI(CharacterController npc, CharacterController target)
    {
        if (npc == null)
            return CharacterController.GrappleNaturalAttackOption.None;

        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        List<CharacterController.GrappleNaturalAttackOption> options = npc.GetGrappleNaturalAttackOptions();
        DND35.AI.AIProfile profile = npc.aiProfile;
        System.Func<int, float> score = profile != null
            ? (System.Func<int, float>)(index => profile.ScoreHasteNaturalAttack(npc, target, index))
            : null;
        int pick = DND35.AI.NaturalAttackChoice.ChooseGrappleAttackOption(npc, target, options, score);
        return pick >= 0 ? options[pick] : CharacterController.GrappleNaturalAttackOption.None;
    }

    /// <summary>
    /// The NPC attack or full attack run synchronously (batch 12 step 17): an AI request (AttackSequenceRequest.ForAI with
    /// <paramref name="profile"/> and <paramref name="tryStepManeuver"/>) through the one attack-sequence executor
    /// (RunAttackSequence), the stages every attacker runs. For callers that cannot yield (the static suites); the NPC turn
    /// drives the executor as a coroutine (<see cref="NPCAttackSequence"/>). The post-attack hook runs with the AI's choices
    /// for a target's reaction (CallerCanWait false). When the sequence waits anyway (a controllable defender's counter-trip
    /// prompt, CMB-079) the rest finishes as a coroutine and the returned result holds the attacks made so far.
    /// </summary>
    private FullAttackResult PerformNPCMeleeAttackSequence(
        CharacterController npc,
        CharacterController initialTarget,
        DND35.AI.AIProfile profile,
        Func<CharacterController, CharacterController, bool> tryStepManeuver,
        out bool startedGrappleInSequence,
        out int maneuversUsed,
        out int targetSwitchCount,
        out string stopReason)
    {
        AttackSequenceRequest request = AttackSequenceRequest.ForAI(this, npc, initialTarget, tryStepManeuver, profile);
        request.CallerCanWait = false;
        var outcome = new AttackSequenceOutcome();
        RunAttackSequenceSync(request, outcome);
        startedGrappleInSequence = outcome.StartedGrapple;
        maneuversUsed = outcome.ManeuversUsed;
        targetSwitchCount = outcome.TargetSwitches;
        stopReason = outcome.StopReason;
        return outcome.Aggregate;
    }

    /// <summary>
    /// The AI step chooser's target test (batch 13 step 5, D1): the attack guard's (AiAttackGuard.CheckTarget) and the
    /// attack sequence's stage-3 reach test (IsTargetInStepRange), one predicate with the executor.
    /// </summary>
    private static Legality StepTargetLegality(CharacterController npc, CharacterController target, AttackIntent probe)
    {
        Legality legality = AiAttackGuard.CheckTarget(npc, target, probe);
        // The guard has tested the reach to the square of a foe it does not see (batch 17 step 8).
        bool atOwnPlace = SightRules.Sees(npc, target) || SquareAttackRules.StrikesAtRandom(npc, target);
        if (legality.Ok && atOwnPlace && !IsTargetInStepRange(npc, target, probe))
            return Legality.Refused(LegalityBar.Reach, "target is out of reach");
        return legality;
    }

    /// <summary>
    /// The AI's answer to IAttackDecider.ChooseNextStep (batch 12 step 17; CMB-102): the NPC keeps its target while it is a
    /// valid one (alive, not an unconscious one its profile ignores, in reach or range for the step's mode, attackable:
    /// AttackLegality's sphere, hold bar and known ward failure). Otherwise, with a profile that switches targets mid full
    /// attack (AIProfile.ShouldSwitchTargetsMidFullAttack), the best target in reach (AIService.SelectAdaptiveFullAttackTarget),
    /// else a 5-foot step to reach one (melee, AIProfile.ShouldTakeFiveFootStepToContinueFullAttack); without one it stops.
    /// It logs the slain and unconscious lines of the step just made. When no step can be committed it stops first, so it
    /// never steps or retargets for an attack it cannot make.
    /// </summary>
    internal AttackStepChoice ChooseNextAttackStepForAI(AttackSequenceState state)
    {
        AttackSequenceRequest req = state.Request;
        CharacterController npc = req.Attacker;
        DND35.AI.AIProfile profile = req.Profile;
        AttackIntent intent = req.Intent;
        // The Role's retarget and ignore-downed answers through the personality blend (batch 14 step 5): a creature whose
        // traits skip a downed target also retargets (AiBlend.Adaptive), so its full attack does not stop on one. With no
        // personality both are the profile's answers, as before. Both are asked lazily, at most once per step, and only
        // when a retarget is considered (a slain or downed target, or one the step cannot attack), so a standing legal
        // target casts no vote and writes no trace row.
        bool? adaptiveAnswer = null;
        bool Adaptive() => adaptiveAnswer ??= DND35.AI.Personality.AiBlend.Adaptive(npc,
            profile != null && profile.ShouldSwitchTargetsMidFullAttack(npc));
        bool? ignoresDowned = null;
        bool IgnoresDowned() => ignoresDowned ??= DND35.AI.Personality.AiBlend.IgnoresUnconscious(npc,
            profile != null && profile.ShouldIgnoreUnconsciousTargets(npc));
        ItemData weapon = npc.GetEquippedMainWeapon();
        bool ranged = IsAttackModeRanged(npc, weapon, intent);
        // The next step's hand: a two-weapon intent's off-hand steps too (batch 12 step 18, AI-055; PHB p.160).
        AttackStepKind kind = NextStepKind(req, npc, ranged);
        CharacterController current = state.CurrentTarget;

        // The lines for the step just made: a slain target, or an unconscious one the profile ignores.
        AttackSequenceStep previous = state.TakePreviousStep();
        if (previous != null && current != null && current.Stats != null)
        {
            if (current.Stats.IsDead)
            {
                int remainingAfterKill = Adaptive() ? RemainingSteps(req, npc, ranged) : 0;
                CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", remainingAfterKill > 0
                    ? $"{PartyLog.Who(current)} is defeated! {remainingAfterKill} attack(s) remaining."
                    : $"{PartyLog.Who(current)} has fallen, but the fight continues!"));
                current = null;
            }
            else if (current.IsUnconscious && IgnoresDowned())
            {
                if (Adaptive() && RemainingSteps(req, npc, ranged) > 0)
                    CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("💤", $"{PartyLog.Who(current)} drops unconscious! {PartyLog.Who(npc)} looks for another active target."));
                current = null;
            }
        }

        // A thrown sequence with no weapon left to throw stops before any focus shift or 5-foot step (the executor would stop).
        if (state.ThrownSequence && (intent == null || !intent.IsThrowOf(weapon)))
            return AttackStepChoice.StopWith("no weapon left to throw");

        if (!npc.CanCommitAttack(kind, out string cannotCommitReason))
            return AttackStepChoice.StopWith(cannotCommitReason);

        AttackIntent probe = intent != null ? intent.CloneForStep() : null;
        if (probe != null)
            probe.Weapon = weapon;
        // A natural attack beside the weapon (MM p.311; CMB-077): the step's own intent, no weapon and the natural reach.
        if (probe != null && kind == AttackStepKind.NaturalBesideWeapon)
        {
            probe.Weapon = null;
            probe.Hand = kind;
        }
        // The attack guard's target test (batch 13 step 5, D1; AiAttackGuard.CheckTarget): the shared direct-attack legality
        // (sphere, hold bar, a known failed ward) with the reach or range of this step's mode, and the executor's own stage-3
        // reach test (IsTargetInStepRange), so the chooser never keeps or picks a target the sequence then refuses. The
        // step's ammunition and load are stage 4's (CanShootWithWeapon), which refuses before any cost.
        Legality legality = current != null && current.Stats != null
            ? StepTargetLegality(npc, current, probe)
            : Legality.Refused("target is down");
        bool needsNewTarget = current == null
            || current.Stats == null
            || current.Stats.IsDead
            || (current.IsUnconscious && IgnoresDowned())
            || !legality.Ok;
        if (!needsNewTarget)
            return AttackStepChoice.At(current);

        // Without an adaptive profile the NPC attacks only its chosen target.
        if (!Adaptive())
        {
            string why = current == null || current.Stats == null || current.Stats.IsDead
                ? "target is down"
                : (legality.Bar == LegalityBar.Reach || legality.Bar == LegalityBar.Range ? "target is out of reach" : legality.Reason);
            return AttackStepChoice.StopWith(why);
        }

        // A new target in reach or range for this step's mode: a throw looks within thrown range, never only adjacent foes.
        CharacterController inReachTarget = SelectBestAdaptiveFullAttackTarget(npc, profile, requireInRange: true,
            inRange: candidate => StepTargetLegality(npc, candidate, probe).Ok);
        if (inReachTarget != null && inReachTarget != current)
        {
            state.Outcome.TargetSwitches++;
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎯", $"{PartyLog.Who(npc)} shifts focus to {PartyLog.Who(inReachTarget)}."));
            return AttackStepChoice.At(inReachTarget);
        }

        // A creature retargeting by its traits alone may have no profile: then it takes no 5-foot step.
        if (!ranged && profile != null && profile.ShouldTakeFiveFootStepToContinueFullAttack(npc)
            && TryTakeFiveFootStepForAdaptiveFullAttack(npc, profile, out CharacterController steppedTarget))
        {
            state.Outcome.TargetSwitches++;
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎯", $"{PartyLog.Who(npc)} re-engages {PartyLog.Who(steppedTarget)} after a 5-foot step."));
            return AttackStepChoice.At(steppedTarget);
        }

        int remainingAttacks = RemainingSteps(req, npc, ranged);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(npc)} has no valid active targets for {remainingAttacks} remaining attack(s)."));
        return AttackStepChoice.StopWith("no valid target");
    }

    /// <summary>
    /// A monk NPC declares a flurry of blows before its melee sequence when its profile chooses it
    /// (AIProfile.ShouldUseFlurryOfBlows) and the shared rules allow it (CharacterController.TryBeginFlurryOfBlows, the
    /// core the PC Flurry button calls; PHB p.40-41, CHR-003). The sequence then steps the flurry's attacks, each through
    /// ResolveAttackSequenceStep, so maneuvers may replace them as in any full attack. Only with the target in reach.
    /// </summary>
    private bool TryNPCDeclareFlurryOfBlows(CharacterController npc, CharacterController target)
    {
        if (npc == null || npc.Stats == null || !npc.Stats.IsMonk || target == null || npc.IsUsingFlurryOfBlows)
            return false;
        if (!SquareAttackRules.InWeaponRange(npc, target) || !npc.CanUseFlurryOfBlows(out _))
            return false;

        bool choose;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
            choose = npc.aiProfile != null
                ? npc.aiProfile.ShouldUseFlurryOfBlows(npc, target)
                : DND35.AI.AIProfile.DefaultShouldUseFlurryOfBlows(npc, target);
        if (!choose)
            return false;
        return DeclareFlurryOfBlows(npc, target, out _);
    }

    /// <summary>
    /// Declares <paramref name="actor"/>'s flurry of blows (CharacterController.TryBeginFlurryOfBlows: the full-round
    /// action, PHB p.40) and logs its attack bonuses against <paramref name="target"/>: the AI's declaration and the
    /// catalog's flurry entry. False, with <paramref name="reason"/> and nothing logged, when the rules refuse it.
    /// </summary>
    internal bool DeclareFlurryOfBlows(CharacterController actor, CharacterController target, out string reason)
    {
        if (!actor.TryBeginFlurryOfBlows(out reason))
            return false;

        int[] bonuses = actor.GetFlurryOfBlowsAttackBonusPreview(target);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🥋",
            $"{PartyLog.Who(actor)} strikes with a flurry of blows ({string.Join("/", System.Array.ConvertAll(bonuses, CharacterStats.FormatMod))}; {CharacterStats.FormatMod(actor.Stats.FlurryOfBlowsAttackPenalty)} on every attack until its next turn)."));
        return true;
    }

    /// <summary>
    /// The NPC turn's attack or full attack (origins F, G and H, batch 12 step 17): <paramref name="request"/> (an AI
    /// request) run through the one attack-sequence executor as a coroutine, so a prompt it waits on (a controllable
    /// defender's counter-trip choice, CMB-079; a controlled reactor's acid spray choice) is waited on. Then the summary
    /// log, the count of misses at an unseen foe's square, and the grapple handoff after a grapple started in the
    /// sequence (a substitute grapple, or an Improved Grab that took hold, CMB-149).
    /// </summary>
    private IEnumerator NPCAttackSequence(CharacterController npc, CharacterController target, AttackSequenceRequest request)
    {
        var outcome = new AttackSequenceOutcome();
        IEnumerator run = RunAttackSequence(request, outcome);
        while (run.MoveNext())
            yield return run.Current;

        FullAttackResult aggregate = outcome.Aggregate;
        UpdateAllStatsUI();

        int attacksMade = outcome.AttacksMade;
        string stopReason = outcome.StopReason;
        if (attacksMade == 0 && outcome.ManeuversUsed == 0 && outcome.StepsLostToWard == 0)
        {
            string why = string.IsNullOrEmpty(stopReason) ? "no attack step available" : stopReason;
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} makes no attack: {why}."));
        }
        else if (attacksMade > 0 || outcome.ManeuversUsed > 0)
        {
            string sequenceName = npc.ProgressiveAttackPool.IsFullAttack ? "full attack" : "attack";
            string maneuverPart = outcome.ManeuversUsed > 0 ? $", {outcome.ManeuversUsed} maneuver(s)" : string.Empty;
            string switchPart = outcome.TargetSwitches > 0 ? $", {outcome.TargetSwitches} target switch(es)" : string.Empty;
            _lastCombatLog = $"✅ {PartyLog.Who(npc)} completes {sequenceName} ({attacksMade} attack(s){maneuverPart}, {aggregate.TotalDamageDealt} total damage{switchPart}).";
            CombatUI?.ShowCombatLog(_lastCombatLog);
        }

        Debug.Log($"[AI][Attack] {npc.Stats.CharacterName} attack sequence ({request.Intent?.Mode}): attacks={attacksMade}, maneuvers={outcome.ManeuversUsed}, hits={aggregate.HitCount}, totalDamage={aggregate.TotalDamageDealt}, fullAttack={npc.ProgressiveAttackPool.IsFullAttack}, rapidShot={outcome.RapidShotDeclared}, stop={stopReason ?? "-"}");

        if (LogAttacksToConsole && attacksMade > 0)
            LogFullAttackToConsole(aggregate);

        if (CurrentPhase == TurnPhase.CombatOver)
            yield break;

        // An attack action spent on a square without a hit counts towards giving the foe up, whoever was or was not there (AI tuning;
        // batch 17 step 8). A square it only remembers it then goes to search; one it pinpointed this round it keeps to.
        foreach (KeyValuePair<CharacterController, bool> unseen in outcome.AttackedUnseen)
            if (!unseen.Value && CountMissAtSquare(npc, unseen.Key) && unseen.Key == target && !npc.HasPinpointed(target))
                yield return StartCoroutine(TryImmediateSearchAfterLastKnownMiss(npc, target));

        // The remaining steps of a turn whose grapple was started in the sequence become grapple actions (PHB p.156);
        // AI_GrappleRestrictedTurn draws them through the same attack sequence: grapple checks and grapple natural attacks,
        // each on a step of the BAB ladder (CMB-127, CMB-146).
        if (outcome.StartedGrapple && npc.IsGrappling() && CanUseGrappleAttackOption(npc))
            yield return StartCoroutine(AI_GrappleRestrictedTurn(npc));

        yield return CombatPacing.Wait(1.0f);
    }

    /// <summary>Delegates to AIService.SelectAdaptiveFullAttackTarget for centralized target selection.</summary>
    private CharacterController SelectBestAdaptiveFullAttackTarget(
        CharacterController attacker,
        DND35.AI.AIProfile profile,
        bool requireInRange,
        Func<CharacterController, bool> inRange = null)
        => _aiService != null
            ? _aiService.SelectAdaptiveFullAttackTarget(attacker, profile, KnowledgeService.KnownTo(attacker), requireInRange, inRange)
            : null;

    private bool TryTakeFiveFootStepForAdaptiveFullAttack(
        CharacterController attacker,
        DND35.AI.AIProfile profile,
        out CharacterController nextTarget)
    {
        nextTarget = null;

        if (attacker == null || !CanTakeFiveFootStep(attacker) || _movementService == null)
            return false;
        CharacterController bestTarget = ChooseFiveFootStepForAdaptiveFullAttack(attacker, profile, out Vector2Int bestStep);
        if (bestTarget == null)
            return false;

        SquareCell destination = Grid != null ? Grid.GetCell(bestStep) : null;
        if (destination == null)
            return false;

        if (!TryTakeFiveFootStepForAI(attacker, destination.Coords))
            return false;

        nextTarget = bestTarget;
        return true;
    }

    /// <summary>The choice of <see cref="TryTakeFiveFootStepForAdaptiveFullAttack"/>: the foe to attack next, null for none, and the square to step to for it.</summary>
    private CharacterController ChooseFiveFootStepForAdaptiveFullAttack(CharacterController attacker, DND35.AI.AIProfile profile, out Vector2Int bestStep)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, attacker);
        var enemies = new List<CharacterController>();
        bool hasConsciousEnemy = false;

        foreach (CharacterController candidate in KnowledgeService.KnownTo(attacker))
        {
            if (candidate == null || candidate == attacker || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (!TeamUtility.IsEnemy(attacker, candidate))
                continue;

            enemies.Add(candidate);
            if (!DND35.AI.Valuation.TargetNumbers.LiesUnconscious(attacker, candidate))
                hasConsciousEnemy = true;
        }

        bool ignoreUnconscious = hasConsciousEnemy
            && DND35.AI.Personality.AiBlend.IgnoresUnconscious(attacker, profile != null && profile.ShouldIgnoreUnconsciousTargets(attacker));

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(attacker.GridPosition);
        bestStep = attacker.GridPosition;
        CharacterController bestTarget = null;
        float bestScore = float.NegativeInfinity;
        // With a personality, one Personality.FiveFootStep summary row (the blended and the legacy choice, the trait term).
        bool tracePersonality = DND35.AI.Personality.AiBlend.TracesTargets(attacker);
        CharacterController legacyBest = null;
        float legacyBestScore = float.NegativeInfinity;
        float bestTerm = 0f;

        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int stepCell = neighbors[i];
            if (!_movementService.CanTake5FootStep(attacker, stepCell))
                continue;

            for (int t = 0; t < enemies.Count; t++)
            {
                CharacterController candidate = enemies[t];
                if (ignoreUnconscious && DND35.AI.Valuation.TargetNumbers.LiesUnconscious(attacker, candidate))
                    continue;

                // With DR10's vertical term across heights (batch 16 step 4; 0 on the ground), so the AI never steps to
                // attack a creature above its reach (owner rule 2026-10-29).
                // One it does not see is as far as it believes (batch 17 step 18).
                int distance = KnownPlace.IsSeen(attacker, candidate)
                    ? VerticalGeometry.CreatureDistanceSquares(attacker, candidate,
                        SquareGridUtils.GetDistance(stepCell, candidate.GridPosition), chebyshev: false)
                    : KnownPlace.DistanceFrom(attacker, stepCell, attacker.ElevationFeet, candidate, chebyshev: false);
                if (!attacker.CanMeleeAttackDistance(distance, attacker.GetEquippedMainWeapon()))
                    continue;

                // The trait term (batch 14 step 5, C4) reads the target from the attacker's square, not the step's.
                float roleScore = profile != null ? profile.ScoreTarget(candidate, attacker) : 0f;
                float blended = DND35.AI.Personality.AiBlend.ScoreTarget(attacker, candidate, roleScore);
                float score = blended;
                score -= distance * 0.25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestStep = stepCell;
                    bestTarget = candidate;
                    bestTerm = blended - roleScore;
                }
                if (tracePersonality)
                {
                    float legacyScore = roleScore;
                    legacyScore -= distance * 0.25f;
                    if (legacyScore > legacyBestScore)
                    {
                        legacyBestScore = legacyScore;
                        legacyBest = candidate;
                    }
                }
            }
        }
        if (tracePersonality)
            DND35.AI.Personality.AiBlend.TraceTarget(attacker, "FiveFootStep", bestTarget, legacyBest, bestTerm);
        return bestTarget;
    }

    /// <summary>
    /// The NPC cast executor (batch 11 step 8): an AI request (SpellCastRequest.ForAI, with the AI decider) run through the shared cast core at once (RunCastSync), in its
    /// own context on the cast stack, so it nests cleanly over a Ui cast the player left open. Returns whether the cast
    /// counts as cast (CastOutcome.WasCast): false when it was refused (no standard action, a dead or invalid target, no
    /// slot, out of range, an area spell) or its slot could not be spent; true once the slot is spent, whatever came of
    /// the spell. The cast core runs the combat-end check (batch 12 step 9).
    /// </summary>
    private bool TryNPCPerformSpellCast(CharacterController npc, CharacterController target, SpellData spell, MetamagicData metamagic = null)
    {
        if (npc == null || target == null || spell == null || npc.Stats == null || target.Stats == null)
            return false;

        SpellCastRequest request = SpellCastRequest.ForAI(npc, target, spell, metamagic);
        CastStageTrace.Mark(npc, spell, CastStageTrace.Begin, nameof(TryNPCPerformSpellCast));
        return RunAICastAction(npc, request, target);
    }

    /// <summary>
    /// The NPC area cast executor (batch 11 step 25, AI-001 area half): an area the AI aimed (<paramref name="placement"/>,
    /// AreaAimSearch) built into an AI area request (BuildAiAreaRequest: SpellCastRequest.ForAIArea, or ForAIGrease for
    /// Grease's 10-ft. square) and run through the shared cast core at once (RunCastSync), the same stages, area handler
    /// registry and Grease resolve as a PC's area cast: the Legality stage filters the area by line of effect from the
    /// placement's origin and tests the origin's range and line of effect and the decider's capability. Returns whether the
    /// cast counts as cast (CastOutcome.WasCast). The cast core's area exit runs the combat-end check (batch 12 step 9).
    /// </summary>
    private bool TryNPCPerformAreaSpellCast(CharacterController npc, SpellData spell, AreaPlacement placement, MetamagicData metamagic = null)
    {
        if (npc == null || spell == null || placement == null || npc.Stats == null)
            return false;

        SpellCastRequest request = BuildAiAreaRequest(npc, spell, placement, metamagic);
        CastStageTrace.Mark(npc, spell, CastStageTrace.Begin, nameof(TryNPCPerformAreaSpellCast));
        return RunAICastAction(npc, request);
    }

    /// <summary>
    /// The NPC summon cast executor (batch 11 step 27, SPL-091): a Summon Monster or Summon Nature's Ally cast as an AI
    /// summon request (SpellCastRequest.ForAISummon, the AI decider choosing the creature and its square at the Legality
    /// stage, AiFillSummonChoices) run through the shared cast core at once (RunCastSync): the same stages and the same
    /// Summon resolve as a PC's summon, which inserts each creature into the initiative after the caster and registers it.
    /// <paramref name="destination"/>: a square the caller chose (a scenario), else the AI's. Returns whether the cast
    /// counts as cast (CastOutcome.WasCast). The cast core runs the combat-end check (batch 12 step 9).
    /// </summary>
    private bool TryNPCPerformSummonSpellCast(CharacterController npc, SpellData spell, MetamagicData metamagic = null, Vector2Int? destination = null)
    {
        if (npc == null || spell == null || npc.Stats == null)
            return false;

        SpellCastRequest request = SpellCastRequest.ForAISummon(npc, spell, destination, metamagic);
        CastStageTrace.Mark(npc, spell, CastStageTrace.Begin, nameof(TryNPCPerformSummonSpellCast));
        return RunAICastAction(npc, request);
    }

    /// <summary>
    /// The NPC hold of a melee touch spell's charge (batch 11 step 27, SPL-115; PHB p.141): an AI hold request
    /// (SpellCastRequest.ForAIHoldCharge) run through the shared cast core at once, the same stages and HoldCharge resolve
    /// as the PC's Discharge Later. The AI then moves into reach and delivers the charge in the same turn
    /// (AIService.TryDeliverHeldChargeTurn). Returns whether the cast counts as cast.
    /// </summary>
    private bool TryNPCHoldTouchCharge(CharacterController npc, SpellData spell, MetamagicData metamagic = null)
    {
        if (npc == null || spell == null || npc.Stats == null)
            return false;

        SpellCastRequest request = SpellCastRequest.ForAIHoldCharge(npc, spell, metamagic);
        CastStageTrace.Mark(npc, spell, CastStageTrace.Begin, nameof(TryNPCHoldTouchCharge));
        return RunAICastAction(npc, request);
    }

    /// <summary>
    /// The NPC delivery of its held charge to <paramref name="target"/> (batch 11 step 27, SPL-115): the request the PC's
    /// Discharge button builds, with the AI decider (SpellCastRequest.ForAIHeldChargeDelivery), run through the shared
    /// cast core at once, at the PC's cost (batch 12 step 18, SPL-156; HeldChargeDeliveryRules): a foe's touch after the
    /// casting round is one step of the attack sequence (<see cref="DeliverHeldChargeThroughAttackStep"/>), the casting
    /// round's own touch costs nothing and a friend's touch the standard action. A missed touch keeps the charge (PHB
    /// p.141; the PostCast stage). Returns whether the delivery was made (CastOutcome.WasCast: it passed the Legality stage).
    /// </summary>
    private bool TryNPCDeliverHeldCharge(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null || npc.Stats == null || target.Stats == null)
            return false;

        SpellCastRequest request = SpellCastRequest.ForAIHeldChargeDelivery(npc, target);
        if (request == null)
            return false;
        CastStageTrace.Mark(npc, request.Spell, CastStageTrace.Begin, nameof(TryNPCDeliverHeldCharge));
        if (HeldChargeDeliveryRules.CostFor(npc, target) == HeldChargeDeliveryCost.AttackStep)
        {
            bool cast = false;
            bool counts = !SightRules.Sees(npc, target) && !SquareAttackRules.StrikesAtRandom(npc, target);
            CastOutcome touch = null;
            DeliverHeldChargeThroughAttackStep(npc, target, AttackDeciders.For(npc, ActorSource.AI), request,
                () => cast = RunCastSync(request, out touch), out _);
            if (counts && (cast || request.DeliveryTouchedNobody) && (touch == null || touch.Result == null || !touch.Result.AttackHit))
                CountMissAtSquare(npc, target);
            // The step could not be made (no attack left, the touch's reach): nothing was spent and cast stays false. A touch that
            // found nobody was made all the same.
            return cast || request.DeliveryTouchedNobody;
        }
        return RunCastSync(request, out _);
    }

    /// <summary>
    /// A held charge's touch on a foe after its casting round as one step of the attack sequence (batch 12 step 18,
    /// SPL-156; PHB p.141: a touch attack made instead of a regular attack), PC and NPC alike: the executor
    /// (<see cref="RunAttackSequence"/>, AttackSequenceRequest.ForHeldChargeTouch) checks the step (CanCommitAttack, the
    /// shared gate with the touch's reach), pays it (the attack action, or one step of a full attack) and then runs
    /// <paramref name="runDelivery"/>, the delivery's cast with <paramref name="delivery"/>.DeliveryStepCommitted set and the
    /// step's BAB (DeliveryStepBab: the touch rolls at the iterative BAB of the attack it replaces, PHB p.143).
    /// <paramref name="runDelivery"/> returns whether the cast passed its Legality stage.
    /// Before any step is paid the delivery's own legality is tested (CheckLegality, no side effect: the target, the
    /// spell's range, line of effect): a delivery the cast core would refuse is run as it is, with no step paid, so its
    /// Legality stage refuses it with its own log line and refusal path, and nothing is spent (true is returned: the cast
    /// core handled it). False (with <paramref name="refusal"/>) when the attack step could not be made; nothing is spent then.
    /// </summary>
    internal bool DeliverHeldChargeThroughAttackStep(CharacterController caster, CharacterController target, IAttackDecider decider,
        SpellCastRequest delivery, Func<bool> runDelivery, out string refusal)
    {
        refusal = null;
        // A touch at an unseen foe reaches for the square where the caster believes it to be (batch 17 step 8), so what stands in the
        // way of the foe's true place refuses nothing here: the step tests the square, and the delivery whoever it finds there. So
        // does a touch at the square that the player clicked (CastAim.Square, step 9).
        AttackSquare? square = delivery != null ? delivery.Aim.Square : null;
        bool atSquare = square.HasValue || (caster != target && !SightRules.Sees(caster, target));
        if (delivery != null && !atSquare)
        {
            bool committedBefore = delivery.DeliveryStepCommitted;
            delivery.DeliveryStepCommitted = true;
            CastOutcome legality = CheckLegality(delivery);
            delivery.DeliveryStepCommitted = committedBefore;
            if (legality.Kind == CastOutcomeKind.Refused)
            {
                runDelivery?.Invoke();
                return true;
            }
        }

        AttackSequenceRequest step = AttackSequenceRequest.ForHeldChargeTouch(caster, target, decider, (c, t, stepBab) =>
        {
            if (delivery != null)
            {
                delivery.DeliveryStepCommitted = true;
                delivery.DeliveryStepBab = stepBab;
                delivery.DeliveryAtSquare = atSquare;
                if (t != null)
                    delivery.Aim.Target = t; // whoever the touch found in the square
            }
            return runDelivery == null || runDelivery();
        });
        step.InitialSquare = square;
        var outcome = new AttackSequenceOutcome();
        RunAttackSequenceSync(step, outcome);
        if (delivery != null)
            delivery.DeliveryTouchedNobody = outcome.TouchedNobody;
        if (outcome.AttacksMade > 0)
            return true;
        // The step was paid but the delivery's Legality refused it after all: the cast core logged it.
        if (delivery != null && delivery.DeliveryStepCommitted)
            return true;
        refusal = outcome.StopReason ?? "no attack left";
        return false;
    }

    /// <summary>
    /// True when <paramref name="caster"/> could deliver its held charge to <paramref name="target"/> as an attack of
    /// opportunity now (combat basics step 8, CMB-194): it holds the charge of a touch attack spell that harms the target
    /// (CharacterController.HeldChargeArms: never a cure on a living foe or an inflict on an undead, so no attack of
    /// opportunity heals a foe) and the delivery's own legality passes (CheckLegality with
    /// <see cref="SpellCastRequest.DeliveryAsAoO"/>: the target, the touch's reach, line of effect; no side effect).
    /// ThreatSystem.ExecuteAoO and GetUnarmedAttackAoOProvoker ask it before the attack of opportunity is spent.
    /// </summary>
    internal bool CanDeliverHeldChargeAsAoO(CharacterController caster, CharacterController target)
    {
        if (caster == null || target == null || caster.Stats == null || target.Stats == null || target.Stats.IsDead)
            return false;
        if (!caster.HeldChargeArms() || !caster.HeldChargeArms(target))
            return false;
        SpellCastRequest probe = SpellCastRequest.ForAIHeldChargeDelivery(caster, target);
        if (probe == null)
            return false;
        probe.DeliveryAsAoO = true;
        probe.DeliveryStepCommitted = true;
        return CheckLegality(probe).Kind != CastOutcomeKind.Refused;
    }

    /// <summary>
    /// The attack of opportunity of a creature armed only by a held touch charge (combat basics step 8, CMB-194; PHB
    /// p.141: touching with the touch spell is an armed attack, a credible threat as if it were a weapon; a delegated RAW
    /// reading of 2026-12-19, RULES_COVERAGE 4.1: the attack of opportunity is the melee touch that delivers the charge):
    /// the held charge's delivery request (SpellCastRequest.ForAIHeldChargeDelivery, the AI decider: an attack of
    /// opportunity cannot wait on a prompt) run through the cast core at once with <see cref="SpellCastRequest.DeliveryAsAoO"/>
    /// (the spent attack of opportunity pays it) at the full BAB plus <paramref name="attackModifier"/> (Mobility's -4).
    /// A hit discharges the spell; a missed touch keeps the charge (PHB p.141). Returns the touch as a CombatResult for
    /// the AoO's callers (its flag, the scenario hook and the log, through <paramref name="onResolved"/>): Hit is the touch
    /// roll's, the hit points are the target's before and after; null when the delivery was refused (nothing happened).
    /// The AoO was spent by ThreatSystem.ExecuteAoO before this runs.
    /// </summary>
    internal CombatResult DeliverHeldChargeAsAoO(CharacterController caster, CharacterController target, int attackModifier,
        Action<CombatResult> onResolved)
    {
        if (caster == null || target == null || caster.Stats == null || target.Stats == null)
            return null;
        SpellCastRequest delivery = SpellCastRequest.ForAIHeldChargeDelivery(caster, target);
        if (delivery == null)
            return null;
        delivery.DeliveryAsAoO = true;
        delivery.DeliveryStepCommitted = true;
        delivery.DeliveryStepBab = caster.Stats.BaseAttackBonus + Mathf.Min(0, attackModifier);
        string spellName = delivery.Spell != null ? delivery.Spell.Name : "held charge";
        int hpBefore = target.Stats.CurrentHP;
        CastStageTrace.Mark(caster, delivery.Spell, CastStageTrace.Begin, nameof(DeliverHeldChargeAsAoO));
        bool cast = RunCastSync(delivery, out CastOutcome outcome);
        if (!cast)
            return null;

        SpellResult spellResult = outcome != null ? outcome.Result : null;
        var result = new CombatResult
        {
            Attacker = caster,
            Defender = target,
            WeaponName = spellName + " (held charge)",
            Hit = spellResult != null ? spellResult.AttackHit : outcome != null && outcome.Kind != CastOutcomeKind.Failed,
            DieRoll = spellResult != null ? spellResult.AttackRoll : 0,
            TotalRoll = spellResult != null ? spellResult.AttackTotal : 0,
            TargetAC = spellResult != null ? spellResult.TouchAC : 0,
            DefenderHPBefore = hpBefore,
            DefenderHPAfter = target.Stats.CurrentHP,
            FinalDamageDealt = Mathf.Max(0, hpBefore - target.Stats.CurrentHP),
            TargetKilled = target.Stats.IsDead,
        };
        onResolved?.Invoke(result);
        return result;
    }

    /// <summary>Delegates to AIService.IsGiantBombardierBeetle for centralized AI utility.</summary>
    private static bool IsGiantBombardierBeetle(CharacterController npc)
        => AIService.IsGiantBombardierBeetle(npc);

    /// <summary>
    /// NPC attack action. Melee, ranged and thrown attacks run step by step through the one attack-sequence executor
    /// (RunAttackSequence, through <see cref="NPCAttackSequence"/>; batch 12 step 17, CMB-091); before each melee step
    /// <paramref name="tryStepManeuver"/> (the AI's maneuver evaluation) may replace that attack (CMB-102). Summons pass a
    /// trip-only evaluation; callers that pass nothing (charmed, confused, the ranged kiter) get plain attacks. Before a
    /// ranged or thrown sequence the maneuver is tried once.
    /// </summary>
    private IEnumerator NPCPerformAttack(
        CharacterController npc,
        CharacterController target,
        Func<CharacterController, CharacterController, bool> tryStepManeuver = null,
        int maxSteps = int.MaxValue)
    {
        if (npc == null || npc.Stats == null)
            yield break;

        if (target == null || target.Stats == null || target.Stats.IsDead)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} has no valid target and stops attacking."));
            yield break;
        }

        // A grappling creature attacks only through grapple actions against the creature it grapples (PHB p.156; CMB-149).
        // The normal AI turn runs its grapple turn before it gets here; this gate covers the callers that attack directly
        // (a confused creature attacking the nearest creature, a charmed one attacking its charmer's foe).
        if (npc.IsGrappling())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", $"{PartyLog.Who(npc)} is grappling, so its attack is a grapple action (PHB p.156)."));
            if (CanUseGrappleAttackOption(npc) || (npc.Actions != null && npc.Actions.HasStandardAction))
                yield return StartCoroutine(AI_GrappleRestrictedTurn(npc));
            yield break;
        }

        // A creature holding the target with one body part makes no ranged attack on it either (MM p.310; delegated RAW
        // reading 2026-10-14, CMB-163). Checked before anything that assumes an attack happens (wards, frightful
        // presence); the melee sequence below retargets on its own.
        if (npc.GetEquippedMainWeapon()?.WeaponCat == WeaponCategory.Ranged
            && npc.IsBarredFromOrdinaryAttackOn(target, out string rangedHoldReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", rangedHoldReason));
            yield return CombatPacing.Wait(0.4f);
            yield break;
        }

        // Nothing passes a Resilient Sphere's boundary (PHB p.258, CMB-092), and a target whose ward this NPC failed to
        // overcome cannot be attacked (D6): the shared gate, read only, before anything that assumes an attack happens.
        // A foe it does not see is attacked at a square (batch 17 step 8): what lies between is tested for that square below, with its
        // reach, and an attacker with no square in mind attacks nobody.
        bool atSquare = !SightRules.Sees(npc, target) && !SquareAttackRules.StrikesAtRandom(npc, target);
        AttackLegalityChecks between = atSquare ? AttackLegalityChecks.None : AttackLegalityChecks.Sphere | AttackLegalityChecks.LineOfEffect;
        Legality attackLegality = AttackLegality.Check(npc, target, DirectAttackKind.Weapon, null, AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | between);
        if (!attackLegality.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🛡", attackLegality.Reason));
            yield return CombatPacing.Wait(0.4f);
            yield break;
        }

        // The AI attack guard (batch 13 step 5, D1; owner ruling 2026-10-29): no attack is declared on a target out of the
        // reach or range of the weapon in hand, or with a projectile weapon that has no ammunition (PHB p.112-113, p.134,
        // p.137). The AI routines choose their targets among those the guard allows (AIService.SelectGuardPassingTarget);
        // this backstop covers every other caller (the compulsion controllers, the catalog's attack entry, a scripted
        // step) before anything is spent: no ward break, no frightful presence. A melee attack on a creature it holds with
        // one body part is left to the sequence, which retargets (MM p.310). An unloaded crossbow that can be reloaded
        // passes to the reload below. The profile's weapon fallback (batch 13 step 15, AI-073: a creature holding no weapon it
        // can fight with draws one through the draw entry at its RAW cost) runs first, so the guard judges the weapon the
        // attack would use.
        DND35.AI.AIProfile.EnsureWeapon(npc);
        AttackIntent guardIntent = AttackIntent.ForAI(this, npc, target);
        Legality toSquare = atSquare
            ? SquareAttackRules.Check(npc, target, DirectAttackKind.Weapon, guardIntent, AttackLegalityChecks.None, stepRange: false, out _)
            : Legality.Allowed();
        Legality inReach = !toSquare.Ok ? toSquare
            : atSquare || AttackLegality.IsInReachOrRange(npc, target, DirectAttackKind.Weapon, guardIntent, out _)
            ? AiAttackGuard.CheckWeapon(npc, guardIntent, anyReload: true)
            : Legality.Refused(LegalityBar.Reach, "target is out of reach");
        // A prone attacker shoots or throws only a crossbow or shuriken (PHB p.151; R1, CMB-196): the guard's prone bar, so a
        // throw the intent chose is refused before anything is spent (no ward break), as the attack itself would refuse it.
        if (inReach.Ok)
            inReach = AiAttackGuard.CheckProne(npc, guardIntent);
        if (!inReach.Ok)
        {
            ItemData guardWeapon = guardIntent.Weapon;
            if (inReach.Bar == LegalityBar.Ammunition && guardWeapon != null && _combatFlowService != null
                && !_combatFlowService.CheckAmmoAvailable(npc, guardWeapon))
            {
                // CheckAmmoAvailable logged the shot refused for want of ammunition (PHB p.113).
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} makes no attack: {inReach.Reason}."));
            }
            yield return CombatPacing.Wait(0.4f);
            yield break;
        }

        if (!npc.CanAttackWithEquippedWeapon(out string cannotAttackReason))
        {
            // An unloaded crossbow is reloaded through the catalog's reload entry (batch 13 step 12, D4: a move action for a
            // hand or light crossbow, full-round for a heavy one, free or a move with Rapid Reload, provoking every time; PHB
            // p.115, p.99), and the standard action left then makes the attack (AI-057: a light crossbow reloads with the move
            // action and fires in the same turn, as a PC does).
            ItemData unloaded = npc.GetEquippedMainWeapon();
            bool reloaded = false;
            if (unloaded != null && unloaded.RequiresReload && !unloaded.IsLoaded)
            {
                var reload = new ActionOutcome();
                yield return RunAIAction(ActionContext.For(ActionIds.Reload, npc, ActorSource.AI), reload);
                reloaded = reload.Performed;
                if (reloaded || (reload.Spent != ActionCostType.NotAnAction && reload.Spent != ActionCostType.Free))
                    yield return CombatPacing.Wait(0.8f);
                if (CurrentPhase == TurnPhase.CombatOver || !npc.CanTakeTurnActions())
                    yield break;
                if (reloaded && !ActionCosts.CanAfford(npc, ActionCostType.Standard))
                    yield break; // a full-round load, or a move-action load with the standard action converted: no shot this turn
            }

            if (!reloaded || !npc.CanAttackWithEquippedWeapon(out cannotAttackReason))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} cannot attack: {cannotAttackReason}"));
                yield return CombatPacing.Wait(0.6f);
                yield break;
            }
        }

        // An attack action must be left (PHB p.139, p.143): a caller that spent it (a compulsion that stood up and closed in, a
        // load that took the standard action) declares no attack, so no ward breaks and no frightful presence fires.
        if (!ActionCosts.CanAfford(npc, ActionCostType.Standard) && !npc.ProgressiveAttackPool.HasStartedAttacking)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} makes no attack: no attack action left this turn."));
            yield return CombatPacing.Wait(0.4f);
            yield break;
        }

        // D&D 3.5e: Sanctuary/Hide from Undead end if the warded creature attacks (PHB p.274, p.241): only once an attack
        // follows, after the reload above (reloading is not an attack).
        CombatFlowService.BreakProtectiveWardsOnAttack(npc);

        // A bearer's frightful presence fires in the attack-sequence executor, once per attack sequence (RunAttackSequence;
        // batch 13 step 19, D12).

        // The NPC's own intent (AttackIntent.ForAI; CMB-096): melee, ranged, or a throw of a melee throwable at a target beyond
        // its reach; never the PC UI's selection.
        AttackSequenceRequest request = AttackSequenceRequest.ForAI(this, npc, target, tryStepManeuver, npc.aiProfile);
        if (maxSteps != int.MaxValue)
            request.MaxSteps = maxSteps;
        bool melee = request.Intent.Mode == AttackMode.Melee;

        // The bombardier beetle's acid spray is a reaction to being attacked or disturbed, not part of its own attack
        // (MM p.285, D1; GameManager.AttackedReactions.cs).

        if (melee)
        {
            // A smite rides on the sequence's first melee attack (SmiteRules, CHR-020); declared only with the target in reach.
            if (SquareAttackRules.InWeaponRange(npc, target))
            {
                TryNPCDeclareSmite(npc, target);
                // The Destruction domain's smite (PHB p.186, D7, C14), declared before the first swing as a paladin's is, and
                // the feat of strength (PHB p.188) if no earlier site used it (AIProfile.ChooseDomainPower at the smite site);
                // only a cleric with the power left is asked.
                TryNPCDomainPowerForAI(npc, DND35.AI.DomainPowerSite.Smite, target);
            }
            TryNPCDeclareFlurryOfBlows(npc, target);
            // Stunning Fist on the first unarmed attack (PHB p.101; combat basics step 19, CMB-022), declared before the roll
            // when worth a daily use (AiFeatAttackChoice, D3).
            AiFeatAttackChoice.DeclareStunningFistIfWorth(this, npc, target);
            // A flurry has no off-hand attacks (PHB p.40; CanCommitAttack): a two-weapon intent chosen before the flurry was
            // declared is rebuilt, so no flurry attack takes the two-weapon main-hand penalty.
            if (npc.IsUsingFlurryOfBlows && request.InterleaveOffHand)
            {
                request = AttackSequenceRequest.ForAI(this, npc, target, tryStepManeuver, npc.aiProfile);
                if (maxSteps != int.MaxValue)
                    request.MaxSteps = maxSteps;
            }
        }
        else if (tryStepManeuver != null && tryStepManeuver(npc, target))
        {
            // Ranged and thrown: the AI's maneuver is tried once first, as before (a maneuver takes a melee attack's place, never
            // a shot's); the maneuver executor's reach gate refuses one out of reach (CMB-104). A failed trip may be waiting on
            // a controllable defender's counter-trip choice (CMB-079).
            while (IsAwaitingCounterTripChoice)
                yield return null;
            yield return CombatPacing.Wait(0.8f);
            yield break;
        }

        // One step at a time through the one attack-sequence executor (batch 12 step 17; CMB-091, CMB-102), melee, ranged and
        // thrown alike: each step's ammunition, weapon and reload (PHB p.113), the AoOs each shot provokes (PHB p.141), the ward
        // save, the step's action (the standard action, then the move action for a full attack, PHB p.143) and the post-attack hook.
        yield return StartCoroutine(NPCAttackSequence(npc, target, request));
    }

    /// <summary>
    /// Counts one attack action of <paramref name="npc"/> that missed at the square where it believes the unseen <paramref name="target"/>
    /// to be; after the third in a row it gives the foe up. AI tuning, not a rule; true while it goes on. A hit, or a new sight or
    /// sound of the foe, starts the count again (LastKnownPositionTracker).
    /// </summary>
    private bool CountMissAtSquare(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null)
            return false;

        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();
        if (tracker == null)
            return true;

        int missCount = tracker.RegisterLastKnownAutoMiss(target);
        if (!tracker.ShouldForgetTargetAfterAutoMisses(target))
            return true;

        tracker.LoseTrackOf(target);

        string npcName = npc.Stats != null ? npc.Stats.CharacterName : npc.name;
        string targetName = target.Stats != null ? target.Stats.CharacterName : target.name;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(npc, npcName)} loses track of {PartyLog.Who(target, targetName)} after {missCount} failed attacks on the last known square and stops blind-firing."));
        Debug.Log($"[AI][Concealment] {npcName} forgetting stale last-known position for {targetName} after {missCount} misses at its last known square.");

        return false;
    }

    private IEnumerator TryImmediateSearchAfterLastKnownMiss(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null || npc.Actions == null)
            yield break;

        if (!npc.Actions.HasMoveAction)
            yield break;

        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();
        Vector2Int? destinationHint = KnownPlace.SquareOf(npc, target);
        if (tracker != null)
        {
            Vector2Int? known = tracker.GetLastKnownPosition(target);
            if (known.HasValue)
                destinationHint = known;
        }

        DND35.AI.AIProfile profile = npc.aiProfile;
        SquareCell searchCell = _aiService != null
            ? _aiService.EvaluateMovementOptions(npc, destinationHint, retreat: false, target, profile)
            : null;

        // A search moves toward a known position: a climb or dive in its own square finds no one (batch 16 step 8 review).
        if (searchCell == null || searchCell.Coords == npc.GridPosition)
            yield break;

        // No search move it may not make (after a 5-foot step, prone, grappling: the shared movement legality, PHB p.144,
        // batch 12 step 22); its move action stays for another kind of move action.
        if (!MovementService.CanStartMovement(npc, MoveKind.Move).Ok)
            yield break;

        string npcName = npc.Stats != null ? npc.Stats.CharacterName : npc.name;
        string targetName = target.Stats != null ? target.Stats.CharacterName : target.name;

        // The line shows once the move starts (spent before the first step, D3); a refused move shows nothing.
        var searchMove = new MoveAttempt();
        yield return StartCoroutine(MoveCharacterAlongComputedPathForAI(
            MoveRequest.ForAI(npc, searchCell.Coords, PlayerMoveSecondsPerStep, MoveSpend.MoveAction, searchMove)
                .LoggingOnStart(CombatLogHelper.Failure("", $"{PartyLog.Who(npc, npcName)} rushes{PartyLog.Noticed(npc, $" to search after missing {PartyLog.Who(target, targetName)}'s last known position")}."))));
        if (!npc.CanTakeTurnActions())
            yield break; // dropped by an AoO while moving (CMB-073)
        if (searchMove.Refused)
            yield break; // refused before the first step: nothing spent

        bool canSeeAfterMove = SightRules.Sees(npc, target);
        CombatUI?.ShowCombatLog(PartyLog.Noticed(npc, canSeeAfterMove // what a foe sees is not told (batch 17 step 22d)
            ? $"{PartyLog.Who(npc, npcName)} reacquires visual contact on {PartyLog.Who(target, targetName)}."
            : $"{PartyLog.Who(npc, npcName)} continues searching for {PartyLog.Who(target, targetName)} in concealment."));

        yield return CombatPacing.Wait(0.35f);
    }

    // ========== DETAILED CONSOLE LOGGING ==========

    private void LogFullAttackToConsole(FullAttackResult result)
    {
        if (_combatFlowService != null)
        {
            _combatFlowService.LogFullAttackToConsole(result);
            return;
        }
    }

    private void ResetAttackDamageModesForAllCharacters()
    {
        foreach (var character in GetAllCharacters())
        {
            if (character == null)
                continue;

            character.ResetAttackDamageMode();
        }

        CombatUI?.ResetDamageModeToggleVisual();
        Debug.Log("[GameManager] Attack damage modes reset to class/equipment defaults for new round");
    }

    private static string FormatConsoleModLine(int value, string label)
    {
        if (value >= 0)
            return $"+ {value} ({label})";
        else
            return $"- {-value} ({label})";
    }

    // ========== QUICKENED SPELL TRACKING (D&D 3.5e: ONE PER ROUND) ==========

    /// <summary>
    /// Reset quickened spell tracking for all characters at the start of a new round.
    /// D&D 3.5e: Each character can cast only one quickened spell per round.
    /// </summary>
    private void ResetQuickenedSpellTrackingForAllCharacters()
    {
        foreach (var character in GetAllCharacters())
        {
            var spellComp = character.Spellcasting;
            if (spellComp != null)
            {
                spellComp.ResetQuickenedSpellTracking();
            }
        }
        Debug.Log("[GameManager] Quickened spell tracking reset for new round");
    }

    // ══════════════════════════════════════════════════════════════════
    //  Breath Weapon Execution (called from AIService for dragon-type AI)
    // ══════════════════════════════════════════════════════════════════

    /// <summary>The dice context of each creature's save against a breath weapon (SaveRollRules; the scenario harness forces it by this label).</summary>
    public const string BreathWeaponSaveContext = "Breath weapon save";

    /// <summary>The dice context of each creature's Will save against a frightful presence (SaveRollRules; a test can force it by this label; GameManager.TriggerFrightfulPresence).</summary>
    public const string FrightfulPresenceSaveContext = "Frightful presence save";

    /// <summary>
    /// Resolves a breath weapon attack aimed at <paramref name="aimTarget"/>.
    /// Computes the affected cells (cone or line), rolls damage, and applies
    /// Reflex/Fort saves per D&amp;D 3.5e rules. Returns true if the breath
    /// weapon was successfully used.
    /// </summary>
    public IEnumerator NPCExecuteBreathWeaponForAI(CharacterController npc, CharacterController aimTarget)
        => NPCExecuteBreathWeaponForAI(npc, aimTarget, new ActionOutcome());

    /// <summary>
    /// <see cref="NPCExecuteBreathWeaponForAI(CharacterController, CharacterController)"/> with the entry's outcome in
    /// <paramref name="outcome"/>: Performed when a use of the breath was spent, else the refusal (nothing spent), so the
    /// Dragon routine goes on to its melee priorities (batch 13 step 18 review).
    /// </summary>
    public IEnumerator NPCExecuteBreathWeaponForAI(CharacterController npc, CharacterController aimTarget, ActionOutcome outcome)
        => NPCExecuteBreathWeaponForAI(npc, aimTarget, outcome, 0);

    /// <summary>
    /// <see cref="NPCExecuteBreathWeaponForAI(CharacterController, CharacterController, ActionOutcome)"/> with the breath
    /// mode <paramref name="mode"/> (batch 16 step 11, AI-008: the AI fires the mode BreathValue.ThisTurn valued highest),
    /// through the catalog's breath entry with ActionContext.BreathMode, as the PC's breath-mode button does; along
    /// <paramref name="aim"/>, the plan's own (BreathPlan.Aim; batch 17 step 21).
    /// </summary>
    public IEnumerator NPCExecuteBreathWeaponForAI(CharacterController npc, CharacterController aimTarget, ActionOutcome outcome, int mode, AreaAim aim = null)
    {
        // Through the catalog's breath entry (batch 13 step 6), which runs the core overload below.
        ActionContext ctx = ActionContext.For(ActionIds.BreathWeapon, npc, ActorSource.AI, aimTarget);
        ctx.BreathMode = mode;
        ctx.Aim = aim;
        return RunAIActionInline(ctx, outcome ?? new ActionOutcome());
    }

    /// <summary>
    /// The cone or line <paramref name="npc"/>'s breath weapon would fill aimed at <paramref name="aimTarget"/> from where it
    /// stands: the best directed aim for its side that covers the target (AoESystem.BestDirectedAimAt; MM p.69, PHB p.175;
    /// batch 11 step 24, D5), or null when no cone or line of its breath reaches the target. This is the choice of an aim, PC and NPC
    /// alike, so it goes by what the breather knows: the creatures it knows of, where it has them (batch 17 step 21). Pure: the PC's
    /// target list and the breath entry, when nobody has aimed yet, read it. The primary breath (mode 0).
    /// </summary>
    internal AreaAim AimBreathWeapon(CharacterController npc, CharacterController aimTarget)
        => AimBreathWeapon(npc, aimTarget, 0);

    /// <summary>
    /// <see cref="AimBreathWeapon(CharacterController, CharacterController)"/> for breath mode <paramref name="mode"/>
    /// (batch 16 step 10): a cone or line as above, or a stream (the digester's acid stream, MM p.59: a stream at a single
    /// target up to 5 feet away), which fills the target's own squares when the target is within the stream's
    /// <see cref="BreathWeaponDefinition.RangeFeet"/> (the creature distance with its vertical term, DR10) and the breather
    /// has line of effect to it (CreatureLineOfEffect, the creature-to-creature test, PHB p.176; combat basics step 9), else null.
    /// </summary>
    internal AreaAim AimBreathWeapon(CharacterController npc, CharacterController aimTarget, int mode)
    {
        BreathWeaponDefinition bw = npc != null ? npc.GetBreathMode(mode) : null;
        if (bw == null || aimTarget == null || aimTarget == npc || Grid == null)
            return null;
        if (bw.Shape == BreathWeaponShape.Stream)
        {
            var known = new KnownSpaces(npc);
            if (aimTarget.Stats == null || !known.TryGet(aimTarget, out CreatureLineOfEffect.Space there))
                return null;
            return StreamReaches(npc, bw, there)
                ? new AreaAim(default(GridIntersection), 0, new HashSet<Vector2Int>(known.SquaresOf(aimTarget))) { StreamSpace = there } : null;
        }
        int rangeSquares = Mathf.Max(1, bw.RangeFeet / 5);
        return AoESystem.BestDirectedAimAt(npc, npc.GridPosition,
            bw.Shape == BreathWeaponShape.Cone ? AoEShape.Cone : AoEShape.Line, rangeSquares, aimTarget, Grid);
    }

    /// <summary>
    /// Whether the stream <paramref name="bw"/> of <paramref name="npc"/> reaches the space <paramref name="there"/> from where it stands, for the choice of
    /// an aim and for its gate: within its range (MM p.59) and in line of effect (PHB p.176), as a cone or line's squares are; a wall
    /// between them stops it (batch 16 step 10 review).
    /// </summary>
    private static bool StreamReaches(CharacterController npc, BreathWeaponDefinition bw, CreatureLineOfEffect.Space there)
    {
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.Of(npc);
        return from.DistanceSquaresTo(there) * 5 <= Mathf.Max(5, bw.RangeFeet) && CreatureLineOfEffect.HasLineOfEffect(from, there);
    }

    /// <summary>
    /// Why <paramref name="npc"/> cannot fire its breath mode <paramref name="mode"/> along <paramref name="aim"/> from where it stands, or
    /// null (batch 17 step 21): a cone or a line of the mode's length starts here (AoESystem.DirectedAimRefusal), a stream goes to a space
    /// that it reaches (<see cref="StreamReaches"/>). It asks nothing about who is there. Pure.
    /// </summary>
    internal static string BreathAimRefusal(CharacterController npc, int mode, AreaAim aim)
    {
        BreathWeaponDefinition bw = npc != null ? npc.GetBreathMode(mode) : null;
        if (bw == null || aim == null || aim.Cells.Count == 0)
            return "no breath aim";
        if (bw.Shape == BreathWeaponShape.Stream)
            return aim.StreamSpace is CreatureLineOfEffect.Space there && StreamReaches(npc, bw, there) ? null : "the stream does not reach there from here";
        return AoESystem.DirectedAimRefusal(npc, bw.Shape == BreathWeaponShape.Cone ? AoEShape.Cone : AoEShape.Line, Mathf.Max(1, bw.RangeFeet / 5), aim);
    }

    /// <summary>
    /// The breath weapon core (the catalog's breath executor, ActionCore_BreathWeapon), for breath mode
    /// <paramref name="mode"/> (0 the primary; batch 16 step 10). It keeps the wrapper's name as an overload on purpose: the
    /// scenario trace records the GameManager methods that end a combat by name (ScenarioTrace.CallerFrames), so a renamed
    /// core would move every trace where a breath ends the fight. <paramref name="result"/>.Performed is set once a use of
    /// the breath is spent (the shared recharge started).
    /// <para>
    /// One core for every mode: a damaging mode rolls its damage once and saves for half (Evasion only on a Reflex half,
    /// PHB p.50), a mode without damage saves to negate; a creature that fails its save then suffers the mode's
    /// <see cref="BreathWeaponDefinition.FailedSaveEffect"/> in the same loop and log, through the shared appliers
    /// (<see cref="ApplyBreathEffect"/>), unless <see cref="BreathEffectRules.Immunity"/> names a reason.
    /// </para>
    /// <para>
    /// Fired along <paramref name="aim"/>, the one the breather chose, or without one along <see cref="AimBreathWeapon(CharacterController, CharacterController, int)"/>'s.
    /// Whom it hits is the truth: everybody in the area, nobody when the foe has left it (batch 17 step 21).
    /// </para>
    /// </summary>
    private IEnumerator NPCExecuteBreathWeaponForAI(CharacterController npc, CharacterController aimTarget, int mode, ActionOutcome result, AreaAim aim)
    {
        if (npc == null || aimTarget == null || !npc.HasBreathWeapon || !npc.IsBreathWeaponReady)
            yield break;

        BreathWeaponDefinition chosen = npc.GetBreathMode(mode);
        if (chosen == null)
            yield break;

        // A once-per-round use (the bombardier beetle's acid spray, MM p.285) is a reaction (GameManager.AttackedReactions.cs);
        // IsBreathWeaponReady is already false for it, and this guard runs before Frightful Presence so nothing is spent.
        if (npc.GetBreathWeaponDefinition().OncePerRound || chosen.OncePerRound)
            yield break;

        // The affected cells first (pure), so a breath that cannot reach its aim target spends nothing: the cone or line
        // starts at an intersection on the edge of the creature's space (MM p.69, PHB p.175) and covers the aim target,
        // the best such aim for its side, the one DragonAIProfile scored (AimBreathWeapon; batch 11 step 24, decision D5).
        // A stream fills its one target's squares (the digester, MM p.59).
        AreaAim breathAim = aim ?? AimBreathWeapon(npc, aimTarget, mode);
        HashSet<Vector2Int> cells = breathAim != null ? breathAim.Cells : null;

        if (cells == null || cells.Count == 0)
        {
            Debug.LogWarning($"[AI][BreathWeapon] {npc.Stats.CharacterName} breath weapon produced no cells!");
            yield break;
        }

        // A breath weapon is a standard action (MM p.69 for dragons; MM p.315, supernatural abilities) that provokes no
        // attack of opportunity (PHB p.141); it is paid first, through CommitStandardAction, so a disabled creature takes
        // its strenuous 1 hp (PHB p.145). Batch 13 step 18, D11, AI-040: before, it cost no action.
        if (!npc.CommitStandardAction())
        {
            Debug.Log($"[AI][BreathWeapon] {npc.Stats.CharacterName} has no standard action left for its breath weapon.");
            yield break;
        }

        // A breath is a breath weapon attack (MM p.306), so the bearer's frightful presence fires (delegated RAW reading
        // 2026-10-29, D12; batch 13 step 19).
        TriggerFrightfulPresence(npc, "breathes");
        NoticeRules.Attacked(npc);

        BreathWeaponDefinition bw = npc.UseBreathWeapon(mode); // consumes a use, starts the shared cooldown (MM p.69)
        if (bw == null)
            yield break;
        if (result != null)
            result.Performed = true;
        SpecialTrace.Mark(SpecialTrace.Breath, npc, ScenarioHooks.Special != null ? "mode " + mode + ": " + bw.Label() : null);

        string shapeName = bw.Shape == BreathWeaponShape.Cone ? "cone" : bw.Shape == BreathWeaponShape.Line ? "line" : "stream";
        BreathEffect effect = bw.FailedSaveEffect != null && bw.FailedSaveEffect.Kind != BreathEffectKind.None ? bw.FailedSaveEffect : null;

        // Roll damage: DamageCount × d(DamageDice), once for the whole breath; every creature in the area takes this one
        // total before its own save (decision D6 of the batch 11 design, batch 11 step 20, SPL-180).
        // A breath with no damage dice (the gorgon's petrifying breath, a metallic dragon's gas) deals none.
        int totalDamage = bw.DealsDamage
            ? DiceService.RollMultiple(bw.DamageCount, bw.DamageDice, "Breath weapon damage") + bw.DamageBonus
            : 0;
        // The effect's duration, rolled once for the breath as its damage is (delegated RAW reading 2026-12-02, the D6
        // analogy): every creature that fails its save suffers the same rounds.
        int effectRounds = effect != null ? BreathEffectRules.RollDurationRounds(effect) : 0;

        // Gather targets in the area
        var targets = new List<CharacterController>();
        if (bw.Shape == BreathWeaponShape.Stream)
        {
            // A stream strikes its one target (MM p.59): the creature it is aimed at while that is in the stream's squares, else
            // whoever is there in its stead (delegated RAW reading 2026-12-26, batch 17 step 21, as for a touch at a square).
            bool Meets(CharacterController c) => c != npc && c.Stats != null && !c.Stats.IsDead && AoESystem.IsCreatureInCells(cells, c)
                && breathAim.StreamSpace is CreatureLineOfEffect.Space there
                && VerticalGeometry.VerticalGapSquares(there.BottomFeet, there.HeightFeet, c.ElevationFeet, VerticalGeometry.HeightFeet(c)) == 0;
            CharacterController struck = Meets(aimTarget) ? aimTarget : GetAllCharacters().Find(c => c != null && Meets(c));
            if (struck != null)
                targets.Add(struck);
        }
        else
        {
            List<CharacterController> allChars = GetAllCharacters();
            for (int i = 0; i < allChars.Count; i++)
            {
                CharacterController c = allChars[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c == npc)
                    continue;
                // Any square of its space at its height, as BestDirectedAimAt counted it (batch 11 step 24 review; batch 16
                // step 5, DR11: the aim's volume).
                if (AoESystem.IsCreatureInArea(cells, breathAim.Volume, c))
                    targets.Add(c);
            }
        }

        string saveName = bw.SaveType.ToString();

        // Build combat log (a damaging breath's lines are unchanged since batch 11; an effect adds its own lines)
        var log = new System.Text.StringBuilder();
        log.AppendLine("═══════════════════════════════════");
        if (bw.DealsDamage)
        {
            log.AppendLine($"🔥 {PartyLog.Who(npc)} unleashes a {bw.RangeFeet}-ft {shapeName} of {bw.DamageType}!");
            log.AppendLine($"  Damage: {bw.DamageCount}d{bw.DamageDice}{(bw.DamageBonus != 0 ? (bw.DamageBonus > 0 ? "+" : "") + bw.DamageBonus : "")} = {totalDamage}");
        }
        else
        {
            log.AppendLine($"🔥 {PartyLog.Who(npc)} unleashes a {bw.RangeFeet}-ft {shapeName} of {bw.Label()}!");
        }
        if (effect != null)
            log.AppendLine($"  Effect on a failed save: {effect.Describe()}{(effect.IsPermanent || effect.Kind == BreathEffectKind.AbilityDamage ? "" : " = " + effectRounds + " rounds")}");
        log.AppendLine($"  Save DC {bw.SaveDC} ({saveName}) {(bw.SaveNegates ? "negates" : "for half damage")}");
        log.AppendLine($"  Targets: {PartyLog.Count(targets)} creature(s) in {cells.Count} squares");
        log.AppendLine();

        // The breath resolves for every creature in the area first: a reaction to its damage (the acid spray, D1) comes
        // once the whole breath has resolved.
        DeferAttackedReactions();
        try
        {
            for (int t = 0; t < targets.Count; t++)
            {
                CharacterController target = targets[t];
                log.AppendLine($"  --- {PartyLog.Who(target)} ---");

                // The one save roll (SaveRollRules, D13): the Luck reroll, natural 1 and 20 (PHB p.177), and the bonuses that
                // depend on the breathing creature (SaveContext.CreatureAbility: an alignment ward; SPL-018), and those against
                // enchantments when the mode's effect is one (the bronze repulsion gas, MM p.82; BreathEffectRules.SaveContextFor).
                SaveRoll breathSave = SaveRollRules.Roll(target.Stats, bw.SaveType, bw.SaveDC,
                    BreathEffectRules.SaveContextFor(bw, npc, breathAim.Volume), BreathWeaponSaveContext);
                int saveBonus = breathSave.Modifier;
                int saveRoll = breathSave.Roll;
                int saveTotal = breathSave.Total;
                bool saved = breathSave.Succeeded;

                int damageRolled = saved ? (bw.SaveNegates ? 0 : SpellSaveResolver.HalveDamage(totalDamage)) : totalDamage;

                // Evasion and Improved Evasion on a Reflex-half breath (PHB p.50, p.41-42; SpellSaveResolver.ApplyEvasion, SPL-090).
                string evasionNote = null;
                if (bw.IsReflexSave && !bw.SaveNegates && bw.DealsDamage)
                    damageRolled = SpellSaveResolver.ApplyEvasion(damageRolled, target.Stats, saved, out evasionNote);

                string saveResult = saved ? "SAVED" : "FAILED";
                log.AppendLine($"  {saveName} save DC {bw.SaveDC}:{PartyLog.Save(target, $"d20={saveRoll}+{saveBonus}=", saveTotal, breathSave.NaturalSuffix)} - {saveResult}{breathSave.NaturalSuffix}!");
                if (evasionNote != null)
                    log.AppendLine($"  {evasionNote}");

                // A breath weapon is a supernatural ability: immunity, Protection from Energy, resistance and Fire Shield
                // apply by its energy type, damage reduction does not (MM p.307); then the concentration and death checks
                // (SPL-004). The combat-end check runs once after every target.
                bool energyHarmedIt = !bw.DealsDamage;
                if (damageRolled > 0)
                {
                    int hpBefore = target.Stats.CurrentHP;
                    DamagePacket breathPacket = DamagePackets.Supernatural(npc.Stats.CharacterName + "'s breath weapon", bw.DamageType, saved && bw.IsReflexSave);
                    breathPacket.SourceCreature = npc;
                    DamageResolutionResult dealt = DealDamage(target, damageRolled, breathPacket);
                    int hpAfter = target.Stats.CurrentHP;
                    energyHarmedIt = dealt.FinalDamage > 0;

                    log.AppendLine($"  Damage: {dealt.FinalDamage} {bw.DamageType}{(saved && !bw.SaveNegates ? " (half)" : "")}{DescribeMitigation(dealt)}");
                    log.AppendLine("  " + PartyLog.HpChange(target, target.Stats.CharacterName, hpBefore, hpAfter));
                }

                // The failed-save effect (batch 16 step 10, CRE-077, R4-R6): after the damage, on a creature that failed
                // its save and still lives, unless it is immune.
                if (effect != null && !saved && !target.Stats.IsDead)
                {
                    string immune = BreathEffectRules.Immunity(effect, bw, npc, target, energyHarmedIt);
                    if (immune != null)
                        log.AppendLine($"  {PartyLog.Who(target)} is unaffected by the {effect.Name ?? "breath"}{PartyLog.Defense(target, $": {immune}")}.");
                    else
                    {
                        log.AppendLine($"  {ApplyBreathEffect(npc, target, bw, effect, effectRounds)}");
                        SpecialTrace.Mark(SpecialTrace.BreathEffect, npc, ScenarioHooks.Special != null ? effect.Kind + " -> " + target.Stats.CharacterName : null);
                    }
                }

                // A threatening act on every creature in the area: it ends a charm the breather or its apparent allies
                // hold on it (PHB p.209; batch 12 D15; batch 13 step 18 review).
                BreakCharmOnHostileAction(npc, target);

                if (target.Stats.IsDead)
                    log.AppendLine($"  💀 {PartyLog.Who(target)} has been slain!");

                log.AppendLine();
            }
        }
        finally
        {
            ResumeAttackedReactions(flush: false);
        }

        log.Append("═══════════════════════════════════");

        CombatUI?.ShowCombatLog(log.ToString());
        if (LogAttacksToConsole)
            Debug.Log(PartyLog.Plain(log.ToString()));

        // The reactions the breath triggered, after its log.
        FlushAttackedReactions();

        UpdateAllStatsUI();
        EvaluateCombatEnd("NPCBreathWeapon");

        yield return CombatPacing.Wait(1.0f);
    }

    /// <summary>The source id a breath effect's conditions carry ("breath:sleep gas").</summary>
    internal static string BreathEffectSourceId(BreathEffect effect) => "breath:" + (effect != null ? effect.Name ?? effect.Kind.ToString() : "effect");

    /// <summary>
    /// Applies <paramref name="effect"/> to <paramref name="target"/>, which failed its save against <paramref name="breather"/>'s
    /// breath mode <paramref name="bw"/> and is not immune (batch 16 step 10), through the appliers every other source uses,
    /// for <paramref name="rounds"/> rounds (the breath's one roll), and returns the log line:
    /// - petrification: Petrified, as the cockatrice's touch applies it (CharacterController.ApplyPetrification; MM p.138);
    /// - asleep: the Sleep spell's asleep state (ApplySleepState; the brass gas, MM p.80);
    /// - another condition (paralyzed): GameManager.ApplyCondition with Helpless, as Hold Person (the silver gas, MM p.87);
    /// - slowed: the Slow spell's effect (ApplySlowedState with a clone of the spell; the copper gas, MM p.83);
    /// - ability damage: CharacterController.ApplyAbilityDamage (the gold gas, MM p.85);
    /// - repulsion: the Suggested condition's leave-the-fight course away from the breather (SuggestedCourse.CompelledAway;
    ///   the bronze gas, MM p.82; delegated RAW reading 2026-12-02);
    /// - the mephits' torment: the Tormented condition, -4 AC and -2 on attack rolls (MM p.181-184).
    /// </summary>
    internal string ApplyBreathEffect(CharacterController breather, CharacterController target, BreathWeaponDefinition bw, BreathEffect effect, int rounds)
    {
        string who = target.Stats.CharacterName;
        string from = breather != null && breather.Stats != null ? breather.Stats.CharacterName : "the breath";
        string name = effect.Name ?? "breath";
        string sourceId = BreathEffectSourceId(effect);
        switch (effect.Kind)
        {
            case BreathEffectKind.Petrify:
                target.ApplyPetrification(breather, from, "Breath", sourceId);
                return $"🗿 {who} is turned to stone!";
            case BreathEffectKind.Condition:
                if (effect.Condition == CombatConditionType.Asleep)
                {
                    ApplySleepState(breather, target, rounds, bw != null ? bw.SaveDC : 1, name, sourceId, "Breath");
                    return $"💤 {who} falls asleep for {rounds} round(s)!";
                }
                ApplyCondition(target, effect.Condition, rounds, source: breather, sourceNameOverride: name, sourceCategory: "Breath", sourceId: sourceId);
                if (effect.Condition == CombatConditionType.Paralyzed)
                    ApplyCondition(target, CombatConditionType.Helpless, rounds, source: breather, sourceNameOverride: name, sourceCategory: "Breath", sourceId: sourceId);
                return $"⛓ {who} is {effect.Condition.ToString().ToLowerInvariant()} for {rounds} round(s)!";
            case BreathEffectKind.Slowed:
            {
                SpellData slow = SpellDatabase.GetSpell(SpellNames.SLOW)?.Clone(); // a clone: never the template (CRE-023)
                int hd = breather != null && breather.Stats != null ? Mathf.Max(1, breather.Stats.GetHitDice()) : 1;
                ActiveSpellEffect applied = ApplySlowedState(breather, target, slow, from + "'s " + name, hd, rounds, rounds);
                return applied != null ? $"🐌 {who} is slowed for {rounds} round(s)!" : $"{who} is not slowed (a stronger slow already holds).";
            }
            case BreathEffectKind.AbilityDamage:
                target.ApplyAbilityDamage(effect.Ability, effect.Amount, from + "'s " + name);
                return $"💪 {who} takes {effect.Amount} point(s) of {effect.Ability} damage!";
            case BreathEffectKind.Repel:
            {
                var data = new SuggestedConditionData
                {
                    Caster = breather,
                    CasterName = from,
                    Course = SuggestedCourse.CompelledAway,
                    SaveDC = 0, // neither sonic nor language-dependent: no countersong save (PHB p.29)
                    SourceEffectName = name
                };
                ApplyCondition(target, CombatConditionType.Suggested, rounds, source: breather, data: data, sourceNameOverride: name, sourceCategory: "Breath", sourceId: sourceId);
                return $"💨 {who} is compelled to move away from {from} for {rounds} round(s)!";
            }
            case BreathEffectKind.AttackAcPenalty:
                ApplyCondition(target, CombatConditionType.Tormented, rounds, source: breather, sourceNameOverride: name, sourceCategory: "Breath", sourceId: sourceId);
                return $"😖 {who} is tormented: -4 AC and -2 on attack rolls for {rounds} round(s)!";
            default:
                return $"{who} is unaffected.";
        }
    }

    /// <summary>
    /// An NPC cast through the catalog's cast entry (batch 13 step 6, a pure move): the request built by the caller as
    /// before, run by the cast executor through the cast core at once (RunCastSync). Returns whether it counts as cast.
    /// </summary>
    private bool RunAICastAction(CharacterController npc, SpellCastRequest request, CharacterController target = null)
    {
        ActionContext ctx = ActionContext.For(ActionIds.CastSpell, npc, ActorSource.AI, target);
        ctx.CoreRequest = request;
        ctx.Spell = request != null ? request.Spell : null;
        // A player-run readier waits for this cast (combat basics step 17): when the caller can wait
        // (AllowReadiedCastDeferral), the cast runs after the player's answer (RunDeferredReadiedCast) and counts as cast.
        if (TryDeferCastForReadiedPrompt(ctx))
            return true;
        ActionOutcome o = RunAIActionNow(ctx);
        return o.Performed;
    }
}
