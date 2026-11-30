// ============================================================================
// D&D 3.5e class spell tables: spells per day and spells known (batch 15 step 3, SPL-041, CHR-129, CHR-181).
// The one copy of every casting class's table, for PCs and NPCs alike; the bonus spells and the minimum score are
// BonusSpellRules, the class facts (key ability, kind, domains) CasterClassRegistry.
// ============================================================================

using System;

/// <summary>
/// The base spells per day (no bonus spells, no domain or specialist slot) and the spells known of every casting class,
/// class levels 1-20, spell levels 0-9 (R1 of docs/designs/npc_spellcasting_batch15.md):
/// wizard PHB Table 3-18 p.55; cleric Table 3-6 p.31 (the "+1" domain slot is not in the table, CasterClassRegistry's
/// HasDomains adds it); druid Table 3-8 p.35; sorcerer Table 3-16 p.52 (per day) and Table 3-17 p.54 (known); bard
/// Table 3-4 p.27 (per day) and Table 3-5 p.28 (known); paladin Table 3-12 p.43; ranger Table 3-13 p.46; adept DMG
/// Table 4-2 p.107.
/// <see cref="Dash"/> (-1) encodes the book's dash: the class cannot cast that level. 0 encodes the book's 0: bonus
/// spells only (PHB p.28 bard, p.44 paladin, p.48 ranger; DMG p.108 adept).
/// </summary>
public static class SpellSlotTables
{
    /// <summary>The book's dash: no spells of that level at that class level.</summary>
    public const int Dash = -1;

    public const int MaxClassLevel = 20;
    public const int MaxSpellLevel = 9;

    private const int D = Dash;

    // Rows: class levels 1-20. Columns: spell levels 0-9.

    /// <summary>PHB Table 3-18 p.55.</summary>
    private static readonly int[,] WizardPerDay =
    {
        { 3, 1, D, D, D, D, D, D, D, D },
        { 4, 2, D, D, D, D, D, D, D, D },
        { 4, 2, 1, D, D, D, D, D, D, D },
        { 4, 3, 2, D, D, D, D, D, D, D },
        { 4, 3, 2, 1, D, D, D, D, D, D },
        { 4, 3, 3, 2, D, D, D, D, D, D },
        { 4, 4, 3, 2, 1, D, D, D, D, D },
        { 4, 4, 3, 3, 2, D, D, D, D, D },
        { 4, 4, 4, 3, 2, 1, D, D, D, D },
        { 4, 4, 4, 3, 3, 2, D, D, D, D },
        { 4, 4, 4, 4, 3, 2, 1, D, D, D },
        { 4, 4, 4, 4, 3, 3, 2, D, D, D },
        { 4, 4, 4, 4, 4, 3, 2, 1, D, D },
        { 4, 4, 4, 4, 4, 3, 3, 2, D, D },
        { 4, 4, 4, 4, 4, 4, 3, 2, 1, D },
        { 4, 4, 4, 4, 4, 4, 3, 3, 2, D },
        { 4, 4, 4, 4, 4, 4, 4, 3, 2, 1 },
        { 4, 4, 4, 4, 4, 4, 4, 3, 3, 2 },
        { 4, 4, 4, 4, 4, 4, 4, 4, 3, 3 },
        { 4, 4, 4, 4, 4, 4, 4, 4, 4, 4 },
    };

    /// <summary>
    /// PHB Table 3-6 p.31 (the cleric's base column, without the domain "+1") and Table 3-8 p.35 (the druid): the two
    /// tables give the same numbers.
    /// </summary>
    private static readonly int[,] ClericDruidPerDay =
    {
        { 3, 1, D, D, D, D, D, D, D, D },
        { 4, 2, D, D, D, D, D, D, D, D },
        { 4, 2, 1, D, D, D, D, D, D, D },
        { 5, 3, 2, D, D, D, D, D, D, D },
        { 5, 3, 2, 1, D, D, D, D, D, D },
        { 5, 3, 3, 2, D, D, D, D, D, D },
        { 6, 4, 3, 2, 1, D, D, D, D, D },
        { 6, 4, 3, 3, 2, D, D, D, D, D },
        { 6, 4, 4, 3, 2, 1, D, D, D, D },
        { 6, 4, 4, 3, 3, 2, D, D, D, D },
        { 6, 5, 4, 4, 3, 2, 1, D, D, D },
        { 6, 5, 4, 4, 3, 3, 2, D, D, D },
        { 6, 5, 5, 4, 4, 3, 2, 1, D, D },
        { 6, 5, 5, 4, 4, 3, 3, 2, D, D },
        { 6, 5, 5, 5, 4, 4, 3, 2, 1, D },
        { 6, 5, 5, 5, 4, 4, 3, 3, 2, D },
        { 6, 5, 5, 5, 5, 4, 4, 3, 2, 1 },
        { 6, 5, 5, 5, 5, 4, 4, 3, 3, 2 },
        { 6, 5, 5, 5, 5, 5, 4, 4, 3, 3 },
        { 6, 5, 5, 5, 5, 5, 4, 4, 4, 4 },
    };

