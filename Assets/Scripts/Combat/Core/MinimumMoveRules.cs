using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 5-foot move of a creature too slow for one square (PHB p.163, minimum movement; batch 17 step 4b, reading R6): when
/// what hampers it leaves too little speed for a single square, it may take a full-round action to move 5 ft. into it, a
/// diagonal too. It is movement like any other, so it provokes attacks of opportunity (PHB p.137), and it is no 5-foot step.
/// It crosses no impassable terrain, and a creature that may not move at all (paralyzed, held, in a web) cannot take it. One
/// rule for the PC's button, the AI and the scenario steps: the catalog's <see cref="ActionIds.MinimumMove"/>, run by the one
/// move executor with <see cref="MoveKind.MinimumMove"/>.
/// <para>
/// Delegated RAW reading 2026-12-24 (docs/systems/RULES_COVERAGE.md 4.1): it is there for a square that costs more than one
/// move action's speed. The two moves of a double move are counted one by one here, so what one cannot pay, two cannot.
/// </para>
/// </summary>
public static class MinimumMoveRules
{
    /// <summary>The most squares of movement that one step costs when nothing keeps the mover from seeing its way: a diagonal over difficult terrain.</summary>
    private const int DearestStepInSight = 3;

    /// <summary>
    /// Whether some square next to <paramref name="mover"/> is open to it and too dear for one move action. A creature that is
    /// held where it is, down or grappling is not slow but may not move at all (PHB p.163), so it is not too slow. The action
    /// is <see cref="MovementService.CanStartMovement"/>'s.
    /// </summary>
    public static bool IsTooSlow(CharacterController mover)
    {
        if (!MayBeTooSlow(mover))
            return false;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if ((dx != 0 || dy != 0) && Refusal(mover, new Vector2Int(mover.GridPosition.x + dx, mover.GridPosition.y + dy)) == null)
                    return true;
        return false;
    }

    /// <summary>The quick answer for the many creatures that no single step can stop.</summary>
    private static bool MayBeTooSlow(CharacterController mover)
        => mover != null && mover.Stats != null
           && (MovementTerrain.AnyPoorVisibility() || MovementService.SingleMoveBudgetSquares(mover) < DearestStepInSight)
           && mover.Stats.ModeSpeedBeforeConditionsFeet(AerialMovementRules.CurrentMode(mover.Stats)) >= VerticalGeometry.FeetPerSquare
           && !mover.IsGrappling() && MovementService.StepHaltReason(mover, MoveKind.MinimumMove) == null;

    /// <summary>Why <paramref name="mover"/> cannot move 5 ft. into <paramref name="square"/> as a full-round action (null: it can).</summary>
    public static string Refusal(CharacterController mover, Vector2Int square)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || mover == null || mover.Stats == null)
            return "no active character";
        Vector2Int from = mover.GridPosition;
        if (!SquareGridUtils.IsAdjacent(from, square))
            return "this move covers one square";
        int size = Mathf.Max(1, mover.GetVisualSquaresOccupied());
        if (!gm.Grid.CanPlaceCreature(square, size, mover, bottomFeet: mover.ElevationFeet) || SquareGridUtils.IsStepBlockedByBarrier(mover, from, square))
            return "it cannot enter that square";
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                if (MovementTerrain.Classify(mover, new Vector2Int(square.x + x, square.y + y), out string what) == SquareHindrance.Blocks)
                    return what + " is in the way";
        return StepCostSquares(mover, square) > MovementService.SingleMoveBudgetSquares(mover) ? null : "a move action is enough for that square";
    }

    /// <summary>
    /// The square next to <paramref name="mover"/> open to this move that <paramref name="score"/> puts highest above
    /// <paramref name="floor"/> (null: none does). An AI choice: toward a foe, or away from what it flees.
    /// </summary>
    public static Vector2Int? BestSquare(CharacterController mover, System.Func<Vector2Int, float> score, float floor)
    {
        Vector2Int? best = null;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                var square = new Vector2Int(mover.GridPosition.x + dx, mover.GridPosition.y + dy);
                if ((dx == 0 && dy == 0) || Refusal(mover, square) != null)
                    continue;
                float value = score(square);
                if (value <= floor)
                    continue;
                floor = value;
                best = square;
            }
        }
        return best;
    }

    /// <summary>The squares of movement that the step from where <paramref name="mover"/> stands into <paramref name="square"/> costs.</summary>
    public static int StepCostSquares(CharacterController mover, Vector2Int square)
    {
        var count = new MoveCount();
        count.Add(mover.GridPosition, square, MoveCost.Into(mover, square));
        return count.Squares;
    }

    /// <summary>
    /// The move into <paramref name="square"/> with the attacks of opportunity it provokes, in the form of
    /// <see cref="MovementService.FindRunPath"/>: no path, and why in <paramref name="refusal"/>, when it is not allowed.
    /// </summary>
    public static AoOPathResult FindPath(CharacterController mover, Vector2Int square, out string refusal)
    {
        var result = new AoOPathResult();
        refusal = Refusal(mover, square);
        if (refusal != null)
            return result;
        result.Path = new List<Vector2Int> { square };
        result.ProvokedAoOs = GameManager.Instance.CheckForAoO(mover, result.Path);
        return result;
    }
}
