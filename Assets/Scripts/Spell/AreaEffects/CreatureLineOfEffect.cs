// ============================================================================
// CreatureLineOfEffect.cs — line of effect from one creature's space to another's
//
// Combat basics step 9 (docs/designs/combat_basics.md, reading R10; GRID-009, GRID-037), its lines corrected by batch 17
// step 4 (docs/designs/fair_sight_batch17.md, reading R2; GRID-055, GRID-056). Areas keep AoESystem's own centre-line test;
// this is the creature-to-creature test that attacks, single-target spells, gazes, sights, single-target monster abilities
// and Turn Undead read, PC and NPC alike. Sight walks the same lines with other blockers (Combat/Core/SightZones.cs); cover
// has its own corner lines (CoverRules, IsLineBlocked below).
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One creature-to-creature line-of-effect test (delegated RAW readings: R10 of combat basics, 2026-12-19, and R2 of batch 17,
/// 2026-12-24, recorded in docs/systems/RULES_COVERAGE.md 4.1). It reads the blockers registered with
/// <see cref="LineOfEffectService"/> (Wall of Ice's intact sections, Wall of Force, a Resilient Sphere) and their tops
/// (<see cref="LineOfEffectService.TopFeetOf"/>, the rule <see cref="LineOfEffectService.ClearsBlockersAt"/> applies to
/// areas), so it agrees with the areas' blockers. Wall of Fire is no blocker: it blocks sight, not effect (PHB p.298;
/// SightZones). A gaze passes a Wall of Force (<see cref="HasGazeLine"/>, PHB p.299).
/// <para>
/// <b>The rule</b> (PHB p.176, p.310): there is line of effect when at least one straight line from a point of the one space
/// to a point of the other is clear, and a line that even touches a blocking square is not. The lines tried run between nine
/// points of each square of the two spaces: its corners and the middles of its edges, both drawn in by a hair, and its centre
/// (<see cref="AnyClearLine{T}"/>). So a creature beside a wall is not cut off by its own corner, and a wall one square wide
/// stands between two creatures on either side of it in the same row, its last section too. Nothing slips between two blocking
/// squares that meet at a corner, since a square counts with its edges. The creatures' own squares never block.
/// </para>
/// <para>
/// <b>Heights:</b> each line runs between the middle heights of the two creatures, on the ground as aloft, and a blocking
/// square counts only where the line is below its top: a wall no higher than half a creature's height leaves it line of effect
/// (PHB p.151 makes such a low obstacle cover, not total cover), and a line over a wall's top clears it. Walls cast in play
/// reach the ceiling, so only a zone with a top is ever cleared.
/// </para>
/// A Resilient Sphere seals its own squares: a creature inside reaches only the creatures inside the same
/// sphere, and the sphere's squares block a line between two creatures outside it (PHB p.258: nothing passes through the
/// sphere). Callers that test the sphere's boundary themselves (AttackLegality's Sphere check, with its own reason) pass
/// <c>sphereBoundaries: false</c>, so a targeted dispel aimed at a sphere from outside reaches it (PHB p.258).
/// <para>
/// Pure; no dice. Free while no blocker stands (<see cref="LineOfEffectService.HasBlockers"/>), and each answer is cached
/// per pair of spaces until a blocker changes (<see cref="LineOfEffectService.Version"/>) or a creature's turn starts
/// (<see cref="ClearCache"/>), for the AI's many candidates (combat basics plan section 9, decision time).
/// </para>
/// </summary>
public static class CreatureLineOfEffect
{
    /// <summary>A creature's space for the line test: its squares (a square <see cref="Size"/> wide from <see cref="Base"/>) and its heights.</summary>
    public readonly struct Space
    {
        public readonly Vector2Int Base;
        public readonly int Size;
        public readonly int BottomFeet;
        public readonly float HeightFeet;

        public Space(Vector2Int baseSquare, int size, int bottomFeet, float heightFeet)
        {
            Base = baseSquare;
            Size = Mathf.Max(1, size);
            BottomFeet = Mathf.Max(0, bottomFeet);
            HeightFeet = heightFeet > 0f ? heightFeet : VerticalGeometry.GroundBandHeightFeet;
        }

        /// <summary><paramref name="c"/>'s space where it stands now.</summary>
        public static Space Of(CharacterController c)
            => new Space(c.GridPosition, c.GetCurrentSpaceSquares(), c.ElevationFeet, VerticalGeometry.HeightFeet(c));

        /// <summary><paramref name="c"/>'s space with its lower-left square at <paramref name="baseSquare"/> and its bottom at <paramref name="bottomFeet"/>.</summary>
        public static Space At(CharacterController c, Vector2Int baseSquare, int bottomFeet)
            => new Space(baseSquare, c.GetCurrentSpaceSquares(), bottomFeet, VerticalGeometry.HeightFeet(c));

        /// <summary>
        /// Whether the space reaches the ground band (VerticalGeometry.GroundBandHeightFeet; elevations come in 5-ft steps,
        /// so a space at elevation 0). A space that does not is aloft.
        /// </summary>
        public bool OnGround => BottomFeet < VerticalGeometry.GroundBandHeightFeet;

        public bool Contains(Vector2Int square)
            => square.x >= Base.x && square.x < Base.x + Size && square.y >= Base.y && square.y < Base.y + Size;

        /// <summary>The middle of the space in corner units (square (x, y) spans x..x+1, y..y+1).</summary>
        public Vector2 Middle => new Vector2(Base.x + Size * 0.5f, Base.y + Size * 0.5f);

        /// <summary>The height in feet of the middle of the space.</summary>
        public float MiddleFeet => BottomFeet + HeightFeet * 0.5f;

        public bool Overlaps(Space other)
            => Base.x < other.Base.x + other.Size && other.Base.x < Base.x + Size
               && Base.y < other.Base.y + other.Size && other.Base.y < Base.y + Size;

        /// <summary>
        /// Whether the two spaces are adjacent, or share a square: the nearest squares' horizontal count with DR10's vertical
        /// term (the threat count, Chebyshev) is at most 1. "Within 5 feet" for the melee cover rule, for concealment from an
        /// adjacent attacker and for the fogs (PHB p.151, p.152, p.232).
        /// </summary>
        public bool IsAdjacentTo(Space o)
        {
            return ReachSquaresTo(o) <= 1;
        }

        /// <summary>
        /// The distance in squares between the nearest squares of the two spaces, diagonals 1-2-1 and heights included
        /// (VerticalGeometry.SpaceDistanceSquares without lists of squares): the range of darkvision and of a light.
        /// </summary>
        public int DistanceSquaresTo(Space o)
        {
            Vector2Int gap = GapTo(o, out int v);
            return VerticalGeometry.Combine(SquareGridUtils.GetDistance(Vector2Int.zero, gap), v, chebyshev: false);
        }

        /// <summary>The same by the melee reach count, where every diagonal is one square.</summary>
        public int ReachSquaresTo(Space o)
        {
            Vector2Int gap = GapTo(o, out int v);
            return VerticalGeometry.Combine(Mathf.Max(gap.x, gap.y), v, chebyshev: true);
        }

        private Vector2Int GapTo(Space o, out int vertical)
        {
            vertical = VerticalGeometry.VerticalGapSquares(BottomFeet, HeightFeet, o.BottomFeet, o.HeightFeet);
            return new Vector2Int(Mathf.Max(0, Mathf.Max(Base.x - (o.Base.x + o.Size - 1), o.Base.x - (Base.x + Size - 1))),
                Mathf.Max(0, Mathf.Max(Base.y - (o.Base.y + o.Size - 1), o.Base.y - (Base.y + Size - 1))));
        }
    }

    // ── The public tests ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Whether <paramref name="from"/> has line of effect to <paramref name="to"/> where both stand now (the class summary). True for a creature and itself, and for a missing one (the caller's own test).</summary>
    public static bool HasLineOfEffect(CharacterController from, CharacterController to)
        => HasLineOfEffect(from, to, sphereBoundaries: true);

    /// <summary>
    /// <see cref="HasLineOfEffect(CharacterController, CharacterController)"/>; with <paramref name="sphereBoundaries"/>
    /// false, a Resilient Sphere that holds either creature is left to the caller's own boundary test
    /// (AttackLegality's Sphere check).
    /// </summary>
    public static bool HasLineOfEffect(CharacterController from, CharacterController to, bool sphereBoundaries)
    {
        if (from == null || to == null || from == to || !LineOfEffectService.HasBlockers)
            return true;
        return Lookup(Space.Of(from), Space.Of(to), sphereBoundaries, gazePasses: false);
    }

    /// <summary>
    /// The gaze and sight line from <paramref name="from"/> to <paramref name="to"/> where both stand now: line of effect
    /// with the blockers a gaze passes left out (<see cref="IGazeTransparentBlocker"/>: a Wall of Force, PHB p.299 "gaze
    /// attacks can operate through" it, and it is invisible). GazeRules' looking, sight and active gaze tests read it
    /// (GRID-037; combat basics step 9 review).
    /// </summary>
    public static bool HasGazeLine(CharacterController from, CharacterController to)
    {
        if (from == null || to == null || from == to || !LineOfEffectService.HasBlockers)
            return true;
        return Lookup(Space.Of(from), Space.Of(to), sphereBoundaries: true, gazePasses: true);
    }

    /// <summary>
    /// Whether <paramref name="from"/> where it stands has line of effect to <paramref name="to"/> with its space at
    /// <paramref name="toBase"/> and its bottom at <paramref name="toBottomFeet"/> (a square the mover leaves, a square the AI weighs).
    /// </summary>
    public static bool HasLineOfEffectTo(CharacterController from, CharacterController to, Vector2Int toBase, int toBottomFeet)
    {
        if (from == null || to == null || from == to || !LineOfEffectService.HasBlockers)
            return true;
        return Lookup(Space.Of(from), Space.At(to, toBase, toBottomFeet), sphereBoundaries: true, gazePasses: false);
    }

    /// <summary>Whether a creature in space <paramref name="from"/> has line of effect to one in space <paramref name="to"/> (cached).</summary>
    public static bool HasLineOfEffect(Space from, Space to, bool sphereBoundaries = true)
        => !LineOfEffectService.HasBlockers || Lookup(from, to, sphereBoundaries, gazePasses: false);

    /// <summary>Drops the cached lines (the start of every creature's turn, GameManager.BeginCombatantTurn; a blocker change drops them by itself).</summary>
    public static void ClearCache() => _cache.Clear();

    // ── The cache ────────────────────────────────────────────────────────────────────────────────────────────────

    private const int MaxCacheEntries = 4096;
    private static readonly Dictionary<PairKey, bool> _cache = new Dictionary<PairKey, bool>();
    private static int _cacheVersion = int.MinValue;

    private static bool Lookup(Space from, Space to, bool sphereBoundaries, bool gazePasses)
    {
        if (_cacheVersion != LineOfEffectService.Version)
        {
            _cache.Clear();
            _cacheVersion = LineOfEffectService.Version;
        }
        var key = new PairKey(from, to, (sphereBoundaries ? 1 : 0) | (gazePasses ? 2 : 0));
        if (_cache.TryGetValue(key, out bool cached))
            return cached;
        bool clear = Compute(from, to, sphereBoundaries, gazePasses);
        // A blocker destroyed during the walk bumps the version (LineOfEffectService.PruneDestroyed): start the table again.
        if (_cacheVersion != LineOfEffectService.Version)
        {
            _cache.Clear();
            _cacheVersion = LineOfEffectService.Version;
        }
        if (_cache.Count >= MaxCacheEntries)
            _cache.Clear();
        _cache[key] = clear;
        return clear;
    }

    /// <summary>Two spaces and a caller's mode, as a cache key (this test's and SightZones').</summary>
    internal readonly struct PairKey : IEquatable<PairKey>
    {
        private readonly int _fx, _fy, _fs, _fb, _fh, _tx, _ty, _ts, _tb, _th;
        private readonly int _mode;

        public PairKey(Space from, Space to, int mode)
        {
            _fx = from.Base.x; _fy = from.Base.y; _fs = from.Size; _fb = from.BottomFeet; _fh = Mathf.RoundToInt(from.HeightFeet * 2f);
            _tx = to.Base.x; _ty = to.Base.y; _ts = to.Size; _tb = to.BottomFeet; _th = Mathf.RoundToInt(to.HeightFeet * 2f);
            _mode = mode;
        }

        public bool Equals(PairKey o)
            => _fx == o._fx && _fy == o._fy && _fs == o._fs && _fb == o._fb && _fh == o._fh
               && _tx == o._tx && _ty == o._ty && _ts == o._ts && _tb == o._tb && _th == o._th && _mode == o._mode;

        public override bool Equals(object obj) => obj is PairKey o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = _fx;
                h = h * 397 ^ _fy; h = h * 397 ^ _fs; h = h * 397 ^ _fb; h = h * 397 ^ _fh;
                h = h * 397 ^ _tx; h = h * 397 ^ _ty; h = h * 397 ^ _ts; h = h * 397 ^ _tb; h = h * 397 ^ _th;
                return h * 4 + _mode;
            }
        }
    }

    // ── The test ─────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The blocking squares of the walk in progress, each with its top (reused: the test is never re-entered).</summary>
    private static readonly Dictionary<Vector2Int, float> _solidScratch = new Dictionary<Vector2Int, float>();

    private static bool Compute(Space from, Space to, bool sphereBoundaries, bool gazePasses)
    {
        if (from.Overlaps(to) && VerticalGeometry.VerticalGapSquares(from.BottomFeet, from.HeightFeet, to.BottomFeet, to.HeightFeet) == 0)
            return true; // the two share space (a swarm on its prey, a pin release)

        Dictionary<Vector2Int, float> solid = _solidScratch;
        solid.Clear();
        if (!CollectSolidSquares(from, to, sphereBoundaries, gazePasses, solid))
            return false;
        if (solid.Count == 0)
            return true;

        var test = new SolidTest { Solid = solid };
        return AnyClearLine(from, to, ref test);
    }

    // ── The lines (batch 17 step 4, R2) ──────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One line between two spaces: its ends in corner units (square (x, y) spans x..x+1, y..y+1) with their heights in feet
    /// (rising or falling evenly between them), and the square of each space the end lies in.
    /// </summary>
    internal struct Line
    {
        public Vector2 P, Q;
        public float PFeet, QFeet;
        public Vector2Int PSquare, QSquare;
    }

    /// <summary>What may stop a line: walls for an effect (<see cref="SolidTest"/>), opaque and foggy areas for sight (SightZones).</summary>
    internal interface ILineTest
    {
        bool IsClear(in Line line);
    }

    /// <summary>How far a square's corners and edge middles are drawn in, in squares.</summary>
    private const float Inset = 0.01f;

    /// <summary>The nine points of a square, by coordinate: the middle first, so the line between two centres is tried first.</summary>
    private static readonly float[] PointOffsets = { 0.5f, Inset, 1f - Inset };

    /// <summary>
    /// Whether <paramref name="test"/> lets any line between the two spaces through (PHB p.310: any clear line is enough): the
    /// lines between nine points of each square of the one and nine of each square of the other (the class summary), at the two
    /// middle heights. The one walk for line of effect and for sight.
    /// </summary>
    internal static bool AnyClearLine<T>(Space from, Space to, ref T test) where T : struct, ILineTest
    {
        var line = new Line { PFeet = from.MiddleFeet, QFeet = to.MiddleFeet };
        for (int ax = from.Base.x; ax < from.Base.x + from.Size; ax++)
            for (int ay = from.Base.y; ay < from.Base.y + from.Size; ay++)
                for (int bx = to.Base.x; bx < to.Base.x + to.Size; bx++)
                    for (int by = to.Base.y; by < to.Base.y + to.Size; by++)
                    {
                        line.PSquare = new Vector2Int(ax, ay);
                        line.QSquare = new Vector2Int(bx, by);
                        for (int p = 0; p < 9; p++)
                        {
                            line.P = new Vector2(ax + PointOffsets[p / 3], ay + PointOffsets[p % 3]);
                            for (int q = 0; q < 9; q++)
                            {
                                line.Q = new Vector2(bx + PointOffsets[q / 3], by + PointOffsets[q % 3]);
                                if (test.IsClear(in line))
                                    return true;
                            }
                        }
                    }
        return false;
    }

    /// <summary>A line of effect: clear when it touches no blocking square below that square's top.</summary>
    private struct SolidTest : ILineTest
    {
        public Dictionary<Vector2Int, float> Solid;

        public bool IsClear(in Line line)
        {
            foreach (KeyValuePair<Vector2Int, float> entry in Solid)
                if (TouchesSquare(line.P, line.Q, entry.Key, out float t0, out float t1)
                    && Mathf.Min(Mathf.Lerp(line.PFeet, line.QFeet, t0), Mathf.Lerp(line.PFeet, line.QFeet, t1)) < entry.Value)
                    return false;
            return true;
        }
    }

    /// <summary>How near a line passes a square to touch it, in squares: well under <see cref="Inset"/>, well over a float's error.</summary>
    private const float TouchEps = 1e-3f;

    /// <summary>
    /// Whether the segment from <paramref name="p"/> to <paramref name="q"/> (corner units) meets square
    /// <paramref name="square"/>, its edges and corners included (PHB p.310: a line that even touches a blocking square is not
    /// clear); <paramref name="t0"/>..<paramref name="t1"/> is the part that does (0 at p, 1 at q).
    /// </summary>
    internal static bool TouchesSquare(Vector2 p, Vector2 q, Vector2Int square, out float t0, out float t1)
    {
        t0 = 0f;
        t1 = 1f;
        return ClipClosed(q.x - p.x, p.x - square.x, ref t0, ref t1) && ClipClosed(q.y - p.y, p.y - square.y, ref t0, ref t1);
    }

    /// <summary>The part of t0..t1 for which start + t·d lies in 0..1, widened by <see cref="TouchEps"/>.</summary>
    private static bool ClipClosed(float d, float start, ref float t0, ref float t1)
    {
        const float lo = -TouchEps, hi = 1f + TouchEps;
        if (Mathf.Abs(d) < PointEps)
            return start >= lo && start <= hi;
        float a = (lo - start) / d, b = (hi - start) / d;
        if (a > b)
        {
            float swap = a;
            a = b;
            b = swap;
        }
        if (a > t0) t0 = a;
        if (b < t1) t1 = b;
        return t0 <= t1;
    }

    /// <summary>
    /// The blocking squares between the two spaces into <paramref name="solid"/>, each with the top in feet above which a
    /// line clears it (<see cref="float.PositiveInfinity"/> for a blocker with no top: a floor-to-ceiling wall, a sphere;
    /// the highest top when several blockers own a square), within the two spaces' bounding box and one square round it;
    /// the creatures' own squares never block. A blocker that holds one of the two creatures (a creature inside a Resilient
    /// Sphere), or one that names no squares of its own, is asked square to square instead: false when it blocks every
    /// pair of squares of the two spaces. With <paramref name="gazePasses"/> a blocker a gaze passes
    /// (<see cref="LineOfEffectService.LetsGazeThrough"/>) is left out.
    /// </summary>
    private static bool CollectSolidSquares(Space from, Space to, bool sphereBoundaries, bool gazePasses, Dictionary<Vector2Int, float> solid)
    {
        int minX = Mathf.Min(from.Base.x, to.Base.x) - 1, maxX = Mathf.Max(from.Base.x + from.Size, to.Base.x + to.Size);
        int minY = Mathf.Min(from.Base.y, to.Base.y) - 1, maxY = Mathf.Max(from.Base.y + from.Size, to.Base.y + to.Size);
        List<ILineOfEffectBlocker> blockers = LineOfEffectService.LiveBlockers();
        for (int i = 0; i < blockers.Count; i++)
        {
            ILineOfEffectBlocker blocker = blockers[i];
            if (gazePasses && LineOfEffectService.LetsGazeThrough(blocker))
                continue;
            HashSet<Vector2Int> cells = blocker.GetBlockerCells();
            if (cells == null || cells.Count == 0)
            {
                if (BlocksEveryPair(blocker, from, to))
                    return false;
                continue;
            }
            if (Holds(blocker, cells, from) || Holds(blocker, cells, to))
            {
                if (sphereBoundaries && BlocksEveryPair(blocker, from, to))
                    return false;
                continue;
            }
            float top = LineOfEffectService.TopFeetOf(blocker);
            if (top < 0f)
                top = float.PositiveInfinity;
            foreach (Vector2Int c in cells)
            {
                if (c.x < minX || c.x > maxX || c.y < minY || c.y > maxY || from.Contains(c) || to.Contains(c))
                    continue;
                if (!solid.TryGetValue(c, out float known) || top > known)
                    solid[c] = top;
            }
        }
        return true;
    }

    // ── The cover step's access (combat basics step 10, CoverRules) ──────────────────────────────────────────────

    /// <summary>
    /// The squares that block line of effect between the two spaces, each with its top (as the line test collects them),
    /// into <paramref name="solid"/>, for the cover lines (CoverRules, combat basics step 10). A Resilient Sphere that
    /// holds either creature is left to its own boundary test, as AttackLegality's Sphere check does. False when a blocker
    /// that names no squares blocks every pair (total cover).
    /// </summary>
    internal static bool CollectBlockingSquares(Space from, Space to, Dictionary<Vector2Int, float> solid)
    {
        solid.Clear();
        if (!LineOfEffectService.HasBlockers)
            return true;
        return CollectSolidSquares(from, to, sphereBoundaries: false, gazePasses: false, solid);
    }

    /// <summary>
    /// The squares that block line of effect between the corner-lattice point <paramref name="point"/> (an area's point of
    /// origin) and the space <paramref name="to"/>, each with its top, into <paramref name="solid"/> (within the two's
    /// bounding box and one square round it; the space's own squares never block; a blocker that holds the space, or one
    /// that names no squares, is left out). For the Reflex cover test from an effect's point of origin (CoverRules).
    /// </summary>
    internal static void CollectBlockingSquaresFromPoint(Vector2 point, Space to, Dictionary<Vector2Int, float> solid)
    {
        solid.Clear();
        if (!LineOfEffectService.HasBlockers)
            return;
        int px = Mathf.FloorToInt(point.x + PointEps), py = Mathf.FloorToInt(point.y + PointEps);
        int minX = Mathf.Min(px, to.Base.x) - 1, maxX = Mathf.Max(px, to.Base.x + to.Size);
        int minY = Mathf.Min(py, to.Base.y) - 1, maxY = Mathf.Max(py, to.Base.y + to.Size);
        List<ILineOfEffectBlocker> blockers = LineOfEffectService.LiveBlockers();
        for (int i = 0; i < blockers.Count; i++)
        {
            ILineOfEffectBlocker blocker = blockers[i];
            HashSet<Vector2Int> cells = blocker.GetBlockerCells();
            if (cells == null || cells.Count == 0 || Holds(blocker, cells, to))
                continue;
            float top = LineOfEffectService.TopFeetOf(blocker);
            if (top < 0f)
                top = float.PositiveInfinity;
            foreach (Vector2Int c in cells)
            {
                if (c.x < minX || c.x > maxX || c.y < minY || c.y > maxY || to.Contains(c))
                    continue;
                if (!solid.TryGetValue(c, out float known) || top > known)
                    solid[c] = top;
            }
        }
    }

    /// <summary>
    /// Whether the segment from <paramref name="p"/> to <paramref name="q"/> (corner units) meets the open interior of
    /// square <paramref name="square"/>; <paramref name="t0"/>..<paramref name="t1"/> is the part inside (0 at p, 1 at q).
    /// Touching an edge or a corner does not count. The cover step's creature squares (soft cover) read it.
    /// </summary>
    internal static bool SegmentEntersSquare(Vector2 p, Vector2 q, Vector2Int square, out float t0, out float t1)
        => EntersInterior(p, q - p, square, out t0, out t1);

    /// <summary>Whether <paramref name="space"/> stands among the blocker's squares below its top (inside a Resilient Sphere).</summary>
    private static bool Holds(ILineOfEffectBlocker blocker, HashSet<Vector2Int> cells, Space space)
    {
        float top = LineOfEffectService.TopFeetOf(blocker);
        if (top >= 0f && space.BottomFeet >= top)
            return false; // above the blocker's top
        for (int x = space.Base.x; x < space.Base.x + space.Size; x++)
            for (int y = space.Base.y; y < space.Base.y + space.Size; y++)
                if (cells.Contains(new Vector2Int(x, y)))
                    return true;
        return false;
    }

    /// <summary>The blocker's own square-to-square test: true when it blocks every pair of a square of each space.</summary>
    private static bool BlocksEveryPair(ILineOfEffectBlocker blocker, Space from, Space to)
    {
        for (int ax = from.Base.x; ax < from.Base.x + from.Size; ax++)
            for (int ay = from.Base.y; ay < from.Base.y + from.Size; ay++)
                for (int bx = to.Base.x; bx < to.Base.x + to.Size; bx++)
                    for (int by = to.Base.y; by < to.Base.y + to.Size; by++)
                        if (!blocker.BlocksLineOfEffect(new Vector2Int(ax, ay), new Vector2Int(bx, by)))
                            return false;
        return true;
    }

    private const float PointEps = 1e-5f;
    private const float ParamEps = 1e-6f;

    /// <summary>Whether two coordinates of the corner lattice are the same (a float tolerance, no distance).</summary>
    private static bool Near(float a, float b) => a - b < PointEps && b - a < PointEps;

    /// <summary>Whether a line at <paramref name="lineFeet"/> over square <paramref name="c"/> clears it: no blocker owns it, or the line is at or above its top.</summary>
    private static bool Clears(Dictionary<Vector2Int, float> solid, Vector2Int c, float lineFeet)
        => !solid.TryGetValue(c, out float top) || lineFeet >= top;

    /// <summary>
    /// Whether the straight line from <paramref name="p"/> (height <paramref name="pFeet"/>) to <paramref name="q"/>
    /// (<paramref name="qFeet"/>), in corner units (square (x, y) spans x..x+1, y..y+1; its height rising or falling
    /// evenly), is blocked, by the test of the cover corner rules (PHB p.150-151: a line that passes "through" a square; only
    /// CoverRules asks it, the line of effect itself being <see cref="AnyClearLine{T}"/>), by <paramref name="solid"/> (each blocking square with its top in feet,
    /// <see cref="float.PositiveInfinity"/> for one with no top): it passes through the interior of a blocking square,
    /// runs along the border of two, or passes the point where two meet corner to corner, below their tops. With
    /// <paramref name="pSpace"/> and <paramref name="qSpace"/> (the ends are corners of those spaces), a
    /// line that leaves a corner of a creature's own square between two blocking squares meeting there is blocked too.
    /// </summary>
    public static bool IsLineBlocked(Vector2 p, Vector2 q, float pFeet, float qFeet, Dictionary<Vector2Int, float> solid, Space? pSpace, Space? qSpace)
    {
        if (solid == null || solid.Count == 0)
            return false;
        Vector2 d = q - p;

        // 1. Through the interior of a blocking square.
        foreach (KeyValuePair<Vector2Int, float> entry in solid)
        {
            Vector2Int c = entry.Key;
            if (!EntersInterior(p, d, c, out float t0, out float t1))
                continue;
            float z = Mathf.Min(Mathf.Lerp(pFeet, qFeet, t0), Mathf.Lerp(pFeet, qFeet, t1));
            if (z < entry.Value)
                return true;
        }

        // 2. Along the border of two blocking squares (an axis-parallel line on a grid line).
        if (Mathf.Abs(d.x) < PointEps || Mathf.Abs(d.y) < PointEps)
        {
            if (RunsAlongSolidBorder(p, q, pFeet, qFeet, solid))
                return true;
        }

        // 3. Through the point where two blocking squares meet corner to corner, inside the line.
        foreach (KeyValuePair<Vector2Int, float> entry in solid)
        {
            Vector2Int c = entry.Key;
            if (SlipsThroughCorner(p, d, pFeet, qFeet, c, c + new Vector2Int(1, 1), new Vector2(c.x + 1, c.y + 1), solid)
                || SlipsThroughCorner(p, d, pFeet, qFeet, c, c + new Vector2Int(1, -1), new Vector2(c.x + 1, c.y), solid))
                return true;
        }

        // 4. Out of a corner of the creature's own square between two blocking squares that meet there.
        if (pSpace.HasValue && LeavesThroughPinch(p, d, pFeet, pSpace.Value, solid))
            return true;
        if (qSpace.HasValue && LeavesThroughPinch(q, -d, qFeet, qSpace.Value, solid))
            return true;
        return false;
    }

    /// <summary>Whether the segment p + t·d (t in 0..1) meets the open interior of square <paramref name="c"/>; t0..t1 is the part inside.</summary>
    private static bool EntersInterior(Vector2 p, Vector2 d, Vector2Int c, out float t0, out float t1)
    {
        t0 = 0f;
        t1 = 1f;
        if (!ClipOpen(-d.x, p.x - c.x, ref t0, ref t1)) return false;
        if (!ClipOpen(d.x, c.x + 1 - p.x, ref t0, ref t1)) return false;
        if (!ClipOpen(-d.y, p.y - c.y, ref t0, ref t1)) return false;
        if (!ClipOpen(d.y, c.y + 1 - p.y, ref t0, ref t1)) return false;
        return t1 - t0 > ParamEps;
    }

    /// <summary>Liang-Barsky for the open half-plane a·t &lt; b.</summary>
    private static bool ClipOpen(float a, float b, ref float t0, ref float t1)
    {
        if (Mathf.Abs(a) < PointEps)
            return b > PointEps; // parallel: strictly inside, or not at all
        float r = b / a;
        if (a < 0f)
        {
            if (r > t0) t0 = r;
        }
        else if (r < t1)
        {
            t1 = r;
        }
        return t0 < t1;
    }

    private static bool RunsAlongSolidBorder(Vector2 p, Vector2 q, float pFeet, float qFeet, Dictionary<Vector2Int, float> solid)
    {
        bool vertical = Near(q.x, p.x);
        float line = vertical ? p.x : p.y;
        int k = Mathf.RoundToInt(line);
        if (!Near(line, k))
            return false; // not on a grid line
        float a = vertical ? Mathf.Min(p.y, q.y) : Mathf.Min(p.x, q.x);
        float b = vertical ? Mathf.Max(p.y, q.y) : Mathf.Max(p.x, q.x);
        float from = vertical ? p.y : p.x, span = (vertical ? q.y : q.x) - from;
        foreach (KeyValuePair<Vector2Int, float> entry in solid)
        {
            Vector2Int c = entry.Key;
            // c on the far side of the grid line (x == k or y == k) with its neighbour on the near side also blocking.
            if ((vertical ? c.x : c.y) != k)
                continue;
            Vector2Int other = vertical ? new Vector2Int(k - 1, c.y) : new Vector2Int(c.x, k - 1);
            if (!solid.ContainsKey(other))
                continue;
            float lo = vertical ? c.y : c.x, hi = lo + 1f;
            float oLo = Mathf.Max(a, lo), oHi = Mathf.Min(b, hi);
            if (oHi - oLo <= PointEps)
                continue;
            float mid = (oLo + oHi) * 0.5f;
            float t = Mathf.Abs(span) > PointEps ? Mathf.Clamp01((mid - from) / span) : 0f;
            float z = Mathf.Lerp(pFeet, qFeet, t);
            if (!Clears(solid, c, z) && !Clears(solid, other, z))
                return true;
        }
        return false;
    }

    private static bool SlipsThroughCorner(Vector2 p, Vector2 d, float pFeet, float qFeet, Vector2Int a, Vector2Int b, Vector2 corner, Dictionary<Vector2Int, float> solid)
    {
        if (!solid.ContainsKey(b))
            return false;
        float len2 = d.sqrMagnitude;
        if (len2 < PointEps * PointEps)
            return false;
        Vector2 w = corner - p;
        float cross = d.x * w.y - d.y * w.x;
        if (Mathf.Abs(cross) > PointEps * Mathf.Sqrt(len2))
            return false; // the line misses the point
        float t = Vector2.Dot(w, d) / len2;
        if (t <= ParamEps || t >= 1f - ParamEps)
            return false; // an end of the line (rule 4's)
        float z = Mathf.Lerp(pFeet, qFeet, t);
        return !Clears(solid, a, z) && !Clears(solid, b, z);
    }

    /// <summary>
    /// Whether a line leaving <paramref name="corner"/> (a corner of <paramref name="space"/>, on the ground, at
    /// <paramref name="cornerFeet"/>) in direction <paramref name="d"/> passes between two blocking squares that meet at
    /// that corner: the corner touches one square of the space, the two squares on the other diagonal block there, and the
    /// line heads into the quarter of the square opposite the creature's (or the two creatures share that corner and
    /// nothing heads anywhere).
    /// </summary>
    private static bool LeavesThroughPinch(Vector2 corner, Vector2 d, float cornerFeet, Space space, Dictionary<Vector2Int, float> solid)
    {
        int px = Mathf.RoundToInt(corner.x), py = Mathf.RoundToInt(corner.y);
        if (!Near(corner.x, px) || !Near(corner.y, py))
            return false;
        Vector2Int own = default;
        int owned = 0;
        for (int sx = px - 1; sx <= px; sx++)
            for (int sy = py - 1; sy <= py; sy++)
                if (space.Contains(new Vector2Int(sx, sy)))
                {
                    own = new Vector2Int(sx, sy);
                    owned++;
                }
        if (owned != 1)
            return false; // an edge or the inside of the space: no diagonal pair of other squares meets here
        var opposite = new Vector2Int(2 * px - 1 - own.x, 2 * py - 1 - own.y);
        var sideA = new Vector2Int(opposite.x, own.y);
        var sideB = new Vector2Int(own.x, opposite.y);
        if (!solid.ContainsKey(sideA) || !solid.ContainsKey(sideB))
            return false;
        if (Clears(solid, sideA, cornerFeet) || Clears(solid, sideB, cornerFeet))
            return false; // the line leaves above the top of one of them
        if (d.sqrMagnitude < PointEps * PointEps)
            return true; // the two creatures meet only at this corner
        float sx2 = opposite.x >= px ? 1f : -1f, sy2 = opposite.y >= py ? 1f : -1f;
        return d.x * sx2 >= -PointEps && d.y * sy2 >= -PointEps;
    }
}
