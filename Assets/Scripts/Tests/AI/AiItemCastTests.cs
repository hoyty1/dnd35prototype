#if UNITY_EDITOR
using System.Collections.Generic;
using System.Diagnostics;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Tests.AI
{
/// <summary>
/// Batch 15 step 16 (b15-item-casts; R13; AI-009 narrowed to summon and wall items; docs/designs/npc_spellcasting_batch15.md):
/// the AI's scroll and wand casts. Pure parts: the caster level check's chance (DMG p.238: d20 + caster level against
/// the scroll's caster level + 1, a natural 1 failing), a random wand's charges (DMG p.214: d% / 2, at least 1; DMG
/// p.110 for an NPC's gear) written to both charge fields (ITM-034), the candidate clone's AI fields (SpellData.AiItemSource
/// and AiItemMetamagic, cleared by every clone), the item source the AI's requests carry (SpellCastRequest.AiSourceFor,
/// ForAI, the ForAIArea overload with a CastSource), the summon and wall items the AI cannot aim
/// (GameManager.IsAiUnaimableItemSpell), and the cap of <see cref="AiItemCastCandidates.MaxItemCandidates"/>. Play mode
/// only (a scene GameManager; skipped otherwise): a spawned wizard 5 with every slot spent: a scroll of shield is a
/// candidate carrying its source and passes the cast core's caster tests with no slot left; a magic missile scroll is
/// none with no foe to aim at; a summon or wall item is none, and the use-item entry's AI gate refuses it while it admits
/// an area wand (burning hands); a divine scroll and an empty wand are none; six items give at most four candidates, the
/// highest spell levels first (the build time is logged against AiDecisionTimer.WarnMs, a warning only, never a Fail);
/// the resource term is 0 for an item; the scroll's caster level check lowers its activation chance and its mishap is
/// weighed; the AI values and measures an item at the item's caster level (CasterLevelFor, RangeSquaresFor); a spent wand
/// does not hide a charged one of the same id; a scroll with no modelled effect is dropped before the cap; a wand's
/// activation is never cast defensively; and a wand in an NPC's gear spawns with 1 to 50 charges, equal in both fields,
/// its template untouched. Either mode.
/// </summary>
public static class AiItemCastTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== AI ITEM CAST TESTS (batch 15 step 16) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        ItemDatabase.Init();
        NPCDatabase.Init();

        TestCasterLevelCheckChance();
        TestWandCharges();
        TestCandidateFields();
        TestRequests();
        TestUnaimable();

        if (GameManager.Instance != null)
        {
            TestCandidates(GameManager.Instance);
            TestNpcGearCharges(GameManager.Instance);
        }
        else
        {
            Debug.Log("  SKIP: the spawned-caster candidates (no scene GameManager; they run in the Play pass)");
        }

        Debug.Log($"====== AI Item Cast Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    // ── Pure ────────────────────────────────────────────────────────────

    private static void TestCasterLevelCheckChance()
    {
        Assert(Mathf.Approximately(AiItemCastCandidates.CasterLevelCheckChance(5, 10), 0.8f),
            "DMG p.238: caster level 5 against DC 10 succeeds on 5-20 (0.8)");
        Assert(Mathf.Approximately(AiItemCastCandidates.CasterLevelCheckChance(1, 2), 0.95f),
            "A natural 1 always fails: caster level 1 against DC 2 is 0.95, not 1");
        Assert(AiItemCastCandidates.CasterLevelCheckChance(1, 30) == 0f, "Caster level 1 against DC 30 never succeeds");
        Assert(Mathf.Approximately(AiItemCastCandidates.CasterLevelCheckChance(10, 5), 0.95f), "A check that only a 1 fails is 0.95");
    }

    private static void TestWandCharges()
    {
        Assert(WandChargeRules.RandomCharges(1) == 1 && WandChargeRules.RandomCharges(2) == 1 && WandChargeRules.RandomCharges(3) == 1,
            "DMG p.214: d% / 2 rounded down, at least 1 (1, 2 and 3 give 1)");
        Assert(WandChargeRules.RandomCharges(37) == 18, "DMG p.214: d% 37 gives 18 charges");
        Assert(WandChargeRules.RandomCharges(100) == 50 && WandChargeRules.FullCharges == 50, "DMG p.214, p.245: d% 100 gives 50, a full wand");

        var wand = new ItemData { Id = "item_cast_test_wand", Name = "Test Wand", IsWand = true, CurrentCharges = 50, MaxCharges = 50,
            Wand = new WandData { CurrentCharges = 50, MaxCharges = 50 } };
        WandChargeRules.SetCharges(wand, 12);
        Assert(wand.CurrentCharges == 12 && wand.Wand.CurrentCharges == 12 && wand.MaxCharges == 50,
            "ITM-034: the charges are set in both fields, the maximum kept", wand.CurrentCharges + "/" + wand.Wand.CurrentCharges);
        Assert(WandChargeRules.RollNpcGearCharges(new ItemData { IsWand = false }) == -1, "A non-wand gets no charge roll");
    }

    private static void TestCandidateFields()
    {
        SpellData template = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
        SpellData candidate = template.Clone();
        candidate.AiItemSource = new CastSource { Kind = CastSourceKind.Scroll, ItemIndex = 3, ItemCasterLevel = 1 };
        candidate.AiItemMetamagic = new MetamagicData();
        Assert(AiItemCastCandidates.IsItemCandidate(candidate) && !AiItemCastCandidates.IsItemCandidate(template),
            "IsItemCandidate reads SpellData.AiItemSource");
        SpellData clone = candidate.Clone();
        Assert(clone.AiItemSource == null && clone.AiItemMetamagic == null, "SpellData.Clone clears the item source and metamagic");
        SpellData castClone = SpellCastRequest.CloneForCast(candidate);
        Assert(castClone.AiItemSource == null, "The cast's clone (CloneForCast) carries no item source");
        Assert(template.AiItemSource == null, "The database template is never given an item source");
        Assert(AiItemCastCandidates.MaxItemCandidates == 4, "At most 4 item candidates per decision (batch 15 step 16)");
        Assert(AiItemCastCandidates.ActivationChance(null, template) == 1f, "A spell that is no item candidate activates surely");
    }

    private static void TestRequests()
    {
        SpellData candidate = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE).Clone();
        candidate.AiItemSource = new CastSource { Kind = CastSourceKind.Wand, ItemIndex = 2, ItemCasterLevel = 1, SaveDCOverride = 11 };
        CastSource source = SpellCastRequest.AiSourceFor(null, candidate);
        Assert(source != null && source.Kind == CastSourceKind.Wand && source.ItemIndex == 2 && source.ItemCasterLevel == 1 && source.SaveDCOverride == 11,
            "AiSourceFor: an item candidate's source is its item's (kind, slot, caster level, DC)");
        Assert(!ReferenceEquals(source, candidate.AiItemSource), "AiSourceFor returns a copy, never the candidate's own source");
        Assert(SpellCastRequest.AiMetamagicFor(candidate) == null, "AiMetamagicFor: an item with no metamagic casts with none");

        SpellCastRequest single = SpellCastRequest.ForAI(null, null, candidate);
        Assert(single.Source != null && single.Source.Kind == CastSourceKind.Wand && single.Source.ItemIndex == 2,
            "ForAI on an item candidate builds the item's request (its source)");
        Assert(!ReferenceEquals(single.Spell, candidate) && single.Spell.AiItemSource == null && single.Spell.SpellId == SpellNames.MAGIC_MISSILE,
            "ForAI's spell is a fresh clone of the candidate, without the AI field");
        Assert(single.Decider == AiCastDecider.Instance && single.ResolveKind == CastResolveKind.Single, "ForAI's item request has the AI decider and resolves on one target");

        var cells = new HashSet<Vector2Int> { new Vector2Int(1, 1), new Vector2Int(1, 2) };
        var areaSource = new CastSource { Kind = CastSourceKind.Scroll, ItemIndex = 4, ItemCasterLevel = 5 };
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
        SpellCastRequest area = SpellCastRequest.ForAIArea(null, fireball, cells, null, null, null, areaSource);
        Assert(area.ResolveKind == CastResolveKind.Area && ReferenceEquals(area.Source, areaSource) && ReferenceEquals(area.Spell, fireball),
            "ForAIArea with a CastSource: an area request with the item's source and its prebuilt spell");
        Assert(area.Aim.Target == null && ReferenceEquals(area.Aim.Cells, cells) && area.Aim.AreaTargets != null && area.Decider == AiCastDecider.Instance,
            "ForAIArea with a CastSource: no single target, the cells, an empty target list, the AI decider");
    }

    private static void TestUnaimable()
    {
        Assert(GameManager.IsAiUnaimableItemSpell(SpellDatabase.GetSpell(SpellNames.SUMMON_MONSTER_1)), "A Summon Monster item is one the AI cannot aim (AI-009)");
        Assert(GameManager.IsAiUnaimableItemSpell(SpellDatabase.GetSpell(SpellNames.WALL_OF_FIRE)), "A wall of fire item is one the AI cannot aim (AI-009)");
        Assert(!GameManager.IsAiUnaimableItemSpell(SpellDatabase.GetSpell(SpellNames.BURNING_HANDS)), "An area item (burning hands) is aimable");
        Assert(!GameManager.IsAiUnaimableItemSpell(SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE)), "A single-target item is aimable");
    }

    // ── Play mode ───────────────────────────────────────────────────────

