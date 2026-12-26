using System;
using System.Collections;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using UnityEngine;
using UnityEngine.UI;
using DND35.AI.Profiles;
using Random = UnityEngine.Random;

public class GrappleSystem : BaseCombatManeuver
{
}

public partial class GameManager
{
    private bool _isGrappleMoveSelection;
    private CharacterController _grappleMoveActor;
    private int _grappleMoveMaxRangeSquares;
    private readonly List<CharacterController> _grappleMoveOpponents = new List<CharacterController>();
    private readonly Dictionary<Vector2Int, List<Vector2Int>> _grappleMovePathsByDestination = new Dictionary<Vector2Int, List<Vector2Int>>();
    // The UI decider's answer for the open grapple move selection (IManeuverDecider.ChooseGrappleMoveDestination; CMB-103).
    private Action<Vector2Int?> _grappleMoveAnswer;

    // Active grapple context menu lock (pauses token alternation while contextual menu is open).
    private CharacterController _grappleContextMenuLockOwner;
    // Free adjacent reposition after ending a grapple (escape/release).
    private bool _isFreeAdjacentGrappleMoveSelection;
    private CharacterController _freeAdjacentGrappleMoveActor;
    private readonly List<Vector2Int> _freeAdjacentGrappleMoveDestinations = new List<Vector2Int>();
    // The escaper's former grapple opponent, which gets no AoO for the escape move (CMB-152).
    private CharacterController _freeAdjacentGrappleMoveFormerOpponent;
    // The UI decider's answer for the open escape-square selection (IManeuverDecider.ChooseEscapeSquare; D10).
    private Action<Vector2Int?> _freeAdjacentGrappleMoveAnswer;

    private bool TryGetPinnedGrappleOpponent(CharacterController actor, out CharacterController opponent)
    {
        opponent = null;
        if (actor == null || actor.Stats == null)
            return false;

        if (!actor.HasCondition(CombatConditionType.Pinned))
            return false;

        if (!actor.TryGetGrappleState(out CharacterController liveOpponent, out _, out _, out _))
            return false;

        if (liveOpponent == null || liveOpponent.Stats == null || liveOpponent.Stats.IsDead)
            return false;

        opponent = liveOpponent;
        return true;
    }

    private bool RedirectPinnedCharacterToGrappleMenu(CharacterController actor, string attemptedActionLabel)
    {
        if (!TryGetPinnedGrappleOpponent(actor, out CharacterController opponent))
            return false;

        string actionName = string.IsNullOrWhiteSpace(attemptedActionLabel) ? "that action" : attemptedActionLabel;
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} is pinned and cannot use {actionName}. Only grapple escape actions are allowed."));

