// ============================================================================
// SightZones.cs: what the areas in play do to sight between two spaces
//
// Batch 17 step 4 (docs/designs/fair_sight_batch17.md, "What blocks the view"; readings R1, R2, R5-R7, DR3, DR4, DR5; CMB-281,
// CMB-374, GRID-009). The geometry under SightRules: whether fog, sleet or a wall of fire takes the line of sight away, and
// whether it or magical darkness conceals. Each zone says what it does by its SightEffect (PersistentAreaEffect).
// ============================================================================
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Space = CreatureLineOfEffect.Space;

/// <summary>
/// The areas in play as sight meets them (batch 17 step 4; delegated RAW readings of 2026-12-24, docs/systems/RULES_COVERAGE.md
/// 4.1). Two questions with opposite answers, so two functions:
/// <list type="bullet">
/// <item><b>Line of sight</b> (<see cref="HasLineOfSight"/>; R2, PHB p.310): any one clear line between the two spaces is
/// enough. The lines are those of line of effect (<see cref="CreatureLineOfEffect.AnyClearLine{T}"/>) and other things stop
/// them. A square of a Wall of Fire stops a line that touches it below its top (PHB p.298); like any blocker's, not one the
/// two creatures stand in. Sleet stops a line that touches it, and every line that starts or ends in it, a neighbour's too
/// (PHB p.280). In fog the distance between the creatures decides (PHB p.232, p.258): a line that starts or ends in it is
/// clear within 5 ft. and stopped beyond; one that only passes through is stopped by more than 5 ft. of it (DR4). So a big
/// creature that shows a part outside the cloud is seen by that part. Magical darkness stops nothing (PHB p.216), nor does a
/// Wall of Ice, a Wall of Force or a Resilient Sphere, which are no zones of sight (DR5).</item>
/// <item><b>Concealment by squares</b> (<see cref="IsConcealed"/>; R1, PHB p.152): any one crossed corner line is enough. The
/// attacker picks the corner of its space from which the fewest lines are crossed; the subject is concealed when even from
/// there a line to some corner of its space passes through a square of the area, and always, at range, when it stands in the
/// area with any square (the spells conceal the creatures in their area; recorded 2026-12-23). The attacker's own squares do
/// not count (DR3). Against an adjacent melee attacker only a subject whose whole space is in the area is concealed. A Wall of
/// Fire that hides a part of the subject conceals it by the same corner test; one that a creature stands in does not.</item>
/// </list>
/// Heights: a line runs between the two creatures' middle heights and meets a zone only where the zone reaches (its
/// VerticalExtent); between two creatures on the ground a zone that stands on the ground counts by its flat squares.
/// <para>
/// Pure, and the same for PCs and NPCs. Nothing is walked while no such zone is in play (<see cref="Any"/>), and the answers are
/// kept per pair of spaces until a zone changes (<see cref="Refresh"/> compares a stamp of the zones on each question, so a
/// square that is put out or a zone that ends needs no notice).
/// </para>
/// </summary>
internal static class SightZones
{
    /// <summary>The squares of one zone that count for sight, with its extent in height (null: every height) and its name for the log.</summary>
    internal sealed class Area
    {
        public readonly HashSet<Vector2Int> Cells;
        public readonly AreaVolume Volume;
        public readonly string Name;
        /// <summary>The spell level of a magical darkness; 0 for any other area. A light source can keep squares of it lit.</summary>
        private readonly int _darknessLevel;
        /// <summary>For eyes that see bright light so many times as far (CreatureSenses.LowLightBright).</summary>
        private readonly int _lowLight;

        public Area(HashSet<Vector2Int> cells, AreaVolume volume, string name, int darknessLevel = 0, int lowLight = 1)
        {
            _darknessLevel = darknessLevel;
            _lowLight = lowLight;
            Cells = cells;
            Volume = volume;
            Name = name ?? string.Empty;
        }

        /// <summary>Whether the area holds <paramref name="square"/> at the heights of <paramref name="space"/> (PersistentAreaEffect.IsCellInArea).</summary>
        public bool Holds(Vector2Int square, Space space)
            => Cells.Contains(square) && (Volume == null || Volume.MeetsBandAt(square, space.BottomFeet, space.HeightFeet))
               && !IsLit(square, space.BottomFeet, space.HeightFeet);

