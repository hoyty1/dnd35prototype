using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Store catalog + buy/sell pricing. Uses existing ItemDatabase item definitions.
/// </summary>
public class StoreInventory : MonoBehaviour
{
    [Serializable]
    public class StoreItemEntry
    {
        public string ItemId;
        public string Category;
        public int PriceGp;

        public ItemID ItemIDEnum => ItemId.ToItemID();

        public ItemData GetTemplate()
        {
            ItemID parsed = ItemId.ToItemID();
            return parsed == ItemID.None ? ItemDatabase.Get(ItemId) : ItemDatabase.Get(parsed);
        }
    }

    public static StoreInventory Instance { get; private set; }

    private readonly List<StoreItemEntry> _availableItems = new List<StoreItemEntry>();
    private readonly Dictionary<string, int> _priceLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<StoreItemEntry> AllItems => _availableItems;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        ItemDatabase.Init();

        if (_availableItems.Count == 0)
            InitializeStore();
    }

    private void InitializeStore()
    {
        Debug.Log("[Store] Initializing store inventory catalog from ItemDatabase");
        _availableItems.Clear();
        _priceLookup.Clear();

        // Mundane Weapons (PHB p.116-117, Table 7-5). Prices are whole gp: one under 1 gp is rounded to the nearest
        Add(ItemID.WeaponLongsword, "Mundane Weapons", 15);
        Add(ItemID.WeaponGreatsword, "Mundane Weapons", 50);
        Add(ItemID.WeaponBattleaxe, "Mundane Weapons", 10);
        Add(ItemID.WeaponGreataxe, "Mundane Weapons", 20);
        Add(ItemID.WeaponRapier, "Mundane Weapons", 20);
        Add(ItemID.WeaponShortsword, "Mundane Weapons", 10);
        Add(ItemID.WeaponDagger, "Mundane Weapons", 2);
        Add(ItemID.WeaponShortbow, "Mundane Weapons", 30);
        Add(ItemID.WeaponLongbow, "Mundane Weapons", 75);
        Add(ItemID.WeaponCrossbowHeavy, "Mundane Weapons", 50);
        Add(ItemID.WeaponCrossbowLight, "Mundane Weapons", 35);
        Add(ItemID.WeaponMaceHeavy, "Mundane Weapons", 12);
        Add(ItemID.WeaponMaceLight, "Mundane Weapons", 5);
        Add(ItemID.WeaponMorningstar, "Mundane Weapons", 8);
        Add(ItemID.WeaponWarhammer, "Mundane Weapons", 12);
        Add(ItemID.WeaponSpear, "Mundane Weapons", 2);
        Add(ItemID.WeaponJavelin, "Mundane Weapons", 1);
        Add(ItemID.WeaponClub, "Mundane Weapons", 0);
        Add(ItemID.WeaponQuarterstaff, "Mundane Weapons", 0);
        Add(ItemID.WeaponSling, "Mundane Weapons", 0);
        Add(ItemID.WeaponScimitar, "Mundane Weapons", 15);
        Add(ItemID.WeaponFalchion, "Mundane Weapons", 75);
        Add(ItemID.WeaponFlailHeavy, "Mundane Weapons", 15);
        Add(ItemID.WeaponLance, "Mundane Weapons", 10);
        AddExternalItem(ItemIDs.GAUNTLET, "Mundane Weapons", 2);
        AddExternalItem(ItemIDs.SPIKED_GAUNTLET, "Mundane Weapons", 5);
        AddExternalItem(ItemIDs.SICKLE, "Mundane Weapons", 6);
        AddExternalItem(ItemIDs.SHORTSPEAR, "Mundane Weapons", 1);
        AddExternalItem(ItemIDs.LONGSPEAR, "Mundane Weapons", 5);
        AddExternalItem(ItemIDs.DART, "Mundane Weapons", 1); // 5 sp
        AddExternalItem(ItemIDs.HANDAXE, "Mundane Weapons", 6);
        AddExternalItem(ItemIDs.FLAIL_LIGHT, "Mundane Weapons", 8);
        AddExternalItem(ItemIDs.TRIDENT, "Mundane Weapons", 15);
        AddExternalItem(ItemIDs.WARPICK, "Mundane Weapons", 8);
        AddExternalItem(ItemIDs.GREATCLUB, "Mundane Weapons", 5);
        AddExternalItem(ItemIDs.GLAIVE, "Mundane Weapons", 8);
        AddExternalItem(ItemIDs.GUISARME, "Mundane Weapons", 9);
        AddExternalItem(ItemIDs.HALBERD, "Mundane Weapons", 10);
        AddExternalItem(ItemIDs.RANSEUR, "Mundane Weapons", 10);
        AddExternalItem(ItemIDs.SPIKED_CHAIN, "Mundane Weapons", 25);
        AddExternalItem(ItemIDs.WHIP, "Mundane Weapons", 1);
        // Composite bows: +75 or +100 gp per point of strength rating (PHB p.119, p.121)
        AddExternalItem(ItemIDs.COMPOSITE_SHORTBOW, "Mundane Weapons", 75);
        AddExternalItem(ItemIDs.COMPOSITE_SHORTBOW_1, "Mundane Weapons", 150);
        AddExternalItem(ItemIDs.COMPOSITE_SHORTBOW_2, "Mundane Weapons", 225);
        AddExternalItem(ItemIDs.COMPOSITE_SHORTBOW_3, "Mundane Weapons", 300);
        AddExternalItem(ItemIDs.COMPOSITE_SHORTBOW_4, "Mundane Weapons", 375);
        AddExternalItem(ItemIDs.COMPOSITE_LONGBOW, "Mundane Weapons", 100);
        AddExternalItem(ItemIDs.COMPOSITE_LONGBOW_1, "Mundane Weapons", 200);
        AddExternalItem(ItemIDs.COMPOSITE_LONGBOW_2, "Mundane Weapons", 300);
        AddExternalItem(ItemIDs.COMPOSITE_LONGBOW_3, "Mundane Weapons", 400);
        AddExternalItem(ItemIDs.COMPOSITE_LONGBOW_4, "Mundane Weapons", 500);

        // Armor
        Add(ItemID.ArmorChainShirt, "Armor", 100);
        Add(ItemID.ArmorScaleMail, "Armor", 50);
        Add(ItemID.ArmorChainMail, "Armor", 150);
        Add(ItemID.ArmorBreastplate, "Armor", 200);
        Add(ItemID.ArmorSplintMail, "Armor", 200);
        Add(ItemID.ArmorBandedMail, "Armor", 250);
        Add(ItemID.ArmorHalfPlate, "Armor", 600);
        Add(ItemID.ArmorPlate, "Armor", 1500);
        Add(ItemID.ArmorLeather, "Armor", 10);
        Add(ItemID.ArmorStuddedLeather, "Armor", 25);
        Add(ItemID.ArmorHide, "Armor", 15);

        // Mundane Shields
        Add(ItemID.ShieldBuckler, "Mundane Shields", 15);
        Add(ItemID.ShieldLightWooden, "Mundane Shields", 3);
        Add(ItemID.ShieldLightSteel, "Mundane Shields", 9);
        Add(ItemID.ShieldHeavyWooden, "Mundane Shields", 7);
        Add(ItemID.ShieldHeavySteel, "Mundane Shields", 20);
        Add(ItemID.ShieldTower, "Mundane Shields", 30);
        // Shield spikes add 10 gp (PHB p.123)
        AddExternalItem(ItemIDs.SHIELD_LIGHT_WOODEN_SPIKED, "Mundane Shields", 13);
        AddExternalItem(ItemIDs.SHIELD_LIGHT_STEEL_SPIKED, "Mundane Shields", 19);
        AddExternalItem(ItemIDs.SHIELD_HEAVY_WOODEN_SPIKED, "Mundane Shields", 17);
        AddExternalItem(ItemIDs.SHIELD_HEAVY_STEEL_SPIKED, "Mundane Shields", 30);

        AddEnhancedStoreVariants();
        AddMaterialStoreVariants();
        AddMasterworkStoreVariants();

        // Consumables
        Add(ItemID.PotionCureLightWounds, "Potion", 50);
        Add(ItemID.PotionShieldOfFaith, "Potion", 50);

        // Spell Components
        Add(ItemID.ComponentSpellPouch, "Spell Component", 5);
        Add(ItemID.ComponentDiamondDust, "Spell Component", 250);
        // Divine focuses (PHB p.128-130) and the priced foci of the spells in SpellComponentRegistry (batch 11 step 17).
        Add(ItemID.HolySymbolWooden, "Spell Component", 1);
        Add(ItemID.HolySymbolSilver, "Spell Component", 25);
        Add(ItemID.UnholySymbolWooden, "Spell Component", 1);
        Add(ItemID.UnholySymbolSilver, "Spell Component", 25);
        Add(ItemID.HollyAndMistletoe, "Spell Component", 0);
        Add(ItemID.FocusAuguryTokens, "Spell Component", 25);
        Add(ItemID.FocusPlatinumRings, "Spell Component", 100);
        Add(ItemID.FocusReliquary, "Spell Component", 500);
        Add(ItemID.FocusDiamond1000, "Spell Component", 1000);

        // Adventuring gear / misc
        Add(ItemID.AmmoArrow, "Ammunition", 1);
        Add(ItemID.AmmoCrossbowBolts20, "Ammunition", 1);
        Add(ItemID.AmmoSlingBullet, "Ammunition", 0); // 10 for 1 sp (PHB p.116)
        Add(ItemID.WeaponTorch, "Mundane Weapons", 0); // 1 cp (PHB p.128)
        Add(ItemID.GearRopeHemp, "Gear", 1);
        Add(ItemID.GearRopeSilk, "Gear", 10);
        Add(ItemID.GearCandle, "Gear", 0); // 1 cp (PHB Table 7-8)
        Add(ItemID.GearLampCommon, "Gear", 0); // 1 sp
        Add(ItemID.GearLanternBullseye, "Gear", 12);
        Add(ItemID.GearLanternHooded, "Gear", 7);
        Add(ItemID.GearSunrod, "Gear", 2);
        Add(ItemID.GearEverburningTorch, "Gear", 110);
        // Plain goods (PHB Table 7-8, p.128)
        Add(ItemID.GearBackpack, "Gear", 2);
        Add(ItemID.GearWaterskin, "Gear", 1);
        Add(ItemID.GearRations, "Gear", 1); // 5 sp
        Add(ItemID.GearBedroll, "Gear", 0); // 1 sp
        Add(ItemID.GearSack, "Gear", 0); // 1 sp
        Add(ItemID.GearFlintAndSteel, "Gear", 1);
        Add(ItemID.GearFlaskOfOil, "Gear", 0); // 1 sp
        Add(ItemID.GearThievesTools, "Gear", 30);
        Add(ItemID.GearHealersKit, "Gear", 50);
        Add(ItemID.GearLute, "Gear", 5);
        Add(ItemID.GearMapCase, "Gear", 1);
        Add(ItemID.GearParchment, "Gear", 0); // 2 sp
        Add(ItemID.GearInk, "Gear", 8);
        Add(ItemID.GearInkpen, "Gear", 0); // 1 sp

        // Scrolls — generated from SpellDatabase by ScrollFactory
        ScrollFactory.AddScrollsToStore(this);

        // Potions — generated from SpellDatabase by PotionFactory
        PotionFactory.AddPotionsToStore(this);

        // Wands — generated from SpellDatabase by WandFactory
        WandFactory.AddWandsToStore(this);

        // Rings — pulled from RingDatabase
        AddRingsToStore();

        // Rods — pulled from RodDatabase
        AddRodsToStore();

        // Wondrous Items — pulled from WondrousItemDatabase
        AddWondrousItemsToStore();

        Debug.Log($"[Store] Initialized with {_availableItems.Count} items");
    }

    private void AddEnhancedStoreVariants()
    {
        var baseEntries = new List<StoreItemEntry>(_availableItems);
        for (int i = 0; i < baseEntries.Count; i++)
        {
            StoreItemEntry entry = baseEntries[i];
            if (entry == null)
                continue;

            string magicCategory = ResolveMagicCategory(entry.Category);
            if (magicCategory == null)
                continue;

            ItemData baseTemplate = entry.GetTemplate();
            if (baseTemplate == null)
                continue;

            for (int bonus = 1; bonus <= 2; bonus++)
            {
                // The storage id of the enhanced copy, with or without an ItemID value
                string enhancedId = $"{entry.ItemId}_plus{bonus}";
                ItemData enhancedTemplate = ItemDatabase.GetItem(enhancedId);
                if (enhancedTemplate == null)
                    continue;

                enhancedTemplate.BasePriceGp = Mathf.Max(0, entry.PriceGp);
                int enhancedPrice = enhancedTemplate.GetEnhancedPriceGp(entry.PriceGp);
                AddExternalItem(enhancedId, magicCategory, enhancedPrice);
            }
        }
    }

    /// <summary>Id prefixes of the special-material weapon copies the store sells (ItemMaterialFactory).</summary>
    private static readonly string[] SoldWeaponMaterials = { "cold_iron", "silver", "adamantine" };

    /// <summary>
    /// Adds the cold iron, silver and adamantine copies of the mundane weapons on sale, where the ItemDatabase has them, at
    /// the copy's own price (DMG p.283-285). Launchers are left out: the projectile strikes, not the bow or crossbow.
    /// </summary>
    private void AddMaterialStoreVariants()
    {
        var baseEntries = _availableItems.FindAll(
            e => string.Equals(e.Category, "Mundane Weapons", StringComparison.OrdinalIgnoreCase));
        foreach (StoreItemEntry entry in baseEntries)
        {
            ItemData baseTemplate = entry.GetTemplate();
            if (baseTemplate == null || baseTemplate.RequiresAmmoType != AmmunitionType.None)
                continue;

            foreach (string material in SoldWeaponMaterials)
            {
                string materialId = $"{material}_{entry.ItemId}";
                ItemData materialTemplate = ItemDatabase.GetItem(materialId);
                if (materialTemplate != null)
                    AddExternalItem(materialId, "Mundane Weapons", materialTemplate.BasePriceGp);
            }
        }
    }

    /// <summary>
    /// Adds the masterwork copy of every mundane weapon, armor and shield on sale, in the same category, at its price plus
    /// the masterwork cost: 300 gp for a weapon, 600 for a double weapon, 150 for armor or a shield (PHB p.122, p.126).
    /// The cold iron and silver weapons get one too (DMG p.284-285); an adamantine weapon is always masterwork and has none.
    /// </summary>
    private void AddMasterworkStoreVariants()
    {
        var baseEntries = _availableItems.FindAll(e => ResolveMagicCategory(e.Category) != null);
        foreach (StoreItemEntry entry in baseEntries)
        {
            string masterworkId = $"mw_{entry.ItemId}";
            ItemData masterworkTemplate = ItemDatabase.GetItem(masterworkId);
            if (masterworkTemplate != null)
                AddExternalItem(masterworkId, entry.Category, entry.PriceGp + MaterialProperties.GetMasterworkCost(masterworkTemplate));
        }
    }

    /// <summary>
    /// Maps a mundane base category to its magic counterpart, or null when the
    /// category has no enhanced (magic) variants in the store.
    /// </summary>
    private static string ResolveMagicCategory(string baseCategory)
    {
        if (string.Equals(baseCategory, "Mundane Weapons", StringComparison.OrdinalIgnoreCase))
            return "Magic Weapons";
        if (string.Equals(baseCategory, "Mundane Shields", StringComparison.OrdinalIgnoreCase))
            return "Magic Shields";
        if (string.Equals(baseCategory, "Armor", StringComparison.OrdinalIgnoreCase))
            return "Magic Armor";
        return null;
    }

    /// <summary>
    /// Adds magic rings from RingDatabase to the store under the "Rings" category.
    /// </summary>
    private void AddRingsToStore()
    {
        RingDatabase.Init();
        RingDatabase.RegisterAllRingsInItemDatabase();

        var rings = RingDatabase.GetAllRings();
        if (rings == null)
            return;

        foreach (var kvp in rings)
        {
            ItemData ring = kvp.Value;
            if (ring == null || string.IsNullOrWhiteSpace(ring.Id))
                continue;

            int price = Mathf.Max(1, ring.BasePriceGp);
            AddExternalItem(ring.Id, "Rings", price);
        }
    }

    /// <summary>
    /// Adds magic rods from RodDatabase to the store under the "Rods" category.
    /// </summary>
    private void AddRodsToStore()
    {
        RodDatabase.Init();
        RodDatabase.RegisterAllInItemDatabase();

        var rods = RodDatabase.GetAllRods();
        if (rods == null)
            return;

        foreach (ItemData rod in rods)
        {
            if (rod == null || string.IsNullOrWhiteSpace(rod.Id))
                continue;

            int price = Mathf.Max(1, rod.BasePriceGp);
            AddExternalItem(rod.Id, "Rods", price);
        }
    }

    /// <summary>
    /// Adds wondrous items from WondrousItemDatabase to the store under the
    /// "Wondrous Items" category.
    /// </summary>
    private void AddWondrousItemsToStore()
    {
        WondrousItemDatabase.Init();
        WondrousItemDatabase.RegisterAllInItemDatabase();

        var items = WondrousItemDatabase.GetAllItems();
        if (items == null)
            return;

        foreach (var kvp in items)
        {
            ItemData item = kvp.Value;
            if (item == null || string.IsNullOrWhiteSpace(item.Id))
                continue;

            int price = Mathf.Max(1, item.BasePriceGp);
            AddExternalItem(item.Id, "Wondrous Items", price);
        }
    }

    /// <summary>
    /// Adds an item that is keyed by a string Id (no ItemID enum entry needed), such as
    /// spiked shields, enhanced copies, and rings, rods and wondrous items registered into the ItemDatabase externally.
    /// </summary>
    private void AddExternalItem(string itemId, string category, int priceGp)
    {
        #pragma warning disable CS0618 // Intentional use of string-based Add for externally-registered IDs
        Add(itemId, category, priceGp);
        #pragma warning restore CS0618
    }

    private void Add(ItemID itemId, string category, int priceGp)
    {
        Add(itemId.ToStorageString(), category, priceGp);
    }

    [Obsolete("Prefer Add(ItemID, string, int) for type-safe registrations.", false)]
    private void Add(string itemId, string category, int priceGp)
    {
        ItemData template = ItemDatabase.Get(itemId);
        if (template == null)
        {
            Debug.LogWarning($"[Store] Skipping unknown item id '{itemId}'");
            return;
        }

        int normalizedPrice = Mathf.Max(0, priceGp);

        if (template.BasePriceGp <= 0)
            template.BasePriceGp = normalizedPrice;

        _availableItems.Add(new StoreItemEntry
        {
            ItemId = itemId,
            Category = category,
            PriceGp = normalizedPrice
        });

        _priceLookup[itemId] = normalizedPrice;
    }

    /// <summary>
    /// Public entry point for ScrollFactory to add scroll items to the store.
    /// Uses string IDs since scrolls are dynamically generated (no ItemID enum entries).
    /// </summary>
    public void AddScrollItem(string scrollItemId, string category, int priceGp)
    {
        #pragma warning disable CS0618 // Intentional use of string-based Add for dynamic scroll IDs
        Add(scrollItemId, category, priceGp);
        #pragma warning restore CS0618
    }

    /// <summary>
    /// Public entry point for PotionFactory to add potion items to the store.
    /// Uses string IDs since potions are dynamically generated (no ItemID enum entries).
    /// </summary>
    public void AddPotionItem(string potionItemId, string category, int priceGp)
    {
        #pragma warning disable CS0618 // Intentional use of string-based Add for dynamic potion IDs
        Add(potionItemId, category, priceGp);
        #pragma warning restore CS0618
    }

    /// <summary>
    /// Public entry point for WandFactory to add wand items to the store.
    /// Uses string IDs since wands are dynamically generated (no ItemID enum entries).
    /// </summary>
    public void AddWandItem(string wandItemId, string category, int priceGp)
    {
        #pragma warning disable CS0618 // Intentional use of string-based Add for dynamic wand IDs
        Add(wandItemId, category, priceGp);
        #pragma warning restore CS0618
    }

    public List<StoreItemEntry> GetItemsByCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category) || string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
            return new List<StoreItemEntry>(_availableItems);

        return _availableItems.FindAll(entry => string.Equals(entry.Category, category, StringComparison.OrdinalIgnoreCase));
    }

    public List<string> GetCategories()
    {
        HashSet<string> categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "All" };
        for (int i = 0; i < _availableItems.Count; i++)
            categories.Add(_availableItems[i].Category);

        List<string> sorted = new List<string>(categories);
        sorted.Sort(StringComparer.OrdinalIgnoreCase);

        // Keep All first for convenience.
        sorted.RemoveAll(c => string.Equals(c, "All", StringComparison.OrdinalIgnoreCase));
        sorted.Insert(0, "All");
        return sorted;
    }

    public ItemData CreateItemInstance(ItemID itemId)
    {
        return ItemDatabase.CloneItem(itemId);
    }

    [Obsolete("Prefer CreateItemInstance(ItemID) for compile-time type safety.", false)]
    public ItemData CreateItemInstance(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        return ItemDatabase.CloneItem(itemId);
    }

    public bool TryGetBuyPrice(ItemID itemId, out int priceGp)
    {
        string storageId = itemId.ToStorageString();
        return TryGetBuyPrice(storageId, out priceGp);
    }

    [Obsolete("Prefer TryGetBuyPrice(ItemID, out int) for compile-time type safety.", false)]
    public bool TryGetBuyPrice(string itemId, out int priceGp)
    {
        if (!string.IsNullOrWhiteSpace(itemId) && _priceLookup.TryGetValue(itemId, out priceGp))
            return true;

        priceGp = 0;
        return false;
    }

    /// <summary>One unit's sell price in whole gp: <see cref="GetSellValue"/> rounded down.</summary>
    public int GetSellPrice(ItemData item)
    {
        return StoreSelling.FloorGp(GetSellValue(item));
    }

    /// <summary>
    /// One unit's unrounded sell value: half the listed price (PHB p.112), prorated by remaining charges for a wand
    /// (DMG p.214; an empty wand is worth nothing). A lot sold together is paid this times the count, rounded down once
    /// (<see cref="StoreSelling.LotPrice"/>, ITM-003).
    /// </summary>
    public decimal GetSellValue(ItemData item)
    {
        if (item == null)
            return 0m;

        return StoreSelling.SellValue(ResolveBaseValue(item), item, 1);
    }

    private int ResolveBaseValue(ItemData item)
    {
        if (item == null)
            return 0;

        // Treasure items (gems, art objects) use their appraised value for sell price.
        // D&D 3.5e: gems/art sell for appraised value (not half), but we apply the
        // standard 50% sell discount in GetSellPrice(). The appraised value IS the
        // effective "base price" for these items — a failed Appraise check means
        // the party misjudged the value and gets less (or occasionally more).
        if (item.IsTreasureItem && item.IsAppraised && item.AppraisedValueGp > 0)
            return item.AppraisedValueGp;

        if (!string.IsNullOrWhiteSpace(item.Id) && _priceLookup.TryGetValue(item.Id, out int listed))
            return listed;

        if (item.BasePriceGp > 0)
            return item.GetEnhancedPriceGp(item.BasePriceGp);

        // Fallback estimate for items not in the store's direct catalog.
        switch (item.Type)
        {
            case ItemType.Weapon:
                return 10;
            case ItemType.Armor:
                return 25;
            case ItemType.Shield:
                return 10;
            case ItemType.Consumable:
                return 50;
            default:
                return Mathf.Max(1, Mathf.RoundToInt(item.WeightLbs));
        }
    }
}
