using UnityEngine;

/// <summary>
/// The range rule of ranged attacks on a square grid (PHB p.114, p.134; CMB-298, combat basics step 2). An attack from
/// less than one range increment away takes no range penalty; each FULL range increment of distance gives a cumulative
/// -2, so the penalty is -2 x floor(distance / increment): a shortbow (60 ft) is unpenalized out to 59 ft, takes -2 at
/// exactly 60 ft and -6 at 200 ft (at least three increments but not four). Maximum range per D&amp;D 3.5:
///   - Projectile weapons (bows, crossbows, slings): 10 x range increment
///   - Thrown weapons (daggers, javelins, darts, shortspears, tridents): 5 x range increment
/// A target at exactly the maximum is in range, at -10 (thrown) or -20 (projectile). Every reader goes through this one
/// rule: the weapon attack's <see cref="RangeInfo"/> (CombatFlowService.CalculateRangeInfo), the range-zone highlights
/// (<see cref="GetRangeZone"/>) and Animate Rope's ranged touch attack (<see cref="TryGetRangePenalty"/>).
/// </summary>
public static class RangeCalculator
{
    /// <summary>Feet per square (1 square = 5 ft in D&D 3.5).</summary>
    public const int FeetPerSquare = 5;

    /// <summary>Maximum number of range increments for projectile weapons (bows, crossbows, slings).</summary>
    public const int MaxIncrementsProjectile = 10;

    /// <summary>Maximum number of range increments for thrown weapons (D&D 3.5 rule).</summary>
    public const int MaxIncrementsThrown = 5;

    /// <summary>Penalty per full range increment of distance (PHB p.134).</summary>
    public const int PenaltyPerIncrement = -2;

    /// <summary>
    /// Get the maximum number of increments for a weapon based on whether it is thrown.
    /// Thrown weapons: 5, Projectile weapons: 10.
    /// </summary>
    public static int GetMaxIncrements(bool isThrownWeapon)
    {
        return isThrownWeapon ? MaxIncrementsThrown : MaxIncrementsProjectile;
    }

    /// <summary>
    /// The number of FULL range increments in <paramref name="distanceInFeet"/> (floor division; 0 below one increment),
    /// the count each of which costs -2 (PHB p.134). 0 for no increment or no distance.
    /// </summary>
    public static int GetFullIncrements(int distanceInFeet, int rangeIncrementFeet)
    {
        if (rangeIncrementFeet <= 0 || distanceInFeet <= 0) return 0;
        return distanceInFeet / rangeIncrementFeet;
    }

    /// <summary>
    /// The 1-based increment band of a target at <paramref name="distanceInFeet"/>, for the combat log and the zones:
    /// 1 while closer than one increment, then full increments + 1, capped at the maximum (a target at exactly the maximum
    /// range is in the last band). 0 when out of range (beyond 5 or 10 increments) or the weapon has no range increment.
    /// The penalty is not derived from it: see <see cref="GetRangePenalty"/>.
    /// </summary>
    public static int GetRangeIncrement(int distanceInFeet, int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        if (rangeIncrementFeet <= 0 || distanceInFeet <= 0) return 0;
        if (!IsWithinMaxRange(distanceInFeet, rangeIncrementFeet, isThrownWeapon)) return 0; // Beyond max range
        return Mathf.Min(GetFullIncrements(distanceInFeet, rangeIncrementFeet) + 1, GetMaxIncrements(isThrownWeapon));
    }

    /// <summary>
    /// The attack penalty for a ranged attack at <paramref name="distanceInFeet"/>: -2 per full range increment
    /// (PHB p.114, p.134), so 0 below one increment, -2 at exactly one, -10 at exactly five (thrown) and -20 at exactly ten
    /// (projectile). Returns int.MinValue if the target is out of range.
    /// </summary>
    public static int GetRangePenalty(int distanceInFeet, int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        int increment = GetRangeIncrement(distanceInFeet, rangeIncrementFeet, isThrownWeapon);
        if (increment == 0) return int.MinValue; // Out of range
        return GetFullIncrements(distanceInFeet, rangeIncrementFeet) * PenaltyPerIncrement;
    }

