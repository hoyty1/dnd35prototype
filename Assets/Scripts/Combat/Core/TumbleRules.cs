using DND35.AI.Knowledge;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How a move uses the Tumble skill (combat basics step 14, CMB-027; PHB p.84). A <see cref="MoveRequest"/> carries it
/// (<see cref="MoveRequest.Tumble"/>): the PC's Tumble toggle sets <see cref="HalfSpeed"/> or <see cref="Accelerated"/>, a
/// scripted Tumble step too, and the AI's move sites set <see cref="AiDecides"/>, which the move executor turns into one of
/// the other three by <see cref="AiTumbleChoice.Choose"/> once the path is known (D3).
/// </summary>
public enum TumbleMode
{
    /// <summary>An ordinary move.</summary>
    None,
    /// <summary>Tumbling at one-half speed (PHB p.84).</summary>
    HalfSpeed,
    /// <summary>Accelerated tumbling: full speed at -10 on every Tumble check of the move (PHB p.84).</summary>
    Accelerated,
    /// <summary>The AI chooses once its path is found (D3; <see cref="AiTumbleChoice.Choose"/>).</summary>
    AiDecides
}

/// <summary>
/// One tumbling move's record (combat basics step 14), on <see cref="CharacterController.ActiveTumble"/> while the move's
/// walk lasts (set and cleared by GameManager.ExecuteMoveAction; cleared too by CharacterController.ResetForNewCreature,
/// the turn start and the encounter reset, CRE-046). The movement attack-of-opportunity point
/// (GameManager.ResolveMovementAoOsBeforeStep) reads and writes it.
/// </summary>
public sealed class TumbleMove
{
    public TumbleMode Mode;
    /// <summary>Every enemy a Tumble check was made against in this move (past or through), in the order first checked: the
    /// +2 per additional enemy (PHB p.84).</summary>
    public readonly List<CharacterController> Counted = new List<CharacterController>();
    /// <summary>The enemies whose space this move tumbled through: they get no attack of opportunity for the rest of it.</summary>
    public readonly HashSet<CharacterController> ThroughPassed = new HashSet<CharacterController>();

    public TumbleMove(TumbleMode mode) { Mode = mode; }

    public bool Accelerated => Mode == TumbleMode.Accelerated;

    /// <summary>
    /// The number of enemies before <paramref name="enemy"/> in this move's count (each additional enemy after the first adds
    /// +2 to the DC, PHB p.84): its place in the order first checked when it was already checked against (an enemy passed and
    /// then tumbled through is the same enemy, never its own additional one), else the number already counted.
    /// </summary>
    public int EnemiesBefore(CharacterController enemy)
    {
        int index = enemy != null ? Counted.IndexOf(enemy) : -1;
        return index >= 0 ? index : Counted.Count;
    }

    /// <summary>Counts <paramref name="enemy"/> once, at the end of the order (no-op when already counted).</summary>
    public void Count(CharacterController enemy)
    {
        if (enemy != null && !Counted.Contains(enemy))
            Counted.Add(enemy);
    }
}

