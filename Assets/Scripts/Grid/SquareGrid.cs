using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates and manages the 20x20 square grid.
/// Each cell is positioned at (x * CellSize, y * CellSize) in world space.
/// Uses D&D 3.5 diagonal movement costs for distance calculations.
/// </summary>
public class SquareGrid : MonoBehaviour
{
    public static SquareGrid Instance { get; private set; }

    [Header("Grid Settings")]
    public int Width = 20;
    public int Height = 20;

    /// <summary>
    /// The default ceiling of the battle map in feet: a dungeon room 20 ft high (batch 16 owner question Q4's default,
    /// docs/designs/mm_specials_batch16.md; DMG p.10 and p.83 give 15- and 20-ft chambers, and DMG p.59 leaves ceiling
    /// heights to the DM).
    /// </summary>
    public const int DefaultDungeonCeilingFeet = 20;

    /// <summary>
    /// The height in feet of the map's ceiling (Q4; batch 16 step 3): no creature's space rises above it. Added at step 3
    /// and read from step 7 (climbing caps the height); a later outdoor map can lift it.
    /// </summary>
    public int CeilingFeet { get; set; } = DefaultDungeonCeilingFeet;

    [Header("References")]
    public Sprite cellSprite; // Assign a white square sprite (generated at runtime if null)

    private readonly Dictionary<Vector2Int, SquareCell> _cells = new Dictionary<Vector2Int, SquareCell>();

    public Dictionary<Vector2Int, SquareCell> Cells => _cells;

