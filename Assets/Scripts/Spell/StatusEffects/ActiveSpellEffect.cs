using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Represents an active spell effect on a character with duration tracking.
/// Stores the spell data, remaining duration, source caster info, and stat modifications
/// so they can be properly reversed when the effect expires.
///
/// D&D 3.5e Duration Rules:
///   1 round = 6 seconds
///   1 minute = 10 rounds
///   1 hour = 600 rounds
/// </summary>
[System.Serializable]
public class ActiveSpellEffect
{
    /// <summary>The spell that created this effect.</summary>
    public SpellData Spell;

    /// <summary>Convenience accessor: the spell's unique ID (e.g. "magic_missile").</summary>
    public string SpellId => Spell?.SpellId;

    /// <summary>Convenience accessor: the spell's display name (e.g. "Magic Missile").</summary>
    public string SpellName => Spell?.Name;

    /// <summary>Name of the caster who applied this effect.</summary>
    public string CasterName;

    /// <summary>Caster level at the time of casting (used for level-scaled durations).</summary>
    public int CasterLevel;

    /// <summary>
    /// The spell level its cast had, where the class that casts it matters (Continual Flame: Clr 3, Sor/Wiz 2, PHB p.213), as
    /// PersistentAreaEffect.CastSpellLevel is for a zone; 0: not kept, the listed level counts (LightBearers).
    /// </summary>
    public int CastSpellLevel;

    /// <summary>Remaining duration in combat rounds. -1 = permanent/indefinite.</summary>
    public int RemainingRounds;

    /// <summary>
    /// The creature whose initiative count was current when the effect was created (the caster, on its own turn): the
    /// duration ticks at that count (PHB p.138, CMB-006, SPL-032; see <see cref="TurnDurations"/>), the same timing as
    /// the conditions a spell imposes. Null ticks at the round boundary.
    /// </summary>
    [System.NonSerialized] public CharacterController DurationAnchor = TurnDurations.CurrentAnchor;

    /// <summary>The duration type from the spell definition.</summary>
    public DurationType DurationType;

    /// <summary>Name of the affected character (for logging).</summary>
    public string AffectedCharacterName;

    // ========== STORED STAT MODIFICATIONS ==========
    // These track exactly what was applied so we can reverse it on expiration.

    public int AppliedAttackBonus;
    public int AppliedDamageBonus;
    public int AppliedSaveBonus;
    public int AppliedACBonus;         // Spell AC bonus (e.g., Mage Armor)
    public int AppliedShieldBonus;
    public int AppliedDeflectionBonus;
    /// <summary>Enhancement bonus to natural armor (Barkskin, PHB p.203); kept apart from AppliedACBonus, an armor bonus.</summary>
    public int AppliedNaturalArmorEnhancementBonus;
    public int AppliedTempHP;
    public string AppliedStatName;     // e.g., "STR", "DEX"
    public int AppliedStatBonus;
    public string AppliedSecondaryStatName;
    public int AppliedSecondaryStatBonus;
    public string AppliedSkillName;
    public int AppliedSkillBonus;
    public int AppliedSpeedBonusFeet;

    /// <summary>Optional tag for custom spell effects (e.g., "MagicVestment", "HeatMetal").</summary>
    public string CustomTag;

    /// <summary>Temporary size-category shift applied by this effect (e.g., Enlarge +1, Reduce -1).</summary>
    public int AppliedSizeCategoryShift;

    // Damage mitigation buffs
    public int AppliedDamageResistanceAmount;
    public DamageType AppliedDamageResistanceType = DamageType.Untyped;
    public DamageType AppliedDamageImmunityType = DamageType.Untyped;
    public int AppliedDamageReductionAmount;
    public DamageBypassTag AppliedDamageReductionBypass = DamageBypassTag.None;
    public bool AppliedDamageReductionRangedOnly;

    // Protection from alignment conditional metadata (not applied as unconditional stat modifiers).
    public AlignmentProtectionType ProtectionAgainstAlignment = AlignmentProtectionType.None;
    public int ProtectionDeflectionBonus;
    public int ProtectionResistanceBonus;
    public bool ProtectionBlocksMentalControl;
    public bool ProtectionBlocksSummonedContact;

    // Scenario/test hook: persistent grease-on-armor grapple modifiers.
    public int GreasedArmorGrappleResistBonus;
    public int GreasedArmorGrappleEscapeBonus;
    public int GreasedArmorBreakPinBonus;
    public int GreasedArmorResistPinBonus;

