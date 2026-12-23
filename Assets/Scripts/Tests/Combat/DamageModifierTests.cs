using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Test suite for D&D 3.5 damage modifier calculations.
/// Run by calling DamageModifierTests.RunAll() from any MonoBehaviour.
/// </summary>
public static class DamageModifierTests
{
    private static int _passed = 0;
    private static int _failed = 0;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== D&D 3.5 Damage Modifier Tests ======");

        // Initialize databases
        RaceDatabase.Init();
        ItemDatabase.Init();

        TestGreatswordDamageModifier();
        TestLongswordDamageModifier();
        TestShortbowNoStrDamage();
        TestCompositeLongbow2Capped();
        TestCompositeLongbow2LowStr();
        TestJavelinThrownStr();
        TestOffHandHalfStr();
        TestOffHandNegativeStrNotMultiplied();
        TestQuarterstaffTwoHanded();
        TestTwoHandedNegativeStrNotMultiplied();
        TestUnarmedStrike();
        TestSlingNoStr();
        TestCrossbowNoStr();
        TestTorchNoStrDamage();
        TestTorchDamageModifierDescription();
        TestDartThrown();
        TestCompositeRating0();
        TestNegativeStrComposite();
        TestDamageModifierDescriptions();
        TestWeaponPropertiesSet();

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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

    // Create a test character with specific STR
    private static CharacterStats MakeChar(int str, string raceName = "Human")
    {
        return new CharacterStats("TestChar", 3, "Fighter",
            str, 14, 14, 10, 10, 10,
            3, 0, 0,
            8, 1, 0,
            6, 1, 24,
            raceName);
    }

    // ======== Test Cases ========

