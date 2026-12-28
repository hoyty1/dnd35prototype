// ============================================================================
// D&D 3.5e Item Creation Feats - Crafting Executor
// Executes validated crafting projects: deducts costs, creates items
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Executes a validated CraftingProject: deducts gold and XP, advances time,
/// and creates/upgrades the crafted item. Atomic operation — either fully succeeds
/// or fully fails with no partial deductions.
/// </summary>
public static class CraftingExecutor
{
    /// <summary>Appended in debug mode to the id of a stackable crafted item (a brewed potion), so a free debug item
    /// never merges into a stack the party paid for.</summary>
    public const string DebugIdSuffix = "_debug";

    /// <summary>Result of a crafting execution.</summary>
    public struct CraftingResult
    {
        public bool Success;
        public string Message;
        public ItemData CraftedItem;
        public int GoldSpent;
        public int XPSpent;
        public int DaysElapsed;
    }

    /// <summary>
    /// Execute a validated crafting project. The project must have IsValid == true.
    /// In debug mode, skips cost deductions and prefixes item name with "[DEBUG]".
    /// </summary>
    public static CraftingResult Execute(CraftingProject project, Inventory targetInventory)
    {
        var result = new CraftingResult();
        bool debugMode = CraftingValidator.DebugMode;

        // ============================== PRE-FLIGHT ==============================
        if (project == null || !project.IsValid)
        {
            result.Message = project?.ValidationError ?? "Invalid crafting project.";
            return result;
        }

        if (project.Crafter == null && !debugMode)
        {
            result.Message = "No crafter assigned to project.";
            return result;
        }

        var crafter = project.Crafter;
        var def = project.Definition;
        // The purse that pays, and that gets the money back when nothing is made (PurseOf; null in debug without a crafter).
        Purse purse = PurseOf.Of(crafter);
        long costCp = project.GoldCost * (long)Purse.CpPerGp;

        // ============================== RESOURCE CHECKS (skip in debug) ==============================
        if (!debugMode)
        {
            // Re-verify resources haven't changed since validation
            if (purse.Copper < costCp)
            {
                result.Message = $"Insufficient gold ({purse.WholeGp:N0}/{project.GoldCost:N0} gp).";
                return result;
            }

            if (project.XPCost > crafter.MaxSpendableXP())
            {
                result.Message = $"Insufficient spendable XP ({crafter.MaxSpendableXP():N0}/{project.XPCost:N0}).";
                return result;
            }
        }

        // ============================== DEDUCT COSTS (skip in debug) ==============================
        if (!debugMode)
        {
            if (!purse.TrySpend(costCp))
            {
                result.Message = "Failed to deduct gold cost.";
                return result;
            }
            Debug.Log($"[Crafting] {crafter.CharacterName} spent {project.GoldCost} gp on crafting materials. Left in the purse: {Purse.Format(purse.Copper)}");

            if (!crafter.SpendXP(project.XPCost))
            {
                purse.Add(costCp);
                result.Message = "Failed to deduct XP cost (would lose level). Gold refunded.";
                return result;
            }
        }

        // ============================== CREATE/UPGRADE ITEM ==============================
        ItemData craftedItem = null;

        if (def.IsUpgrade && project.UpgradeTargetItem != null)
        {
            craftedItem = ApplyEnhancementUpgrade(project.UpgradeTargetItem, def);
        }
        else if (def.IsDynamic)
        {
            // Pass full project so metamagic scroll data flows through
            craftedItem = CreateDynamicItem(def, project.ItemCasterLevel, project);
        }
        else
        {
            craftedItem = ItemDatabase.CloneItem(def.ItemId);
        }

        if (craftedItem == null)
        {
            if (!debugMode)
            {
                // Roll back all costs
                purse.Add(costCp);
                crafter.ExperiencePoints += project.XPCost;
            }
            result.Message = $"Failed to create item '{def.DisplayName}'. Costs refunded.";
            Debug.LogError($"[CraftingExecutor] Failed to create item '{def.ItemId}'");
            return result;
        }

        // ============================== DEBUG PREFIX ==============================
        if (debugMode)
        {
            craftedItem.Name = "[DEBUG] " + craftedItem.Name;
            // Inventory.AddItem merges stacks by id: keep debug-brewed potions out of stacks the party paid for.
            if (craftedItem.IsStackable && def.IsDynamic && !def.IsUpgrade && !string.IsNullOrEmpty(craftedItem.Id))
                craftedItem.Id += DebugIdSuffix;
        }

        // ============================== ADD TO INVENTORY ==============================
        if (!def.IsUpgrade && targetInventory != null)
        {
            targetInventory.AddItem(craftedItem);
        }

        // ============================== TIME ADVANCEMENT (skip in debug) ==============================
        if (!debugMode)
        {
            AdvanceTime(project.CraftingDays);
        }

        // ============================== SUCCESS ==============================
        result.Success = true;
        result.CraftedItem = craftedItem;
        result.GoldSpent = debugMode ? 0 : project.GoldCost;
        result.XPSpent = debugMode ? 0 : project.XPCost;
        result.DaysElapsed = debugMode ? 0 : project.CraftingDays;

        if (debugMode)
        {
            result.Message = $"[DEBUG] Instantly created {craftedItem.Name} (no cost).";
            Debug.Log($"[CraftingExecutor] 🔧 DEBUG created {craftedItem.Name}");
        }
        else
        {
            string scrollNote = project.ScrollCostGp > 0
                ? $" (includes {project.ScrollCostGp:N0} gp for scrolls)"
                : "";
            result.Message = $"Successfully crafted {craftedItem.Name}! ({project.GoldCost:N0} gp{scrollNote}, {project.XPCost:N0} XP, {project.CraftingDays} day{(project.CraftingDays != 1 ? "s" : "")})";

            Debug.Log($"[CraftingExecutor] ✅ {crafter.CharacterName} crafted {craftedItem.Name}. " +
                $"Gold: -{project.GoldCost} (scrolls: {project.ScrollCostGp}), XP: -{project.XPCost}, Days: {project.CraftingDays}");
        }

        return result;
    }

