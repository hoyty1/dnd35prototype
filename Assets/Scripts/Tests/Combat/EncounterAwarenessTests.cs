using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;
using Tests.Utilities;

namespace Tests.Combat
{
/// <summary>
/// Combat basics step 22b (CMB-028, the awareness part; R8, R9, D6-D8; the owner's Q5 answer, 2026-12-02): awareness at
/// the battle start by hearing, <see cref="EncounterAwareness.Decide"/>. Rules checked: PHB p.78 (Listen: a Move Silently
/// result can replace the DC, +1 per 10 ft), PHB p.79 (Move Silently, armor check penalty), PHB p.307 (deafened: every
/// Listen check fails), PHB p.279 (Silence: no noise issues from or enters the area), MM p.108 (hive mind), D7 (a creature
/// with an Intelligence score moves quietly, a mindless one has DC 0) and R9 (the distance between the starting spaces,
/// batch 16's 3D creature distance).
///
/// The checks are given by a fixed table (no dice), except where noted: the DC and its tie, the distance term (on the
/// ground and in the air), a mindless mover, a deafened and a silenced listener, a silenced mover, the hive mind (and a
/// formian of the other side), the named opponent and the heard count, the dice order (every Move Silently before any
/// Listen), the scripted list (no checks, no lines), the result's All/None/Some, the full plate's armor check penalty
/// on Move Silently, negative Move Silently and Listen results (PHB p.64: the tie hears), an incorporeal mover (MM p.311)
/// and unconscious or magically asleep creatures (DMG p.301; delegated reading 2026-12-20). Step 22d (the owner's decision
/// of 2026-12-21, "share awareness"; DMG p.22-23, PHB p.137): one hearer warns its side (a mindless ally included), nobody
/// hears, both sides have a hearer (no surprise case), an unconscious or asleep ally stays unaware, a deafened or silenced
/// ally is warned, a scripted list is not shared, and the dice order is unchanged. Batch 17 step 10 (DR30, DR34, DR35): scent and tremorsense at the
/// start, a warner aware by scent, and creatures that wait, found by Spot, one of whose finders warns its side. Play only (CharacterController.Init, TST-009). Run with EncounterAwarenessTests.RunAll().
/// </summary>
public static class EncounterAwarenessTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== ENCOUNTER AWARENESS TESTS (combat basics step 22b, CMB-028) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();

        TestDcAndTie();
        TestDistanceTerm();
        TestDistanceInTheAir();
        TestMindlessMoverDcZero();
        TestDeafenedListener();
        TestSilence();
        TestHiveMind();
        TestNamedAndHeardCount();
        TestDiceOrder();
        TestScriptedList();
        TestResultSummary();
        TestFullPlateMoveSilently();
        TestNegativeResults();
        TestIncorporealMover();
        TestUnconsciousAndAsleep();
        TestOneHearerWarnsSide();
        TestNobodyHears();
        TestBothSidesHearNoSurprise();
        TestUnconsciousAllyNotWarned();
        TestDeafenedAndSilencedAllyWarned();
        TestScriptedListNotShared();
        TestSharingDiceOrder();
        TestScentWarnsSide();
        TestTremorsense();
        TestWaitingCreatureSpotted();

        Debug.Log($"====== Encounter Awareness Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController Make(string name, int x, int y, CharacterTeam team, int intelligence = 10)
    {
        CharacterController c = TestHelpers.CreateCharacter(name: name, characterClass: "Fighter", level: 1, intelligence: intelligence,
            gridPosition: new Vector2Int(x, y));
        c.SetTeam(team);
        return c;
    }

    /// <summary>Takes each creature out of its grid cells, then destroys it, so a later suite finds the cells free (TST-058).</summary>
    private static void Destroy(params CharacterController[] cs) => TestHelpers.DestroyCharacters(cs);

    /// <summary>A fixed table of check results by (creature, skill), recording every call in order.</summary>
    private sealed class Table
    {
        public readonly Dictionary<string, int> Results = new Dictionary<string, int>();
        public readonly List<string> Calls = new List<string>();

        public Table Set(CharacterController c, string skill, int total) { Results[c.Stats.CharacterName + "|" + skill] = total; return this; }

        public bool Check(CharacterController c, string skill, string ctx, out int total)
        {
            Calls.Add(c.Stats.CharacterName + "|" + skill + "|" + ctx);
            total = Results.TryGetValue(c.Stats.CharacterName + "|" + skill, out int v) ? v : 10;
            return true;
        }
    }

    /// <summary>The line as open information draws it (batch 17 step 22d tags what fair information hides; PartyLogTests covers that).</summary>
    private static string Text(AwarenessEntry e) => PartyLog.Plain(e?.Line);

    private static EncounterAwarenessResult Decide(Table t, params CharacterController[] all)
        => EncounterAwareness.Decide(new List<CharacterController>(all), t.Check);

    // ── The DC ──────────────────────────────────────────────────────

    private static void TestDcAndTie()
    {
        // 9 squares apart on the ground: 45 ft, +4 (PHB p.78).
        CharacterController listener = Make("EA Listener", 2, 10, CharacterTeam.Player);
        CharacterController mover = Make("EA Mover", 11, 10, CharacterTeam.Enemy);
        try
        {
            Assert(EncounterAwareness.DistanceFeet(listener, mover) == 45, "Setup: spaces 9 squares apart are 45 ft",
                EncounterAwareness.DistanceFeet(listener, mover) + " ft");
            // 45 ft -> +4. DC = Move Silently 12 + 4 = 16.
            var t = new Table().Set(mover, "Move Silently", 12).Set(listener, "Listen", 16).Set(mover, "Listen", 0);
            EncounterAwarenessResult r = Decide(t, listener, mover);
            AwarenessEntry e = r.EntryOf(listener);
            Assert(e != null && e.Aware && e.Reason == AwarenessReason.Heard && e.NamedDc == 16,
                "Listen 16 meets Move Silently 12 + 4 (45 ft): heard (the result replaces the DC, PHB p.78)", Describe(e));
            Assert(e != null && Text(e) == EncounterAwareness.LinePrefix + "EA Listener hears EA Mover: Listen 16 against Move Silently 12 + 4 (45 ft).",
                "The line names the opponent and both numbers", Text(e));

            t.Set(listener, "Listen", 15);
            e = Decide(t, listener, mover).EntryOf(listener);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.Unheard, "Listen 15 against DC 16: unheard", Describe(e));
            Assert(e != null && Text(e) == EncounterAwareness.LinePrefix + "EA Listener hears no one: Listen 15; the easiest to hear, EA Mover, needed Move Silently 12 + 4 (45 ft).",
                "The unaware line names the easiest opponent and its DC", Text(e));
        }
        finally { Destroy(listener, mover); }
    }

