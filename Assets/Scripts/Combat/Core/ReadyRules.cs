using System.Collections.Generic;

/// <summary>
/// The conditions a readied action waits for (combat basics step 16, design choice D1 and owner question Q3's default
/// triggers T1-T4; PHB p.160). The readier names the condition when it readies; the readied action fires the first time
/// the condition holds and the action can be taken.
/// </summary>
public enum ReadyTrigger
{
    /// <summary>T1: an enemy enters a square the readier threatens (the 3D threat test, ThreatSystem.ThreatensFootprint).</summary>
    EnemyEntersThreatenedSquare,
    /// <summary>T2: <see cref="ReadiedAction.Watched"/> (null: any enemy) casts a spell or uses a spell-like ability.</summary>
    CreatureCasts,
    /// <summary>T3: <see cref="ReadiedAction.Watched"/> (null: any enemy) attacks: an attack, a full attack, a charge's attack, a maneuver.</summary>
    CreatureAttacks,
    /// <summary>T4: <see cref="ReadiedAction.Watched"/> moves: any move, a 5-foot step, a climb or dive in place.</summary>
    CreatureMoves
}

/// <summary>
/// What a readied action does when it fires (combat basics step 16). Narrowed for the step to the actions that resolve
/// at once, as an attack of opportunity does: one attack, a spell with a standard-action casting time aimed at the
/// trigger's creature or at the readier, and a counterspell (PHB p.170). A readied move, stand-up, draw, free action
/// and the readier's own 5-foot step need a firing point that can wait for the readier's own move (CMB-322).
/// </summary>
public enum ReadiedActionKind
{
    /// <summary>One melee or ranged attack at full base attack bonus at the trigger's creature (PHB p.160).</summary>
    Attack,
    /// <summary>A standard-action spell at the trigger's creature (or the readier, for a personal spell).</summary>
    CastSpell,
    /// <summary>A readied counterspell (PHB p.170; SPL-047): CharacterController.ReadyCounterspell's data, resolved by DispelMagicService.TryResolveCounterspell.</summary>
    Counterspell
}

/// <summary>
/// One readied action stored on its creature (<see cref="CharacterController.ReadiedAction"/>; combat basics step 16,
/// CMB-029): the trigger, the action and whether a 5-foot step may go with it. Per-creature state: cleared when it fires,
/// when it lapses at the readier's next turn (CharacterController.StartNewTurn), at the end of a fight and on slot reuse
/// (CharacterController.ResetForNewCreature; GameManager.ResetCharacterSlotForSpawn through ForgetCreature, CRE-046).
/// </summary>
public sealed class ReadiedAction
{
    public ReadyTrigger Trigger;

    /// <summary>The chosen creature of T2-T4; null for T1, and for a readied attack or spell at T2 or T3 "any enemy". A
    /// counterspell names its opponent (PHB p.170; ReadyRules.TemplateRefusal).</summary>
    public CharacterController Watched;

    public ReadiedActionKind Kind;

    /// <summary>The readied spell (<see cref="ReadiedActionKind.CastSpell"/>): the readier's own clone, never a database template.</summary>
    public SpellData Spell;

    /// <summary>
    /// The readier had not moved this round when it readied (PHB p.160: a 5-foot step may go with the readied action only
    /// if the creature has not otherwise moved any distance during the round). <see cref="ReadyRules.MayTakeFiveFootStep"/>
    /// also asks whether it moved after readying.
    /// </summary>
    public bool FiveFootStepAllowed;

    /// <summary>The round it was readied in.</summary>
    public int ReadiedRound;

    /// <summary>
    /// A player-run readier's answer to "take the readied action?" at the trigger point that just asked (combat basics
    /// step 17; GameManager.AskReadiedReactions): None when it was not asked (an AI-run readier, or a trigger point that
    /// cannot wait, where the readied action is taken as readied). The trigger point's firing reads it and clears it.
    /// </summary>
    public ReadyAnswer PlayerAnswer;

    /// <summary>
    /// The trigger instance the player declined (combat basics step 17, design choice D1's prompt): the readied action
    /// stays readied (PHB p.160: it may be taken any time before the readier's next turn), and only that one instance does
    /// not offer it again: the same action of the same creature (one move, one casting, one attack action), and for T1 the
    /// same square and height. A new action of that creature (its next casting, the second move of a double move) or, for
    /// T1, a new threatened square it enters meets the condition again and asks again (delegated RAW reading 2026-12-20,
    /// RULES_COVERAGE 4.1: PHB p.160 says the creature "can" act when the condition is met, so it may let it pass). Null
    /// when nothing was declined.
    /// </summary>
    public ReadyTriggerInstance? Declined;

