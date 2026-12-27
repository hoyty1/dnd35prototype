using DND35e.Identifiers;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A creature's state on its way down (batch 16 step 6): a stall (DMG p.20) or a fly spell's slow descent (PHB p.232).
/// Kept on <see cref="CharacterController.AerialFall"/>, cleared when the creature reaches the ground
/// (<see cref="CharacterController.SetElevation"/> to 0, which <see cref="CharacterController.ResetForNewCreature"/> and the
/// encounter reset call; CRE-046).
/// </summary>
public sealed class AerialFallState
{
    /// <summary>A magical flight ended while the creature was aloft; the descent starts at the next check.</summary>
    public bool DescentPending;
    /// <summary>The creature floats down after its fly spell ended aloft (PHB p.232).</summary>
    public bool Descending;
    /// <summary>The 1d6 rounds of the descent (0 until rolled).</summary>
    public int DescentRounds;
    /// <summary>The rounds of descent spent, the first included.</summary>
    public int DescentRoundsDone;
    /// <summary>The creature stalled and has not recovered (DMG p.20).</summary>
    public bool Stalled;
    /// <summary>The feet fallen since the stall began (the falling damage when it reaches the ground).</summary>
    public int StallFeetFallen;
    /// <summary>
    /// The feet moved by Levitate since the creature's turn began (PHB p.248: as much as 20 ft. each round). Reset at the
    /// turn start (<see cref="FallingRules.AtTurnStart"/>), not by <see cref="Clear"/>, so landing does not reset it.
    /// </summary>
    public int LevitateFeetThisTurn;

    public bool Active => DescentPending || Descending || Stalled;

    public void Clear()
    {
        ClearDescent();
        Stalled = false;
        StallFeetFallen = 0;
    }

    /// <summary>Ends a fly spell's descent, pending or running (a new fly spell holds the creature up again).</summary>
    public void ClearDescent()
    {
        DescentPending = false;
        Descending = false;
        DescentRounds = 0;
        DescentRoundsDone = 0;
    }
}

/// <summary>
/// Falling, stalling and a fly spell's end (batch 16 step 6, docs/designs/mm_specials_batch16.md: rule R13, delegated RAW
/// readings DR8 and DR13; one actor-agnostic rule that the PC UI and the AI both reach, docs/systems/PC_NPC_PARITY.md).
/// <list type="bullet">
/// <item>Falling damage (DMG p.303): 1d6 per 10 ft. fallen, at most 20d6, through GameManager.DealDamage with
/// <see cref="DamagePackets.Falling"/> (not a weapon, so damage reduction does not apply; MM p.307). A fall of less than
/// 10 ft. deals no damage. A creature with a ring of feather falling (DMG p.231) or under feather fall (PHB p.229) lands
/// safely. A creature that may tumble and can act makes a DC 15 Tumble check, once per fall, that treats the fall as
/// 10 ft. shorter (PHB p.84; combat basics step 14, CMB-306; TumbleRules.SoftenFall). Delegated RAW reading 2026-12-02: a fallen creature does not land prone (DMG p.20 and p.303 name only the
/// damage, and prone comes only from a rule that names it); a tripped creature is prone because the trip made it so
/// (PHB p.158, DR8).</item>
/// <item>Who falls (<see cref="ShouldFall"/>, DR13): a creature above the ground that cannot fly
/// (AerialMovementRules.CanFly: no fly speed, more than its flight's load, prone, helpless, paralyzed, petrified,
/// asleep, unconscious or dead), unless it levitates (PHB p.248) or floats down from a fly spell (PHB p.232). PHB p.311
/// says a paralyzed winged flier falls; DR13 reads helplessness of any kind as the end of every flight.</item>
/// <item>Stalling (DMG p.20): an average or worse flier that is stunned, dazed or grappling at the end of its turn, or that
/// flew less than half its fly speed forward this turn (batch 16 step 7), has not kept its minimum forward speed
/// (<see cref="StallsAtTurnEnd"/>, DR13; perfect and good fliers hover). It lands at the end of its movement when it can
/// (<see cref="LandsAtTurnEnd"/>, AerialFlightState.Landed; it flies again with its next fly move): at elevation 0 always,
/// and above the ground when a dive to the ground in its square fits the movement its last move left unspent
/// (AerialFlightState.UnspentMoveSquares, AerialMovementRules.PlanFlight's down angle and cost, and its space fits there).
/// Otherwise it is too high to land: it falls 150 ft. that round and, if still aloft, recovers on its next turn with a DC 20
/// Reflex save or falls 300 ft. more, and so on; it takes the falling damage of the whole fall when it reaches the ground.</item>
/// <item>A creature that comes down into a square another living creature's space holds at the ground settles in the
/// nearest square where its space fits (<see cref="SettleAfterLanding"/>, GRID-033; delegated RAW reading 2026-12-02).</item>
/// <item>A fly spell that ends aloft (PHB p.232; expiry or dispel): the subject floats down 60 ft. per round for 1d6 rounds
/// (the first at once, the others at its turn starts) and falls the rest if it has not landed. The 1d6 is rolled only
/// when the first 60 ft. do not bring it down.</item>
/// <item>Levitate (PHB p.248): the subject moves up or down 20 ft. as a move action (<see cref="CanLevitateMove"/>,
/// GameManager.ActionCore_LevitateMove) and does not fall while the spell lasts.</item>
/// </list>
/// The checks run at the shared resolution points: GameManager.EvaluateCombatEnd (after every attack, spell, maneuver,
/// damage and turn boundary; <see cref="ResolveAll"/>), the turn start (<see cref="AtTurnStart"/>) and the turn end
/// (<see cref="AtTurnEnd"/>). Every creature on the ground is skipped first, so a fight on the ground is unchanged.
/// </summary>
public static class FallingRules
{
    public const int FeetPerDie = 10;
    public const int MaxDice = 20;
    public const int StallFirstFallFeet = 150;
    public const int StallLaterFallFeet = 300;
    public const int StallRecoveryDC = 20;
    public const int FlyDescentFeetPerRound = 60;
    public const int LevitateStepFeet = 20;

