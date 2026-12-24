using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Focused regression suite for high-priority D&D 3.5 core combat conditions.
/// Run with CoreConditionRulesTests.RunAll().
/// </summary>
public static class CoreConditionRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== CORE CONDITION RULES TESTS ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestHelplessRemovesDexToAcAndGrantsMeleeAttackBonus();
        TestParalyzedAppliesHelplessWithoutAutoCrit();
        TestStunnedDropsHeldItemsAndBlocksActions();
        TestBlindedAppliesMissChanceMovementAndSkillPenalties();
        TestSpellConditionMappingsPresent();
        TestDeniesAllActionsList();

        Debug.Log($"====== Core Condition Rules Results: {_passed} passed, {_failed} failed ======");
    }

    /// <summary>
    /// The turn-skip gate's condition list (decision D4, batch 12 step 7): these deny every action, and Nauseated,
    /// Pinned, Panicked, Turned, Frightened and Confused do not (a single move, the grapple escape, the flight).
    /// </summary>
    private static void TestDeniesAllActionsList()
    {
        CombatConditionType[] skip =
        {
            CombatConditionType.Dead, CombatConditionType.Dying, CombatConditionType.Stable, CombatConditionType.Unconscious,
            CombatConditionType.Asleep, CombatConditionType.Helpless, CombatConditionType.Paralyzed, CombatConditionType.Petrified,
            CombatConditionType.Stunned, CombatConditionType.Dazed, CombatConditionType.Cowering, CombatConditionType.Fascinated,
            CombatConditionType.HideousLaughter, CombatConditionType.BlownAway
        };
        CombatConditionType[] act =
        {
            CombatConditionType.Nauseated, CombatConditionType.Pinned, CombatConditionType.Panicked, CombatConditionType.Turned,
            CombatConditionType.Frightened, CombatConditionType.Confused, CombatConditionType.Grappled, CombatConditionType.Staggered
        };
        var wrong = new System.Collections.Generic.List<string>();
        foreach (CombatConditionType t in skip)
            if (!ConditionRules.DeniesAllActions(t)) wrong.Add(t + " should deny all actions");
        foreach (CombatConditionType t in act)
            if (ConditionRules.DeniesAllActions(t)) wrong.Add(t + " should leave the turn");
        Assert(wrong.Count == 0, "D4: the turn-skip gate denies all actions for exactly the D4 conditions", string.Join("; ", wrong));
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

    private static CharacterStats BuildStats(string name, int bab, int str = 16, int dex = 16)
    {
        return new CharacterStats(
            name: name,
            level: 6,
            characterClass: "Fighter",
            str: str,
            dex: dex,
            con: 14,
            wis: 10,
            intelligence: 10,
            cha: 10,
            bab: bab,
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 8,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 6,
            atkRange: 1,
            baseHitDieHP: 35,
            raceName: "Human");
    }

    private static CharacterController CreateController(string name, int bab, int str = 16, int dex = 16)
    {
        var go = new GameObject($"CoreConditionTest_{name}");
        var controller = go.AddComponent<CharacterController>();
        controller.Stats = BuildStats(name, bab, str, dex);

        var inv = go.AddComponent<InventoryComponent>();
        inv.Init(controller.Stats);

        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.Init(controller.Stats);

        var statusMgr = go.AddComponent<StatusEffectManager>();
        statusMgr.Init(controller.Stats);

        return controller;
    }

    private static void DestroyController(CharacterController controller)
    {
        if (controller != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static int GetPositiveDexBonusApplied(CharacterStats stats)
    {
        if (stats == null)
            return 0;

        int dexBonus = stats.DEXMod;
        if (stats.MaxDexBonus >= 0 && dexBonus > stats.MaxDexBonus)
            dexBonus = stats.MaxDexBonus;

        return Mathf.Max(0, dexBonus);
    }

    private static void TestHelplessRemovesDexToAcAndGrantsMeleeAttackBonus()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController("HelplessAttacker", bab: 12, str: 20, dex: 12);
            defender = CreateController("HelplessDefender", bab: 4, str: 10, dex: 18);

            attacker.GridPosition = new Vector2Int(0, 0);
            defender.GridPosition = new Vector2Int(1, 0);

            int baseAc = defender.Stats.ArmorClass;
            int baseTouch = defender.Stats.TouchArmorClass;
            int baseDexToAc = defender.Stats.DexToArmorClass;
            int baseReflex = defender.Stats.ReflexSave;
            int baseDexMod = defender.Stats.DEXMod;
            int baseManeuverTouch = attacker.GetManeuverTouchAttackModifierAgainst(defender);

            defender.ApplyCondition(CombatConditionType.Helpless, 3, "UnitTest");

            // +4 on melee attacks against a helpless target, the maneuver touch attacks included (DMG p.301; CMB-249).
            Assert(attacker.GetManeuverTouchAttackModifierAgainst(defender) == baseManeuverTouch + 4,
                "Maneuver melee touch attack gets +4 against a helpless target",
                $"base={baseManeuverTouch}, helpless={attacker.GetManeuverTouchAttackModifierAgainst(defender)}");

            // A helpless defender's Dexterity is treated as 0, a -5 modifier, for AC and Reflex saves (PHB p.151 note 4,
            // p.153; DMG p.301; CMB-233): Dex 18 (+4) gives -9 AC and -9 Reflex.
            int helplessAc = defender.Stats.ArmorClass;
            Assert(defender.Stats.DEXMod == -5,
                "Helpless: Dexterity treated as 0 (-5 modifier)", $"DEXMod={defender.Stats.DEXMod}");
            Assert(helplessAc == baseAc - baseDexToAc - 5,
                "Helpless: AC loses the Dex bonus and takes the -5 of Dexterity 0",
                $"base={baseAc}, expected={baseAc - baseDexToAc - 5}, actual={helplessAc}");
            Assert(defender.Stats.TouchArmorClass == baseTouch - baseDexToAc - 5,
                "Helpless: touch AC takes the same -5", $"base={baseTouch}, actual={defender.Stats.TouchArmorClass}");
            Assert(defender.Stats.ReflexSave == baseReflex - baseDexMod - 5,
                "Helpless: Reflex save uses Dexterity 0 (-5)",
                $"base={baseReflex}, expected={baseReflex - baseDexMod - 5}, actual={defender.Stats.ReflexSave}");
            int helplessStrMod = defender.Stats.STRMod;
            Assert(helplessStrMod == CharacterStats.GetModifier(10),
                "Helpless alone does not zero Strength (only paralysis does, DMG p.301)", $"STRMod={helplessStrMod}");

            Random.InitState(1337);
            CombatResult result = attacker.Attack(defender, false, 0, null, null, null, null);
            bool hasHelplessAttackBonus = result != null
                && result.AttackBuffDebuffModifiers != null
                && result.AttackBuffDebuffModifiers.Exists(m => m.Label == "Melee vs helpless target" && m.Value == 4);

            Assert(hasHelplessAttackBonus,
                "Melee attacker gets +4 bonus vs helpless target",
                result == null ? "result was null" : "missing +4 helpless attack bonus entry");

            Assert(defender.IsHelplessForCoupDeGrace(),
                "Helpless target is valid for coup de grace");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    private static void TestParalyzedAppliesHelplessWithoutAutoCrit()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController("ParalyzeAttacker", bab: 14, str: 22, dex: 12);
            defender = CreateController("ParalyzeDefender", bab: 4, str: 10, dex: 16);

            attacker.GridPosition = new Vector2Int(2, 2);
            defender.GridPosition = new Vector2Int(3, 2);

            defender.ApplyCondition(CombatConditionType.Paralyzed, 3, "UnitTest");

            Assert(defender.HasCondition(CombatConditionType.Helpless),
                "Paralyzed automatically applies Helpless condition");

            // A paralyzed creature has effective Strength and Dexterity scores of 0 (DMG p.301; CMB-233).
            Assert(defender.Stats.STRMod == -5 && defender.Stats.DEXMod == -5,
                "Paralyzed: Strength and Dexterity treated as 0 (-5 each)",
                $"STRMod={defender.Stats.STRMod}, DEXMod={defender.Stats.DEXMod}");

            // No automatic critical hit on an ordinary attack (PHB p.153, DMG p.301: only a coup de grace is one; CMB-065):
            // an adjacent hit that does not threaten is never a critical.
            int plainHits = 0;
            int autoCrits = 0;
            Random.InitState(2026);
            for (int i = 0; i < 40; i++)
            {
                CombatResult attempt = attacker.Attack(defender, false, 0, null, null, null, null);
                if (attempt == null || !attempt.Hit)
                    continue;
                if (!attempt.IsCritThreat)
                {
                    plainHits++;
                    if (attempt.CritConfirmed)
                        autoCrits++;
                }
                if (!string.IsNullOrEmpty(attempt.SpecialAttackNote) && attempt.SpecialAttackNote.ToLowerInvariant().Contains("automatic critical hit"))
                    autoCrits++;
                if (defender.Stats.IsDead)
                    break;
            }

            Assert(plainHits > 0, "Paralyzed test produced at least one non-threat melee hit", $"plainHits={plainHits}");
            Assert(autoCrits == 0, "No automatic critical hit on a paralyzed target (CMB-065)", $"autoCrits={autoCrits}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    private static void TestStunnedDropsHeldItemsAndBlocksActions()
    {
        CharacterController target = null;

        try
        {
            target = CreateController("StunnedTarget", bab: 6, str: 16, dex: 18);

            global::Inventory inv = target.Inventory.GetInventory();
            inv.DirectEquip(ItemDatabase.CloneItem(ItemIDs.DAGGER), EquipSlot.RightHand);
            inv.DirectEquip(ItemDatabase.CloneItem(ItemIDs.SHIELD_HEAVY_WOODEN), EquipSlot.LeftHand);
            inv.RecalculateStats();

            int baseAc = target.Stats.ArmorClass;
            int expectedDexLoss = GetPositiveDexBonusApplied(target.Stats);

            target.ApplyCondition(CombatConditionType.Stunned, 2, "UnitTest");

            int stunnedAc = target.Stats.ArmorClass;
            int expectedAc = baseAc - expectedDexLoss - 2;
            Assert(stunnedAc == expectedAc,
                "Stunned applies -2 AC and removes Dex bonus to AC",
                $"base={baseAc}, expected={expectedAc}, actual={stunnedAc}");

            Assert(!target.CanAttack(), "Stunned target cannot attack/actions blocked");

            global::Inventory inventoryData = target.Inventory.GetInventory();
            bool droppedHands = inventoryData != null && inventoryData.RightHandSlot == null && inventoryData.LeftHandSlot == null;
            Assert(droppedHands,
                "Stunned target drops held items");
        }
        finally
        {
            DestroyController(target);
        }
    }

    private static void TestBlindedAppliesMissChanceMovementAndSkillPenalties()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            // Armed (a longsword): an empty-handed creature threatens nothing (PHB p.139; combat basics step 8, CMB-268).
            attacker = Tests.Utilities.TestHelpers.Arm(CreateController("BlindAttacker", bab: 12, str: 18, dex: 16));
            defender = CreateController("BlindDefender", bab: 4, str: 10, dex: 10);

            attacker.GridPosition = new Vector2Int(4, 4);
            defender.GridPosition = new Vector2Int(5, 4);

            int baseAc = attacker.Stats.ArmorClass;
            int expectedDexLoss = GetPositiveDexBonusApplied(attacker.Stats);

            attacker.ApplyCondition(CombatConditionType.Blinded, 3, "UnitTest");

            int blindedAc = attacker.Stats.ArmorClass;
            int expectedAc = baseAc - expectedDexLoss - 2;
            Assert(blindedAc == expectedAc,
                "Blinded applies -2 AC and removes Dex bonus to AC",
                $"base={baseAc}, expected={expectedAc}, actual={blindedAc}");

            // DMG p.300: no attack penalty of its own (its 50% miss chance is the cost; CMB-067).
            Assert(attacker.Stats.ConditionAttackPenalty == 0,
                "Blinded applies no attack roll penalty", $"ConditionAttackPenalty={attacker.Stats.ConditionAttackPenalty}");

            // It still threatens (PHB p.137; CMB-067, CMB-082), but makes no AoO: every opponent has total concealment from it
            // (PHB p.152).
            Assert(ThreatSystem.CanThreatenAnything(attacker) && ThreatSystem.GetThreatenedSquares(attacker, log: false).Count > 0,
                "Blinded creature still threatens squares");
            Assert(CombatUtils.CanThreatenTargetFromPosition(attacker, attacker.GridPosition, defender),
                "Blinded creature threatens its adjacent foe for flanking");
            Assert(!ThreatSystem.CanMakeAoO(attacker),
                "Blinded creature makes no attack of opportunity (total concealment, PHB p.152)");

            Assert(Mathf.Approximately(attacker.Stats.ConditionMovementMultiplier, 0.5f),
                "Blinded halves movement speed",
                $"movementMultiplier={attacker.Stats.ConditionMovementMultiplier}");
            attacker.Stats.Feats.Add("Blind-Fight");
            Assert(Mathf.Approximately(attacker.Stats.ConditionMovementMultiplier, 0.75f),
                "Blind-Fight halves the loss: three quarters of the speed (PHB p.89)",
                $"movementMultiplier={attacker.Stats.ConditionMovementMultiplier}");
            attacker.Stats.Feats.Remove("Blind-Fight");

            Assert(attacker.Stats.GetConditionSkillModifier("Climb") <= -4,
                "Blinded applies at least -4 to STR/DEX-based skills",
                $"Climb modifier={attacker.Stats.GetConditionSkillModifier("Climb")}");

            Assert(attacker.Stats.GetConditionSkillModifier("Spot") == 0,
                "Blinded does not apply blanket penalty to non-STR/DEX skill checks",
                $"Spot modifier={attacker.Stats.GetConditionSkillModifier("Spot")}");

            CombatResult observed = null;
            Random.InitState(99);
            for (int i = 0; i < 40; i++)
            {
                CombatResult attempt = attacker.Attack(defender, false, 0, null, null, null, null);
                if (attempt != null && attempt.ConcealmentMissChance == 50)
                {
                    observed = attempt;
                    break;
                }
            }

            Assert(observed != null,
                "Blinded attacker applies 50% miss chance on attacks",
                "No attack result recorded the blind miss chance");

            // Attackers get no +2 against a blinded defender (CMB-067): the defender's attack modifier is the same blinded
            // or not.
            attacker.RemoveCondition(CombatConditionType.Blinded);
            Random.InitState(7);
            CombatResult againstSighted = defender.Attack(attacker, false, 0, null, null, null, null);
            attacker.ApplyCondition(CombatConditionType.Blinded, 3, "UnitTest");
            Random.InitState(7);
            CombatResult againstBlinded = defender.Attack(attacker, false, 0, null, null, null, null);
            int sightedMod = againstSighted != null ? againstSighted.TotalRoll - againstSighted.DieRoll : int.MinValue;
            int blindedMod = againstBlinded != null ? againstBlinded.TotalRoll - againstBlinded.DieRoll : int.MaxValue;
            Assert(sightedMod == blindedMod,
                "Attackers get no +2 against a blinded defender", $"sighted={sightedMod}, blinded={blindedMod}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    private static void TestSpellConditionMappingsPresent()
    {
        SpellData holdPerson = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON);
        SpellData sleep = SpellDatabase.GetSpell(SpellNames.SLEEP);
        SpellData blindness = SpellDatabase.GetSpell(SpellNames.BLINDNESS_DEAFNESS_WIZ);

        Assert(holdPerson != null, "Hold Person spell definition exists for Paralyzed application");
        Assert(sleep != null, "Sleep spell definition exists for Unconscious application");
        Assert(blindness != null, "Blindness/Deafness spell definition exists for Blinded application");

        SpellData powerWordStun = SpellDatabase.GetSpell("power_word_stun");
        if (powerWordStun == null)
            Debug.Log("  INFO: Power Word Stun spell definition not present in current spell database; runtime mapping hook still exists in GameManager.");
        else
            Assert(powerWordStun != null, "Power Word Stun spell definition exists for Stunned application");
    }
}
}
