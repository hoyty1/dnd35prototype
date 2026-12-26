// ============================================================================
// AoESystem.cs — Area of Effect targeting and calculation system
// Handles burst, cube, cone and line AoE shapes on the square grid. Every area's point of
// origin is a grid intersection (GridIntersection; PHB p.175, batch 11 step 24, decision D5).
// ============================================================================
using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>
/// Shape of an Area of Effect spell.
/// </summary>
public enum AoEShape
{
    None,       // Single target (no AoE)
    Burst,      // Burst (or emanation, spread, sphere, cylinder) around a grid intersection (e.g., Bless, Fireball)
    Cone,       // Quarter circle from an intersection on the edge of the caster's space (e.g., Burning Hands, Cone of Cold)
    Line,       // Line from an intersection on the edge of the caster's space through another (e.g., Lightning Bolt); walls also use it
    Ring,       // Ring / circle perimeter (e.g., Wall of Fire ring mode) — choose center + radius
    Cube        // Cube placed at a point within range: AoESizeSquares is its side (Order's Wrath's 30-ft cube, PHB p.258;
                // Wall of Thorns' 10-ft cube, Persistent Image's 20-ft cube, PHB p.301, p.260; batch 11 step 23, SPL-042, SPL-046)
}

/// <summary>
/// Filter for which creatures are affected by the AoE.
/// </summary>
public enum AoETargetFilter
{
    All,            // All creatures in area (enemies and allies)
    AlliesOnly,     // Only allies of the caster
    EnemiesOnly,    // Only enemies of the caster
    Self            // Only the caster (rare)
}

/// <summary>
/// A grid intersection, a point where grid lines cross (PHB p.175: the point of origin of an area spell is always a grid
/// intersection; batch 11 step 24, decision D5). Intersection (X, Y) is the lower-left (south-west) corner of square
/// (X, Y), so square (x, y) has the corners (x, y), (x + 1, y), (x, y + 1) and (x + 1, y + 1). In grid units (a square's
/// centre is its coordinates) it lies at (X - 0.5, Y - 0.5).
/// </summary>
public readonly struct GridIntersection : System.IEquatable<GridIntersection>
{
    public readonly int X;
    public readonly int Y;

    public GridIntersection(int x, int y)
    {
        X = x;
        Y = y;
    }

    /// <summary>The point in grid units (a square's centre is its coordinates).</summary>
    public Vector2 GridPoint => new Vector2(X - 0.5f, Y - 0.5f);

    /// <summary>The point in world units.</summary>
    public Vector2 WorldPosition => GridPoint * SquareGridUtils.CellSize;

    /// <summary>The intersection nearest a point in grid units; a square's centre gives its north-east corner.</summary>
    public static GridIntersection NearestToGridPoint(Vector2 gridPoint)
        => new GridIntersection(Mathf.FloorToInt(gridPoint.x + 1f), Mathf.FloorToInt(gridPoint.y + 1f));

    /// <summary>The intersection nearest a point in world units (<see cref="NearestToGridPoint"/>).</summary>
    public static GridIntersection NearestToWorldPoint(Vector2 worldPoint)
        => NearestToGridPoint(worldPoint / SquareGridUtils.CellSize);

    /// <summary>The north-east corner of a square.</summary>
    public static GridIntersection NorthEastCornerOf(Vector2Int square) => new GridIntersection(square.x + 1, square.y + 1);

    /// <summary>The square of the four around this intersection that faces <paramref name="square"/> (the one a line from here toward it enters first).</summary>
    public Vector2Int SquareFacing(Vector2Int square)
        => new Vector2Int(square.x >= X ? X : X - 1, square.y >= Y ? Y : Y - 1);

    public bool Equals(GridIntersection other) => X == other.X && Y == other.Y;
    public override bool Equals(object obj) => obj is GridIntersection other && Equals(other);
    public override int GetHashCode() => (X * 397) ^ Y;
    public static bool operator ==(GridIntersection a, GridIntersection b) => a.Equals(b);
    public static bool operator !=(GridIntersection a, GridIntersection b) => !a.Equals(b);
    public override string ToString() => $"+({X},{Y})";
}

/// <summary>
/// One aim of an area: its point of origin or starting intersection, its direction (an index into
/// <see cref="SquareGridUtils.Directions"/> for a cone, -1 otherwise) and its squares (batch 11 step 24).
/// </summary>
public sealed class AreaAim
{
    public readonly GridIntersection Origin;
    public readonly int DirIndex;
    public readonly HashSet<Vector2Int> Cells;

    /// <summary>
    /// The aim's shape in three dimensions (batch 16 step 5, DR11): who among the creatures over <see cref="Cells"/> the
    /// area meets at their heights (<see cref="AoESystem.IsCreatureInArea(AreaAim, CharacterController)"/>). Null: flat
    /// (every creature over the squares, the pre-step-5 rule).
    /// </summary>
    public AreaVolume Volume { get; set; }

    /// <summary>A line's target intersection, which it runs through (PHB p.176); null for any other shape.</summary>
    public GridIntersection? Toward { get; set; }

    /// <summary>The space a stream is aimed at (MM p.59: the squares of one creature), its heights included; null for an area, whose <see cref="Volume"/> has them.</summary>
    public CreatureLineOfEffect.Space? StreamSpace { get; set; }

    public AreaAim(GridIntersection origin, int dirIndex, HashSet<Vector2Int> cells)
    {
        Origin = origin;
        DirIndex = dirIndex;
        Cells = cells ?? new HashSet<Vector2Int>();
    }

    public AreaAim(GridIntersection origin, int dirIndex, HashSet<Vector2Int> cells, AreaVolume volume)
        : this(origin, dirIndex, cells)
    {
        Volume = volume;
    }
}

/// <summary>
/// Static utility class for calculating which grid cells fall within
/// various AoE shapes on the square grid.
/// </summary>
public static class AoESystem
{
    // ========== ROUTING (batch 11 step 23) ==========

    /// <summary>
    /// True when a cast of <paramref name="spell"/> resolves over an area (the area targeting and the cast core's area
    /// Resolve stage): an Area target type or an area shape (Prayer, a Self spell with a burst). The PC targeting
    /// (GameManager.BeginPendingSpellTargeting), a scroll's or wand's targeting test and the spell routing golden suite
    /// read it (batch 11 step 23, SPL-042, SPL-046). Every spell it routes has a shape (Tests.Magic.AreaRoutingTests);
    /// Summon Swarm, an Area spell that places a swarm, is routed to its placement first.
    /// </summary>
    public static bool RoutesToArea(SpellData spell)
        => spell != null && (spell.TargetType == SpellTargetType.Area || spell.AoEShapeType != AoEShape.None);

    /// <summary>
    /// True for the shapes placed at a point the caster picks within range (a burst and a cube): their targeting shows the
    /// placement range, the cursor snaps to the nearest grid intersection, which is the area's point of origin, and their
    /// line of effect runs from it (PHB p.175-176; batch 11 step 24, decision D5).
    /// </summary>
    public static bool IsPlacedShape(AoEShape shape) => shape == AoEShape.Burst || shape == AoEShape.Cube;

    /// <summary>
    /// True for a placed shape of no size (Flaming Sphere's sphere, Call Lightning's bolt, <c>AoESizeSquares</c> 0): an
    /// effect put in one square the caster picks, not an area counted from an intersection.
    /// </summary>
    public static bool IsSingleSquarePlacement(SpellData spell)
        => spell != null && IsPlacedShape(spell.AoEShapeType) && spell.AoESizeSquares <= 0;

    /// <summary>
    /// The squares of a placed area (<see cref="IsPlacedShape"/>) whose point of origin is <paramref name="origin"/>: a
    /// burst of <c>AoESizeSquares</c> radius (<see cref="GetBurstCells"/>) or a cube of that side centred on it
    /// (<see cref="GetCubeCells"/>). Empty for any other shape.
    /// </summary>
    public static HashSet<Vector2Int> GetPlacedAreaCells(SpellData spell, GridIntersection origin, SquareGrid grid)
    {
        if (spell == null)
            return new HashSet<Vector2Int>();
        if (spell.AoEShapeType == AoEShape.Burst)
            return GetBurstCells(origin, spell.AoESizeSquares, grid);
        if (spell.AoEShapeType == AoEShape.Cube)
            return GetCubeCells(origin, spell.AoESizeSquares, grid);
        return new HashSet<Vector2Int>();
    }

    // ========== COUNTING FROM AN INTERSECTION (PHB p.175) ==========
    //
    // PHB p.175, Aiming a Spell, Area: the point of origin of a spell is always a grid intersection. Whether a creature is
    // in the area is counted from that point in squares as for movement, intersection to intersection, every second
    // diagonal counting as 2; a square is in the area when its far edge is within the area (touching only its near edge
    // does not count). So a square is in an area of radius r when the count from the origin to the square's far corner is
    // at most r. Every burst is then even-width with four identical quadrants: 4, 12, 24, 44, 96 and 172 squares at 5, 10,
    // 15, 20, 30 and 40 ft. (decision D5 of docs/designs/cast_core_batch11.md, batch 11 step 24). Where the DMG p.28-29
    // "most of the square" guideline differs on an edge square, the PHB count governs.
    // ========================================================================

    /// <summary>
    /// The grid count of a move of <paramref name="a"/> squares along one axis and <paramref name="b"/> along the other:
    /// straight steps count 1, diagonal steps alternate 1 and 2 (PHB p.147), which is max + min / 2 (rounded down).
    /// </summary>
    public static int GridCount(int a, int b)
    {
        a = Mathf.Abs(a);
        b = Mathf.Abs(b);
        return Mathf.Max(a, b) + Mathf.Min(a, b) / 2;
    }

    /// <summary>The grid count between two intersections (PHB p.175: intersection to intersection).</summary>
    public static int CountBetween(GridIntersection a, GridIntersection b) => GridCount(b.X - a.X, b.Y - a.Y);

    /// <summary>The grid count from <paramref name="origin"/> to the far corner of <paramref name="square"/>.</summary>
    public static int CountToFarCorner(GridIntersection origin, Vector2Int square)
    {
        int dx = square.x >= origin.X ? square.x + 1 - origin.X : origin.X - square.x;
        int dy = square.y >= origin.Y ? square.y + 1 - origin.Y : origin.Y - square.y;
        return GridCount(dx, dy);
    }

    /// <summary>True when <paramref name="square"/> is in an area of <paramref name="radiusSquares"/> from <paramref name="origin"/> (its far edge is within it).</summary>
    public static bool IsSquareWithinRadius(GridIntersection origin, int radiusSquares, Vector2Int square)
        => radiusSquares > 0 && CountToFarCorner(origin, square) <= radiusSquares;

    // ========== BURST, EMANATION, SPREAD, SPHERE, CYLINDER ==========

