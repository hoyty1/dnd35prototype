#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Campaigns: one party through several fights with the game's own way from the loot window to the next fight between them
    /// (gameplay loop step 4; docs/TESTING.md 3.4, "Campaign jobs"). Queue them as a batch of their own. A lost campaign is a
    /// result, not a failure.
    /// </summary>
    public static class CampaignScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke", Smoke);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-levelup", SmokeLevelUp);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/dmg-dungeon", DmgDungeon);
        }

        // ── campaign/smoke ──────────────────────────────────────────────

        /// <summary>What the smoke campaign's break and day off add to the purse, so that the record shows which of them ran.</summary>
        private const int BreakGold = 1, DayOffGold = 10;

        /// <summary>
        /// Four fights against one goblin of 1 hit point, three to a day. In each the fighter wants to drink his one potion
        /// of shield of faith, the cleric spends a slot, a dog is
        /// summoned, and the rogue strikes the goblin down in round 2 (every d20 is a 19) before the dog acts. The rest
        /// sends the dog away, which leaves its destroyed entry in the game's creature list for the next spawn.
        /// </summary>
        private static ScenarioDef Smoke()
        {
            var spec = new CampaignSpec
            {
                MaxLegs = 4,
                FightsPerDay = level => 3,
                Break = leg => leg.Gm.AddGold(BreakGold),
                DayOff = leg => leg.Gm.AddGold(DayOffGold)
            }
            .Check("Four won fights: three on day 1, the first of day 2", run => First(run, l =>
            {
                int n = l.Leg.Number;
                return run.Legs.Count == 4 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory
                       && l.Leg.Day == (n <= 3 ? 1 : 2) && l.Leg.FightOfDay == (n <= 3 ? n : 1) && l.Leg.FightsToday == 3;
            }, l => run.Legs.Count + " legs, " + run.StopReason + "; day " + l.Leg.Day + ", fight " + l.Leg.FightOfDay + " of " + l.Leg.FightsToday + ", " + l.Outcome))
            .Check("The purse adds up: the coins, two breaks and one day off", run => First(run, l =>
            {
                int hook = l.Leg.Number <= 2 ? BreakGold : l.Leg.Number == 3 ? DayOffGold : 0;
                return l.GoldStart == (l.Leg.Number == 1 ? 1000 : run.Legs[l.Leg.Number - 2].GoldEnd) && l.GoldEnd == l.GoldStart + l.Coins + hook;
            }, l => l.GoldStart + " gp + " + l.Coins + " in coins -> " + l.GoldEnd))
            .Check("The goblin's gear goes into the stash and stays there", run => First(run, l =>
                l.Looted.Count > 0 && l.StashEnd == l.StashStart + l.Looted.Count
                && (l.Leg.Number == 1 || l.StashStart == run.Legs[l.Leg.Number - 2].StashEnd),
                l => "stash " + l.StashStart + " + " + l.Looted.Count + " -> " + l.StashEnd))
            .Check("Each member has 25 XP more after each fight (a goblin for four of 1st level, DMG p.38)", run => First(run, l =>
                l.AfterRest.Count == 4 && l.AfterRest.All(h => h.Xp == 25 * l.Leg.Number && l.XpOf(h.Key) == 25),
                l => string.Join(", ", l.AfterRest.Select(h => h.Key + " " + h.Xp))))
            .Check("The potion drunk in the first fight stays drunk", run => First(run, l =>
                l.Hero(l.Start, "fighter").Count(ItemIDs.POTION_SHIELD_OF_FAITH) == (l.Leg.Number == 1 ? 1 : 0)
                && l.Hero(l.AfterRest, "fighter").Count(ItemIDs.POTION_SHIELD_OF_FAITH) == 0
                && l.Hero(l.AfterRest, "fighter").Count(ItemIDs.POTION_HEALING) == 2,
                l => l.Hero(l.Start, "fighter").Line()))
            .Check("The cleric's slot is spent after the fight and back after the rest", run => First(run, l =>
                l.Hero(l.Start, "cleric").SlotsSpent == 0 && l.Hero(l.FightEnd, "cleric").SlotsSpent == 1 && l.Hero(l.AfterRest, "cleric").SlotsSpent == 0,
                l => l.Hero(l.Start, "cleric").SlotsSpent + ", " + l.Hero(l.FightEnd, "cleric").SlotsSpent + ", " + l.Hero(l.AfterRest, "cleric").SlotsSpent + " spent"))
            .Check("The next fight starts in a clean world: no enemy, summon, loose item or grapple is left", run => First(run, l =>
                l.CheckNotes.Count == 0, l => string.Join("; ", l.CheckNotes)));

            return Scenario.Define("campaign/smoke", "Four fights against one goblin each with one party of 1st level: the loot, the XP, the rest and the next fight")
                .Tags("campaign")
                .Covers("ITM-042")
                .MaxRounds(4)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9, Control.Ui)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 5, 10, Control.Scripted)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Initiative("fighter", "cleric", "rogue", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("fighter", 1, Step.UseItem(ItemIDs.POTION_SHIELD_OF_FAITH, "fighter"))
                .Turn("rogue", 2, Step.Move(8, 10), Step.Attack("goblin"))
                .Turn("cleric", 1, Step.Cast(SpellNames.SHIELD_OF_FAITH, "wizard"))
                .Turn("cleric", 2, Step.Assert("a dog is summoned after the wizard's turn", ctx => ctx.Gm.Harness_SummonIntoFight(ctx.Get("wizard"), new Vector2Int(3, 9),
                    new SummonMonsterOption { DisplayName = "Dog", NpcDefinitionId = "dog", TemplateId = "celestial", SummonedCreatureAlignment = Alignment.LawfulGood }, 10) != null))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Expect("There is a potion to drink in the first fight only", v =>
                {
                    int leg = v.Of("leg").First().Int("number");
                    TraceEvent drink = v.Of("step").FirstOrDefault(e => e.Str("kind") == "UseItem");
                    if (drink == null)
                        return ExpectResult.Fail("no UseItem step");
                    bool none = (drink.Str("note") ?? "").Contains("in the pack");
                    string detail = "leg " + leg + ": " + drink.Str("status") + ", " + (drink.Str("note") ?? "no note");
                    return none == leg > 1 ? ExpectResult.Pass(detail, drink.Seq) : ExpectResult.Fail(detail, drink.Seq);
                })
                .Build();
        }

        // ── campaign/smoke-levelup ──────────────────────────────────────

        /// <summary>
        /// Two fights against one goblin of 1 hit point. Everybody is 1 XP short of 2nd level, so the first victory gives the
        /// whole party a level; the campaign's policy makes the choices, and the party fights on at 2nd level.
        /// </summary>
        private static ScenarioDef SmokeLevelUp()
        {
            const int xp = 999, forTheGoblin = 25; // a CR 1/3 goblin for four of 1st level (DMG p.38)
            var spec = new CampaignSpec { MaxLegs = 2 }
            .Check("Two won fights, the second with a party of 2nd level", run => First(run, l =>
                run.Legs.Count == 2 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory && l.Leg.PartyLevel == l.Leg.Number,
                l => run.Legs.Count + " legs, " + run.StopReason + "; party level " + l.Leg.PartyLevel + ", " + l.Outcome))
            .Check("Everybody gains the level with the XP and has it, whole, after the rest", run => First(run, l =>
                l.AfterRest.Count == 4 && l.AfterRest.All(h => h.Level == 2 && h.PendingLevelUps == 0 && h.Hp == h.MaxHp)
                && l.AfterLoot.All(h => h.Level == 2 && h.PendingLevelUps == (l.Leg.Number == 1 ? 1 : 0))
                && (l.Leg.Number == 2 || l.AfterRest.All(h => h.Xp == xp + forTheGoblin && h.MaxHp > l.Hero(l.Start, h.Key).MaxHp)),
                l => string.Join(" / ", l.AfterRest.Select(h => h.Line()))))
            .Check("The policy leaves no skill point and no open slot", run => First(run, l =>
                l.AfterRest.All(h => h.Line().Contains(" pool 0") && !h.Line().Contains(": open")),
                l => string.Join(" / ", l.AfterRest.Select(h => h.Line()))))
            .Check("The level is there when the next fight starts, and its choices are written down once", run =>
            {
                LegRecord first = run.Legs[0], second = run.Legs[1];
                bool Chose(HeroRecord hero, string what) => first.LevelUps.Any(l => l.StartsWith(hero.Name + " to 2: " + what + " ", StringComparison.Ordinal));
                foreach (HeroRecord hero in second.Start)
                    if (hero.Line() != first.Hero(first.HandedOver, hero.Key).Line() || !Chose(hero, "class") || !Chose(hero, "skills"))
                        return hero.Line();
                return second.LevelUps.Count == 0 ? null : string.Join("; ", second.LevelUps);
            });

            ScenarioBuilder scenario = Scenario.Define("campaign/smoke-levelup", "A party 1 XP short of 2nd level wins, takes the level by the policy and fights on")
                .Tags("campaign")
                .Covers("ITM-042")
                .MaxRounds(3)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9, Control.Idle)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 5, 10, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Initiative("rogue", "fighter", "cleric", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("rogue", 1, Step.Move(8, 10), Step.Attack("goblin"));
            foreach (string hero in new[] { "fighter", "rogue", "cleric", "wizard" })
                scenario.Tweak(hero, c => c.Stats.ExperiencePoints = xp);
            return scenario
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory)))
                .Build();
        }

        /// <summary>Null when every leg holds, else the first one that does not.</summary>
        private static string First(CampaignRun run, Func<LegRecord, bool> holds, Func<LegRecord, string> describe)
        {
            foreach (LegRecord leg in run.Legs)
                if (!holds(leg))
                    return "leg " + leg.Leg.Number + ": " + describe(leg);
            return null;
        }

        // ── campaign/dmg-dungeon ────────────────────────────────────────

        /// <summary>
        /// The Quick Start fighter, rogue, cleric and wizard of 1st level, AI-run, against one roll of the DMG dungeon table of
        /// their average level for each fight, until they lose, draw or have played every leg; a new level is
        /// taken by the campaign's policy. Its
        /// encounters stay "one leg, one roll": later steps of the loop are compared with its first runs.
        /// </summary>
        private static ScenarioDef DmgDungeon()
            => Scenario.Define("campaign/dmg-dungeon", "AI-vs-AI campaign: the 1st-level Quick Start party through one DMG dungeon random encounter after another")
                .Tags("campaign")
                .Covers("DMG p.78 Random Dungeon Encounters", "ITM-042")
                .MaxRounds(30)
                .WallCap(600f)
                .Awareness(AwarenessMode.Rule)
                .Campaign(new CampaignSpec
                {
                    Encounter = leg => SoakScenarios.RollDungeonEncounter(Mathf.Clamp(leg.PartyLevel, 1, 8), leg.PartyLevel)
                })
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11)
                .Expect("The fight runs to an end the game declares itself, or to the round cap (CORE-011, CORE-037)",
                    Expect.Outcome(Outcome.Victory, Outcome.Defeat, Outcome.Stalemate))
                .Expect("The generated encounter is on the field and somebody acts", v =>
                {
                    int enemies = v.Of("actor").Count(e => (e.Str("source") ?? "").StartsWith("npc:dmg:", StringComparison.Ordinal));
                    int turns = v.Of("turn_start").Count();
                    return enemies > 0 && turns > 0 ? ExpectResult.Pass(enemies + " enemies, " + turns + " turns") : ExpectResult.Fail(enemies + " enemies, " + turns + " turns");
                })
                .Build();
    }
}
#endif
