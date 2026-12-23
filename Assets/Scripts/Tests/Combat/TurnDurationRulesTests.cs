using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;
using Tests.Utilities;

namespace Tests.Combat
{
/// <summary>
/// CMB-006 (with CMB-034 and SPL-032): durations in rounds run relative to the initiative count they began on.
/// PHB p.138 (The Combat Round): an effect that lasts a number of rounds ends just before the same initiative count
/// that it began on; the monk example there has a 1-round stun from the monk's turn last until just before the monk's
/// count in the next round, so the stunned creature loses its next turn whatever the order (most cases below use a
/// 1-round daze as a stand-in, which follows the same timing; DMG p.301, Dazed: typically 1 round). Stunning Fist
/// (PHB p.101) lasts "until just before your next action", the monk's, also when it lands on an attack of opportunity.
///
/// Checks: TurnService reports every initiative count once per round, a dead creature's too, before the turn starts,
/// and sets <see cref="TurnDurations.CurrentAnchor"/> (null at the round boundary); conditions (ConditionManager and
/// the CharacterStats fallback) and spell effects (StatusEffectManager) tick only at their anchor's count, unanchored
/// ones and ones whose anchor left the initiative order at the round boundary; re-application keeps whichever ends
/// later, for conditions and spell effects (StatusEffectManager.AddEffect with a duration, Death Knell); Stunning Fist
/// is timed from the monk; area-sustained effects (Obscuring Mist concealment, Entangle) tick at the round boundary;
/// a creature leaving the initiative order hands its durations to a neighbouring count; and the PHB p.138 example
/// played through TurnService and ConditionService as GameManager wires them.
/// Run with TurnDurationRulesTests.RunAll().
/// </summary>
public static class TurnDurationRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== TURN DURATION RULES TESTS (CMB-006) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();

        CharacterController savedAnchor = TurnDurations.CurrentAnchor;
        try
        {
            TestCountsReachedOncePerRound();
            TestConditionTicksAtAnchorCount();
            TestRoundBoundaryFallback();
            TestRefreshKeepsLaterEnd();
            TestSpellEffectsTickAtAnchorCount();
            TestSpellEffectRefreshWithDuration();
            TestStunningFistTimedFromMonk();
            TestAreaSustainedEffectsTickAtBoundary();
            TestRemovedCountHandsDurationsOn();
            TestDazeFromLaterCountCostsTheTargetItsTurn();
            TestDazeOnLaterCreatureCostsOneTurnOnly();
            TestDelayMovesTheCreature();
            TestSurpriseRound();
            TestSurprisedRollAfterSurpriseRound();
        }
        finally
        {
            TurnDurations.SetCurrentAnchor(savedAnchor);
        }

