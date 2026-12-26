using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SupportActions : BaseCombatManeuver
{
}

public partial class GameManager
{
    /// <summary>The charge's +2 on its attack roll (PHB p.154).</summary>
    private const int ChargeAttackBonus = 2;

    public enum AidType
    {
        Defense,
        Offense
    }

    public enum AidAnotherActionType
    {
        GrantBonus,
        WakeSleepingAlly
    }

    [Serializable]
    public class AidBonus
    {
        public CharacterController Aider;
        public CharacterController Beneficiary;
        public CharacterController Target;
        public AidType Type;
        public int Bonus;
        public int RoundGranted;

        public bool IsInvalid()
        {
            return Aider == null
                || Beneficiary == null
                || Target == null
                || Beneficiary.Stats == null
                || Target.Stats == null
                || Beneficiary.Stats.IsDead
                || Target.Stats.IsDead;
        }
    }

    public readonly List<AidBonus> ActiveAidBonuses = new List<AidBonus>();

    // Aid Another multi-step selection state
    private CharacterController _aidAnotherSelectedEnemy;
    private AidType? _aidAnotherSelectedType;
    private AidAnotherActionType? _aidAnotherSelectedActionType;

    // Pending charge state
    private CharacterController _chargeTarget;
    private List<Vector2Int> _pendingChargePath = new List<Vector2Int>();
    private bool _pendingChargeBullRush;

    // Charge distance guardrails (grid squares; 1 square = 5 ft)
    // D&D 3.5e PHB p.154: "You must move at least 10 feet (2 squares)."
    // ChargeBlockedDistanceSquares = 1 means only adjacent creatures (already in melee) are blocked.
    // MinChargeMovementSquares = 2 enforces the 10-ft (2-square) minimum charge movement.
    private const int ChargeBlockedDistanceSquares = 1;
    private const int MinChargeMovementSquares = 2;

    private bool CanAttemptAidAnotherTouch(CharacterController actor, CharacterController enemy)
    {
        if (actor == null || enemy == null || actor.Stats == null || enemy.Stats == null)
            return false;
        if (!TeamUtility.IsEnemy(actor, enemy) || enemy.Stats.IsDead)
            return false;

        ItemData weapon = actor.GetEquippedWeapon();
        return actor.ThreatensWith(enemy, weapon);
    }

    /// <summary>
    /// Get all allies of the given character (excluding dead and self).
    /// </summary>
    private List<CharacterController> GetAllAllies(CharacterController character)
    {
        var allies = new List<CharacterController>();
        if (character == null)
            return allies;

        foreach (CharacterController candidate in GetAllCharacters())
        {
            if (candidate == null || candidate == character || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsAlly(character, candidate))
                continue;

            allies.Add(candidate);
        }

        return allies;
    }

    private List<CharacterController> GetAdjacentSleepingAllies(CharacterController character)
    {
        var sleepingAllies = new List<CharacterController>();
        if (character == null || character.Stats == null)
            return sleepingAllies;

        List<CharacterController> allies = GetAllAllies(character);
        for (int i = 0; i < allies.Count; i++)
        {
            CharacterController ally = allies[i];
            if (ally == null || ally.Stats == null || ally.Stats.IsDead)
                continue;
            if (!IsAdjacent(character, ally))
                continue;
            if (!IsCharacterAsleep(ally))
                continue;

            sleepingAllies.Add(ally);
        }

        return sleepingAllies;
    }

    /// <summary>
    /// Get all enemies of the given character (excluding dead).
    /// </summary>
    private List<CharacterController> GetAllEnemies(CharacterController character)
    {
        var enemies = new List<CharacterController>();
        if (character == null)
            return enemies;

        foreach (CharacterController candidate in GetAllCharacters())
        {
            if (candidate == null || candidate == character || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(character, candidate))
                continue;

            enemies.Add(candidate);
        }

        return enemies;
    }

    /// <summary>
    /// Get all enemies threatened by the initiator with the currently equipped melee weapon (or unarmed), of those it sees under
    /// fair information (PartyView.CanPick): the player's Aid Another menu and lists alone ask this.
    /// </summary>
    private List<CharacterController> GetThreatenedEnemies(CharacterController initiator)
    {
        var threatenedEnemies = new List<CharacterController>();
        if (initiator == null)
            return threatenedEnemies;

        ItemData weapon = initiator.GetEquippedWeapon();
        List<CharacterController> allEnemies = GetAllEnemies(initiator);
        for (int i = 0; i < allEnemies.Count; i++)
        {
            CharacterController enemy = allEnemies[i];
            if (initiator.ThreatensWith(enemy, weapon) && PartyView.CanPick(initiator, enemy))
                threatenedEnemies.Add(enemy);
        }

        string initiatorName = initiator.Stats != null ? initiator.Stats.CharacterName : "Unknown";
        string weaponName = weapon != null ? weapon.Name : "unarmed";
        Debug.Log($"[AidAnother] {initiatorName} threatens {threatenedEnemies.Count} enemies with {weaponName}");
        return threatenedEnemies;
    }

    /// <summary>
    /// Get all allies (excluding initiator) in melee with the selected enemy (either threatens the other, IsEngagedInMelee).
    /// </summary>
    private List<CharacterController> GetAlliesInMeleeRange(CharacterController target, CharacterController excludeInitiator)
    {
        var alliesInRange = new List<CharacterController>();
        if (target == null)
            return alliesInRange;

        List<CharacterController> allAllies = GetAllAllies(excludeInitiator);
        for (int i = 0; i < allAllies.Count; i++)
        {
            CharacterController ally = allAllies[i];
            if (ally == null || ally == excludeInitiator)
                continue;

            // The aid-another entry's own test (GetAidAnotherTargetRefusal): either threatens the other (delegated RAW
            // reading 2026-11-23, PHB p.154).
            if (IsEngagedInMelee(ally, target))
                alliesInRange.Add(ally);
        }

        string targetName = target.Stats != null ? target.Stats.CharacterName : "Unknown";
        Debug.Log($"[AidAnother] {alliesInRange.Count} allies in melee range of {targetName}");
        return alliesInRange;
    }

    /// <summary>
    /// The modifier of the aid-another attack roll against AC 10 (D6, PHB p.154): the aider's melee attack terms from the
    /// shared builder (CharacterController.BuildAttackBonus, CMB-043: BAB, Strength or Weapon Finesse's Dexterity, size, feats
    /// such as Weapon Focus and Power Attack, typed effect bonuses such as Bless, conditions, nonproficiency, fighting
    /// defensively) with its melee weapon, or unarmed when it holds none or only a ranged weapon, and no target terms (the AC
    /// is a flat 10, not a creature's); plus the weapon's enhancement or masterwork bonus, which PerformSingleAttackWithCrit
    /// adds to every weapon attack roll (PHB p.126, DMG p.222). The AI's aid estimate reads the same modifier
    /// (AIService.BuildMeleeTurnOptionContext, batch 14 step 13).
    /// </summary>
    internal static int GetAidAnotherAttackModifier(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return 0;

        ItemData weapon = actor.GetEquippedWeapon();
        if (weapon != null && weapon.WeaponCat != WeaponCategory.Melee)
            weapon = null;
        AttackBonusBreakdown terms = actor.BuildAttackBonus(null, weapon, false, null, false, 0, actor.Stats.BaseAttackBonus,
            CharacterController.IsWeaponTwoHanded(weapon));
        int weaponBonus = weapon != null ? weapon.GetEnhancementAttackBonus() + weapon.MasterworkAttackBonus : 0;
        return terms.Total + weaponBonus;
    }

    private static string GetCombatantName(CharacterController c)
    {
        return c != null && c.Stats != null ? c.Stats.CharacterName : "Unknown";
    }

    private static string GetAidTypeLabel(AidType type)
    {
        return type == AidType.Defense ? "defense" : "offense";
    }

    private string DescribeAidBonus(AidBonus bonus)
    {
        if (bonus == null)
            return "<null>";

        return $"type={bonus.Type}, aider={GetCombatantName(bonus.Aider)}, beneficiary={GetCombatantName(bonus.Beneficiary)}, target={GetCombatantName(bonus.Target)}, amount=+{bonus.Bonus}, roundGranted={bonus.RoundGranted}";
    }

    private void LogAidBonusSnapshot(string context)
    {
        Debug.Log($"[AidBonus][{context}] Active bonuses tracked: {ActiveAidBonuses.Count}");
        for (int i = 0; i < ActiveAidBonuses.Count; i++)
            Debug.Log($"[AidBonus][{context}] Bonus[{i}] {DescribeAidBonus(ActiveAidBonuses[i])}");
    }
    private void PruneInvalidAidBonuses()
    {
        int before = ActiveAidBonuses.Count;
        ActiveAidBonuses.RemoveAll(b => b == null || b.IsInvalid() || b.Bonus <= 0);
        int removed = before - ActiveAidBonuses.Count;
        if (removed > 0)
            Debug.Log($"[AidBonus][Prune] Removed {removed} invalid/expired entries.");
    }