/// <summary>
/// The Tumble skill in combat (combat basics step 14; CMB-027, CMB-204, CMB-306's Tumble half; PHB p.84, checked
/// 2026-12-20; design choice D5, reading R11; docs/systems/RULES_COVERAGE.md 4.1). One actor-agnostic rule: the PC's
/// Tumble toggle, a scripted Tumble step and the AI (<see cref="AiTumbleChoice"/>) reach the same checks in the one
/// movement attack-of-opportunity point, GameManager.ResolveMovementAoOsBeforeStep.
/// <list type="bullet">
/// <item>Who may tumble (<see cref="Refusal"/>): a creature trained in Tumble (trained only, PHB p.63 and p.84;
/// CharacterStats.CanAttemptSkill) whose speed its armor or load does not reduce (PHB p.84;
/// CharacterStats.SpeedReducedByArmorOrLoad). The armor check penalty applies to every check (the skill's own
/// modifier, CharacterStats.GetSkillBonus).</item>
/// <item>Tumbling is part of a move action (PHB p.84, "Action"): only an ordinary move (MoveKind.Move) tumbles, never a
/// withdraw, run or charge (delegated RAW reading 2026-12-20). The move goes at half speed (<see cref="TumbleMode.HalfSpeed"/>,
/// <see cref="BudgetSquares"/>), or at full speed with -10 on its checks (<see cref="TumbleMode.Accelerated"/>).</item>
/// <item>Past an enemy: when a step would provoke an attack of opportunity from an opponent that can make one, a check
/// against DC 15 first; success: that opponent gets no attack of opportunity for this move's provocation (and its
/// movement opportunity this round is not used); failure: it provokes normally. One check per opponent, in the order
/// passed (the order of the path; at one step, the order the attacks would resolve).</item>
/// <item>Through an enemy: entering a square an enemy's space holds at an overlapping height (R11; a helpless one may be
/// passed freely, PHB p.148) takes a check against DC 25 before the step; failure stops the mover before the square and
/// provokes an attack of opportunity from that enemy; success lets it pass, and that enemy gets no attack of opportunity
/// for the rest of the move. Its check covers that enemy's provocation at the same step. A creature that fills its space
/// (the gelatinous cube) cannot be tumbled through at all (PHB p.148; <see cref="CannotBeTumbledThrough"/>): the move
/// stops before it with no check.</item>
/// <item>Each additional enemy after the first adds +2 to the DC (PHB p.84): one count per enemy per move, past and through
/// together, in the order first checked (an enemy passed and later tumbled through keeps its first place; delegated RAW
/// reading 2026-12-20).</item>
/// <item>A tumbling move that stops in a square it may not end in (an ally's, or an enemy's space it tumbled into) goes
/// back to the last legal square it held, or the closest legal one when that is closer (PHB p.148, Accidentally Ending
/// Movement in an Illegal Space; GameManager.EndMoveInLegalSpace).</item>
/// <item>The surface (<see cref="SurfaceModifier"/>, PHB p.84 table; DMG p.60 and p.87-88 for the terrain rows): only for
/// a mover on the ground (AreaVolume.StandsOnGround, R11), the highest row among the zones that hinder it in the square it
/// tumbles into: Grease and Sleet Storm's ice are severely slippery (+5); Plant Growth's overgrowth (thicker than heavy
/// undergrowth) and Spike Stones (difficult like dense rubble) severely obstructed (+5); Entangle (difficult like light
/// undergrowth) lightly obstructed (+2); Soften Earth's mud a shallow bog (+2). Web and Solid Fog are no surface.</item>
/// <item>5 or more ranks raise the dodge bonus of fighting defensively to +3 (PHB p.84; TotalDefenseRules.FightingDefensivelyDodgeBonus, CMB-204).</item>
/// <item>A fall (<see cref="SoftenFall"/>): a DC 15 check treats it as 10 ft. shorter, once per fall, as an instant reaction
/// (PHB p.84; CMB-306), by a creature that can act.</item>
/// </list>
/// </summary>
public static class TumbleRules
{
    public const string SkillName = "Tumble";
    public const int PastDC = 15;
    public const int ThroughDC = 25;
    public const int PerAdditionalEnemy = 2;
    public const int AcceleratedPenalty = 10;
    public const int FallDC = 15;
    public const int FallFeetSoftened = 10;
    public const int SlipperySevere = 5;
    public const int ObstructedSevere = 5;
    public const int ObstructedLight = 2;

    /// <summary>The d20 context of a check to tumble past an enemy (DiceService; a scenario can force it).</summary>
    public const string PastDiceContext = "Tumble past an enemy";
    /// <summary>The d20 context of a check to tumble through an enemy's square.</summary>
    public const string ThroughDiceContext = "Tumble through an enemy";
    /// <summary>The d20 context of the check that softens a fall.</summary>
    public const string FallDiceContext = "Tumble to soften a fall";

    /// <summary>The ranks <paramref name="stats"/> holds in Tumble (0 with no entry).</summary>
    public static int Ranks(CharacterStats stats)
        => stats != null && stats.Skills != null && stats.Skills.TryGetValue(SkillName, out Skill tumble) && tumble != null ? tumble.Ranks : 0;

