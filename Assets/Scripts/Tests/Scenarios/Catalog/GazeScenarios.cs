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
    }
}
#endif
