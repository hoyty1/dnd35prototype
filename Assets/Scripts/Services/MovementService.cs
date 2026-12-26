using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The kinds of movement a creature may start (PHB p.143-144, p.154; MovementService.CanStartMovement). Batch 12 step 22.
/// </summary>
public enum MoveKind
{
    /// <summary>One move action (a standard action converted to a move counts).</summary>
    Move,
    /// <summary>Both move actions as one movement, up to double speed.</summary>
    DoubleMove,
    /// <summary>A full-round run, up to four times speed (PHB p.144).</summary>
    Run,
    /// <summary>A full-round withdraw, up to double speed; the start square provokes from no seen enemy (PHB p.143).</summary>
    Withdraw,
    /// <summary>A withdraw as a standard action, up to speed, by a creature limited to a single action (PHB p.144).</summary>
    RestrictedWithdraw,
    /// <summary>A 5-foot step (PHB p.144).</summary>
    FiveFootStep,
    /// <summary>A charge's movement (PHB p.154; the charge core's own rules decide its lane and target).</summary>
    Charge,
    /// <summary>A prone creature's crawl, 5 ft as a move action (PHB p.142-143; GameManager.ActionCore_Crawl, the crawl entry's executor). The step hooks
    /// read it; the crawl has its own legality (GameManager.IsValidCrawlDestination, CrawlActionExecutor.CanExecute), not <see cref="MovementService.CanStartMovement"/>.</summary>
    Crawl,
    /// <summary>5 ft as a full-round action by a creature too slow for one square (PHB p.163; <see cref="MinimumMoveRules"/>, batch 17 step 4b).</summary>
    MinimumMove
}

/// <summary>
/// What the move executor did with a movement request (GameManager.ExecuteMoveAction, batch 13 step 9): refused before its
/// first step (no path, <see cref="MovementService.CanStartMovement"/> or its action spend), with its reason and nothing
/// spent, or started and spent (D3, batch 13 step 10: a move stopped on the way stays spent); and whether the mover was
/// dropped on the way. An AI routine reads it and goes on to its next choice after a refusal.
/// </summary>
public sealed class MoveAttempt
{
    public bool Started;
    public bool Refused;
    public string Reason = string.Empty;
    /// <summary>With <see cref="Refused"/>: refused because no path was found (or the mover had nowhere to go), which is
    /// only a Debug.Log line; the other refusals are on the combat log.</summary>
    public bool NoPath;
    /// <summary>The mover was dropped (dead, dying or unconscious) on the way (ThreatSystem.IsMoverIncapacitated).</summary>
    public bool Incapacitated;
    /// <summary>The movement in squares the walk spent, up to where the mover stopped (GameManager.ExecuteMoveAction; a
    /// split move's second leg reads it, combat basics step 18). 0 for a refused move.</summary>
    public int SpentSquares;
}

/// <summary>
/// Owns reusable movement logic (grid validation, pathfinding, movement cost/range, AoO checks, and 5-foot-step rules).
/// GameManager delegates movement-specific calculations and execution helpers to this service.
/// </summary>
public class MovementService : MonoBehaviour
{
    [SerializeField] private SquareGrid _grid;

    private Func<List<CharacterController>> _allCharactersProvider;
    private readonly HashSet<Vector2Int> _difficultTerrainSquares = new HashSet<Vector2Int>();

    public void Initialize(SquareGrid grid, Func<List<CharacterController>> allCharactersProvider)
    {
        _grid = grid;
        _allCharactersProvider = allCharactersProvider;
    }

    public void SetGrid(SquareGrid grid)
    {
        _grid = grid;
    }

    public SquareGrid Grid => _grid;

    // ========== GRID / POSITION HELPERS ==========

    public bool ValidateGridPosition(Vector2Int position)
    {
        return _grid != null && _grid.GetCell(position) != null;
    }

    public bool IsPositionValid(Vector2Int position)
    {
        return ValidateGridPosition(position);
    }

    public CharacterController GetCharacterAtPosition(Vector2Int position, CharacterController ignore = null)
    {
        if (!ValidateGridPosition(position))
            return null;

        SquareCell cell = _grid.GetCell(position);
        if (cell == null || !cell.IsOccupied)
            return null;

        IReadOnlyList<CharacterController> occupants = cell.Occupants;
        for (int i = 0; i < occupants.Count; i++)
        {
            CharacterController occupant = occupants[i];
            if (occupant == null || occupant == ignore)
                continue;

            if (occupant.Stats == null || occupant.Stats.IsDead)
                continue;

            return occupant;
        }

        return null;
    }

    public bool IsSquareOccupied(Vector2Int position, CharacterController ignore = null)
    {
        return GetCharacterAtPosition(position, ignore) != null;
    }

    public bool IsPositionBlocked(Vector2Int position, int moverSizeSquares = 1, CharacterController mover = null)
    {
        if (!ValidateGridPosition(position))
            return true;

        if (_grid == null)
            return true;

        return !_grid.CanPlaceCreature(position, Mathf.Max(1, moverSizeSquares), mover);
    }

    public List<Vector2Int> GetAdjacentSquares(Vector2Int origin)
    {
        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(origin);
        return new List<Vector2Int>(neighbors);
    }

    public int CalculateDistance(Vector2Int from, Vector2Int to, bool chebyshev = false)
    {
        return chebyshev ? SquareGridUtils.GetChebyshevDistance(from, to) : SquareGridUtils.GetDistance(from, to);
    }

    public List<Vector2Int> GetSquaresInRange(Vector2Int origin, int range, bool includeOrigin = false)
    {
        var result = new List<Vector2Int>();
        if (_grid == null)
            return result;

        List<SquareCell> cells = _grid.GetCellsInRange(origin, Mathf.Max(0, range));
        for (int i = 0; i < cells.Count; i++)
        {
            SquareCell cell = cells[i];
            if (cell == null)
                continue;
            if (!includeOrigin && cell.Coords == origin)
                continue;

            result.Add(cell.Coords);
        }

        return result;
    }

    // ========== MOVEMENT RANGE / COST ==========

