using System;
using System.Collections;
using System.Collections.Generic;
using DND35.Magic;
using DND35e.Identifiers;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Centralized combat flow orchestration service.
/// Owns attack execution pipelines, hit resolution helpers, and combat log generation.
/// </summary>
public class CombatFlowService : MonoBehaviour
{
    private GameManager _gameManager;

    public void Initialize(GameManager gameManager)
    {
        _gameManager = gameManager;
    }

    public void Cleanup()
    {
        _gameManager = null;
    }

    /// <summary>
    /// May <paramref name="actor"/> withdraw now: the shared movement legality (MovementService.CanStartMovement) for
    /// the withdraw it may take (a full-round withdraw, or a Restricted Withdraw when limited to a single action;
    /// PHB p.143-144; batch 12 step 22). The PC button, the AI and the compulsion controllers ask the same check.
    /// </summary>
    public bool CanPerformWithdraw(CharacterController actor, out string reason)
    {
        Legality legal = MovementService.CanStartMovement(actor, MovementService.WithdrawKindFor(actor));
        reason = legal.Ok ? string.Empty : legal.Reason;
        return legal.Ok;
    }

    // ===== Required extraction API (phase 2.1.6 contract) =====
    public CombatResult ExecuteAttack(CharacterController attacker, CharacterController target, int? attackBab = null, ItemData weaponOverride = null, RangeInfo rangeInfo = null, bool isOffHand = false)
    {
        if (attacker == null || target == null)
            return null;

        List<CharacterController> allCombatants = _gameManager != null
            ? _gameManager.Combat_GetAllCharacters()
            : new List<CharacterController>();

        bool isFlanking = CombatUtils.IsAttackerFlanking(attacker, target, allCombatants, out CharacterController flankPartner);
        int flankBonus = isFlanking ? CombatUtils.FlankingAttackBonus : 0;
        string partnerName = flankPartner != null && flankPartner.Stats != null ? flankPartner.Stats.CharacterName : string.Empty;

        CombatResult result = attacker.Attack(target, isFlanking, flankBonus, partnerName, rangeInfo, attackBab, weaponOverride, 0, isOffHand);
        return result;
    }

    public int RollAttack(int baseAttackBonus, int miscellaneousModifiers)
    {
        int dieRoll = DiceRoller.D20();
        return dieRoll + baseAttackBonus + miscellaneousModifiers;
    }

    public bool CheckHit(int attackTotal, int targetAc)
    {
        return attackTotal >= targetAc;
    }

    public int RollDamage(int diceCount, int diceSize, int flatBonus)
    {
        int total = flatBonus;
        for (int i = 0; i < Mathf.Max(1, diceCount); i++)
            total += UnityEngine.Random.Range(1, Mathf.Max(2, diceSize) + 1);
        return Mathf.Max(0, total);
    }

    public int ApplyDamage(CharacterController target, int damage)
    {
        if (target == null || target.Stats == null)
            return 0;

        int before = target.Stats.CurrentHP;
        target.Stats.TakeDamage(Mathf.Max(0, damage));
        return Mathf.Max(0, before - target.Stats.CurrentHP);
    }

    public bool CheckCritical(int dieRoll, int threatRangeMin = 20)
    {
        return dieRoll >= Mathf.Clamp(threatRangeMin, 2, 20);
    }

    public bool ConfirmCritical(int confirmationTotal, int targetAc)
    {
        return confirmationTotal >= targetAc;
    }

    public string GenerateCombatResult(CharacterController attacker, CombatResult result)
    {
        if (result == null)
            return string.Empty;

        string attackerName = attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "Attacker";
        string mode = result.AttackDamageMode == AttackDamageMode.Nonlethal ? "nonlethal" : "lethal";
        return $"🗡 {attackerName} attacks ({mode})\n{result.GetDetailedSummary()}";
    }

