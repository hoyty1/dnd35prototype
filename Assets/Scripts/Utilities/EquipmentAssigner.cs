using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Assigns equipment to NPCs based on template data (D&D 3.5e DMG Chapter 4).
/// Converts template equipment lists to actual game items and calculates wealth totals.
/// </summary>
public static class EquipmentAssigner
{
    /// <summary>
    /// Calculate total equipment value from a template's equipment list.
    /// </summary>
    public static int CalculateEquipmentValue(List<EquipmentItem> equipment)
    {
        if (equipment == null) return 0;
        int total = 0;
        foreach (var item in equipment)
            total += item.ValueGP;
        return total;
    }

    /// <summary>
    /// Check if total equipment value is within expected wealth for level.
    /// Returns the gear value of an NPC of the given level per DMG Table 4-23 (p.127), not the player characters' wealth of
    /// Table 5-1.
    /// </summary>
    public static int GetExpectedWealthByLevel(int level)
    {
        // DMG Table 4-23: NPC Gear Value (p.127)
        switch (level)
        {
            case 1: return 900;
            case 2: return 2000;
            case 3: return 2500;
            case 4: return 3300;
            case 5: return 4300;
            case 6: return 5600;
            case 7: return 7200;
            case 8: return 9400;
            case 9: return 12000;
            case 10: return 16000;
            case 11: return 21000;
            case 12: return 27000;
            case 13: return 35000;
            case 14: return 45000;
            case 15: return 59000;
            case 16: return 77000;
            case 17: return 100000;
            case 18: return 130000;
            case 19: return 170000;
            case 20: return 220000;
            default:
                if (level < 1) return 0;
                return 220000; // Cap at L20 value
        }
    }

    /// <summary>
    /// Get number of magic items expected for an NPC of this level (rough guide).
    /// </summary>
    public static int GetExpectedMagicItemCount(int level)
    {
        if (level <= 2) return 0;
        if (level <= 5) return 2;
        if (level <= 10) return 4;
        if (level <= 15) return 6;
        return 8;
    }

    /// <summary>
    /// Count magical items in an equipment list.
    /// </summary>
    public static int CountMagicItems(List<EquipmentItem> equipment)
    {
        if (equipment == null) return 0;
        int count = 0;
        foreach (var item in equipment)
            if (item.IsMagical) count++;
        return count;
    }

    /// <summary>
    /// Get a human-readable equipment summary string.
    /// </summary>
    public static string GetEquipmentSummary(NPCTemplate template)
    {
        if (template == null || template.Equipment == null || template.Equipment.Count == 0)
            return "No equipment";

        var sb = new System.Text.StringBuilder();
        foreach (var item in template.Equipment)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(item.ItemName);
            if (item.IsMagical) sb.Append("*");
        }
        sb.Append($" (Total: {template.TotalWealthGP}gp)");
        return sb.ToString();
    }
}
