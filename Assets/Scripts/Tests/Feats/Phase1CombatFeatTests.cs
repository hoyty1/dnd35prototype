using UnityEngine;
using System.Collections.Generic;

namespace Tests.Feats
{
/// <summary>
/// Phase 1 Combat Feat Tests — validates runtime mechanics for 7 core combat feats:
///   1. Spring Attack       5. Deflect Arrows
///   2. Shot on the Run     6. Manyshot
///   3. Whirlwind Attack    7. Improved Precise Shot
///   4. Stunning Fist
///
/// Tests cover: feat detection, prerequisite validation, DC calculations,
/// usage tracking, toggle state, and combat integration hooks.
/// </summary>
public static class Phase1CombatFeatTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== PHASE 1 COMBAT FEAT TESTS ==========");

        // Stunning Fist
        TestStunningFistDetection();
        TestStunningFistDCCalculation();
        TestStunningFistUsesPerDay();
        TestStunningFistDeclaration();

        // Deflect Arrows
        TestDeflectArrowsDetection();
        TestDeflectArrowsUsedThisRound();

        // Manyshot
        TestManyshotDetection();
        TestManyshotPenalty();
        TestManyshotCanUse();

        // Improved Precise Shot
        TestImprovedPreciseShotDetection();
        TestConcealmentIgnore();
        TestCoverIgnore();

        // Spring Attack
        TestSpringAttackDetection();
        TestSpringAttackCanUse();

        // Shot on the Run
        TestShotOnTheRunDetection();
        TestShotOnTheRunCanUse();

        // Whirlwind Attack
        TestWhirlwindAttackDetection();
        TestWhirlwindAttackCanUse();

        // Cross-feat tracking
        TestRoundResetTrackers();

        // Feat parameters and counts (combat basics step 4, CHR-008, CMB-010)
        TestWeaponFeatsNameOneWeapon();
        TestWeaponFeatsCoverCopiesAndCompositeBows();
        TestNaturalWeaponFocus();
        TestImprovedCriticalNamesWeaponNoKeenStack();
        TestStackingFeatsCount();
        TestFeatPickerWeaponOptions();
        TestFeatPickerSchoolAndSkillOptions();

