using DND35e.Identifiers;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AREA EFFECT EXAMPLES:
/// ═══════════════════════════════════════════════════════════════
/// 
/// SQUARE AREAS (SizeX = SizeY):
///   • Grease: Shape.Square, SizeX=2, SizeY=2 (10-ft square)
///   • Stinking Cloud: Shape.Square, SizeX=4, SizeY=4 (20-ft square)
///   • Cloudkill: Shape.Square, SizeX=4, SizeY=4 (20-ft square)
/// 
/// RECTANGULAR AREAS (SizeX != SizeY):
///   • Wall of Fire (horizontal): Shape.Rectangle, SizeX=4, SizeY=1 (20x5 ft)
///   • Wall of Stone: Shape.Rectangle, SizeX=8, SizeY=2 (40x10 ft)
///   • Wall of Thorns: Shape.Rectangle, SizeX=10, SizeY=2 (50x10 ft)
/// 
/// CIRCULAR AREAS (Radius-based):
///   • Fireball: Shape.Circle, Radius=4 (20-ft radius)
///   • Web: Shape.Circle, Radius=4 (20-ft radius spread)
///   • Fog Cloud: Shape.Circle, Radius=4 (20-ft radius)
///   • Sleet Storm: Shape.Circle, Radius=8 (40-ft radius)
/// 
/// LINE AREAS (SizeX=length, SizeY=width):
///   • Lightning Bolt: Shape.Line, SizeX=24, SizeY=1, DirectionAngle=X
///   • Wall of Fire (line): Shape.Line, SizeX=4, SizeY=1, DirectionAngle=X
/// 
/// CONE AREAS (Radius=length, expands):
///   • Burning Hands: Shape.Cone, Radius=3, DirectionAngle=X (15-ft cone)
///   • Cone of Cold: Shape.Cone, Radius=12, DirectionAngle=X (60-ft cone)
/// 
/// CYLINDER AREAS (Radius + height):
///   • Blade Barrier: Shape.Cylinder, Radius=4, VisualHeight=4 (20-ft radius)
///   • Flame Strike: Shape.Cylinder, Radius=2, VisualHeight=8 (10-ft radius)
/// 
/// ═══════════════════════════════════════════════════════════════
/// </summary>

/// <summary>
/// What a zone does to sight (batch 17 step 4; the rule is SightZones'). A zone that says None hides nothing.
/// </summary>
public enum SightEffect
{
    /// <summary>It does not touch sight.</summary>
    None,

    /// <summary>Fog, mist or a stinking cloud: concealment within 5 ft., no sight farther (PHB p.232, p.258, p.281, p.284).</summary>
    Cloud,

    /// <summary>Driving sleet: no sight at all into it, out of it or through it, darkvision's neither (PHB p.280).</summary>
    Blocking,

    /// <summary>A sheet that is seen but not seen through: a Wall of Fire (PHB p.298).</summary>
    Opaque,

    /// <summary>Magical darkness: concealment, never a lost line of sight; a creature that sees in it ignores it (PHB p.216, MM p.51).</summary>
    MagicalDarkness
}

/// <summary>
/// Base class for persistent battlefield area effects (Grease, Wall of Fire, Entangle, etc.).
/// Provides reusable area footprint tracking, lifecycle, round ticking, and visuals.
/// </summary>
public abstract class PersistentAreaEffect : MonoBehaviour
{
    // Core metadata
    public string EffectName { get; set; } = "Area Effect";
    public string SpellId { get; set; } = string.Empty;
    public CharacterController Caster { get; set; }
    public Vector3 CenterPosition { get; set; }
    public int RoundsRemaining { get; set; }
    public int SaveDC { get; set; }
    public int CasterLevel { get; set; }

    /// <summary>
    /// The level of the cast that created the area, raised by Heighten Spell (PHB p.95; SpellSaveDCRules.
    /// GetEffectiveSpellLevel on the cast's spell clone): the level a light and a darkness compare where they meet
    /// (LightAgainstDarkness; batch 16 step 8b review). 0 when not recorded, read as the spell's listed level.
    /// </summary>
    public int CastSpellLevel { get; set; }

    /// <summary>
    /// The metamagic of the cast that created the area (the spell clone's MetamagicDataRef): Empower and Maximize change
    /// the dice the area rolls later (a wall's fire, the tentacles' crush, a burning web, the lingering nausea; PHB p.93,
    /// p.97; SpellDiceRules.Roll, batch 11 step 19, SPL-038). Null for a plain cast.
    /// </summary>
    public MetamagicData Metamagic { get; set; }

    /// <summary>
    /// Whether an area of this kind can close a step (a wall square, a sphere's boundary). A kind that says no is never asked:
    /// <see cref="MovementTerrain.IsStepBlockedByBarrier"/> and every path search ask
    /// <see cref="MovementTerrain.AnyStepBarrier"/> first, which reads this.
    /// </summary>
    public virtual bool BarsSteps => false;

    /// <summary>What this zone does to sight (batch 17 step 4). The one place that says it: SightZones and the run's sight test read it.</summary>
    public virtual SightEffect SightEffect => SightEffect.None;

    /// <summary>The squares that count for <see cref="SightEffect"/>: all of the zone's, less the ones that burn no more.</summary>
    internal virtual HashSet<Vector2Int> SightCells => AffectedCells;

