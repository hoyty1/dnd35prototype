#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Tests.Campaign;

namespace Tests.Scenarios
{
    /// <summary>
    /// Who decides between the fights of a campaign job that plays the campaign mode (CampaignSpec.Mode; gameplay loop step 24;
    /// ScenarioHooks.DayDecider). It buys nothing and rests at once. In front of each fight it keeps the way on until the next
    /// leg's setup takes it (<see cref="SetOut"/>), and the fight itself until the job starts (<see cref="Begin"/>), so that the
    /// runner can register who stands there. It also writes down who waits in each fight as soon as the day is rolled.
    /// </summary>
    internal sealed class DayPolicy : IDayDecider
    {
        private readonly bool _waitsOutBreaks;
        private readonly Dictionary<string, string> _seenAtTheRoll = new Dictionary<string, string>();
        private Action _goOn, _begin;
        private DungeonEncounterSpawner.SpawnResult _who;

        /// <param name="waitsOutBreaks">Waits all but the last minute of every break; else it sets out at once (the owner's decision W10).</param>
        public DayPolicy(bool waitsOutBreaks) => _waitsOutBreaks = waitsOutBreaks;

        /// <summary>The campaign waits in front of its next fight.</summary>
        public bool Waits => _goOn != null;
        /// <summary>Every question so far, "DayOff 2 at 4711": what was asked, the fight day it was about and the clock.</summary>
        public readonly List<string> Asked = new List<string>();

        public void Morning(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            _goOn = goOn;
        }

        public void Break(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            if (_waitsOutBreaks)
                gm.WaitInBreak(c, CampaignLoop.Waits(c.TimeLeft).Last().Rounds);
            _goOn = goOn;
        }

        public void DayOff(GameManager gm, CampContext c, Action goOn)
        {
            Note(gm, c);
            goOn();
        }

        private void Note(GameManager gm, CampContext c)
        {
            Asked.Add(c.Kind + " " + gm.Campaign.NextDay.Number + " at " + gm.Campaign.Clock.Now);
            foreach (HeldEncounter fight in gm.Campaign.NextDay.Fights)
                if (!_seenAtTheRoll.ContainsKey(fight.Id))
                    _seenAtTheRoll.Add(fight.Id, FightDayTests.Dump(HeldEncounterTruth.Look(fight)));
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
        /// What is wrong with the fight just placed: another day or fight than <paramref name="leg"/>, others on the field than a
        /// look told when the day was rolled, or a break that was longer than two hours or ran back.
        /// </summary>
        public IEnumerable<string> ProblemsAtTheStart(GameManager gm, CampaignLeg leg, LegRecord last)
        {
            FightDay day = gm.Campaign.NextDay;
            if (day.Number != leg.Day || day.Fought + 1 != leg.FightOfDay || day.Fights.Count != leg.FightsToday)
                yield return "the game plays fight " + (day.Fought + 1) + " of " + day.Fights.Count + " on day " + day.Number + ", the leg is fight " + leg.FightOfDay + " of " + leg.FightsToday + " on day " + leg.Day;
            string names = string.Join(", ", Foes(gm).Select(n => n.Stats.CharacterName)), told = string.Join(", ", HeldEncounterTruth.Look(Fight(gm)).Definitions.Select(d => d.Name));
            if (_seenAtTheRoll[Fight(gm).Id] != FightDayTests.Dump(_who) || names != told)
                yield return "on the field are " + names + ", the roll had " + told;
            if (last == null)
                yield break;
            long pause = gm.Campaign.Clock.Now - last.ClockEnd;
            if (leg.FightOfDay > 1 && (pause < 0 || pause > CampaignLoop.BreakRounds))
                yield return "the break took " + pause + " rounds";
        }

        /// <summary>What of the foes to come, or of those just beaten, can be seen between two fights: nothing should be.</summary>
        public IEnumerable<string> ShownBetweenFights(GameManager gm)
        {
            foreach (CharacterController foe in Foes(gm))
                yield return "between the fights " + foe.Stats?.CharacterName + " stands on the map";
            foreach (NPCDefinition def in NPCDatabase.AllNPCs.Where(d => d.Id.StartsWith("spawn_", StringComparison.Ordinal)))
                yield return "between the fights " + def.Id + " is in the creature list";
            List<string> log = gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages();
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
