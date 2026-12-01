#if UNITY_EDITOR
using System.Collections.Generic;
using DND35.AI.Personality;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 15 step 15 (b15-potions; DC4, R11, R13, Q6 default; AI-009 narrowed; docs/designs/npc_spellcasting_batch15.md):
/// the AI consumable chooser (AiConsumableChooser), which replaced AIConsumableManager. Pure parts: the 40% threshold
/// (whole-number exact for every maximum from 1 to 60), the attacks of opportunity in expected hit points at batch 14's
/// AoOCost prices (none, neutral, Against, Insist, Forbid), the drink test (healing net of the AoOs against the best
/// attack; a castable self-heal or an item refusal first), the administer test, and the healing estimates (a potion of
/// cure light wounds at caster level 1 is 1d8+1, a HealHP potion its dice, a flat legacy potion its amount; nothing for
/// an undead or a construct, PHB p.215, R11; capped at the hit points lacking; the best potion by useful healing, the
/// smaller one on a tie). Play mode only (a scene GameManager; skipped otherwise): goblins spawned off the grid, one
/// drinking at 40% and not above it, an incorporeal one refused by the shared gate (GameManager.ItemManipulationConditionRefusal
/// and the use-item entry's disabled reason, which the PC's Use Item button reads; DMG p.229, p.295) and never choosing a
/// drink, a zombie with a cure potion not drinking it, and one administering to an unconscious goblin beside it (DMG
/// p.229), retrieving a stored potion first (no full-round action needed yet) and needing the full-round action once it
/// is in hand. Either mode.
/// </summary>
public static class AiConsumableChooserTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== AI CONSUMABLE CHOOSER TESTS (batch 15 step 15) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        ItemDatabase.Init();
        NPCDatabase.Init();

        TestThreshold();
        TestAoOCost();
        TestDrinkTest();
        TestAdministerTest();
        TestSpellOutcomeValue();
        TestHealingEstimates();

        if (GameManager.Instance != null)
        {
            TestDrinkChoice(GameManager.Instance);
            TestIncorporeal(GameManager.Instance);
            TestUndeadDrinker(GameManager.Instance);
            TestAdministerChoice(GameManager.Instance);
            TestAdministerUnderSpell(GameManager.Instance);
        }
        else
        {
            Debug.Log("  SKIP: the spawned-creature choices (no scene GameManager; they run in the Play pass)");
        }

        Debug.Log($"====== AI Consumable Chooser Results: {_passed} passed, {_failed} failed ======");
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

    private static void TestThreshold()
    {
        CharacterStats s = TestHelpers.CreateStats(name: "Threshold");
        bool allAt = true, allAbove = true;
        string detail = string.Empty;
        for (int max = 1; max <= 60; max++)
        {
            int at = max * 2 / 5;
            // Exactly at or below 40%: at * 5 <= max * 2; one more point is above it.
            bool atOk = ThresholdFor(s, max, at);
            bool aboveOk = !ThresholdFor(s, max, at + 1);
            if (!atOk || !aboveOk)
                detail += $" max {max}: at {at} {atOk}, {at + 1} {aboveOk};";
            allAt &= atOk;
            allAbove &= aboveOk;
        }
        Assert(allAt, "DC4: at 40% of maximum hit points (rounded down) the drink threshold is met, maxima 1-60", detail);
        Assert(allAbove, "DC4: one hit point above 40% it is not met, maxima 1-60", detail);
        Assert(Mathf.Approximately(AiConsumableChooser.DrinkThresholdFraction, 0.4f), "Q6 default: the threshold is fixed at 40%");
        Assert(!AiConsumableChooser.AtOrBelowThreshold(null), "No stats: no threshold");
    }

    /// <summary>The threshold of a creature with <paramref name="max"/> maximum and <paramref name="current"/> current hit points.</summary>
    private static bool ThresholdFor(CharacterStats s, int max, int current)
    {
        int delta = max - s.TotalMaxHP;
        if (delta != 0)
            s.AdjustMaxHP(delta);
        s.CurrentHP = current;
        return s.TotalMaxHP == max && AiConsumableChooser.AtOrBelowThreshold(s);
    }

    private static void TestAoOCost()
    {
        var none = new List<float>();
        var two = new List<float> { 3f, 1.5f };
        Assert(AiConsumableChooser.AoOHitPointCost(2f, none) == 0f, "No provoker: the AoOs cost nothing");
        Assert(Mathf.Approximately(AiConsumableChooser.AoOHitPointCost(AiBlend.AoOForCeiling, two), 4.5f),
            "The neutral price (2) counts each provoker's expected damage once (3 + 1.5 = 4.5)");
        Assert(Mathf.Approximately(AiConsumableChooser.AoOHitPointCost(AiBlend.AoOAgainstFloor, two), 13.5f),
            "Against (6) counts it three times (13.5)");
        Assert(AiConsumableChooser.AoOHitPointCost(0f, two) == 0f, "Insist (0): the AoOs cost nothing");
        Assert(AiConsumableChooser.AoOHitPointCost(AiBlend.AoOForbidPrice, two) == AiBlend.AoOForbidPrice
               && AiConsumableChooser.AoOHitPointCost(5000f, two) == AiBlend.AoOForbidPrice,
            "Forbid (1000 or more): a flat 1000 whenever anyone threatens");
        Assert(AiConsumableChooser.AoOHitPointCost(AiBlend.AoOForbidPrice, none) == 0f, "Forbid with no provoker costs nothing");
        Assert(AiConsumableChooser.AoOHitPointCost(2f, new List<float> { -4f, 2f }) == 2f, "A negative estimate counts as 0");
    }

    private static void TestDrinkTest()
    {
        Assert(AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1f, out string why) && why.Contains(">"),
            "5.5 healing, no AoO, beats a 1-point attack", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 5.5f, out why), "A tie keeps the attack", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 5f, 1f, out why),
            "AoOCost: 5.5 healing less 5 of AoOs (0.5) does not beat a 1-point attack", why);
        Assert(AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 4f, 1f, out why), "5.5 less 4 (1.5) beats 1", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, AiBlend.AoOForbidPrice, 0f, out why),
            "A Forbid price never drinks while threatened", why);
        Assert(!AiConsumableChooser.DrinkBeats(false, false, null, 5.5f, 0f, 0f, out why) && why.Contains("40%"),
            "Above the threshold: no drink", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, true, null, 5.5f, 0f, 0f, out why) && why.Contains("castable"),
            "A castable self-heal comes first: no drink", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, "Incorporeal creatures cannot manipulate objects", 5.5f, 0f, 0f, out why)
               && why.StartsWith("Incorporeal"), "An item refusal (incorporeal) bars the drink", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 0f, 0f, 0f, out why), "No healing: no drink", why);

        // The best castable spell (batch 15 follow-up, AI-101): the drink must beat it too, on the same scale.
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1.75f, 26f, "Dimension Door", out why)
               && why.Contains("<= spell Dimension Door 26"),
            "AI-101: a castable spell worth more than the drink (Dimension Door 26 against 5.5) keeps the caster from drinking, and the reason names it", why);
        Assert(AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1.75f, 2f, "Ray of Frost", out why)
               && why.Contains("> spell Ray of Frost 2"),
            "AI-101: a weaker spell (2 against 5.5) still drinks, and the reason names the spell", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1f, 5.5f, "Tie Spell", out why), "A tie keeps the spell", why);
        Assert(AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1f, 0f, null, out why) && !why.Contains("spell"),
            "No castable spell (no name): only the attack is weighed", why);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 6f, 1f, "Ray of Frost", out why),
            "A drink that loses to the attack loses whatever the spell", why);
    }

    private static void TestAdministerTest()
    {
        Assert(AiConsumableChooser.AdministerAllowed(true, false, null, 5.5f, 0f, out string why), "An unconscious ally beside it gets the potion", why);
        Assert(!AiConsumableChooser.AdministerAllowed(false, false, null, 5.5f, 0f, out why), "Not unconscious or not beside it: no administer", why);
        Assert(!AiConsumableChooser.AdministerAllowed(true, true, null, 5.5f, 0f, out why) && why.Contains("castable"),
            "A castable cure comes first: no administer", why);
        Assert(!AiConsumableChooser.AdministerAllowed(true, false, "Pinned", 5.5f, 0f, out why), "An item refusal bars it", why);
        Assert(!AiConsumableChooser.AdministerAllowed(true, false, null, 5.5f, 6f, out why), "AoOs above the healing bar it", why);
        Assert(!AiConsumableChooser.AdministerAllowed(true, false, null, 0f, 0f, out why), "No healing: no administer", why);

        // The spell that already kept the user from drinking (AI-101 review): the administer must beat it too.
        Assert(!AiConsumableChooser.AdministerAllowed(true, false, null, 5.5f, 0f, 20f, "Dimension Door", out why)
               && why.Contains("<= spell Dimension Door 20"),
            "AI-101 review: a spell worth more than the administer (20 against 5.5) keeps it from administering, and the reason names it", why);
        Assert(AiConsumableChooser.AdministerAllowed(true, false, null, 5.5f, 0f, 2f, "Ray of Frost", out why)
               && why.Contains("> spell Ray of Frost 2"),
            "AI-101 review: an administer worth more than the spell is still given", why);
        Assert(!AiConsumableChooser.AdministerAllowed(true, false, null, 5.5f, 0f, 5.5f, "Tie Spell", out why), "A tie keeps the spell", why);
    }

    /// <summary>
    /// A spell's value against a potion (batch 15 follow-up, AI-101 review): its outcome terms only
    /// (SpellScoreTerms.OutcomeValue), without the preference terms that rank one spell against another.
    /// </summary>
    private static void TestSpellOutcomeValue()
    {
        foreach (string pref in new[] { "school", "single", "buildup", "counter", "conserve", "utility", "role", "domain", "components", "bard", "druid" })
            Assert(SpellScoreTerms.IsPreference(pref), pref + " is a preference term");
        foreach (string outcome in new[] { "effect", "finish", "selfheal", "escape", "threatened", "item", "summon", "metamagic", "noeffect", "untraced" })
            Assert(!SpellScoreTerms.IsPreference(outcome), outcome + " is an outcome term");

        // A profiled wizard's Ray of Frost (1d3 on a ranged touch): about 1.75 of effect and 12.25 of preferences (an
        // Evocation school term and the single-target term) score 14, the scenario's figure; against a potion it is 1.75.
        var ray = new SpellScoreTerms();
        ray.Add("effect", 1.75f, "1d3 x hit");
        ray.Add("school", 8.25f, "Evocation");
        ray.Add("single", 4f, "prefers single targets");
        float rayValue = SpellScoreTerms.OutcomeValue(ray.Total, ray);
        Assert(Mathf.Approximately(ray.Total, 14f) && Mathf.Approximately(rayValue, 1.75f),
            "AI-101 review: Ray of Frost scoring 14 is worth its effect, 1.75, against a potion", ray.Describe() + " -> " + rayValue);
        Assert(AiConsumableChooser.DrinkBeats(true, false, null, 5.5f, 0f, 1f, rayValue, "Ray of Frost", out string why),
            "AI-101 review: a potion of cure light wounds (5.5) beats that Ray of Frost", why);

        // Dimension Door in danger: the escape term (30 at 25% of its hit points) is an outcome and stays.
        var door = new SpellScoreTerms();
        door.Add("escape", 30f, "danger");
        door.Add("school", 3.2f, "Conjuration");
        float doorValue = SpellScoreTerms.OutcomeValue(door.Total, door);
        Assert(Mathf.Approximately(doorValue, 30f), "Dimension Door's escape term is kept (30)", door.Describe() + " -> " + doorValue);
        Assert(!AiConsumableChooser.DrinkBeats(true, false, null, 18.5f, 0f, 1f, doorValue, "Dimension Door", out why),
            "AI-101: even a potion of cure serious wounds (18.5) loses to the escape", why);
        Assert(Mathf.Approximately(SpellScoreTerms.OutcomeValue(9f, null), 9f), "No collected terms: the full score");
    }

    private static void TestHealingEstimates()
    {
        ItemData clw = ItemDatabase.CloneItem(ItemID.PotionCureLightWounds);
        ItemData healHp = HealHpPotion(4, 4, 4);
        var flat = new ItemData { Id = "chooser_test_flat", Name = "Test Flat Potion", Type = ItemType.Consumable, IsPotion = true, HealAmount = 7 };
        ItemData shield = ItemDatabase.CloneItem(ItemID.PotionShieldOfFaith);
        var scroll = new ItemData { Id = "chooser_test_scroll", Name = "Test Scroll", Type = ItemType.Consumable, IsScroll = true,
            ConsumableEffect = ConsumableEffectType.SpellEffect, ConsumableSpellName = SpellNames.CURE_LIGHT_WOUNDS };

        CharacterStats living = TestHelpers.CreateStats(name: "Living");
        living.CurrentHP = 1;
        CharacterStats undead = TestHelpers.CreateStats(name: "Undead");
        undead.CreatureType = "Undead";
        undead.CurrentHP = 1;
        CharacterStats construct = TestHelpers.CreateStats(name: "Construct");
        construct.CreatureType = "Construct";
        construct.CurrentHP = 1;

        Assert(clw != null && Mathf.Approximately(AiConsumableChooser.ExpectedHealing(clw, living), 5.5f),
            "A potion of cure light wounds heals 1d8+1 = 5.5 at caster level 1 (DMG p.229)", clw != null ? AiConsumableChooser.ExpectedHealing(clw, living).ToString() : "no item");
        Assert(Mathf.Approximately(AiConsumableChooser.ExpectedHealing(healHp, living), 14f), "A 4d4+4 HealHP potion heals 14");
        Assert(Mathf.Approximately(AiConsumableChooser.ExpectedHealing(flat, living), 7f), "A legacy flat potion heals its amount");
        Assert(shield != null && !AiConsumableChooser.IsHealingPotion(shield) && AiConsumableChooser.ExpectedHealing(shield, living) == 0f,
            "A potion of shield of faith is no healing potion");
        Assert(!AiConsumableChooser.IsHealingPotion(scroll), "A scroll of cure light wounds is no potion (scrolls are step 16's)");
        Assert(AiConsumableChooser.ExpectedHealing(clw, undead) == 0f && AiConsumableChooser.ExpectedHealing(healHp, undead) == 0f,
            "R11: a cure potion does not heal an undead (it harms it, PHB p.215)");
        Assert(AiConsumableChooser.ExpectedHealing(clw, construct) == 0f, "A cure potion does nothing to a construct (PHB p.215)");

        int lacking = living.TotalMaxHP - living.CurrentHP;
        living.CurrentHP = living.TotalMaxHP - 3;
        Assert(Mathf.Approximately(AiConsumableChooser.UsefulHealing(clw, living), 3f), "Useful healing is capped at the hit points lacking (3)",
            AiConsumableChooser.UsefulHealing(clw, living).ToString());
        living.CurrentHP = living.TotalMaxHP;
        Assert(AiConsumableChooser.UsefulHealing(clw, living) == 0f, "At full hit points a potion is worth nothing");
        living.ApplyNonlethalDamage(4);
        Assert(Mathf.Approximately(AiConsumableChooser.UsefulHealing(clw, living), 4f),
            "At full hit points with 4 nonlethal damage the potion is worth 4 (healing removes nonlethal damage, PHB p.146)",
            AiConsumableChooser.UsefulHealing(clw, living).ToString());
        living.ClearNonlethalDamage();
        living.CurrentHP = living.TotalMaxHP - lacking;
    }

    // ── Spawned creatures (Play mode) ───────────────────────────────────

    private static void TestDrinkChoice(GameManager gm)
    {
        CharacterController gob = Spawn(gm, "goblin", new Vector2Int(-64, -64));
        try
        {
            if (gob == null)
                return;
            int index = AddItem(gob, ItemDatabase.CloneItem(ItemID.PotionCureLightWounds));
            var all = new List<CharacterController> { gob };
            int max = gob.Stats.TotalMaxHP;

            SetHp(gob, max);
            Assert(AiConsumableChooser.Choose(gob, gm, all, out string why) == null, "A goblin at full hit points drinks nothing", why);
            SetHp(gob, max * 2 / 5 + 1);
            Assert(AiConsumableChooser.Choose(gob, gm, all, out why) == null && why.Contains("40%"),
                "A goblin one point above 40% drinks nothing", $"{gob.Stats.CurrentHP}/{max}: {why}");
            SetHp(gob, Mathf.Max(1, max * 2 / 5));
            AiConsumableChoice choice = AiConsumableChooser.Choose(gob, gm, all, out why);
            Assert(choice != null && choice.Use == AiConsumableUse.Drink && choice.Recipient == gob && choice.InventoryIndex == index
                   && choice.Variant == null && choice.AttackValue == 0f && choice.AoOCost == 0f,
                "A goblin at 40% with no foe in reach drinks its potion (no AoO, no attack given up)", why);

            // The best castable spell's probe (batch 15 follow-up, AI-101; AIService.BestSpellValueThisTurn in play).
            int probes = 0;
            AiConsumableChooser.BestSpellProbe strong = (CharacterController c, out string n) => { probes++; n = "Strong Spell"; return 20f; };
            AiConsumableChooser.BestSpellProbe weak = (CharacterController c, out string n) => { probes++; n = "Weak Spell"; return 1f; };
            AiConsumableChooser.BestSpellProbe none = (CharacterController c, out string n) => { probes++; n = null; return 0f; };
            choice = AiConsumableChooser.Choose(gob, gm, all, out why, strong);
            Assert(choice == null && why.Contains("<= spell Strong Spell 20"),
                "AI-101: a castable spell worth more than the drink keeps it from drinking; the reason names the spell", why);
            choice = AiConsumableChooser.Choose(gob, gm, all, out why, weak);
            Assert(choice != null && choice.Use == AiConsumableUse.Drink && choice.SpellName == "Weak Spell"
                   && Mathf.Approximately(choice.SpellValue, 1f) && why.Contains("> spell Weak Spell 1"),
                "AI-101: a weaker spell still drinks; the choice carries the spell it was weighed against", why);
            choice = AiConsumableChooser.Choose(gob, gm, all, out why, none);
            Assert(choice != null && choice.SpellName == null && choice.SpellValue == 0f, "AI-101: no castable spell still drinks", why);
            SetHp(gob, max);
            probes = 0;
            AiConsumableChooser.Choose(gob, gm, all, out why, strong);
            Assert(probes == 0, "Above the threshold the spell list is not scored (the probe runs only when the drink beats the attack)",
                probes + " probes");
            SetHp(gob, Mathf.Max(1, max * 2 / 5));

            // Two potions: the more useful one, then the smaller on a tie.
            int big = AddItem(gob, HealHpPotion(4, 4, 4));
            SetHp(gob, 1);
            int best = AiConsumableChooser.BestHealingPotion(gob, gob.Stats, out float useful);
            bool bigWins = gob.Stats.TotalMaxHP - 1 > 5.5f;
            Assert(best == (bigWins ? big : index), "The best potion heals the most the drinker can take, the smaller on a tie",
                $"best {best}, cure {index}, big {big}, useful {useful}, lacking {gob.Stats.TotalMaxHP - 1}");

            // The use's actions: a stored potion needs its move action to retrieve it and still drink.
            gob.Actions.UseMoveAction();
            Assert(AiConsumableChooser.ChooseDrink(gob, gm, all, out why) == null,
                "With the move action spent a stored potion is not chosen (it could not be drunk this turn)", why);

            // A disabled or staggered creature has a single action (PHB p.145-146): a stored potion's retrieval is the whole
            // turn, so no drink is weighed; a potion already in hand is drunk with that action.
            gob.Actions.Reset();
            gob.Actions.SingleActionOnly = true;
            Assert(AiConsumableChooser.ChooseDrink(gob, gm, all, out why) == null && why.Contains("single action"),
                "A creature limited to a single action does not pick a stored potion", why);
            gob.SetRetrievedItem(gob.InventoryComp.CharacterInventory.GeneralSlots[best >= 0 ? best : index]);
            Assert(AiConsumableChooser.ChooseDrink(gob, gm, all, out why) != null,
                "A creature limited to a single action drinks a potion already in hand", why);
            gob.ClearRetrievedItem();
            gob.Actions.Reset();
            gob.Actions.SingleActionOnly = false;
        }
        finally
        {
            Cleanup(gm, gob);
        }
    }

    private static void TestIncorporeal(GameManager gm)
    {
        CharacterController gob = Spawn(gm, "goblin", new Vector2Int(-60, -64));
        try
        {
            if (gob == null)
                return;
            AddItem(gob, ItemDatabase.CloneItem(ItemID.PotionCureLightWounds));
            SetHp(gob, 1);
            var all = new List<CharacterController> { gob };
            Assert(GameManager.ItemManipulationConditionRefusal(gob) == null && gm.GetUseItemDisabledReason(gob) == null,
                "A corporeal goblin may use its items");
            gob.ConfigureIncorporeal(true);
            string refusal = GameManager.ItemManipulationConditionRefusal(gob);
            Assert(refusal != null && refusal.StartsWith("Incorporeal"),
                "The shared gate refuses an incorporeal creature any item (DMG p.229, p.295)", refusal);
            string button = gm.GetUseItemDisabledReason(gob);
            Assert(button != null && button.StartsWith("Incorporeal"),
                "The use-item entry's disabled reason (the PC's Use Item button) refuses it too", button);
            Assert(!AiLegal.CanUse(gob, ActionIds.UseItem, gm), "The legal set refuses the use-item entry");
            Assert(AiConsumableChooser.Choose(gob, gm, all, out string why) == null && why.Contains("Incorporeal"),
                "An incorporeal creature at 40% chooses no potion", why);
        }
        finally
        {
            if (gob != null)
                gob.ConfigureIncorporeal(false);
            Cleanup(gm, gob);
        }
    }

    private static void TestUndeadDrinker(GameManager gm)
    {
        CharacterController zombie = Spawn(gm, "zombie_shambler", new Vector2Int(-56, -64));
        try
        {
            if (zombie == null)
                return;
            AddItem(zombie, ItemDatabase.CloneItem(ItemID.PotionCureLightWounds));
            SetHp(zombie, 1);
            Assert(AiConsumableChooser.Choose(zombie, gm, new List<CharacterController> { zombie }, out string why) == null,
                "R11: an undead at 40% drinks no cure potion (it would harm it)", why);
        }
        finally
        {
            Cleanup(gm, zombie);
        }
    }

    private static void TestAdministerChoice(GameManager gm)
    {
        CharacterController helper = Spawn(gm, "goblin", new Vector2Int(-52, -64));
        CharacterController patient = Spawn(gm, "goblin", new Vector2Int(-51, -64));
        CharacterController far = Spawn(gm, "goblin", new Vector2Int(-46, -64));
        try
        {
            if (helper == null || patient == null || far == null)
                return;
            int index = AddItem(helper, ItemDatabase.CloneItem(ItemID.PotionCureLightWounds));
            var all = new List<CharacterController> { helper, patient };

            Assert(AiConsumableChooser.Choose(helper, gm, all, out string why) == null, "A conscious ally gets no potion", why);

            SetHp(patient, -3);
            Assert(patient.IsUnconscious && !patient.IsDead, "The patient is unconscious at -3 hit points", patient.Stats.CurrentHP.ToString());
            AiConsumableChoice choice = AiConsumableChooser.Choose(helper, gm, all, out why);
            Assert(choice != null && choice.Use == AiConsumableUse.Administer && choice.Recipient == patient
                   && choice.InventoryIndex == index && choice.Variant == ItemUseRules.VariantAdminister,
                "An unconscious goblin beside it gets the potion (DMG p.229)", why);
            Assert(choice != null && Mathf.Approximately(choice.Healing, 5.5f), "Its value is the potion's healing (5.5)", choice != null ? choice.Healing.ToString() : "none");

            // A stored potion: retrieving it is a move action; the full round comes on a later turn.
            helper.Actions.UseStandardAction();
            Assert(AiConsumableChooser.Choose(helper, gm, all, out why) != null,
                "A stored potion is chosen with only the move action left (it is retrieved first)", why);
            if (index < 0)
                return;
            helper.SetRetrievedItem(helper.InventoryComp.CharacterInventory.GeneralSlots[index]);
            Assert(AiConsumableChooser.Choose(helper, gm, all, out why) == null,
                "A potion in hand needs the full-round action to be administered", why);
            helper.Actions.Reset();
            choice = AiConsumableChooser.Choose(helper, gm, all, out why);
            Assert(choice != null && choice.Use == AiConsumableUse.Administer && choice.Recipient == patient,
                "A potion in hand with the full-round action left is administered", why);
            helper.ClearRetrievedItem();

            // Knocked out by nonlethal damage at full hit points: the potion wakes it (healing removes nonlethal damage).
            SetHp(patient, patient.Stats.TotalMaxHP);
            patient.Stats.ApplyNonlethalDamage(patient.Stats.TotalMaxHP + 3);
            patient.SyncHPStateFromCurrentHP();
            choice = AiConsumableChooser.Choose(helper, gm, all, out why);
            Assert(patient.CurrentHPState == HPState.Unconscious && choice != null && choice.Recipient == patient && choice.Healing > 0f,
                "An ally knocked out by nonlethal damage at full hit points gets the potion", $"{patient.CurrentHPState}: {why}");
            patient.Stats.ClearNonlethalDamage();
            patient.SyncHPStateFromCurrentHP();

            // Asleep by a spell (the Unconscious condition, Sleep or Color Spray) and hurt: healing does not wake it.
            SetHp(patient, Mathf.Max(1, patient.Stats.TotalMaxHP - 3));
            patient.ApplyConditionDirect(CombatConditionType.Unconscious, 5, "Test");
            Assert(patient.IsUnconscious && AiConsumableChooser.Choose(helper, gm, all, out why) == null,
                "A hurt ally asleep by a spell gets no potion (healing would not wake it)", why);
            patient.RemoveConditionDirect(CombatConditionType.Unconscious);

            var farList = new List<CharacterController> { far, patient };
            SetHp(patient, -3);
            Assert(AiConsumableChooser.Choose(far, gm, farList, out why) == null, "An unconscious ally out of reach gets no potion", why);
        }
        finally
        {
            Cleanup(gm, helper);
            Cleanup(gm, patient);
            Cleanup(gm, far);
        }
    }

    /// <summary>
    /// AI-101 review: a helper at or below 40% whose spell kept it from drinking does not administer a weaker potion to an
    /// unconscious ally beside it instead; with a weaker spell it drinks itself first.
    /// </summary>
    private static void TestAdministerUnderSpell(GameManager gm)
    {
        CharacterController helper = Spawn(gm, "goblin", new Vector2Int(-40, -64));
        CharacterController patient = Spawn(gm, "goblin", new Vector2Int(-39, -64));
        try
        {
            if (helper == null || patient == null)
                return;
            AddItem(helper, ItemDatabase.CloneItem(ItemID.PotionCureLightWounds));
            var all = new List<CharacterController> { helper, patient };
            SetHp(helper, Mathf.Max(1, helper.Stats.TotalMaxHP * 2 / 5));
            SetHp(patient, -3);
            AiConsumableChooser.BestSpellProbe strong = (CharacterController c, out string n) => { n = "Strong Spell"; return 20f; };
            AiConsumableChooser.BestSpellProbe weak = (CharacterController c, out string n) => { n = "Weak Spell"; return 1f; };

            AiConsumableChoice choice = AiConsumableChooser.Choose(helper, gm, all, out string why, strong);
            Assert(choice == null && why.Contains("administer:") && why.Contains("<= spell Strong Spell 20"),
                "AI-101 review: a spell worth more than the drink keeps the helper from administering to an adjacent unconscious ally too", why);
            choice = AiConsumableChooser.Choose(helper, gm, all, out why, weak);
            Assert(choice != null && choice.Use == AiConsumableUse.Drink && choice.Recipient == helper,
                "With a weaker spell the hurt helper drinks first", why);
            choice = AiConsumableChooser.Choose(helper, gm, all, out why);
            Assert(choice != null && choice.Use == AiConsumableUse.Drink, "With no probe the hurt helper drinks first", why);
        }
        finally
        {
            Cleanup(gm, helper);
            Cleanup(gm, patient);
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static ItemData HealHpPotion(int count, int sides, int bonus) => new ItemData
    {
        Id = "chooser_test_healhp_" + count + "d" + sides, Name = "Test Potion of Healing", Type = ItemType.Consumable,
        Slot = EquipSlot.None, ConsumableEffect = ConsumableEffectType.HealHP, HealDiceCount = count, HealDiceSides = sides,
        HealBonus = bonus, IsPotion = true, PotionSpellLevel = 2, StackCount = 1
    };

    private static CharacterController Spawn(GameManager gm, string npcId, Vector2Int at)
    {
        NPCDefinition template = NPCDatabase.Get(npcId);
        Assert(template != null, npcId + " exists in NPCDatabase");
        if (template == null)
            return null;
        var go = new GameObject("AiConsumableChooserTest_" + npcId);
        CharacterController cc = go.AddComponent<CharacterController>();
        gm.InitializeNPCFromDefinition(cc, template.Clone(), at, null, null);
        var inv = cc.InventoryComp != null ? cc.InventoryComp.CharacterInventory : null;
        if (inv != null && inv.GeneralSlots != null)
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
                inv.GeneralSlots[i] = null;
        cc.Actions.Reset();
        return cc;
    }

    private static void Cleanup(GameManager gm, CharacterController cc)
    {
        if (cc == null)
            return;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        Object.DestroyImmediate(cc.gameObject);
    }

    private static int AddItem(CharacterController c, ItemData item)
    {
        var inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        Assert(inv != null && item != null, c.Stats.CharacterName + " takes " + (item != null ? item.Name : "a missing item"));
        if (inv == null || item == null)
            return -1;
        bool added = inv.AddItem(item);
        Assert(added, c.Stats.CharacterName + " has room for " + item.Name);
        // The pack may store a stack or a copy: the slot is the first one holding this item id.
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == item.Id)
                return i;
        return -1;
    }

    private static void SetHp(CharacterController c, int hp)
    {
        c.Stats.CurrentHP = hp;
        c.SyncHPStateFromCurrentHP();
    }
}
}
#endif
