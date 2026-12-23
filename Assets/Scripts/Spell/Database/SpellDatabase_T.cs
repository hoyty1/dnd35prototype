// ============================================================================
// SpellDatabase_T.cs — Spells starting with T
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsT()
    {
        Register(new SpellData
                {
                    SpellId = SpellNames.TOUCH_OF_FATIGUE,
                    Name = "Touch of Fatigue",
                    Description = "Necromancy cantrip. Melee touch attack; target becomes fatigued for 1 round/level. Fortitude negates. No effect on a creature that is already fatigued. SR applies. PHB p.294",
                    SpellLevel = 0, School = "Necromancy",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Fortitude",
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Rounds,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = 1,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.TOUCH_OF_IDIOCY,
                    Name = "Touch of Idiocy",
                    Description = "Enchantment (Compulsion) [Mind-Affecting]. Melee touch attack. On hit, living target takes 1d6 Intelligence damage, 1d6 Wisdom damage, and 1d6 Charisma damage. No save. Duration 10 min/level. SR applies. Does not cause unconsciousness at 0 mental scores. PHB p.294",
                    SpellLevel = 2,
                    School = "Enchantment",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = true,
                    IsMindAffecting = true,
                    BlockedByProtectionFromAlignment = false,
                    DurationType = DurationType.Minutes,
                    DurationValue = 10,
                    DurationScalesWithLevel = true,
                    BuffDurationRounds = -1,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        Register(new SpellData
                {
                    SpellId = SpellNames.TRUE_STRIKE,
                    Name = "True Strike",
                    Description = "You gain +20 insight on your next single attack roll before end of your next turn, and that attack ignores concealment miss chance. PHB p.296",
                    SpellLevel = 1, School = "Divination",
                    ClassList = new[] { "Wizard", "Sorcerer" },
                    TargetType = SpellTargetType.Self,
                    RangeCategory = SpellRangeCategory.Personal,
                    EffectType = SpellEffectType.Buff,
                    // Runtime behavior is implemented via TrueStrikeEffect (consumed on next attack).
                    BuffType = "insight",
                    BuffBonusType = BonusType.Insight,
                    BonusTypeExplicitlySet = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true
                });

        // ── Telekinesis (PHB p.292) ──────────────────────────────────────
        Register(new SpellData
                {
                    SpellId = SpellNames.TELEKINESIS,
                    Name = "Telekinesis",
                    Description = "Transmutation. You move objects or creatures by concentrating on them. Three versions: "
                        + "Sustained Force (move 25 lb/CL, concentration up to 1 rd/level), "
                        + "Combat Maneuver (one bull rush/disarm/grapple/trip per round, Concentration), "
                        + "Violent Thrust (hurl creatures or objects within range, 25 lb/CL total, 1d6 damage per 25 lb). "
                        + "Will negates (object) or none (see text). SR: Yes (object). PHB p.292",
                    SpellLevel = 5,
                    School = "Transmutation",
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Sorcerer", 5),
                        new SpellAvailability("Wizard", 5)
                    },
                    TargetType = SpellTargetType.SingleEnemy,
                    RangeCategory = SpellRangeCategory.Long,
                    EffectType = SpellEffectType.Control,
                    // The implemented version is the combat maneuver (a bull rush, ApplyTelekinesisEffect): no save,
                    // spell resistance applies (PHB p.292). Will negates only the sustained force and violent thrust
                    // versions, which are not implemented (SPL-130).
                    AllowsSavingThrow = false,
                    SpellResistanceApplies = true,
                    DurationType = DurationType.Rounds, // Concentration, up to 1 rd/level
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

        // ── TRUE SEEING — PHB p.296 ──
        Register(new SpellData
                {
                    SpellId = SpellNames.TRUE_SEEING,
                    Name = "True Seeing",
                    Description = "Divination. Subject sees through normal and magical darkness, notices secret doors, sees invisible creatures/objects, sees through illusions, sees true form of polymorphed creatures. Range: 120 ft. Duration: 1 min/level. Material: ointment for eyes costing 250 gp. PHB p.296",
                    SpellLevel = 5, School = "Divination",
                    // PHB p.296: Clr 5, Drd 7, Knowledge 5, Sor/Wiz 6 (SPL-100) (batch 15 step 4).
                    AvailableFor = new List<SpellAvailability>
                    {
                        new SpellAvailability("Cleric", 5),
                        new SpellAvailability("Druid", 7),
                        new SpellAvailability("Wizard", 6),
                        new SpellAvailability("Sorcerer", 6)
                    },
                    TargetType = SpellTargetType.SingleAlly,
                    RangeCategory = SpellRangeCategory.Touch,
                    IsTouch = true,
                    IsMeleeTouch = true,
                    EffectType = SpellEffectType.Divination,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will", // negates (harmless), PHB p.296
                    SpellResistanceApplies = true, // PHB p.296
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    HasVerbalComponent = true,
                    HasSomaticComponent = true,
                    IsPlaceholder = false
                });

    }
}
