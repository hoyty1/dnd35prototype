using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>What a created character starts with (CharacterCreationData.Kit).</summary>
public enum KitKind
{
    /// <summary>The class's own kit (ICharacterClass.SetupStartingEquipment): the skirmish, the scenario harness and the presets.</summary>
    Legacy,
    /// <summary>One of the class's PHB starting packages (<see cref="StartingKits.For"/>).</summary>
    Package,
    /// <summary>Gold by class instead of a package (PHB p.111): the character buys everything.</summary>
    RolledGold
}

/// <summary>One line of a starting package.</summary>
public sealed class KitItem
{
    public readonly string ItemId;
    /// <summary>Where it is worn or held; <see cref="EquipSlot.None"/> for the pack.</summary>
    public readonly EquipSlot Slot;
    /// <summary>How many; the shots in the one container for ammunition.</summary>
    public readonly int Count;

    public KitItem(string itemId, EquipSlot slot, int count)
    {
        ItemId = itemId;
        Slot = slot;
        Count = count;
    }
}

/// <summary>A class's starting package: its gear and the dice of the gold that comes with it.</summary>
public sealed class StartingPackage
{
    public readonly string Id, ClassName, Label;
    public readonly IReadOnlyList<KitItem> Items;
    public readonly int GoldDice, GoldSides;

    public StartingPackage(string id, string className, string label, int goldDice, int goldSides, params KitItem[] items)
    {
        Id = id;
        ClassName = className;
        Label = label;
        GoldDice = goldDice;
        GoldSides = goldSides;
        Items = Array.AsReadOnly(items);
    }
}

/// <summary>
/// The starting packages of the eleven PHB classes and their rolled starting gold (gameplay loop step 19; PHB p.24-58,
/// p.111). Any character of the class may take any of its packages, whatever his race (R31). The gold is only rolled here;
/// GameManager.GiveStartingGold puts it in the purse. The packages leave out what is no item yet: the wizard's spellbook (SPL-324).
/// </summary>
public static class StartingKits
{
    private sealed class GoldRow
    {
        public readonly int Dice, Sides, Factor;
        public GoldRow(int dice, int sides, int factor) { Dice = dice; Sides = sides; Factor = factor; }
    }

    /// <summary>Random starting gold by class (PHB p.111).</summary>
    private static readonly Dictionary<string, GoldRow> RolledGold = new Dictionary<string, GoldRow>
    {
        { "Barbarian", new GoldRow(4, 4, 10) },
        { "Bard", new GoldRow(4, 4, 10) },
        { "Cleric", new GoldRow(5, 4, 10) },
        { "Druid", new GoldRow(2, 4, 10) },
        { "Fighter", new GoldRow(6, 4, 10) },
        { "Monk", new GoldRow(5, 4, 1) },
        { "Paladin", new GoldRow(6, 4, 10) },
        { "Ranger", new GoldRow(6, 4, 10) },
        { "Rogue", new GoldRow(5, 4, 10) },
        { "Sorcerer", new GoldRow(3, 4, 10) },
        { "Wizard", new GoldRow(3, 4, 10) },
    };

    /// <summary>What every one of the twelve packages has besides; plain goods that no rule uses yet.</summary>
    private static readonly KitItem[] TravelGear =
    {
        Pack(ItemIDs.BACKPACK), Pack(ItemIDs.WATERSKIN), Pack(ItemIDs.RATIONS), Pack(ItemIDs.BEDROLL), Pack(ItemIDs.SACK), Pack(ItemIDs.FLINT_AND_STEEL)
    };