    public const string FallDiceContext = "Falling damage";
    public const string DescentDiceContext = "Fly descent rounds";
    public const string StallSaveDiceContext = "Stall recovery";

    private static bool _resolving;

    /// <summary>The dice of a fall of <paramref name="feet"/> (DMG p.303): one per full 10 ft., at most 20.</summary>
    public static int DiceFor(int feet) => Mathf.Clamp(Mathf.Max(0, feet) / FeetPerDie, 0, MaxDice);

    /// <summary>Whether <paramref name="c"/> is under Levitate (PHB p.248).</summary>
    public static bool IsLevitating(CharacterController c)
        => c != null && c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(SpellNames.LEVITATE);

    /// <summary>Whether a fall of <paramref name="c"/> deals no damage: a ring of feather falling (DMG p.231) or feather fall (PHB p.229).</summary>
    public static bool LandsSafely(CharacterController c)
        => c != null && c.Stats != null
           && (c.Stats.RingGrantsFeatherFall || (c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(SpellNames.FEATHER_FALL)));

    /// <summary>
    /// DR13: whether <paramref name="c"/>, above the ground, falls now. False on the ground, for a creature out of play,
    /// and for one in a stall or a fly spell's descent (their own sequences bring it down) unless it is dead. True for a
    /// dead creature and for one that cannot fly (AerialMovementRules.CanFly), unless it levitates (PHB p.248). A stunned
    /// or dazed flier can still fly here; whether it stalls is <see cref="StallsAtTurnEnd"/>. Pure: no dice, no state.
    /// </summary>
    public static bool ShouldFall(CharacterController c)
    {
        if (c == null || c.Stats == null || c.ElevationFeet <= 0 || c.IsRemovedFromPlay)
            return false;
        if (c.Stats.IsDead || c.IsDead)
            return true;
        if (IsLevitating(c))
            return false;
        AerialFallState state = c.AerialFall;
        if (state.Descending || state.DescentPending)
            return false;
        return !AerialMovementRules.CanFly(c.Stats);
    }

