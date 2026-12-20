#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 8 (docs/designs/mm_specials_batch16.md design choice DC10; an AI choice, not a rule): the AI's use of
    /// height. These scenarios are AI-only: the AI's height choice is no PC rule (the PC's height controls are step 7's,
    /// DC9). The step's one PC rule change, the executed charge passing under a flier (ChargeCore.ChargeStepCanPass, DR7), is
    /// pinned for both sides by rules/charge-under-flier-ui and -ai and rules/charge-blocked-by-low-flier-ui
    /// (ChargeCoreScenarios).
    /// <list type="bullet">
    /// <item>rules/stirge-dives-to-attach-ai: an AI stirge (MM p.236, fly 40 ft. average) 15 ft. up, 2 squares from a fighter,
    /// is melee-only: it dives into reach and attacks in the same turn.</item>
    /// <item>rules/flier-ranged-holds-height-ai: an AI archer given a fly speed of 60 ft. (good) 2 squares from a fighter keeps
    /// its distance by climbing out of the fighter's reach (the lowest such height, 10 ft.) and shoots; the fighter cannot
    /// reach it. Built in place of the plan's rules/manticore-spikes-from-height-ai: the manticore has no spikes (CRE-199).</item>
    /// <item>rules/flier-out-of-reach-melee-picks-ground-foe-ai: an AI fighter facing a goblin 15 ft. up (out of its reach from
    /// every square) and a goblin on the ground goes for the one on the ground and declares no attack on the flier.</item>
    /// <item>rules/flier-out-of-reach-melee-holds-ai: the same fighter facing only the flier does not walk under it and declares
    /// no attack (AI-080: no unreachable melee attack is picked); since combat basics step 17 it readies an attack for when
    /// the flier comes in reach (D3, AI-104). The plan's rules/fighter-readies-vs-flier-ai is
    /// rules/cb-ground-fighter-readies-vs-flier-ai (the flier dives and the readied attack is made).</item>
    /// <item>rules/flier-kites-from-threatening-fighter-ai (step 8 review): the archer of -ranged-holds-height-ai adjacent to
    /// a fighter that makes attacks of opportunity: the climb in its own square is priced by the move executor's flight
    /// search (its attack of opportunity counted), so it never stands still on a climb it cannot plan.</item>
    /// </list>
    /// </summary>
    public static class AerialAiScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("stirge-dives-to-attach-ai", StirgeDivesToAttach);
            yield return S("flier-ranged-holds-height-ai", RangedFlierHoldsHeight);
            yield return S("flier-out-of-reach-melee-picks-ground-foe-ai", () => MeleeVsUnreachableFlier(withGroundFoe: true));
            yield return S("flier-out-of-reach-melee-holds-ai", () => MeleeVsUnreachableFlier(withGroundFoe: false));
            yield return S("flier-kites-from-threatening-fighter-ai", RangedFlierKitesFromThreat);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("AerialAiScenarios rules/" + name, build);

        private static ScenarioBuilder Rules8(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "ai", "flight").Covers("batch 16 step 8", "DC10", "DR10");

        private const string FactPrefix = "fact:";

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static Func<TraceView, ExpectResult> FactCheck(string key, Func<string, bool> ok, string want)
            => v =>
            {
                string got = FactOf(v, key);
                if (got == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                return ok(got) ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + want);
            };

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        private static void SturdyNoAoO(CharacterController c)
        {
            Sturdy(c);
            c.Stats.CanMakeAttacksOfOpportunity = false;
        }

        private static void GoodFlier(CharacterController c)
        {
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
        }

        private static int Feet(string s) => int.TryParse(s.Split('|')[0], out int f) ? f : -1;

        // ── rules/stirge-dives-to-attach-ai ─────

        /// <summary>
        /// DC10 (a melee-only flier comes down to strike): a stirge (MM p.236: Tiny, fly 40 ft. average, a touch attack that
        /// attaches) 15 ft. above (8,10) and a sturdy scripted fighter at (10,10). Its attack reaches the fighter from no
        /// height it holds now; the move scorer keeps only the heights it can strike from, so it flies to the fighter and
        /// dives into reach (a dive costs half, DMG p.20 Table 2-1), then attacks with its standard action.
        /// </summary>
        private static ScenarioDef StirgeDivesToAttach()
        {
            return Rules8("rules/stirge-dives-to-attach-ai", "An AI stirge 15 ft. up dives into reach of a fighter and attacks in the same turn (DC10)")
                .Covers("MM p.236", "DMG p.20")
                .MaxRounds(1)
                .Npc("stirge", "stirge", 8, 10, Control.Ai)
                .Elevation("stirge", 15)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 10, Control.Scripted)
                .Tweak("hero", SturdyNoAoO)
                .Initiative("stirge", "hero")
                .Turn("hero", 1,
                    Step.Assert("record the stirge's height", ctx =>
                    {
                        CharacterController s = ctx.Get("stirge");
                        Fact(ctx, "stirge.after", s.ElevationFeet + "|" + s.GridPosition.x + "," + s.GridPosition.y);
                        return true;
                    }),
                    Step.Pass())
                .Expect("The stirge's turn is the AI's", Expect.Controller("stirge", "ai"))
                .Expect("It came down to strike: at most 5 ft. up after its turn", FactCheck("stirge.after", g => Feet(g) >= 0 && Feet(g) <= 5, "at most 5 ft."))
                .Expect("It attacked the fighter in round 1", Expect.Count("attack", e => e.Round == 1 && e.Str("attacker") == "stirge" && !e.Bool("aoo"), 1))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── rules/flier-ranged-holds-height-ai ─────

        /// <summary>
        /// DC10 (a flier with a ranged attack holds the height its foes cannot reach): an AI archer (the gust test archer: a
        /// longbow) given a fly speed of 60 ft. (good) stands at (5,10), a scripted fighter at (7,10), within its keep-away
        /// distance. It keeps its distance (the kiter's retreat) and the move scorer values each square by the fighter's melee
        /// damage it avoids there: it ends its move at the lowest height out of the fighter's reach (10 ft.: a 5-ft. gap
        /// above a Medium space is two squares by DR10, beyond a 5-ft. reach) and shoots. The fighter cannot attack it.
        /// </summary>
        private static ScenarioDef RangedFlierHoldsHeight()
        {
            return Rules8("rules/flier-ranged-holds-height-ai", "An AI archer that flies climbs out of a fighter's reach as it keeps its distance, and shoots (DC10)")
                .Covers("PHB p.232", "DMG p.20")
                .MaxRounds(1)
                .Npc("archer", "test_archer_gust", 5, 10, Control.Ai)
                .Tweak("archer", c => { GoodFlier(c); Sturdy(c); })
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 7, 10, Control.Scripted)
                .Tweak("hero", SturdyNoAoO)
                .Initiative("archer", "hero")
                .Turn("hero", 1,
                    Step.Assert("record the archer's height and whether the fighter can reach it", ctx =>
                    {
                        CharacterController a = ctx.Get("archer");
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "archer.after", a.ElevationFeet + "|" + AiHeightChoice.CanEverReachInMelee(h, a));
                        return true;
                    }),
                    Step.Pass())
                .Expect("The archer's turn is the AI's", Expect.Controller("archer", "ai"))
                .Expect("It ended its move out of the fighter's reach from every square (10 ft. or more)",
                    FactCheck("archer.after", g => Feet(g) >= 10 && g.EndsWith("|False", StringComparison.Ordinal), "10 ft. or more, unreachable"))
                .Expect("It shot at the fighter in round 1", Expect.Count("attack", e => e.Round == 1 && e.Str("attacker") == "archer" && !e.Bool("aoo"), 1))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── rules/flier-kites-from-threatening-fighter-ai ─────

        /// <summary>
        /// Batch 16 step 8 review (DC10; the own square's climb priced by the executor's flight search): the archer of
        /// rules/flier-ranged-holds-height-ai (a longbow, fly 60 ft. good) at (5,10), adjacent to a sturdy scripted fighter at
        /// (6,10) that makes attacks of opportunity. Leaving the fighter's reach provokes whether it flies away or climbs in
        /// place (it leaves the squares it held at its old height), and the move scorer now prices both the same way. Before
        /// the review the climb in place was scored free of attacks of opportunity, won, failed the plan's check and left the
        /// archer standing still: now it ends its turn somewhere else, a square or a height away. The fighter acts first in
        /// round 1 (it passes), so it is not flat-footed when the archer moves; the archer's place is read in round 2.
        /// </summary>
        private static ScenarioDef RangedFlierKitesFromThreat()
        {
            return Rules8("rules/flier-kites-from-threatening-fighter-ai", "An AI archer that flies, adjacent to a fighter that makes attacks of opportunity, moves or climbs away: it never stands still on an unplanned climb (DC10)")
                .Covers("PHB p.137", "DMG p.20", "batch 16 step 8 review")
                .MaxRounds(2)
                .Npc("archer", "test_archer_gust", 5, 10, Control.Ai)
                .Tweak("archer", c => { GoodFlier(c); Sturdy(c); })
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 6, 10, Control.Scripted)
                .Tweak("hero", Sturdy)
                // The fighter acts first (it passes), so it is no longer flat-footed and makes attacks of opportunity.
                .Initiative("hero", "archer")
                .Turn("hero", 1, Step.Pass())
                .Turn("hero", 2,
                    Step.Assert("record the archer's square and height", ctx =>
                    {
                        CharacterController a = ctx.Get("archer");
                        Fact(ctx, "archer.after", a.ElevationFeet + "|" + a.GridPosition.x + "," + a.GridPosition.y);
                        return true;
                    }),
                    Step.Pass())
                .Expect("The archer's turn is the AI's", Expect.Controller("archer", "ai"))
                .Expect("It did not stand still at (5,10) on the ground",
                    FactCheck("archer.after", g => g != "0|5,10", "a square or a height away from 0 ft. at (5,10)"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── rules/flier-out-of-reach-melee-picks-ground-foe-ai, -holds-ai ─────

        /// <summary>
        /// DC10's ground creature: an AI fighter 3 at (4,10) faces a goblin given a fly speed of 60 ft. (good) 15 ft. above
        /// (6,10), out of its reach from every square (a 10-ft. gap above a Medium space is three squares by DR10). With a
        /// second goblin on the ground at (10,10) it goes for that one (6 squares: a move and an attack) and declares no attack
        /// on the flier. With the flier alone it does not walk under it and declares no attack (the unreachable melee attack is
        /// not in its legal set, AI-080); since combat basics step 17 it readies an attack for when the flier comes in reach
        /// (D3, AI-104; AiReadyChoice.ChooseForUnreachableFoes), which the flier, passing, never sets off
        /// (rules/cb-ground-fighter-readies-vs-flier-ai has the dive).
        /// </summary>
        private static ScenarioDef MeleeVsUnreachableFlier(bool withGroundFoe)
        {
            string id = withGroundFoe ? "rules/flier-out-of-reach-melee-picks-ground-foe-ai" : "rules/flier-out-of-reach-melee-holds-ai";
            ScenarioBuilder b = Rules8(id, withGroundFoe
                    ? "An AI fighter goes for the goblin on the ground, not the one 15 ft. up out of its reach (DC10)"
                    : "An AI fighter facing only a goblin 15 ft. up out of its reach neither walks under it nor attacks it; it readies an attack (DC10; D3, AI-104)")
                .Covers("PHB p.137", "AI-080")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 4, 10, Control.Ai)
                .Tweak("hero", Sturdy)
                .Npc("flyer", "goblin", 6, 10, Control.Scripted)
                .Elevation("flyer", 15)
                .Tweak("flyer", c => { GoodFlier(c); SturdyNoAoO(c); });
            if (withGroundFoe)
                b = b.Npc("gob", "goblin", 10, 10, Control.Scripted).Tweak("gob", SturdyNoAoO);
            b = b.Initiative(withGroundFoe ? new[] { "hero", "flyer", "gob" } : new[] { "hero", "flyer" })
                .Turn("flyer", 1,
                    Step.Assert("record the fighter's square", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "hero.after", h.GridPosition.x + "," + h.GridPosition.y);
                        Fact(ctx, "hero.readied", h.ReadiedAction != null);
                        return true;
                    }),
                    Step.Pass());
            if (withGroundFoe)
                b = b.Turn("gob", 1, Step.Pass());
            b = b.Expect("The fighter's turn is the AI's", Expect.Controller("hero", "ai"))
                .Expect("No attack on the flier out of reach", Expect.None("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "flyer"));
            if (withGroundFoe)
                b = b.Expect("It attacked the goblin on the ground in round 1", Expect.Count("attack", e => e.Round == 1 && e.Str("attacker") == "hero" && e.Str("target") == "gob", 1))
                     .Expect("It ended beside the goblin on the ground", FactCheck("hero.after", g => g == "9,10" || g == "9,9" || g == "9,11", "a square beside (10,10)"));
            else
                b = b.Expect("It did not walk under the flier", FactCheck("hero.after", g => g == "4,10", "4,10 (no move)"))
                     .Expect("It readied an attack for when the flier comes in reach (combat basics step 17, D3, AI-104)",
                         FactCheck("hero.readied", g => string.Equals(g, "true", System.StringComparison.OrdinalIgnoreCase), "a readied action"));
            return b.Expect("The checks pass", Expect.AssertsPass()).Build();
        }
    }
}
#endif