    private static void TestDistanceTerm()
    {
        Assert(EncounterAwareness.DistanceDcModifier(0) == 0 && EncounterAwareness.DistanceDcModifier(5) == 0
               && EncounterAwareness.DistanceDcModifier(10) == 1 && EncounterAwareness.DistanceDcModifier(15) == 1
               && EncounterAwareness.DistanceDcModifier(20) == 2 && EncounterAwareness.DistanceDcModifier(65) == 6,
            "The distance term is +1 per full 10 ft (PHB p.78)");

        CharacterController listener = Make("EA Near Listener", 5, 5, CharacterTeam.Player);
        CharacterController near = Make("EA Adjacent Mover", 6, 5, CharacterTeam.Enemy);
        try
        {
            Assert(EncounterAwareness.DistanceFeet(listener, near) == 5, "Adjacent spaces are 5 ft apart (no term)");
            var t = new Table().Set(near, "Move Silently", 12).Set(listener, "Listen", 12);
            AwarenessEntry e = Decide(t, listener, near).EntryOf(listener);
            Assert(e != null && e.Aware && e.NamedDc == 12, "Adjacent: DC = the Move Silently result alone", Describe(e));
        }
        finally { Destroy(listener, near); }
    }

    private static void TestDistanceInTheAir()
    {
        // R9: batch 16's 3D creature distance. Directly above, 30 ft up: the vertical gap counts.
        CharacterController listener = Make("EA Ground Listener", 8, 8, CharacterTeam.Player);
        CharacterController flier = Make("EA Flier", 8, 8 + 1, CharacterTeam.Enemy);
        try
        {
            int flat = EncounterAwareness.DistanceFeet(listener, flier);
            flier.SetElevation(30, "EncounterAwarenessTests");
            int up = EncounterAwareness.DistanceFeet(listener, flier);
            Assert(flat == 5 && up > flat, "A mover 30 ft up is farther than one on the ground beside the listener (3D distance, R9)",
                "flat " + flat + " ft, up " + up + " ft");
            var t = new Table().Set(flier, "Move Silently", 10).Set(listener, "Listen", 10);
            AwarenessEntry e = Decide(t, listener, flier).EntryOf(listener);
            Assert(e != null && e.NamedDc == 10 + up / 10 && !e.Aware, "The flier's DC takes the 3D distance term", Describe(e));
        }
        finally { Destroy(listener, flier); }
    }

    // ── D7: mindless movers ────────────────────────────────────────

    private static void TestMindlessMoverDcZero()
    {
        CharacterController listener = Make("EA Mindless Listener", 2, 2, CharacterTeam.Player);
        CharacterController zombie = Make("EA Zombie", 2, 6, CharacterTeam.Enemy);
        try
        {
            zombie.Stats.ApplyMindlessTrait(true);
            Assert(!EncounterAwareness.MovesQuietly(zombie) && EncounterAwareness.MovesQuietly(listener),
                "A mindless creature does not move quietly; one with an Intelligence score does (D7)");
            var t = new Table().Set(listener, "Listen", 1).Set(zombie, "Listen", 30);
            EncounterAwarenessResult r = Decide(t, listener, zombie);
            AwarenessEntry e = r.EntryOf(listener);
            int feet = EncounterAwareness.DistanceFeet(listener, zombie);
            Assert(e != null && e.NamedDc == feet / 10 && e.Aware == (1 >= feet / 10), "The mindless mover's DC is 0 + the distance term (PHB p.78 table)", Describe(e));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Zombie|Move Silently")), "The mindless creature makes no Move Silently check");
            Assert(t.Calls.Exists(c => c.StartsWith("EA Zombie|Listen")) && r.EntryOf(zombie).Aware,
                "The mindless creature still listens (Listen is not barred to it) and hears the listener with 30");
            Assert(e != null && Text(e).Contains("not moving quietly"), "The line says the mindless mover is not moving quietly", Text(e));
        }
        finally { Destroy(listener, zombie); }
    }

    // ── Deafened and silence ───────────────────────────────────────