    /// <summary>PHB Table 3-16 p.52.</summary>
    private static readonly int[,] SorcererPerDay =
    {
        { 5, 3, D, D, D, D, D, D, D, D },
        { 6, 4, D, D, D, D, D, D, D, D },
        { 6, 5, D, D, D, D, D, D, D, D },
        { 6, 6, 3, D, D, D, D, D, D, D },
        { 6, 6, 4, D, D, D, D, D, D, D },
        { 6, 6, 5, 3, D, D, D, D, D, D },
        { 6, 6, 6, 4, D, D, D, D, D, D },
        { 6, 6, 6, 5, 3, D, D, D, D, D },
        { 6, 6, 6, 6, 4, D, D, D, D, D },
        { 6, 6, 6, 6, 5, 3, D, D, D, D },
        { 6, 6, 6, 6, 6, 4, D, D, D, D },
        { 6, 6, 6, 6, 6, 5, 3, D, D, D },
        { 6, 6, 6, 6, 6, 6, 4, D, D, D },
        { 6, 6, 6, 6, 6, 6, 5, 3, D, D },
        { 6, 6, 6, 6, 6, 6, 6, 4, D, D },
        { 6, 6, 6, 6, 6, 6, 6, 5, 3, D },
        { 6, 6, 6, 6, 6, 6, 6, 6, 4, D },
        { 6, 6, 6, 6, 6, 6, 6, 6, 5, 3 },
        { 6, 6, 6, 6, 6, 6, 6, 6, 6, 4 },
        { 6, 6, 6, 6, 6, 6, 6, 6, 6, 6 },
    };

    /// <summary>PHB Table 3-17 p.54.</summary>
    private static readonly int[,] SorcererKnown =
    {
        { 4, 2, D, D, D, D, D, D, D, D },
        { 5, 2, D, D, D, D, D, D, D, D },
        { 5, 3, D, D, D, D, D, D, D, D },
        { 6, 3, 1, D, D, D, D, D, D, D },
        { 6, 4, 2, D, D, D, D, D, D, D },
        { 7, 4, 2, 1, D, D, D, D, D, D },
        { 7, 5, 3, 2, D, D, D, D, D, D },
        { 8, 5, 3, 2, 1, D, D, D, D, D },
        { 8, 5, 4, 3, 2, D, D, D, D, D },
        { 9, 5, 4, 3, 2, 1, D, D, D, D },
        { 9, 5, 5, 4, 3, 2, D, D, D, D },
        { 9, 5, 5, 4, 3, 2, 1, D, D, D },
        { 9, 5, 5, 4, 4, 3, 2, D, D, D },
        { 9, 5, 5, 4, 4, 3, 2, 1, D, D },
        { 9, 5, 5, 4, 4, 4, 3, 2, D, D },
        { 9, 5, 5, 4, 4, 4, 3, 2, 1, D },
        { 9, 5, 5, 4, 4, 4, 3, 3, 2, D },
        { 9, 5, 5, 4, 4, 4, 3, 3, 2, 1 },
        { 9, 5, 5, 4, 4, 4, 3, 3, 3, 2 },
        { 9, 5, 5, 4, 4, 4, 3, 3, 3, 3 },
    };

