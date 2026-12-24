using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The grid's A* path search from one square for one mover (<see cref="SquareGrid.FindPathAoOAware"/> makes one per call;
/// a decision that weighs many squares keeps one through <see cref="MoveSearch"/>). What the search asks of a square (may
/// the mover pass it, end in it, what it costs the mover, does a barrier close the step) is asked once and kept, so the next
/// destination costs only its own few steps. Each search still runs whole: the same nodes in the same order, so the path,
/// its ties included, is the one a search of its own finds (PathSearchTests compares the two on random boards).
/// <para>The answers hold only while the board stands still: make one inside a synchronous decision, never keep one across a
/// move, an action, a die that changes state or a coroutine step.</para>
/// </summary>
public sealed class PathSearch
{
    // THREAT_COST = 200: very high penalty for leaving a threatened square.
    // With ORTH_COST=2, a 1-square detour costs ~4 extra vs 200 for going through threat.
    // This strongly incentivizes routing around enemies to avoid AoO.
    private const int THREAT_COST = 200;
    // Use weighted costs so A* prefers straight-line paths over zig-zag diagonals.
    // Orthogonal = 2, Diagonal = 3 (approximates √2 ratio and breaks cost ties).
    // This only affects path SELECTION; actual D&D 3.5 movement costs are calculated separately.
    // SquareGrid.AStarHeuristic counts with the same two weights.
    private const int ORTH_COST = 2;
    private const int DIAG_COST = 3;

    // The kept answers of a square: a pair of bits each, "asked" and "yes".
    private const int PassAsked = 1, PassYes = 2, EndAsked = 4, EndYes = 8, RangeAsked = 64, RangeYes = 128;

    private readonly SquareGrid _grid;
    private readonly Vector2Int _start;
    private readonly HashSet<Vector2Int> _threatened;
    private readonly int _maxRange;
    private readonly int _size;
    private readonly CharacterController _mover;
    private readonly bool _throughAllies;
    private readonly bool _throughEnemies;
    private readonly bool _endOverEnemies;
    private readonly bool _ignoreDifficultTerrain;
    private readonly int? _bottomFeet;

    private readonly int _width;
    private readonly int _height;
    private bool? _startOnGrid;
    private bool _anyBarrier;

    // Per square (y * width + x), made at the first search.
    private byte[] _square;
    private SquareCost[] _cost;  // what the mover pays to enter the square; no thirds: not asked yet
    private byte[] _stepAsked;   // bit d: the step from the square in direction d (SquareGridUtils.Directions) was asked
    private byte[] _stepBlocked; // bit d: a barrier closes it
    // Per square and search: valid when the stamp is the running search's.
    private int[] _g;
    private int[] _from;
    private int[] _openStamp;
    private int[] _doneStamp;
    private int _stamp;

    // The open set: a binary heap by (f score, order of entry). The order of entry is unique, so the order is total.
    private long[] _heapKey = new long[64];
    private int[] _heapSquare = new int[64];
    private int _heapCount;

    /// <summary>A search from <paramref name="start"/>; the parameters are <see cref="SquareGrid.FindPathAoOAware"/>'s.</summary>
    public PathSearch(SquareGrid grid, Vector2Int start, HashSet<Vector2Int> threatenedSquares, int maxRange, int moverSizeSquares = 1,
        CharacterController mover = null, bool allowThroughAllies = true, bool allowThroughEnemies = false,
        bool allowDestinationEnemyOverlap = false, bool ignoreDifficultTerrain = false, int? moverBottomFeet = null)
    {
        _grid = grid;
        _start = start;
        _threatened = threatenedSquares;
        _maxRange = maxRange;
        _size = Mathf.Max(1, moverSizeSquares);
        _mover = mover;
        _throughAllies = allowThroughAllies;
        _throughEnemies = allowThroughEnemies;
        _endOverEnemies = allowDestinationEnemyOverlap;
        _ignoreDifficultTerrain = ignoreDifficultTerrain;
        _bottomFeet = moverBottomFeet;
        _width = grid.GeneratedWidth;
        _height = grid.GeneratedHeight;
    }

