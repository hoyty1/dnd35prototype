using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// D&D 3.5e Confused turn controller.
/// Rolls d% once at turn start and executes the corresponding forced behavior. A prone creature stands up first when
/// its roll lets it act or move (D5, delegated RAW reading, batch 13 step 12, revised 2026-10-29 in its review; CMB-074):
/// on "attack the nearest creature" when it cannot already attack that creature as it lies, and on "flee" (its top speed
/// starts with standing up, as a frightened creature's flight does, D15), here for NPCs and the PC's forced turn alike;
/// and on "act normally" in the turn it then takes (the AI turn's own stand-up; a PC chooses for itself). It stays prone
/// on "babble". On "attack the caster" it does not stand yet: a caster out of reach still makes it attack itself (AI-043,
/// not RAW); when AI-043's close-with-the-caster fix lands, a prone creature stands first there too.
/// </summary>
public sealed class ConfusedBehaviorController
{
    public enum ConfusedTurnMode
    {
        ActNormally,
        AttackCasterOrSelf,
        Babble,
        FleeFromCaster,
        AttackNearestCreature
    }

    public sealed class ConfusedTurnDecision
    {
        public int Roll;
        public ConfusedTurnMode Mode;
        public CharacterController CasterSource;
        public CharacterController PreferredTarget;
    }

    public bool TryRollDecision(GameManager gameManager, CharacterController actor, out ConfusedTurnDecision decision)
    {
        decision = null;
        if (gameManager == null || actor == null || actor.Stats == null)
            return false;

        if (!actor.HasCondition(CombatConditionType.Confused))
            return false;

        int roll = DiceRoller.D100(); // d%
        CharacterController caster = ResolveConfusionSource(gameManager, actor);

        var resolved = new ConfusedTurnDecision
        {
            Roll = roll,
            CasterSource = caster,
            Mode = ResolveMode(roll)
        };

        switch (resolved.Mode)
        {
            case ConfusedTurnMode.AttackCasterOrSelf:
                resolved.PreferredTarget = caster;
                break;
            case ConfusedTurnMode.AttackNearestCreature:
                resolved.PreferredTarget = FindNearestCreature(gameManager, actor, excludeSelf: true);
                break;
        }

        decision = resolved;
        return true;
    }

    public IEnumerator ExecuteDecision(GameManager gameManager, CharacterController actor, ConfusedTurnDecision decision)
    {
        if (gameManager == null || actor == null || actor.Stats == null || decision == null)
            yield break;

        string actorName = actor.Stats.CharacterName;
        string casterName = decision.CasterSource != null && decision.CasterSource.Stats != null
            ? decision.CasterSource.Stats.CharacterName
            : "the confusion source";

        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} is confused (d% {decision.Roll:00})."));

        switch (decision.Mode)
        {
            case ConfusedTurnMode.ActNormally:
                gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} fights through confusion and acts normally."));
                yield break;