    /// <summary>How many squares <see cref="SightCells"/> holds, without building the set.</summary>
    internal virtual int SightCellCount => AffectedCells != null ? AffectedCells.Count : 0;

    // ═══════════════════════════════════════════════════
    // WIND DISPERSION
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// Whether this persistent effect can be dispersed by wind.
    /// </summary>
    public bool DispersibleByWind { get; set; } = false;

    /// <summary>
    /// Minimum wind strength required to disperse this effect.
    /// </summary>
    public WindStrength RequiredWindStrength { get; set; } = WindStrength.Strong;

    /// <summary>
    /// Rounds remaining until the effect is fully dispersed by wind.
    /// </summary>
    public int WindDispersionCounter { get; set; } = 0;

    /// <summary>
    /// Whether the effect is currently being dispersed by wind.
    /// </summary>
    public bool IsBeingDispersedByWind { get; set; } = false;

    // ═══════════════════════════════════════════════════
    // AREA SHAPE AND SIZE
    // ═══════════════════════════════════════════════════

    /// <summary>
    /// Shape of the area effect.
    /// </summary>
    public AreaShape Shape { get; set; } = AreaShape.Square;

    /// <summary>
    /// Width of area in squares (X dimension).
    /// Used by rectangles, squares, and lines.
    /// </summary>
    public int SizeX { get; set; } = 2;

    /// <summary>
    /// Length of area in squares (Y dimension).
    /// Used by rectangles, squares, and lines.
    /// </summary>
    public int SizeY { get; set; } = 2;

    /// <summary>
    /// Radius of area in squares.
    /// Used by circles, cones, and cylinders.
    /// </summary>
    public float Radius { get; set; } = 2f;

    /// <summary>
    /// [DEPRECATED] Use SizeX and SizeY instead.
    /// Kept for backwards compatibility.
    /// </summary>
    [System.Obsolete("Use SizeX and SizeY instead")]
    public int AreaSize
    {
        get => SizeX;
        set
        {
            int clamped = Mathf.Max(1, value);
            SizeX = clamped;
            SizeY = clamped;
        }
    }

    /// <summary>
    /// Direction/orientation for line and cone effects (in degrees).
    /// 0 = East, 90 = North, 180 = West, 270 = South.
    /// </summary>
    public float DirectionAngle { get; set; } = 0f;

    // Visuals
    public Color VisualColor { get; protected set; } = new Color(0.5f, 0.5f, 0.5f, 0.45f);
    public float VisualHeight { get; protected set; } = 0.02f;
    public bool ShowVisual { get; protected set; } = true;

    /// <summary>
    /// Color to apply to grid cells when grid highlighting is enabled.
    /// Override in derived area-effect classes for spell-specific visual identity.
    /// </summary>
    protected virtual Color GridHighlightColor => new Color(0.5f, 0.5f, 0.5f, 0.30f);

    /// <summary>
    /// Enables transparent per-cell highlight overlays instead of mesh visuals.
    /// </summary>
    protected virtual bool UseGridHighlighting => false;

    /// <summary>
    /// True once at least one grid cell has an active highlight.
    /// </summary>
    protected bool IsGridHighlightApplied => gridHighlightApplied;

    /// <summary>
    /// The squares of the cast that made this area, as the caster aimed it (the cast's aim after line of effect: a burst
    /// counted from its grid intersection, PHB p.175, with its metamagic size). When set before <c>Start</c>, the area
    /// covers exactly these squares instead of a shape computed around <see cref="CenterPosition"/>, so the lasting area is
    /// the area the cast previewed and resolved (batch 11 step 24, decision D5; SPL-029). Walls compute their own squares.
    /// </summary>
    public HashSet<Vector2Int> CastFootprint { get; set; }

    public HashSet<Vector2Int> AffectedCells { get; protected set; }
    public HashSet<CharacterController> CharactersInArea { get; protected set; }
    public GameObject VisualIndicator { get; protected set; }

    protected GameManager gameManager;
    private bool hasExpired;
    protected readonly List<SquareCell> highlightedCells = new List<SquareCell>();
    protected bool gridHighlightApplied;

    protected virtual void Awake()
    {
        gameManager = GameManager.Instance != null ? GameManager.Instance : FindObjectOfType<GameManager>();
        AffectedCells = new HashSet<Vector2Int>();
        CharactersInArea = new HashSet<CharacterController>();
        // The open cast's area in three dimensions, read while the cast's handler makes this zone (AddComponent runs Awake
        // at once; batch 16 step 5 review): DefaultVerticalFor gives a fog its cast's band (Widen's doubled height, a
        // caster-centred cloud at its caster's height) and a sphere its cast's real origin.
        if (gameManager != null)
            gameManager.TryGetCurrentCastArea(out _creatingCastSpellId, out _creatingCastVolume);
    }

