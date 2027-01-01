using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Campaign
{
/// <summary>
/// The rules of a level-up without a window (<see cref="LevelUpRules"/>, gameplay loop step 6): what each step offers and what
/// each choice does. LevelUpGoldenTests has the same rules through the windows, class by class; this suite checks what no
/// window of that record shows: an empty offer, a refused pick, a choice made without a panel. Average hit points, no dice.
/// Needs Play mode, as the other suites that add a CharacterController.
/// </summary>
public static class LevelUpRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<GameObject> _built = new List<GameObject>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== LEVEL-UP RULES WITHOUT A WINDOW (gameplay loop step 6) ==========");

        if (!Application.isPlaying)
        {
            Assert(false, "The suite needs Play mode");
            return;
        }

        TestHelpers.EnsureCoreDatabasesInitialized();
        HPCalculationMode hitPoints = GameSettings.Instance.hpCalculationMode;
        GameSettings.Instance.hpCalculationMode = HPCalculationMode.Average;
        try
        {
            Run(TestOpenAndFinish);
            Run(TestClasses);
            Run(TestAbility);
            Run(TestBonusFeatLevels);
            Run(TestFeatOffers);
            Run(TestFeatChoices);
            Run(TestFeatsThatNameSomething);
            Run(TestUnmetPicks);
            Run(TestSkills);
            Run(TestSkillPointsOfNewClass);
            Run(TestSkillPointsByLastingIntelligence);
            Run(TestUnderRunningSpells);
            Run(TestInWolfForm);
            Run(TestFeatsOfAForm);
            Run(TestSpentSpells);
            Run(TestWizardChoices);
            Run(TestDomains);
            Run(TestSpellcasting);
            Run(TestWizardSpellOffer);
            Run(TestSpellsKnownOffer);
            Run(TestFinishAfterAbility);
        }
        finally
        {
            GameSettings.Instance.hpCalculationMode = hitPoints;
        }

        Debug.Log($"====== Level-up rules results: {_passed} passed, {_failed} failed ======");
    }

    private static void Run(System.Action test)
    {
        try { test(); }
        catch (System.Exception ex) { Assert(false, test.Method.Name + " runs to its end", ex.ToString()); }
        finally
        {
            TestHelpers.Cleanup(_built.ToArray<Object>());
            _built.Clear();
        }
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

    private static void AssertEq<T>(T got, T want, string testName) => Assert(Equals(got, want), testName, $"got {got}, expected {want}");

    private static void AssertList(IEnumerable<string> got, string want, string testName) => AssertEq(string.Join(", ", got), want, testName);

    // ========== HELPERS ==========

    /// <summary>A character of one class with <paramref name="pending"/> levels waiting; no feats but what the class gives.</summary>
    private static CharacterController NewCharacter(string cls, int level, int pending = 0, int str = 15, int dex = 14,
        int intelligence = 10, int wis = 10, int cha = 10, string race = "Dwarf")
    {
        var go = new GameObject("LevelUpRulesTest_" + cls);
        _built.Add(go);
        CharacterController controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: "Rules " + cls, level: level, characterClass: cls,
            str: str, dex: dex, con: 12, wis: wis, intelligence: intelligence, cha: cha,
            bab: 0, armorBonus: 0, shieldBonus: 0,
            damageDice: 4, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: race);
        controller.Stats = stats;
        stats.InitializeSkills(cls, level);
        stats.AvailableSkillPoints = 0;
        stats.PendingLevelUps = pending;
        stats.EnsureMulticlassDataInitialized();
        return controller;
    }

    private static SpellcastingComponent GiveSpells(CharacterController controller, IEnumerable<string> known)
    {
        SpellcastingComponent sc = controller.gameObject.AddComponent<SpellcastingComponent>();
        sc.SelectedSpellIds = known.ToList();
        sc.Init(controller.Stats);
        return sc;
    }

    /// <summary>A session whose level in <paramref name="cls"/> is applied.</summary>
    private static LevelUpSession Applied(CharacterController character, string cls)
    {
        LevelUpSession session = LevelUpRules.Open(character);
        LevelUpRules.ApplyClass(session, cls);
        return session;
    }

    private static LevelUpSession SessionWith(CharacterController character, LevelUpData data)
        => new LevelUpSession { Character = character, Data = data, ClassName = data.SelectedClassName };

    private static List<string> SpellIds(string cls, int level) => SpellDatabase.GetSpellsForClassAtLevel(cls, level).Select(s => s.SpellId).ToList();

    private static bool Offers(CharacterStats stats, LevelUpFeatSource source, string feat, params string[] picked)
        => LevelUpRules.FeatChoices(stats, source, 0, picked).Any(f => f.FeatName == feat);

    // ========== OPEN, CLASS, ABILITY ==========

    private static void TestOpenAndFinish()
    {
        Assert(LevelUpRules.Open(null) == null, "No character: no session");

        CharacterController fighter = NewCharacter("Fighter", 1, pending: 2);
        LevelUpSession first = LevelUpRules.Open(fighter);
        AssertEq((first.Data.OldLevel, first.Data.NewLevel, first.ClassName), (1, 2, "Fighter"), "Two levels wait: the first is the 2nd, in the present class");
        Assert(LevelUpRules.LevelPending(first), "A level is pending until its class is applied");
        LevelUpRules.ApplyClass(first, "Fighter");
        Assert(LevelUpRules.Finish(first), "Finish says that another level is waiting");
        LevelUpSession second = LevelUpRules.Open(fighter);
        AssertEq((second.Data.OldLevel, second.Data.NewLevel), (2, 3), "The next session is the 3rd level");
        LevelUpRules.ApplyClass(second, "Fighter");
        Assert(!LevelUpRules.Finish(second), "Finish says that none is left");
        AssertEq(fighter.Stats.Level, 3, "The fighter is of 3rd level");
    }

    private static void TestClasses()
    {
        CharacterController fighter = NewCharacter("Fighter", 1, pending: 1);
        LevelUpSession session = LevelUpRules.Open(fighter);
        List<string> classes = LevelUpRules.ClassChoices(session);
        AssertEq(classes.Count, 11, "Eleven classes to choose from (PHB ch.3)");
        Assert(!classes.Intersect(new[] { "Warrior", "Adept", "Commoner", "Expert", "Aristocrat" }).Any(), "No NPC class is offered");
        AssertEq(LevelUpRules.ClassChoices(session).Count, 11, "Asked twice, the list is the same");

        CharacterController warrior = NewCharacter("Warrior", 1, pending: 1);
        Assert(!LevelUpRules.ClassChoices(LevelUpRules.Open(warrior)).Contains("Warrior"), "Nor to a character who has it");

        session.ClassName = null;
        LevelUpRules.ClassChoices(session);
        AssertEq(session.ClassName, "Fighter", "With no class chosen it is the present one");

        LevelUpRules.ChooseClass(session, "Wizard");
        Assert(session.Data.NeedsSpellSelection, "Looking at the wizard: the level goes to the spells");
        AssertEq((fighter.Stats.GetClassLevel("Wizard"), fighter.Stats.PendingLevelUps), (0, 1), "Looking applies nothing");

        int before = fighter.Stats.MaxHP;
        LevelUpRules.ApplyClass(session, "Wizard");
        AssertEq((fighter.Stats.GetClassLevel("Fighter"), fighter.Stats.GetClassLevel("Wizard"), fighter.Stats.PendingLevelUps), (1, 1, 0), "The level is applied in the class chosen");
        AssertEq(session.AdvancingClass, "Wizard", "The advancing class is the wizard");
        Assert(fighter.Stats.MaxHP > before, "The hit die is taken with the class");
        before = fighter.Stats.MaxHP;
        LevelUpRules.ApplyClass(session, "Wizard");
        AssertEq((fighter.Stats.GetClassLevel("Wizard"), fighter.Stats.MaxHP), (1, before), "With no level pending nothing is applied again");
    }

    private static void TestAbility()
    {
        LevelUpSession to4 = LevelUpRules.Open(NewCharacter("Fighter", 3, pending: 1));
        LevelUpSession to5 = LevelUpRules.Open(NewCharacter("Fighter", 4, pending: 1));
        AssertEq((to4.Data.NeedsAbilityIncrease, to5.Data.NeedsAbilityIncrease), (true, false), "An ability score rises at 4th level, not at 5th (PHB p.58)");

        CharacterStats s = to4.Stats;
        int[] Scores() => new[] { s.STR, s.DEX, s.CON, s.INT, s.WIS, s.CHA, s.BaseSTR, s.BaseDEX, s.BaseCON, s.BaseINT, s.BaseWIS, s.BaseCHA };
        var order = new[] { AbilityType.STR, AbilityType.DEX, AbilityType.CON, AbilityType.INT, AbilityType.WIS, AbilityType.CHA };
        for (int i = 0; i < order.Length; i++)
        {
            int[] want = Scores();
            want[i]++;
            want[i + 6]++;
            LevelUpRules.ApplyAbility(to4, order[i]);
            AssertList(Scores().Select(v => v.ToString()), string.Join(", ", want), $"{order[i]} rises by 1, the score and its base, and no other");
        }
        AssertEq(to4.Data.SelectedAbility, "CHA", "The data names the score chosen last");
        int[] same = Scores();
        LevelUpRules.ApplyAbility(to4, AbilityType.None);
        Assert(Scores().SequenceEqual(same) && to4.Data.SelectedAbility == "CHA", "No ability: nothing rises");
    }

    // ========== FEATS ==========

    /// <summary>
    /// The class levels with a bonus feat, asked after the level is applied (CHR-133): fighter 2, 4, 6, 8 (PHB p.38), monk 2 and 6,
    /// each from its own list (p.41), wizard 5 (p.57); the first level in the class as a second class too. The summary says the same.
    /// </summary>
    private static void TestBonusFeatLevels()
    {
        AssertEq(BonusFeatLevels("Fighter", "Fighter"), "2, 4, 6, 8", "A fighter's bonus feats from 2nd to 8th level");
        AssertEq(BonusFeatLevels("Wizard", "Wizard"), "5", "A wizard's");
        AssertEq(BonusFeatLevels("Monk", "Monk"), "2 (list 2), 6 (list 6)", "A monk's");
        AssertEq(BonusFeatLevels("Rogue", "Monk"), "1 (list 1), 2 (list 2), 6 (list 6)", "Those of a rogue who becomes a monk");
        AssertEq(BonusFeatLevels("Rogue", "Fighter"), "1, 2, 4, 6", "Those of a rogue who becomes a fighter");
        AssertEq(BonusFeatLevels("Rogue", "Rogue"), "", "A rogue has none here");

        // Two feats a list (p.41). Improved Unarmed Strike comes with the class and is no choice, though this monk lacks it (CHR-007).
        CharacterStats newMonk = Applied(NewCharacter("Rogue", 1, pending: 1), "Monk").Stats;
        AssertEq(MonkList(newMonk, 1), "Improved Grapple, Stunning Fist", "The list of a new monk who was a rogue");
        AssertEq(MonkList(newMonk, 2), "Combat Reflexes, Deflect Arrows", "Of her 2nd level");
        AssertEq(MonkList(newMonk, 6), "Improved Disarm, Improved Trip", "Of her 6th");
    }

    private static string MonkList(CharacterStats stats, int monkLevel)
        => string.Join(", ", LevelUpRules.FeatList(stats, LevelUpFeatSource.MonkBonus, monkLevel).Select(f => f.FeatName).OrderBy(n => n));

    /// <summary>The levels in <paramref name="cls"/> that offer a class bonus feat while a character of 1st level goes to 8th in it.</summary>
    private static string BonusFeatLevels(string first, string cls)
    {
        CharacterController character = NewCharacter(first, 1, pending: 7);
        var found = new List<string>();
        for (int to = 2; to <= 8; to++)
        {
            LevelUpSession session = LevelUpRules.Open(character);
            LevelUpRules.ChooseClass(session, cls);
            string shown = Offered(session);
            LevelUpRules.ApplyClass(session, cls);
            string offered = Offered(session);
            AssertEq(offered, shown, $"{first} 1, {cls} from 2nd level on, to {to}: the lists asked are those the summary counts");
            int monkLevel = session.Data.MonkBonusFeatLevelToSelect;
            if (LevelUpRules.FeatOffers(session).Any(o => o.source != LevelUpFeatSource.General))
                found.Add(character.Stats.GetClassLevel(cls) + (monkLevel > 0 ? $" (list {monkLevel})" : ""));
        }
        return string.Join(", ", found);
    }

    private static string Offered(LevelUpSession session)
        => string.Join(", ", LevelUpRules.FeatOffers(session).Select(o => $"{o.source} {o.count}")) + $" of {session.Data.MonkBonusFeatLevelToSelect}";

    private static void TestFeatOffers()
    {
        CharacterController monk = NewCharacter("Monk", 2);
        var all = new LevelUpData { NeedsFeat = true, GeneralFeatsToSelect = 1, FighterBonusFeatsToSelect = 1, MonkBonusFeatLevelToSelect = 2, WizardBonusFeatsToSelect = 2 };
        AssertList(LevelUpRules.FeatOffers(SessionWith(monk, all)).Select(o => $"{o.source} {o.count}"),
            "General 1, FighterBonus 1, MonkBonus 1, WizardBonus 2", "The feat lists are asked in this order");
        all.NeedsFeat = false;
        AssertEq(LevelUpRules.FeatOffers(SessionWith(monk, all)).Count, 0, "A level without a feat asks for none");
        AssertEq(LevelUpRules.FeatOffers(Applied(NewCharacter("Rogue", 1, pending: 1), "Rogue")).Count, 0, "A rogue gets no feat at 2nd level");
        AssertList(LevelUpRules.FeatOffers(Applied(NewCharacter("Rogue", 2, pending: 1), "Rogue")).Select(o => $"{o.source} {o.count}"), "General 1", "One at 3rd");

        // The monk's second list: Combat Reflexes and Deflect Arrows (PHB p.41).
        AssertList(LevelUpRules.FeatChoices(monk.Stats, LevelUpFeatSource.MonkBonus, 2, null).Select(f => f.FeatName).OrderBy(n => n),
            "Combat Reflexes, Deflect Arrows", "The monk's 2nd-level list, without prerequisites");
        monk.Stats.AddFeat("Combat Reflexes");
        AssertList(LevelUpRules.FeatChoices(monk.Stats, LevelUpFeatSource.MonkBonus, 2, null).Select(f => f.FeatName), "Deflect Arrows", "Without the feat he has");
        Assert(!LevelUpRules.HasNothingToPick(monk.Stats, LevelUpFeatSource.MonkBonus, 2), "One is left to pick");
        monk.Stats.AddFeat("Deflect Arrows"); // picked as the general feat of the same level
        Assert(LevelUpRules.HasNothingToPick(monk.Stats, LevelUpFeatSource.MonkBonus, 2), "A monk with both has nothing to pick (PHB p.41, delegated RAW reading)");
        Assert(!LevelUpRules.HasNothingToPick(monk.Stats, LevelUpFeatSource.General, 0), "That is the monk's list only");
    }

    private static void TestFeatChoices()
    {
        CharacterStats fighter = NewCharacter("Fighter", 3).Stats;
        Assert(Offers(fighter, LevelUpFeatSource.General, "Power Attack") && !Offers(fighter, LevelUpFeatSource.General, "Cleave"),
            "Power Attack is offered (Str 13), Cleave is not yet (PHB p.92, p.98)");
        HashSet<string> own = fighter.Feats;
        string names = string.Join(",", own);
        Assert(Offers(fighter, LevelUpFeatSource.General, "Cleave", "Power Attack") && !Offers(fighter, LevelUpFeatSource.General, "Power Attack", "Power Attack"),
            "With Power Attack picked in the same step Cleave is, and Power Attack is not again");
        Assert(ReferenceEquals(fighter.Feats, own) && string.Join(",", own) == names, "Looking at prerequisites leaves the character's feats as they were");
        fighter.AddFeat("Power Attack");
        Assert(!Offers(fighter, LevelUpFeatSource.General, "Power Attack") && Offers(fighter, LevelUpFeatSource.General, "Cleave"), "A feat he has is not offered, what it opens is");
        Assert(!Offers(fighter, LevelUpFeatSource.General, FeatDefinitions.ArmorProficiencyHeavy), "Nor a proficiency his class gives (PHB p.89)");

        Assert(Offers(fighter, LevelUpFeatSource.General, "Iron Will") && !Offers(fighter, LevelUpFeatSource.FighterBonus, "Iron Will"), "Iron Will is no fighter bonus feat (PHB p.38)");
        Assert(LevelUpRules.FeatChoices(fighter, LevelUpFeatSource.FighterBonus, 0, null).All(f => f.IsFighterBonus), "The fighter's list holds fighter bonus feats only");
        List<FeatDefinition> wizard = LevelUpRules.FeatList(fighter, LevelUpFeatSource.WizardBonus);
        Assert(wizard.Count > 0 && wizard.All(f => f.IsWizardBonus), "The wizard's list holds metamagic, item creation and Spell Mastery only (PHB p.57)");
        Assert(LevelUpRules.FeatChoices(fighter, LevelUpFeatSource.WizardBonus, 0, null).Count < wizard.Count, "It shows feats the character does not qualify for, and does not offer them");
        AssertEq(LevelUpRules.FeatChoices(null, LevelUpFeatSource.General, 0, null).Count, 0, "No character: no feats");
    }

    private static void TestFeatsThatNameSomething()
    {
        CharacterStats fighter = NewCharacter("Fighter", 4).Stats;
        FeatDefinition focus = FeatDefinitions.GetFeat("Weapon Focus"), toughness = FeatDefinitions.GetFeat("Toughness");
        var names = new List<string> { "Weapon Focus" };
        var weapons = new Dictionary<string, List<string>> { ["Weapon Focus"] = new List<string> { "Longsword" } };
        LevelUpFeatState one = LevelUpRules.FeatStateOf(fighter, focus, LevelUpFeatSource.General, names, weapons, 1);
        LevelUpFeatState two = LevelUpRules.FeatStateOf(fighter, focus, LevelUpFeatSource.General, names, weapons, 2);
        Assert(one.Picked && !one.CanPickAgain && !one.CanPick, "Weapon Focus picked with the only feat of the step cannot be picked again");
        Assert(two.Picked && two.CanPickAgain && two.CanPick, "With a second feat it can, for another weapon");
        Assert(LevelUpRules.FeatOptions(fighter, "Weapon Focus", null).Contains("Longsword")
               && !LevelUpRules.FeatOptions(fighter, "Weapon Focus", new[] { "Weapon Focus (Longsword)" }).Contains("Longsword"), "The longsword is named once");
        AssertList(LevelUpRules.FeatOptions(fighter, "Weapon Specialization", new[] { "Weapon Focus (Longsword)" }), "Longsword",
            "Weapon Specialization takes the weapon of the Weapon Focus picked with it (PHB p.102)");
        Assert(Offers(fighter, LevelUpFeatSource.FighterBonus, "Weapon Specialization", "Weapon Focus (Longsword)") && !Offers(fighter, LevelUpFeatSource.FighterBonus, "Weapon Specialization"),
            "It is offered with that Weapon Focus only");
        Assert(LevelUpRules.FeatStateOf(fighter, toughness, LevelUpFeatSource.General, new List<string> { "Toughness" }, null, 2).CanPickAgain, "Toughness may be taken twice (PHB p.101)");

        int max = fighter.TotalMaxHP;
        fighter.CurrentHP = max - 4;
        LevelUpRules.ApplyFeats(fighter, new[] { "Weapon Focus (Longsword)", "", "Toughness", "Toughness" });
        Assert(fighter.HasOwnFeat("Weapon Focus") && fighter.GetFeatParameters("Weapon Focus").SequenceEqual(new[] { "Longsword" }), "The feat is given with its weapon");
        AssertEq((fighter.TotalMaxHP, fighter.CurrentHP), (max + 6, max + 2), "Two takings of Toughness give 6 hit points at once, wounds stay (PHB p.101)");
    }

    private static void TestUnmetPicks()
    {
        CharacterStats fighter = NewCharacter("Fighter", 4).Stats;
        var none = new Dictionary<string, List<string>>();
        AssertEq(LevelUpRules.FindUnmetPick(fighter, LevelUpFeatSource.General, new[] { "Cleave", "Power Attack" }, none, out _), null, "Cleave with Power Attack is confirmed, in any order");
        AssertEq(LevelUpRules.FindUnmetPick(fighter, LevelUpFeatSource.General, new[] { "Cleave" }, none, out List<string> missing), "Cleave", "Cleave alone is not");
        Assert(missing != null && missing.Any(m => m.Contains("Power Attack")), "It says what is missing", missing == null ? "nothing" : string.Join(", ", missing));
        AssertEq(LevelUpRules.FindUnmetPick(fighter, LevelUpFeatSource.MonkBonus, new[] { "Cleave" }, none, out _), null, "A monk's bonus feat needs no prerequisite (PHB p.41)");

        var axes = new Dictionary<string, List<string>> { ["Weapon Focus"] = new List<string> { "Longsword" }, ["Weapon Specialization"] = new List<string> { "Greataxe" } };
        AssertEq(LevelUpRules.FindUnmetPick(fighter, LevelUpFeatSource.General, new[] { "Weapon Focus", "Weapon Specialization" }, axes, out missing), "Weapon Specialization (Greataxe)",
            "A specialization in a weapon without its own Weapon Focus is found");
        Assert(missing == null, "And names no missing feat");
    }

    // ========== SKILLS ==========

    private static void TestSkills()
    {
        CharacterController fighter = NewCharacter("Fighter", 1, pending: 1);
        CharacterStats s = fighter.Stats;
        s.SetClassSkillPointPool("Fighter", 3);
        s.TotalSkillPoints = 8;
        s.AvailableSkillPoints = 5; // of character creation: the level-up leaves them alone
        LevelUpSession session = Applied(fighter, "Fighter");
        AssertEq(LevelUpRules.SkillPoints(session), 5, "A fighter's 2 points (Int 10) and the 3 of his pool");

        LevelUpSkillPoints open = LevelUpRules.OpenSkills(session);
        AssertEq((s.TotalSkillPoints, s.AvailableSkillPoints, open.NewPoints, open.PoolPoints), (5, 5, 2, 3), "While they are spent the counters hold the level's points");
        LevelUpRules.CloseSkills(open);
        AssertEq((s.TotalSkillPoints, s.AvailableSkillPoints, s.GetClassSkillPointPool("Fighter")), (10, 5, 5), "Nothing spent: all go to the pool, the total grows by the new ones");

        // Climb is a class skill (1 point), Hide is not (2 points), 5 + 2 of the next level.
        s.PendingLevelUps = 1;
        s.EnsureMulticlassDataInitialized();
        session = Applied(fighter, "Fighter");
        int climb = s.Skills["Climb"].Ranks, hide = s.Skills["Hide"].Ranks;
        LevelUpRules.ApplySkills(session, new Dictionary<string, int> { ["Climb"] = 2, ["Hide"] = 1, ["Jump"] = 1 });
        AssertEq((s.Skills["Climb"].Ranks - climb, s.Skills["Hide"].Ranks - hide, s.GetClassSkillPointPool("Fighter")), (2, 1, 2), "Ranks cost 1 in a class skill, 2 in another (PHB p.61)");
        AssertEq((s.TotalSkillPoints, s.AvailableSkillPoints), (12, 5), "The counters are back");

        s.PendingLevelUps = 1;
        s.EnsureMulticlassDataInitialized();
        session = Applied(fighter, "Fighter");
        LevelUpRules.ApplySkills(session, new Dictionary<string, int> { ["Climb"] = 99, ["Hide"] = 99 });
        AssertEq(s.GetClassSkillPointPool("Fighter") + (s.Skills["Climb"].Ranks - climb - 2) + 2 * (s.Skills["Hide"].Ranks - hide - 1), 4, "No more ranks than the points buy");
        Assert(s.Skills["Climb"].Ranks <= s.GetSkillMaxRanks("Climb"), "Nor than the cap");

        AssertEq(LevelUpRules.OpenSkills(SessionWith(fighter, new LevelUpData { SelectedClassName = "Fighter" })), null, "No points: nothing is opened");
        AssertEq(LevelUpRules.SkillPoints(Applied(NewCharacter("Fighter", 1, pending: 1, race: "Human"), "Fighter")), 3, "A human's extra point (PHB p.13)");
    }

    /// <summary>Only the 1st character level is fourfold: a new class gives the points of one more level (PHB p.59; CHR-133).</summary>
    private static void TestSkillPointsOfNewClass()
    {
        LevelUpSession session = LevelUpRules.Open(NewCharacter("Fighter", 1, pending: 1));
        LevelUpRules.ChooseClass(session, "Rogue");
        AssertEq((session.Data.SkillPointsNew, session.Data.SkillPointsToAllocate), (8, 8), "A fighter with Int 10 looks at the rogue: 8 points");
        LevelUpRules.ApplyClass(session, "Rogue");
        AssertEq(LevelUpRules.SkillPoints(session), 8, "And gets 8");
    }

    /// <summary>
    /// The score with its permanent changes counts: race, inherent bonus, drain and the increase of this very level, but no
    /// ability damage and no enhancement bonus of a spell or an item (PHB p.58; CHR-133, ITM-401).
    /// </summary>
    private static void TestSkillPointsByLastingIntelligence()
    {
        int Points(CharacterController c) => LevelUpRules.SkillPoints(LevelUpRules.Open(c));

        // A wizard has 2 + Int. At 4th level one score rises.
        CharacterController odd = NewCharacter("Wizard", 3, pending: 1, intelligence: 15);
        LevelUpSession session = Applied(odd, "Wizard");
        AssertEq(LevelUpRules.SkillPoints(session), 4, "Wizard with Int 15 at 4th level: 4 points");
        LevelUpRules.ApplyAbility(session, AbilityType.INT);
        AssertEq((session.Data.SkillPointsToAllocate, LevelUpRules.SkillPoints(session)), (5, 5), "Int 16 at this level: 5 at once");
        LevelUpRules.ApplySkills(session, new Dictionary<string, int> { ["Spellcraft"] = 5 });
        AssertEq((odd.Stats.Skills["Spellcraft"].Ranks, odd.Stats.GetClassSkillPointPool("Wizard")), (5, 0), "And all 5 can be spent");

        session = Applied(NewCharacter("Wizard", 3, pending: 1, intelligence: 15), "Wizard");
        LevelUpRules.ApplyAbility(session, AbilityType.DEX);
        AssertEq(LevelUpRules.SkillPoints(session), 4, "Another score raised: still 4");

        CharacterController wizard = NewCharacter("Wizard", 1, pending: 1, intelligence: 16);
        CharacterStats s = wizard.Stats;
        AssertEq((Points(wizard), s.LastingAbilityScore(AbilityType.INT)), (5, 16), "Int 16: 5 points");
        s.WondrousEnhancementINT = 6;
        AssertEq((s.EffectiveINTScore, Points(wizard)), (22, 5), "A headband of intellect +6 adds none (DMG p.258)");
        s.WondrousEnhancementINT = 0;
        StatusEffectManager effects = wizard.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(s);
        effects.AddEffect(SpellDatabase.GetSpell(SpellNames.FOXS_CUNNING), "Test", 5);
        AssertEq((s.EffectiveINTScore, Points(wizard)), (20, 5), "Nor does fox's cunning (PHB p.233)");
        s.AbilityScoreDamage.ApplyDamage(AbilityType.INT, 4);
        AssertEq((s.EffectiveINTScore, Points(wizard)), (16, 5), "Ability damage takes none away");
        s.AbilityScoreDamage.ApplyDrain(AbilityType.INT, 2);
        AssertEq((s.LastingAbilityScore(AbilityType.INT), Points(wizard)), (14, 4), "Drain does");
        s.GrantInherentBonus(AbilityType.INT, 4);
        AssertEq((s.LastingAbilityScore(AbilityType.INT), Points(wizard)), (18, 6), "And an inherent bonus adds");

        // Bestow Curse is permanent, so its -6 counts, never below 1 (PHB p.58, p.203; CRE-291).
        CharacterController cursed = NewCharacter("Wizard", 1, pending: 1, intelligence: 16), dull = NewCharacter("Wizard", 1, pending: 1, intelligence: 5);
        AssertEq((Points(cursed), Points(dull)), (5, 1), "Control: Int 16 gives 5 points, Int 5 the least, 1");
        foreach (CharacterController c in new[] { cursed, dull })
            CurseTracker.AddCurse(c, new CurseEffectData { Type = CurseType.BestowCurseAbilityPenalty, AffectedAbility = nameof(AbilityType.INT), PenaltyAmount = 6 });
        AssertEq((cursed.Stats.LastingAbilityScore(AbilityType.INT), Points(cursed)), (10, 2), "Int 16 under the curse gives the points of Int 10");
        AssertEq((dull.Stats.LastingAbilityScore(AbilityType.INT), Points(dull)), (1, 1), "Int 5 under it counts as 1");
        CurseTracker.LiftAll(cursed, out _);
        CurseTracker.LiftAll(dull, out _);
        AssertEq((Points(cursed), dull.Stats.LastingAbilityScore(AbilityType.INT)), (5, 5), "Lifted, it takes nothing");

        // The race is in the score but not in its base: a half-orc loses 2 (PHB p.18-19).
        CharacterStats halfOrc = NewCharacter("Wizard", 1, pending: 1, intelligence: 14, race: "Half-Orc").Stats;
        AssertEq((halfOrc.BaseINT, halfOrc.LastingAbilityScore(AbilityType.INT)), (14, 12), "A half-orc's own Intelligence holds his race");
        AssertEq(Points(NewCharacter("Wizard", 1, pending: 1, intelligence: 14, race: "Half-Orc")), 3, "And gives 3 points");
        AssertEq(Points(NewCharacter("Fighter", 1, pending: 1, intelligence: 3)), 1, "At least 1 point (PHB p.62)");
        AssertEq(CharacterStats.NO_SCORE, NoIntelligence(), "No Intelligence stays none");
    }

    /// <summary>A level gained while spells run counts what stays: the increase is of the own score, the hit points by the lasting Constitution (PHB p.58; CHR-195).</summary>
    private static void TestUnderRunningSpells()
    {
        CharacterController control = NewCharacter("Fighter", 3, pending: 1), hero = NewCharacter("Fighter", 3, pending: 1);
        CharacterStats s = hero.Stats;
        int own = s.STR, constitution = s.CON;
        StatusEffectManager effects = hero.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(s);
        effects.AddEffect(SpellDatabase.GetSpell(SpellNames.BULLS_STRENGTH).Clone(), "Test", 5);
        effects.AddEffect(SpellDatabase.GetSpell(SpellNames.BEARS_ENDURANCE).Clone(), "Test", 5);
        Assert(s.STR == own + 4 && s.CON == constitution + 4, "Control: bull's strength and bear's endurance are on", $"(Str {s.STR}, Con {s.CON})");
        AssertEq((s.OwnAbilityScore(AbilityType.STR), s.LastingAbilityScore(AbilityType.CON)), (own, constitution), "His own Strength and his lasting Constitution are without them");

        AssertEq(LevelUpUI.AbilityLabel(s, "Strength", AbilityType.STR), "Strength: 15 (+2) → 16 (+3)", "and the window offers it so");

        int estimate = LevelUpRules.Open(hero).Data.HPGained;
        LevelUpSession session = Applied(hero, "Fighter");
        Applied(control, "Fighter");
        AssertEq((s.LastLevelUpHPGain, estimate), (control.Stats.LastLevelUpHPGain, control.Stats.LastLevelUpHPGain), "The level gives the hit points it gives without bear's endurance, and the summary says so");
        LevelUpRules.ApplyAbility(session, AbilityType.STR);
        AssertEq((s.OwnAbilityScore(AbilityType.STR), s.STR), (own + 1, own + 5), "The increase is his own");
        effects.RemoveAllEffects();
        AssertEq((s.STR, s.CON, s.MaxHP), (own + 1, constitution, control.Stats.MaxHP), "When the spells end he is as one who had none");

        CharacterController frail = NewCharacter("Fighter", 3, pending: 1);
        frail.Stats.AbilityScoreDamage.ApplyDamage(AbilityType.CON, 6);
        Applied(frail, "Fighter");
        AssertEq(frail.Stats.LastLevelUpHPGain, control.Stats.LastLevelUpHPGain, "Ability damage, which heals, takes no hit point of the level");
    }

    /// <summary>A druid who gains a level as a wolf: her own scores, her own race (PHB p.13, p.15, p.58; CHR-195).</summary>
    private static void TestInWolfForm()
    {
        CharacterController Druid(string race) => NewCharacter("Druid", 7, pending: 1, str: 10, dex: 11, wis: 16, race: race);
        CharacterController control = Druid("Human"), druid = Druid("Human");
        CharacterStats s = druid.Stats;
        druid.StartNewTurn();
        WildShapeRules.Assume(druid, "wolf_pack_hunter");
        Assert(WildShapeRules.IsWildShaped(s) && s.STR != 10 && s.DEX != 11 && s.Race == null, "Control: she is a wolf", $"(Str {s.STR}, Dex {s.DEX})");
        AssertEq((s.OwnAbilityScore(AbilityType.STR), s.OwnAbilityScore(AbilityType.DEX), s.LastingAbilityScore(AbilityType.CON)), (10, 11, 12), "Her own scores are those of her own body");
        AssertEq(s.OwnRace.RaceName, "Human", "and her race is her own");
        AssertEq(LevelUpUI.AbilityLabel(s, "Dexterity", AbilityType.DEX), "Dexterity: 11 (+0) → 12 (+1)", "The window offers her own Dexterity, not the wolf's");

        LevelUpSession session = Applied(druid, "Druid");
        LevelUpSession other = Applied(control, "Druid");
        AssertEq(LevelUpRules.SkillPoints(session), LevelUpRules.SkillPoints(other), "The level has the human's extra skill point (PHB p.13)");
        AssertEq(s.LastLevelUpHPGain, control.Stats.LastLevelUpHPGain, "and the hit points of her own Constitution");
        int wolf = s.DEX;
        LevelUpRules.ApplyAbility(session, AbilityType.DEX);
        LevelUpRules.ApplyAbility(other, AbilityType.DEX);
        AssertEq((s.DEX, s.OwnAbilityScore(AbilityType.DEX)), (wolf, 12), "The increase is her own: the wolf has the wolf's Dexterity as before");
        WildShapeRules.EndWithoutAction(druid, slain: false);
        AssertEq((s.STR, s.DEX, s.CON, s.MaxHP), (control.Stats.STR, control.Stats.DEX, control.Stats.CON, control.Stats.MaxHP), "Back in her own form she is as one who was no wolf");

        CharacterController elf = Druid("Elf");
        bool before = elf.Stats.HasRacialWeaponProficiency("longsword");
        elf.StartNewTurn();
        WildShapeRules.Assume(elf, "wolf_pack_hunter");
        Assert(before && elf.Stats.HasRacialWeaponProficiency("longsword"), "An elf knows the longsword as a wolf too, so no feat offers it to her (PHB p.15-16)");
    }

    /// <summary>A form lends its bonus feats (PHB p.197): they are not her own, and one she gains meanwhile is hers when the form ends.</summary>
    private static void TestFeatsOfAForm()
    {
        CharacterController druid = NewCharacter("Druid", 5, pending: 2, wis: 16, race: "Human");
        CharacterStats s = druid.Stats;
        druid.StartNewTurn();
        WildShapeRules.Assume(druid, "wolf_pack_hunter");
        Assert(s.HasFeat("Track") && !s.HasOwnFeat("Track"), "As a wolf she has Track, but not as her own", $"({string.Join(", ", s.Feats)})");
        Assert(Offers(s, LevelUpFeatSource.General, "Track"), "so she may choose it");
        Applied(druid, "Druid");
        Assert(!s.HasOwnFeat("Track"), "A druid's level does not give it");
        Applied(druid, "Ranger");
        Assert(s.HasOwnFeat("Track"), "The first ranger level does (PHB p.47)");
        WildShapeRules.EndWithoutAction(druid, slain: false);
        Assert(s.HasFeat("Track") && s.HasOwnFeat("Track"), "and it stays when the form ends");

        CharacterController chooser = NewCharacter("Druid", 5, pending: 1, wis: 16, race: "Human");
        chooser.StartNewTurn();
        WildShapeRules.Assume(chooser, "wolf_pack_hunter");
        Applied(chooser, "Druid");
        LevelUpRules.ApplyFeats(chooser.Stats, new[] { "Track" });
        WildShapeRules.EndWithoutAction(chooser, slain: false);
        Assert(chooser.Stats.HasOwnFeat("Track") && chooser.Stats.GetFeatCount("Track") == 1, "Chosen in the form it stays too, once");
    }

    /// <summary>A level gives no spell back that was cast today (PHB p.179; gameplay loop step 33), to a caster who prepares none either.</summary>
    private static void TestSpentSpells()
    {
        foreach ((string first, string next) in new[] { ("Sorcerer", "Sorcerer"), ("Bard", "Bard"), ("Sorcerer", "Fighter") })
        {
            CharacterController caster = NewCharacter(first, 3, pending: 1, cha: 16);
            SpontaneousCastingData day = GiveSpells(caster, SpellIds(first, 1).Take(2)).SpontaneousData;
            int all = day.SlotsMax[1], cantrips = day.SlotsMax[0];
            Assert(all > 1 && day.SpendSlot(1) && day.SpendSlot(1) && day.SpendSlot(0), $"Control: the {first} casts two of {all} 1st-level spells and a cantrip");
            LevelUpSession session = Applied(caster, next);
            LevelUpRules.EnsureSpellcasting(session);
            LevelUpRules.Finish(session);
            day = caster.Spellcasting.SpontaneousData;
            AssertEq((day.SlotsMax[1] - day.SlotsRemaining[1], day.SlotsMax[0] - day.SlotsRemaining[0]), (2, 1), $"{first} 3 takes a level as {next}: what he cast stays cast");
            Assert(day.SlotsMax[1] >= all && day.SlotsMax[0] >= cantrips, "and his spells a day are those of his level", $"({day.SlotsMax[1]} after {all})");
            caster.Spellcasting.RestoreAllSlots();
            AssertEq((day.SlotsRemaining[1], day.SlotsRemaining[0]), (day.SlotsMax[1], day.SlotsMax[0]), "until he has rested");
        }
    }

    private static int NoIntelligence()
    {
        CharacterStats s = NewCharacter("Fighter", 1).Stats;
        s.ApplyMindlessTrait(true);
        return s.LastingAbilityScore(AbilityType.INT);
    }

    // ========== A NEW WIZARD, A NEW CLERIC ==========

    private static void TestWizardChoices()
    {
        LevelUpSession fresh = Applied(NewCharacter("Fighter", 1, pending: 1, intelligence: 14), "Wizard");
        Assert(LevelUpRules.NeedsWizardChoices(fresh), "The first wizard level asks for a school and a familiar");
        Assert(!LevelUpRules.NeedsWizardChoices(Applied(NewCharacter("Wizard", 1, pending: 1), "Wizard")), "The second does not");
        Assert(!LevelUpRules.NeedsWizardChoices(Applied(NewCharacter("Wizard", 1, pending: 1), "Fighter")), "Nor another class's level of a 1st-level wizard");

        LevelUpRules.ApplySpecialization(fresh, null);
        Assert(fresh.Stats.WizardSpecialization.IsGeneralist, "No school: a generalist");
        LevelUpRules.ApplySpecialization(fresh, new WizardSpecialization { isSpecialist = true, specializationSchool = "evocation", prohibitedSchools = new List<string> { "Enchantment", "enchantment", "Necromancy" } });
        AssertEq((fresh.Stats.WizardSpecialization.specializationSchool, fresh.Stats.WizardSpecialization.prohibitedSchools.Count), ("Evocation", 2), "A specialist's schools are written in one way");
        LevelUpRules.ApplyFamiliar(fresh, null);
        Assert(fresh.Stats.WizardFamiliar != null && fresh.Stats.WizardFamiliar.HitPointBonus == 0, "No familiar is no bonus");
    }

    private static void TestDomains()
    {
        CharacterController fighter = NewCharacter("Fighter", 1, pending: 1, wis: 14);
        fighter.Stats.DeityId = "pelor";
        LevelUpSession session = Applied(fighter, "Cleric");
        AssertList(LevelUpRules.DomainChoices(fighter.Stats).OrderBy(d => d), "Good, Healing, Strength, Sun", "The domains of Pelor (PHB p.32)");
        Assert(LevelUpRules.NeedsDomains(session), "A new cleric chooses domains");
        SpellcastingComponent sc = LevelUpRules.EnsureSpellcasting(session);
        int slots = sc.GetSpellSlotsPerDay(1);
        LevelUpRules.ApplyDomains(session, new[] { "Healing", "Sun" });
        AssertList(fighter.Stats.ChosenDomains, "Healing, Sun", "They are his");
        Assert(sc.GetSpellSlotsPerDay(1) > slots, "And his domain slot is there at once", $"{slots} before, {sc.GetSpellSlotsPerDay(1)} now");
        Assert(!LevelUpRules.NeedsDomains(session), "He is not asked again");
        Assert(LevelUpRules.SpellOffer(session).Count == 0, "A cleric chooses no spells: he knows his list");

        CharacterStats godless = NewCharacter("Cleric", 1).Stats;
        godless.DeityId = null;
        List<string> all = LevelUpRules.DomainChoices(godless);
        Assert(all.Count > 4 && all.SequenceEqual(all.OrderBy(d => d)) && all.Distinct().Count() == all.Count, "Without a deity every domain, by name");
        Assert(!LevelUpRules.NeedsDomains(Applied(NewCharacter("Cleric", 1, pending: 1), "Fighter")), "A fighter's level asks for no domains");
    }

    // ========== SPELLS ==========

    private static void TestSpellcasting()
    {
        CharacterController fighter = NewCharacter("Fighter", 1, pending: 2, intelligence: 14);
        LevelUpSession session = Applied(fighter, "Fighter");
        Assert(!LevelUpRules.NeedsSpellStep(session) && LevelUpRules.EnsureSpellcasting(session) == null && fighter.Spellcasting == null, "A fighter's level makes no spellcaster");

        session = Applied(fighter, "Wizard");
        Assert(LevelUpRules.NeedsSpellStep(session), "A wizard's level goes to the spells");
        SpellcastingComponent sc = LevelUpRules.EnsureSpellcasting(session);
        Assert(sc != null && sc.GetSpellSlotsPerDay(1) > 0, "The first caster level brings the slots");
        AssertEq(sc.GetKnownSpellsForClass("Wizard").Count, SpellIds("Wizard", 0).Count, "And a book with every cantrip, no more (PHB p.57)");

        List<string> learned = SpellIds("Wizard", 1).Take(3).ToList();
        LevelUpRules.ApplySpells(session, learned);
        Assert(learned.All(id => sc.GetKnownSpellsForClass("Wizard").Any(s => s.SpellId == id)), "The spells picked are in the book");
        int book = sc.GetKnownSpellsForClass("Wizard").Count;

        fighter.Stats.PendingLevelUps = 1;
        fighter.Stats.EnsureMulticlassDataInitialized();
        session = Applied(fighter, "Wizard");
        AssertEq(LevelUpRules.EnsureSpellcasting(session), sc, "The next level keeps the component");
        AssertEq(sc.GetKnownSpellsForClass("Wizard").Count, book, "And the book");
        LevelUpRules.ApplySpells(session, null);
        LevelUpRules.ApplySpells(session, new List<string>());
        AssertEq(sc.GetKnownSpellsForClass("Wizard").Count, book, "Nothing picked, nothing learned");

        Assert(!LevelUpRules.NeedsSpellStep(Applied(NewCharacter("Paladin", 3, pending: 1), "Paladin")), "A paladin chooses no spells");
    }

    private static void TestWizardSpellOffer()
    {
        AssertEq((LevelUpRules.FirstSpellbookCount(3), LevelUpRules.FirstSpellbookCount(-3)), (6, 1), "Three spells and the Intelligence modifier, at least one (PHB p.57)");

        LevelUpSession fresh = Applied(NewCharacter("Fighter", 1, pending: 1, intelligence: 14), "Wizard");
        AssertEq(LevelUpRules.SpellOffer(fresh).Count, 0, "Without spellcasting there is no offer");
        LevelUpRules.EnsureSpellcasting(fresh);
        LevelUpSpellOffer offer = LevelUpRules.SpellOffer(fresh);
        Assert(offer.FirstSpellbook && offer.Count == 5 && offer.Spells.Count > 5 && offer.Spells.All(s => offer.LevelOf(s) == 1), "A new wizard with Int 14 picks five 1st-level spells",
            $"first {offer.FirstSpellbook}, {offer.Count} of {offer.Spells.Count}");

        // By the lasting Intelligence, as the skill points: the spells stay in the book (PHB p.57).
        fresh.Stats.WondrousEnhancementINT = 4;
        AssertEq((fresh.Stats.EffectiveINTScore, LevelUpRules.WizardSpellCount(fresh.Stats)), (18, 5), "A headband adds no spell to the first book");
        fresh.Stats.WondrousEnhancementINT = 0;
        fresh.Stats.AbilityScoreDamage.ApplyDamage(AbilityType.INT, 4);
        AssertEq((fresh.Stats.EffectiveINTScore, LevelUpRules.WizardSpellCount(fresh.Stats)), (10, 5), "And ability damage takes none");
        fresh.Stats.AbilityScoreDamage.ApplyDrain(AbilityType.INT, 2);
        AssertEq(LevelUpRules.WizardSpellCount(fresh.Stats), 4, "Drain does");
        fresh.Stats.AbilityScoreDamage.HealDamage(AbilityType.INT, 4);
        fresh.Stats.AbilityScoreDamage.RemoveDrain(AbilityType.INT, 2);

        LevelUpRules.ApplySpecialization(fresh, new WizardSpecialization { isSpecialist = true, specializationSchool = "Evocation", prohibitedSchools = new List<string> { "Enchantment", "Conjuration" } });
        LevelUpSpellOffer special = LevelUpRules.SpellOffer(fresh);
        Assert(special.Spells.Count < offer.Spells.Count && special.Spells.All(s => !LevelUpRules.IsProhibited(fresh.Stats.WizardSpecialization, s)), "A specialist is offered nothing of the schools he gave up (PHB p.57)");
        Assert(!LevelUpRules.IsProhibited(null, offer.Spells[0]) && !LevelUpRules.IsProhibited(fresh.Stats.WizardSpecialization, null), "No specialization, no spell: nothing is prohibited");

        List<string> first = SpellIds("Wizard", 1);
        CharacterController wizard = NewCharacter("Wizard", 2, pending: 1, intelligence: 16);
        GiveSpells(wizard, SpellIds("Wizard", 0).Concat(first.Take(6)));
        LevelUpSession third = Applied(wizard, "Wizard");
        LevelUpRules.EnsureSpellcasting(third);
        offer = LevelUpRules.SpellOffer(third);
        AssertEq((offer.Count, string.Join(",", offer.SpellLevels), offer.PicksByLevel.Count, offer.FirstSpellbook), (2, "0,1,2", 0, false), "Wizard 3: two spells of any level he can cast (PHB p.57)");
        SpellData known = offer.Spells.First(s => s.SpellId == first[0]), open = offer.Spells.First(s => s.SpellId == first[6]);
        List<string> second = SpellIds("Wizard", 2);
        Assert(offer.IsKnown(known) && !offer.CanPick(known, new string[0]), "A spell of the book is listed and cannot be picked");
        Assert(offer.CanPick(open, new string[0]) && offer.CanPick(open, new[] { second[0] }) && !offer.CanPick(open, new[] { open.SpellId }) && !offer.CanPick(open, new[] { second[0], second[1] }),
            "Another can, once, while a pick is left");

        CharacterController dull = NewCharacter("Wizard", 2, intelligence: 10);
        GiveSpells(dull, SpellIds("Wizard", 0));
        AssertEq(LevelUpRules.SpellOffer(dull, "Wizard").Count, 0, "Int 10: every cantrip is known, so nothing is asked");
    }

    private static void TestSpellsKnownOffer()
    {
        // Sorcerer 3 to 4 (PHB p.54, Table 3-17: 5/3 to 6/3/1).
        List<string> cantrips = SpellIds("Sorcerer", 0), first = SpellIds("Sorcerer", 1).Except(cantrips).ToList(), second = SpellIds("Sorcerer", 2);
        CharacterController sorcerer = NewCharacter("Sorcerer", 3, pending: 1, cha: 16);
        SpellcastingComponent sc = GiveSpells(sorcerer, cantrips.Take(5).Concat(first.Take(3)));
        LevelUpSession session = Applied(sorcerer, "Sorcerer");
        LevelUpRules.EnsureSpellcasting(session);
        LevelUpSpellOffer offer = LevelUpRules.SpellOffer(session);
        AssertList(offer.PicksByLevel.Select(p => $"{p.Value} of {p.Key}"), "1 of 0, 1 of 2", "Sorcerer 4 learns one 0-level and one 2nd-level spell");
        AssertEq((offer.Count, offer.Known.Count, string.Join(",", offer.SpellLevels)), (2, 8, "0,2"), "Two picks, eight spells known, no 1st-level spell in the list");
        SpellData two = SpellDatabase.GetSpell(second[1]), zero = SpellDatabase.GetSpell(cantrips[5]);
        Assert(offer.CanPick(two, new string[0]) && !offer.CanPick(two, new[] { second[0] }) && offer.CanPick(zero, new[] { second[0] }), "Each place takes a spell of its own level (SPL-531)");

        LevelUpRules.ApplySpells(session, new[] { zero.SpellId, two.SpellId });
        Assert(sc.SpontaneousData.IsSpellKnown(two.SpellId, 2) && sc.SpontaneousData.IsSpellKnown(zero.SpellId, 0), "Both are known");
        AssertEq(LevelUpRules.SpellOffer(session).Count, 0, "And nothing is left to learn");
        LevelUpRules.ApplySpells(session, new[] { second[0] });
        Assert(!sc.SpontaneousData.IsSpellKnown(second[0], 2), "One more than the table gives is not learned (PHB p.54)");

        // A 20th-level sorcerer has more places than the game has spells of the highest levels: he is asked for those that are
        // left when what he knows is taken out, so the window can be confirmed.
        CharacterController old = NewCharacter("Sorcerer", 20, cha: 30);
        List<string> eighth = SpellIds("Sorcerer", 8);
        sc = GiveSpells(old, eighth.Take(1));
        offer = LevelUpRules.SpellOffer(old, "Sorcerer");
        offer.PicksByLevel.TryGetValue(8, out int picks);
        Assert(sc.SpontaneousData.GetAvailableSlots(8) >= eighth.Count && picks == eighth.Count - 1, "No more picks than the list has new spells",
            $"{sc.SpontaneousData.GetAvailableSlots(8)} open places, {eighth.Count} spells, {picks} picks");
        AssertEq(offer.Count, offer.PicksByLevel.Values.Sum(), "The picks in all are those of the levels");
    }

    /// <summary>The last step is seen where the class that advances casts nothing: his Intelligence rises after its level came.</summary>
    private static void TestFinishAfterAbility()
    {
        CharacterController wizard = NewCharacter("Wizard", 3, pending: 1, intelligence: 11);
        SpellcastingComponent sc = GiveSpells(wizard, SpellIds("Wizard", 0));
        LevelUpSession session = Applied(wizard, "Fighter");
        int before = sc.GetSpellSlotsPerDay(1);
        LevelUpRules.ApplyAbility(session, AbilityType.INT);
        LevelUpRules.Finish(session);
        AssertEq(sc.GetSpellSlotsPerDay(1), before + 1, "Int 12 at 4th level brings the bonus spell when the level is finished (PHB p.8)");
    }
}
}