    /// <summary>True when the player declined this readied action for the trigger instance <paramref name="now"/>.</summary>
    public bool DeclinedDuring(ReadyTriggerInstance now)
    {
        if (!Declined.HasValue || now.Creature == null)
            return false;
        ReadyTriggerInstance d = Declined.Value;
        if (!ReferenceEquals(d.Creature, now.Creature) || d.Round != now.Round || !ReferenceEquals(d.TurnOwner, now.TurnOwner)
            || !ReferenceEquals(d.Action, now.Action))
            return false;
        return Trigger != ReadyTrigger.EnemyEntersThreatenedSquare
               || (d.SpotX == now.SpotX && d.SpotY == now.SpotY && d.SpotFeet == now.SpotFeet);
    }

    /// <summary>"attack when an enemy enters a square it threatens" and the like, for the log.</summary>
    public string Describe()
    {
        string what = Kind == ReadiedActionKind.Attack ? "attack"
            : Kind == ReadiedActionKind.Counterspell ? "counterspell"
            : "cast " + (Spell != null ? Spell.Name : "a spell");
        string who = Watched != null && Watched.Stats != null ? Watched.Stats.CharacterName : "an enemy";
        switch (Trigger)
        {
            case ReadyTrigger.EnemyEntersThreatenedSquare: return what + " when an enemy enters a square it threatens";
            case ReadyTrigger.CreatureCasts: return what + " when " + who + " casts a spell";
            case ReadyTrigger.CreatureAttacks: return what + " when " + who + " attacks";
            default: return what + " when " + who + " moves";
        }
    }
}

/// <summary>
/// One trigger instance (combat basics step 17, the scope of a declined prompt; ReadiedAction.DeclinedDuring): the creature
/// that set the trigger off, its action now running (the casting's SpellCastRequest for T2, else the catalog action the
/// runner is running for it, GameManager.CurrentActionKey; null when no action is known, and the instance is then the
/// turn), the round, the creature whose turn is running, and the trigger creature's square and height (read for T1 only).
/// </summary>
public readonly struct ReadyTriggerInstance
{
    public readonly CharacterController Creature;
    public readonly object Action;
    public readonly int Round;
    public readonly CharacterController TurnOwner;
    public readonly int SpotX, SpotY, SpotFeet;

    public ReadyTriggerInstance(CharacterController creature, object action, int round, CharacterController turnOwner, int spotX, int spotY, int spotFeet)
    {
        Creature = creature;
        Action = action;
        Round = round;
        TurnOwner = turnOwner;
        SpotX = spotX;
        SpotY = spotY;
        SpotFeet = spotFeet;
    }
}

/// <summary>A player-run readier's answer to the readied-action prompt (combat basics step 17; PHB p.160: it may decline).</summary>
public enum ReadyAnswer
{
    /// <summary>Not asked: the readied action is taken as readied (an AI-run readier, or a trigger point that cannot wait).</summary>
    None,
    Take,
    /// <summary>Declined: the readied action stays readied until the readier's next turn.</summary>
    Decline
}

/// <summary>The kind of trigger point that fires readied actions (combat basics step 17: which ReadyRules.Matches* test applies).</summary>
public enum ReadyPoint
{
    /// <summary>A step of a move (T1, T4).</summary>
    Movement,
    /// <summary>A casting (T2).</summary>
    Cast,
    /// <summary>An attack (T3).</summary>
    Attack
}

/// <summary>What one trigger point's readied actions did (GameManager.FireReadiedOnMovement, FireReadiedOnCast, FireReadiedOnAttack).</summary>
public sealed class ReadyFireResult
{
    /// <summary>Readied actions fired (a readied counterspell included).</summary>
    public int Fired;

    /// <summary>The damage the readied attacks and spells dealt the trigger's creature (hit points and temporary hit points lost).</summary>
    public int DamageToTrigger;
}

