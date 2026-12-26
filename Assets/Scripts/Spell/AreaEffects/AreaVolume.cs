using System.Collections.Generic;
using UnityEngine;

/// <summary>The three-dimensional shape of an area (<see cref="AreaVolume"/>; batch 16 step 5, DR11, DR12).</summary>
public enum AreaVolumeKind
{
    /// <summary>A burst, spread or emanation: a sphere around its point of origin (PHB p.175: a burst's default shape).</summary>
    Sphere,

    /// <summary>A circle with a height: a cylinder (PHB p.175), or a spread capped at a stated height (the fogs, "20 ft. high").</summary>
    Cylinder,

    /// <summary>A cube standing on its point of origin's level (Order's Wrath, Wall of Thorns, Persistent Image).</summary>
    Cube,

    /// <summary>A quarter circle in every direction around its axis (PHB p.175), level or tilted 45 degrees up or down.</summary>
    Cone,

    /// <summary>A line from its start through an aim point, in any direction (PHB p.175-176).</summary>
    Line,

    /// <summary>A surface effect (Grease, Entangle, Spike Stones, Soften Earth, Plant Growth): only a creature standing on the ground (DR12).</summary>
    Ground,

    /// <summary>The squares the caller gives, with a vertical band (a wall's height, a vertical bolt, a zone's height).</summary>
    Column
}

/// <summary>
/// An area in three dimensions (batch 16 step 5, docs/designs/mm_specials_batch16.md: delegated RAW readings DR11 and DR12,
/// R16; recorded in docs/systems/RULES_COVERAGE.md 4.1). The squares of an area stay a flat set (AoESystem); this adds the
/// height: whether a creature whose space is above or below the area's level meets it. One actor-agnostic rule, read by the
/// cast core's area filter, the PC's aim, the AI's aim search, the breath weapons and the persistent zones, for PCs and NPCs
/// alike (docs/systems/PC_NPC_PARITY.md).
/// <para>Each creature fills 5-ft. layers from its elevation up through its height (DR7: layer k is the band from 5k to 5k+5
/// ft.). A layer of a square, a 5-ft. cube, is in the area when the PHB p.175 count reaches its far edge, the count being
/// DR10's three-dimensional 5-10-5 count: the horizontal count from the point of origin to the square's far corner
/// (AoESystem.CountToFarCorner) and the vertical count from the origin's level to the layer's far face, combined by
/// <see cref="VerticalGeometry.Distance3D"/>. A creature is in the area when any layer of any square of its space is (PHB p.175:
/// "anything within that square").</para>
/// <list type="bullet">
/// <item>Sphere (burst, spread, emanation): the 3D count at most the radius. The layer that touches the origin's level has
/// a vertical count of 1, which adds nothing, so on the ground a sphere is the flat burst exactly.</item>
/// <item>Cylinder: the flat circle through a band of heights (far edges within). A true cylinder (SpellData.AreaIsCylinder:
/// Flame Strike, Ice Storm, Sleet Storm) has its point of origin at the centre of its top circle and shoots down from it
/// through its height, cut by the ground (PHB p.175), so it always reaches down from its top; its default top is its
/// height or the ceiling, whichever is lower (<see cref="DefaultCylinderTopFeet"/>), so in a room it fills floor to
/// ceiling. A spread capped at a height (the fogs, Black Tentacles) fills up from its point of origin.</item>
/// <item>Cube: the flat cube (AoESystem.GetCubeCells), from its base up through its side.</item>
/// <item>Cone: a quarter circle about its axis in every direction (PHB p.175, DMG p.29), so its half-angle is 45 degrees.
/// Level, it keeps the flat cone (AoESystem.IsSquareInCone) in the layers that touch its start's level and adds a layer
/// above or below when the layer's centre lies within 45 degrees of the axis (a 15-ft. cone along a grid line has its axis
/// through the middle of its single square's row, DMG p.307); tilted 45 degrees up or down (Tilt +1, -1),
/// a cube is in when its centre lies within 45 degrees of the axis. Both within the length by the 3D count.</item>
/// <item>Line: the line from its start (an intersection at the start's level) through the aim point; a square's layers
/// that the line passes through while it crosses or touches the square (AoESystem.AddTouchedSquares, PHB p.176; a level
/// line on a layer boundary touches both layers), within the length by the 3D count.</item>
/// <item>Ground: a creature standing on the ground (elevation 0 and not flying; DR12), a flier at elevation 0 included
/// in neither (it flies low, DR7).</item>
/// <item>Column: the caller's squares, from its base up through its height (no top when the height is 0).</item>
/// </list>
/// With every creature on the ground and every origin on the ground, level, the 3D test agrees with the flat squares
/// exactly (Tests.Magic.Area3DTests pins it), so play on the ground is unchanged. Pure: no dice, no state but the line's
/// cached trace.
/// </summary>
public sealed class AreaVolume
{
    private const float Cos45 = 0.70710678f;

