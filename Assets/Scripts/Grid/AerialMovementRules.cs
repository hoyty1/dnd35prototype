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
/// A creature's flight state between its moves (batch 16 step 7, DMG p.20; <see cref="CharacterController.AerialFlight"/>).
/// Cleared for a new creature in a reused slot and at the encounter reset (CRE-046).
/// </summary>
public sealed class AerialFlightState
{
    /// <summary>
    /// The flier landed: an average or worse flier that missed its minimum forward speed at elevation 0 (DMG p.20). It is
    /// not flying (<see cref="AerialMovementRules.IsFlying(CharacterController)"/>) until its next fly move takes it off.
    /// </summary>
    public bool Landed;
    /// <summary>The horizontal squares flown this turn (PHB p.147's 5-10-5 count), for the minimum forward speed.</summary>
    public int ForwardSquaresThisTurn;
    /// <summary>The diagonal count of <see cref="ForwardSquaresThisTurn"/> (the 5-10-5 alternation).</summary>
    public int ForwardDiagonalsThisTurn;
    /// <summary>The level flight in feet still owed after a dive before a climb (DMG p.20 "between down and up").</summary>
    public int LevelFeetOwedBeforeClimb;
    /// <summary>
    /// This turn is spent recovering from a stall (FallingRules.AtTurnStart, DMG p.20): the minimum forward speed does not
    /// apply to it (delegated RAW reading 2026-12-02: the recovery takes the whole turn, so the flier is held to its minimum
    /// forward speed again from its next turn; otherwise no stalled flier could ever recover).
    /// </summary>
    public bool RecoveringThisTurn;
    /// <summary>
    /// The movement in squares the flier's last move this turn left unspent (batch 16 step 7 review; set by the shared move
    /// executor, GameManager.ExecuteMoveAction, after the walk; any later flight step this turn, a charge, a 5-foot step or a
    /// maneuver's follow, clears it). An average or worse flier aloft that missed its minimum forward speed lands at the end
    /// of its movement when a dive to the ground in its square fits this (FallingRules.LandsAtTurnEnd, DMG p.20 "must land
    /// at the end of its movement"; delegated RAW reading 2026-12-02); otherwise it is too high to land and stalls.
    /// </summary>
    public int UnspentMoveSquares;

    /// <summary>A new turn: no forward flight yet (FallingRules.AtTurnStart).</summary>
    public void ResetTurn()
    {
        ForwardSquaresThisTurn = 0;
        ForwardDiagonalsThisTurn = 0;
        RecoveringThisTurn = false;
        UnspentMoveSquares = 0;
    }

    public void Clear()
    {
        Landed = false;
        LevelFeetOwedBeforeClimb = 0;
        ResetTurn();
    }
}

/// <summary>
/// The heights and the cost of one move (<see cref="AerialMovementRules.PlanFlight"/>, batch 16 step 7): a 2D route with a
/// height at each of its squares (DC9). Index-parallel lists: the elevation in feet of the bottom of the mover's space on
/// arriving at each square, the route's horizontal 5-10-5 cost up to it, and the move's cost up to it (the walk's budget).
/// </summary>
public sealed class FlightPlan
{
    public bool Ok;
    public string Refusal;
    public int StartFeet;
    public int EndFeet;
    public int HorizontalSquares;
    public int ClimbSquares;
    public int DiveSquares;
    public int CostSquares;
    public readonly System.Collections.Generic.List<int> ElevationsFeet = new System.Collections.Generic.List<int>();
    public readonly System.Collections.Generic.List<int> HorizontalCumulative = new System.Collections.Generic.List<int>();
    public readonly System.Collections.Generic.List<int> CumulativeCostSquares = new System.Collections.Generic.List<int>();

    /// <summary>True when the move changes height.</summary>
    public bool ChangesHeight => EndFeet != StartFeet;

