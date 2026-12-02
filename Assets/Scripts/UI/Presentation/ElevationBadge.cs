using UnityEngine;

/// <summary>
/// A token's flight and elevation badge (batch 16 step 3, docs/designs/mm_specials_batch16.md design choice DC7: the
/// owner's request of 2026-11-30 for flight and elevation measurements on each creature's token). A <c>TextMesh</c> on
/// a child of <see cref="TokenView.Body"/>, in the style of the summon's "[S]" badge (SummonedCreatureVisual), below the
/// token:
/// <list type="bullet">
/// <item>a flying creature (<see cref="AerialMovementRules.IsFlying(CharacterController)"/>) shows the flight marker and
/// its elevation in feet, "FLY 0 ft" at the ground;</item>
/// <item>a creature above the ground that is not flying (falling, levitating, the Fly spell's descent) shows its
/// elevation alone, "10 ft";</item>
/// <item>a creature that walks or has landed shows nothing.</item>
/// </list>
/// The view shows the model's values in Live mode (<see cref="TokenView.SyncFromModel"/>) and a keyframe's
/// (<see cref="TokenPicture.ElevationFeet"/>, <see cref="TokenPicture.IsFlying"/>) in Held mode, so the badge never runs
/// ahead of the token's movement. Presentation only: it reads nothing but what it is given, never draws a die and never
/// writes rules state. The view adds it on first use, so a token that never flies carries none.
/// </summary>
public sealed class ElevationBadge : MonoBehaviour
{
    /// <summary>The flight marker shown before a flier's elevation.</summary>
    public const string FlightMarker = "FLY";

    private TextMesh _text;
    private MeshRenderer _renderer;
    private GameObject _label;
    private bool _hasShown;
    private int _shownFeet;
    private bool _shownFlying;

    /// <summary>The text the badge shows for <paramref name="elevationFeet"/> and <paramref name="flying"/> ("" when it shows nothing).</summary>
    public static string TextFor(int elevationFeet, bool flying)
    {
        if (flying)
            return FlightMarker + " " + Mathf.Max(0, elevationFeet) + " ft";
        return elevationFeet > 0 ? elevationFeet + " ft" : string.Empty;
    }

    /// <summary>True when a creature with these values shows a badge.</summary>
    public static bool Shows(int elevationFeet, bool flying) => flying || elevationFeet > 0;

    /// <summary>
    /// The flight and elevation details the CombatUI texts add to a creature's details (DC7): "fly 60 ft. (perfect),
    /// flying, elevation 0 ft" for a creature with a fly speed, "elevation 10 ft" for one above the ground without one,
    /// and "" for a creature with no fly speed on the ground. The fly speed shown is the effective one
    /// (<see cref="CharacterStats.SpeedFeetFor"/> in <see cref="MovementMode.Fly"/>: Haste, armor, load and the condition
    /// multipliers, the figure the panel's main speed shows while the creature flies), with the MM's base speed after the
    /// maneuverability when the two differ: "fly 90 ft. (good; base 60)". "On the ground" only for a flier that walks at
    /// elevation 0; one above the ground that cannot fly now says neither (it is falling, DR13).
    /// </summary>
    public static string DetailText(CharacterController creature)
    {
        if (creature == null || creature.Stats == null)
            return string.Empty;
        CharacterStats s = creature.Stats;
        int elevation = creature.ElevationFeet;
        if (!AerialMovementRules.HasFlySpeed(s))
            return elevation > 0 ? "elevation " + elevation + " ft" : string.Empty;
        int effective = s.SpeedFeetFor(MovementMode.Fly);
        // The base is the creature's own fly speed, or the fly spell's 60 ft. (PHB p.232) when only the spell gives one;
        // the maneuverability is the faster flight's (AerialMovementRules.EffectiveManeuverability; batch 16 step 6).
        int baseFeet = s.FlySpeedFeet > 0 ? Mathf.Max(s.FlySpeedFeet, s.FlySpellActive ? AerialMovementRules.FlySpellFeet : 0) : AerialMovementRules.FlySpellFeet;
        string fly = "fly " + effective + " ft. (" + AerialMovementRules.EffectiveManeuverability(s).ToString().ToLowerInvariant()
                     + (effective != baseFeet ? "; base " + baseFeet : string.Empty)
                     + (s.FlySpellActive ? "; fly spell" : string.Empty) + ")";
        string state = AerialMovementRules.IsFlying(creature) ? ", flying" : (elevation == 0 ? ", on the ground" : string.Empty);
        return fly + state + ", elevation " + elevation + " ft";
    }

    /// <summary>The text the badge shows now ("" when hidden or not built).</summary>
    public string ShownText => _label != null && _label.activeSelf && _text != null ? _text.text : string.Empty;

    /// <summary>True while the badge shows something.</summary>
    public bool IsShown => _label != null && _label.activeSelf;

    /// <summary>The badge's renderer (the view hides it with the rest of the token until a spawn beat).</summary>
    public MeshRenderer Renderer => _renderer;

    /// <summary>Shows the badge for these values, or hides it; rebuilds the text only when a value changed.</summary>
    public void Show(int elevationFeet, bool flying)
    {
        bool shows = Shows(elevationFeet, flying);
        if (_hasShown && elevationFeet == _shownFeet && flying == _shownFlying && (_label == null || _label.activeSelf == shows))
            return;
        _hasShown = true;
        _shownFeet = elevationFeet;
        _shownFlying = flying;
        if (!shows)
        {
            if (_label != null && _label.activeSelf)
                _label.SetActive(false);
            return;
        }
        EnsureBuilt();
        _text.text = TextFor(elevationFeet, flying);
        _text.color = flying ? new Color(0.55f, 0.85f, 1f, 0.98f) : new Color(1f, 0.85f, 0.45f, 0.98f);
        if (!_label.activeSelf)
            _label.SetActive(true);
    }

    private void EnsureBuilt()
    {
        if (_label != null)
            return;
        _label = new GameObject("ElevationBadge");
        _label.transform.SetParent(transform, false);
        _label.transform.localPosition = new Vector3(0f, -0.56f, 0f);
        _text = _label.AddComponent<TextMesh>();
        _text.anchor = TextAnchor.MiddleCenter;
        _text.alignment = TextAlignment.Center;
        _text.characterSize = 0.08f;
        _text.fontSize = 48;
        _renderer = _label.GetComponent<MeshRenderer>();
        if (_renderer != null)
            _renderer.sortingOrder = 62;
    }

    private void OnDestroy()
    {
        if (_label != null)
        {
            if (Application.isPlaying)
                Destroy(_label);
            else
                DestroyImmediate(_label);
        }
    }
}
