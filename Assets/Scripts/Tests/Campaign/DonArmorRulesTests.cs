#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using DND35e.Treasure;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// Armor and care between fights (DonArmorRules, GameManager.ChangeWornItem, CampTasks' shared helper, HealSkillRules, CharacterStats.TakeTen;
/// gameplay loop step 34; PHB p.65, p.75-76, p.123, p.130): every armor of the database has its row, each row its times; haste leaves the
/// bonus and the check penalty 1 worse until the armor is put on again; plate needs a helper, who serves two and wears his own meanwhile; the
/// clock moves by the longest, and what does not fit in the time left is refused at no cost; no fight's legal set has it. Long-term care
/// takes eight hours before 22:00 and reaches six; a disease is treated once for each save; a healer's kit has ten uses.
/// Play only for all but the tables: the party list holds the suite's own heroes. The buttons are in CampUiTests.
/// </summary>
public static class DonArmorRulesTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== DON ARMOR RULES TESTS (gameplay loop step 34) ==========");

        TestHelpers.EnsureCoreDatabasesInitialized();
        TestGroups();
        TestTimes();
        TestKitItem();
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Don armor tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            try
            {
                TestPlateAlone(gm);
                TestHaste(gm);
                TestTogether(gm);
                TestTimeLeft(gm);
                TestAfterTheFight(gm);
                TestTheSheet(gm);
                TestOtherItems(gm);
                TestWhoCannot(gm);
                TestTakeTen(gm);
                TestCare(gm);
                TestDisease(gm);
                TestKit(gm);
            }
            finally
            {
                ScenarioHooks.RollFilter = filter;
                Random.state = dice;
            }
        }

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

    private static global::Inventory Inv(CharacterController c) => c.InventoryComp.CharacterInventory;

    private static ItemData Wear(CharacterController c, string armorId)
    {
        ItemData armor = ItemDatabase.CloneItem(armorId.ToItemID());
        Inv(c).DirectEquip(armor, EquipSlot.Armor);
        return armor;
    }

    private static long Now(GameManager gm) => gm.Campaign.Clock.Now;

    private static OutOfFightAction Change(GameManager gm, CharacterController who, ItemData item, CharacterController helper = null, bool hasty = false)
        => gm.ChangeWornItem(who, EquipSlot.Armor, item, helper, hasty);

    private static void Force(int d20) => ScenarioHooks.RollFilter = (sides, context, natural) => sides == 20 ? d20 : natural;

    private static string Of(OutOfFightAction a) => $"({a.Refusal ?? "done"}, {a.RoundsTaken} rounds)";

    // ── The table ───────────────────────────────────────────────────────

    private static void TestGroups()
    {
        List<ItemData> armors = ItemDatabase.AllItems.Where(i => i != null && i.IsArmor).ToList();
        string without = string.Join(", ", armors.Where(i => i.DonGroup == ArmorDonGroup.None).Select(i => i.Id));
        Assert(armors.Count >= 12 && without == "", $"Each of the database's {armors.Count} armors has its row of PHB Table 7-7", without);
        string Ids(ArmorDonGroup g) => string.Join(" ", new[]
            {
                ItemIDs.PADDED_ARMOR, ItemIDs.LEATHER_ARMOR, ItemIDs.STUDDED_LEATHER, ItemIDs.CHAIN_SHIRT, ItemIDs.HIDE_ARMOR, ItemIDs.SCALE_MAIL, ItemIDs.CHAINMAIL,
                ItemIDs.BREASTPLATE, ItemIDs.SPLINT_MAIL, ItemIDs.BANDED_MAIL, ItemIDs.HALF_PLATE, ItemIDs.FULL_PLATE,
            }.Where(id => ItemDatabase.GetItem(id).DonGroup == g));
        Assert(Ids(ArmorDonGroup.Light) == $"{ItemIDs.PADDED_ARMOR} {ItemIDs.LEATHER_ARMOR} {ItemIDs.STUDDED_LEATHER} {ItemIDs.CHAIN_SHIRT} {ItemIDs.HIDE_ARMOR}"
            && Ids(ArmorDonGroup.Plate) == $"{ItemIDs.HALF_PLATE} {ItemIDs.FULL_PLATE}", "Hide goes on like leather, and only the two plates need help", Ids(ArmorDonGroup.Light) + " / " + Ids(ArmorDonGroup.Plate));
        ItemData enhanced = ItemDatabase.GetItem(ItemIDs.FULL_PLATE + "_plus1");
        Assert(enhanced != null && enhanced.DonGroup == ArmorDonGroup.Plate && ItemDatabase.CloneItem(ItemIDs.CHAINMAIL.ToItemID()).DonGroup == ArmorDonGroup.Mail, "An enhanced copy and a clone keep the row");
        Assert(DonArmorRules.Group(ItemDatabase.GetItem(ItemIDs.SHIELD_HEAVY_STEEL)) == ArmorDonGroup.None && DonArmorRules.Group(new ItemData { Type = ItemType.Armor, ArmorCat = ArmorCategory.Heavy }) == ArmorDonGroup.Plate,
            "A shield is no body armor; an armor of no known make goes by its weight");

        var hoard = new TreasureResult();
        foreach (string name in new[] { "Masterwork full plate", "Masterwork half-plate", "Masterwork breastplate", "Masterwork scale mail", "Masterwork hide armor", "Masterwork tower shield" })
            hoard.MundaneItems.Add(new MundaneItemResult { Name = name, Value = 100 });
        foreach (string name in new[] { "+1 Full plate", "+2 Half-plate", "Mithral full plate of speed", "Dragonhide plate", "Dwarven plate", "Plate armor of the deep", "Demon armor",
            "+1 Banded mail", "+1 Splint mail", "+1 Chainmail", "Breastplate of command", "Elven chain", "Celestial armor", "+1 Hide", "+1 Studded leather", "+1 Padded", "+1 Chain shirt", "Rhino hide", "Mithral shirt" })
            hoard.MagicItems.Add(new MagicItemResult { Name = name, Type = "armor", Price = 1000, Enhancement = 1 });
        string found = string.Join("", TreasureItemConverter.ConvertAll(hoard, new List<CharacterController>()).Items.Select(i => DonArmorRules.Group(i).ToString()[0]));
        Assert(found == "PPMMLN" + "PPPPPPP" + "MMMMMM" + "LLLLLL", "An armor found as treasure has the row of its make", found);
    }

    private static void TestTimes()
    {
        ItemData leather = ItemDatabase.GetItem(ItemIDs.LEATHER_ARMOR), mail = ItemDatabase.GetItem(ItemIDs.CHAINMAIL), plate = ItemDatabase.GetItem(ItemIDs.FULL_PLATE);
        string On(ItemData i) => string.Join(" ", new[] { (false, false), (true, false), (false, true), (true, true) }.Select(w => DonArmorRules.Rounds(i, w.Item1, w.Item2)));
        string Off(ItemData i) => DonArmorRules.RemoveRounds(i, false, 2) + " " + DonArmorRules.RemoveRounds(i, true, 2);
        Assert(On(leather) == "10 10 5 5" && Off(leather) == "10 5", "Leather: a minute, in haste five rounds; off in a minute, half with help", On(leather) + "; " + Off(leather));
        Assert(On(mail) == "40 20 10 10" && Off(mail) == "10 5", "Chainmail: four minutes, two with help, in haste one; off in a minute, half with help", On(mail) + "; " + Off(mail));
        Assert(On(plate) == "40 40 40 20" && Off(plate) == "20 10" && DonArmorRules.RemoveRounds(plate, false) == 50, "Plate: four minutes with help, in haste four alone and two with help; off in 1d4+1 minutes, half with help", On(plate) + "; " + Off(plate));
        Assert(DonArmorRules.HastyOnly(plate, false) && !DonArmorRules.HastyOnly(plate, true) && !DonArmorRules.HastyOnly(mail, false), "Alone, plate can be put on in haste only");
    }

    // ── A change ────────────────────────────────────────────────────────

    private static void TestPlateAlone(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0];
            ItemData plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE);
            OutOfFightAction a = Change(gm, fighter, plate);
            Assert(a.Refusal != null && a.Refusal.Contains("somebody's help") && Now(gm) == 0 && Inv(fighter).ArmorRobeSlot == null, "Full plate alone is not put on in the ordinary way, and the try costs nothing", Of(a));
            a = Change(gm, fighter, plate, hasty: true);
            Assert(a.Refusal == null && a.RoundsTaken == 4 * Minute && Now(gm) == 4 * Minute && Inv(fighter).ArmorRobeSlot == plate, "In haste it takes four minutes", Of(a));
            Assert(fighter.Stats.ArmorBonus == 7 && plate.EffectiveArmorCheckPenalty == 7, "and its bonus and its check penalty are each 1 worse", $"({fighter.Stats.ArmorBonus}, {plate.EffectiveArmorCheckPenalty})");
        }, ("Fighter", 5));

    private static void TestHaste(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], cleric = party[1];
            ItemData mail = CampActionTests.Give(fighter, ItemIDs.CHAINMAIL);
            OutOfFightAction a = Change(gm, fighter, mail, hasty: true);
            int climb = fighter.Stats.GetSkillBonus("Climb");
            Assert(a.Refusal == null && a.RoundsTaken == Minute && fighter.Stats.ArmorBonus == 4 && mail.EffectiveArmorCheckPenalty == 6, "Chainmail in haste takes one minute, not four, and is 1 worse", Of(a));
            List<KeyValuePair<EquipSlot, ItemData>> melded = Inv(fighter).MeldAllEquipment();
            Inv(fighter).RestoreMeldedEquipment(melded);
            Assert(mail.DonnedHastily && fighter.Stats.ArmorBonus == 4, "A wild shape and back changes nothing in how it sits");
            a = Change(gm, fighter, mail, hasty: true);
            Assert(a.Refusal != null, "Nobody puts on in haste what he wears", Of(a));
            a = Change(gm, fighter, mail);
            Assert(a.Refusal == null && a.RoundsTaken == 5 * Minute && fighter.Stats.ArmorBonus == 5 && mail.EffectiveArmorCheckPenalty == 5 && fighter.Stats.GetSkillBonus("Climb") == climb + 1,
                "Taken off and put on again in the ordinary time it has its full values", Of(a) + $" bonus {fighter.Stats.ArmorBonus}");
            a = Change(gm, fighter, mail);
            Assert(a.Refusal != null && a.Refusal.Contains("worn already"), "and need not be put on a third time", Of(a));
            a = Change(gm, fighter, null, cleric);
            Assert(a.Refusal == null && a.RoundsTaken == 5 && Inv(fighter).ArmorRobeSlot == null && Inv(fighter).Holds(mail) && fighter.Stats.ArmorBonus == 0, "With help it is off in half a minute, and in the pack", Of(a));
            Change(gm, fighter, mail, hasty: true);
            Inv(fighter).Unequip(EquipSlot.Armor);
            Assert(!mail.DonnedHastily && mail.GetTotalArmorBonus() == 5, "In the pack it is an armor like another");
            ItemData leather = Wear(fighter, ItemIDs.LEATHER_ARMOR);
            a = Change(gm, fighter, mail, cleric);
            Assert(a.Refusal == null && a.RoundsTaken == 5 + 2 * Minute && Inv(fighter).Holds(leather), "Another armor: the old one off, then the new one on, both with help", Of(a));
            Inv(fighter).DirectEquip(ItemDatabase.CloneItem(ItemIDs.FULL_PLATE.ToItemID()), EquipSlot.Armor);
            long before = Now(gm);
            a = Change(gm, fighter, null);
            Assert(a.Refusal == null && a.RoundsTaken >= 2 * Minute && a.RoundsTaken <= 5 * Minute && a.RoundsTaken % Minute == 0 && Now(gm) - before == a.RoundsTaken, "Plate comes off alone in two to five minutes", Of(a));
        }, ("Fighter", 5), ("Cleric", 5));

    private static void TestTogether(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController one = party[0], two = party[1], three = party[2], helper = party[3];
            ItemData first = CampActionTests.Give(one, ItemIDs.FULL_PLATE), second = CampActionTests.Give(two, ItemIDs.HALF_PLATE), third = CampActionTests.Give(three, ItemIDs.LEATHER_ARMOR);
            List<OutOfFightAction> done = gm.ChangeArmorTogether(new[] { (one, new ArmorChange { Item = first, Helper = two }), (two, new ArmorChange { Item = second, Helper = one }) });
            Assert(done[0].Refusal == null && done[1].Refusal != null && done[1].Refusal.Contains("busy") && Now(gm) == 4 * Minute && Inv(two).ArmorRobeSlot == null,
                "Two cannot help each other into plate at the same time", string.Join(" ", done.Select(Of)));
            Inv(one).Unequip(EquipSlot.Armor);

            (CharacterController Actor, ArmorChange Change)[] plan = { (three, new ArmorChange { Item = third }), (one, new ArmorChange { Item = first }), (two, new ArmorChange { Item = second }) };
            DonArmorRules.AssignHelpers(plan, party);
            Assert(plan[0].Change.Helper == null && plan[1].Change.Helper == helper && plan[2].Change.Helper == helper, "Whoever changes nothing helps, and serves the two in plate");
            long before = Now(gm);
            done = gm.ChangeArmorTogether(plan);
            Assert(done.All(a => a.Refusal == null) && Now(gm) - before == 4 * Minute && one.Stats.ArmorBonus == 8 && two.Stats.ArmorBonus == 7 && three.Stats.ArmorBonus == 2,
                "Three armors at once: the clock moves by the longest (R21)", string.Join(" ", done.Select(Of)) + $" {Now(gm) - before} rounds");

            foreach (CharacterController c in new[] { one, two, three })
                Inv(c).Unequip(EquipSlot.Armor);
            ItemData last = CampActionTests.Give(three, ItemIDs.FULL_PLATE);
            done = gm.ChangeArmorTogether(new[] { (one, new ArmorChange { Item = first, Helper = helper }), (two, new ArmorChange { Item = second, Helper = helper }), (three, new ArmorChange { Item = last, Helper = helper }) });
            Assert(done[0].Refusal == null && done[1].Refusal == null && done[2].Refusal != null, "A helper has two hands for two, not for three", string.Join(" ", done.Select(Of)));
            var own = new CampTask { Actor = helper, Rounds = 1, Finish = () => null };
            var lent = new CampTask { Actor = one, Helpers = new[] { helper }, HelperServes = 2, Rounds = 1, Finish = () => null };
            CampTasks.Start(gm, new[] { own, lent });
            Assert(own.Refusal == null && lent.Refusal != null, "and none while he has a task of his own", lent.Refusal);
        }, ("Fighter", 5), ("Paladin", 5), ("Rogue", 5), ("Cleric", 5));

    private static void TestTimeLeft(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], cleric = party[1];
            ItemData plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE);
            CampActionTests.BreakWith(gm, 3 * Minute);
            OutOfFightAction a = Change(gm, fighter, plate, cleric);
            Assert(a.Refusal != null && a.Refusal.Contains("4 min") && a.Refusal.Contains("3 min") && a.RoundsTaken == 0 && Now(gm) == 0 && Inv(fighter).ArmorRobeSlot == null, "Four minutes of plate do not fit in three, and say so", Of(a));
            a = Change(gm, fighter, plate, cleric, true);
            Assert(a.Refusal == null && a.RoundsTaken == 2 * Minute, "two in haste with help do", Of(a));
            CampActionTests.BreakWith(gm, 4 * Minute);
            a = Change(gm, fighter, null);
            Assert(a.Refusal != null && a.Refusal.Contains("5 min") && Inv(fighter).ArmorRobeSlot == plate, "Plate is taken off only when its longest time fits: the roll comes after", Of(a));
            gm.Campaign.Stage = LoopStage.DayOff;
            a = Change(gm, fighter, null);
            Assert(a.Refusal == null, "The day off has time", Of(a));
        }, ("Fighter", 5), ("Cleric", 5));

    /// <summary>Nothing is changed while a won fight's stages run, and a full rest ends the harm of haste.</summary>
    private static void TestAfterTheFight(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0];
            ItemData mail = CampActionTests.Give(fighter, ItemIDs.CHAINMAIL), sword = CampActionTests.Give(fighter, ItemIDs.LONGSWORD);
            gm.Campaign.Mode = SessionMode.Campaign;
            gm.Campaign.Stage = LoopStage.Fight;
            OutOfFightAction a = Change(gm, fighter, mail), b = gm.ChangeWornItem(fighter, EquipSlot.RightHand, sword);
            Assert(a.Refusal != null && b.Refusal != null && Now(gm) == 0 && Inv(fighter).ArmorRobeSlot == null && Inv(fighter).RightHandSlot == null, "Between the victory and the break nothing is changed, and the clock stands still", Of(a) + Of(b));
            gm.Campaign.Mode = SessionMode.Skirmish;
            a = Change(gm, fighter, mail, hasty: true);
            Assert(a.Refusal == null && mail.DonnedHastily && fighter.Stats.ArmorBonus == 4, "Control: it is on in haste", Of(a));
            gm.RestorePartyAfterCombat();
            Assert(Inv(fighter).ArmorRobeSlot == mail && !mail.DonnedHastily && fighter.Stats.ArmorBonus == 5, "After the full rest it sits as it should", $"({fighter.Stats.ArmorBonus})");
        }, ("Fighter", 5));

    /// <summary>The character sheet has no question to ask: plate goes on with whoever is free to help, and alone in haste.</summary>
    private static void TestTheSheet(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], cleric = party[1];
            ItemData plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE);
            bool Equip() => gm.TryInventoryEquip(fighter, CampActionTests.IndexOf(fighter, plate), EquipSlot.ArmorRobe, out _);
            Assert(Equip() && Inv(fighter).ArmorRobeSlot == plate && !plate.DonnedHastily, "On the character sheet plate goes on properly while somebody can help");
            Inv(fighter).Unequip(EquipSlot.Armor);
            cleric.Stats.CurrentHP = -3;
            cleric.Stabilize("a friend");
            Assert(Equip() && Inv(fighter).ArmorRobeSlot == plate && plate.DonnedHastily, "and alone it is not refused but put on in haste (PHB p.123)");
        }, ("Fighter", 5), ("Cleric", 5));

    private static void TestOtherItems(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], cleric = party[1];
            ItemData sword = CampActionTests.Give(fighter, ItemIDs.LONGSWORD), axe = CampActionTests.Give(fighter, ItemIDs.BATTLEAXE);
            OutOfFightAction a = gm.ChangeWornItem(fighter, EquipSlot.RightHand, sword);
            Assert(a.Refusal == null && a.RoundsTaken == 1 && Inv(fighter).RightHandSlot == sword, "A sword in hand: one round", Of(a));
            a = gm.ChangeWornItem(fighter, EquipSlot.RightHand, axe);
            Assert(a.Refusal == null && a.RoundsTaken == 1 && Inv(fighter).RightHandSlot == axe && Inv(fighter).Holds(sword), "An axe for the sword: one round, two move actions", Of(a));
            a = gm.ChangeWornItem(fighter, EquipSlot.LeftHand, sword);
            a = gm.ChangeWornItem(fighter, EquipSlot.LeftHand, axe);
            Assert(a.Refusal == null && Inv(fighter).LeftHandSlot == axe && Inv(fighter).RightHandSlot == sword, "From one hand to the other, the two trade places", Of(a));
            var cloak = new ItemData { Id = "test_cloak", Name = "Cloak", Type = ItemType.Misc, Slot = EquipSlot.Back };
            var mantle = new ItemData { Id = "test_mantle", Name = "Mantle", Type = ItemType.Misc, Slot = EquipSlot.Back };
            Inv(fighter).AddItem(cloak);
            Inv(fighter).AddItem(mantle);
            long before = Now(gm);
            a = gm.ChangeWornItem(fighter, EquipSlot.Back, cloak);
            OutOfFightAction b = gm.ChangeWornItem(fighter, EquipSlot.Back, mantle);
            Assert(a.RoundsTaken == 1 && b.RoundsTaken == 2 && Now(gm) - before == 3 && Inv(fighter).BackSlot == mantle, "A cloak takes a round on, and another for it one round off and one on", Of(a) + Of(b));
            a = gm.ChangeWornItem(fighter, EquipSlot.Back, axe);
            Assert(a.Refusal != null && a.RoundsTaken == 0, "An axe is no cloak", Of(a));
            fighter.Stats.CurrentHP = -3;
            fighter.Stabilize("a friend");
            a = gm.ChangeWornItem(fighter, EquipSlot.Back, null);
            b = gm.ChangeWornItem(fighter, EquipSlot.Back, mantle);
            Assert(a.Refusal == null && Inv(fighter).BackSlot == null && b.Refusal != null, "A friend takes it off him while he lies there, and nobody puts it on him", Of(a) + Of(b));
            cleric.Stats.CurrentHP = -3;
            cleric.Stabilize("a friend");
            a = gm.ChangeWornItem(fighter, EquipSlot.RightHand, null);
            Assert(a.Refusal != null && Inv(fighter).RightHandSlot == sword, "With nobody awake nothing changes", Of(a));
        }, ("Fighter", 5), ("Cleric", 5));

    private static void TestWhoCannot(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], cleric = party[1];
            ItemData plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE);
            gm.ApplyCondition(cleric, CombatConditionType.Paralyzed, 4, fighter);
            OutOfFightAction a = Change(gm, fighter, plate, cleric);
            Assert(a.Refusal != null && Now(gm) == 0 && Inv(fighter).ArmorRobeSlot == null && gm.FreeHelperOf(fighter) == null, "Who is paralyzed helps nobody into armor", Of(a));
            a = Change(gm, fighter, plate, fighter);
            Assert(a.Refusal != null, "Nor does anybody help himself", Of(a));
            gm.Campaign.Clock.Advance(5, TimeReason.Break);
            Assert(!ActionCatalog.AvailableTo(fighter).Any(d => d.Id == ActionIds.DonArmor), "No creature has the change of armor among the actions of a fight");
        }, ("Fighter", 5), ("Cleric", 5));

    // ── The Heal skill ──────────────────────────────────────────────────

    private static void TestTakeTen(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterStats stats = party[0].Stats;
            Assert(stats.TakeTen("Heal") == 10 + stats.GetSkillBonus("Heal") && stats.TakeTen("Appraise") == 10 + stats.GetSkillBonus("Appraise"), "Taking 10 is 10 and the modifier (PHB p.65)");
            Assert(stats.TakeTen("No such skill") == -1 && stats.TakeTen("Use Magic Device") == -1, "Where no check can be made, none is made by taking 10");
            gm.ApplyCondition(party[0], CombatConditionType.Blinded, 5, party[0]);
            Assert(stats.TakeTen("Spot") == -1 && stats.TakeTen("Heal") > 0, "A blind creature spots nothing with a 10");
        }, ("Cleric", 1));

    private static void TestCare(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1], rogue = party[2];
            CampaignClock clock = gm.Campaign.Clock;
            cleric.Stats.WIS = 20;
            rogue.Stats.CurrentHP = -10;
            OutOfFightAction Care() => gm.RunTask(HealSkillRules.CareTask(gm, cleric, party), TimeReason.Care);

            // A day of four fights: the morning's hour, four fights of a minute, a break of two hours after each but the last.
            gm.Campaign.Stage = LoopStage.DayOff;
            clock.Advance(Hour + 3 * 2 * Hour + 4 * Minute, TimeReason.Break);
            long before = clock.Now;
            OutOfFightAction a = Care();
            Assert(a.Refusal != null && a.Refusal.Contains("too late") && clock.Now == before && fighter.LongTermCareDay == 0, "After a day of four fights no eight hours are left before 22:00", Of(a) + $" at {clock.HourOfDay}:{clock.MinuteOfHour}");
            gm.Campaign.StartClockOver();
            gm.Campaign.Stage = LoopStage.DayOff;
            clock.Advance(Hour + 2 * 2 * Hour + 3 * Minute, TimeReason.Break);
            before = clock.Now;
            a = Care();
            Assert(a.Refusal == null && clock.Now - before == 8 * Hour && fighter.LongTermCareDay == 1 && cleric.LongTermCareDay == 0 && rogue.LongTermCareDay == 0,
                "After three fights they are: the fighter has the day's care, the healer and the dead have not", Of(a) + $" {fighter.LongTermCareDay} {cleric.LongTermCareDay} {rogue.LongTermCareDay}");
            clock.AdvanceTo(23, TimeReason.Night);
            a = Care();
            Assert(a.Refusal != null, "At 23:00 it is night", Of(a));

            gm.Campaign.Stage = LoopStage.Break;
            CampActionTests.BreakWith(gm, 2 * Hour);
            a = Care();
            Assert(a.Refusal != null, "A break is no day", Of(a));

            rogue.Stats.CurrentHP = 5;
            Force(1);
            Assert(HealSkillRules.LongTermCare(cleric, party).SequenceEqual(new[] { fighter, rogue }), "A cleric whom 10 brings to 15 takes 10 and fails nobody", "Heal " + cleric.Stats.GetSkillBonus("Heal"));
            cleric.Stats.WIS = 6;
            Assert(HealSkillRules.LongTermCare(cleric, party).Count == 0, "One who must roll fails with a 1");
            Force(20);
            Assert(HealSkillRules.LongTermCare(cleric, party).Count == 2, "and succeeds with a 20");
            ScenarioHooks.RollFilter = null;
            Assert(HealSkillRules.LongTermCare(cleric, Enumerable.Empty<CharacterController>()).Count == 0, "Nobody to care for: nobody cared for");
        }, ("Cleric", 1), ("Fighter", 1), ("Rogue", 1));

    private static void TestDisease(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            var fever = new ActiveDisease(DiseaseDatabase.GetDisease(DiseaseType.FilthFever));
            fighter.ActiveDiseases.Add(fever);
            OutOfFightAction a = gm.RunTask(HealSkillRules.DiseaseTask(cleric, fighter), TimeReason.Care);
            Assert(a.Refusal != null && Now(gm) == 0, "What nobody has noticed yet is not treated", Of(a));
            fever.IsIncubating = false;
            fever.DaysUntilActive = 0;
            a = gm.RunTask(HealSkillRules.DiseaseTask(cleric, fighter), TimeReason.Care);
            Assert(a.Refusal == null && a.RoundsTaken == 10 * Minute && fever.Treated && fever.HealCheck >= fever.DiseaseData.FortitudeDC, "Treating it takes ten minutes", Of(a) + " Heal " + fever.HealCheck);
            a = gm.RunTask(HealSkillRules.DiseaseTask(cleric, fighter), TimeReason.Care);
            Assert(a.Refusal != null, "once before each save (PHB p.76, trying again)", Of(a));
            int strength = fighter.Stats.GetAbilityDamage(AbilityType.DEX) + fighter.Stats.GetAbilityDamage(AbilityType.CON);
            Force(1);
            fighter.ProcessDiseaseEffectsDaily();
            Assert(fever.ConsecutiveSuccessfulSaves == 1 && !fever.Treated && fighter.Stats.GetAbilityDamage(AbilityType.DEX) + fighter.Stats.GetAbilityDamage(AbilityType.CON) == strength,
                "The healer's check counts in the place of the patient's 1", $"({fever.ConsecutiveSuccessfulSaves} saves)");
            fighter.ProcessDiseaseEffectsDaily();
            Assert(fever.ConsecutiveSuccessfulSaves == 0, "and for that one save only");
            ScenarioHooks.RollFilter = null;
            Assert(HealSkillRules.Treatable(fighter).Any(), "Then he can be treated again");

            int bonus = cleric.Stats.GetSkillBonus("Heal");
            ItemData kit = CampActionTests.Give(cleric, ItemIDs.HEALERS_KIT);
            Force(3);
            HealSkillRules.TreatDisease(cleric, fighter);
            Assert(fever.HealCheck == 12 + bonus && kit.CurrentCharges == 9, "The healer does not know the disease's DC: he takes 10 whatever it is, and uses the kit he has", $"(Heal {fever.HealCheck}, {bonus}, {kit.CurrentCharges} uses)");
            fever.Treated = false;
            HealSkillRules.TreatDisease(cleric, fighter, roll: true);
            Assert(fever.HealCheck == 5 + bonus && kit.CurrentCharges == 8, "unless he chooses to roll", $"(Heal {fever.HealCheck})");
            ScenarioHooks.RollFilter = null;
        }, ("Cleric", 1), ("Fighter", 1));

    // ── The healer's kit ────────────────────────────────────────────────

    private static void TestKitItem()
    {
        ItemData kit = ItemDatabase.CloneItem(ItemIDs.HEALERS_KIT.ToItemID());
        Assert(kit != null && kit.BasePriceGp == 50 && kit.WeightLbs == 1f && kit.CurrentCharges == 10 && HealSkillRules.IsKit(kit) && ItemDatabase.Get(ItemID.GearHealersKit) != null,
            "A healer's kit: 50 gp, 1 lb., ten uses (PHB p.128, p.130)");
        decimal full = StoreSelling.SellValue(50, kit);
        kit.CurrentCharges = 4;
        Assert(full == 25m && StoreSelling.SellValue(50, kit) == 10m && kit.GetStatSummary().Contains("Uses left: 4"), "What is left of it sells for its share", $"({full}, {StoreSelling.SellValue(50, kit)}; {kit.GetStatSummary()})");
    }

    private static void TestKit(GameManager gm)
        => CampActionTests.With(gm, party =>
        {
            CharacterController fighter = party[0], rogue = party[1], druid = party[2];
            int bonus = fighter.Stats.GetSkillBonus("Heal");
            Force(12);
            Assert(HealSkillRules.Check(fighter, 15, false, HealSkillRules.CareContext, out bool with) == 12 + bonus && !with, "Without a kit the check is the roll and the skill");
            ItemData kit = CampActionTests.Give(fighter, ItemIDs.HEALERS_KIT);
            kit.CurrentCharges = 2;
            Assert(HealSkillRules.Check(fighter, 15, false, HealSkillRules.CareContext, out with) == 14 + bonus && with && kit.CurrentCharges == 1, "With one it is 2 more, and the kit has a use less");
            Assert(HealSkillRules.Check(fighter, 1 + bonus, false, HealSkillRules.CareContext, out with) == 12 + bonus && !with && kit.CurrentCharges == 1, "Who cannot fail leaves it in the pack");

            Assert(HealSkillRules.BonusAgainst(fighter, 15) == bonus + 2 && HealSkillRules.BonusAgainst(fighter, 1 + bonus) == bonus && HealSkillRules.BonusAgainst(rogue, 15) == rogue.Stats.GetSkillBonus("Heal") && kit.CurrentCharges == 1,
                "A label and the choice of a helper count the kit, and use nothing up");
            ItemData hers = CampActionTests.Give(druid, ItemIDs.HEALERS_KIT);
            druid.StartNewTurn();
            WildShapeRules.Assume(druid, "wolf_pack_hunter");
            HealSkillRules.Check(druid, 30, false, HealSkillRules.CareContext, out with);
            Assert(WildShapeRules.IsWildShaped(druid.Stats) && !with && hers.CurrentCharges == 10, "A wolf cannot use her kit, and it loses nothing");

            int heal = 15 - 2 - bonus; // enough with the kit alone
            Force(heal);
            rogue.Stats.CurrentHP = -4;
            OutOfFightAction a = gm.RunOutOfFight(AftermathPolicy.FirstAid(fighter, rogue));
            Assert(a.Refusal == null && rogue.Stats.StabilizedWithHelp && !Inv(fighter).Holds(kit), "First aid uses it too, and with the last use it is gone", Of(a) + $" a {heal} and {bonus}");
            ScenarioHooks.RollFilter = null;
        }, ("Fighter", 1), ("Rogue", 1), ("Druid", 7));
}
}
#endif
