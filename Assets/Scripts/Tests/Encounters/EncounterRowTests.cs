using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Encounters
{
    /// <summary>
    /// Every row of the DMG dungeon encounter tables, levels 1-8 (DMG p.79-80), spawns all its creatures (ENC-002), the
    /// right ones (ENC-003) and a mixed group mixed (ENC-027), through the CSV tables and
    /// DungeonEncounterSpawner.PrepareEncounter; every id of the hard-coded fallback tables is registered; and a d% result
    /// that points to another table is rolled on there, however many come in a row (DMG p.78; ENC-007).
    /// </summary>
    public static class EncounterRowTests
    {
        private static int _passed;
        private static int _failed;

        /// <summary>
        /// The rows whose creature has no NPC entry yet: "level/first roll". A row listed here must still be missing, so the
        /// step that adds the creature removes it. 6/53: the half-dragon 4th-level fighter (MM p.146; ENC-005).
        /// </summary>
        private static readonly string[] NoEntryYet = { "6/53" };

        /// <summary>Rows whose name is a plural, a size variant, a race or a compound: the creatures DMG p.79-80 prints.</summary>
        private static readonly (int Level, int Roll, string Ids)[] Golden =
        {
            (1, 51, "skeleton_human_warrior"), (1, 81, "stirge"),
            (3, 39, "gnoll"), (3, 51, "krenshar"), (3, 73, "stirge"), (3, 83, "zombie_troglodyte"), (3, 89, "monstrous_scorpion_medium"),
            (4, 41, "ghoul"), (4, 48, "grimlock"), (4, 74, "troglodyte"), (4, 79, "worg"), (4, 86, "monstrous_centipede_large"),
            (4, 89, "monstrous_spider_large"),
            (5, 15, "bugbear"), (5, 24, "dire_bat"), (5, 27, "doppelganger"), (5, 34, "ettercap,monstrous_spider_medium"),
            (5, 48, "wererat,dire_rat"), (5, 54, "ogre"), (5, 72, "vargouille"), (5, 85, "monstrous_scorpion_large"), (5, 87, "human_monk_5"),
            (6, 15, "cockatrice"), (6, 46, "gnoll,hyena"), (6, 49, "grick"), (6, 68, "shadow"), (6, 76, "troglodyte,monitor_lizard"),
            (7, 32, "violet_fungus,shrieker"), (7, 50, "weretiger"), (7, 52, "manticore"), (7, 57, "minotaur"),
            (7, 66, "flamebrother_salamander"), (7, 83, "wight"),
            (8, 13, "barghest"), (8, 18, "gauth"), (8, 36, "formian_taskmaster,human_warrior Barbarian 5"), (8, 43, "ghast,ghoul"),
            (8, 57, "mummy"), (8, 70, "skeleton_advanced_megaraptor"), (8, 76, "troll"), (8, 87, "giant_stag_beetle"),
        };

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;
            Debug.Log("====== ENCOUNTER ROW TESTS (DMG p.79-80) ======");

            NPCDatabase.Init();
            ClassRegistry.Init();
            if (!DungeonEncounterTableManager.IsLoaded || !DungeonEncounterTableManager.IsCSVLoaded)
            {
                DungeonEncounterTableManager.Reset();
                DungeonEncounterTableManager.LoadTables();
            }

            TestEveryRowSpawnsWhole();
            TestGoldenRows();
            TestFallbackIds();
            TestNameResolution();
            TestHumanNpcRows();
            TestMixedMephits();
            TestRedirectsRollOn();
            TestEveryRollEndsOnARow();
            TestGuard();

            Debug.Log($"====== EncounterRowTests Results: {_passed} passed, {_failed} failed ======");
        }

        private static void Assert(bool condition, string name, string detail = "")
        {
            if (condition)
            {
                _passed++;
                Debug.Log("  PASS: " + name);
            }
            else
            {
                _failed++;
                Debug.LogError("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
            }
        }

        private static string Describe(EncounterCreatureEntry e)
            => e.BaseCreatureId + (e.HasClassLevels ? " " + e.TemplateClass + " " + e.TemplateLevel : "");

        private static void TestEveryRowSpawnsWhole()
        {
            Assert(DungeonEncounterTableManager.IsCSVLoaded, "The tables come from the CSV");
            int rows = 0;
            var broken = new List<string>();
            var missing = new List<string>();
            for (int level = 1; level <= 8; level++)
            {
                foreach (DungeonEncounterTableEntry row in DungeonEncounterTableManager.GetTable(level).Entries)
                {
                    if (row.IsCascade)
                        continue;
                    rows++;
                    string key = level + "/" + row.MinRoll;
                    EncounterDefinition e = row.ToEncounterDefinition();
                    DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(e);
                    try
                    {
                        if (spawn.Count == 0)
                            missing.Add(key);
                        if (!NoEntryYet.Contains(key)
                            && (spawn.Warnings.Count > 0 || spawn.Count != e.TotalCreatureCount || row.Creatures.Any(c => !NPCDatabase.Contains(c.BaseCreatureId))))
                            broken.Add(key + " " + row.Description + " (" + string.Join("; ", spawn.Warnings) + ")");
                    }
                    finally
                    {
                        DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                    }
                }
            }
            Assert(rows == 238, "The eight tables have 238 encounter rows (DMG p.79-80)", rows.ToString());
            Assert(broken.Count == 0, "Every row spawns every creature it names", string.Join(" | ", broken));
            Assert(missing.SequenceEqual(NoEntryYet), "Only the rows with no NPC entry yet spawn nothing", string.Join(", ", missing));
        }

        private static void TestGoldenRows()
        {
            foreach ((int level, int roll, string ids) in Golden)
            {
                DungeonEncounterTableEntry row = DungeonEncounterTableManager.GetTable(level).Entries.FirstOrDefault(e => e.MatchesRoll(roll));
                string got = row == null ? "no row" : string.Join(",", row.Creatures.Select(Describe));
                Assert(got == ids, $"Level {level}, d% {roll}: {row?.Description} is {ids}", got);
            }
        }

        private static void TestFallbackIds()
        {
            var bad = new List<string>();
            foreach (DungeonEncounterTable table in DungeonEncounterTableData.BuildAllTables().Values)
                foreach (DungeonEncounterTableEntry row in table.Entries)
                    bad.AddRange(row.Creatures.Where(c => !NPCDatabase.Contains(c.BaseCreatureId)).Select(c => table.DungeonLevel + "/" + row.MinRoll + " " + c.BaseCreatureId));
            Assert(bad.Count == 0, "Every creature of the hard-coded fallback tables is registered", string.Join(", ", bad));
        }

        private static void TestNameResolution()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "goblin warrior", "goblin" }, { "phantom", "no_such_npc" } };
            foreach ((string name, string id) in new[]
                     {
                         ("ogres", "ogre"), ("Stirges", "stirge"), ("mummies", "mummy"), ("giant stag beetles", "giant_stag_beetle"),
                         ("goblin warriors", "goblin"), ("ogre", "ogre"), ("no such creatures", null), ("phantoms", null), ("human", null), ("", null),
                     })
            {
                string got = DungeonEncounterTableData.ResolveCreatureName(name, map);
                Assert(got == id, $"\"{name}\" resolves to {id ?? "nothing"}", got ?? "null");
            }
        }

        private static void TestHumanNpcRows()
        {
            DungeonEncounterSpawner.SpawnResult monkRow = DungeonEncounterSpawner.PrepareEncounter(DungeonEncounterTableManager.GenerateEncounterForRoll(5, 87));
            DungeonEncounterSpawner.SpawnResult barbarianRow = DungeonEncounterSpawner.PrepareEncounter(DungeonEncounterTableManager.GenerateEncounterForRoll(8, 36));
            try
            {
                NPCDefinition monk = monkRow.Definitions.FirstOrDefault();
                Assert(monkRow.Count == 1 && monk.CharacterClass == "Monk" && monk.Level == 5 && monk.HitDice == 5 && monk.BaseHitDieHP == 31
                       && monk.EquipmentIds.All(e => e.Slot != EquipSlot.Armor),
                    "The human monk row is the DMG p.118 sample: monk 5, 31 hp, no armor", monk == null ? "none" : monk.Name + " " + monk.HitDice + " HD, " + monk.BaseHitDieHP + " hp");
                NPCDefinition barbarian = barbarianRow.Definitions.FirstOrDefault(d => d.CharacterClass == "Barbarian");
                Assert(barbarian != null && barbarian.RaceName == "Human" && barbarian.Level == 5 && barbarian.HitDice == 5,
                    "The taskmaster's human is a barbarian 5 of 5 Hit Dice: the class replaces the warrior's (MM p.290)",
                    string.Join(", ", barbarianRow.Definitions.Select(d => d.Name + " " + d.HitDice + " HD")));
            }
            finally
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(monkRow);
                DungeonEncounterSpawner.CleanupSpawnEntries(barbarianRow);
            }
        }

        private static void TestMixedMephits()
        {
            string[][] sets = DungeonEncounterTableData.MixedKinds["mephit"];
            string[] kinds = sets.SelectMany(s => s).Distinct().ToArray();
            Assert(kinds.Length == 10 && kinds.All(NPCDatabase.Contains), "The ten mephit kinds of MM p.180-185 are registered");
            Assert(sets.Any(s => new[] { "water_mephit", "ooze_mephit", "ice_mephit" }.All(s.Contains)), "Water, ooze and ice keep company (MM p.181)");

            var seen = new HashSet<string>();
            var counts = new HashSet<int>();
            var bad = new List<string>();
            for (int i = 0; i < 200; i++)
            {
                EncounterDefinition e = DungeonEncounterTableManager.GenerateEncounterForRoll(6, 64);
                List<string> ids = e.Entries.SelectMany(x => Enumerable.Repeat(x.BaseCreatureId, x.Count)).ToList();
                counts.Add(ids.Count);
                seen.UnionWith(ids);
                if (ids.Count < 2 || ids.Count > 4 || ids.Distinct().Count() < 2 || !sets.Any(s => ids.All(s.Contains)))
                    bad.Add(string.Join("+", ids));
            }
            Assert(bad.Count == 0, "Level 6, d% 64-65: 1d3+1 mephits of at least two kinds, all from one set (DMG p.80, MM p.181)", string.Join(" | ", bad.Take(5)));
            Assert(counts.SetEquals(new[] { 2, 3, 4 }) && seen.SetEquals(kinds), "200 rolls give every count and all ten kinds",
                string.Join(",", counts) + "; " + string.Join(",", seen));

            List<string> mob = EncounterCreatureEntry.DrawMixedKinds(sets, 12);
            Assert(mob.Count == 12 && mob.GroupBy(id => id).All(g => g.Count() == 3) && sets.Any(s => mob.All(s.Contains)), "A group larger than its set repeats a kind only after all of the set have come up", string.Join(",", mob));

            // A mixed group takes several places in the encounter: a companion after it must still find its NPC.
            var row = new DungeonEncounterTableEntry { MinRoll = 1, MaxRoll = 1 };
            row.Creatures.Add(new EncounterCreatureEntry(sets[0][0], 3) { MixedKindSets = sets });
            row.Creatures.Add(new EncounterCreatureEntry("lizardfolk", "Druid", 5, 2));
            row.Creatures.Add(new EncounterCreatureEntry("crocodile") { CompanionOfEntry = 1 });
            EncounterDefinition mixed = row.ToEncounterDefinition();
            EncounterCreatureEntry croc = mixed.Entries.Last();
            Assert(mixed.Entries.Count == 5 && mixed.TotalCreatureCount == 7 && croc.Count == 2 && mixed.Entries[croc.CompanionOfEntry].BaseCreatureId == "lizardfolk",
                "A companion after a mixed group still goes with its NPC, one each", mixed.GetPreview());
            Assert(row.Creatures.Count == 3 && row.Creatures[0].Count == 3 && row.Creatures[0].MixedKindSets == sets, "Rolling leaves the table row unchanged");
        }

        // ── Results that point to another table (gameplay loop step 21, ENC-007) ──

        /// <summary>The row the table of <paramref name="level"/> gives for a d% result.</summary>
        private static DungeonEncounterTableEntry RowAt(int level, int roll)
            => DungeonEncounterTableManager.GetTable(level).Entries.First(e => e.MatchesRoll(roll));

        /// <summary>
        /// Runs <paramref name="roll"/> with its d% results taken from <paramref name="forced"/> in order (natural ones after
        /// them) and returns how many d% were rolled. Dice of more than 20 sides that are no d% are the guard's draw; they go
        /// to <paramref name="draws"/> as (sides, result), and <paramref name="drawn"/> forces the result when it is above 0.
        /// </summary>
        private static int Percentiles(Action roll, int[] forced, List<(int Sides, int Result)> draws, int drawn = 0)
        {
            Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
            int count = 0;
            ScenarioHooks.RollFilter = (sides, context, natural) =>
            {
                if (sides == 100)
                {
                    count++;
                    return count <= forced.Length ? forced[count - 1] : natural;
                }
                if (sides <= 20)
                    return natural;
                int result = drawn > 0 ? drawn : natural;
                draws.Add((sides, result));
                return result;
            };
            try
            {
                roll();
            }
            finally
            {
                ScenarioHooks.RollFilter = saved;
            }
            return count;
        }

        private static void TestRedirectsRollOn()
        {
            // Start level, the d% results, and the level whose table the last one is read on.
            foreach ((int start, int[] rolls, int end) in new[]
                     {
                         (5, new[] { 50 }, 5), (5, new[] { 95, 5, 50 }, 5), (5, new[] { 95, 95, 5, 50 }, 6), (5, new[] { 5, 5, 5, 95, 60 }, 3),
                         (6, new[] { 95, 5, 95, 5, 95, 5, 95, 30 }, 7), (1, new[] { 95, 95, 5, 5, 70 }, 1), (8, new[] { 95, 91, 100, 96, 50 }, 8),
                     })
            {
                var draws = new List<(int, int)>();
                EncounterDefinition e = null;
                int count = Percentiles(() => e = DungeonEncounterTableManager.GenerateRandomEncounter(start), rolls, draws);
                string want = RowAt(end, rolls[rolls.Length - 1]).Description;
                Assert(e != null && e.Name == want && count == rolls.Length && draws.Count == 0,
                    $"Level {start}, d% {string.Join(", ", rolls)}: {rolls.Length - 1} other tables, then level {end}'s {want}", $"{e?.Name}, {count} d%, {draws.Count} draws");
            }

            // The first d% given: the rest are rolled, and go on in the same way.
            var none = new List<(int, int)>();
            EncounterDefinition given = null;
            int after = Percentiles(() => given = DungeonEncounterTableManager.GenerateEncounterForRoll(5, 95), new[] { 95, 5, 5, 50 }, none);
            Assert(given != null && given.Name == RowAt(5, 50).Description && after == 4 && none.Count == 0, "A given first result of 95 rolls on four times", $"{given?.Name}, {after} d%");
        }

        private static void TestEveryRollEndsOnARow()
        {
            const int Rolls = 10000;
            UnityEngine.Random.State dice = UnityEngine.Random.state;
            bool logs = Debug.unityLogger.logEnabled;
            var report = new List<string>();
            var wrong = new List<string>();
            int draws = 0, longest = 0;
            int[] deep = new int[9];
            Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
            var percentiles = new List<int>();
            ScenarioHooks.RollFilter = (sides, context, natural) =>
            {
                if (sides == 100) percentiles.Add(natural);
                else if (sides > 20) draws++;
                return natural;
            };
            try
            {
                UnityEngine.Random.InitState(21);
                Debug.unityLogger.logEnabled = false; // several lines for each of the 80,000 rolls
                for (int level = 1; level <= 8; level++)
                {
                    for (int i = 0; i < Rolls; i++)
                    {
                        percentiles.Clear();
                        EncounterDefinition e = DungeonEncounterTableManager.GenerateRandomEncounter(level);

                        // The same d% results followed through the tables by hand.
                        int at = level;
                        for (int k = 0; k < percentiles.Count - 1; k++)
                            at = Mathf.Clamp(at + (percentiles[k] <= 10 ? -1 : 1), 1, 8);
                        DungeonEncounterTableEntry row = percentiles.Count == 0 ? null : RowAt(at, percentiles[percentiles.Count - 1]);
                        if (e == null || row == null || row.IsCascade || e.Name != row.Description)
                            wrong.Add($"{level}: {string.Join(",", percentiles)} gave {e?.Name ?? "nothing"}");
                        if (percentiles.Count > 3) deep[level]++;
                        longest = Mathf.Max(longest, percentiles.Count);
                    }
                }
            }
            finally
            {
                Debug.unityLogger.logEnabled = logs;
                ScenarioHooks.RollFilter = saved;
                UnityEngine.Random.state = dice;
            }
            for (int level = 1; level <= 8; level++)
                report.Add(level + ": " + deep[level]);
            Assert(wrong.Count == 0, $"{Rolls} rolls on each table: every encounter is the row of its last d%", wrong.Count + ": " + string.Join(" | ", wrong.Take(5)));
            Assert(draws == 0, $"None of them comes from the guard (at most {longest} d% for one encounter)", draws.ToString());
            Assert(deep.Skip(1).All(n => n > 0), "Every table has encounters behind three other tables or more (" + string.Join(", ", report) + ")");
        }

        private static void TestGuard()
        {
            // Never seen with real dice: 50 results in a row that point elsewhere. Level 8's 91-100 row leads back to level 8.
            int[] always = Enumerable.Repeat(95, 200).ToArray();
            foreach ((int drawn, int percentile) in new[] { (1, 11), (40, 50), (80, 90) })
            {
                var draws = new List<(int Sides, int Result)>();
                EncounterDefinition e = null;
                int count = Percentiles(() => e = DungeonEncounterTableManager.GenerateRandomEncounter(8), always, draws, drawn);
                Assert(count == DungeonEncounterTableManager.MaxCascadeDepth && draws.Count == 1 && draws[0].Sides == 80 && e != null && e.Name == RowAt(8, percentile).Description,
                    $"After {DungeonEncounterTableManager.MaxCascadeDepth} other tables a creature row is drawn by its share of the d%: {drawn} of 80 is d% {percentile}",
                    $"{e?.Name}, {count} d%, draws {string.Join(",", draws)}");
            }
        }
    }
}