    /// <summary>
    /// The squares of a burst (and of an emanation, spread, sphere or cylinder placed as one) of
    /// <paramref name="radiusSquares"/> (e.g. 4 for 20 ft.) whose point of origin is <paramref name="origin"/>: every square
    /// whose far corner is within the radius counted from the origin (PHB p.175). Squares off the grid are left out (a
    /// null grid keeps them all, for geometry checks). A radius below 1 is taken as 1.
    /// </summary>
    public static HashSet<Vector2Int> GetBurstCells(GridIntersection origin, int radiusSquares, SquareGrid grid)
    {
        var cells = new HashSet<Vector2Int>();
        int r = Mathf.Max(1, radiusSquares);
        for (int x = origin.X - r; x <= origin.X + r - 1; x++)
        {
            for (int y = origin.Y - r; y <= origin.Y + r - 1; y++)
            {
                var pos = new Vector2Int(x, y);
                if (CountToFarCorner(origin, pos) <= r && (grid == null || grid.GetCell(pos) != null))
                    cells.Add(pos);
            }
        }
        return cells;
    }

    // ========== CUBE ==========

    /// <summary>
    /// The squares of a cube of <paramref name="sideSquares"/> squares a side centred on the intersection
    /// <paramref name="centre"/>, its point of origin, which must be in range (delegated RAW reading 2026-10-14: PHB p.175
    /// makes every point of origin an intersection and lists no cube; Order's Wrath is "a burst that fills a 30-ft. cube",
    /// PHB p.258). Order's Wrath's 30-ft. cube, Wall of Thorns' 10-ft. cube, Persistent Image's 20-ft. cube have even
    /// sides, so the cube is centred on its point of origin exactly; an odd side, which no spell has, is placed with the
    /// intersection half a square south-west of its centre. Squares off the grid are left out (a null grid keeps them all).
    /// </summary>
    public static HashSet<Vector2Int> GetCubeCells(GridIntersection centre, int sideSquares, SquareGrid grid)
    {
        var cells = new HashSet<Vector2Int>();
        int side = Mathf.Max(1, sideSquares);
        int lowX = centre.X - side / 2;
        int lowY = centre.Y - side / 2;
        for (int x = lowX; x < lowX + side; x++)
        {
            for (int y = lowY; y < lowY + side; y++)
            {
                var pos = new Vector2Int(x, y);
                if (grid == null || grid.GetCell(pos) != null)
                    cells.Add(pos);
            }
        }
        return cells;
    }

    // ========== CONE ==========
    //
    // PHB p.175: a cone shoots away from the caster in a quarter circle in the direction the caster designates; it starts
    // from any corner of the caster's square. DMG p.29: the caster declares a direction and the intersection where the
    // cone starts. Decision D5 (4) of docs/designs/cast_core_batch11.md, batch 11 step 24:
    //   - The cone is counted from its starting intersection like a burst (a square is in it when its far corner is within
    //     the length).
    //   - A diagonal cone is exactly one quadrant of the burst: 3, 6, 11, 24, 43 and 96 squares at 10, 15, 20, 30, 40 and
    //     60 ft.
    //   - A cone along a grid line follows the DMG's area templates (DMG p.306-307): a square is in it when its centre lies
    //     inside or exactly on the edge of the quarter circle's 90-degree wedge about the grid line through its start. At
    //     30 ft. that is rows of 2, 4, 6, 8, 6 and 2 squares (28), at 60 ft. 104 squares.
    //   - The 15-ft. cone along a grid line is a template of its own (DMG p.307): 1 square straight in front of the caster,
    //     then two rows of 3 (7 squares). Its row of one is the square at the start that is in front of the caster's space;
    //     from an intersection between two such squares, the one nearer the middle of the space, the north or east one on a
    //     tie (delegated RAW reading 2026-12-23: the template shows only a one-square caster).
    //   - The lengths with no template (10, 20, 40 and 50 ft.) follow the rule of the 30-ft. and 60-ft. ones: 4, 14, 48 and
    //     74 squares (delegated RAW reading 2026-12-23).
    //   - Its start is any corner of the caster's square, or for a creature bigger than one square any intersection on
    //     the edge of its space (delegated, by analogy with MM p.69 breath weapons); a cone never covers its source's own
    //     space (it shoots away from the caster).
    // ========================================================================

    /// <summary>True for a diagonal direction index (NE 1, SE 3, SW 5, NW 7 in <see cref="SquareGridUtils.Directions"/>).</summary>
    public static bool IsDiagonalDirection(int dirIndex)
    {
        return dirIndex == 1 || dirIndex == 3 || dirIndex == 5 || dirIndex == 7;
    }

    /// <summary>The length in squares of the cone whose grid-line shape is a template of its own (15 ft., DMG p.307).</summary>
    public const int ShortConeSquares = 3;

    /// <summary>True for a cone along a grid line of 15 ft.: 1 square, then two rows of 3 (DMG p.307; the CONE notes above).</summary>
    public static bool IsShortGridLineCone(int dirIndex, int lengthSquares)
        => lengthSquares == ShortConeSquares && dirIndex >= 0 && !IsDiagonalDirection(dirIndex);

    /// <summary>
    /// On which side of the grid line through <paramref name="start"/> the single square of a 15-ft. cone along that line
    /// lies (<see cref="IsShortGridLineCone"/>), for a source whose space is <paramref name="spaceSize"/> squares a side
    /// with its lower-left square at <paramref name="spaceBase"/>: +1 the north or east side, -1 the south or west one. It is
    /// the side of the middle of the space, so the square is straight in front of the source; +1 on the middle itself. Every
    /// other cone ignores it.
    /// </summary>
    public static int ConeLeadSide(GridIntersection start, int dirIndex, Vector2Int spaceBase, int spaceSize)
    {
        if (dirIndex < 0 || dirIndex >= SquareGridUtils.Directions.Length || IsDiagonalDirection(dirIndex))
            return 1;
        bool alongX = SquareGridUtils.Directions[dirIndex].x != 0;
        int at = alongX ? start.Y : start.X;
        int low = alongX ? spaceBase.y : spaceBase.x;
        return 2 * at <= 2 * low + Mathf.Max(1, spaceSize) ? 1 : -1;
    }

    /// <summary>
    /// True when <paramref name="square"/> is in a cone of <paramref name="lengthSquares"/> starting at
    /// <paramref name="start"/> in direction <paramref name="dirIndex"/> (an index into
    /// <see cref="SquareGridUtils.Directions"/>); see the CONE notes above. <paramref name="leadSide"/> places a 15-ft.
    /// grid-line cone's single square (<see cref="ConeLeadSide"/>).
    /// </summary>
    public static bool IsSquareInCone(GridIntersection start, int dirIndex, int lengthSquares, int leadSide, Vector2Int square)
    {
        if (dirIndex < 0 || dirIndex >= SquareGridUtils.Directions.Length)
            return false;

        Vector2Int d = SquareGridUtils.Directions[dirIndex];
        bool shortCone = IsShortGridLineCone(dirIndex, lengthSquares);
        if (!shortCone && CountToFarCorner(start, square) > Mathf.Max(1, lengthSquares))
            return false;
        if (d.x != 0 && d.y != 0)
        {
            // Diagonal: the quadrant of the burst on that side of the start.
            bool inX = d.x > 0 ? square.x >= start.X : square.x < start.X;
            bool inY = d.y > 0 ? square.y >= start.Y : square.y < start.Y;
            return inX && inY;
        }

        // Along a grid line: the forward index f (from 0) and the signed lateral index a (0 the row on the north or east
        // side of the grid line through the start, -1 the row on its other side).
        int f, a;
        if (d.x != 0)
        {
            f = d.x > 0 ? square.x - start.X : start.X - 1 - square.x;
            a = square.y - start.Y;
        }
        else
        {
            f = d.y > 0 ? square.y - start.Y : start.Y - 1 - square.y;
            a = square.x - start.X;
        }
        if (f < 0)
            return false;
        if (shortCone)
            return f < ShortConeSquares && Mathf.Abs(a - (leadSide >= 0 ? 0 : -1)) <= (f == 0 ? 0 : 1);
        // The square's centre is inside the wedge or on its edge (the squares the edge cuts in half, DMG p.306-307).
        int l = a >= 0 ? a : -1 - a;
        return l <= f;
    }

    /// <summary>
    /// The squares of a cone of <paramref name="lengthSquares"/> (e.g. 3 for 15 ft.) starting at the intersection
    /// <paramref name="start"/> in direction <paramref name="dirIndex"/> (one of the 8 in
    /// <see cref="SquareGridUtils.Directions"/>), counted as in <see cref="IsSquareInCone"/>, for a source whose space is
    /// <paramref name="sourceSize"/> squares a side from <paramref name="sourceBase"/> (<see cref="ConeLeadSide"/>). Squares
    /// off the grid are left out (a null grid keeps them all). Whether the start is legal for the caster (a corner of its
    /// square, the cone clear of its space) is <see cref="IsClearOfSpace"/> and <see cref="GetSpaceEdgeIntersections"/>.
    /// </summary>
    public static HashSet<Vector2Int> GetConeCells(GridIntersection start, int dirIndex, int lengthSquares, Vector2Int sourceBase,
        int sourceSize, SquareGrid grid)
        => GetConeCells(start, dirIndex, lengthSquares, ConeLeadSide(start, dirIndex, sourceBase, sourceSize), grid);

    /// <summary><see cref="GetConeCells(GridIntersection, int, int, Vector2Int, int, SquareGrid)"/> with its lead side given (<see cref="ConeLeadSide"/>).</summary>
    public static HashSet<Vector2Int> GetConeCells(GridIntersection start, int dirIndex, int lengthSquares, int leadSide, SquareGrid grid)
    {
        var cells = new HashSet<Vector2Int>();
        int r = Mathf.Max(1, lengthSquares);
        for (int x = start.X - r; x <= start.X + r - 1; x++)
        {
            for (int y = start.Y - r; y <= start.Y + r - 1; y++)
            {
                var pos = new Vector2Int(x, y);
                if (IsSquareInCone(start, dirIndex, r, leadSide, pos) && (grid == null || grid.GetCell(pos) != null))
                    cells.Add(pos);
            }
        }
        return cells;
    }

    // ---- Direction Utilities ----

