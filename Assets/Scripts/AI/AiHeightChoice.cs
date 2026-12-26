using System.Collections.Generic;
using System.Globalization;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>
/// One height a flier could end its move at in one square, with its value (batch 16 step 8, design choice DC10).
/// </summary>
public struct AiHeightOption
{
    /// <summary>The bottom of the flier's space in feet at the end of the move.</summary>
    public int Feet;
    /// <summary>Why it is a candidate: "current", "ground", "out-of-reach" or "in-reach".</summary>
    public string Kind;
    /// <summary>The value in expected hit points: <see cref="Own"/> less <see cref="Exposure"/> and <see cref="FallRisk"/>.</summary>
    public float Value;
    /// <summary>The expected damage of the flier's best attack on its focus from there (0 when it cannot attack from there).</summary>
    public float Own;
    /// <summary>The expected melee damage of the foes that can reach it there before its next turn.</summary>
    public float Exposure;
    /// <summary>The expected falling damage when it would stall there (DMG p.20, p.303).</summary>
    public float FallRisk;
    /// <summary>Its melee attack reaches the focus from there.</summary>
    public bool AttackInReach;
    /// <summary>It would land at its turn's end (an average or worse flier short of its minimum forward speed, DMG p.20).</summary>
    public bool Lands;
    /// <summary>The flight to it from the flier's square costs this many squares of movement (AerialMovementRules.PlanFlight).</summary>
    public int CostSquares;

    public string Describe()
        => Kind + ":" + Feet + "ft=" + Value.ToString("0.##", CultureInfo.InvariantCulture)
           + (Lands ? "(lands)" : string.Empty) + (FallRisk > 0f ? "(stall)" : string.Empty);
}

/// <summary>
/// The AI's choice of height (batch 16 step 8, docs/designs/mm_specials_batch16.md design choice DC10; an AI choice, not a
/// rule, the owner may overrule it). For a creature that moves by flying (AerialMovementRules.MovesByFlying) the move scorer
/// (AIService.EvaluateMovementOptions) weighs at most <see cref="MaxCandidates"/> heights in each square it could move to:
/// its current height, the ground, the lowest height out of every foe's melee reach and the height nearest its current one
/// from which its melee attack reaches its focus. Each is valued in expected hit points on the batch 14/15 scale
/// (AttackValue): the expected damage of its own attack from there, less the expected melee damage of the foes that can
/// reach it there before its next turn (a foe that can fly reaches any height; a foe on the ground reaches the flier when
/// the vertical gap between their spaces, DR10, is within its reach, from beneath it or beside it, and it can get there),
/// less the falling risk of a flier that would stall there (DMG p.20: an average or worse flier short of its minimum
/// forward speed lands if the movement it has left covers the dive, else it stalls and falls, DMG p.303's 1d6 per 10 ft.).
/// A melee-only flier (no ranged weapon it can use, no castable ranged spell, no ready breath or ranged special attack)
/// keeps only the heights from which it can strike when any exists in that square, so it comes down to strike; a flier
/// with a ranged option keeps its attack at any height and so holds the height its foes cannot reach. The rules it reads
/// (reach, the vertical gap, the flight's cost, the ceiling, the minimum forward speed) are the shared ones of steps 3-7;
/// the move itself runs through the one move executor with MoveRequest.DestinationElevationFeet, as the PC's Up and Down do.
/// Pure: no dice, no log, no state change.
/// </summary>
public sealed class AiHeightChoice
{
    /// <summary>At most this many heights per square (DC10).</summary>
    public const int MaxCandidates = 4;

    /// <summary>A foe as the height values read it, measured once per decision.</summary>
    private struct Foe
    {
        public CharacterController Creature;
        public bool Flies;
        public int ReachSquares;
        public int MoveSquares;
        public float RoundDamage;
        public float SingleDamage;
        public int BottomFeet;
        public float HeightFeet;
        public List<Vector2Int> Squares;
    }