    /// <summary>
    /// DR13 (DMG p.20): whether <paramref name="c"/> stalls at the end of its turn: it is aloft and flying, average or worse
    /// (perfect and good fliers hover), not already stalled or descending, and either stunned, dazed or grappling, or it flew
    /// less than half its fly speed forward this turn (batch 16 step 7, AerialMovementRules.MissesMinimumForwardSpeed), so it
    /// did not keep its minimum forward speed, and it is too high above the ground to land (<see cref="LandsAtTurnEnd"/> is
    /// false). Pure.
    /// </summary>
    public static bool StallsAtTurnEnd(CharacterController c)
    {
        if (c == null || c.Stats == null || c.ElevationFeet <= 0 || c.IsRemovedFromPlay || c.IsDead)
            return false;
        if (c.AerialFall.Active || IsLevitating(c) || !AerialMovementRules.IsFlying(c))
            return false;
        FlyManeuverability m = AerialMovementRules.EffectiveManeuverability(c.Stats);
        if (m == FlyManeuverability.Perfect || m == FlyManeuverability.Good)
            return false;
        return MissedMinimum(c) && !LandsAtTurnEnd(c);
    }

    /// <summary>Whether <paramref name="c"/> did not keep its minimum forward speed this turn: stunned, dazed or grappling, or it flew too little (DMG p.20).</summary>
    private static bool MissedMinimum(CharacterController c)
        => c.HasCondition(CombatConditionType.Stunned) || c.HasCondition(CombatConditionType.Dazed) || c.IsGrappling()
           || AerialMovementRules.MissesMinimumForwardSpeed(c);

    /// <summary>
    /// DMG p.20 (batch 16 step 7): whether <paramref name="c"/> lands at the end of its turn: it is flying, an average or
    /// worse flier, and flew less than half its fly speed forward this turn (AerialMovementRules.MissesMinimumForwardSpeed;
    /// a stunned, dazed or grappling one flew none), so it must land at the end of its movement, and it can: at elevation 0
    /// (flying low, DR7) always; above the ground when it is neither stalled, descending nor levitating, can still move (no
    /// condition that prevents movement, not grappling), its down angle allows a dive in place (DMG p.20 Table 2-1: perfect,
    /// good and average; poor and clumsy fliers cannot), the dive's cost (<see cref="AerialMovementRules.VerticalCostSquares"/>,
    /// half for a dive) fits the movement its last move this turn left unspent (AerialFlightState.UnspentMoveSquares: a turn
    /// with no move, a full attack or a charge, leaves none), and its space fits on the ground there. Delegated RAW reading
    /// 2026-12-02 (batch 16 step 7 review): "too high above the ground to land" is a height its movement left cannot cover.
    /// Pure.
    /// </summary>
    public static bool LandsAtTurnEnd(CharacterController c)
    {
        if (c == null || c.Stats == null || c.ElevationFeet < 0 || c.IsRemovedFromPlay || c.IsDead)
            return false;
        if (c.AerialFlight.Landed || !AerialMovementRules.IsFlying(c))
            return false;
        if (c.ElevationFeet == 0)
            return AerialMovementRules.MissesMinimumForwardSpeed(c);
        if (c.AerialFall.Active || IsLevitating(c))
            return false;
        FlyManeuverability m = AerialMovementRules.EffectiveManeuverability(c.Stats);
        if (m == FlyManeuverability.Perfect || m == FlyManeuverability.Good)
            return false;
        if (!MissedMinimum(c) || c.Stats.MovementBlockedByCondition || c.IsGrappling())
            return false;
        AerialMovementRules.ManeuverabilityRow row = AerialMovementRules.Table21(m);
        if (row.DownAngleDegrees < 90)
            return false;
        if (AerialMovementRules.VerticalCostSquares(c, row, c.GridPosition, c.ElevationFeet, 0) > c.AerialFlight.UnspentMoveSquares)
            return false;
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm != null ? gm.Grid : null;
        return grid == null || grid.CanPlaceCreature(c.GridPosition, c.GetVisualSquaresOccupied(), c, bottomFeet: 0);
    }

    /// <summary>
    /// The feet a fly spell's subject at <paramref name="elevationFeet"/> still falls after <paramref name="rounds"/> rounds
    /// of descent at 60 ft. per round (PHB p.232): 0 when it lands in that time. Pure.
    /// </summary>
    public static int FeetLeftAfterDescent(int elevationFeet, int rounds)
        => Mathf.Max(0, elevationFeet - Mathf.Max(0, rounds) * FlyDescentFeetPerRound);

