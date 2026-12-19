using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Test script to verify D&D 3.5 range increment calculations.
/// Includes tests for both projectile weapons (10 increment max) and
/// thrown weapons (5 increment max) per D&D 3.5 rules. The penalty is -2 per FULL range increment of distance
/// (PHB p.114, p.134: unpenalized only closer than one increment; a shortbow at 200 ft is -6); the expectations at exact
/// multiples were corrected by combat basics step 2 (CMB-298). The increment number is the 1-based band (full
/// increments + 1, capped at the maximum).
/// Attach to a GameObject or call RangeCalculatorTests.RunAllTests() from any script.
/// </summary>
public class RangeCalculatorTests : MonoBehaviour
{
    private void Start()
    {
        RunAllTests();
    }

    public static void RunAllTests()
    {
        int passed = 0;
        int failed = 0;

        // ===== PROJECTILE WEAPON TESTS (10 increment max) =====

        // Test 1: Shortbow at 50 ft (10 squares): No penalty
        AssertTest("Shortbow 50ft", 10, 60, false, 1, 0, true, ref passed, ref failed);

        // Shortbow at 55 ft (11 squares): still closer than one increment (PHB p.134: up to 59 ft), no penalty
        AssertTest("Shortbow 55ft (under 1 inc)", 11, 60, false, 1, 0, true, ref passed, ref failed);

        // Shortbow at exactly 60 ft (12 squares): one full increment, -2 (PHB p.134; CMB-298)
        AssertTest("Shortbow 60ft (exactly 1 inc)", 12, 60, false, 2, -2, true, ref passed, ref failed);

        // Test 2: Shortbow at 90 ft (18 squares): -2 penalty (increment 2)
        AssertTest("Shortbow 90ft", 18, 60, false, 2, -2, true, ref passed, ref failed);

        // Test 3: Shortbow at 150 ft (30 squares): -4 penalty (increment 3)
        AssertTest("Shortbow 150ft", 30, 60, false, 3, -4, true, ref passed, ref failed);

        // The PHB's own example: shortbow at 200 ft (40 squares), at least three increments but not four: -6 (PHB p.134)
        AssertTest("Shortbow 200ft (PHB example)", 40, 60, false, 4, -6, true, ref passed, ref failed);

        // Test 4: Shortbow at 650 ft (130 squares): Cannot attack (beyond max 600 ft)
        AssertOutOfRange("Shortbow 650ft", 130, 60, false, ref passed, ref failed);

        // Test 5: Longbow at exactly 200 ft (40 squares): two full increments, -4 (increment 3; CMB-298)
        AssertTest("Longbow 200ft", 40, 100, false, 3, -4, true, ref passed, ref failed);

        // Test 6: Longbow at 250 ft (50 squares): -4 penalty (increment 3)
        AssertTest("Longbow 250ft", 50, 100, false, 3, -4, true, ref passed, ref failed);

        // Test 7: Light Crossbow at exactly 80 ft (16 squares): one full increment, -2 (increment 2; CMB-298)
        AssertTest("LtCrossbow 80ft", 16, 80, false, 2, -2, true, ref passed, ref failed);

        // Light Crossbow at 75 ft (15 squares): closer than one increment, no penalty
        AssertTest("LtCrossbow 75ft (under 1 inc)", 15, 80, false, 1, 0, true, ref passed, ref failed);

        // Test 8: Sling at exactly 500 ft (100 squares): max range (band 10), ten full increments, -20 (CMB-298)
        AssertTest("Sling 500ft", 100, 50, false, 10, -20, true, ref passed, ref failed);

        // Test 9: Sling at 505 ft (101 squares): beyond max range
        AssertOutOfRange("Sling 505ft", 101, 50, false, ref passed, ref failed);

        // Test 10: Longbow at exactly 1000 ft (200 squares): max range (band 10), -20 penalty - STILL VALID (CMB-298)
        AssertTest("Longbow 1000ft (10th inc)", 200, 100, false, 10, -20, true, ref passed, ref failed);

        // Longbow at 995 ft (199 squares): nine full increments, -18
        AssertTest("Longbow 995ft (9 full inc)", 199, 100, false, 10, -18, true, ref passed, ref failed);

        // Test 11: Longbow at 1005 ft (201 squares): beyond max range
        AssertOutOfRange("Longbow 1005ft", 201, 100, false, ref passed, ref failed);

        // ===== THROWN WEAPON TESTS (5 increment max per D&D 3.5) =====

        // Test 12: Javelin at exactly 30 ft (6 squares): one full increment, -2 (band 2, thrown; CMB-298)
        AssertTest("Javelin 30ft (1st inc, thrown)", 6, 30, true, 2, -2, true, ref passed, ref failed);

        // Javelin at 25 ft (5 squares): closer than one increment, no penalty (thrown)
        AssertTest("Javelin 25ft (under 1 inc, thrown)", 5, 30, true, 1, 0, true, ref passed, ref failed);

        // Test 13: Javelin at 35 ft (7 squares): -2 penalty (increment 2, thrown)
        AssertTest("Javelin 35ft (2nd inc, thrown)", 7, 30, true, 2, -2, true, ref passed, ref failed);

        // Test 14: Javelin at exactly 150 ft (30 squares): max range for thrown (band 5), five full increments, -10 - VALID
        AssertTest("Javelin 150ft (5th inc, thrown)", 30, 30, true, 5, -10, true, ref passed, ref failed);

        // Test 15: Javelin at 160 ft (32 squares): beyond max range for thrown (6th increment) - OUT OF RANGE
        AssertOutOfRange("Javelin 160ft (6th inc, thrown)", 32, 30, true, ref passed, ref failed);

        // Test 16: Dagger at exactly 10 ft (2 squares): one full increment, -2 (band 2, thrown; CMB-298)
        AssertTest("Dagger 10ft (1st inc, thrown)", 2, 10, true, 2, -2, true, ref passed, ref failed);

        // Dagger at 5 ft (1 square): closer than one increment, no penalty (thrown)
        AssertTest("Dagger 5ft (under 1 inc, thrown)", 1, 10, true, 1, 0, true, ref passed, ref failed);

        // Test 17: Dagger at exactly 50 ft (10 squares): max range for thrown (band 5), -10 penalty - VALID (CMB-298)
        AssertTest("Dagger 50ft (5th inc, thrown)", 10, 10, true, 5, -10, true, ref passed, ref failed);

        // Dagger at 45 ft (9 squares): four full increments, -8 (band 5)
        AssertTest("Dagger 45ft (4 full inc, thrown)", 9, 10, true, 5, -8, true, ref passed, ref failed);

        // Test 18: Dagger at 55 ft (11 squares): beyond max range for thrown (6th increment) - OUT OF RANGE
        AssertOutOfRange("Dagger 55ft (6th inc, thrown)", 11, 10, true, ref passed, ref failed);

        // Test 19: Dart at exactly 100 ft (20 squares): max range for thrown (band 5), -10 penalty - VALID (CMB-298)
        AssertTest("Dart 100ft (5th inc, thrown)", 20, 20, true, 5, -10, true, ref passed, ref failed);

        // Test 20: Dart at 105 ft (21 squares): beyond max range for thrown - OUT OF RANGE
        AssertOutOfRange("Dart 105ft (6th inc, thrown)", 21, 20, true, ref passed, ref failed);

        // Test 21: Handaxe at exactly 50 ft (10 squares): max range for thrown (band 5), -10 penalty (CMB-298)
        AssertTest("Handaxe 50ft (5th inc, thrown)", 10, 10, true, 5, -10, true, ref passed, ref failed);

        // Test 22: Shortspear at exactly 100 ft (20 squares): max range for thrown (band 5), -10 penalty (CMB-298)
        AssertTest("Shortspear 100ft (5th inc, thrown)", 20, 20, true, 5, -10, true, ref passed, ref failed);

        // Test 23: Trident at exactly 50 ft (10 squares): max range for thrown (band 5), -10 penalty (CMB-298)
        AssertTest("Trident 50ft (5th inc, thrown)", 10, 10, true, 5, -10, true, ref passed, ref failed);

        // ===== MELEE AND UTILITY TESTS =====

        // Test 24: Melee weapon (range increment 0)
        {
            RangeInfo info = RangeCalculator.GetRangeInfo(1, 0);
            if (info.IsMelee && info.IsInRange)
            {
                passed++;
                Debug.Log("[RangeTest] PASS: Melee at 1 square");
            }
            else
            {
                failed++;
                Debug.LogError($"[RangeTest] FAIL: Melee at 1 square - IsMelee={info.IsMelee}, IsInRange={info.IsInRange}");
            }
        }

        // Test 25: Range zones for projectile weapons
        {
            bool zonePass = true;
            // Shortbow (60 ft increment, projectile)
            int z1 = RangeCalculator.GetRangeZone(10, 60, false);  // 50 ft -> increment 1 -> zone 1
            int z2 = RangeCalculator.GetRangeZone(18, 60, false);  // 90 ft -> increment 2 -> zone 2
            int z3 = RangeCalculator.GetRangeZone(100, 60, false); // 500 ft -> increment 9 -> zone 3
            int z0 = RangeCalculator.GetRangeZone(130, 60, false); // 650 ft -> out of range -> zone 0

            if (z1 != 1) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Projectile zone test z1={z1}, expected 1"); }
            if (z2 != 2) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Projectile zone test z2={z2}, expected 2"); }
            if (z3 != 3) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Projectile zone test z3={z3}, expected 3"); }
            if (z0 != 0) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Projectile zone test z0={z0}, expected 0"); }

            if (zonePass) { passed++; Debug.Log("[RangeTest] PASS: Projectile range zones"); }
            else { failed++; }
        }

        // Test 26: Range zones for thrown weapons
        {
            bool zonePass = true;
            // Javelin (30 ft increment, thrown)
            int z1 = RangeCalculator.GetRangeZone(5, 30, true);   // 25 ft -> increment 1 -> zone 1
            int z2 = RangeCalculator.GetRangeZone(10, 30, true);  // 50 ft -> increment 2 -> zone 2
            int z3 = RangeCalculator.GetRangeZone(25, 30, true);  // 125 ft -> increment 5 -> zone 3 (far for thrown)
            int z0 = RangeCalculator.GetRangeZone(35, 30, true);  // 175 ft -> out of range -> zone 0

            if (z1 != 1) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Thrown zone test z1={z1}, expected 1"); }
            if (z2 != 2) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Thrown zone test z2={z2}, expected 2"); }
            if (z3 != 3) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Thrown zone test z3={z3}, expected 3"); }
            if (z0 != 0) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Thrown zone test z0={z0}, expected 0"); }

            if (zonePass) { passed++; Debug.Log("[RangeTest] PASS: Thrown range zones"); }
            else { failed++; }
        }

        // Zones at exact multiples follow the penalty (CMB-298): a javelin at exactly 30 ft is -2, zone 2, not zone 1;
        // a shortbow at exactly 300 ft (five full increments) is zone 3
        {
            bool zonePass = true;
            int zj = RangeCalculator.GetRangeZone(6, 30, true);     // 30 ft -> 1 full inc -> zone 2
            int zj3 = RangeCalculator.GetRangeZone(18, 30, true);   // 90 ft -> 3 full inc -> zone 3
            int zs = RangeCalculator.GetRangeZone(60, 60, false);   // 300 ft -> 5 full inc -> zone 3
            int zs2 = RangeCalculator.GetRangeZone(59, 60, false);  // 295 ft -> 4 full inc -> zone 2
            if (zj != 2) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Exact-multiple zone javelin 30ft={zj}, expected 2"); }
            if (zj3 != 3) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Exact-multiple zone javelin 90ft={zj3}, expected 3"); }
            if (zs != 3) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Exact-multiple zone shortbow 300ft={zs}, expected 3"); }
            if (zs2 != 2) { zonePass = false; Debug.LogError($"[RangeTest] FAIL: Exact-multiple zone shortbow 295ft={zs2}, expected 2"); }
            if (zonePass) { passed++; Debug.Log("[RangeTest] PASS: Exact-multiple range zones"); }
            else { failed++; }
        }

        // The penalty reader in feet (Animate Rope's 10-ft thrown increment, PHB p.199): -2 at exactly 10 ft, -10 at
        // exactly 50 ft, none at 0 or 5 ft, out of range at 55 ft (CMB-298)
        {
            bool feetPass = true;
            int[][] cases =
            {
                new[] { 0, 1, 0, 1 }, new[] { 5, 1, 0, 1 }, new[] { 10, 1, -2, 2 },
                new[] { 45, 1, -8, 5 }, new[] { 50, 1, -10, 5 }, new[] { 55, 0, 0, 6 }
            };
            foreach (int[] c in cases)
            {
                bool wantIn = c[1] == 1;
                bool inRange = RangeCalculator.TryGetRangePenalty(c[0], 10, true, out int penalty, out int band);
                if (inRange != wantIn || (wantIn && penalty != c[2]) || band != c[3])
                {
                    feetPass = false;
                    Debug.LogError($"[RangeTest] FAIL: Rope range {c[0]}ft - inRange={inRange} (exp {wantIn}), penalty={penalty} (exp {c[2]}), band={band} (exp {c[3]})");
                }
            }
            if (feetPass) { passed++; Debug.Log("[RangeTest] PASS: Range penalty in feet (Animate Rope)"); }
            else { failed++; }
        }

        // Test 27: IsWithinMaxRange for thrown vs projectile
        {
            bool rangePass = true;
            // Javelin (30 ft increment, thrown): max = 150 ft
            if (!RangeCalculator.IsWithinMaxRange(150, 30, true))
            { rangePass = false; Debug.LogError("[RangeTest] FAIL: Javelin should be in range at 150 ft"); }
            if (RangeCalculator.IsWithinMaxRange(151, 30, true))
            { rangePass = false; Debug.LogError("[RangeTest] FAIL: Javelin should be out of range at 151 ft"); }
            // Longbow (100 ft increment, projectile): max = 1000 ft
            if (!RangeCalculator.IsWithinMaxRange(1000, 100, false))
            { rangePass = false; Debug.LogError("[RangeTest] FAIL: Longbow should be in range at 1000 ft"); }
            if (RangeCalculator.IsWithinMaxRange(1001, 100, false))
            { rangePass = false; Debug.LogError("[RangeTest] FAIL: Longbow should be out of range at 1001 ft"); }

            if (rangePass) { passed++; Debug.Log("[RangeTest] PASS: IsWithinMaxRange thrown vs projectile"); }
            else { failed++; }
        }

        // Test 28: GetMaxRangeFeet for thrown vs projectile
        {
            bool maxPass = true;
            if (RangeCalculator.GetMaxRangeFeet(30, true) != 150)
            { maxPass = false; Debug.LogError("[RangeTest] FAIL: Javelin max range should be 150 ft"); }
            if (RangeCalculator.GetMaxRangeFeet(30, false) != 300)
            { maxPass = false; Debug.LogError("[RangeTest] FAIL: Projectile 30ft inc max range should be 300 ft"); }
            if (RangeCalculator.GetMaxRangeFeet(100, false) != 1000)
            { maxPass = false; Debug.LogError("[RangeTest] FAIL: Longbow max range should be 1000 ft"); }
            if (RangeCalculator.GetMaxRangeFeet(10, true) != 50)
            { maxPass = false; Debug.LogError("[RangeTest] FAIL: Dagger max range should be 50 ft"); }

            if (maxPass) { passed++; Debug.Log("[RangeTest] PASS: GetMaxRangeFeet thrown vs projectile"); }
            else { failed++; }
        }

        Debug.Log($"[RangeTest] === RESULTS: {passed} passed, {failed} failed ===");
    }

