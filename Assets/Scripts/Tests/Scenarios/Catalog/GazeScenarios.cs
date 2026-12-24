#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 12 (docs/designs/mm_specials_batch16.md R7, DR5; CRE-076, CRE-112, CRE-174, CRE-220): the gaze rule
    /// (MM p.309-310, GazeRules.SaveAtTurnStart), run from GameManager.BeginCombatantTurn before the turn-skip gate and the
    /// IsControllable fork, so a Ui looker (the PC callbacks) and an AI-run or Idle one (the NPC turn path) save alike, and
    /// so does a looker that cannot act (CRE-326).
    /// <list type="bullet">
    /// <item>rules/gaze-saves-at-looker-turn-ai and -ui: a looker within 30 ft. of an idle basilisk saves against its gaze
    /// at the start of each of its own turns, once (rounds 1 and 2); a fighter 50 ft. away makes no save, and the basilisk
    /// never saves against its own gaze. In the Ui scenario a second Ui fighter fails its first save (forced natural 1),
    /// is turned to stone at the start of its turn and loses it.</item>
    /// <item>rules/gaze-disabled-looker-saves-ui and -ai: a looker that cannot act still saves at the start of its turn
    /// (MM p.309; batch 16 step 12 review, CRE-326): a paralyzed Ui fighter saves in round 1 (forced 20) and fails in
    /// round 2 (forced 1), turned to stone; a stunned AI-run fighter fails in round 1 and is turned to stone. The turn-skip
    /// gate takes each of their turns.</item>
    /// <item>rules/gaze-blind-looker-safe: a blinded Ui fighter and a blinded Idle one make no save (MM p.310: a creature
    /// that cannot see is safe), nor does the basilisk's grimlock ally, immune to gaze attacks (MM p.140); a sighted
    /// fighter fails its save (forced natural 1) and is petrified.</item>
    /// <item>rules/gaze-own-kind-immune: two basilisks make no save against each other's gaze (MM p.310: own kind, DR5:
    /// the same base creature id); their goblin ally counts as averting its eyes (MM p.310), 50% each round: its d% is
    /// forced to 60 against the first gaze (no avert, it saves) and to 10 against the second (it averts, no save).</item>
    /// <item>Batch 16 step 13 (DR5, DC3, DC4): rules/gaze-avert-50-ui: two Ui fighters avert their eyes in round 1 (the
    /// Gaze Stance button); in round 2 each rolls the 50% at its turn start: d% 50 needs no save, d% 51 saves as usual;
    /// the basilisk has 20% concealment against an averting fighter's attacks. rules/gaze-avert-50-ai: an AI-run fighter
    /// next to the basilisk averts its eyes at its turn start (DC3) and rolls the 50% in round 2.
    /// rules/gaze-shut-eyes-ui: a Ui fighter shuts its eyes (blinded, no save in round 2, the basilisk has 50% against it)
    /// and opens them again from its next turn (batch 17 step 3). rules/gaze-active-standard-action-ai: an AI basilisk fixes a fighter 10 ft. away with its gaze
    /// (MM p.310): the fighter saves at once, besides its own turn-start save; no AoO, no bite, the standard action
    /// spent. rules/gaze-active-standard-action-ui (batch 16 step 13 review): a controllable fighter with the basilisk's
    /// gaze picks Gaze (Std) from the Monster Abilities list against a goblin 10 ft. away: the goblin saves at once,
    /// marked active, no AoO, the standard action spent; an ally and a goblin 35 ft. away are refused as targets.</item>
    /// </list>
    /// Saves are forced through the gaze save's dice context (<see cref="GazeRules.SaveDiceContext"/>), the allies' d% through
    /// <see cref="GazeRules.AvertDiceContext"/>. The looking test's answers are noted from a Ui turn's Assert step.
    /// </summary>
    public static class GazeScenarios
    {
        private const string NotePrefix = "b16s12 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("gaze-saves-at-looker-turn-ai", SavesAtLookerTurnAi);
            yield return S("gaze-saves-at-looker-turn-ui", SavesAtLookerTurnUi);
            yield return S("gaze-disabled-looker-saves-ui", DisabledLookerSavesUi);
            yield return S("gaze-disabled-looker-saves-ai", DisabledLookerSavesAi);
            yield return S("gaze-blind-looker-safe", BlindLookerSafe);
            yield return S("gaze-own-kind-immune", OwnKindImmune);
            yield return S("gaze-avert-50-ui", Avert50Ui);
            yield return S("gaze-avert-50-ai", Avert50Ai);
            yield return S("gaze-shut-eyes-ui", ShutEyesUi);
            yield return S("gaze-active-standard-action-ai", ActiveStandardActionAi);
            yield return S("gaze-active-standard-action-ui", ActiveStandardActionUi);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("GazeScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules").Covers("CRE-076", "MM p.309-310", "batch 16 step 12", "PC_NPC_PARITY");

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

        private static Func<TraceView, ExpectResult> FactStarts(string key, string wantPrefix)
            => v =>
            {
                string prefix = NotePrefix + key + "=";
                TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                if (n == null)
                    return ExpectResult.Inconclusive("no note " + key);
                string got = n.Str("text").Substring(prefix.Length);
                return got.StartsWith(wantPrefix, StringComparison.Ordinal) ? ExpectResult.Pass(key + "=" + got, n.Seq)
                    : ExpectResult.Fail(key + "=" + got + ", expected " + wantPrefix + "...", n.Seq);
            };

        /// <summary><paramref name="key"/> has <paramref name="count"/> marks of <paramref name="kind"/> (SpecialTrace, outside the hash), each detail containing <paramref name="detailContains"/> when given.</summary>
        private static Func<TraceView, ExpectResult> MarksBy(string kind, string key, int count, string detailContains = null)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(kind, key);
                int n = marks.Count;
                if (n != count)
                    return ExpectResult.Fail(key + ": " + n + " " + kind + " mark(s), expected " + count
                        + (n > 0 ? " (first: " + marks[0].Detail + ")" : ""), n > 0 ? marks[0].AfterSeq : 0);
                ScenarioTrace.SpecialRecord bad = marks.FirstOrDefault(r => detailContains != null && (r.Detail ?? "").IndexOf(detailContains, StringComparison.Ordinal) < 0);
                if (bad.Kind != null)
                    return ExpectResult.Fail(key + ": the mark '" + bad.Detail + "' lacks '" + detailContains + "'", bad.AfterSeq);
                return ExpectResult.Pass(key + ": " + n + " " + kind + " mark(s)" + (n > 0 ? " (" + marks[0].Detail + ")" : ""));
            };

        private static Func<TraceView, ExpectResult> NoGazeMarks(params string[] keys)
            => Expect.All(keys.SelectMany(k => new[] { MarksBy(SpecialTrace.GazeSave, k, 0), MarksBy(SpecialTrace.GazeAvert, k, 0) }).ToArray());

        private static Func<TraceView, ExpectResult> Petrified(string key)
            => v =>
            {
                int added = v.Conds(key, CombatConditionType.Petrified).Count(e => e.Bool("added"));
                return added > 0 ? ExpectResult.Pass(key + " petrified") : ExpectResult.Fail(key + " never petrified");
            };

        private static Func<TraceView, ExpectResult> LogCount(string regex, int count)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == count ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) matching " + regex + ", expected " + count);
            };

        private static Func<TraceView, ExpectResult> Turns(string key, int count)
            => v =>
            {
                int n = v.TurnsOf(key).Count;
                return n == count ? ExpectResult.Pass(n + " turn(s) of " + key) : ExpectResult.Fail(n + " turn(s) of " + key + ", expected " + count);
            };

        private static string LookAt(ScenarioContext ctx, string looker, string gazer)
            => GazeRules.LookingTest(ctx.Get(looker), ctx.Get(gazer)).Reason;

        // ── A save at the start of each looker turn ─────────────────────────────────────────────────────────────

        private static ScenarioDef SavesAtLookerTurnAi()
        {
            return Rules("rules/gaze-saves-at-looker-turn-ai", "An AI-run fighter saves against a basilisk's gaze at the start of each of its own turns (MM p.309)")
                .MaxRounds(2)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("looker", ActorSource.Stats(() => RulesScenarios.Fighter("Looker", 3)), 9, 9, Control.Ai)
                .Tweak("looker", Sturdy(null))
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 3)), 2, 9, Control.Idle)
                .Tweak("watcher", Sturdy(null))
                .Initiative("looker", "watcher", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                // The AI-run looker may avert its eyes since batch 16 step 13 (DC3): its 50% always fails here, so it saves.
                .Force(100, 100, GazeRules.AvertDiceContext, -1)
                .Expect("The looker's turns are AI turns", Expect.Controller("looker", "ai"))
                .Expect("The looker saves once at the start of each of its turns, rounds 1 and 2 (MM p.309)",
                    Expect.All(v => SpecialsScenarios.GazeSavedAtEachLookerTurn(v, "Petrifying Gaze", new[] { "looker" }), Turns("looker", 2)))
                .Expect("Every save is an opponent's, made while looking", MarksBy(SpecialTrace.GazeSave, "looker", 2, "|looking ("))
                .Expect("The watcher, 50 ft. away, and the basilisk itself make no save", NoGazeMarks("watcher", "bas"))
                .Expect("Nobody is petrified (saves forced to 20)", LogCount("is turned to stone", 0))
                .Build();
        }

        private static ScenarioDef SavesAtLookerTurnUi()
        {
            return Rules("rules/gaze-saves-at-looker-turn-ui", "A controllable fighter saves against a basilisk's gaze at the start of its own turn; one that fails is turned to stone and loses the turn (MM p.309)")
                .MaxRounds(2)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("victim", ActorSource.Stats(() => RulesScenarios.Fighter("Victim", 3)), 10, 10, Control.Ui)
                .Tweak("victim", Sturdy(null))
                .Pc("looker", ActorSource.Stats(() => RulesScenarios.Fighter("Looker", 3)), 9, 9, Control.Ui)
                .Tweak("looker", Sturdy(null))
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 3)), 2, 9, Control.Idle)
                .Tweak("watcher", Sturdy(null))
                .Initiative("victim", "looker", "watcher", "bas")
                // The victim's first save is a natural 1; every other gaze save a natural 20 (forces are used in order).
                .Force(20, 1, GazeRules.SaveDiceContext, 1)
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Turn("victim", 1, Step.Assert("the victim's turn ran", ctx => { Note(ctx, "victim.acted", true); return true; }))
                .Turn("looker", 1, Step.Assert("the looking tests", ctx =>
                {
                    Note(ctx, "look.looker", LookAt(ctx, "looker", "bas"));
                    Note(ctx, "look.watcher", LookAt(ctx, "watcher", "bas"));
                    Note(ctx, "look.bas", LookAt(ctx, "bas", "bas"));
                    Note(ctx, "victim.petrified", ctx.Get("victim").HasCondition(CombatConditionType.Petrified));
                    return true;
                }))
                .Expect("The looker's turns are Ui turns", Expect.Controller("looker", "ui"))
                .Expect("The looker saves once at the start of each of its turns, rounds 1 and 2 (MM p.309)",
                    Expect.All(v => SpecialsScenarios.GazeSavedAtEachLookerTurn(v, "Petrifying Gaze", new[] { "looker" }), Turns("looker", 2)))
                .Expect("The looking test: the looker looks (in range, line of effect); the watcher is out of range",
                    Expect.All(FactStarts("look.looker", "looking ("), FactStarts("look.watcher", "out of range")))
                .Expect("The victim fails its save at the start of its own turn and is turned to stone",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "victim", 1, "|failed"), Petrified("victim"), Fact("victim.petrified", "True")))
                // Two lines, both from the turn-skip gate, which runs after the turn-start gaze (BeginCombatantTurn).
                .Expect("The petrified victim loses its turns: no step of it runs, and the log says it cannot act in rounds 1 and 2",
                    Expect.All(LogCount(@"Victim (is [a-z ]+|cannot act) and cannot act this turn", 2), v =>
                        v.Of("note").Any(e => (e.Str("text") ?? "").StartsWith(NotePrefix + "victim.acted=", StringComparison.Ordinal))
                            ? ExpectResult.Fail("a step of the victim's turn ran") : ExpectResult.Pass("no step ran")))
                .Expect("The watcher, 50 ft. away, and the basilisk itself make no save", NoGazeMarks("watcher", "bas"))
                .Build();
        }

        // ── A looker that cannot act still saves (CRE-326) ─────────────────────────────────────────────────────

        private static ScenarioDef DisabledLookerSavesUi()
        {
            return Rules("rules/gaze-disabled-looker-saves-ui", "A paralyzed controllable fighter still saves against a basilisk's gaze at the start of each of its turns (MM p.309, CRE-326)")
                .Covers("CRE-326")
                .MaxRounds(2)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("held", ActorSource.Stats(() => RulesScenarios.Fighter("Held", 3)), 10, 9, Control.Ui)
                .Tweak("held", Sturdy(null))
                .StartCondition("held", CombatConditionType.Paralyzed, 10)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 3)), 2, 9, Control.Idle)
                .Tweak("watcher", Sturdy(null))
                .Initiative("held", "watcher", "bas")
                // Round 1's save is a natural 20, round 2's a natural 1 (forces are used in order).
                .Force(20, 20, GazeRules.SaveDiceContext, 1)
                .Force(20, 1, GazeRules.SaveDiceContext, -1)
                .Turn("held", 1, Step.Assert("the held fighter's turn ran", ctx => { Note(ctx, "held.acted", true); return true; }))
                .Expect("The held fighter's turns are Ui turns", Expect.Controller("held", "ui"))
                .Expect("The paralyzed fighter saves once at the start of each of its turns, rounds 1 and 2 (MM p.309)",
                    Expect.All(v => SpecialsScenarios.GazeSavedAtEachLookerTurn(v, "Petrifying Gaze", new[] { "held" }), Turns("held", 2)))
                .Expect("It resists in round 1 and fails in round 2, turned to stone",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "held", 2, "|opponent|"), v =>
                    {
                        List<ScenarioTrace.SpecialRecord> m = v.Specials(SpecialTrace.GazeSave, "held");
                        return m.Count == 2 && m[0].Detail.EndsWith("|saved") && m[1].Detail.EndsWith("|failed")
                            ? ExpectResult.Pass("saved, then failed") : ExpectResult.Fail("the saves were " + string.Join(", ", m.Select(r => r.Detail)));
                    }, Petrified("held")))
                .Expect("The turn-skip gate takes both of its turns: no step runs, one line each round",
                    Expect.All(LogCount(@"Held (is [a-z ]+|cannot act) and cannot act this turn", 2), v =>
                        v.Of("note").Any(e => (e.Str("text") ?? "").StartsWith(NotePrefix + "held.acted=", StringComparison.Ordinal))
                            ? ExpectResult.Fail("a step of the held fighter's turn ran") : ExpectResult.Pass("no step ran")))
                .Expect("The watcher, 50 ft. away, and the basilisk make no save", NoGazeMarks("watcher", "bas"))
                .Build();
        }

        private static ScenarioDef DisabledLookerSavesAi()
        {
            return Rules("rules/gaze-disabled-looker-saves-ai", "A stunned AI-run fighter still saves against a basilisk's gaze at the start of its turn and is turned to stone (MM p.309, CRE-326)")
                .Covers("CRE-326")
                .MaxRounds(1)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("dazed", ActorSource.Stats(() => RulesScenarios.Fighter("Stunned One", 3)), 10, 9, Control.Ai)
                .Tweak("dazed", Sturdy(null))
                .StartCondition("dazed", CombatConditionType.Stunned, 10)
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 3)), 2, 9, Control.Idle)
                .Tweak("watcher", Sturdy(null))
                .Initiative("dazed", "watcher", "bas")
                .Force(20, 1, GazeRules.SaveDiceContext, -1)
                .Expect("The stunned fighter's turn is an AI turn", Expect.Controller("dazed", "ai"))
                .Expect("The stunned fighter saves once at the start of its turn (MM p.309)",
                    Expect.All(v => SpecialsScenarios.GazeSavedAtEachLookerTurn(v, "Petrifying Gaze", new[] { "dazed" }), Turns("dazed", 1)))
                .Expect("It fails (forced 1) and is turned to stone", Expect.All(MarksBy(SpecialTrace.GazeSave, "dazed", 1, "|failed"), Petrified("dazed")))
                .Expect("The turn-skip gate takes its turn", LogCount(@"Stunned One (is [a-z ]+|cannot act) and cannot act this turn", 1))
                .Expect("The watcher, 50 ft. away, and the basilisk make no save", NoGazeMarks("watcher", "bas"))
                .Build();
        }

        // ── Blind lookers ────────────────────────────────────────────────────────────────────────────────────────

        private static ScenarioDef BlindLookerSafe()
        {
            return Rules("rules/gaze-blind-looker-safe", "A blinded creature and a creature immune to gaze attacks make no save against a gaze; a sighted one does (MM p.310, p.140)")
                .Covers("MM p.140", "DMG p.300")
                .MaxRounds(1)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Npc("grim", "grimlock", 12, 11, Control.Idle)
                .Tweak("grim", Sturdy(null))
                .Pc("blindUi", ActorSource.Stats(() => RulesScenarios.Fighter("Blind Ui", 3)), 11, 9, Control.Ui)
                .Tweak("blindUi", Sturdy(null))
                .StartCondition("blindUi", CombatConditionType.Blinded, 10)
                .Pc("blindIdle", ActorSource.Stats(() => RulesScenarios.Fighter("Blind Idle", 3)), 10, 9, Control.Idle)
                .Tweak("blindIdle", Sturdy(null))
                .StartCondition("blindIdle", CombatConditionType.Blinded, 10)
                .Pc("sighted", ActorSource.Stats(() => RulesScenarios.Fighter("Sighted", 3)), 9, 9, Control.Idle)
                .Tweak("sighted", Sturdy(null))
                .Initiative("blindUi", "blindIdle", "sighted", "grim", "bas")
                .Force(20, 1, GazeRules.SaveDiceContext, -1)
                .Turn("blindUi", 1, Step.Assert("the looking tests", ctx =>
                {
                    Note(ctx, "look.blindUi", LookAt(ctx, "blindUi", "bas"));
                    Note(ctx, "look.blindIdle", LookAt(ctx, "blindIdle", "bas"));
                    Note(ctx, "look.grim", LookAt(ctx, "grim", "bas"));
                    Note(ctx, "look.sighted", LookAt(ctx, "sighted", "bas"));
                    return true;
                }))
                .Expect("The blinded fighters' turns are a Ui turn and an NPC-path turn",
                    Expect.All(Expect.Controller("blindUi", "ui"), Expect.Controller("blindIdle", "idle")))
                .Expect("The looking test: blinded, blinded, immune to gaze attacks, looking",
                    Expect.All(FactStarts("look.blindUi", "blinded"), FactStarts("look.blindIdle", "blinded"),
                        FactStarts("look.grim", "immune to gaze attacks"), FactStarts("look.sighted", "looking (")))
                .Expect("The blinded fighters and the grimlock make no save and avert nothing (MM p.310, p.140)",
                    NoGazeMarks("blindUi", "blindIdle", "grim", "bas"))
                .Expect("Neither blinded fighter is petrified", v =>
                    v.Conds("blindUi", CombatConditionType.Petrified).Count + v.Conds("blindIdle", CombatConditionType.Petrified).Count == 0
                        ? ExpectResult.Pass("no petrification") : ExpectResult.Fail("a blinded fighter was petrified"))
                .Expect("The sighted fighter saves at its turn start, fails (forced 1) and is turned to stone",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "sighted", 1, "|failed"), Petrified("sighted"),
                        LogCount(@"Sighted (is [a-z ]+|cannot act) and cannot act this turn", 1)))
                .Build();
        }

        // ── Own kind and allies ──────────────────────────────────────────────────────────────────────────────────

        private static ScenarioDef OwnKindImmune()
        {
            return Rules("rules/gaze-own-kind-immune", "Basilisks are immune to each other's gaze; their goblin ally averts its eyes half the time, rolled against each gaze (MM p.310, DR5)")
                .Covers("DR5")
                .MaxRounds(1)
                .Npc("bas1", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas1", Sturdy("Basilisk One"))
                .Npc("bas2", "basilisk", 12, 11, Control.Idle)
                .Tweak("bas2", Sturdy("Basilisk Two"))
                .Npc("gob", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("gob", Sturdy(null))
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 2, 9, Control.Ui)
                .Tweak("hero", Sturdy(null))
                .Initiative("hero", "bas1", "bas2", "gob")
                .Force(100, 60, GazeRules.AvertDiceContext, 1)
                .Force(100, 10, GazeRules.AvertDiceContext, -1)
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Turn("hero", 1, Step.Assert("the looking tests and the immunities", ctx =>
                {
                    CharacterController b1 = ctx.Get("bas1"), b2 = ctx.Get("bas2"), gob = ctx.Get("gob");
                    Note(ctx, "look.bas1", LookAt(ctx, "bas1", "bas2"));
                    Note(ctx, "kind.bas1", GazeRules.KindOf(b1));
                    Note(ctx, "kind.bas2", GazeRules.KindOf(b2));
                    Note(ctx, "immune.bas1", GazeRules.Immunity(b1, b2, GazeRules.GazeOf(b2)) ?? "none");
                    Note(ctx, "immune.gob", GazeRules.Immunity(gob, b1, GazeRules.GazeOf(b1)) ?? "none");
                    return true;
                }))
                .Expect("Both basilisks are of one kind, the base creature id", Expect.All(Fact("kind.bas1", "basilisk"), Fact("kind.bas2", "basilisk")))
                .Expect("A basilisk looks at the other but is immune to its own kind's gaze (MM p.310); the goblin is not immune",
                    Expect.All(FactStarts("look.bas1", "looking ("), FactStarts("immune.bas1", "immune to the gaze of its own kind"), Fact("immune.gob", "none")))
                .Expect("Neither basilisk saves nor averts", NoGazeMarks("bas1", "bas2"))
                .Expect("The goblin, an ally, rolls its 50% against each gaze: once it does not avert and saves, once it averts (MM p.310, DR5)",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "gob", 1, "|ally, did not avert|"), MarksBy(SpecialTrace.GazeAvert, "gob", 1, "|ally|d% 10")))
                .Expect("The hero, 50 ft. away, makes no save", NoGazeMarks("hero"))
                .Build();
        }
        // ── Stances and the active gaze (batch 16 step 13) ────────────────────────────────────────────────────────

        private static ScenarioBuilder Step13(string id, string title)
            => Rules(id, title).Covers("DR5", "DC3", "DC4", "batch 16 step 13");

        private static ScenarioDef Avert50Ui()
        {
            return Step13("rules/gaze-avert-50-ui", "Two controllable fighters avert their eyes from a basilisk: at the next turn start each needs no save on a d% of 50 or less (MM p.310, DR5)")
                .MaxRounds(2)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("lucky", ActorSource.Stats(() => RulesScenarios.Fighter("Lucky", 3)), 9, 9, Control.Ui)
                .Tweak("lucky", Sturdy(null))
                .Pc("plain", ActorSource.Stats(() => RulesScenarios.Fighter("Plain", 3)), 9, 11, Control.Ui)
                .Tweak("plain", Sturdy(null))
                .Initiative("lucky", "plain", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                // Round 2: Lucky's d% is 50 (no save), Plain's 51 (it saves).
                .Force(100, 50, GazeRules.AvertDiceContext, 1)
                .Force(100, 51, GazeRules.AvertDiceContext, -1)
                .Turn("lucky", 1, Step.GazeStance(GazeRules.AvertedVariant), Step.Assert("the averted stance", ctx =>
                {
                    CharacterController lucky = ctx.Get("lucky"), bas = ctx.Get("bas");
                    Note(ctx, "lucky.stance", lucky.GazeStance);
                    Note(ctx, "lucky.miss", bas.GetMissChance(lucky));
                    Note(ctx, "lucky.blind", lucky.HasCondition(CombatConditionType.Blinded));
                    return true;
                }))
                .Turn("plain", 1, Step.GazeStance(GazeRules.AvertedVariant))
                .Turn("lucky", 2, Step.Assert("still averted", ctx => { Note(ctx, "lucky.stance2", ctx.Get("lucky").GazeStance); return true; }))
                .Expect("Both fighters' turns are Ui turns", Expect.All(Expect.Controller("lucky", "ui"), Expect.Controller("plain", "ui")))
                .Expect("The Gaze Stance steps ran", Expect.All(Expect.StepStatus("lucky", 1, "GazeStance", 0, "done"), Expect.StepStatus("plain", 1, "GazeStance", 0, "done")))
                .Expect("Averted: not blinded, the basilisk has 20% concealment against its attacks, the stance holds (MM p.310, DR5)",
                    Expect.All(Fact("lucky.stance", "Averted"), Fact("lucky.miss", "20"), Fact("lucky.blind", "False"), Fact("lucky.stance2", "Averted")))
                .Expect("Round 1: each saves normally (it had not averted yet)",
                    Expect.All(v => SpecialsScenarios.GazeSavedAtEachLookerTurn(v, "Petrifying Gaze", new[] { "plain" }),
                        MarksBy(SpecialTrace.GazeSave, "lucky", 1, "|stance normal|")))
                .Expect("Round 2: Lucky rolls d% 50 and needs no save", MarksBy(SpecialTrace.GazeAvert, "lucky", 1, "|averted|d% 50"))
                .Expect("Round 2: Plain rolls d% 51 and saves as usual", Expect.All(MarksBy(SpecialTrace.GazeAvert, "plain", 0),
                    v =>
                    {
                        List<ScenarioTrace.SpecialRecord> m = v.Specials(SpecialTrace.GazeSave, "plain");
                        return m.Count == 2 && m[1].Detail.Contains("|opponent, averted, did not avert|") && m[1].Detail.Contains("|stance eyes averted|")
                            ? ExpectResult.Pass(m[1].Detail) : ExpectResult.Fail("plain's saves: " + string.Join(", ", m.Select(r => r.Detail)));
                    }))
                .Expect("The basilisk makes no save", NoGazeMarks("bas"))
                .Build();
        }

        private static ScenarioDef Avert50Ai()
        {
            return Step13("rules/gaze-avert-50-ai", "An AI-run fighter averts its eyes from a basilisk at its turn start and rolls the 50% at the next (MM p.310, DC3)")
                .MaxRounds(2)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("averter", ActorSource.Stats(() => RulesScenarios.Fighter("Averter", 3)), 9, 9, Control.Ai)
                .Tweak("averter", Sturdy(null))
                .Pc("watcher", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 3)), 2, 9, Control.Ui)
                .Tweak("watcher", Sturdy(null))
                .Initiative("averter", "watcher", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 50, GazeRules.AvertDiceContext, -1)
                .Turn("watcher", 1, Step.Assert("the AI's stance", ctx =>
                {
                    CharacterController a = ctx.Get("averter"), bas = ctx.Get("bas");
                    Note(ctx, "averter.stance", a.GazeStance);
                    Note(ctx, "averter.miss", bas.GetMissChance(a));
                    return true;
                }))
                .Expect("The averter's turns are AI turns", Expect.Controller("averter", "ai"))
                .Expect("It averts its eyes on its first turn (DC3: half the expected loss of a petrifying save is worth more than 20% of its attacks)",
                    Expect.All(Fact("averter.stance", "Averted"), Fact("averter.miss", "20")))
                .Expect("Round 1: it saves before it averts; round 2: d% 50, no save",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "averter", 1, "|stance normal|"), MarksBy(SpecialTrace.GazeAvert, "averter", 1, "|averted|d% 50")))
                .Expect("The stance change is in the combat log", LogCount("Averter averts its eyes from gazes", 1))
                .Expect("The watcher, 50 ft. away, sees no gazer within its range and makes no save", NoGazeMarks("watcher", "bas"))
                .Build();
        }

        private static ScenarioDef ShutEyesUi()
        {
            return Step13("rules/gaze-shut-eyes-ui", "A controllable fighter shuts its eyes against a basilisk: blinded, no save, total concealment for the basilisk; it opens them again, from its next turn (MM p.310, DR5, DMG p.300, p.294)")
                .Covers("DMG p.300", "DMG p.294")
                .MaxRounds(3)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy(null))
                .Pc("shut", ActorSource.Stats(() => RulesScenarios.Fighter("Shut Eyes", 3)), 9, 9, Control.Ui)
                .Tweak("shut", Sturdy(null))
                .Initiative("shut", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Turn("shut", 1, Step.GazeStance(GazeRules.ShutVariant), Step.Assert("shut eyes", ctx =>
                {
                    CharacterController c = ctx.Get("shut"), bas = ctx.Get("bas");
                    Note(ctx, "r1.stance", c.GazeStance);
                    Note(ctx, "r1.blind", c.HasCondition(CombatConditionType.Blinded));
                    Note(ctx, "r1.miss", bas.GetMissChance(c));
                    Note(ctx, "r1.look", LookAt(ctx, "shut", "bas"));
                    return true;
                }))
                .Turn("shut", 2, Step.Assert("still shut", ctx =>
                {
                    CharacterController c = ctx.Get("shut");
                    Note(ctx, "r2.stance", c.GazeStance);
                    Note(ctx, "r2.blind", c.HasCondition(CombatConditionType.Blinded));
                    return true;
                }), Step.GazeStance(GazeRules.NormalVariant), Step.Assert("chosen to open, still shut", ctx =>
                {
                    CharacterController c = ctx.Get("shut");
                    Note(ctx, "r2c.stance", c.GazeStance);
                    Note(ctx, "r2c.pending", c.PendingGazeStance);
                    Note(ctx, "r2c.blind", c.HasCondition(CombatConditionType.Blinded));
                    return true;
                }))
                .Turn("shut", 3, Step.Assert("open again", ctx =>
                {
                    CharacterController c = ctx.Get("shut");
                    Note(ctx, "r2b.stance", c.GazeStance);
                    Note(ctx, "r2b.blind", c.HasCondition(CombatConditionType.Blinded));
                    Note(ctx, "r2b.look", LookAt(ctx, "shut", "bas"));
                    return true;
                }))
                .Expect("The fighter's turns are Ui turns", Expect.Controller("shut", "ui"))
                .Expect("Both stance steps ran", Expect.All(Expect.StepStatus("shut", 1, "GazeStance", 0, "done"), Expect.StepStatus("shut", 2, "GazeStance", 0, "done")))
                .Expect("Shut: blinded, total concealment (50%) for the basilisk, no looking (DR5, DMG p.300)",
                    Expect.All(Fact("r1.stance", "Shut"), Fact("r1.blind", "True"), Fact("r1.miss", "50"), FactStarts("r1.look", "eyes shut")))
                .Expect("The stance persists to the next turn", Expect.All(Fact("r2.stance", "Shut"), Fact("r2.blind", "True")))
                .Expect("A looser stance waits for the next turn (DR38 of batch 17): still shut and blinded in round 2",
                    Expect.All(Fact("r2c.stance", "Shut"), Fact("r2c.pending", "Normal"), Fact("r2c.blind", "True")))
                .Expect("Opened at the start of round 3: no longer blinded, looking again", Expect.All(Fact("r2b.stance", "Normal"), Fact("r2b.blind", "False"), FactStarts("r2b.look", "looking (")))
                .Expect("Saves in round 1 before it shut its eyes and in round 3 with them open; none in round 2 (MM p.310)",
                    Expect.All(MarksBy(SpecialTrace.GazeSave, "shut", 2, "|stance normal|"), MarksBy(SpecialTrace.GazeAvert, "shut", 0)))
                .Build();
        }

        private static ScenarioDef ActiveStandardActionAi()
        {
            return Step13("rules/gaze-active-standard-action-ai", "An AI basilisk uses its gaze actively: a standard action at an opponent in range that does not provoke; the target saves at once (MM p.310, p.315, DR5)")
                .Covers("MM p.315", "PHB p.141")
                .MaxRounds(1)
                .Npc("bas", "basilisk", 12, 9, Control.Ai)
                .Tweak("bas", Sturdy(null))
                .Pc("target", ActorSource.Stats(() => RulesScenarios.Fighter("Target", 3)), 10, 9, Control.Idle)
                .Tweak("target", Sturdy(null))
                .Initiative("bas", "target")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Expect("The basilisk's turn is an AI turn", Expect.Controller("bas", "ai"))
                .Expect("The basilisk fixes the target with its gaze (the log line)", LogCount("fixes Target with its Petrifying Gaze", 1))
                .Expect("The target saves against the active gaze in the basilisk's turn and again at its own turn start (MM p.310)",
                    v =>
                    {
                        List<ScenarioTrace.SpecialRecord> m = v.Specials(SpecialTrace.GazeSave, "target");
                        List<ScenarioTrace.SpecialRecord> active = m.Where(r => (r.Detail ?? "").Contains("|active")).ToList();
                        TraceEvent basTurn = v.TurnsOf("bas").FirstOrDefault();
                        TraceEvent targetTurn = v.TurnsOf("target").FirstOrDefault();
                        if (basTurn == null || targetTurn == null)
                            return ExpectResult.Inconclusive("a turn is missing");
                        if (m.Count != 2 || active.Count != 1)
                            return ExpectResult.Fail("the target's saves: " + string.Join(", ", m.Select(r => r.Detail)));
                        return active[0].AfterSeq >= basTurn.Seq && active[0].AfterSeq < targetTurn.Seq
                            ? ExpectResult.Pass("active save in the basilisk's turn: " + active[0].Detail)
                            : ExpectResult.Fail("the active save is outside the basilisk's turn", active[0].AfterSeq);
                    })
                .Expect("The gaze provokes no attack of opportunity", Expect.None("aoo", e => true))
                .Expect("The basilisk makes no attack: its standard action went to the gaze", v =>
                    v.Attacks("bas").Count == 0 ? ExpectResult.Pass("no attack by the basilisk") : ExpectResult.Fail(v.Attacks("bas").Count + " attack(s) by the basilisk"))
                .Expect("Nobody is petrified (saves forced to 20)", LogCount("is turned to stone", 0))
                .Build();
        }

        private static ScenarioDef ActiveStandardActionUi()
        {
            return Step13("rules/gaze-active-standard-action-ui", "A controllable creature with a gaze uses it actively from the Monster Abilities list: a standard action at an opponent in range that does not provoke; the target saves at once (MM p.310, p.315, DR5)")
                .Covers("MM p.315", "PHB p.141")
                .MaxRounds(1)
                .Pc("gazer", ActorSource.Stats(() => RulesScenarios.Fighter("Gazer", 5)), 12, 9, Control.Ui)
                .Tweak("gazer", c =>
                {
                    Sturdy(null)(c);
                    NPCDefinition def = NPCDatabase.Get("basilisk");
                    c.ConfigureAuraAbility(def != null ? def.AuraAbility : null);
                })
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 3)), 12, 11, Control.Idle)
                .Tweak("ally", Sturdy(null))
                .Npc("foe", "goblin_warrior", 10, 9, Control.Idle)
                .Tweak("foe", Sturdy("Near Goblin"))
                .Npc("far", "goblin_warrior", 19, 9, Control.Idle)
                .Tweak("far", Sturdy("Far Goblin"))
                .Initiative("gazer", "foe", "far", "ally")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Turn("gazer", 1,
                    Step.Assert("before the gaze", ctx =>
                    {
                        CharacterController g = ctx.Get("gazer");
                        Note(ctx, "pre.std", g.Actions.HasStandardAction);
                        Note(ctx, "ally.bar", ActiveGazeActionExecutor.TargetRefusal(g, ctx.Get("ally")).Bar);
                        Note(ctx, "far.bar", ActiveGazeActionExecutor.TargetRefusal(g, ctx.Get("far")).Bar);
                        Note(ctx, "foe.ok", ActiveGazeActionExecutor.TargetRefusal(g, ctx.Get("foe")).Ok);
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.Gaze, "foe"),
                    Step.Assert("after the gaze", ctx =>
                    {
                        Note(ctx, "post.std", ctx.Get("gazer").Actions.HasStandardAction);
                        return true;
                    }))
                .Expect("The gazer's turn is a Ui turn", Expect.Controller("gazer", "ui"))
                .Expect("The Monster Abilities gaze step is done", Expect.StepStatus("gazer", 1, "MonsterAbility", 0, "done"))
                .Expect("An ally is no target (an opponent only) and a goblin 35 ft. away is out of the gaze's 30 ft.; the near goblin is a target",
                    Expect.All(Fact("ally.bar", "Target"), Fact("far.bar", "Range"), Fact("foe.ok", "True")))
                .Expect("The gaze took the standard action", Expect.All(Fact("pre.std", "True"), Fact("post.std", "False")))
                .Expect("The gazer fixes the near goblin with its gaze (the log line)", LogCount("fixes Near Goblin with its Petrifying Gaze", 1))
                .Expect("The near goblin saves against the active gaze in the gazer's turn (MM p.310)",
                    v =>
                    {
                        List<ScenarioTrace.SpecialRecord> active = v.Specials(SpecialTrace.GazeSave, "foe").Where(r => (r.Detail ?? "").Contains("|active")).ToList();
                        TraceEvent gazerTurn = v.TurnsOf("gazer").FirstOrDefault();
                        TraceEvent foeTurn = v.TurnsOf("foe").FirstOrDefault();
                        if (gazerTurn == null || foeTurn == null)
                            return ExpectResult.Inconclusive("a turn is missing");
                        if (active.Count != 1)
                            return ExpectResult.Fail(active.Count + " active save(s) by the near goblin");
                        return active[0].AfterSeq >= gazerTurn.Seq && active[0].AfterSeq < foeTurn.Seq
                            ? ExpectResult.Pass("active save in the gazer's turn: " + active[0].Detail)
                            : ExpectResult.Fail("the active save is outside the gazer's turn", active[0].AfterSeq);
                    })
                .Expect("The far goblin is never gazed at actively", v =>
                    v.Specials(SpecialTrace.GazeSave, "far").Any(r => (r.Detail ?? "").Contains("|active"))
                        ? ExpectResult.Fail("an active save by the far goblin") : ExpectResult.Pass("none"))
                .Expect("The gaze provokes no attack of opportunity", Expect.None("aoo", e => true))
                .Expect("The gazer makes no attack", v =>
                    v.Attacks("gazer").Count == 0 ? ExpectResult.Pass("no attack by the gazer") : ExpectResult.Fail(v.Attacks("gazer").Count + " attack(s) by the gazer"))
                .Build();
        }
    }
}
#endif