    // ============================== DYNAMIC ITEM CREATION ==============================

    private static ItemData CreateDynamicItem(CraftableItemDefinition def, int casterLevel)
    {
        return CreateDynamicItem(def, casterLevel, null);
    }

    /// <summary>
    /// Create a dynamic item (scroll/potion/wand) with optional metamagic project data.
    /// </summary>
    private static ItemData CreateDynamicItem(CraftableItemDefinition def, int casterLevel, CraftingProject project)
    {
        if (string.IsNullOrEmpty(def.DynamicSpellId)) return null;

        var spell = SpellDatabase.GetSpell(def.DynamicSpellId);
        if (spell == null)
        {
            Debug.LogWarning($"[CraftingExecutor] Spell '{def.DynamicSpellId}' not found for dynamic item creation.");
            return null;
        }

        switch (def.RequiredFeat)
        {
            case CraftingFeatType.ScribeScroll:
                // The scroll's type and DC follow the scribe's class (DMG p.238) and the magic-item DC rule
                // (CraftedScrollSaveDC, DMG p.214), never the crafter's own DC (ITM-008).
                CharacterStats scribe = project != null ? project.Crafter : null;
                if (project != null && project.ScrollMetamagicFeats != null && project.ScrollMetamagicFeats.Count > 0)
                    return CreateScroll(spell, casterLevel, project.ScrollMetamagicFeats,
                        project.ScrollEffectiveSpellLevel, project.ScrollHeightenToLevel, scribe);
                return CreateScroll(spell, casterLevel, null, 0, -1, scribe);

            case CraftingFeatType.BrewPotion:
                return CreatePotion(spell, casterLevel);

            case CraftingFeatType.CraftWand:
                // Pass metamagic data from project if available
                if (project != null && project.WandMetamagicFeats != null && project.WandMetamagicFeats.Count > 0)
                    return CreateWand(spell, casterLevel, project.WandMetamagicFeats,
                        project.WandEffectiveSpellLevel, project.WandSavedDC,
                        project.WandHeightenToLevel);
                return CreateWand(spell, casterLevel);

            default:
                Debug.LogWarning($"[CraftingExecutor] Dynamic creation not supported for feat type {def.RequiredFeat}.");
                return null;
        }
    }

    /// <summary>
    /// The class a crafted scroll is scribed as: the scribe's casting class whose list (or domain) has the spell, as
    /// <see cref="SpellSaveDCRules.ResolveCastingClass"/> picks it (the highest such class level). DMG p.238: the type of
    /// scroll a character creates is set by his or her class. Null when there is no scribe (debug crafting) or none of
    /// its classes can cast the spell; the scroll then takes the class lists (<see cref="ScrollData.DefaultItemSaveDC"/>).
    /// A multiclass scribe cannot yet choose the class (ITM-079).
    /// </summary>
    public static string CraftedScrollClass(SpellData spell, CharacterStats scribe)
    {
        if (spell == null || scribe == null)
            return null;
        string cls = SpellSaveDCRules.ResolveCastingClass(scribe, spell);
        return SpellSaveDCRules.GetClassSpellLevel(spell, cls) >= 0 ? cls : null;
    }

