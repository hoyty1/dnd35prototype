// ============================================================================
// LightField.cs: how light it is, and for whom
//
// Batch 17 step 5 (docs/designs/fair_sight_batch17.md; reading R3; CMB-342, CHR-019). What the light does to sight is
// SightRules', what it does to movement is MovementTerrain's. Every fight is bright unless something says otherwise.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using Space = CreatureLineOfEffect.Space;

/// <summary>The three kinds of light (PHB p.164-165). Bright is a torch-lit room, never sunlight (DR19 of batch 17).</summary>
public enum LightLevel
{
    /// <summary>No light: whoever has no darkvision is in effect blind to what is in it.</summary>
    Dark,
    /// <summary>Dim light: what stands in it has concealment.</summary>
    Shadowy,
    Bright
}

/// <summary>
/// One thing that shines in the fight: something a creature bears, or something at a square. An invisible bearer's light
/// shines too (PHB p.245); a bearer that is out of play carries it away.
/// </summary>
public sealed class LightSource
{
    /// <summary>What it is, for the log and the tests.</summary>
    public readonly string Name;
    /// <summary>How far its bright light and its shadowy light reach for a human's eyes, in feet from the source.</summary>
    public readonly int BrightFeet, ShadowyFeet;
    /// <summary>The level of the light spell (0: a torch or another ordinary light): a lower one cannot brighten a magical darkness (PHB p.216).</summary>
    public readonly int SpellLevel;
    /// <summary>The item that shines (null: a spell or a creature by itself).</summary>
    public readonly ItemData Item;
    /// <summary>
    /// What makes it shine, for LightBearers to keep it true: an item, a tracked spell effect, or the stats of a creature that
    /// glows. Null for a source placed by hand (tests, scenarios), which nothing else changes.
    /// </summary>
    public readonly object Origin;
    /// <summary>The row of PHB Table 9-7 or the glow or spell it is; null for a source placed by hand.</summary>
    private readonly LightEmission _emission;

    /// <summary>Its light is a cone the way its item points (LightBearers), not a radius: the bullseye lantern.</summary>
    public bool IsCone => _emission != null && _emission.IsCone;

    /// <summary>Who bears it; null when it lies at <see cref="Square"/>.</summary>
    public CharacterController Bearer { get; private set; }
    public Vector2Int Square { get; private set; }
    public int Feet { get; private set; }
    /// <summary>The point of origin of the Daylight zone whose light goes on dim beyond it (<see cref="AroundZone"/>); null otherwise.</summary>
    public GridIntersection? ZoneOrigin { get; private set; }

    public LightSource(string name, int brightFeet, int shadowyFeet, int spellLevel = 0, ItemData item = null)
    {
        Name = name ?? string.Empty;
        BrightFeet = Mathf.Max(0, brightFeet);
        ShadowyFeet = Mathf.Max(BrightFeet, shadowyFeet);
        SpellLevel = Mathf.Max(0, spellLevel);
        Item = item;
    }

    internal LightSource(LightEmission light, int spellLevel, object origin)
        : this(light.Name, light.BrightFeet, light.ShadowyFeet, spellLevel, origin as ItemData)
    {
        _emission = light;
        Origin = origin;
    }

    /// <summary>
    /// The light of a Daylight zone as a source, which the zone itself (bright wherever it is) lacks: dim light for as far again
    /// as the zone reaches (PHB p.216), and twice as far for low-light vision (p.165). It gives nothing where a darkness is in
    /// play: there the zones alone decide (LightAgainstDarkness).
    /// </summary>
    internal static LightSource AroundZone(AreaVolume zone)
    {
        int feet = zone.SizeSquares * VerticalGeometry.FeetPerSquare;
        var source = new LightSource("Daylight", feet, feet * 2) { ZoneOrigin = zone.Origin };
        return source.LyingAt(new Vector2Int(zone.Origin.X, zone.Origin.Y), zone.OriginFeet);
    }

    /// <summary><paramref name="bearer"/> bears it from now on. Returns this source.</summary>
    public LightSource BorneBy(CharacterController bearer)
    {
        Bearer = bearer;
        LightField.Changed();
        return this;
    }

