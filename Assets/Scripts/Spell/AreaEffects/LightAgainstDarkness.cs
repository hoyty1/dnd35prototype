using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Light against magical darkness (batch 16 step 8b; PHB p.216-217 Darkness, Daylight and Deeper Darkness, p.248 Light):
/// the one rule for where a magical darkness zone darkens a square, for Darkness, Deeper Darkness and Daylight.
/// <para>
/// Delegated RAW reading (2026-12-02, docs/systems/RULES_COVERAGE.md 4.1, the research pack's reading 1): where a light
/// zone and a magical darkness zone overlap, the shared squares keep the light that would otherwise prevail, so the
/// darkness gives no concealment there, and both zones stay. A light spell of a level equal to or higher than the
/// darkness's does this (Daylight, 3rd, against Darkness, 2nd: "brought into an area of magical darkness (or vice versa)
/// is temporarily negated"; Daylight against Deeper Darkness, both 3rd: suppressed "in the overlapping areas"); a lower
/// one does not function there (Darkness: lower-level light spells cannot brighten it; Light, PHB p.248). The books'
/// "counters and dispels" is read as the counterspell use (PHB p.170-171) or the spell cast on the object that radiates
/// the opposed effect. Neither is built (SPL-361): a zone is a fixed set of squares with no object anchor to target, and
/// the counterspell has no light-against-darkness counters (CounterspellData.DesignatedCounterPairs holds none, and a
/// readied counterspell is not offered in play, SPL-047). A Daylight no longer ends a whole Darkness zone on contact (the
/// old DaylightAreaEffect.DispelOverlappingDarkness, which no owner decision recorded).
/// </para>
/// "The otherwise prevailing light" is <see cref="LightField"/>'s: the light of the room and of what burns in it. In a bright
/// room a suppressed square simply gives no concealment; in a dark one it is as dark as without the two spells.
/// </summary>
public static class LightAgainstDarkness
{
    /// <summary>One zone of light or magical darkness: its squares, its spell level and its extent in height (null: every height).</summary>
    public struct Zone
    {
        public HashSet<Vector2Int> Cells;
        public int Level;
        public AreaVolume Volume;

        public Zone(HashSet<Vector2Int> cells, int level, AreaVolume volume = null)
        {
            Cells = cells;
            Level = level;
            Volume = volume;
        }
    }

    /// <summary>
    /// The spell level of a light or darkness zone: the level its cast had (PersistentAreaEffect.CastSpellLevel, a
    /// Heightened cast's higher level, PHB p.95), else its spell's listed level (Darkness 2, Deeper Darkness and Daylight 3).
    /// </summary>
    public static int LevelOf(PersistentAreaEffect zone)
    {
        if (zone == null)
            return 0;
        if (zone.CastSpellLevel > 0)
            return zone.CastSpellLevel;
        return LevelOf(zone.SpellId);
    }

    /// <summary>
    /// The level a cast of <paramref name="spell"/> (the cast's spell clone) gives its zone: the listed level raised by
    /// Heighten Spell (PHB p.95: a heightened spell is a higher-level spell for every effect that depends on its level;
    /// SpellSaveDCRules.GetEffectiveSpellLevel without a casting class, as the lesser globe reads it).
    /// </summary>
    public static int CastLevelOf(SpellData spell)
    {
        if (spell == null)
            return 0;
        int level = SpellSaveDCRules.GetEffectiveSpellLevel(spell, null, spell.MetamagicDataRef);
        return level > 0 ? level : LevelOf(spell.SpellId);
    }

    /// <summary>The listed level of <paramref name="spellId"/>; Darkness 2 when the database lacks it.</summary>
    public static int LevelOf(string spellId)
    {
        SpellData spell = string.IsNullOrEmpty(spellId) ? null : SpellDatabase.GetSpell(spellId);
        if (spell != null)
            return spell.SpellLevel;
        return spellId == SpellNames.DAYLIGHT || spellId == SpellNames.DEEPER_DARKNESS ? 3 : 2;
    }

    /// <summary>
    /// Whether a light zone of <paramref name="lightLevel"/> suppresses a darkness zone of <paramref name="darknessLevel"/>
    /// where they overlap. The level test's basis is Darkness's own text (PHB p.216): light spells of a lower level cannot
    /// brighten it, higher-level ones are not affected by it; Daylight's "negated in the overlapping areas" (the same
    /// page, and Deeper Darkness's, p.217) is read for the light of an equal or higher level that every listed pairing has.
    /// Only a Heightened darkness (a higher-level cast, PHB p.95) outranks Daylight.
    /// </summary>
    public static bool LightSuppresses(int lightLevel, int darknessLevel) => lightLevel >= darknessLevel;

    /// <summary>
    /// Whether a light zone in play suppresses <paramref name="darkness"/> at <paramref name="cell"/> (the overlap rule
    /// above). The light zones in play are the Daylight zones (Light, Dancing Lights and Continual Flame are sources that
    /// their bearer carries, LightBearers).
    /// </summary>
    public static bool IsSuppressedAt(DarknessAreaEffect darkness, Vector2Int cell)
    {
        if (darkness == null || !AreaEffectManager.HasInstance)
            return false;
        List<DaylightAreaEffect> lights = AreaEffectManager.Instance.GetEffectsOfType<DaylightAreaEffect>();
        if (lights == null || lights.Count == 0)
            return false;
        int darknessLevel = LevelOf(darkness);
        for (int i = 0; i < lights.Count; i++)
        {
            DaylightAreaEffect light = lights[i];
            if (light == null || light.AffectedCells == null || !light.AffectedCells.Contains(cell))
                continue;
            if (LightSuppresses(LevelOf(light), darknessLevel))
                return true;
        }
        return false;
    }

