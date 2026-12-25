using UnityEngine;

/// <summary>
/// What entering one square costs a mover (<see cref="MoveCost.Into"/>), counted in thirds of a square of movement, so that
/// Blind-Fight's three quarters of the speed comes out whole.
/// </summary>
public readonly struct SquareCost
{
    /// <summary>An unhampered square: 3 thirds.</summary>
    public const int Unhampered = 3;

    /// <summary>The cost of an orthogonal step into the square, in thirds of a square.</summary>
    public readonly int Thirds;

    /// <summary>The square costs the same from any side (Solid Fog: 5 ft. of progress, a diagonal too).</summary>
    public readonly bool Flat;

    public SquareCost(int thirds, bool flat = false)
    {
        Thirds = thirds;
        Flat = flat;
    }

    public static SquareCost Of(bool difficultTerrain) => new SquareCost(difficultTerrain ? 2 * Unhampered : Unhampered);

    public bool Hampered => Thirds > Unhampered || Flat;
}

/// <summary>The running count of a move: its cost so far and its diagonals, of which every second one costs double (PHB p.147).</summary>
public struct MoveCount
{
    public int Diagonals;
    public int Thirds;

    /// <summary>The whole squares of movement spent, a part of one counted as one.</summary>
    public int Squares => (Thirds + SquareCost.Unhampered - 1) / SquareCost.Unhampered;

    /// <summary>
    /// Counts the step from <paramref name="from"/> to <paramref name="to"/>: an open square costs 1, a diagonal 1 and 2 in turn;
    /// a hampered diagonal costs one and a half times the square, as 3 in difficult terrain (PHB p.148), and still counts as a
    /// diagonal (delegated RAW reading 2026-10-29, docs/systems/RULES_COVERAGE.md 4.1).
    /// </summary>
    public void Add(Vector2Int from, Vector2Int to, SquareCost cost)
    {
        if (!SquareGridUtils.IsDiagonalStep(from, to))
        {
            Thirds += cost.Thirds;
            return;
        }
        Diagonals++;
        if (cost.Flat)
            Thirds += cost.Thirds;
        else if (cost.Hampered)
            Thirds += cost.Thirds * 3 / 2;
        else
            Thirds += Diagonals % 2 == 0 ? 2 * SquareCost.Unhampered : SquareCost.Unhampered;
    }
}

/// <summary>
/// The one price of a square for a mover, PC and NPC alike (batch 17 step 4b, reading R6; PHB p.148, p.163 Table 9-4). The
/// path search, the path cost, the flight plan and the step-by-step walk all ask it.
/// <list type="bullet">
/// <item>Difficult terrain doubles the cost, and so does poor visibility (fog, or darkness the mover cannot see through, or
/// both, once; neither for a creature with blindsight, MM p.306), and the two multiply. Blind-Fight halves the speed lost to it, so such a square costs four thirds (three
/// quarters of the speed, PHB p.89).</item>
/// <item>Solid Fog lets a creature progress 5 ft. however fast it is (PHB p.281), in place of the doubling (DR33): each of its
/// squares takes a whole move at the mover's speed, a diagonal one too.</item>
/// <item>A creature that is blinded already pays for not seeing with its speed, so fog and darkness cost it nothing more
/// (Solid Fog does).</item>
/// <item>Sleet Storm's half speed (PHB p.280) is the ice's: a walker pays double there, and its sleet costs nothing on top
/// (DR33). So Blind-Fight does not ease it, and a blinded walker pays it besides its halved speed, as it does on any
/// difficult terrain (PHB p.304), and a walker in the dark besides its doubled squares. A flier is over the ice and pays for
/// the sleet as for fog.</item>
/// </list>
/// Delegated RAW readings 2026-12-24 (docs/systems/RULES_COVERAGE.md 4.1): the square entered sets the price, and Solid Fog's
/// is a whole move.
/// </summary>
public static class MoveCost
{
    /// <summary>
    /// What it costs <paramref name="mover"/> to enter <paramref name="square"/> (the lower-left square of its space) with its
    /// feet at <paramref name="bottomFeet"/> (null: its own height). A null mover (an object) pays for difficult terrain only.
    /// </summary>
    public static SquareCost Into(CharacterController mover, Vector2Int square, int? bottomFeet = null)
        => With(SquareGridUtils.IsDifficultTerrainForMovement(mover, square), mover, square, bottomFeet);

    /// <summary><see cref="Into"/> on open ground: what the air there costs a flier that climbs or dives into it.</summary>
    public static SquareCost OfAir(CharacterController mover, Vector2Int square, int bottomFeet)
        => With(false, mover, square, bottomFeet);

    private static SquareCost With(bool difficultTerrain, CharacterController mover, Vector2Int square, int? bottomFeet)
    {
        int terrain = difficultTerrain ? 2 : 1;
        FogHindrance fog = MovementTerrain.FogAt(mover, square, bottomFeet, out _);
        // A creature that sleet hampers is in poor visibility, so without any there is no ice to ask for.
        bool ice = fog != FogHindrance.None && MovementTerrain.WalksOnSleetIce(mover, square, bottomFeet);
        switch (fog)
        {
            case FogHindrance.SolidFog:
                // Ice is difficult terrain too (PHB p.163 Table 9-4), the same condition counted once.
                return new SquareCost(SquareCost.Unhampered * SolidFogSquares(mover) * (ice ? 2 : terrain), flat: true);
            case FogHindrance.PoorVisibility when ice:
                return new SquareCost(2 * terrain * (MovementTerrain.IsSlowedByDarknessAt(mover, square, bottomFeet) ? UnseenThirds(mover) : SquareCost.Unhampered));
            case FogHindrance.PoorVisibility:
                return new SquareCost(UnseenThirds(mover) * terrain);
            default:
                return new SquareCost(SquareCost.Unhampered * terrain);
        }
    }

    /// <summary>The thirds of an open square that <paramref name="mover"/> cannot see its way over (the class summary).</summary>
    private static int UnseenThirds(CharacterController mover)
        => SightRules.IsBlind(mover) ? SquareCost.Unhampered : FeatManager.HasBlindFight(mover.Stats) ? 4 : 6;

    /// <summary>The squares of movement that 5 ft. of Solid Fog take: all that one move at <paramref name="mover"/>'s speed has.</summary>
    public static int SolidFogSquares(CharacterController mover)
        => mover != null && mover.Stats != null ? Mathf.Max(1, mover.Stats.MoveRange) : 1;
}