    /// <summary>True when the crafted scroll is arcane: the scribe's class is arcane (DMG p.238), else the class lists.</summary>
    public static bool CraftedScrollIsArcane(SpellData spell, CharacterStats scribe)
    {
        string cls = CraftedScrollClass(spell, scribe);
        return cls != null ? SpellSaveDCRules.IsArcaneClass(cls) : IsArcaneSpell(spell);
    }

    /// <summary>
    /// The save DC baked into a crafted scroll: the magic-item DC of DMG p.214 (10 + the spell level + the modifier of
    /// the minimum ability score needed to cast that level) at <see cref="CraftedScrollDCLevel"/>. Never the crafter's
    /// own spell DC: owner ruling 2026-10-11 (ITM-008).
    /// </summary>
    public static int CraftedScrollSaveDC(SpellData spell, CharacterStats scribe, int heightenToLevel = -1)
    {
        if (spell == null)
            return 0;
        return SpellSaveDCRules.ForMagicItem(CraftedScrollDCLevel(spell, scribe, heightenToLevel));
    }

    /// <summary>
    /// The spell level <see cref="CraftedScrollSaveDC"/> uses: the spell's level for the class the scroll is scribed as
    /// (<see cref="CraftedScrollClass"/>; DMG p.238-239, the level for the character who scribed it), or, without one,
    /// the level on the scroll's arcane or divine list as <see cref="ScrollData.DefaultItemSaveDC"/>; raised to the
    /// heightened level (<paramref name="heightenToLevel"/>, -1 when not heightened) when that is higher.
    /// </summary>
    public static int CraftedScrollDCLevel(SpellData spell, CharacterStats scribe, int heightenToLevel = -1)
    {
        if (spell == null)
            return 0;
        string cls = CraftedScrollClass(spell, scribe);
        int level = cls != null
            ? SpellSaveDCRules.GetClassSpellLevel(spell, cls)
            : SpellSaveDCRules.GetItemSpellLevel(spell, IsArcaneSpell(spell));
        return heightenToLevel > level ? heightenToLevel : level;
    }

    /// <summary>
    /// Create a scroll with optional metamagic feats and effective spell level. Its type follows the scribe's class
    /// and its save DC is <see cref="CraftedScrollSaveDC"/> (DMG p.214, p.238; ITM-008).
    /// </summary>
    private static ItemData CreateScroll(SpellData spell, int casterLevel,
        List<MetamagicFeatId> metamagicFeats, int effectiveSpellLevel,
        int heightenToLevel, CharacterStats scribe)
    {
        bool isArcane = CraftedScrollIsArcane(spell, scribe);
        int savedDC = CraftedScrollSaveDC(spell, scribe, heightenToLevel);
        bool hasMetamagic = metamagicFeats != null && metamagicFeats.Count > 0;
        int baseLevel = spell.SpellLevel;
        int effLevel = hasMetamagic ? effectiveSpellLevel : baseLevel;

        // Build metamagic name prefix (e.g., "Empowered+Maximized")
        string metamagicPrefix = "";
        if (hasMetamagic)
        {
            var adjectives = new List<string>();
            foreach (var mm in metamagicFeats)
                adjectives.Add(MetamagicData.GetAdjective(mm));
            metamagicPrefix = string.Join(" ", adjectives) + " ";
        }

        string scrollName = $"Scroll of {metamagicPrefix}{spell.Name}";
        int marketPrice = CraftingCostCalculator.ScrollMarketPrice(effLevel, casterLevel);

        // Build description with metamagic info
        string desc = $"A spell scroll containing {metamagicPrefix}{spell.Name} (CL {casterLevel}).";
        if (hasMetamagic)
        {
            desc += $"\nMetamagic: {string.Join(", ", metamagicPrefix.Trim())}";
            desc += $"\nBase Spell Level: {baseLevel} → Effective Level: {effLevel}";
        }
        desc += $"\nSave DC: {savedDC} (magic item, DMG p.214)";
        desc += "\n" + spell.Description;

        // Unified scroll data — single source of truth
        ScrollData scrollData = ScrollData.Create(
            spell, casterLevel, isArcane, marketPrice,
            hasMetamagic ? metamagicFeats : null, effLevel, savedDC, heightenToLevel);

        var scroll = new ItemData
        {
            Id = $"crafted_scroll_{spell.SpellId}_{System.Guid.NewGuid():N}",
            Name = scrollName,
            Description = desc,
            Type = ItemType.Consumable,
            Slot = EquipSlot.None,
            IsScroll = true,
            ScrollType = isArcane ? "Arcane" : "Divine",
            ScrollSpellLevel = baseLevel,
            ScrollEffectiveSpellLevel = effLevel,
            ScrollSavedDC = savedDC,
            ScrollMetamagicFeats = hasMetamagic ? new List<MetamagicFeatId>(metamagicFeats) : null,
            ConsumableEffect = ConsumableEffectType.SpellEffect,
            ConsumableSpellName = spell.SpellId,
            ConsumableMinimumCasterLevel = casterLevel,
            BasePriceGp = marketPrice,
            Scroll = scrollData
        };

        Debug.Log($"[CraftingExecutor] Created scroll: {scroll.Name} (CL {casterLevel}, {scroll.ScrollType}" +
            (hasMetamagic ? $", Eff.Lv {effLevel}" : "") + $", DC {savedDC})");
        return scroll;
    }

