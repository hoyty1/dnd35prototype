#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 8c (docs/designs/mm_specials_batch16.md, on the owner's answer to Q3): the Suggestion spell (PHB p.285)
    /// and the language-dependent rule (PHB p.174; LanguageDependentRules, SPL-334).
    /// <list type="bullet">
    /// <item>rules/suggestion-leaves-fight-ui: a Ui wizard 5 suggests to a dummy that fails its save: the dummy gets the
    /// Suggested condition (source "suggestion", the cast's DC 16, 3,000 rounds), moves away on its own turn and never
    /// attacks.</item>
    /// <item>rules/suggestion-npc-on-pc: an AI-run Enemy wizard whose only spell is Suggestion casts it at a Ui fighter: the
    /// fighter's next turn is a forced turn (the compulsion pass, GameManager.TryRunCompulsionTurn): the player's Attack step
    /// never runs and the fighter ends farther from the wizard.</item>
    /// <item>rules/suggestion-language-gate: three Ui wizards suggest to a wolf (Int 2), a deafened orc and an ordinary orc,
    /// all of whom fail any save, and a Ui cleric commands the wolf: only the ordinary orc is suggested, and the wolf gets no
    /// Command effect (PHB p.174, p.211).</item>
    /// <item>rules/suggestion-language-gate-ai: the AI twin. Two AI-run Enemy wizards whose only spell is Suggestion face a
    /// deafened Ui fighter (nearest, and wounded), a Ui fighter of Intelligence 2 and an ordinary Ui fighter: the first
    /// wizard suggests to the ordinary fighter, and the second casts no Suggestion, since the one foe it could reach already
    /// follows its ally's (batch 16 step 8c review: ScoreEnemyTarget, SpellValue.ControlValue).</item>
    /// <item>rules/suggestion-countersong: a Scripted Enemy wizard suggests to a fighter (it takes hold); a bard then starts a
    /// countersong whose result beats the stored DC, and the fighter breaks free (PHB p.29); the wizard's second Suggestion at
    /// another fighter in the song's range is resisted with the countersong result in place of a failing save.</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SuggestionStep8c()
        {
            yield return S("suggestion-leaves-fight-ui", SuggestionLeavesFightUi);
            yield return S("suggestion-npc-on-pc", SuggestionNpcOnPc);
            yield return S("suggestion-language-gate", SuggestionLanguageGate);
            yield return S("suggestion-language-gate-ai", SuggestionLanguageGateAi);
            yield return S("suggestion-countersong", SuggestionCountersong);
        }

        private static ScenarioBuilder SuggestionRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "suggestion").Covers("batch 16 step 8c", "PC_NPC_PARITY", "SPL-346");

        /// <summary>The Suggested condition on <paramref name="c"/>, or null.</summary>
        private static ConditionService.ActiveCondition SuggestedCondition(ScenarioContext ctx, CharacterController c)
            => ctx.Gm.GetActiveConditions(c).FirstOrDefault(x => x != null && ConditionRules.Normalize(x.Type) == CombatConditionType.Suggested);

        private static void Rename(CharacterController c, string name) => c.Stats.CharacterName = name;

        // -- rules/suggestion-leaves-fight-ui --

        private static ScenarioDef SuggestionLeavesFightUi()
        {
            return SuggestionRules("rules/suggestion-leaves-fight-ui", "A Ui wizard's Suggestion sends a dummy out of the fight (PHB p.285; batch 16 step 8c)")
                .Covers("PHB p.285")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Suggesting Wizard", 5)), 3, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 6, 10, Control.Ai)
                .Tweak("wizard", c => AddWizardSlot(c, 3, SpellNames.SUGGESTION))
                // The dummy's Int 1 is raised to 10: a creature of Int 2 or less cannot understand a suggestion (PHB p.174).
                .Tweak("dummy", c => { Fails(c); c.Stats.INT = 10; })
                .Initiative("wizard", "dummy")
                .Turn("wizard", 1,
                    Step.Cast(SpellNames.SUGGESTION, "dummy"),
                    Step.Assert("after", ctx =>
                    {
                        ConditionService.ActiveCondition s = SuggestedCondition(ctx, ctx.Get("dummy"));
                        Fact(ctx, "suggested", s != null);
                        Fact(ctx, "source", s != null ? s.SourceId : "none");
                        Fact(ctx, "rounds", s != null ? s.RemainingRounds : 0);
                        Fact(ctx, "dc", s != null && s.Data is SuggestedConditionData d ? d.SaveDC : 0);
                        Fact(ctx, "dist.before", ctx.Get("wizard").GetMinimumDistanceToTarget(ctx.Get("dummy"), chebyshev: true));
                        return true;
                    }))
                .Turn("wizard", 2,
                    Step.Assert("the dummy moved away", ctx =>
                    {
                        Fact(ctx, "dist.after", ctx.Get("wizard").GetMinimumDistanceToTarget(ctx.Get("dummy"), chebyshev: true));
                        Fact(ctx, "still.suggested", SuggestedCondition(ctx, ctx.Get("dummy")) != null);
                        return true;
                    }), Step.Pass())
                .Expect("The wizard casts Suggestion once", CastEvents("wizard", SpellNames.SUGGESTION, 1))
                .Expect("The dummy follows the suggestion: the spell's condition, DC 16 (10 + 3 + Int 16's 3), 5 hours (3,000 rounds)",
                    FactsAre(("suggested", true), ("source", SpellNames.SUGGESTION), ("dc", 16), ("rounds", 3000)))
                .Expect("It is still suggested in round 2", FactIs("still.suggested", true))
                .Expect("On its turn the dummy moved away from the wizard", v =>
                {
                    string a = FactOf(v, "dist.before"), b = FactOf(v, "dist.after");
                    if (a == null || b == null) return ExpectResult.Inconclusive("no distances");
                    return int.Parse(b) > int.Parse(a) ? ExpectResult.Pass(a + " -> " + b) : ExpectResult.Fail(a + " -> " + b);
                })
                .Expect("The suggested dummy never attacks", Expect.None("attack", e => e.Str("attacker") == "dummy"))
                .Build();
        }

        // -- rules/suggestion-npc-on-pc --

        private static ScenarioDef SuggestionNpcOnPc()
        {
            return SuggestionRules("rules/suggestion-npc-on-pc", "An AI-run Enemy wizard suggests to a Ui fighter, whose next turn is forced (PHB p.285; batch 16 step 8c)")
                .Covers("PHB p.285", "CHR-026")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Caster("Suggested Hero", "Fighter", 3, wis: 10, intelligence: 10)), 7, 10, Control.Ui)
                .Npc("wizard", "mist_wizard", 2, 10, Control.Ai)
                .Npc("watcher", "kobold_warrior", 2, 17, Control.Scripted)
                .Tweak("wizard", c => { AddWizardSlot(c, 3, SpellNames.SUGGESTION); SpendAllBut(c, SpellNames.SUGGESTION); Sturdy(c); })
                .Tweak("hero", Fails)
                .Tweak("watcher", Sturdy)
                .Initiative("wizard", "hero", "watcher")
                .Turn("hero", 1, Step.Attack("wizard"))
                .Turn("watcher", 1, Step.Assert("after the hero's turn", ctx =>
                {
                    CharacterController hero = ctx.Get("hero");
                    Fact(ctx, "suggested", SuggestedCondition(ctx, hero) != null);
                    Fact(ctx, "dist", hero.GetMinimumDistanceToTarget(ctx.Get("wizard"), chebyshev: true));
                    return true;
                }), Step.Pass())
                .Expect("The AI wizard casts Suggestion once", CastEvents("wizard", SpellNames.SUGGESTION, 1))
                .Expect("The hero follows the suggestion", FactIs("suggested", true))
                .Expect("The player's Attack step never runs: the turn is forced (no step done or refused)", v =>
                {
                    TraceEvent ran = v.Steps("hero", "Attack", 1).FirstOrDefault(e => e.Str("status") == "done" || e.Str("status") == "refused");
                    return ran == null ? ExpectResult.Pass("the Attack step never ran") : ExpectResult.Fail("the Attack step " + ran.Str("status"), ran.Seq);
                })
                .Expect("The hero moved away from the wizard (it started 5 squares off)", v =>
                {
                    string d = FactOf(v, "dist");
                    if (d == null) return ExpectResult.Inconclusive("no distance");
                    return int.Parse(d) > 5 ? ExpectResult.Pass("distance " + d) : ExpectResult.Fail("distance " + d);
                })
                .Expect("The hero makes no attack", Expect.None("attack", e => e.Str("attacker") == "hero"))
                .Build();
        }

        // -- rules/suggestion-language-gate --

        private static ScenarioDef SuggestionLanguageGate()
        {
            return SuggestionRules("rules/suggestion-language-gate", "Suggestion and Command fail on a wolf and a deafened orc, not on an ordinary orc (PHB p.174; SPL-334)")
                .Covers("PHB p.174", "PHB p.211", "SPL-334", "CHR-026")
                .MaxRounds(1)
                .Pc("w1", ActorSource.Stats(() => Wizard("Wizard One", 5)), 3, 6, Control.Ui)
                .Pc("w2", ActorSource.Stats(() => Wizard("Wizard Two", 5)), 3, 10, Control.Ui)
                .Pc("w3", ActorSource.Stats(() => Wizard("Wizard Three", 5)), 3, 14, Control.Ui)
                .Pc("cleric", ActorSource.Stats(() => Cleric("Commanding Cleric", 1)), 4, 6, Control.Ui)
                .Npc("wolf", "wolf_pack_hunter", 8, 6, Control.Idle)
                .Npc("deaf", "orc_warrior", 8, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 8, 14, Control.Idle)
                .Tweak("w1", c => AddWizardSlot(c, 3, SpellNames.SUGGESTION))
                .Tweak("w2", c => AddWizardSlot(c, 3, SpellNames.SUGGESTION))
                .Tweak("w3", c => AddWizardSlot(c, 3, SpellNames.SUGGESTION))
                .Tweak("cleric", c => Prepare(c, 1, SpellNames.COMMAND))
                .Tweak("wolf", c => { Fails(c); Rename(c, "Gate Wolf"); })
                .Tweak("deaf", c => { Fails(c); Rename(c, "Deaf Orc"); })
                .Tweak("orc", c => { Fails(c); Rename(c, "Plain Orc"); })
                .Initiative("w1", "w2", "w3", "cleric", "wolf", "deaf", "orc")
                .Turn("w1", 1,
                    Step.Assert("the orc is deafened (fixture)", ctx =>
                    {
                        ctx.Gm.ApplyCondition(ctx.Get("deaf"), CombatConditionType.Deafened, 10, null, sourceCategory: "Harness");
                        return ctx.Get("deaf").HasCondition(CombatConditionType.Deafened);
                    }),
                    Step.Cast(SpellNames.SUGGESTION, "wolf"))
                .Turn("w2", 1, Step.Cast(SpellNames.SUGGESTION, "deaf"))
                .Turn("w3", 1, Step.Cast(SpellNames.SUGGESTION, "orc"))
                .Turn("cleric", 1,
                    Step.Cast(SpellNames.COMMAND, "wolf"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "wolf", SuggestedCondition(ctx, ctx.Get("wolf")) != null);
                        Fact(ctx, "deaf", SuggestedCondition(ctx, ctx.Get("deaf")) != null);
                        Fact(ctx, "orc", SuggestedCondition(ctx, ctx.Get("orc")) != null);
                        StatusEffectManager sem = ctx.Get("wolf").StatusEffectManager;
                        Fact(ctx, "wolf.commanded", sem != null && sem.HasEffect(SpellNames.COMMAND));
                        return true;
                    }))
                .Expect("Each wizard casts Suggestion once", Expect.All(
                    CastEvents("w1", SpellNames.SUGGESTION, 1), CastEvents("w2", SpellNames.SUGGESTION, 1), CastEvents("w3", SpellNames.SUGGESTION, 1)))
                .Expect("The cleric casts Command once", CastEvents("cleric", SpellNames.COMMAND, 1))
                .Expect("Only the ordinary orc is suggested: the wolf (Int 2) and the deafened orc cannot understand",
                    FactsAre(("wolf", false), ("deaf", false), ("orc", true)))
                .Expect("Command has no effect on the wolf", FactIs("wolf.commanded", false))
                .Expect("The log names the language-dependent rule for the wolf (twice) and the deafened orc", v =>
                {
                    int wolf = v.Log("Gate Wolf cannot understand the words").Count;
                    int deaf = v.Log("Deaf Orc is deafened and cannot hear the words").Count;
                    return wolf >= 2 && deaf >= 1 ? ExpectResult.Pass("wolf " + wolf + ", deaf " + deaf) : ExpectResult.Fail("wolf " + wolf + ", deaf " + deaf);
                })
                .Build();
        }

        // -- rules/suggestion-language-gate-ai --

        private static Func<TraceView, ExpectResult> SuggestionsAt(string target, int count)
            => Expect.Count("cast", e => e.Str("spell") == SpellNames.SUGGESTION && e.Str("target") == target, count, count);

        private static ScenarioDef SuggestionLanguageGateAi()
        {
            return SuggestionRules("rules/suggestion-language-gate-ai", "AI wizards aim Suggestion only at a foe that can understand it and is not already suggested by their side (PHB p.174; SPL-334)")
                .Covers("PHB p.174", "PHB p.285", "SPL-334", "CHR-026")
                .Information(InformationMode.Open) // under fair information a wizard learns who cannot understand it by trying (batch 17 step 17b)
                .MaxRounds(1)
                .Npc("wiz1", "mist_wizard", 2, 10, Control.Ai)
                .Npc("wiz2", "mist_wizard", 2, 12, Control.Ai)
                .Pc("deaf", ActorSource.Stats(() => Caster("Deaf Fighter", "Fighter", 3, wis: 10, intelligence: 10)), 5, 11, Control.Ui)
                .Pc("dull", ActorSource.Stats(() => Caster("Dull Fighter", "Fighter", 3, wis: 10, intelligence: 2)), 6, 9, Control.Ui)
                .Pc("plain", ActorSource.Stats(() => Caster("Plain Fighter", "Fighter", 3, wis: 10, intelligence: 10)), 7, 11, Control.Ui)
                .Tweak("wiz1", c => { AddWizardSlot(c, 3, SpellNames.SUGGESTION); SpendAllBut(c, SpellNames.SUGGESTION); Sturdy(c); })
                .Tweak("wiz2", c => { AddWizardSlot(c, 3, SpellNames.SUGGESTION); SpendAllBut(c, SpellNames.SUGGESTION); Sturdy(c); })
                .Tweak("deaf", c =>
                {
                    Fails(c);
                    c.ApplyCondition(CombatConditionType.Deafened, 100, "scenario");
                    c.Stats.CurrentHP = Mathf.Max(1, c.Stats.CurrentHP / 3);
                })
                .Tweak("dull", Fails)
                .Tweak("plain", Fails)
                .Initiative("wiz1", "wiz2", "deaf", "dull", "plain")
                .Turn("deaf", 1, Step.Pass())
                .Turn("dull", 1, Step.Assert("after both wizards", ctx =>
                {
                    Fact(ctx, "deaf", SuggestedCondition(ctx, ctx.Get("deaf")) != null);
                    Fact(ctx, "dull", SuggestedCondition(ctx, ctx.Get("dull")) != null);
                    Fact(ctx, "plain", SuggestedCondition(ctx, ctx.Get("plain")) != null);
                    return true;
                }), Step.Pass())
                .Turn("plain", 1, Step.Pass())
                .Expect("The first wizard suggests to the ordinary fighter", Expect.Count("cast",
                    e => e.Str("by") == "wiz1" && e.Str("spell") == SpellNames.SUGGESTION && e.Str("target") == "plain", 1, 1))
                .Expect("No Suggestion at the deafened fighter or the fighter of Intelligence 2", Expect.All(SuggestionsAt("deaf", 0), SuggestionsAt("dull", 0)))
                .Expect("The second wizard casts no Suggestion: its one possible target already follows its ally's", CastEvents("wiz2", SpellNames.SUGGESTION, 0))
                .Expect("Only the ordinary fighter is suggested", FactsAre(("deaf", false), ("dull", false), ("plain", true)))
                .Build();
        }

        // -- rules/suggestion-countersong --

        private static void LoudPerformer(CharacterController c)
            => c.Stats.Bonuses.Set("scenario_perform", BonusTarget.Skill, BonusType.Circumstance, 20, "Scenario fixture", "Perform");

        private static ScenarioDef SuggestionCountersong()
        {
            return SuggestionRules("rules/suggestion-countersong", "A countersong frees a suggested fighter and replaces another's failing save (PHB p.29; batch 16 step 8c)")
                .Covers("PHB p.29", "CHR-026")
                .MaxRounds(2)
                .Npc("wizard", "mist_wizard", 2, 10, Control.Scripted)
                .Pc("bard", ActorSource.Stats(() => BardScenarios.Bard("Countersinger", 4)), 8, 12, Control.Scripted)
                .Pc("f1", ActorSource.Stats(() => BardScenarios.Fighter("First Fighter", 3)), 7, 10, Control.Scripted)
                .Pc("f2", ActorSource.Stats(() => BardScenarios.Fighter("Second Fighter", 3)), 6, 13, Control.Scripted)
                .Tweak("wizard", c =>
                {
                    AddWizardSlot(c, 3, SpellNames.SUGGESTION);
                    AddWizardSlot(c, 3, SpellNames.SUGGESTION);
                    SpendAllBut(c, SpellNames.SUGGESTION, SpellNames.SUGGESTION);
                    Sturdy(c);
                })
                .Tweak("bard", c => { LoudPerformer(c); Sturdy(c); })
                .Tweak("f1", Fails)
                .Tweak("f2", Fails)
                .Initiative("wizard", "bard", "f1", "f2")
                .Turn("wizard", 1, Step.Cast(SpellNames.SUGGESTION, "f1"),
                    Step.Assert("f1 is suggested before the song", ctx =>
                    {
                        Fact(ctx, "f1.before", SuggestedCondition(ctx, ctx.Get("f1")) != null);
                        return true;
                    }))
                .Turn("bard", 1, Step.BardicMusic(BardicAbility.Countersong),
                    Step.Assert("after the song starts", ctx =>
                    {
                        Fact(ctx, "f1.after", SuggestedCondition(ctx, ctx.Get("f1")) != null);
                        return true;
                    }))
                .Turn("f1", 1, Step.Pass())
                .Turn("f2", 1, Step.Pass())
                .Turn("wizard", 2, Step.Cast(SpellNames.SUGGESTION, "f2"),
                    Step.Assert("f2 after the second Suggestion", ctx =>
                    {
                        Fact(ctx, "f2", SuggestedCondition(ctx, ctx.Get("f2")) != null);
                        return true;
                    }))
                .Turn("bard", 2, Step.Pass())
                .Turn("f1", 2, Step.Pass())
                .Turn("f2", 2, Step.Pass())
                .Expect("The wizard casts Suggestion twice", CastEvents("wizard", SpellNames.SUGGESTION, 2))
                .Expect("The first fighter is suggested, then freed by the countersong (Perform result >= the stored DC 17)",
                    FactsAre(("f1.before", true), ("f1.after", false)))
                .Expect("The second fighter resists with the countersong result in place of its failing save", FactIs("f2", false))
                .Expect("The log shows the break and the save replaced", v =>
                {
                    int broke = v.Log("First Fighter breaks free of Suggestion with the countersong").Count;
                    int replaced = v.Log("Second Fighter uses the countersong").Count;
                    return broke >= 1 && replaced >= 1 ? ExpectResult.Pass("break " + broke + ", replace " + replaced)
                        : ExpectResult.Fail("break " + broke + ", replace " + replaced);
                })
                .Build();
        }
    }
}
#endif
