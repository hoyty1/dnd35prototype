using UnityEngine;

/// <summary>
/// A creature's flight maneuverability (MM p.312, DMG p.20 Table 2-1), worst to best. <see cref="None"/>: it has no fly
/// speed. The numeric order is the rank, so a higher value is the better flier.
/// </summary>
public enum FlyManeuverability
{
    None = 0,
    Clumsy = 1,
    Poor = 2,
    Average = 3,
    Good = 4,
    Perfect = 5,
}

/// <summary>The movement mode a speed is measured in (<see cref="CharacterStats.SpeedFeetFor"/>; design choice DC6).</summary>
public enum MovementMode
{
    Land,
    Fly,
}

/// <summary>
/// Flight as a movement mode (batch 16 step 2, docs/designs/mm_specials_batch16.md: rule R10, delegated RAW reading DR7,
/// design choice DC6; GRID-027). One actor-agnostic rule that the PC UI and the AI both reach through the movement code
/// (docs/systems/PC_NPC_PARITY.md). The name <c>FlightRules</c> is taken by the fear-flight file.
/// <list type="bullet">
/// <item>A fly speed and its maneuverability are data: <see cref="CharacterStats.FlySpeedFeet"/> and
/// <see cref="CharacterStats.FlyManeuverability"/>, set from the MM entry (<see cref="NPCDefinition.FlySpeedFeet"/>), a
/// wild shape or Alter Self form (flight with wings, at most 120 ft, PHB p.197, p.263), and kept in
/// <see cref="CharacterStats.BaseSpeed"/>'s place as the land speed (0 for a creature that has none).</item>
/// <item>A creature with a fly speed can fly while it carries no more than a light load (MM p.312) and is neither prone
/// nor helpless (a prone creature lies on the ground; a helpless one cannot fly; DR13 at step 6 decides who falls).</item>
/// <item>Delegated RAW reading 2026-12-02 (DR7, recorded in RULES_COVERAGE 4.1): every creature is at elevation 0 until
/// step 3; a creature that can fly flies low there, so difficult terrain and the ground effects do not hamper it (PHB
/// p.148), while a Web, Solid Fog and walls still do. Of a creature's land and fly speeds it moves in the faster one, with
/// flight on a tie (the books leave the choice of mode to the creature; landing by choice and the climb, dive and stall
/// rules come at step 7), so a janni, whose fly speed is lower than its land speed, walks.</item>
/// <item>Flying changes no speed rule but its own: <see cref="CharacterStats.SpeedFeetFor"/> gives each mode's speed,
/// and <see cref="CharacterStats.EffectiveSpeedFeet"/> (and so every movement, charge, withdraw and run budget) reads the
/// mode <see cref="CurrentMode"/> names.</item>
/// </list>
/// </summary>
public static class AerialMovementRules
{
    /// <summary>The largest fly speed a polymorph-type form gives (PHB p.197 Alter Self, p.263 Polymorph: flight with wings, at most 120 ft).</summary>
    public const int MaxFormFlySpeedFeet = 120;

    /// <summary>A fly spell's fly speed in feet (PHB p.232).</summary>
    public const int FlySpellFeet = 60;

    /// <summary>A fly spell's fly speed in medium or heavy armor or under a medium or heavy load (PHB p.232).</summary>
    public const int FlySpellEncumberedFeet = 40;

    /// <summary>
    /// True when <paramref name="stats"/> has a fly speed (MM p.312): its own (<see cref="CharacterStats.FlySpeedFeet"/>)
    /// or a fly spell's (<see cref="CharacterStats.FlySpellActive"/>, PHB p.232; batch 16 step 6).
    /// </summary>
    public static bool HasFlySpeed(CharacterStats stats) => stats != null && (stats.FlySpeedFeet > 0 || stats.FlySpellActive);

    /// <summary>
    /// The fly spell's speed on <paramref name="stats"/> before Haste and the condition multipliers (PHB p.232): 60 ft., or
    /// 40 ft. when it wears medium or heavy armor or carries a medium or heavy load (the spell states its own speeds, so the
    /// armor table and a dwarf's unhampered land speed do not apply to it); 0 without the spell or when overloaded (it
    /// cannot carry aloft more than its maximum load).
    /// </summary>
    public static int FlySpellSpeedFeet(CharacterStats stats)
    {
        if (stats == null || !stats.FlySpellActive || stats.CurrentEncumbrance == EncumbranceLevel.Overloaded)
            return 0;
        bool encumbered = stats.ArmorReducesSpeed
                          || stats.CurrentEncumbrance == EncumbranceLevel.Medium
                          || stats.CurrentEncumbrance == EncumbranceLevel.Heavy;
        return encumbered ? FlySpellEncumberedFeet : FlySpellFeet;
    }