    /// <summary>
    /// Why <paramref name="c"/> cannot use Tumble now (null: it can): untrained (a trained-only skill, PHB p.63, p.84), or
    /// its speed is reduced by armor or load (PHB p.84). Pure.
    /// </summary>
    public static string Refusal(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return "no creature";
        if (!c.Stats.CanAttemptSkill(SkillName))
            return "it is not trained in Tumble (trained only, PHB p.84)";
        if (c.Stats.SpeedReducedByArmorOrLoad)
            return "its armor or load slows it (PHB p.84)";
        return null;
    }

    /// <summary>Whether <paramref name="c"/> may use Tumble now (<see cref="Refusal"/>).</summary>
    public static bool CanTumble(CharacterController c) => Refusal(c) == null;

    /// <summary>
    /// Whether no creature may tumble through <paramref name="c"/>'s space: it completely fills its squares (the gelatinous
    /// cube; PHB p.148, Designated Exceptions: such a creature cannot be moved past, even with the Tumble skill;
    /// CharacterStats.FillsItsSpace). A tumbling move stops before its space with no check and no attack of opportunity
    /// (GameManager.ResolveMovementAoOsBeforeStep), and no tumbling route goes through it (MovementService.FindTumblePath).
    /// Actor-agnostic and pure.
    /// </summary>
    public static bool CannotBeTumbledThrough(CharacterController c)
        => c != null && c.Stats != null && c.Stats.FillsItsSpace;

    /// <summary>Whether a tumbling <paramref name="mover"/> walking <paramref name="path"/> from its own square would enter the
    /// space of a creature that cannot be tumbled through (<see cref="CannotBeTumbledThrough"/>; at the mover's height). Pure.</summary>
    public static bool PathEntersUnpassableSpace(CharacterController mover, List<Vector2Int> path)
    {
        GameManager gm = GameManager.Instance;
        if (mover == null || path == null || gm == null || gm.Grid == null)
            return false;
        for (int i = 0; i < path.Count; i++)
            foreach (CharacterController c in OccupantsMeeting(gm.Grid, mover, path[i], mover.ElevationFeet))
                if (c.Team != mover.Team && CannotBeTumbledThrough(c))
                    return true;
        return false;
    }

    /// <summary>
    /// Why a movement of <paramref name="kind"/> by <paramref name="c"/> cannot tumble (null: it can): <see cref="Refusal"/>,
    /// or a movement that is not one move action (a withdraw, run or charge; PHB p.84, "a Tumble check is part of a move
    /// action"; delegated RAW reading 2026-12-20).
    /// </summary>
    public static string MoveRefusal(CharacterController c, MoveKind kind)
    {
        string refusal = Refusal(c);
        if (refusal != null)
            return refusal;
        if (kind != MoveKind.Move)
            return "tumbling is part of a move action (PHB p.84): no tumbling in a " + KindName(kind);
        return null;
    }

    private static string KindName(MoveKind kind)
    {
        switch (kind)
        {
            case MoveKind.Withdraw:
            case MoveKind.RestrictedWithdraw: return "withdraw";
            case MoveKind.Run: return "run";
            case MoveKind.MinimumMove: return "5-foot full-round move";
            case MoveKind.Charge: return "charge";
            default: return kind.ToString().ToLowerInvariant();
        }
    }

    /// <summary>
    /// The movement budget of a tumbling move in squares: one-half of <paramref name="moveBudgetSquares"/> (rounded down to
    /// whole squares) at half speed, the whole of it for an accelerated tumble or an ordinary move (PHB p.84).
    /// </summary>
    public static int BudgetSquares(int moveBudgetSquares, TumbleMode mode)
        => mode == TumbleMode.HalfSpeed ? Mathf.Max(0, moveBudgetSquares) / 2 : Mathf.Max(0, moveBudgetSquares);

    /// <summary>The Tumble check modifier of <paramref name="stats"/> in a move of <paramref name="mode"/>: the skill's
    /// modifier (the armor check penalty included), -10 for an accelerated tumble.</summary>
    public static int CheckModifier(CharacterStats stats, TumbleMode mode)
        => (stats != null ? stats.GetSkillBonus(SkillName) : 0) - (mode == TumbleMode.Accelerated ? AcceleratedPenalty : 0);

