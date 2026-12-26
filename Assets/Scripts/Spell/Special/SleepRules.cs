using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// The Hit Dice pool of Sleep and Deep Slumber, one rule for the cast (GameManager.ResolveSleepSpell,
/// ResolveDeepSlumberSpell) and the AI's area aim (AreaAimSearch), PCs and NPCs alike (batch 15 step 5; R14 of
/// docs/designs/npc_spellcasting_batch15.md; SPL-178, SPL-196):
/// - Sleep affects 4 Hit Dice of creatures, a fixed pool with no die (PHB p.280); Deep Slumber 10 (PHB p.217);
/// - the creatures with the fewest Hit Dice are taken first; among equal Hit Dice, those closest to the spell's point of
///   origin (PHB p.280);
/// - Hit Dice that cannot pay for the next creature are wasted (PHB p.280): the pool is spent in that order and a
///   creature whose Hit Dice exceed what is left is skipped, so (the list being in rising order) no later one fits either.
/// Delegated RAW readings (2026-11-30; PHB p.280 says only "closest to the spell's point of origin" and orders by
/// nothing else), recorded in docs/systems/RULES_COVERAGE.md 4.1:
/// - the distance is the count from the origin intersection to the nearest square of the creature's space by the area's
///   own grid count (AoESystem.CountToFarCorner, the measure area membership uses); with no recorded origin, from the
///   fallback square (the caster's);
/// - exact ties (equal Hit Dice and equal count) go by the creature's square, the lower row (y) first, then the lower
///   column (x), then the input order (a rider and its mount), so the cast and the AI's aim pick the same creature;
/// - a creature immune to sleep effects (SpellUtilities.IsImmuneToSleepEffects: mind-affecting immunity, an elf's
///   racial immunity) is never one of the pool's creatures and costs nothing, as PHB p.280 leaves constructs and undead
///   (the immune types it names) out of the targets (<see cref="IsPoolCandidate"/>);
/// - the Hit Dice of a creature that resists with spell resistance or saves are still spent: the pool picks the
///   creatures, the save comes after.
/// A creature with less than 1 HD counts 1 (CRE-066).
/// </summary>
public static class SleepRules
{
    /// <summary>Sleep's pool: 4 Hit Dice of creatures (PHB p.280).</summary>
    public const int SleepHitDicePool = 4;

    /// <summary>Deep Slumber's pool: 10 Hit Dice of creatures (PHB p.217).</summary>
    public const int DeepSlumberHitDicePool = 10;

    /// <summary>The spell's Hit Dice pool: 4 for Sleep, 10 for Deep Slumber, 0 for any other spell.</summary>
    public static int HitDicePoolFor(SpellData spell)
    {
        if (spell == null)
            return 0;
        if (spell.SpellId == SpellNames.SLEEP)
            return SleepHitDicePool;
        if (spell.SpellId == SpellNames.DEEP_SLUMBER)
            return DeepSlumberHitDicePool;
        return 0;
    }

    /// <summary>The Hit Dice a creature costs the pool: its Hit Dice, at least 1 (CRE-066).</summary>
    public static int PoolCost(CharacterController c)
        => PoolCost(TeamUtility.GetHitDice(c));

    /// <summary>The same for a creature of <paramref name="hitDice"/> Hit Dice (the AI's guess of a stranger's; batch 17 step 21).</summary>
    public static int PoolCost(int hitDice) => Mathf.Max(1, hitDice);

    /// <summary>
    /// Whether <paramref name="c"/> can be one of the creatures a pool of <paramref name="pool"/> Hit Dice takes: alive,
    /// not immune to sleep effects (SpellUtilities.IsImmuneToSleepEffects; delegated RAW reading, see the summary), and
    /// of no more Hit Dice than the whole pool (PHB p.280: such a creature can never be paid for). The cast's candidate
    /// filter; the AI's aim (AreaAimSearch.WouldAffect, PoolTaken) makes the same test on what its caster knows.
    /// </summary>
    public static bool IsPoolCandidate(CharacterController c, int pool)
    {
        if (c == null || c.Stats == null || c.Stats.IsDead)
            return false;
        if (SpellUtilities.IsImmuneToSleepEffects(c))
            return false;
        return PoolCost(c) <= pool;
    }

    /// <summary>
    /// The count from the point of origin to <paramref name="c"/>: the least AoESystem.CountToFarCorner over the squares of
    /// its space; with no origin, the grid distance from <paramref name="fallback"/> to the nearest of those squares.
    /// </summary>
    public static int CountFromOrigin(CharacterController c, GridIntersection? origin, Vector2Int fallback)
    {
        if (c == null)
            return int.MaxValue;
        List<Vector2Int> squares = c.GetOccupiedSquares();
        if (squares == null || squares.Count == 0)
            squares = new List<Vector2Int> { c.GridPosition };
        return CountFromOrigin(squares, origin, fallback);
    }

    /// <summary>The same for the squares a creature fills, or is taken to fill.</summary>
    public static int CountFromOrigin(IList<Vector2Int> squares, GridIntersection? origin, Vector2Int fallback)
    {
        int best = int.MaxValue;
        for (int i = 0; i < squares.Count; i++)
        {
            int count = origin.HasValue
                ? AoESystem.CountToFarCorner(origin.Value, squares[i])
                : SquareGridUtils.GetDistance(fallback, squares[i]);
            if (count < best)
                best = count;
        }
        return best;
    }

