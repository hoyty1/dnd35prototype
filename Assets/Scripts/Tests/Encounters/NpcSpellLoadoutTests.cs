using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;
using Object = UnityEngine.Object;

namespace Tests.Encounters
{
    /// <summary>
    /// Batch 15 step 8 (ENC-021, ENC-002 narrowed; docs/designs/npc_spellcasting_batch15.md DR1-DR4, DC1, DC6, DC8): the DMG
    /// class-levelled casters' loadouts (NpcSpellLoadouts, NpcSpellLoadoutBuilder) through the spawn path the soaks use
    /// (DungeonEncounterTableManager.GenerateEncounterForRoll, DungeonEncounterSpawner.PrepareEncounter):
    /// <list type="bullet">
    /// <item>the manifest: the three DMG samples (DMG p.114-117, p.124), the DC1 orders (every id a spell the game has on
    /// that class's list at that level), the domain slot order and the DR4 Missing list against SpellDatabase;</item>
    /// <item>each DMG caster row against its sample: the kobold sorcerer 5's spells known verbatim, the lizardfolk druid
    /// 5's prepared list with its DR4 swaps (guidance, flame blade) and its crocodile (DC8), the
    /// troglodyte cleric 5's list with Evil and Destruction (DR2, DC6), its DR2 domain swaps and the DR3 swap of magic
    /// circle against evil, its inflict conversion and its two scrolls of cure light wounds;</item>
    /// <item>the failing check that replaced the spawn warning (CRE-062, ENC-021): every DMG row with a full casting class
    /// spawns with a spell list;</item>
    /// <item>the templates unchanged after the spawns (NPCDatabase.Get before and after; CLAUDE.md: never mutate templates);</item>
    /// <item>the DR2 domains through the alignment restriction (PHB p.32, CHR-078), the DC1 wizard's spellbook, and the
    /// crocodile companion marked as part of the druid's CR (no separate XP or EL, DMG p.116-117);</item>
    /// <item>in Play mode (a scene GameManager): each loadout spawned through GameManager.InitializeNPCFromDefinition, every
    /// entry placed, the inflict conversion, the gear in the inventory; and the pool reset (CRE-046): a goblin spawned into
    /// the troglodyte cleric's controller has no SpellcastingComponent and none of its scrolls; a hobgoblin wizard 3 places
    /// every DC1 entry; the druid row's XP equals the druid's alone.</item>
    /// </list>
    /// </summary>
    public static class NpcSpellLoadoutTests
    {
        private static int _passed;
        private static int _failed;

        private static readonly Vector2Int SlotPos = new Vector2Int(-46, -40);

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;

            Debug.Log("====== NPC SPELL LOADOUT TESTS (batch 15 step 8, ENC-021) ======");

            RaceDatabase.Init();
            ClassRegistry.Init();
            SpellDatabase.Init();
            DomainDatabase.Init();
            ItemDatabase.Init();
            FeatDefinitions.Init();
            NPCDatabase.Init();
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();

            TestSampleManifest();
            TestPreferenceOrders();
            TestDomainOrder();
            TestMissingList();
            TestCounterparts();
            TestRowParsing();

            var snapshots = new Dictionary<string, string>();
            foreach (string id in new[] { "kobold_warrior", "lizardfolk", "troglodyte", "crocodile" })
                snapshots[id] = Snapshot(NPCDatabase.Get(id));

            TestKoboldSorcererRow();
            TestLizardfolkDruidRow();
            TestTroglodyteClericRow();
            TestEveryDmgCasterRowHasSpells();
            TestNoSampleFallsBackToPreference();
            TestRaceDomainsFollowAlignment();
            TestWizardSpellbook();

            foreach (KeyValuePair<string, string> kv in snapshots)
            {
                string after = Snapshot(NPCDatabase.Get(kv.Key));
                Assert(after == kv.Value, "Templates: " + kv.Key + " is unchanged after the spawns (NPCDatabase.Get before and after)",
                    kv.Value + " / " + after);
            }

            if (GameManager.Instance != null)
            {
                TestSpawnedLoadouts();
            }
            else
            {
                Debug.Log("  (edit mode: the spawn and pool reset checks need Play mode with a scene GameManager)");
            }

            Debug.Log($"====== NPC Spell Loadout Results: {_passed} passed, {_failed} failed ======");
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

        // ── Manifest ──

