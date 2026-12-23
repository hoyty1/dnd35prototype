// ============================================================================
// SpellDatabase_Z.cs — Spells starting with Z
// Part of the SpellDatabase partial class.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class SpellDatabase
{
    private static void RegisterSpellsZ()
    {
        Register(new SpellData
                {
                    SpellId = SpellNames.ZONE_OF_TRUTH,
                    Name = "Zone of Truth",
                    Description = "Subjects in area can't lie. Will negates. 20-ft radius. 1 min/level. PHB p.303",
                    SpellLevel = 2, School = "Enchantment",
                    ClassList = new[] { "Cleric" },
                    TargetType = SpellTargetType.Area, // PHB p.303: a 20-ft.-radius emanation at Close range
                    RangeCategory = SpellRangeCategory.Close,
                    AreaRadius = 4,
                    AoEShapeType = AoEShape.Burst,
                    AoESizeSquares = 4,
                    AoERangeSquares = 0, // the spell's Close range
                    AoEFilter = AoETargetFilter.All,
                    EffectType = SpellEffectType.Debuff,
                    AllowsSavingThrow = true,
                    SavingThrowType = "Will",
                    SpellResistanceApplies = true, // PHB p.303
                    IsMindAffecting = true,
                    BuffDurationRounds = 30,
                    DurationType = DurationType.Minutes,
                    DurationValue = 1,
                    DurationScalesWithLevel = true, // PHB p.303: 1 min./level
                    ActionType = SpellActionType.Standard,
                    ProvokesAoO = true,
                    IsPlaceholder = true,
                    PlaceholderReason = "[PLACEHOLDER - Truth compulsion not implemented]"
                });

        // Zone of Truth: Paladin 2 (PHB p.303)
        RegisterClassSpellAlias("zone_of_truth_pal", SpellNames.ZONE_OF_TRUTH, "Paladin", 2);

    }
}
