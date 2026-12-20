using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Utility class for D&D 3.5 combat mechanics including flanking detection
/// and sneak attack calculations on a square grid.
/// </summary>
public static class CombatUtils
{
    /// <summary>
    /// Flanking bonus to attack rolls per D&D 3.5 rules.
    /// </summary>
    public const int FlankingAttackBonus = 2;

    /// <summary>
    /// Tolerant opposite-side threshold.
    /// Dot product <= -0.5 means vectors are at least ~120° apart.
    /// </summary>
    public const float FlankingOppositeDotThreshold = -0.5f;

    /// <summary>
    /// Check if two allies are on opposite sides of the target using a tolerant rule.
    /// This keeps the geometric requirement independent from reach.
    /// </summary>
    public static bool IsFlanking(Vector2Int ally1Pos, Vector2Int ally2Pos, Vector2Int targetPos)
    {
        Vector2 vec1 = new Vector2(ally1Pos.x - targetPos.x, ally1Pos.y - targetPos.y);
        Vector2 vec2 = new Vector2(ally2Pos.x - targetPos.x, ally2Pos.y - targetPos.y);

        if (vec1.sqrMagnitude < 0.001f || vec2.sqrMagnitude < 0.001f)
            return false;

        float dotProduct = Vector2.Dot(vec1.normalized, vec2.normalized);
        return dotProduct <= FlankingOppositeDotThreshold;
    }

    /// <summary>
    /// Flanking across heights (batch 16 step 4; delegated RAW reading DR15, docs/systems/RULES_COVERAGE.md 4.1): PHB
    /// p.153's line between the two flankers' centres must pass through opposite borders of the target's space, corners of
    /// those borders included, read by analogy in three dimensions: each space is a box (its squares, its bottom at its
    /// elevation, as tall as it is wide, DR7), and the line must enter the target's box through one face and leave it
    /// through the opposite face (an edge or a corner counts for each face it lies on). A flanker of more than one square
    /// flanks when any square it occupies counts (PHB p.153), here any 5-ft cube of its space. Applied literally, not with
    /// the 2D test's 120-degree tolerance (CMB-231): a flier above and to the west of a target does not flank with an ally
    /// to the east (the line enters through the top and leaves through the east face), one straight above flanks with one
    /// straight below. Used only when a flanker's space is above or below the target's (IsAttackerFlankingFromPosition),
    /// so on the ground the 2D test stands. Feet in, squares of 5 ft throughout.
    /// </summary>
    public static bool IsFlankingAcrossHeights(
        IList<Vector2Int> flanker1Squares, float flanker1BottomFeet, float flanker1HeightFeet,
        IList<Vector2Int> flanker2Squares, float flanker2BottomFeet, float flanker2HeightFeet,
        IList<Vector2Int> targetSquares, float targetBottomFeet, float targetHeightFeet)
    {
        if (flanker1Squares == null || flanker2Squares == null || targetSquares == null || targetSquares.Count == 0
            || flanker1Squares.Count == 0 || flanker2Squares.Count == 0)
            return false;

        const float sq = VerticalGeometry.FeetPerSquare;
        Vector3 boxMin = new Vector3(float.MaxValue, float.MaxValue, targetBottomFeet / sq);
        Vector3 boxMax = new Vector3(float.MinValue, float.MinValue, (targetBottomFeet + Mathf.Max(0f, targetHeightFeet)) / sq);
        for (int i = 0; i < targetSquares.Count; i++)
        {
            boxMin.x = Mathf.Min(boxMin.x, targetSquares[i].x);
            boxMin.y = Mathf.Min(boxMin.y, targetSquares[i].y);
            boxMax.x = Mathf.Max(boxMax.x, targetSquares[i].x + 1);
            boxMax.y = Mathf.Max(boxMax.y, targetSquares[i].y + 1);
        }

        List<Vector3> centres1 = CubeCentres(flanker1Squares, flanker1BottomFeet, flanker1HeightFeet);
        List<Vector3> centres2 = CubeCentres(flanker2Squares, flanker2BottomFeet, flanker2HeightFeet);
        for (int i = 0; i < centres1.Count; i++)
            for (int j = 0; j < centres2.Count; j++)
                if (LinePassesOppositeFaces(centres1[i], centres2[j], boxMin, boxMax))
                    return true;
        return false;
    }

