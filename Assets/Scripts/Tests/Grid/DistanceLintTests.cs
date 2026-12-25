#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Tests.Grid
{
/// <summary>
/// Batch 16 step 4 (docs/designs/mm_specials_batch16.md step 4 item 4, finding F21): distance in the rules code runs through
/// the grid's primitives, so a height reaches every rule (delegated RAW reading DR10). The primitives are
/// SquareGridUtils (GetDistance, GetChebyshevDistance, MinDistanceBetween), VerticalGeometry (the vertical term,
/// SpaceDistanceSquares, AnchorDistanceSquares, AnchorToCellDistanceSquares) and the creature measures on
/// CharacterController (GetMinimumDistanceToTarget, GetMinimumDistanceToTargetFrom, GetMinimumDistanceToCell,
/// GetMinimumHorizontalDistanceToCell). The lint fails on new hand-rolled distance math in rules code:
/// <list type="bullet">
/// <item>a hand-rolled coordinate difference, <c>Mathf.Abs(a.x - b.x)</c> (or <c>Math.Abs</c>);</item>
/// <item>a grid distance with a creature's anchor square as an argument, <c>SquareGridUtils.GetDistance(a.GridPosition,
/// b.GridPosition)</c>, <c>GetDistance(stepCell, foe.GridPosition)</c> (or the Chebyshev count), which ignores the height
/// and, between two creatures, the footprint;</item>
/// <item><c>Vector2.Distance</c> or <c>Vector2Int.Distance</c> with a creature's anchor square (the Euclidean count);</item>
/// <item><c>IsAdjacent</c> with a creature's anchor square (2D adjacency).</item>
/// </list>
/// It scans every .cs file under Assets/Scripts but Tests/, UI/ (presentation) and the primitives' own files
/// (Grid/SquareGridUtils.cs, Grid/VerticalGeometry.cs, Grid/SquareGrid.cs: the A* heuristic), ignoring comments and strings.
/// The sites left on the day the lint was written are counted per file in <see cref="Allowed"/>, each with the reason it
/// stays (the AI's own estimates, which batch 16 step 8 gives heights, the compulsion moves' 2D destination choices, moves
/// and placements on the ground, cell targets and areas, which batch 16 steps 5 and 7 give heights): a file over its count
/// fails (new hand-rolled math), and a file under its count fails too, so the count is lowered when a site moves onto the
/// primitives and cannot hide a new one. It is a ratchet on these textual forms, not a full guarantee: a difference held
/// in a local (<c>int dx = a.x - b.x;</c>), a call with nested parentheses in its arguments or a distance through another
/// helper is not seen. Either mode (reads the source files).
/// </summary>
public static class DistanceLintTests
{
    private static int _passed;
    private static int _failed;

    private static readonly HashSet<string> SkippedTopFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Tests", "UI", "Editor" };
    private static readonly HashSet<string> SkippedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "SquareGridUtils.cs", "VerticalGeometry.cs", "SquareGrid.cs"
    };

    /// <summary>
    /// The hand-rolled sites left at batch 16 step 4 (2026-12-02), by path under Assets/Scripts, with the reason each stays.
    /// </summary>
    private static readonly Dictionary<string, int> Allowed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        // The AI's own estimates and preferences (anchor counts for target and position scoring); every attack the AI
        // declares is checked by the 3D legality (AttackLegality, AiAttackGuard). Batch 16 step 8 (DC10) gives the AI heights.
        { "AI/AIProfile.cs", 3 },
        { "AI/AISpellcastingStrategist.cs", 3 },
        { "AI/Profiles/AnimalAIProfile.cs", 2 },
        { "AI/Profiles/DragonAIProfile.cs", 2 },
        { "AI/Profiles/LichAIProfile.cs", 2 },
        { "AI/Profiles/SwarmAI.cs", 2 }, // 3 until batch 17 step 6b (the nearest prey, where it was noticed)
        { "AI/Profiles/UndeadBruteAIProfile.cs", 2 },
        { "AI/Profiles/UndeadIncorporealAIProfile.cs", 2 },
        { "AI/Profiles/UndeadMindlessAIProfile.cs", 1 },
        { "AI/Profiles/UndeadTacticalAIProfile.cs", 2 },
        { "AI/Profiles/VampireAIProfile.cs", 1 },
        { "AI/Valuation/TargetNumbers.cs", 1 },
        { "Services/AIService.cs", 11 }, // 12 until batch 17 step 7 (the old scent score), 13 until batch 17 step 6b (the summon's nearest foe, where it was noticed), 14 until combat basics step 17 (the readied counterspell's range in 3D)
        // The AI's Dimension Door escape (the nearest foe and a destination next to none, on the ground).
        { "Spell/Resolution/GameManager_Spells_D.cs", 2 },
        // The NPC 5-foot step's reach estimate (anchor, 5-10-5 count; AI-103), checked again by the 3D legality.
        { "_Core/GameManager.NPCTurns.cs", 1 },
        // Spiritual Weapon's retarget preference (the nearest foe, Euclidean), not a range or reach test.
        { "Spell/Resolution/GameManager_Spells_S.cs", 1 },
        // The compulsion moves choose a ground destination by comparing 2D distances (charm, fear flight, suggestion; GRID-030).
        { "Combat/Behaviors/CharmedBehaviorController.cs", 2 }, // 3 until batch 17 step 6b (the approach to where the foe was noticed)
        { "Combat/Behaviors/FlightRules.cs", 5 },
        { "Combat/Behaviors/FrightenedBehaviorController.cs", 1 },
        { "Combat/Behaviors/SuggestedBehaviorController.cs", 1 },
        // Moves on the ground (heights in movement are batch 16 step 7): the grapple move's preferred direction (its
        // tie-break) and destination, the 5-foot step's adjacency, a turned creature's flight squares within 60 ft.; and
        // the fly move's forward squares (MovementService.FindFlightPath: DMG p.20 Table 2-1's angles are taken over the
        // horizontal travel, batch 16 step 7; counted at step 8).
        { "Character/Controller/CharacterController.cs", 3 },
        { "Combat/Maneuvers/GrappleSystem.cs", 1 },
        { "Services/MovementService.cs", 2 },
        { "Combat/Special/TurnUndeadSystem.cs", 1 },
        // A cell on the ground, not a creature: a summon's placement square, the Flaming Sphere's moves, the PC highlight's
        // range shading (its creature test reads CasterLevelRules.DistanceToTarget), an area origin's range, a noise's origin,
        // a mass spell's 30 ft from a point (areas and points at a height are batch 16 step 5).
        { "Spell/Resolution/GameManager.CastCore.cs", 1 },
        { "Spell/Special/GameManager_FlamingSphere.cs", 2 },
        { "Spell/Resolution/GameManager.SpellCasting.cs", 4 },
        { "_Core/GameManager.cs", 3 },
        { "Services/SpellTargetingService.cs", 1 },
        // Areas and cell sets (batch 16 step 5): the Wall of Fire ring's sides, whether a swarm's cells are connected.
        { "Spell/AreaEffects/WallOfFireAreaEffect.cs", 2 },
        { "Spell/Special/InsectPlagueRules.cs", 1 },
        // A 2D adjacency prefilter followed by the vertical gap test (the dwarven thrower's melee use; Whirlwind Attack's old
        // copy in CombatFlowService went with combat basics step 19, whose targets read the 3D reach test).
        { "Equipment/Weapons/DwarvenThrowerBehavior.cs", 1 },
        // The encounter's spawn layout on the ground (before the fight; no creature is aloft at spawn).
        { "Encounters/EncounterSpawnPlacement.cs", 1 },
    };

    private static readonly Regex Manual = new Regex(@"\b(?:Mathf|Math)\s*\.\s*Abs\s*\(\s*[^();]*?\.\s*x\s*-", RegexOptions.Compiled);
    // A grid count, a Euclidean distance or an adjacency test with a creature's anchor square among its arguments.
    private static readonly Regex Anchor = new Regex(
        @"\b(?:GetDistance|GetChebyshevDistance|ChebyshevDistance|IsAdjacent)\s*\((?=[^;()]*\.GridPosition\b)[^;()]*\)", RegexOptions.Compiled);
    private static readonly Regex Euclid = new Regex(
        @"\bVector2(?:Int)?\s*\.\s*Distance\s*\((?=[^;]*\.GridPosition\b)", RegexOptions.Compiled);

    private static readonly Regex Comments = new Regex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Strings = new Regex(@"@""(?:[^""]|"""")*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])'", RegexOptions.Compiled);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== DISTANCE LINT TESTS (batch 16 step 4) ======");

        TestMatcher();
        TestRulesCode();

        Debug.Log($"====== Distance Lint Results: {_passed} passed, {_failed} failed ======");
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
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    /// <summary>The hand-rolled distance sites in <paramref name="source"/>, as "line N: text".</summary>
    public static List<string> Violations(string source)
    {
        var found = new List<string>();
        if (string.IsNullOrEmpty(source))
            return found;
        string code = Comments.Replace(source, m => Regex.Replace(m.Value, @"[^\n]", " "));
        code = Strings.Replace(code, m => new string(' ', m.Value.Length));
        string[] lines = code.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            foreach (Match m in Manual.Matches(lines[i]))
                found.Add("line " + (i + 1) + ": " + m.Value.Trim());
            foreach (Match m in Anchor.Matches(lines[i]))
                found.Add("line " + (i + 1) + ": " + m.Value.Trim());
            foreach (Match m in Euclid.Matches(lines[i]))
                found.Add("line " + (i + 1) + ": " + m.Value.Trim());
        }
        return found;
    }

    private static void TestMatcher()
    {
        var bad = new[]
        {
            "int d = Mathf.Max(Mathf.Abs(a.GridPosition.x - b.GridPosition.x), Mathf.Abs(a.GridPosition.y - b.GridPosition.y));",
            "int dx = Mathf.Abs(center.x - pos.x);",
            "int dx = System.Math.Abs(p.x - q.x);",
            "int d = SquareGridUtils.GetDistance(caster.GridPosition, target.GridPosition);",
            "int d = SquareGridUtils.GetChebyshevDistance(a.GridPosition, b.GridPosition);",
            "if (SquareGridUtils.ChebyshevDistance(npc.GridPosition, foe.GridPosition) <= 1) {}",
            "int d = SquareGridUtils.GetDistance(stepCell, candidate.GridPosition);",
            "int d = SquareGridUtils.GetDistance(cell.Coords, target.GridPosition);",
            "float d = Vector2Int.Distance(self.GridPosition, ch.GridPosition);",
            "float d = Vector2.Distance(a.GridPosition, b.GridPosition);",
            "if (!SquareGridUtils.IsAdjacent(attacker.GridPosition, candidate.GridPosition)) continue;",
        };
        var good = new[]
        {
            "int d = caster.GetMinimumDistanceToTarget(target, chebyshev: false);",
            "int d = VerticalGeometry.AnchorDistanceSquares(a, b);",
            "int d = SquareGridUtils.GetDistance(start, endpoint);",
            "bool adj = SquareGridUtils.IsAdjacent(from, to);",
            "float d = Vector2.Distance(worldA, worldB);",
            "// int d = Mathf.Abs(a.x - b.x);",
            "string s = \"Mathf.Abs(a.x - b.x)\";",
            "float f = Mathf.Abs(value - other);",
            "int n = Mathf.Abs(dx - dy);",
        };
        var missed = new List<string>();
        foreach (string s in bad)
            if (Violations(s).Count == 0)
                missed.Add(s);
        Assert(missed.Count == 0, "the lint flags a hand-rolled coordinate difference and a grid count, Euclidean distance or adjacency test with a creature's anchor square", string.Join(" | ", missed));
        var wrong = new List<string>();
        foreach (string s in good)
            if (Violations(s).Count != 0)
                wrong.Add(s + " -> " + string.Join(", ", Violations(s)));
        Assert(wrong.Count == 0, "the lint passes the primitives, a square-to-square count or adjacency, a world-space distance, comments, strings and plain arithmetic", string.Join(" | ", wrong));
    }

    private static void TestRulesCode()
    {
        string root = Path.Combine(Application.dataPath, "Scripts");
        if (!Directory.Exists(root))
        {
            Assert(false, "Assets/Scripts exists", root);
            return;
        }

        int files = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string rel = path.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
            int slash = rel.IndexOf('/');
            string top = slash > 0 ? rel.Substring(0, slash) : string.Empty;
            if (SkippedTopFolders.Contains(top) || SkippedFiles.Contains(Path.GetFileName(rel)))
                continue;
            files++;
            List<string> v = Violations(File.ReadAllText(path));
            Allowed.TryGetValue(rel, out int allowed);
            if (v.Count == 0 && allowed == 0)
                continue;
            seen.Add(rel);
            if (v.Count > allowed)
                Assert(false, rel + " computes no new distance by hand (use the grid's primitives; DR10)",
                    v.Count + " sites, " + allowed + " allowed: " + string.Join("; ", v));
            else if (v.Count < allowed)
                Assert(false, rel + ": lower its allowance to " + v.Count + " (a site moved onto the primitives)", allowed + " allowed");
            else
                Assert(true, rel + ": its " + allowed + " known hand-rolled site(s), no more");
        }
        foreach (KeyValuePair<string, int> kv in Allowed)
            if (!seen.Contains(kv.Key))
                Assert(false, kv.Key + ": the allowance names a file with no hand-rolled site (remove it)", kv.Value + " allowed");
        Assert(files >= 500, "the lint read the rules code", files + " files");
    }
}
}
#endif