    public FlightPlan Refuse(string reason)
    {
        Ok = false;
        Refusal = reason;
        return this;
    }

    /// <summary>"climb 15 ft. (costs 30 ft.), 25 of 50 ft." style text for the PC's preview (DC9).</summary>
    public string Describe(int budgetSquares)
    {
        string vertical = ClimbSquares > 0 ? "climb " + ClimbSquares * 5 + " ft. to " + EndFeet + " ft."
            : DiveSquares > 0 ? "dive " + DiveSquares * 5 + " ft. to " + EndFeet + " ft."
            : "level at " + EndFeet + " ft.";
        return vertical + ", " + CostSquares * 5 + " of " + Mathf.Max(0, budgetSquares) * 5 + " ft.";
    }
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
    /// Whether <paramref name="stats"/> moves by flying: it can fly (<see cref="CanFly"/>) and either it is above the ground
    /// (its owner's <see cref="CharacterController.ElevationFeet"/> is above 0: a creature aloft that can fly is flying,
    /// DMG p.20, MM p.311-312; one aloft that cannot fly is falling, DR13) or, at the ground, its fly speed is at least its
    /// land speed (DR7: on the ground it moves in its faster mode, flight on a tie; amended 2026-12-02 by batch 16 step 3 so
    /// that the faster-mode choice applies at elevation 0 only). The speeds compared are the modes' own, before the
    /// condition, Slow and Solid Fog multipliers (<see cref="CharacterStats.ModeSpeedBeforeConditionsFeet"/>), so a dazed,
    /// pinned or slowed creature keeps its mode. A flier that has landed (<see cref="AerialFlightState.Landed"/>) still
    /// moves by flying: taking off is part of a fly move (batch 16 step 7, DMG p.20), so its speed, its path costs and the
    /// ground zones' movement effects are those of a flier (<see cref="CurrentMode"/>, MovementTerrain).
    /// </summary>
    public static bool MovesByFlying(CharacterStats stats)
    {
        if (!CanFly(stats))
            return false;
        CharacterController owner = stats.OwnerCharacter;
        if (owner != null && owner.ElevationFeet > 0)
            return true;
        int fly = stats.ModeSpeedBeforeConditionsFeet(MovementMode.Fly);
        return fly > 0 && fly >= stats.ModeSpeedBeforeConditionsFeet(MovementMode.Land);
    }

    /// <summary>Whether <paramref name="creature"/> moves by flying (<see cref="MovesByFlying(CharacterStats)"/>).</summary>
    public static bool MovesByFlying(CharacterController creature) => creature != null && MovesByFlying(creature.Stats);

    /// <summary>
    /// Whether <paramref name="stats"/> is flying now: it moves by flying (<see cref="MovesByFlying(CharacterStats)"/>)
    /// and has not landed (batch 16 step 7: an average or worse flier that missed its minimum forward speed on the ground
    /// lands, DMG p.20, <see cref="AerialFlightState.Landed"/>, until its next fly move). At elevation 0 a flier flies low
    /// (DR7). The standing questions read this: the surface effects (DR12, AreaVolume.StandsOnGround), Gust of Wind, the
    /// stability bonus and the token's flight marker.
    /// </summary>
    public static bool IsFlying(CharacterStats stats)
    {
        if (!MovesByFlying(stats))
            return false;
        CharacterController owner = stats.OwnerCharacter;
        return owner == null || owner.ElevationFeet > 0 || !owner.AerialFlight.Landed;
    }

    /// <summary>Whether <paramref name="creature"/> is flying (<see cref="IsFlying(CharacterStats)"/>).</summary>
    public static bool IsFlying(CharacterController creature) => creature != null && IsFlying(creature.Stats);

    /// <summary>
    /// The mode <paramref name="stats"/> moves in now: <see cref="MovementMode.Fly"/> while it moves by flying (a landed
    /// flier takes off as part of its move, <see cref="MovesByFlying(CharacterStats)"/>), else land.
    /// </summary>
    public static MovementMode CurrentMode(CharacterStats stats) => MovesByFlying(stats) ? MovementMode.Fly : MovementMode.Land;