    public AreaVolumeKind Kind { get; private set; }

    /// <summary>The point of origin: a sphere's or cylinder's centre, a cube's centre, a cone's or line's start.</summary>
    public GridIntersection Origin { get; private set; }

    /// <summary>
    /// The point of origin's level in feet (a 5-ft. step): a sphere's centre, a cone's or line's start; a true cylinder's
    /// top (<see cref="FromTop"/>); a capped spread's, cube's or column's base. Range is counted to it.
    /// </summary>
    public int OriginFeet { get; private set; }

    /// <summary>A true cylinder (PHB p.175): <see cref="OriginFeet"/> is its top and it fills down through <see cref="HeightFeet"/>.</summary>
    public bool FromTop { get; private set; }

    /// <summary>The bottom of a cylinder's or column's band of heights in feet (a true cylinder's top less its height, not below the ground).</summary>
    public int BandBottomFeet => FromTop ? Mathf.Max(0, OriginFeet - HeightFeet) : OriginFeet;

    /// <summary>The radius, side or length in squares.</summary>
    public int SizeSquares { get; private set; }

    /// <summary>A cylinder's or column's height in feet (0: a column with no top).</summary>
    public int HeightFeet { get; private set; }

    /// <summary>A cone's direction (an index into SquareGridUtils.Directions).</summary>
    public int DirIndex { get; private set; } = -1;

    /// <summary>A cone's tilt: 0 level, +1 up 45 degrees, -1 down 45 degrees.</summary>
    public int Tilt { get; private set; }

    /// <summary>The side a 15-ft. grid-line cone's single square lies on (AoESystem.ConeLeadSide); no other cone reads it.</summary>
    public int ConeLeadSide { get; private set; } = 1;

    /// <summary>A line's aim point in grid units (a square's centre is its coordinates).</summary>
    public Vector2 TowardGrid { get; private set; }

    /// <summary>A line's aim point's height in feet.</summary>
    public float AimFeet { get; private set; }

    /// <summary>The creature an area centred on it is centred on: always inside (decision D5 (3)).</summary>
    public CharacterController Centre { get; private set; }

    private Dictionary<Vector2Int, Vector2> _lineLayers;

    private AreaVolume() { }

    // ── Factories ──────────────────────────────────────────────────────────────────────────────────────────────

    public static AreaVolume Sphere(GridIntersection origin, int originFeet, int radiusSquares, CharacterController centre = null)
        => new AreaVolume { Kind = AreaVolumeKind.Sphere, Origin = origin, OriginFeet = Level(originFeet), SizeSquares = Mathf.Max(1, radiusSquares), Centre = centre };

    /// <summary>
    /// A cylinder of <paramref name="radiusSquares"/> and <paramref name="heightFeet"/> whose point of origin is at
    /// <paramref name="originFeet"/>: with <paramref name="fromTop"/> (a true cylinder, PHB p.175) the centre of its top
    /// circle (at least 5 ft.), the band reaching down from it; otherwise (a capped spread) its base, the band reaching up.
    /// </summary>
    public static AreaVolume Cylinder(GridIntersection origin, int originFeet, int radiusSquares, int heightFeet, CharacterController centre = null,
        bool fromTop = false)
        => new AreaVolume
        {
            Kind = AreaVolumeKind.Cylinder,
            Origin = origin,
            OriginFeet = fromTop ? Mathf.Max(VerticalGeometry.FeetPerSquare, Level(originFeet)) : Level(originFeet),
            SizeSquares = Mathf.Max(1, radiusSquares),
            HeightFeet = Mathf.Max(VerticalGeometry.FeetPerSquare, heightFeet),
            Centre = centre,
            FromTop = fromTop
        };