    /// <summary>
    /// The creature's own flight's usable speed on <paramref name="stats"/> before the condition multipliers: its
    /// <see cref="CharacterStats.FlySpeedFeet"/> under no more than a light load (MM p.312; 0 otherwise), plus Haste's
    /// enhancement (at most the speed again, PHB p.239), then the medium or heavy armor reduction (PHB p.123; not for a
    /// creature whose speed armor does not reduce). The one figure that both the fly speed
    /// (<see cref="CharacterStats.ModeSpeedBeforeMultipliersFeet"/>) and the flight choice (<see cref="FliesByFlySpell"/>)
    /// compare (batch 16 step 6 review).
    /// </summary>
    public static int OwnFlySpeedUsableFeet(CharacterStats stats)
    {
        if (stats == null || stats.FlySpeedFeet <= 0 || stats.CurrentEncumbrance != EncumbranceLevel.Light)
            return 0;
        int flyFeet = stats.FlySpeedFeet + Mathf.Clamp(stats.AllModesSpeedEnhancementFeet, 0, stats.FlySpeedFeet);
        return stats.ArmorReducesSpeed && !stats.SpeedNotReducedByArmor ? CharacterStats.ReducedSpeedFeet(flyFeet) : flyFeet;
    }

    /// <summary>
    /// The fly spell's usable speed on <paramref name="stats"/> before the condition multipliers: <see cref="FlySpellSpeedFeet"/>
    /// plus Haste's enhancement (at most the speed again, PHB p.239); 0 without the spell.
    /// </summary>
    public static int FlySpellUsableFeet(CharacterStats stats)
    {
        int spellFeet = FlySpellSpeedFeet(stats);
        if (spellFeet <= 0)
            return 0;
        return spellFeet + Mathf.Clamp(stats.AllModesSpeedEnhancementFeet, 0, spellFeet);
    }

    /// <summary>
    /// Whether <paramref name="stats"/> flies by its fly spell rather than by its own flight: the spell's usable speed is the
    /// faster, or on a tie its good maneuverability is the better (a tie with an own good or better flight keeps the own
    /// flight, which has no limit on running). Delegated RAW reading 2026-12-02 (batch 16 step 6): two fly speeds are two
    /// ways of flying, and the creature flies in the better one. Both speeds are <see cref="OwnFlySpeedUsableFeet"/> and
    /// <see cref="FlySpellUsableFeet"/>, as <see cref="CharacterStats.ModeSpeedBeforeMultipliersFeet"/> compares them.
    /// </summary>
    public static bool FliesByFlySpell(CharacterStats stats)
    {
        int spellFeet = FlySpellUsableFeet(stats);
        if (spellFeet <= 0)
            return false;
        int ownFeet = OwnFlySpeedUsableFeet(stats);
        if (ownFeet != spellFeet)
            return spellFeet > ownFeet;
        return stats.FlyManeuverability < FlyManeuverability.Good;
    }

    /// <summary>
    /// The maneuverability <paramref name="stats"/> flies with now (DMG p.20 Table 2-1): the fly spell's good (PHB p.232)
    /// when it flies by the spell (<see cref="FliesByFlySpell"/>), else its own flight's
    /// (<see cref="CharacterStats.FlyManeuverability"/>); <see cref="FlyManeuverability.None"/> when it has no fly speed.
    /// </summary>
    public static FlyManeuverability EffectiveManeuverability(CharacterStats stats)
    {
        if (stats == null)
            return FlyManeuverability.None;
        if (FliesByFlySpell(stats))
            return FlyManeuverability.Good;
        return stats.FlySpeedFeet > 0 ? stats.FlyManeuverability : FlyManeuverability.None;
    }

    /// <summary>
    /// Whether <paramref name="creature"/> may run in the mode it moves in now: the subject of a fly spell can charge but
    /// not run (PHB p.232), so a creature flying by the spell (<see cref="FliesByFlySpell"/>) cannot; one that walks, or
    /// flies by its own faster flight, can (the other limits on running are MovementService's).
    /// </summary>
    public static bool CanRunInCurrentMode(CharacterController creature)
        => creature == null || creature.Stats == null || !IsFlying(creature) || !FliesByFlySpell(creature.Stats);

