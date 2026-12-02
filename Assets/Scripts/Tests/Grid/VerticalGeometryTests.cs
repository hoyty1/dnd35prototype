using System.Collections.Generic;
using UnityEngine;

namespace Tests.Grid
{
/// <summary>
/// Heights and distance in three dimensions (batch 16 step 3, docs/designs/mm_specials_batch16.md: delegated RAW
/// readings DR7 and DR10; GRID-027). Checks:
/// - DR7: a space is as tall as it is wide (PHB p.149 Table 8-4), an elevation is stored in 5-ft steps and never below 0;
/// - DR10: the vertical gap V (0 when the spaces overlap in height, else gap / 5 + 1), the 5-10-5 combination and the
///   Chebyshev count, and the plan's examples (a Medium creature on the ground reaches a flier at 5 ft but not at 10 ft
///   with 5-ft reach; 10-ft reach reaches 10 ft);
/// - with both creatures on the ground, CharacterController.GetMinimumDistanceToTarget (both metrics) equals today's
///   footprint distance for every pair of squares on a 10-by-10 board (Medium and Medium, Large and Medium);
/// - a placed height adds the vertical term, and SetElevation is the one writer (normalized, marked, idempotent).
/// The math runs in either mode; the controller checks need Play mode (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class VerticalGeometryTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== VERTICAL GEOMETRY TESTS (batch 16 step 3) ==========");

