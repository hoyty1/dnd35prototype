// ============================================================================
// SpellDatabase_M.cs — Spells starting with M
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsM()
    {
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGE_ARMOR,
                    Name = "Mage Armor",
                    Description = "+4 armor bonus to AC for 1 hour/level. Doesn't stack with actual armor. Components: V, S, F (cured leather). PHB p.249",
                    SpellLevel = 1, School = "Conjuration",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffACBonus = 4,
                    BuffDurationRounds = -1, // Legacy
                    BuffType = "armor",
                    BuffBonusType = BonusType.Armor,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MAGE_HAND,
                    Name = "Mage Hand",
                    Description = "5-pound telekinesis. Move one nonmagical, unattended object up to 5 lb.",
                    SpellLevel = 0, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 5,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Concentration,
                    DurationValue = 0,
                    DurationScalesWithLevel = false, // PHB p.249: concentration
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Telekinesis not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_MISSILE,
                    Name = "Magic Missile",
                    Description = "1d4+1 force damage per missile, no attack roll. 1 missile, +1 per 2 caster levels above 1st (maximum 5 at 9th). No save; spell resistance applies. PHB p.251",
                    SpellLevel = 1, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    // Medium range (100 ft + 10 ft/level)
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 4, DamageCount = 1, BonusDamage = 1,
                    DamageType = "force",
                    AutoHit = true,
                    MissileCount = 2, // marks a missile spell; a cast counts its missiles by caster level (SpellCaster.MissileCountFor)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MELFS_ACID_ARROW,
                    Name = "Melf's Acid Arrow",
                    Description = "Ranged touch attack deals 2d4 acid immediately, then 2d4 acid each round for 1 + 1/3 caster levels (max 7 rounds total at CL 18). No save, no SR.",
                    SpellLevel = 2,
                    School = "Conjuration (Creation) [Acid]",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Long,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 4,
                    DamageCount = 2,
                    DamageType = "acid",
                    IsTouch = true,
                    IsRangedTouch = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_STONE,
                    Name = "Magic Stone",
                    Description = "Up to 3 pebbles gain +1 enhancement bonus to attack rolls and deal 1d6+1 damage. Used as sling ammunition. Counts as magic weapon. Duration 30 minutes or until discharged. PHB p.251",
                    SpellLevel = 1,
                    School = "Transmutation",
                    // PHB p.251: Clr 1, Drd 1, Earth 1 (SPL-105) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Cleric", 1),
                        new SpellAvailability("Druid", 1)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 300, // Legacy fallback: 30 minutes
                    BuffType = "magic_stone",
                    DurationType = DurationType.Minutes,
                    DurationValue = 30,
                    DurationScalesWithLevel = false,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = false
                });

        // =================================================================
        // Magic Circle against Evil (PHB p.249)
        // Abjuration [Good] — Cleric 3, Paladin 3, Sorcerer/Wizard 3
        // =================================================================
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_CIRCLE_AGAINST_EVIL,
                    Name = "Magic Circle against Evil",
                    Description = "10-ft radius emanation from touched creature wards against evil: +2 deflection AC, +2 resistance saves vs evil creatures; blocks mental control and bodily contact by summoned evil creatures. Duration 10 min/level. PHB p.249",
                    SpellLevel = 3,
                    School = "Abjuration [Good]",
                    ClassList = new[] { "Cleric", "Paladin", "Sorcerer", "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 2,
                    BuffSaveBonus = 2,
                    BuffType = "protection",
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // =================================================================
        // Magic Circle against Good (PHB p.249)
        // Abjuration [Evil] — Cleric 3, Sorcerer/Wizard 3 (NOT Paladin)
        // =================================================================
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_CIRCLE_AGAINST_GOOD,
                    Name = "Magic Circle against Good",
                    Description = "10-ft radius emanation from touched creature wards against good: +2 deflection AC, +2 resistance saves vs good creatures; blocks mental control and bodily contact by summoned good creatures. Duration 10 min/level. PHB p.249",
                    SpellLevel = 3,
                    School = "Abjuration [Evil]",
                    ClassList = new[] { "Cleric", "Sorcerer", "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 2,
                    BuffSaveBonus = 2,
                    BuffType = "protection",
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // =================================================================
        // Magic Circle against Law (PHB p.249)
        // Abjuration [Chaotic] — Cleric 3, Sorcerer/Wizard 3 (NOT Paladin)
        // =================================================================
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_CIRCLE_AGAINST_LAW,
                    Name = "Magic Circle against Law",
                    Description = "10-ft radius emanation from touched creature wards against lawful: +2 deflection AC, +2 resistance saves vs lawful creatures; blocks mental control and bodily contact by summoned lawful creatures. Duration 10 min/level. PHB p.249",
                    SpellLevel = 3,
                    School = "Abjuration [Chaotic]",
                    ClassList = new[] { "Cleric", "Sorcerer", "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 2,
                    BuffSaveBonus = 2,
                    BuffType = "protection",
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // =================================================================
        // Magic Circle against Chaos (PHB p.249)
        // Abjuration [Lawful] — Cleric 3, Paladin 3, Sorcerer/Wizard 3
        // =================================================================
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS,
                    Name = "Magic Circle against Chaos",
                    Description = "10-ft radius emanation from touched creature wards against chaotic: +2 deflection AC, +2 resistance saves vs chaotic creatures; blocks mental control and bodily contact by summoned chaotic creatures. Duration 10 min/level. PHB p.249",
                    SpellLevel = 3,
                    School = "Abjuration [Lawful]",
                    ClassList = new[] { "Cleric", "Paladin", "Sorcerer", "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 2,
                    BuffSaveBonus = 2,
                    BuffType = "protection",
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // MAGIC FANG  (PHB p.250)
        // Transmutation
        // Level: Drd 1, Rgr 1
        // Components: V, S, DF
        // Casting Time: 1 standard action
        // Range: Touch
        // Target: Living creature touched
        // Duration: 1 min./level
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        //
        // Magic fang gives one natural weapon of the subject a +1
        // enhancement bonus on attack and damage rolls. The spell
        // can affect a slam attack, fist, bite, or other natural weapon.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_FANG,
                    Name = "Magic Fang",
                    Description = "Transmutation. One natural weapon gains +1 enhancement bonus on attack and damage rolls. Duration 1 min/level. PHB p.250",
                    SpellLevel = 1,
                    School = "Transmutation",
                    ClassList = new[] { "Druid", "Ranger" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Buff,
                    BuffAttackBonus = 1,
                    BuffDamageBonus = 1,
                    BuffType = "enhancement",
                    BuffBonusType = BonusType.Enhancement,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = false, // Harmless
                    SpellResistanceApplies = false, // Harmless
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_WEAPON,
                    Name = "Magic Weapon",
                    Description = "Weapon touched gains +1 enhancement bonus on attack and damage rolls and counts as magic for bypass. Duration 1 min/level. PHB p.251",
                    SpellLevel = 1, School = "Transmutation",
                    ClassList = new[] { "Wizard", "Sorcerer", "Cleric", "Paladin" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffType = "enhancement",
                    BuffBonusType = BonusType.Enhancement,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless, object), PHB p.251
                    SpellResistanceApplies = true, // PHB p.251
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // MAGIC VESTMENT  (PHB p.251)
        // Transmutation
        // Level: Cleric 3, Strength 3, War 3
        // Components: V, S, DF
        // Casting Time: 1 standard action
        // Range: Touch
        // Target: Armor or shield touched
        // Duration: 1 hour/level
        // Saving Throw: Will negates (harmless, object)
        // Spell Resistance: Yes (harmless, object)
        //
        // You imbue a suit of armor or a shield with an enhancement
        // bonus of +1 per four caster levels (maximum +5 at 20th level).
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MAGIC_VESTMENT,
                    Name = "Magic Vestment",
                    Description = "Armor or shield gains +1 enhancement bonus per 4 caster levels (max +5). Duration 1 hour/level. PHB p.251",
                    SpellLevel = 3,
                    School = "Transmutation",
                    ClassList = new string[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    EffectType = SpellEffectType.Buff,
                    BuffType = "enhancement",
                    BuffBonusType = BonusType.Enhancement,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless, object), PHB p.251
                    SpellResistanceApplies = true, // PHB p.251
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MAKE_WHOLE,
                    Name = "Make Whole",
                    Description = "Repairs an object of up to 10 cu.ft./level. PHB p.252",
                    SpellLevel = 2, School = "Transmutation",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 5,
                    EffectType = SpellEffectType.Healing,
                    HealingResolvedByHandler = true, // no hit points: it repairs an object (PHB p.252; no handler yet)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Object repair not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MENDING,
                    Name = "Mending",
                    Description = "Repairs small breaks or tears in one object of up to 1 lb. PHB p.253",
                    SpellLevel = 0, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 2,
                    EffectType = SpellEffectType.Buff,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MESSAGE,
                    Name = "Message",
                    Description = "Whispered conversation at distance. Range: 100 ft + 10 ft/level.",
                    SpellLevel = 0, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 22,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 10,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true, // PHB p.253: 10 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MINOR_IMAGE,
                    Name = "Minor Image",
                    Description = "As silent image, plus some sound. Concentration + 2 rounds. Will disbelief. PHB p.254",
                    SpellLevel = 2, School = "Illusion",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Long, // as Silent Image, PHB p.254, p.279
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationTailRounds = 2, ConcentrationTailScalesWithLevel = false, // PHB p.254: concentration + 2 rounds (ConcentrationRules.TailRounds)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Illusion mechanics not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MIRROR_IMAGE,
                    Name = "Mirror Image",
                    Description = "1d4 images +1 per three caster levels (max 8) move with you. Each attack or spell against you strikes a random figure; an image is destroyed when an attack hits its AC (10 + size + Dex) or a spell without an attack roll lands on it. Duration 1 min/level.",
                    SpellLevel = 2,
                    School = "Illusion (Figment)",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffType = SpellNames.MIRROR_IMAGE,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.MOUNT,
                    Name = "Mount",
                    Description = "Summons a riding horse for 2 hr/level. PHB p.256",
                    SpellLevel = 1, School = "Conjuration",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 5,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 2,
                    DurationScalesWithLevel = true, // PHB p.256: 2 hours/level
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Mount/summoning not implemented]"
                });

        // ──────────────────────────────────────────────────────────────
        // MASS ENLARGE PERSON  (PHB p.226)
        // Transmutation
        // Level: Sor/Wiz 4
        // Components: V, S, M
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Targets: One humanoid creature/level, no two of which can be
        //          more than 30 ft. apart
        // Duration: 1 min./level (D)
        // Saving Throw: Fortitude negates
        // Spell Resistance: Yes
        //
        // This spell functions like Enlarge Person, except that it
        // affects multiple creatures.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MASS_ENLARGE_PERSON,
                    Name = "Mass Enlarge Person",
                    Description = "As Enlarge Person, but affects one humanoid creature/level (no two more than 30 ft. apart). "
                        + "+2 STR, -2 DEX, -1 size penalty to AC/attack. "
                        + "Duration 1 min/level. Fort negates. SR: Yes. PHB p.226",
                    SpellLevel = 4,
                    School = "Transmutation",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    BuffStatName = "STR",
                    BuffStatBonus = 2,
                    BuffDurationRounds = 10, // Legacy fallback: 1 minute
                    BuffType = "enlarge",
                    BuffBonusType = BonusType.Size,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // MASS REDUCE PERSON  (PHB p.269)
        // Transmutation
        // Level: Sor/Wiz 4
        // Components: V, S, M
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Targets: One humanoid creature/level, no two of which can be
        //          more than 30 ft. apart
        // Duration: 1 min./level (D)
        // Saving Throw: Fortitude negates
        // Spell Resistance: Yes
        //
        // This spell functions like Reduce Person, except that it
        // affects multiple creatures.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MASS_REDUCE_PERSON,
                    Name = "Mass Reduce Person",
                    Description = "As Reduce Person, but affects one humanoid creature/level (no two more than 30 ft. apart). "
                        + "-2 STR, +2 DEX, +1 size bonus to AC/attack. "
                        + "Duration 1 min/level. Fort negates. SR: Yes. PHB p.269",
                    SpellLevel = 4,
                    School = "Transmutation",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    BuffStatName = "DEX",
                    BuffStatBonus = 2,
                    BuffDurationRounds = 10, // Legacy fallback: 1 minute
                    BuffType = "reduce",
                    BuffBonusType = BonusType.Size,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── Mind Fog (PHB p.253) ─────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MIND_FOG,
                    Name = "Mind Fog",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. A Mind Fog produces a bank of thin mist that "
                        + "weakens the mental resistance of those caught in it. Creatures in the Mind Fog take a -10 competence "
                        + "penalty on Wisdom checks and Will saves. The fog is stationary and lasts for 30 minutes. "
                        + "A creature that fails its save is affected even if it leaves the fog. 20-ft-radius spread. "
                        + "Will negates. SR: Yes. PHB p.253",
                    SpellLevel = 5,
                    School = "Enchantment",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 5),
                        new SpellAvailability("Sorcerer", 5),
                        new SpellAvailability("Wizard", 5)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4, // 20-ft radius
                    AreaHeightFeet = 20, // PHB p.253: a spread 20 ft. high (batch 16 step 5)
                    AoERangeSquares = 0,
                    AoEFilter = AoETargetFilter.EnemiesOnly,
                    AreaRadius = 4,
                    EffectType = SpellEffectType.Debuff,
                    IsMindAffecting = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 30,
                    DurationScalesWithLevel = false, // Fixed 30 minutes
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── Mass Suggestion (PHB p.285) ──────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.MASS_SUGGESTION,
                    Name = "Mass Suggestion",
                    Description = "Enchantment (Compulsion) [Mind-Affecting, Language-Dependent]. As Suggestion, except that "
                        + "it can affect more creatures — one subject per caster level, all of which must be within 30 ft "
                        + "of each other. The same suggestion applies to all. Will negates. SR: Yes. "
                        + "Duration 1 hour/level or until completed. PHB p.285",
                    SpellLevel = 6,
                    School = "Enchantment",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 5),
                        new SpellAvailability("Sorcerer", 6),
                        new SpellAvailability("Wizard", 6)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 6, // 30-ft radius (all within 30 ft)
                    AoERangeSquares = 0,
                    AoEFilter = AoETargetFilter.EnemiesOnly,
                    AreaRadius = 6,
                    EffectType = SpellEffectType.Control,
                    IsMindAffecting = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false, // No somatic for Mass Suggestion
                    IsPlaceholder = false
                });

        // Aliases
        RegisterClassSpellAlias("magic_weapon_clr", SpellNames.MAGIC_WEAPON, "Cleric", 1);
        RegisterClassSpellAlias("mending_clr", SpellNames.MENDING, "Cleric", 0);

        // ── Phase 1: Bard/Paladin/Ranger/Druid class assignments ──

        // Mage Hand: Bard 0
        RegisterClassSpellAlias("mage_hand_brd", SpellNames.MAGE_HAND, "Bard", 0);

        // Magic Weapon: Paladin 1
        RegisterClassSpellAlias("magic_weapon_pal", SpellNames.MAGIC_WEAPON, "Paladin", 1);

        // Mending: Bard 0, Druid 0
        RegisterClassSpellAlias("mending_brd", SpellNames.MENDING, "Bard", 0);
        RegisterClassSpellAlias("mending_drd", SpellNames.MENDING, "Druid", 0);

        // Minor Image: Bard 2 (PHB p.254)
        RegisterClassSpellAlias("minor_image_brd", SpellNames.MINOR_IMAGE, "Bard", 2);

        // Mirror Image: Bard 2
        RegisterClassSpellAlias("mirror_image_brd", SpellNames.MIRROR_IMAGE, "Bard", 2);

        // Message: Bard 0
        RegisterClassSpellAlias("message_brd", SpellNames.MESSAGE, "Bard", 0);

        // ── MISLEAD — PHB p.254 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.MISLEAD,
                    Name = "Mislead",
                    Description = "Illusion (Figment/Glamer). Caster becomes invisible (as Greater Invisibility) and an illusory double appears in caster's place. Double moves as caster directs (move action). Duration: 1 round/level (concentration). PHB p.254",
                    SpellLevel = 6, School = "Illusion",
                    // PHB p.255: Brd 5, Luck 6, Sor/Wiz 6, Trickery 6 (SPL-100) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Wizard", 6),
                        new SpellAvailability("Sorcerer", 6),
                        new SpellAvailability("Bard", 5)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Illusion,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = false, // S only
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });


        // Backward-compatibility aliases for consolidated domain spell IDs
        RegisterAlias("domain_magic_stone", SpellNames.MAGIC_STONE);

    }
}
