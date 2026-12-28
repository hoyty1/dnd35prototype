#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// The numbers of the campaign soak (CampaignStats; gameplay loop step 9) on records made by hand: the columns of both
    /// files, what a leg's line counts, the report over a campaign lost in its first fight and one that stops at its last leg,
    /// and the merge of two runs. No fight, no scene. Either mode.
    /// </summary>
    public static class CampaignStatsTests
    {
        private static int _passed;
        private static int _failed;

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;
            Debug.Log("====== CAMPAIGN STATS TESTS (gameplay loop step 9) ======");
            TestColumns();
            TestLegLine();
            TestPartyLines();
            TestLostAtLegOne();
            TestStopsAtTheCap();
            TestPlayedAgain();
            TestMerge();
            Debug.Log($"====== Campaign Stats Results: {_passed} passed, {_failed} failed ======");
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

        // ── Records made by hand ────────────────────────────────────────

        private static CampaignRun Run(int seed, int maxLegs = 12, int rep = 1)
            => new CampaignRun(new ScenarioDef { Id = "campaign/test", Campaign = new CampaignSpec { MaxLegs = maxLegs } }, seed, rep, null);

        private static HeroRecord Hero(string key, int hp, int maxHp, int xp = 0, int pending = 0)
            => new HeroRecord { Key = key, Name = key, Level = 1, Hp = hp, MaxHp = maxHp, Xp = xp, PendingLevelUps = pending, Down = hp < 0, Dead = hp <= -10, State = "Healthy", ClassLevels = "Fighter 1" };

        /// <summary>The next fight of <paramref name="run"/>: two heroes of 10 hit points, of which the first loses <paramref name="lost"/>; 100 gp in coins, two items of 50 gp.</summary>
        private static LegRecord Add(CampaignRun run, Outcome outcome, int partyLevel, int lost, int xpEach, int levelsEach = 0, string stop = null)
        {
            LegRecord last = run.Legs.LastOrDefault();
            bool won = outcome == Outcome.Victory;
            var leg = new LegRecord
            {
                Leg = run.NextLeg(last?.Leg, partyLevel), Encounter = "1d4\trats", Outcome = outcome, Rounds = 3, Enemies = 4, DungeonLevel = 1,
                TableLevel = 1, ComputedLevel = 4, GoldStart = last != null ? last.GoldEnd : 1000, StopReason = stop, SceneObjects = 500 + run.Legs.Count
            };
            run.StopReason = stop;
            run.Legs.Add(leg);
            leg.GoldEnd = leg.GoldStart;
            leg.Start.AddRange(new[] { Hero("a", 10, 10), Hero("b", 10, 10) });
            leg.FightEnd.AddRange(new[] { Hero("a", 10 - lost, 10), Hero("b", 10, 10) });
            if (!won)
                return leg;
            leg.Coins = 100;
            leg.GoldEnd += 100;
            leg.TreasureGp = 150;
            leg.XpEach = xpEach;
            leg.Looted.AddRange(new[] { "dagger", "cloak" });
            leg.LootedListGp = 100;
            leg.AfterLoot.AddRange(new[] { Hero("a", 10 - lost, 10, xpEach, levelsEach), Hero("b", 10, 10, xpEach, levelsEach) });
            leg.AfterRest.AddRange(new[] { Hero("a", 10, 10, xpEach), Hero("b", 10, 10, xpEach) });
            leg.HandedOver.AddRange(leg.AfterRest);
            return leg;
        }

        private static string Field(string line, string column) => line.Split('\t')[Array.IndexOf(CampaignStats.LegColumns, column)];
        private static string Fields(string line, params string[] columns) => string.Join(" ", columns.Select(c => Field(line, c)));

        /// <summary>A value of a report by its path, as text; "none" where there is none.</summary>
        private static string At(JsonObj o, params string[] path)
        {
            object at = o;
            foreach (string key in path)
                at = (at as JsonObj)?.Get(key);
            return at == null ? "none" : Convert.ToString(at, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The report's name for the campaigns of at most <paramref name="maxLegs"/> fights.</summary>
        private static string Group(int maxLegs = 12) => "campaign/test from level 1, at most " + maxLegs + " fights";

        // ── The tests ───────────────────────────────────────────────────

        private static void TestColumns()
        {
            // The order is part of the files: later steps append, and older files are read by it.
            string legs = string.Join(" ", CampaignStats.LegColumns);
            Assert(legs.StartsWith("seed rep leg partyLevel dungeonLevel encounter enemies elTable elCode outcome rounds hpLostPct spellLevelsPct dailyUsesSpent heroesDown "
                    + "heroesDead xpEach levelsGained coins itemsTaken itemsListGp goldAfter legCheck errorsBetween restsSoFar clock day fightOfDay fightsToday startLevel "
                    + "scenario stop heroes treasureGp objects levelUpCon maxLegs hash recordHash statsErrors gameDay gameFight fightsPlanned levelAtRoll clockStart daysOff", StringComparison.Ordinal), "The columns of campaign-legs.tsv keep their places", legs);
            string party = string.Join(" ", CampaignStats.PartyColumns);
            Assert(party.StartsWith("seed rep leg moment hero hp maxHp nonlethal slotsLeft usesLeft conditions spells abilityHarm diseases poisons xp classLevels consumables "
                    + "scenario state conMod levelUpCon", StringComparison.Ordinal), "The columns of campaign-party.tsv keep their places", party);
            Assert(CampaignStats.LegColumns.Distinct().Count() == CampaignStats.LegColumns.Length && CampaignStats.PartyColumns.Distinct().Count() == CampaignStats.PartyColumns.Length,
                "No column stands twice");
        }

        private static void TestLegLine()
        {
            CampaignRun run = Run(7);
            Add(run, Outcome.Victory, 1, 0, 25);
            LegRecord leg = Add(run, Outcome.Victory, 1, 25, 75, levelsEach: 1);
            // The first hero dies with two slots of 1st level and one of 2nd spent, and a cantrip; he has 3 of 5 turnings left.
            HeroRecord start = leg.Start[0], end = leg.FightEnd[0];
            start.Slots[0] = (3, 3); start.Slots[1] = (3, 3); start.Slots[2] = (1, 1);
            end.Slots[0] = (2, 3); end.Slots[1] = (1, 3); end.Slots[2] = (0, 1);
            start.Uses["turning"] = 5; end.Uses["turning"] = 3;
            leg.CheckNotes.Add("1 loose items on the map");
            leg.CheckNotes.Add("a\nb");
            leg.Errors.Add("error: x");
            leg.AfterRest[0].ConMod = 1; leg.AfterRest[0].LastLevelUpCon = 3;
            leg.TraceHash = "abc";
            leg.ClockEnd = 1234567;
            leg.StatsErrors.Add("the loot's value: x");
            string line = CampaignStats.LegLine(run, leg);
            Assert(line.Split('\t').Length == CampaignStats.LegColumns.Length && !line.Contains("\n"), "A line has every column, and no text breaks it", line);
            string got = Fields(line, "seed", "rep", "leg", "partyLevel", "dungeonLevel", "enemies", "elTable", "elCode", "outcome", "rounds");
            Assert(got == "7 1 2 1 1 4 1 4 Victory 3" && Field(line, "encounter") == "1d4 rats", "Which fight it was", got + " " + Field(line, "encounter"));
            got = Fields(line, "hpLostPct", "spellLevelsPct", "dailyUsesSpent", "heroesDown", "heroesDead");
            Assert(got == "50 80 2 1 1", "Hit points count down to 0 and no further, spell levels without the cantrips, uses, who is down and dead", got);
            got = Fields(line, "xpEach", "levelsGained", "coins", "itemsTaken", "itemsListGp", "goldAfter", "treasureGp");
            Assert(got == "75 2 100 2 100 1200 150", "XP, levels and loot", got);
            got = Fields(line, "legCheck", "errorsBetween", "restsSoFar", "day", "fightOfDay", "fightsToday", "startLevel", "heroes", "objects");
            Assert(got == "1 loose items on the map; a b 1 1 1 2 3 1 2 501" && Field(line, "clock") == "1234567", "What the leg check found, one rest before it, day and fight, and the clock at the fight's end", got);
            Assert(Field(line, "levelUpCon") == "a +3 for +1", "A hero whose new level counted a spell's Constitution is named (CHR-195)", Field(line, "levelUpCon"));
            got = Fields(line, "maxLegs", "hash", "statsErrors");
            Assert(got == "12 abc the loot's value: x" && Field(line, "recordHash") == ScenarioTrace.Hash(leg.Lines()), "The cap, the hashes of trace and record, and a number that could not be read", got);
            string record = Field(line, "recordHash");
            string[] game = { "gameDay", "gameFight", "fightsPlanned", "levelAtRoll", "clockStart", "daysOff" };
            Assert(Fields(line, game) == "    0 ", "In the skirmish the game counts no days", "'" + Fields(line, game) + "'");
            leg.GameDay = 2; leg.GameFight = 1; leg.FightsPlanned = 3; leg.LevelAtRoll = 1; leg.ClockStart = 29400; leg.DaysOff = 1;
            line = CampaignStats.LegLine(run, leg);
            Assert(Fields(line, game) == "2 1 3 1 29400 1" && Field(line, "recordHash") == record, "In campaign mode its days are in the line, and not in the record's hash", Fields(line, game));
        }

        private static void TestPartyLines()
        {
            CampaignRun run = Run(7);
            LegRecord leg = Add(run, Outcome.Victory, 1, 4, 25);
            HeroRecord hero = leg.Start[0];
            hero.Slots[1] = (1, 2);
            hero.Uses["turning"] = 4;
            hero.Consumables["potion_healing"] = 2;
            hero.Conditions = "Shaken";
            List<string> lines = CampaignStats.PartyLines(run, leg).ToList();
            string moments = string.Join(",", lines.Select(l => l.Split('\t')[3] + " " + l.Split('\t')[4] + " " + l.Split('\t')[5]));
            Assert(moments == "start a 10,start b 10,fight end a 6,fight end b 10,next start a 10,next start b 10"
                   && lines.All(l => l.Split('\t').Length == CampaignStats.PartyColumns.Length), "Three lines for each hero and fight", moments);
            string got = CampaignStats.EventLine(hero);
            Assert(got == "hero a | hp 10 | maxHp 10 | nonlethal 0 | slotsLeft 1:1/2 | usesLeft turning:4 | conditions Shaken | xp 0 | classLevels Fighter 1 | consumables potion_healing:2 | state Healthy | conMod +0",
                "The trace's party event has the hero's line with names", got);
            leg = Add(Run(8), Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
            Assert(CampaignStats.PartyLines(run, leg).Count() == 4, "A lost fight has no next start");
        }

        private static void TestLostAtLegOne()
        {
            CampaignRun run = Run(1);
            Add(run, Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
            JsonObj report = CampaignStats.Aggregate("r", new[] { run });
            string got = string.Join(" ", new[] { "campaigns", "fights", "unfinished" }.Select(k => At(report, Group(), k))) + " " + At(report, Group(), "stops", "lost") + " "
                + At(report, Group(), "byPartyLevel", "1", "campaignsLost") + " " + At(report, Group(), "byFightOfDay", "1", "campaignsLost") + " " + At(report, Group(), "byFightOfDay", "1", "heroesDead");
            Assert(got == "1 1 0 1 1 1 1", "A campaign lost in its first fight is one lost campaign, by level and by fight of the day", got);
            CampaignRun later = Run(5);
            Add(later, Outcome.Victory, 1, 0, 25);
            Add(later, Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
            CampaignRun higher = Run(6);
            Add(higher, Outcome.Defeat, 2, 25, 0, stop: CampaignRun.Lost);
            var lostTo = (CampaignStats.Aggregate("r", new[] { run, later, higher }).Get(Group()) as JsonObj)?.Get("lostAtFirstLevelTo") as List<string>;
            Assert(lostTo != null && lostTo.SequenceEqual(new[] { "1d4 rats (table 1): 2 of 3" }), "The rows that ended a campaign at 1st level, with how often they were met there", lostTo != null ? string.Join(", ", lostTo) : "none");
            got = At(report, Group(), "fightsPerLevel", "wonFightsPerLevel") + " " + At(report, Group(), "byPartyLevel", "1", "xpEach") + " " + At(report, Group(), "byPartyLevel", "1", "atPar", "meansUsedPct");
            Assert(got == "none none 50", "Without a won fight there is no XP and no number of fights per level", got);

            run = Run(2);
            Add(run, Outcome.Victory, 1, 0, 25, stop: CampaignRun.LostAfterVictory);
            report = CampaignStats.Aggregate("r", new[] { run });
            got = At(report, Group(), "byPartyLevel", "1", "won") + " " + At(report, Group(), "byPartyLevel", "1", "campaignsLost");
            Assert(got == "0 1", "Dying of poison after the victory loses the campaign", got);
            run = Run(3);
            Add(run, Outcome.Halted, 1, 0, 0, stop: CampaignRun.Aborted);
            report = CampaignStats.Aggregate("r", new[] { run });
            Assert(At(report, Group(), "fights") == "1" && At(report, Group(), "unfinished") == "1" && At(report, Group(), "byPartyLevel", "1", "fights") == "none", "A fight that was cut off counts in no table");
            run = Run(4);
            Add(run, Outcome.Victory, 1, 0, 0, stop: CampaignRun.Fault);
            report = CampaignStats.Aggregate("r", new[] { run });
            Assert(At(report, Group(), "unfinished") == "1" && At(report, Group(), "byPartyLevel", "1", "won") == "none", "Nor does a won fight after which a fault came: its loot and XP may be missing");
        }

        private static CampaignRun Capped(int seed, int rep = 1)
        {
            CampaignRun run = Run(seed, 4, rep);
            Add(run, Outcome.Victory, 1, 2, 75);
            Add(run, Outcome.Victory, 1, 4, 25, levelsEach: 1);
            Add(run, Outcome.Victory, 2, 0, 50).TableLevel = 2;
            Add(run, Outcome.Victory, 2, 0, 50, stop: CampaignRun.AllPlayed);
            return run;
        }

        private static void TestStopsAtTheCap()
        {
            JsonObj report = CampaignStats.Aggregate("r", new[] { Capped(1) });
            string got = At(report, Group(4), "stops", CampaignRun.AllPlayed) + " " + At(report, Group(4), "byPartyLevel", "1", "won") + " " + At(report, Group(4), "byPartyLevel", "2", "won") + " "
                + At(report, Group(4), "byFightOfDay", "1", "fights") + " " + At(report, Group(4), "levelsReached");
            Assert(got == "1 2 2 2 2:1", "A campaign that plays all its fights ends by the cap, its fights counted by level and by fight of the day", got);
            got = string.Join(" ", new[] { "begun", "allFightsWon", "wonPerDay" }.Select(k => At(report, Group(4), "fightDays", k))) + " " + At(report, Group(4), "byPartyLevel", "1", "heroesDownPerFight");
            Assert(got == "2 1 2 0", "Two days begun, the second cut off by the cap: two fights won a day", got);
            CampaignRun last = Run(2, 1);
            Add(last, Outcome.Victory, 1, 0, 75, levelsEach: 1, stop: CampaignRun.AllPlayed);
            Assert(At(CampaignStats.Aggregate("r", new[] { last }), Group(1), "levelsReached") == "2:1", "A level gained by the campaign's last fight is reached too");
            got = At(report, Group(4), "fightsPerLevel", "wonFightsPerLevel") + " " + At(report, Group(4), "byPartyLevel", "1", "wonFightsPerLevelByXp");
            Assert(got == "4 20", "Won fights per level gained, and by the XP of a won fight", got);
            got = At(report, Group(4), "byPartyLevel", "1", "atPar", "xpEach") + " of " + At(report, Group(4), "byPartyLevel", "1", "atPar", "xpEachBook") + ", "
                + At(report, Group(4), "byPartyLevel", "1", "atPar", "meansUsedPct") + ", " + At(report, Group(4), "byPartyLevel", "2", "atPar", "fights") + ", " + At(report, Group(4), "byPartyLevel", "2", "atPar", "xpEachBook");
            Assert(got == "50 of 75, 15, 1, 150", "Fights at par are those whose table level is the party's", got);
            got = At(report, Group(4), "treasureByTableLevel", "1", "takenGp") + " " + At(report, Group(4), "treasureByTableLevel", "1", "rolledGp") + " " + At(report, Group(4), "treasureByTableLevel", "1", "elCode")
                + " " + At(report, Group(4), "treasureByTableLevel", "2", "won");
            Assert(got == "200 150 4 1", "Treasure by the table's encounter level: what was taken, what was rolled, the level the game computed", got);
            // Two fights: 1,000 + 200 gp and items of 200, for two heroes.
            got = At(report, Group(4), "wealthOnReachingLevel", "2", "campaigns") + " " + At(report, Group(4), "wealthOnReachingLevel", "2", "gpEach");
            Assert(got == "1 700", "Wealth of each hero when the party begins a fight at a new level", got);
        }

        private static void TestPlayedAgain()
        {
            // Seed 1 as repeat=2 plays it, and seed 2, whose first try was cut off.
            CampaignRun again = Capped(1, 2), cut = Run(2, 4), whole = Run(2, 4, rep: 2);
            Add(cut, Outcome.Victory, 1, 0, 75, stop: CampaignRun.Interrupted);
            Add(whole, Outcome.Victory, 1, 0, 75);
            Add(whole, Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
            JsonObj report = CampaignStats.Aggregate("r", new[] { Capped(1), again, cut, whole });
            string got = string.Join(" ", new[] { "campaigns", "seeds", "playedAgain", "fights", "unfinished" }.Select(k => At(report, Group(4), k))) + " " + At(report, Group(4), "stops", "lost");
            Assert(got == "2 1,2 2 6 0 1", "A seed played again counts once, by the campaign that came to a result, and the report says how many were left out", got);
            CampaignRun shorter = Run(1);
            Add(shorter, Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
            report = CampaignStats.Aggregate("r", new[] { Capped(1), shorter });
            got = At(report, Group(4), "campaigns") + " " + At(report, Group(4), "fights") + ", " + At(report, Group(), "campaigns") + " " + At(report, Group(), "fights");
            Assert(got == "1 4, 1 1", "Campaigns with another number of fights are a report of their own", got);
        }

        private static void TestMerge()
        {
            string root = Path.Combine(Path.GetTempPath(), "dnd-campaign-stats-" + Guid.NewGuid().ToString("N"));
            try
            {
                // A run id that is a whole path is taken as it is, so nothing is written among the real runs.
                string a = Path.Combine(root, "a"), b = Path.Combine(root, "b"), none = Path.Combine(root, "none");
                foreach (string dir in new[] { a, b, none })
                    Directory.CreateDirectory(dir);
                CampaignRun lost = Run(2, 4);
                Add(lost, Outcome.Defeat, 1, 25, 0, stop: CampaignRun.Lost);
                CampaignStats.WriteRows(a, new[] { Capped(1) });
                CampaignStats.WriteRows(b, new[] { Capped(3), lost });
                string[] legs = File.ReadAllLines(Path.Combine(b, CampaignStats.LegsFile)), party = File.ReadAllLines(Path.Combine(b, CampaignStats.PartyFile));
                Assert(legs.Length == 6 && legs[0] == string.Join("\t", CampaignStats.LegColumns) && party.Length == 1 + 4 * 6 + 4 && party[0] == string.Join("\t", CampaignStats.PartyColumns),
                    "Both files begin with their column names, one line for each fight, three for each hero and won fight", legs.Length + ", " + party.Length);
                JsonObj merged = CampaignStats.MergeRuns(new[] { a, b, none });
                JsonObj report = merged.Get("campaign") as JsonObj;
                string got = At(report, Group(4), "campaigns") + " " + At(report, Group(4), "fights") + " " + At(report, Group(4), "stops", CampaignRun.AllPlayed) + " " + At(report, Group(4), "stops", "lost") + " "
                    + At(report, Group(4), "byPartyLevel", "1", "won") + " " + At(report, Group(4), "wealthOnReachingLevel", "2", "campaigns");
                Assert(got == "3 9 2 1 4 2", "The merge adds the runs up, and the seeds of all runs are one soak", got);
                Assert((merged.Get("runs") as List<string>)?.Count == 2 && (merged.Get("runsWithoutCampaigns") as List<string>)?.Count == 1, "A run without campaigns is named");
                Assert(Json.Serialize(CampaignStats.MergeRuns(new[] { a }).Get("campaign")) == Json.Serialize(CampaignStats.Aggregate("a", new[] { Capped(1) })),
                    "The file gives the same report as the run itself");
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }
    }
}
#endif