    /// <summary>
    /// The squares <paramref name="mover"/> may end a move in within <paramref name="maxRangeOverride"/> squares (its move
    /// range when negative): the PC's move highlight. With <paramref name="destinationElevationFeet"/> (batch 16 step 7,
    /// DC9: the height the PC chose with Up and Down) a square is kept when the move's estimated flight cost
    /// (<see cref="AerialMovementRules.FlightCostSquares"/> on the straight 5-10-5 count, the up or down angle over it,
    /// <see cref="AerialMovementRules.PlanFlight"/>'s rules) fits the budget and the mover's space fits there at that height
    /// (DR7: above or below another creature); the mover's own square too, for a climb or dive in place. The click plans the
    /// real route (<see cref="FindFlightPath"/>).
    /// </summary>
    public List<SquareCell> CalculateMovementRange(CharacterController mover, int maxRangeOverride = -1, int? destinationElevationFeet = null)
    {
        var reachable = new List<SquareCell>();
        if (_grid == null || mover == null || mover.Stats == null)
            return reachable;

        int movementRange = maxRangeOverride >= 0 ? maxRangeOverride : mover.Stats.MoveRange;
        movementRange = Mathf.Max(0, movementRange);
        bool flight = destinationElevationFeet.HasValue && destinationElevationFeet.Value != mover.ElevationFeet;
        if (flight)
        {
            int endFeet = destinationElevationFeet.Value;
            AerialMovementRules.ManeuverabilityRow row = AerialMovementRules.Table21(AerialMovementRules.EffectiveManeuverability(mover.Stats));
            int verticalSquares = Mathf.Abs(endFeet - mover.ElevationFeet) / VerticalGeometry.FeetPerSquare;
            bool climb = endFeet > mover.ElevationFeet;
            if (!AerialMovementRules.CanFly(mover.Stats) || (climb && endFeet > AerialMovementRules.MaxElevationFeet(mover)))
                return reachable;
            // A climb or dive in place (an up or down angle of "any").
            FlightPlan inPlace = AerialMovementRules.PlanFlight(mover, mover.GridPosition, null, mover.ElevationFeet, endFeet);
            if (inPlace.Ok && inPlace.CostSquares <= movementRange && IsValidMoveDestination(mover, mover.GridPosition, endFeet))
            {
                SquareCell own = _grid.GetCell(mover.GridPosition);
                if (own != null)
                    reachable.Add(own);
            }
            int owed = climb ? Mathf.CeilToInt(mover.AerialFlight.LevelFeetOwedBeforeClimb / (float)VerticalGeometry.FeetPerSquare - 1e-4f) : 0;
            List<SquareCell> flightCells = _grid.GetCellsInRange(mover.GridPosition, movementRange);
            for (int i = 0; i < flightCells.Count; i++)
            {
                SquareCell cell = flightCells[i];
                if (cell == null || cell.Coords == mover.GridPosition)
                    continue;
                int h = SquareGridUtils.GetDistance(mover.GridPosition, cell.Coords);
                bool angleOk = climb
                    ? AerialMovementRules.MaxClimbSquaresAfter(row, h - owed) >= verticalSquares && h > owed
                    : AerialMovementRules.MaxDiveSquaresOver(row, h) >= verticalSquares;
                if (!angleOk)
                    continue;
                if (AerialMovementRules.FlightCostSquares(row, h, climb ? verticalSquares : 0, climb ? 0 : verticalSquares) > movementRange)
                    continue;
                if (!IsValidMoveDestination(mover, cell.Coords, endFeet))
                    continue;
                if (SquareGridUtils.IsCellBlockedByWall(mover, cell.Coords))
                    continue;
                reachable.Add(cell);
            }
            return reachable;
        }

        List<SquareCell> cells = _grid.GetCellsInRange(mover.GridPosition, movementRange);
        for (int i = 0; i < cells.Count; i++)
        {
            SquareCell cell = cells[i];
            if (cell == null || cell.Coords == mover.GridPosition)
                continue;

            if (!IsValidMoveDestination(mover, cell.Coords))
                continue;

            // An intact Wall of Ice or Wall of Force square blocks movement (breached ice allows passage; GRID-013); an
            // incorporeal mover passes the ice (MovementTerrain, owner interpretation 2026-10-29).
            if (SquareGridUtils.IsCellBlockedByWall(mover, cell.Coords))
                continue;

            reachable.Add(cell);
        }

        return reachable;
    }

    public int GetMovementCost(Vector2Int start, List<Vector2Int> path)
    {
        if (path == null || path.Count == 0)
            return 0;

        // The one path cost (diagonals, difficult terrain, barriers; SquareGridUtils.StepCost, GRID-013).
        return SquareGridUtils.CalculatePathCost(start, path);
    }

    /// <summary>
    /// Whether <paramref name="mover"/> may end a move with its footprint based at <paramref name="destination"/>:
    /// on the grid and not sharing a square with a living creature (PHB p.148), except that a swarm may end in
    /// any creature's square (MM p.316). The same rule <see cref="FindPath(CharacterController, Vector2Int, bool, int?, bool, bool, bool)"/>
    /// applies to the path's last node, so the PC highlight and click check agree with the AI's paths (GRID-001).
    /// </summary>
    public bool IsValidMoveDestination(CharacterController mover, Vector2Int destination, int? destinationElevationFeet = null)
    {
        if (_grid == null || mover == null || mover.Stats == null)
            return false;

        // A destination square at the mover's own height, or at the height it chose (batch 16 step 7, DR7).
        bool moverIsSwarm = mover.Stats.IsSwarm;
        return _grid.CanTraversePathNode(
            destination,
            mover.GetVisualSquaresOccupied(),
            mover,
            isDestinationNode: true,
            allowThroughAllies: true,
            allowThroughEnemies: moverIsSwarm,
            allowDestinationEnemyOverlap: moverIsSwarm,
            moverBottomFeet: destinationElevationFeet);
    }

