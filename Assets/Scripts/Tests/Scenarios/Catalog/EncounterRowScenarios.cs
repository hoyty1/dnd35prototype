#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Scenarios
{
    /// <summary>
    /// DMG dungeon table rows (DMG p.79-80) played as the game spawns them: the row by its level and roll
    /// (SoakScenarios.RequireDmgRow), prepared by DungeonEncounterSpawner.PrepareEncounter and placed as the soaks place
    /// theirs. Tests.Encounters.EncounterRowTests checks the data of every row; these check that the ones that needed more
    /// than a singular name stand on the field and act.
    /// </summary>
    public static class EncounterRowScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("EncounterRowScenarios mixed-mephits", () => Row("mixed-mephits", 6, 64, "mephits",
                "2-4 mephits of at least two kinds that share a locale (DMG p.80, 6th level, d% 64-65; MM p.181)",
                ids => ids.Count >= 2 && ids.Count <= 4 && ids.Distinct().Count() >= 2
                       && DungeonEncounterTableData.MixedKinds["mephit"].Any(set => ids.All(set.Contains))));
            yield return ScenarioCatalog.Safe("EncounterRowScenarios human-monk", () => Row("human-monk", 5, 87, "human monk",
                "the DMG's sample 5th-level human monk (DMG p.79, 5th level, d% 87-88; p.118)",
                ids => ids.SequenceEqual(new[] { "human_monk" })));
            yield return ScenarioCatalog.Safe("EncounterRowScenarios taskmaster-barbarian", () => Row("taskmaster-barbarian", 8, 36, "formian taskmaster",
                "a formian taskmaster and a 5th-level human barbarian (DMG p.80, 8th level, d% 36-37)",
                ids => ids.SequenceEqual(new[] { "formian_taskmaster", "human_warrior_barbarian" })));
        }

        private static ScenarioDef Row(string slug, int level, int roll, string expectName, string what, Func<List<string>, bool> right)
        {
            Action<CharacterController> hero = c =>
            {
                c.Stats.AdjustMaxHP(300);
                c.Stats.CurrentHP += 300;
            };
            return Scenario.Define("rules/dmg-row-" + slug, "The DMG dungeon row " + level + "/" + roll + " spawns whole: " + what)
                .Tags("rules")
                .Covers("DMG p.78 Random Dungeon Encounters", "DMG p.79-80")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 6, 9, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 6, 11, Control.Idle)
                .Tweak("hero", hero)
                .Tweak("hero2", hero)
                .GenerateActors(ctx => Generate(level, roll, expectName))
                .Expect("The row gives " + what, v =>
                {
                    List<string> ids = Enemies(v).Select(e => WithoutLevel(e.Str("source").Substring("npc:dmg:".Length))).ToList();
                    string detail = string.Join(", ", ids);
                    return right(ids) ? ExpectResult.Pass(detail) : ExpectResult.Fail("spawned " + detail);
                })
                .Expect("Every creature of the row takes its turn in round 1", v =>
                {
                    List<string> keys = Enemies(v).Select(e => e.Str("key")).ToList();
                    List<string> idle = keys.Where(k => v.TurnsOf(k).Count == 0).ToList();
                    return keys.Count > 0 && idle.Count == 0 ? ExpectResult.Pass(keys.Count + " acted") : ExpectResult.Fail("no turn: " + string.Join(", ", idle));
                })
                .Build();
        }

        private static IEnumerable<TraceEvent> Enemies(TraceView v)
            => v.Of("actor").Where(e => e.Str("source") != null && e.Str("source").StartsWith("npc:dmg:", StringComparison.Ordinal));

        /// <summary>"human_monk_5" becomes "human_monk": SoakScenarios.Label keeps a spawn id's level.</summary>
        private static string WithoutLevel(string label)
        {
            int last = label.LastIndexOf('_');
            return last > 0 && int.TryParse(label.Substring(last + 1), out _) ? label.Substring(0, last) : label;
        }

        private static GeneratedActors Generate(int level, int roll, string expectName)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();
            EncounterDefinition encounter = SoakScenarios.RequireDmgRow(level, roll, expectName, "row " + level + "/" + roll);
            DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(encounter);
            var gen = new GeneratedActors { Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(spawn) };
            try
            {
                return SoakScenarios.Place(gen, encounter, spawn, level, new List<string>());
            }
            catch
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw;
            }
        }
    }
}
#endif