    /// <summary>
    /// <paramref name="creature"/> starts a fly move (batch 16 step 7, DMG p.20: taking off is part of a fly move): a flier
    /// that had landed (<see cref="AerialFlightState.Landed"/>) and moves by flying is flying again before its route is
    /// found, so the ground zones and difficult terrain no longer hamper it (PHB p.148). Returns true when it took off (the
    /// caller puts it back with <see cref="Reland"/> if the move is refused before its first step). The move executor, the
    /// charge and the 5-foot step call it; a landed flier's preview and the AI's plans see it on the ground (conservative).
    /// </summary>
    public static bool TakeOff(CharacterController creature)
    {
        if (creature == null || creature.Stats == null || !creature.AerialFlight.Landed || !MovesByFlying(creature))
            return false;
        creature.AerialFlight.Landed = false;
        if (creature.View != null)
            creature.View.RefreshElevationBadge();
        return true;
    }

    /// <summary>Undoes <see cref="TakeOff"/> for a move refused before its first step (nothing was spent, D3).</summary>
    public static void Reland(CharacterController creature, bool tookOff)
    {
        if (!tookOff || creature == null || creature.ElevationFeet != 0)
            return;
        creature.AerialFlight.Landed = true;
        if (creature.View != null)
            creature.View.RefreshElevationBadge();
    }

    // ── DMG p.20 Table 2-1 (batch 16 step 7, R12; re-read column by column 2026-12-02) ──

    /// <summary>"Any" angle or turn in <see cref="ManeuverabilityRow"/>.</summary>
    public const int AnyDegrees = 360;

    /// <summary>
    /// One column of DMG p.20 Table 2-1 (Maneuverability), as data. Angles in degrees (<see cref="AnyDegrees"/>: any);
    /// distances in feet. Re-read from the PDF on 2026-12-02 (batch 16 step 7): the plan's two-column extraction was
    /// garbled, the raw extraction gives each row in order.
    /// </summary>
    public readonly struct ManeuverabilityRow
    {
        /// <summary>Minimum forward speed: half the fly speed (average, poor, clumsy), none (perfect, good).</summary>
        public readonly bool HasMinimumForwardSpeed;
        /// <summary>Hover: perfect and good only.</summary>
        public readonly bool CanHover;
        /// <summary>Move backward: perfect and good only.</summary>
        public readonly bool CanMoveBackward;
        /// <summary>Reverse: the feet of speed it costs to start flying backward (perfect 0, "free"; good 5); -1: no.</summary>
        public readonly int ReverseCostFeet;
        /// <summary>Turn: degrees per <see cref="TurnPerFeet"/> feet covered (perfect any; good 90/5 ft.; average and poor
        /// 45/5 ft.; clumsy 45/10 ft.).</summary>
        public readonly int TurnDegrees;
        public readonly int TurnPerFeet;
        /// <summary>Turn in place: degrees for <see cref="TurnInPlaceCostFeet"/> feet of speed (perfect any, free; good
        /// +90/-5 ft.; average +45/-5 ft.); 0: no (poor, clumsy).</summary>
        public readonly int TurnInPlaceDegrees;
        public readonly int TurnInPlaceCostFeet;
        /// <summary>Maximum turn in one space (perfect and good any; average 90; poor and clumsy 45).</summary>
        public readonly int MaxTurnDegrees;
        /// <summary>Up angle (perfect and good any; average 60; poor and clumsy 45).</summary>
        public readonly int UpAngleDegrees;
        /// <summary>Up speed: full for a perfect flier, half for every other.</summary>
        public readonly bool UpSpeedHalf;
        /// <summary>Down angle (perfect, good and average any; poor and clumsy 45).</summary>
        public readonly int DownAngleDegrees;
        /// <summary>Down speed: double for every maneuverability.</summary>
        public readonly bool DownSpeedDouble;
        /// <summary>Between down and up: the level flight in feet after a descent before a climb (perfect and good 0,
        /// average 5, poor 10, clumsy 20).</summary>
        public readonly int BetweenDownAndUpFeet;

        public ManeuverabilityRow(bool minimumForward, bool hover, bool backward, int reverseCostFeet, int turnDegrees, int turnPerFeet,
            int turnInPlaceDegrees, int turnInPlaceCostFeet, int maxTurnDegrees, int upAngle, bool upHalf, int downAngle, bool downDouble, int betweenDownAndUpFeet)
        {
            HasMinimumForwardSpeed = minimumForward;
            CanHover = hover;
            CanMoveBackward = backward;
            ReverseCostFeet = reverseCostFeet;
            TurnDegrees = turnDegrees;
            TurnPerFeet = turnPerFeet;
            TurnInPlaceDegrees = turnInPlaceDegrees;
            TurnInPlaceCostFeet = turnInPlaceCostFeet;
            MaxTurnDegrees = maxTurnDegrees;
            UpAngleDegrees = upAngle;
            UpSpeedHalf = upHalf;
            DownAngleDegrees = downAngle;
            DownSpeedDouble = downDouble;
            BetweenDownAndUpFeet = betweenDownAndUpFeet;
        }
    }

