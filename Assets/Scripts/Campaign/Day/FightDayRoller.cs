using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Rolls a fight day (gameplay loop step 22): three encounters, four from party level 3 on (the owner's decision W1), each from
/// the DMG's dungeon table of the party's level (p.77-81).
/// </summary>
public static class FightDayRoller
{
    /// <summary>Only one row of the tables names a creature the game lacks (ENC-005), so real dice never need this many.</summary>
    private const int MaxRolls = 20;

    /// <summary>
    /// The party's level: the average of its living members' levels (DMG p.48), rounded down like every fraction (PHB p.304; delegated
    /// RAW reading R30), at least 1. The dead among <paramref name="party"/> do not count.
    /// </summary>
    public static int PartyLevel(IEnumerable<CharacterStats> party) => PartyLevel(party.Where(member => !member.IsDead).Select(member => member.Level));

    /// <summary>The same from the members' levels. The one place that rounds a party's level, for the skirmish too.</summary>
    public static int PartyLevel(IEnumerable<int> levels)
    {
        int total = 0, count = 0;
        foreach (int level in levels)
        {
            total += level;
            count++;
        }
        return count == 0 ? 1 : Mathf.Max(1, total / count);
    }

    /// <summary>The number of fights in a day.</summary>
    public static int FightsFor(int partyLevel) => partyLevel >= 3 ? 4 : 3;

    /// <summary>A whole day, every encounter of it known to put all its creatures on the field.</summary>
    public static FightDay Roll(int number, int partyLevel)
    {
        if (!DungeonEncounterTableManager.IsLoaded)
            DungeonEncounterTableManager.LoadTables();

        var day = new FightDay { Number = number, PartyLevelAtRoll = partyLevel };
        int table = Mathf.Clamp(partyLevel, DungeonEncounterTableManager.MinLevel, DungeonEncounterTableManager.EffectiveMaxLevel);
        for (int fight = 1; fight <= FightsFor(partyLevel); fight++)
        {
            day.Fights.Add(new HeldEncounter
            {
                Id = $"day-{number}/fight-{fight}",
                TableLevel = table,
                Definition = RollWhole(table),
                SpawnSeed = Random.Range(int.MinValue, int.MaxValue)
            });
        }
        Debug.Log($"[FightDay] Day {number} rolled: {day.Fights.Count} fights on table {table} for party level {partyLevel}");
        return day;
    }

    /// <summary>
    /// An encounter that gives as many creatures as it says. A row that names a creature the game lacks is rolled again
    /// (delegated RAW reading R35, by analogy with the wandering monsters of DMG p.77).
    /// </summary>
    private static EncounterDefinition RollWhole(int table)
    {
        for (int roll = 0; roll < MaxRolls; roll++)
        {
            EncounterDefinition rolled = DungeonEncounterTableManager.GenerateRandomEncounter(table);
            if (rolled == null)
                continue;
            foreach (EncounterCreatureEntry entry in rolled.Entries)
                entry.CountExpression = null; // the count is rolled; nothing may roll it again
            DungeonEncounterSpawner.SpawnResult who = HeldEncounterTruth.Look(rolled);
            if (who.IsValid && who.Warnings.Count == 0 && who.Count == rolled.TotalCreatureCount)
                return rolled;
        }
        throw new InvalidOperationException($"{MaxRolls} rolls on dungeon table {table} gave no encounter whose creatures the game has");
    }
}
