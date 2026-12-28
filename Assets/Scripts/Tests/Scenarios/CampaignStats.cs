#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Tests.Scenarios
{
    /// <summary>
    /// The numbers of a run's campaigns (gameplay loop step 9; docs/TESTING.md 3.5, "The campaign soak"): one line for each
    /// fight in campaign-legs.tsv, one for each hero and moment in campaign-party.tsv, the "campaign" part of summary.json
    /// and the merged report of a batch (campaign-&lt;batchId&gt;.json). The files are read by place, so a new column goes to
    /// the END of its list, and an older file still reads. Nothing here fails a job: a lost campaign is a result, and the
    /// numbers of the DMG stand beside the measured ones for comparison only.
    /// </summary>
    internal static class CampaignStats
    {
        public const string LegsFile = "campaign-legs.tsv", PartyFile = "campaign-party.tsv";

        /// <summary>
        /// The columns of <see cref="LegsFile"/>. "elTable": the level of the DMG table the row was rolled on
        /// (DungeonEncounterTableData.EstimateEL); the book gives no encounter level for each row, and rows of one table differ. "elCode":
        /// the level the game computes from the enemies (EncounterService.CalculateEncounterLevel, which the treasure uses). "hpLostPct":
        /// each hero's hit points at the start less those at the end, not below 0, over the party's maximum. "spellLevelsPct":
        /// the levels of the slots spent over those of all slots; cantrips count nothing. "heroesDown": below 0 hit points or
        /// unconscious at the fight's end, the dead included. "restsSoFar": full rests before this fight. "clock": the campaign's
        /// clock (CampaignClock.Now, in rounds) at the fight's end; empty in the files of before step 14. "stop": why the
        /// campaign ended with this fight. "treasureGp": the value of the DMG Table 3-5 roll alone, coins included; the items taken hold the enemies' gear as well. "objects": game objects in the scene at the start, the
        /// enemies of this fight included, for leaks.
        /// "levelUpCon": heroes whose level-up counted another Constitution modifier than they have after the rest (CHR-195).
        /// "maxLegs": the most fights the campaign may play. "hash", "recordHash": of the fight's trace and of its leg.txt; equal
        /// in two runs of the same call, they say that nothing moved. "statsErrors": numbers of this line that could not be read
        /// and stand at 0. The last six since step 25: "gameDay", "gameFight", "fightsPlanned", "levelAtRoll" and "daysOff" are
        /// the game's own count in campaign mode, empty in the skirmish, where "day" and "fightOfDay" are labels of the
        /// harness; "clockStart": the campaign's clock when the fight begins.
        /// </summary>
        public static readonly string[] LegColumns =
        {
            "seed", "rep", "leg", "partyLevel", "dungeonLevel", "encounter", "enemies", "elTable", "elCode", "outcome", "rounds",
            "hpLostPct", "spellLevelsPct", "dailyUsesSpent", "heroesDown", "heroesDead", "xpEach", "levelsGained", "coins",
            "itemsTaken", "itemsListGp", "goldAfter", "legCheck", "errorsBetween", "restsSoFar", "clock", "day", "fightOfDay",
            "fightsToday", "startLevel", "scenario", "stop", "heroes", "treasureGp", "objects", "levelUpCon",
            "maxLegs", "hash", "recordHash", "statsErrors",
            "gameDay", "gameFight", "fightsPlanned", "levelAtRoll", "clockStart", "daysOff"
        };

        /// <summary>
        /// The columns of <see cref="PartyFile"/>. "moment": start, fight end, next start (as the next fight gets the party; none
        /// after a campaign's lost fight). "levelUpCon": the Constitution modifier each level's hit points were counted with.
        /// </summary>
        public static readonly string[] PartyColumns =
        {
            "seed", "rep", "leg", "moment", "hero", "hp", "maxHp", "nonlethal", "slotsLeft", "usesLeft", "conditions", "spells",
            "abilityHarm", "diseases", "poisons", "xp", "classLevels", "consumables", "scenario", "state", "conMod", "levelUpCon"
        };

        /// <summary>
        /// The columns of a hero's line in the trace's "party" event, "hero" first. The event is in the hash of every campaign
        /// leg, so a column added to the file later must stay out of this list or it moves them all.
        /// </summary>
        private static readonly string[] EventColumns =
        {
            "hero", "hp", "maxHp", "nonlethal", "slotsLeft", "usesLeft", "conditions", "spells", "abilityHarm", "diseases", "poisons",
            "xp", "classLevels", "consumables", "state", "conMod", "levelUpCon"
        };

        // ── What the DMG expects (compared with, never enforced) ────────

        /// <summary>Encounters of the party's own level to gain a level (DMG p.41).</summary>
        private const double FightsPerLevelBook = 13.33;
        /// <summary>The part of its means a party spends on an encounter of its own level, in percent (DMG p.49).</summary>
        private const int MeansUsedBook = 20;
        /// <summary>DMG Table 3-3 (p.51): the average treasure in gp at encounter level 1 to 8.</summary>
        private static readonly int[] TreasureBook = { 300, 600, 900, 1200, 1600, 2000, 2600, 3400 };
        /// <summary>DMG Table 5-1 (p.135): a character's wealth in gp at level 2 to 8.</summary>
        private static readonly int[] WealthBook = { 900, 2700, 5400, 9000, 13000, 19000, 27000 };

        /// <summary>XP for each of four characters of <paramref name="level"/> from an encounter of that level (derived from DMG Table 2-6, p.38).</summary>
        private static int XpAtParBook(int level) => 75 * level;

        // ── The lines ───────────────────────────────────────────────────

        private static string Text(object value)
            => value is double d ? d.ToString("0.##", CultureInfo.InvariantCulture)
                : (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        private static string Line(string[] columns, JsonObj row) => string.Join("\t", columns.Select(c => Text(row.Get(c))));

        private static double Percent(double part, double whole) => whole > 0 ? 100.0 * part / whole : 0;

        /// <summary>The line of one fight.</summary>
        public static string LegLine(CampaignRun run, LegRecord leg)
        {
            double hpLost = 0, hpAll = 0, levelsSpent = 0, levelsAll = 0;
            int usesSpent = 0;
            foreach (HeroRecord end in leg.FightEnd)
            {
                HeroRecord start = leg.Hero(leg.Start, end.Key);
                if (start == null)
                    continue;
                hpLost += Math.Max(0, start.Hp - Math.Max(0, end.Hp));
                hpAll += start.MaxHp;
                foreach (KeyValuePair<int, (int left, int max)> slot in start.Slots)
                {
                    int left = end.Slots.TryGetValue(slot.Key, out (int left, int max) after) ? after.left : 0;
                    levelsSpent += slot.Key * Math.Max(0, slot.Value.left - left);
                    levelsAll += slot.Key * slot.Value.max;
                }
                foreach (KeyValuePair<string, int> use in start.Uses)
                    usesSpent += Math.Max(0, use.Value - (end.Uses.TryGetValue(use.Key, out int left) ? left : 0));
            }
            var row = new JsonObj()
                .Set("seed", run.Seed).Set("rep", run.Rep).Set("leg", leg.Leg.Number).Set("partyLevel", leg.Leg.PartyLevel)
                .Set("dungeonLevel", leg.DungeonLevel).Set("encounter", leg.Encounter).Set("enemies", leg.Enemies)
                .Set("elTable", leg.TableLevel).Set("elCode", leg.ComputedLevel).Set("outcome", leg.Outcome).Set("rounds", leg.Rounds)
                .Set("hpLostPct", Percent(hpLost, hpAll)).Set("spellLevelsPct", Percent(levelsSpent, levelsAll)).Set("dailyUsesSpent", usesSpent)
                .Set("heroesDown", leg.FightEnd.Count(h => h.Down)).Set("heroesDead", leg.FightEnd.Count(h => h.Dead))
                .Set("xpEach", leg.XpEach)
                .Set("levelsGained", leg.AfterLoot.Sum(h => h.PendingLevelUps)).Set("coins", leg.Coins)
                .Set("itemsTaken", leg.Looted.Count).Set("itemsListGp", leg.LootedListGp).Set("goldAfter", leg.GoldEnd)
                .Set("legCheck", string.Join("; ", leg.CheckNotes)).Set("errorsBetween", leg.Errors.Count)
                .Set("restsSoFar", run.Legs.TakeWhile(l => l != leg).Count(l => l.AfterRest.Count > 0 && run.RestsAfter(l.Leg)))
                .Set("clock", leg.ClockEnd).Set("day", leg.Leg.Day).Set("fightOfDay", leg.Leg.FightOfDay).Set("fightsToday", leg.Leg.FightsToday)
                .Set("startLevel", run.Spec.StartLevel).Set("scenario", run.Def.Id).Set("stop", leg.StopReason)
                .Set("heroes", leg.Start.Count).Set("treasureGp", leg.TreasureGp).Set("objects", leg.SceneObjects)
                .Set("levelUpCon", string.Join("; ", leg.AfterRest.Where(h => (leg.Hero(leg.AfterLoot, h.Key)?.PendingLevelUps ?? 0) > 0 && h.LastLevelUpCon != h.ConMod)
                    .Select(h => h.Key + " " + Signed(h.LastLevelUpCon) + " for " + Signed(h.ConMod))))
                .Set("maxLegs", run.MaxLegs).Set("hash", leg.TraceHash).Set("recordHash", leg.RecordHash)
                .Set("statsErrors", string.Join("; ", leg.StatsErrors))
                .Set("gameDay", leg.GameDay).Set("gameFight", leg.GameFight).Set("fightsPlanned", leg.FightsPlanned)
                .Set("levelAtRoll", leg.LevelAtRoll).Set("clockStart", leg.ClockStart).Set("daysOff", leg.DaysOff);
            return Line(LegColumns, row);
        }

        /// <summary>The lines of the party in one fight, three for each hero as far as the fight got.</summary>
        public static IEnumerable<string> PartyLines(CampaignRun run, LegRecord leg)
        {
            foreach ((string moment, List<HeroRecord> party) in new[] { ("start", leg.Start), ("fight end", leg.FightEnd), ("next start", leg.HandedOver) })
                foreach (HeroRecord hero in party)
                    yield return Line(PartyColumns, HeroFields(hero).Set("seed", run.Seed).Set("rep", run.Rep).Set("leg", leg.Leg.Number)
                        .Set("moment", moment).Set("scenario", run.Def.Id));
        }

        /// <summary>One hero's part of the trace's "party" event: his line of the party file, with names, what is empty left out.</summary>
        public static string EventLine(HeroRecord hero)
        {
            JsonObj row = HeroFields(hero);
            return string.Join(" | ", EventColumns.Select(c => (name: c, text: Text(row.Get(c)))).Where(f => f.text.Length > 0).Select(f => f.name + " " + f.text));
        }

        private static JsonObj HeroFields(HeroRecord h)
            => new JsonObj().Set("hero", h.Key).Set("hp", h.Hp).Set("maxHp", h.MaxHp).Set("nonlethal", h.Nonlethal)
                .Set("slotsLeft", string.Join(",", h.Slots.Select(s => s.Key + ":" + s.Value.left + "/" + s.Value.max)))
                .Set("usesLeft", string.Join(",", h.Uses.Select(u => u.Key + ":" + u.Value)))
                .Set("conditions", h.Conditions).Set("spells", h.Spells).Set("abilityHarm", h.AbilityHarm)
                .Set("diseases", h.Diseases).Set("poisons", h.Poisons).Set("xp", h.Xp).Set("classLevels", h.ClassLevels)
                .Set("consumables", string.Join(",", h.Consumables.Select(i => i.Key + ":" + i.Value)))
                .Set("state", h.State).Set("conMod", Signed(h.ConMod)).Set("levelUpCon", h.LevelUpCon);

        private static string Signed(int n) => n.ToString("+0;-0;+0", CultureInfo.InvariantCulture);

        /// <summary>Writes both files of <paramref name="campaigns"/> to <paramref name="runDir"/>, each with a line of column names first.</summary>
        public static void WriteRows(string runDir, IEnumerable<CampaignRun> campaigns)
        {
            var legs = new StringBuilder(string.Join("\t", LegColumns)).Append('\n');
            var party = new StringBuilder(string.Join("\t", PartyColumns)).Append('\n');
            foreach (CampaignRun run in campaigns)
                foreach (LegRecord leg in run.Legs)
                {
                    legs.Append(LegLine(run, leg)).Append('\n');
                    foreach (string line in PartyLines(run, leg))
                        party.Append(line).Append('\n');
                }
            Json.WriteFileAtomic(Path.Combine(runDir, LegsFile), legs.ToString());
            Json.WriteFileAtomic(Path.Combine(runDir, PartyFile), party.ToString());
        }

        // ── The report ──────────────────────────────────────────────────

        /// <summary>A line of <see cref="LegsFile"/>; a column an older file lacks reads as empty.</summary>
        private sealed class LegRow
        {
            private readonly string[] _f;
            /// <summary>The run it was read from.</summary>
            public readonly string Run;

            public LegRow(string run, string line)
            {
                Run = run;
                _f = line.Split('\t');
            }

            public string Str(string column)
            {
                int i = Array.IndexOf(LegColumns, column);
                if (i < 0)
                    throw new ArgumentException("no column " + column);
                return i < _f.Length ? _f[i] : "";
            }

            public double Num(string column) => double.TryParse(Str(column), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;
            public int Int(string column) => (int)Num(column);

            /// <summary>The game or the harness broke off after the fight: what the line says of its loot and XP may be missing.</summary>
            private bool Faulty => Str("stop").StartsWith(CampaignRun.Fault, StringComparison.Ordinal);
            public bool Lost => Str("stop").StartsWith(CampaignRun.Lost, StringComparison.Ordinal);
            public bool Won => Str("outcome") == Outcome.Victory.ToString() && !Lost && !Faulty;
            public bool Drawn => Str("outcome") == Outcome.Stalemate.ToString() && !Faulty;
            /// <summary>The fight has a result; one that an abort or an error ended, or after which one came, is counted apart.</summary>
            public bool Finished => Won || Lost || Drawn;
            public bool AtPar => Int("elTable") > 0 && Int("elTable") == Int("partyLevel");
            /// <summary>The part of the party's means the fight took: the higher of hit points lost and spell levels spent.</summary>
            public double Means => Math.Max(Num("hpLostPct"), Num("spellLevelsPct"));
            public double Taken => Num("coins") + Num("itemsListGp");
        }

        /// <summary>The report over lines of <see cref="LegsFile"/> (without the column names), each with its run: one part for each scenario, start level and number of fights.</summary>
        public static JsonObj Aggregate(IEnumerable<(string run, string line)> legs)
        {
            var o = new JsonObj();
            foreach (IGrouping<string, LegRow> g in legs.Select(l => new LegRow(l.run, l.line)).GroupBy(GroupOf).OrderBy(g => g.Key, StringComparer.Ordinal))
                o.Set(g.Key, Report(g.ToList()));
            return o;
        }

        private static string GroupOf(LegRow row)
            => row.Str("scenario") + " from level " + row.Str("startLevel") + (row.Str("maxLegs").Length > 0 ? ", at most " + row.Str("maxLegs") + " fights" : "");

        private static object Mean(IEnumerable<LegRow> rows, Func<LegRow, double> value)
        {
            List<double> all = rows.Select(value).ToList();
            return all.Count > 0 ? (object)Math.Round(all.Average(), 1) : null;
        }

        /// <summary>The levels each hero gained by a fight, the average over the party.</summary>
        private static double LevelsEach(LegRow row) => row.Int("heroes") > 0 ? (double)row.Int("levelsGained") / row.Int("heroes") : 0;

        private static JsonObj Count(IEnumerable<LegRow> rows)
        {
            List<LegRow> all = rows.ToList();
            return new JsonObj().Set("fights", all.Count).Set("won", all.Count(r => r.Won)).Set("campaignsLost", all.Count(r => r.Lost))
                .Set("stalemates", all.Count(r => r.Drawn)).Set("heroesDown", all.Sum(r => r.Int("heroesDown"))).Set("heroesDownPerFight", Mean(all, r => r.Num("heroesDown"))).Set("heroesDead", all.Sum(r => r.Int("heroesDead")));
        }

        /// <summary>
        /// A seed counts once: played again (repeat=, a pair, another run), it is the same campaign and says nothing new. The first
        /// one that came to a result counts, else the first; "playedAgain" says how many were left out.
        /// </summary>
        private static JsonObj Report(List<LegRow> all)
        {
            List<List<LegRow>> played = all.GroupBy(r => r.Run + "|" + r.Str("seed") + "|" + r.Str("rep")).Select(c => c.OrderBy(r => r.Int("leg")).ToList()).ToList();
            List<List<LegRow>> campaigns = played.GroupBy(c => c[0].Int("seed")).Select(same => same.FirstOrDefault(c => CampaignRun.IsResult(c[c.Count - 1].Str("stop"))) ?? same.First())
                .OrderBy(c => c[0].Int("seed")).ToList();
            List<LegRow> rows = campaigns.SelectMany(c => c).ToList();
            List<LegRow> done = rows.Where(r => r.Finished).ToList(), won = done.Where(r => r.Won).ToList();
            var stops = new JsonObj();
            foreach (IGrouping<string, string> stop in campaigns.Select(c => c[c.Count - 1].Str("stop")).GroupBy(s => s.Length > 0 ? s.Split(':')[0] : "going on").OrderBy(s => s.Key, StringComparer.Ordinal))
                stops.Set(stop.Key, stop.Count());

            var byLevel = new JsonObj();
            foreach (IGrouping<int, LegRow> g in done.GroupBy(r => r.Int("partyLevel")).OrderBy(g => g.Key))
            {
                List<LegRow> par = g.Where(r => r.AtPar).ToList(), wonHere = g.Where(r => r.Won).ToList();
                double xp = wonHere.Count > 0 ? wonHere.Average(r => r.Num("xpEach")) : 0;
                byLevel.Set(g.Key.ToString(CultureInfo.InvariantCulture), Count(g)
                    .Set("fightsPlannedPerDay", Mean(g.Where(r => r.Int("fightOfDay") == 1), r => r.Num("fightsToday")))
                    .Set("hpLostPct", Mean(g, r => r.Num("hpLostPct"))).Set("spellLevelsPct", Mean(g, r => r.Num("spellLevelsPct"))).Set("meansUsedPct", Mean(g, r => r.Means))
                    .Set("atPar", new JsonObj().Set("fights", par.Count).Set("won", par.Count(r => r.Won))
                        .Set("meansUsedPct", Mean(par, r => r.Means)).Set("meansUsedPctWon", Mean(par.Where(r => r.Won), r => r.Means)).Set("meansUsedPctBook", MeansUsedBook)
                        .Set("xpEach", Mean(par.Where(r => r.Won), r => r.Num("xpEach"))).Set("xpEachBook", XpAtParBook(g.Key)))
                    .Set("xpEach", Mean(wonHere, r => r.Num("xpEach")))
                    // 1,000 XP x level to the next one (PHB p.22): what the XP of a won fight means, also for campaigns that ended before it.
                    .Set("wonFightsPerLevelByXp", xp > 0 ? (object)Math.Round(1000.0 * g.Key / xp, 1) : null));
            }
            var byFight = new JsonObj();
            foreach (IGrouping<int, LegRow> g in done.GroupBy(r => r.Int("fightOfDay")).OrderBy(g => g.Key))
                byFight.Set(g.Key.ToString(CultureInfo.InvariantCulture), Count(g));

            // A day is one of a campaign; its last may have been cut short by a defeat or by the cap.
            List<List<LegRow>> days = campaigns.SelectMany(c => c.Where(r => r.Finished).GroupBy(r => r.Int("day")).Select(d => d.ToList())).ToList();
            var perDay = new JsonObj().Set("begun", days.Count).Set("allFightsWon", days.Count(d => d.Count(r => r.Won) == d[0].Int("fightsToday")))
                .Set("wonPerDay", days.Count > 0 ? (object)Math.Round(days.Average(d => d.Count(r => r.Won)), 1) : null);
            // The rows of the DMG tables that ended a campaign at 1st level, the deadliest first.
            var deadlyRows = done.Where(r => r.Int("partyLevel") == 1).GroupBy(r => r.Str("encounter") + " (table " + r.Str("elTable") + ")")
                .Select(g => (row: g.Key, lost: g.Count(r => r.Lost), met: g.Count())).Where(r => r.lost > 0)
                .OrderByDescending(r => r.lost).ThenBy(r => r.row, StringComparer.Ordinal).Select(r => r.row + ": " + r.lost + " of " + r.met).ToList();

            double levels = won.Sum(LevelsEach);
            var treasure = new JsonObj();
            foreach (IGrouping<int, LegRow> g in won.Where(r => r.Int("elTable") > 0).GroupBy(r => r.Int("elTable")).OrderBy(g => g.Key))
                treasure.Set(g.Key.ToString(CultureInfo.InvariantCulture), new JsonObj().Set("won", g.Count()).Set("elCode", Mean(g, r => r.Num("elCode")))
                    .Set("rolledGp", Mean(g, r => r.Num("treasureGp"))).Set("takenGp", Mean(g, r => r.Taken))
                    .Set("bookGp", g.Key <= TreasureBook.Length ? (object)TreasureBook[g.Key - 1] : null));

            // A hero's share of the purse and of the list value of all that was taken, when the party begins a fight at a new level.
            var wealth = new SortedDictionary<int, List<double>>();
            foreach (List<LegRow> c in campaigns)
            {
                double items = 0;
                for (int i = 1; i < c.Count; i++)
                {
                    items += c[i - 1].Num("itemsListGp");
                    int level = c[i].Int("partyLevel"), heroes = Math.Max(1, c[i].Int("heroes"));
                    if (level <= c[i - 1].Int("partyLevel"))
                        continue;
                    if (!wealth.TryGetValue(level, out List<double> list))
                        wealth[level] = list = new List<double>();
                    list.Add((c[i - 1].Num("goldAfter") + items) / heroes);
                }
            }
            var wealthAt = new JsonObj();
            foreach (KeyValuePair<int, List<double>> w in wealth)
                wealthAt.Set(w.Key.ToString(CultureInfo.InvariantCulture), new JsonObj().Set("campaigns", w.Value.Count).Set("gpEach", Math.Round(w.Value.Average()))
                    .Set("bookGp", w.Key >= 2 && w.Key - 2 < WealthBook.Length ? (object)WealthBook[w.Key - 2] : null));

            return new JsonObj().Set("campaigns", campaigns.Count).Set("seeds", string.Join(",", campaigns.Select(c => c[0].Str("seed")))).Set("playedAgain", played.Count - campaigns.Count)
                .Set("fights", rows.Count).Set("unfinished", rows.Count - done.Count).Set("stops", stops)
                .Set("levelsReached", string.Join(",", campaigns.Select(c => c.Max(r => (int)Math.Round(r.Int("partyLevel") + LevelsEach(r)))).GroupBy(l => l).OrderBy(l => l.Key).Select(l => l.Key + ":" + l.Count())))
                .Set("errorsBetween", rows.Sum(r => r.Int("errorsBetween"))).Set("legsWithCheckNotes", rows.Count(r => r.Str("legCheck").Length > 0))
                .Set("legsWithStatsErrors", rows.Count(r => r.Str("statsErrors").Length > 0))
                .Set("objectsAtStart", campaigns.Count > 0 ? rows.Min(r => r.Int("objects")) + " to " + rows.Max(r => r.Int("objects")) : null)
                .Set("byPartyLevel", byLevel).Set("byFightOfDay", byFight).Set("fightDays", perDay).Set("lostAtFirstLevelTo", deadlyRows)
                .Set("fightsPerLevel", new JsonObj().Set("wonFights", won.Count).Set("levelsPerHero", Math.Round(levels, 2))
                    .Set("wonFightsPerLevel", levels > 0 ? (object)Math.Round(won.Count / levels, 1) : null).Set("book", FightsPerLevelBook))
                .Set("treasureByTableLevel", treasure).Set("wealthOnReachingLevel", wealthAt)
                .Set("levelUpsWithAnotherCon", rows.Where(r => r.Str("levelUpCon").Length > 0).Select(r => "seed " + r.Str("seed") + " leg " + r.Str("leg") + ": " + r.Str("levelUpCon")).ToList());
        }

        /// <summary>The report over the campaigns of several runs (run ids under Logs/Scenarios), as one soak split over Play sessions.</summary>
        public static JsonObj MergeRuns(IEnumerable<string> runIds)
        {
            var lines = new List<(string run, string line)>();
            var runs = new List<string>();
            var missing = new List<string>();
            foreach (string runId in runIds)
            {
                string path = Path.Combine(ScenarioRunner.ScenariosDir, runId, LegsFile);
                if (!File.Exists(path))
                {
                    missing.Add(runId);
                    continue;
                }
                runs.Add(runId);
                lines.AddRange(File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0).Select(l => (runId, l)));
            }
            JsonObj o = new JsonObj().Set("runs", runs);
            if (missing.Count > 0)
                o.Set("runsWithoutCampaigns", missing);
            return o.Set("campaign", Aggregate(lines));
        }

        /// <summary>The report over one run's campaigns, as <see cref="WriteRows"/> writes them.</summary>
        public static JsonObj Aggregate(string runId, IEnumerable<CampaignRun> campaigns)
            => Aggregate(campaigns.SelectMany(run => run.Legs.Select(leg => (runId, LegLine(run, leg)))));
    }
}
#endif
