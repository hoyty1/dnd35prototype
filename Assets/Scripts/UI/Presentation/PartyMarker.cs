using UnityEngine;

/// <summary>
/// What a <see cref="TokenView"/> draws besides or instead of its token under fair information (batch 17 step 16,
/// <see cref="PartyMark"/>): the dim ring round a creature that only another character sees, and the "?" on the square where the
/// party last knew an unseen one to be. The "?" is a child of the view's root, not of its Body: it stands on the square the party
/// knows, whatever the token does. It fades with the rounds alone, so it never tells that the creature has left. Built on first
/// use; it reads nothing but the mark it is given.
/// </summary>
internal sealed class PartyMarker
{
    private const float RingToToken = 1.5f;
    private static readonly Color RingColor = new Color(0.25f, 0.45f, 0.95f, 0.6f);
    private static readonly Color FreshColor = new Color(1f, 0.92f, 0.3f, 1f);
    private static readonly Color BackColor = new Color(0.08f, 0.08f, 0.14f, 0.85f);
    private static Sprite _ringSprite, _discSprite;

    private readonly Transform _root;
    private readonly SpriteRenderer _token;
    private SpriteRenderer _ring;
    private TextMesh _question, _caption;
    private SpriteRenderer _back;
    private PartyMark _shown;

    public PartyMarker(Transform root, SpriteRenderer token)
    {
        _root = root;
        _token = token;
    }

    /// <summary>The "?" shown now with its caption (<see cref="TextOf"/>), empty when there is none.</summary>
    public string QuestionText => _question != null && _question.transform.parent.gameObject.activeSelf ? TextOf(_shown) : string.Empty;
    public Vector3 QuestionPosition => _question != null ? _question.transform.parent.position : default;
    public Color QuestionColor => _question != null ? _question.color : default;
    public bool RingShown => _ring != null && _ring.gameObject.activeSelf;

    /// <summary>How strongly a "?" learned <paramref name="roundsAgo"/> rounds ago, before its finder's last turn, still shows.</summary>
    internal static float OldAlpha(int roundsAgo) => Mathf.Max(0.3f, 0.7f - 0.08f * Mathf.Max(0, roundsAgo));

    internal static string TextOf(PartyMark mark)
    {
        if (!mark.HasSquare)
            return string.Empty;
        string under = CaptionOf(mark);
        return under.Length > 0 ? "?\n" + under : "?";
    }

    /// <summary>What stands under the "?": the height it was at, if any, and for an old one the round.</summary>
    private static string CaptionOf(PartyMark mark)
    {
        string height = mark.ElevationFeet > 0 ? mark.ElevationFeet + " ft" : string.Empty;
        if (mark.Sight != PartySight.SquareOld)
            return height;
        string round = mark.Round > 0 ? "round " + mark.Round : "start";
        return height.Length > 0 ? height + "\n" + round : round;
    }

    public void Show(PartyMark mark)
    {
        ShowRing(mark.Sight == PartySight.ShownToOthers);
        if (_shown.Equals(mark))
            return;
        _shown = mark;
        if (!mark.HasSquare)
        {
            if (_question != null)
                _question.transform.parent.gameObject.SetActive(false);
            return;
        }
        if (_question == null)
            _question = BuildQuestion();
        _question.transform.parent.gameObject.SetActive(true);
        _caption.text = CaptionOf(mark);
        _question.color = mark.Sight == PartySight.SquareFresh ? FreshColor : new Color(0.9f, 0.9f, 0.96f, OldAlpha(mark.RoundsAgo));
        _caption.color = _question.color;
        _back.color = new Color(BackColor.r, BackColor.g, BackColor.b, BackColor.a * _question.color.a);
        _question.transform.parent.position = SquareGridUtils.GridToWorld(mark.Square);
    }

    private void ShowRing(bool shown)
    {
        if (_ring == null)
        {
            if (!shown || _token == null)
                return;
            _ring = BuildRing();
        }
        if (_ring.gameObject.activeSelf != shown)
            _ring.gameObject.SetActive(shown);
        if (!shown || _token.sprite == null)
            return;
        Vector3 size = _token.sprite.bounds.size; // of the token's own space: the ring grows with the token
        _ring.transform.localScale = Vector3.one * (Mathf.Max(size.x, size.y) * RingToToken);
        _ring.sortingLayerID = _token.sortingLayerID;
        _ring.sortingOrder = _token.sortingOrder + 1;
    }

    private SpriteRenderer BuildRing()
    {
        var go = new GameObject("PartyRing");
        go.transform.SetParent(_token.transform, false);
        SpriteRenderer ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = RingSprite();
        ring.color = RingColor;
        return ring;
    }

    private TextMesh BuildQuestion()
    {
        var go = new GameObject("PartyQuestionMark");
        go.transform.SetParent(_root, false);
        TextMesh text = AddText(go.transform, "Mark", 0.12f, 0.1f);
        text.text = "?";
        _caption = AddText(go.transform, "Caption", 0.041f, -0.24f);
        var back = new GameObject("Back"); // a dark disc: the board is light
        back.transform.SetParent(go.transform, false);
        back.transform.localScale = Vector3.one * SquareGridUtils.CellSize;
        _back = back.AddComponent<SpriteRenderer>();
        _back.sprite = DiscSprite();
        _back.sortingOrder = 62;
        return text;
    }

    private static TextMesh AddText(Transform parent, string name, float characterSize, float up)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, up * SquareGridUtils.CellSize, 0f);
        TextMesh text = go.AddComponent<TextMesh>();
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = characterSize;
        text.fontSize = 48;
        text.fontStyle = FontStyle.Bold;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null)
            renderer.sortingOrder = 63;
        return text;
    }

    /// <summary>A thin circle, one unit across.</summary>
    private static Sprite RingSprite() => _ringSprite != null ? _ringSprite : _ringSprite = CircleSprite(d => 2.5f - Mathf.Abs(d - 28.5f));

    /// <summary>A filled one.</summary>
    private static Sprite DiscSprite() => _discSprite != null ? _discSprite : _discSprite = CircleSprite(d => 31f - d);

    /// <summary>A sprite one unit across whose alpha is <paramref name="alpha"/> of the distance to its middle in pixels (32 at the edge).</summary>
    private static Sprite CircleSprite(System.Func<float, float> alpha)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) * 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(d)));
            }
        tex.SetPixels(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