        if (!actor.Actions.HasStandardAction)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} has no standard action left to attempt an escape and must end the turn."));

        // Grapple actions are now presented as direct action buttons in the main action panel.
        ShowActionChoices();

        return true;
    }

    public void ShowGrappleActionMenu()
    {
        CharacterController pc = ActivePC;
        LogMenuFlow("ShowGrappleActionMenu(PUBLIC):ENTER", pc);

        if (pc == null)
        {
            LogMenuFlow("ShowGrappleActionMenu(PUBLIC):NO_ACTIVE_PC", pc);
            ShowActionChoices();
            return;
        }

        if (!pc.IsGrappling())
        {
            LogMenuFlow("ShowGrappleActionMenu(PUBLIC):PC_NOT_GRAPPLING", pc);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} is not currently grappling."));
            ShowActionChoices();
            return;
        }

        if (!pc.TryGetGrappleState(out CharacterController opponent, out _, out _, out _))
        {
            LogMenuFlow("ShowGrappleActionMenu(PUBLIC):NO_GRAPPLE_STATE", pc);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} is no longer in a grapple."));
            ShowActionChoices();
            return;
        }

        ShowGrappleActionMenu(pc, opponent);
    }

    public bool CanUseGrappleAction(CharacterController character, GrappleActionType action)
    {
        if (character == null)
            return false;

        // A holder with one body part after Improved Grab (MM p.310): only its Damage check (CMB-163).
        if (character.IsHoldingWithImprovedGrab())
            return character.IsGrappleActionAvailableToImprovedGrabHolder(action, out _);

        // A creature held by an Improved Grab hold with one body part cannot pin or drag its holder (MM p.310, CMB-163).
        if (character.IsGrappleActionBlockedByImprovedGrabHold(action, out _))
            return false;

        // The pinner restrictions apply while the pin's round lasts; on the renewal turn every action is open
        // and Pin Opponent renews the pin (PHB p.156, CMB-120).
        if (character.IsHoldingPinThisRound())
        {
            return action == GrappleActionType.DamageOpponent
                || action == GrappleActionType.UseOpponentWeapon
                || action == GrappleActionType.MoveHalfSpeed
                || action == GrappleActionType.DisarmSmallObject
                || action == GrappleActionType.ReleasePinnedOpponent;
        }

        if (character.IsPinned())
        {
            return action == GrappleActionType.OpposedGrappleEscape
                || action == GrappleActionType.EscapeArtist;
        }

        // On the renewal turn, actions that resolve to nothing for the pinner are not offered (the not-implemented Draw a
        // Light Weapon stub, and Retrieve a Spell Component with no component to take), so a misclick does not spend the
        // attack (CMB-120).
        if (character.IsPinRenewalDue()
            && (action == GrappleActionType.DrawLightWeapon
                || (action == GrappleActionType.RetrieveSpellComponent && GetGrappleRetrievableSpells(character).Count == 0)))
        {
            return false;
        }

        return true;
    }

    public List<GrappleActionType> GetAvailableGrappleActions(CharacterController character)
    {
        var actions = new List<GrappleActionType>();
        if (character == null)
            return actions;

        if (character.IsHoldingPinThisRound())
        {
            actions.Add(GrappleActionType.DamageOpponent);
            actions.Add(GrappleActionType.UseOpponentWeapon);
            actions.Add(GrappleActionType.MoveHalfSpeed);
            actions.Add(GrappleActionType.DisarmSmallObject);
            actions.Add(GrappleActionType.ReleasePinnedOpponent);
            return actions;
        }

        if (character.IsPinned())
        {
            actions.Add(GrappleActionType.OpposedGrappleEscape);
            actions.Add(GrappleActionType.EscapeArtist);
            return actions;
        }

        actions.Add(GrappleActionType.DamageOpponent);
        actions.Add(GrappleActionType.AttackWithLightWeapon);
        actions.Add(GrappleActionType.AttackUnarmed);
        actions.Add(GrappleActionType.PinOpponent);
        actions.Add(GrappleActionType.MoveHalfSpeed);
        actions.Add(GrappleActionType.UseOpponentWeapon);
        actions.Add(GrappleActionType.OpposedGrappleEscape);
        actions.Add(GrappleActionType.EscapeArtist);
        actions.Add(GrappleActionType.DrawLightWeapon);
        actions.Add(GrappleActionType.RetrieveSpellComponent);
        actions.Add(GrappleActionType.ReleasePinnedOpponent);
        if (character.Stats != null && character.Stats.HasRake)
            actions.Add(GrappleActionType.Rake);
        return actions;
    }

    /// <summary>Why <see cref="CanUseGrappleAction"/> refuses <paramref name="action"/> to <paramref name="character"/>, for the combat log.</summary>
    private static string DescribeBlockedGrappleAction(CharacterController character, GrappleActionType action)
    {
        string name = character != null && character.Stats != null ? character.Stats.CharacterName : "The creature";
        if (character != null && character.IsHoldingWithImprovedGrab()
            && !character.IsGrappleActionAvailableToImprovedGrabHolder(action, out string holderReason))
            return holderReason;
        if (character != null && character.IsGrappleActionBlockedByImprovedGrabHold(action, out string heldReason))
            return heldReason;
        if (character != null && character.IsGrappleActionBlockedWhilePinning(action, out string pinReason))
            return pinReason;
        return $"{name} cannot use {action} in the current pin state.";
    }

    private bool TryHandleDirectGrappleAction(GrappleActionType actionType)
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
        {
            ShowActionChoices();
            return false;
        }

        // A holder with one body part after Improved Grab (MM p.310) is not grappling, but takes its Damage check here (CMB-163).
        bool isHolder = pc.IsHoldingWithImprovedGrab();
        if (!isHolder && (!pc.IsGrappling() || !pc.TryGetGrappleState(out _, out _, out _, out _)))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} is not currently in a valid grapple state."));
            ShowActionChoices();
            return false;
        }

        if (!CanUseGrappleAction(pc, actionType))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", DescribeBlockedGrappleAction(pc, actionType)));
            ShowActionChoices();
            return false;
        }

        // The rake takes no ladder step, so the grapple attack button still opens the menu for it (MM p.314, CMB-144).
        bool rakeStillOpen = actionType == GrappleActionType.AttackUnarmed && pc.UsesNaturalAttacksForGrappleAttack() && pc.CanRakeInGrapple(out _);
        if (CharacterController.IsIterativeGrappleAttackAction(actionType) && !rakeStillOpen && !CanUseGrappleAttackOption(pc, actionType))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} has no grapple attacks remaining in the shared attack pool this turn."));
            ShowActionChoices();
            return false;
        }
        if (actionType == GrappleActionType.DamageOpponent)
        {
            ShowGrappleDamageModeMenu(pc);
            return true;
        }

        if (actionType == GrappleActionType.UseOpponentWeapon)
        {
            if (!TryPromptImprovedGrabCheckDamageMode(pc, actionType, mode => ShowUseOpponentWeaponHandSelectionMenu(pc, mode)))
                ShowUseOpponentWeaponHandSelectionMenu(pc);
            return true;
        }

        if (actionType == GrappleActionType.AttackUnarmed && pc.UsesNaturalAttacksForGrappleAttack())
        {
            ShowGrappleNaturalAttackMenu(pc);
            return true;
        }

        if (!TryPromptImprovedGrabCheckDamageMode(pc, actionType, mode => ExecuteGrappleAction(pc, actionType, mode)))
            ExecuteGrappleAction(pc, actionType);
        return true;
    }

    public void OnGrappleDamageButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.DamageOpponent);
    public void OnGrappleLightWeaponAttackButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.AttackWithLightWeapon);
    public void OnGrappleUnarmedAttackButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.AttackUnarmed);

    public void OnGrapplePinButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.PinOpponent);
    public void OnGrappleEscapeArtistButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc != null && TryHandleAnimateRopeEscapeAction(pc, consumeStandardAction: true))
        {
            ShowActionChoices();
            return;
        }

        TryHandleDirectGrappleAction(GrappleActionType.EscapeArtist);
    }
    public void OnGrappleEscapeCheckButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.OpposedGrappleEscape);
    public void OnGrappleMoveButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.MoveHalfSpeed);
    public void OnGrappleUseOpponentWeaponButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.UseOpponentWeapon);
    public void OnGrappleDisarmSmallObjectButtonPressed() => TryHandleDirectGrappleAction(GrappleActionType.DisarmSmallObject);
    public void OnGrappleReleasePinButtonPressed()
    {
        // A PC holding with one body part after Improved Grab lets go here (MM p.310): a free action on the holder's own
        // turn (delegated RAW reading 2026-10-14, CMB-163, RULES_COVERAGE 4.1); the AI does the same in AIService.ExecuteNPCTurn.
        CharacterController pc = ActivePC;
        if (pc != null && pc.IsHoldingWithImprovedGrab())
        {
            string released = pc.ReleaseImprovedGrabHold();
            if (!string.IsNullOrEmpty(released))
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", released));
            UpdateAllStatsUI();
            ShowActionChoices();
            return;
        }

        TryHandleDirectGrappleAction(GrappleActionType.ReleasePinnedOpponent);
    }

    public void OnOverrunButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        Debug.Log($"[Overrun][UI] Overrun button pressed by {pc.Stats.CharacterName}. Forwarding to destination-based flow.");

        if (!CanUseOverrun(pc, out string reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot use Overrun: {reason}."));
            return;
        }

        if (RedirectPinnedCharacterToGrappleMenu(pc, "overrun"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Overrun, "overrun"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        OnSpecialAttackSelected(SpecialAttackType.Overrun, false);
    }

    private bool TryGetGrappledOrPinnedState(CharacterController caster, out string conditionLabel)
    {
        conditionLabel = null;
        if (caster == null)
            return false;

        bool isPinned = caster.HasCondition(CombatConditionType.Pinned);
        bool isGrappled = caster.HasCondition(CombatConditionType.Grappled);

        if (!isPinned && !isGrappled)
            return false;

        conditionLabel = isPinned ? "pinned" : "grappled";
        return true;
    }

    /// <summary>
    /// The grapple casting rule with no side effect (PHB p.156): null when <paramref name="caster"/> is neither grappled
    /// nor pinned or may cast <paramref name="spell"/> (a casting time of 1 standard action or less, no somatic component,
    /// and no verbal component while pinned), else the refusal's log text. The cast core's Legality stage runs it for every
    /// casting on every resolve kind, PC or NPC alike (GameManager.CheckCastGrappleLegality; batch 12 step 9, CMB-101; the
    /// hold since batch 11 step 15, SPL-146), and logs the refusal. The casting time is the cast's own
    /// (CastActionRules.CastingAction with <paramref name="metamagic"/> and <paramref name="source"/>): a spontaneous cast
    /// with a metamagic feat takes a full-round action (PHB p.88), so a sorcerer's stilled spell is refused in a grapple
    /// although its spell's casting time is 1 standard action (batch 12 step 9 review).
    /// </summary>
    internal string GrappleSpellcastRefusal(CharacterController caster, SpellData spell, MetamagicData metamagic = null, CastSource source = null)
        => GrappleSpellcastRefusalCore(caster, spell, metamagic, source, assumeComponentInHand: false);

    /// <summary>
    /// <see cref="GrappleSpellcastRefusal"/>, with <paramref name="assumeComponentInHand"/> treating the spell's components
    /// as in hand (the Retrieve a Spell Component pick, <see cref="GetGrappleRetrievableSpells"/>).
    /// </summary>
    private string GrappleSpellcastRefusalCore(CharacterController caster, SpellData spell, MetamagicData metamagic, CastSource source, bool assumeComponentInHand)
    {
        if (caster == null || spell == null)
            return null;

        if (!TryGetGrappledOrPinnedState(caster, out string conditionLabel))
            return null;

        // D&D 3.5e: While grappled/pinned, you can only cast spells with casting time
        // of 1 standard action or less (PHB p.156), counted with the cast's metamagic (PHB p.88).
        bool hasAllowedCastingTime = spell.ActionType == SpellActionType.Standard
            || spell.ActionType == SpellActionType.Swift
            || spell.ActionType == SpellActionType.Free;
        if (!hasAllowedCastingTime)
            return $"{caster.Stats.CharacterName} cannot cast {spell.Name} while {conditionLabel}: casting time must be 1 standard action or less.";
        if (CastActionRules.CastingAction(spell, metamagic, source) == CastActionCost.FullRound)
            return $"{caster.Stats.CharacterName} cannot cast {spell.Name} while {conditionLabel}: a spontaneous metamagic casting takes a full-round action (PHB p.88), more than 1 standard action.";

        // A spell-like ability has no verbal or somatic component (PHB p.180, MM p.315; batch 16 step 15): in a grapple
        // or a pin only its casting time limits it, and its Concentration check is the Distraction stage's (delegated RAW
        // reading 2026-12-03, RULES_COVERAGE 4.1).
        if (source != null && source.IsSpellLike)
            return null;

        bool isPinned = caster.HasCondition(CombatConditionType.Pinned);
        if (isPinned && spell.HasVerbalComponent)
            return "Cannot cast - pinned (no verbal components)";

        // Grappled/pinned casters also cannot provide somatic components.
        if (spell.HasSomaticComponent)
            return $"{caster.Stats.CharacterName} cannot cast {spell.Name} while {conditionLabel}: spells with somatic components are blocked.";

        // No precise and careful action (the arcane version's circle of powdered silver), and the material components and
        // focuses in hand (PHB p.156; combat basics step 21, CMB-295; SpellComponentRules). An item, a held charge and the F12
        // bypass are exempt there, as from the component test.
        if (SpellComponentRules.RequiresPreciseAndCarefulAction(caster, spell, source))
            return $"{caster.Stats.CharacterName} cannot cast {spell.Name} while {conditionLabel}: it needs precise and careful action (tracing its circle of powdered silver), which a grappler cannot take (PHB p.156).";
        if (!assumeComponentInHand && SpellComponentRules.NeedsComponentInHand(caster, spell, source) && !caster.HasComponentInHandFor(spell))
            return $"{caster.Stats.CharacterName} cannot cast {spell.Name} while {conditionLabel}: its material component or focus must be in hand (PHB p.156). Retrieve a Spell Component first (a full-round action).";

        return null;
    }

    /// <summary>
    /// The creature a ranged attack at <paramref name="target"/> strikes (PHB p.151, Table 8-6 note 3; combat basics step 21,
    /// CMB-297): when the target is engaged in a grapple that <paramref name="attacker"/> is not part of, a random one of the
    /// grappling combatants (the target and every creature of its grapple that is grappling, PHB p.156; not a holder with one
    /// body part, which is not grappled, MM p.310), each as likely; else the target itself. The roll uses the dice context
    /// "Ranged attack into a grapple" and is made only when there is more than one combatant. <paramref name="log"/> names
    /// the pick. The shared rule of a weapon's ranged step (RunAttackSequence) and a ranged touch spell (the cast core's
    /// MirrorImage stage), PC or NPC; the struck grappler loses its Dex bonus to AC against the attacker as any grappler
    /// does (GetGrappleDexDeniedAgainstAttacker). <paramref name="weaponAttack"/>: a shot or throw of a ranged weapon,
    /// which an attacker with Improved Precise Shot aims at its chosen grappler with no roll (PHB p.97).
    /// </summary>
    internal CharacterController PickGrapplerStruckByRangedAttack(CharacterController attacker, CharacterController target, out string log,
        bool weaponAttack = false)
    {
        log = null;
        if (attacker == null || target == null || target.Stats == null || !target.IsGrappling())
            return target;
        var combatants = new List<CharacterController> { target };
        foreach (CharacterController member in target.GetGrappleGroupMembers())
        {
            if (member == null || member == target || member.Stats == null || member.Stats.IsDead || !member.IsGrappling())
                continue;
            if (member == attacker)
                return target; // the attacker is in the grapple: no random pick
            combatants.Add(member);
        }
        if (combatants.Count < 2)
            return target;

        // Improved Precise Shot (PHB p.97, Benefit): a ranged weapon shot or thrown at a grappling opponent strikes the
        // opponent chosen, with no roll. The feat names ranged weapons, so a ray or other ranged touch spell still strikes
        // at random (step 21 review).
        string attackerName = attacker.Stats != null ? attacker.Stats.CharacterName : attacker.name;
        if (weaponAttack && FeatManager.HasImprovedPreciseShot(attacker.Stats))
        {
            log = $"{attackerName}'s ranged attack into the grapple goes to its aim, {target.Stats.CharacterName}: Improved Precise Shot (PHB p.97).";
            return target;
        }

        int roll = DiceService.Roll(1, combatants.Count, "Ranged attack into a grapple");
        CharacterController struck = combatants[Mathf.Clamp(roll - 1, 0, combatants.Count - 1)];
        log = struck == target
            ? $"{attackerName}'s ranged attack into the grapple goes to its aim, {target.Stats.CharacterName} (rolled {roll} of {combatants.Count}; PHB p.151)."
            : $"{attackerName}'s ranged attack into the grapple strikes {struck.Stats.CharacterName} instead of {target.Stats.CharacterName} (rolled {roll} of {combatants.Count}; PHB p.151).";
        return struck;
    }

    /// <summary>
    /// The spells whose components a Retrieve a Spell Component action would make castable in this grapple: the spells of
    /// CharacterController.GetSpellsWithRetrievableComponents whose only grapple refusal is the component in hand (no
    /// somatic component, a short enough casting time, no precise action; PHB p.156). The PC's spell list and the AI's pick
    /// (combat basics step 21, CMB-033).
    /// </summary>
    internal List<SpellData> GetGrappleRetrievableSpells(CharacterController caster)
    {
        var spells = new List<SpellData>();
        if (caster == null || caster.Stats == null)
            return spells;
        foreach (SpellData spell in caster.GetSpellsWithRetrievableComponents())
        {
            // Refused now (the component is not in hand), and allowed once it is.
            if (GrappleSpellcastRefusal(caster, spell) != null
                && GrappleSpellcastRefusalCore(caster, spell, null, null, assumeComponentInHand: true) == null)
                spells.Add(spell);
        }
        return spells;
    }

    /// <summary>
    /// Can <paramref name="actor"/> take Retrieve a Spell Component now (PHB p.156; CMB-033)? It is grappling, not pinned
    /// (CanUseGrappleAction), has its full-round action (no attack made, no move action spent) and a spell to take the
    /// components of (<paramref name="spellId"/>, or any for null). <paramref name="reason"/> says why not.
    /// </summary>
    internal bool CanRetrieveGrappleSpellComponent(CharacterController actor, string spellId, out string reason)
    {
        reason = null;
        if (actor == null || actor.Stats == null || !actor.IsGrappling())
        {
            reason = "not grappling";
            return false;
        }
        if (!CanUseGrappleAction(actor, GrappleActionType.RetrieveSpellComponent) || actor.IsGrappleActionBlockedWhilePinning(GrappleActionType.RetrieveSpellComponent, out _))
        {
            reason = DescribeBlockedGrappleAction(actor, GrappleActionType.RetrieveSpellComponent);
            return false;
        }
        if (actor.Actions == null || !actor.Actions.HasFullRoundAction || actor.ProgressiveAttackPool.HasStartedAttacking)
        {
            reason = $"{actor.Stats.CharacterName} needs its full-round action to retrieve a spell component (PHB p.156).";
            return false;
        }
        List<SpellData> spells = GetGrappleRetrievableSpells(actor);
        bool found = false;
        foreach (SpellData spell in spells)
            if (string.IsNullOrEmpty(spellId) || string.Equals(spell.SpellId, spellId, System.StringComparison.OrdinalIgnoreCase))
                found = true;
        if (!found)
        {
            reason = $"{actor.Stats.CharacterName} has no spell it could cast in the grapple once its component is in hand.";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Retrieve a Spell Component (PHB p.156; combat basics step 21, CMB-033), the one executor for PCs and NPCs: the
    /// legality (<see cref="CanRetrieveGrappleSpellComponent"/>), the full-round action, then the shared resolver
    /// (CharacterController.ResolveGrappleAction, which also lets a due pin lapse, CMB-120). <paramref name="spellId"/>
    /// names the spell (null: the first). Null, spending nothing, when refused (<paramref name="refusal"/>).
    /// </summary>
    internal SpecialAttackResult RunGrappleRetrieveComponent(CharacterController actor, string spellId, out string refusal)
    {
        if (!CanRetrieveGrappleSpellComponent(actor, spellId, out refusal))
            return null;
        if (string.IsNullOrEmpty(spellId))
        {
            List<SpellData> spells = GetGrappleRetrievableSpells(actor);
            spellId = spells.Count > 0 ? spells[0].SpellId : null;
        }

        actor.Actions.UseFullRoundAction();
        actor.PendingGrappleRetrieveSpellId = spellId;
        try
        {
            return actor.ResolveGrappleAction(GrappleActionType.RetrieveSpellComponent);
        }
        finally
        {
            actor.PendingGrappleRetrieveSpellId = null;
        }
    }

    /// <summary>
    /// The PC's Grapple: Retrieve Component button (combat basics step 21, CMB-033): with one spell to choose it is taken at
    /// once, else the player picks the spell in a menu; then <see cref="RunGrappleRetrieveComponent"/> and the grapple
    /// action's usual end.
    /// </summary>
    public void OnGrappleRetrieveComponentButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || !IsPlayerTurn)
            return;
        if (!CanRetrieveGrappleSpellComponent(pc, null, out string reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", reason));
            ShowActionChoices();
            return;
        }

        List<SpellData> spells = GetGrappleRetrievableSpells(pc);
        if (spells.Count == 1)
        {
            ExecuteGrappleRetrieveComponent(pc, spells[0].SpellId);
            return;
        }

        BeginGrappleContextMenuDisplayLock(pc);
        var labels = new List<string>(spells.Count);
        for (int i = 0; i < spells.Count; i++)
            labels.Add($"{spells[i].Name} (level {spells[i].SpellLevel})");
        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleRetrieveComponentMenu",
            optionLabels: labels,
            optionEnabledStates: null,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= spells.Count)
                {
                    EndGrappleContextMenuDisplayLock();
                    ShowActionChoices();
                    return;
                }
                ExecuteGrappleRetrieveComponent(pc, spells[selectedIndex].SpellId);
            },
            onCancel: () =>
            {
                EndGrappleContextMenuDisplayLock();
                ShowActionChoices();
            });
    }

    /// <summary>The PC flow of <see cref="RunGrappleRetrieveComponent"/>: its log and the grapple action's usual end.</summary>
    private void ExecuteGrappleRetrieveComponent(CharacterController actor, string spellId)
    {
        EndGrappleContextMenuDisplayLock();
        CharacterController formerOpponent = GetGrappleOpponentOrHolder(actor);
        SpecialAttackResult result = RunGrappleRetrieveComponent(actor, spellId, out string refusal);
        if (result == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", refusal ?? "Retrieve a Spell Component is not possible now."));
            ShowActionChoices();
            return;
        }
        CurrentSubPhase = PlayerSubPhase.Animating;
        FinalizeGrappleActionResolution(actor, GrappleActionType.RetrieveSpellComponent, result, false, false, 0, 0, formerOpponent);
    }

    /// <summary>
    /// The AI's Retrieve a Spell Component (combat basics step 21, CMB-033): a grappled caster with no legal cast takes in
    /// hand the components of <paramref name="spellId"/>, the spell its cast chooser would cast once they are in hand
    /// (AIService.PickGrappleComponentToRetrieve; null: the highest-level spell of <see cref="GetGrappleRetrievableSpells"/>),
    /// for its next turn. True when it did (its full-round action is spent).
    /// </summary>
    internal bool TryRetrieveGrappleSpellComponentForAI(CharacterController npc, string spellId = null)
    {
        if (npc == null || npc.Stats == null)
            return false;
        if (string.IsNullOrEmpty(spellId))
        {
            List<SpellData> spells = GetGrappleRetrievableSpells(npc);
            if (spells.Count == 0)
                return false;
            SpellData best = spells[0];
            for (int i = 1; i < spells.Count; i++)
                if (spells[i].SpellLevel > best.SpellLevel)
                    best = spells[i];
            spellId = best.SpellId;
        }
        SpecialAttackResult result = RunGrappleRetrieveComponent(npc, spellId, out string refusal);
        if (result == null)
        {
            Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} cannot retrieve a spell component: {refusal}");
            return false;
        }
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"⚔ GRAPPLE [{GrappleActionType.RetrieveSpellComponent}] [Full-Round Action]: {result.Log}"));
        return result.Success;
    }

    /// <summary>
    /// The grappled or pinned casting Concentration check itself (DC 20 + spell level, PHB p.156), with the pin lapse
    /// before it, its log and trace mark and no spending: true when the caster is neither grappled nor pinned or passes.
    /// Also used by a scroll read outside the cast core (ResolveDirectItemCastChecks).
    /// </summary>
    private bool RollGrappledOrPinnedCastingConcentration(CharacterController caster, SpellData spell, out int dc, out string conditionLabel)
    {
        dc = 0;
        conditionLabel = null;
        if (caster == null || spell == null)
            return true;

        // A pinner that casts on its renewal turn does not pin again, so the pin's 1 round ends before the spell
        // (PHB p.156, CMB-120). Every PC and NPC cast pipeline passes through here once the cast is committed.
        string pinLapse = caster.LetDuePinLapseIfDue();
        if (!string.IsNullOrEmpty(pinLapse))
            CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⏱", pinLapse));

        if (!TryGetGrappledOrPinnedState(caster, out conditionLabel))
            return true;

        dc = ConcentrationService.GetGrappledCastingDC(spell.SpellLevel);
        ConcentrationCheckResult check = ConcentrationManager.MakeSpellcastingConcentrationCheck(
            caster,
            dc,
            ConcentrationCheckType.Grappled,
            spell);

        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", $"{conditionLabel.ToUpperInvariant()} casting concentration ({caster.Stats.CharacterName}, {spell.Name}): {PartyLog.Bonus(caster, $"d20 {check.D20Roll} + conc {check.TotalBonus} = ")}{check.TotalRoll} vs DC {dc} (20 + spell level {spell.SpellLevel})"));

        CastStageTrace.Mark(caster, spell, CastStageTrace.Distraction, check.Success ? "grappled-passed" : "grappled-lost");
        return check.Success;
    }

    private List<Vector2Int> GetValidFreeAdjacentGrappleMoveSquares(CharacterController actor)
    {
        var validSquares = new List<Vector2Int>();
        if (actor == null || actor.Stats == null || Grid == null)
            return validSquares;

        List<Vector2Int> adjacentSquares = GetAdjacentSquares(actor.GridPosition);
        int actorSize = actor.GetVisualSquaresOccupied();
        for (int i = 0; i < adjacentSquares.Count; i++)
        {
            Vector2Int destination = adjacentSquares[i];
            if (!Grid.CanPlaceCreature(destination, actorSize, actor))
                continue;

            validSquares.Add(destination);
        }

        return validSquares;
    }

    private bool DidActorEndGrappleAndGainFreeAdjacentMove(CharacterController actor, GrappleActionType actionType, SpecialAttackResult result)
    {
        if (actor == null || result == null || !result.Success)
            return false;

        // Only an escape (PHB p.157) moves the escaper into an adjacent space. Releasing a pin also ends
        // the grapple (PHB p.157, CMB-089) but grants the releaser no movement: both creatures stay where
        // they are, and either one leaves with its own move, withdraw, charge or 5-foot step
        // (SquareGrid.FindPathAoOAware accepts a shared start square, CMB-122). Nothing forces the other
        // out: it may stay in that square until it moves, and no move may end in an occupied square. While
        // they share it each threatens the other and may melee it (PHB p.149, p.137; owner ruling CMB-131), so
        // leaving the square provokes from the creature left in it (not on a 5-foot step or when it vacates a withdraw's starting space).
        bool wasEscapeAction = actionType == GrappleActionType.EscapeArtist
            || actionType == GrappleActionType.OpposedGrappleEscape;
        if (!wasEscapeAction)
            return false;

        // Escape from pin only removes the pinned state; it does not end the grapple.
        return !actor.IsGrappling();
    }

    /// <summary>
    /// After an escape (PHB p.157) the escaper moves into a space adjacent to its former opponent. Returns true when a PC
    /// selection started (the caller waits for the click); otherwise <paramref name="autoMove"/>, when not null, is the
    /// automatic move the caller must run (an NPC, or a creature that cannot choose now): the AI yields it, the PC flow
    /// runs it before its after-attack delay. <paramref name="formerOpponent"/> is the creature the escaper was grappling
    /// with, which gets no AoO for the move (owner interpretation 2026-10-11, CMB-152). <paramref name="source"/> fixes the
    /// escaper's decider as <see cref="ManeuverDeciders.For"/> does: the AI grapple turn passes <see cref="ActorSource.AI"/>
    /// (the NPC path and a forced PC turn's flight, batch 13 C7, CMB-308); the PC grapple menu passes null.
    /// </summary>
    private bool TryOfferFreeAdjacentMovementAfterGrappleEnds(CharacterController actor, GrappleActionType actionType, SpecialAttackResult result,
        CharacterController formerOpponent, ActorSource? source, out IEnumerator autoMove)
    {
        autoMove = null;
        if (!DidActorEndGrappleAndGainFreeAdjacentMove(actor, actionType, result))
            return false;

        return OfferFreeAdjacentMovement(actor, formerOpponent, source, out autoMove);
    }

    /// <summary>The creature <paramref name="actor"/> grapples (or, held by a one-body-part hold, its holder), or null.</summary>
    private static CharacterController GetGrappleOpponentOrHolder(CharacterController actor)
    {
        if (actor == null)
            return null;
        if (actor.TryGetGrappleState(out CharacterController opponent, out _, out _, out _))
            return opponent;
        return actor.IsHeldByImprovedGrabHold(out CharacterController holder) ? holder : null;
    }

    private bool OfferFreeAdjacentMovement(CharacterController actor, CharacterController formerOpponent, ActorSource? source, out IEnumerator autoMove)
    {
        autoMove = null;
        if (actor == null || actor.Stats == null || actor.Stats.IsDead || Grid == null)
            return false;

        List<Vector2Int> validSquares = GetValidFreeAdjacentGrappleMoveSquares(actor);
        if (validSquares.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{actor.Stats.CharacterName} has no adjacent squares to move to after the grapple ends."));
            return false;
        }

        // The escaper picks the space (PHB p.156-157; D10, batch 12 step 19): its decider answers, the UI through the square
        // selection on the creature's own PC turn (answered by the click; it cannot be cancelled while a square is free,
        // RefuseToSkipEscapeMove), the AI by its profile (AIProfile.ChooseGrappleEscapeSquare) at once. No random pick. The
        // escape ends with the move (PHB p.156), so a null answer with squares free takes the default stopgap square.
        // The caller's source picks the decider: an AI-decided turn (the NPC path, a forced PC turn) never opens the
        // selection (batch 13 C7, CMB-308).
        bool waiting = true;
        bool answeredNow = false;
        Vector2Int? pickedNow = null;
        ManeuverDeciders.For(actor, source).ChooseEscapeSquare(this, actor, validSquares, formerOpponent, square =>
        {
            if (waiting)
            {
                answeredNow = true;
                pickedNow = square;
                return;
            }
            // The selection's click.
            if (square.HasValue)
            {
                CurrentSubPhase = PlayerSubPhase.Animating;
                StartCoroutine(ExecuteFreeAdjacentGrappleMovement(actor, square.Value, formerOpponent, showActionChoicesAfterMove: true));
            }
            else
            {
                CancelFreeAdjacentGrappleMovementSelection(actor);
            }
        });
        waiting = false;

        if (!answeredNow)
            return true; // the UI selection is open

        if (!pickedNow.HasValue)
        {
            using (AiDecision.Open(AiTimeBucket.Movement, actor))
                pickedNow = DND35.AI.AIProfile.DefaultChooseGrappleEscapeSquare(actor, validSquares, formerOpponent, KnowledgeService.KnownTo(actor));
        }
        if (pickedNow.HasValue)
            autoMove = ExecuteFreeAdjacentGrappleMovement(actor, pickedNow.Value, formerOpponent, showActionChoicesAfterMove: false);
        return false;
    }

    /// <summary>
    /// The UI decider's escape-square selection (D10): opens the square selection when <paramref name="escaper"/> can click
    /// now (the controllable creature on its own PC turn) and answers with the square clicked; false otherwise (the AI answers).
    /// </summary>
    internal bool PromptGrappleEscapeSquare(CharacterController escaper, IList<Vector2Int> squares, CharacterController formerOpponent, Action<Vector2Int?> answer)
    {
        if (!CanSelectSquareNow(escaper) || squares == null || squares.Count == 0)
            return false;

        BeginFreeAdjacentGrappleMoveSelection(escaper, new List<Vector2Int>(squares));
        // After Begin, which clears the selection state.
        _freeAdjacentGrappleMoveFormerOpponent = formerOpponent;
        _freeAdjacentGrappleMoveAnswer = answer;
        return true;
    }

    private void ClearFreeAdjacentGrappleMoveSelectionState()
    {
        _isFreeAdjacentGrappleMoveSelection = false;
        _freeAdjacentGrappleMoveActor = null;
        _freeAdjacentGrappleMoveFormerOpponent = null;
        _freeAdjacentGrappleMoveAnswer = null;
        _freeAdjacentGrappleMoveDestinations.Clear();
    }

    private void BeginFreeAdjacentGrappleMoveSelection(CharacterController actor, List<Vector2Int> validSquares)
    {
        if (actor == null || actor.Stats == null || validSquares == null || validSquares.Count == 0)
        {
            ShowActionChoices();
            return;
        }

        ClearOverrunChoiceState();
        ClearGrappleMoveSelectionState();
        ClearFreeAdjacentGrappleMoveSelectionState();

        _isFreeAdjacentGrappleMoveSelection = true;
        _freeAdjacentGrappleMoveActor = actor;
        _freeAdjacentGrappleMoveDestinations.AddRange(validSquares);

        CurrentSubPhase = PlayerSubPhase.Moving;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        for (int i = 0; i < validSquares.Count; i++)
        {
            SquareCell cell = Grid.GetCell(validSquares[i]);
            if (cell == null)
                continue;

            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }

        HighlightCharacterFootprint(actor, HighlightType.Selected);

        CombatUI?.SetActionButtonsVisible(false);
        CombatUI?.SetTurnIndicator($"{actor.Stats.CharacterName} - Grapple ended: choose a free adjacent square");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{actor.Stats.CharacterName} finishes the escape by moving to an adjacent square (PHB p.156): choose one."));
    }

    /// <summary>True when <paramref name="actor"/> may make the free escape move to <paramref name="destination"/>: an adjacent square it fits in.</summary>
    private bool CanMakeFreeAdjacentGrappleMove(CharacterController actor, Vector2Int destination)
    {
        if (actor == null || actor.Stats == null || Grid == null)
            return false;

        if (!SquareGridUtils.IsAdjacent(actor.GridPosition, destination))
            return false;

        if (!Grid.CanPlaceCreature(destination, actor.GetVisualSquaresOccupied(), actor))
            return false;

        return Grid.GetCell(destination) != null;
    }

    /// <summary>
    /// The escaper's move into an adjacent space after an escape (PHB p.157), for PCs and NPCs alike. Leaving a threatened
    /// square provokes attacks of opportunity from third parties, not from the former grapple opponent (owner
    /// interpretation 2026-10-11, CMB-152): the AoOs resolve before the step through the shared movement executor, which
    /// also records each opponent's movement opportunity for the round (CMB-128). An AoO that drops or trips the escaper
    /// stops the move; a dropped PC's turn ends (as a dropped PC's ordinary move does), and the caller of an automatic
    /// move checks the same (<see cref="ThreatSystem.IsMoverIncapacitated"/>).
    /// </summary>
    private IEnumerator ExecuteFreeAdjacentGrappleMovement(CharacterController actor, Vector2Int destination, CharacterController formerOpponent,
        bool showActionChoicesAfterMove)
    {
        if (!CanMakeFreeAdjacentGrappleMove(actor, destination))
        {
            if (showActionChoicesAfterMove)
                ShowActionChoices();
            yield break;
        }

        if (_isFreeAdjacentGrappleMoveSelection)
        {
            Grid.ClearAllHighlights();
            _highlightedCells.Clear();
            ClearFreeAdjacentGrappleMoveSelectionState();
        }

        var path = new List<Vector2Int> { destination };
        var excluded = new List<CharacterController>();
        if (formerOpponent != null)
            excluded.Add(formerOpponent);
        List<AoOThreatInfo> provokedAoOs = ThreatSystem.AnalyzePathForAoOs(actor, path, GetAllCharacters(), excludedThreateners: excluded);
        var outcome = new MovementAoOStepOutcome();
        yield return StartCoroutine(ResolveMovementAoOsBeforeStep(actor, provokedAoOs, 0, "AoO (escape move)", 0.5f, outcome));

        if (outcome.StopMovement)
        {
            if (actor.Stats != null)
                CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⛔", $"{actor.Stats.CharacterName}'s escape move stops ({outcome.Reason}) after an attack of opportunity."));
        }
        else if (CanMakeFreeAdjacentGrappleMove(actor, destination))
        {
            actor.MoveToCell(Grid.GetCell(destination), markAsMoved: false);
            if (actor.GridPosition == destination)
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{actor.Stats.CharacterName} moves to ({destination.x},{destination.y}) (free action after ending grapple)."));
        }

        RefreshFlankedConditions();
        UpdateAllStatsUI();
        InvalidatePreviewThreats();

        // An AoO may have dropped the last creature of a side (CORE-011).
        if (EvaluateCombatEnd("GrappleEscapeMove"))
            yield break;

        if (!showActionChoicesAfterMove)
            yield break;

        if (ThreatSystem.IsMoverIncapacitated(actor) && IsCurrentTurnOf(actor) && actor.IsControllable)
        {
            EndActivePCTurn();
            yield break;
        }

        ShowActionChoices();
    }

    private void HandleFreeAdjacentGrappleMovementClick(CharacterController actor, SquareCell cell)
    {
        if (!_isFreeAdjacentGrappleMoveSelection || actor == null || cell == null)
            return;

        if (_freeAdjacentGrappleMoveActor != actor)
        {
            ClearFreeAdjacentGrappleMoveSelectionState();
            ShowActionChoices();
            return;
        }

        if (cell.Coords == actor.GridPosition)
        {
            // The escape ends with the move (PHB p.156; D10): staying is no option while a square is free.
            if (!RefuseToSkipEscapeMove(actor))
                CancelFreeAdjacentGrappleMovementSelection(actor);
            return;
        }

        if (!_highlightedCells.Contains(cell) || !_freeAdjacentGrappleMoveDestinations.Contains(cell.Coords))
            return;

        if (!CanMakeFreeAdjacentGrappleMove(actor, cell.Coords))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Invalid adjacent free-move destination."));
            return;
        }

        // The UI decider's answer (captured first: the move clears the selection state).
        Action<Vector2Int?> answer = _freeAdjacentGrappleMoveAnswer;
        if (answer != null)
        {
            answer(cell.Coords);
            return;
        }
        CharacterController formerOpponent = _freeAdjacentGrappleMoveFormerOpponent;
        CurrentSubPhase = PlayerSubPhase.Animating;
        StartCoroutine(ExecuteFreeAdjacentGrappleMovement(actor, cell.Coords, formerOpponent, showActionChoicesAfterMove: true));
    }

    /// <summary>
    /// True (and logged) when <paramref name="escaper"/>'s escape-square selection must stay open: PHB p.156 has an escaper
    /// finish the escape by moving into a space adjacent to its opponent, so it cannot stay while one of those spaces is free
    /// (D10, batch 12 step 19 review). False when no square is free any more, so the selection may close.
    /// </summary>
    private bool RefuseToSkipEscapeMove(CharacterController escaper)
    {
        if (escaper == null || escaper.Stats == null || escaper.Stats.IsDead || Grid == null)
            return false;
        if (GetValidFreeAdjacentGrappleMoveSquares(escaper).Count == 0)
            return false;
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{escaper.Stats.CharacterName} must finish the escape by moving into an adjacent square (PHB p.156): choose one of the highlighted squares."));
        return true;
    }

    private void CancelFreeAdjacentGrappleMovementSelection(CharacterController actor)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        ClearFreeAdjacentGrappleMoveSelectionState();

        if (actor != null && actor.Stats != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{actor.Stats.CharacterName} remains in place after ending the grapple."));

        ShowActionChoices();
    }

    private void ClearGrappleMoveSelectionState()
    {
        _isGrappleMoveSelection = false;
        _grappleMoveActor = null;
        _grappleMoveMaxRangeSquares = 0;
        _grappleMoveOpponents.Clear();
        _grappleMovePathsByDestination.Clear();
        _grappleMoveAnswer = null;
    }

    /// <summary>
    /// The grapple move after a won Move check, for PCs and NPCs alike (PHB p.156: up to half speed, bringing the others
    /// along; CMB-103, batch 12 step 19): the destinations within half speed where the whole grapple fits
    /// (<see cref="PrepareGrappleMove"/>), the mover's decider picks one (the UI selection on a PC's own turn, answered by the
    /// click; the AI by AIProfile.ChooseGrappleMoveDestination), and <see cref="ExecuteGrappleMovement"/> drags the grapple
    /// there, provoking from third parties only (CMB-152). <paramref name="uiFlow"/>: the PC grapple menu's flow, whose
    /// continuation (the action choices, the after-attack delay) runs here; otherwise (the AI grapple turn) the returned
    /// coroutine is the move the caller runs, or null when it stays.
    /// </summary>
    private IEnumerator StartGrappleMoveChoice(CharacterController actor, bool uiFlow)
    {
        if (actor == null || actor.Stats == null)
        {
            if (uiFlow)
                ShowActionChoices();
            return null;
        }

        if (!PrepareGrappleMove(actor, out string failure))
        {
            if (!string.IsNullOrEmpty(failure))
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", failure));
            ClearGrappleMoveSelectionState();
            if (uiFlow)
                StartCoroutine(AfterAttackDelay(actor, 0.5f));
            return null;
        }

        var paths = new Dictionary<Vector2Int, List<Vector2Int>>(_grappleMovePathsByDestination);
        var opponents = new List<CharacterController>(_grappleMoveOpponents);
        bool waiting = true;
        bool answeredNow = false;
        Vector2Int? pickedNow = null;
        ManeuverDeciders.For(actor, uiFlow ? (ActorSource?)null : ActorSource.AI).ChooseGrappleMoveDestination(this, actor, paths, opponents, destination =>
        {
            if (waiting)
            {
                answeredNow = true;
                pickedNow = destination;
                return;
            }
            // The selection's click.
            if (destination.HasValue && paths.TryGetValue(destination.Value, out List<Vector2Int> clickedPath))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("↔", $"{actor.Stats.CharacterName} selects grapple move destination ({destination.Value.x},{destination.Value.y})."));
                StartCoroutine(ExecuteGrappleMovement(actor, clickedPath, uiContinuation: true));
            }
            else
            {
                CancelGrappleMoveSelection(actor);
            }
        });
        waiting = false;

        if (!answeredNow)
            return null; // the UI selection is open

        if (pickedNow.HasValue && paths.TryGetValue(pickedNow.Value, out List<Vector2Int> path))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↔", $"{actor.Stats.CharacterName} takes the grapple to ({pickedNow.Value.x},{pickedNow.Value.y})."));
            IEnumerator move = ExecuteGrappleMovement(actor, path, uiContinuation: uiFlow);
            if (!uiFlow)
                return move;
            StartCoroutine(move);
            return null;
        }

        if (uiFlow)
        {
            CancelGrappleMoveSelection(actor);
            return null;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{actor.Stats.CharacterName} chooses not to move after winning grapple control."));
        ClearGrappleMoveSelectionState();
        return null;
    }

    /// <summary>
    /// Sets the grapple move's state (the mover, its opponents, half its speed) and collects its destinations into
    /// _grappleMovePathsByDestination. False, with the log line, when there is nothing to choose: no opponents, no movement
    /// (half speed 0) or no destination where the grapple fits.
    /// </summary>
    private bool PrepareGrappleMove(CharacterController actor, out string failure)
    {
        failure = null;
        if (!actor.TryGetActiveGrappleOpponents(out List<CharacterController> opponents) || opponents.Count == 0)
        {
            failure = $"{actor.Stats.CharacterName} cannot move the grapple: no valid grapple opponents.";
            return false;
        }

        int halfSpeedRange = Mathf.Max(0, GetMoveRangeSquaresIgnoringGrapple(actor) / 2);
        if (halfSpeedRange <= 0)
        {
            failure = $"{actor.Stats.CharacterName} has no available movement (half speed is 0 squares). Grapple move action is spent.";
            return false;
        }

        ClearOverrunChoiceState();
        ClearFreeAdjacentGrappleMoveSelectionState();
        ClearGrappleMoveSelectionState();
        _grappleMoveActor = actor;
        _grappleMoveMaxRangeSquares = halfSpeedRange;
        _grappleMoveOpponents.AddRange(opponents);
        CollectGrappleMoveDestinations(actor);

        if (_grappleMovePathsByDestination.Count == 0)
        {
            failure = $"{actor.Stats.CharacterName} beats the grapple check but has no valid destination within half speed ({halfSpeedRange} squares) while dragging grappled opponents.";
            return false;
        }
        return true;
    }

    /// <summary>
    /// The UI decider's grapple move selection (CMB-103): highlights the destinations when <paramref name="actor"/> can click
    /// now (the controllable creature on its own PC turn) and answers with the square clicked; false otherwise (the AI answers).
    /// </summary>
    internal bool PromptGrappleMoveDestination(CharacterController actor, IReadOnlyDictionary<Vector2Int, List<Vector2Int>> paths,
        IList<CharacterController> opponents, Action<Vector2Int?> answer)
    {
        if (!CanSelectSquareNow(actor) || paths == null || paths.Count == 0)
            return false;

        _isGrappleMoveSelection = true;
        _grappleMoveAnswer = answer;
        CurrentSubPhase = PlayerSubPhase.Moving;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        foreach (Vector2Int destination in paths.Keys)
        {
            SquareCell cell = Grid.GetCell(destination);
            if (cell == null)
                continue;
            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }
        HighlightCharacterFootprint(actor, HighlightType.Selected);
        CombatUI?.SetActionButtonsVisible(false);
        CombatUI?.SetTurnIndicator($"{actor.Stats.CharacterName} - Move while grappling: choose destination within half speed ({_grappleMoveMaxRangeSquares} sq)");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↔", $"Move while grappling: select any highlighted square up to half speed ({_grappleMoveMaxRangeSquares} squares). Grappled opponents will be dragged with you."));
        return true;
    }

    /// <summary>Highlights the open grapple move selection's destinations again (after a cancelled AoO confirmation).</summary>
    private void ShowGrappleMoveRange(CharacterController actor)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        foreach (Vector2Int destination in _grappleMovePathsByDestination.Keys)
        {
            SquareCell cell = Grid.GetCell(destination);
            if (cell == null)
                continue;
            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }
        if (actor != null)
            HighlightCharacterFootprint(actor, HighlightType.Selected);
    }

    /// <summary>Fills _grappleMovePathsByDestination with every square within half speed the grapple can be moved to.</summary>
    private void CollectGrappleMoveDestinations(CharacterController actor)
    {
        _grappleMovePathsByDestination.Clear();
        InvalidatePreviewThreats(); // as ShowMovementRange

        if (actor == null || actor.Stats == null || Grid == null)
            return;

        List<CharacterController> temporarilyClearedOpponents = TemporarilyClearOccupancy(_grappleMoveOpponents);
        try
        {
            List<SquareCell> candidateCells = Grid.GetCellsInRange(actor.GridPosition, _grappleMoveMaxRangeSquares);
            foreach (SquareCell candidate in candidateCells)
            {
                if (candidate == null || candidate.Coords == actor.GridPosition)
                    continue;

                if (!TryBuildGrappleMovePath(actor, candidate.Coords, out List<Vector2Int> path))
                    continue;

                _grappleMovePathsByDestination[candidate.Coords] = path;
            }
        }
        finally
        {
            RestoreOccupancy(temporarilyClearedOpponents);
        }
    }

    private List<CharacterController> TemporarilyClearOccupancy(List<CharacterController> characters)
    {
        var cleared = new List<CharacterController>();
        if (Grid == null || characters == null)
            return cleared;

        for (int i = 0; i < characters.Count; i++)
        {
            CharacterController character = characters[i];
            if (character == null || character.Stats == null || character.Stats.IsDead)
                continue;

            Grid.ClearCreatureOccupancy(character);
            cleared.Add(character);
        }

        return cleared;
    }

    private void RestoreOccupancy(List<CharacterController> characters)
    {
        if (Grid == null || characters == null)
            return;

        for (int i = 0; i < characters.Count; i++)
        {
            CharacterController character = characters[i];
            if (character == null || character.Stats == null || character.Stats.IsDead)
                continue;

            Grid.SetCreatureOccupancy(character, character.GridPosition, character.GetVisualSquaresOccupied());
        }
    }

    private bool TryBuildGrappleMovePath(CharacterController actor, Vector2Int destination, out List<Vector2Int> path)
    {
        path = null;
        if (actor == null || actor.Stats == null)
            return false;

        HashSet<Vector2Int> threatenedSquares = GetPreviewThreatenedSquares(actor);
        AoOPathResult pathResult = FindPath(
            actor,
            destination,
            threatenedSquares,
            _grappleMoveMaxRangeSquares,
            allowThroughAllies: true,
            allowThroughEnemies: false);

        if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
            return false;

        if (!IsValidGrappleGroupTranslation(actor, destination))
            return false;

        path = new List<Vector2Int>(pathResult.Path);
        return true;
    }

    private bool IsValidGrappleGroupTranslation(CharacterController actor, Vector2Int actorDestination)
    {
        if (actor == null || Grid == null)
            return false;

        Vector2Int delta = actorDestination - actor.GridPosition;
        var preferredOpponentDestinations = new Dictionary<CharacterController, Vector2Int>();

        for (int i = 0; i < _grappleMoveOpponents.Count; i++)
        {
            CharacterController opponent = _grappleMoveOpponents[i];
            if (opponent == null || opponent.Stats == null || opponent.Stats.IsDead)
                continue;

            preferredOpponentDestinations[opponent] = opponent.GridPosition + delta;
        }

        return TryResolveGrappleGroupDestinations(actor, actorDestination, preferredOpponentDestinations, out _);
    }

    private bool TryResolveGrappleGroupDestinations(
        CharacterController actor,
        Vector2Int actorDestination,
        Dictionary<CharacterController, Vector2Int> preferredOpponentDestinations,
        out Dictionary<CharacterController, Vector2Int> resolvedOpponentDestinations)
    {
        resolvedOpponentDestinations = new Dictionary<CharacterController, Vector2Int>();
        if (actor == null || actor.Stats == null || Grid == null)
            return false;

        var movingParticipants = new HashSet<CharacterController> { actor };
        if (preferredOpponentDestinations != null)
        {
            foreach (CharacterController opponent in preferredOpponentDestinations.Keys)
            {
                if (opponent == null || opponent.Stats == null || opponent.Stats.IsDead)
                    continue;
                movingParticipants.Add(opponent);
            }
        }

        var claimedSquares = new Dictionary<Vector2Int, CharacterController>();
        if (!TryClaimDestinationSquares(actor, actorDestination, movingParticipants, claimedSquares))
            return false;

        if (preferredOpponentDestinations == null)
            return true;

        var neighborCandidates = new List<Vector2Int>(SquareGridUtils.GetNeighbors(actorDestination));

        foreach (KeyValuePair<CharacterController, Vector2Int> kvp in preferredOpponentDestinations)
        {
            CharacterController opponent = kvp.Key;
            if (opponent == null || opponent.Stats == null || opponent.Stats.IsDead)
                continue;

            Vector2Int preferredDestination = kvp.Value;
            bool foundPlacement = false;

            if (TryClaimDestinationSquares(opponent, preferredDestination, movingParticipants, claimedSquares))
            {
                resolvedOpponentDestinations[opponent] = preferredDestination;
                continue;
            }

            int bestIndex = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < neighborCandidates.Count; i++)
            {
                Vector2Int candidate = neighborCandidates[i];
                int distance = SquareGridUtils.GetDistance(candidate, preferredDestination);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0 && bestIndex < neighborCandidates.Count)
            {
                Vector2Int prioritized = neighborCandidates[bestIndex];
                neighborCandidates.RemoveAt(bestIndex);
                neighborCandidates.Insert(0, prioritized);
            }

            for (int i = 0; i < neighborCandidates.Count; i++)
            {
                Vector2Int fallbackDestination = neighborCandidates[i];
                if (!TryClaimDestinationSquares(opponent, fallbackDestination, movingParticipants, claimedSquares))
                    continue;

                resolvedOpponentDestinations[opponent] = fallbackDestination;
                foundPlacement = true;
                break;
            }

            if (!foundPlacement)
                return false;
        }

        return true;
    }

    private bool TryClaimDestinationSquares(
        CharacterController participant,
        Vector2Int destination,
        HashSet<CharacterController> movingParticipants,
        Dictionary<Vector2Int, CharacterController> claimedSquares)
    {
        if (participant == null || participant.Stats == null || Grid == null)
            return false;

        int sizeSquares = participant.GetVisualSquaresOccupied();
        if (!Grid.CanPlaceCreature(destination, sizeSquares, participant, ignoreOtherOccupants: true))
            return false;

        List<Vector2Int> occupied = Grid.GetOccupiedSquares(destination, sizeSquares);
        for (int squareIndex = 0; squareIndex < occupied.Count; squareIndex++)
        {
            Vector2Int square = occupied[squareIndex];
            if (!Grid.IsValidPosition(square))
                return false;

            if (claimedSquares.TryGetValue(square, out CharacterController existingOwner) && existingOwner != participant)
                return false;

            SquareCell cell = Grid.GetCell(square);
            if (cell == null)
                return false;

            CharacterController occupant = cell.Occupant;
            if (cell.IsOccupied && occupant != null && !movingParticipants.Contains(occupant))
                return false;
        }

        for (int squareIndex = 0; squareIndex < occupied.Count; squareIndex++)
            claimedSquares[occupied[squareIndex]] = participant;

        return true;
    }

    private void HandleGrappleMovementClick(CharacterController actor, SquareCell cell)
    {
        if (!_isGrappleMoveSelection || actor == null || cell == null)
            return;

        if (_grappleMoveActor != actor)
        {
            ClearGrappleMoveSelectionState();
            ShowActionChoices();
            return;
        }

        if (cell.Coords == actor.GridPosition)
        {
            CancelGrappleMoveSelection(actor);
            return;
        }

        if (!_highlightedCells.Contains(cell))
            return;

        if (!_grappleMovePathsByDestination.TryGetValue(cell.Coords, out List<Vector2Int> selectedPath)
            || selectedPath == null
            || selectedPath.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Invalid grapple move destination."));
            return;
        }

        // The UI decider's answer (StartGrappleMoveChoice runs the move).
        Action<Vector2Int?> answer = _grappleMoveAnswer;
        _isGrappleMoveSelection = false;
        if (answer != null)
        {
            answer(cell.Coords);
            return;
        }

        Vector2Int destination = selectedPath[selectedPath.Count - 1];
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↔", $"{actor.Stats.CharacterName} selects grapple move destination ({destination.x},{destination.y})."));
        StartCoroutine(ExecuteGrappleMovement(actor, selectedPath, uiContinuation: true));
    }

    /// <summary>
    /// Drags the grapple along <paramref name="actorPath"/> (PHB p.156; CMB-152 for the AoOs), for PCs and NPCs alike.
    /// <paramref name="uiContinuation"/>: the PC flow's end (the turn ends when an AoO dropped the PC, else the action
    /// choices); false for the AI grapple turn, which goes on by itself.
    /// </summary>
    private IEnumerator ExecuteGrappleMovement(CharacterController actor, List<Vector2Int> actorPath, bool uiContinuation = true)
    {
        if (actor == null || actor.Stats == null || actorPath == null || actorPath.Count == 0)
        {
            ClearGrappleMoveSelectionState();
            yield break;
        }

        if (uiContinuation)
            CurrentSubPhase = PlayerSubPhase.Animating;

        if (_pathPreview != null) _pathPreview.HidePath();
        if (_hoverMarker != null) _hoverMarker.Hide();

        Vector2Int actorStart = actor.GridPosition;
        var opponentStartPositions = new Dictionary<CharacterController, Vector2Int>();
        var movedOpponents = new List<CharacterController>();

        for (int i = 0; i < _grappleMoveOpponents.Count; i++)
        {
            CharacterController opponent = _grappleMoveOpponents[i];
            if (opponent == null || opponent.Stats == null || opponent.Stats.IsDead)
                continue;

            opponentStartPositions[opponent] = opponent.GridPosition;
            movedOpponents.Add(opponent);
        }

        List<CharacterController> temporarilyClearedOpponents = TemporarilyClearOccupancy(movedOpponents);

        // Moving the grapple provokes attacks of opportunity from third parties as the grappler leaves threatened
        // squares, never from the creatures in the grapple (owner interpretation 2026-10-11, CMB-152). The shared executor
        // resolves each before its step and records the round's movement opportunity (CMB-128); an AoO that drops or
        // trips the grappler stops the move, and the opponents are dragged as far as it got. The dragged opponents
        // provoke from no one: a creature moved by another creature's action provokes only where a rule says so (PHB
        // p.137; only bull rush does, PHB p.154) (delegated RAW reading 2026-10-14, CMB-152; RULES_COVERAGE 4.1).
        List<AoOThreatInfo> dragAoOs = ThreatSystem.AnalyzePathForAoOs(actor, actorPath, GetAllCharacters(),
            excludedThreateners: new List<CharacterController>(movedOpponents));
        var dragOutcome = new MovementAoOStepOutcome();
        yield return StartCoroutine(ExecutePathWithMovementAoOs(actor, actorPath, dragAoOs, PlayerMoveSecondsPerStep, "AoO (moving the grapple)", dragOutcome));

        // An AoO that dropped the grappler ends the grapple (incapacitation release) and its drag: the opponents stay
        // where they were, and a dropped PC's turn ends, as after its ordinary move.
        bool grapplerDropped = dragOutcome.Incapacitated || ThreatSystem.IsMoverIncapacitated(actor) || !actor.IsGrappling();
        // Stopped in the space of a creature outside the grapple, which it only passes: back to a legal one (PHB p.148).
        if (!grapplerDropped)
            EndMoveInLegalSpace(actor, actorStart, actorPath, movesGrapple: true);
        Vector2Int movementDelta = actor.GridPosition - actorStart;
        var draggedMessages = new List<string>();

        if (grapplerDropped)
        {
            RestoreOccupancy(temporarilyClearedOpponents);
            EndMoveInLegalSpace(actor, actorStart, actorPath);
            CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⛔", $"{actor.Stats.CharacterName}'s grapple move stops after an attack of opportunity; nobody is dragged further."));
        }
        else if (movementDelta != Vector2Int.zero && movedOpponents.Count > 0)
        {
            var preferredOpponentDestinations = new Dictionary<CharacterController, Vector2Int>();
            for (int i = 0; i < movedOpponents.Count; i++)
            {
                CharacterController opponent = movedOpponents[i];
                if (!opponentStartPositions.TryGetValue(opponent, out Vector2Int opponentStart))
                    continue;

                preferredOpponentDestinations[opponent] = opponentStart + movementDelta;
            }

            if (TryResolveGrappleGroupDestinations(actor, actor.GridPosition, preferredOpponentDestinations, out Dictionary<CharacterController, Vector2Int> resolvedOpponentDestinations))
            {
                var movedSet = new HashSet<CharacterController>();
                for (int i = 0; i < movedOpponents.Count; i++)
                {
                    CharacterController opponent = movedOpponents[i];
                    if (!resolvedOpponentDestinations.TryGetValue(opponent, out Vector2Int opponentDestination))
                        continue;

                    SquareCell destinationCell = Grid.GetCell(opponentDestination);
                    if (destinationCell == null)
                    {
                        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Grapple drag failed for {opponent.Stats.CharacterName}: invalid destination square."));
                        continue;
                    }

                    opponent.MoveToCell(destinationCell, markAsMoved: false, forced: true);
                    if (opponent.GridPosition == opponentDestination)
                    {
                        movedSet.Add(opponent);
                        draggedMessages.Add($"{opponent.Stats.CharacterName} dragged to ({opponentDestination.x},{opponentDestination.y})");
                    }
                    else if (opponentStartPositions.TryGetValue(opponent, out Vector2Int failedStart))
                    {
                        Grid.SetCreatureOccupancy(opponent, failedStart, opponent.GetVisualSquaresOccupied());
                        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Grapple drag failed for {opponent.Stats.CharacterName}: destination blocked."));
                    }
                }

                for (int i = 0; i < movedOpponents.Count; i++)
                {
                    CharacterController opponent = movedOpponents[i];
                    if (movedSet.Contains(opponent))
                        continue;

                    if (opponentStartPositions.TryGetValue(opponent, out Vector2Int startPosition))
                        Grid.SetCreatureOccupancy(opponent, startPosition, opponent.GetVisualSquaresOccupied());
                }
            }
            else
            {
                for (int i = 0; i < movedOpponents.Count; i++)
                {
                    CharacterController opponent = movedOpponents[i];
                    if (opponentStartPositions.TryGetValue(opponent, out Vector2Int startPosition))
                        Grid.SetCreatureOccupancy(opponent, startPosition, opponent.GetVisualSquaresOccupied());
                }

                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Grapple drag destination became invalid; opponents remain in place."));
            }
        }
        else
        {
            RestoreOccupancy(temporarilyClearedOpponents);
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↔", $"{actor.Stats.CharacterName} moves while grappling from ({actorStart.x},{actorStart.y}) to ({actor.GridPosition.x},{actor.GridPosition.y})."));
        for (int i = 0; i < draggedMessages.Count; i++)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   • {draggedMessages[i]}"));

        RefreshFlankedConditions();
        UpdateAllStatsUI();
        InvalidatePreviewThreats();

        ClearGrappleMoveSelectionState();

        // An AoO on the way may have dropped the last creature of a side (CORE-011).
        if (EvaluateCombatEnd("GrappleMove"))
            yield break;

        if (!uiContinuation)
            yield break;

        if (ThreatSystem.IsMoverIncapacitated(actor) && IsCurrentTurnOf(actor) && actor.IsControllable)
        {
            EndActivePCTurn();
            yield break;
        }

        ShowActionChoices();
    }

    private void CancelGrappleMoveSelection(CharacterController actor)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        ClearGrappleMoveSelectionState();

        if (actor != null && actor.Stats != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{actor.Stats.CharacterName} chooses not to move after winning grapple control."));

        ShowActionChoices();
    }

    private void BeginGrappleContextMenuDisplayLock(CharacterController actor)
    {
        if (_grappleContextMenuLockOwner == actor)
            return;

        EndGrappleContextMenuDisplayLock();

        if (actor == null)
            return;

        actor.SetGrappleContextMenuDisplayLocked(true);
        _grappleContextMenuLockOwner = actor;
    }

    private void EndGrappleContextMenuDisplayLock()
    {
        if (_grappleContextMenuLockOwner == null)
            return;

        _grappleContextMenuLockOwner.SetGrappleContextMenuDisplayLocked(false);
        _grappleContextMenuLockOwner = null;
    }

    private void ShowGrappleActionMenu(CharacterController actor, CharacterController opponent)
    {
        LogMenuFlow("ShowGrappleActionMenu:ENTER", actor, $"opponent={(opponent != null && opponent.Stats != null ? opponent.Stats.CharacterName : "<null>")}");

        if (actor == null || opponent == null)
        {
            LogMenuFlow("ShowGrappleActionMenu:NULL_ACTOR_OR_OPPONENT", actor);
            ShowActionChoices();
            return;
        }

        if (!actor.TryGetGrappleState(out CharacterController liveOpponent, out _, out bool isPinned, out bool opponentPinned))
        {
            LogMenuFlow("ShowGrappleActionMenu:NO_LONGER_GRAPPLING", actor);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} is no longer in a grapple."));
            ShowActionChoices();
            return;
        }

        opponent = liveOpponent;
        BeginGrappleContextMenuDisplayLock(actor);
        // On the pinner's renewal turn the full menu shows, with Pin as the renewal (PHB p.156, CMB-120).
        bool isPinning = actor.IsHoldingPinThisRound();
        bool pinRenewalDue = actor.IsPinRenewalDue();

        var options = new List<(GrappleActionType Action, string Label, bool Enabled, string DisabledMessage)>();

        if (isPinned)
        {
            bool hasStandardAction = actor.Actions != null && actor.Actions.HasStandardAction;
            bool hasIterativeAttack = CanUseGrappleAttackOption(actor, GrappleActionType.OpposedGrappleEscape);
            options.Add((
                GrappleActionType.EscapeArtist,
                $"Escape Artist check (Std): d20 + Escape Artist, opposed by {opponent.Stats.CharacterName}'s grapple check ({opponent.GetGrappleModifier():+#;-#;0})",
                hasStandardAction,
                hasStandardAction ? string.Empty : "Standard action already spent."));
            options.Add((
                GrappleActionType.OpposedGrappleEscape,
                $"Break grapple (opposed grapple check, {CharacterStats.FormatMod(GetCurrentGrappleAttackBonus(actor, GrappleActionType.OpposedGrappleEscape))} BAB)",
                hasIterativeAttack,
                hasIterativeAttack ? string.Empty : "No shared grapple attacks remaining."));
        }
        else
        {
            List<DisarmableHeldItemOption> opponentLightWeaponOptions = opponent.GetEquippedLightHandWeaponOptions();
            bool hasOpponentLightWeapon = opponentLightWeaponOptions != null && opponentLightWeaponOptions.Count > 0;

            void AddOption(GrappleActionType actionType, string label, bool requiresStandardAction = true)
            {
                bool enabled = CanUseGrappleAction(actor, actionType);
                string disabledReason = enabled ? string.Empty : "Action is not allowed in the current pin state.";

                if (enabled)
                {
                    if (CharacterController.IsIterativeGrappleAttackAction(actionType))
                    {
                        enabled = CanUseGrappleAttackOption(actor, actionType);
                        if (!enabled)
                            disabledReason = "No shared grapple attacks remaining.";
                    }
                    else if (requiresStandardAction)
                    {
                        enabled = actor.Actions != null && actor.Actions.HasStandardAction;
                        if (!enabled)
                            disabledReason = "Standard action already spent.";
                    }
                }

                string displayLabel = enabled ? label : $"{label} (Unavailable)";
                options.Add((actionType, displayLabel, enabled, disabledReason));
            }

            if (isPinning)
            {
                AddOption(GrappleActionType.DamageOpponent, $"Damage {opponent.Stats.CharacterName} (opposed grapple check)");

                string useWeaponLabel = hasOpponentLightWeapon
                    ? $"Use {opponent.Stats.CharacterName}'s Weapon"
                    : $"Use Opponent Weapon (Unavailable: {opponent.Stats.CharacterName} has no equipped light weapon)";
                bool canUseOpponentWeapon = hasOpponentLightWeapon;
                if (!canUseOpponentWeapon)
                {
                    options.Add((
                        GrappleActionType.UseOpponentWeapon,
                        useWeaponLabel,
                        false,
                        $"{opponent.Stats.CharacterName} has no equipped light weapon."));
                }
                else
                {
                    AddOption(GrappleActionType.UseOpponentWeapon, useWeaponLabel);
                }

                AddOption(GrappleActionType.MoveHalfSpeed, $"Move (dragging {opponent.Stats.CharacterName})");
                AddOption(GrappleActionType.DisarmSmallObject, $"Disarm Small Object from {opponent.Stats.CharacterName} (stub)");

                bool canReleasePinnedOpponent = opponentPinned;
                options.Add((
                    GrappleActionType.ReleasePinnedOpponent,
                    canReleasePinnedOpponent
                        ? $"Release {opponent.Stats.CharacterName} from pin (free action, ends the grapple)"
                        : "Release Pinned Opponent (No pinned opponent)",
                    canReleasePinnedOpponent,
                    canReleasePinnedOpponent ? string.Empty : "No pinned opponent to release."));
            }
            else
            {
                NaturalAttackDefinition grabDamageAttack = actor.GetImprovedGrabDamageAttackForGrappleCheck();
                AddOption(GrappleActionType.DamageOpponent, grabDamageAttack != null
                    ? $"Deal grapple damage (opposed check + {grabDamageAttack.Name} damage, Improved Grab; choose lethal/nonlethal)"
                    : "Deal grapple damage (opposed check + unarmed strike damage; choose lethal/nonlethal)");

                bool actorHasMainHandLightWeapon = actor.CanAttackWithLightWeaponWhileGrappling(out ItemData actorMainHandLightWeapon, out string actorLightWeaponReason);
                options.Add((
                    GrappleActionType.AttackWithLightWeapon,
                    actorHasMainHandLightWeapon
                        ? $"Attack with Light Weapon: {actorMainHandLightWeapon.Name} (-4 attack roll, no grapple check)"
                        : $"Attack with Light Weapon (Unavailable: {actorLightWeaponReason})",
                    actorHasMainHandLightWeapon && CanUseGrappleAttackOption(actor, GrappleActionType.AttackWithLightWeapon),
                    actorHasMainHandLightWeapon ? string.Empty : actorLightWeaponReason));

                bool actorCanAttackUnarmed = actor.CanAttackUnarmedWhileGrappling(out string actorUnarmedReason);
                string unarmedLabel = actor.UsesNaturalAttacksForGrappleAttack()
                    ? "Natural Attack (one natural weapon, -4 attack roll, no grapple check)"
                    : "Attack Unarmed (-4 attack roll, no grapple check)";
                options.Add((
                    GrappleActionType.AttackUnarmed,
                    actorCanAttackUnarmed
                        ? unarmedLabel
                        : $"Attack Unarmed (Unavailable: {actorUnarmedReason})",
                    actorCanAttackUnarmed && CanUseGrappleAttackOption(actor, GrappleActionType.AttackUnarmed),
                    actorCanAttackUnarmed ? string.Empty : actorUnarmedReason));

                string useWeaponLabel = hasOpponentLightWeapon
                    ? "Use Opponent's Weapon (opposed grapple check, then immediate attack at -4; choose weapon hand)"
                    : $"Use Opponent's Weapon (Unavailable: {opponent.Stats.CharacterName} has no equipped light weapon)";
                options.Add((
                    GrappleActionType.UseOpponentWeapon,
                    useWeaponLabel,
                    hasOpponentLightWeapon && CanUseGrappleAttackOption(actor, GrappleActionType.UseOpponentWeapon),
                    hasOpponentLightWeapon ? string.Empty : $"{opponent.Stats.CharacterName} has no equipped light weapon."));

                if (pinRenewalDue)
                    AddOption(GrappleActionType.PinOpponent, $"Pin {opponent.Stats.CharacterName} again (opposed grapple check; success holds the pin another round, failure ends it; any other action lets it end)");
                else
                    AddOption(GrappleActionType.PinOpponent, $"Pin {opponent.Stats.CharacterName} (opposed grapple check)");
                if (actor.Stats != null && actor.Stats.HasRake)
                {
                    // MM p.314 (CMB-144): the rake's claws need a turn begun grappling and a full attack (it spends the move action).
                    bool canRake = actor.CanRakeInGrapple(out string rakeReason);
                    options.Add((
                        GrappleActionType.Rake,
                        canRake
                            ? $"Rake {opponent.Stats.CharacterName} (extra claw attacks, no -4; makes this turn a full attack)"
                            : $"Rake (Unavailable: {rakeReason})",
                        canRake,
                        canRake ? string.Empty : rakeReason));
                }
                AddOption(GrappleActionType.DrawLightWeapon, "Draw a Light Weapon (Not yet implemented)");
                AddOption(GrappleActionType.RetrieveSpellComponent, "Retrieve a Spell Component (full-round action, no grapple check; PHB p.156)");
                AddOption(GrappleActionType.MoveHalfSpeed, "Move while grappling (standard action, beat opposed grapple check(s), then move at half speed)");
                AddOption(GrappleActionType.OpposedGrappleEscape, $"Break grapple (opposed grapple check vs {opponent.Stats.CharacterName})");
                AddOption(GrappleActionType.EscapeArtist, $"Escape Artist check (d20 + Escape Artist), opposed by {opponent.Stats.CharacterName}'s grapple check ({opponent.GetGrappleModifier():+#;-#;0})");
                if (pinRenewalDue && opponentPinned)
                {
                    options.Add((
                        GrappleActionType.ReleasePinnedOpponent,
                        $"Release {opponent.Stats.CharacterName} from pin (free action, ends the grapple)",
                        true,
                        string.Empty));
                }
            }
        }

        List<string> optionLabels = new List<string>(options.Count);
        List<bool> optionEnabledStates = new List<bool>(options.Count);
        foreach (var option in options)
        {
            optionLabels.Add(option.Enabled ? option.Label : $"{option.Label} (Unavailable)");
            optionEnabledStates.Add(option.Enabled);
        }

        LogMenuFlow("ShowGrappleActionMenu:SHOW_MENU", actor, $"optionCount={options.Count}, isPinned={isPinned}, opponentPinned={opponentPinned}, isPinning={isPinning}");

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleActionMenu",
            optionLabels: optionLabels,
            optionEnabledStates: optionEnabledStates,
            onSelect: selectedIndex =>
            {
                LogMenuFlow("ShowGrappleActionMenu:OPTION_SELECTED", actor, $"selectedIndex={selectedIndex}");

                if (selectedIndex < 0 || selectedIndex >= options.Count)
                {
                    LogMenuFlow("ShowGrappleActionMenu:OPTION_INVALID", actor, $"selectedIndex={selectedIndex}");
                    ShowActionChoices();
                    return;
                }

                if (!options[selectedIndex].Enabled)
                {
                    string blockedMessage = string.IsNullOrEmpty(options[selectedIndex].DisabledMessage)
                        ? options[selectedIndex].Label
                        : options[selectedIndex].DisabledMessage;
                    LogMenuFlow("ShowGrappleActionMenu:OPTION_BLOCKED", actor, $"selectedIndex={selectedIndex}, reason={blockedMessage}");
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{blockedMessage}"));
                    ShowGrappleActionMenu(actor, opponent);
                    return;
                }

                ResolveGrappleActionSelection(actor, options[selectedIndex].Action);
            },
            onCancel: () =>
            {
                LogMenuFlow("ShowGrappleActionMenu:CANCEL", actor);
                ShowActionChoices();
            });
    }

    private void ResolveGrappleActionSelection(CharacterController actor, GrappleActionType actionType)
    {
        LogMenuFlow("ResolveGrappleActionSelection:ENTER", actor, $"actionType={actionType}");

        if (actor == null || actor.Stats == null)
        {
            LogMenuFlow("ResolveGrappleActionSelection:NULL_ACTOR", actor, $"actionType={actionType}");
            ShowActionChoices();
            return;
        }

        if (actionType == GrappleActionType.DamageOpponent)
        {
            ShowGrappleDamageModeMenu(actor);
            return;
        }

        if (actionType == GrappleActionType.UseOpponentWeapon)
        {
            if (!TryPromptImprovedGrabCheckDamageMode(actor, actionType, mode => ShowUseOpponentWeaponHandSelectionMenu(actor, mode)))
                ShowUseOpponentWeaponHandSelectionMenu(actor);
            return;
        }

        if (actionType == GrappleActionType.AttackUnarmed && actor.UsesNaturalAttacksForGrappleAttack())
        {
            ShowGrappleNaturalAttackMenu(actor);
            return;
        }

        if (!TryPromptImprovedGrabCheckDamageMode(actor, actionType, mode => ExecuteGrappleAction(actor, actionType, mode)))
            ExecuteGrappleAction(actor, actionType);
    }

    /// <summary>
    /// PC side of the Improved Grab hold damage on a grapple check other than the Damage action (MM p.310; owner ruling
    /// 2026-10-14): when a won <paramref name="actionType"/> check would also deal the establishing attack's damage
    /// (CharacterController.WouldGrappleActionDealImprovedGrabDamage: pin, move, use opponent's weapon or an escape from a
    /// pin, in the rounds after the grab), the player picks the damage mode first, lethal or nonlethal at -4 on the check
    /// (delegated RAW reading 2026-10-14, PHB p.146 and p.156), and <paramref name="onChosen"/> goes on with it. False,
    /// with nothing shown, when no hold damage applies; the AI takes the lethal default (a null mode) on the same resolver.
    /// </summary>
    private bool TryPromptImprovedGrabCheckDamageMode(CharacterController actor, GrappleActionType actionType, Action<AttackDamageMode> onChosen)
    {
        if (actor == null || actor.Stats == null || CombatUI == null || !actor.WouldGrappleActionDealImprovedGrabDamage(actionType))
            return false;

        NaturalAttackDefinition holdAttack = actor.GetImprovedGrabDamageAttackForGrappleCheck();
        string attackName = holdAttack != null && !string.IsNullOrWhiteSpace(holdAttack.Name) ? holdAttack.Name.Trim() : "grabbing attack";
        var modes = new List<AttackDamageMode> { AttackDamageMode.Lethal, AttackDamageMode.Nonlethal };
        var labels = new List<string>
        {
            $"Lethal damage ({attackName} damage if the check wins, Improved Grab; no grapple penalty)",
            $"Nonlethal damage ({attackName} damage if the check wins; -4 penalty on your grapple check)"
        };

        BeginGrappleContextMenuDisplayLock(actor);
        LogMenuFlow("TryPromptImprovedGrabCheckDamageMode:SHOW_MENU", actor, $"actionType={actionType}");
        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleHoldDamageModeMenu",
            optionLabels: labels,
            optionEnabledStates: new List<bool> { true, true },
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= modes.Count)
                {
                    ShowActionChoices();
                    return;
                }

                onChosen?.Invoke(modes[selectedIndex]);
            },
            onCancel: () =>
            {
                LogMenuFlow("TryPromptImprovedGrabCheckDamageMode:CANCEL", actor);
                ShowActionChoices();
            });
        return true;
    }

    /// <summary>
    /// The natural attacks a grapple attack action can make for <paramref name="actor"/> (CMB-127): the shared options
    /// (CharacterController.GetGrappleNaturalAttackOptions), with the active PC's natural-attack buttons' own record of
    /// used natural attacks counted as used too.
    /// </summary>
    private List<CharacterController.GrappleNaturalAttackOption> GetGrappleNaturalAttackOptionsFor(CharacterController actor)
    {
        if (actor == null)
            return new List<CharacterController.GrappleNaturalAttackOption>();

        return actor.GetGrappleNaturalAttackOptions(index => IsNaturalAttackSequenceIndexUsed(actor, index));
    }

    /// <summary>Menu label of one grapple natural attack: name, primary or secondary, its normal bonus, and Haste when it is the Haste attack.</summary>
    private static string BuildGrappleNaturalAttackLabel(CharacterController actor, CharacterController.GrappleNaturalAttackOption option)
    {
        NaturalAttackDefinition natural = actor.Stats.GetNaturalAttackAtSequenceIndex(option.NaturalAttackIndex);
        string name = natural != null && !string.IsNullOrWhiteSpace(natural.Name) ? natural.Name.Trim() : "Natural attack";
        string role = natural != null && natural.IsPrimary ? "primary" : "secondary";
        int bonus = natural != null ? actor.Stats.GetNaturalAttackBonus(natural) : 0;
        return option.IsHasteExtraAttack
            ? $"{name} (Haste, {role} {CharacterStats.FormatMod(bonus)}, -4 grappling)"
            : $"{name} ({role} {CharacterStats.FormatMod(bonus)}, -4 grappling)";
    }

    /// <summary>
    /// PC grapple attack with a natural weapon (PHB p.156; MM p.314; CMB-127): the player picks which natural attack
    /// this grapple attack action makes; with one option it is made at once. The step is committed with that natural
    /// attack in ExecuteGrappleAction, as the AI's choice is in AI_GrappleRestrictedTurn.
    /// </summary>
    private void ShowGrappleNaturalAttackMenu(CharacterController actor)
    {
        LogMenuFlow("ShowGrappleNaturalAttackMenu:ENTER", actor);

        if (actor == null || actor.Stats == null || !actor.IsGrappling())
        {
            ShowActionChoices();
            return;
        }

        // The rake (MM p.314, CMB-144) is offered here too, as its own option, whenever CanRakeInGrapple allows it: it
        // takes no step of the BAB ladder, so it stays open after the turn's grapple actions are spent. The grapple action
        // menu that also lists it is not reachable from the action panel (UI-028).
        bool canRake = actor.CanRakeInGrapple(out _);
        bool canGrappleAttack = CanUseGrappleAttackOption(actor, GrappleActionType.AttackUnarmed);
        List<CharacterController.GrappleNaturalAttackOption> options = canGrappleAttack
            ? GetGrappleNaturalAttackOptionsFor(actor)
            : new List<CharacterController.GrappleNaturalAttackOption>();
        if (options.Count == 0 && !canRake)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", canGrappleAttack
                ? $"{actor.Stats.CharacterName} has no natural attack left this turn."
                : $"{actor.Stats.CharacterName} has no grapple attack left on its BAB ladder this turn (PHB p.156)."));
            ShowActionChoices();
            return;
        }

        if (options.Count == 1 && !canRake)
        {
            ExecuteGrappleAction(actor, GrappleActionType.AttackUnarmed, null, null, options[0].NaturalAttackIndex, options[0].IsHasteExtraAttack);
            return;
        }

        BeginGrappleContextMenuDisplayLock(actor);

        int rakeOffset = canRake ? 1 : 0;
        var labels = new List<string>(options.Count + rakeOffset);
        if (canRake)
            labels.Add("Rake (extra claw attacks, no -4; makes this turn a full attack; MM p.314)");
        for (int i = 0; i < options.Count; i++)
            labels.Add(BuildGrappleNaturalAttackLabel(actor, options[i]));

        LogMenuFlow("ShowGrappleNaturalAttackMenu:SHOW_MENU", actor, $"optionCount={options.Count}");

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleNaturalAttackMenu",
            optionLabels: labels,
            optionEnabledStates: null,
            onSelect: selectedIndex =>
            {
                LogMenuFlow("ShowGrappleNaturalAttackMenu:OPTION_SELECTED", actor, $"selectedIndex={selectedIndex}");
                if (canRake && selectedIndex == 0)
                {
                    ExecuteGrappleAction(actor, GrappleActionType.Rake);
                    return;
                }

                int optionIndex = selectedIndex - rakeOffset;
                if (optionIndex < 0 || optionIndex >= options.Count)
                {
                    ShowActionChoices();
                    return;
                }

                ExecuteGrappleAction(actor, GrappleActionType.AttackUnarmed, null, null,
                    options[optionIndex].NaturalAttackIndex, options[optionIndex].IsHasteExtraAttack);
            },
            onCancel: () =>
            {
                LogMenuFlow("ShowGrappleNaturalAttackMenu:CANCEL", actor);
                ShowActionChoices();
            });
    }

    private void ShowUseOpponentWeaponHandSelectionMenu(CharacterController actor, AttackDamageMode? holdDamageMode = null)
    {
        LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:ENTER", actor);

        if (actor == null || actor.Stats == null)
        {
            LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:NULL_ACTOR", actor);
            ShowActionChoices();
            return;
        }

        if (!actor.TryGetGrappleState(out CharacterController opponent, out _, out bool isPinned, out _))
        {
            LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:NO_LONGER_GRAPPLING", actor);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} is no longer in a grapple."));
            ShowActionChoices();
            return;
        }

        if (isPinned)
        {
            LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:ACTOR_PINNED", actor);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} is pinned and cannot use opponent's weapon."));
            ShowActionChoices();
            return;
        }

        BeginGrappleContextMenuDisplayLock(actor);

        List<DisarmableHeldItemOption> options = opponent.GetEquippedLightHandWeaponOptions();
        if (options == null || options.Count == 0)
        {
            LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:NO_OPTIONS", actor, $"opponent={opponent.Stats.CharacterName}");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{opponent.Stats.CharacterName} has no equipped light weapon to use."));
            ShowActionChoices();
            return;
        }

        var labels = new List<string>(options.Count);
        for (int i = 0; i < options.Count; i++)
        {
            string handLabel = options[i].HandSlot == EquipSlot.RightHand ? "Right Hand" : "Left Hand";
            labels.Add($"{options[i].HeldItem.Name} ({handLabel}, light weapon)");
        }

        var enabledStates = new List<bool>(labels.Count);
        for (int i = 0; i < labels.Count; i++)
            enabledStates.Add(true);

        LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:SHOW_MENU", actor, $"optionCount={options.Count}");

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleUseWeaponMenu",
            optionLabels: labels,
            optionEnabledStates: enabledStates,
            onSelect: selectedIndex =>
            {
                LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:OPTION_SELECTED", actor, $"selectedIndex={selectedIndex}");

                if (selectedIndex < 0 || selectedIndex >= options.Count)
                {
                    LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:OPTION_INVALID", actor, $"selectedIndex={selectedIndex}");
                    ShowActionChoices();
                    return;
                }

                ExecuteGrappleAction(actor, GrappleActionType.UseOpponentWeapon, holdDamageMode, options[selectedIndex].HandSlot);
            },
            onCancel: () =>
            {
                LogMenuFlow("ShowUseOpponentWeaponHandSelectionMenu:CANCEL", actor);
                ShowActionChoices();
            });
    }
    private void ShowGrappleDamageModeMenu(CharacterController actor)
    {
        LogMenuFlow("ShowGrappleDamageModeMenu:ENTER", actor);

        if (actor == null || actor.Stats == null)
        {
            LogMenuFlow("ShowGrappleDamageModeMenu:NULL_ACTOR", actor);
            ShowActionChoices();
            return;
        }

        // A holder with one body part makes its Damage check against the creature it holds (MM p.310, CMB-163).
        if (!actor.TryGetGrappleState(out CharacterController opponent, out _, out _, out _)
            && !actor.TryGetImprovedGrabHold(out opponent, out _))
        {
            LogMenuFlow("ShowGrappleDamageModeMenu:NO_LONGER_GRAPPLING", actor);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} is no longer in a grapple."));
            ShowActionChoices();
            return;
        }

        BeginGrappleContextMenuDisplayLock(actor);

        // The resolver's own rule (CharacterController.GetGrappleDamageModeRule): after an Improved Grab the establishing
        // attack's damage, lethal by default, nonlethal at -4 (MM p.310, CMB-148); else unarmed strike damage, whose default
        // and penalties follow the monk exception, Improved Unarmed Strike and a gauntlet (PHB p.156, p.96, p.118).
        CharacterController.GrappleDamageModeRule rule = actor.GetGrappleDamageModeRule();
        string source = rule.HoldAttack != null
            ? $"{rule.HoldAttack.Name} damage, Improved Grab"
            : (rule.Reason ?? "unarmed strike");
        string Label(AttackDamageMode mode)
        {
            int penalty = mode == AttackDamageMode.Lethal ? rule.LethalPenalty : rule.NonlethalPenalty;
            string head = mode == AttackDamageMode.Lethal ? "Lethal damage" : "Nonlethal damage";
            string isDefault = mode == rule.DefaultMode ? "default, " : string.Empty;
            string penaltyText = penalty != 0 ? $"{penalty} penalty on your grapple check" : "no grapple penalty";
            return $"{head} ({source}; {isDefault}{penaltyText})";
        }
        AttackDamageMode other = rule.DefaultMode == AttackDamageMode.Lethal ? AttackDamageMode.Nonlethal : AttackDamageMode.Lethal;
        var options = new List<(AttackDamageMode mode, string label)>
        {
            (rule.DefaultMode, Label(rule.DefaultMode)),
            (other, Label(other))
        };

        var labels = new List<string>(options.Count);
        foreach (var option in options)
            labels.Add(option.label);

        var enabledStates = new List<bool>(labels.Count);
        for (int i = 0; i < labels.Count; i++)
            enabledStates.Add(true);

        LogMenuFlow("ShowGrappleDamageModeMenu:SHOW_MENU", actor, $"optionCount={options.Count}");

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "GrappleDamageModeMenu",
            optionLabels: labels,
            optionEnabledStates: enabledStates,
            onSelect: selectedIndex =>
            {
                LogMenuFlow("ShowGrappleDamageModeMenu:OPTION_SELECTED", actor, $"selectedIndex={selectedIndex}");

                if (selectedIndex < 0 || selectedIndex >= options.Count)
                {
                    LogMenuFlow("ShowGrappleDamageModeMenu:OPTION_INVALID", actor, $"selectedIndex={selectedIndex}");
                    ShowActionChoices();
                    return;
                }

                ExecuteGrappleAction(actor, GrappleActionType.DamageOpponent, options[selectedIndex].mode);
            },
            onCancel: () =>
            {
                LogMenuFlow("ShowGrappleDamageModeMenu:CANCEL", actor);
                ShowActionChoices();
            });
    }

    [ContextMenu("Debug/Test Menu Stability")]
    private void TestMenuStability()
    {
        LogMenuFlow("TestMenuStability:START", ActivePC);

        CombatUI?.ShowSpecialStyleSelectionMenu(
            menuName: "DebugTestMenu",
            optionLabels: new List<string> { "Option 1", "Option 2" },
            optionEnabledStates: new List<bool> { true, true },
            onSelect: index => Debug.Log($"[GameManager][MenuFlow] TestMenuStability:SELECTED index={index}"),
            onCancel: () => Debug.Log("[GameManager][MenuFlow] TestMenuStability:CANCELLED"));

        StartCoroutine(CheckMenuAfterDelay());
    }

    private IEnumerator CheckMenuAfterDelay()
    {
        yield return new WaitForSeconds(0.1f);
        LogMenuFlow("TestMenuStability:CHECK", ActivePC, $"t=0.1s, visible={CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen()}");

        yield return new WaitForSeconds(0.5f);
        LogMenuFlow("TestMenuStability:CHECK", ActivePC, $"t=0.6s, visible={CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen()}");

        yield return new WaitForSeconds(1.0f);
        LogMenuFlow("TestMenuStability:CHECK", ActivePC, $"t=1.6s, visible={CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen()}");
    }

    private bool TryConsumeIterativeGrappleAttack(CharacterController actor, GrappleActionType actionType, out int attackBonusUsed, out int attacksRemaining,
        int naturalAttackIndex = -1, bool naturalAttackIsHasteExtra = false, AttackIntent intent = null)
    {
        attackBonusUsed = 0;
        attacksRemaining = 0;

        if (actor == null || actor.Stats == null)
            return false;

        if (!TryConsumeGrappleAttackAction(actor, out attackBonusUsed, out attacksRemaining, out string reason, actionType, naturalAttackIndex, naturalAttackIsHasteExtra, intent))
        {
            string fallback = string.IsNullOrWhiteSpace(reason)
                ? "no grapple attacks remain in the shared pool"
                : reason;
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} cannot use {actionType}: {fallback}"));
            Debug.LogWarning($"[GameManager][Grapple] Shared-pool consume failed for {actor.Stats.CharacterName} action={actionType} reason={fallback}");
            return false;
        }

        Debug.Log($"[GameManager][Grapple] Shared-pool consume success actor={actor.Stats.CharacterName} action={actionType} usedBAB={CharacterStats.FormatMod(attackBonusUsed)} remaining={attacksRemaining}");
        return true;
    }

    /// <summary>
    /// The creature whose grapple <paramref name="escaper"/> tries to escape (asked whether it opposes, D10), or null: the
    /// pinner for a pinned escaper, else its one grappling opponent. With several opponents (others joined, PHB p.157) there
    /// is no single creature to ask, so null: the escape is rolled against each of them (CharacterController.EscapeOpponents;
    /// combat basics step 20, CMB-325).
    /// </summary>
    private static CharacterController GetGrappleEscapeOpponent(CharacterController escaper)
    {
        if (escaper == null || escaper.Stats == null)
            return null;
        if (!escaper.TryGetGrappleState(out CharacterController opponent, out _, out bool pinned, out _))
            return null;
        if (pinned)
        {
            CharacterController pinner = escaper.GetPinnedBy();
            if (pinner != null && pinner.Stats != null && !pinner.Stats.IsDead)
                return pinner;
        }
        else if (escaper.GetDirectGrappleOpponents().Count > 1)
        {
            return null;
        }
        return opponent != null && opponent.Stats != null && !opponent.Stats.IsDead ? opponent : null;
    }

    private string BuildGrappleEscapeOppositionPromptMessage(CharacterController escaper, CharacterController grappler)
    {
        string escaperName = escaper != null && escaper.Stats != null ? escaper.Stats.CharacterName : "Escaper";
        string grapplerName = grappler != null && grappler.Stats != null ? grappler.Stats.CharacterName : "Grappler";
        int escaperGrappleMod = escaper != null ? escaper.GetGrappleModifier() : 0;
        int escaperEscapeArtistMod = escaper != null && escaper.Stats != null ? escaper.Stats.GetSkillBonus("Escape Artist") : 0;
        int grapplerGrappleMod = grappler != null ? grappler.GetGrappleModifier() : 0;

        return $"{escaperName} is attempting to escape your grapple!\n\n"
            + "Choose whether to oppose the escape or let them go.\n\n"
            + $"{escaperName} grapple mod: {CharacterStats.FormatMod(escaperGrappleMod)}\n"
            + $"{escaperName} Escape Artist: {CharacterStats.FormatMod(escaperEscapeArtistMod)}\n"
            + $"{grapplerName} grapple mod: {CharacterStats.FormatMod(grapplerGrappleMod)}";
    }

    private SpecialAttackResult BuildAllowedGrappleEscapeResult(CharacterController escaper, CharacterController grappler, bool pinOnly = false)
    {
        string escaperName = escaper != null && escaper.Stats != null ? escaper.Stats.CharacterName : "Escaper";
        string grapplerName = grappler != null && grappler.Stats != null ? grappler.Stats.CharacterName : "Grappler";

        return new SpecialAttackResult
        {
            ManeuverName = "Grapple Escape (Allowed)",
            Success = true,
            Log = string.Join("\n\n", new[]
            {
                $"{escaperName} attempts to escape from grapple",
                $"{grapplerName} chooses not to oppose the escape.",
                pinOnly
                    ? $"{escaperName} escapes the pin without an opposed check, but the grapple continues."
                    : $"{escaperName} escapes from grapple without an opposed check."
            })
        };
    }

    /// <summary>
    /// An opposed grapple check to escape (PHB p.156), for PCs and NPCs alike: the grappler may choose not to oppose it, which
    /// counts as losing (D10, batch 12 step 19). Its decider answers (IManeuverDecider.ChooseOpposeEscape): the UI through the
    /// "Oppose Escape / Allow Escape" prompt for a controllable grappler, the AI always opposes (AIProfile.ShouldOpposeGrappleEscape).
    /// Opposed: the shared resolver rolls the check (a pinned Improved Grab grabber's won escape from the pin also deals its
    /// hold damage, MM p.310, CMB-148). Allowed: a pinned escaper escapes only the pin, the grapple goes on (PHB p.156-157), and
    /// no grapple check was won, so no hold damage. <paramref name="onResolved"/> gets the result, at once or after the prompt.
    /// Returns false (nothing done) when the escaper grapples nobody; the caller then resolves the check itself.
    /// <paramref name="escapeAction"/> is the escape made: the opposed grapple check, or the Escape Artist check that replaces it
    /// (a standard action, opposed by the grappler's grapple check, PHB p.73, p.156), which the grappler may equally let go.
    /// </summary>
    private bool ResolveGrappleEscapeThroughOpposition(
        CharacterController escaper,
        int? iterativeAttackBonusOverride,
        Action<SpecialAttackResult> onResolved,
        AttackDamageMode? holdDamageMode = null,
        GrappleActionType escapeAction = GrappleActionType.OpposedGrappleEscape)
    {
        CharacterController grappler = GetGrappleEscapeOpponent(escaper);
        if (grappler == null)
            return false;

        ManeuverDeciders.For(grappler).ChooseOpposeEscape(this, grappler, escaper, oppose =>
        {
            if (oppose)
            {
                SpecialAttackResult opposedResult = escaper.ResolveGrappleAction(
                    escapeAction,
                    holdDamageMode,
                    null,
                    iterativeAttackBonusOverride);
                onResolved?.Invoke(opposedResult);
                return;
            }

            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{grappler.Stats.CharacterName} allows {escaper.Stats.CharacterName} to escape."));
            bool pinOnly = escaper.EscapePinKeepingGrapple();
            if (!pinOnly)
                escaper.ReleaseGrappleState("escape allowed by grappler");
            onResolved?.Invoke(BuildAllowedGrappleEscapeResult(escaper, grappler, pinOnly));
        });
        return true;
    }

    /// <summary>
    /// The UI decider's escape-opposition prompt (D10): "Oppose Escape" or "Allow Escape" for a controllable grappler.
    /// False without a UI (the AI answers: oppose).
    /// </summary>
    internal bool PromptGrappleEscapeOpposition(CharacterController grappler, CharacterController escaper, Action<bool> answer)
    {
        if (CombatUI == null || grappler == null || escaper == null || grappler.Stats == null || escaper.Stats == null)
            return false;

        string escaperName = escaper.Stats.CharacterName;
        string grapplerName = grappler.Stats.CharacterName;
        CombatUI.ShowCombatLog(CombatLogHelper.Warning("", $"{escaperName} attempts to escape {grapplerName}'s grapple!"));
        CombatUI.ShowCombatLog(CombatLogHelper.Warning("", $"Waiting for {grapplerName}'s decision..."));

        _escapeOppositionPromptGrappler = grappler;
        _escapeOppositionPromptAnswer = answer;
        CombatUI.ShowConfirmationDialog(
            title: "Escape Attempt",
            message: BuildGrappleEscapeOppositionPromptMessage(escaper, grappler),
            confirmLabel: "Oppose Escape",
            cancelLabel: "Allow Escape",
            onConfirm: () => AnswerGrappleEscapeOppositionPrompt(true),
            onCancel: () => AnswerGrappleEscapeOppositionPrompt(false));
        return true;
    }

    private CharacterController _escapeOppositionPromptGrappler;
    private Action<bool> _escapeOppositionPromptAnswer;

    /// <summary>True while a controllable grappler's escape-opposition prompt waits for its answer (D10).</summary>
    public bool IsAwaitingEscapeOppositionChoice => _escapeOppositionPromptAnswer != null;

    /// <summary>Drops an unanswered escape-opposition prompt without resolving it (a combat reset or a halted fight).</summary>
    private void ClearGrappleEscapeOppositionPrompt()
    {
        bool wasOpen = _escapeOppositionPromptAnswer != null;
        _escapeOppositionPromptAnswer = null;
        _escapeOppositionPromptGrappler = null;
        if (wasOpen)
            CombatUI?.HideConfirmationDialog();
    }

    /// <summary>The prompt's answer: true = Oppose Escape, false = Allow Escape.</summary>
    private void AnswerGrappleEscapeOppositionPrompt(bool oppose)
    {
        Action<bool> answer = _escapeOppositionPromptAnswer;
        CharacterController grappler = _escapeOppositionPromptGrappler;
        _escapeOppositionPromptAnswer = null;
        _escapeOppositionPromptGrappler = null;
        if (answer == null)
            return;
        if (oppose && grappler != null && grappler.Stats != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{grappler.Stats.CharacterName} opposes the escape attempt!"));
        answer(oppose);
    }

    private void FinalizeGrappleActionResolution(
        CharacterController actor,
        GrappleActionType actionType,
        SpecialAttackResult result,
        bool isFreeAction,
        bool usesIterativeAttack,
        int attackBonusUsed,
        int attacksRemaining,
        CharacterController formerOpponent = null)
    {
        if (actor == null || actor.Stats == null || result == null)
        {
            ShowActionChoices();
            return;
        }

        string actionCostLabel = isFreeAction
            ? " [Free Action]"
            : (usesIterativeAttack
                ? $" [Attack BAB {CharacterStats.FormatMod(attackBonusUsed)} | {attacksRemaining} left]"
                : (actionType == GrappleActionType.Rake ? " [Full Attack]"
                    : actionType == GrappleActionType.RetrieveSpellComponent ? " [Full-Round Action]" : " [Standard Action]"));
        string grappleHeader = $"⚔ GRAPPLE [{actionType}]{actionCostLabel}";
        if (!string.IsNullOrEmpty(result.Log) && result.Log.Contains("\n"))
        {
            CombatUI?.ShowCombatLog(grappleHeader);
            CombatUI?.ShowCombatLog(result.Log);
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{grappleHeader}: {result.Log}"));
        }

        // A pin's blood drain follows the pin's log (MM p.251, p.253; the AI grapple turn does the same; CRE-031). A drain
        // that kills (Constitution 0) ends a summon and may end the battle, as the AI grapple turn's kill does.
        CharacterController drained = result.BloodDrainVictim;
        if (BloodDrainRules.ResolvePending(actor, result, this) && result.TargetKilled)
        {
            HandleSummonDeathCleanup(drained);
            if (EvaluateCombatEnd("PCGrapple.BloodDrain"))
                return;
        }

        UpdateAllStatsUI();

        // A won Move check (PHB p.156): the grapple moves where the mover's decider says (CMB-103).
        if (actionType == GrappleActionType.MoveHalfSpeed && result.Success)
        {
            StartGrappleMoveChoice(actor, uiFlow: true);
            return;
        }

        // The PC grapple menu's flow: the actor's own decider (no source), as StartGrappleMoveChoice(uiFlow: true).
        if (TryOfferFreeAdjacentMovementAfterGrappleEnds(actor, actionType, result, formerOpponent, null, out IEnumerator autoMove))
            return;

        float delay = isFreeAction ? 0.35f : (usesIterativeAttack ? 0.45f : 0.8f);
        LogMenuFlow("ExecuteGrappleAction:SCHEDULE_AFTER_ATTACK_DELAY", actor, $"actionType={actionType}, delay={delay:0.00}");
        StartCoroutine(autoMove != null ? RunGrappleAutoMoveThenAfterAttackDelay(autoMove, actor, delay) : AfterAttackDelay(actor, delay));
    }

    private IEnumerator RunGrappleAutoMoveThenAfterAttackDelay(IEnumerator autoMove, CharacterController actor, float delay)
    {
        yield return StartCoroutine(autoMove);
        if (CurrentPhase == TurnPhase.CombatOver)
            yield break;

        // An AoO on the escape move dropped the PC: its turn ends (CMB-152), as after a dropped PC's ordinary move.
        if (ThreatSystem.IsMoverIncapacitated(actor) && IsCurrentTurnOf(actor) && actor.IsControllable)
        {
            EndActivePCTurn();
            yield break;
        }

        yield return StartCoroutine(AfterAttackDelay(actor, delay));
    }

    private void ExecuteGrappleAction(
        CharacterController actor,
        GrappleActionType actionType,
        AttackDamageMode? grappleDamageModeOverride = null,
        EquipSlot? opponentWeaponHandSlotOverride = null,
        int naturalAttackIndex = -1,
        bool naturalAttackIsHasteExtra = false)
    {
        LogMenuFlow("ExecuteGrappleAction:ENTER", actor, $"actionType={actionType}, damageMode={grappleDamageModeOverride}, handOverride={opponentWeaponHandSlotOverride}, natural={naturalAttackIndex}{(naturalAttackIsHasteExtra ? " (Haste)" : "")}");

        if (actor == null || actor.Stats == null)
        {
            LogMenuFlow("ExecuteGrappleAction:NULL_ACTOR", actor, $"actionType={actionType}");
            ShowActionChoices();
            return;
        }

        // Retrieve a Spell Component has its own executor: a full-round action and the spell it names (CMB-033). The PC gets
        // the button's spell pick (a menu for two or more spells; step 21 review).
        if (actionType == GrappleActionType.RetrieveSpellComponent)
        {
            if (actor == ActivePC)
                OnGrappleRetrieveComponentButtonPressed();
            else
                ExecuteGrappleRetrieveComponent(actor, null);
            return;
        }

        if (!CanUseGrappleAction(actor, actionType))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", DescribeBlockedGrappleAction(actor, actionType)));
            ShowActionChoices();
            return;
        }

        if (actor.IsGrappleActionBlockedWhilePinning(actionType, out string blockedReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{blockedReason}"));
            ShowActionChoices();
            return;
        }

        EndGrappleContextMenuDisplayLock();

        bool isFreeAction = CharacterController.IsFreeGrappleAction(actionType);
        bool usesIterativeAttack = CharacterController.IsIterativeGrappleAttackAction(actionType);
        int attackBonusUsed = 0;
        int attacksRemaining = 0;
        // The rake pays its own cost: it makes the turn a full attack (MM p.314, CMB-144; CharacterController.ResolveGrappleRake).
        bool isRake = actionType == GrappleActionType.Rake;
        CharacterController formerOpponent = GetGrappleOpponentOrHolder(actor);

        if (isRake)
        {
            if (!actor.CanRakeInGrapple(out string rakeReason))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", rakeReason));
                ShowActionChoices();
                return;
            }
        }
        else if (usesIterativeAttack)
        {
            // No intent: a grappler cannot attack with two weapons (PHB p.156), so no grapple action takes the two-weapon
            // main-hand penalty, for the PC menu as for the NPC grapple turn (no UiManeuverIntent here).
            if (!TryConsumeIterativeGrappleAttack(actor, actionType, out attackBonusUsed, out attacksRemaining, naturalAttackIndex, naturalAttackIsHasteExtra))
            {
                ShowActionChoices();
                return;
            }
        }
        else if (!isFreeAction && !actor.CommitStandardAction())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{actor.Stats.CharacterName} cannot use grapple action: standard action already spent."));
            ShowActionChoices();
            return;
        }

        CurrentSubPhase = PlayerSubPhase.Animating;

        if ((actionType == GrappleActionType.OpposedGrappleEscape || actionType == GrappleActionType.EscapeArtist)
            && ResolveGrappleEscapeThroughOpposition(
                actor,
                usesIterativeAttack ? attackBonusUsed : (int?)null,
                onResolved: result => FinalizeGrappleActionResolution(actor, actionType, result, isFreeAction, usesIterativeAttack, attackBonusUsed, attacksRemaining, formerOpponent),
                grappleDamageModeOverride,
                actionType))
        {
            return;
        }

        SpecialAttackResult directResult = actor.ResolveGrappleAction(
            actionType,
            grappleDamageModeOverride,
            opponentWeaponHandSlotOverride,
            usesIterativeAttack ? attackBonusUsed : (int?)null,
            naturalAttackIndex,
            naturalAttackIsHasteExtra);

        FinalizeGrappleActionResolution(actor, actionType, directResult, isFreeAction, usesIterativeAttack, attackBonusUsed, attacksRemaining, formerOpponent);
    }

    /// <summary>
    /// AI side of the Improved Grab hold with one body part (MM p.310; CMB-163): at the start of its turn a holder makes
    /// its Damage grapple check against the creature it holds, in place of its first attack, from the round after the
    /// grab, when the check at -20 still keeps even odds (its grapple modifier, the -20 included, at least the held
    /// creature's). Same path as the PC's Grapple: Damage button: the iterative step (TryConsumeIterativeGrappleAttack)
    /// and the shared resolver (CharacterController.ResolveGrappleAction). The rest of its turn goes on as usual.
    /// </summary>
    public IEnumerator AI_ImprovedGrabHoldDamageCheck(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || !npc.TryGetImprovedGrabHold(out CharacterController held, out _))
            yield break;

        if (!npc.IsGrappleActionAvailableToImprovedGrabHolder(GrappleActionType.DamageOpponent, out _)
            || !CanUseGrappleAttackOption(npc, GrappleActionType.DamageOpponent)
            || npc.GetGrappleModifier() < TargetNumbers.GrappleModifierOf(npc, held))
            yield break;

        if (!TryConsumeIterativeGrappleAttack(npc, GrappleActionType.DamageOpponent, out int attackBonusUsed, out int remainingAttacks))
            yield break;

        SpecialAttackResult result = npc.ResolveGrappleAction(GrappleActionType.DamageOpponent, AttackDamageMode.Lethal, null, attackBonusUsed);
        string header = $"☠ {npc.Stats.CharacterName} chooses grapple action [{GrappleActionType.DamageOpponent}] [BAB {CharacterStats.FormatMod(attackBonusUsed)} | {remainingAttacks} left] against {held.Stats.CharacterName} (Improved Grab hold)";
        if (result != null && !string.IsNullOrEmpty(result.Log) && result.Log.Contains("\n"))
        {
            CombatUI?.ShowCombatLog(header);
            CombatUI?.ShowCombatLog(result.Log);
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{header}: {result?.Log}"));
        }
        UpdateAllStatsUI();

        if (result != null && result.TargetKilled)
            HandleSummonDeathCleanup(held);

        if (EvaluateCombatEnd("NPCImprovedGrabHold.Damage"))
            yield break;

        yield return CombatPacing.Wait(0.45f);
    }

    /// <summary>
    /// A grappling creature that must flee (frightened, panicked or turned; PC or NPC) escapes the grapple as its flight:
    /// it releases a pin it holds (a free action that ends the grapple, PHB p.157, CMB-089), else makes the opposed
    /// grapple check or the Escape Artist check (PHB p.156). The shared AI grapple turn limited to those choices
    /// (batch 12 step 7; FrightenedBehaviorController.Flee).
    /// </summary>
    public IEnumerator RunGrappleEscapeForFlight(CharacterController actor)
    {
        yield return StartCoroutine(AI_GrappleRestrictedTurn(actor, escapeOnly: true));
    }

    /// <summary>
    /// One grapple action of the AI grapple turn with the action given (the scenario harness's scripted grapple steps, an
    /// AI-path executor like TryNPCSpecialAttackByTypeForAI): the same costs, resolver, escape opposition (D10), escape
    /// square and grapple move (CMB-103) as the AI's own choice. Refused (logged) when the action is not legal now.
    /// </summary>
    public IEnumerator RunGrappleActionForAI(CharacterController npc, GrappleActionType action)
    {
        yield return StartCoroutine(AI_GrappleRestrictedTurn(npc, escapeOnly: false, forcedAction: action));
    }

    private IEnumerator AI_GrappleRestrictedTurn(CharacterController npc, bool escapeOnly = false, GrappleActionType? forcedAction = null)
    {
        if (npc == null || npc.Stats == null)
            yield break;

        const int maxAttemptsPerTurn = 8;
        int attempts = 0;

        while (attempts < maxAttemptsPerTurn)
        {
            attempts++;

            // A fleeing creature stops once it is free (its escape won).
            if (escapeOnly && !npc.IsGrappling())
                yield break;

            if (!npc.TryGetGrappleState(out CharacterController opponent, out _, out bool actorPinned, out bool opponentPinned) || opponent == null || opponent.Stats == null)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{npc.Stats.CharacterName} is in an invalid grapple state and cannot pick a grapple action."));
                yield return CombatPacing.Wait(0.35f);
                yield break;
            }

            GrappleActionType? chosenAction;
            if (forcedAction.HasValue)
            {
                chosenAction = BuildNPCLegalGrappleActions(npc, opponent, actorPinned, opponentPinned).Contains(forcedAction.Value)
                    ? forcedAction
                    : null;
                if (!chosenAction.HasValue)
                {
                    Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} cannot take the grapple action {forcedAction.Value} now.");
                    yield break;
                }
            }
            else
            {
                chosenAction = escapeOnly
                    ? ChooseNPCGrappleEscapeForFlight(npc, opponent, actorPinned, opponentPinned)
                    : ChooseNPCGrappleAction(npc, opponent, actorPinned, opponentPinned);
            }
            if (chosenAction == null)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{npc.Stats.CharacterName} has no legal grapple actions available."));
                yield return CombatPacing.Wait(0.35f);
                yield break;
            }

            bool isFreeAction = CharacterController.IsFreeGrappleAction(chosenAction.Value);
            bool usesIterativeAttack = CharacterController.IsIterativeGrappleAttackAction(chosenAction.Value);
            // The rake pays its own cost (it makes the turn a full attack) and the turn goes on (MM p.314, CMB-144).
            bool isRake = chosenAction.Value == GrappleActionType.Rake;
            int? iterativeAttackBonusOverride = null;
            int remainingAttacks = 0;

            // A grapple attack with a natural weapon is one natural attack, the AI's pick (PHB p.156, CMB-127).
            CharacterController.GrappleNaturalAttackOption naturalPick = CharacterController.GrappleNaturalAttackOption.None;
            if (chosenAction.Value == GrappleActionType.AttackUnarmed && npc.UsesNaturalAttacksForGrappleAttack())
            {
                naturalPick = ChooseGrappleNaturalAttackForAI(npc, opponent);
                if (naturalPick.NaturalAttackIndex < 0)
                {
                    // BuildNPCLegalGrappleActions offers the grapple natural attack only while one is left; never an unarmed strike instead.
                    Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} has no natural attack left for a grapple attack; ending its grapple actions.");
                    break;
                }
            }

            if (isRake)
            {
                // CanRakeInGrapple was checked by BuildNPCLegalGrappleActions; the resolver checks it again and pays.
            }
            else if (usesIterativeAttack)
            {
                if (!TryConsumeIterativeGrappleAttack(npc, chosenAction.Value, out int attackBonusUsed, out remainingAttacks,
                        naturalPick.NaturalAttackIndex, naturalPick.IsHasteExtraAttack))
                    break;

                iterativeAttackBonusOverride = attackBonusUsed;
            }
            else if (!isFreeAction && !npc.CommitStandardAction())
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{npc.Stats.CharacterName} cannot use grapple action: standard action already spent."));
                break;
            }

            SpecialAttackResult result = null;
            AttackDamageMode? grappleDamageModeOverride = ShouldForceLethalGrappleDamageForNPC(npc, chosenAction.Value)
                ? AttackDamageMode.Lethal
                : null;
            // An escape, by grapple check or Escape Artist: the grappler may let it go (D10; a controllable grappler's prompt is
            // waited on).
            bool throughOpposition = (chosenAction.Value == GrappleActionType.OpposedGrappleEscape || chosenAction.Value == GrappleActionType.EscapeArtist)
                && ResolveGrappleEscapeThroughOpposition(npc, iterativeAttackBonusOverride, resolved => result = resolved, grappleDamageModeOverride,
                    chosenAction.Value);

            if (!throughOpposition)
            {
                result = npc.ResolveGrappleAction(chosenAction.Value, grappleDamageModeOverride, null, iterativeAttackBonusOverride,
                    naturalPick.NaturalAttackIndex, naturalPick.IsHasteExtraAttack);
            }
            else if (result == null)
            {
                yield return new WaitUntil(() => result != null);
            }

            string iterativeLabel = usesIterativeAttack
                ? $" [BAB {CharacterStats.FormatMod(iterativeAttackBonusOverride ?? 0)} | {remainingAttacks} left]"
                : string.Empty;
            string npcGrappleHeader = $"☠ {npc.Stats.CharacterName} chooses grapple action [{chosenAction.Value}]{iterativeLabel} against {opponent.Stats.CharacterName}";
            if (!string.IsNullOrEmpty(result.Log) && result.Log.Contains("\n"))
            {
                CombatUI?.ShowCombatLog(npcGrappleHeader);
                CombatUI?.ShowCombatLog(result.Log);
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{npcGrappleHeader}: {result.Log}"));
            }
            // A pin's blood drain follows the pin's log; a drain that kills sets TargetKilled (MM p.251, p.253; the PC
            // grapple flow does the same; CRE-031).
            BloodDrainRules.ResolvePending(npc, result, this);
            UpdateAllStatsUI();

            // A won Move check takes the grapple where the AI decider says (PHB p.156; CMB-103), provoking from third parties
            // only (CMB-152).
            if (chosenAction.Value == GrappleActionType.MoveHalfSpeed && result != null && result.Success)
            {
                IEnumerator grappleMove = StartGrappleMoveChoice(npc, uiFlow: false);
                if (grappleMove != null)
                    yield return StartCoroutine(grappleMove);
                if (CurrentPhase == TurnPhase.CombatOver || ThreatSystem.IsMoverIncapacitated(npc))
                    yield break;
            }

            // The escape move resolves its AoOs (third parties only, CMB-152) before the turn goes on. The square is the AI
            // decider's: this turn is AI-decided for every creature on it, a forced PC turn's flight included (batch 13 C7,
            // CMB-308), so no selection opens.
            if (!TryOfferFreeAdjacentMovementAfterGrappleEnds(npc, chosenAction.Value, result, opponent, ActorSource.AI, out IEnumerator escapeMove) && escapeMove != null)
            {
                yield return StartCoroutine(escapeMove);
                if (CurrentPhase == TurnPhase.CombatOver || ThreatSystem.IsMoverIncapacitated(npc))
                    yield break;
            }

            if (result != null && result.TargetKilled)
                HandleSummonDeathCleanup(opponent);

            // Victory or defeat when the grapple dropped the last creature of a side (CORE-011).
            if (EvaluateCombatEnd("NPCGrapple.Action"))
                yield break;

            if (result != null && result.TargetKilled)
                break;

            float pause = isFreeAction ? 0.35f : (usesIterativeAttack || isRake ? 0.45f : 0.8f);
            yield return CombatPacing.Wait(pause);

            // A given action (RunGrappleActionForAI) is one action.
            if (forcedAction.HasValue)
                break;

            // After a rake the grapple actions of the full attack follow (MM p.314, CMB-144).
            if (isRake)
            {
                if (!npc.ProgressiveAttackPool.RakeUsedThisTurn)
                    break;
                continue;
            }

            // Non-iterative grapple actions end AI grapple sequence for the turn.
            if (!usesIterativeAttack)
                break;

            if (remainingAttacks <= 0)
                break;

            if (UnityEngine.Random.value < 0.2f)
                break;
        }
    }

    /// <summary>The escape choice of a fleeing grappler (<see cref="RunGrappleEscapeForFlight"/>), or null when none is legal.</summary>
    private GrappleActionType? ChooseNPCGrappleEscapeForFlight(CharacterController npc, CharacterController opponent, bool actorPinned, bool opponentPinned)
    {
        List<GrappleActionType> legalActions = BuildNPCLegalGrappleActions(npc, opponent, actorPinned, opponentPinned);
        if (legalActions.Contains(GrappleActionType.ReleasePinnedOpponent) && npc.IsPinningOpponent())
            return GrappleActionType.ReleasePinnedOpponent;
        if (legalActions.Contains(GrappleActionType.OpposedGrappleEscape))
            return GrappleActionType.OpposedGrappleEscape;
        if (legalActions.Contains(GrappleActionType.EscapeArtist))
            return GrappleActionType.EscapeArtist;
        return null;
    }

    private GrappleActionType? ChooseNPCGrappleAction(CharacterController npc, CharacterController opponent, bool actorPinned, bool opponentPinned)
    {
        List<GrappleActionType> legalActions = BuildNPCLegalGrappleActions(npc, opponent, actorPinned, opponentPinned);
        if (legalActions.Count == 0)
            return null;

        if (TryChoosePredatoryAnimalGrappleAction(npc, legalActions, actorPinned, opponentPinned, out GrappleActionType animalAction))
            return animalAction;

        if (actorPinned)
        {
            if (legalActions.Contains(GrappleActionType.OpposedGrappleEscape))
                return GrappleActionType.OpposedGrappleEscape;
            if (legalActions.Contains(GrappleActionType.EscapeArtist))
                return GrappleActionType.EscapeArtist;
        }

        // PHB p.156 (CMB-120): a pin lasts 1 round. On its renewal turn an AI pinner pins again first when that
        // pays (ShouldNPCRenewDuePin); otherwise it takes the pinning choices below, which let the pin lapse.
        if (npc.IsPinRenewalDue() && legalActions.Contains(GrappleActionType.PinOpponent) && ShouldNPCRenewDuePin(npc, opponent))
            return GrappleActionType.PinOpponent;

        // The rake's extra claws come with the full attack and cost no grapple action (MM p.314, CMB-144): take them first.
        if (!actorPinned && legalActions.Contains(GrappleActionType.Rake))
            return GrappleActionType.Rake;

        bool isPinning = npc.IsPinningOpponent();
        if (isPinning)
        {
            CharacterController pinnedTarget = npc.GetPinnedOpponent();

            if (pinnedTarget != null && pinnedTarget.Stats != null && TargetNumbers.CurrentHitPoints(npc, pinnedTarget) > 0 && legalActions.Contains(GrappleActionType.DamageOpponent))
                return GrappleActionType.DamageOpponent;

            if (legalActions.Contains(GrappleActionType.UseOpponentWeapon))
                return GrappleActionType.UseOpponentWeapon;

            if (legalActions.Contains(GrappleActionType.DisarmSmallObject) && UnityEngine.Random.value < 0.5f)
                return GrappleActionType.DisarmSmallObject;

            if (legalActions.Contains(GrappleActionType.MoveHalfSpeed) && UnityEngine.Random.value < 0.2f)
                return GrappleActionType.MoveHalfSpeed;

            // Releasing ends the grapple (PHB p.157), so only release before any attack of the turn is spent:
            // AIService then continues with a normal turn and no iterative attacks are lost (CMB-089).
            bool noAttackSpentThisTurn = npc.Actions != null && npc.Actions.HasStandardAction;
            if (noAttackSpentThisTurn && legalActions.Contains(GrappleActionType.ReleasePinnedOpponent) && UnityEngine.Random.value < 0.05f)
                return GrappleActionType.ReleasePinnedOpponent;

            if (legalActions.Contains(GrappleActionType.DamageOpponent))
                return GrappleActionType.DamageOpponent;
        }
        else
        {
            if (!opponentPinned && legalActions.Contains(GrappleActionType.PinOpponent) && npc.Stats.STRMod >= 3 && UnityEngine.Random.value < 0.35f)
                return GrappleActionType.PinOpponent;

            if (legalActions.Contains(GrappleActionType.AttackWithLightWeapon) && UnityEngine.Random.value < 0.45f)
                return GrappleActionType.AttackWithLightWeapon;

            if (legalActions.Contains(GrappleActionType.UseOpponentWeapon) && UnityEngine.Random.value < 0.30f)
                return GrappleActionType.UseOpponentWeapon;

            if (legalActions.Contains(GrappleActionType.AttackUnarmed) && UnityEngine.Random.value < 0.20f)
                return GrappleActionType.AttackUnarmed;

            if (legalActions.Contains(GrappleActionType.DamageOpponent))
                return GrappleActionType.DamageOpponent;
        }

        return legalActions[UnityEngine.Random.Range(0, legalActions.Count)];
    }

    /// <summary>
    /// AI evaluation for a due pin (PHB p.156, CMB-120). Pinning again costs an attack and deals no damage, so the AI
    /// renews only when it keeps a grapple attack for damage this turn, or when holding the target helps its side:
    /// another able ally of the pinner is in the fight and the target is a spellcaster (a pinned creature cannot cast)
    /// or that ally is adjacent to the target (pinned: -4 AC against it and no Dex bonus). Otherwise a one-attack
    /// pinner in a lone fight would renew every round and deal no damage while the pinned creature could only try to
    /// escape (a pinned creature's turn offers only the escape options, PHB p.156, decision D4).
    /// </summary>
    private bool ShouldNPCRenewDuePin(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null || target.Stats == null)
            return false;

        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        if (GetRemainingGrappleAttackActions(npc) >= 2)
            return true;

        bool hasAbleAlly = false;
        bool allyAdjacentToTarget = false;
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController other = all[i];
            if (other == null || other == npc || other == target || other.Stats == null || other.IsDead)
                continue;
            if (!TeamUtility.IsAlly(npc, other) || !other.CanTakeTurnActions() || !other.CanTakeActions())
                continue;

            hasAbleAlly = true;
            if (KnownPlace.DistanceBetween(npc, other, target, chebyshev: true) <= 1)
                allyAdjacentToTarget = true;
        }

        return hasAbleAlly && (DND35.AI.Valuation.TargetNumbers.Spellcaster(npc, target) || allyAdjacentToTarget);
    }

    private static bool IsPredatoryAnimalGrapplerProfile(CharacterController npc, out AnimalAIProfile animalProfile)
    {
        animalProfile = npc != null ? npc.aiProfile as AnimalAIProfile : null;
        return animalProfile != null && animalProfile.ShouldPrioritizeLethalNaturalGrappleAttacks(npc);
    }

    private bool ShouldForceLethalGrappleDamageForNPC(CharacterController npc, GrappleActionType actionType)
    {
        if (actionType != GrappleActionType.DamageOpponent)
            return false;

        return IsPredatoryAnimalGrapplerProfile(npc, out _);
    }

    private bool TryChoosePredatoryAnimalGrappleAction(
        CharacterController npc,
        List<GrappleActionType> legalActions,
        bool actorPinned,
        bool opponentPinned,
        out GrappleActionType chosenAction)
    {
        chosenAction = default;

        if (npc == null || npc.Stats == null)
            return false;

        if (!(npc.aiProfile is AnimalAIProfile animalProfile))
            return false;

        if (animalProfile.ShouldAttemptEmergencyGrappleEscape(npc))
        {
            // A pinner gets out for free by releasing its pin, which ends the grapple (PHB p.157, CMB-089),
            // instead of spending an attack on an escape check against its own pinned victim (CMB-120).
            if (npc.IsPinningOpponent() && legalActions.Contains(GrappleActionType.ReleasePinnedOpponent))
            {
                chosenAction = GrappleActionType.ReleasePinnedOpponent;
                return true;
            }

            if (legalActions.Contains(GrappleActionType.OpposedGrappleEscape))
            {
                chosenAction = GrappleActionType.OpposedGrappleEscape;
                return true;
            }

            if (legalActions.Contains(GrappleActionType.EscapeArtist))
            {
                chosenAction = GrappleActionType.EscapeArtist;
                return true;
            }

            return false;
        }

        if (!animalProfile.ShouldPrioritizeLethalNaturalGrappleAttacks(npc))
            return false;

        if (actorPinned)
        {
            if (legalActions.Contains(GrappleActionType.OpposedGrappleEscape))
            {
                chosenAction = GrappleActionType.OpposedGrappleEscape;
                return true;
            }

            if (legalActions.Contains(GrappleActionType.EscapeArtist))
            {
                chosenAction = GrappleActionType.EscapeArtist;
                return true;
            }

            return false;
        }

        // A pinning predator keeps the hold and deals grapple damage (falls through to DamageOpponent below):
        // releasing the pin would end the grapple (PHB p.157, CMB-089). On its renewal turn it pins again
        // first when that pays, as ChooseNPCGrappleAction does (PHB p.156, CMB-120).
        if (npc.IsPinRenewalDue() && legalActions.Contains(GrappleActionType.PinOpponent) && ShouldNPCRenewDuePin(npc, npc.GetPinnedOpponent()))
        {
            chosenAction = GrappleActionType.PinOpponent;
            return true;
        }

        // The rake's claws first: they come with the full attack (MM p.314; turn begun grappling, CMB-144).
        if (legalActions.Contains(GrappleActionType.Rake))
        {
            chosenAction = GrappleActionType.Rake;
            return true;
        }

        // Each grapple attack action is one natural attack, one per step of the BAB ladder (PHB p.156, CMB-127, CMB-146).
        if (!opponentPinned && legalActions.Contains(GrappleActionType.AttackUnarmed))
        {
            Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} attacks with a natural weapon in the grapple: {GetRemainingGrappleAttackActions(npc, GrappleActionType.AttackUnarmed)} grapple attack(s) left.");

            chosenAction = GrappleActionType.AttackUnarmed;
            return true;
        }

        if (legalActions.Contains(GrappleActionType.DamageOpponent))
        {
            chosenAction = GrappleActionType.DamageOpponent;
            return true;
        }

        return false;
    }

    private List<GrappleActionType> BuildNPCLegalGrappleActions(CharacterController npc, CharacterController opponent, bool actorPinned, bool opponentPinned)
    {
        var actions = new List<GrappleActionType>();
        if (npc == null || opponent == null)
            return actions;

        bool hasStandardAction = npc.Actions != null && npc.Actions.HasStandardAction;

        void TryAdd(GrappleActionType actionType)
        {
            if (actionType == GrappleActionType.Rake)
            {
                // The one rake rule (MM p.314, CMB-144): turn begun grappling, a full attack available, once a turn.
                if (!npc.CanRakeInGrapple(out _))
                    return;
            }
            else if (CharacterController.IsIterativeGrappleAttackAction(actionType))
            {
                if (!CanUseGrappleAttackOption(npc, actionType))
                    return;
            }
            else if (!CharacterController.IsFreeGrappleAction(actionType) && !hasStandardAction)
            {
                return;
            }

            if (npc.IsGrappleActionBlockedWhilePinning(actionType, out _)
                || npc.IsGrappleActionBlockedByImprovedGrabHold(actionType, out _))
                return;

            switch (actionType)
            {
                case GrappleActionType.DamageOpponent:
                case GrappleActionType.AttackWithLightWeapon:
                case GrappleActionType.AttackUnarmed:
                case GrappleActionType.PinOpponent:
                case GrappleActionType.MoveHalfSpeed:
                case GrappleActionType.UseOpponentWeapon:
                case GrappleActionType.DisarmSmallObject:
                    if (actorPinned)
                        return;
                    break;

                case GrappleActionType.ReleasePinnedOpponent:
                    if (!npc.IsPinningOpponent() || !opponentPinned)
                        return;
                    break;
            }

            if (actionType == GrappleActionType.UseOpponentWeapon)
            {
                List<DisarmableHeldItemOption> opponentLightWeapons = opponent.GetEquippedLightHandWeaponOptions();
                if (opponentLightWeapons == null || opponentLightWeapons.Count == 0)
                    return;
            }

            if (actionType == GrappleActionType.AttackWithLightWeapon)
            {
                if (!npc.CanAttackWithLightWeaponWhileGrappling(out _, out _))
                    return;
            }

            if (actionType == GrappleActionType.AttackUnarmed)
            {
                if (!npc.CanAttackUnarmedWhileGrappling(out _))
                    return;
            }
            actions.Add(actionType);
        }

        if (actorPinned)
        {
            TryAdd(GrappleActionType.OpposedGrappleEscape);
            TryAdd(GrappleActionType.EscapeArtist);
            return actions;
        }

        if (npc.IsHoldingPinThisRound())
        {
            TryAdd(GrappleActionType.DamageOpponent);
            TryAdd(GrappleActionType.UseOpponentWeapon);
            TryAdd(GrappleActionType.MoveHalfSpeed);
            TryAdd(GrappleActionType.DisarmSmallObject);
            TryAdd(GrappleActionType.ReleasePinnedOpponent);
            return actions;
        }

        TryAdd(GrappleActionType.Rake);
        TryAdd(GrappleActionType.DamageOpponent);
        TryAdd(GrappleActionType.AttackWithLightWeapon);
        TryAdd(GrappleActionType.AttackUnarmed);
        TryAdd(GrappleActionType.PinOpponent);
        TryAdd(GrappleActionType.UseOpponentWeapon);
        TryAdd(GrappleActionType.MoveHalfSpeed);
        TryAdd(GrappleActionType.OpposedGrappleEscape);
        TryAdd(GrappleActionType.EscapeArtist);
        TryAdd(GrappleActionType.ReleasePinnedOpponent);

        return actions;
    }
}
