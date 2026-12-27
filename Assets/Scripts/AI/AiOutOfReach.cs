using System.Collections;
using System.Collections.Generic;
using DND35.AI;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>What <see cref="AiOutOfReach.Run"/> did.</summary>
public sealed class AiOutOfReachOutcome
{
    /// <summary>The alternative that was performed; null when none was.</summary>
    public OutOfReachAlternative? Performed;

    /// <summary>An attack was made (another target, or the attack after a move, AI-045).</summary>
    public bool Attacked;

    /// <summary>The weapon was reloaded first (the catalog's reload entry, ReloadActionExecutor; D4).</summary>
    public bool Reloaded;

    /// <summary>The approach gave up the standard action for a second move (PHB p.135-136; AIService.TrySecondApproach).</summary>
    public bool MovedAgain;

    /// <summary>An attack was readied for a foe that comes in reach (combat basics step 17, D3, AI-104; AiReadyChoice).</summary>
    public bool Readied;
}

/// <summary>
/// The AI's out-of-reach alternatives (batch 13 step 5; AI-075, AI-045; design choice C1, decision D1,
/// docs/systems/RULES_COVERAGE.md 4.1): when no target passes the creature's attack guard (AiAttackGuard), the ordered
/// list of its profile (AIProfile.GetOutOfReachAlternatives) is tried through the action catalog
/// (GameManager.RunAIAction with the attack, full attack, move, withdraw and total defense entries), and the first one
/// performed ends the list:
/// - AttackOtherTarget: the best target the guard allows (AIService.SelectGuardPassingTarget), with the full attack when
///   the full-round action is still free, else the attack action;
/// - PreferredRange: the move to the profile's preferred range of the focus target (the kiter's old approach move,
///   AIService.EvaluateMovementOptions with the profile), then, AI-045, the attack with the standard action left when
///   a target now passes the guard; skipped when the creature has no ranged means at all (AIService.HasRangedMeans: no
///   ranged weapon that can shoot, no throwable weapon, no castable spell beyond touch), so a bow without arrows never
///   backs off from an adjacent foe or walks to a range it cannot use (AI-039, AI-073);
/// - Approach: the move to the reach or range of the weapon in hand (<see cref="ApproachRangeSquares"/>), then the
///   attack as above, or with no target in reach or range yet a second move with the standard action
///   (AIService.TrySecondApproach; also when the move action went to standing up, a draw or a load); skipped when the
///   weapon cannot shoot at all (no ammunition), since closing in cannot help;
/// - Withdraw: the withdraw away from the focus target (AIService.EvaluateWithdrawRetreatDestination; PHB p.143);
/// - TotalDefense: total defense (PHB p.142, D2), only when a foe can reach the creature next round (AIService.AnyFoeCanReach;
///   batch 14 step 13, AI-063).
/// An alternative whose catalog entry the creature may not take now (AiLegal.CanUse: ActorActionSet.AllowsNow, batch 14
/// step 10, AI-080) is dropped before it is tried. A move to the creature's own square is no move. Before the list, a crossbow that is not loaded and can be reloaded
/// at all this turn (with a bolt to load: ReloadRules, PHB p.113-114) is reloaded through the catalog's reload entry
/// (batch 13 step 12, D4: the PC Reload button's executor, provoking as loading does, PHB p.115, p.99); the list then
/// runs with what the load left (AI-057: a free Rapid Reload load leaves the whole turn, a move-action load the
/// standard action), and ends at once when the load left no standard action. <paramref name="allowThrow"/> is the calling routine's guard: false for the melee routines, whose "another
/// target" and attack after a move count a throwable weapon's melee reach only (AiAttackGuard.IntentFor). An AI choice,
/// not a rule: batch 14 step 6 re-weights the list by the traits' RoleDesire (AiBlend.OrderOutOfReach: the same entries,
/// perhaps in another order; the Role's list for a creature with no traits), batch 22 replaces it with the evaluator.
/// </summary>
public static class AiOutOfReach
{
    public static IEnumerator Run(GameManager gm, AIService ai, CharacterController npc, CharacterController focus,
        CombatStyle styleWithoutProfile, bool allowThrow, AiOutOfReachOutcome result = null)
    {
        if (result == null)
            result = new AiOutOfReachOutcome();
        if (gm == null || ai == null || npc == null || npc.Stats == null || Over(gm, npc))
            yield break;

        string name = npc.Stats.CharacterName;

        // A creature that reaches no foe and has no ranged means readies an attack for when one comes in reach (combat
        // basics step 17, D3, AI-104: a ground creature facing fliers), before the list.
        ReadiedAction waitFor = AiReadyChoice.ChooseForUnreachableFoes(gm, ai, npc, allowThrow);
        if (waitFor != null)
        {
            var ready = new ActionOutcome();
            yield return AiReadyChoice.Ready(gm, npc, waitFor, ready);
            if (ready.Performed)
            {
                result.Readied = true;
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }

        var reload = new ActionOutcome();
        yield return gm.TryReloadEquippedWeaponForAI(npc, reload);
        if (reload.Performed)
        {
            result.Reloaded = true;
            yield return CombatPacing.Wait(0.8f);
            if (Over(gm, npc) || !ActionCosts.CanAfford(npc, ActionCostType.Standard))
                yield break;
        }
        else if (reload.Spent != ActionCostType.NotAnAction && reload.Spent != ActionCostType.Free)
        {
            yield break; // the load was paid and an attack of opportunity stopped it
        }

        AIProfile profile = npc.aiProfile;
        IReadOnlyList<OutOfReachAlternative> roleList = profile != null
            ? profile.GetOutOfReachAlternatives(npc)
            : AIProfile.DefaultOutOfReachAlternatives(npc, styleWithoutProfile, castingProfile: false);
        // The Role's list, re-weighted by the traits' RoleDesire (batch 14 step 6, C8): the same entries, perhaps in another
        // order; the Role's list itself for a creature with no traits.
        IReadOnlyList<OutOfReachAlternative> alternatives = DND35.AI.Personality.AiBlend.OrderOutOfReach(npc, roleList);
        if (alternatives == null || alternatives.Count == 0)
            yield break;
        if (focus == null || focus.Stats == null || focus.Stats.IsDead)
            focus = ai.SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
        bool weaponCanShoot = AiAttackGuard.CheckWeapon(npc, null).Ok;
        bool hasRangedMeans = ai.HasRangedMeans(npc, focus);
        Debug.Log($"[AI][OutOfReach] {name}: no target passes the attack guard; alternatives {string.Join(",", alternatives)} (focus {(focus != null && focus.Stats != null ? focus.Stats.CharacterName : "none")})");

        for (int i = 0; i < alternatives.Count; i++)
        {
            if (Over(gm, npc))
                yield break;

            OutOfReachAlternative alternative = alternatives[i];
            // An alternative whose catalog entry the creature may not take now is dropped before it is tried (batch 14
            // step 10, AI-080): the AI picks nothing its core would refuse (a nauseated creature's total defense).
            string entry = EntryOf(alternative);
            if (entry != null && !AiLegal.CanUse(npc, entry, gm))
            {
                Debug.Log($"[AI][OutOfReach] {name}: {alternative} dropped: {ActorActionSet.CheckNow(gm, npc, entry).Reason}");
                continue;
            }
            switch (alternative)
            {
                case OutOfReachAlternative.AttackOtherTarget:
                {
                    CharacterController other = ai.SelectGuardPassingTarget(npc, null, allowThrow); // null when no attack is allowed now
                    if (other == null)
                        break;
                    var attack = new ActionOutcome();
                    yield return Attack(gm, npc, other, attack);
                    if (!attack.Performed)
                        break;
                    result.Performed = alternative;
                    result.Attacked = true;
                    yield break;
                }

                case OutOfReachAlternative.PreferredRange:
                case OutOfReachAlternative.Approach:
                {
                    if (focus == null || focus.Stats == null)
                        break;
                    if (alternative == OutOfReachAlternative.Approach && !weaponCanShoot)
                        break;
                    if (!AiLegal.CanMoveNow(npc, gm))
                    {
                        // The move action went elsewhere (standing up, drawing or loading a weapon, a search): an approach may
                        // still take the standard action. Not after the ranged routine's own move, which was a retreat.
                        if (alternative != OutOfReachAlternative.Approach || (allowThrow && npc.HasMovedThisTurn))
                            break;
                        var late = new AIService.SecondApproachOutcome();
                        yield return ai.TrySecondApproach(npc, focus, ApproachRangeSquares(npc, allowThrow), late);
                        if (!late.Moved && !late.ActedInstead)
                            break;
                        result.Performed = alternative;
                        result.MovedAgain = late.Moved;
                        yield break;
                    }
                    if (alternative == OutOfReachAlternative.PreferredRange && !hasRangedMeans)
                        break;
                    // A flier held above its reach from every square (batch 16 step 8, DC10): closing in cannot help.
                    if (alternative == OutOfReachAlternative.Approach && ai.ApproachCannotReach(npc, focus))
                        break;
                    SquareCell cell = alternative == OutOfReachAlternative.PreferredRange
                        ? ai.EvaluateMovementOptions(npc, AIService.PlaceToGo(npc, focus), retreat: false, profile: profile)
                        : ai.EvaluateMovementOptions(npc, AIService.PlaceToGo(npc, focus), retreat: false, focus, profile, ApproachRangeSquares(npc, allowThrow));
                    if (ai.IsNoMove(npc, cell))
                        break;

                    ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
                    moveCtx.Cell = cell.Coords;
                    var move = new ActionOutcome();
                    yield return gm.RunAIAction(moveCtx, move);
                    if (Over(gm, npc))
                        yield break;
                    if (!move.Performed)
                        break;

                    result.Performed = alternative;
                    gm.CombatUI?.ShowCombatLog(alternative == OutOfReachAlternative.PreferredRange
                        ? CombatLogHelper.Info("", $"{PartyLog.Who(npc, name)} moves to get a better shot.")
                        : CombatLogHelper.Info("", $"{PartyLog.Who(npc, name)} closes in on {PartyLog.Who(focus)}."));
                    yield return CombatPacing.Wait(0.5f);

                    // AI-045: the move may have brought a target into reach or range; the standard action left attacks it.
                    if (Over(gm, npc) || !AiLegal.CanAttackNow(npc, gm))
                        yield break;
                    CharacterController reached = ai.SelectGuardPassingTarget(npc, null, allowThrow);
                    if (reached != null)
                    {
                        var attack = new ActionOutcome();
                        yield return Attack(gm, npc, reached, attack);
                        result.Attacked = attack.Performed;
                    }
                    else if (alternative == OutOfReachAlternative.Approach)
                    {
                        // No foe in reach or range yet: it moves again with the standard action.
                        var again = new AIService.SecondApproachOutcome();
                        yield return ai.TrySecondApproach(npc, focus, ApproachRangeSquares(npc, allowThrow), again);
                        result.MovedAgain = again.Moved;
                    }
                    yield break;
                }

                case OutOfReachAlternative.Withdraw:
                {
                    if (focus == null || focus.Stats == null || npc.Actions == null)
                        break; // the withdraw entry's legality (MovementService.CanStartMovement of the withdraw kind) was read above
                    SquareCell cell = ai.EvaluateWithdrawRetreatDestination(npc, KnownPlace.SquareOf(npc, focus));
                    if (cell == null || cell.Coords == npc.GridPosition)
                        break;
                    ActionContext withdrawCtx = ActionContext.For(ActionIds.Withdraw, npc, ActorSource.AI);
                    withdrawCtx.Cell = cell.Coords;
                    var withdraw = new ActionOutcome();
                    yield return gm.RunAIAction(withdrawCtx, withdraw);
                    if (!withdraw.Performed)
                        break;
                    result.Performed = alternative;
                    if (!Over(gm, npc))
                        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(npc, name)} withdraws from {PartyLog.Who(focus)}."));
                    yield break;
                }

                case OutOfReachAlternative.TotalDefense:
                {
                    // Total defense only when a foe can reach the creature next round (batch 14 step 13, AI-063): +4 AC
                    // against nobody wastes the standard action (a healer with nothing in reach stood in it).
                    if (!ai.AnyFoeCanReach(npc))
                    {
                        Debug.Log($"[AI][OutOfReach] {name}: TotalDefense skipped: no foe can reach it next round");
                        break;
                    }
                    var defense = new ActionOutcome();
                    yield return gm.RunAIAction(ActionContext.For(ActionIds.TotalDefense, npc, ActorSource.AI), defense);
                    if (!defense.Performed)
                        break;
                    result.Performed = alternative;
                    yield break;
                }
            }
        }
    }

