using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Areas in three dimensions (batch 16 step 5, docs/designs/mm_specials_batch16.md: delegated RAW readings DR11, DR12, R16;
/// GRID-027). Checks:
/// - PURE on the ground: for every shape the volume's ground layer at an origin on the ground is the flat area exactly
///   (AreaVolume.ContainsLayer(square, 0) against AoESystem.GetBurstCells, GetCubeCells, GetConeCells, GetLineCells over
///   radii, sides, lengths, the 8 cone directions and a fan of line aims), and the level footprints equal the flat squares;
/// - the sphere (PHB p.175 count by DR10): a 20-ft. burst on the ground reaches the 5-ft. layer from 15 to 20 ft. over the
///   squares next to its origin and not the one above; an origin raised to 20 ft. reaches below and above it;
/// - the cylinder (Flame Strike 40 ft., Sleet Storm 20 ft.) and the column: the band from the base through the height;
/// - the cone (a quarter circle about its axis, PHB p.175): level, it adds the layers within 45 degrees above its start's
///   level and none behind; tilted up 45 degrees it reaches a square 3 up and 3 out and not one on the ground far out;
/// - the line: a level line keeps its layer; a line aimed up passes through the layers it crosses and not those under it;
/// - the ground (DR12): only a creature standing on the ground; the 3D range of a raised origin (IsOriginWithinRange);
/// - the spell data (SpellData.AreaHeightFeet, AreaOnGround) and the default volumes (AreaVolume.ForPlacedSpell,
///   DefaultForCast, PersistentAreaEffect.DefaultVerticalFor by spell);
/// - in Play mode, with creatures: GetTargetsInArea with a sphere keeps a flier at 15 ft. and drops one at 20 ft.; the
///   ground drops a flier at 0 ft. (flying low) and keeps the creature beside it; a cone tilted up from a breather meets a
///   flier above while the level one does not reach a flier 25 ft. up; GetDirectedAimsAt3D finds a tilted aim; the cast
///   core's volume filter (Harness_FilterAreaAimByLineOfEffect) drops the flier above a fireball; the PC aim's volume at a
///   height (Harness_BuildUiAreaVolume) and AreaAimSearch's raised origins for a flier;
/// - every occupant and every square (PHB p.175-176; GRID-032, GRID-025, SPL-556): an area takes each living creature of a
///   shared square, whichever came first and whatever lies dead there; a zone holds a Large creature by any of its squares;
///   line of effect keeps a Large creature by its exposed half and drops it when no aimed square of it is reached.
/// The geometry runs in either mode; the creature checks need Play mode (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class Area3DTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== AREA 3D TESTS (batch 16 step 5) ==========");
        TestGroundLayerEqualsFlat();
        TestSphere();
        TestCylinderAndColumn();
        TestCone();
        TestLine();
        TestSpellData();
        if (Application.isPlaying && GameManager.Instance != null)
        {
            try
            {
                TestCreatureMembership();
                TestDirectedAims();
                TestCastCoreFilter();
                TestSharedSquares();
                TestZoneHoldsAnySquare();
                TestLineOfEffectByAnySquare();
                TestUiAimVolume();
                TestAiSearchHeights();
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
                AreaAimSearch.ClearCache();
            }
        }
        else
        {
            Debug.Log("  [SKIP] creature checks need Play mode with a scene GameManager (TST-009).");
        }
        Debug.Log($"========== Area 3D Results: {_passed} passed, {_failed} failed ==========");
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

    private static readonly GridIntersection O = new GridIntersection(0, 0);

    private static bool SameLayer0(AreaVolume v, HashSet<Vector2Int> flat, int span, out string firstDiff)
    {
        for (int x = -span; x <= span; x++)
            for (int y = -span; y <= span; y++)
            {
                var sq = new Vector2Int(x, y);
                if (v.ContainsLayer(sq, 0) != flat.Contains(sq))
                {
                    firstDiff = sq.ToString();
                    return false;
                }
            }
        firstDiff = "";
        return true;
    }

    // -- Geometry (either mode) --

    private static void TestGroundLayerEqualsFlat()
    {
        bool ok = true;
        string where = "";
        for (int r = 1; r <= 12 && ok; r++)
        {
            HashSet<Vector2Int> flat = AoESystem.GetBurstCells(O, r, null);
            ok &= SameLayer0(AreaVolume.Sphere(O, 0, r), flat, r + 3, out where);
            ok &= ok && SameLayer0(AreaVolume.Cylinder(O, 0, r, 40), flat, r + 3, out where);
            ok &= ok && SameLayer0(AreaVolume.Cylinder(O, 20, r, 40, null, true), flat, r + 3, out where);
            ok &= ok && AreaVolume.Sphere(O, 0, r).Footprint(null, 0).SetEquals(flat);
            if (!ok) where = "radius " + r + " at " + where;
        }
        Assert(ok, "PURE: the sphere's, the capped spread's and the true cylinder's ground layer is the flat burst, radii 1-12 " + where);

        ok = true;
        for (int side = 1; side <= 8 && ok; side++)
        {
            ok &= SameLayer0(AreaVolume.Cube(O, 0, side), AoESystem.GetCubeCells(O, side, null), side + 3, out where);
            if (!ok) where = "side " + side + " at " + where;
        }
        Assert(ok, "PURE: the cube's ground layer is the flat cube, sides 1-8 " + where);

        ok = true;
        for (int dir = 0; dir < SquareGridUtils.Directions.Length && ok; dir++)
            for (int len = 1; len <= 12 && ok; len++)
            {
                foreach (int lead in new[] { 1, -1 })
                {
                    HashSet<Vector2Int> flat = AoESystem.GetConeCells(O, dir, len, lead, null);
                    AreaVolume cone = AreaVolume.Cone(O, 0, dir, len, 0, lead);
                    ok &= ok && SameLayer0(cone, flat, len + 3, out where);
                    ok &= ok && cone.Footprint(null, len + 1).SetEquals(flat);
                }
                if (!ok) where = "dir " + dir + " length " + len + " at " + where;
            }
        Assert(ok, "PURE: the level cone's ground layer is the flat cone, 8 directions, lengths 1-12 " + where);

        ok = true;
        for (int tx = -7; tx <= 7 && ok; tx++)
            for (int ty = -7; ty <= 7 && ok; ty++)
            {
                if (tx == 0 && ty == 0)
                    continue;
                var toward = new Vector2(tx, ty);
                foreach (int len in new[] { 4, 6, 12, 24 })
                {
                    HashSet<Vector2Int> flat = AoESystem.GetLineCells(O, toward, len, null);
                    AreaVolume line = AreaVolume.Line(O, 0, toward, 0f, len);
                    ok &= SameLayer0(line, flat, len + 3, out where);
                    ok &= ok && line.Footprint(null, len + 1).SetEquals(flat);
                    if (!ok)
                    {
                        where = "toward " + toward + " length " + len + " at " + where;
                        break;
                    }
                }
            }
        Assert(ok, "PURE: the level line's ground layer is the flat line, a fan of aims, lengths 4-24 " + where);

        Assert(AreaVolume.Sphere(O, 0, 4).IsLevelOnGround && AreaVolume.Cone(O, 0, 0, 3, 0, 1).IsLevelOnGround
               && !AreaVolume.Cone(O, 0, 0, 3, 1, 1).IsLevelOnGround && !AreaVolume.Sphere(O, 20, 4).IsLevelOnGround
               && !AreaVolume.GroundSurface().IsLevelOnGround && AreaVolume.Column(0, 20).IsLevelOnGround,
            "IsLevelOnGround: level shapes on the ground only (not tilted, raised or a surface)");
    }

    private static void TestSphere()
    {
        AreaVolume fireball = AreaVolume.Sphere(O, 0, 4); // 20-ft. radius on the ground
        var next = new Vector2Int(0, 0); // the square north-east of the origin: far corner count 1
        Assert(fireball.ContainsLayer(next, 3), "Sphere: a 20-ft. burst reaches the 15-20 ft. layer over the square next to its origin");
        Assert(!fireball.ContainsLayer(next, 4), "Sphere: and not the 20-25 ft. layer (count 5 by DR10)");
        Assert(fireball.ContainsLayer(new Vector2Int(2, 0), 2) && !fireball.ContainsLayer(new Vector2Int(2, 0), 3),
            "Sphere: 3 squares out (count 3) it reaches 10-15 ft. (5-10-5 count 4) and not 15-20 ft. (count 5)");
        AreaVolume raised = AreaVolume.Sphere(O, 20, 4);
        Assert(raised.ContainsLayer(next, 4) && raised.ContainsLayer(next, 3) && raised.ContainsLayer(next, 7) && !raised.ContainsLayer(next, 8),
            "Sphere: an origin at 20 ft. reaches 15-40 ft. over its next square, not 40-45 ft.");
        Assert(raised.ContainsLayer(next, 0) && !raised.ContainsLayer(new Vector2Int(3, 0), 0),
            "Sphere: from 20 ft. it reaches the ground next to the origin (count 4) but not 4 squares out (count 6)");
        Assert(AoESystem.IsCreatureInBurst(O, 4, null, 0) == false, "IsCreatureInBurst: no creature, no hit");
    }

    private static void TestCylinderAndColumn()
    {
        // A true cylinder (PHB p.175): its point of origin is its top circle's centre and it shoots down from there.
        AreaVolume flameStrike = AreaVolume.Cylinder(O, 40, 2, 40, null, true);
        Assert(flameStrike.ContainsLayer(new Vector2Int(0, 0), 0) && flameStrike.ContainsLayer(new Vector2Int(0, 0), 7)
               && !flameStrike.ContainsLayer(new Vector2Int(0, 0), 8),
            "Cylinder: Flame Strike's top at 40 ft. fills the ground up to 35-40 ft., not 40-45 ft.");
        Assert(!flameStrike.ContainsLayer(new Vector2Int(2, 0), 0), "Cylinder: its circle is the flat 10-ft. burst");
        AreaVolume raisedTop = AreaVolume.Cylinder(O, 15, 2, 40, null, true);
        Assert(raisedTop.ContainsLayer(new Vector2Int(0, 0), 0) && raisedTop.ContainsLayer(new Vector2Int(0, 0), 2)
               && !raisedTop.ContainsLayer(new Vector2Int(0, 0), 3) && raisedTop.BandBottomFeet == 0 && raisedTop.OriginFeet == 15,
            "Cylinder: a top raised to 15 ft. still reaches the ground under it, and nothing above 15 ft.");
        AreaVolume sleetHigh = AreaVolume.Cylinder(O, 40, 8, 20, null, true);
        Assert(!sleetHigh.ContainsLayer(new Vector2Int(0, 0), 3) && sleetHigh.ContainsLayer(new Vector2Int(0, 0), 4)
               && sleetHigh.ContainsLayer(new Vector2Int(0, 0), 7) && sleetHigh.BandBottomFeet == 20,
            "Cylinder: Sleet Storm (20 ft.) with its top at 40 ft. fills 20-40 ft.");
        AreaVolume capped = AreaVolume.Cylinder(O, 0, 4, 20);
        Assert(capped.ContainsLayer(new Vector2Int(0, 0), 3) && !capped.ContainsLayer(new Vector2Int(0, 0), 4) && !capped.FromTop,
            "Capped spread: a fog's 20 ft. fills up from its point of origin");
        Assert(AreaVolume.Cylinder(O, 15, 2, 40, null, true).IsLevelOnGround && !AreaVolume.Cylinder(O, 40, 8, 20, null, true).IsLevelOnGround,
            "IsLevelOnGround: a true cylinder whose band reaches the ground is level on it");
        AreaVolume fog = AreaVolume.Column(0, 20);
        Assert(fog.MeetsBandAt(new Vector2Int(5, 5), 15, 5f) && !fog.MeetsBandAt(new Vector2Int(5, 5), 20, 5f),
            "Column: a fog's 20 ft. meets a space at 15 ft., not one at 20 ft.");
        Assert(AreaVolume.Column(0, 0).MeetsBandAt(new Vector2Int(0, 0), 200, 5f), "Column: height 0 has no top");
        Assert(AreaVolume.GroundSurface().MeetsBandAt(new Vector2Int(0, 0), 0, 5f) && !AreaVolume.GroundSurface().MeetsBandAt(new Vector2Int(0, 0), 5, 5f),
            "Ground: a band on the ground only");
    }

    private static void TestCone()
    {
        // dir index of east
        int east = -1;
        for (int i = 0; i < SquareGridUtils.Directions.Length; i++)
            if (SquareGridUtils.Directions[i] == new Vector2Int(1, 0))
                east = i;
        AreaVolume level = AreaVolume.Cone(O, 0, east, 6, 0, 1); // 30-ft. cone east
        Assert(level.ContainsLayer(new Vector2Int(3, 0), 2) && !level.ContainsLayer(new Vector2Int(1, 0), 3),
            "Cone: level, it holds 10-15 ft. 4 squares out and not 15-20 ft. 2 squares out (the quarter circle)");
        Assert(!level.ContainsLayer(new Vector2Int(-1, 0), 1), "Cone: nothing behind its start above the ground");
        AreaVolume up = AreaVolume.Cone(O, 0, east, 6, 1, 1);
        Assert(up.ContainsLayer(new Vector2Int(2, 0), 2) && up.ContainsLayer(new Vector2Int(3, 0), 3),
            "Cone tilted up: it holds a cube 3 up and 3 out, and 4 up and 4 out");
        Assert(up.ContainsLayer(new Vector2Int(4, 0), 0), "Cone tilted up: its lower edge is level, so the ground 5 squares out is in it");
        Assert(!up.ContainsLayer(new Vector2Int(0, -3), 0), "Cone tilted up: not the ground off to the side");
        // The 15-ft. cone along a grid line (DMG p.307): 1 square, then two rows of 3, its axis over the row of the one.
        AreaVolume shortCone = AreaVolume.Cone(O, 0, east, 3, 0, 1);
        Assert(shortCone.ContainsLayer(new Vector2Int(2, 1), 0) && shortCone.ContainsLayer(new Vector2Int(2, -1), 0)
               && !shortCone.ContainsLayer(new Vector2Int(0, -1), 0) && !shortCone.ContainsLayer(new Vector2Int(0, 1), 0),
            "Cone, 15 ft.: on the ground its far row is 3 squares wide about the row of its single square");
        Assert(shortCone.ContainsLayer(new Vector2Int(1, 0), 1) && !shortCone.ContainsLayer(new Vector2Int(1, 1), 1)
               && !shortCone.ContainsLayer(new Vector2Int(0, 0), 1) && !shortCone.ContainsLayer(new Vector2Int(2, 1), 1)
               && !shortCone.ContainsLayer(new Vector2Int(2, 0), 2),
            "Cone, 15 ft.: above the ground it holds only 5-10 ft. over the middle square 10 ft. out (45 degrees, within 15 ft.)");
        Assert(AreaVolume.ConeTiltToward(20, 0) == 1 && AreaVolume.ConeTiltToward(0, 20) == -1 && AreaVolume.ConeTiltToward(10, 10) == 0,
            "ConeTiltToward: up, down, level");
        Assert(up.Footprint(null, 8).Count > 0 && !up.Footprint(null, 8).SetEquals(level.Footprint(null, 8)),
            "Cone tilted up: its footprint is its own, not the flat cone's");
    }

    private static void TestLine()
    {
        AreaVolume level = AreaVolume.Line(O, 0, new Vector2(6, 0), 0f, 12);
        Assert(level.ContainsLayer(new Vector2Int(3, 0), 0) && !level.ContainsLayer(new Vector2Int(3, 0), 1),
            "Line: a level line on the ground keeps the ground layer");
        // Along a diagonal: the squares on both sides of each intersection it passes, not those beside its start (PHB p.176).
        AreaVolume diagonal = AreaVolume.Line(O, 0, new GridIntersection(4, 4).GridPoint, 0f, 12);
        Assert(diagonal.ContainsLayer(new Vector2Int(1, 0), 0) && diagonal.ContainsLayer(new Vector2Int(0, 1), 0)
               && !diagonal.ContainsLayer(new Vector2Int(-1, 0), 0) && !diagonal.ContainsLayer(new Vector2Int(0, -1), 0),
            "Line: a diagonal line touches the squares beside each intersection after its start");
        AreaVolume risingDiagonal = AreaVolume.Line(O, 0, new GridIntersection(4, 4).GridPoint, 20f, 12);
        Assert(risingDiagonal.ContainsLayer(new Vector2Int(3, 2), 2) && risingDiagonal.ContainsLayer(new Vector2Int(3, 2), 3)
               && !risingDiagonal.ContainsLayer(new Vector2Int(3, 2), 0) && !risingDiagonal.ContainsLayer(new Vector2Int(3, 2), 5),
            "Line aimed up along a diagonal: a square it touches is met at the height of the intersection (15 ft.)");
        AreaVolume risingGridLine = AreaVolume.Line(O, 0, new GridIntersection(4, 0).GridPoint, 40f, 12);
        bool bothSides = true;
        for (int x = 0; x < 4; x++)
            for (int k = 0; k < 10; k++)
                bothSides &= risingGridLine.ContainsLayer(new Vector2Int(x, 0), k) == risingGridLine.ContainsLayer(new Vector2Int(x, -1), k);
        Assert(bothSides && risingGridLine.ContainsLayer(new Vector2Int(0, -1), 1),
            "Line aimed up along a grid line: the squares on both sides are met at the same heights");
        // Aimed up 1 for 1: through the square 4 east at 20 ft.
        AreaVolume rising = AreaVolume.Line(O, 0, new Vector2(4, 0), 20f, 12);
        Assert(rising.ContainsLayer(new Vector2Int(4, 0), 4) || rising.ContainsLayer(new Vector2Int(4, 0), 3),
            "Line aimed up: it passes the 15-25 ft. layers over the square it was aimed through");
        Assert(!rising.ContainsLayer(new Vector2Int(4, 0), 0), "Line aimed up: not the ground under it");
        Assert(AreaVolume.Line(O, 0, O.GridPoint, 20f, 12).Footprint(null, 12).Count == 0, "Line: a vertical line has no squares");
    }

    private static void TestSpellData()
    {
        SpellDatabase.Init();
        Assert(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE).AreaHeightFeet == 40 && SpellDatabase.GetSpell(SpellNames.ICE_STORM).AreaHeightFeet == 40
               && SpellDatabase.GetSpell(SpellNames.SLEET_STORM).AreaHeightFeet == 20 && SpellDatabase.GetSpell(SpellNames.FOG_CLOUD).AreaHeightFeet == 20
               && SpellDatabase.GetSpell(SpellNames.SOLID_FOG).AreaHeightFeet == 20 && SpellDatabase.GetSpell(SpellNames.STINKING_CLOUD).AreaHeightFeet == 20
               && SpellDatabase.GetSpell(SpellNames.CALL_LIGHTNING).AreaHeightFeet == 30 && SpellDatabase.GetSpell(SpellNames.FIREBALL).AreaHeightFeet == 0,
            "SpellData.AreaHeightFeet: the cylinders, the capped spreads and the vertical bolt; none on Fireball");
        Assert(SpellDatabase.GetSpell(SpellNames.ENTANGLE).AreaOnGround && SpellDatabase.GetSpell(SpellNames.SPIKE_STONES).AreaOnGround
               && SpellDatabase.GetSpell(SpellNames.SOFTEN_EARTH).AreaOnGround && !SpellDatabase.GetSpell(SpellNames.FIREBALL).AreaOnGround,
            "SpellData.AreaOnGround: the surface effects");
        Assert(AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FIREBALL), O, 0).Kind == AreaVolumeKind.Sphere
               && AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE), O, 0).Kind == AreaVolumeKind.Cylinder
               && AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.ENTANGLE), O, 0).Kind == AreaVolumeKind.Ground,
            "ForPlacedSpell: Fireball a sphere, Flame Strike a cylinder, Entangle the ground");
        Assert(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE).AreaIsCylinder && SpellDatabase.GetSpell(SpellNames.ICE_STORM).AreaIsCylinder
               && SpellDatabase.GetSpell(SpellNames.SLEET_STORM).AreaIsCylinder && !SpellDatabase.GetSpell(SpellNames.FOG_CLOUD).AreaIsCylinder
               && !SpellDatabase.GetSpell(SpellNames.EVARDS_BLACK_TENTACLES).AreaIsCylinder,
            "SpellData.AreaIsCylinder: the three cylinders, not the capped spreads");
        AreaVolume fsDefault = AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE), O, 0);
        AreaVolume fsRaised = AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE), O, 15);
        Assert(fsDefault.FromTop && fsDefault.OriginFeet == AreaVolume.DefaultCylinderTopFeet(40) && fsDefault.BandBottomFeet == 0
               && fsRaised.FromTop && fsRaised.OriginFeet == 15 && fsRaised.BandBottomFeet == 0,
            "ForPlacedSpell: Flame Strike's height is its top (default: its height or the ceiling); a raised top still reaches the ground");
        AreaVolume fog = AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FOG_CLOUD), O, 0);
        Assert(!fog.FromTop && fog.OriginFeet == 0 && fog.HeightFeet == 20, "ForPlacedSpell: Fog Cloud fills 20 ft. up from its origin");
        Assert(AreaVolume.PointOfOriginFeet(fsRaised) == 15 && AreaVolume.PointOfOriginFeet(AreaVolume.GroundSurface()) == 0,
            "PointOfOriginFeet: a true cylinder's range is counted to its top");

        // The facing square of a raised origin on a wall's face (batch 16 step 5 review): a floor-to-ceiling wall blocks.
        var wall = new StubWallAtX(4);
        LineOfEffectService.Register(wall);
        try
        {
            var faceOrigin = new GridIntersection(5, 3);
            var beyond = new Vector2Int(2, 3);
            Assert(AoESystem.IsLineOfEffectBlocked(faceOrigin, beyond), "LoE: a ground origin on a wall's face does not reach beyond it");
            Assert(AoESystem.IsLineOfEffectBlockedAtHeights(faceOrigin, 5, beyond, 2.5f, LineOfEffectService.GetAllBlockerCells())
                   && AoESystem.IsLineOfEffectBlockedAtHeights(faceOrigin, 15, beyond, 17.5f, LineOfEffectService.GetAllBlockerCells()),
                "LoE: nor does a raised origin on the face of a wall with no top");
        }
        finally
        {
            LineOfEffectService.Unregister(wall);
        }
        Assert(AreaVolume.ForWallSpell(SpellNames.WALL_OF_FIRE, 20).HeightFeet == 20 && AreaVolume.ForWallSpell(SpellNames.WALL_OF_FORCE, 30).HeightFeet == 30
               && AreaVolume.ForWallSpell(SpellNames.FIREBALL, 20) == null,
            "ForWallSpell: Wall of Fire 20 ft., Wall of Force to the ceiling");
        SpellData widened = SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE).Clone();
        Assert(widened.AreaHeightFeet == 40, "SpellData.Clone copies AreaHeightFeet");
    }

    /// <summary>A floor-to-ceiling wall along column x (no top): it blocks a line that crosses the column and owns its squares.</summary>
    private sealed class StubWallAtX : ILineOfEffectBlocker
    {
        private readonly int _x;
        private readonly HashSet<Vector2Int> _cells = new HashSet<Vector2Int>();

        public StubWallAtX(int x)
        {
            _x = x;
            for (int y = 0; y <= 10; y++)
                _cells.Add(new Vector2Int(x, y));
        }

        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => (from.x < _x && to.x > _x) || (from.x > _x && to.x < _x);

        public HashSet<Vector2Int> GetBlockerCells() => _cells;
    }

    // -- Creatures (Play mode) --

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, int flySpeed = 0)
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
        if (flySpeed > 0)
        {
            stats.FlySpeedFeet = flySpeed;
            stats.FlyManeuverability = FlyManeuverability.Good;
        }
        _created.Add(controller);
        return controller;
    }

    private static void TestCreatureMembership()
    {
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm.Grid;
        CharacterController caster = Create("A3_Caster", new Vector2Int(2, 2), CharacterTeam.Player);
        CharacterController foot = Create("A3_Foot", new Vector2Int(10, 10), CharacterTeam.Enemy);
        CharacterController low = Create("A3_Low", new Vector2Int(11, 10), CharacterTeam.Enemy, 60);
        CharacterController high = Create("A3_High", new Vector2Int(10, 11), CharacterTeam.Enemy, 60);
        low.SetElevation(15, "test");
        high.SetElevation(20, "test");
        var origin = new GridIntersection(11, 11); // the north-east corner of (10,10)
        HashSet<Vector2Int> cells = AoESystem.GetBurstCells(origin, 4, grid);
        List<CharacterController> flat = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid);
        List<CharacterController> sphere = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid, AreaVolume.Sphere(origin, 0, 4));
        Assert(flat.Contains(high) && flat.Contains(low) && flat.Contains(foot), "Flat: every creature over the squares");
        Assert(sphere.Contains(foot) && sphere.Contains(low) && !sphere.Contains(high),
            "Sphere: a fireball on the ground takes the flier at 15 ft. and not the one at 20 ft.");
        List<CharacterController> raised = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid, AreaVolume.Sphere(origin, 20, 4));
        Assert(raised.Contains(high) && raised.Contains(low) && raised.Contains(foot), "Sphere at 20 ft.: all three");
        HashSet<Vector2Int> strikeCells = AoESystem.GetBurstCells(origin, 2, grid);
        List<CharacterController> strike = AoESystem.GetTargetsInArea(strikeCells, caster, AoETargetFilter.All, grid,
            AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE), origin, 20));
        List<CharacterController> lowStrike = AoESystem.GetTargetsInArea(strikeCells, caster, AoETargetFilter.All, grid,
            AreaVolume.ForPlacedSpell(SpellDatabase.GetSpell(SpellNames.FLAME_STRIKE), origin, 15));
        Assert(strike.Contains(foot) && strike.Contains(low) && !strike.Contains(high),
            "Flame Strike with its top at 20 ft.: the creature on the ground under it and the flier at 15-20 ft., not the flier at 20-25 ft.");
        Assert(lowStrike.Contains(foot) && !lowStrike.Contains(low),
            "Flame Strike with its top at 15 ft.: still the ground under it, not the flier above its top");

        low.SetElevation(0, "test"); // a flier flying low at 0 ft. (fly 60 >= land 30)
        List<CharacterController> ground = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid, AreaVolume.GroundSurface());
        Assert(ground.Contains(foot) && !ground.Contains(low) && !ground.Contains(high),
            "Ground (DR12): only the creature standing on the ground; the flier at 0 ft. flies low");
        Assert(AreaVolume.StandsOnGround(foot) && !AreaVolume.StandsOnGround(low), "StandsOnGround: the walker, not the low flier");
        Assert(AoESystem.IsCreatureInBurst(origin, 4, high, 0) == false && AoESystem.IsCreatureInBurst(origin, 4, high, 20),
            "IsCreatureInBurst: by the origin's height");
        Assert(AoESystem.IsOriginWithinRange(caster, origin, 0, 20) && !AoESystem.IsOriginWithinRange(caster, origin, 200, 20)
               && AoESystem.IsOriginWithinRange(caster, origin, 0, 11) == AoESystem.IsOriginWithinRange(caster.GridPosition, 1, origin, 11)
               && AoESystem.IsOriginWithinRange(caster, origin, 0, 12) == AoESystem.IsOriginWithinRange(caster.GridPosition, 1, origin, 12),
            "IsOriginWithinRange: equal to the flat test on the ground, counted in 3D at 200 ft.");
        TestRangeParityAloft();
    }

    /// <summary>
    /// A caster 20 ft. up at the flat range edge of a ground origin (batch 16 step 5 review): the 3D count refuses it, and
    /// the PC aim, the cast core's Legality stage and the AI's search agree (no AI aim the Legality stage refuses).
    /// </summary>
    private static void TestRangeParityAloft()
    {
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm.Grid;
        CharacterController flier = Create("A3_AloftCaster", new Vector2Int(2, 6), CharacterTeam.Player, 60);
        CharacterController foe = Create("A3_RangeFoe", new Vector2Int(9, 6), CharacterTeam.Enemy);
        flier.SetElevation(20, "test");
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
        fireball.AoERangeSquares = 6; // a short placement range (a clone; the template is untouched)
        GridIntersection edge = default;
        bool found = false;
        for (int x = 3; x <= 15 && !found; x++)
        {
            var o = new GridIntersection(x, 7);
            if (AoESystem.CountFromSpace(flier.GridPosition, 1, o) == 6)
            {
                edge = o;
                found = true;
            }
        }
        Assert(found, "Range parity: an origin at the flat range edge exists");
        if (!found)
            return;
        Assert(AoESystem.IsOriginWithinRange(flier.GridPosition, 1, edge, 6) && !AoESystem.IsOriginWithinRange(flier, edge, 0, 6),
            "Range parity: in flat range, out of 3D range from 20 ft. up");
        Assert(!gm.Harness_BuildUiAreaAim(flier, fireball, edge.GridPoint, out _, out _), "Range parity: the PC aim refuses it");
        HashSet<Vector2Int> cells = AoESystem.GetBurstCells(edge, fireball.AoESizeSquares, grid);
        SpellCastRequest req = SpellCastRequest.ForAIArea(flier, fireball, cells,
            AoESystem.GetTargetsInArea(cells, flier, AoETargetFilter.All, grid), edge, null);
        CastOutcome refused = GameManager.Harness_CheckAreaOriginLegality(req);
        Assert(refused != null && refused.Reason == "origin-out-of-range", "Range parity: the Legality stage refuses it");
        AreaAimSearch.ClearCache();
        List<AreaPlacement> aims = AreaAimSearch.Search(fireball, flier, new List<CharacterController> { flier, foe }, grid);
        bool allLegal = true;
        foreach (AreaPlacement p in aims)
        {
            if (!p.Origin.HasValue)
                continue;
            SpellCastRequest r = SpellCastRequest.ForAIArea(flier, fireball, new HashSet<Vector2Int>(p.Cells),
                new List<CharacterController>(), p.Origin, null);
            r.Aim.Volume = p.Volume;
            if (GameManager.Harness_CheckAreaOriginLegality(r) != null)
                allLegal = false;
        }
        Assert(aims.Count > 0 && allLegal, "Range parity: every AI aim from 20 ft. up passes the Legality stage");
        AreaAimSearch.ClearCache();
    }

    private static void TestDirectedAims()
    {
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm.Grid;
        CharacterController breather = Create("A3_Breather", new Vector2Int(15, 2), CharacterTeam.Enemy);
        CharacterController flier = Create("A3_FlierUp", new Vector2Int(18, 2), CharacterTeam.Player, 60);
        flier.SetElevation(15, "test");
        AreaAim level = null;
        foreach (AreaAim a in AoESystem.GetDirectedAimsAt3D(AoEShape.Cone, 6, breather, breather.GridPosition, flier, grid))
            if (a.Volume != null && a.Volume.Tilt == 0)
                level = a;
        Assert(level == null, "Directed aims: no level 30-ft. cone meets a flier 15 ft. up 2 squares out (beyond the quarter circle)");
        AreaAim best = AoESystem.BestDirectedAimAt(breather, breather.GridPosition, AoEShape.Cone, 6, flier, grid);
        Assert(best != null && best.Volume != null && best.Volume.Tilt == 1 && AoESystem.IsCreatureInArea(best, flier),
            "BestDirectedAimAt: the cone tilts up 45 degrees and meets the flier");
        flier.SetElevation(0, "test");
        AreaAim ground = AoESystem.BestDirectedAimAt(breather, breather.GridPosition, AoEShape.Cone, 6, flier, grid);
        Assert(ground != null && ground.Volume != null && ground.Volume.Tilt == 0 && ground.Volume.IsLevelOnGround,
            "BestDirectedAimAt: on the ground the level cone (PURE)");
    }

    /// <summary>Puts <paramref name="c"/> at <paramref name="pos"/> as a creature of <paramref name="size"/>, whoever is there.</summary>
    private static void PlaceAt(CharacterController c, Vector2Int pos, SizeCategory size = SizeCategory.Medium)
    {
        SquareGrid grid = GameManager.Instance.Grid;
        grid.ClearCreatureOccupancy(c);
        c.Stats.CurrentSizeCategory = size;
        c.GridPosition = pos;
        grid.SetCreatureOccupancy(c, pos, c.GetCurrentSpaceSquares());
    }

    /// <summary>An area affects every creature in its squares (PHB p.175-176), not the first one of each square (GRID-032).</summary>
    private static void TestSharedSquares()
    {
        SquareGrid grid = GameManager.Instance.Grid;
        CharacterController caster = Create("A3_SharedCaster", new Vector2Int(1, 14), CharacterTeam.Player);
        CharacterController first = Create("A3_SharedFirst", new Vector2Int(13, 13), CharacterTeam.Enemy); // a square no other suite leaves a creature in (TST-061)
        CharacterController second = Create("A3_SharedSecond", new Vector2Int(13, 15), CharacterTeam.Enemy);
        PlaceAt(second, first.GridPosition); // both halves of a grapple: one square, one height
        var cells = new HashSet<Vector2Int> { first.GridPosition };
        var origin = new GridIntersection(13, 13);
        AreaVolume sphere = AreaVolume.Sphere(origin, 0, 4);
        Assert(grid.GetCell(first.GridPosition).Occupant == first, "Setup: the first grappler is the square's first occupant");
        List<CharacterController> flat = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid);
        List<CharacterController> vol = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid, sphere);
        Assert(flat.Count == 2 && flat.Contains(first) && flat.Contains(second), "Shared square, flat: both creatures are in the area (PHB p.176)");
        Assert(vol.Count == 2 && vol.Contains(first) && vol.Contains(second), "Shared square, volume: both creatures at one height are in the area");

        first.Stats.CurrentHP = -20;
        Assert(first.Stats.IsDead && grid.GetCell(first.GridPosition).Occupant == first, "Setup: the first creature is a corpse, still first in its square");
        flat = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.EnemiesOnly, grid);
        vol = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid, sphere);
        Assert(flat.Count == 1 && flat[0] == second && vol.Count == 1 && vol[0] == second, "A creature standing on a corpse is in the area, the corpse is not");
    }

    /// <summary>A zone holds a big creature when any square of its space is inside (PHB p.175; GRID-025's zone part).</summary>
    private static void TestZoneHoldsAnySquare()
    {
        CharacterController ogre = Create("A3_ZoneOgre", new Vector2Int(14, 9), CharacterTeam.Enemy);
        PlaceAt(ogre, new Vector2Int(14, 9), SizeCategory.Large); // (14,9)-(15,10)
        var go = new GameObject("A3_ZoneCloud");
        try
        {
            StinkingCloudAreaEffect cloud = go.AddComponent<StinkingCloudAreaEffect>();
            cloud.AffectedCells.Clear();
            cloud.AffectedCells.Add(new Vector2Int(15, 10));
            cloud.AffectedCells.Add(new Vector2Int(16, 10));
            Assert(cloud.IsCharacterInArea(ogre), "Zone: a Large creature with only its upper-right square in the cloud is in it");
            Assert(!cloud.IsWholeSpaceInArea(ogre), "Zone: its whole space is not in the cloud");
            PlaceAt(ogre, new Vector2Int(17, 10), SizeCategory.Large);
            Assert(!cloud.IsCharacterInArea(ogre), "Zone: a Large creature beside the cloud is not in it");
            PlaceAt(ogre, new Vector2Int(16, 10), SizeCategory.Medium);
            Assert(cloud.IsCharacterInArea(ogre) && cloud.IsWholeSpaceInArea(ogre), "Zone: a Medium creature in its square is in it whole");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>
    /// The area's line of effect to a big creature (PHB p.175-176: only total cover from the origin spares it): one exposed
    /// square inside the area is enough, wherever its lower-left square lies (SPL-556).
    /// </summary>
    private static void TestLineOfEffectByAnySquare()
    {
        SquareGrid grid = GameManager.Instance.Grid;
        CharacterController caster = Create("A3_LoeCaster", new Vector2Int(9, 1), CharacterTeam.Player);
        CharacterController ogre = Create("A3_LoeOgre", new Vector2Int(3, 4), CharacterTeam.Enemy);
        CharacterController hidden = Create("A3_LoeHidden", new Vector2Int(2, 7), CharacterTeam.Enemy);
        var wall = new StubWallAtX(4); // squares x = 4, y 0-10; the origin lies east of it
        LineOfEffectService.Register(wall);
        try
        {
            SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
            var origin = new GridIntersection(6, 5);
            // The ogre's lower-left square is behind the wall, its right half on the wall's squares and beyond them.
            PlaceAt(ogre, new Vector2Int(3, 4), SizeCategory.Huge); // x 3-5
            Assert(AoESystem.IsLineOfEffectBlocked(origin, ogre.GridPosition) && !AoESystem.IsLineOfEffectBlocked(origin, new Vector2Int(5, 4)),
                "Setup: the origin reaches the creature's right column, not its lower-left square");
            HashSet<Vector2Int> cells = AoESystem.GetBurstCells(origin, 4, grid);
            SpellCastRequest req = SpellCastRequest.ForAIArea(caster, fireball, cells, AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid), origin, null);
            GameManager.Harness_FilterAreaAimByLineOfEffect(req);
            Assert(req.Aim.AreaTargets.Contains(ogre), "LoE: a big creature with an exposed square in the burst is kept, its lower-left square hidden");
            Assert(!req.Aim.AreaTargets.Contains(hidden), "LoE: a creature wholly behind the wall is dropped");

            // From the other side: its lower-left square is exposed but outside the area; the aimed square is hidden.
            PlaceAt(ogre, new Vector2Int(3, 4), SizeCategory.Huge);
            var west = new GridIntersection(2, 5);
            var hiddenOnly = new List<CharacterController> { ogre };
            int removed = AoESystem.FilterTargetsByLineOfEffect(hiddenOnly, west, 0, new HashSet<Vector2Int> { new Vector2Int(5, 4) });
            Assert(removed == 1 && hiddenOnly.Count == 0, "LoE: an exposed square outside the area does not keep a creature whose square in it is hidden");

            // The square-origin form (walls and one-square effects) by the same rule.
            var fromSquare = new List<CharacterController> { ogre, hidden };
            AoESystem.FilterTargetsByLineOfEffect(fromSquare, new Vector2Int(8, 4));
            Assert(fromSquare.Count == 1 && fromSquare[0] == ogre, "LoE from a square: the exposed column keeps the big creature, the hidden one is dropped");
        }
        finally
        {
            LineOfEffectService.Unregister(wall);
        }
    }

    private static void TestCastCoreFilter()
    {
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm.Grid;
        CharacterController caster = Create("A3_Wizard", new Vector2Int(1, 17), CharacterTeam.Player);
        CharacterController foe = Create("A3_FoeFoot", new Vector2Int(3, 17), CharacterTeam.Enemy);
        CharacterController foeUp = Create("A3_FoeUp", new Vector2Int(4, 17), CharacterTeam.Enemy, 60);
        foeUp.SetElevation(30, "test");
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
        var origin = new GridIntersection(4, 18);
        HashSet<Vector2Int> cells = AoESystem.GetBurstCells(origin, 4, grid);
        var targets = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid);
        SpellCastRequest req = SpellCastRequest.ForAIArea(caster, fireball, cells, targets, origin, null);
        GameManager.Harness_FilterAreaAimByLineOfEffect(req);
        Assert(req.Aim.Volume != null && req.Aim.Volume.Kind == AreaVolumeKind.Sphere, "Cast core: the default volume of a fireball is a sphere on the ground");
        Assert(req.Aim.AreaTargets.Contains(foe) && !req.Aim.AreaTargets.Contains(foeUp),
            "Cast core: the Legality stage drops the flier 30 ft. above the fireball, keeps the foe on the ground");

        SpellData entangle = SpellDatabase.GetSpell(SpellNames.ENTANGLE).Clone();
        foeUp.SetElevation(0, "test");
        var targets2 = AoESystem.GetTargetsInArea(cells, caster, AoETargetFilter.All, grid);
        SpellCastRequest req2 = SpellCastRequest.ForAIArea(caster, entangle, cells, targets2, origin, null);
        GameManager.Harness_FilterAreaAimByLineOfEffect(req2);
        Assert(req2.Aim.Volume != null && req2.Aim.Volume.Kind == AreaVolumeKind.Ground && req2.Aim.AreaTargets.Contains(foe) && !req2.Aim.AreaTargets.Contains(foeUp),
            "Cast core: Entangle (a surface effect) drops the flier flying low at 0 ft. (DR12)");
    }

    private static void TestUiAimVolume()
    {
        GameManager gm = GameManager.Instance;
        CharacterController caster = Create("A3_PcCaster", new Vector2Int(15, 12), CharacterTeam.Player);
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
        var origin = new GridIntersection(12, 13);
        HashSet<Vector2Int> cells = AoESystem.GetBurstCells(origin, 4, gm.Grid);
        try
        {
            gm.Harness_AreaAimHeightFeet = 20;
            bool ok = gm.Harness_BuildUiAreaVolume(caster, fireball, origin, origin.GridPoint, ref cells, out AreaVolume v);
            Assert(ok && v != null && v.Kind == AreaVolumeKind.Sphere && v.OriginFeet == 20, "PC aim: a fireball's origin at 20 ft. (DC9)");
            gm.Harness_AreaAimHeightFeet = 20;
            SpellData burning = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS).Clone();
            HashSet<Vector2Int> coneCells = null;
            Assert(AoESystem.TryAimCone(caster.GridPosition, 1, new Vector2(18, 12), burning.AoESizeSquares, gm.Grid, out GridIntersection start, out _, out coneCells),
                "PC aim: a flat cone east");
            ok = gm.Harness_BuildUiAreaVolume(caster, burning, start, new Vector2(18, 12), ref coneCells, out AreaVolume cv);
            Assert(ok && cv != null && cv.Kind == AreaVolumeKind.Cone && cv.Tilt == 1, "PC aim: a cone aimed at 20 ft. from the ground tilts up");
            gm.Harness_AreaAimHeightFeet = null;
            HashSet<Vector2Int> c2 = AoESystem.GetBurstCells(origin, 4, gm.Grid);
            ok = gm.Harness_BuildUiAreaVolume(caster, fireball, origin, origin.GridPoint, ref c2, out AreaVolume dv);
            Assert(ok && dv != null && dv.OriginFeet == 0 && dv.IsLevelOnGround, "PC aim: by default a placed origin is on the ground (PURE)");
        }
        finally
        {
            gm.Harness_AreaAimHeightFeet = null;
        }
    }

    private static void TestAiSearchHeights()
    {
        GameManager gm = GameManager.Instance;
        CharacterController caster = Create("A3_AiCaster", new Vector2Int(17, 16), CharacterTeam.Enemy);
        CharacterController up = Create("A3_PcUp", new Vector2Int(17, 10), CharacterTeam.Player, 60);
        up.SetElevation(20, "test"); // at the 20-ft. ceiling (Q4)
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL).Clone();
        AreaAimSearch.ClearCache();
        var all = new List<CharacterController> { caster, up };
        List<AreaPlacement> aims = AreaAimSearch.Search(fireball, caster, all, gm.Grid);
        bool levelHits = false, raisedHits = false;
        foreach (AreaPlacement p in aims)
        {
            if (p.EnemiesHit <= 0)
                continue;
            if (p.Volume != null && p.Volume.OriginFeet == 0)
                levelHits = true;
            if (p.Volume != null && p.Volume.OriginFeet == 20)
                raisedHits = true;
        }
        Assert(!levelHits, "AI search: no fireball on the ground reaches the flier 20 ft. up");
        Assert(raisedHits, "AI search: an origin raised to the flier's height does");
        up.SetElevation(0, "test");
        AreaAimSearch.ClearCache();
        List<AreaPlacement> ground = AreaAimSearch.Search(fireball, caster, all, gm.Grid);
        bool anyRaised = false;
        foreach (AreaPlacement p in ground)
            if (p.Volume != null && p.Volume.OriginFeet != 0)
                anyRaised = true;
        Assert(!anyRaised && ground.Count > 0, "AI search: on the ground no raised origins (PURE)");

        // A caster aloft among foes at its own height (batch 16 step 5 review): the level origins are on the ground, so
        // the search raises the origin to the foes' height too.
        CharacterController aloft = Create("A3_AiAloft", new Vector2Int(12, 3), CharacterTeam.Enemy, 60);
        CharacterController peer = Create("A3_PcPeer", new Vector2Int(12, 8), CharacterTeam.Player, 60);
        aloft.SetElevation(15, "test");
        peer.SetElevation(15, "test");
        AreaAimSearch.ClearCache();
        List<AreaPlacement> peers = AreaAimSearch.Search(fireball, aloft, new List<CharacterController> { aloft, peer }, gm.Grid);
        bool raisedToPeer = false;
        foreach (AreaPlacement p in peers)
            if (p.EnemiesHit > 0 && p.Volume != null && p.Volume.Kind == AreaVolumeKind.Sphere && p.Volume.OriginFeet == 15)
                raisedToPeer = true;
        Assert(raisedToPeer, "AI search: a caster at 15 ft. raises a fireball's origin to a foe at its own height");
        AreaAimSearch.ClearCache();
    }
}
}
