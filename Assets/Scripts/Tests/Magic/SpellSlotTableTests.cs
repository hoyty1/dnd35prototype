using System.Collections.Generic;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 3 (SPL-041, CHR-129, CHR-181): golden rows of SpellSlotTables, every casting class at class levels 1-8
/// and 20, read from the books on 2026-11-30: PHB Table 3-18 (wizard), Tables 3-6 and 3-8 (cleric and druid: the same
/// numbers), Tables 3-16 and 3-17 (sorcerer per day and known), Tables 3-4 and 3-5 (bard per day, its 0 entries, and
/// known), the paladin and ranger tables 3-12 and 3-13 (no orisons, 0 at 4th-5th) and DMG Table 4-2 (adept). A row lists spell levels 0 up, "-" for a dash, trailing
/// dashes dropped. Pure data: runs in edit or Play mode.
/// </summary>
public static class SpellSlotTableTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SPELL SLOT TABLE TESTS (batch 15 step 3) ======");

        TestPerDay("Wizard", new Dictionary<int, string>
        {
            { 1, "3 1" }, { 2, "4 2" }, { 3, "4 2 1" }, { 4, "4 3 2" }, { 5, "4 3 2 1" }, { 6, "4 3 3 2" },
            { 7, "4 4 3 2 1" }, { 8, "4 4 3 3 2" }, { 20, "4 4 4 4 4 4 4 4 4 4" },
        });
        var clericDruid = new Dictionary<int, string>
        {
            { 1, "3 1" }, { 2, "4 2" }, { 3, "4 2 1" }, { 4, "5 3 2" }, { 5, "5 3 2 1" }, { 6, "5 3 3 2" },
            { 7, "6 4 3 2 1" }, { 8, "6 4 3 3 2" }, { 20, "6 5 5 5 5 5 4 4 4 4" },
        };
        TestPerDay("Cleric", clericDruid);
        TestPerDay("Druid", clericDruid);
        TestPerDay("Sorcerer", new Dictionary<int, string>
        {
            { 1, "5 3" }, { 2, "6 4" }, { 3, "6 5" }, { 4, "6 6 3" }, { 5, "6 6 4" }, { 6, "6 6 5 3" },
            { 7, "6 6 6 4" }, { 8, "6 6 6 5 3" }, { 20, "6 6 6 6 6 6 6 6 6 6" },
        });
        TestKnown("Sorcerer", new Dictionary<int, string>
        {
            { 1, "4 2" }, { 2, "5 2" }, { 3, "5 3" }, { 4, "6 3 1" }, { 5, "6 4 2" }, { 6, "7 4 2 1" },
            { 7, "7 5 3 2" }, { 8, "8 5 3 2 1" }, { 20, "9 5 5 4 4 4 3 3 3 3" },
        });
        TestPerDay("Bard", new Dictionary<int, string>
        {
            { 1, "2" }, { 2, "3 0" }, { 3, "3 1" }, { 4, "3 2 0" }, { 5, "3 3 1" }, { 6, "3 3 2" },
            { 7, "3 3 2 0" }, { 8, "3 3 3 1" }, { 20, "4 4 4 4 4 4 4" },
        });
        TestKnown("Bard", new Dictionary<int, string>
        {
            { 1, "4" }, { 2, "5 2" }, { 3, "6 3" }, { 4, "6 3 2" }, { 5, "6 4 3" }, { 6, "6 4 3" },
            { 7, "6 4 4 2" }, { 8, "6 4 4 3" }, { 20, "6 5 5 5 5 5 4" },
        });
        var partial = new Dictionary<int, string>
        {
            { 1, "" }, { 2, "" }, { 3, "" }, { 4, "- 0" }, { 5, "- 0" }, { 6, "- 1" }, { 7, "- 1" }, { 8, "- 1 0" },
            { 20, "- 3 3 3 3" },
        };
        TestPerDay("Paladin", partial);
        TestPerDay("Ranger", partial);
        TestPerDay("Adept", new Dictionary<int, string>
        {
            { 1, "3 1" }, { 2, "3 1" }, { 3, "3 2" }, { 4, "3 2 0" }, { 5, "3 2 1" }, { 6, "3 2 1" },
            { 7, "3 3 2" }, { 8, "3 3 2 0" }, { 20, "3 3 3 3 3 2" },
        });

        TestShape();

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

    private static string Row(System.Func<int, int> entry)
    {
        var cells = new List<string>();
        for (int l = 0; l <= SpellSlotTables.MaxSpellLevel; l++)
        {
            int v = entry(l);
            cells.Add(v == SpellSlotTables.Dash ? "-" : v.ToString());
        }
        while (cells.Count > 0 && cells[cells.Count - 1] == "-")
            cells.RemoveAt(cells.Count - 1);
        return string.Join(" ", cells);
    }

    private static void TestPerDay(string cls, Dictionary<int, string> rows)
    {
        Assert(SpellSlotTables.HasTable(cls), $"{cls} has a spells-per-day table");
        foreach (KeyValuePair<int, string> row in rows)
        {
            string got = Row(l => SpellSlotTables.PerDay(cls, row.Key, l));
            Assert(got == row.Value, $"{cls} {row.Key} spells per day are '{row.Value}'", $"got '{got}'");
        }
    }

    private static void TestKnown(string cls, Dictionary<int, string> rows)
    {
        Assert(SpellSlotTables.HasKnownTable(cls), $"{cls} has a spells-known table");
        foreach (KeyValuePair<int, string> row in rows)
        {
            string got = Row(l => SpellSlotTables.Known(cls, row.Key, l));
            Assert(got == row.Value, $"{cls} {row.Key} spells known are '{row.Value}'", $"got '{got}'");
        }
    }

    private static void TestShape()
    {
        Assert(!SpellSlotTables.HasTable("Fighter"), "A fighter has no spells-per-day table");
        Assert(SpellSlotTables.PerDay("Fighter", 5, 1) == SpellSlotTables.Dash, "A class with no table reads a dash");
        Assert(!SpellSlotTables.HasKnownTable("Wizard"), "A prepared caster has no spells-known table");
        Assert(SpellSlotTables.PerDay("wizard", 3, 2) == 1, "Class names are matched in any case");
        Assert(SpellSlotTables.PerDay("Wizard", 0, 0) == SpellSlotTables.Dash, "Class level 0 reads a dash");
        Assert(SpellSlotTables.PerDay("Wizard", 25, 9) == 4, "A class level above 20 reads the 20th-level row");
        Assert(SpellSlotTables.PerDay("Wizard", 5, 10) == SpellSlotTables.Dash, "Spell level 10 reads a dash");
        Assert(SpellSlotTables.HighestSpellLevel("Wizard", 1) == 1, "A wizard 1's highest spell level is 1st");
        Assert(SpellSlotTables.HighestSpellLevel("Druid", 5) == 3, "A druid 5's highest spell level is 3rd (SPL-041)");
        Assert(SpellSlotTables.HighestSpellLevel("Ranger", 3) == -1, "A ranger 3 has no spell level");
        Assert(SpellSlotTables.HighestSpellLevel("Ranger", 4) == 1, "A ranger 4 has 1st-level spells (a 0 entry, PHB p.48)");
        Assert(SpellSlotTables.HighestSpellLevel("Bard", 4) == 2, "A bard 4 has 2nd-level spells (a 0 entry, PHB p.28)");
        Assert(SpellSlotTables.MaxSpellLevelFor("Paladin") == 4, "A paladin's spells reach 4th level");
        Assert(SpellSlotTables.MaxSpellLevelFor("Bard") == 6, "A bard's spells reach 6th level");
        Assert(SpellSlotTables.MaxSpellLevelFor("Adept") == 5, "An adept's spells reach 5th level");
        Assert(SpellSlotTables.MaxSpellLevelFor("Cleric") == 9, "A cleric's spells reach 9th level");
        foreach (CasterClassInfo info in CasterClassRegistry.All)
            Assert(SpellSlotTables.HasTable(info.ClassName), $"The casting class {info.ClassName} has a table");
    }
}
}
