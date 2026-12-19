using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Regression coverage for Shocking Grasp +3 attack bonus against metal armor/bodies.
/// Run with ShockingGraspMetalBonusTests.RunAll().
/// </summary>
public static class ShockingGraspMetalBonusTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== SHOCKING GRASP METAL BONUS TESTS ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestBonusAppliesAgainstMetalArmor();
        TestBonusDoesNotApplyAgainstLeatherArmor();
        TestBonusAppliesAgainstMetalBody();
        TestBonusDoesNotApplyAgainstFleshBody();
        TestTouchAttackUsesSharedTerms();

        Debug.Log($"====== Shocking Grasp Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController CreateWizardController(string name)
    {
        var go = new GameObject($"ShockingGraspTest_{name}");
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();

        CharacterStats stats = new CharacterStats(
            name: name,
            level: 3,
            characterClass: "Wizard",
            str: 12, dex: 14, con: 12, wis: 12, intelligence: 16, cha: 10,
            bab: 2,
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 4,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 6,
            atkRange: 1,
            baseHitDieHP: 20,
            raceName: "Human");

        controller.Init(stats, Vector2Int.zero, null, null);
        inventory.Init(stats);

        return controller;
    }

    private static void DestroyController(CharacterController controller)
    {
        if (controller != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static SpellResult CastShockingGrasp(CharacterController caster, CharacterController target)
    {
        SpellData spell = SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP);
        return SpellCaster.Cast(
            spell,
            caster.Stats,
            target.Stats,
            metamagic: null,
            forceFriendlyTouchNoRoll: false,
            forceTargetToFailSave: false,
            casterController: caster,
            targetController: target);
    }

    /// <summary>
    /// Combat basics step 7 (CMB-235, CMB-249): a spell's touch or ray attack takes the shared attack terms (a typed bonus,
    /// the condition terms, the prone attacker's -4 in melee, the +4 against a helpless target in melee) and is rolled
    /// against the one per-attacker touch AC (a prone target's -4 against a melee touch, +4 against a ray), PHB p.151
    /// Tables 8-5 and 8-6, DMG p.301. Two controllers, destroyed after.
    /// </summary>
    private static void TestTouchAttackUsesSharedTerms()
    {
        CharacterController caster = null;
        CharacterController target = null;
        try
        {
            caster = CreateWizardController("SharedTermsCaster");
            target = CreateWizardController("SharedTermsTarget");
            caster.GridPosition = new Vector2Int(-70, -120);
            target.GridPosition = new Vector2Int(-69, -120);
            SpellData grasp = SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP);
            SpellData ray = SpellDatabase.GetSpell(SpellNames.RAY_OF_ENFEEBLEMENT);

            int Melee() => SpellCaster.SpellTouchAttack(grasp, caster, caster.Stats, target, target.Stats, false, false).Total;
            int Ranged() => SpellCaster.SpellTouchAttack(ray, caster, caster.Stats, target, target.Stats, true, false).Total;
            int MeleeAc() => SpellCaster.TouchAttackAC(target, target.Stats, caster, caster.Stats, false, default, out _, out _);
            int RangedAc() => SpellCaster.TouchAttackAC(target, target.Stats, caster, caster.Stats, true, default, out _, out _);

            int melee0 = Melee(), ranged0 = Ranged(), meleeAc0 = MeleeAc(), rangedAc0 = RangedAc();
            Assert(melee0 == caster.Stats.BaseAttackBonus + caster.Stats.STRMod + caster.Stats.SizeModifier
                && ranged0 == caster.Stats.BaseAttackBonus + caster.Stats.DEXMod + caster.Stats.SizeModifier,
                "An unmodified touch is BAB + Str (melee) or Dex (ray) + size", $"melee {melee0}, ray {ranged0}");
            Assert(meleeAc0 == target.Stats.TouchArmorClass && rangedAc0 == target.Stats.TouchArmorClass,
                "An unmodified touch AC is the target's touch AC", $"melee {meleeAc0}, ray {rangedAc0}, touch {target.Stats.TouchArmorClass}");

            caster.Stats.Bonuses.Set("cb7_bless", BonusTarget.AttackRoll, BonusType.Morale, 1, "Bless");
            Assert(Melee() == melee0 + 1 && Ranged() == ranged0 + 1, "Bless's +1 morale bonus reaches the touch and the ray (PHB p.205)",
                $"melee {Melee()}, ray {Ranged()}");
            caster.ApplyConditionDirect(CombatConditionType.Shaken, 3, "cb7 test");
            Assert(Melee() == melee0 - 1 && Ranged() == ranged0 - 1, "A shaken caster's touch and ray take -2 (DMG p.301; CMB-235)",
                $"melee {Melee()}, ray {Ranged()}");
            caster.ApplyConditionDirect(CombatConditionType.Prone, -1, "cb7 test");
            Assert(Melee() == melee0 - 5 && Ranged() == ranged0 - 1, "A prone caster's melee touch takes -4, its ray does not (PHB p.151)",
                $"melee {Melee()}, ray {Ranged()}");

            SpellResult cast = SpellCaster.Cast(grasp, caster.Stats, target.Stats, null, false, false, caster, target);
            Assert(cast.RequiredAttackRoll && cast.AttackTotal - cast.AttackRoll == melee0 - 5
                && !string.IsNullOrEmpty(cast.AttackTermsNote) && cast.AttackTermsNote.Contains("typed bonuses +1")
                && cast.AttackTermsNote.Contains("conditions -2") && cast.AttackTermsNote.Contains("prone -4"),
                "SpellCaster.Cast rolls with the shared terms and names them", $"mod {cast.AttackTotal - cast.AttackRoll}, note '{cast.AttackTermsNote}'");

            target.ApplyConditionDirect(CombatConditionType.Prone, -1, "cb7 test");
            Assert(MeleeAc() == meleeAc0 - 4 && RangedAc() == rangedAc0 + 4,
                "A prone target's touch AC is -4 against a melee touch and +4 against a ray (PHB p.151 Table 8-6)",
                $"melee {MeleeAc()}, ray {RangedAc()}");

            target.ApplyConditionDirect(CombatConditionType.Paralyzed, 3, "cb7 test");
            Assert(target.IsHelplessForCoupDeGrace() && Melee() == melee0 - 1 && Ranged() == ranged0 - 1,
                "A melee touch on a helpless target gets +4, a ray does not (DMG p.301; CMB-249)",
                $"melee {Melee()}, ray {Ranged()}");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
        }
    }

    private static void TestBonusAppliesAgainstMetalArmor()
    {
        CharacterController caster = null;
        CharacterController target = null;

        try
        {
            caster = CreateWizardController("MetalArmorCaster");
            target = CreateWizardController("MetalArmorTarget");
            target.GetComponent<InventoryComponent>().CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.CHAINMAIL), EquipSlot.Armor);

            SpellResult result = CastShockingGrasp(caster, target);

            Assert(result.SituationalAttackBonus == 3,
                "Shocking Grasp grants +3 against metal armor",
                $"expected +3, got {result.SituationalAttackBonus}");
            Assert(!string.IsNullOrWhiteSpace(result.SituationalAttackBonusSource) && result.SituationalAttackBonusSource.Contains("metal armor"),
                "Shocking Grasp logs metal armor bonus source",
                $"source='{result.SituationalAttackBonusSource}'");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
        }
    }

    private static void TestBonusDoesNotApplyAgainstLeatherArmor()
    {
        CharacterController caster = null;
        CharacterController target = null;

        try
        {
            caster = CreateWizardController("LeatherArmorCaster");
            target = CreateWizardController("LeatherArmorTarget");
            target.GetComponent<InventoryComponent>().CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.LEATHER_ARMOR), EquipSlot.Armor);

            SpellResult result = CastShockingGrasp(caster, target);

            Assert(result.SituationalAttackBonus == 0,
                "Shocking Grasp does not grant +3 against leather armor",
                $"expected +0, got {result.SituationalAttackBonus}");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
        }
    }

    private static void TestBonusAppliesAgainstMetalBody()
    {
        CharacterController caster = null;
        CharacterController target = null;

        try
        {
            caster = CreateWizardController("MetalBodyCaster");
            target = CreateWizardController("IronGolemTarget");
            target.Stats.CreatureType = "Construct";
            target.Stats.MaterialComposition = MaterialComposition.Metal;

            SpellResult result = CastShockingGrasp(caster, target);

            Assert(result.SituationalAttackBonus == 3,
                "Shocking Grasp grants +3 against metal-bodied target",
                $"expected +3, got {result.SituationalAttackBonus}");
            Assert(!string.IsNullOrWhiteSpace(result.SituationalAttackBonusSource) && result.SituationalAttackBonusSource.Contains("metal body"),
                "Shocking Grasp logs metal body bonus source",
                $"source='{result.SituationalAttackBonusSource}'");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
        }
    }

    private static void TestBonusDoesNotApplyAgainstFleshBody()
    {
        CharacterController caster = null;
        CharacterController target = null;

        try
        {
            caster = CreateWizardController("FleshBodyCaster");
            target = CreateWizardController("FleshGolemTarget");
            target.Stats.CreatureType = "Construct";
            target.Stats.MaterialComposition = MaterialComposition.Organic;

            SpellResult result = CastShockingGrasp(caster, target);

            Assert(result.SituationalAttackBonus == 0,
                "Shocking Grasp does not grant +3 against non-metal body",
                $"expected +0, got {result.SituationalAttackBonus}");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
        }
    }
}
}