    /// <summary>It lies at <paramref name="square"/>, <paramref name="feet"/> above the ground, from now on. Returns this source.</summary>
    public LightSource LyingAt(Vector2Int square, int feet = 0)
    {
        Bearer = null;
        Square = square;
        Feet = Mathf.Max(0, feet);
        LightField.Changed();
        return this;
    }

    /// <summary>The space it shines from; false when its bearer is gone.</summary>
    internal bool TryGetSpace(out Space space)
    {
        space = default;
        if (ReferenceEquals(Bearer, null))
        {
            space = new Space(Square, 1, Feet, VerticalGeometry.GroundBandHeightFeet);
            return true;
        }
        if (Bearer == null || Bearer.IsRemovedFromPlay)
            return false;
        if (Origin is CharacterStats && Bearer.IsDead && !_emission.OutlastsDeath)
            return false; // a creature's own glow ends with it (MM p.16), but not a fire beetle's (MM p.285)
        space = Space.Of(Bearer);
        return true;
    }

    /// <summary>
    /// The light this source gives at the one square of <paramref name="at"/>, seen by eyes for which its bright light
    /// reaches <paramref name="bright"/> times as far and its dim light <paramref name="shadowy"/> times.
    /// <paramref name="ignoreDarkness"/>: as if no magical darkness were in play.
    /// </summary>
    internal LightLevel LightAt(Space at, int bright = 1, int shadowy = 1, bool ignoreDarkness = false)
    {
        if (!TryGetSpace(out Space from))
            return LightLevel.Dark;
        // The Light spell gives none, inside or out, while it is in a darkness that puts it out (PHB p.248).
        if (_emission != null && _emission.FailsInMagicalDarkness && !ignoreDarkness
            && LightAgainstDarkness.IsPutOutAt(new Space(from.Base, 1, from.BottomFeet, from.HeightFeet), SpellLevel))
            return LightLevel.Dark;
        if (IsCone || ZoneOrigin.HasValue)
            return Covers(from, at, BrightFeet * bright) ? LightLevel.Bright : Covers(from, at, ShadowyFeet * shadowy) ? LightLevel.Shadowy : LightLevel.Dark;
        int feet = from.DistanceSquaresTo(at) * VerticalGeometry.FeetPerSquare;
        return BrightFeet > 0 && feet <= BrightFeet * bright ? LightLevel.Bright
            : ShadowyFeet > 0 && feet <= ShadowyFeet * shadowy ? LightLevel.Shadowy : LightLevel.Dark;
    }

    /// <summary>Whether <paramref name="at"/> is in the cone, or the sphere around a zone's origin, of <paramref name="feet"/>, counted as a spell's area is.</summary>
    private bool Covers(Space from, Space at, int feet)
    {
        int squares = feet / VerticalGeometry.FeetPerSquare;
        if (squares <= 0)
            return false;
        if (ZoneOrigin.HasValue)
            return AoESystem.IsSquareWithinRadius(ZoneOrigin.Value, squares, at.Base)
                && AreaVolume.Sphere(ZoneOrigin.Value, Feet, squares).MeetsBandAt(at.Base, at.BottomFeet, at.HeightFeet);
        int dir = Item != null && Item.LightDirIndex >= 0 ? Item.LightDirIndex : TowardTheMiddle(from);
        Vector2Int d = SquareGridUtils.Directions[dir];
        // It starts at the edge of the bearer's space on that side: its corner, or the middle of the side.
        var start = new GridIntersection(from.Base.x + (d.x > 0 ? from.Size : d.x < 0 ? 0 : from.Size / 2), from.Base.y + (d.y > 0 ? from.Size : d.y < 0 ? 0 : from.Size / 2));
        int lead = AoESystem.ConeLeadSide(start, dir, from.Base, from.Size);
        return AoESystem.IsSquareInCone(start, dir, squares, lead, at.Base)
            && AreaVolume.Cone(start, from.BottomFeet, dir, squares, 0, lead).MeetsBandAt(at.Base, at.BottomFeet, at.HeightFeet);
    }

    private static int TowardTheMiddle(Space from)
    {
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        return grid == null ? 0 : AoESystem.GetClosestDirectionIndex(new Vector2(grid.Width * 0.5f, grid.Height * 0.5f) - from.Middle);
    }
}