        Debug.Log($"========== PHASE 1 FEATS RESULTS: {_passed} passed, {_failed} failed ==========");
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
            string extra = string.IsNullOrEmpty(detail) ? "" : $" | {detail}";
            Debug.LogError($"  [FAIL] {testName}{extra}");
        }
    }

    // ── Helper: create a CharacterStats with specific feats ──
    private static CharacterStats MakeStats(string name, int level, string className,
        int str = 14, int dex = 14, int con = 14, int wis = 14, int bab = 4, int intel = 10,
        params string[] feats)
    {
        // Constructor: name, level, class, str, dex, con, wis, int, cha,
        //              bab, armorBonus, shieldBonus, damageDice, damageCount, bonusDamage,
        //              baseSpeed, atkRange, baseHitDieHP
        var stats = new CharacterStats(name, level, className,
            str, dex, con, wis, intel, 10,
            bab, 4, 0,
            8, 1, 0,
            6, 1, level * 8);

        if (feats != null && feats.Length > 0)
            stats.AddFeats(new List<string>(feats));

        return stats;
    }

    // =============================================================
    // STUNNING FIST TESTS
    // =============================================================

    private static void TestStunningFistDetection()
    {
        Debug.Log("--- Stunning Fist Detection ---");
        var withFeat = MakeStats("MonkStun", 8, "Monk", bab: 6, feats: new[] { "Stunning Fist", "Improved Unarmed Strike" });
        var withoutFeat = MakeStats("Fighter", 8, "Fighter", bab: 6, feats: new[] { "Power Attack" });

        Assert(FeatManager.HasStunningFist(withFeat), "Monk with Stunning Fist feat detected");
        Assert(!FeatManager.HasStunningFist(withoutFeat), "Fighter without Stunning Fist not detected");
        Assert(!FeatManager.HasStunningFist(null), "Null stats returns false");
    }

    private static void TestStunningFistDCCalculation()
    {
        Debug.Log("--- Stunning Fist DC Calculation ---");
        // DC = 10 + level/2 + WIS modifier
        // Level 8, WIS 14 (mod +2) => DC = 10 + 4 + 2 = 16
        var stats = MakeStats("MonkDC", 8, "Monk", wis: 14, bab: 6, feats: new[] { "Stunning Fist" });
        int dc = FeatManager.GetStunningFistDC(stats);
        Assert(dc == 16, $"DC should be 16 for level 8, WIS 14 (got {dc})", $"Expected 10+4+2=16");

        // Level 12, WIS 18 (mod +4) => DC = 10 + 6 + 4 = 20
        var stats2 = MakeStats("MonkDC2", 12, "Monk", wis: 18, bab: 9, feats: new[] { "Stunning Fist" });
        int dc2 = FeatManager.GetStunningFistDC(stats2);
        Assert(dc2 == 20, $"DC should be 20 for level 12, WIS 18 (got {dc2})", $"Expected 10+6+4=20");
    }

    private static void TestStunningFistUsesPerDay()
    {
        Debug.Log("--- Stunning Fist Uses Per Day ---");
        // PHB p.101: one attempt per four character levels; a monk gets one per monk level plus one per four levels in
        // other classes (CHR-003).
        var lvl4 = MakeStats("Monk4", 4, "Monk", bab: 3, feats: new[] { "Stunning Fist" });
        Assert(lvl4.StunningFistUsesPerDay == 4, $"Monk 4: 4 uses/day, one per monk level (got {lvl4.StunningFistUsesPerDay})");

        var lvl8 = MakeStats("Monk8", 8, "Monk", bab: 6, feats: new[] { "Stunning Fist" });
        Assert(lvl8.StunningFistUsesPerDay == 8, $"Monk 8: 8 uses/day (got {lvl8.StunningFistUsesPerDay})");

        var lvl16 = MakeStats("Monk16", 16, "Monk", bab: 12, feats: new[] { "Stunning Fist" });
        Assert(lvl16.StunningFistUsesPerDay == 16, $"Monk 16: 16 uses/day (got {lvl16.StunningFistUsesPerDay})");

        var fighter8 = MakeStats("Fighter8", 8, "Fighter", bab: 8, feats: new[] { "Stunning Fist" });
        Assert(fighter8.StunningFistUsesPerDay == 2, $"Fighter 8: 2 uses/day, one per four character levels (got {fighter8.StunningFistUsesPerDay})");

        var multi = MakeStats("Monk4Fighter8", 4, "Monk", bab: 3, feats: new[] { "Stunning Fist" });
        multi.EnsureMulticlassDataInitialized();
        multi.ClassLevels.Add(new ClassLevelEntry("Fighter", 8));
        multi.HitDice = 0;
        multi.InvalidateClassLevelCache();
        Assert(multi.StunningFistUsesPerDay == 6, $"Monk 4 / fighter 8: 4 + 8/4 = 6 uses/day (got {multi.StunningFistUsesPerDay}, HD {multi.GetHitDice()})");
    }

    // PHB p.101 (combat basics step 19, CMB-022): declared before the roll, once per round, on an unarmed attack; an unused
    // declaration lapses at the end of the turn with no attempt spent.
    private static void TestStunningFistDeclaration()
    {
        Debug.Log("--- Stunning Fist declaration (PHB p.101) ---");
        var stats = MakeStats("MonkToggle", 8, "Monk", bab: 6, feats: new[] { "Stunning Fist" });
        Assert(!stats.StunningFistDeclared, "StunningFistDeclared defaults to false");
        Assert(!stats.StunningFistAttemptedThisRound, "StunningFistAttemptedThisRound defaults to false");
        stats.StunningFistDeclared = true;
        Assert(StunningFistRules.LapseAtTurnEnd(stats) && !stats.StunningFistDeclared, "an unused declaration lapses at the end of the turn");
        Assert(!StunningFistRules.LapseAtTurnEnd(stats), "nothing lapses with no declaration");
        Assert(StunningFistRules.IsUnarmedAttack(null, false, false), "the unarmed strike is an unarmed attack");
        Assert(!StunningFistRules.IsUnarmedAttack(null, true, false), "a natural attack is not an unarmed attack for Stunning Fist");
        Assert(!StunningFistRules.IsUnarmedAttack(null, false, true), "a ranged attack is not");
        // The registered unarmed-strike item is the unarmed strike (step 19 review), and so is a natural-attack entry named
        // "Unarmed Strike", which reaches the rule as not natural (WeaponDamageBreakdown.IsNaturalAttack).
        var unarmedItem = new ItemData { Id = DND35e.Identifiers.ItemIDs.UNARMED_STRIKE, Name = "Unarmed Strike" };
        Assert(StunningFistRules.IsUnarmedAttack(unarmedItem, false, false), "the unarmed-strike item is an unarmed attack");
        Assert(StunningFistRules.Dc(stats) == FeatManager.GetStunningFistDC(stats), "FeatManager's DC is StunningFistRules.Dc");

        // Prerequisites as they are now (PHB p.101, p.87): Dex 13, Wis 13, Improved Unarmed Strike, BAB +8; a monk exempt
        // (PHB p.40: her bonus feat even without the prerequisites; step 19 review).
        var fighterWis12 = MakeStats("FistFighter12", 8, "Fighter", dex: 14, wis: 12, bab: 8, feats: new[] { "Stunning Fist", "Improved Unarmed Strike" });
        Assert(!FeatManager.MeetsStunningFistPrerequisites(fighterWis12), "a fighter 8 with Wisdom 12 cannot use Stunning Fist");
        var fighterWis13 = MakeStats("FistFighter13", 8, "Fighter", dex: 14, wis: 13, bab: 8, feats: new[] { "Stunning Fist", "Improved Unarmed Strike" });
        Assert(FeatManager.MeetsStunningFistPrerequisites(fighterWis13), "a fighter 8 with Dex 14, Wis 13 and Improved Unarmed Strike can");
        var fighterNoIus = MakeStats("FistFighterNoIus", 8, "Fighter", dex: 14, wis: 13, bab: 8, feats: new[] { "Stunning Fist" });
        Assert(!FeatManager.MeetsStunningFistPrerequisites(fighterNoIus), "without Improved Unarmed Strike it cannot");
        var monkWis12 = MakeStats("FistMonk12", 1, "Monk", dex: 12, wis: 12, bab: 0, feats: new[] { "Stunning Fist" });
        Assert(FeatManager.MeetsStunningFistPrerequisites(monkWis12), "a monk 1 with Wisdom 12 can (the monk's bonus feat)");

        // A declaration lives only within its own turn: the turn start clears it (step 19 review).
        CharacterController fist = Tests.Utilities.TestHelpers.CreateCharacter(name: "Fist Turn Monk", characterClass: "Monk", level: 8, wis: 14, bab: 6);
        try
        {
            fist.Stats.AddFeat("Stunning Fist");
            fist.Stats.StunningFistDeclared = true;
            fist.Stats.StunningFistAttemptedThisRound = true;
            fist.StartNewTurn();
            Assert(!fist.Stats.StunningFistDeclared && !fist.Stats.StunningFistAttemptedThisRound,
                "the creature's turn start clears an old declaration and the round's attempt");
        }
        finally
        {
            Tests.Utilities.TestHelpers.Cleanup(fist.gameObject);
        }
    }

    // =============================================================
    // DEFLECT ARROWS TESTS
    // =============================================================

    private static void TestDeflectArrowsDetection()
    {
        Debug.Log("--- Deflect Arrows Detection ---");
        var withFeat = MakeStats("MonkDA", 6, "Monk", dex: 13, bab: 4,
            feats: new[] { "Deflect Arrows", "Improved Unarmed Strike" });
        var withoutFeat = MakeStats("Fighter", 6, "Fighter", bab: 4);

        Assert(FeatManager.HasDeflectArrows(withFeat), "Character with Deflect Arrows feat detected");
        Assert(!FeatManager.HasDeflectArrows(withoutFeat), "Character without feat not detected");
    }

    private static void TestDeflectArrowsUsedThisRound()
    {
        Debug.Log("--- Deflect Arrows Round Tracking ---");
        var stats = MakeStats("MonkDA", 6, "Monk", bab: 4, feats: new[] { "Deflect Arrows" });
        Assert(!stats.DeflectArrowsUsedThisRound, "Not used at start of round");
        stats.DeflectArrowsUsedThisRound = true;
        Assert(stats.DeflectArrowsUsedThisRound, "Marked as used after deflection");
        stats.DeflectArrowsUsedThisRound = false;
        Assert(!stats.DeflectArrowsUsedThisRound, "Reset at start of new round");
    }

    // =============================================================
    // MANYSHOT TESTS
    // =============================================================

    private static void TestManyshotDetection()
    {
        Debug.Log("--- Manyshot Detection ---");
        var archer = MakeStats("Archer", 6, "Fighter", dex: 17, bab: 6,
            feats: new[] { "Manyshot", "Point Blank Shot", "Rapid Shot" });
        Assert(FeatManager.HasManyshot(archer), "Archer with Manyshot detected");

        var noFeat = MakeStats("NoManyshot", 6, "Fighter", bab: 6);
        Assert(!FeatManager.HasManyshot(noFeat), "Character without Manyshot not detected");
    }

    private static void TestManyshotPenalty()
    {
        Debug.Log("--- Manyshot Penalty ---");
        Assert(FeatManager.GetManyshotAttackPenalty() == -4, "Manyshot attack penalty is -4");
        Assert(FeatManager.GetManyshotArrowCount() == 2, "Manyshot fires 2 arrows");
        // PHB p.97: one more arrow per 5 points of BAB above +6 (3 at +11, 4 at +16), -2 more for each.
        Assert(ManyshotRules.ArrowCount(5) == 0, "BAB +5: no Manyshot");
        Assert(ManyshotRules.ArrowCount(10) == 2, "BAB +10: 2 arrows");
        Assert(ManyshotRules.ArrowCount(11) == 3, "BAB +11: 3 arrows");
        Assert(ManyshotRules.ArrowCount(16) == 4, "BAB +16: 4 arrows");
        Assert(ManyshotRules.ArrowCount(20) == 4, "BAB +20: still 4 arrows");
        Assert(ManyshotRules.Penalty(3) == -6, "3 arrows: -6");
        Assert(ManyshotRules.Penalty(4) == -8, "4 arrows: -8");
    }

    private static void TestManyshotCanUse()
    {
        Debug.Log("--- Manyshot Can Use ---");
        // Needs: Manyshot feat, Point Blank Shot, Rapid Shot, DEX 17+, BAB +6
        var valid = MakeStats("ValidArcher", 6, "Fighter", dex: 17, bab: 6,
            feats: new[] { "Manyshot", "Point Blank Shot", "Rapid Shot" });
        Assert(FeatManager.CanUseManyshot(valid), "Valid archer can use Manyshot");

        var lowBAB = MakeStats("LowBAB", 4, "Fighter", dex: 17, bab: 4,
            feats: new[] { "Manyshot", "Point Blank Shot", "Rapid Shot" });
        Assert(!FeatManager.CanUseManyshot(lowBAB), "BAB < 6 cannot use Manyshot");

        var lowDex = MakeStats("LowDex", 6, "Fighter", dex: 14, bab: 6,
            feats: new[] { "Manyshot", "Point Blank Shot", "Rapid Shot" });
        Assert(!FeatManager.CanUseManyshot(lowDex), "DEX < 17 cannot use Manyshot");

        // Dex 16 has the same +3 modifier as 17 but does not meet the prerequisite (PHB p.97).
        var dex16 = MakeStats("Dex16", 6, "Fighter", dex: 16, bab: 6,
            feats: new[] { "Manyshot", "Point Blank Shot", "Rapid Shot" });
        Assert(!FeatManager.CanUseManyshot(dex16), "DEX 16 (+3) cannot use Manyshot");
    }

    // =============================================================
    // IMPROVED PRECISE SHOT TESTS
    // =============================================================

    private static void TestImprovedPreciseShotDetection()
    {
        Debug.Log("--- Improved Precise Shot Detection ---");
        var withFeat = MakeStats("PreciseArcher", 11, "Fighter", dex: 19, bab: 11,
            feats: new[] { "Improved Precise Shot", "Point Blank Shot", "Precise Shot" });
        Assert(FeatManager.HasImprovedPreciseShot(withFeat), "Character with Improved Precise Shot detected");

        var noFeat = MakeStats("NormalArcher", 11, "Fighter", bab: 11);
        Assert(!FeatManager.HasImprovedPreciseShot(noFeat), "Character without feat not detected");
    }

    private static void TestConcealmentIgnore()
    {
        Debug.Log("--- Improved Precise Shot Concealment Ignore ---");
        var stats = MakeStats("IPS", 11, "Fighter", dex: 19, bab: 11,
            feats: new[] { "Improved Precise Shot", "Point Blank Shot", "Precise Shot" });

        // Should ignore < 50% concealment
        Assert(FeatManager.ShouldIgnoreConcealment(stats, 20), "Ignores 20% concealment");
        Assert(FeatManager.ShouldIgnoreConcealment(stats, 49), "Ignores 49% concealment");
        // Should NOT ignore 50%+ (total concealment)
        Assert(!FeatManager.ShouldIgnoreConcealment(stats, 50), "Does NOT ignore 50% (total) concealment");
        Assert(!FeatManager.ShouldIgnoreConcealment(stats, 100), "Does NOT ignore 100% concealment");
        // Without feat, doesn't ignore anything
        var noFeat = MakeStats("NoIPS", 11, "Fighter", bab: 11);
        Assert(!FeatManager.ShouldIgnoreConcealment(noFeat, 20), "Without feat, does not ignore concealment");
    }

    private static void TestCoverIgnore()
    {
        Debug.Log("--- Improved Precise Shot Cover Ignore ---");
        var stats = MakeStats("IPS", 11, "Fighter", dex: 19, bab: 11,
            feats: new[] { "Improved Precise Shot", "Point Blank Shot", "Precise Shot" });

        Assert(FeatManager.ShouldIgnoreCover(stats), "Character with IPS ignores cover");

        var noFeat = MakeStats("NoIPS", 11, "Fighter", bab: 11);
        Assert(!FeatManager.ShouldIgnoreCover(noFeat), "Without feat, does not ignore cover");
    }

    // =============================================================
    // SPRING ATTACK TESTS
    // =============================================================

    private static void TestSpringAttackDetection()
    {
        Debug.Log("--- Spring Attack Detection ---");
        var stats = MakeStats("SpringFighter", 8, "Fighter", dex: 13, bab: 8,
            feats: new[] { "Spring Attack", "Dodge", "Mobility" });
        Assert(FeatManager.HasSpringAttack(stats), "Character with Spring Attack detected");
    }

    private static void TestSpringAttackCanUse()
    {
        Debug.Log("--- Spring Attack Can Use ---");
        var valid = MakeStats("ValidSpring", 6, "Fighter", dex: 13, bab: 6,
            feats: new[] { "Spring Attack", "Dodge", "Mobility" });
        Assert(FeatManager.CanUseSpringAttack(valid), "Valid character can use Spring Attack");

        var noDodge = MakeStats("NoDodge", 6, "Fighter", dex: 13, bab: 6,
            feats: new[] { "Spring Attack", "Mobility" });
        Assert(!FeatManager.CanUseSpringAttack(noDodge), "Missing Dodge cannot use Spring Attack");

        var lowBAB = MakeStats("LowBAB", 3, "Fighter", dex: 13, bab: 3,
            feats: new[] { "Spring Attack", "Dodge", "Mobility" });
        Assert(!FeatManager.CanUseSpringAttack(lowBAB), "BAB < 4 cannot use Spring Attack");

        // Dex 13 is a prerequisite (PHB p.100) and a lost prerequisite bars the feat (PHB p.87; combat basics step 18 review).
        var lowDex = MakeStats("LowDexSpring", 6, "Fighter", dex: 12, bab: 6,
            feats: new[] { "Spring Attack", "Dodge", "Mobility" });
        Assert(!FeatManager.CanUseSpringAttack(lowDex), "Dex 12 cannot use Spring Attack (Dex 13, PHB p.100)");
    }

    // =============================================================
    // SHOT ON THE RUN TESTS
    // =============================================================

    private static void TestShotOnTheRunDetection()
    {
        Debug.Log("--- Shot on the Run Detection ---");
        var stats = MakeStats("MobileArcher", 6, "Fighter", dex: 13, bab: 6,
            feats: new[] { "Shot on the Run", "Dodge", "Mobility", "Point Blank Shot" });
        Assert(FeatManager.HasShotOnTheRun(stats), "Character with Shot on the Run detected");
    }

    private static void TestShotOnTheRunCanUse()
    {
        Debug.Log("--- Shot on the Run Can Use ---");
        var valid = MakeStats("ValidSotR", 6, "Fighter", dex: 13, bab: 6,
            feats: new[] { "Shot on the Run", "Dodge", "Mobility", "Point Blank Shot" });
        Assert(FeatManager.CanUseShotOnTheRun(valid), "Valid character can use Shot on the Run");

        var noPBS = MakeStats("NoPBS", 6, "Fighter", dex: 13, bab: 6,
            feats: new[] { "Shot on the Run", "Dodge", "Mobility" });
        Assert(!FeatManager.CanUseShotOnTheRun(noPBS), "Missing Point Blank Shot cannot use SotR");

        var lowDex = MakeStats("LowDexSotR", 6, "Fighter", dex: 12, bab: 6,
            feats: new[] { "Shot on the Run", "Dodge", "Mobility", "Point Blank Shot" });
        Assert(!FeatManager.CanUseShotOnTheRun(lowDex), "Dex 12 cannot use Shot on the Run (Dex 13, PHB p.100)");
    }

    // =============================================================
    // WHIRLWIND ATTACK TESTS
    // =============================================================

    private static void TestWhirlwindAttackDetection()
    {
        Debug.Log("--- Whirlwind Attack Detection ---");
        var stats = MakeStats("WhirlFighter", 12, "Fighter", dex: 13, bab: 12, intel: 13,
            feats: new[] { "Whirlwind Attack", "Combat Expertise", "Dodge", "Mobility", "Spring Attack" });
        Assert(FeatManager.HasWhirlwindAttack(stats), "Character with Whirlwind Attack detected");
    }

    private static void TestWhirlwindAttackCanUse()
    {
        Debug.Log("--- Whirlwind Attack Can Use ---");
        var valid = MakeStats("ValidWhirl", 12, "Fighter", dex: 13, bab: 12, intel: 13,
            feats: new[] { "Whirlwind Attack", "Combat Expertise", "Dodge", "Mobility", "Spring Attack" });
        Assert(FeatManager.CanUseWhirlwindAttack(valid), "Valid character can use Whirlwind Attack");

        // PHB p.102: Dex 13 and Int 13 are prerequisites too (PHB p.87: a lost prerequisite stops the feat).
        var lowInt = MakeStats("LowIntWhirl", 12, "Fighter", dex: 13, bab: 12, intel: 12,
            feats: new[] { "Whirlwind Attack", "Combat Expertise", "Dodge", "Mobility", "Spring Attack" });
        Assert(!FeatManager.CanUseWhirlwindAttack(lowInt), "Int 12 cannot use Whirlwind Attack (Int 13, PHB p.102)");
        var lowDex = MakeStats("LowDexWhirl", 12, "Fighter", dex: 12, bab: 12, intel: 13,
            feats: new[] { "Whirlwind Attack", "Combat Expertise", "Dodge", "Mobility", "Spring Attack" });
        Assert(!FeatManager.CanUseWhirlwindAttack(lowDex), "Dex 12 cannot use Whirlwind Attack (Dex 13, PHB p.102)");

        var noCE = MakeStats("NoCE", 12, "Fighter", dex: 13, bab: 12, intel: 13,
            feats: new[] { "Whirlwind Attack", "Dodge", "Mobility", "Spring Attack" });
        Assert(!FeatManager.CanUseWhirlwindAttack(noCE), "Missing Combat Expertise cannot use Whirlwind");

        var lowBAB = MakeStats("LowBAB", 3, "Fighter", dex: 13, bab: 3, intel: 13,
            feats: new[] { "Whirlwind Attack", "Combat Expertise", "Dodge", "Mobility", "Spring Attack" });
        Assert(!FeatManager.CanUseWhirlwindAttack(lowBAB), "BAB < 4 cannot use Whirlwind Attack");
    }

    // =============================================================
    // ROUND RESET TRACKING TESTS
    // =============================================================

    private static void TestRoundResetTrackers()
    {
        Debug.Log("--- Round Reset Trackers ---");
        var stats = MakeStats("ResetTest", 8, "Monk", bab: 6,
            feats: new[] { "Stunning Fist", "Deflect Arrows" });

        // Simulate usage
        stats.DeflectArrowsUsedThisRound = true;
        stats.IsUsingSpringAttackMovement = true;

        // Verify set
        Assert(stats.DeflectArrowsUsedThisRound, "DeflectArrows marked as used");
        Assert(stats.IsUsingSpringAttackMovement, "SpringAttackMovement marked as active");

        // Simulate round reset
        stats.DeflectArrowsUsedThisRound = false;
        stats.SpringAttackTarget = null;
        stats.IsUsingSpringAttackMovement = false;

        Assert(!stats.DeflectArrowsUsedThisRound, "DeflectArrows reset for new round");
        Assert(stats.SpringAttackTarget == null, "SpringAttackTarget reset for new round");
        Assert(!stats.IsUsingSpringAttackMovement, "SpringAttackMovement reset for new round");
    }

    // =============================================================
    // FEAT PARAMETERS AND COUNTS (combat basics step 4, CHR-008, CMB-010)
    // =============================================================

    // PHB p.95, p.102: Weapon Focus, Weapon Specialization and their Greater forms apply with the weapon they name only.
    private static void TestWeaponFeatsNameOneWeapon()
    {
        Debug.Log("--- Weapon feats name one weapon (PHB p.95, p.102) ---");
        var s = MakeStats("WF_Longsword", 8, "Fighter", bab: 8, feats: new[]
        {
            "Weapon Focus (longsword)", "Weapon Specialization (longsword)", "Greater Weapon Focus (longsword)",
            "Weapon Focus (shortbow)"
        });
        Assert(FeatManager.GetWeaponFocusBonus(s, "Longsword") == 2, "Weapon Focus + Greater Weapon Focus (longsword): +2 with a longsword");
        Assert(FeatManager.GetWeaponFocusBonus(s, "+1 Longsword") == 2, "... and with a +1 longsword");
        Assert(FeatManager.GetWeaponFocusBonus(s, "Short Sword") == 0, "Weapon Focus (longsword): +0 with a short sword");
        Assert(FeatManager.GetWeaponFocusBonus(s, "Shortbow") == 1, "Weapon Focus (shortbow): +1 with a shortbow, Greater Weapon Focus names only the longsword");
        Assert(FeatManager.GetWeaponSpecializationBonus(s, "Longsword") == 2, "Weapon Specialization (longsword): +2 damage with a longsword");
        Assert(FeatManager.GetWeaponSpecializationBonus(s, "Shortbow") == 0, "Weapon Specialization (longsword): +0 with a shortbow");
        Assert(s.WeaponFocusWeapons.Contains("longsword") && s.WeaponFocusWeapons.Contains("shortbow"),
            "A Weapon Focus parameter joins WeaponFocusWeapons", string.Join(", ", s.WeaponFocusWeapons));
        Assert(s.HasFeat("Weapon Focus") && s.GetFeatParameters("Weapon Focus").Count == 2,
            "HasFeat reads the bare name; the instances keep both weapons");

        var legacy = MakeStats("WS_Bare", 4, "Fighter", feats: new[] { "Weapon Focus", "Weapon Specialization" });
        legacy.WeaponFocusChoice = "Longsword";
        Assert(FeatManager.GetWeaponSpecializationBonus(legacy, "Longsword") == 2,
            "A bare Weapon Specialization takes the Weapon Focus weapon (its prerequisite's weapon)");
    }

    // PHB p.119, p.121: a composite bow counts as its plain bow for proficiency and similar feats, both ways; a magic,
    // masterwork or special-material copy is the kind of weapon it was made from, whatever its id and name.
    private static void TestWeaponFeatsCoverCopiesAndCompositeBows()
    {
        Debug.Log("--- Weapon feats: composite bows and copies (PHB p.102, p.119, p.121) ---");
        ItemDatabase.Init();
        Assert(FeatManager.WeaponNamesMatch("Longbow", "Composite Longbow (+2)") && FeatManager.WeaponNamesMatch("composite longbow", "+1 Longbow")
               && FeatManager.WeaponNamesMatch("shortbow", "composite_shortbow_3"),
            "A composite longbow is a longbow and a composite shortbow a shortbow, both ways and by id");
        Assert(!FeatManager.WeaponNamesMatch("Longbow", "Composite Shortbow") && !FeatManager.WeaponNamesMatch("Shortbow", "Longbow"),
            "Longbows and shortbows stay two weapons");

        var archer = MakeStats("Archer", 8, "Fighter", bab: 8, feats: new[]
        {
            "Weapon Focus (longbow)", "Weapon Specialization (longbow)", "Improved Critical (longbow)"
        });
        foreach (string id in new[] { "longbow", "composite_longbow", "composite_longbow_2", "mw_composite_longbow_2", "composite_longbow_plus1" })
        {
            ItemData bow = ItemDatabase.GetItem(id);
            var feats = new AttackCalculator.FeatModifiers();
            AttackCalculator.ApplyWeaponChoiceFeats(ref feats, archer, bow, null, 20);
            Assert(bow != null && feats.WeaponFocusBonus == 1 && feats.WeaponSpecDamageBonus == 2 && feats.CritThreatMin == 19,
                $"The longbow feats apply with a {id}: +1 attack, +2 damage, 19-20",
                $"got {feats.WeaponFocusBonus}, {feats.WeaponSpecDamageBonus}, {feats.CritThreatMin}");
        }
        Assert(FeatManager.GetWeaponFocusBonus(archer, ItemDatabase.GetItem("composite_shortbow")) == 0, "... not with a composite shortbow");

        ItemData heirloom = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponShortswordPlus1);
        heirloom.Id = "loot_test_heirloom";
        heirloom.Name = "Test Heirloom";
        var fencer = MakeStats("Fencer", 8, "Fighter", bab: 8, feats: new[] { "Weapon Focus (short sword)", "Improved Critical (short sword)" });
        foreach (ItemData sword in new[] { ItemDatabase.GetItem("short_sword_plus1"), ItemDatabase.GetItem("mw_short_sword"), heirloom })
        {
            var feats = new AttackCalculator.FeatModifiers();
            AttackCalculator.ApplyWeaponChoiceFeats(ref feats, fencer, sword, null, 19);
            Assert(feats.WeaponFocusBonus == 1 && feats.CritThreatMin == 17, $"Weapon Focus and Improved Critical (short sword) apply with {sword.Name} ({sword.Id})",
                $"got {feats.WeaponFocusBonus}, {feats.CritThreatMin}");
        }

        List<string> options = FeatManager.GetWeaponChoiceOptions(MakeStats("BowPicker", 1, "Fighter"), "Weapon Focus");
        Assert(options.Contains("Longbow") && options.Contains("Shortbow") && !options.Exists(o => o.StartsWith("Composite")),
            "The Weapon Focus picker offers one entry per kind of bow", string.Join(", ", options));
        Assert(!FeatManager.GetWeaponChoiceOptions(archer, "Weapon Focus").Exists(o => o.Contains("ongbow")),
            "A holder of Weapon Focus (longbow) is offered no composite longbow");
    }

    // MM p.283: the wolf's Weapon Focus (bite) gives its bite +3 (BAB +1, Str +1, Weapon Focus +1).
    private static void TestNaturalWeaponFocus()
    {
        Debug.Log("--- Weapon Focus with a natural weapon (MM p.283, p.304) ---");
        var wolf = MakeStats("Wolf", 2, "Warrior", str: 13, dex: 15, bab: 1, feats: new[] { "Weapon Focus (bite)", "Track" });
        wolf.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, IsPrimary = true });
        NaturalAttackDefinition bite = wolf.GetPrimaryNaturalAttack();
        int expected = wolf.BaseAttackBonus + wolf.MeleeAttackAbilityModifier + wolf.SizeModifier + 1;
        Assert(wolf.GetNaturalAttackBonus(bite) == expected, "Weapon Focus (bite) adds +1 to the bite's attack bonus",
            $"got {wolf.GetNaturalAttackBonus(bite)}, expected {expected}");

        var feats = new AttackCalculator.FeatModifiers();
        AttackCalculator.ApplyWeaponChoiceFeats(ref feats, wolf, null, bite, 20);
        Assert(feats.WeaponFocusBonus == 1, "The attack math's Weapon Focus term reads the natural attack's name", $"got {feats.WeaponFocusBonus}");
        var claw = new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1 };
        var clawFeats = new AttackCalculator.FeatModifiers();
        AttackCalculator.ApplyWeaponChoiceFeats(ref clawFeats, wolf, null, claw, 20);
        Assert(clawFeats.WeaponFocusBonus == 0, "Weapon Focus (bite) does nothing for a claw");
    }

    // PHB p.95: Improved Critical doubles the threat range of the weapon it names; it does not stack with keen.
    private static void TestImprovedCriticalNamesWeaponNoKeenStack()
    {
        Debug.Log("--- Improved Critical (PHB p.95) ---");
        var s = MakeStats("IC", 8, "Fighter", bab: 8, feats: new[] { "Improved Critical (rapier)" });
        Assert(FeatManager.GetAdjustedCritThreatMin(s, 18, "Rapier") == 15, "Improved Critical (rapier): 18-20 becomes 15-20");
        Assert(FeatManager.GetAdjustedCritThreatMin(s, 19, "Longsword") == 19, "Improved Critical (rapier): a longsword stays 19-20");
        Assert(FeatManager.GetAdjustedCritThreatMin(s, 15, "Rapier", 18) == 15, "A keen rapier (15-20) with Improved Critical stays 15-20");
        Assert(FeatManager.GetAdjustedCritThreatMin(s, 16, "Rapier", 18) == 15,
            "Keen Edge style +2 on a rapier (16-20) with Improved Critical: the doubled base range (15-20) wins, no stacking");
        Assert(FeatManager.DoubleThreatRange(20) == 19 && FeatManager.HalveThreatRange(17) == 19,
            "20 doubles to 19-20; a keen 17-20 halves back to 19-20");
    }

    // PHB p.101 Toughness, p.94 Extra Turning: each taking stacks.
    private static void TestStackingFeatsCount()
    {
        Debug.Log("--- Toughness and Extra Turning stack (PHB p.94, p.101) ---");
        var s = MakeStats("Tough", 3, "Cleric", feats: new[] { "Toughness", "Toughness", "Extra Turning", "Extra Turning" });
        Assert(s.GetFeatCount("Toughness") == 2, "Toughness taken twice counts 2", $"got {s.GetFeatCount("Toughness")}");
        Assert(FeatManager.GetTotalHPBonus(s) == 6, "Toughness x2: +6 hp", $"got {FeatManager.GetTotalHPBonus(s)}");
        Assert(FeatManager.GetExtraTurningUses(s) == 8, "Extra Turning x2: +8 turning attempts", $"got {FeatManager.GetExtraTurningUses(s)}");
        Assert(FeatManager.HitPointBonusForFeats(new List<string> { "Toughness", "Toughness", "Alertness" }) == 6,
            "An NPC entry listing Toughness twice adds +6 hp");

        var byName = MakeStats("ToughByName", 3, "Fighter");
        byName.Feats.Add("Toughness");
        byName.AddFeat("Toughness");
        Assert(byName.GetFeatCount("Toughness") == 2, "A feat added by name, then taken again, counts 2", $"got {byName.GetFeatCount("Toughness")}");

        var wf = MakeStats("WFTwice", 3, "Fighter", feats: new[] { "Weapon Focus (longsword)", "Weapon Focus (longsword)" });
        Assert(wf.FeatInstances.FindAll(f => f.Name == "Weapon Focus").Count == 1 && wf.FeatInstances.Find(f => f.Name == "Weapon Focus").Count == 1,
            "Weapon Focus with the same weapon twice is one taking (a weapon feat names a new weapon each time)");
    }

    // The creation and level-up picker's weapon list (FeatManager.GetWeaponChoiceOptions) and its output strings.
    private static void TestFeatPickerWeaponOptions()
    {
        Debug.Log("--- Feat picker weapon options (PHB p.95, p.102) ---");
        var s = MakeStats("Picker", 4, "Fighter", feats: new[] { "Weapon Focus (Longsword)" });
        List<string> wf = FeatManager.GetWeaponChoiceOptions(s, "Weapon Focus");
        Assert(wf.Count > 0 && wf[0] == "Unarmed Strike", "Weapon Focus options start with the unarmed strike");
        Assert(!wf.Exists(w => FeatManager.WeaponNamesMatch(w, "Longsword")), "Weapon Focus options leave out the longsword it already names");
        Assert(wf.Exists(w => FeatManager.WeaponNamesMatch(w, "Greataxe")), "A fighter may name a greataxe (martial proficiency)");

        List<string> ws = FeatManager.GetWeaponChoiceOptions(s, "Weapon Specialization");
        Assert(ws.Count == 1 && FeatManager.WeaponNamesMatch(ws[0], "Longsword"),
            "Weapon Specialization options: the Weapon Focus weapons only", string.Join(", ", ws));
        Assert(FeatManager.GetWeaponChoiceOptions(s, "Greater Weapon Specialization").Count == 0,
            "Greater Weapon Specialization needs Greater Weapon Focus and Weapon Specialization with the weapon");

        var session = new Dictionary<string, List<string>> { { "Weapon Focus", new List<string> { "Greataxe" } } };
        List<string> wsSession = FeatManager.GetWeaponChoiceOptions(s, "Weapon Specialization", session);
        Assert(wsSession.Exists(w => w == "Greataxe"), "A Weapon Focus picked earlier in the same session counts for Weapon Specialization");
        Assert(!FeatManager.GetWeaponChoiceOptions(s, "Weapon Focus", session).Contains("Greataxe"),
            "A weapon picked for the feat in this session is not offered again");

        var monster = MakeStats("Bear", 3, "Warrior", feats: new string[0]);
        monster.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2 });
        Assert(FeatManager.GetWeaponChoiceOptions(monster, "Weapon Focus").Contains("Claw"), "A natural attack may be named");

        var picked = new Dictionary<string, List<string>> { { "Weapon Focus", new List<string> { "Longsword", "Shortbow" } } };
        List<string> confirmed = FeatSelectionUI.FormatSelectedFeats(
            new List<string> { "Weapon Focus", "Toughness", "Weapon Focus", "Toughness" }, picked);
        Assert(string.Join("|", confirmed) == "Weapon Focus (Longsword)|Toughness|Weapon Focus (Shortbow)|Toughness",
            "The picker confirms 'Name (weapon)' per taking, other feats bare", string.Join("|", confirmed));
        FeatDefinitions.Init();
        Assert(FeatSelectionUI.IsStackingFeat(FeatDefinitions.GetFeat("Toughness"))
               && FeatSelectionUI.IsStackingFeat(FeatDefinitions.GetFeat("Extra Turning"))
               && !FeatSelectionUI.IsStackingFeat(FeatDefinitions.GetFeat("Weapon Focus"))
               && !FeatSelectionUI.IsStackingFeat(FeatDefinitions.GetFeat("Power Attack")),
            "The picker lets Toughness and Extra Turning be taken again");

        // A Weapon Specialization (Greataxe) picked on a session Weapon Focus (Greataxe) that was removed again is caught
        // on confirm (PHB p.102), though Weapon Focus is still there by name (Longsword).
        var orphanSession = new Dictionary<string, List<string>> { { "Weapon Specialization", new List<string> { "Greataxe" } } };
        Assert(FeatSelectionUI.FindChoiceWithUnmetPrerequisite(s, orphanSession) == "Weapon Specialization (Greataxe)",
            "Confirm blocks a Weapon Specialization whose Weapon Focus weapon is gone");
        var soundSession = new Dictionary<string, List<string>>
        {
            { "Weapon Focus", new List<string> { "Greataxe" } }, { "Weapon Specialization", new List<string> { "Greataxe" } }
        };
        Assert(FeatSelectionUI.FindChoiceWithUnmetPrerequisite(s, soundSession) == null,
            "Weapon Focus and Weapon Specialization (Greataxe) picked together confirm");
    }

    // PHB p.94, p.100: Spell Focus names a school, Greater Spell Focus a school with Spell Focus, Skill Focus a skill; the
    // PC picker gives the same "Name (choice)" strings an NPC entry uses, so both sides read one rule (CHR-021 PC part).
    private static void TestFeatPickerSchoolAndSkillOptions()
    {
        Debug.Log("--- Feat picker school and skill options (PHB p.94, p.100) ---");
        FeatDefinitions.Init();
        Assert(FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat("Spell Focus"))
               && FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat("Greater Spell Focus"))
               && FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat("Skill Focus"))
               && FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat("Weapon Focus"))
               && !FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat("Toughness")),
            "The picker asks a choice for the weapon feats, Skill Focus, Spell Focus and Greater Spell Focus");

        var wizard = MakeStats("Wiz", 4, "Wizard", feats: new string[0]);
        List<string> schools = FeatManager.GetFeatChoiceOptions(wizard, "Spell Focus");
        Assert(schools.Count == 8 && schools.Contains("Evocation") && !schools.Contains("Universal"),
            "Spell Focus offers the eight schools, not universal (PHB p.172)", string.Join(", ", schools));
        Assert(FeatManager.GetFeatChoiceOptions(wizard, "Greater Spell Focus").Count == 0,
            "Greater Spell Focus needs Spell Focus in the school");
        var session = new Dictionary<string, List<string>> { { "Spell Focus", new List<string> { "Evocation" } } };
        List<string> greater = FeatManager.GetFeatChoiceOptions(wizard, "Greater Spell Focus", session);
        Assert(greater.Count == 1 && greater[0] == "Evocation",
            "A Spell Focus (Evocation) picked this session opens Greater Spell Focus (Evocation)", string.Join(", ", greater));

        var picked = MakeStats("WizPicked", 4, "Wizard", feats: new[] { "Spell Focus (Evocation)", "Skill Focus (Spellcraft)" });
        Assert(FeatManager.GetSpellFocusDCBonus(picked, "Evocation") == 1 && FeatManager.GetSpellFocusDCBonus(picked, "Illusion") == 0,
            "The picker's Spell Focus (Evocation) gives +1 DC to evocation only");
        Assert(FeatManager.GetSkillFeatBonus(picked, "Spellcraft") == 3 && FeatManager.GetSkillFeatBonus(picked, "Hide") == 0,
            "The picker's Skill Focus (Spellcraft) gives +3 on Spellcraft only");
        List<string> skills = FeatManager.GetFeatChoiceOptions(picked, "Skill Focus");
        Assert(skills.Contains("Hide") && !skills.Contains("Spellcraft"),
            "Skill Focus offers every skill but one it already names");
        List<string> confirmed = FeatSelectionUI.FormatSelectedFeats(new List<string> { "Spell Focus", "Skill Focus" },
            new Dictionary<string, List<string>>
            {
                { "Spell Focus", new List<string> { "Evocation" } }, { "Skill Focus", new List<string> { "Hide" } }
            });
        Assert(string.Join("|", confirmed) == "Spell Focus (Evocation)|Skill Focus (Hide)",
            "The picker confirms 'Spell Focus (Evocation)' and 'Skill Focus (Hide)'", string.Join("|", confirmed));
    }
}
}