        try
        {
            TestHeightsBySize();
            TestNormalizeElevation();
            TestVerticalGap();
            TestDistanceTable();
            if (Application.isPlaying && GameManager.Instance != null)
            {
                TestGroundDistanceUnchanged();
                TestPlacedHeight();
                TestSetElevationWriter();
            }
            else
            {
                Debug.Log("  [SKIP] The controller checks need Play mode with a scene GameManager (TST-009).");
            }
        }
        finally
        {
            foreach (CharacterController c in _created)
            {
                if (c == null)
                    continue;
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Grid != null)
                    gm.Grid.ClearCreatureOccupancy(c);
                TokenView view = c.View;
                Object.DestroyImmediate(c.gameObject);
                if (view != null)
                    Object.DestroyImmediate(view.gameObject);
            }
            _created.Clear();
        }

        Debug.Log($"========== Vertical Geometry Results: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}");
        }
    }

    // -- DR7 --

    private static void TestHeightsBySize()
    {
        var table = new (SizeCategory size, float feet)[]
        {
            (SizeCategory.Fine, 0.5f), (SizeCategory.Diminutive, 1f), (SizeCategory.Tiny, 2.5f), (SizeCategory.Small, 5f),
            (SizeCategory.Medium, 5f), (SizeCategory.Large, 10f), (SizeCategory.Huge, 15f), (SizeCategory.Gargantuan, 20f),
            (SizeCategory.Colossal, 30f),
        };
        foreach (var row in table)
            Assert(Mathf.Approximately(VerticalGeometry.SpaceHeightFeet(row.size), row.feet),
                $"DR7: a {row.size} space is {row.feet} ft tall (PHB p.149 Table 8-4; got {VerticalGeometry.SpaceHeightFeet(row.size)})");
        foreach (SizeCategory size in System.Enum.GetValues(typeof(SizeCategory)))
            if (size >= SizeCategory.Small)
                Assert(Mathf.Approximately(VerticalGeometry.SpaceHeightFeet(size), size.GetSpaceWidthSquares() * 5f),
                    $"DR7: a {size} space is as tall as it is wide ({size.GetSpaceWidthSquares()} squares)");
    }

    private static void TestNormalizeElevation()
    {
        Assert(VerticalGeometry.NormalizeElevationFeet(-5) == 0, "DR7: an elevation is never below the ground");
        Assert(VerticalGeometry.NormalizeElevationFeet(0) == 0 && VerticalGeometry.NormalizeElevationFeet(15) == 15, "DR7: 0 and 15 ft are stored as given");
        Assert(VerticalGeometry.NormalizeElevationFeet(12) == 10 && VerticalGeometry.NormalizeElevationFeet(4) == 0, "DR7: an elevation is stored in 5-ft steps (rounded down)");
    }

    // -- DR10 --

    private static void TestVerticalGap()
    {
        // Medium on the ground (0-5 ft) against a Medium space at each elevation.
        Assert(VerticalGeometry.VerticalGapSquares(0f, 5f, 0f, 5f) == 0, "DR10: two Medium spaces on the ground overlap: V = 0");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 5f, 5f, 5f) == 1, "DR10: a Medium space at 5 ft sits on one on the ground: V = 1 (adjacent)");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 5f, 10f, 5f) == 2, "DR10: at 10 ft the gap is 5 ft: V = 2");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 5f, 15f, 5f) == 3, "DR10: at 15 ft the gap is 10 ft: V = 3");
        Assert(VerticalGeometry.VerticalGapSquares(15f, 5f, 0f, 5f) == 3, "DR10: V is symmetric");
        // Large on the ground (0-10 ft).
        Assert(VerticalGeometry.VerticalGapSquares(0f, 10f, 5f, 5f) == 0, "DR10: a Medium space at 5 ft overlaps a Large one on the ground: V = 0");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 10f, 10f, 5f) == 1, "DR10: a Medium space at 10 ft sits on a Large one on the ground: V = 1");
        // Small spaces.
        Assert(VerticalGeometry.VerticalGapSquares(0f, 2.5f, 0f, 2.5f) == 0, "DR10: two Tiny spaces on the ground overlap: V = 0");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 2.5f, 5f, 5f) == 1, "DR10: a 2.5-ft gap rounds down: V = 1");
        Assert(VerticalGeometry.VerticalGapSquares(0f, 0.5f, 10f, 5f) == 2, "DR10: a Fine space on the ground and a Medium at 10 ft: gap 9.5 ft, V = 2");
    }

    private static void TestDistanceTable()
    {
        for (int h = 0; h <= 8; h++)
        {
            Assert(VerticalGeometry.Distance3D(h, 0) == h && VerticalGeometry.Chebyshev3D(h, 0) == h
                   && VerticalGeometry.Combine(h, 0, false) == h && VerticalGeometry.Combine(h, 0, true) == h,
                $"DR10: with V = 0 the distance is H ({h})");
            for (int v = 0; v <= 8; v++)
            {
                int want = Mathf.Max(h, v) + Mathf.Min(h, v) / 2;
                Assert(VerticalGeometry.Distance3D(h, v) == want && VerticalGeometry.Distance3D(v, h) == want,
                    $"DR10: H {h}, V {v} is {want} squares (the larger plus half the smaller, rounded down)");
                // The 5-10-5 rule on the grid gives the same count for a (h, v) step pattern (PHB p.147).
                Assert(VerticalGeometry.Distance3D(h, v) == SquareGridUtils.GetDistance(Vector2Int.zero, new Vector2Int(h, v)),
                    $"DR10: H {h}, V {v} counts as the PHB's diagonal rule on a grid");
                Assert(VerticalGeometry.Chebyshev3D(h, v) == Mathf.Max(h, v), $"DR10: the Chebyshev count of H {h}, V {v} is {Mathf.Max(h, v)}");
            }
        }
        // The plan's examples: a Medium creature on the ground beside a flier (H = 1).
        int reachAt5 = VerticalGeometry.Combine(1, VerticalGeometry.VerticalGapSquares(0f, 5f, 5f, 5f), true);
        int reachAt10 = VerticalGeometry.Combine(1, VerticalGeometry.VerticalGapSquares(0f, 5f, 10f, 5f), true);
        Assert(reachAt5 == 1, "DR10: a 5-ft reach (1 square) reaches an adjacent flier at 5 ft");
        Assert(reachAt10 == 2, "DR10: a 5-ft reach does not reach an adjacent flier at 10 ft, a 10-ft reach (2 squares) does");
    }

    // -- Controllers (Play mode) --

    private static CharacterController Create(string name, SizeCategory size)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        controller.Init(stats, new Vector2Int(-64, -64), null, null);
        controller.SetTeam(CharacterTeam.Player);
        if (stats.CurrentSizeCategory != size)
        {
            stats.SetBaseSizeCategory(size);
            stats.ResetCurrentSizeToBase();
        }
        _created.Add(controller);
        return controller;
    }

    /// <summary>Today's distance: the nearest squares of the two footprints (the loop before step 3).</summary>
    private static int FootprintDistance(CharacterController a, CharacterController b, bool chebyshev)
    {
        List<Vector2Int> mine = a.GetOccupiedSquares();
        List<Vector2Int> theirs = b.GetOccupiedSquares();
        int best = int.MaxValue;
        foreach (Vector2Int m in mine)
            foreach (Vector2Int t in theirs)
            {
                int d = chebyshev ? SquareGridUtils.GetChebyshevDistance(m, t) : SquareGridUtils.GetDistance(m, t);
                if (d < best)
                    best = d;
            }
        return best == int.MaxValue ? 0 : best;
    }

    private static void TestGroundDistanceUnchanged()
    {
        CharacterController a = Create("VG_A", SizeCategory.Medium);
        CharacterController b = Create("VG_B", SizeCategory.Medium);
        CharacterController big = Create("VG_Large", SizeCategory.Large);
        Assert(big.GetVisualSquaresOccupied() == 2, "Control: the Large creature fills 2 by 2 squares");
        Assert(a.ElevationFeet == 0 && b.ElevationFeet == 0 && big.ElevationFeet == 0, "A new creature is on the ground (elevation 0)");

        int pairs = 0, mismatches = 0;
        string first = null;
        for (int ax = 0; ax < 10; ax++)
            for (int ay = 0; ay < 10; ay++)
            {
                a.GridPosition = new Vector2Int(ax, ay);
                big.GridPosition = new Vector2Int(ax, ay);
                for (int bx = 0; bx < 10; bx++)
                    for (int by = 0; by < 10; by++)
                    {
                        b.GridPosition = new Vector2Int(bx, by);
                        pairs++;
                        foreach (bool cheb in new[] { true, false })
                        {
                            if (a.GetMinimumDistanceToTarget(b, cheb) != FootprintDistance(a, b, cheb)
                                || b.GetMinimumDistanceToTarget(big, cheb) != FootprintDistance(b, big, cheb))
                            {
                                mismatches++;
                                if (first == null)
                                    first = $"({ax},{ay}) to ({bx},{by}) chebyshev={cheb}";
                            }
                        }
                    }
            }
        Assert(pairs == 10000 && mismatches == 0,
            $"Both on the ground, the creature distance equals today's footprint distance for every pair of squares on a 10-by-10 board, both metrics, Medium-Medium and Medium-Large ({pairs} pairs, {mismatches} mismatches{(first != null ? ", first " + first : "")})");
    }

    private static void TestPlacedHeight()
    {
        CharacterController ground = Create("VG_Ground", SizeCategory.Medium);
        CharacterController flier = Create("VG_Flier", SizeCategory.Medium);
        ground.GridPosition = new Vector2Int(3, 3);
        flier.GridPosition = new Vector2Int(4, 3);
        try
        {
            flier.SetElevation(5, "test");
            Assert(ground.GetMinimumDistanceToTarget(flier, true) == 1 && flier.GetMinimumDistanceToTarget(ground, true) == 1,
                "DR10: an adjacent flier at 5 ft is 1 square away (within 5-ft reach)");
            flier.SetElevation(10, "test");
            Assert(ground.GetMinimumDistanceToTarget(flier, true) == 2, "DR10: an adjacent flier at 10 ft is 2 squares away (beyond 5-ft reach, within 10 ft)");
            flier.SetElevation(15, "test");
            Assert(ground.GetMinimumDistanceToTarget(flier, true) == 3 && ground.GetMinimumDistanceToTarget(flier, false) == 3,
                "DR10: an adjacent flier at 15 ft is 3 squares away in both metrics (H 1, V 3)");
            flier.GridPosition = new Vector2Int(6, 5); // H: Chebyshev 3, 5-10-5 4
            // Batch 16 step 4 (GRID-008's vertical half): across a height the Chebyshev metric takes the larger count only up
            // to 2 squares (the 10-ft reach exception, PHB p.137, p.149) and the 5-10-5 count beyond: 3 + 3/2 = 4.
            Assert(ground.GetMinimumDistanceToTarget(flier, true) == 4 && ground.GetMinimumDistanceToTarget(flier, false) == 5,
                "DR10: H 3 by Chebyshev and 4 by 5-10-5, V 3: the Chebyshev metric beyond 2 squares is 5-10-5 of (3, 3) = 4 (GRID-008), 5-10-5 4 + 3/2 = 5");
            flier.SetElevation(0, "test");
            Assert(ground.GetMinimumDistanceToTarget(flier, true) == 3 && ground.GetMinimumDistanceToTarget(flier, false) == 4,
                "Back on the ground, the distance is the horizontal one again (3 and 4)");
        }
        finally
        {
            flier.SetElevation(0, "test cleanup");
        }
    }

    private static void TestSetElevationWriter()
    {
        CharacterController c = Create("VG_Writer", SizeCategory.Medium);
        var marks = new List<string>();
        System.Action<string, CharacterController, string> previous = ScenarioHooks.Special;
        ScenarioHooks.Special = (kind, actor, detail) => { if (actor == c) marks.Add(kind + ":" + detail); };
        try
        {
            c.SetElevation(12, "test");
            Assert(c.ElevationFeet == 10, "SetElevation stores DR7's 5-ft step (12 ft -> 10 ft)");
            Assert(marks.Count == 1 && marks[0].StartsWith(SpecialTrace.ElevationChange + ":0->10 ft"), "SetElevation marks the change (SpecialTrace.ElevationChange): " + string.Join(";", marks));
            c.SetElevation(10, "test");
            Assert(marks.Count == 1, "Setting the same elevation again marks nothing");
            c.SetElevation(-5, "test");
            Assert(c.ElevationFeet == 0 && marks.Count == 2, "SetElevation never goes below the ground, and marks the change back");
        }
        finally
        {
            ScenarioHooks.Special = previous;
            c.SetElevation(0, "test cleanup");
        }
    }
}
}
