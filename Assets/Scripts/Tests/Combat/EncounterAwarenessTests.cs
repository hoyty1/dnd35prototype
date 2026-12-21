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
/// and unconscious or magically asleep creatures (DMG p.301; delegated reading 2026-12-20). Play only (CharacterController.Init, TST-009). Run with EncounterAwarenessTests.RunAll().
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

    private static void Destroy(params CharacterController[] cs)
    {
        foreach (CharacterController c in cs)
            if (c != null)
                Object.DestroyImmediate(c.gameObject);
    }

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
            Assert(e != null && e.Line == EncounterAwareness.LinePrefix + "EA Listener hears EA Mover: Listen 16 against Move Silently 12 + 4 (45 ft).",
                "The line names the opponent and both numbers", e?.Line);

            t.Set(listener, "Listen", 15);
            e = Decide(t, listener, mover).EntryOf(listener);
            Assert(e != null && !e.Aware && e.Reason == AwarenessReason.Unheard, "Listen 15 against DC 16: unheard", Describe(e));
            Assert(e != null && e.Line == EncounterAwareness.LinePrefix + "EA Listener hears no one: Listen 15; the easiest to hear, EA Mover, needed Move Silently 12 + 4 (45 ft).",
                "The unaware line names the easiest opponent and its DC", e?.Line);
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
            Assert(e != null && e.Line.Contains("not moving quietly"), "The line says the mindless mover is not moving quietly", e?.Line);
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
            Assert(e != null && e.Line == EncounterAwareness.LinePrefix + "EA Deaf is deafened and hears no one.", "The deafened line", e?.Line);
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
            var t = new Table().Set(f1, "Listen", 40).Set(foeFormian, "Listen", 0).Set(hero, "Listen", 40)
                .Set(hero, "Move Silently", 10).Set(foeFormian, "Move Silently", 10).Set(f3, "Listen", 1);
            EncounterAwarenessResult r = Decide(t, f1, f2, foeFormian, hero, f3);
            AwarenessEntry e3 = r.EntryOf(f3);
            Assert(e3 != null && e3.Aware && e3.Reason == AwarenessReason.HiveMind && e3.Named == f1 && e3.NamedDc == 0
                   && e3.HeardCount == 0 && e3.ListenTotal == 1,
                "A hive-mind entry keeps its own Listen total but no DC of its failed comparison (NamedDc 0)", Describe(e3));
            AwarenessEntry e2 = r.EntryOf(f2);
            Assert(r.IsAware(f1) && e2 != null && e2.Aware && e2.Reason == AwarenessReason.HiveMind && e2.Named == f1,
                "A deafened formian is aware through the hive mind when a formian of its group heard (MM p.108)", Describe(e2));
            Assert(e2 != null && e2.Line == EncounterAwareness.LinePrefix + "EA Formian 2 is aware through the hive mind: EA Formian 1 heard the other side.",
                "The hive mind line", e2?.Line);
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
            Assert(e != null && e.Line.StartsWith(EncounterAwareness.LinePrefix + "EA Ogre Ear hears EA Plate (and 1 more): Listen 12 against Move Silently 3 + 0"),
                "The line counts the others it heard", e?.Line);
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
            Assert(e != null && e.Line == EncounterAwareness.LinePrefix + "EA Neg Listener hears EA Neg Mover: Listen -1 against Move Silently -3 + 0 (5 ft).",
                "The line shows the negative Move Silently, not 'not moving quietly'", e?.Line);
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
            Assert(e != null && e.Line == EncounterAwareness.LinePrefix + "EA Ghost Listener hears no one: every opponent is incorporeal.",
                "The line says why", e?.Line);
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
                   && k.Line == EncounterAwareness.LinePrefix + "EA Knocked Out is unconscious and hears no one.",
                "An unconscious creature is unaware, with its line", Describe(k));
            Assert(!t.Calls.Exists(c => c.StartsWith("EA Sleeper|")) && !t.Calls.Exists(c => c.StartsWith("EA Knocked Out|")),
                "Neither rolls Listen or Move Silently");
            AwarenessEntry f = r.EntryOf(foe);
            Assert(f != null && !f.Aware && f.Reason == AwarenessReason.NoOpponentAudible
                   && f.Line == EncounterAwareness.LinePrefix + "EA Waking Foe hears no one: every opponent is unconscious.",
                "Unconscious opponents make no noise of approach (delegated reading)", Describe(f));
        }
        finally { Destroy(sleeper, ko, foe); }
    }

    private static string Describe(AwarenessEntry e)
        => e == null ? "no entry" : "aware " + e.Aware + ", reason " + e.Reason + ", listen " + e.ListenTotal + ", named "
           + (e.Named != null ? e.Named.Stats.CharacterName : "none") + " DC " + e.NamedDc + ", heard " + e.HeardCount + ", line " + e.Line;
}
}