    /// <summary>The DC of a check past (15) or through (25) an enemy after <paramref name="enemiesBefore"/> enemies, on a
    /// surface worth <paramref name="surface"/> (PHB p.84).</summary>
    public static int CheckDC(bool through, int enemiesBefore, int surface)
        => (through ? ThroughDC : PastDC) + PerAdditionalEnemy * Mathf.Max(0, enemiesBefore) + Mathf.Max(0, surface);

    /// <summary>The chance (0 to 1) that d20 + <paramref name="modifier"/> meets <paramref name="dc"/> (a skill check: no
    /// automatic success or failure, PHB p.64).</summary>
    public static float SuccessChance(int modifier, int dc)
        => Mathf.Clamp01((21 - (dc - modifier)) / 20f);

    /// <summary>
    /// The surface modifier of tumbling into the space <paramref name="mover"/> takes at <paramref name="anchor"/> with its
    /// bottom at <paramref name="bottomFeet"/> (PHB p.84 table): 0 above the ground or for a mover that does not stand on it
    /// (R11), else the highest row among the zones there that hinder it (<see cref="MovementTerrain.ZoneHindersMovement"/>);
    /// see the class summary for the rows. <paramref name="reason"/> names the surface (null for 0).
    /// </summary>
    public static int SurfaceModifier(CharacterController mover, Vector2Int anchor, int bottomFeet, out string reason)
    {
        reason = null;
        if (mover == null || bottomFeet > 0 || !AreaVolume.StandsOnGround(mover) || !AreaEffectManager.HasInstance)
            return 0;
        List<Vector2Int> squares = mover.GetOccupiedSquaresAt(anchor);
        List<PersistentAreaEffect> areas = AreaEffectManager.Instance.GetAllAreaEffects();
        int best = 0;
        for (int a = 0; a < areas.Count; a++)
        {
            PersistentAreaEffect zone = areas[a];
            int row = SurfaceRow(zone, out string name);
            if (row <= best || !MovementTerrain.ZoneHindersMovement(mover, zone))
                continue;
            for (int s = 0; s < squares.Count; s++)
            {
                if (zone.IsCellInArea(squares[s], mover))
                {
                    best = row;
                    reason = name;
                    break;
                }
            }
        }
        return best;
    }

    /// <summary>The surface row of a zone (PHB p.84 table; DMG p.60, p.87-88), 0 for a zone that is no surface.</summary>
    private static int SurfaceRow(PersistentAreaEffect zone, out string name)
    {
        name = null;
        if (zone is GreaseAreaEffect) { name = "grease, severely slippery"; return SlipperySevere; }
        if (zone is SleetStormAreaEffect) { name = "a sleet storm's ice, severely slippery"; return SlipperySevere; }
        if (zone is PlantGrowthAreaEffect) { name = "overgrowth, severely obstructed"; return ObstructedSevere; }
        if (zone is SpikeStoneAreaEffect) { name = "spike stones, severely obstructed"; return ObstructedSevere; }
        if (zone is EntangleAreaEffect) { name = "entangling plants, lightly obstructed"; return ObstructedLight; }
        if (zone is SoftenEarthAreaEffect) { name = "mud, like a shallow bog"; return ObstructedLight; }
        return 0;
    }

