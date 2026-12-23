// ============================================================================
// SpellDatabase_D.cs — Spells starting with D
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsD()
    {
        Register(new SpellData
                {
                    SpellId = SpellNames.DANCING_LIGHTS,
                    Name = "Dancing Lights",
                    Description = "Evocation. Creates up to 4 torch-like lights (or 1 glowing humanoid shape). Move lights up to 100 ft/round as a move action. Lights wink out if they exceed range. Duration: 1 minute. PHB p.216",
                    SpellLevel = 0, School = "Evocation",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Utility,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DARKNESS,
                    Name = "Darkness",
                    Description = "Evocation [Darkness]. Creates magical darkness in a 20-ft radius spread. Darkness does not block line of sight, but attacks involving darkness squares have concealment (20% miss chance), even against darkvision. Duration 10 min/level (D). PHB p.216",
                    SpellLevel = 2,
                    School = "Evocation [Darkness]",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard", "Cleric" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Touch,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,
                    AoERangeSquares = 1,
                    AreaRadius = 4,
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    BuffBonusType = BonusType.Concealment,
                    BonusTypeExplicitlySet = true
                });

        // ──────────────────────────────────────────────────────────────
        // DEEPER DARKNESS  (PHB p.217; batch 16 step 8b, the owner's answer to Q3)
        // Evocation [Darkness]; Clr 3 (the Adept's entry comes from AdeptSpellList, DMG p.108); V, M/DF (no somatic
        // component); touch; works as Darkness (PHB p.216) with a 60-ft. radius; one day/level (D); no save, no SR.
        // Its zone is a DeeperDarknessAreaEffect; Daylight and it suppress each other only where they overlap
        // (LightAgainstDarkness, a delegated RAW reading).
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DEEPER_DARKNESS,
                    Name = "Deeper Darkness",
                    Description = "Evocation [Darkness]. As Darkness, but shadowy illumination in a 60-ft. radius: attacks involving its squares have concealment (20% miss chance), even against darkvision. "
                        + "Where it overlaps Daylight, both are suppressed and the light that would otherwise prevail holds. Duration one day/level (D). No save, no SR. PHB p.217",
                    SpellLevel = 3,
                    School = "Evocation [Darkness]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Cleric", 3)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Touch,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 12, // 60-ft radius = 12 squares
                    AoERangeSquares = 1, // touch-placed, as Darkness and Daylight
                    AreaRadius = 12,
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Days,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false, // V, M/DF (PHB p.216-217)
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    BuffBonusType = BonusType.Concealment,
                    BonusTypeExplicitlySet = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DARKVISION,
                    Name = "Darkvision",
                    Description = "See 60 ft in total darkness. Duration 1 hr/level. PHB p.216",
                    SpellLevel = 2, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.216: 1 hour/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Vision/darkness not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DAZE,
                    Name = "Daze",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. One humanoid creature of 4 HD or less is dazed for 1 round. Will negates. SR applies.",
                    SpellLevel = 0, School = "Enchantment",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    // Close range (25 ft + 5 ft/2 levels)
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = false,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = false,
                    BuffDurationRounds = 1,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DAZE_MONSTER,
                    Name = "Daze Monster",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. One living creature of 6 HD or less is dazed for 1 round. Will negates. SR applies. Creatures with 7+ HD are immune. PHB p.217",
                    SpellLevel = 2, School = "Enchantment",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = false,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = false,
                    BuffDurationRounds = 1,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DEATH_KNELL,
                    Name = "Death Knell",
                    Description = "Kills dying creature, caster gains 1d8 temp HP, +2 STR, +1 CL. Touch range. Will negates. PHB p.217",
                    SpellLevel = 2, School = "Necromancy",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 0, DamageCount = 0, BonusDamage = 10, // kills dying creature
                    DamageType = "negative",
                    HasTimedAftereffect = true, // PHB p.217: Instantaneous/10 minutes per HD of subject; Extend doubles the bonus (SpellDurationRules.IsExtendable)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SaveHalves = false,
                    SpellResistanceApplies = true, // PHB p.217
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DEATHWATCH,
                    Name = "Deathwatch",
                    Description = "Reveals how near death subjects within 30 ft are. Duration 10 min/level. PHB p.217",
                    SpellLevel = 1, School = "Necromancy",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true, // PHB p.217: 10 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - HP reveal not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DELAY_POISON,
                    Name = "Delay Poison",
                    Description = "Stops poison from harming subject for 1 hr/level. PHB p.217",
                    SpellLevel = 2, School = "Conjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.217: 1 hour/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Poison mechanics not implemented]"
                });

        // ===== DESECRATE — PHB p.218 =====
        // Evocation [Evil]. Cleric 2. V, S, M (vial of unholy water), DF.
        // Casting Time: 1 standard action. Range: Close (25 ft + 5 ft/2 levels).
        // Area: 20-ft-radius emanation. Duration: 2 hr/level.
        // Undead in area gain +1 profane bonus on attack, damage, and saves.
        // Turning checks in area take -3 profane penalty.
        // Undead created in the area gain +1 HP per HD.
        // If area contains altar/shrine of caster's deity, bonuses double.
        Register(new SpellData
                {
                    SpellId = SpellNames.DESECRATE,
                    Name = "Desecrate",
                    Description = "Fills area with negative energy. Undead gain +1 on attacks, damage, and saves. -3 profane penalty to turning checks. 20-ft radius. 2 hr/level. PHB p.218",
                    SpellLevel = 2,
                    School = "Evocation",
                    ClassList = new string[] { "Cleric" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Close,
                    RangeSquares = 4,
                    AreaRadius = 4,
                    // PHB p.218: Area: 20-ft.-radius emanation, at a point in Close range (batch 11 step 23, SPL-042)
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,
                    AoERangeSquares = 0, // the spell's Close range
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Debuff,
                    BuffDurationRounds = -1, // 2 hr/level, effectively unlimited in combat
                    DurationType = DurationType.Hours,
                    DurationValue = 2,
                    DurationScalesWithLevel = true, // PHB p.218: 2 hours/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        // ===== DETECT CHAOS — PHB p.218 =====
        // Divination. Cleric 1. V, S, DF.
        // Range: 60 ft cone. Duration: Concentration, up to 10 min/level.
        // Detects chaotic creatures, spells, and objects within a 60-ft cone.
        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_CHAOS,
                    Name = "Detect Chaos",
                    Description = "You can sense the presence of chaos. The amount of information revealed depends on how long you study a particular area or subject.\n" +
                        "1st Round: Presence or absence of chaotic auras.\n" +
                        "2nd Round: Number of chaotic auras and the power of the strongest.\n" +
                        "3rd Round: The strength and location of each aura.\n" +
                        "60 ft cone, concentration up to 10 min/level. PHB p.218",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 100, ConcentrationMaxScalesWithLevel = true, // PHB p.218: concentration, up to 10 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ===== DETECT EVIL — PHB p.218 =====
        // Divination. Cleric 1. V, S, DF.
        // Range: 60 ft cone. Duration: Concentration, up to 10 min/level.
        // Detects evil creatures, spells, and objects within a 60-ft cone.
        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_EVIL,
                    Name = "Detect Evil",
                    Description = "You can sense the presence of evil. The amount of information revealed depends on how long you study a particular area or subject.\n" +
                        "1st Round: Presence or absence of evil auras.\n" +
                        "2nd Round: Number of evil auras and the power of the strongest.\n" +
                        "3rd Round: The strength and location of each aura.\n" +
                        "60 ft cone, concentration up to 10 min/level. PHB p.218",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 100, ConcentrationMaxScalesWithLevel = true, // PHB p.218: concentration, up to 10 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ===== DETECT GOOD — PHB p.219 =====
        // Divination. Cleric 1. V, S, DF.
        // Range: 60 ft cone. Duration: Concentration, up to 10 min/level.
        // Detects good creatures, spells, and objects within a 60-ft cone.
        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_GOOD,
                    Name = "Detect Good",
                    Description = "You can sense the presence of good. The amount of information revealed depends on how long you study a particular area or subject.\n" +
                        "1st Round: Presence or absence of good auras.\n" +
                        "2nd Round: Number of good auras and the power of the strongest.\n" +
                        "3rd Round: The strength and location of each aura.\n" +
                        "60 ft cone, concentration up to 10 min/level. PHB p.219",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 100, ConcentrationMaxScalesWithLevel = true, // PHB p.219: concentration, up to 10 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ===== DETECT LAW — PHB p.220 =====
        // Divination. Cleric 1. V, S, DF.
        // Range: 60 ft cone. Duration: Concentration, up to 10 min/level.
        // Detects lawful creatures, spells, and objects within a 60-ft cone.
        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_LAW,
                    Name = "Detect Law",
                    Description = "You can sense the presence of law. The amount of information revealed depends on how long you study a particular area or subject.\n" +
                        "1st Round: Presence or absence of lawful auras.\n" +
                        "2nd Round: Number of lawful auras and the power of the strongest.\n" +
                        "3rd Round: The strength and location of each aura.\n" +
                        "60 ft cone, concentration up to 10 min/level. PHB p.220",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 100, ConcentrationMaxScalesWithLevel = true, // PHB p.219: concentration, up to 10 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_MAGIC,
                    Name = "Detect Magic",
                    Description = "Detects spells and magic items within 60 ft cone. Concentration, up to 1 min/level.",
                    SpellLevel = 0, School = "Divination",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 10, ConcentrationMaxScalesWithLevel = true, // PHB p.219: concentration, up to 1 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Detection mechanics not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_POISON,
                    Name = "Detect Poison",
                    Description = "Detects poison in one creature, one object or a 5-ft cube. PHB p.219",
                    SpellLevel = 0, School = "Divination",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close, // PHB p.219
                    EffectType = SpellEffectType.Buff, // detection
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Poison detection not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_SECRET_DOORS,
                    Name = "Detect Secret Doors",
                    Description = "Reveals secret doors within 60 ft cone.",
                    SpellLevel = 1,
                    School = "Divination",
                    // PHB p.220: Brd 1, Knowledge 1, Sor/Wiz 1 (SPL-105) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 1),
                        new SpellAvailability("Wizard", 1),
                        new SpellAvailability("Sorcerer", 1)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 30,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 10, ConcentrationMaxScalesWithLevel = true, // PHB p.220: concentration, up to 1 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 1,
                    DurationText = "Concentration, up to 1 min./level (D)", // PHB p.220
                    DurationScalesWithLevel = true, // PHB p.220: concentration, up to 1 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Secret door detection not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_THOUGHTS,
                    Name = "Detect Thoughts",
                    Description = "Allows listening to surface thoughts. Concentration, up to 1 min/level. Will negates. PHB p.220",
                    SpellLevel = 2, School = "Divination",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeSquares = 12,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 10, ConcentrationMaxScalesWithLevel = true, // PHB p.220: concentration, up to 1 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    IsMindAffecting = true, // PHB p.220
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Mind reading not implemented]"
                });

        // ===== DETECT UNDEAD — PHB p.220 =====
        // Divination. Cleric 1, Sor/Wiz 1. V, S, M/DF.
        // Range: 60 ft cone. Duration: Concentration, up to 1 min/level.
        // Detects undead creatures within a 60-ft cone.
        Register(new SpellData
                {
                    SpellId = SpellNames.DETECT_UNDEAD,
                    Name = "Detect Undead",
                    Description = "You can detect the aura that surrounds undead creatures. The amount of information revealed depends on how long you study.\n" +
                        "1st Round: Presence or absence of undead auras.\n" +
                        "2nd Round: Number of undead auras and the power of the strongest.\n" +
                        "3rd Round: The strength and location of each aura.\n" +
                        "60 ft cone, concentration up to 1 min/level. PHB p.220",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Cleric", "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationMaxRounds = 10, ConcentrationMaxScalesWithLevel = true, // PHB p.220: concentration, up to 1 min./level (ConcentrationRules.MaxRounds)
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ===== DIMENSIONAL ANCHOR — PHB p.221 =====
        // Abjuration. Cleric 4, Sor/Wiz 4. V, S (no material component).
        // Range: Medium (100 ft + 10 ft/level). Duration: 1 min/level.
        // Ranged touch attack ray. No save. SR: Yes.
        // A green ray springs from your hand. On hit, the target is covered
        // in a shimmering emerald field that completely blocks extradimensional
        // travel (teleport, dimension door, plane shift, etherealness, blink,
        // astral projection, gate, maze, shadow walk, etc.).
        Register(new SpellData
                {
                    SpellId = SpellNames.DIMENSIONAL_ANCHOR,
                    Name = "Dimensional Anchor",
                    Description = "Abjuration. A green ray springs from your outstretched hand. " +
                        "You must make a ranged touch attack to hit the target. Any creature or " +
                        "object struck by the ray is covered with a shimmering emerald field that " +
                        "completely blocks extradimensional travel. Forms of movement barred by " +
                        "dimensional anchor include astral projection, blink, dimension door, " +
                        "ethereal jaunt, etherealness, gate, maze, plane shift, shadow walk, " +
                        "teleport, and similar spell-like or psionic abilities. The spell also " +
                        "prevents the use of a gate or teleportation circle for the duration. " +
                        "Duration 1 min/level. No save. SR applies. PHB p.221",
                    SpellLevel = 4,
                    School = "Abjuration",
                    ClassList = new[] { "Cleric", "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    IsTouch = true,
                    IsRangedTouch = true,
                    EffectType = SpellEffectType.Debuff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DISGUISE_SELF,
                    Name = "Disguise Self",
                    Description = "Illusion (Glamer). Caster appears as a humanoid of the same size category. Grants +10 competence bonus on Disguise checks. Duration 10 min/level (D). PHB p.222",
                    SpellLevel = 1,
                    School = "Illusion",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DISRUPT_UNDEAD,
                    Name = "Disrupt Undead",
                    Description = "You fire a ray of positive energy at one undead creature. Make a ranged touch attack; on a hit it deals 1d6 positive damage. This spell has no effect on living creatures.",
                    SpellLevel = 0, School = "Necromancy",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    IsTouch = true,
                    IsRangedTouch = true,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 1,
                    DamageType = "positive",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DIVINE_FAVOR,
                    Name = "Divine Favor",
                    Description = "+1 luck bonus on attack and weapon damage rolls per 3 caster levels (min +1, max +6). Duration 1 minute. PHB p.224",
                    SpellLevel = 1, School = "Evocation",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffAttackBonus = 1,
                    BuffDamageBonus = 1,
                    BuffDurationRounds = 10,
                    BuffType = "luck",
                    BuffBonusType = BonusType.Luck,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = false, // Fixed 1 minute
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.DOOM,
                    Name = "Doom",
                    Description = "One subject is shaken (–2 on attack, saves, skills, ability checks). Will save negates. 1 min/level. PHB p.225",
                    SpellLevel = 1, School = "Necromancy",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    BuffAttackBonus = -2,
                    BuffSaveBonus = -2,
                    BuffDurationRounds = 30,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.225: 1 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ================================================================
        //  DISPEL MAGIC — Abjuration, 3rd level (PHB p.223)
        // ================================================================
        Register(new SpellData
                {
                    SpellId = SpellNames.DISPEL_MAGIC,
                    Name = "Dispel Magic",
                    Description = "Abjuration. Ends ongoing spells on a creature, as if their durations had run out. " +
                        "Targeted Dispel: a separate dispel check (1d20 + caster level, max +10) vs DC 11 + the spell's caster level " +
                        "for each ongoing spell on the target; each success ends that spell. " +
                        "Auto-succeeds against your own spells. PHB p.223",
                    SpellLevel = 3,
                    School = "Abjuration",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard", "Cleric", "Paladin", "Druid" },
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Cleric", 3),
                        new SpellAvailability("Druid", 4),
                        new SpellAvailability("Paladin", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    // Targeted mode: can target any creature (enemy or ally)
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Debuff,
                    DurationType = DurationType.Instantaneous,
                    DurationValue = 0,
                    DurationScalesWithLevel = false,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // DEEP SLUMBER  (PHB p.217)
        // Enchantment (Compulsion) [Mind-Affecting]
        // Level: Bard 3, Sor/Wiz 3
        // Components: V, S, M (fine sand, rose petals, or a live cricket)
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Area: One or more living creatures within a 10-ft.-radius burst
        // Duration: 1 min./level
        // Saving Throw: Will negates
        // Spell Resistance: Yes
        //
        // As Sleep, except that it affects 10 HD of creatures.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DEEP_SLUMBER,
                    Name = "Deep Slumber",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. As Sleep, except it affects up to 10 HD of creatures (no 4 HD cap). "
                        + "Creatures in the 10-ft radius burst with the lowest HD are affected first. Will negates. SR: Yes. "
                        + "Duration 1 min/level. PHB p.217",
                    SpellLevel = 3,
                    School = "Enchantment",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Close,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 2, // 10-ft radius
                    AoERangeSquares = 0, // use Close range profile
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = false, // compels, grants no ongoing control: no ward against control (PHB p.266; batch 15 step 17)
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 10, // legacy fallback; runtime uses duration system
                    ActionType = SpellActionType.FullRound, // Casting time 1 round (PHB p.174; SPL-162)
                    ProvokesAoO = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // DAYLIGHT  (PHB p.216)
        // Evocation [Light]
        // Level: Bard 3, Cleric 3, Druid 3, Paladin 3, Sor/Wiz 3
        // Components: V, S
        // Casting Time: 1 standard action
        // Range: Touch
        // Target: Object touched
        // Duration: 10 min./level (D)
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Summary: the touched object gives bright light in a 60-ft. radius
        // (and dim light 60 ft. beyond); creatures hurt by bright light are
        // hurt inside it. Where it overlaps magical darkness, both are
        // negated in the shared squares, which keep the light that would
        // otherwise prevail, and both zones stay (LightAgainstDarkness, a
        // delegated RAW reading, batch 16 step 8b). Its counter/dispel use
        // against darkness of its level or lower (the counterspell, or a
        // cast on the darkness's object) is not built (SPL-361, SPL-047).
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DAYLIGHT,
                    Name = "Daylight",
                    Description = "Evocation [Light]. Object touched sheds bright light in a 60-ft radius (12 squares). "
                        + "Where it overlaps magical darkness of 3rd level or lower, neither works in the shared squares (the light that would otherwise prevail holds there) and both zones remain. "
                        + "Duration 10 min/level (D). No save. No SR. PHB p.216",
                    SpellLevel = 3,
                    School = "Evocation [Light]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Cleric", 3),
                        new SpellAvailability("Druid", 3),
                        new SpellAvailability("Paladin", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Touch,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 12, // 60-ft radius = 12 squares
                    AoERangeSquares = 1, // touch-placed
                    AreaRadius = 12,
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    BuffBonusType = BonusType.Untyped,
                    BonusTypeExplicitlySet = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // DISPLACEMENT  (PHB p.222)
        // Illusion (Glamer)
        // Level: Bard 3, Sor/Wiz 3
        // Components: V, M (a small loop of leather)
        // Casting Time: 1 standard action
        // Range: Touch
        // Target: Creature touched
        // Duration: 1 round/level (D)
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        //
        // The subject of this spell appears to be about 2 feet away from
        // its true location. The creature benefits from a 50% miss chance
        // as if it had total concealment. Unlike actual total concealment,
        // displacement does not prevent enemies from targeting the creature
        // normally. True seeing reveals its true location and negates the miss
        // chance.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DISPLACEMENT,
                    Name = "Displacement",
                    Description = "Illusion (Glamer). Subject appears about 2 ft from its true location, gaining a 50% miss chance "
                        + "as if it had total concealment. Does not prevent targeting; True Seeing negates. "
                        + "Duration 1 round/level (D). Will negates (harmless). SR: Yes (harmless). PHB p.222",
                    SpellLevel = 3,
                    School = "Illusion (Glamer)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Buff,
                    BuffBonusType = BonusType.Concealment,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 1, // legacy fallback; runtime uses scaled duration
                    IsDismissible = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // DIMENSION DOOR  (PHB p.221)
        // Conjuration (Teleportation)
        // Level: Bard 4, Sor/Wiz 4
        // Components: V (verbal only — no somatic or material component)
        // Casting Time: 1 standard action
        // Range: Long (400 ft. + 40 ft./level)
        // Target: You and touched objects or other touched willing creatures
        // Duration: Instantaneous
        // Saving Throw: None and Will negates (object)
        // Spell Resistance: No and Yes (object)
        //
        // You instantly transfer yourself from your current location to
        // any other spot within range. You always arrive at exactly the
        // spot desired. After using this spell, you can't take any other
        // actions until your next turn. If you arrive in a place already
        // occupied by a solid body, the spell simply fails.
        //
        // You can bring along objects as long as their weight doesn't exceed
        // your maximum load. You may also bring one additional willing
        // Medium or smaller creature per three caster levels. A Large
        // creature counts as two Medium creatures, etc.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DIMENSION_DOOR,
                    Name = "Dimension Door",
                    Description = "Conjuration (Teleportation). You instantly transfer yourself to any spot within range. "
                        + "You always arrive at exactly the spot desired. If the arrival spot is occupied by a solid body, "
                        + "the spell simply fails. After using dimension door, you can't take any other actions until your next turn. "
                        + "Blocked by Dimensional Anchor and similar effects. "
                        + "No save (willing). No SR (for caster). PHB p.221",
                    SpellLevel = 4,
                    School = "Conjuration (Teleportation)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 4),
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Long,
                    EffectType = SpellEffectType.Buff, // Movement/utility
                    DurationType = DurationType.Instantaneous,
                    DurationValue = 0,
                    DurationScalesWithLevel = false,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false, // V only
                    IsPlaceholder = false
                });

        // ═══════════════════════════════════════════════════════════════
        // Death Ward — PHB p.217
        // School: Necromancy
        // Level: Cleric 4, Druid 5, Paladin 4
        // Range: Touch
        // Duration: 1 min/level
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        // ═══════════════════════════════════════════════════════════════
        Register(new SpellData
                {
                    SpellId = SpellNames.DEATH_WARD,
                    Name = "Death Ward",
                    Description = "Subject gains immunity to death spells, death effects, energy drain, and negative energy effects for 1 min/level. PHB p.217",
                    SpellLevel = 4, School = "Necromancy",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1, // 1 min/level
                    DurationScalesWithLevel = true, // per level (SPL-002: the flag was missing)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless), PHB p.217
                    SpellResistanceApplies = true, // PHB p.217
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ═══════════════════════════════════════════════════════════════
        // Dismissal — PHB p.222
        // School: Abjuration
        // Level: Cleric 4, Sor/Wiz 5
        // Range: Close
        // Target: One extraplanar creature
        // Duration: Instantaneous
        // Saving Throw: Will negates
        // Spell Resistance: Yes
        // ═══════════════════════════════════════════════════════════════
        Register(new SpellData
                {
                    SpellId = SpellNames.DISMISSAL,
                    Name = "Dismissal",
                    Description = "Forces an extraplanar creature back to its home plane. Will save negates. PHB p.222",
                    SpellLevel = 4, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ═══════════════════════════════════════════════════════════════
        // Divine Power — PHB p.224
        // School: Evocation
        // Level: Cleric 4
        // Range: Personal
        // Target: You
        // Duration: 1 round/level
        // ═══════════════════════════════════════════════════════════════
        Register(new SpellData
                {
                    SpellId = SpellNames.DIVINE_POWER,
                    Name = "Divine Power",
                    Description = "Grants +6 enhancement to STR, +1 temp HP/level, BAB = character level for 1 round/level. PHB p.224",
                    SpellLevel = 4, School = "Evocation",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1, // 1 round/level
                    DurationScalesWithLevel = true, // per level (SPL-002: the flag was missing)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // DOMINATE ANIMAL  (PHB p.224)
        // Enchantment (Compulsion) [Mind-Affecting]
        // Level: Animal 3, Druid 3
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Target: One animal
        // Duration: 1 round/level
        // Saving Throw: Will negates
        // Spell Resistance: Yes
        //
        // You can telepathically control the animal's actions.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DOMINATE_ANIMAL,
                    Name = "Dominate Animal",
                    Description = "Telepathic control over one animal. Will negates. 1 round/level. PHB p.224",
                    SpellLevel = 3,
                    School = "Enchantment",
                    ClassList = new string[] { "Druid" }, // PHB p.224: Animal 3, Drd 3; the Animal domain entry comes from DomainDatabase, not the cleric list (SPL-102)
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Debuff,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BlockedByProtectionFromAlignment = true, // ongoing control: a ward suppresses it (PHB p.266; batch 15 step 17)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true
                });

        // ── DOMINATE PERSON (PHB p.224) ──────────────────────────────
        // Enchantment (Compulsion) [Mind-Affecting]
        // Level: Bard 4, Sor/Wiz 5
        // Components: V, S
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Target: One humanoid
        // Duration: 1 day/level
        // Saving Throw: Will negates
        // Spell Resistance: Yes
        //
        // You can control the actions of any humanoid creature through
        // a telepathic link that you establish with the subject's mind.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.DOMINATE_PERSON,
                    Name = "Dominate Person",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. You control the actions of one humanoid creature "
                        + "through a telepathic link. Will negates. Duration 1 day/level. SR: Yes. Components: V, S. PHB p.224",
                    SpellLevel = 5,
                    School = "Enchantment",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 5),
                        new SpellAvailability("Wizard", 5),
                        new SpellAvailability("Bard", 4)
                    },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Control,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Days,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    // Legacy fallback: 1 day/level in rounds (at CL 9 ≈ 9 days = 12960 rounds)
                    BuffDurationRounds = 1440,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // Dominate Person: Bard 4  (Sor/Wiz 5 already in AvailableFor)
        RegisterClassSpellAlias("dominate_person_brd", SpellNames.DOMINATE_PERSON, "Bard", 4);

        // Aliases
        RegisterClassSpellAlias("detect_magic_clr", SpellNames.DETECT_MAGIC_WIZ, "Cleric", 0);
        RegisterClassSpellAlias("detect_poison_clr", SpellNames.DETECT_POISON_WIZ, "Cleric", 0);
        // Druid alias for Dispel Magic at level 4
        RegisterClassSpellAlias("dispel_magic_drd", SpellNames.DISPEL_MAGIC, "Druid", 4);

        // ── Phase 1: Bard/Paladin/Ranger/Druid class assignments ──

        // Daze: Bard 0
        RegisterClassSpellAlias("daze_brd", SpellNames.DAZE, "Bard", 0);

        // Detect Magic: Bard 0, Druid 0
        RegisterClassSpellAlias("detect_magic_brd", SpellNames.DETECT_MAGIC_WIZ, "Bard", 0);
        RegisterClassSpellAlias("detect_magic_drd", SpellNames.DETECT_MAGIC_WIZ, "Druid", 0);

        // Detect Thoughts: Bard 2 (PHB p.220)
        RegisterClassSpellAlias("detect_thoughts_brd", SpellNames.DETECT_THOUGHTS, "Bard", 2);

        // Detect Poison: Druid 0, Paladin 1, Ranger 1
        RegisterClassSpellAlias("detect_poison_drd", SpellNames.DETECT_POISON_WIZ, "Druid", 0);
        RegisterClassSpellAlias("detect_poison_pal", SpellNames.DETECT_POISON_WIZ, "Paladin", 1);
        RegisterClassSpellAlias("detect_poison_rgr", SpellNames.DETECT_POISON_WIZ, "Ranger", 1);

        // Detect Undead: Paladin 1, Ranger 1
        RegisterClassSpellAlias("detect_undead_pal", SpellNames.DETECT_UNDEAD, "Paladin", 1);
        RegisterClassSpellAlias("detect_undead_rgr", SpellNames.DETECT_UNDEAD, "Ranger", 1);

        // Dispel Magic: Bard 3
        RegisterClassSpellAlias("dispel_magic_brd", SpellNames.DISPEL_MAGIC, "Bard", 3);

        // Divine Favor: Paladin 1
        RegisterClassSpellAlias("divine_favor_pal", SpellNames.DIVINE_FAVOR, "Paladin", 1);

        // ── DISINTEGRATE — PHB p.222 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.DISINTEGRATE,
                    Name = "Disintegrate",
                    Description = "Transmutation. Thin green ray that deals 2d6/CL damage (max 40d6). On failed Fort save, creature/object is entirely disintegrated (reduced to fine dust). On successful save, creature takes 5d6 damage instead. Only first creature or object struck. SR: Yes. PHB p.222",
                    SpellLevel = 6, School = "Transmutation",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    IsRangedTouch = true,
                    EffectType = SpellEffectType.Damage,
                    DamageResolvedByHandler = true, // ApplyDisintegrateEffect: 2d6/CL or 5d6 on a save (SPL-037)
                    // No DamageType: the damage has no type and the spell no descriptor (PHB p.222)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SaveHalves = false, // Fort partial: the handler reads the save (5d6 on a save)
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Instantaneous,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });


        // Backward-compatibility aliases for consolidated domain spell IDs
        RegisterAlias("domain_desecrate", SpellNames.DESECRATE);
        RegisterAlias("domain_detect_secret_doors", SpellNames.DETECT_SECRET_DOORS);

        // Backward-compatibility aliases for consolidated _wiz spell IDs
        RegisterAlias("detect_magic_wiz", SpellNames.DETECT_MAGIC);
        RegisterAlias("detect_poison_wiz", SpellNames.DETECT_POISON);

    }
}
