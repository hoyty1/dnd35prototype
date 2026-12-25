using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Daylight (PHB 3.5e p.216): 60-ft radius bright illumination.
/// - Object touched sheds bright light in a 60-ft radius and dim light for 60 ft. more (LightSource.AroundZone).
/// - Where it overlaps a magical darkness zone, both are negated in the shared squares and the otherwise prevailing light
///   holds there: the darkness gives no concealment in them, and both zones stay (LightAgainstDarkness, a delegated RAW
///   reading, batch 16 step 8b). Its "counters or dispels" use is the counterspell or a cast on the darkness's object,
///   which the engine cannot target (SPL-361); until batch 16 step 8b any overlap ended the whole Darkness zone.
/// - Duration 10 min/level (D).
/// - No save, no SR.
/// Visual uses warm golden semi-transparent grid-cell shading.
/// </summary>
public class DaylightAreaEffect : PersistentAreaEffect
{
    /// <summary>Its light beyond the zone's squares; null in a zone that never started.</summary>
    private LightSource _beyond;

    protected override Color GridHighlightColor => new Color(1f, 0.95f, 0.6f, 0.25f);
    protected override bool UseGridHighlighting => true;

    protected override void Awake()
    {
        base.Awake();

        EffectName = "Daylight";
        SpellId = SpellNames.DAYLIGHT;
        Shape = AreaShape.Circle;
        Radius = 12f; // 60-ft radius = 12 squares

        // Use per-cell golden overlay instead of a world mesh.
        ShowVisual = false;
    }

    protected override void OnAreaCreated()
    {
        LogEffect("60-ft radius fills with bright daylight.");
        if (VerticalExtent != null && VerticalExtent.Kind == AreaVolumeKind.Sphere)
            _beyond = LightField.Add(LightSource.AroundZone(VerticalExtent));

        // The dark squares change where this light overlaps a darkness zone (LightAgainstDarkness).
        DarknessAreaEffect.InvalidateVisionCache();
        LogOverlappingDarkness();
    }

    private void Update()
    {
        UpdateCharacterTracking();

        if (!IsGridHighlightApplied)
            ApplyGridHighlight();
    }

    public override void OnRoundStart()
    {
        base.OnRoundStart();

        if (!IsGridHighlightApplied)
            ApplyGridHighlight();
    }

    protected override void OnCreatureEntersArea(CharacterController character, bool isInitial)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        string timing = isInitial ? "is in" : "enters";
        LogEffect($"{character.Stats.CharacterName} {timing} bright daylight.");
        LightSensitivityRules.Update(character, gameManager != null ? gameManager : GameManager.Instance);
    }

    protected override void OnCreatureInAreaAtRoundStart(CharacterController character)
    {
        // Daylight has no per-round effect on creatures;
        // it just provides illumination.
    }

    protected override void OnCreatureExitsArea(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return;

        LogEffect($"{character.Stats.CharacterName} leaves the area of daylight.");
        LightSensitivityRules.Update(character, gameManager != null ? gameManager : GameManager.Instance);
    }

    protected override void OnAreaExpires()
    {
        LightField.Remove(_beyond);
        DarknessAreaEffect.InvalidateVisionCache();
        RemoveGridHighlight();
        LogEffect("Daylight spell expires.");
        LogEffect("The bright illumination fades away.");
    }

    protected override void OnDestroy()
    {
        LightField.Remove(_beyond);
        DarknessAreaEffect.InvalidateVisionCache();
        base.OnDestroy();
    }

    /// <summary>
    /// Logs each magical darkness zone this light overlaps and what the overlap does (PHB p.216-217; LightAgainstDarkness):
    /// the shared squares keep the otherwise prevailing light, and both zones stay.
    /// </summary>
    private void LogOverlappingDarkness()
    {
        if (!AreaEffectManager.HasInstance || AffectedCells == null)
            return;

        List<DarknessAreaEffect> darknessAreas = AreaEffectManager.Instance.GetEffectsOfType<DarknessAreaEffect>();
        if (darknessAreas == null)
            return;

        int lightLevel = LightAgainstDarkness.LevelOf(this);
        for (int i = 0; i < darknessAreas.Count; i++)
        {
            DarknessAreaEffect darkness = darknessAreas[i];
            if (darkness == null || darkness.AffectedCells == null)
                continue;
            int shared = 0;
            foreach (Vector2Int cell in AffectedCells)
                if (darkness.AffectedCells.Contains(cell))
                    shared++;
            if (shared == 0)
                continue;
            string darknessName = darkness.EffectName ?? "Darkness";
            LogEffect(LightAgainstDarkness.LightSuppresses(lightLevel, LightAgainstDarkness.LevelOf(darkness))
                ? $"☀ Daylight and {darknessName} negate each other in {shared} shared squares; both remain elsewhere."
                : $"☀ {darknessName} overpowers Daylight in {shared} shared squares.");
        }
    }

    /// <summary>
    /// Static utility: check if a position is within any active Daylight area.
    /// </summary>
    public static bool IsPositionInDaylight(Vector2Int position)
    {
        if (!AreaEffectManager.HasInstance)
            return false;

        List<DaylightAreaEffect> daylightAreas = AreaEffectManager.Instance.GetEffectsOfType<DaylightAreaEffect>();
        if (daylightAreas == null)
            return false;

        for (int i = 0; i < daylightAreas.Count; i++)
        {
            DaylightAreaEffect area = daylightAreas[i];
            if (area == null || area.AffectedCells == null)
                continue;

            if (area.AffectedCells.Contains(position))
                return true;
        }

        return false;
    }
}