    /// <summary>
    /// The enemies whose space <paramref name="mover"/> enters on the step from <paramref name="from"/> (bottom at
    /// <paramref name="fromFeet"/>) to <paramref name="to"/> (bottom at <paramref name="toFeet"/>): living opponents whose
    /// space meets the mover's new space at an overlapping height (R11; SquareGrid.SpacesMeetInHeight) and did not meet its
    /// space before the step, not helpless (a helpless opponent's square may be passed freely, PHB p.148) and not already
    /// passed in this move (<paramref name="move"/>). An opponent that fills its space (<see cref="CannotBeTumbledThrough"/>)
    /// is listed even when helpless: it cannot be moved past at all (PHB p.148). A swarm is never listed: anyone moves
    /// through its squares freely (MM p.316). Pure; in the order of the grid's occupants.
    /// </summary>
    public static List<CharacterController> EnemiesEntered(CharacterController mover, Vector2Int from, int fromFeet, Vector2Int to, int toFeet, TumbleMove move)
    {
        var result = new List<CharacterController>();
        GameManager gm = GameManager.Instance;
        if (mover == null || mover.Stats == null || gm == null || gm.Grid == null)
            return result;
        var before = new HashSet<CharacterController>();
        foreach (CharacterController c in OccupantsMeeting(gm.Grid, mover, from, fromFeet))
            before.Add(c);
        foreach (CharacterController c in OccupantsMeeting(gm.Grid, mover, to, toFeet))
        {
            if (before.Contains(c) || result.Contains(c))
                continue;
            if (c.Team == mover.Team || c.Stats.IsSwarm || (c.IsHelplessLikeConditionState() && !CannotBeTumbledThrough(c)))
                continue;
            if (move != null && move.ThroughPassed.Contains(c))
                continue;
            result.Add(c);
        }
        return result;
    }

    private static IEnumerable<CharacterController> OccupantsMeeting(SquareGrid grid, CharacterController mover, Vector2Int anchor, int bottomFeet)
    {
        List<Vector2Int> squares = mover.GetOccupiedSquaresAt(anchor);
        for (int s = 0; s < squares.Count; s++)
        {
            SquareCell cell = grid.GetCell(squares[s]);
            if (cell == null || !cell.IsOccupied)
                continue;
            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int i = 0; i < occupants.Count; i++)
            {
                CharacterController o = occupants[i];
                if (o == null || o == mover || o.Stats == null || o.Stats.IsDead || o.IsDead)
                    continue;
                if (!SquareGrid.SpacesMeetInHeight(mover, bottomFeet, o))
                    continue;
                yield return o;
            }
        }
    }

    /// <summary>
    /// Makes one check of a tumbling move against <paramref name="enemy"/> (past or <paramref name="through"/> its square;
    /// PHB p.84): the DC from the enemies already counted in <paramref name="move"/> and <paramref name="surface"/>, the d20
    /// under <see cref="PastDiceContext"/> or <see cref="ThroughDiceContext"/>, -10 when accelerated; the enemy is counted.
    /// Returns success; <paramref name="logLine"/> is the combat-log line.
    /// </summary>
    public static bool RollCheck(CharacterController mover, TumbleMove move, CharacterController enemy, bool through, int surface, string surfaceName, out string logLine)
    {
        int dc = CheckDC(through, move != null ? move.EnemiesBefore(enemy) : 0, surface);
        move?.Count(enemy);
        int roll = mover.Stats.RollSkillCheck(SkillName, through ? ThroughDiceContext : PastDiceContext);
        bool accelerated = move != null && move.Accelerated;
        int total = roll - (accelerated ? AcceleratedPenalty : 0);
        bool success = roll >= 0 && total >= dc;
        string mover_ = PartyLog.Who(mover);
        string enemyName = enemy != null && enemy.Stats != null ? PartyLog.Who(enemy) : "?";
        string terms = (accelerated ? " (-10 accelerated)" : string.Empty) + (surface > 0 ? $"; DC +{surface} for {surfaceName}" : string.Empty);
        string text = through
            ? $"{mover_} tumbles through {enemyName}'s space: Tumble {total} vs DC {dc}{terms}, {(success ? "success: it passes without provoking" : "failure: it stops short and provokes")} (PHB p.84)."
            : $"{mover_} tumbles past {enemyName}: Tumble {total} vs DC {dc}{terms}, {(success ? "success: no attack of opportunity" : "failure: it provokes")} (PHB p.84).";
        logLine = success ? CombatLogHelper.Success("🤸", text) : CombatLogHelper.Failure("🤸", text);
        Debug.Log($"[Tumble] {PartyLog.Plain(text)}");
        return success;
    }

    /// <summary>
    /// A fall of <paramref name="c"/> whose damage counts <paramref name="damageFeet"/> feet (PHB p.84, DMG p.303; CMB-306):
    /// a creature that may tumble (<see cref="CanTumble"/>) and can act (not helpless, ConditionRules.DeniesAllActions)
    /// makes one DC 15 check as an instant reaction; success treats the fall as 10 ft. shorter. Returns the feet the damage
    /// counts; <paramref name="logLine"/> is the check's line (null when no check was made). Rolls only when the fall would
    /// deal damage (10 ft. or more).
    /// </summary>
    public static int SoftenFall(CharacterController c, int damageFeet, out string logLine)
    {
        logLine = null;
        if (c == null || c.Stats == null || damageFeet < FallingRules.FeetPerDie || !CanTumble(c))
            return damageFeet;
        if (c.IsHelplessLikeConditionState() || ConditionRules.DeniesAllActions(c))
            return damageFeet;
        int total = c.Stats.RollSkillCheck(SkillName, FallDiceContext);
        bool success = total >= FallDC;
        string text = $"{PartyLog.Who(c)} tumbles to soften the fall: Tumble {total} vs DC {FallDC}, {(success ? "success: the fall counts as 10 ft. shorter" : "failure")} (PHB p.84).";
        logLine = success ? CombatLogHelper.Success("🤸", text) : CombatLogHelper.Failure("🤸", text);
        Debug.Log($"[Tumble] {PartyLog.Plain(text)}");
        return success ? Mathf.Max(0, damageFeet - FallFeetSoftened) : damageFeet;
    }
}