    public static AreaVolume Cube(GridIntersection centre, int baseFeet, int sideSquares)
        => new AreaVolume { Kind = AreaVolumeKind.Cube, Origin = centre, OriginFeet = Level(baseFeet), SizeSquares = Mathf.Max(1, sideSquares) };

    /// <summary>A cone (AoESystem.IsSquareInCone); <paramref name="leadSide"/> is AoESystem.ConeLeadSide of its source's space.</summary>
    public static AreaVolume Cone(GridIntersection start, int startFeet, int dirIndex, int lengthSquares, int tilt, int leadSide)
        => new AreaVolume { Kind = AreaVolumeKind.Cone, Origin = start, OriginFeet = Level(startFeet), DirIndex = dirIndex, SizeSquares = Mathf.Max(1, lengthSquares), Tilt = Mathf.Clamp(tilt, -1, 1), ConeLeadSide = leadSide };

    public static AreaVolume Line(GridIntersection start, int startFeet, Vector2 towardGrid, float aimFeet, int lengthSquares)
        => new AreaVolume { Kind = AreaVolumeKind.Line, Origin = start, OriginFeet = Level(startFeet), TowardGrid = towardGrid, AimFeet = Mathf.Max(0f, aimFeet), SizeSquares = Mathf.Max(1, lengthSquares) };

    public static AreaVolume GroundSurface() => new AreaVolume { Kind = AreaVolumeKind.Ground };

    public static AreaVolume Column(int baseFeet, int heightFeet)
        => new AreaVolume { Kind = AreaVolumeKind.Column, OriginFeet = Level(baseFeet), HeightFeet = Mathf.Max(0, heightFeet) };

    /// <summary>
    /// The volume of a placed or self-centred area of <paramref name="spell"/> (a burst or a cube; a one-square effect)
    /// whose point of origin is <paramref name="origin"/> at <paramref name="originFeet"/> (the ground by default; a
    /// creature-centred area at its centre's elevation, <paramref name="centre"/>): a surface effect (SpellData.AreaOnGround,
    /// DR12) is <see cref="AreaVolumeKind.Ground"/>, a burst with a height (SpellData.AreaHeightFeet: a cylinder or a capped
    /// spread) a cylinder, any other burst a sphere, a cube a cube, a one-square effect with a height a column (Call
    /// Lightning's vertical bolt). A true cylinder's <paramref name="originFeet"/> is its top, 0 giving its default top
    /// (<see cref="DefaultCylinderTopFeet"/>). Null for a one-square effect with no height and for a cone or line (their
    /// aim builds them).
    /// </summary>
    public static AreaVolume ForPlacedSpell(SpellData spell, GridIntersection origin, int originFeet, CharacterController centre = null)
    {
        if (spell == null)
            return null;
        if (spell.AreaOnGround)
            return GroundSurface();
        if (AoESystem.IsSingleSquarePlacement(spell))
            return spell.AreaHeightFeet > 0 ? Column(originFeet, spell.AreaHeightFeet) : null;
        if (spell.AoEShapeType == AoEShape.Cube)
            return Cube(origin, originFeet, spell.AoESizeSquares);
        if (spell.AoEShapeType == AoEShape.Burst)
        {
            if (spell.AreaHeightFeet <= 0)
                return Sphere(origin, originFeet, spell.AoESizeSquares, centre);
            if (spell.AreaIsCylinder)
                return Cylinder(origin, originFeet > 0 ? originFeet : DefaultCylinderTopFeet(spell.AreaHeightFeet),
                    spell.AoESizeSquares, spell.AreaHeightFeet, centre, fromTop: true);
            return Cylinder(origin, originFeet, spell.AoESizeSquares, spell.AreaHeightFeet, centre);
        }
        return null;
    }

    /// <summary>
    /// A true cylinder's default top (batch 16 step 5 review; delegated RAW reading, RULES_COVERAGE 4.1): its height, or the
    /// ceiling when that is lower (SquareGrid.CeilingFeet; 0: no ceiling), so with no height chosen it fills from the
    /// ground up to the lower of the two.
    /// </summary>
    public static int DefaultCylinderTopFeet(int heightFeet)
    {
        int ceiling = CurrentCeilingFeet();
        int h = Mathf.Max(VerticalGeometry.FeetPerSquare, heightFeet);
        return ceiling > 0 ? Mathf.Max(VerticalGeometry.FeetPerSquare, Mathf.Min(h, ceiling)) : h;
    }

