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
/// readied action (CMB-322). Since combat basics step 17 a player-run readier is asked first (AskReadiedReactions, at the
/// trigger points that can wait; an AI cast is deferred for it), and the PC's Ready panel (OnReadyButtonPressed) and the
/// AI's choice (AiReadyChoice, D3) run the ready entry.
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
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{PartyLog.Who(actor)} readies an action: {PartyLog.Naming(readied.Watched, readied.Describe())}."));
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
        ReadyTriggerInstance now = TriggerInstance(mover, CurrentActionKey(mover));
        foreach (CharacterController readier in ReadiersInOrder())
        {
            if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.TriggerActorStopped(mover))
                break;
            ReadiedAction ra = readier.ReadiedAction;
            if (ra == null || ra.Kind == ReadiedActionKind.Counterspell || !ReadyRules.CanFire(readier, _turnService)
                || !ReadyRules.MatchesMovement(readier, ra, mover, entered))
                continue;
            if (PlayerDeclinedReadied(ra, now))
                continue;
            string trigger = ra.Trigger == ReadyTrigger.CreatureMoves
                ? $"{mover.Stats.CharacterName} moves"
                : $"{mover.Stats.CharacterName} enters a square {readier.Stats.CharacterName} threatens";
            FireReadiedAction(readier, mover, trigger, r);
        }
        ClearReadiedAnswers();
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
        // A player-run readier is asked first (combat basics step 17, PHB p.160: it may decline).
        if (ReadiedPromptDue(ReadyPoint.Movement, mover, entered: true, spellLike: false))
            yield return AskReadiedReactions(ReadyPoint.Movement, mover, entered: true, spellLike: false,
                $"{mover.Stats.CharacterName} moves");
        if (mover.Stats == null || CurrentPhase == TurnPhase.CombatOver)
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
    /// readied without a ReadiedAction (CharacterController.ReadyCounterspell called directly, as the counterspell tests
    /// do; the AI's and the PC's both ready through the ready entry since combat basics step 17) resolves after the loop,
    /// as before. A readied spell's own casting fires nothing.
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
            ReadyTriggerInstance now = TriggerInstance(caster, req);
            foreach (CharacterController readier in ReadiersInOrder())
            {
                if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.CasterStoppedByReadied(caster))
                    break;
                ReadiedAction ra = readier.ReadiedAction;
                if (ra == null || !ReadyRules.CanFire(readier, _turnService) || !ReadyRules.MatchesCast(readier, ra, caster, spellLike, HearsCast(readier, caster, req)))
                    continue;
                if (PlayerDeclinedReadied(ra, now))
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

        ClearReadiedAnswers();

        // A counterspell readied without a ReadiedAction (CharacterController.ReadyCounterspell called directly, as the
        // counterspell tests do; since combat basics step 17 the AI readies through the ready entry, AiReadyChoice.ChooseCounterspell)
        // resolves now, just before the casting, as before step 16; its counterspeller's ability to act is
        // DispelMagicService.TryResolveCounterspell's gate.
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
        CounterspellResult counter = TryResolveCounterspell(caster, req.Spell, false, counterspeller, skipReadiedActionHolders: counterspeller == null, cast: req);
        if (counterspeller != null && counter == null)
            return; // that counterspeller's did not trigger (out of range or sight): a later one may
        req.ReadiedCounterspellChecked = true;
        req.ReadiedCounterspellResult = counter;
        if (counter != null && counter.Counterspeller != null)
        {
            CharacterController who = counter.Counterspeller;
            if (CombatPresentation.Holding && !AttackDeciders.For(who).IsSynchronous)
                CombatPresentation.MarkStop(StopKind.PlayerReaction, who); // S7, as in FireReadiedAction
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
        ReadyTriggerInstance now = TriggerInstance(attacker, CurrentActionKey(attacker));
        foreach (CharacterController readier in ReadiersInOrder())
        {
            if (CurrentPhase == TurnPhase.CombatOver || ReadyRules.AttackerStoppedByReadied(attacker))
                break;
            ReadiedAction ra = readier.ReadiedAction;
            if (ra == null || ra.Kind == ReadiedActionKind.Counterspell || !ReadyRules.CanFire(readier, _turnService)
                || !ReadyRules.MatchesAttack(readier, ra, attacker))
                continue;
            if (PlayerDeclinedReadied(ra, now))
                continue;
            FireReadiedAction(readier, attacker, $"{attacker.Stats.CharacterName} attacks", r);
        }
        ClearReadiedAnswers();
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
            castReq = BuildReadiedCastRequest(readier, ra, triggerCreature);
            CastOutcome legal = CheckLegality(castReq);
            if (legal == null || legal.Kind != CastOutcomeKind.Resolved)
                return false;
        }
        else
        {
            return false;
        }

        // Grouped AI turns S7 (combat basics step 17): a player-run readier's readied action inside an open group is a window
        // stop, through the decider seam (no new IsControllable read). After its prompt the group is already closed (the
        // prompt is an interactive barrier), so this marks only a readied action taken where the trigger point could not
        // ask (AskReadiedReactions). Presentation only: nothing is traced.
        if (CombatPresentation.Holding && !AttackDeciders.For(readier).IsSynchronous)
            CombatPresentation.MarkStop(StopKind.PlayerReaction, readier);
        readier.ReadiedAction = null;
        MoveReadierInInitiative(readier);
        CombatUI?.ShowCombatLog(CombatLogHelper.Special("⚡", $"{PartyLog.Who(readier)}'s readied action triggers: {PartyLog.Naming(triggerCreature, triggerText)}."));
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

    /// <summary>The readied spell's own cast request at <paramref name="triggerCreature"/> (itself for a personal spell), marked as a readied firing.</summary>
    private static SpellCastRequest BuildReadiedCastRequest(CharacterController readier, ReadiedAction ra, CharacterController triggerCreature)
    {
        CharacterController spellTarget = ra.Spell != null && ra.Spell.TargetType == SpellTargetType.Self ? readier : triggerCreature;
        SpellCastRequest castReq = SpellCastRequest.ForAI(readier, spellTarget, ra.Spell);
        castReq.ReadiedFiring = true;
        castReq.ReadiedTriggersChecked = true;
        return castReq;
    }

    /// <summary>
    /// Whether <paramref name="readier"/>'s readied action could be taken at <paramref name="triggerCreature"/> now (the
    /// prompt asks only then; combat basics step 17): FireReadiedAction's own tests for an attack and a spell; a
    /// counterspell when its counterspeller can take it (ReadyRules.CanTakeReadiedKind) and the caster is one it can counter
    /// (CounterspellRange.CanCounter, the test DispelMagicService.TryResolveCounterspell makes).
    /// </summary>
    private bool ReadiedTakeableNow(CharacterController readier, ReadiedAction ra, CharacterController triggerCreature)
    {
        if (ra == null || triggerCreature == null || triggerCreature.Stats == null || triggerCreature.Stats.IsDead)
            return false;
        switch (ra.Kind)
        {
            case ReadiedActionKind.Attack:
                return CanTakeReadiedAttack(readier, triggerCreature);
            case ReadiedActionKind.CastSpell:
            {
                CastOutcome legal = CheckLegality(BuildReadiedCastRequest(readier, ra, triggerCreature));
                return legal != null && legal.Kind == CastOutcomeKind.Resolved;
            }
            default:
                return ReadyRules.CanTakeReadiedKind(readier, ReadiedActionKind.Counterspell) && readier.HasReadiedCounterspell
                       && CounterspellRange.CanCounter(readier, triggerCreature);
        }
    }

    // ── The player's prompt (combat basics step 17, design choice D1; PHB p.160) ────────────────────────────────────────
    //
    // A trigger that fires a player-run creature's readied action (the decider seam: !AttackDeciders.For(readier).IsSynchronous,
    // no new IsControllable read) asks "Take the readied action?" first, at a trigger point that can wait: the movement
    // step and move-end points, the runners' pre-execute point (a cast's T2, a special attack's T3) and the attack
    // sequence's T3 point (when its caller can wait). Inside a group the readier's stop is marked first
    // (CombatPresentation.MarkStop(StopKind.PlayerReaction), grouped AI turns S7); the dialog itself closes the group (an
    // interactive barrier). A decline leaves the action readied (PHB p.160: it may be taken any time before the readier's
    // next turn) and is not asked again for that one trigger instance (ReadiedAction.DeclinedDuring, ReadyTriggerInstance:
    // the same action of the same creature, and for T1 the same square and height); a new casting, a new move or attack
    // action, or a new threatened square asks again (delegated RAW reading 2026-12-20, RULES_COVERAGE 4.1). The cast
    // trigger's prompt does not name the spell (PHB p.82: identifying a spell being cast takes a Spellcraft check, which a
    // readied counterspell makes after it is taken). An AI cast runs synchronously (RunAIActionNow), so the AI's cast
    // funnel lets it be deferred (AllowReadiedCastDeferral): the cast waits for the answer before it starts
    // (RunDeferredReadiedCast) and the AI routine waits at its next pacing point (ReadiedCastDeferred). A trigger point
    // that cannot wait (the 5-foot step, an AI item cast, a maneuver that is an attack, any other synchronous run) takes
    // the readied action as readied, without asking (CMB-322).

    /// <summary>Synchronous action runs under way (RunAIActionNow): nothing inside may wait for the player.</summary>
    private int _syncActionRunDepth;

    /// <summary>The catalog action the runner last started (RunPlayerActionRoutine, RunAIAction) and its actor: a trigger instance's action.</summary>
    private ActionContext _readyTriggerAction;
    private CharacterController _readyTriggerActionOwner;

    /// <summary>The runners' note of the action they start (a declined prompt's scope, ReadyTriggerInstance).</summary>
    private void NoteReadyTriggerAction(ActionContext ctx)
    {
        if (ctx == null || ctx.Actor == null)
            return;
        _readyTriggerAction = ctx;
        _readyTriggerActionOwner = ctx.Actor;
    }

    /// <summary>The action <paramref name="c"/> is taking now (the runner's last action of it), else null (the instance is then its turn).</summary>
    private object CurrentActionKey(CharacterController c)
        => c != null && ReferenceEquals(_readyTriggerActionOwner, c) ? _readyTriggerAction : null;

    /// <summary>The trigger instance's action at a runner's pre-execute point: a casting's request (as FireReadiedOnCast keys it), else the action.</summary>
    private static object ReadyActionKey(ActionContext ctx)
    {
        if (ctx == null)
            return null;
        if (ctx.CoreRequest is SpellCastRequest req)
            return req;
        return ctx;
    }

    /// <summary>The trigger instance now: <paramref name="trigger"/>, its action <paramref name="actionKey"/>, the round, the turn owner and its square and height.</summary>
    private ReadyTriggerInstance TriggerInstance(CharacterController trigger, object actionKey)
    {
        Vector2Int at = trigger != null ? trigger.GridPosition : Vector2Int.zero;
        return new ReadyTriggerInstance(trigger, actionKey, CurrentRound, _turnService != null ? _turnService.CurrentCharacter : null,
            at.x, at.y, trigger != null ? trigger.ElevationFeet : 0);
    }

    private CharacterController _readiedPromptReadier;
    private bool _readiedPromptOpen;
    private bool _readiedPromptTake;

    /// <summary>The AI cast waiting for a player's answer before it runs (RunDeferredReadiedCast), else null.</summary>
    private ActionContext _deferredReadiedCast;
    private int _readiedCastDeferralAllowed;

    /// <summary>True while an AI cast waits for a player-run readier's answer (the AI routine and the NPC turn wait on it).</summary>
    internal bool ReadiedCastDeferred => _deferredReadiedCast != null;

    /// <summary>True while the readied-action prompt waits for the player's answer.</summary>
    internal bool IsAwaitingReadiedActionChoice => _readiedPromptOpen;

    /// <summary>
    /// Runs <paramref name="cast"/> (an AI cast through RunAICastAction) letting it wait for a player-run readier's answer:
    /// the caller then waits at its next pacing point while <see cref="ReadiedCastDeferred"/> (AIService's cast funnel, the
    /// harness's scripted cast steps).
    /// </summary>
    internal bool WithReadiedCastDeferral(System.Func<bool> cast)
    {
        _readiedCastDeferralAllowed++;
        try { return cast(); }
        finally { _readiedCastDeferralAllowed--; }
    }

    /// <summary>Waits while an AI cast waits for a player's readied-action answer (nothing when none does).</summary>
    internal IEnumerator WaitForDeferredReadiedCast()
    {
        while (_deferredReadiedCast != null && CurrentPhase != TurnPhase.CombatOver)
            yield return null;
    }

    /// <summary>
    /// The player's answer for this readied action at this trigger point: true when it declined here, or declined the same
    /// trigger instance <paramref name="now"/> earlier (not asked again); an AI-run readier never declines.
    /// </summary>
    private static bool PlayerDeclinedReadied(ReadiedAction ra, ReadyTriggerInstance now)
    {
        if (ra == null)
            return false;
        if (ra.PlayerAnswer == ReadyAnswer.Decline)
            return true;
        if (ra.PlayerAnswer == ReadyAnswer.Take)
            return false;
        return ra.DeclinedDuring(now);
    }

    /// <summary>Clears the answers given at the trigger point that just fired (the next trigger point asks again).</summary>
    private void ClearReadiedAnswers()
    {
        if (_turnService == null)
            return;
        IReadOnlyList<TurnService.InitiativeEntry> order = _turnService.InitiativeOrder;
        for (int i = 0; i < order.Count; i++)
        {
            CharacterController c = order[i] != null ? order[i].Character : null;
            if (c != null && c.ReadiedAction != null)
                c.ReadiedAction.PlayerAnswer = ReadyAnswer.None;
        }
    }

    /// <summary>Whether <paramref name="readier"/> is asked at this trigger point (player-run, its trigger matched, takeable now, not yet answered, this instance not declined).</summary>
    private bool ReadiedPromptCandidate(CharacterController readier, ReadyPoint point, CharacterController trigger, bool entered, bool spellLike, ReadyTriggerInstance now)
    {
        ReadiedAction ra = readier != null ? readier.ReadiedAction : null;
        if (ra == null || ra.PlayerAnswer != ReadyAnswer.None || ReferenceEquals(readier, trigger))
            return false;
        if (AttackDeciders.For(readier).IsSynchronous)
            return false;
        if (!ReadyRules.CanFire(readier, _turnService) || !ReadyRules.Matches(readier, ra, point, trigger, entered, spellLike,
                HearsCast(readier, trigger, now.Action as SpellCastRequest)))
            return false;
        if (ra.DeclinedDuring(now))
            return false;
        return ReadiedTakeableNow(readier, ra, trigger);
    }

    /// <summary>
    /// True when a player-run readier must be asked at this trigger point (<see cref="AskReadiedReactions"/>): never inside
    /// a synchronous run or without a UI (the readied action is then taken as readied). <paramref name="actionKey"/> is the
    /// trigger's action (a casting's request at the cast point; null: the runner's current action of <paramref name="trigger"/>).
    /// </summary>
    internal bool ReadiedPromptDue(ReadyPoint point, CharacterController trigger, bool entered, bool spellLike, object actionKey = null)
    {
        if (_syncActionRunDepth > 0 || CombatUI == null || trigger == null || trigger.Stats == null || !AnyReadiedAction())
            return false;
        ReadyTriggerInstance now = TriggerInstance(trigger, actionKey ?? CurrentActionKey(trigger));
        foreach (CharacterController readier in ReadiersInOrder())
            if (ReadiedPromptCandidate(readier, point, trigger, entered, spellLike, now))
                return true;
        return false;
    }

    /// <summary>
    /// The runners' pre-execute point (<see cref="FireReadiedBeforeAction"/>'s own gates): a special attack's T3 or a cast
    /// entry's T2 that must ask a player-run readier first.
    /// </summary>
    private bool ReadiedPromptPointFor(ActionContext ctx, out ReadyPoint point, out bool spellLike)
    {
        point = ReadyPoint.Cast;
        spellLike = false;
        if (ctx == null || ctx.Actor == null || ctx.Definition == null || _syncActionRunDepth > 0 || CombatUI == null || !AnyReadiedAction())
            return false;
        if (IsSpecialAttackAction(ctx.Definition.Id))
        {
            point = ReadyPoint.Attack;
            return ctx.Definition.Executor.CanExecute(ctx).Ok && ReadiedPromptDue(ReadyPoint.Attack, ctx.Actor, false, false);
        }
        if (ctx.Definition.Id != ActionIds.CastSpell)
            return false;
        var req = ctx.CoreRequest as SpellCastRequest;
        if (req == null || req.ReadiedTriggersChecked || req.ReadiedFiring || req.Spell == null)
            return false;
        if (req.Source != null && req.Source.Kind == CastSourceKind.HeldChargeDelivery)
            return false;
        spellLike = req.Source != null && req.Source.IsSpellLike;
        if (!ReadiedPromptDue(ReadyPoint.Cast, ctx.Actor, false, spellLike, req))
            return false;
        CastOutcome legal = CheckLegality(req);
        return legal != null && legal.Kind == CastOutcomeKind.Resolved;
    }

    /// <summary>
    /// The trigger's words in the prompt and its log line ("Kobold begins casting a spell", "Orc attacks"). The spell is not
    /// named: identifying a spell being cast takes a Spellcraft check (PHB p.82, p.170), which a readied counterspell makes
    /// once it is taken (DispelMagicService.TryResolveCounterspell).
    /// </summary>
    private static string ReadiedTriggerText(ActionContext ctx)
    {
        string who = ctx != null && ctx.Actor != null && ctx.Actor.Stats != null ? ctx.Actor.Stats.CharacterName : "?";
        var req = ctx != null ? ctx.CoreRequest as SpellCastRequest : null;
        if (req != null && req.Spell != null)
            return $"{who} begins casting a spell";
        return $"{who} attacks";
    }

    /// <summary>
    /// Asks each player-run readier whose readied action this trigger fires, in initiative order, whether to take it
    /// ("Take the readied action?"), and records the answer on its ReadiedAction for the trigger point's firing
    /// (FireReadiedOnMovement, FireReadiedOnCast, FireReadiedOnAttack read it, then clear it); a decline is stamped with
    /// this trigger instance (<paramref name="actionKey"/>: a casting's request at the cast point; null, the runner's
    /// current action of <paramref name="trigger"/>). Yields only while a prompt is open.
    /// </summary>
    internal IEnumerator AskReadiedReactions(ReadyPoint point, CharacterController trigger, bool entered, bool spellLike, string triggerText,
        object actionKey = null)
    {
        if (trigger == null)
            yield break;
        object key = actionKey ?? CurrentActionKey(trigger);
        foreach (CharacterController readier in ReadiersInOrder())
        {
            if (CurrentPhase == TurnPhase.CombatOver || trigger == null || trigger.Stats == null || CombatUI == null)
                yield break;
            ReadyTriggerInstance now = TriggerInstance(trigger, key);
            if (!ReadiedPromptCandidate(readier, point, trigger, entered, spellLike, now))
                continue;
            ReadiedAction ra = readier.ReadiedAction;
            // Grouped AI turns S7: the player-run readier's stop inside an open group (presentation only, nothing traced).
            if (CombatPresentation.Holding && !AttackDeciders.For(readier).IsSynchronous)
                CombatPresentation.MarkStop(StopKind.PlayerReaction, readier);

            string name = readier.Stats.CharacterName;
            _readiedPromptReadier = readier;
            _readiedPromptOpen = true;
            _readiedPromptTake = true;
            CombatUI.ShowCombatLog(CombatLogHelper.Info("⏳", $"{PartyLog.Naming(trigger, triggerText)}: {PartyLog.Who(readier, name)}'s readied action can trigger ({PartyLog.Naming(ra.Watched, ra.Describe())})."));
            CombatUI.ShowConfirmationDialog(
                title: "Readied Action",
                message: $"{PartyView.Told(triggerText, trigger)}.\n{name} readied: {PartyView.Told(ra.Describe(), ra.Watched)}.\nTake the readied action?",
                confirmLabel: "Take",
                cancelLabel: "Decline",
                onConfirm: () => AnswerReadiedPrompt(true),
                onCancel: () => AnswerReadiedPrompt(false));
            while (_readiedPromptOpen && CurrentPhase != TurnPhase.CombatOver)
                yield return null;
            bool take = _readiedPromptTake;
            if (_readiedPromptOpen)
                ClearReadiedPrompt();
            if (CurrentPhase == TurnPhase.CombatOver)
                yield break;
            if (!ReferenceEquals(readier.ReadiedAction, ra))
                continue;
            ra.PlayerAnswer = take ? ReadyAnswer.Take : ReadyAnswer.Decline;
            if (!take)
            {
                ra.Declined = TriggerInstance(trigger, key);
                CombatUI.ShowCombatLog(CombatLogHelper.Info("⏳", $"{PartyLog.Who(readier, name)} lets the trigger pass; the action stays readied."));
            }
        }
    }

    /// <summary>The prompt's buttons: true takes the readied action, false declines it.</summary>
    private void AnswerReadiedPrompt(bool take)
    {
        if (!_readiedPromptOpen)
            return;
        _readiedPromptTake = take;
        _readiedPromptOpen = false;
        _readiedPromptReadier = null;
    }

    /// <summary>Drops an unanswered readied-action prompt and a deferred cast (a combat reset or a halted fight).</summary>
    private void ClearReadiedPrompt()
    {
        bool wasOpen = _readiedPromptOpen;
        _readiedPromptOpen = false;
        _readiedPromptReadier = null;
        _deferredReadiedCast = null;
        if (wasOpen)
            CombatUI?.HideConfirmationDialog();
    }

    /// <summary>
    /// RunAICastAction's deferral: when the caller can wait (<see cref="WithReadiedCastDeferral"/>), no synchronous run is
    /// under way and a player-run readier must be asked about this cast, the cast runs after the answer
    /// (<see cref="RunDeferredReadiedCast"/>) and true is returned (it counts as cast for the AI's choice; a cast the
    /// readied action then stops spends nothing, as at the runner's point).
    /// </summary>
    private bool TryDeferCastForReadiedPrompt(ActionContext ctx)
    {
        if (_readiedCastDeferralAllowed <= 0 || _syncActionRunDepth > 0 || _deferredReadiedCast != null)
            return false;
        if (ctx == null || ctx.Definition == null || !CheckRunnable(ctx).Ok)
            return false;
        if (IsPreChecked(ctx.Definition) && !ctx.Definition.Executor.CanExecute(ctx).Ok)
            return false;
        if (!ReadiedPromptPointFor(ctx, out ReadyPoint point, out bool spellLike))
            return false;
        _deferredReadiedCast = ctx;
        StartCoroutine(RunDeferredReadiedCast(ctx, point, spellLike));
        return true;
    }

    /// <summary>The deferred AI cast: the prompt, then the cast's own synchronous run with the answers recorded.</summary>
    private IEnumerator RunDeferredReadiedCast(ActionContext ctx, ReadyPoint point, bool spellLike)
    {
        yield return AskReadiedReactions(point, ctx.Actor, entered: false, spellLike: spellLike, ReadiedTriggerText(ctx), ReadyActionKey(ctx));
        if (ReferenceEquals(_deferredReadiedCast, ctx) && CurrentPhase != TurnPhase.CombatOver && ctx.Actor != null && ctx.Actor.Stats != null)
        {
            ActionOutcome o = RunAIActionNow(ctx);
            if (!o.Performed)
                Debug.Log($"[Ready] {DescribeAction(ctx)} after the readied-action prompt: not cast ({o})");
        }
        ClearReadiedAnswers();
        if (ReferenceEquals(_deferredReadiedCast, ctx))
            _deferredReadiedCast = null;
    }

    /// <summary>
    /// Whether <paramref name="readier"/>'s readied attack can be made at <paramref name="target"/> now: the shared direct
    /// attack gate (Sphere, hold bar, a known ward failure, charm, line of effect) and the weapon in hand's reach or range
    /// (the readied attack's step, AttackSequenceRequest.ForReadied, checks the same at its stage 3). At a creature it does not see
    /// it is made at the square where it believes it to be (batch 17 step 8).
    /// </summary>
    private bool CanTakeReadiedAttack(CharacterController readier, CharacterController target)
    {
        AttackIntent intent = ReadyRules.AttackIntentFor(readier);
        return SquareAttackRules.Check(readier, target, DirectAttackKind.Weapon, intent,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect,
            stepRange: true, out _).Ok;
    }

    /// <summary>Whether <paramref name="readier"/> hears the words of <paramref name="caster"/>'s casting <paramref name="req"/> (DR31); false for no casting.</summary>
    private static bool HearsCast(CharacterController readier, CharacterController caster, SpellCastRequest req)
        => req != null && CastComponentRules.IsHeardBy(readier, caster, req.Spell, req.Metamagic, req.Source);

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
