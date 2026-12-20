// ============================================================================
// LineOfEffectService.cs — Centralized line-of-effect blocking registry
//
// Maintains a list of all active ILineOfEffectBlocker instances and provides
// a single entry point for checking whether LoE is blocked between two cells.
//
// Blockers register themselves on creation and unregister on destruction.
// This replaces all hardcoded Wall of Ice LoE checks and is extensible for
// future wall spells, terrain objects, Resilient Sphere, etc.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Centralized service for line-of-effect blocking.
/// All <see cref="ILineOfEffectBlocker"/> implementations register here
/// so that any system (AoE filtering, spell targeting, AI line-of-sight)
/// can query a single method instead of checking each blocker type.
/// </summary>
public static class LineOfEffectService
{
    private static readonly List<ILineOfEffectBlocker> _blockers = new List<ILineOfEffectBlocker>();

    /// <summary>
    /// A stamp that changes whenever a blocker comes or goes or a blocker's squares change (<see cref="NotifyBlockersChanged"/>):
    /// the key of the creature-to-creature line cache (<see cref="CreatureLineOfEffect"/>; combat basics step 9).
    /// </summary>
    public static int Version { get; private set; }

    /// <summary>
    /// Call when a registered blocker's squares change (a Wall of Ice section breached, a wall's squares set again), so the
    /// cached creature lines are dropped (<see cref="Version"/>).
    /// </summary>
    public static void NotifyBlockersChanged() => Version++;

    // ═══════════════════════════════════════════════════
    // REGISTRATION
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// Register a blocker. Call this when the blocker becomes active
    /// (e.g., in Start() or OnAreaCreated()).
    /// </summary>
    public static void Register(ILineOfEffectBlocker blocker)
    {
        if (blocker == null) return;
        if (!_blockers.Contains(blocker))
        {
            _blockers.Add(blocker);
            Version++;
            Debug.Log($"[LineOfEffectService] Registered blocker: {blocker.GetType().Name} (total: {_blockers.Count})");
        }
    }

    /// <summary>
    /// Unregister a blocker. Call this when the blocker is destroyed or expires
    /// (e.g., in OnDestroy() or OnAreaExpires()).
    /// </summary>
    public static void Unregister(ILineOfEffectBlocker blocker)
    {
        if (blocker == null) return;
        if (_blockers.Remove(blocker))
        {
            Version++;
            Debug.Log($"[LineOfEffectService] Unregistered blocker: {blocker.GetType().Name} (total: {_blockers.Count})");
        }
    }

    /// <summary>
    /// Remove all registered blockers. Useful for scene cleanup / game reset.
    /// </summary>
    public static void ClearAll()
    {
        _blockers.Clear();
        Version++;
        Debug.Log("[LineOfEffectService] All blockers cleared.");
    }

    // ═══════════════════════════════════════════════════
    // QUERIES
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// Returns true if ANY registered blocker blocks line of effect
    /// from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    public static bool IsBlocked(Vector2Int from, Vector2Int to)
    {
        PruneDestroyed();
        for (int i = 0; i < _blockers.Count; i++)
        {
            if (_blockers[i].BlocksLineOfEffect(from, to))
                return true;
        }
        return false;
    }

    /// <summary>
    /// <see cref="IsBlocked(Vector2Int, Vector2Int)"/> for a line between two points at heights (R16, batch 16 step 5): the
    /// line leaves <paramref name="from"/> at <paramref name="fromFeet"/> and reaches <paramref name="to"/> at
    /// <paramref name="toFeet"/>, its height rising or falling evenly along the way. A blocker that is a zone with a top
    /// (PersistentAreaEffect.VerticalExtent a column of some height) does not block a line that is at or above its top
    /// over every one of its squares the line crosses (the square's centre within half a diagonal of the line); any other
    /// blocker blocks as on the ground. Both points on the ground: the flat test exactly.
    /// </summary>
    public static bool IsBlocked(Vector2Int from, Vector2Int to, float fromFeet, float toFeet)
    {
        PruneDestroyed();
        for (int i = 0; i < _blockers.Count; i++)
        {
            if (!_blockers[i].BlocksLineOfEffect(from, to))
                continue;
            if (PassesOverTop(_blockers[i], from, to, fromFeet, toFeet))
                continue;
            return true;
        }
        return false;
    }

    /// <summary>Whether the line passes over the top of <paramref name="blocker"/> wherever it crosses its squares (<see cref="IsBlocked(Vector2Int, Vector2Int, float, float)"/>).</summary>
    private static bool PassesOverTop(ILineOfEffectBlocker blocker, Vector2Int from, Vector2Int to, float fromFeet, float toFeet)
    {
        if (fromFeet <= 0f && toFeet <= 0f)
            return false;
        float top = ColumnTopFeet(blocker);
        if (top < 0f)
            return false;
        HashSet<Vector2Int> cells = blocker.GetBlockerCells();
        if (cells == null || cells.Count == 0)
            return false;
        Vector2 a = from;
        Vector2 d = (Vector2)to - a;
        float len2 = d.sqrMagnitude;
        if (len2 < 1e-6f)
            return false;
        bool crossedAny = false;
        foreach (Vector2Int c in cells)
        {
            float t = Mathf.Clamp01(Vector2.Dot((Vector2)c - a, d) / len2);
            Vector2 closest = a + d * t;
            if (((Vector2)c - closest).sqrMagnitude > 0.5f)
                continue; // the line does not cross this square
            crossedAny = true;
            float z = fromFeet + (toFeet - fromFeet) * t;
            if (z < top)
                return false;
        }
        return crossedAny;
    }