    /// <summary>The size of the generated board: its squares run from (0,0) to one less (0 before <see cref="GenerateGrid"/>).</summary>
    internal int GeneratedWidth { get; private set; }
    internal int GeneratedHeight { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    public void GenerateGrid()
    {
        // Clear existing
        foreach (Transform child in transform)
            Destroy(child.gameObject);
        _cells.Clear();
        GeneratedWidth = Mathf.Max(0, Width);
        GeneratedHeight = Mathf.Max(0, Height);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                CreateCell(x, y);
            }
        }
    }

    private void CreateCell(int x, int y)
    {
        GameObject cellGO = new GameObject();
        cellGO.transform.SetParent(transform);

        // Add sprite renderer
        SpriteRenderer sr = cellGO.AddComponent<SpriteRenderer>();
        sr.sprite = cellSprite;
        sr.color = new Color(0.85f, 0.9f, 0.8f, 1f); // light green tint
        sr.sortingOrder = 0;

        // Add collider for click detection
        BoxCollider2D col = cellGO.AddComponent<BoxCollider2D>();
        col.size = new Vector2(SquareGridUtils.CellSize * 0.95f, SquareGridUtils.CellSize * 0.95f);

        // Add SquareCell component and initialize
        SquareCell cell = cellGO.AddComponent<SquareCell>();
        cell.Init(x, y);

        _cells[new Vector2Int(x, y)] = cell;
    }

    public SquareCell GetCell(int x, int y)
    {
        Vector2Int key = new Vector2Int(x, y);
        _cells.TryGetValue(key, out SquareCell cell);
        return cell;
    }

    public float GetSquareSize()
    {
        return SquareGridUtils.CellSize;
    }

    public bool IsValidPosition(Vector2Int position)
    {
        return _cells.ContainsKey(position);
    }

    public Vector3 GetWorldPosition(Vector2Int position)
    {
        return SquareGridUtils.GridToWorld(position);
    }

    public Vector3 GetCenteredWorldPosition(Vector2Int basePosition, int sizeSquares)
    {
        Vector3 baseWorld = GetWorldPosition(basePosition);
        if (sizeSquares <= 1) return baseWorld;

        float offset = (sizeSquares - 1) * GetSquareSize() * 0.5f;
        return baseWorld + new Vector3(offset, offset, 0f);
    }

    public List<Vector2Int> GetOccupiedSquares(Vector2Int basePosition, int sizeSquares)
    {
        var occupied = new List<Vector2Int>();
        int squares = Mathf.Max(1, sizeSquares);

        for (int x = 0; x < squares; x++)
        {
            for (int y = 0; y < squares; y++)
            {
                occupied.Add(new Vector2Int(basePosition.x + x, basePosition.y + y));
            }
        }

        return occupied;
    }

    /// <summary>
    /// Whether a creature of <paramref name="sizeSquares"/> may stand with its footprint based at
    /// <paramref name="basePosition"/>: on the grid, and sharing no square with a living occupant whose space meets its own
    /// in height (batch 16 step 7, DR7: two creatures may share a square when their spaces do not overlap in height, so a
    /// flier may hold a square above another creature). The creature placed is <paramref name="ignoreOccupant"/> (every
    /// caller names it), at <paramref name="bottomFeet"/> or its current elevation; with no creature named every living
    /// occupant blocks, as before step 7.
    /// </summary>
    public bool CanPlaceCreature(
        Vector2Int basePosition,
        int sizeSquares,
        CharacterController ignoreOccupant = null,
        bool ignoreOtherOccupants = false,
        IList<CharacterController> additionalIgnoredOccupants = null,
        int? bottomFeet = null)
    {
        int squares = Mathf.Max(1, sizeSquares);
        for (int i = 0; i < squares * squares; i++)
        {
            SquareCell cell = GetCell(basePosition.x + i / squares, basePosition.y + i % squares);
            if (cell == null)
                return false;

            if (ignoreOtherOccupants)
                continue;

            if (!cell.IsOccupied)
                continue;

            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int occIndex = 0; occIndex < occupants.Count; occIndex++)
            {
                CharacterController occupant = occupants[occIndex];
                if (occupant == null)
                    continue;

                if (occupant == ignoreOccupant)
                    continue;

                if (additionalIgnoredOccupants != null && additionalIgnoredOccupants.Contains(occupant))
                    continue;

                // D&D 3.5e: Dead creatures do not block placement.
                // A dead creature's square is not considered "occupied" for
                // movement and placement purposes.
                if (occupant.Stats != null && occupant.Stats.IsDead)
                    continue;

                // A space above or below the placed creature's does not block it (batch 16 step 7, DR7).
                if (!SpacesMeetInHeight(ignoreOccupant, bottomFeet, occupant))
                    continue;

                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether <paramref name="mover"/>'s space, its bottom at <paramref name="moverBottomFeet"/> (its current elevation when
    /// null), meets <paramref name="occupant"/>'s in height (DR7: VerticalGeometry.VerticalGapSquares is 0). True with no
    /// mover, so a placement that names no creature keeps the flat rule.
    /// </summary>
    public static bool SpacesMeetInHeight(CharacterController mover, int? moverBottomFeet, CharacterController occupant)
    {
        if (mover == null || occupant == null)
            return true;
        int bottom = moverBottomFeet ?? mover.ElevationFeet;
        return VerticalGeometry.VerticalGapSquares(bottom, VerticalGeometry.HeightFeet(mover), occupant.ElevationFeet, VerticalGeometry.HeightFeet(occupant)) == 0;
    }

    public void ClearCreatureOccupancy(CharacterController character)
    {
        if (character == null) return;

        foreach (var kvp in _cells)
        {
            SquareCell cell = kvp.Value;
            if (cell == null)
                continue;

            cell.RemoveOccupant(character);
        }
    }

    public void SetCreatureOccupancy(CharacterController character, Vector2Int basePosition, int sizeSquares)
    {
        if (character == null) return;

        var occupiedSquares = GetOccupiedSquares(basePosition, sizeSquares);
        for (int i = 0; i < occupiedSquares.Count; i++)
        {
            SquareCell cell = GetCell(occupiedSquares[i]);
            if (cell == null) continue;
            cell.AddOccupant(character);
        }
    }

    public SquareCell GetCell(Vector2Int coords)
    {
        return GetCell(coords.x, coords.y);
    }

    /// <summary>
    /// Get all cells within a given D&D 3.5 square grid distance from a center coordinate.
    /// Uses Chebyshev distance as an upper bound, then filters by actual D&D 3.5 distance.
    /// </summary>
    public List<SquareCell> GetCellsInRange(Vector2Int center, int range)
    {
        List<SquareCell> result = new List<SquareCell>();
        foreach (var kvp in _cells)
        {
            if (kvp.Key == center) continue;

            // Quick Chebyshev pre-filter (always <= actual D&D distance, so it's a valid filter)
            if (SquareGridUtils.ChebyshevDistance(center, kvp.Key) > range) continue;

            if (SquareGridUtils.GetDistance(center, kvp.Key) <= range)
            {
                result.Add(kvp.Value);
            }
        }
        return result;
    }

    // ========================================================================
    // AoO-AWARE PATHFINDING (A* with threat cost)
    // ========================================================================

    /// <summary>
    /// Find a path from start to destination using A* pathfinding.
    /// Threatened squares have a very high movement cost (but are still traversable).
    /// Returns the path (excluding start). The search itself is <see cref="PathSearch"/>, made here for one destination; a
    /// decision that weighs many squares shares one (<see cref="MoveSearch"/>).
    /// </summary>
    /// <param name="start">Starting position.</param>
    /// <param name="destination">Target position.</param>
    /// <param name="threatenedSquares">Set of squares threatened by enemies. Null = no threat awareness.</param>
    /// <param name="maxRange">Maximum path length in D&D 3.5 squares.</param>
    /// <returns>AoOPathResult with the computed path and provoked AoOs.</returns>
    public AoOPathResult FindPathAoOAware(Vector2Int start, Vector2Int destination,
        HashSet<Vector2Int> threatenedSquares, int maxRange, int moverSizeSquares = 1, CharacterController mover = null,
        bool allowThroughAllies = true, bool allowThroughEnemies = false, bool allowDestinationEnemyOverlap = false,
        bool ignoreDifficultTerrain = false, int? moverBottomFeet = null, int? destinationBottomFeet = null)
    {
        // ignoreDifficultTerrain: a mover that is not a creature walking the ground (the Flaming Sphere, which rolls 30 ft a
        // round whatever the footing, PHB p.232) keeps the barrier rule but pays no difficult-terrain cost.
        return new PathSearch(this, start, threatenedSquares, maxRange, moverSizeSquares, mover, allowThroughAllies, allowThroughEnemies,
            allowDestinationEnemyOverlap, ignoreDifficultTerrain, moverBottomFeet).Find(destination, destinationBottomFeet);
    }

    /// <summary>
    /// Movement-path occupancy rules:
    /// - Intermediate path nodes may be occupied by allies (you can move through allies).
    /// - Intermediate path nodes may optionally be occupied by enemies (for maneuvers like overrun).
    /// - Destination node must be fully unoccupied by anyone except the mover itself.
    /// - Swarms (MM p.237, p.316): a swarm may end over any creature, of either side (allowDestinationEnemyOverlap, which
    ///   the callers set for a swarm), and any creature may pass through a swarm's squares (GRID-052).
    /// - An occupant whose space does not meet the mover's in height (the mover's space at moverBottomFeet, its current
    ///   elevation when null) neither blocks nor counts (batch 16 step 7, DR7): a flier passes over or ends above a
    ///   creature, and a creature walks under a flier.
    /// </summary>
    public bool CanTraversePathNode(Vector2Int basePosition, int moverSizeSquares, CharacterController mover, bool isDestinationNode,
        bool allowThroughAllies = true, bool allowThroughEnemies = false, bool allowDestinationEnemyOverlap = false, int? moverBottomFeet = null)
    {
        // Validate footprint bounds/cell existence first while ignoring occupancy.
        if (!CanPlaceCreature(basePosition, moverSizeSquares, mover, ignoreOtherOccupants: true))
            return false;

        int squares = Mathf.Max(1, moverSizeSquares);
        for (int i = 0; i < squares * squares; i++)
        {
            SquareCell cell = GetCell(basePosition.x + i / squares, basePosition.y + i % squares);
            if (cell == null)
                return false;

            if (!cell.IsOccupied)
                continue;

            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int occIndex = 0; occIndex < occupants.Count; occIndex++)
            {
                CharacterController occupant = occupants[occIndex];
                if (occupant == null || occupant == mover)
                    continue;

                // D&D 3.5e: Dead creatures do not block movement.
                // A dead creature's square can be moved through freely.
                // This is critical for Wall of Ice breach damage: if a creature
                // dies on a breached section, other creatures must still be able
                // to path through (and take pass-through cold damage).
                if (occupant.Stats != null && occupant.Stats.IsDead)
                    continue;

                // Above or below the mover's space: no contact (batch 16 step 7, DR7).
                if (!SpacesMeetInHeight(mover, moverBottomFeet, occupant))
                    continue;

                bool isAllyOccupant = mover != null && occupant.Team == mover.Team;

                // The destination is normally unoccupied, but a swarm may share the space of any creature, friend, foe or
                // another swarm (MM p.237, p.316).
                if (isDestinationNode)
                {
                    bool swarmMayShare = allowDestinationEnemyOverlap
                        && mover != null
                        && mover.Stats != null
                        && mover.Stats.IsSwarm;

                    if (!swarmMayShare)
                        return false;

                    continue;
                }

                // Anyone may move through a swarm's squares, its enemies too (MM p.316).
                if (occupant.Stats != null && occupant.Stats.IsSwarm)
                    continue;

                // During traversal, ally/enemy pass-through is controlled by the caller.
                if (isAllyOccupant)
                {
                    if (!allowThroughAllies)
                        return false;
                    continue;
                }

                if (!allowThroughEnemies)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Admissible heuristic for the weighted A* (PathSearch; ORTH_COST=2, DIAG_COST=3).
    /// h(n) = min(dx,dy)*3 + |dx-dy|*2, which equals the optimal weighted cost
    /// and is therefore both admissible and consistent.
    /// </summary>
    internal static int AStarHeuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(b.x - a.x);
        int dy = Mathf.Abs(b.y - a.y);
        int diag = Mathf.Min(dx, dy);
        int orth = Mathf.Abs(dx - dy);
        return diag * 3 + orth * 2;
    }

    /// <summary>
    /// Clear all highlights on the grid.
    /// </summary>
    public void ClearAllHighlights()
    {
        foreach (var kvp in _cells)
        {
            kvp.Value.SetHighlight(HighlightType.None);
        }
    }

    /// <summary>
    /// Highlight all cells within a spell's range with the SpellRange color (purple).
    /// Returns the list of highlighted cells for tracking.
    /// </summary>
    public List<SquareCell> HighlightSpellRange(Vector2Int origin, int range)
    {
        var highlighted = new List<SquareCell>();
        foreach (var kvp in _cells)
        {
            if (kvp.Key == origin) continue;
            if (SquareGridUtils.ChebyshevDistance(origin, kvp.Key) > range) continue;
            if (SquareGridUtils.GetDistance(origin, kvp.Key) <= range)
            {
                kvp.Value.SetHighlight(HighlightType.SpellRange);
                highlighted.Add(kvp.Value);
            }
        }
        return highlighted;
    }

    /// <summary>
    /// Clear only spell range highlights (reset SpellRange and SpellTarget cells to None).
    /// </summary>
    public void ClearSpellRangeHighlight()
    {
        foreach (var kvp in _cells)
        {
            var cell = kvp.Value;
            // Only clear spell-related highlights, preserve other highlights
            if (cell != null)
            {
                // We check the color to see if it's a spell highlight - simpler to just clear all
                cell.SetHighlight(HighlightType.None);
            }
        }
    }

    /// <summary>
    /// Get the world-space center of the grid for camera positioning.
    /// </summary>
    public Vector3 GetGridCenter()
    {
        return SquareGridUtils.GridToWorld(Width / 2, Height / 2);
    }
}