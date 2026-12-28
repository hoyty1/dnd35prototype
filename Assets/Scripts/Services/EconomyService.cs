using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Centralized economy service managing gold transactions, party stash, store interactions,
/// and buy/sell price calculations. Extracted from GameManager as a TEMPLATE example
/// for the service extraction pattern used in this project.
///
/// PATTERN NOTES (for future service extractions):
/// 1. The service is a MonoBehaviour attached to the GameManager GameObject.
/// 2. Initialize() is called by GameManager after Awake(), passing required dependencies.
/// 3. The gold and the stash are the campaign's (GameManager.Campaign); the service is the way to change them.
/// 4. GameManager delegates economy operations to this service but retains coordination logic.
/// 5. Events (OnGoldChanged) allow UI and other systems to react without tight coupling.
/// </summary>
public class EconomyService : MonoBehaviour
{
    // ==================== STATE ====================

    /// <summary>GameManager.Campaign since <see cref="Initialize"/>; a service without a GameManager (unit tests) keeps its own.</summary>
    private CampaignState _campaign = new CampaignState();
    /// <summary>The purse whose changes this service tells on (<see cref="OnGoldChanged"/>).</summary>
    private Purse _heard;

    // Cached references set during Initialize().
    private GameManager _gameManager;
    private Func<CombatUI> _combatUIProvider;

    // ==================== EVENTS ====================

    /// <summary>Fired whenever the party's purse changes, whoever paid from it (step 16). Payload = the new total in whole gp.</summary>
    public event Action<int> OnGoldChanged;

    // ==================== PROPERTIES ====================

    /// <summary>
    /// The whole gold pieces in the party's purse, rounded down (CampaignState.Purse counts copper). Setting it makes the
    /// purse exactly that much, silver and copper gone: to buy or earn, use <see cref="SpendGold"/> and <see cref="AddGold"/>.
    /// </summary>
    public int PartyGold
    {
        get => _campaign.Purse.WholeGp;
        set
        {
            long copper = Mathf.Max(0, value) * (long)Purse.CpPerGp;
            if (_campaign.Purse.Copper == copper)
                return;

            _campaign.Purse.SetTo(copper);
            Debug.Log($"[Economy][Gold] Party gold is now {PartyGold} gp");
        }
    }

    /// <summary>Shared party stash (session-only for now).</summary>
    public PartyStash PartyStash
    {
        get => _campaign.Stash;
        set => _campaign.Stash = value;
    }

    // ==================== LIFECYCLE ====================

    /// <summary>
    /// Called by GameManager after Awake to inject dependencies.
    /// Follow this pattern when creating new services.
    /// </summary>
    public void Initialize(GameManager gameManager, Func<CombatUI> combatUIProvider, int startingGold = 1000)
    {
        _gameManager = gameManager;
        _combatUIProvider = combatUIProvider;
        if (_heard != null)
            _heard.Changed -= TellGoldChanged;
        _campaign = gameManager != null ? gameManager.Campaign : new CampaignState();
        _campaign.StartingGold = startingGold;
        _campaign.Purse.SetTo(startingGold * (long)Purse.CpPerGp);
        _campaign.NewStash();
        _heard = _campaign.Purse;
        _heard.Changed += TellGoldChanged;

        Debug.Log($"[Economy] EconomyService initialized | startingGold={startingGold}");
    }

    private void TellGoldChanged() => OnGoldChanged?.Invoke(PartyGold);

    private void OnDestroy()
    {
        if (_heard != null)
            _heard.Changed -= TellGoldChanged;
    }

    /// <summary>Clean up on destruction or combat end.</summary>
    public void Cleanup()
    {
        // Nothing to clean up currently, but follow the pattern.
        Debug.Log("[Economy] EconomyService cleaned up");
    }

    // ==================== GOLD TRANSACTIONS ====================

    /// <summary>
    /// Attempt to spend gold. Returns true if the party had enough gold.
    /// </summary>
    public bool SpendGold(int amount)
    {
        if (amount <= 0)
            return true;

        if (_campaign.Purse.TrySpend(amount * (long)Purse.CpPerGp))
        {
            Debug.Log($"[Economy][Gold] Spent {amount} gp. Remaining: {PartyGold} gp");
            return true;
        }

        Debug.LogWarning($"[Economy][Gold] Not enough gold! Need {amount} gp, have {PartyGold} gp");
        return false;
    }

    /// <summary>
    /// Add gold to party treasury.
    /// </summary>
    public void AddGold(int amount)
    {
        if (amount <= 0)
            return;

        _campaign.Purse.Add(amount * (long)Purse.CpPerGp);
        Debug.Log($"[Economy][Gold] Gained {amount} gp. Total: {PartyGold} gp");
    }

    /// <summary>
    /// Check whether the party can afford a given amount.
    /// </summary>
    public bool CanAfford(int amount)
    {
        return amount <= 0 || PartyGold >= amount;
    }

    // ==================== PARTY STASH ====================

    /// <summary>
    /// Ensure the party stash is initialized and seeded with defaults if necessary.
    /// </summary>
    public void EnsurePartyStashInitialized()
    {
        _campaign.EnsureStash();
    }

    /// <summary>
    /// Unlock the stash (typically when outside combat or in pre-combat menus).
    /// </summary>
    public void UnlockStash()
    {
        EnsurePartyStashInitialized();
        PartyStash?.Unlock();
    }

    /// <summary>
    /// Lock the stash (typically when combat starts).
    /// </summary>
    public void LockStash()
    {
        PartyStash?.Lock();
    }

    // ==================== STORE / MERCHANT ====================

