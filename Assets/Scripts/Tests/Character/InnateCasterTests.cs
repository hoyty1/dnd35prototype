using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;
using Object = UnityEngine.Object;

namespace Tests.Character
{
    /// <summary>
    /// Batch 15 step 9 (R9; CRE-016 fixed, CRE-090 and CRE-135 narrowed, CRE-030 fixed; docs/designs/npc_spellcasting_batch15.md,
    /// delegated RAW reading DR1 c, owner questions Q2 and Q3): the MM monsters that cast as innate sorcerers.
    /// <list type="bullet">
    /// <item>The manifest: every printed MM sample in NpcSpellLoadouts.InnateSamples lists PHB Table 3-17's spells-known
    /// count at its caster level for each spell level it covers (the drider 7/4/2/1 at 6th, MM p.89-90; the dark naga
    /// 7/5/3/2 at 7th, MM p.192; the dragon samples, MM p.72-88), and the InnateMissing list is exactly the sample spells
    /// the game cannot give as printed (today only the CRE-313 workaround, not a RAW reading; SPL-346's Suggestion is in
    /// the game since batch 16 step 8c).</item>
    /// <item>The definitions: the drider and the dark naga carry the innate path's class and caster level (Sorcerer 6 and 7)
    /// and their printed lists verbatim; the vampire (MM p.250: a fighter 5 with no spells) lists none.</item>
    /// <item>Batch 16 step 19: the spirit naga (caster level 7, MM p.193) and the couatl (caster level 9, MM p.38) know their
    /// printed lists but for InnateMissing (CRE-313, SPL-365 and two spells the MM prints at a wrong level); the couatl's 4th
    /// level is one spell short (charm monster alone).</item>
    /// <item>Every dragon definition: the spells known per level equal PHB Table 3-17 at its age's caster level, none above
    /// the highest level it casts, every one on the sorcerer list at that level (CRE-016: the old flat first-N slice gave a
    /// caster level 1 dragon six cantrips and one of caster level 7 a 4th-level spell); the young copper, young adult black,
    /// juvenile bronze and adult green dragons know their printed samples (the copper's Command swapped by the CRE-313 workaround);
    /// a young red picks the sample's spells first by the DC1 order; an adult white (no casting sample) takes DC1.</item>
    /// <item>In Play mode (a scene GameManager): the drider and the dark naga spawned through
    /// GameManager.InitializeNPCFromDefinition know 7/4/2/1 and 7/5/3/2 with 6/7/6/4 and 6/7/7/5 spells per day (the MM's
    /// printed figures, Charisma 16 and 17, PHB Table 3-16 and Table 1-1), keep their Hit Dice as their Level (the caster
    /// level adds none), and the slot reused for a goblin keeps no spellcasting (CRE-046); a spawned vampire has no
    /// SpellcastingComponent; the templates are unchanged.</item>
    /// </list>
    /// </summary>
    public static class InnateCasterTests
    {
        private static int _passed;
        private static int _failed;

        private static readonly Vector2Int SlotPos = new Vector2Int(-48, -42);

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;

            Debug.Log("====== INNATE CASTER TESTS (batch 15 step 9, CRE-016, CRE-090, CRE-135, CRE-030) ======");

            RaceDatabase.Init();
            ClassRegistry.Init();
            SpellDatabase.Init();
            ItemDatabase.Init();
            FeatDefinitions.Init();
            NPCDatabase.Init();

            var snapshots = new Dictionary<string, string>();
            foreach (string id in new[] { "drider", "dark_naga", "spirit_naga", "couatl", "vampire", "dragon_copper_young" })
                snapshots[id] = Snapshot(NPCDatabase.Get(id));

            TestSampleManifest();
            TestInnateMissingList();
            TestMonsterDefinitions();
            TestVampireHasNoSpells();
            TestEveryDragonFollowsTable();
            TestDragonSamples();
            TestCopperSwapReport();

            if (GameManager.Instance != null)
            {
                TestSpawned();
            }
            else
            {
                Debug.Log("  (edit mode: the spawn checks need Play mode with a scene GameManager)");
            }

            foreach (KeyValuePair<string, string> kv in snapshots)
            {
                string after = Snapshot(NPCDatabase.Get(kv.Key));
                Assert(after == kv.Value, "Templates: " + kv.Key + " is unchanged (NPCDatabase.Get before and after)", kv.Value + " / " + after);
            }