    /// <summary>
    /// The path to <paramref name="destination"/> (the start left out; empty when there is none), the end checked at
    /// <paramref name="destinationBottomFeet"/> (the height of the way when null).
    /// </summary>
    public AoOPathResult Find(Vector2Int destination, int? destinationBottomFeet = null)
    {
        // Heights (batch 16 step 7, DR7, DC9): the route's squares are checked with the mover's space at moverBottomFeet
        // (its current elevation when null; a flight that changes height passes the higher of its start and end, which it
        // holds over most of the route, and the flight plan checks each square at its own height after), the destination
        // at destinationBottomFeet (moverBottomFeet when null).
        int? destinationFeet = destinationBottomFeet ?? _bottomFeet;
        var result = new AoOPathResult();
        if (_start == destination) return result;

        // The start only has to be on the grid. The mover is already there, and it may share that square with
        // another creature: after a pin release ends a grapple both stay in one square (PHB p.157, CMB-089) and
        // either leaves with its own movement (CMB-122); a Flaming Sphere leaves the creature it rolled onto.
        // Where the path may go and end is checked per node (CanTraversePathNode: a move never ends in an
        // occupied square, PHB p.148). Grapplers also share squares; they are held by their movement budget
        // (GameManager.GetCurrentMoveRangeSquares is 0 while grappling, PHB p.156), not by this check.
        if (!_startOnGrid.HasValue)
            _startOnGrid = _grid.CanPlaceCreature(_start, _size, _mover, ignoreOtherOccupants: true);
        if (!_startOnGrid.Value)
            return result;
        if (_square == null)
            Allocate();

        // The Console lines only where they are shown: their text costs as much as a short search.
        bool log = ThreatSystem.LogLinesShown;
        if (Search(destination, destinationFeet))
        {
            List<Vector2Int> path = Walk(destination);

            // Validate actual D&D 3.5e path cost (the path might cost more than
            // straight-line distance if it detours around obstacles/threats).
            // Trim the path to fit within maxRange.
            int pathCost = PathCost(path);
            if (pathCost > _maxRange && path.Count > 0)
            {
                if (log) Debug.Log($"[SquareGrid] A* path cost {pathCost} exceeds maxRange {_maxRange}, trimming...");
                TrimToLegalEnd(path, destination, destinationFeet);
            }

            result.Path = path;

            if (log) Debug.Log($"[SquareGrid] A* path found: {path.Count} steps, cost {PathCost(path)} from ({_start.x},{_start.y}) to ({destination.x},{destination.y})");
            return result;
        }

        // No path found - fall back to simple path
        if (log) Debug.Log($"[SquareGrid] A* found no path, using simple path from ({_start.x},{_start.y}) to ({destination.x},{destination.y})");
        result.Path = ThreatSystem.GenerateSimplePath(_start, destination);

        // Remove invalid fallback steps for larger footprints / blocked tiles / sphere boundaries.
        for (int i = 0; i < result.Path.Count; i++)
        {
            Vector2Int step = result.Path[i];
            bool open = step == destination ? CanEnd(step, destinationFeet) : CanPass(step);
            // The one step barrier rule (sphere boundary, wall squares and corners; GRID-013).
            if (!open || IsStepBlocked(i == 0 ? _start : result.Path[i - 1], step))
            {
                result.Path.RemoveRange(i, result.Path.Count - i);
                break;
            }
        }

        // The rest of the line stops short of the destination, so it is cut back as a trimmed A* path is (GRID-029: it used
        // to end on whatever square came before the blocked one, an ally's included, and two ogres ended on each other).
        TrimToLegalEnd(result.Path, destination, destinationFeet);
        return result;
    }