        private static void TestSampleManifest()
        {
            NpcSpellSample cleric = NpcSpellLoadouts.SampleFor("Cleric", 5);
            NpcSpellSample druid = NpcSpellLoadouts.SampleFor("Druid", 5);
            NpcSpellSample sorcerer = NpcSpellLoadouts.SampleFor("Sorcerer", 5);
            Assert(cleric != null && druid != null && sorcerer != null, "Manifest: the cleric 5, druid 5 and sorcerer 5 samples exist");
            if (cleric == null || druid == null || sorcerer == null)
                return;

            // DMG p.114-115: 5/5/4/3 prepared, one domain spell per level from 1st; Healing and Protection.
            Assert(CountsByLevel(cleric) == "5/5/4/3", "Manifest: the cleric 5 sample prepares 5/5/4/3 (DMG p.114-115)", CountsByLevel(cleric));
            Assert(cleric.Spells.Count(s => s.Domain) == 3 && cleric.Spells.Where(s => s.Domain).Select(s => s.Level).OrderBy(l => l).SequenceEqual(new[] { 1, 2, 3 }),
                "Manifest: the cleric 5 sample marks one domain spell at each of 1st-3rd level");
            Assert(cleric.Domains.SequenceEqual(new[] { "Healing", "Protection" }), "Manifest: the cleric 5 sample's domains are Healing and Protection");
            Assert(cleric.GearItemIds.Count == 2 && cleric.GearItemIds.All(id => id == ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine")),
                "Manifest: the cleric 5 sample's gear is two scrolls of cure light wounds");
            // DMG p.116-117: 5/4/3/2 prepared.
            Assert(CountsByLevel(druid) == "5/4/3/2", "Manifest: the druid 5 sample prepares 5/4/3/2 (DMG p.116-117)", CountsByLevel(druid));
            // DMG p.124: known 6/4/2 (spells per day 6/7/5 come from the table and Charisma).
            Assert(CountsByLevel(sorcerer) == "6/4/2", "Manifest: the sorcerer 5 sample knows 6/4/2 (DMG p.124; PHB Table 3-17)", CountsByLevel(sorcerer));
            for (int level = 0; level <= 2; level++)
            {
                Assert(sorcerer.Spells.Count(s => s.Level == level) == SpellSlotTables.Known("Sorcerer", 5, level),
                    "Manifest: the sorcerer 5 sample's level-" + level + " count is PHB Table 3-17's");
            }
            foreach (NpcSpellSample s in NpcSpellLoadouts.Samples)
            {
                foreach (string gear in s.GearItemIds)
                    Assert(ItemDatabase.HasItem(gear), "Manifest: " + s.Id + "'s gear id " + gear + " is in ItemDatabase");
            }
        }

        private static string CountsByLevel(NpcSpellSample s)
        {
            int max = s.Spells.Max(x => x.Level);
            var parts = new List<string>();
            for (int l = 0; l <= max; l++)
                parts.Add(s.Spells.Where(x => x.Level == l).Sum(x => x.Count).ToString());
            return string.Join("/", parts);
        }

        private static void TestPreferenceOrders()
        {
            foreach (string cls in new[] { "Cleric", "Druid", "Sorcerer", "Wizard" })
            {
                for (int level = 0; level <= NpcSpellLoadouts.MaxPreferenceLevel; level++)
                {
                    IReadOnlyList<string> order = NpcSpellLoadouts.Preference(cls, level);
                    Assert(order.Count > 0, "DC1: " + cls + " has an order at level " + level);
                    Assert(order.Distinct().Count() == order.Count, "DC1: " + cls + " level " + level + " lists each spell once");
                    List<string> bad = order.Where(id => !NpcSpellLoadoutBuilder.OnClassListAt(SpellDatabase.GetSpellQuiet(id), cls, level)).ToList();
                    Assert(bad.Count == 0, "DC1: every " + cls + " level-" + level + " spell is in SpellDatabase on the " + cls + " list at that level",
                        string.Join(", ", bad));
                }
            }
            // The sample spells come first (DC1: the samples' choices, then combat value).
            Assert(NpcSpellLoadouts.Preference("Cleric", 1).Take(4).SequenceEqual(new[] { SpellNames.BANE, SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH, SpellNames.SANCTUARY }),
                "DC1: the cleric's 1st-level order starts with the samples' spells");
            Assert(NpcSpellLoadouts.Preference("Druid", 2).Take(3).SequenceEqual(new[] { SpellNames.BARKSKIN, SpellNames.RESIST_ENERGY, SpellNames.FLAMING_SPHERE }),
                "DC1: the druid's 2nd-level order is barkskin, resist energy, then flaming sphere");
            Assert(NpcSpellLoadouts.Preference("Bard", 1).Count == 0 && NpcSpellLoadouts.Preference("Cleric", 4).Count == 0,
                "DC1: no order for the bard, none above 3rd level");
        }

        private static void TestDomainOrder()
        {
            string[] domains = { "Chaos", "Death", "Destruction", "Evil", "Healing", "Protection" };
            for (int level = 1; level <= 3; level++)
            {
                IReadOnlyList<string> order = NpcSpellLoadouts.DomainPreference(level);
                List<string> bad = order.Where(id => !NpcSpellLoadoutBuilder.IsDomainSpellOf(SpellDatabase.GetSpellQuiet(id), domains, level)).ToList();
                Assert(order.Count > 0 && bad.Count == 0, "DC6: every domain-order spell at level " + level + " is a domain spell of that level", string.Join(", ", bad));
            }
            Assert(NpcSpellLoadouts.DomainsForRace("troglodyte") != null && NpcSpellLoadouts.DomainsForRace("troglodyte").SequenceEqual(new[] { "Evil", "Destruction" }),
                "DR2: troglodyte clerics take Evil and Destruction (MM p.247 leaves two of Chaos, Death, Destruction, Evil; DC6)");
            Assert(NpcSpellLoadouts.DomainOptionsForRace("lizardfolk") != null && NpcSpellLoadouts.DomainOptionsForRace("lizardfolk").SequenceEqual(new[] { "Animal", "Water", "Plant" })
                   && NpcSpellLoadouts.DomainsForRace("lizardfolk").SequenceEqual(new[] { "Animal", "Water" }),
                "DR2: lizardfolk clerics choose from Animal, Water and Plant (MM p.169) and take the first two");
            Assert(NpcSpellLoadouts.DomainsForRace("human") == null && NpcSpellLoadouts.DomainsForRace("orc") == null,
                "DR2: a race whose entry names no domains keeps the sample's");
        }

        private static void TestMissingList()
        {
            var computed = new List<string>();
            foreach (NpcSpellSample s in NpcSpellLoadouts.Samples)
            {
                foreach (NpcSampleSpell spell in s.Spells)
                {
                    if (spell.Domain)
                        continue;
                    SpellData data = SpellDatabase.GetSpellQuiet(spell.SpellId);
                    if (data == null || !NpcSpellLoadoutBuilder.OnClassListAt(data, s.ClassName, spell.Level))
                        computed.Add(s.Id + ":" + spell.SpellId);
                }
            }
            List<string> listed = NpcSpellLoadouts.Missing.Select(m => m.SampleId + ":" + m.SpellId).ToList();
            Assert(computed.OrderBy(x => x).SequenceEqual(listed.OrderBy(x => x)),
                "DR4: the Missing list is exactly the sample spells the game cannot prepare as printed",
                "computed [" + string.Join(", ", computed) + "], listed [" + string.Join(", ", listed) + "]");
            Assert(NpcSpellLoadouts.Missing.All(m => !string.IsNullOrEmpty(m.Issue)), "DR4: every Missing entry names its filed issue");
        }

        private static void TestCounterparts()
        {
            Assert(NpcSpellLoadouts.Counterpart(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL) == SpellNames.MAGIC_CIRCLE_AGAINST_GOOD
                   && NpcSpellLoadouts.Counterpart(SpellNames.PROTECTION_FROM_EVIL) == SpellNames.PROTECTION_FROM_GOOD
                   && NpcSpellLoadouts.Counterpart(SpellNames.BLESS) == null,
                "DR3: magic circle against evil and protection from evil have their opposite-alignment counterparts; bless has none");
        }

        /// <summary>The three rows parse to their creatures: the kobold race maps to kobold_warrior (ENC-002), the druid row adds its crocodile (DC8).</summary>
        private static void TestRowParsing()
        {
            EncounterDefinition kobold = DungeonEncounterTableManager.GenerateEncounterForRoll(5, 89);
            Assert(kobold != null && kobold.Entries.Count == 1 && kobold.Entries[0].BaseCreatureId == "kobold_warrior"
                   && kobold.Entries[0].TemplateClass == "Sorcerer" && kobold.Entries[0].TemplateLevel == 5,
                "ENC-002: the 5/89-90 row is a kobold_warrior with Sorcerer 5", Describe(kobold));
            EncounterDefinition druid = DungeonEncounterTableManager.GenerateEncounterForRoll(6, 89);
            Assert(druid != null && druid.Entries.Count == 2 && druid.Entries[0].BaseCreatureId == "lizardfolk" && druid.Entries[0].TemplateClass == "Druid"
                   && druid.Entries[1].BaseCreatureId == "crocodile" && string.IsNullOrEmpty(druid.Entries[1].TemplateClass)
                   && druid.Entries[1].Count == druid.Entries[0].Count,
                "DC8: the 6/89-90 row is a lizardfolk Druid 5 and one plain crocodile", Describe(druid));
            EncounterDefinition cleric = DungeonEncounterTableManager.GenerateEncounterForRoll(8, 89);
            Assert(cleric != null && cleric.Entries.Count == 1 && cleric.Entries[0].BaseCreatureId == "troglodyte" && cleric.Entries[0].TemplateClass == "Cleric"
                   && cleric.Entries[0].Count >= 1 && cleric.Entries[0].Count <= 3,
                "The 8/89-90 row is 1d3 troglodyte Cleric 5s", Describe(cleric));
        }

        private static string Describe(EncounterDefinition e)
            => e == null ? "null" : string.Join("; ", e.Entries.Select(x => x.Count + "x " + x.BaseCreatureId + (string.IsNullOrEmpty(x.TemplateClass) ? "" : " " + x.TemplateClass + " " + x.TemplateLevel)));

        // ── Rows against their samples ──

        private static List<NPCDefinition> PrepareRow(int level, int roll, out DungeonEncounterSpawner.SpawnResult spawn)
        {
            EncounterDefinition e = DungeonEncounterTableManager.GenerateEncounterForRoll(level, roll);
            spawn = DungeonEncounterSpawner.PrepareEncounter(e);
            return spawn.Definitions.ToList();
        }

        private static List<string> Ids(NPCDefinition def)
            => def.PreparedSpellEntries.Select(e => e.SpellId).ToList();

        private static void TestKoboldSorcererRow()
        {
            List<NPCDefinition> defs = PrepareRow(5, 89, out DungeonEncounterSpawner.SpawnResult spawn);
            try
            {
                NPCDefinition d = defs.FirstOrDefault(x => x.CharacterClass == "Sorcerer");
                Assert(d != null, "Kobold sorcerer 5: the row spawns a sorcerer (ENC-002: no stand-in needed)", string.Join("; ", spawn.Warnings));
                if (d == null)
                    return;
                NpcSpellSample sample = NpcSpellLoadouts.SampleFor("Sorcerer", 5);
                Assert(d.KnownSpellIds.SequenceEqual(sample.Spells.Select(s => s.SpellId)),
                    "Kobold sorcerer 5: its spells known are the DMG p.124 sample's, verbatim", string.Join(", ", d.KnownSpellIds));
                Assert(d.PreparedSpellEntries.Count == 0, "Kobold sorcerer 5: a spontaneous caster gets no prepared entries");
                Assert(d.SpellLoadoutId == NpcSpellLoadouts.Sorcerer5Id, "Kobold sorcerer 5: the loadout id is " + NpcSpellLoadouts.Sorcerer5Id, d.SpellLoadoutId);
                Assert(HasSampleGear(d, sample, "kobold_warrior") && sample.GearItemIds.Count == 9,
                    "Kobold sorcerer 5: its sample gear (3 potions, 6 scrolls) is added to its backpack", string.Join(", ", d.BackpackItemIds));
                Assert(d.ClericDomains.Count == 0, "Kobold sorcerer 5: no domains");
            }
            finally
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            }
        }