    /// <summary>The centres, in squares, of the 5-ft cubes of a space (its height split into whole layers, at least one).</summary>
    private static List<Vector3> CubeCentres(IList<Vector2Int> squares, float bottomFeet, float heightFeet)
    {
        const float sq = VerticalGeometry.FeetPerSquare;
        float height = Mathf.Max(0.01f, heightFeet);
        int layers = Mathf.Max(1, Mathf.CeilToInt(height / sq - 1e-4f));
        float layerHeight = height / layers;
        var centres = new List<Vector3>(squares.Count * layers);
        for (int i = 0; i < squares.Count; i++)
            for (int k = 0; k < layers; k++)
                centres.Add(new Vector3(squares[i].x + 0.5f, squares[i].y + 0.5f, (bottomFeet + layerHeight * (k + 0.5f)) / sq));
        return centres;
    }

    /// <summary>
    /// Whether the segment from <paramref name="a"/> to <paramref name="b"/> enters the box through one face and leaves it
    /// through the opposite face (slab clipping; a face whose plane the segment crosses exactly at the entry or exit point
    /// counts, so an edge or a corner counts for each face it lies on, PHB p.153). Both ends must be outside the box.
    /// </summary>
    private static bool LinePassesOppositeFaces(Vector3 a, Vector3 b, Vector3 boxMin, Vector3 boxMax)
    {
        const float eps = 1e-4f;
        Vector3 d = b - a;
        float tEnter = 0f, tExit = 1f;
        float[] near = new float[3];
        float[] far = new float[3];
        bool[] crosses = new bool[3];
        for (int axis = 0; axis < 3; axis++)
        {
            float origin = a[axis], dir = d[axis], lo = boxMin[axis], hi = boxMax[axis];
            if (Mathf.Abs(dir) < eps)
            {
                if (origin < lo - eps || origin > hi + eps)
                    return false; // parallel to this slab and outside it: the line misses the box
                continue;
            }
            float t1 = (lo - origin) / dir;
            float t2 = (hi - origin) / dir;
            near[axis] = Mathf.Min(t1, t2);
            far[axis] = Mathf.Max(t1, t2);
            crosses[axis] = true;
            tEnter = Mathf.Max(tEnter, near[axis]);
            tExit = Mathf.Min(tExit, far[axis]);
        }
        // Both centres outside the box, and the segment meets it.
        if (tEnter <= eps || tExit >= 1f - eps || tEnter > tExit + eps)
            return false;
        for (int axis = 0; axis < 3; axis++)
        {
            if (!crosses[axis])
                continue;
            // The entry face and the exit face on the same axis are on opposite sides of the box.
            if (Mathf.Abs(near[axis] - tEnter) <= eps && Mathf.Abs(far[axis] - tExit) <= eps)
                return true;
        }
        return false;
    }

    /// <summary>
    /// True if attacker and ally are on the same team.
    /// </summary>
    public static bool AreAllies(CharacterController attacker, CharacterController ally)
    {
        if (attacker == null || ally == null) return false;
        if (attacker.Team == CharacterTeam.Neutral || ally.Team == CharacterTeam.Neutral) return false;
        return attacker.Team == ally.Team;
    }

    /// <summary>
    /// Returns true if the attacker would threaten target while standing at the provided grid position.
    /// Uses melee threat rings (including reach dead zones) instead of simple adjacency.
    /// </summary>
    public static bool CanThreatenTargetFromPosition(CharacterController attacker, Vector2Int attackerPos, CharacterController target)
        => CanThreatenTargetFromPosition(attacker, attackerPos, target, armedByTouch: false);

