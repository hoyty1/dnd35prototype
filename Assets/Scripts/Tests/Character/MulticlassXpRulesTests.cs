using System.Collections.Generic;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// The XP penalty of an uneven multiclass character (PHB p.60, CHR-058): the rule itself, a character's own classes, and what an
/// award then gives.
/// </summary>
public static class MulticlassXpRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== MULTICLASS XP RULES TESTS ======");

        RaceDatabase.Init();
        ClassRegistry.Init();

        TestPenalty();
        TestReduceAndLabel();
        TestCharacter();
        TestNoClasses();
        TestAward();

        Debug.Log($"====== Multiclass XP Results: {_passed} passed, {_failed} failed ======");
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

    private static List<ClassLevelEntry> Levels(params (string name, int level)[] classes)
    {
        var list = new List<ClassLevelEntry>();
        foreach ((string name, int level) in classes)
            list.Add(new ClassLevelEntry(name, level));
        return list;
    }

    private static void TestPenalty()
    {
        void Case(int want, string favored, string what, params (string, int)[] classes)
        {
            int got = MulticlassXpRules.PenaltyPercent(Levels(classes), favored);
            Assert(got == want, $"{what}: {want}%", $"got {got}%");
        }

        Case(0, "Bard", "One class", ("Fighter", 5));
        Case(20, "Bard", "Gnome fighter 5 / wizard 1", ("Fighter", 5), ("Wizard", 1));
        Case(20, "Bard", "Two levels apart are too many", ("Fighter", 3), ("Wizard", 1));
        Case(0, "Bard", "One level apart, the book's wizard 4 / rogue 3", ("Wizard", 4), ("Rogue", 3));
        Case(20, "Bard", "The same at wizard 5 / rogue 3", ("Wizard", 5), ("Rogue", 3));
        Case(0, "Bard", "And even again at wizard 5 / rogue 4", ("Wizard", 5), ("Rogue", 4));
        Case(0, "Bard", "Three classes within one level", ("Fighter", 2), ("Wizard", 2), ("Rogue", 3));
        Case(40, "Bard", "Three classes, two far behind", ("Rogue", 9), ("Fighter", 1), ("Cleric", 2));
        Case(20, "Bard", "Three classes, one far behind", ("Rogue", 5), ("Fighter", 4), ("Cleric", 1));

        // The favored class is not there for the comparison, whether it is the lowest, the middle or the highest.
        Case(0, "Bard", "The book's gnome rogue 9 / bard 2", ("Rogue", 9), ("Bard", 2));
        Case(20, "Bard", "With a level as fighter", ("Rogue", 9), ("Bard", 2), ("Fighter", 1));
        Case(40, "Bard", "And one as cleric", ("Rogue", 9), ("Bard", 2), ("Fighter", 1), ("Cleric", 1));
        Case(0, "Fighter", "Dwarf fighter 1 / cleric 5", ("Fighter", 1), ("Cleric", 5));
        Case(0, "Fighter", "The book's dwarf fighter 7 / cleric 2 / rogue 1", ("Fighter", 7), ("Cleric", 2), ("Rogue", 1));
        Case(20, "Fighter", "Dwarf fighter 7 / cleric 3 / rogue 1: the cleric counts as his highest", ("Fighter", 7), ("Cleric", 3), ("Rogue", 1));
        Case(0, "fighter", "The favored class by another spelling", ("Fighter", 1), ("Cleric", 5));

        // Human, half-elf: the highest class is the favored one.
        Case(0, "Any", "Human fighter 5 / wizard 1", ("Fighter", 5), ("Wizard", 1));
        Case(20, "Any", "Human fighter 5 / wizard 3 / rogue 1", ("Fighter", 5), ("Wizard", 3), ("Rogue", 1));
        Case(0, "Any", "Human fighter 5 / wizard 2 / rogue 1", ("Rogue", 1), ("Wizard", 2), ("Fighter", 5));
        Case(20, "Any", "Two classes tied for highest: the other one still counts", ("Fighter", 5), ("Wizard", 5), ("Rogue", 1));
        Case(20, "Any", "The same in another order", ("Rogue", 1), ("Wizard", 5), ("Fighter", 5));
        Case(40, "Any", "Human with four classes", ("Fighter", 5), ("Wizard", 4), ("Rogue", 1), ("Cleric", 2));

        Case(20, "", "Without a favored class every class counts", ("Fighter", 5), ("Wizard", 1));
        Case(20, null, "The same for null", ("Fighter", 5), ("Wizard", 1));
        Case(20, "Bard", "An NPC class counts like any other", ("Expert", 4), ("Fighter", 1));
        Case(100, "Bard", "Never more than everything", ("Fighter", 5), ("Wizard", 1), ("Rogue", 1), ("Cleric", 1), ("Druid", 1), ("Monk", 1), ("Ranger", 1));
        Assert(MulticlassXpRules.PenaltyPercent(null, "Any") == 0 && MulticlassXpRules.PenaltyPercent(Levels(), null) == 0, "No classes: nothing");
    }

    private static void TestReduceAndLabel()
    {
        Assert(MulticlassXpRules.Reduce(1200, 20) == 960, "1,200 XP less 20% are 960, the book's example", $"got {MulticlassXpRules.Reduce(1200, 20)}");
        Assert(MulticlassXpRules.Reduce(1200, 40) == 720, "Less 40%: 720", $"got {MulticlassXpRules.Reduce(1200, 40)}");
        Assert(MulticlassXpRules.Reduce(333, 20) == 266, "333 less 20% rounds down to 266", $"got {MulticlassXpRules.Reduce(333, 20)}");
        Assert(MulticlassXpRules.Reduce(333, 0) == 333 && MulticlassXpRules.Reduce(333, 100) == 0 && MulticlassXpRules.Reduce(-5, 20) == 0, "None, all, and a negative award");
        Assert(MulticlassXpRules.Reduce(100000000, 20) == 80000000, "No overflow", $"got {MulticlassXpRules.Reduce(100000000, 20)}");
        Assert(MulticlassXpRules.Label(40) == "-40% XP penalty" && MulticlassXpRules.Label(0) == "No XP penalty", "The words show the number", MulticlassXpRules.Label(40));
    }

    /// <summary>The penalty comes with the level that opens the gap, and goes with the one that closes it.</summary>
    private static void TestCharacter()
    {
        CharacterStats gnome = Build("Gnome", 2);
        Assert(gnome.FavoredClass == "Bard" && gnome.XpPenaltyPercent == 0 && !gnome.HasXPPenalty, "Gnome fighter 2: nothing", $"favored {gnome.FavoredClass}, {gnome.XpPenaltyPercent}%");
        void Step(string className, int want, string what)
        {
            gnome.PendingLevelUps++;
            gnome.ApplyPendingLevelUp(className);
            Assert(gnome.XpPenaltyPercent == want && gnome.HasXPPenalty == want > 0, $"{what} ({gnome.ClassSummary}): {want}%", $"got {gnome.XpPenaltyPercent}%");
        }
        Step("Wizard", 0, "A new class one level behind");
        Step("Fighter", 20, "The fighter pulls away");
        Step("Bard", 20, "The favored class changes nothing");
        Step("Rogue", 40, "A third class far behind");
        Step("Wizard", 20, "The wizard catches up");
        Step("Rogue", 0, "Even again");

        CharacterStats human = Build("Human", 5), dwarf = Build("Dwarf", 5);
        human.ClassLevels.Add(new ClassLevelEntry("Wizard", 1));
        dwarf.ClassLevels.Add(new ClassLevelEntry("Wizard", 1));
        Assert(human.XpPenaltyPercent == 0 && dwarf.XpPenaltyPercent == 0, "Human and dwarf fighter 5 / wizard 1: nothing", $"got {human.XpPenaltyPercent}%, {dwarf.XpPenaltyPercent}%");
    }

    /// <summary>Racial Hit Dice and a creature's own caster level are no classes (MM p.309).</summary>
    private static void TestNoClasses()
    {
        CharacterStats monster = Build("Gnome", 5);
        monster.ClassLevels.Add(new ClassLevelEntry("Wizard", 1));
        Assert(monster.XpPenaltyPercent == 20, "Fighter 5 / wizard 1 to compare with: 20%", $"got {monster.XpPenaltyPercent}%");
        monster.RacialHitDiceStandInClass = "Fighter";
        Assert(monster.XpPenaltyPercent == 0, "The fighter levels stand for racial Hit Dice: nothing", $"got {monster.XpPenaltyPercent}%");
        monster.RacialHitDiceStandInClass = null;
        monster.InnateSpellcastingClass = "Wizard";
        Assert(monster.XpPenaltyPercent == 0, "The wizard levels are an innate caster level: nothing", $"got {monster.XpPenaltyPercent}%");
    }

    private static void TestAward()
    {
        CharacterStats gnome = Build("Gnome", 5);
        gnome.ClassLevels.Add(new ClassLevelEntry("Wizard", 1));
        gnome.EnsureMulticlassDataInitialized();
        gnome.ExperiencePoints = ExperienceCalculator.GetXPForLevel(6);
        gnome.AddExperience(1200);
        Assert(gnome.ExperiencePoints == ExperienceCalculator.GetXPForLevel(6) + 960, "An award of 1,200 adds 960", $"got {gnome.ExperiencePoints}");
        gnome.ClassLevels.Add(new ClassLevelEntry("Rogue", 1));
        gnome.EnsureMulticlassDataInitialized();
        int before = gnome.ExperiencePoints = ExperienceCalculator.GetXPForLevel(7);
        gnome.AddExperience(1200);
        Assert(gnome.ExperiencePoints == before + 720, "With a third class 720", $"got {gnome.ExperiencePoints - before}");

        // The result of a fight, and the XP window's line: the penalty first, then what one award may give.
        var go = new GameObject("MulticlassXpTest_Calc");
        var hero = new GameObject("MulticlassXpTest_Hero");
        var foe = new GameObject("MulticlassXpTest_Foe");
        try
        {
            var calc = go.AddComponent<ExperienceCalculator>();
            CharacterController c = hero.AddComponent<CharacterController>(), enemy = foe.AddComponent<CharacterController>();
            c.Stats = Build("Gnome", 3);
            c.Stats.ClassLevels.Add(new ClassLevelEntry("Wizard", 1));
            c.Stats.EnsureMulticlassDataInitialized();
            c.Stats.ExperiencePoints = 6000;
            enemy.Stats = Build("Human", 1);
            var party = new List<CharacterController> { c };
            var enemies = new List<CharacterController> { enemy };

            enemy.Stats.ChallengeRating = "4";
            ExperienceCalculator.CombatXPResult r = calc.CalculateXPForCombat(party, enemies);
            Assert(r.CharacterXPAward[c] == 1200 && r.CharacterXPGained[c] == 960 && r.CharacterXPLost[c] == 0 && c.Stats.ExperiencePoints == 6960,
                "A fight worth 1,200: 960 gained, none lost to the limit", $"got {r.CharacterXPAward[c]}, {r.CharacterXPGained[c]}, {r.CharacterXPLost[c]}, total {c.Stats.ExperiencePoints}");
            string line = CombatEndXPUI.AwardLine(r, c);
            Assert(line.Contains("= 1200 XP, multiclass XP penalty: +960 XP") && !line.Contains("lost"), "The XP window names the penalty", line);

            enemy.Stats.ChallengeRating = "11";
            r = calc.CalculateXPForCombat(party, enemies);
            line = CombatEndXPUI.AwardLine(r, c);
            Assert(r.CharacterXPAward[c] == 12800 && c.Stats.Level == 5 && c.Stats.ExperiencePoints == 14999 && r.CharacterXPGained[c] == 8039 && r.CharacterXPLost[c] == 10240 - 8039
                   && line.Contains("multiclass XP penalty: +8039 XP (2201 XP lost"),
                "A fight worth 12,800: the penalty leaves 10,240, the limit of one level 8,039", $"got {r.CharacterXPGained[c]}, {r.CharacterXPLost[c]}, total {c.Stats.ExperiencePoints}; {line}");
        }
        finally
        {
            Tests.Utilities.TestHelpers.Cleanup(hero, foe, go);
        }
    }

    private static CharacterStats Build(string race, int level)
        => new CharacterStats("MulticlassXp", level, "Fighter", 14, 12, 12, 10, 14, 10, level, 0, 0, 8, 1, 0, 6, 1, 10 + level * 4, race);
}
}
