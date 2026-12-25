using UnityEngine;

/// <summary>
/// Heights and distance in three dimensions (batch 16 step 3, docs/designs/mm_specials_batch16.md: delegated RAW
/// readings DR7 and DR10, recorded in docs/systems/RULES_COVERAGE.md 4.1; GRID-027). One actor-agnostic rule that every
/// creature-to-creature distance reads (<see cref="CharacterController.GetMinimumDistanceToTarget"/> and the private
/// distance behind <c>ThreatensWith</c>), for PCs and NPCs alike (docs/systems/PC_NPC_PARITY.md).
/// <list type="bullet">
/// <item>Delegated RAW reading DR7 (2026-12-02): a creature's elevation (<see cref="CharacterController.ElevationFeet"/>)
/// is the height in feet of the bottom of its space above the ground, in 5-ft steps; its space is a cube as tall as it is
/// wide (PHB p.149 Table 8-4: Fine 1/2 ft, Diminutive 1 ft, Tiny 2-1/2 ft, Small and Medium 5 ft, Large 10 ft, Huge 15
/// ft, Gargantuan 20 ft, Colossal 30 ft), so a Medium creature on the ground fills 0-5 ft and a Large one 0-10 ft.</item>
/// <item>Delegated RAW reading DR10 (2026-12-02): the PHB's diagonal rule (p.147) extended by analogy. H is today's
/// count between the nearest squares of the two spaces; V is 0 when the spaces overlap in height, else the gap in feet
/// divided by 5 (rounded down) plus 1, so spaces stacked one on another are adjacent; the distance is the larger of H and
/// V plus half the smaller, rounded down (the 5-10-5 rule again). The Chebyshev count (adjacency and melee reach) takes
/// the larger of H and V only up to 2 squares, the reach exception of PHB p.137 (Reach Weapons) and p.149 (Big and Little
/// Creatures) that RAW gives 10-ft reach alone; beyond 2 squares across a height it is the 5-10-5 count (batch 16 step 4,
/// <see cref="Combine"/>: GRID-008's vertical half). The horizontal count H itself still over-reaches on a diagonal for
/// reach of 3 or more squares (GRID-008, left for a step that may change play on the ground). With V = 0 both are today's
/// distance exactly, so a creature on the ground measures as before.</item>
/// <item>Long creatures (PHB p.149 Table 8-4's horse, bulette) are cubes too (DR7; the alternative, one size category
/// shorter, was weighed and rejected, RULES_COVERAGE 4.1).</item>
/// </list>
/// Pure: no dice, no state, no allocation.
/// </summary>
public static class VerticalGeometry
{
    /// <summary>Feet per square, horizontally and vertically (PHB p.147).</summary>
    public const int FeetPerSquare = 5;

    /// <summary>
    /// The height in feet of a creature's space of <paramref name="size"/>: as tall as it is wide (DR7; PHB p.149 Table 8-4).
    /// </summary>
    public static float SpaceHeightFeet(SizeCategory size)
    {
        switch (size)
        {
            case SizeCategory.Fine: return 0.5f;
            case SizeCategory.Diminutive: return 1f;
            case SizeCategory.Tiny: return 2.5f;
            case SizeCategory.Small: return 5f;
            case SizeCategory.Medium: return 5f;
            case SizeCategory.Large: return 10f;
            case SizeCategory.Huge: return 15f;
            case SizeCategory.Gargantuan: return 20f;
            case SizeCategory.Colossal: return 30f;
            default: return 5f;
        }
    }

    /// <summary>The height in feet of <paramref name="creature"/>'s space at its current size (a Medium space without stats).</summary>
    public static float HeightFeet(CharacterController creature)
        => creature != null && creature.Stats != null ? SpaceHeightFeet(creature.Stats.CurrentSizeCategory) : 5f;

    /// <summary>
    /// The height of <paramref name="creature"/>'s space in whole squares (at least 1): the squares its space reaches up
    /// through from the bottom of a square (a Tiny creature's 2-1/2 ft is one square, a Large one's 10 ft two).
    /// </summary>
    public static int HeightSquares(CharacterController creature)
        => Mathf.Max(1, Mathf.CeilToInt(HeightFeet(creature) / FeetPerSquare - 1e-4f));

    /// <summary>
    /// An elevation as the game stores it (DR7): never below the ground, in 5-ft steps (a value between two steps is
    /// rounded down to the lower one).
    /// </summary>
    public static int NormalizeElevationFeet(int feet)
    {
        if (feet <= 0)
            return 0;
        return feet / FeetPerSquare * FeetPerSquare;
    }