    /// <summary>
    /// The distance an approach aims for (squares from the focus target): with a ranged weapon its maximum range (ten
    /// increments, five thrown, PHB p.134), capped by the profile's preferred range when it has one; with a melee weapon,
    /// unarmed or natural attacks the farthest distance the creature can attack at, so a reach weapon stops at its reach,
    /// outside its dead zone (PHB p.112, p.137). A throwable melee weapon (a dagger) counts as a ranged one, five
    /// increments (PHB p.134), when the routine allows throws (<paramref name="allowThrow"/>: the kiter) and the creature
    /// fights from range (a Ranged profile or a casting one, C1), so a caster with a dagger stays at throwing range. A
    /// profile's preferred range (a cap) includes the traits' range adjust (AiBlend.PreferredRange, batch 14 step 6); when the
    /// weapon cannot attack now (an empty bow) it is read through AiRangeRules.ProfilePreferredRange (batch 15 step 2,
    /// AI-038), and when it can, the profile's own range is kept (a range the creature can attack from).
    /// </summary>
    public static int ApproachRangeSquares(CharacterController npc, bool allowThrow = false)
    {
        if (npc == null || npc.Stats == null)
            return 1;
        ItemData weapon = npc.GetEquippedMainWeapon();
        // A preferred range of 0 means "no cap"; a real one is adjusted by the traits (batch 14 step 6, C3: Cowardly +2 on a
        // Ranged, Mixed or casting Role), so a cowardly archer stops farther out. Asked only by the two branches that read
        // it, so a melee approach writes no Personality.PreferredRange or Range.ProfilePreferred row for a range it never
        // uses. A weapon that can attack now keeps the Role's own range; otherwise the range goes through AiRangeRules
        // (batch 15 step 2, AI-038: a fixed-range casting profile on a melee routine, or with nothing to use at range,
        // reports its reach).
        int Preferred()
        {
            int rolePreferred = AIProfile.HasUsableRangedWeapon(npc)
                ? (npc.aiProfile != null && npc.aiProfile.Movement != null ? npc.aiProfile.Movement.PreferredRangeSquares : 0)
                : AiRangeRules.ProfilePreferredRange(npc, npc.aiProfile);
            return rolePreferred > 0
                ? Mathf.Max(1, DND35.AI.Personality.AiBlend.PreferredRange(npc, rolePreferred,
                    DND35.AI.Personality.AiBlend.IsRangedOrCastingRole(npc.aiProfile)))
                : 0;
        }
        if (weapon != null && weapon.WeaponCat == WeaponCategory.Ranged && weapon.RangeIncrement > 0)
        {
            int max = RangeCalculator.GetMaxRangeSquares(weapon.RangeIncrement, weapon.IsThrown);
            int preferred = Preferred();
            return preferred > 0 ? Mathf.Min(preferred, max) : max;
        }
        bool fightsFromRange = npc.aiProfile != null
            && (npc.aiProfile.CombatStyle == CombatStyle.Ranged || npc.aiProfile.IsCastingProfile);
        if (allowThrow && fightsFromRange && weapon != null && weapon.RangeIncrement > 0
            && GameManager.IsThrowableWeapon(weapon, meleeOnly: true))
        {
            int max = RangeCalculator.GetMaxRangeSquares(weapon.RangeIncrement, true);
            int preferred = Preferred();
            return preferred > 0 ? Mathf.Min(preferred, max) : max;
        }

        return AiRangeRules.ReachSquares(npc);
    }