/// <summary>
/// The AI's choice to tumble (combat basics step 14, design choice D3): on a move whose route provokes attacks of
/// opportunity, a creature that may tumble does so when every check on the route succeeds at least half the time, at half
/// speed when the route fits half its movement, else accelerated (full speed, -10) when the checks still succeed half the
/// time. The checks are those of the opponents that could make the attack where the mover leaves (ThreatSystem.CanMakeAoOAgainstAt), in path
/// order, each at DC 15 plus 2 per earlier one plus the surface of the square entered (TumbleRules). The AI's route never
/// goes through an enemy's square (the AI tumbles past). Pure: no dice, no state.
/// </summary>
public static class AiTumbleChoice
{
    public const float MinimumChance = 0.5f;

    /// <summary>
    /// The mode for this route, past the creatures of <paramref name="provoked"/> the mover sees (batch 17 step 18): it does not
    /// tumble for one it does not see, which strikes all the same.
    /// </summary>
    public static TumbleMode Choose(CharacterController mover, List<Vector2Int> path, IList<int> elevationsFeet, List<AoOThreatInfo> provoked,
        int moveBudgetSquares, int pathCostSquares)
        => Evaluate(mover, path, elevationsFeet, provoked?.FindAll(a => a != null && KnownPlace.IsSeen(mover, a.Threatener)), moveBudgetSquares, pathCostSquares, out _);

    /// <summary>
    /// <see cref="Choose"/> and the expected number of attacks of opportunity the move draws in the mode chosen, from one pass
    /// over the route's checks (their order and DCs found once): the sum of the checks' failure chances when it tumbles, the
    /// plain count of provokers when it does not (the AI's movement scorer prices a route by it, AIService.EvaluateMovementOptions).
    /// </summary>
    public static TumbleMode Evaluate(CharacterController mover, List<Vector2Int> path, IList<int> elevationsFeet, List<AoOThreatInfo> provoked,
        int moveBudgetSquares, int pathCostSquares, out float expectedFailures)
    {
        expectedFailures = provoked != null ? provoked.Count : 0;
        List<AoOThreatInfo> ordered = Checks(mover, path, elevationsFeet, provoked);
        if (ordered == null)
            return TumbleMode.None;
        var dcs = new int[ordered.Count];
        for (int k = 0; k < ordered.Count; k++)
            dcs[k] = CheckDCAt(mover, path, elevationsFeet, ordered[k], k);
        if (pathCostSquares <= TumbleRules.BudgetSquares(moveBudgetSquares, TumbleMode.HalfSpeed)
            && Chances(mover, dcs, TumbleMode.HalfSpeed, out float halfExpected) >= MinimumChance)
        {
            expectedFailures = halfExpected;
            return TumbleMode.HalfSpeed;
        }
        if (pathCostSquares <= moveBudgetSquares && Chances(mover, dcs, TumbleMode.Accelerated, out float fastExpected) >= MinimumChance)
        {
            expectedFailures = fastExpected;
            return TumbleMode.Accelerated;
        }
        return TumbleMode.None;
    }