    /// <summary>
    /// DMG p.20 Table 2-1's column for <paramref name="m"/> (batch 16 step 7). <see cref="FlyManeuverability.None"/> gets
    /// the clumsy column (no creature without a fly speed flies).
    /// </summary>
    public static ManeuverabilityRow Table21(FlyManeuverability m)
    {
        switch (m)
        {
            case FlyManeuverability.Perfect:
                return new ManeuverabilityRow(false, true, true, 0, AnyDegrees, 0, AnyDegrees, 0, AnyDegrees, AnyDegrees, false, AnyDegrees, true, 0);
            case FlyManeuverability.Good:
                return new ManeuverabilityRow(false, true, true, 5, 90, 5, 90, 5, AnyDegrees, AnyDegrees, true, AnyDegrees, true, 0);
            case FlyManeuverability.Average:
                return new ManeuverabilityRow(true, false, false, -1, 45, 5, 45, 5, 90, 60, true, AnyDegrees, true, 5);
            case FlyManeuverability.Poor:
                return new ManeuverabilityRow(true, false, false, -1, 45, 5, 0, 0, 45, 45, true, 45, true, 10);
            default:
                return new ManeuverabilityRow(true, false, false, -1, 45, 10, 0, 0, 45, 45, true, 45, true, 20);
        }
    }

    /// <summary>Whether a flier of <paramref name="m"/> can hover (DMG p.20 Table 2-1: perfect and good).</summary>
    public static bool CanHover(FlyManeuverability m) => Table21(m).CanHover;

    /// <summary>
    /// The minimum forward speed in feet of <paramref name="stats"/> while it flies (DMG p.20 Table 2-1): half its fly speed
    /// for an average, poor or clumsy flier; 0 for a perfect or good one, which hovers, or a creature that does not fly. The
    /// fly speed is the flight's own, before the condition and Slow multipliers
    /// (<see cref="CharacterStats.ModeSpeedBeforeConditionsFeet"/>; delegated RAW reading 2026-12-02, batch 16 step 7
    /// review): the table's "half" is of the creature's fly speed, and a condition that slows or stops it (dazed, stunned,
    /// fascinated, pinned, slowed) makes the minimum harder to keep, never lifts it, so such a flier cannot hover.
    /// </summary>
    public static float MinimumForwardFeet(CharacterStats stats)
    {
        if (stats == null || !MovesByFlying(stats))
            return 0f;
        if (!Table21(EffectiveManeuverability(stats)).HasMinimumForwardSpeed)
            return 0f;
        return stats.ModeSpeedBeforeConditionsFeet(MovementMode.Fly) * 0.5f;
    }

