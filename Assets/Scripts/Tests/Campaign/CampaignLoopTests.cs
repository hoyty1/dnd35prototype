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
/// The campaign from fight to fight (CampaignLoop, IDayDecider, GameManager.CampaignLoop.cs; gameplay loop step 24): the order
/// of the stages, the clock at each, a day that is rolled once and before any screen shows it, a break that ends when the
/// party wants and never after two hours, and a way on that leads out of a stage once. First with a decider of the suite's
/// own, then through the buttons of the player's screen. Each fight is placed but not begun (ScenarioHooks.HeldFightPlaced):
/// real fights are campaign/chain-smoke. Play only but for the first two tests (a scene GameManager, grid and canvas): the
/// party slots hold the suite's own characters, and session and screens are put back.
/// </summary>
public static class CampaignLoopTests
{
    private const long Hour = SpellDurationRules.RoundsPerHour, DayLength = SpellDurationRules.RoundsPerDay;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMPAIGN LOOP TESTS (gameplay loop step 24) ==========");

        TestStages();
        TestWaits();
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Campaign loop tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            IDayDecider decider = ScenarioHooks.DayDecider;
            Action<DungeonEncounterSpawner.SpawnResult, Action> placed = ScenarioHooks.HeldFightPlaced;
            try
            {
                gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
                {
                    ScenarioHooks.HeldFightPlaced = (who, begin) => _placed.Add(who);
                    TestTwoDays(gm, party);
                    ScenarioHooks.DayDecider = null;
                    TestScreens(gm, party);
                    TestDefeat(gm);
                })));
            }
            finally
            {
                ScenarioHooks.DayDecider = decider;
                ScenarioHooks.HeldFightPlaced = placed;
                _placed.Clear();
            }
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

    /// <summary>The fights the game has placed so far.</summary>
    private static readonly List<DungeonEncounterSpawner.SpawnResult> _placed = new List<DungeonEncounterSpawner.SpawnResult>();

    /// <summary>Writes down each question and keeps the way on.</summary>
    private sealed class Recorder : IDayDecider
    {
        public readonly List<string> Asked = new List<string>();
        public CampContext Context;
        public Action GoOn;
        /// <summary>The day the last question was about.</summary>
        public FightDay Day;

        private void Ask(GameManager gm, CampContext c, Action goOn)
        {
            Asked.Add(c.Kind + " " + c.FightNumber + "/" + c.FightsToday);
            Context = c;
            GoOn = goOn;
            Day = gm.Campaign.NextDay;
        }

        public void Morning(GameManager gm, CampContext c, Action goOn) => Ask(gm, c, goOn);
        public void Break(GameManager gm, CampContext c, Action goOn) => Ask(gm, c, goOn);
        public void DayOff(GameManager gm, CampContext c, Action goOn) => Ask(gm, c, goOn);
    }

    private static void NewCampaign(GameManager gm)
    {
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Campaign);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Fighter", "Rogue", "Cleric", "Wizard" }.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "CampaignLoopTests");
    }

    /// <summary>What a won fight leads to once loot, XP and rest are done (UiPostFightDecider.OnFinished).</summary>
    private static void EndFight(GameManager gm)
    {
        gm.Harness_ResetForNextEncounter();
        gm.GoOnAfterFight();
    }

    private static List<CharacterController> Foes(GameManager gm) => gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();

    private static bool ListOpen(GameManager gm) => gm.WaitingForEncounterSelection || (gm.EncounterSelectionUI != null && gm.EncounterSelectionUI.IsOpen);

    private static string Names(IEnumerable<string> names) => string.Join(", ", names);

    private static FightDay DayOf(int fights) => new FightDay { Fights = Enumerable.Range(1, fights).Select(_ => new HeldEncounter()).ToList() };

    private static IEnumerable<Button> Shown(GameManager gm) => gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false);

    private static Button Find(GameManager gm, string name) => Shown(gm).LastOrDefault(b => b.name == name);

    private static void Click(GameManager gm, string name)
    {
        Button button = Find(gm, name);
        if (button == null || !button.interactable)
            Assert(false, $"The button {name} can be pressed", button == null ? "(not shown)" : "(greyed out)");
        else
            button.onClick.Invoke();
    }

    private static string TextOf(GameManager gm, string name)
        => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).LastOrDefault(t => t.name == name)?.text ?? "(not shown)";

    /// <summary>The buttons in the row at the bottom, a greyed one in brackets.</summary>
    private static string BottomRow(GameManager gm)
        => string.Join(", ", Shown(gm).Where(b => b.name == "CampGoOn" || b.name.StartsWith("CampWait", StringComparison.Ordinal))
            .Select(b => b.interactable ? b.GetComponentInChildren<Text>().text : "(" + b.GetComponentInChildren<Text>().text + ")"));

    /// <summary>The names of the foes to come and the texts of their rows that stand on the screen or in the combat log.</summary>
    private static string Betrayed(GameManager gm)
    {
        Transform screen = gm.StartMenuUI.transform.Cast<Transform>().LastOrDefault(t => t.name == "CampRoot" && t.gameObject.activeSelf);
        string all = (screen != null ? string.Join("\n", screen.GetComponentsInChildren<Text>(false).Select(t => t.text)) : "") + "\n" + string.Join("\n", gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages());
        return Names(gm.Campaign.NextDay.Fights.SelectMany(f => HeldEncounterTruth.Look(f).Definitions.Select(d => d.Name.Split('#')[0].Trim()).Append(f.Definition.Name))
            .Distinct().Where(name => all.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0));
    }

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestStages()
    {
        foreach ((int fights, string want) in new[]
                 {
                     (3, "Fight, Break, Fight, Break, Fight, DayOff, Morning"),
                     (4, "Fight, Break, Fight, Break, Fight, Break, Fight, DayOff, Morning"),
                 })
        {
            FightDay day = DayOf(fights);
            var stages = new List<LoopStage>();
            LoopStage stage = LoopStage.Morning;
            do
            {
                if (stage == LoopStage.Fight)
                    day.Fought++;
                stage = CampaignLoop.Next(stage, day);
                stages.Add(stage);
            } while (stage != LoopStage.Morning && stages.Count < 20);
            Assert(string.Join(", ", stages) == want, $"A day of {fights} fights, from morning to morning", string.Join(", ", stages));
        }
        Assert(CampaignLoop.Next(LoopStage.Over, DayOf(3)) == LoopStage.Over, "Nothing follows the end");
    }

    private static void TestWaits()
    {
        foreach ((long left, string want) in new[]
                 {
                     (1200L, "100, 600, 1190"), (601L, "100, 600, 591"), (600L, "100, 600, 590"), (599L, "100, -, 589"), (100L, "100, -, 90"),
                     (99L, "-, -, 89"), (11L, "-, -, 1"), (10L, "-, -, -"), (0L, "-, -, -"),
                 })
        {
            string got = string.Join(", ", CampaignLoop.Waits(left).Select(w => CampaignLoop.CanWait(w.Rounds, left) ? w.Rounds.ToString() : "-"));
            Assert(got == want, $"With {left} rounds left the party can wait {want}", got);
        }
    }

    /// <summary>A day of three fights, the day off and the morning of a day of four.</summary>
    private static void TestTwoDays(GameManager gm, CharacterController[] party)
    {
        var decider = new Recorder();
        ScenarioHooks.DayDecider = decider;
        int dawns = 0;
        Action<long> dawn = _ => dawns++;
        gm.Campaign.Clock.DawnPassed += dawn;
        try
        {
            NewCampaign(gm);
            CampaignClock clock = gm.Campaign.Clock;
            FightDay first = gm.Campaign.NextDay;
            Assert(Names(decider.Asked) == "Morning 1/3" && decider.Day == first && first.Number == 1 && first.PartyLevelAtRoll == 1 && !ListOpen(gm),
                "A new party of 1st level begins with a morning, its three fights are rolled, and no encounter list opens", Names(decider.Asked));
            Assert(clock.ToString() == "day 1, 7:00" && decider.Context.TimeLeft == Hour && gm.Campaign.Stage == LoopStage.Morning, "It is 7:00, an hour before the first fight", clock.ToString());
            Assert(Foes(gm).Count == 0 && Betrayed(gm) == "", "No foe is on the map or named in the log", Betrayed(gm));

            gm.CombatUI.ShowCombatLog("Here waits " + HeldEncounterTruth.Look(first.Fights[2]).Definitions[0].Name);
            Assert(Betrayed(gm) != "", "Control: a line that names one is seen");

            Action morning = decider.GoOn;
            morning();
            string told = Names(HeldEncounterTruth.Look(first.Fights[0]).Definitions.Select(d => d.Name));
            Assert(_placed.Count == 1 && Names(Foes(gm).Select(f => f.Stats.CharacterName)) == told, "Going on places the first held fight", $"({_placed.Count}; {Names(Foes(gm).Select(f => f.Stats.CharacterName))} / {told})");
            Assert(clock.ToString() == "day 1, 8:00" && gm.Campaign.Stage == LoopStage.Fight && decider.Asked.Count == 1, "at 8:00", clock.ToString());
            Assert(!NPCDatabase.AllNPCs.Any(d => d.Id.StartsWith("spawn_", StringComparison.Ordinal)), "and its creatures are in no creature list");
            morning();
            Assert(_placed.Count == 1 && clock.Now == Hour, "A stage is left once: a second call is an error in the log and does nothing", $"({_placed.Count}, {clock})");

            EndFight(gm);
            Assert(decider.Asked.Last() == "Break 2/3" && first.Fought == 1 && first.NextFightAt == Hour + 2 * Hour && decider.Context.TimeLeft == 2 * Hour, "After it comes a break, two hours at most", decider.Asked.Last());
            Assert(Foes(gm).Count == 0 && Betrayed(gm) == "", "in which nothing is seen of the next fight", Betrayed(gm));
            decider.GoOn();
            Assert(_placed.Count == 2 && clock.Now == Hour, "The party may set out at once: no time has passed when the second fight begins (W10)", $"({_placed.Count}, {clock})");

            EndFight(gm);
            gm.WaitInCamp(decider.Context, 100);
            Assert(clock.Now == Hour + 100 && decider.Context.TimeLeft == 2 * Hour - 100, "In the next break it waits ten minutes", clock.ToString());
            gm.WaitInCamp(decider.Context, 99999);
            Assert(clock.Now == 3 * Hour && decider.Context.TimeLeft == 0, "It can wait no longer than the two hours", clock.ToString());
            decider.GoOn();

            foreach (CharacterController hero in party)
                hero.Stats.Level = 3;
            EndFight(gm);
            FightDay second = gm.Campaign.NextDay;
            Assert(decider.Asked.Last() == "DayOff 1/4" && decider.Day == second && second != first && second.Number == 2 && second.PartyLevelAtRoll == 3 && gm.Campaign.Stage == LoopStage.DayOff,
                "After the third fight comes the day off, and the next day is rolled already: four fights for a party that has reached 3rd level", decider.Asked.Last());
            Assert(first.Fights.Count == 3 && first.Fought == 3, "The day it reached 3rd level on kept its three (R29)");
            foreach (CharacterController hero in party)
                hero.Stats.Level = 1;
            dawns = 0;
            decider.GoOn();
            Assert(decider.Asked.Last() == "Morning 1/4" && gm.Campaign.NextDay == second && second.Fights.Count == 4, "The next morning is that day's, not rolled again", decider.Asked.Last());
            Assert(clock.ToString() == "day 3, 7:00" && dawns == 2 && decider.Context.TimeLeft == Hour, "It is 7:00 after two nights and the free day between them (R10)", $"({clock}, {dawns} dawns)");
            Assert(Names(decider.Asked) == "Morning 1/3, Break 2/3, Break 3/3, DayOff 1/4, Morning 1/4" && _placed.Count == 3, "Every stage was asked about once", Names(decider.Asked));
        }
        finally
        {
            gm.Campaign.Clock.DawnPassed -= dawn;
        }
    }

    /// <summary>The same way through the player's screen.</summary>
    private static void TestScreens(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CampaignClock clock = gm.Campaign.Clock;
        int before = _placed.Count;
        Assert(TextOf(gm, "CampTitle") == "MORNING" && BottomRow(gm) == "To the fight, Wait" && !ListOpen(gm), "The player sees the first morning, in which he can go on or wait", $"({TextOf(gm, "CampTitle")}; {BottomRow(gm)})");
        Assert(Betrayed(gm) == "" && TextOf(gm, "CampNextFight") == "The next fight (fight 1 of 3): Nothing is known.", "that names no foe", Betrayed(gm) + "; " + TextOf(gm, "CampNextFight"));
        Click(gm, "CampGoOn");
        Assert(_placed.Count == before + 1 && Foes(gm).Count > 0 && !gm.CampUI.IsOpen && !gm.WaitingForCamp && clock.Now == Hour, "\"To the fight\" leads to it at 8:00", $"({_placed.Count - before}, {clock})");

        EndFight(gm);
        Assert(TextOf(gm, "CampTitle") == "BETWEEN TWO FIGHTS" && BottomRow(gm) == "To the fight, Wait", "In the break the player can fight or wait", BottomRow(gm));
        Assert(Betrayed(gm) == "", "and learns nothing of the next fight", Betrayed(gm));
        Click(gm, "CampWait");
        Assert(BottomRow(gm) == "To the fight, Wait, 10 minutes, An hour, All but the last minute", "\"Wait\" offers its three lengths (M13)", BottomRow(gm));
        Click(gm, "CampWait");
        Assert(BottomRow(gm) == "To the fight, Wait", "and takes them back", BottomRow(gm));
        Click(gm, "CampWait");
        Click(gm, "CampWait1");
        Assert(clock.Now == 2 * Hour && TextOf(gm, "CampClock").Contains("Time left: 1 h") && BottomRow(gm) == "To the fight, Wait", "An hour passes, and the screen shows it", TextOf(gm, "CampClock"));
        Click(gm, "CampWait");
        Click(gm, "CampWait0");
        Click(gm, "CampWait");
        Assert(BottomRow(gm) == "To the fight, Wait, 10 minutes, (An hour), All but the last minute" && clock.Now == 2 * Hour + 100, "With 50 minutes left an hour cannot be waited", BottomRow(gm));
        Click(gm, "CampWait2");
        Assert(clock.Now == 3 * Hour - 10 && BottomRow(gm) == "To the fight, (Wait)", "In the last minute only the fight is left", $"({clock.Now}; {BottomRow(gm)})");
        Click(gm, "CampGoOn");
        Assert(_placed.Count == before + 2 && !gm.WaitingForCamp && clock.Now == 3 * Hour - 10, "\"To the fight\" begins it now", $"({_placed.Count - before}, {clock.Now})");

        EndFight(gm);
        Click(gm, "CampGoOn");
        EndFight(gm);
        party[3].Spellcasting.ClearPreparedSpells();
        Assert(TextOf(gm, "CampTitle") == "DAY OFF" && BottomRow(gm) == "Rest until the next fight day" && Betrayed(gm) == "", "The day off has one way on, and names no foe either", $"({BottomRow(gm)}; {Betrayed(gm)})");
        Click(gm, "CampGoOn");
        Assert(TextOf(gm, "CampTitle") == "MORNING" && TextOf(gm, "CampClock").StartsWith("Day 3, 7:00", StringComparison.Ordinal) && gm.WaitingForCamp,
            "It leads to the next morning, without a question about unprepared spells", TextOf(gm, "CampTitle") + ", " + TextOf(gm, "CampClock"));
        Click(gm, "CampGoOn");
        Assert(gm.WaitingForCamp && Find(gm, "Confirm") != null, "which that morning asks");
        Click(gm, "Cancel");
        Assert(_placed.Count == before + 4 && clock.ToString() == "day 3, 8:00", "The second day's first fight begins at 8:00", $"({_placed.Count - before}, {clock})");
    }

    private static void TestDefeat(GameManager gm)
    {
        NewCampaign(gm);
        Click(gm, "CampGoOn");
        gm.Harness_ShowDefeatScreen();
        Assert(gm.Campaign.Stage == LoopStage.Over && gm.WaitingForDefeatChoice && gm.CombatUI.IsDefeatPanelOpen && !gm.WaitingForCamp, "A lost fight is the end of the campaign", gm.Campaign.Stage.ToString());
        Click(gm, "NewParty");
        Assert(gm.StartMenuUI.IsOpen && gm.Mode == SessionMode.Skirmish && gm.Campaign.NextDay == null && gm.Campaign.Members.Count == 0 && !gm.WaitingForCamp && Foes(gm).Count == 0,
            "and leads to the start menu, with nothing of it left", $"({gm.Mode}, {gm.Campaign.Members.Count} members)");
    }
}
}
#endif