            Debug.Log($"====== Innate Caster Results: {_passed} passed, {_failed} failed ======");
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
            Assert(NpcSpellLoadouts.InnateSamples.Count == 12, "Manifest: twelve printed MM samples (drider, dark naga, spirit naga, couatl, eight dragon colours)",
                NpcSpellLoadouts.InnateSamples.Count.ToString());
            foreach (NpcSpellSample s in NpcSpellLoadouts.InnateSamples)
            {
                Assert(s.ClassName == "Sorcerer" && s.ClassLevel > 0 && !string.IsNullOrEmpty(s.Source), "Manifest: " + s.Id + " is a sorcerer sample with a caster level and a source");
                int top = s.Spells.Max(x => x.Level);
                for (int level = 0; level <= top; level++)
                {
                    int printed = s.Spells.Count(x => x.Level == level);
                    int known = SpellSlotTables.Known("Sorcerer", s.ClassLevel, level);
                    Assert(printed == known, "Manifest: " + s.Id + " lists PHB Table 3-17's count of level-" + level + " spells at caster level " + s.ClassLevel,
                        printed + " listed, " + known + " known");
                }
                Assert(s.Spells.Select(x => x.SpellId).Distinct().Count() == s.Spells.Count, "Manifest: " + s.Id + " lists no spell twice");
            }
            Assert(NpcSpellLoadouts.DragonSampleFor(DragonType.White) == null && NpcSpellLoadouts.DragonSampleFor(DragonType.Brass) == null,
                "Manifest: the white and brass dragons have no casting sample (young white MM p.78, wyrmling brass MM p.80)");
            Assert(NpcSpellLoadouts.SampleFor("Sorcerer", 5) != null && NpcSpellLoadouts.SampleFor("Sorcerer", 5).Id == NpcSpellLoadouts.Sorcerer5Id,
                "Manifest: the MM samples stay out of the DMG class samples (SampleFor(Sorcerer, 5) is still the DMG kobold)");
        }

        private static void TestInnateMissingList()
        {
            var computed = new List<string>();
            foreach (NpcSpellSample s in NpcSpellLoadouts.InnateSamples)
            {
                foreach (NpcSampleSpell spell in s.Spells)
                {
                    SpellData data = SpellDatabase.GetSpellQuiet(spell.SpellId);
                    if (data == null || !NpcSpellLoadoutBuilder.OnClassListAt(data, "Sorcerer", spell.Level))
                        computed.Add(s.Id + ":" + spell.SpellId);
                }
            }
            List<string> listed = NpcSpellLoadouts.InnateMissing.Select(m => m.SampleId + ":" + m.SpellId).ToList();
            Assert(computed.OrderBy(x => x).SequenceEqual(listed.OrderBy(x => x)),
                "InnateMissing is exactly the MM sample spells the game cannot give a sorcerer as printed",
                "computed [" + string.Join(", ", computed) + "], listed [" + string.Join(", ", listed) + "]");
            Assert(NpcSpellLoadouts.InnateMissing.Where(m => m.SampleId != NpcSpellLoadouts.CouatlId).All(m => m.Issue == "CRE-313"),
                "Every InnateMissing entry but the couatl's names CRE-313 (Suggestion, SPL-346, is in the game since batch 16 step 8c)");
            string couatl = string.Join(",", NpcSpellLoadouts.InnateMissing.Where(m => m.SampleId == NpcSpellLoadouts.CouatlId && m.Issue != "CRE-313")
                .Select(m => m.SpellId + "=" + m.Issue).OrderBy(x => x, StringComparer.Ordinal));
            Assert(couatl == "gaseous_form=SPL-365,obscuring_mist=MM level,wind_wall=MM level",
                "The couatl's others: gaseous form is not in the game (SPL-365); obscuring mist and wind wall are printed at levels they do not have (MM p.38)", couatl);
        }

        // ── Definitions ──