    // Concealment / miss chance metadata (D&D 3.5e PHB p.152-153)
    // 20 = concealment, 50 = total concealment.
    public int MissChance;
    public bool IsTotalConcealment;
    public string ConcealmentSource;
    public bool MissChanceAgainstRangedOnly;
    public bool MissChanceAgainstMeleeOnly;

    /// <summary>
    /// Optional runtime reference to the persistent area effect source (used for dynamic concealment rules).
    /// Not serialized.
    /// </summary>
    [System.NonSerialized] public PersistentAreaEffect SourceAreaEffect;

    /// <summary>LEGACY: The bonus type string for backward compatibility.</summary>
    public string BonusTypeLegacy;

    /// <summary>D&D 3.5e bonus type enum for proper stacking rule enforcement.</summary>
    public BonusType BonusTypeEnum;

    /// <summary>Whether this effect has been fully applied to the character's stats.</summary>
    public bool IsApplied;

    public ActiveSpellEffect() { }

    public ActiveSpellEffect(SpellData spell, string casterName, int casterLevel, string affectedName)
    {
        Spell = spell;
        CasterName = casterName;
        CasterLevel = casterLevel;
        AffectedCharacterName = affectedName;
        DurationType = spell.DurationType;
        BonusTypeLegacy = spell.BuffType ?? "";
        BonusTypeEnum = spell.GetEffectiveBonusType();
        RemainingRounds = CalculateDurationRounds(spell, casterLevel);
    }

    /// <summary>
    /// The spell's duration in rounds at this caster level: <see cref="SpellDurationRules.Rounds"/>, the one duration
    /// computation (SPL-002). 0 = instantaneous, -1 = permanent, -2 = concentration.
    /// </summary>
    public static int CalculateDurationRounds(SpellData spell, int casterLevel)
        => SpellDurationRules.Rounds(spell, casterLevel);

    /// <summary>
    /// Tick this effect by 1 round (once per round, at <see cref="DurationAnchor"/>'s initiative count or, without one,
    /// at the round boundary). Returns true if the effect has expired.
    /// Permanent (-1) and Concentration (-2) effects are not ticked.
    /// </summary>
    public bool Tick()
    {
        if (RemainingRounds < 0) return false; // Permanent or concentration
        if (RemainingRounds <= 0) return true;  // Already expired

        RemainingRounds--;
        return RemainingRounds <= 0;
    }

    /// <summary>
    /// Get a display string showing remaining duration in human-readable format.
    /// Converts rounds back to minutes/hours for readability when appropriate.
    /// </summary>
    public string GetDurationDisplayString()
    {
        if (RemainingRounds == -1) return "Permanent";
        if (RemainingRounds == -2) return "Concentration";
        if (RemainingRounds <= 0) return "Expired";

        if (RemainingRounds >= 600)
        {
            int hours = RemainingRounds / 600;
            int remainingMinutes = (RemainingRounds % 600) / 10;
            if (remainingMinutes > 0)
                return $"{hours}h {remainingMinutes}m";
            return $"{hours}h";
        }
        else if (RemainingRounds >= 20) // 2+ minutes, show in minutes
        {
            int minutes = RemainingRounds / 10;
            int remainingRounds = RemainingRounds % 10;
            if (remainingRounds > 0)
                return $"{minutes}m {remainingRounds}rd";
            return $"{minutes}m";
        }
        else
        {
            return $"{RemainingRounds}rd";
        }
    }

    /// <summary>Get a compact display string for UI: "SpellName (duration)"</summary>
    public string GetDisplayString()
    {
        string spellName = Spell != null ? Spell.Name : "Unknown";
        return $"{spellName} ({GetDurationDisplayString()})";
    }