    /// <summary>
    /// A brewed potion, built by <see cref="PotionFactory.BuildPotion"/> exactly as a store potion is, so it is drunk
    /// through the same consumable path (healing spells as HealHP dice at the potion's caster level, others as a spell
    /// effect on the drinker; DMG p.229) and stacks with potions brewed of the same spell at the same caster level
    /// (ITM-002). Its price is the one the crafter paid for: spell level x caster level x 50 gp (PHB p.89). A brewed
    /// potion identical to the store's potion of that spell (same effect, caster level, spell level and price) takes
    /// the store id, so the two stack. The spell level is SpellData.SpellLevel, not the level on the brewer's class
    /// list (ITM-079), and the caster level is the workshop's minimum (no choice yet; ITM-079).
    /// </summary>
    private static ItemData CreatePotion(SpellData spell, int casterLevel)
    {
        int cl = Mathf.Max(1, casterLevel);
        int spellLevel = spell.SpellLevel;
        ItemData potion = PotionFactory.BuildPotion(spell, CraftedPotionId(spell.SpellId, cl), spellLevel, cl,
            CraftingCostCalculator.PotionMarketPrice(spellLevel, cl));
        if (potion != null && MatchesStorePotion(potion, spell.SpellId))
            potion.Id = PotionFactory.GeneratePotionId(spell.SpellId);

        Debug.Log($"[CraftingExecutor] Created potion: {potion?.Name} (CL {cl}, {potion?.ConsumableEffect}, id {potion?.Id})");
        return potion;
    }

    /// <summary>The item id of a brewed potion that differs from the store's: one per spell and caster level, so
    /// equal brewed potions stack.</summary>
    public static string CraftedPotionId(string spellId, int casterLevel)
    {
        string normalizedSpell = (spellId ?? "unknown").Trim().ToLowerInvariant().Replace(" ", "_");
        return $"crafted_potion_{normalizedSpell}_cl{Mathf.Max(1, casterLevel)}";
    }

    /// <summary>Whether <paramref name="potion"/> is the same item as the store's factory potion of
    /// <paramref name="spellId"/> (effect, linked spell, caster level, spell level and price), so it may share its id.</summary>
    public static bool MatchesStorePotion(ItemData potion, string spellId)
    {
        if (potion == null)
            return false;
        string storeId = PotionFactory.GeneratePotionId(spellId);
        if (!ItemDatabase.HasItem(storeId))
            return false;
        ItemData store = ItemDatabase.GetItem(storeId);
        return store != null && store.IsPotion
               && store.ConsumableEffect == potion.ConsumableEffect
               && store.ConsumableSpellName == potion.ConsumableSpellName
               && store.ConsumableMinimumCasterLevel == potion.ConsumableMinimumCasterLevel
               && store.PotionSpellLevel == potion.PotionSpellLevel
               && store.BasePriceGp == potion.BasePriceGp
               && store.HealDiceCount == potion.HealDiceCount && store.HealDiceSides == potion.HealDiceSides
               && store.HealBonus == potion.HealBonus && store.HealAmount == potion.HealAmount;
    }

    private static ItemData CreateWand(SpellData spell, int casterLevel)
    {
        return CreateWand(spell, casterLevel, null, 0, 0, -1);
    }