        private static void TestLizardfolkDruidRow()
        {
            List<NPCDefinition> defs = PrepareRow(6, 89, out DungeonEncounterSpawner.SpawnResult spawn);
            try
            {
                NPCDefinition d = defs.FirstOrDefault(x => x.CharacterClass == "Druid");
                NPCDefinition croc = defs.FirstOrDefault(x => x != d);
                Assert(d != null, "Lizardfolk druid 5: the row spawns a druid");
                Assert(defs.Count == 2 && croc != null && croc.Name.StartsWith("Crocodile", StringComparison.Ordinal) && croc.CharacterClass != "Druid"
                       && croc.PreparedSpellEntries.Count == 0,
                    "DC8: the row also spawns a plain crocodile", string.Join("; ", defs.Select(x => x.Name)));
                Assert(croc != null && croc.CompanionOfNpc && d != null && !d.CompanionOfNpc,
                    "DC8: the crocodile is marked as the druid's companion (part of its CR 6: no XP or EL of its own, DMG p.116-117)");
                if (d == null)
                    return;
                var expected = new List<string>
                {
                    SpellNames.DETECT_MAGIC, SpellNames.DETECT_POISON, SpellNames.RESISTANCE, SpellNames.LIGHT, SpellNames.PURIFY_FOOD_DRINK,
                    SpellNames.ENTANGLE, SpellNames.MAGIC_FANG, SpellNames.MAGIC_FANG, SpellNames.OBSCURING_MIST,
                    SpellNames.BARKSKIN, SpellNames.FLAMING_SPHERE, SpellNames.RESIST_ENERGY,
                    SpellNames.CALL_LIGHTNING, SpellNames.PROTECTION_FROM_ENERGY,
                };
                Assert(Ids(d).SequenceEqual(expected), "Lizardfolk druid 5: the DMG p.116-117 list with its DR4 swaps (guidance -> resistance, flame blade -> flaming sphere)",
                    string.Join(", ", Ids(d)));
                Assert(d.PreparedSpellEntries.All(e => e.ClassName == "Druid"), "Lizardfolk druid 5: every entry is a druid entry");
                Assert(d.SpellLoadoutId == NpcSpellLoadouts.Druid5Id, "Lizardfolk druid 5: the loadout id is " + NpcSpellLoadouts.Druid5Id, d.SpellLoadoutId);
                NpcSpellSample druidSample = NpcSpellLoadouts.SampleFor("Druid", 5);
                Assert(HasSampleGear(d, druidSample, "lizardfolk") && druidSample.GearItemIds.Count == 5
                       && druidSample.GearItemIds.Contains(WandFactory.GenerateWandId(SpellNames.CURE_LIGHT_WOUNDS)),
                    "Lizardfolk druid 5: its sample scrolls and wand are added (no speak with plants: not in the game)", string.Join(", ", d.BackpackItemIds));

                NpcLoadoutReport r = Rebuild(d, "Druid", 5, "lizardfolk");
                Assert(r.Swaps.Count == 2 && r.Swaps.All(s => s.Rule == "DR4 missing")
                       && r.Swaps.Select(s => s.FromSpellId).SequenceEqual(new[] { SpellNames.GUIDANCE, NpcSpellLoadouts.FlameBladeId }),
                    "DR4: the druid's two swaps are listed", string.Join("; ", r.Swaps));
            }
            finally
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            }
        }

