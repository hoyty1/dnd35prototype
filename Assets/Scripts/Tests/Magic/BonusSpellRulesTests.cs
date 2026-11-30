using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 3 (SPL-041, CHR-116, CHR-181): BonusSpellRules against PHB Table 1-1 (p.8) for key scores 10-25, the
/// minimum score of 10 + the spell level (PHB p.8 and each class entry), a dash (no slot, no bonus spell: the 1st-level
/// wizard example, PHB p.8) and a 0 entry (the bonus spells alone: PHB p.28, p.44, p.48; DMG p.108), and the bard's
/// known footnote (Table 3-5, PHB p.28). Pure rules: runs in edit or Play mode.
/// </summary>
public static class BonusSpellRulesTests
{
    private static int _passed;
    private static int _failed;

    // PHB Table 1-1, bonus spells of 1st to 9th level for scores 10-25 (none at 0 level for any score).
    private static readonly int[,] TableOneOne =
    {
        //1  2  3  4  5  6  7  8  9
        { 0, 0, 0, 0, 0, 0, 0, 0, 0 }, // 10
        { 0, 0, 0, 0, 0, 0, 0, 0, 0 }, // 11
        { 1, 0, 0, 0, 0, 0, 0, 0, 0 }, // 12
        { 1, 0, 0, 0, 0, 0, 0, 0, 0 }, // 13
        { 1, 1, 0, 0, 0, 0, 0, 0, 0 }, // 14
        { 1, 1, 0, 0, 0, 0, 0, 0, 0 }, // 15
        { 1, 1, 1, 0, 0, 0, 0, 0, 0 }, // 16
        { 1, 1, 1, 0, 0, 0, 0, 0, 0 }, // 17
        { 1, 1, 1, 1, 0, 0, 0, 0, 0 }, // 18
        { 1, 1, 1, 1, 0, 0, 0, 0, 0 }, // 19
        { 2, 1, 1, 1, 1, 0, 0, 0, 0 }, // 20
        { 2, 1, 1, 1, 1, 0, 0, 0, 0 }, // 21
        { 2, 2, 1, 1, 1, 1, 0, 0, 0 }, // 22
        { 2, 2, 1, 1, 1, 1, 0, 0, 0 }, // 23
        { 2, 2, 2, 1, 1, 1, 1, 0, 0 }, // 24
        { 2, 2, 2, 1, 1, 1, 1, 0, 0 }, // 25
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== BONUS SPELL RULES TESTS (batch 15 step 3) ======");

        TestTableOneOne();
        TestMinimumScore();
        TestDashAndZero();
        TestKnownFootnote();

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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

    private static void TestTableOneOne()
    {
        for (int score = 10; score <= 25; score++)
        {
            Assert(BonusSpellRules.BonusSpells(score, 0) == 0, $"Score {score}: no bonus 0-level spell");
            var got = new System.Text.StringBuilder();
            var want = new System.Text.StringBuilder();
            for (int level = 1; level <= 9; level++)
            {
                got.Append(BonusSpellRules.BonusSpells(score, level)).Append(' ');
                want.Append(TableOneOne[score - 10, level - 1]).Append(' ');
            }
            Assert(got.ToString() == want.ToString(), $"Score {score}: bonus spells of 1st-9th level are {want.ToString().Trim()} (PHB Table 1-1)",
                "got " + got.ToString().Trim());
        }
        Assert(BonusSpellRules.Modifier(9) == -1 && BonusSpellRules.Modifier(8) == -1 && BonusSpellRules.Modifier(7) == -2,
            "Modifiers below 10 round down (9 and 8: -1, 7: -2)");
        Assert(BonusSpellRules.BonusSpells(30, 1) == 3, "Score 30 (+10): three bonus 1st-level spells (1 + (10 - 1) / 4)");
    }

    private static void TestMinimumScore()
    {
        Assert(BonusSpellRules.CanUseLevel(10, 0), "Score 10 reaches 0-level spells");
        Assert(!BonusSpellRules.CanUseLevel(9, 0), "Score 9 casts nothing (PHB p.8)");
        Assert(BonusSpellRules.CanUseLevel(11, 1) && !BonusSpellRules.CanUseLevel(10, 1), "1st level needs 11");
        Assert(BonusSpellRules.CanUseLevel(19, 9) && !BonusSpellRules.CanUseLevel(18, 9), "9th level needs 19");
        Assert(!BonusSpellRules.CanUseLevel(CharacterStats.NO_SCORE, 0), "A creature without the score casts nothing");

        Assert(BonusSpellRules.SlotsFor("Wizard", 3, 2, 11) == 0, "A wizard 3 with Int 11 has no 2nd-level slot (PHB p.56)");
        Assert(BonusSpellRules.SlotsFor("Wizard", 3, 1, 11) == 2, "A wizard 3 with Int 11 has 2 1st-level slots");
        Assert(BonusSpellRules.SlotsFor("Wizard", 3, 2, 12) == 1, "A wizard 3 with Int 12 has 1 2nd-level slot");
        Assert(BonusSpellRules.SlotsFor("Wizard", 3, 1, 12) == 3, "A wizard 3 with Int 12 has 3 1st-level slots (one bonus)");
        Assert(BonusSpellRules.SlotsFor("Wizard", 1, 0, 9) == 0, "A wizard with Int 9 has no cantrip slot");
        Assert(BonusSpellRules.SlotsFor("Cleric", 5, 3, 16) == 2, "A cleric 5 with Wis 16 has 2 3rd-level slots before the domain slot");
        Assert(BonusSpellRules.SlotsFor("Druid", 5, 3, 16) == 2, "A druid 5 with Wis 16 has 2 3rd-level slots (SPL-041)");
        Assert(BonusSpellRules.SlotsFor("Sorcerer", 4, 2, 11) == 0, "A sorcerer 4 with Cha 11 has no 2nd-level spell per day");
        Assert(!BonusSpellRules.CanCastLevel("Sorcerer", 4, 2, 11), "A sorcerer 4 with Cha 11 cannot cast 2nd-level spells");
    }

    private static void TestDashAndZero()
    {
        Assert(BonusSpellRules.SlotsFor("Wizard", 1, 2, 18) == 0, "A dash gives no bonus spell: a wizard 1 with Int 18 has no 2nd-level slot (PHB p.8)");
        Assert(BonusSpellRules.SlotsFor("Wizard", 3, 2, 18) == 2, "Once the class table gives the level the bonus spell counts: a wizard 3 with Int 18 has 1 + 1");
        Assert(BonusSpellRules.SlotsFor("Ranger", 3, 1, 18) == 0, "A ranger 3 (dash) has no 1st-level slot");
        Assert(BonusSpellRules.SlotsFor("Ranger", 4, 1, 12) == 1, "A ranger 4 (0 entry) with Wis 12 has its bonus spell (PHB p.48)");
        Assert(BonusSpellRules.SlotsFor("Ranger", 4, 1, 11) == 0, "A ranger 4 with Wis 11 has no 1st-level slot");
        Assert(BonusSpellRules.CanCastLevel("Ranger", 4, 1, 11), "A ranger 4 with Wis 11 has the level open (a 0 entry, no dash)");
        Assert(!BonusSpellRules.CanCastLevel("Ranger", 4, 1, 10), "A ranger 4 with Wis 10 cannot cast 1st-level spells");
        Assert(BonusSpellRules.SlotsFor("Paladin", 8, 2, 14) == 1, "A paladin 8 (0 entry at 2nd) with Wis 14 has a 2nd-level bonus spell");
        Assert(BonusSpellRules.SlotsFor("Bard", 2, 1, 12) == 1, "A bard 2 (0 entry) with Cha 12 has one 1st-level spell per day (CHR-181)");
        Assert(BonusSpellRules.SlotsFor("Bard", 2, 1, 11) == 0, "A bard 2 with Cha 11 has no 1st-level spell per day");
        Assert(BonusSpellRules.SlotsFor("Bard", 1, 1, 18) == 0, "A bard 1 (dash) has no 1st-level spell per day");
        Assert(BonusSpellRules.SlotsFor("Adept", 4, 2, 14) == 1, "An adept 4 (0 entry) with Wis 14 has a 2nd-level bonus spell (DMG p.108)");
        Assert(BonusSpellRules.SlotsFor("Fighter", 5, 1, 18) == 0, "A class with no table has no slot");
    }

    private static void TestKnownFootnote()
    {
        Assert(BonusSpellRules.KnownFor("Bard", 2, 1, 11) == 0, "A bard 2 with Cha 11 knows no 1st-level spell (Table 3-5 footnote)");
        Assert(BonusSpellRules.KnownFor("Bard", 2, 1, 12) == 2, "A bard 2 with Cha 12 knows 2 1st-level spells");
        Assert(BonusSpellRules.KnownFor("Bard", 3, 1, 11) == 3, "A bard 3 with Cha 11 knows 3 (its spells per day are 1)");
        Assert(BonusSpellRules.KnownFor("Bard", 4, 2, 14) == 2 && BonusSpellRules.KnownFor("Bard", 4, 2, 13) == 0,
            "A bard 4 knows 2nd-level spells only with Cha 14 or more");
        Assert(BonusSpellRules.KnownFor("Sorcerer", 4, 2, 11) == 0, "A sorcerer 4 with Cha 11 learns no 2nd-level spell (PHB p.54)");
        Assert(BonusSpellRules.KnownFor("Sorcerer", 4, 2, 12) == 1, "A sorcerer 4 with Cha 12 knows 1 2nd-level spell");
        Assert(BonusSpellRules.KnownFor("Sorcerer", 1, 0, 10) == 4, "A sorcerer 1 with Cha 10 knows 4 cantrips");
        Assert(BonusSpellRules.KnownFor("Sorcerer", 1, 0, 9) == 0, "A sorcerer 1 with Cha 9 knows no spell");
        Assert(BonusSpellRules.KnownFor("Wizard", 5, 1, 18) == 0, "A prepared caster has no spells-known count");
    }
}
}
