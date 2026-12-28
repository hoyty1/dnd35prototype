#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// Campaign and skirmish (SessionMode, GameManager.BeginSession, StartMenuUI; gameplay loop step 17): the skirmish is the
/// default and what a party made without a choice plays, each choice in the start menu begins its own clean session, a
/// campaign is ended only after a question, and a party smaller than the last one brings none of its heroes along
/// (CORE-044). Everything goes through the buttons and CharacterCreationUI.CompleteWithParty. Play only (a scene
/// GameManager, grid and canvas): the party slots hold the suite's own characters, and session and screens are put back.
/// </summary>
public static class SessionModeTests
{
    private static readonly string[] Four = { "Fighter", "Rogue", "Cleric", "Wizard" };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== SESSION MODE TESTS (gameplay loop step 17) ==========");

        Assert(new CampaignState().Mode == SessionMode.Skirmish, "A new state is a skirmish");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Session mode tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            SessionMode mode = gm.Mode;
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() =>
            {
                TestBeginSession(gm);
                CampaignStateTests.WithParty(gm, party => TestPartyWithoutChoice(gm, party));
                CampaignStateTests.WithParty(gm, party => TestSmallerParty(gm, party));
                CampaignStateTests.WithParty(gm, party => TestCampaignChosenAndEnded(gm));
                TestQuickStartSizes(gm);
            }));
            Assert(gm.Mode == mode, "The tests put the mode back", gm.Mode.ToString());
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

    /// <summary>The newest button of that name on the scene's canvas, shown or not; a rebuilt window's old ones go at the frame's end.</summary>
    private static Button Find(GameManager gm, string name, string window = null)
    {
        Transform root = gm.StartMenuUI.transform;
        if (window != null)
            root = root.Cast<Transform>().Last(t => t.name == window);
        return root.GetComponentsInChildren<Button>(true).Last(b => b.name == name);
    }

    private static void Press(GameManager gm, string name, string window = null) => Find(gm, name, window).onClick.Invoke();

    private static bool EndCampaignOffered(GameManager gm)
    {
        gm.StartMenuUI.RefreshEndCampaignButton();
        return Find(gm, "EndCampaign").gameObject.activeSelf;
    }

    private static bool CreateParty(GameManager gm, params string[] classes)
        => gm.CharacterCreationUI.CompleteWithParty(classes.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "SessionModeTests");

    private static string Names(GameManager gm) => string.Join(", ", gm.Campaign.Members.Select(m => m.Name + " " + m.Slot));

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>Both modes clear what was, and until step 20 both start with the same gold and stash.</summary>
    private static void TestBeginSession(GameManager gm)
    {
        var items = new Dictionary<SessionMode, int>();
        foreach (SessionMode mode in new[] { SessionMode.Campaign, SessionMode.Skirmish })
        {
            gm.PartyGold = 7;
            gm.Campaign.FightsWon = 3;
            gm.Campaign.Clock.Advance(50, TimeReason.Action);
            gm.Campaign.Join("Old Hero", 0, null);
            PartyStash old = gm.PartyStash;
            gm.BeginSession(mode);
            Assert(gm.Mode == mode && gm.PartyGold == 1000 && gm.PartyStash != old && gm.CompletedCombatCount == 0 && gm.Campaign.Clock.Now == 0 && gm.Campaign.Members.Count == 0,
                $"A new session ({mode}) has its mode and nothing of the old one", $"({gm.Mode}, {gm.PartyGold} gp, {gm.CompletedCombatCount} fights, {Names(gm)})");
            gm.Campaign.EnsureStash();
            items[mode] = gm.PartyStash.Count;
        }
        Assert(items[SessionMode.Skirmish] > 0 && items[SessionMode.Campaign] == items[SessionMode.Skirmish], "Both modes have the default stash (until step 20)",
            string.Join(", ", items));
    }

    /// <summary>What the scenario harness does: a party is handed over while the start menu lies over the screen.</summary>
    private static void TestPartyWithoutChoice(GameManager gm, CharacterController[] party)
    {
        gm.BeginSession(SessionMode.Campaign);
        gm.StartNewPartyAfterDefeat();
        Assert(gm.StartMenuUI.IsOpen && gm.WaitingForCharacterCreation && gm.Mode == SessionMode.Skirmish, "New Party after a defeat ends at the start menu",
            $"(open {gm.StartMenuUI.IsOpen}, {gm.Mode})");
        bool taken = CreateParty(gm, Four);
        Assert(taken && !gm.StartMenuUI.IsOpen && gm.Mode == SessionMode.Skirmish && gm.WaitingForEncounterSelection && !gm.WaitingForCharacterCreation,
            "A party made without a choice closes the menu and plays the skirmish", $"({gm.Mode}, waiting {gm.WaitingForEncounterSelection})");
        Assert(gm.Campaign.Members.Count == 4 && party.All(c => c.gameObject.activeSelf && gm.Campaign.MemberOf(c) != null), "All four are there", Names(gm));
        Assert(gm.EncounterSelectionUI.Harness_PartySize == 4, "The encounter list is for four", gm.EncounterSelectionUI.Harness_PartySize.ToString());
        Assert(!EndCampaignOffered(gm), "The skirmish has no button that ends a campaign");
        gm.GiveUpCampaign();
        Assert(gm.Campaign.Members.Count == 4 && !gm.StartMenuUI.IsOpen, "A skirmish cannot be given up", Names(gm));
    }

    private static void TestSmallerParty(GameManager gm, CharacterController[] party)
    {
        // The lost party is of 3rd level, so a hero of it would show in the average.
        gm.Harness_SetupPartyFromCreation(Four.Select(c => ReadyMadeCharacters.Get(c, 3)).ToArray());
        gm.StartNewPartyAfterDefeat();
        CreateParty(gm, "Monk", "Bard");
        CheckTwo(gm, party, "after its creation");
        Assert(gm.EncounterSelectionUI.Harness_PartySize == 2, "The encounter list is for two (CORE-046)", gm.EncounterSelectionUI.Harness_PartySize.ToString());
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        CheckTwo(gm, party, "in a normal encounter");

        var decider = new CampaignStateTests.YesDecider();
        gm.Harness_RunPostFight(new PostFightContext { Fighters = party.Take(2).ToList() }, decider);
        Assert(decider.Finished, "A party of two goes through the loot, the XP and the rest");
        CheckTwo(gm, party, "after a won fight");

        gm.Harness_ApplyEncounterPreset("grapple_test");
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        CheckTwo(gm, party, "after a test preset", level: false); // the preset's character has a level of his own

        gm.StartNewPartyAfterDefeat();
        CreateParty(gm, Four);
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        Assert(gm.Campaign.Members.Count == 4 && party.All(c => c.gameObject.activeSelf && c.Stats != null) && gm.CombatUI.PC4Panel.activeSelf
               && gm.Grid.GetCell(party[3].GridPosition).ContainsOccupant(party[3]), "The next party of four has all four places again", Names(gm));
    }

    private static void CheckTwo(GameManager gm, CharacterController[] party, string when, bool level = true)
    {
        Assert(gm.Campaign.Members.Count == 2 && party.Take(2).All(c => c.gameObject.activeSelf && gm.Campaign.MemberOf(c) != null), "A party of two has two members " + when, Names(gm));
        Assert(party.Skip(2).All(c => c.Stats == null && c.InventoryComp == null && !c.gameObject.activeSelf) && !gm.CombatUI.PC3Panel.activeSelf && !gm.CombatUI.PC4Panel.activeSelf,
            "The other two places are empty and hidden " + when);
        int squares = gm.Grid.Cells.Values.Count(cell => cell != null && party.Skip(2).Any(cell.ContainsOccupant));
        Assert(squares == 0, "No hero of the lost party stands on the grid " + when, $"({squares} squares)");
        if (level)
            Assert(gm.GetCurrentPartyAverageLevel() == 1, "Nor counts for the party's level " + when, $"({gm.GetCurrentPartyAverageLevel()})");
    }

    private static void TestCampaignChosenAndEnded(GameManager gm)
    {
        gm.StartNewPartyAfterDefeat();
        gm.PartyGold = 5;
        Press(gm, "Skirmish");
        Assert(gm.Mode == SessionMode.Skirmish && !gm.StartMenuUI.IsOpen && gm.PartyGold == 1000 && gm.WaitingForCharacterCreation, "\"Skirmish\" begins a skirmish, and creation follows");
        gm.StartMenuUI.Show();
        gm.PartyGold = 5;
        Press(gm, "NewCampaign");
        Assert(gm.Mode == SessionMode.Campaign && !gm.StartMenuUI.IsOpen && gm.PartyGold == 1000 && gm.WaitingForCharacterCreation, "\"New campaign\" begins a campaign, and creation follows");
        Assert(!EndCampaignOffered(gm), "During creation the campaign cannot be ended");
        CreateParty(gm, Four);
        Assert(gm.Mode == SessionMode.Campaign && gm.Campaign.Members.Count == 4, "The new party plays the campaign", $"({gm.Mode}, {Names(gm)})");

        Assert(EndCampaignOffered(gm), "At the encounter list the campaign can be ended");
        Press(gm, "EndCampaign");
        Assert(gm.Mode == SessionMode.Campaign && gm.Campaign.Members.Count == 4, "The button only asks");
        Press(gm, "Cancel", "ConfirmationPanel");
        Assert(gm.Mode == SessionMode.Campaign && gm.Campaign.Members.Count == 4 && gm.WaitingForEncounterSelection && !gm.StartMenuUI.IsOpen, "\"Keep playing\" changes nothing");
        gm.PartyGold = 5;
        Press(gm, "EndCampaign");
        Press(gm, "Confirm", "ConfirmationPanel");
        Assert(gm.StartMenuUI.IsOpen && gm.Mode == SessionMode.Skirmish && gm.Campaign.Members.Count == 0 && gm.PartyGold == 1000 && gm.WaitingForCharacterCreation
               && !gm.WaitingForEncounterSelection && !gm.EncounterSelectionUI.IsOpen, "Ended, the campaign leaves nothing, and the start menu is open", $"({gm.Mode}, {Names(gm)})");
        Assert(!EndCampaignOffered(gm), "And the button is gone");
    }

    private static void TestQuickStartSizes(GameManager gm)
    {
        Press(gm, "QuickStartBtn");
        List<string> sizes = gm.StartMenuUI.transform.GetComponentsInChildren<Button>(true).Select(b => b.name).Where(n => n.StartsWith("QSSize", StringComparison.Ordinal))
            .Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert(sizes.SequenceEqual(new[] { "QSSize1", "QSSize2", "QSSize3", "QSSize4" }), "Quick Start offers the sizes there are places for (CORE-045)", string.Join(", ", sizes));
        Press(gm, "QSBackBtn");
    }
}
}
#endif