    private readonly List<Foe> _foes = new List<Foe>();
    private readonly CharacterController _mover;
    private readonly CharacterController _focus;
    /// <summary>The space the focus fills as far as the flier knows; null when it has no square of it (batch 17 step 18).</summary>
    private readonly List<Vector2Int> _focusSquares;
    private readonly int _focusFeet;
    private readonly float _focusHeightFeet;
    private readonly float _ownSingle;
    private readonly int _budgetSquares;
    private readonly int _maxFeet;
    private readonly float _moverHeightFeet;
    private readonly int _outOfReachFeet;
    private readonly float _minimumForwardFeet;
    private readonly AerialMovementRules.ManeuverabilityRow _row;

    /// <summary>The flier.</summary>
    public CharacterController Mover => _mover;
    /// <summary>The creature it attacks (null on a retreat).</summary>
    public CharacterController Focus => _focus;
    /// <summary>It has no attack that works from a height its focus is out of its melee reach at.</summary>
    public bool MeleeOnly { get; }
    /// <summary>The lowest height out of every ground foe's melee reach, or -1 when there is none under the ceiling (or no such foe).</summary>
    public int OutOfReachFeet => _outOfReachFeet;

    /// <summary>
    /// Whether <paramref name="mover"/> chooses heights at all: it moves by flying now (AerialMovementRules.MovesByFlying: it
    /// can fly, and it is aloft or its fly speed is at least its land speed, DR7), the predicate the PC's Up and Down and the
    /// move executor read (batch 16 step 8 review: one rule for both deciders).
    /// </summary>
    public static bool ConsidersHeight(CharacterController mover)
        => mover != null && mover.Stats != null && !mover.IsDead && AerialMovementRules.MovesByFlying(mover);