    /// <summary>
    /// Whether <paramref name="creature"/>, flying at the end of its turn, has missed its minimum forward speed (DMG p.20):
    /// it is an average or worse flier and flew less than half its fly speed horizontally this turn
    /// (<see cref="AerialFlightState.ForwardSquaresThisTurn"/>). Pure.
    /// </summary>
    public static bool MissesMinimumForwardSpeed(CharacterController creature)
    {
        if (creature == null || creature.Stats == null || !IsFlying(creature) || creature.AerialFlight.RecoveringThisTurn)
            return false;
        float minimum = MinimumForwardFeet(creature.Stats);
        if (minimum <= 0f)
            return false;
        return creature.AerialFlight.ForwardSquaresThisTurn * VerticalGeometry.FeetPerSquare < minimum - 1e-3f;
    }

    /// <summary>
    /// The highest elevation in feet <paramref name="creature"/>'s space may have under the battle map's ceiling
    /// (SquareGrid.CeilingFeet, Q4's 20 ft. by default): the ceiling less the height of its space, in 5-ft steps, never below 0.
    /// </summary>
    public static int MaxElevationFeet(CharacterController creature)
    {
        GameManager gm = GameManager.Instance;
        int ceiling = gm != null && gm.Grid != null ? gm.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
        int top = Mathf.FloorToInt(ceiling - VerticalGeometry.HeightFeet(creature) + 1e-3f);
        return Mathf.Max(0, VerticalGeometry.NormalizeElevationFeet(top));
    }

    /// <summary>
    /// The climb in squares a flier of <paramref name="row"/> may have made after <paramref name="forwardSquares"/> squares of
    /// forward flight (DMG p.20 Table 2-1's up angle): any for an up angle of "any"; at 60 degrees the forward distance
    /// times tan 60 rounded down; at 45 degrees one square per square. Delegated RAW reading (batch 16 step 7): the angle
    /// limits the climb along the move's horizontal count (PHB p.147's 5-10-5 squares), checked at every square of it.
    /// </summary>
    public static int MaxClimbSquaresAfter(ManeuverabilityRow row, int forwardSquares)
    {
        if (row.UpAngleDegrees >= 90)
            return int.MaxValue / 4;
        if (forwardSquares <= 0)
            return 0;
        return Mathf.FloorToInt(forwardSquares * Mathf.Tan(row.UpAngleDegrees * Mathf.Deg2Rad) + 1e-4f);
    }

    /// <summary>The dive in squares a flier of <paramref name="row"/> may make over <paramref name="forwardSquares"/> squares of forward flight (the down angle, as <see cref="MaxClimbSquaresAfter"/>).</summary>
    public static int MaxDiveSquaresOver(ManeuverabilityRow row, int forwardSquares)
    {
        if (row.DownAngleDegrees >= 90)
            return int.MaxValue / 4;
        if (forwardSquares <= 0)
            return 0;
        return Mathf.FloorToInt(forwardSquares * Mathf.Tan(row.DownAngleDegrees * Mathf.Deg2Rad) + 1e-4f);
    }