    /// <summary>
    /// <see cref="CanThreatenTargetFromPosition(CharacterController, Vector2Int, CharacterController)"/>; with
    /// <paramref name="armedByTouch"/> the attacker is making a melee touch attack on the target, which arms it for this
    /// test whatever it holds (PHB p.141: a creature delivering a touch spell is armed; PHB p.153 gives the flank to any
    /// melee attack), and its touch reaches the target within its natural reach (or its melee weapon's reach, for a trip
    /// with the weapon). A condition that prevents threatening still does (combat basics step 7, CMB-081).
    /// </summary>
    public static bool CanThreatenTargetFromPosition(CharacterController attacker, Vector2Int attackerPos, CharacterController target, bool armedByTouch)
    {
        if (attacker == null || target == null) return false;
        if (attacker == target) return false;
        if (attacker.Stats == null || target.Stats == null) return false;
        if (attacker.Stats.IsDead || target.Stats.IsDead) return false;

        // Swarms do not threaten for AoOs/flanking, and swarms cannot be flanked.
        if (attacker.Stats.IsSwarm || target.Stats.IsSwarm)
            return false;

        // The one "can threaten at all" predicate with the threatened squares (CMB-082): a melee weapon, and no condition
        // that prevents threatening (helpless, paralyzed, grappled, stunned, ...), so such a creature neither flanks nor
        // gives its partner a flank (PHB p.137, p.153).
        if (armedByTouch ? ThreatSystem.ConditionsPreventThreatening(attacker) : !ThreatSystem.CanThreatenAnything(attacker)) return false;

        // The nearest squares of the two spaces with the vertical term (batch 16 step 4, DR10): from the given square at
        // the attacker's current elevation.
        int minDistance = attacker.GetMinimumDistanceToTargetFrom(attackerPos, target, chebyshev: true);
        if (minDistance == int.MaxValue)
            return false;

        bool inReach = (armedByTouch && minDistance <= Mathf.Max(1, attacker.Stats.NaturalReachSquares))
            || attacker.CanMeleeAttackDistance(minDistance);
        if (!inReach)
            return false;

        // Line of effect from the given square at the attacker's elevation: a creature threatens only squares it can attack
        // into, and total cover rules that out (PHB p.137, p.151; combat basics step 9 review, R10), so a partner behind a
        // wall gives no flank, a charge ends only where the attack can follow, and the AI weighs no such square.
        return !LineOfEffectService.HasBlockers
            || CreatureLineOfEffect.HasLineOfEffect(CreatureLineOfEffect.Space.At(attacker, attackerPos, attacker.ElevationFeet),
                CreatureLineOfEffect.Space.Of(target));
    }

    /// <summary>
    /// True if this character currently threatens the target for melee purposes.
    /// </summary>
    public static bool IsThreatening(CharacterController character, CharacterController target)
    {
        if (character == null) return false;
        return CanThreatenTargetFromPosition(character, character.GridPosition, target);
    }

    /// <summary>
    /// Alias for readability at flanking call sites.
    /// </summary>
    public static bool IsThreateningTarget(CharacterController attacker, CharacterController target)
    {
        return IsThreatening(attacker, target);
    }

    /// <summary>
    /// Check if the attacker would be flanking the target from a hypothetical position with any ally.
    /// Useful for AI movement planning.
    /// </summary>
    public static bool IsAttackerFlankingFromPosition(
        CharacterController attacker,
        Vector2Int attackerPosition,
        CharacterController target,
        List<CharacterController> potentialAllies,
        out CharacterController flankingPartner)
        => IsAttackerFlankingFromPosition(attacker, attackerPosition, target, potentialAllies, out flankingPartner, attackerArmedByTouch: false);