    /// <summary>
    /// The route and the heights of a move of <paramref name="mover"/> to <paramref name="destination"/> ending with the bottom
    /// of its space at <paramref name="destinationFeet"/> (batch 16 step 7, R12, DC9; one rule for the PC's click, the AI and
    /// a scripted move). The route is the A* route (at the higher of the start and end heights over the way, the end at
    /// its own; <see cref="SquareGrid.FindPathAoOAware"/>), the heights are <see cref="AerialMovementRules.PlanFlight"/>'s,
    /// every square of the route is checked at its planned height (DR7), and the move must fit
    /// <paramref name="maxRange"/> at the flight's cost. The destination may be the mover's own square: a climb or dive in
    /// place (an empty route). The attacks of opportunity are those of the route at its heights (a climb or dive leaves the
    /// squares it held at the old height: <see cref="ThreatSystem.AnalyzePathForAoOs"/>). Null result path: refused, with
    /// <paramref name="plan"/>'s <see cref="FlightPlan.Refusal"/> (or "no valid path"). <paramref name="attackers"/> as for <see cref="OpenMoveSearch"/>.
    /// </summary>
    public AoOPathResult FindFlightPath(CharacterController mover, Vector2Int destination, int destinationFeet, int maxRange, bool avoidThreats,
        bool suppressFirstSquareAoO, out FlightPlan plan, List<CharacterController> attackers = null)
    {
        plan = null;
        var result = new AoOPathResult();
        if (_grid == null || mover == null || mover.Stats == null)
            return result;
        int startFeet = mover.ElevationFeet;
        Vector2Int start = mover.GridPosition;
        List<CharacterController> all = attackers ?? AllCharacters();

        if (destination == start)
        {
            plan = AerialMovementRules.PlanFlight(mover, start, null, startFeet, destinationFeet);
            if (!plan.Ok)
                return result;
            if (plan.CostSquares > maxRange)
                return Refused(plan, result, "the climb or dive costs " + plan.CostSquares * 5 + " ft., more than the " + maxRange * 5 + " ft. this move allows");
            if (!IsValidMoveDestination(mover, start, destinationFeet))
                return Refused(plan, result, "another creature's space is there at " + destinationFeet + " ft.");
            var inPlace = new List<Vector2Int> { start };
            result.Path = new List<Vector2Int>();
            result.ProvokedAoOs = ThreatSystem.AnalyzePathForAoOs(mover, inPlace, all, suppressFirstSquareAoO, null, plan.ElevationsFeet.Count > 0 ? plan.ElevationsFeet : new List<int> { destinationFeet });
            return result;
        }

        HashSet<Vector2Int> threatened = avoidThreats ? ThreatSystem.GetSquaresThreatenedByEnemies(mover, all) : null;
        bool swarm = mover.Stats.IsSwarm;
        int routeFeet = Mathf.Max(startFeet, destinationFeet);
        AoOPathResult route = _grid.FindPathAoOAware(start, destination, threatened, Mathf.Max(1, maxRange), mover.GetVisualSquaresOccupied(), mover,
            allowThroughAllies: true, allowThroughEnemies: swarm, allowDestinationEnemyOverlap: swarm,
            moverBottomFeet: routeFeet, destinationBottomFeet: destinationFeet);
        if (threatened != null && threatened.Count > 0 && !EndsAt(route, destination))
        {
            AoOPathResult direct = _grid.FindPathAoOAware(start, destination, null, Mathf.Max(1, maxRange), mover.GetVisualSquaresOccupied(), mover,
                allowThroughAllies: true, allowThroughEnemies: swarm, allowDestinationEnemyOverlap: swarm,
                moverBottomFeet: routeFeet, destinationBottomFeet: destinationFeet);
            if (EndsAt(direct, destination))
                route = direct;
        }
        if (route == null || !EndsAt(route, destination))
        {
            plan = new FlightPlan { StartFeet = startFeet, EndFeet = destinationFeet }.Refuse("no valid path");
            return result;
        }

        plan = AerialMovementRules.PlanFlight(mover, start, route.Path, startFeet, destinationFeet);
        if (!plan.Ok)
            return result;
        if (plan.CostSquares > maxRange)
            return Refused(plan, result, "the flight costs " + plan.CostSquares * 5 + " ft., more than the " + maxRange * 5 + " ft. this move allows");
        for (int i = 0; i < route.Path.Count; i++)
        {
            bool last = i == route.Path.Count - 1;
            if (!_grid.CanTraversePathNode(route.Path[i], mover.GetVisualSquaresOccupied(), mover, last, true, swarm, swarm, plan.ElevationsFeet[i]))
                return Refused(plan, result, "another creature's space is in the way at " + plan.ElevationsFeet[i] + " ft.");
        }

        result.Path = route.Path;
        result.ProvokedAoOs = ThreatSystem.AnalyzePathForAoOs(mover, route.Path, all, suppressFirstSquareAoO, null, plan.ElevationsFeet);
        return result;
    }

