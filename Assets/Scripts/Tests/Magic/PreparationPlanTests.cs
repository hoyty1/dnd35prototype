using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Magic
{
    /// <summary>
    /// Batch 15 step 6 (SPL-015, CHR-078 narrowed, CHR-116 narrowed): preparation by entry. PreparationPlan places a list
    /// of PreparedSpellEntry into a prepared caster's slots by a maximum bipartite matching (augmenting paths), whatever
    /// the list's order: domain-only, regular-only and flexible entries, a lower spell in a higher slot (R4, PHB p.178),
    /// a lower domain spell in a higher domain slot (DR5), the alignment ban of a cleric or druid (R6, PHB p.32, p.35),
    /// the key score at preparation (R2, PHB p.8, p.178), metamagic entries (PHB p.88), LeaveOpen against
    /// FillByPreference, legacy id lists read by id, NPCDefinition.Clone of the entries (CRE-023) and a manifest of the
    /// Quick Start cleric's and wizard's slots. The tests need no scene: components on throwaway GameObjects, destroyed
    /// afterwards.
    /// </summary>
    public static class PreparationPlanTests
    {
        private static int _passed;
        private static int _failed;

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;

            Debug.Log("====== PREPARATION PLAN TESTS (batch 15 step 6, SPL-015) ======");

            RaceDatabase.Init();
            ClassRegistry.Init();
            SpellDatabase.Init();
            DomainDatabase.Init();
            DeityDatabase.Init();
            ItemDatabase.Init();
            FeatDefinitions.Init();
            NPCDatabase.Init();

            TestMatcherIsMaximum();
            TestDomainOnlyEntry();
            TestFlexibleEntriesAndLowerInHigher();
            TestLowerDomainSpellInHigherDomainSlot();
            TestAlignmentBan();
            TestLeaveOpenAgainstFillByPreference();
            TestMetamagicEntry();
            TestUnknownAndForeignEntries();
            TestKeyScoreAtPreparation();
            TestNpcDefinitionClonesEntries();
            TestQuickStartClericManifest();
            TestQuickStartWizardManifest();

            Debug.Log($"====== Preparation Plan Results: {_passed} passed, {_failed} failed ======");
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

        private static SpellData Spell(string id) => SpellDatabase.GetSpell(id);

        private static CharacterStats Stats(string name, string cls, int level, int intelligence = 10, int wis = 10,
            Alignment alignment = Alignment.TrueNeutral, string deityId = "", params string[] domains)
        {
            var stats = new CharacterStats(
                name: name, level: level, characterClass: cls,
                str: 10, dex: 12, con: 12, wis: wis, intelligence: intelligence, cha: 10,
                bab: level / 2, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            stats.CharacterAlignment = alignment;
            stats.DeityId = deityId ?? "";
            if (domains != null && domains.Length > 0)
                stats.ChosenDomains = new List<string>(domains);
            return stats;
        }

        private static SpellcastingComponent Create(CharacterStats stats, List<string> selected = null, List<string> preparedIds = null,
            List<PreparedSpellEntry> entries = null, FillRule rule = FillRule.LeaveOpen)
        {
            var go = new GameObject("PreparationPlanTest_" + stats.CharacterName);
            SpellcastingComponent sc = go.AddComponent<SpellcastingComponent>();
            sc.SelectedSpellIds = selected;
            sc.PreparedSpellSlotIds = preparedIds;
            sc.PreparedEntries = entries;
            sc.PreparationFillRule = rule;
            sc.Init(stats);
            return sc;
        }

        private static void Destroy(SpellcastingComponent sc)
        {
            if (sc != null)
                Object.DestroyImmediate(sc.gameObject);
        }

        private static List<PreparedSpellEntry> Entries(params string[] ids) => ids.Select(id => new PreparedSpellEntry(id)).ToList();

        private static string Id(SpellSlot s) => s != null && s.PreparedSpell != null ? s.PreparedSpell.SpellId : "-";

        private static List<SpellSlot> SlotsAt(SpellcastingComponent sc, int level, bool domain)
            => sc.SpellSlots.Where(s => s != null && s.Level == level && s.IsDomainSlot == domain && !s.IsSpecialistSlot).ToList();

        /// <summary>"L1[a,b|D:c]" for every level: the regular slots, then the domain slots.</summary>
        private static string Manifest(SpellcastingComponent sc)
        {
            var parts = new List<string>();
            foreach (int level in sc.SpellSlots.Where(s => s != null).Select(s => s.Level).Distinct().OrderBy(l => l))
            {
                string regular = string.Join(",", SlotsAt(sc, level, false).Select(Id));
                List<SpellSlot> domain = SlotsAt(sc, level, true);
                parts.Add("L" + level + "[" + regular + (domain.Count > 0 ? "|D:" + string.Join(",", domain.Select(Id)) : "") + "]");
            }
            return string.Join(" ", parts);
        }

        // ── The matcher: maximum on adversarial and random inputs ─────────────────────

        private static void TestMatcherIsMaximum()
        {
            Debug.Log("--- The matcher places the most entries the slots can hold (augmenting paths) ---");

            // Greedy in list order puts A in slot 0 and loses B; the augmenting path moves A to slot 1.
            int[] two = PreparationPlan.Match(2, 2, new List<IList<int>> { new List<int> { 0, 1 }, new List<int> { 0 } }, new List<int> { 0, 1 });
            Assert(two[0] == 1 && two[1] == 0, "A two-entry trap: both placed (A moves to slot 1)", $"[{two[0]},{two[1]}]");

            // A three-deep chain: each later entry needs the earlier entry's slot.
            var chain = new List<IList<int>> { new List<int> { 0, 1 }, new List<int> { 0, 2 }, new List<int> { 0 }, new List<int> { 1, 2 } };
            int[] c = PreparationPlan.Match(4, 3, chain, new List<int> { 0, 1, 2, 3 });
            Assert(c.Count(x => x >= 0) == 3, "A chain of four entries over three slots places three", string.Join(",", c));
            Assert(c[0] >= 0 && c[1] >= 0 && c[2] >= 0, "The three entries first in order are the ones placed", string.Join(",", c));

            // Four 1st-level entries and two 2nd-level ones over three 1st-level and two 2nd-level slots: the overflowing
            // fourth 1st-level entry must not take a 2nd-level slot that a later 2nd-level entry needs (R4 last; the
            // preferred phase runs for every entry before any entry goes up a level).
            var lowFirst = new List<IList<int>>
            {
                new List<int> { 0, 1, 2, 3, 4 }, new List<int> { 0, 1, 2, 3, 4 }, new List<int> { 0, 1, 2, 3, 4 }, new List<int> { 0, 1, 2, 3, 4 },
                new List<int> { 3, 4 }, new List<int> { 3, 4 }
            };
            var ownLevel = new List<ICollection<int>>
            {
                new HashSet<int> { 0, 1, 2 }, new HashSet<int> { 0, 1, 2 }, new HashSet<int> { 0, 1, 2 }, new HashSet<int> { 0, 1, 2 },
                new HashSet<int> { 3, 4 }, new HashSet<int> { 3, 4 }
            };
            int[] lf = PreparationPlan.Match(6, 5, lowFirst, new List<int> { 0, 1, 2, 3, 4, 5 }, ownLevel);
            Assert(lf[4] >= 3 && lf[5] >= 3 && lf[3] < 0 && lf.Take(3).All(x => x >= 0 && x <= 2),
                "4 x L1 + 2 x L2 into 3 + 2 slots: both 2nd-level entries placed, the fourth 1st-level entry refused", string.Join(",", lf));

            // Random graphs against an exhaustive search: the matching is maximum every time.
            var rng = new System.Random(20261130);
            int mismatches = 0;
            int invalid = 0;
            for (int trial = 0; trial < 400; trial++)
            {
                int n = rng.Next(1, 8), m = rng.Next(1, 8);
                var cand = new List<IList<int>>();
                for (int e = 0; e < n; e++)
                {
                    var list = new List<int>();
                    for (int s = 0; s < m; s++)
                        if (rng.NextDouble() < 0.35)
                            list.Add(s);
                    cand.Add(list.OrderBy(_ => rng.Next()).ToList());
                }
                List<int> order = Enumerable.Range(0, n).OrderBy(_ => rng.Next()).ToList();
                // Half the trials with a preferred subset per entry (the slots of its own level): still maximum.
                List<ICollection<int>> preferred = trial % 2 == 0
                    ? null
                    : cand.Select(l => (ICollection<int>)new HashSet<int>(l.Where(_ => rng.NextDouble() < 0.5))).ToList();
                int[] got = PreparationPlan.Match(n, m, cand, order, preferred);
                var used = new HashSet<int>();
                for (int e = 0; e < n; e++)
                {
                    if (got[e] < 0)
                        continue;
                    if (!cand[e].Contains(got[e]) || !used.Add(got[e]))
                        invalid++;
                }
                if (got.Count(x => x >= 0) != BruteForceMaximum(cand, 0, new bool[m]))
                    mismatches++;
            }
            Assert(invalid == 0, "400 random graphs: every placement is an accepted, unshared slot", $"{invalid} invalid");
            Assert(mismatches == 0, "400 random graphs: the matching size equals the exhaustive maximum", $"{mismatches} mismatches");
        }

        private static int BruteForceMaximum(List<IList<int>> cand, int e, bool[] used)
        {
            if (e >= cand.Count)
                return 0;
            int best = BruteForceMaximum(cand, e + 1, used);
            foreach (int s in cand[e])
            {
                if (used[s])
                    continue;
                used[s] = true;
                best = Mathf.Max(best, 1 + BruteForceMaximum(cand, e + 1, used));
                used[s] = false;
            }
            return best;
        }

        // ── Entry kinds ──────────────────────────────────────────────────────────────

        /// <summary>A domain and its 1st-level domain spell that is on no cleric list (PHB p.32: only a domain slot takes it).</summary>
        private static bool FindDomainOnlySpell(out string domain, out SpellData spell)
        {
            foreach (string d in new[] { "Fire", "Strength", "Travel", "Trickery", "Animal", "Plant", "Knowledge", "Magic", "Luck", "Air", "Earth", "Water" })
            {
                SpellData s = SpellDatabase.GetDomainSpells(d, 1).FirstOrDefault(x => x != null && !SpellcastingComponent.IsOnClassList(x, "Cleric"));
                if (s != null)
                {
                    domain = d;
                    spell = s;
                    return true;
                }
            }
            domain = null;
            spell = null;
            return false;
        }

        private static void TestDomainOnlyEntry()
        {
            Debug.Log("--- A domain-only spell listed first still goes in the domain slot (PHB p.32) ---");
            bool found = FindDomainOnlySpell(out string domain, out SpellData only);
            Assert(found, "Some domain has a 1st-level spell on no cleric list", found ? domain + ":" + only.SpellId : "none");
            if (!found)
                return;

            SpellcastingComponent sc = null;
            try
            {
                // Cleric 3, Wis 16: L1 is three regular slots and one domain slot. The domain-only spell is listed first,
                // where the old positional loader would have tried a regular slot and lost it.
                sc = Create(Stats("DomainOnly", "Cleric", 3, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { domain, "Good" }),
                    entries: Entries(only.SpellId, SpellNames.BLESS, SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH));
                PreparationReport r = sc.LastPreparationReport;
                Assert(r != null && r.Placed.Count == 4 && r.Refused.Count == 0, "All four 1st-level entries are placed", r != null ? r.Summary() : "no report");
                SpellSlot dom = SlotsAt(sc, 1, true).FirstOrDefault();
                Assert(Id(dom) == only.SpellId, $"{only.Name} sits in the 1st-level domain slot", Manifest(sc));
                Assert(string.Join(",", SlotsAt(sc, 1, false).Select(Id)) == SpellNames.BLESS + "," + SpellNames.BLESS + "," + SpellNames.SHIELD_OF_FAITH,
                    "The regular slots hold Bless, Bless, Shield of Faith in list order", Manifest(sc));
                Assert(!sc.CanPrepareInSlot(only, SlotsAt(sc, 1, false)[0]), $"{only.Name} is refused by a regular slot (not on the cleric list)");
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                // The legacy positional list: the domain-only spell at a regular index, read by id.
                sc = Create(Stats("DomainOnlyIds", "Cleric", 3, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { domain, "Good" }),
                    preparedIds: new List<string> { "", "", "", "", only.SpellId, SpellNames.BLESS, SpellNames.BLESS, SpellNames.BLESS });
                Assert(Id(SlotsAt(sc, 1, true).FirstOrDefault()) == only.SpellId && sc.LastPreparationReport.Refused.Count == 0,
                    "A legacy id list is read by id: the domain-only spell at a regular index lands in the domain slot (SPL-015)", Manifest(sc));
                Assert(SlotsAt(sc, 0, false).All(s => !s.HasSpell), "Empty legacy ids leave their slots open (LeaveOpen)", Manifest(sc));
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestFlexibleEntriesAndLowerInHigher()
        {
            Debug.Log("--- Five 1st-level entries for four 1st-level slots: the fifth fills a 2nd-level slot (PHB p.178) ---");
            SpellcastingComponent sc = null;
            try
            {
                // Protection from Evil (Clr 1, Good 1) and Cure Light Wounds (Clr 1, Healing 1) are flexible; Bless is regular only.
                sc = Create(Stats("Flexible", "Cleric", 3, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Healing", "Good" }),
                    entries: Entries(SpellNames.PROTECTION_FROM_EVIL, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.BLESS, SpellNames.BLESS, SpellNames.BLESS));
                PreparationReport r = sc.LastPreparationReport;
                Assert(r.Placed.Count == 5 && r.Refused.Count == 0, "All five are placed", r.Summary());
                Assert(SlotsAt(sc, 1, false).Count(s => Id(s) == SpellNames.BLESS) == 3, "The three Bless (regular only) take the three regular 1st-level slots", Manifest(sc));
                SpellSlot dom1 = SlotsAt(sc, 1, true).First();
                Assert(Id(dom1) == SpellNames.PROTECTION_FROM_EVIL, "The first flexible entry takes the 1st-level domain slot", Manifest(sc));
                PreparationPlacement higher = r.Placed.FirstOrDefault(p => p.LowerInHigher);
                Assert(higher != null && higher.Spell.SpellId == SpellNames.CURE_LIGHT_WOUNDS && higher.Slot.Level == 2 && !higher.Slot.IsDomainSlot,
                    "Cure Light Wounds goes in a regular 2nd-level slot, a lower spell in a higher slot", Manifest(sc));
                Assert(r.Placed.Count(p => p.LowerInHigher) == 1, "Only one entry is placed above its level", r.Summary());
                Assert(r.OpenSlots == 4 + 2, "LeaveOpen: the 4 orison slots and the two other 2nd-level slots stay open", $"open {r.OpenSlots}; {Manifest(sc)}");
                Assert(sc.CanCastSpell(Spell(SpellNames.CURE_LIGHT_WOUNDS)), "The Cure Light Wounds in the 2nd-level slot is castable");
            }
            finally
            {
                Destroy(sc);
            }

            Debug.Log("--- An overflowing lower entry never takes the higher slot a later entry needs at its own level ---");
            try
            {
                // Wizard 3, Int 16: three 1st-level and two 2nd-level slots. Four Magic Missiles listed before two Scorching Rays.
                sc = Create(Stats("Overflow", "Wizard", 3, intelligence: 16), new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.SCORCHING_RAY },
                    entries: Entries(SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE,
                        SpellNames.SCORCHING_RAY, SpellNames.SCORCHING_RAY));
                PreparationReport r = sc.LastPreparationReport;
                Assert(SlotsAt(sc, 1, false).Count == 3 && SlotsAt(sc, 2, false).Count == 2, "The wizard has three 1st-level and two 2nd-level slots", Manifest(sc));
                Assert(SlotsAt(sc, 2, false).All(s => Id(s) == SpellNames.SCORCHING_RAY), "Both Scorching Rays take the 2nd-level slots", Manifest(sc));
                Assert(r.Placed.Count == 5 && r.Refused.Count == 1 && r.Refused[0].Entry.SpellId == SpellNames.MAGIC_MISSILE,
                    "The fourth Magic Missile is the entry refused", r.Summary());
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestLowerDomainSpellInHigherDomainSlot()
        {
            Debug.Log("--- DR5: a 2nd-level domain slot takes a 1st-level domain spell ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("DomainLower", "Cleric", 3, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Healing", "Good" }),
                    entries: new List<PreparedSpellEntry>
                    {
                        new PreparedSpellEntry(SpellNames.SPIRITUAL_WEAPON),
                        new PreparedSpellEntry(SpellNames.SPIRITUAL_WEAPON),
                        new PreparedSpellEntry(SpellNames.PROTECTION_FROM_EVIL, "Cleric", 2)
                    });
                SpellSlot dom2 = SlotsAt(sc, 2, true).First();
                Assert(Id(dom2) == SpellNames.PROTECTION_FROM_EVIL, "Protection from Evil (Good 1) asked at level 2 sits in the 2nd-level domain slot", Manifest(sc));
                Assert(sc.CanPrepareInSlot(Spell(SpellNames.CURE_LIGHT_WOUNDS), dom2), "The 2nd-level domain slot takes Cure Light Wounds (Healing 1; DR5)");
                Assert(!sc.CanPrepareInSlot(Spell(SpellNames.BLESS), dom2), "It refuses Bless (no domain spell)");
                Assert(!sc.CanPrepareInSlot(Spell(SpellNames.SPIRITUAL_WEAPON), SlotsAt(sc, 1, true).First()), "A 1st-level domain slot refuses a 2nd-level spell");
                Assert(sc.CanCastSpell(Spell(SpellNames.PROTECTION_FROM_EVIL)), "The Protection from Evil in the 2nd-level domain slot is castable");
                Assert(sc.GetConvertiblePreparedSpellIds(1).All(id => id != SpellNames.PROTECTION_FROM_EVIL)
                       && sc.GetConvertiblePreparedSpellIds(2).All(id => id != SpellNames.PROTECTION_FROM_EVIL),
                    "A domain slot never converts (PHB p.32)");
            }
            finally
            {
                Destroy(sc);
            }

            Debug.Log("--- DR5: a lower domain spell is prepared, and its key score tested, at its chosen domain's level ---");
            try
            {
                // Wind Wall is Air 2 and Clr 3. In a 4th-level Air domain slot it is prepared as a 2nd-level spell (Wis 12),
                // not at its cleric-list level 3 (Wis 13); a regular 4th-level slot holds it as Clr 3.
                SpellData windWall = Spell(SpellNames.WIND_WALL);
                sc = Create(Stats("AirCleric", "Cleric", 7, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Air", "Good" }));
                SpellSlot dom2 = SlotsAt(sc, 2, true).FirstOrDefault();
                SpellSlot dom4 = SlotsAt(sc, 4, true).FirstOrDefault();
                SpellSlot reg4 = SlotsAt(sc, 4, false).FirstOrDefault();
                Assert(windWall != null && dom2 != null && dom4 != null && reg4 != null && sc.CanPrepareInSlot(windWall, dom2)
                       && SpellcastingComponent.SpellLevelForClass(windWall, "Cleric") == 3,
                    "Wind Wall is the Air domain's 2nd-level spell and a 3rd-level cleric spell; the cleric 7 has 2nd- and 4th-level domain slots", Manifest(sc));
                if (windWall != null && dom2 != null && dom4 != null && reg4 != null)
                {
                    Assert(sc.PreparedLevelFor(windWall, null, dom4) == 2 && sc.PreparedLevelFor(windWall, null, dom2) == 2,
                        "In a 4th-level domain slot Wind Wall is prepared at its Air level 2, as in the 2nd-level domain slot",
                        $"dom4 {sc.PreparedLevelFor(windWall, null, dom4)}, dom2 {sc.PreparedLevelFor(windWall, null, dom2)}");
                    Assert(sc.PreparedLevelFor(windWall, null, reg4) == 3, "In a regular 4th-level slot it is prepared at its cleric level 3",
                        $"got {sc.PreparedLevelFor(windWall, null, reg4)}");
                    sc.Stats.ApplyAbilityDamage(AbilityType.WIS, 4);
                    Assert(sc.Stats.EffectiveWISScore == 12, "Wis falls to 12", $"got {sc.Stats.EffectiveWISScore}");
                    Assert(sc.CanPrepareInSlot(windWall, dom4), "With Wis 12 the 4th-level domain slot still takes Wind Wall (tested at level 2)");
                    Assert(!sc.CanPrepareInSlot(windWall, reg4), "With Wis 12 a regular 4th-level slot refuses it (tested at its cleric level 3)");
                }
            }
            finally
            {
                Destroy(sc);
            }
        }

        // ── The alignment ban (R6; PHB p.32, p.35; CHR-078) ─────────────────────────

        private static void TestAlignmentBan()
        {
            Debug.Log("--- A cleric cannot prepare a spell opposed to his or his deity's alignment (PHB p.32) ---");
            SpellData pfe = Spell(SpellNames.PROTECTION_FROM_EVIL);
            SpellData pfg = Spell(SpellNames.PROTECTION_FROM_GOOD);
            SpellData circleGood = Spell(SpellNames.MAGIC_CIRCLE_AGAINST_GOOD);
            Assert(pfe != null && pfe.HasDescriptor(SpellDescriptor.Good) && pfg != null && pfg.HasDescriptor(SpellDescriptor.Evil)
                   && circleGood != null && circleGood.HasDescriptor(SpellDescriptor.Evil),
                "Protection from Evil is [Good], Protection from Good and Magic Circle against Good [Evil] (PHB p.266, p.249)");
            const SpellDescriptor alignmentDescriptors = SpellDescriptor.Good | SpellDescriptor.Evil | SpellDescriptor.Lawful | SpellDescriptor.Chaotic;
            foreach (string id in new[] { SpellNames.BLESS, SpellNames.AID, SpellNames.FLAME_STRIKE })
            {
                SpellData s = Spell(id);
                Assert(s != null && (s.Descriptors & alignmentDescriptors) == 0
                       && (id == SpellNames.FLAME_STRIKE ? s.HasDescriptor(SpellDescriptor.Fire) : s.HasDescriptor(SpellDescriptor.MindAffecting)),
                    id + " has no alignment descriptor and its PHB one ([Mind-Affecting] for Bless and Aid, [Fire] for Flame Strike; PHB p.205, p.196, p.231)",
                    s != null ? s.Descriptors.ToString() : "missing");
            }
            if (pfe == null || pfg == null || circleGood == null)
                return;

            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("GoodCleric", "Cleric", 5, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Healing", "Good" }),
                    entries: Entries(SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.PROTECTION_FROM_GOOD, SpellNames.PROTECTION_FROM_EVIL));
                PreparationReport r = sc.LastPreparationReport;
                Assert(r.Refused.Count == 2 && r.Refused.All(x => x.Reason.Contains("opposes")),
                    "A neutral good cleric is refused Magic Circle against Good and Protection from Good, each for its alignment", r.Summary());
                Assert(r.Placed.Count == 1 && r.Placed[0].Spell.SpellId == SpellNames.PROTECTION_FROM_EVIL, "Protection from Evil is placed", r.Summary());
                Assert(!sc.CanPrepareInSlot(circleGood, SlotsAt(sc, 3, false).First()), "The preparation screen's rule refuses Magic Circle against Good");
                Assert(!sc.PrepareSpellInSlot(sc.SpellSlots.IndexOf(SlotsAt(sc, 1, false).Last()), pfg), "PrepareSpellInSlot refuses Protection from Good");
                SpellData deathwatch = Spell(SpellNames.DEATHWATCH);
                Assert(deathwatch != null && deathwatch.HasDescriptor(SpellDescriptor.Evil) && !sc.CanPrepareInSlot(deathwatch, SlotsAt(sc, 1, false).First()),
                    "Deathwatch is [Evil] (PHB p.217) and refused to the neutral good cleric");
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                sc = Create(Stats("EvilCleric", "Cleric", 5, wis: 16, alignment: Alignment.ChaoticEvil, domains: new[] { "Evil", "Destruction" }));
                Assert(!sc.SpellSlots.Any(s => s != null && s.PreparedSpell != null && s.PreparedSpell.HasDescriptor(SpellDescriptor.Good)),
                    "A chaotic evil cleric's preparation by preference holds no [Good] spell", Manifest(sc));
                Assert(!sc.SpellSlots.Any(s => s != null && s.PreparedSpell != null && s.PreparedSpell.HasDescriptor(SpellDescriptor.Lawful)),
                    "Nor a [Lawful] one", Manifest(sc));
                Assert(sc.SpellSlots.All(s => s == null || s.Level == 0 || s.HasSpell), "Every slot from 1st level is still filled", Manifest(sc));
                Assert(!sc.CanPrepareInSlot(pfe, SlotsAt(sc, 1, false).First()) && sc.CanPrepareInSlot(pfg, SlotsAt(sc, 1, false).First()),
                    "It may prepare Protection from Good, not Protection from Evil");
                SpellData bless = Spell(SpellNames.BLESS);
                SpellData aid = Spell(SpellNames.AID);
                Assert(bless != null && aid != null && sc.CanPrepareInSlot(bless, SlotsAt(sc, 1, false).First())
                       && sc.CanPrepareInSlot(aid, SlotsAt(sc, 2, false).First()),
                    "It may prepare Bless and Aid, which carry no alignment descriptor (PHB p.205, p.196; SPL-191, SPL-228)");
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                sc = Create(Stats("GoodFill", "Cleric", 5, wis: 16, alignment: Alignment.LawfulGood, domains: new[] { "Healing", "Good" }));
                Assert(!sc.SpellSlots.Any(s => s != null && s.PreparedSpell != null
                        && (s.PreparedSpell.HasDescriptor(SpellDescriptor.Evil) || s.PreparedSpell.HasDescriptor(SpellDescriptor.Chaotic))),
                    "A lawful good cleric's preparation by preference holds no [Evil] or [Chaotic] spell", Manifest(sc));
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                sc = Create(Stats("NeutralCleric", "Cleric", 3, wis: 16, alignment: Alignment.TrueNeutral, domains: new[] { "Healing", "Protection" }));
                SpellSlot first = SlotsAt(sc, 1, false).First();
                Assert(sc.CanPrepareInSlot(pfe, first) && sc.CanPrepareInSlot(pfg, first),
                    "A true neutral cleric of no deity may prepare Protection from Evil and Protection from Good");
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                sc = Create(Stats("PelorNeutral", "Cleric", 3, wis: 16, alignment: Alignment.TrueNeutral, deityId: "pelor", domains: new[] { "Healing", "Protection" }));
                SpellSlot first = SlotsAt(sc, 1, false).First();
                string why = SpellAlignmentRules.Refusal(pfg, sc.Stats, "Cleric");
                Assert(sc.CanPrepareInSlot(pfe, first) && !sc.CanPrepareInSlot(pfg, first) && why != null && why.Contains("deity"),
                    "A neutral cleric of Pelor (NG) is refused Protection from Good for his deity's alignment (PHB p.32's example)", why);
            }
            finally
            {
                Destroy(sc);
            }

            CharacterStats druid = Stats("GoodDruid", "Druid", 3, wis: 16, alignment: Alignment.NeutralGood);
            Assert(SpellAlignmentRules.Refusal(pfg, druid, "Druid") != null, "The druid has the same ban (PHB p.35)");
            CharacterStats wizard = Stats("GoodWizard", "Wizard", 3, intelligence: 16, alignment: Alignment.NeutralGood);
            Assert(SpellAlignmentRules.Refusal(pfg, wizard, "Wizard") == null, "A wizard has no such ban");
        }

        // ── Fill rules ───────────────────────────────────────────────────────────────

        private static void TestLeaveOpenAgainstFillByPreference()
        {
            Debug.Log("--- LeaveOpen (PC creation) against FillByPreference (NPCs, Auto-prepare) ---");
            var book = new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.SHIELD, SpellNames.SCORCHING_RAY };
            SpellcastingComponent open = null, fill = null, none = null;
            try
            {
                open = Create(Stats("OpenWizard", "Wizard", 3, intelligence: 16), new List<string>(book), entries: Entries(SpellNames.MAGIC_MISSILE), rule: FillRule.LeaveOpen);
                fill = Create(Stats("FillWizard", "Wizard", 3, intelligence: 16), new List<string>(book), entries: Entries(SpellNames.MAGIC_MISSILE), rule: FillRule.FillByPreference);
                none = Create(Stats("NoListWizard", "Wizard", 3, intelligence: 16), new List<string>(book));

                Assert(open.SpellSlots.Count(s => s.HasSpell) == 1, "LeaveOpen: only the one entry is prepared", Manifest(open));
                Assert(open.LastPreparationReport.Filled.Count == 0, "LeaveOpen fills nothing");
                bool filledAbove0 = fill.SpellSlots.Where(s => s.Level >= 1).All(s => s.HasSpell);
                Assert(filledAbove0 && fill.LastPreparationReport.Filled.Count == fill.SpellSlots.Count(s => s.Level >= 1) - 1,
                    "FillByPreference: every 1st- and 2nd-level slot holds a spell, the entry plus the filled ones", Manifest(fill));
                Assert(SlotsAt(fill, 1, false).Any(s => Id(s) == SpellNames.MAGIC_MISSILE), "The entry is among them", Manifest(fill));
                Assert(SlotsAt(fill, 2, false).All(s => Id(s) == SpellNames.SCORCHING_RAY), "The 2nd-level slots take the book's 2nd-level spell", Manifest(fill));
                Assert(none.SpellSlots.Where(s => s.Level >= 1).All(s => s.HasSpell), "No list at all: every slot is filled by preference", Manifest(none));

                // The Auto-prepare button runs the same fill.
                open.AutoPrepareWizardSlots("Wizard");
                Assert(Manifest(open) == Manifest(none), "Auto-prepare gives the caster with a list the same slots as the no-list preparation",
                    Manifest(open) + " vs " + Manifest(none));
            }
            finally
            {
                Destroy(open);
                Destroy(fill);
                Destroy(none);
            }
        }

        // ── Metamagic entries (PHB p.88) ─────────────────────────────────────────────

        private static void TestMetamagicEntry()
        {
            Debug.Log("--- A metamagic entry takes a slot of its adjusted level (PHB p.88) ---");
            var empower = new MetamagicData();
            empower.Toggle(MetamagicFeatId.EmpowerSpell);
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("MetaWizard", "Wizard", 5, intelligence: 16), new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.FIREBALL },
                    entries: new List<PreparedSpellEntry>
                    {
                        new PreparedSpellEntry(SpellNames.MAGIC_MISSILE, "Wizard", -1, empower),
                        new PreparedSpellEntry(SpellNames.MAGIC_MISSILE, "Wizard", 2, empower)
                    });
                PreparationReport r = sc.LastPreparationReport;
                PreparationPlacement placed = r.Placed.FirstOrDefault();
                Assert(r.Placed.Count == 1 && placed.Slot.Level == 3 && placed.Slot.HasMetamagic && placed.Slot.BaseSpellLevel == 1,
                    "Empowered Magic Missile (1 + 2) goes in a 3rd-level slot with its metamagic and base level 1", r.Summary());
                Assert(r.Refused.Count == 1 && r.Refused[0].Reason.Contains("does not fit"), "Asked at level 2, it is refused: it does not fit", r.Summary());
                Assert(sc.CanCastWithMetamagic(Spell(SpellNames.MAGIC_MISSILE), empower), "The empowered Magic Missile is castable with that metamagic");
            }
            finally
            {
                Destroy(sc);
            }

            try
            {
                sc = Create(Stats("MetaCleric", "Cleric", 5, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Healing", "Good" }));
                string why = sc.PreparationRefusal(Spell(SpellNames.CURE_LIGHT_WOUNDS), empower, SlotsAt(sc, 3, true).First());
                Assert(why != null && why.Contains("domain"), "A metamagic spell goes in no domain slot (the existing metamagic-slot rule)", why);
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestUnknownAndForeignEntries()
        {
            Debug.Log("--- Unknown ids and entries for a class the caster lacks are refused with a reason ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Refusals", "Cleric", 3, wis: 16, alignment: Alignment.NeutralGood, domains: new[] { "Healing", "Good" }),
                    entries: new List<PreparedSpellEntry> { new PreparedSpellEntry("no_such_spell"), new PreparedSpellEntry(SpellNames.MAGIC_MISSILE, "Wizard"),
                        new PreparedSpellEntry(SpellNames.MAGIC_MISSILE), new PreparedSpellEntry(SpellNames.FLAME_STRIKE) });
                PreparationReport r = sc.LastPreparationReport;
                Assert(r.Refused.Count == 4, "All four are refused", r.Summary());
                Assert(r.Refused.Any(x => x.Entry.SpellId == "no_such_spell" && x.Reason == "unknown spell id"), "An unknown id: 'unknown spell id'", r.Summary());
                Assert(r.Refused.Any(x => x.Entry.ClassName == "Wizard" && x.Reason.Contains("no prepared Wizard")), "A Wizard entry on a cleric: no such class", r.Summary());
                Assert(r.Refused.Any(x => x.Entry.SpellId == SpellNames.MAGIC_MISSILE && x.Entry.ClassName == null && x.Reason.Contains("not available")),
                    "Magic Missile with no class: not on the cleric list", r.Summary());
                Assert(r.Refused.Any(x => x.Entry.SpellId == SpellNames.FLAME_STRIKE && x.Reason.Contains("level")),
                    "Flame Strike (Clr 5) on a cleric 3: no slot of its level", r.Summary());
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestKeyScoreAtPreparation()
        {
            Debug.Log("--- R2 at preparation: after Int falls to 11, a 2nd-level slot takes only lower spells (PHB p.178) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("LowIntWizard", "Wizard", 3, intelligence: 16), new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.SCORCHING_RAY });
                sc.Stats.ApplyAbilityDamage(AbilityType.INT, 5);
                Assert(sc.Stats.EffectiveINTScore == 11, "Int falls to 11", $"got {sc.Stats.EffectiveINTScore}");
                SpellSlot second = SlotsAt(sc, 2, false).First();
                Assert(!sc.CanPrepareInSlot(Spell(SpellNames.SCORCHING_RAY), second), "Scorching Ray (needs Int 12) is refused by the 2nd-level slot (CHR-116)");
                Assert(sc.CanPrepareInSlot(Spell(SpellNames.MAGIC_MISSILE), second), "Magic Missile (needs Int 11) may fill it (PHB p.178)");
                PreparationReport r = sc.AutoPrepareClass("Wizard");
                Assert(SlotsAt(sc, 2, false).All(s => !s.HasSpell), "Auto-prepare leaves the 2nd-level slots open (no 2nd-level spell it may prepare)", Manifest(sc));
                Assert(r != null && SlotsAt(sc, 1, false).All(s => Id(s) == SpellNames.MAGIC_MISSILE), "The 1st-level slots take Magic Missile", Manifest(sc));
            }
            finally
            {
                Destroy(sc);
            }
        }

        // ── NPC definitions (CRE-023) ────────────────────────────────────────────────

        private static void TestNpcDefinitionClonesEntries()
        {
            Debug.Log("--- NPCDefinition.Clone copies PreparedSpellEntries entry by entry (CRE-023) ---");
            NPCDefinition template = NPCDatabase.Get("human_cleric");
            Assert(template != null, "human_cleric is registered");
            if (template == null)
                return;
            NPCDefinition a = template.Clone();
            var mm = new MetamagicData();
            mm.Toggle(MetamagicFeatId.ExtendSpell);
            a.PreparedSpellEntries.Add(new PreparedSpellEntry(SpellNames.BLESS, "Cleric", 2, mm));
            NPCDefinition b = a.Clone();
            Assert(b.PreparedSpellEntries.Count == 1 && b.PreparedSpellEntries[0] != a.PreparedSpellEntries[0]
                   && b.PreparedSpellEntries[0].SpellId == SpellNames.BLESS && b.PreparedSpellEntries[0].SlotLevel == 2
                   && b.PreparedSpellEntries[0].Metamagic != a.PreparedSpellEntries[0].Metamagic && b.PreparedSpellEntries[0].HasMetamagic,
                "The clone has its own copy of each entry and its metamagic");
            b.PreparedSpellEntries[0].SpellId = SpellNames.BANE;
            Assert(a.PreparedSpellEntries[0].SpellId == SpellNames.BLESS, "Changing the clone's entry leaves the source's alone");
            Assert(template.PreparedSpellEntries == null || template.PreparedSpellEntries.Count == 0, "The database template is untouched");

            NPCDefinition entriesOnly = template.Clone();
            entriesOnly.KnownSpellIds = null;
            entriesOnly.PreparedSpellSlotIds = null;
            entriesOnly.PreparedSpellEntries = new List<PreparedSpellEntry> { new PreparedSpellEntry(SpellNames.BLESS) };
            CharacterStats clericStats = Stats("EntriesOnly", "Cleric", 1, wis: 14);
            Assert(GameManager.DefinitionGivesSpellList(entriesOnly, clericStats),
                "A definition that lists only PreparedSpellEntries gives its cleric spellcasting at spawn");
            entriesOnly.PreparedSpellEntries.Clear();
            Assert(!GameManager.DefinitionGivesSpellList(entriesOnly, clericStats), "With no list at all it does not");
        }

        // ── Quick Start manifest ─────────────────────────────────────────────────────

        private static void TestQuickStartClericManifest()
        {
            Debug.Log("--- Quick Start cleric: every listed spell placed, Shield of Faith and Aid included (SPL-015) ---");
            CharacterCreationData data = ClericClass.GetQuickStartCharacter();
            SpellcastingComponent sc = null;
            try
            {
                CharacterStats stats = Stats("Theron", "Cleric", 3, wis: data.WIS, alignment: data.ChosenAlignment, deityId: data.ChosenDeityId,
                    domains: data.ChosenDomains.ToArray());
                sc = Create(stats, new List<string>(data.SelectedSpellIds), new List<string>(data.PreparedSpellSlotIds));
                // Before step 6 (by index) the 1st-level domain slot got Shield of Faith, refused there, so that slot stayed
                // empty and Shield of Faith was never prepared: L1[CLW,CLW,Bless|D:-].
                // The list's "detect_magic_clr" and "light_clr" are aliases of the database ids (SpellDatabase.GetSpell resolves them).
                string expected = "L0[" + SpellNames.CURE_MINOR_WOUNDS + "," + Spell("detect_magic_clr").SpellId + "," + SpellNames.GUIDANCE + "," + Spell("light_clr").SpellId + "]"
                    + " L1[" + SpellNames.CURE_LIGHT_WOUNDS + "," + SpellNames.BLESS + "," + SpellNames.SHIELD_OF_FAITH + "|D:" + SpellNames.CURE_LIGHT_WOUNDS + "]"
                    + " L2[" + SpellNames.CURE_MODERATE_WOUNDS + "," + SpellNames.SPIRITUAL_WEAPON + "|D:" + SpellNames.AID + "]";
                Assert(Manifest(sc) == expected, "The Quick Start cleric's slots (after step 6)", "got " + Manifest(sc) + " expected " + expected);
                Assert(sc.LastPreparationReport.Placed.Count == data.PreparedSpellSlotIds.Count(id => !string.IsNullOrEmpty(id))
                       && sc.LastPreparationReport.Refused.Count == 0 && sc.LastPreparationReport.OpenSlots == 0,
                    "All 11 listed spells are placed, none refused, no slot open", sc.LastPreparationReport.Summary());
                Assert(sc.CanCastSpell(Spell(SpellNames.SHIELD_OF_FAITH)) && sc.CanCastSpell(Spell(SpellNames.AID)), "Shield of Faith and Aid are castable");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestQuickStartWizardManifest()
        {
            Debug.Log("--- Quick Start wizard: the list fills its 4/3/2 slots in order ---");
            CharacterCreationData data = WizardClass.GetQuickStartCharacter();
            SpellcastingComponent sc = null;
            try
            {
                CharacterStats stats = Stats("Elara", "Wizard", 3, intelligence: data.INT, alignment: data.ChosenAlignment);
                sc = Create(stats, new List<string>(data.SelectedSpellIds), new List<string>(data.PreparedSpellSlotIds));
                List<string> got = sc.SpellSlots.Where(s => s != null).OrderBy(s => s.Level).Select(Id).ToList();
                Assert(got.SequenceEqual(data.PreparedSpellSlotIds), "Every slot holds the listed spell in order (unchanged by step 6)",
                    "got " + string.Join(",", got));
                Assert(sc.LastPreparationReport.Refused.Count == 0 && sc.LastPreparationReport.OpenSlots == 0, "Nothing refused, nothing open",
                    sc.LastPreparationReport.Summary());
            }
            finally
            {
                Destroy(sc);
            }
        }
    }
}
