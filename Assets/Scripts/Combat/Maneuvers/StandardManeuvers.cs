using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class StandardManeuvers : BaseCombatManeuver
{
}

public partial class GameManager
{
    private void ShowDualWieldingPromptForDisarm(CharacterController attacker)
    {
        if (attacker == null)
            return;

        string message = "You have weapons in both hands.\nUse dual wielding for this disarm?\n\n"
            + "Yes: Apply dual-wield penalties, off-hand disarm available\n"
            + "No: No penalties, off-hand disarm unavailable this round";

        CombatUI?.ShowConfirmationDialog(
            title: "Dual wield disarm?",
            message: message,
            confirmLabel: "Yes",
            cancelLabel: "No",
            onConfirm: () => OnDisarmDualWieldingChoiceSelected(attacker, true),
            onCancel: () => OnDisarmDualWieldingChoiceSelected(attacker, false));
    }

    private void OnDisarmDualWieldingChoiceSelected(CharacterController attacker, bool dualWield)
    {
        if (attacker == null)
            return;

        ApplyDualWieldingChoiceState(attacker, dualWield, "Disarm");

        if (!CanUseMainHandDisarmAttackOption(attacker))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot perform Disarm: no main-hand disarm attacks remaining."));
            ShowActionChoices();
            return;
        }

