using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// The lasting area of Invisibility Purge (PHB p.245; batch 17 step 3, SPL-428, SPL-192): a sphere round the caster, 5 ft.
/// for each caster level, that moves with it for 1 minute per level. Whatever is invisible is visible while it is inside, the
/// caster itself included. It suppresses the invisibility and ends nothing: a creature that leaves the area with its spell
/// still running is invisible again. <see cref="SightRules.IsInvisibleTo"/> asks it (EffectService.IsInvisibilityPurged),
/// so everything invisibility does stops together.
/// <para>
/// Delegated RAW reading 2026-12-24 (docs/systems/RULES_COVERAGE.md 4.1): the point of origin is the same corner of the
/// caster's space all the time, the default one (AoESystem.GetCreatureCentredOrigins), for the caster cannot choose it by
/// creatures it does not see. Blinking is no invisibility of this kind: the creature is ethereal. The caster's death does not
/// end it: the spell runs for its duration (PHB p.176, p.245) around the body.
/// </para>
/// </summary>
[System.Serializable]
public sealed class InvisibilityPurgeEffect : EmanationEffectData
{
    [System.NonSerialized] private SpellData _spell;

    /// <summary>The area of <paramref name="caster"/>'s purge; it ends with the tracked effect on the caster (<see cref="EndFor"/>).</summary>
    public static InvisibilityPurgeEffect Create(CharacterController caster, SpellData spell, int durationRounds, int casterLevel)
    {
        int radius = Mathf.Max(1, casterLevel);
        return new InvisibilityPurgeEffect
        {
            _spell = spell,
            CenterCreature = caster,
            RadiusSquares = radius,
            RadiusFeet = radius * 5f,
            // One round more than the spell: the tracked effect runs out at the caster's initiative count, after the round
            // boundary that ticks this area, and ends it.
            RemainingRounds = Mathf.Max(1, durationRounds) + 1,
            CasterLevel = casterLevel,
            CasterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : string.Empty,
            SourceSpellId = SpellNames.INVISIBILITY_PURGE
        };
    }

    protected override bool EndsWithCenterDeath => false;

    /// <summary>
    /// Whether <paramref name="creature"/>'s invisibility is taken away here and now: some square of its space is in the
    /// sphere with line of effect to its origin (PHB p.175-176), no globe of invulnerability keeps the spell out (PHB
    /// p.236), and it is not one of the monsters the purge does not reveal (MM p.161, p.207; CreatureSenses.PurgeProof). Pure.
    /// </summary>
    internal bool Suppresses(CharacterController creature)
    {
        if (creature == null || !IsActive || CenterCreature == null)
            return false;
        if (SenseRules.Of(creature).PurgeProof)
            return false;
        if (creature != CenterCreature && !Reaches(creature))
            return false;
        return !LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(_spell, creature);
    }

    private bool Reaches(CharacterController creature)
    {
        GridIntersection origin = AoESystem.GetCreatureCentredOrigins(CenterCreature)[0];
        int originFeet = CenterCreature.ElevationFeet;
        if (!AoESystem.IsCreatureInBurst(origin, RadiusSquares, creature, originFeet))
            return false;
        if (!LineOfEffectService.HasBlockers)
            return true;

        HashSet<Vector2Int> blockers = LineOfEffectService.GetAllBlockerCells();
        bool flat = originFeet == 0 && creature.ElevationFeet == 0;
        float middle = creature.ElevationFeet + VerticalGeometry.HeightFeet(creature) * 0.5f;
        foreach (Vector2Int square in creature.GetOccupiedSquares())
        {
            if (!AoESystem.IsSquareWithinRadius(origin, RadiusSquares, square))
                continue;
            if (blockers.Contains(square)
                || !(flat ? AoESystem.IsLineOfEffectBlocked(origin, square)
                    : AoESystem.IsLineOfEffectBlockedAtHeights(origin, originFeet, square, middle, blockers)))
                return true;
        }
        return false;
    }

    /// <summary>Ends the purge round <paramref name="caster"/>: its tracked effect ended (expiry, dispel, rest; StatusEffectManager).</summary>
    public static void EndFor(CharacterController caster)
    {
        if (caster != null)
            EffectService.UnregisterEmanation<InvisibilityPurgeEffect>(caster);
    }

    public override string GetEffectName() => "Invisibility Purge";

    public override void OnUnregistered() => IsActive = false;

    // Nothing is put on the creatures inside: SightRules asks the area each time.
    public override void OnCreatureEntersArea(CharacterController creature) { }
    public override void OnCreatureLeavesArea(CharacterController creature) { }
    public override void ApplyEffectsToCreature(CharacterController creature) { }
    public override void RemoveEffectsFromCreature(CharacterController creature) { }
}