    // ── The search ───────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Runs the A* until <paramref name="destination"/> leaves the open set; false when it never does.</summary>
    private bool Search(Vector2Int destination, int? destinationFeet)
    {
        _stamp++;
        _heapCount = 0;
        int order = 0;
        int startSquare = Index(_start);
        _g[startSquare] = 0;
        _openStamp[startSquare] = _stamp;
        Push(SquareGrid.AStarHeuristic(_start, destination), order++, startSquare);

        Vector2Int[] directions = SquareGridUtils.Directions;
        while (_heapCount > 0)
        {
            // Get node with lowest fScore
            int current = Pop();
            var currentPos = new Vector2Int(current % _width, current / _width);
            if (currentPos == destination)
                return true;
            if (_doneStamp[current] == _stamp)
                continue;
            _doneStamp[current] = _stamp;

            int g = _g[current];
            // Leaving a threatened square is what provokes; add cost to leaving
            int leaveCost = _threatened != null && _threatened.Contains(currentPos) ? THREAT_COST : 0;

            for (int d = 0; d < directions.Length; d++)
            {
                Vector2Int neighborPos = currentPos + directions[d];
                if (!InBounds(neighborPos))
                    continue;
                int neighbor = Index(neighborPos);
                if (_doneStamp[neighbor] == _stamp)
                    continue;
                // Check max range (using D&D 3.5 distance from start)
                if (!InRange(neighborPos, neighbor))
                    continue;
                if (!(neighborPos == destination ? CanEnd(neighborPos, destinationFeet) : CanPass(neighborPos)))
                    continue;
                // ── Barriers: a Resilient Sphere's boundary, an intact Wall of Ice or Wall of Force square, a diagonal past
                // a wall's corner. The one step rule the path cost, the 5-foot step and the step executor share (GRID-013).
                if (IsStepBlocked(currentPos, neighborPos, current, d))
                    continue;

                // Calculate step cost (weighted: orthogonal < diagonal to prefer straight paths)
                int stepCost = directions[d].x != 0 && directions[d].y != 0 ? DIAG_COST : ORTH_COST;
                // A square that hampers the mover weighs as much more as it costs (MoveCost), so the search prefers a way round.
                SquareCost square = CostOf(neighborPos, neighbor);
                if (square.Hampered)
                    stepCost = (stepCost * square.Thirds + SquareCost.Unhampered - 1) / SquareCost.Unhampered;

                int tentativeG = g + stepCost + leaveCost;
                if (_openStamp[neighbor] == _stamp && tentativeG >= _g[neighbor])
                    continue;
                _openStamp[neighbor] = _stamp;
                _from[neighbor] = current;
                _g[neighbor] = tentativeG;
                Push(tentativeG + SquareGrid.AStarHeuristic(neighborPos, destination), order++, neighbor);
            }
        }
        return false;
    }

    /// <summary>The path the search left to <paramref name="destination"/>, the start left out.</summary>
    private List<Vector2Int> Walk(Vector2Int destination)
    {
        var path = new List<Vector2Int>();
        int startSquare = Index(_start);
        for (int node = Index(destination); node != startSquare; node = _from[node])
            path.Add(new Vector2Int(node % _width, node / _width));
        path.Reverse();
        return path;
    }

    /// <summary>
    /// Cuts a path from its end until it fits the movement budget by the one path cost (diagonals, difficult terrain, fog;
    /// GRID-013) and ends where the mover's whole space may stop, not in an ally's square it only passes (PHB p.148).
    /// </summary>
    private void TrimToLegalEnd(List<Vector2Int> path, Vector2Int destination, int? destinationFeet)
    {
        while (path.Count > 0)
        {
            Vector2Int end = path[path.Count - 1];
            if (PathCost(path) <= _maxRange && CanEnd(end, end == destination ? destinationFeet : _bottomFeet))
                break;
            path.RemoveAt(path.Count - 1);
        }
    }

