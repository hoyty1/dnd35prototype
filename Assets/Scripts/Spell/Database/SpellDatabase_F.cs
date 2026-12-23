// ============================================================================
// SpellDatabase_F.cs — Spells starting with F
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsF()
    {
        // ──────────────────────────────────────────────────────────────
        // FAERIE FIRE  (PHB p.229; batch 16 step 8b, the owner's answer to Q3)
        // Evocation [Light]; Drd 1; V, S, DF; 1 standard action; long range; creatures and objects within a
        // 5-ft.-radius burst; 1 min./level (D); no save; spell resistance applies. The outline is the creature's own
        // tracked effect (CharacterController.IsOutlinedByFaerieFire), read by the concealment rules
        // (GetMissChance: no concealment from invisibility, Blur, Displacement or a cloak of displacement; magical
        // darkness of 2nd level or higher still conceals). The candle light it sheds has nothing to act on: the game
        // has no illumination model.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FAERIE_FIRE,
                    Name = "Faerie Fire",
                    Description = "Evocation [Light]. A pale glow outlines every creature in a 5-ft.-radius burst (no save; spell resistance applies). "
                        + "Outlined creatures gain no concealment from invisibility, blur, displacement or similar effects; magical darkness of 2nd level or higher still conceals them. "
                        + "Duration 1 min/level (D). Components: V, S, DF. PHB p.229",
                    SpellLevel = 1,
                    School = "Evocation [Light]",
                    ClassList = new[] { "Druid" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Long,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 1, // 5-ft. radius from a grid intersection: four squares (PHB p.175)
                    AoERangeSquares = 0,
                    AreaRadius = 1,
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    IsDismissible = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FALSE_LIFE,
                    Name = "False Life",
                    Description = "Gain 1d10 + caster level (max +10) temporary hit points. Temp HP are lost before regular HP and cannot be healed. Duration 1 hour/level or until discharged. PHB p.229",
                    SpellLevel = 2, School = "Necromancy",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffTempHP = 0, // Calculated at cast time: 1d10 + min(CL, 10)
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffType = "temp_hp",
                    SpellResistanceApplies = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FEATHER_FALL,
                    Name = "Feather Fall",
                    Description = "Objects or creatures fall slowly (60 ft/round) until landing or 1 round/level. Free action. PHB p.229",
                    SpellLevel = 1, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Close, // PHB p.229
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 1,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.229: until landing or 1 round/level
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless), PHB p.229
                    SpellResistanceApplies = true, // PHB p.229
                    ActionType = SpellActionType.Free, // PHB p.229: 1 free action
                    ProvokesAoO = false,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Casting as a creature falls not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FIND_TRAPS,
                    Name = "Find Traps",
                    Description = "+10 insight bonus on Search checks to find traps. Duration 1 min/level. PHB p.230",
                    SpellLevel = 2, School = "Divination",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 30,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.229: 1 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Trap detection not implemented]"
                });

        // ──────────────────────────────────────────────────────────────
        // FIREBALL  (PHB p.231)
        // Evocation [Fire]
        // Level: Sor/Wiz 3
        // Components: V, S, M (a tiny ball of bat guano and sulfur)
        // Casting Time: 1 standard action
        // Range: Long (400 ft. + 40 ft./level)
        // Area: 20-ft.-radius spread
        // Duration: Instantaneous
        // Saving Throw: Reflex half
        // Spell Resistance: Yes
        //
        // A fireball spell is an explosion of flame that detonates
        // with a low roar and deals 1d6 points of fire damage per
        // caster level (maximum 10d6) to every creature within the area.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FIREBALL,
                    Name = "Fireball",
                    Description = "Evocation [Fire]. An explosion of flame deals 1d6 fire damage per caster level (max 10d6) "
                        + "in a 20-ft.-radius spread. Reflex half. SR: Yes. Components: V, S, M (bat guano and sulfur). PHB p.231",
                    SpellLevel = 3,
                    School = "Evocation [Fire]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Long,
                    AreaRadius = 4,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4, // 20-ft radius = 4 squares
                    AoERangeSquares = 0, // use Long range profile
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6,
                    DamageCount = 1, // Placeholder; actual dice = min(CL, 10) resolved at cast time
                    DamageType = "fire",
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

        Register(new SpellData
                {
                    SpellId = SpellNames.TEST_CONE_30,
                    Name = "Flame Jet (30-ft Cone)",
                    Description = "TEST SPELL: 5d6 fire damage in a 30-ft cone. Reflex half. For testing 30-ft cone AoE pattern.",
                    SpellLevel = 2, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Area,
                    RangeSquares = 6,
                    AreaRadius = 6,
                    AoEShapeType = AoEShape.Cone,
                    AoESizeSquares = 6, // 30 ft = 6 squares length
                    AoERangeSquares = 0, // Cone originates from caster
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 5, // 5d6 fire
                    DamageType = "fire",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Reflex",
                    SaveHalves = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FLAME_STRIKE,
                    Name = "Flame Strike",
                    Description = "A vertical column of divine fire deals 1d6/level damage (max 15d6). Reflex half. Damage is split between fire and divine power (prototype: fire/positive).",
                    SpellLevel = 5, School = "Evocation",
                    // PHB p.231: Clr 5, Drd 4 (SPL-099; Sun 5 and War 5 are domains the game lacks) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Cleric", 5),
                        new SpellAvailability("Druid", 4)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AreaRadius = 2,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 2, // 10-ft radius
                    AreaHeightFeet = 40, // PHB p.231: a cylinder 40 ft. high (batch 16 step 5)
                    AreaIsCylinder = true, // shoots down from its top circle (PHB p.175)
                    AoERangeSquares = 22,
                    AoEFilter = AoETargetFilter.EnemiesOnly,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 1, // 1d6 per caster level, max 15d6 (SpellDiceRules, SPL-005)
                    ScalingDicePerLevels = 1, ScalingDiceMax = 15,
                    DamageType = "fire/positive",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Reflex",
                    SaveHalves = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FLESH_TO_STONE,
                    Name = "Flesh to Stone",
                    Description = "Turns a creature to stone. Fortitude negates. PHB p.232",
                    SpellLevel = 6, School = "Transmutation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Medium,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    DurationType = DurationType.Instantaneous, // PHB p.232: instantaneous; the target stays petrified until restored (handler)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // FLY  (PHB p.232; batch 16 step 6)
        // Transmutation. Level: Sor/Wiz 3, Travel 3 (DomainDatabase)
        // Components: V, S, F/DF (SpellComponentLines). Casting Time: 1 standard action. Range: Touch.
        // Target: creature touched. Duration: 1 min./level. Saving Throw: Will negates (harmless). SR: Yes (harmless).
        // The subject gains its own fly speed (60 ft., 40 ft. in medium or heavy armor or under a medium or heavy load) with
        // good maneuverability (CharacterStats.FlySpellActive, AerialMovementRules.FlySpellSpeedFeet); when the spell ends
        // aloft the subject floats down 60 ft. per round for 1d6 rounds and falls the rest (FallingRules).
        // Handler: GameManager.TryResolveFlySpellEffect (the SpellId registry).
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FLY,
                    Name = "Fly",
                    Description = "Subject flies at speed 60 ft. (40 ft. in medium or heavy armor or with a medium or heavy load), good maneuverability, 1 min./level. When it ends aloft the subject floats down 60 ft. per round for 1d6 rounds, then falls the rest. PHB p.232",
                    SpellLevel = 3, School = "Transmutation",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1, // 1 min./level
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true, // Will negates (harmless)
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true, // Yes (harmless)
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FLAMING_SPHERE,
                    Name = "Flaming Sphere",
                    Description = "Creates a rolling sphere of fire. Sphere deals 2d6 fire damage to a creature whose space it enters (Reflex negates). Lasts 1 round/level and can be directed up to 30 ft each round as a move action. PHB p.232",
                    SpellLevel = 2, School = "Evocation",
                    ClassList = new[] { "Wizard", "Sorcerer", "Druid" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 0, // Placement on a single grid cell
                    AoERangeSquares = 0, // use Medium range progression
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Damage,
                    DamageDice = 6, DamageCount = 2, // 2d6
                    DamageType = "fire",
                    AllowsSavingThrow = true,
                    SavingThrowType = "Reflex",
                    SaveHalves = false, // Reflex negates
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 1,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FLARE,
                    Name = "Flare",
                    Description = "Dazzles one creature for 1 minute (–1 on attack rolls and sight-based Search/Spot checks). Fortitude negates.",
                    SpellLevel = 0, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    DurationType = DurationType.Instantaneous, // PHB p.232: instantaneous; the dazzled condition lasts 1 minute (handler)
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FLOATING_DISK,
                    Name = "Floating Disk",
                    Description = "Creates 3-ft diameter horizontal disk that holds 100 lb/level. Follows you. 1 hr/level. PHB p.232",
                    SpellLevel = 1, School = "Evocation",
                    ClassList = new[] { "Wizard" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = -1,
                    DurationType = DurationType.Hours,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.294: 1 hour/level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Carrying/utility not implemented]"
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.FOG_CLOUD,
                    Name = "Fog Cloud",
                    Description = "Conjuration (Creation). Fog obscures all sight, including darkvision, beyond 5 feet in a 20-ft radius spread. Creatures inside gain concealment (20% miss chance), with total concealment beyond 5 feet. Duration 10 min/level. PHB p.232",
                    SpellLevel = 2, School = "Conjuration",
                    ClassList = new[] { "Wizard", "Sorcerer", "Druid" },
                    TargetType = SpellTargetType.Area,
                    RangeCategory = SpellRangeCategory.Medium,
                    RangeSquares = 22,
                    AreaRadius = 4,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,
                    AreaHeightFeet = 20, // PHB p.232: a spread 20 ft. high (batch 16 step 5)
                    AoERangeSquares = 22,
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Buff,
                    BuffDurationRounds = 100,
                    BuffType = "concealment",
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ──────────────────────────────────────────────────────────────
        // FLAME ARROW  (PHB p.231)
        // Transmutation [Fire]
        // Level: Sor/Wiz 3, Druid 2 (prototype: Wizard/Sorcerer 3)
        // Components: V, S, M (a drop of oil and a small piece of flint)
        // Casting Time: 1 standard action
        // Range: Close (25 ft. + 5 ft./2 levels)
        // Target: Fifty projectiles, all of which must be in contact with each other at the time of casting
        // Duration: 10 min./level
        // Saving Throw: None
        // Spell Resistance: No
        //
        // You turn ammunition (such as arrows, bolts, shuriken, and stones)
        // into fiery projectiles. Each piece of ammunition deals an extra
        // 1d6 points of fire damage to any target it hits. A flaming
        // projectile can easily ignite a flammable object or structure,
        // but it won't ignite a creature it strikes.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FLAME_ARROW,
                    Name = "Flame Arrow",
                    Description = "Transmutation [Fire]. Turns up to 50 projectiles into fiery projectiles. "
                        + "Each deals an extra 1d6 fire damage on hit. Duration 10 min/level or until discharged. "
                        + "Components: V, S, M (a drop of oil and a small piece of flint). PHB p.231",
                    SpellLevel = 3,
                    School = "Transmutation [Fire]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 3),
                        new SpellAvailability("Wizard", 3)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Close,
                    EffectType = SpellEffectType.Buff,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 100,
                    SpellResistanceApplies = false,
                    AllowsSavingThrow = false,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // FEAR  (PHB p.229)
        // Necromancy [Fear, Mind-Affecting]
        // Level: Brd 3, Sor/Wiz 4
        // Components: V, S, M (either the heart of a hen or a white feather)
        // Casting Time: 1 standard action
        // Range: 30 ft.
        // Area: Cone-shaped burst
        // Duration: 1 round/level or 1 round; see text
        // Saving Throw: Will partial
        // Spell Resistance: Yes
        //
        // An invisible cone of terror causes each living creature in
        // the area to become panicked unless it succeeds on a Will save.
        // If cornered, a panicked creature begins cowering.
        // If the Will save succeeds, the creature is shaken for 1 round.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FEAR,
                    Name = "Fear",
                    Description = "Necromancy [Fear, Mind-Affecting]. An invisible cone of terror causes each living creature in a 30-ft cone to become panicked (Will partial). Failed save: panicked for 1 round/level (flee, drop items, -2 penalties). Successful save: shaken for 1 round (-2 penalties). Does not affect undead, constructs, or other non-living creatures. Components: V, S, M. PHB p.229",
                    SpellLevel = 4,
                    School = "Necromancy",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Bard", 3),
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.Area,
                    RangeSquares = 6, // 30 ft = 6 squares
                    AoEShapeType = AoEShape.Cone,
                    AoESizeSquares = 6, // 30-ft cone = 6 squares length
                    AoERangeSquares = 0, // Cone originates from caster
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    IsMindAffecting = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 4, // Fallback; actual is caster level rounds
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ──────────────────────────────────────────────────────────────
        // FIRE SHIELD  (PHB p.230)
        // Evocation [Fire] or [Cold]
        // Level: Sor/Wiz 4
        // Components: V, S, M (a bit of phosphorus for warm, a live firefly
        //   or glowworm for chill)
        // Casting Time: 1 standard action
        // Range: Personal
        // Target: You
        // Duration: 1 round/level (D)
        // Saving Throw: None
        // Spell Resistance: No
        //
        // Two versions:
        //   Warm Shield: resist cold 10, deals 1d6 + CL (max +15) fire damage
        //     to melee attackers within 5 ft.
        //   Chill Shield: resist fire 10, deals 1d6 + CL (max +15) cold damage
        //     to melee attackers within 5 ft.
        // ──────────────────────────────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.FIRE_SHIELD,
                    Name = "Fire Shield",
                    Description = "Evocation [Fire or Cold]. Two versions: Warm Shield (resist cold 10, deals 1d6+CL fire damage to melee attackers, max +15) or Chill Shield (resist fire 10, deals 1d6+CL cold damage to melee attackers, max +15). Retribution damage triggers when struck by melee attack within 5 ft. No save for retribution damage. Duration 1 round/level (D). PHB p.230",
                    SpellLevel = 4,
                    School = "Evocation [Fire]",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 4),
                        new SpellAvailability("Wizard", 4)
                    },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    BuffType = SpellNames.FIRE_SHIELD,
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

        Register(new SpellData
                {
                    SpellId = SpellNames.FOXS_CUNNING,
                    Name = "Fox's Cunning",
                    Description = "Subject gains +4 enhancement bonus to INT for 1 min/level. Affects Int-based skills and Wizard spell DCs. Does NOT grant bonus skill points or spells. PHB p.233",
                    SpellLevel = 2, School = "Transmutation",
                    ClassList = new[] { "Wizard", "Sorcerer", "Bard" },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    EffectType = SpellEffectType.Buff,
                    BuffStatName = "INT",
                    BuffStatBonus = 4,
                    BuffDurationRounds = 30,
                    BuffType = "enhancement",
                    BuffBonusType = BonusType.Enhancement,
                    BonusTypeExplicitlySet = true,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ═══════════════════════════════════════════════════════════════
        // Freedom of Movement — PHB p.233
        // School: Abjuration
        // Level: Cleric 4, Druid 4, Ranger 4, Bard 4
        // Range: Touch (personal)
        // Duration: 10 min/level
        // Saving Throw: Will negates (harmless)
        // Spell Resistance: Yes (harmless)
        // ═══════════════════════════════════════════════════════════════
        Register(new SpellData
                {
                    SpellId = SpellNames.FREEDOM_OF_MOVEMENT,
                    Name = "Freedom of Movement",
                    Description = "Subject can move and attack normally despite impediments. Immune to paralysis, grapple penalties, entanglement, and movement restrictions. 10 min/level. PHB p.233",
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
                    SavingThrowType = "Will", // negates (harmless), PHB p.233
                    SpellResistanceApplies = true, // PHB p.233
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ── Phase 1: Bard/Paladin/Ranger/Druid class assignments ──

        // Fear: Bard 3
        RegisterClassSpellAlias("fear_brd", SpellNames.FEAR, "Bard", 3);

        // Feather Fall: Bard 1 (PHB p.229)
        RegisterClassSpellAlias("feather_fall_brd", SpellNames.FEATHER_FALL, "Bard", 1);

        // Flaming Sphere: Druid 2
        RegisterClassSpellAlias("flaming_sphere_drd", SpellNames.FLAMING_SPHERE, "Druid", 2);

        // Fox's Cunning: Bard 2
        RegisterClassSpellAlias("foxs_cunning_brd", SpellNames.FOXS_CUNNING, "Bard", 2);

        // Freedom of Movement: Bard 4, Ranger 4, Druid 4
        RegisterClassSpellAlias("freedom_of_movement_brd", SpellNames.FREEDOM_OF_MOVEMENT, "Bard", 4);
        RegisterClassSpellAlias("freedom_of_movement_rgr", SpellNames.FREEDOM_OF_MOVEMENT, "Ranger", 4);
        RegisterClassSpellAlias("freedom_of_movement_drd", SpellNames.FREEDOM_OF_MOVEMENT, "Druid", 4);

    }
}