    // ===== Delegated GameManager combat flow =====
    /// <summary>The player's accepted click: <paramref name="target"/>, at the <paramref name="square"/> clicked when it does not see one there (GameManager.PickAttackAt).</summary>
    public void PerformPlayerAttack(CharacterController attacker, CharacterController target, AttackSquare? square = null)
    {
        if (_gameManager == null || attacker == null || target == null)
            return;

        // The one direct-attack gate (AttackLegality, batch 12 step 12), the same for PCs and NPCs: the Improved Grab hold bar
        // in every attack mode (MM p.310; delegated RAW reading 2026-10-14, CMB-163), the Resilient Sphere in either
        // direction (PHB p.258; creatures inside the same sphere attack each other normally, CMB-092) and a known failed
        // Sanctuary or Hide from Undead save (PHB p.274, p.241; D6). The target clicks and highlights check it first (reach
        // and range too); this keeps every caller of the PC attack entry on the same rule. Nothing is spent. It judges the
        // first step the executor would make, at the same square (batch 17 step 8), so an attack that would be refused there (a
        // throw that Solid Fog stops, PHB p.281; an unseen foe's square out of reach) ends no ward below.
        AttackIntent uiIntent = AttackIntent.ForUi(_gameManager, attacker);
        Legality legality = _gameManager.ClickLegality(_gameManager.PendingAttackRequest(attacker, target, square), out AttackAim aim);
        if (!legality.Ok)
        {
            _gameManager.CombatUI?.ShowCombatLog(!AttackSquare.IsFree(square) && ResilientSphereAreaEffect.DoesSphereBlockInteraction(attacker, target)
                ? CombatLogHelper.IceBlue("🔮", legality.Reason + ".")
                : CombatLogHelper.Warning("⚠", legality.Reason));
            _gameManager.Combat_ShowActionChoices();
            return;
        }

        // D&D 3.5e Sanctuary (PHB p.274): If the warded creature makes an attack, the spell ends.
        BreakProtectiveWardsOnAttack(attacker);

        _gameManager.Combat_SetSubPhase(GameManager.PlayerSubPhase.Animating);

        var allCombatants = _gameManager.Combat_GetAllCharacters();
        CharacterController flankPartner;
        // Of a foe it does not see the player is told the square only; the executor works out the flanking of whoever is struck.
        bool isFlanking = CombatUtils.IsAttackerFlanking(attacker, target, allCombatants, out flankPartner) && aim == null;
        int flankBonus = isFlanking ? CombatUtils.FlankingAttackBonus : 0;
        string partnerName = isFlanking && flankPartner != null ? flankPartner.Stats.CharacterName : string.Empty;

        if (_gameManager.CombatUI != null)
        {
            string flankIndicator = _gameManager.Combat_BuildFlankingIndicator(isFlanking, flankPartner);
            _gameManager.CombatUI.SetTurnIndicator($"{attacker.Stats.CharacterName} attacks {GameManager.AttackedText(attacker, target, aim)}{flankIndicator}");
        }

        RangeInfo rangeInfo = CalculateRangeInfo(attacker, target, uiIntent, aim != null && !aim.Random ? aim : null);
        if (uiIntent.ThrownSelected && rangeInfo != null)
        {
            Debug.Log($"[Attack][Thrown] {attacker.Stats.CharacterName} -> {target.Stats.CharacterName}: distance={rangeInfo.DistanceFeet} ft, increment={rangeInfo.IncrementNumber}, penalty={rangeInfo.Penalty}, inRange={rangeInfo.IsInRange}");
        }

        // Targeting is resolved; clear pending declaration marker.
        _gameManager.Combat_ClearPendingDefensiveAttackSelectionFlag();

        switch (_gameManager.Combat_GetPendingAttackMode())
        {
            case GameManager.PendingAttackMode.Single:
                // Every PC single attack is a step of the attack sequence (batch 13 step 17, CMB-200): the Attack button's
                // click, and the Fighting Defensively (Std) and natural-attack buttons' clicks, which begin the sequence here.
                PerformIterativeSequenceAttack(attacker, target, isFlanking, flankBonus, partnerName, rangeInfo, square);
                break;

            case GameManager.PendingAttackMode.FullAttack:
                _gameManager.Combat_StartFullAttackRetargeting(attacker, target, square);
                break;

            case GameManager.PendingAttackMode.DualWield:
                // A two-weapon full attack through the one executor (origin D, batch 12 step 18; PHB p.160): every main-hand
                // and off-hand step, the Full Attack button's flow and choices.
                _gameManager.Combat_StartTwoWeaponFullAttack(attacker, target, square);
                break;
        }
    }

    /// <summary>
    /// The attack's range information for the mode of <paramref name="intent"/>, read from the intent only (batch 12 step
    /// 17, CMB-096): AttackIntent.ForUi for the PC flows, AttackIntent.ForAI for an NPC (its own mode). The weapon is the
    /// intent's (a thrown weapon in hand), else the main weapon.
    /// </summary>
    public RangeInfo CalculateRangeInfo(CharacterController attacker, CharacterController target, AttackIntent intent)
        => CalculateRangeInfo(attacker, target, intent, null);

