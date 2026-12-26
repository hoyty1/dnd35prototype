using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.Grid
{
/// <summary>
/// The shared move search (PathSearch, ThreatSystem.PathThreats, MoveSearch; the AI's move choice weighs every square with
/// one) against the plain search it replaced on 2026-12-23, kept here word for word as the reference (<see cref="PlainPath"/>,
/// <see cref="PlainThreats"/>): on random boards (space sizes from Tiny to Huge, allies, foes with and without reach, swarms,
/// dead creatures, difficult terrain, fogs, darkness round a torch, a Wall of Ice, a Wall of Force, a Resilient Sphere, fliers and heights, incorporeal movers,
/// shared squares) each destination gets the same path, square by square, and the same attacks of opportunity in the same
/// order, from one search shared by all destinations and from a search of its own; so do a route and an end at two heights,
/// a withdraw, a threat-avoiding route with its fallback, and the Console lines where they are shown.
/// A rule change inside the grid's square questions (SquareGrid.CanTraversePathNode, MovementTerrain) needs no change here,
/// for both sides ask them; a change of the search or of what provokes must be made in the reference too.
/// Play mode only: CharacterController.Init needs Awake (TST-009), and difficult terrain needs the scene's GameManager.
/// </summary>
public static class PathSearchTests
{
    private const int Width = 14;
    private const int Height = 12;
    private const int Boards = 60;
    private const int DarkBoards = 10;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== PATH SEARCH TESTS ==========");

        SquareGrid previousGrid = SquareGrid.Instance;
        LogType previousFilter = Debug.unityLogger.filterLogType;
        var board = new Board();
        try
        {
            board.Create();
            TestRandomBoards(board, Boards);
            TestHelpers.InLight(LightLevel.Dark, () => TestRandomBoards(board, DarkBoards), new LightSource("Torch", 10, 20).LyingAt(new Vector2Int(5, 6)));
            TestSomeAttackers(board);
            TestConsoleLines(board);
            TestBarrierKinds();
        }
        finally
        {
            Debug.unityLogger.filterLogType = previousFilter;
            board.Dispose();
            // SquareGrid.Awake replaced the static Instance; put the previous grid back (GRID-010).
            typeof(SquareGrid).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, previousGrid);
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}");
        }
    }

    /// <summary>One random board: its own grid, one mover, three foes and two allies, placed again for every seed.</summary>
    private sealed class Board : IDisposable
    {
        private static readonly SizeCategory[] Sizes = { SizeCategory.Tiny, SizeCategory.Medium, SizeCategory.Medium, SizeCategory.Large, SizeCategory.Huge };

        public SquareGrid Grid;
        public CharacterController Mover;
        public readonly List<CharacterController> All = new List<CharacterController>();
        public int MaxRange;
        public bool Withdraw;
        public bool ThroughEnemies;
        public HashSet<Vector2Int> Threatened;
        public string Name;

        private readonly List<Object> _objects = new List<Object>();
        private readonly List<PersistentAreaEffect> _barriers = new List<PersistentAreaEffect>();
        private readonly List<Vector2Int> _difficult = new List<Vector2Int>();

        public void Create()
        {
            var gridGo = new GameObject("PathSearchTests_Grid");
            _objects.Add(gridGo);
            Grid = gridGo.AddComponent<SquareGrid>();
            Grid.Width = Width;
            Grid.Height = Height;
            Grid.GenerateGrid();
            // The weapon's reach in squares; 2 is a reach weapon that cannot strike an adjacent foe, 0 no weapon.
            int[] weapons = { 1, 2, 1, 1, 0, 2 };
            for (int i = 0; i < weapons.Length; i++)
            {
                CharacterController c = TestHelpers.CreateWarrior("PathSearch" + i, 3);
                _objects.Add(c.gameObject);
                c.SetTeam(i == 0 || i >= 4 ? CharacterTeam.Player : CharacterTeam.Enemy);
                if (weapons[i] > 0)
                {
                    InventoryComponent inventory = c.GetComponent<InventoryComponent>();
                    ItemData weapon = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
                    if (weapons[i] > 1)
                    {
                        weapon.ReachSquares = weapons[i];
                        weapon.HasReach = weapon.IsReachWeapon = true;
                        weapon.CanAttackAdjacent = false;
                    }
                    inventory.CharacterInventory.DirectEquip(weapon, EquipSlot.RightHand);
                    inventory.CharacterInventory.RecalculateStats();
                }
                c.StartNewTurn();
                All.Add(c);
            }
            Mover = All[0];
        }

        public void Deal(int seed)
        {
            Clear();
            var dice = new System.Random(seed);
            bool Chance(int percent) => dice.Next(100) < percent;
            Vector2Int Square() => new Vector2Int(dice.Next(Width), dice.Next(Height));

            for (int i = 0; i < All.Count; i++)
            {
                CharacterController c = All[i];
                c.Stats.CurrentSizeCategory = Sizes[dice.Next(Sizes.Length)];
                c.Stats.IsSwarm = Chance(12);
                c.Stats.CurrentHP = i > 0 && Chance(10) ? -20 : 20;
                c.Stats.AttacksOfOpportunityUsed = Chance(15) ? c.Stats.MaxAttacksOfOpportunity : 0;
                c.SetElevation(Chance(65) ? 0 : 5 * dice.Next(1, 4), "path search test");
                int size = c.GetVisualSquaresOccupied();
                c.GridPosition = new Vector2Int(dice.Next(Width - size + 1), dice.Next(Height - size + 1));
                Grid.SetCreatureOccupancy(c, c.GridPosition, size);
            }
            Mover.Stats.FlySpeedFeet = Mover.ElevationFeet > 0 || Chance(15) ? 60 : 0;
            Mover.ConfigureIncorporeal(Chance(12));
            Mover.MovementOpportunityThreateners.Clear();
            if (Chance(15))
                Mover.MovementOpportunityThreateners.Add(All[1]);

            if (Chance(30))
                Barrier<WallOfIceAreaEffect>(Line(Square(), dice.Next(2, 6), Chance(50)));
            if (Chance(25))
                Barrier<WallOfForceAreaEffect>(Line(Square(), dice.Next(2, 6), Chance(50)));
            if (Chance(25))
                Barrier<ResilientSphereAreaEffect>(Grid.GetOccupiedSquares(Chance(50) ? Mover.GridPosition : Square(), 3));
            if (GameManager.Instance != null && Chance(60))
            {
                for (int i = 0; i < Width * Height / 5; i++)
                    _difficult.Add(Square());
                GameManager.Instance.SetAreaDifficultTerrain(_difficult, true);
            }

            MaxRange = dice.Next(1, 13);
            Withdraw = Chance(25);
            ThroughEnemies = Chance(15) || Mover.Stats.IsSwarm;
            Threatened = Chance(40) ? ThreatSystem.GetSquaresThreatenedByEnemies(Mover, All) : null;

            // Dealt last, so the boards before the fogs (batch 17 step 4b) are the ones they were.
            Mover.Stats.Feats.Remove("Blind-Fight");
            if (Chance(30))
                Mover.Stats.Feats.Add("Blind-Fight");
            if (Chance(35))
                Barrier<FogCloudAreaEffect>(Grid.GetOccupiedSquares(Square(), dice.Next(2, 6)));
            if (Chance(20))
                Barrier<SolidFogAreaEffect>(Grid.GetOccupiedSquares(Square(), dice.Next(2, 5)));
            Name = $"board {seed}: a {Mover.Stats.CurrentSizeCategory}{(Mover.Stats.IsSwarm ? " swarm" : string.Empty)} mover at {Mover.GridPosition}, "
                + $"{Mover.ElevationFeet} ft. up, range {MaxRange}, {_barriers.Count} barriers and fogs, {_difficult.Count} difficult squares"
                + (Withdraw ? ", withdrawing" : string.Empty) + (Threatened != null ? ", avoiding threats" : string.Empty);
        }

        private static List<Vector2Int> Line(Vector2Int from, int length, bool alongX)
        {
            var line = new List<Vector2Int>();
            for (int i = 0; i < length; i++)
                line.Add(alongX ? new Vector2Int(from.x + i, from.y) : new Vector2Int(from.x, from.y + i));
            return line;
        }

        private void Barrier<T>(List<Vector2Int> cells) where T : PersistentAreaEffect
        {
            var go = new GameObject("PathSearchTests_Barrier");
            _objects.Add(go);
            T barrier = go.AddComponent<T>();
            barrier.enabled = false; // no Start: the squares are given here
            foreach (Vector2Int cell in cells)
                barrier.AffectedCells.Add(cell);
            AreaEffectManager.Instance.RegisterAreaEffect(barrier);
            if (barrier is ILineOfEffectBlocker blocker)
                LineOfEffectService.Register(blocker);
            _barriers.Add(barrier);
        }

        private void Clear()
        {
            foreach (CharacterController c in All)
                Grid.ClearCreatureOccupancy(c);
            foreach (PersistentAreaEffect barrier in _barriers)
            {
                if (barrier is ILineOfEffectBlocker blocker)
                    LineOfEffectService.Unregister(blocker);
                if (AreaEffectManager.HasInstance)
                    AreaEffectManager.Instance.UnregisterAreaEffect(barrier);
                _objects.Remove(barrier.gameObject);
                Object.DestroyImmediate(barrier.gameObject);
            }
            _barriers.Clear();
            if (_difficult.Count > 0 && GameManager.Instance != null)
                GameManager.Instance.SetAreaDifficultTerrain(_difficult, false);
            _difficult.Clear();
        }

        public void Dispose()
        {
            if (Grid != null)
                Clear();
            TestHelpers.Cleanup(_objects.ToArray());
        }

        /// <summary>The shared search of the board.</summary>
        public MoveSearch Open(List<CharacterController> attackers = null) => new MoveSearch(Grid, Mover, Threatened, MaxRange, true, ThroughEnemies, Mover.Stats.IsSwarm, Withdraw, attackers ?? All);

        /// <summary>The plain answer: MovementService.FindPath as it was, a search and an analysis of its own.</summary>
        public AoOPathResult Plain(Vector2Int destination)
        {
            AoOPathResult result = Route(Threatened);
            if (Threatened != null && Threatened.Count > 0 && !MoveSearch.EndsAt(result, destination))
            {
                AoOPathResult direct = Route(null);
                if (MoveSearch.EndsAt(direct, destination))
                    result = direct;
            }
            if (result.Path != null && result.Path.Count > 0)
                result.ProvokedAoOs = PlainThreats(Mover, result.Path, All, Withdraw);
            return result;

            AoOPathResult Route(HashSet<Vector2Int> threatened) => PlainPath(Grid, Mover.GridPosition, destination, threatened, MaxRange,
                Mover.GetVisualSquaresOccupied(), Mover, true, ThroughEnemies, Mover.Stats.IsSwarm);
        }
    }

    /// <summary>Destinations spread over every random board, a square off the grid included: the shared search, a search of its own and two heights.</summary>
    private static void TestRandomBoards(Board board, int boards)
    {
        int paths = 0, provoking = 0, trimmed = 0, none = 0;
        for (int seed = 1; seed <= boards; seed++)
        {
            Debug.unityLogger.filterLogType = LogType.Warning;
            board.Deal(seed);
            MoveSearch shared = board.Open();
            var heights = new System.Random(seed);
            string wrong = null;
            for (int x = 0; x <= Width && wrong == null; x++)
            {
                for (int y = 0; y < Height && wrong == null; y++)
                {
                    // A fifth of the squares on each board, others on the next: the plain search is slow.
                    if ((x + 2 * y + seed) % 5 != 0)
                        continue;
                    var destination = new Vector2Int(x, y);
                    AoOPathResult plain = board.Plain(destination);
                    paths++;
                    if (plain.ProvokesAoOs)
                        provoking++;
                    if (plain.Path.Count == 0)
                        none++;
                    else if (!MoveSearch.EndsAt(plain, destination))
                        trimmed++;
                    wrong = Difference("the shared search", destination, plain, shared.FindPath(destination))
                        ?? Difference("a search of its own", destination, plain, board.Open().FindPath(destination));
                    if (wrong != null)
                        break;

                    // A route and an end at two heights, and the attacks of opportunity of a path that climbs and dives.
                    int way = 5 * heights.Next(4), end = 5 * heights.Next(4);
                    CharacterController mover = board.Mover;
                    int size = mover.GetVisualSquaresOccupied();
                    AoOPathResult plainFlight = PlainPath(board.Grid, mover.GridPosition, destination, null, board.MaxRange, size, mover, true, false, false, false, way, end);
                    AoOPathResult flight = board.Grid.FindPathAoOAware(mover.GridPosition, destination, null, board.MaxRange, size, mover, true, false, false, false, way, end);
                    var feet = new List<int>();
                    for (int i = 0; i < plainFlight.Path.Count; i++)
                        feet.Add(5 * heights.Next(4));
                    plainFlight.ProvokedAoOs = PlainThreats(mover, plainFlight.Path, board.All, false, null, feet);
                    flight.ProvokedAoOs = ThreatSystem.AnalyzePathForAoOs(mover, flight.Path, board.All, false, null, feet);
                    wrong = Difference("a flight at " + way + " ft. to " + end + " ft.", destination, plainFlight, flight);
                }
            }
            Debug.unityLogger.filterLogType = LogType.Log;
            Assert(wrong == null, $"Every square gets the plain search's path and attacks of opportunity ({board.Name}, {LightField.Ambient.ToString().ToLowerInvariant()}){(wrong == null ? string.Empty : ": " + wrong)}");
        }
        Assert(boards < Boards || (provoking > 100 && trimmed > 100 && none > 100),
            $"The boards ask for something: of {paths} paths {provoking} provoke, {trimmed} stop short and {none} are empty");
    }

    /// <summary>
    /// The AI's search counts the attacks of the creatures it is given alone (batch 17 step 18): the way stays the same, and what it
    /// reports is the plain answer for those creatures.
    /// </summary>
    private static void TestSomeAttackers(Board board)
    {
        int fewer = 0;
        string wrong = null;
        Debug.unityLogger.filterLogType = LogType.Warning;
        for (int seed = 201; seed <= 212 && wrong == null; seed++)
        {
            board.Deal(seed);
            var some = new List<CharacterController>(board.All);
            some.Remove(board.All[1]);
            some.Remove(board.All[2]);
            MoveSearch all = board.Open(), few = board.Open(some);
            for (int x = 0; x < Width && wrong == null; x += 2)
                for (int y = 0; y < Height && wrong == null; y += 2)
                {
                    var destination = new Vector2Int(x, y);
                    AoOPathResult everybody = all.FindPath(destination), now = few.FindPath(destination);
                    if (now.ProvokedAoOs.Count < everybody.ProvokedAoOs.Count)
                        fewer++;
                    everybody.ProvokedAoOs = everybody.Path.Count > 0 ? PlainThreats(board.Mover, everybody.Path, some, board.Withdraw) : new List<AoOThreatInfo>();
                    wrong = Difference("a search with some attackers", destination, everybody, now);
                }
        }
        Debug.unityLogger.filterLogType = LogType.Log;
        Assert(wrong == null && fewer > 20, $"A search with some of the attackers finds the same ways and reports theirs alone ({fewer} ways with fewer){(wrong == null ? string.Empty : ": " + wrong)}");
    }

    /// <summary>Where Console lines are shown, a shared search writes for each square the lines the plain search wrote.</summary>
    private static void TestConsoleLines(Board board)
    {
        int lines = 0;
        for (int seed = 101; seed <= 106; seed++)
        {
            Debug.unityLogger.filterLogType = LogType.Warning;
            board.Deal(seed);
            MoveSearch shared = board.Open();
            string wrong = null;
            for (int x = 0; x < Width && wrong == null; x += 2)
            {
                for (int y = 0; y < Height && wrong == null; y += 3)
                {
                    var destination = new Vector2Int(x, y);
                    List<string> plain = LinesOf(() => board.Plain(destination));
                    List<string> now = LinesOf(() => shared.FindPath(destination));
                    lines += plain.Count;
                    if (string.Join("\n", plain) != string.Join("\n", now))
                        wrong = $"to {destination}: {plain.Count} lines before, {now.Count} now";
                }
            }
            Debug.unityLogger.filterLogType = LogType.Log;
            Assert(wrong == null, $"The Console lines are the plain search's ({board.Name}){(wrong == null ? string.Empty : ": " + wrong)}");
        }
        Assert(lines > 200, $"The searches wrote Console lines to compare ({lines})");
    }

    /// <summary>
    /// Every kind of area that stops line of effect says it closes steps (PersistentAreaEffect.BarsSteps): a kind that does
    /// not is never asked by a step or a path search, and both sides of the board comparison would let it through alike.
    /// </summary>
    private static void TestBarrierKinds()
    {
        var kinds = new List<string>();
        var silent = new List<string>();
        foreach (Type type in typeof(PersistentAreaEffect).Assembly.GetTypes())
        {
            if (type.IsAbstract || !typeof(PersistentAreaEffect).IsAssignableFrom(type) || !typeof(ILineOfEffectBlocker).IsAssignableFrom(type))
                continue;
            var go = new GameObject("PathSearchTests_Kind");
            go.SetActive(false); // no Awake: only the kind's answer is read
            kinds.Add(type.Name);
            if (!((PersistentAreaEffect)go.AddComponent(type)).BarsSteps)
                silent.Add(type.Name);
            Object.DestroyImmediate(go);
        }
        Assert(kinds.Count >= 3 && silent.Count == 0, $"Every area that stops line of effect bars steps ({string.Join(", ", kinds)})"
            + (silent.Count == 0 ? string.Empty : ": not " + string.Join(", ", silent)));
    }

    private static List<string> LinesOf(Action action)
    {
        ILogHandler handler = Debug.unityLogger.logHandler;
        LogType filter = Debug.unityLogger.filterLogType;
        var capture = new Capture();
        try
        {
            Debug.unityLogger.logHandler = capture;
            Debug.unityLogger.filterLogType = LogType.Log;
            action();
        }
        finally
        {
            Debug.unityLogger.filterLogType = filter;
            Debug.unityLogger.logHandler = handler;
        }
        return capture.Lines;
    }

    private sealed class Capture : ILogHandler
    {
        public readonly List<string> Lines = new List<string>();
        public void LogFormat(LogType logType, Object context, string format, params object[] args) => Lines.Add(string.Format(format, args));
        public void LogException(Exception exception, Object context) => Lines.Add(exception.ToString());
    }

    /// <summary>What differs between two answers, or null.</summary>
    private static string Difference(string who, Vector2Int destination, AoOPathResult plain, AoOPathResult now)
    {
        string before = Describe(plain), after = Describe(now);
        return before == after ? null : $"{who} to {destination} gave {after}, the plain search {before}";
    }

    private static string Describe(AoOPathResult r)
    {
        if (r == null || r.Path == null)
            return "null";
        var text = new System.Text.StringBuilder();
        foreach (Vector2Int square in r.Path)
            text.Append(square.x).Append(',').Append(square.y).Append(' ');
        foreach (AoOThreatInfo aoo in r.ProvokedAoOs)
            text.Append('[').Append(aoo.Threatener.Stats.CharacterName).Append(" at ").Append(aoo.ProvokedAtSquare.x).Append(',')
                .Append(aoo.ProvokedAtSquare.y).Append(" step ").Append(aoo.PathIndex).Append(']');
        return text.ToString();
    }

    // ── The plain search, as it was before 2026-12-23 ────────────────────────────────────────────────────────────────

    /// <summary>SquareGrid.FindPathAoOAware as one search of its own: a sorted open set, every square asked anew.</summary>
    private static AoOPathResult PlainPath(SquareGrid grid, Vector2Int start, Vector2Int destination,
        HashSet<Vector2Int> threatenedSquares, int maxRange, int moverSizeSquares = 1, CharacterController mover = null,
        bool allowThroughAllies = true, bool allowThroughEnemies = false, bool allowDestinationEnemyOverlap = false,
        bool ignoreDifficultTerrain = false, int? moverBottomFeet = null, int? destinationBottomFeet = null)
    {
        int? destinationFeet = destinationBottomFeet ?? moverBottomFeet;
        var result = new AoOPathResult();
        if (start == destination) return result;

        moverSizeSquares = Mathf.Max(1, moverSizeSquares);
        if (!grid.CanPlaceCreature(start, moverSizeSquares, mover, ignoreOtherOccupants: true))
            return result;

        var openSet = new SortedSet<(int fScore, int tieBreaker, Vector2Int pos)>(
            Comparer<(int fScore, int tieBreaker, Vector2Int pos)>.Create((a, b) =>
            {
                int cmp = a.fScore.CompareTo(b.fScore);
                if (cmp != 0) return cmp;
                return a.tieBreaker.CompareTo(b.tieBreaker);
            }));
        var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        var gScore = new Dictionary<Vector2Int, int>();
        var visited = new HashSet<Vector2Int>();
        int tieCounter = 0;

        const int THREAT_COST = 200;
        const int ORTH_COST = 2;
        const int DIAG_COST = 3;

        gScore[start] = 0;
        int hStart = AStarHeuristic(start, destination);
        openSet.Add((hStart, tieCounter++, start));

        while (openSet.Count > 0)
        {
            var (_, _, current) = openSet.Min;
            openSet.Remove(openSet.Min);

            if (current == destination)
            {
                var path = new List<Vector2Int>();
                Vector2Int node = destination;
                while (node != start)
                {
                    path.Add(node);
                    node = cameFrom[node];
                }
                path.Reverse();

                int pathCost = SquareGridUtils.CalculatePathCost(mover, start, path, ignoreDifficultTerrain, moverBottomFeet);
                if (pathCost > maxRange && path.Count > 0)
                {
                    Debug.Log($"[SquareGrid] A* path cost {pathCost} exceeds maxRange {maxRange}, trimming...");
                    TrimToLegalEnd(path);
                }

                result.Path = path;

                Debug.Log($"[SquareGrid] A* path found: {path.Count} steps, cost {SquareGridUtils.CalculatePathCost(mover, start, path, ignoreDifficultTerrain, moverBottomFeet)} from ({start.x},{start.y}) to ({destination.x},{destination.y})");
                return result;
            }

            if (visited.Contains(current)) continue;
            visited.Add(current);

            Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(current);
            foreach (var neighbor in neighbors)
            {
                if (visited.Contains(neighbor)) continue;

                SquareCell cell = grid.GetCell(neighbor);
                if (cell == null) continue;

                bool isDestinationNode = neighbor == destination;
                bool canTraverseHere = grid.CanTraversePathNode(neighbor, moverSizeSquares, mover, isDestinationNode, allowThroughAllies, allowThroughEnemies, allowDestinationEnemyOverlap,
                    isDestinationNode ? destinationFeet : moverBottomFeet);

                if (!canTraverseHere) continue;

                if (SquareGridUtils.IsStepBlockedByBarrier(mover, current, neighbor))
                    continue;

                bool isDiag = SquareGridUtils.IsDiagonalStep(current, neighbor);
                int stepCost = isDiag ? DIAG_COST : ORTH_COST;

                // The price of a square (batch 17 step 4b): twice the weight in difficult terrain as before, fog by its own cost.
                SquareCost price = ignoreDifficultTerrain ? SquareCost.Of(false) : MoveCost.Into(mover, neighbor, moverBottomFeet);
                if (price.Hampered)
                    stepCost = Mathf.CeilToInt(stepCost * price.Thirds / 3f - 1e-4f);

                if (threatenedSquares != null && threatenedSquares.Contains(current))
                {
                    stepCost += THREAT_COST;
                }

                int tentativeG = gScore.GetValueOrDefault(current, int.MaxValue / 2) + stepCost;

                if (SquareGridUtils.GetDistance(start, neighbor) > maxRange) continue;

                if (tentativeG < gScore.GetValueOrDefault(neighbor, int.MaxValue))
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeG;
                    int h = AStarHeuristic(neighbor, destination);
                    openSet.Add((tentativeG + h, tieCounter++, neighbor));
                }
            }
        }

        Debug.Log($"[SquareGrid] A* found no path, using simple path from ({start.x},{start.y}) to ({destination.x},{destination.y})");
        result.Path = ThreatSystem.GenerateSimplePath(start, destination);

        int firstInvalidIndex = -1;
        for (int i = 0; i < result.Path.Count; i++)
        {
            Vector2Int step = result.Path[i];
            bool isDestinationStep = step == destination;
            bool canTraverse = grid.CanTraversePathNode(step, moverSizeSquares, mover, isDestinationStep, allowThroughAllies, allowThroughEnemies, allowDestinationEnemyOverlap,
                isDestinationStep ? destinationFeet : moverBottomFeet);
            if (!canTraverse)
            {
                firstInvalidIndex = i;
                break;
            }

            Vector2Int prev = (i == 0) ? start : result.Path[i - 1];
            if (SquareGridUtils.IsStepBlockedByBarrier(mover, prev, step))
            {
                firstInvalidIndex = i;
                break;
            }
        }

        if (firstInvalidIndex >= 0)
            result.Path.RemoveRange(firstInvalidIndex, result.Path.Count - firstInvalidIndex);
        TrimToLegalEnd(result.Path);

        return result;

        void TrimToLegalEnd(List<Vector2Int> path)
        {
            while (path.Count > 0)
            {
                Vector2Int end = path[path.Count - 1];
                if (SquareGridUtils.CalculatePathCost(mover, start, path, ignoreDifficultTerrain, moverBottomFeet) <= maxRange
                    && grid.CanTraversePathNode(end, moverSizeSquares, mover, true, allowThroughAllies, allowThroughEnemies, allowDestinationEnemyOverlap,
                        end == destination ? destinationFeet : moverBottomFeet))
                    break;
                path.RemoveAt(path.Count - 1);
            }
        }
    }

    private static int AStarHeuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(b.x - a.x);
        int dy = Mathf.Abs(b.y - a.y);
        int diag = Mathf.Min(dx, dy);
        int orth = Mathf.Abs(dx - dy);
        return diag * 3 + orth * 2;
    }

    /// <summary>ThreatSystem.AnalyzePathForAoOs as one analysis of its own: every enemy and its squares asked anew.</summary>
    private static List<AoOThreatInfo> PlainThreats(CharacterController mover, List<Vector2Int> path, List<CharacterController> allCharacters, bool suppressFirstSquareAoO = false,
        ICollection<CharacterController> excludedThreateners = null, IList<int> pathElevationsFeet = null)
    {
        var provokedAoOs = new List<AoOThreatInfo>();
        if (mover == null || mover.Stats == null) return provokedAoOs;
        if (path == null || path.Count == 0) return provokedAoOs;
        if (mover.Stats.IsSwarm) return provokedAoOs;

        var enemyAoOUsedThisMovement = new Dictionary<CharacterController, int>();

        var enemyThreats = new Dictionary<CharacterController, Dictionary<int, HashSet<Vector2Int>>>();
        float moverHeightFeet = VerticalGeometry.HeightFeet(mover);
        foreach (var character in allCharacters)
        {
            if (character == mover) continue;
            if (character.Stats.IsDead) continue;
            if (character.Team == mover.Team) continue;
            if (excludedThreateners != null && excludedThreateners.Contains(character)) continue;
            if (ThreatSystem.HasHadMovementOpportunity(character, mover)) continue;
            if (character.IsBarredFromOrdinaryAttackOn(mover, out _)) continue;
            if (CharmRules.RefusesToHarm(character, mover)) continue;

            enemyThreats[character] = new Dictionary<int, HashSet<Vector2Int>>();
            enemyAoOUsedThisMovement[character] = 0;
        }

        Vector2Int previousBaseSquare = mover.GridPosition;
        int previousElevationFeet = mover.ElevationFeet;

        HashSet<Vector2Int> withdrawStartSpace = suppressFirstSquareAoO
            ? new HashSet<Vector2Int>(mover.GetOccupiedSquaresAt(previousBaseSquare))
            : null;
        var seenEnemies = new Dictionary<CharacterController, bool>();

        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int currentBaseSquare = path[i];
            List<Vector2Int> previousOccupiedSquares = mover.GetOccupiedSquaresAt(previousBaseSquare);

            int arrivalElevationFeet = pathElevationsFeet != null && i < pathElevationsFeet.Count ? pathElevationsFeet[i] : previousElevationFeet;
            var stillOccupied = arrivalElevationFeet != previousElevationFeet
                ? new HashSet<Vector2Int>()
                : new HashSet<Vector2Int>(mover.GetOccupiedSquaresAt(currentBaseSquare));
            var vacatedSquares = new List<Vector2Int>(previousOccupiedSquares.Count);
            for (int s = 0; s < previousOccupiedSquares.Count; s++)
            {
                if (!stillOccupied.Contains(previousOccupiedSquares[s]))
                    vacatedSquares.Add(previousOccupiedSquares[s]);
            }

            foreach (var kvp in enemyThreats)
            {
                var enemy = kvp.Key;
                int gap = VerticalGeometry.VerticalGapToBandSquares(enemy, previousElevationFeet, moverHeightFeet);
                if (!kvp.Value.TryGetValue(gap, out HashSet<Vector2Int> threatenedSquares))
                {
                    threatenedSquares = ThreatSystem.GetThreatenedSquaresAtGap(enemy, gap, log: true);
                    kvp.Value[gap] = threatenedSquares;
                }

                bool exemptStartSpace = false;
                if (withdrawStartSpace != null)
                {
                    if (!seenEnemies.TryGetValue(enemy, out exemptStartSpace))
                    {
                        exemptStartSpace = mover.CanVisuallyPerceive(enemy);
                        seenEnemies[enemy] = exemptStartSpace;
                    }
                }

                bool provoked = false;
                Vector2Int provokedFrom = previousBaseSquare;
                for (int s = 0; s < vacatedSquares.Count; s++)
                {
                    Vector2Int square = vacatedSquares[s];
                    if (exemptStartSpace && withdrawStartSpace.Contains(square))
                        continue;
                    if (threatenedSquares.Contains(square))
                    {
                        provoked = true;
                        provokedFrom = square;
                        break;
                    }
                }

                if (!provoked)
                    continue;

                if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(enemy, mover))
                    continue;
                if (!CreatureLineOfEffect.HasLineOfEffectTo(enemy, mover, previousBaseSquare, previousElevationFeet))
                    continue;
                if (CoverRules.BlocksAttackOfOpportunityAt(enemy, mover, previousBaseSquare, previousElevationFeet, allCharacters))
                    continue;

                int usedThisMovement = enemyAoOUsedThisMovement[enemy];
                int remainingGlobal = enemy.Stats.MaxAttacksOfOpportunity - enemy.Stats.AttacksOfOpportunityUsed;

                if (usedThisMovement == 0 && remainingGlobal > 0)
                {
                    provokedAoOs.Add(new AoOThreatInfo(enemy, provokedFrom, i));
                    enemyAoOUsedThisMovement[enemy]++;
                    Debug.Log($"[ThreatSystem] Movement from base ({previousBaseSquare.x},{previousBaseSquare.y}) to ({currentBaseSquare.x},{currentBaseSquare.y}) provokes AoO from {enemy.Stats.CharacterName}");
                }
            }

            previousBaseSquare = currentBaseSquare;
            if (pathElevationsFeet != null && i < pathElevationsFeet.Count)
                previousElevationFeet = pathElevationsFeet[i];
        }

        if (provokedAoOs.Count > 0)
        {
            Debug.Log($"[ThreatSystem] Path analysis: {provokedAoOs.Count} AoOs would be provoked");
        }
        else
        {
            Debug.Log("[ThreatSystem] Path analysis: no AoOs provoked (safe path)");
        }

        return provokedAoOs;
    }
}
}
