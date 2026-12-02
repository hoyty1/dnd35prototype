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

    /// <summary>True when <paramref name="stats"/> has a fly speed (MM p.312).</summary>
    public static bool HasFlySpeed(CharacterStats stats) => stats != null && stats.FlySpeedFeet > 0;

    /// <summary>True when <paramref name="creature"/> has a fly speed.</summary>
    public static bool HasFlySpeed(CharacterController creature) => creature != null && HasFlySpeed(creature.Stats);

    /// <summary>
    /// Whether <paramref name="stats"/> is able to fly now: it has a fly speed, carries no more than a light load (MM p.312),
    /// and is neither prone nor helpless (nor unconscious or dead).
    /// </summary>
    public static bool CanFly(CharacterStats stats)
    {
        if (!HasFlySpeed(stats))
            return false;
        if (stats.CurrentEncumbrance != EncumbranceLevel.Light)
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