    /// <summary>
    /// The order in which the pool takes the creatures: an index list into <paramref name="hitDice"/>, fewest Hit Dice
    /// first, then the smallest count from the origin, then (exact ties, delegated RAW reading) the lower row and column of
    /// <paramref name="squares"/> when given, then the input order (a stable sort). Pure.
    /// </summary>
    public static List<int> Order(IList<int> hitDice, IList<int> countFromOrigin, IList<Vector2Int> squares = null)
    {
        int n = hitDice == null ? 0 : hitDice.Count;
        var order = new List<int>(n);
        for (int i = 0; i < n; i++)
            order.Add(i);
        order.Sort((a, b) =>
        {
            int byHd = hitDice[a].CompareTo(hitDice[b]);
            if (byHd != 0)
                return byHd;
            int da = countFromOrigin != null && a < countFromOrigin.Count ? countFromOrigin[a] : 0;
            int db = countFromOrigin != null && b < countFromOrigin.Count ? countFromOrigin[b] : 0;
            int byCount = da.CompareTo(db);
            if (byCount != 0)
                return byCount;
            if (squares != null && a < squares.Count && b < squares.Count)
            {
                int byRow = squares[a].y.CompareTo(squares[b].y);
                if (byRow != 0)
                    return byRow;
                int byColumn = squares[a].x.CompareTo(squares[b].x);
                if (byColumn != 0)
                    return byColumn;
            }
            return a.CompareTo(b);
        });
        return order;
    }

    /// <summary>
    /// Which of the creatures, taken in <paramref name="order"/>, the pool pays for: true at each index whose Hit Dice fit
    /// what is left of <paramref name="pool"/> when its turn comes (PHB p.280: the rest is wasted). Pure.
    /// </summary>
    public static bool[] Taken(IList<int> hitDice, IList<int> order, int pool, out int remaining)
    {
        int n = hitDice == null ? 0 : hitDice.Count;
        var taken = new bool[n];
        remaining = Mathf.Max(0, pool);
        if (order == null)
            return taken;
        for (int k = 0; k < order.Count; k++)
        {
            int i = order[k];
            if (i < 0 || i >= n)
                continue;
            int cost = Mathf.Max(1, hitDice[i]);
            if (cost > remaining)
                continue;
            remaining -= cost;
            taken[i] = true;
        }
        return taken;
    }

    /// <summary>
    /// <paramref name="candidates"/> in the pool's order (<see cref="Order"/>), with their Hit Dice
    /// (<see cref="PoolCost"/>), their counts from the origin (<see cref="CountFromOrigin"/>) and their squares
    /// (CharacterController.GridPosition) for an exact tie.
    /// </summary>
    public static List<CharacterController> InPoolOrder(IList<CharacterController> candidates, GridIntersection? origin, Vector2Int fallback)
    {
        var result = new List<CharacterController>();
        if (candidates == null)
            return result;
        var hd = new List<int>(candidates.Count);
        var counts = new List<int>(candidates.Count);
        var squares = new List<Vector2Int>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            hd.Add(PoolCost(candidates[i]));
            counts.Add(CountFromOrigin(candidates[i], origin, fallback));
            squares.Add(candidates[i] != null ? candidates[i].GridPosition : Vector2Int.zero);
        }
        List<int> order = Order(hd, counts, squares);
        for (int k = 0; k < order.Count; k++)
            result.Add(candidates[order[k]]);
        return result;
    }

    /// <summary>
    /// The creatures of <paramref name="candidates"/> the pool of <paramref name="pool"/> Hit Dice takes, in the pool's
    /// order (<see cref="Order"/>, <see cref="Taken"/>), each as it is and where it stands.
    /// </summary>
    public static HashSet<CharacterController> TakenByPool(IList<CharacterController> candidates, int pool, GridIntersection? origin, Vector2Int fallback)
    {
        var hitDice = new List<int>();
        var spaces = new List<CreatureLineOfEffect.Space>();
        for (int i = 0; candidates != null && i < candidates.Count; i++)
        {
            hitDice.Add(TeamUtility.GetHitDice(candidates[i]));
            spaces.Add(CreatureLineOfEffect.Space.Of(candidates[i]));
        }
        return TakenByPool(candidates, hitDice, spaces, pool, origin, fallback);
    }

    /// <summary>
    /// The same with the Hit Dice and the spaces the creatures are taken to have, each list in the order of <paramref name="candidates"/>: the
    /// AI's aim, which knows no more of them (AreaAimSearch.PoolTaken; batch 17 step 21). Pure.
    /// </summary>
    public static HashSet<CharacterController> TakenByPool(IList<CharacterController> candidates, IList<int> hitDice, IList<CreatureLineOfEffect.Space> spaces,
        int pool, GridIntersection? origin, Vector2Int fallback)
    {
        var set = new HashSet<CharacterController>();
        int n = candidates != null ? candidates.Count : 0;
        var costs = new List<int>(n);
        var counts = new List<int>(n);
        var anchors = new List<Vector2Int>(n);
        for (int i = 0; i < n; i++)
        {
            costs.Add(PoolCost(hitDice[i]));
            counts.Add(CountFromOrigin(DND35.AI.Knowledge.KnownPlace.SquaresOf(spaces[i]), origin, fallback));
            anchors.Add(spaces[i].Base);
        }
        bool[] taken = Taken(costs, Order(costs, counts, anchors), pool, out _);
        for (int i = 0; i < n; i++)
            if (taken[i])
                set.Add(candidates[i]);
        return set;
    }
}
