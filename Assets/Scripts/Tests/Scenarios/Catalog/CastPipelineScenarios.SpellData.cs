#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 5 (docs/designs/npc_spellcasting_batch15.md; SPL-021, SPL-178, SPL-196): spell data and the Sleep
    /// pool, one rule for a Ui caster and an AI-run one.
    /// <list type="bullet">
    /// <item>rules/summon-monster-1-close-range (Ui) and -ai: Summon Monster I has Close range (PHB p.285: 25 ft. + 5 ft.
    /// per 2 levels, 6 squares at caster level 3), not the old fixed 5 squares; a free square 7 away is refused and one 6
    /// away takes the creature (SPL-021).</item>
    /// <item>rules/sleep-four-hd (Ui) and -ai: Sleep puts 4 Hit Dice of creatures to sleep, not 4d4 (SPL-178), the
    /// fewest first and, among equal Hit Dice, the nearest to the point of origin, not to the caster (SPL-196; PHB
    /// p.280; SleepRules).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SpellDataStep5()
        {
            yield return S("summon-monster-1-close-range", () => SummonMonsterCloseRange(ui: true));
            yield return S("summon-monster-1-close-range-ai", () => SummonMonsterCloseRange(ui: false));
            yield return S("sleep-four-hd", () => SleepFourHd(ui: true));
            yield return S("sleep-four-hd-ai", () => SleepFourHd(ui: false));
        }

        /// <summary>The first living summoned creature on the field (GameManager.IsSummonedCreature), or null.</summary>
        private static CharacterController FirstSummon()
        {
            GameManager gm = GameManager.Instance;
            return gm == null ? null : gm.Combat_GetAllCharacters().FirstOrDefault(c => c != null && c.Stats != null && !c.Stats.IsDead && gm.IsSummonedCreature(c));
        }

        /// <summary>
        /// SPL-021 (batch 15 step 5): Summon Monster I's range is Close (PHB p.285), 25 ft. + 5 ft. per two caster levels:
        /// 6 squares for a wizard 3, where the old data gave a fixed 5. The wizard stands at (5,10) and an idle goblin at
        /// (12,10), 7 squares off. <paramref name="ui"/>: the wizard picks the first creature of list I and clicks (12,10),
        /// 7 squares away, which the cast core's summon test refuses (nothing spent, nothing appears), then (11,10), 6 squares
        /// away, beside the goblin, where the creature appears and one 1st-level slot is spent. Else the AI-run wizard, with
        /// only Summon Monster I unspent, casts it and the AI decider places the creature on the free square in range nearest
        /// the goblin (FindAiSummonSquare): one beside it, 6 squares from the wizard (the old range stopped at 5, two squares
        /// from the goblin). The goblin is sturdy, so the summon attacks it from where it appeared and the fight goes on.
        /// </summary>
        private static ScenarioDef SummonMonsterCloseRange(bool ui)
        {
            string id = ui ? "rules/summon-monster-1-close-range" : "rules/summon-monster-1-close-range-ai";
            string title = ui
                ? "A Ui Summon Monster I reaches 6 squares at caster level 3 (Close range, PHB p.285; SPL-021)"
                : "An AI-run Summon Monster I places its creature 6 squares off at caster level 3 (Close range, PHB p.285; SPL-021)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-021", "PHB p.285", "PHB p.286", "batch 15 step 5")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard(ui ? "Close Summoner" : "AI Close Summoner", 3)), 5, 10, ui ? Control.Ui : Control.Ai)
                .Npc("gob", "goblin", 12, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("wizard", c =>
                {
                    Prepare(c, 1, SpellNames.SUMMON_MONSTER_1);
                    if (!ui)
                        SpendAllBut(c, SpellNames.SUMMON_MONSTER_1);
                    Sturdy(c);
                })
                .Tweak("gob", Sturdy)
                .Initiative("wizard", "gob");

            Func<ScenarioContext, bool> summonFacts = ctx =>
            {
                CharacterController s = FirstSummon();
                Fact(ctx, "summon.distance", s == null ? -1 : SquareGridUtils.GetDistance(ctx.Get("wizard").GridPosition, s.GridPosition));
                Fact(ctx, "summons", Summons());
                return true;
            };

            if (ui)
            {
                b = b.Turn("wizard", 1,
                        RecordCaster("wizard"),
                        Step.CastAt(SpellNames.SUMMON_MONSTER_1, 12, 11, "*"), // a free square 7 away (not the goblin's)
                        FactCaster("far", "wizard"),
                        Step.CastAt(SpellNames.SUMMON_MONSTER_1, 11, 10, "*"),
                        FactCaster("cast", "wizard"),
                        Step.Assert("where", summonFacts))
                    .Expect("The free square 7 squares away is beyond Close range at caster level 3: refused, nothing spent, nothing appears",
                        Expect.All(Expect.StepStatus("wizard", 1, "Cast", 0, "refused"), FactsAre(("far.spent", "none"), ("far.summons", 0))))
                    .Expect("The square 6 squares away is in range: one 1st-level slot, one creature (PHB p.285)",
                        Expect.All(Expect.StepStatus("wizard", 1, "Cast", 1, "done"), FactsAre(("cast.spent", "L1+1"), ("cast.summons", 1))));
            }
            else
            {
                b = b.Turn("gob", 1, Step.Assert("where", summonFacts), Step.Pass());
            }

            return b
                .Expect("The wizard casts Summon Monster I once", CastEvents("wizard", SpellNames.SUMMON_MONSTER_1, 1))
                .Expect("One creature appears, 6 squares from the wizard (Close range at caster level 3; the old data stopped at 5)",
                    FactsAre(("summons", 1), ("summon.distance", 6)))
                .Build();
        }

        /// <summary>
        /// SPL-178 and SPL-196 (batch 15 step 5, R14): Sleep affects 4 Hit Dice of creatures, the fewest first, and among
        /// equal Hit Dice those nearest the point of origin (PHB p.280). Six goblins of 1 HD that fail every save stand in a
        /// cluster: g1 (10,10), g2 (11,10), g3 (10,11) and g4 (11,11) round the intersection (11,11), 1 from it by the area's
        /// count; g5 (9,10) and g6 (12,11) 2 from it. g5 is nearer the wizard at (2,10) than any of g1-g4. <paramref name="ui"/>:
        /// a wizard 1 casts Sleep at g1, so the burst's origin is g1's north-east corner, (11,11): g1-g4 sleep and g5 and g6
        /// do not (4 HD, so not all six as a 4d4 pool would take, and not g5, which the caster's distance would have put
        /// first). Else the AI-run wizard 1, with only Sleep unspent, casts it where the aim search puts it: exactly four
        /// goblins sleep (the AI counts only what the pool takes, AreaAimSearch with SleepRules), whatever the origin.
        /// </summary>
        private static ScenarioDef SleepFourHd(bool ui)
        {
            string id = ui ? "rules/sleep-four-hd" : "rules/sleep-four-hd-ai";
            string title = ui
                ? "A Ui Sleep puts 4 HD to sleep, the nearest to the point of origin first (PHB p.280; SPL-178, SPL-196)"
                : "An AI-run Sleep puts exactly 4 HD of a 6-goblin cluster to sleep (PHB p.280; SPL-178)";
            string[] goblins = { "g1", "g2", "g3", "g4", "g5", "g6" };
            Func<ScenarioContext, bool> asleep = ctx =>
            {
                List<string> sleeping = goblins.Where(g => ctx.Get(g).HasCondition(CombatConditionType.Asleep)).ToList();
                Fact(ctx, "asleep", sleeping.Count > 0 ? string.Join(",", sleeping) : "none");
                Fact(ctx, "asleep.count", sleeping.Count);
                return true;
            };

            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-178", "SPL-196", "PHB p.280", "batch 15 step 5")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard(ui ? "Sleep Wizard" : "AI Sleep Wizard", 1)), 2, 10, ui ? Control.Ui : Control.Ai)
                .Npc("g1", "goblin", 10, 10, Control.Idle)
                .Npc("g2", "goblin", 11, 10, Control.Idle)
                .Npc("g3", "goblin", 10, 11, Control.Idle)
                .Npc("g4", "goblin", 11, 11, Control.Idle)
                .Npc("g5", "goblin", 9, 10, Control.Idle)
                .Npc("g6", "goblin", 12, 11, Control.Idle)
                .Tweak("wizard", c =>
                {
                    Prepare(c, 1, SpellNames.SLEEP);
                    if (!ui)
                        SpendAllBut(c, SpellNames.SLEEP);
                    Sturdy(c);
                });
            foreach (string g in goblins)
                b = b.Tweak(g, Fails);

            if (ui)
            {
                b = b
                    .Initiative("wizard", "g1", "g2", "g3", "g4", "g5", "g6")
                    .Turn("wizard", 1, Step.Cast(SpellNames.SLEEP, "g1"), Step.Assert("after", asleep))
                    .Expect("The Ui cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                    .Expect("g1-g4, 1 from the origin, sleep; g5 and g6, 2 from it, do not (g5 is nearer the caster) (PHB p.280)",
                        FactIs("asleep", "g1,g2,g3,g4"));
            }
            else
            {
                b = b
                    .Pc("watch", ActorSource.Stats(() => Wizard("Sleep Watcher", 1)), 1, 16, Control.Scripted)
                    .Tweak("watch", Sturdy)
                    .Initiative("wizard", "watch", "g1", "g2", "g3", "g4", "g5", "g6")
                    .Turn("watch", 1, Step.Assert("after", asleep), Step.Pass());
            }

            return b
                .Expect("The wizard casts Sleep once", CastEvents("wizard", SpellNames.SLEEP, 1))
                .Expect("Exactly 4 goblins of 1 HD sleep: a pool of 4 HD, not 4d4 (PHB p.280; SPL-178)", FactIs("asleep.count", 4))
                .Expect("The log names the fixed pool and spends all of it",
                    Expect.All(Expect.Count("log", e => (e.Str("text") ?? "").Contains("HD Pool: 4 HD"), 1, 1),
                        Expect.Count("log", e => (e.Str("text") ?? "").Contains("Result: 4 target(s) asleep. Remaining HD pool: 0."), 1, 1)))
                .Build();
        }
    }
}
#endif