    /// <summary>
    /// The values for <paramref name="mover"/>'s move this turn against <paramref name="focus"/> (null on a retreat) among
    /// <paramref name="all"/>. <paramref name="hasRangedOption"/>: the creature has an attack that works from any height
    /// (AIService.HasRangedMeans, or a ready breath or ranged special attack); <paramref name="budgetSquares"/>: the move's budget.
    /// </summary>
    public AiHeightChoice(CharacterController mover, CharacterController focus, IList<CharacterController> all, bool hasRangedOption, int budgetSquares)
    {
        _mover = mover;
        _focus = focus;
        _budgetSquares = Mathf.Max(0, budgetSquares);
        _maxFeet = AerialMovementRules.MaxElevationFeet(mover);
        _moverHeightFeet = VerticalGeometry.HeightFeet(mover);
        _row = AerialMovementRules.Table21(AerialMovementRules.EffectiveManeuverability(mover.Stats));
        _minimumForwardFeet = AerialMovementRules.MinimumForwardFeet(mover.Stats);
        MeleeOnly = !hasRangedOption;

        if (KnownPlace.TrySpace(mover, focus, out CreatureLineOfEffect.Space focusSpace))
        {
            _focusSquares = KnownPlace.SquaresOf(focusSpace);
            _focusFeet = focusSpace.BottomFeet;
            _focusHeightFeet = focusSpace.HeightFeet;
        }

        int moverAc = TargetNumbers.ArmorClassOf(mover, mover);
        if (focus != null && focus.Stats != null && !focus.IsDead)
            _ownSingle = AttackValue.ExpectedSingleAttackDamage(mover, TargetNumbers.ArmorClassOf(mover, focus), focus, mover);

        GameManager gm = GameManager.Instance;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            CharacterController foe = all[i];
            if (foe == null || foe == mover || foe.Stats == null || foe.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(mover, foe))
                continue;
            // Where the flier has it (batch 17 step 18); one it does not see is taken to be able to fight.
            if (!KnownPlace.TrySpace(mover, foe, out CreatureLineOfEffect.Space space) || (KnownPlace.IsSeen(mover, foe) && !foe.CanTakeTurnActions()))
                continue;
            SubjectNumbers numbers = KnowledgeService.Numbers(mover, foe);
            ItemData weapon = numbers.MainWeapon;
            // A foe that shoots reaches every height alike: the height changes nothing against it.
            if (weapon != null && weapon.IsWeapon && weapon.IsRangedWeapon)
                continue;
            _foes.Add(new Foe
            {
                Creature = foe,
                Flies = AerialMovementRules.CanFly(foe.Stats),
                ReachSquares = numbers.MeleeReachSquares,
                MoveSquares = gm != null ? numbers.CurrentMoveSquares : 6,
                RoundDamage = AttackValue.ExpectedRoundDamage(foe, moverAc, mover, mover),
                SingleDamage = AttackValue.ExpectedSingleAttackDamage(foe, moverAc, mover, mover),
                BottomFeet = space.BottomFeet,
                HeightFeet = space.HeightFeet,
                Squares = KnownPlace.SquaresOf(space)
            });
        }
        _outOfReachFeet = LowestOutOfReachFeet();
    }

    /// <summary>The lowest height in 5-ft. steps, at most the ceiling's, above every ground foe's melee reach (-1: none).</summary>
    private int LowestOutOfReachFeet()
    {
        bool anyGroundFoe = false;
        for (int i = 0; i < _foes.Count; i++)
            if (!_foes[i].Flies)
                anyGroundFoe = true;
        if (!anyGroundFoe)
            return -1;
        for (int feet = VerticalGeometry.FeetPerSquare; feet <= _maxFeet; feet += VerticalGeometry.FeetPerSquare)
        {
            bool clear = true;
            for (int i = 0; i < _foes.Count && clear; i++)
                if (!_foes[i].Flies && ReachesVertically(_foes[i], feet))
                    clear = false;
            if (clear)
                return feet;
        }
        return -1;
    }

    /// <summary>
    /// Whether <paramref name="foe"/>'s melee reach covers a flier whose space's bottom is at <paramref name="feet"/>, from
    /// beneath it or beside it (DR10's vertical gap, with no horizontal distance: a creature may stand under a flier whose
    /// space does not meet its own, DR7).
    /// </summary>
    private bool ReachesVertically(Foe foe, int feet)
        => VerticalGeometry.VerticalGapSquares(foe.BottomFeet, foe.HeightFeet, feet, _moverHeightFeet) <= foe.ReachSquares;

    /// <summary>Whether the flier's melee attack reaches its focus from <paramref name="cell"/> at <paramref name="feet"/> (the shared reach test, DR10).</summary>
    public bool AttackReachesFrom(Vector2Int cell, int feet)
    {
        if (_focus == null || _focus.Stats == null || _focusSquares == null)
            return false;
        int d = VerticalGeometry.SpaceDistanceSquares(_mover.GetOccupiedSquaresAt(cell), feet, _moverHeightFeet,
            _focusSquares, _focusFeet, _focusHeightFeet, chebyshev: true);
        return _mover.CanMeleeAttackDistance(d);
    }

    /// <summary>
    /// The heights to weigh in <paramref name="cell"/>, reached along <paramref name="path"/> (the level route the move scorer
    /// found; empty or null for the flier's own square): at most <see cref="MaxCandidates"/>, each under the ceiling, in a
    /// space free at that height (SquareGrid.CanPlaceCreature) and reachable within the move's budget
    /// (AerialMovementRules.PlanFlight). The current height comes first and is always kept.
    /// </summary>
    public List<AiHeightOption> Options(Vector2Int cell, IList<Vector2Int> path)
    {
        var options = new List<AiHeightOption>(MaxCandidates);
        int current = _mover.ElevationFeet;
        Add(options, cell, path, current, "current", always: true);
        // No other height can be worth more where no foe's melee reaches the current height, it risks no fall, and it
        // strikes its focus from there or needs no reach (every other value is its own attack, the same or less, minus a
        // cost of 0 or more; Best keeps the current height on a tie): the climb plans are skipped (the soak's flier turns).
        AiHeightOption here = options[0];
        if (here.Exposure <= 0f && here.FallRisk <= 0f && (!MeleeOnly || _focus == null || here.AttackInReach))
            return options;
        Add(options, cell, path, 0, "ground", always: false);
        if (_outOfReachFeet >= 0)
            Add(options, cell, path, _outOfReachFeet, "out-of-reach", always: false);
        if (_focus != null)
        {
            int inReach = NearestInReachFeet(cell, current);
            if (inReach >= 0)
                Add(options, cell, path, inReach, "in-reach", always: false);
        }
        return options;
    }

    /// <summary>The height nearest <paramref name="current"/> (the lower one on a tie) from which the attack reaches the focus, or -1.</summary>
    private int NearestInReachFeet(Vector2Int cell, int current)
    {
        int best = -1;
        int bestGap = int.MaxValue;
        for (int feet = 0; feet <= Mathf.Max(_maxFeet, current); feet += VerticalGeometry.FeetPerSquare)
        {
            if (!AttackReachesFrom(cell, feet))
                continue;
            int gap = Mathf.Abs(feet - current);
            if (gap < bestGap)
            {
                best = feet;
                bestGap = gap;
            }
        }
        return best;
    }

    private void Add(List<AiHeightOption> options, Vector2Int cell, IList<Vector2Int> path, int feet, string kind, bool always)
    {
        for (int i = 0; i < options.Count; i++)
            if (options[i].Feet == feet)
                return;
        if (options.Count >= MaxCandidates)
            return;
        int cost = 0;
        int horizontal = 0;
        if (!always)
        {
            if (feet < 0 || feet > _maxFeet)
                return;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Grid != null
                && !gm.Grid.CanPlaceCreature(cell, _mover.GetVisualSquaresOccupied(), _mover, bottomFeet: feet))
                return;
            FlightPlan plan = AerialMovementRules.PlanFlight(_mover, _mover.GridPosition, path, _mover.ElevationFeet, feet);
            if (plan == null || !plan.Ok || plan.CostSquares > _budgetSquares)
                return;
            cost = plan.CostSquares;
            horizontal = plan.HorizontalSquares;
        }
        else if (path != null && path.Count > 0)
        {
            FlightPlan level = AerialMovementRules.PlanFlight(_mover, _mover.GridPosition, path, _mover.ElevationFeet, _mover.ElevationFeet);
            if (level != null && level.Ok)
            {
                cost = level.CostSquares;
                horizontal = level.HorizontalSquares;
            }
        }
        options.Add(Value(cell, feet, kind, cost, horizontal));
    }

    /// <summary>The value of ending the move in <paramref name="cell"/> at <paramref name="feet"/> (see the class summary).</summary>
    private AiHeightOption Value(Vector2Int cell, int feet, string kind, int costSquares, int horizontalSquares)
    {
        var o = new AiHeightOption { Feet = feet, Kind = kind, CostSquares = costSquares };
        o.AttackInReach = AttackReachesFrom(cell, feet);
        o.Own = o.AttackInReach || !MeleeOnly ? _ownSingle : 0f;

        // DMG p.20: an average or worse flier short of its minimum forward speed this turn lands if the movement it has left
        // covers the dive in its square (only a flier whose down angle is any can dive in place), else it stalls and falls
        // (FallingRules.LandsAtTurnEnd, StallsAtTurnEnd). A poor or clumsy flier aloft at its turn's end can never land in
        // place, so it stalls next turn unless it flies its minimum then, which no AI routine plans: its falling dice count
        // as the risk of holding that height (an AI estimate, DC10).
        int heldFeet = feet;
        if (feet > 0 && _minimumForwardFeet > 0f)
        {
            bool landsInPlace = _row.DownAngleDegrees >= 90;
            int forward = _mover.AerialFlight.ForwardSquaresThisTurn + horizontalSquares;
            if (forward * VerticalGeometry.FeetPerSquare < _minimumForwardFeet - 1e-3f)
            {
                int dive = AerialMovementRules.VerticalCostSquares(_mover, _row, cell, feet, 0);
                if (landsInPlace && _budgetSquares - costSquares >= dive)
                    o.Lands = true;
                else
                    o.FallRisk = FallingRules.DiceFor(feet) * 3.5f;
                heldFeet = 0;
            }
            else if (!landsInPlace)
                o.FallRisk = FallingRules.DiceFor(feet) * 3.5f;
        }
        o.Exposure = ExposureAt(cell, heldFeet);
        o.Value = o.Own - o.Exposure - o.FallRisk;
        return o;
    }

    /// <summary>
    /// The expected melee damage of the foes that can reach a flier in <paramref name="cell"/> at <paramref name="feet"/>
    /// before its next turn: a foe already in reach of that space where it stands (the shared 3D distance between the
    /// spaces, VerticalGeometry.SpaceDistanceSquares, DR10; batch 16 step 8 review) makes its full attack, one that must move
    /// first its single attack (PHB p.139), as far as a charge takes it (double its speed, PHB p.154; the straight line is
    /// not checked) and, for a foe that cannot fly, only when its reach covers the height from beneath or beside the flier;
    /// one that cannot get there nothing.
    /// </summary>
    private float ExposureAt(Vector2Int cell, int feet)
    {
        float total = 0f;
        List<Vector2Int> squares = _mover.GetOccupiedSquaresAt(cell);
        for (int i = 0; i < _foes.Count; i++)
        {
            Foe foe = _foes[i];
            int horizontal = SquareGridUtils.MinDistanceBetween(foe.Squares, squares, true);
            if (horizontal == int.MaxValue)
                continue;
            int reachNow = VerticalGeometry.SpaceDistanceSquares(foe.Squares, foe.BottomFeet, foe.HeightFeet, squares, feet, _moverHeightFeet, chebyshev: true);
            if (reachNow <= foe.ReachSquares)
                total += foe.RoundDamage;
            else if ((foe.Flies || ReachesVertically(foe, feet)) && horizontal <= 2 * foe.MoveSquares + foe.ReachSquares)
                total += foe.SingleDamage;
        }
        return total;
    }

    /// <summary>
    /// The best of <paramref name="options"/> (the first, the current height, on a tie; then the lower). A melee-only flier
    /// with a focus keeps only the heights it can strike from when any exists (it comes down to strike, DC10).
    /// </summary>
    public AiHeightOption Best(List<AiHeightOption> options)
    {
        bool restrict = MeleeOnly && _focus != null;
        bool anyInReach = false;
        if (restrict)
            for (int i = 0; i < options.Count; i++)
                if (options[i].AttackInReach)
                    anyInReach = true;
        int best = -1;
        for (int i = 0; i < options.Count; i++)
        {
            if (restrict && anyInReach && !options[i].AttackInReach)
                continue;
            if (best < 0)
            {
                best = i;
                continue;
            }
            AiHeightOption a = options[i];
            AiHeightOption b = options[best];
            if (a.Value > b.Value + 1e-4f || (Mathf.Abs(a.Value - b.Value) <= 1e-4f && b.Kind != "current" && a.Feet < b.Feet))
                best = i;
        }
        return best >= 0 ? options[best] : options[0];
    }

    /// <summary>The trace row's detail: every option weighed.</summary>
    public static string Describe(List<AiHeightOption> options)
    {
        var parts = new List<string>(options.Count);
        for (int i = 0; i < options.Count; i++)
            parts.Add(options[i].Describe());
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Whether <paramref name="attacker"/>'s melee attack can ever reach <paramref name="target"/> from some square (batch 16
    /// step 8, DC10's ground creature): true when it can fly, when both are on the ground, or when the vertical gap between
    /// their spaces (DR10) is within its reach from beneath; false for a flier held above its reach. At the height where the
    /// attacker has the target (batch 17 step 18); true when it has no idea.
    /// </summary>
    public static bool CanEverReachInMelee(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null || attacker.Stats == null || target.Stats == null)
            return false;
        if (!KnownPlace.TrySpace(attacker, target, out CreatureLineOfEffect.Space space) || (space.BottomFeet == 0 && attacker.ElevationFeet == 0))
            return true;
        if (AerialMovementRules.CanFly(attacker.Stats))
            return true;
        return VerticalGeometry.VerticalGapSquares(attacker.ElevationFeet, VerticalGeometry.HeightFeet(attacker), space.BottomFeet, space.HeightFeet) <= attacker.GetMeleeMaxAttackDistance();
    }
}
