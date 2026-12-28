#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// The PHB starting packages and the rolled starting gold (StartingKits; gameplay loop step 19; PHB p.24-58, p.111), and
/// that character creation without a choice still gives each class today's kit, item by item: the scenario harness and the
/// skirmish fight with it, so a changed line there moves their hashes. The last part needs the scene's GameManager.
/// </summary>
public static class StartingKitsTests
{
    private sealed class Row
    {
        public string Id, Class, Gold;
        /// <summary>What the package lists, as <see cref="Describe"/> writes it.</summary>
        public string Gear;
        /// <summary>What the component kit adds after it (decision D3).</summary>
        public string Added = "";
    }

    private static readonly Row[] Rows =
    {
        new Row { Id = "barbarian", Class = "Barbarian", Gold = "2d4", Gear = "ArmorRobe=studded_leather RightHand=greataxe | backpack, waterskin, rations, bedroll, sack, flint_and_steel, shortbow, ammo_arrow 20, dagger" },
        new Row { Id = "bard", Class = "Bard", Gold = "2d4", Gear = "ArmorRobe=studded_leather RightHand=longsword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, crossbow_light, ammo_bolt 10, torch x3, component_spell_pouch, lute" },
        new Row { Id = "cleric", Class = "Cleric", Gold = "1d4", Gear = "ArmorRobe=scale_mail LeftHand=shield_heavy_wooden RightHand=mace_heavy | backpack, waterskin, rations, bedroll, sack, flint_and_steel, crossbow_light, ammo_bolt 10, holy_symbol_wooden, torch x3", Added = ", component_spell_pouch" },
        new Row { Id = "druid", Class = "Druid", Gold = "1d6", Gear = "ArmorRobe=hide_armor LeftHand=shield_heavy_wooden RightHand=scimitar | backpack, waterskin, rations, bedroll, sack, flint_and_steel, club, sling, ammo_sling_bullet 10, holly_and_mistletoe, torch x3", Added = ", component_spell_pouch" },
        new Row { Id = "fighter_shield", Class = "Fighter", Gold = "4d4", Gear = "ArmorRobe=scale_mail LeftHand=shield_heavy_wooden RightHand=longsword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, shortbow, ammo_arrow 20" }, // the book: dwarven waraxe (CRE-052)
        new Row { Id = "fighter_greatsword", Class = "Fighter", Gold = "2d4", Gear = "ArmorRobe=scale_mail RightHand=greatsword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, shortbow, ammo_arrow 20" },
        new Row { Id = "monk", Class = "Monk", Gold = "2d4", Gear = "RightHand=quarterstaff | backpack, waterskin, rations, bedroll, sack, flint_and_steel, sling, ammo_sling_bullet 10, torch x3" },
        new Row { Id = "paladin", Class = "Paladin", Gold = "6d4", Gear = "ArmorRobe=scale_mail LeftHand=shield_heavy_wooden RightHand=longsword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, shortbow, ammo_arrow 20, lantern_hooded, flask_of_oil x3, holy_symbol_wooden" },
        new Row { Id = "ranger", Class = "Ranger", Gold = "2d4", Gear = "ArmorRobe=studded_leather RightHand=longsword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, short_sword, longbow, ammo_arrow 20, torch x3" },
        new Row { Id = "rogue", Class = "Rogue", Gold = "4d4", Gear = "ArmorRobe=leather_armor RightHand=short_sword | backpack, waterskin, rations, bedroll, sack, flint_and_steel, crossbow_light, ammo_bolt 10, dagger, thieves_tools, lantern_hooded, flask_of_oil x3" },
        new Row { Id = "sorcerer", Class = "Sorcerer", Gold = "3d4", Gear = "RightHand=shortspear | backpack, waterskin, rations, bedroll, sack, flint_and_steel, crossbow_light, ammo_bolt 10, lantern_hooded, flask_of_oil x5, component_spell_pouch" },
        new Row { Id = "wizard", Class = "Wizard", Gold = "3d6", Gear = "RightHand=quarterstaff | backpack, waterskin, rations, bedroll, sack, flint_and_steel, crossbow_light, ammo_bolt 10, component_spell_pouch, map_case, parchment x3, ink, inkpen, candle x10" },
    };

