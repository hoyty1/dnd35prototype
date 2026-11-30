#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 3 (docs/designs/npc_spellcasting_batch15.md; SPL-041, CHR-116): the class slot tables
    /// (SpellSlotTables), the bonus-spell rule and the minimum key score (BonusSpellRules) and the casting-class list
    /// (CasterClassRegistry), one rule for a Ui caster and an AI-run one.
    /// <list type="bullet">
    /// <item>rules/slots-druid5-has-third (Ui) and -ai: a druid 5 with Wisdom 16 has PHB Table 3-8's 5/3/2/1 plus its
    /// Table 1-1 bonus spells (1st, 2nd and 3rd), so two 3rd-level slots, and casts Call Lightning (Drd 3, PHB p.207) from
    /// one; the old table stopped at 2nd level from druid 3 (SPL-041).</item>
    /// <item>rules/slots-min-score-refuses (Ui) and -ai: a wizard 3 with Intelligence 11 has no 2nd-level slot (Int 12
    /// needed, PHB p.56), and one with Intelligence 12 whose score drops to 11 (1 point of Intelligence damage) cannot cast
    /// its prepared 2nd-level spell but still casts a 1st-level one (PHB p.8; CHR-116).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SlotTables()
        {
            yield return S("slots-druid5-has-third", () => Druid5HasThird(ui: true));
            yield return S("slots-druid5-has-third-ai", () => Druid5HasThird(ui: false));
            yield return S("slots-min-score-refuses", () => MinScoreRefuses(ui: true));
            yield return S("slots-min-score-refuses-ai", () => MinScoreRefuses(ui: false));
        }

        /// <summary>Slot counts per spell level, such as "L0:5 L1:4", from the caster's built slots.</summary>
        private static string SlotCounts(CharacterController c)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null)
                return "none";
            return string.Join(" ", sc.SpellSlots.Where(s => s != null).GroupBy(s => s.Level).OrderBy(g => g.Key)
                .Select(g => "L" + g.Key + ":" + g.Count()));
        }

        /// <summary>The castable spells' ids the AI's candidate list holds (SpellcastingComponent.GetCastablePreparedSpells).</summary>
        private static string Castable(CharacterController c)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null)
                return "none";
            List<string> ids = sc.GetCastablePreparedSpells().Where(s => s != null).Select(s => s.SpellId).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            return ids.Count > 0 ? string.Join(",", ids) : "none";
        }

        /// <summary>
        /// SPL-041 (batch 15 step 3): a druid 5 (Wisdom 16, +3) has PHB Table 3-8's 5 orisons and 3/2/1 spells of 1st-3rd
        /// level, plus one Table 1-1 bonus spell at each of 1st, 2nd and 3rd: 5/4/3/2 slots. Its 3rd-level slot takes Call
        /// Lightning (Drd 3, PHB p.207, the game's one-bolt version: 3d6 electricity, Reflex half, full-round), which it casts
        /// at a dummy, spending one 3rd-level slot. <paramref name="ui"/>: the spell menu; else the AI-run druid with every
        /// other slot spent (its wild shape used, so its one choice is the spell), through the NPC turn path.
        /// </summary>
        private static ScenarioDef Druid5HasThird(bool ui)
        {
            string id = ui ? "rules/slots-druid5-has-third" : "rules/slots-druid5-has-third-ai";
            string title = ui
                ? "A Ui druid 5 with Wis 16 has 5/4/3/2 slots and casts a 3rd-level spell (PHB Table 3-8, Table 1-1; SPL-041)"
                : "An AI-run druid 5 with Wis 16 has 5/4/3/2 slots and casts a 3rd-level spell (PHB Table 3-8, Table 1-1; SPL-041)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-041", "PHB p.35", "PHB p.8", "PHB p.207", "batch 15 step 3")
                .MaxRounds(1)
                .Pc("watch", ActorSource.Stats(() => Wizard("Slot Watcher", 1)), 1, 13, Control.Scripted)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid(ui ? "Slot Druid" : "AI Slot Druid", 5)), 3, 10, ui ? Control.Ui : Control.Ai)
                .Npc("dummy", "target_dummy", 9, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("watch", Sturdy)
                .Tweak("druid", c =>
                {
                    Prepare(c, 3, SpellNames.CALL_LIGHTNING);
                    c.Stats.WildShapeUsesToday = c.Stats.WildShapeUsesPerDay; // no wild shape this day: the spell is its choice
                    if (!ui)
                        SpendAllBut(c, SpellNames.CALL_LIGHTNING);
                    Sturdy(c);
                })
                .Tweak("dummy", Fails)
                .Initiative("watch", "druid", "dummy")
                .Turn("watch", 1, Step.Assert("record", ctx =>
                {
                    CharacterController d = ctx.Get("druid");
                    Fact(ctx, "slots", SlotCounts(d));
                    Fact(ctx, "castable.has.call", Castable(d).Split(',').Contains(SpellNames.CALL_LIGHTNING));
                    RecordSlots(ctx, "druid");
                    return true;
                }), Step.Pass());

            Step after = Step.Assert("after", ctx => { FactSlotsSpent(ctx, "spent", "druid"); return true; });
            b = ui
                ? b.Turn("druid", 1, Step.Cast(SpellNames.CALL_LIGHTNING, "dummy"), after)
                : b.Turn("dummy", 1, after, Step.Pass());

            b = b
                .Expect("The druid 5 has 5/4/3/2 slots: Table 3-8 plus a Wisdom bonus spell at 1st, 2nd and 3rd (PHB p.35, p.8)", FactIs("slots", "L0:5 L1:4 L2:3 L3:2"))
                .Expect("Its prepared Call Lightning (a 3rd-level slot) is castable", FactIs("castable.has.call", true))
                .Expect("It casts Call Lightning once", CastEvents("druid", SpellNames.CALL_LIGHTNING, 1))
                .Expect("One 3rd-level slot is spent", FactIs("spent", "L3+1"));
            if (ui)
                b = b.Expect("The Ui cast ran", Expect.StepStatus("druid", 1, "Cast", 0, "done"));
            return b.Build();
        }

        /// <summary>
        /// CHR-116 (batch 15 step 3): a caster needs a key score of 10 + the spell level to prepare or cast a spell of that
        /// level (PHB p.8, p.56). "low", a wizard 3 with Intelligence 11, has PHB Table 3-18's 4/2/1 but no 2nd-level slot
        /// (4/2/0). "caster", a wizard 3 with Intelligence 12 (+1: a 1st-level bonus spell, 4/3/1), prepares Scorching Ray in
        /// its 2nd-level slot and Magic Missile in a 1st-level one; 1 point of Intelligence damage then lowers it to 11. Its
        /// Scorching Ray is refused (no castable candidate for the AI; a Legality refusal with its own log line for the Ui
        /// menu) and nothing is spent; it still casts Magic Missile (Int 11 reaches 1st level), spending one 1st-level slot.
        /// <paramref name="ui"/>: the spell menu; else the AI-run wizard with every other slot spent.
        /// </summary>
        private static ScenarioDef MinScoreRefuses(bool ui)
        {
            string id = ui ? "rules/slots-min-score-refuses" : "rules/slots-min-score-refuses-ai";
            string title = ui
                ? "A Ui wizard below Int 10 + the level has no slot of it and cannot cast it (PHB p.8, p.56; CHR-116)"
                : "An AI-run wizard below Int 10 + the level has no slot of it and never casts it (PHB p.8, p.56; CHR-116)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("CHR-116", "PHB p.8", "PHB p.56", "PHB Table 3-18", "batch 15 step 3")
                .MaxRounds(1)
                .Pc("caster", ActorSource.Stats(() => Caster(ui ? "Dazed Ui Wizard" : "Dazed AI Wizard", "Wizard", 3, wis: 10, intelligence: 12)), 3, 10, ui ? Control.Ui : Control.Ai)
                .Pc("low", ActorSource.Stats(() => Caster("Dim Wizard", "Wizard", 3, wis: 10, intelligence: 11)), 3, 13, Control.Scripted)
                .Npc("goblin", "goblin", 9, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("caster", c =>
                {
                    Prepare(c, 2, SpellNames.SCORCHING_RAY);
                    Prepare(c, 1, SpellNames.MAGIC_MISSILE);
                    if (!ui)
                        SpendAllBut(c, SpellNames.SCORCHING_RAY, SpellNames.MAGIC_MISSILE);
                    Sturdy(c);
                })
                .Tweak("goblin", Sturdy)
                .Initiative("low", "caster", "goblin");

            b = b.Turn("low", 1, Step.Assert("record the slots", ctx =>
            {
                Fact(ctx, "low.slots", SlotCounts(ctx.Get("low")));
                CharacterController c = ctx.Get("caster");
                Fact(ctx, "caster.slots", SlotCounts(c));
                c.Stats.ApplyAbilityDamage(AbilityType.INT, 1);
                Fact(ctx, "caster.int", c.Stats.EffectiveINTScore);
                Fact(ctx, "caster.castable", Castable(c));
                RecordSlots(ctx, "caster");
                return true;
            }), Step.Pass());

            b = ui
                ? b.Turn("caster", 1,
                    Step.Cast(SpellNames.SCORCHING_RAY, "goblin"),
                    Step.Assert("after the refusal", ctx => { FactSlotsSpent(ctx, "refused.spent", "caster"); return true; }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "goblin"),
                    Step.Assert("after", ctx => { FactSlotsSpent(ctx, "spent", "caster"); return true; }))
                : b.Turn("goblin", 1, Step.Assert("after", ctx => { FactSlotsSpent(ctx, "spent", "caster"); return true; }), Step.Pass());

            b = b
                .Expect("Int 11: the wizard 3 has no 2nd-level slot (4/2/0; PHB Table 3-18, p.56)", FactIs("low.slots", "L0:4 L1:2"))
                .Expect("Int 12: the wizard 3 has 4/3/1 (a 1st-level bonus spell, PHB Table 1-1)", FactIs("caster.slots", "L0:4 L1:3 L2:1"))
                .Expect("After 1 point of Intelligence damage its Intelligence is 11 and Scorching Ray is not castable; Magic Missile is",
                    v => Expect.All(FactIs("caster.int", 11),
                        tv => (FactOf(tv, "caster.castable") ?? "").Split(',').Contains(SpellNames.SCORCHING_RAY)
                            ? ExpectResult.Fail("Scorching Ray is castable at Int 11")
                            : (FactOf(tv, "caster.castable") ?? "").Split(',').Contains(SpellNames.MAGIC_MISSILE)
                                ? ExpectResult.Pass("castable: " + FactOf(tv, "caster.castable"))
                                : ExpectResult.Fail("Magic Missile is not castable: " + FactOf(tv, "caster.castable")))(v))
                .Expect("It never casts Scorching Ray and casts Magic Missile once", Expect.All(
                    CastEvents("caster", SpellNames.SCORCHING_RAY, 0), CastEvents("caster", SpellNames.MAGIC_MISSILE, 1)))
                .Expect("Only one 1st-level slot is spent (PHB p.177)", FactIs("spent", "L1+1"));
            if (ui)
                b = b.Expect("Ui: the menu's Scorching Ray is refused with the key-score log line and spends nothing", Expect.All(
                    Expect.StepStatus("caster", 1, "Cast", 0, "refused"),
                    Expect.Count("log", e => (e.Str("text") ?? "").Contains("Dazed Ui Wizard cannot cast Scorching Ray: a Wizard needs INT 12 for a level-2 spell and has 11"), 1, 99),
                    FactIs("refused.spent", "none"),
                    Expect.StepStatus("caster", 1, "Cast", 1, "done")));
            return b.Build();
        }
    }
}
#endif
