using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Insect Plague (PHB p.244-245), one rule for every caster, PC or NPC (batch 15 step 18, R16 of
/// docs/designs/npc_spellcasting_batch15.md; SPL-136). The spell summons locust swarms (MM p.239), one per three caster
/// levels to a maximum of six (<see cref="SwarmCount"/>), each adjacent to at least one other so that together they fill
/// one contiguous area; they may share the space of other creatures, stay where they were summoned and do not pursue
/// creatures that flee (<see cref="IsStationarySwarmSpell"/>), and last 1 min./level. Each one is a real locust swarm
/// (GameManager.TryResolveInsectPlagueSpell): on its own turn in the initiative it deals its swarm damage (the dice of its
/// Hit Dice, SwarmRules, MM p.316) and its distraction to every creature in its square, friend or foe
/// (AIService.ApplySwarmDamageToOccupants, the path every swarm takes), with the swarm subtype's rules (its immunity to
/// targeted spells, SwarmRules.IsImmuneToSpell, R10).
/// <para>The caster aims the spell at one square, the first swarm's; the others fill the squares nearest it
/// (<see cref="SwarmSquares"/>). The swarms' arrangement is the caster's choice in the books; the game fixes it to this
/// compact cluster, which leaves out the squares of the caster and its allies while others are open (SPL-353). Each swarm
/// takes the one square the game gives a Diminutive swarm (GRID-005, GRID-028), not the locust swarm's 10 ft.</para>
/// </summary>
public static class InsectPlagueRules
{
    /// <summary>The creature the spell summons: the locust swarm (MM p.239).</summary>
    public const string LocustSwarmNpcId = "locust_swarm";

    /// <summary>The most swarms the spell summons (PHB p.244: six, at 18th level).</summary>
    public const int MaxSwarms = 6;

    /// <summary>
    /// The cast core's refusal reason when the aimed square already holds a living swarm (the game puts one swarm on a
    /// square: a game limit, not a rule, so it refuses the aim before the slot is spent; batch 15 step 18 review).
    /// </summary>
    public const string ReasonSquareHoldsSwarm = "summon-square-holds-swarm";

    /// <summary>
    /// The number of locust swarms <paramref name="casterLevel"/> summons (PHB p.244): one per three levels, at most six,
    /// at least one (the spell's lowest caster level, 9th, gives three).
    /// </summary>
    public static int SwarmCount(int casterLevel) => Mathf.Clamp(casterLevel / 3, 1, MaxSwarms);

    /// <summary>
    /// Whether the creatures <paramref name="spellId"/> summons stay where they were summoned and pursue no one
    /// (Insect Plague's swarms, PHB p.244). The swarm's turn reads it (AIService.ExecuteSwarmTurn) through the summon's
    /// source spell.
    /// </summary>
    public static bool IsStationarySwarmSpell(string spellId)
        => string.Equals(spellId, SpellNames.INSECT_PLAGUE, StringComparison.Ordinal);

    /// <summary>
    /// The squares of <paramref name="count"/> swarms aimed at <paramref name="aimed"/>: the aimed square first, then,
    /// one at a time, the open square next to a square already taken (diagonals included: adjacent, PHB p.244) that is,
    /// in this order, not held by the caster's side (<paramref name="heldByCasterSide"/>), nearest the aimed square
    /// (squared distance between the squares' centres), the lower row (y), the lower column (x). Every square comes after
    /// a neighbour, so the squares are contiguous (<see cref="AreContiguous"/>). A square is open when
    /// <paramref name="canHold"/> says so (on the grid, within the spell's range and the caster's line of effect, and not
    /// already a swarm's). Fewer squares than <paramref name="count"/> when the open squares run out; none when the aimed
    /// square is not open. The same squares for every caster: the PC's click and the AI's aim give the aimed square.
    /// </summary>
    public static List<Vector2Int> SwarmSquares(Vector2Int aimed, int count, Func<Vector2Int, bool> canHold,
        Func<Vector2Int, bool> heldByCasterSide)
    {
        var squares = new List<Vector2Int>();
        if (count <= 0 || canHold == null || !canHold(aimed))
            return squares;
        squares.Add(aimed);
        var taken = new HashSet<Vector2Int> { aimed };
        var refused = new HashSet<Vector2Int>();
        while (squares.Count < count)
        {
            bool found = false;
            Vector2Int best = default;
            bool bestHeld = false;
            int bestDistance = 0;
            for (int i = 0; i < squares.Count; i++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        var candidate = new Vector2Int(squares[i].x + dx, squares[i].y + dy);
                        if (taken.Contains(candidate) || refused.Contains(candidate))
                            continue;
                        if (!canHold(candidate))
                        {
                            refused.Add(candidate);
                            continue;
                        }
                        bool held = heldByCasterSide != null && heldByCasterSide(candidate);
                        int ddx = candidate.x - aimed.x, ddy = candidate.y - aimed.y;
                        int distance = ddx * ddx + ddy * ddy;
                        if (!found || IsBetter(candidate, held, distance, best, bestHeld, bestDistance))
                        {
                            found = true;
                            best = candidate;
                            bestHeld = held;
                            bestDistance = distance;
                        }
                    }
                }
            }
            if (!found)
                break;
            squares.Add(best);
            taken.Add(best);
        }
        return squares;
    }

    private static bool IsBetter(Vector2Int a, bool aHeld, int aDistance, Vector2Int b, bool bHeld, int bDistance)
    {
        if (aHeld != bHeld)
            return !aHeld;
        if (aDistance != bDistance)
            return aDistance < bDistance;
        if (a.y != b.y)
            return a.y < b.y;
        return a.x < b.x;
    }

    /// <summary>
    /// True when every square of <paramref name="squares"/> is adjacent (diagonals included) to another of them, and all
    /// of them form one connected group (PHB p.244: "one contiguous area"). True for a single square.
    /// </summary>
    public static bool AreContiguous(IList<Vector2Int> squares)
    {
        if (squares == null || squares.Count == 0)
            return false;
        var reached = new HashSet<Vector2Int> { squares[0] };
        var frontier = new Queue<Vector2Int>();
        frontier.Enqueue(squares[0]);
        var all = new HashSet<Vector2Int>(squares);
        while (frontier.Count > 0)
        {
            Vector2Int s = frontier.Dequeue();
            foreach (Vector2Int other in all)
            {
                if (reached.Contains(other))
                    continue;
                if (Mathf.Abs(other.x - s.x) <= 1 && Mathf.Abs(other.y - s.y) <= 1)
                {
                    reached.Add(other);
                    frontier.Enqueue(other);
                }
            }
        }
        return reached.Count == all.Count;
    }
}