    /// <summary>
    /// <see cref="SquareGridUtils.CalculatePathCost(CharacterController, Vector2Int, List{Vector2Int}, bool)"/> of a path on
    /// the grid, from the kept answers.
    /// </summary>
    private int PathCost(List<Vector2Int> path)
    {
        var count = new MoveCount();
        Vector2Int prev = _start;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int current = path[i];
            if (IsStepBlocked(prev, current))
                return SquareGridUtils.BlockedPathCost;
            count.Add(prev, current, CostOf(current, Index(current)));
            prev = current;
        }
        return count.Squares;
    }

    // ── The kept answers ─────────────────────────────────────────────────────────────────────────────────────────

    private void Allocate()
    {
        int squares = _width * _height;
        _square = new byte[squares];
        _cost = new SquareCost[squares];
        _stepAsked = new byte[squares];
        _stepBlocked = new byte[squares];
        _g = new int[squares];
        _from = new int[squares];
        _openStamp = new int[squares];
        _doneStamp = new int[squares];
        _anyBarrier = MovementTerrain.AnyStepBarrier();
    }

    private int Index(Vector2Int pos) => pos.y * _width + pos.x;

    private bool InBounds(Vector2Int pos) => pos.x >= 0 && pos.y >= 0 && pos.x < _width && pos.y < _height;

    private bool Keep(int square, int asked, bool yes)
    {
        _square[square] |= (byte)(yes ? asked | (asked << 1) : asked);
        return yes;
    }

    private bool InRange(Vector2Int pos, int square)
        => (_square[square] & RangeAsked) != 0
            ? (_square[square] & RangeYes) != 0
            : Keep(square, RangeAsked, SquareGridUtils.GetDistance(_start, pos) <= _maxRange);

    /// <summary>Whether the mover may pass <paramref name="pos"/> on its way (SquareGrid.CanTraversePathNode).</summary>
    private bool CanPass(Vector2Int pos)
    {
        if (!InBounds(pos))
            return false;
        int square = Index(pos);
        return (_square[square] & PassAsked) != 0
            ? (_square[square] & PassYes) != 0
            : Keep(square, PassAsked, _grid.CanTraversePathNode(pos, _size, _mover, false, _throughAllies, _throughEnemies, _endOverEnemies, _bottomFeet));
    }

    /// <summary>Whether the mover may end in <paramref name="pos"/> at <paramref name="feet"/>; kept for the height of the way only.</summary>
    private bool CanEnd(Vector2Int pos, int? feet)
    {
        if (!InBounds(pos))
            return false;
        if (feet != _bottomFeet)
            return _grid.CanTraversePathNode(pos, _size, _mover, true, _throughAllies, _throughEnemies, _endOverEnemies, feet);
        int square = Index(pos);
        return (_square[square] & EndAsked) != 0
            ? (_square[square] & EndYes) != 0
            : Keep(square, EndAsked, _grid.CanTraversePathNode(pos, _size, _mover, true, _throughAllies, _throughEnemies, _endOverEnemies, feet));
    }

    /// <summary>What the mover pays to enter <paramref name="pos"/> at the height of the way (<see cref="MoveCost.Into"/>).</summary>
    private SquareCost CostOf(Vector2Int pos, int square)
    {
        if (_ignoreDifficultTerrain)
            return SquareCost.Of(false);
        if (_cost[square].Thirds == 0)
            _cost[square] = MoveCost.Into(_mover, pos, _bottomFeet);
        return _cost[square];
    }

    private bool IsStepBlocked(Vector2Int from, Vector2Int to)
        => _anyBarrier && IsStepBlocked(from, to, Index(from), Array.IndexOf(SquareGridUtils.Directions, to - from));

    /// <summary>Whether a barrier closes the step from <paramref name="from"/> in direction <paramref name="d"/> to <paramref name="to"/>.</summary>
    private bool IsStepBlocked(Vector2Int from, Vector2Int to, int fromSquare, int d)
    {
        if (!_anyBarrier)
            return false;
        int bit = 1 << d;
        if ((_stepAsked[fromSquare] & bit) == 0)
        {
            _stepAsked[fromSquare] |= (byte)bit;
            if (SquareGridUtils.IsStepBlockedByBarrier(_mover, from, to))
                _stepBlocked[fromSquare] |= (byte)bit;
        }
        return (_stepBlocked[fromSquare] & bit) != 0;
    }

    // ── The open set ─────────────────────────────────────────────────────────────────────────────────────────────

    private void Push(int fScore, int order, int square)
    {
        if (_heapCount == _heapKey.Length)
        {
            Array.Resize(ref _heapKey, _heapCount * 2);
            Array.Resize(ref _heapSquare, _heapCount * 2);
        }
        long key = ((long)fScore << 32) | (uint)order;
        int i = _heapCount++;
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (_heapKey[parent] <= key)
                break;
            _heapKey[i] = _heapKey[parent];
            _heapSquare[i] = _heapSquare[parent];
            i = parent;
        }
        _heapKey[i] = key;
        _heapSquare[i] = square;
    }

    private int Pop()
    {
        int top = _heapSquare[0];
        _heapCount--;
        long key = _heapKey[_heapCount];
        int square = _heapSquare[_heapCount];
        int i = 0;
        while (true)
        {
            int child = 2 * i + 1;
            if (child >= _heapCount)
                break;
            if (child + 1 < _heapCount && _heapKey[child + 1] < _heapKey[child])
                child++;
            if (_heapKey[child] >= key)
                break;
            _heapKey[i] = _heapKey[child];
            _heapSquare[i] = _heapSquare[child];
            i = child;
        }
        _heapKey[i] = key;
        _heapSquare[i] = square;
        return top;
    }
}

