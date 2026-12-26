using System;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// The guesses about a foe's numbers under fair information (batch 17 step 15b, docs/designs/fair_sight_batch17.md "Estimates";
/// Q2, Q4, DC8): <see cref="EstimateTable"/> line by line, and how <see cref="EstimatedNumbers"/> feeds it from what shows and
/// what was witnessed. The table is AI tuning: a changed value here is a tuning decision, not a broken rule. Play mode only.
/// </summary>
public static class EstimateTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== ESTIMATE TESTS (batch 17 step 15b) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        TestTable();
        TestStranger();
        TestSideAverage();
        TestHitPoints();
        TestArmorClassBounds();
        TestDefensesOnceSeen();
        TestAsAttacker();
        TestManeuvers();
        TestUnseen();
        Debug.Log($"====== Estimate Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Expect(string what, object got, object want)
    {
        if (Equals(got, want))
        {
            _passed++;
            Debug.Log($"  [PASS] {what}: {want ?? "none"}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {what}: {want ?? "none"} (got {got ?? "none"})");
        }
    }

    private static void TestTable()
    {
        Expect("Hit Dice of a Medium foe: the side's average, rounded", EstimateTable.HitDice(4.6f, SizeCategory.Medium), 5);
        Expect("A Large one", EstimateTable.HitDice(5f, SizeCategory.Large), 7);
        Expect("A Huge one", EstimateTable.HitDice(5f, SizeCategory.Huge), 9);
        Expect("A Small one", EstimateTable.HitDice(5f, SizeCategory.Small), 4);
        Expect("Never below", EstimateTable.HitDice(1f, SizeCategory.Tiny), 1);
        Expect("Hit points for 5 Hit Dice", EstimateTable.FullHitPoints(5, 0), 27);
        Expect("After 40 points of damage it had at least", EstimateTable.FullHitPoints(5, 40), 50);
        Expect("Armor class of a man in plain clothes", EstimateTable.ArmorClass(SizeCategory.Medium, 0, 0, 5, humanoid: true), 11);
        Expect("In plate with a heavy shield", EstimateTable.ArmorClass(SizeCategory.Medium, 8, 2, 5, humanoid: true), 21);
        Expect("Of a Large beast with 7 Hit Dice", EstimateTable.ArmorClass(SizeCategory.Large, 0, 0, 7, humanoid: false), 17);
        Expect("Of the same beast in barding of +4", EstimateTable.ArmorClass(SizeCategory.Large, 4, 0, 7, humanoid: false), 14);
        Expect("Its touch armor class", EstimateTable.TouchArmorClass(SizeCategory.Large), 10);
        Expect("Natural armor stops at", EstimateTable.NaturalArmor(18), 10);
        Expect("Fortitude for 5 Hit Dice", EstimateTable.Save(SaveType.Fortitude, 5, WornArmor.Unarmored), 3);
        Expect("Fortitude in heavy armor", EstimateTable.Save(SaveType.Fortitude, 5, WornArmor.Heavy), 5);
        Expect("Reflex without armor", EstimateTable.Save(SaveType.Reflex, 5, WornArmor.Unarmored), 5);
        Expect("Reflex in light armor", EstimateTable.Save(SaveType.Reflex, 5, WornArmor.Light), 5);
        Expect("Reflex in medium armor", EstimateTable.Save(SaveType.Reflex, 5, WornArmor.Medium), 3);
        Expect("Will", EstimateTable.Save(SaveType.Will, 5, WornArmor.Heavy), 3);
        Expect("Attack bonus for 5 Hit Dice", EstimateTable.AttackBonus(5, SizeCategory.Medium), 3);
        Expect("Of a Large foe with 7", EstimateTable.AttackBonus(7, SizeCategory.Large), 4);
        Expect("Move of a man", EstimateTable.MoveSquares(SizeCategory.Medium, WornArmor.Light, true), 6);
        Expect("In heavy armor", EstimateTable.MoveSquares(SizeCategory.Medium, WornArmor.Heavy, true), 4);
        Expect("Of a Large beast", EstimateTable.MoveSquares(SizeCategory.Large, WornArmor.Unarmored, false), 8);
    }

    private static void TestStranger()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        SubjectNumbers Now() => KnowledgeService.Numbers(watcher, foe);
        Expect("A stranger is taken for one of the watcher's own Hit Dice", Now().HitDice, 5);
        Expect("Its hit points", Now().CurrentHitPoints, 27);
        Expect("Its armor class", Now().ArmorClass, 11);
        Expect("Its Will save", Now().SaveBonusAgainst("Will negates"), 3);
        Expect("Its Reflex save", Now().SaveBonusAgainst("Reflex half"), 5);
        Expect("Without a save there is no bonus", Now().SaveBonusAgainst(""), null);
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        Expect("In plate its armor class", Now().ArmorClass, 19);
        Expect("Its Fortitude save", Now().SaveBonusAgainst("Fortitude negates"), 5);
        Expect("Its move", Now().MoveSquares, 4);
        foe.ApplyCondition(CombatConditionType.Grappled, -1, "Test");
        Expect("Its move while it is held", Now().MoveSquares, 0);
        foe.RemoveCondition(CombatConditionType.Grappled);
        Expect("Mage armor (+4) would add to it", Now().ArmorClassGain(4, 0, 0, 0), 0);
        Expect("A shield of faith (+2)", Now().ArmorClassGain(0, 0, 2, 0), 2);
        foe.Stats.CreatureType = "Animal";
        global::Inventory inventory = foe.GetComponent<InventoryComponent>().CharacterInventory;
        inventory.ArmorRobeSlot = null;
        Expect("A bare beast has a hide", Now().ArmorClass, 16);
    }

    private static void TestSideAverage()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        CharacterController squire = board.Add("Squire", CharacterTeam.Player, 59, level: 1);
        Expect("The average of the watcher's side (5 and 1)", KnowledgeService.Numbers(watcher, foe).HitDice, 3);
        squire.Stats.CurrentHP = -20;
        Expect("The dead do not count", KnowledgeService.Numbers(watcher, foe).HitDice, 5);
        board.Add("Giant", CharacterTeam.Enemy, 66, level: 12);
        Expect("Nor does the other side", KnowledgeService.Numbers(watcher, foe).HitDice, 5);
    }

    private static void TestHitPoints()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        SubjectNumbers Now() => KnowledgeService.Numbers(watcher, foe);
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP - 1;
        Expect("Hurt before the watcher came: one point less than whole", Now().CurrentHitPoints, 26);
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP;
        int before = foe.Stats.CurrentHP;
        FairBoard.Hit(foe, 10, DamageType.Slashing);
        Expect("The blow landed", foe.Stats.CurrentHP, before - 10);
        Expect("After 10 points of damage", Now().CurrentHitPoints, 17);
        Expect("It has lost", Now().HitPointsLost, 10);
        watcher.Memory.Open(foe).NoteDamage(30);
        Expect("After 40 in all it had 50 and has", Now().CurrentHitPoints, 10);
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP;
        Expect("Healed whole it looks whole", Now().CurrentHitPoints, 50);
        foe.Stats.CurrentHP = 0;
        Expect("Disabled", Now().CurrentHitPoints, 0);
        foe.Stats.CurrentHP = -4;
        Expect("Dying", Now().CurrentHitPoints, -1);
        foe.Stats.CurrentHP = -40;
        Expect("Dead", Now().CurrentHitPoints, -10);
        Expect("And known for it", Now().Alive, false);
    }

    private static void TestArmorClassBounds()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(intelligence: 8), dull = board.Add("Dull", CharacterTeam.Player, 60, 62, intelligence: 7), foe = board.Foe();
        FairBoard.Attack(foe, 15, hit: false);
        Expect("A 15 misses: at least 16 (Intelligence 8)", KnowledgeService.Numbers(watcher, foe).ArmorClass, 16);
        Expect("Intelligence 7 does not work it out", KnowledgeService.Numbers(dull, foe).ArmorClass, 11);
        FairBoard.Attack(foe, 17, hit: true);
        Expect("A 17 hits, and the guess stays within 16 and 17", KnowledgeService.Numbers(watcher, foe).ArmorClass, 16);
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        Expect("Plate would make it 19: at most 17", KnowledgeService.Numbers(watcher, foe).ArmorClass, 17);
    }

    private static void TestDefensesOnceSeen()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
        ItemData sword = watcher.GetEquippedMainWeapon();
        SubjectNumbers Now() => KnowledgeService.Numbers(watcher, foe);
        foe.Stats.SpellResistance = 20;
        foe.Stats.DamageResistances.Add(new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 });
        foe.Stats.DamageImmunities.Add(DamageType.Cold);
        foe.Stats.DamageReductions.Add(new DamageReductionEntry { Amount = 5, BypassAnyTag = DamageBypassTag.Silver });
        Expect("Fire resistance before it was seen", Now().EnergyResistance(DamageType.Fire), 0);
        Expect("Cold immunity before it was seen", Now().EnergyResistance(DamageType.Cold), 0);
        Expect("Spell resistance before it was seen", Now().SpellResistance, 0);
        Expect("Evasion before it was seen", Now().HasEvasion, false);
        Expect("A sword hit (1d8+2) before damage reduction was seen", Now().HitAfterMitigation(watcher, 1, 8, 2, sword, false), 6.5f);
        FairBoard.Hit(foe, 25, DamageType.Fire, AttackSource.Spell, DamageBypassTag.None);
        FairBoard.Hit(foe, 9, DamageType.Cold, AttackSource.Spell, DamageBypassTag.None);
        FairBoard.Hit(foe, 12, DamageType.Slashing);
        watcher.Memory.Open(foe).NoteEvasion(saved: true);
        Expect("Fire resistance after it stopped 10", Now().EnergyResistance(DamageType.Fire), 10);
        Expect("Immune to cold (-1)", Now().EnergyResistance(DamageType.Cold), -1);
        Expect("Of acid it knows nothing", Now().EnergyResistance(DamageType.Acid), 0);
        Expect("Evasion once seen", Now().HasEvasion, true);
        Expect("The sword hit once damage reduction 5 was seen", Now().HitAfterMitigation(watcher, 1, 8, 2, sword, false), AttackValue.ExpectedHitAfterReduction(1, 8, 2, 5));
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL);
        Expect("The lists of its stat block, as far as they were seen: fire, cold, acid",
            Now().ListedResistance(DamageType.Fire) + " " + Now().ListedResistance(DamageType.Cold) + " " + Now().ListedResistance(DamageType.Acid), "10 -1 0");
        Expect("Whether it withstood a Fireball", Now().Withstood(fireball), false);
        watcher.Memory.Open(foe).NoteOwnSpellFailed(SpellNames.FIREBALL);
        Expect("Once told so", Now().Withstood(fireball), true);

        // A mind that no spell touches: known once a spell was lost to it, and only while it lasts; of some kinds it shows (MM p.307-317).
        foe.Stats.Immunities.immuneToMindAffecting = true;
        Expect("Whether spells that touch the mind can hold it is not known", Now().ImmuneToMindAffecting, false);
        watcher.Memory.Open(foe).NoteMindImmunity();
        Expect("Until one was lost to it", Now().ImmuneToMindAffecting, true);
        foe.Stats.Immunities.immuneToMindAffecting = false;
        Expect("Whatever gave it that is gone", Now().ImmuneToMindAffecting, false);
        string human = foe.Stats.CreatureType;
        foreach (string kind in new[] { "Undead", "Construct", "Ooze", "Plant", "Vermin", "Animal", "Outsider" })
        {
            foe.Stats.CreatureType = kind;
            Expect("Of the " + kind + " kind, immune by its looks", Now().ImmuneToMindAffecting + " " + Now().OfCreatureType(kind.ToLowerInvariant()), (kind != "Animal" && kind != "Outsider") + " True");
        }
        foe.Stats.CreatureType = human;

        // It as a caster: what it cast from its own slots.
        Expect("The spells to expect of a foe that cast none", Now().SpellsToExpect(), null);
        Expect("Its caster level by its Hit Dice", Now().CasterLevel(), Mathf.Max(1, Now().HitDice));
        void Casts(string id, int level, CastSourceKind source)
            => watcher.Memory.Open(foe).NoteSpell(new SpellSeen(id, level, source, false, false, 1, new[] { foe.EncounterEntityId }));
        Casts(SpellNames.HOLD_PERSON, 3, CastSourceKind.Scroll);
        Expect("A scroll tells nothing of it", Now().SpellsToExpect(), null);
        Casts(SpellNames.FIREBALL, 3, CastSourceKind.PreparedSlot);
        Casts(SpellNames.FIREBALL, 3, CastSourceKind.PreparedSlot);
        System.Collections.Generic.List<SpellData> expected = Now().SpellsToExpect();
        Expect("The one it cast", expected != null ? expected.Count + " " + expected[0].SpellId : "none", "1 " + SpellNames.FIREBALL);
        Casts(SpellNames.CONE_OF_COLD, 5, CastSourceKind.PreparedSlot);
        Expect("The caster of a 5th-level spell is of 9th level at least", Now().CasterLevel(), Mathf.Max(9, Now().HitDice));
        Expect("A Fireball of its is worth 9d6, some of it saved", Now().WorthOfItsSpell(fireball, null), 0.75f * 9 * 3.5f);
        Expect("A hold and a cure are worth something, no spell nothing", SpellValue.WorthToExpect(SpellDatabase.GetSpell(SpellNames.HOLD_PERSON), 9) > 0f
            && SpellValue.WorthToExpect(SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS), 9) > 0f && SpellValue.WorthToExpect(null, 9) == 0f, true);

        // What is on it: a ward that shows, and one that was seen cast.
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.CATS_GRACE).Clone(), foe.Stats.CharacterName, 5);
        Expect("Spells on it that nobody saw cast", Now().SpellEffectCount + " " + Now().HasSpellEffect(SpellNames.CATS_GRACE), "0 False");
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.MIRROR_IMAGE).Clone(), foe.Stats.CharacterName, 5);
        Expect("Its images show", Now().SpellEffectCount + " " + Now().HasSpellEffect(SpellNames.MIRROR_IMAGE), "1 True");
        Casts(SpellNames.CATS_GRACE, 2, CastSourceKind.PreparedSlot);
        Expect("And a ward that was seen cast", Now().SpellEffectCount, 2);
    }

    private static void TestAsAttacker()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        SubjectNumbers n = KnowledgeService.Numbers(watcher, foe);
        Expect("Its attack bonus", n.MeleeAttackBonus, 3);
        bool dice = n.MainHitDice(out int count, out int sides, out int bonus);
        Expect("Its longsword does", dice + " " + count + "d" + sides + "+" + bonus, "True 1d8+0");
        Expect("An opportunity attack on the watcher is worth", n.ExpectedAoODamage(watcher), AttackValue.HitChance(3, watcher.Stats.ArmorClass) * 4.5f);
        Expect("It reaches", n.MeleeReachSquares, 1);
        Expect("It may charge", n.ChargeConditionsMet, true);
        foe.ApplyCondition(CombatConditionType.Prone, 5, "Test");
        Expect("Lying on the ground it may not", KnowledgeService.Numbers(watcher, foe).ChargeConditionsMet, false);
    }

    private static void TestManeuvers()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        SubjectNumbers n = KnowledgeService.Numbers(watcher, foe);
        Expect("Its check against a trip", n.TripResistModifier, 1);
        Expect("Against a grapple", n.GrappleResistModifier, 4);
        bool can = n.TryDisarm(watcher, EquipSlot.RightHand, null, out CharacterController.DisarmCheckModifiers modifiers);
        Expect("Its hold on its weapon", can + " " + modifiers.DefenderBab + " " + modifiers.DefenderStr, "True 3 1");
        Expect("No grapple with a foe two sizes larger", EstimatedSize(board, watcher), true);
    }

    private static bool EstimatedSize(FairBoard board, CharacterController watcher)
    {
        CharacterController giant = board.Add("Giant", CharacterTeam.Enemy, 66);
        giant.Stats.SetBaseSizeCategory(SizeCategory.Huge);
        return KnowledgeService.Numbers(watcher, giant).GrappleHoldFailsBySize(watcher);
    }

    private static void TestUnseen()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        FairBoard.Vanish(foe);
        LastKnownPositionTracker.Ensure(watcher).Pinpoint(foe);
        SubjectNumbers n = KnowledgeService.Numbers(watcher, foe);
        Expect("A foe it only heard: armor class", n.ArmorClass, 11);
        Expect("Its blow is 1d8", n.MainHitDice(out int count, out int sides, out _) && count == 1 && sides == 8, true);
        Expect("An attack on it misses half the time", n.MissChanceFrom(watcher, false), 50);
        Expect("It is taken to live", n.Alive, true);
        Expect("No threat is counted on a maneuver against it", n.ManeuverProvokers(watcher, SpecialAttackType.Trip, board.Creatures).Count, 0);
    }
}
}