    /// <summary>PHB Table 3-4 p.27: the 0 entries give bonus spells only (PHB p.28; CHR-181).</summary>
    private static readonly int[,] BardPerDay =
    {
        { 2, D, D, D, D, D, D, D, D, D },
        { 3, 0, D, D, D, D, D, D, D, D },
        { 3, 1, D, D, D, D, D, D, D, D },
        { 3, 2, 0, D, D, D, D, D, D, D },
        { 3, 3, 1, D, D, D, D, D, D, D },
        { 3, 3, 2, D, D, D, D, D, D, D },
        { 3, 3, 2, 0, D, D, D, D, D, D },
        { 3, 3, 3, 1, D, D, D, D, D, D },
        { 3, 3, 3, 2, D, D, D, D, D, D },
        { 3, 3, 3, 2, 0, D, D, D, D, D },
        { 3, 3, 3, 3, 1, D, D, D, D, D },
        { 3, 3, 3, 3, 2, D, D, D, D, D },
        { 3, 3, 3, 3, 2, 0, D, D, D, D },
        { 4, 3, 3, 3, 3, 1, D, D, D, D },
        { 4, 4, 3, 3, 3, 2, D, D, D, D },
        { 4, 4, 4, 3, 3, 2, 0, D, D, D },
        { 4, 4, 4, 4, 3, 3, 1, D, D, D },
        { 4, 4, 4, 4, 4, 3, 2, D, D, D },
        { 4, 4, 4, 4, 4, 4, 3, D, D, D },
        { 4, 4, 4, 4, 4, 4, 4, D, D, D },
    };

    /// <summary>
    /// PHB Table 3-5 p.28. The first count at each newly reached level (2 at bard 2, 4, 7, 10, 13 and 16) carries the
    /// table's footnote: known only while the bard's Charisma gives a bonus spell of that level
    /// (<see cref="BonusSpellRules.KnownFor"/>).
    /// </summary>
    private static readonly int[,] BardKnown =
    {
        { 4, D, D, D, D, D, D, D, D, D },
        { 5, 2, D, D, D, D, D, D, D, D },
        { 6, 3, D, D, D, D, D, D, D, D },
        { 6, 3, 2, D, D, D, D, D, D, D },
        { 6, 4, 3, D, D, D, D, D, D, D },
        { 6, 4, 3, D, D, D, D, D, D, D },
        { 6, 4, 4, 2, D, D, D, D, D, D },
        { 6, 4, 4, 3, D, D, D, D, D, D },
        { 6, 4, 4, 3, D, D, D, D, D, D },
        { 6, 4, 4, 4, 2, D, D, D, D, D },
        { 6, 4, 4, 4, 3, D, D, D, D, D },
        { 6, 4, 4, 4, 3, D, D, D, D, D },
        { 6, 4, 4, 4, 4, 2, D, D, D, D },
        { 6, 4, 4, 4, 4, 3, D, D, D, D },
        { 6, 4, 4, 4, 4, 3, D, D, D, D },
        { 6, 5, 4, 4, 4, 4, 2, D, D, D },
        { 6, 5, 5, 4, 4, 4, 3, D, D, D },
        { 6, 5, 5, 5, 4, 4, 3, D, D, D },
        { 6, 5, 5, 5, 5, 4, 4, D, D, D },
        { 6, 5, 5, 5, 5, 5, 4, D, D, D },
    };

    /// <summary>
    /// PHB Table 3-12 p.43 (paladin) and Table 3-13 p.46 (ranger): the same numbers (CHR-129). No 0-level spells.
    /// </summary>
    private static readonly int[,] PaladinRangerPerDay =
    {
        { D, D, D, D, D, D, D, D, D, D },
        { D, D, D, D, D, D, D, D, D, D },
        { D, D, D, D, D, D, D, D, D, D },
        { D, 0, D, D, D, D, D, D, D, D },
        { D, 0, D, D, D, D, D, D, D, D },
        { D, 1, D, D, D, D, D, D, D, D },
        { D, 1, D, D, D, D, D, D, D, D },
        { D, 1, 0, D, D, D, D, D, D, D },
        { D, 1, 0, D, D, D, D, D, D, D },
        { D, 1, 1, D, D, D, D, D, D, D },
        { D, 1, 1, 0, D, D, D, D, D, D },
        { D, 1, 1, 1, D, D, D, D, D, D },
        { D, 1, 1, 1, D, D, D, D, D, D },
        { D, 2, 1, 1, 0, D, D, D, D, D },
        { D, 2, 1, 1, 1, D, D, D, D, D },
        { D, 2, 2, 1, 1, D, D, D, D, D },
        { D, 2, 2, 2, 1, D, D, D, D, D },
        { D, 3, 2, 2, 1, D, D, D, D, D },
        { D, 3, 3, 3, 2, D, D, D, D, D },
        { D, 3, 3, 3, 3, D, D, D, D, D },
    };

