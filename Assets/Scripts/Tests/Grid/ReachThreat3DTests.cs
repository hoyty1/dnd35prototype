using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Grid
{
/// <summary>
/// Reach, threat, flanking, higher ground and range in three dimensions (batch 16 step 4, docs/designs/mm_specials_batch16.md:
/// delegated RAW readings DR10, DR14 and DR15, R14; GRID-027). Checks:
/// - reach by DR10 (PHB p.147 by analogy): a Medium creature on the ground with a longsword (5 ft) reaches a Medium flier
///   beside it at 0 and 5 ft but not at 10, 15 or 20 ft; with a longspear (10 ft, no adjacent foe, PHB p.113) it reaches
///   one at 10 ft but not at 0, 5, 15 or 20 ft (ThreatensWith, IsTargetInCurrentWeaponRange, AttackLegality through the AI
///   guard, and the PC's highlight test, which reads IsTargetInCurrentWeaponRange);
/// - threat at a height: ThreatSystem.GetThreatenedSquaresAt and GetThreatenedSquaresAgainst (the 3x3 block at 0 and 5 ft,
///   nothing at 10 ft for 5-ft reach; the longspear's ring at 0 ft and its whole 5x5 block at 10 ft), IsSquareThreatened,
///   GetThreateningEnemies, the movement AoO analysis (a flier at 10 ft passes a swordsman without provoking, one at 5 ft
///   provokes) and the knowledge fact ThreatensSpaceOf; on the ground every set equals GetThreatenedSquares;
/// - flanking by DR15 (CombatUtils.IsFlankingAcrossHeights, IsAttackerFlanking): the line between the centres must enter
///   the target's space through one face and leave through the opposite face; above and below flank, above-and-west with
///   east does not (top face, then east face), straight above with beside does not, two on the same side do not, and a
///   flier 5 ft up to the west threatens but does not flank; with no height the 2D test is unchanged;
/// - GRID-008's vertical half (VerticalGeometry.Combine): across a height the Chebyshev count holds up to 2 squares (the
///   10-ft reach exception) and the 5-10-5 count beyond, so a 15-ft reach does not reach H 3, V 3 and does reach H 3, V 1;
/// - higher ground by DR14 (PHB p.151, R14): +1 on a melee attack (BuildAttackBonus.HigherGroundBonus) when the bottom of
///   the attacker's space is above the target's; none for a ranged attack, for the creature below, or on the ground;
/// - range by DR10: a spell's range to a flier 30 ft above (CasterLevelRules.DistanceToTarget, the creature overload of
///   AoESystem.IsWithinCastingRange) and the creature primitives (GetMinimumDistanceToTargetFrom, GetMinimumDistanceToCell)
///   equal to the old footprint counts on the ground;
/// - PURE on the ground for a Large creature: the anchor measures of the emanations, the domain turnings, Halt Undead and
///   the ghoul touch's stench (AnchorToCellDistanceSquares, AnchorDistanceSquares) keep the old anchor count where the
///   nearest square of the Large space is closer (SPL-355), and a Magic Circle's membership is unchanged.
/// Play mode only (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class ReachThreat3DTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== REACH, THREAT AND RANGE 3D TESTS (batch 16 step 4) ==========");

        if (!Application.isPlaying || GameManager.Instance == null)
        {
            Debug.Log("  [SKIP] Needs Play mode with a scene GameManager (TST-009).");
            Debug.Log($"========== Reach Threat 3D Results: {_passed} passed, {_failed} failed ==========");
            return;
        }

        try
        {
            ItemDatabase.Init();
            TestReachByHeight();
            TestThreatAtHeight();
            TestGroundThreatUnchanged();
            TestPathAoOsByHeight();
            TestFlanking3D();
            TestVerticalReachBeyondTenFeet();
            TestHigherGround();
            TestRangeByHeight();
            TestPrimitivesOnGround();
            TestLargeAnchorMeasuresOnGround();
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

        Debug.Log($"========== Reach Threat 3D Results: {_passed} passed, {_failed} failed ==========");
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

    // -- Fixtures --

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, 3, "Fighter", 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 18);
        controller.Init(stats, pos, null, null);
        inventory.Init(stats);
        controller.SetTeam(team);
        controller.GridPosition = pos;
        controller.StartNewTurn();
        ThreatSystem.ResetAoOForTurn(controller);
        _created.Add(controller);
        return controller;
    }

    private static void Equip(CharacterController c, string itemId)
    {
#pragma warning disable CS0618 // the longsword's and longspear's string ids (no ItemID for the longspear)
        ItemData item = ItemDatabase.CloneItem(itemId);
#pragma warning restore CS0618
        InventoryComponent inv = c.GetComponent<InventoryComponent>();
        inv.CharacterInventory.LeftHandSlot = null;
        inv.CharacterInventory.HandsSlot = null;
        inv.CharacterInventory.DirectEquip(item, EquipSlot.RightHand);
        inv.CharacterInventory.RecalculateStats();
    }

    private static void Ground(params CharacterController[] cs)
    {
        foreach (CharacterController c in cs)
            if (c != null)
                c.SetElevation(0, "test cleanup");
    }

    private static List<CharacterController> All(params CharacterController[] cs) => new List<CharacterController>(cs);

    // -- Reach (DR10) --

    private static void TestReachByHeight()
    {
        CharacterController ground = Create("RT_Ground", new Vector2Int(3, 3), CharacterTeam.Player);
        CharacterController flier = Create("RT_Flier", new Vector2Int(4, 3), CharacterTeam.Enemy);
        try
        {
            Equip(ground, ItemIDs.LONGSWORD);
            int[] heights = { 0, 5, 10, 15, 20 };
            bool[] swordReaches = { true, true, false, false, false };
            for (int i = 0; i < heights.Length; i++)
            {
                flier.SetElevation(heights[i], "test");
                bool w = swordReaches[i];
                Assert(ground.ThreatensWith(flier) == w, $"longsword: a flier beside at {heights[i]} ft is {(w ? "" : "not ")}threatened (DR10)");
                Assert(ground.IsTargetInCurrentWeaponRange(flier) == w, $"longsword: a flier beside at {heights[i]} ft is {(w ? "" : "not ")}in melee reach (the PC highlight test)");
                Assert(AiAttackGuard.Check(ground, flier).Ok == w, $"longsword: the AI attack guard {(w ? "allows" : "refuses")} a flier beside at {heights[i]} ft (owner rule 2026-10-29)");
            }

            Equip(ground, ItemIDs.LONGSPEAR);
            bool[] spearReaches = { false, false, true, false, false };
            for (int i = 0; i < heights.Length; i++)
            {
                flier.SetElevation(heights[i], "test");
                bool w = spearReaches[i];
                Assert(ground.ThreatensWith(flier) == w, $"longspear: a flier beside at {heights[i]} ft is {(w ? "" : "not ")}threatened (reach 10 ft, no adjacent foe; DR10, PHB p.113)");
                Assert(AiAttackGuard.Check(ground, flier).Ok == w, $"longspear: the AI attack guard {(w ? "allows" : "refuses")} a flier beside at {heights[i]} ft");
            }

            // Straight above (the same square, H = 0): V alone.
            flier.GridPosition = ground.GridPosition;
            flier.SetElevation(10, "test");
            Assert(ground.ThreatensWith(flier), "longspear: a flier straight above at 10 ft is reached (V 2)");
            Equip(ground, ItemIDs.LONGSWORD);
            Assert(!ground.ThreatensWith(flier), "longsword: a flier straight above at 10 ft is not reached (V 2)");
            flier.SetElevation(5, "test");
            Assert(ground.ThreatensWith(flier), "longsword: a flier straight above at 5 ft is reached (spaces stacked are adjacent, V 1)");
        }
        finally
        {
            Ground(flier);
        }
    }

    // -- Threat at a height --

    private static void TestThreatAtHeight()
    {
        CharacterController sword = Create("RT_Sword", new Vector2Int(8, 8), CharacterTeam.Enemy);
        CharacterController mover = Create("RT_Mover", new Vector2Int(9, 8), CharacterTeam.Player);
        try
        {
            Equip(sword, ItemIDs.LONGSWORD);
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 0, 5f).Count == 9, "longsword: 9 squares at the ground (the 8 around and its own)");
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 5, 5f).Count == 9, "longsword: 9 squares for a Medium space at 5 ft (V 1)");
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 10, 5f).Count == 0, "longsword: nothing for a Medium space at 10 ft (V 2)");
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 0, 10f).Count == 9, "longsword: a Large space on the ground: 9 squares (V 0)");

            mover.SetElevation(10, "test");
            Assert(!ThreatSystem.IsSquareThreatened(mover.GridPosition, mover, All(sword, mover)), "IsSquareThreatened: a flier at 10 ft beside a swordsman is not threatened");
            Assert(ThreatSystem.GetThreateningEnemies(mover.GridPosition, mover, All(sword, mover)).Count == 0, "GetThreateningEnemies: no threatener for a flier at 10 ft");
            Assert(!DND35.AI.Knowledge.KnowledgeFacts.ThreatensSpaceOf(sword, mover), "KnowledgeFacts.ThreatensSpaceOf: false for a flier at 10 ft");
            mover.SetElevation(5, "test");
            Assert(ThreatSystem.IsSquareThreatened(mover.GridPosition, mover, All(sword, mover)), "IsSquareThreatened: a flier at 5 ft beside a swordsman is threatened");
            Assert(DND35.AI.Knowledge.KnowledgeFacts.ThreatensSpaceOf(sword, mover), "KnowledgeFacts.ThreatensSpaceOf: true for a flier at 5 ft");

            Equip(sword, ItemIDs.LONGSPEAR);
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 0, 5f).Count == 16, "longspear: the 16-square ring at 10 ft on the ground");
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 5, 5f).Count == 16, "longspear: the same ring at 5 ft (V 1 inside the dead zone)");
            HashSet<Vector2Int> high = ThreatSystem.GetThreatenedSquaresAt(sword, 10, 5f);
            Assert(high.Count == 25 && high.Contains(sword.GridPosition), "longspear: at 10 ft its whole 5x5 block, its own square included (V 2)");
            Assert(ThreatSystem.GetThreatenedSquaresAt(sword, 15, 5f).Count == 0, "longspear: nothing at 15 ft (V 3)");

            // A threatener in the air reaches down: a swordsman at 5 ft threatens the ground squares around it.
            Equip(sword, ItemIDs.LONGSWORD);
            sword.SetElevation(5, "test");
            mover.SetElevation(0, "test");
            Assert(ThreatSystem.GetThreatenedSquares(sword, log: false).Count == 9, "a swordsman at 5 ft threatens the 9 ground squares (V 1)");
            Assert(ThreatSystem.IsSquareThreatened(mover.GridPosition, mover, All(sword, mover)), "a ground creature beside a swordsman at 5 ft is threatened");
            sword.SetElevation(10, "test");
            Assert(ThreatSystem.GetThreatenedSquares(sword, log: false).Count == 0, "a swordsman at 10 ft threatens no ground square (V 2)");
            Assert(!ThreatSystem.IsSquareThreatened(mover.GridPosition, mover, All(sword, mover)), "a ground creature beside a swordsman at 10 ft is not threatened");
        }
        finally
        {
            Ground(sword, mover);
        }
    }

    private static void TestGroundThreatUnchanged()
    {
        CharacterController a = Create("RT_GroundA", new Vector2Int(5, 5), CharacterTeam.Enemy);
        CharacterController b = Create("RT_GroundB", new Vector2Int(6, 6), CharacterTeam.Player);
        Equip(a, ItemIDs.LONGSPEAR);
        bool same = true;
        HashSet<Vector2Int> ground = ThreatSystem.GetThreatenedSquares(a, log: false);
        same &= ground.SetEquals(ThreatSystem.GetThreatenedSquaresAgainst(a, b));
        same &= ground.SetEquals(ThreatSystem.GetThreatenedSquaresAtGap(a, 0, log: false));
        Equip(a, ItemIDs.LONGSWORD);
        ground = ThreatSystem.GetThreatenedSquares(a, log: false);
        same &= ground.SetEquals(ThreatSystem.GetThreatenedSquaresAgainst(a, b));
        Assert(same, "on the ground the threat against a mover equals the ground threat (longspear and longsword)");
    }

    private static void TestPathAoOsByHeight()
    {
        CharacterController sword = Create("RT_PathSword", new Vector2Int(12, 12), CharacterTeam.Enemy);
        CharacterController mover = Create("RT_PathMover", new Vector2Int(11, 12), CharacterTeam.Player);
        try
        {
            Equip(sword, ItemIDs.LONGSWORD);
            var path = new List<Vector2Int> { new Vector2Int(10, 12), new Vector2Int(9, 12) };
            mover.SetElevation(10, "test");
            Assert(ThreatSystem.AnalyzePathForAoOs(mover, path, All(sword, mover)).Count == 0,
                "a flier at 10 ft leaving a swordsman's side provokes nothing (it is out of its reach; DR10)");
            mover.SetElevation(5, "test");
            Assert(ThreatSystem.AnalyzePathForAoOs(mover, path, All(sword, mover)).Count == 1,
                "a flier at 5 ft leaving a swordsman's side provokes once (PHB p.137)");
            mover.SetElevation(10, "test");
            Assert(ThreatSystem.AnalyzePathForAoOs(mover, path, All(sword, mover), pathElevationsFeet: new List<int> { 10, 10 }).Count == 0,
                "the path's elevations: a flier that keeps 10 ft provokes nothing");
            mover.SetElevation(5, "test");
            Assert(ThreatSystem.AnalyzePathForAoOs(mover, new List<Vector2Int> { new Vector2Int(11, 11), new Vector2Int(11, 10) }, All(sword, mover),
                    pathElevationsFeet: new List<int> { 10, 10 }).Count == 1,
                "the path's elevations: the square left first is at the mover's start height (5 ft), so it provokes");
            mover.SetElevation(10, "test");
            Assert(ThreatSystem.AnalyzePathForAoOs(mover, new List<Vector2Int> { new Vector2Int(11, 11), new Vector2Int(11, 10) }, All(sword, mover),
                    pathElevationsFeet: new List<int> { 5, 5 }).Count == 1,
                "the path's elevations: a flier that dives to 5 ft beside the swordsman and leaves that square provokes");
        }
        finally
        {
            Ground(mover);
        }
    }

    // -- Flanking (DR15) --

    private static void TestFlanking3D()
    {
        Vector2Int t = new Vector2Int(5, 5);
        // Medium spaces: the target on the ground (0-5 ft) unless given a height; a flier at 5 ft sits on the cube above.
        bool F(Vector2Int a, int aFeet, Vector2Int b, int bFeet, int targetFeet = 0)
            => CombatUtils.IsFlankingAcrossHeights(new[] { a }, aFeet, 5f, new[] { b }, bFeet, 5f, new[] { t }, targetFeet, 5f);
        Assert(F(new Vector2Int(4, 5), 0, new Vector2Int(6, 5), 0) && !F(new Vector2Int(4, 5), 0, new Vector2Int(4, 6), 0),
            "DR15 at one height: west and east flank, west and north-west do not (PHB p.153)");
        Assert(F(new Vector2Int(4, 4), 0, new Vector2Int(6, 6), 0),
            "DR15 at one height: opposite corners flank (corners of the borders count, PHB p.153)");
        Assert(F(t, 10, t, 0, targetFeet: 5), "DR15: a flier straight above and a creature straight below a target aloft flank (top face, bottom face)");
        Assert(!F(new Vector2Int(4, 5), 5, new Vector2Int(6, 5), 0),
            "DR15: a flier above and to the west does not flank with a foe to the east (the line enters through the top, leaves through the east face)");
        Assert(!F(t, 5, new Vector2Int(6, 5), 0), "DR15: a flier straight above does not flank with a foe beside the target");
        Assert(!F(new Vector2Int(4, 5), 5, new Vector2Int(4, 6), 0), "DR15: two attackers on the same side do not flank, one of them above");
        Assert(F(new Vector2Int(4, 5), 5, new Vector2Int(6, 5), 5, targetFeet: 5),
            "DR15: two fliers west and east of a flier at their height flank");
        // A Large flanker counts when any cube of its space does (PHB p.153's exception): its upper cubes level with the target.
        Assert(CombatUtils.IsFlankingAcrossHeights(
                new[] { new Vector2Int(3, 5), new Vector2Int(4, 5), new Vector2Int(3, 6), new Vector2Int(4, 6) }, 0f, 10f,
                new[] { new Vector2Int(6, 5) }, 5f, 5f, new[] { t }, 5f, 5f),
            "DR15: a Large creature on the ground to the west flanks a flier at 5 ft with a flier at 5 ft to the east (its upper cubes are level)");

        CharacterController target = Create("RT_FlankTarget", new Vector2Int(15, 5), CharacterTeam.Enemy);
        CharacterController west = Create("RT_FlankWest", new Vector2Int(14, 5), CharacterTeam.Player);
        CharacterController east = Create("RT_FlankEast", new Vector2Int(16, 5), CharacterTeam.Player);
        try
        {
            Equip(west, ItemIDs.LONGSWORD);
            Equip(east, ItemIDs.LONGSWORD);
            List<CharacterController> all = All(target, west, east);
            Assert(CombatUtils.IsAttackerFlanking(west, target, all, out _), "on the ground the two flank (PHB p.153)");
            west.SetElevation(5, "test");
            Assert(west.ThreatensWith(target) && !CombatUtils.IsAttackerFlanking(west, target, all, out _) && !CombatUtils.IsAttackerFlanking(east, target, all, out _),
                "a flier at 5 ft to the west threatens the target but does not flank with the foe to the east (DR15: top face, then east face)");
            west.SetElevation(10, "test");
            Assert(!CombatUtils.IsAttackerFlanking(west, target, all, out _) && !CombatUtils.IsAttackerFlanking(east, target, all, out _),
                "a flier at 10 ft out of reach neither threatens nor helps flank (PHB p.153: only a threatening creature flanks)");
        }
        finally
        {
            Ground(west);
        }
    }

    // -- GRID-008's vertical half --

    private static void TestVerticalReachBeyondTenFeet()
    {
        Assert(VerticalGeometry.Combine(3, 3, true) == 4 && VerticalGeometry.Combine(3, 1, true) == 3,
            "GRID-008 (vertical): a 15-ft reach (3 squares) does not reach H 3, V 3 (4 squares by 5-10-5) and reaches H 3, V 1");
        Assert(VerticalGeometry.Combine(2, 2, true) == 2 && VerticalGeometry.Combine(1, 2, true) == 2 && VerticalGeometry.Combine(2, 1, true) == 2,
            "the 10-ft reach exception holds across heights (PHB p.137, p.149): H 2, V 2 is 2 squares");
        Assert(VerticalGeometry.Combine(0, 3, true) == 3 && VerticalGeometry.Combine(4, 0, true) == 4,
            "straight up and on the ground the count is unchanged");
    }

    // -- Higher ground (R14, DR14) --

    private static void TestHigherGround()
    {
        CharacterController target = Create("RT_HgTarget", new Vector2Int(15, 12), CharacterTeam.Enemy);
        CharacterController attacker = Create("RT_HgAttacker", new Vector2Int(14, 12), CharacterTeam.Player);
        try
        {
            Equip(attacker, ItemIDs.LONGSWORD);
            ItemData sword = attacker.GetEquippedMainWeapon();
            AttackBonusBreakdown groundBonus = attacker.BuildAttackBonus(target, sword, false, null, false, 0, 3, false);
            Assert(groundBonus.HigherGroundBonus == 0, "on the ground: no higher-ground term");
            attacker.SetElevation(5, "test");
            AttackBonusBreakdown highBonus = attacker.BuildAttackBonus(target, sword, false, null, false, 0, 3, false);
            Assert(highBonus.HigherGroundBonus == 1 && highBonus.Total == groundBonus.Total + 1,
                "DR14: a melee attacker whose space's bottom is above the target's gets +1 (PHB p.151)");
            AttackBonusBreakdown rangedBonus = attacker.BuildAttackBonus(target, sword, true, null, false, 0, 3, false);
            Assert(rangedBonus.HigherGroundBonus == 0, "R14: the higher-ground bonus is for melee attacks only");
            Assert(target.BuildAttackBonus(attacker, null, false, null, false, 0, 3, false).HigherGroundBonus == 0,
                "the creature below gets no higher-ground bonus");
            target.SetElevation(5, "test");
            Assert(attacker.BuildAttackBonus(target, sword, false, null, false, 0, 3, false).HigherGroundBonus == 0,
                "at the same elevation: no higher-ground term");
        }
        finally
        {
            Ground(attacker, target);
        }
    }

    // -- Range (DR10) --

    private static void TestRangeByHeight()
    {
        CharacterController caster = Create("RT_Caster", new Vector2Int(2, 15), CharacterTeam.Player);
        CharacterController flier = Create("RT_RangeFlier", new Vector2Int(2, 15), CharacterTeam.Enemy);
        try
        {
            flier.SetElevation(30, "test");
            // V = (30 - 5) / 5 + 1 = 6, H = 0.
            Assert(CasterLevelRules.DistanceToTarget(caster, flier) == 6, "a flier 30 ft straight above a Medium caster is 6 squares away (DR10)");
            Assert(!AoESystem.IsWithinCastingRange(caster, flier, 5) && AoESystem.IsWithinCastingRange(caster, flier, 6),
                "AoESystem.IsWithinCastingRange (creature overload): out of a 25-ft range, in a 30-ft one");
            flier.GridPosition = new Vector2Int(10, 15); // H 8, V 6: 8 + 3 = 11 by the 5-10-5 rule
            Assert(CasterLevelRules.DistanceToTarget(caster, flier) == 11, "H 8, V 6: 11 squares (the 5-10-5 rule across heights)");
            Assert(caster.GetMinimumDistanceToTarget(flier, chebyshev: false) == 11, "the creature distance agrees");
            Assert(VerticalGeometry.AnchorDistanceSquares(caster, flier) == 11, "the anchor distance agrees for Medium creatures");
        }
        finally
        {
            Ground(flier);
        }
    }

    private static void TestPrimitivesOnGround()
    {
        CharacterController a = Create("RT_PrimA", new Vector2Int(1, 1), CharacterTeam.Player);
        CharacterController b = Create("RT_PrimB", new Vector2Int(4, 2), CharacterTeam.Enemy);
        bool ok = true;
        for (int x = 0; x < 8 && ok; x++)
        {
            for (int y = 0; y < 8 && ok; y++)
            {
                var anchor = new Vector2Int(x, y);
                int oldCheb = SquareGridUtils.MinDistanceBetween(a.GetOccupiedSquaresAt(anchor), b.GetOccupiedSquares(), true);
                int oldDist = SquareGridUtils.MinDistanceBetween(a.GetOccupiedSquaresAt(anchor), b.GetOccupiedSquares(), false);
                ok &= a.GetMinimumDistanceToTargetFrom(anchor, b, true) == oldCheb;
                ok &= a.GetMinimumDistanceToTargetFrom(anchor, b, false) == oldDist;
                ok &= b.GetMinimumDistanceToCell(anchor, 0, true) == SquareGridUtils.GetChebyshevDistance(anchor, b.GridPosition);
                ok &= b.GetMinimumDistanceToCell(anchor, 0, false) == SquareGridUtils.GetDistance(anchor, b.GridPosition);
                ok &= VerticalGeometry.AnchorToCellDistanceSquares(b, anchor) == SquareGridUtils.GetDistance(b.GridPosition, anchor);
            }
        }
        Assert(ok, "on the ground the new primitives (GetMinimumDistanceToTargetFrom, GetMinimumDistanceToCell, AnchorToCellDistanceSquares) give the old counts on an 8-by-8 board");
    }

    /// <summary>
    /// The emanations, the domain turnings, Halt Undead and the stench measured anchor to anchor before batch 16 step 4 and
    /// still do on the ground (SPL-355 holds the footprint question for a step that may move hashes): for a Large creature
    /// whose nearest square is closer than its anchor, the anchor count stands.
    /// </summary>
    private static void TestLargeAnchorMeasuresOnGround()
    {
        CharacterController large = Create("RT_LargeAnchor", new Vector2Int(20, 20), CharacterTeam.Enemy);
        CharacterController probe = Create("RT_LargeProbe", new Vector2Int(23, 20), CharacterTeam.Player);
        try
        {
            large.Stats.SetBaseSizeCategory(SizeCategory.Large);
            large.Stats.ResetCurrentSizeToBase();
            Assert(large.GetOccupiedSquares().Count == 4, "fixture: a Large creature fills 2 by 2 squares");
            // Its squares are (20..21, 20..21): (23, 20) is 3 squares from the anchor and 2 from (21, 20).
            Vector2Int far = new Vector2Int(23, 20);
            Assert(VerticalGeometry.AnchorToCellDistanceSquares(large, far, 0, chebyshev: true) == 3
                   && large.GetMinimumDistanceToCell(far, 0, chebyshev: true) == 2,
                "fixture: from (23, 20) the Large creature's anchor is 3 squares away, its nearest square 2");
            Assert(VerticalGeometry.AnchorDistanceSquares(probe, large, chebyshev: true) == 3,
                "anchor to anchor on the ground: 3 squares, the old count (Halt Undead, the stench)");
            var circle = new MagicCircleEffectData { CenterPosition = far, RadiusSquares = 2 };
            Assert(!circle.IsCreatureInArea(large),
                "a Magic Circle of radius 2 at (23, 20) leaves out the Large creature whose anchor is 3 squares away, as before (PURE; SPL-355)");
            circle.RadiusSquares = 3;
            Assert(circle.IsCreatureInArea(large), "with radius 3 its anchor is inside");
        }
        finally
        {
            large.Stats.SetBaseSizeCategory(SizeCategory.Medium);
            large.Stats.ResetCurrentSizeToBase();
        }
    }
}
}
