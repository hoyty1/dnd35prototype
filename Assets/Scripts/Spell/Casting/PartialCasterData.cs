// ============================================================================
// D&D 3.5e Partial Caster Data — Ranger & Paladin Spell Progression
// Both use identical spell progression tables (PHB Table 3-12 p.43, Table 3-13 p.46; SpellSlotTables).
// Wisdom-based prepared divine casters, 1st-4th level spells only.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks spell slots for partial casters (Ranger and Paladin).
/// D&D 3.5e PHB: Both classes gain spellcasting at level 4 (0 spells per day: bonus spells only), with a base 1st-level
/// spell from 6th, 2nd-level spells from 8th, 3rd from 11th and 4th from 14th (CHR-129). Wisdom-based, prepared (like
/// Cleric); a Wisdom of 10 + the spell level is needed for any slot of that level (CHR-116).
/// </summary>
public class PartialCasterData
{
    public string ClassName { get; private set; }
    public int ClassLevel { get; private set; }
    public bool IsInitialized { get; private set; }

    /// <summary>Maximum spell slots per spell level (1-4). Index 0 unused.</summary>
    public int[] SlotsMax = new int[5]; // [0]=unused, [1]-[4] = spell levels 1-4

    /// <summary>Remaining spell slots per spell level.</summary>
    public int[] SlotsRemaining = new int[5];

    /// <summary>Prepared spell IDs per spell level.</summary>
    public List<string>[] PreparedSpells = new List<string>[5];

    /// <summary>The Wisdom score the slots were built from (the minimum-score test of each level, R2).</summary>
    public int KeyScore { get; private set; }

    // ============================== SPELL PROGRESSION TABLE ==============================
    // PHB Table 3-12 p.43 (paladin) and Table 3-13 p.46 (ranger), the same numbers: SpellSlotTables (batch 15 step 3,
    // CHR-129). A dash is no access; a 0 is bonus spells only (PHB p.44, p.48).

    /// <summary>
    /// Initialize the partial caster data for a given class and level.
    /// </summary>
    /// <param name="className">"Ranger" or "Paladin"</param>
    /// <param name="classLevel">Class level (1-20)</param>
    /// <param name="wisScore">The Wisdom score (CasterClassRegistry.KeyScore): bonus spells (PHB Table 1-1) and the
    /// minimum score of 10 + the spell level (PHB p.44, p.48; CHR-116)</param>
    public void Initialize(string className, int classLevel, int wisScore)
    {
        ClassName = className;
        ClassLevel = Mathf.Clamp(classLevel, 1, 20);
        KeyScore = wisScore;
        IsInitialized = true;

        for (int i = 0; i < 5; i++)
            PreparedSpells[i] = new List<string>();

        // The table's number (a 0 included) plus the Wisdom bonus spells, nothing at a dash or a level the score does
        // not reach (BonusSpellRules.SlotsFor).
        for (int spellLevel = 1; spellLevel <= 4; spellLevel++)
        {
            SlotsMax[spellLevel] = BonusSpellRules.SlotsFor(TableClass, ClassLevel, spellLevel, wisScore);
            SlotsRemaining[spellLevel] = SlotsMax[spellLevel];
        }

        Debug.Log($"[PartialCaster] {className} L{ClassLevel} initialized: " +
                  $"Slots=[{SlotsMax[1]}/{SlotsMax[2]}/{SlotsMax[3]}/{SlotsMax[4]}] WIS={wisScore}");
    }

    /// <summary>The class whose table is read (the ranger's and paladin's tables are the same).</summary>
    private string TableClass => string.IsNullOrEmpty(ClassName) ? "Ranger" : ClassName;

    /// <summary>Whether this partial caster has any spell slots available.</summary>
    public bool HasSpellcasting => IsInitialized && ClassLevel >= 4;

