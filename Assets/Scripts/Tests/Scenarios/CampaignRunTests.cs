#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>
    /// The bookkeeping of the harness's campaigns (CampaignRun, CampaignSpec; gameplay loop step 4) without a fight: days and
    /// fights of the day, the seeds and ids of the legs, the validation, the legs= option, and that a scenario without a
    /// campaign keeps its own seed. The legs themselves are played by campaign/smoke. Either mode.
    /// </summary>
    public static class CampaignRunTests
    {
        private static int _passed;
        private static int _failed;

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;
            Debug.Log("====== CAMPAIGN RUN TESTS (gameplay loop step 4) ======");
            TestDays();
            TestSeedsAndIds();
            TestDayDice();
            TestCounters();
            TestValidation();
            TestOption();
            TestEnds();
            Debug.Log($"====== Campaign Run Results: {_passed} passed, {_failed} failed ======");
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
                Debug.LogError($"  [FAIL] {testName}{(detail != null ? " - " + detail : string.Empty)}");
            }
        }

        private static ScenarioDef Def(CampaignSpec spec, int heroLevel = 1)
            => new ScenarioDef
            {
                Id = "campaign/test",
                Campaign = spec,
                Actors = new List<ActorSpec> { new ActorSpec { Key = "hero", Source = ActorSource.QuickStart("Fighter", heroLevel), Pos = new Vector2Int(1, 1) } }
            };

        private static void TestDays()
        {
            var run = new CampaignRun(Def(new CampaignSpec()), 1, 1, null);
            // The party reaches 3rd level after its second fight: day 1 keeps its three fights, day 2 has four.
            int[] levels = { 1, 1, 3, 3, 3, 3, 3, 3 };
            CampaignLeg leg = null;
            var days = new List<string>();
            foreach (int level in levels)
            {
                leg = run.NextLeg(leg, level);
                days.Add($"{leg.Number}:{leg.Day}.{leg.FightOfDay}/{leg.FightsToday}");
            }
            string got = string.Join(" ", days);
            Assert(got == "1:1.1/3 2:1.2/3 3:1.3/3 4:2.1/4 5:2.2/4 6:2.3/4 7:2.4/4 8:3.1/4",
                "Three fights a day below 3rd level, four from 3rd; a level gained at noon adds no fight to the day", got);
            string Rests(LegCarry carry)
            {
                var r = new CampaignRun(Def(new CampaignSpec { Carry = carry }), 1, 1, null);
                CampaignLeg l = null;
                return string.Concat(Enumerable.Range(0, 6).Select(i => r.RestsAfter(l = r.NextLeg(l, 1)) ? "R" : "-"));
            }
            got = Rests(LegCarry.Fresh) + " " + Rests(LegCarry.Day) + " " + Rests(LegCarry.CarryOn);
            Assert(got == "RRRRRR --R--R ------", "The party rests after every fight (Fresh), after a day's last (Day) or never (CarryOn)", got);
            Assert(run.MaxLegs == 12 && new CampaignRun(Def(new CampaignSpec()), 1, 1, 6).MaxLegs == 6, "legs= wins over MaxLegs");
        }

        private static void TestSeedsAndIds()
        {
            var run = new CampaignRun(Def(new CampaignSpec()), 7, 1, null);
            var job = new ScenarioJob { Def = run.Def, Seed = 7 };
            Assert(job.DiceSeed == 7 && !job.PartyCarriedOver, "A job of no campaign rolls with its own seed");
            CampaignLeg first = run.NextLeg(null, 1);
            run.Enter(job, first);
            Assert(job.Def.Id == "campaign/test/leg-01" && run.Def.Id == "campaign/test" && !job.PartyCarriedOver, "The first leg has an id of its own; the scenario keeps its id", job.Def.Id);
            Assert(job.DiceSeed == 7000022 && job.Seed == 7, "The leg's dice have the leg's seed, the job keeps the campaign's", job.DiceSeed.ToString());
            run.Enter(job, run.NextLeg(first, 1));
            Assert(job.Def.Id == "campaign/test/leg-02" && job.DiceSeed == 7000023 && job.PartyCarriedOver, "The second leg takes the party over");
            Assert(!ScenarioRunner.CanPairInformation(run.Def), "info=pair leaves a campaign out");
        }

        /// <summary>A fight day has dice of its own (step 25), and who waits out the breaks.</summary>
        private static void TestDayDice()
        {
            Assert(CampaignRun.DaySeed(7, 2) == 7000523 && Enumerable.Range(1, 20).All(day => CampaignRun.DaySeed(7, day) > CampaignRun.LegSeed(7, 99)),
                "The days' seeds are apart from those of the legs, of which there are at most 99");
            CampaignSpec Days(bool waits = false) => new CampaignSpec { Mode = SessionMode.Campaign, WaitsOutBreaks = waits };
            DayPolicy policy = new CampaignRun(Def(Days()), 7, 1, null).Days;
            string Rolled(int before, int day)
            {
                Random.InitState(before); // what the fight before left of the dice
                float next = Random.value;
                Random.InitState(before);
                FightDay rolled = null;
                policy.WithDayDice(day, () => rolled = FightDayRoller.Roll(day, 1));
                return string.Join("; ", rolled.Fights.Select(f => f.Definition.Name + " " + f.SpawnSeed)) + (Random.value == next ? "" : "; the dice moved on");
            }
            Random.State outside = Random.state;
            string first = Rolled(1, 2), second = Rolled(2, 2), other = Rolled(1, 3);
            Random.state = outside;
            Assert(first == second && first != other && !first.Contains("the dice moved on"),
                "Whatever was rolled before, a day is the same, the next day is another, and the dice outside go on where they were", first + " / " + second + " / " + other);
            Assert(!policy.WaitsOutBreaks && new CampaignRun(Def(Days(true)), 7, 1, null).Days.WaitsOutBreaks && new CampaignRun(Def(Days()), 7, 1, null, fullBreaks: true).Days.WaitsOutBreaks
                   && new CampaignRun(Def(new CampaignSpec()), 7, 1, null, fullBreaks: true).Days == null,
                "A party waits out its breaks by its scenario or by break=full, and the skirmish has no breaks");
        }

        /// <summary>The check that the counts of rounds follow the clock between two fights (step 29).</summary>
        private static void TestCounters()
        {
            CounterRecord At(long clock, params (string name, int left)[] counters)
            {
                var r = new CounterRecord { Clock = clock };
                r.Heroes["hero"] = counters.Select(c => new RoundCounter(c.name, c.left, c.left > 0 ? n => { } : (Action<int>)null)).ToList();
                return r;
            }
            string Problems(CounterRecord before, CounterRecord after) => string.Join(" / ", CounterRecord.Problems(before, after));
            CounterRecord start = At(100, ("bless", 50), ("shield", 10), ("bleeding", 0), ("bane", 11), ("bane", 30));
            Assert(Problems(start, At(110, ("bless", 40), ("bleeding", 0), ("bane", 1), ("bane", 20), ("fatigue", 5))) == "",
                "Ten rounds later each count is ten lower or over, and a new one is no problem", Problems(start, At(110, ("bless", 40), ("bane", 1), ("bane", 20))));
            Assert(Problems(start, start) == "" && Problems(start, null) == "" && start.ToString() == "hero: bless 50, shield 10, bleeding, bane 11, bane 30", "No time, no change", start.ToString());
            Assert(Problems(start, At(110, ("bless", 50), ("bane", 1), ("bane", 20))).Contains("hero's bless went from 50 to 50"), "A frozen count is found");
            Assert(Problems(start, At(110, ("bless", 40), ("shield", 1), ("bane", 1), ("bane", 20))).Contains("shield"), "One that outlives its rounds too");
            Assert(Problems(start, At(110, ("bless", 40), ("bane", 20))).Contains("bane went from 11, 30 to 20"), "And one that ended before its time");
            var fallen = new CounterRecord { Clock = 110 };
            Assert(Problems(start, fallen) == "", "Who died in between has no counts left");
        }

        private static void TestValidation()
        {
            Assert(Def(new CampaignSpec()).Validate().Count == 0, "A campaign with a party of its start level is valid");
            Assert(Def(new CampaignSpec { StartLevel = 3 }).Validate().Count == 1, "A 1st-level hero in a campaign from 3rd level is refused");
            Assert(Def(new CampaignSpec { StartLevel = 3 }, 3).Validate().Count == 0, "A 3rd-level one is not");
            Assert(Def(new CampaignSpec { Carry = LegCarry.Day }).Validate().Count == 0 && Def(new CampaignSpec { Carry = LegCarry.CarryOn }).Validate().Count == 0,
                "Day and CarryOn are valid since the rest can be left out (step 8)");
            ScenarioDef two = Def(new CampaignSpec());
            two.GenerateActors = ctx => null;
            Assert(two.Validate().Count == 1, "GenerateActors and a campaign exclude each other");
            two = Def(new CampaignSpec());
            two.Actors.Clear();
            Assert(two.Validate().Count == 1, "A campaign without a party is refused");
            Assert(ScenarioCatalog.Find("campaign/*").Count >= 2 && ScenarioCatalog.All.Where(d => d.Campaign != null).All(d => d.Id.StartsWith("campaign/") && !d.Tags.Contains(SoakStats.Tag)),
                "Every campaign of the catalog has a campaign/ id and stays out of the soak statistics");
        }

        private static void TestOption()
        {
            RunOptions o = RunOptions.Parse("legs=6", out string error);
            Assert(o != null && error == null && o.Legs == 6 && o.ToString().EndsWith(";legs=6"), "legs=6 is read and written", error);
            Assert(RunOptions.Parse("legs=0", out _) == null, "legs=0 is refused");
            Assert(!RunOptions.Parse("", out _).ToString().Contains("legs"), "Without the option nothing is written");
            o = RunOptions.Parse("postfight=policy", out error);
            Assert(o != null && error == null && o.PostFight == PostFightMode.Policy && o.ToString().EndsWith(";postfight=policy")
                   && RunOptions.Parse("", out _).PostFight == PostFightMode.Windows && RunOptions.Parse("postfight=none", out _) == null,
                "postfight=policy is read and written, the windows answer without it, and anything else is refused", error);
            o = RunOptions.Parse("multiclass=wizard", out error);
            Assert(o != null && error == null && o.Multiclass == "Wizard" && o.ToString().EndsWith(";multiclass=Wizard")
                   && RunOptions.Parse("", out _).Multiclass == null && RunOptions.Parse("multiclass=adept", out _) == null,
                "multiclass= takes a class a hero may have, by its own name, and nobody multiclasses without it", error);
            o = RunOptions.Parse("break=full", out error);
            Assert(o != null && error == null && o.FullBreaks && o.ToString().EndsWith(";break=full") && !RunOptions.Parse("break=none", out _).FullBreaks
                   && !RunOptions.Parse("", out _).FullBreaks && RunOptions.Parse("break=half", out _) == null,
                "break=full is read and written, without it or with break=none the party sets out at once, and anything else is refused", error);
            o = RunOptions.Parse("carry=day", out error);
            Assert(o != null && error == null && o.Carry == LegCarry.Day && o.ToString().EndsWith(";carry=day") && RunOptions.Parse("carry=carryon", out _).Carry == LegCarry.CarryOn
                   && RunOptions.Parse("", out _).Carry == null && RunOptions.Parse("carry=night", out _) == null,
                "carry= is read and written, the scenario decides without it, and anything else is refused", error);
            string hint = ScenarioCatalog.NoMatch("campaign/test/leg-07");
            Assert(hint.Contains("'campaign/test' ") && hint.Contains("legs=7,") && !ScenarioCatalog.NoMatch("rules/x").Contains("legs="), "A leg's id as a filter names the campaign and legs= to run in its place", hint);
        }

        private static void TestEnds()
        {
            CampaignSpec spec = new CampaignSpec { MaxLegs = 4 }.Check("holds", r => null);
            Assert(new CampaignRun(Def(spec), 1, 1, null).ChecksSkipped == 0 && new CampaignRun(Def(spec), 1, 1, 4).ChecksSkipped == 0
                   && new CampaignRun(Def(spec), 1, 1, 2).ChecksSkipped == 1 && new CampaignRun(Def(spec), 1, 1, 8).ChecksSkipped == 1,
                "The campaign's checks are skipped only when legs= asks for another number of fights");
            var day = new CampaignRun(Def(spec), 1, 1, null, carry: LegCarry.Day);
            CampaignLeg first = day.NextLeg(null, 1);
            Assert(day.Carry == LegCarry.Day && !day.RestsAfter(first) && day.ChecksSkipped == 1 && new CampaignRun(Def(spec), 1, 1, null, carry: LegCarry.Fresh).ChecksSkipped == 0,
                "carry= wins over the scenario's own, whose checks are then skipped");
            var run = new CampaignRun(Def(spec), 1, 1, null);
            run.Legs.Add(new LegRecord { Outcome = Outcome.Victory });
            run.Legs.Add(new LegRecord { Outcome = Outcome.Victory, StopReason = CampaignRun.LostAfterVictory });
            Assert(run.Won == 1, "A party that dies of poison after its victory has not won that fight", run.Won.ToString());
            string[] ends = { null, CampaignRun.Aborted, CampaignRun.Interrupted, "ended Halted", CampaignRun.Lost, CampaignRun.AllPlayed, CampaignRun.Fault };
            string cutOff = string.Concat(ends.Select(e => { run.StopReason = e; return run.IsCutOff ? "1" : "0"; }));
            Assert(cutOff == "1111000", "An abort or an interruption leaves a campaign to be played again; a result or a fault does not", cutOff);
        }
    }
}
#endif