        private static void TestTroglodyteClericRow()
        {
            List<NPCDefinition> defs = PrepareRow(8, 89, out DungeonEncounterSpawner.SpawnResult spawn);
            try
            {
                Assert(defs.Count >= 1 && defs.Count <= 3 && defs.All(x => x.CharacterClass == "Cleric"), "Troglodyte cleric 5: the row spawns 1d3 clerics", defs.Count.ToString());
                var expected = new List<string>
                {
                    SpellNames.DETECT_MAGIC, SpellNames.GUIDANCE, SpellNames.GUIDANCE, SpellNames.LIGHT, SpellNames.RESISTANCE,
                    SpellNames.BANE, SpellNames.BLESS, SpellNames.BLESS, SpellNames.INFLICT_LIGHT_WOUNDS, SpellNames.SHIELD_OF_FAITH,
                    SpellNames.AID, SpellNames.BULLS_STRENGTH, SpellNames.SHATTER, SpellNames.SOUND_BURST,
                    SpellNames.DISPEL_MAGIC, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.CONTAGION,
                };
                foreach (NPCDefinition d in defs)
                {
                    Assert(d.CharacterAlignment == Alignment.ChaoticEvil, "Troglodyte cleric 5: chaotic evil (MM p.246-247)", d.CharacterAlignment.ToString());
                    Assert(d.ClericDomains.SequenceEqual(new[] { "Evil", "Destruction" }), "DR2: " + d.Name + " has Evil and Destruction", string.Join(", ", d.ClericDomains));
                    Assert(d.ClericSpontaneousChoice == SpontaneousCastingType.Inflict, "R6: " + d.Name + " converts into inflict spells (PHB p.32)");
                    Assert(Ids(d).SequenceEqual(expected), "DR2, DR3: " + d.Name + " has the DMG p.114-115 list with its domain and alignment swaps",
                        string.Join(", ", Ids(d)));
                    Assert(!Ids(d).Contains(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL), "DR3: no [Good] magic circle against evil for a chaotic evil cleric");
                    Assert(HasSampleGear(d, NpcSpellLoadouts.SampleFor("Cleric", 5), "troglodyte"),
                        "Gear: " + d.Name + " carries the sample's two scrolls of cure light wounds", string.Join(", ", d.BackpackItemIds));
                    Assert(d.SpellLoadoutId == NpcSpellLoadouts.Cleric5Id, "Troglodyte cleric 5: the loadout id is " + NpcSpellLoadouts.Cleric5Id, d.SpellLoadoutId);
                }
                if (defs.Count > 0)
                {
                    NpcLoadoutReport r = Rebuild(defs[0], "Cleric", 5, "troglodyte");
                    List<string> swaps = r.Swaps.Select(s => s.Rule + ":" + s.FromSpellId + ">" + s.ToSpellId).ToList();
                    var want = new[]
                    {
                        "DR2 domain:" + SpellNames.SANCTUARY + ">" + SpellNames.INFLICT_LIGHT_WOUNDS,
                        "DR2 domain:" + SpellNames.CURE_MODERATE_WOUNDS + ">" + SpellNames.SHATTER,
                        "DR3 barred:" + SpellNames.MAGIC_CIRCLE_AGAINST_EVIL + ">" + SpellNames.MAGIC_CIRCLE_AGAINST_GOOD,
                        "DR2 domain:" + SpellNames.PROTECTION_FROM_ENERGY + ">" + SpellNames.CONTAGION,
                    };
                    Assert(swaps.SequenceEqual(want), "DR2, DR3: the troglodyte cleric's swaps are listed", string.Join("; ", swaps));
                }

                // The same sample for its own race keeps its domains, conversion and list (DR1 a).
                NPCDefinition human = NPCDatabase.Get("human_warrior") != null ? NPCDatabase.Get("human_warrior").Clone() : null;
                Assert(human != null, "DR1 a: the human_warrior template exists");
                if (human != null)
                {
                    human.KnownSpellIds.Clear();
                    human.PreparedSpellSlotIds.Clear();
                    human.PreparedSpellEntries.Clear();
                    human.CharacterAlignment = Alignment.NeutralGood;
                    NpcLoadoutReport r = NpcSpellLoadoutBuilder.Apply(human, "Cleric", 5, "human_warrior");
                    NpcSpellSample sample = NpcSpellLoadouts.SampleFor("Cleric", 5);
                    var verbatim = sample.Spells.SelectMany(s => Enumerable.Repeat(s.SpellId, s.Count)).ToList();
                    Assert(r.Applied && r.Swaps.Count == 0 && Ids(human).SequenceEqual(verbatim) && human.ClericDomains.SequenceEqual(new[] { "Healing", "Protection" })
                           && human.ClericSpontaneousChoice == SpontaneousCastingType.Cure,
                        "DR1 a: a neutral good human cleric 5 gets the sample verbatim (Healing, Protection, cure conversion)", r.Summary());
                }
            }
            finally
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            }
        }

        /// <summary>
        /// True when <paramref name="def"/>'s backpack is the base creature's backpack plus exactly the sample's gear ids
        /// (the base creature keeps its own weapons and gear: the sample's non-consumables are not given, NpcSpellSample.GearNotGiven).
        /// </summary>
        private static bool HasSampleGear(NPCDefinition def, NpcSpellSample sample, string baseId)
        {
            NPCDefinition template = NPCDatabase.Get(baseId);
            var left = new List<string>(def.BackpackItemIds);
            foreach (string gear in sample.GearItemIds)
            {
                if (!left.Remove(gear))
                    return false;
            }
            var baseItems = template != null ? new List<string>(template.BackpackItemIds) : new List<string>();
            foreach (string item in left)
            {
                if (!baseItems.Remove(item))
                    return false;
            }
            return baseItems.Count == 0;
        }

        /// <summary>Runs the builder again on a copy of <paramref name="def"/> with its lists cleared, for the swap report.</summary>
        private static NpcLoadoutReport Rebuild(NPCDefinition def, string cls, int level, string race)
        {
            NPCDefinition copy = def.Clone();
            copy.KnownSpellIds.Clear();
            copy.PreparedSpellEntries.Clear();
            copy.BackpackItemIds.Clear();
            return NpcSpellLoadoutBuilder.Apply(copy, cls, level, race);
        }

        /// <summary>
        /// The failing check that replaced the spawn warning for these rows (ENC-021; CRE-062's warning in
        /// GameManager.InitializeNPCFromDefinition stays for other definitions): every DMG dungeon row of levels 1-8 with a
        /// full casting class spawns each caster with a spell list.
        /// </summary>
        private static void TestEveryDmgCasterRowHasSpells()
        {
            int rows = 0;
            var gaps = new List<string>();
            for (int level = 1; level <= 8; level++)
            {
                DungeonEncounterTable table = DungeonEncounterTableManager.GetTable(level);
                if (table == null)
                    continue;
                foreach (DungeonEncounterTableEntry entry in table.Entries)
                {
                    if (entry == null || entry.IsCascade)
                        continue;
                    bool caster = entry.Creatures.Any(c => !string.IsNullOrEmpty(c.TemplateClass)
                        && CasterClassRegistry.Get(c.TemplateClass) != null && CasterClassRegistry.Get(c.TemplateClass).Kind != CasterKind.Partial);
                    if (!caster)
                        continue;
                    rows++;
                    DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(entry.ToEncounterDefinition());
                    try
                    {
                        foreach (NPCDefinition d in spawn.Definitions)
                        {
                            CasterClassInfo info = CasterClassRegistry.Get(d.CharacterClass);
                            if (info == null || info.Kind == CasterKind.Partial)
                                continue;
                            bool hasList = d.KnownSpellIds.Count > 0 || d.PreparedSpellEntries.Count > 0 || d.PreparedSpellSlotIds.Count > 0;
                            if (!hasList)
                                gaps.Add(level + "/" + entry.MinRoll + " " + d.Name);
                        }
                        if (spawn.Count == 0)
                            gaps.Add(level + "/" + entry.MinRoll + " spawned nothing: " + string.Join("; ", spawn.Warnings));
                    }
                    finally
                    {
                        DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                    }
                }
            }
            Assert(rows == 3, "ENC-021: the DMG tables of levels 1-8 have three caster rows (5/89-90, 6/89-90, 8/89-90)", rows.ToString());
            Assert(gaps.Count == 0, "ENC-021: every DMG caster row's caster spawns with a spell list (the spawn warning is a failing check here)",
                string.Join("; ", gaps));
        }

        /// <summary>DR1 d: a class and level with no sample takes its DC1 order (a hobgoblin Cleric 3, DungeonEncounterExamples).</summary>
        private static void TestNoSampleFallsBackToPreference()
        {
            NPCDefinition t = NPCDatabase.Get("hobgoblin");
            if (t == null)
            {
                Assert(false, "DR1 d: the hobgoblin template exists");
                return;
            }
            NPCDefinition d = t.Clone();
            d.KnownSpellIds.Clear();
            d.PreparedSpellSlotIds.Clear();
            d.PreparedSpellEntries.Clear();
            NpcLoadoutReport r = NpcSpellLoadoutBuilder.Apply(d, "Cleric", 3, "hobgoblin");
            // Cleric 3: 4/2/1 base (PHB Table 3-6).
            Assert(r.Applied && d.SpellLoadoutId == "dc1:cleric3" && d.PreparedSpellEntries.Count == 7
                   && d.PreparedSpellEntries.Count(e => e.SpellId == SpellNames.BANE) == 1 && d.PreparedSpellEntries.Any(e => e.SpellId == SpellNames.AID),
                "DR1 d: a cleric 3 with no sample prepares its DC1 order to its base spells per day (4/2/1)", r.Summary() + " [" + string.Join(", ", Ids(d)) + "]");
            Assert(d.ClericDomains.SequenceEqual(new[] { "Evil", "Destruction" }), "DR1 d: its domains are the hobgoblin's first two, Evil and Destruction (MM p.154)",
                string.Join(", ", d.ClericDomains));

            NPCDefinition s = t.Clone();
            s.KnownSpellIds.Clear();
            NpcLoadoutReport rs = NpcSpellLoadoutBuilder.Apply(s, "Sorcerer", 3, "hobgoblin");
            Assert(rs.Applied && s.KnownSpellIds.Count == 5 + 3, "DR1 d: a sorcerer 3 knows its Table 3-17 count from the DC1 order (5/3)", rs.Summary());

            // Batch 15 step 10 (DC2): an adept class level with no list takes the adept order to Table 4-2's base spells per day
            // (DMG p.107: 3/1 at 1st), as every prepared class does under DR1 d; its Wisdom bonus slot is filled at spawn
            // (FillRule.FillByPreference, SPL-345). goblin_adept's own list (NpcSpellLoadouts.PreferenceFill) is a definition's.
            NPCDefinition a = t.Clone();
            a.KnownSpellIds.Clear();
            a.PreparedSpellSlotIds.Clear();
            a.PreparedSpellEntries.Clear();
            NpcLoadoutReport ra = NpcSpellLoadoutBuilder.Apply(a, "Adept", 1, "hobgoblin");
            Assert(ra.Applied && a.SpellLoadoutId == "dc1:adept1"
                   && Ids(a).SequenceEqual(new[] { SpellNames.CURE_MINOR_WOUNDS, SpellNames.TOUCH_OF_FATIGUE, SpellNames.GUIDANCE, SpellNames.CURE_LIGHT_WOUNDS })
                   && a.PreparedSpellEntries.All(e => e.ClassName == "Adept"),
                "DR1 d: an adept 1 with no list prepares the adept order to its base spells per day (3/1, DMG Table 4-2)", ra.Summary() + " [" + string.Join(", ", Ids(a)) + "]");

            NPCDefinition f = t.Clone();
            NpcLoadoutReport rf = NpcSpellLoadoutBuilder.Apply(f, "Fighter", 5, "hobgoblin");
            NpcLoadoutReport rp = NpcSpellLoadoutBuilder.Apply(t.Clone(), "Paladin", 5, "hobgoblin");
            Assert(!rf.Applied && !rp.Applied && f.SpellLoadoutId == null, "The builder leaves a fighter and a partial caster alone");
        }

        /// <summary>
        /// DR2 through PHB p.32 (CHR-078): a troglodyte cleric takes the first two of MM p.247's domains (DC6's order: Evil,
        /// Destruction, Chaos, Death) that its alignment allows, never an alignment domain it may not hold.
        /// </summary>
        private static void TestRaceDomainsFollowAlignment()
        {
            NPCDefinition t = NPCDatabase.Get("troglodyte");
            Assert(t != null, "DR2: the troglodyte template exists");
            if (t == null)
                return;
            var cases = new (Alignment alignment, string[] domains, SpontaneousCastingType conversion)[]
            {
                (Alignment.ChaoticEvil, new[] { "Evil", "Destruction" }, SpontaneousCastingType.Inflict),
                (Alignment.NeutralGood, new[] { "Destruction", "Death" }, SpontaneousCastingType.Cure),
                (Alignment.ChaoticNeutral, new[] { "Destruction", "Chaos" }, SpontaneousCastingType.Cure),
                (Alignment.LawfulEvil, new[] { "Evil", "Destruction" }, SpontaneousCastingType.Inflict),
            };
            foreach (var c in cases)
            {
                NPCDefinition d = t.Clone();
                d.KnownSpellIds.Clear();
                d.PreparedSpellSlotIds.Clear();
                d.PreparedSpellEntries.Clear();
                d.CharacterAlignment = c.alignment;
                NpcLoadoutReport r = NpcSpellLoadoutBuilder.Apply(d, "Cleric", 5, "troglodyte");
                Assert(r.Applied && d.ClericDomains.SequenceEqual(c.domains)
                       && d.ClericDomains.All(x => GameManager.ClericDomainMatchesAlignment(x, c.alignment))
                       && d.ClericSpontaneousChoice == c.conversion,
                    "DR2, PHB p.32: a " + c.alignment + " troglodyte cleric takes " + string.Join(" and ", c.domains) + " and converts into " + c.conversion,
                    string.Join(", ", d.ClericDomains) + " / " + d.ClericSpontaneousChoice + " / " + r.Summary());
            }
        }

        /// <summary>DR1 d for a wizard: its chosen spells go in its spellbook with every cantrip (PHB p.57), so each entry is a spell it owns.</summary>
        private static void TestWizardSpellbook()
        {
            NPCDefinition d = PrepareHobgoblinWizard(out DungeonEncounterSpawner.SpawnResult spawn);
            try
            {
                Assert(d != null, "DR1 d: a hobgoblin Wizard 3 entry spawns a wizard", string.Join("; ", spawn.Warnings));
                if (d == null)
                    return;
                List<string> missing = d.PreparedSpellEntries.Select(e => e.SpellId).Where(id => !d.KnownSpellIds.Contains(id)).Distinct().ToList();
                Assert(d.SpellLoadoutId == "dc1:wizard3" && d.PreparedSpellEntries.Count == 4 + 2 + 1 && missing.Count == 0
                       && SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0).All(s => s == null || d.KnownSpellIds.Contains(s.SpellId)),
                    "DR1 d: a wizard 3 prepares its DC1 order (4/2/1) from a spellbook holding each of those spells and every cantrip (PHB p.57)",
                    d.SpellLoadoutId + " [" + string.Join(", ", Ids(d)) + "] missing [" + string.Join(", ", missing) + "]");
            }
            finally
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            }
        }

        /// <summary>A hobgoblin Wizard 3 through the spawner (an elite DMG NPC, as a row labelled "NPC" or DungeonEncounterSpawner.BuildFromStrings gives).</summary>
        private static NPCDefinition PrepareHobgoblinWizard(out DungeonEncounterSpawner.SpawnResult spawn)
        {
            var e = new EncounterDefinition();
            e.Entries.Add(new EncounterCreatureEntry
            {
                BaseCreatureId = "hobgoblin",
                TemplateClass = "Wizard",
                TemplateLevel = 3,
                Count = 1,
                Advancement = ClassAdvancement.DmgNpc
            });
            spawn = DungeonEncounterSpawner.PrepareEncounter(e);
            return spawn.Definitions.FirstOrDefault(x => x.CharacterClass == "Wizard");
        }

        // ── Play mode: the spawn and the pool reset ──

        private static void TestSpawnedLoadouts()
        {
            var made = new List<CharacterController>();
            var spawns = new List<DungeonEncounterSpawner.SpawnResult>();
            try
            {
                NPCDefinition sorcerer = PrepareRow(5, 89, out DungeonEncounterSpawner.SpawnResult s1).FirstOrDefault(x => x.CharacterClass == "Sorcerer");
                spawns.Add(s1);
                NPCDefinition druid = PrepareRow(6, 89, out DungeonEncounterSpawner.SpawnResult s2).FirstOrDefault(x => x.CharacterClass == "Druid");
                spawns.Add(s2);
                NPCDefinition cleric = PrepareRow(8, 89, out DungeonEncounterSpawner.SpawnResult s3).FirstOrDefault(x => x.CharacterClass == "Cleric");
                spawns.Add(s3);

                if (sorcerer != null)
                {
                    CharacterController c = Spawn(made, "B15S8_Sorcerer", sorcerer);
                    SpellcastingComponent sc = c.Spellcasting;
                    SpontaneousCastingData known = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
                    Assert(known != null && known.GetKnownSpellsAtLevel(0).Count == 6 && known.GetKnownSpellsAtLevel(1).Count == 4 && known.GetKnownSpellsAtLevel(2).Count == 2,
                        "Spawn: the kobold sorcerer knows 6/4/2", known == null ? "no sorcerer data" : known.GetKnownSpellsAtLevel(0).Count + "/" + known.GetKnownSpellsAtLevel(1).Count + "/" + known.GetKnownSpellsAtLevel(2).Count);
                    Assert(sc != null && sc.GetCastablePreparedSpells().Any(x => x.SpellId == SpellNames.MAGIC_MISSILE), "Spawn: the kobold sorcerer can cast Magic Missile");
                    Assert(CountItem(c, ScrollFactory.GenerateScrollId(SpellNames.WEB, "Arcane")) == 2, "Spawn: the kobold sorcerer carries 2 scrolls of web");
                }
                if (druid != null)
                {
                    CharacterController c = Spawn(made, "B15S8_Druid", druid);
                    PreparationReport rep = c.Spellcasting != null ? c.Spellcasting.LastPreparationReport : null;
                    Assert(rep != null && rep.Refused.Count == 0 && rep.Placed.Count == druid.PreparedSpellEntries.Count,
                        "Spawn: every one of the lizardfolk druid's entries is placed", rep != null ? rep.Summary() : "no report");
                    Assert(c.Spellcasting != null && c.Spellcasting.GetCastablePreparedSpells().Any(x => x.SpellId == SpellNames.CALL_LIGHTNING),
                        "Spawn: the lizardfolk druid can cast Call Lightning");

                    // DC8: the crocodile is part of the druid's CR 6 (DMG p.116-117), so the row's award is the druid's alone.
                    NPCDefinition crocDef = s2.Definitions.FirstOrDefault(x => x.CompanionOfNpc);
                    Assert(crocDef != null, "DC8: the druid row's crocodile spawn definition is marked CompanionOfNpc");
                    if (crocDef != null)
                    {
                        CharacterController croc = Spawn(made, "B15S8_Crocodile", crocDef);
                        Assert(croc.Stats.CompanionOfNpc && !c.Stats.CompanionOfNpc, "DC8: the spawned crocodile's stats carry CompanionOfNpc, the druid's do not");
                        var party = new List<CharacterController> { c };
                        int both = ExperienceCalculator.PreviewXPForCombat(party, new List<CharacterController> { c, croc }).CharacterXPAward[c];
                        int alone = ExperienceCalculator.PreviewXPForCombat(party, new List<CharacterController> { c }).CharacterXPAward[c];
                        Assert(both == alone && alone > 0, "DC8: defeating the druid and its crocodile awards the druid's XP alone (no separate award for the companion)",
                            both + " vs " + alone);
                    }
                }
                NPCDefinition wizard = PrepareHobgoblinWizard(out DungeonEncounterSpawner.SpawnResult s4);
                spawns.Add(s4);
                if (wizard != null)
                {
                    CharacterController c = Spawn(made, "B15S8_Wizard", wizard);
                    PreparationReport rep = c.Spellcasting != null ? c.Spellcasting.LastPreparationReport : null;
                    Assert(rep != null && rep.Refused.Count == 0 && rep.Placed.Count == wizard.PreparedSpellEntries.Count,
                        "Spawn: every one of a hobgoblin wizard 3's DC1 entries is placed from its spellbook", rep != null ? rep.Summary() : "no report");
                }
                if (cleric != null)
                {
                    CharacterController c = Spawn(made, "B15S8_Cleric", cleric);
                    SpellcastingComponent sc = c.Spellcasting;
                    PreparationReport rep = sc != null ? sc.LastPreparationReport : null;
                    Assert(rep != null && rep.Refused.Count == 0 && rep.Placed.Count == cleric.PreparedSpellEntries.Count,
                        "Spawn: every one of the troglodyte cleric's entries is placed", rep != null ? rep.Summary() : "no report");
                    Assert(c.Stats.ChosenDomains.SequenceEqual(new[] { "Evil", "Destruction" }), "Spawn: the troglodyte cleric's domains are Evil and Destruction");
                    SpellData conv = sc != null ? sc.GetSpontaneousSpell(1, "Cleric") : null;
                    Assert(conv != null && conv.SpellId == SpellNames.INFLICT_LIGHT_WOUNDS, "Spawn: its 1st-level conversion is Inflict Light Wounds (PHB p.32)", conv != null ? conv.SpellId : "none");
                    Assert(sc != null && sc.SpellSlots.Any(sl => sl.IsDomainSlot && sl.Level == 3 && sl.PreparedSpell != null && sl.PreparedSpell.SpellId == SpellNames.CONTAGION),
                        "Spawn: Contagion fills its 3rd-level domain slot (Destruction)");
                    Assert(CountItem(c, ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine")) == 2, "Spawn: the troglodyte cleric carries 2 scrolls of cure light wounds");

                    // CRE-046: the pool slot reused for a goblin keeps none of the cleric's spells or gear.
                    NPCDefinition goblin = NPCDatabase.Get("goblin") != null ? NPCDatabase.Get("goblin").Clone() : null;
                    Assert(goblin != null, "CRE-046: the goblin template exists");
                    if (goblin != null)
                    {
                        GameManager.Instance.InitializeNPCFromDefinition(c, goblin, SlotPos, null, null);
                        Assert(c.Spellcasting == null && c.GetComponent<SpellcastingComponent>() == null,
                            "CRE-046: a goblin spawned into the troglodyte cleric's slot has no SpellcastingComponent");
                        Assert(CountItem(c, ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine")) == 0 && c.Stats.ChosenDomains.Count == 0,
                            "CRE-046: the goblin has none of the cleric's scrolls or domains");
                    }
                }
            }
            finally
            {
                foreach (CharacterController c in made)
                {
                    if (c == null)
                        continue;
                    GameManager gm = GameManager.Instance;
                    if (gm != null && gm.Grid != null)
                        gm.Grid.ClearCreatureOccupancy(c);
                    Object.DestroyImmediate(c.gameObject);
                }
                foreach (DungeonEncounterSpawner.SpawnResult s in spawns)
                    DungeonEncounterSpawner.CleanupSpawnEntries(s);
            }
        }

        private static CharacterController Spawn(List<CharacterController> made, string name, NPCDefinition def)
        {
            var go = new GameObject(name);
            CharacterController c = go.AddComponent<CharacterController>();
            made.Add(c);
            GameManager.Instance.InitializeNPCFromDefinition(c, def.Clone(), SlotPos, null, null);
            return c;
        }

        private static int CountItem(CharacterController c, string id)
        {
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || inv.GeneralSlots == null)
                return 0;
            return inv.GeneralSlots.Where(i => i != null && i.Id == id).Sum(i => Math.Max(1, i.StackCount));
        }

        private static string Snapshot(NPCDefinition d)
        {
            if (d == null)
                return "null";
            return d.CharacterClass + "|" + d.Level + "|" + d.HitDice + "|" + d.WIS + "|" + d.CHA + "|" + d.AIBehavior + "|" + d.SpellLoadoutId
                   + "|k" + string.Join(",", d.KnownSpellIds) + "|p" + string.Join(",", d.PreparedSpellEntries.Select(e => e.SpellId))
                   + "|d" + string.Join(",", d.ClericDomains) + "|b" + string.Join(",", d.BackpackItemIds) + "|" + d.ClericSpontaneousChoice;
        }
    }
}
