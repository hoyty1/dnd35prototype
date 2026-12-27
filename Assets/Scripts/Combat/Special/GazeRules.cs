using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A creature's stance against gaze attacks (MM p.310; batch 16 step 13, delegated RAW reading DR5): looking normally,
/// averting its eyes (50% each round of needing no save; every gazer gains concealment, 20%, against its attacks) or with
/// its eyes shut (no save: it is treated as blinded, DMG p.300, and every gazer has total concealment, 50%, against it). A
/// free choice on the creature's own turn that persists until changed (the gaze-stance catalog entry,
/// GazeStanceActionExecutor); the save at its next turn start reads it. Kept on <see cref="CharacterController.GazeStance"/>.
/// The stances stand in the order of strictness, which <see cref="GazeRules.SetStance"/> reads: a stricter one takes effect at
/// once, a looser one just before the next save (DR38 of batch 17).
/// </summary>
public enum GazeStance
{
    Normal,
    Averted,
    Shut,
}

/// <summary>
/// The effect ids of the auras and gazes (<see cref="AuraEffectType"/>, batch 16 step 12): the condition an effect
/// applies and its duration. Replaces AIService.AuraEffectToCondition; read by the aura (GameManager.ProcessTurnStartAura),
/// the gaze rule (<see cref="GazeRules"/>) and the shared applier (GameManager.ApplyAuraEffect). Pure.
/// </summary>
public static class AuraEffectRules
{
    /// <summary>
    /// The condition <paramref name="effect"/> applies, or null for an effect that is no condition (death). Fear is
    /// frightened (no creature uses it since batch 16 step 19), the attack penalty the Unnerved condition (MM p.54), and
    /// Wisdom_Drain, which no creature uses, keeps the old mapping's fallback, confused.
    /// </summary>
    public static CombatConditionType? ConditionFor(AuraEffectType effect)
    {
        switch (effect)
        {
            case AuraEffectType.Confused: return CombatConditionType.Confused;
            case AuraEffectType.Frightened: return CombatConditionType.Frightened;
            case AuraEffectType.Sickened: return CombatConditionType.Sickened;
            case AuraEffectType.Fascinated: return CombatConditionType.Fascinated;
            case AuraEffectType.Fear: return CombatConditionType.Frightened;
            case AuraEffectType.Petrified: return CombatConditionType.Petrified;
            case AuraEffectType.AttackPenalty: return CombatConditionType.Unnerved;
            case AuraEffectType.Stunned: return CombatConditionType.Stunned;
            case AuraEffectType.Paralyzed: return CombatConditionType.Paralyzed;
            // Batch 16 step 18 (CRE-079): the bay's and the fear moan's panic, the nausea moan, the scare's partial
            // effect, and the unnerve moan's -2 on attack and damage rolls (MM p.222, p.36; PHB p.274).
            case AuraEffectType.Panicked: return CombatConditionType.Panicked;
            case AuraEffectType.Nauseated: return CombatConditionType.Nauseated;
            case AuraEffectType.Shaken: return CombatConditionType.Shaken;
            case AuraEffectType.AttackDamagePenalty: return CombatConditionType.UnnervedByMoan;
            // Batch 16 step 19: charmed as charm person (the spirit naga's gaze, MM p.193).
            case AuraEffectType.CharmPerson: return CombatConditionType.Charmed;
            case AuraEffectType.Death: return null;
            default: return CombatConditionType.Confused;
        }
    }

    /// <summary>
    /// The rounds <paramref name="aura"/>'s effect lasts on one creature: confusion as the spell at a caster level, 1 round
    /// per level (PHB p.212; the umber hulk, MM p.249), fear as the spell likewise (PHB p.229; the lich, MM p.167) and charm
    /// person at a caster level (PHB p.209; the spirit naga, MM p.193); else NdS + bonus rolled under <paramref name="diceContext"/> when
    /// the aura names a die (DurationDiceCount, 1 by default: 1d(DurationDice); 2d4 for the babble and the bay, 1d4+1 for
    /// the nausea moan, batch 16 step 18); else the fixed DurationRounds. Petrification and death take no duration.
    /// </summary>
    public static int RollDurationRounds(AuraAbilityDefinition aura, string diceContext)
    {
        if (aura == null)
            return 0;
        if ((aura.Effect == AuraEffectType.Confused || aura.Effect == AuraEffectType.Panicked) && aura.EffectCasterLevel > 0)
            return aura.EffectCasterLevel;
        if (aura.Effect == AuraEffectType.CharmPerson)
            return SpellCastingHelper.CalculateDuration(CharmPersonSpell, aura.EffectCasterLevel);
        if (aura.DurationDice <= 0)
            return aura.DurationRounds;
        // One die keeps the single roll it always made, so the dice of the older auras and gazes are unchanged.
        int count = Mathf.Max(1, aura.DurationDiceCount);
        int rolled = count == 1 ? DiceService.Roll(1, aura.DurationDice, diceContext) : DiceService.RollMultiple(count, aura.DurationDice, diceContext);
        return Mathf.Max(1, rolled + aura.DurationBonus);
    }

