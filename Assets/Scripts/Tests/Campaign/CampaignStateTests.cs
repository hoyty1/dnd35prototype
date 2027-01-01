#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// The campaign's state (CampaignState, GameManager.Campaign; gameplay loop step 13): gold and stash are one thing from
/// every door, a new campaign starts clean with the ring and crafting counters (CORE-043), a won fight keeps everything, and
/// who belongs to the party: by object and by id, with a hidden slot, without a place, dead, replaced by a test preset
/// (CORE-004). Play only (a scene GameManager and grid): the party slots hold the suite's own characters while it runs, and
/// the session is put back afterwards.
/// </summary>
public static class CampaignStateTests
{
    private static readonly string[] Classes = { "Fighter", "Rogue", "Cleric", "Wizard" };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMPAIGN STATE TESTS (gameplay loop step 13) ==========");

        TestMembers();
        TestStashOnce();

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.Economy == null)
        {
            Assert(false, "Campaign state tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => // New Party opens the start menu and creation
            {
                TestOneGoldOneStash(gm);
                TestNewCampaign(gm);
                TestWornRingKeepsItsUses(gm);
                WithParty(gm, party => TestPartyJoins(gm, party));
                WithParty(gm, party => TestPreset(gm, party));
                WithParty(gm, party => TestSmallerPartyAfterDefeat(gm, party));
                WithParty(gm, party => TestWonFight(gm, party));
                WithParty(gm, party => TestNewPartyAfterDefeat(gm, party));
                TestBuiltForATest(gm);
            }));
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

    /// <summary>Four new controllers in the party slots, with the ready-made fighter, rogue, cleric and wizard of 1st level.</summary>
    internal static void WithParty(GameManager gm, Action<CharacterController[]> test)
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        var party = new CharacterController[4];
        for (int i = 0; i < party.Length; i++)
        {
            var go = new GameObject("CampaignStateTest_PC" + (i + 1));
            go.AddComponent<SpriteRenderer>();
            party[i] = go.AddComponent<CharacterController>();
        }
        try
        {
            gm.Harness_OnPartySlots(party, () =>
            {
                gm.Harness_SetupPartyFromCreation(Classes.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray());
                test(party);
            });
        }
        finally
        {
            TestHelpers.DestroyCharacters(party);
        }
    }

    private static string Names(IEnumerable<CampaignMember> members) => string.Join(", ", members.Select(m => m.Name + " " + m.Slot));

    /// <summary>One use of a daily and of a weekly ring power spent, one rest counted, three days crafted.</summary>
    private static void SpendCounters()
    {
        RingUseTracker rings = RingUseTracker.Instance;
        rings.RegisterDailyAbility("campaign_state_ring", "daily", 1);
        rings.RegisterWeeklyAbility("campaign_state_ring", "weekly", 1);
        rings.OnRest();
        rings.ConsumeDailyUse("campaign_state_ring", "daily");
        rings.ConsumeWeeklyUse("campaign_state_ring", "weekly");
        rings.IncrementXRayUse("campaign_state_ring");
        CraftingTimeTracker.AdvanceDays(3);
    }

    private static bool CountersSpent()
    {
        RingUseTracker rings = RingUseTracker.Instance;
        return rings.RestsSinceWeeklyReset > 0 && rings.GetXRayUsesThisRest("campaign_state_ring") > 0
               && CraftingTimeTracker.TotalDaysElapsed > 0 && CraftingTimeTracker.DaysSinceLastRest > 0;
    }

    private static bool CountersClean()
    {
        RingUseTracker rings = RingUseTracker.Instance;
        return rings.RestsSinceWeeklyReset == 0 && rings.GetXRayUsesThisRest("campaign_state_ring") == 0
               && CraftingTimeTracker.TotalDaysElapsed == 0 && CraftingTimeTracker.DaysSinceLastRest == 0;
    }

    private static string Counters() => $"({RingUseTracker.Instance.RestsSinceWeeklyReset} rests, {CraftingTimeTracker.TotalDaysElapsed} days)";

    // ── The state alone ─────────────────────────────────────────────────

    private static void TestMembers()
    {
        var state = new CampaignState();
        Assert(state.Purse.WholeGp == 1000 && state.StartingGold == 1000 && state.Stash != null && state.Stash.Count == 0 && !state.StashSeeded && state.LastDawn == -1
               && state.Members.Count == 0, "A new state has the starting gold, an empty stash and nobody in the party");
        for (int i = 0; i < 4; i++)
            state.Join("Hero " + i, i, null);
        CampaignMember fifth = state.Join("Fifth", -1, null);
        Assert(state.Members.Select(m => m.Id).Distinct().Count() == 5 && state.Members.All(m => !string.IsNullOrEmpty(m.Id)), "Each member has an id of his own");
        Assert(state.MemberById(fifth.Id) == fifth && state.Living().Contains(fifth) && !state.Fighters().Contains(fifth) && state.Fighters().Count() == 4,
            "A fifth member without a place is found by id and lives, but is no fighter", Names(state.Fighters()));
        CampaignMember dead = state.Members[1];
        dead.Fallen = new Fallen { Cause = "a goblin", Level = 1 };
        dead.Slot = -1;
        Assert(state.Dead().SequenceEqual(new[] { dead }) && !state.Living().Contains(dead) && !state.Fighters().Contains(dead) && state.Living().Count() == 4
               && state.MemberById(dead.Id) == dead, "A dead member stays in the list, and is neither living nor a fighter");
        Assert(state.MemberOf(null) == null && state.MemberById(null) == null && state.MemberById("nobody") == null, "Nobody has no object, no id or an unknown one");
        state.Leave(null);
        Assert(state.Members.Count == 5, "Members without an object do not leave with an empty slot");
        state.FightsWon = 3;
        state.LootItems = 4;
        state.RestsTaken = 5;
        state.XpDefeated = 6;
        state.LastDawn = 7;
        state.ClearHistory();
        Assert(state.FightsWon == 0 && state.LootItems == 0 && state.RestsTaken == 0 && state.XpDefeated == 0 && state.LastDawn == -1 && state.Members.Count == 0,
            "Cleared, the numbers are zero and nobody belongs to the party, the fallen included");
    }

    private static void TestStashOnce()
    {
        var state = new CampaignState();
        state.EnsureStash();
        int items = state.Stash.Count;
        state.Stash.Unlock();
        state.Stash.Clear();
        state.EnsureStash();
        Assert(items > 0 && state.Stash.Count == 0, "The stash gets its default items once", $"({items}, then {state.Stash.Count})");
        state.NewStash(stayEmpty: true);
        state.EnsureStash();
        Assert(state.Stash.Count == 0, "A stash that is to stay empty stays so");
        state.NewStash();
        state.EnsureStash();
        Assert(state.Stash.Count == items, "A new stash gets them again");
    }

    // ── The game's campaign ─────────────────────────────────────────────

    private static void TestOneGoldOneStash(GameManager gm)
    {
        var told = new List<int>();
        Action<int> hear = told.Add;
        gm.OnGoldChanged += hear;
        bool same = true;
        void Look(int gold) => same &= gm.PartyGold == gold && gm.Economy.PartyGold == gold && gm.Campaign.Purse.WholeGp == gold;
        try
        {
            gm.PartyGold = 500;
            Look(500);
            gm.Economy.AddGold(20);
            Look(520);
            gm.AddGold(5);
            Look(525);
            Assert(gm.SpendGold(25) && !gm.SpendGold(501), "What the party has can be spent, and no more");
            Look(500);
            gm.Economy.PartyGold = 7;
            Look(7);
        }
        finally
        {
            gm.OnGoldChanged -= hear;
        }
        Assert(same, "GameManager, EconomyService and the campaign show the same gold after every change", $"({gm.PartyGold}, {gm.Economy.PartyGold}, {gm.Campaign.Purse.WholeGp})");
        Assert(told.SequenceEqual(new[] { 500, 520, 525, 500, 7 }), "Every change is told once", string.Join(", ", told));

        var stash = new PartyStash();
        gm.PartyStash = stash;
        Assert(gm.Economy.PartyStash == stash && gm.Campaign.Stash == stash, "A stash set in GameManager is the service's and the campaign's");
        gm.Economy.PartyStash = stash = new PartyStash();
        Assert(gm.PartyStash == stash && gm.Campaign.Stash == stash, "A stash set in the service is GameManager's and the campaign's");
    }

    private static void TestNewCampaign(GameManager gm)
    {
        CampaignState campaign = gm.Campaign;
        SpendCounters();
        Assert(CountersSpent(), "Control: the last party has rested, used its rings and crafted", Counters());
        gm.PartyGold = 3;
        gm.PartyStash.Unlock();
        gm.PartyStash.AddItem(new ItemData { Id = "campaign_state_item", Name = "Old Loot" });
        campaign.FightsWon = 2;
        campaign.LootItems = 2;
        campaign.RestsTaken = 2;
        campaign.XpDefeated = 2;
        campaign.LastDawn = 2;
        campaign.Join("Old Hero", 0, null);
        campaign.Join("Dead Hero", -1, null).Fallen = new Fallen();
        gm.BeginSession(SessionMode.Skirmish);
        Assert(gm.Campaign == campaign && gm.PartyGold == 1000 && campaign.StartingGold == 1000 && gm.PartyStash.Count == 0 && !campaign.StashSeeded,
            "A new campaign has the starting gold and a new stash", $"({gm.PartyGold} gp, {gm.PartyStash.Count} items)");
        Assert(gm.CompletedCombatCount == 0 && gm.TotalLootItemsCollected == 0 && gm.TotalEncounterXPDefeated == 0 && campaign.RestsTaken == 0
               && campaign.LastDawn == -1 && campaign.Members.Count == 0, "Its numbers are zero and nobody belongs to the party, the dead included");
        Assert(CountersClean(), "The last party's rests, ring uses and crafting days are gone (CORE-043)", Counters());

        int heard = 0;
        Action<int> hear = days => heard += days;
        CraftingTimeTracker.OnDaysAdvanced += hear;
        try
        {
            gm.BeginSession(SessionMode.Skirmish);
            CraftingTimeTracker.AdvanceDays(2);
        }
        finally
        {
            CraftingTimeTracker.OnDaysAdvanced -= hear;
        }
        Assert(heard == 2, "Who listens for crafting days still hears them in a new campaign", $"({heard})");
    }

    /// <summary>A power is registered only when its ring is put on: a new campaign gives the uses back and keeps the registration.</summary>
    private static void TestWornRingKeepsItsUses(GameManager gm)
    {
        SpendCounters();
        RingUseTracker rings = RingUseTracker.Instance;
        bool spent = !rings.HasDailyUsesRemaining("campaign_state_ring", "daily") && !rings.HasWeeklyUsesRemaining("campaign_state_ring", "weekly");
        gm.BeginSession(SessionMode.Skirmish);
        Assert(spent && rings.GetDailyUsesRemaining("campaign_state_ring", "daily") == 1 && rings.GetWeeklyUsesRemaining("campaign_state_ring", "weekly") == 1,
            "In a new campaign a ring has all its daily and weekly uses");
        rings.UnregisterRing("campaign_state_ring");
    }

    // ── The party ───────────────────────────────────────────────────────

    private static void TestPartyJoins(GameManager gm, CharacterController[] party)
    {
        CampaignState campaign = gm.Campaign;
        Assert(campaign.Members.Count == 4 && Enumerable.Range(0, 4).All(i => campaign.Members[i].Controller == party[i] && campaign.Members[i].Slot == i
                   && campaign.Members[i].Name == party[i].Stats.CharacterName) && campaign.Fighters().Count() == 4,
            "The four of the character creation are the party's members, each with his place", Names(campaign.Members));
        CampaignMember rogue = campaign.MemberOf(party[1]);
        party[1].gameObject.SetActive(false);
        Assert(rogue != null && campaign.MemberOf(party[1]) == rogue && campaign.MemberById(rogue.Id) == rogue && campaign.Fighters().Contains(rogue),
            "A member whose slot is hidden is found by his object and by his id");
        party[1].gameObject.SetActive(true);

        var before = campaign.Members.Select(m => m.Id).ToList();
        gm.Harness_SetupPartyFromCreation(new[] { ReadyMadeCharacters.Get("Monk", 1), ReadyMadeCharacters.Get("Bard", 1) });
        Assert(campaign.Members.Count == 2 && campaign.Members.All(m => !before.Contains(m.Id)) && campaign.MemberOf(party[0]).Name == party[0].Stats.CharacterName,
            "New characters in the slots are new members, and the old ones are gone", Names(campaign.Members));
    }

    private static void TestPreset(GameManager gm, CharacterController[] party)
    {
        CampaignState campaign = gm.Campaign;
        var before = campaign.Members.ToList();
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        Assert(campaign.Members.SequenceEqual(before), "A normal preset leaves the party as it is", Names(campaign.Members));
        gm.Harness_ApplyEncounterPreset("grapple_test");
        CampaignMember tester = campaign.MemberOf(party[0]);
        Assert(!campaign.Members.Contains(before[0]) && tester != null && tester.Name == "Grapple Tester" && tester.Slot == 0,
            "A test preset's character takes the place of the member in his slot (CORE-004)", Names(campaign.Members));
        Assert(campaign.Members.Count == 4 && before.Skip(1).All(campaign.Members.Contains) && !party[1].gameObject.activeSelf,
            "The three whose slots it hides belong to the party still", Names(campaign.Members));
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        Assert(campaign.MemberOf(party[0]) == tester && campaign.Members.Count == 4 && party.All(c => c.gameObject.activeSelf), "The next normal preset shows the four again and adds nobody");
    }

    /// <summary>
    /// A scenario job with a party of two after one of four: the harness hides the other two slots and leaves their stats, and
    /// no preset may bring those heroes back as members. In play the slots are emptied (SessionModeTests, CORE-044).
    /// </summary>
    private static void TestSmallerPartyAfterDefeat(GameManager gm, CharacterController[] party)
    {
        CampaignState campaign = gm.Campaign;
        gm.BeginSession(SessionMode.Skirmish);
        gm.Harness_SetupPartyFromCreation(new[] { ReadyMadeCharacters.Get("Monk", 1), ReadyMadeCharacters.Get("Bard", 1) });
        var two = campaign.Members.ToList();
        gm.Harness_ApplyEncounterPreset("goblin_raiders");
        Assert(two.Count == 2 && party[2].Stats != null && party[3].Stats != null && !party[2].gameObject.activeSelf && !party[3].gameObject.activeSelf && campaign.Members.SequenceEqual(two),
            "A normal preset does not bring heroes of an earlier party back", Names(campaign.Members));
        gm.Harness_ApplyEncounterPreset("grapple_test");
        Assert(campaign.Members.Count == 2 && campaign.Members.Contains(two[1]) && campaign.MemberOf(party[0])?.Name == "Grapple Tester",
            "Nor does a test preset, which adds only its own character", Names(campaign.Members));
    }

    /// <summary>Answers every question of the stages after a fight at once and takes no loot.</summary>
    internal sealed class YesDecider : IPostFightDecider
    {
        public bool Finished;
        public bool IsSynchronous => true;
        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) => run(true);
        public IAftermathDecider Aftermath => AftermathPolicy.Instance;
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) => done();
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) => done();
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => done();
        public void OnFinished(GameManager gm, PostFightContext ctx) => Finished = true;
    }

    private static void TestWonFight(GameManager gm, CharacterController[] party)
    {
        gm.BeginSession(SessionMode.Skirmish);
        foreach (CharacterController hero in party)
            gm.Campaign.Join(hero.Stats.CharacterName, Array.IndexOf(party, hero), hero);
        gm.PartyGold = 250;
        gm.PartyStash.Unlock();
        var kept = new ItemData { Id = "campaign_state_item", Name = "Kept Loot" };
        gm.PartyStash.AddItem(kept);
        PartyStash stash = gm.PartyStash;
        gm.Campaign.LastDawn = 9;
        gm.Campaign.Clock.Advance(7, TimeReason.Action);
        SpendCounters();
        int rests = RingUseTracker.Instance.RestsSinceWeeklyReset;
        var members = gm.Campaign.Members.ToList();
        var decider = new YesDecider();
        gm.Harness_RunPostFight(new PostFightContext { Fighters = party.ToList() }, decider);
        Assert(decider.Finished && gm.CompletedCombatCount == 1 && gm.Campaign.RestsTaken == 1, "A won fight and the rest after it count", $"({gm.CompletedCombatCount}, {gm.Campaign.RestsTaken})");
        Assert(gm.PartyGold == 250 && gm.PartyStash == stash && stash.GetItems().Contains(kept), "Gold and stash stay after a won fight", $"({gm.PartyGold} gp, {stash.Count} items)");
        Assert(gm.Campaign.Members.SequenceEqual(members) && gm.Campaign.LastDawn == 9, "The members and the last dawn stay");
        Assert(gm.Campaign.Clock.Now == 7, "The loot, the XP and the rest take no time on the campaign's clock (gameplay loop step 14, until step 29)", gm.Campaign.Clock.ToString());
        Assert(RingUseTracker.Instance.RestsSinceWeeklyReset == (rests + 1) % 7 && CraftingTimeTracker.TotalDaysElapsed == 3, "The rests and the crafting days go on counting", Counters());
    }

    private static void TestNewPartyAfterDefeat(GameManager gm, CharacterController[] party)
    {
        SpendCounters();
        gm.PartyGold = 3;
        gm.Campaign.FightsWon = 2;
        SquareCell field = gm.Grid.GetCell(12, 12);
        field.AddGroundItem(new ItemData { Id = "campaign_state_lost", Name = "Lost Sword" });
        CurseTracker.AddCurse(party[0], new CurseEffectData { Type = CurseType.BestowCurseAbilityPenalty, AffectedAbility = nameof(AbilityType.STR), PenaltyAmount = 6 });
        int cursed = party[0].Stats.GetCursePenalty(AbilityType.STR);
        gm.StartNewPartyAfterDefeat();
        Assert(cursed == 6 && !CurseTracker.IsCursed(party[0]) && party[0].Stats.GetCursePenalty(AbilityType.STR) == 0,
            "A curse's penalty goes with its record, also before the slot has a new character (CRE-291)", $"({cursed} before, {party[0].Stats.GetCursePenalty(AbilityType.STR)} after)");
        Assert(field.GroundItems.Count == 0, "New Party finds nothing of the lost one on the map (ITM-561)");
        Assert(gm.PartyGold == gm.Campaign.StartingGold && gm.PartyStash.Count > 0 && gm.CompletedCombatCount == 0 && gm.Campaign.Members.Count == 0 && gm.WaitingForCharacterCreation,
            "New Party after a defeat: the starting gold, the default stash, no numbers, and nobody until characters are made",
            $"({gm.PartyGold} gp, {gm.PartyStash.Count} items, {gm.Campaign.Members.Count} members)");
        Assert(CountersClean(), "New Party clears the ring and crafting counters of the lost party (CORE-043)", Counters());
        gm.Harness_SetupPartyFromCreation(Classes.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray());
        Assert(gm.Campaign.Members.Count == 4 && gm.Campaign.Fighters().Count() == 4 && party.All(c => gm.Campaign.MemberOf(c) != null), "The new characters are the party", Names(gm.Campaign.Members));
    }

    /// <summary>A suite that builds a character of its own through the first slot leaves the party alone.</summary>
    private static void TestBuiltForATest(GameManager gm)
    {
        var before = gm.Campaign.Members.ToList();
        var go = new GameObject("CampaignStateTest_Own");
        try
        {
            CharacterController own = go.AddComponent<CharacterController>();
            gm.Harness_BuildCreatedCharacter(own, ReadyMadeCharacters.Get("Fighter", 1));
            Assert(own.Stats != null && gm.Campaign.Members.SequenceEqual(before), "A character built for a test does not join the party", Names(gm.Campaign.Members));
        }
        finally
        {
            TestHelpers.Cleanup(go);
        }
    }
}
}
#endif
