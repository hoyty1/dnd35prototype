using System.Linq;
using UnityEngine;

namespace Tests.Classes
{
/// <summary>
/// Batch 15 step 3 (CHR-117): CasterClassRegistry, the one list of casting-class facts, agrees with the class
/// definitions (ICharacterClass.IsSpellcaster for every class in ClassRegistry, the NPC classes included), gives each
/// class its key ability (R3: wizard INT, PHB p.56; cleric, druid, paladin, ranger WIS, PHB p.32, p.35, p.44, p.48; adept
/// WIS, DMG p.108; sorcerer, bard CHA, PHB p.54, p.28) and its tradition, and reads each class's own key score in a
/// multiclass character (PHB p.59). Runs in edit or Play mode.
/// </summary>
public static class CasterClassRegistryTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        Debug.Log("====== CASTER CLASS REGISTRY TESTS (batch 15 step 3) ======");

        TestAgreesWithClassDefinitions();
        TestFacts();
        TestMulticlassKeyScores();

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

    private static CharacterStats Build(string name, int wis, int intelligence, int cha)
        => new CharacterStats(name: name, level: 2, characterClass: "Wizard",
            str: 10, dex: 10, con: 10, wis: wis, intelligence: intelligence, cha: cha,
            bab: 1, armorBonus: 0, shieldBonus: 0, damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 12, raceName: "Human");

    private static void TestAgreesWithClassDefinitions()
    {
        foreach (ICharacterClass cls in ClassRegistry.GetAllClasses())
            Assert(CasterClassRegistry.IsCasterClass(cls.ClassName) == cls.IsSpellcaster,
                $"{cls.ClassName}: the registry and IsSpellcaster agree ({cls.IsSpellcaster})");
        foreach (CasterClassInfo info in CasterClassRegistry.All)
            Assert(ClassRegistry.GetClass(info.ClassName) != null, $"{info.ClassName} is a class of ClassRegistry");
        Assert(CasterClassRegistry.All.Select(i => i.ClassName.ToLowerInvariant()).Distinct().Count() == CasterClassRegistry.All.Count,
            "No class is listed twice");
    }

    private static void Is(string cls, CasterKind kind, AbilityType key, SpellcastingType tradition)
    {
        CasterClassInfo info = CasterClassRegistry.Get(cls);
        Assert(info != null && info.Kind == kind && info.KeyAbility == key && info.Tradition == tradition,
            $"{cls}: {kind}, {key}, {tradition}",
            info == null ? "not listed" : $"got {info.Kind}, {info.KeyAbility}, {info.Tradition}");
    }

    private static void TestFacts()
    {
        Is("Wizard", CasterKind.Prepared, AbilityType.INT, SpellcastingType.Arcane);
        Is("Cleric", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine);
        Is("Druid", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine);
        Is("Adept", CasterKind.Prepared, AbilityType.WIS, SpellcastingType.Divine);
        Is("Sorcerer", CasterKind.Spontaneous, AbilityType.CHA, SpellcastingType.Arcane);
        Is("Bard", CasterKind.Spontaneous, AbilityType.CHA, SpellcastingType.Arcane);
        Is("Paladin", CasterKind.Partial, AbilityType.WIS, SpellcastingType.Divine);
        Is("Ranger", CasterKind.Partial, AbilityType.WIS, SpellcastingType.Divine);

        Assert(CasterClassRegistry.Get("cleric") != null && CasterClassRegistry.Get(" Druid ") != null, "Names match in any case, trimmed");
        Assert(CasterClassRegistry.Get("Fighter") == null && CasterClassRegistry.Get(null) == null, "A non-caster and null are not listed");
        Assert(CasterClassRegistry.Get("Cleric").HasDomains && !CasterClassRegistry.Get("Druid").HasDomains, "Only the cleric has domains");
        Assert(CasterClassRegistry.Get("Wizard").HasSpecialistSlots && !CasterClassRegistry.Get("Sorcerer").HasSpecialistSlots,
            "Only the wizard has specialist slots");
        Assert(CasterClassRegistry.Get("Cleric").Conversion == CasterConversion.CureInflict
            && CasterClassRegistry.Get("Druid").Conversion == CasterConversion.SummonNatureAlly
            && CasterClassRegistry.Get("Wizard").Conversion == CasterConversion.None, "Conversions: cleric cure/inflict, druid summon nature's ally");
        Assert(CasterClassRegistry.Get("Ranger").CasterLevelFor(3) == 0 && CasterClassRegistry.Get("Ranger").CasterLevelFor(4) == 2
            && CasterClassRegistry.Get("Paladin").CasterLevelFor(9) == 4, "A paladin or ranger's caster level is half the class level from 4th (PHB p.44, p.48)");
        Assert(CasterClassRegistry.Get("Wizard").CasterLevelFor(5) == 5, "A full caster's caster level is its class level");

        CharacterStats stats = Build("Reg Wizard", 10, 10, 10);
        Assert(stats.GetSpellcastingKind("Adept") == SpellcastingType.Divine, "GetSpellcastingKind: an adept casts divine spells (DMG p.108)");
        Assert(stats.GetSpellcastingKind("Bard") == SpellcastingType.Arcane && stats.GetSpellcastingKind("Ranger") == SpellcastingType.Divine,
            "GetSpellcastingKind reads the registry");
    }

    private static void TestMulticlassKeyScores()
    {
        CharacterStats stats = Build("Multi Caster", 14, 16, 12);
        Assert(CasterClassRegistry.KeyScore(stats, "Wizard") == 16 && stats.GetCastingModifierFor("Wizard") == 3, "Wizard reads Int 16 (+3)");
        Assert(CasterClassRegistry.KeyScore(stats, "Cleric") == 14 && stats.GetCastingModifierFor("Cleric") == 2, "Cleric reads Wis 14 (+2), not Int (CHR-117)");
        Assert(CasterClassRegistry.KeyScore(stats, "Sorcerer") == 12 && stats.GetCastingModifierFor("Sorcerer") == 1, "Sorcerer reads Cha 12 (+1)");
        Assert(CasterClassRegistry.KeyScore(stats, "Fighter") == CharacterStats.NO_SCORE && stats.GetCastingModifierFor("Fighter") == 0,
            "A non-caster has no key score");
        Assert(CasterClassRegistry.KeyScoreAllows(stats, "Cleric", 4) && !CasterClassRegistry.KeyScoreAllows(stats, "Cleric", 5),
            "Wis 14 reaches 4th-level cleric spells, not 5th (PHB p.32)");
        Assert(CasterClassRegistry.KeyScoreAllows(stats, "Fighter", 9), "An unlisted class is not tested");
    }
}
}