    /// <summary>The same for an attack at a square (batch 17 step 8): the distance to it, not to the foe that is somewhere else.</summary>
    internal RangeInfo CalculateRangeInfo(CharacterController attacker, CharacterController target, AttackIntent intent, AttackAim square)
    {
        ItemData weapon = intent != null && intent.Weapon != null
            ? intent.Weapon
            : (attacker != null ? attacker.GetEquippedMainWeapon() : null);
        bool usingThrownAttack = GameManager.IsUsingThrownAttackMode(attacker, weapon, intent);
        bool isRangedAttack = GameManager.IsAttackModeRanged(attacker, weapon, intent);

        int sqDist = attacker != null && square != null
            ? attacker.GetMinimumDistanceToCell(square.Square, square.Feet, chebyshev: false)
            : attacker != null && target != null
            ? attacker.GetMinimumDistanceToTarget(target, chebyshev: false)
            : 0;

        if (isRangedAttack && weapon != null && weapon.RangeIncrement > 0)
        {
            bool isThrownWeapon = usingThrownAttack || (weapon.WeaponCat == WeaponCategory.Ranged && weapon.IsThrown);

            // Far Shot feat: multiply effective range increment (×1.5 projectile, ×2 thrown)
            int effectiveRangeIncrement = weapon.RangeIncrement;
            if (attacker != null && attacker.Stats != null && FeatManager.HasFarShot(attacker.Stats))
            {
                float multiplier = FeatManager.GetFarShotRangeMultiplier(attacker.Stats, isThrownWeapon);
                effectiveRangeIncrement = Mathf.RoundToInt(weapon.RangeIncrement * multiplier);
            }

            return RangeCalculator.GetRangeInfo(sqDist, effectiveRangeIncrement, isThrownWeapon);
        }

        return RangeCalculator.GetRangeInfo(sqDist, 0, false);
    }

    public string BuildAttackLog(CharacterController attacker, bool isFlanking, string partnerName, CombatResult result)
    {
        if (result == null)
            return string.Empty;
        if (result.IsPlainMiss)
            return result.GetDetailedSummary();

        string attackerName = attacker != null && attacker.Stats != null
            ? attacker.Stats.CharacterName
            : "Attacker";

        string flankLogPrefix = isFlanking
            ? $"⚔ {attackerName} gains +2 flanking bonus{(string.IsNullOrEmpty(partnerName) ? "" : $" (with {partnerName})")}.\n"
            : string.Empty;

        string damageModeLabel = result.AttackDamageMode == AttackDamageMode.Nonlethal ? "nonlethal" : "lethal";
        string strengthPenaltyLabel = GetEnfeeblementStrengthPenaltyLabel(attacker);
        string damageModePrefix = result.DamageModeAttackPenalty != 0
            ? $"🗡 Attacking with {damageModeLabel} damage ({result.DamageModeAttackPenalty} penalty){strengthPenaltyLabel}.\n"
            : $"🗡 Attacking with {damageModeLabel} damage{strengthPenaltyLabel}.\n";

        return flankLogPrefix + damageModePrefix + result.GetDetailedSummary();
    }

    private static string GetEnfeeblementStrengthPenaltyLabel(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null)
            return string.Empty;