    private static bool IsAttackerFlankingFromPosition(
        CharacterController attacker,
        Vector2Int attackerPosition,
        CharacterController target,
        List<CharacterController> potentialAllies,
        out CharacterController flankingPartner,
        bool attackerArmedByTouch)
    {
        flankingPartner = null;

        // The attacker's own side: it is making a melee attack on the target, so it need not threaten in general (PHB p.153:
        // only the partner must threaten the defender). An attacker with no weapon in hand that the armed test does not arm
        // (no Improved Unarmed Strike, natural weapon or held charge) attacks with an unarmed strike, which arms it for its
        // own attack, at its natural reach, as a touch does (delegated RAW reading 2026-12-19, combat basics step 8 review,
        // RULES_COVERAGE 4.1); a condition that prevents threatening still bars the flank.
        bool armedByOwnAttack = attackerArmedByTouch || AttacksUnarmedWithoutBeingArmed(attacker);
        if (!CanThreatenTargetFromPosition(attacker, attackerPosition, target, armedByOwnAttack))
            return false;

        if (potentialAllies == null || potentialAllies.Count == 0)
            return false;

        // A creature inside the target's space threatens it (PHB p.149, CMB-131) but cannot flank it: the line
        // between the flankers' centers must pass through opposite borders of the target's space (PHB p.153).
        // Above or below the target's space (batch 16 step 4), a creature in the same squares is outside that space.
        List<Vector2Int> targetSquares = target.GetOccupiedSquares();
        List<Vector2Int> attackerSquares = attacker.GetOccupiedSquaresAt(attackerPosition);
        int attackerUp = VerticalGeometry.VerticalGapSquares(attacker, target);
        if (attackerUp == 0 && SharesAnySquare(attackerSquares, targetSquares))
            return false;

        foreach (var ally in potentialAllies)
        {
            if (ally == null) continue;
            if (ally == attacker || ally == target) continue;
            if (!AreAllies(attacker, ally)) continue;
            if (!IsThreateningTarget(ally, target)) continue;
            int allyUp = VerticalGeometry.VerticalGapSquares(ally, target);
            if (allyUp == 0 && SharesAnySquare(ally.GetOccupiedSquares(), targetSquares)) continue;

            // Both at the target's height: the 2D test (CMB-231's tolerance stays a ground matter). Either one above or
            // below the target's space: DR15's opposite faces, literally (batch 16 step 4).
            bool flanks = attackerUp == 0 && allyUp == 0
                ? IsFlanking(attackerPosition, ally.GridPosition, target.GridPosition)
                : IsFlankingAcrossHeights(
                    attackerSquares, attacker.ElevationFeet, VerticalGeometry.HeightFeet(attacker),
                    ally.GetOccupiedSquares(), ally.ElevationFeet, VerticalGeometry.HeightFeet(ally),
                    targetSquares, target.ElevationFeet, VerticalGeometry.HeightFeet(target));
            if (flanks)
            {
                flankingPartner = ally;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="attacker"/> holds no weapon in its main hand and is not armed in the PHB p.139 sense
    /// (CharacterController.IsArmedAgainstUnarmedAttacks), so its melee attack is an unarmed strike: the attacker's side of
    /// flanking counts it as armed by that attack (<see cref="IsAttackerFlankingFromPosition(CharacterController, Vector2Int, CharacterController, List{CharacterController}, out CharacterController)"/>).
    /// </summary>
    private static bool AttacksUnarmedWithoutBeingArmed(CharacterController attacker)
        => attacker != null && attacker.Stats != null && attacker.GetEquippedMainWeapon() == null
            && !attacker.IsArmedAgainstUnarmedAttacks();

    private static bool SharesAnySquare(List<Vector2Int> a, List<Vector2Int> b)
    {
        if (a == null || b == null) return false;
        for (int i = 0; i < a.Count; i++)
            if (b.Contains(a[i]))
                return true;
        return false;
    }

    /// <summary>
    /// Check if a specific attacker is flanking the target with any ally from the provided pool.
    /// Returns true if flanking is detected, and outputs the flanking partner.
    /// </summary>
    public static bool IsAttackerFlanking(CharacterController attacker, CharacterController target,
        List<CharacterController> potentialAllies, out CharacterController flankingPartner)
    {
        return IsAttackerFlankingFromPosition(attacker, attacker != null ? attacker.GridPosition : Vector2Int.zero,
            target, potentialAllies, out flankingPartner);
    }

    /// <summary>
    /// <see cref="IsAttackerFlanking"/> for a melee touch attack (a touch spell or a held charge, the Death domain's touch,
    /// a trip or grapple touch, Lay on Hands): the attacker counts as armed by its touch for its own side of the test
    /// (<see cref="CanThreatenTargetFromPosition(CharacterController, Vector2Int, CharacterController, bool)"/>); the partner
    /// must still threaten the target (PHB p.153; combat basics step 7, CMB-081; who threatens in general is step 8's).
    /// </summary>
    public static bool IsTouchAttackerFlanking(CharacterController attacker, CharacterController target,
        List<CharacterController> potentialAllies, out CharacterController flankingPartner)
    {
        return IsAttackerFlankingFromPosition(attacker, attacker != null ? attacker.GridPosition : Vector2Int.zero,
            target, potentialAllies, out flankingPartner, attackerArmedByTouch: true);
    }

    /// <summary>
    /// Roll sneak attack damage for a rogue.
    /// D&D 3.5: Rogue gets +Xd6 sneak attack damage based on level.
    /// Level 1: 1d6, Level 3: 2d6, Level 5: 3d6, etc. (every odd level)
    /// </summary>
    public static int RollSneakAttackDamage(int rogueLevel)
    {
        int sneakDice = GetSneakAttackDice(rogueLevel);
        int total = 0;
        for (int i = 0; i < sneakDice; i++)
        {
            total += DiceRoller.D6(); // d6
        }
        return total;
    }

    /// <summary>
    /// Get the number of sneak attack dice for a given rogue level.
    /// Rogues gain +1d6 at levels 1, 3, 5, 7, 9, etc.
    /// </summary>
    public static int GetSneakAttackDice(int rogueLevel)
    {
        return (rogueLevel + 1) / 2; // Level 1=1, 3=2, 5=3, etc.
    }
}
