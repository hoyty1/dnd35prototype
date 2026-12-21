#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Tests.Scenarios
{
/// <summary>
/// Batch 16 step 1 (docs/designs/mm_specials_batch16.md, "The specials soak", design choice DC1): the soak's appended
/// special-ability and flight columns (<see cref="SoakStats.SpecialColumns"/>) and the specials soak's groups.
/// <list type="bullet">
/// <item>The columns are the plan's eleven, in order, one SpecialTrace kind each.</item>
/// <item>A job's "specials" record counts its special records by kind: the three "npc" columns only an Enemy-team actor's
/// (a key, or a not-yet-keyed creature with an Enemy actor's name), the others every record; an unknown kind is skipped;
/// without records every column is 0.</item>
/// <item>The mark channel: SpecialTrace.Mark does nothing while ScenarioHooks.Special is null and reaches the trace's
/// record list when the hook is set; ScenarioHooks.ClearAll resets it.</item>
/// <item>The hash is untouched: recording a mark adds no trace event, building and aggregating the soak record adds no
/// hashed line, the trace hash is the same with and without the marks, and no column name or kind reaches the hashed
/// lines.</item>
/// <item>The old record is the same with and without the marks: the per-side counters, the turns, the "npc" block.</item>
/// <item>soak-rows.tsv gains the eleven columns and then npcMaxTurns only at its end: the first 12 + 8 columns are the old
/// layout, a 20-column row from before this step still reads (with "npc", without "specials"), a new row reads its special
/// columns and its npcMaxTurns back, and the aggregate counts the old row apart, in the specials block and in dc3
/// ("jobsNotMeasured": a merged report's DC3 and DC1 measure, TST-051).</item>
/// <item>The marks as data: the job's side file (ScenarioTrace.WriteSpecialMarks: one line per mark, none without marks),
/// TraceView.Specials (by kind and actor) and the note for marks no column counts as meant (SoakStats.SpecialMarkNote).</item>
/// <item>The specials soak's groups: twelve, numbered 1-12, each a DMG row of dungeon levels 2-8 with the name fragment
/// it expects; seeds 1-48 run each group four times; every known-behaviour pin of rules/specials-spawn-* names an issue
/// that is still open in docs/issues/&lt;PREFIX&gt;.md (a fixed issue's pin must be turned, not left Known).</item>
/// </list>
/// Either mode (static state only; a temporary directory for the rows and the marks file; reads docs/issues).
/// </summary>
public static class SoakStatsSpecialColumnsTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SOAK STATS SPECIAL COLUMNS TESTS (batch 16 step 1) ======");
        TestColumns();
        TestSpecialRecord();
        TestMarkChannel();
        TestHashIgnoresSpecials();
        TestOldRecordUnchanged();
        TestRowsAppendOnly();
        TestMarksAsData();
        TestSpecialsGroups();
        TestPinsNameOpenIssues();
        Debug.Log($"====== Soak Stats Special Columns Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static int I(JsonObj o, string key) => o?.Get(key) is int i ? i : -1;

    /// <summary>A small fight: a party fighter p1 and its summoned archon p2, a gorgon e1 and a basilisk e2.</summary>
    private static ScenarioTrace BuildTrace()
    {
        var trace = new ScenarioTrace(null, null);
        trace.Emit("actor").Set("key", "p1").Set("name", "Fighter").Set("team", CharacterTeam.Player);
        trace.Emit("actor").Set("key", "p2").Set("name", "Lantern Archon").Set("team", CharacterTeam.Player);
        trace.Emit("actor").Set("key", "e1").Set("name", "Gorgon").Set("team", CharacterTeam.Enemy);
        trace.Emit("actor").Set("key", "e2").Set("name", "Basilisk").Set("team", CharacterTeam.Enemy);
        trace.Emit("round").Set("n", 1);
        trace.Emit("turn_start").Set("actor", "p1").Round = 1; // npcMaxTurns counts regular turns (round 1 on) since combat basics step 22c
        trace.Emit("turn_start").Set("actor", "e1").Round = 1;
        trace.Emit("turn_start").Set("actor", "e2").Round = 1;
        trace.Emit("end").Set("final", new List<JsonObj>
        {
            new JsonObj().Set("k", "p1").Set("hp", 10).Set("team", CharacterTeam.Player),
            new JsonObj().Set("k", "p2").Set("hp", 4).Set("team", CharacterTeam.Player),
            new JsonObj().Set("k", "e1").Set("hp", 60).Set("team", CharacterTeam.Enemy),
            new JsonObj().Set("k", "e2").Set("hp", 0).Set("st", "Dead").Set("team", CharacterTeam.Enemy),
        });
        return trace;
    }

    /// <summary>
    /// The marks: the gorgon breathes twice and petrifies one creature; the party's archon breathes nothing but casts a
    /// spell-like ability and so does the basilisk's side once (an unkeyed "name:Gorgon"); gaze saves by both sides and one
    /// averted; a stench save, two aura saves; three flying moves, two elevation changes, a fall, a Flyby Attack; a party
    /// "breath" and an unknown creature's (not Enemy: not in the npc columns); an unknown kind (skipped).
    /// </summary>
    private static List<ScenarioTrace.SpecialRecord> Marks() => new List<ScenarioTrace.SpecialRecord>
    {
        new ScenarioTrace.SpecialRecord(SpecialTrace.Breath, "e1", "cone"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.Breath, "e1", "cone"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.BreathEffect, "e1", "petrified Fighter"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.Breath, "p2", "a party breather"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.Breath, "name:Stray", "an unknown breather"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.BreathEffect, null, "no actor"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.SpellLike, "p2", "aid"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.SpellLike, "name:Gorgon", "an unkeyed Enemy caster"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.SpellLike, "name:Lantern Archon", "an unkeyed party caster"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.GazeSave, "p1", "Fort 9 vs 13"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.GazeSave, "p2", "Fort 15 vs 13"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.GazeSave, "e1", "an ally of the gazer"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.GazeAvert, "p1", "averted"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.StenchSave, "p1", null),
        new ScenarioTrace.SpecialRecord(SpecialTrace.AuraSave, "p1", "despair"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.AuraSave, "p2", "despair"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.FlightMove, "p2", null),
        new ScenarioTrace.SpecialRecord(SpecialTrace.FlightMove, "p2", null),
        new ScenarioTrace.SpecialRecord(SpecialTrace.FlightMove, "e2", null),
        new ScenarioTrace.SpecialRecord(SpecialTrace.ElevationChange, "p2", "0 to 10"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.ElevationChange, "p2", "10 to 0"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.Fall, "p2", "10 ft"),
        new ScenarioTrace.SpecialRecord(SpecialTrace.FlybyAttack, "e2", null),
        new ScenarioTrace.SpecialRecord("no-such-kind", "e1", null),
    };

    /// <summary>The expected "specials" record of <see cref="Marks"/>, in SpecialColumns order.</summary>
    private const string ExpectedCounts = "2|1|3|1|1|2|1|3|2|1|1";

    private static string Counts(JsonObj specials)
        => specials == null ? "null" : string.Join("|", SoakStats.SpecialColumns.Select(c => I(specials, c).ToString()));

    private static void TestColumns()
    {
        string[] want =
        {
            "npcBreaths", "npcBreathEffects", "gazeSaves", "gazeAverts", "stenchSaves", "auraSaves",
            "npcSpellLikes", "flightMoves", "elevationChanges", "falls", "flybyAttacks"
        };
        Assert(SoakStats.SpecialColumns.SequenceEqual(want), "Columns: the plan's eleven special columns, in order", string.Join(",", SoakStats.SpecialColumns));
        string[] kinds = SoakStats.SpecialColumns.Select(SoakStats.SpecialKindOf).ToArray();
        Assert(kinds.All(k => !string.IsNullOrEmpty(k)) && kinds.Distinct().Count() == kinds.Length,
            "Columns: each column counts its own SpecialTrace kind", string.Join(",", kinds));
        Assert(SoakStats.SpecialKindOf("npcBreaths") == SpecialTrace.Breath && SoakStats.SpecialKindOf("flybyAttacks") == SpecialTrace.FlybyAttack
               && SoakStats.SpecialKindOf("npcCasts") == null,
            "Columns: npcBreaths counts breath marks, flybyAttacks flyby-attack marks, and an NPC caster column has no kind");
        Assert(SoakStats.SpecialColumns.Where(SoakStats.IsNpcOnlySpecialColumn).SequenceEqual(new[] { "npcBreaths", "npcBreathEffects", "npcSpellLikes" }),
            "Columns: the three npc columns count Enemy-team actors only");
        Assert(!SoakStats.SpecialColumns.Intersect(SoakStats.NpcColumns).Any(), "Columns: no special column repeats an NPC caster column");
    }

    private static void TestSpecialRecord()
    {
        ScenarioTrace trace = BuildTrace();
        JsonObj soak = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, null, Marks());
        JsonObj sp = soak.Get("specials") as JsonObj;
        Assert(sp != null, "Record: the soak record has a specials block");
        Assert(sp != null && sp.Select(kv => kv.Key).SequenceEqual(SoakStats.SpecialColumns),
            "Record: the specials block holds the eleven columns in order", sp != null ? string.Join(",", sp.Select(kv => kv.Key)) : "null");
        Assert(I(sp, "npcBreaths") == 2, "Record: npcBreaths counts the Enemy gorgon's 2 breaths, not the party's or an unknown creature's", I(sp, "npcBreaths").ToString());
        Assert(I(sp, "npcBreathEffects") == 1, "Record: npcBreathEffects counts the gorgon's one petrification, not a mark with no actor", I(sp, "npcBreathEffects").ToString());
        Assert(I(sp, "npcSpellLikes") == 1, "Record: npcSpellLikes counts the unkeyed caster with an Enemy actor's name, not the party archon (keyed or by name)", I(sp, "npcSpellLikes").ToString());
        Assert(I(sp, "gazeSaves") == 3 && I(sp, "gazeAverts") == 1, "Record: gazeSaves and gazeAverts count every creature's (3 and 1)", I(sp, "gazeSaves") + ", " + I(sp, "gazeAverts"));
        Assert(I(sp, "stenchSaves") == 1 && I(sp, "auraSaves") == 2, "Record: stenchSaves 1 and auraSaves 2");
        Assert(I(sp, "flightMoves") == 3 && I(sp, "elevationChanges") == 2 && I(sp, "falls") == 1 && I(sp, "flybyAttacks") == 1,
            "Record: the flight columns count both teams (3 moves, 2 elevation changes, 1 fall, 1 flyby)");
        Assert(Counts(sp) == ExpectedCounts, "Record: the whole block, an unknown kind skipped", Counts(sp));

        JsonObj bare = SoakStats.ForJob(trace.Events, Outcome.Victory, 1)?.Get("specials") as JsonObj;
        Assert(bare != null && SoakStats.SpecialColumns.All(c => I(bare, c) == 0), "Record: without marks every special column is 0 (the block is still there)", Counts(bare));
        JsonObj empty = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, null, new List<ScenarioTrace.SpecialRecord>())?.Get("specials") as JsonObj;
        Assert(Counts(empty) == Counts(bare), "Record: an empty mark list reads as none");
    }

    private static void TestMarkChannel()
    {
        Action<string, CharacterController, string> saved = ScenarioHooks.Special;
        try
        {
            ScenarioHooks.Special = null;
            ScenarioTrace trace = BuildTrace();
            SpecialTrace.Mark(SpecialTrace.Breath, null, "inert");
            Assert(trace.SpecialRecords.Count == 0, "Channel: with no hook set a mark does nothing");

            ScenarioHooks.Special = (kind, actor, detail) => trace.RecordSpecial(kind, actor, detail);
            int eventsBefore = trace.Events.Count;
            SpecialTrace.Mark(SpecialTrace.Fall, null, "20 ft");
            SpecialTrace.Mark(SpecialTrace.FlightMove, null);
            SpecialTrace.Mark(null, null, "no kind");
            Assert(trace.SpecialRecords.Count == 2 && trace.SpecialRecords[0].Kind == SpecialTrace.Fall && trace.SpecialRecords[0].Detail == "20 ft"
                   && trace.SpecialRecords[0].By == null && trace.SpecialRecords[1].Kind == SpecialTrace.FlightMove,
                "Channel: a mark reaches the trace's record list (kind, detail; no actor, no key); a mark without a kind is dropped",
                trace.SpecialRecords.Count.ToString());
            Assert(trace.SpecialRecords.Count > 0 && trace.SpecialRecords[0].AfterSeq == eventsBefore,
                "Channel: a record remembers the trace position it follows");
            Assert(trace.Events.Count == eventsBefore, "Channel: recording a mark emits no trace event");
            Assert(ScenarioHooks.DescribeSet() != null && ScenarioHooks.DescribeSet().Contains(nameof(ScenarioHooks.Special)),
                "Channel: DescribeSet names the Special hook while it is set", ScenarioHooks.DescribeSet());
            JsonObj sp = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, null, trace.SpecialRecords).Get("specials") as JsonObj;
            Assert(I(sp, "falls") == 1 && I(sp, "flightMoves") == 1 && I(sp, "npcBreaths") == 0,
                "Channel: the recorded marks reach the columns (1 fall, 1 flying move)", Counts(sp));

            trace.Closed = true;
            SpecialTrace.Mark(SpecialTrace.Fall, null, "after the close");
            Assert(trace.SpecialRecords.Count == 2, "Channel: a closed trace records nothing more");
        }
        finally
        {
            ScenarioHooks.Special = saved;
        }
        // ClearAll resets the hook like every other (checked on a copy of the other hooks' state: none is set in a static pass).
        Action<string, CharacterController, string> before = ScenarioHooks.Special;
        if (ScenarioHooks.DescribeSet() == null)
        {
            ScenarioHooks.Special = (kind, actor, detail) => { };
            ScenarioHooks.ClearAll();
            Assert(ScenarioHooks.Special == null, "Channel: ScenarioHooks.ClearAll resets the Special hook");
        }
        else
        {
            // Another hook is installed (never in a static pass): do not clear it.
            Assert(true, "Channel: ScenarioHooks.ClearAll resets the Special hook (not exercised: other hooks are set)");
        }
        ScenarioHooks.Special = before;
    }

    private static void TestHashIgnoresSpecials()
    {
        ScenarioTrace plain = BuildTrace();
        string hashPlain = ScenarioTrace.Hash(plain.HashLines());

        ScenarioTrace trace = BuildTrace();
        List<string> before = trace.HashLines();
        trace.RecordSpecial(SpecialTrace.Breath, null, "cone");
        trace.RecordSpecial(SpecialTrace.GazeSave, null, "Fort 9 vs 13");
        trace.RecordSpecial(SpecialTrace.ElevationChange, null, "0 to 10");
        JsonObj soak = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, null, Marks().Concat(trace.SpecialRecords).ToList());
        var result = new JobResult { Id = "soak/test", Seed = 1, Rep = 1, Outcome = Outcome.Victory, Verdict = Verdict.Pass, Rounds = 1, Soak = soak };
        JsonObj agg = SoakStats.Aggregate(new List<JobResult> { result });
        List<string> after = trace.HashLines();

        Assert(trace.SpecialRecords.Count == 3, "Hash: the trace holds its three marks");
        Assert(after.SequenceEqual(before), "Hash: recording marks and building and aggregating the soak record add no hashed trace line");
        Assert(ScenarioTrace.Hash(after) == hashPlain, "Hash: the trace hash is the same with and without the marks");
        Assert(after.All(l => SoakStats.SpecialColumns.All(c => !l.Contains(c))), "Hash: no special column name is in the hashed lines");
        Assert(after.All(l => !l.Contains("\"specials\"") && !l.Contains("gaze-save") && !l.Contains("elevation-change")),
            "Hash: no specials block and no mark kind is in the hashed lines");

        JsonObj sa = agg.Get("specials") as JsonObj;
        JsonObj totals = sa?.Get("totals") as JsonObj;
        JsonObj jobsWith = sa?.Get("jobsWith") as JsonObj;
        Assert(sa != null && I(sa, "jobs") == 1 && sa.Get("jobsWithoutSpecialColumns") == null,
            "Aggregate: one job with special columns", sa != null ? Json.Serialize(sa) : "null");
        Assert(totals != null && totals.Get("npcBreaths") is long nb && nb == 2 && totals.Get("gazeSaves") is long gs && gs == 4
               && totals.Get("elevationChanges") is long ec && ec == 3,
            "Aggregate: the totals sum the job's columns (2 NPC breaths, 4 gaze saves, 3 elevation changes)", totals != null ? Json.Serialize(totals) : "null");
        Assert(jobsWith != null && I(jobsWith, "npcBreaths") == 1 && I(jobsWith, "falls") == 1,
            "Aggregate: jobsWith counts the jobs in which a column is above 0");
        var perSeed = agg.Get("perSeed") as List<JsonObj>;
        string compact = perSeed != null && perSeed.Count == 1 ? perSeed[0].Get("specials") as string : null;
        Assert(compact != null && compact.StartsWith("npcBreaths:2,npcBreathEffects:1,gazeSaves:4", StringComparison.Ordinal) && compact.EndsWith("flybyAttacks:1", StringComparison.Ordinal),
            "Aggregate: the per-seed row names the columns that are not 0", compact);

        var none = new JobResult { Id = "soak/test", Seed = 2, Rep = 1, Outcome = Outcome.Victory, Verdict = Verdict.Pass, Rounds = 1, Soak = SoakStats.ForJob(plain.Events, Outcome.Victory, 1) };
        JsonObj two = SoakStats.Aggregate(new List<JobResult> { result, none });
        JsonObj twoWith = (two.Get("specials") as JsonObj)?.Get("jobsWith") as JsonObj;
        var twoRows = two.Get("perSeed") as List<JsonObj>;
        Assert(I(two.Get("specials") as JsonObj, "jobs") == 2 && I(twoWith, "npcBreaths") == 1
               && twoRows != null && twoRows.Count == 2 && (twoRows[1].Get("specials") as string) == "",
            "Aggregate: a job with no mark counts as a job with the columns, all 0 (an empty per-seed text)");
    }

    private static void TestOldRecordUnchanged()
    {
        ScenarioTrace trace = BuildTrace();
        JsonObj with = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, new SoakStats.NpcLive { SlotsLeftAtEnd = 3, ItemUses = 1 }, Marks());
        JsonObj without = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, new SoakStats.NpcLive { SlotsLeftAtEnd = 3, ItemUses = 1 });
        Assert(Json.Serialize(with.Get("sides")) == Json.Serialize(without.Get("sides")), "Old record: the per-side counters do not depend on the marks");
        Assert(Json.Serialize(with.Get("npc")) == Json.Serialize(without.Get("npc")), "Old record: the NPC caster block does not depend on the marks");
        Assert(I(with, "turns") == 3 && I(without, "turns") == 3 && I(with, "npcMaxTurns") == 1 && I(without, "npcMaxTurns") == 1,
            "Old record: turns and npcMaxTurns (the DC1 fallback measure) unchanged");
        List<string> keys = with.Select(kv => kv.Key).ToList();
        // Combat basics step 22c appended the surprise block after the specials (SoakStatsColumnsTests.TestSurpriseColumns).
        int sp = keys.IndexOf("specials");
        Assert(sp >= 0 && keys.IndexOf("npc") >= 0 && keys.IndexOf("npc") < sp && keys.Skip(sp + 1).SequenceEqual(new[] { "surprise" }),
            "Old record: the specials block is added after everything the record already held, followed only by the surprise block", string.Join(",", keys));
    }

    private static void TestRowsAppendOnly()
    {
        ScenarioTrace trace = BuildTrace();
        JsonObj soak = SoakStats.ForJob(trace.Events, Outcome.Victory, 1, null, new SoakStats.NpcLive { SlotsLeftAtEnd = 3, ItemUses = 1 }, Marks());
        var generated = new JsonObj().Set("name", "1 gorgon").Set("dungeonLevel", 8).Set("count", 1);
        var result = new JobResult { Id = "soak/test", Seed = 7, Rep = 1, Outcome = Outcome.Victory, Verdict = Verdict.Pass, Rounds = 1, WallSec = 2.5f, Soak = soak, Generated = generated };

        string dir = Path.Combine(Path.GetTempPath(), "soakstats_specials_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            SoakStats.WriteRows(dir, new[] { result });
            string[] lines = File.ReadAllLines(Path.Combine(dir, SoakStats.RowsFile));
            string[] f = lines.Length == 1 ? lines[0].Split('\t') : new string[0];
            int old = SoakStats.BaseRowColumns + SoakStats.NpcColumns.Length;
            int withSpecials = old + SoakStats.SpecialColumns.Length;
            // Combat basics step 22c appended the two surprise columns after npcMaxTurns (SoakStatsColumnsTests.TestSurpriseColumns).
            Assert(f.Length == withSpecials + 1 + SoakStats.SurpriseColumns.Length && f.Length == 34, "Rows: one line of 12 + 8 + 11 columns, npcMaxTurns and the 2 surprise columns", f.Length.ToString());
            Assert(f.Length >= old && f[0] == "soak/test" && f[1] == "7" && f[3] == "Victory" && f[5] == "1" && f[6] == "3" && f[7] == "2.5"
                   && f[8] == "1 gorgon" && f[9] == "8" && f[10] == "1" && f[11].Contains("Enemy=actors:2")
                   && string.Join("|", f.Skip(12).Take(8)) == "0||3|0|0|0|1|0",
                "Rows: the first 20 columns keep the old layout (the 12 original ones, then the NPC columns)", string.Join(" | ", f.Take(old)));
            Assert(f.Length == 34 && string.Join("|", f.Skip(old).Take(SoakStats.SpecialColumns.Length)) == ExpectedCounts,
                "Rows: the special columns follow the NPC columns, in SpecialColumns order", string.Join("|", f.Skip(old)));
            Assert(f.Length == 34 && f[31] == "1", "Rows: npcMaxTurns (the DC3 and DC1 measure) is column 32, after the special columns", f.Length > 31 ? f[31] : "");

            MethodInfo fromRow = typeof(SoakStats).GetMethod("FromRow", BindingFlags.NonPublic | BindingFlags.Static);
            Assert(fromRow != null, "Rows: SoakStats.FromRow exists");
            if (fromRow == null)
                return;
            var back = fromRow.Invoke(null, new object[] { lines[0] }) as JobResult;
            JsonObj sp = back?.Soak?.Get("specials") as JsonObj;
            Assert(Counts(sp) == ExpectedCounts, "Rows: a new row reads its special columns back", Counts(sp));
            Assert((back?.Soak?.Get("npc") as JsonObj) != null && I(back.Soak.Get("npc") as JsonObj, "npcSlotsLeftAtEnd") == 3,
                "Rows: a new row still reads its NPC columns");
            Assert(I(back?.Soak, SoakStats.NpcMaxTurnsColumn) == 1, "Rows: a new row reads its npcMaxTurns back", I(back?.Soak, SoakStats.NpcMaxTurnsColumn).ToString());
            var noTurns = fromRow.Invoke(null, new object[] { string.Join("\t", f.Take(withSpecials)) }) as JobResult;
            var blank = fromRow.Invoke(null, new object[] { string.Join("\t", f.Take(withSpecials)) + "\t" }) as JobResult;
            Assert(noTurns != null && Counts(noTurns.Soak?.Get("specials") as JsonObj) == ExpectedCounts && noTurns.Soak.Get(SoakStats.NpcMaxTurnsColumn) == null
                   && blank != null && blank.Soak.Get(SoakStats.NpcMaxTurnsColumn) == null,
                "Rows: a 31-column row, or one with an empty last field, reads its special columns and no npcMaxTurns");

            string oldRow = string.Join("\t", f.Take(old));
            var before = fromRow.Invoke(null, new object[] { oldRow }) as JobResult;
            Assert(before != null && before.Seed == 7 && before.Soak?.Get("specials") == null && before.Soak?.Get("npc") is JsonObj
                   && Json.Serialize(before.Soak.Get("sides")) == Json.Serialize(back?.Soak?.Get("sides")),
                "Rows: a 20-column row from before this step still reads, with its NPC columns and no specials record");
            string oldest = string.Join("\t", f.Take(SoakStats.BaseRowColumns));
            var first = fromRow.Invoke(null, new object[] { oldest }) as JobResult;
            Assert(first != null && first.Soak?.Get("specials") == null && first.Soak?.Get("npc") == null,
                "Rows: a 12-column row still reads, with neither block");

            JsonObj agg = SoakStats.Aggregate(new List<JobResult> { back, before });
            JsonObj sa = agg.Get("specials") as JsonObj;
            Assert(sa != null && I(sa, "jobs") == 1 && I(sa, "jobsWithoutSpecialColumns") == 1
                   && (sa.Get("totals") as JsonObj)?.Get("npcBreaths") is long breaths && breaths == 2,
                "Rows: the aggregate counts the old row apart and sums the new one", sa != null ? Json.Serialize(sa) : "null");
            JsonObj an = agg.Get("npc") as JsonObj;
            Assert(an != null && I(an, "jobs") == 2 && an.Get("jobsWithoutNpcColumns") == null,
                "Rows: both rows still count in the NPC caster aggregate");
            // dc3 over merged rows (TST-051): the new row is measured (its enemies started one turn each), the old row is not.
            JsonObj dc3 = an?.Get("dc3") as JsonObj;
            Assert(dc3 != null && I(dc3, "jobsMeasured") == 1 && I(dc3, "endedBeforeNpcSecondTurn") == 1 && I(dc3, "jobsNotMeasured") == 1,
                "Rows: a merged report's dc3 measures the new row and counts the old row as not measured", dc3 != null ? Json.Serialize(dc3) : "null");
            JsonObj allNew = (SoakStats.Aggregate(new List<JobResult> { back }).Get("npc") as JsonObj)?.Get("dc3") as JsonObj;
            Assert(allNew != null && I(allNew, "jobsMeasured") == 1 && allNew.Get("jobsNotMeasured") == null,
                "Rows: with every row measured dc3 has no jobsNotMeasured", allNew != null ? Json.Serialize(allNew) : "null");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }
    }

    /// <summary>The marks as data: the side file, TraceView.Specials and the note for marks no column counts as meant.</summary>
    private static void TestMarksAsData()
    {
        string dir = Path.Combine(Path.GetTempPath(), "soakstats_marks_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            ScenarioTrace none = BuildTrace();
            string nonePath = Path.Combine(dir, "none", "special-marks.jsonl");
            Assert(!none.WriteSpecialMarks(nonePath) && !File.Exists(nonePath), "Marks file: a job without marks writes no file");

            ScenarioTrace trace = BuildTrace();
            int events = trace.Events.Count;
            trace.RecordSpecial(SpecialTrace.Breath, null, "cone");
            trace.RecordSpecial(SpecialTrace.GazeSave, null, "Fort 9 vs 13");
            trace.Emit("round").Set("n", 2);
            trace.RecordSpecial(SpecialTrace.Fall, null);
            string hashBefore = ScenarioTrace.Hash(trace.HashLines());
            string path = Path.Combine(dir, "job", "special-marks.jsonl");
            bool wrote = trace.WriteSpecialMarks(path);
            string[] lines = wrote && File.Exists(path) ? File.ReadAllLines(path) : new string[0];
            Assert(wrote && lines.Length == 3, "Marks file: one line per mark", lines.Length.ToString());
            Assert(lines.Length == 3 && lines[0].Contains("\"i\":1") && lines[0].Contains("\"afterSeq\":" + events) && lines[0].Contains("\"kind\":\"breath\"")
                   && lines[0].Contains("\"detail\":\"cone\"") && lines[0].Contains("\"by\":null") && lines[0].Contains("\"r\":"),
                "Marks file: a line holds i, afterSeq, r, kind, by and detail", lines.Length > 0 ? lines[0] : "");
            Assert(lines.Length == 3 && lines[1].Contains("\"kind\":\"gaze-save\"") && lines[2].Contains("\"i\":3") && lines[2].Contains("\"kind\":\"fall\"")
                   && lines[2].Contains("\"afterSeq\":" + (events + 1)),
                "Marks file: the marks are in order, each after the trace event it follows", lines.Length > 2 ? lines[2] : "");
            Assert(ScenarioTrace.Hash(trace.HashLines()) == hashBefore, "Marks file: writing it leaves the trace hash alone");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }

        List<ScenarioTrace.SpecialRecord> marks = Marks();
        var view = new TraceView(BuildTrace().Events, Outcome.Victory, null, marks);
        Assert(view.Specials().Count == marks.Count, "View: Specials() gives every mark", view.Specials().Count.ToString());
        Assert(view.Specials(SpecialTrace.Breath).Count == 4 && view.Specials(SpecialTrace.Breath, "e1").Count == 2
               && view.Specials(null, "p2").Count(r => r.Kind == SpecialTrace.FlightMove) == 2,
            "View: Specials filters by kind and by actor (4 breath marks, 2 by e1; p2's 2 flying moves)");
        Assert(view.Specials(SpecialTrace.Fall).Count == 1 && view.Specials(SpecialTrace.Fall)[0].Detail == "10 ft" && view.Specials("no-such-kind").Count == 1,
            "View: a mark keeps its detail, and a mark of a kind without a column is still there");
        var bare = new TraceView(BuildTrace().Events, Outcome.Victory, null);
        Assert(bare.Specials().Count == 0 && bare.Specials(SpecialTrace.Breath).Count == 0, "View: a view without marks has none");

        string note = SoakStats.SpecialMarkNote(marks);
        Assert(note != null && note.StartsWith("special marks: 1 of a kind no soak column counts (no-such-kind x1)", StringComparison.Ordinal)
               && note.Contains("; 4 of an npc column's kind by a creature the trace had not keyed"),
            "Note: names the unknown kind and counts the npc-kind marks of unkeyed actors (a stray breather, a mark with no actor, two unkeyed casters)", note);
        Assert(SoakStats.SpecialMarkNote(null) == null && SoakStats.SpecialMarkNote(new List<ScenarioTrace.SpecialRecord>()) == null
               && SoakStats.SpecialMarkNote(new List<ScenarioTrace.SpecialRecord>
               {
                   new ScenarioTrace.SpecialRecord(SpecialTrace.Breath, "e1", null),
                   new ScenarioTrace.SpecialRecord(SpecialTrace.GazeSave, "name:Stray", null),
               }) == null,
            "Note: none without marks, or when every mark has a column and every npc-kind mark a keyed actor");
    }

    private static void TestSpecialsGroups()
    {
        SoakScenarios.SpecialGroup[] groups = SoakScenarios.SpecialGroups;
        Assert(groups.Length == 12 && groups.Select(g => g.Group).SequenceEqual(Enumerable.Range(1, 12)),
            "Groups: twelve groups numbered 1-12", string.Join(",", groups.Select(g => g.Group)));
        Assert(groups.All(g => g.DungeonLevel >= 2 && g.DungeonLevel <= 8 && g.Roll >= 1 && g.Roll <= 100),
            "Groups: every group is a DMG row of dungeon levels 2-8");
        Assert(groups.All(g => !string.IsNullOrEmpty(g.ExpectName) && !string.IsNullOrEmpty(g.CreatureId) && !string.IsNullOrEmpty(g.Slug)
                               && !string.IsNullOrEmpty(g.Issue) && g.Row == g.DungeonLevel + "/" + g.Row.Substring(g.Row.IndexOf('/') + 1)
                               && g.Row.Substring(g.Row.IndexOf('/') + 1).StartsWith(g.Roll.ToString(), StringComparison.Ordinal)),
            "Groups: every group names its row (level/roll range), the fragment its row must contain, its creature id, its slug and its issue");
        Assert(groups.Select(g => g.Slug).Distinct().Count() == 12 && groups.Select(g => g.Row).Distinct().Count() == 12,
            "Groups: twelve different slugs and rows");
        string order = string.Join(",", groups.Select(g => g.CreatureId));
        Assert(order == "basilisk,medusa,umber_hulk,ghast,mummy,behir,gorgon,dragon_brass_wyrmling,fire_mephit,barghest,lantern_archon,manticore",
            "Groups: the plan's order (basilisk, medusa, umber hulk, ghasts, mummy, behir, gorgon, brass wyrmling, fire mephit, barghest, lantern archons, manticore)", order);
        var runs = new int[13];
        bool inRange = true;
        for (int seed = 1; seed <= 48; seed++)
        {
            int g = SoakScenarios.SpecialGroupForSeed(seed);
            if (g < 1 || g > 12) { inRange = false; continue; }
            runs[g]++;
        }
        Assert(inRange && runs.Skip(1).All(n => n == 4), "Groups: seeds 1-48 run each group four times", string.Join(",", runs.Skip(1)));
        Assert(SoakScenarios.SpecialGroupForSeed(1) == 1 && SoakScenarios.SpecialGroupForSeed(12) == 12 && SoakScenarios.SpecialGroupForSeed(13) == 1
               && SoakScenarios.SpecialGroupForSeed(48) == 12,
            "Groups: group = ((seed - 1) mod 12) + 1");
        string[] wantIssues = { "CRE-076", "CRE-077", "AI-033", "AI-008", "CRE-031", "CRE-079", "CRE-017", "GRID-027" };
        Assert(wantIssues.All(i => groups.Any(g => g.Issue == i)) && groups.All(g => wantIssues.Contains(g.Issue)),
            "Groups: the pinned issues are the eight a later batch 16 step closes", string.Join(",", groups.Select(g => g.Issue).Distinct()));
    }

    /// <summary>
    /// Every known-behaviour pin of rules/specials-spawn-* names an issue that still has its entry in
    /// docs/issues/&lt;PREFIX&gt;.md ("- **ID**"). The harness has no stale-pin check, so a step that fixes one of these
    /// issues and deletes its entry, but leaves the scenario's pin Known, fails here.
    /// </summary>
    private static void TestPinsNameOpenIssues()
    {
        string issuesDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "docs", "issues");
        var defs = SpecialsScenarios.All().Where(d => d != null).ToList();
        Assert(defs.Count == SoakScenarios.SpecialGroups.Length, "Pins: one rules/specials-spawn scenario per group", defs.Count.ToString());
        var pins = new List<KeyValuePair<string, string>>();
        foreach (ScenarioDef def in defs)
            foreach (Expectation e in def.Expectations)
                if (!string.IsNullOrEmpty(e.KnownIssue))
                    pins.Add(new KeyValuePair<string, string>(def.Id, e.KnownIssue));
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var stale = new List<string>();
        foreach (KeyValuePair<string, string> pin in pins)
        {
            int dash = pin.Value.IndexOf('-');
            string prefix = dash > 0 ? pin.Value.Substring(0, dash) : pin.Value;
            if (!texts.TryGetValue(prefix, out string text))
            {
                string file = Path.Combine(issuesDir, prefix + ".md");
                text = File.Exists(file) ? File.ReadAllText(file) : "";
                texts[prefix] = text;
            }
            if (text.IndexOf("- **" + pin.Value + "**", StringComparison.Ordinal) < 0)
                stale.Add(pin.Key + " pins " + pin.Value);
        }
        Assert(stale.Count == 0, "Pins: every known-behaviour pin names an issue with an entry in docs/issues (" + pins.Count + " pins, "
                                 + pins.Select(p => p.Value).Distinct().Count() + " issues)", string.Join("; ", stale));
    }
}
}
#endif