        /// <summary>Whether a light source shines through this darkness on <paramref name="square"/> at that height (PHB p.216).</summary>
        private bool IsLit(Vector2Int square, int bottomFeet, float heightFeet)
            => _darknessLevel > 0 && LightField.ShinesInDarkness(new Space(square, 1, bottomFeet, heightFeet), _darknessLevel, _lowLight);

        /// <summary>Whether any square of <paramref name="space"/> is in the area.</summary>
        public bool HoldsAny(Space space)
        {
            for (int x = space.Base.x; x < space.Base.x + space.Size; x++)
                for (int y = space.Base.y; y < space.Base.y + space.Size; y++)
                    if (Holds(new Vector2Int(x, y), space))
                        return true;
            return false;
        }

        /// <summary>
        /// Whether a line that is between <paramref name="z0"/> and <paramref name="z1"/> feet high over <paramref name="square"/>
        /// (one of the area's) meets it there; <paramref name="ground"/>: it runs between two creatures on the ground.
        /// </summary>
        public bool Reaches(Vector2Int square, float z0, float z1, bool ground)
        {
            float low = Mathf.Min(z0, z1), high = Mathf.Max(z0, z1);
            int bottom = Mathf.FloorToInt(low / VerticalGeometry.FeetPerSquare) * VerticalGeometry.FeetPerSquare;
            if (Volume != null && !(ground && Volume.IsLevelOnGround) && !Volume.MeetsBandAt(square, bottom, Mathf.Max(0.1f, high - bottom)))
                return false;
            return ground ? !IsLit(square, 0, VerticalGeometry.GroundBandHeightFeet) : !IsLit(square, bottom, Mathf.Max(0.1f, high - bottom));
        }

        /// <summary>
        /// The feet of a line of <paramref name="lengthFeet"/> in the area over <paramref name="square"/>, which it crosses from
        /// <paramref name="t0"/> to <paramref name="t1"/> while its height goes from <paramref name="pFeet"/> to <paramref name="qFeet"/>.
        /// </summary>
        public float FeetInside(Vector2Int square, float t0, float t1, float pFeet, float qFeet, float lengthFeet, bool ground)
        {
            float z0 = Mathf.Lerp(pFeet, qFeet, t0), z1 = Mathf.Lerp(pFeet, qFeet, t1);
            int first = Mathf.FloorToInt(Mathf.Min(z0, z1) / VerticalGeometry.FeetPerSquare), last = Mathf.FloorToInt(Mathf.Max(z0, z1) / VerticalGeometry.FeetPerSquare);
            if (Volume == null || (ground && Volume.IsLevelOnGround) || first == last)
                return Reaches(square, z0, z1, ground) ? (t1 - t0) * lengthFeet : 0f;
            float share = 0f; // the line climbs through more than one 5-ft. layer: count each it is in
            for (int k = first; k <= last; k++)
            {
                float a = Mathf.InverseLerp(z0, z1, k * VerticalGeometry.FeetPerSquare), b = Mathf.InverseLerp(z0, z1, (k + 1) * VerticalGeometry.FeetPerSquare);
                if (Volume.MeetsBandAt(square, k * VerticalGeometry.FeetPerSquare, 0.1f))
                    share += Mathf.Abs(b - a);
            }
            return share * (t1 - t0) * lengthFeet;
        }
    }

    // ── The zones in play ────────────────────────────────────────────────────────────────────────────────────────

    private static readonly List<Area> _opaque = new List<Area>();   // Wall of Fire
    private static readonly List<Area> _blocking = new List<Area>(); // sleet
    private static readonly List<Area> _clouds = new List<Area>();
    private static readonly List<Area> _dark = new List<Area>();     // magical darkness, without the squares a Daylight keeps lit
    private static readonly Dictionary<int, List<Area>> _darkToLowLight = new Dictionary<int, List<Area>>(); // the same by LowLightBright (DarkTo)
    private static readonly List<LightAgainstDarkness.Zone> _darknessZones = new List<LightAgainstDarkness.Zone>();
    private static readonly List<LightAgainstDarkness.Zone> _lightZones = new List<LightAgainstDarkness.Zone>();
    private static long _stamp = long.MinValue;