/// <summary>
/// The light on the battlefield (batch 17 step 5): what the room has (<see cref="Ambient"/>), raised by the sources in it and
/// changed by the Darkness and Daylight spells (<see cref="LightAgainstDarkness"/>). The same for PCs and NPCs.
/// <list type="bullet">
/// <item>Low-light vision multiplies how far a source reaches (<see cref="CreatureSenses.LowLightBright"/>,
/// <see cref="CreatureSenses.LowLightShadowy"/>; PHB p.165, MM p.69, p.205). A room that is dim all over is bright to such
/// eyes, as a moonlit night is (DMG p.296; delegated RAW reading 2026-12-24, docs/systems/RULES_COVERAGE.md 4.1).</item>
/// <item>Darkvision is not in it: it is the viewer's reach, not light (<see cref="For"/> adds it).</item>
/// <item>Light is measured like any other distance, in three dimensions, and passes walls (a known simplification).</item>
/// <item>In magical darkness it is dim whatever burns there, unless a light spell of its level or higher shines on the square
/// (PHB p.216). Where a Daylight meets it the two cancel and the other light holds (R5).</item>
/// </list>
/// Nothing here is asked while the room is bright (<see cref="CanHide"/>) but whether a light spell shines through a magical
/// darkness (<see cref="ShinesInDarkness"/>), which SightZones asks in every light.
/// </summary>
public static class LightField
{
    private static readonly List<LightSource> _sources = new List<LightSource>();
    private static LightLevel _ambient = LightLevel.Bright;

    /// <summary>The light of the whole battlefield where nothing shines. Bright unless a fight says otherwise; <see cref="Clear"/> ends that.</summary>
    public static LightLevel Ambient
    {
        get => _ambient;
        set
        {
            if (_ambient == value)
                return;
            _ambient = value;
            Changed();
        }
    }

    /// <summary>Whether there can be a square that is not bright. The first question of every reader, so a lit fight does no work.</summary>
    public static bool CanHide => _ambient != LightLevel.Bright;

    public static IReadOnlyList<LightSource> Sources => _sources;

    public static LightSource Add(LightSource source)
    {
        if (source != null && !_sources.Contains(source))
        {
            _sources.Add(source);
            Changed();
        }
        return source;
    }

    public static void Remove(LightSource source)
    {
        if (_sources.Remove(source))
            Changed();
    }

    /// <summary>Ends every light <paramref name="bearer"/> bears (its slot gets another creature, CRE-046).</summary>
    public static void RemoveBorneBy(CharacterController bearer)
    {
        if (_sources.Count > 0 && _sources.RemoveAll(s => ReferenceEquals(s.Bearer, bearer)) > 0)
            Changed();
    }