    /// <summary>
    /// The range penalty and band of an attack at <paramref name="distanceInFeet"/> (feet, not squares), for a reader that
    /// measures its own distance (Animate Rope's ranged touch attack, SpellCaster.SpellTouchAttackTerms). A distance of 0
    /// (the same anchor square) is inside the first increment. False when beyond the maximum (5 increments thrown, 10
    /// otherwise); <paramref name="band"/> is then the band the target would be in (full increments + 1), for the log.
    /// </summary>
    public static bool TryGetRangePenalty(int distanceInFeet, int rangeIncrementFeet, bool isThrownWeapon, out int penalty, out int band)
    {
        penalty = 0;
        band = 1;
        if (rangeIncrementFeet <= 0)
            return false;
        int distance = Mathf.Max(0, distanceInFeet);
        int full = GetFullIncrements(distance, rangeIncrementFeet);
        if (!IsWithinMaxRange(distance, rangeIncrementFeet, isThrownWeapon))
        {
            band = full + 1;
            return false;
        }
        band = Mathf.Min(full + 1, GetMaxIncrements(isThrownWeapon));
        penalty = full * PenaltyPerIncrement;
        return true;
    }

    /// <summary>
    /// Check if a target at a given distance is within maximum range.
    /// Thrown weapons max at 5 increments, projectile weapons max at 10 increments.
    /// </summary>
    public static bool IsWithinMaxRange(int distanceInFeet, int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        if (rangeIncrementFeet <= 0) return false;
        int maxInc = GetMaxIncrements(isThrownWeapon);
        return distanceInFeet <= rangeIncrementFeet * maxInc;
    }

    /// <summary>
    /// Get maximum range in feet for a weapon.
    /// Thrown weapons max at 5 increments, projectile weapons max at 10 increments.
    /// </summary>
    public static int GetMaxRangeFeet(int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        return rangeIncrementFeet * GetMaxIncrements(isThrownWeapon);
    }

    /// <summary>
    /// Get maximum range in squares for a weapon.
    /// </summary>
    public static int GetMaxRangeSquares(int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        return GetMaxRangeFeet(rangeIncrementFeet, isThrownWeapon) / FeetPerSquare;
    }

    /// <summary>
    /// Get range increment in squares.
    /// </summary>
    public static int GetRangeIncrementSquares(int rangeIncrementFeet)
    {
        return rangeIncrementFeet / FeetPerSquare;
    }

    /// <summary>
    /// Convert square distance to feet.
    /// </summary>
    public static int SquaresToFeet(int squareDistance)
    {
        return squareDistance * FeetPerSquare;
    }

    /// <summary>
    /// Get a full range info object for a ranged attack at a given square distance.
    /// Pass isThrownWeapon = true for thrown weapons (5 increment max) or false for projectile weapons (10 increment max).
    /// </summary>
    public static RangeInfo GetRangeInfo(int squareDistance, int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        var info = new RangeInfo();
        info.SquareDistance = squareDistance;
        info.DistanceFeet = SquaresToFeet(squareDistance);
        info.RangeIncrementFeet = rangeIncrementFeet;
        info.IsThrownWeapon = isThrownWeapon;
        info.MaxRangeFeet = GetMaxRangeFeet(rangeIncrementFeet, isThrownWeapon);
        info.MaxRangeSquares = GetMaxRangeSquares(rangeIncrementFeet, isThrownWeapon);

        if (rangeIncrementFeet <= 0)
        {
            // Melee weapon - no range increment system
            info.IncrementNumber = 0;
            info.Penalty = 0;
            info.IsInRange = (squareDistance <= 1);
            info.IsMelee = true;
            return info;
        }

        info.IsMelee = false;
        info.IncrementNumber = GetRangeIncrement(info.DistanceFeet, rangeIncrementFeet, isThrownWeapon);
        info.IsInRange = info.IncrementNumber > 0;

        // -2 per full increment (PHB p.134; CMB-298), not per band: the band is for the log only.
        if (info.IsInRange)
            info.Penalty = GetFullIncrements(info.DistanceFeet, rangeIncrementFeet) * PenaltyPerIncrement;
        else
            info.Penalty = 0; // Can't attack - penalty doesn't matter

        return info;
    }