    private static readonly StartingPackage[] Packages =
    {
        Package("barbarian", "Barbarian", "Barbarian package", 2, 4, // PHB p.26
            Worn(ItemIDs.STUDDED_LEATHER), Held(ItemIDs.GREATAXE),
            Pack(ItemIDs.SHORTBOW), Pack(ItemIDs.AMMO_ARROW, 20), Pack(ItemIDs.DAGGER)),

        Package("bard", "Bard", "Bard package", 2, 4, // PHB p.30
            Worn(ItemIDs.STUDDED_LEATHER), Held(ItemIDs.LONGSWORD),
            Pack(ItemIDs.CROSSBOW_LIGHT), Pack(ItemIDs.AMMO_BOLT, 10), Pack(ItemIDs.TORCH, 3), Pack(ItemIDs.COMPONENT_SPELL_POUCH), Pack(ItemIDs.LUTE)),

        Package("cleric", "Cleric", "Cleric package", 1, 4, // PHB p.33
            Worn(ItemIDs.SCALE_MAIL), Held(ItemIDs.MACE_HEAVY), Shield(ItemIDs.SHIELD_HEAVY_WOODEN),
            Pack(ItemIDs.CROSSBOW_LIGHT), Pack(ItemIDs.AMMO_BOLT, 10), Pack(ItemIDs.HOLY_SYMBOL_WOODEN), Pack(ItemIDs.TORCH, 3)),

        Package("druid", "Druid", "Druid package", 1, 6, // PHB p.37
            Worn(ItemIDs.HIDE_ARMOR), Held(ItemIDs.SCIMITAR), Shield(ItemIDs.SHIELD_HEAVY_WOODEN),
            Pack(ItemIDs.CLUB), Pack(ItemIDs.SLING), Pack(ItemIDs.AMMO_SLING_BULLET, 10), Pack(ItemIDs.HOLLY_AND_MISTLETOE), Pack(ItemIDs.TORCH, 3)),

        // PHB p.38. The book's weapon is the dwarven waraxe, which is no item yet: a longsword stands in for it (CRE-052)
        Package("fighter_shield", "Fighter", "Fighter package: weapon and shield", 4, 4,
            Worn(ItemIDs.SCALE_MAIL), Held(ItemIDs.LONGSWORD), Shield(ItemIDs.SHIELD_HEAVY_WOODEN),
            Pack(ItemIDs.SHORTBOW), Pack(ItemIDs.AMMO_ARROW, 20)),

        Package("fighter_greatsword", "Fighter", "Fighter package: greatsword", 2, 4, // PHB p.39
            Worn(ItemIDs.SCALE_MAIL), Held(ItemIDs.GREATSWORD),
            Pack(ItemIDs.SHORTBOW), Pack(ItemIDs.AMMO_ARROW, 20)),

        Package("monk", "Monk", "Monk package", 2, 4, // PHB p.42; its sling stones are read as bullets
            Held(ItemIDs.QUARTERSTAFF),
            Pack(ItemIDs.SLING), Pack(ItemIDs.AMMO_SLING_BULLET, 10), Pack(ItemIDs.TORCH, 3)),

        Package("paladin", "Paladin", "Paladin package", 6, 4, // PHB p.45-46
            Worn(ItemIDs.SCALE_MAIL), Held(ItemIDs.LONGSWORD), Shield(ItemIDs.SHIELD_HEAVY_WOODEN),
            Pack(ItemIDs.SHORTBOW), Pack(ItemIDs.AMMO_ARROW, 20), Pack(ItemIDs.LANTERN_HOODED), Pack(ItemIDs.FLASK_OF_OIL, 3), Pack(ItemIDs.HOLY_SYMBOL_WOODEN)),

        // PHB p.48-49. The short sword is for the off hand; it waits in the pack, as in the class's own kit
        Package("ranger", "Ranger", "Ranger package", 2, 4,
            Worn(ItemIDs.STUDDED_LEATHER), Held(ItemIDs.LONGSWORD),
            Pack(ItemIDs.SHORT_SWORD), Pack(ItemIDs.LONGBOW), Pack(ItemIDs.AMMO_ARROW, 20), Pack(ItemIDs.TORCH, 3)),

        Package("rogue", "Rogue", "Rogue package", 4, 4, // PHB p.51
            Worn(ItemIDs.LEATHER_ARMOR), Held(ItemIDs.SHORT_SWORD),
            Pack(ItemIDs.CROSSBOW_LIGHT), Pack(ItemIDs.AMMO_BOLT, 10), Pack(ItemIDs.DAGGER), Pack(ItemIDs.THIEVES_TOOLS), Pack(ItemIDs.LANTERN_HOODED), Pack(ItemIDs.FLASK_OF_OIL, 3)),

        Package("sorcerer", "Sorcerer", "Sorcerer package", 3, 4, // PHB p.54-55
            Held(ItemIDs.SHORTSPEAR),
            Pack(ItemIDs.CROSSBOW_LIGHT), Pack(ItemIDs.AMMO_BOLT, 10), Pack(ItemIDs.LANTERN_HOODED), Pack(ItemIDs.FLASK_OF_OIL, 5), Pack(ItemIDs.COMPONENT_SPELL_POUCH)),

        Package("wizard", "Wizard", "Wizard package", 3, 6, // PHB p.58
            Held(ItemIDs.QUARTERSTAFF),
            Pack(ItemIDs.CROSSBOW_LIGHT), Pack(ItemIDs.AMMO_BOLT, 10), Pack(ItemIDs.COMPONENT_SPELL_POUCH),
            Pack(ItemIDs.MAP_CASE), Pack(ItemIDs.PARCHMENT, 3), Pack(ItemIDs.INK), Pack(ItemIDs.INKPEN), Pack(ItemIDs.CANDLE, 10)),
    };

