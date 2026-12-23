using UnityEngine;
using Tests.Utilities;

namespace Tests.Services
{
/// <summary>
/// Unit tests for EconomyService — verifies gold transactions, shop pricing,
/// CanAfford logic, and buy/sell operations per D&amp;D 3.5e rules.
/// Run with EconomyServiceTests.RunAll().
/// </summary>
public static class EconomyServiceTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== ECONOMY SERVICE TESTS ======");

        TestHelpers.EnsureCoreDatabasesInitialized();

        TestInitialGold();
        TestAddGold();
        TestAddGoldZero();
        TestAddGoldNegative();
        TestSpendGoldSuccess();
        TestSpendGoldFailure();
        TestSpendGoldExact();
        TestSpendGoldZero();
        TestCanAfford();
        TestCanAffordExact();
        TestCanAffordZero();
        TestCanAffordNegative();
        TestGoldClampedToZero();
        TestBuyPrice();
        TestSellPrice();
        TestSellPriceHalfRounding();
        TestBuyPriceNull();
        TestSellPriceNull();
        TestOnGoldChangedEvent();
        TestPrintedWeaponPrices();
        TestSpecialMaterialPrices();

        Debug.Log($"====== Economy Service Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  ✅ PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  ❌ FAIL: {testName} {detail}");
        }
    }

    private static EconomyService CreateService(int startingGold = 1000)
    {
        var go = new GameObject("EconomyTest");
        var service = go.AddComponent<EconomyService>();
        // Use null GameManager and CombatUI for unit tests
        service.Initialize(null, () => null, startingGold);
        return service;
    }

    private static void DestroyService(EconomyService service)
    {
        if (service != null && service.gameObject != null)
            Object.DestroyImmediate(service.gameObject);
    }

    // ===== INITIAL STATE =====

    private static void TestInitialGold()
    {
        var svc = CreateService(500);
        Assert(svc.PartyGold == 500, "Initial gold = 500", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    // ===== ADD GOLD =====

    private static void TestAddGold()
    {
        var svc = CreateService(100);
        svc.AddGold(250);
        Assert(svc.PartyGold == 350, "Add 250 gold: 100 + 250 = 350", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    private static void TestAddGoldZero()
    {
        var svc = CreateService(100);
        svc.AddGold(0);
        Assert(svc.PartyGold == 100, "Add 0 gold: no change", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    private static void TestAddGoldNegative()
    {
        var svc = CreateService(100);
        svc.AddGold(-50);
        Assert(svc.PartyGold == 100, "Add negative gold: no change", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    // ===== SPEND GOLD =====

    private static void TestSpendGoldSuccess()
    {
        var svc = CreateService(500);
        bool success = svc.SpendGold(200);
        Assert(success, "Spend 200 from 500: success");
        Assert(svc.PartyGold == 300, "After spend: 500 - 200 = 300", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    private static void TestSpendGoldFailure()
    {
        var svc = CreateService(100);
        bool success = svc.SpendGold(200);
        Assert(!success, "Spend 200 from 100: fails");
        Assert(svc.PartyGold == 100, "After failed spend: gold unchanged", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    private static void TestSpendGoldExact()
    {
        var svc = CreateService(100);
        bool success = svc.SpendGold(100);
        Assert(success, "Spend exact amount: success");
        Assert(svc.PartyGold == 0, "After exact spend: gold = 0", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    private static void TestSpendGoldZero()
    {
        var svc = CreateService(100);
        bool success = svc.SpendGold(0);
        Assert(success, "Spend 0: success");
        Assert(svc.PartyGold == 100, "Spend 0: gold unchanged", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    // ===== CAN AFFORD =====

    private static void TestCanAfford()
    {
        var svc = CreateService(500);
        Assert(svc.CanAfford(200), "Can afford 200 with 500 gold");
        Assert(!svc.CanAfford(600), "Cannot afford 600 with 500 gold");
        DestroyService(svc);
    }

    private static void TestCanAffordExact()
    {
        var svc = CreateService(100);
        Assert(svc.CanAfford(100), "Can afford exact amount");
        DestroyService(svc);
    }

    private static void TestCanAffordZero()
    {
        var svc = CreateService(0);
        Assert(svc.CanAfford(0), "Can afford 0 with 0 gold");
        DestroyService(svc);
    }

    private static void TestCanAffordNegative()
    {
        var svc = CreateService(0);
        Assert(svc.CanAfford(-1), "Can afford negative amount (trivially true)");
        DestroyService(svc);
    }

    // ===== GOLD CLAMPING =====

    private static void TestGoldClampedToZero()
    {
        var svc = CreateService(0);
        svc.PartyGold = -100;
        Assert(svc.PartyGold == 0, "Negative gold clamped to 0", $"got {svc.PartyGold}");
        DestroyService(svc);
    }

    // ===== PRICING =====

    /// <summary>Weapon prices of PHB Table 7-5 (p.116-117), in whole gp: the dart's 5 sp counts as 1.</summary>
    private static void TestPrintedWeaponPrices()
    {
        var prices = new (string id, int gp)[]
        {
            ("gauntlet", 2), ("sickle", 6), ("mace_heavy", 12), ("shortspear", 1), ("longspear", 5), ("dart", 1),
            ("handaxe", 6), ("flail_light", 8), ("trident", 15), ("warpick", 8), ("greatclub", 5), ("glaive", 8),
            ("guisarme", 9), ("halberd", 10), ("ranseur", 10), ("spiked_chain", 25), ("whip", 1),
            ("composite_shortbow", 75), ("composite_shortbow_2", 225), ("composite_longbow", 100), ("composite_longbow_2", 300),
        };
#pragma warning disable CS0618 // string item ids: most of these have no ItemID value
        foreach (var p in prices)
        {
            ItemData item = ItemDatabase.Get(p.id);
            Assert(item != null && item.BasePriceGp == p.gp, $"{p.id} costs {p.gp} gp (PHB p.116-117)", item == null ? "not in the database" : $"got {item.BasePriceGp}");
        }
#pragma warning restore CS0618
    }

    /// <summary>
    /// Special material prices, DMG p.283-285. The darkwood shield (257 gp), adamantine breastplate (10,200 gp) and mithral
    /// shirt (1,100 gp) are also priced as items at DMG p.220-221.
    /// </summary>
    private static void TestSpecialMaterialPrices()
    {
#pragma warning disable CS0618 // string item ids
        void Weapon(string id, ItemMaterialType material, bool masterwork, int gp, bool isMasterwork, string page)
        {
            ItemData item = ItemMaterialFactory.CreateMaterialWeapon(ItemDatabase.CloneItem(id), material, masterwork);
            Assert(item != null && item.BasePriceGp == gp && item.IsMasterwork == isMasterwork,
                $"{(masterwork ? "Masterwork " : "")}{material} {id}: {gp} gp ({page})", item == null ? "null" : $"got {item.BasePriceGp}, masterwork {item.IsMasterwork}");
        }
        void Armor(string id, ItemMaterialType material, int gp, string page)
        {
            ItemData basis = ItemDatabase.CloneItem(id);
            // No shield in the database is tagged as wood or metal yet (ITM-179), so the price check tags its own copy.
            if (material == ItemMaterialType.Darkwood && basis != null)
                basis.ArmorMaterial = ArmorMaterialType.NonMetal;
            ItemData item = ItemMaterialFactory.CreateMaterialArmor(basis, material);
            Assert(item != null && item.BasePriceGp == gp && item.IsMasterwork, $"{material} {id}: {gp} gp, masterwork ({page})",
                item == null ? "null" : $"got {item.BasePriceGp}, masterwork {item.IsMasterwork}");
        }

        Weapon("dagger", ItemMaterialType.AlchemicalSilver, false, 22, false, "DMG p.285: light +20");
        Weapon("longsword", ItemMaterialType.AlchemicalSilver, false, 105, false, "DMG p.285: one-handed +90");
        Weapon("greatsword", ItemMaterialType.AlchemicalSilver, false, 230, false, "DMG p.285: two-handed +180");
        Weapon("longsword", ItemMaterialType.AlchemicalSilver, true, 405, true, "DMG p.285, masterwork +300 PHB p.122");
        Weapon("longsword", ItemMaterialType.ColdIron, false, 30, false, "DMG p.284: twice the normal price");
        Weapon("longsword", ItemMaterialType.Adamantine, false, 3015, true, "DMG p.283: +3,000, masterwork included");
        Weapon("longsword", ItemMaterialType.Mithral, false, 2015, true, "DMG p.284: +500 per lb, masterwork included");
        Weapon("club", ItemMaterialType.Darkwood, false, 330, true, "DMG p.283: masterwork +300, +10 per lb");
        Armor("shield_heavy_wooden", ItemMaterialType.Darkwood, 257, "DMG p.283");
        Armor("breastplate", ItemMaterialType.Adamantine, 10200, "DMG p.283");
        Armor("chain_shirt", ItemMaterialType.Mithral, 1100, "DMG p.284");
#pragma warning restore CS0618
    }

    private static void TestBuyPrice()
    {
        var svc = CreateService();
        var item = ItemDatabase.Get("longsword");
        if (item != null)
        {
            int price = svc.GetBuyPrice(item);
            Assert(price == item.BasePriceGp, $"Buy price = base price ({item.BasePriceGp} gp)", $"got {price}");
        }
        else
        {
            Assert(true, "Buy price: longsword not in DB (skip)");
        }
        DestroyService(svc);
    }

    private static void TestSellPrice()
    {
        var svc = CreateService();
        var item = ItemDatabase.Get("longsword");
        if (item != null)
        {
            int sell = svc.GetSellPrice(item);
            int expected = item.BasePriceGp / 2;
            Assert(sell == expected, $"Sell price = half base ({expected} gp)", $"got {sell}");
        }
        else
        {
            Assert(true, "Sell price: longsword not in DB (skip)");
        }
        DestroyService(svc);
    }

    private static void TestSellPriceHalfRounding()
    {
        var svc = CreateService();
        // Create an item with odd price to test floor division
        var item = new ItemData();
        item.Name = "TestOddItem";
        item.BasePriceGp = 15; // 15 / 2 = 7 (integer division)
        int sell = svc.GetSellPrice(item);
        Assert(sell == 7, "Sell price floors: 15/2 = 7", $"got {sell}");
        DestroyService(svc);
    }

    private static void TestBuyPriceNull()
    {
        var svc = CreateService();
        int price = svc.GetBuyPrice(null);
        Assert(price == 0, "Null item buy price = 0", $"got {price}");
        DestroyService(svc);
    }

    private static void TestSellPriceNull()
    {
        var svc = CreateService();
        int price = svc.GetSellPrice(null);
        Assert(price == 0, "Null item sell price = 0", $"got {price}");
        DestroyService(svc);
    }

    // ===== EVENTS =====

    private static void TestOnGoldChangedEvent()
    {
        var svc = CreateService(100);
        int eventFiredCount = 0;
        int lastGoldValue = -1;

        svc.OnGoldChanged += gold =>
        {
            eventFiredCount++;
            lastGoldValue = gold;
        };

        svc.AddGold(50);
        Assert(eventFiredCount == 1, "OnGoldChanged fired on AddGold", $"count={eventFiredCount}");
        Assert(lastGoldValue == 150, "OnGoldChanged reports new total", $"got {lastGoldValue}");

        svc.SpendGold(30);
        Assert(eventFiredCount == 2, "OnGoldChanged fired on SpendGold", $"count={eventFiredCount}");
        Assert(lastGoldValue == 120, "OnGoldChanged reports after spend", $"got {lastGoldValue}");

        DestroyService(svc);
    }
}
}