    protected virtual void Start()
    {
        if (CenterPosition == Vector3.zero)
            CenterPosition = transform.position;

        transform.position = CenterPosition;

        CalculateAffectedCells();
        RebuildDefaultVertical(); // the default extent reads the zone's squares, so it is built once they exist

        if (ShowVisual && !UseGridHighlighting)
            CreateVisualIndicator();

        OnAreaCreated();

        if (UseGridHighlighting)
            ApplyGridHighlight();

        ApplyInitialEffect();

        AreaEffectManager.Instance.RegisterAreaEffect(this);

        LogEffect($"{EffectName} created at {CenterPosition}");
        LogEffect($"  Duration: {RoundsRemaining} rounds");
        LogEffect($"  Shape: {Shape}");

        switch (Shape)
        {
            case AreaShape.Square:
            case AreaShape.Rectangle:
                LogEffect($"  Dimensions: {Mathf.Max(1, SizeX)}x{Mathf.Max(1, SizeY)} squares ({Mathf.Max(1, SizeX) * 5}x{Mathf.Max(1, SizeY) * 5} ft)");
                break;

            case AreaShape.Circle:
            case AreaShape.Cylinder:
                LogEffect($"  Radius: {Radius:0.##} squares ({Radius * 5f:0.##} ft)");
                break;

            case AreaShape.Line:
                LogEffect($"  Length: {Mathf.Max(1, SizeX)} squares ({Mathf.Max(1, SizeX) * 5} ft)");
                LogEffect($"  Width: {Mathf.Max(1, SizeY)} squares ({Mathf.Max(1, SizeY) * 5} ft)");
                LogEffect($"  Direction: {DirectionAngle:0.#}°");
                break;

            case AreaShape.Cone:
                LogEffect($"  Length: {Radius:0.##} squares ({Radius * 5f:0.##} ft)");
                LogEffect($"  Direction: {DirectionAngle:0.#}°");
                break;
        }

        LogEffect($"  Affected cells: {AffectedCells.Count}");
    }

    protected virtual void OnDestroy()
    {
        RemoveGridHighlight();

        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.UnregisterAreaEffect(this);

        // The fallback for a site that destroys an area object directly: ExpireEffect, a re-creation and
        // AreaEffectManager.ClearAllEffects (ReleaseIndicatorBeforeDestroy, grouped AI turns step 9) release the indicator
        // first, so it is null here. In Passthrough it goes at once. This late hook cannot hand the indicator over while
        // the presentation queues: Unity is already destroying it as this object's child (it then just vanishes early).
        if (VisualIndicator != null && !CombatPresentation.AreaHidden(this, VisualIndicator))
            Destroy(VisualIndicator);
    }

    /// <summary>
    /// Releases the indicator before a direct destroy of this area object (AreaEffectManager.ClearAllEffects; grouped AI
    /// turns step 9), so a queued presentation can still show the indicator until its AreaHidden beat.
    /// </summary>
    public void ReleaseIndicatorBeforeDestroy()
    {
        ReleaseIndicator();
    }

    /// <summary>
    /// The area's indicator goes, a presentation beat in rules order (grouped AI turns step 8, CombatPresentation.AreaHidden):
    /// in Passthrough it is destroyed at once, as before; when the presentation takes it over (Holding, step 9) it is
    /// detached from this object, so this object's destruction does not take it along, and goes at its beat.
    /// </summary>
    protected void ReleaseIndicator()
    {
        GameObject indicator = VisualIndicator;
        if (indicator == null)
            return;
        VisualIndicator = null;
        if (CombatPresentation.AreaHidden(this, indicator))
        {
            indicator.transform.SetParent(null, true);
            return;
        }
        Destroy(indicator);
    }

    protected virtual void OnAreaCreated() { }
    protected abstract void OnCreatureEntersArea(CharacterController character, bool isInitial);
    protected virtual void OnCreatureExitsArea(CharacterController character) { }
    protected virtual void OnCreatureInAreaAtRoundStart(CharacterController character) { }
    protected virtual void OnAreaExpires() { }

    /// <summary>
    /// Calculate which cells are affected by this area.
    /// Supports square, rectangle, circle, line, cone, cylinder shapes.
    /// </summary>
    protected virtual void CalculateAffectedCells()
    {
        AffectedCells.Clear();

        Vector2Int anchor = SquareGridUtils.WorldToGrid(CenterPosition);
        int baseX = anchor.x;
        int baseY = anchor.y;

        if (CastFootprint != null && CastFootprint.Count > 0)
        {
            AffectedCells.UnionWith(CastFootprint);
        }
        else
        {
            switch (Shape)
            {
                case AreaShape.Square:
                    CalculateSquareArea(baseX, baseY);
                    break;

                case AreaShape.Rectangle:
                    CalculateRectangleArea(baseX, baseY);
                    break;

                case AreaShape.Circle:
                    CalculateCircleArea(baseX, baseY);
                    break;

                case AreaShape.Line:
                    CalculateLineArea(baseX, baseY);
                    break;

                case AreaShape.Cone:
                    CalculateConeArea(baseX, baseY);
                    break;

                case AreaShape.Cylinder:
                    CalculateCircleArea(baseX, baseY);
                    break;

                default:
                    CalculateSquareArea(baseX, baseY);
                    break;
            }
        }

        if (gameManager != null && gameManager.Grid != null)
        {
            var filtered = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in AffectedCells)
            {
                if (gameManager.Grid.GetCell(cell) != null)
                    filtered.Add(cell);
            }

            AffectedCells = filtered;
        }

