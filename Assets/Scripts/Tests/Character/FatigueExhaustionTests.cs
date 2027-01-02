using Tests.Utilities;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// Runtime checks for D&D 3.5 fatigue/exhaustion behavior.
/// Run via FatigueExhaustionTests.RunAll().
/// </summary>
public static class FatigueExhaustionTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== FATIGUE / EXHAUSTION TESTS ======");

        RaceDatabase.Init();

        TestFatiguedAppliesMinusTwoStrengthAndDexterity();
        TestExhaustedAppliesMinusSixAndHalfSpeed();
        TestApplyingFatigueWhileFatiguedEscalatesToExhausted();
        TestRestRecoveryFromExhaustedToFatiguedToClear();

        Debug.Log($"====== Fatigue/Exhaustion Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterStats MakeChar(string name, int str = 16, int dex = 14)
    {
        return new CharacterStats(name, 5, "Fighter",
            str, dex, 14, 10, 10, 10,
            5, 0, 0,
            8, 1, 0,
            6, 1, 40,
            "Human");
    }

    private static void TestFatiguedAppliesMinusTwoStrengthAndDexterity()
    {
        CharacterStats stats = MakeChar("FatigueTarget", str: 16, dex: 14);

        int baseStrMod = CharacterStats.GetModifier(stats.STR);
        int baseDexMod = CharacterStats.GetModifier(stats.DEX);

        stats.ApplyCondition(CombatConditionType.Fatigued, 5, "Test");

        Assert(stats.IsFatiguedOrExhausted && !stats.IsExhaustedState,
            "Fatigued condition sets fatigued state without exhausted state");
        Assert(stats.STRMod == baseStrMod - 1,
            "Fatigued applies -2 STR (modifier drops by 1)",
            $"expected {baseStrMod - 1}, got {stats.STRMod}");
        Assert(stats.DEXMod == baseDexMod - 1,
            "Fatigued applies -2 DEX (modifier drops by 1)",
            $"expected {baseDexMod - 1}, got {stats.DEXMod}");
        Assert(!stats.CanCharge && !stats.CanRun,
            "Fatigued blocks charge and run");
        // DMG p.301: only the Strength and Dexterity penalties; no extra attack, AC, skill or check term (CMB-066).
        Assert(stats.ConditionAttackPenalty == 0 && stats.ConditionACPenalty == 0
               && stats.ConditionAbilityCheckModifier == 0,
            "Fatigued adds no attack, AC or ability check term beyond the ability penalties (CMB-066)",
            $"attack {stats.ConditionAttackPenalty}, AC {stats.ConditionACPenalty}, check {stats.ConditionAbilityCheckModifier}");
        ConditionDefinition row = ConditionRules.GetDefinition(CombatConditionType.Fatigued);
        Assert(row.AttackModifier == 0 && row.ArmorClassModifier == 0 && row.SkillCheckModifier == 0 && row.AbilityCheckModifier == 0,
            "Fatigued row has no attack, AC, skill or check modifier (DMG p.301)");
    }

    private static void TestExhaustedAppliesMinusSixAndHalfSpeed()
    {
        CharacterStats stats = MakeChar("ExhaustedTarget", str: 16, dex: 14);

        int baseSpeedFeet = stats.EffectiveSpeedFeet;

        stats.ApplyCondition(CombatConditionType.Exhausted, 5, "Test");

        Assert(stats.IsExhaustedState,
            "Exhausted condition sets exhausted state");
        Assert(stats.STRMod == CharacterStats.GetModifier(stats.STR - 6),
            "Exhausted applies -6 STR");
        Assert(stats.DEXMod == CharacterStats.GetModifier(stats.DEX - 6),
            "Exhausted applies -6 DEX");
        Assert(stats.EffectiveSpeedFeet == baseSpeedFeet / 2,
            "Exhausted halves movement speed",
            $"expected {baseSpeedFeet / 2}, got {stats.EffectiveSpeedFeet}");
        Assert(!stats.CanCharge && !stats.CanRun,
            "Exhausted blocks charge and run");
        // DMG p.301: only the Strength and Dexterity penalties and half speed (CMB-066).
        Assert(stats.ConditionAttackPenalty == 0 && stats.ConditionACPenalty == 0
               && stats.ConditionAbilityCheckModifier == 0,
            "Exhausted adds no attack, AC or ability check term beyond the ability penalties (CMB-066)",
            $"attack {stats.ConditionAttackPenalty}, AC {stats.ConditionACPenalty}, check {stats.ConditionAbilityCheckModifier}");
        ConditionDefinition row = ConditionRules.GetDefinition(CombatConditionType.Exhausted);
        Assert(row.AttackModifier == 0 && row.ArmorClassModifier == 0 && row.SkillCheckModifier == 0 && row.AbilityCheckModifier == 0,
            "Exhausted row has no attack, AC, skill or check modifier (DMG p.301)");
    }

    private static void TestApplyingFatigueWhileFatiguedEscalatesToExhausted()
    {
        CharacterStats stats = MakeChar("EscalationTarget", str: 16, dex: 14);

        stats.ApplyCondition(CombatConditionType.Fatigued, 3, "First");
        stats.ApplyCondition(CombatConditionType.Fatigued, 3, "Second");

        Assert(stats.IsExhaustedState,
            "Second fatigued application escalates to exhausted");
        Assert(!stats.HasFatiguedCondition,
            "Exhausted supersedes fatigued condition");
    }

    private static void TestRestRecoveryFromExhaustedToFatiguedToClear()
    {
        CharacterController target = TestHelpers.CreateCharacter("RestTarget");
        try
        {
            CharacterStats stats = target.Stats;
            stats.ApplyCondition(CombatConditionType.Exhausted, -1, "Test");

            RestRules.AfterHours(target, 1);
            Assert(!stats.IsExhaustedState && stats.IsFatiguedState,
                "1 hour rest converts exhausted to fatigued");

            stats.IsFatigued = true; // what a rage leaves is the same fatigue
            for (int hour = 2; hour < RestRules.NightHours; hour++)
                RestRules.AfterHours(target, hour);
            Assert(stats.IsFatiguedState && stats.IsFatigued,
                "7 hours leave it");

            RestRules.AfterHours(target, RestRules.NightHours);
            Assert(!stats.IsFatiguedState && !stats.IsExhaustedState && !stats.IsFatigued,
                "8 hours complete rest clears fatigued state");
        }
        finally
        {
            TestHelpers.DestroyCharacters(target);
        }
    }
}

}
