#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 11 (docs/designs/mm_specials_batch16.md, design choice DC2; AI-033, AI-008): every AI breather
    /// breathes. Before, only the Dragon routine (DragonAIProfile: dragons and the hell hound) weighed a breath, and only
    /// its primary mode; now the aggressive and defensive melee routines (the Grappler, Brute and Animal profiles), the
    /// ranged routine and a summoned creature's routine ask AIService.TryBreathOptionTurn before their melee branch, and
    /// every routine values each breath mode (DND35.AI.Valuation.BreathValue.ThisTurn: damage, and DC2's weight of a
    /// failed-save effect) and breathes the one worth the most when it is worth at least its attacks.
    /// <list type="bullet">
    /// <item>rules/behir-breathes-ai: an AI-run behir (the Grappler profile; MM p.25: a 20-ft. line, 7d6 electricity,
    /// Reflex DC 19 half) with three foes in its line breathes in round 1 and spends its standard action.</item>
    /// <item>rules/gorgon-breathes-ai: an AI-run gorgon (the Brute profile; MM p.138: a 60-ft. cone, Fortitude DC 19
    /// negates, petrification) breathes in round 1; with the breath saves forced to 10 the foes fail and are turned to
    /// stone.</item>
    /// <item>rules/copper-dragon-slow-gas-ai: an AI-run young copper dragon (the Dragon routine; MM p.83) picks its slow gas
    /// (breath mode 1, Fortitude negates, slowed) over its acid line at three sturdy foes: the gas is worth more (DC2:
    /// slow weighs 0.5 of a foe's hit points times its chance to fail). Its spells above 0th level are spent, so no spell
    /// takes the action.</item>
    /// <item>rules/mephit-breathes-ai: an AI-run fire mephit (the Animal profile; MM p.182: a 15-ft. cone of fire, 1d8,
    /// Reflex DC 12 half) breathes in round 1 rather than claw.</item>
    /// <item>rules/summoned-hell-hound-breathes-ai (step 11 review): an enemy summoner's Summon Monster III hell hound (PHB
    /// p.287; MM p.151: a 10-ft. cone, 2d6 fire, Reflex DC 13 half), AI-run, breathes in its first turn. A summon takes
    /// the summoned creature's routine (GameManager.AI_SummonedCreature), never the Dragon routine its profile names, so
    /// TryBreathOptionTurn serves it too, at its Dragon profile's thresholds.</item>
    /// <item>rules/defensive-breather-breathes-ai (step 11 review): a hobgoblin sergeant (the DefensiveMelee behaviour,
    /// AIService.ExecuteDefensiveMeleeTurn) given a test breath (a 15-ft. cone, 2d6 fire, Reflex DC 12 half; no MM
    /// creature: it pins the routine's breath site) breathes in round 1 rather than swing.</item>
    /// <item>rules/ranged-breather-breathes-ai (step 11 review): a fire mephit on the Ranged profile (the ranged routine,
    /// AIService.ExecuteRangedKiterTurn) breathes in round 1.</item>
    /// </list>
    /// Each job ends with a Scripted watcher noting the legal set's shadow count of AI-run picks outside the set (AI-080),
    /// which stays 0: the breath is asked through AiLegal.CanUse, the set's own legality.
    /// </summary>
    public static class BreathAiScenarios
    {
        private const string NotePrefix = "b16s11 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("behir-breathes-ai", BehirBreathesAi);
            yield return S("gorgon-breathes-ai", GorgonBreathesAi);
            yield return S("copper-dragon-slow-gas-ai", CopperDragonSlowGasAi);
            yield return S("mephit-breathes-ai", MephitBreathesAi);
            yield return S("summoned-hell-hound-breathes-ai", SummonedHellHoundBreathesAi);
            yield return S("defensive-breather-breathes-ai", DefensiveBreatherBreathesAi);
            yield return S("ranged-breather-breathes-ai", RangedBreatherBreathesAi);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("BreathAiScenarios rules/" + name, build);

        private static Action<CharacterController> Sturdy(string name)
            => c =>
            {
                c.Stats.AdjustMaxHP(300);
                c.Stats.CurrentHP += 300;
                if (name != null)
                    c.Stats.CharacterName = name;
            };

        private static void Note(ScenarioContext ctx, string key, object value) => ctx.Note(NotePrefix + key + "=" + value);

        private static Func<TraceView, ExpectResult> Fact(string key, string want)
            => v =>
            {
                string prefix = NotePrefix + key + "=";
                TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                if (n == null)
                    return ExpectResult.Inconclusive("no note " + key);
                string got = n.Str("text").Substring(prefix.Length);
                return got == want ? ExpectResult.Pass(key + "=" + got, n.Seq) : ExpectResult.Fail(key + "=" + got + ", expected " + want, n.Seq);
            };

        private static Func<TraceView, ExpectResult> LogCount(string regex, int count)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == count ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s), expected " + count);
            };

        /// <summary>The breath marks (SpecialTrace.Breath, outside the hash) by <paramref name="by"/> whose detail starts with <paramref name="mode"/> number <paramref name="count"/>.</summary>
        private static Func<TraceView, ExpectResult> Marks(string by, string mode, int count)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.Breath, by)
                    .Where(r => mode == null || (r.Detail ?? "").StartsWith(mode, StringComparison.Ordinal)).ToList();
                string detail = marks.Count + " " + (mode ?? "breath") + " mark(s) by " + by
                    + (marks.Count > 0 ? " (" + marks[0].Detail + ")" : string.Empty);
                return marks.Count == count ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail + ", expected " + count);
            };

        /// <summary>The <paramref name="actor"/>'s first turn end in round 1 spent its standard action (econ.std).</summary>
        private static Func<TraceView, ExpectResult> StandardSpent(string actor)
            => v =>
            {
                TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == actor && e.Round == 1);
                if (te == null || !(te.Get("econ") is JsonObj econ))
                    return ExpectResult.Fail("no turn end of " + actor + " in round 1");
                bool std = econ.Get("std") is bool su && su;
                return std ? ExpectResult.Pass("std spent", te.Seq) : ExpectResult.Fail("std not spent", te.Seq);
            };

        /// <summary>Spends a spontaneous caster's slots above 0th level, so no spell takes the breath's action.</summary>
        private static void SpendSpellsAboveZero(CharacterController c)
        {
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            if (sc == null || !sc.IsSpontaneousCaster || sc.SpontaneousData == null)
                return;
            int[] left = sc.SpontaneousData.SlotsRemaining;
            for (int l = 1; l < left.Length; l++)
                left[l] = 0;
            if (sc.SlotsRemaining != null)
            {
                for (int l = 1; l < sc.SlotsRemaining.Length; l++)
                    sc.SlotsRemaining[l] = 0;
            }
        }

        /// <summary>
        /// The breather <paramref name="npcId"/> (key "b") AI-run at (12, 9), three sturdy idle fighters in a row west of it
        /// (11..9, 9: in one line and one cone from it; the harness has four party slots), and a Scripted watcher far away who notes, last in round 1, the
        /// legal set's shadow count and each fighter's condition.
        /// </summary>
        private static ScenarioBuilder Breather(string id, string title, string npcId, Action<CharacterController> tweak, string issue, string rulesRef)
        {
            return Scenario.Define(id, title)
                .Tags("rules")
                .Covers(issue, rulesRef, "DC2", "batch 16 step 11")
                .MaxRounds(1)
                .Npc("b", npcId, 12, 9, Control.Ai)
                .Tweak("b", tweak ?? Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 11, 9, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 10, 9, Control.Idle)
                .Pc("hero3", ActorSource.Stats(() => RulesScenarios.Fighter("Hero3", 3)), 9, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Tweak("hero2", Sturdy(null))
                .Tweak("hero3", Sturdy(null))
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy(null))
                .Initiative("b", "hero", "hero2", "hero3", "watcher")
                .Turn("watcher", 1, Step.Assert("the legal set's shadow and the fighters after the breather's turn", ctx =>
                {
                    Note(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                    string[] heroes = { "hero", "hero2", "hero3" };
                    Note(ctx, "petrified", heroes.Count(k => ctx.Get(k).HasCondition(CombatConditionType.Petrified)));
                    Note(ctx, "slowed", heroes.Count(k => ctx.Get(k).Stats.SlowAttackPenalty < 0));
                    Note(ctx, "ready", ctx.Get("b").IsBreathWeaponReady);
                    return true;
                }))
                .Expect("The breather's turn is an AI turn", Expect.Controller("b", "ai"))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", Fact("airun", "0"));
        }

        private static ScenarioDef BehirBreathesAi()
        {
            return Breather("rules/behir-breathes-ai", "An AI-run behir breathes its line at three foes in round 1 (MM p.25; AI-033)",
                    "behir", null, "AI-033", "MM p.25")
                .Expect("The behir breathes its 20-ft. line once", LogCount(@"Behir unleashes a 20-ft line of", 1))
                .Expect("One breath mark, mode 0", Marks("b", "mode 0", 1))
                .Expect("Its breath is spent (MM p.25: once every 10 rounds)", Fact("ready", "False"))
                .Expect("The breath spends its standard action (MM p.69)", StandardSpent("b"))
                .Build();
        }

        private static ScenarioDef GorgonBreathesAi()
        {
            return Breather("rules/gorgon-breathes-ai", "An AI-run gorgon breathes its petrifying cone in round 1 (MM p.138; AI-033, CRE-077)",
                    "gorgon", null, "AI-033", "MM p.138")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Expect("The gorgon breathes its 60-ft. cone of petrifying breath once", LogCount(@"Gorgon unleashes a 60-ft cone of petrifying breath", 1))
                .Expect("One breath mark, mode 0", Marks("b", "mode 0", 1))
                .Expect("The foes in its cone fail their Fortitude saves (forced to 10) and are turned to stone (MM p.138)", v =>
                {
                    string prefix = NotePrefix + "petrified=";
                    TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                    if (n == null)
                        return ExpectResult.Inconclusive("no note petrified");
                    int got = int.TryParse(n.Str("text").Substring(prefix.Length), out int p) ? p : 0;
                    return got >= 1 ? ExpectResult.Pass(got + " petrified", n.Seq) : ExpectResult.Fail("nobody petrified", n.Seq);
                })
                .Build();
        }

        private static ScenarioDef CopperDragonSlowGasAi()
        {
            return Breather("rules/copper-dragon-slow-gas-ai", "An AI-run young copper dragon picks its slow gas over its acid line at three sturdy foes (MM p.83; AI-008, DC2)",
                    "dragon_copper_young", c => { Sturdy(null)(c); SpendSpellsAboveZero(c); }, "AI-008", "MM p.83")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Expect("The dragon breathes its cone of slow gas once", LogCount(@"unleashes a \d+-ft cone of slow gas", 1))
                .Expect("It does not breathe its acid line", LogCount(@"unleashes a \d+-ft line of Acid", 0))
                .Expect("One breath mark, mode 1 (the gas)", Marks("b", "mode 1", 1))
                .Expect("Foes that fail their Fortitude saves (forced to 10) are slowed (MM p.83)", v =>
                {
                    string prefix = NotePrefix + "slowed=";
                    TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                    if (n == null)
                        return ExpectResult.Inconclusive("no note slowed");
                    int got = int.TryParse(n.Str("text").Substring(prefix.Length), out int p) ? p : 0;
                    return got >= 1 ? ExpectResult.Pass(got + " slowed", n.Seq) : ExpectResult.Fail("nobody slowed", n.Seq);
                })
                .Build();
        }

        private static ScenarioDef MephitBreathesAi()
        {
            return Breather("rules/mephit-breathes-ai", "An AI-run fire mephit breathes its cone of fire in round 1 (MM p.182; AI-033)",
                    "fire_mephit", null, "AI-033", "MM p.182")
                .Expect("The mephit breathes its 15-ft. cone of fire once", LogCount(@"unleashes a 15-ft cone of Fire", 1))
                .Expect("One breath mark, mode 0", Marks("b", "mode 0", 1))
                .Expect("The breath spends its standard action (MM p.69)", StandardSpent("b"))
                .Build();
        }

        private static ScenarioDef SummonedHellHoundBreathesAi()
        {
            return Scenario.Define("rules/summoned-hell-hound-breathes-ai", "An enemy's summoned hell hound (Summon Monster III), AI-run, breathes its cone in its first turn (PHB p.287, MM p.151; AI-033)")
                .Tags("rules")
                .Covers("AI-033", "MM p.151", "PHB p.287", "DC2", "batch 16 step 11")
                .MaxRounds(1)
                .Npc("summoner", "orc_warrior", 18, 2, Control.Scripted)
                .Tweak("summoner", Sturdy(null))
                .Adopted("hound", Control.Scripted, CharacterTeam.Enemy)
                .AiWhenUnscripted("hound") // no typed turn: the AI runs the hound's turns
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 11, 9, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 10, 9, Control.Idle)
                .Pc("hero3", ActorSource.Stats(() => RulesScenarios.Fighter("Hero3", 3)), 9, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Tweak("hero2", Sturdy(null))
                .Tweak("hero3", Sturdy(null))
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 1)), 2, 2, Control.Scripted)
                .Tweak("watcher", Sturdy(null))
                .Initiative("summoner", "hero", "hero2", "hero3", "watcher")
                .Turn("summoner", 1, Step.Assert("The summoner's hell hound appears east of the fighters (the game's summon spawn, next in initiative)", ctx =>
                {
                    var option = new SummonMonsterOption { DisplayName = "Hell Hound", NpcDefinitionId = "hell_hound" };
                    CharacterController h = ctx.Gm.Harness_SummonIntoFight(ctx.Get("summoner"), new Vector2Int(12, 9), option, 10);
                    bool adopted = h != null && ctx.Adopt("hound", h);
                    Note(ctx, "summoned", h != null
                        ? h.WasSummoned + "|" + h.IsControllable + "|" + (h.aiProfile != null ? h.aiProfile.GetType().Name : "none") + "|" + h.IsBreathWeaponReady
                        : "none");
                    return adopted;
                }))
                .Turn("watcher", 1, Step.Assert("the legal set's shadow and the hound after its turn", ctx =>
                {
                    Note(ctx, "airun", global::ActionSetShadow.AiRunTotal);
                    Note(ctx, "ready", ctx.Get("hound").IsBreathWeaponReady);
                    return true;
                }))
                .Expect("The summon steps ran", Expect.AssertsPass())
                .Expect("The hound is a summon, AI-run, on the Dragon profile, its breath ready", Fact("summoned", "True|False|DragonAIProfile|True"))
                .Expect("The hound's turn is an AI turn", Expect.Controller("hound", "ai"))
                .Expect("The hound breathes its 10-ft. cone of fire once (MM p.151)", LogCount(@"unleashes a 10-ft cone of Fire", 1))
                .Expect("One breath mark, mode 0", Marks("hound", "mode 0", 1))
                .Expect("Its breath is spent (MM p.151: once every 2d4 rounds)", Fact("ready", "False"))
                .Expect("The breath spends its standard action (MM p.69)", StandardSpent("hound"))
                .Expect("No AI-run pick falls outside the legal set (ActionSetShadow, AI-080)", Fact("airun", "0"))
                .Build();
        }

        /// <summary>A 15-ft. cone of fire, 2d6, Reflex DC 12 half: a test breath for a creature without one (the routine pins).</summary>
        private static BreathWeaponDefinition TestFireCone() => new BreathWeaponDefinition
        {
            Shape = BreathWeaponShape.Cone, RangeFeet = 15, DamageCount = 2, DamageDice = 6, DamageType = DamageType.Fire,
            SaveDC = 12, SaveType = SavingThrowType.Reflex, RechargeDice = "1d4"
        };

        private static ScenarioDef DefensiveBreatherBreathesAi()
        {
            return Breather("rules/defensive-breather-breathes-ai", "An AI-run DefensiveMelee creature with a breath breathes before it swings (AIService.ExecuteDefensiveMeleeTurn; AI-033)",
                    "hobgoblin_sergeant", c => { Sturdy(null)(c); c.ConfigureBreathWeapon(TestFireCone()); }, "AI-033", "MM p.69")

                .Expect("The hobgoblin sergeant's definition runs the DefensiveMelee routine", v =>
                {
                    NPCDefinition d = NPCDatabase.Get("hobgoblin_sergeant");
                    return d != null && d.AIBehavior == NPCAIBehavior.DefensiveMelee
                        ? ExpectResult.Pass("DefensiveMelee") : ExpectResult.Fail(d != null ? d.AIBehavior.ToString() : "no definition");
                })
                .Expect("It breathes its 15-ft. cone of fire once", LogCount(@"Hobgoblin Sergeant unleashes a 15-ft cone of Fire", 1))
                .Expect("One breath mark, mode 0", Marks("b", "mode 0", 1))
                .Expect("Its breath is spent", Fact("ready", "False"))
                .Expect("The breath spends its standard action (MM p.69)", StandardSpent("b"))
                .Build();
        }

        private static ScenarioDef RangedBreatherBreathesAi()
        {
            return Breather("rules/ranged-breather-breathes-ai", "An AI-run fire mephit on the Ranged profile breathes its cone in round 1 (AIService.ExecuteRangedKiterTurn; MM p.182; AI-033)",
                    "fire_mephit", null, "AI-033", "MM p.182")
                .Profile("b", () => DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.RangedAIProfile>())
                .Expect("The mephit breathes its 15-ft. cone of fire once", LogCount(@"unleashes a 15-ft cone of Fire", 1))
                .Expect("One breath mark, mode 0", Marks("b", "mode 0", 1))
                .Expect("Its breath is spent", Fact("ready", "False"))
                .Expect("The breath spends its standard action (MM p.69)", StandardSpent("b"))
                .Build();
        }
    }
}
#endif