        Debug.Log($"====== Turn Duration Rules Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    private static int _nextX;

    private static CharacterController Make(string name)
    {
        _nextX += 2;
        return TestHelpers.CreateCharacter(name: name, gridPosition: new Vector2Int(_nextX % 18, 2 + (_nextX / 18) * 2));
    }

    private static void Destroy(params Object[] objects)
    {
        foreach (Object o in objects)
        {
            if (o == null) continue;
            TestHelpers.Cleanup(o is Component c ? c.gameObject : o); // out of its grid cells first (TST-058)
        }
    }

    private static TurnService MakeTurnService(out GameObject host)
    {
        host = new GameObject("TurnDurationTest_TurnService");
        return host.AddComponent<TurnService>();
    }

    private static int Remaining(CharacterController c, CombatConditionType type)
    {
        foreach (StatusEffect e in c.GetActiveConditionsDirect())
            if (ConditionRules.Normalize(e.Type) == type)
                return e.RemainingRounds;
        return 0;
    }

    private static StatusEffect Find(CharacterController c, CombatConditionType type)
    {
        foreach (StatusEffect e in c.GetActiveConditionsDirect())
            if (ConditionRules.Normalize(e.Type) == type)
                return e;
        return null;
    }

    // ── TurnService ─────────────────────────────────────────────────

    private static void TestCountsReachedOncePerRound()
    {
        CharacterController a = Make("Count A"), b = Make("Count B"), c = Make("Count C");
        TurnService turns = MakeTurnService(out GameObject host);
        var log = new List<string>();
        try
        {
            turns.OnNewRound += r => log.Add("round" + r + ":" + (TurnDurations.CurrentAnchor == null ? "null" : "set"));
            turns.OnInitiativeCountReached += ch => log.Add("count:" + ch.Stats.CharacterName);
            turns.OnTurnStarted += ch => log.Add("turn:" + ch.Stats.CharacterName + (TurnDurations.CurrentAnchor == ch ? "" : "(anchor wrong)"));

            var all = new List<CharacterController> { a, b, c };
            turns.StartCombat(all, null, _ => true, all);
            b.Stats.CurrentHP = -10; // dead after initiative: its count still comes up, its turn does not
            turns.EndTurn();
            turns.EndTurn();
            turns.StartTurnAtCurrentIndex(); // a repeated start of the same turn reports no second count
            string got = string.Join(" ", log);
            string want = "round1:null count:Count A turn:Count A count:Count B count:Count C turn:Count C round2:null count:Count A turn:Count A turn:Count A";
            Assert(got == want, "TurnService reports each initiative count once per round, a dead creature's too, before its turn, with the anchor set (PHB p.138)", "got: " + got);

            turns.EndCombat();
            Assert(TurnDurations.CurrentAnchor == null, "Ending combat clears the current duration anchor");
        }
        finally
        {
            Destroy(a, b, c, host);
        }
    }

    /// <summary>
    /// The surprise round (combat basics step 22c, CMB-028; PHB p.137-138, R7) through TurnService: with some but not all
    /// combatants aware it runs first as round 0, in which only the aware reach their counts and take turns (the unaware
    /// have not rolled initiative and are not in the order) and IsSurprised names the unaware; they roll when it ends and
    /// round 1 runs everyone (<see cref="TestSurprisedRollAfterSurpriseRound"/>). Everyone aware, no one aware, or no
    /// awareness given: no surprise round, round 1 at once; nor when the only unaware creature cannot act (unconscious). In
    /// the surprise round a creature, a lone aware one too, may delay to act after an unaware one: it acts right after that
    /// creature's turn in round 1, or loses the delayed action when its own count comes first (PHB p.160).
    /// </summary>
    private static void TestSurpriseRound()
    {
        CharacterController a = Make("Surprise A"), b = Make("Surprise B"), c = Make("Surprise C");
        TurnService turns = MakeTurnService(out GameObject host);
        var log = new List<string>();
        try
        {
            turns.OnNewRound += r => log.Add("round" + r + (turns.IsSurpriseRound ? "(surprise)" : ""));
            turns.OnInitiativeCountReached += ch => log.Add("count:" + ch.Stats.CharacterName);
            turns.OnTurnStarted += ch => log.Add("turn:" + ch.Stats.CharacterName);
            turns.OnDelayedTurnResumed += ch => log.Add("resume:" + ch.Stats.CharacterName);
            turns.OnDelayLost += ch => log.Add("lost:" + ch.Stats.CharacterName);
            var all = new List<CharacterController> { a, b, c };

            turns.StartCombat(all, null, _ => true, all, ch => ch != b);
            Assert(turns.IsSurpriseRound && turns.StartedWithSurpriseRound && turns.CurrentRound == 0,
                "Some but not all aware: the surprise round runs first, as round 0 (PHB p.137)", "round " + turns.CurrentRound);
            Assert(turns.IsSurprised(b) && !turns.IsSurprised(a) && !turns.IsSurprised(c), "IsSurprised names the unaware creature only");
            Assert(turns.GetInitiative(b) == null && turns.InitiativeOrder.Count == 2 && turns.Surprised.Count == 1,
                "The unaware creature has not rolled initiative during the surprise round (PHB p.133, DMG p.23)");
            int aRoll = turns.GetInitiative(a).Roll;
            turns.EndTurn();
            turns.EndTurn();
            Assert(!turns.IsSurpriseRound && turns.CurrentRound == 1 && !turns.IsSurprised(b) && turns.StartedWithSurpriseRound,
                "After the surprise round's last count round 1 begins and nobody is surprised any more");
            turns.EndTurn();
            turns.EndTurn();
            string got = string.Join(" ", log);
            string want = "round0(surprise) count:Surprise A turn:Surprise A count:Surprise C turn:Surprise C round1 count:Surprise A turn:Surprise A count:Surprise B turn:Surprise B count:Surprise C turn:Surprise C";
            Assert(got == want, "Only the aware act in the surprise round, with no count or turn start for the unaware; round 1 runs everyone (PHB p.137, R7)", "got: " + got);
            Assert(turns.GetInitiative(a).Roll == aRoll, "An aware creature's one roll serves the surprise round and the regular rounds (PHB p.133)");
            Assert(turns.GetInitiative(b) != null && turns.Surprised.Count == 0, "The unaware creature has rolled by round 1 (PHB p.133)");
            turns.EndCombat();
            Assert(!turns.IsSurpriseRound && !turns.IsSurprised(b), "Ending combat ends the surprise round's state");

            foreach (KeyValuePair<string, System.Func<CharacterController, bool>> kv in new Dictionary<string, System.Func<CharacterController, bool>>
                     { { "everyone aware", _ => true }, { "no one aware", _ => false }, { "no awareness given", null } })
            {
                log.Clear();
                turns.StartCombat(all, null, _ => true, all, kv.Value);
                Assert(!turns.IsSurpriseRound && !turns.StartedWithSurpriseRound && turns.CurrentRound == 1 && log.Count > 0 && log[0] == "round1",
                    "No surprise round with " + kv.Key + ": round 1 at once (PHB p.137)", string.Join(" ", log));
                turns.EndCombat();
            }

            // Every creature that can act is aware and the only unaware one cannot act (unconscious): no surprise round
            // (delegated RAW reading 2026-12-20, step 22c review); with an unaware creature that can act there still is one.
            log.Clear();
            turns.StartCombat(all, null, _ => true, all, ch => ch != b, ch => ch == b);
            Assert(!turns.IsSurpriseRound && !turns.StartedWithSurpriseRound && turns.CurrentRound == 1 && !turns.IsSurprised(b),
                "An unaware creature that cannot act neither starts nor blocks a surprise round", string.Join(" ", log));
            turns.EndCombat();
            turns.StartCombat(all, null, _ => true, all, ch => ch != b && ch != c, ch => ch == b);
            Assert(turns.IsSurpriseRound && turns.IsSurprised(b) && turns.IsSurprised(c),
                "With another unaware creature that can act there is a surprise round, and the one that cannot act is surprised too");
            turns.EndCombat();

            // A delays in the surprise round to after C; its new count stays in round 1, where B joins at its own.
            log.Clear();
            turns.StartCombat(all, null, _ => true, all, ch => ch != b);
            Assert(turns.BeginDelay(a, c), "A creature may delay in the surprise round (PHB p.160)");
            turns.EndTurn();
            turns.EndTurn();
            turns.EndTurn();
            got = string.Join(" ", log);
            want = "round0(surprise) count:Surprise A turn:Surprise A count:Surprise C turn:Surprise C resume:Surprise A round1";
            Assert(got.StartsWith(want), "A delay after an aware creature fires in the surprise round; the delayer's count is reached once", "got: " + got);
            Assert(turns.InitiativeOrder.Count == 3 && turns.GetInitiative(a).Total == turns.GetInitiative(c).Total,
                "Round 1 keeps the delayer's new count and has every creature in the order");
            turns.EndCombat();

            // The lone aware A delays to after the unaware B, which comes before it in round 1: A acts right after B.
            var bFirst = new List<CharacterController> { b, a, c };
            log.Clear();
            turns.StartCombat(all, null, _ => true, bFirst, ch => ch == a);
            Assert(DelayRules.StartRefusal(a, turns).Ok && DelayRules.TargetRefusal(a, b, turns).Ok && DelayRules.ActsNextRound(a, b, turns),
                "A lone aware creature may delay, to after an unaware one in the next round (PHB p.160)", DelayRules.StartRefusal(a, turns).Reason);
            Assert(turns.BeginDelay(a, b), "TurnService.BeginDelay accepts an unaware creature to act after");
            turns.EndTurn();
            turns.EndTurn();
            bool delayedTurn = turns.CurrentCharacter == a && turns.CurrentTurnIsDelayed;
            turns.EndTurn();
            got = string.Join(" ", log);
            want = "round0(surprise) count:Surprise A turn:Surprise A round1 count:Surprise B turn:Surprise B count:Surprise A turn:Surprise A count:Surprise C turn:Surprise C";
            Assert(got == want && delayedTurn && turns.GetInitiative(a).Total == turns.GetInitiative(b).Total,
                "The delayer acts right after the unaware creature's turn in round 1, at its count (PHB p.160)", "got: " + got);
            turns.EndCombat();

            // B comes after A in round 1: A's own count comes first and the delayed action is lost. The same when B dies or
            // leaves before it rolls (C then acts first).
            foreach (string end in new[] { "later", "dead", "gone" })
            {
                log.Clear();
                turns.StartCombat(all, null, _ => true, end == "later" ? all : new List<CharacterController> { c, b, a }, ch => ch == a);
                turns.BeginDelay(a, b);
                if (end == "dead")
                    b.Stats.CurrentHP = -10;
                else if (end == "gone")
                    turns.RemoveFromInitiative(b);
                turns.EndTurn();
                if (end != "later")
                    turns.EndTurn();
                b.Stats.CurrentHP = b.Stats.TotalMaxHP;
                got = string.Join(" ", log);
                want = "round0(surprise) count:Surprise A turn:Surprise A round1 " + (end == "later" ? "" : "count:Surprise C turn:Surprise C ") + "count:Surprise A lost:Surprise A turn:Surprise A";
                Assert(got == want && !turns.CurrentTurnIsDelayed && !turns.IsDelaying(a),
                    "The delay after an unaware creature is lost at the delayer's own count (PHB p.160): " + end, "got: " + got);
                turns.EndCombat();
            }

            // The only aware creature leaves at its own count, before its turn: round 1 still comes for the unaware.
            log.Clear();
            System.Action<CharacterController> leaveAtCount = ch => { if (ch == a) turns.RemoveFromInitiative(a); };
            turns.OnInitiativeCountReached += leaveAtCount;
            turns.StartCombat(all, null, _ => true, all, ch => ch == a);
            turns.OnInitiativeCountReached -= leaveAtCount;
            got = string.Join(" ", log);
            want = "round0(surprise) count:Surprise A round1 count:Surprise B turn:Surprise B";
            Assert(got == want && turns.IsCombatActive, "An order emptied at a count of the surprise round goes on to round 1", "got: " + got);
            turns.EndCombat();

            // The only aware creature is gone before the surprise round ends: round 1 still comes for the unaware.
            log.Clear();
            turns.StartCombat(all, null, _ => true, all, ch => ch == a);
            turns.RemoveFromInitiative(a);
            Assert(turns.IsCombatActive, "The aware side leaving the order in the surprise round does not end the combat");
            turns.EndTurn();
            got = string.Join(" ", log);
            want = "round0(surprise) count:Surprise A turn:Surprise A round1 count:Surprise B turn:Surprise B";
            Assert(got == want, "Then round 1 begins with the unaware", "got: " + got);
            turns.EndCombat();

            // An unaware creature that dies in the surprise round never rolls; the only aware one dead too does not stop round 1.
            log.Clear();
            turns.StartCombat(all, null, _ => true, all, ch => ch == a);
            a.Stats.CurrentHP = -10;
            b.Stats.CurrentHP = -10;
            turns.EndTurn();
            Assert(turns.IsCombatActive && turns.CurrentRound == 1 && turns.CurrentCharacter == c && turns.GetInitiative(b) == null,
                "The dead do not roll after the surprise round; the living unaware creature acts in round 1", string.Join(" ", log));
            turns.EndCombat();
        }
        finally
        {
            Destroy(a, b, c, host);
        }
    }

    /// <summary>
    /// The unaware roll initiative after the surprise round with the modifier they have then (PHB p.133 step 3; DMG p.23):
    /// one deafened during it takes the -4 on that roll (PHB p.307), and each joins the order at its total, while the aware
    /// keep the rolls they made before it. No forced order here, so the totals alone place everyone.
    /// </summary>
    private static void TestSurprisedRollAfterSurpriseRound()
    {
        CharacterController a = Make("Late A"), b = Make("Late B"), c = Make("Late C"), d = Make("Late D");
        TurnService turns = MakeTurnService(out GameObject host);
        try
        {
            var all = new List<CharacterController> { a, b, c, d };
            int normal = b.Stats.InitiativeModifier;
            bool sorted = true, keptRolls = true, modifiers = true;
            string bad = "";
            for (int i = 0; i < 40; i++)
            {
                turns.StartCombat(all, null, _ => true, null, ch => ch == a || ch == d);
                int aTotal = turns.GetInitiative(a).Total, dTotal = turns.GetInitiative(d).Total;
                b.ApplyConditionDirect(CombatConditionType.Deafened, 5, "TurnDurationRulesTests");
                turns.EndTurn();
                turns.EndTurn();
                modifiers &= turns.GetInitiative(b).Modifier == normal - 4 && turns.GetInitiative(c).Modifier == normal;
                keptRolls &= turns.GetInitiative(a).Total == aTotal && turns.GetInitiative(d).Total == dTotal;
                for (int k = 1; k < turns.InitiativeOrder.Count; k++)
                {
                    TurnService.InitiativeEntry hi = turns.InitiativeOrder[k - 1], lo = turns.InitiativeOrder[k];
                    if (hi.Total < lo.Total || (hi.Total == lo.Total && hi.Modifier < lo.Modifier))
                    {
                        sorted = false;
                        bad = turns.GetInitiativeOrderString();
                    }
                }
                sorted &= turns.InitiativeOrder.Count == 4 && turns.CurrentCharacter == turns.InitiativeOrder[0].Character;
                turns.EndCombat();
                b.RemoveConditionDirect(CombatConditionType.Deafened);
            }
            Assert(modifiers, "A creature deafened in the surprise round rolls initiative after it with the -4 (PHB p.133, p.307)");
            Assert(keptRolls, "The aware keep the initiative they rolled before the surprise round (PHB p.133)");
            Assert(sorted, "The unaware join the order by total, then modifier, and round 1 starts at its top (PHB p.136)", bad);
        }
        finally
        {
            Destroy(a, b, c, d, host);
        }
    }

    /// <summary>
    /// Delay (combat basics step 15, PHB p.160, R3) through TurnService: the delayer acts right after the creature it
    /// named, keeps its d20 and takes that count; its count is reached once a round (no second tick when its delayed turn
    /// resumes in the same round); a delay past the creatures that already acted is taken next round as a full turn (the
    /// count rises); a delay "until my next turn" is lost at its own count; a creature whose count passes (dead) still
    /// lets the delayer act.
    /// </summary>
    private static void TestDelayMovesTheCreature()
    {
        CharacterController a = Make("Delay A"), b = Make("Delay B"), c = Make("Delay C"), d = Make("Delay D");
        try
        {
            // Same round: B delays after C.
            string got = DelayLog(new List<CharacterController> { a, b, c }, (turns, step) =>
            {
                if (step == 1)
                    Assert(turns.BeginDelay(b, c), "TurnService.BeginDelay accepts the creature whose turn it is");
                if (step == 1)
                    Assert(!turns.BeginDelay(a, c), "TurnService.BeginDelay refuses a creature whose turn it is not");
            }, 6, out TurnService.InitiativeEntry bEntry, out int bRoll, out int cTotal);
            string want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C turn:Delay C resume:Delay B round2 count:Delay A turn:Delay A count:Delay C turn:Delay C count:Delay B turn:Delay B";
            Assert(got == want, "A delayer acts right after the creature it named, its count reached once that round, and keeps its new place next round (PHB p.160)", "got: " + got);
            Assert(bEntry != null && bEntry.Roll == bRoll && bEntry.Total == cTotal, "The moved entry keeps its d20 and takes the count it acted on (PHB p.160)",
                bEntry == null ? "no entry" : $"roll {bEntry.Roll} (was {bRoll}), total {bEntry.Total} (want {cTotal})");

            // Into the next round: B delays after A, which already acted.
            got = DelayLog(new List<CharacterController> { a, b, c }, (turns, step) =>
            {
                if (step == 1) turns.BeginDelay(b, a);
            }, 4, out _, out _, out _);
            want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C turn:Delay C round2 count:Delay A turn:Delay A close:Delay B count:Delay B turn:Delay B(delayed)";
            Assert(got == want, "A delay after a creature that already acted is the next round's delayed turn, a full turn at the new count, its suspended round-1 turn closed first (PHB p.160, step 15 review)", "got: " + got);

            // Lost: B waits until its own next count.
            got = DelayLog(new List<CharacterController> { a, b, c }, (turns, step) =>
            {
                if (step == 1) turns.BeginDelay(b, b);
            }, 4, out _, out _, out _);
            want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C turn:Delay C round2 count:Delay A turn:Delay A close:Delay B count:Delay B lost:Delay B turn:Delay B";
            Assert(got == want, "A delayer whose own count comes first loses the delayed action and takes its regular turn, its suspended turn closed before its count (PHB p.160, step 15 review)", "got: " + got);

            // The named creature is dead: its count passes and the delayer acts there.
            got = DelayLog(new List<CharacterController> { a, b, c }, (turns, step) =>
            {
                if (step == 1) { turns.BeginDelay(b, c); c.Stats.CurrentHP = -10; }
            }, 2, out _, out _, out _);
            c.Stats.CurrentHP = c.Stats.MaxHP;
            want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C resume:Delay B";
            Assert(got == want, "A delayer still acts when the creature it named cannot act: that creature's count passes", "got: " + got);

            // The named creature leaves the order after it acted (B delayed after A for the next round; A leaves on C's turn):
            // B keeps its place, the start of round 2 before its own count, not the next turn boundary of round 1 (step 15 review).
            got = DelayLog(new List<CharacterController> { a, b, c, d }, (turns, step) =>
            {
                if (step == 1) turns.BeginDelay(b, a);
                if (step == 2) turns.RemoveFromInitiative(a);
            }, 5, out _, out _, out _);
            want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C turn:Delay C count:Delay D turn:Delay D round2 close:Delay B count:Delay B turn:Delay B(delayed) count:Delay C turn:Delay C";
            Assert(got == want, "A delayer whose named creature left the order keeps the chosen place (next round): its delayed turn is round 2's, at that place (PHB p.160)", "got: " + got);

            // The named creature, the last of the order, leaves before it acts (B delayed after D this round; D leaves on C's
            // turn): B acts at the end of round 1, a resumed turn, and holds the last place in round 2.
            got = DelayLog(new List<CharacterController> { a, b, c, d }, (turns, step) =>
            {
                if (step == 1) turns.BeginDelay(b, d);
                if (step == 2) turns.RemoveFromInitiative(d);
            }, 6, out _, out _, out _);
            want = "round1 count:Delay A turn:Delay A count:Delay B turn:Delay B count:Delay C turn:Delay C resume:Delay B round2 count:Delay A turn:Delay A count:Delay C turn:Delay C count:Delay B turn:Delay B";
            Assert(got == want, "A delayer whose named creature, the last, left before acting acts at the end of that round (PHB p.160)", "got: " + got);

            // A quickened spell is an action of the turn (a free action that sets only its once-a-round flag): no delay after it.
            SpellcastingComponent sc = b.gameObject.AddComponent<SpellcastingComponent>();
            Assert(!DelayRules.HasActedThisTurn(b), "A creature that has done nothing this turn has not acted");
            sc.HasCastQuickenedSpellThisRound = true;
            Assert(DelayRules.HasActedThisTurn(b), "A creature that cast a quickened spell this turn has acted: it may not delay (PHB p.160, step 15 review)");
            sc.HasCastQuickenedSpellThisRound = false;
            Object.DestroyImmediate(sc);
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(a, b, c, d);
        }
    }

    /// <summary>
    /// Starts combat with <paramref name="order"/> and ends <paramref name="endTurns"/> turns, calling
    /// <paramref name="atTurn"/> with the turn's index before each end; returns the event log, with B's entry, its d20
    /// before and C's count at the end.
    /// </summary>
    private static string DelayLog(List<CharacterController> order, System.Action<TurnService, int> atTurn, int endTurns,
        out TurnService.InitiativeEntry bEntry, out int bRoll, out int cTotal)
    {
        TurnService turns = MakeTurnService(out GameObject host);
        var log = new List<string>();
        try
        {
            turns.OnNewRound += r => log.Add("round" + r);
            turns.OnInitiativeCountReached += ch => log.Add("count:" + ch.Stats.CharacterName);
            turns.OnTurnStarted += ch => log.Add("turn:" + ch.Stats.CharacterName + (turns.CurrentTurnIsDelayed ? "(delayed)" : ""));
            turns.OnDelayedTurnResumed += ch => log.Add("resume:" + ch.Stats.CharacterName);
            turns.OnDelayLost += ch => log.Add("lost:" + ch.Stats.CharacterName);
            turns.OnSuspendedTurnClosing += (ch, r) => log.Add("close:" + ch.Stats.CharacterName);
            turns.StartCombat(order, null, _ => true, order);
            bRoll = turns.GetInitiative(order[1]).Roll;
            for (int i = 0; i < endTurns; i++)
            {
                atTurn(turns, i);
                turns.EndTurn();
            }
            bEntry = turns.GetInitiative(order[1]);
            cTotal = turns.GetInitiative(order[2]).Total;
            turns.EndCombat();
            return string.Join(" ", log);
        }
        finally
        {
            Destroy(host);
        }
    }

    // ── Conditions ──────────────────────────────────────────────────

    private static void TestConditionTicksAtAnchorCount()
    {
        CharacterController monk = Make("Anchor Monk"), target = Make("Anchor Target");
        try
        {
            TurnDurations.SetCurrentAnchor(monk);
            target.ApplyConditionDirect(CombatConditionType.Dazed, 1, "Daze");
            StatusEffect daze1 = Find(target, CombatConditionType.Dazed);
            Assert(daze1 != null && daze1.DurationAnchor == monk, "A condition records the current initiative count's creature as its anchor (ConditionManager)");

            target.TickConditionsDirect(x => TurnDurations.TicksAtCount(x, target));
            Assert(Remaining(target, CombatConditionType.Dazed) == 1, "The target's own count does not tick a condition anchored to the monk");

            target.TickConditionsDirect(x => TurnDurations.TicksAtRoundBoundary(x, ch => ch == monk || ch == target));
            Assert(Remaining(target, CombatConditionType.Dazed) == 1, "The round boundary does not tick a condition whose anchor is in the initiative order");

            List<StatusEffect> expired = target.TickConditionsDirect(x => TurnDurations.TicksAtCount(x, monk));
            Assert(expired.Count == 1 && Find(target, CombatConditionType.Dazed) == null, "A 1-round daze ends at the monk's next count (PHB p.138)");

            // The CharacterStats fallback (a controller without ConditionManager) keeps the same anchor rules.
            var stats = TestHelpers.CreateStats("Fallback Target");
            stats.ApplyCondition(CombatConditionType.Dazed, 2, "Daze");
            StatusEffect daze = stats.ActiveConditions.Find(e => e.Type == CombatConditionType.Dazed);
            Assert(daze != null && daze.DurationAnchor == monk, "The CharacterStats condition fallback records the anchor too");
            stats.TickConditions(x => TurnDurations.TicksAtCount(x, target));
            stats.TickConditions(x => TurnDurations.TicksAtCount(x, monk));
            Assert(daze != null && daze.RemainingRounds == 1, "The CharacterStats fallback ticks only at the anchor's count");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(monk, target);
        }
    }

    private static void TestRoundBoundaryFallback()
    {
        CharacterController gone = Make("Gone Caster"), target = Make("Boundary Target");
        try
        {
            TurnDurations.ClearCurrentAnchor();
            target.ApplyConditionDirect(CombatConditionType.Shaken, 1, "Out of combat");
            TurnDurations.SetCurrentAnchor(gone);
            target.ApplyConditionDirect(CombatConditionType.Dazzled, 1, "Gone caster");
            TurnDurations.ClearCurrentAnchor();

            System.Func<CharacterController, bool> inInitiative = ch => ch == target; // the caster left the order
            target.TickConditionsDirect(x => TurnDurations.TicksAtCount(x, target));
            Assert(Find(target, CombatConditionType.Shaken) != null, "An unanchored condition does not tick at a creature's count");
            target.TickConditionsDirect(x => TurnDurations.TicksAtRoundBoundary(x, inInitiative));
            Assert(Find(target, CombatConditionType.Shaken) == null, "An unanchored condition (applied out of combat or at the round boundary) ticks at the round boundary");
            Assert(Find(target, CombatConditionType.Dazzled) == null, "A condition whose anchor left the initiative order ticks at the round boundary");
            Assert(TurnDurations.TicksAtRoundBoundary(gone, null), "Without an initiative order every duration ticks at the round boundary");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(gone, target);
        }
    }

    private static void TestRefreshKeepsLaterEnd()
    {
        CharacterController first = Make("Refresh First"), second = Make("Refresh Second"), target = Make("Refresh Target");
        try
        {
            TurnDurations.SetCurrentAnchor(first);
            target.ApplyConditionDirect(CombatConditionType.Shaken, 2, "Fear");
            TurnDurations.SetCurrentAnchor(second);
            target.ApplyConditionDirect(CombatConditionType.Shaken, 2, "Fear");
            StatusEffect shaken = Find(target, CombatConditionType.Shaken);
            Assert(shaken != null && shaken.RemainingRounds == 2 && shaken.DurationAnchor == second,
                "Re-applying an equal count from a later initiative count takes the later anchor (it ends no earlier)");

            TurnDurations.SetCurrentAnchor(first);
            target.ApplyConditionDirect(CombatConditionType.Shaken, 1, "Fear");
            Assert(shaken != null && shaken.RemainingRounds == 2 && shaken.DurationAnchor == second,
                "A shorter re-application leaves the longer condition and its anchor");

            TurnDurations.ClearCurrentAnchor();
            target.ApplyConditionDirect(CombatConditionType.Shaken, 3, "Fear");
            Assert(shaken != null && shaken.RemainingRounds == 3 && shaken.DurationAnchor == null,
                "A longer re-application takes its rounds and its anchor");

            TurnDurations.SetCurrentAnchor(first);
            target.ApplyConditionDirect(CombatConditionType.Prone, -1, "Trip");
            target.ApplyConditionDirect(CombatConditionType.Prone, 1, "Gust of Wind");
            Assert(Remaining(target, CombatConditionType.Prone) == -1, "An indefinite condition stays indefinite when re-applied with a count");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(first, second, target);
        }
    }

    // ── Spell effects (CMB-034, SPL-032) ────────────────────────────

    private static void TestSpellEffectsTickAtAnchorCount()
    {
        CharacterController caster = Make("Bless Caster"), other = Make("Bless Other"), ally = Make("Bless Ally");
        try
        {
            StatusEffectManager mgr = ally.GetComponent<StatusEffectManager>();
            if (mgr == null)
                mgr = ally.gameObject.AddComponent<StatusEffectManager>();
            mgr.Init(ally.Stats);
            TurnDurations.SetCurrentAnchor(caster);
            ActiveSpellEffect bless = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Bless Caster", 1);
            Assert(bless != null && bless.DurationAnchor == caster, "A spell effect records its caster's count as its anchor");
            if (bless == null)
                return;

            bless.RemainingRounds = 1;
            mgr.TickEffects(x => TurnDurations.TicksAtCount(x, other));
            mgr.TickEffects(x => TurnDurations.TicksAtCount(x, ally));
            Assert(mgr.HasEffect(SpellNames.BLESS), "A 1-round spell effect survives every other creature's count");
            mgr.TickEffects(x => TurnDurations.TicksAtCount(x, caster));
            Assert(!mgr.HasEffect(SpellNames.BLESS), "A 1-round spell effect ends at its caster's next count (PHB p.138)");

            TurnDurations.SetCurrentAnchor(caster);
            ActiveSpellEffect first = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Bless Caster", 1);
            TurnDurations.SetCurrentAnchor(other);
            ActiveSpellEffect recast = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Bless Other", 1);
            Assert(first != null && recast == null && first.DurationAnchor == other,
                "An equal-duration recast keeps the existing effect, timed from the later count");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(caster, other, ally);
        }
    }

    private static void TestSpellEffectRefreshWithDuration()
    {
        CharacterController first = Make("Recast First"), second = Make("Recast Second"), target = Make("Recast Target");
        try
        {
            StatusEffectManager mgr = target.GetComponent<StatusEffectManager>();
            if (mgr == null)
                mgr = target.gameObject.AddComponent<StatusEffectManager>();
            mgr.Init(target.Stats);

            TurnDurations.SetCurrentAnchor(first);
            ActiveSpellEffect bless = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Recast First", 1, 3);
            Assert(bless != null && bless.RemainingRounds == 3 && bless.DurationAnchor == first,
                "AddEffect with a duration sets it before the same-spell comparison");

            TurnDurations.SetCurrentAnchor(second);
            ActiveSpellEffect equal = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Recast Second", 1, 3);
            Assert(equal == null && bless != null && bless.RemainingRounds == 3 && bless.DurationAnchor == second,
                "An equal-duration recast from a later count keeps the effect, timed from the later count");

            TurnDurations.SetCurrentAnchor(first);
            ActiveSpellEffect shorter = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Recast First", 1, 2);
            Assert(shorter == null && bless != null && bless.RemainingRounds == 3 && bless.DurationAnchor == second,
                "A shorter recast leaves the effect and its anchor (the caller's duration is compared, not the spell's default)");

            ActiveSpellEffect longer = mgr.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Recast First", 1, 5);
            Assert(longer != null && longer.RemainingRounds == 5 && longer.DurationAnchor == first && !mgr.ActiveEffects.Contains(bless),
                "A longer recast replaces the effect with its own duration and anchor");

            // Death Knell's recast keeps the later end through the same rule (PHB p.217).
            StatusEffectManager firstMgr = first.GetComponent<StatusEffectManager>();
            if (firstMgr == null)
                firstMgr = first.gameObject.AddComponent<StatusEffectManager>();
            firstMgr.Init(first.Stats);
            SpellData knell = SpellDatabase.GetSpell(SpellNames.DEATH_KNELL).Clone();
            TurnDurations.SetCurrentAnchor(first);
            EffectService.ApplyDeathKnellBonus(first, knell, 1, 10, 5);
            ActiveSpellEffect knellEffect = firstMgr.ActiveEffects.Find(e => e.Spell != null && e.Spell.SpellId == SpellNames.DEATH_KNELL);
            TurnDurations.SetCurrentAnchor(second);
            EffectService.ApplyDeathKnellBonus(first, knell, 1, 10, 5);
            Assert(knellEffect != null && knellEffect.RemainingRounds == 10 && knellEffect.DurationAnchor == second && first.Stats.DeathKnellRoundsRemaining == 10,
                "A Death Knell recast of equal duration is timed from the later casting");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(first, second, target);
        }
    }

    private static void TestStunningFistTimedFromMonk()
    {
        CharacterController monk = TestHelpers.CreateCharacter(name: "Fist Monk", characterClass: "Monk", wis: 60, gridPosition: new Vector2Int(16, 16));
        CharacterController provoker = TestHelpers.CreateCharacter(name: "Fist Provoker", con: 1, gridPosition: new Vector2Int(17, 16));
        try
        {
            monk.Stats.Feats.Add("Stunning Fist");
            monk.Stats.StunningFistUsesRemaining = 1;

            // An attack of opportunity during the provoker's turn: the provoker's count is current.
            TurnDurations.SetCurrentAnchor(provoker);
            bool stunned = FeatManager.TryApplyStunningFist(monk.Stats, provoker, monk);
            StatusEffect stun = Find(provoker, CombatConditionType.Stunned);
            Assert(stunned && stun != null && stun.DurationAnchor == monk,
                "Stunning Fist on an attack of opportunity is timed from the monk's count (PHB p.101)",
                "stunned=" + stunned + " anchor=" + (stun != null && stun.DurationAnchor != null ? stun.DurationAnchor.Stats.CharacterName : "null"));
            Assert(TurnDurations.CurrentAnchor == provoker, "The explicit anchor scope gives back the current count");

            provoker.TickConditionsDirect(x => TurnDurations.TicksAtCount(x, provoker));
            Assert(Find(provoker, CombatConditionType.Stunned) != null, "The provoker's own count does not end the stun");
            provoker.TickConditionsDirect(x => TurnDurations.TicksAtCount(x, monk));
            Assert(Find(provoker, CombatConditionType.Stunned) == null, "The stun ends just before the monk's next action (PHB p.101)");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(monk, provoker);
        }
    }

    private static void TestAreaSustainedEffectsTickAtBoundary()
    {
        CharacterController caster = Make("Mist Caster"), inside = Make("Mist Inside");
        var mistHost = new GameObject("TurnDurationTest_Mist");
        var entangleHost = new GameObject("TurnDurationTest_Entangle");
        try
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            ObscuringMistAreaEffect mist = mistHost.AddComponent<ObscuringMistAreaEffect>();
            mist.Caster = caster;

            TurnDurations.SetCurrentAnchor(caster); // cast on the caster's turn
            typeof(ObscuringMistAreaEffect).GetMethod("OnCreatureEntersArea", flags).Invoke(mist, new object[] { inside, true });
            StatusEffectManager mgr = inside.StatusEffectManager;
            ActiveSpellEffect conceal = mgr != null ? mgr.ActiveEffects.Find(e => e.SourceAreaEffect == mist) : null;
            Assert(conceal != null && conceal.DurationAnchor == null, "Obscuring Mist concealment has no anchor: the area renews it at the round boundary");

            if (mgr != null)
                mgr.TickEffects(x => TurnDurations.TicksAtCount(x, caster));
            Assert(conceal != null && mgr.ActiveEffects.Contains(conceal) && inside.GetMissChance() > 0,
                "The concealment holds through the caster's next count (CMB-006)");

            TurnDurations.ClearCurrentAnchor();
            if (mgr != null)
                mgr.TickEffects(x => TurnDurations.TicksAtRoundBoundary(x, ch => true));
            typeof(ObscuringMistAreaEffect).GetMethod("OnCreatureInAreaAtRoundStart", flags).Invoke(mist, new object[] { inside });
            Assert(mgr != null && mgr.ActiveEffects.Exists(e => e.SourceAreaEffect == mist && e.DurationAnchor == null && e.RemainingRounds == 1),
                "At the round boundary the concealment ticks and the area renews it");

            EntangleAreaEffect entangle = entangleHost.AddComponent<EntangleAreaEffect>();
            entangle.Caster = caster;
            entangle.SaveDC = 100; // the Reflex save always fails
            TurnDurations.SetCurrentAnchor(caster);
            typeof(EntangleAreaEffect).GetMethod("OnCreatureEntersArea", flags).Invoke(entangle, new object[] { inside, true });
            StatusEffect entangled = Find(inside, CombatConditionType.Entangled);
            Assert(entangled != null && entangled.DurationAnchor == null && TurnDurations.CurrentAnchor == caster,
                "Entangle's 1-round condition ticks at the round boundary, where the area re-checks it");
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(mistHost, entangleHost, caster, inside);
        }
    }