    private static readonly Dictionary<CreatureLineOfEffect.PairKey, bool> _seen = new Dictionary<CreatureLineOfEffect.PairKey, bool>();
    private static readonly Dictionary<CreatureLineOfEffect.PairKey, bool> _concealed = new Dictionary<CreatureLineOfEffect.PairKey, bool>();
    private const int MaxCacheEntries = 4096;

    /// <summary>Whether any zone in play touches sight. False on a clear field: nothing below has to be asked.</summary>
    internal static bool Any
    {
        get
        {
            Refresh();
            return _opaque.Count + _blocking.Count + _clouds.Count + _dark.Count > 0;
        }
    }

    /// <summary>The Darkness zones in play as they were cast, the squares a light keeps lit included (LightField).</summary>
    internal static IReadOnlyList<LightAgainstDarkness.Zone> DarknessInPlay
    {
        get
        {
            Refresh();
            return _darknessZones;
        }
    }

    /// <summary>The Daylight zones in play (LightField).</summary>
    internal static IReadOnlyList<LightAgainstDarkness.Zone> LightInPlay
    {
        get
        {
            Refresh();
            return _lightZones;
        }
    }

    /// <summary>Forgets the zones and every answer (tests that change a zone's squares in place, DarknessAreaEffect.InvalidateVisionCache).</summary>
    internal static void Invalidate() => _stamp = long.MinValue;

    /// <summary>
    /// Reads the zones in play again when a stamp of them has changed: which there are, how many squares each has that count,
    /// their extents and levels. A light zone counts too, since it lights squares of a darkness (LightAgainstDarkness),
    /// and so do the light spells borne or lying about while there is a darkness (LightField).
    /// </summary>
    private static void Refresh()
    {
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        long stamp = 17;
        bool dark = false;
        for (int i = 0; i < zones.Count; i++)
        {
            PersistentAreaEffect zone = zones[i];
            if (zone == null || (zone.SightEffect == SightEffect.None && !(zone is DaylightAreaEffect)))
                continue;
            dark |= zone.SightEffect == SightEffect.MagicalDarkness;
            unchecked
            {
                stamp = stamp * 1000003 + zone.GetEntityId().GetHashCode();
                stamp = stamp * 1000003 + RuntimeHelpers.GetHashCode(zone.AffectedCells);
                stamp = stamp * 1000003 + zone.SightCellCount;
                stamp = stamp * 1000003 + RuntimeHelpers.GetHashCode(zone.VerticalExtent);
                stamp = stamp * 1000003 + zone.CastSpellLevel;
            }
        }
        if (dark)
            stamp = LightField.StampLightSpells(stamp);
        if (stamp == _stamp)
            return;
        _stamp = stamp;
        _seen.Clear();
        _concealed.Clear();
        _opaque.Clear();
        _blocking.Clear();
        _clouds.Clear();
        _dark.Clear();
        _darkToLowLight.Clear();
        _darknessZones.Clear();
        _lightZones.Clear();
        if (zones.Count == 0)
            return;
        for (int i = 0; i < zones.Count; i++)
        {
            PersistentAreaEffect zone = zones[i];
            if (zone == null)
                continue;
            List<Area> into = zone.SightEffect == SightEffect.Opaque ? _opaque
                : zone.SightEffect == SightEffect.Blocking ? _blocking
                : zone.SightEffect == SightEffect.Cloud ? _clouds
                : null;
            HashSet<Vector2Int> cells = into != null ? zone.SightCells : null;
            if (cells != null && cells.Count > 0)
                into.Add(new Area(cells, zone.VerticalExtent, zone.EffectName));
        }
        LightAgainstDarkness.CurrentZones(_darknessZones, _lightZones);
        LightAgainstDarkness.DarkAreas(_darknessZones, _lightZones, _dark);
    }

    /// <summary>The magical darkness as eyes that see bright light <paramref name="lowLight"/> times as far meet it: a light spell in it reaches farther for them.</summary>
    private static List<Area> DarkTo(int lowLight)
    {
        if (lowLight <= 1 || _dark.Count == 0 || LightField.Sources.Count == 0)
            return _dark;
        if (!_darkToLowLight.TryGetValue(lowLight, out List<Area> areas))
        {
            areas = new List<Area>();
            LightAgainstDarkness.DarkAreas(_darknessZones, _lightZones, areas, lowLight);
            _darkToLowLight[lowLight] = areas;
        }
        return areas;
    }