/// <summary>
/// The Ready special initiative action (combat basics step 16, CMB-029, CMB-273, SPL-047; PHB p.160, Table 8-2; design
/// choice D1, owner question Q3's default triggers T1-T4), the same rule for every creature, PC or NPC. On its turn a
/// creature spends a standard action (no attack of opportunity) to ready an action and a trigger. The readied action
/// fires just before the triggering action, the first time the trigger holds and the action can be taken (a readied
/// attack needs the creature in reach or range; a readied spell its target in range): an action that cannot be taken
/// stays readied (delegated RAW reading 2026-12-20). The readier then moves in the initiative order to just before the
/// creature whose turn is running (TurnService.MoveInInitiative, after: false; PHB p.160: its new count is the count on
/// which it acted); a readied action that fires in the next round, before the readier's own turn, so takes that round's
/// regular turn (the readier is moved before the current creature, whose count has come). Unfired, it lapses at the
/// readier's next turn. A readied action resolves at once, like an attack of opportunity: its choices were made when it
/// was readied and the synchronous decider answers (GameManager.FireReadiedAction). Movement triggers fire at the
/// movement attack-of-opportunity point (GameManager.ResolveMovementAoOsBeforeStep, every walker and climbs and dives in
/// place) and at the end of each move; cast and attack triggers at the action's pre-execute point, never inside a cast
/// (GameManager.FireReadiedOnCast, FireReadiedOnAttack).
/// </summary>
public static class ReadyRules
{
    /// <summary>
    /// Whether <paramref name="actor"/> may ready now: alive and able to act, in a fight, on its own turn, a standard
    /// action left, no compulsion deciding its turn, no readied action already waiting (a creature has one readied action).
    /// </summary>
    public static Legality StartRefusal(CharacterController actor, TurnService turns)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor) || !actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (turns == null || !turns.IsCombatActive || turns.GetInitiative(actor) == null)
            return Legality.Refused(LegalityBar.Other, "not in an initiative order");
        if (!turns.IsCurrentTurnOf(actor) || turns.VacatedTurnOwner != null)
            return Legality.Refused(LegalityBar.Action, "only on its own turn (PHB p.160)");
        if (ConditionRules.DeniesAllActions(actor))
            return Legality.Refused(LegalityBar.Condition, "it can take no action");
        // PHB p.156 ("If You're Grappling") lists the grappler's actions and Ready is not among them; the PC button, the
        // AI's choice and the legal set all read this refusal (as TotalDefenseExecutor's).
        if (actor.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "a grappling creature can take only the grapple actions (PHB p.156)");
        if (!ActionCosts.CanAfford(actor, ActionCostType.Standard))
            return Legality.Refused(LegalityBar.Action, "readying is a standard action (PHB p.160, Table 8-2)");
        TurnCompulsion compulsion = actor.CurrentTurnStart != null ? actor.CurrentTurnStart.Compulsion : null;
        if (compulsion != null && (compulsion.ForcesTurn || compulsion.Confused != null || compulsion.ChoosesFlight))
            return Legality.Refused(LegalityBar.Compulsion, "a compulsion decides this turn");
        if (actor.ReadiedAction != null)
            return Legality.Refused(LegalityBar.Action, "it already has a readied action");
        return Legality.Allowed();
    }

    /// <summary>
    /// Whether <paramref name="readied"/> is a readied action <paramref name="actor"/> may hold: a trigger with its
    /// creature (T2-T4 name one; T1 and "any enemy" do not; T4 needs one), and an action it can take: an attack it can
    /// make (T1 needs a weapon that threatens), a single-target or personal spell it can cast with a standard action, or a
    /// counterspell (T2 naming the opponent it targets, by a caster with a spell prepared or known, PHB p.170). The creature it
    /// watches may have died, unseen by the readier (batch 17 step 22): the readier states the condition (PHB p.160), and one that
    /// never comes about is no bar to stating it (delegated RAW reading 2026-12-26, RULES_COVERAGE 4.1).
    /// </summary>
    public static Legality TemplateRefusal(CharacterController actor, ReadiedAction readied)
    {
        if (readied == null)
            return Legality.Refused(LegalityBar.Other, "no readied action");
        if (readied.Trigger == ReadyTrigger.CreatureMoves && readied.Watched == null)
            return Legality.Refused(LegalityBar.Target, "a move trigger names the creature it watches");
        if (readied.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare && readied.Watched != null)
            return Legality.Refused(LegalityBar.Target, "the threatened-square trigger watches every enemy");
        if (readied.Watched != null && (readied.Watched.Stats == null || ReferenceEquals(readied.Watched, actor)))
            return Legality.Refused(LegalityBar.Target, "the watched creature must be another creature");
        switch (readied.Kind)
        {
            case ReadiedActionKind.Attack:
                if (readied.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare && !ThreatensAnySquare(actor))
                    return Legality.Refused(LegalityBar.Action, "it threatens no square (a ranged weapon threatens none, PHB p.137)");
                return Legality.Allowed();
            case ReadiedActionKind.CastSpell:
                return SpellTemplateRefusal(actor, readied.Spell);
            case ReadiedActionKind.Counterspell:
                if (readied.Trigger != ReadyTrigger.CreatureCasts)
                    return Legality.Refused(LegalityBar.Target, "a counterspell waits for a spell (PHB p.170)");
                if (readied.Watched == null)
                    return Legality.Refused(LegalityBar.Target, "a counterspell names the opponent it targets (PHB p.170)");
                SpellcastingComponent comp = actor != null ? actor.Spellcasting : null;
                if (comp == null || !comp.CanCastSpells || !comp.HasAnyCastablePreparedSpell())
                    return Legality.Refused(LegalityBar.Resource, "no spell to counter with (PHB p.170)");
                return Legality.Allowed();
            default:
                return Legality.Refused(LegalityBar.Other, "unknown readied action");
        }
    }

    /// <summary>
    /// A readied spell: one the readier can cast now with a standard action (PHB p.160: the readied action is a standard
    /// action or less), aimed at one creature (the trigger's) or at the readier; no area, summon, wall or held charge in
    /// this step (their aim is chosen when the action fires, which step 17's panel adds).
    /// </summary>
    public static Legality SpellTemplateRefusal(CharacterController actor, SpellData spell)
    {
        if (spell == null)
            return Legality.Refused(LegalityBar.Other, "no spell named");
        SpellcastingComponent comp = actor != null ? actor.Spellcasting : null;
        if (comp == null || !comp.CanCastSpells || !comp.CanCastWithMetamagic(spell, null))
            return Legality.Refused(LegalityBar.Resource, "it cannot cast " + spell.Name + " now");
        if (CastActionRules.CastingAction(spell, null, new CastSource()) != CastActionCost.Standard)
            return Legality.Refused(LegalityBar.Action, spell.Name + " does not take a standard action to cast");
        if (AoESystem.RoutesToArea(spell) || spell.EffectType == SpellEffectType.Summon || spell.EffectType == SpellEffectType.Wall)
            return Legality.Refused(LegalityBar.Target, spell.Name + " is not aimed at one creature");
        if (spell.TargetType != SpellTargetType.Self && spell.TargetType != SpellTargetType.SingleEnemy && spell.TargetType != SpellTargetType.Touch)
            return Legality.Refused(LegalityBar.Target, spell.Name + " is not aimed at the trigger's creature or the caster");
        return Legality.Allowed();
    }

    /// <summary>True when <paramref name="actor"/> threatens a square (a melee weapon, natural or unarmed attack that threatens; PHB p.137).</summary>
    public static bool ThreatensAnySquare(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return false;
        HashSet<UnityEngine.Vector2Int> squares = ThreatSystem.GetThreatenedSquares(actor, log: false);
        return squares != null && squares.Count > 0;
    }

    /// <summary>
    /// Whether <paramref name="readier"/> may take its readied action now: <see cref="CanTakeReadiedKind"/> for the kind it
    /// readied, and not on its own turn (a readied action fires on another creature's action).
    /// </summary>
    public static bool CanFire(CharacterController readier, TurnService turns)
    {
        if (readier == null || readier.Stats == null || readier.ReadiedAction == null)
            return false;
        if (!CanTakeReadiedKind(readier, readier.ReadiedAction.Kind))
            return false;
        if (turns != null && turns.IsCombatActive && turns.IsCurrentTurnOf(readier))
            return false;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="c"/> can take a readied action of <paramref name="kind"/> now (delegated RAW reading
    /// 2026-12-20, RULES_COVERAGE 4.1): able to act at all (not out of the fight, dying, stunned, paralyzed, dazed:
    /// <see cref="ConditionRules.DeniesAllActions(CharacterController)"/>); an attack needs a creature that can attack and a
    /// spell or counterspell one that can cast (CharacterController.CanAttack, CanCastSpells: a nauseated creature can
    /// do neither, PHB p.310). A confused creature's actions come from its d% roll (PHB p.306), and a panicked or turned
    /// one flees (DMG p.301, PHB p.159), so none of them takes a readied action. Also the gate of every readied
    /// counterspell (DispelMagicService.TryResolveCounterspell).
    /// </summary>
    public static bool CanTakeReadiedKind(CharacterController c, ReadiedActionKind kind)
    {
        if (c == null || c.Stats == null || TriggerActorStopped(c))
            return false;
        if (c.HasCondition(CombatConditionType.Confused) || c.HasCondition(CombatConditionType.Panicked) || c.HasCondition(CombatConditionType.Turned))
            return false;
        return kind == ReadiedActionKind.Attack ? c.CanAttack() : c.CanCastSpells();
    }

    /// <summary>
    /// True when <paramref name="c"/> can take no action now: out of the fight, dying or stable, or under a condition that
    /// denies every action (paralyzed, stunned, dazed, helpless; <see cref="ConditionRules.DeniesAllActions(CharacterController)"/>).
    /// Every trigger point reads it after a readied action fired (PHB p.160: the interrupted creature goes on only if it
    /// still can): a stopped creature's action is not taken.
    /// </summary>
    public static bool TriggerActorStopped(CharacterController c)
        => c == null || c.Stats == null || CombatEndRules.IsOutOfFight(c) || !c.CanTakeTurnActions() || ConditionRules.DeniesAllActions(c);

    /// <summary>
    /// After a readied action fired at a cast (T2): true when <paramref name="caster"/> can no longer cast (stopped, or a
    /// condition that bars casting, CharacterController.CanCastSpells).
    /// </summary>
    public static bool CasterStoppedByReadied(CharacterController caster)
        => TriggerActorStopped(caster) || !caster.CanCastSpells();

    /// <summary>
    /// After a readied action fired at an attack (T3): true when <paramref name="attacker"/> can no longer attack (stopped,
    /// or a condition that bars attacks, CharacterController.CanAttack).
    /// </summary>
    public static bool AttackerStoppedByReadied(CharacterController attacker)
        => TriggerActorStopped(attacker) || !attacker.CanAttack();

    /// <summary>
    /// Whether <paramref name="readier"/> perceives what <paramref name="creature"/> does (DR31, PHB p.160: a readied action answers a
    /// condition; batch 17 step 8): it sees the creature, or has pinpointed the square where it now is. One that has left that square
    /// unnoticed gives it nothing to respond to.
    /// </summary>
    public static bool Perceives(CharacterController readier, CharacterController creature)
    {
        if (readier == null || creature == null)
            return false;
        return SightRules.Sees(readier, creature)
               || (readier.HasPinpointed(creature) && LastKnownPositionTracker.Ensure(readier).StandsWhereBelieved(creature));
    }

    /// <summary>
    /// T1 and T4 for a <paramref name="mover"/> the readier perceives (<see cref="Perceives"/>): T4 when it is the watched creature (any point of a move); T1 when it is an
    /// enemy now standing in a square it has entered (<paramref name="entered"/>: not at the start of a move) that the
    /// readier threatens (the 3D threat test with line of effect, ThreatSystem.ThreatensFootprint, R11).
    /// </summary>
    public static bool MatchesMovement(CharacterController readier, ReadiedAction readied, CharacterController mover, bool entered)
    {
        if (readier == null || readied == null || mover == null || ReferenceEquals(readier, mover))
            return false;
        if (readied.Trigger == ReadyTrigger.CreatureMoves)
            return ReferenceEquals(readied.Watched, mover) && Perceives(readier, mover);
        if (readied.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare)
            return entered && TeamUtility.IsEnemy(readier, mover) && ThreatSystem.ThreatensFootprint(readier, mover) && Perceives(readier, mover);
        return false;
    }

    /// <summary>
    /// T2 for <paramref name="caster"/>: the watched creature, or any enemy. A spell-like ability triggers a readied attack
    /// or spell (MM p.315: it is used as a spell is cast; delegated RAW reading 2026-12-20) but never a counterspell (PHB
    /// p.170, p.180; <paramref name="spellLike"/>). The readier perceives the caster (<see cref="Perceives"/>), or hears the words of
    /// the spell (<paramref name="heard"/>; CastComponentRules.IsHeardBy).
    /// </summary>
    public static bool MatchesCast(CharacterController readier, ReadiedAction readied, CharacterController caster, bool spellLike, bool heard = false)
    {
        if (readier == null || readied == null || caster == null || ReferenceEquals(readier, caster))
            return false;
        if (readied.Trigger != ReadyTrigger.CreatureCasts)
            return false;
        if (readied.Kind == ReadiedActionKind.Counterspell && spellLike)
            return false;
        return (readied.Watched != null ? ReferenceEquals(readied.Watched, caster) : TeamUtility.IsEnemy(readier, caster))
               && (heard || Perceives(readier, caster));
    }

    /// <summary>
    /// T3 for an <paramref name="attacker"/> the readier perceives (<see cref="Perceives"/>): the watched creature, or any enemy. "Attacks" is an attack roll or an attack
    /// maneuver (GameManager.RunAttackSequence, ExecuteManeuver) and a special attack (a gaze, breath weapon, ranged
    /// special, sonic attack or engulf: the MM's special attacks, MM p.309-315; GameManager.FireReadiedBeforeAction).
    /// </summary>
    public static bool MatchesAttack(CharacterController readier, ReadiedAction readied, CharacterController attacker)
    {
        if (readier == null || readied == null || attacker == null || ReferenceEquals(readier, attacker))
            return false;
        if (readied.Trigger != ReadyTrigger.CreatureAttacks)
            return false;
        return (readied.Watched != null ? ReferenceEquals(readied.Watched, attacker) : TeamUtility.IsEnemy(readier, attacker))
               && Perceives(readier, attacker);
    }

    /// <summary>
    /// Whether <paramref name="readied"/> waits for this trigger point (combat basics step 17: the prompt's test, the same
    /// tests the firing uses): a move's step (<see cref="MatchesMovement"/>; never a counterspell), a casting
    /// (<see cref="MatchesCast"/>) or an attack (<see cref="MatchesAttack"/>; never a counterspell).
    /// </summary>
    public static bool Matches(CharacterController readier, ReadiedAction readied, ReadyPoint point, CharacterController trigger,
        bool entered, bool spellLike, bool heard = false)
    {
        if (readied == null)
            return false;
        switch (point)
        {
            case ReadyPoint.Movement:
                return readied.Kind != ReadiedActionKind.Counterspell && MatchesMovement(readier, readied, trigger, entered);
            case ReadyPoint.Cast:
                return MatchesCast(readier, readied, trigger, spellLike, heard);
            default:
                return readied.Kind != ReadiedActionKind.Counterspell && MatchesAttack(readier, readied, trigger);
        }
    }

    /// <summary>
    /// PHB p.160: a 5-foot step may go with the readied action only when the readier has not otherwise moved any distance
    /// during the round: it had not moved when it readied (<see cref="ReadiedAction.FiveFootStepAllowed"/>) and has not
    /// moved since. Step 16 records it; step 17's firing point that can wait takes the step.
    /// </summary>
    public static bool MayTakeFiveFootStep(CharacterController readier)
    {
        ReadiedAction readied = readier != null ? readier.ReadiedAction : null;
        return readied != null && readied.FiveFootStepAllowed && !readier.HasMovedThisTurn && !readier.HasTakenFiveFootStep;
    }

    /// <summary>
    /// Set against a charge (CMB-273; PHB p.116-121: Table 7-5, the halberd p.118, longspear p.119, spear and trident p.121): a readied melee
    /// attack with a weapon that can be set against a charge (ItemData.CanBeSetAgainstCharge), at a creature that is
    /// charging (ChargeCore's marker, CharacterController.ChargeInProgress), deals double damage on a hit.
    /// </summary>
    public static bool IsSetAgainstChargeHit(ItemData weapon, CharacterController target, bool rangedAttack)
        => weapon != null && weapon.CanBeSetAgainstCharge && !rangedAttack && target != null && target.ChargeInProgress;

    /// <summary>The weapon damage multiplier of a readied attack: x2 set against a charge, else x1 (rolled as PHB p.134 says, with a critical's).</summary>
    public static int DamageMultiplier(ItemData weapon, CharacterController target, bool rangedAttack)
        => IsSetAgainstChargeHit(weapon, target, rangedAttack) ? 2 : 1;

    /// <summary>
    /// The readied attack's intent: the weapon in hand, ranged for a ranged weapon (a bow, a crossbow), melee otherwise (a
    /// readied throw waits for step 17's choice of the readied action's details).
    /// </summary>
    public static AttackIntent AttackIntentFor(CharacterController readier)
    {
        ItemData weapon = readier != null ? readier.GetEquippedMainWeapon() : null;
        AttackMode mode = weapon != null && weapon.WeaponCat == WeaponCategory.Ranged ? AttackMode.Ranged : AttackMode.Melee;
        return AttackIntent.ForMode(mode, weapon);
    }
}