    /// <summary>No sources and a bright room: the state every fight starts from (GameManager.ResetCombatStateForNextEncounter).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        _sources.Clear();
        _ambient = LightLevel.Bright;
        Changed();
    }

    // ── Light spells in magical darkness ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether a source of a light spell that a darkness of level <paramref name="darknessLevel"/> does not put out gives bright
    /// light at the one square of <paramref name="at"/> (PHB p.216): the darkness conceals nothing there. <paramref name="lowLight"/>:
    /// how many times farther the viewer's eyes see bright light (<see cref="CreatureSenses.LowLightBright"/>). Asked in a bright
    /// room too, by whatever judges magical darkness (SightZones.Area, <see cref="LightAgainstDarkness.IsMagicallyDark"/>).
    /// </summary>
    internal static bool ShinesInDarkness(Space at, int darknessLevel, int lowLight = 1)
    {
        for (int i = 0; i < _sources.Count; i++)
            if (LightAgainstDarkness.LightSuppresses(_sources[i].SpellLevel, darknessLevel) && _sources[i].LightAt(at, lowLight) == LightLevel.Bright)
                return true;
        return false;
    }

    /// <summary>Whether some source is a light spell that can shine in a darkness at all (<see cref="ShinesInDarkness"/>): a torch or a cantrip never does.</summary>
    internal static bool AnyLightSpell
    {
        get
        {
            for (int i = 0; i < _sources.Count; i++)
                if (_sources[i].SpellLevel > 0 && _sources[i].BrightFeet > 0)
                    return true;
            return false;
        }
    }

    /// <summary>
    /// <paramref name="stamp"/> with the light spells in it: which shine, from where. SightZones keeps its answers while the
    /// stamp stays, so a bearer that walks needs no notice there.
    /// </summary>
    internal static long StampLightSpells(long stamp)
    {
        for (int i = 0; i < _sources.Count; i++)
        {
            LightSource source = _sources[i];
            if (source.SpellLevel <= 0 || source.BrightFeet <= 0 || !source.TryGetSpace(out Space from))
                continue;
            unchecked
            {
                stamp = stamp * 1000003 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(source);
                stamp = stamp * 1000003 + from.Base.x;
                stamp = stamp * 1000003 + from.Base.y;
                stamp = stamp * 1000003 + from.Size;
                stamp = stamp * 1000003 + from.BottomFeet;
                stamp = stamp * 1000003 + from.HeightFeet.GetHashCode();
            }
        }
        return stamp;
    }

    /// <summary>The light has changed somewhere: the tint of the squares follows (it shows only while <see cref="CanHide"/>).</summary>
    internal static void Changed() => LightTint.Refresh();

    // ── How light it is ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The light at <paramref name="square"/>, <paramref name="feet"/> above the ground, to eyes like <paramref name="viewer"/>'s
    /// (null: a human's), wherever the viewer is.
    /// </summary>
    public static LightLevel At(Vector2Int square, int feet, CreatureSenses viewer)
        => At(new Space(square, 1, feet, VerticalGeometry.GroundBandHeightFeet), viewer);

    /// <summary>
    /// <see cref="At(Vector2Int, int, CreatureSenses)"/> for a space of one square with its own height.
    /// <paramref name="ignoreDarkness"/>: as if no magical darkness were in play.
    /// </summary>
    private static LightLevel At(Space at, CreatureSenses viewer, bool ignoreDarkness = false)
    {
        if (!CanHide)
            return LightLevel.Bright;
        int darkness = ignoreDarkness ? 0 : LightAgainstDarkness.StrongestAt(SightZones.DarknessInPlay, at), daylight = LightAgainstDarkness.StrongestAt(SightZones.LightInPlay, at);
        bool dimmed = darkness > 0 && !LightAgainstDarkness.LightSuppresses(daylight, darkness);
        if (daylight > 0 && darkness <= 0)
            return LightLevel.Bright;

        LightLevel light = dimmed ? LightLevel.Shadowy : _ambient;
        if (light == LightLevel.Shadowy && !dimmed && viewer != null && viewer.HasLowLightVision)
            return LightLevel.Bright;
        int bright = viewer != null ? viewer.LowLightBright : 1, shadowy = viewer != null ? viewer.LowLightShadowy : 1;
        for (int i = 0; i < _sources.Count && light != LightLevel.Bright; i++)
        {
            LightSource source = _sources[i];
            if ((dimmed && !LightAgainstDarkness.LightSuppresses(source.SpellLevel, darkness)) || (darkness > 0 && source.ZoneOrigin.HasValue))
                continue;
            LightLevel here = source.LightAt(at, bright, shadowy, ignoreDarkness);
            if (here > light)
                light = here;
        }
        return light;
    }

    /// <summary>Whether a human would see nothing in the one square of <paramref name="at"/>: no light there, not even the dim light of a magical darkness.</summary>
    internal static bool IsDark(Space at) => At(at, null) == LightLevel.Dark;

    /// <summary>
    /// Whether the one square of <paramref name="at"/> is in the bright light of a Daylight spell that no magical darkness
    /// cancels there (PHB p.216-217): the only full daylight there is (DR19). Asked in a bright room too.
    /// </summary>
    internal static bool IsInDaylight(Space at)
        => LightAgainstDarkness.StrongestAt(SightZones.LightInPlay, at) > 0 && LightAgainstDarkness.StrongestAt(SightZones.DarknessInPlay, at) <= 0;

    // ── What a creature makes of it ──────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// How well a subject in space <paramref name="subject"/> is lit for <paramref name="viewer"/> looking from
    /// <paramref name="from"/> (DR1: the light on the subject decides, not what lies between): Bright, seen plainly; Shadowy,
    /// concealed; Dark, not seen. Darkvision shows what its range covers as if lit (PHB p.164). Magical darkness counts as
    /// plain here, since what it does is SightZones'. A subject that is only partly lit is seen; whether the rest conceals it is
    /// judged as in fog: from an adjacent melee attacker only when no square of it is bright, else when any is not (PHB p.152).
    /// <paramref name="ignoreDarkness"/>: as if no magical darkness were in play (SightQuery.IgnoreMagicalDarkness), so the
    /// light of the room and of the sources decides.
    /// </summary>
    internal static LightLevel For(CharacterController viewer, Space from, Space subject, bool ranged, bool ignoreDarkness = false)
    {
        if (!CanHide)
            return LightLevel.Bright;
        CreatureSenses senses = null;
        bool anyDim = false, anyBright = false, allDark = true;
        for (int x = subject.Base.x; x < subject.Base.x + subject.Size; x++)
        {
            for (int y = subject.Base.y; y < subject.Base.y + subject.Size; y++)
            {
                var square = new Space(new Vector2Int(x, y), 1, subject.BottomFeet, subject.HeightFeet);
                LightLevel light = At(square, null, ignoreDarkness);
                if (light != LightLevel.Bright)
                {
                    // The senses are a new record on each call, so they are fetched only for a square that needs them.
                    if (senses == null)
                    {
                        senses = SenseRules.Of(viewer);
                        if (senses.Sightless || senses.SeesInMagicalDarkness)
                            return LightLevel.Bright; // it does not use light, or sees in every darkness (MM p.51)
                    }
                    bool magical = !ignoreDarkness && LightAgainstDarkness.IsMagicallyDark(square, senses.LowLightBright);
                    light = magical || from.DistanceSquaresTo(square) * VerticalGeometry.FeetPerSquare <= senses.DarkvisionFeet
                        ? LightLevel.Bright : At(square, senses, ignoreDarkness);
                }
                anyBright |= light == LightLevel.Bright;
                anyDim |= light != LightLevel.Bright;
                allDark &= light == LightLevel.Dark;
            }
        }
        if (allDark)
            return LightLevel.Dark;
        return anyDim && (!anyBright || ranged || !from.IsAdjacentTo(subject)) ? LightLevel.Shadowy : LightLevel.Bright;
    }

    /// <summary>
    /// Whether <paramref name="creature"/> cannot see what is in <paramref name="square"/> when it stands there with its feet at
    /// <paramref name="bottomFeet"/> (DR2: it stands or moves in darkness it cannot see through). Its own light goes along with
    /// it, so a bearer never walks into the dark. True seeing sees through it (PHB p.296). Of the eyes alone: that blindsight needs
    /// no light is for the callers to ask (<see cref="OtherSenses.BlindsightFeetOf"/>).
    /// </summary>
    internal static bool IsDarkFor(CharacterController creature, Vector2Int square, int bottomFeet, float heightFeet)
    {
        if (!CanHide || creature == null)
            return false;
        var at = new Space(square, 1, bottomFeet, heightFeet);
        if (At(at, null) != LightLevel.Dark)
            return false;
        CreatureSenses senses = SenseRules.Of(creature);
        if (senses.Sightless || senses.SeesInMagicalDarkness || senses.TrueSeeing || senses.DarkvisionFeet > 0 || At(at, senses) != LightLevel.Dark)
            return false;
        for (int i = 0; i < _sources.Count; i++)
            if (_sources[i].Bearer == creature && !ReferenceEquals(_sources[i].Bearer, null) && _sources[i].ShadowyFeet > 0)
                return false;
        return true;
    }

    /// <summary><see cref="IsDarkFor(CharacterController, Vector2Int, int, float)"/> for the whole space of <paramref name="creature"/> where it stands.</summary>
    internal static bool StandsInTheDark(CharacterController creature)
    {
        if (!CanHide || creature == null)
            return false;
        Space space = Space.Of(creature);
        for (int x = space.Base.x; x < space.Base.x + space.Size; x++)
            for (int y = space.Base.y; y < space.Base.y + space.Size; y++)
                if (!IsDarkFor(creature, new Vector2Int(x, y), space.BottomFeet, space.HeightFeet))
                    return false;
        return true;
    }
}