    /// <summary>The top in feet of <paramref name="blocker"/> (<see cref="ColumnTopFeet"/>): -1 when no line passes over it.</summary>
    internal static float TopFeetOf(ILineOfEffectBlocker blocker) => ColumnTopFeet(blocker);

    /// <summary>
    /// The live blockers, in registration order, with destroyed Unity objects dropped first (the creature-to-creature line
    /// test, <see cref="CreatureLineOfEffect"/>, reads each one's squares and its own test). The list is the service's own:
    /// read it, never change it.
    /// </summary>
    internal static List<ILineOfEffectBlocker> LiveBlockers()
    {
        PruneDestroyed();
        return _blockers;
    }

    /// <summary>
    /// Drops destroyed Unity objects from the list, bumping <see cref="Version"/> for each (a wall destroyed other than by
    /// expiry no longer blocks the cached creature lines; combat basics step 9 review). Every query that walks the list
    /// calls it first.
    /// </summary>
    private static void PruneDestroyed()
    {
        for (int i = 0; i < _blockers.Count; i++)
        {
            if (_blockers[i] == null || (_blockers[i] is Object obj && obj == null))
            {
                _blockers.RemoveAt(i);
                i--;
                Version++;
            }
        }
    }

    /// <summary>
    /// Whether a gaze passes <paramref name="blocker"/> (<see cref="IGazeTransparentBlocker"/>: a Wall of Force, PHB
    /// p.299 "gaze attacks can operate through"). The creature-to-creature gaze and sight line leaves such blockers out
    /// (CreatureLineOfEffect.HasGazeLine; combat basics step 9 review).
    /// </summary>
    internal static bool LetsGazeThrough(ILineOfEffectBlocker blocker) => blocker is IGazeTransparentBlocker;

    /// <summary>
    /// The top in feet of a blocker that is a zone with a top (PersistentAreaEffect.VerticalExtent a column of some height);
    /// -1 for any other blocker (a floor-to-ceiling wall, a sphere: no line passes over it).
    /// </summary>
    private static float ColumnTopFeet(ILineOfEffectBlocker blocker)
    {
        if (!(blocker is PersistentAreaEffect zone))
            return -1f;
        AreaVolume extent = zone.VerticalExtent;
        if (extent == null || extent.Kind != AreaVolumeKind.Column || extent.HeightFeet <= 0)
            return -1f;
        return extent.OriginFeet + extent.HeightFeet;
    }

    /// <summary>
    /// Whether a line at <paramref name="lineFeet"/> over <paramref name="cell"/> clears every blocker that owns that square
    /// (batch 16 step 5 review): each is a zone with a top at or below the line (<see cref="ColumnTopFeet"/>). A blocker
    /// with no top (Wall of Ice and Wall of Force to the ceiling, a Resilient Sphere) is never cleared. True when no
    /// blocker owns the square.
    /// </summary>
    public static bool ClearsBlockersAt(Vector2Int cell, float lineFeet)
    {
        for (int i = 0; i < _blockers.Count; i++)
        {
            ILineOfEffectBlocker blocker = _blockers[i];
            if (blocker == null || (blocker is Object obj && obj == null))
                continue;
            HashSet<Vector2Int> cells = blocker.GetBlockerCells();
            if (cells == null || !cells.Contains(cell))
                continue;
            float top = ColumnTopFeet(blocker);
            if (top < 0f || lineFeet < top)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Returns the combined set of all "blocker-owned" cells from every
    /// active blocker. These cells should typically NOT be filtered out
    /// by AoE LoE filtering (e.g., a fireball can still hit a Wall cell).
    /// </summary>
    public static HashSet<Vector2Int> GetAllBlockerCells()
    {
        var allCells = new HashSet<Vector2Int>();
        PruneDestroyed();
        for (int i = 0; i < _blockers.Count; i++)
        {
            HashSet<Vector2Int> cells = _blockers[i].GetBlockerCells();
            if (cells != null && cells.Count > 0)
                allCells.UnionWith(cells);
        }
        return allCells;
    }

    /// <summary>
    /// Returns the current number of registered blockers.
    /// Useful for debugging and tests.
    /// </summary>
    public static int BlockerCount => _blockers.Count;

    /// <summary>
    /// Returns true if there are any active blockers registered.
    /// Quick early-out check for performance.
    /// </summary>
    public static bool HasBlockers => _blockers.Count > 0;
}
