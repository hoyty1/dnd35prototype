// ============================================================================
// SpellDatabase_S.cs — Spells starting with S
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsS()
    {
        Register(new SpellData
                {
                    SpellId = SpellNames.SANCTUARY,
                    Name = "Sanctuary",
                    Description = "Opponents can't attack you unless they make a Will save (DC 10 + spell level + caster's WIS modifier). If subject attacks, spell ends. 1 round/level. PHB p.274",
                    SpellLevel = 1, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    BuffDurationRounds = 3,
                    BuffType = SpellNames.SANCTUARY,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // SCARE  (PHB p.274)
        // Necromancy [Fear, Mind-Affecting]
        // Level: Brd 2, Sor/Wiz 2
        // Components: V, S, M (a bit of bone from an undead skeleton, zombie,
        //   ghoul, ghast, or mummy)
        // Casting Time: 1 standard action
        // Range: Medium (100 ft. + 10 ft./level)
        // Targets: One living creature per three levels, no two of which can
        //   be more than 30 ft. apart
        // Duration: 1 round/level or 1 round; see text
        // Saving Throw: Will partial
        // Spell Resistance: Yes
        //
        // Functions like Cause Fear except it can target multiple creatures.
        // Creatures with 6+ HD are completely immune.
        // Failed save: Frightened for 1 round/level.
        // Successful save: Shaken for 1 round.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SCARE,
                    Name = "Scare",
                    Description = "Necromancy [Fear, Mind-Affecting]. Causes living creatures of less than 6 HD to become frightened (Will partial). Failed save: frightened for 1 round/level (must flee, -2 penalties). Successful save: shaken for 1 round (-2 penalties). Targets 1 creature per 3 caster levels, no two more than 30 ft apart. Creatures with 6+ HD are immune. Components: V, S, M (bone from undead). PHB p.274",
                    SpellLevel = 2, School = "Necromancy",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.SingleEnemy, // Runtime handles multi-target
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 3, // Fallback; actual is caster level rounds
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        // ── Searing Light ──
        // D&D 3.5e PHB p.275: Ranged touch attack. Damage varies by creature type:
        //   Undead: 1d8 per 2 CL (max 5d8)
        //   Constructs/Objects: 1d6 per 2 CL (max 5d6)
        //   Others: 1d8 per 2 CL (max 5d8), but half damage (not half dice)
        // Medium range (100 ft + 10 ft/level). Custom resolution required.
        Register(new SpellData
                {
                    SpellId = SpellNames.SEARING_LIGHT,
                    Name = "Searing Light",
                    Description = "Ranged touch attack deals damage that varies by creature type. Undead: 1d8/2 CL (max 5d8). Constructs: 1d6/2 CL (max 5d6). Others: 1d8/2 CL (max 5d8) half damage. PHB p.275",
                    SpellLevel = 3, School = "Evocation",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    IsTouch = true,
                    IsRangedTouch = true,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 8, DamageCount = 2, // Base 2d8 at CL3, for AI scoring and UI only
                    DamageResolvedByHandler = true, // TryResolveSearingLightSpellEffect deals the damage (SPL-124)
                    DamageType = "divine", // Not fire — positive energy / light
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    DurationType = DurationType.Instantaneous,
                    AllowsSavingThrow = false, // No save, ranged touch only
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SCORCHING_RAY,
                    Name = "Scorching Ray",
                    Description = "Ranged touch attack, 4d6 fire damage per ray. 1 ray at CL3 (2 at CL7, 3 at CL11). PHB p.274",
                    SpellLevel = 2, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    // Close range (25 ft + 5 ft/2 levels)
                    RangeCategory = SpellRangeCategory.Close,
                    IsTouch = true,
                    IsRangedTouch = true,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 4, // 4d6 per ray
                    DamageType = "fire",
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SEE_INVISIBLE,
                    Name = "See Invisible",
                    Description = "Divination. Personal. You can see invisible creatures and objects normally. Negates invisibility miss chance and invisibility AC bonus/Hide bonus against you (but not mundane hiding). Duration 10 min/level, dismissible. Components: V, S, M (talc and powdered silver). PHB p.275",
                    SpellLevel = 2, School = "Divination",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffType = SpellNames.SEE_INVISIBLE,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        // ──────────────────────────────────────────────────────────────
        // SHATTER  (PHB p.278)
        // Evocation [Sonic]
        // Level: Brd 2, Clr 2, Chaos 2, Destruction 2, Sor/Wiz 2
        // Components: V, S, M/DF (a chip of mica)
        // Casting Time: 1 standard action
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Target or Area: 5-ft.-radius spread; or one solid object or
        //   one crystalline creature
        // Duration: Instantaneous
        // Saving Throw: Will negates (object); Will negates (object) or
        //   Fortitude half; see text
        // Spell Resistance: Yes
        //
        // Area mode shatters nonmagical objects of brittle material in a
        // 5-ft. spread (Will negates per object, weight limit 1 lb/level).
        // Single-target mode: against a crystalline creature deals
        // 1d6 sonic damage per caster level (max 10d6), Fortitude half.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SHATTER,
                    Name = "Shatter",
                    Description = "Sonic vibration damages objects or crystalline creatures. "
                        + "Area: shatters nonmagical objects of brittle material in a 5-ft. spread (Will negates per object, weight ≤1 lb/level). "
                        + "Single target: 1d6 sonic damage per caster level (max 10d6) to a crystalline creature (Fortitude half). "
                        + "Components: V, S, M/DF (a chip of mica). PHB p.278",
                    SpellLevel = 2, School = "Evocation [Sonic]",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard", "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    AreaRadius = 1, // 5-ft.-radius spread (area mode)
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 1, // 1d6 per caster level (scaled at cast time, max 10d6)
                    DamageType = "sonic",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude", // Fortitude half vs crystalline creatures
                    SaveHalves = true,
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Instantaneous,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SHIELD,
                    Name = "Shield",
                    Description = "+4 shield bonus to AC, blocks Magic Missile. Duration 1 min/level. PHB p.278",
                    SpellLevel = 1, School = "Abjuration",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffShieldBonus = 4,
                    BuffDurationRounds = 30,
                    BuffType = SpellNames.SHIELD,
                    BuffBonusType = BonusType.Shield,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SHIELD_OF_FAITH,
                    Name = "Shield of Faith",
                    Description = "+2 deflection bonus to AC. Duration 1 min/level. PHB p.278",
                    SpellLevel = 1, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 2,
                    BuffDurationRounds = 30,
                    BuffType = "deflection",
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SHIELD_OTHER,
                    Name = "Shield Other",
                    Description = "+1 deflection AC and +1 resistance on saves. Caster takes half of subject's damage. 1 hr/level. PHB p.278",
                    SpellLevel = 2, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 1,
                    BuffSaveBonus = 1,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.278: 1 hour/level
                    BuffType = SpellNames.SHIELD_OTHER,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SHOCKING_GRASP,
                    Name = "Shocking Grasp",
                    Description = "Touch delivers 1d6/level electricity damage (max 5d6). +3 attack vs metal armor. PHB p.279",
                    SpellLevel = 1, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 1, // 1d6 per caster level, max 5d6 (SpellDiceRules, SPL-005)
                    ScalingDicePerLevels = 1, ScalingDiceMax = 5,
                    DamageType = "electricity",
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SILENCE,
                    Name = "Silence",
                    Description = "Negates sound in 20-ft radius. Prevents spellcasting with verbal components. 1 min./level (D). PHB p.279",
                    SpellLevel = 2, School = "Illusion",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy, // Can target creature or area
                    RangeCategory = SpellRangeCategory.Long,
                    AreaRadius = 4,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // If targeted on a creature
                    BuffDurationRounds = 3, // legacy field only; the duration is the fields below (Extend reads them, SpellDurationRules.IsExtendable)
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // 1 min./level (D), PHB p.279 (owner interpretation 2026-10-11, SPL-003: the owner's PHB line, not the SRD's 1 round/level the code used before)
                    IsDismissible = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SILENT_IMAGE,
                    Name = "Silent Image",
                    Description = "Creates minor illusion of your design. Concentration. Will disbelief. PHB p.279",
                    SpellLevel = 1, School = "Illusion",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Long, // PHB p.279
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Illusion mechanics not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SLEEP,
                    Name = "Sleep",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. A 10-ft radius burst affects 4 HD of creatures, lowest HD first, ties nearest the point of origin first; HD that cannot pay for the next creature are wasted. Will negates. Duration 1 min/level. SR: Yes. Components: V, S, M (sand/rose petals/cricket). PHB p.280",
                    SpellLevel = 1,
                    School = "Enchantment",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 2, // 10-ft radius
                    AoERangeSquares = 0, // use Medium range profile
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
        // SLEET STORM  (PHB p.281)
        // Conjuration (Creation) [Cold]
        // Level: Drd 3, Sor/Wiz 3
        // Components: V, S, M/DF (a pinch of dust and a few drops of water)
        // Casting Time: 1 standard action
        // Range: Long (400 ft. + 40 ft./level)
        // Area: Cylinder (40-ft. radius, 20 ft. high)
        // Duration: 1 round/level
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Driving sleet blocks all sight (including darkvision) within the area.
        // Icy ground requires DC 10 Balance check to move (fail by 5+ = fall prone).
        // Movement at half speed. Concentration DC 5 + spell level to cast.
        // Extinguishes torches and small fires.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SLEET_STORM,
                    Name = "Sleet Storm",
                    Description = "Conjuration (Creation) [Cold]. Driving sleet blocks all sight (including darkvision) within a 40-ft radius cylinder. "
                        + "Icy ground: DC 10 Balance check to move at half speed; fail by 5+ = fall prone. "
                        + "Concentration DC 5 + spell level to cast inside. Extinguishes torches and small fires. "
                        + "No save. No SR. Components: V, S, M/DF (dust and water). PHB p.281",
                    SpellLevel = 3, School = "Conjuration (Creation) [Cold]",
                    ClassList = new[] { "Wizard", "Sorcerer", "Druid" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Long,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 8, // 40-ft radius = 8 squares
                    AreaHeightFeet = 20, // PHB p.280: a cylinder 20 ft. high (batch 16 step 5)
                    AreaIsCylinder = true, // shoots down from its top circle (PHB p.175)
                    AoERangeSquares = 0, // use Long range profile
                    AoEFilter = AoETargetFilter.All,
                    AreaRadius = 8, // 40-ft radius
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SOLID FOG  (PHB p.281)
        // Conjuration (Creation)
        // Level: Sor/Wiz 4
        // Components: V, S, M (a pinch of dried, powdered peas combined
        //             with powdered animal hoof)
        // Casting Time: 1 standard action
        // Range: Medium (100 ft. + 10 ft./level)
        // Effect: Fog spreads in 20-ft. radius, 20 ft. high
        // Duration: 1 min./level
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Functions like Fog Cloud but the vapors are so thick that
        // creatures move at half speed, take –2 on melee attack and
        // damage rolls. Normal ranged weapon attacks are blocked
        // (magic rays still work). Only a severe wind (31+ mph) disperses it, in 1 round.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SOLID_FOG,
                    Name = "Solid Fog",
                    Description = "Conjuration (Creation). Functions like Fog Cloud, but the solid fog is so thick that "
                        + "any creature attempting to move through it progresses at a speed of 5 feet, whatever its own, takes no 5-foot step, and takes a -2 penalty on "
                        + "all melee attack and melee damage rolls. The vapors prevent effective ranged weapon attacks "
                        + "(except for magic rays and the like). Only a severe wind (31+ mph) disperses the fog, in 1 round. "
                        + "Duration 1 min./level. No save. No SR. Components: V, S, M (dried peas + powdered animal hoof). PHB p.281",
                    SpellLevel = 4, School = "Conjuration (Creation)",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4, // 20-ft radius = 4 squares
                    AreaHeightFeet = 20, // PHB p.281: a spread 20 ft. high (batch 16 step 5)
                    AoERangeSquares = 0, // use Medium range profile
                    AoEFilter = AoETargetFilter.All,
                    AreaRadius = 4, // 20-ft radius
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SLOW  (PHB p.280)
        // Transmutation
        // Level: Brd 3, Sor/Wiz 3
        // Components: V, S, M (a drop of molasses)
        // Casting Time: 1 standard action
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Targets: One creature/level, no two of which can be more than
        //          30 ft. apart
        // Duration: 1 round/level
        // Saving Throw: Will negates
        // Spell Resistance: Yes
        //
        // An affected creature moves and attacks at a drastically
        // slowed rate. A slowed creature can take only a single move
        // action or standard action each turn, but not both (nor may
        // it take full-round actions). Additionally, it takes a -1
        // penalty on attack rolls, AC, and Reflex saves. A slowed
        // creature moves at half its normal speed (round down to the
        // next 5-foot increment), which affects the creature's jumping
        // distance as normal for decreased speed.
        // Multiple slow effects don't stack. Slow counters and dispels
        // haste.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SLOW,
                    Name = "Slow",
                    Description = "Transmutation. Affected creature moves and attacks at a drastically slowed rate. "
                        + "Can only take a single move action or standard action each turn (no full-round actions). "
                        + "-1 penalty on attack rolls, AC, and Reflex saves. "
                        + "Movement speed halved (round down to nearest 5 ft). "
                        + "Slow counters and dispels Haste. "
                        + "Duration 1 round/level. Will negates. SR: Yes. Components: V, S, M (drop of molasses). PHB p.280",
                    SpellLevel = 3,
                    School = "Transmutation",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // STINKING CLOUD  (PHB p.284)
        // Conjuration (Creation)
        // Level: Sor/Wiz 3
        // Components: V, S, M (a rotten egg or several skunk cabbage leaves)
        // Casting Time: 1 standard action
        // Range: Medium (100 ft. + 10 ft./level)
        // Effect: Cloud spreads in 20-ft. radius, 20 ft. high
        // Duration: 1 round/level
        // Saving Throw: Fortitude negates; see text
        // Spell Resistance: No
        //
        // Creates bank of fog. Living creatures in cloud must Fort save each round
        // or become nauseated (can only take move action). Nausea persists 1d4+1
        // rounds after leaving cloud. Immune: undead, constructs, no breathe, poison immune.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.STINKING_CLOUD,
                    Name = "Stinking Cloud",
                    Description = "Conjuration (Creation). Creates a 20-ft radius bank of nauseating fog. "
                        + "Living creatures must Fort save each round or become nauseated (can only take move action). "
                        + "Nausea persists 1d4+1 rounds after leaving. Immune: undead, constructs, non-breathers, poison immune. "
                        + "Vision blocked like Fog Cloud. Components: V, S, M (rotten egg or skunk cabbage). PHB p.284",
                    SpellLevel = 3, School = "Conjuration (Creation)",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4, // 20-ft radius = 4 squares
                    AreaHeightFeet = 20, // PHB p.284: a spread 20 ft. high, as fog cloud (batch 16 step 5)
                    AoERangeSquares = 0, // use Medium range profile
                    AoEFilter = AoETargetFilter.All,
                    AreaRadius = 4, // 20-ft radius
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SpellResistanceApplies = false,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SUGGESTION  (PHB p.285; batch 16 step 8c, SPL-346)
        // Enchantment (Compulsion) [Language-Dependent, Mind-Affecting] (the descriptors: SpellDatabase.AssignDescriptors)
        // Level: Brd 2, Sor/Wiz 3
        // Components: V, M (no somatic component)
        // Casting Time: 1 standard action
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Target: One living creature (GameManager.IsValidTargetForSpell)
        // Duration: 1 hour/level or until completed
        // Saving Throw: Will negates; Spell Resistance: Yes
        //
        // The subject follows one reasonable course of activity. The game models one course, the PHB's own example in a
        // fight: stop fighting and go elsewhere (SuggestedCourse.LeaveTheFight; the other courses are SPL-139's owner
        // question). Not a control a ward suppresses: it gives the caster no ongoing control (PHB p.266; the 2026-10-14
        // reading of CORE-038). The handler is GameManager.TryResolveSuggestionSpellEffect.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SUGGESTION,
                    Name = "Suggestion",
                    Description = "Enchantment (Compulsion) [Language-Dependent, Mind-Affecting]. One living creature follows a "
                        + "reasonable course of activity you suggest: it stops fighting, moves away from you and takes no hostile "
                        + "action. No effect on a creature that cannot understand you (Int 2 or less, deafened or silenced). "
                        + "Will negates. SR: Yes. Duration 1 hour/level or until completed. V, M. PHB p.285",
                    SpellLevel = 3,
                    School = "Enchantment",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 2),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Control,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = false,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false, // PHB p.285: V, M
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SOFTEN EARTH AND STONE  (PHB p.280)
        // Transmutation [Earth]
        // Level: Druid 2, Earth 2
        // Casting Time: 1 standard action
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Area: 10-ft. square/level; see text
        // Duration: Instantaneous
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Turns natural stone or earth to difficult terrain (mud/sand).
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SOFTEN_EARTH,
                    Name = "Soften Earth and Stone",
                    Description = "Turns earth/stone into mud/sand creating difficult terrain. 10-ft square/level. Instantaneous. PHB p.280",
                    SpellLevel = 2,
                    School = "Transmutation",
                    // PHB p.280: Drd 2, Earth 2 (SPL-105) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 2)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Close,
                    AreaRadius = 3,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 3,
                    AreaOnGround = true, // PHB p.280: the ground softens (DR12, batch 16 step 5)
                    EffectType = SpellEffectType.Debuff,
                    DurationType = DurationType.Instantaneous,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SOUND_BURST,
                    Name = "Sound Burst",
                    Description = "Deals 1d8 sonic damage in 10-ft radius. Fortitude save or stunned for 1 round. PHB p.281",
                    SpellLevel = 2, School = "Evocation",
                    ClassList = new[] { "Cleric" },
                    // PHB p.281: Area: 10-ft.-radius spread, at a point in Close range; every creature in it (batch 11 step 23,
                    // SPL-046; a spread is placed as a burst here, the grid has no spread around corners yet)
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Close,
                    AreaRadius = 2,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 2,
                    AoERangeSquares = 0, // the spell's Close range
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 8, DamageCount = 1,
                    DamageType = "sonic",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SaveHalves = false, // Fortitude partial: the save avoids the stun only
                    DamageUnaffectedBySave = true, // PHB p.281: the 1d8 always lands (SPL-142)
                    SpellResistanceApplies = true, // PHB p.281: Spell Resistance: Yes (SPL-142)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // SPECTRAL HAND  (PHB p.282)
        // Necromancy
        // Level: Sor/Wiz 2
        // Components: V, S
        // Casting Time: 1 standard action
        // Range: Medium (100 ft. + 10 ft./level)
        // Effect: One spectral hand
        // Duration: 1 min./level (D)
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Creates ghostly hand from caster's life force. Caster loses 1d4 HP
        // (returned when spell ends, NOT if hand is destroyed). Hand delivers
        // touch spells of 4th level or lower at range with +2 melee touch attack.
        // Hand AC: 22 + Int modifier. Incorporeal. Improved Evasion. Cannot flank.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SPECTRAL_HAND,
                    Name = "Spectral Hand",
                    Description = "Necromancy. Creates a ghostly glowing hand from your life force. "
                        + "You lose 1d4 HP (regained when spell ends, but NOT if hand is destroyed). "
                        + "Hand delivers touch spells of 4th level or lower at medium range. "
                        + "+2 bonus on melee touch attack rolls via hand. "
                        + "Hand HP: 1-4 (equal to HP lost). Hand AC: 22 + Int mod. "
                        + "Incorporeal, improved evasion, uses caster's saves. Cannot flank. "
                        + "Components: V, S. PHB p.282",
                    SpellLevel = 2, School = "Necromancy",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Buff,
                    BuffType = SpellNames.SPECTRAL_HAND,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SPIDER_CLIMB,
                    Name = "Spider Climb",
                    Description = "Grants ability to walk on walls and ceilings. Speed 20 ft. Duration 10 min/level. PHB p.283",
                    SpellLevel = 2, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true, // PHB p.283: 10 min./level
                    BuffType = SpellNames.SPIDER_CLIMB,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Wall climbing not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SPIRITUAL_WEAPON,
                    Name = "Spiritual Weapon",
                    Description = "Magic weapon attacks on its own. 1d8 + 1/3CL force damage. Lasts 1 round/level. PHB p.283",
                    SpellLevel = 2, School = "Evocation",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 8, DamageCount = 1, BonusDamage = 1,
                    DamageType = "force",
                    DamageResolvedByHandler = true, // TryResolveSpiritualWeaponSpellEffect rolls the weapon's attack and damage (SPL-124)
                    AutoHit = false, // Uses caster's BAB + WIS mod for attack
                    BuffDurationRounds = 3,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.283: 1 round/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true // the casting provokes; the weapon's own attacks do not
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.STONE_TO_FLESH,
                    Name = "Stone to Flesh",
                    Description = "Restores petrified creature to normal flesh. PHB p.285",
                    SpellLevel = 6, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Healing,
                    HealingResolvedByHandler = true, // no hit points: the ApplySpellBuff branch ends the petrification (SPL-037)
                    SpellResistanceApplies = true, // PHB p.285
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.STATUS,
                    Name = "Status",
                    Description = "Monitors condition and position of allies. Duration 1 hr/level. PHB p.284",
                    SpellLevel = 2, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.284: 1 hour/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Ally monitoring not implemented]"
                });

        // ──────────────────────────────────────────────────────────────
        // SUMMON MONSTER I  (PHB p.285-286)
        // Conjuration (Summoning) [see text]
        // Level: Brd 1, Clr 1, Sor/Wiz 1
        // Components: V, S, F/DF (a tiny bag and a small candle)
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Effect: One summoned creature
        // Duration: 1 round/level (D)
        // Saving Throw: None
        // Spell Resistance: No
        // Batch 15 step 5 (SPL-021): summoning has worked since the cast core's Summon resolve (batch 11 step 10), so the
        // stale placeholder flag is gone; the range is Close, not a fixed 5 squares, and the Bard entry is added.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_MONSTER_1,
                    Name = "Summon Monster I",
                    Description = "Conjuration (Summoning). Summons an extraplanar creature from the Summon Monster I list to fight for you. "
                        + "Duration 1 round/level (D). Components: V, S, F/DF. PHB p.285",
                    SpellLevel = 1,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 1),
                        new SpellAvailability("Cleric", 1),
                        new SpellAvailability("Sorcerer", 1),
                        new SpellAvailability("Wizard", 1)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 3,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.285: 1 round/level
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SUMMON MONSTER II  (PHB p.286)
        // Conjuration (Summoning) [see text for summon monster I]
        // Level: Brd 2, Clr 2, Sor/Wiz 2
        // As summon monster I: Close range, 1 round/level (D); one creature from the 2nd-level list, or 1d3 from the
        // 1st-level list. Batch 15 step 5 (SPL-021): unflagged, Close range, the Bard entry added.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_MONSTER_2,
                    Name = "Summon Monster II",
                    Description = "Conjuration (Summoning). Summons an extraplanar creature to fight for you. "
                        + "Choose from the Summon Monster II list, or 1d3 from the SM I list. "
                        + "Duration 1 round/level (D). Components: V, S, F/DF. PHB p.286",
                    SpellLevel = 2,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 2),
                        new SpellAvailability("Cleric", 2),
                        new SpellAvailability("Sorcerer", 2),
                        new SpellAvailability("Wizard", 2)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 3,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.286: 1 round/level
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SUMMON MONSTER III  (PHB p.286)
        // Conjuration (Summoning) [see text]
        // Level: Brd 3, Clr 3, Sor/Wiz 3
        // Components: V, S, F/DF (a tiny bag and a small candle)
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Effect: One or more summoned creatures, no two of which can
        //         be more than 30 ft. apart
        // Duration: 1 round/level (D)
        // Saving Throw: None
        // Spell Resistance: No
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_MONSTER_3,
                    Name = "Summon Monster III",
                    Description = "Conjuration (Summoning). Summons an extraplanar creature to fight for you. "
                        + "Choose from the Summon Monster III list, or 1d3 from the SM II list, or 1d4+1 from the SM I list. "
                        + "Duration 1 round/level (D). Components: V, S, F/DF. PHB p.286",
                    SpellLevel = 3,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3), // SPL-266, batch 15 step 5
                        new SpellAvailability("Cleric", 3),
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 3,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SUMMON MONSTER IV  (PHB p.286)
        // Conjuration (Summoning) [see text]
        // Level: Brd 4, Clr 4, Sor/Wiz 4
        // Components: V, S, F/DF (a tiny bag and a small candle)
        // Casting Time: 1 round
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Effect: One or more summoned creatures, no two of which can
        //         be more than 30 ft. apart
        // Duration: 1 round/level (D)
        // Saving Throw: None
        // Spell Resistance: No
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_MONSTER_4,
                    Name = "Summon Monster IV",
                    Description = "Conjuration (Summoning). Summons an extraplanar creature to fight for you. "
                        + "Choose from the Summon Monster IV list, or 1d3 from the SM III list, or 1d4+1 from the SM II/I lists. "
                        + "Creatures include Lantern Archon, Celestial animals, all 10 Mephit types, Fiendish beasts, Yeth Hound, and Howler. "
                        + "Duration 1 round/level (D). Components: V, S, F/DF. PHB p.286",
                    SpellLevel = 4,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 4), // SPL-267, batch 15 step 5
                        new SpellAvailability("Cleric", 4),
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 3,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_SWARM,
                    Name = "Summon Swarm",
                    Description = "You summon a swarm of bats, rats, or spiders (your choice). The swarm is uncontrolled and attacks the nearest living creature, friend or foe. Duration: concentration + 2 rounds.",
                    SpellLevel = 2,
                    School = "Conjuration (Summoning)",
                    ClassList = new[] { "Wizard", "Sorcerer", "Druid", "Bard" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Concentration,
                    ConcentrationTailRounds = 2, ConcentrationTailScalesWithLevel = false, // PHB p.289: concentration + 2 rounds (ConcentrationRules.TailRounds)
                    DurationValue = 1,
                    DurationScalesWithLevel = false,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    AllowsSavingThrow = false,
                    SavingThrowType = "None",
                    SpellResistanceApplies = false,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ═══════════════════════════════════════════════════════════════
        // SUMMON NATURE'S ALLY I–IV  (PHB p.288-289)
        // Conjuration (Summoning)
        // Druid 1–4, Ranger 1
        // Casting Time: 1 full round
        // Range: Close
        // Duration: 1 round/level (D)
        //
        // Summons a natural creature (animal, vermin, or at higher levels
        // fey/elemental) that fights for the caster. Uses the same
        // summoning infrastructure as Summon Monster but draws from the
        // Nature's Ally creature tables instead. No alignment restrictions.
        // ═══════════════════════════════════════════════════════════════

        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_NATURES_ALLY_1,
                    Name = "Summon Nature's Ally I",
                    Description = "Conjuration (Summoning). Summons a natural creature to fight for you. "
                        + "Duration 1 round/level (D). Components: V, S, DF. PHB p.288",
                    SpellLevel = 1,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 1),
                        new SpellAvailability("Ranger", 1)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Summon,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true, // PHB p.288: 1 round/level (D)
                    BuffDurationRounds = 5,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_NATURES_ALLY_2,
                    Name = "Summon Nature's Ally II",
                    Description = "Conjuration (Summoning). Summons a natural creature to fight for you. "
                        + "Choose from SNA II list, or 1d3 from SNA I list. Duration 1 round/level (D). PHB p.289",
                    SpellLevel = 2,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 2)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Summon,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true, // PHB p.288: 1 round/level (D)
                    BuffDurationRounds = 5,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_NATURES_ALLY_3,
                    Name = "Summon Nature's Ally III",
                    Description = "Conjuration (Summoning). Summons a natural creature to fight for you. "
                        + "Choose from SNA III list, or 1d3 from SNA II, or 1d4+1 from SNA I. Duration 1 round/level (D). PHB p.289",
                    SpellLevel = 3,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 3)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Summon,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true, // PHB p.288: 1 round/level (D)
                    BuffDurationRounds = 5,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.SUMMON_NATURES_ALLY_4,
                    Name = "Summon Nature's Ally IV",
                    Description = "Conjuration (Summoning). Summons a natural creature to fight for you. "
                        + "Choose from SNA IV list, or 1d3 from SNA III, or 1d4+1 from SNA II/I. Duration 1 round/level (D). PHB p.289",
                    SpellLevel = 4,
                    School = "Conjuration (Summoning)",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 4)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Summon,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true, // PHB p.288: 1 round/level (D)
                    BuffDurationRounds = 5,
                    ActionType = SpellActionType.FullRound,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // Summon Nature's Ally class aliases
        RegisterClassSpellAlias("summon_natures_ally_1_drd", SpellNames.SUMMON_NATURES_ALLY_1, "Druid", 1);
        RegisterClassSpellAlias("summon_natures_ally_1_rgr", SpellNames.SUMMON_NATURES_ALLY_1, "Ranger", 1);
        RegisterClassSpellAlias("summon_natures_ally_2_drd", SpellNames.SUMMON_NATURES_ALLY_2, "Druid", 2);
        RegisterClassSpellAlias("summon_natures_ally_3_drd", SpellNames.SUMMON_NATURES_ALLY_3, "Druid", 3);
        RegisterClassSpellAlias("summon_natures_ally_4_drd", SpellNames.SUMMON_NATURES_ALLY_4, "Druid", 4);

        // ──────────────────────────────────────────────────────────────
        // SHOUT  (PHB p.275)
        // Evocation [Sonic]
        // Level: Brd 4, Sor/Wiz 4
        // Components: V
        // Casting Time: 1 standard action
        // Range: 30 ft.
        // Area: Cone-shaped burst
        // Duration: Instantaneous
        // Saving Throw: Fortitude partial (see text)
        // Spell Resistance: Yes
        //
        // You emit an ear-splitting yell that deafens and damages creatures
        // in its path. Any creature within the area is deafened for 2d6
        // rounds and takes 5d6 points of sonic damage. A successful save
        // negates the deafness and reduces the damage by half.
        // Any exposed brittle or crystalline object or crystalline creature
        // takes 1d6 points of sonic damage per caster level (max 15d6).
        // An affected creature is allowed a Fortitude save to reduce damage
        // by half. Creatures holding such objects can negate damage by
        // making a Reflex save.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SHOUT,
                    Name = "Shout",
                    Description = "Evocation [Sonic]. You emit an ear-splitting yell in a 30-ft cone. 5d6 sonic damage (Fortitude half). Failed save: deafened for 2d6 rounds. SR: Yes. PHB p.275",
                    SpellLevel = 4,
                    School = "Evocation [Sonic]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 4),
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeSquares = 6, // 30 ft = 6 squares
                    AoEShapeType = AoEShape.Cone,
                    AoESizeSquares = 6, // 30-ft cone
                    AoERangeSquares = 0, // originates from caster
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6,
                    DamageCount = 5, // 5d6 sonic
                    DamageType = "sonic",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SaveHalves = true,
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Instantaneous,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = false,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // SPIKE STONES  (PHB p.283)
        // Transmutation [Earth]
        // Level: Druid 4, Earth 4
        // Casting Time: 1 standard action
        // Range: Medium (100 ft. + 10 ft./level)
        // Area: One 20-ft. square/level
        // Duration: 1 hour/level (D)
        // Saving Throw: Reflex partial
        // Spell Resistance: Yes
        //
        // Rocky ground, stone floors, or similar surfaces shape themselves
        // into sharp spikes. 1d8 damage per 5 ft of movement through area.
        // Reflex DC 15 for half damage. Slows movement to half speed.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SPIKE_STONES,
                    Name = "Spike Stones",
                    Description = "Rocky terrain sprouts spikes: 1d8 damage per 5 ft moved, Reflex DC 15 half. Half speed. 1 hour/level. PHB p.283",
                    SpellLevel = 4,
                    School = "Transmutation",
                    ClassList = new string[] { "Druid" }, // PHB p.283: Drd 4, Earth 4; the Earth domain entry comes from DomainDatabase (SPL-102)
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AreaRadius = 4,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,
                    AreaOnGround = true, // PHB p.283: spikes in the rock (DR12, batch 16 step 5)
                    EffectType = SpellEffectType.Damage,
                    DamageType = "piercing",
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Reflex",
                    SpellResistanceApplies = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // STONESKIN  (PHB p.285)
        // Abjuration
        // Level: Drd 5, Sor/Wiz 4, Earth 6, Strength 6
        // Components: V, S, M (granite and 250 gp worth of diamond dust)
        // Casting Time: 1 standard action
        // Range: Touch
        // Target: Creature touched
        // Duration: 10 min./level or until discharged
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        //
        // The warded creature gains resistance to blows, cuts, stabs, and
        // slashes. The subject gains damage reduction 10/adamantine. (It
        // ignores the first 10 points of damage each time it takes damage
        // from a weapon, though an adamantine weapon bypasses the reduction.)
        // Once the spell has prevented a total of 10 points of damage per
        // caster level (maximum 150 points), it is discharged.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.STONESKIN,
                    Name = "Stoneskin",
                    Description = "Abjuration. Warded creature gains DR 10/adamantine. "
                        + "Absorbs up to 10 damage per caster level (max 150 points), then discharges. "
                        + "Duration 10 min./level or until discharged. Will negates (harmless). SR: Yes (harmless). "
                        + "Components: V, S, M (granite and 250 gp diamond dust). PHB p.285",
                    SpellLevel = 4,
                    School = "Abjuration",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Druid", 5),
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Buff,
                    BuffType = SpellNames.STONESKIN,
                    BuffDamageReductionAmount = 10,
                    BuffDamageReductionBypass = DamageBypassTag.Adamantine,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // Aliases
        RegisterAlias(SpellNames.SEE_INVISIBILITY_LEGACY, SpellNames.SEE_INVISIBLE);
        RegisterClassSpellAlias("see_invisible_brd", SpellNames.SEE_INVISIBLE, "Bard", 3);
        RegisterClassSpellAlias("see_invisibility_brd", SpellNames.SEE_INVISIBLE, "Bard", 3);
        RegisterClassSpellAlias("summon_monster_1_clr", SpellNames.SUMMON_MONSTER_1, "Cleric", 1);
        RegisterClassSpellAlias("summon_monster_2_clr", SpellNames.SUMMON_MONSTER_2, "Cleric", 2);
        RegisterClassSpellAlias("summon_monster_3_clr", SpellNames.SUMMON_MONSTER_3, "Cleric", 3);
        RegisterClassSpellAlias("summon_monster_4_clr", SpellNames.SUMMON_MONSTER_4, "Cleric", 4);

        // ── Phase 1: Bard/Paladin/Ranger/Druid class assignments ──

        // Silence: Bard 2
        RegisterClassSpellAlias("silence_brd", SpellNames.SILENCE, "Bard", 2);

        // Silent Image: Bard 1 (PHB p.279)
        RegisterClassSpellAlias("silent_image_brd", SpellNames.SILENT_IMAGE, "Bard", 1);

        // Sleep: Bard 1
        RegisterClassSpellAlias("sleep_brd", SpellNames.SLEEP, "Bard", 1);

        // Slow: Bard 3
        RegisterClassSpellAlias("slow_brd", SpellNames.SLOW, "Bard", 3);

        // Shout: Bard 4
        RegisterClassSpellAlias("shout_brd", SpellNames.SHOUT, "Bard", 4);

        // Sound Burst: Bard 2
        RegisterClassSpellAlias("sound_burst_brd", SpellNames.SOUND_BURST, "Bard", 2);

        // ═══════════════════════════════════════════════════════════════
        // Spell Immunity — PHB p.282
        // School: Abjuration
        // Level: Cleric 4
        // Range: Touch
        // Target: Creature touched
        // Duration: 10 min/level
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        // ═══════════════════════════════════════════════════════════════
        Register(new SpellData
                {
                    SpellId = SpellNames.SPELL_IMMUNITY,
                    Name = "Spell Immunity",
                    Description = "Subject becomes immune to one specified spell of 4th level or lower for 10 min/level. PHB p.282",
                    SpellLevel = 4, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10, // 10 min/level
                    DurationScalesWithLevel = true, // per level (SPL-002: the flag was missing)
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless), PHB p.282
                    SpellResistanceApplies = true, // PHB p.282
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ── Shrink Item (PHB p.279) ──────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.SHRINK_ITEM,
                    Name = "Shrink Item",
                    Description = "Transmutation. You are able to shrink one nonmagical item (up to 2 cu. ft./level) to 1/16 of "
                        + "its normal size in each dimension (to about 1/4,096 the original volume and mass). Optionally the "
                        + "object also changes to a cloth-like consistency. Objects changed by a Shrink Item spell can be returned "
                        + "to normal composition and size merely by tossing them onto any solid surface or by a word of command. "
                        + "Duration 1 day/level. PHB p.279",
                    SpellLevel = 3,
                    School = "Transmutation",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Utility,
                    AllowsSavingThrow = false, // Object only, Will negates (object)
                    SpellResistanceApplies = false,
                    DurationType = DurationType.Days,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── SUNBURST — PHB p.289 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.SUNBURST,
                    Name = "Sunburst",
                    Description = "Evocation [Light]. 80-ft-radius burst. 6d6 damage to all creatures in area. Undead take 1d6/CL (max 25d6). Creatures blinded permanently (undead destroyed if fail save). Reflex save negates blindness and halves damage. SR: Yes. PHB p.289",
                    SpellLevel = 8, School = "Evocation",
                    ClassList = new[] { "Wizard", "Sorcerer", "Druid" },
                    TargetType = SpellTargetType.Area,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 16,  // 80-ft radius
                    AoERangeSquares = 0,  // Long range to center
                    AoEFilter = AoETargetFilter.All,
                    RangeCategory = SpellRangeCategory.Long,
                    EffectType = SpellEffectType.Damage,
                    DamageType = "light",
                    DamageDice = 6,
                    DamageCount = 6,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Reflex",
                    SaveHalves = true,
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Instantaneous,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── SHIELD OF LAW — PHB p.278 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.SHIELD_OF_LAW,
                    Name = "Shield of Law",
                    Description = "Abjuration [Lawful]. +4 deflection AC, +4 resistance bonus on saves, SR 25 vs chaotic spells, blocks mental control by chaotic creatures. Affects one creature/level in 20-ft radius. Duration: 1 round/level (D). PHB p.278",
                    SpellLevel = 8, School = "Abjuration",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Area,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,  // 20-ft radius
                    AoERangeSquares = 0,
                    AoEFilter = AoETargetFilter.AlliesOnly,
                    RangeCategory = SpellRangeCategory.Custom,
                    RangeSquares = 4,
                    EffectType = SpellEffectType.Buff,
                    BuffDeflectionBonus = 4,
                    BuffSaveBonus = 4,
                    BuffBonusType = BonusType.Deflection,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── SPELL TURNING — PHB p.282 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.SPELL_TURNING,
                    Name = "Spell Turning",
                    Description = "Abjuration. Reflect 1d4+6 spell levels of spells that target you back at caster. Only single-target spells are reflected. Duration: until expended or 10 min/level. PHB p.282",
                    SpellLevel = 7, School = "Abjuration",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    IsDismissible = false,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });


        // Backward-compatibility aliases for consolidated domain spell IDs
        RegisterAlias("domain_soften_earth", SpellNames.SOFTEN_EARTH);

    }
}