    private static IEnumerator Attack(GameManager gm, CharacterController npc, CharacterController target, ActionOutcome outcome)
    {
        string id = npc.Actions != null && npc.Actions.HasFullRoundAction ? ActionIds.FullAttack : ActionIds.Attack;
        yield return gm.RunAIAction(ActionContext.For(id, npc, ActorSource.AI, target), outcome);
    }

    /// <summary>
    /// The catalog entry an alternative takes (its legality is read before it is tried): another target's attack (the
    /// attack entry; a full attack only when the full-round action is free, so the attack entry's answer covers both), the
    /// move of an approach, the withdraw, total defense.
    /// </summary>
    internal static string EntryOf(OutOfReachAlternative alternative)
    {
        switch (alternative)
        {
            case OutOfReachAlternative.AttackOtherTarget: return ActionIds.Attack;
            case OutOfReachAlternative.PreferredRange:
            case OutOfReachAlternative.Approach: return ActionIds.Move;
            case OutOfReachAlternative.Withdraw: return ActionIds.Withdraw;
            case OutOfReachAlternative.TotalDefense: return ActionIds.TotalDefense;
            default: return null;
        }
    }

    private static bool Over(GameManager gm, CharacterController npc)
        => gm.CurrentPhase == GameManager.TurnPhase.CombatOver || npc.Stats == null || !npc.CanTakeTurnActions();
}
