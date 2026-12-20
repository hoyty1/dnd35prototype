using System.Collections;
using System.Collections.Generic;
using DND35.Magic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the Ready action (combat basics step 16, CMB-029, CMB-273, SPL-047; PHB p.160; the rule is
/// <see cref="ReadyRules"/>). <see cref="ActionCore_Ready"/> stores the readied action (the catalog's ready entry,
/// ReadyActionExecutor). The trigger points fire the readied actions waiting for them, in initiative order, each at most
/// once (it is cleared as it fires):
/// - movement (T1, T4): <see cref="FireReadiedOnMovement"/> from the movement attack-of-opportunity point
///   (ResolveMovementAoOsBeforeStep: every walker, climbs and dives in place, the charge, crawl, overrun, the grapple
///   moves) and at the end of each move (<see cref="ResolveReadiedAtMoveEnd"/>; the 5-foot step before and after it);
/// - casting (T2): <see cref="FireReadiedOnCast"/> at the action runner's pre-execute point
///   (<see cref="FireReadiedBeforeAction"/>), before the AI's item cast runs, and for a cast run with the UI decider at the
///   end of its Legality stage; never inside RunCastSync;
/// - attacking (T3): <see cref="FireReadiedOnAttack"/> at the start of every attack sequence that is the attacker's own
///   action (RunAttackSequence) and of every maneuver that is an attack (ExecuteManeuver).
/// A readied action resolves at once (<see cref="FireReadiedAction"/>): the readier moves to just before the creature
/// whose turn is running (TurnService.MoveInInitiative, after: false), then makes its attack (AttackSequenceRequest.ForReadied)
/// or casts its spell (RunCastSync with SpellCastRequest.ReadiedFiring); a readied counterspell is
/// DispelMagicService.TryResolveCounterspell (its Spellcraft identification first). A readied action fires no other
/// readied action (step 16; a chain waits for step 17's firing point that can wait).
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// <paramref name="actor"/> readies <paramref name="readied"/> (PHB p.160): a standard action, no attack of opportunity
    /// (a counterspell's readying is CharacterController.ReadyCounterspell, which pays it and holds the counterspell's
    /// data). Records the round, whether a 5-foot step may go with it and its own spell clone, logs it and marks the
    /// initiative strip. False, nothing spent, when the action cannot be paid.
    /// </summary>
    internal bool ActionCore_Ready(CharacterController actor, ReadiedAction readied)
    {
        if (actor == null || actor.Stats == null || readied == null)
            return false;
        readied.ReadiedRound = CurrentRound;
        readied.FiveFootStepAllowed = !actor.HasMovedThisTurn && !actor.HasTakenFiveFootStep;
        if (readied.Kind == ReadiedActionKind.CastSpell)
            readied.Spell = SpellCastRequest.CloneForCast(readied.Spell);
        if (readied.Kind == ReadiedActionKind.Counterspell)
        {
            if (!actor.ReadyCounterspell(readied.Watched, CurrentRound))
                return false;
        }
        else if (!actor.CommitStandardAction())
        {
            return false;
        }
        actor.ReadiedAction = readied;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{actor.Stats.CharacterName} readies an action: {readied.Describe()}."));
        UpdateInitiativeUI();
        return true;
    }

    /// <summary>
    /// Readied actions fired so far (FireReadiedAction): an attack sequence compares it across its maneuver step to know
    /// whether a readied action fired inside the maneuver (RunAttackSequence's T3 point).
    /// </summary>
    private int _readiedFireCount;

    /// <summary>True when any creature in the initiative order holds a readied action (the trigger points' fast exit).</summary>
    internal bool AnyReadiedAction()
    {
        if (_turnService == null || !_turnService.IsCombatActive)
            return false;
        IReadOnlyList<TurnService.InitiativeEntry> order = _turnService.InitiativeOrder;
        for (int i = 0; i < order.Count; i++)
            if (order[i] != null && order[i].Character != null && order[i].Character.ReadiedAction != null)
                return true;
        return false;
    }

    /// <summary>The creatures holding a readied action, in initiative order (the order readied actions on one trigger fire in; delegated RAW reading 2026-12-20).</summary>
    private List<CharacterController> ReadiersInOrder()
    {
        var list = new List<CharacterController>();
        if (_turnService == null || !_turnService.IsCombatActive)
            return list;
        IReadOnlyList<TurnService.InitiativeEntry> order = _turnService.InitiativeOrder;
        for (int i = 0; i < order.Count; i++)
        {
            CharacterController c = order[i] != null ? order[i].Character : null;
            if (c != null && c.ReadiedAction != null && !list.Contains(c))
                list.Add(c);
        }
        return list;
    }

    /// <summary>
    /// True when a readied action watches <paramref name="mover"/>'s movement: a T4 that names it, or a T1 of an enemy of
    /// it. The AI's path walker then stops at every square (ExecutePathWithMovementAoOs), so a trigger fires where it holds.
    /// </summary>
    internal bool HasReadiedMovementWatcher(CharacterController mover)
    {
        if (mover == null || !AnyReadiedAction())
            return false;
        foreach (CharacterController readier in ReadiersInOrder())
        {
            ReadiedAction ra = readier.ReadiedAction;
            if (ra.Trigger == ReadyTrigger.CreatureMoves && ReferenceEquals(ra.Watched, mover))
                return true;
            if (ra.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare && TeamUtility.IsEnemy(readier, mover))
                return true;
        }
        return false;
    }

    /// <summary>
    /// T1 and T4 (ReadyRules.MatchesMovement) for <paramref name="mover"/>, which now stands where it started a move
    /// (<paramref name="entered"/> false) or in a square it entered: each matching readied action that can be taken now fires.
    /// </summary>
    internal ReadyFireResult FireReadiedOnMovement(CharacterController mover, bool entered)
    {
        var r = new ReadyFireResult();
        if (mover == null || mover.Stats == null || !AnyReadiedAction())
            return r;
        foreach (CharacterController readier in ReadiersInOrder())
        {
            if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.TriggerActorStopped(mover))
                break;
            ReadiedAction ra = readier.ReadiedAction;
            if (ra == null || ra.Kind == ReadiedActionKind.Counterspell || !ReadyRules.CanFire(readier, _turnService)
                || !ReadyRules.MatchesMovement(readier, ra, mover, entered))
                continue;
            string trigger = ra.Trigger == ReadyTrigger.CreatureMoves
                ? $"{mover.Stats.CharacterName} moves"
                : $"{mover.Stats.CharacterName} enters a square {readier.Stats.CharacterName} threatens";
            FireReadiedAction(readier, mover, trigger, r);
        }
        return r;
    }

    /// <summary>
    /// The end of a move (T1 and T4 in the last square entered; combat basics step 16): fires the readied actions that
    /// watch it and stops <paramref name="outcome"/> when one drops the mover, leaves it unable to act (paralyzed, dazed:
    /// ReadyRules.TriggerActorStopped; <see cref="MovementAoOStepOutcome.Incapacitated"/>), stops it as an attack of
    /// opportunity would (knocked prone: ThreatSystem.ShouldStopMovementAfterAoO, the same test as the step point) or ends
    /// the fight, so a charge makes no attack after it. The walkers call it once the move is done (the step-by-step
    /// point, ResolveMovementAoOsBeforeStep, sees every square but the last).
    /// </summary>
    private IEnumerator ResolveReadiedAtMoveEnd(CharacterController mover, MovementAoOStepOutcome outcome, float secondsAfter)
    {
        if (mover == null || !AnyReadiedAction())
            yield break;
        ThreatSystem.MoverAoOSnapshot before = ThreatSystem.CaptureMoverState(mover);
        ReadyFireResult fired = FireReadiedOnMovement(mover, entered: true);
        if (fired.Fired == 0)
            yield break;
        if (outcome != null)
            ApplyReadiedMovementStop(mover, before, outcome);
        yield return CombatPacing.Wait(secondsAfter);
    }

    /// <summary>
    /// Whether the readied actions that just fired at <paramref name="mover"/>'s movement stop it, written to
    /// <paramref name="outcome"/>: the fight ended, the mover is out of the fight or can take no action
    /// (ReadyRules.TriggerActorStopped: Incapacitated), or it was stopped as an attack of opportunity stops a move
    /// (ThreatSystem.ShouldStopMovementAfterAoO: knocked prone, held in place). True when it stops.
    /// </summary>
    private bool ApplyReadiedMovementStop(CharacterController mover, ThreatSystem.MoverAoOSnapshot before, MovementAoOStepOutcome outcome)
    {
        if (outcome == null)
            return false;
        bool incapacitated = ThreatSystem.IsMoverIncapacitated(mover) || ReadyRules.TriggerActorStopped(mover);
        if (CurrentPhase == TurnPhase.CombatOver || incapacitated)
        {
            outcome.StopMovement = true;
            outcome.Incapacitated = incapacitated;
            outcome.NoAttackMade = true;
            outcome.Reason = "struck by a readied action";
            return true;
        }
        if (ThreatSystem.ShouldStopMovementAfterAoO(mover, before, out string stop))
        {
            outcome.StopMovement = true;
            outcome.NoAttackMade = true;
            outcome.Reason = stop + " after a readied action";
            return true;
        }
        return false;
    }

    /// <summary>
    /// T2 for <paramref name="caster"/>'s casting <paramref name="req"/> (once per request, ReadiedTriggersChecked): the
    /// readied actions that wait for it fire in initiative order (delegated RAW reading 2026-12-20), a readied counterspell
    /// at its counterspeller's place among them: a readied attack or spell fires (its damage to the caster recorded on the
    /// request for the casting's Concentration check, the Distraction stage); a readied counterspell resolves
    /// (DispelMagicService.TryResolveCounterspell for that counterspeller, its Spellcraft identification first; never
    /// against a spell-like ability, PHB p.180), its result recorded for the Counterspell stage and its counterspeller
    /// moved in the order. One counterspell resolves per casting (the first in the order that can act). Once the caster
    /// can no longer cast (ReadyRules.CasterStoppedByReadied) or the fight ends, nothing more fires. A counterspell
    /// readied by another path (AIService.TryAIReadyCounterspell, no ReadiedAction) resolves after the loop, as before.
    /// A readied spell's own casting fires nothing.
    /// </summary>
    internal ReadyFireResult FireReadiedOnCast(CharacterController caster, SpellCastRequest req)
    {
        var r = new ReadyFireResult();
        if (caster == null || caster.Stats == null || req == null || req.ReadiedTriggersChecked)
            return r;
        req.ReadiedTriggersChecked = true;
        if (req.ReadiedFiring || req.Spell == null || (req.Source != null && req.Source.Kind == CastSourceKind.HeldChargeDelivery))
            return r;
        bool spellLike = req.Source != null && req.Source.IsSpellLike;
        string spellName = req.Spell.Name;

        if (AnyReadiedAction())
        {
            foreach (CharacterController readier in ReadiersInOrder())
            {
                if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.CasterStoppedByReadied(caster))
                    break;
                ReadiedAction ra = readier.ReadiedAction;
                if (ra == null || !ReadyRules.CanFire(readier, _turnService) || !ReadyRules.MatchesCast(readier, ra, caster, spellLike))
                    continue;
                if (ra.Kind == ReadiedActionKind.Counterspell)
                {
                    // The readied counterspell (SPL-047; PHB p.170), at its place in the order; read by the cast core's
                    // Counterspell stage. A spell-like ability never matches (PHB p.180, MM p.315).
                    if (!req.ReadiedCounterspellChecked)
                        ResolveReadiedCounterspell(caster, req, r, readier);
                    continue;
                }
                int before = r.DamageToTrigger;
                if (FireReadiedAction(readier, caster, $"{caster.Stats.CharacterName} casts {spellName}", r) && r.DamageToTrigger > before)
                {
                    req.ReadiedDamageTaken ??= new List<int>();
                    req.ReadiedDamageTaken.Add(r.DamageToTrigger - before);
                }
            }
        }

        // A counterspell readied without a ReadiedAction (AIService.TryAIReadyCounterspell) resolves now, just before the
        // casting, as before step 16; its counterspeller's ability to act is DispelMagicService.TryResolveCounterspell's gate.
        if (!spellLike && !req.ReadiedCounterspellChecked && CurrentPhase != TurnPhase.CombatOver && !ReadyRules.CasterStoppedByReadied(caster))
            ResolveReadiedCounterspell(caster, req, r, null);
        return r;
    }

    /// <summary>
    /// Resolves the readied counterspell against <paramref name="caster"/>'s casting <paramref name="req"/> (only
    /// <paramref name="counterspeller"/>'s, or the first that triggers when null) and records it on the request for the
    /// Counterspell stage; a counterspell that triggered clears its ReadiedAction, moves its counterspeller in the order
    /// and counts as fired.
    /// </summary>
    private void ResolveReadiedCounterspell(CharacterController caster, SpellCastRequest req, ReadyFireResult r, CharacterController counterspeller)
    {
        CounterspellResult counter = TryResolveCounterspell(caster, req.Spell, false, counterspeller);
        if (counterspeller != null && counter == null)
            return; // that counterspeller's did not trigger (out of range): a later one may
        req.ReadiedCounterspellChecked = true;
        req.ReadiedCounterspellResult = counter;
        if (counter != null && counter.Counterspeller != null)
        {
            CharacterController who = counter.Counterspeller;
            if (who.ReadiedAction != null && who.ReadiedAction.Kind == ReadiedActionKind.Counterspell)
                who.ReadiedAction = null;
            MoveReadierInInitiative(who);
            r.Fired++;
        }
    }

    /// <summary>T3 for <paramref name="attacker"/>: each readied action that waits for its attack and can be taken now fires.</summary>
    internal ReadyFireResult FireReadiedOnAttack(CharacterController attacker)
    {
        var r = new ReadyFireResult();
        if (attacker == null || attacker.Stats == null || !AnyReadiedAction())
            return r;
        foreach (CharacterController readier in ReadiersInOrder())
        {
            if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.AttackerStoppedByReadied(attacker))
                break;
            ReadiedAction ra = readier.ReadiedAction;
            if (ra == null || ra.Kind == ReadiedActionKind.Counterspell || !ReadyRules.CanFire(readier, _turnService)
                || !ReadyRules.MatchesAttack(readier, ra, attacker))
                continue;
            FireReadiedAction(readier, attacker, $"{attacker.Stats.CharacterName} attacks", r);
        }
        return r;
    }

    /// <summary>
    /// The runner's pre-execute point (combat basics step 16): a cast through the catalog's cast entry fires the readied
    /// actions waiting for it (T2) once its legality passes, and a special attack (a gaze, breath weapon, ranged special,
    /// sonic attack or engulf: <see cref="IsSpecialAttackAction"/>) those waiting for its attack (T3), before anything of
    /// the action runs. True when the action must not run (<paramref name="o"/> refused, nothing spent): a readied action
    /// left the actor unable to take it (out of the fight, unable to act: ActorDown; unable to cast or attack) or ended the
    /// fight (CombatEnded), or the cast is no longer legal (its target slain, CheckLegality).
    /// </summary>
    private bool FireReadiedBeforeAction(ActionContext ctx, ActionOutcome o)
    {
        if (ctx == null || ctx.Actor == null || ctx.Definition == null || !AnyReadiedAction())
            return false;
        CharacterController actor = ctx.Actor;
        if (IsSpecialAttackAction(ctx.Definition.Id))
        {
            if (!ctx.Definition.Executor.CanExecute(ctx).Ok)
                return false;
            if (FireReadiedOnAttack(actor).Fired == 0)
                return false;
            return StopAfterReadied(o, actor, ReadyRules.AttackerStoppedByReadied(actor), null);
        }
        if (ctx.Definition.Id != ActionIds.CastSpell)
            return false;
        var req = ctx.CoreRequest as SpellCastRequest;
        if (req == null || req.ReadiedTriggersChecked || req.ReadiedFiring)
            return false;
        if (req.Source != null && req.Source.Kind == CastSourceKind.HeldChargeDelivery)
            return false;
        CastOutcome legal = CheckLegality(req);
        if (legal == null || legal.Kind != CastOutcomeKind.Resolved)
            return false;
        ReadyFireResult fired = FireReadiedOnCast(actor, req);
        if (fired.Fired == 0)
            return false;
        string refusal = null;
        if (!ReadyRules.CasterStoppedByReadied(actor) && CurrentPhase != TurnPhase.CombatOver)
        {
            CastOutcome after = CheckLegality(req);
            if (after == null || after.Kind != CastOutcomeKind.Resolved)
                refusal = after != null && !string.IsNullOrEmpty(after.Reason) ? after.Reason : "the cast is no longer legal";
        }
        return StopAfterReadied(o, actor, ReadyRules.CasterStoppedByReadied(actor), refusal);
    }

    /// <summary>
    /// The pre-execute point's refusal once readied actions fired: <paramref name="stopped"/> (the actor can no longer
    /// take the action), a fight that ended, or <paramref name="refusal"/> refuse <paramref name="o"/>, nothing spent;
    /// ActorDown when the actor can take no action at all (ReadyRules.TriggerActorStopped: the PC's turn ends). False
    /// when the action goes on.
    /// </summary>
    private bool StopAfterReadied(ActionOutcome o, CharacterController actor, bool stopped, string refusal)
    {
        bool over = CurrentPhase == TurnPhase.CombatOver;
        if (!stopped && !over && refusal == null)
            return false;
        o.ActorDown = ReadyRules.TriggerActorStopped(actor);
        o.CombatEnded = over;
        o.Refuse(Legality.Refused(LegalityBar.Condition, refusal ?? "stopped by a readied action"));
        o.RefusalLogged = stopped || over;
        return true;
    }

    /// <summary>
    /// The catalog's special attacks that are attacks for T3 (delegated RAW reading 2026-12-20: the MM's special attacks,
    /// MM p.309-315, a gaze attack, a breath weapon, a ranged special attack, a sonic attack, an engulf; RULES_COVERAGE 4.1).
    /// </summary>
    internal static bool IsSpecialAttackAction(string id)
        => id == ActionIds.Gaze || id == ActionIds.BreathWeapon || id == ActionIds.RangedSpecial
           || id == ActionIds.SonicAttack || id == ActionIds.Engulf;

    /// <summary>
    /// Fires <paramref name="readier"/>'s readied action at <paramref name="triggerCreature"/> if it can be taken now (a
    /// readied attack: the creature in reach or range, AttackLegality; a readied spell: its cast legal, CheckLegality),
    /// else leaves it readied and returns false. Firing clears it, moves the readier to just before the creature whose
    /// turn is running (PHB p.160), logs the trigger and resolves the action at once; the damage dealt to
    /// <paramref name="triggerCreature"/> is added to <paramref name="r"/>.
    /// </summary>
    private bool FireReadiedAction(CharacterController readier, CharacterController triggerCreature, string triggerText, ReadyFireResult r)
    {
        ReadiedAction ra = readier != null ? readier.ReadiedAction : null;
        if (ra == null || triggerCreature == null || triggerCreature.Stats == null || triggerCreature.Stats.IsDead)
            return false;

        SpellCastRequest castReq = null;
        if (ra.Kind == ReadiedActionKind.Attack)
        {
            if (!CanTakeReadiedAttack(readier, triggerCreature))
                return false;
        }
        else if (ra.Kind == ReadiedActionKind.CastSpell)
        {
            CharacterController spellTarget = ra.Spell != null && ra.Spell.TargetType == SpellTargetType.Self ? readier : triggerCreature;
            castReq = SpellCastRequest.ForAI(readier, spellTarget, ra.Spell);
            castReq.ReadiedFiring = true;
            castReq.ReadiedTriggersChecked = true;
            CastOutcome legal = CheckLegality(castReq);
            if (legal == null || legal.Kind != CastOutcomeKind.Resolved)
                return false;
        }
        else
        {
            return false;
        }

        readier.ReadiedAction = null;
        MoveReadierInInitiative(readier);
        CombatUI?.ShowCombatLog(CombatLogHelper.Special("⚡", $"{readier.Stats.CharacterName}'s readied action triggers: {triggerText}."));
        Debug.Log($"[Ready] {readier.Stats.CharacterName} fires its readied action ({ra.Describe()}) at {triggerCreature.Stats.CharacterName}.");

        _readiedFireCount++;
        // The damage the trigger's creature takes (for a casting's Concentration check, PHB p.70, p.170: any damage):
        // hit points, temporary hit points and nonlethal damage.
        int hpBefore = triggerCreature.Stats.CurrentHP + Mathf.Max(0, triggerCreature.Stats.TempHP) - triggerCreature.Stats.NonlethalDamage;
        if (castReq != null)
        {
            RunCastSync(castReq, out CastOutcome outcome);
            Debug.Log($"[Ready] {readier.Stats.CharacterName}'s readied {ra.Spell?.Name}: {outcome}");
        }
        else
        {
            var seq = new AttackSequenceOutcome();
            RunAttackSequenceSync(AttackSequenceRequest.ForReadied(readier, triggerCreature), seq);
            if (seq.AttacksMade == 0)
                Debug.Log($"[Ready] {readier.Stats.CharacterName}'s readied attack made no attack ({seq.StopReason ?? "?"}).");
        }
        int hpAfter = triggerCreature.Stats.CurrentHP + Mathf.Max(0, triggerCreature.Stats.TempHP) - triggerCreature.Stats.NonlethalDamage;
        r.Fired++;
        r.DamageToTrigger += Mathf.Max(0, hpBefore - hpAfter);
        UpdateAllStatsUI();
        return true;
    }

    /// <summary>
    /// Whether <paramref name="readier"/>'s readied attack can be made at <paramref name="target"/> now: the shared direct
    /// attack gate (Sphere, hold bar, a known ward failure, charm, line of effect) and the weapon in hand's reach or range
    /// (the readied attack's step, AttackSequenceRequest.ForReadied, checks the same at its stage 3).
    /// </summary>
    private bool CanTakeReadiedAttack(CharacterController readier, CharacterController target)
    {
        AttackIntent intent = ReadyRules.AttackIntentFor(readier);
        Legality legal = AttackLegality.Check(readier, target, DirectAttackKind.Weapon, intent,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect);
        return legal.Ok && IsTargetInStepRange(readier, target, intent);
    }

    /// <summary>
    /// The readier's new place in the order (PHB p.160): just before the creature whose turn is running (the trigger's
    /// creature, acting on its turn), at its count, keeping its d20 (TurnService.MoveInInitiative). In the next round,
    /// before the readier's own turn, this takes that round's regular turn (its count has passed). Nothing when no turn is
    /// running or the readier is the current creature.
    /// </summary>
    private void MoveReadierInInitiative(CharacterController readier)
    {
        if (_turnService == null || !_turnService.IsCombatActive || readier == null)
            return;
        CharacterController anchor = _turnService.CurrentCharacter;
        if (anchor == null || ReferenceEquals(anchor, readier) || _turnService.GetInitiative(readier) == null)
            return;
        if (_turnService.MoveInInitiative(readier, anchor, after: false))
            UpdateInitiativeUI();
    }
}
