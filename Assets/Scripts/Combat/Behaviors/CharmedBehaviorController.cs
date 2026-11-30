using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// D&D 3.5e Charmed behavior controller.
/// Charmed creatures treat the caster as a trusted ally, avoid attacking them,
/// and attempt to help (including healing) when possible.
/// </summary>
public sealed class CharmedBehaviorController
{
    public sealed class CharmedTurnDecision
    {
        public CharacterController CasterSource;
        public ConditionService.ActiveCondition Condition;
        public CharmedConditionData CharmData;
    }

    public bool TryBuildDecision(GameManager gameManager, CharacterController actor, out CharmedTurnDecision decision)
    {
        decision = null;
        if (gameManager == null || actor == null || actor.Stats == null || actor.Stats.IsDead)
            return false;

        if (!actor.HasCondition(CombatConditionType.Charmed))
            return false;

        List<ConditionService.ActiveCondition> active = gameManager.GetActiveConditions(actor);
        if (active == null || active.Count == 0)
            return false;

        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Charmed)
                continue;

            CharacterController source = condition.Source;
            CharmedConditionData data = condition.Data as CharmedConditionData;
            if (data != null)
            {
                data.RefreshRemainingRounds(condition.RemainingRounds);
                if (source == null)
                    source = data.Caster;
            }

            if (source == null && !string.IsNullOrWhiteSpace(condition.SourceName))
                source = FindCharacterByName(gameManager, condition.SourceName);