    /// <summary>
    /// Whether <paramref name="c"/> may move up or down by <paramref name="deltaFeet"/> with Levitate now (PHB p.248): it
    /// levitates, the change is a nonzero multiple of 5 ft. and with this turn's earlier levitate moves at most 20 ft.
    /// (as much as 20 ft. each round; the subject moves on its own turn, SPL-360), the new height is not below the ground and
    /// its space stays under the battle map's ceiling (SquareGrid.CeilingFeet, Q4), it goes 5 ft. at most through solid fog
    /// (PHB p.281), and it has a move action left.
    /// </summary>
    public static bool CanLevitateMove(CharacterController c, int deltaFeet, out string reason)
    {
        reason = null;
        if (c == null || c.Stats == null || c.IsDead)
        {
            reason = "no creature";
            return false;
        }
        if (!IsLevitating(c))
        {
            reason = c.Stats.CharacterName + " is not levitating";
            return false;
        }
        if (deltaFeet == 0 || deltaFeet % VerticalGeometry.FeetPerSquare != 0 || Mathf.Abs(deltaFeet) > LevitateStepFeet)
        {
            reason = "Levitate moves up or down 5 to 20 ft. in 5-ft. steps";
            return false;
        }
        if (c.AerialFall.LevitateFeetThisTurn + Mathf.Abs(deltaFeet) > LevitateStepFeet)
        {
            reason = "Levitate moves at most 20 ft. a round (" + c.AerialFall.LevitateFeetThisTurn + " ft. already)";
            return false;
        }
        int to = c.ElevationFeet + deltaFeet;
        // Solid Fog lets any movement through it progress 5 ft. at a time (PHB p.281; delegated RAW reading 2026-12-24); fog
        // that only hides slows the creature's own speed, not the spell's lift.
        if (Mathf.Abs(deltaFeet) > VerticalGeometry.FeetPerSquare && MovementTerrain.AnyFog())
        {
            for (int feet = Mathf.Min(c.ElevationFeet, to); feet <= Mathf.Max(c.ElevationFeet, to); feet += VerticalGeometry.FeetPerSquare)
            {
                if (MovementTerrain.FogAt(c, c.GridPosition, feet, out _) != FogHindrance.SolidFog)
                    continue;
                reason = "solid fog lets it move only 5 ft. at a time (PHB p.281)";
                return false;
            }
        }
        if (to < 0)
        {
            reason = "below the ground";
            return false;
        }
        GameManager gm = GameManager.Instance;
        int ceiling = gm != null && gm.Grid != null ? gm.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
        if (to + VerticalGeometry.HeightFeet(c) > ceiling + 1e-3f)
        {
            reason = "above the ceiling (" + ceiling + " ft.)";
            return false;
        }
        if (!c.Actions.HasMoveAction)
        {
            reason = "no move action left";
            return false;
        }
        // Its space may not meet another creature's at any height it passes through (PHB p.148; batch 16 step 7 review:
        // since step 7 a creature may stand under a levitating one).
        SquareGrid grid = gm != null ? gm.Grid : null;
        if (grid != null)
        {
            int stepFeet = deltaFeet > 0 ? VerticalGeometry.FeetPerSquare : -VerticalGeometry.FeetPerSquare;
            for (int h = c.ElevationFeet + stepFeet; deltaFeet > 0 ? h <= to : h >= to; h += stepFeet)
            {
                if (!grid.CanPlaceCreature(c.GridPosition, c.GetVisualSquaresOccupied(), c, bottomFeet: h))
                {
                    reason = "another creature's space is there at " + h + " ft.";
                    return false;
                }
            }
        }
        return true;
    }

    // ── Resolution (dice, damage, log) ──

    /// <summary>
    /// Every creature of <paramref name="creatures"/> above the ground whose magical flight ended starts its descent, and
    /// every one that <see cref="ShouldFall"/> falls to the ground (<see cref="Fall"/>). Called by
    /// GameManager.EvaluateCombatEnd before it decides the fight, so a fall that drops the last creature of a side ends it.
    /// Not re-entrant. Returns true when anyone fell or descended.
    /// </summary>
    public static bool ResolveAll(IReadOnlyList<CharacterController> creatures)
    {
        if (_resolving || creatures == null)
            return false;
        bool any = false;
        _resolving = true;
        try
        {
            var aloft = new List<CharacterController>();
            for (int i = 0; i < creatures.Count; i++)
                if (creatures[i] != null && creatures[i].ElevationFeet > 0)
                    aloft.Add(creatures[i]);
            for (int i = 0; i < aloft.Count; i++)
            {
                CharacterController c = aloft[i];
                if (c.AerialFall.DescentPending)
                    any |= BeginFlyDescent(c);
                if (ShouldFall(c))
                {
                    Fall(c, c.ElevationFeet, CauseOf(c));
                    any = true;
                }
            }
        }
        finally
        {
            _resolving = false;
        }
        return any;
    }