    /// <summary>DMG Table 4-2 p.107.</summary>
    private static readonly int[,] AdeptPerDay =
    {
        { 3, 1, D, D, D, D, D, D, D, D },
        { 3, 1, D, D, D, D, D, D, D, D },
        { 3, 2, D, D, D, D, D, D, D, D },
        { 3, 2, 0, D, D, D, D, D, D, D },
        { 3, 2, 1, D, D, D, D, D, D, D },
        { 3, 2, 1, D, D, D, D, D, D, D },
        { 3, 3, 2, D, D, D, D, D, D, D },
        { 3, 3, 2, 0, D, D, D, D, D, D },
        { 3, 3, 2, 1, D, D, D, D, D, D },
        { 3, 3, 2, 1, D, D, D, D, D, D },
        { 3, 3, 3, 2, D, D, D, D, D, D },
        { 3, 3, 3, 2, 0, D, D, D, D, D },
        { 3, 3, 3, 2, 1, D, D, D, D, D },
        { 3, 3, 3, 2, 1, D, D, D, D, D },
        { 3, 3, 3, 3, 2, D, D, D, D, D },
        { 3, 3, 3, 3, 2, 0, D, D, D, D },
        { 3, 3, 3, 3, 2, 1, D, D, D, D },
        { 3, 3, 3, 3, 2, 1, D, D, D, D },
        { 3, 3, 3, 3, 3, 2, D, D, D, D },
        { 3, 3, 3, 3, 3, 2, D, D, D, D },
    };

    /// <summary>The per-day table of <paramref name="className"/>, or null for a class without one.</summary>
    private static int[,] PerDayTable(string className)
    {
        if (string.IsNullOrWhiteSpace(className)) return null;
        switch (className.Trim().ToLowerInvariant())
        {
            case "wizard": return WizardPerDay;
            case "cleric": return ClericDruidPerDay;
            case "druid": return ClericDruidPerDay;
            case "sorcerer": return SorcererPerDay;
            case "bard": return BardPerDay;
            case "paladin": return PaladinRangerPerDay;
            case "ranger": return PaladinRangerPerDay;
            case "adept": return AdeptPerDay;
            default: return null;
        }
    }

    /// <summary>The spells-known table of <paramref name="className"/> (sorcerer and bard), or null.</summary>
    private static int[,] KnownTable(string className)
    {
        if (string.IsNullOrWhiteSpace(className)) return null;
        switch (className.Trim().ToLowerInvariant())
        {
            case "sorcerer": return SorcererKnown;
            case "bard": return BardKnown;
            default: return null;
        }
    }

    private static int Read(int[,] table, int classLevel, int spellLevel)
    {
        if (table == null || classLevel < 1 || spellLevel < 0 || spellLevel > MaxSpellLevel)
            return Dash;
        int row = Math.Min(classLevel, MaxClassLevel) - 1;
        return table[row, spellLevel];
    }

    /// <summary>Whether <paramref name="className"/> has a spells-per-day table here.</summary>
    public static bool HasTable(string className) => PerDayTable(className) != null;

    /// <summary>Whether <paramref name="className"/> has a spells-known table (sorcerer, bard).</summary>
    public static bool HasKnownTable(string className) => KnownTable(className) != null;

    /// <summary>
    /// Base spells per day of <paramref name="spellLevel"/> at <paramref name="classLevel"/> (levels above 20 read the
    /// 20th row): <see cref="Dash"/> when the class cannot cast that level (or has no table, or the level is 0 or less),
    /// 0 for bonus spells only.
    /// </summary>
    public static int PerDay(string className, int classLevel, int spellLevel)
        => Read(PerDayTable(className), classLevel, spellLevel);

    /// <summary>
    /// Spells known of <paramref name="spellLevel"/> at <paramref name="classLevel"/> from the class's known table, before
    /// the minimum score and the bard's footnote (<see cref="BonusSpellRules.KnownFor"/>); <see cref="Dash"/> where the
    /// table has none or the class has no known table.
    /// </summary>
    public static int Known(string className, int classLevel, int spellLevel)
        => Read(KnownTable(className), classLevel, spellLevel);

    /// <summary>The highest spell level the class table gives at <paramref name="classLevel"/> (not a dash), or -1.</summary>
    public static int HighestSpellLevel(string className, int classLevel)
    {
        int[,] table = PerDayTable(className);
        if (table == null || classLevel < 1)
            return -1;
        for (int level = MaxSpellLevel; level >= 0; level--)
        {
            if (Read(table, classLevel, level) != Dash)
                return level;
        }
        return -1;
    }

    /// <summary>The highest spell level the class ever casts (wizard 9, bard 6, adept 5, paladin 4), or -1.</summary>
    public static int MaxSpellLevelFor(string className) => HighestSpellLevel(className, MaxClassLevel);
}
