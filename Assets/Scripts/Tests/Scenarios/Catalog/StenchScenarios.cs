#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 14 (docs/designs/mm_specials_batch16.md R8, DR6; CRE-031): the stench (MM p.119, p.247;
    /// StenchRules.SaveAtBearerTurnStart, run from GameManager.BeginActingTurn before the IsControllable fork, so an AI-run
    /// bearer and a controllable one fire it alike) and the grapple blood drain (MM p.251, p.253; BloodDrainRules.ApplyOnPin
    /// from the shared Pin Opponent resolution, for every pinner, PC or NPC).
    /// <list type="bullet">
    /// <item>rules/stench-ghast-sickens-ai: at the start of an AI-run ghast's turn the living creatures within 10 ft. save
    /// (forced natural 1s) and are sickened for 1d6+4 minutes (the d6 forced to 3: 70 rounds), its living goblin ally too;
    /// a fighter immune to poison, its ghoul ally (undead) and a fighter 40 ft. away make no save; in round 2 the sickened
    /// make no new save.</item>
    /// <item>rules/stench-ghast-sickens-ui: a controllable fighter with the ghast's stench: at the start of its Ui turn the
    /// goblin beside it and its own ally 10 ft. away save and are sickened; a goblin 35 ft. away does not save.</item>
    /// <item>rules/stench-immune-after-save: a fighter between two idle ghasts saves against each one's stench in round 1
    /// (forced natural 20s) and against neither in round 2 (24 hours of immunity to each, MM p.119).</item>
    /// <item>rules/stench-troglodyte-own-kind: two idle troglodytes: neither saves against the other's stench (MM p.247);
    /// a fighter 30 ft. from the first saves once (forced natural 1) and is sickened for 10 rounds; a fighter 35 ft. away
    /// makes no save; the troglodytes' goblin ally saves against each in round 1 and, sickened by both, against neither
    /// in round 2 (the still-sickened test is per bearer, though the second failure relabelled the condition).</item>
    /// <item>rules/blood-drain-pin-ui, -spawn and -ai: the vampire spawn's blood drain (1d4 Constitution drain, forced to
    /// 3, and 5 temporary hit points that do not stack) fires when a controllable drinker pins an orc and again when it
    /// keeps the pin a round (PHB p.156 renewal), when a controllable vampire spawn (its own MM data) pins an orc, and when
    /// a scripted vampire spawn pins and keeps the pin through the AI grapple turn's executor (RunGrappleActionForAI).</item>
    /// </list>
    /// </summary>
    public static class StenchScenarios
    {
        private const string NotePrefix = "b16s14 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("stench-ghast-sickens-ai", GhastSickensAi);
            yield return S("stench-ghast-sickens-ui", GhastSickensUi);
            yield return S("stench-immune-after-save", ImmuneAfterSave);
            yield return S("stench-troglodyte-own-kind", TroglodyteOwnKind);
            yield return S("blood-drain-pin-ui", BloodDrainPinUi);
            yield return S("blood-drain-pin-spawn", BloodDrainPinSpawn);
            yield return S("blood-drain-pin-ai", BloodDrainPinAi);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("StenchScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title, string page)
            => Scenario.Define(id, title).Tags("rules").Covers("CRE-031", page, "batch 16 step 14", "PC_NPC_PARITY");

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

        /// <summary><paramref name="key"/> has <paramref name="count"/> stench save marks (in <paramref name="round"/> when given), each detail containing <paramref name="detailContains"/> when given.</summary>
        private static Func<TraceView, ExpectResult> Saves(string key, int count, int round = 0, string detailContains = null)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.StenchSave, key).Where(r => round == 0 || r.Round == round).ToList();
                string where = round == 0 ? "" : " in round " + round;
                if (marks.Count != count)
                    return ExpectResult.Fail(key + ": " + marks.Count + " stench save(s)" + where + ", expected " + count
                        + (marks.Count > 0 ? " (first: " + marks[0].Detail + ")" : ""), marks.Count > 0 ? marks[0].AfterSeq : 0);
                ScenarioTrace.SpecialRecord bad = marks.FirstOrDefault(r => detailContains != null && (r.Detail ?? "").IndexOf(detailContains, StringComparison.Ordinal) < 0);
                if (bad.Kind != null)
                    return ExpectResult.Fail(key + ": the mark '" + bad.Detail + "' lacks '" + detailContains + "'", bad.AfterSeq);
                return ExpectResult.Pass(key + ": " + marks.Count + " stench save(s)" + where + (marks.Count > 0 ? " (" + marks[0].Detail + ")" : ""));
            };

        /// <summary><paramref name="key"/> gained Sickened, the first time for <paramref name="rounds"/> rounds (0: any), or never when <paramref name="sick"/> is false.</summary>
        private static Func<TraceView, ExpectResult> Sickened(string key, bool sick, int rounds = 0)
            => v =>
            {
                TraceEvent first = v.Conds(key, CombatConditionType.Sickened).FirstOrDefault(e => e.Bool("added"));
                if (!sick)
                    return first == null ? ExpectResult.Pass(key + " never sickened") : ExpectResult.Fail(key + " sickened", first.Seq);
                if (first == null)
                    return ExpectResult.Fail(key + " never sickened");
                int got = first.Int("rounds");
                return rounds == 0 || got == rounds ? ExpectResult.Pass(key + " sickened for " + got + " rounds", first.Seq)
                    : ExpectResult.Fail(key + " sickened for " + got + " rounds, expected " + rounds, first.Seq);
            };

        private static Func<TraceView, ExpectResult> LogCount(string regex, int count)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == count ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) matching " + regex + ", expected " + count);
            };

        private static CharacterStats Fighter(string name) => RulesScenarios.Fighter(name, 3);

        // ── The ghast's stench ────────────────────────────────────────────────────────────────────────────────

        private static ScenarioDef GhastSickensAi()
        {
            return Rules("rules/stench-ghast-sickens-ai", "At the start of an AI-run ghast's turn the living creatures within 10 ft. save against its stench or are sickened for 1d6+4 minutes (MM p.119)", "MM p.119")
                .MaxRounds(2)
                .Npc("ghast", "ghast", 12, 9, Control.Ai)
                .Tweak("ghast", Sturdy(null))
                .Npc("gob", "goblin_warrior", 13, 8, Control.Idle)
                .Tweak("gob", Sturdy("Goblin Ally"))
                .Npc("ghoul", "ghoul", 13, 10, Control.Idle)
                .Tweak("ghoul", Sturdy("Ghoul Ally"))
                .Pc("near", ActorSource.Stats(() => Fighter("Near")), 11, 9, Control.Idle)
                .Tweak("near", Sturdy(null))
                .Pc("mid", ActorSource.Stats(() => Fighter("Mid")), 10, 9, Control.Idle)
                .Tweak("mid", Sturdy(null))
                .Pc("proof", ActorSource.Stats(() => Fighter("Proof")), 12, 10, Control.Idle)
                .Tweak("proof", c => { Sturdy(null)(c); c.Stats.Immunities = new CreatureImmunities { immuneToPoison = true }; })
                .Pc("far", ActorSource.Stats(() => Fighter("Far")), 4, 9, Control.Idle)
                .Tweak("far", Sturdy(null))
                .Initiative("near", "mid", "proof", "far", "gob", "ghoul", "ghast")
                .Force(20, 1, StenchRules.SaveDiceContext, -1)
                .Force(6, 3, StenchRules.DurationDiceContext, -1)
                .Expect("The ghast's turns are AI turns", Expect.Controller("ghast", "ai"))
                .Expect("Every stench save falls in the ghast's turn; the creatures that fail are exactly the sickened ones",
                    v => SpecialsScenarios.StenchSavedAtBearerTurns(v, "Stench", new[] { "near", "mid", "proof", "far", "gob" }, "near", new[] { "ghast" }))
                .Expect("The two fighters within 10 ft. save once, in round 1, and fail (forced natural 1s)",
                    Expect.All(Saves("near", 1, 0, "|opponent|"), Saves("mid", 1, 0, "|opponent|"), Saves("near", 1, 1, "|failed"), Saves("mid", 1, 1, "|failed")))
                .Expect("They are sickened for 7 minutes (1d6+4, the d6 forced to 3): 70 rounds", Expect.All(Sickened("near", true, 70), Sickened("mid", true, 70)))
                .Expect("The ghast's living goblin ally saves too and is sickened (MM p.119: living creatures)",
                    Expect.All(Saves("gob", 1, 1, "|ally|"), Sickened("gob", true)))
                .Expect("A fighter immune to poison, the ghoul ally (undead) and the ghast itself make no save",
                    Expect.All(Saves("proof", 0), Saves("ghoul", 0), Saves("ghast", 0), Sickened("proof", false), Sickened("ghoul", false)))
                .Expect("The fighter 40 ft. away makes no save in round 1", Saves("far", 0, 1))
                .Expect("In round 2 the sickened creatures make no new save", Expect.All(Saves("near", 0, 2), Saves("mid", 0, 2), Saves("gob", 0, 2)))
                .Build();
        }

        private static ScenarioDef GhastSickensUi()
        {
            return Rules("rules/stench-ghast-sickens-ui", "A controllable creature with the ghast's stench: at the start of its Ui turn the living creatures within 10 ft., its ally included, save or are sickened (MM p.119)", "MM p.119")
                .MaxRounds(1)
                .Pc("bearer", ActorSource.Stats(() => Fighter("Bearer")), 12, 9, Control.Ui)
                .Tweak("bearer", c =>
                {
                    Sturdy(null)(c);
                    RulesScenarios.StripOffHand(c);
                    c.ConfigureStench(NPCDatabase.Get("ghast")?.Stench);
                })
                .Pc("ally", ActorSource.Stats(() => Fighter("Ally")), 12, 11, Control.Idle)
                .Tweak("ally", Sturdy(null))
                .Npc("near", "goblin_warrior", 11, 9, Control.Idle)
                .Tweak("near", Sturdy("Near Goblin"))
                .Npc("far", "goblin_warrior", 5, 9, Control.Idle)
                .Tweak("far", Sturdy("Far Goblin"))
                .Initiative("bearer", "ally", "near", "far")
                .Force(20, 1, StenchRules.SaveDiceContext, -1)
                .Force(6, 3, StenchRules.DurationDiceContext, -1)
                .Turn("bearer", 1, Step.Assert("after the turn start", ctx =>
                {
                    Note(ctx, "near.sick", ctx.Get("near").HasCondition(CombatConditionType.Sickened));
                    Note(ctx, "bearer.sick", ctx.Get("bearer").HasCondition(CombatConditionType.Sickened));
                    return true;
                }), Step.EndTurn())
                .Expect("The bearer's turn is a Ui turn", Expect.Controller("bearer", "ui"))
                .Expect("Every stench save falls in the bearer's turn; the creatures that fail are exactly the sickened ones",
                    v => SpecialsScenarios.StenchSavedAtBearerTurns(v, "Stench", new[] { "ally", "near", "far" }, "near", new[] { "bearer" }))
                .Expect("The goblin beside it and its own ally 10 ft. away save and fail; both are sickened for 70 rounds",
                    Expect.All(Saves("near", 1, 1, "|opponent|"), Saves("ally", 1, 1, "|ally|"), Sickened("near", true, 70), Sickened("ally", true, 70)))
                .Expect("The goblin is already sickened when the Ui turn's steps run, the bearer never", Expect.All(Fact("near.sick", "True"), Fact("bearer.sick", "False")))
                .Expect("The goblin 35 ft. away and the bearer make no save", Expect.All(Saves("far", 0), Saves("bearer", 0)))
                .Build();
        }

        private static ScenarioDef ImmuneAfterSave()
        {
            return Rules("rules/stench-immune-after-save", "A creature that saves against a ghast's stench is immune to that ghast's stench for 24 hours, and to each ghast's separately (MM p.119)", "MM p.119")
                .MaxRounds(2)
                .Npc("g1", "ghast", 12, 9, Control.Idle)
                .Tweak("g1", Sturdy("Ghast One"))
                .Npc("g2", "ghast", 12, 11, Control.Idle)
                .Tweak("g2", Sturdy("Ghast Two"))
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero")), 11, 10, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Initiative("hero", "g1", "g2")
                .Force(20, 20, StenchRules.SaveDiceContext, -1)
                .Expect("Every stench save falls in a ghast's turn, and nobody is sickened",
                    v => SpecialsScenarios.StenchSavedAtBearerTurns(v, "Stench", new[] { "hero" }, "hero", new[] { "g1", "g2" }))
                .Expect("In round 1 the fighter saves against each ghast's stench once", v =>
                {
                    List<ScenarioTrace.SpecialRecord> r1 = v.Specials(SpecialTrace.StenchSave, "hero").Where(r => r.Round == 1).ToList();
                    bool one = r1.Count(r => (r.Detail ?? "").StartsWith("Ghast One|", StringComparison.Ordinal)) == 1;
                    bool two = r1.Count(r => (r.Detail ?? "").StartsWith("Ghast Two|", StringComparison.Ordinal)) == 1;
                    bool saved = r1.All(r => (r.Detail ?? "").EndsWith("|saved", StringComparison.Ordinal));
                    string d = string.Join(" / ", r1.Select(r => r.Detail));
                    return r1.Count == 2 && one && two && saved ? ExpectResult.Pass(d) : ExpectResult.Fail(r1.Count + " save(s): " + d);
                })
                .Expect("In round 2 the fighter is immune to both stenches: no save", Saves("hero", 0, 2))
                .Expect("The immunity is logged", LogCount("is immune to Ghast (One|Two)'s stench for 24 hours", 2))
                .Expect("Nobody is sickened", Sickened("hero", false))
                .Build();
        }

        private static ScenarioDef TroglodyteOwnKind()
        {
            return Rules("rules/stench-troglodyte-own-kind", "Troglodytes are unaffected by one another's stench; a fighter within 30 ft. is sickened for 10 rounds (MM p.247)", "MM p.247")
                .MaxRounds(2)
                .Npc("t1", "troglodyte", 12, 9, Control.Idle)
                .Tweak("t1", Sturdy("Trog One"))
                .Npc("t2", "troglodyte", 13, 9, Control.Idle)
                .Tweak("t2", Sturdy("Trog Two"))
                .Npc("gob", "goblin_warrior", 12, 10, Control.Idle)
                .Tweak("gob", Sturdy("Goblin Ally"))
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero")), 6, 9, Control.Idle)
                .Tweak("hero", Sturdy(null))
                .Pc("hero2", ActorSource.Stats(() => Fighter("Hero2")), 5, 9, Control.Idle)
                .Tweak("hero2", Sturdy(null))
                .Initiative("hero", "hero2", "gob", "t1", "t2")
                .Force(20, 1, StenchRules.SaveDiceContext, -1)
                .Expect("Every stench save falls in a troglodyte's turn; the creatures that fail are exactly the sickened ones",
                    v => SpecialsScenarios.StenchSavedAtBearerTurns(v, "Stench", new[] { "hero", "hero2", "gob" }, "hero", new[] { "t1", "t2" }))
                .Expect("Neither troglodyte saves against the other's stench (own kind, MM p.247)", Expect.All(Saves("t1", 0), Saves("t2", 0)))
                .Expect("The fighter 30 ft. from the first troglodyte saves once (35 ft. from the second) and is sickened for 10 rounds",
                    Expect.All(Saves("hero", 1, 1, "Trog One|Stench|opponent|"), Sickened("hero", true, 10)))
                .Expect("The fighter 35 ft. from the first makes no save", Expect.All(Saves("hero2", 0), Sickened("hero2", false)))
                .Expect("The troglodytes' living goblin ally saves against each stench", Saves("gob", 2, 1, "|ally|"))
                .Expect("In round 2 the creatures sickened in round 1 make no save against either troglodyte (still sickened by each)",
                    Expect.All(Saves("gob", 0, 2), Saves("hero", 0, 2)))
                .Build();
        }

        // ── The grapple blood drain ───────────────────────────────────────────────────────────────────────────

        private static ScenarioDef BloodDrainPinUi()
        {
            return Rules("rules/blood-drain-pin-ui", "A controllable drinker with the vampire spawn's blood drain drains 1d4 Constitution when it pins and each round it keeps the pin, gaining 5 temporary hit points (MM p.253)", "MM p.253")
                .Covers("PHB p.156")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Drinker", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Tweak("hero", c =>
                {
                    RulesScenarios.StripOffHand(c);
                    c.ConfigureBloodDrain(NPCDatabase.Get("vampire_spawn")?.BloodDrain);
                })
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("orc", Sturdy(null))
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Force(4, 3, BloodDrainRules.DiceContext, -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"), Step.Assert("after the grapple", ctx =>
                {
                    Note(ctx, "r1.drain", ctx.Get("orc").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    return true;
                }))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"), Step.Assert("after the pin", ctx =>
                {
                    Note(ctx, "r2.drain", ctx.Get("orc").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    Note(ctx, "r2.temp", ctx.Get("hero").Stats.TempHP);
                    return true;
                }))
                .Turn("hero", 3, Step.GrappleAction("Pin"), Step.Assert("after the renewal", ctx =>
                {
                    Note(ctx, "r3.drain", ctx.Get("orc").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    Note(ctx, "r3.temp", ctx.Get("hero").Stats.TempHP);
                    return true;
                }))
                .Expect("The drinker's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The grapple, the pin and the renewal are done", Expect.All(
                    Expect.StepStatus("hero", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "GrappleAction(Pin)", 0, "done")))
                .Expect("No drain from the grapple alone; 3 Constitution drain at the pin (1d4 forced to 3) and 3 more at the renewal",
                    Expect.All(Fact("r1.drain", "0"), Fact("r2.drain", "3"), Fact("r3.drain", "6")))
                .Expect("The drinker gains 5 temporary hit points, which do not stack with the next 5", Expect.All(Fact("r2.temp", "5"), Fact("r3.temp", "5")))
                .Expect("Each drain is logged once, after its pin", Expect.All(LogCount("suffers 3 Constitution drain from Drinker's blood drain", 2),
                    LogCount("Drinker feeds on .*'s blood", 2)))
                .Build();
        }

        private static ScenarioDef BloodDrainPinSpawn()
        {
            // The vampire spawn's own MM data (BloodDrain on its NPC definition), controlled through the Ui callbacks: the
            // scripted NPC path has no Pin Opponent executor (GrappleAction is Ui only), and the pin's resolution is the
            // shared CharacterController one either way.
            return Rules("rules/blood-drain-pin-spawn", "A vampire spawn (its MM data) drains 1d4 Constitution from a creature it pins and gains 5 temporary hit points (MM p.253)", "MM p.253")
                .Covers("PHB p.156")
                .MaxRounds(2)
                .Npc("spawn", "vampire_spawn", 10, 10, Control.Ui, CharacterTeam.Player)
                // Improved Grapple: no attack of opportunity whose damage would spoil the grapple (PHB p.156); not the rule tested.
                .Tweak("spawn", c => { Sturdy(null)(c); c.Stats.Feats.Add("Improved Grapple"); })
                .Npc("victim", "orc_grapple_drill", 11, 10, Control.Idle)
                .Tweak("victim", Sturdy("Victim"))
                .Initiative("spawn", "victim")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Force(4, 3, BloodDrainRules.DiceContext, -1)
                .Turn("spawn", 1, Step.Maneuver(SpecialAttackType.Grapple, "victim"))
                .Turn("spawn", 2, Step.GrappleAction("Pin"), Step.Assert("after the pin", ctx =>
                {
                    Note(ctx, "drain", ctx.Get("victim").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    Note(ctx, "temp", ctx.Get("spawn").Stats.TempHP);
                    Note(ctx, "pinned", ctx.Get("victim").IsPinned());
                    return true;
                }))
                .Expect("The spawn's grapple and pin are done", Expect.All(
                    Expect.StepStatus("spawn", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("spawn", 2, "GrappleAction(Pin)", 0, "done")))
                .Expect("The pinned orc suffers 3 Constitution drain (1d4 forced to 3); the spawn gains 5 temporary hit points",
                    Expect.All(Fact("pinned", "True"), Fact("drain", "3"), Fact("temp", "5")))
                .Expect("The drain is logged once", Expect.All(LogCount("Victim suffers 3 Constitution drain from .*'s blood drain", 1),
                    LogCount("feeds on Victim's blood and gains 5 temporary hit points", 1)))
                .Build();
        }

        private static ScenarioDef BloodDrainPinAi()
        {
            // The AI side of the parity rule: the vampire spawn's own data, its pin and the renewal driven through the AI
            // grapple turn's executor (GameManager.RunGrappleActionForAI, the same legal set, costs and resolver as the AI's
            // own choice), so the drain is drunk by AI_GrappleRestrictedTurn's BloodDrainRules.ResolvePending.
            return Rules("rules/blood-drain-pin-ai", "A vampire spawn on the AI grapple path drains 1d4 Constitution when it pins and each round it keeps the pin, gaining 5 temporary hit points (MM p.253)", "MM p.253")
                .Covers("PHB p.156")
                .MaxRounds(3)
                .Npc("spawn", "vampire_spawn", 10, 10, Control.Scripted)
                // Improved Grapple: no attack of opportunity whose damage would spoil the grapple (PHB p.156); not the rule tested.
                .Tweak("spawn", c => { Sturdy(null)(c); c.Stats.Feats.Add("Improved Grapple"); })
                .Pc("victim", ActorSource.Stats(() => Fighter("Victim")), 11, 10, Control.Idle)
                .Tweak("victim", Sturdy(null))
                .Initiative("spawn", "victim")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Force(4, 3, BloodDrainRules.DiceContext, -1)
                .Turn("spawn", 1, Step.Maneuver(SpecialAttackType.Grapple, "victim"), Step.Assert("after the grapple", ctx =>
                {
                    Note(ctx, "r1.drain", ctx.Get("victim").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    return true;
                }))
                .Turn("spawn", 2, Step.GrappleAction("Pin"), Step.Assert("after the pin", ctx =>
                {
                    Note(ctx, "r2.drain", ctx.Get("victim").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    Note(ctx, "r2.temp", ctx.Get("spawn").Stats.TempHP);
                    Note(ctx, "r2.pinned", ctx.Get("victim").IsPinned());
                    return true;
                }))
                .Turn("spawn", 3, Step.GrappleAction("Pin"), Step.Assert("after the renewal", ctx =>
                {
                    Note(ctx, "r3.drain", ctx.Get("victim").Stats.AbilityScoreDamage.GetDrain(AbilityType.CON));
                    Note(ctx, "r3.temp", ctx.Get("spawn").Stats.TempHP);
                    return true;
                }))
                .Expect("The spawn's turns take the NPC path", Expect.Controller("spawn", "scripted"))
                .Expect("The grapple, the pin and the renewal are done", Expect.All(
                    Expect.StepStatus("spawn", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("spawn", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("spawn", 3, "GrappleAction(Pin)", 0, "done")))
                .Expect("No drain from the grapple alone; 3 Constitution drain at the pin (1d4 forced to 3) and 3 more at the renewal",
                    Expect.All(Fact("r1.drain", "0"), Fact("r2.pinned", "True"), Fact("r2.drain", "3"), Fact("r3.drain", "6")))
                .Expect("The spawn gains 5 temporary hit points, which do not stack with the next 5", Expect.All(Fact("r2.temp", "5"), Fact("r3.temp", "5")))
                .Expect("Each drain is logged once", Expect.All(LogCount("Victim suffers 3 Constitution drain from .*'s blood drain", 2),
                    LogCount("feeds on Victim's blood", 2)))
                .Build();
        }
    }
}
#endif