    // ── Line of sight ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether any line of sight between the two spaces is clear of what the zones in play put in the way (the class summary).
    /// When none is, <paramref name="cause"/> and <paramref name="why"/> name what stops them. It works both ways. It knows
    /// nothing of blindness and invisibility (SightRules).
    /// </summary>
    internal static bool HasLineOfSight(Space from, Space to, out SightCause cause, out string why)
    {
        cause = SightCause.None;
        why = string.Empty;
        Refresh();
        if (_opaque.Count + _blocking.Count + _clouds.Count == 0 || AnyLine(from, to, 0, _opaque, _blocking, _clouds))
            return true;
        // What hides it, for the log: the one kind that is enough by itself, else the fog together with the rest.
        if (_opaque.Count > 0 && !AnyLine(from, to, 1, _opaque, null, null))
        {
            cause = SightCause.Opaque;
            why = _opaque[0].Name;
            return false;
        }
        cause = SightCause.Obscured;
        why = _blocking.Count > 0 && (_clouds.Count == 0 || !AnyLine(from, to, 2, null, _blocking, null))
            ? NameOf(_blocking, from, to)
            : NameOf(_clouds.Count > 0 ? _clouds : _opaque, from, to);
        return false;
    }

    /// <summary>The area among <paramref name="areas"/> that the log names: the one the subject stands in, else the viewer's, else the first.</summary>
    private static string NameOf(List<Area> areas, Space from, Space to)
    {
        for (int i = 0; i < areas.Count; i++)
            if (areas[i].HoldsAny(to))
                return areas[i].Name;
        for (int i = 0; i < areas.Count; i++)
            if (areas[i].HoldsAny(from))
                return areas[i].Name;
        return areas.Count > 0 ? areas[0].Name : string.Empty;
    }

    private static bool AnyLine(Space from, Space to, int mode, List<Area> opaque, List<Area> blocking, List<Area> clouds)
    {
        var key = new CreatureLineOfEffect.PairKey(from, to, mode);
        if (_seen.TryGetValue(key, out bool known))
            return known;
        var test = new SightTest
        {
            Ground = from.OnGround && to.OnGround,
            Near = from.IsAdjacentTo(to),
            From = from,
            To = to,
            Blocking = blocking,
            Clouds = clouds,
            OpaqueCells = Between(opaque, from, to, _opaqueScratch),
            BlockingCells = Between(blocking, from, to, _blockingScratch),
            CloudCells = Between(clouds, from, to, _cloudScratch)
        };
        // The far side of a fog that holds the whole of either creature needs no walk.
        bool clear = (test.Near || (!AllIn(clouds, from) && !AllIn(clouds, to))) && !AllIn(blocking, from) && !AllIn(blocking, to)
            && CreatureLineOfEffect.AnyClearLine(from, to, ref test);
        if (_seen.Count >= MaxCacheEntries)
            _seen.Clear();
        _seen[key] = clear;
        return clear;
    }

    /// <summary>A line of sight: stopped by an opaque square, by sleet, and by fog as the distance and the depth say.</summary>
    private struct SightTest : CreatureLineOfEffect.ILineTest
    {
        public bool Ground, Near;
        public Space From, To;
        public List<Area> Blocking, Clouds;
        public List<Hit> OpaqueCells, BlockingCells, CloudCells;

        public bool IsClear(in CreatureLineOfEffect.Line line)
        {
            if (AnyHolds(Blocking, line.PSquare, From) || AnyHolds(Blocking, line.QSquare, To))
                return false;
            bool endsInFog = AnyHolds(Clouds, line.PSquare, From) || AnyHolds(Clouds, line.QSquare, To);
            if (endsInFog && !Near)
                return false;
            for (int i = 0; i < OpaqueCells.Count; i++)
                if (!StandsIn(From, OpaqueCells[i]) && !StandsIn(To, OpaqueCells[i]) && Touches(line, OpaqueCells[i]))
                    return false;
            for (int i = 0; i < BlockingCells.Count; i++)
                if (Touches(line, BlockingCells[i]))
                    return false;
            if (endsInFog || CloudCells.Count == 0)
                return true;
            return FeetOfFog(line) <= VerticalGeometry.FeetPerSquare + 0.01f;
        }

