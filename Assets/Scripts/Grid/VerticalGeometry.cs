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
/// the larger of H and V. RAW backs that count only for reach up to 10 ft (2 squares: the reach exception of PHB p.137,
/// Reach Weapons, and p.149, Big and Little Creatures); for reach of 3 or more squares it over-reaches vertically as the
/// grid's count does horizontally (GRID-008, to be fixed with batch 16 step 4's reach work). With V = 0 both are today's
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

    /// <summary>DR10: the larger of <paramref name="h"/> and <paramref name="v"/> plus half the smaller, rounded down (5-10-5).</summary>
    public static int Distance3D(int h, int v)
    {
        h = Mathf.Max(0, h);
        v = Mathf.Max(0, v);
        return Mathf.Max(h, v) + Mathf.Min(h, v) / 2;
    }

    /// <summary>
    /// The Chebyshev count in three dimensions (adjacency and melee reach): the larger of <paramref name="h"/> and
    /// <paramref name="v"/>. RAW-backed for reach up to 2 squares only; it over-reaches beyond (GRID-008).
    /// </summary>
    public static int Chebyshev3D(int h, int v) => Mathf.Max(Mathf.Max(0, h), Mathf.Max(0, v));

    /// <summary>The horizontal count <paramref name="h"/> combined with <paramref name="v"/> in the metric the caller asked for.</summary>
    public static int Combine(int h, int v, bool chebyshev) => v <= 0 ? h : (chebyshev ? Chebyshev3D(h, v) : Distance3D(h, v));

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