            case ConfusedTurnMode.Babble:
                gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} babbles incoherently and does nothing."));
                yield return CombatPacing.Wait(0.35f);
                yield break;

            case ConfusedTurnMode.AttackCasterOrSelf:
            {
                bool casterThere = decision.PreferredTarget != null
                    && decision.PreferredTarget.Stats != null
                    && !decision.PreferredTarget.Stats.IsDead;
                // No attack left to declare (AiLegal.CanAttackNow: the attack entry's legality, e.g. a nauseated creature
                // is unable to attack, PHB p.310; batch 14 step 10, AI-080): no attack on the caster and no self-attack.
                // PHB p.212 has it close with the caster then; that move is AI-043's fix, as for the out-of-reach caster.
                if (!AiLegal.CanAttackNow(actor, gameManager))
                {
                    gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} lashes out at {PartyLog.Who(decision.CasterSource, casterName)} but cannot attack this turn."));
                    yield break;
                }
                // The AI attack guard (batch 13 step 5, D1), melee reach for a throwable weapon (C1).
                Legality onCaster = casterThere
                    ? AiAttackGuard.Check(actor, decision.PreferredTarget, allowThrow: false)
                    : Legality.Refused(LegalityBar.Reach, "no confusion source");
                // A prone shooter whose bow the prone rule bars (the guard's Condition bar: a prone attacker shoots only a
                // crossbow or shuriken, PHB p.151, R1, CMB-196) stands up first, with its move action and the attacks of
                // opportunity standing provokes, as the AttackNearestCreature branch does (D5), then attacks the caster
                // with the standard action left. The catalog's stand-up entry, the PC button's rule.
                if (casterThere && onCaster.Bar == LegalityBar.Condition && actor.HasCondition(CombatConditionType.Prone)
                    && !actor.IsGrappling() && HasAnyMoveAction(actor))
                {
                    yield return gameManager.StartCoroutine(gameManager.TryStandUpFromProneForAI(actor));
                    if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                        yield break; // dropped by an attack of opportunity while standing up
                    if (decision.PreferredTarget.Stats == null || decision.PreferredTarget.Stats.IsDead || !AiLegal.CanAttackNow(actor, gameManager))
                    {
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} stands up but cannot attack {PartyLog.Who(decision.CasterSource, casterName)} this turn."));
                        yield break;
                    }
                    onCaster = AiAttackGuard.Check(actor, decision.PreferredTarget, allowThrow: false);
                }
                if (onCaster.Ok)
                {
                    gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} lashes out at the confusion source ({PartyLog.Who(decision.CasterSource, casterName)})!"));
                    yield return gameManager.StartCoroutine(gameManager.NPCPerformAttackForAI(actor, decision.PreferredTarget));
                    yield break;
                }

                // The self-attack (AI-043, not RAW: PHB p.212 has the creature close with the caster) keeps its old trigger,
                // the caster out of reach or range; another refusal (a Resilient Sphere, a known failed ward save, no
                // ammunition) is no attack at all.
                if (onCaster.Bar == LegalityBar.Reach || onCaster.Bar == LegalityBar.Range)
                    yield return ResolveSelfAttack(actor, gameManager, $"🌀 {PartyLog.Who(actor, actorName)} cannot reach {PartyLog.Who(decision.CasterSource, casterName)} and attacks itself in confusion!");
                else
                    gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} lashes out at {PartyLog.Who(decision.CasterSource, casterName)} but cannot attack: {onCaster.Reason}."));
                yield break;
            }

            case ConfusedTurnMode.FleeFromCaster:
                {
                    Vector2Int fleeAnchor = decision.CasterSource != null ? decision.CasterSource.GridPosition : actor.GridPosition;
                    bool moved = false;

                    // A prone creature flees at its top possible speed (PHB p.212): it stands up first (a move action that
                    // provokes, PHB p.143), then flees with the action left (D5 as revised 2026-10-29; D15 reads a
                    // frightened creature's flight the same way). The catalog's stand-up entry, the PC button's rule.
                    if (actor.HasCondition(CombatConditionType.Prone) && !actor.IsGrappling() && HasAnyMoveAction(actor))
                    {
                        yield return gameManager.StartCoroutine(gameManager.TryStandUpFromProneForAI(actor));
                        if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                            yield break; // dropped by an attack of opportunity while standing up
                    }
                    if (HasAnyMoveAction(actor))
                    {
                        SquareCell fleeCell = FindBestMovementCell(gameManager, actor, fleeAnchor, maximizeDistance: true);
                        if (fleeCell != null && fleeCell.Coords != actor.GridPosition)
                        {
                            // The line shows once the move starts (spent before the first step, D3), never for a refused one.
                            var fleeMove = new MoveAttempt();
                            yield return gameManager.StartCoroutine(gameManager.MoveCharacterAlongComputedPathForAI(
                                ConfusedMove(gameManager, actor, fleeCell.Coords, fleeMove)
                                    .LoggingOnStart(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} panics and flees from {PartyLog.Who(decision.CasterSource, casterName)}!"))));
                            if (!fleeMove.Refused) // a refused move spends nothing (D3); the executor spent this one first
                                moved = true;
                        }
                    }

                    if (!moved)
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} tries to flee from {PartyLog.Who(decision.CasterSource, casterName)} but cannot move."));

                    yield return CombatPacing.Wait(0.25f);
                    yield break;
                }

            case ConfusedTurnMode.AttackNearestCreature:
                {
                    CharacterController target = decision.PreferredTarget;
                    if (target == null || target.Stats == null || target.Stats.IsDead)
                    {
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} finds no creature to attack and babbles incoherently."));
                        yield break;
                    }

                    // Barred from attacking it wherever it stands: it cannot carry the action out, so it does nothing but
                    // babble (PHB p.212; DR37), and a prone one does not stand up for it first.
                    if (IsBarredWhereverItStands(actor, target))
                    {
                        yield return BabbleAtBarredTarget(gameManager, PartyLog.Who(actor, actorName), target);
                        yield break;
                    }

                    // A prone creature that must attack the nearest creature and cannot already attack it as it lies stands up
                    // first, with its move action and the attacks of opportunity standing provokes (CMB-074; D5, a delegated RAW
                    // reading of PHB p.212, which is silent on prone: the roll lets it act, and a prone creature takes no
                    // ordinary movement, PHB p.142-143). "Cannot attack as it lies": the AI attack guard refuses the target, or
                    // the weapon is a ranged one other than a crossbow or shuriken, which a prone attacker cannot use (PHB
                    // p.151, R1; the attack itself refuses it, CMB-196). The catalog's stand-up entry, the PC button's rule.
                    if (actor.HasCondition(CombatConditionType.Prone) && !actor.IsGrappling()
                        && (!AiAttackGuard.Passes(actor, target, allowThrow: false) || ProneBarsMainWeapon(actor)))
                    {
                        yield return gameManager.StartCoroutine(gameManager.TryStandUpFromProneForAI(actor));
                        if (gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver || !actor.CanTakeTurnActions())
                            yield break; // dropped by an attack of opportunity while standing up
                    }

                    // Barred by its own state now: prone still, or the move action its crossbow needed went into standing up.
                    Legality onNearest = AiAttackGuard.Check(actor, target, allowThrow: false);
                    if (!onNearest.Ok && !IsBarOfPlace(onNearest.Bar))
                    {
                        yield return BabbleAtBarredTarget(gameManager, PartyLog.Who(actor, actorName), target);
                        yield break;
                    }

                    bool approachRefused = false;
                    if (!SquareAttackRules.InWeaponRange(actor, target) && HasAnyMoveAction(actor))
                    {
                        SquareCell approach = ApproachCell(gameManager, actor, target);
                        if (approach == null)
                            approachRefused = !AIService.PlaceToGo(actor, target).HasValue;
                        else if (approach.Coords != actor.GridPosition)
                        {
                            var approachMove = new MoveAttempt();
                            yield return gameManager.StartCoroutine(gameManager.MoveCharacterAlongComputedPathForAI(ConfusedMove(gameManager, actor, approach.Coords, approachMove)));
                            if (!actor.CanTakeTurnActions())
                                yield break; // dropped by an AoO while moving (CMB-073)
                            approachRefused = approachMove.Refused; // refused before its first step: nothing moved or spent (D3)
                        }
                    }

                    // The AI attack guard (batch 13 step 5, D1; C1: melee reach), and an attack action left (the attack entry's
                    // legality, AiLegal.CanAttackNow; batch 14 step 10, AI-080): a creature that stood up and then closed in
                    // with its converted standard action, or a nauseated one, declares no attack (PHB p.139, p.143, p.310).
                    if (AiAttackGuard.Passes(actor, target, allowThrow: false) && AiLegal.CanAttackNow(actor, gameManager))
                    {
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} attacks the nearest creature ({PartyLog.Who(target)})!"));
                        yield return gameManager.StartCoroutine(gameManager.NPCPerformAttackForAI(actor, target));
                    }
                    else if (approachRefused)
                    {
                        // No move line for a move that never started (batch 13 step 10), or one with nowhere to go.
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} cannot reach {PartyLog.Who(target)} this turn."));
                    }
                    else
                    {
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor, actorName)} stumbles toward {PartyLog.Who(target)} but cannot attack this turn."));
                    }

                    yield break;
                }
        }
    }

    /// <summary>
    /// Whether no move and no standing up lets <paramref name="actor"/> attack <paramref name="target"/>: its charm, a ward its
    /// save failed against, a sphere, a hold, no ammunition.
    /// </summary>
    private static bool IsBarredWhereverItStands(CharacterController actor, CharacterController target)
    {
        AttackIntent intent = AiAttackGuard.IntentFor(actor, target, allowThrow: false);
        Legality onTarget = AiAttackGuard.CheckTarget(actor, target, intent);
        return onTarget.Ok ? !AiAttackGuard.CheckWeapon(actor, intent).Ok : !IsBarOfPlace(onTarget.Bar);
    }

    /// <summary>A bar that moving can lift.</summary>
    private static bool IsBarOfPlace(LegalityBar bar)
        => bar == LegalityBar.Reach || bar == LegalityBar.Range || bar == LegalityBar.Terrain;

    private static IEnumerator BabbleAtBarredTarget(GameManager gameManager, string actorName, CharacterController target)
    {
        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{actorName} cannot attack the nearest creature ({PartyLog.Who(target)}) and babbles incoherently."));
        yield return CombatPacing.Wait(0.35f);
    }

    private static ConfusedTurnMode ResolveMode(int roll)
    {
        if (roll <= 10) return ConfusedTurnMode.AttackCasterOrSelf;
        if (roll <= 20) return ConfusedTurnMode.ActNormally;
        if (roll <= 50) return ConfusedTurnMode.Babble;
        if (roll <= 70) return ConfusedTurnMode.FleeFromCaster;
        return ConfusedTurnMode.AttackNearestCreature;
    }

    private static CharacterController ResolveConfusionSource(GameManager gameManager, CharacterController actor)
    {
        if (gameManager == null || actor == null)
            return null;

        List<ConditionService.ActiveCondition> active = gameManager.GetActiveConditions(actor);
        if (active != null)
        {
            for (int i = 0; i < active.Count; i++)
            {
                ConditionService.ActiveCondition condition = active[i];
                if (condition == null)
                    continue;
                if (ConditionRules.Normalize(condition.Type) != CombatConditionType.Confused)
                    continue;

                if (condition.Source != null && condition.Source.Stats != null && !condition.Source.Stats.IsDead)
                    return condition.Source;

                if (!string.IsNullOrWhiteSpace(condition.SourceName))
                {
                    CharacterController sourceByName = FindCharacterByName(gameManager, condition.SourceName);
                    if (sourceByName != null)
                        return sourceByName;
                }
            }
        }

        return FindNearestCreature(gameManager, actor, excludeSelf: true);
    }

    private static CharacterController FindCharacterByName(GameManager gameManager, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(sourceName))
            return null;

        List<CharacterController> all = gameManager.GetCombatantsForRules();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;

            if (string.Equals(c.Stats.CharacterName, sourceName, System.StringComparison.Ordinal))
                return c;
        }

        return null;
    }

    /// <summary>
    /// The nearest creature <paramref name="actor"/> has noticed, whatever it is to it (PHB p.212; DR37, delegated RAW reading; AI-050):
    /// a warded, charming or friendly one is not passed over for the next (the attack then fails, and it only babbles). One it
    /// does not see counts where it remembers it; of two as near, one it sees or has located since its last turn comes before one it only
    /// remembers (then the first in list order, GRID-030).
    /// </summary>
    private static CharacterController FindNearestCreature(GameManager gameManager, CharacterController actor, bool excludeSelf)
    {
        List<CharacterController> all = gameManager.GetCombatantsForRules();
        CharacterController best = null;
        (int Distance, int Vague) nearest = (int.MaxValue, int.MaxValue);
        LastKnownPositionTracker tracker = actor.GetComponent<LastKnownPositionTracker>();

        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (excludeSelf && candidate == actor)
                continue;
            if (!AiTargetFilter.Notices(actor, candidate))
                continue;

            // Anchor to anchor (GRID-030), with DR10's vertical term across heights (batch 16 step 4; 0 on the ground).
            int distance = DND35.AI.Valuation.TargetNumbers.BelievedDistanceSquares(actor, candidate);
            bool located = DND35.AI.Valuation.TargetNumbers.LocatesTruly(actor, candidate) || (tracker != null && tracker.IsPinpointedThisRound(candidate));
            var rank = (distance, located ? 0 : 1);
            if (rank.CompareTo(nearest) < 0)
            {
                nearest = rank;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// The square <paramref name="actor"/> closes in to: toward where it noticed <paramref name="target"/> (batch 17 step 6b; the attack
    /// then finds it there or not). Null when it has no idea where that is, as in the dark that blinds it (step 18).
    /// </summary>
    internal static SquareCell ApproachCell(GameManager gameManager, CharacterController actor, CharacterController target)
        => AIService.PlaceToGo(actor, target) is Vector2Int place ? FindBestMovementCell(gameManager, actor, place, maximizeDistance: false) : null;

    private static SquareCell FindBestMovementCell(GameManager gameManager, CharacterController actor, Vector2Int anchor, bool maximizeDistance)
    {
        if (gameManager == null || gameManager.Grid == null || actor == null || actor.Stats == null)
            return null;

        int moveRange = gameManager.GetCurrentMoveRangeSquares(actor);
        List<SquareCell> candidates = gameManager.Grid.GetCellsInRange(actor.GridPosition, Mathf.Max(0, moveRange));
        SquareCell best = null;
        int bestDistance = maximizeDistance ? int.MinValue : int.MaxValue;

        for (int i = 0; i < candidates.Count; i++)
        {
            SquareCell cell = candidates[i];
            if (cell == null)
                continue;

            if (!gameManager.Grid.CanPlaceCreature(cell.Coords, actor.GetVisualSquaresOccupied(), actor))
                continue;

            int dist = SquareGridUtils.GetDistance(cell.Coords, anchor);
            if (maximizeDistance)
            {
                if (dist > bestDistance)
                {
                    bestDistance = dist;
                    best = cell;
                }
            }
            else
            {
                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    best = cell;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Whether <paramref name="actor"/>'s main weapon is a ranged one a prone attacker cannot use (PHB p.151, Table 8-5 note
    /// 3: every ranged weapon but a crossbow or shuriken; R1, CMB-196), read whether or not the actor is prone now. The
    /// same rule as the attack itself (CharacterController.IsRangedWeaponUsableProne, which CanAttackWithWeapon applies).
    /// Also read by the AI's prone start (AIService.PlannedActionWorksProne, batch 14 step 13).
    /// </summary>
    internal static bool ProneBarsMainWeapon(CharacterController actor)
    {
        ItemData weapon = actor != null ? actor.GetEquippedMainWeapon() : null;
        return weapon != null && weapon.WeaponCat == WeaponCategory.Ranged && !CharacterController.IsRangedWeaponUsableProne(weapon);
    }

    private static bool HasAnyMoveAction(CharacterController actor)
    {
        if (actor == null || actor.Actions == null)
            return false;

        return actor.Actions.HasMoveAction || actor.Actions.CanConvertStandardToMove;
    }

    /// <summary>
    /// A confused creature's move (batch 13 step 9): the move executor spends the move action, or converts the standard
    /// action, before the first step (D3, batch 13 step 10). A refused move (no path, or the shared legality) spends
    /// nothing, and the controller goes on to its next choice.
    /// </summary>
    private static MoveRequest ConfusedMove(GameManager gameManager, CharacterController actor, Vector2Int destination, MoveAttempt attempt)
        => MoveRequest.ForAI(actor, destination, gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, attempt)
            .ConvertingStandard();

    private static IEnumerator ResolveSelfAttack(CharacterController actor, GameManager gameManager, string log)
    {
        if (actor == null || actor.Stats == null)
            yield break;

        // Hitting itself is an attack, a standard action: a nauseated creature (a single move action) or a pinned one
        // (escape only, PHB p.156) cannot make it (batch 12 step 7: both now reach the confusion roll, decision D4).
        if (actor.IsPinned() || actor.Actions == null || !actor.CommitStandardAction())
        {
            gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(actor)} flails in confusion but cannot attack this turn."));
            yield return CombatPacing.Wait(0.25f);
            yield break;
        }

        gameManager.CombatUI?.ShowCombatLog(log);

        int raw = Mathf.Max(1, actor.Stats.RollDamage());
        var packet = new DamagePacket
        {
            RawDamage = raw,
            Types = new HashSet<DamageType> { DamageType.Bludgeoning },
            AttackTags = DamageBypassTag.Bludgeoning,
            IsRanged = false,
            IsNonlethal = false,
            Source = AttackSource.Other,
            SourceName = "Confusion"
        };

        int hpBefore = actor.Stats.CurrentHP;
        DamageResolutionResult result = actor.Stats.ApplyIncomingDamage(raw, packet);
        int hpAfter = actor.Stats.CurrentHP;

        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🩸", $"{PartyLog.Who(actor)} hits itself for {result.FinalDamage} damage{PartyLog.Hp(actor, $" ({hpBefore} → {hpAfter} HP)")}."));

        yield return CombatPacing.Wait(0.35f);
    }
}