    /// <summary>
    /// The run of <paramref name="mover"/> to <paramref name="destination"/> (combat basics step 13, CMB-202, R5, R11; one
    /// rule for the PC's click, the AI and a scripted run): a straight line at the mover's own height (a climb or dive would
    /// bend it, so a flier runs level; MM p.312). The steps walked are the charge's straight path
    /// (<see cref="SquareGridUtils.GetStraightLinePath"/>); every square a line between the starting and ending spaces passes
    /// through (<see cref="SquareGridUtils.GetSquaresCoveredBySweptSpace"/>, the charge's and cover's line test), the
    /// starting space included, must neither block nor slow this mover (<see cref="MovementTerrain.Classify"/>: no run across
    /// difficult terrain, PHB p.144, p.148, as the charge's delegated RAW reading of 2026-10-29 has it) and lie in no fog,
    /// cloud or sleet that hides what is beyond 5 ft. (<see cref="RunRules.IsSightObscuredAt"/>: it cannot see where it is
    /// going, PHB p.144); every step must be
    /// open to it at its height (allies may be passed, PHB p.148) and the last one a legal end; and the line's cost
    /// (<see cref="AerialMovementRules.PlanFlight"/> at level height, the route's 5-10-5 count) must fit
    /// <paramref name="maxRange"/>. The attacks of opportunity are those of the line (a run provokes as movement, PHB p.137).
    /// Null result path: refused, with <paramref name="refusal"/>. <paramref name="attackers"/> as for <see cref="OpenMoveSearch"/>.
    /// </summary>
    public AoOPathResult FindRunPath(CharacterController mover, Vector2Int destination, int maxRange, out string refusal, List<CharacterController> attackers = null)
    {
        refusal = null;
        var result = new AoOPathResult();
        if (_grid == null || mover == null || mover.Stats == null)
        {
            refusal = "no active character";
            return result;
        }
        Vector2Int start = mover.GridPosition;
        if (destination == start)
        {
            refusal = "a run goes somewhere";
            return result;
        }
        if (_grid.GetCell(destination) == null)
        {
            refusal = "off the grid";
            return result;
        }

        int size = Mathf.Max(1, mover.GetVisualSquaresOccupied());
        List<Vector2Int> covered = SquareGridUtils.GetSquaresCoveredBySweptSpace(start, destination, size);
        // It cannot see where it is going through a fog, cloud, sleet or darkness on its starting space or its line (PHB p.144;
        // RunRules.IsSightObscuredAt, delegated RAW reading 2026-12-20). Asked before the ground, so that a fog is named as
        // what it is; it stops the creatures that fog does not slow too (Freedom of Movement gives no sight, DR29).
        List<PersistentAreaEffect> zones = AreaEffectManager.Instance != null ? AreaEffectManager.Instance.GetAllAreaEffects() : null;
        for (int i = 0; (LightField.CanHide || (zones != null && zones.Count > 0)) && i < covered.Count; i++)
        {
            if (RunRules.IsSightObscuredAt(mover, covered[i], zones, out string obscurer))
            {
                refusal = obscurer + " hides where it is going (no run, PHB p.144)";
                return result;
            }
        }
        for (int i = 0; i < covered.Count; i++)
        {
            if (MovementTerrain.Classify(mover, covered[i], out string hindrance) != SquareHindrance.None)
            {
                refusal = hindrance + " is on the straight line (no run across it, PHB p.144)";
                return result;
            }
        }

        int feet = mover.ElevationFeet;
        bool swarm = mover.Stats.IsSwarm;
        List<Vector2Int> line = SquareGridUtils.GetStraightLinePath(start, destination);
        Vector2Int prev = start;
        for (int i = 0; i < line.Count; i++)
        {
            bool last = i == line.Count - 1;
            if (SquareGridUtils.IsStepBlockedByBarrier(mover, prev, line[i]))
            {
                refusal = "a barrier is on the straight line";
                return result;
            }
            if (!_grid.CanTraversePathNode(line[i], size, mover, last, true, swarm, swarm, feet))
            {
                refusal = last ? "it cannot end its run there" : "another creature's space is on the straight line";
                return result;
            }
            prev = line[i];
        }

        FlightPlan plan = AerialMovementRules.PlanFlight(mover, start, line, feet, feet);
        if (plan == null || !plan.Ok)
        {
            refusal = plan != null && !string.IsNullOrEmpty(plan.Refusal) ? plan.Refusal : "no valid path";
            return result;
        }
        if (plan.CostSquares > maxRange)
        {
            refusal = "the straight line costs " + plan.CostSquares * 5 + " ft., more than the " + Mathf.Max(0, maxRange) * 5 + " ft. this run allows";
            return result;
        }

        List<CharacterController> all = attackers ?? AllCharacters();
        result.Path = line;
        result.ProvokedAoOs = ThreatSystem.AnalyzePathForAoOs(mover, line, all, false, null, feet > 0 ? plan.ElevationsFeet : null);
        return result;
    }

    private static AoOPathResult Refused(FlightPlan plan, AoOPathResult result, string reason)
    {
        plan.Refuse(reason);
        result.Path = null;
        return result;
    }

    // ========== PATHFINDING ==========

    public AoOPathResult FindPath(
        CharacterController mover,
        Vector2Int destination,
        bool avoidThreats = true,
        int? maxRangeOverride = null,
        bool allowThroughAllies = true,
        bool allowThroughEnemies = false,
        bool suppressFirstSquareAoO = false,
        List<CharacterController> attackers = null)
        => OpenMoveSearch(mover, avoidThreats, maxRangeOverride, allowThroughAllies, allowThroughEnemies, suppressFirstSquareAoO, attackers)
            .FindPath(destination);

    /// <summary>
    /// The one search behind <see cref="FindPath(CharacterController, Vector2Int, bool, int?, bool, bool, bool)"/>, for a
    /// decision that weighs many squares from where <paramref name="mover"/> stands (<see cref="MoveSearch"/>: the same
    /// answers, the board read once). Keep it inside the decision: it does not see a change made after it was opened.
    /// <para><paramref name="attackers"/>: the creatures whose attacks of opportunity the paths report; null for everybody, as
    /// the rules have it. A creature that weighs where to go hands over those it sees (KnowledgeService.RulesRoster): the move
    /// itself finds its path again with everybody, so one left out here still strikes (batch 17 step 18).</para>
    /// </summary>
    public MoveSearch OpenMoveSearch(
        CharacterController mover,
        bool avoidThreats = true,
        int? maxRangeOverride = null,
        bool allowThroughAllies = true,
        bool allowThroughEnemies = false,
        bool suppressFirstSquareAoO = false,
        List<CharacterController> attackers = null)
    {
        if (_grid == null || mover == null || mover.Stats == null)
            return MoveSearch.None;

        int maxRange = Mathf.Max(1, maxRangeOverride ?? mover.Stats.MoveRange);
        bool moverIsSwarm = mover.Stats.IsSwarm;

        // avoidThreats only makes the A* prefer routes that leave fewer threatened squares (the PC click
        // path asks for it), and falls back to the direct route when the detour would stop short. Either way
        // the caller's range, the pass-through flags and the Withdraw first-square rule apply exactly as for
        // the AI movers, which pass avoidThreats: false (GRID-001).
        List<CharacterController> all = attackers ?? AllCharacters();
        HashSet<Vector2Int> threatenedSquares = avoidThreats ? ThreatSystem.GetSquaresThreatenedByEnemies(mover, all) : null;
        return new MoveSearch(_grid, mover, threatenedSquares, maxRange, allowThroughAllies, allowThroughEnemies || moverIsSwarm,
            moverIsSwarm, suppressFirstSquareAoO, all);
    }

    private List<CharacterController> AllCharacters()
        => _allCharactersProvider != null ? _allCharactersProvider.Invoke() : new List<CharacterController>();

    public AoOPathResult FindPath(
        CharacterController mover,
        Vector2Int destination,
        HashSet<Vector2Int> threatenedSquares,
        int maxRangeOverride,
        bool allowThroughAllies = true,
        bool allowThroughEnemies = false,
        bool allowDestinationEnemyOverlap = false,
        bool suppressFirstSquareAoO = false)
        => new MoveSearch(_grid, mover, threatenedSquares, Mathf.Max(1, maxRangeOverride), allowThroughAllies, allowThroughEnemies,
            allowDestinationEnemyOverlap, suppressFirstSquareAoO, AllCharacters()).FindPath(destination);