        _pendingSpecialAttackType = SpecialAttackType.Disarm;
        _pendingDisarmUseOffHandSelection = false;
        _pendingSunderUseOffHandSelection = false;
        _isSelectingSpecialAttack = true;
        CurrentSubPhase = PlayerSubPhase.SelectingSpecialTarget;
        ShowSpecialAttackTargets(attacker, SpecialAttackType.Disarm);
    }

    private void ShowDualWieldingPromptForSunder(CharacterController attacker)
    {
        if (attacker == null)
            return;

        string message = "You have weapons in both hands.\nUse dual wielding for this sunder?\n\n"
            + "Yes: Apply dual-wield penalties, off-hand sunder available\n"
            + "No: No penalties, off-hand sunder unavailable this round";

        CombatUI?.ShowConfirmationDialog(
            title: "Dual wield sunder?",
            message: message,
            confirmLabel: "Yes",
            cancelLabel: "No",
            onConfirm: () => OnSunderDualWieldingChoiceSelected(attacker, true),
            onCancel: () => OnSunderDualWieldingChoiceSelected(attacker, false));
    }

    private void OnSunderDualWieldingChoiceSelected(CharacterController attacker, bool dualWield)
    {
        if (attacker == null)
            return;

        ApplyDualWieldingChoiceState(attacker, dualWield, "Sunder");

        if (!CanUseMainHandSunderAttackOption(attacker))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot perform Sunder: no main-hand sunder attacks remaining."));
            ShowActionChoices();
            return;
        }

        _pendingSpecialAttackType = SpecialAttackType.Sunder;
        _pendingDisarmUseOffHandSelection = false;
        _pendingSunderUseOffHandSelection = false;
        _isSelectingSpecialAttack = true;
        CurrentSubPhase = PlayerSubPhase.SelectingSpecialTarget;
        ShowSpecialAttackTargets(attacker, SpecialAttackType.Sunder);
    }

    private int GetRemainingDisarmAttempts(CharacterController attacker)
    {
        return GetRemainingMainHandDisarmAttackActions(attacker) + GetRemainingOffHandDisarmAttackActions(attacker);
    }

    public bool CanUseMainHandDisarmAttackOption(CharacterController attacker)
    {
        if (attacker == null || attacker.Actions == null)
            return false;

        if (!attacker.HasMeleeWeaponEquipped())
            return false;

        return CanUseMainHandManeuverAttackOption(attacker, "Disarm");
    }

    public int GetRemainingMainHandDisarmAttackActions(CharacterController attacker)
    {
        if (!CanUseMainHandDisarmAttackOption(attacker))
            return 0;

        return GetRemainingMainHandManeuverAttackActions(attacker);
    }

    public int GetCurrentMainHandDisarmAttackBonus(CharacterController attacker)
    {
        if (!CanUseMainHandDisarmAttackOption(attacker))
            return 0;

        return GetCurrentMainHandManeuverAttackBonusForUI(attacker);
    }

    public bool ShouldShowOffHandDisarmButton(CharacterController attacker)
    {
        return attacker != null
            && _dualWieldingChoiceMade
            && _isDualWielding
            && attacker.HasOffHandWeaponEquipped();
    }

    public bool CanUseOffHandDisarmAttackOption(CharacterController attacker)
    {
        if (!ShouldShowOffHandDisarmButton(attacker))
            return false;

        if (attacker == null || attacker.Actions == null)
            return false;

        if (!CanUseOffHandAttackOption(attacker))
            return false;

        return attacker.GetOffHandAttackWeapon() != null;
    }

    public int GetRemainingOffHandDisarmAttackActions(CharacterController attacker)
    {
        return CanUseOffHandDisarmAttackOption(attacker) ? 1 : 0;
    }

    public int GetCurrentOffHandDisarmAttackBonus(CharacterController attacker)
    {
        if (!CanUseOffHandDisarmAttackOption(attacker) || attacker == null || attacker.Stats == null)
            return 0;

        int offHandBab = attacker.Stats.BaseAttackBonus;
        AttackIntent intent = UiManeuverIntent(attacker);
        if (intent != null && intent.TwoWeapon)
            offHandBab += attacker.GetDualWieldPenalties().offPenalty;
        return offHandBab;
    }

    public bool CanUseDisarmAttackOption(CharacterController attacker)
    {
        return CanUseMainHandDisarmAttackOption(attacker) || CanUseOffHandDisarmAttackOption(attacker);
    }

    public int GetRemainingDisarmAttackActions(CharacterController attacker)
    {
        return GetRemainingDisarmAttempts(attacker);
    }

    public int GetCurrentDisarmAttackBonus(CharacterController attacker)
    {
        if (CanUseMainHandDisarmAttackOption(attacker))
            return GetCurrentMainHandDisarmAttackBonus(attacker);

        return GetCurrentOffHandDisarmAttackBonus(attacker);
    }

    private int GetRemainingSunderAttempts(CharacterController attacker)
    {
        return GetRemainingMainHandSunderAttackActions(attacker) + GetRemainingOffHandSunderAttackActions(attacker);
    }

    public bool CanUseMainHandSunderAttackOption(CharacterController attacker)
    {
        if (attacker == null || attacker.Actions == null)
            return false;

        // Sunder needs a weapon, a natural attack that deals slashing or bludgeoning damage (PHB p.158;
        // owner ruling 2026-10-08, CMB-102) or an unarmed strike (owner interpretation 2026-10-11, CMB-141). The active PC fighting with natural attacks sunders with the
        // natural attack its maneuvers give up next, when that one can (GetPcSunderNaturalAttackIndex); any
        // other creature with the shared check the AI and the NPC executor use (CanSunderWithAttack at its
        // current step). Both sides give up the next natural attack in order (CMB-102 open item 8).
        if (!attacker.HasMeleeWeaponEquipped())
            return false;

        if (IsNaturalManeuverAttacker(attacker))
        {
            if (GetManeuverSunderNaturalAttackIndex(attacker, out _) < 0)
                return false;
        }
        else if (!attacker.CanSunderWithAttack(-1, out _))
        {
            return false;
        }

        return CanUseMainHandManeuverAttackOption(attacker, "Sunder");
    }

    public int GetRemainingMainHandSunderAttackActions(CharacterController attacker)
    {
        if (!CanUseMainHandSunderAttackOption(attacker))
            return 0;

        int remaining = GetRemainingMainHandManeuverAttackActions(attacker);
        if (IsNaturalManeuverAttacker(attacker))
            remaining = Mathf.Min(remaining, GetSunderCapableNaturalAttackCount(attacker));
        return remaining;
    }

    public int GetCurrentMainHandSunderAttackBonus(CharacterController attacker)
    {
        if (!CanUseMainHandSunderAttackOption(attacker))
            return 0;

        if (IsNaturalManeuverAttacker(attacker))
            return attacker.GetNaturalAttackStepBAB(GetManeuverSunderNaturalAttackIndex(attacker, out _));

        return GetCurrentMainHandManeuverAttackBonusForUI(attacker);
    }

    /// <summary>
    /// A creature fighting with its natural attacks, PC or NPC: its maneuvers give up the first natural attack not used this
    /// turn (CMB-102; the ActivePC gate is gone since batch 12 step 19, so the NPC executor gives up the same one, which in its
    /// in-order sequence is the one at its step).
    /// </summary>
    private bool IsNaturalManeuverAttacker(CharacterController attacker)
        => attacker != null && attacker.GetManeuverSubstituteStepKind() == AttackStepKind.NaturalSequence;

    /// <summary>
    /// The natural attack a PC sunder gives up: the one every PC maneuver gives up (the first natural attack
    /// not used this turn, <see cref="GetManeuverNaturalAttackIndex(CharacterController, out bool)"/>), when it
    /// deals slashing or bludgeoning damage (PHB p.158, CMB-102); -1 when it does not. This is the NPC rule too:
    /// an NPC sunders with the natural attack at its current step (<see cref="CharacterController.CanSunderWithAttack"/>),
    /// and neither side can skip ahead to a later natural attack (CMB-102 open item 8). At Haste's extra natural
    /// attack (<paramref name="givesUpHasteExtraAttack"/>), the attacker's choice, it is made with a natural attack
    /// that can sunder (<see cref="CharacterController.GetSunderNaturalAttackIndexForStep"/>, as for NPCs; CMB-106).
    /// </summary>
    private int GetManeuverSunderNaturalAttackIndex(CharacterController attacker, out bool givesUpHasteExtraAttack)
    {
        givesUpHasteExtraAttack = false;
        if (!IsNaturalManeuverAttacker(attacker))
            return -1;

        int index = GetManeuverNaturalAttackIndex(attacker, out bool hasteStep);
        if (index < 0)
            return -1;

        if (hasteStep)
        {
            index = attacker.GetSunderNaturalAttackIndexForStep(attacker.GetHasteExtraNaturalStepIndex());
            givesUpHasteExtraAttack = index >= 0;
            return index;
        }

        return attacker.CanNaturalAttackSunder(index) ? index : -1;
    }

    /// <summary>Unused natural attacks of the active PC that can sunder, plus Haste's extra natural attack while it is unused and one can: an upper bound, since each sunder needs the next unused natural attack to be one of them.</summary>
    private int GetSunderCapableNaturalAttackCount(CharacterController attacker)
    {
        if (!IsNaturalManeuverAttacker(attacker))
            return 0;

        int count = attacker.Stats.GetTotalNaturalAttackCount();
        int capable = 0;
        for (int i = 0; i < count; i++)
        {
            if (!IsNaturalAttackIndexUsedThisTurn(attacker, i) && attacker.CanNaturalAttackSunder(i))
                capable++;
        }

        if (attacker.CanUseHasteExtraNaturalAttack() && attacker.GetFirstSunderCapableNaturalAttackIndex() >= 0)
            capable++;
        return capable;
    }

    public bool ShouldShowOffHandSunderButton(CharacterController attacker)
    {
        return attacker != null
            && _dualWieldingChoiceMade
            && _isDualWielding
            && attacker.HasOffHandWeaponEquipped();
    }

    public bool CanUseOffHandSunderAttackOption(CharacterController attacker)
    {
        if (!ShouldShowOffHandSunderButton(attacker))
            return false;

        if (attacker == null || attacker.Actions == null)
            return false;

        if (!CanUseOffHandAttackOption(attacker))
            return false;

        return attacker.GetOffHandAttackWeapon() != null;
    }

    public int GetRemainingOffHandSunderAttackActions(CharacterController attacker)
    {
        return CanUseOffHandSunderAttackOption(attacker) ? 1 : 0;
    }

    public int GetCurrentOffHandSunderAttackBonus(CharacterController attacker)
    {
        if (!CanUseOffHandSunderAttackOption(attacker) || attacker == null || attacker.Stats == null)
            return 0;

        int offHandBab = attacker.Stats.BaseAttackBonus;
        AttackIntent intent = UiManeuverIntent(attacker);
        if (intent != null && intent.TwoWeapon)
            offHandBab += attacker.GetDualWieldPenalties().offPenalty;
        return offHandBab;
    }

    public bool CanUseSunderAttackOption(CharacterController attacker)
    {
        return CanUseMainHandSunderAttackOption(attacker) || CanUseOffHandSunderAttackOption(attacker);
    }

    public int GetRemainingSunderAttackActions(CharacterController attacker)
    {
        return GetRemainingSunderAttempts(attacker);
    }

    public int GetCurrentSunderAttackBonus(CharacterController attacker)
    {
        if (CanUseMainHandSunderAttackOption(attacker))
            return GetCurrentMainHandSunderAttackBonus(attacker);

        return GetCurrentOffHandSunderAttackBonus(attacker);
    }

    // Trip, disarm, sunder and grapple replace one melee attack of an attack or full attack, at that
    // attack's bonus (PHB p.141 Table 8-2 note 7, p.143). They are steps of the creature's own attack
    // sequence (CharacterController.TryCommitManeuverSubstituteStep, shared with the NPC executor), so
    // the first one spends only the standard action and a second attack or maneuver turns the turn
    // into a full attack (CMB-102). A weapon or unarmed fighter gives up an iterative attack (its
    // iterative BAB); a creature fighting with its natural attacks gives up one natural attack, at that
    // attack's BAB (primary full, secondary -5 or -2 with Multiattack, MM p.312). The PC gives up the
    // natural attack the Attack button would use next (the first one not used this turn), and that
    // natural attack is marked used; a sunder is refused when that natural attack deals no slashing or
    // bludgeoning damage (PHB p.158, owner ruling 2026-10-08). Grapple actions while already grappling take the
    // place of an attack too (PHB p.156): an iterative step for a weapon or unarmed fighter (callers pass
    // iterativeOnly), one natural attack for a creature fighting with its natural attacks (CMB-127; a grapple
    // natural attack gives up the natural attack it makes, passed as naturalAttackIndexOverride).
    // The list lives in ManeuverActionCost.ReplacesMeleeAttack. Bull rush and overrun are not on it:
    // they are standard actions or part of a charge (PHB p.154, p.157).

    private AttackStepKind GetManeuverStepKind(CharacterController attacker, bool iterativeOnly)
        => iterativeOnly ? AttackStepKind.MainHand : attacker.GetManeuverSubstituteStepKind();

    /// <summary>
    /// The natural attack a PC maneuver gives up: the first one not used this turn, from the sequence
    /// cursor. When every natural attack is used, Haste's extra natural attack if it is unused
    /// (<paramref name="givesUpHasteExtraAttack"/>), at the bonus of the default Haste natural attack
    /// (the highest; CMB-106).
    /// </summary>
    private int GetManeuverNaturalAttackIndex(CharacterController attacker, out bool givesUpHasteExtraAttack)
    {
        givesUpHasteExtraAttack = false;
        if (attacker == null || attacker.GetManeuverSubstituteStepKind() != AttackStepKind.NaturalSequence)
            return -1;

        int index = ResolveNextAvailableNaturalAttackSequenceIndex(attacker, attacker.ProgressiveAttackPool.MainHandStepsUsed, null);
        if (index < 0 && attacker.CanUseHasteExtraNaturalAttack())
        {
            givesUpHasteExtraAttack = true;
            index = attacker.GetDefaultHasteNaturalAttackIndex();
        }

        return index;
    }

    private int GetManeuverNaturalAttackIndex(CharacterController attacker) => GetManeuverNaturalAttackIndex(attacker, out _);

    /// <summary>
    /// The natural attack <paramref name="attacker"/>'s next maneuver step would give up, before anything is committed: what
    /// TryCommitMainHandManeuverStep records (a sunder's natural attack that can sunder, else the next unused
    /// one); -1 for a creature that does not fight with its natural attacks, or a natural sunder that cannot be made. The
    /// AI's odds price the grapple check and the sunder attack with it (batch 14 step 8). Pure.
    /// </summary>
    internal int GetManeuverNaturalAttackIndexForAI(CharacterController attacker, bool forSunder)
        => forSunder && IsNaturalManeuverAttacker(attacker)
            ? GetManeuverSunderNaturalAttackIndex(attacker, out _)
            : GetManeuverNaturalAttackIndex(attacker, out _);

    private bool CanUseMainHandManeuverAttackOption(CharacterController attacker, string maneuverLabel, bool iterativeOnly = false)
    {
        if (attacker == null || attacker.Actions == null)
            return false;

        return GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly) > 0;
    }

    private int GetRemainingMainHandManeuverAttackActions(CharacterController attacker, bool iterativeOnly = false)
    {
        if (attacker == null || attacker.Actions == null)
            return 0;

        int remaining = attacker.GetRemainingMainHandAttackSteps(GetManeuverStepKind(attacker, iterativeOnly));

        // Natural attacks can be used out of order (the PC's natural-attack buttons, a grapple attack's pick); never offer
        // more substitutes than unused natural attacks (plus Haste's extra natural attack while unused, CMB-106).
        if (!iterativeOnly && attacker.GetManeuverSubstituteStepKind() == AttackStepKind.NaturalSequence)
            remaining = Mathf.Min(remaining, GetRemainingNaturalAttackCount(attacker));

        return remaining;
    }

    private int GetCurrentMainHandManeuverAttackBonusForUI(CharacterController attacker, bool iterativeOnly = false, bool grappleAction = false)
        => GetManeuverStepBab(attacker, UiManeuverIntent(attacker), iterativeOnly, grappleAction);

    /// <summary>
    /// The BAB a maneuver that replaces <paramref name="attacker"/>'s next main-hand attack step rolls at, before anything
    /// is committed: the step's iterative BAB, or the BAB of the natural attack it would replace (PHB p.141 Table 8-2 note 7,
    /// MM p.312), plus the main-hand two-weapon penalty when <paramref name="intent"/> fights with two weapons (PHB p.160).
    /// 0 when no step is left. The PC menu reads it with the UI's intent (GetCurrentMainHandManeuverAttackBonusForUI), the
    /// AI's odds with the step hook's (<see cref="ManeuverStepIntentForAI"/>; batch 14 step 8).
    /// </summary>
    internal int GetManeuverStepBab(CharacterController attacker, AttackIntent intent, bool iterativeOnly = false, bool grappleAction = false)
    {
        if (attacker == null || attacker.Stats == null)
            return 0;

        if (GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly) <= 0)
            return 0;

        int step = attacker.ProgressiveAttackPool.MainHandStepsUsed;
        int bab = iterativeOnly
            ? attacker.GetMainHandAttackStepBAB(step)
            : attacker.GetManeuverSubstituteBAB(step, GetManeuverNaturalAttackIndex(attacker));
        // A grapple action while grappling never takes the two-weapon penalty: a grappler cannot attack with two weapons
        // (PHB p.156), and the grapple turn pays without an intent for every creature.
        if (!grappleAction && GetManeuverStepKind(attacker, iterativeOnly) == AttackStepKind.MainHand)
            bab += TwoWeaponMainHandPenalty(attacker, intent);
        return bab;
    }

    /// <summary>
    /// The PC UI's two-weapon state for its maneuvers, as an intent (batch 12 step 19): the one read of the dual-wield
    /// prompt's state (GameManager._isDualWielding) for the maneuver costs and the menu's bonuses. Null for any creature but
    /// the active PC, whose maneuvers take their intent from their own request (ManeuverRequest.ForAI).
    /// </summary>
    private AttackIntent UiManeuverIntent(CharacterController attacker, SpecialAttackType? type = null)
        => attacker != null && attacker == ActivePC ? new AttackIntent { Maneuver = type, TwoWeapon = _isDualWielding } : null;

    /// <summary>The main-hand two-weapon penalty a maneuver step takes when its intent fights with two weapons (PHB p.160).</summary>
    private static int TwoWeaponMainHandPenalty(CharacterController attacker, AttackIntent intent)
    {
        if (attacker == null || intent == null || !intent.TwoWeapon)
            return 0;
        return attacker.GetDualWieldPenalties().mainPenalty;
    }

    /// <summary>
    /// Commit the attack step a maneuver replaces, for PCs and NPCs alike (the maneuver core's cost, GameManager.TryPayManeuver).
    /// Returns the BAB the maneuver rolls at (with the two-weapon main-hand penalty on a weapon step when
    /// <paramref name="intent"/> fights with two weapons, PHB p.160) and ends the PC Attack-button flow when no main-hand
    /// step remains.
    /// </summary>
    private bool TryCommitMainHandManeuverStep(CharacterController attacker, string maneuverLabel, out int attackBonusUsed, out string reason, bool iterativeOnly = false, bool forSunder = false,
        int naturalAttackIndexOverride = -1, bool hasteOverride = false, AttackIntent intent = null)
    {
        attackBonusUsed = 0;
        reason = string.Empty;

        if (attacker == null || attacker.Actions == null)
        {
            reason = "No action economy available.";
            return false;
        }

        AttackStepKind kind = GetManeuverStepKind(attacker, iterativeOnly);
        if (kind == AttackStepKind.NaturalSequence && GetRemainingMainHandManeuverAttackActions(attacker) <= 0)
        {
            reason = $"No {maneuverLabel.ToLowerInvariant()} attacks remaining this turn.";
            return false;
        }

        bool givesUpHasteExtraAttack = false;
        int naturalAttackIndex = -1;
        if (kind == AttackStepKind.NaturalSequence && naturalAttackIndexOverride >= 0)
        {
            // A grapple natural attack gives up the natural attack it makes, PC or NPC (CMB-127). The shared commit
            // refuses one the attack pool has as used; the active PC's natural-attack buttons keep their own record too.
            naturalAttackIndex = naturalAttackIndexOverride;
            givesUpHasteExtraAttack = hasteOverride;
            if (!givesUpHasteExtraAttack && IsNaturalAttackSequenceIndexUsed(attacker, naturalAttackIndex))
            {
                reason = $"Natural attack #{naturalAttackIndex + 1} was already used this turn.";
                return false;
            }
        }
        else if (kind == AttackStepKind.NaturalSequence)
        {
            // A sunder gives up a natural attack that can sunder (PHB p.158, CMB-102); other maneuvers the next unused one.
            naturalAttackIndex = forSunder && IsNaturalManeuverAttacker(attacker)
                ? GetManeuverSunderNaturalAttackIndex(attacker, out givesUpHasteExtraAttack)
                : GetManeuverNaturalAttackIndex(attacker, out givesUpHasteExtraAttack);
            if (forSunder && IsNaturalManeuverAttacker(attacker) && naturalAttackIndex < 0)
            {
                reason = "The next natural attack deals no slashing or bludgeoning damage, so it cannot sunder (PHB p.158).";
                return false;
            }
        }
        bool committed;
        if (iterativeOnly)
        {
            committed = attacker.TryCommitAttack(AttackStepKind.MainHand, out int step, out reason);
            if (committed)
            {
                attackBonusUsed = attacker.GetMainHandAttackStepBAB(step);
                attacker.ProgressiveAttackPool.RecordSubstituteNaturalAttack(-1); // an iterative step gives up no natural attack
            }
        }
        else
        {
            committed = attacker.TryCommitManeuverSubstituteStep(naturalAttackIndex, out attackBonusUsed, out _, out reason, givesUpHasteExtraAttack);
        }

        if (!committed)
        {
            if (string.IsNullOrWhiteSpace(reason))
                reason = $"No {maneuverLabel.ToLowerInvariant()} attacks remaining this turn.";
            return false;
        }

        if (kind == AttackStepKind.NaturalSequence)
        {
            // The natural attack given up is spent, so the Attack and natural-attack buttons skip it.
            // Haste's extra attack given up is marked by TryCommitManeuverSubstituteStep instead.
            if (givesUpHasteExtraAttack)
            {
                Debug.Log($"[{maneuverLabel}][Flow] Replaces Haste's extra natural attack (at the {attacker.Stats.GetNaturalAttackAtSequenceIndex(naturalAttackIndex)?.Name ?? "?"} bonus).");
            }
            else if (naturalAttackIndex >= 0 && attacker == ActivePC)
            {
                _usedNaturalAttackSequenceIndices.Add(naturalAttackIndex);
                Debug.Log($"[{maneuverLabel}][Flow] Replaces natural attack #{naturalAttackIndex + 1} ({attacker.Stats.GetNaturalAttackAtSequenceIndex(naturalAttackIndex)?.Name ?? "?"}).");
            }
        }
        else
        {
            attackBonusUsed += TwoWeaponMainHandPenalty(attacker, intent);
        }

        if (_isInAttackSequence && _attackingCharacter == attacker && !HasMoreAttacksAvailable())
            EndAttackSequence();

        return true;
    }

    private bool TryConsumeMainHandManeuverAttackAction(CharacterController attacker, string maneuverLabel, out int attackBonusUsed, out int attacksRemaining, out string reason, bool iterativeOnly = false,
        int naturalAttackIndexOverride = -1, bool hasteOverride = false, AttackIntent intent = null)
    {
        attacksRemaining = 0;

        if (!TryCommitMainHandManeuverStep(attacker, maneuverLabel, out attackBonusUsed, out reason, iterativeOnly,
                naturalAttackIndexOverride: naturalAttackIndexOverride, hasteOverride: hasteOverride, intent: intent))
            return false;

        attacksRemaining = GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly);
        Debug.Log($"[{maneuverLabel}][Flow] Consumed main-hand maneuver attack at BAB {CharacterStats.FormatMod(attackBonusUsed)}; remaining={attacksRemaining}");
        return true;
    }

    // Once grappling, each attack can be a grapple action (PHB p.156: one in place of each of your attacks, at
    // successively lower BAB). Every grapple action that takes an attack (damage, pin, escape check, light weapon,
    // unarmed strike, opponent's weapon) is an iterative step at its iterative BAB, for every creature, so its grapple
    // check rolls at that BAB. The grapple attack of a creature fighting with its natural attacks is ONE natural attack
    // (MM p.314), made at that attack's own bonus and giving up that natural attack (CMB-127); it too takes one step of
    // the BAB ladder (owner interpretation 2026-10-11, CMB-146), so a lion (BAB +3) makes one grapple action a turn. Both kinds
    // share the step counter. The rake is its own grapple action (GrappleActionType.Rake, CMB-144).

    /// <summary>
    /// True when <paramref name="actionType"/>, made by a grappling <paramref name="attacker"/>, is a grapple natural
    /// attack: Attack Unarmed by a creature fighting with its natural attacks (CMB-127), or by one holding a weapon while
    /// a natural attack it can make in the grapple is left (CMB-145). The first takes a natural step, the second an
    /// iterative one; every other grapple action takes an iterative step.
    /// </summary>
    public static bool IsGrappleNaturalAttackStep(CharacterController attacker, GrappleActionType? actionType)
        => attacker != null
            && actionType == GrappleActionType.AttackUnarmed
            && attacker.IsGrappling()
            && attacker.UsesNaturalAttacksForGrappleAttack();

    /// <summary>
    /// Grapple natural attacks still available this turn: steps left on the BAB ladder (PHB p.156, CMB-146), capped by
    /// the natural steps and the natural attacks left to choose from (the active PC's buttons' record included).
    /// </summary>
    private int GetRemainingGrappleNaturalAttackSteps(CharacterController attacker)
    {
        if (attacker == null || !attacker.IsGrappling() || !attacker.UsesNaturalAttacksForGrappleAttack())
            return 0;

        int steps = GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly: false);
        return Mathf.Min(steps, attacker.GetRemainingGrappleNaturalAttackCount(index => IsNaturalAttackSequenceIndexUsed(attacker, index)));
    }

    /// <summary>
    /// Whether <paramref name="attacker"/> can take a grapple action that uses an attack: start a grapple when not
    /// grappling; once grappling, <paramref name="actionType"/> (an iterative step, or a natural step for a grapple
    /// natural attack). With no action type, whether any such grapple action is available.
    /// </summary>
    public bool CanUseGrappleAttackOption(CharacterController attacker, GrappleActionType? actionType = null)
        => GetRemainingGrappleAttackActions(attacker, actionType) > 0;

    /// <summary>
    /// Grapple actions of this kind still available this turn (see <see cref="CanUseGrappleAttackOption"/>). With no
    /// action type, the larger of the iterative and the grapple natural attack counts.
    /// </summary>
    public int GetRemainingGrappleAttackActions(CharacterController attacker, GrappleActionType? actionType = null)
    {
        if (attacker == null || attacker.Actions == null)
            return 0;

        // A holder with one body part after Improved Grab (MM p.310) is not grappling: its one grapple action is the
        // Damage check against the creature it holds, an iterative step (CMB-163). It starts no other grapple.
        if (attacker.IsHoldingWithImprovedGrab())
        {
            return actionType == GrappleActionType.DamageOpponent && attacker.IsGrappleActionAvailableToImprovedGrabHolder(GrappleActionType.DamageOpponent, out _)
                ? GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly: true)
                : 0;
        }

        if (!attacker.IsGrappling())
        {
            // One grapple link per creature: a creature held with one body part is grappled, so it is IsGrappling (CMB-163).
            return attacker.CanUseStandardGrapple() && !attacker.IsInAnyGrappleLink(out _)
                ? GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly: false)
                : 0;
        }

        if (IsGrappleNaturalAttackStep(attacker, actionType))
            return GetRemainingGrappleNaturalAttackSteps(attacker);

        int iterative = GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly: true);
        if (actionType.HasValue)
            return iterative;

        return Mathf.Max(iterative, GetRemainingGrappleNaturalAttackSteps(attacker));
    }

    /// <summary>
    /// The BAB the next grapple action of this kind uses: the iterative step's BAB (its grapple check), or for a
    /// grapple natural attack the BAB of the natural attack it makes by default. With no action type, the iterative
    /// step's while one is left, else the grapple natural attack's.
    /// </summary>
    public int GetCurrentGrappleAttackBonus(CharacterController attacker, GrappleActionType? actionType = null)
    {
        if (!CanUseGrappleAttackOption(attacker, actionType))
            return 0;

        if (attacker.IsHoldingWithImprovedGrab())
            return GetCurrentMainHandManeuverAttackBonusForUI(attacker, iterativeOnly: true, grappleAction: true);

        if (!attacker.IsGrappling())
            return GetCurrentMainHandManeuverAttackBonusForUI(attacker, iterativeOnly: false);

        bool naturalStep = IsGrappleNaturalAttackStep(attacker, actionType)
            || (!actionType.HasValue && GetRemainingMainHandManeuverAttackActions(attacker, iterativeOnly: true) <= 0);
        if (!naturalStep)
            return GetCurrentMainHandManeuverAttackBonusForUI(attacker, iterativeOnly: true, grappleAction: true);

        CharacterController.GrappleNaturalAttackOption option = attacker.GetDefaultGrappleNaturalAttackOption(GetGrappleNaturalAttackOptionsFor(attacker));
        return option.NaturalAttackIndex >= 0 ? attacker.GetNaturalAttackStepBAB(option.NaturalAttackIndex) : 0;
    }

    /// <summary>
    /// Commits the attack step a grapple action takes (PHB p.156): starting a grapple replaces an attack (CMB-102);
    /// once grappling, an iterative step, or for a grapple natural attack (<see cref="IsGrappleNaturalAttackStep"/>,
    /// CMB-127) the natural attack <paramref name="naturalAttackIndex"/> and <paramref name="naturalAttackIsHasteExtra"/>
    /// name, which is given up; with -1 the attacker's default option (highest bonus). A grapple natural attack with no
    /// natural attack left, or one already used, is refused before the step is spent. <paramref name="attacksRemaining"/>
    /// counts every grapple action still available.
    /// </summary>
    private bool TryConsumeGrappleAttackAction(CharacterController attacker, out int attackBonusUsed, out int attacksRemaining, out string reason,
        GrappleActionType? actionType = null, int naturalAttackIndex = -1, bool naturalAttackIsHasteExtra = false, AttackIntent intent = null)
    {
        attackBonusUsed = 0;
        attacksRemaining = 0;
        reason = string.Empty;

        if (attacker == null)
        {
            reason = "No attacker available.";
            return false;
        }

        // A holder with one body part (MM p.310): its Damage check against the held creature takes an iterative step
        // (CMB-163); nothing else.
        if (attacker.IsHoldingWithImprovedGrab())
        {
            if (actionType != GrappleActionType.DamageOpponent
                || !attacker.IsGrappleActionAvailableToImprovedGrabHolder(GrappleActionType.DamageOpponent, out reason))
            {
                if (string.IsNullOrEmpty(reason))
                    attacker.IsGrappleActionAvailableToImprovedGrabHolder(actionType ?? GrappleActionType.PinOpponent, out reason);
                return false;
            }

            if (!TryConsumeMainHandManeuverAttackAction(attacker, "Grapple", out attackBonusUsed, out _, out reason, iterativeOnly: true, intent: intent))
                return false;

            attacksRemaining = GetRemainingGrappleAttackActions(attacker, GrappleActionType.DamageOpponent);
            return true;
        }

        bool isAlreadyGrappling = attacker.IsGrappling();
        if (!isAlreadyGrappling && !attacker.CanUseStandardGrapple())
        {
            reason = "Standard grapple is not available";
            return false;
        }

        // One grapple link per creature (CMB-163).
        if (!isAlreadyGrappling && attacker.IsInAnyGrappleLink(out CharacterController linked))
        {
            reason = $"already in a grapple with {(linked != null && linked.Stats != null ? linked.Stats.CharacterName : "another creature")}";
            return false;
        }

        if (!isAlreadyGrappling)
            return TryConsumeMainHandManeuverAttackAction(attacker, "Grapple", out attackBonusUsed, out attacksRemaining, out reason, intent: intent);

        bool naturalStep = IsGrappleNaturalAttackStep(attacker, actionType);
        if (naturalStep)
        {
            if (naturalAttackIndex < 0)
            {
                CharacterController.GrappleNaturalAttackOption option = attacker.GetDefaultGrappleNaturalAttackOption(GetGrappleNaturalAttackOptionsFor(attacker));
                naturalAttackIndex = option.NaturalAttackIndex;
                naturalAttackIsHasteExtra = option.IsHasteExtraAttack;
            }

            if (naturalAttackIndex < 0)
            {
                reason = "no natural attack is left this turn";
                return false;
            }

            // A grapple natural attack takes the place of one of the creature's iterative attacks (PHB p.156; owner
            // interpretation 2026-10-11, CMB-146): refused, with nothing spent, when the BAB ladder is used up.
            if (!attacker.HasGrappleNaturalAttackLadderStep(out reason))
                return false;

            // A creature holding a weapon makes its natural attack in an iterative step (PHB p.156; CMB-145, combat basics
            // step 21): the shared commit uses up the natural attack and names it for the resolver.
            if (!attacker.UsesInnateNaturalAttackSequence())
            {
                if (!attacker.TryCommitGrappleNaturalAttackStep(naturalAttackIndex, naturalAttackIsHasteExtra, out attackBonusUsed, out _, out reason))
                    return false;
                if (_isInAttackSequence && _attackingCharacter == attacker && !HasMoreAttacksAvailable())
                    EndAttackSequence();
                attacksRemaining = GetRemainingGrappleAttackActions(attacker);
                return true;
            }
        }
        else
        {
            naturalAttackIndex = -1;
            naturalAttackIsHasteExtra = false;
        }

        if (!TryConsumeMainHandManeuverAttackAction(attacker, "Grapple", out attackBonusUsed, out _, out reason,
                iterativeOnly: !naturalStep,
                naturalAttackIndexOverride: naturalAttackIndex, hasteOverride: naturalAttackIsHasteExtra, intent: intent))
            return false;

        attacksRemaining = GetRemainingGrappleAttackActions(attacker);
        return true;
    }

    // Bull rush is a standard action (or the end of a charge) for every creature, never one attack
    // of a full attack (PHB p.141 Table 8-2, p.154; CMB-102). Target legality is
    // CharacterController.CanBullRush.
    public bool CanUseBullRushAttackOption(CharacterController attacker)
        => attacker?.Actions != null && attacker.Actions.HasStandardAction && !attacker.IsGrappling();

    public bool CanUseTripAttackOption(CharacterController attacker)
        => CanUseMainHandManeuverAttackOption(attacker, "Trip");

    public int GetRemainingTripAttackActions(CharacterController attacker)
        => GetRemainingMainHandManeuverAttackActions(attacker);

    public int GetCurrentTripAttackBonus(CharacterController attacker)
        => GetCurrentMainHandManeuverAttackBonusForUI(attacker);

    private bool TryConsumeTripAttackAction(CharacterController attacker, out int attackBonusUsed, out int attacksRemaining, out string reason, AttackIntent intent = null)
        => TryConsumeMainHandManeuverAttackAction(attacker, "Trip", out attackBonusUsed, out attacksRemaining, out reason, intent: intent);

    public List<CharacterController> GetAdjacentHelplessEnemiesForCoupDeGrace(CharacterController attacker)
    {
        var adjacentHelpless = new List<CharacterController>();
        if (attacker == null || attacker.Stats == null)
            return adjacentHelpless;

        List<CharacterController> all = GetAllCharacters();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate == attacker || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (!TeamUtility.IsEnemy(attacker, candidate))
                continue;

            // Adjacent or in the attacker's own square (CMB-131); the resolver applies the same test.
            if (!attacker.IsInCoupDeGraceReach(candidate))
                continue;

            if (!candidate.IsHelplessForCoupDeGrace())
                continue;

            // A creature immune to critical hits cannot be coup de graced (PHB p.153), so it is no target for the
            // button or the AI, which would otherwise pay the full round and the AoOs before the resolver refuses
            // (CMB-099).
            if (candidate.IsImmuneToCriticalHits())
                continue;

            // A coup de grace is an attack, so a holder may not deliver one to the creature it holds with one body part
            // (MM p.310; delegated RAW reading 2026-10-14, CMB-163). One filter for the PC button, the UI count and the AI.
            if (attacker.IsBarredFromSpecialAttackOn(SpecialAttackType.CoupDeGrace, candidate, out _))
                continue;

            adjacentHelpless.Add(candidate);
        }

        return adjacentHelpless;
    }

    /// <summary>
    /// Whether <paramref name="attacker"/>'s weapon in hand can deliver a coup de grace (PC and NPC alike: the button, the
    /// AI's chooser through <see cref="CanUseCoupDeGraceAttackOption"/>, and the maneuver core's legality): a melee
    /// weapon (unarmed and natural attacks included), or a bow or crossbow, loaded and with ammunition, the target being
    /// adjacent (DMG p.301, PHB p.153; the adjacency is GetAdjacentHelplessEnemiesForCoupDeGrace's and the resolver's;
    /// CMB-249). A sling or another ranged weapon does not serve.
    /// </summary>
    public bool CanDeliverCoupDeGraceWithWeapon(CharacterController attacker, out string reason)
    {
        reason = string.Empty;
        if (attacker == null || attacker.Stats == null)
        {
            reason = "no attacker";
            return false;
        }
        // The weapon must be usable now: a loaded crossbow, and for a prone attacker no ranged weapon but a crossbow (or a
        // shuriken, which delivers no coup de grace), so a prone archer cannot deliver a bow coup de grace (PHB p.151, R1;
        // CanAttackWithWeapon, CMB-196).
        if (!attacker.CanAttackWithEquippedWeapon(out reason))
            return false;
        if (!attacker.IsEquippedWeaponRanged())
            return true;
        ItemData weapon = attacker.GetEquippedMainWeapon();
        if (!CharacterController.IsCoupDeGraceRangedWeapon(weapon))
        {
            reason = "a coup de grace needs a melee weapon, bow or crossbow";
            return false;
        }
        if (weapon.IsProjectileWeapon)
        {
            Inventory inv = Combat_GetCharacterInventory(attacker);
            if (inv != null && !inv.HasAmmo(weapon.RequiresAmmoType))
            {
                reason = "no ammunition for " + weapon.Name;
                return false;
            }
        }
        return true;
    }

    public bool CanUseCoupDeGraceAttackOption(CharacterController attacker)
    {
        if (attacker == null || attacker.Actions == null || attacker.Stats == null)
            return false;

        // The full-round action, or a standard action completing the coup de grace started last turn on its target (PHB
        // p.142; combat basics step 22, StartedFullRoundRules), which is then the only target.
        CharacterController startedOn = attacker.Actions.HasFullRoundAction ? null : StartedFullRoundRules.CompletableCoupDeGraceTarget(attacker);
        if (!attacker.Actions.HasFullRoundAction && startedOn == null)
            return false;

        // A prone attacker may deliver one with a melee weapon or a crossbow: a coup de grace needs only the full-round
        // action and the weapon (DMG p.301, PHB p.153), and it makes no attack roll, so the prone -4 has nothing to apply
        // to (delegated RAW reading 2026-12-19, CMB-249). A bow is still barred to a prone attacker (PHB p.151, R1;
        // CanDeliverCoupDeGraceWithWeapon).
        if (attacker.HasCondition(CombatConditionType.Turned)
            || attacker.HasCondition(CombatConditionType.Pinned)
            || attacker.HasCondition(CombatConditionType.Grappled))
            return false;

        if (!CanDeliverCoupDeGraceWithWeapon(attacker, out _))
            return false;

        List<CharacterController> helpless = GetAdjacentHelplessEnemiesForCoupDeGrace(attacker);
        return startedOn != null ? helpless.Contains(startedOn) : helpless.Count > 0;
    }

    /// <summary>
    /// Whether the player's buttons offer <paramref name="pc"/> a coup de grace: the rule's answer, and under fair information only on a
    /// helpless foe that it sees (<see cref="CoupDeGracePicks"/>, batch 17 step 22). The rule itself and the AI never ask this.
    /// </summary>
    public bool OffersCoupDeGrace(CharacterController pc)
        => CanUseCoupDeGraceAttackOption(pc) && (!PartyView.InForce || CoupDeGracePicks(pc).Count > 0);

    /// <summary>
    /// The helpless foes the buttons offer <paramref name="pc"/> a coup de grace on: those it may be offered (PartyView.Picks); with a
    /// standard action left, the one it began on last turn alone, as <see cref="CanUseCoupDeGraceAttackOption"/> has it (PHB p.142).
    /// </summary>
    internal List<CharacterController> CoupDeGracePicks(CharacterController pc)
    {
        List<CharacterController> picks = PartyView.Picks(pc, GetAdjacentHelplessEnemiesForCoupDeGrace(pc));
        CharacterController startedOn = pc.Actions == null || pc.Actions.HasFullRoundAction ? null : StartedFullRoundRules.CompletableCoupDeGraceTarget(pc);
        return startedOn == null ? picks : picks.FindAll(c => ReferenceEquals(c, startedOn));
    }

    private bool TryConsumeDisarmAttackAction(CharacterController attacker, bool useOffHand, out int attackBonusUsed, out int attacksRemaining, out string reason, out bool usedOffHand, out ItemData disarmWeapon,
        AttackIntent intent = null)
    {
        attackBonusUsed = 0;
        attacksRemaining = 0;
        reason = string.Empty;
        usedOffHand = false;
        disarmWeapon = null;

        if (attacker == null || attacker.Actions == null)
        {
            reason = "No action economy available.";
            return false;
        }

        if (!useOffHand)
        {
            if (!TryCommitMainHandManeuverStep(attacker, "Disarm", out attackBonusUsed, out reason, intent: intent))
                return false;

            usedOffHand = false;
            disarmWeapon = attacker.GetEquippedMainWeapon();
            attacksRemaining = GetRemainingDisarmAttempts(attacker);
            Debug.Log($"[Disarm][Flow] Consumed main-hand disarm attack at BAB {CharacterStats.FormatMod(attackBonusUsed)}.");
            return true;
        }

        if (!CanUseOffHandDisarmAttackOption(attacker))
        {
            reason = "No off-hand disarm attacks remaining this turn.";
            return false;
        }

        ItemData offHandWeapon = attacker.GetOffHandAttackWeapon();
        if (offHandWeapon == null)
        {
            reason = "No valid off-hand weapon equipped.";
            return false;
        }

        int offHandBab = attacker.Stats != null ? attacker.Stats.BaseAttackBonus : 0;
        if (intent != null && intent.TwoWeapon)
            offHandBab += attacker.GetDualWieldPenalties().offPenalty;

        // The off-hand maneuver is one attack of the creature's sequence (PHB p.143).
        if (!attacker.TryCommitAttack(AttackStepKind.OffHand, out _, out reason))
            return false;

        attackBonusUsed = offHandBab;
        usedOffHand = true;
        disarmWeapon = offHandWeapon;
        _offHandAttackUsedThisTurn = true;
        _offHandAttackAvailableThisTurn = attacker.HasOffHandWeaponEquipped();
        attacksRemaining = GetRemainingDisarmAttempts(attacker);
        Debug.Log($"[Disarm][Flow] Consumed off-hand disarm attack at BAB {CharacterStats.FormatMod(attackBonusUsed)}.");
        return true;
    }

    private bool TryConsumeSunderAttackAction(CharacterController attacker, bool useOffHand, out int attackBonusUsed, out int attacksRemaining, out string reason, out bool usedOffHand, out ItemData sunderWeapon,
        AttackIntent intent = null)
    {
        attackBonusUsed = 0;
        attacksRemaining = 0;
        reason = string.Empty;
        usedOffHand = false;
        sunderWeapon = null;

        if (attacker == null || attacker.Actions == null)
        {
            reason = "No action economy available.";
            return false;
        }

        if (!useOffHand)
        {
            if (!TryCommitMainHandManeuverStep(attacker, "Sunder", out attackBonusUsed, out reason, forSunder: true, intent: intent))
                return false;

            usedOffHand = false;
            sunderWeapon = attacker.GetEquippedMainWeapon();
            attacksRemaining = GetRemainingSunderAttempts(attacker);
            Debug.Log($"[Sunder][Flow] Consumed main-hand sunder attack at BAB {CharacterStats.FormatMod(attackBonusUsed)}.");
            return true;
        }

        if (!CanUseOffHandSunderAttackOption(attacker))
        {
            reason = "No off-hand sunder attacks remaining this turn.";
            return false;
        }

        ItemData offHandWeapon = attacker.GetOffHandAttackWeapon();
        if (offHandWeapon == null)
        {
            reason = "No valid off-hand weapon equipped.";
            return false;
        }

        int offHandBab = attacker.Stats != null ? attacker.Stats.BaseAttackBonus : 0;
        if (intent != null && intent.TwoWeapon)
            offHandBab += attacker.GetDualWieldPenalties().offPenalty;

        // The off-hand maneuver is one attack of the creature's sequence (PHB p.143).
        if (!attacker.TryCommitAttack(AttackStepKind.OffHand, out _, out reason))
            return false;

        attackBonusUsed = offHandBab;
        usedOffHand = true;
        sunderWeapon = offHandWeapon;
        _offHandAttackUsedThisTurn = true;
        _offHandAttackAvailableThisTurn = attacker.HasOffHandWeaponEquipped();
        attacksRemaining = GetRemainingSunderAttempts(attacker);
        Debug.Log($"[Sunder][Flow] Consumed off-hand sunder attack at BAB {CharacterStats.FormatMod(attackBonusUsed)}.");
        return true;
    }

    private bool CanUseImprovedFeintAsMove(CharacterController actor)
    {
        if (actor == null || actor.Stats == null || !actor.Stats.HasFeat("Improved Feint"))
            return false;

        return actor.Actions.HasMoveAction || actor.Actions.CanConvertStandardToMove;
    }

    private bool TryConsumeFeintAction(CharacterController attacker, out string actionLabel)
    {
        actionLabel = "";
        if (attacker == null)
            return false;

        if (CanUseImprovedFeintAsMove(attacker))
        {
            if (attacker.Actions.HasMoveAction)
                attacker.Actions.UseMoveAction();
            else
                attacker.Actions.ConvertStandardToMove();

            actionLabel = "move action (Improved Feint)";
            return true;
        }

        if (attacker.CommitStandardAction())
        {
            actionLabel = "standard action";
            return true;
        }

        return false;
    }

    private void HandleDisarmTargetClick(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null)
        {
            ShowActionChoices();
            return;
        }

        if (!target.HasDisarmableWeaponEquipped())
        {
            string targetName = target.Stats != null ? target.Stats.CharacterName : "Target";
            Debug.Log($"[Disarm][Flow] Invalid target selected: {targetName} has no disarmable weapon equipped.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{PartyLog.Who(target, targetName)} has no weapon to disarm!"));

            // Do not consume any attack action; allow selecting another target.
            ShowSpecialAttackTargets(attacker, SpecialAttackType.Disarm);
            return;
        }

        // The attacker picks the held item (PHB p.155; D15): the UI decider's menu (at once with one item), the AI's profile otherwise.
        ManeuverDeciders.For(attacker).ChooseItem(this, attacker, target, SpecialAttackType.Disarm, selectedSlot =>
        {
            if (!selectedSlot.HasValue)
            {
                if (CurrentPhase == TurnPhase.PCTurn && ActivePC == attacker && attacker.Actions.HasStandardAction)
                    ShowSpecialAttackTargets(attacker, SpecialAttackType.Disarm);
                else
                    ShowActionChoices();
                return;
            }

            BeginDisarmSequence(attacker, target, selectedSlot);
            ExecuteSpecialAttack(attacker, target, SpecialAttackType.Disarm, selectedSlot);
        });
    }

    private void HandleSunderTargetClick(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null)
        {
            ShowActionChoices();
            return;
        }

        if (!target.HasSunderableItemEquipped())
        {
            string targetName = target.Stats != null ? target.Stats.CharacterName : "Target";
            Debug.Log($"[Sunder][Flow] Invalid target selected: {targetName} has no sunderable item equipped.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{PartyLog.Who(target, targetName)} has no item to sunder!"));

            // Do not consume any attack action; allow selecting another target.
            ShowSpecialAttackTargets(attacker, SpecialAttackType.Sunder);
            return;
        }

        // The attacker picks the item (PHB p.158; D15): the UI decider's menu (at once with one item), the AI's profile otherwise.
        ManeuverDeciders.For(attacker).ChooseItem(this, attacker, target, SpecialAttackType.Sunder, selectedSlot =>
        {
            if (!selectedSlot.HasValue)
            {
                if (CurrentPhase == TurnPhase.PCTurn && ActivePC == attacker && attacker.Actions.HasStandardAction)
                    ShowSpecialAttackTargets(attacker, SpecialAttackType.Sunder);
                else
                    ShowActionChoices();
                return;
            }

            BeginSunderSequence(attacker, target, selectedSlot);
            ExecuteSpecialAttack(attacker, target, SpecialAttackType.Sunder, sunderTargetSlot: selectedSlot);
        });
    }

    private void BeginDisarmSequence(CharacterController attacker, CharacterController target, EquipSlot? targetSlot)
    {
        _isDisarmSequenceActive = attacker != null && target != null;
        _disarmInitiator = attacker;
        _disarmTarget = target;
        _disarmTargetSlot = targetSlot;
        _disarmAttemptNumber = 0;

        Debug.Log($"[Disarm][Flow] BeginDisarmSequence attacker={(attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "<null>")} target={(target != null && target.Stats != null ? target.Stats.CharacterName : "<null>")} slot={(targetSlot.HasValue ? targetSlot.Value.ToString() : "Auto")}");
    }

    private void ClearDisarmSequenceState()
    {
        Debug.Log($"[Disarm][Flow] ClearDisarmSequenceState previousState active={_isDisarmSequenceActive} attempt={_disarmAttemptNumber} attacker={(_disarmInitiator != null && _disarmInitiator.Stats != null ? _disarmInitiator.Stats.CharacterName : "<null>")} target={(_disarmTarget != null && _disarmTarget.Stats != null ? _disarmTarget.Stats.CharacterName : "<null>")}");

        _isDisarmSequenceActive = false;
        _disarmInitiator = null;
        _disarmTarget = null;
        _disarmTargetSlot = null;
        _disarmAttemptNumber = 0;
    }

    private void BeginSunderSequence(CharacterController attacker, CharacterController target, EquipSlot? targetSlot)
    {
        _isSunderSequenceActive = attacker != null && target != null;
        _sunderInitiator = attacker;
        _sunderTarget = target;
        _sunderTargetSlot = targetSlot;
        _sunderAttemptNumber = 0;

        Debug.Log($"[Sunder][Flow] BeginSunderSequence attacker={(attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "<null>")} target={(target != null && target.Stats != null ? target.Stats.CharacterName : "<null>")} slot={(targetSlot.HasValue ? targetSlot.Value.ToString() : "Auto")}");
    }

    private void ClearSunderSequenceState()
    {
        Debug.Log($"[Sunder][Flow] ClearSunderSequenceState previousState active={_isSunderSequenceActive} attempt={_sunderAttemptNumber} attacker={(_sunderInitiator != null && _sunderInitiator.Stats != null ? _sunderInitiator.Stats.CharacterName : "<null>")} target={(_sunderTarget != null && _sunderTarget.Stats != null ? _sunderTarget.Stats.CharacterName : "<null>")}");

        _isSunderSequenceActive = false;
        _sunderInitiator = null;
        _sunderTarget = null;
        _sunderTargetSlot = null;
        _sunderAttemptNumber = 0;
    }

    /// <summary>
    /// The push and follow after a successful bull rush (PHB p.154), shared by the PC standard bull
    /// rush (ExecuteSpecialAttack), the NPC executor (TryNPCSpecialAttackIfBeneficial) and the charge
    /// bull rush (ResolveChargeBullRush). The attacker decides first: push the defender 5 ft and stay,
    /// or move with it and push 1 to maxIfFollowing squares (1 + margin / 5, capped by the attacker's
    /// movement limit; <see cref="BullRushRules"/>). An attacker that cannot move (limit 0: prone,
    /// entangled, after a 5-foot step, a charge that used all its movement) is not asked and pushes
    /// 5 ft. A controllable attacker picks in the CombatUI prompt, any other attacker through the AI
    /// hook (AIService.ChooseBullRushPush, CMB-098). Then <see cref="ExecuteBullRushMovement"/> moves
    /// both square by square with their AoOs. When an AoO drops either participant this checks
    /// victory and the party's defeat (CORE-011). Synchronous apart from the PC prompt, so the NPC
    /// path (onComplete null) finishes before this returns. <paramref name="onComplete"/> receives
    /// true when the attacker ends the bull rush dead, dying or unconscious.
    /// <paramref name="diagonalsMovedThisCharge"/> continues the 5-10-5 diagonal count of a charge
    /// path. Opponents that already had their movement opportunity against the attacker this round (a
    /// charge path, a move action before a standard bull rush) get no further AoO as it follows: the
    /// follow reads and writes the attacker's round record (ThreatSystem.HasHadMovementOpportunity,
    /// PHB p.138, owner ruling 2026-10-08, CMB-128). An AoO at the bull rush's start is not a
    /// movement opportunity and is not recorded (follows from the owner decision 2026-10-07 that the
    /// entry is the bull rush's own provocation, not movement).
    /// </summary>
    private void ResolveBullRushPushAndFollow(
        CharacterController attacker,
        CharacterController target,
        SpecialAttackResult bullRushResult,
        bool isCharge,
        int squaresMovedThisCharge,
        System.Action<bool> onComplete,
        int diagonalsMovedThisCharge = 0,
        IManeuverDecider decider = null)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null
            || bullRushResult == null || !bullRushResult.Success)
        {
            onComplete?.Invoke(false);
            return;
        }

        int margin = bullRushResult.CheckTotal - bullRushResult.OpposedTotal;
        Vector2Int direction = BullRushRules.GetPushDirection(attacker, target);
        bool diagonal = direction.x != 0 && direction.y != 0;
        int movementLimit = BullRushRules.GetMovementLimitSquares(attacker, isCharge, squaresMovedThisCharge);
        int maxIfFollowing = BullRushRules.GetMaxPushSquares(margin, true, movementLimit, diagonal, isCharge ? diagonalsMovedThisCharge : 0);

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", maxIfFollowing > 0
            ? $"Result: {PartyLog.Who(attacker)} wins ({bullRushResult.CheckTotal} vs {bullRushResult.OpposedTotal}, margin {margin}). "
              + $"Push 5 ft and stay, or move with {PartyLog.Who(target)} up to {maxIfFollowing * 5} ft (movement limit {movementLimit * 5} ft)."
            : $"Result: {PartyLog.Who(attacker)} wins ({bullRushResult.CheckTotal} vs {bullRushResult.OpposedTotal}, margin {margin}). "
              + $"{PartyLog.Who(attacker)} cannot move with {PartyLog.Who(target)} now, so the push is 5 ft."));

        // Nothing to decide when the first square is already blocked.
        if (Grid == null || !Grid.CanPlaceCreature(target.GridPosition + direction, target.GetVisualSquaresOccupied(), target))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{PartyLog.Who(target)} cannot be pushed; path is blocked."));
            onComplete?.Invoke(false);
            return;
        }

        void Execute(bool follow, int squares)
        {
            follow &= maxIfFollowing > 0;
            int pushSquares = follow ? Mathf.Clamp(squares, 1, maxIfFollowing) : 1;
            BullRushMovementOutcome movement = ExecuteBullRushMovement(attacker, target, direction, pushSquares, follow);
            bool attackerDown = ThreatSystem.IsMoverIncapacitated(attacker);

            // CORE-011: an AoO during the push or follow may end the combat, on every path.
            if (movement.SomeoneDropped && CurrentPhase != TurnPhase.CombatOver)
            {
                RegisterDefeatedEnemyForXP(target, "BullRush.MovementAoO");
                RegisterDefeatedEnemyForXP(attacker, "BullRush.MovementAoO");
                EvaluateCombatEnd("BullRush.MovementAoO");
            }

            onComplete?.Invoke(attackerDown);
        }

        if (maxIfFollowing <= 0)
        {
            Execute(false, 1);
            return;
        }

        // Stay or follow, and how far: the attacker's decider (IManeuverDecider.ChooseBullRushPush, batch 12 step 19): the
        // maneuver request's (ExecuteManeuver passes ManeuverRequest.Decider, so an AI-run creature on the NPC turn path
        // answers through the AI), else, for the charge bull rush, the attacker's own (the UI prompt for a controllable
        // attacker, the AI profile otherwise).
        (decider ?? ManeuverDeciders.For(attacker)).ChooseBullRushPush(this, attacker, target, maxIfFollowing, (follow, squares) => Execute(follow, squares));
    }

    /// <summary>
    /// Bull rush push decision for a non-controllable attacker (CMB-098): AIService.ChooseBullRushPush,
    /// which asks the AI profile. Returns the squares to push (1 when not following).
    /// </summary>
    private int ChooseBullRushPushForAI(CharacterController attacker, CharacterController target, int maxIfFollowing, out bool follow)
    {
        if (_aiService != null)
            return _aiService.ChooseBullRushPush(attacker, target, maxIfFollowing, out follow);

        follow = true;
        return Mathf.Max(1, maxIfFollowing);
    }

    /// <summary>Set by <see cref="ResolveBullRushPushAndFollowCoroutine"/> when the attacker ends the push dead, dying or unconscious.</summary>
    private sealed class BullRushPushCoroutineOutcome
    {
        public bool AttackerIncapacitated;
    }

    private IEnumerator ResolveBullRushPushAndFollowCoroutine(
        CharacterController attacker,
        CharacterController target,
        SpecialAttackResult bullRushResult,
        bool isCharge,
        int squaresMovedThisCharge,
        int diagonalsMovedThisCharge = 0,
        BullRushPushCoroutineOutcome outcome = null)
    {
        bool finished = false;
        ResolveBullRushPushAndFollow(attacker, target, bullRushResult, isCharge, squaresMovedThisCharge,
            attackerDown =>
            {
                if (outcome != null)
                    outcome.AttackerIncapacitated = attackerDown;
                finished = true;
            },
            diagonalsMovedThisCharge);

        while (!finished)
            yield return null;
    }

    /// <summary>What <see cref="ExecuteBullRushMovement"/> did.</summary>
    private struct BullRushMovementOutcome
    {
        public int Pushed;
        public int Followed;
        public bool SomeoneDropped;
    }

    /// <summary>
    /// Moves the defender up to <paramref name="pushSquares"/> squares along <paramref name="direction"/>,
    /// one square at a time (forced movement, markAsMoved false). The first square is the base 5-ft
    /// push and needs no following. When the attacker follows, each step is one joint move: the
    /// attacker moves into the squares the defender vacates, and every square beyond the first is
    /// pushed only if the attacker moves with the defender on that step (PHB p.154). So the push
    /// ends as soon as the attacker cannot follow: its footprint is blocked, an AoO stops it
    /// (ThreatSystem.ShouldStopMovementAfterAoO) or it is incapacitated. Each step must fit the
    /// mover's whole footprint (SquareGrid.CanPlaceCreature). Before each step each mover provokes
    /// from every opponent threatening a square it leaves, except the other participant (PHB p.154):
    /// each mover at most once per opponent per round, shared with its other movement this round
    /// (PHB p.138, owner ruling 2026-10-08, CMB-128; for the pushed defender owner interpretation
    /// 2026-10-11, CMB-150: the push shares the defender's round record). Each
    /// such AoO may strike the other participant instead (<see cref="ResolveBullRushAoO"/>). Owner decision 2026-10-07: a push interrupted by an
    /// AoO goes on unless the defender dies (or leaves the combat), so a defender knocked prone,
    /// dying or unconscious keeps being pushed; a push into an occupied square or a wall stops
    /// there. The squares beyond the first still need the attacker to move with the defender (PHB
    /// p.154), so an AoO that stops or drops the follower ends them. The follower moves with
    /// MoveToCell (markAsMoved true: no 5-foot step afterwards, PHB p.144) and nothing records the
    /// squares followed: owner ruling 2026-10-08 (CMB-129), after a standard bull rush the follow and
    /// the move action are independent in both directions (BullRushRules.GetMovementLimitSquares).
    /// Logs only what happened.
    /// </summary>
    private BullRushMovementOutcome ExecuteBullRushMovement(
        CharacterController attacker,
        CharacterController target,
        Vector2Int direction,
        int pushSquares,
        bool follow)
    {
        string attackerName = attacker.Stats.CharacterName;
        string targetName = target.Stats.CharacterName;
        var outcome = new BullRushMovementOutcome();

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", follow
            ? $"{PartyLog.Who(attacker, attackerName)} moves with {PartyLog.Who(target, targetName)}, pushing up to {pushSquares} square{(pushSquares == 1 ? string.Empty : "s")} ({pushSquares * 5} feet)."
            : $"{PartyLog.Who(attacker, attackerName)} pushes {PartyLog.Who(target, targetName)} 5 feet and stays."));

        bool obstructed = false;
        string pushStopReason = null;
        string followStopReason = null;

        for (int step = 1; step <= pushSquares; step++)
        {
            bool baseStep = step == 1;
            if (IsBullRushDefenderGone(target))
            {
                pushStopReason = $"{targetName} is dead";
                break;
            }

            Vector2Int targetNext = target.GridPosition + direction;
            if (!CanBullRushMoverEnter(target, targetNext))
            {
                obstructed = true;
                break;
            }

            // The attacker's half of the joint step, resolved first: past the base square the
            // defender moves only if the attacker can move with it.
            bool attackerMoves = follow;
            Vector2Int attackerNext = attacker.GridPosition + direction;
            if (follow)
            {
                string why = null;
                if (ThreatSystem.IsMoverIncapacitated(attacker))
                {
                    why = "incapacitated";
                }
                else if (!CanBullRushFollowerEnter(attacker, target, attackerNext))
                {
                    why = "blocked path";
                }
                else
                {
                    ThreatSystem.MoverAoOSnapshot before = ThreatSystem.CaptureMoverState(attacker);
                    outcome.SomeoneDropped |= ResolveBullRushStepAoOs(attacker, target, attackerNext, "following");
                    if (ThreatSystem.ShouldStopMovementAfterAoO(attacker, before, out string stopReason))
                        why = stopReason;
                }

                if (why != null)
                {
                    followStopReason = why;
                    if (!baseStep)
                        break;
                    attackerMoves = false;
                }
            }

            outcome.SomeoneDropped |= ResolveBullRushStepAoOs(target, attacker, targetNext, "pushed");
            if (IsBullRushDefenderGone(target))
            {
                pushStopReason = $"{targetName} is dead";
                break;
            }

            // A push AoO that strays into the follower can drop it; past the base square that ends the push.
            if (attackerMoves && ThreatSystem.IsMoverIncapacitated(attacker))
            {
                followStopReason = "incapacitated";
                attackerMoves = false;
                if (!baseStep)
                    break;
            }

            SquareCell targetCell = Grid.GetCell(targetNext);
            if (targetCell != null)
                target.MoveToCell(targetCell, markAsMoved: false, forced: true);
            if (target.GridPosition != targetNext)
            {
                obstructed = true;
                break;
            }

            outcome.Pushed++;

            if (attackerMoves)
            {
                SquareCell attackerCell = Grid.GetCell(attackerNext);
                Vector2Int attackerFrom = attacker.GridPosition;
                if (attackerCell != null)
                    attacker.MoveToCell(attackerCell);
                // The follow is the attacker's own movement: a flier's counts toward its minimum forward speed and takes it
                // off if it had landed (DMG p.20; batch 16 step 7 review).
                if (attacker.GridPosition == attackerNext)
                    attacker.TrackFlightStep(attackerFrom, attackerNext, attacker.ElevationFeet, attacker.ElevationFeet);
                if (attacker.GridPosition != attackerNext)
                {
                    followStopReason = "blocked path";
                    break;
                }

                outcome.Followed++;
            }

            if (!follow || followStopReason != null)
                break;
        }

        int pushed = outcome.Pushed;
        if (pushed > 0)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↗", $"{PartyLog.Who(target, targetName)} is pushed back {pushed} square{(pushed == 1 ? string.Empty : "s")} ({pushed * 5} feet)."));
        else if (obstructed)
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{PartyLog.Who(target, targetName)} cannot be pushed; path is blocked."));

        if (follow)
        {
            int followed = outcome.Followed;
            if (followed > 0)
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(attacker, attackerName)} moves with {PartyLog.Who(target, targetName)} {followed} square{(followed == 1 ? string.Empty : "s")} ({followed * 5} feet)."));
            if (followStopReason != null)
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", (followed > 0
                    ? $"{PartyLog.Who(attacker, attackerName)} stops moving with {PartyLog.Who(target, targetName)} ({followStopReason})"
                    : $"{PartyLog.Who(attacker, attackerName)} cannot move with {PartyLog.Who(target, targetName)} ({followStopReason})")
                    + (pushed > 0 && pushed < pushSquares ? $", so the push ends after {pushed * 5} feet." : ".")));
        }

        if (pushed > 0 && pushed < pushSquares && followStopReason == null)
        {
            string reason = pushStopReason ?? "obstacle reached";
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Push stops after {pushed} square{(pushed == 1 ? string.Empty : "s")} ({reason})."));
        }

        UpdateAllStatsUI();
        return outcome;
    }

    /// <summary>
    /// Resolves the AoOs one bull rush step provokes from <paramref name="mover"/> leaving its current
    /// squares (ThreatSystem.AnalyzePathForAoOs for a one-square path). <paramref name="partner"/> (the
    /// other bull rush participant) gets none. The follower and the pushed defender alike: an opponent whose
    /// movement opportunity against the mover already came in the mover's round gets none, and each opponent
    /// listed now is recorded for that round, whether or not it can make the AoO
    /// (ThreatSystem.RecordMovementOpportunity, PHB p.138, CMB-128). For the pushed defender this is the owner
    /// interpretation of 2026-10-11 (CMB-150): the push shares the defender's per-round movement record, so being
    /// pushed creates no movement opportunity beyond the one PHB p.138 gives each opponent per round. The round is
    /// the defender's own (from the start of its turn to the start of its next), as for its other movement.
    /// Returns true when an AoO left either participant at 0 HP or below.
    /// </summary>
    private bool ResolveBullRushStepAoOs(CharacterController mover, CharacterController partner, Vector2Int next, string context)
    {
        List<AoOThreatInfo> threats = ThreatSystem.AnalyzePathForAoOs(mover, new List<Vector2Int> { next }, GetAllCharacters());
        bool dropped = false;
        for (int i = 0; i < threats.Count; i++)
        {
            CharacterController provoker = threats[i] != null ? threats[i].Threatener : null;
            if (provoker == null || provoker == partner)
                continue;
            ThreatSystem.RecordMovementOpportunity(provoker, mover);
            if (!ThreatSystem.CanMakeAoOAgainst(provoker, mover))
                continue;

            int moverHpBefore = mover.Stats.CurrentHP;
            int partnerHpBefore = partner != null && partner.Stats != null ? partner.Stats.CurrentHP : 0;
            ResolveBullRushAoO(provoker, mover, partner, isFromMovement: true, context: $"Bull Rush ({mover.Stats.CharacterName} {context})");
            UpdateAllStatsUI();

            if ((moverHpBefore > 0 && mover.Stats.CurrentHP <= 0)
                || (partner != null && partner.Stats != null && partnerHpBefore > 0 && partner.Stats.CurrentHP <= 0))
                dropped = true;

            if (ThreatSystem.IsMoverIncapacitated(mover))
                break;
        }

        return dropped;
    }

    private bool CanBullRushMoverEnter(CharacterController mover, Vector2Int baseSquare)
        => Grid != null && Grid.CanPlaceCreature(baseSquare, mover.GetVisualSquaresOccupied(), mover);

    /// <summary>
    /// Whether the follower fits at <paramref name="baseSquare"/> once the defender has moved one square
    /// on (the defender's current squares count as free: both move the same way, so they never overlap).
    /// </summary>
    private bool CanBullRushFollowerEnter(CharacterController follower, CharacterController defender, Vector2Int baseSquare)
        => Grid != null && Grid.CanPlaceCreature(baseSquare, follower.GetVisualSquaresOccupied(), follower,
            additionalIgnoredOccupants: new List<CharacterController> { defender });

    /// <summary>The push stops for a dead defender or one no longer in the combat.</summary>
    private bool IsBullRushDefenderGone(CharacterController target)
        => target == null || target.Stats == null || target.IsDead || target.Stats.IsDead || !IsActiveCombatant(target);

    /// <summary>
    /// Telekinesis's bull rush push (its only caller since the overrun became a move through the defender's space, batch 12
    /// step 20, CMB-116): the target <paramref name="squares"/> away from the source, and, with
    /// <paramref name="allowAttackerFollow"/>, the source into the vacated square. No AoOs.
    /// </summary>
    private void TryPushTargetAway(CharacterController attacker, CharacterController target, int squares, bool allowAttackerFollow)
    {
        if (attacker == null || target == null || target.Stats == null || Grid == null)
            return;

        Vector2Int direction = BullRushRules.GetPushDirection(attacker, target);
        int pushed = 0;
        for (int i = 0; i < Mathf.Max(1, squares); i++)
        {
            Vector2Int next = target.GridPosition + direction;
            if (!CanBullRushMoverEnter(target, next))
                break;
            SquareCell cell = Grid.GetCell(next);
            if (cell != null)
                target.MoveToCell(cell, forced: true);
            if (target.GridPosition != next)
                break;
            pushed++;
        }

        if (pushed <= 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{PartyLog.Who(target)} cannot be pushed; path is blocked."));
            return;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↗", $"{PartyLog.Who(target)} is pushed back {pushed} square{(pushed == 1 ? string.Empty : "s")} ({pushed * 5} feet)."));
        if (!allowAttackerFollow || attacker.Stats == null)
            return;

        int followed = 0;
        for (int i = 0; i < pushed; i++)
        {
            Vector2Int next = attacker.GridPosition + direction;
            if (!CanBullRushMoverEnter(attacker, next))
                break;
            SquareCell cell = Grid.GetCell(next);
            Vector2Int from = attacker.GridPosition;
            if (cell != null)
                attacker.MoveToCell(cell);
            if (attacker.GridPosition != next)
                break;
            attacker.TrackFlightStep(from, next, attacker.ElevationFeet, attacker.ElevationFeet); // a flier's own movement (DMG p.20)
            followed++;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", followed > 0
            ? $"{PartyLog.Who(attacker)} follows {followed} square{(followed == 1 ? string.Empty : "s")}."
            : $"{PartyLog.Who(attacker)} cannot follow due to blocked path."));
    }

    // ── Trip aftermath: the Improved Trip attack and the counter-trip (PHB p.96, p.158; CMB-079) ──
    // One path for every trip the shared resolver (CharacterController.ResolveTrip) settles: the PC
    // wrapper (ExecuteSpecialAttack), the NPC executor (TryNPCSpecialAttackIfBeneficial, which also runs
    // the trip that replaces a step of an NPC attack or full attack), the free trip after a hit
    // (TryResolveFreeTripOnHit) and the free trip after an AoO hit (ThreatSystem.ExecuteAoO). The rules
    // live in CharacterController (CanTrip, CanCounterTrip, ResolveCounterTrip, the Improved Trip
    // attack and its weapon choice); this part makes and logs the follow-up attack after the trip's own
    // log and melee reactions (an unarmed one after the target's AoO, PHB p.139), and asks the defender
    // whether it trips back, whatever its side: a controllable defender through a prompt, an AI-run one
    // through AIService.ShouldCounterTrip (owner ruling 2026-10-08, CMB-136). Every caller runs it after
    // the trip's MeleeReactionService.TriggerReactions (ExecuteAoO after the AoO's own reactions).

    private bool _counterTripPromptOpen;
    private CharacterController _counterTripPromptDefender;
    private CharacterController _counterTripPromptTripper;
    private Action<bool> _counterTripPromptAnswer;

    /// <summary>
    /// True while a controllable defender's counter-trip prompt waits for its answer (PHB p.158). An NPC
    /// coroutine whose trip failed waits on it before its next step (GameManager.RunAttackSequence, the ranged
    /// maneuver paths), so the counter-trip lands before the tripper acts again.
    /// </summary>
    public bool IsAwaitingCounterTripChoice => _counterTripPromptOpen;

    /// <summary>
    /// Settles what follows a trip resolved by the shared resolver; callers run it after the trip's own log
    /// and melee reactions. A landed trip with Improved Trip gets its attack here (PHB p.96,
    /// <see cref="CharacterController.ResolveImprovedTripFollowUp"/>, which re-checks that both sides are up and
    /// the tripper can attack, and picks the weapon: the main weapon, else the off-hand weapon, else an unarmed
    /// strike, else none; owner ruling 2026-10-08, CMB-136), logged with its Concentration check, melee
    /// reactions, death line and the victory or defeat check. An unarmed strike by a tripper without Improved
    /// Unarmed Strike against an armed target provokes the target's AoO first (PHB p.139,
    /// <see cref="ResolveImprovedTripUnarmedAoO"/>). A trip lost at the opposed check
    /// (<see cref="SpecialAttackResult.CounterTripAllowed"/>) lets the defender try to trip back (PHB p.158)
    /// while it is still able (<see cref="CharacterController.CanCounterTrip"/>), whatever its side (owner ruling
    /// 2026-10-08, CMB-136): a controllable defender is asked through a prompt, an AI-run defender decides through
    /// <see cref="AIService.ShouldCounterTrip"/> (the default declines against an ally). <paramref name="onDone"/>
    /// runs once everything is settled: at once, or when the prompt is answered (until then
    /// <see cref="IsAwaitingCounterTripChoice"/> is true).
    /// </summary>
    internal void HandleTripAftermath(CharacterController attacker, CharacterController target, SpecialAttackResult result, Action onDone)
    {
        ResolvePendingImprovedTripAttack(attacker, target, result);

        if (result == null || !result.CounterTripAllowed || attacker == null || target == null
            || CurrentPhase == TurnPhase.CombatOver
            || !target.CanCounterTrip(attacker, out _))
        {
            onDone?.Invoke();
            return;
        }

        // The defender's decider (IManeuverDecider.ChooseCounterTrip, batch 12 step 19): the prompt for a controllable
        // defender (it answers later; IsAwaitingCounterTripChoice is true until then), the AI profile otherwise.
        ManeuverDeciders.For(target).ChooseCounterTrip(this, target, attacker, tripBack =>
        {
            if (CurrentPhase != TurnPhase.CombatOver)
                ResolveCounterTripChoice(target, attacker, tripBack);
            onDone?.Invoke();
        });
    }

    /// <summary>
    /// Makes and reports the Improved Trip attack <paramref name="result"/> still holds (PHB p.96), once:
    /// <see cref="CharacterController.ResolveImprovedTripFollowUp"/> clears the pending flag. An unarmed strike that
    /// provokes gets the target's AoO first (<see cref="ResolveImprovedTripUnarmedAoO"/>). Run after the trip's own
    /// log and melee reactions: by <see cref="HandleTripAftermath"/> for a trip, by <see cref="ResolveCounterTripChoice"/>
    /// for a counter-trip that lands (owner interpretation 2026-10-11, CMB-134), with the counter-tripper as
    /// <paramref name="attacker"/>.
    /// </summary>
    private void ResolvePendingImprovedTripAttack(CharacterController attacker, CharacterController target, SpecialAttackResult result)
    {
        if (result == null || !result.ImprovedTripFollowUpPending || attacker == null || CurrentPhase == TurnPhase.CombatOver)
            return;

        ResolveImprovedTripUnarmedAoO(attacker, target, result);
        attacker.ResolveImprovedTripFollowUp(target, result);
        if (result.FollowUpAttack != null)
            ReportImprovedTripFollowUp(attacker, target, result);
        else if (!string.IsNullOrEmpty(result.FollowUpNote))
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", result.FollowUpNote));
    }

    /// <summary>
    /// PHB p.139: an unarmed attack provokes an attack of opportunity from the armed creature attacked, before the
    /// attack. When the Improved Trip attack still pending on <paramref name="result"/> is such an unarmed strike
    /// (<see cref="CharacterController.DoesImprovedTripAttackProvoke"/>: no Improved Unarmed Strike, an armed target)
    /// and the target threatens the tripper and has an AoO left, the target makes it here, logged, with the casualty
    /// checks. A target on the tripper's own team makes none, as no other AoO source lets a creature take one against
    /// a teammate (ThreatSystem.GetThreateningEnemies). The follow-up then re-checks that the tripper can still attack.
    /// </summary>
    private void ResolveImprovedTripUnarmedAoO(CharacterController attacker, CharacterController target, SpecialAttackResult result)
    {
        if (attacker == null || target == null || attacker.Stats == null || target.Stats == null
            || attacker.Team == target.Team
            || !attacker.DoesImprovedTripAttackProvoke(target, result)
            || !ThreatSystem.CanMakeAoOAgainst(target, attacker)
            || !CombatUtils.IsThreatening(target, attacker))
            return;

        CombatResult aoo = ThreatSystem.ExecuteAoO(target, attacker, trigger: "unarmed");
        if (aoo == null)
            return;

        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"Unarmed attack AoO (Improved Trip attack, PHB p.139): {aoo.GetDetailedSummary()}"));
        if (attacker.Stats.IsDead)
            CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", $"{PartyLog.Who(attacker)} is slain by {PartyLog.Who(target)}'s attack of opportunity!"));

        SettleTripAftermathCasualties("ImprovedTrip.UnarmedAoO", attacker, target);
        UpdateAllStatsUI();
    }

    private void ReportImprovedTripFollowUp(CharacterController attacker, CharacterController target, SpecialAttackResult result)
    {
        CombatResult attack = result.FollowUpAttack;
        CombatUI?.ShowCombatLog(attack.GetAttackBreakdown(result.FollowUpLabel));

        // Concentration per damage instance (PHB p.70) and melee reactions, as for any melee attack.
        if (attack.Hit && attack.TotalDamage > 0)
            CheckConcentrationOnDamage(target, attack.TotalDamage);
        if (attack.Hit && !attack.IsRangedAttack)
            MeleeReactionService.TriggerReactions(attacker, target, attack);

        if (target != null && target.Stats != null && target.Stats.IsDead)
            CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", $"{PartyLog.Who(target)} is slain by {PartyLog.Who(attacker)}'s Improved Trip attack!"));

        SettleTripAftermathCasualties("ImprovedTrip.FollowUp", target, attacker);
        UpdateAllStatsUI();
    }

    /// <summary>
    /// Death cleanup and the end-of-combat check after an Improved Trip attack or a counter-trip, which run
    /// outside the attack loops that normally make them: each dead creature gets its summon cleanup, each enemy
    /// out of the fight is registered for XP, and the shared combat-end check runs for both sides (CORE-011).
    /// The callers' own checks still run afterwards.
    /// </summary>
    private void SettleTripAftermathCasualties(string sourceContext, params CharacterController[] creatures)
    {
        foreach (CharacterController creature in creatures)
        {
            if (creature == null || creature.Stats == null || !creature.Stats.IsDead)
                continue;

            HandleSummonDeathCleanup(creature);
        }

        if (CurrentPhase == TurnPhase.CombatOver)
            return;

        foreach (CharacterController creature in creatures)
            RegisterDefeatedEnemyForXP(creature, sourceContext);

        EvaluateCombatEnd(sourceContext);
    }

    private void OpenCounterTripPrompt(CharacterController defender, CharacterController tripper, Action<bool> answer)
    {
        _counterTripPromptOpen = true;
        _counterTripPromptDefender = defender;
        _counterTripPromptTripper = tripper;
        _counterTripPromptAnswer = answer;

        string defenderName = defender.Stats.CharacterName;
        string tripperName = tripper.Stats.CharacterName;
        int checkModifier = defender.GetTripAttackerCheckModifier();
        int resistModifier = tripper.GetTripOrOverrunDefenderCheckModifier();
        int chance = Mathf.RoundToInt(CharacterController.EstimateOpposedCheckWinChance(checkModifier, resistModifier) * 100f);
        string wardNote = defender.AttackEndsInvisibility || defender.Stats.SanctuaryActive
            ? "\n\nTripping back is an attack: it ends your invisibility or Sanctuary."
            : string.Empty;
        // Any defender may trip back (owner ruling 2026-10-08, CMB-136), so the tripper may be on the defender's side.
        string allyNote = TeamUtility.IsAlly(defender, tripper)
            ? $"\n\n{tripperName} is on your side."
            : string.Empty;
        // Owner interpretation 2026-10-11 (CMB-134): Improved Trip's attack follows a counter-trip that lands.
        string improvedTripNote = defender.Stats.HasFeat("Improved Trip")
            ? $"\n\nImproved Trip: if {tripperName} falls, you make a melee attack on {tripperName} at your best melee bonus."
            : string.Empty;

        CombatUI.ShowCombatLog(CombatLogHelper.Warning("", $"Waiting for {PartyLog.Who(defender, defenderName)}'s decision: trip {PartyLog.Who(tripper, tripperName)} back?"));
        CombatUI.ShowConfirmationDialog(
            title: "Trip Back?",
            message: PartyView.Told($"{tripperName} failed to trip {defenderName}.\n\n"
                + $"{defenderName} may react at once and try to trip {tripperName}: a Strength check {CharacterStats.FormatMod(checkModifier)} "
                + $"against {tripperName}'s Strength or Dexterity check {CharacterStats.FormatMod(resistModifier)}. "
                + $"No touch attack and no attack of opportunity (PHB p.158).\n\nChance to trip: about {chance}%."
                + improvedTripNote
                + allyNote
                + wardNote, tripper),
            confirmLabel: "Trip Back",
            cancelLabel: "Decline",
            onConfirm: () => AnswerCounterTripPrompt(true),
            onCancel: () => AnswerCounterTripPrompt(false));
    }

    /// <summary>The prompt's answer, handed to the UI decider's caller (HandleTripAftermath resolves or declines the counter-trip).</summary>
    private void AnswerCounterTripPrompt(bool tripBack)
    {
        if (!_counterTripPromptOpen)
            return;

        Action<bool> answer = _counterTripPromptAnswer;
        ClearCounterTripPrompt(hideDialog: false);
        answer?.Invoke(tripBack);
    }

    /// <summary>Drops an unanswered counter-trip prompt without resolving it (a combat reset or a halted fight).</summary>
    private void ClearCounterTripPrompt(bool hideDialog)
    {
        bool wasOpen = _counterTripPromptOpen;
        _counterTripPromptOpen = false;
        _counterTripPromptDefender = null;
        _counterTripPromptTripper = null;
        _counterTripPromptAnswer = null;
        if (hideDialog && wasOpen)
            CombatUI?.HideConfirmationDialog();
    }

    private void ResolveCounterTripChoice(CharacterController defender, CharacterController tripper, bool tripBack)
    {
        if (!tripBack)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(defender)} does not try to trip {PartyLog.Who(tripper)} back."));
            return;
        }

        // The counter-trip is a melee attack on the tripper (PHB p.158): the same hostile-action breaks the
        // trip paths run first (turned undead, fascination, charm).
        bool canTripBack = defender.CanCounterTrip(tripper, out _);
        if (canTripBack)
        {
            ProcessTurnUndeadMeleeFearBreak(defender, tripper, isMeleeAttack: true);
            BreakFascinationOnHostileAction(defender, tripper, "hostile action");
            BreakCharmOnHostileAction(defender, tripper);
        }

        SpecialAttackResult counter = defender.ResolveCounterTrip(tripper);
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("↩", $"COUNTER-TRIP: {counter.Log}"));

        // Melee contact with the tripper, as after every other trip (Fire Shield, Thorns), then the
        // cleanup and end-of-combat checks for a defender those reactions dropped.
        if (canTripBack && counter.CheckRoll > 0)
        {
            MeleeReactionService.TriggerReactions(defender, tripper, null);
            SettleTripAftermathCasualties("CounterTrip", defender, tripper);
        }

        // A counter-trip that lands gives Improved Trip's attack at the defender's best melee bonus (PHB p.96;
        // owner interpretation 2026-10-11, CMB-134), after the counter-trip's own contact side effects.
        ResolvePendingImprovedTripAttack(defender, tripper, counter);

        UpdateAllStatsUI();
    }
}