    /// <summary>
    /// The start of <paramref name="c"/>'s turn: a stalled creature spends the turn recovering (no other action) and
    /// makes a DC 20 Reflex save (DMG p.20) or falls 300 ft. more; a fly spell's descent goes on 60 ft. or, its 1d6 rounds spent, the creature falls the rest (PHB
    /// p.232). The caller's combat-end check (GameManager.BeginCombatantTurn) follows.
    /// </summary>
    public static void AtTurnStart(CharacterController c)
    {
        if (c != null)
        {
            c.AerialFall.LevitateFeetThisTurn = 0;
            c.AerialFlight.ResetTurn(); // the minimum forward speed counts this turn's flight (batch 16 step 7)
        }
        if (c == null || c.Stats == null || c.ElevationFeet <= 0 || c.IsRemovedFromPlay)
            return;
        AerialFallState state = c.AerialFall;
        if (state.Stalled)
        {
            if (!AerialMovementRules.CanFly(c.Stats) || c.IsDead)
                return; // ShouldFall takes it down at the next check.
            // DMG p.20: a stalled creature still aloft must spend its next turn recovering, whatever the save gives; that turn
            // is not held to the minimum forward speed (AerialFlightState.RecoveringThisTurn, batch 16 step 7).
            c.AerialFlight.RecoveringThisTurn = true;
            SpendTurnRecovering(c);
            SaveRoll save = SaveRollRules.Roll(c.Stats, SavingThrowType.Reflex, StallRecoveryDC, SaveContext.Effect("stall"), StallSaveDiceContext);
            if (save.Succeeded)
            {
                state.Stalled = false;
                state.StallFeetFallen = 0;
                Log(CombatLogHelper.Success("🪽", $"{PartyLog.Who(c)} recovers from the stall (Reflex {save.Total} vs DC {StallRecoveryDC})."));
                return;
            }
            Log(CombatLogHelper.Failure("🪽", $"{PartyLog.Who(c)} fails to recover from the stall (Reflex {save.Total} vs DC {StallRecoveryDC})."));
            DropStalled(c, StallLaterFallFeet);
            return;
        }
        if (state.Descending)
        {
            if (AerialMovementRules.CanFly(c.Stats) || IsLevitating(c))
            {
                state.Clear(); // a new flight holds it up again
                return;
            }
            if (state.DescentRoundsDone < state.DescentRounds)
            {
                state.DescentRoundsDone++;
                Descend(c, FlyDescentFeetPerRound);
                return;
            }
            int rest = c.ElevationFeet;
            state.Clear();
            Log(CombatLogHelper.Warning("🪶", $"{PartyLog.Who(c)}'s fly spell gives out: it falls{PartyLog.Place(c, $" the last {rest} ft")}."));
            Fall(c, rest, "fly descent ended");
        }
    }

    /// <summary>
    /// The end of <paramref name="c"/>'s turn: an average or worse flier that did not keep its minimum forward speed stalls
    /// above the ground (<see cref="StallsAtTurnEnd"/>) or lands on it (<see cref="LandsAtTurnEnd"/>; batch 16 step 7).
    /// </summary>
    public static void AtTurnEnd(CharacterController c)
    {
        if (LandsAtTurnEnd(c))
        {
            int fromFeet = c.ElevationFeet;
            if (fromFeet > 0)
            {
                // The landing dive in its own square ends its movement (delegated RAW reading 2026-12-02: like the stall's
                // fall it is the minimum forward speed's consequence, so it provokes nothing).
                c.SetElevation(0, "lands");
                Log(CombatLogHelper.Info("🪽", $"{PartyLog.Who(c)} dives{PartyLog.Place(c, $" {fromFeet} ft.")} to the ground with the movement it has left."));
            }
            c.AerialFlight.Landed = true;
            c.AerialFlight.UnspentMoveSquares = 0;
            if (ScenarioHooks.Special != null)
                SpecialTrace.Mark(SpecialTrace.ElevationChange, c, "lands (minimum forward speed)");
            Log(CombatLogHelper.Info("🪽", $"{PartyLog.Who(c)} lands: it flew {c.AerialFlight.ForwardSquaresThisTurn * VerticalGeometry.FeetPerSquare} ft., less than its minimum forward speed of {Mathf.CeilToInt(AerialMovementRules.MinimumForwardFeet(c.Stats))} ft. ({AerialMovementRules.EffectiveManeuverability(c.Stats).ToString().ToLowerInvariant()} flier, DMG p.20)."));
            if (c.View != null)
                c.View.RefreshElevationBadge();
            return;
        }
        if (!StallsAtTurnEnd(c))
            return;
        c.AerialFall.Stalled = true;
        c.AerialFall.StallFeetFallen = 0;
        Log(CombatLogHelper.Warning("🪽", $"{PartyLog.Who(c)} cannot keep its minimum forward speed and stalls ({AerialMovementRules.EffectiveManeuverability(c.Stats).ToString().ToLowerInvariant()} flier, DMG p.20)."));
        DropStalled(c, StallFirstFallFeet);
    }

