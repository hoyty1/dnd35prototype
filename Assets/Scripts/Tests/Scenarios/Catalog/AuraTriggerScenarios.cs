#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 18 (docs/designs/mm_specials_batch16.md R9, R11, DR9; CRE-079, CRE-161): the sight and fear auras'
    /// own triggers (AuraTriggerRules), the same for PCs and NPCs.
    /// <list type="bullet">
    /// <item>rules/mummy-despair-sight-ui and -ai: each creature that sees the mummy saves against its despair at the start
    /// of its own turn (MM p.190; AuraTriggerRules.SightSaveAtTurnStart from GameManager.BeginCombatantTurn, before the
    /// turn-skip gate and the IsControllable fork), once: it is immune for 24 hours whether or not it saves. A failure
    /// (forced natural 1) paralyzes with fear and the turn-skip gate takes the turn; a creature 50 ft. away still sees the
    /// mummy (no range but sight); the mummy's ally saves too (every viewer, delegated RAW reading 2026-12-03); no
    /// turn-start aura fires.</item>
    /// <item>rules/krenshar-scare-standard-action-ai and -ui: the scare is a standard action at one creature within 130 ft.
    /// (MM p.163, as the scare spell at caster level 3, PHB p.274): the AI-run krenshar and a controllable creature with the
    /// scare (the Monster Abilities list's "Scare (Std)") scare a foe that fails (forced natural 1) for 3 rounds; no AoO,
    /// no attack, the standard action spent (the AI twin counts those in the krenshar's turn only: the frightened foe runs
    /// in its own turn and draws the krenshar's bite of opportunity, TST-059); a 6 HD fighter is never a subject.</item>
    /// <item>rules/shadow-mastiff-bay: the AI-run mastiff bays (MM p.222, a standard action, MM p.315): every creature in
    /// the 300-ft. spread but evil outsiders saves, its own ally included, and a failure panics; each saves once in two
    /// rounds (immune either way); the imp, an evil outsider, never saves; the bay provokes no AoO in the mastiff's turn (a
    /// panicked hero's run in its own turn draws the mastiff's bite, TST-059).</item>
    /// <item>rules/cloaker-moan-ui: a controllable creature with the moan uses three of its effects from the Monster
    /// Abilities list (MM p.36): unnerve (round 1: every creature within 60 ft., allies too, -2 on attack and damage, no
    /// save), stupor (round 2: one goblin, held), nausea (round 3: a 30-ft. cone, prone and nauseated).</item>
    /// <item>rules/cloaker-moan-ai: the AI-run cloaker moans in round 1 rather than attack (its value beats its attacks),
    /// each subject's save marked; no AoO.</item>
    /// <item>rules/cloaker-moan-then-attack-ai: the AI-run cloaker holds a lone hero with its stupor in round 1 (forced
    /// natural 1) and attacks or engulfs the held hero in round 2: a foe that cannot act is worth no other moan (the step's
    /// review).</item>
    /// <item>rules/cloaker-silenced-ai: a cloaker with a Silence on it makes no moan (PHB p.279) and attacks; nobody saves.</item>
    /// <item>rules/allip-babble: the babble stays a turn-start aura (MM p.10, "constantly mutters"): every creature within
    /// 60 ft. saves at the allip's turn start, its goblin ally included, and a failure fascinates for 2d4 rounds.</item>
    /// </list>
    /// Saves are forced through AuraTriggerRules.SightSaveDiceContext, AuraTriggerRules.ActionSaveDiceContext and
    /// GameManager.AuraSaveDiceContext. Every save is marked (SpecialTrace.AuraSave, outside the hash).
    /// </summary>
    public static class AuraTriggerScenarios
    {
        private const string NotePrefix = "b16s18 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("mummy-despair-sight-ui", MummyDespairUi);
            yield return S("mummy-despair-sight-ai", MummyDespairAi);
            yield return S("krenshar-scare-standard-action-ai", KrensharScareAi);
            yield return S("krenshar-scare-standard-action-ui", KrensharScareUi);
            yield return S("shadow-mastiff-bay", ShadowMastiffBay);
            yield return S("cloaker-moan-ui", CloakerMoanUi);
            yield return S("cloaker-moan-ai", CloakerMoanAi);
            yield return S("cloaker-moan-then-attack-ai", CloakerMoanThenAttackAi);
            yield return S("cloaker-silenced-ai", CloakerSilencedAi);
            yield return S("allip-babble", AllipBabble);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("AuraTriggerScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title, string page)
            => Scenario.Define(id, title).Tags("rules").Covers("CRE-079", page, "batch 16 step 18", "PC_NPC_PARITY");

        private static Action<CharacterController> Sturdy(string name)
            => c =>
            {
                c.Stats.AdjustMaxHP(300);
                c.Stats.CurrentHP += 300;
                if (name != null)
                    c.Stats.CharacterName = name;
            };

        private static Action<CharacterController> WithAura(string npcId)
            => c =>
            {
                Sturdy(null)(c);
                NPCDefinition def = NPCDatabase.Get(npcId);
                c.ConfigureAuraAbility(def != null ? def.AuraAbility : null);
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

        /// <summary><paramref name="key"/> has <paramref name="count"/> aura-save marks whose detail contains <paramref name="detailContains"/>.</summary>
        private static Func<TraceView, ExpectResult> SavesBy(string key, int count, string detailContains)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.AuraSave, key)
                    .Where(r => detailContains == null || (r.Detail ?? "").IndexOf(detailContains, StringComparison.Ordinal) >= 0).ToList();
                return marks.Count == count
                    ? ExpectResult.Pass(key + ": " + marks.Count + " mark(s)" + (marks.Count > 0 ? " (" + marks[0].Detail + ")" : ""))
                    : ExpectResult.Fail(key + ": " + marks.Count + " aura-save mark(s) with '" + detailContains + "', expected " + count
                        + " (all: " + string.Join(" / ", v.Specials(SpecialTrace.AuraSave, key).Select(r => r.Detail)) + ")");
            };

        private static Func<TraceView, ExpectResult> Gained(string key, CombatConditionType type, int? rounds = null)
            => v =>
            {
                List<TraceEvent> added = v.Conds(key, type).Where(e => e.Bool("added")).ToList();
                if (added.Count == 0)
                    return ExpectResult.Fail(key + " never gained " + type);
                if (rounds.HasValue && !added.Any(e => e.Int("rounds", -99) == rounds.Value))
                    return ExpectResult.Fail(key + " gained " + type + " for " + string.Join(",", added.Select(e => e.Int("rounds", -99))) + " round(s), expected " + rounds.Value);
                return ExpectResult.Pass(key + " gained " + type + " (" + added[0].Int("rounds", -99) + " rounds)", added[0].Seq);
            };

        private static Func<TraceView, ExpectResult> NeverGained(string key, CombatConditionType type)
            => v => v.Conds(key, type).Any(e => e.Bool("added")) ? ExpectResult.Fail(key + " gained " + type) : ExpectResult.Pass(key + " never gained " + type);

        private static Func<TraceView, ExpectResult> LogCount(string regex, int min, int max)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n >= min && n <= max ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) matching " + regex + ", expected " + min + "-" + max);
            };

        private static Func<TraceView, ExpectResult> NoAttacksBy(string key)
            => v => v.Attacks(key).Count == 0 ? ExpectResult.Pass("no attack by " + key) : ExpectResult.Fail(v.Attacks(key).Count + " attack(s) by " + key);

        /// <summary>
        /// No attack by <paramref name="key"/> inside its own turn of <paramref name="round"/> (inconclusive when it had none).
        /// An attack of opportunity it makes in another creature's turn (a frightened target running away, PHB p.144) is not counted (TST-059).
        /// </summary>
        private static Func<TraceView, ExpectResult> NoAttacksInOwnTurn(string key, int round)
            => v =>
            {
                List<int> turns = v.TurnIndicesOf(key, round);
                if (turns.Count == 0)
                    return ExpectResult.Inconclusive(key + " has no turn in round " + round);
                List<TraceEvent> hits = v.Attacks(key).Where(e => turns.Contains(e.Turn)).ToList();
                return hits.Count == 0
                    ? ExpectResult.Pass("no attack by " + key + " in its round-" + round + " turn (" + v.Attacks(key).Count + " in all)")
                    : ExpectResult.Fail(hits.Count + " attack(s) by " + key + " in its round-" + round + " turn", hits.Select(e => e.Seq).ToArray());
            };

        /// <summary>
        /// No attack of opportunity inside <paramref name="key"/>'s own turn of <paramref name="round"/> (inconclusive when it had none):
        /// the ability used in that turn provokes none. One drawn later by a frightened or panicked creature that runs in its
        /// own turn (combat basics step 13: a run provokes from the square it leaves, PHB p.144) is not counted (TST-059).
        /// </summary>
        private static Func<TraceView, ExpectResult> NoAoOInTurnOf(string key, int round)
            => v =>
            {
                List<int> turns = v.TurnIndicesOf(key, round);
                if (turns.Count == 0)
                    return ExpectResult.Inconclusive(key + " has no turn in round " + round);
                List<TraceEvent> hits = v.Of("aoo").Where(e => turns.Contains(e.Turn)).ToList();
                return hits.Count == 0
                    ? ExpectResult.Pass("no aoo in " + key + "'s round-" + round + " turn (" + v.Of("aoo").Count() + " in all)")
                    : ExpectResult.Fail(hits.Count + " aoo in " + key + "'s round-" + round + " turn", hits.Select(e => e.Seq).ToArray());
            };

        // ── The mummy's despair (MM p.190) ──────────────────────────────────────────────────────────────

        private static ScenarioDef MummyDespairUi()
        {
            return Rules("rules/mummy-despair-sight-ui", "Each controllable fighter that sees the mummy saves against its despair at the start of its own turn, once; a failure paralyzes it with fear (MM p.190)", "MM p.190")
                .MaxRounds(2)
                .Npc("mummy", "mummy", 12, 9, Control.Idle)
                .Tweak("mummy", Sturdy(null))
                .Pc("viewer", ActorSource.Stats(() => RulesScenarios.Fighter("Viewer", 3)), 9, 9, Control.Ui)
                .Tweak("viewer", Sturdy(null))
                .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Far", 3)), 2, 9, Control.Ui)
                .Tweak("far", Sturdy(null))
                .Initiative("viewer", "far", "mummy")
                .Force(20, 1, AuraTriggerRules.SightSaveDiceContext, 1)
                .Force(20, 20, AuraTriggerRules.SightSaveDiceContext, -1)
                .Turn("far", 1, Step.Assert("the sight test", ctx =>
                {
                    Note(ctx, "far.sees", GazeRules.SightTest(ctx.Get("far"), ctx.Get("mummy"), 0).Looking);
                    Note(ctx, "viewer.paralyzed", ctx.Get("viewer").HasCondition(CombatConditionType.Paralyzed));
                    return true;
                }))
                .Expect("The far fighter's turns are Ui turns", Expect.Controller("far", "ui"))
                .Expect("Each fighter saves once, at the start of its first turn, and exactly the one that fails is paralyzed; no turn-start aura (MM p.190)",
                    v => SpecialsScenarios.SightSavedAtEachViewerTurn(v, "Despair", new[] { "viewer", "far" }, CombatConditionType.Paralyzed))
                .Expect("The viewer fails (natural 1) and is paralyzed; the far fighter, 50 ft. away, sees the mummy and saves",
                    Expect.All(SavesBy("viewer", 1, "|failed"), SavesBy("far", 1, "|saved"), Fact("far.sees", "True"), Fact("viewer.paralyzed", "True")))
                .Expect("Immune for 24 hours either way: no save in round 2", Expect.All(SavesBy("viewer", 1, "|Despair|"), SavesBy("far", 1, "|Despair|")))
                .Expect("The mummy makes no save", SavesBy("mummy", 0, null))
                .Build();
        }

        private static ScenarioDef MummyDespairAi()
        {
            return Rules("rules/mummy-despair-sight-ai", "An AI-run fighter and the mummy's own ally save against its despair at the start of their own turns; the fighter that fails is paralyzed and loses its turn (MM p.190)", "MM p.190")
                .MaxRounds(1)
                .Npc("mummy", "mummy", 12, 9, Control.Idle)
                .Tweak("mummy", Sturdy(null))
                .Pc("viewer", ActorSource.Stats(() => RulesScenarios.Fighter("Viewer", 3)), 9, 9, Control.Ai)
                .Tweak("viewer", Sturdy(null))
                .Npc("minion", "goblin_warrior", 15, 9, Control.Idle)
                .Tweak("minion", Sturdy("Minion"))
                .Initiative("viewer", "minion", "mummy")
                .Force(20, 1, AuraTriggerRules.SightSaveDiceContext, 1)
                .Force(20, 20, AuraTriggerRules.SightSaveDiceContext, -1)
                .Expect("The viewer's turn is an AI turn", Expect.Controller("viewer", "ai"))
                .Expect("The viewer and the mummy's ally each save once at the start of their own turn; only the viewer fails and is paralyzed",
                    v => SpecialsScenarios.SightSavedAtEachViewerTurn(v, "Despair", new[] { "viewer", "minion" }, CombatConditionType.Paralyzed))
                .Expect("The viewer fails and the goblin ally saves", Expect.All(SavesBy("viewer", 1, "|failed"), SavesBy("minion", 1, "|saved")))
                .Expect("The paralyzed viewer makes no attack (the turn-skip gate)", NoAttacksBy("viewer"))
                .Expect("The mummy makes no save", SavesBy("mummy", 0, null))
                .Build();
        }

        // ── The krenshar's scare (MM p.163) ─────────────────────────────────────────────────────────────

        private static ScenarioDef KrensharScareAi()
        {
            return Rules("rules/krenshar-scare-standard-action-ai", "The AI-run krenshar scares a foe as a standard action: one living creature of fewer than 6 HD within 130 ft., Will DC 13 or frightened 3 rounds (MM p.163; PHB p.274)", "MM p.163")
                .Covers("CRE-161", "PHB p.274", "MM p.315")
                .MaxRounds(1)
                .Npc("kren", "krenshar", 12, 9, Control.Ai)
                .Tweak("kren", Sturdy(null))
                .Pc("target", ActorSource.Stats(() => RulesScenarios.Fighter("Target", 3)), 10, 9, Control.Idle)
                .Tweak("target", Sturdy(null))
                .Pc("vet", ActorSource.Stats(() => RulesScenarios.Fighter("Veteran", 6)), 10, 11, Control.Idle)
                .Tweak("vet", Sturdy(null))
                .Initiative("kren", "target", "vet")
                .Force(20, 1, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Expect("The krenshar's turn is an AI turn", Expect.Controller("kren", "ai"))
                .Expect("The krenshar uses its scare once (the log line)", LogCount(@"Krenshar uses its Scare!", 1, 1))
                .Expect("The target saves once against the scare, in the krenshar's turn, and fails", SavesBy("target", 1, "|Scare|action|"))
                .Expect("The failed save frightens the target for 3 rounds (the scare spell at caster level 3)", Gained("target", CombatConditionType.Frightened, 3))
                .Expect("The 6 HD veteran is never a subject (PHB p.274: fewer than 6 HD)", Expect.All(SavesBy("vet", 0, null), NeverGained("vet", CombatConditionType.Frightened)))
                // Inside the krenshar's turn only (TST-059): since combat basics step 13 the frightened target runs in its own
                // turn and provokes the krenshar's bite of opportunity from the square it leaves (PHB p.144), not the scare's.
                .Expect("The scare provokes no attack of opportunity (the krenshar's turn)", NoAoOInTurnOf("kren", 1))
                .Expect("The krenshar makes no attack in its turn: its standard action went to the scare", NoAttacksInOwnTurn("kren", 1))
                .Build();
        }

        private static ScenarioDef KrensharScareUi()
        {
            return Rules("rules/krenshar-scare-standard-action-ui", "A controllable creature with the krenshar's scare picks Scare (Std) from the Monster Abilities list: a standard action at one creature; a failure frightens it for 3 rounds (MM p.163)", "MM p.163")
                .Covers("CRE-161", "PHB p.274", "MM p.315")
                .MaxRounds(1)
                .Pc("kren", ActorSource.Stats(() => RulesScenarios.Fighter("Screecher", 3)), 12, 9, Control.Ui)
                .Tweak("kren", WithAura("krenshar"))
                .Npc("foe", "goblin_warrior", 10, 9, Control.Idle)
                .Tweak("foe", Sturdy("Near Goblin"))
                .Initiative("kren", "foe")
                .Force(20, 1, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Turn("kren", 1,
                    Step.Assert("before the scare", ctx => { Note(ctx, "pre.std", ctx.Get("kren").Actions.HasStandardAction); return true; }),
                    Step.SonicAttack("foe"),
                    Step.Assert("after the scare", ctx => { Note(ctx, "post.std", ctx.Get("kren").Actions.HasStandardAction); return true; }))
                .Expect("The screecher's turn is a Ui turn", Expect.Controller("kren", "ui"))
                .Expect("The Monster Abilities scare step is done", Expect.StepStatus("kren", 1, "MonsterAbility", 0, "done"))
                .Expect("The scare took the standard action", Expect.All(Fact("pre.std", "True"), Fact("post.std", "False")))
                .Expect("The goblin saves once and fails", SavesBy("foe", 1, "|Scare|action|"))
                .Expect("The failed save frightens the goblin for 3 rounds", Gained("foe", CombatConditionType.Frightened, 3))
                .Expect("The scare provokes no attack of opportunity", Expect.None("aoo", e => true))
                .Build();
        }

        // ── The shadow mastiff's bay (MM p.222) ─────────────────────────────────────────────────────────

        private static ScenarioDef ShadowMastiffBay()
        {
            return Rules("rules/shadow-mastiff-bay", "The AI-run shadow mastiff bays as a standard action: every creature but evil outsiders within a 300-ft. spread saves or is panicked 2d4 rounds, and is immune for 24 hours whether or not it saves (MM p.222)", "MM p.222")
                .Information(InformationMode.Open) // under fair information the hit points it guesses for its foes weigh less than the true ones of its own side (batch 17 step 20b)
                .Covers("MM p.315")
                .MaxRounds(2)
                .Npc("dog", "shadow_mastiff", 12, 9, Control.Ai)
                .Tweak("dog", Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 2, 2, Control.Idle)
                .Tweak("hero2", Sturdy(null))
                .Npc("pup", "goblin_warrior", 15, 9, Control.Idle)
                .Tweak("pup", Sturdy("Kennel Goblin"))
                .Npc("imp", "imp", 15, 12, Control.Idle)
                .Tweak("imp", Sturdy(null))
                .Initiative("dog", "hero", "hero2", "pup", "imp")
                .Force(20, 1, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Expect("The mastiff's turns are AI turns", Expect.Controller("dog", "ai"))
                .Expect("The mastiff bays in round 1 (the log line)", LogCount(@"Shadow Mastiff uses its Bay!", 1, 2))
                .Expect("Each hero and the mastiff's goblin ally save once in the two rounds (immune either way) and fail",
                    Expect.All(SavesBy("hero", 1, "|Bay|action|"), SavesBy("hero2", 1, "|Bay|action|"), SavesBy("pup", 1, "|Bay|action|")))
                .Expect("Each failure panics (a fear effect)",
                    Expect.All(Gained("hero", CombatConditionType.Panicked), Gained("hero2", CombatConditionType.Panicked), Gained("pup", CombatConditionType.Panicked)))
                .Expect("The imp, an evil outsider, and the mastiff never save (MM p.222)", Expect.All(SavesBy("imp", 0, null), SavesBy("dog", 0, null)))
                // The mastiff's round-1 turn only: in round 2 the mastiff may trip a hero, who provokes as it stands up, and since
                // combat basics step 13 a panicked hero runs in its own turn and provokes the mastiff's bite from the square it
                // leaves (PHB p.144), which is not the bay's (TST-059).
                .Expect("The bay provokes no attack of opportunity (the mastiff's round-1 turn)", NoAoOInTurnOf("dog", 1))
                .Build();
        }

        // ── The cloaker's moan (MM p.36) ────────────────────────────────────────────────────────────────

        private static ScenarioDef CloakerMoanUi()
        {
            return Rules("rules/cloaker-moan-ui", "A controllable creature with the cloaker's moan picks its effects from the Monster Abilities list: unnerve (a 60-ft. spread, no save), stupor (one creature, held), nausea (a 30-ft. cone, prone and nauseated) (MM p.36)", "MM p.36")
                .Covers("MM p.315")
                .MaxRounds(3)
                .Pc("cloak", ActorSource.Stats(() => RulesScenarios.Fighter("Moaner", 5)), 12, 9, Control.Ui)
                .Tweak("cloak", WithAura("cloaker"))
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 3)), 12, 12, Control.Idle)
                .Tweak("ally", Sturdy(null))
                .Npc("foe", "goblin_warrior", 11, 9, Control.Idle)
                .Tweak("foe", Sturdy("Near Goblin"))
                .Npc("foe2", "goblin_warrior", 10, 9, Control.Idle)
                .Tweak("foe2", Sturdy("Second Goblin"))
                .Npc("far", "goblin_warrior", 2, 9, Control.Idle)
                .Tweak("far", Sturdy("Far Goblin"))
                .Initiative("cloak", "foe", "foe2", "far", "ally")
                .Force(20, 1, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Turn("cloak", 1, Step.SonicAttack(null, "unnerve"))
                .Turn("cloak", 2, Step.SonicAttack("foe", "stupor"))
                .Turn("cloak", 3,
                    Step.Assert("before the nausea", ctx => { Note(ctx, "pre3.std", ctx.Get("cloak").Actions.HasStandardAction); return true; }),
                    Step.SonicAttack("foe2", "nausea"),
                    Step.Assert("after the nausea", ctx => { Note(ctx, "post3.std", ctx.Get("cloak").Actions.HasStandardAction); return true; }))
                .Expect("The moaner's turns are Ui turns", Expect.Controller("cloak", "ui"))
                .Expect("The three Monster Abilities moan steps are done",
                    Expect.All(Expect.StepStatus("cloak", 1, "MonsterAbility", 0, "done"), Expect.StepStatus("cloak", 2, "MonsterAbility", 0, "done"),
                        Expect.StepStatus("cloak", 3, "MonsterAbility", 0, "done")))
                .Expect("Unnerve: every creature within 60 ft., the moaner's ally too, is unnerved with no save; the moaner is not",
                    Expect.All(SavesBy("far", 1, "|Moan (unnerve)|action|no save|"), SavesBy("ally", 1, "|Moan (unnerve)|action|no save|"),
                        Gained("far", CombatConditionType.UnnervedByMoan), Gained("ally", CombatConditionType.UnnervedByMoan), SavesBy("cloak", 0, null)))
                .Expect("Stupor: the near goblin fails its Fortitude save and is held (paralyzed, 5 rounds)",
                    Expect.All(SavesBy("foe", 1, "|Moan (stupor)|action|"), Gained("foe", CombatConditionType.Paralyzed, 5)))
                .Expect("Nausea: the second goblin, in the cone, falls prone and is nauseated", Expect.All(SavesBy("foe2", 1, "|Moan (nausea)|action|"),
                    Gained("foe2", CombatConditionType.Prone), Gained("foe2", CombatConditionType.Nauseated)))
                .Expect("The far goblin, outside the 30-ft. cone and spread, makes no other save", SavesBy("far", 1, null))
                .Expect("Each moan took the standard action", Expect.All(Fact("pre3.std", "True"), Fact("post3.std", "False")))
                .Expect("The moan provokes no attack of opportunity", Expect.None("aoo", e => true))
                .Build();
        }

        private static ScenarioDef CloakerMoanAi()
        {
            return Rules("rules/cloaker-moan-ai", "The AI-run cloaker moans as a standard action in round 1, weighing its four effects against its attacks (MM p.36)", "MM p.36")
                .Covers("MM p.315")
                .MaxRounds(1)
                .Npc("cloaker", "cloaker", 12, 9, Control.Ai)
                .Tweak("cloaker", Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 10, 10, Control.Idle)
                .Tweak("hero2", Sturdy(null))
                .Pc("hero3", ActorSource.Stats(() => RulesScenarios.Fighter("Hero3", 3)), 9, 9, Control.Idle)
                .Tweak("hero3", Sturdy(null))
                .Initiative("cloaker", "hero", "hero2", "hero3")
                .Force(20, 20, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Expect("The cloaker's turn is an AI turn", Expect.Controller("cloaker", "ai"))
                .Expect("The cloaker moans once in round 1 (the log line)", LogCount(@"Cloaker uses its Moan \(", 1, 1))
                .Expect("At least one hero is a subject of the moan, its save (or no save) marked in the cloaker's turn",
                    v => v.Specials(SpecialTrace.AuraSave).Count(r => (r.Detail ?? "").Contains("|Moan (") && (r.By ?? "").StartsWith("hero", StringComparison.Ordinal)) > 0
                        ? ExpectResult.Pass(string.Join(" / ", v.Specials(SpecialTrace.AuraSave).Select(r => r.By + ":" + r.Detail)))
                        : ExpectResult.Fail("no moan save by a hero"))
                .Expect("The moan provokes no attack of opportunity", Expect.None("aoo", e => true))
                .Expect("The cloaker makes no attack: its standard action went to the moan", NoAttacksBy("cloaker"))
                .Build();
        }

        /// <summary>The cloaker made an attack roll or an engulf attempt (MM p.36; no attack event, its log line) in <paramref name="round"/>.</summary>
        private static Func<TraceView, ExpectResult> CloakerAttacksIn(int round)
            => v =>
            {
                int attacks = v.Attacks("cloaker").Count(e => e.Round == round);
                int engulfs = v.Log(@"Cloaker attempts to engulf ").Count(e => e.Round == round);
                string detail = attacks + " attack(s), " + engulfs + " engulf attempt(s) in round " + round;
                return attacks + engulfs > 0 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
            };

        private static ScenarioDef CloakerMoanThenAttackAi()
        {
            return Rules("rules/cloaker-moan-then-attack-ai", "The AI-run cloaker holds a lone hero with its stupor moan, then attacks the held hero instead of moaning at it again (MM p.36)", "MM p.36")
                .MaxRounds(2)
                .Npc("cloaker", "cloaker", 12, 9, Control.Ai)
                .Tweak("cloaker", Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Initiative("cloaker", "hero")
                .Force(20, 1, AuraTriggerRules.ActionSaveDiceContext, -1)
                .Expect("The cloaker's turns are AI turns", Expect.Controller("cloaker", "ai"))
                .Expect("Round 1: the stupor holds the hero for 5 rounds", Expect.All(SavesBy("hero", 1, "|Moan (stupor)|action|"), Gained("hero", CombatConditionType.Paralyzed, 5)))
                .Expect("One moan in the two rounds", LogCount(@"Cloaker uses its Moan \(", 1, 1))
                .Expect("Round 2: the cloaker attacks or engulfs the held hero", CloakerAttacksIn(2))
                .Build();
        }

        private static ScenarioDef CloakerSilencedAi()
        {
            return Rules("rules/cloaker-silenced-ai", "An AI-run cloaker with a Silence centred on it makes no moan and attacks instead (PHB p.279)", "PHB p.279")
                .Covers("MM p.315")
                .MaxRounds(1)
                .Npc("cloaker", "cloaker", 11, 9, Control.Ai)
                .Tweak("cloaker", c => { Sturdy(null)(c); c.Stats.SilenceActive = true; c.Stats.SilenceRoundsRemaining = 50; })
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Initiative("cloaker", "hero")
                .Expect("The cloaker's turn is an AI turn", Expect.Controller("cloaker", "ai"))
                .Expect("No moan and no save", Expect.All(LogCount(@"Cloaker uses its Moan \(", 0, 0), SavesBy("hero", 0, null)))
                .Expect("The cloaker attacks or engulfs the hero", CloakerAttacksIn(1))
                .Build();
        }

        // ── The allip's babble (MM p.10) ────────────────────────────────────────────────────────────────

        private static ScenarioDef AllipBabble()
        {
            return Rules("rules/allip-babble", "The allip's babble at its turn start: every creature within 60 ft., its ally included, saves or is fascinated 2d4 rounds (MM p.10)", "MM p.10")
                .MaxRounds(1)
                .Npc("allip", "allip", 12, 9, Control.Ai)
                .Tweak("allip", Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 2, 2, Control.Idle)
                .Tweak("hero2", Sturdy(null))
                .Npc("gob", "goblin_warrior", 15, 9, Control.Idle)
                .Tweak("gob", Sturdy("Haunted Goblin"))
                .Initiative("allip", "hero", "hero2", "gob")
                .Force(20, 1, GameManager.AuraSaveDiceContext, -1)
                .Expect("The allip's turn is an AI turn", Expect.Controller("allip", "ai"))
                .Expect("The hero 10 ft. away and the allip's goblin ally save at the allip's turn start and fail; the hero about 70 ft. away is out of range",
                    Expect.All(SavesBy("hero", 1, "|Babble|turn start|"), SavesBy("gob", 1, "|Babble|turn start|"), SavesBy("hero2", 0, null), SavesBy("allip", 0, null)))
                .Expect("Each failure fascinates for 2d4 rounds", v =>
                {
                    List<TraceEvent> added = v.Conds(null, CombatConditionType.Fascinated).Where(e => e.Bool("added")).ToList();
                    bool inRange = added.Count == 2 && added.All(e => e.Int("rounds", -1) >= 2 && e.Int("rounds", -1) <= 8);
                    string detail = string.Join(", ", added.Select(e => e.Str("actor") + " " + e.Int("rounds", -1)));
                    return inRange ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }
    }
}
#endif
