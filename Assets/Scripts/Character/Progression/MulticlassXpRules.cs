using System;
using System.Collections.Generic;

/// <summary>
/// The XP penalty of an uneven multiclass character (PHB p.60, CHR-058): 20% less XP for each class that is two or more levels
/// below his highest class. The favored class is left out as if he did not have it; for a human or a half-elf (favored class
/// "Any") that is the highest class. The penalties add up.
/// </summary>
public static class MulticlassXpRules
{
    public const string AnyClass = "Any";
    private const int PercentPerClass = 20;

    /// <summary>
    /// The percentage of every XP award that is lost, 0 to 100. <paramref name="classLevels"/> holds class levels only, no racial
    /// Hit Dice (MM p.309). NPC classes count like any other (delegated RAW reading, 2026-12-28: DMG p.107 lets NPCs mix classes
    /// and exempts none). Without a favored class every class counts.
    /// </summary>
    public static int PenaltyPercent(IEnumerable<ClassLevelEntry> classLevels, string favoredClass)
    {
        var levels = new List<int>();
        bool any = string.Equals(favoredClass, AnyClass, StringComparison.OrdinalIgnoreCase);
        if (classLevels != null)
        {
            foreach (ClassLevelEntry entry in classLevels)
            {
                if (entry != null && entry.Level > 0 && (any || !string.Equals(entry.ClassName, favoredClass, StringComparison.OrdinalIgnoreCase)))
                    levels.Add(entry.Level);
            }
        }

        // Highest first. Of two classes tied for highest one is left out: the other then is the highest, so it does not matter which.
        levels.Sort((a, b) => b.CompareTo(a));
        if (any && levels.Count > 0)
            levels.RemoveAt(0);

        int behind = 0;
        for (int i = 1; i < levels.Count; i++)
        {
            if (levels[0] - levels[i] >= 2)
                behind++;
        }
        return Math.Min(100, behind * PercentPerClass);
    }

    /// <summary>What is left of an award after the penalty, rounded down (PHB p.304).</summary>
    public static int Reduce(int award, int penaltyPercent)
        => (int)((long)Math.Max(0, award) * (100 - penaltyPercent) / 100);

    /// <summary>The words of the character sheet and the level-up window.</summary>
    public static string Label(int penaltyPercent)
        => penaltyPercent > 0 ? $"-{penaltyPercent}% XP penalty" : "No XP penalty";
}