    /// <summary>
    /// The cost in squares of a flight with <paramref name="horizontalSquares"/> of horizontal cost (the route's 5-10-5 count)
    /// that climbs <paramref name="climbSquares"/> or dives <paramref name="diveSquares"/> squares, for a flier of
    /// <paramref name="row"/> (delegated RAW reading, batch 16 step 7, DMG p.20 Table 2-1's up and down speeds with DR10's
    /// count): the vertical leg counts double for a climb (half up speed; a perfect flier's full speed counts it once) and
    /// half for a dive (double down speed), and the two legs combine as DR10 combines a horizontal and a vertical distance
    /// (the larger plus half the smaller), counted in half squares and rounded UP (unlike DR10's distance count, which rounds
    /// down: a climb at half speed is never cheaper than the climb alone, so no half square of movement is free). A level
    /// flight costs its horizontal count; a 45-degree climb of one square costs 3 squares (15 ft.: 5 ft. forward plus 10 ft.
    /// for 5 ft. up at half speed), a straight climb of 5 ft. 10 ft., a straight dive of 10 ft. 5 ft.
    /// </summary>
    public static int FlightCostSquares(ManeuverabilityRow row, int horizontalSquares, int climbSquares, int diveSquares)
    {
        int h2 = Mathf.Max(0, horizontalSquares) * 2;
        int v2 = Mathf.Max(0, climbSquares) * (row.UpSpeedHalf ? 4 : 2) + Mathf.Max(0, diveSquares) * (row.DownSpeedDouble ? 1 : 2);
        int combined = Mathf.Max(h2, v2) + Mathf.Min(h2, v2) / 2;
        return (combined + 1) / 2;
    }

    /// <summary>
    /// The cost of a flight through fog, counted as it goes (batch 17 step 4b): the forward squares and the climb or dive as
    /// <see cref="FlightCostSquares"/> counts them, each at the price of the air entered (<see cref="MoveCost"/>), and Solid
    /// Fog's squares apart, where every 5 ft. forward, up or down takes a whole move (PHB p.281). In sixths of a square.
    /// </summary>
    private struct FlightCount
    {
        private MoveCount _forward;
        private int _vertical;
        private int _solid;

        public void Add(CharacterController mover, ManeuverabilityRow row, Vector2Int from, Vector2Int to, int climbSquares, int diveSquares, int feet)
        {
            SquareCost cost = from == to ? MoveCost.OfAir(mover, to, feet) : MoveCost.Into(mover, to, feet);
            if (cost.Flat)
            {
                _solid += 2 * cost.Thirds * Mathf.Max(1, climbSquares + diveSquares);
                return;
            }
            if (from != to)
                _forward.Add(from, to, cost);
            int halves = climbSquares * (row.UpSpeedHalf ? 4 : 2) + diveSquares * (row.DownSpeedDouble ? 1 : 2);
            _vertical += halves * MoveCost.OfAir(mover, to, feet).Thirds;
        }

        public int Squares
        {
            get
            {
                // The larger plus half the smaller, that half cut to half squares as in FlightCostSquares.
                int forward = 2 * _forward.Thirds;
                return (Mathf.Max(forward, _vertical) + Mathf.Min(forward, _vertical) / 6 * 3 + _solid + 5) / 6;
            }
        }
    }

    /// <summary>
    /// The cost in squares of a climb or dive of <paramref name="mover"/> in place at <paramref name="square"/>
    /// (<see cref="FlightCostSquares"/>), with the fog and the dark of each 5 ft. it enters.
    /// </summary>
    public static int VerticalCostSquares(CharacterController mover, ManeuverabilityRow row, Vector2Int square, int startFeet, int endFeet)
    {
        int squares = Mathf.Abs(endFeet - startFeet) / VerticalGeometry.FeetPerSquare;
        bool climb = endFeet > startFeet;
        if (!MovementTerrain.AnyPoorVisibility())
            return FlightCostSquares(row, 0, climb ? squares : 0, climb ? 0 : squares);
        var count = new FlightCount();
        for (int i = 1; i <= squares; i++)
            count.Add(mover, row, square, square, climb ? 1 : 0, climb ? 0 : 1, startFeet + (climb ? i : -i) * VerticalGeometry.FeetPerSquare);
        return count.Squares;
    }