    /// <summary>The plain goods (PHB Table 7-8, p.128): whole gp (ITM-155), pounds, and whether footnote 1 makes them lighter for a Small owner.</summary>
    private static readonly (ItemID Id, int Gp, float Lbs, bool Lighter)[] Goods =
    {
        (ItemID.GearBackpack, 2, 2f, true), (ItemID.GearWaterskin, 1, 4f, true), (ItemID.GearRations, 1, 1f, true), (ItemID.GearBedroll, 0, 5f, true),
        (ItemID.GearSack, 0, 0.5f, true), (ItemID.GearFlintAndSteel, 1, 0f, false), (ItemID.GearFlaskOfOil, 0, 1f, false), (ItemID.GearThievesTools, 30, 1f, false),
        (ItemID.GearLute, 5, 3f, true), (ItemID.GearMapCase, 1, 0.5f, false), (ItemID.GearParchment, 0, 0f, false), (ItemID.GearInk, 8, 0f, false), (ItemID.GearInkpen, 0, 0f, false),
    };

    /// <summary>Rolled gold: the number of d4 and the least and most gp (PHB p.111).</summary>
    private static readonly (string Class, int Dice, int Least, int Most)[] RolledGold =
    {
        ("Barbarian", 4, 40, 160), ("Bard", 4, 40, 160), ("Cleric", 5, 50, 200), ("Druid", 2, 20, 80), ("Fighter", 6, 60, 240), ("Monk", 5, 5, 20),
        ("Paladin", 6, 60, 240), ("Ranger", 6, 60, 240), ("Rogue", 5, 50, 200), ("Sorcerer", 3, 30, 120), ("Wizard", 3, 30, 120),
    };

    /// <summary>The kit each ready-made 3rd-level character has today: the class's own, then the component kit.</summary>
    private static readonly (string Class, string Gear)[] Legacy =
    {
        ("Fighter", "ArmorRobe=scale_mail Hands=spiked_gauntlet LeftHand=shield_heavy_wooden RightHand=longsword | shortbow, ammo_arrow 20, longspear, potion_healing x2, gauntlet, potion_shield_of_faith, torch"),
        ("Rogue", "ArmorRobe=leather_armor RightHand=short_sword | crossbow_light, ammo_bolt 10, dagger"),
        ("Cleric", "ArmorRobe=scale_mail LeftHand=shield_heavy_wooden RightHand=mace_heavy | crossbow_light, ammo_bolt 10, torch x3, component_spell_pouch, holy_symbol_wooden"),
        ("Wizard", "RightHand=quarterstaff | crossbow_light, ammo_bolt 10, component_spell_pouch"),
        ("Monk", "RightHand=quarterstaff | sling, ammo_sling_bullet 10, torch x3"),
        ("Barbarian", "ArmorRobe=studded_leather RightHand=greataxe | shortbow, ammo_arrow 20, dagger"),
        ("Sorcerer", "RightHand=shortspear | crossbow_light, ammo_bolt 10, component_spell_pouch"),
        ("Ranger", "ArmorRobe=studded_leather RightHand=longsword | short_sword, longbow, ammo_arrow 20, torch x3"),
        ("Paladin", "ArmorRobe=scale_mail LeftHand=shield_heavy_wooden RightHand=longsword | shortbow, ammo_arrow 20, holy_symbol_wooden"),
        ("Bard", "ArmorRobe=studded_leather RightHand=longsword | crossbow_light, ammo_bolt 10, torch x3, component_spell_pouch"),
        ("Druid", "ArmorRobe=hide_armor LeftHand=shield_heavy_wooden RightHand=scimitar | sling, ammo_sling_bullet 10, club, torch x3, component_spell_pouch, holly_and_mistletoe"),
    };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== STARTING KITS TESTS (gameplay loop step 19) ==========");

