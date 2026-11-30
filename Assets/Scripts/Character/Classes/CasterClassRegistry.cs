// ============================================================================
// D&D 3.5e casting classes: kind, key ability, tradition, domains, conversion (batch 15 step 3, CHR-117).
// The one list of casting-class facts for PCs and NPCs; slot counts are SpellSlotTables and BonusSpellRules.
// ============================================================================

using System;
using System.Collections.Generic;

/// <summary>How a casting class readies its spells.</summary>
public enum CasterKind
{
    None,
    /// <summary>Prepares spells in slots (wizard, cleric, druid, adept).</summary>
    Prepared,
    /// <summary>Casts any spell it knows from its spells per day (sorcerer, bard).</summary>
    Spontaneous,
    /// <summary>Prepares 1st- to 4th-level spells from 4th class level, caster level half the class level (paladin, ranger).</summary>
    Partial
}

/// <summary>The spontaneous conversion a prepared class has (PHB p.32 cleric, p.35 druid).</summary>
public enum CasterConversion
{
    None,
    /// <summary>A cleric's prepared spell into a cure or inflict spell of its level (PHB p.32).</summary>
    CureInflict,
    /// <summary>A druid's prepared spell into a summon nature's ally of its level (PHB p.35).</summary>
    SummonNatureAlly
}

/// <summary>The casting facts of one class.</summary>
public sealed class CasterClassInfo
{
    public string ClassName { get; }
    public CasterKind Kind { get; }
    /// <summary>The key ability of the class's spells: bonus spells, the minimum score and the save DC (R3).</summary>
    public AbilityType KeyAbility { get; }
    /// <summary>Arcane or divine (arcane spell failure, divine focus).</summary>
    public SpellcastingType Tradition { get; }
    /// <summary>One domain slot per spell level from 1st (PHB p.32).</summary>
    public bool HasDomains { get; }
    /// <summary>A specialist's extra slot of the specialty school per spell level (PHB p.57).</summary>
    public bool HasSpecialistSlots { get; }
    public CasterConversion Conversion { get; }

    public CasterClassInfo(string className, CasterKind kind, AbilityType keyAbility, SpellcastingType tradition,
        bool hasDomains = false, bool hasSpecialistSlots = false, CasterConversion conversion = CasterConversion.None)
    {
        ClassName = className;
        Kind = kind;
        KeyAbility = keyAbility;
        Tradition = tradition;
        HasDomains = hasDomains;
        HasSpecialistSlots = hasSpecialistSlots;
        Conversion = conversion;
    }

    /// <summary>
    /// The caster level that <paramref name="classLevel"/> levels of this class give: the class level, or for a paladin
    /// or ranger one-half of it from 4th level (PHB p.44, p.48), 0 below.
    /// </summary>
    public int CasterLevelFor(int classLevel)
    {
        if (classLevel <= 0)
            return 0;
        if (Kind == CasterKind.Partial)
            return classLevel >= 4 ? classLevel / 2 : 0;
        return classLevel;
    }
}

/// <summary>
/// Every casting class of the game (the ICharacterClass entries whose IsSpellcaster is true; CasterClassRegistryTests
/// ties the two), R3 of docs/designs/npc_spellcasting_batch15.md: wizard INT (PHB p.56); cleric, druid, paladin, ranger
/// WIS (PHB p.32, p.35, p.44, p.48); adept WIS (DMG p.108); sorcerer and bard CHA (PHB p.54, p.28). In a multiclass
/// character each class uses its own key ability (PHB p.59; CHR-117).
/// </summary>
public static class CasterClassRegistry
{
    private static readonly CasterClassInfo[] Entries =
    {
        new CasterClassInfo("Wizard", CasterKind.Prepared, AbilityType.INT, SpellcastingType.Arcane, hasSpecialistSlots: true),
        new CasterClassInfo("Cleric", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine, hasDomains: true, conversion: CasterConversion.CureInflict),
        new CasterClassInfo("Druid", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine, conversion: CasterConversion.SummonNatureAlly),
        new CasterClassInfo("Adept", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine),
        new CasterClassInfo("Sorcerer", CasterKind.Spontaneous, AbilityType.CHA, SpellcastingType.Arcane),
        new CasterClassInfo("Bard", CasterKind.Spontaneous, AbilityType.CHA, SpellcastingType.Arcane),
        new CasterClassInfo("Paladin", CasterKind.Partial, AbilityType.WIS, SpellcastingType.Divine),
        new CasterClassInfo("Ranger", CasterKind.Partial, AbilityType.WIS, SpellcastingType.Divine),
    };

    private static readonly Dictionary<string, CasterClassInfo> ByName = BuildIndex();

    private static Dictionary<string, CasterClassInfo> BuildIndex()
    {
        var index = new Dictionary<string, CasterClassInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (CasterClassInfo info in Entries)
            index[info.ClassName] = info;
        return index;
    }

    /// <summary>Every casting class, in a fixed order.</summary>
    public static IReadOnlyList<CasterClassInfo> All => Entries;

    /// <summary>The facts of <paramref name="className"/> (any case), or null for a class that casts no spells.</summary>
    public static CasterClassInfo Get(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return null;
        return ByName.TryGetValue(className.Trim(), out CasterClassInfo info) ? info : null;
    }

    public static bool IsCasterClass(string className) => Get(className) != null;

    public static bool IsKind(string className, CasterKind kind)
    {
        CasterClassInfo info = Get(className);
        return info != null && info.Kind == kind;
    }

    /// <summary>
    /// The key ability score of <paramref name="className"/>'s spells for <paramref name="stats"/> (the same effective
    /// score the ability modifiers read: damage and enhancement included), or CharacterStats.NO_SCORE when the class
    /// casts no spells or the creature lacks the score.
    /// </summary>
    public static int KeyScore(CharacterStats stats, string className)
    {
        CasterClassInfo info = Get(className);
        if (stats == null || info == null)
            return CharacterStats.NO_SCORE;
        switch (info.KeyAbility)
        {
            case AbilityType.INT: return stats.EffectiveINTScore;
            case AbilityType.WIS: return stats.EffectiveWISScore;
            case AbilityType.CHA: return stats.EffectiveCHAScore;
            default: return CharacterStats.NO_SCORE;
        }
    }

    /// <summary>The modifier of <see cref="KeyScore"/> (0 when there is no score).</summary>
    public static int KeyModifier(CharacterStats stats, string className)
    {
        int score = KeyScore(stats, className);
        return score == CharacterStats.NO_SCORE ? 0 : BonusSpellRules.Modifier(score);
    }

    /// <summary>
    /// True when <paramref name="stats"/>' key score for <paramref name="className"/> reaches 10 + <paramref name="spellLevel"/>
    /// (R2; CHR-116). A class the registry does not list (an unnamed slot) is not tested and answers true.
    /// </summary>
    public static bool KeyScoreAllows(CharacterStats stats, string className, int spellLevel)
    {
        if (stats == null || Get(className) == null)
            return true;
        return BonusSpellRules.CanUseLevel(KeyScore(stats, className), spellLevel);
    }
}