    /// <summary>Get a detailed log string.</summary>
    public string GetDetailedString()
    {
        string spellName = Spell != null ? Spell.Name : "Unknown";
        string mods = "";
        if (AppliedAttackBonus != 0) mods += $" Atk:{AppliedAttackBonus:+#;-#}";
        if (AppliedDamageBonus != 0) mods += $" Dmg:{AppliedDamageBonus:+#;-#}";
        if (AppliedSaveBonus != 0) mods += $" Save:{AppliedSaveBonus:+#;-#}";
        if (AppliedACBonus != 0) mods += $" AC:{AppliedACBonus:+#;-#}";
        if (AppliedShieldBonus != 0) mods += $" Shield:{AppliedShieldBonus:+#;-#}";
        if (AppliedDeflectionBonus != 0) mods += $" Defl:{AppliedDeflectionBonus:+#;-#}";
        if (AppliedNaturalArmorEnhancementBonus != 0) mods += $" NatArmor(enh):{AppliedNaturalArmorEnhancementBonus:+#;-#}";
        if (AppliedTempHP != 0) mods += $" TempHP:{AppliedTempHP}";
        if (!string.IsNullOrEmpty(AppliedStatName)) mods += $" {AppliedStatName}:{AppliedStatBonus:+#;-#}";
        if (!string.IsNullOrEmpty(AppliedSecondaryStatName)) mods += $" {AppliedSecondaryStatName}:{AppliedSecondaryStatBonus:+#;-#}";
        if (!string.IsNullOrEmpty(AppliedSkillName) && AppliedSkillBonus != 0) mods += $" Skill[{AppliedSkillName}]:{AppliedSkillBonus:+#;-#}";
        if (AppliedSpeedBonusFeet != 0) mods += $" Speed:{AppliedSpeedBonusFeet:+#;-#}ft";
        if (AppliedSizeCategoryShift != 0)
        {
            string sign = AppliedSizeCategoryShift > 0 ? "+" : "";
            mods += $" Size:{sign}{AppliedSizeCategoryShift}";
        }
        if (AppliedDamageResistanceAmount > 0 && AppliedDamageResistanceType != DamageType.Untyped)
            mods += $" Resist:{AppliedDamageResistanceAmount} {DamageTextUtils.GetDamageTypeDisplay(AppliedDamageResistanceType)}";
        if (AppliedDamageImmunityType != DamageType.Untyped)
            mods += $" Immune:{DamageTextUtils.GetDamageTypeDisplay(AppliedDamageImmunityType)}";
        if (AppliedDamageReductionAmount > 0)
            mods += $" DR:{AppliedDamageReductionAmount}/{DamageTextUtils.FormatBypassTags(AppliedDamageReductionBypass)}";

        if (ProtectionAgainstAlignment != AlignmentProtectionType.None)
        {
            string align = AlignmentProtectionRules.GetDisplayName(ProtectionAgainstAlignment);
            mods += $" Protect:{align}";
            if (ProtectionDeflectionBonus > 0)
                mods += $" ACvs{align}:{ProtectionDeflectionBonus:+#;-#}";
            if (ProtectionResistanceBonus > 0)
                mods += $" SavesVs{align}:{ProtectionResistanceBonus:+#;-#}";
            if (ProtectionBlocksMentalControl)
                mods += " MindShield";
            if (ProtectionBlocksSummonedContact)
                mods += " SummonBarrier";
        }

        if (GreasedArmorGrappleResistBonus != 0)
            mods += $" GrappleResist:{GreasedArmorGrappleResistBonus:+#;-#}";
        if (GreasedArmorGrappleEscapeBonus != 0)
            mods += $" GrappleEscape:{GreasedArmorGrappleEscapeBonus:+#;-#}";
        if (GreasedArmorBreakPinBonus != 0)
            mods += $" BreakPin:{GreasedArmorBreakPinBonus:+#;-#}";
        if (GreasedArmorResistPinBonus != 0)
            mods += $" ResistPin:{GreasedArmorResistPinBonus:+#;-#}";

        if (MissChance > 0)
        {
            string concealmentKind = IsTotalConcealment ? "Total Concealment" : "Concealment";
            string source = string.IsNullOrWhiteSpace(ConcealmentSource) ? "Unknown" : ConcealmentSource;
            mods += $" {concealmentKind}:{MissChance}%({source})";
            if (MissChanceAgainstRangedOnly)
                mods += " [ranged-only]";
            else if (MissChanceAgainstMeleeOnly)
                mods += " [melee-only]";
        }

        string typeStr = BonusTypeEnum != BonusType.Untyped ? $" ({BonusTypeHelper.GetDisplayName(BonusTypeEnum)})" : "";
        return $"{spellName}{typeStr} [{GetDurationDisplayString()}] from {CasterName}{mods}";
    }
}

/// <summary>
/// Duration type for spells following D&D 3.5e rules.
/// </summary>
public enum DurationType
{
    /// <summary>Spell effect is immediate, no duration tracking needed (e.g., Magic Missile, Cure spells).</summary>
    Instantaneous,

    /// <summary>Duration measured in combat rounds (1 round = 6 seconds).</summary>
    Rounds,

    /// <summary>Duration measured in minutes (1 minute = 10 rounds).</summary>
    Minutes,

