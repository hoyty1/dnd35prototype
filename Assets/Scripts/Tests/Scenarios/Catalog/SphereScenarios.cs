#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 14 (b15-sphere-and-dragon, R12; AI-029; docs/designs/npc_spellcasting_batch15.md): directing a Flaming
    /// Sphere, one rule for the PC and the AI. Directing an active spell is a move action that does not provoke (PHB p.141
    /// Table 8-2); the sphere rolls up to 30 ft. and stops for the round in a creature's space (PHB p.232). Both sides reach
    /// the catalog's direct-spell-effect entry (DirectSpellEffectExecutor, GameManager.CheckDirectSpellEffect).
    /// <para>rules/sphere-directed-ui: a PC wizard 5 creates its sphere on an empty square, directs it at a goblin with its
    /// move action, cannot direct it again that round, and directs it at the other goblin next round.</para>
    /// <para>rules/sphere-directed-ai: an NPC wizard 5 casts its sphere on a fighter in round 1 (scripted), which stops it
    /// for the round (its creation on a creature counts, delegated RAW reading 2026-11-30); in round 2 the AI casts Magic
    /// Missile and directs the sphere with its move action (AIProfile.DefaultChooseAfterStandardAction's DirectEffect).</para>
    /// </summary>
    public static class SphereScenarios
    {
        private const string FactPrefix = "sph ";
        private const string RollLine = "rolls Flaming Sphere to";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("SphereScenarios rules/sphere-directed-ui", SphereDirectedUi);
            yield return ScenarioCatalog.Safe("SphereScenarios rules/sphere-directed-ai", SphereDirectedAi);
        }

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        /// <summary>
        /// A PC wizard 5 (Ui) at (5,10) with only Flaming Sphere prepared; two sturdy idle goblins at (9,10) and (9,13). Round
        /// 1: it casts the sphere on the empty square (7,10), which may be directed at once (no creature was entered), then
        /// directs it at the first goblin (the catalog entry through RunPlayerAction): the sphere rams it from (8,10), the move
        /// action is spent, and a second direction that round is refused. Round 2: it directs the sphere at the second goblin.
        /// </summary>
        private static ScenarioDef SphereDirectedUi()
        {
            return Rules("rules/sphere-directed-ui", "A PC directs its Flaming Sphere with a move action, once a round (PHB p.141, p.232; R12)")
                .Covers("R12", "AI-029", "PHB p.141", "PHB p.232", "batch 15 step 14", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Sphere Wizard", 5)), 5, 10, Control.Ui)
                .Npc("gob1", "goblin", 9, 10, Control.Idle)
                .Npc("gob2", "goblin", 9, 13, Control.Idle)
                .Tweak("wizard", c => { PrepareAt(c, 2, SpellNames.FLAMING_SPHERE); Sturdy(c); })
                .Tweak("gob1", Sturdy)
                .Tweak("gob2", Sturdy)
                .Initiative("wizard", "gob1", "gob2")
                .Turn("wizard", 1,
                    Step.CastAt(SpellNames.FLAMING_SPHERE, 7, 10),
                    Step.Assert("the sphere may be directed at once", ctx => NoteCheck(ctx, "r1.before")),
                    Step.ActionAt(ActionIds.DirectSpellEffect, 9, 10),
                    Step.Assert("after the direction", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "r1.move.spent", w.Actions != null && !w.Actions.HasMoveAction);
                        NoteCheck(ctx, "r1.after");
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("wizard", 2, Step.ActionAt(ActionIds.DirectSpellEffect, 9, 13), Step.EndTurn())
                .Expect("Round 1: the sphere created on an empty square may be directed at once", Fact("r1.before", "ok"))
                .Expect("Round 1: the direction ran through the catalog entry", Expect.StepStatus("wizard", 1, "Action(" + ActionIds.DirectSpellEffect, 0, "done"))
                .Expect("Round 1: directing it spent the move action", Fact("r1.move.spent", "True"))
                .Expect("Round 1: it cannot be directed again that round (PHB p.232)", Fact("r1.after", "Already moved"))
                .Expect("Round 2: it is directed again", Expect.StepStatus("wizard", 2, "Action(" + ActionIds.DirectSpellEffect, 0, "done"))
                .Expect("The sphere rolled once in each round", RollsPerRound(1, 1))
                .Expect("Each direction rammed the goblin in the square it was directed at (PHB p.232)", RamsPerRound(1, 1, "Goblin"))
                .Build();
        }

        /// <summary>
        /// An NPC wizard 5 (mist_wizard, the Evoker profile) at (4,10) with only Flaming Sphere and Magic Missile prepared;
        /// two sturdy idle fighters at (10,10) and (10,13), out of reach of each other's threat. Round 1 (scripted): it casts
        /// the sphere at the first fighter; created in a creature's square, the sphere stopped for the round, so the shared
        /// rule refuses a direction. Round 2 (the AI): it casts Magic Missile, then spends its move action directing the
        /// sphere at a fighter (the AfterStandard decision DirectEffect), so it does not move itself.
        /// </summary>
        private static ScenarioDef SphereDirectedAi()
        {
            return Rules("rules/sphere-directed-ai", "The AI directs its Flaming Sphere with the move action after a cast (PHB p.141, p.232; R12, AI-029)")
                .Covers("R12", "AI-029", "PHB p.141", "PHB p.232", "batch 15 step 14", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("f1", ActorSource.Stats(() => RulesScenarios.Fighter("Sphere Fighter A", 3)), 10, 10, Control.Idle)
                .Pc("f2", ActorSource.Stats(() => RulesScenarios.Fighter("Sphere Fighter B", 3)), 10, 13, Control.Idle)
                .Npc("wiz", "mist_wizard", 4, 10, Control.Scripted)
                .AiWhenUnscripted("wiz")
                .Tweak("wiz", c => { PrepareAt(c, 2, SpellNames.FLAMING_SPHERE); PrepareAt(c, 1, SpellNames.MAGIC_MISSILE, keepOthers: true); Sturdy(c); })
                .Tweak("f1", Sturdy)
                .Tweak("f2", Sturdy)
                .Initiative("wiz", "f1", "f2")
                .Turn("wiz", 1,
                    Step.Cast(SpellNames.FLAMING_SPHERE, "f1"),
                    Step.Assert("the sphere stopped in the fighter's space for the round", ctx => NoteCheck(ctx, "r1.after")))
                .Expect("Round 1: the wizard casts Flaming Sphere", Expect.Count("cast",
                    e => e.Str("by") == "wiz" && e.Round == 1 && e.Str("spell") == SpellNames.FLAMING_SPHERE, 1, 1))
                .Expect("Round 1: created on a creature, the sphere cannot be directed that round (delegated RAW reading 2026-11-30)",
                    Fact("r1.after", "Already moved"))
                .Expect("Round 2: the AI casts Magic Missile", Expect.Count("cast",
                    e => e.Str("by") == "wiz" && e.Round == 2 && e.Str("spell") == SpellNames.MAGIC_MISSILE, 1, 1))
                .Expect("Round 2: the AI directs the sphere after its cast", RollsPerRound(0, 1))
                .Expect("Round 2: the direction rammed a fighter (PHB p.232)", RamsPerRound(0, 1, "Sphere Fighter"))
                .Expect("Round 2: the decision trace chose DirectEffect after the standard action", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .Where(t => t.Round == 2).SelectMany(t => t.Decisions).Where(d => d.Site == "AfterStandard").ToList();
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no AfterStandard row in round 2")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    return rows.Any(d => d.Chosen == "DirectEffect")
                        ? ExpectResult.Pass(string.Join(" | ", rows.Select(d => d.Chosen + " [" + d.Reason + "]")))
                        : ExpectResult.Fail(string.Join(" | ", rows.Select(d => d.Chosen + " [" + d.Reason + "]")));
                })
                .Expect("Round 2: the direction took the move action, so the wizard does not move", Expect.None("move", e => e.Str("actor") == "wiz" && e.Round == 2))
                .Build();
        }

        // ── Helpers ─────────────────────────────────────────────────────

        private static CharacterStats Wizard(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: level / 2, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>
        /// Prepares <paramref name="spellIds"/> in <paramref name="c"/>'s regular slots of <paramref name="level"/>, one each,
        /// unused (clones, never the templates); without <paramref name="keepOthers"/> every slot is spent first.
        /// </summary>
        private static void PrepareAt(CharacterController c, int level, string spellId, bool keepOthers = false)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting");
            if (!keepOthers)
                foreach (SpellSlot slot in sc.SpellSlots)
                    if (slot != null)
                        slot.IsUsed = true;
            SpellSlot free = sc.SpellSlots.FirstOrDefault(slot => slot != null && slot.Level == level && !slot.IsDomainSlot
                && (slot.IsUsed || slot.PreparedSpell == null));
            if (free == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no regular slot of level " + level);
            free.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
            free.IsUsed = false;
            sc.SyncPreparedSpellsFromSlots();
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        /// <summary>Notes the shared rule's answer for the actor of the turn's sphere ("ok" or the refusal's reason).</summary>
        private static bool NoteCheck(ScenarioContext ctx, string key)
        {
            CharacterController caster = ctx.Get("wizard") ?? ctx.Get("wiz");
            Legality legal = ctx.Gm.CheckDirectSpellEffect(caster, null);
            Fact(ctx, key, legal.Ok ? "ok" : legal.Reason);
            return true;
        }

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static Func<TraceView, ExpectResult> Fact(string key, string want)
            => v =>
            {
                string got = FactOf(v, key);
                if (got == null)
                    return ExpectResult.Inconclusive("the record step did not run");
                return got == want ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + want);
            };

        /// <summary>
        /// The rams of a directed sphere (the impact line "Flaming Sphere hits X while moving", which every ram logs: the
        /// spell allows a Reflex save) in rounds 1 and 2 number exactly <paramref name="round1"/> and
        /// <paramref name="round2"/>, each on a creature whose name contains <paramref name="victim"/>.
        /// </summary>
        private static Func<TraceView, ExpectResult> RamsPerRound(int round1, int round2, string victim)
            => v =>
            {
                List<TraceEvent> rams = v.Log("Flaming Sphere hits .+ while moving");
                int r1 = rams.Count(e => e.Round == 1), r2 = rams.Count(e => e.Round == 2);
                string detail = r1 + " ram(s) in round 1, " + r2 + " in round 2: "
                    + string.Join(" | ", rams.Select(e => e.Str("text")));
                if (r1 != round1 || r2 != round2)
                    return ExpectResult.Fail(detail + ", expected " + round1 + " and " + round2);
                return rams.All(e => (e.Str("text") ?? "").Contains("hits " + victim))
                    ? ExpectResult.Pass(detail)
                    : ExpectResult.Fail(detail + ", expected every ram on a " + victim);
            };

        /// <summary>The sphere's roll lines in rounds 1 and 2 number exactly <paramref name="round1"/> and <paramref name="round2"/>.</summary>
        private static Func<TraceView, ExpectResult> RollsPerRound(int round1, int round2)
            => v =>
            {
                List<TraceEvent> rolls = v.Log(RollLine);
                int r1 = rolls.Count(e => e.Round == 1), r2 = rolls.Count(e => e.Round == 2);
                string detail = r1 + " roll(s) in round 1, " + r2 + " in round 2";
                return r1 == round1 && r2 == round2 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail + ", expected " + round1 + " and " + round2);
            };
    }
}
#endif