#pragma warning disable CS0618 // scroll and wand ids are generated at runtime (ScrollFactory, WandFactory): no ItemID value
    private static ItemData Scroll(string spellId, string type = "Arcane") => ItemDatabase.CloneItem(ScrollFactory.GenerateScrollId(spellId, type));
    private static ItemData Wand(string spellId) => ItemDatabase.CloneItem(WandFactory.GenerateWandId(spellId));
#pragma warning restore CS0618

    private static void TestCandidates(GameManager gm)
    {
        CharacterController mage = Spawn(gm, "mist_wizard", new Vector2Int(-64, -60));
        try
        {
            if (mage == null)
                return;
            SpendAll(mage);
            var all = new List<CharacterController> { mage };

            int shieldIndex = AddItem(mage, Scroll(SpellNames.SHIELD));
            List<SpellData> got = AiItemCastCandidates.Candidates(mage, gm, all, false, out int considered);
            SpellData shield = got.Count == 1 ? got[0] : null;
            Assert(considered == 1 && shield != null && shield.SpellId == SpellNames.SHIELD, "A wizard's scroll of shield is a candidate", got.Count + " of " + considered);
            if (shield != null)
            {
                Assert(shield.AiItemSource.Kind == CastSourceKind.Scroll && shield.AiItemSource.ItemIndex == shieldIndex
                       && shield.AiItemSource.ItemCasterLevel == 1 && ReferenceEquals(shield.AiItemSource.Item, mage.InventoryComp.CharacterInventory.GeneralSlots[shieldIndex]),
                    "The candidate carries the scroll's source: the item, its slot, its caster level 1 (DMG p.238)");
                Assert(!ReferenceEquals(shield, SpellDatabase.GetSpell(SpellNames.SHIELD)), "The candidate is a clone, not the template");
                Assert(gm.CheckCasterLegalityForAI(mage, shield) == null, "The cast core's caster tests pass the scroll with every slot spent (no slot is needed)");
                Assert(SpellCastRequest.ForAI(mage, mage, shield).Source.Kind == CastSourceKind.Scroll, "Its AI request is the scroll's");
                float resource = AISpellcastingStrategist.GetResourceManagementScore(mage, shield, mage.Spellcasting, 10f, out string reason);
                Assert(resource == 0f && reason != null && reason.Contains("no slot spent"), "The resource term is 0 for an item: no slot spent", reason);
                Assert(AiItemCastCandidates.ActivationChance(mage, shield) == 1f, "A caster level 1 scroll read by a wizard 5 needs no check (DMG p.238)");
            }
            Clear(mage);

            // A magic missile scroll has no target without a foe.
            int mmIndex = AddItem(mage, Scroll(SpellNames.MAGIC_MISSILE));
            SpellData mm = AiItemCastCandidates.Build(mage, gm, all, mmIndex, mage.InventoryComp.CharacterInventory.GeneralSlots[mmIndex], out string mmWhy);
            Assert(mm == null && mmWhy != null && mmWhy.Contains("no foe"), "A magic missile scroll with no foe in the field is no candidate", mmWhy);
            // The caster level check: a caster level 9 scroll read by a wizard 5 (DC 10: 5-20 succeed, 0.8).
            ItemData highScroll = mage.InventoryComp.CharacterInventory.GeneralSlots[mmIndex];
            if (highScroll.Scroll != null)
                highScroll.Scroll.CasterLevel = 9;
            highScroll.ConsumableMinimumCasterLevel = 9;
            var probe = new SpellData { SpellId = SpellNames.MAGIC_MISSILE, AiItemSource = new CastSource { Kind = CastSourceKind.Scroll, Item = highScroll, ItemIndex = mmIndex } };
            Assert(Mathf.Approximately(AiItemCastCandidates.ActivationChance(mage, probe), 0.8f),
                "A caster level 9 scroll read at caster level 5 activates with the check's chance, 0.8 (DMG p.238)", AiItemCastCandidates.ActivationChance(mage, probe).ToString());
            // The mishap (review): the failed check (0.2) x the failed DC 5 Wisdom check x 1d6 per spell level (3.5).
            float wisdomFails = Mathf.Clamp(4 - mage.Stats.WISMod, 0, 20) / 20f;
            float mishap = AiItemCastCandidates.ExpectedMishapDamage(mage, probe);
            Assert(Mathf.Approximately(mishap, 0.2f * wisdomFails * 3.5f * Mathf.Max(1, highScroll.ScrollSpellLevel)),
                "A scroll read above the reader's caster level weighs its mishap: 0.2 x P(Wis check < 5) x 3.5 per spell level (DMG p.238)", mishap.ToString("0.###"));
            Assert(AiItemCastCandidates.ExpectedMishapDamage(mage, null) == 0f, "No mishap for a spell that is no item candidate");
            Clear(mage);

            // The item's caster level (review): a caster level 3 scroll of web read by a wizard 5 is valued and aimed at 3
            // (DMG p.238): web's medium range is 26 squares at caster level 3, not the reader's 30.
            int webIndex = AddItem(mage, Scroll(SpellNames.WEB));
            string webWhy = "not added";
            SpellData web = webIndex >= 0 ? AiItemCastCandidates.Build(mage, gm, all, webIndex, mage.InventoryComp.CharacterInventory.GeneralSlots[webIndex], out webWhy) : null;
            Assert(web != null, "A scroll of web is a wizard's candidate", webWhy);
            if (web != null)
            {
                int itemLevel = web.AiItemSource.ItemCasterLevel ?? 0;
                Assert(itemLevel > 0 && AiItemCastCandidates.CasterLevelFor(mage, web) == itemLevel,
                    "CasterLevelFor: an item candidate's caster level is the item's (SR, duration terms)", AiItemCastCandidates.CasterLevelFor(mage, web) + " vs " + itemLevel);
                Assert(AiItemCastCandidates.RangeSquaresFor(mage, web) == web.GetRangeSquaresForCasterLevel(itemLevel)
                       && AreaAimSearch.PlacementRange(mage, web) == web.GetRangeSquaresForCasterLevel(itemLevel),
                    "The AI measures the item's range at the item's caster level (the area search's too)",
                    AiItemCastCandidates.RangeSquaresFor(mage, web) + " vs reader's " + CasterLevelRules.RangeSquares(mage, web));
                Assert(itemLevel >= CasterLevelRules.ForCaster(mage, web) || AiItemCastCandidates.RangeSquaresFor(mage, web) < CasterLevelRules.RangeSquares(mage, web),
                    "A lower-level item reaches less far than the reader's own cast would");
                Assert(AiMetamagicPlanner.RangeSquaresFor(mage, web) == AiItemCastCandidates.RangeSquaresFor(mage, web),
                    "The planner's range of an item candidate is the item's (its metamagic is not applied twice)");
            }
            Clear(mage);

            // One candidate per id, the first copy that is one (review): a spent wand does not hide a charged one.
            ItemData spentWand = Wand(SpellNames.BURNING_HANDS);
            WandChargeRules.SetCharges(spentWand, 0);
            AddItem(mage, spentWand);
            ItemData chargedWand = Wand(SpellNames.BURNING_HANDS);
            AddItem(mage, chargedWand);
            int chargedIndex = SlotOf(mage, chargedWand);
            List<SpellData> pair = AiItemCastCandidates.Candidates(mage, gm, all, false, out int pairSeen);
            Assert(pair.Count == 1 && pair[0].AiItemSource.ItemIndex == chargedIndex && chargedIndex >= 0,
                "A spent wand before a charged wand of the same spell: the charged wand is the candidate",
                pair.Count + " candidates, slot " + (pair.Count > 0 ? pair[0].AiItemSource.ItemIndex : -1) + " vs " + chargedIndex + ", " + pairSeen + " ids");
            Clear(mage);

            // The chooser's cheap tests run before the cap (review): a scroll with no modelled combat effect is no candidate.
            // The first of these the item database has a scroll of (cantrip scrolls and placeholder spells are not generated;
            // Alter Self left the list in batch 15 step 19, SPL-135, once its form became a modelled effect).
            ItemData idle = null;
            foreach (string id in new[] { SpellNames.DISGUISE_SELF, SpellNames.DETECT_MAGIC, SpellNames.READ_MAGIC, SpellNames.LIGHT })
                if (idle == null)
                    idle = Scroll(id);
            Assert(idle != null, "The item database has a scroll of a spell with no modelled combat effect");
            int idleIndex = idle != null ? AddItem(mage, idle) : -1;
            if (idleIndex >= 0)
                Assert(AiItemCastCandidates.Build(mage, gm, all, idleIndex, mage.InventoryComp.CharacterInventory.GeneralSlots[idleIndex], out string idleWhy) == null
                       && idleWhy != null && idleWhy.Contains("no modelled"),
                    idle.Name + " is no candidate (no modelled combat effect), so it never takes a capped place", idleWhy);
            Clear(mage);

            // Summon and wall items stay out (AI-009); an area wand is in.
            int summonIndex = AddItem(mage, Scroll(SpellNames.SUMMON_MONSTER_1));
            ItemData summonScroll = mage.InventoryComp.CharacterInventory.GeneralSlots[summonIndex];
            Assert(AiItemCastCandidates.Build(mage, gm, all, summonIndex, summonScroll, out string summonWhy) == null && summonWhy.Contains("AI-009"),
                "A scroll of summon monster I is no candidate (AI-009)", summonWhy);
            Legality summonLegal = gm.CheckItemUse(mage, summonIndex, summonScroll, null, null, aiCast: true);
            Assert(!summonLegal.Ok && summonLegal.Reason.Contains("summon or wall"), "The use-item entry refuses the AI's summon scroll", summonLegal.Reason);
            Legality summonUi = gm.CheckItemUse(mage, summonIndex, summonScroll, null, null, aiCast: false);
            Assert(summonUi.Ok, "A PC's (Ui) summon scroll is not refused by the AI's aim gate", summonUi.Reason);
            Clear(mage);

            int wallIndex = AddItem(mage, Wand(SpellNames.WALL_OF_FIRE));
            ItemData wallWand = mage.InventoryComp.CharacterInventory.GeneralSlots[wallIndex];
            Legality wallLegal = gm.CheckItemUse(mage, wallIndex, wallWand, null, null, aiCast: true);
            Assert(!wallLegal.Ok && wallLegal.Reason.Contains("summon or wall"), "The use-item entry refuses the AI's wand of wall of fire", wallLegal.Reason);
            Clear(mage);

            int coneIndex = AddItem(mage, Wand(SpellNames.BURNING_HANDS));
            ItemData coneWand = mage.InventoryComp.CharacterInventory.GeneralSlots[coneIndex];
            Legality coneLegal = gm.CheckItemUse(mage, coneIndex, coneWand, null, null, aiCast: true);
            Assert(coneLegal.Ok, "The use-item entry admits the AI's area wand (burning hands; batch 15 step 16)", coneLegal.Reason);
            SpellData cone = AiItemCastCandidates.Build(mage, gm, all, coneIndex, coneWand, out string coneWhy);
            Assert(cone != null && cone.AiItemSource.Kind == CastSourceKind.Wand, "An area wand is a candidate (its aim is the chooser's area search)", coneWhy);
            if (cone != null)
                Assert(AISpellcastingStrategist.EvaluateDefensiveCasting(mage, cone, all) == 2, "A wand's activation is never cast defensively: it provokes nothing (DMG p.213)");
            coneWand.CurrentCharges = 0;
            if (coneWand.Wand != null)
                coneWand.Wand.CurrentCharges = 0;
            Assert(AiItemCastCandidates.Build(mage, gm, all, coneIndex, coneWand, out string emptyWhy) == null, "An empty wand is no candidate", emptyWhy);
            Clear(mage);

            int divineIndex = AddItem(mage, Scroll(SpellNames.CURE_LIGHT_WOUNDS, "Divine"));
            Assert(AiItemCastCandidates.Build(mage, gm, all, divineIndex, mage.InventoryComp.CharacterInventory.GeneralSlots[divineIndex], out string divineWhy) == null,
                "A divine scroll of cure light wounds is no wizard's candidate (not on its class list, DMG p.238; no Use Magic Device)", divineWhy);
            Clear(mage);

            // The cap: six usable items give four candidates, the highest spell levels first.
            AddItem(mage, Scroll(SpellNames.SHIELD));
            AddItem(mage, Scroll(SpellNames.MAGE_ARMOR));
            AddItem(mage, Wand(SpellNames.BURNING_HANDS));
            AddItem(mage, Scroll(SpellNames.FIREBALL));
            AddItem(mage, Scroll(SpellNames.WEB));
            AddItem(mage, Scroll(SpellNames.HASTE));
            var watch = Stopwatch.StartNew();
            List<SpellData> capped = AiItemCastCandidates.Candidates(mage, gm, all, false, out int seen);
            watch.Stop();
            Assert(seen == 6 && capped.Count == AiItemCastCandidates.MaxItemCandidates, "Six usable items give four candidates (the cap)", capped.Count + " of " + seen);
            bool ordered = true;
            for (int i = 1; i < capped.Count; i++)
                ordered &= capped[i - 1].SpellLevel >= capped[i].SpellLevel;
            Assert(ordered && capped.Count > 0 && capped[0].SpellLevel == 3, "The highest spell levels come first (fireball and haste, 3rd)",
                string.Join(",", capped.ConvertAll(s => s.SpellId + ":" + s.SpellLevel)));
            // The decision-time budget is reported and warned, never a Fail (owner, batch 14): a slow or reloading editor
            // (TST-037) must not turn the suite red.
            if (watch.Elapsed.TotalMilliseconds >= AiDecisionTimer.WarnMs)
                Debug.LogWarning($"  [WARN] Building the item candidates of a full pack took {watch.Elapsed.TotalMilliseconds:0.###} ms, over AiDecisionTimer.WarnMs ({AiDecisionTimer.WarnMs} ms)");
            else
                Debug.Log($"  [INFO] Building the item candidates of a full pack took {watch.Elapsed.TotalMilliseconds:0.###} ms (AiDecisionTimer.WarnMs {AiDecisionTimer.WarnMs} ms)");
        }
        finally
        {
            Cleanup(gm, mage);
        }
    }

    private static void TestNpcGearCharges(GameManager gm)
    {
        NPCDefinition template = NPCDatabase.Get("mist_wizard");
        if (template == null)
        {
            Assert(false, "mist_wizard exists in NPCDatabase");
            return;
        }
        string wandId = WandFactory.GenerateWandId(SpellNames.MAGIC_MISSILE);
        int templateBackpack = template.BackpackItemIds != null ? template.BackpackItemIds.Count : 0;
        NPCDefinition def = template.Clone();
        if (def.BackpackItemIds == null)
            def.BackpackItemIds = new List<string>();
        def.BackpackItemIds.Add(wandId);
        var go = new GameObject("AiItemCastTest_gear");
        CharacterController cc = go.AddComponent<CharacterController>();
        try
        {
            gm.InitializeNPCFromDefinition(cc, def, new Vector2Int(-64, -56), null, null);
            ItemData wand = null;
            var inv = cc.InventoryComp != null ? cc.InventoryComp.CharacterInventory : null;
            if (inv != null && inv.GeneralSlots != null)
                foreach (ItemData item in inv.GeneralSlots)
                    if (item != null && item.IsWand && item.Id == wandId)
                        wand = item;
            Assert(wand != null, "The NPC's gear wand is in its pack");
            if (wand != null)
            {
                int wandCharges = wand.Wand != null ? wand.Wand.CurrentCharges : wand.CurrentCharges;
                Assert(wand.CurrentCharges >= 1 && wand.CurrentCharges <= 50, "DMG p.110, p.214: an NPC's wand has 1 to 50 charges (d% / 2)", wand.CurrentCharges.ToString());
                Assert(wandCharges == wand.CurrentCharges, "ITM-034: both charge fields agree", wand.CurrentCharges + "/" + wandCharges);
            }
            Assert((template.BackpackItemIds != null ? template.BackpackItemIds.Count : 0) == templateBackpack, "The NPC template is not mutated");
#pragma warning disable CS0618
            ItemData dbWand = ItemDatabase.Get(wandId);
#pragma warning restore CS0618
            Assert(dbWand == null || dbWand.CurrentCharges == 50, "The item database's wand keeps its 50 charges", dbWand != null ? dbWand.CurrentCharges.ToString() : "none");
        }
        finally
        {
            Cleanup(gm, cc);
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static CharacterController Spawn(GameManager gm, string npcId, Vector2Int at)
    {
        NPCDefinition template = NPCDatabase.Get(npcId);
        Assert(template != null, npcId + " exists in NPCDatabase");
        if (template == null)
            return null;
        var go = new GameObject("AiItemCastTest_" + npcId);
        CharacterController cc = go.AddComponent<CharacterController>();
        gm.InitializeNPCFromDefinition(cc, template.Clone(), at, null, null);
        Clear(cc);
        cc.Actions.Reset();
        return cc;
    }

    private static void Clear(CharacterController cc)
    {
        var inv = cc.InventoryComp != null ? cc.InventoryComp.CharacterInventory : null;
        if (inv != null && inv.GeneralSlots != null)
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
                inv.GeneralSlots[i] = null;
        cc.ClearRetrievedItem();
    }

    private static void SpendAll(CharacterController c)
    {
        SpellcastingComponent sc = c.Spellcasting;
        Assert(sc != null && sc.SpellSlots != null, c.Stats.CharacterName + " has spell slots");
        if (sc == null || sc.SpellSlots == null)
            return;
        foreach (SpellSlot slot in sc.SpellSlots)
            if (slot != null)
                slot.IsUsed = true;
        sc.SyncPreparedSpellsFromSlots();
    }

    private static void Cleanup(GameManager gm, CharacterController cc)
    {
        if (cc == null)
            return;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        Object.DestroyImmediate(cc.gameObject);
    }

    private static int SlotOf(CharacterController c, ItemData item)
    {
        var inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        if (inv == null || inv.GeneralSlots == null)
            return -1;
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (ReferenceEquals(inv.GeneralSlots[i], item))
                return i;
        return -1;
    }

    private static int AddItem(CharacterController c, ItemData item)
    {
        var inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        Assert(inv != null && item != null, c.Stats.CharacterName + " takes " + (item != null ? item.Name : "a missing item"));
        if (inv == null || item == null)
            return -1;
        bool added = inv.AddItem(item);
        Assert(added, c.Stats.CharacterName + " has room for " + item.Name);
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == item.Id)
                return i;
        return -1;
    }
}
}
#endif