        private static void TestMonsterDefinitions()
        {
            CheckMonster("drider", NpcSpellLoadouts.DriderId, 6, 6);
            CheckMonster("dark_naga", NpcSpellLoadouts.DarkNagaId, 7, 9);
            // Batch 16 step 19 (Q2's default): the printed list but for the InnateMissing spells.
            CheckMonster("spirit_naga", NpcSpellLoadouts.SpiritNagaId, 7, 9, new[] { 7, 5, 3, 2 });
            CheckMonster("couatl", NpcSpellLoadouts.CouatlId, 9, 9, new[] { 8, 5, 4, 3, 1 });
            var report = new NpcLoadoutReport();
            NpcSpellLoadoutBuilder.InnateKnownSpells(NpcSpellLoadouts.InnateSampleFor(NpcSpellLoadouts.CouatlId), 9, report);
            Assert(report.Swaps.Count(s => s.Rule == "MM level") == 2 && report.Swaps.Count(s => s.Rule == "DR4 missing" && s.FromSpellId == MonsterSpellLikeData.GaseousForm) == 1,
                "Report: the couatl's obscuring mist and wind wall are 'MM level' swaps and its gaseous form a DR4 one", report.Summary());
        }

        /// <summary><paramref name="known"/> null: the printed list verbatim; else these counts per spell level, with every printed spell the game can give.</summary>
        private static void CheckMonster(string id, string sampleId, int casterLevel, int hitDice, int[] known = null)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            NpcSpellSample sample = NpcSpellLoadouts.InnateSampleFor(sampleId);
            Assert(def != null && sample != null, id + ": the definition and its MM sample exist");
            if (def == null || sample == null)
                return;
            Assert(def.InnateSpellcastingClass == "Sorcerer" && def.InnateCasterLevel == casterLevel,
                id + ": casts as an innate sorcerer of caster level " + casterLevel + " (R9)", (def.InnateSpellcastingClass ?? "null") + " " + def.InnateCasterLevel);
            Assert(def.HitDice == hitDice, id + ": its Hit Dice stay " + hitDice, def.HitDice.ToString());
            List<string> expected = sample.Spells.Select(x => x.SpellId).ToList();
            if (known == null)
            {
                Assert(def.KnownSpellIds != null && def.KnownSpellIds.SequenceEqual(expected),
                    id + ": knows its printed list verbatim (" + sample.Source + ")", def.KnownSpellIds == null ? "null" : string.Join(",", def.KnownSpellIds));
            }
            else
            {
                List<string> ids = def.KnownSpellIds ?? new List<string>();
                var missing = new HashSet<string>(NpcSpellLoadouts.InnateMissing.Where(m => m.SampleId == sampleId).Select(m => m.SpellId));
                string counts = string.Join("/", Enumerable.Range(0, known.Length).Select(l => ids.Count(x => SpellDatabase.GetSpellQuiet(x) != null
                    && NpcSpellLoadoutBuilder.OnClassListAt(SpellDatabase.GetSpellQuiet(x), "Sorcerer", l))));
                Assert(counts == string.Join("/", known) && ids.Count == known.Sum() && ids.Distinct().Count() == ids.Count
                       && expected.Where(x => !missing.Contains(x)).All(ids.Contains),
                    id + ": knows " + string.Join("/", known) + " sorcerer spells, every printed one the game can give (" + sample.Source + ")", counts + " [" + string.Join(",", ids) + "]");
            }
            Assert(def.SpellLoadoutId == sampleId, id + ": SpellLoadoutId names its MM sample", def.SpellLoadoutId ?? "null");
            Assert(GameManager.DefinitionGivesSpellList(def, null), id + ": DefinitionGivesSpellList (the innate path) gives it spellcasting");
        }

        private static void TestVampireHasNoSpells()
        {
            NPCDefinition v = NPCDatabase.Get("vampire");
            Assert(v != null, "CRE-030: the vampire template exists");
            if (v == null)
                return;
            Assert((v.KnownSpellIds == null || v.KnownSpellIds.Count == 0) && (v.PreparedSpellSlotIds == null || v.PreparedSpellSlotIds.Count == 0)
                   && (v.PreparedSpellEntries == null || v.PreparedSpellEntries.Count == 0) && string.IsNullOrEmpty(v.InnateSpellcastingClass),
                "CRE-030: the vampire (MM p.250, a fighter 5) lists no spells (Q3)");
            Assert(!GameManager.DefinitionGivesSpellList(v, null), "CRE-030: DefinitionGivesSpellList is false for the vampire");
        }

        // ── Dragons ──

        private static IEnumerable<NPCDefinition> Dragons()
            => NPCDatabase.AllNPCs.Where(d => d != null && d.CreatureType == "Dragon" && d.Id != null && d.Id.StartsWith("dragon_", StringComparison.Ordinal));

        private static void TestEveryDragonFollowsTable()
        {
            int checkedDragons = 0, casters = 0;
            var bad = new List<string>();
            var levelsSeen = new HashSet<int>();
            foreach (NPCDefinition d in Dragons())
            {
                checkedDragons++;
                int cl = d.InnateCasterLevel;
                List<string> known = d.KnownSpellIds ?? new List<string>();
                if (cl <= 0)
                {
                    if (known.Count > 0)
                        bad.Add(d.Id + ": caster level 0 with " + known.Count + " spells");
                    continue;
                }
                casters++;
                levelsSeen.Add(cl);
                int highest = SpellSlotTables.HighestSpellLevel("Sorcerer", cl);
                var byLevel = new Dictionary<int, int>();
                foreach (string id in known)
                {
                    SpellData s = SpellDatabase.GetSpellQuiet(id);
                    if (s == null || !SpellcastingComponent.IsOnClassList(s, "Sorcerer"))
                    {
                        bad.Add(d.Id + ": " + id + " is not a sorcerer spell in the game");
                        continue;
                    }
                    int level = SpellcastingComponent.SpellLevelForClass(s, "Sorcerer");
                    if (level > highest)
                        bad.Add(d.Id + ": " + id + " is level " + level + ", above the highest it casts (" + highest + ")");
                    byLevel[level] = byLevel.TryGetValue(level, out int n) ? n + 1 : 1;
                }
                for (int level = 0; level <= highest; level++)
                {
                    int want = Math.Max(0, SpellSlotTables.Known("Sorcerer", cl, level));
                    int got = byLevel.TryGetValue(level, out int n) ? n : 0;
                    if (got != want)
                        bad.Add(d.Id + ": " + got + " level-" + level + " spells, Table 3-17 gives " + want + " at caster level " + cl);
                }
                if (known.Distinct().Count() != known.Count)
                    bad.Add(d.Id + ": a spell known twice");
                if (d.InnateSpellcastingClass != "Sorcerer")
                    bad.Add(d.Id + ": innate class " + (d.InnateSpellcastingClass ?? "null"));
            }
            Assert(checkedDragons == 60, "CRE-016: sixty dragon definitions (10 colours x 6 ages)", checkedDragons.ToString());
            Assert(casters > 0 && levelsSeen.SetEquals(new[] { 1, 3, 5, 7 }), "CRE-016: the dragons that cast span caster levels 1, 3, 5 and 7 (MM p.69 age tables)",
                casters + " casters; levels " + string.Join(",", levelsSeen.OrderBy(x => x)));
            Assert(bad.Count == 0, "CRE-016: every dragon knows PHB Table 3-17's count per spell level at its caster level, none above what it casts, all sorcerer spells",
                string.Join("; ", bad));
        }

        private static void TestDragonSamples()
        {
            // Verbatim at the sample's own caster level (DR1 c), but for DR4 (a spell the game lacks) and the CRE-313 workaround.
            CheckDragon("dragon_copper_young", 1, new[] { SpellNames.DANCING_LIGHTS, SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND, SpellNames.GREASE, SpellNames.CAUSE_FEAR },
                "the young copper knows its MM p.83-84 sample, Command swapped for Cause Fear (the CRE-313 workaround)");
            CheckDragon("dragon_black_young_adult", 1, NpcSpellLoadouts.DragonSampleFor(DragonType.Black).Spells.Select(x => x.SpellId).ToArray(),
                "the young adult black knows its MM p.72 sample verbatim");
            CheckDragon("dragon_bronze_juvenile", 3, NpcSpellLoadouts.DragonSampleFor(DragonType.Bronze).Spells.Select(x => x.SpellId).ToArray(),
                "the juvenile bronze knows its MM p.82 sample verbatim");
            CheckDragon("dragon_green_adult", 5, NpcSpellLoadouts.DragonSampleFor(DragonType.Green).Spells.Select(x => x.SpellId).ToArray(),
                "the adult green knows its MM p.75 sample verbatim");
            // Another age of a colour with a sample: the sample's spells of each level first by the DC1 order.
            CheckDragon("dragon_red_young", 1, new[] { SpellNames.GHOST_SOUND, SpellNames.MAGE_HAND, SpellNames.READ_MAGIC, SpellNames.DANCING_LIGHTS, SpellNames.MAGIC_MISSILE, SpellNames.SHIELD },
                "a young red picks its colour's sample spells (MM p.77) first by the DC1 order");
            // No casting sample: DC1 alone (DR1 d).
            var white = new List<string>();
            white.AddRange(NpcSpellLoadouts.Preference("Sorcerer", 0).Take(4));
            white.AddRange(NpcSpellLoadouts.Preference("Sorcerer", 1).Take(2));
            CheckDragon("dragon_white_adult", 1, white.ToArray(), "an adult white (no casting sample) takes the sorcerer's DC1 order");
            Assert(DragonData.GetSpellsForCasterLevel(DragonType.Gold, 7).SequenceEqual(DragonData.GetSpellsForCasterLevel(DragonType.Gold, 7)),
                "The dragon lists are deterministic (the same list on every call)");
            Assert(DragonData.GetSpellsForCasterLevel(DragonType.Red, 0).Count == 0, "Caster level 0: no spells");
        }

        private static void CheckDragon(string id, int casterLevel, string[] expected, string what)
        {
            NPCDefinition d = NPCDatabase.Get(id);
            Assert(d != null, id + ": exists");
            if (d == null)
                return;
            Assert(d.InnateCasterLevel == casterLevel, id + ": caster level " + casterLevel + " (MM age table)", d.InnateCasterLevel.ToString());
            List<string> known = d.KnownSpellIds ?? new List<string>();
            Assert(known.OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)), id + ": " + what,
                "knows [" + string.Join(",", known) + "], expected [" + string.Join(",", expected) + "]");
        }

        private static void TestCopperSwapReport()
        {
            var report = new NpcLoadoutReport();
            List<string> known = NpcSpellLoadoutBuilder.InnateKnownSpells(NpcSpellLoadouts.DragonSampleFor(DragonType.Copper), 1, report);
            Assert(report.Applied && report.LoadoutId == NpcSpellLoadouts.DragonSampleId(DragonType.Copper) && known.Count == 6,
                "Report: the young copper's loadout is its MM sample, six spells", report.Summary());
            Assert(report.Swaps.Count == 1 && report.Swaps[0].FromSpellId == SpellNames.COMMAND && report.Swaps[0].ToSpellId == SpellNames.CAUSE_FEAR
                   && report.Swaps[0].Rule == "CRE-313 workaround",
                "Report: the one swap is the CRE-313 workaround (not a RAW reading), Command (a cleric spell the copper casts as arcane, MM p.83) to Cause Fear", report.Summary());
            var gold = new NpcLoadoutReport();
            List<string> goldKnown = NpcSpellLoadoutBuilder.InnateKnownSpells(NpcSpellLoadouts.DragonSampleFor(DragonType.Gold), 7, gold);
            Assert(gold.Swaps.Count == 3 && gold.Swaps.All(s => s.ToSpellId != null)
                   && gold.Swaps.Count(s => s.Rule == "CRE-313 workaround") == 3
                   && gold.Swaps.Count(s => s.Rule == "DR4 missing") == 0
                   && goldKnown.Contains(SpellNames.SUGGESTION),
                "Report: the adult gold knows Suggestion as printed (batch 16 step 8c, SPL-346); its three unavailable sample spells, Shield of Faith, Cure Moderate Wounds and Searing Light, are swapped by the CRE-313 workaround",
                gold.Summary());
        }

        // ── Play mode ──

        private static void TestSpawned()
        {
            var made = new List<CharacterController>();
            try
            {
                CheckSpawn(made, "drider", 6, 6, new[] { 7, 4, 2, 1 }, new[] { 6, 7, 6, 4 });
                CharacterController naga = CheckSpawn(made, "dark_naga", 7, 9, new[] { 7, 5, 3, 2 }, new[] { 6, 7, 7, 5 });

                CheckSpawn(made, "spirit_naga", 7, 9, new[] { 7, 5, 3, 2 }, new[] { 6, 7, 7, 5 }, SpellNames.FIREBALL);
                // MM p.38 prints 8/5/4/3/2 known; the 4th-level freedom of movement has no stand-in (CRE-313).
                CharacterController couatl = CheckSpawn(made, "couatl", 9, 9, new[] { 8, 5, 4, 3, 1 }, new[] { 6, 7, 7, 7, 4 }, SpellNames.SCORCHING_RAY);
                Assert(couatl != null && couatl.Stats.SpellLikeAbilities.Count == 7, "Spawn: the couatl has its seven at-will psionics (MM p.37)",
                    couatl != null ? couatl.Stats.SpellLikeAbilities.Count.ToString() : "null");

                NPCDefinition vampire = NPCDatabase.Get("vampire");
                if (vampire != null)
                {
                    CharacterController v = Spawn(made, "B15S9_Vampire", vampire);
                    Assert(v.Spellcasting == null && v.GetComponent<SpellcastingComponent>() == null, "CRE-030: a spawned vampire has no SpellcastingComponent");
                }

                // CRE-046: the slot reused for a goblin keeps none of the naga's casting.
                NPCDefinition goblin = NPCDatabase.Get("goblin");
                if (naga != null && goblin != null)
                {
                    GameManager.Instance.InitializeNPCFromDefinition(naga, goblin.Clone(), SlotPos, null, null);
                    Assert(naga.Spellcasting == null && naga.GetComponent<SpellcastingComponent>() == null
                           && naga.Stats.GetClassLevel("Sorcerer") == 0 && string.IsNullOrEmpty(naga.Stats.InnateSpellcastingClass),
                        "CRE-046: a goblin spawned into the dark naga's slot has no SpellcastingComponent and no innate sorcerer level");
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
            }
        }

        private static CharacterController CheckSpawn(List<CharacterController> made, string id, int casterLevel, int hitDice, int[] known, int[] perDay, string castable = SpellNames.LIGHTNING_BOLT)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            Assert(def != null, id + ": the template exists");
            if (def == null)
                return null;
            CharacterController c = Spawn(made, "B15S9_" + id, def);
            SpellcastingComponent sc = c.Spellcasting;
            SpontaneousCastingData data = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
            Assert(sc != null && data != null && c.Stats.IsSpellcaster, "Spawn: " + id + " casts as a sorcerer");
            if (data == null)
                return c;
            string gotKnown = string.Join("/", Enumerable.Range(0, known.Length).Select(l => data.GetKnownSpellsAtLevel(l).Count));
            Assert(gotKnown == string.Join("/", known), "Spawn: " + id + " knows " + string.Join("/", known) + " (PHB Table 3-17 at caster level " + casterLevel + ")", gotKnown);
            int[] max = data.GetSlotsMaxArray() ?? new int[0];
            string gotDay = string.Join("/", Enumerable.Range(0, perDay.Length).Select(l => l < max.Length ? max[l] : 0));
            Assert(gotDay == string.Join("/", perDay), "Spawn: " + id + " has " + string.Join("/", perDay) + " spells per day (the MM's printed figures; PHB Table 3-16 and Table 1-1)", gotDay);
            Assert(c.Stats.GetClassLevel("Sorcerer") == casterLevel && c.Stats.Level == hitDice && c.Stats.GetHitDice() == hitDice,
                "Spawn: " + id + "'s sorcerer caster level is " + casterLevel + " and its Level stays its " + hitDice + " Hit Dice",
                "sorcerer " + c.Stats.GetClassLevel("Sorcerer") + ", Level " + c.Stats.Level + ", HD " + c.Stats.GetHitDice());
            Assert(sc.GetCastablePreparedSpells().Any(s => s.SpellId == castable), "Spawn: " + id + " can cast " + castable);
            return c;
        }

        private static CharacterController Spawn(List<CharacterController> made, string name, NPCDefinition def)
        {
            var go = new GameObject(name);
            CharacterController c = go.AddComponent<CharacterController>();
            made.Add(c);
            GameManager.Instance.InitializeNPCFromDefinition(c, def.Clone(), SlotPos, null, null);
            return c;
        }

        private static string Snapshot(NPCDefinition d)
        {
            if (d == null)
                return "null";
            return d.CharacterClass + "|" + d.Level + "|" + d.HitDice + "|" + d.CHA + "|" + d.SpellLoadoutId + "|" + d.InnateSpellcastingClass + d.InnateCasterLevel
                   + "|k" + string.Join(",", d.KnownSpellIds ?? new List<string>()) + "|p" + string.Join(",", d.PreparedSpellSlotIds ?? new List<string>());
        }
    }
}
