#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>
    /// AI-vs-AI soak (docs/TESTING.md 3.5): the AI-run Quick Start party against random encounters from the DMG
    /// dungeon encounter tables (DMG p.78, Random Dungeon Encounters: pick the dungeon level, roll d% on that level's
    /// table, which can send the roll to the next lower or higher table, then roll the number appearing). DMG p.77
    /// says a party should adventure where the dungeon level matches the party level. The Quick Start characters
    /// are 3rd level, so dungeon level 3 is the matching table and levels 1 and 2 are easier ones. The seed picks the
    /// level (1 + (seed - 1) mod 3) and, through the seeded RNG, the roll, so a seed always gives the same encounter.
    /// Any outcome is fine; the job passes when no unwaived invariant broke and nothing ended as an error.
    /// <para>
    /// The caster soak <see cref="CastersId"/> (batch 15 step 1, docs/designs/npc_spellcasting_batch15.md, finding F2):
    /// the baseline soak's levels 1-3 hold none of the DMG's spellcasters, so this soak forces, by seed, one of the
    /// caster rows of levels 5-8 (or batch 14's goblin_adept fixture) through the same DungeonEncounterSpawner path,
    /// against the same AI-run Quick Start party (design choice DC3). It measures what the casters do (the NPC columns of
    /// <see cref="SoakStats.NpcColumns"/>), not who wins.
    /// </para>
    /// <para>
    /// The specials soak <see cref="SpecialsId"/> (batch 16 step 1, docs/designs/mm_specials_batch16.md, finding F19 and
    /// design choice DC1): the gazers, the non-dragon breathers, the stench and aura bearers, the spell-like creatures and
    /// most fliers sit on dungeon levels 4-8, which neither other soak reaches, so this soak forces, by seed, one of twelve
    /// DMG rows of levels 3-8 (<see cref="SpecialGroups"/>) through the same DungeonEncounterSpawner path, against the same
    /// AI-run Quick Start party. It measures whether the special abilities fire (<see cref="SoakStats.SpecialColumns"/>),
    /// not who wins.
    /// </para>
    /// </summary>
    public static class SoakScenarios
    {
        public const string DmgId = "soak/dmg-random-encounters";
        public const string CastersId = "soak/dmg-casters";
        public const string SpecialsId = "soak/dmg-specials";
        public const int MaxGenerationAttempts = 5;
        /// <summary>The Quick Start characters' level (only logged by the encounter generator).</summary>
        public const int QuickStartLevel = 3;

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("SoakScenarios " + DmgId, DmgRandomEncounters);
            yield return ScenarioCatalog.Safe("SoakScenarios " + CastersId, DmgCasters);
            yield return ScenarioCatalog.Safe("SoakScenarios " + SpecialsId, DmgSpecials);
        }

        /// <summary>
        /// One group of the caster soak: a DMG dungeon table row (level and the first d% roll of its range, as in
        /// Assets/StreamingAssets/dungeon_encounters.csv) or, for <see cref="Fixture"/>, a fixed list of NPC ids.
        /// </summary>
        public sealed class CasterGroup
        {
            public int Group;
            /// <summary>"level/roll range" of the DMG row, or "fixture".</summary>
            public string Row;
            public int DungeonLevel;
            public int Roll;
            public string Label;
            /// <summary>
            /// A fragment the DMG row's description must contain (case-insensitive), or null for a fixture: the table manager
            /// clamps the level and roll and returns whatever row is there, so a changed or short table fails setup here
            /// instead of silently becoming another encounter.
            /// </summary>
            public string ExpectName;
            /// <summary>The NPC ids of a fixture group (spawned through the same spawner path), or null for a DMG row.</summary>
            public string[] Fixture;
        }

        /// <summary>
        /// The seven caster soak groups (plan step 1): the DMG class-levelled casters (kobold sorcerer 5, lizardfolk druid
        /// 5 with crocodile, 1d3 troglodyte clerics 5), the MM casters of levels 7-8 (drider, young copper dragon, dark naga)
        /// and batch 14's goblin_adept with two goblin warriors.
        /// </summary>
        public static readonly CasterGroup[] CasterGroups =
        {
            new CasterGroup { Group = 1, Row = "5/89-90", DungeonLevel = 5, Roll = 89, Label = "kobold sorcerer 5", ExpectName = "kobold sorcerer" },
            new CasterGroup { Group = 2, Row = "6/89-90", DungeonLevel = 6, Roll = 89, Label = "lizardfolk druid 5 with crocodile", ExpectName = "lizardfolk druid" },
            new CasterGroup { Group = 3, Row = "8/89-90", DungeonLevel = 8, Roll = 89, Label = "1d3 troglodyte clerics 5", ExpectName = "troglodyte cleric" },
            new CasterGroup { Group = 4, Row = "7/29-31", DungeonLevel = 7, Roll = 29, Label = "drider", ExpectName = "drider" },
            new CasterGroup { Group = 5, Row = "7/26-28", DungeonLevel = 7, Roll = 26, Label = "young copper dragon", ExpectName = "young copper dragon" },
            new CasterGroup { Group = 6, Row = "8/59-60", DungeonLevel = 8, Roll = 59, Label = "dark naga", ExpectName = "dark naga" },
            new CasterGroup { Group = 7, Row = "fixture", DungeonLevel = 0, Roll = 0, Label = "goblin_adept with 2 goblin warriors",
                Fixture = new[] { "goblin_adept", "goblin_warrior", "goblin_warrior" } },
        };

        /// <summary>
        /// Harness-only stand-ins for a row's base creature id that NPCDatabase lacks (ENC-002): the kobold sorcerer row
        /// (dungeon_encounters.csv 5/89-90) names the race "kobold", which the table parser passes on as the id "kobold",
        /// but the database stores the MM kobold (a 1st-level warrior, MM p.161) as "kobold_warrior". The game's tables are
        /// not changed here (batch 15 step 1 is NEUTRAL; step 8 fixes the row); a stand-in is used only when the row's id
        /// is missing and the stand-in exists, and the job's generated info names it.
        /// </summary>
        private static readonly Dictionary<string, string> MissingBaseStandIns = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "kobold", "kobold_warrior" },
        };

        /// <summary>
        /// Replaces each entry's base creature id that NPCDatabase lacks by its <see cref="MissingBaseStandIns"/> stand-in,
        /// keeping the row's class, level, advancement, templates and count; returns the "old -> new (ENC-002)" notes.
        /// </summary>
        public static List<string> ApplyMissingBaseStandIns(EncounterDefinition encounter)
        {
            var notes = new List<string>();
            if (encounter == null)
                return notes;
            NPCDatabase.Init();
            foreach (EncounterCreatureEntry entry in encounter.Entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.BaseCreatureId) || NPCDatabase.Get(entry.BaseCreatureId) != null)
                    continue;
                if (MissingBaseStandIns.TryGetValue(entry.BaseCreatureId, out string standIn) && NPCDatabase.Get(standIn) != null)
                {
                    notes.Add(entry.BaseCreatureId + " -> " + standIn + " (ENC-002)");
                    entry.BaseCreatureId = standIn;
                }
            }
            return notes;
        }

        /// <summary>
        /// The DMG dungeon row at <paramref name="level"/> and <paramref name="roll"/>
        /// (DungeonEncounterTableManager.GenerateEncounterForRoll), checked to be the expected row: its description must
        /// contain <paramref name="expect"/> (case-insensitive). Throws InvalidOperationException otherwise, so the job ends
        /// as a setup error naming the row it got.
        /// </summary>
        public static EncounterDefinition RequireDmgRow(int level, int roll, string expect, string what)
        {
            EncounterDefinition encounter = DungeonEncounterTableManager.GenerateEncounterForRoll(level, roll);
            if (encounter == null)
                throw new InvalidOperationException(what + ": no encounter at " + level + "/" + roll);
            if (!string.IsNullOrEmpty(expect) && (encounter.Name ?? "").IndexOf(expect, StringComparison.OrdinalIgnoreCase) < 0)
                throw new InvalidOperationException(what + ": the table row at " + level + "/" + roll + " is '" + encounter.Name
                    + "', not the expected '" + expect + "' (dungeon_encounters.csv changed or loaded short)");
            return encounter;
        }

        /// <summary>The caster soak group a seed uses: ((seed - 1) mod 7) + 1, so seeds 1-49 run every group seven times.</summary>
        public static int CasterGroupForSeed(int seed)
        {
            int n = CasterGroups.Length;
            return 1 + (((seed - 1) % n) + n) % n;
        }

        private static ScenarioDef DmgCasters()
        {
            return Scenario.Define(CastersId, "AI-vs-AI caster soak: the AI-run Quick Start party against a DMG spellcaster row of levels 5-8 or the goblin_adept fixture (group by seed)")
                .Tags(SoakStats.Tag)
                .Covers("DMG p.78 Random Dungeon Encounters", "ENC-021", "CRE-016", "CRE-090", "batch 15 caster baseline")
                .MaxRounds(30)
                .WallCap(600f)
                .Awareness(AwarenessMode.Rule) // the battle-start awareness rule and the surprise round (combat basics step 22c)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 4, 11)
                .GenerateActors(GenerateCasterEncounter)
                .Expect("The fight runs to an end the game declares itself, or to the round cap (CORE-011, CORE-037)",
                    Expect.Outcome(Outcome.Victory, Outcome.Defeat, Outcome.Stalemate))
                .Expect("The generated encounter is on the field and somebody acts", v =>
                {
                    int enemies = v.Of("actor").Count(e => e.Str("source") != null && e.Str("source").StartsWith("npc:dmg:", StringComparison.Ordinal));
                    if (enemies == 0)
                        return ExpectResult.Fail("no generated enemy in the trace");
                    int turns = v.Of("turn_start").Count();
                    return turns > 0 ? ExpectResult.Pass(enemies + " enemies, " + turns + " turns") : ExpectResult.Fail("no turn started");
                })
                .Build();
        }

        /// <summary>
        /// The caster soak's encounter for the job's seed (the RNG is already seeded, so a 1d3 count is the same every run):
        /// the group's DMG row by its level and roll (DungeonEncounterTableManager.GenerateEncounterForRoll), or the fixture's
        /// ids, prepared through DungeonEncounterSpawner.PrepareEncounter and placed as the baseline soak places them.
        /// </summary>
        public static GeneratedActors GenerateCasterEncounter(ScenarioContext ctx)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();

            CasterGroup g = CasterGroups[CasterGroupForSeed(ctx.Seed) - 1];
            EncounterDefinition encounter;
            if (g.Fixture != null)
            {
                encounter = new EncounterDefinition(g.Label);
                foreach (IGrouping<string, string> id in g.Fixture.GroupBy(x => x))
                    encounter.AddCreature(id.Key, id.Count());
            }
            else
            {
                encounter = RequireDmgRow(g.DungeonLevel, g.Roll, g.ExpectName, "caster group " + g.Group + " (" + g.Row + ", " + g.Label + ")");
            }
            List<string> standIns = ApplyMissingBaseStandIns(encounter);

            DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(encounter);
            if (spawn.Count == 0)
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw new InvalidOperationException("caster group " + g.Group + " (" + g.Row + ", " + encounter.Name + ") resolved no creature ("
                    + string.Join("; ", spawn.Warnings) + ")");
            }

            var gen = new GeneratedActors();
            gen.Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            try
            {
                Place(gen, encounter, spawn, g.DungeonLevel, new List<string>());
                gen.Info.Set("casterGroup", g.Group).Set("row", g.Row).Set("standIns", standIns.Count > 0 ? standIns : null);
                return gen;
            }
            catch
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw;
            }
        }

        // ── The specials soak (batch 16 step 1) ─────────────────────────────────────────────────────────

        /// <summary>
        /// One group of the specials soak: a DMG dungeon table row (level and the first d% roll of its range, as in
        /// Assets/StreamingAssets/dungeon_encounters.csv) whose creature carries a special ability batch 16 builds.
        /// </summary>
        public sealed class SpecialGroup
        {
            public int Group;
            /// <summary>"level/roll range" of the DMG row.</summary>
            public string Row;
            public int DungeonLevel;
            public int Roll;
            public string Label;
            /// <summary>A fragment the DMG row's description must contain (case-insensitive; <see cref="RequireDmgRow"/>).</summary>
            public string ExpectName;
            /// <summary>The NPCDatabase id the row's creature resolves to (rules/specials-spawn-* checks it).</summary>
            public string CreatureId;
            /// <summary>The row mixes kinds ("mephits (mixed types)", DMG p.80): the group measures <see cref="CreatureId"/> alone, so
            /// every creature of the rolled count is made one (rules/dmg-row-mixed-mephits plays the row as it is).</summary>
            public bool OneKind;
            /// <summary>The group's short name: rules/specials-spawn-&lt;slug&gt;.</summary>
            public string Slug;
            /// <summary>The special ability the group is in the soak for.</summary>
            public string Special;
            /// <summary>The issue a later batch 16 step closes for this ability (the known-behaviour pin of rules/specials-spawn-&lt;slug&gt;).</summary>
            public string Issue;
        }

        /// <summary>
        /// The twelve specials soak groups (plan step 1, DC1), each the creature's own DMG row: three gazers (basilisk,
        /// medusa, umber hulk), the ghasts' stench, the mummy's despair, the behir's and the gorgon's breath, the brass
        /// wyrmling's two breaths, the fire mephits' breath and spell-like abilities, the barghest's spell-like abilities,
        /// and two fliers (lantern archons, which also have spell-like abilities, and the manticore with Flyby Attack).
        /// Where a creature has several rows the plan's "levels 4-8" one with the creature alone is taken: the ghasts'
        /// 6/43-45 (not 3/36-38, a single ghast, or 8/43-44, ghasts with ghouls), the barghest's 4/11-12 (not the pack of
        /// 8/13-14), the lantern archons' 4/13-14 (1d3; not the single one of 2/11-12 or the 1d4+2 of 6/11-12) and the
        /// manticore's 5/50-51 (not the 1d3 of 7/52-53). The brass wyrmling's only row is on level 3 (3/22-23), and the
        /// mephits' only row is 6/64-65 ("mephits (mixed types)", made fire mephits here: <see cref="SpecialGroup.OneKind"/>).
        /// </summary>
        public static readonly SpecialGroup[] SpecialGroups =
        {
            new SpecialGroup { Group = 1, Row = "5/11-12", DungeonLevel = 5, Roll = 11, Label = "basilisk", ExpectName = "basilisk",
                CreatureId = "basilisk", Slug = "basilisk", Special = "petrifying gaze", Issue = "CRE-076" },
            new SpecialGroup { Group = 2, Row = "7/54-56", DungeonLevel = 7, Roll = 54, Label = "medusa", ExpectName = "medusa",
                CreatureId = "medusa", Slug = "medusa", Special = "petrifying gaze", Issue = "CRE-076" },
            new SpecialGroup { Group = 3, Row = "7/77-80", DungeonLevel = 7, Roll = 77, Label = "umber hulk", ExpectName = "umber hulk",
                CreatureId = "umber_hulk", Slug = "umber-hulk", Special = "confusing gaze", Issue = "CRE-076" },
            new SpecialGroup { Group = 4, Row = "6/43-45", DungeonLevel = 6, Roll = 43, Label = "1d3+1 ghasts", ExpectName = "ghasts",
                CreatureId = "ghast", Slug = "ghasts", Special = "stench", Issue = "CRE-031" },
            new SpecialGroup { Group = 5, Row = "5/52-53", DungeonLevel = 5, Roll = 52, Label = "mummy", ExpectName = "mummy",
                CreatureId = "mummy", Slug = "mummy", Special = "despair", Issue = "CRE-079" },
            new SpecialGroup { Group = 6, Row = "8/15-17", DungeonLevel = 8, Roll = 15, Label = "behir", ExpectName = "behir",
                CreatureId = "behir", Slug = "behir", Special = "breath weapon (a non-dragon AI routine)", Issue = "AI-033" },
            new SpecialGroup { Group = 7, Row = "8/47-48", DungeonLevel = 8, Roll = 47, Label = "gorgon", ExpectName = "gorgon",
                CreatureId = "gorgon", Slug = "gorgon", Special = "petrifying breath", Issue = "CRE-077" },
            new SpecialGroup { Group = 8, Row = "3/22-23", DungeonLevel = 3, Roll = 22, Label = "wyrmling brass dragon", ExpectName = "wyrmling brass dragon",
                CreatureId = "dragon_brass_wyrmling", Slug = "brass-wyrmling", Special = "fire line and sleep gas", Issue = "AI-008" },
            new SpecialGroup { Group = 9, Row = "6/64-65", DungeonLevel = 6, Roll = 64, Label = "1d3+1 fire mephits", ExpectName = "mephits",
                CreatureId = "fire_mephit", OneKind = true, Slug = "fire-mephits", Special = "breath weapon and spell-like abilities", Issue = "CRE-017" },
            new SpecialGroup { Group = 10, Row = "4/11-12", DungeonLevel = 4, Roll = 11, Label = "barghest", ExpectName = "1 barghest",
                CreatureId = "barghest", Slug = "barghest", Special = "spell-like abilities", Issue = "CRE-017" },
            new SpecialGroup { Group = 11, Row = "4/13-14", DungeonLevel = 4, Roll = 13, Label = "1d3 lantern archons", ExpectName = "lantern archons",
                CreatureId = "lantern_archon", Slug = "lantern-archons", Special = "flight (perfect) and spell-like abilities", Issue = "GRID-027" },
            new SpecialGroup { Group = 12, Row = "5/50-51", DungeonLevel = 5, Roll = 50, Label = "manticore", ExpectName = "1 manticore",
                CreatureId = "manticore", Slug = "manticore", Special = "flight (clumsy) and Flyby Attack", Issue = "GRID-027" },
        };

        /// <summary>The specials soak group a seed uses: ((seed - 1) mod 12) + 1, so seeds 1-48 run every group four times.</summary>
        public static int SpecialGroupForSeed(int seed)
        {
            int n = SpecialGroups.Length;
            return 1 + (((seed - 1) % n) + n) % n;
        }

        /// <summary>
        /// <paramref name="g"/>'s DMG row, checked (<see cref="RequireDmgRow"/>) and prepared through
        /// DungeonEncounterSpawner.PrepareEncounter (the seeded RNG rolls a 1d3 count the same every run). The caller owns
        /// the spawn: it unregisters the per-job "spawn_..." ids with DungeonEncounterSpawner.CleanupSpawnEntries. Throws
        /// InvalidOperationException (a setup error) when the row is another one, resolves no creature, needs a stand-in
        /// for a missing base creature, or spawns anything but the group's creature (<see cref="SpecialGroup.CreatureId"/>,
        /// or that id with a "_n" suffix): RequireDmgRow matches a name fragment only, so the soak checks what it measures.
        /// The mixed mephits of group 9 are all made fire mephits first (<see cref="SpecialGroup.OneKind"/>).
        /// </summary>
        public static DungeonEncounterSpawner.SpawnResult PrepareSpecialGroup(SpecialGroup g, out EncounterDefinition encounter)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();
            string what = "specials group " + g.Group + " (" + g.Row + ", " + g.Label + ")";
            Random.State beforeRow = Random.state;
            encounter = RequireDmgRow(g.DungeonLevel, g.Roll, g.ExpectName, what);
            if (g.OneKind)
            {
                // Roll the row's count again from the same state: the kind draws leave no mark on the placement's dice.
                DungeonEncounterTableEntry row = DungeonEncounterTableManager.GetTable(g.DungeonLevel).Entries.First(e => e.MatchesRoll(g.Roll));
                Random.state = beforeRow;
                int count = row.Creatures[0].CountExpression.Roll();
                encounter.Entries.Clear();
                encounter.AddCreature(g.CreatureId, count);
            }
            List<string> standIns = ApplyMissingBaseStandIns(encounter);
            if (standIns.Count > 0)
                throw new InvalidOperationException(what + ": '" + encounter.Name + "' needs a stand-in (" + string.Join("; ", standIns)
                    + "), so the row would not spawn its own creature");
            DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(encounter);
            if (spawn.Count == 0)
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw new InvalidOperationException(what + ": '" + encounter.Name + "' resolved no creature (" + string.Join("; ", spawn.Warnings) + ")");
            }
            var others = new List<string>();
            for (int i = 0; i < spawn.Count; i++)
            {
                string label = Label(i < spawn.EnemyIds.Count ? spawn.EnemyIds[i] : null);
                if (label != g.CreatureId && !label.StartsWith(g.CreatureId + "_", StringComparison.Ordinal))
                    others.Add(label);
            }
            if (others.Count > 0)
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw new InvalidOperationException(what + ": '" + encounter.Name + "' spawned " + string.Join(", ", others)
                    + ", not only " + g.CreatureId);
            }
            return spawn;
        }

        private static ScenarioDef DmgSpecials()
        {
            return Scenario.Define(SpecialsId, "AI-vs-AI specials soak: the AI-run Quick Start party against a DMG row of levels 3-8 whose creature has a gaze, a breath, a stench or an aura, spell-like abilities or flight (group by seed)")
                .Tags(SoakStats.Tag)
                .Covers("DMG p.78 Random Dungeon Encounters", "CRE-076", "CRE-077", "AI-033", "AI-008", "CRE-031", "CRE-079", "CRE-017", "GRID-027",
                    "batch 16 specials baseline")
                .MaxRounds(30)
                .WallCap(600f)
                .Awareness(AwarenessMode.Rule) // the battle-start awareness rule and the surprise round (combat basics step 22c)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 4, 11)
                .GenerateActors(GenerateSpecialsEncounter)
                .Expect("The fight runs to an end the game declares itself, or to the round cap (CORE-011, CORE-037)",
                    Expect.Outcome(Outcome.Victory, Outcome.Defeat, Outcome.Stalemate))
                .Expect("The generated encounter is on the field and somebody acts", v =>
                {
                    int enemies = v.Of("actor").Count(e => e.Str("source") != null && e.Str("source").StartsWith("npc:dmg:", StringComparison.Ordinal));
                    if (enemies == 0)
                        return ExpectResult.Fail("no generated enemy in the trace");
                    int turns = v.Of("turn_start").Count();
                    return turns > 0 ? ExpectResult.Pass(enemies + " enemies, " + turns + " turns") : ExpectResult.Fail("no turn started");
                })
                .Build();
        }

        /// <summary>
        /// The specials soak's encounter for the job's seed (the RNG is already seeded): the group's DMG row
        /// (<see cref="PrepareSpecialGroup"/>), placed as the baseline soak places its creatures.
        /// </summary>
        public static GeneratedActors GenerateSpecialsEncounter(ScenarioContext ctx)
        {
            SpecialGroup g = SpecialGroups[SpecialGroupForSeed(ctx.Seed) - 1];
            DungeonEncounterSpawner.SpawnResult spawn = PrepareSpecialGroup(g, out EncounterDefinition encounter);
            var gen = new GeneratedActors();
            gen.Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            try
            {
                Place(gen, encounter, spawn, g.DungeonLevel, new List<string>());
                gen.Info.Set("specialGroup", g.Group).Set("row", g.Row).Set("special", g.Special);
                return gen;
            }
            catch
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw;
            }
        }

        private static ScenarioDef DmgRandomEncounters()
        {
            return Scenario.Define(DmgId, "AI-vs-AI soak: the AI-run Quick Start party against a DMG dungeon random encounter (dungeon level 1-3 by seed)")
                .Tags(SoakStats.Tag)
                .Covers("DMG p.78 Random Dungeon Encounters", "CORE-011", "CORE-037", "AI depth baseline")
                .MaxRounds(30)
                .WallCap(600f)
                .Awareness(AwarenessMode.Rule) // the battle-start awareness rule and the surprise round (combat basics step 22c)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 4, 11)
                .GenerateActors(GenerateDmgEncounter)
                .Expect("The fight runs to an end the game declares itself, or to the round cap (CORE-011, CORE-037)",
                    Expect.Outcome(Outcome.Victory, Outcome.Defeat, Outcome.Stalemate))
                .Expect("The generated encounter is on the field and somebody acts", v =>
                {
                    int enemies = v.Of("actor").Count(e => e.Str("source") != null && e.Str("source").StartsWith("npc:dmg:", StringComparison.Ordinal));
                    if (enemies == 0)
                        return ExpectResult.Fail("no generated enemy in the trace");
                    int turns = v.Of("turn_start").Count();
                    return turns > 0 ? ExpectResult.Pass(enemies + " enemies, " + turns + " turns") : ExpectResult.Fail("no turn started");
                })
                .Build();
        }

        /// <summary>The dungeon level a seed uses: 1, 2, 3, 1, ...</summary>
        public static int DungeonLevelForSeed(int seed) => 1 + (((seed - 1) % 3) + 3) % 3;

        /// <summary>The baseline soak's encounter for the job's seed (<see cref="RollDungeonEncounter"/>).</summary>
        public static GeneratedActors GenerateDmgEncounter(ScenarioContext ctx)
            => RollDungeonEncounter(DungeonLevelForSeed(ctx.Seed), QuickStartLevel);

        /// <summary>
        /// Rolls a DMG dungeon encounter on the table of dungeon level <paramref name="level"/> (the RNG is already seeded),
        /// prepares it through DungeonEncounterSpawner (class levels and templates; the per-job "spawn_..." ids are
        /// unregistered in the cleanup) and places the creatures on the right half of the grid. The baseline soak and the
        /// campaigns share it; <paramref name="partyLevel"/> is only logged.
        /// </summary>
        public static GeneratedActors RollDungeonEncounter(int level, int partyLevel)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();

            var gen = new GeneratedActors();
            var rejected = new List<string>();
            EncounterDefinition encounter = null;
            DungeonEncounterSpawner.SpawnResult spawn = null;

            for (int attempt = 1; attempt <= MaxGenerationAttempts && spawn == null; attempt++)
            {
                EncounterDefinition e = DungeonEncounterTableManager.GenerateRandomEncounter(level, partyLevel);
                if (e == null)
                {
                    rejected.Add("attempt " + attempt + ": no encounter");
                    continue;
                }
                DungeonEncounterSpawner.SpawnResult r = DungeonEncounterSpawner.PrepareEncounter(e);
                if (r.Count == 0)
                {
                    rejected.Add("attempt " + attempt + ": " + e.Name + " resolved no creature (" + string.Join("; ", r.Warnings) + ")");
                    DungeonEncounterSpawner.CleanupSpawnEntries(r);
                    continue;
                }
                encounter = e;
                spawn = r;
            }
            if (spawn == null)
                throw new InvalidOperationException("no DMG encounter for dungeon level " + level + " in " + MaxGenerationAttempts + " attempts: " + string.Join(" | ", rejected));

            DungeonEncounterSpawner.SpawnResult registered = spawn;
            gen.Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(registered);
            try
            {
                return Place(gen, encounter, spawn, level, rejected);
            }
            catch
            {
                // The runner never sees gen when this throws, so unregister the spawn_ ids here.
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw;
            }
        }

        internal static GeneratedActors Place(GeneratedActors gen, EncounterDefinition encounter,
            DungeonEncounterSpawner.SpawnResult spawn, int level, List<string> rejected)
        {
            int count = Math.Min(spawn.Count, ScenarioLimits.MaxNpcActors);
            var labels = new List<string>();
            var sizes = new List<int>();
            for (int i = 0; i < count; i++)
            {
                labels.Add(Label(spawn.EnemyIds[i]));
                NPCDefinition def = i < spawn.Definitions.Count ? spawn.Definitions[i] : null;
                sizes.Add(def != null ? Mathf.Max(1, def.SizeCategory.GetSpaceWidthSquares()) : 1);
            }

            Vector2Int[] positions = PlaceEnemies(sizes, PartySquares());
            for (int i = 0; i < count; i++)
            {
                if (positions[i].x < 0)
                    throw new InvalidOperationException("no room on the grid for " + labels[i] + " (" + sizes[i] + "x" + sizes[i] + ")");
                gen.Actors.Add(new ActorSpec
                {
                    Key = "e" + (i + 1),
                    Team = CharacterTeam.Enemy,
                    Source = ActorSource.Npc(spawn.EnemyIds[i], "dmg:" + labels[i]),
                    Pos = positions[i],
                    Control = Control.Ai
                });
            }

            gen.Info.Set("name", encounter.Name)
                    .Set("dungeonLevel", level)
                    .Set("targetEL", encounter.TargetEL)
                    .Set("count", count)
                    .Set("creatures", labels)
                    .Set("capped", spawn.Count > count ? spawn.Count : 0)
                    .Set("warnings", spawn.Warnings.Count > 0 ? spawn.Warnings : null)
                    .Set("rejected", rejected.Count > 0 ? rejected : null);
            return gen;
        }

        /// <summary>"spawn_kobold_sorcerer_2_17" becomes "kobold_sorcerer_2" (the session counter is dropped).</summary>
        internal static string Label(string spawnId)
        {
            string id = spawnId ?? "unknown";
            if (id.StartsWith("spawn_", StringComparison.Ordinal))
                id = id.Substring("spawn_".Length);
            int last = id.LastIndexOf('_');
            if (last > 0 && int.TryParse(id.Substring(last + 1), out _))
                id = id.Substring(0, last);
            return id;
        }

        private static List<Vector2Int> PartySquares()
            => new List<Vector2Int> { new Vector2Int(6, 9), new Vector2Int(6, 11), new Vector2Int(4, 9), new Vector2Int(4, 11) };

        /// <summary>
        /// Footprint-aware placement on the right half of the 20x20 grid (x 11-18, y 2-17), largest creatures first,
        /// with one free square between creatures. CustomEncounterBuilderUI.CalculateSpawnPositions ignores
        /// creature size, so the soak does not use it. Unplaceable creatures get (-1, -1).
        /// </summary>
        public static Vector2Int[] PlaceEnemies(IList<int> widths, IList<Vector2Int> avoid)
        {
            var result = new Vector2Int[widths.Count];
            var blocked = new HashSet<Vector2Int>(avoid ?? new List<Vector2Int>());
            var candidates = new List<Vector2Int>();
            for (int x = ScenarioLimits.GridWidth / 2 + 1; x <= ScenarioLimits.GridWidth - 2; x++)
                for (int y = 2; y <= ScenarioLimits.GridHeight - 3; y++)
                    candidates.Add(new Vector2Int(x, y));
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Vector2Int t = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = t;
            }

            IEnumerable<int> order = Enumerable.Range(0, widths.Count).OrderByDescending(i => widths[i]).ThenBy(i => i);
            foreach (int i in order)
            {
                int w = widths[i];
                result[i] = new Vector2Int(-1, -1);
                foreach (Vector2Int c in candidates)
                {
                    if (!Fits(c, w, blocked))
                        continue;
                    result[i] = c;
                    // Block the footprint plus a one-square ring.
                    for (int dx = -1; dx <= w; dx++)
                        for (int dy = -1; dy <= w; dy++)
                            blocked.Add(new Vector2Int(c.x + dx, c.y + dy));
                    break;
                }
            }
            return result;
        }

        private static bool Fits(Vector2Int origin, int w, HashSet<Vector2Int> blocked)
        {
            for (int dx = 0; dx < w; dx++)
            {
                for (int dy = 0; dy < w; dy++)
                {
                    var p = new Vector2Int(origin.x + dx, origin.y + dy);
                    if (p.x >= ScenarioLimits.GridWidth || p.y >= ScenarioLimits.GridHeight || blocked.Contains(p))
                        return false;
                }
            }
            return true;
        }
    }
}
#endif