    /// <summary>
    /// Plans the heights of <paramref name="mover"/>'s move along <paramref name="path"/> (the 2D route from
    /// <paramref name="start"/>, not including it; empty for a straight climb or dive in place) from
    /// <paramref name="startFeet"/> to <paramref name="endFeet"/> (batch 16 step 7, R12, DC9; one rule for the PC and the
    /// AI). The heights along the route: a climb as early as the up angle and the level flight owed after a dive allow
    /// (DMG p.20 "between down and up"), a dive as late as the down angle allows, so the flier keeps its height as long as it
    /// can. The cost is <see cref="FlightCostSquares"/> at every square; fog and darkness raise it where the flier is in it, not the
    /// distance that the angles count (batch 17 step 4b, <see cref="FlightCount"/>). Refused (with <see cref="FlightPlan.Refusal"/>) when
    /// the mover cannot fly and the move leaves the ground, the end is above the ceiling or below the ground, or the angle
    /// or a level flight owed makes the height unreachable over the route. A level move (equal heights) is the route's own
    /// 5-10-5 cost (<see cref="SquareGridUtils.CalculatePathCost(CharacterController, Vector2Int, System.Collections.Generic.List{Vector2Int}, bool)"/>), unchanged.
    /// </summary>
    public static FlightPlan PlanFlight(CharacterController mover, Vector2Int start, System.Collections.Generic.IList<Vector2Int> path, int startFeet, int endFeet)
    {
        var plan = new FlightPlan { StartFeet = startFeet, EndFeet = endFeet };
        int count = path != null ? path.Count : 0;
        if (mover == null || mover.Stats == null)
            return plan.Refuse("no mover");
        if (endFeet < 0 || endFeet % VerticalGeometry.FeetPerSquare != 0)
            return plan.Refuse("heights are in 5-ft. steps above the ground");

        // Horizontal cost at each square (the route's own step cost, PHB p.147-148; a flier pays no difficult terrain).
        var routeList = new System.Collections.Generic.List<Vector2Int>(count);
        Vector2Int prev = start;
        int diagonals = 0;
        int horizontal = 0;
        for (int i = 0; i < count; i++)
        {
            Vector2Int step = path[i];
            routeList.Add(step);
            if (SquareGridUtils.IsStepBlockedByBarrier(mover, prev, step))
            {
                horizontal = SquareGridUtils.BlockedPathCost;
                plan.HorizontalCumulative.Add(horizontal);
                prev = step;
                continue;
            }
            horizontal += SquareGridUtils.StepCost(prev, step, ref diagonals, SquareGridUtils.IsDifficultTerrainForMovement(mover, step));
            plan.HorizontalCumulative.Add(horizontal);
            prev = step;
        }
        plan.HorizontalSquares = horizontal;

        bool fog = horizontal < SquareGridUtils.BlockedPathCost && MovementTerrain.AnyPoorVisibility();
        if (endFeet == startFeet)
        {
            var level = new MoveCount();
            for (int i = 0; i < count; i++)
            {
                plan.ElevationsFeet.Add(startFeet);
                if (fog)
                    level.Add(i == 0 ? start : path[i - 1], path[i], MoveCost.Into(mover, path[i], startFeet));
                plan.CumulativeCostSquares.Add(fog ? level.Squares : plan.HorizontalCumulative[i]);
            }
            plan.CostSquares = fog ? level.Squares : horizontal;
            plan.Ok = count > 0;
            if (!plan.Ok)
                plan.Refusal = "nowhere to go";
            return plan;
        }

        if (!CanFly(mover.Stats))
            return plan.Refuse(mover.Stats.CharacterName + " cannot fly");
        if (endFeet > startFeet && endFeet > MaxElevationFeet(mover))
            return plan.Refuse("above the ceiling (" + CeilingFeetNow() + " ft.)");

        ManeuverabilityRow row = Table21(EffectiveManeuverability(mover.Stats));
        bool climb = endFeet > startFeet;
        int verticalSquares = Mathf.Abs(endFeet - startFeet) / VerticalGeometry.FeetPerSquare;
        plan.ClimbSquares = climb ? verticalSquares : 0;
        plan.DiveSquares = climb ? 0 : verticalSquares;

        if (count == 0)
        {
            // A straight climb or dive in place: an up or down angle of "any" (DMG p.20 Table 2-1), with no level flight owed.
            if (climb && (row.UpAngleDegrees < 90 || mover.AerialFlight.LevelFeetOwedBeforeClimb > 0))
                return plan.Refuse("a " + EffectiveManeuverability(mover.Stats).ToString().ToLowerInvariant() + " flier cannot climb without flying forward (DMG p.20)");
            if (!climb && row.DownAngleDegrees < 90)
                return plan.Refuse("a " + EffectiveManeuverability(mover.Stats).ToString().ToLowerInvariant() + " flier cannot dive without flying forward (DMG p.20)");
            plan.CostSquares = VerticalCostSquares(mover, row, start, startFeet, endFeet);
            plan.Ok = true;
            return plan;
        }

        int owedSquares = climb ? Mathf.CeilToInt(mover.AerialFlight.LevelFeetOwedBeforeClimb / (float)VerticalGeometry.FeetPerSquare - 1e-4f) : 0;
        int sign = climb ? 1 : -1;
        var flown = new FlightCount();
        int doneBefore = 0;
        for (int i = 0; i < count; i++)
        {
            int forward = plan.HorizontalCumulative[i];
            int done;
            if (climb)
            {
                // As early as the angle allows, after the level flight owed (DMG p.20 "between down and up").
                int eligible = forward - owedSquares;
                done = eligible <= 0 ? 0 : Mathf.Min(verticalSquares, MaxClimbSquaresAfter(row, eligible));
            }
            else
            {
                // As late as the down angle allows: at each square it may still be as high as the dive left needs.
                int remainingForward = horizontal - forward;
                if (i == count - 1)
                    done = verticalSquares;
                else
                {
                    int highestSquaresAbove = MaxDiveSquaresOver(row, remainingForward);
                    done = Mathf.Min(verticalSquares, Mathf.Max(0, verticalSquares - highestSquaresAbove));
                }
            }
            plan.ElevationsFeet.Add(startFeet + sign * done * VerticalGeometry.FeetPerSquare);
            if (fog)
                flown.Add(mover, row, i == 0 ? start : path[i - 1], path[i], climb ? done - doneBefore : 0, climb ? 0 : done - doneBefore, plan.ElevationsFeet[i]);
            plan.CumulativeCostSquares.Add(fog ? flown.Squares : FlightCostSquares(row, forward, climb ? done : 0, climb ? 0 : done));
            doneBefore = done;
        }

        if (plan.ElevationsFeet[count - 1] != endFeet)
        {
            if (climb && owedSquares > 0 && horizontal <= owedSquares)
                return plan.Refuse("it must fly level " + mover.AerialFlight.LevelFeetOwedBeforeClimb + " ft. after its dive before it climbs (DMG p.20)");
            return plan.Refuse((climb ? "too steep a climb" : "too steep a dive") + " for a " + EffectiveManeuverability(mover.Stats).ToString().ToLowerInvariant()
                               + " flier over this route (DMG p.20 Table 2-1: " + (climb ? row.UpAngleDegrees : row.DownAngleDegrees) + " degrees)");
        }
        // A dive's check: it may not have left the start height faster than the down angle allows either.
        if (!climb && verticalSquares > MaxDiveSquaresOver(row, horizontal))
            return plan.Refuse("too steep a dive for a " + EffectiveManeuverability(mover.Stats).ToString().ToLowerInvariant() + " flier over this route (DMG p.20 Table 2-1)");

        plan.CostSquares = plan.CumulativeCostSquares[count - 1];
        plan.Ok = true;
        return plan;
    }

    private static int CeilingFeetNow()
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.Grid != null ? gm.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
    }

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