    private static void TestRemovedCountHandsDurationsOn()
    {
        CharacterController a = Make("Order A"), summon = Make("Order Summon"), b = Make("Order B"), target = Make("Order Target");
        try
        {
            var abs = new List<CharacterController> { a, summon, b };
            string got = HeirOf(abs, 2, summon, target, out int moved);
            StatusEffect shaken = Find(target, CombatConditionType.Shaken);
            Assert(got == "Order B" && moved == 1 && shaken != null && shaken.DurationAnchor == b,
                "A count removed after it came up this round hands its durations to the next count, also reached (PHB p.138)", got);
            got = HeirOf(abs, 0, summon, target, out _);
            Assert(got == "Order B", "A count removed before it came up hands its durations to the next count, still to come this round", got);
            got = HeirOf(abs, 1, summon, target, out _);
            Assert(got == "Order A", "A count removed during its own turn hands its durations to the previous count", got);
            got = HeirOf(new List<CharacterController> { a, b, summon }, 0, summon, target, out _);
            Assert(got == "boundary", "The last count removed before it came up hands its durations to the round boundary", got);
        }
        finally
        {
            TurnDurations.ClearCurrentAnchor();
            Destroy(a, summon, b, target);
        }
    }

    /// <summary>
    /// Starts combat with <paramref name="order"/>, ends <paramref name="endTurns"/> turns, gives <paramref name="target"/>
    /// a 2-round Shaken anchored to <paramref name="removed"/>, removes it from the order and re-anchors as GameManager
    /// does. Returns the heir's name, "boundary" or "none".
    /// </summary>
    private static string HeirOf(List<CharacterController> order, int endTurns, CharacterController removed, CharacterController target, out int moved)
    {
        TurnService turns = MakeTurnService(out GameObject host);
        CharacterController heir = null;
        bool raised = false;
        int movedCount = 0;
        try
        {
            turns.OnInitiativeCountRemoved += (gone, h) =>
            {
                raised = true;
                heir = h;
                movedCount = TurnDurations.Reanchor(new List<CharacterController> { target }, gone, h);
            };
            turns.StartCombat(order, null, _ => true, order);
            for (int i = 0; i < endTurns; i++)
                turns.EndTurn();

            target.RemoveConditionDirect(CombatConditionType.Shaken);
            using (TurnDurations.Anchor(removed))
                target.ApplyConditionDirect(CombatConditionType.Shaken, 2, "Summon");
            turns.RemoveFromInitiative(removed);
            turns.EndCombat();
        }
        finally
        {
            Destroy(host);
        }
        moved = movedCount;
        return !raised ? "none" : heir == null ? "boundary" : heir.Stats.CharacterName;
    }