    /// <summary>True for a true cylinder spell (SpellData.AreaIsCylinder with a height): its aimed height is its top.</summary>
    public static bool IsTrueCylinder(SpellData spell)
        => spell != null && spell.AreaIsCylinder && spell.AreaHeightFeet > 0 && spell.AoEShapeType == AoEShape.Burst;

    /// <summary>
    /// The height in feet of the point of origin a placed area's range and the ceiling are counted to (PHB p.175, DR10): a
    /// sphere's, cube's or capped spread's origin, a true cylinder's top; 0 for any other volume (a cone or line starts at
    /// the caster; a surface effect or column is placed on the ground).
    /// </summary>
    public static int PointOfOriginFeet(AreaVolume volume)
        => volume != null && (volume.Kind == AreaVolumeKind.Sphere || volume.Kind == AreaVolumeKind.Cylinder || volume.Kind == AreaVolumeKind.Cube)
            ? volume.OriginFeet
            : 0;

    /// <summary>
    /// The top of a true cylinder of <paramref name="spell"/> aimed at <paramref name="origin"/> with no height chosen (the
    /// AI's level aims, the PC's default aim, a builder that gives no volume): its default top
    /// (<see cref="DefaultCylinderTopFeet"/>) when that point is within <paramref name="rangeSquares"/> of the caster's space
    /// counted in three dimensions (AoESystem.IsOriginWithinRange), else the highest lower top that is, down to 5 ft. (every
    /// top reaches the ground). False when no top is in range; a range of 0 or less is not counted (the default top). A
    /// caster on the ground has its 5-ft. top at the flat count, so the default aim is in range exactly when the flat aim
    /// is (batch 16 step 5 review; delegated RAW reading, RULES_COVERAGE 4.1).
    /// </summary>
    public static bool TryDefaultCylinderTop(SpellData spell, CharacterController caster, Vector2Int casterBase, int casterSize,
        GridIntersection origin, int rangeSquares, out int topFeet)
    {
        int highest = DefaultCylinderTopFeet(spell != null ? spell.AreaHeightFeet : 0);
        topFeet = highest;
        if (rangeSquares <= 0)
            return true;
        for (int t = highest; t >= VerticalGeometry.FeetPerSquare; t -= VerticalGeometry.FeetPerSquare)
        {
            if (AoESystem.IsOriginWithinRange(casterBase, casterSize, caster, origin, t, rangeSquares))
            {
                topFeet = t;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The height of a placed area's point of origin for an aim that picks none: the ground, or a true cylinder's top by
    /// <see cref="TryDefaultCylinderTop"/>. The height the AI's level aims, the PC's default aim and the cast core's default
    /// volume count range to.
    /// </summary>
    public static int DefaultPlacedPointFeet(SpellData spell, CharacterController caster, Vector2Int casterBase, int casterSize,
        GridIntersection origin, int rangeSquares)
    {
        if (!IsTrueCylinder(spell))
            return 0;
        TryDefaultCylinderTop(spell, caster, casterBase, casterSize, origin, rangeSquares, out int top);
        return top;
    }

    /// <summary>
    /// The volume a cast of <paramref name="spell"/> by <paramref name="caster"/> over <paramref name="cells"/> gets when its
    /// builder gave none (the cast core's Legality stage, batch 16 step 5): a surface effect the ground (DR12); an area
    /// centred on the caster (a burst with no placement range, <paramref name="centredOnCaster"/>) a sphere or cylinder at
    /// the caster's elevation with the caster inside; a placed burst, cube or one-square effect at its origin on the ground
    /// (<see cref="ForPlacedSpell"/>), a true cylinder with its top by <see cref="TryDefaultCylinderTop"/> within
    /// <paramref name="rangeSquares"/>; a cone or line level at the caster's elevation, its direction the one from its start
    /// to the middle of its squares. Null when nothing is known (no origin for a shape that needs one; a wall).
    /// </summary>
    public static AreaVolume DefaultForCast(SpellData spell, CharacterController caster, GridIntersection? origin,
        HashSet<Vector2Int> cells, bool centredOnCaster, int rangeSquares = 0)
    {
        if (spell == null)
            return null;
        if (spell.AreaOnGround || spell.SpellId == DND35e.Identifiers.SpellNames.GREASE)
            return GroundSurface();
        int casterFeet = caster != null ? caster.ElevationFeet : 0;
        AreaVolume wall = ForWallSpell(spell.SpellId, CurrentCeilingFeet());
        if (wall != null)
            return wall;
        if (AoESystem.IsSingleSquarePlacement(spell))
            return ForPlacedSpell(spell, default, 0);
        if (!origin.HasValue)
            return null;
        if (centredOnCaster && spell.AoEShapeType == AoEShape.Burst)
            return ForPlacedSpell(spell, origin.Value, casterFeet, caster);
        if (AoESystem.IsPlacedShape(spell.AoEShapeType))
            return ForPlacedSpell(spell, origin.Value, caster != null
                ? DefaultPlacedPointFeet(spell, caster, caster.GridPosition, caster.GetCurrentSpaceSquares(), origin.Value, rangeSquares)
                : 0);
        if (spell.AoEShapeType != AoEShape.Cone && spell.AoEShapeType != AoEShape.Line)
            return null;
        if (cells == null || cells.Count == 0)
            return null;
        float sx = 0f, sy = 0f;
        foreach (Vector2Int c in cells)
        {
            sx += c.x;
            sy += c.y;
        }
        var middle = new Vector2(sx / cells.Count, sy / cells.Count);
        Vector2 v = middle - origin.Value.GridPoint;
        if (v.sqrMagnitude < 1e-6f)
            return null;
        if (spell.AoEShapeType == AoEShape.Cone)
        {
            int dir = AoESystem.GetClosestDirectionIndex(v);
            int lead = caster != null ? AoESystem.ConeLeadSide(origin.Value, dir, caster.GridPosition, caster.GetCurrentSpaceSquares()) : 1;
            return Cone(origin.Value, casterFeet, dir, spell.AoESizeSquares, 0, lead);
        }
        return Line(origin.Value, casterFeet, middle, casterFeet, spell.AoESizeSquares);
    }

    /// <summary>
    /// A wall's extent in height (R16, batch 16 step 5; delegated RAW readings, docs/systems/RULES_COVERAGE.md 4.1): Wall of
    /// Fire its 20 ft. from the ground (PHB p.298, either form); Wall of Ice and Wall of Force from the ground to the
    /// ceiling, <paramref name="ceilingFeet"/> (the game places no wall above the ground and no wall shorter than the room;
    /// 0: no top); Wind Wall its stated height, given by its zone. Null for any other spell.
    /// </summary>
    public static AreaVolume ForWallSpell(string spellId, int ceilingFeet)
    {
        switch (spellId ?? string.Empty)
        {
            case DND35e.Identifiers.SpellNames.WALL_OF_FIRE:
                return Column(0, 20);
            case DND35e.Identifiers.SpellNames.WALL_OF_ICE:
            case DND35e.Identifiers.SpellNames.WALL_OF_FORCE:
                return Column(0, Mathf.Max(0, ceilingFeet));
            default:
                return null;
        }
    }

    /// <summary>The ceiling of the current grid in feet (SquareGrid.CeilingFeet; the dungeon default with no grid).</summary>
    public static int CurrentCeilingFeet()
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.Grid != null ? gm.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
    }

    private static int Level(int feet) => VerticalGeometry.NormalizeElevationFeet(feet);

    // ── Membership ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// True for a volume whose layer on the ground is its flat squares exactly (its origin, base or start on the ground and,
    /// for a cone or line, level): a creature on the ground whose square is among the area's squares is in it.
    /// </summary>
    public bool IsLevelOnGround
        => Kind != AreaVolumeKind.Ground && (Kind == AreaVolumeKind.Cylinder ? BandBottomFeet : OriginFeet) == 0 && Tilt == 0
           && (Kind != AreaVolumeKind.Line || Mathf.Abs(AimFeet) < 1e-4f);

    /// <summary>Whether <paramref name="creature"/> stands on the ground: at elevation 0 and not flying (DR12; a flier at 0 flies low, DR7).</summary>
    public static bool StandsOnGround(CharacterController creature)
        => creature != null && creature.ElevationFeet == 0 && !AerialMovementRules.IsFlying(creature);

    /// <summary>
    /// Whether the space of <paramref name="creature"/> meets the area: some layer of a square of its space that is among
    /// <paramref name="cells"/> (the area's squares after line of effect; null: every square of its space) is in the volume.
    /// The creature an area is centred on is always in it; a surface effect takes only a creature standing on the ground.
    /// </summary>
    public bool MeetsSpace(CharacterController creature, HashSet<Vector2Int> cells)
    {
        if (creature == null)
            return false;
        if (Kind == AreaVolumeKind.Ground)
            return StandsOnGround(creature) && (cells == null || AoESystem.IsCreatureInCells(cells, creature));
        if (Centre != null && creature == Centre)
            return true;
        // On the ground the volume's ground layer is its flat squares (the class notes), so the caller's squares decide.
        if (cells != null && creature.ElevationFeet == 0 && IsLevelOnGround)
            return AoESystem.IsCreatureInCells(cells, creature);
        int bottom = creature.ElevationFeet / VerticalGeometry.FeetPerSquare;
        int layers = VerticalGeometry.HeightSquares(creature);
        foreach (Vector2Int square in creature.GetOccupiedSquares())
        {
            if (cells != null && !cells.Contains(square))
                continue;
            for (int k = bottom; k < bottom + layers; k++)
                if (ContainsLayer(square, k))
                    return true;
        }
        return false;
    }

    /// <summary>
    /// Whether a space from <paramref name="bottomFeet"/> up through <paramref name="heightFeet"/> over
    /// <paramref name="square"/> meets the volume: a layer of it is in the volume (a surface effect: the space's bottom on
    /// the ground; a space on the ground under a volume level on the ground: always, as its flat squares decide).
    /// </summary>
    public bool MeetsBandAt(Vector2Int square, int bottomFeet, float heightFeet)
    {
        if (Kind == AreaVolumeKind.Ground)
            return bottomFeet == 0;
        if (bottomFeet == 0 && IsLevelOnGround)
            return true;
        int bottom = Mathf.Max(0, bottomFeet) / VerticalGeometry.FeetPerSquare;
        int layers = Mathf.Max(1, Mathf.CeilToInt(heightFeet / VerticalGeometry.FeetPerSquare - 1e-4f));
        for (int k = bottom; k < bottom + layers; k++)
            if (ContainsLayer(square, k))
                return true;
        return false;
    }

    /// <summary>
    /// Whether the 5-ft. cube of <paramref name="square"/> at layer <paramref name="layer"/> (from 5 * layer to 5 * layer + 5
    /// ft.) is in the volume (the class notes). A surface effect holds the ground layer of any square; a column any square.
    /// </summary>
    public bool ContainsLayer(Vector2Int square, int layer)
    {
        if (layer < 0)
            return false;
        switch (Kind)
        {
            case AreaVolumeKind.Ground:
                return layer == 0;
            case AreaVolumeKind.Column:
                return InBand(layer);
            case AreaVolumeKind.Sphere:
                return VerticalGeometry.Distance3D(AoESystem.CountToFarCorner(Origin, square), FarLayerCount(layer)) <= SizeSquares;
            case AreaVolumeKind.Cylinder:
                return AoESystem.CountToFarCorner(Origin, square) <= SizeSquares && InBand(layer);
            case AreaVolumeKind.Cube:
            {
                int lowX = Origin.X - SizeSquares / 2, lowY = Origin.Y - SizeSquares / 2;
                int baseLayer = OriginFeet / VerticalGeometry.FeetPerSquare;
                return square.x >= lowX && square.x < lowX + SizeSquares && square.y >= lowY && square.y < lowY + SizeSquares
                       && layer >= baseLayer && layer < baseLayer + SizeSquares;
            }
            case AreaVolumeKind.Cone:
                return ConeContains(square, layer);
            case AreaVolumeKind.Line:
                return LineContains(square, layer);
            default:
                return false;
        }
    }

    /// <summary>The layer of the origin's level, in squares.</summary>
    private int OriginLayer => OriginFeet / VerticalGeometry.FeetPerSquare;

    /// <summary>
    /// The vertical count from the origin's level to the far face of layer <paramref name="layer"/> (PHB p.175's far edge,
    /// upward or downward): 1 for a layer that touches the origin's level.
    /// </summary>
    public int FarLayerCount(int layer)
    {
        int z = OriginLayer;
        return layer >= z ? layer + 1 - z : z - layer;
    }

    private bool InBand(int layer)
    {
        int bottom = BandBottomFeet;
        if (layer * VerticalGeometry.FeetPerSquare < bottom)
            return false;
        if (HeightFeet <= 0)
            return true;
        int top = FromTop ? OriginFeet : OriginFeet + HeightFeet;
        return (layer + 1) * VerticalGeometry.FeetPerSquare <= top;
    }

    private bool ConeContains(Vector2Int square, int layer)
    {
        if (DirIndex < 0 || DirIndex >= SquareGridUtils.Directions.Length)
            return false;
        int length = SizeSquares;
        int count = AoESystem.CountToFarCorner(Origin, square);
        Vector2Int d = SquareGridUtils.Directions[DirIndex];
        Vector2 axis2 = new Vector2(d.x, d.y).normalized;
        Vector2 h = new Vector2(square.x, square.y) - Origin.GridPoint;
        float zc = layer + 0.5f - OriginLayer;
        if (Tilt == 0)
        {
            if (!AoESystem.IsSquareInCone(Origin, DirIndex, length, ConeLeadSide, square))
                return false;
            int z = OriginLayer;
            int u = layer >= z ? layer - z : z - 1 - layer;
            if (u == 0)
                return true; // the layers that touch the start's level: the flat cone
            if (AoESystem.IsShortGridLineCone(DirIndex, length))
            {
                // The template (DMG p.307) holds squares the count would leave out, and its axis runs through the middle of
                // its single square's row.
                count = Mathf.Min(count, length);
                float half = ConeLeadSide >= 0 ? 0.5f : -0.5f;
                h -= d.x != 0 ? new Vector2(0f, half) : new Vector2(half, 0f);
            }
            return VerticalGeometry.Distance3D(count, FarLayerCount(layer)) <= length
                   && WithinHalfAngle(h, zc, new Vector3(axis2.x, axis2.y, 0f));
        }
        return VerticalGeometry.Distance3D(count, FarLayerCount(layer)) <= length
               && WithinHalfAngle(h, zc, new Vector3(axis2.x * Cos45, axis2.y * Cos45, Tilt * Cos45));
    }

    private static bool WithinHalfAngle(Vector2 h, float zc, Vector3 axis)
    {
        var v = new Vector3(h.x, h.y, zc);
        float dot = Vector3.Dot(v, axis);
        if (dot <= 0f)
            return false;
        return dot >= v.magnitude * Cos45 - 1e-4f;
    }

    private bool LineContains(Vector2Int square, int layer)
    {
        Dictionary<Vector2Int, Vector2> layers = LineLayers();
        if (!layers.TryGetValue(square, out Vector2 range))
            return false;
        if (VerticalGeometry.Distance3D(AoESystem.CountToFarCorner(Origin, square), FarLayerCount(layer)) > SizeSquares)
            return false;
        // The heights (in layers) the line has while it crosses the square, closed: a level line on a layer boundary
        // touches both layers.
        return range.x <= layer + 1 + 1e-4f && range.y >= layer - 1e-4f;
    }

    /// <summary>
    /// The squares a line crosses or touches, each with the lowest and highest height (in layers) the line has while it does
    /// (a square it meets only at an intersection: the height there). The line is traced through the grid along its
    /// horizontal direction as AoESystem.GetLineCells traces a level line (far enough that the count, not the trace, ends it), its height rising or falling with the
    /// distance. A vertical line meets only its starting intersection, so it has no squares.
    /// </summary>
    private Dictionary<Vector2Int, Vector2> LineLayers()
    {
        if (_lineLayers != null)
            return _lineLayers;
        _lineLayers = new Dictionary<Vector2Int, Vector2>();
        Vector2 s = Origin.GridPoint;
        Vector2 dh = TowardGrid - s;
        float hl = dh.magnitude;
        if (hl < 1e-6f)
            return _lineLayers;
        float sz = OriginFeet / (float)VerticalGeometry.FeetPerSquare;
        float tz = AimFeet / VerticalGeometry.FeetPerSquare;
        float slope = (tz - sz) / hl;
        float hmax = (SizeSquares + 2f) / Mathf.Sqrt(1f + slope * slope);
        Vector2 end = s + dh / hl * hmax;
        List<AoESystem.LineSegment> segments = AoESystem.TraceLineSegments(s, end);
        AoESystem.AddTouchedSquares(segments, s, end);
        foreach (var seg in segments)
        {
            float z0 = sz + slope * hmax * seg.t0;
            float z1 = sz + slope * hmax * seg.t1;
            float lo = Mathf.Min(z0, z1), hi = Mathf.Max(z0, z1);
            if (_lineLayers.TryGetValue(seg.cell, out Vector2 had))
                _lineLayers[seg.cell] = new Vector2(Mathf.Min(had.x, lo), Mathf.Max(had.y, hi));
            else
                _lineLayers[seg.cell] = new Vector2(lo, hi);
        }
        return _lineLayers;
    }

    // ── Footprints ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The squares over which some layer from the ground up to <paramref name="topLayer"/> is in the volume: the area's flat
    /// squares for a tilted cone or a line that rises or falls (their footprint is not the level one). Squares off the grid
    /// are left out (a null grid keeps them all). A level cone and a level line give their flat squares (AoESystem.GetConeCells,
    /// GetLineCells); a sphere, cylinder or cube at any height the flat burst, circle or cube (the layer that touches its
    /// level is the flat shape).
    /// </summary>
    public HashSet<Vector2Int> Footprint(SquareGrid grid, int topLayer)
    {
        var cells = new HashSet<Vector2Int>();
        switch (Kind)
        {
            case AreaVolumeKind.Sphere:
            case AreaVolumeKind.Cylinder:
                return AoESystem.GetBurstCells(Origin, SizeSquares, grid);
            case AreaVolumeKind.Cube:
                return AoESystem.GetCubeCells(Origin, SizeSquares, grid);
            case AreaVolumeKind.Cone:
                if (Tilt == 0)
                    return AoESystem.GetConeCells(Origin, DirIndex, SizeSquares, ConeLeadSide, grid);
                break;
            case AreaVolumeKind.Line:
                if (Mathf.Abs(AimFeet - OriginFeet) < 1e-4f)
                    return AoESystem.GetLineCells(Origin, TowardGrid, SizeSquares, grid);
                break;
            default:
                return cells;
        }
        int r = SizeSquares;
        int top = Mathf.Max(0, topLayer);
        for (int x = Origin.X - r; x <= Origin.X + r - 1; x++)
        {
            for (int y = Origin.Y - r; y <= Origin.Y + r - 1; y++)
            {
                var pos = new Vector2Int(x, y);
                if (grid != null && grid.GetCell(pos) == null)
                    continue;
                for (int k = 0; k <= top; k++)
                {
                    if (ContainsLayer(pos, k))
                    {
                        cells.Add(pos);
                        break;
                    }
                }
            }
        }
        return cells;
    }

    /// <summary>The height in feet a line aimed at <paramref name="target"/> from <paramref name="startFeet"/> passes through it: level when the target's bottom is at the start's level, else the middle of the target's lowest 5 ft.</summary>
    public static float LineAimFeetAt(CharacterController target, int startFeet)
        => target == null ? startFeet : LineAimFeetAt(CreatureLineOfEffect.Space.Of(target), startFeet);

    /// <summary><see cref="LineAimFeetAt(CharacterController, int)"/> for the space a creature is taken to fill (batch 17 step 21).</summary>
    public static float LineAimFeetAt(CreatureLineOfEffect.Space target, int startFeet)
        => target.BottomFeet == startFeet ? startFeet : target.BottomFeet + Mathf.Min(target.HeightFeet, VerticalGeometry.FeetPerSquare) * 0.5f;

    /// <summary>A cone's tilt toward a creature whose bottom is at <paramref name="targetFeet"/> from <paramref name="startFeet"/>: up, level or down.</summary>
    public static int ConeTiltToward(int targetFeet, int startFeet)
        => targetFeet > startFeet ? 1 : (targetFeet < startFeet ? -1 : 0);

    public override string ToString()
    {
        switch (Kind)
        {
            case AreaVolumeKind.Ground: return "ground";
            case AreaVolumeKind.Column: return "column " + OriginFeet + "-" + (HeightFeet > 0 ? (OriginFeet + HeightFeet).ToString() : "top") + " ft";
            case AreaVolumeKind.Cone: return "cone from " + Origin + " at " + OriginFeet + " ft, tilt " + Tilt;
            case AreaVolumeKind.Line: return "line from " + Origin + " at " + OriginFeet + " ft to " + AimFeet.ToString("0.#") + " ft";
            case AreaVolumeKind.Cylinder: return "cylinder at " + Origin + ", " + BandBottomFeet + "-" + (FromTop ? OriginFeet : OriginFeet + HeightFeet) + " ft";
            default: return Kind.ToString().ToLowerInvariant() + " at " + Origin + ", " + OriginFeet + " ft";
        }
    }
}
