using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 18 review (R16 of docs/designs/npc_spellcasting_batch15.md; SPL-136): InsectPlagueRules, the one rule
/// the Insect Plague handler (GameManager.TryResolveInsectPlagueSpell) reads for every caster. SwarmCount: one locust
/// swarm per three caster levels, at least one, at most six (PHB p.244). SwarmSquares: the aimed square first, then the
/// open squares next to one already taken (diagonals included), squares the caster's side holds last, nearest the aimed
/// square first, ties by row then column; fewer squares when the open ones run out, none when the aimed square is not
/// open; always contiguous (PHB p.244). Synthetic open and held predicates: no grid, no GameManager. Either mode.
/// </summary>
public static class InsectPlagueRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== INSECT PLAGUE RULES TESTS (batch 15 step 18) ======");

        TestSwarmCount();
        TestStationarySpell();
        TestOpenField();
        TestCasterSideHeld();
        TestRefusedAndShort();
        TestContiguity();

        Debug.Log($"====== Insect Plague Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static string Show(List<Vector2Int> squares)
    {
        var parts = new List<string>();
        foreach (Vector2Int s in squares)
            parts.Add("(" + s.x + "," + s.y + ")");
        return string.Join(" ", parts);
    }

    private static void TestSwarmCount()
    {
        Assert(InsectPlagueRules.SwarmCount(1) == 1 && InsectPlagueRules.SwarmCount(2) == 1, "Caster level 1-2 still summons one swarm (at least one)");
        Assert(InsectPlagueRules.SwarmCount(9) == 3, "Caster level 9 summons three swarms (one per three levels, PHB p.244)");
        Assert(InsectPlagueRules.SwarmCount(11) == 3 && InsectPlagueRules.SwarmCount(12) == 4, "Partial thirds round down (11: 3, 12: 4)");
        Assert(InsectPlagueRules.SwarmCount(18) == 6 && InsectPlagueRules.SwarmCount(30) == InsectPlagueRules.MaxSwarms,
            "Caster level 18 and above summon six, the maximum (PHB p.244)");
    }

    private static void TestStationarySpell()
    {
        Assert(InsectPlagueRules.IsStationarySwarmSpell(SpellNames.INSECT_PLAGUE), "Insect Plague's swarms are stationary (PHB p.244)");
        Assert(!InsectPlagueRules.IsStationarySwarmSpell(SpellNames.SUMMON_SWARM) && !InsectPlagueRules.IsStationarySwarmSpell(null),
            "Summon Swarm's swarm and no spell are not");
    }

    /// <summary>On an open field the cluster grows from the aimed square: lower row first, then lower column, among the nearest.</summary>
    private static void TestOpenField()
    {
        var aimed = new Vector2Int(5, 5);
        List<Vector2Int> three = InsectPlagueRules.SwarmSquares(aimed, 3, _ => true, _ => false);
        Assert(Show(three) == "(5,5) (5,4) (4,5)", "Open field, 3 swarms: the aimed square, then the nearest by row then column", Show(three));

        List<Vector2Int> six = InsectPlagueRules.SwarmSquares(aimed, 6, _ => true, _ => false);
        Assert(six.Count == 6 && new HashSet<Vector2Int>(six).Count == 6 && InsectPlagueRules.AreContiguous(six),
            "Open field, 6 swarms: six distinct contiguous squares", Show(six));
        Assert(Show(six) == "(5,5) (5,4) (4,5) (6,5) (5,6) (4,4)", "Open field, 6 swarms: the four orthogonal neighbours, then the nearest diagonal by row then column", Show(six));
        Assert(InsectPlagueRules.SwarmSquares(aimed, 0, _ => true, _ => false).Count == 0, "No swarm, no square");
    }

    /// <summary>Squares the caster's side holds come last, but still count when nothing else is open.</summary>
    private static void TestCasterSideHeld()
    {
        var aimed = new Vector2Int(5, 5);
        var ally = new Vector2Int(5, 4);
        List<Vector2Int> squares = InsectPlagueRules.SwarmSquares(aimed, 3, _ => true, sq => sq == ally);
        Assert(Show(squares) == "(5,5) (4,5) (6,5)", "An ally's square is skipped while other squares are open", Show(squares));

        List<Vector2Int> allHeld = InsectPlagueRules.SwarmSquares(aimed, 3, _ => true, sq => sq != aimed);
        Assert(Show(allHeld) == "(5,5) (5,4) (4,5)", "When every neighbour is the caster's side's, the nearest held squares are taken by row then column", Show(allHeld));
    }

    private static void TestRefusedAndShort()
    {
        var aimed = new Vector2Int(5, 5);
        Assert(InsectPlagueRules.SwarmSquares(aimed, 3, sq => sq != aimed, _ => false).Count == 0, "A refused aimed square gives no square");

        var open = new HashSet<Vector2Int> { aimed, new Vector2Int(6, 5) };
        List<Vector2Int> two = InsectPlagueRules.SwarmSquares(aimed, 3, open.Contains, _ => false);
        Assert(Show(two) == "(5,5) (6,5)", "Fewer squares than swarms when the open squares run out", Show(two));

        var island = new HashSet<Vector2Int> { aimed, new Vector2Int(8, 5) };
        List<Vector2Int> cut = InsectPlagueRules.SwarmSquares(aimed, 2, island.Contains, _ => false);
        Assert(Show(cut) == "(5,5)", "An open square not adjacent to the cluster is never taken (contiguous only)", Show(cut));

        var diagonal = new HashSet<Vector2Int> { aimed, new Vector2Int(6, 6), new Vector2Int(7, 7) };
        List<Vector2Int> chain = InsectPlagueRules.SwarmSquares(aimed, 3, diagonal.Contains, _ => false);
        Assert(Show(chain) == "(5,5) (6,6) (7,7)" && InsectPlagueRules.AreContiguous(chain), "Diagonal neighbours are adjacent (a diagonal chain)", Show(chain));
    }

    private static void TestContiguity()
    {
        Assert(InsectPlagueRules.AreContiguous(new List<Vector2Int> { new Vector2Int(0, 0) }), "One square is contiguous");
        Assert(!InsectPlagueRules.AreContiguous(new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(2, 0) }), "Two squares a square apart are not");
        Assert(!InsectPlagueRules.AreContiguous(new List<Vector2Int>()) && !InsectPlagueRules.AreContiguous(null), "No square is not contiguous");
    }
}
}
