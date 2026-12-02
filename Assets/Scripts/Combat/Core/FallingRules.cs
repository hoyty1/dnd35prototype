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
/// safely. Delegated RAW reading 2026-12-02: a fallen creature does not land prone (DMG p.20 and p.303 name only the
/// damage, and prone comes only from a rule that names it); a tripped creature is prone because the trip made it so
/// (PHB p.158, DR8).</item>
/// <item>Who falls (<see cref="ShouldFall"/>, DR13): a creature above the ground that cannot fly
/// (AerialMovementRules.CanFly: no fly speed, more than its flight's load, prone, helpless, paralyzed, petrified,
/// asleep, unconscious or dead), unless it levitates (PHB p.248) or floats down from a fly spell (PHB p.232). PHB p.311
/// says a paralyzed winged flier falls; DR13 reads helplessness of any kind as the end of every flight.</item>
/// <item>Stalling (DMG p.20): an average or worse flier that is stunned, dazed or grappling at the end of its turn has not
/// kept its minimum forward speed (<see cref="StallsAtTurnEnd"/>, DR13; perfect and good fliers hover); it falls
/// 150 ft. that round and, if still aloft, recovers on its next turn with a DC 20 Reflex save or falls 300 ft. more, and so
/// on; it takes the falling damage of the whole fall when it reaches the ground.</item>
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
    /// (perfect and good fliers hover), not already stalled or descending, and stunned, dazed or grappling, so it could not
    /// keep its minimum forward speed. Step 7 adds the minimum forward move itself. Pure.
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
        return c.HasCondition(CombatConditionType.Stunned) || c.HasCondition(CombatConditionType.Dazed) || c.IsGrappling();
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
    /// its space stays under the battle map's ceiling (SquareGrid.CeilingFeet, Q4), and it has a move action left.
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
            c.AerialFall.LevitateFeetThisTurn = 0;
        if (c == null || c.Stats == null || c.ElevationFeet <= 0 || c.IsRemovedFromPlay)
            return;
        AerialFallState state = c.AerialFall;
        if (state.Stalled)
        {
            if (!AerialMovementRules.CanFly(c.Stats) || c.IsDead)
                return; // ShouldFall takes it down at the next check.
            // DMG p.20: a stalled creature still aloft must spend its next turn recovering, whatever the save gives.
            SpendTurnRecovering(c);
            SaveRoll save = SaveRollRules.Roll(c.Stats, SavingThrowType.Reflex, StallRecoveryDC, SaveContext.Effect("stall"), StallSaveDiceContext);
            if (save.Succeeded)
            {
                state.Stalled = false;
                state.StallFeetFallen = 0;
                Log(CombatLogHelper.Success("🪽", $"{c.Stats.CharacterName} recovers from the stall (Reflex {save.Total} vs DC {StallRecoveryDC})."));
                return;
            }
            Log(CombatLogHelper.Failure("🪽", $"{c.Stats.CharacterName} fails to recover from the stall (Reflex {save.Total} vs DC {StallRecoveryDC})."));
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
            Log(CombatLogHelper.Warning("🪶", $"{c.Stats.CharacterName}'s fly spell gives out: it falls the last {rest} ft."));
            Fall(c, rest, "fly descent ended");
        }
    }

    /// <summary>The end of <paramref name="c"/>'s turn: an average or worse flier that could not keep moving stalls (<see cref="StallsAtTurnEnd"/>).</summary>
    public static void AtTurnEnd(CharacterController c)
    {
        if (!StallsAtTurnEnd(c))
            return;
        c.AerialFall.Stalled = true;
        c.AerialFall.StallFeetFallen = 0;
        Log(CombatLogHelper.Warning("🪽", $"{c.Stats.CharacterName} cannot keep its minimum forward speed and stalls ({AerialMovementRules.EffectiveManeuverability(c.Stats).ToString().ToLowerInvariant()} flier, DMG p.20)."));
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
    /// <see cref="DamagePackets.Falling"/> (no damage reduction), unless it lands safely (feather fall) or is already dead.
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
        if (ScenarioHooks.Special != null)
            SpecialTrace.Mark(SpecialTrace.Fall, c, fallen + " ft (" + (cause ?? "falls") + ")");

        string name = c.Stats.CharacterName;
        if (c.Stats.IsDead || c.IsDead)
        {
            Log(CombatLogHelper.Info("⬇", $"{name}'s body falls {fallen} ft."));
            return 0;
        }
        int dice = DiceFor(damageFeet >= 0 ? damageFeet : fallen);
        if (dice <= 0)
        {
            Log(CombatLogHelper.Info("⬇", $"{name} falls {fallen} ft. ({cause}) and takes no damage (less than 10 ft., DMG p.303)."));
            return 0;
        }
        if (LandsSafely(c))
        {
            Log(CombatLogHelper.Info("🪶", $"{name} falls {fallen} ft. ({cause}) but floats down safely (feather fall)."));
            return 0;
        }
        int raw = DiceService.RollMultiple(dice, 6, FallDiceContext);
        DamageResolutionResult dealt = GameManager.DealDamageFrom(c, raw, DamagePackets.Falling(cause));
        int taken = dealt != null ? dealt.FinalDamage : 0;
        Log(CombatLogHelper.Damage("⬇", $"{name} falls {fallen} ft. ({cause}) and takes {taken} damage ({dice}d6 = {raw}, DMG p.303)."));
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
        Log(CombatLogHelper.Warning("🪶", $"{c.Stats.CharacterName}'s fly spell ends aloft: the magic fails slowly and it floats down (PHB p.232)."));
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
            Log(CombatLogHelper.Info("🪶", $"{c.Stats.CharacterName} floats to the ground and lands safely."));
            return;
        }
        c.SetElevation(to, "fly descent");
        Log(CombatLogHelper.Info("🪶", $"{c.Stats.CharacterName} floats down to {to} ft."));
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
        Log(CombatLogHelper.Info("🪽", $"{c.Stats.CharacterName} spends its turn recovering from the stall (DMG p.20)."));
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
        Log(CombatLogHelper.Warning("🪽", $"{c.Stats.CharacterName} falls {drop} ft. in the stall, to {c.ElevationFeet} ft."));
    }

    private static void Log(string message)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CombatUI != null)
            gm.CombatUI.ShowCombatLog(message);
    }
}
