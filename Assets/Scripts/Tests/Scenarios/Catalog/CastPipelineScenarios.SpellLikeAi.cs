#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 16 (docs/designs/mm_specials_batch16.md, b16-spell-like-ai; DC5): the AI chooses a spell-like ability
    /// (AiSpellLikeCandidates in AIService.ScoreCastableSpells) and the potion trigger weighs it (AIService.BestSpellValueThisTurn,
    /// AI-101). The fixture is step 15's: an AI-run goblin (no casting class, no SpellcastingComponent) granted spell-like
    /// abilities by a Tweak, not a database entry. The step's AI choices change no PC rule (the PC's spell-like cast is
    /// step 15's, rules/sla-gnome-ui); the one rule its review added (a "self only" target, below) has a Ui, a Scripted and
    /// an AI scenario.
    /// <list type="bullet">
    /// <item>rules/sla-fixture-casts-ai: an AI goblin with magic missile 1/day and ray of frost at will casts its magic
    /// missile at the Scripted wizard in round 1 (its one use spent, 5 damage with the d4 forced to 4) and never again;
    /// the decision trace names the candidate with its use count.</item>
    /// <item>rules/sla-fixture-potion-weighs-sla: two AI goblins at 40% of their hit points, each with a potion of cure
    /// light wounds and magic missile 1/day at caster level 9 (five missiles, MM p.315); "strong" (9 hit points lost, so the
    /// drink's 5.5 beats one missile and loses to five) still has its use: the drink loses to the spell-like magic missile
    /// valued at the ability's caster level, which it casts, keeping its potion; "spent" has used it: it drinks.</item>
    /// <item>The step 16 review moved the "self only" rule into the cast core (SpellLikeAbilityRules.TargetRefusal, SPL-364),
    /// so it binds every caster: rules/sla-self-only-scripted (a Scripted goblin's barkskin, self only, is refused on its
    /// ally and then cast on itself), rules/sla-self-only-ui (a Ui gnome clicking its ally casts it on itself: the PC aim
    /// offers no other target) and rules/sla-fixture-self-only-ai (an AI goblin aims it at itself, never its ally).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SpellLikeAiStep16()
        {
            yield return S("sla-fixture-casts-ai", SlaFixtureCastsAi);
            yield return S("sla-fixture-potion-weighs-sla", SlaFixturePotionWeighsSla);
            yield return S("sla-self-only-scripted", SlaSelfOnlyScripted);
            yield return S("sla-self-only-ui", SlaSelfOnlyUi);
            yield return S("sla-fixture-self-only-ai", SlaFixtureSelfOnlyAi);
        }

        /// <summary>Barkskin 1/day, self only (an MM entry's qualifier; caster level = the Hit Dice, MM p.315).</summary>
        private static void GrantSelfOnlyBarkskin(CharacterController c)
        {
            SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.BARKSKIN, UsesPerDay = 1, SelfOnly = true }
            }, "scenario");
        }

        private static Func<TraceView, ExpectResult> BarkskinCasts(string by, string target, int count)
            => Expect.Count("cast", e => e.Str("by") == by && e.Str("target") == target && e.Str("spell") == SpellNames.BARKSKIN, count, count);

        private static ScenarioBuilder SlaAiRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "spell-like", "ai")
                .Covers("batch 16 step 16", "DC5", "PC_NPC_PARITY", "MM p.315", "AI-080");

        private const string PotionOfCureLightWounds = "potion_cure_light_wounds";

        private static void GiveCureLightWoundsPotion(CharacterController c)
        {
            ItemData item = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.PotionCureLightWounds);
            if (item == null || item.Id != PotionOfCureLightWounds)
                throw new InvalidOperationException("the potion of cure light wounds is not " + PotionOfCureLightWounds);
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || !inv.AddItem(item))
                throw new InvalidOperationException(c.Stats.CharacterName + " cannot carry " + PotionOfCureLightWounds);
        }

        private static int CountCureLightWoundsPotions(CharacterController c)
        {
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || inv.GeneralSlots == null)
                return 0;
            int n = 0;
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
                if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == PotionOfCureLightWounds)
                    n += Math.Max(1, inv.GeneralSlots[i].Quantity);
            return n;
        }

        private static void SetHitPoints(CharacterController c, int hp)
        {
            c.Stats.CurrentHP = hp;
            c.SyncHPStateFromCurrentHP(emitLog: false);
        }

        /// <summary>The round's decision-trace rows of <paramref name="site"/> (Inconclusive when the trace is off).</summary>
        private static List<global::AiDecisionTrace.Decision> TraceRows(int round, string site)
            => global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                .Where(t => t.Round == round).SelectMany(t => t.Decisions).Where(d => d.Site == site).ToList();

        // -- rules/sla-fixture-casts-ai --

        /// <summary>
        /// An AI goblin "gob" at (12,10) with step 15's fixture abilities (magic missile 1/day, ray of frost at will; caster
        /// level = its 1 Hit Die) and its pack emptied, against a sturdy Scripted wizard at (2,10). The melee routine's
        /// cast-first step (AIProfile.DefaultShouldTryCastBeforeMelee, which counts the ability since step 16) takes the
        /// spell walk, whose candidates now include the abilities (AiSpellLikeCandidates): it casts the spell-like magic
        /// missile (one missile at caster level 1, the d4 forced to 4: 5 damage), spending its one use and no slot (it has
        /// none). In round 2 the magic missile is no candidate (spent, MM p.315), so it is not cast again.
        /// </summary>
        private static ScenarioDef SlaFixtureCastsAi()
        {
            return SlaAiRules("rules/sla-fixture-casts-ai", "An AI goblin uses its spell-like magic missile once, spending its 1/day use (DC5; MM p.315)")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Wizard("Sla Target Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("gob", "goblin", 12, 10, Control.Ai)
                .Tweak("hero", Sturdy)
                .Tweak("gob", c => { EmptyPack(c); GrantFixtureSla(c); Sturdy(c); })
                .Initiative("gob", "hero")
                .Force(4, 4, null, -1)
                .Turn("hero", 1,
                    Step.Assert("after the goblin's turn", ctx =>
                    {
                        CharacterController g = ctx.Get("gob");
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "gob.spellcasting", g.Spellcasting != null);
                        Fact(ctx, "r1.uses.mm", Uses(g, SpellNames.MAGIC_MISSILE));
                        Fact(ctx, "r1.uses.ray", Uses(g, SpellNames.RAY_OF_FROST));
                        Fact(ctx, "r1.hero.lost", h.Stats.TotalMaxHP - h.Stats.CurrentHP);
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("hero", 2,
                    Step.Assert("round 2", ctx =>
                    {
                        CharacterController g = ctx.Get("gob");
                        Fact(ctx, "r2.uses.mm", Uses(g, SpellNames.MAGIC_MISSILE));
                        Fact(ctx, "r2.mm.candidate", AiSpellLikeCandidates.Candidates(g, false, out _).Any(s => s.SpellId == SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("The goblin has no SpellcastingComponent: its only magic is the fixture's abilities (F3)", FactIs("gob.spellcasting", false))
                .Expect("Round 1: it casts its spell-like magic missile at the wizard",
                    Expect.Count("cast", e => e.Str("by") == "gob" && e.Round == 1 && e.Str("spell") == SpellNames.MAGIC_MISSILE, 1, 1))
                .Expect("One missile at caster level 1 (its Hit Dice, MM p.315), the d4 forced to 4: 5 damage", FactIs("r1.hero.lost", 5))
                .Expect("Its 1/day use is spent, the at-will ray of frost untouched (MM p.315)",
                    FactsAre(("r1.uses.mm", "0/1 today"), ("r1.uses.ray", "at will"), ("r2.uses.mm", "0/1 today"), ("r2.mm.candidate", false)))
                .Expect("The magic missile is cast once in the fight", Expect.Count("cast", e => e.Str("by") == "gob" && e.Str("spell") == SpellNames.MAGIC_MISSILE, 1, 1))
                .Expect("The cast is marked a spell-like use", v =>
                {
                    List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.SpellLike, "gob");
                    return marks.Count(m => m.Detail == SpellNames.MAGIC_MISSILE) == 1
                        ? ExpectResult.Pass(string.Join(",", marks.Select(m => m.Detail)))
                        : ExpectResult.Fail(marks.Count + " marks: " + string.Join(",", marks.Select(m => m.Detail)));
                })
                .Expect("The decision trace's spell rows name the ability with its use count", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = TraceRows(1, "SpellScore");
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no SpellScore row in round 1")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    string all = string.Join(" | ", rows.Select(d => d.Chosen));
                    return rows.Any(d => (d.Chosen ?? "").Contains("Magic Missile (spell-like, 1/1 today"))
                        ? ExpectResult.Pass(all)
                        : ExpectResult.Fail(all);
                })
                .Build();
        }

        // -- rules/sla-self-only-scripted --

        /// <summary>
        /// A Scripted goblin with barkskin 1/day, self only: aimed at its adjacent ally the cast core refuses it (no use
        /// spent, the standard action kept; SpellLikeAbilityRules.TargetRefusal, SPL-364), then aimed at itself it is cast.
        /// </summary>
        private static ScenarioDef SlaSelfOnlyScripted()
        {
            return SlaAiRules("rules/sla-self-only-scripted", "A Scripted goblin's self-only barkskin is refused on its ally and cast on itself (SPL-364)")
                .Covers("SPL-364")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Self Only Far Wizard", 3)), 2, 10, Control.Idle)
                .Npc("gob", "goblin", 12, 10, Control.Scripted)
                .Npc("mate", "goblin", 13, 10, Control.Idle)
                .Tweak("gob", c => { GrantSelfOnlyBarkskin(c); Sturdy(c); })
                .Tweak("hero", Sturdy)
                .Initiative("gob", "mate", "hero")
                .Turn("gob", 1,
                    Step.CastSpellLike(SpellNames.BARKSKIN, "mate"),
                    Step.Assert("after the refusal", ctx =>
                    {
                        CharacterController g = ctx.Get("gob");
                        Fact(ctx, "refused.uses", Uses(g, SpellNames.BARKSKIN));
                        Fact(ctx, "refused.actions", Actions(g));
                        Fact(ctx, "rule.mate", SpellLikeAbilityRules.TargetRefusal(g, SpellNames.BARKSKIN, ctx.Get("mate")) ?? "none");
                        return true;
                    }),
                    Step.CastSpellLike(SpellNames.BARKSKIN, "gob"),
                    Step.Assert("after the self-cast", ctx => { Fact(ctx, "cast.uses", Uses(ctx.Get("gob"), SpellNames.BARKSKIN)); return true; }))
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("Aimed at its ally the self-only barkskin is refused, no use spent, the standard action kept",
                    Expect.All(Expect.StepStatus("gob", 1, "CastSpellLike(" + SpellNames.BARKSKIN + ",mate", 0, "refused"),
                        FactsAre(("refused.uses", "1/1 today"), ("refused.actions", "smf"), ("rule.mate", SpellLikeAbilityRules.RefusalSelfOnlyTarget))))
                .Expect("Aimed at itself it is cast, its use spent", Expect.All(BarkskinCasts("gob", "gob", 1), FactIs("cast.uses", "0/1 today")))
                .Expect("Nothing is cast on the ally", Expect.None("cast", e => e.Str("target") == "mate"))
                .Build();
        }

        // -- rules/sla-self-only-ui --

        /// <summary>
        /// A Ui gnome fighter granted barkskin 1/day, self only, picks it from the spell menu's "Spell-like abilities" block
        /// and the step names its adjacent ally: the PC aim casts it on the gnome itself (GameManager.BeginPendingSpellTargeting
        /// treats it as a Self spell, no touch prompt), as the cast core requires for every caster (SPL-364).
        /// </summary>
        private static ScenarioDef SlaSelfOnlyUi()
        {
            return SlaAiRules("rules/sla-self-only-ui", "A Ui gnome's self-only barkskin lands on the gnome, not the ally it named (SPL-364)")
                .Covers("SPL-364")
                .MaxRounds(1)
                .Pc("gnome", ActorSource.Stats(() => GnomeFighter("Self Only Gnome", 12)), 5, 10, Control.Ui)
                .Pc("mate", ActorSource.Stats(() => GnomeFighter("Self Only Mate", 12)), 6, 10, Control.Ui)
                .Npc("gob", "goblin", 14, 10, Control.Idle)
                .Tweak("gnome", GrantSelfOnlyBarkskin)
                .Tweak("gob", Sturdy)
                .Initiative("gnome", "mate", "gob")
                .Turn("gnome", 1,
                    Step.CastSpellLike(SpellNames.BARKSKIN, "mate"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController g = ctx.Get("gnome");
                        Fact(ctx, "uses", Uses(g, SpellNames.BARKSKIN));
                        Fact(ctx, "actions", Actions(g));
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("mate", 1, Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The barkskin is cast on the gnome itself, once", BarkskinCasts("gnome", "gnome", 1))
                .Expect("Nothing is cast on the ally", Expect.None("cast", e => e.Str("target") == "mate"))
                .Expect("Its use and its standard action are spent", FactsAre(("uses", "0/1 today"), ("actions", "-m-")))
                .Build();
        }

        // -- rules/sla-fixture-self-only-ai --

        /// <summary>
        /// An AI goblin with barkskin 1/day, self only, and its pack emptied, an Idle goblin ally beside it and a sturdy
        /// Scripted wizard far off: the spell walk scores the ability on the goblin itself (AIService.ScoreCastableSpells,
        /// the step 16 review) and casts it there, never on its ally (the cast core would refuse that, SPL-364).
        /// </summary>
        private static ScenarioDef SlaFixtureSelfOnlyAi()
        {
            return SlaAiRules("rules/sla-fixture-self-only-ai", "An AI goblin casts its self-only barkskin on itself, never its ally (SPL-364)")
                .Covers("SPL-364")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Self Only Ai Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("gob", "goblin", 12, 10, Control.Ai)
                .Npc("mate", "goblin", 13, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Tweak("gob", c => { EmptyPack(c); GrantSelfOnlyBarkskin(c); Sturdy(c); })
                .Initiative("gob", "mate", "hero")
                .Turn("hero", 1,
                    Step.Assert("after the goblin's turn", ctx => { Fact(ctx, "uses", Uses(ctx.Get("gob"), SpellNames.BARKSKIN)); return true; }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("It casts its barkskin on itself in round 1, spending its use", Expect.All(BarkskinCasts("gob", "gob", 1), FactIs("uses", "0/1 today")))
                .Expect("Nothing is cast on its ally", Expect.None("cast", e => e.Str("target") == "mate"))
                .Build();
        }

        // -- rules/sla-fixture-potion-weighs-sla --

        /// <summary>
        /// Batch 15's DC4 potion trigger with its AI-101 spell comparison, for a spell-like ability (step 16): two AI goblins
        /// at 40% of their maximum hit points (rounded down, at least 1), each with only a potion of cure light wounds and
        /// magic missile 1/day at caster level 9 (five missiles, 17.5 expected; MM p.315, PHB p.251), far from a sturdy
        /// Scripted wizard at (2,10) (out of their move and reach, nothing threatens them). "strong" has 10 more maximum hit
        /// points (15: 6 left, 9 lost), so the drink is worth its whole 5.5 (1d8+1, DMG p.229): more than one missile (3.5,
        /// the value at the goblin's 1 Hit Die) and less than five (the value at the ability's caster level, batch 16 step 16
        /// review). It still has its use, so the drink loses to the spell-like magic missile in BestSpellValueThisTurn: it
        /// does not drink and casts the missiles, keeping its potion. "spent" used its magic missile before the fight: it has
        /// nothing to cast, so it drinks (as rules/npc-drinks-potion's goblin does).
        /// </summary>
        private static ScenarioDef SlaFixturePotionWeighsSla()
        {
            Action<CharacterController> fixture = c =>
            {
                EmptyPack(c);
                GiveCureLightWoundsPotion(c);
                SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
                {
                    new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1, CasterLevel = 9 }
                }, "scenario");
                SetHitPoints(c, Math.Max(1, c.Stats.TotalMaxHP * 2 / 5));
            };
            return SlaAiRules("rules/sla-fixture-potion-weighs-sla", "An AI goblin at 40% casts its spell-like magic missile rather than drink; with the use spent it drinks (DC4; AI-101)")
                .Covers("DC4", "AI-101", "DMG p.229")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Far Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("strong", "goblin", 14, 10, Control.Ai)
                .Npc("spent", "goblin", 14, 14, Control.Ai)
                .Tweak("hero", Sturdy)
                .Tweak("strong", c => { c.Stats.AdjustMaxHP(10); fixture(c); })
                .Tweak("spent", c => { fixture(c); SpellLikeAbilityRules.Spend(c, SpellNames.MAGIC_MISSILE); })
                .Initiative("strong", "spent", "hero")
                .Force(8, 8, null, -1)
                .Turn("hero", 1,
                    Step.Assert("after the goblins' turns", ctx =>
                    {
                        CharacterController strong = ctx.Get("strong"), spent = ctx.Get("spent");
                        Fact(ctx, "strong.count", CountCureLightWoundsPotions(strong));
                        Fact(ctx, "strong.uses", Uses(strong, SpellNames.MAGIC_MISSILE));
                        Fact(ctx, "spent.count", CountCureLightWoundsPotions(spent));
                        Fact(ctx, "spent.full", spent.Stats.CurrentHP == spent.Stats.TotalMaxHP);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("\"strong\" keeps its potion and spends its spell-like use", FactsAre(("strong.count", 1), ("strong.uses", "0/1 today")))
                .Expect("\"strong\" casts its spell-like magic missile in round 1",
                    Expect.Count("cast", e => e.Str("by") == "strong" && e.Round == 1 && e.Str("spell") == SpellNames.MAGIC_MISSILE, 1, 1))
                .Expect("\"spent\" drinks its potion and is healed to full (1d8+1 = 9, DMG p.229)", FactsAre(("spent.count", 0), ("spent.full", true)))
                .Expect("\"spent\" casts nothing", Expect.None("cast", e => e.Str("by") == "spent"))
                .Expect("The decision trace's Consumable rows: \"strong\" weighed the drink against its spell-like Magic Missile and did not drink; \"spent\" drank", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = TraceRows(1, "Consumable");
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no Consumable row in round 1")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    string all = string.Join(" | ", rows.Select(d => d.Chosen + " [" + d.Reason + "]"));
                    bool declined = rows.Any(d => d.Chosen == "None" && (d.Reason ?? "").Contains("<= spell Magic Missile"));
                    bool drank = rows.Any(d => d.Chosen == "Drink");
                    return declined && drank ? ExpectResult.Pass(all) : ExpectResult.Fail(all);
                })
                .Build();
        }
    }
}
#endif