    private static void AssertTest(string name, int sqDist, int rangeInc, bool isThrown, int expectedInc, int expectedPenalty, bool expectedInRange, ref int passed, ref int failed)
    {
        RangeInfo info = RangeCalculator.GetRangeInfo(sqDist, rangeInc, isThrown);
        bool pass = info.IncrementNumber == expectedInc && info.Penalty == expectedPenalty && info.IsInRange == expectedInRange;
        if (pass)
        {
            passed++;
            Debug.Log($"[RangeTest] PASS: {name} - inc={info.IncrementNumber}, penalty={info.Penalty}");
        }
        else
        {
            failed++;
            Debug.LogError($"[RangeTest] FAIL: {name} - got inc={info.IncrementNumber} (exp {expectedInc}), penalty={info.Penalty} (exp {expectedPenalty}), inRange={info.IsInRange} (exp {expectedInRange})");
        }
    }

    private static void AssertOutOfRange(string name, int sqDist, int rangeInc, bool isThrown, ref int passed, ref int failed)
    {
        RangeInfo info = RangeCalculator.GetRangeInfo(sqDist, rangeInc, isThrown);
        if (!info.IsInRange && info.IncrementNumber == 0)
        {
            passed++;
            Debug.Log($"[RangeTest] PASS: {name} - out of range as expected");
        }
        else
        {
            failed++;
            Debug.LogError($"[RangeTest] FAIL: {name} - expected out of range but got inc={info.IncrementNumber}, inRange={info.IsInRange}");
        }
    }
}

}