    /// <summary>
    /// The fly spell on <paramref name="c"/> ended (expiry or dispel, PHB p.232): if it is aloft the descent waits for the
    /// next check (<see cref="ResolveAll"/>), so a spell recast at once (a single-copy spell removes its old effect first)
    /// starts none. Called by StatusEffectManager when the spell's tracked effect is removed.
    /// </summary>
    public static void OnFlySpellEnded(CharacterController c)
    {
        if (c == null || c.ElevationFeet <= 0)
            return;
        c.AerialFall.DescentPending = true;
    }

    /// <summary>
    /// <paramref name="c"/> falls <paramref name="feet"/> (DMG p.303): its elevation drops (to the ground for its whole
    /// height), then it takes 1d6 per 10 ft., at most 20d6, through GameManager.DealDamage with
    /// <see cref="DamagePackets.Falling"/> (no damage reduction), less 1d6 per 10 ft. of solid fog passed, unless it lands safely (feather fall) or is already dead.
    /// <paramref name="damageFeet"/> is the whole fall when it began earlier (a stall's first 150 ft.); -1: the feet fallen
    /// now. The caller runs the combat-end check. Returns the damage taken.
    /// </summary>
    public static int Fall(CharacterController c, int feet, string cause, int damageFeet = -1)
    {
        if (c == null || c.Stats == null || feet <= 0)
            return 0;
        int from = c.ElevationFeet;
        int fallen = Mathf.Min(feet, from);
        int to = from - fallen;
        // A stalled creature that can no longer fly (paralyzed, asleep, knocked out) takes the damage of the whole fall
        // since its stall began, as DropStalled counts it (DMG p.20).
        if (damageFeet < 0 && c.AerialFall.Stalled && to <= 0)
            damageFeet = c.AerialFall.StallFeetFallen + fallen;
        if (to <= 0)
            c.AerialFall.Clear();
        c.SetElevation(to, "falls");
        if (to <= 0)
            SettleAfterLanding(c);
        if (ScenarioHooks.Special != null)
            SpecialTrace.Mark(SpecialTrace.Fall, c, fallen + " ft (" + (cause ?? "falls") + ")");

        string name = c.Stats.CharacterName;
        if (c.Stats.IsDead || c.IsDead)
        {
            Log(CombatLogHelper.Info("⬇", $"{PartyLog.Who(c)}'s body falls {fallen} ft."));
            return 0;
        }
        int countedFeet = damageFeet >= 0 ? damageFeet : fallen;
        int dice = DiceFor(countedFeet);
        if (dice <= 0)
        {
            Log(CombatLogHelper.Info("⬇", $"{PartyLog.Who(c)} falls {fallen} ft. ({cause}) and takes no damage (less than 10 ft., DMG p.303)."));
            return 0;
        }
        // Solid fog slows the fall: 1d6 less for each 10 ft. of vapor passed (PHB p.281; batch 17 step 4b, SPL-470).
        int vaporFeet = SolidFogAreaEffect.FeetFallenThrough(c, from, to);
        int vaporDice = vaporFeet / 10;
        if (vaporDice > 0)
        {
            Log(CombatLogHelper.Info("🌫", $"{PartyLog.Who(c)} falls through {vaporFeet} ft. of solid fog: {vaporDice}d6 less falling damage (PHB p.281)."));
            if (dice <= vaporDice)
            {
                Log(CombatLogHelper.Info("⬇", $"{PartyLog.Who(c)} falls {fallen} ft. ({cause}) and takes no damage."));
                return 0;
            }
        }
        if (LandsSafely(c))
        {
            Log(CombatLogHelper.Info("🪶", $"{PartyLog.Who(c)} falls {fallen} ft. ({cause}) but floats down safely (feather fall)."));
            return 0;
        }
        // A DC 15 Tumble check treats the fall as 10 ft. shorter, once per fall (PHB p.84, DMG p.303; combat basics step 14,
        // CMB-306), by a trained creature that can act and that its armor or load does not slow (TumbleRules.SoftenFall).
        countedFeet = TumbleRules.SoftenFall(c, countedFeet, out string tumbleLine);
        if (tumbleLine != null)
            Log(tumbleLine);
        int diceLeft = DiceFor(countedFeet);
        dice = diceLeft - vaporDice;
        if (dice <= 0)
        {
            string why = diceLeft <= 0 ? "its tumble leaves less than 10 ft. to count, PHB p.84" : "its tumble and the solid fog leave nothing of the fall, PHB p.84, p.281";
            Log(CombatLogHelper.Info("⬇", $"{PartyLog.Who(c)} falls {fallen} ft. ({cause}) and takes no damage ({why})."));
            return 0;
        }
        int raw = DiceService.RollMultiple(dice, 6, FallDiceContext);
        DamageResolutionResult dealt = GameManager.DealDamageFrom(c, raw, DamagePackets.Falling(cause));
        int taken = dealt != null ? dealt.FinalDamage : 0;
        Log(CombatLogHelper.Damage("⬇", $"{PartyLog.Who(c)} falls {fallen} ft. ({cause}) and takes {taken} damage ({dice}d6 = {raw}, DMG p.303)."));
        return taken;
    }

