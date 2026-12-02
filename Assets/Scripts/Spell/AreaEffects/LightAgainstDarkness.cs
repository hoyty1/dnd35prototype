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
/// The game has no illumination model: "the otherwise prevailing light" is whatever the battle map has, which gives no
/// concealment, so a suppressed square simply gives none.
/// </summary>
public static class LightAgainstDarkness
{
    /// <summary>One zone of light or magical darkness: its squares and its spell level.</summary>
    public struct Zone
    {
        public HashSet<Vector2Int> Cells;
        public int Level;

        public Zone(HashSet<Vector2Int> cells, int level)
        {
            Cells = cells;
            Level = level;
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
    /// above). The light zones in play are the Daylight zones (Light, Dancing Lights and Continual Flame make no zone,
    /// SPL-131).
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

    /// <summary>The darkness and light zones in play, as zones (for <see cref="DarkCells"/>).</summary>
    public static void CurrentZones(List<Zone> darkness, List<Zone> light)
    {
        if (!AreaEffectManager.HasInstance)
            return;
        List<DarknessAreaEffect> dark = AreaEffectManager.Instance.GetEffectsOfType<DarknessAreaEffect>();
        if (dark != null && darkness != null)
            for (int i = 0; i < dark.Count; i++)
                if (dark[i] != null && dark[i].AffectedCells != null)
                    darkness.Add(new Zone(dark[i].AffectedCells, LevelOf(dark[i])));
        List<DaylightAreaEffect> lit = AreaEffectManager.Instance.GetEffectsOfType<DaylightAreaEffect>();
        if (lit != null && light != null)
            for (int i = 0; i < lit.Count; i++)
                if (lit[i] != null && lit[i].AffectedCells != null)
                    light.Add(new Zone(lit[i].AffectedCells, LevelOf(lit[i])));
    }

    /// <summary>
    /// The squares that are magically dark given <paramref name="darkness"/> and <paramref name="light"/>: a square of a
    /// darkness zone that no light zone of an equal or higher level also covers. The rules' cache
    /// (DarknessAreaEffect.IsPositionInMagicalDarkness) and the AI's darkness value (a zone it might cast added to the
    /// zones in play) both use it.
    /// </summary>
    public static HashSet<Vector2Int> DarkCells(List<Zone> darkness, List<Zone> light)
    {
        var result = new HashSet<Vector2Int>();
        if (darkness == null)
            return result;
        for (int d = 0; d < darkness.Count; d++)
        {
            Zone zone = darkness[d];
            if (zone.Cells == null)
                continue;
            foreach (Vector2Int cell in zone.Cells)
            {
                if (result.Contains(cell))
                    continue;
                bool suppressed = false;
                if (light != null)
                {
                    for (int l = 0; l < light.Count && !suppressed; l++)
                        suppressed = light[l].Cells != null && light[l].Cells.Contains(cell) && LightSuppresses(light[l].Level, zone.Level);
                }
                if (!suppressed)
                    result.Add(cell);
            }
        }
        return result;
    }

    /// <summary>
    /// Whether an attack from <paramref name="from"/> to <paramref name="to"/> involves a dark square of
    /// <paramref name="darkCells"/> (the attacker's square, the target's, or one the straight line between them crosses):
    /// the game's Darkness concealment test (DarknessAreaEffect.GetAttackConcealmentMissChance), on any set of squares.
    /// </summary>
    public static bool AttackInvolvesDarkness(Vector2Int from, Vector2Int to, HashSet<Vector2Int> darkCells)
    {
        if (darkCells == null || darkCells.Count == 0)
            return false;
        if (darkCells.Contains(from) || darkCells.Contains(to))
            return true;
        foreach (Vector2Int cell in DarknessAreaEffect.LineCells(from, to))
        {
            if (cell == from || cell == to)
                continue;
            if (darkCells.Contains(cell))
                return true;
        }
        return false;
    }
}