    // ── PHB p.138 example through TurnService and ConditionService ──

    /// <summary>
    /// Plays rounds with <paramref name="order"/> (forced initiative) through TurnService and a ConditionService wired
    /// as GameManager wires them; <paramref name="onTurn"/> runs at each turn start with (character, round) after the
    /// count's ticks. Returns the turn log "round:name:dazed|free" of every turn start.
    /// </summary>
    private static List<string> Play(List<CharacterController> order, int rounds, CharacterController watched, System.Action<ConditionService, CharacterController, int> onTurn)
    {
        var log = new List<string>();
        TurnService turns = MakeTurnService(out GameObject host);
        ConditionService service = host.AddComponent<ConditionService>();
        try
        {
            service.Initialize(() => order);
            turns.OnNewRound += _ => service.OnRoundBoundary(a => TurnDurations.TicksAtRoundBoundary(a, ch => turns.GetInitiative(ch) != null));
            turns.OnInitiativeCountReached += service.OnInitiativeCountReached;
            turns.OnTurnStarted += ch =>
            {
                service.OnTurnStart(ch);
                log.Add(turns.CurrentRound + ":" + ch.Stats.CharacterName + ":" + (watched.HasConditionDirect(CombatConditionType.Dazed) ? "dazed" : "free"));
                onTurn(service, ch, turns.CurrentRound);
            };

            turns.StartCombat(order, null, _ => true, order);
            int guard = 0;
            while (turns.IsCombatActive && turns.CurrentRound <= rounds && guard++ < 50)
                turns.EndTurn();
            turns.EndCombat();
        }
        finally
        {
            Destroy(host);
        }
        return log;
    }

