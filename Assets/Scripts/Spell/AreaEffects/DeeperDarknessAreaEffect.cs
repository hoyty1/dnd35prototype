using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Deeper Darkness (PHB p.217; batch 16 step 8b): Darkness (PHB p.216) with a 60-ft. radius and a duration of one day per
/// level. As a <see cref="DarknessAreaEffect"/> it is read wherever Darkness is (the dark-square cache, the miss chance,
/// Faerie Fire's "2nd level or higher" exception, LightAgainstDarkness's overlap with Daylight, both 3rd level).
/// Not built (the engine has no object anchor, SPL-361): the darkness moving with the touched object, the lightproof
/// cover, and its counters-and-dispels use against a light spell.
/// </summary>
public class DeeperDarknessAreaEffect : DarknessAreaEffect
{
    protected override Color GridHighlightColor => new Color(0f, 0f, 0f, 0.8f);

    protected override string RadiusText => "60-ft";

    protected override void Awake()
    {
        base.Awake();

        EffectName = "Deeper Darkness";
        SpellId = SpellNames.DEEPER_DARKNESS;
        Radius = 12f; // 60-ft radius
    }
}