    /// <summary>
    /// The path of a tumbling move (combat basics step 14, CMB-027; PHB p.84) to <paramref name="destination"/> within
    /// <paramref name="maxRange"/> squares: the ordinary path when it reaches the destination, else one that passes through
    /// enemies' spaces (never ending in one), which the move's checks through them then decide
    /// (GameManager.ResolveMovementAoOsBeforeStep, TumbleRules). The PC's click and preview and a scripted Tumble step use
    /// it; the AI's tumble keeps its ordinary path (D3). <paramref name="attackers"/> as for <see cref="OpenMoveSearch"/>.
    /// </summary>
    public AoOPathResult FindTumblePath(CharacterController mover, Vector2Int destination, bool avoidThreats, int maxRange, List<CharacterController> attackers = null)
    {
        AoOPathResult plain = FindPath(mover, destination, avoidThreats, maxRange, attackers: attackers);
        if (EndsAt(plain, destination))
            return plain;
        AoOPathResult through = FindPath(mover, destination, avoidThreats, maxRange, allowThroughAllies: true, allowThroughEnemies: true, attackers: attackers);
        // A creature that fills its space cannot be tumbled past (PHB p.148, the gelatinous cube): no route through one.
        if (EndsAt(through, destination) && TumbleRules.PathEntersUnpassableSpace(mover, through.Path))
            return plain;
        return EndsAt(through, destination) ? through : plain;
    }

    private static bool EndsAt(AoOPathResult result, Vector2Int destination) => MoveSearch.EndsAt(result, destination);

    // ========== ATTACKS OF OPPORTUNITY ==========

    public List<AoOThreatInfo> CheckForAoO(CharacterController mover, List<Vector2Int> path, bool suppressFirstSquareAoO = false)
    {
        if (mover == null)
            return new List<AoOThreatInfo>();

        List<CharacterController> allCharacters = _allCharactersProvider != null
            ? _allCharactersProvider.Invoke()
            : new List<CharacterController>();

        return ThreatSystem.AnalyzePathForAoOs(mover, path, allCharacters, suppressFirstSquareAoO);
    }

    public CombatResult TriggerAoO(CharacterController threatener, CharacterController target)
    {
        if (threatener == null || target == null)
            return null;

        if (threatener.Stats == null || threatener.Stats.IsDead)
            return null;

        if (!ThreatSystem.CanMakeAoOAgainst(threatener, target))
            return null;

        return ThreatSystem.ExecuteAoO(threatener, target, isFromMovement: true);
    }

    // ========== MOVEMENT EXECUTION ==========

    /// <summary>
    /// Moves <paramref name="mover"/> along <paramref name="path"/> (CharacterController.MoveAlongPath).
    /// <paramref name="allowThroughEnemies"/> lets it pass an opponent's space short of the destination: the overrun
    /// (through MoveAlongPath) and the charge past a helpless opponent (PHB p.154; GameManager.ExecuteCharge, CMB-199) set it.
    /// </summary>
    public IEnumerator ExecuteMovement(CharacterController mover, List<Vector2Int> path, float secondsPerStep, bool markAsMoved = true, bool lastStepIsDestination = true,
        MoveKind kind = MoveKind.Move, bool allowThroughEnemies = false, IList<int> elevationsFeet = null)
    {
        if (mover == null || path == null || path.Count == 0)
            yield break;

        yield return mover.MoveAlongPath(path, secondsPerStep, markAsMoved, lastStepIsDestination, allowThroughEnemies, kind, elevationsFeet);
    }

    // ========== MOVEMENT STEP HOOKS (batch 12 step 23; GRID-018) ==========

    /// <summary>
    /// The rules that run on every square of a creature's own movement (<see cref="IMovementStepHook"/>), in order:
    /// the halt of a mover held in place or down (before and after the step), Grease's Balance check (before the step),
    /// the Wall of Ice breach, zone entry and leaving an Invisibility Sphere (after it). Static, so a mover with
    /// no GameManager or MovementService runs the same list.
    /// </summary>
    private static readonly List<IMovementStepHook> StepHooks = new List<IMovementStepHook>
    {
        new MovementHaltStepHook(),
        new GreaseStepHook(),
        new WallOfIceBreachStepHook(),
        new AreaZoneEntryStepHook(),
        new InvisibilitySphereStepHook()
    };

    /// <summary>Adds a per-step movement rule (run after the built-in ones). Registering the same instance twice is ignored.</summary>
    public static void RegisterStepHook(IMovementStepHook hook)
    {
        if (hook != null && !StepHooks.Contains(hook))
            StepHooks.Add(hook);
    }

    /// <summary>Removes a per-step movement rule added by <see cref="RegisterStepHook"/> (a static test's probe).</summary>
    public static void UnregisterStepHook(IMovementStepHook hook)
    {
        if (hook != null)
            StepHooks.Remove(hook);
    }

    /// <summary>Runs every hook's <see cref="IMovementStepHook.BeforeStep"/>; true when one refuses the step.</summary>
    public static bool RunBeforeStepHooks(CharacterController actor, Vector2Int from, Vector2Int to, MoveKind kind)
    {
        bool stop = false;
        for (int i = 0; i < StepHooks.Count && !stop; i++)
            StepHooks[i].BeforeStep(actor, from, to, kind, ref stop);
        return stop;
    }

    /// <summary>
    /// Whether the step from <paramref name="from"/> into <paramref name="to"/> is refused before it is taken: a barrier
    /// blocks it (<see cref="SquareGridUtils.IsStepBlockedByBarrier"/>) or a step hook refuses it
    /// (<see cref="RunBeforeStepHooks"/>: the mover is held or down, Grease's Balance check failed). Every mover asks it
    /// before the step's attacks of opportunity resolve, so a creature that cannot leave its square provokes none
    /// (PHB p.137: moving out of a threatened square provokes), and the step executor asks it again (the Balance check is
    /// kept for the round, so the second ask rolls nothing).
    /// </summary>
    public static bool IsStepRefused(CharacterController actor, Vector2Int from, Vector2Int to, MoveKind kind)
        => SquareGridUtils.IsStepBlockedByBarrier(actor, from, to) || RunBeforeStepHooks(actor, from, to, kind);