    /// <summary>
    /// Create a wand with optional metamagic feats, saved DC, and effective spell level.
    /// </summary>
    private static ItemData CreateWand(SpellData spell, int casterLevel,
        List<MetamagicFeatId> metamagicFeats, int effectiveSpellLevel,
        int savedDC, int heightenToLevel)
    {
        bool hasMetamagic = metamagicFeats != null && metamagicFeats.Count > 0;
        int effLevel = hasMetamagic && effectiveSpellLevel > 0 ? effectiveSpellLevel : spell.SpellLevel;
        int priceGp = CraftingCostCalculator.WandMarketPrice(effLevel, casterLevel);
        bool isArcane = IsArcaneSpell(spell);

        // Calculate DC using DMG wand formula if not provided
        int dcLevel = (heightenToLevel > spell.SpellLevel) ? heightenToLevel : spell.SpellLevel;
        int dc = savedDC > 0 ? savedDC : SpellSaveDCRules.ForMagicItem(dcLevel);

        // Create unified WandData
        WandData wandData = WandData.Create(
            spell, casterLevel, isArcane, priceGp,
            metamagicFeats, effLevel, dc, heightenToLevel);

        string mmLabel = hasMetamagic ? " (metamagic)" : "";
        var wand = new ItemData
        {
            Id = $"crafted_wand_{spell.SpellId}_{System.Guid.NewGuid():N}",
            Name = $"Wand of {spell.Name}{mmLabel}",
            Description = $"A magic wand of {spell.Name} (CL {casterLevel}, {CraftingConstants.WandMaxCharges} charges). " + spell.Description,
            Type = ItemType.Consumable,
            Slot = EquipSlot.None,
            IsWand = true,
            WandSpellId = spell.SpellId,
            WandCasterLevel = casterLevel,
            WandSpellLevel = spell.SpellLevel,
            CurrentCharges = CraftingConstants.WandMaxCharges,
            MaxCharges = CraftingConstants.WandMaxCharges,
            ConsumableSpellName = spell.SpellId,
            ConsumableMinimumCasterLevel = casterLevel,
            ConsumableEffect = ConsumableEffectType.SpellEffect,
            BasePriceGp = priceGp,
            Wand = wandData,
            IsStackable = false,
            MaxStackSize = 1,
            StackCount = 1
        };

        Debug.Log($"[CraftingExecutor] Created wand: {wand.Name} (CL {casterLevel}, {wand.CurrentCharges} charges, DC {dc})");
        return wand;
    }

    // ============================== ENHANCEMENT UPGRADE ==============================

    private static ItemData ApplyEnhancementUpgrade(ItemData item, CraftableItemDefinition def)
    {
        int targetBonus = def.EnhancementTier;
        int oldBonus = item.ResolveEnhancementBonus();

        item.EnhancementBonus = targetBonus;
        item.enhancementBonus = targetBonus;
        item.CountsAsMagicForBypass = true;
        item.IsMasterwork = true; // Enhanced items are always masterwork

        // Update name to reflect new enhancement
        string baseName = item.Name;
        // Remove old enhancement prefix if present
        if (baseName.StartsWith("+"))
        {
            int spaceIdx = baseName.IndexOf(' ');
            if (spaceIdx > 0)
                baseName = baseName.Substring(spaceIdx + 1);
        }
        else if (baseName.StartsWith("Masterwork "))
        {
            baseName = baseName.Substring("Masterwork ".Length);
        }

        item.Name = $"+{targetBonus} {baseName}";

        // Recalculate price
        if (def.IsWeaponEnhancement)
            item.BasePriceGp = CraftingCostCalculator.WeaponEnhancementMarketPrice(targetBonus);
        else
            item.BasePriceGp = CraftingCostCalculator.ArmorEnhancementMarketPrice(targetBonus);

        Debug.Log($"[CraftingExecutor] Enhanced item: +{oldBonus} → +{targetBonus} {baseName}");
        return item;
    }

    // ============================== TIME ADVANCEMENT ==============================

    private static void AdvanceTime(int days)
    {
        // Time advancement is abstracted. In a full implementation this would
        // integrate with a calendar/rest system. For now, we log the elapsed time
        // and any consumers (e.g., daily-use items) can query the advancement.
        if (days > 0)
        {
            Debug.Log($"[CraftingExecutor] ⏰ {days} day{(days != 1 ? "s" : "")} of crafting time elapsed.");

            // Signal time advancement to any registered listeners
            CraftingTimeTracker.AdvanceDays(days);
        }
    }

    // ============================== HELPERS ==============================

    private static bool IsArcaneSpell(SpellData spell)
    {
        if (spell == null || spell.AvailableFor == null) return true; // Default to arcane

        string[] arcaneCasters = { "Wizard", "Sorcerer", "Bard" };
        foreach (var avail in spell.AvailableFor)
        {
            if (avail == null) continue;
            foreach (string cls in arcaneCasters)
            {
                if (avail.MatchesClass(cls))
                    return true;
            }
        }

        return false;
    }
}