    /// <summary>
    /// The expected number of attacks of opportunity a move along <paramref name="path"/> draws when it tumbles as
    /// <paramref name="mode"/>: the sum of the checks' failure chances. The plain count of provokers for <see cref="TumbleMode.None"/>.
    /// </summary>
    public static float ExpectedProvokers(CharacterController mover, List<Vector2Int> path, IList<int> elevationsFeet, List<AoOThreatInfo> provoked, TumbleMode mode)
    {
        int count = provoked != null ? provoked.Count : 0;
        if (mode != TumbleMode.HalfSpeed && mode != TumbleMode.Accelerated)
            return count;
        List<AoOThreatInfo> ordered = Checks(mover, path, elevationsFeet, provoked);
        if (ordered == null)
            return 0f;
        var dcs = new int[ordered.Count];
        for (int k = 0; k < ordered.Count; k++)
            dcs[k] = CheckDCAt(mover, path, elevationsFeet, ordered[k], k);
        Chances(mover, dcs, mode, out float expected);
        return expected;
    }

    /// <summary>The lowest success chance among the checks of <paramref name="dcs"/> in <paramref name="mode"/>, and the sum
    /// of their failure chances (<paramref name="expectedFailures"/>).</summary>
    private static float Chances(CharacterController mover, int[] dcs, TumbleMode mode, out float expectedFailures)
    {
        int modifier = TumbleRules.CheckModifier(mover.Stats, mode);
        float min = 1f;
        expectedFailures = 0f;
        for (int k = 0; k < dcs.Length; k++)
        {
            float chance = TumbleRules.SuccessChance(modifier, dcs[k]);
            min = Mathf.Min(min, chance);
            expectedFailures += 1f - chance;
        }
        return min;
    }

    /// <summary>The checks of a tumble along <paramref name="path"/>, in the order passed; null when there is none or the
    /// mover may not tumble.</summary>
    private static List<AoOThreatInfo> Checks(CharacterController mover, List<Vector2Int> path, IList<int> elevationsFeet, List<AoOThreatInfo> provoked)
    {
        if (mover == null || mover.Stats == null || path == null || path.Count == 0 || provoked == null || provoked.Count == 0)
            return null;
        if (!TumbleRules.CanTumble(mover))
            return null;

        var checks = new List<AoOThreatInfo>();
        for (int i = 0; i < provoked.Count; i++)
        {
            AoOThreatInfo a = provoked[i];
            if (a == null || a.Threatener == null || a.Threatener.Stats == null || a.Threatener.Stats.IsDead)
                continue;
            // Could it make the attack where the mover leaves (cover and the rest read at that square)?
            int leavingFeet = elevationsFeet != null && a.PathIndex > 0 && a.PathIndex - 1 < elevationsFeet.Count ? elevationsFeet[a.PathIndex - 1] : mover.ElevationFeet;
            if (!ThreatSystem.CanMakeAoOAgainstAt(a.Threatener, mover, a.ProvokedAtSquare, leavingFeet))
                continue;
            checks.Add(a);
        }
        if (checks.Count == 0)
            return null;
        // In the order passed (a stable sort by path index).
        var ordered = new List<AoOThreatInfo>(checks.Count);
        for (int idx = 0; idx < path.Count && ordered.Count < checks.Count; idx++)
            for (int i = 0; i < checks.Count; i++)
                if (checks[i].PathIndex == idx)
                    ordered.Add(checks[i]);
        return ordered;
    }

    private static int CheckDCAt(CharacterController mover, List<Vector2Int> path, IList<int> elevationsFeet, AoOThreatInfo check, int enemiesBefore)
    {
        int index = Mathf.Clamp(check.PathIndex, 0, path.Count - 1);
        int feet = elevationsFeet != null && index < elevationsFeet.Count ? elevationsFeet[index] : mover.ElevationFeet;
        int surface = TumbleRules.SurfaceModifier(mover, path[index], feet, out _);
        return TumbleRules.CheckDC(through: false, enemiesBefore: enemiesBefore, surface: surface);
    }
}