    static void TestGreatswordDamageModifier()
    {
        // Fighter with STR 18 (+4) using Greatsword: 1.5× STR = +6
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.GREATSWORD);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 6, "Greatsword 1.5x STR (STR 18, +4 mod, 1.5x = +6)", $"got {mod}");
        Assert(weapon.DmgModType == DamageModifierType.StrengthOneAndHalf, "Greatsword DmgModType is StrengthOneAndHalf");
    }

    static void TestLongswordDamageModifier()
    {
        // Fighter with STR 18 (+4) using Longsword: full STR = +4
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.LONGSWORD);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 4, "Longsword full STR (STR 18, +4)", $"got {mod}");
        Assert(weapon.DmgModType == DamageModifierType.Strength, "Longsword DmgModType is Strength");
    }

    static void TestShortbowNoStrDamage()
    {
        // Rogue with STR 12 (+1) using Shortbow: no STR = 0
        var stats = MakeChar(12);
        var weapon = ItemDatabase.Get(ItemIDs.SHORTBOW);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 0, "Shortbow no STR modifier (STR 12)", $"got {mod}");
        Assert(weapon.DmgModType == DamageModifierType.None, "Shortbow DmgModType is None");
    }

    static void TestCompositeLongbow2Capped()
    {
        // Fighter with STR 18 (+4) using Composite Longbow +2: capped at +2
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.COMPOSITE_LONGBOW_2);
        Assert(weapon != null, "Composite Longbow +2 exists in database");
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 2, "Composite Longbow +2 caps STR +4 to +2", $"got {mod}");
        Assert(weapon.CompositeRating == 2, "Composite Longbow +2 has rating 2", $"got {weapon.CompositeRating}");
    }

    static void TestCompositeLongbow2LowStr()
    {
        // Fighter with STR 12 (+1) using Composite Longbow +2: only +1 (lower than rating)
        var stats = MakeChar(12);
        var weapon = ItemDatabase.Get(ItemIDs.COMPOSITE_LONGBOW_2);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 1, "Composite Longbow +2 with STR +1 gives +1", $"got {mod}");
    }

    static void TestJavelinThrownStr()
    {
        // Fighter with STR 18 (+4) throwing Javelin: full STR = +4
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.JAVELIN);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 4, "Javelin thrown full STR (STR 18, +4)", $"got {mod}");
        Assert(weapon.IsThrown, "Javelin is marked as thrown");
        Assert(weapon.DmgModType == DamageModifierType.Strength, "Javelin DmgModType is Strength");
    }

    static void TestOffHandHalfStr()
    {
        // Rogue with STR 12 (+1) dual wielding, off-hand: 0.5× STR +1 = +0
        var stats = MakeChar(12);
        var weapon = ItemDatabase.Get(ItemIDs.DAGGER);
        int mod = stats.GetWeaponDamageModifier(weapon, isOffHand: true);
        Assert(mod == 0, "Off-hand dagger 0.5× STR +1 = +0 (rounded down)", $"got {mod}");
    }

    static void TestOffHandNegativeStrNotMultiplied()
    {
        // D&D 3.5: off-hand multiplies STR bonuses only; penalties apply in full.
        var stats = MakeChar(6); // -2 STR mod
        var weapon = ItemDatabase.Get(ItemIDs.DAGGER);
        int mod = stats.GetWeaponDamageModifier(weapon, isOffHand: true);
        Assert(mod == -2, "Off-hand dagger with STR -2 keeps full penalty (not halved)", $"got {mod}");
    }

    static void TestQuarterstaffTwoHanded()
    {
        // Quarterstaff is two-handed: 1.5× STR
        var stats = MakeChar(16); // +3 STR mod, 1.5x = +4
        var weapon = ItemDatabase.Get(ItemIDs.QUARTERSTAFF);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 4, "Quarterstaff 1.5x STR (STR 16, +3 mod, 1.5x = +4)", $"got {mod}");
        Assert(weapon.IsTwoHanded, "Quarterstaff is two-handed");
        Assert(weapon.DmgModType == DamageModifierType.StrengthOneAndHalf, "Quarterstaff DmgModType is StrengthOneAndHalf");
    }

    static void TestTwoHandedNegativeStrNotMultiplied()
    {
        // D&D 3.5: two-handed multiplies STR bonuses only; penalties apply in full.
        var stats = MakeChar(8); // -1 STR mod
        var weapon = ItemDatabase.Get(ItemIDs.GREATSWORD);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == -1, "Greatsword with STR -1 keeps full penalty (not 1.5x)", $"got {mod}");
    }

    static void TestUnarmedStrike()
    {
        // Unarmed strike: full STR
        var stats = MakeChar(14); // +2
        var weapon = ItemDatabase.Get(ItemIDs.UNARMED_STRIKE);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 2, "Unarmed Strike full STR (STR 14, +2)", $"got {mod}");
        Assert(weapon.DmgModType == DamageModifierType.Strength, "Unarmed Strike DmgModType is Strength");
    }

    static void TestSlingNoStr()
    {
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.SLING);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 0, "Sling no STR modifier", $"got {mod}");
        Assert(weapon.DmgModType == DamageModifierType.None, "Sling DmgModType is None");
    }

    static void TestCrossbowNoStr()
    {
        var stats = MakeChar(18);
        var weapon = ItemDatabase.Get(ItemIDs.CROSSBOW_LIGHT);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 0, "Light Crossbow no STR modifier", $"got {mod}");

        weapon = ItemDatabase.Get(ItemIDs.CROSSBOW_HEAVY);
        mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 0, "Heavy Crossbow no STR modifier", $"got {mod}");
    }

    static void TestTorchNoStrDamage()
    {
        var strong = MakeChar(18); // +4
        var weak = MakeChar(8);    // -1
        var torch = ItemDatabase.Get(ItemIDs.TORCH);

        Assert(torch != null, "Torch exists in database");
        Assert(torch != null && torch.Type == ItemType.Weapon, "Torch is registered as a weapon", torch == null ? "null" : torch.Type.ToString());
        Assert(torch != null && torch.WeaponCat == WeaponCategory.Melee, "Torch is a melee weapon", torch == null ? "null" : torch.WeaponCat.ToString());
        Assert(torch != null && torch.DamageType == "fire", "Torch deals fire damage", torch == null ? "null" : torch.DamageType);

        int strongMod = strong.GetWeaponDamageModifier(torch);
        int weakMod = weak.GetWeaponDamageModifier(torch);
        int offHandStrongMod = strong.GetWeaponDamageModifier(torch, isOffHand: true);

        Assert(strongMod == 0, "Torch ignores positive STR to damage", $"got {strongMod}");
        Assert(weakMod == 0, "Torch ignores negative STR to damage", $"got {weakMod}");
        Assert(offHandStrongMod == 0, "Torch off-hand also ignores STR to damage", $"got {offHandStrongMod}");
    }

    static void TestTorchDamageModifierDescription()
    {
        var stats = MakeChar(14);
        var torch = ItemDatabase.Get(ItemIDs.TORCH);
        string desc = stats.GetDamageModifierDescription(torch);
        Assert(desc == "no STR modifier", "Torch damage description explicitly shows no STR modifier", $"got '{desc}'");
    }

    static void TestDartThrown()
    {
        var stats = MakeChar(16); // +3
        var weapon = ItemDatabase.Get(ItemIDs.DART);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 3, "Dart thrown full STR (STR 16, +3)", $"got {mod}");
        Assert(weapon.IsThrown, "Dart is marked as thrown");
    }

    static void TestCompositeRating0()
    {
        // Composite longbow +0: no STR bonus even with high STR
        var stats = MakeChar(18); // +4
        var weapon = ItemDatabase.Get(ItemIDs.COMPOSITE_LONGBOW);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == 0, "Composite Longbow +0 gives +0 even with STR +4", $"got {mod}");
        Assert(weapon.CompositeRating == 0, "Base composite longbow has rating 0");
    }

    static void TestNegativeStrComposite()
    {
        // Negative STR with composite bow: negative still applies
        var stats = MakeChar(8); // -1 STR mod
        var weapon = ItemDatabase.Get(ItemIDs.COMPOSITE_LONGBOW_2);
        int mod = stats.GetWeaponDamageModifier(weapon);
        Assert(mod == -1, "Composite Longbow +2 with STR -1 gives -1 (negative still applies)", $"got {mod}");
    }

    static void TestDamageModifierDescriptions()
    {
        var stats = MakeChar(14);

        // Greatsword → "1.5× STR"
        var gs = ItemDatabase.Get(ItemIDs.GREATSWORD);
        Assert(stats.GetDamageModifierDescription(gs) == "1.5× STR", "Greatsword desc is '1.5× STR'");

        // Longsword → "STR"
        var ls = ItemDatabase.Get(ItemIDs.LONGSWORD);
        Assert(stats.GetDamageModifierDescription(ls) == "STR", "Longsword desc is 'STR'");

        // Shortbow → ""
        var sb = ItemDatabase.Get(ItemIDs.SHORTBOW);
        Assert(stats.GetDamageModifierDescription(sb) == "", "Shortbow desc is empty");

        // Javelin → "thrown, STR"
        var jav = ItemDatabase.Get(ItemIDs.JAVELIN);
        Assert(stats.GetDamageModifierDescription(jav) == "thrown, STR", "Javelin desc is 'thrown, STR'");

        // Composite longbow +2 → "composite +2"
        var cl2 = ItemDatabase.Get(ItemIDs.COMPOSITE_LONGBOW_2);
        Assert(stats.GetDamageModifierDescription(cl2) == "composite +2", "Composite Longbow +2 desc is 'composite +2'");

        // Off-hand → "0.5× STR"
        Assert(stats.GetDamageModifierDescription(ls, isOffHand: true) == "0.5× STR", "Off-hand desc is '0.5× STR'");
    }

    static void TestWeaponPropertiesSet()
    {
        // Verify all weapon types have DmgModType set (not default for melee)
        string[] meleeWeapons = { ItemIDs.LONGSWORD, ItemIDs.RAPIER, ItemIDs.SCIMITAR, ItemIDs.BATTLEAXE, ItemIDs.WARHAMMER,
            ItemIDs.MACE_HEAVY, ItemIDs.MORNINGSTAR, ItemIDs.SHORTSPEAR, ItemIDs.CLUB, ItemIDs.SICKLE, ItemIDs.MACE_LIGHT };
        foreach (var id in meleeWeapons)
        {
            var w = ItemDatabase.Get(id);
            Assert(w != null && w.DmgModType == DamageModifierType.Strength,
                $"{id} has Strength DmgModType", w == null ? "null" : w.DmgModType.ToString());
        }

        string[] twoHandedWeapons = { ItemIDs.GREATSWORD, ItemIDs.GREATAXE, ItemIDs.GREATCLUB, ItemIDs.FALCHION,
            ItemIDs.FLAIL_HEAVY, ItemIDs.GLAIVE, ItemIDs.QUARTERSTAFF, ItemIDs.SPEAR };
        foreach (var id in twoHandedWeapons)
        {
            var w = ItemDatabase.Get(id);
            Assert(w != null && w.DmgModType == DamageModifierType.StrengthOneAndHalf,
                $"{id} has StrengthOneAndHalf DmgModType", w == null ? "null" : w.DmgModType.ToString());
        }

        string[] rangedNone = { ItemIDs.LONGBOW, ItemIDs.SHORTBOW, ItemIDs.CROSSBOW_LIGHT, ItemIDs.CROSSBOW_HEAVY, ItemIDs.SLING };
        foreach (var id in rangedNone)
        {
            var w = ItemDatabase.Get(id);
            Assert(w != null && w.DmgModType == DamageModifierType.None,
                $"{id} has None DmgModType", w == null ? "null" : w.DmgModType.ToString());
        }

        var torch = ItemDatabase.Get(ItemIDs.TORCH);
        Assert(torch != null && torch.NoStrengthToDamage, "Torch has no-strength-to-damage flag", torch == null ? "null" : torch.NoStrengthToDamage.ToString());
        Assert(torch != null && torch.DmgModType == DamageModifierType.None, "Torch uses None DmgModType for fixed damage", torch == null ? "null" : torch.DmgModType.ToString());

        string[] thrownWeapons = { ItemIDs.JAVELIN, ItemIDs.DART, ItemIDs.DAGGER, ItemIDs.SHORTSPEAR, ItemIDs.TRIDENT, ItemIDs.SPEAR };
        foreach (var id in thrownWeapons)
        {
            var w = ItemDatabase.Get(id);
            Assert(w != null && w.IsThrown,
                $"{id} is marked as thrown", w == null ? "null" : w.IsThrown.ToString());
            Assert(w != null && w.IsThrowable,
                $"{id} IsThrowable alias mirrors IsThrown", w == null ? "null" : w.IsThrowable.ToString());
            Assert(w != null && w.ThrowRangeIncrement == w.RangeIncrement,
                $"{id} ThrowRangeIncrement alias mirrors RangeIncrement", w == null ? "null" : $"{w.ThrowRangeIncrement} vs {w.RangeIncrement}");
        }

        var handaxe = ItemDatabase.Get(ItemIDs.HANDAXE);
        Assert(handaxe != null && !handaxe.IsThrown && handaxe.RangeIncrement == 0,
            "The handaxe has no range increment: not a thrown weapon (PHB p.116)", handaxe == null ? "null" : $"{handaxe.IsThrown}, {handaxe.RangeIncrement}");

        // Composite bow variants exist
        for (int r = 1; r <= 4; r++)
        {
            var cl = ItemDatabase.Get($"composite_longbow_{r}");
            Assert(cl != null, $"composite_longbow_{r} exists");
            Assert(cl != null && cl.CompositeRating == r, $"composite_longbow_{r} has rating {r}");

            var cs = ItemDatabase.Get($"composite_shortbow_{r}");
            Assert(cs != null, $"composite_shortbow_{r} exists");
            Assert(cs != null && cs.CompositeRating == r, $"composite_shortbow_{r} has rating {r}");
        }
    }
}

}
