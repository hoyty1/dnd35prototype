using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
    /// <summary>
    /// Regression checks for Gust of Wind spell definition and core targeting/condition rules.
    /// Run with GustOfWindRulesTests.RunAll().
    /// </summary>
    public static class GustOfWindRulesTests
    {
        private static int _passed;
        private static int _failed;

        public static void RunAll()
        {
            _passed = 0;
            _failed = 0;

            Debug.Log("====== GUST OF WIND RULES TESTS ======");

            SpellDatabase.Init();

            TestSpellDefinition();
            TestCheckedConditionRepresentsBlockedMovement();
            TestLineTargetingUsesClickedEndpoint();
            TestFlyingBlowbackBySize();

            Debug.Log($"====== Gust of Wind Rules Results: {_passed} passed, {_failed} failed ======");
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

        private static void TestSpellDefinition()
        {
            SpellData spell = SpellDatabase.GetSpell(SpellNames.GUST_OF_WIND);
            Assert(spell != null, "Gust of Wind spell exists");
            if (spell == null)
                return;

            Assert(spell.SpellLevel == 2, "Gust of Wind is level 2");
            Assert(spell.TargetType == SpellTargetType.Area && spell.AoEShapeType == AoEShape.Line,
                "Gust of Wind is a line area spell",
                $"targetType={spell.TargetType}, shape={spell.AoEShapeType}");
            Assert(spell.AoESizeSquares == 12 && spell.RangeSquares == 12,
                "Gust of Wind range/line length is 60 ft (12 squares)",
                $"range={spell.RangeSquares}, line={spell.AoESizeSquares}");
            Assert(spell.AllowsSavingThrow && string.Equals(spell.SavingThrowType, "Fortitude", StringComparison.OrdinalIgnoreCase),
                "Gust of Wind uses Fortitude save");
            Assert(spell.SpellResistanceApplies, "Gust of Wind allows spell resistance");
            Assert((spell.Descriptors & SpellDescriptor.Air) != 0, "Gust of Wind is Evocation [Air] (PHB p.238; SPL-252)",
                $"descriptors={spell.Descriptors}");

            var classes = new HashSet<string>(spell.ClassList ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            Assert(classes.Contains("Wizard") && classes.Contains("Sorcerer") && classes.Contains("Druid"),
                "Gust of Wind is available to Wizard, Sorcerer, and Druid",
                $"classes=[{string.Join(", ", classes)}]");
        }

        private static void TestCheckedConditionRepresentsBlockedMovement()
        {
            ConditionDefinition checkedDef = ConditionRules.GetDefinition(CombatConditionType.Checked);
            Assert(checkedDef != null, "Checked condition definition exists");
            if (checkedDef == null)
                return;

            Assert(checkedDef.PreventsMovement,
                "Checked condition blocks movement for Gust of Wind medium-target handling");
            Assert(Mathf.Approximately(checkedDef.MovementMultiplier, 0f),
                "Checked condition movement multiplier is 0");
        }

        private static void TestLineTargetingUsesClickedEndpoint()
        {
            GameObject gridObj = null;
            try
            {
                gridObj = new GameObject("GustOfWindRulesTests_Grid");
                SquareGrid grid = gridObj.AddComponent<SquareGrid>();
                grid.Width = 35;
                grid.Height = 35;
                grid.GenerateGrid();

                // A 60-ft. line starts at the corner of the caster's square nearest the intersection aimed at (the clicked
                // square's north-east corner), runs through it and extends to its full length (PHB p.176).
                Vector2Int caster = new Vector2Int(12, 12);
                Vector2Int endpoint = new Vector2Int(20, 13);
                bool aimed = AoESystem.TryAimLine(caster, 1, new Vector2(endpoint.x, endpoint.y), 12, grid,
                    out GridIntersection start, out HashSet<Vector2Int> lineCells);

                Assert(aimed && start == new GridIntersection(13, 13),
                    "Line starts at the caster's corner nearest the aimed square", $"aimed={aimed} start={start}");
                Assert(lineCells.Contains(endpoint),
                    "Line targeting includes clicked endpoint cell");
                Assert(!lineCells.Contains(caster),
                    "Line never covers the caster's own square");

                int furthestCount = 0;
                foreach (Vector2Int cell in lineCells)
                    furthestCount = Mathf.Max(furthestCount, AoESystem.CountToFarCorner(start, cell));
                Assert(furthestCount == 12,
                    "Line targeting extends to the full 60-ft length from trajectory",
                    $"furthestCount={furthestCount}");

                bool hasCellsBeyondClickedPoint = false;
                foreach (Vector2Int cell in lineCells)
                {
                    if (cell.x > endpoint.x)
                    {
                        hasCellsBeyondClickedPoint = true;
                        break;
                    }
                }
                Assert(hasCellsBeyondClickedPoint,
                    "Line targeting affects cells beyond the clicked square when endpoint is closer than 60 ft");

                // Aimed 10 ft. east along the grid line it still covers its full 60 ft., the rows on both sides (PHB p.176).
                HashSet<Vector2Int> farCells = AoESystem.GetLineCells(new GridIntersection(13, 13), new GridIntersection(15, 13).GridPoint, 12, grid);
                bool bothRows = true;
                foreach (Vector2Int cell in farCells)
                    bothRows &= (cell.y == 12 || cell.y == 13) && cell.x >= 13 && cell.x <= 24;
                Assert(farCells.Count == 24 && bothRows,
                    "A line along a grid line covers its full 60 ft. on both sides (24 squares)", $"count={farCells.Count}");

                Assert(!AoESystem.TryAimLine(caster, 1, new Vector2(12.2f, 11.9f), 12, grid, out _, out _),
                    "A line cannot be aimed at a point inside the caster's square");
            }
            finally
            {
                if (gridObj != null)
                    UnityEngine.Object.DestroyImmediate(gridObj);
            }
        }

        /// <summary>
        /// A flier that fails its save is blown back by its size (PHB p.238; SPL-252, batch 16 step 2): Tiny or smaller
        /// 2d6 x 10 ft. and 2d6 nonlethal, Small 1d6 x 10 ft., Medium 1d6 x 5 ft., Large or larger moves normally.
        /// </summary>
        private static void TestFlyingBlowbackBySize()
        {
            bool tiny = GustOfWindEffect.FlyingBlowback(SizeCategory.Tiny, out SpellDice tinyDice, out int tinyFeet, out bool tinyBattered);
            Assert(tiny && tinyDice.Count == 2 && tinyDice.Sides == 6 && tinyFeet == 10 && tinyBattered,
                "A Tiny flier is blown back 2d6 x 10 ft. and battered for 2d6 nonlethal",
                $"{tinyDice.Count}d{tinyDice.Sides} x{tinyFeet} battered={tinyBattered}");
            bool fine = GustOfWindEffect.FlyingBlowback(SizeCategory.Fine, out SpellDice fineDice, out int fineFeet, out bool fineBattered);
            Assert(fine && fineDice.Count == 2 && fineFeet == 10 && fineBattered, "A Fine flier counts as Tiny or smaller");
            bool small = GustOfWindEffect.FlyingBlowback(SizeCategory.Small, out SpellDice smallDice, out int smallFeet, out bool smallBattered);
            Assert(small && smallDice.Count == 1 && smallDice.Sides == 6 && smallFeet == 10 && !smallBattered,
                "A Small flier is blown back 1d6 x 10 ft. and takes no damage",
                $"{smallDice.Count}d{smallDice.Sides} x{smallFeet} battered={smallBattered}");
            bool medium = GustOfWindEffect.FlyingBlowback(SizeCategory.Medium, out SpellDice mediumDice, out int mediumFeet, out bool mediumBattered);
            Assert(medium && mediumDice.Count == 1 && mediumDice.Sides == 6 && mediumFeet == 5 && !mediumBattered,
                "A Medium flier is blown back 1d6 x 5 ft. and takes no damage",
                $"{mediumDice.Count}d{mediumDice.Sides} x{mediumFeet} battered={mediumBattered}");
            Assert(!GustOfWindEffect.FlyingBlowback(SizeCategory.Large, out _, out _, out _)
                   && !GustOfWindEffect.FlyingBlowback(SizeCategory.Huge, out _, out _, out _),
                "A Large or larger flier moves normally");
        }
    }
}