    /// <summary>Duration measured in hours (1 hour = 600 rounds).</summary>
    Hours,

    /// <summary>Effect is permanent until dispelled.</summary>
    Permanent,

    /// <summary>Duration measured in days (1 day = 14400 rounds).</summary>
    Days,

    /// <summary>Duration measured in minutes per caster level (DurationValue minutes per level, 1 when unset).</summary>
    MinutesPerLevel,

    /// <summary>Effect lasts while the caster maintains concentration.</summary>
    Concentration
}

public enum AlignmentProtectionType
{
    None = 0,
    Evil,
    Good,
    Law,
    Chaos
}

public struct AlignmentProtectionBenefits
{
    public bool HasMatch;
    public int DeflectionAcBonus;
    public int ResistanceSaveBonus;
    public bool BlocksMentalControl;
    public bool BlocksSummonedContact;
    /// <summary>The ward whose bonuses apply (set only with <see cref="HasMatch"/>).</summary>
    public string SourceSpellName;
    /// <summary>A ward on the creature whatever its alignment (the one that blocks control or contact; batch 15 step 17).</summary>
    public string WardSpellName;
}

public static class AlignmentProtectionRules
{
    /// <summary>
    /// How much the ward's deflection bonus raises the target's AC: only the part above the deflection the target
    /// already has (Ring of Protection or a deflection spell). PHB p.171: bonuses of the same type do not stack;
    /// only the better one applies (ITM-001).
    /// </summary>
    public static int DeflectionAcIncrease(AlignmentProtectionBenefits benefits, CharacterStats target)
        => Mathf.Max(0, benefits.DeflectionAcBonus - (target != null ? target.EffectiveDeflectionBonus : 0));

    /// <summary>
    /// How much the ward's resistance bonus raises the target's save: only the part above the item resistance bonus
    /// it already has (cloak or ring of resistance, CharacterStats.EffectiveResistanceSaveBonus). PHB p.171.
    /// </summary>
    public static int ResistanceSaveIncrease(AlignmentProtectionBenefits benefits, CharacterStats target)
        => Mathf.Max(0, benefits.ResistanceSaveBonus - (target != null ? target.EffectiveResistanceSaveBonus : 0));