    /// <summary>
    /// Ensure the StoreInventory singleton component exists on the GameManager object.
    /// </summary>
    public StoreInventory EnsureStoreInventoryInitialized()
    {
        if (_gameManager == null)
        {
            Debug.LogWarning("[Economy] Cannot initialize store: GameManager reference is null.");
            return null;
        }

        StoreInventory storeInventory = StoreInventory.Instance;
        if (storeInventory == null)
            storeInventory = _gameManager.GetComponent<StoreInventory>() ?? _gameManager.gameObject.AddComponent<StoreInventory>();

        return storeInventory;
    }

    // ==================== BUY / SELL PRICE CALCULATIONS ====================

    /// <summary>
    /// Calculate the buy price for an item (full base price).
    /// D&D 3.5e: Items are purchased at full listed price.
    /// </summary>
    public int GetBuyPrice(ItemData item)
    {
        if (item == null)
            return 0;

        return Mathf.Max(0, item.BasePriceGp);
    }

    /// <summary>
    /// Calculate the sell price for an item (half base price, per D&D 3.5e rules).
    /// D&D 3.5e: Items sell for half their listed price.
    /// Wands: sell value is proportional to remaining charges.
    /// </summary>
    public int GetSellPrice(ItemData item)
    {
        return StoreSelling.FloorGp(GetSellValue(item));
    }

    /// <summary>
    /// One unit's unrounded sell value: half the listed (or appraised) price, prorated by charges for a wand
    /// (PHB p.112, DMG p.214; <see cref="StoreSelling.SellValue"/>).
    /// </summary>
    public decimal GetSellValue(ItemData item)
    {
        if (item == null)
            return 0m;

        // Treasure items use appraised value for sell price calculations
        int listed = item.IsTreasureItem && item.IsAppraised && item.AppraisedValueGp > 0
            ? item.AppraisedValueGp
            : item.BasePriceGp;

        return StoreSelling.SellValue(listed, item, 1);
    }

    /// <summary>
    /// Process selling one unit of an item from the stash and add gold: one potion or scroll of a stack
    /// (the rest of the stack stays, ITM-003), or the whole item when it does not stack.
    /// Returns true on success.
    /// </summary>
    public bool SellItem(ItemData item)
    {
        if (item == null)
        {
            Debug.LogWarning("[Economy] Cannot sell null item.");
            return false;
        }

        int sellPrice = GetSellPrice(item);
        bool removed = PartyStash != null && PartyStash.RemoveUnits(item, 1) == 1;

        if (!removed)
        {
            Debug.LogWarning($"[Economy] Failed to remove '{item.Name}' from stash for selling.");
            return false;
        }

        AddGold(sellPrice);
        Debug.Log($"[Economy] Sold '{item.Name}' for {sellPrice} gp");

        CombatUI ui = _combatUIProvider?.Invoke();
        ui?.ShowCombatLog(CombatLogHelper.Special("💰", $"Sold {item.Name} for {sellPrice} gp"));

        return true;
    }

    /// <summary>
    /// Process buying an item from the store: deduct gold and add to stash.
    /// Returns true on success.
    /// </summary>
    public bool BuyItem(ItemData item)
    {
        if (item == null)
        {
            Debug.LogWarning("[Economy] Cannot buy null item.");
            return false;
        }

        int buyPrice = GetBuyPrice(item);

        if (!CanAfford(buyPrice))
        {
            Debug.LogWarning($"[Economy] Cannot afford '{item.Name}' ({buyPrice} gp). Have {PartyGold} gp.");
            CombatUI ui = _combatUIProvider?.Invoke();
            ui?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Not enough gold to buy {item.Name} ({buyPrice} gp)"));
            return false;
        }

        if (!SpendGold(buyPrice))
            return false;

        // Clone item so store retains its copy.
        ItemData purchased = !string.IsNullOrEmpty(item.Id)
            ? ItemDatabase.CloneItem(item.Id)
            : item; // Fallback: use item directly if no ID.
        if (purchased == null)
            purchased = item;
        bool added = PartyStash != null && PartyStash.AddItem(purchased);

        if (!added)
        {
            // Refund if stash is full.
            AddGold(buyPrice);
            Debug.LogWarning($"[Economy] Stash full — refunded {buyPrice} gp for '{item.Name}'.");
            return false;
        }

        Debug.Log($"[Economy] Bought '{item.Name}' for {buyPrice} gp. Remaining: {PartyGold} gp");

        CombatUI ui2 = _combatUIProvider?.Invoke();
        ui2?.ShowCombatLog(CombatLogHelper.Info("", $"🛒 Bought {item.Name} for {buyPrice} gp"));

        return true;
    }

    // ==================== LOOT VALUE HELPERS ====================

    /// <summary>
    /// Calculate total gold value of a list of items (at sell price).
    /// Useful for "Sell All" summaries.
    /// </summary>
    public int CalculateTotalSellValue(IEnumerable<ItemData> items)
    {
        if (items == null)
            return 0;

        // A stack sells per unit, and the whole lot is rounded down once (ITM-003, PHB p.112).
        decimal total = 0m;
        foreach (ItemData item in items)
        {
            if (item != null && !item.IsDestroyed)
                total += GetSellValue(item) * StoreSelling.UnitsIn(item);
        }

        return StoreSelling.FloorGp(total);
    }

    /// <summary>
    /// Award gold from combat loot (e.g., coin drops from enemies).
    /// Logs the award to the combat log.
    /// </summary>
    public void AwardCombatGold(int amount, string source)
    {
        if (amount <= 0)
            return;

        AddGold(amount);
        Debug.Log($"[Economy] Combat gold award: +{amount} gp from {source}");

        CombatUI ui = _combatUIProvider?.Invoke();
        ui?.ShowCombatLog(CombatLogHelper.Special("💰", $"+{amount} gp from {source}"));
    }
}