        private bool Touches(in CreatureLineOfEffect.Line line, Hit hit)
            => CreatureLineOfEffect.TouchesSquare(line.P, line.Q, hit.Square, out float t0, out float t1)
               && hit.Area.Reaches(hit.Square, Mathf.Lerp(line.PFeet, line.QFeet, t0), Mathf.Lerp(line.PFeet, line.QFeet, t1), Ground);

        /// <summary>The feet of fog the line passes through; a square of two fogs counts once, with the deeper of the two.</summary>
        private float FeetOfFog(in CreatureLineOfEffect.Line line)
        {
            // Between two creatures on the ground only the squares count: a big one's higher middle makes the fog no deeper.
            float flat = (line.Q - line.P).magnitude * VerticalGeometry.FeetPerSquare, climb = Ground ? 0f : line.QFeet - line.PFeet;
            float length = Mathf.Sqrt(flat * flat + climb * climb), feet = 0f;
            for (int i = 0; i < CloudCells.Count; i++)
            {
                float inside = Inside(line, CloudCells[i], length);
                for (int j = 0; j < i && inside > 0f; j++)
                    if (CloudCells[j].Square == CloudCells[i].Square)
                        inside -= Mathf.Min(inside, Inside(line, CloudCells[j], length));
                feet += inside;
            }
            return feet;
        }

        private float Inside(in CreatureLineOfEffect.Line line, Hit hit, float length)
            => CreatureLineOfEffect.SegmentEntersSquare(line.P, line.Q, hit.Square, out float t0, out float t1)
                ? hit.Area.FeetInside(hit.Square, t0, t1, line.PFeet, line.QFeet, length, Ground)
                : 0f;
    }

    /// <summary>One square of an area that lies between two spaces.</summary>
    private struct Hit
    {
        public Vector2Int Square;
        public Area Area;
    }

    /// <summary>Whether <paramref name="space"/> is in <paramref name="hit"/>: over its square and at its height (a flier above a fog is not).</summary>
    private static bool StandsIn(Space space, Hit hit) => space.Contains(hit.Square) && hit.Area.Holds(hit.Square, space);

    private static readonly List<Hit> _opaqueScratch = new List<Hit>();
    private static readonly List<Hit> _blockingScratch = new List<Hit>();
    private static readonly List<Hit> _cloudScratch = new List<Hit>();
    private static readonly List<Hit> _cornerScratch = new List<Hit>();

    /// <summary>The squares of <paramref name="areas"/> in the bounding box of the two spaces, which no line between them leaves.</summary>
    private static List<Hit> Between(List<Area> areas, Space from, Space to, List<Hit> into)
    {
        into.Clear();
        int minX = Mathf.Min(from.Base.x, to.Base.x), maxX = Mathf.Max(from.Base.x + from.Size, to.Base.x + to.Size) - 1;
        int minY = Mathf.Min(from.Base.y, to.Base.y), maxY = Mathf.Max(from.Base.y + from.Size, to.Base.y + to.Size) - 1;
        for (int i = 0; areas != null && i < areas.Count; i++)
            foreach (Vector2Int c in areas[i].Cells)
                if (c.x >= minX && c.x <= maxX && c.y >= minY && c.y <= maxY)
                    into.Add(new Hit { Square = c, Area = areas[i] });
        return into;
    }

    private static bool AnyHolds(List<Area> areas, Vector2Int square, Space space)
    {
        for (int i = 0; areas != null && i < areas.Count; i++)
            if (areas[i].Holds(square, space))
                return true;
        return false;
    }

    /// <summary>Whether every square of <paramref name="space"/> is in one of <paramref name="areas"/>.</summary>
    private static bool AllIn(List<Area> areas, Space space)
    {
        if (areas == null || areas.Count == 0)
            return false;
        for (int x = space.Base.x; x < space.Base.x + space.Size; x++)
            for (int y = space.Base.y; y < space.Base.y + space.Size; y++)
                if (!AnyHolds(areas, new Vector2Int(x, y), space))
                    return false;
        return true;
    }