/// <summary>
/// The moves one creature could make from where it stands now, for a decision that weighs many squares (the AI's move choice,
/// a flight, a touch approach): <see cref="FindPath"/> answers each square as <see cref="MovementService.FindPath(CharacterController, Vector2Int, bool, int?, bool, bool, bool)"/>
/// does, which is made of one (one rule for PCs and NPCs), and the squares share one <see cref="PathSearch"/> and one
/// <see cref="ThreatSystem.PathThreats"/>. Made by <see cref="MovementService.OpenMoveSearch"/>.
/// <para>It keeps what it learned of the board: use it only while nothing changes, inside one synchronous decision, and drop
/// it before anyone moves, acts or takes damage.</para>
/// </summary>
public sealed class MoveSearch
{
    /// <summary>A search that finds nothing (no movement service, no mover).</summary>
    public static readonly MoveSearch None = new MoveSearch();

    private readonly CharacterController _mover;
    private readonly HashSet<Vector2Int> _threatened;
    private readonly PathSearch _route;
    private readonly Func<PathSearch> _openDirect;
    private readonly ThreatSystem.PathThreats _threats;
    private PathSearch _direct;

    private MoveSearch() { }

    /// <summary>
    /// The search of <paramref name="mover"/> on <paramref name="grid"/>; <paramref name="allCharacters"/> are the
    /// combatants whose attacks of opportunity a path may provoke, the other parameters MovementService.FindPath's.
    /// </summary>
    public MoveSearch(SquareGrid grid, CharacterController mover, HashSet<Vector2Int> threatenedSquares, int maxRange,
        bool allowThroughAllies, bool allowThroughEnemies, bool allowDestinationEnemyOverlap, bool suppressFirstSquareAoO,
        List<CharacterController> allCharacters)
    {
        if (grid == null || mover == null || mover.Stats == null)
            return;
        _mover = mover;
        _threatened = threatenedSquares;
        Vector2Int start = mover.GridPosition;
        int size = mover.GetVisualSquaresOccupied();
        _route = Open(threatenedSquares);
        _openDirect = () => Open(null);
        _threats = new ThreatSystem.PathThreats(mover, allCharacters, suppressFirstSquareAoO);

        PathSearch Open(HashSet<Vector2Int> threatened) => new PathSearch(grid, start, threatened, maxRange, size, mover,
            allowThroughAllies, allowThroughEnemies, allowDestinationEnemyOverlap);
    }

    /// <summary>The path to <paramref name="destination"/> and the attacks of opportunity it provokes; an empty path when there is none.</summary>
    public AoOPathResult FindPath(Vector2Int destination)
    {
        if (_mover == null)
            return new AoOPathResult();

        AoOPathResult result = _route.Find(destination);

        // The threat cost only steers the route. A* prunes by straight-line distance, not path cost, so a
        // threat-avoiding detour can cost more than the budget and come back trimmed short of the destination
        // (or not at all) where the direct route, the one an AI mover takes, fits. Then use the direct route,
        // so the PC click path never reaches less far than the AI's (GRID-001).
        if (_threatened != null && _threatened.Count > 0 && !EndsAt(result, destination))
        {
            _direct = _direct ?? _openDirect();
            AoOPathResult direct = _direct.Find(destination);
            if (EndsAt(direct, destination))
                result = direct;
        }

        if (result.Path != null && result.Path.Count > 0)
            result.ProvokedAoOs = _threats.Analyze(result.Path);

        return result;
    }

    /// <summary>Whether <paramref name="result"/>'s path reaches <paramref name="destination"/>.</summary>
    internal static bool EndsAt(AoOPathResult result, Vector2Int destination)
        => result != null && result.Path != null && result.Path.Count > 0 && result.Path[result.Path.Count - 1] == destination;
}