        TestHelpers.EnsureCoreDatabasesInitialized();
        Random.State dice = Random.state;
        TestList();
        TestGold();
        foreach (Row row in Rows)
            TestPackage(row);
        TestSmallOwner();
        TestSymbol();
        TestTemplates();
        TestGoods();

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Character creation needs Play mode with a scene GameManager and grid");
        }
        else
        {
            gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
            {
                TestLegacy(gm, party);
                TestCreation(gm, party);
                TestLoads(gm, party);
            }));
        }
        Random.state = dice;

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>"Slot=id ... | pack": like items side by side as "id xN", ammunition with its shots.</summary>
    private static string Describe(global::Inventory inv)
    {
        var text = new StringBuilder();
        foreach (EquipSlot slot in global::Inventory.AllEquipmentSlots)
            if (inv.GetEquipped(slot) != null)
                text.Append(slot).Append('=').Append(inv.GetEquipped(slot).Id).Append(' ');
        text.Append('|');

        var pack = new List<KeyValuePair<string, int>>();
        foreach (ItemData item in inv.GeneralSlots.Where(i => i != null))
        {
            string id = item.IsAmmunition ? item.Id + " " + item.Quantity : item.Id;
            int count = item.IsStackable ? Mathf.Max(1, item.StackCount) : 1;
            if (pack.Count > 0 && pack[pack.Count - 1].Key == id)
                pack[pack.Count - 1] = new KeyValuePair<string, int>(id, pack[pack.Count - 1].Value + count);
            else
                pack.Add(new KeyValuePair<string, int>(id, count));
        }
        if (pack.Count > 0)
            text.Append(' ').Append(string.Join(", ", pack.Select(p => p.Value > 1 ? p.Key + " x" + p.Value : p.Key)));
        return text.ToString();
    }

    private static IEnumerable<ItemData> AllItems(global::Inventory inv)
        => global::Inventory.AllEquipmentSlots.Select(inv.GetEquipped).Concat(inv.GeneralSlots).Where(i => i != null);

    /// <summary>Runs <paramref name="roll"/> with every die showing its least or its highest number.</summary>
    private static int Forced(bool highest, Func<int> roll, List<int> dice)
    {
        Func<int, string, int, int> before = ScenarioHooks.RollFilter;
        ScenarioHooks.RollFilter = (sides, context, natural) =>
        {
            dice.Add(sides);
            return highest ? sides : 1;
        };
        try
        {
            return roll();
        }
        finally
        {
            ScenarioHooks.RollFilter = before;
        }
    }

    private static bool Throws(Action act)
    {
        try
        {
            act();
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static void WithCharacter(string className, Alignment alignment, Action<CharacterController> test)
    {
        CharacterController c = null;
        try
        {
            c = TestHelpers.CreateCharacter("StartingKitsTest_" + className, className, level: 1);
            c.Stats.CharacterAlignment = alignment;
            test(c);
        }
        finally
        {
            TestHelpers.DestroyCharacters(c);
        }
    }

    // ── The data ────────────────────────────────────────────────────────

    private static void TestList()
    {
        string all = string.Join(", ", ReadyMadeCharacters.Classes.OrderBy(c => c, StringComparer.Ordinal).SelectMany(StartingKits.For).Select(p => p.Id + " " + p.ClassName));
        Assert(all == string.Join(", ", Rows.Select(r => r.Id + " " + r.Class)), "Each PHB class has its package, the fighter two", all);
        Assert(StartingKits.For("Warrior").Count == 0 && StartingKits.For(null).Count == 0, "An NPC class has none");
        Assert(Rows.All(r => StartingKits.Get(r.Id).Label.StartsWith(r.Class, StringComparison.Ordinal)) && Rows.Select(r => StartingKits.Get(r.Id).Label).Distinct().Count() == Rows.Length,
            "Each has a label of its own");
        Assert(Throws(() => StartingKits.Get("no such package")) && Throws(() => StartingKits.Get(null)) && Throws(() => StartingKits.RollGold("Warrior")) && Throws(() => StartingKits.RollGold(null)),
            "An unknown package or class is an error, not an empty kit");
        Assert(new CharacterCreationData().Kit == KitKind.Legacy && ReadyMadeCharacters.Classes.All(c => ReadyMadeCharacters.Get(c, 1).Kit == KitKind.Legacy && ReadyMadeCharacters.Get(c, 3).Kit == KitKind.Legacy),
            "A record without a choice, a ready-made one too, takes the class's own kit");
    }

    private static void TestGold()
    {
        foreach (var row in RolledGold)
        {
            var dice = new List<int>();
            int least = Forced(false, () => StartingKits.RollGold(row.Class), dice);
            int most = Forced(true, () => StartingKits.RollGold(row.Class), new List<int>());
            Assert(dice.Count == row.Dice && dice.All(s => s == 4) && least == row.Least && most == row.Most,
                $"{row.Class}: {row.Dice}d4 make {row.Least} to {row.Most} gp (PHB p.111)", $"({dice.Count} dice, {least} to {most})");
        }
        foreach (Row row in Rows)
        {
            var dice = new List<int>();
            int least = Forced(false, () => StartingKits.RollPackageGold(row.Id), dice);
            int most = Forced(true, () => StartingKits.RollPackageGold(row.Id), new List<int>());
            string got = dice.Count + "d" + dice.FirstOrDefault();
            Assert(got == row.Gold && least == dice.Count && most == dice.Sum(), $"The package '{row.Id}' has {row.Gold} gp", $"({got}, {least} to {most})");
        }
    }

    // ── The gear ────────────────────────────────────────────────────────

    /// <summary>
    /// A human's proficiencies are his class's alone, so what he can use anyone of the class can (R31). A shield is asked as
    /// armor (its bash is a martial weapon of its own, PHB p.116), a torch is there for its light.
    /// </summary>
    private static void TestPackage(Row row)
    {
        WithCharacter(row.Class, Alignment.LawfulGood, c =>
        {
            global::Inventory inv = c.GetInventoryData();
            StartingKits.GivePackage(row.Id, c.GetComponent<InventoryComponent>());
            string got = Describe(inv);
            Assert(got == row.Gear + row.Added, $"The package '{row.Id}', item by item", got);
            string unskilled = string.Join(", ", AllItems(inv).Where(i => i.Type == ItemType.Weapon ? i.Id != ItemIDs.TORCH && !c.Stats.IsProficientWithWeapon(i) : !c.Stats.IsProficientWithArmor(i)).Select(i => i.Id));
            Assert(c.Stats.Race?.RaceName == "Human" && unskilled == "", $"A human {row.Class.ToLowerInvariant()} is proficient with its weapons, armor and shield", $"({c.Stats.Race?.RaceName}; {unskilled})");
            Assert(c.Stats.EquippedArmorItem == inv.ArmorRobeSlot && inv.RightHandSlot != null, "and wears and wields it");
        });
    }

    private static void TestSmallOwner()
    {
        var weights = new List<float>();
        foreach (SizeCategory size in new[] { SizeCategory.Medium, SizeCategory.Small })
            WithCharacter("Rogue", Alignment.LawfulGood, c =>
            {
                c.Stats.SetBaseSizeCategory(size);
                StartingKits.GivePackage("rogue", c.GetComponent<InventoryComponent>());
                weights.Add(c.Stats.TotalCarriedWeightLbs);
            });
        Assert(weights.Count == 2 && Mathf.Approximately(weights[0] - weights[1], 12.5f * 0.75f), "The travel gear (12.5 lb.) weighs a quarter for a Small rogue (PHB p.128-129)", string.Join(", ", weights));

        // Alter Self (PHB p.197) changes the body, not what the gear was made for
        foreach (var row in new[] { (Size: SizeCategory.Medium, Form: "halfling_warrior"), (Size: SizeCategory.Small, Form: "troglodyte") })
            WithCharacter("Sorcerer", Alignment.LawfulGood, c =>
            {
                c.Stats.SetBaseSizeCategory(row.Size);
                StartingKits.GivePackage("sorcerer", c.GetComponent<InventoryComponent>());
                float before = c.Stats.TotalCarriedWeightLbs;
                AlterSelfRules.Apply(c, NPCDatabase.Get(row.Form));
                bool changed = c.Stats.BaseSizeCategory != row.Size;
                float during = c.Stats.TotalCarriedWeightLbs;
                AlterSelfRules.End(c);
                float after = c.Stats.TotalCarriedWeightLbs;
                Assert(changed && before > 0f && Mathf.Approximately(during, before) && Mathf.Approximately(after, before),
                    $"The pack of a {row.Size} sorcerer weighs the same in a form of another size", $"(size changed: {changed}; {before}, {during}, {after} lb.)");
            });
    }

    private static void TestSymbol()
    {
        WithCharacter("Cleric", Alignment.NeutralEvil, c =>
        {
            StartingKits.GivePackage("cleric", c.GetComponent<InventoryComponent>());
            string symbols = string.Join(", ", AllItems(c.GetInventoryData()).Where(i => i.Id.Contains("symbol")).Select(i => i.Id));
            Assert(symbols == ItemIDs.UNHOLY_SYMBOL_WOODEN, "An evil cleric's package has an unholy symbol and no holy one", symbols);
        });
#pragma warning disable CS0618 // ItemIDs constants
        Assert(ItemDatabase.Get(ItemIDs.UNHOLY_SYMBOL_WOODEN).BasePriceGp <= ItemDatabase.Get(ItemIDs.HOLY_SYMBOL_WOODEN).BasePriceGp, "which costs no more (PHB p.111)");
#pragma warning restore CS0618
    }

    private static void TestTemplates()
    {
#pragma warning disable CS0618 // ItemIDs constants
        ItemData bolts = ItemDatabase.Get(ItemIDs.AMMO_BOLT);
#pragma warning restore CS0618
        Assert(bolts.Quantity == bolts.MaxQuantity && bolts.Quantity != 10, "The ten bolts of a package are a copy: the database's stack is whole", $"({bolts.Quantity}/{bolts.MaxQuantity})");
    }

    private static void TestGoods()
    {
        foreach (var row in Goods)
        {
            ItemData item = ItemDatabase.CloneItem(row.Id);
            Assert(item != null && item.Type == ItemType.Misc && item.Slot == EquipSlot.None && !item.IsConsumable && !item.IsStackable && item.BasePriceGp == row.Gp && item.WeightLbs == row.Lbs,
                $"{row.Id}: a thing for the pack, {row.Gp} gp, {row.Lbs} lb. (PHB p.128)", $"({item?.BasePriceGp} gp, {item?.WeightLbs} lb.)");
            Assert(item != null && item.WeightFor(SizeCategory.Medium) == row.Lbs && item.WeightFor(SizeCategory.Small) == (row.Lighter ? row.Lbs / 4 : row.Lbs),
                $"{row.Id}: the copy knows its weight for a Small owner", $"({item?.WeightFor(SizeCategory.Small)} lb.)");
        }

        StoreInventory store = GameManager.Instance != null ? StoreInventory.Instance ?? GameManager.Instance.Economy.EnsureStoreInventoryInitialized() : null;
        if (store == null)
            return; // RunAll fails without the scene
        string wrong = string.Join(", ", Goods.Where(g => store.AllItems.Count(e => e.ItemIDEnum == g.Id && e.Category == "Gear" && e.PriceGp == g.Gp) != 1).Select(g => g.Id));
        Assert(wrong == "", "The store sells each of them once, at that price", wrong);
    }

    // ── Character creation ──────────────────────────────────────────────

    private static void TestLegacy(GameManager gm, CharacterController[] party)
    {
        Assert(Legacy.Select(l => l.Class).OrderBy(c => c).SequenceEqual(ReadyMadeCharacters.Classes.OrderBy(c => c)), "Today's kits of all eleven classes are compared");
        for (int first = 0; first < Legacy.Length; first += party.Length)
        {
            var some = Legacy.Skip(first).Take(party.Length).ToArray();
            gm.Harness_SetupPartyFromCreation(some.Select(l => ReadyMadeCharacters.Get(l.Class, 3)).ToArray());
            for (int i = 0; i < some.Length; i++)
            {
                string got = Describe(party[i].GetInventoryData());
                Assert(got == some[i].Gear, $"The {some[i].Class} made without a choice has today's kit, item by item", got);
            }
        }
    }

    private static CharacterCreationData Record(string className, KitKind kit, string packageId = null)
    {
        CharacterCreationData data = ReadyMadeCharacters.Get(className, 1);
        data.Kit = kit;
        data.PackageId = packageId;
        data.StartingGold = 77;
        return data;
    }

    private static void TestCreation(GameManager gm, CharacterController[] party)
    {
        int gold = gm.PartyGold;
        var dice = new List<int>();
        Forced(true, () =>
        {
            gm.Harness_SetupPartyFromCreation(new[]
            {
                Record("Fighter", KitKind.Package, "fighter_greatsword"), Record("Cleric", KitKind.Package, "cleric"),
                Record("Cleric", KitKind.RolledGold), Record("Wizard", KitKind.Legacy, "wizard")
            });
            return 0;
        }, dice);
        string[] got = party.Select(c => Describe(c.GetInventoryData())).ToArray();
        Row cleric = Rows.First(r => r.Id == "cleric");
        Assert(got[0] == Rows.First(r => r.Id == "fighter_greatsword").Gear, "Creation gives the package on the record and nothing of the class's own kit", got[0]);
        Assert(got[1] == cleric.Gear + cleric.Added, "and a caster's pouch with it", got[1]);
        Assert(got[2] == "|", "With rolled gold he starts with nothing, without pouch and holy symbol too (R33)", got[2]);
        CharacterStats bare = party[2].Stats;
        Assert(bare.ArmorBonus == 0 && bare.ShieldBonus == 0 && bare.EquippedMainWeaponItem == null && bare.BaseDamageCount == 1 && bare.BaseDamageDice == 3,
            "and stands there unarmored and unarmed: none of his class's default armor, shield and weapon die is left",
            $"(armor {bare.ArmorBonus}, shield {bare.ShieldBonus}, {bare.BaseDamageCount}d{bare.BaseDamageDice})");
        Assert(got[3] == Legacy.First(l => l.Class == "Wizard").Gear, "The kind of kit decides, not a package id that was left on the record", got[3]);
        Assert(gm.PartyGold == gold + 8 + 4 + 77 && dice.Count == 3, "The purse gets a package's own gold, rolled now, and the gold rolled in place of one; the class's own kit has none (R32)",
            $"({gold} to {gm.PartyGold}, {dice.Count} dice)");
        Assert(Throws(() => gm.Harness_SetupPartyFromCreation(new[] { Record("Wizard", KitKind.Package, "fighter_shield") })), "A package of another class is an error (R31)");
    }

    /// <summary>What the ready-made characters carry with their packages (PHB p.162): the goods count, so the sorcerer (Strength 8) is no longer lightly loaded.</summary>
    private static void TestLoads(GameManager gm, CharacterController[] party)
    {
        var medium = new List<string>();
        for (int first = 0; first < Rows.Length; first += party.Length)
        {
            Row[] some = Rows.Skip(first).Take(party.Length).ToArray();
            gm.Harness_SetupPartyFromCreation(some.Select(r => Record(r.Class, KitKind.Package, r.Id)).ToArray());
            for (int i = 0; i < some.Length; i++)
            {
                CharacterStats s = party[i].Stats;
                Assert(s.CurrentEncumbrance <= EncumbranceLevel.Medium, $"The {some[i].Id} package is no heavy load", $"({s.TotalCarriedWeightLbs} of {s.MaxCarryWeightLbs} lb.)");
                if (s.CurrentEncumbrance == EncumbranceLevel.Medium)
                    medium.Add(some[i].Id);
            }
        }
        Assert(string.Join(", ", medium) == "bard, cleric, druid, sorcerer", "A medium load for four of the ready-made characters, a light one for the others", string.Join(", ", medium));
    }
}
}
#endif
