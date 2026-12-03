#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 17 (docs/designs/mm_specials_batch16.md, b16-spell-like-creatures; CRE-015, CRE-017, AI-108): the
    /// creatures' spell-like abilities as MM data (MonsterSpellLikeData, NPCDefinition.SpellLikeAbilities), an AI-run
    /// summon's use of them (AIService.TrySummonSpellLikeTurn) and the PHB p.286 rule that a summoned creature cannot use
    /// its summoning, conjuring, teleportation or planar travel abilities (SpellLikeAbilityRules.Refusal), PC- or AI-run.
    /// <list type="bullet">
    /// <item>rules/lantern-archon-aids-ai: an enemy's summoned lantern archon, AI-run, casts its at-will aid in its first turn
    /// (MM p.16; AI-108).</item>
    /// <item>rules/barghest-sla-ai: an AI-run barghest is granted its list (misdirection left out, DR4) and uses only its own
    /// abilities, each within its uses (MM p.22).</item>
    /// <item>rules/imp-invisible-ai: an AI-run imp, its suggestion spent, turns itself invisible (self only; MM p.56).</item>
    /// <item>rules/dragon-sla-ai: a juvenile gold dragon has bless 3/day at its age category or sorcerer caster level, the
    /// young one none, and the AI weighs it (MM p.69, p.85; CRE-015).</item>
    /// <item>rules/summoned-sla-ai and its Ui twin rules/summoned-sla-ui: a summoned archon given a fixture summon monster I
    /// and dimension door cannot use them (PHB p.286), and its aid still works; its summoner can (the rule is the summon's).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SpellLikeCreaturesStep17()
        {
            yield return S("lantern-archon-aids-ai", LanternArchonAidsAi);
            yield return S("barghest-sla-ai", BarghestSlaAi);
            yield return S("imp-invisible-ai", ImpInvisibleAi);
            yield return S("dragon-sla-ai", DragonSlaAi);
            yield return S("summoned-sla-ai", SummonedSlaAi);
            yield return S("summoned-sla-ui", SummonedSlaUi);
        }

        private static ScenarioBuilder SlaCreatureRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "spell-like", "ai")
                .Covers("batch 16 step 17", "MM p.315", "PC_NPC_PARITY", "AI-080");

        /// <summary>The creature's granted abilities: "&lt;spell id&gt; &lt;frequency&gt;[ CL&lt;n&gt;]", comma-separated, in grant order.</summary>
        private static string SlaList(CharacterController c)
        {
            SpellLikeAbilityState st = SpellLikeAbilityRules.StateOf(c);
            if (st == null || st.Count == 0)
                return "none";
            return string.Join(",", st.Abilities.Select(a => a.SpellId + " " + a.DescribeFrequency() + (a.CasterLevel > 0 ? " CL" + a.CasterLevel : "")));
        }

        private static Func<TraceView, ExpectResult> SpellLikeMarks(string by, Func<string, bool> detailOk, int min, int max)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.SpellLike, by);
                string all = string.Join(",", marks.Select(m => m.Detail));
                int n = marks.Count(m => detailOk(m.Detail));
                return n >= min && n <= max && marks.All(m => detailOk(m.Detail))
                    ? ExpectResult.Pass(marks.Count + " marks: " + all)
                    : ExpectResult.Fail(marks.Count + " marks: " + all);
            };

        /// <summary>An enemy orc summoner at (18,2) summons <paramref name="npcId"/> at (17,3) in its round 1 turn and adopts it as "archon".</summary>
        private static Step SummonArchon(string npcId, Action<ScenarioContext, CharacterController> after)
            => Step.Assert("The summoner's " + npcId + " appears beside it (the game's summon spawn, next in initiative)", ctx =>
            {
                var option = new SummonMonsterOption { DisplayName = "Lantern Archon", NpcDefinitionId = npcId };
                CharacterController a = ctx.Gm.Harness_SummonIntoFight(ctx.Get("summoner"), new Vector2Int(17, 3), option, 10);
                bool adopted = a != null && ctx.Adopt("archon", a);
                Fact(ctx, "summoned", a != null ? a.WasSummoned + "|" + ctx.Gm.IsSummonedCreature(a) : "none");
                if (a != null)
                {
                    Fact(ctx, "archon.sla", SlaList(a));
                    after?.Invoke(ctx, a);
                }
                return adopted;
            });

        // -- rules/lantern-archon-aids-ai --

        /// <summary>
        /// An enemy orc warrior (Scripted) summons a lantern archon (Summon Monster I list's archon line, PHB p.287) beside
        /// itself; the archon is AI-run. Its foes stand far off. In its first turn the summon routine
        /// (GameManager.AI_SummonedCreature) weighs its spell-like abilities after its breath option (it has none) and casts
        /// its at-will aid (MM p.16), which stays at will. Before step 17 the archon had no ability and only flew in.
        /// </summary>
        private static ScenarioDef LanternArchonAidsAi()
        {
            return SlaCreatureRules("rules/lantern-archon-aids-ai", "An enemy's summoned lantern archon, AI-run, casts its at-will aid in its first turn (MM p.16; AI-108)")
                .Covers("AI-108", "MM p.16", "PHB p.287")
                .MaxRounds(1)
                .Npc("summoner", "orc_warrior", 18, 2, Control.Scripted)
                .Tweak("summoner", Sturdy)
                .Adopted("archon", Control.Scripted, CharacterTeam.Enemy)
                .AiWhenUnscripted("archon")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 4, 12, Control.Idle)
                .Tweak("hero", Sturdy)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy)
                .Initiative("summoner", "hero", "watcher")
                .Turn("summoner", 1, SummonArchon("lantern_archon", null))
                .Turn("watcher", 1,
                    Step.Assert("after the archon's turn", ctx =>
                    {
                        Fact(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                        Fact(ctx, "aid.uses", Uses(ctx.Get("archon"), SpellNames.AID));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("The archon is a summon the game knows", FactIs("summoned", "True|True"))
                .Expect("The archon is granted aid, detect evil and continual flame at will, caster level 3rd (MM p.16)",
                    FactIs("archon.sla", "aid at will CL3,detect_evil at will CL3,continual_flame at will CL3"))
                .Expect("The archon's turn is an AI turn", Expect.Controller("archon", "ai"))
                .Expect("Round 1: it casts its aid once",
                    Expect.Count("cast", e => e.Str("by") == "archon" && e.Round == 1 && e.Str("spell") == SpellNames.AID, 1, 1))
                .Expect("The cast is a spell-like use", SpellLikeMarks("archon", d => d == SpellNames.AID, 1, 1))
                .Expect("Its aid stays at will (MM p.315)", FactIs("aid.uses", "at will"))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", FactIs("airun", 0))
                .Build();
        }

        // -- rules/barghest-sla-ai --

        /// <summary>
        /// An AI-run barghest against two sturdy idle fighters, for two rounds. Its spawn grants blink, levitate and rage at
        /// will and charm monster, crushing despair and dimension door 1/day at its Hit Dice (MM p.22); misdirection is not in
        /// the game and is left out (DR4, SPL-365). Whatever the AI picks, every spell-like use is one of its own abilities and
        /// no 1/day ability is used twice; it uses at least one (a combat spell-like ability makes it a caster, step 16).
        /// </summary>
        private static ScenarioDef BarghestSlaAi()
        {
            string[] own = { SpellNames.BLINK, SpellNames.LEVITATE, SpellNames.RAGE, SpellNames.CHARM_MONSTER, SpellNames.CRUSHING_DESPAIR, SpellNames.DIMENSION_DOOR };
            string[] daily = { SpellNames.CHARM_MONSTER, SpellNames.CRUSHING_DESPAIR, SpellNames.DIMENSION_DOOR };
            ScenarioBuilder b = SlaCreatureRules("rules/barghest-sla-ai", "An AI-run barghest uses only its own spell-like abilities, each within its uses (MM p.22; CRE-017)")
                .Covers("CRE-017", "MM p.22", "DR4")
                .MaxRounds(2)
                .Npc("barghest", "barghest", 12, 10, Control.Ai)
                .Tweak("barghest", Sturdy)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 9, 10, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 9, 11, Control.Idle)
                .Tweak("hero", Sturdy)
                .Tweak("hero2", Sturdy)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy)
                .Initiative("barghest", "hero", "hero2", "watcher")
                .Turn("watcher", 1,
                    Step.Assert("the barghest's list", ctx =>
                    {
                        Fact(ctx, "sla", SlaList(ctx.Get("barghest")));
                        Fact(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("watcher", 2, Step.Assert("round 2", ctx => { Fact(ctx, "airun2", global::ActionSetShadow.AiRunTotal); return true; }), Step.EndTurn())
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("The spawn grants its six abilities in the MM's order, misdirection left out (DR4)",
                    FactIs("sla", "blink at will,levitate at will,rage at will,charm_monster 1/day,crushing_despair 1/day,dimension_door 1/day"))
                .Expect("Its turns are AI turns", Expect.Controller("barghest", "ai"))
                .Expect("It uses at least one spell-like ability, every one its own", SpellLikeMarks("barghest", d => own.Contains(d), 1, 4))
                .Expect("No misdirection (not in the game) is cast", Expect.None("cast", e => e.Str("by") == "barghest" && e.Str("spell") == "misdirection"))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", FactsAre(("airun", 0), ("airun2", 0)));
            foreach (string d in daily)
                b = b.Expect("Its 1/day " + d + " is used at most once (MM p.315)", Expect.Count("cast", e => e.Str("by") == "barghest" && e.Str("spell") == d, 0, 1));
            return b.Build();
        }

        // -- rules/imp-invisible-ai --

        /// <summary>
        /// An AI-run imp (MM p.56: at will detect good, detect magic and invisibility, self only; 1/day suggestion; caster
        /// level 6th) with its suggestion spent, against a sturdy idle fighter: its one combat ability left is invisibility,
        /// which it casts on itself in round 1 (the cast core allows no other target, SPL-364), and it is invisible after.
        /// </summary>
        private static ScenarioDef ImpInvisibleAi()
        {
            return SlaCreatureRules("rules/imp-invisible-ai", "An AI-run imp turns itself invisible with its at-will, self-only invisibility (MM p.56)")
                .Covers("MM p.56", "SPL-364")
                .MaxRounds(1)
                .Npc("imp", "imp", 12, 10, Control.Ai)
                .Tweak("imp", c => { Sturdy(c); SpellLikeAbilityRules.Spend(c, SpellNames.SUGGESTION); })
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 6, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy)
                .Initiative("imp", "hero", "watcher")
                .Turn("watcher", 1,
                    Step.Assert("after the imp's turn", ctx =>
                    {
                        CharacterController imp = ctx.Get("imp");
                        Fact(ctx, "sla", SlaList(imp));
                        Fact(ctx, "suggestion", Uses(imp, SpellNames.SUGGESTION));
                        Fact(ctx, "invisible", imp.HasActiveInvisibilityEffect);
                        Fact(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The imp is granted its list, caster level 6th; commune (not in the game) left out (MM p.56, DR4)",
                    FactIs("sla", "detect_good at will CL6,detect_magic at will CL6,invisibility at will CL6,suggestion 1/day CL6"))
                .Expect("Its suggestion is spent by the fixture", FactIs("suggestion", "0/1 today"))
                .Expect("Round 1: it casts invisibility on itself",
                    Expect.Count("cast", e => e.Str("by") == "imp" && e.Round == 1 && e.Str("spell") == SpellNames.INVISIBILITY && e.Str("target") == "imp", 1, 1))
                .Expect("It never casts invisibility on another", Expect.None("cast", e => e.Str("by") == "imp" && e.Str("spell") == SpellNames.INVISIBILITY && e.Str("target") != "imp"))
                .Expect("It is invisible after its turn", FactIs("invisible", true))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", FactIs("airun", 0))
                .Build();
        }

        // -- rules/dragon-sla-ai --

        /// <summary>
        /// A juvenile gold dragon (MM p.85: bless 3/day from the juvenile age) at a caster level of its age category or its
        /// sorcerer caster level, whichever is higher (MM p.69; CRE-015), AI-run, every sorcerer spell of the day spent (0-level too),
        /// against two sturdy idle fighters. The young gold dragon has no spell-like ability. The AI's spell walk weighs the
        /// bless as its best spell against its breath and melee (the DragonChoice row names it); any spell-like use in the round is the bless.
        /// </summary>
        private static ScenarioDef DragonSlaAi()
        {
            return SlaCreatureRules("rules/dragon-sla-ai", "A juvenile gold dragon has bless 3/day at its age or sorcerer caster level and the AI weighs it (MM p.69, p.85; CRE-015)")
                .Covers("CRE-015", "MM p.69", "MM p.85")
                .MaxRounds(1)
                .Npc("dragon", "dragon_gold_juvenile", 14, 10, Control.Ai)
                .Tweak("dragon", c => { Sturdy(c); SpendAllSpontaneousSpells(c); })
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 9, 10, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 9, 12, Control.Idle)
                .Tweak("hero", Sturdy)
                .Tweak("hero2", Sturdy)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy)
                .Initiative("dragon", "hero", "hero2", "watcher")
                .Turn("watcher", 1,
                    Step.Assert("the dragon's abilities", ctx =>
                    {
                        CharacterController d = ctx.Get("dragon");
                        SpellLikeAbility bless = SpellLikeAbilityRules.StateOf(d)?.Get(SpellNames.BLESS);
                        Fact(ctx, "sla", SlaList(d));
                        Fact(ctx, "bless.cl", CasterLevelRules.For(SpellCastRequest.ForUiSpellLike(d, SpellNames.BLESS)) == (bless != null ? bless.CasterLevel : -1)
                            && bless != null && bless.CasterLevel >= 4);
                        NPCDefinition young = NPCDatabase.Get("dragon_gold_young");
                        Fact(ctx, "young.sla", young != null && young.SpellLikeAbilities != null ? young.SpellLikeAbilities.Count : -1);
                        Fact(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The juvenile gold dragon has bless 3/day (MM p.85)", v =>
                {
                    ExpectResult r = FactIs("sla", "x")(v);
                    string got = r.Detail ?? "";
                    return got.Contains("sla=bless 3/day CL") ? ExpectResult.Pass(got) : ExpectResult.Fail(got);
                })
                .Expect("Its caster level is the stated one, at least its age category 4 (MM p.69)", FactIs("bless.cl", true))
                .Expect("The young gold dragon has no spell-like ability (bless comes at juvenile)", FactIs("young.sla", 0))
                .Expect("Any spell-like use in the round is the bless", SpellLikeMarks("dragon", d => d == SpellNames.BLESS, 0, 1))
                .Expect("The Dragon routine weighs the bless as its spell against its breath and melee (its DragonChoice row)", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = TraceRows(1, "DragonChoice");
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no DragonChoice row in round 1")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    string all = string.Join(" | ", rows.Select(d => d.Chosen + " [" + d.Reason + "]"));
                    return rows.Any(d => (d.Reason ?? "").Contains("(Bless)"))
                        ? ExpectResult.Pass(all)
                        : ExpectResult.Fail(all);
                })
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", FactIs("airun", 0))
                .Build();
        }

        /// <summary>Spends every sorcerer spell of the day, 0-level ones too (PHB p.54 spells per day), so the bless is its only spell.</summary>
        private static void SpendAllSpontaneousSpells(CharacterController c)
        {
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            if (sc == null)
                return;
            if (sc.IsSpontaneousCaster && sc.SpontaneousData != null && sc.SpontaneousData.SlotsRemaining != null)
                for (int l = 0; l < sc.SpontaneousData.SlotsRemaining.Length; l++)
                    sc.SpontaneousData.SlotsRemaining[l] = 0;
            if (sc.SlotsRemaining != null)
                for (int l = 0; l < sc.SlotsRemaining.Length; l++)
                    sc.SlotsRemaining[l] = 0;
        }

        // -- rules/summoned-sla-ai and rules/summoned-sla-ui (PHB p.286) --

        /// <summary>A fixture: summon monster I and dimension door at will (a summoning and a teleportation ability).</summary>
        private static void GrantSummonTravelFixture(CharacterController c)
        {
            SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.SUMMON_MONSTER_1, UsesPerDay = 0 },
                new SpellLikeAbility { SpellId = SpellNames.DIMENSION_DOOR, UsesPerDay = 0 }
            }, "scenario");
        }

        /// <summary>
        /// An enemy orc warrior summons a lantern archon (AI-run), then gives it and itself the fixture's summon monster I and
        /// dimension door at will. The archon is a summoned creature, so the rules refuse both (PHB p.286: no summoning or
        /// conjuring, no teleportation or planar travel), the AI never sees them as candidates, and it casts its aid instead
        /// (AI-108); the summoner, not a summon, may use them.
        /// </summary>
        private static ScenarioDef SummonedSlaAi()
        {
            return SlaCreatureRules("rules/summoned-sla-ai", "A summoned archon, AI-run, cannot use summon monster or dimension door (PHB p.286) and casts its aid (AI-108)")
                .Covers("AI-108", "PHB p.286", "MM p.16")
                .MaxRounds(1)
                .Npc("summoner", "orc_warrior", 18, 2, Control.Scripted)
                .Tweak("summoner", Sturdy)
                .Adopted("archon", Control.Scripted, CharacterTeam.Enemy)
                .AiWhenUnscripted("archon")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 4, 12, Control.Idle)
                .Tweak("hero", Sturdy)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy)
                .Initiative("summoner", "hero", "watcher")
                .Turn("summoner", 1, SummonArchon("lantern_archon", (ctx, a) =>
                {
                    GrantSummonTravelFixture(a);
                    CharacterController s = ctx.Get("summoner");
                    GrantSummonTravelFixture(s);
                    Fact(ctx, "rule.summon", SpellLikeAbilityRules.Refusal(a, SpellNames.SUMMON_MONSTER_1) ?? "none");
                    Fact(ctx, "rule.door", SpellLikeAbilityRules.Refusal(a, SpellNames.DIMENSION_DOOR) ?? "none");
                    Fact(ctx, "rule.aid", SpellLikeAbilityRules.Refusal(a, SpellNames.AID) ?? "none");
                    Fact(ctx, "rule.summoner", SpellLikeAbilityRules.Refusal(s, SpellNames.SUMMON_MONSTER_1) ?? "none");
                    Fact(ctx, "candidates", string.Join(",", AiSpellLikeCandidates.Candidates(a, false, out _).Select(sp => sp.SpellId)));
                }))
                .Turn("watcher", 1,
                    Step.Assert("after the archon's turn", ctx => { Fact(ctx, "airun", global::ActionSetShadow.AiRunTotal); return true; }),
                    Step.EndTurn())
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("The archon is a summon the game knows", FactIs("summoned", "True|True"))
                .Expect("The rules refuse the summon's summon monster I and dimension door, not its aid (PHB p.286)",
                    FactsAre(("rule.summon", SpellLikeAbilityRules.RefusalSummonedTravel), ("rule.door", SpellLikeAbilityRules.RefusalSummonedTravel), ("rule.aid", "none")))
                .Expect("The summoner, not a summon, may use the same ability", FactIs("rule.summoner", "none"))
                .Expect("Neither is an AI candidate of the archon", v =>
                {
                    ExpectResult r = FactIs("candidates", "?")(v);
                    string got = r.Detail ?? "";
                    return got.Contains(SpellNames.SUMMON_MONSTER_1) || got.Contains(SpellNames.DIMENSION_DOOR) || !got.StartsWith("candidates=", StringComparison.Ordinal)
                        ? ExpectResult.Fail(got) : ExpectResult.Pass(got);
                })
                .Expect("The archon casts neither", Expect.None("cast", e => e.Str("by") == "archon"
                    && (e.Str("spell") == SpellNames.SUMMON_MONSTER_1 || e.Str("spell") == SpellNames.DIMENSION_DOOR)))
                .Expect("The archon casts its aid in round 1 (AI-108)",
                    Expect.Count("cast", e => e.Str("by") == "archon" && e.Round == 1 && e.Str("spell") == SpellNames.AID, 1, 1))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", FactIs("airun", 0))
                .Build();
        }

        /// <summary>
        /// The Ui twin: a Ui fighter's summoned lantern archon (Ui-run, the player's) is given the fixture's dimension door at
        /// will; picked from the spell menu's "Spell-like abilities" block it is refused before any targeting with the PHB
        /// p.286 reason, nothing spent; its aid, picked next and touched on the summoner, is cast.
        /// </summary>
        private static ScenarioDef SummonedSlaUi()
        {
            return SlaCreatureRules("rules/summoned-sla-ui", "A Ui summoned archon's dimension door is refused (PHB p.286); its aid is cast from the spell menu")
                .Covers("PHB p.286", "MM p.16")
                .MaxRounds(1)
                .Pc("summoner", ActorSource.Stats(() => RulesScenarios.Fighter("Summoner", 5)), 3, 3, Control.Ui)
                .Tweak("summoner", Sturdy)
                .Adopted("archon", Control.Ui, CharacterTeam.Player)
                .Npc("gob", "goblin", 14, 12, Control.Idle)
                .Tweak("gob", Sturdy)
                .Initiative("summoner", "gob")
                .Turn("summoner", 1, Step.Assert("The summoner's lantern archon appears beside it", ctx =>
                {
                    var option = new SummonMonsterOption { DisplayName = "Lantern Archon", NpcDefinitionId = "lantern_archon" };
                    CharacterController a = ctx.Gm.Harness_SummonIntoFight(ctx.Get("summoner"), new Vector2Int(4, 3), option, 10);
                    bool adopted = a != null && ctx.Adopt("archon", a);
                    if (a != null)
                    {
                        GrantSummonTravelFixture(a);
                        Fact(ctx, "summoned", a.IsControllable + "|" + ctx.Gm.IsSummonedCreature(a));
                    }
                    return adopted;
                }))
                .Turn("archon", 1,
                    Step.CastSpellLike(SpellNames.DIMENSION_DOOR, "archon"),
                    Step.Assert("after the refusal", ctx =>
                    {
                        CharacterController a = ctx.Get("archon");
                        Fact(ctx, "door.uses", Uses(a, SpellNames.DIMENSION_DOOR));
                        Fact(ctx, "door.actions", Actions(a));
                        return true;
                    }),
                    Step.CastSpellLike(SpellNames.AID, "summoner"),
                    Step.Assert("after the aid", ctx => { Fact(ctx, "aid.actions", Actions(ctx.Get("archon"))); return true; }))
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("The archon is the player's summon", FactIs("summoned", "True|True"))
                .Expect("The archon's turn is a Ui turn", Expect.Controller("archon", "ui"))
                .Expect("Its dimension door is refused with the PHB p.286 reason", LogCount("a summoned creature cannot summon, conjure, teleport or travel to another plane (PHB p.286)", 1))
                .Expect("Nothing is spent by the refusal", FactsAre(("door.uses", "at will"), ("door.actions", "smf")))
                .Expect("No dimension door is cast", Expect.None("cast", e => e.Str("spell") == SpellNames.DIMENSION_DOOR))
                .Expect("Its aid is cast on the summoner from the spell menu",
                    Expect.Count("cast", e => e.Str("by") == "archon" && e.Str("spell") == SpellNames.AID && e.Str("target") == "summoner", 1, 1))
                .Build();
        }
    }
}
#endif
