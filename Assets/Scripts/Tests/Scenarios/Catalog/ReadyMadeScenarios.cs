#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;

namespace Tests.Scenarios
{
    /// <summary>
    /// The ready-made characters of 1st level in a fight (ReadyMadeCharacters; gameplay loop step 1). What each of the
    /// eleven gets is checked by Tests.Classes.ReadyMadeCharactersTests.
    /// </summary>
    public static class ReadyMadeScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("ReadyMadeScenarios ready-made-1st-level", FirstLevel);
        }

        /// <summary>The four of Play Now at 1st level, AI-run, fight one goblin to the end.</summary>
        private static ScenarioDef FirstLevel()
            => Scenario.Define("rules/ready-made-1st-level", "The four of Play Now at 1st level (AI-run) fight one goblin to the end")
                .Tags("rules")
                .Covers("PHB p.23", "PHB p.33", "PHB p.38", "PHB p.51", "PHB p.58")
                .MaxRounds(20)
                .Pc("fighter", ActorSource.QuickStart("Fighter", 1), 6, 9)
                .Pc("rogue", ActorSource.QuickStart("Rogue", 1), 6, 11)
                .Pc("cleric", ActorSource.QuickStart("Cleric", 1), 4, 9)
                .Pc("wizard", ActorSource.QuickStart("Wizard", 1), 4, 11)
                .Npc("goblin", "goblin", 12, 10)
                .Expect("The party is of 1st level, with the hit points and base attack of the class tables", v =>
                {
                    var want = new Dictionary<string, (int bab, int hp)>
                        { { "fighter", (1, 13) }, { "rogue", (0, 6) }, { "cleric", (0, 10) }, { "wizard", (0, 7) } };
                    foreach (KeyValuePair<string, (int bab, int hp)> kv in want)
                    {
                        TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == kv.Key);
                        if (a == null)
                            return ExpectResult.Fail("no actor line for " + kv.Key);
                        if (a.Int("level") != 1 || a.Int("hd") != 1 || a.Int("bab") != kv.Value.bab || a.Int("maxHp") != kv.Value.hp || a.Int("hp") != kv.Value.hp)
                            return ExpectResult.Fail($"{kv.Key}: level {a.Int("level")}, {a.Int("hd")} HD, BAB {a.Int("bab")}, {a.Int("hp")}/{a.Int("maxHp")} hit points", a.Seq);
                    }
                    return ExpectResult.Pass("four 1st-level characters");
                })
                .Expect("The game ends the fight itself", Expect.GameDetectedEnd())
                .Expect("Every member that acts is AI-run and somebody attacks", Expect.All(
                    Expect.None("turn_start", e => e.Str("controller") != "ai"),
                    Expect.Count("attack", null, 1)))
                .Build();
    }
}
#endif