            decision = new CharmedTurnDecision
            {
                CasterSource = source,
                Condition = condition,
                CharmData = data
            };
            return true;
        }

        return false;
    }

    public IEnumerator ExecuteDecision(GameManager gameManager, CharacterController actor, CharmedTurnDecision decision)
    {
        if (gameManager == null || actor == null || actor.Stats == null || decision == null)
            yield break;

        CharacterController caster = decision.CasterSource;
        if (caster == null || caster.Stats == null || caster.Stats.IsDead)
        {
            gameManager.RemoveCondition(actor, CombatConditionType.Charmed);
            yield break;
        }

        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("💞", $"{actor.Stats.CharacterName} is charmed by {caster.Stats.CharacterName} and will not attack them."));

        bool casterInjured = caster.Stats.CurrentHP < caster.Stats.TotalMaxHP;
        if (casterInjured)
        {
            // Try healing spell first.
            if (TryGetBestHealingSpell(actor, caster, out SpellData healingSpell))
            {
                int distance = actor.GetMinimumDistanceToTarget(caster, chebyshev: true);
                if (distance > 1 && HasAnyMoveAction(actor)
                    && TryFindCellAdjacentToCaster(gameManager, actor, caster, out Vector2Int adjacentCell))
                {
                    // Wait for the move: it can provoke AoOs that drop the actor (CMB-073).
                    var healMove = new MoveAttempt();
                    yield return gameManager.StartCoroutine(gameManager.MoveCharacterAlongComputedPathForAI(CharmedMove(gameManager, actor, adjacentCell, healMove)));
                    if (!actor.CanTakeTurnActions())
                        yield break;
                    yield return CombatPacing.Wait(0.35f);
                }

                if (actor.GetMinimumDistanceToTarget(caster, chebyshev: true) <= 1 && actor.Actions.HasStandardAction)
                {
                    if (gameManager.TryNPCPerformSpellCastForAI(actor, caster, healingSpell))
                    {
                        gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💚", $"{actor.Stats.CharacterName} uses {healingSpell.Name} to aid {caster.Stats.CharacterName}."));
                        yield break;
                    }
                }
            }

            // Then a healing potion, administered to an unconscious charmer (DMG p.229: a full-round action; ITM-070; delegated
            // RAW reading 2026-10-29: a conscious charmer drinks its own), moving next to the caster first if needed.
            bool administers = caster.IsUnconscious && !caster.IsDead && HasHealingConsumable(actor);
            if (administers
                && actor.GetMinimumDistanceToTarget(caster, chebyshev: true) > 1
                && actor.Actions.HasStandardAction
                && HasAnyMoveAction(actor)
                && TryFindCellAdjacentToCaster(gameManager, actor, caster, out Vector2Int consumableCell))
            {
                var consumableMove = new MoveAttempt();
                yield return gameManager.StartCoroutine(gameManager.MoveCharacterAlongComputedPathForAI(CharmedMove(gameManager, actor, consumableCell, consumableMove)));
                if (!actor.CanTakeTurnActions())
                    yield break;
            }

            if (administers)
            {
                bool acted = false;
                yield return gameManager.StartCoroutine(AdministerHealingPotion(gameManager, actor, caster, result => acted = result));
                if (acted)
                {
                    yield return CombatPacing.Wait(0.35f);
                    yield break;
                }
            }
        }

        CharacterController hostileToCaster = FindNearestEnemyOfCaster(gameManager, actor, caster);
        if (hostileToCaster == null)
        {
            gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("💞", $"{actor.Stats.CharacterName} stays near {caster.Stats.CharacterName}."));
            yield return CombatPacing.Wait(0.25f);
            yield break;
        }

        if (!actor.IsTargetInCurrentWeaponRange(hostileToCaster) && HasAnyMoveAction(actor)
            && TryFindCellTowardTarget(gameManager, actor, hostileToCaster, out Vector2Int approachCell))
        {
            var approachMove = new MoveAttempt();
            yield return gameManager.StartCoroutine(gameManager.MoveCharacterAlongComputedPathForAI(CharmedMove(gameManager, actor, approachCell, approachMove)));
            if (!actor.CanTakeTurnActions())
                yield break;
            yield return CombatPacing.Wait(0.35f);
        }

        // Only an attack the AI attack guard allows (batch 13 step 5, D1: reach, range, ammunition; C1: melee reach for a
        // throwable weapon, as before step 5), with an attack left to declare (the attack entry's legality,
        // AiLegal.CanAttackNow; batch 14 step 10, AI-080).
        if (AiLegal.CanAttackNow(actor, gameManager) && AiAttackGuard.Passes(actor, hostileToCaster, allowThrow: false))
            yield return gameManager.StartCoroutine(gameManager.NPCPerformAttackForAI(actor, hostileToCaster));
    }

    /// <summary>The prepared spell that cures <paramref name="recipient"/> most: a cure, or an inflict spell for an undead (SpellDiceRules.Heals, SPL-005).</summary>
    private static bool TryGetBestHealingSpell(CharacterController actor, CharacterController recipient, out SpellData healingSpell)
    {
        healingSpell = null;
        if (actor == null || actor.Stats == null || !actor.Stats.IsSpellcaster)
            return false;

        SpellcastingComponent spellcasting = actor.Spellcasting;
        if (spellcasting == null || !spellcasting.CanCastSpells)
            return false;

        List<SpellData> castable = spellcasting.GetCastablePreparedSpells();
        if (castable == null || castable.Count == 0)
            return false;

        int bestPower = int.MinValue;
        for (int i = 0; i < castable.Count; i++)
        {
            SpellData candidate = castable[i];
            if (candidate == null || !SpellDiceRules.Heals(candidate, recipient != null ? recipient.Stats : null))
                continue;
            if (candidate.EffectType != SpellEffectType.Healing && candidate.Energy != SpellEnergy.Negative)
                continue;

            int score = SpellDiceRules.Effect(candidate, SpellDiceRules.CasterLevelFor(actor.Stats, candidate)).Maximum;
            if (score > bestPower)
            {
                bestPower = score;
                healingSpell = candidate;
            }
        }

        return healingSpell != null;
    }

    /// <summary>
    /// A charmed creature's potion for its unconscious charmer (batch 13 step 14, D7, ITM-070), through the catalog's item
    /// entries that PCs and NPCs share (RunAIAction): it retrieves the potion when it is not in hand (a move action that
    /// provokes, PHB p.141) and administers it when a full-round action is left (DMG p.229: a full-round action that
    /// provokes; the charmer, not the charmed creature, gets the effect; one potion of the stack is used). <paramref name="done"/>
    /// gets true when it took either action.
    /// </summary>
    private static IEnumerator AdministerHealingPotion(GameManager gameManager, CharacterController actor, CharacterController caster,
        System.Action<bool> done)
    {
        bool acted = false;
        int index = FindHealingConsumable(actor);
        Inventory inventory = actor.InventoryComp != null ? actor.InventoryComp.CharacterInventory : null;
        // A healing potion's positive energy would harm an undead charmer and does nothing to a construct (PHB p.215; R11,
        // batch 15 step 13): the charmed creature gives it none.
        if (caster == null || index < 0 || inventory == null || actor.GetMinimumDistanceToTarget(caster, chebyshev: true) > 1
            || SpellDiceRules.PositiveEnergyOutcome(caster.Stats) != SpellEnergyOutcome.Normal)
        {
            done(false);
            yield break;
        }

        ItemData potion = inventory.GeneralSlots[index];
        if (!actor.IsHoldingRetrievedItem(potion))
        {
            ActionContext retrieve = ActionContext.For(ActionIds.RetrieveItem, actor, ActorSource.AI);
            retrieve.Item = potion;
            retrieve.InventoryIndex = index;
            var retrieved = new ActionOutcome();
            yield return gameManager.RunAIAction(retrieve, retrieved);
            acted = retrieved.Performed;
            if (!retrieved.Performed || !actor.CanTakeTurnActions())
            {
                done(acted);
                yield break;
            }
        }

        if (actor.Actions.HasFullRoundAction && actor.IsHoldingRetrievedItem(potion))
        {
            ActionContext administer = ActionContext.For(ActionIds.UseItem, actor, ActorSource.AI, caster);
            administer.Item = potion;
            administer.InventoryIndex = index;
            administer.Variant = ItemUseRules.VariantAdminister;
            var given = new ActionOutcome();
            yield return gameManager.RunAIAction(administer, given);
            acted |= given.Performed;
        }

        done(acted);
    }

    /// <summary>The pack index of <paramref name="actor"/>'s first healing potion, or -1.</summary>
    private static int FindHealingConsumable(CharacterController actor)
    {
        InventoryComponent invComp = actor != null ? actor.InventoryComp : null;
        Inventory inventory = invComp != null ? invComp.CharacterInventory : null;
        if (inventory == null || inventory.GeneralSlots == null)
            return -1;
        for (int i = 0; i < inventory.GeneralSlots.Length; i++)
            if (IsHealingConsumable(inventory.GeneralSlots[i]))
                return i;
        return -1;
    }

    private static bool HasHealingConsumable(CharacterController actor)
    {
        InventoryComponent invComp = actor != null ? actor.InventoryComp : null;
        Inventory inventory = invComp != null ? invComp.CharacterInventory : null;
        if (inventory == null || inventory.GeneralSlots == null)
            return false;

        for (int i = 0; i < inventory.GeneralSlots.Length; i++)
        {
            if (IsHealingConsumable(inventory.GeneralSlots[i]))
                return true;
        }

        return false;
    }

    private static bool IsHealingConsumable(ItemData item)
    {
        if (item == null || !item.IsConsumable)
            return false;

        // A potion only: only a potion or oil can be administered to an unconscious creature (DMG p.229); a scroll, wand
        // or staff is the user's own spell completion or spell trigger use (DMG p.213).
        if (item.IsScroll || item.IsWand || item.IsStaff)
            return false;

        if (item.ConsumableEffect == ConsumableEffectType.HealHP)
            return true;

        if (item.HealAmount > 0 || (item.HealDiceCount > 0 && item.HealDiceSides > 0))
            return true;

        if (item.ConsumableEffect == ConsumableEffectType.SpellEffect)
        {
            string spellName = item.ConsumableSpellName;
            return !string.IsNullOrWhiteSpace(spellName)
                && spellName.ToLowerInvariant().Contains("cure");
        }

        return false;
    }

    private static bool TryFindCellAdjacentToCaster(GameManager gameManager, CharacterController actor, CharacterController caster, out Vector2Int destination)
    {
        destination = actor != null ? actor.GridPosition : Vector2Int.zero;
        if (gameManager == null || actor == null || caster == null)
            return false;

        // No movement budget (prone, webbed or grappling, PHB p.156): FindPath would still allow one square.
        int moveRange = gameManager.GetCurrentMoveRangeSquares(actor);
        if (moveRange <= 0)
            return false;

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(caster.GridPosition);
        Vector2Int best = actor.GridPosition;
        int bestDistance = int.MaxValue;

        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int candidate = neighbors[i];
            if (candidate == actor.GridPosition)
                continue;

            if (gameManager.Grid == null || !gameManager.Grid.CanPlaceCreature(candidate, actor.GetVisualSquaresOccupied(), actor))
                continue;

            AoOPathResult pathResult = gameManager.FindPath(actor, candidate, avoidThreats: false, maxRangeOverride: moveRange);
            if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                continue;

            int distance = SquareGridUtils.GetDistance(candidate, caster.GridPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        if (best == actor.GridPosition)
            return false;

        destination = best;
        return true;
    }

    private static bool TryFindCellTowardTarget(GameManager gameManager, CharacterController actor, CharacterController target, out Vector2Int destination)
    {
        destination = actor != null ? actor.GridPosition : Vector2Int.zero;
        if (gameManager == null || actor == null || target == null)
            return false;

        int moveRange = gameManager.GetCurrentMoveRangeSquares(actor);
        List<SquareCell> moveCells = gameManager.Grid != null
            ? gameManager.Grid.GetCellsInRange(actor.GridPosition, moveRange)
            : null;

        if (moveCells == null || moveCells.Count == 0)
            return false;

        Vector2Int best = actor.GridPosition;
        int bestDistance = SquareGridUtils.GetDistance(actor.GridPosition, target.GridPosition);

        for (int i = 0; i < moveCells.Count; i++)
        {
            SquareCell cell = moveCells[i];
            if (cell == null || cell.Coords == actor.GridPosition)
                continue;

            if (gameManager.Grid == null || !gameManager.Grid.CanPlaceCreature(cell.Coords, actor.GetVisualSquaresOccupied(), actor))
                continue;

            AoOPathResult pathResult = gameManager.FindPath(actor, cell.Coords, avoidThreats: false, maxRangeOverride: moveRange);
            if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                continue;

            int distance = SquareGridUtils.GetDistance(cell.Coords, target.GridPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = cell.Coords;
            }
        }

        if (best == actor.GridPosition)
            return false;

        destination = best;
        return true;
    }

    private static CharacterController FindNearestEnemyOfCaster(GameManager gameManager, CharacterController actor, CharacterController caster)
    {
        if (gameManager == null || actor == null || caster == null)
            return null;

        List<CharacterController> all = gameManager.GetAllCharactersForAI();
        CharacterController best = null;
        int bestDistance = int.MaxValue;

        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate == actor || candidate == caster || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (!gameManager.IsEnemyTeamForAI(caster, candidate))
                continue;

            int distance = SquareGridUtils.GetDistance(actor.GridPosition, candidate.GridPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private static CharacterController FindCharacterByName(GameManager gameManager, string characterName)
    {
        if (gameManager == null || string.IsNullOrWhiteSpace(characterName))
            return null;

        List<CharacterController> all = gameManager.GetAllCharactersForAI();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (string.Equals(candidate.Stats.CharacterName, characterName, System.StringComparison.Ordinal))
                return candidate;
        }

        return null;
    }

    private static bool HasAnyMoveAction(CharacterController actor)
    {
        if (actor == null || actor.Actions == null)
            return false;

        return actor.Actions.HasMoveAction || actor.Actions.CanConvertStandardToMove;
    }

    /// <summary>
    /// A charmed creature's move (batch 13 step 9): the move executor spends the move action, or converts the standard
    /// action, before the first step (D3, batch 13 step 10). A refused move (no path, or the shared legality) spends
    /// nothing, and the controller goes on to its next choice.
    /// </summary>
    private static MoveRequest CharmedMove(GameManager gameManager, CharacterController actor, Vector2Int destination, MoveAttempt attempt)
        => MoveRequest.ForAI(actor, destination, gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, attempt)
            .ConvertingStandard();
}
