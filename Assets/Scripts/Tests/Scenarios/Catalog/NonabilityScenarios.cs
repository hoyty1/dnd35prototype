#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 1b (b16-nonabilities, CRE-044; docs/designs/mm_specials_batch16.md): an undead creature has no
    /// Constitution score (MM p.317) and an incorporeal one no Strength score either (MM p.311); a nonability is not a score
    /// of 0, and its modifier is +0 (MM p.312). Before the fix the MM entries stored the missing scores as 0, so the ghast,
    /// the mummy, the allip and the wraith spawned at -10 hp (Constitution 0) and the incorporeal ones Helpless (Strength 0).
    /// <para>rules/undead-spawns-alive-&lt;id&gt; (ghast, mummy, allip, wraith): the AI-run creature, made sturdy, acts first
    /// against two sturdy AI-run fighters for two rounds. It spawns alive and not helpless, takes its turn in round 1 and
    /// again in round 2 (so it fought a full round), and never becomes Helpless. The incorporeal allip and wraith add their
    /// Dexterity modifier to their touch attacks (MM p.311-312; CharacterStats.MeleeAttackAbilityModifier).</para>
    /// <para>rules/undead-spawns-alive-ghast-ui: the PC side of the same rules. A Ui fighter attacks the live ghast with
    /// the Attack button in round 1, then the ghast takes its turn and fights back.</para>
    /// </summary>
    public static class NonabilityScenarios
    {
        /// <summary>
        /// The job's generated info (an empty GeneratedActors: the actors are the scenario's own), which the trace's
        /// "generated" event carries; OnSetup runs before the trace exists, so the spawn facts go there.
        /// </summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, JsonObj> _info
            = new System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, JsonObj>();

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            foreach (string id in new[] { "ghast", "mummy", "allip", "wraith" })
            {
                string creature = id;
                yield return ScenarioCatalog.Safe("NonabilityScenarios " + IdOf(creature, false), () => UndeadFights(creature, false));
            }
            yield return ScenarioCatalog.Safe("NonabilityScenarios " + IdOf("ghast", true), () => UndeadFights("ghast", true));
        }

        private static string IdOf(string creature, bool ui) => "rules/undead-spawns-alive-" + creature + (ui ? "-ui" : "");

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        private static ScenarioDef UndeadFights(string creature, bool ui)
        {
            bool incorporeal = creature == "allip" || creature == "wraith";
            ScenarioBuilder b = Scenario.Define(IdOf(creature, ui),
                    (ui ? "A Ui fighter attacks a live " : "The ") + creature + " (no Constitution score" + (incorporeal ? " and no Strength score" : "")
                    + ") spawns alive and fights (MM p.312, p.317" + (incorporeal ? ", p.311" : "") + "; CRE-044)")
                .Tags("rules")
                .Covers("CRE-044", "MM p.312", "MM p.317", incorporeal ? "MM p.311" : "MM p.307", "PC_NPC_PARITY", "batch 16 step 1b")
                .MaxRounds(ui ? 1 : 2)
                .Npc("u", creature, 12, 10, Control.Ai)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 11, 10, ui ? Control.Ui : Control.Ai)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 13, 10, Control.Ai)
                // One weapon only, so the Attack button needs no dual-wielding prompt.
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Tweak("hero2", Sturdy)
                .GenerateActors(ctx =>
                {
                    var gen = new GeneratedActors();
                    _info.Remove(ctx);
                    _info.Add(ctx, gen.Info);
                    return gen;
                })
                // The facts are read before the creature is made sturdy.
                .OnSetup(ctx => { RecordFacts(ctx, "u"); Sturdy(ctx.Get("u")); });
            // The Ui hero acts first, so the ghast's paralysis cannot stop the scripted attack; the AI-run creature acts first
            // otherwise, so it fights a whole round before the fighters can hurt it.
            b = ui
                ? b.Initiative("hero", "u", "hero2").Turn("hero", 1, Step.Attack("u"))
                : b.Initiative("u", "hero", "hero2");

            b = b
                .Expect("The " + creature + " spawns alive, not helpless, with no Constitution score" + (incorporeal ? " and no Strength score" : ""), v =>
                {
                    string facts = Fact(v, "u");
                    if (facts == null)
                        return ExpectResult.Inconclusive("no facts note");
                    bool ok = facts.Contains("alive=True") && facts.Contains("helpless=False") && facts.Contains("con=-1")
                              && (!incorporeal || facts.Contains("str=-1"));
                    return ok ? ExpectResult.Pass(facts) : ExpectResult.Fail(facts);
                })
                .Expect("The " + creature + " takes its turn in round 1" + (ui ? "" : " and again in round 2 (it fought a full round)"), v =>
                {
                    List<TraceEvent> turns = v.TurnsOf("u");
                    bool r1 = turns.Any(e => e.Round == 1), r2 = turns.Any(e => e.Round == 2);
                    string detail = turns.Count + " turn(s): rounds " + string.Join(",", turns.Select(e => e.Round));
                    return r1 && (ui || r2) ? ExpectResult.Pass(detail, turns.Select(e => e.Seq).ToArray()) : ExpectResult.Fail(detail);
                })
                .Expect("The " + creature + " attacks", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("u", null, false);
                    return attacks.Count > 0 ? ExpectResult.Pass(attacks.Count + " attack(s)", attacks[0].Seq) : ExpectResult.Fail("no attack");
                })
                .Expect("The " + creature + " never becomes Helpless (a missing score is not a score of 0)", v =>
                {
                    List<TraceEvent> helpless = v.Conds("u", CombatConditionType.Helpless).Where(e => e.Bool("added")).ToList();
                    return helpless.Count == 0 ? ExpectResult.Pass("never helpless") : ExpectResult.Fail("helpless", helpless.Select(e => e.Seq).ToArray());
                });

            if (incorporeal)
            {
                b = b.Expect("Its incorporeal touch adds its Dexterity modifier (BAB + Dex + size, MM p.311-312)", v =>
                {
                    string facts = Fact(v, "u");
                    int want = IntFact(facts, "touch");
                    if (facts == null || want == int.MinValue)
                        return ExpectResult.Inconclusive("no facts note");
                    // Without a Strength score the rule's term is Dexterity: a nonzero Dex modifier keeps the check from
                    // passing on Strength's +0, and the roll's label names Dexterity.
                    if (!facts.Contains("str=-1") || !facts.Contains("ability=DEX(no Str)") || IntFact(facts, "dex") == 0)
                        return ExpectResult.Fail("not a Dexterity attacker without Strength: " + facts);
                    List<TraceEvent> plain = v.Attacks("u", null, false).Where(e => !e.Bool("flank")).ToList();
                    if (plain.Count == 0)
                        return ExpectResult.Inconclusive("no unflanked attack");
                    TraceEvent first = plain[0];
                    int mod = first.Int("mod");
                    return mod == want ? ExpectResult.Pass("modifier " + mod, first.Seq) : ExpectResult.Fail("modifier " + mod + ", expected " + want, first.Seq);
                });
            }

            if (ui)
            {
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                    .Expect("The hero's Attack step is done", Expect.StepStatus("hero", 1, "Attack", 0, "done"))
                    .Expect("The hero attacks the live ghast", v =>
                    {
                        List<TraceEvent> attacks = v.Attacks("hero", "u", false, 1);
                        return attacks.Count > 0 ? ExpectResult.Pass(attacks.Count + " attack(s)", attacks[0].Seq) : ExpectResult.Fail("no attack");
                    });
            }
            return b.Build();
        }

        /// <summary>Writes the creature's state after the spawn (before any turn) into the generated info: alive, helpless, Str and Con fields, its melee touch modifier.</summary>
        private static void RecordFacts(ScenarioContext ctx, string key)
        {
            CharacterController c = ctx.Get(key);
            if (c == null || c.Stats == null || !_info.TryGetValue(ctx, out JsonObj info))
                return;
            CharacterStats s = c.Stats;
            // The expectation is computed from the rule itself (BAB + Dex + size without a Strength score, MM p.312), not
            // from CharacterStats.MeleeAttackAbilityModifier, which the roll reads: a roll that added Strength's +0 fails it.
            int touch = s.BaseAttackBonus + (s.HasStrength() ? s.STRMod : s.DEXMod) + s.SizeModifier;
            info.Set("facts", "nonability " + key + ": alive=" + !c.IsDead + " helpless=" + c.HasCondition(CombatConditionType.Helpless)
                     + " hp=" + s.CurrentHP + "/" + s.TotalMaxHP + " str=" + s.STR + " con=" + s.CON + " dex=" + s.DEXMod
                     + " touch=" + touch + " ability=" + s.MeleeAttackAbilityName);
        }

        private static string Fact(TraceView v, string key)
        {
            TraceEvent generated = v.Of("generated").FirstOrDefault();
            string facts = (generated?.Get("info") as JsonObj)?.Get("facts") as string;
            return facts != null && facts.StartsWith("nonability " + key + ": ", StringComparison.Ordinal) ? facts : null;
        }

        private static int IntFact(string facts, string name)
        {
            if (facts == null)
                return int.MinValue;
            string tag = " " + name + "=";
            int i = facts.IndexOf(tag, StringComparison.Ordinal);
            if (i < 0)
                return int.MinValue;
            string rest = facts.Substring(i + tag.Length);
            int end = rest.IndexOf(' ');
            return int.TryParse(end < 0 ? rest : rest.Substring(0, end), out int value) ? value : int.MinValue;
        }
    }
}
#endif