    /// <summary>Whether a specific spell level is accessible at current class level.</summary>
    public bool HasAccessToSpellLevel(int spellLevel)
    {
        if (!IsInitialized || spellLevel < 1 || spellLevel > 4) return false;
        return BonusSpellRules.CanCastLevel(TableClass, ClassLevel, spellLevel, KeyScore);
    }

    /// <summary>Get base slots (before bonus) at a spell level for a class level: -1 for a dash, 0 for bonus spells only.</summary>
    public static int GetBaseSlots(int classLevel, int spellLevel)
    {
        if (classLevel < 1 || classLevel > 20 || spellLevel < 1 || spellLevel > 4) return -1;
        return SpellSlotTables.PerDay("Ranger", classLevel, spellLevel);
    }

    /// <summary>Check if a prepared spell can be cast at the given level.</summary>
    public bool CanCast(int spellLevel)
    {
        if (spellLevel < 1 || spellLevel > 4) return false;
        return SlotsRemaining[spellLevel] > 0;
    }

    /// <summary>Spend a slot at the given spell level. Returns false if none available.</summary>
    public bool SpendSlot(int spellLevel)
    {
        if (spellLevel < 1 || spellLevel > 4) return false;
        if (SlotsRemaining[spellLevel] <= 0) return false;
        SlotsRemaining[spellLevel]--;
        return true;
    }

    /// <summary>Prepare a spell in a slot at the given level.</summary>
    public bool PrepareSpell(string spellId, int spellLevel)
    {
        if (string.IsNullOrEmpty(spellId) || spellLevel < 1 || spellLevel > 4) return false;
        if (SlotsMax[spellLevel] <= 0) return false;
        if (PreparedSpells[spellLevel].Count >= SlotsMax[spellLevel]) return false;

        PreparedSpells[spellLevel].Add(spellId);
        return true;
    }

    /// <summary>Get all prepared spell IDs at a given level.</summary>
    public List<string> GetPreparedSpellsAtLevel(int spellLevel)
    {
        if (spellLevel < 1 || spellLevel > 4) return new List<string>();
        return new List<string>(PreparedSpells[spellLevel]);
    }

    /// <summary>Get all prepared spell IDs across all levels.</summary>
    public List<string> GetAllPreparedSpellIds()
    {
        var all = new List<string>();
        for (int i = 1; i <= 4; i++)
            all.AddRange(PreparedSpells[i]);
        return all;
    }

    /// <summary>Clear all prepared spells (for re-preparation after rest).</summary>
    public void ClearPreparedSpells()
    {
        for (int i = 1; i <= 4; i++)
            PreparedSpells[i].Clear();
    }

    /// <summary>Refresh all spell slots to maximum (after rest).</summary>
    public void RefreshAllSlots()
    {
        for (int i = 1; i <= 4; i++)
            SlotsRemaining[i] = SlotsMax[i];
    }

    /// <summary>Get the highest spell level accessible at current class level.</summary>
    public int GetHighestSpellLevel()
    {
        for (int i = 4; i >= 1; i--)
        {
            if (HasAccessToSpellLevel(i)) return i;
        }
        return 0;
    }

    /// <summary>Whether this class uses partial caster progression.</summary>
    public static bool IsPartialCasterClass(string className)
        => CasterClassRegistry.IsKind(className, CasterKind.Partial);

    /// <summary>Whether a CharacterStats has a partial caster class.</summary>
    public static bool IsPartialCasterClass(CharacterStats stats)
    {
        if (stats == null) return false;
        return stats.HasClass("Ranger") || stats.HasClass("Paladin");
    }

    public string GetDebugSummary()
    {
        string slots = "";
        for (int i = 1; i <= 4; i++)
        {
            if (SlotsMax[i] > 0 || HasAccessToSpellLevel(i))
                slots += $" L{i}:{SlotsRemaining[i]}/{SlotsMax[i]}";
        }
        return $"{ClassName} L{ClassLevel}:{(string.IsNullOrEmpty(slots) ? " (no slots)" : slots)}";
    }
}
