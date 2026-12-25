using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Represents a single cell in the square grid.
/// Attach to a square tile GameObject.
/// Supports 8 neighbors: N, NE, E, SE, S, SW, W, NW.
/// </summary>
public class SquareCell : MonoBehaviour
{
    [HideInInspector] public int X; // grid x coordinate
    [HideInInspector] public int Y; // grid y coordinate

    // Characters currently occupying this square.
    // Most gameplay treats the first occupant as the "primary" occupant,
    // but we track all occupants to support shared-space states such as grapples.
    private readonly List<CharacterController> _occupants = new List<CharacterController>();

    /// <summary>
    /// Whether this cell currently has at least one occupant.
    /// </summary>
    public bool IsOccupied => _occupants.Count > 0;

    /// <summary>
    /// Primary occupant for compatibility with existing single-occupant callers.
    /// </summary>
    public CharacterController Occupant => _occupants.Count > 0 ? _occupants[0] : null;

    /// <summary>
    /// Full occupant list for multi-creature overlap scenarios.
    /// </summary>
    public IReadOnlyList<CharacterController> Occupants => _occupants;

    /// <summary>
    /// The occupant a click by <paramref name="self"/> on this cell picks as a target. Among the occupants other than
    /// <paramref name="self"/> that pass <paramref name="isValid"/> (every one when null): the first living one hostile
    /// to <paramref name="self"/>, else the first living one, else the first one, else null. Several creatures may
    /// share a square (a pin release leaves the pinner and the released creature together, CMB-089; a swarm or a Tiny
    /// creature), and a creature may attack into its own square (PHB p.149, CMB-131), so a click on one's own square
    /// picks the square-mate, and a click on a square shared by an ally and an enemy picks the enemy whatever the
    /// order in which they entered it. Two hostile creatures in one square: the first that passes the filter (no chooser).
    /// Creatures stacked at different heights (batch 16 step 7, DC8): within each of those three groups the highest one is
    /// picked (the greatest elevation; equal heights keep the order of entry, so a square on the ground picks as before).
    /// DC8's second click for the next creature is not built (UI-061).
    /// </summary>
    public CharacterController GetOccupantOtherThan(CharacterController self, System.Func<CharacterController, bool> isValid = null)
    {
        CharacterController enemy = null;
        CharacterController firstLiving = null;
        CharacterController fallback = null;
        for (int i = 0; i < _occupants.Count; i++)
        {
            CharacterController occupant = _occupants[i];
            if (occupant == null || occupant == self)
                continue;
            if (isValid != null && !isValid(occupant))
                continue;
            bool living = occupant.Stats != null && !occupant.Stats.IsDead;
            if (living && self != null && TeamUtility.IsEnemy(self, occupant) && IsHigher(occupant, enemy))
                enemy = occupant;
            if (living && IsHigher(occupant, firstLiving))
                firstLiving = occupant;
            if (IsHigher(occupant, fallback))
                fallback = occupant;
        }
        return enemy ?? firstLiving ?? fallback;
    }

    /// <summary>Whether <paramref name="candidate"/> is picked over <paramref name="current"/> (none yet, or strictly higher; DC8).</summary>
    private static bool IsHigher(CharacterController candidate, CharacterController current)
        => current == null || candidate.ElevationFeet > current.ElevationFeet;

    public bool ContainsOccupant(CharacterController occupant)
    {
        return occupant != null && _occupants.Contains(occupant);
    }

    public void AddOccupant(CharacterController occupant)
    {
        // A creature taken out of play this frame (a despawned summon, CRE-312) never comes back onto the grid.
        if (occupant == null || occupant.IsRemovedFromPlay || _occupants.Contains(occupant))
            return;

        _occupants.Add(occupant);
    }

    public void RemoveOccupant(CharacterController occupant)
    {
        if (occupant == null)
            return;

        _occupants.Remove(occupant);
    }

    public void ClearOccupants()
    {
        _occupants.Clear();
    }

    // Items dropped in this square (e.g., disarmed weapons).
    private readonly List<ItemData> _groundItems = new List<ItemData>();
    public IReadOnlyList<ItemData> GroundItems => _groundItems;

    private SpriteRenderer _sr;
    private Color _defaultColor;

    // Optional color overlay used by persistent area effects (mist/fog/etc.).
    private SpriteRenderer _customHighlightOverlay;
    private static Sprite _customHighlightSprite;