    /// <summary>The charm person spell (a shared template, read only), which the CharmPerson effect works as.</summary>
    internal static SpellData CharmPersonSpell
    {
        get
        {
            SpellDatabase.Init();
            return SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON);
        }
    }

    /// <summary>
    /// Whether <paramref name="bearer"/>'s <paramref name="aura"/> already holds <paramref name="target"/>: its condition is
    /// on the target with the bearer as its source (a charm: from the gaze or the bearer's own charm person). Such a
    /// creature makes no new save while it lasts against an aura or gaze that asks this (the lich's fear aura, the spirit
    /// naga's charm; delegated RAW reading 2026-12-08: a second save could neither end nor deepen the effect). Reads the
    /// GameManager's condition records (GameManager.GetActiveConditions); false without a GameManager.
    /// </summary>
    public static bool AlreadyHeldBy(CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
    {
        CombatConditionType? type = aura != null ? ConditionFor(aura.Effect) : null;
        GameManager gm = GameManager.Instance;
        if (!type.HasValue || target == null || bearer == null || gm == null || !target.HasCondition(type.Value))
            return false;
        string sourceId = SourceIdOf(aura);
        List<ConditionService.ActiveCondition> active = gm.GetActiveConditions(target);
        for (int i = 0; active != null && i < active.Count; i++)
        {
            ConditionService.ActiveCondition c = active[i];
            if (c != null && ConditionRules.Normalize(c.Type) == ConditionRules.Normalize(type.Value) && c.Source == bearer
                && string.Equals(c.SourceId, sourceId, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// <see cref="AlreadyHeldBy"/> from the condition record as it stands, for a question of knowledge, which writes nothing (batch
    /// 17 step 15b): the rule's own test, and CharacterController.HasCondition, rebuild the records first and find each source
    /// again by its name.
    /// </summary>
    internal static bool HeldByOnRecord(CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
    {
        CombatConditionType? type = aura != null ? ConditionFor(aura.Effect) : null;
        GameManager gm = GameManager.Instance;
        if (!type.HasValue || target == null || bearer == null || gm == null || !target.HasConditionDirect(type.Value))
            return false;
        ConditionService.ActiveCondition held = gm.PeekCondition(target, type.Value);
        return held != null && held.Source == bearer && string.Equals(held.SourceId, SourceIdOf(aura), StringComparison.Ordinal);
    }

    /// <summary>What the condition record names as the source of <paramref name="aura"/>'s effect.</summary>
    private static string SourceIdOf(AuraAbilityDefinition aura)
        => aura.Effect == AuraEffectType.CharmPerson ? DND35e.Identifiers.SpellNames.CHARM_PERSON : aura.FullName;

    /// <summary>The duration's dice as text ("2d4", "1d4+1", "4"), for the logs and the soak's facts.</summary>
    public static string DescribeDuration(AuraAbilityDefinition aura)
    {
        if (aura == null)
            return "0";
        if (aura.DurationDice <= 0)
            return aura.DurationRounds.ToString();
        string dice = Mathf.Max(1, aura.DurationDiceCount) + "d" + aura.DurationDice;
        return aura.DurationBonus > 0 ? dice + "+" + aura.DurationBonus : aura.DurationBonus < 0 ? dice + aura.DurationBonus : dice;
    }

    /// <summary>The save type of <paramref name="aura"/> (Will or Fortitude).</summary>
    public static SaveType SaveTypeOf(AuraAbilityDefinition aura)
        => aura != null && aura.IsWillSave ? SaveType.Will : SaveType.Fortitude;

    /// <summary>
    /// Why <paramref name="target"/> makes no save against <paramref name="bearer"/>'s aura or gaze <paramref name="aura"/>,
    /// or null when it saves: the immunities that go with the effect id, the same for an aura
    /// (GameManager.ProcessTurnStartAura) and a gaze (<see cref="GazeRules.Immunity"/>, which adds only the own-kind test;
    /// batch 16 step 12 review). In order: the Hit Dice cap (only creatures of fewer Hit Dice); no Constitution score
    /// against a Fortitude save (MM p.312); the mind-affecting immunity for a mind-affecting effect (PHB p.309); the death
    /// immunity of undead and constructs and death ward against a death effect (MM p.307, p.317; PHB p.217); the stun and
    /// paralysis immunities of the type traits (construct, elemental, ooze, plant, undead; dragons against paralysis, MM
    /// p.70), and freedom of movement against paralysis (PHB p.233); a sonic effect that is not heard
    /// (<see cref="SonicRefusal"/>, batch 16 step 18 review); and the 24-hour immunity after a save where the entry grants
    /// one (the aura ledger, kept for the encounter). Pure.
    /// </summary>
    public static string Immunity(CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
    {
        if (target == null || target.Stats == null || aura == null)
            return "no effect";
        CharacterStats s = target.Stats;
        if (aura.HdCap > 0 && s.GetHitDice() >= aura.HdCap)
            return s.GetHitDice() + " HD: only creatures of fewer than " + aura.HdCap + " HD are affected";
        if (!aura.IsWillSave && !s.HasConstitution())
            return "no Constitution score: immune to effects that require a Fortitude save (MM p.312)";
        if (aura.IsMindAffecting && SpellUtilities.IsImmuneToMindAffecting(target))
            return "immune to mind-affecting effects (PHB p.309)";
        // Batch 16 step 18 (CRE-079): a fear aura spares a creature immune to fear (MM p.309; a paladin's aura of courage,
        // PHB p.44), and the krenshar's scare and the lich's fear, as their spells, only living creatures (PHB p.274, p.229).
        if (aura.IsFear && s.IsImmuneToFear)
            return "immune to fear (PHB p.44)";
        if (aura.LivingOnly && !SpellTargetingService.IsLivingCreature(target))
            return "not a living creature (PHB p.229, p.274)";
        string unheard = SonicRefusal(target, bearer, aura);
        if (unheard != null)
            return unheard;

        string type = s.CreatureType ?? string.Empty;
        switch (aura.Effect)
        {
            case AuraEffectType.Death:
                if (IsType(type, "Undead") || IsType(type, "Construct"))
                    return type.ToLowerInvariant() + " traits: immune to death effects (MM p.307, p.317)";
                if (s.DeathWardActive)
                    return "death ward: immune to death effects (PHB p.217)";
                break;
            case AuraEffectType.CharmPerson:
                if (!SpellTargetingService.IsHumanoid(target))
                    return "not a humanoid: charm person affects one humanoid creature (PHB p.209)";
                break;
            case AuraEffectType.Stunned:
                if (ImmuneToStunAndParalysisByType(type))
                    return type.ToLowerInvariant() + " traits: immune to stunning (MM p.307-317)";
                break;
            case AuraEffectType.Paralyzed:
                if (ImmuneToStunAndParalysisByType(type))
                    return type.ToLowerInvariant() + " traits: immune to paralysis (MM p.307-317)";
                if (IsType(type, "Dragon"))
                    return "dragons are immune to paralysis (MM p.70)";
                // The despair is supernatural, so magic (MM p.315), as a paralyzing breath; the stupor moan acts as hold
                // monster does and is treated alike (delegated RAW reading 2026-12-08).
                if (MovementTerrain.IgnoresMagicalImpediment(target))
                    return BreathEffectRules.FreedomOfMovementReason;
                break;
        }

        // The ledger's key is the full name: one moan effect's immunity is not another's (MM p.36; batch 16 step 18). It is
        // the plain name for every ability with one effect.
        if ((aura.GrantsImmunityOnSave || aura.ImmuneAfterAnySave) && AIService.HasAuraSaveImmunity(target, bearer, aura.FullName))
            return "immune to this creature's " + aura.FullName + " for 24 hours";
        return null;
    }

    /// <summary>
    /// Whether every creature of the type <paramref name="creatureType"/> has <see cref="Immunity"/> against <paramref name="aura"/>:
    /// the part of it that the type traits give, for an onlooker who can tell the kind and no more (batch 17 step 20b); the immunity to
    /// what affects the mind is a question of its own (SubjectNumbers.ImmuneToMindAffecting). No rule reads it. Pure.
    /// </summary>
    public static bool KindIsImmune(AuraAbilityDefinition aura, string creatureType)
    {
        if (aura == null || string.IsNullOrWhiteSpace(creatureType))
            return false;
        bool lifeless = IsType(creatureType, "Undead") || IsType(creatureType, "Construct"); // no Constitution score (MM p.307, p.317)
        if (lifeless && (!aura.IsWillSave || aura.LivingOnly))
            return true;
        switch (aura.Effect)
        {
            case AuraEffectType.Death:
                return lifeless;
            case AuraEffectType.CharmPerson:
                return !IsType(creatureType, "Humanoid");
            case AuraEffectType.Stunned:
                return ImmuneToStunAndParalysisByType(creatureType);
            case AuraEffectType.Paralyzed:
                return ImmuneToStunAndParalysisByType(creatureType) || IsType(creatureType, "Dragon");
            default:
                return false;
        }
    }

    /// <summary>
    /// Why the sonic aura <paramref name="aura"/> of <paramref name="bearer"/> is not heard by <paramref name="target"/>
    /// (batch 16 step 18 review), or null when it is heard or the aura is not sonic: no sound issues from or enters a
    /// silenced area, a defense against sonic attacks (PHB p.279; only the creature a Silence is centred on is known to be
    /// under it, CharacterStats.SilenceActive, SPL-166); and stopped ears avoid a mind-affecting sonic attack (MM p.315),
    /// so a deafened creature does too (delegated RAW reading 2026-12-08). Deafness after the effect took hold does not end
    /// it (MM p.315): this is asked only when the effect would start. Pure.
    /// </summary>
    public static string SonicRefusal(CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
    {
        if (aura == null || !aura.IsSonic)
            return null;
        if (IsSilenced(bearer))
            return "its source is silenced: no sound issues from it (PHB p.279)";
        if (IsSilenced(target))
            return "silenced: no sound reaches it (PHB p.279)";
        if (aura.IsMindAffecting && target != null && target.HasCondition(CombatConditionType.Deafened))
            return "deafened: it does not hear the mind-affecting sound (MM p.315)";
        return null;
    }

    /// <summary>Whether a Silence is centred on <paramref name="c"/> (PHB p.279; SPL-166).</summary>
    public static bool IsSilenced(CharacterController c) => c != null && c.Stats != null && c.Stats.SilenceActive;

    /// <summary>
    /// Why <paramref name="c"/> is outside the scope of <paramref name="bearer"/>'s aura <paramref name="aura"/> (batch 16
    /// step 18, CRE-079), or null when it is in scope: the bearer itself; an ally when the aura affects opponents only
    /// (<see cref="AuraAbilityDefinition.AffectsAllCreatures"/> false, the code's default, D13); an evil outsider for the
    /// bay (MM p.222); a creature of the bearer's own kind when <see cref="AuraAbilityDefinition.OwnKindImmune"/> (the
    /// cloakers are immune to the moan, MM p.36; the shriek does not affect other krenshars, MM p.163). Read by the sight
    /// trigger and the standard-action uses (AuraTriggerRules); the turn-start aura keeps its own scope test (D13). Pure.
    /// </summary>
    public static string ScopeRefusal(CharacterController bearer, CharacterController c, AuraAbilityDefinition aura)
    {
        if (c == null || c.Stats == null || aura == null)
            return "no creature";
        if (c == bearer)
            return "the bearer itself";
        if (!aura.AffectsAllCreatures && !TeamUtility.IsEnemy(bearer, c))
            return "not an opponent";
        if (aura.ExemptEvilOutsiders && IsType(c.Stats.CreatureType, "Outsider") && SpellTargetingService.IsEvilAligned(c))
            return "an evil outsider (MM p.222)";
        if (aura.OwnKindImmune && GazeRules.SameKind(bearer, c))
            return "its own kind is immune";
        return null;
    }

    internal static bool IsType(string type, string name)
        => string.Equals((type ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The types whose traits give immunity to stunning and paralysis (MM p.307 construct, p.309 elemental, p.313 ooze and plant, p.317 undead).</summary>
    private static bool ImmuneToStunAndParalysisByType(string type)
        => IsType(type, "Construct") || IsType(type, "Elemental") || IsType(type, "Ooze") || IsType(type, "Plant") || IsType(type, "Undead");
}

/// <summary>
/// The gaze rule (MM p.309-310; batch 16 step 12, docs/designs/mm_specials_batch16.md R7 and DR5; CRE-076, CRE-112,
/// CRE-174, CRE-220, CRE-147's gaze part). A gaze is an <see cref="AuraAbilityDefinition"/> with
/// <see cref="AuraAbilityDefinition.IsGaze"/>; its bearer's turn start no longer fires it
/// (GameManager.ProcessTurnStartAura skips it). Instead, at the start of each creature's turn, whether or not it can act
/// (GameManager.BeginCombatantTurn, before the turn-skip gate and the IsControllable fork, so PCs and NPCs alike; MM
/// p.309: every opponent in range saves at the beginning of its turn, CRE-326), the creature saves against every gaze it
/// is looking at (<see cref="SaveAtTurnStart"/>):
/// <list type="bullet">
/// <item>looking (<see cref="LookingTest"/>): the gazer is in the fight (a dead, unconscious, asleep or petrified gazer's
/// eyes are shut), not blinded and has not turned its gaze off (<see cref="NoGazeReason"/>), the looker is in the fight, within the gaze's range of the gazer's space (the 3D creature distance),
/// can see (not blinded, DMG p.300; not a creature immune to gaze attacks, the grimlock MM p.140, the destrachan MM p.49
/// and the blind oozes MM p.313), perceives the gazer (<see cref="CharacterController.CanVisuallyPerceive"/>: not invisible to it, not hidden
/// by fog, sleet or a wall of fire: whoever cannot see the gazer meets no gaze, DR41 of batch 17) and has line of effect between their spaces (<see cref="CreatureLineOfEffect.HasGazeLine"/>, at the two
/// creatures' heights: combat basics step 9, R10, GRID-037; a gaze operates through a Wall of Force, PHB p.299);</item>
/// <item>immune (<see cref="Immunity"/>): its own kind (the same base creature id, MM p.310, DR5), then the immunities
/// every aura and gaze share (<see cref="AuraEffectRules.Immunity"/>: the Hit Dice cap, no Constitution score against a
/// Fortitude save, MM p.312, the mind-affecting immunity, the death, stun and paralysis immunities of the type traits and
/// death ward, and a 24-hour immunity after a save where the entry grants one);</item>
/// <item>while fog, sleet or magical darkness conceals the gazer that the looker still sees, the looker needs no save 20%
/// of the time (DMG p.294; <see cref="SightRules.ObscuredPercent"/>, batch 17 step 4, CRE-468), rolled apart from averted eyes;</item>
/// <item>the gazer's allies count as averting their eyes (MM p.310): each round, 50% of the time they need no save
/// (delegated RAW reading DR5: rolled each round);</item>
/// <item>the save goes through the one save roll (SpellSaveResolver.RollSave, SaveRollRules), and a failure applies the
/// gaze's effect (GameManager.ApplyAuraEffect: petrified, confused as the spell at the caster level, the Unnerved -2 on
/// attack rolls, stunned, death, charmed as charm person).</item>
/// </list>
/// Every save is marked (<see cref="SpecialTrace.GazeSave"/>, with the looking test's result, the stance and the save;
/// a creature that averts, <see cref="SpecialTrace.GazeAvert"/>) and logged. Since batch 16 step 13 (CRE-076): the
/// stances (<see cref="GazeStance"/>, a free choice on the creature's own turn, DR5): averted eyes need no save 50% of
/// the time and give every gazer concealment against the creature's attacks (<see cref="StanceMissChance"/>, 20%); shut
/// eyes make no save and treat the creature as blinded (<see cref="SetStance"/>, total concealment, 50%); and the
/// active gaze (<see cref="ActiveGaze"/>, a standard action that does not provoke, DR5), a second save in the round
/// that the target may avoid the same ways. Line of effect is the creature-to-creature gaze line (CreatureLineOfEffect.HasGazeLine,
/// combat basics step 9): a flier whose line passes over a low wall's top meets the gaze (GRID-037), and a Wall of Force,
/// invisible, lets the gaze through (PHB p.299); a Wall of Ice or a Resilient Sphere blocks it.
/// </summary>
public static class GazeRules
{
    /// <summary>The dice context of a looker's save against a gaze (SaveRollRules; a test can force it by this label).</summary>
    public const string SaveDiceContext = "Gaze save";

    /// <summary>The dice context of an ally's d% to avert its eyes (DiceService; a test can force it by this label).</summary>
    public const string AvertDiceContext = "Gaze avert";

    /// <summary>The dice context of the d% for a gazer that fog or darkness conceals from the looker (DMG p.294; DiceService).</summary>
    public const string ObscuredDiceContext = "Gaze obscured";

    /// <summary>The dice context of a gaze effect's random duration (DiceService).</summary>
    public const string DurationDiceContext = "Gaze duration";

    /// <summary>The source category a gaze's condition records (ConditionService).</summary>
    public const string SourceCategory = "Gaze";

    /// <summary>The chance in percent that a gazer's ally needs no save this round (MM p.310).</summary>
    public const int AllyAvertChancePercent = 50;

    /// <summary>The looking test's answer and why (for the trace and the tests).</summary>
    public struct Look
    {
        public bool Looking;
        public string Reason;

        public static Look No(string reason) => new Look { Looking = false, Reason = reason };
        public static Look Yes(string reason) => new Look { Looking = true, Reason = reason };
    }

    /// <summary><paramref name="c"/>'s gaze, or null when it has none.</summary>
    public static AuraAbilityDefinition GazeOf(CharacterController c)
    {
        if (c == null || !c.HasAuraAbility)
            return null;
        AuraAbilityDefinition aura = c.GetAuraAbilityDefinition();
        return aura != null && aura.IsGaze ? aura : null;
    }

    /// <summary>
    /// Why <paramref name="gazer"/>, a creature with a gaze, has none to meet now, or null: it veils its eyes (MM p.310), it is
    /// blinded by anything (delegated RAW reading DR39 of batch 17: DMG p.302 says so of darkness; CMB-428), or it turned the
    /// gaze off (DMG p.294; <see cref="SetGazeOff"/>, CRE-470), or it is invisible to ordinary eyes: an invisible creature
    /// cannot use a gaze, not even on a viewer that sees it (DMG p.294, p.296; R18, CRE-471), but one that an outline or an
    /// Invisibility Purge shows can. Pure.
    /// </summary>
    public static string NoGazeReason(CharacterController gazer) => NoGazeReason(gazer, onRecord: false);

    private static string NoGazeReason(CharacterController gazer, bool onRecord)
    {
        if (gazer.GazeStance == GazeStance.Shut)
            return "eyes are shut";
        if (IsBlinded(gazer, onRecord))
            return "eyes are blinded: it has no gaze (DMG p.302)";
        if (gazer.GazeTurnedOff)
            return "gaze is turned off (DMG p.294)";
        return SightRules.IsInvisibleTo(null, gazer) ? "gaze is useless while it is invisible (DMG p.294)" : null;
    }

    /// <summary><paramref name="onRecord"/>: from the conditions as they stand, for a question of knowledge, which writes nothing (as AuraEffectRules.HeldByOnRecord).</summary>
    private static bool IsBlinded(CharacterController c, bool onRecord)
        => onRecord ? c.HasConditionDirect(CombatConditionType.Blinded) : c.HasCondition(CombatConditionType.Blinded);

    /// <summary>The creature's kind for the own-kind immunity: its base creature id (CharacterStats.BaseCreatureId), or null.</summary>
    public static string KindOf(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return null;
        return !string.IsNullOrEmpty(c.Stats.BaseCreatureId) ? c.Stats.BaseCreatureId : null;
    }

    /// <summary>Whether <paramref name="a"/> and <paramref name="b"/> are creatures of the same kind (DR5: the same base creature id).</summary>
    public static bool SameKind(CharacterController a, CharacterController b)
    {
        string ka = KindOf(a), kb = KindOf(b);
        return ka != null && kb != null && string.Equals(ka, kb, StringComparison.Ordinal);
    }

    /// <summary>Whether <paramref name="looker"/> is looking at <paramref name="gazer"/>'s gaze now (<see cref="LookingTest"/>).</summary>
    public static bool IsLooking(CharacterController looker, CharacterController gazer) => LookingTest(looker, gazer).Looking;

    /// <summary>
    /// Whether <paramref name="looker"/> meets <paramref name="gazer"/>'s gaze now, and why (see the class summary). Pure:
    /// rolls nothing.
    /// </summary>
    public static Look LookingTest(CharacterController looker, CharacterController gazer) => LookingTest(looker, gazer, asItShows: false);

    /// <summary>
    /// The same; <paramref name="asItShows"/>: for an onlooker, who sees that a creature is blind or has no eyes, but not that its entry makes
    /// it immune to gazes nor how well it sees: its eyes are taken to be a human's (EstimatedNumbers.MeetsGaze, batch 17 step 20b). No rule
    /// asks that, and it writes nothing.
    /// </summary>
    internal static Look LookingTest(CharacterController looker, CharacterController gazer, bool asItShows)
    {
        AuraAbilityDefinition gaze = GazeOf(gazer);
        if (gaze == null)
            return Look.No("no gaze");
        if (looker == null || looker.Stats == null)
            return Look.No("no looker");
        if (looker == gazer)
            return Look.No("its own gaze");
        if (CombatEndRules.IsOutOfFight(gazer))
            return Look.No("the gazer is out of the fight");
        string noGaze = NoGazeReason(gazer, onRecord: asItShows);
        if (noGaze != null)
            return Look.No("the gazer's " + noGaze);
        if (CombatEndRules.IsOutOfFight(looker))
            return Look.No("out of the fight");

        int rangeSquares = Mathf.Max(1, gaze.RangeFeet / 5);
        int distance = gazer.GetMinimumDistanceToTarget(looker, chebyshev: false);
        if (distance > rangeSquares)
            return Look.No("out of range (" + distance + " sq > " + rangeSquares + ")");

        if (looker.GazeStance == GazeStance.Shut)
            return Look.No("eyes shut: no save (MM p.310)");
        if (asItShows ? OtherSenses.LacksSight(looker) : IsSightless(looker))
            return Look.No("immune to gaze attacks: it does not see (MM p.140, p.313)");
        if (IsBlinded(looker, onRecord: asItShows))
            return Look.No("blinded: safe from gaze attacks (MM p.310)");
        if (!SightRules.SeesWithEyes(looker, gazer, ordinaryEyes: asItShows)) // what blindsight perceives has no gaze (DMG p.290)
            return Look.No("cannot see the gazer");
        // A creature that darkness blinds has no gaze (DMG p.302), judged for the pair (DR2): it still has one for a foe it sees.
        if (SightRules.IsHiddenByDarkness(gazer, looker))
            return Look.No("the gazer cannot see it in the dark: it has no gaze (DMG p.302)");
        if (!CreatureLineOfEffect.HasGazeLine(gazer, looker))
            return Look.No("no line of effect");

        return Look.Yes("looking (" + distance + " sq, line of effect)");
    }

    /// <summary>
    /// Whether <paramref name="viewer"/> sees <paramref name="bearer"/> now, and why (batch 16 step 18, DR9: "the mere
    /// sight" of the mummy, MM p.190, uses the looking test of the gaze rule): both in the fight, the bearer within
    /// <paramref name="rangeFeet"/> of the viewer (0: any distance at which it is seen; the 3D creature distance), the
    /// viewer's eyes open (MM p.310's shut eyes), not sightless and not blinded (DMG p.300), perceiving the bearer
    /// with its eyes (<see cref="SightRules.SeesWithEyes"/>) and with line of effect between their spaces. Averted eyes do not
    /// help: the viewer still sees the creature (MM p.310 averts a gaze, not a sight). Pure: rolls nothing.
    /// </summary>
    public static Look SightTest(CharacterController viewer, CharacterController bearer, int rangeFeet)
    {
        if (viewer == null || viewer.Stats == null || bearer == null || bearer.Stats == null)
            return Look.No("no viewer");
        if (viewer == bearer)
            return Look.No("itself");
        if (CombatEndRules.IsOutOfFight(bearer))
            return Look.No("the creature is out of the fight");
        if (CombatEndRules.IsOutOfFight(viewer))
            return Look.No("out of the fight");
        int distance = bearer.GetMinimumDistanceToTarget(viewer, chebyshev: false);
        if (rangeFeet > 0 && distance > Mathf.Max(1, rangeFeet / 5))
            return Look.No("out of range (" + distance + " sq > " + Mathf.Max(1, rangeFeet / 5) + ")");
        if (viewer.GazeStance == GazeStance.Shut)
            return Look.No("eyes shut: it sees nothing (MM p.310)");
        if (IsSightless(viewer))
            return Look.No("it does not see (MM p.140, p.313)");
        if (viewer.HasCondition(CombatConditionType.Blinded))
            return Look.No("blinded (DMG p.300)");
        if (!SightRules.SeesWithEyes(viewer, bearer))
            return Look.No("cannot see the creature");
        if (!CreatureLineOfEffect.HasGazeLine(bearer, viewer))
            return Look.No("no line of effect");
        return Look.Yes("sees it (" + distance + " sq, line of effect)");
    }

    /// <summary>
    /// A creature that cannot meet a gaze at all: one immune to gaze attacks by its entry (CreatureImmunities.immuneToGaze:
    /// the grimlock, MM p.140, and the destrachan, MM p.49), one tagged blind (<see cref="MirrorImageRules.SightlessTag"/>,
    /// the same two, so the two markers cannot drift apart) or an ooze, blind by its type (MM p.313).
    /// </summary>
    public static bool IsSightless(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return false;
        if (c.Stats.Immunities != null && c.Stats.Immunities.immuneToGaze)
            return true;
        if (c.Stats.HasCreatureTag(MirrorImageRules.SightlessTag))
            return true;
        return AuraEffectRules.IsType(c.Stats.CreatureType, "Ooze");
    }

    /// <summary>
    /// Why <paramref name="looker"/>, looking at <paramref name="gazer"/>'s gaze <paramref name="gaze"/>, makes no save
    /// (see the class summary), or null when it saves: its own kind (MM p.310), then the immunities every aura and gaze
    /// share (<see cref="AuraEffectRules.Immunity"/>). Pure.
    /// </summary>
    public static string Immunity(CharacterController looker, CharacterController gazer, AuraAbilityDefinition gaze)
    {
        if (looker == null || looker.Stats == null || gaze == null)
            return "no effect";
        if (gaze.OwnKindImmune && SameKind(looker, gazer))
            return "immune to the gaze of its own kind (MM p.310)";
        return AuraEffectRules.Immunity(looker, gazer, gaze);
    }

    /// <summary>
    /// The gaze saves of <paramref name="looker"/> at the start of its turn, whether or not it can act (MM p.309: each
    /// opponent in range saves at the beginning of its turn; see the class summary): for each gazer among
    /// <paramref name="all"/> that it is looking at and not immune to, a creature averting its eyes (an ally of the gazer,
    /// or one in the <see cref="GazeStance.Averted"/> stance; batch 16 step 13) first rolls its 50% to need no save, then
    /// the creature saves; a failure applies the gaze's effect. A creature whose eyes are shut does not look
    /// (<see cref="LookingTest"/>). The same for every creature, PC or NPC. Returns true when any effect was applied (the
    /// caller refreshes the panels; the turn-skip gate that follows takes the turn of a creature the gaze petrified,
    /// stunned or slew).
    /// </summary>
    public static bool SaveAtTurnStart(CharacterController looker, IList<CharacterController> all, GameManager gm)
    {
        if (looker == null || looker.Stats == null || all == null || gm == null || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
            return false;

        bool affected = false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController gazer = all[i];
            AuraAbilityDefinition gaze = GazeOf(gazer);
            if (gaze == null || gazer == looker)
                continue;
            if (CombatEndRules.IsOutOfFight(looker) || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
                break;
            if (ResolveGazeSave(looker, gazer, gaze, gm, active: false))
                affected = true;
        }
        return affected;
    }

    /// <summary>
    /// One creature's meeting with one gaze (the turn-start save, <see cref="SaveAtTurnStart"/>, or an active gaze,
    /// <see cref="ActiveGaze"/>): the looking test, the immunities, the 20% of a gazer that fog, magical darkness or dim light conceals (DMG p.294; marked
    /// <see cref="SpecialTrace.GazeObscured"/>), the 50% of a creature averting its eyes (an ally of
    /// the gazer, MM p.310; a creature in the Averted stance), the save through the one save roll, the 24-hour ledger
    /// and the effect. Every save is marked (<see cref="SpecialTrace.GazeSave"/>: the gazer, the gaze, the looking test's
    /// result, the looker's side, "active" for an active gaze, its stance, the roll and the result) and logged; an
    /// averted save is marked <see cref="SpecialTrace.GazeAvert"/>. True when the effect was applied.
    /// </summary>
    private static bool ResolveGazeSave(CharacterController looker, CharacterController gazer, AuraAbilityDefinition gaze, GameManager gm, bool active)
    {
        string lookerName = looker.Stats.CharacterName;
        string gazerName = gazer.Stats != null ? gazer.Stats.CharacterName : "a creature";
        Look look = LookingTest(looker, gazer);
        if (!look.Looking)
        {
            Debug.Log($"[Gaze] {lookerName} vs {gazerName}'s {gaze.Name}{(active ? " (active)" : "")}: no save, {look.Reason}");
            if (active)
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(looker, lookerName)} does not meet {PartyLog.Who(gazer, gazerName)}'s {gaze.Name}: {look.Reason}."));
            return false;
        }

        string immune = Immunity(looker, gazer, gaze);
        if (immune != null)
        {
            Debug.Log($"[Gaze] {lookerName} vs {gazerName}'s {gaze.Name}{(active ? " (active)" : "")}: no save, {immune}");
            if (active)
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(looker, lookerName)} is unaffected by {PartyLog.Who(gazer, gazerName)}'s {gaze.Name}{PartyLog.Defense(looker, $": {immune}")}."));
            return false;
        }

        if (gaze.Effect == AuraEffectType.CharmPerson && AuraEffectRules.AlreadyHeldBy(looker, gazer, gaze))
        {
            Debug.Log($"[Gaze] {lookerName} vs {gazerName}'s {gaze.Name}{(active ? " (active)" : "")}: no save, already charmed by it");
            if (active)
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(looker, lookerName)} is already charmed by {PartyLog.Who(gazer, gazerName)}."));
            return false;
        }

        // A gazer seen through fog, in magical darkness or in dim light is met without a save as often as that concealment misses (DMG
        // p.294; batch 17 step 4, CRE-468): a roll of its own, whatever the stance.
        string activeTag = active ? "|active" : string.Empty;
        int obscured = SightRules.ObscuredPercent(looker, gazer, out string obscuredBy);
        if (obscured > 0)
        {
            int d = DiceService.Roll(1, 100, ObscuredDiceContext);
            if (d <= obscured)
            {
                if (ScenarioHooks.Special != null)
                    SpecialTrace.Mark(SpecialTrace.GazeObscured, looker, gazerName + "|" + gaze.Name + "|" + obscuredBy + "|d% " + d + activeTag);
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(looker, lookerName)} does not catch {PartyLog.Who(gazer, gazerName)}'s {gaze.Name} through the {obscuredBy} (d% {d}, {obscured}%): no save{(active ? "" : " this round")}."));
                return false;
            }
        }

        // A creature averting its eyes needs no save 50% of the time, rolled each round: the gazer's allies (MM p.310, DR5)
        // and a creature in the Averted stance (MM p.310; batch 16 step 13).
        bool ally = !TeamUtility.IsEnemy(gazer, looker);
        GazeStance stance = looker.GazeStance;
        bool averted = stance == GazeStance.Averted;
        string avertNote = string.Empty;
        if (ally || averted)
        {
            int d = DiceService.Roll(1, 100, AvertDiceContext);
            if (d <= AllyAvertChancePercent)
            {
                if (ScenarioHooks.Special != null)
                    SpecialTrace.Mark(SpecialTrace.GazeAvert, looker, gazerName + "|" + gaze.Name + "|" + (ally ? "ally" : "averted") + "|d% " + d + activeTag);
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", ally
                    ? $"{PartyLog.Who(looker, lookerName)} keeps its eyes from its ally {PartyLog.Who(gazer, gazerName)}'s {gaze.Name} (d% {d}): no save this round."
                    : $"{PartyLog.Who(looker, lookerName)} averts its eyes from {PartyLog.Who(gazer, gazerName)}'s {gaze.Name} (d% {d}): no save{(active ? "" : " this round")}."));
                return false;
            }
            if (!ally)
                avertNote = $" despite averting its eyes (d% {d})";
        }

        SaveType saveType = AuraEffectRules.SaveTypeOf(gaze);
        CombatConditionType? condition = AuraEffectRules.ConditionFor(gaze.Effect);
        SaveContext ctx = AIService.AuraSaveContext(gaze, condition ?? CombatConditionType.Confused, gazer);
        SaveResult save = SpellSaveResolver.RollSave(looker, saveType, gaze.SaveDC, ctx, SaveDiceContext);
        string roll = $"{save.TypeName}{PartyLog.Save(looker, $"{save.Roll}+{save.Modifier}=", save.Total, save.NaturalSuffix)} vs DC {gaze.SaveDC}{save.NaturalSuffix}";
        if (ScenarioHooks.Special != null)
            SpecialTrace.Mark(SpecialTrace.GazeSave, looker, gazerName + "|" + gaze.Name + "|" + look.Reason
                + (ally ? "|ally, did not avert" : averted ? "|opponent, averted, did not avert" : "|opponent") + activeTag
                + "|stance " + StanceLabel(stance) + "|" + PartyLog.Plain(roll) + "|" + (save.Saved ? "saved" : "failed"));

        if (gaze.ImmuneAfterAnySave || (gaze.GrantsImmunityOnSave && save.Saved))
            AIService.GrantAuraSaveImmunity(looker, gazer, gaze.Name);

        if (save.Saved)
        {
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("👁", $"{PartyLog.Who(looker, lookerName)} meets {PartyLog.Who(gazer, gazerName)}'s {gaze.Name}{avertNote} and resists ({roll})."));
            return false;
        }

        int rounds = AuraEffectRules.RollDurationRounds(gaze, DurationDiceContext);
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("👁", $"{PartyLog.Who(looker, lookerName)} meets {PartyLog.Who(gazer, gazerName)}'s {gaze.Name}{avertNote} and fails its save ({roll})!"));
        string what = gm.ApplyAuraEffect(gazer, looker, gaze, rounds, SourceCategory);
        if (!string.IsNullOrEmpty(what))
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("👁", "  " + what));
        return true;
    }

    // ── The stances (batch 16 step 13, MM p.310, DR5, DC3, DC4) ────────────────────────────────────────────────────

    /// <summary>The catalog variant of the normal stance (the gaze-stance entry's <see cref="ActionContext.Variant"/>).</summary>
    public const string NormalVariant = "normal";

    /// <summary>The catalog variant of averted eyes.</summary>
    public const string AvertedVariant = "averted";

    /// <summary>The catalog variant of shut eyes.</summary>
    public const string ShutVariant = "shut";

    /// <summary>The catalog variant by which a gazer turns its gaze off, its eyes open (DMG p.294; CRE-470).</summary>
    public const string GazeOffVariant = "gaze-off";

    /// <summary>The catalog variant by which a gazer turns its gaze on again.</summary>
    public const string GazeOnVariant = "gaze-on";

    /// <summary>Whether <paramref name="variant"/> turns a gaze off or on, and which.</summary>
    public static bool TryParseGazeSwitch(string variant, out bool off)
    {
        string v = (variant ?? string.Empty).Trim().ToLowerInvariant();
        off = v == GazeOffVariant;
        return off || v == GazeOnVariant;
    }

    /// <summary>
    /// Turns <paramref name="gazer"/>'s gaze off or on (DMG p.294: unless its entry says otherwise, a gazer controls its gaze;
    /// batch 17 step 3, CRE-470): a free choice on its own turn, at once, until changed (GazeStanceActionExecutor, the one
    /// caller). Off, nobody saves against it and it cannot gaze actively; its eyes stay open. Returns the log line, or null
    /// when nothing changed.
    /// </summary>
    public static string SetGazeOff(CharacterController gazer, bool off)
    {
        if (gazer == null || gazer.Stats == null || GazeOf(gazer) == null || gazer.GazeTurnedOff == off)
            return null;
        gazer.GazeTurnedOff = off;
        return $"{PartyLog.Who(gazer)} turns its {GazeOf(gazer).Name} {(off ? "off (DMG p.294): nobody saves against it" : "on again")}.";
    }

    /// <summary>The source name of the blindness that shut eyes impose (DR5: treated as blinded, DMG p.300).</summary>
    public const string ShutEyesSource = "Eyes shut against a gaze";

    /// <summary>The concealment a gazer has against a creature averting its eyes (MM p.310; PHB p.152: 20%).</summary>
    public const int AvertedMissChancePercent = 20;

    /// <summary>The total concealment a gazer has against a creature with its eyes shut (MM p.310; PHB p.152: 50%).</summary>
    public const int ShutMissChancePercent = 50;

    /// <summary>The stance a variant names ("normal", "averted", "shut"), or false for any other text.</summary>
    public static bool TryParseStance(string variant, out GazeStance stance)
    {
        switch ((variant ?? string.Empty).Trim().ToLowerInvariant())
        {
            case NormalVariant: stance = GazeStance.Normal; return true;
            case AvertedVariant: stance = GazeStance.Averted; return true;
            case ShutVariant: stance = GazeStance.Shut; return true;
            default: stance = GazeStance.Normal; return false;
        }
    }

    /// <summary>The variant of <paramref name="stance"/> (the inverse of <see cref="TryParseStance"/>).</summary>
    public static string VariantOf(GazeStance stance)
        => stance == GazeStance.Averted ? AvertedVariant : stance == GazeStance.Shut ? ShutVariant : NormalVariant;

    /// <summary>The stance's words for the log, the trace and the PC panel: "normal", "eyes averted", "eyes shut".</summary>
    public static string StanceLabel(GazeStance stance)
        => stance == GazeStance.Averted ? "eyes averted" : stance == GazeStance.Shut ? "eyes shut" : "normal";

    /// <summary>
    /// Whether <paramref name="c"/> has a gazer in sight (the PC panel shows the stance control then, DC4): a creature in
    /// the fight, not itself, with a gaze, not blinded (it has no gaze then), that its eyes see
    /// (<see cref="SightRules.SeesWithEyes"/>). A gaze that is turned off still counts: nothing shows that it
    /// is. Pure.
    /// </summary>
    public static bool GazerInSight(CharacterController c, IList<CharacterController> all)
    {
        if (c == null || c.Stats == null || all == null)
            return false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController g = all[i];
            if (g == null || g == c || GazeOf(g) == null || CombatEndRules.IsOutOfFight(g) || g.HasCondition(CombatConditionType.Blinded))
                continue;
            if (SightRules.SeesWithEyes(c, g))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The miss chance a gazer has against <paramref name="attacker"/>'s attacks for the attacker's stance (MM p.310:
    /// concealment against a creature averting its eyes, total concealment against one with its eyes shut; DR5: 20% and
    /// 50%, PHB p.152): 0 unless <paramref name="target"/> has a gaze. Read by CharacterController.GetMissChance, so the
    /// attack roll, the concealment text and the AI's values see it alike. Pure.
    /// </summary>
    public static int StanceMissChance(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null || attacker == target || attacker.GazeStance == GazeStance.Normal || GazeOf(target) == null)
            return 0;
        return attacker.GazeStance == GazeStance.Shut ? ShutMissChancePercent : AvertedMissChancePercent;
    }

    /// <summary>
    /// Whether <paramref name="c"/> may choose <paramref name="stance"/> now: not the one it holds, unless a looser one is
    /// chosen and this takes the choice back; not the one already chosen.
    /// </summary>
    public static bool IsStanceChange(CharacterController c, GazeStance stance)
        => c != null && stance != (c.PendingGazeStance ?? c.GazeStance);

    /// <summary>
    /// Chooses <paramref name="c"/>'s stance (GazeStanceActionExecutor, the one caller; delegated RAW reading DR38 of batch 17,
    /// DMG p.294, MM p.309-310; CRE-469): a stricter one than it holds takes effect at once, a looser one waits
    /// (<see cref="CharacterController.PendingGazeStance"/>) until just before the save at its next turn start
    /// (<see cref="ApplyPendingStance"/>), so the stance that met one save holds for the round, attacks of opportunity
    /// included. Choosing the held stance takes a waiting choice back. Returns the log line, or null when nothing changed.
    /// </summary>
    public static string ChooseStance(CharacterController c, GazeStance stance, GameManager gm)
    {
        if (c == null || c.Stats == null || !IsStanceChange(c, stance))
            return null;
        c.PendingGazeStance = null;
        string name = c.Stats.CharacterName;
        if (stance == c.GazeStance)
            return $"{name} keeps its stance: {StanceLabel(stance)}.";
        if (stance > c.GazeStance)
            return SetStance(c, stance, gm);
        c.PendingGazeStance = stance;
        return $"{name} will {(stance == GazeStance.Averted ? "open its eyes and avert them" : "look normally again")} at the start of its next turn; until then: {StanceLabel(c.GazeStance)} (a stance holds for the round, DMG p.294).";
    }

    /// <summary>
    /// Puts the looser stance <paramref name="c"/> chose on an earlier turn into effect, just before its saves at the start of its
    /// turn (GameManager.BeginCombatantTurn, whether or not it can act; DR38). Returns the log line, or null without one.
    /// </summary>
    public static string ApplyPendingStance(CharacterController c, GameManager gm)
    {
        if (c == null || !c.PendingGazeStance.HasValue)
            return null;
        GazeStance stance = c.PendingGazeStance.Value;
        c.PendingGazeStance = null;
        return SetStance(c, stance, gm);
    }

    /// <summary>
    /// Sets <paramref name="c"/>'s stance at once (<see cref="ChooseStance"/> and <see cref="ApplyPendingStance"/>). Shut eyes
    /// treat the creature as blinded (DR5, DMG p.300): the Blinded condition with no end, sourced
    /// <see cref="ShutEyesSource"/>, unless it is blinded already. The stance is the authority for that blindness (batch
    /// 16 step 13 review): another source's blindness takes the place of the shut eyes' for its own rounds, and while the
    /// eyes stay shut a blindness that ends or is cured gives way to the shut eyes' again (ConditionManager; and
    /// <see cref="EnsureShutEyesBlindness"/> at each turn start). Opening them removes that blindness only (another
    /// source's stays with its rounds). A gazer that shuts its eyes veils them (MM p.310): it has no gaze while they are
    /// shut, and it is blinded as any creature with shut eyes (delegated RAW reading 2026-12-03). Returns the log line, or
    /// null when the stance did not change.
    /// </summary>
    public static string SetStance(CharacterController c, GazeStance stance, GameManager gm)
    {
        if (c == null || c.Stats == null)
            return null;
        GazeStance old = c.GazeStance;
        if (old == stance)
            return null;
        c.GazeStance = stance;
        if (stance == GazeStance.Shut)
        {
            EnsureShutEyesBlindness(c, gm);
        }
        else if (old == GazeStance.Shut)
        {
            RemoveShutEyesBlindness(c, gm);
        }
        string name = c.Stats.CharacterName;
        if (stance == GazeStance.Shut && GazeOf(c) != null)
            return $"{name} veils its eyes (MM p.310: its gaze is negated; it is blinded until it opens them).";
        switch (stance)
        {
            case GazeStance.Averted: return $"{name} averts its eyes from gazes (MM p.310: 50% each round to need no save; 20% miss chance on its attacks at a gazer).";
            case GazeStance.Shut: return $"{name} shuts its eyes against gazes (MM p.310: no save; it is blinded until it opens them).";
            default: return $"{name} looks normally again{(old == GazeStance.Shut ? ", opening its eyes" : "")}.";
        }
    }

    /// <summary>
    /// Back to the normal stance with no log (a new encounter or a reused slot; CRE-046): shut eyes open, their blindness
    /// removed, no looser stance waiting, a gaze turned off on again.
    /// </summary>
    public static void ClearStance(CharacterController c, GameManager gm)
    {
        if (c == null)
            return;
        bool wasShut = c.GazeStance == GazeStance.Shut;
        // The stance first, so the condition hook does not put the blindness back (ConditionManager).
        c.GazeStance = GazeStance.Normal;
        c.PendingGazeStance = null;
        c.GazeTurnedOff = false;
        if (wasShut && c.Stats != null)
            RemoveShutEyesBlindness(c, gm);
    }

    /// <summary>
    /// The blindness of shut eyes while <paramref name="c"/>'s stance is Shut (DR5, DMG p.300): applied, with no end and
    /// sourced <see cref="ShutEyesSource"/>, when the creature is not blinded by anything (a blindness from another source
    /// stands in for it while it lasts). Called by <see cref="SetStance"/> and at the start of each turn, before the gaze
    /// saves (GameManager.BeginCombatantTurn), so no cure or expiry leaves a creature with shut eyes that sees. True when
    /// it applied the blindness.
    /// </summary>
    public static bool EnsureShutEyesBlindness(CharacterController c, GameManager gm)
    {
        if (c == null || c.Stats == null || c.GazeStance != GazeStance.Shut || c.Stats.IsDead || c.HasCondition(CombatConditionType.Blinded))
            return false;
        if (gm != null)
            gm.ApplyCondition(c, CombatConditionType.Blinded, -1, c, null, false, false, ShutEyesSource, "Gaze stance");
        else
            c.ApplyCondition(CombatConditionType.Blinded, -1, ShutEyesSource);
        return true;
    }

    private static void RemoveShutEyesBlindness(CharacterController c, GameManager gm)
    {
        List<StatusEffect> conditions = c.Stats != null ? c.Stats.ActiveConditions : null;
        if (conditions == null)
            return;
        bool ours = false;
        for (int i = 0; i < conditions.Count; i++)
        {
            StatusEffect e = conditions[i];
            if (e != null && ConditionRules.Normalize(e.Type) == CombatConditionType.Blinded && e.SourceName == ShutEyesSource)
            {
                ours = true;
                break;
            }
        }
        if (!ours)
            return;
        if (gm != null)
            gm.RemoveCondition(c, CombatConditionType.Blinded);
        else
            c.RemoveCondition(CombatConditionType.Blinded);
    }

    // ── The active gaze (batch 16 step 13, MM p.310, DR5) ──────────────────────────────────────────────────────────

    /// <summary>
    /// Whether <paramref name="gazer"/> may actively gaze at <paramref name="target"/> now, with no dice (the active gaze
    /// executor's target gate; MM p.310: the gazer chooses a target within range): a gazer with a gaze now
    /// (<see cref="NoGazeReason"/>), a living
    /// opponent that it sees (<see cref="CharacterController.CanVisuallyPerceive"/>: it chooses its target, so an
    /// invisible or unseen foe is no choice; batch 16 step 13 review), within the gaze's
    /// range of its space (the 3D creature distance) and in line of effect. Whether the target looks, averts or is immune
    /// is the save's (<see cref="ActiveGaze"/>). Null when allowed, else the reason.
    /// </summary>
    public static string ActiveGazeRefusal(CharacterController gazer, CharacterController target)
    {
        AuraAbilityDefinition gaze = GazeOf(gazer);
        if (gaze == null)
            return "no gaze";
        string noGaze = NoGazeReason(gazer);
        if (noGaze != null)
            return "its " + noGaze;
        if (target == null || target.Stats == null || CombatEndRules.IsOutOfFight(target))
            return "no target in the fight";
        if (target == gazer)
            return "a creature does not gaze at itself";
        if (!TeamUtility.IsEnemy(gazer, target))
            return "an active gaze is aimed at an opponent (MM p.310)";
        if (!gazer.CanVisuallyPerceive(target))
            return "cannot see " + target.Stats.CharacterName + " to choose it (MM p.310)";
        int rangeSquares = Mathf.Max(1, gaze.RangeFeet / 5);
        int distance = gazer.GetMinimumDistanceToTarget(target, chebyshev: false);
        if (distance > rangeSquares)
            return target.Stats.CharacterName + " is beyond the " + gaze.RangeFeet + " ft. of the " + gaze.Name;
        if (!CreatureLineOfEffect.HasGazeLine(gazer, target))
            return "no line of effect to " + target.Stats.CharacterName;
        return null;
    }

    /// <summary>
    /// An active gaze (MM p.310: the gazer chooses a target within range as an attack action; DR5: a standard action that
    /// does not provoke, run by ActiveGazeActionExecutor, which pays the action): the target saves now, besides its save at
    /// its own turn start, and may avoid it as it may any gaze (averted eyes: 50%; shut eyes or blind: no save), through
    /// the same resolution as the turn-start save (<see cref="ResolveGazeSave"/>; marked "active"). True when the effect
    /// was applied.
    /// </summary>
    public static bool ActiveGaze(CharacterController gazer, CharacterController target, GameManager gm)
    {
        AuraAbilityDefinition gaze = GazeOf(gazer);
        if (gaze == null || target == null || target.Stats == null || gm == null || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
            return false;
        string gazerName = gazer.Stats != null ? gazer.Stats.CharacterName : "a creature";
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(gazer, gazerName)} fixes {PartyLog.Who(target)} with its {gaze.Name}!"));
        return ResolveGazeSave(target, gazer, gaze, gm, active: true);
    }
}
