#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Tests.Campaign;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>
    /// Who decides between the fights of a campaign job that plays the campaign mode (CampaignSpec.Mode; gameplay loop step 24;
    /// ScenarioHooks.DayDecider). It buys nothing, rests at once and cures whoever is badly hurt in a break (<see cref="Tend"/>). In
    /// front of each fight it keeps the way on until the next
    /// leg's setup takes it (<see cref="SetOut"/>), and the fight itself until the job starts (<see cref="Begin"/>), so that the
    /// runner can register who stands there. It also writes down who waits in each fight as soon as the day is rolled, and
    /// each day is rolled with dice of its own (<see cref="WithDayDice"/>; step 25).
    /// </summary>
    internal sealed class DayPolicy : IDayDecider
    {
        private readonly int _campaignSeed;
        private readonly Dictionary<string, (string Names, string Blocks)> _seenAtTheRoll = new Dictionary<string, (string, string)>();
        private Action _goOn, _begin;
        /// <summary>When the last break began, and whether it was longer than the party wanted, because nobody could act at its end (R27).</summary>
        private long _breakBegan;
        private bool _waitedForSomebody;
        private DungeonEncounterSpawner.SpawnResult _who;

        /// <param name="waitsOutBreaks">Waits all but the last minute of every break; else it sets out at once (the owner's decision W10).</param>
        public DayPolicy(int campaignSeed, bool waitsOutBreaks)
        {
            _campaignSeed = campaignSeed;
            WaitsOutBreaks = waitsOutBreaks;
        }

        public bool WaitsOutBreaks { get; }

        /// <summary>The campaign waits in front of its next fight.</summary>
        public bool Waits => _goOn != null;
        /// <summary>Every question so far, "DayOff 2 at 4711": what was asked, the fight day it was about and the clock.</summary>
        public readonly List<string> Asked = new List<string>();
        public int DaysOff { get; private set; }

        /// <summary>
        /// Runs <paramref name="goOn"/>, in which the game may roll fight day <paramref name="day"/>, with that day's dice and
        /// puts the others back: what the fights before did with theirs never changes who waits. The day off before that day and
        /// its morning run on the rest of the same dice.
        /// </summary>
        public void WithDayDice(int day, Action goOn)
        {
            Random.State outside = Random.state;
            Random.InitState(CampaignRun.DaySeed(_campaignSeed, day));
            try { goOn(); }
            finally { Random.state = outside; }
        }

        public void Morning(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            _goOn = goOn;
        }

        public void Break(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            _breakBegan = gm.Campaign.Clock.Now;
            Tend(gm);
            if (WaitsOutBreaks)
                gm.WaitInCamp(c, CampaignLoop.Waits(c.TimeLeft).Last().Rounds);
            long left = gm.Campaign.Clock.Now;
            if (!gm.Harness_WaitForSomebody()) // now and not in SetOut: the hours it takes belong to the time between the legs
                return; // the defeat screen is open
            _waitedForSomebody = gm.Campaign.Clock.Now > left;
            _goOn = goOn;
        }

        public void DayOff(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            DaysOff++;
            goOn();
        }

        /// <summary>
        /// Between two fights whoever is below half his hit points is cured, the worst off first, by the cure spells the party has
        /// left, conversions included, the lowest first, then by his own potions or, when he is down, by a friend's (gameplay loop
        /// step 30). It uses GameManager.RunOutOfFight as the player's screen does, so slots, items and time are spent.
        /// </summary>
        private static void Tend(GameManager gm)
        {
            List<CharacterController> party = gm.Campaign.Living().Select(m => m.Controller).Where(p => p != null && p.gameObject.activeSelf && !p.Stats.IsDead).ToList();
            CharacterController patient;
            do
                patient = party.Where(p => !p.Stats.IsDead && p.Stats.CurrentHP * 2 < p.Stats.TotalMaxHP).OrderBy(p => (float)p.Stats.CurrentHP / p.Stats.TotalMaxHP).FirstOrDefault();
            while (patient != null && (AftermathPolicy.CureBySpell(party, patient, Act)
                       || AftermathPolicy.CureByPotion(patient.IsUnconscious ? party.Where(p => p != patient) : new[] { patient }, patient, Act)));
            string Act(ActionContext ctx) => gm.RunOutOfFight(ctx).Refusal;
        }

        private void Note(GameManager gm, CampContext c)
        {
            Asked.Add(c.Kind + " " + gm.Campaign.NextDay.Number + " at " + gm.Campaign.Clock.Now);
            foreach (HeldEncounter fight in gm.Campaign.NextDay.Fights)
                if (!_seenAtTheRoll.ContainsKey(fight.Id))
                {
                    DungeonEncounterSpawner.SpawnResult who = HeldEncounterTruth.Look(fight);
                    _seenAtTheRoll.Add(fight.Id, (string.Join(", ", who.Definitions.Select(d => d.Name)), FightDayTests.Dump(who)));
                }
        }

        /// <summary>ScenarioHooks.HeldFightPlaced.</summary>
        public void Hold(DungeonEncounterSpawner.SpawnResult who, Action begin)
        {
            _who = who;
            _begin = begin;
        }

        /// <summary>Goes on to the next fight: the game puts its foes on the field, and they are the leg's enemies "e1", "e2" ...</summary>
        public GeneratedActors SetOut(GameManager gm)
        {
            Action goOn = _goOn ?? throw new InvalidOperationException("the campaign does not wait in front of a fight; " + gm.Harness_DumpState());
            _goOn = _begin = null;
            goOn();
            if (_begin == null)
                throw new InvalidOperationException("no fight was placed; " + gm.Harness_DumpState());

            var gen = new GeneratedActors();
            foreach (string id in _who.EnemyIds)
                gen.Actors.Add(new ActorSpec
                {
                    Key = "e" + (gen.Actors.Count + 1), Team = CharacterTeam.Enemy, Control = Control.Ai, GamePlaced = true,
                    Source = ActorSource.Npc(id, "dmg:" + SoakScenarios.Label(id))
                });
            HeldEncounter fight = Fight(gm);
            gen.Info.Set("name", fight.Definition.Name).Set("dungeonLevel", fight.TableLevel).Set("targetEL", fight.Definition.TargetEL)
                .Set("count", _who.Count).Set("creatures", _who.EnemyIds.Select(SoakScenarios.Label).ToList());
            return gen;
        }

        /// <summary>The fight begins, as it does in play as soon as the foes are placed.</summary>
        public void Begin() => _begin();

        private static HeldEncounter Fight(GameManager gm) => gm.Campaign.NextDay.Fights[gm.Campaign.NextDay.Fought];

        private static List<CharacterController> Foes(GameManager gm) => gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();

        /// <summary>
        /// What is wrong with the fight just placed: another day or fight than <paramref name="leg"/>, a day of three fights where
        /// four belong or the reverse, one that is not what its dice give, others on the field than a look told when the day
        /// was rolled, or a break that began before the minute after the fight was over, was longer than two hours or ran back.
        /// </summary>
        public IEnumerable<string> ProblemsAtTheStart(GameManager gm, CampaignLeg leg, LegRecord last)
        {
            FightDay day = gm.Campaign.NextDay;
            if (day.Number != leg.Day || day.Fought + 1 != leg.FightOfDay || day.Fights.Count != leg.FightsToday)
                yield return "the game plays fight " + (day.Fought + 1) + " of " + day.Fights.Count + " on day " + day.Number + ", the leg is fight " + leg.FightOfDay + " of " + leg.FightsToday + " on day " + leg.Day;
            int belong = day.PartyLevelAtRoll >= 3 ? 4 : 3; // the owner's rule (W1), written out: not what the roller says of itself
            if (day.Fights.Count != belong)
                yield return "day " + day.Number + " has " + day.Fights.Count + " fights, and " + belong + " belong to a party of level " + day.PartyLevelAtRoll;
            if (leg.FightOfDay == 1)
            {
                if (day.PartyLevelAtRoll != leg.PartyLevel)
                    yield return "day " + day.Number + " was rolled for party level " + day.PartyLevelAtRoll + ", and the party is of level " + leg.PartyLevel;
                FightDay again = null;
                WithDayDice(day.Number, () => again = FightDayRoller.Roll(day.Number, day.PartyLevelAtRoll));
                if (!again.Fights.Select(f => f.SpawnSeed + FightDayTests.Dump(HeldEncounterTruth.Look(f))).SequenceEqual(day.Fights.Select(f => f.SpawnSeed + _seenAtTheRoll[f.Id].Blocks)))
                    yield return "day " + day.Number + " is not the one its seed gives";
            }
            (string told, string blocks) = _seenAtTheRoll[Fight(gm).Id];
            string names = string.Join(", ", Foes(gm).Select(n => n.Stats.CharacterName)), placed = FightDayTests.Dump(_who);
            if (names != told)
                yield return "on the field are " + names + ", the roll had " + told;
            else if (placed != blocks)
                yield return "the stat blocks of " + names + " are not those of the roll: " + FirstDifference(placed, blocks);
            if (last == null)
                yield break;
            if (leg.FightOfDay == 1)
                yield break;
            if (_breakBegan - last.ClockEnd < SpellDurationRules.RoundsPerMinute)
                yield return "the break began " + (_breakBegan - last.ClockEnd) + " rounds after the fight: the minute after it is not over (R11, R15)";
            long pause = gm.Campaign.Clock.Now - _breakBegan;
            if (pause < 0 || (pause > CampaignLoop.BreakRounds && !_waitedForSomebody))
                yield return "the break took " + pause + " rounds";
        }

        /// <summary>The first field in which two dumps of stat blocks differ.</summary>
        private static string FirstDifference(string now, string atTheRoll)
        {
            string[] a = now.Split(';', '\n'), b = atTheRoll.Split(';', '\n');
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i])
                i++;
            return (i < a.Length ? a[i] : "nothing more") + ", at the roll " + (i < b.Length ? b[i] : "nothing more");
        }

        /// <summary>The last line of the fight just won, which the log keeps (gameplay loop step 32).</summary>
        private string _lastLine;

        /// <summary>The after-fight stages are over: what the log says from here on belongs to the time between the fights.</summary>
        public void RememberLog(GameManager gm) => _lastLine = gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages().LastOrDefault();

        /// <summary>
        /// What of the foes to come, or of those just beaten, can be seen between two fights: nothing should be, but for the log of the
        /// fight just won.
        /// </summary>
        public IEnumerable<string> ShownBetweenFights(GameManager gm)
        {
            foreach (CharacterController foe in Foes(gm))
                yield return "between the fights " + foe.Stats?.CharacterName + " stands on the map";
            foreach (NPCDefinition def in NPCDatabase.AllNPCs.Where(d => d.Id.StartsWith("spawn_", StringComparison.Ordinal)))
                yield return "between the fights " + def.Id + " is in the creature list";
            // The end of a spell may name its caster, one of the foes just beaten ("Ray of Enfeeblement expires ... (source: ...)").
            List<string> all = gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages();
            List<string> log = all.Skip(all.FindLastIndex(line => ReferenceEquals(line, _lastLine)) + 1).Where(line => !line.Contains("⏱")).ToList();
            IEnumerable<string> names = gm.Campaign.NextDay.Fights.SelectMany(f => HeldEncounterTruth.Look(f).Definitions.Select(d => d.Name).Append(f.Definition.Name))
                .Concat(gm.NPCs.Where(n => n != null && n.Stats != null).Select(n => n.Stats.CharacterName))
                .Select(n => n.Split('#')[0].Trim()).Distinct();
            foreach (string name in names)
                if (log.Any(line => line.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0))
                    yield return "between the fights the log names " + name;
        }
    }
}
#endif
