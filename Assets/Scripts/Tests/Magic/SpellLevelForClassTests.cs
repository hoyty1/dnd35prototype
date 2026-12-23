using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Magic
{
    /// <summary>
    /// Batch 15 step 4 (SPL-008, SPL-099, SPL-100, SPL-105): a spell's level is its level on the casting class's list
    /// (R5, PHB p.177: a bard's See Invisibility is 3rd level, a sorcerer's Bestow Curse 4th), for slots, preparation,
    /// permission to cast and the spend, and a caster may always fill a higher-level slot with a lower-level spell (R4,
    /// PHB p.178). The class levels of the spells SPL-099 and SPL-100 had wrong, the domain-only spells back on their
    /// domain lists with their druid and arcane entries (SPL-105), and the Quick Start cleric and wizard without the
    /// misplaced Flame Strike and Acid Fog (DC9). The tests need no scene: components on throwaway GameObjects,
    /// destroyed afterwards.
    /// </summary>
    public static class SpellLevelForClassTests
    {
        private static int _passed;
        private static int _failed;

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;

            Debug.Log("====== SPELL LEVEL FOR CLASS TESTS (batch 15 step 4, SPL-008) ======");

            RaceDatabase.Init();
            ClassRegistry.Init();
            SpellDatabase.Init();
            DomainDatabase.Init();
            ItemDatabase.Init();
            FeatDefinitions.Init();

            TestClassLevelsOfFixedSpells();
            TestBardSeeInvisibilityAtThird();
            TestSorcererBestowCurseAtFourth();
            TestWizardSpellbookKeepsHigherArcaneLevels();
            TestClericListWithoutDomainOnlySpells();
            TestDruidListLevels();
            TestLowerSpellInHigherSlot();
            TestExtendedSpellInHigherSlot();
            TestLowerSpellCastsAfterScoreDrops();
            TestConversionOfLowerSpellInHigherSlot();
            TestQuickStartCleric();
            TestQuickStartWizard();

            Debug.Log($"====== Spell Level For Class Results: {_passed} passed, {_failed} failed ======");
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

        private static CharacterStats Stats(string name, string cls, int level, int intelligence = 10, int wis = 10, int cha = 10,
            params string[] domains)
        {
            var stats = new CharacterStats(
                name: name, level: level, characterClass: cls,
                str: 10, dex: 12, con: 12, wis: wis, intelligence: intelligence, cha: cha,
                bab: level / 2, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            if (domains != null && domains.Length > 0)
                stats.ChosenDomains = new List<string>(domains);
            return stats;
        }

        private static SpellcastingComponent Create(CharacterStats stats, List<string> selected = null, List<string> prepared = null)
        {
            var go = new GameObject("SpellLevelForClassTest_" + stats.CharacterName);
            SpellcastingComponent sc = go.AddComponent<SpellcastingComponent>();
            sc.SelectedSpellIds = selected;
            sc.PreparedSpellSlotIds = prepared;
            sc.Init(stats);
            return sc;
        }

        private static void Destroy(SpellcastingComponent sc)
        {
            if (sc != null)
                Object.DestroyImmediate(sc.gameObject);
        }

        private static string Levels(SpellData spell, params string[] classes)
            => spell == null ? "missing" : string.Join(" ", classes.Select(c => c + ":" + spell.GetSpellLevelFor(c)));

        // ── Data: the class levels SPL-099, SPL-100 and SPL-105 fixed ─────────────────

        private static void TestClassLevelsOfFixedSpells()
        {
            Debug.Log("--- The class levels of the SPL-099, SPL-100 and SPL-105 spells (PHB chapter 11) ---");
            var rows = new (string id, string cls, int level, string cite)[]
            {
                (SpellNames.FLAME_STRIKE, "Cleric", 5, "PHB p.231"), (SpellNames.FLAME_STRIKE, "Druid", 4, "PHB p.231"),
                (SpellNames.ACID_FOG, "Wizard", 6, "PHB p.196"), (SpellNames.ACID_FOG, "Sorcerer", 6, "PHB p.196"),
                (SpellNames.PLANE_SHIFT, "Cleric", 5, "PHB p.262"), (SpellNames.PLANE_SHIFT, "Wizard", 7, "PHB p.262"),
                (SpellNames.HEAL, "Cleric", 6, "PHB p.239"), (SpellNames.HEAL, "Druid", 7, "PHB p.239"),
                (SpellNames.TRUE_SEEING, "Cleric", 5, "PHB p.296"), (SpellNames.TRUE_SEEING, "Druid", 7, "PHB p.296"),
                (SpellNames.TRUE_SEEING, "Wizard", 6, "PHB p.296"),
                (SpellNames.MISLEAD, "Bard", 5, "PHB p.255"), (SpellNames.MISLEAD, "Wizard", 6, "PHB p.255"),
                (SpellNames.PRODUCE_FLAME, "Druid", 1, "PHB p.265"), (SpellNames.HEAT_METAL, "Druid", 2, "PHB p.239"),
                (SpellNames.HOLD_ANIMAL, "Druid", 2, "PHB p.241"), (SpellNames.HOLD_ANIMAL, "Ranger", 2, "PHB p.241"),
                (SpellNames.MAGIC_STONE, "Cleric", 1, "PHB p.251"), (SpellNames.MAGIC_STONE, "Druid", 1, "PHB p.251"),
                (SpellNames.CALM_ANIMALS, "Druid", 1, "PHB p.207"), (SpellNames.CALM_ANIMALS, "Ranger", 1, "PHB p.207"),
                (SpellNames.DETECT_SECRET_DOORS, "Bard", 1, "PHB p.220"), (SpellNames.DETECT_SECRET_DOORS, "Wizard", 1, "PHB p.220"),
                (SpellNames.DETECT_SECRET_DOORS, "Sorcerer", 1, "PHB p.220"),
                (SpellNames.LONGSTRIDER, "Druid", 1, "PHB p.249"), (SpellNames.LONGSTRIDER, "Ranger", 1, "PHB p.249"),
                (SpellNames.ENTANGLE, "Druid", 1, "PHB p.227"), (SpellNames.ENTANGLE, "Ranger", 1, "PHB p.227"),
                (SpellNames.SOFTEN_EARTH, "Druid", 2, "PHB p.280"),
                (SpellNames.FAERIE_FIRE, "Druid", 1, "PHB p.229"), (SpellNames.DEEPER_DARKNESS, "Cleric", 3, "PHB p.217"),
                (SpellNames.DEEPER_DARKNESS, "Adept", 3, "DMG p.108"),
                (SpellNames.SUGGESTION, "Bard", 2, "PHB p.285"), (SpellNames.SUGGESTION, "Sorcerer", 3, "PHB p.285"),
                (SpellNames.SUGGESTION, "Wizard", 3, "PHB p.285"),
            };
            foreach (var row in rows)
            {
                SpellData spell = Spell(row.id);
                Assert(spell != null && spell.GetSpellLevelFor(row.cls) == row.level,
                    $"{row.id} is {row.cls} {row.level} ({row.cite})", Levels(spell, row.cls));
            }

            // Not on the cleric list (a domain may still grant them, SPL-105): the class list entry -1.
            foreach (string id in new[] { SpellNames.ACID_FOG, SpellNames.PRODUCE_FLAME, SpellNames.HEAT_METAL, SpellNames.HOLD_ANIMAL,
                         SpellNames.CALM_ANIMALS, SpellNames.DETECT_SECRET_DOORS, SpellNames.LONGSTRIDER, SpellNames.ENTANGLE, SpellNames.SOFTEN_EARTH })
            {
                SpellData spell = Spell(id);
                Assert(spell != null && spell.GetSpellLevelFor("Cleric") < 0, $"{id} is not on the cleric list (SPL-105)", Levels(spell, "Cleric"));
            }

            // Domain levels come from DomainDatabase (PHB p.185-189).
            Assert(SpellDatabase.GetDomainSpells("Fire", 2).Any(s => s.SpellId == SpellNames.PRODUCE_FLAME), "Produce Flame is Fire 2 (PHB p.185-189)");
            Assert(SpellDatabase.GetDomainSpells("Earth", 1).Any(s => s.SpellId == SpellNames.MAGIC_STONE), "Magic Stone is Earth 1 (PHB p.185-189)");
            Assert(SpellDatabase.GetDomainSpells("Plant", 1).Any(s => s.SpellId == SpellNames.ENTANGLE), "Entangle is Plant 1 (PHB p.185-189)");
            Assert(SpellcastingComponent.SpellLevelForClass(Spell(SpellNames.PRODUCE_FLAME), "Cleric") == 2,
                "SpellLevelForClass gives a Fire cleric's Produce Flame its domain level, 2nd",
                $"got {SpellcastingComponent.SpellLevelForClass(Spell(SpellNames.PRODUCE_FLAME), "Cleric")}");
            Assert(SpellcastingComponent.SpellLevelForClass(Spell(SpellNames.BESTOW_CURSE), "Sorcerer") == 4
                   && SpellcastingComponent.SpellLevelForClass(Spell(SpellNames.BESTOW_CURSE), "Cleric") == 3,
                "SpellLevelForClass: Bestow Curse is Sor/Wiz 4, Clr 3 (PHB p.203)");
        }

        // ── Spontaneous casters: known and spent at the class level ────────────────────

        private static void TestBardSeeInvisibilityAtThird()
        {
            Debug.Log("--- Bard 7: See Invisibility (Brd 3, Sor/Wiz 2) is known and cast as a 3rd-level spell (PHB p.275) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Bard7", "Bard", 7, cha: 16),
                    new List<string> { SpellNames.SEE_INVISIBLE, SpellNames.CURE_LIGHT_WOUNDS });
                SpellData see = Spell(SpellNames.SEE_INVISIBLE);
                Assert(sc.IsSpontaneousCaster && sc.SpontaneousData != null, "Bard 7 is a spontaneous caster");
                if (sc.SpontaneousData == null)
                    return;
                Assert(sc.SpontaneousData.IsSpellKnown(see.SpellId, 3) && !sc.SpontaneousData.IsSpellKnown(see.SpellId, 2),
                    "The bard knows See Invisibility as a 3rd-level spell, not 2nd");
                Assert(sc.GetCastingSpellLevel(see) == 3, "The bard's casting level of See Invisibility is 3", $"got {sc.GetCastingSpellLevel(see)}");
                int third = sc.SpontaneousData.GetSlotsRemaining(3);
                int second = sc.SpontaneousData.GetSlotsRemaining(2);
                bool cast = sc.CastSpellFromSlot(see);
                Assert(cast && sc.SpontaneousData.GetSlotsRemaining(3) == third - 1 && sc.SpontaneousData.GetSlotsRemaining(2) == second,
                    "Casting it spends a 3rd-level spell per day, no 2nd-level one",
                    $"cast {cast}, 3rd {third}->{sc.SpontaneousData.GetSlotsRemaining(3)}, 2nd {second}->{sc.SpontaneousData.GetSlotsRemaining(2)}");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestSorcererBestowCurseAtFourth()
        {
            Debug.Log("--- Sorcerer 8: Bestow Curse (Sor/Wiz 4, Clr 3) is known and cast as a 4th-level spell (PHB p.203) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Sorcerer8", "Sorcerer", 8, cha: 16),
                    new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.BESTOW_CURSE });
                SpellData curse = Spell(SpellNames.BESTOW_CURSE);
                if (sc.SpontaneousData == null)
                {
                    Assert(false, "Sorcerer 8 is a spontaneous caster");
                    return;
                }
                Assert(sc.SpontaneousData.IsSpellKnown(curse.SpellId, 4) && !sc.SpontaneousData.IsSpellKnown(curse.SpellId, 3),
                    "The sorcerer knows Bestow Curse as a 4th-level spell, not 3rd");
                Assert(sc.GetCastingSpellLevel(curse) == 4, "The sorcerer's casting level of Bestow Curse is 4", $"got {sc.GetCastingSpellLevel(curse)}");
                int fourth = sc.SpontaneousData.GetSlotsRemaining(4);
                int third = sc.SpontaneousData.GetSlotsRemaining(3);
                bool cast = sc.CastSpellFromSlot(curse);
                Assert(cast && sc.SpontaneousData.GetSlotsRemaining(4) == fourth - 1 && sc.SpontaneousData.GetSlotsRemaining(3) == third,
                    "Casting it spends a 4th-level spell per day, no 3rd-level one",
                    $"cast {cast}, 4th {fourth}->{sc.SpontaneousData.GetSlotsRemaining(4)}, 3rd {third}->{sc.SpontaneousData.GetSlotsRemaining(3)}");
            }
            finally
            {
                Destroy(sc);
            }
        }

        // ── Prepared casters: the lists by class level ─────────────────────────────────

        private static void TestWizardSpellbookKeepsHigherArcaneLevels()
        {
            Debug.Log("--- Wizard 7: Bestow Curse and Contagion (Sor/Wiz 4, Clr 3) stay in the spellbook at 4th ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Wizard7", "Wizard", 7, intelligence: 16),
                    new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.BESTOW_CURSE, SpellNames.CONTAGION });
                List<SpellData> book = sc.GetKnownSpellsForClass("Wizard");
                Assert(book.Any(s => s.SpellId == SpellNames.BESTOW_CURSE) && book.Any(s => s.SpellId == SpellNames.CONTAGION),
                    "The spellbook holds Bestow Curse and Contagion", string.Join(", ", book.Select(s => s.SpellId)));
                Assert(sc.GetCastingSpellLevel(Spell(SpellNames.CONTAGION)) == 4, "The wizard's level of Contagion is 4",
                    $"got {sc.GetCastingSpellLevel(Spell(SpellNames.CONTAGION))}");
                int third = sc.SpellSlots.FindIndex(s => s != null && s.Level == 3 && !s.IsSpecialistSlot);
                int fourth = sc.SpellSlots.FindIndex(s => s != null && s.Level == 4 && !s.IsSpecialistSlot);
                Assert(third >= 0 && !sc.PrepareSpellInSlot(third, Spell(SpellNames.BESTOW_CURSE)),
                    "Bestow Curse (Sor/Wiz 4) does not fit a 3rd-level wizard slot");
                Assert(fourth >= 0 && sc.PrepareSpellInSlot(fourth, Spell(SpellNames.BESTOW_CURSE)),
                    "Bestow Curse fits a 4th-level wizard slot");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestClericListWithoutDomainOnlySpells()
        {
            Debug.Log("--- Cleric 5 (Healing, Protection): the cleric list holds no druid or arcane spell (SPL-105) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Cleric5", "Cleric", 5, wis: 16, domains: new[] { "Healing", "Protection" }));
                List<SpellData> known = sc.GetKnownSpellsForClass("Cleric");
                foreach (string id in new[] { SpellNames.CALM_ANIMALS, SpellNames.DETECT_SECRET_DOORS, SpellNames.LONGSTRIDER, SpellNames.ENTANGLE,
                             SpellNames.PRODUCE_FLAME, SpellNames.HEAT_METAL, SpellNames.HOLD_ANIMAL, SpellNames.SOFTEN_EARTH, SpellNames.ACID_FOG })
                    Assert(!known.Any(s => s.SpellId == id), $"The cleric 5 list has no {id} (SPL-105, SPL-099)");
                Assert(known.Any(s => s.SpellId == SpellNames.MAGIC_STONE), "The cleric 5 list keeps Magic Stone (Clr 1, PHB p.251)");
                Assert(known.Any(s => s.SpellId == SpellNames.BLINDNESS_DEAFNESS && sc.GetCastingSpellLevel(s) == 3),
                    "The cleric 5 list has Blindness/Deafness at 3rd (Clr 3, Sor/Wiz 2; PHB p.206)");
                Assert(!known.Any(s => s.SpellId == SpellNames.FLAME_STRIKE), "The cleric 5 list has no Flame Strike (Clr 5; no 5th-level slot)");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestDruidListLevels()
        {
            Debug.Log("--- Druid 7: Produce Flame at 1st, Heat Metal at 2nd, Flame Strike at 4th (PHB p.265, p.239, p.231) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Druid7", "Druid", 7, wis: 16));
                List<SpellData> known = sc.GetKnownSpellsForClass("Druid");
                var want = new (string id, int level)[]
                {
                    (SpellNames.PRODUCE_FLAME, 1), (SpellNames.HEAT_METAL, 2), (SpellNames.FLAME_STRIKE, 4),
                    (SpellNames.ENTANGLE, 1), (SpellNames.SOFTEN_EARTH, 2), (SpellNames.CALM_ANIMALS, 1),
                };
                foreach (var row in want)
                {
                    SpellData spell = known.FirstOrDefault(s => s.SpellId == row.id);
                    Assert(spell != null && sc.GetCastingSpellLevel(spell) == row.level, $"The druid 7 knows {row.id} at {row.level}",
                        spell == null ? "not known" : $"level {sc.GetCastingSpellLevel(spell)}");
                }
                int fourth = sc.SpellSlots.FindIndex(s => s != null && s.Level == 4);
                Assert(fourth >= 0 && sc.PrepareSpellInSlot(fourth, Spell(SpellNames.FLAME_STRIKE)),
                    "The druid 7 prepares Flame Strike in a 4th-level slot");
            }
            finally
            {
                Destroy(sc);
            }
        }

        // ── R4: a lower spell in a higher slot (PHB p.178) ──────────────────────────────

        private static void TestLowerSpellInHigherSlot()
        {
            Debug.Log("--- Wizard 3: Magic Missile in a 2nd-level slot is accepted and cast from it; Scorching Ray in a 1st-level slot is refused ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Wizard3", "Wizard", 3, intelligence: 16),
                    new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.SCORCHING_RAY });
                SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
                SpellData ray = Spell(SpellNames.SCORCHING_RAY);
                int first = sc.SpellSlots.FindIndex(s => s != null && s.Level == 1 && !s.IsSpecialistSlot);
                int second = sc.SpellSlots.FindIndex(s => s != null && s.Level == 2 && !s.IsSpecialistSlot);
                Assert(first >= 0 && second >= 0, "The wizard 3 has 1st- and 2nd-level slots");
                if (first < 0 || second < 0)
                    return;
                Assert(sc.CanPrepareInSlot(missile, sc.SpellSlots[second]) && !sc.CanPrepareInSlot(ray, sc.SpellSlots[first]),
                    "CanPrepareInSlot: a 1st-level spell fits a 2nd-level slot, a 2nd-level spell no 1st-level slot");
                Assert(!sc.PrepareSpellInSlot(first, ray), "PrepareSpellInSlot refuses Scorching Ray in a 1st-level slot");
                Assert(sc.PrepareSpellInSlot(second, missile), "PrepareSpellInSlot accepts Magic Missile in a 2nd-level slot (PHB p.178)");

                // Every other slot spent, so the 2nd-level one is the only Magic Missile left.
                for (int i = 0; i < sc.SpellSlots.Count; i++)
                    if (sc.SpellSlots[i] != null && i != second)
                        sc.SpellSlots[i].IsUsed = true;
                sc.SyncPreparedSpellsFromSlots();
                Assert(sc.GetCastingSpellLevel(missile) == 1, "Magic Missile keeps its own level, 1st (PHB p.177)");
                bool cast = sc.CastSpellFromSlot(missile);
                Assert(cast && sc.SpellSlots[second].IsUsed, "Casting Magic Missile spends the 2nd-level slot that held it",
                    $"cast {cast}, used {sc.SpellSlots[second].IsUsed}");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestExtendedSpellInHigherSlot()
        {
            Debug.Log("--- Wizard 5 with Extend Spell: an extended Magic Missile (2nd-level effective) fits a 3rd-level slot ---");
            SpellcastingComponent sc = null;
            try
            {
                CharacterStats stats = Stats("Wizard5", "Wizard", 5, intelligence: 16);
                stats.Feats.Add("Extend Spell");
                sc = Create(stats, new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.FIREBALL });
                var extend = new MetamagicData();
                extend.AppliedMetamagic.Add(MetamagicFeatId.ExtendSpell);
                SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
                int first = sc.SpellSlots.FindIndex(s => s != null && s.Level == 1 && !s.IsSpecialistSlot);
                int third = sc.SpellSlots.FindIndex(s => s != null && s.Level == 3 && !s.IsSpecialistSlot);
                Assert(first >= 0 && !sc.PrepareSpellInSlotWithMetamagic(first, missile, extend),
                    "An extended Magic Missile (2nd) does not fit a 1st-level slot (PHB p.88)");
                Assert(third >= 0 && sc.PrepareSpellInSlotWithMetamagic(third, missile, extend),
                    "An extended Magic Missile fits a 3rd-level slot (PHB p.88, p.178)");
                if (third >= 0)
                    Assert(sc.SpellSlots[third].BaseSpellLevel == 1, "The slot records the spell's own level, 1st",
                        $"got {sc.SpellSlots[third].BaseSpellLevel}");
                int second = sc.SpellSlots.FindIndex(s => s != null && s.Level == 2 && !s.IsSpecialistSlot);
                Assert(second >= 0 && !sc.PrepareSpellInSlotWithMetamagic(second, Spell(SpellNames.FIREBALL), extend),
                    "An extended Fireball (4th) does not fit a 2nd-level slot");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestLowerSpellCastsAfterScoreDrops()
        {
            Debug.Log("--- Wizard 7, Int 14: Fireball in the 4th-level slot still casts after Int falls to 13 (PHB p.178, p.8) ---");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("Wizard7Int14", "Wizard", 7, intelligence: 14),
                    new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.FIREBALL });
                SpellData fireball = Spell(SpellNames.FIREBALL);
                int fourth = sc.SpellSlots.FindIndex(s => s != null && s.Level == 4 && !s.IsSpecialistSlot);
                Assert(fourth >= 0 && sc.PrepareSpellInSlot(fourth, fireball), "Fireball (Sor/Wiz 3) goes in the wizard 7's 4th-level slot");
                if (fourth < 0)
                    return;
                for (int i = 0; i < sc.SpellSlots.Count; i++)
                    if (sc.SpellSlots[i] != null && i != fourth)
                        sc.SpellSlots[i].IsUsed = true;
                sc.SyncPreparedSpellsFromSlots();

                sc.Stats.ApplyAbilityDamage(AbilityType.INT, 1);
                Assert(sc.Stats.EffectiveINTScore == 13, "Int falls to 13", $"got {sc.Stats.EffectiveINTScore}");
                // The score bars the spell's level (10 + 3), not the slot's (10 + 4): PHB p.178, "still gets the slots".
                Assert(sc.CountAvailablePreparedSpell(fireball) == 1, "The Fireball in the 4th-level slot still counts as castable",
                    $"count {sc.CountAvailablePreparedSpell(fireball)}");
                Assert(sc.GetCastablePreparedSpells().Any(s => s.SpellId == fireball.SpellId), "Fireball stays in the castable list");
                Assert(sc.KeyScoreRefusal(fireball, null) == null, "No key-score refusal for the 3rd-level spell", sc.KeyScoreRefusal(fireball, null));
                bool cast = sc.CastSpellFromSlot(fireball);
                Assert(cast && sc.SpellSlots[fourth].IsUsed, "Casting it spends the 4th-level slot", $"cast {cast}");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestConversionOfLowerSpellInHigherSlot()
        {
            Debug.Log("--- Cleric 3: Bless in a 2nd-level slot converts into Cure Light Wounds, not Cure Moderate Wounds (PHB p.32, p.178) ---");
            SpellcastingComponent sc = null;
            try
            {
                CharacterStats stats = Stats("Cleric3Convert", "Cleric", 3, wis: 14, domains: new[] { "Healing", "Protection" });
                stats.SpontaneousCasting = SpontaneousCastingType.Cure;
                sc = Create(stats);
                SpellData bless = Spell(SpellNames.BLESS);
                int second = sc.SpellSlots.FindIndex(s => s != null && s.Level == 2 && !s.IsDomainSlot);
                Assert(second >= 0 && sc.PrepareSpellInSlot(second, bless), "Bless (Clr 1) goes in a 2nd-level cleric slot");
                if (second < 0)
                    return;
                for (int i = 0; i < sc.SpellSlots.Count; i++)
                    if (sc.SpellSlots[i] != null && i != second)
                        sc.SpellSlots[i].IsUsed = true;
                sc.SyncPreparedSpellsFromSlots();

                Assert(SpellcastingComponent.ConversionSlotLevel(bless) == 1 && sc.CanConvertSpellToSpontaneous(bless),
                    "The PC's Convert test offers Bless at 1st level (ConversionSlotLevel, CanConvertSpellToSpontaneous)");
                Assert(sc.GetConvertiblePreparedSpellIds(1).Contains(bless.SpellId) && !sc.GetConvertiblePreparedSpellIds(2).Contains(bless.SpellId),
                    "The AI's list holds Bless at 1st level, not 2nd (GetConvertiblePreparedSpellIds)");
                Assert(sc.HasConvertibleSlotAtLevel(1) && !sc.HasConvertibleSlotAtLevel(2), "HasConvertibleSlotAtLevel: 1st, not 2nd");
                bool spent = sc.SpontaneousCastFromSpecificSpell(bless.SpellId, 1);
                Assert(spent && sc.SpellSlots[second].IsUsed, "Converting it at 1st level gives up the 2nd-level slot that held it",
                    $"spent {spent}");
            }
            finally
            {
                Destroy(sc);
            }
        }

        // ── Quick Start (DC9) ─────────────────────────────────────────────────────────

        private static void TestQuickStartCleric()
        {
            Debug.Log("--- Quick Start cleric: Aid in the 2nd-level domain slot, no Flame Strike (PHB p.196, p.231; SPL-099) ---");
            CharacterCreationData data = ClericClass.GetQuickStartCharacter();
            Assert(data.PreparedSpellSlotIds.Contains(SpellNames.AID) && !data.PreparedSpellSlotIds.Contains(SpellNames.FLAME_STRIKE),
                "The Quick Start cleric prepares Aid and no Flame Strike");
            SpellcastingComponent sc = null;
            try
            {
                sc = Create(Stats("QuickCleric", "Cleric", 3, wis: data.WIS, domains: data.ChosenDomains.ToArray()),
                    new List<string>(data.SelectedSpellIds), new List<string>(data.PreparedSpellSlotIds));
                SpellSlot domain2 = sc.SpellSlots.FirstOrDefault(s => s != null && s.Level == 2 && s.IsDomainSlot);
                Assert(domain2 != null && domain2.PreparedSpell != null && domain2.PreparedSpell.SpellId == SpellNames.AID,
                    "Aid (Good 2) sits in the cleric 3's 2nd-level domain slot",
                    domain2 == null ? "no domain slot" : (domain2.PreparedSpell != null ? domain2.PreparedSpell.SpellId : "empty"));
                Assert(!sc.SpellSlots.Any(s => s != null && s.PreparedSpell != null && s.PreparedSpell.SpellId == SpellNames.FLAME_STRIKE),
                    "No slot of the Quick Start cleric holds Flame Strike");
            }
            finally
            {
                Destroy(sc);
            }
        }

        private static void TestQuickStartWizard()
        {
            Debug.Log("--- Quick Start wizard: a wizard 3's spellbook, no spell above 2nd level (PHB p.57, p.196, SPL-099) ---");
            CharacterCreationData data = WizardClass.GetQuickStartCharacter();
            // 3 + Int 17's +3 at 1st level, then two a level: eight of 1st level and two of 2nd (PHB p.57).
            int first = 0, second = 0, above = 0;
            foreach (string id in data.SelectedSpellIds)
            {
                SpellData spell = Spell(id);
                int level = spell != null ? spell.GetSpellLevelFor("Wizard") : 99;
                if (level == 1) first++;
                else if (level == 2) second++;
                else if (level > 2) above++;
            }
            Assert(first == 8 && second == 2 && above == 0 && !data.SelectedSpellIds.Contains(SpellNames.ACID_FOG),
                "The Quick Start wizard's spellbook holds eight 1st-level and two 2nd-level spells, and no Acid Fog", first + "/" + second + "/" + above);
            SpellData blur = Spell(SpellNames.BLUR);
            Assert(blur != null && blur.GetSpellLevelFor("Wizard") == 2, "Blur is Sor/Wiz 2 (PHB p.206)", Levels(blur, "Wizard"));
        }
    }
}
