#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// A fight day rolled ahead (FightDayRoller, HeldEncounter, HeldEncounterTruth; gameplay loop step 22): how many fights and
/// from which table, that no day has a fight without creatures or with too few, and that what is learned about a held fight is
/// true when it begins: preparing any row of the tables twice gives the same stat blocks and rolls nothing. Play only for
/// the skirmish party's level and for a held druid placed on the field with the wand whose charges are rolled there.
/// </summary>
public static class FightDayTests
{
    private const int SeedsPerLevel = 200;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== FIGHT DAY TESTS (gameplay loop step 22) ==========");

        NPCDatabase.Init();
        ClassRegistry.Init();
        DungeonEncounterTableManager.LoadTables();
        Random.State dice = Random.state;
        try
        {
            TestPartyLevel();
            TestDaysOfEveryLevel();
            TestRowWithoutCreature();
            TestLookTwice();
            TestDayStaysAsRolled();
            TestSpawnDice();

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Grid == null)
                Assert(false, "Placing a held fight needs Play mode with a scene GameManager and grid");
            else
                gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
                {
                    TestSkirmishLevel(gm);
                    TestWandCharges(gm);
                })));
        }
        finally
        {
            Random.state = dice;
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static List<CharacterStats> Party(params int[] levels)
        => levels.Select(l => new CharacterStats("Level " + l, l, "Fighter", 10, 10, 10, 10, 10, 10, l, 0, 0, 8, 1, 0, 6, 1, 10)).ToList();

    /// <summary>Runs <paramref name="body"/> without the several console lines for each creature prepared.</summary>
    private static void Quietly(Action body)
    {
        LogType filter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;
        try
        {
            body();
        }
        finally
        {
            Debug.unityLogger.filterLogType = filter;
        }
    }

    /// <summary>Everything in a value, field by field, down to plain values.</summary>
    private static string Dump(object value, int depth = 0)
    {
        switch (value)
        {
            case null: return "null";
            case string text: return "\"" + text + "\"";
            case UnityEngine.Object o: return o.name;
            case Delegate d: return d.Method.Name;
            case IDictionary map: return "{" + string.Join(",", map.Keys.Cast<object>().Select(k => k + ":" + Dump(map[k], depth + 1))) + "}";
            case IEnumerable list: return "[" + string.Join(",", list.Cast<object>().Select(x => Dump(x, depth + 1))) + "]";
        }
        Type type = value.GetType();
        if (type.IsPrimitive || type.IsEnum)
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        if (depth > 12)
            throw new InvalidOperationException("A stat block refers back to itself at " + type.Name);
        return type.Name + "(" + string.Join(";", type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Select(f => f.Name + "=" + Dump(f.GetValue(value), depth + 1))) + ")";
    }

    /// <summary>The stat blocks as text; a spawn's own id, new each time, is left out.</summary>
    private static string Dump(DungeonEncounterSpawner.SpawnResult who)
        => string.Join("\n", who.Definitions.Select(d => Dump((object)d).Replace(d.Id, "ID")));

    private static HeldEncounter Held(int level, int roll, int seed = 0)
        => new HeldEncounter { TableLevel = level, Definition = DungeonEncounterTableManager.GenerateEncounterForRoll(level, roll), SpawnSeed = seed };

    private static string Describe(FightDay day)
        => string.Join(" | ", day.Fights.Select(f => f.Id + " table " + f.TableLevel + " seed " + f.SpawnSeed + ": "
            + string.Join(", ", f.Definition.Entries.Select(e => e.DisplayName)) + " = " + string.Join(", ", HeldEncounterTruth.Look(f).Definitions.Select(d => d.Name))));

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestPartyLevel()
    {
        foreach ((int[] levels, int level, int fights) in new[]
                 {
                     (new[] { 1, 1, 1, 1 }, 1, 3), (new[] { 2, 2, 2, 2 }, 2, 3), (new[] { 3, 3, 2, 2 }, 2, 3), (new[] { 3, 3, 3, 2 }, 2, 3),
                     (new[] { 3, 3, 3, 3 }, 3, 4), (new[] { 4, 4, 4, 3 }, 3, 4), (new[] { 1, 1, 2 }, 1, 3), (new[] { 8 }, 8, 4),
                 })
        {
            int got = FightDayRoller.PartyLevel(Party(levels));
            FightDay day = null;
            Quietly(() => day = FightDayRoller.Roll(4, got));
            Assert(got == level && FightDayRoller.FightsFor(got) == fights && day.Number == 4 && day.PartyLevelAtRoll == level && day.Fought == 0
                   && day.Fights.Count == fights && day.Fights.All(f => f.TableLevel == level),
                $"Levels {string.Join(", ", levels)}: party level {level}, {fights} fights from table {level}", $"({got}, {day.Fights.Count} fights, tables {string.Join(",", day.Fights.Select(f => f.TableLevel))})");
            Assert(day.Fights.Select(f => f.Id).SequenceEqual(Enumerable.Range(1, fights).Select(n => "day-4/fight-" + n)), "Each fight has an id of its own", string.Join(", ", day.Fights.Select(f => f.Id)));
        }
        Assert(FightDayRoller.PartyLevel(Party()) == 1, "Nobody at all counts as level 1");
    }

    /// <summary>The skirmish goes by the same number: its encounter list, whose level opens the DMG tables' screen, and GameManager.</summary>
    private static void TestSkirmishLevel(GameManager gm)
    {
        foreach ((int last, int level) in new[] { (3, 1), (1, 1) }) // 1.5 was 2 when a half went to the even number
        {
            gm.Harness_SetupPartyFromCreation(new[] { ReadyMadeCharacters.Get("Fighter", 1), ReadyMadeCharacters.Get("Rogue", 1), ReadyMadeCharacters.Get("Cleric", 1), ReadyMadeCharacters.Get("Wizard", last) });
            gm.PromptEncounterSelection();
            string levels = string.Join(", ", gm.PCs.Select(c => c.Stats.Level));
            Assert(levels == "1, 1, 1, " + last && gm.GetCurrentPartyAverageLevel() == level && gm.EncounterSelectionUI.Harness_PartyLevel == level,
                $"A skirmish party of levels 1, 1, 1, {last} is of level {level}", $"({levels}: game {gm.GetCurrentPartyAverageLevel()}, list {gm.EncounterSelectionUI.Harness_PartyLevel})");
        }
    }

    private static void TestDaysOfEveryLevel()
    {
        List<NPCDefinition> known = NPCDatabase.AllNPCs.ToList();
        var bad = new List<string>();
        var spawnSeeds = new HashSet<int>();
        int fights = 0;
        Quietly(() =>
        {
            for (int level = 1; level <= 8; level++)
            {
                for (int seed = 1; seed <= SeedsPerLevel; seed++)
                {
                    Random.InitState(level * 1000 + seed);
                    FightDay day = FightDayRoller.Roll(seed, level);
                    if (day.Fights.Count != (level >= 3 ? 4 : 3))
                        bad.Add($"level {level}, seed {seed}: {day.Fights.Count} fights");
                    foreach (HeldEncounter f in day.Fights)
                    {
                        fights++;
                        spawnSeeds.Add(f.SpawnSeed);
                        DungeonEncounterSpawner.SpawnResult who = HeldEncounterTruth.Look(f);
                        if (who.Count == 0 || who.Definitions.Count != f.Definition.Entries.Sum(e => e.Count) || who.Warnings.Count > 0
                            || f.Definition.Entries.Any(e => e.Count < 1 || e.CountExpression != null || e.MixedKindSets != null))
                            bad.Add($"level {level}, seed {seed}, {f.Id}: {f.Definition.GetPreview()}");
                    }
                }
            }
        });
        Assert(bad.Count == 0 && fights == SeedsPerLevel * (2 * 3 + 6 * 4), $"{SeedsPerLevel} days at each level 1 to 8: no empty or short fight, and no dice left in one", $"{fights} fights, {bad.Count} bad: " + string.Join(" | ", bad.Take(5)));
        Assert(spawnSeeds.Count > fights * 0.99, "Each fight has a spawn seed of its own", $"{spawnSeeds.Count} of {fights}");
        Assert(NPCDatabase.AllNPCs.SequenceEqual(known), "Neither rolling nor looking leaves a creature in the list", NPCDatabase.AllNPCs.Count() + " of " + known.Count);
    }

    private static void TestRowWithoutCreature()
    {
        // Level 6, d% 53: the half-dragon, whom the game lacks (ENC-005).
        Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        var forced = new Queue<int>();
        int always = 0, rolls = 0;
        ScenarioHooks.RollFilter = (sides, context, natural) =>
        {
            if (sides != 100)
                return natural;
            rolls++;
            return forced.Count > 0 ? forced.Dequeue() : always > 0 ? always : natural;
        };
        try
        {
            Quietly(() =>
            {
                foreach (int roll in new[] { 53, 54, 15, 16, 53, 17, 18 })
                    forced.Enqueue(roll);
                FightDay day = FightDayRoller.Roll(1, 6);
                Assert(day.Fights.Count == 4 && rolls == 7 && day.Fights.All(f => HeldEncounterTruth.Look(f).Count > 0), "A row whose creature the game lacks is rolled again, until another comes", $"{rolls} rolls; {Describe(day)}");

                always = 53;
                rolls = 0;
                string error = null;
                try
                {
                    FightDayRoller.Roll(1, 6);
                }
                catch (InvalidOperationException e)
                {
                    error = e.Message;
                }
                Assert(error != null && rolls == 20, "Tables that give nothing else are an error after 20 rolls, not an empty fight", $"{rolls} rolls, {error ?? "no error"}");
            });
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
        }
    }

    private static void TestLookTwice()
    {
        List<NPCDefinition> known = NPCDatabase.AllNPCs.ToList();
        var differ = new List<string>();
        int rows = 0, creatures = 0;
        bool diceTouched = false, source = false;
        string templates = null, after = null;
        Quietly(() =>
        {
            templates = Dump(known);
            for (int level = 1; level <= 8; level++)
            {
                foreach (DungeonEncounterTableEntry row in DungeonEncounterTableManager.GetTable(level).Entries.Where(r => !r.IsCascade))
                {
                    var held = new HeldEncounter { Definition = row.ToEncounterDefinition() };
                    Random.InitState(1);
                    Random.State before = Random.state;
                    DungeonEncounterSpawner.SpawnResult one = HeldEncounterTruth.Look(held);
                    diceTouched |= !Random.state.Equals(before);
                    Random.InitState(2); // other dice: a block that rolls anything would differ
                    DungeonEncounterSpawner.SpawnResult two = HeldEncounterTruth.Look(held);
                    source |= one.Source != null;
                    rows++;
                    creatures += one.Count;
                    if (Dump(one) != Dump(two))
                        differ.Add(level + "/" + row.MinRoll + " " + row.Description);
                }
            }
            after = Dump(known);
        });
        Assert(rows == 238 && creatures > rows && differ.Count == 0, "Looked at twice, every row of the tables gives equal stat blocks", $"{rows} rows, {creatures} creatures; {string.Join(" | ", differ.Take(5))}");
        Assert(!diceTouched, "Looking rolls no die");
        Assert(!source, "A look does not hand out the row's text");
        Assert(NPCDatabase.AllNPCs.SequenceEqual(known) && after == templates, "The creature list is as it was, every block of it");

        // The text of a row is not who comes, the look is (level 1 has "1d4" rows; what they gave is fixed).
        HeldEncounter rats = null;
        Quietly(() => rats = Held(1, DungeonEncounterTableManager.GetTable(1).Entries.First(r => !r.IsCascade && r.Creatures[0].CountExpression != null).MinRoll));
        int count = rats.Definition.Entries.Sum(e => e.Count);
        Assert(HeldEncounterTruth.Look(rats).Count == count, "A look tells the number that was rolled, not the row's dice", $"{rats.Definition.Name}: {count}");
        // Control: the comparison sees a difference of one hit point.
        DungeonEncounterSpawner.SpawnResult a = HeldEncounterTruth.Look(rats), b = HeldEncounterTruth.Look(rats);
        b.Definitions[0].BaseHitDieHP++;
        Assert(Dump(a) != Dump(b) && Dump(a) == Dump(HeldEncounterTruth.Look(rats)), "Control: one hit point more is seen, and changing a look's block changes nobody else's");
    }

    private static void TestDayStaysAsRolled()
    {
        Quietly(() =>
        {
            Random.InitState(22);
            string first = Describe(FightDayRoller.Roll(3, 2));
            Random.InitState(22);
            var campaign = new CampaignState { NextDay = FightDayRoller.Roll(3, FightDayRoller.PartyLevel(Party(3, 3, 3, 2))) };
            string rolled = Describe(campaign.NextDay);
            Assert(rolled == first, "The same dice give the same day", rolled + " / " + first);

            // The last hero reaches 3rd level at noon: from now on it is table 3 and four fights, but not today.
            int level = FightDayRoller.PartyLevel(Party(3, 3, 3, 3));
            campaign.Clock.Advance(4 * SpellDurationRules.RoundsPerHour, TimeReason.Break);
            Assert(level == 3 && FightDayRoller.FightsFor(level) == 4 && campaign.NextDay.Fights.Count == 3 && campaign.NextDay.PartyLevelAtRoll == 2 && Describe(campaign.NextDay) == rolled,
                "A level gained after the roll changes neither the number of fights nor who waits there", Describe(campaign.NextDay));

            campaign.ClearHistory();
            Assert(campaign.NextDay == null, "A campaign that starts over has no day rolled");
        });
    }

    private static void TestSpawnDice()
    {
        var held = new HeldEncounter { SpawnSeed = 77 };
        Random.InitState(5);
        Random.State before = Random.state;
        int one = held.WithSpawnDice(() => Random.Range(0, 1000000));
        bool kept = Random.state.Equals(before);
        Random.InitState(6);
        int two = held.WithSpawnDice(() => Random.Range(0, 1000000));
        Assert(one == two && kept, "The spawn dice are the same each time, and the game's own go on where they were", $"{one}, {two}, kept {kept}");

        before = Random.state;
        bool threw = false;
        try
        {
            held.WithSpawnDice<int>(() => throw new InvalidOperationException("a spawn that fails"));
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }
        Assert(threw && Random.state.Equals(before), "Also after a spawn that fails");
    }

    /// <summary>
    /// The druid of level 6, d% 89-90 has a wand of cure light wounds (DMG p.117). Its charges are rolled when he is placed on
    /// the field, the one die of a spawn that is known.
    /// </summary>
    private static void TestWandCharges(GameManager gm)
    {
        List<NPCDefinition> known = NPCDatabase.AllNPCs.ToList();
        HeldEncounter held = null;
        string Place(int seed, int outside, out bool kept, out int charges)
        {
            held.SpawnSeed = seed;
            Random.InitState(outside);
            Random.State before = Random.state;
            DungeonEncounterSpawner.SpawnResult who = DungeonEncounterSpawner.PrepareEncounter(held.Definition);
            bool started = held.WithSpawnDice(() => gm.StartDungeonEncounterFromResult(who));
            kept = Random.state.Equals(before);
            List<CharacterController> foes = gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();
            List<int> wands = foes.SelectMany(n => n.InventoryComp.CharacterInventory.GeneralSlots).Where(i => i != null && i.IsWand).Select(i => i.CurrentCharges).ToList();
            charges = started && wands.Count == 1 ? wands[0] : -1;
            string names = string.Join(", ", foes.Select(n => n.Stats.CharacterName));
            foreach (CharacterController n in foes)
            {
                gm.Grid.ClearCreatureOccupancy(n);
                n.gameObject.SetActive(false);
            }
            return names;
        }

        try
        {
            Quietly(() =>
            {
                held = Held(6, 89);
                string look = string.Join(", ", HeldEncounterTruth.Look(held).Definitions.Select(d => d.Name));
                string names = Place(77, 1, out bool kept1, out int one);
                Place(77, 2, out bool kept2, out int two);
                Assert(names == look && names.Contains("Druid"), "Who takes the field is who the look told", $"({names} / {look})");
                Assert(one >= 1 && one <= 50 && one == two, "The same seed gives the wand the same charges, whatever the game rolled before", $"({one}, {two})");
                Assert(kept1 && kept2, "Placing a held fight leaves the game's dice where they were");
                var seen = new HashSet<int>();
                for (int seed = 1; seed <= 6; seed++)
                {
                    Place(seed, 1, out _, out int charges);
                    seen.Add(charges);
                }
                Assert(seen.Count > 1 && !seen.Contains(-1), "Control: other seeds give other charges", $"({string.Join(", ", seen)})");
            });
        }
        finally
        {
            gm.PrepareDungeonEncounter(new EncounterDefinition("Nobody")); // the last druid's spawn entries go
        }
        Assert(NPCDatabase.AllNPCs.SequenceEqual(known), "No creature of a held fight is left in the list");
    }
}
}
#endif