    /// <summary>True when <paramref name="creature"/> has a fly speed.</summary>
    public static bool HasFlySpeed(CharacterController creature) => creature != null && HasFlySpeed(creature.Stats);

    /// <summary>
    /// Whether <paramref name="stats"/> is able to fly now: it has a fly speed, carries no more than a light load (MM p.312;
    /// a fly spell's flight carries up to the maximum load, PHB p.232), and is neither prone nor helpless (nor unconscious
    /// or dead). A creature aloft that cannot fly falls (FallingRules.ShouldFall, DR13).
    /// </summary>
    public static bool CanFly(CharacterStats stats)
    {
        if (!HasFlySpeed(stats))
            return false;
        // Its own flight holds up to a light load (MM p.312); a fly spell carries up to the maximum load (PHB p.232).
        bool ownFlight = stats.FlySpeedFeet > 0 && stats.CurrentEncumbrance == EncumbranceLevel.Light;
        if (!ownFlight && FlySpellSpeedFeet(stats) <= 0)
            return false;
        if (stats.IsDead)
            return false;
        for (int i = 0; stats.ActiveConditions != null && i < stats.ActiveConditions.Count; i++)
        {
            StatusEffect active = stats.ActiveConditions[i];
            if (active == null)
                continue;
            CombatConditionType type = ConditionRules.Normalize(active.Type);
            if (type == CombatConditionType.Prone || ConditionRules.IsHelplessLike(type))
                return false;
        }
        CharacterController owner = stats.OwnerCharacter;
        if (owner != null && owner.IsUnconscious)
            return false;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="stats"/> is flying: it can fly (<see cref="CanFly"/>) and either it is above the ground
    /// (its owner's <see cref="CharacterController.ElevationFeet"/> is above 0: a creature aloft that can fly is flying,
    /// DMG p.20, MM p.311-312; one aloft that cannot fly is falling, DR13) or, at the ground, its fly speed is at least its
    /// land speed (DR7: on the ground it moves in its faster mode, flight on a tie; at elevation 0 a flier flies low;
    /// amended 2026-12-02 by batch 16 step 3 so that the faster-mode choice applies at elevation 0 only). The speeds
    /// compared are the modes' own, before the condition, Slow and Solid Fog multipliers
    /// (<see cref="CharacterStats.ModeSpeedBeforeConditionsFeet"/>), so a dazed, pinned or slowed creature keeps its mode.
    /// </summary>
    public static bool IsFlying(CharacterStats stats)
    {
        if (!CanFly(stats))
            return false;
        CharacterController owner = stats.OwnerCharacter;
        if (owner != null && owner.ElevationFeet > 0)
            return true;
        int fly = stats.ModeSpeedBeforeConditionsFeet(MovementMode.Fly);
        return fly > 0 && fly >= stats.ModeSpeedBeforeConditionsFeet(MovementMode.Land);
    }

    /// <summary>Whether <paramref name="creature"/> is flying (<see cref="IsFlying(CharacterStats)"/>).</summary>
    public static bool IsFlying(CharacterController creature) => creature != null && IsFlying(creature.Stats);

    /// <summary>The mode <paramref name="stats"/> moves in now: <see cref="MovementMode.Fly"/> while it is flying, else land.</summary>
    public static MovementMode CurrentMode(CharacterStats stats) => IsFlying(stats) ? MovementMode.Fly : MovementMode.Land;

    /// <summary>
    /// The fly speed a polymorph-type form grants (PHB p.197, p.263): the form's, at most <see cref="MaxFormFlySpeedFeet"/>,
    /// and only flight with wings (0 for a form whose flight is not winged, <see cref="NPCDefinition.FliesWithoutWings"/>).
    /// </summary>
    public static int FormFlySpeedFeet(NPCDefinition form)
        => form == null || form.FliesWithoutWings ? 0 : Mathf.Clamp(form.FlySpeedFeet, 0, MaxFormFlySpeedFeet);

    /// <summary>"fly 60 ft. (perfect)", or "" with no fly speed: the MM's notation, for logs and panels.</summary>
    public static string Describe(int flySpeedFeet, FlyManeuverability maneuverability)
        => flySpeedFeet <= 0 ? string.Empty : "fly " + flySpeedFeet + " ft. (" + maneuverability.ToString().ToLowerInvariant() + ")";
}
