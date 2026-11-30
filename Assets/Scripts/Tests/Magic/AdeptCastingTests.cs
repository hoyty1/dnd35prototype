using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 10 (docs/designs/npc_spellcasting_batch15.md R8 and DC2; CHR-024 narrowed, CHR-110, CHR-054 narrowed):
/// the adept casts. Rules (checked 2026-11-30 in the DMG): p.107 Table 4-2 (spells per day, a dash no spells, a 0 only the
/// Wisdom bonus spells; Summon familiar at 2nd level) and p.108 (divine spells from the adept list, prepared in advance like
/// a cleric's, no spontaneous cure or inflict casting; Wisdom 10 + the spell level to prepare or cast; save DC 10 + the
/// spell level + the Wisdom modifier; bonus spells from PHB Table 1-1; a familiar from 2nd level; the list of levels 0-5).
/// <list type="bullet">
/// <item>The list: DMG p.108's counts per level (10/17/14/12/6/8), the 7 1st-level spells CHR-110 named, every spell the
/// database holds carrying its "Adept" class entry at its list level, the missing ones exactly SPL-347's, and a spell off
/// the list (Magic Missile) off the adept's list.</item>
/// <item>The class: CasterClassRegistry's Prepared, Wisdom, divine, no domains, no conversion; the familiar from 2nd
/// level and the info text saying so (CHR-054).</item>
/// <item>A Human adept built without CharacterController.Init: its slots by DMG Table 4-2 and Wisdom (adept 1 Wis 13
/// 3/2, Wis 10 3/0, adept 4 Wis 14 3/3/1 through a 0 entry), its known list the whole adept list of its levels, the
/// preparation rule (Magic Missile refused, a lower spell in a higher slot accepted, PHB p.178), the cast (castable, spent
/// from an Adept slot, its level), the save DC by Wisdom, the caster level, no conversion, a level-up's new 2nd-level slot.</item>
/// <item>DC2: the adept order is on the adept list at each level, starts as DC2 says, and fills goblin_adept to the slots its
/// Wisdom 13 gives (cure minor wounds, touch of fatigue, guidance; cure light wounds, bless).</item>
/// <item>Play mode only (a scene GameManager): goblin_adept spawned through GameManager.InitializeNPCFromDefinition gets a
/// SpellcastingComponent with exactly that list, castable, and the personality spells check; a goblin in its slot keeps no
/// casting (CRE-046); the template is unchanged.</item>
/// </list>
/// </summary>
public static class AdeptCastingTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int SlotPos = new Vector2Int(-46, -42);

    /// <summary>The DMG p.108 adept spells the game lacks (SPL-347), in list order.</summary>
    private static readonly string[] ExpectedMissing =
    {
        "animal_trance", "animate_dead", "deeper_darkness", "tongues", "minor_creation", "polymorph",
        "baleful_polymorph", "commune", "major_creation", "raise_dead", "wall_of_stone"
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();
        NPCDatabase.Init();

        Debug.Log("====== ADEPT CASTING TESTS (batch 15 step 10: CHR-024, CHR-110, CHR-054) ======");

        string snapshot = Snapshot(NPCDatabase.Get("goblin_adept"));

        TestList();
        TestClass();
        TestSlots();
        TestKnownAndPreparation();
        TestCast();
        TestLevelUp();
        TestPreferenceOrder();

        if (GameManager.Instance != null)
            TestSpawned();
        else
            Debug.Log("  (edit mode: the spawn checks need Play mode with a scene GameManager)");

        Assert(Snapshot(NPCDatabase.Get("goblin_adept")) == snapshot, "Templates: goblin_adept is unchanged (NPCDatabase.Get before and after)");

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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

    // ========== HELPERS ==========

    /// <summary>A Human adept of <paramref name="level"/> with Wisdom <paramref name="wis"/>, built without CharacterController.Init.</summary>
    private static CharacterController CreateAdept(string label, int level, int wis, int intelligence = 10)
    {
        var go = new GameObject("AdeptCastingTest_" + label);
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: label, level: level, characterClass: "Adept",
            str: 10, dex: 12, con: 12, wis: wis, intelligence: intelligence, cha: 10,
            bab: level / 2, armorBonus: 0, shieldBonus: 0,
            damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
        stats.ClassLevels = new List<ClassLevelEntry> { new ClassLevelEntry("Adept", level) };
        stats.CharacterClass = "Adept";
        stats.CharacterAlignment = Alignment.TrueNeutral;
        stats.InvalidateClassLevelCache();
        controller.Stats = stats;

        var inventory = go.AddComponent<InventoryComponent>();
        inventory.Init(stats);
        SpellComponentKit.Give(stats, inventory.CharacterInventory);

        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.Init(stats);
        return controller;
    }

    private static void Cleanup(CharacterController controller)
    {
        if (controller != null && controller.gameObject != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static SpellData Spell(string id) => SpellDatabase.GetSpell(id);

    private static string SlotCounts(SpellcastingComponent sc)
        => string.Join(" ", sc.SpellSlots.Where(s => s != null).GroupBy(s => s.Level).OrderBy(g => g.Key).Select(g => "L" + g.Key + ":" + g.Count()));

    private static string Snapshot(NPCDefinition d)
    {
        if (d == null)
            return "null";
        return d.CharacterClass + "|" + d.Level + "|" + d.WIS + "|" + d.SpellLoadoutId + "|k" + string.Join(",", d.KnownSpellIds ?? new List<string>())
               + "|p" + string.Join(",", d.PreparedSpellSlotIds ?? new List<string>())
               + "|e" + string.Join(",", (d.PreparedSpellEntries ?? new List<PreparedSpellEntry>()).Select(e => e.SpellId + "/" + e.ClassName));
    }

    // ========== THE LIST (DMG p.108; CHR-110) ==========

    private static void TestList()
    {
        int[] counts = Enumerable.Range(0, 6).Select(l => AdeptSpellList.GetSpellsForLevel(l).Count).ToArray();
        Assert(counts.SequenceEqual(new[] { 10, 17, 14, 12, 6, 8 }), "List: DMG p.108's counts per level, 0-5: 10/17/14/12/6/8", string.Join("/", counts));

        string[] added = { SpellNames.CAUSE_FEAR, SpellNames.COMMAND, SpellNames.COMPREHEND_LANGUAGES, SpellNames.DETECT_CHAOS,
                           SpellNames.DETECT_EVIL, SpellNames.DETECT_GOOD, SpellNames.DETECT_LAW };
        Assert(added.All(id => AdeptSpellList.IsAdeptSpell(id, 1)), "CHR-110: cause fear, command, comprehend languages and the four detect spells are 1st-level adept spells");

        var wrong = new List<string>();
        for (int level = 0; level <= AdeptSpellList.MaxSpellLevel; level++)
        {
            foreach (string id in AdeptSpellList.GetSpellsForLevel(level))
            {
                SpellData spell = SpellDatabase.GetSpellQuiet(id);
                if (spell != null && (spell.GetSpellLevelFor("Adept") != level || !SpellcastingComponent.IsOnClassList(spell, "Adept")
                                      || SpellcastingComponent.SpellLevelForClass(spell, "Adept") != level))
                    wrong.Add(id + "@" + level + "=" + spell.GetSpellLevelFor("Adept"));
            }
        }
        Assert(wrong.Count == 0, "List: every listed spell the database holds is on the adept's list at its level (SpellData's Adept entry, R5)", string.Join(", ", wrong));

        List<string> missing = AdeptSpellList.MissingFromDatabase();
        Assert(missing.SequenceEqual(ExpectedMissing), "List: the adept spells the game lacks are exactly SPL-347's", string.Join(", ", missing));

        SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
        Assert(missile.GetSpellLevelFor("Adept") < 0 && !SpellcastingComponent.IsOnClassList(missile, "Adept"),
            "List: Magic Missile (Sor/Wiz 1) is not an adept spell");
        SpellData clw = Spell(SpellNames.CURE_LIGHT_WOUNDS);
        Assert(clw.GetSpellLevelFor("Cleric") == 1 && clw.GetSpellLevelFor("Adept") == 1,
            "List: Cure Light Wounds keeps its cleric entry beside the adept one");
        Assert(SpellDatabase.GetSpellsForClassAtLevel("Adept", 1).Count == AdeptSpellList.GetSpellsForLevel(1).Count(id => SpellDatabase.GetSpellQuiet(id) != null),
            "List: SpellDatabase.GetSpellsForClassAtLevel(Adept, 1) returns the listed 1st-level spells the game has");
    }

    // ========== THE CLASS (R8; CHR-054) ==========

    private static void TestClass()
    {
        CasterClassInfo info = CasterClassRegistry.Get("Adept");
        Assert(info != null && info.Kind == CasterKind.Prepared && info.KeyAbility == AbilityType.WIS && info.Tradition == SpellcastingType.Divine
               && !info.HasDomains && !info.HasSpecialistSlots && info.Conversion == CasterConversion.None,
            "Class: the adept is a prepared divine Wisdom caster with no domains and no conversion (DMG p.108)");
        Assert(SpellcastingComponent.PreparedClassOrder.Contains("Adept"), "Class: the adept is one of SpellcastingComponent's prepared classes",
            string.Join(",", SpellcastingComponent.PreparedClassOrder));
        Assert(!AdeptClass.HasFamiliar(1) && AdeptClass.HasFamiliar(2) && AdeptClass.HasSummonFamiliar(2) && !AdeptClass.HasSummonFamiliar(1),
            "CHR-054: the adept calls a familiar from 2nd level, not 1st (DMG p.108)");
        string info2 = new AdeptClass().InfoText;
        Assert(info2.Contains("2nd level") && !info2.Contains("1st level"), "CHR-054: the adept's info text gives the familiar at 2nd level", info2);
    }

    // ========== SLOTS (DMG Table 4-2 p.107, PHB Table 1-1) ==========

    private static void TestSlots()
    {
        CharacterController a1 = null, a1low = null, a4 = null, a5 = null;
        try
        {
            a1 = CreateAdept("Adept1_Wis13", 1, 13);
            Assert(a1.Spellcasting.HasPreparedSlots && a1.Spellcasting.GetPreparedCasterClassNames().SequenceEqual(new[] { "Adept" }),
                "Slots: an adept has prepared Adept slots (CHR-024)");
            Assert(SlotCounts(a1.Spellcasting) == "L0:3 L1:2", "Slots: adept 1 with Wis 13 has 3 orisons and 1 + 1 bonus 1st-level spells", SlotCounts(a1.Spellcasting));
            Assert(a1.Spellcasting.SpellSlots.All(s => s.CasterClassName == "Adept" && !s.IsDomainSlot && !s.IsSpecialistSlot),
                "Slots: every slot is a regular Adept slot (no domain or specialist slot)");

            a1low = CreateAdept("Adept1_Wis10", 1, 10);
            Assert(SlotCounts(a1low.Spellcasting) == "L0:3", "Slots: adept 1 with Wis 10 has no 1st-level slot (Wis 11 needed, DMG p.108)", SlotCounts(a1low.Spellcasting));

            a4 = CreateAdept("Adept4_Wis14", 4, 14);
            Assert(SlotCounts(a4.Spellcasting) == "L0:3 L1:3 L2:1",
                "Slots: adept 4 with Wis 14 has 3/2+1 and a 2nd-level slot from its bonus spell alone (Table 4-2's 0 entry, DMG p.108)", SlotCounts(a4.Spellcasting));

            a5 = CreateAdept("Adept5_Wis10", 5, 10);
            Assert(SlotCounts(a5.Spellcasting) == "L0:3", "Slots: adept 5 with Wis 10 has only its orisons (its 1st- and 2nd-level spells need Wis 11 and 12)",
                SlotCounts(a5.Spellcasting));
        }
        finally
        {
            Cleanup(a1);
            Cleanup(a1low);
            Cleanup(a4);
            Cleanup(a5);
        }
    }

    // ========== KNOWN LIST AND PREPARATION (DMG p.108, PHB p.178) ==========

    private static void TestKnownAndPreparation()
    {
        CharacterController a1 = null, a4 = null;
        try
        {
            a1 = CreateAdept("Adept1_Known", 1, 13);
            SpellcastingComponent sc = a1.Spellcasting;
            List<string> known = sc.GetKnownSpellsForClass("Adept").Select(s => s.SpellId).ToList();
            List<string> expected = Enumerable.Range(0, 2).SelectMany(l => AdeptSpellList.GetSpellsForLevel(l)).Where(id => SpellDatabase.GetSpellQuiet(id) != null).ToList();
            Assert(expected.All(known.Contains) && known.Count == expected.Count,
                "Known: adept 1 knows the whole adept list of levels 0-1 the game has, like a cleric (DMG p.108)", known.Count + " / " + expected.Count);
            Assert(!known.Contains(SpellNames.CURE_MODERATE_WOUNDS) && !known.Contains(SpellNames.MAGIC_MISSILE),
                "Known: no 2nd-level adept spell and no spell off the list");
            Assert(sc.ClassKnowsAllSpells("Adept"), "Known: the adept prepares from its whole list (ClassKnowsAllSpells)");

            int first = sc.SpellSlots.FindIndex(s => s != null && s.Level == 1);
            Assert(first >= 0 && !sc.PrepareSpellInSlot(first, Spell(SpellNames.MAGIC_MISSILE)), "Preparation: Magic Missile is refused in an adept slot");
            Assert(first >= 0 && sc.PrepareSpellInSlot(first, Spell(SpellNames.COMMAND)), "Preparation: Command (adept 1st, CHR-110) is accepted in a 1st-level slot");

            a4 = CreateAdept("Adept4_Lower", 4, 14);
            SpellcastingComponent sc4 = a4.Spellcasting;
            int second = sc4.SpellSlots.FindIndex(s => s != null && s.Level == 2);
            Assert(second >= 0 && sc4.PrepareSpellInSlot(second, Spell(SpellNames.CURE_LIGHT_WOUNDS)),
                "Preparation: a lower spell in a higher slot, Cure Light Wounds in an adept's 2nd-level slot (PHB p.178, R4)");
            Assert(sc4.GetKnownSpellsForClass("Adept").Any(s => s.SpellId == SpellNames.CURE_MODERATE_WOUNDS),
                "Known: adept 4 knows Cure Moderate Wounds (2nd)");

            // The entries of a list are placed by the one matcher (PreparationPlan): every slot of the adept takes one.
            sc.PreparedEntries = NpcSpellLoadouts.PreferenceFill("Adept", 1, 13);
            sc.PreparationFillRule = FillRule.LeaveOpen;
            sc.Init(a1.Stats);
            List<string> prepared = sc.SpellSlots.Where(s => s != null && s.PreparedSpell != null).Select(s => s.PreparedSpell.SpellId).ToList();
            Assert(prepared.OrderBy(x => x).SequenceEqual(new[] { SpellNames.BLESS, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.CURE_MINOR_WOUNDS, SpellNames.GUIDANCE, SpellNames.TOUCH_OF_FATIGUE }.OrderBy(x => x)),
                "Preparation: the DC2 entries fill all five slots through PreparationPlan", string.Join(",", prepared));
            Assert(sc.LastPreparationReport != null && sc.LastPreparationReport.Refused.Count == 0, "Preparation: nothing refused",
                sc.LastPreparationReport != null ? sc.LastPreparationReport.Refused.Count.ToString() : "no report");
        }
        finally
        {
            Cleanup(a1);
            Cleanup(a4);
        }
    }

    // ========== CAST (DMG p.108) ==========

    private static void TestCast()
    {
        CharacterController a1 = null;
        try
        {
            a1 = CreateAdept("Adept1_Cast", 1, 13, intelligence: 18);
            SpellcastingComponent sc = a1.Spellcasting;
            sc.PreparedEntries = new List<PreparedSpellEntry>
            {
                new PreparedSpellEntry(SpellNames.CURE_LIGHT_WOUNDS, "Adept"), new PreparedSpellEntry(SpellNames.SLEEP, "Adept")
            };
            sc.PreparationFillRule = FillRule.LeaveOpen;
            sc.Init(a1.Stats);
            SpellData clw = Spell(SpellNames.CURE_LIGHT_WOUNDS);
            SpellData sleep = Spell(SpellNames.SLEEP);

            Assert(sc.CanCastSpell(clw) && sc.GetCastablePreparedSpells().Any(s => s.SpellId == SpellNames.CURE_LIGHT_WOUNDS),
                "Cast: the prepared Cure Light Wounds is castable (the AI's candidate list too)");
            Assert(sc.CastingClassFor(clw) == "Adept" && sc.GetCastingSpellLevel(clw) == 1, "Cast: it is cast as an adept spell of 1st level",
                sc.CastingClassFor(clw) + " " + sc.GetCastingSpellLevel(clw));
            Assert(sc.CastSpellFromSlot(clw), "Cast: casting spends a slot");
            Assert(!sc.CanCastSpell(clw) && sc.CanCastSpell(sleep), "Cast: the spent Cure Light Wounds is gone; the Sleep slot is left");

            int dc = SpellSaveDCRules.Compute(a1.Stats, sleep);
            Assert(dc == 12, "Save DC: 10 + 1 + the Wisdom modifier (+1), not Intelligence's +4 (DMG p.108)", dc.ToString());
            Assert(a1.Stats.GetCasterLevel("Adept") == 1, "Caster level: the adept level (1)");
            Assert(a1.Stats.GetSpellcastingKind("Adept") == SpellcastingType.Divine, "Kind: divine spells (DMG p.108)");

            Assert(!sc.HasConversion("Adept") && !sc.CanConvertSpellToSpontaneous(sleep),
                "Conversion: an adept cannot convert a prepared spell into a cure or inflict spell (DMG p.108)");

            // The Wisdom minimum (DMG p.108): Wisdom damaged to 10 bars the 1st-level Sleep.
            a1.Stats.WIS = 10;
            Assert(!sc.CanCastSpell(sleep), "Cast: with Wisdom 10 the prepared 1st-level Sleep cannot be cast (Wis 11 needed)");
        }
        finally
        {
            Cleanup(a1);
        }
    }

    // ========== LEVEL-UP ==========

    private static void TestLevelUp()
    {
        CharacterController a = null;
        try
        {
            a = CreateAdept("Adept3_LevelUp", 3, 14);
            Assert(SlotCounts(a.Spellcasting) == "L0:3 L1:3", "Level-up: adept 3 with Wis 14 has 3/2+1", SlotCounts(a.Spellcasting));
            a.Stats.ClassLevels[0].Level = 4;
            a.Stats.InvalidateClassLevelCache();
            a.Spellcasting.RefreshSpellSlots();
            Assert(SlotCounts(a.Spellcasting) == "L0:3 L1:3 L2:1", "Level-up: at adept 4 RefreshSpellSlots adds the 2nd-level bonus slot", SlotCounts(a.Spellcasting));
            Assert(a.Spellcasting.GetKnownSpellsForClass("Adept").Any(s => s.SpellId == SpellNames.SCORCHING_RAY),
                "Level-up: and the 2nd-level list (Scorching Ray)");
        }
        finally
        {
            Cleanup(a);
        }
    }

    // ========== DC2 ==========

    private static void TestPreferenceOrder()
    {
        for (int level = 0; level <= NpcSpellLoadouts.MaxPreferenceLevel; level++)
        {
            IReadOnlyList<string> order = NpcSpellLoadouts.Preference("Adept", level);
            Assert(order.Count > 0 && order.Distinct().Count() == order.Count, "DC2: the adept has an order at level " + level + ", each spell once");
            List<string> bad = order.Where(id => !NpcSpellLoadoutBuilder.OnClassListAt(SpellDatabase.GetSpellQuiet(id), "Adept", level)).ToList();
            Assert(bad.Count == 0, "DC2: every adept level-" + level + " spell is in SpellDatabase on the adept list at that level", string.Join(", ", bad));
        }
        Assert(NpcSpellLoadouts.Preference("Adept", 1).Take(6).SequenceEqual(new[]
               { SpellNames.CURE_LIGHT_WOUNDS, SpellNames.BLESS, SpellNames.SLEEP, SpellNames.BURNING_HANDS, SpellNames.CAUSE_FEAR, SpellNames.COMMAND }),
            "DC2: the 1st-level order is cure light wounds, bless, sleep, burning hands, cause fear, command");
        Assert(NpcSpellLoadouts.Preference("Adept", 2).Take(2).SequenceEqual(new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.SCORCHING_RAY }),
            "DC2: at 2nd level cure moderate wounds and scorching ray come first");

        List<string> wis10 = NpcSpellLoadouts.PreferenceFill("Adept", 1, 10).Select(e => e.SpellId).ToList();
        Assert(wis10.SequenceEqual(new[] { SpellNames.CURE_MINOR_WOUNDS, SpellNames.TOUCH_OF_FATIGUE, SpellNames.GUIDANCE }),
            "DC2: an adept 1 with Wis 10 fills only its three orisons", string.Join(",", wis10));
        List<string> a5 = NpcSpellLoadouts.PreferenceFill("Adept", 5, 14).Select(e => e.SpellId).ToList();
        Assert(a5.Count == 3 + 3 + 2 && a5.Skip(6).SequenceEqual(new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.SCORCHING_RAY }),
            "DC2: an adept 5 with Wis 14 fills 3/3/1+1, its 2nd-level slots cure moderate wounds and scorching ray", string.Join(",", a5));

        NPCDefinition def = NPCDatabase.Get("goblin_adept");
        List<string> listed = def != null && def.PreparedSpellEntries != null ? def.PreparedSpellEntries.Select(e => e.SpellId).ToList() : new List<string>();
        Assert(def != null && def.WIS == 13 && listed.SequenceEqual(new[]
               { SpellNames.CURE_MINOR_WOUNDS, SpellNames.TOUCH_OF_FATIGUE, SpellNames.GUIDANCE, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.BLESS }),
            "DC2: goblin_adept (Wis 13) prepares the adept order filled to its 3/2 slots", string.Join(",", listed));
        Assert(def != null && def.PreparedSpellEntries.All(e => e.ClassName == "Adept"), "DC2: each goblin_adept entry names the Adept class");
    }

    // ========== SPAWN (Play mode) ==========

    private static void TestSpawned()
    {
        var made = new List<CharacterController>();
        try
        {
            NPCDefinition def = NPCDatabase.Get("goblin_adept");
            var go = new GameObject("B15S10_goblin_adept");
            CharacterController c = go.AddComponent<CharacterController>();
            made.Add(c);
            GameManager.Instance.InitializeNPCFromDefinition(c, def.Clone(), SlotPos, null, null);
            SpellcastingComponent sc = c.Spellcasting;
            Assert(sc != null && sc.HasPreparedSlots, "Spawn: goblin_adept spawns with Adept slots (CHR-024)");
            if (sc == null)
                return;
            Assert(SlotCounts(sc) == "L0:3 L1:2", "Spawn: its slots are 3/2 (adept 1, Wis 13)", SlotCounts(sc));
            List<string> prepared = sc.SpellSlots.Where(s => s != null && s.PreparedSpell != null).Select(s => s.PreparedSpell.SpellId).OrderBy(x => x).ToList();
            Assert(prepared.SequenceEqual(new[] { SpellNames.BLESS, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.CURE_MINOR_WOUNDS, SpellNames.GUIDANCE, SpellNames.TOUCH_OF_FATIGUE }.OrderBy(x => x)),
                "Spawn: it prepares exactly DC2's five spells", string.Join(",", prepared));
            Assert(sc.CanCastSpell(Spell(SpellNames.CURE_LIGHT_WOUNDS)), "Spawn: its Cure Light Wounds is castable");
            Assert(GameManager.HasCastableSpellForPersonality(def, c), "Spawn: the personality's spells check finds a castable spell (no Healer warning)");

            // CRE-046: the slot reused for a plain goblin keeps none of the adept's casting.
            NPCDefinition goblin = NPCDatabase.Get("goblin");
            if (goblin != null)
            {
                GameManager.Instance.InitializeNPCFromDefinition(c, goblin.Clone(), SlotPos, null, null);
                Assert(c.Spellcasting == null && c.GetComponent<SpellcastingComponent>() == null && c.Stats.GetClassLevel("Adept") == 0,
                    "CRE-046: a goblin spawned into the adept's slot has no SpellcastingComponent");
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
}
}