    /// <summary>
    /// A package with the travel gear, which goes first into the pack: the fight's inventory window shows 20 pack slots, and
    /// only the wizard has more things, of which it then hides some of his ten candles.
    /// </summary>
    private static StartingPackage Package(string id, string className, string label, int goldDice, int goldSides, params KitItem[] own)
        => new StartingPackage(id, className, label, goldDice, goldSides,
            own.Where(i => i.Slot != EquipSlot.None).Concat(TravelGear).Concat(own.Where(i => i.Slot == EquipSlot.None)).ToArray());

    private static KitItem Worn(string id) => new KitItem(id, EquipSlot.Armor, 1);
    private static KitItem Held(string id) => new KitItem(id, EquipSlot.RightHand, 1);
    private static KitItem Shield(string id) => new KitItem(id, EquipSlot.LeftHand, 1);
    private static KitItem Pack(string id, int count = 1) => new KitItem(id, EquipSlot.None, count);

    /// <summary>The packages of a class: two for the fighter, one for each other PHB class, none for any other name.</summary>
    public static IReadOnlyList<StartingPackage> For(string className) => Array.FindAll(Packages, p => p.ClassName == className);

    /// <summary>The package of that id; throws for an unknown one.</summary>
    public static StartingPackage Get(string id)
        => Array.Find(Packages, p => p.Id == id) ?? throw new ArgumentException($"No starting package '{id}'.", nameof(id));

    /// <summary>Rolls the gold (gp) a 1st-level character of the class has in place of a package (PHB p.111); throws for a class without a row.</summary>
    public static int RollGold(string className)
    {
        if (className == null || !RolledGold.TryGetValue(className, out GoldRow row))
            throw new ArgumentException($"No starting gold for class '{className}'.", nameof(className));
        return DiceService.RollMultiple(row.Dice, row.Sides, $"Starting gold ({className})") * row.Factor;
    }

    /// <summary>The dice of <see cref="RollGold"/> in words: "6d4 x 10".</summary>
    public static string GoldDiceText(string className)
        => className != null && RolledGold.TryGetValue(className, out GoldRow row) ? $"{row.Dice}d{row.Sides}" + (row.Factor > 1 ? $" x {row.Factor}" : "") : "";

    /// <summary>Rolls the gold (gp) that comes with a package.</summary>
    public static int RollPackageGold(string id)
    {
        StartingPackage package = Get(id);
        return DiceService.RollMultiple(package.GoldDice, package.GoldSides, $"Starting package gold ({id})");
    }

    /// <summary>
    /// Puts a package's gear on the owner of <paramref name="inv"/> and in his pack, then the component kit every caster
    /// carries, for what the package lacks of it (SpellComponentKit: the cleric's and druid's pouch). An evil character's
    /// holy symbol is an unholy one of the same price (PHB p.111 lets him swap it).
    /// </summary>
    public static void GivePackage(string id, InventoryComponent inv)
    {
        StartingPackage package = Get(id);
        ItemDatabase.Init();
        Inventory inventory = inv.CharacterInventory;
        foreach (KitItem line in package.Items)
        {
            string itemId = line.ItemId == ItemIDs.HOLY_SYMBOL_WOODEN ? SpellComponentKit.SymbolFor(inventory.OwnerStats) : line.ItemId;
            Give(inventory, itemId, line);
        }
        SpellComponentKit.Give(inventory.OwnerStats, inventory);
        inventory.RecalculateStats();
    }

    private static void Give(Inventory inventory, string itemId, KitItem line)
    {
        for (int left = line.Count; left > 0; left--)
        {
#pragma warning disable CS0618 // the packages' item ids are ItemIDs constants
            ItemData item = ItemDatabase.CloneItem(itemId);
#pragma warning restore CS0618
            if (item == null)
            {
                Debug.LogError($"[StartingKits] Item '{itemId}' is missing from ItemDatabase.");
                return;
            }
            if (item.IsAmmunition)
            {
                item.Quantity = line.Count; // one container holds them all
                left = 1;
            }
            if (line.Slot == EquipSlot.None || !inventory.DirectEquip(item, line.Slot))
                inventory.AddItem(item);
        }
    }
}