    /// <summary>The highest level among <paramref name="zones"/> that hold the one square of <paramref name="at"/> at its height; 0 for none.</summary>
    internal static int StrongestAt(IReadOnlyList<Zone> zones, CreatureLineOfEffect.Space at)
    {
        int level = 0;
        for (int i = 0; i < zones.Count; i++)
            if (zones[i].Level > level && zones[i].Cells.Contains(at.Base)
                && (zones[i].Volume == null || zones[i].Volume.MeetsBandAt(at.Base, at.BottomFeet, at.HeightFeet)))
                level = zones[i].Level;
        return level;
    }

    /// <summary>Whether magical darkness prevails on the one square of <paramref name="at"/> at its height: no
    /// Daylight and no bright light of a source with a spell of its level or higher (<see cref="LightField.ShinesInDarkness"/>, to
    /// eyes that see bright light <paramref name="lowLight"/> times as far) keeps it lit.</summary>
    internal static bool IsMagicallyDark(CreatureLineOfEffect.Space at, int lowLight = 1)
    {
        int darkness = StrongestAt(SightZones.DarknessInPlay, at);
        return darkness > 0 && !LightSuppresses(StrongestAt(SightZones.LightInPlay, at), darkness)
            && !LightField.ShinesInDarkness(at, darkness, lowLight);
    }

    /// <summary>Whether a light spell of <paramref name="lightLevel"/> at the one square of <paramref name="at"/> lies in a darkness of a higher level that no Daylight cancels there.</summary>
    internal static bool IsPutOutAt(CreatureLineOfEffect.Space at, int lightLevel)
    {
        int darkness = StrongestAt(SightZones.DarknessInPlay, at);
        return darkness > 0 && !LightSuppresses(lightLevel, darkness) && !LightSuppresses(StrongestAt(SightZones.LightInPlay, at), darkness);
    }

    /// <summary>The darkness and light zones in play, as zones (for <see cref="DarkCells"/>).</summary>
    public static void CurrentZones(List<Zone> darkness, List<Zone> light)
    {
        if (!AreaEffectManager.HasInstance)
            return;
        List<DarknessAreaEffect> dark = AreaEffectManager.Instance.GetEffectsOfType<DarknessAreaEffect>();
        if (dark != null && darkness != null)
            for (int i = 0; i < dark.Count; i++)
                if (dark[i] != null && dark[i].AffectedCells != null)
                    darkness.Add(new Zone(dark[i].AffectedCells, LevelOf(dark[i]), dark[i].VerticalExtent));
        List<DaylightAreaEffect> lit = AreaEffectManager.Instance.GetEffectsOfType<DaylightAreaEffect>();
        if (lit != null && light != null)
            for (int i = 0; i < lit.Count; i++)
                if (lit[i] != null && lit[i].AffectedCells != null)
                    light.Add(new Zone(lit[i].AffectedCells, LevelOf(lit[i]), lit[i].VerticalExtent));
    }

    /// <summary>
    /// The squares that are magically dark given <paramref name="darkness"/> and <paramref name="light"/>: a square of a
    /// darkness zone that no light zone of an equal or higher level also covers. The rules' cache
    /// (DarknessAreaEffect.IsPositionInMagicalDarkness) and the scenarios' use it; sight takes them zone by zone, with their
    /// heights (<see cref="DarkAreas"/>).
    /// </summary>
    public static HashSet<Vector2Int> DarkCells(List<Zone> darkness, List<Zone> light)
    {
        var result = new HashSet<Vector2Int>();
        for (int d = 0; darkness != null && d < darkness.Count; d++)
            if (darkness[d].Cells != null)
                result.UnionWith(DarkCellsOf(darkness[d], light));
        return result;
    }

    /// <summary>The squares of one darkness that no light of <paramref name="light"/> keeps lit: the zone's own set when none does.</summary>
    private static HashSet<Vector2Int> DarkCellsOf(Zone zone, List<Zone> light)
    {
        HashSet<Vector2Int> cells = zone.Cells;
        for (int l = 0; light != null && l < light.Count; l++)
        {
            if (light[l].Cells == null || !LightSuppresses(light[l].Level, zone.Level) || !cells.Overlaps(light[l].Cells))
                continue;
            if (cells == zone.Cells)
                cells = new HashSet<Vector2Int>(cells);
            cells.ExceptWith(light[l].Cells);
        }
        return cells;
    }

    /// <summary>
    /// The magically dark squares, zone by zone with their heights, as sight meets them (SightZones; batch 17 step 4): the
    /// zones in play, and for the AI's value of a darkness or light it might cast that zone with them (ConcealmentValue). The squares that a light source
    /// keeps lit are left out by each area's own test, at the height asked for, to eyes that see bright light
    /// <paramref name="lowLight"/> times as far (<see cref="LightField.ShinesInDarkness"/>).
    /// </summary>
    internal static void DarkAreas(List<Zone> darkness, List<Zone> light, List<SightZones.Area> into, int lowLight = 1)
    {
        for (int d = 0; darkness != null && d < darkness.Count; d++)
        {
            HashSet<Vector2Int> cells = darkness[d].Cells != null ? DarkCellsOf(darkness[d], light) : null;
            if (cells != null && cells.Count > 0)
                into.Add(new SightZones.Area(cells, darkness[d].Volume, "Magical Darkness", darkness[d].Level, lowLight));
        }
    }
}