    /// <summary>
    /// DR10's vertical distance V in squares between a space whose bottom is at <paramref name="bottomA"/> feet and
    /// <paramref name="heightA"/> feet tall and another at <paramref name="bottomB"/>, <paramref name="heightB"/>: 0 when
    /// they overlap in height, else the gap in feet divided by 5, rounded down, plus 1.
    /// </summary>
    public static int VerticalGapSquares(float bottomA, float heightA, float bottomB, float heightB)
    {
        float topA = bottomA + Mathf.Max(0f, heightA);
        float topB = bottomB + Mathf.Max(0f, heightB);
        if (bottomA < topB && bottomB < topA)
            return 0;
        float gap = bottomA >= topB ? bottomA - topB : bottomB - topA;
        return Mathf.FloorToInt(gap / FeetPerSquare + 1e-4f) + 1;
    }

    /// <summary>DR10's V between the spaces of <paramref name="a"/> and <paramref name="b"/> (0 when either is missing).</summary>
    public static int VerticalGapSquares(CharacterController a, CharacterController b)
    {
        if (a == null || b == null)
            return 0;
        return VerticalGapSquares(a.ElevationFeet, HeightFeet(a), b.ElevationFeet, HeightFeet(b));
    }

    /// <summary>The height in feet of a Medium space (PHB p.149), the band a square on the ground is threatened in when no mover is named.</summary>
    public const float GroundBandHeightFeet = 5f;

    /// <summary>
    /// DR10's V between <paramref name="creature"/>'s space and a space <paramref name="heightFeet"/> tall whose bottom is at
    /// <paramref name="bottomFeet"/> (0 when the creature is missing).
    /// </summary>
    public static int VerticalGapToBandSquares(CharacterController creature, int bottomFeet, float heightFeet)
    {
        if (creature == null)
            return 0;
        return VerticalGapSquares(creature.ElevationFeet, HeightFeet(creature), bottomFeet, heightFeet);
    }

    /// <summary>
    /// The distance in squares between a space (<paramref name="squares"/>, its bottom at <paramref name="bottomFeet"/>,
    /// <paramref name="heightFeet"/> tall) and another (<paramref name="otherSquares"/>, <paramref name="otherBottomFeet"/>,
    /// <paramref name="otherHeightFeet"/>): the nearest squares' horizontal count (<see cref="SquareGridUtils.MinDistanceBetween"/>)
    /// with DR10's vertical term, in the caller's metric. The one space-to-space primitive (batch 16 step 4) for a creature
    /// at a position it does not hold and for a cell (an area origin, a point at a height): with both bottoms at 0 it is the
    /// horizontal count unchanged.
    /// </summary>
    public static int SpaceDistanceSquares(System.Collections.Generic.IList<Vector2Int> squares, int bottomFeet, float heightFeet,
        System.Collections.Generic.IList<Vector2Int> otherSquares, int otherBottomFeet, float otherHeightFeet, bool chebyshev)
    {
        int horizontal = SquareGridUtils.MinDistanceBetween(squares, otherSquares, chebyshev);
        if (horizontal == int.MaxValue)
            horizontal = 0;
        if (bottomFeet == 0 && otherBottomFeet == 0)
            return horizontal;
        return Combine(horizontal, VerticalGapSquares(bottomFeet, heightFeet, otherBottomFeet, otherHeightFeet), chebyshev);
    }

    /// <summary>
    /// The distance in squares from <paramref name="a"/>'s anchor square to <paramref name="b"/>'s, with DR10's vertical term
    /// between their spaces (batch 16 step 4). The primitive for the older rules sites that measure anchor to anchor (a
    /// counterspeller's range, a mass spell's 30 ft, the nearest enemy): on the ground it is
    /// <see cref="SquareGridUtils.GetDistance"/> (or the Chebyshev count) of the two anchors, unchanged. A site that should
    /// measure between the nearest squares of two spaces reads CharacterController.GetMinimumDistanceToTarget instead.
    /// </summary>
    public static int AnchorDistanceSquares(CharacterController a, CharacterController b, bool chebyshev = false)
    {
        if (TruthProbe.On) TruthProbe.ReadPlace(a, b);
        if (a == null || b == null)
            return int.MaxValue;
        int horizontal = chebyshev ? SquareGridUtils.GetChebyshevDistance(a.GridPosition, b.GridPosition) : SquareGridUtils.GetDistance(a.GridPosition, b.GridPosition);
        return CreatureDistanceSquares(a, b, horizontal, chebyshev);
    }

