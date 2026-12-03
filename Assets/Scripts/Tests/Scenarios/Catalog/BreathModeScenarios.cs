#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 10 (docs/designs/mm_specials_batch16.md R4-R6; CRE-077, CRE-282, CRE-017's breath half, AI-008's data
    /// half, CRE-074's stream half): breath modes and failed-save effects, played through the PC's Monster Abilities button
    /// (one entry per mode, the catalog's breath executor and the one breath core every controller runs).
    /// <list type="bullet">
    /// <item>rules/breath-gorgon-petrifies-ui: a controllable creature with the gorgon's breath (MM p.138) turns the foe that
    /// fails its Fortitude save to stone; the foe that saves is untouched; a skeleton (no Constitution score) is immune to
    /// an effect that needs a Fortitude save (MM p.312).</item>
    /// <item>rules/breath-brass-sleep-gas-ui: a controllable creature with the brass wyrmling's two breaths (MM p.80) picks
    /// its sleep gas (breath mode 1, a 15-ft. cone for a Tiny dragon, MM p.69) from the list: the foe that fails its Will
    /// save falls asleep, a skeleton is immune to sleep (MM p.317), and the shared recharge (MM p.69; its d4 forced to 2)
    /// refuses the fire line (mode 0) in round 2 with a fresh standard action and offers it again in round 3.</item>
    /// <item>rules/breath-mephit-summoned-ui: a summoned ice mephit (MM p.183) is controllable and
    /// breathes through the same list: the living foe that fails its Reflex save takes the cold and the torment (-4 AC, -2
    /// on attack rolls for 3 rounds); a foe immune to cold takes neither (delegated RAW reading 2026-12-02: "otherwise
    /// protected" is protection from the breath's energy).</item>
    /// <item>rules/breath-digester-stream-ui and its Scripted twin rules/breath-digester-stream-scripted (the NPC turn path,
    /// RunAIAction with ActionContext.BreathMode 1): the digester's acid stream (MM p.59, breath mode 1) is refused at a foe
    /// 10 ft. away and strikes the adjacent foe alone for 8d8 acid (forced to 64; the save failed), leaving the foe beside
    /// it untouched (batch 16 step 10 review).</item>
    /// </list>
    /// Every foe's saves are tweaked by -30 (or +30) and the breath saves forced to 10, so no natural 20 or 1 decides them.
    /// </summary>
    public static class BreathModeScenarios
    {
        private const string NotePrefix = "b16s10 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("breath-gorgon-petrifies-ui", GorgonPetrifiesUi);
            yield return S("breath-brass-sleep-gas-ui", BrassSleepGasUi);
            yield return S("breath-mephit-summoned-ui", MephitSummonedUi);
            yield return S("breath-digester-stream-ui", DigesterStreamUi);
            yield return S("breath-digester-stream-scripted", DigesterStreamScripted);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("BreathModeScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static Action<CharacterController> Sturdy(string name, int saveTweak)
            => c =>
            {
                c.Stats.AdjustMaxHP(300);
                c.Stats.CurrentHP += 300;
                if (name != null)
                    c.Stats.CharacterName = name;
                if (saveTweak != 0)
                    c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, saveTweak, "scenario save tweak");
            };

        /// <summary>A party-slot fighter (the harness gives Ui control to party slots) given every breath mode of <paramref name="npcId"/> (ConfigureBreathModes clones them).</summary>
        private static Action<CharacterController> WithBreathModesOf(string npcId, string name)
            => c =>
            {
                Sturdy(name, 0)(c);
                NPCDefinition def = NPCDatabase.Get(npcId);
                c.ConfigureBreathModes(def != null ? def.BreathModes : null);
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

        /// <summary>The job holds <paramref name="count"/> special marks of <paramref name="kind"/> (SpecialTrace.Mark, outside the hash).</summary>
        private static Func<TraceView, ExpectResult> Marks(string kind, int count)
            => v =>
            {
                int n = v.Specials(kind).Count;
                return n == count ? ExpectResult.Pass(n + " " + kind + " mark(s)") : ExpectResult.Fail(n + " " + kind + " mark(s), expected " + count);
            };

        // ── The gorgon ─────────────────────────────────────────────────────────────────────────────────────────

        private static ScenarioDef GorgonPetrifiesUi()
        {
            return Rules("rules/breath-gorgon-petrifies-ui", "A controllable creature with the gorgon's breath turns the foe that fails its Fortitude save to stone (MM p.138; CRE-077)")
                .Covers("CRE-077", "MM p.138", "MM p.306", "MM p.312", "batch 16 step 10", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("gorgon", ActorSource.Stats(() => RulesScenarios.Fighter("Gorgon", 5)), 12, 10, Control.Ui)
                .Tweak("gorgon", WithBreathModesOf("gorgon", null))
                .Npc("dFail", "target_dummy", 10, 10, Control.Idle)
                .Tweak("dFail", Sturdy("Dummy Fails", -30))
                .Npc("dSave", "target_dummy", 10, 11, Control.Idle)
                .Tweak("dSave", Sturdy("Dummy Saves", 30))
                .Npc("skel", "skeleton_human_warrior", 9, 10, Control.Idle)
                .Tweak("skel", Sturdy("Skeleton", -30))
                .Initiative("gorgon", "dFail", "dSave", "skel")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Turn("gorgon", 1,
                    Step.Assert("before the breath", ctx =>
                    {
                        CharacterController g = ctx.Get("gorgon");
                        Note(ctx, "pre.modes", g.BreathModeCount);
                        Note(ctx, "pre.ready", g.IsBreathWeaponReady);
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "dFail"),
                    Step.Assert("after the breath", ctx =>
                    {
                        Note(ctx, "post.failPetrified", ctx.Get("dFail").HasCondition(CombatConditionType.Petrified));
                        Note(ctx, "post.savePetrified", ctx.Get("dSave").HasCondition(CombatConditionType.Petrified));
                        Note(ctx, "post.skelPetrified", ctx.Get("skel").HasCondition(CombatConditionType.Petrified));
                        Note(ctx, "post.uses", ctx.Get("gorgon").BreathWeaponUsesToday);
                        Note(ctx, "post.ready", ctx.Get("gorgon").IsBreathWeaponReady);
                        return true;
                    }))
                .Expect("The gorgon's turn is a Ui turn", Expect.Controller("gorgon", "ui"))
                .Expect("Before, one breath mode, ready", Expect.All(Fact("pre.modes", "1"), Fact("pre.ready", "True")))
                .Expect("The Monster Abilities breath step is done", Expect.StepStatus("gorgon", 1, "MonsterAbility", 0, "done"))
                .Expect("The gorgon breathes its petrifying breath once (no damage line)",
                    Expect.All(LogCount(@"Gorgon unleashes a 60-ft cone of petrifying breath", 1), LogCount(@"Damage: 0d0", 0)))
                .Expect("The foe that fails its Fortitude save is turned to stone; the one that saves is not (MM p.138)",
                    Expect.All(Fact("post.failPetrified", "True"), Fact("post.savePetrified", "False")))
                .Expect("The skeleton has no Constitution score: immune to an effect that requires a Fortitude save (MM p.312)",
                    Expect.All(Fact("post.skelPetrified", "False"), LogCount(@"Skeleton is unaffected by the petrification: no Constitution score", 1)))
                .Expect("The breath spent a use of its five a day and started the recharge (MM p.138)", Expect.All(Fact("post.uses", "1"), Fact("post.ready", "False")))
                .Expect("One breath mark and one breath-effect mark", Expect.All(Marks(SpecialTrace.Breath, 1), Marks(SpecialTrace.BreathEffect, 1)))
                .Build();
        }

        // ── The brass wyrmling's sleep gas ─────────────────────────────────────────────────────────────────────

        private static ScenarioDef BrassSleepGasUi()
        {
            return Rules("rules/breath-brass-sleep-gas-ui", "A controllable creature with the brass wyrmling's breaths picks its sleep gas: the foe that fails its Will save falls asleep, and the shared recharge leaves no breath (MM p.69, p.80; CRE-282, AI-008)")
                .Covers("CRE-282", "AI-008", "MM p.69", "MM p.80", "MM p.317", "batch 16 step 10", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("brass", ActorSource.Stats(() => RulesScenarios.Fighter("Brass Wyrmling", 5)), 12, 10, Control.Ui)
                .Tweak("brass", WithBreathModesOf("dragon_brass_wyrmling", null))
                .Npc("dFail", "target_dummy", 11, 10, Control.Idle)
                .Tweak("dFail", Sturdy("Dummy Fails", -30))
                .Npc("dSave", "target_dummy", 11, 11, Control.Idle)
                .Tweak("dSave", Sturdy("Dummy Saves", 30))
                .Npc("skel", "skeleton_human_warrior", 10, 10, Control.Idle)
                .Tweak("skel", Sturdy("Skeleton", -30))
                .Initiative("brass", "dFail", "dSave", "skel")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Force(4, 2, "breath weapon recharge", 1)
                .Turn("brass", 1,
                    Step.Assert("before the breath", ctx =>
                    {
                        CharacterController b = ctx.Get("brass");
                        BreathWeaponDefinition gas = b.GetBreathMode(1);
                        Note(ctx, "pre.modes", b.BreathModeCount);
                        Note(ctx, "pre.gas", gas == null ? "none" : gas.Shape + "|" + gas.RangeFeet + "|" + gas.SaveType + "|" + (gas.SaveDC == b.GetBreathMode(0).SaveDC));
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "dFail", 1),
                    Step.Assert("after the gas", ctx =>
                    {
                        Note(ctx, "post.failAsleep", ctx.Get("dFail").HasCondition(CombatConditionType.Asleep));
                        Note(ctx, "post.saveAsleep", ctx.Get("dSave").HasCondition(CombatConditionType.Asleep));
                        Note(ctx, "post.skelAsleep", ctx.Get("skel").HasCondition(CombatConditionType.Asleep));
                        Note(ctx, "post.ready", ctx.Get("brass").IsBreathWeaponReady);
                        return true;
                    }))
                .Turn("brass", 2,
                    Step.Assert("round 2, before the fire line", ctx =>
                    {
                        CharacterController b = ctx.Get("brass");
                        Note(ctx, "r2.std", b.Actions != null && b.Actions.HasStandardAction);
                        Note(ctx, "r2.ready", b.IsBreathWeaponReady);
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "dSave", 0))
                .Turn("brass", 3,
                    Step.Assert("round 3, before the fire line", ctx =>
                    {
                        Note(ctx, "r3.ready", ctx.Get("brass").IsBreathWeaponReady);
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "dSave", 0))
                .Expect("The wyrmling's turn is a Ui turn", Expect.Controller("brass", "ui"))
                .Expect("Two breath modes; the gas is a 15-ft. cone (Tiny, MM p.69), Will, at the breath's DC (MM p.69, p.80)",
                    Expect.All(Fact("pre.modes", "2"), Fact("pre.gas", "Cone|15|Will|True")))
                .Expect("The sleep gas step is done", Expect.StepStatus("brass", 1, "MonsterAbility", 0, "done"))
                .Expect("The wyrmling breathes its sleep gas once (no damage line)",
                    Expect.All(LogCount(@"Brass Wyrmling unleashes a 15-ft cone of sleep gas", 1), LogCount(@"Damage: 0d0", 0)))
                .Expect("The foe that fails its Will save falls asleep; the one that saves does not (MM p.80)",
                    Expect.All(Fact("post.failAsleep", "True"), Fact("post.saveAsleep", "False")))
                .Expect("The skeleton is immune to sleep effects (MM p.317)",
                    Expect.All(Fact("post.skelAsleep", "False"), LogCount(@"Skeleton is unaffected by the sleep gas", 1)))
                .Expect("The gas started the recharge both breaths share (MM p.69; d4 forced to 2): in round 2, with a fresh standard action, the fire line is refused",
                    Expect.All(Fact("post.ready", "False"), Fact("r2.std", "True"), Fact("r2.ready", "False"), Expect.StepStatus("brass", 2, "MonsterAbility", 0, "refused")))
                .Expect("The shared recharge ran out: in round 3 the fire line is offered and breathed",
                    Expect.All(Fact("r3.ready", "True"), Expect.StepStatus("brass", 3, "MonsterAbility", 0, "done"), LogCount(@"Brass Wyrmling unleashes a \d+-ft line of Fire", 1)))
                .Expect("Two breath marks (the gas, the fire line) and one breath-effect mark", Expect.All(Marks(SpecialTrace.Breath, 2), Marks(SpecialTrace.BreathEffect, 1)))
                .Build();
        }

        // ── A summoned ice mephit ──────────────────────────────────────────────────────────────────────────────

        private static ScenarioDef MephitSummonedUi()
        {
            return Rules("rules/breath-mephit-summoned-ui", "A summoned ice mephit breathes through the Monster Abilities list: cold and the torment on a living foe that fails, nothing on a foe immune to cold (MM p.183; CRE-017)")
                .Covers("CRE-017", "MM p.183", "batch 16 step 10", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("summoner", ActorSource.Stats(() => RulesScenarios.Fighter("Summoner", 5)), 3, 3, Control.Ui)
                .Tweak("summoner", Sturdy(null, 0))
                .Adopted("mephit", Control.Ui, CharacterTeam.Player)
                .Npc("dFail", "target_dummy", 8, 10, Control.Idle)
                .Tweak("dFail", Sturdy("Dummy Fails", -30))
                .Npc("dCold", "target_dummy", 8, 11, Control.Idle)
                .Tweak("dCold", c => { Sturdy("Dummy Cold", -30)(c); c.Stats.AddDamageImmunity(DamageType.Cold); })
                .Initiative("summoner", "dFail", "dCold")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Force(4, 4, "Breath weapon damage", -1)
                .Turn("summoner", 1, Step.Assert("The summoner's ice mephit appears beside the dummies", ctx =>
                {
                    var option = new SummonMonsterOption { DisplayName = "Ice Mephit", NpcDefinitionId = "ice_mephit" };
                    CharacterController m = ctx.Gm.Harness_SummonIntoFight(ctx.Get("summoner"), new Vector2Int(9, 10), option, 10);
                    bool adopted = m != null && ctx.Adopt("mephit", m);
                    Note(ctx, "summoned", m != null ? m.IsControllable + "|" + m.BreathModeCount + "|" + adopted : "none");
                    if (m != null)
                    {
                        Note(ctx, "pre.failHp", ctx.Get("dFail").Stats.CurrentHP);
                        Note(ctx, "pre.coldHp", ctx.Get("dCold").Stats.CurrentHP);
                    }
                    return adopted;
                }))
                .Turn("mephit", 1,
                    Step.MonsterAbility(ActionIds.BreathWeapon, "dFail"),
                    Step.Assert("after the breath", ctx =>
                    {
                        Note(ctx, "post.failTormented", ctx.Get("dFail").HasCondition(CombatConditionType.Tormented));
                        Note(ctx, "post.coldTormented", ctx.Get("dCold").HasCondition(CombatConditionType.Tormented));
                        Note(ctx, "post.failHp", ctx.Get("dFail").Stats.CurrentHP);
                        Note(ctx, "post.coldHp", ctx.Get("dCold").Stats.CurrentHP);
                        return true;
                    }))
                .Expect("The summon steps ran", Expect.AssertsPass())
                .Expect("The summoned mephit is controllable, with its one breath", Fact("summoned", "True|1|True"))
                .Expect("The mephit's turn is a Ui turn", Expect.Controller("mephit", "ui"))
                .Expect("The Monster Abilities breath step is done", Expect.StepStatus("mephit", 1, "MonsterAbility", 0, "done"))
                .Expect("The mephit breathes a 10-ft. cone of cold once (MM p.183)", LogCount(@"unleashes a 10-ft cone of Cold", 1))
                .Expect("The living foe that fails takes the cold (1d4 forced to 4) and the torment (MM p.183)", v =>
                {
                    ExpectResult t = Fact("post.failTormented", "True")(v);
                    if (!t.IsPass) return t;
                    return LogCount(@"Dummy Fails is tormented: -4 AC and -2 on attack rolls for 3 round", 1)(v);
                })
                .Expect("The foe immune to cold takes no damage and is spared the torment (delegated RAW reading 2026-12-02)",
                    Expect.All(Fact("post.coldTormented", "False"), LogCount(@"Dummy Cold is unaffected by the torment: protected from the breath's cold", 1)))
                .Expect("One breath mark and one breath-effect mark", Expect.All(Marks(SpecialTrace.Breath, 1), Marks(SpecialTrace.BreathEffect, 1)))
                .Build();
        }

        // ── The digester's acid stream ─────────────────────────────────────────────────────────────────────────

        /// <summary>The note of <paramref name="actor"/>'s <paramref name="nth"/> step in <paramref name="round"/> whose label starts with <paramref name="stepPrefix"/> contains <paramref name="text"/>.</summary>
        private static Func<TraceView, ExpectResult> StepNoteContains(string actor, int round, string stepPrefix, int nth, string text)
            => v =>
            {
                List<TraceEvent> steps = v.Steps(actor, stepPrefix, round);
                if (steps.Count <= nth)
                    return ExpectResult.Fail(actor + " has " + steps.Count + " '" + stepPrefix + "' steps in round " + round);
                string note = steps[nth].Str("note") ?? "";
                return note.Contains(text) ? ExpectResult.Pass(note, steps[nth].Seq) : ExpectResult.Fail("note '" + note + "', expected '" + text + "'", steps[nth].Seq);
            };

        /// <summary>Notes the hit points each of <paramref name="keys"/> lost since <paramref name="before"/> recorded them.</summary>
        private static void NoteLost(ScenarioContext ctx, Dictionary<string, int> before, params string[] keys)
        {
            foreach (string k in keys)
                Note(ctx, "lost." + k, before.TryGetValue(k, out int hp) ? hp - ctx.Get(k).Stats.CurrentHP : -1);
        }

        private static Step RecordHp(Dictionary<string, int> before)
            => Step.Assert("before the stream", ctx =>
            {
                before.Clear();
                foreach (string k in new[] { "near", "beside", "far" })
                    before[k] = ctx.Get(k).Stats.CurrentHP;
                Note(ctx, "pre.modes", ctx.Get("dig").BreathModeCount);
                return true;
            });

        private static Step NoteAfterStream(Dictionary<string, int> before)
            => Step.Assert("after the stream", ctx =>
            {
                NoteLost(ctx, before, "near", "beside", "far");
                Note(ctx, "post.ready", ctx.Get("dig").IsBreathWeaponReady);
                return true;
            });

        /// <summary>The expectations both digester scenarios share, after the far step's own.</summary>
        private static ScenarioBuilder StreamExpectations(ScenarioBuilder b)
            => b.Expect("Two acid spray modes (MM p.59)", Fact("pre.modes", "2"))
                .Expect("The stream at the adjacent foe is done", Expect.StepStatus("dig", 1, "MonsterAbility", 1, "done"))
                .Expect("One 5-ft stream of acid at one creature",
                    Expect.All(LogCount(@"Digester unleashes a 5-ft stream of Acid", 1), LogCount(@"Targets: 1 creature\(s\) in 1 squares", 1)))
                .Expect("The adjacent foe that failed its save takes the full 8d8 (forced to 64); the foe beside it and the far foe take none",
                    Expect.All(Fact("lost.near", "64"), Fact("lost.beside", "0"), Fact("lost.far", "0")))
                .Expect("The stream started the shared recharge", Fact("post.ready", "False"))
                .Expect("One breath mark, no breath-effect mark", Expect.All(Marks(SpecialTrace.Breath, 1), Marks(SpecialTrace.BreathEffect, 0)));

        private static ScenarioDef DigesterStreamUi()
        {
            var before = new Dictionary<string, int>();
            ScenarioBuilder b = Rules("rules/breath-digester-stream-ui", "A controllable creature with the digester's acid spray picks its stream: not offered at 10 ft., 8d8 acid on the adjacent foe alone (MM p.59; CRE-074)")
                .Covers("CRE-074", "MM p.59", "PHB p.176", "batch 16 step 10", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("dig", ActorSource.Stats(() => RulesScenarios.Fighter("Digester", 5)), 12, 10, Control.Ui)
                .Tweak("dig", WithBreathModesOf("digester", null))
                .Npc("near", "target_dummy", 11, 10, Control.Idle)
                .Tweak("near", Sturdy("Dummy Near", -30))
                .Npc("beside", "target_dummy", 11, 11, Control.Idle)
                .Tweak("beside", Sturdy("Dummy Beside", -30))
                .Npc("far", "target_dummy", 10, 10, Control.Idle)
                .Tweak("far", Sturdy("Dummy Far", -30))
                .Initiative("dig", "near", "beside", "far")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Force(8, 8, "Breath weapon damage", -1)
                .Turn("dig", 1,
                    RecordHp(before),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "far", 1),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "near", 1),
                    NoteAfterStream(before))
                .Expect("The digester's turn is a Ui turn", Expect.Controller("dig", "ui"))
                .Expect("The stream is not offered at the foe 10 ft. away (MM p.59: within 5 ft.)",
                    Expect.All(Expect.StepStatus("dig", 1, "MonsterAbility", 0, "refused"), StepNoteContains("dig", 1, "MonsterAbility", 0, "did not offer Dummy Far")));
            return StreamExpectations(b).Build();
        }

        private static ScenarioDef DigesterStreamScripted()
        {
            var before = new Dictionary<string, int>();
            ScenarioBuilder b = Rules("rules/breath-digester-stream-scripted", "A Scripted digester's acid stream on the NPC turn path: refused at 10 ft., 8d8 acid on the adjacent foe alone (MM p.59; CRE-074)")
                .Covers("CRE-074", "MM p.59", "PHB p.176", "batch 16 step 10", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("dig", "digester", 12, 10, Control.Scripted)
                .Tweak("dig", Sturdy("Digester", 0))
                .Pc("near", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Near", 5)), 11, 10, Control.Idle)
                .Tweak("near", Sturdy(null, -30))
                .Pc("beside", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Beside", 5)), 11, 11, Control.Idle)
                .Tweak("beside", Sturdy(null, -30))
                .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Far", 5)), 10, 10, Control.Idle)
                .Tweak("far", Sturdy(null, -30))
                .Initiative("dig", "near", "beside", "far")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Force(8, 8, "Breath weapon damage", -1)
                .Turn("dig", 1,
                    RecordHp(before),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "far", 1),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "near", 1),
                    NoteAfterStream(before))
                .Expect("The digester's turn is a Scripted turn", Expect.Controller("dig", "scripted"))
                .Expect("The stream at the foe 10 ft. away is refused by the executor with the stream's reason (MM p.59: within 5 ft.)",
                    Expect.All(Expect.StepStatus("dig", 1, "MonsterAbility", 0, "refused"), StepNoteContains("dig", 1, "MonsterAbility", 0, "no stream of the breath reaches Hero Far")));
            return StreamExpectations(b).Build();
        }
    }
}
#endif
