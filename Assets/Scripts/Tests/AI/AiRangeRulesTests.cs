#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DND35.AI;
using DND35.AI.Profiles;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.AI
{
/// <summary>
/// Batch 15 step 2 (AI-038; docs/designs/npc_spellcasting_batch15.md step 2): AiRangeRules.ProfilePreferredRange, the
/// preferred range of a profile with a fixed one (SpellcasterAIProfile, VampireAIProfile, DragonAIProfile).
/// <list type="bullet">
/// <item>Which profiles have a fixed range, and which behaviours make a melee routine (the dragon's routine always does).</item>
/// <item>A caster with a castable combat spell (a sorcerer who knows Magic Missile) keeps its 6 squares on the ranged
/// routine, and reports its reach on a melee routine; one whose only castable spell is a touch spell (Shocking Grasp) has
/// no ranged means (the turn's own routing test, AIService.HasRangedMeans) and reports its reach on the Ranged and
/// RangedKiter routines too.</item>
/// <item>Warrior-class creatures with the Spellcaster profile and no spells report their reach on every routine; one with a
/// throwable dagger keeps the range on the ranged routine (it can fight from there).</item>
/// <item>The ogre mage (its definition: the Spellcaster archetype, the aggressive melee behaviour, no spells) gets
/// SpellcasterAIProfile; a Large creature with a greatsword like it reports reach 2.</item>
/// <item>The vampire (VampireAIProfile; spells and all) and the dragons (DragonAIProfile, on any behaviour) report reach.</item>
/// <item>No fixed-range profile has the Ranged combat style, so AIProfile.ScoreTarget's routed read changes nothing today.</item>
/// <item>Every other profile keeps its range (the Evoker on a melee routine keeps 6), and a profile-less creature gets 0.</item>
/// </list>
/// The drider is not used: it is a RangedKiter with a shortbow, and gains spells at step 9. Play mode
/// (CharacterController.Init, TST-009).
/// </summary>
public static class AiRangeRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== AI RANGE RULES TESTS (batch 15 step 2) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();

        var made = new List<Object>();
        try
        {
            TestProfileKinds(made);
            TestCasterWithSpells(made);
            TestWarriorCastersWithoutSpells(made);
            TestOgreMage(made);
            TestVampireAndDragons(made);
            TestOtherProfiles(made);
        }
        finally
        {
            foreach (Object o in made)
            {
                if (o == null)
                    continue;
                if (o is CharacterController c)
                    Object.DestroyImmediate(c.gameObject);
                else
                    Object.DestroyImmediate(o);
            }
        }

        Debug.Log($"====== AI Range Rules Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static T Profile<T>(List<Object> made) where T : AIProfile
    {
        T p = AIProfile.CreateRuntime<T>();
        made.Add(p);
        return p;
    }

    private static void TestProfileKinds(List<Object> made)
    {
        var spellcaster = Profile<SpellcasterAIProfile>(made);
        var vampire = Profile<VampireAIProfile>(made);
        var dragon = Profile<DragonAIProfile>(made);
        Assert(AiRangeRules.HasFixedPreferredRange(spellcaster) && AiRangeRules.HasFixedPreferredRange(vampire) && AiRangeRules.HasFixedPreferredRange(dragon),
            "SpellcasterAIProfile, VampireAIProfile and DragonAIProfile have a fixed preferred range");
        Assert(spellcaster.Movement.PreferredRangeSquares == 6 && vampire.Movement.PreferredRangeSquares == 2 && dragon.Movement.PreferredRangeSquares == 2,
            "their fixed ranges are 6, 2 and 2 squares");
        bool othersNot = !AiRangeRules.HasFixedPreferredRange(Profile<EvokerAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<NecromancerAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<HealerAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<LichAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<AbjurerAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<RangedAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(Profile<HumanoidAIProfile>(made))
                         && !AiRangeRules.HasFixedPreferredRange(null);
        Assert(othersNot, "the Ranged-Role casting subclasses, the Ranged and Humanoid profiles and no profile have none");
        Assert(spellcaster.CombatStyle != CombatStyle.Ranged && vampire.CombatStyle != CombatStyle.Ranged && dragon.CombatStyle != CombatStyle.Ranged,
            "no fixed-range profile has the Ranged combat style (ScoreTarget's ranged term never reads the helper's reach today)");

        Assert(AiRangeRules.RunsMeleeRoutine(spellcaster, NPCAIBehavior.AggressiveMelee) && AiRangeRules.RunsMeleeRoutine(spellcaster, NPCAIBehavior.DefensiveMelee),
            "a Spellcaster profile on AggressiveMelee or DefensiveMelee runs a melee routine");
        Assert(!AiRangeRules.RunsMeleeRoutine(spellcaster, NPCAIBehavior.RangedKiter) && !AiRangeRules.RunsMeleeRoutine(spellcaster, NPCAIBehavior.Ranged),
            "on RangedKiter or Ranged it runs the ranged routine");
        Assert(AiRangeRules.RunsMeleeRoutine(dragon, NPCAIBehavior.RangedKiter) && AiRangeRules.RunsMeleeRoutine(dragon, NPCAIBehavior.AggressiveMelee),
            "a dragon runs its own routine, a melee one, whatever its behaviour");
    }

    private static void TestCasterWithSpells(List<Object> made)
    {
        CharacterController sorcerer = CreateKnownSpellCaster("Range_Sorcerer", new List<string> { SpellNames.MAGIC_MISSILE });
        made.Add(sorcerer);
        var profile = Profile<SpellcasterAIProfile>(made);
        Assert(AIProfile.DefaultShouldTryCastBeforeMelee(sorcerer), "the sorcerer who knows Magic Missile has a castable combat spell");
        int kiter = AiRangeRules.ProfilePreferredRange(sorcerer, profile, NPCAIBehavior.RangedKiter);
        Assert(kiter == 6, "a caster with spells on the ranged routine keeps its 6 squares", "got " + kiter);
        int melee = AiRangeRules.ProfilePreferredRange(sorcerer, profile, NPCAIBehavior.AggressiveMelee);
        Assert(melee == 1 && melee == AiRangeRules.ReachSquares(sorcerer), "on a melee routine it reports its reach, 1", "got " + melee);
        Assert(AiRangeRules.HasRangedMeans(sorcerer), "Magic Missile (medium range) is a ranged means");

        CharacterController toucher = CreateKnownSpellCaster("Range_Toucher", new List<string> { SpellNames.SHOCKING_GRASP });
        made.Add(toucher);
        Assert(AIProfile.DefaultShouldTryCastBeforeMelee(toucher) && !AiRangeRules.HasRangedMeans(toucher),
            "a sorcerer who knows only Shocking Grasp has a castable combat spell but no ranged means (a touch spell)");
        int touchRanged = AiRangeRules.ProfilePreferredRange(toucher, profile, NPCAIBehavior.Ranged);
        int touchKiter = AiRangeRules.ProfilePreferredRange(toucher, profile, NPCAIBehavior.RangedKiter);
        Assert(touchRanged == 1 && touchKiter == 1,
            "with only a touch spell it reports its reach, 1, on the Ranged and RangedKiter routines", touchRanged + "/" + touchKiter);
    }

    private static void TestWarriorCastersWithoutSpells(List<Object> made)
    {
        CharacterController warrior = TestHelpers.CreateCharacter(name: "Range_Warrior", characterClass: "Warrior", level: 4, str: 16, bab: 4);
        made.Add(warrior);
        var profile = Profile<SpellcasterAIProfile>(made);
        Assert(!AIProfile.DefaultShouldTryCastBeforeMelee(warrior) && !AIProfile.HasUsableRangedWeapon(warrior),
            "a Warrior 4 with nothing in hand has no castable spell and no ranged weapon");
        int melee = AiRangeRules.ProfilePreferredRange(warrior, profile, NPCAIBehavior.AggressiveMelee);
        int defensive = AiRangeRules.ProfilePreferredRange(warrior, profile, NPCAIBehavior.DefensiveMelee);
        int kiter = AiRangeRules.ProfilePreferredRange(warrior, profile, NPCAIBehavior.RangedKiter);
        Assert(melee == 1 && defensive == 1, "a spell-less Spellcaster-profile Warrior on a melee routine reports its reach, 1", melee + "/" + defensive);
        Assert(kiter == 1, "on the ranged routine with nothing to use at range it reports its reach too", "got " + kiter);
        Assert(AiRangeRules.UsesReach(warrior, profile, NPCAIBehavior.RangedKiter, out string reason) && reason == "ranged routine, no ranged weapon or castable spell beyond touch",
            "the reason names the case", reason);

#pragma warning disable CS0618 // the dagger's string id
        Wield(warrior, ItemDatabase.CloneItem(ItemIDs.DAGGER));
#pragma warning restore CS0618
        Assert(AIProfile.HasUsableRangedWeapon(warrior), "with a dagger it has a throwable weapon");
        int daggerKiter = AiRangeRules.ProfilePreferredRange(warrior, profile, NPCAIBehavior.RangedKiter);
        int daggerMelee = AiRangeRules.ProfilePreferredRange(warrior, profile, NPCAIBehavior.AggressiveMelee);
        Assert(daggerKiter == 6, "a Warrior with a dagger to throw on the ranged routine keeps the 6 squares", "got " + daggerKiter);
        Assert(daggerMelee == 1, "on a melee routine it reports its reach, 1", "got " + daggerMelee);
    }

    private static void TestOgreMage(List<Object> made)
    {
        NPCDefinition def = NPCDatabase.Get("ogre_mage");
        Assert(def != null, "ogre_mage is registered");
        if (def == null)
            return;
        Type t = GameManager.RuntimeAIProfileTypeFor(def, null);
        Assert(t == typeof(SpellcasterAIProfile) && def.AIBehavior == NPCAIBehavior.AggressiveMelee && def.CharacterClass == "Warrior",
            "the ogre mage is a Warrior with SpellcasterAIProfile and the aggressive melee behaviour", (t != null ? t.Name : "null") + ", " + def.AIBehavior);
        // The spawn's spell-list test (batch 16 step 16 split it from the profile test, DefinitionGivesSpells).
        Assert(!GameManager.DefinitionGivesSpellList(def, null), "the ogre mage spawns without a spell list (MM p.200: its magic is spell-like)");
        // Batch 16 step 17 (CRE-176) gave it its MM list (cone of cold, charm person, sleep and the rest): the profile test
        // counts a combat spell-like ability, so it is a caster for the AI though it spawns with no spell list.
        Assert(GameManager.DefinitionGivesSpells(def, null),
            "the ogre mage's spell-like abilities count for the profile test (MM p.200; batch 16 step 17, CRE-176)");

        CharacterController ogre = TestHelpers.CreateCharacter(name: "Range_OgreMage", characterClass: "Warrior", level: 5, str: 19, bab: 5);
        made.Add(ogre);
        ogre.Stats.IsTallCreature = def.IsTallCreature;
        ogre.Stats.SetBaseSizeCategory(def.SizeCategory);
#pragma warning disable CS0618 // the greatsword's string id
        Wield(ogre, ItemDatabase.CloneItem(ItemIDs.GREATSWORD));
#pragma warning restore CS0618
        var profile = Profile<SpellcasterAIProfile>(made);
        int reach = AiRangeRules.ReachSquares(ogre);
        int range = AiRangeRules.ProfilePreferredRange(ogre, profile, def.AIBehavior);
        Assert(reach == 2, "a Large tall creature with a greatsword reaches 2 squares (10 ft., PHB p.149)", "got " + reach);
        Assert(range == 2, "the ogre mage's Spellcaster profile reports its reach, 2, not 6", "got " + range);
    }

    private static void TestVampireAndDragons(List<Object> made)
    {
        NPCDefinition vampireDef = NPCDatabase.Get("vampire");
        Assert(vampireDef != null && GameManager.RuntimeAIProfileTypeFor(vampireDef, null) == typeof(VampireAIProfile),
            "the vampire gets VampireAIProfile");
        NPCDefinition dragonDef = NPCDatabase.Get("dragon_copper_young");
        Assert(dragonDef != null && GameManager.RuntimeAIProfileTypeFor(dragonDef, null) == typeof(DragonAIProfile),
            "the young copper dragon gets DragonAIProfile");

        CharacterController caster = CreateKnownSpellCaster("Range_VampireLike", new List<string> { SpellNames.MAGIC_MISSILE });
        made.Add(caster);
        var vampire = Profile<VampireAIProfile>(made);
        int vampireRange = AiRangeRules.ProfilePreferredRange(caster, vampire, NPCAIBehavior.AggressiveMelee);
        Assert(vampireRange == 1, "a vampire profile on a melee routine reports its reach, 1, even with a castable spell", "got " + vampireRange);

        var dragon = Profile<DragonAIProfile>(made);
        int dragonWithSpell = AiRangeRules.ProfilePreferredRange(caster, dragon, NPCAIBehavior.RangedKiter);
        Assert(dragonWithSpell == 1, "a dragon profile reports its reach, 1, with a castable spell and the RangedKiter behaviour", "got " + dragonWithSpell);

        CharacterController big = TestHelpers.CreateCharacter(name: "Range_LargeDragon", characterClass: "Warrior", level: 8, str: 21, bab: 8);
        made.Add(big);
        big.Stats.IsTallCreature = false;
        big.Stats.SetBaseSizeCategory(SizeCategory.Large);
        int bigReach = AiRangeRules.ReachSquares(big);
        int bigRange = AiRangeRules.ProfilePreferredRange(big, dragon, NPCAIBehavior.AggressiveMelee);
        Assert(bigRange == bigReach, "a Large long dragon reports its natural reach", bigRange + " vs reach " + bigReach);
    }

    private static void TestOtherProfiles(List<Object> made)
    {
        CharacterController warrior = TestHelpers.CreateCharacter(name: "Range_Other", characterClass: "Warrior", level: 2, bab: 2);
        made.Add(warrior);
        var evoker = Profile<EvokerAIProfile>(made);
        var ranged = Profile<RangedAIProfile>(made);
        int e = AiRangeRules.ProfilePreferredRange(warrior, evoker, NPCAIBehavior.AggressiveMelee);
        int r = AiRangeRules.ProfilePreferredRange(warrior, ranged, NPCAIBehavior.AggressiveMelee);
        Assert(e == evoker.Movement.PreferredRangeSquares && r == ranged.Movement.PreferredRangeSquares,
            "the Evoker and Ranged profiles keep their ranges (not fixed-range profiles)", e + "/" + r);
        Assert(AiRangeRules.ProfilePreferredRange(warrior, null, NPCAIBehavior.AggressiveMelee) == 0
               && AiRangeRules.ProfilePreferredRange(null, Profile<SpellcasterAIProfile>(made), NPCAIBehavior.AggressiveMelee) == 6,
            "no profile gives 0; no creature keeps the fixed range");
    }

    private static void Wield(CharacterController c, ItemData weapon)
    {
        InventoryComponent comp = c.GetComponent<InventoryComponent>();
        global::Inventory inv = comp != null ? comp.CharacterInventory : null;
        if (inv == null || weapon == null)
            return;
        inv.LeftHandSlot = null;
        inv.DirectEquip(weapon, EquipSlot.RightHand);
        inv.RecalculateStats();
    }

    private static CharacterController CreateKnownSpellCaster(string name, List<string> known)
    {
        var go = new GameObject("AiRange_" + name);
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: name, level: 1, characterClass: "Sorcerer",
            str: 10, dex: 14, con: 12, wis: 10, intelligence: 10, cha: 16,
            bab: 0, armorBonus: 0, shieldBonus: 0,
            damageDice: 4, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 4, raceName: "Human");
        controller.Stats = stats;
        var inventory = go.AddComponent<InventoryComponent>();
        inventory.Init(stats);
        SpellComponentKit.Give(stats, inventory.CharacterInventory);
        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.SelectedSpellIds = known;
        spellComp.Init(stats);
        return controller;
    }
}
}
#endif