    // The tint of a square that is not brightly lit, between the tile and every highlight (batch 17 step 5).
    private SpriteRenderer _lightTint;
    private static readonly Color DarkTint = new Color(0.01f, 0.01f, 0.05f, 0.62f);
    private static readonly Color ShadowyTint = new Color(0.02f, 0.02f, 0.08f, 0.32f);

    // Small token rendered on top of a cell whenever it has one or more ground items.
    private SpriteRenderer _groundItemTokenRenderer;
    private static Sprite _groundItemTokenSprite;

    private const int GroundItemTokenSortingOrder = 9; // Below character tokens (10), above grid tiles (0).
    private const float GroundItemTokenScale = 0.33f;

    // Highlight colors
    private static readonly Color HighlightMove = new Color(0.3f, 0.8f, 1f, 0.5f);
    private static readonly Color HighlightFiveFootStep = new Color(0.2f, 0.65f, 1f, 0.55f);
    private static readonly Color HighlightAttack = new Color(1f, 0.3f, 0.3f, 0.5f);
    private static readonly Color HighlightAttackRange = new Color(0.95f, 0.9f, 0.25f, 0.45f); // Yellow-green: valid melee range
    private static readonly Color HighlightAttackDeadZone = new Color(0.1f, 0.1f, 0.1f, 0.45f); // Dark gray: dead zone for reach weapons
    private static readonly Color HighlightBelievedFoe = new Color(0.55f, 0.95f, 1f, 0.65f); // Pale cyan: where the character believes an unseen foe to be
    private static readonly Color HighlightBlindStrike = new Color(0.45f, 0.4f, 0.55f, 0.45f); // Dull violet: struck at random in the dark
    private static readonly Color HighlightSelected = new Color(1f, 1f, 0.3f, 0.6f);
    private static readonly Color HighlightFlanking = new Color(1f, 0.6f, 0.0f, 0.6f); // Orange for flanking
    // Range increment zone colors
    private static readonly Color HighlightRangeClose = new Color(0.3f, 0.9f, 0.3f, 0.35f);   // Green: 1st increment, no penalty
    private static readonly Color HighlightRangeMedium = new Color(0.9f, 0.9f, 0.2f, 0.35f);  // Yellow: 2nd-5th increments
    private static readonly Color HighlightRangeFar = new Color(0.9f, 0.5f, 0.1f, 0.35f);     // Orange: 6th-10th increments
    // Spell range colors
    private static readonly Color HighlightSpellRange = new Color(0.4f, 0.3f, 0.9f, 0.3f);    // Purple: spell range area
    private static readonly Color HighlightSpellTarget = new Color(0.9f, 0.3f, 0.9f, 0.55f);  // Bright magenta: valid spell target
    // AoE preview colors
    private static readonly Color HighlightAoEPreview = new Color(1.0f, 0.5f, 0.0f, 0.45f);   // Orange: AoE shape preview
    private static readonly Color HighlightAoETarget = new Color(1.0f, 0.2f, 0.2f, 0.6f);     // Bright red: creature in AoE
    private static readonly Color HighlightAoEAlly = new Color(0.2f, 0.9f, 0.4f, 0.55f);      // Green: ally in AoE (Bless-type)

    public void Init(int x, int y)
    {
        X = x;
        Y = y;
        transform.position = SquareGridUtils.GridToWorld(x, y);
        gameObject.name = $"Square_{x}_{y}";

        _sr = GetComponent<SpriteRenderer>();
        if (_sr != null)
            _defaultColor = _sr.color;

        EnsureGroundItemTokenVisual();
        RefreshGroundItemTokenVisual();
    }

    public Vector2Int Coords => new Vector2Int(X, Y);

