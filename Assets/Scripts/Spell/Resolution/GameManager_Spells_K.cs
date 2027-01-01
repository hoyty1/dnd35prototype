// ============================================================================
// GameManager_Spells_K.cs — Spell resolution methods starting with "K".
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
    //  KEEN EDGE — PHB 3.5e p.246
    //  Transmutation. Sor/Wiz 3.
    //  Doubles the threat range of one slashing/piercing weapon.
    //  Duration: 10 min/level.
    // ================================================================

    private static bool IsKeenEdgeSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.KEEN_EDGE, StringComparison.Ordinal);
    }

    // _pendingKeenEdgeItem and _pendingKeenEdgeIsAmmo: the current cast's choices, read-only views of its request
    // (GameManager.CastContext.cs); the picker answers through UiCastChoicesForAnswer.

    /// <summary>The Keen Edge picker of the UI decider: Filled, Suspended (dialog open) or Refused (nothing to enchant); see TryHandleMagicWeaponWeaponSelection.</summary>
    private CastChoiceFill TryHandleKeenEdgeWeaponSelection(CharacterController caster, CharacterController target)
    {
        if (!IsKeenEdgeSpell(_pendingSpell))
            return CastChoiceFill.Filled;

        if (target == null || target.Stats == null)
            return CastChoiceFill.Filled;

        if (_pendingKeenEdgeItem != null || _pendingKeenEdgeIsAmmo)
            return CastChoiceFill.Filled;

        // Gather weapon options from target
        TryGetKeenEdgeWeaponOptions(target, out List<ItemData> weaponOptions, out List<string> weaponLabels);

        // Also check for ammunition in the CASTER's inventory (like Flame Arrow)
        bool hasAmmo = CarriesAmmunition(caster);

        if (weaponOptions.Count == 0 && !hasAmmo)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(target)} has no eligible slashing/piercing weapon and {(caster != null ? PartyLog.Who(caster) : "caster")} has no ammunition for Keen Edge."));
            return CastChoiceFill.Refused;
        }

        // If only weapons and exactly one, auto-select
        if (weaponOptions.Count == 1 && !hasAmmo)
        {
            UiCastChoicesForAnswer.KeenEdgeItem = weaponOptions[0];
            return CastChoiceFill.Filled;
        }

        // If only ammo and no weapons, auto-select ammo path
        if (weaponOptions.Count == 0 && hasAmmo)
        {
            UiCastChoicesForAnswer.KeenEdgeIsAmmo = true;
            return CastChoiceFill.Filled;
        }

        // Build combined option list: weapons + ammo option
        var allOptions = new List<ItemData>(weaponOptions);
        var allLabels = new List<string>(weaponLabels);

        if (hasAmmo)
        {
            allOptions.Add(null); // sentinel for ammo path
            allLabels.Add("🏹 Enchant Ammunition (up to 50 projectiles)");
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster",
            itemOptions: allLabels,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= allOptions.Count)
                {
                    EndPendingCast();
                    ShowActionChoices();
                    return;
                }

                if (allOptions[selectedIndex] == null)
                {
                    // Ammo path selected
                    UiCastChoicesForAnswer.KeenEdgeIsAmmo = true;
                    UiCastChoicesForAnswer.KeenEdgeItem = null;
                }
                else
                {
                    UiCastChoicesForAnswer.KeenEdgeItem = allOptions[selectedIndex];
                    UiCastChoicesForAnswer.KeenEdgeIsAmmo = false;
                }
                PerformSpellCast(caster, target);
            },
            onCancel: () =>
            {
                EndPendingCast();
                ShowActionChoices();
            },
            titleOverride: "Keen Edge - Select Target",
            bodyOverride: $"Choose a weapon or ammunition to enchant with Keen Edge.",
            optionButtonColorOverride: new Color(0.24f, 0.34f, 0.56f, 1f));
        return CastChoiceFill.Suspended;
    }

    /// <summary>Whether <paramref name="caster"/> has ammunition in his pack that Keen Edge can affect.</summary>
    internal static bool CarriesAmmunition(CharacterController caster)
    {
        Inventory pack = caster != null && caster.InventoryComp != null ? caster.InventoryComp.CharacterInventory : null;
        return pack != null && pack.GeneralSlots != null
            && System.Array.Exists(pack.GeneralSlots, item => item != null && item.Type == ItemType.Ammunition && item.HasAmmoRemaining && !item.IsThrown);
    }

    private static bool TryGetKeenEdgeWeaponOptions(CharacterController target, out List<ItemData> weapons, out List<string> labels)
    {
        weapons = new List<ItemData>();
        labels = new List<string>();

        var inventory = target.InventoryComp?.CharacterInventory;
        if (inventory == null)
            return false;

        TryAddKeenEdgeOption(inventory.RightHandSlot, "Right Hand", weapons, labels);
        TryAddKeenEdgeOption(inventory.LeftHandSlot, "Left Hand", weapons, labels);
        TryAddKeenEdgeOption(inventory.HandsSlot, "Hands", weapons, labels);

        if (inventory.GeneralSlots != null)
        {
            for (int i = 0; i < inventory.GeneralSlots.Length; i++)
            {
                ItemData item = inventory.GeneralSlots[i];
                if (item == null) continue;
                TryAddKeenEdgeOption(item, $"Backpack Slot {i + 1}", weapons, labels);
            }
        }

        return weapons.Count > 0;
    }

    /// <summary>
    /// Keen Edge affects only a piercing or slashing weapon (PHB p.246): the weapon's damage type names one of them. The
    /// PC picker and the AI's choice (AiCastChoiceHeuristics.ChooseWeapon) use this one test.
    /// </summary>
    internal static bool IsKeenEdgeWeapon(ItemData item)
    {
        if (item == null || !item.IsWeapon)
            return false;
        string dmgType = item.DamageType != null ? item.DamageType.ToLowerInvariant() : "";
        return dmgType.Contains("slashing") || dmgType.Contains("piercing");
    }

    private static void TryAddKeenEdgeOption(ItemData item, string locationLabel, List<ItemData> weapons, List<string> labels)
    {
        if (item == null || !item.IsWeapon || weapons == null || labels == null)
            return;

        if (!IsKeenEdgeWeapon(item))
            return;

        int currentThreat = item.CritThreatMin > 0 ? item.CritThreatMin : 20;
        weapons.Add(item);
        labels.Add($"{item.Name} ({locationLabel}, threat {currentThreat}-20)");
    }

    private bool TryApplyKeenEdgeToPendingItem(CharacterController caster, CharacterController target, SpellData spell)
    {
        if (!IsKeenEdgeSpell(spell))
            return false;

        // ── Ammo path: enchant up to 50 projectiles (like Flame Arrow) ──
        if (_pendingKeenEdgeIsAmmo)
            return TryApplyKeenEdgeToAmmo(caster, spell);

        ItemData weapon = _pendingKeenEdgeItem;

        if (weapon == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Keen Edge failed: no weapon selected."));
            return true;
        }

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int rounds = Mathf.Max(1, ActiveSpellEffect.CalculateDurationRounds(spell, casterLevel));
        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name;

        // Calculate threat range doubling: the "threat range" is (21 - CritThreatMin).
        // E.g. 19-20 = range 2, doubled = range 4, new min = 17.
        // E.g. 20 = range 1, doubled = range 2, new min = 19.
        int baseThreatMin = weapon.CritThreatMin > 0 ? weapon.CritThreatMin : 20;
        int threatRange = 21 - baseThreatMin; // how many values threaten (e.g. 2 for 19-20)
        int doubledRange = threatRange * 2;
        int newThreatMin = 21 - doubledRange;
        int critModifier = newThreatMin - baseThreatMin; // negative number to lower the min

        var effect = new ItemSpellEffect(spell.SpellId, spell.Name, casterName, casterLevel, rounds)
        {
            CritThreatRangeModifier = critModifier
        };

        weapon.AddOrReplaceItemSpellEffect(effect);

        string recipientName = target != null && target.Stats != null ? target.Stats.CharacterName : "target";
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🗡", $"{spell.Name} sharpens {PartyLog.Who(target, recipientName)}'s {weapon.Name}: threat range doubled to {newThreatMin}-20 [{effect.GetDurationDisplayString()}]."));
        Debug.Log($"[GameManager] Keen Edge: {weapon.Name} threat {baseThreatMin}-20 → {newThreatMin}-20 (modifier {critModifier}), CL {casterLevel}");

        UpdateAllStatsUI();
        return true;
    }

    /// <summary>
    /// Keen Edge ammo path: enchant up to 50 projectiles in the caster's inventory with
    /// doubled threat range, mirroring the Flame Arrow pattern.
    /// Excludes versatile throwing weapons (same as Flame Arrow).
    /// </summary>
    private bool TryApplyKeenEdgeToAmmo(CharacterController caster, SpellData spell)
    {
        if (caster == null || caster.Stats == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Keen Edge failed: no caster."));
            return true;
        }

        var inventory = Combat_GetCharacterInventory(caster);
        if (inventory == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(caster)} has no inventory for Keen Edge."));
            return true;
        }

        // Find all ammunition stacks (exclude versatile throwing weapons, same as Flame Arrow)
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
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(caster)} has no projectiles in inventory to enchant with Keen Edge."));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string casterName = caster.Stats.CharacterName;

        int totalEnchanted = 0;
        int maxProjectiles = 50;

        // Ammo base threat is 20/x2 → doubled to 19-20 → modifier = -1
        // (Most ammunition has 20/x2 crit profile)
        int baseThreatMin = 20;
        int threatRange = 21 - baseThreatMin; // 1
        int doubledRange = threatRange * 2;   // 2
        int newThreatMin = 21 - doubledRange; // 19
        int critModifier = newThreatMin - baseThreatMin; // -1

        foreach (var ammo in ammoStacks)
        {
            if (totalEnchanted >= maxProjectiles)
                break;

            // Use ammo-specific threat range if it has one
            int ammoBaseThreat = ammo.CritThreatMin > 0 ? ammo.CritThreatMin : 20;
            int ammoThreatRange = 21 - ammoBaseThreat;
            int ammoDoubledRange = ammoThreatRange * 2;
            int ammoNewThreatMin = 21 - ammoDoubledRange;
            int ammoCritModifier = ammoNewThreatMin - ammoBaseThreat;

            int toEnchant = Mathf.Min(ammo.Quantity, maxProjectiles - totalEnchanted);

            var effect = new ItemSpellEffect(spell.SpellId, spell.Name, casterName, casterLevel, durationRounds)
            {
                CritThreatRangeModifier = ammoCritModifier,
                EnchantedAmmoRemaining = toEnchant
            };

            ammo.AddOrReplaceItemSpellEffect(effect);
            totalEnchanted += toEnchant;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🗡", $"{PartyLog.Who(caster, casterName)} casts Keen Edge — {totalEnchanted} projectiles now have doubled threat range (19-20) [{durationRounds} rounds]."));
        Debug.Log($"[GameManager] Keen Edge (Ammo): {casterName} enchanted {totalEnchanted} projectiles with doubled threat range, CL {casterLevel}, {durationRounds} rounds");

        UpdateAllStatsUI();
        return true;
    }

}