    // ── helpers ──

    private static string CauseOf(CharacterController c)
    {
        if (c.Stats.IsDead || c.IsDead)
            return "dead";
        if (c.HasCondition(CombatConditionType.Prone))
            return "prone";
        if (c.HasCondition(CombatConditionType.Paralyzed))
            return "paralyzed";
        if (c.HasCondition(CombatConditionType.Petrified))
            return "petrified";
        if (c.IsUnconscious)
            return "unconscious";
        if (!AerialMovementRules.HasFlySpeed(c.Stats))
            return "cannot fly";
        if (c.AerialFall.Stalled)
            return "stalled";
        return "cannot fly";
    }

    private static bool BeginFlyDescent(CharacterController c)
    {
        AerialFallState state = c.AerialFall;
        state.DescentPending = false;
        if (c.IsDead || c.Stats.IsDead || AerialMovementRules.CanFly(c.Stats) || IsLevitating(c))
            return false;
        state.Descending = true;
        state.DescentRounds = 0;
        state.DescentRoundsDone = 1;
        Log(CombatLogHelper.Warning("🪶", $"{PartyLog.Who(c)}'s fly spell ends aloft: the magic fails slowly and it floats down (PHB p.232)."));
        Descend(c, FlyDescentFeetPerRound);
        if (c.ElevationFeet > 0 && state.Descending && state.DescentRounds == 0)
            state.DescentRounds = DiceService.D6(DescentDiceContext);
        return true;
    }

    private static void Descend(CharacterController c, int feet)
    {
        int to = Mathf.Max(0, c.ElevationFeet - feet);
        if (to <= 0)
        {
            c.AerialFall.Clear();
            c.SetElevation(0, "fly descent");
            SettleAfterLanding(c);
            Log(CombatLogHelper.Info("🪶", $"{PartyLog.Who(c)} floats to the ground and lands safely."));
            return;
        }
        c.SetElevation(to, "fly descent");
        Log(CombatLogHelper.Info("🪶", $"{PartyLog.Who(c)} floats down{PartyLog.Place(c, $" to {to} ft")}."));
    }

    /// <summary>
    /// DMG p.20: a stalled creature still aloft spends its next turn recovering from the stall, so it takes no other
    /// action that turn (no move, standard, full-round, swift or 5-ft. step), PC or NPC alike, whether the recovery save
    /// succeeds or not. Called after the per-turn reset (BeginCombatantTurn's StartNewTurn), so it holds for the turn.
    /// </summary>
    private static void SpendTurnRecovering(CharacterController c)
    {
        if (c.Actions == null)
            return;
        c.Actions.NoFurtherActions = true;
        c.Actions.NoFurtherActionsReason = "Recovering from a stall takes the whole turn (DMG p.20)";
        Log(CombatLogHelper.Info("🪽", $"{PartyLog.Who(c)} spends its turn recovering from the stall (DMG p.20)."));
    }

