using System.Collections.Generic;

/// <summary>
/// What a won fight leaves on a party member, and what it does not (gameplay loop step 28; GameManager.RunAftermath). The rules
/// read no controllability and touch only the creature they are given and the grapples and feints it shares with others.
/// </summary>
public static class FightAftermath
{
    /// <summary>
    /// Ends on <paramref name="creature"/> what lasts only as long as the fight: rage and the fatigue after it (PHB p.25),
    /// declared attacks, shut eyes, grapples and feints, concentration, the states of <see cref="LastingEffects"/> and the hold
    /// of areas that stay behind. Everything else goes on: wounds, spells, harm with rounds left, what must be cured. No time
    /// passes here, and nothing here may assume how long it is to the next fight (W10).
    /// </summary>
    public static void EndFightStates(GameManager gm, CharacterController creature)
    {
        CharacterStats stats = creature.Stats;
        if (stats.IsRaging)
            stats.DeactivateRage();
        stats.IsFatigued = false; // only a rage sets it: the fatigue ends with the encounter

        stats.DeclaredSmite = SmiteSource.None; // the day's use stays spent
        stats.DestructionSmiteActive = false;
        stats.StunningFistDeclared = false;

        creature.RestoreShieldBonusAfterShieldBash();
        GazeRules.ClearStance(creature, gm);
        creature.ReleaseLinksOnLeavingPlay("the fight is over"); // grapples (CMB-038) and feints
        // Nobody asks the player yet whether the caster goes on concentrating (R14); "+N rounds" run their tail (PHB p.176).
        gm.EndConcentrationVoluntarily(creature, "the fight is over");

        EndConditions(gm, creature);
        EndAreaEffects(creature);
    }

    /// <summary>Ends the conditions of <paramref name="creature"/> that go with the fight (<see cref="LastingEffects.FateOf"/>).</summary>
    public static void EndConditions(GameManager gm, CharacterController creature)
    {
        bool wasHelpless = creature.HasCondition(CombatConditionType.Helpless);
        foreach (StatusEffect condition in new List<StatusEffect>(creature.GetActiveConditions()))
        {
            if (condition != null && LastingEffects.FateOf(creature, condition) == ConditionFate.EndsWithFight)
                gm.RemoveCondition(creature, condition.Type);
        }

        // The engulf's endless helplessness stood in for that of a sleep or a paralysis, which runs on.
        if (!wasHelpless || creature.HasCondition(CombatConditionType.Helpless))
            return;
        StatusEffect driver = creature.GetActiveConditions().Find(e => e != null
            && (e.Type == CombatConditionType.Unconscious || e.Type == CombatConditionType.Paralyzed));
        if (driver != null)
            gm.ApplyCondition(creature, CombatConditionType.Helpless, driver.RemainingRounds, sourceNameOverride: driver.SourceName);
    }

    /// <summary>The concealment of a fog and the like: whoever leaves the area is no longer subject to it (PHB p.176).</summary>
    private static void EndAreaEffects(CharacterController creature)
    {
        StatusEffectManager effects = creature.StatusEffectManager;
        if (effects == null)
            return;
        foreach (ActiveSpellEffect effect in new List<ActiveSpellEffect>(effects.ActiveEffects))
        {
            if (effect != null && !ReferenceEquals(effect.SourceAreaEffect, null))
                effects.RemoveEffect(effect);
        }
    }

    /// <summary>
    /// Loads every crossbow <paramref name="creature"/> carries and has a bolt for (CMB-343): it takes a move or a full-round
    /// action (PHB p.115), and at least a minute passes before the next fight (R11). A comrade does it for one who cannot.
    /// </summary>
    public static void LoadCrossbows(CharacterController creature)
    {
        Inventory inventory = creature.InventoryComp?.CharacterInventory;
        if (inventory == null)
            return;
        foreach (ItemData item in ItemsOf(inventory))
        {
            if (item.RequiresReload && !item.IsLoaded && (item.RequiresAmmoType == AmmunitionType.None || inventory.HasAmmo(item.RequiresAmmoType)))
                creature.ReloadWeapon(item);
        }
    }

    /// <summary>Everything worn, held and packed; a two-handed weapon may come twice.</summary>
    public static IEnumerable<ItemData> ItemsOf(Inventory inventory)
    {
        foreach (EquipSlot slot in Inventory.AllEquipmentSlots)
        {
            ItemData worn = inventory.GetEquipped(slot);
            if (worn != null)
                yield return worn;
        }
        for (int i = 0; inventory.GeneralSlots != null && i < inventory.GeneralSlots.Length; i++)
        {
            if (inventory.GeneralSlots[i] != null)
                yield return inventory.GeneralSlots[i];
        }
    }
}
