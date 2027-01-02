#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Campaign;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Tests.UI
{
/// <summary>
/// The screen between the fights of a campaign (CampUI, GameManager.OpenCamp; gameplay loop step 23): its entries by kind, a
/// refused entry with its reason, the time left read off the clock, and every way out of every window opened from it, which
/// leads back to it and offers no start of the fight (a start button there would shut everything and leave an empty map).
/// The windows of the pre-combat hub still lead back to the hub and start the fight. Also a gnome who puts on armor in the
/// inventory window (UI-051). Everything goes through the buttons, the armor through the drag events. Play only (a scene
/// GameManager, grid and canvas): the party slots hold the suite's own characters, session and screens are put back.
/// </summary>
public static class CampFrameTests
{
    private static readonly string[] Casters = { "Fighter", "Rogue", "Cleric", "Wizard" };
    private static readonly string[] NoCasters = { "Fighter", "Rogue", "Monk", "Barbarian" };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMP FRAME TESTS (gameplay loop step 23, UI-051) ==========");

        TestContext();
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Camp frame tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
            {
                TestEntries(gm);
                TestRefusals(gm);
                TestWindowsLeadBack(gm);
                TestHubKeepsItsWindows(gm);
                TestGoOn(gm, party);
                TestEndCampaign(gm);
                TestSmallHeroWearsArmor(gm, party);
            })));
            Assert(!gm.WaitingForCamp && !gm.CampUI.IsOpen, "The screen is shut after the tests");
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

    private static IEnumerable<Button> Shown(GameManager gm) => gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false);

    /// <summary>A mouse click on the newest shown button of that name.</summary>
    private static void Click(GameManager gm, string name)
    {
        Button button = Shown(gm).LastOrDefault(b => b.name == name);
        if (button == null || !button.interactable)
            Assert(false, $"The button {name} can be pressed", button == null ? "(not shown)" : "(greyed out)");
        else
            button.onClick.Invoke();
    }

    private static string TextOf(GameManager gm, string name)
        => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).LastOrDefault(t => t.name == name)?.text ?? "(not shown)";

    private static string Entries(GameManager gm)
        => string.Join(", ", Shown(gm).Where(b => b.name.StartsWith("Camp_", StringComparison.Ordinal)).Select(b => b.name.Substring(5) + (b.interactable ? "" : " (refused)")));

    /// <summary>The buttons that start the fight from a window of the hub, those that are shown.</summary>
    private static string StartButtons(GameManager gm)
        => string.Join(", ", Shown(gm).Select(b => b.name).Where(n => n == "StartButton" || n == "Footer_Start Combat" || n == "StartEncounterBtn"));

    private static void NewParty(GameManager gm, SessionMode mode, params string[] classes)
    {
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(mode);
        gm.CharacterCreationUI.CompleteWithParty(classes.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "CampFrameTests");
        // Each test opens the screen it wants, not the campaign's first morning.
        gm.Harness_CloseScreensBetweenFights();
    }

    /// <summary>Opens the screen with two hours left, fight 2 of 3 to come; the result counts how often the player went on.</summary>
    private static Func<int> OpenCamp(GameManager gm, CampKind kind)
    {
        int gone = 0;
        gm.OpenCamp(new CampContext(gm.Campaign.Clock)
        {
            Kind = kind, EndsAt = gm.Campaign.Clock.Now + 1200, NextFight = new PartyIntel(), FightNumber = 2, FightsToday = 3
        }, () => gone++);
        return () => gone;
    }

    /// <summary>An entry of the test's own that takes time.</summary>
    private sealed class SlowEntry : ICampEntry
    {
        public string Id => "slow";
        public string Label(CampContext c) => "Take an hour";
        public string Refusal(CampContext c) => c.RefusalForTime(SpellDurationRules.RoundsPerHour);
        public void Open(CampContext c, Action back) => back();
    }

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestContext()
    {
        var clock = new CampaignClock();
        var c = new CampContext(clock) { Kind = CampKind.Break, EndsAt = 1200, NextFight = new PartyIntel(), FightNumber = 2, FightsToday = 3 };
        Assert(c.TimeLeft == 1200 && c.ClockLine == "Day 1, 7:00   |   Time left: 2 h", "The time and what is left of it", c.ClockLine);
        clock.Advance(240, TimeReason.Break);
        Assert(c.TimeLeft == 960 && c.ClockLine == "Day 1, 7:24   |   Time left: 1 h 36 min", "The clock goes on, and less is left", c.ClockLine);
        Assert(c.RefusalForTime(960) == null && c.RefusalForTime(961) != null, "What takes all the time left can be done, a round more cannot");
        clock.Advance(955, TimeReason.Break);
        Assert(CampContext.Words(c.TimeLeft) == "less than a minute", "Below a minute", CampContext.Words(c.TimeLeft));
        clock.Advance(100, TimeReason.Break);
        Assert(c.TimeLeft == 0 && c.RefusalForTime(0) == null && c.RefusalForTime(1) == "Takes less than a minute, and there is no time left.", "It never falls below zero", c.RefusalForTime(1));
        Assert(c.NextFightLine == "The next fight (fight 2 of 3): Nothing is known.", "Nothing is known of the next fight, but its number", c.NextFightLine);
    }

    private static void TestEntries(GameManager gm)
    {
        NewParty(gm, SessionMode.Campaign, Casters);
        foreach ((CampKind kind, string title, string entries) in new[]
        {
            (CampKind.Morning, "MORNING", "cast, items, treat (refused), armor, gear (refused), inventory, store, spells"),
            (CampKind.Break, "BETWEEN TWO FIGHTS", "cast, items, tend (refused), armor, gear (refused), inventory, store"),
            (CampKind.DayOff, "DAY OFF", "gear (refused), inventory, store, spells, crafting"),
        })
        {
            Func<int> gone = OpenCamp(gm, kind);
            Assert(gm.CampUI.IsOpen && gm.WaitingForCamp && TextOf(gm, "CampTitle") == title && Entries(gm) == entries, $"{kind}: {entries}", $"({TextOf(gm, "CampTitle")}; {Entries(gm)})");
            Assert(Shown(gm).Count(b => b.name == "CampGoOn") == 1 && StartButtons(gm) == "" && gone() == 0, $"{kind}: one button goes on, and none starts a fight", StartButtons(gm));
        }
        Assert(TextOf(gm, "CampClock").Contains("Time left: 2 h") && TextOf(gm, "CampNextFight").Contains("fight 2 of 3") && TextOf(gm, "CampNextFight").Contains("Nothing is known"),
            "The screen tells the time left and that nothing is known of fight 2 of 3", TextOf(gm, "CampClock") + "; " + TextOf(gm, "CampNextFight"));
        string party = TextOf(gm, "CampParty");
        Assert(gm.PCs.All(pc => party.Contains($"<b>{pc.Stats.CharacterName}</b>, {pc.Stats.ClassSummary}: {pc.Stats.CurrentHP} of {pc.Stats.TotalMaxHP} hp")) && party.Contains("Prepared"),
            "and the party with its hit points and its casters' spells", party);
        Assert(gm.GetComponent<InputService>().CurrentMode == InputService.InputMode.MenuOpen && gm.Harness_DumpState().Contains("waitingCamp=True"), "World input waits, and the state dump says why");
    }

    private static void TestRefusals(GameManager gm)
    {
        NewParty(gm, SessionMode.Campaign, NoCasters);
        OpenCamp(gm, CampKind.DayOff);
        Assert(Entries(gm) == "gear (refused), inventory, store, spells (refused), crafting (refused)", "Without casters neither spells nor crafting can be opened", Entries(gm));
        string Reason(string id) => Shown(gm).Last(b => b.name == "Camp_" + id).GetComponentInChildren<Text>().text;
        Assert(Reason("spells").Contains("Nobody in the party prepares spells.") && Reason("crafting").Contains("Nobody in the party has an item creation feat."),
            "and each says why", Reason("spells") + "; " + Reason("crafting"));

        var own = new GameObject("CampFrameTests").AddComponent<CampUI>();
        try
        {
            var c = new CampContext(gm.Campaign.Clock) { Kind = CampKind.Break, EndsAt = gm.Campaign.Clock.Now + 900 };
            own.Open(gm.StartMenuUI.transform, c, new ICampEntry[] { new SlowEntry() }, () => "", () => { });
            Assert(Entries(gm).EndsWith("slow", StringComparison.Ordinal), "An entry of one hour is open with an hour and a half left", Entries(gm));
            gm.Campaign.Clock.Advance(600, TimeReason.Break);
            Click(gm, "Camp_slow"); // comes back at once, and the screen reads the clock anew
            Assert(Entries(gm).EndsWith("slow (refused)", StringComparison.Ordinal) && Reason("slow").Contains("Takes 1 h, and there is 30 min left."), "and refused with its reason when half an hour is left", Reason("slow"));
        }
        finally
        {
            own.Harness_DestroyScreen();
            UnityEngine.Object.DestroyImmediate(own.gameObject);
        }
    }

    /// <summary>Every window, by every button that shuts it.</summary>
    private static void TestWindowsLeadBack(GameManager gm)
    {
        NewParty(gm, SessionMode.Campaign, Casters);
        Func<int> gone = OpenCamp(gm, CampKind.DayOff);
        void Visit(string entry, string exit, Func<bool> open)
        {
            Click(gm, "Camp_" + entry);
            string start = StartButtons(gm);
            Assert(open() && !gm.CampUI.IsOpen && gm.WaitingForCamp && start == "", $"{entry}: the window is open and cannot start the fight", $"(open {open()}, camp {gm.CampUI.IsOpen}; {start})");
            for (int i = 0; i < 9 && open(); i++) // the spell window goes from caster to caster
                Click(gm, exit);
            Assert(!open() && gm.CampUI.IsOpen && gm.WaitingForCamp && !gm.WaitingForPreCombatInventory && !(gm.PreCombatHubUI != null && gm.PreCombatHubUI.IsOpen) && gone() == 0,
                $"{entry}: {exit} leads back to the screen between fights", $"(open {open()}, camp {gm.CampUI.IsOpen}, hub flag {gm.WaitingForPreCombatInventory})");
        }

        Visit("inventory", "Footer_Back to Hub", () => gm.PreCombatInventoryUI.IsOpen);
        Visit("inventory", "CloseButton", () => gm.PreCombatInventoryUI.IsOpen);
        Visit("store", "BackButton", () => gm.StoreUI.IsOpen);
        Visit("spells", "BackToMenuBtn", () => gm.SpellPreparationUI.IsOpen);
        Visit("spells", "SkipCharacterBtn", () => gm.SpellPreparationUI.IsOpen);
        Visit("spells", "ConfirmBtn", () => gm.SpellPreparationUI.IsOpen);
        var workshop = new Func<bool>(() => gm.GetComponent<CraftingWorkshopUI>() is CraftingWorkshopUI w && w != null && w.IsOpen);
        Visit("crafting", "CloseButton", workshop);
        Visit("crafting", "BackButton", workshop);

        gm.Campaign.Clock.Advance(100, TimeReason.Break);
        Click(gm, "Camp_inventory"); // the store takes seconds to fill its list
        Click(gm, "CloseButton");
        Assert(TextOf(gm, "CampClock").Contains("Time left: 1 h 50 min"), "Back from a window the time is read anew", TextOf(gm, "CampClock"));
    }

    private static void TestHubKeepsItsWindows(GameManager gm)
    {
        OpenCamp(gm, CampKind.Break);
        Click(gm, "Camp_inventory"); // it remembers the screen between fights
        Click(gm, "CloseButton");
        NewParty(gm, SessionMode.Skirmish, Casters);
        gm.PromptEncounterSelection();
        Click(gm, "Preset_goblin_raiders");
        Click(gm, "Footer_Select");
        Assert(gm.PreCombatHubUI.IsOpen && gm.WaitingForPreCombatInventory && !gm.WaitingForCamp && !gm.CampUI.IsOpen, "The skirmish has its hub");
        foreach ((string button, string start, string exit) in new[]
        {
            ("InventoryButton", "Footer_Start Combat", "Footer_Back to Hub"), ("InventoryButton", "Footer_Start Combat", "CloseButton"),
            ("StoreButton", "StartButton", "BackButton"), ("SpellPrepButton", "StartEncounterBtn", "BackToMenuBtn"), ("CraftingButton", "", "CloseButton"),
        })
        {
            Click(gm, button);
            string shown = StartButtons(gm);
            Assert(!gm.PreCombatHubUI.IsOpen && shown == start, $"Hub, {button}: the window has its start button as before", $"({shown})");
            Click(gm, exit);
            Assert(gm.PreCombatHubUI.IsOpen && gm.WaitingForPreCombatInventory && !gm.CampUI.IsOpen, $"Hub, {button}: {exit} leads back to the hub");
        }
        gm.PromptEncounterSelection();
        gm.Harness_CloseScreensBetweenFights();
    }

    private static void TestGoOn(GameManager gm, CharacterController[] party)
    {
        NewParty(gm, SessionMode.Campaign, Casters);
        Func<int> gone = OpenCamp(gm, CampKind.Morning);
        Click(gm, "CampGoOn");
        Assert(gone() == 1 && !gm.CampUI.IsOpen && !gm.WaitingForCamp, "With all spells prepared the party goes on at once", $"({gone()} times)");

        party[3].Spellcasting.ClearPreparedSpells();
        gone = OpenCamp(gm, CampKind.Break);
        Click(gm, "CampGoOn");
        Assert(gone() == 1, "In a break nobody asks about him: spells cannot be prepared there", $"({gone()} times)");
        gone = OpenCamp(gm, CampKind.Morning);
        Assert(TextOf(gm, "CampParty").Contains("Missing Wizard prep"), "The screen names the wizard without spells", TextOf(gm, "CampParty"));
        Click(gm, "CampGoOn");
        Assert(gone() == 0 && gm.WaitingForCamp && Shown(gm).Any(b => b.name == "Confirm"), "On a morning the way on asks about him first");
        Click(gm, "Confirm");
        Assert(gm.SpellPreparationUI.IsOpen && !gm.CampUI.IsOpen && StartButtons(gm) == "", "\"Prepare Spells\" opens his spells, without a start button", StartButtons(gm));
        Click(gm, "BackToMenuBtn");
        Assert(gm.CampUI.IsOpen && gone() == 0, "and leads back to the screen");
        Click(gm, "CampGoOn");
        Click(gm, "Cancel");
        Assert(gone() == 1 && !gm.CampUI.IsOpen && !gm.WaitingForCamp, "\"Go On Anyway\" goes on", $"({gone()} times)");
    }

    /// <summary>The owner's decision W15: the campaign can be ended wherever it waits, but not from inside a window.</summary>
    private static void TestEndCampaign(GameManager gm)
    {
        bool Offered()
        {
            gm.StartMenuUI.RefreshEndCampaignButton();
            return Shown(gm).Any(b => b.name == "EndCampaign");
        }

        NewParty(gm, SessionMode.Campaign, Casters);
        Assert(!Offered(), "While nothing waits the campaign cannot be ended");
        OpenCamp(gm, CampKind.DayOff);
        Assert(Offered(), "At the screen between fights it can");
        Click(gm, "Camp_inventory");
        Assert(!Offered(), "but not from the inventory");
        Click(gm, "CloseButton");
        Assert(Offered(), "Back from the inventory it can again");

        // The next screen may open before a frame has passed, so the button is never seen to go.
        bool OnTop()
        {
            Transform button = Shown(gm).LastOrDefault(b => b.name == "EndCampaign")?.transform;
            Transform camp = gm.StartMenuUI.transform.GetComponentsInChildren<Transform>(false).LastOrDefault(t => t.name == "CampRoot");
            return button != null && camp != null && button.parent == camp.parent && button.GetSiblingIndex() > camp.GetSiblingIndex();
        }
        gm.OpenCamp(new CampContext(gm.Campaign.Clock) { Kind = CampKind.DayOff }, () => OpenCamp(gm, CampKind.Morning));
        Click(gm, "CampGoOn");
        Assert(TextOf(gm, "CampTitle") == "MORNING" && Offered() && OnTop(), "The day off leads straight to the next morning, and the button lies over that screen");
        Click(gm, "EndCampaign");
        Click(gm, "Confirm");
        Assert(gm.StartMenuUI.IsOpen && gm.Mode == SessionMode.Skirmish && !gm.CampUI.IsOpen && !gm.WaitingForCamp && gm.Campaign.Members.Count == 0, "Ended, the start menu is open and the screen shut");
    }

    private static void TestSmallHeroWearsArmor(GameManager gm, CharacterController[] party)
    {
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Campaign);
        CharacterCreationData data = ReadyMadeCharacters.Get("Fighter", 1);
        data.RaceName = "Gnome";
        data.TakeRolledGold();
        gm.CharacterCreationUI.CompleteWithParty(new[] { data }, "CampFrameTests");
        gm.Harness_CloseScreensBetweenFights();
        CharacterController gnome = party[0];
        global::Inventory inv = gnome.GetInventoryData();
        Assert(gnome.Stats.CurrentSizeCategory == SizeCategory.Small && inv.ArmorRobeSlot == null && inv.LeftHandSlot == null, "A gnome with rolled gold has nothing on", $"({gnome.Stats.CurrentSizeCategory})");

        OpenCamp(gm, CampKind.Morning);
        foreach ((string id, EquipSlot slot) in new[] { (ItemIDs.CHAIN_SHIRT, EquipSlot.ArmorRobe), (ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand) })
        {
            gm.PartyStash.AddItem(ItemDatabase.CloneItem(id.ToItemID()));
            Click(gm, "Camp_inventory");
            Drag(gm, "Equip_" + slot);
            if (slot == EquipSlot.ArmorRobe)
                Click(gm, "EquipButton"); // armor asks: in the ordinary time or in haste
            Assert(inv.GetEquipped(slot)?.Id == id && gm.PartyStash.Count == 0, $"The gnome puts on the {id} from the stash (UI-051)", $"({inv.GetEquipped(slot)?.Id ?? "nothing"}, {gm.PartyStash.Count} in the stash)");
            Click(gm, "Footer_Back to Hub");
        }
        Assert(gnome.Stats.ArmorBonus == 4 && gnome.Stats.ShieldBonus == 1, "and both count", $"({gnome.Stats.ArmorBonus}, {gnome.Stats.ShieldBonus})");
    }

    /// <summary>Drags the one item of the stash to that slot, by the events the mouse raises.</summary>
    private static void Drag(GameManager gm, string slotName)
    {
        Transform canvas = gm.StartMenuUI.transform;
        GameObject item = canvas.GetComponentsInChildren<Transform>(false).Last(t => t.name == "ItemSlot" && t.GetComponent<IBeginDragHandler>() != null).gameObject;
        GameObject slot = canvas.GetComponentsInChildren<Transform>(false).Last(t => t.name == slotName).gameObject;
        var mouse = new PointerEventData(EventSystem.current) { pointerDrag = item };
        ExecuteEvents.Execute(item, mouse, ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(slot, mouse, ExecuteEvents.dropHandler);
        ExecuteEvents.Execute(item, mouse, ExecuteEvents.endDragHandler);
    }
}
}
#endif