    // ── Concealment by squares ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether fog, sleet or (<paramref name="darkness"/>) magical darkness conceals a subject in space <paramref name="to"/> from
    /// an attack out of <paramref name="from"/> (20%, PHB p.152; the class summary), and what does. Whether it hides it
    /// altogether is <see cref="HasLineOfSight"/>'s. <paramref name="lowLight"/>: the viewer's LowLightBright (<see cref="DarkTo"/>).
    /// </summary>
    internal static bool IsConcealed(Space from, Space to, bool ranged, bool darkness, int lowLight, out SightCause cause, out string why)
    {
        Refresh();
        if (Concealed(from, to, ranged, 0, _clouds) || Concealed(from, to, ranged, 1, _blocking))
        {
            cause = SightCause.Obscured;
            why = NameOf(Concealed(from, to, ranged, 0, _clouds) ? _clouds : _blocking, from, to);
            return true;
        }
        List<Area> dark = darkness ? DarkTo(lowLight) : null;
        if (darkness && Concealed(from, to, ranged, dark == _dark ? 2 : 2 * lowLight, dark))
        {
            cause = SightCause.MagicalDarkness;
            why = "Magical Darkness";
            return true;
        }
        cause = SightCause.None;
        why = string.Empty;
        return false;
    }

    /// <summary>Whether a Wall of Fire hides a part of the subject, so that it is concealed though in sight (the class summary).</summary>
    internal static bool IsPartlyBehindOpaque(Space from, Space to, bool ranged, out string why)
    {
        Refresh();
        why = _opaque.Count > 0 ? _opaque[0].Name : string.Empty;
        return Concealed(from, to, ranged, 3, _opaque);
    }

    /// <summary>Whether any square of <paramref name="space"/> is magically dark (for the log's words).</summary>
    internal static bool StandsInDarkness(Space space)
    {
        Refresh();
        for (int i = 0; i < _dark.Count; i++)
            if (_dark[i].HoldsAny(space))
                return true;
        return false;
    }

    private static bool Concealed(Space from, Space to, bool ranged, int kind, List<Area> areas)
    {
        if (areas.Count == 0)
            return false;
        var key = new CreatureLineOfEffect.PairKey(from, to, kind * 2 + (ranged ? 1 : 0));
        if (_concealed.TryGetValue(key, out bool known))
            return known;
        bool concealed = Conceals(from, to, ranged, areas, standingInCounts: kind != 3);
        if (_concealed.Count >= MaxCacheEntries)
            _concealed.Clear();
        _concealed[key] = concealed;
        return concealed;
    }

    /// <summary>
    /// The one test of concealment by squares (R1, PHB p.152), on any areas: the zones in play above, and the darkness the AI
    /// thinks of casting (ConcealmentValue.ZoneValue). <paramref name="standingInCounts"/>: a subject in the area is concealed
    /// by it; false for an opaque sheet, whose squares under either creature are left out.
    /// </summary>
    internal static bool Conceals(Space from, Space to, bool ranged, List<Area> areas, bool standingInCounts = true)
    {
        if (areas == null || areas.Count == 0)
            return false;
        if (!ranged && from.IsAdjacentTo(to))
            return standingInCounts && AllIn(areas, to);
        if (standingInCounts)
            for (int i = 0; i < areas.Count; i++)
                if (areas[i].HoldsAny(to))
                    return true;

        List<Hit> between = Between(areas, from, to, _cornerScratch);
        between.RemoveAll(h => StandsIn(from, h) || StandsIn(to, h)); // the subject's: judged above
        if (between.Count == 0)
            return false;
        bool ground = from.OnGround && to.OnGround;
        float fromFeet = from.MiddleFeet, toFeet = to.MiddleFeet;
        for (int ax = from.Base.x; ax <= from.Base.x + from.Size; ax++)
            for (int ay = from.Base.y; ay <= from.Base.y + from.Size; ay++)
            {
                var p = new Vector2(ax, ay);
                bool crossed = false;
                for (int bx = to.Base.x; bx <= to.Base.x + to.Size && !crossed; bx++)
                    for (int by = to.Base.y; by <= to.Base.y + to.Size && !crossed; by++)
                    {
                        var q = new Vector2(bx, by);
                        for (int i = 0; i < between.Count && !crossed; i++)
                            crossed = CreatureLineOfEffect.SegmentEntersSquare(p, q, between[i].Square, out float t0, out float t1)
                                && between[i].Area.Reaches(between[i].Square, Mathf.Lerp(fromFeet, toFeet, t0), Mathf.Lerp(fromFeet, toFeet, t1), ground);
                    }
                if (!crossed)
                    return false; // a corner with a clear view of the whole subject
            }
        return true;
    }
}