    /// <summary>
    /// Snap a continuous direction vector to one of 8 grid directions.
    /// Returns the index into SquareGridUtils.Directions.
    /// </summary>
    public static int GetClosestDirectionIndex(Vector2 direction)
    {
        if (direction == Vector2.zero) return 0; // Default: North

        float bestDot = -2f;
        int bestIndex = 0;

        for (int i = 0; i < SquareGridUtils.Directions.Length; i++)
        {
            Vector2 d = new Vector2(SquareGridUtils.Directions[i].x, SquareGridUtils.Directions[i].y).normalized;
            float dot = Vector2.Dot(direction, d);
            if (dot > bestDot)
            {
                bestDot = dot;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    // ========== LINE ==========
    //
    // PHB p.175-176: a line shoots away from the caster in the direction the caster designates; it starts from any corner
    // of the caster's square and extends to the limit of its range. The Line Attacks diagram (PHB p.176) aims it at any
    // grid intersection within range and affects every square it passes through or touches: at an intersection it passes
    // after its start, the two squares that meet it only there are in it too, and a line along a grid line takes the
    // squares on both sides. The squares that touch only its starting corner are not. The text beside the diagram says only
    // "passes through"; the diagram is the more specific of the two (delegated RAW reading 2026-12-23). A square is kept
    // when its far corner is within the length, counted from the start as for any area (batch 11 step 24, decision D5).
    // A wall drawn as a line is not a line attack: it keeps the squares it passes through (GetWallLineCells).
    // ========================================================================

    /// <summary>
    /// The squares of a line attack of <paramref name="lengthSquares"/> (e.g. 12 for 60 ft.) starting at the intersection
    /// <paramref name="start"/> and aimed through the grid point <paramref name="towardGrid"/> (grid units: a square's
    /// centre is its coordinates; a legal aim is an intersection's <see cref="GridIntersection.GridPoint"/>). The point gives
    /// only the direction: the line always runs its full length. The squares it passes through or touches (the LINE notes
    /// above). Squares off the grid are left out (a null grid keeps them all).
    /// </summary>
    public static HashSet<Vector2Int> GetLineCells(GridIntersection start, Vector2 towardGrid, int lengthSquares, SquareGrid grid)
        => LineCells(start, towardGrid, lengthSquares, grid, touched: true);

    /// <summary>The squares a wall drawn from <paramref name="start"/> through <paramref name="towardGrid"/> passes through (Wind Wall, Wall of Force): <see cref="GetLineCells"/> without the squares it only touches.</summary>
    public static HashSet<Vector2Int> GetWallLineCells(GridIntersection start, Vector2 towardGrid, int lengthSquares, SquareGrid grid)
        => LineCells(start, towardGrid, lengthSquares, grid, touched: false);

    private static HashSet<Vector2Int> LineCells(GridIntersection start, Vector2 towardGrid, int lengthSquares, SquareGrid grid, bool touched)
    {
        var result = new HashSet<Vector2Int>();
        int length = Mathf.Max(1, lengthSquares);
        Vector2 s = start.GridPoint;
        Vector2 dir = towardGrid - s;
        if (dir.sqrMagnitude < 1e-6f)
            return result;
        dir.Normalize();

        // Farther than any square the count can admit (a diagonal of length L reaches at most L squares away).
        Vector2 end = s + dir * (length + 2f);
        List<LineSegment> segments = TraceLineSegments(s, end);
        if (touched)
            AddTouchedSquares(segments, s, end);
        foreach (LineSegment seg in segments)
        {
            if (CountToFarCorner(start, seg.cell) <= length && (grid == null || grid.GetCell(seg.cell) != null))
                result.Add(seg.cell);
        }
        return result;
    }

    /// <summary>
    /// Adds to <paramref name="segments"/>, the trace of the line from the intersection point <paramref name="start"/> to
    /// <paramref name="end"/> (<see cref="TraceLineSegments"/>), the squares the line only touches (PHB p.176, the diagram):
    /// for a line along a grid line the squares on its other side, over the same stretch; otherwise the two squares that
    /// meet it only at each intersection it passes after its start, with that point as their stretch. Shared by the flat
    /// line (<see cref="GetLineCells"/>) and the 3D one (AreaVolume).
    /// </summary>
    public static void AddTouchedSquares(List<LineSegment> segments, Vector2 start, Vector2 end)
    {
        int count = segments.Count;
        Vector2 d = end - start;
        bool alongX = Mathf.Abs(d.y) < 1e-4f, alongY = Mathf.Abs(d.x) < 1e-4f;
        if (alongX || alongY)
        {
            // The start is an intersection, so the whole line runs on a grid line.
            GridIntersection o = GridIntersection.NearestToGridPoint(start);
            for (int i = 0; i < count; i++)
            {
                LineSegment seg = segments[i];
                seg.cell = alongX
                    ? new Vector2Int(seg.cell.x, seg.cell.y >= o.Y ? o.Y - 1 : o.Y)
                    : new Vector2Int(seg.cell.x >= o.X ? o.X - 1 : o.X, seg.cell.y);
                segments.Add(seg);
            }
            return;
        }
        for (int i = 1; i < count; i++)
        {
            // A line that is not along a grid line passes an intersection where both coordinates of its square change.
            Vector2Int from = segments[i - 1].cell, to = segments[i].cell;
            if (from.x == to.x || from.y == to.y)
                continue;
            float t = segments[i].t0;
            segments.Add(new LineSegment { cell = new Vector2Int(from.x, to.y), t0 = t, t1 = t });
            segments.Add(new LineSegment { cell = new Vector2Int(to.x, from.y), t0 = t, t1 = t });
        }
    }

    /// <summary>
    /// Trace a line segment from start to end through the grid and collect
    /// all cells the line passes through. Uses a boundary-crossing algorithm:
    /// finds all t-values where the line crosses vertical (x = n+0.5) or
    /// horizontal (y = m+0.5) grid boundaries, then samples the midpoint of
    /// each segment to determine which cell the line is in.
    /// </summary>
    /// <param name="start">Start point of the line (grid units)</param>
    /// <param name="end">End point of the line (grid units)</param>
    /// <param name="excludedCell">A cell left out of the result</param>
    /// <param name="grid">Reference to the game grid for bounds checking (null keeps every cell)</param>
    /// <returns>Set of grid cells the line passes through</returns>
    private static HashSet<Vector2Int> TraceLineThroughGrid(
        Vector2 start, Vector2 end, Vector2Int excludedCell, SquareGrid grid)
    {
        var cells = new HashSet<Vector2Int>();
        foreach (LineSegment seg in TraceLineSegments(start, end))
        {
            if (seg.cell != excludedCell && (grid == null || grid.GetCell(seg.cell) != null))
                cells.Add(seg.cell);
        }
        return cells;
    }

    /// <summary>One stretch of a traced line inside one square: the square and the line parameters (0 at the start, 1 at the end) where it enters and leaves it.</summary>
    public struct LineSegment
    {
        public Vector2Int cell;
        public float t0;
        public float t1;
    }

    /// <summary>
    /// Trace a line segment from start to end through the grid: each stretch inside one square, in order, with the
    /// parameters where it enters and leaves (a boundary-crossing walk: the t-values where the line crosses x = n+0.5 or
    /// y = m+0.5, each stretch's square found at its midpoint). Off-grid squares are included; a stretch shorter than
    /// 1e-5 (a corner crossing) is merged. Shared by the flat lines (<see cref="GetLineCells"/>, the walls) and the 3D line
    /// (AreaVolume); the squares a line attack only touches are <see cref="AddTouchedSquares"/>.
    /// </summary>
    public static List<LineSegment> TraceLineSegments(Vector2 start, Vector2 end)
    {
        var result = new List<LineSegment>();

        float dx = end.x - start.x;
        float dy = end.y - start.y;

        if (Mathf.Abs(dx) < 1e-6f && Mathf.Abs(dy) < 1e-6f) return result;

        // Cell (cx, cy) occupies [cx-0.5, cx+0.5] x [cy-0.5, cy+0.5], so boundaries are at x = n+0.5 and y = m+0.5.
        var tList = new List<float>();
        tList.Add(0f);

        if (Mathf.Abs(dx) > 1e-6f)
        {
            float xLo = Mathf.Min(start.x, end.x);
            float xHi = Mathf.Max(start.x, end.x);
            int nLo = Mathf.CeilToInt(xLo - 0.5f);
            int nHi = Mathf.FloorToInt(xHi - 0.5f);
            for (int n = nLo; n <= nHi; n++)
            {
                float t = (n + 0.5f - start.x) / dx;
                if (t > 1e-6f && t < 1f - 1e-6f)
                    tList.Add(t);
            }
        }

        if (Mathf.Abs(dy) > 1e-6f)
        {
            float yLo = Mathf.Min(start.y, end.y);
            float yHi = Mathf.Max(start.y, end.y);
            int mLo = Mathf.CeilToInt(yLo - 0.5f);
            int mHi = Mathf.FloorToInt(yHi - 0.5f);
            for (int m = mLo; m <= mHi; m++)
            {
                float t = (m + 0.5f - start.y) / dy;
                if (t > 1e-6f && t < 1f - 1e-6f)
                    tList.Add(t);
            }
        }

        tList.Add(1f);
        tList.Sort();

        // Remove near-duplicate t-values (a crossing through a grid intersection).
        var segments = new List<float> { tList[0] };
        for (int i = 1; i < tList.Count; i++)
        {
            if (tList[i] - segments[segments.Count - 1] > 1e-5f)
                segments.Add(tList[i]);
        }

        for (int i = 0; i < segments.Count - 1; i++)
        {
            float midT = (segments[i] + segments[i + 1]) / 2f;
            float mx = start.x + midT * dx;
            float my = start.y + midT * dy;
            // Cell (cx, cy) contains point (mx, my) when cx - 0.5 <= mx < cx + 0.5.
            int cx = Mathf.FloorToInt(mx + 0.5f);
            int cy = Mathf.FloorToInt(my + 0.5f);
            result.Add(new LineSegment { cell = new Vector2Int(cx, cy), t0 = segments[i], t1 = segments[i + 1] });
        }

        return result;
    }

    // ========== ORIGINS AND AIMS (batch 11 step 24, decision D5) ==========

    /// <summary>
    /// The intersections on the edge of a space of <paramref name="sizeSquares"/> by <paramref name="sizeSquares"/>
    /// squares whose lower-left square is <paramref name="basePosition"/>: where a cone or a line starts (PHB p.175 "any
    /// corner of your square"; for a creature bigger than one square any intersection on the edge of its space, delegated
    /// RAW reading 2026-10-14 by analogy with MM p.69 breath weapons: "adjacent to the dragon" is read as touching its
    /// space, so an intersection a square away from it is not a start). The four corners come first, north-east, north-west,
    /// south-east, south-west, so a tie in <see cref="NearestEdgeIntersection"/> goes to the north-east one.
    /// </summary>
    public static List<GridIntersection> GetSpaceEdgeIntersections(Vector2Int basePosition, int sizeSquares)
    {
        int s = Mathf.Max(1, sizeSquares);
        int x0 = basePosition.x, y0 = basePosition.y, x1 = basePosition.x + s, y1 = basePosition.y + s;
        var list = new List<GridIntersection>
        {
            new GridIntersection(x1, y1),
            new GridIntersection(x0, y1),
            new GridIntersection(x1, y0),
            new GridIntersection(x0, y0)
        };
        for (int x = x0 + 1; x < x1; x++)
        {
            list.Add(new GridIntersection(x, y1));
            list.Add(new GridIntersection(x, y0));
        }
        for (int y = y0 + 1; y < y1; y++)
        {
            list.Add(new GridIntersection(x1, y));
            list.Add(new GridIntersection(x0, y));
        }
        return list;
    }

    /// <summary>
    /// The points of origin of an area centred on a creature (a burst or emanation "centered on you"): the intersection at,
    /// or nearest, the centre of its space (decision D5 (3), delegated RAW reading 2026-10-14). A space of odd width (Small,
    /// Medium, Huge) has four, the corners of its central square, which the caster chooses among; an even one (Large,
    /// Gargantuan) has one, its centre. The first is the default (the north-east corner), the one a cast with no choice uses.
    /// The creature's own space is always inside the area.
    /// </summary>
    public static List<GridIntersection> GetCreatureCentredOrigins(Vector2Int basePosition, int sizeSquares)
    {
        int s = Mathf.Max(1, sizeSquares);
        var list = new List<GridIntersection>();
        if (s % 2 == 0)
        {
            list.Add(new GridIntersection(basePosition.x + s / 2, basePosition.y + s / 2));
            return list;
        }
        int cx = basePosition.x + (s - 1) / 2;
        int cy = basePosition.y + (s - 1) / 2;
        list.Add(new GridIntersection(cx + 1, cy + 1));
        list.Add(new GridIntersection(cx, cy + 1));
        list.Add(new GridIntersection(cx + 1, cy));
        list.Add(new GridIntersection(cx, cy));
        return list;
    }

    /// <summary>
    /// The squares of a burst of <paramref name="radiusSquares"/> centred on a creature (from one of its creature-centred
    /// origins, <paramref name="origin"/>): the burst counted from the origin, plus the creature's own space, which is always
    /// inside an area centred on it (decision D5 (3)); the count alone leaves out a Huge creature's far corners in a 10-ft.
    /// burst. Squares off the grid are left out (a null grid keeps them all).
    /// </summary>
    public static HashSet<Vector2Int> GetCreatureCentredBurstCells(Vector2Int basePosition, int sizeSquares, GridIntersection origin,
        int radiusSquares, SquareGrid grid)
    {
        HashSet<Vector2Int> cells = GetBurstCells(origin, radiusSquares, grid);
        int s = Mathf.Max(1, sizeSquares);
        for (int x = basePosition.x; x < basePosition.x + s; x++)
        {
            for (int y = basePosition.y; y < basePosition.y + s; y++)
            {
                var pos = new Vector2Int(x, y);
                if (grid == null || grid.GetCell(pos) != null)
                    cells.Add(pos);
            }
        }
        return cells;
    }

    /// <summary>The creature-centred origins of <paramref name="creature"/>'s space (<see cref="GetCreatureCentredOrigins(Vector2Int,int)"/>).</summary>
    public static List<GridIntersection> GetCreatureCentredOrigins(CharacterController creature)
        => creature == null
            ? new List<GridIntersection>()
            : GetCreatureCentredOrigins(creature.GridPosition, creature.GetCurrentSpaceSquares());

    /// <summary>
    /// The creature-centred origin (<see cref="GetCreatureCentredOrigins(CharacterController)"/>) of a burst of
    /// <paramref name="radiusSquares"/> centred on <paramref name="creature"/> that takes in the most living creatures other
    /// than it (the first on a tie): the corner a handler with no aiming step picks for its caster, PC or NPC alike (Prayer's
    /// own resolver; batch 11 step 24). It counts those the creature knows of, where it has them (KnownSpaces; batch 17 step 21).
    /// The creature's own space is always inside.
    /// </summary>
    public static GridIntersection BestCreatureCentredOrigin(CharacterController creature, int radiusSquares, SquareGrid grid)
        => BestCreatureCentredOrigin(creature, radiusSquares, grid, null);

    /// <summary>
    /// <see cref="BestCreatureCentredOrigin(CharacterController, int, SquareGrid)"/> scored by <paramref name="score"/>: the
    /// origin whose burst gives the highest sum of <paramref name="score"/> over the living creatures in it other than the
    /// centre creature (null: 1 each), the first on a tie. Invisibility Purge scored with it until batch 17 step 3: its
    /// caster cannot choose a corner by creatures it does not see (InvisibilityPurgeEffect).
    /// </summary>
    public static GridIntersection BestCreatureCentredOrigin(CharacterController creature, int radiusSquares, SquareGrid grid,
        System.Func<CharacterController, int> score)
    {
        List<GridIntersection> origins = GetCreatureCentredOrigins(creature);
        if (origins.Count == 0)
            return default;
        GridIntersection best = origins[0];
        int bestCount = int.MinValue;
        var known = new KnownSpaces(creature);
        foreach (GridIntersection origin in origins)
        {
            int count = 0;
            HashSet<Vector2Int> cells = GetCreatureCentredBurstCells(creature.GridPosition, creature.GetCurrentSpaceSquares(), origin, radiusSquares, grid);
            foreach (CharacterController c in known.CreaturesIn(cells, null, grid))
            {
                if (c != creature)
                    count += score != null ? score(c) : 1;
            }
            if (count > bestCount)
            {
                bestCount = count;
                best = origin;
            }
        }
        return best;
    }

    /// <summary>
    /// True when any square of <paramref name="creature"/>'s space is in <paramref name="cells"/>: the measure the area's
    /// resolution uses (<see cref="GetTargetsInArea"/> counts every occupied square), which the AI's ally sparing and the
    /// breath weapons use too, so a Large creature covered only by its other squares is counted (batch 11 step 24 review).
    /// </summary>
    public static bool IsCreatureInCells(HashSet<Vector2Int> cells, CharacterController creature)
    {
        if (cells == null || creature == null)
            return false;
        if (cells.Contains(creature.GridPosition))
            return true;
        foreach (Vector2Int square in creature.GetOccupiedSquares())
        {
            if (cells.Contains(square))
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when the area's squares hold a square of <paramref name="creature"/>'s space (<see cref="IsCreatureInCells"/>)
    /// and, with a <paramref name="volume"/>, the area meets its space at its height (<see cref="AreaVolume.MeetsSpace"/>,
    /// batch 16 step 5, DR11, DR12). The one membership test of the cast core's area filter, the AI's scoring and the
    /// breath weapons, for PCs and NPCs alike.
    /// </summary>
    public static bool IsCreatureInArea(HashSet<Vector2Int> cells, AreaVolume volume, CharacterController creature)
        => IsCreatureInCells(cells, creature) && (volume == null || volume.MeetsSpace(creature, cells));

    /// <summary><see cref="IsCreatureInArea(HashSet{Vector2Int}, AreaVolume, CharacterController)"/> for an aim.</summary>
    public static bool IsCreatureInArea(AreaAim aim, CharacterController creature)
        => aim != null && IsCreatureInArea(aim.Cells, aim.Volume, creature);

    /// <summary>
    /// True when any square of <paramref name="creature"/>'s space is in a burst of <paramref name="radiusSquares"/> from
    /// <paramref name="origin"/>, the burst's origin at <paramref name="originFeet"/> (batch 16 step 5: a sphere, DR11; the
    /// flat test when the origin and the creature are both on the ground).
    /// </summary>
    public static bool IsCreatureInBurst(GridIntersection origin, int radiusSquares, CharacterController creature, int originFeet = 0)
    {
        if (creature == null)
            return false;
        if (originFeet != 0 || creature.ElevationFeet != 0)
            return AreaVolume.Sphere(origin, originFeet, radiusSquares).MeetsSpace(creature, null);
        foreach (Vector2Int square in creature.GetOccupiedSquares())
        {
            if (IsSquareWithinRadius(origin, radiusSquares, square))
                return true;
        }
        return false;
    }

    /// <summary>The intersection of <paramref name="candidates"/> nearest <paramref name="gridPoint"/> (grid units); the first on a tie.</summary>
    public static GridIntersection NearestOf(List<GridIntersection> candidates, Vector2 gridPoint)
    {
        GridIntersection best = candidates[0];
        float bestD = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            float d = (candidates[i].GridPoint - gridPoint).sqrMagnitude;
            if (d < bestD - 1e-6f)
            {
                bestD = d;
                best = candidates[i];
            }
        }
        return best;
    }

    /// <summary>The intersection on the edge of the space nearest <paramref name="gridPoint"/> (<see cref="GetSpaceEdgeIntersections"/>).</summary>
    public static GridIntersection NearestEdgeIntersection(Vector2Int basePosition, int sizeSquares, Vector2 gridPoint)
        => NearestOf(GetSpaceEdgeIntersections(basePosition, sizeSquares), gridPoint);

    /// <summary>The centre of a space in grid units (a square's centre is its coordinates).</summary>
    public static Vector2 SpaceCentre(Vector2Int basePosition, int sizeSquares)
    {
        float half = (Mathf.Max(1, sizeSquares) - 1) * 0.5f;
        return new Vector2(basePosition.x + half, basePosition.y + half);
    }

    /// <summary>True when <paramref name="gridPoint"/> (grid units) lies inside the space.</summary>
    public static bool IsPointInSpace(Vector2Int basePosition, int sizeSquares, Vector2 gridPoint)
    {
        int s = Mathf.Max(1, sizeSquares);
        return gridPoint.x > basePosition.x - 0.5f && gridPoint.x < basePosition.x + s - 0.5f
               && gridPoint.y > basePosition.y - 0.5f && gridPoint.y < basePosition.y + s - 0.5f;
    }

    /// <summary>True when none of <paramref name="cells"/> is in the space (a cone or line never covers its source's own squares).</summary>
    public static bool IsClearOfSpace(HashSet<Vector2Int> cells, Vector2Int basePosition, int sizeSquares)
    {
        if (cells == null)
            return true;
        int s = Mathf.Max(1, sizeSquares);
        foreach (Vector2Int c in cells)
        {
            if (c.x >= basePosition.x && c.x < basePosition.x + s && c.y >= basePosition.y && c.y < basePosition.y + s)
                return false;
        }
        return true;
    }

    /// <summary>
    /// The grid count from the nearest point of a space to the intersection <paramref name="point"/>: how far a point of
    /// origin is from the caster for the spell's range (counted from the caster's space to the intersection, intersection to
    /// intersection, PHB p.175).
    /// </summary>
    public static int CountFromSpace(Vector2Int basePosition, int sizeSquares, GridIntersection point)
    {
        int s = Mathf.Max(1, sizeSquares);
        int nx = Mathf.Clamp(point.X, basePosition.x, basePosition.x + s);
        int ny = Mathf.Clamp(point.Y, basePosition.y, basePosition.y + s);
        return GridCount(point.X - nx, point.Y - ny);
    }

    /// <summary>
    /// True when the point of origin <paramref name="point"/> is within <paramref name="rangeSquares"/> of the caster's space
    /// (<see cref="CountFromSpace"/>); a negative range means no limit.
    /// </summary>
    public static bool IsOriginWithinRange(Vector2Int casterBase, int casterSize, GridIntersection point, int rangeSquares)
        => rangeSquares < 0 || CountFromSpace(casterBase, casterSize, point) <= rangeSquares;

    /// <summary>
    /// <see cref="IsOriginWithinRange(Vector2Int, int, GridIntersection, int)"/> for a point of origin at
    /// <paramref name="pointFeet"/> (batch 16 step 5, DR10, DR11): the flat count from the caster's space combined with
    /// the vertical count from the caster's space (<paramref name="caster"/>'s elevation through its height) to the point
    /// (0 when the point is level with the space; the count to a point is gap / 5 rounded up). On the ground the flat test.
    /// </summary>
    public static bool IsOriginWithinRange(CharacterController caster, GridIntersection point, int pointFeet, int rangeSquares)
    {
        if (caster == null)
            return false;
        return IsOriginWithinRange(caster.GridPosition, caster.GetCurrentSpaceSquares(), caster, point, pointFeet, rangeSquares);
    }

    /// <summary>
    /// <see cref="IsOriginWithinRange(CharacterController, GridIntersection, int, int)"/> from a space at
    /// <paramref name="casterBase"/> of <paramref name="casterSize"/> squares (the caster's own, or one its aim search
    /// gives), its heights <paramref name="caster"/>'s. The one range count of a placed area's point of origin: the PC's
    /// aim and range highlight, the AI's aim search and the cast core's Legality stage (batch 16 step 5 review). With the
    /// caster's space touching the point's height (a caster on the ground, a point on the ground) the flat count exactly.
    /// </summary>
    public static bool IsOriginWithinRange(Vector2Int casterBase, int casterSize, CharacterController caster, GridIntersection point,
        int pointFeet, int rangeSquares)
    {
        if (rangeSquares < 0)
            return true;
        int flat = CountFromSpace(casterBase, casterSize, point);
        return VerticalGeometry.Distance3D(flat, VerticalCountToPoint(caster, pointFeet)) <= rangeSquares;
    }

    /// <summary>
    /// <see cref="IsWithinCastingRange(Vector2Int, Vector2Int, int)"/> from <paramref name="caster"/> at
    /// <paramref name="casterPos"/> to a square on the ground (a Grease square's anchor, a one-square effect's square;
    /// batch 16 step 5 review, DR10): the flat count combined with the vertical count from the caster's space down to the
    /// ground. A caster on the ground: the flat count exactly.
    /// </summary>
    public static bool IsSquareWithinCastingRange(CharacterController caster, Vector2Int casterPos, Vector2Int square, int rangeSquares)
    {
        if (rangeSquares < 0) return true;
        int dist = SquareGridUtils.GetDistance(casterPos, square);
        return VerticalGeometry.Distance3D(dist, VerticalCountToPoint(caster, 0f)) <= rangeSquares;
    }

    /// <summary>The vertical count in squares from <paramref name="creature"/>'s space to a point at <paramref name="pointFeet"/>: 0 within its height, else the gap in 5-ft. steps rounded up.</summary>
    public static int VerticalCountToPoint(CharacterController creature, float pointFeet)
    {
        if (creature == null)
            return 0;
        float bottom = creature.ElevationFeet;
        float top = bottom + VerticalGeometry.HeightFeet(creature);
        float gap = pointFeet < bottom ? bottom - pointFeet : (pointFeet > top ? pointFeet - top : 0f);
        return gap <= 0f ? 0 : Mathf.CeilToInt(gap / VerticalGeometry.FeetPerSquare - 1e-4f);
    }

    /// <summary>
    /// The cone the caster aims toward <paramref name="gridPoint"/> (grid units; the cursor or the target's centre): it
    /// starts at the intersection on the edge of the caster's space nearest the point, in the one of 8 directions closest to
    /// the way from that start to the point. False when the point is inside the caster's space or the cone would cover it.
    /// The PC cursor and the AI's candidate aims use it, so both make the same choices (batch 11 step 24).
    /// </summary>
    public static bool TryAimCone(Vector2Int casterBase, int casterSize, Vector2 gridPoint, int lengthSquares, SquareGrid grid,
        out GridIntersection start, out int dirIndex, out HashSet<Vector2Int> cells)
    {
        start = default;
        dirIndex = -1;
        cells = null;
        if (IsPointInSpace(casterBase, casterSize, gridPoint))
            return false;
        start = NearestEdgeIntersection(casterBase, casterSize, gridPoint);
        Vector2 v = gridPoint - start.GridPoint;
        if (v.sqrMagnitude < 1e-6f)
            return false;
        dirIndex = GetClosestDirectionIndex(v);
        cells = GetConeCells(start, dirIndex, lengthSquares, casterBase, casterSize, grid);
        return cells.Count > 0 && IsClearOfSpace(cells, casterBase, casterSize);
    }

    private static readonly int[] LineTargetSteps = { 0, -1, 1 };

    /// <summary>
    /// The intersection a line aimed at <paramref name="gridPoint"/> (grid units; the cursor) runs to: the nearest one, as a
    /// burst's point of origin is (<see cref="GridIntersection.NearestToGridPoint"/>), but never one on the caster's own
    /// space, which the line starts from; the north-east one first on a tie (a square's centre gives its north-east corner).
    /// PHB p.176: a line runs from the caster's square to any grid intersection within range.
    /// </summary>
    public static GridIntersection LineTargetIntersection(Vector2Int casterBase, int casterSize, Vector2 gridPoint)
    {
        int s = Mathf.Max(1, casterSize);
        GridIntersection nearest = GridIntersection.NearestToGridPoint(gridPoint);
        GridIntersection best = nearest;
        float bestD = float.MaxValue;
        // The nearest one first, then its neighbours (the nearest is the north-east one of equals).
        foreach (int dy in LineTargetSteps)
        {
            foreach (int dx in LineTargetSteps)
            {
                var p = new GridIntersection(nearest.X + dx, nearest.Y + dy);
                if (p.X >= casterBase.x && p.X <= casterBase.x + s && p.Y >= casterBase.y && p.Y <= casterBase.y + s)
                    continue;
                float d = (p.GridPoint - gridPoint).sqrMagnitude;
                if (d < bestD - 1e-6f)
                {
                    bestD = d;
                    best = p;
                }
            }
        }
        return best;
    }

    /// <summary>
    /// The line attack the caster aims at <paramref name="gridPoint"/> (grid units; the cursor): it starts at the
    /// intersection on the edge of the caster's space nearest its target intersection (<see cref="LineTargetIntersection"/>)
    /// and runs through it to its full length (PHB p.176). False when the point is inside the caster's space, the target
    /// intersection is farther than the line's length, or the line would cross or touch the caster's space.
    /// </summary>
    public static bool TryAimLine(Vector2Int casterBase, int casterSize, Vector2 gridPoint, int lengthSquares, SquareGrid grid,
        out GridIntersection start, out HashSet<Vector2Int> cells)
    {
        start = default;
        cells = null;
        if (IsPointInSpace(casterBase, casterSize, gridPoint))
            return false;
        GridIntersection toward = LineTargetIntersection(casterBase, casterSize, gridPoint);
        start = NearestEdgeIntersection(casterBase, casterSize, toward.GridPoint);
        if (toward == start || CountBetween(start, toward) > Mathf.Max(1, lengthSquares))
            return false;
        cells = GetLineCells(start, toward.GridPoint, lengthSquares, grid);
        return cells.Count > 0 && IsClearOfSpace(cells, casterBase, casterSize);
    }

    /// <summary>
    /// The wall the caster draws through <paramref name="gridPoint"/> (grid units; the centre of the square picked) from the
    /// intersection on the edge of its space nearest it: Wind Wall and Wall of Force, which take the squares the line passes
    /// through (<see cref="GetWallLineCells"/>). False as for <see cref="TryAimLine"/>.
    /// </summary>
    public static bool TryAimWallLine(Vector2Int casterBase, int casterSize, Vector2 gridPoint, int lengthSquares, SquareGrid grid,
        out GridIntersection start, out HashSet<Vector2Int> cells)
    {
        start = default;
        cells = null;
        if (IsPointInSpace(casterBase, casterSize, gridPoint))
            return false;
        start = NearestEdgeIntersection(casterBase, casterSize, gridPoint);
        cells = GetWallLineCells(start, gridPoint, lengthSquares, grid);
        return cells.Count > 0 && IsClearOfSpace(cells, casterBase, casterSize);
    }

    /// <summary>
    /// True when <paramref name="spell"/> is a line attack (Lightning Bolt, Gust of Wind: aimed at an intersection, PHB
    /// p.176), false for any other shape and for a wall, which the game draws as a line of squares.
    /// </summary>
    public static bool IsLineAttack(SpellData spell)
        => spell != null && spell.AoEShapeType == AoEShape.Line && spell.SpellId != DND35e.Identifiers.SpellNames.WIND_WALL
           && AreaVolume.ForWallSpell(spell.SpellId, 0) == null;

    /// <summary>
    /// True when a straight line from <paramref name="start"/>, an intersection on the edge of the space, through
    /// <paramref name="toward"/> goes into the space or along its edge, so it would cover or touch one of its squares.
    /// </summary>
    public static bool RunsIntoSpace(GridIntersection start, GridIntersection toward, Vector2Int spaceBase, int spaceSize)
    {
        int s = Mathf.Max(1, spaceSize);
        int dx = toward.X - start.X, dy = toward.Y - start.Y;
        bool x = start.X >= spaceBase.x + s ? dx <= 0 : start.X > spaceBase.x || dx >= 0;
        bool y = start.Y >= spaceBase.y + s ? dy <= 0 : start.Y > spaceBase.y || dy >= 0;
        return x && y;
    }

    /// <summary>
    /// The aims a caster has at a creature for an area of <paramref name="shape"/> and <paramref name="sizeSquares"/>
    /// (radius, side or length), the same choices the PC cursor offers (batch 11 step 24, decision D5):
    /// a burst or cube placed at any intersection of the target's space (the four corners of a Small or Medium creature's
    /// square) within <paramref name="rangeSquares"/> of the caster (negative: no limit); a cone from each intersection on
    /// the edge of the caster's space, in the direction of the target's centre, and a line from each of them through each
    /// intersection of the target's space within the line's length (PHB p.176), kept when it covers one of the target's
    /// squares and is clear of the caster's space. A placed shape's origin must be in the caster's line of
    /// effect (<see cref="HasLineOfEffectToOrigin"/>), and every aim keeps only the squares its origin has line of effect to
    /// (<see cref="FilterCellsByLineOfEffect(HashSet{Vector2Int}, GridIntersection)"/>, the cast's filter), so the AI scores
    /// and a breath resolves what the area would reach. Order: the target's intersections row by row, or the caster's edge
    /// intersections in <see cref="GetSpaceEdgeIntersections"/> order.
    /// </summary>
    public static List<AreaAim> GetCandidateAimsAt(AoEShape shape, int sizeSquares, Vector2Int casterBase, int casterSize,
        Vector2Int targetBase, int targetSize, int rangeSquares, SquareGrid grid)
    {
        var aims = new List<AreaAim>();
        int ts = Mathf.Max(1, targetSize);
        if (IsPlacedShape(shape))
        {
            for (int y = targetBase.y; y <= targetBase.y + ts; y++)
            {
                for (int x = targetBase.x; x <= targetBase.x + ts; x++)
                {
                    var origin = new GridIntersection(x, y);
                    if (!IsOriginWithinRange(casterBase, casterSize, origin, rangeSquares)
                        || !HasLineOfEffectToOrigin(casterBase, casterSize, origin))
                        continue;
                    HashSet<Vector2Int> cells = shape == AoEShape.Cube
                        ? GetCubeCells(origin, sizeSquares, grid)
                        : GetBurstCells(origin, sizeSquares, grid);
                    RemoveCellsWithoutLineOfEffect(cells, origin);
                    if (cells.Count > 0)
                        aims.Add(new AreaAim(origin, -1, cells));
                }
            }
            return aims;
        }

        if (shape != AoEShape.Cone && shape != AoEShape.Line)
            return aims;

        if (shape == AoEShape.Line)
        {
            foreach (GridIntersection start in GetSpaceEdgeIntersections(casterBase, casterSize))
            {
                for (int y = targetBase.y; y <= targetBase.y + ts; y++)
                {
                    for (int x = targetBase.x; x <= targetBase.x + ts; x++)
                    {
                        var toward = new GridIntersection(x, y);
                        if (CountBetween(start, toward) > Mathf.Max(1, sizeSquares) || RunsIntoSpace(start, toward, casterBase, casterSize))
                            continue;
                        HashSet<Vector2Int> cells = GetLineCells(start, toward.GridPoint, sizeSquares, grid);
                        RemoveCellsWithoutLineOfEffect(cells, start);
                        if (cells.Count == 0 || IsClearOfSpace(cells, targetBase, ts))
                            continue;
                        aims.Add(new AreaAim(start, -1, cells) { Toward = toward });
                    }
                }
            }
            return aims;
        }

        Vector2 targetCentre = SpaceCentre(targetBase, ts);
        foreach (GridIntersection start in GetSpaceEdgeIntersections(casterBase, casterSize))
        {
            Vector2 v = targetCentre - start.GridPoint;
            if (v.sqrMagnitude < 1e-6f)
                continue;
            int dir = GetClosestDirectionIndex(v);
            HashSet<Vector2Int> cells = GetConeCells(start, dir, sizeSquares, casterBase, casterSize, grid);
            if (cells.Count == 0 || !IsClearOfSpace(cells, casterBase, casterSize))
                continue;
            RemoveCellsWithoutLineOfEffect(cells, start);
            if (cells.Count == 0 || IsClearOfSpace(cells, targetBase, ts))
                continue;
            aims.Add(new AreaAim(start, dir, cells));
        }
        return aims;
    }

    /// <summary>
    /// The directed aims (a cone or a line) of <paramref name="source"/> standing at <paramref name="sourceBase"/> at
    /// <paramref name="target"/> in three dimensions (batch 16 step 5, DR11): each flat aim of <see cref="GetCandidateAimsAt"/>
    /// level at the source's elevation (its start's height: the bottom of the source's space, a delegated RAW reading), kept
    /// when it meets the target's space; and, when the target's space is above or below the source's level, the same start
    /// with the cone tilted 45 degrees toward it or the line aimed through it (<see cref="AreaVolume.ConeTiltToward"/>,
    /// <see cref="AreaVolume.LineAimFeetAt"/>), its squares the volume's footprint, clear of the source's space and cut to
    /// line of effect from the start, kept when it meets the target. Level first, then tilted, each in the flat order. On
    /// the ground (source and target at elevation 0) this is the flat aims exactly, each with its level volume.
    /// The target is where the source has it (<paramref name="known"/>, the source's own; batch 17 step 21): no aim without a square.
    /// </summary>
    public static List<AreaAim> GetDirectedAimsAt3D(AoEShape shape, int lengthSquares, CharacterController source, Vector2Int sourceBase,
        CharacterController target, SquareGrid grid, KnownSpaces known = null)
    {
        var result = new List<AreaAim>();
        if (source == null || target == null || (shape != AoEShape.Cone && shape != AoEShape.Line))
            return result;
        known ??= new KnownSpaces(source);
        if (!known.TryGet(target, out CreatureLineOfEffect.Space there))
            return result;
        int sourceSize = source.GetCurrentSpaceSquares();
        int sourceFeet = source.ElevationFeet;
        List<AreaAim> flat = GetCandidateAimsAt(shape, lengthSquares, sourceBase, sourceSize, there.Base, there.Size, -1, grid);
        foreach (AreaAim aim in flat)
        {
            int lead = ConeLeadSide(aim.Origin, aim.DirIndex, sourceBase, sourceSize);
            AreaVolume level = shape == AoEShape.Cone
                ? AreaVolume.Cone(aim.Origin, sourceFeet, aim.DirIndex, lengthSquares, 0, lead)
                : AreaVolume.Line(aim.Origin, sourceFeet, aim.Toward.Value.GridPoint, sourceFeet, lengthSquares);
            aim.Volume = level;
            if (known.InArea(aim.Cells, level, target))
                result.Add(aim);
        }
        if (there.BottomFeet == sourceFeet)
            return result;
        int topLayer = sourceFeet / VerticalGeometry.FeetPerSquare + lengthSquares + 1;
        foreach (AreaAim aim in flat)
        {
            int lead = ConeLeadSide(aim.Origin, aim.DirIndex, sourceBase, sourceSize);
            AreaVolume raised = shape == AoEShape.Cone
                ? AreaVolume.Cone(aim.Origin, sourceFeet, aim.DirIndex, lengthSquares, AreaVolume.ConeTiltToward(there.BottomFeet, sourceFeet), lead)
                : AreaVolume.Line(aim.Origin, sourceFeet, aim.Toward.Value.GridPoint, AreaVolume.LineAimFeetAt(there, sourceFeet), lengthSquares);
            HashSet<Vector2Int> cells = raised.Footprint(grid, topLayer);
            if (cells.Count == 0 || !IsClearOfSpace(cells, sourceBase, sourceSize))
                continue;
            RemoveCellsWithoutLineOfEffect(cells, aim.Origin);
            var tilted = new AreaAim(aim.Origin, aim.DirIndex, cells, raised) { Toward = aim.Toward };
            if (known.InArea(cells, raised, target))
                result.Add(tilted);
        }
        return result;
    }

    /// <summary>
    /// Why <paramref name="source"/> cannot fire a cone or a line of <paramref name="lengthSquares"/> along <paramref name="aim"/> from where it
    /// stands, or null (batch 17 step 21): an aim of that shape and length that starts at an intersection on the edge of its space and at
    /// its height (PHB p.175-176, MM p.69). It asks nothing about who is there. Pure.
    /// </summary>
    public static string DirectedAimRefusal(CharacterController source, AoEShape shape, int lengthSquares, AreaAim aim)
    {
        AreaVolumeKind kind = shape == AoEShape.Cone ? AreaVolumeKind.Cone : AreaVolumeKind.Line;
        if (aim == null || aim.Cells.Count == 0 || aim.Volume == null || aim.Volume.Kind != kind || aim.Volume.SizeSquares != lengthSquares)
            return "the aim is of another shape or length";
        return aim.Volume.OriginFeet == source.ElevationFeet && GetSpaceEdgeIntersections(source.GridPosition, source.GetCurrentSpaceSquares()).Contains(aim.Origin)
            ? null : "the aim does not start from here";
    }

    /// <summary>
    /// The best directed aim (a cone or a line, <see cref="GetCandidateAimsAt"/>) of <paramref name="source"/> standing at
    /// <paramref name="sourceBase"/> at <paramref name="aimTarget"/>: the one that covers the most of the source's enemies
    /// less its allies (TeamUtility, relative to the source, which is never counted), the first on a tie; null when none
    /// covers the target. The choice of an aim, a player character's too, so it goes by what the source knows
    /// (<paramref name="known"/>, its own; batch 17 step 21): only creatures it knows of count, where it has them, and there is no aim
    /// at one it has no square for. Whom the area then hits is <see cref="GetTargetsInArea(HashSet{Vector2Int}, CharacterController, AoETargetFilter, SquareGrid, AreaVolume)"/>,
    /// the truth.
    /// </summary>
    public static AreaAim BestDirectedAimAt(CharacterController source, Vector2Int sourceBase, AoEShape shape, int lengthSquares,
        CharacterController aimTarget, SquareGrid grid, KnownSpaces known = null)
    {
        if (source == null || aimTarget == null || grid == null)
            return null;
        known ??= new KnownSpaces(source);
        List<AreaAim> aims = GetDirectedAimsAt3D(shape, lengthSquares, source, sourceBase, aimTarget, grid, known);
        AreaAim best = null;
        int bestScore = int.MinValue;
        foreach (AreaAim aim in aims)
        {
            int score = 0;
            foreach (CharacterController c in known.CreaturesIn(aim.Cells, aim.Volume, grid))
            {
                if (c == source)
                    continue;
                if (TeamUtility.IsEnemy(source, c))
                    score++;
                else if (TeamUtility.IsAlly(source, c))
                    score--;
            }
            if (score > bestScore)
            {
                bestScore = score;
                best = aim;
            }
        }
        return best;
    }

    // ========== TARGET FILTERING ==========

    /// <summary>
    /// The living creatures in <paramref name="cellPositions"/> that <paramref name="filter"/> lets the spell affect,
    /// judged relative to <paramref name="caster"/> with TeamUtility (SPL-119, batch 11 step 23): All takes every creature
    /// (the caster too); AlliesOnly the caster and its allies (TeamUtility.IsAlly; Bless, PHB p.205: "the caster and all
    /// allies"); EnemiesOnly the caster's enemies (TeamUtility.IsEnemy; Bane, PHB p.203); Self only the caster. The same
    /// for a Player-team and an Enemy-team caster. A creature that fills several squares of the area counts once, and every
    /// living creature in a square is taken, not only the first one there (GRID-032).
    /// </summary>
    public static List<CharacterController> GetTargetsInArea(
        HashSet<Vector2Int> cellPositions,
        CharacterController caster,
        AoETargetFilter filter,
        SquareGrid grid)
    {
        return GetTargetsInArea(cellPositions, caster, filter, grid, null);
    }

    /// <summary>
    /// <see cref="GetTargetsInArea(HashSet{Vector2Int}, CharacterController, AoETargetFilter, SquareGrid)"/> in three
    /// dimensions (batch 16 step 5, DR11, DR12): a creature over the squares is kept when <paramref name="volume"/> meets its
    /// space at its height (<see cref="AreaVolume.MeetsSpace"/>). Null <paramref name="volume"/>: the flat rule. An area
    /// affects everything in its squares (PHB p.175-176), so each living creature a square holds is tested by its own space:
    /// both halves of a grapple, a swarm and the creature under it, a creature standing on a corpse (GRID-032).
    /// </summary>
    public static List<CharacterController> GetTargetsInArea(
        HashSet<Vector2Int> cellPositions,
        CharacterController caster,
        AoETargetFilter filter,
        SquareGrid grid,
        AreaVolume volume)
    {
        var targets = new List<CharacterController>();
        var seen = new HashSet<CharacterController>();
        if (cellPositions == null || grid == null)
            return targets;

        foreach (Vector2Int pos in cellPositions)
        {
            SquareCell cell = grid.GetCell(pos);
            if (cell == null)
                continue;
            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int i = 0; i < occupants.Count; i++)
            {
                CharacterController occupant = occupants[i];
                if (occupant == null || occupant.Stats == null || occupant.Stats.IsDead || !seen.Add(occupant))
                    continue;
                if (IncludedByFilter(caster, occupant, filter) && (volume == null || volume.MeetsSpace(occupant, cellPositions)))
                    targets.Add(occupant);
            }
        }

        return targets;
    }

    /// <summary>Whether <paramref name="filter"/> lets an area spell of <paramref name="caster"/> affect <paramref name="creature"/> (<see cref="GetTargetsInArea"/>).</summary>
    public static bool IncludedByFilter(CharacterController caster, CharacterController creature, AoETargetFilter filter)
    {
        if (creature == null)
            return false;
        switch (filter)
        {
            case AoETargetFilter.All:
                return true;
            case AoETargetFilter.AlliesOnly:
                return creature == caster || TeamUtility.IsAlly(caster, creature);
            case AoETargetFilter.EnemiesOnly:
                return TeamUtility.IsEnemy(caster, creature);
            case AoETargetFilter.Self:
                return creature == caster;
            default:
                return false;
        }
    }

    /// <summary>
    /// Check if a target position is within the spell's placement range from the caster.
    /// For burst spells, this checks if the center point is within range.
    /// Cone spells always originate from the caster, so range is implicit.
    /// </summary>
    public static bool IsWithinCastingRange(Vector2Int casterPos, Vector2Int targetPos, int rangeSquares)
    {
        if (rangeSquares < 0) return true; // Self-range, always valid
        int dist = SquareGridUtils.GetDistance(casterPos, targetPos);
        return dist <= rangeSquares;
    }

    /// <summary>
    /// <see cref="IsWithinCastingRange(Vector2Int, Vector2Int, int)"/> for a creature target (batch 16 step 4, DR10): the
    /// caster's square to the target's nearest square, with the vertical term across heights
    /// (<see cref="CasterLevelRules.DistanceToTarget"/>, the measure the cast core's range test uses). Two creatures on the
    /// ground measure as the square overload does to the nearest square.
    /// </summary>
    public static bool IsWithinCastingRange(CharacterController caster, CharacterController target, int rangeSquares)
    {
        if (rangeSquares < 0) return true; // Self-range, always valid
        if (caster == null || target == null) return false;
        return CasterLevelRules.DistanceToTarget(caster, target) <= rangeSquares;
    }

    // ================================================================
    //  Wall of Fire — arbitrary-origin line and ring cell computation
    //  (D&D 3.5e PHB p.298)
    // ================================================================

    /// <summary>
    /// Compute grid cells along a line between two arbitrary points (not necessarily
    /// starting from the caster). Used by Wall of Fire Line Mode where the player
    /// picks both start and end points.
    /// </summary>
    /// <param name="startPos">Start of the wall (first click)</param>
    /// <param name="endPos">End of the wall (second click)</param>
    /// <param name="maxLengthSquares">Maximum number of squares the wall can span</param>
    /// <param name="grid">Reference to the game grid</param>
    /// <returns>Set of grid cells the wall passes through (includes both endpoints)</returns>
    public static HashSet<Vector2Int> GetLineCellsBetweenPoints(
        Vector2Int startPos, Vector2Int endPos, int maxLengthSquares, SquareGrid grid)
    {
        var result = new HashSet<Vector2Int>();
        if (grid == null) return result;
        if (startPos == endPos)
        {
            // Single-cell wall (degenerate)
            if (grid.GetCell(startPos) != null)
                result.Add(startPos);
            return result;
        }

        int actualDist = SquareGridUtils.GetDistance(startPos, endPos);
        if (actualDist > maxLengthSquares)
        {
            // Clamp: trace only maxLengthSquares in the chosen direction
            Vector2 dir = new Vector2(endPos.x - startPos.x, endPos.y - startPos.y);
            dir.Normalize();
            endPos = new Vector2Int(
                Mathf.RoundToInt(startPos.x + dir.x * maxLengthSquares),
                Mathf.RoundToInt(startPos.y + dir.y * maxLengthSquares));
        }

        // Trace through grid using the same boundary-crossing algorithm
        Vector2 start = new Vector2(startPos.x, startPos.y);
        Vector2 end = new Vector2(endPos.x, endPos.y);

        // We pass Vector2Int.one * -9999 as "excluded cell" so nothing is excluded
        Vector2Int noExclude = new Vector2Int(-9999, -9999);
        HashSet<Vector2Int> traced = TraceLineThroughGrid(start, end, noExclude, grid);

        foreach (Vector2Int cell in traced)
        {
            int distFromStart = SquareGridUtils.GetDistance(startPos, cell);
            if (distFromStart <= maxLengthSquares && grid.GetCell(cell) != null)
                result.Add(cell);
        }

        // Ensure both endpoints are included if valid
        if (grid.GetCell(startPos) != null)
            result.Add(startPos);
        if (grid.GetCell(endPos) != null
            && SquareGridUtils.GetDistance(startPos, endPos) <= maxLengthSquares)
            result.Add(endPos);

        return result;
    }

    /// <summary>
    /// Compute the cells forming a ring (circle perimeter) of a given radius
    /// centered on a point. Used by Wall of Fire Ring Mode.
    ///
    /// A cell is part of the ring if its D&D 3.5e distance from center == radius.
    /// This creates a 1-cell-wide ring at the specified distance.
    /// </summary>
    /// <param name="center">Center of the ring</param>
    /// <param name="radius">Radius in squares (D&D 3.5e alternating diagonal distance)</param>
    /// <param name="grid">Reference to the game grid</param>
    /// <returns>Set of grid cells forming the ring perimeter</returns>
    public static HashSet<Vector2Int> GetRingCells(Vector2Int center, int radius, SquareGrid grid)
    {
        var result = new HashSet<Vector2Int>();
        if (grid == null || radius <= 0) return result;

        // Check all cells within a bounding box; include cells whose D&D distance == radius
        // For the ring to be visible, we also include cells at distance radius-1 to radius
        // if that would make the ring too thin. But for D&D 3.5e, exactly == radius is correct.
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                Vector2Int cell = new Vector2Int(center.x + dx, center.y + dy);
                int dist = SquareGridUtils.GetDistance(center, cell);

                // Ring = cells exactly at the specified radius distance
                if (dist == radius && grid.GetCell(cell) != null)
                {
                    result.Add(cell);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Preview helper: get ring cells for hover preview during Wall of Fire Ring mode.
    /// Same as GetRingCells but doesn't require a confirmed radius — uses mouse distance.
    /// </summary>
    public static HashSet<Vector2Int> GetRingPreviewCells(
        Vector2Int center, Vector2 mouseWorldPos, int maxRadius, SquareGrid grid)
    {
        Vector2Int mouseGrid = WorldToGrid(mouseWorldPos);
        int hoverRadius = Mathf.Clamp(
            SquareGridUtils.GetDistance(center, mouseGrid), 1, maxRadius);
        return GetRingCells(center, hoverRadius, grid);
    }

    /// <summary>
    /// Convert a world position to grid coordinates.
    /// Public wrapper for use by other systems.
    /// </summary>
    public static Vector2Int WorldToGrid(Vector2 worldPos)
    {
        return SquareGridUtils.WorldToGrid(worldPos);
    }

    // ═══════════════════════════════════════════════════
    // LINE-OF-EFFECT FILTERING (generic — uses LineOfEffectService)
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// Filter AoE cells by removing any cell whose line of effect from the AoE
    /// origin is blocked by any registered <see cref="ILineOfEffectBlocker"/>
    /// (Wall of Ice, Resilient Sphere, future wall spells, terrain, etc.).
    /// Cells that belong to a blocker (e.g., intact wall cells, sphere cells) are
    /// kept so the AoE can interact with/damage the blocker.
    /// </summary>
    /// <param name="aoeCells">The original set of AoE cells (modified in place).</param>
    /// <param name="origin">The AoE origin point (burst center, or caster position for cone/line).</param>
    /// <returns>The set of cells that were removed (blocked by LoE).</returns>
    public static HashSet<Vector2Int> FilterCellsByLineOfEffect(
        HashSet<Vector2Int> aoeCells, Vector2Int origin)
    {
        var blockedCells = new HashSet<Vector2Int>();

        if (aoeCells == null || aoeCells.Count == 0)
            return blockedCells;

        // Quick check: any active LoE blockers at all?
        if (!LineOfEffectService.HasBlockers)
            return blockedCells;

        // Gather all "blocker-owned" cells (wall cells, sphere cells, etc.)
        // These are exempt from LoE filtering so the AoE can still damage them.
        HashSet<Vector2Int> blockerCells = LineOfEffectService.GetAllBlockerCells();

        // Check each AoE cell for line-of-effect from origin
        var cellsToCheck = new List<Vector2Int>(aoeCells);
        foreach (Vector2Int cell in cellsToCheck)
        {
            // Don't filter the origin cell itself
            if (cell == origin)
                continue;

            // Don't filter cells that belong to a blocker — AoE should be able
            // to affect the blocker itself (e.g., damage an intact wall cell)
            if (blockerCells.Contains(cell))
                continue;

            // Check if line of effect from origin to this cell is blocked
            if (LineOfEffectService.IsBlocked(origin, cell))
            {
                blockedCells.Add(cell);
            }
        }

        // Remove blocked cells from the AoE
        if (blockedCells.Count > 0)
        {
            aoeCells.ExceptWith(blockedCells);
            Debug.Log($"[AoE/LoE] Filtered {blockedCells.Count} cells blocked by line-of-effect");
        }

        return blockedCells;
    }

    /// <summary>
    /// <see cref="FilterTargetsByLineOfEffect(List{CharacterController}, GridIntersection, int, HashSet{Vector2Int})"/> for an
    /// area whose origin is a square (the walls and the one-square effects): the line runs from the square
    /// <paramref name="origin"/>, which itself is always reached.
    /// </summary>
    public static int FilterTargetsByLineOfEffect(
        List<CharacterController> targets, Vector2Int origin, HashSet<Vector2Int> aimedCells = null)
    {
        if (targets == null || targets.Count == 0 || !LineOfEffectService.HasBlockers)
            return 0;
        return RemoveTargetsNotReached(targets, aimedCells, LineOfEffectService.GetAllBlockerCells(), origin.ToString(),
            (target, square) => square == origin || !LineOfEffectService.IsBlocked(origin, square));
    }

    /// <summary>
    /// Removes from <paramref name="targets"/> (in place) every creature that no reached square of its space keeps in the
    /// area (PHB p.175-176: an area affects the creatures it has line of effect to from its origin, and a burst spares only
    /// those with total cover from it): a creature stays when one and the same square of its space is among
    /// <paramref name="aimedCells"/> (the area's squares before line of effect cut them; null: any square of its space) and
    /// is a blocker's own square or passes <paramref name="reaches"/>. So a Large creature half behind a wall is judged by
    /// its exposed half, not by its lower-left square (SPL-556). Returns the number removed.
    /// </summary>
    private static int RemoveTargetsNotReached(List<CharacterController> targets, HashSet<Vector2Int> aimedCells,
        HashSet<Vector2Int> blockerCells, string originLabel, System.Func<CharacterController, Vector2Int, bool> reaches)
    {
        int removedCount = 0;
        for (int i = targets.Count - 1; i >= 0; i--)
        {
            CharacterController target = targets[i];
            if (target == null)
                continue;
            bool reached = false;
            foreach (Vector2Int square in target.GetOccupiedSquares())
            {
                if (aimedCells != null && !aimedCells.Contains(square))
                    continue;
                if (blockerCells.Contains(square) || reaches(target, square))
                {
                    reached = true;
                    break;
                }
            }
            if (reached)
                continue;
            Debug.Log($"[AoE/LoE] Target {target.Stats?.CharacterName} at ({target.GridPosition.x},{target.GridPosition.y}) blocked by LoE from origin {originLabel}");
            targets.RemoveAt(i);
            removedCount++;
        }
        return removedCount;
    }

    /// <summary>
    /// True when line of effect from the intersection <paramref name="origin"/> to <paramref name="square"/> is blocked by a
    /// registered <see cref="ILineOfEffectBlocker"/> (PHB p.176: an area reaches what it has line of effect to from its
    /// origin, a burst's centre point or a cone's starting point). The blockers test square to square, so the line is traced
    /// from the square of the four around the origin that faces the target (<see cref="GridIntersection.SquareFacing"/>), the
    /// first square a straight line from the origin to it enters; when that square is a blocker's own square (the origin on
    /// a wall's face, the target beyond it), the line is blocked (batch 11 step 24).
    /// </summary>
    public static bool IsLineOfEffectBlocked(GridIntersection origin, Vector2Int square)
    {
        if (!LineOfEffectService.HasBlockers)
            return false;
        return IsLineOfEffectBlocked(origin, square, LineOfEffectService.GetAllBlockerCells());
    }

    /// <summary>
    /// <see cref="IsLineOfEffectBlocked(GridIntersection, Vector2Int, HashSet{Vector2Int})"/> from an origin at
    /// <paramref name="originFeet"/> to a point over <paramref name="square"/> at <paramref name="toFeet"/> (R16, batch 16
    /// step 5): a wall with a top that the line clears does not block it (LineOfEffectService.IsBlocked with heights). The
    /// square facing the target is tested here as the flat test does (the blockers skip the square a line starts in): when
    /// it is a blocker's square, the line is blocked unless it clears that blocker's top over it
    /// (LineOfEffectService.ClearsBlockersAt; a floor-to-ceiling wall is never cleared; batch 16 step 5 review).
    /// </summary>
    public static bool IsLineOfEffectBlockedAtHeights(GridIntersection origin, int originFeet, Vector2Int square, float toFeet,
        HashSet<Vector2Int> blockerCells)
    {
        Vector2Int from = origin.SquareFacing(square);
        if (from == square)
            return false;
        if (blockerCells != null && blockerCells.Contains(from))
        {
            // The line's lowest height over the facing square: from the origin's height to its height where it leaves the
            // square (at most a square's diagonal from the origin, which is on the square's corner).
            Vector2 d = new Vector2(square.x, square.y) - origin.GridPoint;
            float len = d.magnitude;
            float exitFeet = len > 1e-4f ? originFeet + (toFeet - originFeet) * Mathf.Min(1f, 1.41421356f / len) : toFeet;
            if (!LineOfEffectService.ClearsBlockersAt(from, Mathf.Min(originFeet, exitFeet)))
                return true;
        }
        return LineOfEffectService.IsBlocked(from, square, originFeet, toFeet);
    }

    /// <summary>
    /// <see cref="IsLineOfEffectBlocked(GridIntersection, Vector2Int)"/> with the blockers' own squares,
    /// <paramref name="blockerCells"/>, already gathered. When the square facing the target is itself a blocker's square
    /// (an origin on the face of a wall, the target beyond it), the line enters the blocker first and is blocked: the
    /// blockers test square to square and skip the squares a line starts and ends in, so the facing square must be tested
    /// here (batch 11 step 24 review; PHB p.175: a burst does not affect what has total cover from its origin).
    /// </summary>
    private static bool IsLineOfEffectBlocked(GridIntersection origin, Vector2Int square, HashSet<Vector2Int> blockerCells)
    {
        Vector2Int from = origin.SquareFacing(square);
        if (from == square)
            return false;
        if (blockerCells != null && blockerCells.Contains(from))
            return true;
        return LineOfEffectService.IsBlocked(from, square);
    }

    /// <summary>
    /// True when a caster whose space is <paramref name="casterSize"/> squares a side with its lower-left square at
    /// <paramref name="casterBase"/> has line of effect to the intersection <paramref name="origin"/> (PHB p.176: "You must
    /// have a clear line of effect to the point of origin of any spell you cast, such as the center of a fireball"): some
    /// square of its space reaches the square of the four around the origin that faces it unblocked, and that facing square
    /// is not a blocker's own square (an origin on the far face of a wall). An origin on the caster's own space always
    /// passes. The PC cursor (GameManager.TryBuildUiAreaAim), the cast core's Legality stage (every caster) and the AI's
    /// candidate aims (<see cref="GetCandidateAimsAt"/>) all test it (batch 11 step 24; delegated RAW reading 2026-10-14,
    /// RULES_COVERAGE 4.1).
    /// </summary>
    public static bool HasLineOfEffectToOrigin(Vector2Int casterBase, int casterSize, GridIntersection origin)
    {
        if (!LineOfEffectService.HasBlockers)
            return true;
        HashSet<Vector2Int> blockerCells = LineOfEffectService.GetAllBlockerCells();
        int s = Mathf.Max(1, casterSize);
        for (int x = casterBase.x; x < casterBase.x + s; x++)
        {
            for (int y = casterBase.y; y < casterBase.y + s; y++)
            {
                var square = new Vector2Int(x, y);
                Vector2Int facing = origin.SquareFacing(square);
                if (facing.x >= casterBase.x && facing.x < casterBase.x + s && facing.y >= casterBase.y && facing.y < casterBase.y + s)
                    return true; // the origin is on the caster's own space
                if (blockerCells.Contains(facing))
                    continue;
                if (!LineOfEffectService.IsBlocked(square, facing))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// True when a caster whose space is <paramref name="casterSize"/> squares a side with its lower-left square at
    /// <paramref name="casterBase"/> has line of effect to the space of <paramref name="spaceSize"/> squares a side whose
    /// lower-left square is <paramref name="spaceBase"/> (PHB p.176: a clear line of effect "to any space in which you
    /// wish to create an effect"): some square of that space, not a blocker's own square, is on the caster's space or
    /// reached unblocked from some square of it, as a creature target is reached at any part of its space. The summon
    /// placement test (GameManager.SummonPlacementRefusal; batch 11 step 27, delegated RAW reading 2026-10-14).
    /// </summary>
    public static bool HasLineOfEffectToSpace(Vector2Int casterBase, int casterSize, Vector2Int spaceBase, int spaceSize)
    {
        if (!LineOfEffectService.HasBlockers)
            return true;
        HashSet<Vector2Int> blockerCells = LineOfEffectService.GetAllBlockerCells();
        int s = Mathf.Max(1, casterSize);
        int t = Mathf.Max(1, spaceSize);
        for (int tx = spaceBase.x; tx < spaceBase.x + t; tx++)
        {
            for (int ty = spaceBase.y; ty < spaceBase.y + t; ty++)
            {
                var square = new Vector2Int(tx, ty);
                if (square.x >= casterBase.x && square.x < casterBase.x + s && square.y >= casterBase.y && square.y < casterBase.y + s)
                    return true;
                if (blockerCells.Contains(square))
                    continue;
                for (int x = casterBase.x; x < casterBase.x + s; x++)
                    for (int y = casterBase.y; y < casterBase.y + s; y++)
                        if (!LineOfEffectService.IsBlocked(new Vector2Int(x, y), square))
                            return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Removes from <paramref name="aoeCells"/> (in place) every square the area's point of origin
    /// <paramref name="origin"/> has no line of effect to (<see cref="IsLineOfEffectBlocked"/>), keeping the squares that
    /// belong to a blocker so the area can affect the blocker itself. Returns the removed squares.
    /// </summary>
    public static HashSet<Vector2Int> FilterCellsByLineOfEffect(HashSet<Vector2Int> aoeCells, GridIntersection origin)
    {
        HashSet<Vector2Int> blockedCells = RemoveCellsWithoutLineOfEffect(aoeCells, origin);
        if (blockedCells.Count > 0)
            Debug.Log($"[AoE/LoE] Filtered {blockedCells.Count} cells blocked by line-of-effect from {origin}");
        return blockedCells;
    }

    /// <summary><see cref="FilterCellsByLineOfEffect(HashSet{Vector2Int}, GridIntersection)"/> without the log line (the AI's candidate aims).</summary>
    internal static HashSet<Vector2Int> RemoveCellsWithoutLineOfEffect(HashSet<Vector2Int> aoeCells, GridIntersection origin)
    {
        var blockedCells = new HashSet<Vector2Int>();
        if (aoeCells == null || aoeCells.Count == 0 || !LineOfEffectService.HasBlockers)
            return blockedCells;

        HashSet<Vector2Int> blockerCells = LineOfEffectService.GetAllBlockerCells();
        foreach (Vector2Int cell in aoeCells)
        {
            if (blockerCells.Contains(cell))
                continue;
            if (IsLineOfEffectBlocked(origin, cell, blockerCells))
                blockedCells.Add(cell);
        }
        if (blockedCells.Count > 0)
            aoeCells.ExceptWith(blockedCells);
        return blockedCells;
    }

    /// <summary>
    /// Removes from <paramref name="targets"/> (in place) every creature the area does not reach from its point of origin
    /// <paramref name="origin"/> (<see cref="RemoveTargetsNotReached"/>; <see cref="IsLineOfEffectBlocked"/>, or
    /// <see cref="IsLineOfEffectBlockedAtHeights"/> to the middle of the creature's height when the origin or the creature is
    /// above the ground). <paramref name="aimedCells"/>: the area's squares before line of effect cut them. Returns the
    /// number removed.
    /// </summary>
    public static int FilterTargetsByLineOfEffect(List<CharacterController> targets, GridIntersection origin, int originFeet = 0,
        HashSet<Vector2Int> aimedCells = null)
    {
        if (targets == null || targets.Count == 0 || !LineOfEffectService.HasBlockers)
            return 0;

        HashSet<Vector2Int> blockerCells = LineOfEffectService.GetAllBlockerCells();
        return RemoveTargetsNotReached(targets, aimedCells, blockerCells, origin.ToString(), (target, square) =>
            originFeet == 0 && target.ElevationFeet == 0
                ? !IsLineOfEffectBlocked(origin, square, blockerCells)
                : !IsLineOfEffectBlockedAtHeights(origin, originFeet, square, target.ElevationFeet + VerticalGeometry.HeightFeet(target) * 0.5f, blockerCells));
    }
}