    /// <summary>
    /// Why <paramref name="actor"/> may take no further step of this movement (null: it may): prone (except in a crawl,
    /// PHB p.142-143), pinned (PHB p.156), held by a condition that prevents movement, held in a web (PHB p.301) or
    /// grappled by Black Tentacles (PHB p.228). The mid-move form of <see cref="CanStartMovement"/>'s state rules, read
    /// by <see cref="MovementHaltStepHook"/>. A grappler's own move of the grapple is not refused here (PHB p.157).
    /// </summary>
    public static string StepHaltReason(CharacterController actor, MoveKind kind)
    {
        if (actor == null || actor.Stats == null)
            return null;
        if (kind != MoveKind.Crawl && actor.HasCondition(CombatConditionType.Prone))
            return "prone";
        if (actor.HasCondition(CombatConditionType.Pinned))
            return "pinned";
        if (actor.Stats.MovementBlockedByCondition)
            return "held by a condition";
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsEntangledByWeb(actor))
            return "held in a web";
        if (BlackTentaclesAreaEffect.IsCharacterGrappledByAnyTentacles(actor))
            return "grappled by the tentacles";
        return null;
    }

    /// <summary>Runs every hook's <see cref="IMovementStepHook.OnStep"/>; true when one ends the movement here.</summary>
    public static bool RunAfterStepHooks(CharacterController actor, Vector2Int from, Vector2Int to, MoveKind kind)
    {
        bool stop = false;
        // Every hook runs (the zone entry after a breach's damage), whatever an earlier one decided.
        for (int i = 0; i < StepHooks.Count; i++)
            StepHooks[i].OnStep(actor, from, to, kind, ref stop);
        return stop;
    }

    public bool CanTake5FootStep(CharacterController character, out string reason)
    {
        // The shared movement legality (CanStartMovement, batch 12 step 22): the PC 5-ft button and the AI's steps alike.
        Legality legal = CanStartMovement(character, MoveKind.FiveFootStep, 1);
        if (!legal.Ok)
        {
            reason = legal.Reason;
            return false;
        }

        reason = string.Empty;
        List<Vector2Int> adjacent = GetAdjacentSquares(character.GridPosition);
        for (int i = 0; i < adjacent.Count; i++)
        {
            if (IsValidFiveFootStepDestination(character, adjacent[i]))
                return true;
        }

        reason = "No valid adjacent square";
        return false;
    }

    public bool CanTake5FootStep(CharacterController character, Vector2Int destination)
    {
        if (!CanStartMovement(character, MoveKind.FiveFootStep, 1).Ok)
            return false;

        return IsValidFiveFootStepDestination(character, destination);
    }

    /// <summary>A square for a 5-foot step: next to the creature, open, and no fog or bad ground there or where it stands
    /// (PHB p.144; <see cref="MovementTerrain.FogStepRefusal"/>).</summary>
    private bool IsValidFiveFootStepDestination(CharacterController character, Vector2Int destination)
        => IsValidAdjacentStepDestination(character, destination, disallowDifficultTerrain: true)
           && MovementTerrain.FogStepRefusal(character, destination) == null;

    // ========== MOVEMENT LEGALITY (batch 12 step 22; GRID-019, GRID-022) ==========

    /// <summary>
    /// The one movement legality check for every mover, PC or NPC (PHB p.143-144): may <paramref name="actor"/> start a
    /// movement of this <paramref name="kind"/> covering <paramref name="squares"/> squares (0 or less: any distance within
    /// the kind's budget)? Pure: no dice, no log, no action spent. The PC buttons (Move, Withdraw, 5-Foot Step), the
    /// move executor of both sides (GameManager.ExecuteMoveAction), the AI's 5-foot steps and withdraws and
    /// the compulsion controllers all ask it.
    /// <list type="bullet">
    /// <item>No movement while prone (stand up or crawl first, PHB p.142-143), grappling or pinned (only the grapple's own
    /// move, PHB p.156-157), held by a condition that prevents movement, or with no speed left this turn (a web).</item>
    /// <item>A 5-foot step: not in a round with any other movement, only one, not with a speed of 5 ft or less, and not
    /// while blinded or in a fog (PHB p.144, p.304; <see cref="MovementTerrain.FogStepRefusal"/>). Any other movement: not after a 5-foot step (PHB p.144; p.143 for the withdraw).</item>
    /// <item>Withdraw: a full-round action, double speed, not while blinded (PHB p.143). Restricted Withdraw: a creature
    /// limited to a single action (<see cref="ActionEconomy.SingleActionOnly"/>: slowed, disabled, staggered) withdraws as
    /// a standard action, up to its speed (PHB p.144); <see cref="WithdrawKindFor"/> picks the kind.</item>
    /// <item>A creature limited to a move action (<see cref="ActionEconomy.MoveActionOnly"/>, nauseated) may move, but
    /// never double move, run, withdraw or charge; a single-action creature never double moves or runs.</item>
    /// <item>No run or charge while entangled (PHB p.309), fatigued (p.308) or exhausted; a run covers four times the
    /// speed, three times in heavy armor or with a heavy load (<see cref="RunMultiplier"/>, PHB p.144, p.162).</item>
    /// <item>A charge takes the charge core's action rule (<see cref="ChargeRules.HasChargeAction"/>, D2): a full-round
    /// action at double speed, or a partial charge at speed. ChargeCore.CanCharge asks this check for the charge's
    /// movement; its lane, target and attack stay the charge core's.</item>
    /// <item>The 5-foot full-round move of a creature too slow for one square (PHB p.163): <see cref="MinimumMoveRules"/>.</item>
    /// <item>With <paramref name="actionPaid"/> (an ordinary move only): the move's action is already paid, so the action
    /// check is skipped: the second leg of a split move (Spring Attack, Shot on the Run; combat basics step 18), whose move
    /// action the first leg spent. Every other bar holds.</item>
    /// </list>
    /// </summary>
    public static Legality CanStartMovement(CharacterController actor, MoveKind kind, int squares = 0, bool actionPaid = false)
    {
        if (actor == null || actor.Stats == null || actor.Actions == null)
            return Legality.Refused("No active character");

        ActionEconomy actions = actor.Actions;
        bool step = kind == MoveKind.FiveFootStep;
        bool withdraw = kind == MoveKind.Withdraw || kind == MoveKind.RestrictedWithdraw;

        // A disabled creature whose strenuous act will leave it dying takes nothing further this turn (PHB p.145).
        if (actions.NoFurtherActions)
            return Legality.Refused(actions.NoFurtherActionsReason ?? "Acting while disabled has spent this turn");

        if (actor.HasCondition(CombatConditionType.Prone))
            return Legality.Refused(step ? "Cannot 5-foot step while prone" : "Stand up first");

        if (actor.HasCondition(CombatConditionType.Pinned))
            return Legality.Refused(step ? "Cannot 5-foot step while pinned" : withdraw ? "Pinned creatures cannot withdraw" : "Pinned: grapple escape only");

        if (actor.IsGrappling())
            return Legality.Refused(step ? "Cannot 5-foot step while grappled" : withdraw ? "Cannot withdraw while grappled" : "Grappling: only the grapple's own move");

        if (actor.Stats.MovementBlockedByCondition)
            return Legality.Refused("Movement blocked by condition");

        // Insect Plague's locust swarms stay where they were summoned (PHB p.244; batch 15 step 18 review, SPL-136): no
        // voluntary movement of any kind, whoever runs the swarm's turn.
        GameManager stationaryGm = GameManager.Instance;
        if (stationaryGm != null && stationaryGm.IsStationarySummon(actor))
            return Legality.Refused("Stays where it was summoned (Insect Plague, PHB p.244)");

        // A failed Balance check in grease: the creature cannot move that round (PHB p.237, D12), so no action is spent.
        if (GreaseAreaEffect.FailedBalanceInAnyGreaseThisRound(actor))
            return Legality.Refused("Failed a Balance check in grease: cannot move this round");

        // A creature above the ground that is not flying moves only up or down: Levitate gives no movement across the
        // ground (PHB p.248; its clamber along a wall or ceiling is SPL-360), and one that can neither fly nor levitate
        // falls first (FallingRules, DR13). Batch 16 step 6 review.
        if (actor.ElevationFeet > 0 && !AerialMovementRules.IsFlying(actor))
            return Legality.Refused("Above the ground without flying: only up or down (Levitate, PHB p.248)");

        if (kind == MoveKind.MinimumMove)
        {
            // A full-round action (PHB p.163) of a creature that may move, but not one square: asked before the speed, which
            // may be rounded down to nothing. What holds a creature in place holds it here too.
            string held = StepHaltReason(actor, kind);
            if (held != null)
                return Legality.Refused("Cannot move: " + held);
            if (actor.HasTakenFiveFootStep)
                return Legality.Refused("Cannot move after a 5-foot step");
            if (actions.MoveActionOnly || actions.SingleActionOnly || !actions.HasFullRoundAction)
                return Legality.Refused("Requires a full-round action");
            if (squares > 1)
                return Legality.Refused("This move covers one square");
            return MinimumMoveRules.IsTooSlow(actor) ? Legality.Allowed() : Legality.Refused("Fast enough for an ordinary move");
        }

        int speed = SingleMoveBudgetSquares(actor);
        if (speed <= 0)
            return Legality.Refused("Cannot move this turn");

        if (step)
        {
            if (actor.HasMovedThisTurn)
                return Legality.Refused("Already moved this turn");
            if (actor.HasTakenFiveFootStep)
                return Legality.Refused("Already used 5-foot step this turn");
            if (speed <= 1)
                return Legality.Refused("A speed of 5 ft or less allows no 5-foot step");
            if (squares > 1)
                return Legality.Refused("A 5-foot step moves one square");
            // Not while blinded, nor out of a fog or a dark square (PHB p.144, p.163, p.304; batch 17 step 4b, DR22); a fogged destination is
            // CanTake5FootStep's.
            string unseen = MovementTerrain.FogStepRefusal(actor);
            if (unseen != null)
                return Legality.Refused(unseen);
            return Legality.Allowed();
        }

        if (actor.HasTakenFiveFootStep)
            return Legality.Refused(withdraw ? "Cannot withdraw after a 5-foot step" : "Cannot move after a 5-foot step");

        int budget;
        switch (kind)
        {
            case MoveKind.Move:
                if (!actionPaid && !actions.HasMoveAction && !actions.CanConvertStandardToMove)
                    return Legality.Refused("No move action available");
                budget = speed;
                break;

            case MoveKind.DoubleMove:
            case MoveKind.Run:
            {
                string name = kind == MoveKind.Run ? "run" : "double move";
                if (actions.MoveActionOnly)
                    return Legality.Refused("Limited to a move action: no " + name);
                if (actions.SingleActionOnly)
                    return Legality.Refused("Limited to a single action: no " + name);
                if (!actions.HasFullRoundAction)
                    return Legality.Refused(kind == MoveKind.Run ? "Requires a full-round action" : "Requires both move actions");
                // Entangled (PHB p.309), fatigued (p.308) or exhausted creatures cannot run; the charge refuses them too.
                if (kind == MoveKind.Run && actor.Stats.CannotRunOrCharge)
                    return Legality.Refused(RunOrChargeRefusal(actor, "run"));
                // The subject of a fly spell can charge but not run (PHB p.232) while it moves by the spell's flight.
                if (kind == MoveKind.Run && !AerialMovementRules.CanRunInCurrentMode(actor))
                    return Legality.Refused("A fly spell's subject cannot run (PHB p.232)");
                // No run when it cannot see where it is going, nor during the rest after running to its limit (PHB p.144;
                // combat basics step 13, RunRules).
                if (kind == MoveKind.Run)
                {
                    string runRefusal = RunRules.StartRefusal(actor);
                    if (runRefusal != null)
                        return Legality.Refused(runRefusal);
                }
                budget = kind == MoveKind.Run ? speed * RunMultiplier(actor) : speed * 2;
                break;
            }

            case MoveKind.Withdraw:
            case MoveKind.RestrictedWithdraw:
                if (SightRules.IsBlind(actor))
                    return Legality.Refused("Cannot withdraw while blinded");
                if (SightRules.IsBlindedByDarkness(actor))
                    return Legality.Refused("Cannot withdraw in the dark: it is in effect blinded (PHB p.143, DMG p.302)");
                if (actions.MoveActionOnly)
                    return Legality.Refused("Limited to a move action: no withdraw");
                if (kind == MoveKind.Withdraw)
                {
                    if (actions.SingleActionOnly)
                        return Legality.Refused("Limited to a single action: only a Restricted Withdraw (standard action, speed)");
                    if (!actions.HasFullRoundAction)
                        return Legality.Refused("Requires a full-round action");
                    // The rest after running to its limit bars only the run (RunRules.StartRefusal; delegated RAW reading
                    // 2026-12-20): a withdraw covers two moves at normal speed, no faster than a normal move action (PHB p.144).
                    budget = speed * 2;
                }
                else
                {
                    if (!actions.SingleActionOnly)
                        return Legality.Refused("Restricted Withdraw is for a creature limited to a single action");
                    if (!actions.HasStandardAction)
                        return Legality.Refused("Needs the turn's single action");
                    budget = speed;
                }
                break;

            case MoveKind.Charge:
                if (!ChargeRules.HasChargeAction(actor, out bool partial, out string chargeReason))
                    return Legality.Refused(chargeReason);
                if (actor.Stats.CannotRunOrCharge)
                    return Legality.Refused(RunOrChargeRefusal(actor, "charge"));
                // The rest after running to its limit does not bar a charge (RunRules.StartRefusal; delegated RAW reading
                // 2026-12-20): it covers two moves at normal speed, no faster than a normal move action (PHB p.144).
                budget = partial ? speed : speed * 2;
                break;

            default:
                return Legality.Refused("Unknown movement");
        }

        if (squares > budget)
            return Legality.Refused($"{squares * 5} ft is beyond the {budget * 5} ft this movement allows");

        return Legality.Allowed();
    }

    /// <summary>
    /// A run's speed multiplier (<see cref="RunRules.Multiplier"/>): four times the speed, three times in heavy armor
    /// (mithral counts one category lighter, DMG p.284) or with a heavy load (PHB p.144, p.162 Table 9-2); with the Run feat
    /// five times in light or no armor with a light load, four times otherwise (PHB p.99; combat basics step 13).
    /// </summary>
    public static int RunMultiplier(CharacterController actor) => RunRules.Multiplier(actor);

    private static string RunOrChargeRefusal(CharacterController actor, string what)
    {
        CharacterStats stats = actor.Stats;
        string state = stats.IsEntangledState ? "Entangled" : stats.IsExhaustedState ? "Exhausted" : "Fatigued";
        return $"{state} creatures cannot {what}";
    }

    /// <summary>
    /// The withdraw <paramref name="actor"/> may take: a Restricted Withdraw (a standard action at speed) when it is
    /// limited to a single action (PHB p.144), otherwise the full-round withdraw at double speed (PHB p.143).
    /// </summary>
    public static MoveKind WithdrawKindFor(CharacterController actor)
        => actor != null && actor.Actions != null && actor.Actions.SingleActionOnly ? MoveKind.RestrictedWithdraw : MoveKind.Withdraw;

    /// <summary>The withdraw's movement budget in squares: speed for a Restricted Withdraw, double speed otherwise.</summary>
    public static int WithdrawBudgetSquares(CharacterController actor)
    {
        int speed = SingleMoveBudgetSquares(actor);
        if (speed <= 0)
            return 0;
        return WithdrawKindFor(actor) == MoveKind.RestrictedWithdraw ? speed : speed * 2;
    }

    /// <summary>
    /// One move action's budget in squares: GameManager.GetCurrentMoveRangeSquares (0 while grappling, prone or held in a
    /// web), or, with no GameManager, the same rules without the web.
    /// </summary>
    public static int SingleMoveBudgetSquares(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return 0;

        GameManager gm = GameManager.Instance;
        if (gm != null)
            return gm.GetCurrentMoveRangeSquares(actor);

        if (actor.IsGrappling() || actor.Stats.IsProne)
            return 0;
        return Mathf.Max(0, actor.Stats.MoveRange);
    }

    /// <summary>
    /// Whether any square <paramref name="character"/> occupies is difficult terrain for it (PHB p.148; an incorporeal
    /// creature ignores it, MovementTerrain.OccupiesDifficultTerrainAt, owner interpretation 2026-10-29).
    /// </summary>
    public static bool OccupiesDifficultTerrain(CharacterController character)
    {
        if (character == null)
            return false;
        return MovementTerrain.OccupiesDifficultTerrainAt(character, character.GridPosition);
    }

    public bool IsValidAdjacentStepDestination(CharacterController character, Vector2Int destination, bool disallowDifficultTerrain = true)
    {
        if (character == null)
            return false;

        if (!SquareGridUtils.IsAdjacent(character.GridPosition, destination))
            return false;

        if (!ValidateGridPosition(destination))
            return false;

        if (_grid == null)
            return false;

        if (!_grid.CanPlaceCreature(destination, character.GetVisualSquaresOccupied(), character))
            return false;

        if (disallowDifficultTerrain && SquareGridUtils.IsDifficultTerrainForMovement(character, destination))
            return false;

        // No 5-foot step out of difficult terrain either: a creature moves only as fast as the most difficult terrain it
        // occupies (PHB p.148), and the step needs movement unhampered by difficult terrain (PHB p.144).
        if (disallowDifficultTerrain && OccupiesDifficultTerrain(character))
            return false;

        // A wall square, a wall's corner or a sphere's boundary blocks the step as it blocks any move (GRID-013).
        if (SquareGridUtils.IsStepBlockedByBarrier(character, character.GridPosition, destination))
            return false;

        return true;
    }

    public bool Execute5FootStep(CharacterController character, SquareCell destinationCell)
    {
        if (character == null || destinationCell == null)
            return false;

        if (!CanTake5FootStep(character, destinationCell.Coords))
            return false;

        return character.FiveFootStep(destinationCell);
    }

    // ========== DIFFICULT TERRAIN ==========

    public bool IsDifficultTerrain(Vector2Int position)
    {
        // Hook for data-driven terrain in future milestones.
        return _difficultTerrainSquares.Contains(position);
    }

    public void SetDifficultTerrain(Vector2Int position, bool isDifficult)
    {
        if (isDifficult)
            _difficultTerrainSquares.Add(position);
        else
            _difficultTerrainSquares.Remove(position);
    }

    public void ClearDifficultTerrain()
    {
        _difficultTerrainSquares.Clear();
    }
}