    private static void TestDeafenedListener()
    {
        CharacterController deaf = Make("EA Deaf", 4, 4, CharacterTeam.Player);
        CharacterController zombie = Make("EA Noisy Zombie", 5, 4, CharacterTeam.Enemy);
        try
        {
            zombie.Stats.ApplyMindlessTrait(true);
            deaf.ApplyConditionDirect(CombatConditionType.Deafened, -1, "EncounterAwarenessTests");
            var t = new Table().Set(deaf, "Listen", 40);
            AwarenessEntry e = Decide(t, deaf, zombie).EntryOf(deaf);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.Deafened, "A deafened creature hears no one, even a noisy adjacent zombie (PHB p.307)", Describe(e));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Deaf|Listen")), "A deafened creature rolls no Listen check");
            Assert(e != null && Text(e) == EncounterAwareness.LinePrefix + "EA Deaf is deafened and hears no one.", "The deafened line", Text(e));
        }
        finally { Destroy(deaf, zombie); }
    }

    private static void TestSilence()
    {
        CharacterController listener = Make("EA Silence Listener", 3, 3, CharacterTeam.Player);
        CharacterController hushed = Make("EA Hushed Mover", 4, 3, CharacterTeam.Enemy);
        try
        {
            hushed.Stats.SilenceActive = true;
            var t = new Table().Set(listener, "Listen", 40).Set(hushed, "Listen", 40);
            EncounterAwarenessResult r = Decide(t, listener, hushed);
            AwarenessEntry e = r.EntryOf(listener);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.NoOpponentAudible,
                "A mover inside a silence cannot be heard (no noise issues from the area, PHB p.279)", Describe(e));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Hushed Mover|Move Silently")), "A silenced mover makes no Move Silently check");
            AwarenessEntry h = r.EntryOf(hushed);
            Assert(h != null && !h.Aware && h.Reason == AwarenessReason.Silenced,
                "A creature inside a silence hears nothing (no noise enters the area, PHB p.279)", Describe(h));
        }
        finally
        {
            if (hushed != null) hushed.Stats.SilenceActive = false;
            Destroy(listener, hushed);
        }
    }

    // ── The hive mind ──────────────────────────────────────────────

    private static void TestHiveMind()
    {
        CharacterController f1 = Make("EA Formian 1", 10, 2, CharacterTeam.Enemy);
        CharacterController f2 = Make("EA Formian 2", 11, 2, CharacterTeam.Enemy);
        CharacterController foeFormian = Make("EA Foe Formian", 2, 2, CharacterTeam.Player);
        CharacterController hero = Make("EA Hero", 2, 3, CharacterTeam.Player);
        CharacterController f3 = Make("EA Formian 3", 12, 2, CharacterTeam.Enemy);
        try
        {
            foreach (CharacterController f in new[] { f1, f2, foeFormian, f3 })
                f.Stats.CreatureTags.Add(CharacterStats.HiveMindTag);
            f2.ApplyConditionDirect(CombatConditionType.Deafened, -1, "EncounterAwarenessTests");
            // The hero hears no one either (Listen 0), so its side has no hearer to warn the foe formian (step 22d).
            var t = new Table().Set(f1, "Listen", 40).Set(foeFormian, "Listen", 0).Set(hero, "Listen", 0)
                .Set(hero, "Move Silently", 10).Set(foeFormian, "Move Silently", 10).Set(f3, "Listen", 1);
            EncounterAwarenessResult r = Decide(t, f1, f2, foeFormian, hero, f3);
            AwarenessEntry e3 = r.EntryOf(f3);
            Assert(e3 != null && e3.Aware && e3.Reason == AwarenessReason.HiveMind && e3.Named == f1 && e3.NamedDc == 0
                   && e3.HeardCount == 0 && e3.ListenTotal == 1,
                "A hive-mind entry keeps its own Listen total but no DC of its failed comparison (NamedDc 0)", Describe(e3));
            AwarenessEntry e2 = r.EntryOf(f2);
            Assert(r.IsAware(f1) && e2 != null && e2.Aware && e2.Reason == AwarenessReason.HiveMind && e2.Named == f1,
                "A deafened formian is aware through the hive mind when a formian of its group heard (MM p.108)", Describe(e2));
            Assert(e2 != null && Text(e2) == EncounterAwareness.LinePrefix + "EA Formian 2 is aware through the hive mind: EA Formian 1 heard the other side.",
                "The hive mind line", Text(e2));
            Assert(!r.IsAware(foeFormian) && r.EntryOf(foeFormian).Reason == AwarenessReason.Unheard,
                "A formian of the other side shares nothing with them (its own group heard nothing through it)", Describe(r.EntryOf(foeFormian)));
        }
        finally { Destroy(f1, f2, foeFormian, hero, f3); }
    }

    // ── The named opponent and the dice order ──────────────────────

    private static void TestNamedAndHeardCount()
    {
        CharacterController listener = Make("EA Ogre Ear", 10, 10, CharacterTeam.Enemy);
        CharacterController plate = Make("EA Plate", 10, 11, CharacterTeam.Player);
        CharacterController quiet = Make("EA Quiet", 10, 9, CharacterTeam.Player);
        CharacterController quieter = Make("EA Quieter", 12, 10, CharacterTeam.Player);
        try
        {
            var t = new Table().Set(listener, "Listen", 12).Set(plate, "Move Silently", 3).Set(quiet, "Move Silently", 11)
                .Set(quieter, "Move Silently", 30);
            AwarenessEntry e = Decide(t, listener, plate, quiet, quieter).EntryOf(listener);
            Assert(e != null && e.Aware && e.HeardCount == 2 && e.Named == plate,
                "It hears the two it beats, and its line names the easiest to hear (the plate wearer)", Describe(e));
            Assert(e != null && Text(e).StartsWith(EncounterAwareness.LinePrefix + "EA Ogre Ear hears EA Plate (and 1 more): Listen 12 against Move Silently 3 + 0"),
                "The line counts the others it heard", Text(e));
        }
        finally { Destroy(listener, plate, quiet, quieter); }
    }

    private static void TestDiceOrder()
    {
        CharacterController a = Make("EA Order A", 1, 1, CharacterTeam.Player);
        CharacterController b = Make("EA Order B", 9, 1, CharacterTeam.Enemy);
        CharacterController z = Make("EA Order Z", 9, 3, CharacterTeam.Enemy);
        try
        {
            z.Stats.ApplyMindlessTrait(true);
            var t = new Table();
            Decide(t, a, b, z);
            string order = string.Join(",", t.Calls.ConvertAll(c => c.Substring(0, c.LastIndexOf('|'))));
            Assert(order == "EA Order A|Move Silently,EA Order B|Move Silently,EA Order A|Listen,EA Order B|Listen,EA Order Z|Listen",
                "One Move Silently per quiet mover in order, then one Listen per listener in order", order);
            Assert(t.Calls.TrueForAll(c => c.EndsWith(c.Contains("|Listen|") ? EncounterAwareness.ListenDiceContext : EncounterAwareness.MoveSilentlyDiceContext)),
                "Each check carries its dice context (a scenario can force it)");
        }
        finally { Destroy(a, b, z); }
    }

    // ── The scripted list and the summary ──────────────────────────

    private static void TestScriptedList()
    {
        CharacterController a = Make("EA Script A", 1, 5, CharacterTeam.Player);
        CharacterController b = Make("EA Script B", 9, 5, CharacterTeam.Enemy);
        try
        {
            EncounterAwarenessResult r = EncounterAwareness.FromList(new List<CharacterController> { a, b }, new[] { b });
            Assert(r.Source == AwarenessSource.Scripted && !r.IsAware(a) && r.IsAware(b) && r.LogLines.Count == 0,
                "A scripted list: only the listed creature is aware, with no log line");
            EncounterAwarenessResult all = EncounterAwareness.FromList(new List<CharacterController> { a, b }, new List<CharacterController> { a, b });
            Assert(all.AllAware && !all.SomeAware, "awareness=all: everyone aware, no surprise case");
        }
        finally { Destroy(a, b); }
    }

    private static void TestResultSummary()
    {
        CharacterController a = Make("EA Sum A", 1, 15, CharacterTeam.Player);
        CharacterController b = Make("EA Sum B", 3, 15, CharacterTeam.Enemy);
        try
        {
            var t = new Table().Set(a, "Listen", 40).Set(b, "Listen", 0);
            EncounterAwarenessResult r = Decide(t, a, b);
            Assert(r.SomeAware && !r.AllAware && !r.NoneAware && r.AwareCount == 1 && r.LogLines.Count == 2,
                "One aware, one not: the surprise case (PHB p.137), one log line per creature");
            t.Set(b, "Listen", 40);
            r = Decide(t, a, b);
            Assert(r.AllAware && !r.SomeAware, "Both aware: no surprise case (R7)");
            t.Set(a, "Listen", 0).Set(b, "Listen", 0);
            r = Decide(t, a, b);
            Assert(r.NoneAware && !r.SomeAware, "Neither aware: no surprise case (R7)");
        }
        finally { Destroy(a, b); }
    }

    // ── Armor check penalty ────────────────────────────────────────

    private static void TestFullPlateMoveSilently()
    {
        CharacterController c = Make("EA Plate Wearer", 15, 15, CharacterTeam.Player);
        try
        {
            InventoryComponent comp = c.GetComponent<InventoryComponent>();
            global::Inventory inv = comp != null ? comp.CharacterInventory : null;
            Assert(inv != null, "Setup: an inventory");
            if (inv == null)
                return;
            inv.ArmorRobeSlot = null;
            inv.RecalculateStats();
            int bare = c.Stats.GetSkillBonus("Move Silently");
            inv.ArmorRobeSlot = ItemDatabase.CloneItem(ItemID.ArmorPlate);
            inv.RecalculateStats();
            int plate = c.Stats.GetSkillBonus("Move Silently");
            Assert(plate == bare - 6, "Full plate's armor check penalty -6 applies to Move Silently (PHB p.79, p.123)",
                "bare " + bare + ", plate " + plate);
        }
        finally { Destroy(c); }
    }

    // ── Negative results ───────────────────────────────────────────

    private static void TestNegativeResults()
    {
        // A negative Move Silently result is a real result: it replaces the DC (PHB p.78), and the tie hears (PHB p.64).
        CharacterController listener = Make("EA Neg Listener", 20, 2, CharacterTeam.Player);
        CharacterController clank = Make("EA Neg Mover", 21, 2, CharacterTeam.Enemy);
        try
        {
            var t = new Table().Set(clank, "Move Silently", -3).Set(listener, "Listen", -1).Set(clank, "Listen", -20)
                .Set(listener, "Move Silently", 30);
            EncounterAwarenessResult r = Decide(t, listener, clank);
            AwarenessEntry e = r.EntryOf(listener);
            Assert(e != null && e.Aware && e.NamedDc == -3 && e.ListenTotal == -1 && e.Listened,
                "Move Silently -3 at 5 ft is DC -3, and Listen -1 hears it (negative results count)", Describe(e));
            Assert(e != null && Text(e) == EncounterAwareness.LinePrefix + "EA Neg Listener hears EA Neg Mover: Listen -1 against Move Silently -3 + 0 (5 ft).",
                "The line shows the negative Move Silently, not 'not moving quietly'", Text(e));
            t.Set(listener, "Listen", -4);
            e = Decide(t, listener, clank).EntryOf(listener);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.Unheard && e.ListenTotal == -4 && e.NamedDc == -3,
                "Listen -4 misses DC -3", Describe(e));
            AwarenessEntry m = Decide(t, listener, clank).EntryOf(clank);
            Assert(m != null && !m.Aware && m.ListenTotal == -20, "A negative Listen total is kept as rolled", Describe(m));
        }
        finally { Destroy(listener, clank); }
    }

    // ── MM p.311: incorporeal ──────────────────────────────────────

    private static void TestIncorporealMover()
    {
        CharacterController listener = Make("EA Ghost Listener", 24, 6, CharacterTeam.Player);
        CharacterController shade = Make("EA Shade", 25, 6, CharacterTeam.Enemy);
        try
        {
            shade.ConfigureIncorporeal(true);
            var t = new Table().Set(listener, "Listen", 40).Set(shade, "Listen", 40);
            EncounterAwarenessResult r = Decide(t, listener, shade);
            AwarenessEntry e = r.EntryOf(listener);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.NoOpponentAudible,
                "An incorporeal mover with an Intelligence score cannot be heard (MM p.311)", Describe(e));
            Assert(e != null && Text(e) == EncounterAwareness.LinePrefix + "EA Ghost Listener hears no one: every opponent is incorporeal.",
                "The line says why", Text(e));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Shade|Move Silently")) && !t.Calls.Exists(c => c.StartsWith("EA Ghost Listener|Listen")),
                "No Move Silently for the incorporeal creature, no Listen for a listener with no audible opponent");
            Assert(r.IsAware(shade), "The incorporeal creature itself still hears (Listen 40)");

            shade.Stats.ApplyMindlessTrait(true);
            t = new Table().Set(listener, "Listen", 2);
            e = Decide(t, listener, shade).EntryOf(listener);
            Assert(e != null && e.Aware && e.NamedDc == 0, "A mindless incorporeal creature does not move quietly: DC 0, heard (D7)", Describe(e));
        }
        finally { Destroy(listener, shade); }
    }

    // ── Unconscious and asleep ─────────────────────────────────────

    private static void TestUnconsciousAndAsleep()
    {
        CharacterController sleeper = Make("EA Sleeper", 28, 10, CharacterTeam.Player);
        CharacterController ko = Make("EA Knocked Out", 28, 12, CharacterTeam.Player);
        CharacterController foe = Make("EA Waking Foe", 29, 10, CharacterTeam.Enemy);
        try
        {
            sleeper.ApplyConditionDirect(CombatConditionType.Asleep, -1, "EncounterAwarenessTests");
            ko.ApplyConditionDirect(CombatConditionType.Unconscious, -1, "EncounterAwarenessTests");
            var t = new Table().Set(sleeper, "Listen", 40).Set(ko, "Listen", 40).Set(foe, "Listen", 40);
            EncounterAwarenessResult r = Decide(t, sleeper, ko, foe);
            AwarenessEntry s = r.EntryOf(sleeper);
            AwarenessEntry k = r.EntryOf(ko);
            Assert(s != null && !s.Aware && s.Reason == AwarenessReason.Unconscious && !s.Listened,
                "A magically asleep creature makes no Listen check and is unaware (DMG p.301)", Describe(s));
            Assert(k != null && !k.Aware && k.Reason == AwarenessReason.Unconscious
                   && Text(k) == EncounterAwareness.LinePrefix + "EA Knocked Out is unconscious and hears no one.",
                "An unconscious creature is unaware, with its line", Describe(k));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Sleeper|")) && !t.Calls.Exists(c => c.StartsWith("EA Knocked Out|")),
                "Neither rolls Listen or Move Silently");
            AwarenessEntry f = r.EntryOf(foe);
            Assert(f != null && !f.Aware && f.Reason == AwarenessReason.NoOpponentAudible
                   && Text(f) == EncounterAwareness.LinePrefix + "EA Waking Foe hears no one: every opponent is unconscious.",
                "Unconscious opponents make no noise of approach (delegated reading)", Describe(f));
        }
        finally { Destroy(sleeper, ko, foe); }
    }

    // ── Step 22d: awareness shared within a side ─────────────────────

    /// <summary>Every creature moves very quietly (Move Silently 30) and listens with 0, unless set afterwards.</summary>
    private static Table Quiet(params CharacterController[] all)
    {
        var t = new Table();
        foreach (CharacterController c in all)
            t.Set(c, "Move Silently", 30).Set(c, "Listen", 0);
        return t;
    }

    private static void TestOneHearerWarnsSide()
    {
        CharacterController ear = Make("EA Share Ear", 2, 12, CharacterTeam.Player);
        CharacterController dull = Make("EA Share Dull", 2, 14, CharacterTeam.Player);
        CharacterController golem = Make("EA Share Mindless Ally", 2, 16, CharacterTeam.Player);
        CharacterController foe = Make("EA Share Foe", 8, 12, CharacterTeam.Enemy);
        try
        {
            golem.Stats.ApplyMindlessTrait(true);
            var t = Quiet(ear, dull, golem, foe).Set(ear, "Listen", 50);
            EncounterAwarenessResult r = Decide(t, ear, dull, golem, foe);
            AwarenessEntry d = r.EntryOf(dull);
            Assert(r.EntryOf(ear).Reason == AwarenessReason.Heard && d != null && d.Aware && d.Reason == AwarenessReason.Warned
                   && d.OwnReason == AwarenessReason.Unheard && d.Named == ear && d.NamedDc == 0 && d.HeardCount == 0 && d.ListenTotal == 0,
                "One hearer warns its side: the ally that heard no one is aware, warned (DMG p.22-23, PHB p.137; 2026-12-21)", Describe(d));
            Assert(d != null && Text(d) != null && Text(d).StartsWith(EncounterAwareness.LinePrefix + "EA Share Dull hears no one: Listen 0;")
                   && Text(d).EndsWith("; warned by its ally EA Share Ear, it is aware."),
                "The warned line keeps its own hearing and names the ally", Text(d));
            AwarenessEntry g = r.EntryOf(golem);
            Assert(g != null && g.Aware && g.Reason == AwarenessReason.Warned && g.Named == ear,
                "A mindless ally is warned too (whatever its type or Intelligence; delegated reading)", Describe(g));
            AwarenessEntry f = r.EntryOf(foe);
            Assert(f != null && !f.Aware && f.Reason == AwarenessReason.Unheard, "The other side, which heard no one, stays unaware (no Listen check for the warning)", Describe(f));
            Assert(r.SomeAware && r.AwareCount == 3, "One side aware, the other not: the surprise case (PHB p.137)");
        }
        finally { Destroy(ear, dull, golem, foe); }
    }

    private static void TestNobodyHears()
    {
        CharacterController a = Make("EA None A", 12, 12, CharacterTeam.Player);
        CharacterController b = Make("EA None B", 12, 14, CharacterTeam.Player);
        CharacterController c = Make("EA None C", 18, 12, CharacterTeam.Enemy);
        CharacterController d = Make("EA None D", 18, 14, CharacterTeam.Enemy);
        try
        {
            EncounterAwarenessResult r = Decide(Quiet(a, b, c, d), a, b, c, d);
            Assert(r.NoneAware && !r.SomeAware && r.Entries.TrueForAll(e => e.Reason == AwarenessReason.Unheard),
                "Nobody hears: nobody is warned, no one is aware, no surprise case");
        }
        finally { Destroy(a, b, c, d); }
    }

    private static void TestBothSidesHearNoSurprise()
    {
        CharacterController p1 = Make("EA Both P1", 22, 12, CharacterTeam.Player);
        CharacterController p2 = Make("EA Both P2", 22, 14, CharacterTeam.Player);
        CharacterController e1 = Make("EA Both E1", 28, 12, CharacterTeam.Enemy);
        CharacterController e2 = Make("EA Both E2", 28, 14, CharacterTeam.Enemy);
        try
        {
            var t = Quiet(p1, p2, e1, e2).Set(p1, "Listen", 50).Set(e2, "Listen", 50);
            EncounterAwarenessResult r = Decide(t, p1, p2, e1, e2);
            Assert(r.AllAware && !r.SomeAware, "Each side has a hearer: everyone is aware, no surprise case (PHB p.137)");
            Assert(r.EntryOf(p2).Reason == AwarenessReason.Warned && r.EntryOf(p2).Named == p1
                   && r.EntryOf(e1).Reason == AwarenessReason.Warned && r.EntryOf(e1).Named == e2,
                "Each side's ally is warned by its own side's hearer, never by the other side's",
                Describe(r.EntryOf(p2)) + " / " + Describe(r.EntryOf(e1)));
        }
        finally { Destroy(p1, p2, e1, e2); }
    }

    private static void TestUnconsciousAllyNotWarned()
    {
        CharacterController ear = Make("EA KO Ear", 2, 12, CharacterTeam.Player);
        CharacterController ko = Make("EA KO Ally", 2, 14, CharacterTeam.Player);
        CharacterController sleeper = Make("EA KO Sleeper", 3, 14, CharacterTeam.Player);
        CharacterController foe = Make("EA KO Foe", 8, 12, CharacterTeam.Enemy);
        try
        {
            ko.ApplyConditionDirect(CombatConditionType.Unconscious, -1, "EncounterAwarenessTests");
            sleeper.ApplyConditionDirect(CombatConditionType.Asleep, -1, "EncounterAwarenessTests");
            var t = Quiet(ear, ko, sleeper, foe).Set(ear, "Listen", 50);
            EncounterAwarenessResult r = Decide(t, ear, ko, sleeper, foe);
            AwarenessEntry k = r.EntryOf(ko);
            AwarenessEntry s = r.EntryOf(sleeper);
            Assert(r.IsAware(ear) && k != null && !k.Aware && k.Reason == AwarenessReason.Unconscious
                   && Text(k) == EncounterAwareness.LinePrefix + "EA KO Ally is unconscious and hears no one.",
                "An unconscious ally cannot be warned and stays unaware (delegated reading, 2026-12-21)", Describe(k));
            Assert(s != null && !s.Aware && s.Reason == AwarenessReason.Unconscious,
                "A magically asleep ally cannot be warned either (DMG p.301)", Describe(s));
            Assert(!EncounterAwareness.CanBeWarned(ko) && !EncounterAwareness.CanBeWarned(sleeper) && EncounterAwareness.CanBeWarned(ear),
                "CanBeWarned: not the unconscious or asleep");
        }
        finally { Destroy(ear, ko, sleeper, foe); }
    }

    private static void TestDeafenedAndSilencedAllyWarned()
    {
        CharacterController ear = Make("EA Sig Ear", 12, 12, CharacterTeam.Player);
        CharacterController deaf = Make("EA Sig Deaf", 12, 14, CharacterTeam.Player);
        CharacterController hushed = Make("EA Sig Hushed", 13, 14, CharacterTeam.Player);
        CharacterController foe = Make("EA Sig Foe", 18, 12, CharacterTeam.Enemy);
        try
        {
            deaf.ApplyConditionDirect(CombatConditionType.Deafened, -1, "EncounterAwarenessTests");
            hushed.Stats.SilenceActive = true;
            var t = Quiet(ear, deaf, hushed, foe).Set(ear, "Listen", 50);
            EncounterAwarenessResult r = Decide(t, ear, deaf, hushed, foe);
            AwarenessEntry d = r.EntryOf(deaf);
            Assert(d != null && d.Aware && d.Reason == AwarenessReason.Warned && d.OwnReason == AwarenessReason.Deafened && d.Named == ear
                   && Text(d) == EncounterAwareness.LinePrefix + "EA Sig Deaf is deafened and hears no one; warned by its ally EA Sig Ear, it is aware.",
                "A deafened ally is warned (no sense condition bars a warning; delegated reading, 2026-12-21)", Describe(d));
            AwarenessEntry h = r.EntryOf(hushed);
            Assert(h != null && h.Aware && h.Reason == AwarenessReason.Warned && h.OwnReason == AwarenessReason.Silenced,
                "An ally inside a silence is warned too", Describe(h));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Sig Deaf|Listen")), "The deafened ally still rolls no Listen check");
        }
        finally
        {
            if (hushed != null) hushed.Stats.SilenceActive = false;
            Destroy(ear, deaf, hushed, foe);
        }
    }

    private static void TestScriptedListNotShared()
    {
        CharacterController scout = Make("EA Scout", 22, 12, CharacterTeam.Player);
        CharacterController party = Make("EA Party", 22, 14, CharacterTeam.Player);
        CharacterController gargoyle = Make("EA Gargoyle", 28, 12, CharacterTeam.Enemy);
        try
        {
            EncounterAwarenessResult r = EncounterAwareness.FromList(new List<CharacterController> { scout, party, gargoyle }, new[] { scout, gargoyle });
            Assert(r.IsAware(scout) && !r.IsAware(party) && r.IsAware(gargoyle) && r.SomeAware
                   && r.EntryOf(party).Reason == AwarenessReason.Scripted,
                "A scripted list is taken as written, not shared: the scout's party stays unaware (DMG p.23's scout)");
        }
        finally { Destroy(scout, party, gargoyle); }
    }

    private static void TestSharingDiceOrder()
    {
        CharacterController a = Make("EA SO A", 2, 12, CharacterTeam.Player);
        CharacterController a2 = Make("EA SO A2", 2, 14, CharacterTeam.Player);
        CharacterController b = Make("EA SO B", 8, 12, CharacterTeam.Enemy);
        try
        {
            var t = Quiet(a, a2, b).Set(a, "Listen", 50);
            EncounterAwarenessResult r = Decide(t, a, a2, b);
            string order = string.Join(",", t.Calls.ConvertAll(c => c.Substring(0, c.LastIndexOf('|'))));
            Assert(order == "EA SO A|Move Silently,EA SO A2|Move Silently,EA SO B|Move Silently,EA SO A|Listen,EA SO A2|Listen,EA SO B|Listen",
                "The dice are the same checks in the same order with sharing; the warning rolls none", order);
            Assert(r.EntryOf(a2).Reason == AwarenessReason.Warned && r.EntryOf(a2).ListenTotal == 0 && r.EntryOf(a2).Listened,
                "The warned ally keeps its own Listen result", Describe(r.EntryOf(a2)));
        }
        finally { Destroy(a, a2, b); }
    }

    private static string Describe(AwarenessEntry e)
        => e == null ? "no entry" : "aware " + e.Aware + ", reason " + e.Reason + ", listen " + e.ListenTotal + ", named "
           + (e.Named != null ? e.Named.Stats.CharacterName : "none") + " DC " + e.NamedDc + ", heard " + e.HeardCount + ", line " + Text(e);

    // ── Batch 17 step 10: other senses, and creatures that wait ────

    private static void TestScentWarnsSide()
    {
        CharacterController foe = Make("EA Prey", 2, 10, CharacterTeam.Player);
        CharacterController far = Make("EA Far Prey", 2, 24, CharacterTeam.Player);
        CharacterController wolf = Make("EA Wolf", 7, 10, CharacterTeam.Enemy);
        CharacterController mate = Make("EA Packmate", 20, 10, CharacterTeam.Enemy);
        CharacterController asleep = Make("EA Sleeping Packmate", 21, 10, CharacterTeam.Enemy);
        try
        {
            wolf.Stats.Senses = new CreatureSenses { ScentFeet = 30 };
            wolf.ApplyConditionDirect(CombatConditionType.Deafened, -1, "EncounterAwarenessTests");
            asleep.ApplyConditionDirect(CombatConditionType.Asleep, -1, "EncounterAwarenessTests");
            var t = new Table().Set(foe, "Move Silently", 90).Set(far, "Move Silently", 90).Set(mate, "Listen", 1).Set(foe, "Listen", 1).Set(far, "Listen", 1);
            EncounterAwarenessResult r = Decide(t, foe, far, wolf, mate, asleep);
            AwarenessEntry w = r.EntryOf(wolf), m = r.EntryOf(mate), a = r.EntryOf(asleep);
            Assert(w.Aware && w.Reason == AwarenessReason.Smelled && w.OwnReason == AwarenessReason.Smelled && w.Named == foe && w.HeardCount == 1,
                "Scent makes a deafened wolf aware of the foe within 30 ft, not of the one beyond (DR30, MM p.314)", Describe(w));
            Assert(Text(w) == EncounterAwareness.LinePrefix + "EA Wolf smells EA Prey, 25 ft away.", "The line names the sense", Text(w));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Wolf|Listen")), "It rolls no Listen check");
            Assert(m.Aware && m.Reason == AwarenessReason.Warned && m.Named == wolf, "It warns its pack as a hearer does (DR34)", Describe(m));
            Assert(!a.Aware && a.Reason == AwarenessReason.Unconscious, "but not the one asleep", Describe(a));
            foe.Stats.Senses = new CreatureSenses { SmellStrength = 1 };
            wolf.GridPosition = new Vector2Int(14, 10);
            Assert(OtherSenses.AtContact(wolf, foe, waits: false) == FeltBy.None, "At 60 ft it smells nothing");
            foe.Stats.Senses = new CreatureSenses { SmellStrength = 2 };
            Assert(OtherSenses.AtContact(wolf, foe, waits: false) == FeltBy.Scent, "but a strong smell (MM p.314)");
        }
        finally { Destroy(foe, far, wolf, mate, asleep); }
    }

    private static void TestTremorsense()
    {
        CharacterController foe = Make("EA Walker", 2, 14, CharacterTeam.Player);
        CharacterController spider = Make("EA Spider", 9, 14, CharacterTeam.Enemy);
        try
        {
            spider.Stats.Senses = new CreatureSenses { TremorsenseFeet = 60 };
            var t = new Table();
            AwarenessEntry e = Decide(t, foe, spider).EntryOf(spider);
            Assert(e.Aware && e.Reason == AwarenessReason.Felt, "Tremorsense at the start (DR30, MM p.316)", Describe(e));
            foe.SetElevation(10, "EncounterAwarenessTests");
            e = Decide(t.Set(spider, "Listen", 1).Set(foe, "Move Silently", 90), foe, spider).EntryOf(spider);
            Assert(!e.Aware && e.Reason == AwarenessReason.Unheard, "does not reach a foe off the ground", Describe(e));
            spider.Stats.Senses = new CreatureSenses { BlindsightFeet = 60, BlindsenseFeet = 60 };
            foe.SetElevation(0, "EncounterAwarenessTests");
            e = Decide(t, foe, spider).EntryOf(spider);
            Assert(!e.Aware, "Blindsight and blindsense add nothing at contact (DR30)", Describe(e));
            spider.Stats.Senses = new CreatureSenses { TremorsenseFeet = 60 };
            foe.Stats.Senses = new CreatureSenses { OwnSpotDc = 20, OwnSpotDcOnlyWhenStill = true };
            e = Decide(t.Set(spider, "Spot", 1), foe, spider).EntryOf(spider);
            Assert(!e.Aware && e.Noticed.Count == 0, "Tremorsense does not feel a gargoyle that holds still (DMG p.299, DR15)", Describe(e));
            foe.Stats.Senses = new CreatureSenses { OwnSpotDc = 15, OnTheMove = true };
            e = Decide(t, foe, spider).EntryOf(spider);
            Assert(e.Aware && e.Reason == AwarenessReason.Felt && e.Noticed.Contains(foe), "but the gelatinous cube, which is on the move (MM p.202)", Describe(e));
        }
        finally { Destroy(foe, spider); }
    }

    private static void TestWaitingCreatureSpotted()
    {
        CharacterController sharp = Make("EA Sharp Eyes", 2, 18, CharacterTeam.Player);
        CharacterController dull = Make("EA Dull Eyes", 2, 17, CharacterTeam.Player);
        CharacterController cube = Make("EA Cube", 8, 18, CharacterTeam.Enemy);
        CharacterController cloak = Make("EA Cloaker", 8, 16, CharacterTeam.Enemy);
        try
        {
            cube.Stats.Senses = new CreatureSenses { OwnSpotDc = 15 };
            cloak.Stats.Senses = new CreatureSenses { WaitsByHide = true };
            // 30 ft: -3 on Spot. 18 - 3 = 15 meets the cube's DC, 14 does not; the cloaker's Hide is 30.
            var t = new Table().Set(sharp, "Spot", 18).Set(dull, "Spot", 17).Set(cloak, "Hide", 30).Set(sharp, "Listen", 90).Set(dull, "Listen", 90);
            EncounterAwarenessResult r = Decide(t, sharp, dull, cube, cloak);
            AwarenessEntry s = r.EntryOf(sharp), d = r.EntryOf(dull);
            Assert(s.Aware && s.Reason == AwarenessReason.Spotted && s.Noticed.Count == 1 && s.Noticed[0] == cube && s.Named == cube,
                "A creature that waits is not heard, but spotted at DC 15, -1 per 10 ft (DR35, MM p.202)", Describe(s));
            Assert(Text(s) == EncounterAwareness.LinePrefix + "EA Sharp Eyes spots EA Cube: Spot 15 at 30 ft against DC 15.", "The line of the spotter", Text(s));
            Assert(d.Aware && d.Reason == AwarenessReason.Warned && d.OwnReason == AwarenessReason.NoOpponentAudible && d.Noticed.Count == 0 && d.Named == sharp,
                "Its finder warns its side, which does not see it for that (DR34, DR12)", Describe(d));
            Assert(Text(d).StartsWith(EncounterAwareness.LinePrefix + "EA Dull Eyes hears no one; warned"), "Its line does not tell of what waits", Text(d));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Cube|Move Silently") || c.StartsWith("EA Sharp Eyes|Listen")), "No Move Silently for one that waits, no Listen against it",
                string.Join(", ", t.Calls));
            Assert(t.Calls.FindAll(c => c.StartsWith("EA Sharp Eyes|Spot")).Count == 1, "One Spot check against all of them");
            Assert(r.HideTotals.TryGetValue(cloak, out int hide) && hide == 30, "The cloaker rolled Hide once");
            t.Set(cloak, "Hide", 5);
            s = Decide(t, sharp, dull, cube, cloak).EntryOf(sharp);
            Assert(s.Noticed.Count == 2, "A poor Hide check gives the cloaker away too (MM p.36)", s.Noticed.Count.ToString());
        }
        finally { Destroy(sharp, dull, cube, cloak); }
    }
}
}