    /// <summary>
    /// The cell's highlight (the presentation gate, grouped AI turns step 8): the value is stored at once; the renderer
    /// is written at once in Passthrough, or at its CellHighlight beat while the presentation queues. Nothing reads a
    /// cell's highlight back.
    /// </summary>
    public void SetHighlight(HighlightType type)
    {
        _highlight = type;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.CellHighlight, Cell = this, Highlight = type });
            return;
        }
        ApplyHighlight(type);
    }

    /// <summary>The highlight last asked for (stored at call time, whatever the presentation shows).</summary>
    private HighlightType _highlight;
    internal HighlightType Highlight => _highlight;

    /// <summary>The custom overlay last asked for: its colour and whether it is on (stored at call time).</summary>
    private Color _overlayColor;
    private bool _overlayOn;

    /// <summary>Writes the highlight to the renderer (the former SetHighlight body).</summary>
    internal void ApplyHighlight(HighlightType type)
    {
        if (_sr == null) return;
        if (PresentationTrace.Recording)
            PresentationTrace.Cell(Coords, "t:" + type);
        switch (type)
        {
            case HighlightType.None:
                _sr.color = _defaultColor;
                break;
            case HighlightType.Move:
                _sr.color = HighlightMove;
                break;
            case HighlightType.FiveFootStep:
                _sr.color = HighlightFiveFootStep;
                break;
            case HighlightType.Attack:
                _sr.color = HighlightAttack;
                break;
            case HighlightType.AttackRange:
                _sr.color = HighlightAttackRange;
                break;
            case HighlightType.AttackDeadZone:
                _sr.color = HighlightAttackDeadZone;
                break;
            case HighlightType.BelievedFoe:
                _sr.color = HighlightBelievedFoe;
                break;
            case HighlightType.BlindStrike:
                _sr.color = HighlightBlindStrike;
                break;
            case HighlightType.Selected:
                _sr.color = HighlightSelected;
                break;
            case HighlightType.Flanking:
                _sr.color = HighlightFlanking;
                break;
            case HighlightType.RangeClose:
                _sr.color = HighlightRangeClose;
                break;
            case HighlightType.RangeMedium:
                _sr.color = HighlightRangeMedium;
                break;
            case HighlightType.RangeFar:
                _sr.color = HighlightRangeFar;
                break;
            case HighlightType.SpellRange:
                _sr.color = HighlightSpellRange;
                break;
            case HighlightType.SpellTarget:
                _sr.color = HighlightSpellTarget;
                break;
            case HighlightType.AoEPreview:
                _sr.color = HighlightAoEPreview;
                break;
            case HighlightType.AoETarget:
                _sr.color = HighlightAoETarget;
                break;
            case HighlightType.AoEAlly:
                _sr.color = HighlightAoEAlly;
                break;
        }
    }

    /// <summary>
    /// Apply a custom semi-transparent overlay color without changing base grid highlight logic.
    /// </summary>
    public void SetHighlight(Color color)
    {
        _overlayColor = color;
        _overlayOn = true;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.CellOverlay, Cell = this, Color = color, Flag = true });
            return;
        }
        ApplyOverlay(color);
    }

    /// <summary>Writes the custom overlay colour (the former SetHighlight(Color) body).</summary>
    internal void ApplyOverlay(Color color)
    {
        EnsureCustomHighlightOverlay();
        if (_customHighlightOverlay == null)
            return;

        _customHighlightOverlay.color = color;
        _customHighlightOverlay.enabled = true;
        if (PresentationTrace.Recording)
            PresentationTrace.Cell(Coords, "o:" + PresentationText.ColorText(color));
    }

    /// <summary>
    /// Clear custom overlay highlight used by persistent area effects (gated like SetHighlight: stored at once, written
    /// at once in Passthrough, at its beat while the presentation queues).
    /// </summary>
    public void ClearHighlight()
    {
        _overlayOn = false;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.CellOverlay, Cell = this, Flag = false });
            return;
        }
        ApplyOverlayClear();
    }

    /// <summary>Turns the custom overlay off (the former ClearHighlight body).</summary>
    internal void ApplyOverlayClear()
    {
        if (_customHighlightOverlay != null)
        {
            _customHighlightOverlay.enabled = false;
            if (PresentationTrace.Recording)
                PresentationTrace.Cell(Coords, "o:off");
        }
    }

    /// <summary>
    /// The highlight and overlay last asked for, whatever the presentation shows: read only by the presentation layer
    /// (step 9's Clear applies the latest cell state). No rules code reads a cell's highlight.
    /// </summary>
    internal HighlightType RequestedHighlight => _highlight;
    internal bool RequestedOverlayOn => _overlayOn;
    internal Color RequestedOverlayColor => _overlayColor;

    /// <summary>Whether the ground-item token should show: the cell holds items (rules state, read at once).</summary>
    internal bool RequestedGroundItemVisible => _groundItems.Count > 0;

    /// <summary>
    /// Writes the latest requested highlight, overlay and ground-item token at once (CombatPresentation.Clear: a reset
    /// drops the queued cell beats and shows the cell's last requested state instead).
    /// </summary>
    internal void ApplyRequestedState()
    {
        ApplyHighlight(_highlight);
        if (_overlayOn)
            ApplyOverlay(_overlayColor);
        else
            ApplyOverlayClear();
        ApplyGroundItemVisible(RequestedGroundItemVisible);
    }

    public void AddGroundItem(ItemData item)
    {
        if (item == null)
            return;

        _groundItems.Add(item);
        LightBearers.Dropped(item, Coords);
        RefreshGroundItemTokenVisual();
    }

    public bool RemoveGroundItem(ItemData item)
    {
        if (item == null)
            return false;

        bool removed = _groundItems.Remove(item);
        if (removed)
        {
            LightBearers.PickedUp(item);
            RefreshGroundItemTokenVisual();
        }

        return removed;
    }

    private void EnsureCustomHighlightOverlay()
    {
        if (_customHighlightOverlay == null)
            _customHighlightOverlay = CreateOverlay("CustomHighlightOverlay", -0.01f, 2);
    }

    /// <summary>Tints the square for the light on it (LightTint, which goes through the presentation gate); none when bright.</summary>
    internal void ShowLight(LightLevel light)
    {
        if (_lightTint == null)
        {
            if (light == LightLevel.Bright)
                return;
            _lightTint = CreateOverlay("LightTint", -0.005f, 1);
            if (_lightTint == null)
                return;
        }
        _lightTint.enabled = light != LightLevel.Bright;
        _lightTint.color = light == LightLevel.Dark ? DarkTint : ShadowyTint;
    }

    /// <summary>A hidden one-colour layer over the tile, <paramref name="above"/> sorting steps over it; null without a tile.</summary>
    private SpriteRenderer CreateOverlay(string layerName, float z, int above)
    {
        if (_sr == null)
            _sr = GetComponent<SpriteRenderer>();

        if (_sr == null)
            return null;

        GameObject overlayGO = new GameObject(layerName);
        overlayGO.transform.SetParent(transform, false);
        overlayGO.transform.localPosition = new Vector3(0f, 0f, z);
        overlayGO.transform.localScale = new Vector3(SquareGridUtils.CellSize, SquareGridUtils.CellSize, 1f);

        SpriteRenderer overlay = overlayGO.AddComponent<SpriteRenderer>();
        // Always use a solid white sprite so the mist tint is visible independently of base tile artwork.
        overlay.sprite = GetOrCreateCustomHighlightSprite();
        overlay.sortingLayerID = _sr.sortingLayerID;
        overlay.sortingOrder = _sr.sortingOrder + above;
        overlay.enabled = false;
        return overlay;
    }

    private static Sprite GetOrCreateCustomHighlightSprite()
    {
        if (_customHighlightSprite != null)
            return _customHighlightSprite;

        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        _customHighlightSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        _customHighlightSprite.name = "CellCustomHighlightSprite";
        return _customHighlightSprite;
    }

    private void EnsureGroundItemTokenVisual()
    {
        if (_groundItemTokenRenderer != null)
            return;

        GameObject tokenGO = new GameObject("GroundItemToken");
        tokenGO.transform.SetParent(transform, false);

        float halfCell = SquareGridUtils.CellSize * 0.5f;
        tokenGO.transform.localPosition = new Vector3(halfCell * 0.48f, -halfCell * 0.48f, 0f);
        tokenGO.transform.localScale = new Vector3(GroundItemTokenScale, GroundItemTokenScale, 1f);

        _groundItemTokenRenderer = tokenGO.AddComponent<SpriteRenderer>();
        _groundItemTokenRenderer.sprite = GetOrCreateGroundItemTokenSprite();
        _groundItemTokenRenderer.sortingOrder = GroundItemTokenSortingOrder;
        _groundItemTokenRenderer.enabled = false;
    }

    /// <summary>
    /// The ground-item token follows the cell's items through the presentation gate (UI-058, grouped AI turns step 9):
    /// shown or hidden at once in Passthrough, at its GroundItem beat while the presentation queues (an AI disarm's
    /// dropped weapon shows after the swing that dropped it). The item list itself is rules state and changes at once.
    /// </summary>
    private void RefreshGroundItemTokenVisual()
    {
        bool show = _groundItems.Count > 0;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.GroundItem, Cell = this, Flag = show });
            return;
        }
        ApplyGroundItemVisible(show);
    }

    /// <summary>Shows or hides the ground-item token's sprite (the former RefreshGroundItemTokenVisual body).</summary>
    internal void ApplyGroundItemVisible(bool show)
    {
        if (_groundItemTokenRenderer == null)
            EnsureGroundItemTokenVisual();

        if (_groundItemTokenRenderer != null)
            _groundItemTokenRenderer.enabled = show;
    }

    private static Sprite GetOrCreateGroundItemTokenSprite()
    {
        if (_groundItemTokenSprite != null)
            return _groundItemTokenSprite;

        const int size = 20;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color bag = new Color(0.50f, 0.30f, 0.15f, 1f);
        Color bagDark = new Color(0.33f, 0.18f, 0.09f, 1f);
        Color rope = new Color(0.84f, 0.73f, 0.45f, 1f);
        Color coin = new Color(0.96f, 0.82f, 0.24f, 1f);
        Color coinDark = new Color(0.79f, 0.60f, 0.12f, 1f);

        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = clear;
        texture.SetPixels(pixels);

        DrawFilledEllipse(texture, 10, 8, 6, 5, bag);
        DrawFilledEllipse(texture, 10, 13, 3, 2, bag);
        DrawFilledRect(texture, 7, 11, 6, 2, rope);

        DrawFilledEllipse(texture, 7, 5, 2, 2, coin);
        DrawFilledEllipse(texture, 11, 4, 2, 2, coin);
        DrawFilledEllipse(texture, 14, 6, 2, 2, coin);

        DrawEllipseOutline(texture, 10, 8, 6, 5, bagDark);
        DrawEllipseOutline(texture, 10, 13, 3, 2, bagDark);
        DrawEllipseOutline(texture, 7, 5, 2, 2, coinDark);
        DrawEllipseOutline(texture, 11, 4, 2, 2, coinDark);
        DrawEllipseOutline(texture, 14, 6, 2, 2, coinDark);

        texture.Apply();

        _groundItemTokenSprite = Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
        _groundItemTokenSprite.name = "GroundItemTokenSprite";
        return _groundItemTokenSprite;
    }

    private static void DrawFilledRect(Texture2D texture, int xMin, int yMin, int width, int height, Color color)
    {
        for (int y = yMin; y < yMin + height; y++)
        {
            for (int x = xMin; x < xMin + width; x++)
            {
                SetPixelSafe(texture, x, y, color);
            }
        }
    }

    private static void DrawFilledEllipse(Texture2D texture, int centerX, int centerY, int radiusX, int radiusY, Color color)
    {
        for (int y = centerY - radiusY; y <= centerY + radiusY; y++)
        {
            for (int x = centerX - radiusX; x <= centerX + radiusX; x++)
            {
                float nx = (x - centerX) / (float)radiusX;
                float ny = (y - centerY) / (float)radiusY;
                if (nx * nx + ny * ny <= 1f)
                    SetPixelSafe(texture, x, y, color);
            }
        }
    }

    private static void DrawEllipseOutline(Texture2D texture, int centerX, int centerY, int radiusX, int radiusY, Color color)
    {
        const float thickness = 0.26f;
        for (int y = centerY - radiusY - 1; y <= centerY + radiusY + 1; y++)
        {
            for (int x = centerX - radiusX - 1; x <= centerX + radiusX + 1; x++)
            {
                float nx = (x - centerX) / (float)radiusX;
                float ny = (y - centerY) / (float)radiusY;
                float d = nx * nx + ny * ny;
                if (Mathf.Abs(1f - d) <= thickness)
                    SetPixelSafe(texture, x, y, color);
            }
        }
    }

    private static void SetPixelSafe(Texture2D texture, int x, int y, Color color)
    {
        if (x < 0 || y < 0 || x >= texture.width || y >= texture.height)
            return;

        texture.SetPixel(x, y, color);
    }

    // OnMouseDown removed — click detection is handled via 2D raycasting
    // in GameManager.Update() for reliable behaviour across Input System modes.
}

public enum HighlightType
{
    None,
    Move,
    FiveFootStep,
    Attack,
    AttackRange,   // Generic melee attackable square preview (yellow-green)
    AttackDeadZone,// Reach dead-zone preview (dark gray)
    Selected,
    Flanking,
    RangeClose,    // 1st range increment (green) - no penalty
    RangeMedium,   // 2nd-5th range increments (yellow) - moderate penalty
    RangeFar,      // 6th-10th range increments (orange) - heavy penalty
    SpellRange,    // Spell range area (purple) - shows all hexes in spell range
    SpellTarget,   // Valid spell target (bright magenta) - clickable target within range
    AoEPreview,    // AoE shape preview (orange) - shows affected area before confirming
    AoETarget,     // Creature in AoE (bright red) - enemy that will be hit
    AoEAlly,       // Ally in AoE (green) - ally that will be buffed
    BelievedFoe,   // Where the attacker believes a foe to be that it does not see (batch 17 step 8b)
    BlindStrike    // A square in the dark that a blinded attacker cannot choose: a click strikes at random (DMG p.302)
}