        int penalty = Mathf.Max(0, attacker.Stats.EnfeeblementStrengthPenalty);
        return penalty > 0 ? $" (Str -{penalty})" : string.Empty;
    }

    /// <summary>
    /// The one ranged-attack AoO helper (batch 12 step 17, CMB-045; PHB p.141 Table 8-2): a ranged or thrown attack provokes
    /// from each threatening foe, before the attack. Every attacker uses it, before every shot: the attack-sequence executor
    /// (GameManager.RunAttackSequence, PC and NPC: the off-hand throw is one of its steps since batch 12 step 18) and the
    /// single attack. Whether the attack is ranged
    /// comes from <paramref name="rangeInfo"/>, else the intent's mode, else (the old NPC copy's fallback) the attacker's main
    /// weapon. Returns true when nothing was provoked or the attacker survived; false when the AoOs slew it.
    /// </summary>
    public bool ResolveRangedAttackAoOIfProvoked(CharacterController attacker, RangeInfo rangeInfo = null, AttackIntent intent = null)
    {
        if (_gameManager == null || attacker == null || attacker.Stats == null || attacker.Stats.IsDead)
            return true;

        if (!IsRangedOrThrownAttack(attacker, rangeInfo, intent))
            return true;

        List<CharacterController> threateningEnemies = ThreatSystem.GetThreateningEnemies(
            attacker.GridPosition,
            attacker,
            _gameManager.Combat_GetAllCharacters());

        threateningEnemies.RemoveAll(enemy => enemy == null || enemy.Stats == null || enemy.Stats.IsDead);

        if (threateningEnemies.Count == 0)
            return true;

        _gameManager.CombatUI?.ShowCombatLog(PartyLog.Because(threateningEnemies, CombatLogHelper.Warning("⚠",
            $"{PartyLog.Who(attacker)} makes a ranged attack while threatened and provokes up to {PartyLog.Count(threateningEnemies)} attack(s) of opportunity.")));

        foreach (CharacterController enemy in threateningEnemies)
        {
            if (!ThreatSystem.CanMakeAoOAgainst(enemy, attacker))
            {
                Debug.Log($"[AOO-DEBUG] {enemy?.Stats?.CharacterName ?? "<unknown>"} cannot make AoO now (used {enemy?.Stats?.AttacksOfOpportunityUsed}/{enemy?.Stats?.MaxAttacksOfOpportunity}).");
                continue;
            }

            CombatResult aooResult = ThreatSystem.ExecuteAoO(enemy, attacker, trigger: "ranged");
            if (aooResult == null)
            {
                Debug.Log($"[AOO-DEBUG] ExecuteAoO returned null for {enemy?.Stats?.CharacterName ?? "<unknown>"} vs {attacker.Stats.CharacterName}.");
                continue;
            }

            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"AoO vs ranged attack: {aooResult.GetDetailedSummary()}"));
        }

        if (attacker.Stats.IsDead)
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Interrupted("💀", $"{PartyLog.Who(attacker)} is slain before completing the ranged attack."));
            return false;
        }

        return true;
    }

    /// <summary>
    /// True when the attack is ranged or thrown (it provokes from threatening foes, PHB p.137): the range info when there
    /// is one, else the intent's mode, else a ranged weapon in the main hand (the NPC copy's fallback, CMB-045).
    /// </summary>
    private static bool IsRangedOrThrownAttack(CharacterController attacker, RangeInfo rangeInfo, AttackIntent intent)
    {
        if (rangeInfo != null)
            return !rangeInfo.IsMelee;

        AttackMode? mode = intent?.Mode;
        if (mode.HasValue)
            return mode == AttackMode.Ranged || mode == AttackMode.Thrown;

        return attacker != null && attacker.IsEquippedWeaponRanged();
    }

    private void LogDeathPoint(string context, CharacterController attacker, CharacterController target)
    {
        string attackerName = attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "<null>";
        string targetName = target != null && target.Stats != null ? target.Stats.CharacterName : "<null>";
        bool targetDead = target != null && target.Stats != null && target.Stats.IsDead;
        int targetHp = target != null && target.Stats != null ? target.Stats.CurrentHP : 0;
        Debug.Log($"[DeathFlow] {context} | attacker={attackerName} | target={targetName} | targetDead={targetDead} | targetHP={targetHp} | phase={(_gameManager != null ? _gameManager.CurrentPhase.ToString() : "<no-gm>")}");
    }

    private bool TryHandleVictoryAfterEnemyDeath(string context, CharacterController attacker, CharacterController target)
    {
        if (_gameManager == null)
            return false;

        LogDeathPoint($"{context}:ENTRY", attacker, target);

        // The shared combat-end check for both sides (CORE-011); a null target (Whirlwind Attack) still checks.
        return _gameManager.Combat_CheckCombatVictory(context, target);
    }

    /// <summary>No attack weapon and a creature that fights with its natural attacks (CharacterController.UsesInnateNaturalAttackSequence).</summary>
    private static bool ShouldUseNaturalAttackStep(CharacterController attacker, ItemData attackWeapon)
    {
        return attacker != null
            && attackWeapon == null
            && attacker.UsesInnateNaturalAttackSequence();
    }

    private static bool TryGetNaturalAttackAtSequenceIndex(CharacterController attacker, int attackIndex, out NaturalAttackDefinition attack)
    {
        attack = attacker != null && attacker.Stats != null
            ? attacker.Stats.GetNaturalAttackAtSequenceIndex(attackIndex)
            : null;
        return attack != null;
    }

    private static int GetSequenceAttackBaseBonus(CharacterController attacker, GameManager.AttackType attackType, int attackIndex)
    {
        if (attackType == GameManager.AttackType.Melee
            && ShouldUseNaturalAttackStep(attacker, attacker != null ? attacker.GetEquippedMainWeapon() : null)
            && TryGetNaturalAttackAtSequenceIndex(attacker, attacker.ResolveNaturalAttackIndexForStep(attackIndex), out NaturalAttackDefinition naturalAttack))
        {
            return attacker.Stats.GetNaturalAttackBonus(naturalAttack);
        }

        return attacker != null ? attacker.GetIterativeAttackBAB(attackIndex) : 0;
    }

    /// <summary>
    /// One click of the PC's attack sequence (origin B, batch 12 step 17): the clicked target as the next step of the one
    /// attack-sequence executor (GameManager.RunAttackSequence, AttackSequenceRequest.ForUiAttack), the stages every
    /// attacker runs: the step's legality, a ranged step's weapon, reload and ammunition checks, the ward save, the AoOs a
    /// shot provokes, the roll at the step's bonus (with Rapid Shot when declared, PHB p.99, D9) and the post-attack hook.
    /// Then this flow's UI: the slain line, the next step's BAB, the end of the sequence, the pause. The Attack button
    /// begins the sequence and pays before the target click; the Fighting Defensively (Std) and natural-attack buttons'
    /// clicks begin it here (batch 13 step 17, CMB-200) and the executor pays their step at its stage 6, after its
    /// legality checks (as for an AI attack), so a refused click spends nothing; the PC may go on into a full attack after
    /// them too (PHB p.143). Those clicks are the attack action and never declare Rapid Shot (D9). A natural-attack
    /// button's pick goes with the request (ChosenNaturalAttackIndex).
    /// </summary>
    public void PerformIterativeSequenceAttack(CharacterController attacker, CharacterController target,
        bool isFlanking, int flankBonus, string partnerName, RangeInfo rangeInfo = null, AttackSquare? square = null)
    {
        if (_gameManager == null || attacker == null || target == null)
            return;

        // A natural-attack button that re-offered a used attack for Haste's extra attack (CMB-106): when that attack can no
        // longer be made (Haste ended, or it was used meanwhile), refuse before anything is paid, rather than make the used
        // natural attack a second time (the executor's stage 2 refuses it again for any caller).
        if (_gameManager.Combat_HasPendingNaturalAttackSelection()
            && _gameManager.Combat_IsPendingNaturalAttackHasteExtra()
            && !attacker.CanUseHasteExtraNaturalAttack())
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠",
                $"{PartyLog.Who(attacker)} has no Haste attack left this turn."));
            _gameManager.Combat_ClearPendingNaturalAttackSelection();
            _gameManager.Combat_ShowActionChoices();
            return;
        }

        bool begunAtClick = false;
        if (!_gameManager.Combat_IsInAttackSequence() || _gameManager.Combat_GetAttackingCharacter() != attacker)
        {
            // A shot that cannot be made (an unloaded crossbow, no ammunition) spends nothing (RunAttackSequence stage 4).
            if (!_gameManager.BeginAttackSequenceAtClick(attacker))
            {
                _gameManager.Combat_ClearPendingNaturalAttackSelection();
                DropUnusedDefensiveDeclaration(attacker);
                _gameManager.Combat_ShowActionChoices();
                return;
            }
            begunAtClick = true;
        }

        // A click begun here is paid by the executor (stage 6, TryCommitAttack) once the step is legal; a second attack of
        // the turn makes it a full attack and spends the move action (PHB p.143), logged after the run.
        bool clickEntersFullAttack = begunAtClick && attacker.ProgressiveAttackPool.NextAttackNeedsMoveAction;
        if (!begunAtClick)
        {
            // The step is normally paid by StartAttackSequence/ContinueAttackSequence; paying again is a
            // no-op then, and pays the move action if a maneuver or off-hand attack used that payment.
            if (!attacker.TryPayForNextAttack(out string sequencePayReason, out bool sequenceEnteredFullAttack))
            {
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot continue attacking: {sequencePayReason}."));
                _gameManager.Combat_ClearPendingNaturalAttackSelection();
                _gameManager.Combat_EndAttackSequence();
                _gameManager.Combat_ShowActionChoices();
                return;
            }

            if (sequenceEnteredFullAttack)
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("↻", $"{PartyLog.Who(attacker)} commits to a full attack and spends their move action."));
        }

        AttackSequenceRequest request = AttackSequenceRequest.ForUiAttack(_gameManager, attacker, target);
        request.InitialSquare = square;
        // The natural-attack button's pick is the request's now (ChosenNaturalAttackIndex), used by this one click.
        _gameManager.Combat_ClearPendingNaturalAttackSelection();
        // A Fighting Defensively (Std) or natural-attack click is the attack action: no Rapid Shot (PHB p.99; D9).
        if (begunAtClick && request.Intent != null)
            request.Intent.RapidShot = false;
        GameManager.AttackType attackType = request.Intent.UiAttackType;
        string strengthPenaltySuffix = GetEnfeeblementStrengthPenaltyLabel(attacker);
        string attackLog = null;
        request.ReportStep = step =>
        {
            int attackNumber = step.StepIndex + 1;
            string modeLog;
            if (step.Kind == AttackStepKind.NaturalSequence)
            {
                if (step.NaturalAttackIndex >= 0 && !step.HasteNaturalStep)
                    _gameManager.Combat_MarkNaturalAttackSequenceIndexUsed(step.NaturalAttackIndex);
                string naturalLabel = !string.IsNullOrEmpty(step.Label) ? step.Label : "Natural attack";
                modeLog = $"↻ Attack #{attackNumber}/{_gameManager.Combat_GetTotalAttackBudget()} (Melee{strengthPenaltySuffix}) {naturalLabel}";
            }
            else if (step.Kind == AttackStepKind.NaturalBesideWeapon)
            {
                // A natural attack beside the weapon (MM p.311; CMB-077): its own label, no iterative number.
                modeLog = $"↻ Natural attack beside the weapon (Melee{strengthPenaltySuffix}) {step.Label}";
            }
            else
            {
                string modeLabel = step.IsRanged
                    ? (attackType == GameManager.AttackType.Thrown ? "Thrown" : "Ranged")
                    : "Melee";
                string dwPenaltyInfo = request.MainHandBabAdjustment != 0
                    ? $", dual-wield penalty {CharacterStats.FormatMod(request.MainHandBabAdjustment)}"
                    : string.Empty;
                modeLog = $"↻ Attack #{attackNumber}/{_gameManager.Combat_GetTotalAttackBudget()} ({modeLabel}{strengthPenaltySuffix}) at BAB {CharacterStats.FormatMod(step.Result.BreakdownBAB)}{dwPenaltyInfo}";
            }
            _gameManager.CombatUI?.ShowCombatLog(modeLog);

            attackLog = BuildAttackLog(attacker, step.IsFlanking, step.PartnerName, step.Result);
            _gameManager.Combat_SetLastCombatLog(attackLog);
            _gameManager.CombatUI?.ShowCombatLog(attackLog);

            if (GameManager.LogAttacksToConsole)
                Debug.Log("[Combat] " + PartyLog.Plain(attackLog));

            _gameManager.Combat_UpdateAllStatsUI();
            _gameManager.Combat_ClearHighlights();
        };

        var outcome = new AttackSequenceOutcome();
        int stepsBefore = attacker.ProgressiveAttackPool.MainHandStepsUsed;
        _gameManager.RunAttackSequenceSync(request, outcome, () =>
        {
            if (clickEntersFullAttack && attacker.ProgressiveAttackPool.IsFullAttack)
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("↻", $"{PartyLog.Who(attacker)} commits to a full attack and spends their move action."));
            // At a free square the creature struck, not the stand-in, is the one that may have fallen.
            ContinueIterativeSequenceAfterStep(attacker, AttackSquare.IsFree(square) && outcome.LastStep != null ? outcome.LastStep.Target : target, attackType, outcome, attackLog,
                attacker.ProgressiveAttackPool.MainHandStepsUsed > stepsBefore);
        });
    }

    /// <summary>
    /// A Fighting Defensively (Std) click refused before any step (a shot that cannot be made, the executor's legality): the
    /// declaration no attack used is dropped, so the PC gets no +2 dodge AC without attacking (PHB p.140). A round already
    /// fought defensively keeps it (GameManager.EndUnusedFightingDefensively).
    /// </summary>
    private void DropUnusedDefensiveDeclaration(CharacterController attacker)
    {
        if (_gameManager.Combat_EndUnusedFightingDefensively(attacker))
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(attacker)} cancels defensive attack declaration."));
    }

    /// <summary>
    /// The rest of an Attack-button click after the executor: a refused step returns to the action menu; a made or lost step
    /// sets the next step's BAB or ends the sequence (a grapple that took hold, an attacker that dropped, no step left), the
    /// slain line, and the pause before the menu. <paramref name="stepPaid"/>: the executor recorded a step (a throw's step
    /// is recorded before its AoOs, so one that drops or grapples the thrower ends the attack, not the click).
    /// </summary>
    private void ContinueIterativeSequenceAfterStep(CharacterController attacker, CharacterController target, GameManager.AttackType attackType,
        AttackSequenceOutcome outcome, string attackLog, bool stepPaid)
    {
        if (outcome.CombatEnded)
        {
            _gameManager.Combat_EndAttackSequence();
            return;
        }

        if (!stepPaid && outcome.AttacksMade == 0 && outcome.StepsLostToWard == 0
            && !outcome.AttackerOutOfFight && !outcome.StartedGrapple)
        {
            // Nothing was attempted: the legality gate, the ammunition or the weapon refused this click.
            if (!string.IsNullOrEmpty(outcome.StopReason))
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot attack: {outcome.StopReason}."));
            DropUnusedDefensiveDeclaration(attacker);
            _gameManager.Combat_EndAttackSequence();
            _gameManager.Combat_ShowActionChoices();
            return;
        }

        CombatResult result = outcome.LastResult;
        if (result != null && result.TargetKilled && target != null && target.Team == CharacterTeam.Enemy && CombatEndRules.IsOutOfFight(target))
            _gameManager.CombatUI?.ShowCombatLog((attackLog ?? string.Empty) + $"\n⚔️ {PartyLog.Who(target)} is slain! {_gameManager.Combat_GetAliveNPCCount()} enemies remain.");

        // A creature grappling acts only through grapple actions (PHB p.156; CMB-149): after its Improved Grab takes hold the
        // sequence ends, and its remaining attacks are grapple actions through the grapple menu. A hold with one body part
        // (MM p.310) leaves it ungrappled.
        if (attacker.IsGrappling() || outcome.AttackerOutOfFight)
        {
            _gameManager.Combat_EndAttackSequence();
        }
        else if (_gameManager.Combat_HasMoreAttacksAvailable())
        {
            int nextAttackIndex = _gameManager.Combat_GetTotalAttacksUsed();
            int nextBaseBab = GetSequenceAttackBaseBonus(attacker, attackType, nextAttackIndex);
            int nextBab = nextBaseBab;
            if (_gameManager.Combat_IsDualWielding()
                && (attackType == GameManager.AttackType.Melee || attackType == GameManager.AttackType.Thrown))
            {
                nextBab += _gameManager.Combat_GetMainHandPenalty();
            }
            // The next step is a natural attack beside the weapon (MM p.311-312; combat basics step 6): its own BAB.
            if (attackType == GameManager.AttackType.Melee
                && attacker.TryGetNextNaturalAttackBesideWeaponBab(_gameManager.Combat_IsDualWielding(), out int naturalBesideBab))
                nextBab = naturalBesideBab;

            _gameManager.Combat_SetCurrentAttackBAB(nextBab);
        }
        else
        {
            Debug.Log("[AttackFlow] No more attacks available. Ending attack sequence.");
            _gameManager.Combat_EndAttackSequence();
        }

        _gameManager.Combat_UpdateAllStatsUI();
        _gameManager.Combat_ClearHighlights();
        Debug.Log("[AttackFlow] Scheduling AfterAttackDelay from PerformIterativeSequenceAttack.");
        _gameManager.Combat_StartAfterAttackDelay(attacker, outcome.AttacksMade > 0 ? 1.5f : 1.0f);
    }

    public void LogFullAttackToConsole(FullAttackResult result)
    {
        if (result == null || result.Attacker == null || result.Defender == null)
            return;

        string attackerName = result.Attacker.Stats.CharacterName;
        string defenderName = result.Defender.Stats.CharacterName;

        Debug.Log("[Combat] ═══════════════════════════════════════");
        Debug.Log($"[Combat] {attackerName} attacks {defenderName}");
        Debug.Log($"[Combat] SUMMARY: {result.HitCount}/{result.Attacks.Count} hits, {result.TotalDamageDealt} total damage");
        Debug.Log($"[Combat] {defenderName}: {result.DefenderHPBefore} → {result.DefenderHPAfter} HP");
        if (result.TargetKilled)
            Debug.Log($"[Combat] {defenderName} has been slain!");
        Debug.Log("[Combat] ═══════════════════════════════════════");
    }

    // ===== Ammunition Consumption System =====

    /// <summary>
    /// Check whether the attacker has sufficient ammunition for a ranged attack with the given weapon.
    /// If the weapon requires ammo and none is available, shows a warning and returns false.
    /// </summary>
    public bool CheckAmmoAvailable(CharacterController attacker, ItemData weapon)
    {
        if (attacker == null || weapon == null)
            return true; // Not a ranged weapon or no weapon = no ammo needed

        if (weapon.RequiresAmmoType == AmmunitionType.None)
            return true; // Thrown weapons, darts, etc. don't consume separate ammo

        Inventory inv = _gameManager?.Combat_GetCharacterInventory(attacker);
        if (inv == null)
            return true; // Safety fallback

        if (!inv.HasAmmo(weapon.RequiresAmmoType))
        {
            string ammoName = weapon.RequiresAmmoType.ToString();
            string charName = attacker.Stats != null ? attacker.Stats.CharacterName : "Attacker";
            _gameManager?.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker, charName)} has no {ammoName} ammunition! Cannot fire {weapon.Name}."));
            Debug.LogWarning($"[Ammo] {charName} attempted ranged attack with {weapon.Name} but has no {ammoName} ammo.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Consume one round of ammunition after a ranged attack is resolved.
    /// Returns the consumed ammo item (may have enchantments), or null if no ammo was consumed.
    /// Logs ammo consumption and remaining count to combat log.
    /// </summary>
    public ItemData ConsumeAmmoForAttack(CharacterController attacker, ItemData weapon)
    {
        if (attacker == null || weapon == null || weapon.RequiresAmmoType == AmmunitionType.None)
            return null;

        Inventory inv = _gameManager?.Combat_GetCharacterInventory(attacker);
        if (inv == null)
            return null;

        ItemData consumedAmmo = inv.ConsumeOneAmmo(weapon.RequiresAmmoType);
        if (consumedAmmo == null)
        {
            Debug.LogWarning($"[Ammo] Failed to consume ammo for {weapon.Name} - none available.");
            return null;
        }

        string charName = attacker.Stats != null ? attacker.Stats.CharacterName : "Attacker";
        int remaining = inv.GetTotalAmmoCount(weapon.RequiresAmmoType);
        string ammoName = weapon.RequiresAmmoType.ToString();

        // Build enchantment info for combat log
        string enchantInfo = "";
        if (consumedAmmo.ActiveSpellEffects != null && consumedAmmo.ActiveSpellEffects.Count > 0)
        {
            foreach (var eff in consumedAmmo.ActiveSpellEffects)
            {
                if (eff == null) continue;
                if (!string.IsNullOrEmpty(eff.BonusDamageDice))
                    enchantInfo += $" [+{eff.BonusDamageDice} {eff.BonusDamageType}]";
                if (eff.CritThreatRangeModifier != 0)
                    enchantInfo += $" [Keen]";
            }
        }

        Debug.Log($"[Ammo] {charName} consumed 1 {ammoName}{enchantInfo}. {remaining} remaining.");
        _gameManager?.CombatUI?.ShowCombatLog(CombatLogHelper.Buff("🏹", $"{PartyLog.Who(attacker, charName)} uses 1 {ammoName}{enchantInfo}. ({remaining} remaining)"));

        return consumedAmmo;
    }

    // ════════════════════════════════════════════════════════════════════
    //  SANCTUARY / HIDE FROM UNDEAD — Break on attack
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// D&D 3.5e: Sanctuary and Hide from Undead end immediately if the warded creature
    /// makes an attack or takes any offensive action (PHB p.274 / PHB p.241).
    /// Called at the start of any attack pipeline.
    /// </summary>
    public static void BreakProtectiveWardsOnAttack(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null)
            return;

        // Sanctuary: ends if the warded creature attacks
        if (attacker.Stats.SanctuaryActive)
        {
            attacker.Stats.SanctuaryActive = false;
            attacker.Stats.SanctuaryDC = 0;
            attacker.Stats.SanctuaryCasterLevel = 0;
            var statusMgr = attacker.StatusEffectManager;
            statusMgr?.RemoveEffectsBySpellId(SpellNames.SANCTUARY);
            string name = attacker.Stats.CharacterName;
            Debug.Log($"[Sanctuary] {name} attacks — Sanctuary spell ends.");
            GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🛡", $"️ {PartyLog.Who(attacker, name)} makes an attack — Sanctuary ends!"));
        }

        // Hide from Undead: ends if the warded creature attacks
        if (attacker.Stats.HideFromUndeadActive)
        {
            attacker.Stats.HideFromUndeadActive = false;
            attacker.Stats.HideFromUndeadDC = 0;
            attacker.Stats.HideFromUndeadCasterLevel = 0;
            var statusMgr = attacker.StatusEffectManager;
            statusMgr?.RemoveEffectsBySpellId(SpellNames.HIDE_FROM_UNDEAD);
            string name = attacker.Stats.CharacterName;
            Debug.Log($"[HideFromUndead] {name} attacks — Hide from Undead spell ends.");
            GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Death("", $"👻 {PartyLog.Who(attacker, name)} makes an attack — Hide from Undead ends!"));
        }
    }

    // Whirlwind Attack and Manyshot (PHB p.102, p.97) are the catalog's whirlwind-attack and manyshot entries since combat
    // basics step 19 (CMB-022): GameManager.ActionCore_WhirlwindAttack and ActionCore_Manyshot, through RunAttackSequence.
}