    /// <summary>
    /// The distance in squares from <paramref name="a"/>'s anchor square to <paramref name="cell"/> taken as a 5-ft cube whose
    /// bottom is at <paramref name="cellElevationFeet"/> (an object on the ground, an effect's square), with DR10's vertical
    /// term (batch 16 step 4); on the ground, the anchor's count unchanged.
    /// </summary>
    public static int AnchorToCellDistanceSquares(CharacterController a, Vector2Int cell, int cellElevationFeet = 0, bool chebyshev = false)
    {
        if (a == null)
            return int.MaxValue;
        return SpaceDistanceSquares(new[] { a.GridPosition }, a.ElevationFeet, HeightFeet(a), new[] { cell }, cellElevationFeet, FeetPerSquare, chebyshev);
    }

    /// <summary>The higher-ground bonus on melee attack rolls (PHB p.151, R14).</summary>
    public const int HigherGroundMeleeBonus = 1;

    /// <summary>
    /// Delegated RAW reading DR14 (batch 16 step 4, docs/systems/RULES_COVERAGE.md 4.1): <paramref name="attacker"/> is on
    /// higher ground against <paramref name="target"/> when the bottom of its space is above the bottom of the target's.
    /// The PHB gives +1 on melee attack rolls on higher ground (p.151) without defining it; a flier above its target is
    /// the case the game can measure (no terrain heights exist, F23). Two creatures on the ground: false.
    /// </summary>
    public static bool IsOnHigherGround(CharacterController attacker, CharacterController target)
        => attacker != null && target != null && attacker.ElevationFeet > target.ElevationFeet;

    /// <summary>
    /// The melee attack term of <see cref="IsOnHigherGround"/>: +1 (PHB p.151), else 0. Read by
    /// CharacterController.BuildAttackBonus (CMB-043) for every melee attack, PC and NPC alike.
    /// </summary>
    public static int MeleeHigherGroundBonus(CharacterController attacker, CharacterController target)
        => IsOnHigherGround(attacker, target) ? HigherGroundMeleeBonus : 0;

    /// <summary>DR10: the larger of <paramref name="h"/> and <paramref name="v"/> plus half the smaller, rounded down (5-10-5).</summary>
    public static int Distance3D(int h, int v)
    {
        h = Mathf.Max(0, h);
        v = Mathf.Max(0, v);
        return Mathf.Max(h, v) + Mathf.Min(h, v) / 2;
    }

    /// <summary>
    /// The plain Chebyshev count in three dimensions: the larger of <paramref name="h"/> and <paramref name="v"/>. RAW-backed
    /// for reach up to 2 squares only (PHB p.137, p.149); <see cref="Combine"/> uses it only there (GRID-008).
    /// </summary>
    public static int Chebyshev3D(int h, int v) => Mathf.Max(Mathf.Max(0, h), Mathf.Max(0, v));

    /// <summary>
    /// The horizontal count <paramref name="h"/> combined with <paramref name="v"/> in the metric the caller asked for. With
    /// <paramref name="chebyshev"/> (adjacency, melee reach and threat) across a height (V above 0) it is
    /// <see cref="Chebyshev3D"/> while that is at most 2 squares (the 10-ft reach exception, PHB p.137 Reach Weapons and
    /// p.149 Big and Little Creatures) and the 5-10-5 count (<see cref="Distance3D"/>) beyond, so a 15-ft reach does not
    /// reach H 3, V 3 (20 ft); batch 16 step 4, GRID-008's vertical half. With V = 0 it is <paramref name="h"/> unchanged.
    /// </summary>
    public static int Combine(int h, int v, bool chebyshev)
    {
        if (v <= 0)
            return h;
        if (!chebyshev)
            return Distance3D(h, v);
        int cheb = Chebyshev3D(h, v);
        return cheb <= 2 ? cheb : Distance3D(h, v);
    }

    /// <summary>
    /// The creature-to-creature distance in squares: <paramref name="horizontal"/> (the nearest squares of the two
    /// spaces, measured in the caller's metric) with DR10's vertical term added. Both on the ground, it is
    /// <paramref name="horizontal"/> unchanged.
    /// </summary>
    public static int CreatureDistanceSquares(CharacterController a, CharacterController b, int horizontal, bool chebyshev)
    {
        if (a == null || b == null || (a.ElevationFeet == 0 && b.ElevationFeet == 0))
            return horizontal;
        return Combine(horizontal, VerticalGapSquares(a, b), chebyshev);
    }
}
