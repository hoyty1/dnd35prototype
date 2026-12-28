#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.Campaign
{
/// <summary>
/// The campaign's clock (CampaignClock; gameplay loop step 14; PHB p.138 for the units): what it shows, what it reports and
/// in which order when time passes outside a fight, and that a fight's rounds count without a report until it is asked for.
/// Play only for the last part, the clock of the game's campaign: a new campaign and crafting. That a real
/// fight adds its rounds, the surprise round too, is checked in every won leg of the harness's campaigns.
/// </summary>
public static class CampaignClockTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour, Day = SpellDurationRules.RoundsPerDay;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMPAIGN CLOCK TESTS (gameplay loop step 14) ==========");

        TestUnits();
        TestLongAdvance();
        TestCutAtTheHour();
        TestAdvanceTo();
        TestFightRounds();
        TestSurpriseRound();
        TestFightAcrossDawn();
        TestListenerPassesTime();
        TestFightDay();
        TestStartOver();

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.Economy == null)
            Assert(false, "The game's clock needs Play mode with a scene GameManager and grid");
        else
            gm.Harness_KeepSession(() => TestGameClock(gm));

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

    /// <summary>Everything the clock raises, in order: "+600 Night", "hour 9000", "dawn 9000".</summary>
    private static List<string> Listen(CampaignClock clock)
    {
        var log = new List<string>();
        clock.Advanced += (rounds, reason) => log.Add("+" + rounds + " " + reason);
        clock.HourPassed += at => log.Add("hour " + at);
        clock.DawnPassed += at => log.Add("dawn " + at);
        return log;
    }

    private static void Fight(CampaignClock clock, int rounds)
    {
        for (int i = 0; i < rounds; i++)
            clock.AddCombatRound();
    }

    private static CampaignClock At(long now)
    {
        var clock = new CampaignClock();
        clock.Advance(now, TimeReason.Action);
        return clock;
    }

    // ── The clock alone ─────────────────────────────────────────────────

    private static void TestUnits()
    {
        var clock = new CampaignClock();
        Assert(clock.Now == 0 && clock.Day == 1 && clock.HourOfDay == 7 && clock.MinuteOfHour == 0, "A campaign starts on day 1 at 7:00", clock.ToString());
        var want = new Dictionary<long, string>
        {
            { Minute - 1, "day 1, 7:00" }, { Minute, "day 1, 7:01" }, { Hour - 1, "day 1, 7:59" }, { Hour, "day 1, 8:00" },
            { 17 * Hour - 1, "day 1, 23:59" }, { 17 * Hour, "day 2, 0:00" }, { 23 * Hour, "day 2, 6:00" }, { Day, "day 2, 7:00" },
            { 30L * Day + 5 * Hour + 12 * Minute + 3, "day 31, 12:12" }, { 200000L * Day, "day 200001, 7:00" }
        };
        foreach (KeyValuePair<long, string> w in want)
        {
            var at = new CampaignClock();
            at.Advance(w.Key, TimeReason.Action);
            Assert(at.Now == w.Key && at.ToString() == w.Value, $"{w.Key} rounds later it is {w.Value} (10 rounds a minute, 600 an hour, 14,400 a day)", at.ToString());
        }
    }

    private static void TestLongAdvance()
    {
        var clock = new CampaignClock();
        List<string> log = Listen(clock);
        clock.Advance(3 * Day, TimeReason.DayOff);
        List<string> hours = log.Where(l => l.StartsWith("hour")).ToList(), dawns = log.Where(l => l.StartsWith("dawn")).ToList();
        Assert(hours.SequenceEqual(Enumerable.Range(1, 72).Select(h => "hour " + h * Hour)), "Three days are 72 hours, each reported once and in order", string.Join(", ", hours));
        Assert(dawns.SequenceEqual(new[] { "dawn " + 23 * Hour, "dawn " + 47 * Hour, "dawn " + 71 * Hour }), "and three dawns, at 6:00", string.Join(", ", dawns));
        // Per hour: the rounds, the hour, and at 6:00 the dawn.
        var want = new List<string>();
        for (int h = 1; h <= 72; h++)
        {
            want.Add("+600 DayOff");
            want.Add("hour " + h * Hour);
            if (h % 24 == 23)
                want.Add("dawn " + h * Hour);
        }
        Assert(log.SequenceEqual(want), "The rounds before an hour have passed when it is reported, and the dawn follows its hour");
    }

    private static void TestCutAtTheHour()
    {
        CampaignClock clock = At(Hour / 2);
        List<string> log = Listen(clock);
        var seen = new List<long>();
        clock.Advanced += (rounds, reason) => seen.Add(clock.Now);
        clock.Advance(2 * Hour, TimeReason.Break);
        Assert(string.Join(", ", log) == "+300 Break, hour 600, +600 Break, hour 1200, +300 Break" && clock.Now == 1500,
            "Two hours from 7:30 are cut at 8:00 and 9:00", string.Join(", ", log));
        Assert(seen.SequenceEqual(new long[] { 600, 1200, 1500 }), "The clock shows the end of a stretch when it is raised", string.Join(", ", seen));
        log.Clear();
        clock.Advance(0, TimeReason.Shopping);
        Assert(log.Count == 0 && clock.Now == 1500, "No time is no stretch", string.Join(", ", log));
        bool refused = false;
        try { clock.Advance(-1, TimeReason.Break); }
        catch (ArgumentOutOfRangeException) { refused = true; }
        Assert(refused && clock.Now == 1500 && log.Count == 0, "Time does not run back");
    }

    private static void TestAdvanceTo()
    {
        CampaignClock clock = At(15 * Hour); // 22:00
        List<string> log = Listen(clock);
        clock.AdvanceTo(CampaignClock.DawnHour, TimeReason.Night);
        Assert(clock.ToString() == "day 2, 6:00" && log.Count(l => l == "+600 Night") == 8 && log.Count(l => l.StartsWith("hour")) == 8
               && log.Count(l => l.StartsWith("dawn")) == 1 && log.Last() == "dawn " + 23 * Hour, "From 22:00 to 6:00 eight hours pass and one dawn, the last", string.Join(", ", log));
        Assert(clock.RoundsUntil(8) == 2 * Hour && clock.RoundsUntil(5) == 23 * Hour && clock.RoundsUntil(0) == 18 * Hour, "The rounds to an hour of today or of tomorrow",
            clock.RoundsUntil(8) + ", " + clock.RoundsUntil(5) + ", " + clock.RoundsUntil(0));
        Assert(clock.RoundsUntil(6) == Day, "At 6:00 the next 6:00 is tomorrow's", clock.RoundsUntil(6).ToString());
        clock.Advance(1, TimeReason.Action);
        Assert(clock.RoundsUntil(6) == Day - 1 && clock.RoundsUntil(7) == Hour - 1, "A round later it is a round nearer", clock.RoundsUntil(6) + ", " + clock.RoundsUntil(7));
        int refused = 0;
        foreach (int hour in new[] { -1, 24 })
            try { clock.RoundsUntil(hour); }
            catch (ArgumentOutOfRangeException) { refused++; }
        Assert(refused == 2, "A day has the hours 0 to 23");
    }

    private static void TestFightRounds()
    {
        var clock = new CampaignClock();
        List<string> log = Listen(clock);
        Fight(clock, Hour + 5);
        Assert(clock.Now == Hour + 5 && log.Count == 0, "A fight's rounds count and raise nothing", string.Join(", ", log));
        clock.ReportFightTime();
        clock.ReportFightTime();
        Assert(string.Join(", ", log) == "hour 600", "Asked for, the hour it crossed is reported, once", string.Join(", ", log));
        log.Clear();
        clock.Advance(Hour, TimeReason.Break);
        Assert(string.Join(", ", log) == "+595 Break, hour 1200, +5 Break", "The time after it is counted from where it ended", string.Join(", ", log));
        Fight(clock, Hour);
        log.Clear();
        clock.Advance(10, TimeReason.Aftermath);
        Assert(string.Join(", ", log) == "hour 1800, +10 Aftermath", "An hour nobody asked for is reported before more time passes", string.Join(", ", log));
    }

    /// <summary>The way GameManager counts, on a TurnService of its own: every round that begins, round 0 too.</summary>
    private static void TestSurpriseRound()
    {
        var clock = new CampaignClock();
        CharacterController a = TestHelpers.CreateWarrior("Clock A"), b = TestHelpers.CreateWarrior("Clock B");
        var host = new GameObject("CampaignClockTest_TurnService");
        try
        {
            TurnService turns = host.AddComponent<TurnService>();
            turns.OnNewRound += _ => clock.AddCombatRound();
            var all = new List<CharacterController> { a, b };
            turns.StartCombat(all, null, _ => true, all, c => c == a);
            Assert(turns.IsSurpriseRound && clock.Now == 1, "The surprise round is a round of the clock (PHB p.137)", clock.Now.ToString());
            turns.EndTurn(); // the end of round 0
            turns.EndTurn();
            turns.EndTurn(); // the end of round 1
            Assert(turns.CurrentRound == 2 && clock.Now == 3, "A fight counts the rounds that began, the surprise round among them", $"round {turns.CurrentRound}, clock {clock.Now}");
            turns.EndCombat();
        }
        finally
        {
            Object.DestroyImmediate(host);
            TestHelpers.DestroyCharacters(a, b);
        }
    }

    private static void TestFightAcrossDawn()
    {
        CampaignClock clock = At(23 * Hour - 3);
        List<string> log = Listen(clock);
        Fight(clock, 8);
        Assert(log.Count == 0, "A fight across dawn reports nothing while it runs", string.Join(", ", log));
        clock.ReportFightTime();
        Assert(string.Join(", ", log) == "hour 13800, dawn 13800", "It is reported afterwards, with the time it was", string.Join(", ", log));
        clock.ReportFightTime();
        clock.AdvanceTo(7, TimeReason.Break);
        Assert(log.Count(l => l.StartsWith("dawn")) == 1, "and once", string.Join(", ", log));
    }

    private static void TestListenerPassesTime()
    {
        CampaignClock clock = At(Hour - 10);
        List<string> log = Listen(clock);
        bool once = false;
        clock.Advanced += (rounds, reason) =>
        {
            if (once)
                return;
            once = true;
            clock.Advance(20, TimeReason.Care);
        };
        clock.Advance(Hour, TimeReason.Break);
        Assert(string.Join(", ", log) == "+10 Break, hour 600, +20 Care, +580 Break, hour 1200, +10 Break" && clock.Now == 2 * Hour + 10,
            "Time that a listener takes comes on top, and every hour is reported once and in order", string.Join(", ", log));

        // Who asks for time at 6:00 is the first to hear of it; the others hear the hour and its dawn before his time.
        log = ListenAfter(At(23 * Hour - 10), c => c.HourPassed += Once<long>(_ => c.Advance(2 * Hour, TimeReason.Care)), out clock);
        clock.Advance(20, TimeReason.Night);
        Assert(string.Join(", ", log) == "+10 Night, hour 13800, dawn 13800, +600 Care, hour 14400, +600 Care, hour 15000, +10 Night" && clock.Now == 25 * Hour + 10,
            "A listener of the hour that takes two hours at 6:00: the dawn comes before them", string.Join(", ", log));

        bool asked = false;
        log = ListenAfter(At(Hour - 10), c => c.Advanced += (rounds, reason) =>
        {
            if (asked)
                return;
            asked = true;
            c.Advance(20, TimeReason.Care);
            c.ReportFightTime();
        }, out clock);
        clock.Advance(15, TimeReason.Break);
        Assert(string.Join(", ", log) == "+10 Break, hour 600, +20 Care, +5 Break" && clock.Now == Hour + 25,
            "A listener that is told first and takes time does not get ahead of what the others hear", string.Join(", ", log));

        log = ListenAfter(At(Hour - 10), c => c.HourPassed += Once<long>(_ => c.AdvanceTo(10, TimeReason.Care)), out clock);
        clock.Advance(10, TimeReason.Break);
        Assert(string.Join(", ", log) == "+10 Break, hour 600, +600 Care, hour 1200, +600 Care, hour 1800" && clock.HourOfDay == 10 && clock.MinuteOfHour == 0,
            "A listener can advance to an hour, which is reached when the first call returns", string.Join(", ", log));

        log = ListenAfter(new CampaignClock(), c => c.HourPassed += Once<long>(_ => c.Advance(5, TimeReason.Care)), out clock);
        Fight(clock, 2 * Hour + 1);
        clock.ReportFightTime();
        Assert(string.Join(", ", log) == "hour 600, hour 1200, +5 Care" && clock.Now == 2 * Hour + 6, "Time asked for at an hour of a fight passes after all of the fight's hours", string.Join(", ", log));

        log = ListenAfter(new CampaignClock(), c => c.Advanced += (rounds, reason) =>
        {
            if (reason != TimeReason.Gear)
                return;
            c.Advance(5, TimeReason.Care);
            throw new InvalidOperationException("a listener's fault");
        }, out clock);
        bool thrown = false;
        try { clock.Advance(1, TimeReason.Gear); }
        catch (InvalidOperationException) { thrown = true; }
        clock.Advance(2, TimeReason.Break);
        Assert(thrown && string.Join(", ", log) == "+2 Break" && clock.Now == 3, "After a listener's exception the clock goes on, without the time it had asked for", string.Join(", ", log));
    }

    /// <summary>What <paramref name="clock"/> raises, heard after the listener that <paramref name="first"/> subscribes.</summary>
    private static List<string> ListenAfter(CampaignClock clock, Action<CampaignClock> first, out CampaignClock same)
    {
        first(clock);
        same = clock;
        return Listen(clock);
    }

    private static Action<T> Once<T>(Action<T> act)
    {
        bool done = false;
        return value =>
        {
            if (done)
                return;
            done = true;
            act(value);
        };
    }

    private static void TestFightDay()
    {
        var clock = new CampaignClock();
        List<string> log = Listen(clock);
        clock.AdvanceTo(CampaignClock.FirstFightHour, TimeReason.Preparation);
        for (int fight = 1; fight <= 3; fight++)
        {
            Fight(clock, 25); // a long one
            clock.ReportFightTime();
            clock.Advance(Minute, TimeReason.Aftermath);
            if (fight < 3)
                clock.Advance(2 * Hour, TimeReason.Break);
        }
        Assert(clock.Day == 1 && clock.HourOfDay == 12 && clock.MinuteOfHour < 15, "Three fights from 8:00 with two breaks of two hours end between 12:00 and 12:15", clock.ToString());
        Assert(log.Count(l => l.StartsWith("hour")) == 5 && !log.Any(l => l.StartsWith("dawn")), "Five hours pass and no dawn", string.Join(", ", log));
    }

    private static void TestStartOver()
    {
        CampaignClock clock = At(2 * Day);
        List<string> log = Listen(clock);
        Fight(clock, 2 * Hour); // never reported
        clock.StartOver();
        Assert(clock.ToString() == "day 1, 7:00" && clock.Now == 0 && log.Count == 0, "Started over, it is day 1, 7:00, and nothing is reported for it", clock + "; " + string.Join(", ", log));
        clock.ReportFightTime();
        clock.Advance(Hour, TimeReason.Break);
        Assert(string.Join(", ", log) == "+600 Break, hour 600", "Who listened still hears it, and nothing of the time before", string.Join(", ", log));

        var state = new CampaignState { LastDawn = 5 };
        CampaignClock kept = state.Clock;
        state.Clock.Advance(Day, TimeReason.DayOff);
        state.StartClockOver();
        Assert(state.Clock == kept && kept.Now == 0 && state.LastDawn == -1, "The campaign starts the clock and the last dawn over together");
        state.Clock.Advance(Day, TimeReason.DayOff);
        state.ClearHistory();
        Assert(state.Clock == kept && kept.Now == 0, "So does clearing its history");
    }

    // ── The game's clock ────────────────────────────────────────────────

    private static void TestGameClock(GameManager gm)
    {
        CampaignClock clock = gm.Campaign.Clock;
        clock.Advance(Day + 7, TimeReason.DayOff);
        gm.BeginSession(SessionMode.Skirmish);
        Assert(gm.Campaign.Clock == clock && clock.Now == 0, "A new campaign starts at 0", clock.ToString());

        clock.Advance(Day, TimeReason.DayOff);
        CharacterController crafter = TestHelpers.CreateCleric("Clock Scribe");
        try
        {
            int days = CraftingTimeTracker.TotalDaysElapsed;
            var project = new CraftingProject
            {
                Definition = new CraftableItemDefinition
                {
                    ItemId = "test_scroll_clock", DisplayName = "Scroll", RequiredFeat = CraftingFeatType.ScribeScroll, IsDynamic = true,
                    DynamicSpellId = DND35e.Identifiers.SpellNames.HOLD_PERSON
                },
                IsValid = true, Crafter = crafter.Stats, ItemCasterLevel = 3, CraftingDays = 4
            };
            bool made = CraftingExecutor.Execute(project, null).CraftedItem != null;
            Assert(made && CraftingTimeTracker.TotalDaysElapsed == days + 4 && clock.Now == Day, "Four days of crafting leave the clock alone (decision c8)",
                $"({made}, {CraftingTimeTracker.TotalDaysElapsed - days} days, {clock})");
        }
        finally
        {
            TestHelpers.DestroyCharacters(crafter);
        }
    }
}
}
#endif
