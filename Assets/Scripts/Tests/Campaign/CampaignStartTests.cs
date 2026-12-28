#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// What a campaign starts with (gameplay loop step 20; PHB p.111, readings R32 and R33): the gold of the packages or the
/// rolled gold in the party's one purse and nothing else, a stash that no screen and no stage after a fight fills, packages
/// that a party can fight with, and casters without their component kit named before the first fight. The skirmish keeps its
/// 1,000 gp, its stocked stash and the classes' own kits. Everything goes through the buttons or
/// CharacterCreationUI.CompleteWithParty; the creation step itself is in CampaignCreationTests. Play only (a scene
/// GameManager, grid and canvas): the party slots hold the suite's own characters, session and screens are put back.
/// </summary>
public static class CampaignStartTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMPAIGN START TESTS (gameplay loop step 20, ITM-489) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Campaign start tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() =>
            {
                TestSession(gm);
                CampaignStateTests.WithParty(gm, party => TestPackages(gm, party));
                CampaignStateTests.WithParty(gm, party => TestStashStaysEmpty(gm, party));
                CampaignStateTests.WithParty(gm, party => TestRolledGold(gm, party));
                CampaignStateTests.WithParty(gm, party => TestSkirmish(gm, party));
            }));
            Assert(gm.PartyGold == 1000, "The harness starts over with the skirmish's gold", $"({gm.PartyGold} gp)");
            Random.state = dice;
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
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

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>A mouse click on the newest shown button of that name, or the one <paramref name="which"/> accepts.</summary>
    private static void Click(GameManager gm, string name, Func<Button, bool> which = null)
    {
        Button button = gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false).LastOrDefault(b => b.name == name && (which == null || which(b)));
        if (button == null || !button.interactable)
            Assert(false, $"The button {name} can be pressed", button == null ? "(not shown)" : "(greyed out)");
        else
            button.onClick.Invoke();
    }

    private static void Begin(GameManager gm, SessionMode mode)
    {
        gm.StartNewPartyAfterDefeat();
        Click(gm, mode == SessionMode.Campaign ? "NewCampaign" : "Skirmish");
    }

    /// <summary>Runs <paramref name="act"/> with every die at its highest or lowest and returns how many of them were for starting gold.</summary>
    private static int WithDice(bool highest, Action act)
    {
        int gold = 0;
        Func<int, string, int, int> before = ScenarioHooks.RollFilter;
        ScenarioHooks.RollFilter = (sides, context, natural) =>
        {
            if (context != null && context.StartsWith("Starting", StringComparison.Ordinal))
                gold++;
            return highest ? sides : 1;
        };
        try
        {
            act();
        }
        finally
        {
            ScenarioHooks.RollFilter = before;
        }
        return gold;
    }

    /// <summary>From the encounter list to the screen before the fight.</summary>
    private static void OpenHub(GameManager gm)
    {
        Click(gm, "Preset_goblin_raiders");
        Click(gm, "Footer_Select");
    }

    private static string HubLines(GameManager gm)
        => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).LastOrDefault(t => t.name == "SpellStatusText")?.text ?? "(the screen is shut)";

    private static bool Carries(CharacterController c, string itemId)
        => c.GetInventoryData().GeneralSlots.Any(i => i != null && i.Id == itemId);

    private static CharacterCreationData Rolled(string className)
    {
        CharacterCreationData data = ReadyMadeCharacters.Get(className, 1);
        data.TakeRolledGold();
        return data;
    }

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestSession(GameManager gm)
    {
        gm.PartyGold = 7;
        gm.BeginSession(SessionMode.Campaign);
        Assert(gm.Campaign.Purse.Copper == 0 && gm.Campaign.StartingGold == 0 && gm.PartyStash.Count == 0 && gm.Campaign.StashSeeded, "A new campaign has an empty purse and an empty stash",
            $"({gm.PartyGold} gp, {gm.PartyStash.Count} items)");
        gm.Campaign.EnsureStash();
        Assert(gm.PartyStash.Count == 0, "which nothing fills", $"({gm.PartyStash.Count} items)");
        gm.BeginSession(SessionMode.Skirmish);
        gm.Campaign.EnsureStash();
        Assert(gm.PartyGold == 1000 && gm.PartyStash.Count > 0, "A skirmish after it has 1,000 gp and the default stash", $"({gm.PartyGold} gp, {gm.PartyStash.Count} items)");
    }

    /// <summary>Play Now!: fighter 4d4, rogue 4d4, cleric 1d4, wizard 3d6 (PHB p.38, p.51, p.33, p.58).</summary>
    private static void TestPackages(GameManager gm, CharacterController[] party)
    {
        foreach (bool highest in new[] { false, true })
        {
            Begin(gm, SessionMode.Campaign);
            int dice = WithDice(highest, () => Click(gm, "VeryQuickStartBtn"));
            int want = highest ? 16 + 16 + 4 + 18 : 12;
            Assert(dice == 12 && gm.Campaign.Purse.Copper == want * 100, $"The purse holds the gold of the four packages, {want} gp, and nothing else", $"({dice} dice, {gm.Campaign.Purse.Copper} cp)");
        }
        Assert(party.All(c => c.Stats.OwnPurse.Copper == 0 && PurseOf.Of(c.Stats) == gm.Campaign.Purse), "Nobody has money of his own; all pay from the party's purse (R32)");

        string[] armor = { ItemIDs.SCALE_MAIL, ItemIDs.LEATHER_ARMOR, ItemIDs.SCALE_MAIL, null };
        string[] weapon = { ItemIDs.LONGSWORD, ItemIDs.SHORT_SWORD, ItemIDs.MACE_HEAVY, ItemIDs.QUARTERSTAFF };
        for (int i = 0; i < party.Length; i++)
        {
            global::Inventory inv = party[i].GetInventoryData();
            Assert(inv.RightHandSlot?.Id == weapon[i] && inv.ArmorRobeSlot?.Id == armor[i] && party[i].GetEquippedMainWeapon()?.Id == weapon[i],
                $"{party[i].Stats.CharacterName} has his package's weapon in hand and its armor on", $"({inv.RightHandSlot?.Id}, {inv.ArmorRobeSlot?.Id})");
        }
        Assert(party.Take(3).All(c => c.Stats.ArmorBonus > 0) && party.All(c => SpellComponentKit.Missing(c.Stats, c.GetInventoryData()).Count == 0), "The armor counts, and no caster lacks a component");
        Assert(!party.Any(c => Carries(c, ItemIDs.POTION_HEALING)), "No free potion is left (the fighter's class kit has two)");
    }

    /// <summary>Every screen and stage that asks for the stash to be there (GameManager.EnsurePartyStashInitialized).</summary>
    private static void TestStashStaysEmpty(GameManager gm, CharacterController[] party)
    {
        Begin(gm, SessionMode.Campaign);
        Click(gm, "VeryQuickStartBtn");
        long gold = gm.Campaign.Purse.Copper;
        var filled = new List<string>();
        void Look(string where)
        {
            if (gm.PartyStash.Count > 0 || gm.Campaign.Purse.Copper != gold)
                filled.Add($"{where}: {gm.PartyStash.Count} items, {gm.Campaign.Purse.Copper} cp");
        }

        Look("encounter list");
        OpenHub(gm);
        Look("hub");
        Assert(HubLines(gm).Contains("Theron") && !HubLines(gm).Contains(": no "), "No caster with a package is said to lack something", HubLines(gm));
        Click(gm, "InventoryButton");
        Look("inventory");
        Click(gm, "Footer_Back to Hub");
        Look("hub after the inventory");
        Click(gm, "StoreButton");
        Look("store");
        Click(gm, "BackButton");
        Click(gm, "BackButton");
        Assert(gm.WaitingForEncounterSelection && !gm.WaitingForPreCombatInventory, "Back leads to the encounter list again");
        Look("encounter list again");

        var decider = new CampaignStateTests.YesDecider();
        gm.Harness_RunPostFight(new PostFightContext { Fighters = party.ToList() }, decider);
        Assert(decider.Finished && gm.Campaign.RestsTaken == 1, "A won fight with loot, XP and rest");
        Look("after a won fight");
        Assert(filled.Count == 0, "The stash stays empty and the purse as it was through all of it", string.Join("; ", filled));
    }

    private static void TestRolledGold(GameManager gm, CharacterController[] party)
    {
        Begin(gm, SessionMode.Campaign);
        CharacterCreationData[] records = null;
        int dice = WithDice(true, () => records = new[] { "Cleric", "Druid", "Sorcerer", "Fighter" }.Select(Rolled).ToArray());
        Assert(dice == 5 + 2 + 3 + 6 && string.Join(", ", records.Select(r => r.StartingGold)) == "200, 80, 120, 240", "Each rolls his class's dice (PHB p.111)",
            $"({dice} dice; {string.Join(", ", records.Select(r => r.StartingGold))})");
        int again = WithDice(false, () =>
        {
            foreach (CharacterCreationData record in records)
            {
                record.TakePackage(StartingKits.For(record.ClassName)[0].Id);
                record.TakeRolledGold();
            }
            gm.CharacterCreationUI.CompleteWithParty(records, "CampaignStartTests");
        });
        Assert(again == 0 && gm.Campaign.Purse.Copper == 640 * 100, "A changed mind rolls nothing again, and the purse holds the sum", $"({again} dice, {gm.PartyGold} gp)");
        Assert(gm.PartyStash.Count == 0 && party.All(c => c.GetInventoryData().GeneralSlots.All(i => i == null) && c.GetInventoryData().RightHandSlot == null), "and nobody has anything else");

        OpenHub(gm);
        string lines = HubLines(gm);
        string[] names = party.Select(c => c.Stats.CharacterName).ToArray();
        Assert(LineOf(lines, names[0]).Contains("no Spell Component Pouch, no Wooden Holy Symbol") && LineOf(lines, names[1]).Contains("no Spell Component Pouch, no Holly and Mistletoe")
               && LineOf(lines, names[2]).Contains("no Spell Component Pouch") && LineOf(lines, names[3]) == "", "The screen before the fight names what the cleric, the druid and the sorcerer lack (R33)", lines);

        Click(gm, "StoreButton");
        foreach (string name in new[] { "Spell Component Pouch", "Holly and Mistletoe" })
            Click(gm, "BuyBtn", b => b.transform.parent.GetComponentsInChildren<Text>().Any(t => t.text.Trim() == name));
        Assert(gm.PartyGold == 635 && string.Join(", ", gm.PartyStash.GetItems().Select(i => i.Id)) == ItemIDs.COMPONENT_SPELL_POUCH + ", " + ItemIDs.HOLLY_AND_MISTLETOE,
            "What is bought lands in the stash: the pouch for 5 gp, the sprigs for nothing (PHB p.130)", $"({gm.PartyGold} gp; {string.Join(", ", gm.PartyStash.GetItems().Select(i => i.Id))})");
        Click(gm, "BackButton");
        Assert(LineOf(HubLines(gm), names[1]).Contains("no Holly and Mistletoe"), "In the stash it serves nobody", HubLines(gm));
        foreach (string id in new[] { ItemIDs.COMPONENT_SPELL_POUCH, ItemIDs.HOLLY_AND_MISTLETOE })
            if (gm.PartyStash.TryRemoveFirstById(id, out ItemData item))
                party[1].GetInventoryData().AddItem(item);
        Click(gm, "StoreButton");
        Click(gm, "BackButton");
        Assert(!LineOf(HubLines(gm), names[1]).Contains("no ") && LineOf(HubLines(gm), names[0]).Contains("no "), "The druid who carries both is no longer named", HubLines(gm));
        Click(gm, "BackButton");

        Begin(gm, SessionMode.Campaign);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Cleric", "Druid", "Wizard", "Sorcerer" }.Select(Rolled).ToArray(), "CampaignStartTests");
        OpenHub(gm);
        Canvas.ForceUpdateCanvases();
        Text box = gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).Last(t => t.name == "SpellStatusText");
        Assert(box.text.Split('\n').Length == 5 && box.cachedTextGenerator.characterCountVisible >= box.text.Length, "Four casters who all lack something fit into the box",
            $"({box.cachedTextGenerator.characterCountVisible} of {box.text.Length} characters, size {box.cachedTextGenerator.fontSizeUsedForBestFit}) {box.text}");
        Click(gm, "BackButton");

        WithDice(true, () => gm.Harness_SetupPartyFromCreation(new[] { Rolled("Paladin"), Rolled("Ranger") }));
        Assert(party.Take(2).All(c => c.GetInventoryData().GeneralSlots.All(i => i == null) && SpellComponentKit.Missing(c.Stats, c.GetInventoryData()).Count == 0),
            "A 1st-level paladin or ranger casts nothing yet and lacks nothing (PHB p.44, p.48)");
    }

    private static string LineOf(string lines, string name) => lines.Split('\n').FirstOrDefault(l => l.Contains(name + ":")) ?? "";

    private static void TestSkirmish(GameManager gm, CharacterController[] party)
    {
        Begin(gm, SessionMode.Campaign);
        Click(gm, "VeryQuickStartBtn");
        Begin(gm, SessionMode.Skirmish);
        int dice = WithDice(true, () => Click(gm, "VeryQuickStartBtn"));
        Assert(dice == 0 && gm.Campaign.Purse.Copper == 1000 * 100, "A skirmish party has 1,000 gp and rolls no gold", $"({dice} dice, {gm.PartyGold} gp)");
        int potions = gm.PartyStash.GetItems().Count(i => i.Id == ItemIDs.POTION_CURE_LIGHT_WOUNDS);
        Assert(gm.PartyStash.Count == 47 && potions == 30, "and the stocked stash", $"({gm.PartyStash.Count} items, {potions} potions)");
        Assert(gm.CharacterCreationUI.CreatedCharacters.All(r => r.Kit == KitKind.Legacy) && Carries(party[0], ItemIDs.POTION_HEALING) && !Carries(party[0], ItemIDs.BACKPACK),
            "and the classes' own kits");
    }
}
}
#endif