    public static bool TryGetProtectionTypeForSpell(string spellId, out AlignmentProtectionType type)
    {
        type = AlignmentProtectionType.None;
        if (string.IsNullOrWhiteSpace(spellId))
            return false;

        switch (spellId)
        {
            case SpellNames.PROTECTION_FROM_EVIL:
            case SpellNames.MAGIC_CIRCLE_AGAINST_EVIL:
                type = AlignmentProtectionType.Evil;
                return true;
            case SpellNames.PROTECTION_FROM_GOOD:
            case SpellNames.MAGIC_CIRCLE_AGAINST_GOOD:
                type = AlignmentProtectionType.Good;
                return true;
            case SpellNames.PROTECTION_FROM_LAW:
            case SpellNames.MAGIC_CIRCLE_AGAINST_LAW:
                type = AlignmentProtectionType.Law;
                return true;
            case SpellNames.PROTECTION_FROM_CHAOS:
            case SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS:
                type = AlignmentProtectionType.Chaos;
                return true;
            // Backward compatibility aliases.
            case "domain_protection_from_good":
                type = AlignmentProtectionType.Good;
                return true;
            case "domain_protection_from_law":
                type = AlignmentProtectionType.Law;
                return true;
            case "domain_protection_from_chaos":
                type = AlignmentProtectionType.Chaos;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Check if a spell is a Magic Circle variant (as opposed to Protection from Alignment).
    /// </summary>
    public static bool IsMagicCircleSpell(string spellId)
    {
        if (string.IsNullOrWhiteSpace(spellId))
            return false;

        switch (spellId)
        {
            case SpellNames.MAGIC_CIRCLE_AGAINST_EVIL:
            case SpellNames.MAGIC_CIRCLE_AGAINST_GOOD:
            case SpellNames.MAGIC_CIRCLE_AGAINST_LAW:
            case SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Check if a spell is a Protection from Alignment variant (not Magic Circle).
    /// </summary>
    public static bool IsProtectionFromAlignmentSpell(string spellId)
    {
        if (string.IsNullOrWhiteSpace(spellId))
            return false;

        switch (spellId)
        {
            case SpellNames.PROTECTION_FROM_EVIL:
            case SpellNames.PROTECTION_FROM_GOOD:
            case SpellNames.PROTECTION_FROM_LAW:
            case SpellNames.PROTECTION_FROM_CHAOS:
            case "domain_protection_from_good":
            case "domain_protection_from_law":
            case "domain_protection_from_chaos":
                return true;
            default:
                return false;
        }
    }

    public static bool Matches(AlignmentProtectionType type, Alignment alignment)
    {
        if (type == AlignmentProtectionType.None)
            return false;

        switch (type)
        {
            case AlignmentProtectionType.Evil:
                return AlignmentHelper.IsEvil(alignment);
            case AlignmentProtectionType.Good:
                return AlignmentHelper.IsGood(alignment);
            case AlignmentProtectionType.Law:
                return AlignmentHelper.IsLawful(alignment);
            case AlignmentProtectionType.Chaos:
                return AlignmentHelper.IsChaotic(alignment);
            default:
                return false;
        }
    }

    public static string GetDisplayName(AlignmentProtectionType type)
    {
        switch (type)
        {
            case AlignmentProtectionType.Evil: return "Evil";
            case AlignmentProtectionType.Good: return "Good";
            case AlignmentProtectionType.Law: return "Law";
            case AlignmentProtectionType.Chaos: return "Chaos";
            default: return "None";
        }
    }

    /// <summary>
    /// The ward's third effect, contact by summoned creatures (PHB p.266): Protection from Evil and Magic Circle against
    /// Evil keep out every summoned creature that is not good (good summoned creatures are immune). The three mirrored
    /// spells name only the summoned creatures of the warded alignment: Protection from Good, Law and Chaos keep out good,
    /// lawful and chaotic summoned creatures (PHB p.266-267), and each Magic Circle keeps out the summoned creatures its
    /// protection spell blocks, its keep-out being "as in the third function" of that spell (PHB p.249-250). Delegated
    /// RAW reading 2026-11-30 (batch 15 step 17, SPL-137): each mirrored entry's own clause names the summoned creatures
    /// it blocks, and nothing in it exempts the opposite alignment.
    /// </summary>
    public static bool BlocksSummonedContactFrom(AlignmentProtectionType ward, Alignment summonedAlignment)
    {
        switch (ward)
        {
            case AlignmentProtectionType.Evil:
                return !AlignmentHelper.IsGood(summonedAlignment);
            case AlignmentProtectionType.Good:
            case AlignmentProtectionType.Law:
            case AlignmentProtectionType.Chaos:
                return Matches(ward, summonedAlignment);
            default:
                return false;
        }
    }

    /// <summary>
    /// True when <paramref name="attacker"/> is a summoned creature and <paramref name="target"/>'s ward keeps out its bodily
    /// contact (PHB p.266 third effect, p.249-250; <see cref="BlocksSummonedContactFrom"/>): the one predicate of the
    /// resolvers' contact checks (CharacterController, SpellCaster) and of the shared attack gate
    /// (AttackLegality.IsSummonBarredAttempt), PC or NPC (batch 15 step 17 review).
    /// </summary>
    public static bool BlocksSummonedContact(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null || attacker == target || attacker.Stats == null || target.Stats == null)
            return false;
        if (GameManager.Instance == null || !GameManager.Instance.IsSummonedCreature(attacker))
            return false;
        return GetBenefitsAgainst(target, attacker.Stats.CharacterAlignment).BlocksSummonedContact;
    }

    /// <summary>The refusal text of <see cref="BlocksSummonedContact(CharacterController, CharacterController)"/>.</summary>
    public static string SummonedContactRefusal(CharacterController attacker, CharacterController target)
    {
        string a = attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "the summoned creature";
        string t = target != null && target.Stats != null ? target.Stats.CharacterName : "the target";
        return $"{t}'s protection barrier keeps out bodily contact by the summoned {a} (PHB p.266)";
    }

    /// <summary>The alignment a ward effect in a StatusEffectManager is against (None for any other effect).</summary>
    public static AlignmentProtectionType WardTypeOf(ActiveSpellEffect effect)
    {
        if (effect == null)
            return AlignmentProtectionType.None;
        AlignmentProtectionType against = effect.ProtectionAgainstAlignment;
        if (against == AlignmentProtectionType.None && effect.Spell != null)
            TryGetProtectionTypeForSpell(effect.Spell.SpellId, out against);
        return against;
    }

    /// <summary>
    /// The ward's three effects for <paramref name="protectedTarget"/> against a source of <paramref name="sourceAlignment"/>
    /// (PHB p.266, p.249-250; batch 15 step 17, SPL-137): every Protection from Evil, Good, Law or Chaos on it and every
    /// Magic Circle whose area covers it.
    /// <list type="bullet">
    /// <item>The +2 deflection and +2 resistance bonuses apply only against a source of the warded alignment
    /// (<see cref="AlignmentProtectionBenefits.HasMatch"/>).</item>
    /// <item>The block on mental control works regardless of alignment (<see cref="AlignmentProtectionBenefits.BlocksMentalControl"/>
    /// is set by any ward; ControlWardRules suppresses the control effect).</item>
    /// <item>The block on contact by a summoned creature follows <see cref="BlocksSummonedContactFrom"/>
    /// (<see cref="AlignmentProtectionBenefits.BlocksSummonedContact"/>, for a summoned source of that alignment).</item>
    /// </list>
    /// Magic Circle does not stack with Protection from Alignment: the better bonus is taken.
    /// </summary>
    public static AlignmentProtectionBenefits GetBenefitsAgainst(CharacterController protectedTarget, Alignment sourceAlignment)
    {
        var benefits = new AlignmentProtectionBenefits();
        if (protectedTarget == null)
            return benefits;

        // ── Direct Protection from Alignment effects on the target (and a Magic Circle cast as an effect on it) ──
        StatusEffectManager statusMgr = protectedTarget.StatusEffectManager;
        if (statusMgr != null && statusMgr.ActiveEffects != null && statusMgr.ActiveEffects.Count > 0)
        {
            for (int i = 0; i < statusMgr.ActiveEffects.Count; i++)
            {
                ActiveSpellEffect effect = statusMgr.ActiveEffects[i];
                AlignmentProtectionType against = WardTypeOf(effect);
                if (against == AlignmentProtectionType.None)
                    continue;

                // The second effect works regardless of alignment (PHB p.266).
                benefits.BlocksMentalControl = true;
                if (BlocksSummonedContactFrom(against, sourceAlignment))
                    benefits.BlocksSummonedContact = true;

                if (!Matches(against, sourceAlignment))
                {
                    if (string.IsNullOrEmpty(benefits.WardSpellName) && effect.Spell != null)
                        benefits.WardSpellName = effect.Spell.Name;
                    continue;
                }

                int deflection = effect.ProtectionDeflectionBonus;
                if (deflection <= 0 && effect.Spell != null)
                    deflection = Mathf.Max(effect.Spell.BuffDeflectionBonus, effect.Spell.BuffACBonus);

                int resistance = effect.ProtectionResistanceBonus;
                if (resistance <= 0 && effect.Spell != null)
                    resistance = effect.Spell.BuffSaveBonus;

                benefits.HasMatch = true;
                benefits.DeflectionAcBonus = Mathf.Max(benefits.DeflectionAcBonus, Mathf.Max(0, deflection));
                benefits.ResistanceSaveBonus = Mathf.Max(benefits.ResistanceSaveBonus, Mathf.Max(0, resistance));

                if (string.IsNullOrEmpty(benefits.SourceSpellName) && effect.Spell != null)
                    benefits.SourceSpellName = effect.Spell.Name;
            }
        }

        // ── Magic Circle area effects (emanation from nearby creatures) ──
        // Magic Circle does NOT stack with Protection from Alignment — take the best.
        if (GameManager.Instance != null)
        {
            AlignmentProtectionBenefits mcBenefits = EffectService.GetMagicCircleBenefitsAgainst(protectedTarget, sourceAlignment);
            benefits.HasMatch = benefits.HasMatch || mcBenefits.HasMatch;
            benefits.DeflectionAcBonus = Mathf.Max(benefits.DeflectionAcBonus, mcBenefits.DeflectionAcBonus);
            benefits.ResistanceSaveBonus = Mathf.Max(benefits.ResistanceSaveBonus, mcBenefits.ResistanceSaveBonus);
            benefits.BlocksMentalControl = benefits.BlocksMentalControl || mcBenefits.BlocksMentalControl;
            benefits.BlocksSummonedContact = benefits.BlocksSummonedContact || mcBenefits.BlocksSummonedContact;

            if (string.IsNullOrEmpty(benefits.SourceSpellName))
                benefits.SourceSpellName = mcBenefits.SourceSpellName;
            if (string.IsNullOrEmpty(benefits.WardSpellName))
                benefits.WardSpellName = mcBenefits.WardSpellName;
        }

        if (string.IsNullOrEmpty(benefits.WardSpellName))
            benefits.WardSpellName = benefits.SourceSpellName;
        return benefits;
    }
}
