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
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-day", SmokeDay);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-purse", SmokePurse);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-camp", SmokeCamp);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-minute", SmokeMinute);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-minute-lost", SmokeMinuteLost);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-fallen", SmokeFallen);
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-rest", () => SmokeRest("campaign/smoke-rest", 1));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/smoke-rest-week", () => SmokeRest("campaign/smoke-rest-week", 7));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/chain-smoke", () => ChainSmoke("campaign/chain-smoke", waits: false));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/chain-smoke-wait", () => ChainSmoke("campaign/chain-smoke-wait", waits: true));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/dmg-dungeon", () => DmgDungeon("campaign/dmg-dungeon", 1));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/dmg-dungeon-3rd", () => DmgDungeon("campaign/dmg-dungeon-3rd", 3));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/owner-day", () => OwnerDay("campaign/owner-day", 1, 15));
            yield return ScenarioCatalog.Safe("CampaignScenarios campaign/owner-day-3", () => OwnerDay("campaign/owner-day-3", 3, 8));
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
            .Check("The clock counts the rounds of the fights and nothing else", run => First(run, l =>
                l.ClockStart == (l.Leg.Number == 1 ? 0 : run.Legs[l.Leg.Number - 2].ClockEnd) && l.ClockEnd == l.ClockStart + l.Rounds && l.Rounds > 0,
                l => "clock " + l.ClockStart + " + " + l.Rounds + " rounds -> " + l.ClockEnd))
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
            // By the class taken, so that it holds with multiclass= too.
            .Check("A level as a fighter or monk gives its bonus feat, and no other level a feat (PHB p.38, p.41)", run => First(run, l =>
                l.LevelUps.Where(c => c.EndsWith(": class Fighter", StringComparison.Ordinal)).Select(c => c.Replace("class Fighter", "FighterBonus"))
                    .Concat(l.LevelUps.Where(c => c.EndsWith(": class Monk", StringComparison.Ordinal)).Select(c => c.Replace("class Monk", "MonkBonus")))
                    .OrderBy(c => c, StringComparer.Ordinal)
                    .SequenceEqual(l.LevelUps.Where(c => c.Contains(" feat ")).Select(c => c.Substring(0, c.IndexOf(" feat ", StringComparison.Ordinal)))
                        .OrderBy(c => c, StringComparer.Ordinal))
                && (l.Leg.Number == 2 || l.LevelUps.Any(c => c.Contains(": class "))),
                l => string.Join("; ", l.LevelUps)))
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

        // ── campaign/smoke-day ──────────────────────────────────────────

        /// <summary>
        /// Three fights against one goblin of 1 hit point, two to a day, in Day mode (gameplay loop step 8): between the fights
        /// of a day nobody rests, after the day's last one everybody does. In each fight the fighter loses 2 hit points and a
        /// dog is summoned, which goes with or without a rest. The cleric has one Shield of Faith a day: in the second fight she
        /// has none left, and the first one is over: it lasts a minute, and the break between the two fights is two hours of the
        /// campaign's clock (step 29). The fighter's 3 nonlethal damage heals in it, 1 an hour.
        /// </summary>
        private static ScenarioDef SmokeDay()
        {
            const int lost = 2, bruised = 3;
            var spec = new CampaignSpec
            {
                MaxLegs = 3, FightsPerDay = level => 2, Carry = LegCarry.Day,
                Break = leg => leg.Gm.Campaign.Clock.Advance(CampaignLoop.BreakRounds, TimeReason.Break)
            }
            .Check("Three won fights, the third on day 2", run => First(run, l =>
                run.Legs.Count == 3 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory && l.Leg.Day == (l.Leg.Number <= 2 ? 1 : 2),
                l => run.Legs.Count + " legs, " + run.StopReason + "; day " + l.Leg.Day + ", " + l.Outcome))
            .Check("The fighter's wounds add up over the day and are gone after its last fight", run => First(run, l =>
            {
                HeroRecord start = l.Hero(l.Start, "fighter"), end = l.Hero(l.FightEnd, "fighter"), after = l.Hero(l.AfterRest, "fighter");
                int before = l.Leg.FightOfDay == 2 ? lost : 0;
                return start.Hp == start.MaxHp - before && end.Hp == start.Hp - lost && after.Hp == (l.Leg.FightOfDay == 2 ? after.MaxHp : end.Hp);
            }, l => l.Hero(l.Start, "fighter").Hp + ", " + l.Hero(l.FightEnd, "fighter").Hp + ", " + l.Hero(l.AfterRest, "fighter").Hp + " hp"))
            .Check("The cleric's one casting of the day is spent in the first fight, still spent in the second and back after the day", run => First(run, l =>
                l.Hero(l.Start, "cleric").SlotsSpent == (l.Leg.FightOfDay == 2 ? 1 : 0) && l.Hero(l.FightEnd, "cleric").SlotsSpent == 1
                && l.Hero(l.AfterRest, "cleric").SlotsSpent == (l.Leg.FightOfDay == 2 ? 0 : 1), l => l.Hero(l.Start, "cleric").SlotsSpent + ", " + l.Hero(l.FightEnd, "cleric").SlotsSpent + ", " + l.Hero(l.AfterRest, "cleric").SlotsSpent + " spent"))
            .Check("The spell on the wizard outlasts the fight it was cast in, and nobody has it in the day's second one", run => First(run, l =>
                l.Hero(l.FightEnd, "wizard").Line().Contains("| spells: " + SpellNames.SHIELD_OF_FAITH + " ") == (l.Leg.FightOfDay == 1)
                && l.Hero(l.AfterRest, "wizard").Line().Contains("| spells: ") == (l.Leg.FightOfDay == 1),
                l => l.Hero(l.AfterRest, "wizard").Line()))
            .Check("The break takes two hours, and the spell of a minute is over after it (PHB p.176)", run => First(run, l =>
                l.Leg.FightOfDay == 2 || l.Leg.Number == run.Legs.Count
                || (run.Legs[l.Leg.Number].ClockStart == l.ClockEnd + CampaignLoop.BreakRounds && !l.Hero(l.HandedOver, "wizard").Line().Contains("| spells: ")
                    && l.CountersBefore.Heroes["wizard"].Count > 0 && l.CountersAfter.Heroes["wizard"].Count == 0),
                l => l.CountersBefore + " -> " + l.CountersAfter + ", clock " + l.ClockEnd))
            .Check("Nonlethal damage heals 1 an hour at 1st level (PHB p.146), without a rest", run => First(run, l =>
                l.Hero(l.AfterRest, "fighter").Nonlethal == (l.Leg.FightOfDay == 1 ? bruised : 0)
                && l.Hero(l.HandedOver, "fighter").Nonlethal == (l.Leg.FightOfDay == 1 && l.Leg.Number < run.Legs.Count ? bruised - 2 : l.Hero(l.AfterRest, "fighter").Nonlethal),
                l => l.Hero(l.AfterRest, "fighter").Nonlethal + ", " + l.Hero(l.HandedOver, "fighter").Nonlethal))
            .Check("The next fight starts in a clean world: no enemy, summon, loose item or grapple is left", run => First(run, l =>
                l.CheckNotes.Count == 0, l => string.Join("; ", l.CheckNotes)));

            return Scenario.Define("campaign/smoke-day", "Three fights against one goblin each, two to a day: no rest between the fights of a day, a full one after its last")
                .Tags("campaign")
                .Covers("ITM-042")
                .MaxRounds(3)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9, Control.Scripted)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 5, 10, Control.Scripted)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Initiative("fighter", "cleric", "rogue", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("fighter", 1, Step.Assert("the fighter is wounded and a dog is summoned", ctx =>
                {
                    ctx.Get("fighter").Stats.CurrentHP -= lost;
                    if (ctx.Leg.FightOfDay == 1)
                        ctx.Get("fighter").Stats.ApplyNonlethalDamage(bruised);
                    return ctx.Gm.Harness_SummonIntoFight(ctx.Get("wizard"), new Vector2Int(3, 9),
                        new SummonMonsterOption { DisplayName = "Dog", NpcDefinitionId = "dog", TemplateId = "celestial", SummonedCreatureAlignment = Alignment.LawfulGood }, 10) != null;
                }))
                .Turn("cleric", 1, Step.Cast(SpellNames.SHIELD_OF_FAITH, "wizard"))
                .Turn("rogue", 1, Step.Move(8, 10), Step.Attack("goblin"))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Build();
        }

        // ── campaign/smoke-purse ────────────────────────────────────────

        /// <summary>The party's gold at the start, and the holy water and silver dust of a Consecrate (PHB p.212).</summary>
        private const int PoorGold = 49, ConsecrateGp = 50;

        /// <summary>
        /// Two fights of a 3rd-level party against one goblin of 1 hit point (gameplay loop step 16, ITM-029). The party has 1 gp
        /// too little for the cleric's Consecrate, so she is refused it in the first fight; the coins found there pay for it in
        /// the second. With seeds whose first treasure has no coins she is refused it again, and the checks say so.
        /// </summary>
        private static ScenarioDef SmokePurse()
        {
            int Paid(LegRecord l) => l.GoldStart >= ConsecrateGp ? ConsecrateGp : 0;
            var spec = new CampaignSpec { StartLevel = 3, MaxLegs = 2 }
            .Check("Two won fights", run => First(run, l => run.Legs.Count == 2 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory,
                l => run.Legs.Count + " legs, " + run.StopReason + ", " + l.Outcome))
            .Check("The coins of the first fight pay for the component in the second: one purse", run => First(run, l =>
                l.GoldStart == (l.Leg.Number == 1 ? PoorGold : run.Legs[0].GoldEnd) && l.GoldEnd == l.GoldStart - Paid(l) + l.Coins,
                l => l.GoldStart + " gp - " + Paid(l) + " + " + l.Coins + " in coins -> " + l.GoldEnd));

            return Scenario.Define("campaign/smoke-purse", "The coins of one fight pay for a spell component in the next")
                .Tags("campaign")
                .Covers("ITM-029", "PHB p.174")
                .MaxRounds(3)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 3), 6, 9, Control.Idle)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 3), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 3), 5, 10, Control.Ui)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 3), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Tweak("cleric", c =>
                {
                    CastPipelineScenarios.Prepare(c, 2, SpellNames.CONSECRATE);
                    GameManager.Instance.PartyGold = PoorGold;
                })
                .Initiative("cleric", "rogue", "fighter", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("cleric", 1,
                    Step.Assert("note the gold", ctx => { ctx.Note("gold " + ctx.Gm.PartyGold); return true; }),
                    Step.CastAt(SpellNames.CONSECRATE, 3, 10))
                .Turn("rogue", 1, Step.Move(8, 10), Step.Attack("goblin"))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Expect("The cleric casts Consecrate exactly when the party's purse has its 50 gp (PHB p.174, p.212)", v =>
                {
                    TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith("gold ", StringComparison.Ordinal));
                    TraceEvent cast = v.Steps("cleric", "Cast", 1).FirstOrDefault();
                    if (note == null || cast == null)
                        return ExpectResult.Fail("no note of the gold, or no cast");
                    int gold = int.Parse(note.Str("text").Substring("gold ".Length));
                    string detail = gold + " gp, the cast " + cast.Str("status") + ", " + (cast.Str("note") ?? "no note");
                    return cast.Str("status") == (gold >= ConsecrateGp ? "done" : "refused") ? ExpectResult.Pass(detail, cast.Seq) : ExpectResult.Fail(detail, cast.Seq);
                })
                .Build();
        }

        // ── campaign/smoke-camp ─────────────────────────────────────────

        /// <summary>
        /// Two fights of one day against a goblin of 1 hit point, and between them three actions outside a fight (gameplay loop step
        /// 30; GameManager.RunOutOfFight): the wizard casts Mage Armor, the cleric cures the fighter, the fighter drinks a potion.
        /// Each takes a round of the clock; in the second fight the armor is on and the slots and the potion are gone.
        /// </summary>
        private static ScenarioDef SmokeCamp()
        {
            const int lost = 7, mageArmor = 4;
            int bareArmorClass = 0;
            var refused = new List<string>();
            var spec = new CampaignSpec
            {
                MaxLegs = 2, FightsPerDay = level => 2, Carry = LegCarry.Day,
                Break = leg =>
                {
                    CharacterController fighter = leg.Gm.PC1, cleric = leg.Gm.PC3, wizard = leg.Gm.PC4;
                    refused.Clear();
                    void Run(ActionContext ctx)
                    {
                        string refusal = leg.Gm.RunOutOfFight(ctx).Refusal;
                        if (refusal != null)
                            refused.Add(ctx.Definition.Name + ": " + refusal);
                    }
                    ActionContext Spell(CharacterController caster, string id, CharacterController target)
                    {
                        ActionContext ctx = ActionContext.For(ActionIds.CastSpell, caster, global::ActorSource.AI, target);
                        ctx.Spell = SpellDatabase.GetSpell(id);
                        return ctx;
                    }
                    Run(Spell(wizard, SpellNames.MAGE_ARMOR, wizard));
                    Run(Spell(cleric, SpellNames.CURE_LIGHT_WOUNDS, fighter));
                    ActionContext drink = ActionContext.For(ActionIds.UseItem, fighter, global::ActorSource.AI);
                    drink.InventoryIndex = Array.FindIndex(fighter.InventoryComp.CharacterInventory.GeneralSlots, i => i != null && i.Id == ItemIDs.POTION_HEALING);
                    Run(drink);
                }
            }
            .Check("Two won fights, and nothing was refused between them", run => First(run, l =>
                run.Legs.Count == 2 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory && refused.Count == 0,
                l => run.Legs.Count + " legs, " + run.StopReason + ", " + l.Outcome + "; " + string.Join("; ", refused)))
            .Check("Three actions take three rounds of the clock", run => run.Legs[1].ClockStart == run.Legs[0].ClockEnd + 3 ? null : run.Legs[0].ClockEnd + " -> " + run.Legs[1].ClockStart)
            .Check("They cost a slot of each caster and a potion, and the fighter is better", run =>
            {
                LegRecord first = run.Legs[0], second = run.Legs[1];
                HeroRecord before = first.Hero(first.AfterRest, "fighter"), after = second.Hero(second.Start, "fighter");
                return second.Hero(second.Start, "wizard").SlotsSpent == 1 && second.Hero(second.Start, "cleric").SlotsSpent == 1 && first.Hero(first.AfterRest, "wizard").SlotsSpent == 0
                       && after.Count(ItemIDs.POTION_HEALING) == before.Count(ItemIDs.POTION_HEALING) - 1 && after.Hp > before.Hp
                    ? null : before.Line() + " / " + after.Line();
            });

            return Scenario.Define("campaign/smoke-camp", "A spell, a cure and a potion between two fights of a day")
                .Tags("campaign")
                .Covers("SPL-567", "PHB p.174")
                .MaxRounds(3)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9, Control.Scripted)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 5, 10, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Tweak("wizard", c => CastPipelineScenarios.Prepare(c, 1, SpellNames.MAGE_ARMOR))
                .Tweak("cleric", c => CastPipelineScenarios.Prepare(c, 1, SpellNames.CURE_LIGHT_WOUNDS))
                .Initiative("fighter", "rogue", "cleric", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("fighter", 1, Step.Assert("the armor of the break is on in the second fight, and in a fight nothing goes around the turn", ctx =>
                {
                    CharacterController fighter = ctx.Get("fighter"), wizard = ctx.Get("wizard");
                    ActionContext drink = ActionContext.For(ActionIds.UseItem, fighter, global::ActorSource.AI);
                    drink.InventoryIndex = Array.FindIndex(fighter.InventoryComp.CharacterInventory.GeneralSlots, i => i != null && i.Id == ItemIDs.POTION_HEALING);
                    bool refusedInFight = ctx.Gm.RunOutOfFight(drink).Refusal == "A fight is running.";
                    if (ctx.Leg.FightOfDay == 1)
                    {
                        fighter.Stats.CurrentHP -= lost;
                        bareArmorClass = wizard.Stats.ArmorClass; // flat-footed, as at the same moment of the second fight
                    }
                    ctx.Note("wizard's armor class " + wizard.Stats.ArmorClass + ", in the first fight " + bareArmorClass);
                    return refusedInFight && (ctx.Leg.FightOfDay == 1 || (wizard.Stats.ArmorClass == bareArmorClass + mageArmor && wizard.StatusEffectManager.HasEffect(SpellNames.MAGE_ARMOR)));
                }))
                .Turn("rogue", 1, Step.Move(8, 10), Step.Attack("goblin"))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Build();
        }

        // ── campaign/smoke-minute ───────────────────────────────────────

        /// <summary>
        /// A fight day of three fights in campaign and Day mode (gameplay loop step 31), nobody with a spell or a potion left. Every foe falls on the
        /// first turn of the fight. In the first one the rogue lies dying at -5 with three friends on their feet: they save him in the minute after it,
        /// and he stays behind in the second. There the three others go down in the same moment as the foes, and each becomes
        /// stable by his own roll: after two hours the fighter wakes, and he alone is in the third fight.
        /// </summary>
        private static ScenarioDef SmokeMinute()
        {
            const int down = -5, minute = SpellDurationRules.RoundsPerMinute, hour = SpellDurationRules.RoundsPerHour;
            // After the minute, the hours and the loot. A hero on his feet without his hit points.
            string States(LegRecord leg) => string.Join(", ", leg.AfterLoot.Select(h => h.Key + " " + h.State + (h.State == "Healthy" ? "" : " " + h.Hp)));
            var spec = new CampaignSpec { Mode = SessionMode.Campaign, MaxLegs = 3, Carry = LegCarry.Day, KeepStartingStash = false }
            .Check("The dying rogue lives: his friends make him stable", run => States(run.Legs[0]) == "fighter Healthy, rogue Stable -5, cleric Healthy, wizard Healthy" ? null : States(run.Legs[0]))
            .Check("He stays behind in the second fight and has no XP for it", run =>
            {
                LegRecord second = run.Legs[1];
                return string.Join(",", second.StayedBehind) == "rogue" && second.XpOf("rogue") == 0 && second.XpOf("fighter") > 0 && second.XpOf("cleric") > 0 && second.XpOf("wizard") > 0
                    ? null : "stayed behind: " + string.Join(",", second.StayedBehind) + "; XP " + string.Join(", ", second.AfterLoot.Select(h => h.Key + " " + second.XpOf(h.Key)));
            })
            .Check("The second fight begins a minute after the first one's end (R11, W10), the third one as soon as somebody can act: two hours after he became stable", run =>
            {
                long twoHours = run.Legs[1].ClockEnd + 2 * hour;
                return run.Legs[1].ClockStart == run.Legs[0].ClockEnd + minute && run.Legs[2].ClockStart >= twoHours && run.Legs[2].ClockStart <= twoHours + minute
                    ? null : string.Join(", ", run.Legs.Select(l => l.ClockStart + " -> " + l.ClockEnd));
            })
            .Check("Each hour costs a hit point those whom nobody tended, but not the rogue; the fighter wakes in the second one (PHB p.146)", run =>
                States(run.Legs[1]) == "fighter Disabled -2, rogue Stable -5, cleric Stable -3, wizard Stable -3" ? null : States(run.Legs[1]))
            .Check("Only the fighter is in the third fight, and after the day everybody is well", run =>
                string.Join(",", run.Legs[2].StayedBehind) == "rogue,cleric,wizard" && run.Legs[2].AfterRest.All(h => h.Hp == h.MaxHp) && run.StopReason == CampaignRun.AllPlayed
                    ? null : "stayed behind: " + string.Join(",", run.Legs[2].StayedBehind) + "; " + run.StopReason);

            return Scenario.Define("campaign/smoke-minute", "The minute after the fight saves a dying hero, who stays behind in the next one; then everybody is down, and the hours decide")
                .Tags("campaign")
                .Covers("CORE-015", "PHB p.145", "PHB p.146", "PHB p.75")
                .MaxRounds(3)
                .Campaign(spec)
                .PcPlacedByGame("fighter", ActorSource.QuickStart("Fighter", 1), Control.Scripted)
                .PcPlacedByGame("rogue", ActorSource.QuickStart("Rogue", 1), Control.Idle)
                .PcPlacedByGame("cleric", ActorSource.QuickStart("Cleric", 1), Control.Idle)
                .PcPlacedByGame("wizard", ActorSource.QuickStart("Wizard", 1), Control.Idle)
                .Initiative("fighter")
                .Force(100, 5, CharacterController.StabilizationCheckContext, -1)
                .Force(20, 20, GameManager.FirstAidCheckContext, -1)
                .Force(100, 50, RecoveryRules.WakeContext, 5) // the four of them in the first hour; the rogue, stable since the first fight, again
                .Force(100, 5, RecoveryRules.WakeContext, 1)
                .Force(100, 50, RecoveryRules.WakeContext, -1)
                .Turn("fighter", 1, Step.Assert("the foes fall, and heroes with them", ctx =>
                {
                    foreach (string key in new[] { "cleric", "wizard" })
                    {
                        SpellcastingComponent spells = ctx.Get(key).Spellcasting;
                        foreach (SpellSlot slot in spells.SpellSlots)
                            slot.IsUsed = true;
                        spells.SyncPreparedSpellsFromSlots();
                    }
                    List<CharacterController> foes = ctx.Gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();
                    if (ctx.Leg.Number == 1)
                        ctx.Get("rogue").Stats.CurrentHP = down;
                    if (ctx.Leg.Number == 2)
                        foreach (string key in new[] { "fighter", "cleric", "wizard" })
                            ctx.Get(key).Stats.CurrentHP = -1;
                    foreach (CharacterController foe in foes)
                        foe.Stats.CurrentHP = -10;
                    return foes.Count > 0;
                }))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory)))
                .Build();
        }

        /// <summary>
        /// Everybody goes down in the first fight, with the foes, and becomes stable by his own roll at -1; nobody ever wakes. After nine hours the
        /// last one is dead: the won fight ends in the defeat, and there is no second one (gameplay loop step 31).
        /// </summary>
        private static ScenarioDef SmokeMinuteLost()
        {
            var spec = new CampaignSpec { Mode = SessionMode.Campaign, MaxLegs = 2, Carry = LegCarry.Day, KeepStartingStash = false }
            .Check("One won fight, then the defeat: nobody lives through the ninth hour (PHB p.146), and nobody loots", run =>
            {
                LegRecord only = run.Legs[0];
                return run.Legs.Count == 1 && run.StopReason == CampaignRun.LostInAftermath && !only.Won && only.AfterLoot.All(h => h.Dead) && only.Looted.Count == 0 && only.XpOf("fighter") == 0
                    ? null : run.Legs.Count + " legs, " + run.StopReason + "; " + string.Join(", ", only.AfterLoot.Select(h => h.Key + " " + h.State + " " + h.Hp));
            });

            return Scenario.Define("campaign/smoke-minute-lost", "A won fight after which nobody of the party comes round is a defeat")
                .Tags("campaign")
                .Covers("CORE-015", "PHB p.146")
                .MaxRounds(3)
                .Campaign(spec)
                .PcPlacedByGame("fighter", ActorSource.QuickStart("Fighter", 1), Control.Scripted)
                .PcPlacedByGame("rogue", ActorSource.QuickStart("Rogue", 1), Control.Idle)
                .PcPlacedByGame("cleric", ActorSource.QuickStart("Cleric", 1), Control.Idle)
                .PcPlacedByGame("wizard", ActorSource.QuickStart("Wizard", 1), Control.Idle)
                .Initiative("fighter")
                .Force(100, 5, CharacterController.StabilizationCheckContext, -1)
                .Force(100, 50, RecoveryRules.WakeContext, -1)
                .Turn("fighter", 1, Step.Assert("everybody falls", ctx =>
                {
                    foreach (string key in new[] { "fighter", "rogue", "cleric", "wizard" })
                        ctx.Get(key).Stats.CurrentHP = -1;
                    foreach (CharacterController foe in ctx.Gm.NPCs.Where(n => n != null && n.gameObject.activeSelf))
                        foe.Stats.CurrentHP = -10;
                    return true;
                }))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory)))
                .Build();
        }

        // ── campaign/smoke-fallen ───────────────────────────────────────

        /// <summary>
        /// A fight day in campaign and Day mode in which a hero dies (gameplay loop step 33), and the first fight of the next one. Every foe falls
        /// on the fighter's first turn. In the first fight the wizard dies and the cleric casts a spell: the second and the third are
        /// fought by three, and the slot stays spent. The stand-in for the day off gives both back, and the wizard his share of the
        /// first fight's XP.
        /// </summary>
        private static ScenarioDef SmokeFallen()
        {
            var shares = new Dictionary<int, int>(); // by leg, worked out from Table 2-6 when the fight begins
            string Xp(LegRecord leg) => string.Join(", ", leg.AfterLoot.Select(h => h.Key + " " + leg.XpOf(h.Key)));
            bool Gained(LegRecord leg, int share) => new[] { "fighter", "rogue", "cleric" }.All(key => leg.XpOf(key) == share);
            var spec = new CampaignSpec { Mode = SessionMode.Campaign, MaxLegs = 4, Carry = LegCarry.Day, KeepStartingStash = false }
            .Check("Four won fights, the last one on the next day", run => run.Legs.Count == 4 && run.StopReason == CampaignRun.AllPlayed && run.Legs[3].Leg.Day == 2 ? null : run.Legs.Count + " legs, " + run.StopReason)
            .Check("The XP of the first fight is divided by four and the dead wizard has nothing yet (DMG p.37, p.41)", run =>
                shares[1] > 0 && Gained(run.Legs[0], shares[1]) && run.Legs[0].XpOf("wizard") == 0 ? null : Xp(run.Legs[0]) + ", a fourth is " + shares[1])
            .Check("That of the second and the third by three", run =>
                Gained(run.Legs[1], shares[2]) && Gained(run.Legs[2], shares[3]) ? null : Xp(run.Legs[1]) + " / " + Xp(run.Legs[2]) + ", a third is " + shares[2] + " / " + shares[3])
            .Check("He is dead until the day is over, and nobody stayed behind alive", run =>
                run.Legs.Take(3).All(l => l.Hero(l.AfterLoot, "wizard").Dead && l.StayedBehind.Count == 0) && run.Legs.Skip(1).Take(2).All(l => l.Hero(l.Start, "wizard").Dead)
                    ? null : string.Join("; ", run.Legs.Select(l => l.Hero(l.AfterLoot, "wizard").State + ", stayed behind: " + string.Join(",", l.StayedBehind))))
            .Check("The cleric's slot stays spent through the day", run =>
            {
                string spent = string.Join(",", run.Legs.Select(l => l.Hero(l.Start, "cleric").SlotsSpent));
                return spent == "0,1,1,0" ? null : spent;
            })
            .Check("After the day the wizard lives, with all hit points and the XP held for him", run =>
            {
                HeroRecord wizard = run.Legs[3].Hero(run.Legs[3].Start, "wizard");
                return !wizard.Dead && wizard.Hp == wizard.MaxHp && wizard.Xp == run.Legs[0].Hero(run.Legs[0].Start, "wizard").Xp + shares[1] ? null : wizard.Line();
            })
            .Check("and has his share of the fourth fight", run => run.Legs[3].XpOf("wizard") == shares[4] && Gained(run.Legs[3], shares[4]) ? null : Xp(run.Legs[3]) + ", a fourth is " + shares[4]);

            return Scenario.Define("campaign/smoke-fallen", "A hero dies in the first fight of a day: three fight the rest of it, and the stand-in for the day off brings him back")
                .Tags("campaign")
                .Covers("CORE-041", "CORE-015", "DMG p.37", "DMG p.41", "PHB p.145")
                .MaxRounds(3)
                .Campaign(spec)
                .PcPlacedByGame("fighter", ActorSource.QuickStart("Fighter", 1), Control.Scripted)
                .PcPlacedByGame("rogue", ActorSource.QuickStart("Rogue", 1), Control.Idle)
                .PcPlacedByGame("cleric", ActorSource.QuickStart("Cleric", 1), Control.Idle)
                .PcPlacedByGame("wizard", ActorSource.QuickStart("Wizard", 1), Control.Idle)
                .Initiative("fighter")
                .Turn("fighter", 1, Step.Assert("the foes fall, a dead hero has no place in the fight, and in the first one the wizard falls too", ctx =>
                {
                    CharacterController wizard = ctx.Get("wizard");
                    bool early = ctx.Leg.Day == 1 && ctx.Leg.FightOfDay > 1;
                    int fighters = early ? 3 : 4;
                    List<CharacterController> party = ctx.Gm.GetPartyForXP(), foes = ctx.Gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();
                    shares[ctx.Leg.Number] = (int)(foes.Sum(f => ExperienceCalculator.GetBaseXPAward(1, ExperienceCalculator.GetChallengeRating(f))) / fighters + 0.001f);
                    bool right = party.Count == fighters && party.Contains(wizard) == !early && wizard.gameObject.activeSelf == !early
                                 && (ctx.Gm.Campaign.MemberOf(wizard).Fallen != null) == early && ctx.Gm.Campaign.Fighters().Count() == fighters
                                 && ctx.Gm.GetCurrentPartyAverageLevel() == 1
                                 && (!early || !ctx.Gm.Grid.Cells.Values.Any(cell => cell.ContainsOccupant(wizard)));
                    if (ctx.Leg.Number == 1)
                    {
                        SpellcastingComponent spells = ctx.Get("cleric").Spellcasting;
                        spells.SpellSlots.First(s => s.Level == 1 && !s.IsUsed).IsUsed = true;
                        spells.SyncPreparedSpellsFromSlots();
                        wizard.Stats.CurrentHP = -10;
                    }
                    foreach (CharacterController foe in foes)
                        foe.Stats.CurrentHP = -10;
                    return right && foes.Count > 0;
                }))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Build();
        }

        // ── campaign/chain-smoke, campaign/chain-smoke-wait ─────────────

        /// <summary>
        /// Two fight days in campaign mode (gameplay loop step 24): the game rolls the days, places each held fight, and goes
        /// from the last fight of day 1 over the day off to the next morning. Every foe falls on the fighter's first turn, for
        /// it is the way between the fights that is tested. The runner itself fails a leg when the field is not what the roll
        /// had, when a break is too long, and when a foe can be seen between two fights (<see cref="DayPolicy"/>).
        /// </summary>
        private static ScenarioDef ChainSmoke(string id, bool waits)
        {
            // The minute after the fight, then the break; break=full waits too.
            long Pause(CampaignRun run) => SpellDurationRules.RoundsPerMinute + (run.Days.WaitsOutBreaks ? CampaignLoop.BreakRounds - SpellDurationRules.RoundsPerMinute : 0);
            const long firstFight = SpellDurationRules.RoundsPerHour, dayOne = 2 * SpellDurationRules.RoundsPerDay; // from 7:00 on day 1
            var spec = new CampaignSpec { Mode = SessionMode.Campaign, WaitsOutBreaks = waits, MaxLegs = 6, KeepStartingStash = false }
            .Check("Six won fights, three a day", run => First(run, l =>
                run.Legs.Count == 6 && run.StopReason == CampaignRun.AllPlayed && l.Outcome == Outcome.Victory
                && l.Leg.Day == (l.Leg.Number + 2) / 3 && l.Leg.FightOfDay == (l.Leg.Number - 1) % 3 + 1 && l.Leg.FightsToday == 3,
                l => run.Legs.Count + " legs, " + run.StopReason + "; day " + l.Leg.Day + ", fight " + l.Leg.FightOfDay + " of " + l.Leg.FightsToday + ", " + l.Outcome))
            .Check("The first fight of a day begins at 8:00, that of day 2 after two nights and a whole free day (R3, R10)", run => First(run, l =>
                l.Leg.FightOfDay > 1 || l.ClockStart == firstFight + (l.Leg.Day - 1) * dayOne, l => "at " + l.ClockStart))
            .Check("A party that sets out at once starts the next fight a minute after the last one's end (R11), one that waits a minute before the two hours after that are over (W10, R15)",
                run => First(run, l => l.Leg.FightOfDay == 1 || l.ClockStart == run.Legs[l.Leg.Number - 2].ClockEnd + Pause(run),
                    l => run.Legs[l.Leg.Number - 2].ClockEnd + " -> " + l.ClockStart))
            .Check("The player is asked once for each stage, and the second day is rolled before the day off is shown", run =>
            {
                string got = string.Join(", ", run.Days.Asked.Select(a => a.Substring(0, a.IndexOf(" at ", StringComparison.Ordinal))));
                const string want = "Morning 1, Break 1, Break 1, DayOff 2, Morning 2, Break 2, Break 2, DayOff 3, Morning 3";
                return got == want ? null : got;
            });

            return Scenario.Define(id, "Two fight days of a campaign and the day off between them, " + (waits ? "waiting almost to the end of every break" : "setting out at once after every fight"))
                .Tags("campaign")
                .Covers("ENC-004", "CORE-004", "DMG p.49")
                .MaxRounds(3)
                .Campaign(spec)
                .PcPlacedByGame("fighter", ActorSource.QuickStart("Fighter", 1), Control.Scripted)
                .PcPlacedByGame("rogue", ActorSource.QuickStart("Rogue", 1), Control.Idle)
                .PcPlacedByGame("cleric", ActorSource.QuickStart("Cleric", 1), Control.Idle)
                .PcPlacedByGame("wizard", ActorSource.QuickStart("Wizard", 1), Control.Idle)
                .Initiative("fighter")
                .Turn("fighter", 1, Step.Assert("every foe falls", ctx =>
                {
                    List<CharacterController> foes = ctx.Gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();
                    foreach (CharacterController foe in foes)
                        foe.Stats.CurrentHP = -10;
                    return foes.Count > 0;
                }))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
                .Expect("The log's first line says which fight of the day begins, and nothing of who comes", v =>
                {
                    int fight = v.Of("leg").First().Int("fight");
                    string first = v.Of("log").First().Str("text") ?? "";
                    return first.Contains("Fight " + fight + " of 3 of the day begins.") ? ExpectResult.Pass(first) : ExpectResult.Fail(first);
                })
                .Build();
        }

        // ── campaign/smoke-rest, campaign/smoke-rest-week ───────────────

        /// <summary>
        /// Two fight days of one fight each, with nothing given between them but the nights (gameplay loop step 35; CarryOn). The party of
        /// 3rd level leaves the first fight hurt. That day the cleric tends the fighter, on each day off the rogue too, while the fighter
        /// stays in bed; the wizard has no care. So with the shortest day off the fighter has 6 and 12 hit points back, the rogue 3 and
        /// 6, the wizard 3 and 3, and of each damaged score a third of that.
        /// </summary>
        private static ScenarioDef SmokeRest(string id, int daysOff)
        {
            const int level = 3;
            (string key, AbilityType ability, int hp, int points, int healed)[] harm = // healed: of a score, in the first night and one day off
            {
                ("fighter", AbilityType.STR, 25, 9, 2 + 4), ("rogue", AbilityType.DEX, 11, 5, 1 + 2), ("wizard", AbilityType.WIS, 8, 3, 1 + 1), ("cleric", AbilityType.CHA, 1, 1, 1)
            };
            (int hp, int points) Left(int i) => daysOff > 1 ? (0, 0) : (Mathf.Max(0, harm[i].hp - level * harm[i].healed), harm[i].points - harm[i].healed);
            string Harm(HeroRecord h) => h.MaxHp - h.Hp + " hp, " + (h.AbilityHarm.Length > 0 ? h.AbilityHarm : "no score");
            string Text(int i, (int hp, int points) left) => left.hp + " hp, " + (left.points > 0 ? harm[i].ability + " " + left.points + " damage 0 drain" : "no score");
            bool All(List<HeroRecord> heroes, LegRecord leg, Func<int, (int, int)> want) => Enumerable.Range(0, harm.Length).All(i => Harm(leg.Hero(heroes, harm[i].key)) == Text(i, want(i)));
            string Show(List<HeroRecord> heroes) => string.Join("; ", heroes.Select(h => h.Key + " " + Harm(h)));

            var spec = new CampaignSpec
            {
                MaxLegs = 2, StartLevel = level, FightsPerDay = _ => 1, Carry = LegCarry.CarryOn,
                DayOff = leg =>
                {
                    GameManager gm = leg.Gm;
                    CharacterController fighter = gm.PC1, rogue = gm.PC2, cleric = gm.PC3;
                    void Tend(params CharacterController[] patients)
                    {
                        string refusal = gm.RunTask(HealSkillRules.CareTask(gm, cleric, patients), TimeReason.Care).Refusal;
                        if (refusal != null)
                            throw new InvalidOperationException(refusal);
                    }
                    for (int day = 0; day <= daysOff; day++)
                    {
                        Tend(day == 0 ? new[] { fighter } : new[] { fighter, rogue });
                        gm.Campaign.Clock.AdvanceTo(CampaignClock.NightHour, TimeReason.DayOff);
                        RestRequest request = RestRequest.Tonight(gm.Campaign);
                        if (day > 0)
                            request.Kind[gm.Campaign.MemberOf(fighter)] = RestKind.BedRest;
                        RestRules.Night(gm, request);
                    }
                    gm.Campaign.Clock.AdvanceTo(CampaignClock.StartHour, TimeReason.Preparation);
                }
            }
            .Check("Two won fights", run => run.Legs.Count == 2 && run.StopReason == CampaignRun.AllPlayed && run.Legs.All(l => l.Outcome == Outcome.Victory) ? null : run.Legs.Count + " legs, " + run.StopReason)
            .Check("The fight leaves the harm, and nothing is given after it", run => All(run.Legs[0].AfterRest, run.Legs[0], i => (harm[i].hp, harm[i].points)) ? null : Show(run.Legs[0].AfterRest))
            .Check("The next fight day begins with what the nights have healed and no more (PHB p.76, p.146)", run => All(run.Legs[1].Start, run.Legs[1], Left) ? null : Show(run.Legs[1].Start))
            .Check("The wizard goes to bed exhausted and gets up rested (PHB p.308)", run =>
                run.Legs[0].Hero(run.Legs[0].AfterRest, "wizard").Conditions.Contains("Exhausted") && run.Legs[1].Hero(run.Legs[1].Start, "wizard").Conditions.Length == 0
                    ? null : run.Legs[0].Hero(run.Legs[0].AfterRest, "wizard").Conditions + " -> " + run.Legs[1].Hero(run.Legs[1].Start, "wizard").Conditions)
            .Check("It begins at 7:00 on the day after the last day off", run => run.Legs[1].ClockStart == (1 + daysOff) * (long)SpellDurationRules.RoundsPerDay ? null : run.Legs[1].ClockStart.ToString());

            return Scenario.Define(id, "Two fight days with " + (daysOff == 1 ? "one day off" : daysOff + " days off") + " between them, by the real nights: asleep or in bed, with care or without")
                .Tags("campaign")
                .Covers("CORE-035", "CRE-292", "PHB p.76", "PHB p.146", "PHB p.308")
                .MaxRounds(3)
                .Campaign(spec)
                .Pc("fighter", ActorSource.QuickStart("Fighter", level), 6, 9, Control.Scripted)
                .Pc("rogue", ActorSource.QuickStart("Rogue", level), 6, 11, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric", level), 5, 10, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard", level), 4, 11, Control.Idle)
                .Npc("goblin", "goblin", 9, 9, Control.Idle)
                .Hp("goblin", 1)
                .Initiative("fighter", "cleric", "rogue", "wizard", "goblin")
                .Force(20, 19, null, -1)
                .Turn("fighter", 1, Step.Assert("the party is hurt in the first fight", ctx =>
                {
                    if (ctx.Leg.Number > 1)
                        return true;
                    foreach ((string key, AbilityType ability, int hp, int points, int _) in harm)
                    {
                        ctx.Get(key).ApplyAbilityDamage(ability, points, "Test");
                        ctx.Get(key).Stats.CurrentHP -= hp;
                    }
                    ctx.Gm.ApplyCondition(ctx.Get("wizard"), CombatConditionType.Exhausted, -1);
                    return harm.All(h => ctx.Get(h.key).Stats.CurrentHP > 0);
                }))
                .Turn("rogue", 1, Step.Move(8, 10), Step.Attack("goblin"))
                .Expect("The game detects the victory", Expect.All(Expect.GameDetectedEnd(), Expect.Outcome(Outcome.Victory), Expect.AssertsPass()))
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

        // ── campaign/dmg-dungeon, campaign/dmg-dungeon-3rd ──────────────

        /// <summary>
        /// The campaign soak (gameplay loop step 9; docs/TESTING.md 3.5): the Quick Start fighter, rogue, cleric and wizard of 1st
        /// level, or of 3rd as in the old soaks, AI-run, against one roll of the DMG dungeon table of their average level for each
        /// fight, until they lose, draw or have played every leg; a new level is taken by the campaign's policy. Its encounters
        /// stay "one leg, one roll": later steps of the loop are compared with its first runs.
        /// </summary>
        private static ScenarioDef DmgDungeon(string id, int startLevel)
            => AiFights(Scenario.Define(id, "AI-vs-AI campaign: the Quick Start party, from level " + startLevel + ", through one DMG dungeon random encounter after another")
                .Covers("DMG p.78 Random Dungeon Encounters", "ITM-042")
                .Campaign(new CampaignSpec
                {
                    StartLevel = startLevel,
                    Encounter = leg => SoakScenarios.RollDungeonEncounter(Mathf.Clamp(leg.PartyLevel, 1, 8), leg.PartyLevel)
                })
                .Pc("fighter", ActorSource.QuickStart("Fighter", startLevel), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue", startLevel), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric", startLevel), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard", startLevel), 4, 11));

        // ── campaign/owner-day, campaign/owner-day-3 ────────────────────

        /// <summary>
        /// The loop as the owner defined it, played by the AI (gameplay loop step 25; docs/TESTING.md 3.5): the game rolls and
        /// holds the days, three fights each and four from 3rd level on, and leads from fight to fight; the party buys nothing
        /// and sets out at once, or with break=full at the end of each break. From 1st level the party begins as Play Now!
        /// begins a campaign. What the runner fails a leg for is in <see cref="DayPolicy.ProblemsAtTheStart"/> and
        /// <see cref="DayPolicy.ShownBetweenFights"/>; how the party fares is a finding.
        /// </summary>
        private static ScenarioDef OwnerDay(string id, int startLevel, int maxLegs)
            => AiFights(Scenario.Define(id, "AI-vs-AI campaign: the Quick Start party, from level " + startLevel + ", through the fight days that the game rolls, with breaks and days off")
                .Covers("DMG p.41", "DMG p.49")
                .Campaign(new CampaignSpec { Mode = SessionMode.Campaign, StartLevel = startLevel, MaxLegs = maxLegs, KeepStartingStash = false })
                .PcPlacedByGame("fighter", ActorSource.QuickStart("Fighter", startLevel))
                .PcPlacedByGame("rogue", ActorSource.QuickStart("Rogue", startLevel))
                .PcPlacedByGame("cleric", ActorSource.QuickStart("Cleric", startLevel))
                .PcPlacedByGame("wizard", ActorSource.QuickStart("Wizard", startLevel)));

        /// <summary>What the AI-vs-AI campaigns share: awareness by the rule, the round cap of the soaks, and any end the game declares.</summary>
        private static ScenarioDef AiFights(ScenarioBuilder campaign)
            => campaign
                .Tags("campaign")
                .MaxRounds(30)
                .WallCap(600f)
                .Awareness(AwarenessMode.Rule)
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