    private static void DropStalled(CharacterController c, int feet)
    {
        AerialFallState state = c.AerialFall;
        int drop = Mathf.Min(feet, c.ElevationFeet);
        int total = state.StallFeetFallen + drop;
        if (drop >= c.ElevationFeet)
        {
            state.Clear();
            // The damage is for the whole fall since the stall began (DMG p.20: it takes falling damage when it hits the ground).
            Fall(c, c.ElevationFeet, "stalled", total);
            return;
        }
        state.StallFeetFallen = total;
        c.SetElevation(c.ElevationFeet - drop, "stall");
        if (ScenarioHooks.Special != null)
            SpecialTrace.Mark(SpecialTrace.Fall, c, drop + " ft (stalled)");
        Log(CombatLogHelper.Warning("🪽", $"{PartyLog.Who(c)} falls{PartyLog.Place(c, $" {drop} ft.")} in the stall{PartyLog.Place(c, $", to {c.ElevationFeet} ft")}."));
    }

    /// <summary>
    /// GRID-033 (batch 16 step 7): a living creature that came down to the ground in a square whose living occupant's space
    /// meets its own (it fell or floated down onto a creature) settles in the nearest square where its space fits at the
    /// ground (fewest squares away, then the lowest row, then the lowest column; forced, so it provokes nothing). Delegated
    /// RAW reading 2026-12-02: DMG p.303 is silent on a fall onto a creature, and two creatures may not share a space
    /// (PHB p.148), so it ends beside the occupant. A body may lie under a creature (dead creatures do not block, PHB p.148).
    /// </summary>
    public static void SettleAfterLanding(CharacterController c)
    {
        if (c == null || c.Stats == null || c.IsDead || c.Stats.IsDead || c.IsRemovedFromPlay)
            return;
        GameManager gm = GameManager.Instance;
        SquareGrid grid = gm != null ? gm.Grid : null;
        if (grid == null)
            return;
        int size = c.GetVisualSquaresOccupied();
        if (grid.CanPlaceCreature(c.GridPosition, size, c, bottomFeet: 0))
            return;
        Vector2Int origin = c.GridPosition;
        for (int ring = 1; ring <= 10; ring++)
        {
            for (int y = origin.y - ring; y <= origin.y + ring; y++)
            {
                for (int x = origin.x - ring; x <= origin.x + ring; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x - origin.x), Mathf.Abs(y - origin.y)) != ring)
                        continue;
                    var p = new Vector2Int(x, y);
                    if (!grid.CanPlaceCreature(p, size, c, bottomFeet: 0) || !SettleSpaceIsOpen(c, origin, p, size))
                        continue;
                    SquareCell cell = grid.GetCell(p);
                    if (cell == null)
                        continue;
                    c.MoveToCell(cell, markAsMoved: false, forced: true);
                    Log(CombatLogHelper.Info("⬇", $"{PartyLog.Who(c)} lands beside the creature below{PartyLog.Place(c, $", at ({p.x},{p.y})")}."));
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="c"/>'s space at <paramref name="p"/> is free of walls and on the same side of every Resilient
    /// Sphere as <paramref name="origin"/> (batch 16 step 7 review, GRID-033): a creature that came down onto another is not
    /// put inside a wall square or across a force barrier.
    /// </summary>
    private static bool SettleSpaceIsOpen(CharacterController c, Vector2Int origin, Vector2Int p, int size)
    {
        ResilientSphereAreaEffect originSphere = ResilientSphereAreaEffect.GetSphereContainingCell(origin);
        for (int dx = 0; dx < size; dx++)
        {
            for (int dy = 0; dy < size; dy++)
            {
                var square = new Vector2Int(p.x + dx, p.y + dy);
                if (SquareGridUtils.IsCellBlockedByWall(c, square))
                    return false;
                if (ResilientSphereAreaEffect.GetSphereContainingCell(square) != originSphere)
                    return false;
            }
        }
        return true;
    }

    private static void Log(string message)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CombatUI != null)
            gm.CombatUI.ShowCombatLog(message);
    }
}