        LogEffect($"Area calculated: {AffectedCells.Count} cells affected");
    }

    /// <summary>
    /// Calculate square area (SizeX x SizeY, typically equal).
    /// </summary>
    private void CalculateSquareArea(int baseX, int baseY)
    {
        CalculateRectangleArea(baseX, baseY);
    }

    /// <summary>
    /// Calculate rectangular area (different X and Y dimensions).
    /// </summary>
    private void CalculateRectangleArea(int baseX, int baseY)
    {
        int width = Mathf.Max(1, SizeX);
        int height = Mathf.Max(1, SizeY);

        int startX = baseX - (width / 2);
        int startY = baseY - (height / 2);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                AffectedCells.Add(new Vector2Int(startX + x, startY + y));
            }
        }
    }

    /// <summary>
    /// Calculate circular area (radius-based).
    /// </summary>
    private void CalculateCircleArea(int baseX, int baseY)
    {
        float effectiveRadius = Mathf.Max(0.5f, Radius);
        int radiusInt = Mathf.CeilToInt(effectiveRadius);

        for (int x = -radiusInt; x <= radiusInt; x++)
        {
            for (int y = -radiusInt; y <= radiusInt; y++)
            {
                float distance = Mathf.Sqrt((x * x) + (y * y));
                if (distance <= effectiveRadius)
                    AffectedCells.Add(new Vector2Int(baseX + x, baseY + y));
            }
        }
    }

    /// <summary>
    /// Calculate line area (oriented by DirectionAngle).
    /// SizeX = length, SizeY = width.
    /// </summary>
    private void CalculateLineArea(int baseX, int baseY)
    {
        int length = Mathf.Max(1, SizeX);
        int width = Mathf.Max(1, SizeY);

        float radians = DirectionAngle * Mathf.Deg2Rad;
        Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)).normalized;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x);

        for (int i = 0; i < length; i++)
        {
            Vector2 point = new Vector2(baseX, baseY) + (direction * i);

            for (int w = 0; w < width; w++)
            {
                float widthOffset = w - ((width - 1) * 0.5f);
                Vector2 widePoint = point + (perpendicular * widthOffset);

                int cellX = Mathf.RoundToInt(widePoint.x);
                int cellY = Mathf.RoundToInt(widePoint.y);
                AffectedCells.Add(new Vector2Int(cellX, cellY));
            }
        }
    }

    /// <summary>
    /// Calculate cone area (expanding from center in DirectionAngle).
    /// Radius controls cone length.
    /// </summary>
    private void CalculateConeArea(int baseX, int baseY)
    {
        float effectiveRadius = Mathf.Max(1f, Radius);
        int length = Mathf.RoundToInt(effectiveRadius);

        float radians = DirectionAngle * Mathf.Deg2Rad;
        Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)).normalized;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x);

        for (int distance = 0; distance <= length; distance++)
        {
            int spread = Mathf.Max(0, distance / 2);

            for (int offset = -spread; offset <= spread; offset++)
            {
                Vector2 point = new Vector2(baseX, baseY) + (direction * distance) + (perpendicular * offset);
                int cellX = Mathf.RoundToInt(point.x);
                int cellY = Mathf.RoundToInt(point.y);
                AffectedCells.Add(new Vector2Int(cellX, cellY));
            }
        }
    }

    public bool IsPositionInArea(Vector3 position)
    {
        Vector2Int cell = SquareGridUtils.WorldToGrid(new Vector2(position.x, position.y));
        return AffectedCells.Contains(cell);
    }

    public bool IsCellInArea(Vector2Int cell)
    {
        return AffectedCells.Contains(cell);
    }

    /// <summary>
    /// Whether the zone holds <paramref name="cell"/> at the heights of a space from <paramref name="bottomFeet"/> up
    /// through <paramref name="heightFeet"/> (batch 16 step 5): the square is the zone's and its <see cref="VerticalExtent"/>
    /// meets that band (a surface zone only the ground, a fog its 20 ft., a wall its height).
    /// </summary>
    public bool IsCellInArea(Vector2Int cell, int bottomFeet, float heightFeet)
    {
        if (!AffectedCells.Contains(cell))
            return false;
        AreaVolume v = VerticalExtent;
        return v == null || v.MeetsBandAt(cell, bottomFeet, heightFeet);
    }

    /// <summary>
    /// Whether <paramref name="character"/> on <paramref name="cell"/> is in the zone: the square is the zone's and the
    /// zone reaches the creature's height (<see cref="MeetsHeightOf"/>).
    /// </summary>
    public bool IsCellInArea(Vector2Int cell, CharacterController character)
        => AffectedCells.Contains(cell) && MeetsHeightOf(character, cell);

    /// <summary>
    /// Whether <paramref name="character"/> is in the zone: any square of its space is the zone's and the zone reaches the
    /// creature's height there (PHB p.175: an area takes in what is in its squares). The entry and exit reactions, the
    /// initial effect and the round-start tracking all read it, so a Large creature enters with its first square and leaves
    /// with its last (GRID-025's zone part).
    /// </summary>
    public virtual bool IsCharacterInArea(CharacterController character)
    {
        if (character == null)
            return false;
        if (IsCellInArea(character.GridPosition, character))
            return true;
        if (character.GetCurrentSpaceSquares() <= 1)
            return false;
        foreach (Vector2Int square in character.GetOccupiedSquares())
        {
            if (IsCellInArea(square, character))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The zone's extent in height (batch 16 step 5, DR11, DR12, R16): set by the code that made the zone, else the
    /// default by spell (<see cref="DefaultVerticalFor"/>). Null: every height (the pre-step-5 rule).
    /// </summary>
    public AreaVolume Vertical { get; set; }

    private AreaVolume _defaultVertical;

    /// <summary>The spell id and area volume of the cast that was open when this zone was made (Awake); null when none.</summary>
    private string _creatingCastSpellId;
    private AreaVolume _creatingCastVolume;

    /// <summary>
    /// The area volume of the cast that made this zone (batch 16 step 5 review): the volume of the cast open when the zone
    /// was made, when that cast is of the zone's own spell; null otherwise (a zone made outside a cast, or by another
    /// spell's cast).
    /// </summary>
    public AreaVolume CreatingCastVolume
        => _creatingCastVolume != null && !string.IsNullOrEmpty(SpellId) && _creatingCastSpellId == SpellId ? _creatingCastVolume : null;

    /// <summary>
    /// <see cref="Vertical"/>, else the spell's default extent (<see cref="DefaultVerticalFor"/>), built when the zone's
    /// squares exist (Start) or on first use; a default that cannot be built yet (no squares) is not kept, so a read
    /// before Start does not fix the zone at every height (batch 16 step 5 review).
    /// </summary>
    public AreaVolume VerticalExtent
    {
        get
        {
            if (Vertical != null)
                return Vertical;
            if (_defaultVertical == null)
                _defaultVertical = DefaultVerticalFor(this);
            return _defaultVertical;
        }
    }

    /// <summary>Builds the default extent again from the zone's squares (after <see cref="CalculateAffectedCells"/>).</summary>
    protected void RebuildDefaultVertical()
    {
        _defaultVertical = null;
        _defaultVertical = DefaultVerticalFor(this);
    }

    /// <summary>
    /// Whether the zone reaches the height of <paramref name="character"/> over <paramref name="square"/>: a surface zone
    /// a creature standing on the ground (DR12), any other zone a creature some layer of whose space at the square is in
    /// its extent (a creature on the ground in a zone whose extent stands on the ground always is).
    /// </summary>
    public bool MeetsHeightOf(CharacterController character, Vector2Int square)
    {
        AreaVolume v = VerticalExtent;
        if (v == null || character == null)
            return true;
        if (v.Kind == AreaVolumeKind.Ground)
            return AreaVolume.StandsOnGround(character);
        return v.MeetsBandAt(square, character.ElevationFeet, VerticalGeometry.HeightFeet(character));
    }

    /// <summary>
    /// The default extent in height of a zone (batch 16 step 5; the readings in docs/systems/RULES_COVERAGE.md 4.1): the
    /// surface effects (Grease, Entangle, Spike Stones, Soften Earth and Stone, Plant Growth) the ground; the fogs and
    /// clouds (Fog Cloud, Obscuring Mist, Solid Fog, Stinking Cloud, Acid Fog, Mind Fog) and Sleet Storm the band of the
    /// cast that made them (<see cref="CreatingCastVolume"/>: its base or a true cylinder's top and its height, Widen's
    /// doubled height included), else their stated 20 ft. from the ground; Evard's Black Tentacles likewise, else its
    /// tentacles' 10 ft.; Web, Darkness, Daylight and Glitterdust the cast's sphere at its own point of origin, else a sphere
    /// of the zone's radius on the ground at the intersection nearest the middle of its squares; Wall of Fire its 20 ft.;
    /// Wall of Ice and Wall of Force from the ground to the ceiling (SquareGrid.CeilingFeet; 0: no top); Wind Wall its
    /// height. A Lesser Globe or Globe of Invulnerability and a Resilient Sphere get theirs where they are made
    /// (<see cref="Vertical"/>: a sphere at their bearer's height, batch 16 step 5 review). Anything else: null (every height).
    /// </summary>
    public static AreaVolume DefaultVerticalFor(PersistentAreaEffect zone)
    {
        if (zone == null)
            return null;
        if (zone is GreaseAreaEffect || zone is EntangleAreaEffect || zone is SpikeStoneAreaEffect
            || zone is SoftenEarthAreaEffect || zone is PlantGrowthAreaEffect)
            return AreaVolume.GroundSurface();
        if (zone is WindWallAreaEffect windWall)
            return AreaVolume.Column(0, windWall.HeightSquares * VerticalGeometry.FeetPerSquare);
        string id = zone.SpellId ?? string.Empty;
        AreaVolume cast = zone.CreatingCastVolume;
        switch (id)
        {
            case SpellNames.FOG_CLOUD:
            case SpellNames.OBSCURING_MIST:
            case SpellNames.SOLID_FOG:
            case SpellNames.STINKING_CLOUD:
            case SpellNames.ACID_FOG:
            case SpellNames.MIND_FOG:
            case SpellNames.SLEET_STORM:
                return BandOfCast(cast) ?? AreaVolume.Column(0, 20);
            case SpellNames.EVARDS_BLACK_TENTACLES:
                return BandOfCast(cast) ?? AreaVolume.Column(0, 10);
            case SpellNames.WALL_OF_FIRE:
            case SpellNames.WALL_OF_ICE:
            case SpellNames.WALL_OF_FORCE:
                return AreaVolume.ForWallSpell(id, AreaVolume.CurrentCeilingFeet());
            case SpellNames.WEB:
            case SpellNames.DARKNESS:
            case SpellNames.DEEPER_DARKNESS:
            case SpellNames.DAYLIGHT:
            case SpellNames.GLITTERDUST:
            {
                if (cast != null && cast.Kind == AreaVolumeKind.Sphere)
                    return AreaVolume.Sphere(cast.Origin, cast.OriginFeet, cast.SizeSquares);
                HashSet<Vector2Int> cells = zone.CastFootprint != null && zone.CastFootprint.Count > 0 ? zone.CastFootprint : zone.AffectedCells;
                if (cells == null || cells.Count == 0 || zone.Radius <= 0f)
                    return null;
                float sx = 0f, sy = 0f;
                foreach (Vector2Int c in cells)
                {
                    sx += c.x;
                    sy += c.y;
                }
                GridIntersection origin = GridIntersection.NearestToGridPoint(new Vector2(sx / cells.Count, sy / cells.Count));
                return AreaVolume.Sphere(origin, 0, Mathf.Max(1, Mathf.RoundToInt(zone.Radius)));
            }
            default:
                return null;
        }
    }

    /// <summary>The band of heights of a cast's cylinder (a capped spread's base up, a true cylinder's top down) as a column; null for any other volume.</summary>
    private static AreaVolume BandOfCast(AreaVolume cast)
    {
        if (cast == null || cast.Kind != AreaVolumeKind.Cylinder)
            return null;
        int bottom = cast.BandBottomFeet;
        int top = cast.FromTop ? cast.OriginFeet : cast.OriginFeet + cast.HeightFeet;
        return AreaVolume.Column(bottom, Mathf.Max(VerticalGeometry.FeetPerSquare, top - bottom));
    }

    /// <summary>
    /// Apply transparent color highlight to all currently affected grid cells.
    /// </summary>
    protected virtual void ApplyGridHighlight()
    {
        if (!UseGridHighlighting)
            return;

        if (gameManager == null)
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindObjectOfType<GameManager>();

        if (gameManager == null || gameManager.Grid == null)
        {
            gridHighlightApplied = false;
            Debug.LogWarning($"[{GetType().Name}] Grid not found - cannot apply highlight for {EffectName}.");
            return;
        }

        RemoveGridHighlight();

        Color colorToApply = GridHighlightColor;
        foreach (Vector2Int cellCoord in AffectedCells)
        {
            SquareCell cell = gameManager.Grid.GetCell(cellCoord);
            if (cell == null)
                continue;

            cell.SetHighlight(colorToApply);
            highlightedCells.Add(cell);
        }

        gridHighlightApplied = highlightedCells.Count > 0;
    }

    /// <summary>
    /// Remove highlight from all cells currently tracked by this area effect.
    /// </summary>
    protected void RemoveGridHighlight()
    {
        if (!UseGridHighlighting)
            return;

        for (int i = 0; i < highlightedCells.Count; i++)
        {
            SquareCell cell = highlightedCells[i];
            if (cell != null)
                cell.ClearHighlight();
        }

        highlightedCells.Clear();
        gridHighlightApplied = false;
    }

    /// <summary>
    /// Builds the area's indicator. Its creation and its destruction are presentation beats (grouped AI turns step 8,
    /// CombatPresentation.AreaShown and AreaHidden): in Passthrough it shows and goes at once, as before; while a group
    /// is recorded (step 9) it shows at its beat.
    /// </summary>
    protected virtual void CreateVisualIndicator()
    {
        ReleaseIndicator();

        if (AffectedCells == null || AffectedCells.Count == 0)
            return;

        VisualIndicator = new GameObject($"{EffectName}_AreaVisual");
        VisualIndicator.transform.position = CenterPosition;
        VisualIndicator.transform.SetParent(transform, true);

        GameObject meshObj = CreateVisualMesh();
        if (meshObj == null)
        {
            CombatPresentation.AreaShown(this, VisualIndicator);
            return;
        }

        meshObj.name = "AreaVisual";
        meshObj.transform.SetParent(VisualIndicator.transform, false);

        Collider col = meshObj.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        MeshRenderer renderer = meshObj.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            Material mat = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
            mat.color = VisualColor;
            renderer.material = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 2;
        }

        CombatPresentation.AreaShown(this, VisualIndicator);
    }

    /// <summary>
    /// Create the visual mesh based on area shape and dimensions.
    /// Uses XY-plane aligned primitives for this project's 2D world layout.
    /// </summary>
    protected virtual GameObject CreateVisualMesh()
    {
        GameObject visual;
        float width = Mathf.Max(1, SizeX) * SquareGridUtils.CellSize;
        float height = Mathf.Max(1, SizeY) * SquareGridUtils.CellSize;
        float diameter = Mathf.Max(1f, Radius * 2f) * SquareGridUtils.CellSize;

        switch (Shape)
        {
            case AreaShape.Square:
            case AreaShape.Rectangle:
                visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
                visual.transform.localScale = new Vector3(width, height, 1f);
                break;

            case AreaShape.Circle:
            case AreaShape.Cylinder:
                visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
                visual.transform.localScale = new Vector3(diameter, diameter, 1f);
                break;

            case AreaShape.Line:
                visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
                visual.transform.localScale = new Vector3(width, height, 1f);
                visual.transform.rotation = Quaternion.Euler(0f, 0f, DirectionAngle);
                break;

            case AreaShape.Cone:
                visual = CreateConeMesh();
                break;

            default:
                visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
                visual.transform.localScale = new Vector3(width, height, 1f);
                break;
        }

        visual.transform.localPosition = new Vector3(0f, 0f, -VisualHeight);
        return visual;
    }

    /// <summary>
    /// Create a cone visual mesh (simple approximation for now).
    /// </summary>
    private GameObject CreateConeMesh()
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
        float diameter = Mathf.Max(1f, Radius * 2f) * SquareGridUtils.CellSize;
        visual.transform.localScale = new Vector3(diameter, diameter, 1f);
        visual.transform.rotation = Quaternion.Euler(0f, 0f, DirectionAngle);
        return visual;
    }

    public virtual void OnRoundStart()
    {
        if (UseGridHighlighting && !gridHighlightApplied)
            ApplyGridHighlight();

        UpdateCharacterTracking();

        // A creature this tracking pass has just met as a new entrant (one placed in the area without a step of its own:
        // a push, a drag, a teleport) has had its entry reaction now; the round-start reaction is not a second one in the
        // same pass (GRID-018: the double save).
        foreach (CharacterController character in CharactersInArea)
        {
            if (character != null && character.Stats != null && !character.Stats.IsDead && !_enteredInLastTracking.Contains(character))
                OnCreatureInAreaAtRoundStart(character);
        }
        _enteredInLastTracking.Clear();

        RoundsRemaining--;

        if (IsBeingDispersedByWind && DispersibleByWind)
        {
            WindDispersionCounter--;
            if (WindDispersionCounter <= 0)
            {
                LogEffect("Has been dispersed by wind.");
                ExpireEffect();
                return;
            }

            LogEffect($"Dispersing in wind: {WindDispersionCounter} round(s) remaining.");
        }

        if (RoundsRemaining <= 0)
            ExpireEffect();
    }

    protected void UpdateCharacterTracking()
    {
        // Every creature's entry resolves as one effect: a reaction to its damage (the acid spray, D1) comes after all.
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.DeferAttackedReactions();
        try
        {
            UpdateCharacterTrackingCore();
        }
        finally
        {
            gm?.ResumeAttackedReactions();
        }
    }

    /// <summary>The creatures the last <see cref="UpdateCharacterTracking"/> pass met as new entrants.</summary>
    private readonly HashSet<CharacterController> _enteredInLastTracking = new HashSet<CharacterController>();

    private void UpdateCharacterTrackingCore()
    {
        CharacterController[] allCharacters = FindObjectsOfType<CharacterController>();
        var currentlyInArea = new HashSet<CharacterController>();
        _enteredInLastTracking.Clear();

        for (int i = 0; i < allCharacters.Length; i++)
        {
            CharacterController character = allCharacters[i];
            if (character == null || character.Stats == null || character.Stats.IsDead || character.IsRemovedFromPlay) // a despawned summon until the frame ends (CRE-312)
                continue;

            if (!IsCharacterInArea(character))
                continue;

            currentlyInArea.Add(character);
            if (!CharactersInArea.Contains(character))
            {
                _enteredInLastTracking.Add(character);
                OnCreatureEntersArea(character, isInitial: false);
            }
        }

        foreach (CharacterController previous in CharactersInArea)
        {
            if (previous != null && !currentlyInArea.Contains(previous))
                OnCreatureExitsArea(previous);
        }

        CharactersInArea = currentlyInArea;
    }

    /// <summary>
    /// Zone tracking for one creature after a step of its own movement (the zone-entry movement step hook,
    /// AreaZoneEntryStepHook; batch 12 step 23, GRID-018): a creature that stepped into the area is registered and its
    /// entry reaction runs now (OnCreatureEntersArea, not initial), so one that only crosses the area is caught; one that
    /// stepped out is unregistered (OnCreatureExitsArea). The registry is the one <see cref="UpdateCharacterTracking"/>
    /// keeps, so an entrant is not met again as new at the next round start (the double entry save of GRID-018), and an
    /// area that also tracks every frame fires each entry once.
    /// </summary>
    public void NotifyCreatureStep(CharacterController character)
    {
        if (hasExpired || character == null || character.Stats == null || character.Stats.IsDead || AffectedCells == null)
            return;

        bool inside = IsCharacterInArea(character);
        bool tracked = CharactersInArea.Contains(character);
        if (inside == tracked)
            return;

        // The entry resolves as one effect: a reaction to its damage (the acid spray, D1) comes after it.
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.DeferAttackedReactions();
        try
        {
            if (inside)
            {
                CharactersInArea.Add(character);
                OnCreatureEntersArea(character, isInitial: false);
            }
            else
            {
                CharactersInArea.Remove(character);
                OnCreatureExitsArea(character);
            }
        }
        finally
        {
            gm?.ResumeAttackedReactions();
        }
    }

    protected void ApplyInitialEffect()
    {
        // Every creature's initial effect resolves as one effect (the acid spray, D1, comes after all).
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        gm?.DeferAttackedReactions();
        try
        {
            ApplyInitialEffectCore();
        }
        finally
        {
            gm?.ResumeAttackedReactions();
        }
    }

    private void ApplyInitialEffectCore()
    {
        CharacterController[] allCharacters = FindObjectsOfType<CharacterController>();

        for (int i = 0; i < allCharacters.Length; i++)
        {
            CharacterController character = allCharacters[i];
            if (character == null || character.Stats == null || character.Stats.IsDead || character.IsRemovedFromPlay) // a despawned summon until the frame ends (CRE-312)
                continue;

            if (!IsCharacterInArea(character))
                continue;

            CharactersInArea.Add(character);
            OnCreatureEntersArea(character, isInitial: true);
        }
    }

    public virtual void ExpireEffect()
    {
        if (hasExpired)
            return;

        hasExpired = true;

        OnAreaExpires();

        foreach (CharacterController character in CharactersInArea)
        {
            if (character != null)
                OnCreatureExitsArea(character);
        }

        CharactersInArea.Clear();

        RemoveGridHighlight();

        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.UnregisterAreaEffect(this);

        LogEffect("Expires.");
        // The indicator goes in rules order, before this object's deferred destruction (grouped AI turns step 8).
        ReleaseIndicator();
        Destroy(gameObject);
    }

    /// <summary>The save context of this effect's spell and its caster (SaveContext.ForSpellId; the protection ward, SPL-018).</summary>
    protected SaveContext SpellSaveContext()
        => SaveContext.ForSpellId(SpellId, Caster != null ? Caster.Stats : null);

    /// <summary>
    /// <paramref name="character"/>'s <paramref name="save"/> against this effect's spell at <paramref name="dc"/>, through
    /// the one save roll (SaveRollRules, D13: the Luck reroll, the countersong, natural 1 and 20; SPL-018), with the
    /// shared modifier against the spell (SaveRules, CHR-018: racial, Still Mind, morale against fear, ...). The d20 has no dice context, as the d20 it replaced.
    /// </summary>
    protected SaveRoll RollSpellSave(CharacterController character, SavingThrowType save, int dc)
        => SaveRollRules.Roll(character != null ? character.Stats : null, save, dc, SpellSaveContext(), null);

    /// <summary><see cref="RollSpellSave(CharacterController, SavingThrowType, int)"/> with a dice context (a scenario can force the d20).</summary>
    protected SaveRoll RollSpellSave(CharacterController character, SavingThrowType save, int dc, string diceContext)
        => SaveRollRules.Roll(character != null ? character.Stats : null, save, dc, SpellSaveContext(), diceContext);

    /// <summary>
    /// Deals this effect's spell damage of one type to <paramref name="character"/> through the shared path
    /// (<see cref="GameManager.DealDamage"/>: immunity and resistance apply, damage reduction does not, MM p.307; then
    /// the concentration and death checks; SPL-004). <paramref name="savedForHalf"/>: a successful Reflex save for half.
    /// The combat-end check runs at the next turn start or boundary.
    /// </summary>
    protected DamageResolutionResult DealSpellDamage(CharacterController character, int rawDamage, DamageType type, bool savedForHalf = false)
    {
        DamagePacket packet = DamagePackets.Spell(EffectName, type, savedForHalf);
        packet.SourceCreature = Caster;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm != null)
            return gm.DealDamage(character, rawDamage, packet);

        DamageResolutionResult result = GameManager.ApplyDamagePacket(character, rawDamage, packet);
        if (character != null && character.Stats != null && character.Stats.IsDead)
            character.OnDeath();
        return result;
    }

    protected void LogEffect(string message)
    {
        if (gameManager != null && gameManager.CombatUI != null)
            gameManager.CombatUI.ShowCombatLog(CombatLogHelper.Info("", $"<color=#66E0FF>[{EffectName}]</color> {message}"));
        else
            Debug.Log($"[{EffectName}] {PartyLog.Plain(message)}");
    }

    /// <summary>
    /// Public logger helper used by external systems (e.g., wind manager).
    /// </summary>
    public void LogWindDispersion(string message)
    {
        LogEffect(message);
    }
}

/// <summary>
/// Area shape types for persistent area effects.
/// </summary>
public enum AreaShape
{
    /// <summary>
    /// Square area (SizeX = SizeY).
    /// Examples: Grease (2x2), Stinking Cloud (4x4).
    /// </summary>
    Square,

    /// <summary>
    /// Rectangular area (SizeX != SizeY).
    /// Examples: Wall spells in horizontal orientation.
    /// </summary>
    Rectangle,

    /// <summary>
    /// Circular area (Radius-based).
    /// Examples: Fireball, Web, Fog Cloud.
    /// </summary>
    Circle,

    /// <summary>
    /// Line area (SizeX=length, SizeY=width, DirectionAngle).
    /// Examples: Lightning Bolt, Wall of Fire.
    /// </summary>
    Line,

    /// <summary>
    /// Cone area (Radius=length, expands, DirectionAngle).
    /// Examples: Burning Hands, Cone of Cold.
    /// </summary>
    Cone,

    /// <summary>
    /// Cylinder area (Radius + height).
    /// Examples: Blade Barrier, Flame Strike.
    /// </summary>
    Cylinder
}