    /// <summary>
    /// Determine the range zone a square falls into for visual highlighting, by the full increments to it (the penalty's
    /// count, PHB p.134; CMB-298):
    /// Zone 0: Not in range / melee weapon
    /// Zone 1: closer than one increment (no penalty)
    /// Zone 2: 1-2 full increments for thrown, 1-4 for projectile (-2 to -4, or -2 to -8)
    /// Zone 3: 3-5 full increments for thrown, 5-10 for projectile (the heavy penalties)
    /// </summary>
    public static int GetRangeZone(int squareDistance, int rangeIncrementFeet, bool isThrownWeapon = false)
    {
        if (rangeIncrementFeet <= 0) return 0;

        int distFeet = SquaresToFeet(squareDistance);
        if (GetRangeIncrement(distFeet, rangeIncrementFeet, isThrownWeapon) == 0) return 0; // Out of range

        int full = GetFullIncrements(distFeet, rangeIncrementFeet);
        if (full == 0) return 1;              // closer than one increment - no penalty

        if (isThrownWeapon)
            return full <= 2 ? 2 : 3;         // thrown: 5 max increments
        return full <= 4 ? 2 : 3;             // projectile: 10 max increments
    }

    // ========== BACKWARD COMPATIBILITY ALIASES ==========
    // These maintain compatibility with code that still uses "Hex" naming

    /// <summary>Alias for FeetPerSquare (backward compatibility).</summary>
    public const int FeetPerHex = FeetPerSquare;

    /// <summary>Alias for GetMaxRangeSquares (backward compatibility).</summary>
    public static int GetMaxRangeHexes(int rangeIncrementFeet, bool isThrownWeapon = false)
        => GetMaxRangeSquares(rangeIncrementFeet, isThrownWeapon);

    /// <summary>Alias for GetRangeIncrementSquares (backward compatibility).</summary>
    public static int GetRangeIncrementHexes(int rangeIncrementFeet)
        => GetRangeIncrementSquares(rangeIncrementFeet);

    /// <summary>Alias for SquaresToFeet (backward compatibility).</summary>
    public static int HexesToFeet(int distance) => SquaresToFeet(distance);
}

/// <summary>
/// Data class holding range calculation results for a specific attack.
/// </summary>
public class RangeInfo
{
    public int SquareDistance;         // Distance in squares (D&D 3.5 diagonal-aware)
    public int DistanceFeet;          // Distance in feet
    public int RangeIncrementFeet;    // Weapon's range increment
    public int MaxRangeFeet;          // Maximum range (5× increment for thrown, 10× for projectile)
    public int MaxRangeSquares;       // Maximum range in squares
    public int IncrementNumber;       // The band (full increments + 1, capped at 5 thrown or 10 projectile; 0 = out of range)
    public int Penalty;               // Attack penalty: -2 per full increment (0, -2, -4, ... -10 thrown, -20 projectile)
    public bool IsInRange;            // Whether the target can be attacked
    public bool IsMelee;              // Whether this is a melee weapon
    public bool IsThrownWeapon;       // Whether the weapon is thrown (5 increment max vs 10 for projectile)

    // Backward compatibility alias
    public int HexDistance { get => SquareDistance; set => SquareDistance = value; }
    public int MaxRangeHexes { get => MaxRangeSquares; set => MaxRangeSquares = value; }

    /// <summary>Get a formatted description for the combat log.</summary>
    public string GetDescription()
    {
        if (IsMelee) return "melee";
        if (!IsInRange) return $"out of range ({DistanceFeet} ft, max {MaxRangeFeet} ft)";
        if (Penalty == 0) return $"{DistanceFeet} ft (increment 1, no penalty)";
        return $"{DistanceFeet} ft (increment {IncrementNumber}, {Penalty} penalty)";
    }

    /// <summary>Get a short penalty string for display.</summary>
    public string GetPenaltyString()
    {
        if (IsMelee || Penalty == 0) return "";
        return $"{Penalty} range";
    }
}
