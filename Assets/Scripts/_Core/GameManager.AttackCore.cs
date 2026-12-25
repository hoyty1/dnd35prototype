using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one attack-sequence executor for PCs and NPCs (batch 12 step 17, docs/designs/pc_npc_parity_batch12.md; CMB-091,
/// CMB-045, CMB-096, CMB-173; decision D9). <see cref="RunAttackSequence"/> runs an <see cref="AttackSequenceRequest"/>
/// (the Attack button's click, the Full Attack button, an NPC's attack or full attack, an AoO) step by step, the same
/// stages for every attacker (<see cref="AttackSequenceStage"/>):
/// 1. the decider names the step's target or stops (IAttackDecider.ChooseNextStep; PHB p.143: each attack may go to a
///    new target);
/// 2. one more step of this kind may be committed (CharacterController.CanCommitAttack: the attack ladder, the off-hand
///    count, the actions); the AI's maneuver may then take this melee step's place (CMB-102). A step is a main-hand,
///    natural or off-hand one (batch 12 step 18: an Off-Hand button's step, or the hand a two-weapon request picks, PHB
///    p.160, TwoWeaponStepKind), or a held charge's touch after its casting round (SPL-156: a melee touch in place of a
///    regular attack, whose ward, roll and effect are its delivery cast's; it skips stages 4, 5, 7 and 9);
/// 3. the attacker may attack that target (AttackLegality: the Resilient Sphere, the one-body-part hold bar, a known
///    failed ward save) and it is in reach or range for the step's mode; a foe the attacker does not see is attacked at a
///    square, which answers for both (AttackAim, SquareAttackRules; batch 17 step 8, PHB p.152);
/// 4. a ranged or thrown step: a weapon left to throw, the weapon usable (a crossbow loaded, CanAttackWithWeapon), a piece
///    of ammunition for a projectile (PHB p.113), and Rapid Shot declared before the first attack (PHB p.99, D9);
/// 5. the attempt rolls the attacker's one save against the target's Sanctuary or Hide from Undead (WardSaveLedger, D6):
///    a failure loses the step; before the sequence's first attempt, a bearer's frightful presence fires (batch 13 step 19,
///    D12; once per attack action, not for a charge, whose declaration fires it; a maneuver step fires it in the maneuver
///    core, ExecuteManeuver, when it is the action's first attack);
/// 6. the step is paid and recorded (CharacterController.TryCommitAttack: the standard action, then the move action for
///    the second step, PHB p.143);
/// 7. a ranged step provokes from each threatening foe (PHB p.141 Table 8-2), before every shot;
/// 8. the roll (CharacterController.ResolveAttackSequenceStep; Haste's extra natural attack by the decider's choice, or
///    the natural attack a PC's natural-attack button picked, AttackSequenceRequest.ChosenNaturalAttackIndex, CMB-200);
/// 9. the post-attack hook (OnAttackResolved).
/// The ranged weapon checks come before the ward's commit, so a shot that cannot be made rolls no ward save and spends
/// nothing (batch 12 step 14's rule for an empty quiver). It stops when the combat ends, the attacker drops or starts
/// grappling (PHB p.156), the decider stops or the steps run out. It commits costs only through the attack sequence; the
/// callers (CombatFlowService.PerformIterativeSequenceAttack, PerformFullAttackWithRetargetingAndFiveFootStep,
/// NPCPerformAttack, ThreatSystem.ExecuteAoO) do the UI continuation.
/// </summary>
public partial class GameManager
{
    /// <summary>The attack-sequence executor (see the class summary). A coroutine caller drives it inline; a synchronous one calls <see cref="RunAttackSequenceSync"/>.</summary>
    internal IEnumerator RunAttackSequence(AttackSequenceRequest req, AttackSequenceOutcome o)
    {
        if (o == null)
            o = new AttackSequenceOutcome();
        CharacterController attacker = req != null ? req.Attacker : null;
        CharacterController firstTarget = req != null ? req.InitialTarget : null;
        o.Aggregate = new FullAttackResult
        {
            Type = FullAttackResult.AttackType.FullAttack,
            Attacker = attacker,
            Defender = firstTarget,
            DefenderHPBefore = firstTarget != null && firstTarget.Stats != null ? firstTarget.Stats.CurrentHP : 0
        };
        if (req == null || attacker == null || attacker.Stats == null || req.Decider == null)
        {
            o.StopReason = "no attacker";
            o.Finished = true;
            yield break;
        }

        bool aoo = req.Kind == AttackSequenceKind.AoO;
        bool heldTouch = req.Kind == AttackSequenceKind.HeldChargeTouch;
        // The attack or pounce at the end of a charge (batch 12 step 21): prepaid steps, no ward commit (the charge's covers them).
        bool charge = req.Kind == AttackSequenceKind.Charge;
        // A readied attack (combat basics step 16): one prepaid step at full BAB with the weapon in hand, outside the attack sequence.
        bool readied = req.Kind == AttackSequenceKind.Readied;
        // Whirlwind Attack and Manyshot (combat basics step 19, CMB-022): prepaid steps (the core paid the full-round or the
        // standard action), Whirlwind's at its fixed opponents in turn, Manyshot's one roll for its arrows.
        bool whirlwind = req.Kind == AttackSequenceKind.Whirlwind;
        bool manyshot = req.Kind == AttackSequenceKind.Manyshot;
        bool featPrepaid = whirlwind || manyshot;

        // A readied action waiting for this creature's attack (T3; combat basics step 16, PHB p.160) fires just before the
        // sequence's first attack that is the attacker's own action (an attack, a full attack's first step, a charge's
        // attack, a held charge's touch), once that step passed its legality (stages 3 and 4), so an attack refused there
        // sets nothing off; not for an attack of opportunity or another readied attack. A maneuver step fires its own
        // (ExecuteManeuver). See the T3 point below.
        bool readyPending = !aoo && !readied;
        bool stoppedByReadied = false;
        bool readyStopChecked = false;
        int readyFiresBefore = _readiedFireCount;
        var state = new AttackSequenceState { Request = req, Outcome = o, CurrentTarget = firstTarget, CurrentSquare = req.InitialSquare };
        bool naturalSubstituteUsed = false;
        // The attacker's frightful presence fires once per attack sequence (D12; FirePresenceOnce): not for a charge (its
        // declaration fired it, ExecuteCharge), nor for a later sequence of an attack action that has made an attack this
        // turn (the Attack button's next click, the AI's next call), so a full attack fires it once. The test is the attacks
        // made, not the pool's mode: the PC path pays the step (MarkPaid) before the sequence runs.
        bool presencePending = attacker.HasFrightfulPresence && !charge
            && (aoo || readied || attacker.ProgressiveAttackPool.AttacksCommitted == 0);

        // Safety cap; the attack sequence itself ends the loop (CanCommitAttack). Sized so maneuvers and retargets (iterations
        // that commit no attack) cannot crowd out a many-headed creature's last steps.
        int cap = aoo || heldTouch || readied ? 1
            : manyshot ? 2 // its one step, then MaxSteps ends the loop
            : whirlwind ? (req.FixedTargets != null ? req.FixedTargets.Count : 0) + 1
            : attacker.GetMainHandAttackBudget(AttackStepKind.NaturalSequence) + attacker.GetIterativeAttackCount() + attacker.GetOffHandAttackCount()
                + attacker.GetNaturalAttackIndicesBesideWeapon().Count + 8;
        int iteration;
        for (iteration = 0; iteration < cap; iteration++)
        {
            if (CurrentPhase == TurnPhase.CombatOver)
            {
                o.CombatEnded = true;
                break;
            }
            if (attacker.Stats == null || CombatEndRules.IsOutOfFight(attacker))
            {
                o.AttackerOutOfFight = true;
                o.StopReason = o.StopReason ?? "the attacker is out of the fight";
                break;
            }
            if (!aoo && !attacker.CanTakeTurnActions())
            {
                o.StopReason = o.StopReason ?? "the attacker cannot act";
                break;
            }
            if (state.StepsTaken >= req.MaxSteps)
                break;

            // 1. The step's target, or stop.
            Stage(req, o, AttackSequenceStage.ChooseNextStep);
            AttackStepChoice choice = null;
            if (whirlwind)
            {
                // Whirlwind Attack's opponents in turn, for both deciders (PHB p.102: one attack against each): one that is
                // dead or gone is skipped (WhirlwindAttackRules).
                choice = NextWhirlwindTarget(req, state);
            }
            else
            {
                Coroutine choosing = req.Decider.ChooseNextStep(this, state, c => choice = c);
                if (choosing != null)
                    yield return choosing;
            }
            if (CurrentPhase == TurnPhase.CombatOver)
            {
                o.CombatEnded = true;
                break;
            }
            if (choice == null || choice.Stop || choice.Target == null || choice.Target.Stats == null)
            {
                o.StopReason = o.StopReason ?? (choice != null && !string.IsNullOrEmpty(choice.Reason) ? choice.Reason : "no target");
                break;
            }
            CharacterController target = choice.Target;
            state.CurrentTarget = target;
            state.CurrentSquare = choice.Square;
            // A charge's steps all go to the charge target; once it is dead the charge has nothing left to attack.
            if (charge && target.Stats.IsDead)
            {
                o.StopReason = o.StopReason ?? "the charge's target is dead";
                break;
            }

            // The step's intent, with the weapon in hand now (NextStepIntent).
            AttackIntent intent = NextStepIntent(req, attacker, out AttackStepKind kind, out bool ranged);
            if (state.ThrownSequence && kind != AttackStepKind.OffHand && !intent.IsThrowOf(intent.Weapon))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{attacker.Stats.CharacterName} has no weapon in hand to throw again."));
                o.StopReason = "no weapon left to throw";
                break;
            }
            // 2. One more step of this kind (an AoO is not a step of the attack sequence: ThreatSystem spent the AoO).
            Stage(req, o, AttackSequenceStage.CanCommitAttack);
            if (!aoo && !charge && !readied && !featPrepaid && !attacker.CanCommitAttack(kind, out string cannotCommitReason))
            {
                o.StopReason = cannotCommitReason;
                break;
            }
            // The natural attack the attacker picked for this step (a natural-attack button, batch 13 step 17, CMB-200): it must
            // still be unused, or, picked as Haste's extra attack, Haste's attack must still be unused (PHB p.239; CMB-106).
            // Refused before the step is rolled, paid or recorded (stage 6 pays; a natural-attack button's click is paid there
            // too, CMB-200), so a used natural attack is never made twice.
            bool chosenNatural = !aoo && !heldTouch && !charge && !readied && !featPrepaid && kind == AttackStepKind.NaturalSequence
                && req.ChosenNaturalAttackIndex >= 0 && state.StepsTaken == 0;
            if (chosenNatural && (req.ChosenNaturalAttackIsHasteExtra
                    ? !attacker.CanUseHasteExtraNaturalAttack()
                    : attacker.ProgressiveAttackPool.IsNaturalAttackUsed(req.ChosenNaturalAttackIndex)))
            {
                o.StopReason = req.ChosenNaturalAttackIsHasteExtra ? "no Haste attack left this turn" : "that natural attack is already used this turn";
                break;
            }

            // The AI's maneuver may replace this melee attack (CMB-102), at this step's bonus: the iterative BAB, or the BAB
            // of the natural attack it replaces (PHB p.141 Table 8-2 note 7, MM p.312). In a natural sequence at most one
            // substitute (an AI limit kept by the batch 14 step 9 maneuver scorer, C9). A declared smite keeps the step an attack (SmiteRules, CHR-020).
            // The step's intent goes with the maneuver (its two-weapon state: the main-hand penalty, PHB p.160; batch 12 step 19).
            bool stepManeuvered = false;
            if (req.TryStepManeuver != null && !ranged && !aoo && !heldTouch && !charge && kind != AttackStepKind.OffHand
                && kind != AttackStepKind.NaturalBesideWeapon
                && !(naturalSubstituteUsed && kind == AttackStepKind.NaturalSequence)
                && attacker.Stats.DeclaredSmite == SmiteSource.None)
            {
                _maneuverStepIntent = intent;
                try { stepManeuvered = req.TryStepManeuver(attacker, target); }
                finally { _maneuverStepIntent = null; }
            }
            if (stepManeuvered)
            {
                // A maneuver made in place of the attack is an attack (a trip attack, PHB p.158): the maneuver core fired the
                // presence before its roll when it was the action's first attack (ExecuteManeuver), so no later step does;
                // and the readied actions waiting for the attack (T3).
                presencePending = false;
                readyPending = false;
                o.ManeuversUsed++;
                if (kind == AttackStepKind.NaturalSequence)
                    naturalSubstituteUsed = true;
                // A grapple started by a substitute: the remaining steps become grapple actions (the caller hands them on).
                if (attacker.IsGrappling())
                {
                    o.StartedGrapple = true;
                    o.StopReason = "grappling: the remaining attacks become grapple actions (PHB p.156)";
                    break;
                }
                // A failed trip may wait on a controllable defender's counter-trip choice (PHB p.158, CMB-079).
                if (IsAwaitingCounterTripChoice)
                    yield return new WaitWhile(() => IsAwaitingCounterTripChoice);
                // A non-substitute (coup de grace, bull rush) spent the action: the next CanCommitAttack stops the loop.
                continue;
            }

            // 3. May this attacker attack that target, in reach or range for the step's mode?
            Stage(req, o, AttackSequenceStage.CanDirectlyAttack);
            // A held-charge touch: the sphere, the hold bar and the touch's reach (the unarmed reach, PHB p.141); the ward is
            // the delivery's (its cast's own ward commit). Any other step: its weapon's reach or range below.
            // A foe the attacker does not see is attacked at a square (AttackAim); not by an attack of opportunity or a charge,
            // which need a foe that is seen or at least there.
            DirectAttackKind attackKind = heldTouch ? DirectAttackKind.Touch : aoo ? DirectAttackKind.AoO : DirectAttackKind.Weapon;
            AttackLegalityChecks checks = heldTouch
                ? AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Reach | AttackLegalityChecks.LineOfEffect
                : AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect;
            AttackAim aim = null;
            Legality legality;
            if (aoo || charge)
            {
                legality = AttackLegality.Check(attacker, target, attackKind, intent, checks);
                if (legality.Ok && charge && !IsTargetInStepRange(attacker, target, intent))
                    legality = Legality.Refused($"{target.Stats.CharacterName} is out of {attacker.Stats.CharacterName}'s reach or range");
            }
            else
            {
                legality = SquareAttackRules.Check(attacker, target, choice.Square, attackKind, intent, checks, stepRange: !heldTouch, out aim);
            }
            if (!legality.Ok)
            {
                // A Whirlwind Attack's opponent it can no longer attack is skipped; the others are still attacked.
                if (whirlwind)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("🌀", $"{attacker.Stats.CharacterName}'s Whirlwind Attack skips {target.Stats.CharacterName}: {legality.Reason}."));
                    continue;
                }
                o.StopReason = legality.Reason;
                o.StoppedByLegality = true;
                break;
            }
            if (aim == null)
                LightBearers.TurnsTo(attacker, target);

            // 4. A ranged or thrown step: a weapon to throw, a usable weapon (a loaded crossbow), ammunition; Rapid Shot.
            if (ranged)
            {
                Stage(req, o, AttackSequenceStage.RangedWeaponChecks);
                if (!CanShootWithWeapon(attacker, intent.Weapon, out string cannotShootReason))
                {
                    o.StopReason = cannotShootReason;
                    break;
                }
                if (!state.RangedChecked && kind != AttackStepKind.OffHand)
                {
                    state.RangedChecked = true;
                    state.ThrownSequence = intent.IsThrowOf(intent.Weapon);
                    // The intent's Rapid Shot: the PC toggle, or the AI's choice (AttackIntent.ForAI; AI-055).
                    if (intent.RapidShot)
                        TryDeclareRapidShotForAttack(attacker, intent.Weapon, true, wanted: true);
                }
            }

            // T3 (combat basics step 16, PHB p.160): the readied actions waiting for this attack fire now, before the
            // presence, the ward's save, the payment and the roll. One (here or inside a maneuver step the AI tried first)
            // that leaves the attacker unable to attack (out of the fight, paralyzed, dazed: ReadyRules.AttackerStoppedByReadied)
            // or ends the fight stops the sequence with this step unpaid; AttackerOutOfFight when it can take no action more.
            if (readyPending)
            {
                readyPending = false;
                // A player-run readier is asked first (combat basics step 17, PHB p.160: it may decline); the prompt's
                // wait suspends a synchronous run (RunAttackSequenceSync), and inside RunAIActionNow nothing is asked.
                if (req.CallerCanWait && ReadiedPromptDue(ReadyPoint.Attack, attacker, entered: false, spellLike: false))
                {
                    yield return AskReadiedReactions(ReadyPoint.Attack, attacker, entered: false, spellLike: false,
                        $"{attacker.Stats.CharacterName} attacks");
                    if (attacker.Stats == null)
                        break;
                }
                FireReadiedOnAttack(attacker);
            }
            if (!readyStopChecked && _readiedFireCount != readyFiresBefore)
            {
                readyStopChecked = true;
                if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.AttackerStoppedByReadied(attacker))
                {
                    stoppedByReadied = true;
                    o.CombatEnded = CurrentPhase == TurnPhase.CombatOver;
                    o.AttackerOutOfFight = ReadyRules.TriggerActorStopped(attacker);
                    o.StopReason = "stopped by a readied action";
                    UpdateAllStatsUI();
                    break;
                }
                // The target died in the readied action (slain by an attack of opportunity its readied shot provoked): an AI
                // or full attack picks its next target (ChooseNextStep), any other attack is not made.
                if (target.Stats.IsDead && AttackSquare.IsFree(choice.Square))
                    target = SquareAttackRules.StandIn(attacker) ?? target;
                if (target.Stats.IsDead)
                {
                    UpdateAllStatsUI();
                    if (req.Kind == AttackSequenceKind.AI || req.Kind == AttackSequenceKind.UiFullAttack || whirlwind)
                    {
                        state.CurrentTarget = null;
                        continue;
                    }
                    o.StopReason = "the target fell before the attack";
                    break;
                }
            }

            // The bearer's frightful presence (MM p.69, p.309; batch 13 step 19, D12): once per attack sequence, as its first
            // attack is made, before the ward's save and the roll, for every attacker, PC or NPC; an attack of opportunity
            // is an attack (delegated RAW reading).
            if (presencePending && FirePresenceOnce(attacker, aoo, ref presencePending))
            {
                o.CombatEnded = true;
                break;
            }

            // Who is in the square now, after what the readied actions did (batch 17 step 8): the creature struck takes the
            // target's place for this step, the decider's current target stays; nobody there, and the step is spent on air.
            bool atNobody = false;
            if (aim != null)
            {
                SquareAttackRules.FindStruck(aim, attacker, target, attackKind, intent, ranged);
                atNobody = aim.Struck == null;
                if (!atNobody)
                    target = aim.Struck;
            }

            // 5. The ward's save (D6): a failure loses the step (it is still spent). A held-charge touch's ward is its cast's;
            // a charge's is the charge's own commit, made once for its attack or pounce (ChargeCore).
            if (!heldTouch && !charge)
                Stage(req, o, AttackSequenceStage.WardCommit);
            if (!heldTouch && !charge && !atNobody && AttackLegality.CommitWard(attacker, target, aoo ? DirectAttackKind.AoO : DirectAttackKind.Weapon, intent) == WardVerdict.Failed)
            {
                int lostBeside = kind == AttackStepKind.NaturalBesideWeapon ? attacker.NextNaturalAttackBesideWeaponIndex() : -1;
                if (!aoo && !readied && !featPrepaid && attacker.TryCommitAttack(kind, out _, out _))
                {
                    // A natural attack beside a weapon lost to the ward is used up (CMB-077).
                    if (kind == AttackStepKind.NaturalBesideWeapon)
                        attacker.ProgressiveAttackPool.MarkNaturalAttackUsed(lostBeside);
                    // The picked natural attack is the one lost (CMB-200); else the next one in the executor's order.
                    else if (kind == AttackStepKind.NaturalSequence && chosenNatural && req.ChosenNaturalAttackIsHasteExtra)
                        attacker.MarkHasteExtraNaturalAttackUsed();
                    else if (kind == AttackStepKind.NaturalSequence && chosenNatural)
                        attacker.ProgressiveAttackPool.MarkNaturalAttackUsed(req.ChosenNaturalAttackIndex);
                    else if (kind == AttackStepKind.NaturalSequence)
                        LoseNextNaturalAttack(attacker);
                }
                state.StepsTaken++;
                o.StepsLostToWard++;
                UpdateAllStatsUI();
                continue;
            }

            // 6. Pay and record the step.
            Stage(req, o, AttackSequenceStage.TryCommitAttack);
            int stepIndex = -1;
            int naturalIndex = -1;
            int offHandIndex = attacker.ProgressiveAttackPool.OffHandStepsUsed;
            // A lone attack with the off-hand weapon (the attack action, on a turn that can no longer become a full attack)
            // is no two-weapon fighting: no extra attack, so no Table 8-10 penalty; it keeps the half Strength on damage
            // (PHB p.160, p.134; delegated RAW reading 2026-10-28). Read before the step is recorded.
            bool loneOffHandAttack = kind == AttackStepKind.OffHand && !aoo
                && attacker.ProgressiveAttackPool.Mode == ProgressiveAttackMode.None
                && attacker.ProgressiveAttackPool.OffHandStepsUsed == 0
                && !attacker.CanStillReachFullAttack();
            bool hasteNaturalStep = false;
            if (charge)
            {
                // Prepaid: the charge core spent the charge's action; the step index is the pounce's natural-attack index.
                stepIndex = state.StepsTaken;
            }
            else if (featPrepaid)
            {
                // Prepaid: the Whirlwind Attack or Manyshot core spent the action before the sequence.
                stepIndex = 0;
            }
            else if (!aoo && !readied)
            {
                // The natural attack this step makes: the attacker's pick (checked at stage 2), else the step's own when
                // unused, else the first unused one, else Haste's extra natural attack (CMB-106); read before the step is
                // recorded.
                if (chosenNatural)
                {
                    hasteNaturalStep = req.ChosenNaturalAttackIsHasteExtra;
                    naturalIndex = hasteNaturalStep ? -1 : req.ChosenNaturalAttackIndex;
                }
                else if (kind == AttackStepKind.NaturalSequence && !ResolveNextNaturalAttack(attacker, out naturalIndex, out hasteNaturalStep))
                {
                    o.StopReason = "no natural attack left";
                    break;
                }
                else if (kind == AttackStepKind.NaturalBesideWeapon && (naturalIndex = attacker.NextNaturalAttackBesideWeaponIndex()) < 0)
                {
                    o.StopReason = "no natural attack left beside the weapon";
                    break;
                }
                if (!attacker.TryCommitAttack(kind, out stepIndex, out string payReason))
                {
                    o.StopReason = payReason;
                    break;
                }
            }
            state.StepsTaken++;

            // 8 (a held-charge touch). The step is paid; the delivery's cast rolls the touch at this step's BAB (the full BAB
            // for the attack action or a full attack's first step, the iterative BAB of a later one: the touch is made in
            // place of that attack, PHB p.141, p.143), resolves the spell, its PostCast stage keeps the charge on a miss and
            // its CombatEnd stage checks the end of combat (SPL-156).
            if (heldTouch)
            {
                Stage(req, o, AttackSequenceStage.ResolveStep);
                int stepBab = stepIndex > 0 ? attacker.GetMainHandAttackStepBAB(stepIndex) : attacker.Stats.BaseAttackBonus;
                if (atNobody)
                {
                    // The touch found nobody: rolled like any other, and the charge is still held (PHB p.141). It is an attack all the
                    // same: heard (DMG p.295), and the end of the toucher's invisibility, as a weapon's blow at an empty square is.
                    SpellData held = attacker.Spellcasting != null ? attacker.Spellcasting.HeldTouchSpell : null;
                    BreakInvisibilityOnHostileSpellCast(attacker, held, target, atSquare: true);
                    TouchAttackRules.RollAtEmptySquare();
                    CombatUI?.ShowCombatLog(TouchAttackRules.MissedHeldTouchText(attacker, aim.Where, held));
                    o.AttacksMade++;
                    o.TouchedNobody = true;
                    break;
                }
                bool delivered = req.DeliverHeldCharge != null && req.DeliverHeldCharge(attacker, target, stepBab);
                if (delivered)
                    o.AttacksMade++;
                else
                    o.StopReason = o.StopReason ?? "the delivery was not made";
                if (CurrentPhase == TurnPhase.CombatOver)
                    o.CombatEnded = true;
                break;
            }

            RangeInfo rangeInfo = aoo ? null : CalculateRangeInfo(attacker, target, intent, atNobody ? aim : null);
            CharacterController flankPartner = null;
            bool isFlanking = !atNobody && CombatUtils.IsAttackerFlanking(attacker, target, GetAllCharacters(), out flankPartner);
            int flankBonus = isFlanking ? CombatUtils.FlankingAttackBonus : 0;
            string partnerName = flankPartner != null && flankPartner.Stats != null ? flankPartner.Stats.CharacterName : null;

            // 7. A ranged step provokes from each threatening foe (PHB p.141 Table 8-2), every shot (CMB-091, CMB-045).
            if (ranged)
            {
                Stage(req, o, AttackSequenceStage.RangedAoO);
                bool survived = _combatFlowService == null || _combatFlowService.ResolveRangedAttackAoOIfProvoked(attacker, rangeInfo, intent);
                if (CurrentPhase == TurnPhase.CombatOver)
                {
                    o.CombatEnded = true;
                    break;
                }
                if (!survived || CombatEndRules.IsOutOfFight(attacker))
                {
                    o.AttackerOutOfFight = true;
                    o.StopReason = "the attacker was dropped by an attack of opportunity";
                    break;
                }
                // An AoO can grab the shooter (Improved Grab, D8): a creature grappling acts only through grapple actions
                // (PHB p.156), so the shot is lost (the step stays spent). An AoO that left the weapon unusable (a pin, a
                // condition) stops it the same way.
                if (attacker.IsGrappling())
                {
                    o.StartedGrapple = true;
                    o.StopReason = "grappled by an attack of opportunity: the shot is lost (PHB p.156)";
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", $"{attacker.Stats.CharacterName} is grappled by the attack of opportunity and loses the shot (PHB p.156)."));
                    break;
                }
                // The same weapon rule as stage 4, so a shooter tripped by the attack of opportunity (a wolf's bite, MM
                // p.283) loses the shot: a prone attacker shoots only a crossbow or shuriken (PHB p.151; R1, CMB-196).
                if (!attacker.CanAttackWithWeapon(intent.Weapon, out string afterAoOReason, rangedAttack: true))
                {
                    o.StopReason = afterAoOReason;
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{attacker.Stats.CharacterName} cannot shoot after the attack of opportunity: {afterAoOReason}"));
                    break;
                }
            }
            // 7 (an unarmed step). An unarmed attack provokes from the armed creature it attacks, before the attack (PHB p.139;
            // combat basics step 8, CMB-135): every step with no weapon (an unarmed strike, a charge's included), PC or NPC; a
            // natural weapon or Improved Unarmed Strike arms the attacker (CharacterController.DoesUnarmedAttackProvoke).
            else if (!aoo && !atNobody && intent.Weapon == null && kind != AttackStepKind.NaturalBesideWeapon
                && ThreatSystem.GetUnarmedAttackAoOProvoker(attacker, target) != null)
            {
                Stage(req, o, AttackSequenceStage.UnarmedAoO);
                if (!ResolveUnarmedAttackAoO(attacker, target, out string unarmedStop))
                {
                    if (CurrentPhase == TurnPhase.CombatOver)
                        o.CombatEnded = true;
                    if (CombatEndRules.IsOutOfFight(attacker))
                        o.AttackerOutOfFight = true;
                    if (attacker.IsGrappling())
                        o.StartedGrapple = true;
                    o.StopReason = unarmedStop;
                    break;
                }
            }

            // 7 (a ranged step into a grapple). The shot strikes a random grappling combatant (PHB p.151, Table 8-6 note 3;
            // combat basics step 21, CMB-297): the step's target becomes the one struck for this roll; the decider's
            // current target stays the declared one for the next step.
            if (ranged && !aoo && !atNobody)
            {
                CharacterController struck = PickGrapplerStruckByRangedAttack(attacker, target, out string intoGrappleLog, weaponAttack: true);
                if (!string.IsNullOrEmpty(intoGrappleLog) && aim == null)
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎯", intoGrappleLog));
                if (struck != null && struck != target)
                {
                    target = struck;
                    aim?.Strike(struck);
                    rangeInfo = CalculateRangeInfo(attacker, target, intent);
                    isFlanking = false;
                    flankBonus = 0;
                    partnerName = null;
                }
            }

            // 8. The roll.
            Stage(req, o, AttackSequenceStage.ResolveStep);
            var step = new AttackSequenceStep
            {
                Target = target,
                Intent = intent,
                Kind = kind,
                StepIndex = stepIndex,
                NaturalAttackIndex = naturalIndex,
                HasteNaturalStep = hasteNaturalStep,
                IsRanged = ranged,
                RangeInfo = rangeInfo,
                IsFlanking = isFlanking,
                FlankBonus = flankBonus,
                PartnerName = partnerName,
            };
            CombatResult result;
            string label;
            List<CombatResult> manyshotArrows = null;
            int picked = -1;
            if (kind == AttackStepKind.NaturalSequence && hasteNaturalStep && !aoo && !readied && !featPrepaid && !charge)
            {
                // Haste's extra natural attack: the attacker picks the natural weapon (PHB p.239; CMB-106, CMB-124),
                // already picked by a natural-attack button (CMB-200).
                if (chosenNatural)
                {
                    picked = req.ChosenNaturalAttackIndex;
                }
                else
                {
                    Coroutine hastePrompt = req.Decider.ChooseHasteNaturalAttack(this, attacker, target, req.Profile, 0, c => picked = c);
                    if (hastePrompt != null)
                        yield return hastePrompt;
                }
                if (picked < 0)
                    picked = attacker.GetDefaultHasteNaturalAttackIndex();
                step.NaturalAttackIndex = picked;
                if (target.Stats == null || target.Stats.IsDead || CombatEndRules.IsOutOfFight(attacker))
                {
                    o.StopReason = "the Haste attack's target or attacker is gone";
                    break;
                }
            }
            // Nothing waits from here to the end of the roll, so the square goes with this step alone.
            attacker.StepAim = aim;
            try
            {
            if (aoo)
            {
                // Never the ranged weapon in hand: a creature holding only one attacks with its natural weapon or unarmed strike
                // (ThreatSystem.ResolveAoOAttack; combat basics step 8, CMB-194).
                result = attacker.Attack(target, isFlanking, flankBonus, partnerName, null, null, req.AoOWeapon, req.AoOAttackModifier,
                    unarmedStrike: req.AoOKind == AoOAttackKind.UnarmedStrike, naturalWeapon: req.AoOKind == AoOAttackKind.Natural);
                label = "Attack of opportunity";
            }
            else if (readied)
            {
                // A readied attack (PHB p.160): full BAB; a weapon set against a charge deals double damage to a charging
                // target (PHB p.116-121, CMB-273; ReadyRules.DamageMultiplier).
                result = attacker.ResolveReadiedAttack(target, isFlanking, flankBonus, partnerName, rangeInfo, intent.Weapon,
                    ReadyRules.DamageMultiplier(intent.Weapon, target, ranged));
                label = "Readied attack";
            }
            else if (whirlwind)
            {
                // One melee attack at full BAB with the weapon in hand (or the unarmed strike or primary natural attack; PHB p.102).
                result = attacker.Attack(target, isFlanking, flankBonus, partnerName, rangeInfo, null, intent.Weapon);
                label = "Whirlwind Attack";
            }
            else if (manyshot)
            {
                // One roll for every arrow (PHB p.97; CharacterController.ResolveManyshotAttack).
                manyshotArrows = new List<CombatResult>();
                result = attacker.ResolveManyshotAttack(target, isFlanking, flankBonus, partnerName, rangeInfo, intent.Weapon,
                    Mathf.Max(2, req.ManyshotArrows), manyshotArrows);
                label = $"Manyshot ({Mathf.Max(2, req.ManyshotArrows)} arrows)";
                step.ExtraResults = manyshotArrows;
            }
            else if (charge)
            {
                result = ResolveChargeStep(attacker, target, req, stepIndex, isFlanking, flankBonus, partnerName, out label);
                if (result == null)
                {
                    o.StopReason = req.ChargePounce ? "no natural attack left" : "the step made no attack";
                    break;
                }
            }
            else
            {
                int resolveIndex = stepIndex;
                int hasteChoice = -1;
                if (kind == AttackStepKind.NaturalSequence)
                {
                    resolveIndex = hasteNaturalStep ? attacker.GetHasteExtraNaturalStepIndex() : naturalIndex;
                    hasteChoice = picked;
                }
                result = kind == AttackStepKind.NaturalBesideWeapon
                    ? attacker.ResolveNaturalAttackBesideWeaponStep(target, naturalIndex, isFlanking, flankBonus, partnerName, rangeInfo, out label)
                    : kind == AttackStepKind.OffHand
                    ? attacker.ResolveOffHandAttackStep(target, offHandIndex, isFlanking, flankBonus, partnerName, rangeInfo, intent.Weapon, out label,
                        twoWeaponPenalty: !loneOffHandAttack)
                    : attacker.ResolveAttackSequenceStep(target, kind, resolveIndex, isFlanking, flankBonus, partnerName, rangeInfo,
                        intent.Weapon, kind == AttackStepKind.MainHand ? req.MainHandBabAdjustment : 0, out label, hasteChoice,
                        // A main-hand step of a two-weapon attack: the main weapon is in one hand (PHB p.160; CMB-312).
                        twoWeaponSequence: kind == AttackStepKind.MainHand && (req.InterleaveOffHand || req.MainHandBabAdjustment != 0));
            }
            }
            finally
            {
                attacker.StepAim = null;
            }

            if (result == null)
            {
                o.StopReason = "the step made no attack";
                break;
            }

            if (string.IsNullOrEmpty(label))
                label = kind == AttackStepKind.OffHand ? $"Off hand {offHandIndex + 1}" : $"Attack {stepIndex + 1}";
            step.Result = result;
            step.Aim = aim;
            step.Label = label;
            o.AttacksMade++;
            o.LastResult = result;
            o.LastStep = step;
            o.Aggregate.Attacks.Add(result);
            o.Aggregate.AttackLabels.Add(label);
            if (manyshotArrows != null)
                for (int a = 0; a < manyshotArrows.Count; a++)
                {
                    o.Aggregate.Attacks.Add(manyshotArrows[a]);
                    o.Aggregate.AttackLabels.Add($"{label}, arrow {manyshotArrows[a].ManyshotArrowIndex}");
                }
            if (aim != null && aim.Meant != null)
            {
                o.AttackedUnseen.TryGetValue(aim.Meant, out bool hitThere);
                o.AttackedUnseen[aim.Meant] = hitThere || result.Hit || (manyshotArrows != null && manyshotArrows.Exists(a => a != null && a.Hit));
            }
            if (aoo)
                req.OnAoOResolved?.Invoke(result);

            // 9. The post-attack hook: the caller's log lines, the thrown drop and ammunition, Concentration, reactions, the
            // free trip, Improved Grab, Cleave, the summon cleanup and the combat-end check.
            Stage(req, o, AttackSequenceStage.OnAttackResolved);
            AttackOrigin origin = req.Origin;
            if (req.Kind == AttackSequenceKind.AI)
                origin = !ranged ? AttackOrigin.NpcMelee
                    : attacker.ProgressiveAttackPool.IsFullAttack ? AttackOrigin.NpcRangedFull : AttackOrigin.NpcRangedSingle;
            AttackResolution resolution = AttackResolution.Create(origin, attacker, target, intent).With(result);
            if (manyshotArrows != null)
                resolution.With(manyshotArrows);
            // Whirlwind Attack forfeits Cleave and Great Cleave (PHB p.102).
            resolution.NoCleave = whirlwind;
            resolution.Aim = aim;
            resolution.Decider = req.Decider;
            resolution.RangeInfo = rangeInfo;
            resolution.CombatEndContext = req.CombatEndContext;
            resolution.CallerCanWait = req.CallerCanWait;
            AttackSequenceStep reported = step;
            resolution.ReportStep = () =>
            {
                if (req.ReportStep != null)
                {
                    req.ReportStep(reported);
                }
                else
                {
                    CombatUI?.ShowCombatLog(reported.Result.GetAttackBreakdown(reported.Label));
                    if (reported.ExtraResults != null)
                        for (int a = 0; a < reported.ExtraResults.Count; a++)
                            CombatUI?.ShowCombatLog(reported.ExtraResults[a].GetAttackBreakdown($"{reported.Label}, arrow {reported.ExtraResults[a].ManyshotArrowIndex}"));
                    UpdateAllStatsUI();
                }
            };
            var post = new PostAttackOutcome();
            IEnumerator hook = OnAttackResolved(resolution, post);
            while (hook.MoveNext())
                yield return hook.Current;
            state.PreviousStep = step;
            // Every Manyshot arrow is fired and spent, hit or miss (PHB p.97): the hook spent one per arrow resolved. A first
            // result refused before the roll (NotMade) fired nothing, so nothing more is spent (step 19 review).
            if (manyshot && result != null && !result.NotMade)
                SpendUnresolvedManyshotArrows(attacker, intent.Weapon, Mathf.Max(2, req.ManyshotArrows) - 1 - manyshotArrows.Count);

            if (post.CombatEnded || CurrentPhase == TurnPhase.CombatOver)
            {
                o.CombatEnded = true;
                break;
            }
            if (post.AttackerOutOfFight)
            {
                o.AttackerOutOfFight = true;
                o.StopReason = "the attacker is out of the fight";
                break;
            }
            // A creature grappling acts only through grapple actions (PHB p.156; CMB-149): once its Improved Grab takes hold the
            // remaining steps become grapple actions. A hold with one body part (MM p.310) leaves it ungrappled.
            if (!aoo && attacker.IsGrappling())
            {
                o.StartedGrapple = true;
                o.StopReason = "grappling: the remaining attacks become grapple actions (PHB p.156)";
                break;
            }
        }

        if (iteration >= cap && !aoo)
            Debug.LogWarning($"[AttackSequence] {attacker.Stats?.CharacterName} hit the safety cap of {cap} iterations.");

        // A pounce's rakes (MM p.313: no grapple needed; delegated RAW reading 2026-10-14, CMB-144), after its natural attacks.
        if (charge && req.ChargePounce && !o.CombatEnded && !stoppedByReadied && CurrentPhase != TurnPhase.CombatOver)
            ResolvePounceRakes(attacker, firstTarget, o);

        CharacterController defender = o.Aggregate.Defender;
        o.Aggregate.DefenderHPAfter = defender != null && defender.Stats != null ? defender.Stats.CurrentHP : o.Aggregate.DefenderHPBefore;
        o.Aggregate.TargetKilled = defender != null && defender.Stats != null && defender.Stats.IsDead;
        o.RapidShotDeclared = attacker.IsRapidShotDeclared;
        o.Finished = true;
    }

    /// <summary>
    /// Fires <paramref name="attacker"/>'s frightful presence for this attack sequence (<see cref="TriggerFrightfulPresence"/>,
    /// D12) and clears <paramref name="pending"/>. Returns true when the combat is over afterwards.
    /// </summary>
    private bool FirePresenceOnce(CharacterController attacker, bool aoo, ref bool pending)
    {
        pending = false;
        TriggerFrightfulPresence(attacker, aoo ? "makes an attack of opportunity" : "attacks");
        return CurrentPhase == TurnPhase.CombatOver;
    }

    /// <summary>
    /// A Whirlwind Attack's next opponent (<see cref="AttackSequenceRequest.FixedTargets"/> from
    /// <see cref="AttackSequenceState.FixedTargetIndex"/>): the first still alive and in play, or a stop when none is left.
    /// </summary>
    private static AttackStepChoice NextWhirlwindTarget(AttackSequenceRequest req, AttackSequenceState state)
    {
        List<CharacterController> list = req.FixedTargets;
        while (list != null && state.FixedTargetIndex < list.Count)
        {
            CharacterController t = list[state.FixedTargetIndex++];
            if (t != null && t.Stats != null && !t.Stats.IsDead && !t.IsRemovedFromPlay)
                return AttackStepChoice.At(t);
        }
        return AttackStepChoice.StopWith("no opponent left within reach");
    }

    /// <summary>The Manyshot arrows fired that no result spent (a miss, a slain target): one piece of ammunition each (PHB p.97, p.113).</summary>
    private void SpendUnresolvedManyshotArrows(CharacterController attacker, ItemData bow, int count)
    {
        if (attacker == null || bow == null || !bow.IsProjectileWeapon || _combatFlowService == null)
            return;
        for (int i = 0; i < count; i++)
            _combatFlowService.ConsumeAmmoForAttack(attacker, bow);
    }

    /// <summary>
    /// <see cref="RunAttackSequence"/> for a synchronous caller: runs it inline and returns false when it finished. When it
    /// waits (a player's prompt, a counter-trip answer) it returns true and the rest runs as a coroutine.
    /// <paramref name="onDone"/> is called when it ends, at once or later.
    /// </summary>
    internal bool RunAttackSequenceSync(AttackSequenceRequest req, AttackSequenceOutcome o, Action onDone = null)
    {
        IEnumerator run = RunAttackSequence(req, o);
        while (run.MoveNext())
        {
            object wait = run.Current;
            if (wait == null)
                continue;
            if (o != null)
                o.Suspended = true;
            StartCoroutine(ContinueAttackResolved(run, wait, onDone));
            return true;
        }
        onDone?.Invoke();
        return false;
    }

    /// <summary>
    /// The attack of opportunity an unarmed attack by <paramref name="attacker"/> on <paramref name="target"/> provokes
    /// (PHB p.139: from the armed creature attacked, before the attack; combat basics step 8, CMB-135), when one is due
    /// (ThreatSystem.GetUnarmedAttackAoOProvoker), made at once, PC or NPC (every attack of opportunity is automatic, Q4's
    /// default). Returns false when the attack may not follow: the attacker is out of the fight, the combat ended, or the
    /// attack of opportunity grabbed it (a grappling creature attacks only through the grapple, PHB p.156), with
    /// <paramref name="stopReason"/>; true otherwise (also when no attack of opportunity was due or made). Also false when
    /// the attack of opportunity left the attacker unable to attack (paralyzed by a ghoul's claw, stunned, dazed:
    /// CharacterController.CanAttackWithWeapon, as the ranged stage re-checks after its attack of opportunity). Read by every
    /// unarmed step of the attack sequence (<see cref="RunAttackSequence"/>, after the ward's commit at stage 5; each Whirlwind
    /// Attack attack is such a step since combat basics step 19) and by a Cleave attack (RunPostAttackCleave, after its ward
    /// commit); a charge's ward is committed before its attack sequence (ResolveChargeEnd), so the order is
    /// the same everywhere: the ward, then the provoked attack of opportunity, then the attack.
    /// The grapple's own attacks keep PHB p.156, and the Improved Trip attack its own check (ResolvePendingImprovedTripAttack).
    /// </summary>
    internal bool ResolveUnarmedAttackAoO(CharacterController attacker, CharacterController target, out string stopReason)
    {
        stopReason = null;
        CharacterController provoker = ThreatSystem.GetUnarmedAttackAoOProvoker(attacker, target);
        if (provoker == null)
            return true;

        // The provoker test already leaves out every refusal ExecuteAoO makes before it spends the attack of opportunity (total
        // concealment and a held charge's delivery legality included), so the line names an attack of opportunity that is made.
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{attacker.Stats.CharacterName} attacks {target.Stats.CharacterName} unarmed and provokes an attack of opportunity (PHB p.139)."));
        CombatResult aoo = ThreatSystem.ExecuteAoO(provoker, attacker, trigger: "unarmed");
        if (aoo != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"AoO vs unarmed attack: {aoo.GetDetailedSummary()}"));
        UpdateAllStatsUI();

        if (CurrentPhase == TurnPhase.CombatOver)
        {
            stopReason = "the combat ended on the attack of opportunity";
            return false;
        }
        if (attacker.Stats == null || CombatEndRules.IsOutOfFight(attacker))
        {
            stopReason = "the attacker was dropped by an attack of opportunity";
            return false;
        }
        if (attacker.IsGrappling())
        {
            stopReason = "grappled by an attack of opportunity: the attack is lost (PHB p.156)";
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", $"{attacker.Stats.CharacterName} is grappled by the attack of opportunity and loses the attack (PHB p.156)."));
            return false;
        }
        if (target.Stats == null || target.Stats.IsDead)
        {
            stopReason = "the target is gone";
            return false;
        }
        // The same weapon rule as the ranged stage's re-check: an attack of opportunity that paralyzed, stunned or dazed the
        // attacker (a ghoul's paralyzing claw) leaves it no attack to make.
        if (!attacker.CanAttackWithWeapon(null, out string afterAoOReason))
        {
            stopReason = afterAoOReason;
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{attacker.Stats.CharacterName} cannot attack after the attack of opportunity: {afterAoOReason}"));
            return false;
        }
        return true;
    }

    private static void Stage(AttackSequenceRequest req, AttackSequenceOutcome o, AttackSequenceStage stage)
    {
        o.Stages.Add(stage);
        req.StageObserver?.Invoke(stage);
    }

    /// <summary>
    /// The intent of the next step of <paramref name="req"/>: the request's, with the weapon in hand now (a thrown weapon is dropped
    /// after each throw and the next one drawn by the post-attack hook) and the step's hand (<paramref name="kind"/>): an off-hand
    /// step (an Off-Hand button, or the hand the two-weapon request picks, PHB p.160) uses the off-hand weapon; a held-charge touch
    /// is a melee touch made in place of a regular attack (SPL-156), a main-hand step. The executor's, and the player's click
    /// (<see cref="ClickLegality"/>), which so judges the step that would be made. Changes nothing.
    /// </summary>
    private AttackIntent NextStepIntent(AttackSequenceRequest req, CharacterController attacker, out AttackStepKind kind, out bool ranged)
    {
        AttackIntent intent = req.Intent != null ? req.Intent.CloneForStep() : AttackIntent.ForMode(AttackMode.Melee);
        bool aoo = req.Kind == AttackSequenceKind.AoO;
        if (aoo || req.Kind == AttackSequenceKind.HeldChargeTouch)
        {
            intent.Weapon = aoo ? req.AoOWeapon : null;
            ranged = false;
            kind = AttackStepKind.MainHand;
        }
        else
        {
            bool prepaid = req.Kind == AttackSequenceKind.Readied || req.Kind == AttackSequenceKind.Whirlwind || req.Kind == AttackSequenceKind.Manyshot;
            bool forcedOffHand = !prepaid && req.Kind != AttackSequenceKind.Charge && req.Intent != null && req.Intent.Hand == AttackStepKind.OffHand;
            ItemData mainWeapon = StepWeapon(req, attacker);
            intent.Weapon = mainWeapon;
            bool offHandStep = forcedOffHand
                || (req.InterleaveOffHand && !IsAttackModeRanged(attacker, mainWeapon, intent)
                    && TwoWeaponStepKind(attacker) == AttackStepKind.OffHand);
            if (offHandStep)
            {
                intent.Weapon = forcedOffHand && req.Intent.Weapon != null ? req.Intent.Weapon : attacker.GetOffHandAttackWeapon();
                if (!forcedOffHand)
                    intent.Mode = AttackMode.Melee;
            }
            ranged = IsAttackModeRanged(attacker, intent.Weapon, intent);
            // A readied attack is one attack with the weapon in hand (or the unarmed or primary natural attack), at full
            // BAB (ResolveReadiedAttack), not a step of the attacker's ladder.
            kind = prepaid ? AttackStepKind.MainHand
                : offHandStep ? AttackStepKind.OffHand : ranged ? AttackStepKind.MainHand : attacker.GetMeleeAttackStepKind();
            // Once the weapon's attacks are spent, a natural attack the weapon leaves free (MM p.311; combat basics step 6,
            // CMB-077): no weapon in the step's intent, the natural attack's own reach (stage 3).
            if (kind == AttackStepKind.MainHand && !ranged && !prepaid && UsesNaturalAttackBesideWeaponNext(req, attacker))
            {
                kind = AttackStepKind.NaturalBesideWeapon;
                intent.Weapon = null;
                intent.Mode = AttackMode.Melee;
            }
        }
        intent.Hand = kind;
        return intent;
    }

    /// <summary>
    /// Whether the player's attack <paramref name="req"/> may go at its target: the gate the executor asks (stage 3) of the same
    /// step at the same square, asked at the click, before a ward ends or an action is paid (batch 17 step 8). Its reach test is
    /// only of a square the character believes in; a creature's own reach is the highlight's.
    /// </summary>
    internal Legality ClickLegality(AttackSequenceRequest req)
        => ClickLegality(req, out _);

    /// <summary>The same, with where the step would go (null: at a creature the character sees).</summary>
    internal Legality ClickLegality(AttackSequenceRequest req, out AttackAim aim)
        => ClickLegality(req.Attacker, req.InitialTarget, NextStepIntent(req, req.Attacker, out _, out _), req.InitialSquare, out aim);

    /// <summary>The same for a step whose <paramref name="intent"/> is already known.</summary>
    internal static Legality ClickLegality(CharacterController attacker, CharacterController target, AttackIntent intent, AttackSquare? square = null)
        => ClickLegality(attacker, target, intent, square, out _);

    private static Legality ClickLegality(CharacterController attacker, CharacterController target, AttackIntent intent, AttackSquare? square, out AttackAim aim)
        => SquareAttackRules.Check(attacker, target, square, DirectAttackKind.Weapon, intent,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect,
            stepRange: false, out aim);

    /// <summary>
    /// The weapon a step uses: the main weapon in hand now; for a PC throw, the weapon the UI holds ready to throw
    /// (GameManager._equippedWeapon, refreshed from the inventory after each throw), else the main weapon.
    /// </summary>
    private ItemData StepWeapon(AttackSequenceRequest req, CharacterController attacker)
    {
        ItemData main = attacker.GetEquippedMainWeapon();
        bool uiThrow = (req.Kind == AttackSequenceKind.UiAttack || req.Kind == AttackSequenceKind.UiFullAttack)
            && req.Intent != null && req.Intent.Mode == AttackMode.Thrown;
        return uiThrow ? (_equippedWeapon ?? main) : main;
    }

    /// <summary>
    /// The hand of the next step of a two-weapon attack (batch 12 step 18, PHB p.160: the extra attacks with the off-hand
    /// weapon come in any order with the main hand's): the hand whose next attack has the higher BAB (the ladders' BAB,
    /// before the two-weapon penalties), the main hand on a tie, while that hand has an attack left this turn (CanCommitAttack: the main-hand ladder, the off-hand count). The
    /// main hand when neither has one (the executor then stops at CanCommitAttack).
    /// </summary>
    internal static AttackStepKind TwoWeaponStepKind(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null)
            return AttackStepKind.MainHand;
        bool offOk = attacker.CanCommitAttack(AttackStepKind.OffHand, out _);
        if (!offOk)
            return AttackStepKind.MainHand;
        bool mainOk = attacker.CanCommitAttack(AttackStepKind.MainHand, out _);
        if (!mainOk)
            return AttackStepKind.OffHand;
        int mainBab = attacker.GetMainHandAttackStepBAB(attacker.ProgressiveAttackPool.MainHandStepsUsed);
        return attacker.GetNextOffHandAttackBAB() > mainBab ? AttackStepKind.OffHand : AttackStepKind.MainHand;
    }

    /// <summary>
    /// The kind of the next step <paramref name="req"/> would make (the deciders' count of what is left): an off-hand step for
    /// an Off-Hand button, the two-weapon request's pick (<see cref="TwoWeaponStepKind"/>), a main-hand step for a ranged
    /// attack or a held-charge touch, else the creature's melee kind (an iterative or natural step).
    /// </summary>
    internal static AttackStepKind NextStepKind(AttackSequenceRequest req, CharacterController attacker, bool ranged)
    {
        if (req != null && req.Kind == AttackSequenceKind.HeldChargeTouch)
            return AttackStepKind.MainHand;
        if (req != null && req.Intent != null && req.Intent.Hand == AttackStepKind.OffHand)
            return AttackStepKind.OffHand;
        if (ranged)
            return AttackStepKind.MainHand;
        AttackStepKind kind = req != null && req.InterleaveOffHand
            ? TwoWeaponStepKind(attacker)
            : attacker != null ? attacker.GetMeleeAttackStepKind() : AttackStepKind.MainHand;
        // The weapon's attacks spent: a natural attack beside it (MM p.311; CMB-077).
        if (kind == AttackStepKind.MainHand && UsesNaturalAttackBesideWeaponNext(req, attacker))
            return AttackStepKind.NaturalBesideWeapon;
        return kind;
    }

    /// <summary>
    /// True when the next melee step of <paramref name="req"/> is a natural attack beside the manufactured weapon in hand
    /// (MM p.311-312; combat basics step 6, CMB-077; CharacterController.GetNaturalAttackIndicesBesideWeapon): the request
    /// is an attack or full attack (the PC Attack and Full Attack buttons, the AI's sequence; not an Off-Hand button, an
    /// attack of opportunity, a charge or a held-charge touch), the weapon's steps are spent (the main-hand ladder, and the
    /// off hand's in a two-weapon attack) and one natural attack the weapon leaves free can still be committed (it pays the
    /// full attack's move action as any second attack, PHB p.143). One rule for PCs and NPCs.
    /// </summary>
    internal static bool UsesNaturalAttackBesideWeaponNext(AttackSequenceRequest req, CharacterController attacker)
    {
        if (req == null || attacker == null || attacker.Stats == null)
            return false;
        if (req.Kind != AttackSequenceKind.AI && req.Kind != AttackSequenceKind.UiAttack && req.Kind != AttackSequenceKind.UiFullAttack)
            return false;
        AttackIntent intent = req.Intent;
        if (intent != null && (intent.Hand == AttackStepKind.OffHand || intent.HeldChargeTouch || intent.IsAoO || intent.IsCharge
                || intent.Mode != AttackMode.Melee))
            return false;
        if (attacker.CanCommitAttack(AttackStepKind.MainHand, out _))
            return false;
        if (req.InterleaveOffHand && attacker.CanCommitAttack(AttackStepKind.OffHand, out _))
            return false;
        return attacker.CanCommitAttack(AttackStepKind.NaturalBesideWeapon, out _);
    }

    /// <summary>
    /// The attack steps <paramref name="req"/> has left this turn: the main-hand (or natural) steps, plus the off-hand ones
    /// for a two-weapon request (PHB p.160), or the off-hand ones alone for an Off-Hand button.
    /// </summary>
    internal static int RemainingSteps(AttackSequenceRequest req, CharacterController attacker, bool ranged)
    {
        if (attacker == null)
            return 0;
        if (req != null && req.Intent != null && req.Intent.Hand == AttackStepKind.OffHand)
            return attacker.GetRemainingOffHandAttackSteps();
        AttackStepKind kind = ranged ? AttackStepKind.MainHand : attacker.GetMeleeAttackStepKind();
        int left = attacker.GetRemainingMainHandAttackSteps(kind);
        if (req != null && req.InterleaveOffHand && !ranged)
            left += attacker.GetRemainingOffHandAttackSteps();
        // The natural attacks the weapon leaves free, after its steps (MM p.311; CMB-077): only in a turn that can still be a
        // full attack, so never more than the full attack makes.
        if (!ranged && kind == AttackStepKind.MainHand && req != null && attacker.CanStillReachFullAttack()
            && (req.Kind == AttackSequenceKind.AI || req.Kind == AttackSequenceKind.UiAttack || req.Kind == AttackSequenceKind.UiFullAttack)
            && (req.Intent == null || (!req.Intent.HeldChargeTouch && !req.Intent.IsCharge && !req.Intent.IsAoO)))
            left += attacker.GetRemainingNaturalAttacksBesideWeapon();
        // A turn that cannot become a full attack has one attack, whichever hand makes it (PHB p.143).
        if (!ranged && !attacker.CanStillReachFullAttack())
            left = Mathf.Min(left, 1);
        return left;
    }

    /// <summary>Reach or range for the step's mode: a throw's thrown range, else the weapon's reach or range (melee reach, a projectile's increments).</summary>
    internal static bool IsTargetInStepRange(CharacterController attacker, CharacterController target, AttackIntent intent)
    {
        if (attacker == null || target == null || target.Stats == null || target.Stats.IsDead)
            return false;
        // A natural attack beside a weapon reaches as far as the creature's natural reach (PHB p.137; CMB-077), whatever the weapon's.
        if (intent != null && intent.Hand == AttackStepKind.NaturalBesideWeapon)
            return attacker.IsTargetInUnarmedReach(target);
        if (IsUsingThrownAttackMode(attacker, intent != null ? intent.Weapon : null, intent))
            return attacker.IsTargetInThrownWeaponRange(target, intent.Weapon);
        return attacker.IsTargetInCurrentWeaponRange(target);
    }

    /// <summary>
    /// The natural attack the next natural step makes (CMB-106, CMB-127): the one at the step's place in the sequence when it
    /// is unused this turn, else the first unused one (a natural-attack button or a grapple attack used some out of order),
    /// else Haste's extra natural attack while it is unused. False when none is left.
    /// </summary>
    private static bool ResolveNextNaturalAttack(CharacterController attacker, out int naturalIndex, out bool hasteStep)
    {
        naturalIndex = -1;
        hasteStep = false;
        if (attacker == null || attacker.Stats == null)
            return false;

        AttackPool pool = attacker.ProgressiveAttackPool;
        int count = attacker.Stats.GetTotalNaturalAttackCount();
        int preferred = pool.MainHandStepsUsed;
        if (preferred >= 0 && preferred < count && !pool.IsNaturalAttackUsed(preferred))
        {
            naturalIndex = preferred;
            return true;
        }
        for (int i = 0; i < count; i++)
        {
            if (!pool.IsNaturalAttackUsed(i))
            {
                naturalIndex = i;
                return true;
            }
        }
        if (attacker.CanUseHasteExtraNaturalAttack())
        {
            hasteStep = true;
            return true;
        }
        return false;
    }

    /// <summary>A natural step lost to a ward (D6) uses up the natural attack it would have made, so a later step does not repeat it.</summary>
    internal static void LoseNextNaturalAttack(CharacterController attacker)
    {
        AttackPool pool = attacker.ProgressiveAttackPool;
        int count = attacker.Stats != null ? attacker.Stats.GetTotalNaturalAttackCount() : 0;
        for (int i = 0; i < count; i++)
        {
            if (!pool.IsNaturalAttackUsed(i))
            {
                pool.MarkNaturalAttackUsed(i);
                return;
            }
        }
        if (attacker.CanUseHasteExtraNaturalAttack())
            attacker.MarkHasteExtraNaturalAttackUsed();
    }

    /// <summary>
    /// The ranged weapon checks of stage 4, one rule for every caller (the executor, the Attack button's
    /// StartAttackSequence, the Full Attack button and <see cref="TryDeclareRapidShotForAttack"/>): the weapon is usable now
    /// at range (CharacterController.CanAttackWithWeapon with rangedAttack: a loaded crossbow, the grapple's light-weapon
    /// limit, and a prone attacker's crossbow or shuriken only, PHB p.151, R1, CMB-196) and a projectile
    /// weapon has a piece of ammunition (PHB p.113, CombatFlowService.CheckAmmoAvailable). A refusal is logged once here,
    /// so a shot that cannot be made spends nothing (batch 12 step 14's rule).
    /// </summary>
    internal bool CanShootWithWeapon(CharacterController attacker, ItemData weapon, out string reason)
    {
        reason = string.Empty;
        if (attacker == null || attacker.Stats == null)
        {
            reason = "no attacker";
            return false;
        }
        if (!attacker.CanAttackWithWeapon(weapon, out reason, rangedAttack: true))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{attacker.Stats.CharacterName} cannot attack: {reason}"));
            return false;
        }
        if (weapon != null && weapon.IsProjectileWeapon && _combatFlowService != null
            && !_combatFlowService.CheckAmmoAvailable(attacker, weapon))
        {
            reason = "no ammunition";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Rapid Shot declared before the first ranged attack of the turn (PHB p.99; decision D9) when the attacker wants it
    /// (<paramref name="wanted"/>: the attack intent's choice, the AI's by its profile since batch 12 step 18, AI-055; null
    /// reads the attacker's toggle, CharacterController.RapidShotEnabled): it commits the turn to the full attack and adds the extra attack, and every attack of the round takes -2. When it
    /// cannot be declared any more (an attack was made, the move action is spent, the creature is slowed) the attack is made
    /// without it, and the log says why. One rule for the Attack button (GameManager.StartAttackSequence, which pays the
    /// first step before the target click), the Full Attack button and the NPC sequence (RunAttackSequence stage 4). The
    /// Fighting Defensively (Std) and natural-attack buttons are the attack action and never declare it (their click's
    /// request clears intent.RapidShot; GameManager.BeginAttackSequenceAtClick; batch 13 step 17).
    /// </summary>
    internal bool TryDeclareRapidShotForAttack(CharacterController attacker, ItemData weapon, bool ranged, bool? wanted = null)
    {
        bool want = wanted ?? (attacker != null && attacker.RapidShotEnabled);
        if (attacker == null || attacker.Stats == null || !want || attacker.IsRapidShotDeclared)
            return attacker != null && attacker.IsRapidShotDeclared;
        if (!attacker.Stats.HasFeat("Rapid Shot") || !ranged)
            return false;
        // After the turn's first attack the choice is gone (PHB p.143): nothing to declare, nothing to log.
        if (attacker.ProgressiveAttackPool.AttacksCommitted > 0 || attacker.ProgressiveAttackPool.Mode == ProgressiveAttackMode.StandardAttackCommitted)
            return false;
        // A shot that cannot be made declares nothing and spends nothing (stage 4's order, for every caller).
        if (!CanShootWithWeapon(attacker, weapon, out _))
            return false;

        if (attacker.TryDeclareRapidShot(weapon, ranged, out string reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏹",
                $"{attacker.Stats.CharacterName} uses Rapid Shot: a full attack with one extra shot, -2 on every attack this round (PHB p.99)."));
            return true;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏹", $"{attacker.Stats.CharacterName} attacks without Rapid Shot: {reason}."));
        return false;
    }
}