    private void NotifyAidBonusStateChanged(params CharacterController[] affectedCharacters)
    {
        if (affectedCharacters == null || affectedCharacters.Length == 0)
            return;

        CharacterSheetUI sheet = CharacterSheetUI;
        if (sheet == null || !sheet.IsOpen)
            return;

        var uniqueCharacters = new HashSet<CharacterController>();
        for (int i = 0; i < affectedCharacters.Length; i++)
        {
            CharacterController c = affectedCharacters[i];
            if (c != null)
                uniqueCharacters.Add(c);
        }

        if (uniqueCharacters.Count > 0)
            sheet.RefreshIfOpen();
    }

    /// <summary>
    /// Get all active Aid Another bonuses where the given character is the beneficiary.
    /// </summary>
    public List<AidBonus> GetAidBonusesForCharacter(CharacterController character)
    {
        var bonuses = new List<AidBonus>();
        if (character == null)
            return bonuses;

        PruneInvalidAidBonuses();

        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            if (bonus != null && bonus.Beneficiary == character)
                bonuses.Add(bonus);
        }

        Debug.Log($"[AidBonus][Query] {GetCombatantName(character)} has {bonuses.Count} active Aid Another bonuses.");
        return bonuses;
    }

    /// <summary>
    /// Get active offense Aid Another bonuses for attacker against the specific target.
    /// </summary>
    public List<AidBonus> GetAidAnotherAttackBonuses(CharacterController attacker, CharacterController target)
    {
        var bonuses = new List<AidBonus>();
        if (attacker == null || target == null)
            return bonuses;

        PruneInvalidAidBonuses();

        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            if (bonus == null)
                continue;
            if (bonus.Type == AidType.Offense && bonus.Beneficiary == attacker && bonus.Target == target)
                bonuses.Add(bonus);
        }

        return bonuses;
    }

    /// <summary>
    /// Get active defense Aid Another bonuses for defender against a specific attacker.
    /// </summary>
    public List<AidBonus> GetAidAnotherDefenseBonuses(CharacterController defender, CharacterController attacker)
    {
        var bonuses = new List<AidBonus>();
        if (defender == null || attacker == null)
            return bonuses;

        PruneInvalidAidBonuses();

        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            if (bonus == null)
                continue;
            if (bonus.Type == AidType.Defense && bonus.Beneficiary == defender && bonus.Target == attacker)
                bonuses.Add(bonus);
        }

        return bonuses;
    }

    public bool CanUseAidAnother(CharacterController actor, out string reason)
    {
        reason = "Unavailable";
        if (actor == null || actor.Stats == null)
            return false;

        if (!actor.Actions.HasStandardAction)
        {
            reason = "Used";
            return false;
        }

        // D&D 3.5e: Aid Another is a standard action and is allowed while prone.
        // Intentionally no prone block here.
        if (actor.HasCondition(CombatConditionType.Prone))
            Debug.Log($"[AidAnother][Availability] {actor.Stats.CharacterName} is prone but still allowed to attempt Aid Another.");

        if (actor.HasCondition(CombatConditionType.Pinned))
        {
            reason = "Pinned";
            return false;
        }

        // A grappler takes only the grapple actions (PHB p.156), as the shared executors refuse (GetSupportActionGrappleRefusal).
        if (actor.IsGrappling())
        {
            reason = "Grappling";
            return false;
        }

        if (GetAllAllies(actor).Count == 0)
        {
            reason = "No ally";
            return false;
        }

        bool hasBonusAidTarget = GetThreatenedEnemies(actor).Count > 0;
        bool hasWakeTarget = GetAdjacentSleepingAllies(actor).Count > 0;

        if (!hasBonusAidTarget && !hasWakeTarget)
        {
            reason = "No target";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private void AddAidBonus(CharacterController aider, CharacterController beneficiary, CharacterController target, AidType aidType)
    {
        var aidBonus = new AidBonus
        {
            Aider = aider,
            Beneficiary = beneficiary,
            Target = target,
            Type = aidType,
            Bonus = 2,
            RoundGranted = CurrentRound
        };

        ActiveAidBonuses.Add(aidBonus);

        string aiderName = GetCombatantName(aider);
        string beneficiaryName = GetCombatantName(beneficiary);
        string targetName = GetCombatantName(target);
        Debug.Log($"[AidBonus][Grant] {aiderName} grants {aidType} to {beneficiaryName} vs {targetName}");
        LogAidBonusSnapshot("Grant");

        int totalForPair = 0;
        var names = new List<string>();

        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus b = ActiveAidBonuses[i];
            if (b == null || b.Beneficiary != beneficiary || b.Target != target || b.Type != aidType)
                continue;

            totalForPair += b.Bonus;
            if (b.Aider != null && b.Aider.Stats != null)
                names.Add(b.Aider.Stats.CharacterName);
        }

        string sourceList = names.Count > 0 ? string.Join(", ", names) : "unknown";
        string expiryHint = names.Count > 1
            ? "each expires if unused by the start of its aider's next turn"
            : $"expires if unused by the start of {aiderName}'s next turn";
        if (aidType == AidType.Defense)
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"{beneficiaryName} gains {PartyLog.Ac(beneficiary, $"+{totalForPair} ")}AC vs {targetName} (from {sourceList}; {expiryHint})."));
        else
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"{beneficiaryName} gains +{totalForPair} attack vs {targetName} (from {sourceList}; {expiryHint})."));

        NotifyAidBonusStateChanged(beneficiary);
    }

    public int ConsumeAidAnotherAttackBonus(CharacterController attacker, CharacterController defender)
    {
        if (attacker == null || defender == null)
            return 0;

        Debug.Log($"[AidBonus][Attack] Checking offense bonuses for {GetCombatantName(attacker)} attacking {GetCombatantName(defender)}");
        PruneInvalidAidBonuses();
        LogAidBonusSnapshot("Attack-PreConsume");

        int totalBonus = 0;
        var consumed = new List<AidBonus>();
        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            Debug.Log($"[AidBonus][Attack] Inspect Bonus[{i}] {DescribeAidBonus(bonus)}");
            if (bonus.Beneficiary == attacker && bonus.Target == defender && bonus.Type == AidType.Offense)
            {
                totalBonus += Mathf.Max(0, bonus.Bonus);
                consumed.Add(bonus);
                Debug.Log($"[AidBonus][Attack] MATCH! Applying +{bonus.Bonus} from {GetCombatantName(bonus.Aider)}");
            }
        }

        if (totalBonus > 0)
        {
            string from = string.Join(", ", consumed.ConvertAll(b => GetCombatantName(b.Aider)));
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("🤝", $"Aid offense consumed: +{totalBonus} attack for {attacker.Stats.CharacterName} vs {defender.Stats.CharacterName} (from {from})."));
            for (int i = 0; i < consumed.Count; i++)
                ActiveAidBonuses.Remove(consumed[i]);
            Debug.Log($"[AidBonus][Attack] Consumed {consumed.Count} offense bonuses; total applied +{totalBonus}");
            NotifyAidBonusStateChanged(attacker);
        }
        else
        {
            Debug.Log("[AidBonus][Attack] No matching offense bonuses found.");
        }

        LogAidBonusSnapshot("Attack-PostConsume");
        return totalBonus;
    }

    public int ConsumeAidAnotherAcBonus(CharacterController attacker, CharacterController defender)
    {
        if (attacker == null || defender == null)
            return 0;

        Debug.Log($"[AidBonus][Defense] Checking defense bonuses for {GetCombatantName(defender)} vs attacker {GetCombatantName(attacker)}");
        PruneInvalidAidBonuses();

        int totalBonus = 0;
        var consumed = new List<AidBonus>();
        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            Debug.Log($"[AidBonus][Defense] Inspect Bonus[{i}] {DescribeAidBonus(bonus)}");
            if (bonus.Beneficiary == defender && bonus.Target == attacker && bonus.Type == AidType.Defense)
            {
                totalBonus += Mathf.Max(0, bonus.Bonus);
                consumed.Add(bonus);
                Debug.Log($"[AidBonus][Defense] MATCH! Applying +{bonus.Bonus} from {GetCombatantName(bonus.Aider)}");
            }
        }

        if (totalBonus > 0)
        {
            string from = string.Join(", ", consumed.ConvertAll(b => GetCombatantName(b.Aider)));
            CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🛡", $"Aid defense consumed: {PartyLog.Ac(defender, $"+{totalBonus} ")}AC for {defender.Stats.CharacterName} vs {attacker.Stats.CharacterName} (from {from})."));
            for (int i = 0; i < consumed.Count; i++)
                ActiveAidBonuses.Remove(consumed[i]);
            Debug.Log($"[AidBonus][Defense] Consumed {consumed.Count} defense bonuses; total applied +{totalBonus}");
            NotifyAidBonusStateChanged(defender);
        }
        else
        {
            Debug.Log("[AidBonus][Defense] No matching defense bonuses found.");
        }

        LogAidBonusSnapshot("Defense-PostConsume");
        return totalBonus;
    }

    /// <summary>
    /// Ends, at the start of <paramref name="actor"/>'s turn, every unused aid bonus <paramref name="actor"/> granted: PHB
    /// p.154 gives the +2 only to an attack that comes before the beginning of the aider's next turn (batch 13 step 13
    /// review; before, the bonus lasted until the start of the beneficiary's second turn after the grant).
    /// </summary>
    private void ExpireAidBonusesAtTurnStart(CharacterController actor)
    {
        if (actor == null)
            return;

        Debug.Log($"[AidBonus][Expire] Turn start for {GetCombatantName(actor)} - ending the aid bonuses it granted");
        PruneInvalidAidBonuses();

        var expiring = new List<AidBonus>();
        var beneficiaries = new List<CharacterController>();
        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            if (bonus == null || bonus.Aider != actor)
                continue;

            expiring.Add(bonus);
            if (!beneficiaries.Contains(bonus.Beneficiary))
                beneficiaries.Add(bonus.Beneficiary);
        }

        for (int i = 0; i < expiring.Count; i++)
        {
            AidBonus bonus = expiring[i];
            CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⌛", $"Aid {GetAidTypeLabel(bonus.Type)} bonus expired: {GetCombatantName(bonus.Aider)} → {GetCombatantName(bonus.Beneficiary)} vs {GetCombatantName(bonus.Target)} (+{bonus.Bonus})."));
            Debug.Log($"[AidBonus][Expire] Removing expired bonus: {DescribeAidBonus(bonus)}");
            ActiveAidBonuses.Remove(bonus);
        }

        if (expiring.Count > 0)
            NotifyAidBonusStateChanged(beneficiaries.ToArray());

        LogAidBonusSnapshot("Expire-PostTurnStart");
    }

    public void DisplayActiveAidBonuses(CharacterController character)
    {
        if (character == null)
            return;

        PruneInvalidAidBonuses();

        var bonuses = new List<AidBonus>();
        for (int i = 0; i < ActiveAidBonuses.Count; i++)
        {
            AidBonus bonus = ActiveAidBonuses[i];
            if (bonus.Beneficiary == character)
                bonuses.Add(bonus);
        }

        if (bonuses.Count == 0)
            return;

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("📋", $"{character.Stats.CharacterName}'s active Aid Another bonuses:"));

        for (int i = 0; i < bonuses.Count; i++)
        {
            AidBonus bonus = bonuses[i];
            if (bonus.Type == AidType.Defense)
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Defense: {PartyLog.Ac(bonus.Beneficiary, $"+{bonus.Bonus} ")}AC vs {GetCombatantName(bonus.Target)} (from {GetCombatantName(bonus.Aider)})"));
            else
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Offense: +{bonus.Bonus} attack vs {GetCombatantName(bonus.Target)} (from {GetCombatantName(bonus.Aider)})"));
        }
    }

    public void OnAidAnotherButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "Aid Another"))
            return;

        if (!CanUseAidAnother(pc, out string reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot Aid Another: {reason}."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        _aidAnotherSelectedEnemy = null;
        _aidAnotherSelectedType = null;
        _aidAnotherSelectedActionType = null;
        Debug.Log($"[AidAnother] {pc.Stats.CharacterName} initiating Aid Another");

        ShowAidAnotherActionTypeSelection(pc);
    }

    private void ShowAidAnotherActionTypeSelection(CharacterController initiator)
    {
        if (initiator == null || initiator.Stats == null)
        {
            ShowActionChoices();
            return;
        }

        bool canGrantBonus = GetThreatenedEnemies(initiator).Count > 0;
        bool canWakeAlly = GetAdjacentSleepingAllies(initiator).Count > 0;

        if (canGrantBonus && !canWakeAlly)
        {
            _aidAnotherSelectedActionType = AidAnotherActionType.GrantBonus;
            ShowAidAnotherEnemySelection(initiator);
            return;
        }

        if (!canGrantBonus && canWakeAlly)
        {
            _aidAnotherSelectedActionType = AidAnotherActionType.WakeSleepingAlly;
            ShowAidAnotherWakeAllySelection(initiator);
            return;
        }

        if (!canGrantBonus && !canWakeAlly)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{initiator.Stats.CharacterName} has no valid Aid Another targets."));
            ShowActionChoices();
            return;
        }

        var options = new List<string>
        {
            "Aid Attack/Defense",
            "Wake Sleeping Ally"
        };

        CombatUI?.ShowPickUpItemSelection(
            initiator.Stats.CharacterName,
            options,
            onSelect: selectedIndex =>
            {
                _aidAnotherSelectedActionType = selectedIndex == 0
                    ? AidAnotherActionType.GrantBonus
                    : AidAnotherActionType.WakeSleepingAlly;

                if (_aidAnotherSelectedActionType == AidAnotherActionType.WakeSleepingAlly)
                    ShowAidAnotherWakeAllySelection(initiator);
                else
                    ShowAidAnotherEnemySelection(initiator);
            },
            onCancel: () =>
            {
                Debug.Log("[AidAnother] Action type selection cancelled");
                ShowActionChoices();
            },
            titleOverride: "Aid Another",
            bodyOverride: "Choose Aid Another action:",
            optionButtonColorOverride: new Color(0.3f, 0.4f, 0.6f, 1f));
    }

    private void ShowAidAnotherEnemySelection(CharacterController initiator)
    {
        if (initiator == null || initiator.Stats == null)
        {
            ShowActionChoices();
            return;
        }

        List<CharacterController> threatenedEnemies = GetThreatenedEnemies(initiator);
        if (threatenedEnemies.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{initiator.Stats.CharacterName} doesn't threaten any enemies!"));
            ShowActionChoices();
            return;
        }

        Debug.Log($"[AidAnother] Showing enemy selection for {initiator.Stats.CharacterName} | threatenedCount={threatenedEnemies.Count}");

        CombatUI?.ShowCharacterSelectionUI(
            title: "Aid Another - Select Enemy",
            body: $"{initiator.Stats.CharacterName}, choose an enemy you threaten:",
            characters: threatenedEnemies,
            onSelect: enemy => OnAidAnotherEnemySelected(initiator, enemy),
            onCancel: () =>
            {
                Debug.Log("[AidAnother] Enemy selection cancelled");
                ShowActionChoices();
            },
            optionButtonColorOverride: new Color(0.6f, 0.2f, 0.2f, 1f));
    }

    private void OnAidAnotherEnemySelected(CharacterController initiator, CharacterController enemy)
    {
        if (initiator == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        _aidAnotherSelectedEnemy = enemy;
        Debug.Log($"[AidAnother] Enemy selected: {enemy.Stats?.CharacterName ?? "Unknown"}");

        ShowAidAnotherTypeSelection(initiator, enemy);
    }

    private void ShowAidAnotherTypeSelection(CharacterController initiator, CharacterController enemy)
    {
        if (initiator == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        Debug.Log($"[AidAnother] Showing aid type selection for {initiator.Stats.CharacterName} vs {enemy.Stats.CharacterName}");

        var options = new List<string>
        {
            "Aid Defense (+2 AC)",
            "Aid Offense (+2 Attack)"
        };

        CombatUI?.ShowPickUpItemSelection(
            initiator.Stats.CharacterName,
            options,
            onSelect: selectedIndex =>
            {
                AidType selectedType = selectedIndex == 0 ? AidType.Defense : AidType.Offense;
                OnAidAnotherTypeSelected(initiator, enemy, selectedType);
            },
            onCancel: () =>
            {
                Debug.Log("[AidAnother] Aid type selection cancelled");
                ShowActionChoices();
            },
            titleOverride: $"Aid Another - {enemy.Stats.CharacterName}",
            bodyOverride: "Choose aid type:",
            optionButtonColorOverride: new Color(0.3f, 0.4f, 0.6f, 1f));
    }

    private void OnAidAnotherTypeSelected(CharacterController initiator, CharacterController enemy, AidType aidType)
    {
        if (initiator == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        _aidAnotherSelectedType = aidType;
        Debug.Log($"[AidAnother] Aid type selected: {aidType}");

        ShowAidAnotherAllySelection(initiator, enemy, aidType);
    }

    private void ShowAidAnotherAllySelection(CharacterController initiator, CharacterController enemy, AidType aidType)
    {
        if (initiator == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        List<CharacterController> alliesInRange = GetAlliesInMeleeRange(enemy, initiator);
        if (alliesInRange.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"No allies in melee range of {enemy.Stats.CharacterName}!"));
            ShowActionChoices();
            return;
        }

        Debug.Log($"[AidAnother] Showing ally selection for {initiator.Stats.CharacterName} | alliesInRange={alliesInRange.Count}");

        string body = aidType == AidType.Defense
            ? $"Choose ally to gain +2 AC against {enemy.Stats.CharacterName}."
            : $"Choose ally to gain +2 attack against {enemy.Stats.CharacterName}.";

        CombatUI?.ShowCharacterSelectionUI(
            title: $"Aid {aidType} - Select Ally",
            body: body,
            characters: alliesInRange,
            onSelect: ally => OnAidAnotherAllySelected(initiator, ally, enemy, aidType),
            onCancel: () =>
            {
                Debug.Log("[AidAnother] Ally selection cancelled");
                ShowActionChoices();
            },
            optionButtonColorOverride: new Color(0.34f, 0.28f, 0.56f, 1f));
    }

    private void OnAidAnotherAllySelected(CharacterController initiator, CharacterController ally, CharacterController enemy, AidType aidType)
    {
        if (initiator == null || ally == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        Debug.Log($"[AidAnother] Ally selected: {ally.Stats?.CharacterName ?? "Unknown"} | enemy={enemy.Stats?.CharacterName ?? "Unknown"} | type={aidType}");
        ExecuteAidAnother(initiator, ally, enemy, aidType);
    }

    private void ShowAidAnotherWakeAllySelection(CharacterController initiator)
    {
        if (initiator == null || initiator.Stats == null)
        {
            ShowActionChoices();
            return;
        }

        List<CharacterController> sleepingAllies = GetAdjacentSleepingAllies(initiator);
        if (sleepingAllies.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"No adjacent sleeping ally for {initiator.Stats.CharacterName} to wake."));
            ShowActionChoices();
            return;
        }

        CombatUI?.ShowCharacterSelectionUI(
            title: "Aid Another - Wake Sleeping Ally",
            body: "Choose an adjacent sleeping ally to shake awake:",
            characters: sleepingAllies,
            onSelect: ally => ExecuteAidAnotherWakeSleepingAlly(initiator, ally),
            onCancel: () =>
            {
                Debug.Log("[AidAnother] Wake ally selection cancelled");
                ShowActionChoices();
            },
            optionButtonColorOverride: new Color(0.34f, 0.28f, 0.56f, 1f));
    }

    /// <summary>
    /// The PC's wake-ally pick: runs the catalog's wake-ally entry (WakeAllyActionExecutor, batch 13 step 13, D6) through
    /// RunPlayerAction: the standard action is paid, the ally woken, then the entry's UiAfter (the attack follow-up,
    /// 0.9 s). A refusal shows its reason and the action panel.
    /// </summary>
    private void ExecuteAidAnotherWakeSleepingAlly(CharacterController aider, CharacterController ally)
    {
        if (aider == null || ally == null || aider.Stats == null || ally.Stats == null)
        {
            ShowActionChoices();
            return;
        }

        RunPlayerAction(ActionContext.For(ActionIds.WakeAlly, aider, ActorSource.Ui, ally));
    }

    /// <summary>
    /// The PC's aid-another pick: runs the catalog's aid-another entry (AidAnotherActionExecutor, batch 13 step 13, D6)
    /// through RunPlayerAction: the standard action is paid, then the attack roll against AC 10 and, on a hit, the +2 for
    /// <paramref name="ally"/> against <paramref name="enemy"/>; then the entry's UiAfter (the attack follow-up, 0.9 s).
    /// A refusal (the enemy out of reach, the ally no longer in melee) shows its reason and the action panel.
    /// </summary>
    public void ExecuteAidAnother(CharacterController aider, CharacterController ally, CharacterController enemy, AidType aidType)
    {
        if (aider == null || ally == null || enemy == null)
        {
            ShowActionChoices();
            return;
        }

        ActionContext ctx = ActionContext.For(ActionIds.AidAnother, aider, ActorSource.Ui, ally);
        ctx.Opponent = enemy;
        ctx.Variant = AidAnotherActionExecutor.VariantOf(aidType);
        RunPlayerAction(ctx);
    }

    public void OnChargeButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "charging"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Charge, "charge"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        _pendingChargeBullRush = false;
        EnterChargeMode(pc);
    }

    private void UpdateChargeHoverPreview()
    {
        if (_mainCam == null || ActivePC == null) return;
        if (CurrentSubPhase != PlayerSubPhase.SelectingChargeTarget) return;

        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        Vector3 mouseScreenPos = Vector3.zero;
#if ENABLE_LEGACY_INPUT_MANAGER

        mouseScreenPos = Input.mousePosition;
#endif
#if ENABLE_INPUT_SYSTEM
        var mouseDev = UnityEngine.InputSystem.Mouse.current;
        if (mouseDev != null)
            mouseScreenPos = mouseDev.position.ReadValue();
#endif

        Vector2 worldPoint = _mainCam.ScreenToWorldPoint(mouseScreenPos);
        Vector2Int gridCoord = SquareGridUtils.WorldToGrid(worldPoint);
        SquareCell hovered = Grid.GetCell(gridCoord);
        CharacterController target = ChargeTargetAt(ActivePC, hovered);
        if (target == null || !CanChargeTarget(ActivePC, target, logFailures: false, forBullRush: _pendingChargeBullRush))
            return;

        var previewPath = GetChargePath(ActivePC, target, _pendingChargeBullRush);
        int pathCost = SquareGridUtils.CalculatePathCost(ActivePC, ActivePC.GridPosition, previewPath);
        CombatUI.SetTurnIndicator($"CHARGE ready: {target.Stats.CharacterName} ({pathCost * 5} ft). Click target to preview and confirm.");
    }

    public bool HasAnyValidChargeTarget(CharacterController charger)
    {
        if (charger == null) return false;
        var validTargets = GetValidChargeTargets(charger, false);
        return validTargets.Count > 0;
    }

    private void EnterBullRushChargeMode(CharacterController charger)
    {
        _pendingChargeBullRush = true;
        EnterChargeMode(charger);
    }

    public void EnterChargeMode(CharacterController charger)
    {
        if (charger == null) return;

        if (charger.HasTakenFiveFootStep)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{charger.Stats.CharacterName} cannot charge after taking a 5-foot step."));
            return;
        }

        // A full-round action, or a partial charge for a creature limited to one action (PHB p.154, D2; CMB-108).
        if (!ChargeRules.HasChargeAction(charger, out _, out string chargeActionReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{charger.Stats.CharacterName} cannot charge: {chargeActionReason}"));
            return;
        }

        // A bull rush needs no weapon (PHB p.154).
        if (!_pendingChargeBullRush && !charger.HasMeleeWeaponEquipped())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{charger.Stats.CharacterName} needs a melee weapon (or natural/unarmed attack) to charge."));
            return;
        }

        var validTargets = GetValidChargeTargets(charger, true);
        if (validTargets.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"No valid charge targets for {charger.Stats.CharacterName}."));
            return;
        }

        _chargeTarget = null;
        _pendingChargePath.Clear();

        CurrentSubPhase = PlayerSubPhase.SelectingChargeTarget;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        CombatUI.SetActionButtonsVisible(false);

        foreach (var t in validTargets)
        {
            HighlightCharacterFootprint(t, HighlightType.Attack, addToSelectableCells: true);
        }

        HighlightCharacterFootprint(charger, HighlightType.Selected);

        CombatUI.SetTurnIndicator(_pendingChargeBullRush
            ? "BULL RUSH (CHARGE): Select a target. Right-click/Esc to cancel."
            : "CHARGE: Select a target. Right-click/Esc to cancel.");
    }

    private List<CharacterController> GetValidChargeTargets(CharacterController charger, bool logFailures)
    {
        var list = new List<CharacterController>();
        if (charger == null) return list;

        foreach (var candidate in GetAllCharacters())
        {
            if (candidate == null || candidate == charger || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (!TeamUtility.IsEnemy(charger, candidate)) continue;

            if (GetChargeStartingDistanceSquares(charger, candidate) <= ChargeBlockedDistanceSquares)
                continue;

            if (CanChargeTarget(charger, candidate, logFailures: false, forBullRush: _pendingChargeBullRush))
                list.Add(candidate);
        }

        if (logFailures && list.Count == 0)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "No enemies meet charge requirements (distance, clear path, reachable endpoint)."));

        return list;
    }

    private enum ChargePathFailureReason
    {
        None,
        NoPath,
        TooClose,
        TooFar,
        /// <summary>Every end space in range has a line that is not clear (PHB p.154; CMB-132): a creature, a wall, difficult terrain.</summary>
        LineBlocked
    }

    private int GetChargeStartingDistanceSquares(CharacterController charger, CharacterController target)
    {
        if (charger == null || target == null)
            return int.MaxValue;

        return charger.GetMinimumDistanceToTarget(target, chebyshev: true);
    }

    /// <summary>
    /// The charge legality (<see cref="CanCharge"/>, the charge core's, PC and NPC alike) for the request the charger's
    /// builder would make; <paramref name="logFailures"/> logs the refusal.
    /// </summary>
    public bool CanChargeTarget(CharacterController charger, CharacterController target, bool logFailures = true, bool forBullRush = false)
    {
        if (charger == null || target == null || charger == target) return false;
        if (charger.Stats == null || target.Stats == null || target.Stats.IsDead) return false;

        // The legality reads no decider or presentation field, so one neutral request serves the PC and the AI.
        Legality legality = CanCharge(new ChargeRequest
        {
            Charger = charger,
            Target = target,
            BullRush = forBullRush,
            Partial = charger.Actions != null && charger.Actions.SingleActionOnly,
        });
        if (!legality.Ok && logFailures)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", legality.Reason));
        return legality.Ok;
    }

    public List<Vector2Int> GetChargePath(CharacterController charger, CharacterController target, bool forBullRush = false)
    {
        if (TryBuildChargePath(charger, target, out List<Vector2Int> path, out _, out _, forBullRush))
            return path;

        return new List<Vector2Int>();
    }

    private bool TryBuildChargePath(
        CharacterController charger,
        CharacterController target,
        out List<Vector2Int> bestPath,
        out int bestPathCost,
        out ChargePathFailureReason failureReason,
        bool forBullRush = false)
        => TryBuildChargePath(charger, target, out bestPath, out bestPathCost, out failureReason, out _, forBullRush);

    /// <summary>
    /// The one charge planner for PCs and NPCs (the Charge button and its highlight, <see cref="CanCharge"/>, the AI's
    /// CanChargeTargetForAI, NPCExecuteCharge, the partial charge and the bull rush charge), PHB p.154 (Movement During a
    /// Charge; CMB-132):
    /// 1. The end space is the closest space from which the charger can attack the target (a bull rush: one next to it),
    ///    measured as a straight move on open ground whoever stands where (<see cref="SquareGridUtils.GetDistance"/>); the
    ///    charger's own space counts, so a charger that can already attack (reach) has no charge. That distance must be at
    ///    least 10 ft (<see cref="ChargePathFailureReason.TooClose"/>) and at most the charge's budget
    ///    (<see cref="ChargePathFailureReason.TooFar"/>).
    /// 2. That space must be free and every line from the starting space to it clear (<see cref="FindChargeLineBlocker"/>):
    ///    no square that the two spaces' convex hull covers may block movement (a wall; a barrier on a step), slow it
    ///    (difficult terrain, solid fog, a sleet storm) or hold a creature, an ally or the target too. The square question
    ///    is the charger's own (<see cref="MovementTerrain.Classify"/>): only a movement ability bypasses an obstacle (an
    ///    incorporeal charger passes a Wall of Ice and ground zones, Freedom of Movement passes the zones of impeding magic;
    ///    owner interpretation 2026-10-29). The starting space's terrain counts too: a charger standing in a square that
    ///    slows it cannot charge out of it (delegated RAW reading 2026-10-29 under that ruling, PHB p.148, p.154). A helpless or dead creature does not stop a charge
    ///    (<see cref="ChargeRules.LetsChargePass"/>), and a creature sharing the charger's starting space does not block it
    ///    (owner interpretation 2026-10-11, CMB-153). Otherwise <see cref="ChargePathFailureReason.LineBlocked"/>, with
    ///    <paramref name="blockedReason"/> naming what is in the way.
    /// When several spaces tie as closest, any one that is free and clear will do, the one <see cref="IsBetterChargeEndpoint"/>
    /// prefers first (delegated RAW readings 2026-10-29, docs/systems/RULES_COVERAGE.md 4.1). The path is the straight steps
    /// toward that space (<see cref="SquareGridUtils.GetStraightLinePath"/>).
    /// </summary>
    private bool TryBuildChargePath(
        CharacterController charger,
        CharacterController target,
        out List<Vector2Int> bestPath,
        out int bestPathCost,
        out ChargePathFailureReason failureReason,
        out string blockedReason,
        bool forBullRush = false)
    {
        bestPath = null;
        bestPathCost = int.MaxValue;
        failureReason = ChargePathFailureReason.NoPath;
        blockedReason = null;

        if (charger == null || target == null || charger.Stats == null || target.Stats == null || Grid == null)
            return false;

        int startingDistanceSquares = GetChargeStartingDistanceSquares(charger, target);
        if (startingDistanceSquares <= ChargeBlockedDistanceSquares)
        {
            failureReason = ChargePathFailureReason.TooClose;
            return false;
        }

        // A charger that shares its square with another creature (after a pin release, PHB p.157) may charge out of
        // it: the creature in the starting space does not block the charge line (owner interpretation 2026-10-11,
        // CMB-153); leaving the shared square provokes from the creature there, as any move out of a threatened square
        // does (CMB-131).
        int minDistance = MinChargeMovementSquares; // Must move at least 2 squares (10 ft per PHB p.154)
        int maxDistance = GetChargeMaxDistanceSquares(charger); // double the speed; the speed for a partial charge (D2)
        int moverSizeSquares = Mathf.Max(1, charger.GetVisualSquaresOccupied());
        Vector2Int start = charger.GridPosition;
        var startingSpace = new HashSet<Vector2Int>(charger.GetOccupiedSquaresAt(start));

        // 1. The closest attack spaces, by the open-ground distance of a straight move, whoever stands there.
        int closestCost = int.MaxValue;
        var closest = new List<Vector2Int>();
        foreach (Vector2Int endpoint in GetChargeEndpointCandidates(charger, target, moverSizeSquares, forBullRush))
        {
            int cost = SquareGridUtils.GetDistance(start, endpoint);
            if (cost > closestCost)
                continue;
            if (cost < closestCost)
            {
                closestCost = cost;
                closest.Clear();
            }
            closest.Add(endpoint);
        }

        if (closest.Count == 0)
        {
            failureReason = ChargePathFailureReason.NoPath;
            return false;
        }
        if (closestCost < minDistance)
        {
            failureReason = ChargePathFailureReason.TooClose;
            return false;
        }
        if (closestCost > maxDistance)
        {
            failureReason = ChargePathFailureReason.TooFar;
            return false;
        }

        // 2. A closest space that is free, with every line to it clear; the reported blocker is the preferred space's.
        Vector2Int targetPos = target.GridPosition;
        Vector2Int bestEndpoint = default;
        Vector2Int blockedEndpoint = default;
        bool haveBlocked = false;
        for (int i = 0; i < closest.Count; i++)
        {
            Vector2Int endpoint = closest[i];
            List<Vector2Int> candidatePath = SquareGridUtils.GetStraightLinePath(start, endpoint);
            string blocker = DescribeChargeEndSpaceBlocker(charger, endpoint, moverSizeSquares);
            if (blocker == null && SquareGridUtils.CalculatePathCost(charger, start, candidatePath, ignoreDifficultTerrain: true) >= SquareGridUtils.BlockedPathCost)
                blocker = "a barrier blocks the way";
            if (blocker == null)
                blocker = FindChargeLineBlocker(charger, target, start, endpoint, moverSizeSquares, startingSpace);

            if (blocker != null)
            {
                if (!haveBlocked || IsBetterChargeEndpoint(charger, target, endpoint, blockedEndpoint, targetPos))
                {
                    haveBlocked = true;
                    blockedEndpoint = endpoint;
                    blockedReason = blocker;
                }
                continue;
            }

            if (bestPath != null && !IsBetterChargeEndpoint(charger, target, endpoint, bestEndpoint, targetPos))
                continue;

            bestPath = candidatePath;
            bestPathCost = closestCost;
            bestEndpoint = endpoint;
        }

        if (bestPath != null)
        {
            failureReason = ChargePathFailureReason.None;
            blockedReason = null;
            return true;
        }

        failureReason = ChargePathFailureReason.LineBlocked;
        return false;
    }

    /// <summary>
    /// Why the closest space at <paramref name="endpoint"/> cannot be the charge's end (null: it can): a square of it
    /// blocks or slows this charger (<see cref="MovementTerrain.Classify"/>: a wall, a sphere, difficult terrain, solid fog,
    /// with the charger's movement abilities; owner interpretation 2026-10-29) or holds a creature that is not dead (PHB
    /// p.154: if that space is occupied or otherwise blocked, you can't charge; the end space is also on every charge line,
    /// so a square that slows bars it too). A helpless creature's square may be passed but not ended in: a charge never
    /// ends with two creatures' spaces overlapping (owner interpretation 2026-10-29).
    /// </summary>
    private string DescribeChargeEndSpaceBlocker(CharacterController charger, Vector2Int endpoint, int moverSizeSquares)
    {
        List<Vector2Int> footprint = charger.GetOccupiedSquaresAt(endpoint);
        for (int i = 0; i < footprint.Count; i++)
        {
            if (MovementTerrain.Classify(charger, footprint[i], out string hindrance) != SquareHindrance.None)
                return $"{hindrance} is in the closest space";
        }

        // The end space is at the charger's height (batch 16 step 7, DR7): a creature above or below it does not hold it.
        if (Grid.CanTraversePathNode(endpoint, moverSizeSquares, charger, isDestinationNode: true, allowThroughAllies: true,
                moverBottomFeet: charger.ElevationFeet))
            return null;

        for (int i = 0; i < footprint.Count; i++)
        {
            SquareCell cell = Grid.GetCell(footprint[i]);
            if (cell == null || !cell.IsOccupied)
                continue;
            IReadOnlyList<CharacterController> occupants = cell.Occupants;
            for (int o = 0; o < occupants.Count; o++)
            {
                CharacterController occupant = occupants[o];
                if (occupant == null || occupant == charger || (occupant.Stats != null && occupant.Stats.IsDead))
                    continue;
                if (!SquareGrid.SpacesMeetInHeight(charger, null, occupant))
                    continue;
                return $"{DescribeChargeBlockingCreature(charger, occupant)} occupies the closest space";
            }
        }

        return "the closest space is blocked";
    }

    /// <summary>
    /// What stops a charge from <paramref name="start"/> to <paramref name="endpoint"/> (null: every line is clear, PHB p.154,
    /// CMB-132): a square that the convex hull of the starting and ending spaces covers
    /// (<see cref="SquareGridUtils.GetSquaresCoveredBySweptSpace"/>: every line between the two spaces, the starting space
    /// included) and that blocks or slows this charger (<see cref="MovementTerrain.Classify"/>: off the grid, a wall, a
    /// Resilient Sphere, difficult terrain, solid fog, a sleet storm; only a movement ability of the charger bypasses one,
    /// owner interpretation 2026-10-29), or that holds a creature the charge may not pass (anyone but a helpless or dead creature,
    /// <see cref="ChargeRules.LetsChargePass"/>; the target always, whose space a charge never crosses). A creature that
    /// shares the charger's starting space does not block it (owner interpretation 2026-10-11, CMB-153); the terrain there
    /// does (a charger standing in grease cannot charge out of it: delegated RAW reading 2026-10-29 under the owner
    /// interpretation of that date, PHB p.148, p.154).
    /// </summary>
    private string FindChargeLineBlocker(CharacterController charger, CharacterController target, Vector2Int start, Vector2Int endpoint,
        int moverSizeSquares, HashSet<Vector2Int> startingSpace)
    {
        List<Vector2Int> covered = SquareGridUtils.GetSquaresCoveredBySweptSpace(start, endpoint, moverSizeSquares);
        for (int i = 0; i < covered.Count; i++)
        {
            string blocker = DescribeChargeSquareBlocker(charger, target, covered[i], startingSpace);
            if (blocker != null)
                return blocker;
        }

        return null;
    }

    /// <summary>Why <paramref name="square"/> stops a charge (null: it does not); see FindChargeLineBlocker.</summary>
    private string DescribeChargeSquareBlocker(CharacterController charger, CharacterController target, Vector2Int square,
        HashSet<Vector2Int> startingSpace)
    {
        // The square question for this charger first (owner interpretation 2026-10-29: only a movement ability bypasses an
        // obstacle on the line), its own starting space included (delegated RAW reading 2026-10-29 under that ruling: PHB
        // p.148 bars a charge across difficult terrain and p.154 starts every line in the starting space).
        bool inStartingSpace = startingSpace.Contains(square);
        if (MovementTerrain.Classify(charger, square, out string hindrance) != SquareHindrance.None)
            return inStartingSpace ? $"the charger stands in {hindrance}" : $"{hindrance} is in the way";

        // A creature sharing the starting space does not block the charge (owner interpretation 2026-10-11, CMB-153).
        if (inStartingSpace)
            return null;

        SquareCell cell = Grid.GetCell(square);
        if (cell == null || !cell.IsOccupied)
            return null;

        IReadOnlyList<CharacterController> occupants = cell.Occupants;
        for (int i = 0; i < occupants.Count; i++)
        {
            CharacterController occupant = occupants[i];
            if (occupant == null || occupant == charger)
                continue;
            // The charge line keeps the charger's height (batch 16 step 7, DR7): a creature whose space is above or below
            // it, the target's included, is not on the line.
            if (!SquareGrid.SpacesMeetInHeight(charger, null, occupant))
                continue;
            if (occupant != target && ChargeRules.LetsChargePass(occupant))
                continue;
            return $"{DescribeChargeBlockingCreature(charger, occupant)} is in the way";
        }

        return null;
    }

    /// <summary>
    /// The name a charge refusal gives a creature in the way: its name when the charger can see it, otherwise "something",
    /// so a refused charge does not reveal an unseen creature (SightRules.Sees).
    /// </summary>
    private static string DescribeChargeBlockingCreature(CharacterController charger, CharacterController occupant)
    {
        if (occupant == null || (charger != null && !SightRules.Sees(charger, occupant)))
            return "something";
        return occupant.Stats != null ? occupant.Stats.CharacterName : occupant.name;
    }

    /// <summary>
    /// The spaces from which the charger could attack the target (a bull rush: next to it), the charger's own included,
    /// whose footprint is on the grid, whoever stands there (PHB p.154 picks the closest of them before asking whether it
    /// is free); none overlaps the target's space.
    /// </summary>
    private IEnumerable<Vector2Int> GetChargeEndpointCandidates(CharacterController charger, CharacterController target, int moverSizeSquares, bool forBullRush = false)
    {
        if (charger == null || target == null || Grid == null)
            yield break;

        List<Vector2Int> targetSquares = target.GetOccupiedSquares();
        bool meetsTargetInHeight = VerticalGeometry.VerticalGapSquares(charger, target) == 0;

        foreach (var kvp in Grid.Cells)
        {
            Vector2Int endpoint = kvp.Key;
            List<Vector2Int> footprint = charger.GetOccupiedSquaresAt(endpoint);

            if (forBullRush)
            {
                // A bull rush enters the defender's space, so the charge ends adjacent to it
                // (PHB p.154), whatever the charger's reach; adjacent across heights too (batch 16 step 4, DR10).
                if (charger.GetMinimumDistanceToTargetFrom(endpoint, target, chebyshev: true) != 1)
                    continue;
            }
            // The end space must put the target in the charger's melee reach, measured in three dimensions from the end
            // space at the charger's elevation (batch 16 step 4, DR10; the charge line keeps its height until step 7).
            else if (!CombatUtils.CanThreatenTargetFromPosition(charger, endpoint, target))
                continue;

            // The end space must be one "from which you can attack the opponent" (PHB p.154): line of effect from it to the
            // target, which total cover rules out (PHB p.151; combat basics step 9 review, R10), for a bull rush too. The
            // Resilient Sphere's boundary is ChargeCore's own legality test.
            if (LineOfEffectService.HasBlockers
                && !CreatureLineOfEffect.HasLineOfEffect(CreatureLineOfEffect.Space.At(charger, endpoint, charger.ElevationFeet),
                    CreatureLineOfEffect.Space.Of(target), sphereBoundaries: false))
                continue;

            if (!Grid.CanPlaceCreature(endpoint, moverSizeSquares, charger, ignoreOtherOccupants: true))
                continue;

            // The end space overlaps the target's only when the two spaces also meet in height (batch 16 step 7, DR7: the
            // charge keeps the charger's height, so a flier above the target may end its charge over it).
            bool overlapsTarget = false;
            if (meetsTargetInHeight)
            {
                for (int i = 0; i < footprint.Count && !overlapsTarget; i++)
                    overlapsTarget = targetSquares.Contains(footprint[i]);
            }
            if (overlapsTarget)
                continue;

            yield return endpoint;
        }
    }

    /// <summary>
    /// The preferred of two equally close charge end spaces (PHB p.154): when the charger and the target are at different
    /// heights, the one whose space is nearer the target's space in three dimensions (CharacterController.GetMinimumDistanceToTargetFrom
    /// at the charger's kept height, DR10; batch 16 step 7); then, and alone on one level (so a fight on the ground orders its
    /// end spaces as before step 7, batch 16 step 7 review), the nearer by the anchors' Chebyshev count, then the lower row and column.
    /// </summary>
    private static bool IsBetterChargeEndpoint(CharacterController charger, CharacterController target, Vector2Int candidate,
        Vector2Int currentBest, Vector2Int targetPos)
    {
        if (charger != null && target != null && charger.ElevationFeet != target.ElevationFeet)
        {
            int candidate3D = charger.GetMinimumDistanceToTargetFrom(candidate, target, chebyshev: true);
            int current3D = charger.GetMinimumDistanceToTargetFrom(currentBest, target, chebyshev: true);
            if (candidate3D != current3D)
                return candidate3D < current3D;
        }

        int candidateChebyshev = SquareGridUtils.GetChebyshevDistance(candidate, targetPos);
        int currentChebyshev = SquareGridUtils.GetChebyshevDistance(currentBest, targetPos);

        if (candidateChebyshev != currentChebyshev)
            return candidateChebyshev < currentChebyshev;

        if (candidate.y != currentBest.y)
            return candidate.y < currentBest.y;

        return candidate.x < currentBest.x;
    }

    /// <summary>Whether <paramref name="pos"/> is difficult terrain (MovementService's set; SquareGridUtils.StepCost reads it too).</summary>
    public bool IsDifficultTerrain(Vector2Int pos)
    {
        if (_movementService != null)
            return _movementService.IsDifficultTerrain(pos);

        // Difficult terrain is not data-driven in this prototype yet.
        // Keep hook for future implementation.
        return false;
    }


    /// <summary>
    /// Whom a click on <paramref name="cell"/> means for a charge: of the creatures in a shared square one it may charge, as highlighted,
    /// else another, for the refusal. Never one it may not be offered (PartyView.CanPick): a click there is a click on an empty
    /// square, since a refusal would tell who is there (batch 17 step 22). Null: nobody.
    /// </summary>
    internal CharacterController ChargeTargetAt(CharacterController charger, SquareCell cell)
    {
        if (charger == null || cell == null)
            return null;
        bool Offered(CharacterController o) => o.Stats != null && !o.Stats.IsDead && PartyView.CanPick(charger, o);
        return cell.GetOccupantOtherThan(charger, o => Offered(o) && TeamUtility.IsEnemy(charger, o) && CanChargeTarget(charger, o, logFailures: false, forBullRush: _pendingChargeBullRush))
            ?? cell.GetOccupantOtherThan(charger, Offered);
    }

    private void HandleChargeTargetClick(CharacterController charger, SquareCell cell)
    {
        CharacterController target = ChargeTargetAt(charger, cell);
        if (target == null)
            return;
        if (!CanChargeTarget(charger, target, logFailures: true, forBullRush: _pendingChargeBullRush))
            return;

        _chargeTarget = target;
        _pendingChargePath = GetChargePath(charger, target, _pendingChargeBullRush);

        CurrentSubPhase = PlayerSubPhase.ConfirmingChargePath;
        ShowChargePathPreview(charger, target);
    }

    private void HandleChargeConfirmationClick(CharacterController charger, SquareCell cell)
    {
        if (charger == null || _chargeTarget == null || _pendingChargePath == null || _pendingChargePath.Count == 0)
        {
            CancelChargeTargeting();
            return;
        }

        bool clickedTarget = cell != null && cell.ContainsOccupant(_chargeTarget);
        bool clickedFinal = cell != null && cell.Coords == _pendingChargePath[_pendingChargePath.Count - 1];

        if (!clickedTarget && !clickedFinal)
        {
            // Allow switching target during confirm step.
            HandleChargeTargetClick(charger, cell);
            return;
        }

        StartCoroutine(ExecuteCharge(charger, _chargeTarget));
    }

    private void ShowChargePathPreview(CharacterController charger, CharacterController target)
    {
        if (charger == null || target == null) return;
        if (!CanChargeTarget(charger, target, logFailures: false, forBullRush: _pendingChargeBullRush)) return;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        foreach (Vector2Int pos in _pendingChargePath)
        {
            SquareCell c = Grid.GetCell(pos);
            if (c != null)
            {
                c.SetHighlight(HighlightType.Move);
                _highlightedCells.Add(c);
            }
        }

        HighlightCharacterFootprint(charger, HighlightType.Selected);
        HighlightCharacterFootprint(target, HighlightType.Attack);

        CombatUI.SetTurnIndicator(_pendingChargeBullRush
            ? $"BULL RUSH CHARGE: {target.Stats.CharacterName} | +2 check, -2 AC until next turn. Click target/endpoint to confirm."
            : $"CHARGE: {target.Stats.CharacterName} | +2 attack, -2 AC until next turn. Click target/endpoint to confirm.");
    }

    private static bool IsImprovedGrabTriggerAttack(CharacterController attacker, CombatResult attack)
    {
        if (attacker?.Stats == null || attack == null || string.IsNullOrWhiteSpace(attack.WeaponName))
            return false;

        return attacker.Stats.IsImprovedGrabTriggerAttackName(attack.WeaponName);
    }

    /// <summary>
    /// PC choice after an Improved Grab trigger hit (MM p.310; owner ruling 2026-10-11, CMB-148): grapple normally, hold
    /// with the body part that hit (-20 on grapple checks, not grappled; offered when the hit was a natural attack), or
    /// skip. The AI makes the same choice with ChooseImprovedGrabForAI; both resolve through ResolveImprovedGrabChoice.
    /// </summary>
    internal IEnumerator PromptImprovedGrabChoice(CharacterController attacker, CharacterController target, string attackName, Action<ImprovedGrabChoice> onResolved)
    {
        if (attacker == null || target == null || !attacker.IsControllable || CombatUI == null)
        {
            onResolved?.Invoke(ImprovedGrabChoice.GrappleNormally);
            yield break;
        }

        bool resolved = false;
        ImprovedGrabChoice choice = ImprovedGrabChoice.Skip;
        string attackLabel = string.IsNullOrWhiteSpace(attackName) ? "natural attack" : attackName;
        NaturalAttackDefinition bodyPart = attacker.GetNaturalAttackByWeaponName(attackName);

        var choices = new List<ImprovedGrabChoice> { ImprovedGrabChoice.GrappleNormally };
        var labels = new List<string> { $"Improved Grab: grapple {PartyView.NameOf(target)} normally (free action)" };
        if (bodyPart != null)
        {
            choices.Add(ImprovedGrabChoice.HoldWithBodyPart);
            labels.Add($"Improved Grab: hold {PartyView.NameOf(target)} with the {attackLabel} only (-20 on grapple checks; you are not grappled)");
        }
        choices.Add(ImprovedGrabChoice.Skip);
        labels.Add("Skip the grapple");

        CombatUI.ShowSpecialStyleSelectionMenu(
            menuName: "ImprovedGrabMenu",
            optionLabels: labels,
            optionEnabledStates: null,
            onSelect: index =>
            {
                choice = index >= 0 && index < choices.Count ? choices[index] : ImprovedGrabChoice.Skip;
                resolved = true;
            },
            onCancel: () =>
            {
                choice = ImprovedGrabChoice.Skip;
                resolved = true;
            },
            showWhileActionPanelHidden: true);

        while (!resolved)
            yield return null;

        onResolved?.Invoke(choice);
    }

    /// <summary>
    /// The PC's charge (the confirmation click): the charge core (<see cref="ExecuteCharge(ChargeRequest, ChargeOutcome)"/>,
    /// the same executor as the NPC's) with the PC UI's request, then the PC UI continuation: the charge mode's state is
    /// cleared, a refused charge goes back to the action menu, a charge an AoO stopped or a bull rush charge whose charger
    /// was dropped ends the turn, and any other charge waits <see cref="AfterAttackDelay"/>.
    /// </summary>
    private IEnumerator ExecuteCharge(CharacterController charger, CharacterController target)
    {
        Debug.Log($"[Charge] Starting charge attack | attacker={charger?.Stats?.CharacterName ?? charger?.name ?? "<null>"} | target={target?.Stats?.CharacterName ?? target?.name ?? "<null>"} | frame={Time.frameCount}");

        ChargeRequest request = ChargeRequestForUi(charger, target, _pendingChargeBullRush);
        Legality legality = CanCharge(request);
        if (!legality.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", legality.Reason));
            ShowActionChoices();
            yield break;
        }

        CurrentSubPhase = PlayerSubPhase.Animating;
        var outcome = new ChargeOutcome();
        IEnumerator run = ExecuteCharge(request, outcome);
        while (run.MoveNext())
            yield return run.Current;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _chargeTarget = null;
        _pendingChargePath.Clear();
        _pendingChargeBullRush = false;
        UpdateAllStatsUI();

        if (!outcome.Started)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", outcome.RefusedReason));
            ShowActionChoices();
            yield break;
        }

        if (outcome.InterruptedByAoO || outcome.ChargerDropped)
        {
            if (IsPlayerTurn && CurrentPhase != TurnPhase.CombatOver)
                EndActivePCTurn();
            yield break;
        }

        if (CurrentPhase == TurnPhase.CombatOver)
            yield break;

        StartCoroutine(AfterAttackDelay(charger, 1.0f));
    }

    /// <summary>A pounce's rakes: their log lines, then each rake hit's Concentration check and melee reactions.</summary>
    private void ResolvePounceRakeAftermath(CharacterController attacker, CharacterController target, FullAttackResult rakeResult)
    {
        if (rakeResult == null || rakeResult.Attacks == null || rakeResult.Attacks.Count == 0)
            return;

        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🦶", $"{attacker.Stats.CharacterName} pounces and rakes with hind claws!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🩸", $"Pounce Rake: {rakeResult.GetFullSummary()}"));

        for (int i = 0; i < rakeResult.Attacks.Count; i++)
        {
            CombatResult rakeAttack = rakeResult.Attacks[i];
            if (rakeAttack != null && rakeAttack.Hit && rakeAttack.TotalDamage > 0)
                CheckConcentrationOnDamage(target, rakeAttack.TotalDamage);
            if (rakeAttack != null && rakeAttack.Hit && !rakeAttack.IsRangedAttack)
                MeleeReactionService.TriggerReactions(attacker, target, rakeAttack);
        }
    }

    /// <summary>Diagonal steps on a path from <paramref name="start"/> (the 5-10-5 count a bull rush follow continues, PHB p.148).</summary>
    private static int CountDiagonalSteps(Vector2Int start, List<Vector2Int> path)
    {
        int diagonals = 0;
        Vector2Int previous = start;
        if (path != null)
        {
            for (int i = 0; i < path.Count; i++)
            {
                if (SquareGridUtils.IsDiagonalStep(previous, path[i]))
                    diagonals++;
                previous = path[i];
            }
        }

        return diagonals;
    }

    /// <summary>Set by <see cref="ResolveChargeBullRush"/> when an AoO drops the charger (at the bull rush's start or during its push and follow).</summary>
    private sealed class ChargeBullRushOutcome
    {
        public bool AttackerIncapacitated;
    }

    /// <summary>
    /// The end of a bull rush charge, shared by the PC (ExecuteCharge) and NPC (NPCExecuteCharge)
    /// charges (PHB p.154-155, CMB-102). First the shared legality check now that the charger stands
    /// at the endpoint (adjacency included); a refusal logs and stops here, with the full-round
    /// action and the charge AC penalty still spent. Then entering the defender's space provokes from
    /// each threatening enemy that can still make an AoO this round (not the defender with Improved
    /// Bull Rush), including one that had a movement AoO during the charge: the entry is the bull
    /// rush's own provocation (PHB p.154, owner decision 2026-10-07). Then the opposed Strength check
    /// at +2 and the push and follow, whose movement limit is twice the speed minus
    /// <paramref name="squaresMovedThisCharge"/> (charge distance plus follow distance at most twice
    /// the speed, PHB p.154-155, owner decision 2026-10-07; the follow continues the path's
    /// <paramref name="diagonalsMovedThisCharge"/> diagonal count). Enemies that had a movement AoO
    /// during the charge get no AoO as the charger follows: the charge path recorded their movement
    /// opportunity for the round (ThreatSystem.RecordMovementOpportunity, PHB p.138, CMB-128). When an AoO drops the charger, at the start or
    /// during the push and follow, it clears the charge state, ends a PC turn and sets
    /// <paramref name="outcome"/>.AttackerIncapacitated so the caller stops. When an initiation AoO
    /// that strays into the defender ends the attempt (Disrupted), the charge ends here with its
    /// full-round action and AC penalty spent.
    /// </summary>
    private IEnumerator ResolveChargeBullRush(CharacterController charger, CharacterController target, int squaresMovedThisCharge, int diagonalsMovedThisCharge, ChargeBullRushOutcome outcome = null)
    {
        if (!charger.CanBullRush(target, false, out string bullRushReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{charger.Stats.CharacterName}'s charge ends without a bull rush: {bullRushReason}."));
            yield break;
        }

        ManeuverAoOOutcome initiationOutcome = ResolveManeuverInitiationAoOs(charger, target, SpecialAttackType.BullRushCharge);
        if (initiationOutcome == ManeuverAoOOutcome.AttackerIncapacitated)
        {
            EndChargeBullRushForDroppedCharger(outcome);
            yield break;
        }

        if (initiationOutcome == ManeuverAoOOutcome.Disrupted)
        {
            UpdateAllStatsUI();
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{charger.Stats.CharacterName}'s charge ends without a bull rush."));
            yield break;
        }


        SpecialAttackResult bullRushResult = charger.ExecuteSpecialAttack(
            SpecialAttackType.BullRushCharge,
            target,
            bullRushChargeBonusOverride: 2);
        CombatUI.ShowCombatLog(CombatLogHelper.Damage("⚡", $"Charge Bull Rush (+2): {bullRushResult.Log}"));

        if (bullRushResult.Success)
        {
            var pushOutcome = new BullRushPushCoroutineOutcome();
            yield return StartCoroutine(ResolveBullRushPushAndFollowCoroutine(charger, target, bullRushResult, isCharge: true,
                squaresMovedThisCharge: squaresMovedThisCharge, diagonalsMovedThisCharge: diagonalsMovedThisCharge,
                outcome: pushOutcome));
            if (pushOutcome.AttackerIncapacitated)
                EndChargeBullRushForDroppedCharger(outcome);
        }
    }

    /// <summary>
    /// A bull rush charge whose charger an AoO dropped: tell the charge core to stop (ChargeOutcome.ChargerDropped; the
    /// victory and defeat checks have run). The PC wrapper ends the PC's turn; an NPC's charge ends nothing else.
    /// </summary>
    private void EndChargeBullRushForDroppedCharger(ChargeBullRushOutcome outcome)
    {
        UpdateAllStatsUI();
        if (outcome != null)
            outcome.AttackerIncapacitated = true;
    }

    private void ApplyChargePenaltyUntilStartOfNextTurn(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return;

        if (_conditionService != null)
        {
            // Use turn-boundary expiration instead of round ticking so this penalty
            // lasts until THIS character's next turn start (PHB 3.5e charge timing).
            ApplyCondition(
                actor,
                CombatConditionType.ChargePenalty,
                rounds: -1,
                source: actor,
                expiresAtStartOfTurn: true);
            return;
        }

        // Fallback path when ConditionService is unavailable.
        actor.ApplyCondition(CombatConditionType.ChargePenalty, 1, actor.Stats.CharacterName);
    }

    private void CancelChargeTargeting()
    {
        _chargeTarget = null;
        _pendingChargePath.Clear();
        _pendingChargeBullRush = false;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        ShowActionChoices();
    }

    /// <summary>Delegates to AIService.ShouldNPCCharge for centralized charge decision logic.</summary>
    private bool ShouldNPCUseCharge(CharacterController npc, CharacterController target)
        => _aiService != null ? _aiService.ShouldNPCCharge(npc, target) : false;

    /// <summary>
    /// The NPC's charge: the charge core (<see cref="ExecuteCharge(ChargeRequest, ChargeOutcome)"/>, the same executor as
    /// the PC's) with the AI's request (a refused charge does nothing), then the NPC pacing wait.
    /// </summary>
    private IEnumerator NPCExecuteCharge(CharacterController npc, CharacterController target, bool bullRush = false)
    {
        // Through the catalog's charge entry (batch 13 step 6): its executor runs ExecuteCharge with this request, inlined
        // so the core's yields reach this coroutine as before.
        ActionContext ctx = ActionContext.For(bullRush ? ActionIds.BullRushCharge : ActionIds.Charge, npc, ActorSource.AI, target);
        ctx.CoreRequest = ChargeRequestForAI(npc, target, bullRush);
        var ran = new ActionOutcome();
        IEnumerator run = RunAIActionInline(ctx, ran);
        while (run.MoveNext())
            yield return run.Current;
        ChargeOutcome outcome = ran.CoreOutcome as ChargeOutcome ?? new ChargeOutcome();

        if (!outcome.Started || outcome.InterruptedByAoO || outcome.ChargerDropped || outcome.CombatEnded || CurrentPhase == TurnPhase.CombatOver)
            yield break;

        // A grab inside a pounce: the pounce's remaining attacks are grapple actions (PHB p.156; CMB-189, combat basics step
        // 21), as after a grab inside the NPC's full attack (NPCAttackSequence).
        if (outcome.Pounce && outcome.Attacks != null && outcome.Attacks.StartedGrapple && npc.IsGrappling() && CanUseGrappleAttackOption(npc)
            && !CombatEndRules.IsOutOfFight(npc) && !ReadyRules.TriggerActorStopped(npc))
        {
            yield return CombatPacing.Wait(0.4f);
            yield return StartCoroutine(AI_GrappleRestrictedTurn(npc));
            yield break;
        }

        yield return CombatPacing.Wait(0.8f);
    }
}
