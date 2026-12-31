// ============================================================================
// GameManager_Spells_F.cs — Spell resolution methods starting with "F".
//
// Part of the GameManager partial class.
// D&D 3.5e PHB rules.
// ============================================================================
using DND35e.Identifiers;
using Random = UnityEngine.Random;
using System.Collections.Generic;
using System.Text;
using System;
using UnityEngine;

public partial class GameManager
{
    // ================================================================
    //  FLY  (PHB p.232; batch 16 step 6)
    // ================================================================
    // Touch. 1 min/level. The subject gains a fly speed of 60 ft. (40 ft. in medium or heavy armor or under a medium or
    // heavy load) with good maneuverability. The flight itself is the tracked effect's state: StatusEffectManager sets
    // CharacterStats.FlySpellActive when the effect is applied (so a potion, scroll or wand's direct application gives it
    // too) and clears it when the effect ends, which starts the slow descent of a subject left aloft (FallingRules).

    private bool TryResolveFlySpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.FLY) return false;
        if (caster == null || caster.Stats == null) return false;
        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveFlySpellEffect));
        CharacterController subject = target ?? caster;
        if (subject == null || subject.Stats == null) return true;

        StatusEffectManager statusMgr = subject.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = subject.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(subject.Stats);

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        ActiveSpellEffect effect = statusMgr.AddEffect(spell, casterName, casterLevel);
        if (effect == null)
            return true;
        SpellcastingComponent subjectSpellComp = subject.Spellcasting;
        if (subjectSpellComp != null)
            subjectSpellComp.ActiveBuffs[spell.SpellId] = effect.RemainingRounds;

        int speed = subject.Stats.SpeedFeetFor(MovementMode.Fly);
        string subjectName = subject.Stats.CharacterName ?? "Unknown";
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("🪽", $"{PartyLog.Who(caster, casterName)} casts Fly on {(subject == caster ? "self" : PartyLog.Who(subject, subjectName))}: fly {speed} ft. (good) for {effect.RemainingRounds} rounds (CL {casterLevel})."));
        Debug.Log($"[Fly] {casterName} -> {subjectName}: fly {speed} ft., {effect.RemainingRounds} rounds");

        result.BuffApplied = true;
        result.BuffDescription = $"Fly ({effect.RemainingRounds} rounds)";
        return true;
    }

    // ================================================================
    //  FREEDOM OF MOVEMENT  (PHB p.233)
    // ================================================================
    // Touch. 10 min/level. Immune to paralysis, entanglement,
    // grapple penalties, and movement restrictions.

    private bool TryResolveFreedomOfMovementSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.FREEDOM_OF_MOVEMENT) return false;
        if (caster == null || caster.Stats == null || target == null || target.Stats == null) return false;
        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveFreedomOfMovementSpellEffect));
        if (!result.Success) return true;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        string targetName = target.Stats.CharacterName ?? "Unknown";
        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel); // SpellDurationRules (SPL-002)

        // Remove existing paralysis/entanglement
        if (target.HasCondition(CombatConditionType.Paralyzed))
            target.RemoveCondition(CombatConditionType.Paralyzed);
        if (target.HasCondition(CombatConditionType.Entangled))
            target.RemoveCondition(CombatConditionType.Entangled);

        var statusMgr = target.StatusEffectManager;
        if (statusMgr != null)
        {
            var effect = statusMgr.AddEffect(spell, casterName, casterLevel);
            if (effect != null) effect.RemainingRounds = durationRounds;
        }

        target.Stats.FreedomOfMovementActive = true;
        target.Stats.FreedomOfMovementRoundsRemaining = EffectService.TrackedRoundsLeft(statusMgr, SpellNames.FREEDOM_OF_MOVEMENT, durationRounds); // a running copy that lasts longer is kept

        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🦅✨", $"Freedom of Movement! {PartyLog.Who(caster, casterName)} grants {PartyLog.Who(target, targetName)} freedom from movement restrictions for {durationRounds} rounds."));
        Debug.Log($"[FreedomOfMovement] {casterName} -> {targetName}: duration {durationRounds} rounds");

        result.BuffApplied = true;
        result.BuffDescription = $"Freedom of Movement ({durationRounds} rounds)";
        return true;
    }

    // ================================================================
    //  FLAME ARROW — PHB 3.5e p.231
    //  Transmutation [Fire]. Sor/Wiz 3.
    //  Targets up to 50 projectiles (arrows, bolts, sling bullets, or
    //  any other ammunition) in caster's inventory.
    //  Each deals +1d6 fire damage when shot.
    //  Duration: 10 min/level or until all charges discharged.
    //  Does NOT apply to versatile throwing weapons (daggers, javelins).
    // ================================================================

    private static bool IsFlameArrowSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.FLAME_ARROW, StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves Flame Arrow by finding all ammunition (arrows, bolts, sling bullets, etc.)
    /// in the caster's inventory and applying an ItemSpellEffect with BonusDamageDice="1d6",
    /// DamageType=fire. Works on any ItemType.Ammunition projectile; excludes versatile
    /// throwing weapons (items that can be both thrown and used in melee, e.g. daggers, javelins).
    /// </summary>
    private bool TryResolveFlameArrowSpell(CharacterController caster, SpellData spell)
    {
        if (!IsFlameArrowSpell(spell) || caster == null || caster.Stats == null)
            return false;

        var inventory = Combat_GetCharacterInventory(caster);
        if (inventory == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(caster)} has no inventory for Flame Arrow."));
            return true;
        }

        // Find all ammunition stacks in inventory (arrows, bolts, sling bullets, etc.)
        // Exclude versatile throwing weapons (IsThrown items that can also be used in melee)
        var ammoStacks = new List<ItemData>();
        if (inventory.GeneralSlots != null)
        {
            foreach (var item in inventory.GeneralSlots)
            {
                if (item != null && item.Type == ItemType.Ammunition && item.HasAmmoRemaining && !item.IsThrown)
                    ammoStacks.Add(item);
            }
        }

        if (ammoStacks.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(caster)} has no projectiles in inventory to enchant with Flame Arrow."));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string casterName = caster.Stats.CharacterName;

        int totalEnchanted = 0;
        int maxProjectiles = 50;

        foreach (var ammo in ammoStacks)
        {
            if (totalEnchanted >= maxProjectiles)
                break;

            int toEnchant = Mathf.Min(ammo.Quantity, maxProjectiles - totalEnchanted);

            var effect = new ItemSpellEffect(spell.SpellId, spell.Name, casterName, casterLevel, durationRounds)
            {
                BonusDamageDice = "1d6",
                BonusDamageType = "fire",
                EnchantedAmmoRemaining = toEnchant
            };

            ammo.AddOrReplaceItemSpellEffect(effect);
            totalEnchanted += toEnchant;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🔥", $"{PartyLog.Who(caster, casterName)} casts Flame Arrow — {totalEnchanted} projectiles now deal +1d6 fire damage [{durationRounds} rounds]."));
        Debug.Log($"[GameManager] Flame Arrow: {casterName} enchanted {totalEnchanted} projectiles with +1d6 fire, CL {casterLevel}, {durationRounds} rounds");

        UpdateAllStatsUI();
        return true;
    }

    // ================================================================
    //  FIRE SHIELD — Self Buff with Retribution Damage (PHB p.230)
    // ================================================================

    private static bool IsFireShieldSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.FIRE_SHIELD, System.StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves Fire Shield: self-buff with two modes (warm/chill).
    /// Warm Shield: 50% cold damage reduction, retribution 1d6+CL fire (max +15)
    /// Chill Shield: 50% fire damage reduction, retribution 1d6+CL cold (max +15)
    /// If the reduced damage source allowed a save for half, the protected
    /// character instead takes no damage from that source.
    /// Duration: 1 round/level (D). PHB p.230
    /// </summary>
    private bool TryResolveFireShieldSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (!IsFireShieldSpell(spell) || caster == null || caster.Stats == null)
            return false;

        CharacterController recipient = target ?? caster;
        if (recipient == null || recipient.Stats == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveFireShieldSpellEffect));

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        // The cast's own shield-type choice: the PC prompt's, or the AI request build's (AiCastDecider: warm) since batch 11
        // step 4, so a choice left by a cancelled PC cast no longer reaches an NPC's Fire Shield (SPL-112). The caster
        // chooses warm or chill (PHB p.230); the rules code no longer chooses for it. A cast with no choice (neither
        // pipeline builds one) is refused, as Resist Energy and Protection from Energy refuse one with no energy type.
        if (!_pendingFireShieldIsWarm.HasValue)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Fire Shield failed: no shield type selected."));
            Debug.LogWarning($"[FireShield] {caster.Stats.CharacterName}'s Fire Shield reached resolution with no warm/chill choice; not applied.");
            return true;
        }
        bool isWarmShield = _pendingFireShieldIsWarm.Value;

        // Track via StatusEffectManager for duration and UI
        StatusEffectManager recipientStatusMgr = recipient.StatusEffectManager;
        if (recipientStatusMgr == null)
            recipientStatusMgr = recipient.gameObject.AddComponent<StatusEffectManager>();
        recipientStatusMgr.Init(recipient.Stats);

        ActiveSpellEffect effect = recipientStatusMgr.AddEffect(
            spell,
            caster.Stats.CharacterName ?? spell.Name,
            casterLevel);

        // Store warm/chill flag and CL on the character for retribution + damage reduction
        recipient.Stats.FireShieldActive = true;
        recipient.Stats.FireShieldIsWarm = isWarmShield;
        recipient.Stats.FireShieldCasterLevel = casterLevel;
        recipient.Stats.FireShieldDurationRounds = durationRounds;

        // Register with the generic melee reaction service
        var fireShieldReaction = new FireShieldReactionEffect(recipient);
        MeleeReactionService.Register(fireShieldReaction);

        string resistType = isWarmShield ? "cold" : "fire";
        string retribType = isWarmShield ? "fire" : "cold";
        string shieldName = isWarmShield ? "Warm Shield" : "Chill Shield";
        int maxBonus = 15;

        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🔥", $"{PartyLog.Who(recipient)} is wreathed in {(isWarmShield ? "warm" : "chill")} flames! (Fire Shield — {shieldName})"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  {resistType} damage reduced by 50% (0 if save-for-half)"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  Retribution: 1d6+{Mathf.Min(casterLevel, maxBonus)} {retribType} damage to melee attackers"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  Duration: {durationRounds} round(s)"));

        Debug.Log($"[FireShield] {recipient.Stats.CharacterName}: {shieldName}, CL {casterLevel}, {durationRounds} rounds");

        return true;
    }

    /// <summary>
    /// Called when a character with Fire Shield is struck by a melee attack.
    /// Deals retribution damage (1d6 + CL, max +15) to the attacker.
    /// No save for retribution damage. PHB p.230: triggers on any creature
    /// striking the defender with its body or a handheld weapon (includes reach).
    /// </summary>
    /// <summary>
    /// LEGACY method — kept for backward compatibility.
    /// All attack resolution code should use MeleeReactionService.TriggerReactions() instead.
    /// This method now delegates to the service for Fire Shield specifically.
    /// </summary>
    public void ResolveFireShieldRetribution(CharacterController defender, CharacterController attacker)
    {
        Debug.Log($"[FireShield] ResolveFireShieldRetribution (legacy redirect) | defender={defender?.Stats?.CharacterName ?? "null"} | attacker={attacker?.Stats?.CharacterName ?? "null"}");

        if (defender == null || defender.Stats == null || !defender.Stats.FireShieldActive)
            return;
        if (attacker == null || attacker.Stats == null || attacker.Stats.IsDead)
            return;

        // Create a temporary effect instance and fire it directly.
        // In normal flow, the registered FireShieldReactionEffect handles this
        // through MeleeReactionService.TriggerReactions().
        var tempEffect = new FireShieldReactionEffect(defender);
        tempEffect.OnMeleeAttackHit(attacker, defender, null);
    }

}
