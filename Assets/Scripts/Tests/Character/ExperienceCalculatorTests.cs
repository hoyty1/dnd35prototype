using System.Collections.Generic;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// Runtime smoke tests for combat XP award math (DMG p.36-39, Table 2-6; CHR-004).
/// </summary>
public static class ExperienceCalculatorTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== EXPERIENCE CALCULATOR TESTS ======");

        TestLevelThresholdFormula();
        TestAwardTableLookup();
        TestAwardTableEdges();
        TestEqualLevelParty();
        TestDmgMixedLevelExample();
        TestOneLevelPerAward();
        TestAwardWithALevelPending();
        TestAwardResultAndWindowLine();
        TestCreatedCharactersXp();

        Debug.Log($"====== Experience Calculator Results: {_passed} passed, {_failed} failed ======");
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

    private static void TestLevelThresholdFormula()
    {
        Assert(ExperienceCalculator.GetXPForLevel(1) == 0, "Level 1 threshold", "expected 0");
        Assert(ExperienceCalculator.GetXPForLevel(2) == 1000, "Level 2 threshold", "expected 1000");
        Assert(ExperienceCalculator.GetXPForLevel(3) == 3000, "Level 3 threshold", "expected 3000");
        Assert(ExperienceCalculator.GetXPForLevel(4) == 6000, "Level 4 threshold", "expected 6000");
        Assert(ExperienceCalculator.GetXPForLevel(5) == 10000, "Level 5 threshold", "expected 10000");
    }

    private static void AssertAward(int level, float cr, float expected, string note = "")
    {
        float got = ExperienceCalculator.GetBaseXPAward(level, cr);
        Assert(Mathf.Abs(got - expected) < 0.01f, $"Table 2-6: level {level}, CR {ChallengeRatingUtils.Format(cr)} = {expected} {note}".TrimEnd(), $"got {got}");
    }

    // DMG Table 2-6 (p.38): the award scales with the character's level (CHR-004).
    private static void TestAwardTableLookup()
    {
        AssertAward(1, 1f, 300f, "(levels 1-3 share a row)");
        AssertAward(3, 3f, 900f);
        AssertAward(1, 3f, 900f);
        AssertAward(4, 4f, 1200f);
        AssertAward(5, 5f, 1500f, "(300 x level for CR = level)");
        AssertAward(8, 8f, 2400f);
        AssertAward(7, 1f, 263f);
        AssertAward(6, 2f, 450f);
        AssertAward(1, 10f, 10800f);
        AssertAward(13, 20f, 46800f);
    }

    private static void TestAwardTableEdges()
    {
        // DMG p.37: below CR 1, the CR 1 award times the fraction.
        AssertAward(1, 0.5f, 150f, "(CR 1/2: half the CR 1 award)");
        AssertAward(8, 0.25f, 50f, "(CR 1/4)");
        // DMG p.38 note: above CR 20, double the award for a CR two lower.
        AssertAward(14, 21f, 50400f, "(double CR 19)");
        AssertAward(20, 22f, 12000f, "(double CR 20)");
        // Blank cells (DMG p.38-40; delegated RAW reading 2026-10-14, CHR-004): "*" gives 0, with no row-minimum floor,
        // and "**" caps each monster at the award for a CR 7 above the row's level. The DMG p.39 minimum and maximum
        // fill only blank cells, one monster at a time; an encounter's printed cells are summed with no clamp.
        AssertAward(9, 1f, 0f, "(* cell)");
        AssertAward(9, 0.5f, 0f, "(* cell, fraction)");
        AssertAward(1, 11f, 10800f, "(** cell capped at CR 10)");
        AssertAward(4, 14f, 12800f, "(** cell capped at CR 11)");
        AssertAward(14, 22f, 50400f, "(** cell capped at CR 21, the doubling note past CR 20)");
        AssertAward(10, 2f, 0f, "(* cell: a CR 2 monster gives a 10th-level character nothing, DMG p.39)");
        // The shared 1st-3rd row reads as 3rd level: its printed CR 9 and 10 cells apply to a 1st-level character.
        AssertAward(1, 9f, 7200f, "(printed CR 9 cell of the 1st-3rd row)");
        AssertAward(1, 10f, 10800f, "(printed CR 10 cell of the 1st-3rd row)");
        // No clamp on the encounter: two CR 12 monsters give a 4th-level character 2 x 12,800 base XP.
        float twoCr12 = ExperienceCalculator.GetBaseXPAward(4, 12f) * 2f;
        Assert(Mathf.Approximately(twoCr12, 25600f), "4th level vs two CR 12 monsters: 25,600 base XP, no encounter clamp (DMG p.37)", $"got {twoCr12}");
    }

    // Three 4th-level characters defeat a CR 4 monster: 1,200 / 3 = 400 each (the old CR - APL table gave 100).
    private static void TestEqualLevelParty()
    {
        var go = new GameObject("XPTestCalc");
        var calc = go.AddComponent<ExperienceCalculator>();

        var party = new List<CharacterController>
        {
            BuildCharacter("A", 4),
            BuildCharacter("B", 4),
            BuildCharacter("C", 4)
        };

        var enemy = BuildCharacter("CR4 Enemy", 1, challengeRating: "4");
        var result = calc.CalculateXPForCombat(party, new List<CharacterController> { enemy });

        int a = result.CharacterXPAward.TryGetValue(party[0], out int v) ? v : -1;
        Assert(a == 400, "CR 4 vs three 4th-level PCs gives 400 XP each (1,200 / 3)", $"expected 400, got {a}");
        Assert(result.CharacterXPGained.TryGetValue(party[0], out int g) && g == 400, "The single-class PC gains its full share", $"got {g}");
        Assert(party[0].Stats.ExperiencePoints == ExperienceCalculator.GetXPForLevel(4) + 400, "AddExperience applied the share", $"XP {party[0].Stats.ExperiencePoints}");

        CleanupCharacter(enemy);
        for (int i = 0; i < party.Count; i++)
            CleanupCharacter(party[i]);

        Object.DestroyImmediate(go);
    }

    // The DMG p.37 example: levels 3, 4, 4, 4, 5 defeat two CR 2 monsters and a CR 3 monster.
    private static void TestDmgMixedLevelExample()
    {
        var party = new List<CharacterController>
        {
            BuildCharacter("L3", 3),
            BuildCharacter("L4a", 4),
            BuildCharacter("L4b", 4),
            BuildCharacter("L4c", 4),
            BuildCharacter("L5", 5)
        };
        var enemies = new List<CharacterController>
        {
            BuildCharacter("CR2a", 1, challengeRating: "2"),
            BuildCharacter("CR2b", 1, challengeRating: "2"),
            BuildCharacter("CR3", 1, challengeRating: "3")
        };

        ExperienceCalculator.CombatXPResult result = ExperienceCalculator.PreviewXPForCombat(party, enemies);
        int[] expected = { 420, 400, 400, 400, 350 };
        for (int i = 0; i < party.Count; i++)
        {
            int got = result.CharacterXPAward.TryGetValue(party[i], out int v) ? v : -1;
            Assert(got == expected[i], $"DMG p.37 example: {party[i].Stats.CharacterName} earns {expected[i]} XP", $"got {got}");
        }
        Assert(result.CharacterBaseXP.TryGetValue(party[0], out int b) && b == 2100, "DMG p.37 example: the 3rd-level base total is 2,100", $"got {b}");
        Assert(result.PartySize == 5 && result.CharacterXPGained.Count == 0, "A preview divides by 5 and awards nothing", $"party {result.PartySize}, gained {result.CharacterXPGained.Count}");

        for (int i = 0; i < party.Count; i++)
            CleanupCharacter(party[i]);
        for (int i = 0; i < enemies.Count; i++)
            CleanupCharacter(enemies[i]);
    }

    // PHB p.58: one award, one level at most; it stops 1 XP short of the level after (CHR-080).
    private static void TestOneLevelPerAward()
    {
        void Case(int level, int xp, int award, int wantLevel, int wantXp, string what)
        {
            CharacterController c = BuildCharacter("Award", level);
            c.Stats.ExperiencePoints = xp;
            bool up = c.Stats.AddExperience(award);
            Assert(c.Stats.Level == wantLevel && c.Stats.ExperiencePoints == wantXp && c.Stats.PendingLevelUps == wantLevel - level && up == wantLevel > level,
                $"Level {level}, {xp} XP, award {award}: {what}",
                $"got level {c.Stats.Level}, {c.Stats.ExperiencePoints} XP, {c.Stats.PendingLevelUps} pending, returned {up}");
            CleanupCharacter(c);
        }

        Case(1, 0, 5000, 2, 2999, "2nd level with 2,999");
        Case(1, 999, 3000, 2, 2999, "2nd level with 2,999");
        Case(1, 0, 2999, 2, 2999, "exactly 1 XP short of 3rd, nothing lost");
        Case(1, 0, 3000, 2, 2999, "1 XP lost");
        Case(1, 0, 999, 1, 999, "no level");
        Case(3, 5000, 6000, 4, 9999, "4th level with 9,999, the book's example");
        Case(3, 0, 300, 3, 3300, "a total below the level's floor is lifted first");
        Case(3, 0, 50000, 4, 9999, "lifted first, then capped");

        // The next award goes on from there: nothing is held back for it.
        CharacterController hero = BuildCharacter("Twice", 1);
        hero.Stats.AddExperience(5000);
        hero.Stats.ApplyPendingLevelUp("Fighter");
        bool again = hero.Stats.AddExperience(1);
        Assert(again && hero.Stats.Level == 3 && hero.Stats.ExperiencePoints == 3000 && hero.Stats.PendingLevelUps == 1,
            "1 XP more is 3rd level with 3,000", $"got level {hero.Stats.Level}, {hero.Stats.ExperiencePoints} XP, {hero.Stats.PendingLevelUps} pending");
        CleanupCharacter(hero);
    }

    // No path in play leaves a level waiting when the next award comes; the cap would count it as reached.
    private static void TestAwardWithALevelPending()
    {
        CharacterController c = BuildCharacter("Waiting", 1);
        c.Stats.AddExperience(5000);
        c.Stats.AddExperience(50000);
        Assert(c.Stats.Level == 3 && c.Stats.PendingLevelUps == 2 && c.Stats.ExperiencePoints == 5999,
            "A second award with a level still waiting gives one more: 3rd, 2 pending, 5,999 XP",
            $"got level {c.Stats.Level}, {c.Stats.PendingLevelUps} pending, {c.Stats.ExperiencePoints} XP");
        c.Stats.ApplyPendingLevelUp("Fighter");
        c.Stats.ApplyPendingLevelUp("Fighter");
        Assert(c.Stats.Level == 3 && c.Stats.PendingLevelUps == 0 && c.Stats.GetClassLevel("Fighter") == 3, "Both levels are then taken",
            $"got level {c.Stats.Level}, {c.Stats.PendingLevelUps} pending");
        CleanupCharacter(c);
    }

    // The result and the XP window's line name what was really added, and what was lost.
    private static void TestAwardResultAndWindowLine()
    {
        var go = new GameObject("XPTestCalcCap");
        var calc = go.AddComponent<ExperienceCalculator>();
        CharacterController low = BuildCharacter("Low", 1), high = BuildCharacter("High", 4);
        CharacterController enemy = BuildCharacter("CR10 Enemy", 1, challengeRating: "10");
        low.Stats.ExperiencePoints = 500;

        ExperienceCalculator.CombatXPResult r = calc.CalculateXPForCombat(new List<CharacterController> { low, high }, new List<CharacterController> { enemy });
        int share = r.CharacterXPAward[low], highShare = r.CharacterXPAward[high];
        Assert(share == 5400 && r.CharacterXPGained[low] == 2499 && r.CharacterXPLost[low] == 2901 && r.CharacterLeveledUp[low] && low.Stats.ExperiencePoints == 2999,
            "A share of 5,400 XP at 1st level: 2,499 gained, 2,901 lost", $"got share {share}, gained {r.CharacterXPGained[low]}, lost {r.CharacterXPLost[low]}, total {low.Stats.ExperiencePoints}");
        Assert(r.CharacterXPGained[high] == highShare && r.CharacterXPLost[high] == 0,
            "The 4th-level character keeps the whole share", $"got share {highShare}, gained {r.CharacterXPGained[high]}, lost {r.CharacterXPLost[high]}");

        string line = CombatEndXPUI.AwardLine(r, low), other = CombatEndXPUI.AwardLine(r, high);
        Assert(line.Contains("= 5400 XP: +2499 XP (2901 XP lost: one level at a time)") && line.Contains("LEVEL UP") && !line.Contains("penalty"),
            "The XP window names the loss and no multiclass penalty", line);
        Assert(other.Contains($"= {highShare} XP: +{highShare} XP") && !other.Contains("lost") && !other.Contains("penalty"), "Without a loss the line is as before", other);

        // A multiclass penalty is still named, beside the loss or alone.
        r.CharacterXPGained[high] = highShare - 100;
        Assert(CombatEndXPUI.AwardLine(r, high).Contains($"XP, multiclass XP penalty: +{highShare - 100} XP"), "The multiclass penalty is named", CombatEndXPUI.AwardLine(r, high));

        // An award of 0 below the level's floor (the level 20 spell test presets against a dummy) is no gain and no loss.
        CharacterController veteran = BuildCharacter("Veteran", 20), dummy = BuildCharacter("Dummy", 1, challengeRating: "1");
        veteran.Stats.ExperiencePoints = 0;
        r = calc.CalculateXPForCombat(new List<CharacterController> { veteran }, new List<CharacterController> { dummy });
        line = CombatEndXPUI.AwardLine(r, veteran);
        Assert(r.CharacterXPAward[veteran] == 0 && r.CharacterXPGained[veteran] == 0 && r.CharacterXPLost[veteran] == 0 && !r.CharacterLeveledUp[veteran],
            "An award of 0 to a character below his level's floor: 0 gained, 0 lost", $"got share {r.CharacterXPAward[veteran]}, gained {r.CharacterXPGained[veteran]}, lost {r.CharacterXPLost[veteran]}");
        Assert(line.EndsWith("= 0 XP: +0 XP"), "Its line names no loss and no penalty", line);

        CleanupCharacter(low);
        CleanupCharacter(high);
        CleanupCharacter(enemy);
        CleanupCharacter(veteran);
        CleanupCharacter(dummy);
        Object.DestroyImmediate(go);
    }

    // PHB p.22, Table 3-2: a new character stands at the start of his level (CHR-199). Play mode only: it needs the scene's GameManager.
    private static void TestCreatedCharactersXp()
    {
        GameManager gm = GameManager.Instance;
        if (!Application.isPlaying || gm == null)
        {
            Debug.Log("  SKIP: the XP of created characters needs Play mode");
            return;
        }

        void Case(CharacterCreationData data, int level, int pending, int xp, string what)
        {
            var go = new GameObject("XPTest_Created");
            try
            {
                CharacterController c = go.AddComponent<CharacterController>();
                gm.Harness_BuildCreatedCharacter(c, data);
                CharacterStats s = c.Stats;
                Assert(s.GetClassLevel(data.ClassName) + s.PendingLevelUps == level && s.PendingLevelUps == pending && s.ExperiencePoints == xp, what,
                    $"got {s.GetClassLevel(data.ClassName)} levels, {s.PendingLevelUps} pending, {s.ExperiencePoints} XP");
                s.AddExperience(300);
                Assert(s.ExperiencePoints == xp + 300 && s.PendingLevelUps == pending, what + ", and 300 XP more after an award of 300", $"got {s.ExperiencePoints} XP");
            }
            finally
            {
                Tests.Utilities.TestHelpers.Cleanup(go);
            }
        }

        Case(ReadyMadeCharacters.Get("Fighter", 3), 3, 0, 3000, "A new 3rd-level hero has 3,000 XP");
        Case(ReadyMadeCharacters.Get("Fighter", 1), 1, 0, 0, "A new 1st-level hero has 0 XP");
        CharacterCreationData custom = ReadyMadeCharacters.Get("Fighter", 1);
        custom.TargetLevel = 3;
        Case(custom, 3, 2, 3000, "A hero built at 1st level with two levels queued has 3,000 XP");
    }

    private static CharacterController BuildCharacter(string name, int level, string challengeRating = null)
    {
        var go = new GameObject($"XPTest_{name}");
        var cc = go.AddComponent<CharacterController>();

        var stats = new CharacterStats(name, level, "Fighter",
            14, 12, 12, 10, 10, 10,
            level, 0, 0,
            8, 1, 0,
            6, 1, 10 + (level * 4),
            "Human");

        stats.Level = level;
        stats.ChallengeRating = challengeRating;
        cc.Stats = stats;
        cc.ConfigureTeamControl(CharacterTeam.Player, controllable: true);

        return cc;
    }

    private static void CleanupCharacter(CharacterController cc)
    {
        if (cc != null)
            Object.DestroyImmediate(cc.gameObject);
    }
}
}