    private static void TestDazeFromLaterCountCostsTheTargetItsTurn()
    {
        CharacterController target = Make("Early Target"), monk = Make("Late Monk");
        try
        {
            List<string> log = Play(new List<CharacterController> { target, monk }, 2, target, (svc, ch, round) =>
            {
                if (ch == monk && round == 1)
                    svc.ApplyCondition(target, CombatConditionType.Dazed, 1, monk, sourceNameOverride: "Daze");
            });
            string got = string.Join(" ", log);
            Assert(log.Contains("2:Early Target:dazed"),
                "A 1-round daze from a later count still holds at the target's next turn: the target loses that turn (PHB p.138, CMB-006)", got);
            Assert(log.Contains("2:Late Monk:free"),
                "The daze ends just before the monk's count in the next round (PHB p.138)", got);
        }
        finally
        {
            Destroy(target, monk);
        }
    }

    private static void TestDazeOnLaterCreatureCostsOneTurnOnly()
    {
        CharacterController monk = Make("Early Monk"), target = Make("Late Target");
        try
        {
            List<string> log = Play(new List<CharacterController> { monk, target }, 2, target, (svc, ch, round) =>
            {
                if (ch == monk && round == 1)
                    svc.ApplyCondition(target, CombatConditionType.Dazed, 1, monk, sourceNameOverride: "Daze");
            });
            string got = string.Join(" ", log);
            Assert(log.Contains("1:Late Target:dazed") && log.Contains("2:Early Monk:free") && log.Contains("2:Late Target:free"),
                "A 1-round daze on a creature later in the order costs it the round-1 turn only (PHB p.138)", got);
        }
        finally
        {
            Destroy(monk, target);
        }
    }
}
}
