using System.Collections.Generic;
using System.Text.RegularExpressions;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Grid
{
/// <summary>
/// Flight as a movement mode (batch 16 step 2, docs/designs/mm_specials_batch16.md: rule R10, delegated RAW reading DR7,
/// design choice DC6; GRID-027, CRE-240, CRE-211, CMB-111):
/// - the data: every flier's land speed, fly speed and maneuverability match its MM entry (F18's in-scope fliers, the
///   summoned birds, bats, wasps, archons and air elementals, the mephits and the young dragons by colour and age); no
///   definition keeps a "Fly"/"FlyNN" tag; a fly speed always has a maneuverability and none without one;
/// - the templates: a winged skeleton loses its fly speed (MM p.225), a zombie flies clumsy (MM p.265), and a
///   celestial or fiendish summon keeps its base creature's flight;
/// - the rule (AerialMovementRules): a creature with a fly speed flies while it carries a light load (MM p.312) and is
///   neither prone nor helpless, and moves in its faster mode, flight on a tie (DR7); the janni walks;
/// - the one speed accessor (CharacterStats.SpeedFeetFor, EffectiveSpeedFeet, MoveRange): Haste adds to the fly speed
///   (PHB p.239), Longstrider-type land enhancements do not, medium armor slows a fly speed (MM p.116 janni);
/// - a flier loses the stability bonus (PHB p.15; CMB-111) and ignores difficult terrain (PHB p.148);
/// - a spawned flier gets its definition's fly speed (GameManager.InitializeNPCFromDefinition);
/// - batch 16 step 7 (R12, R13, DC9): DMG p.20 Table 2-1 as data (every column by maneuverability, re-read 2026-12-02),
///   the flight cost (a climb counts double but a perfect flier's once, a dive half, DR10's combination), the up and down
///   angles, the climb in place, the level flight owed after a dive, the ceiling (Q4), the minimum forward speed with its
///   landing on the ground and stall above it, taking off and settling back, and the spaces that share a square by height.
/// The data checks run in either mode; the controller checks need Play mode (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class AerialMovementRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int SpawnPos = new Vector2Int(-72, -72);

    /// <summary>id: land squares, fly feet, maneuverability, MM page (printed). Re-read from the MM on 2026-12-02.</summary>
    private static readonly (string id, int land, int fly, FlyManeuverability man, int page)[] MonsterManualFliers =
    {
        ("allip", 0, 30, FlyManeuverability.Perfect, 10),
        ("arrowhawk_juvenile", 0, 60, FlyManeuverability.Perfect, 19),
        ("bat_swarm", 1, 40, FlyManeuverability.Good, 237),
        ("giant_bee", 4, 80, FlyManeuverability.Good, 284),
        ("bralani", 8, 100, FlyManeuverability.Perfect, 93),
        ("beholder", 1, 20, FlyManeuverability.Good, 26),
        ("cloaker", 2, 40, FlyManeuverability.Average, 36),
        ("cockatrice", 4, 60, FlyManeuverability.Poor, 37),
        ("chimera", 6, 50, FlyManeuverability.Poor, 34),
        ("dire_bat", 4, 40, FlyManeuverability.Good, 62),
        ("djinni", 4, 60, FlyManeuverability.Perfect, 114),
        ("darkmantle", 4, 30, FlyManeuverability.Poor, 38),
        ("eagle", 2, 80, FlyManeuverability.Average, 272),
        ("giant_eagle", 2, 80, FlyManeuverability.Average, 93),
        ("small_air_elemental", 0, 100, FlyManeuverability.Perfect, 96),
        ("medium_air_elemental", 0, 100, FlyManeuverability.Perfect, 96),
        ("efreeti", 4, 40, FlyManeuverability.Perfect, 115),
        ("erinyes", 6, 50, FlyManeuverability.Good, 54),
        ("noble_djinni", 4, 60, FlyManeuverability.Perfect, 114),
        ("gargoyle", 8, 60, FlyManeuverability.Average, 113),
        ("giant_owl", 2, 70, FlyManeuverability.Average, 205),
        ("giant_wasp", 4, 60, FlyManeuverability.Good, 285),
        ("giant_praying_mantis", 4, 40, FlyManeuverability.Poor, 285),
        ("greater_shadow", 0, 40, FlyManeuverability.Good, 221),
        ("gauth", 1, 20, FlyManeuverability.Good, 26),
        ("ghost", 6, 30, FlyManeuverability.Perfect, 117),
        ("hawk", 2, 60, FlyManeuverability.Average, 273),
        ("hippogriff", 10, 100, FlyManeuverability.Average, 152),
        ("harpy", 4, 80, FlyManeuverability.Average, 151),
        ("hellwasp_swarm", 1, 40, FlyManeuverability.Good, 238),
        ("imp", 4, 50, FlyManeuverability.Perfect, 56),
        ("invisible_stalker", 6, 30, FlyManeuverability.Perfect, 160),
        ("janni", 6, 20, FlyManeuverability.Perfect, 116),
        ("lantern_archon", 0, 60, FlyManeuverability.Perfect, 16),
        ("locust_swarm", 2, 30, FlyManeuverability.Poor, 239),
        ("manticore", 6, 50, FlyManeuverability.Clumsy, 179),
        ("owl", 2, 40, FlyManeuverability.Average, 277),
        ("ogre_mage", 8, 40, FlyManeuverability.Good, 200),
        ("quasit", 4, 50, FlyManeuverability.Perfect, 46),
        ("raven", 2, 40, FlyManeuverability.Average, 278),
        ("shadow", 0, 40, FlyManeuverability.Good, 221),
        ("stirge", 2, 40, FlyManeuverability.Average, 236),
        ("spectre", 8, 80, FlyManeuverability.Perfect, 232),
        ("succubus", 6, 50, FlyManeuverability.Average, 47),
        ("vargouille", 0, 30, FlyManeuverability.Good, 254),
        ("wraith", 0, 60, FlyManeuverability.Good, 258),
        ("will_o_wisp", 0, 50, FlyManeuverability.Perfect, 255),
        ("wyvern", 4, 60, FlyManeuverability.Poor, 259),
        ("yeth_hound", 8, 60, FlyManeuverability.Good, 260),
        ("nightmare", 8, 90, FlyManeuverability.Good, 194),
        ("air_mephit", 6, 60, FlyManeuverability.Perfect, 181),
        ("dust_mephit", 6, 50, FlyManeuverability.Perfect, 181),
        ("earth_mephit", 6, 40, FlyManeuverability.Average, 182),
        ("fire_mephit", 6, 50, FlyManeuverability.Average, 182),
        ("ice_mephit", 6, 50, FlyManeuverability.Perfect, 182),
        ("magma_mephit", 6, 50, FlyManeuverability.Average, 183),
        ("ooze_mephit", 6, 40, FlyManeuverability.Average, 183),
        ("salt_mephit", 6, 40, FlyManeuverability.Average, 184),
        ("steam_mephit", 6, 50, FlyManeuverability.Average, 184),
        ("water_mephit", 6, 40, FlyManeuverability.Average, 185),
        // The young dragons (MM p.70-87 age tables; CRE-261, CRE-263 speed parts).
        ("dragon_brass_wyrmling", 12, 150, FlyManeuverability.Average, 80),
        ("dragon_white_young", 12, 200, FlyManeuverability.Poor, 78),
        ("dragon_copper_young", 8, 150, FlyManeuverability.Poor, 83),
        ("dragon_green_wyrmling", 8, 100, FlyManeuverability.Average, 74),
        ("dragon_red_wyrmling", 8, 150, FlyManeuverability.Poor, 76),
        ("dragon_gold_adult", 12, 200, FlyManeuverability.Poor, 85),
        ("dragon_black_very_young", 12, 100, FlyManeuverability.Average, 71),
        ("dragon_black_young", 12, 150, FlyManeuverability.Poor, 71),
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== AERIAL MOVEMENT RULES TESTS ==========");

        try
        {
            TestMonsterManualData();
            TestNoFlyTagsAndConsistentData();
            TestDragonTables();
            TestTemplates();
            TestDescribe();
            TestTable21();
            TestFlightCostAndAngles();
            if (Application.isPlaying && GameManager.Instance != null)
            {
                TestIsFlyingByLoadAndState();
                TestFasterModeAndTie();
                TestSpeedAccessor();
                TestStabilityAndTerrain();
                TestSpawnedFlier();
                TestPlanFlight();
                TestMinimumForwardSpeedAndLanding();
                TestLandingFromHeight();
                TestConditionsDoNotLiftMinimum();
                TestLandedFlierMovesAsFlier();
                TestSpacesShareSquareByHeight();
            }
            else
            {
                Debug.Log("  [SKIP] The controller checks need Play mode with a scene GameManager (TST-009).");
            }
        }
        finally
        {
            foreach (CharacterController c in _created)
            {
                if (c == null)
                    continue;
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Grid != null)
                    gm.Grid.ClearCreatureOccupancy(c);
                Object.DestroyImmediate(c.gameObject);
            }
            _created.Clear();
        }

        Debug.Log($"========== Aerial Movement Rules Results: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}");
        }
    }

    // ── Data ──────────────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestMonsterManualData()
    {
        foreach (var row in MonsterManualFliers)
        {
            NPCDefinition def = NPCDatabase.Get(row.id);
            if (def == null)
            {
                Assert(false, $"{row.id} exists in NPCDatabase");
                continue;
            }
            Assert(def.BaseSpeed == row.land && def.FlySpeedFeet == row.fly && def.FlyManeuverability == row.man,
                $"{row.id}: land {row.land * 5} ft., fly {row.fly} ft. ({row.man}) as MM p.{row.page} "
                + $"(has land {def.BaseSpeed * 5} ft., {AerialMovementRules.Describe(def.FlySpeedFeet, def.FlyManeuverability)})");
        }
    }

    private static void TestNoFlyTagsAndConsistentData()
    {
        var flyTag = new Regex("^Fly\\d*$");
        var tagged = new List<string>();
        var inconsistent = new List<string>();
        int fliers = 0;
        foreach (NPCDefinition def in NPCDatabase.AllNPCs)
        {
            if (def == null)
                continue;
            if (def.CreatureTags != null)
                foreach (string tag in def.CreatureTags)
                    if (tag != null && flyTag.IsMatch(tag))
                        tagged.Add(def.Id + ":" + tag);
            if (def.FlySpeedFeet > 0)
                fliers++;
            if ((def.FlySpeedFeet > 0) != (def.FlyManeuverability != FlyManeuverability.None) || def.FlySpeedFeet < 0 || def.BaseSpeed < 0)
                inconsistent.Add(def.Id);
        }
        Assert(tagged.Count == 0, $"No definition keeps a Fly/FlyNN tag: flight is data (GRID-027) [{string.Join(", ", tagged)}]");
        Assert(inconsistent.Count == 0, $"A fly speed always has a maneuverability, and none without one [{string.Join(", ", inconsistent)}]");
        Assert(fliers >= MonsterManualFliers.Length, $"Every listed flier has a fly speed ({fliers} definitions fly)");
    }

    private static void TestDragonTables()
    {
        Assert(DragonData.GetLandSpeedSquares(DragonType.Brass) == 12 && DragonData.GetLandSpeedSquares(DragonType.Red) == 8,
            "A brass dragon walks 60 ft., a red one 40 ft. (MM p.80, p.76)");
        int redAdult = DragonData.GetFlySpeedFeet(DragonType.Red, DragonAgeCategory.Adult, out FlyManeuverability redMan);
        int silverWyrmling = DragonData.GetFlySpeedFeet(DragonType.Silver, DragonAgeCategory.Wyrmling, out FlyManeuverability silverMan);
        int bronzeVeryYoung = DragonData.GetFlySpeedFeet(DragonType.Bronze, DragonAgeCategory.VeryYoung, out FlyManeuverability bronzeMan);
        Assert(redAdult == 150 && redMan == FlyManeuverability.Poor && silverWyrmling == 100 && silverMan == FlyManeuverability.Average
               && bronzeVeryYoung == 150 && bronzeMan == FlyManeuverability.Poor,
            $"The age tables: adult red 150 poor, silver wyrmling 100 average, very young bronze 150 poor ({redAdult} {redMan}, {silverWyrmling} {silverMan}, {bronzeVeryYoung} {bronzeMan})");
        foreach (DragonType type in DragonData.AllTypes())
            foreach (DragonAgeCategory age in DragonData.AllAges())
            {
                NPCDefinition def = NPCDatabase.Get(DragonData.GetNPCId(type, age));
                if (def == null)
                    continue;
                int fly = DragonData.GetFlySpeedFeet(type, age, out FlyManeuverability man);
                if (def.FlySpeedFeet != fly || def.FlyManeuverability != man || def.BaseSpeed != DragonData.GetLandSpeedSquares(type))
                    Assert(false, $"{def.Id} takes its colour and age's speeds (land {def.BaseSpeed}, fly {def.FlySpeedFeet} {def.FlyManeuverability})");
            }
        Assert(true, "Every registered dragon takes its colour and age's land and fly speeds");
    }

    private static void TestTemplates()
    {
        NPCDefinition wingedSkeleton = SkeletonFactory.CreateFromRegistered("dire_bat", hasWings: true);
        NPCDefinition unflaggedSkeleton = SkeletonFactory.CreateFromRegistered("dire_bat", hasWings: false);
        Assert(wingedSkeleton != null && wingedSkeleton.FlySpeedFeet == 0 && wingedSkeleton.FlyManeuverability == FlyManeuverability.None
               && wingedSkeleton.BaseSpeed == 4,
            "A winged skeleton cannot fly with its wings and keeps its land speed (MM p.225)");
        Assert(unflaggedSkeleton != null && unflaggedSkeleton.FlySpeedFeet == 0,
            "The data decides, not the caller's hasWings flag: a dire bat skeleton never flies (MM p.225)");

        NPCDefinition registryBat = NPCDatabase.Get("dire_bat")?.Clone();
        if (registryBat != null)
            new SkeletonCreatureTemplate().ApplyToDefinition(registryBat);
        Assert(registryBat != null && registryBat.FlySpeedFeet == 0 && registryBat.FlyManeuverability == FlyManeuverability.None,
            "The template registry's path (SkeletonCreatureTemplate, the encounter spawner's) drops a winged fly speed too (MM p.225)");

        NPCDefinition magicFlier = NPCDatabase.Get("dire_bat")?.Clone();
        if (magicFlier != null)
            magicFlier.FliesWithoutWings = true;
        NPCDefinition magicSkeleton = magicFlier != null ? SkeletonTemplate.Apply(magicFlier, "test_magic_flier_skeleton", "Test Skeleton", hasHands: false) : null;
        Assert(magicSkeleton != null && magicSkeleton.FlySpeedFeet == 40 && magicSkeleton.FliesWithoutWings,
            "A skeleton whose base creature flew without wings keeps its fly speed (MM p.225)");
        NPCDefinition archon = NPCDatabase.Get("lantern_archon");
        NPCDefinition janniDef = NPCDatabase.Get("janni");
        NPCDefinition owlDef = NPCDatabase.Get("owl");
        Assert(archon != null && archon.FliesWithoutWings && janniDef != null && janniDef.FliesWithoutWings && owlDef != null && !owlDef.FliesWithoutWings,
            "The MM's wingless fliers are marked (lantern archon, janni) and a winged one is not (owl)");

        NPCDefinition arrowhawk = NPCDatabase.Get("arrowhawk_juvenile");
        NPCDefinition hawkZombie = arrowhawk != null ? ZombieTemplate.Apply(arrowhawk) : null;
        Assert(hawkZombie != null && hawkZombie.BaseSpeed == 0 && hawkZombie.FlySpeedFeet == 60,
            $"A zombie of a creature with no land speed gains none (MM p.265) (land {(hawkZombie != null ? hawkZombie.BaseSpeed : -1)})");

        NPCDefinition zombie = ZombieFactory.CreateFromRegistered("dire_bat");
        Assert(zombie != null && zombie.FlySpeedFeet == 40 && zombie.FlyManeuverability == FlyManeuverability.Clumsy,
            "A zombie keeps its fly speed and flies clumsy (MM p.265)");
        NPCDefinition bat = NPCDatabase.Get("dire_bat");
        Assert(bat != null && bat.FlyManeuverability == FlyManeuverability.Good && bat.FlySpeedFeet == 40,
            "Applying a template never mutates the database entry");

        NPCDefinition owl = NPCDatabase.Get("owl");
        NPCDefinition clone = owl != null ? owl.Clone() : null;
        Assert(clone != null && clone.FlySpeedFeet == 40 && clone.FlyManeuverability == FlyManeuverability.Average,
            "A cloned definition (every summon's template copy) keeps the fly speed (CRE-023)");
    }

    private static void TestDescribe()
    {
        Assert(AerialMovementRules.Describe(60, FlyManeuverability.Perfect) == "fly 60 ft. (perfect)"
               && AerialMovementRules.Describe(0, FlyManeuverability.None) == string.Empty,
            "Describe writes the MM's notation");
        var form = new NPCDefinition { FlySpeedFeet = 200 };
        Assert(AerialMovementRules.FormFlySpeedFeet(form) == AerialMovementRules.MaxFormFlySpeedFeet
               && AerialMovementRules.FormFlySpeedFeet(null) == 0,
            "A polymorph-type form gives at most 120 ft. of flight (PHB p.197, p.263)");
        var wingless = new NPCDefinition { FlySpeedFeet = 60, FliesWithoutWings = true };
        Assert(AerialMovementRules.FormFlySpeedFeet(wingless) == 0,
            "A form whose flight is not winged gives no fly speed (PHB p.197: flight with wings)");
    }

    // ── DMG p.20 Table 2-1 (batch 16 step 7) ─────────────────────────────────────────────────────────────────────

    private static void TestTable21()
    {
        int any = AerialMovementRules.AnyDegrees;
        AerialMovementRules.ManeuverabilityRow p = AerialMovementRules.Table21(FlyManeuverability.Perfect);
        AerialMovementRules.ManeuverabilityRow g = AerialMovementRules.Table21(FlyManeuverability.Good);
        AerialMovementRules.ManeuverabilityRow a = AerialMovementRules.Table21(FlyManeuverability.Average);
        AerialMovementRules.ManeuverabilityRow o = AerialMovementRules.Table21(FlyManeuverability.Poor);
        AerialMovementRules.ManeuverabilityRow c = AerialMovementRules.Table21(FlyManeuverability.Clumsy);

        Assert(!p.HasMinimumForwardSpeed && !g.HasMinimumForwardSpeed && a.HasMinimumForwardSpeed && o.HasMinimumForwardSpeed && c.HasMinimumForwardSpeed,
            "Table 2-1 minimum forward speed: none for perfect and good, half for average, poor and clumsy");
        Assert(p.CanHover && g.CanHover && !a.CanHover && !o.CanHover && !c.CanHover
               && AerialMovementRules.CanHover(FlyManeuverability.Good) && !AerialMovementRules.CanHover(FlyManeuverability.Average),
            "Table 2-1 hover: perfect and good only");
        Assert(p.CanMoveBackward && g.CanMoveBackward && !a.CanMoveBackward && !o.CanMoveBackward && !c.CanMoveBackward
               && p.ReverseCostFeet == 0 && g.ReverseCostFeet == 5 && a.ReverseCostFeet < 0 && o.ReverseCostFeet < 0 && c.ReverseCostFeet < 0,
            "Table 2-1 move backward and reverse: perfect free, good -5 ft., the others no");
        Assert(p.TurnDegrees == any && g.TurnDegrees == 90 && g.TurnPerFeet == 5 && a.TurnDegrees == 45 && a.TurnPerFeet == 5
               && o.TurnDegrees == 45 && o.TurnPerFeet == 5 && c.TurnDegrees == 45 && c.TurnPerFeet == 10,
            "Table 2-1 turn: any, 90/5 ft., 45/5 ft., 45/5 ft., 45/10 ft.");
        Assert(p.TurnInPlaceDegrees == any && g.TurnInPlaceDegrees == 90 && g.TurnInPlaceCostFeet == 5 && a.TurnInPlaceDegrees == 45
               && a.TurnInPlaceCostFeet == 5 && o.TurnInPlaceDegrees == 0 && c.TurnInPlaceDegrees == 0,
            "Table 2-1 turn in place: any, +90/-5 ft., +45/-5 ft., no, no");
        Assert(p.MaxTurnDegrees == any && g.MaxTurnDegrees == any && a.MaxTurnDegrees == 90 && o.MaxTurnDegrees == 45 && c.MaxTurnDegrees == 45,
            "Table 2-1 maximum turn: any, any, 90, 45, 45");
        Assert(p.UpAngleDegrees == any && g.UpAngleDegrees == any && a.UpAngleDegrees == 60 && o.UpAngleDegrees == 45 && c.UpAngleDegrees == 45,
            "Table 2-1 up angle: any, any, 60, 45, 45");
        Assert(!p.UpSpeedHalf && g.UpSpeedHalf && a.UpSpeedHalf && o.UpSpeedHalf && c.UpSpeedHalf,
            "Table 2-1 up speed: full for perfect, half for the others");
        Assert(p.DownAngleDegrees == any && g.DownAngleDegrees == any && a.DownAngleDegrees == any && o.DownAngleDegrees == 45 && c.DownAngleDegrees == 45,
            "Table 2-1 down angle: any, any, any, 45, 45");
        Assert(p.DownSpeedDouble && g.DownSpeedDouble && a.DownSpeedDouble && o.DownSpeedDouble && c.DownSpeedDouble,
            "Table 2-1 down speed: double for every maneuverability");
        Assert(p.BetweenDownAndUpFeet == 0 && g.BetweenDownAndUpFeet == 0 && a.BetweenDownAndUpFeet == 5 && o.BetweenDownAndUpFeet == 10 && c.BetweenDownAndUpFeet == 20,
            "Table 2-1 between down and up: 0, 0, 5 ft., 10 ft., 20 ft.");
    }

    private static void TestFlightCostAndAngles()
    {
        AerialMovementRules.ManeuverabilityRow p = AerialMovementRules.Table21(FlyManeuverability.Perfect);
        AerialMovementRules.ManeuverabilityRow a = AerialMovementRules.Table21(FlyManeuverability.Average);
        AerialMovementRules.ManeuverabilityRow o = AerialMovementRules.Table21(FlyManeuverability.Poor);

        Assert(AerialMovementRules.FlightCostSquares(a, 4, 0, 0) == 4, "A level flight costs its horizontal count");
        Assert(AerialMovementRules.FlightCostSquares(a, 0, 1, 0) == 2 && AerialMovementRules.FlightCostSquares(p, 0, 1, 0) == 1,
            "A straight climb of 5 ft. costs 10 ft. at half up speed, 5 ft. for a perfect flier (full up speed)");
        Assert(AerialMovementRules.FlightCostSquares(a, 0, 0, 2) == 1, "A straight dive of 10 ft. costs 5 ft. (double down speed)");
        Assert(AerialMovementRules.FlightCostSquares(o, 1, 1, 0) == 3,
            $"A 45-degree climb of 5 ft. over 5 ft. costs 15 ft.: the climb counts 10 ft., the larger plus half the smaller, rounded up (never cheaper than the climb alone) ({AerialMovementRules.FlightCostSquares(o, 1, 1, 0)})");
        Assert(AerialMovementRules.FlightCostSquares(a, 3, 2, 0) == 6 && AerialMovementRules.FlightCostSquares(a, 3, 0, 3) == 4,
            "Three squares forward with a 10-ft. climb cost 30 ft.; with a 15-ft. dive 20 ft.");

        Assert(AerialMovementRules.MaxClimbSquaresAfter(a, 1) == 1 && AerialMovementRules.MaxClimbSquaresAfter(a, 2) == 3
               && AerialMovementRules.MaxClimbSquaresAfter(a, 0) == 0,
            "An average flier's 60-degree up angle: 5 ft. up after 5 ft. forward, 15 ft. after 10 ft., none in place");
        Assert(AerialMovementRules.MaxClimbSquaresAfter(o, 2) == 2 && AerialMovementRules.MaxDiveSquaresOver(o, 2) == 2,
            "A poor flier's 45-degree angles: as far up or down as forward");
        Assert(AerialMovementRules.MaxClimbSquaresAfter(p, 0) > 100 && AerialMovementRules.MaxDiveSquaresOver(a, 0) > 100,
            "An angle of any: a straight climb or dive");
    }

    // ── The rule (Play mode) ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A level 2 fighter (speed 30 ft, 6 squares) at the start of its turn, made a flier when asked.</summary>
    private static CharacterController Create(string name, int landSquares, int flyFeet, FlyManeuverability man)
    {
        var go = new GameObject($"{name}_GO");
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        controller.Init(stats, new Vector2Int(40, 40), null, null);
        controller.SetTeam(CharacterTeam.Player);
        _created.Add(controller);
        stats.BaseSpeed = landSquares;
        stats.FlySpeedFeet = flyFeet;
        stats.FlyManeuverability = man;
        controller.StartNewTurn();
        return controller;
    }

    private static void TestIsFlyingByLoadAndState()
    {
        CharacterController archon = Create("AM_Archon", 0, 60, FlyManeuverability.Perfect);
        Assert(AerialMovementRules.IsFlying(archon) && archon.Stats.EffectiveSpeedFeet == 60 && archon.Stats.MoveRange == 12,
            $"A creature with a fly speed flies, at its fly speed ({archon.Stats.EffectiveSpeedFeet} ft., {archon.Stats.MoveRange} squares)");

        archon.Stats.CurrentEncumbrance = EncumbranceLevel.Medium;
        Assert(!AerialMovementRules.IsFlying(archon) && archon.Stats.SpeedFeetFor(MovementMode.Fly) == 0 && archon.Stats.EffectiveSpeedFeet == 0,
            "A medium load grounds a flier (MM p.312), and one with no land speed cannot move");
        archon.Stats.CurrentEncumbrance = EncumbranceLevel.Heavy;
        Assert(!AerialMovementRules.IsFlying(archon), "So does a heavy load");
        archon.Stats.CurrentEncumbrance = EncumbranceLevel.Light;
        Assert(AerialMovementRules.IsFlying(archon), "A light load again: it flies");

        CharacterController prone = Create("AM_Prone", 0, 60, FlyManeuverability.Perfect);
        prone.ApplyCondition(CombatConditionType.Prone, 10, "test");
        Assert(!AerialMovementRules.IsFlying(prone) && !AerialMovementRules.CanFly(prone.Stats), "A prone creature does not fly");

        CharacterController asleep = Create("AM_Asleep", 0, 60, FlyManeuverability.Perfect);
        asleep.ApplyCondition(CombatConditionType.Asleep, 10, "test");
        Assert(!AerialMovementRules.IsFlying(asleep), "A helpless (sleeping) creature does not fly");

        CharacterController paralyzed = Create("AM_Paralyzed", 0, 60, FlyManeuverability.Perfect);
        paralyzed.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        Assert(!AerialMovementRules.IsFlying(paralyzed), "A paralyzed creature does not fly");

        CharacterController walker = Create("AM_Walker", 6, 0, FlyManeuverability.None);
        Assert(!AerialMovementRules.IsFlying(walker) && !AerialMovementRules.HasFlySpeed(walker) && walker.Stats.EffectiveSpeedFeet == 30,
            "A creature without a fly speed walks at its land speed");
        Assert(!AerialMovementRules.IsFlying((CharacterController)null) && !AerialMovementRules.IsFlying((CharacterStats)null),
            "No creature: not flying");
    }

    private static void TestFasterModeAndTie()
    {
        CharacterController janni = Create("AM_Janni", 6, 20, FlyManeuverability.Perfect);
        Assert(AerialMovementRules.CanFly(janni.Stats) && !AerialMovementRules.IsFlying(janni) && janni.Stats.EffectiveSpeedFeet == 30,
            "DR7: a creature whose fly speed is lower than its land speed walks (the janni, 30 ft. against fly 20 ft.)");

        CharacterController tie = Create("AM_Tie", 8, 40, FlyManeuverability.Good);
        Assert(AerialMovementRules.IsFlying(tie) && AerialMovementRules.CurrentMode(tie.Stats) == MovementMode.Fly,
            "DR7: on a tie the creature flies");

        CharacterController gargoyle = Create("AM_Gargoyle", 8, 60, FlyManeuverability.Average);
        Assert(AerialMovementRules.IsFlying(gargoyle) && gargoyle.Stats.EffectiveSpeedFeet == 60 && gargoyle.Stats.SpeedFeetFor(MovementMode.Land) == 40,
            "A gargoyle flies at 60 ft.; its land speed stays 40 ft.");

        // The mode comes from the modes' own speeds, before the condition, Slow and Solid Fog multipliers (review of step 2).
        CharacterController dazedJanni = Create("AM_DazedJanni", 6, 20, FlyManeuverability.Perfect);
        dazedJanni.ApplyCondition(CombatConditionType.Dazed, 10, "test");
        Assert(!AerialMovementRules.IsFlying(dazedJanni) && dazedJanni.Stats.EffectiveSpeedFeet == 0,
            "A dazed janni (both speeds 0) still walks: a condition never switches the mode");
        CharacterController pinnedJanni = Create("AM_PinnedJanni", 6, 20, FlyManeuverability.Perfect);
        pinnedJanni.Stats.IsExceptionallyStable = true;
        pinnedJanni.ApplyCondition(CombatConditionType.Pinned, 10, "test");
        Assert(!AerialMovementRules.IsFlying(pinnedJanni) && pinnedJanni.GetManeuverStabilityBonus() == 4,
            "A pinned (stable) janni still walks and keeps its stability");
        CharacterController slowed = Create("AM_Slowed", 5, 20, FlyManeuverability.Good);
        slowed.Stats.SlowSpeedMultiplier = 0.5f;
        Assert(!AerialMovementRules.IsFlying(slowed) && slowed.Stats.EffectiveSpeedFeet == 10,
            $"A slowed land-25/fly-20 creature still walks, at half its land speed rounded down ({slowed.Stats.EffectiveSpeedFeet} ft.)");
        slowed.Stats.SlowSpeedMultiplier = 1f;
    }

    private static void TestSpeedAccessor()
    {
        CharacterController hasted = Create("AM_Haste", 2, 60, FlyManeuverability.Average);
        var owner = new object();
        hasted.Stats.Bonuses.Add(owner, BonusTarget.LandSpeedFeet, BonusType.Enhancement, 30, SpellNames.HASTE, "Haste");
        Assert(hasted.Stats.SpeedFeetFor(MovementMode.Fly) == 90,
            $"Haste's +30 ft. counts on the fly speed too (PHB p.239: every mode of movement) ({hasted.Stats.SpeedFeetFor(MovementMode.Fly)})");
        hasted.Stats.Bonuses.RemoveOwner(owner);

        // The land speed's own cap at twice the speed is SPL-282 (open); the fly speed's is applied here.
        CharacterController slowFlier = Create("AM_HasteCap", 2, 20, FlyManeuverability.Perfect);
        var owner3 = new object();
        slowFlier.Stats.Bonuses.Add(owner3, BonusTarget.LandSpeedFeet, BonusType.Enhancement, 30, SpellNames.HASTE, "Haste");
        Assert(slowFlier.Stats.SpeedFeetFor(MovementMode.Fly) == 40,
            $"Haste never raises a fly speed above twice its normal value (PHB p.239): fly 20 ft. to 40 ft. ({slowFlier.Stats.SpeedFeetFor(MovementMode.Fly)})");
        slowFlier.Stats.Bonuses.RemoveOwner(owner3);

        CharacterController longstrider = Create("AM_Longstrider", 2, 60, FlyManeuverability.Average);
        var owner2 = new object();
        longstrider.Stats.Bonuses.Add(owner2, BonusTarget.LandSpeedFeet, BonusType.Enhancement, 10, SpellNames.LONGSTRIDER, "Longstrider");
        Assert(longstrider.Stats.SpeedFeetFor(MovementMode.Fly) == 60 && longstrider.Stats.SpeedFeetFor(MovementMode.Land) == 20,
            "Longstrider raises the land speed only (PHB p.249)");
        longstrider.Stats.Bonuses.RemoveOwner(owner2);

        CharacterController armored = Create("AM_Armored", 6, 20, FlyManeuverability.Perfect);
        armored.Stats.EquippedArmorItem = ItemDatabase.CloneItem(ItemID.ArmorChainMail);
        Assert(armored.Stats.ArmorReducesSpeed && armored.Stats.SpeedFeetFor(MovementMode.Fly) == 15
               && armored.Stats.SpeedFeetFor(MovementMode.Land) == 20,
            $"Medium armor slows a fly speed as a land speed: the janni's fly 20 ft. to 15 ft., 30 ft. to 20 ft. (MM p.116) ({armored.Stats.SpeedFeetFor(MovementMode.Fly)}, {armored.Stats.SpeedFeetFor(MovementMode.Land)})");
        armored.Stats.EquippedArmorItem = null;

        CharacterController eagleForm = Create("AM_EagleForm", 2, 80, FlyManeuverability.Average);
        Assert(AerialMovementRules.IsFlying(eagleForm) && eagleForm.Stats.SpeedInFeet == 80 && eagleForm.Stats.JumpSpeedModifier == -12,
            $"A jump uses the land speed (PHB p.77): land 10 ft., fly 80 ft. gives -12, not a bonus from the fly speed ({eagleForm.Stats.JumpSpeedModifier})");
    }

    private static void TestStabilityAndTerrain()
    {
        CharacterController stable = Create("AM_Stable", 8, 0, FlyManeuverability.None);
        stable.Stats.IsExceptionallyStable = true;
        CharacterController stableFlier = Create("AM_StableFlier", 8, 150, FlyManeuverability.Average);
        stableFlier.Stats.IsExceptionallyStable = true;
        Assert(stable.GetManeuverStabilityBonus() == 4 && stableFlier.GetManeuverStabilityBonus() == 0,
            "A flying creature is not standing firmly on the ground and loses the stability bonus (PHB p.15; CMB-111)");
        stableFlier.Stats.CurrentEncumbrance = EncumbranceLevel.Medium;
        Assert(stableFlier.GetManeuverStabilityBonus() == 4, "A flier grounded by a medium load stands on the ground and has it again");
        stableFlier.Stats.CurrentEncumbrance = EncumbranceLevel.Light;

        CharacterController flier = Create("AM_Terrain", 0, 60, FlyManeuverability.Perfect);
        Assert(MovementTerrain.IgnoresDifficultTerrain(flier) && !MovementTerrain.PassesSolidObjects(flier),
            "A flier ignores difficult terrain (PHB p.148) but does not pass solid objects");
    }

    private static List<Vector2Int> East(Vector2Int start, int squares)
    {
        var path = new List<Vector2Int>();
        for (int i = 1; i <= squares; i++)
            path.Add(new Vector2Int(start.x + i, start.y));
        return path;
    }

    private static string Heights(FlightPlan plan) => plan == null ? "null" : string.Join(",", plan.ElevationsFeet);

    private static void TestPlanFlight()
    {
        var start = new Vector2Int(3, 3);
        CharacterController average = Create("AM_PlanAverage", 2, 60, FlyManeuverability.Average);
        FlightPlan climb = AerialMovementRules.PlanFlight(average, start, East(start, 3), 0, 10);
        Assert(climb.Ok && Heights(climb) == "5,10,10" && climb.CostSquares == 6 && climb.ClimbSquares == 2,
            $"An average flier climbs 10 ft. over 15 ft.: as early as its 60-degree angle allows (5, 10, 10 ft.), 30 ft. of movement ({Heights(climb)}; {climb.CostSquares * 5} ft.; {climb.Refusal})");
        Assert(climb.Describe(12) == "climb 10 ft. to 10 ft., 30 of 60 ft.", $"The preview's text names the climb and the cost ({climb.Describe(12)})");

        FlightPlan inPlace = AerialMovementRules.PlanFlight(average, start, null, 0, 5);
        Assert(!inPlace.Ok, $"An average flier cannot climb in place (60-degree up angle) ({inPlace.Refusal})");
        CharacterController good = Create("AM_PlanGood", 2, 60, FlyManeuverability.Good);
        FlightPlan goodInPlace = AerialMovementRules.PlanFlight(good, start, null, 0, 5);
        Assert(goodInPlace.Ok && goodInPlace.CostSquares == 2, $"A good flier climbs 5 ft. in place for 10 ft. of movement ({goodInPlace.CostSquares * 5} ft.)");

        average.SetElevation(15, "test");
        FlightPlan dive = AerialMovementRules.PlanFlight(average, start, East(start, 3), 15, 0);
        Assert(dive.Ok && Heights(dive) == "15,15,0" && dive.CostSquares == 4,
            $"An average flier dives 15 ft. over 15 ft. as late as it can (15, 15, 0 ft.) for 20 ft. of movement ({Heights(dive)}; {dive.CostSquares * 5} ft.)");
        average.SetElevation(0, "test");

        CharacterController poor = Create("AM_PlanPoor", 2, 60, FlyManeuverability.Poor);
        poor.SetElevation(15, "test");
        FlightPlan steep = AerialMovementRules.PlanFlight(poor, start, East(start, 2), 15, 0);
        Assert(!steep.Ok, $"A poor flier cannot dive 15 ft. over 10 ft. (45-degree down angle) ({steep.Refusal})");
        poor.SetElevation(0, "test");
        poor.AerialFlight.LevelFeetOwedBeforeClimb = 10;
        FlightPlan owed = AerialMovementRules.PlanFlight(poor, start, East(start, 2), 0, 5);
        Assert(!owed.Ok, $"A poor flier flies 10 ft. level after a dive before it climbs (DMG p.20) ({owed.Refusal})");
        FlightPlan paid = AerialMovementRules.PlanFlight(poor, start, East(start, 3), 0, 5);
        Assert(paid.Ok && Heights(paid) == "0,0,5", $"After the 10 ft. owed it climbs ({Heights(paid)}; {paid.Refusal})");
        poor.AerialFlight.LevelFeetOwedBeforeClimb = 0;

        int ceiling = GameManager.Instance.Grid != null ? GameManager.Instance.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
        int max = AerialMovementRules.MaxElevationFeet(good);
        Assert(max == Mathf.Max(0, ceiling - 5), $"A Medium flier's highest elevation is the ceiling less its 5-ft. space ({max} ft. under {ceiling} ft.)");
        FlightPlan tooHigh = AerialMovementRules.PlanFlight(good, start, East(start, 4), 0, max + 5);
        Assert(!tooHigh.Ok, $"No climb above the ceiling (Q4) ({tooHigh.Refusal})");

        // Fog 20 ft. high over the row (batch 17 step 4b, R6): each square of movement in it counts twice, level, climb and dive
        // alike; Solid Fog holds a flier to 5 ft. a move.
        TestHelpers.InZone<FogCloudAreaEffect>(start.x, start.x + 6, start.y - 1, start.y + 1, () =>
        {
            FlightPlan level = AerialMovementRules.PlanFlight(good, start, East(start, 3), 0, 0);
            FlightPlan up = AerialMovementRules.PlanFlight(good, start, null, 0, 5);
            good.SetElevation(25, "test");
            FlightPlan above = AerialMovementRules.PlanFlight(good, start, East(start, 3), 25, 25);
            FlightPlan into = AerialMovementRules.PlanFlight(good, start, East(start, 1), 25, 15);
            good.SetElevation(0, "test");
            Assert(level.Ok && level.CostSquares == 6 && up.Ok && up.CostSquares == 4,
                $"In a Fog Cloud 15 ft. level cost a flier 30 ft. and 5 ft. up in place 20 ft. ({level.CostSquares * 5}, {up.CostSquares * 5})");
            Assert(above.Ok && above.CostSquares == 3, $"Above it the flight costs what it covers ({above.CostSquares * 5} ft.; {above.Refusal})");
            Assert(into.Ok && into.CostSquares > 1, $"A dive into it is paid as fog where it is in the fog ({into.CostSquares * 5} ft.; {into.Refusal})");
        });
        TestHelpers.InZone<SolidFogAreaEffect>(start.x, start.x + 6, start.y - 1, start.y + 1, () =>
        {
            FlightPlan one = AerialMovementRules.PlanFlight(good, start, East(start, 1), 0, 0);
            Assert(one.Ok && one.CostSquares == 12, $"In Solid Fog 5 ft. take a whole move at a speed of 60 ft. ({one.CostSquares * 5} ft.; {one.Refusal})");
        });

        CharacterController walker = Create("AM_PlanWalker", 6, 0, FlyManeuverability.None);
        FlightPlan walk = AerialMovementRules.PlanFlight(walker, start, East(start, 2), 0, 5);
        Assert(!walk.Ok, $"A creature that cannot fly does not leave the ground ({walk.Refusal})");
    }

    private static void TestMinimumForwardSpeedAndLanding()
    {
        CharacterController average = Create("AM_MinAverage", 2, 60, FlyManeuverability.Average);
        Assert(Mathf.Approximately(AerialMovementRules.MinimumForwardFeet(average.Stats), 30f),
            "An average flier with fly 60 ft. must fly 30 ft. forward each turn (DMG p.20: half its speed)");
        average.AerialFlight.ForwardSquaresThisTurn = 6;
        Assert(!AerialMovementRules.MissesMinimumForwardSpeed(average), "30 ft. forward keeps the minimum");
        average.AerialFlight.ForwardSquaresThisTurn = 5;
        Assert(AerialMovementRules.MissesMinimumForwardSpeed(average) && FallingRules.LandsAtTurnEnd(average) && !FallingRules.StallsAtTurnEnd(average),
            "25 ft. forward misses it: on the ground the flier lands, it does not stall");

        FallingRules.AtTurnEnd(average);
        Assert(average.AerialFlight.Landed && !AerialMovementRules.IsFlying(average) && AerialMovementRules.MovesByFlying(average),
            "At the turn's end it has landed: not flying (it stands on the ground), but its next move is a fly move");
        Assert(AerialMovementRules.TakeOff(average) && AerialMovementRules.IsFlying(average), "Taking off is part of its next fly move");
        AerialMovementRules.Reland(average, true);
        Assert(average.AerialFlight.Landed, "A move refused before its first step puts it back down");
        average.AerialFlight.ResetTurn();
        average.TrackFlightStep(new Vector2Int(3, 3), new Vector2Int(4, 3), 0, 0);
        Assert(!average.AerialFlight.Landed && average.AerialFlight.ForwardSquaresThisTurn == 1,
            "A flight step takes off and counts forward");

        FallingRules.AtTurnStart(average);
        Assert(average.AerialFlight.ForwardSquaresThisTurn == 0, "The forward count starts again each turn");
        average.SetElevation(10, "test");
        Assert(FallingRules.StallsAtTurnEnd(average) && !FallingRules.LandsAtTurnEnd(average),
            "Above the ground a flier that misses its minimum forward speed is too high to land: it stalls (DMG p.20)");
        average.SetElevation(0, "test");

        CharacterController good = Create("AM_MinGood", 2, 60, FlyManeuverability.Good);
        good.SetElevation(10, "test");
        Assert(!AerialMovementRules.MissesMinimumForwardSpeed(good) && !FallingRules.StallsAtTurnEnd(good),
            "A good flier hovers: no minimum forward speed");
        good.SetElevation(0, "test");

        average.AerialFlight.Landed = true;
        average.ResetForNewCreature();
        Assert(!average.AerialFlight.Landed && average.AerialFlight.ForwardSquaresThisTurn == 0,
            "A reused slot starts with no landing and no flight this turn (CRE-046)");
    }

    /// <summary>Puts <paramref name="c"/> on a free square of the battle map at the ground (a forced placement), or returns false.</summary>
    private static bool PlaceOnFreeSquare(CharacterController c)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
            return false;
        for (int y = 1; y < gm.Grid.Height - 1; y++)
        {
            for (int x = 1; x < gm.Grid.Width - 1; x++)
            {
                var p = new Vector2Int(x, y);
                SquareCell cell = gm.Grid.GetCell(p);
                if (cell == null || cell.IsOccupied || gm.IsDifficultTerrain(p) || !gm.Grid.CanPlaceCreature(p, 1, c, bottomFeet: 0))
                    continue;
                c.MoveToCell(cell, markAsMoved: false, forced: true);
                return c.GridPosition == p;
            }
        }
        return false;
    }

    /// <summary>
    /// DMG p.20 (batch 16 step 7 review): an average or worse flier aloft that missed its minimum forward speed must land at
    /// the end of its movement; it is too high to land, and stalls, only when the movement its last move left cannot cover a
    /// dive to the ground in its square (AerialFlightState.UnspentMoveSquares; delegated RAW reading 2026-12-02).
    /// </summary>
    private static void TestLandingFromHeight()
    {
        CharacterController eagle = Create("AM_LandEagle", 2, 80, FlyManeuverability.Average);
        if (!PlaceOnFreeSquare(eagle))
        {
            Assert(false, "a free square for the landing checks");
            return;
        }
        eagle.SetElevation(10, "test");
        eagle.AerialFlight.ForwardSquaresThisTurn = 2;
        eagle.AerialFlight.UnspentMoveSquares = 14;
        int hp = eagle.Stats.CurrentHP;
        Assert(FallingRules.LandsAtTurnEnd(eagle) && !FallingRules.StallsAtTurnEnd(eagle),
            "An average eagle 10 ft. up that flew 10 ft. with 70 ft. of movement left can dive to the ground: it lands, it does not stall");
        FallingRules.AtTurnEnd(eagle);
        Assert(eagle.ElevationFeet == 0 && eagle.AerialFlight.Landed && !eagle.AerialFall.Active && eagle.Stats.CurrentHP == hp,
            $"At its turn's end it dives to the ground and lands, with no fall and no damage ({eagle.ElevationFeet} ft., {eagle.Stats.CurrentHP}/{hp} hp)");

        CharacterController fullAttacker = Create("AM_LandFullAttack", 2, 80, FlyManeuverability.Average);
        if (PlaceOnFreeSquare(fullAttacker))
        {
            fullAttacker.SetElevation(10, "test");
            fullAttacker.AerialFlight.UnspentMoveSquares = 0;
            Assert(!FallingRules.LandsAtTurnEnd(fullAttacker) && FallingRules.StallsAtTurnEnd(fullAttacker),
                "One that made no move this turn (a full attack) has no movement left to land with: it stalls");
        }

        CharacterController poor = Create("AM_LandPoor", 2, 60, FlyManeuverability.Poor);
        if (PlaceOnFreeSquare(poor))
        {
            poor.SetElevation(10, "test");
            poor.AerialFlight.UnspentMoveSquares = 12;
            Assert(!FallingRules.LandsAtTurnEnd(poor) && FallingRules.StallsAtTurnEnd(poor),
                "A poor flier cannot dive in place (45-degree down angle): with movement left it is still too high to land, and stalls");
        }

        CharacterController high = Create("AM_LandHigh", 2, 60, FlyManeuverability.Average);
        if (PlaceOnFreeSquare(high))
        {
            high.SetElevation(15, "test");
            high.AerialFlight.UnspentMoveSquares = 1;
            Assert(!FallingRules.LandsAtTurnEnd(high) && FallingRules.StallsAtTurnEnd(high),
                "A 15-ft. dive costs 10 ft. (two squares at double down speed): 5 ft. of movement left is too little, so it stalls");
            high.AerialFlight.UnspentMoveSquares = 2;
            Assert(FallingRules.LandsAtTurnEnd(high), "With 10 ft. of movement left the 15-ft. dive fits: it lands");
            high.SetElevation(0, "test");
        }
    }

    /// <summary>
    /// DMG p.20 (batch 16 step 7 review): the minimum forward speed is half the flier's own fly speed, so a condition that
    /// stops it moving (dazed, fascinated) makes it miss the minimum rather than lifting it (delegated RAW reading 2026-12-02).
    /// </summary>
    private static void TestConditionsDoNotLiftMinimum()
    {
        CharacterController dazed = Create("AM_MinDazed", 2, 60, FlyManeuverability.Average);
        dazed.ApplyCondition(CombatConditionType.Dazed, 10, "test");
        Assert(Mathf.Approximately(AerialMovementRules.MinimumForwardFeet(dazed.Stats), 30f) && dazed.Stats.SpeedFeetFor(MovementMode.Fly) == 0,
            $"A dazed average flier (fly speed 0 now) still owes 30 ft. forward ({AerialMovementRules.MinimumForwardFeet(dazed.Stats)} ft.)");
        Assert(AerialMovementRules.MissesMinimumForwardSpeed(dazed) && FallingRules.LandsAtTurnEnd(dazed),
            "On the ground it flew nowhere: it misses the minimum and lands");
        if (PlaceOnFreeSquare(dazed))
        {
            dazed.SetElevation(10, "test");
            dazed.AerialFlight.UnspentMoveSquares = 12;
            Assert(!FallingRules.LandsAtTurnEnd(dazed) && FallingRules.StallsAtTurnEnd(dazed),
                "10 ft. up, dazed, it cannot dive to land: it stalls");
            dazed.SetElevation(0, "test");
        }

        CharacterController fascinated = Create("AM_MinFascinated", 2, 60, FlyManeuverability.Average);
        fascinated.ApplyCondition(CombatConditionType.Fascinated, 10, "test");
        Assert(AerialMovementRules.MissesMinimumForwardSpeed(fascinated) && FallingRules.LandsAtTurnEnd(fascinated),
            "A fascinated average flier on the ground misses the minimum and lands (it cannot hover)");
        if (PlaceOnFreeSquare(fascinated))
        {
            fascinated.SetElevation(10, "test");
            Assert(FallingRules.StallsAtTurnEnd(fascinated), "10 ft. up, fascinated, it stalls");
            fascinated.SetElevation(0, "test");
        }
    }

    /// <summary>
    /// PHB p.148, DMG p.20 (batch 16 step 7 review): taking off is part of a fly move, so a landed flier's own move is priced
    /// as a flier's (MovementTerrain.MovesFreeOfDifficultTerrain): difficult terrain neither slows its path nor bars its
    /// 5-foot step out of it, while it still stands in the zone (IgnoresDifficultTerrain, the standing question, is false).
    /// </summary>
    private static void TestLandedFlierMovesAsFlier()
    {
        GameManager gm = GameManager.Instance;
        CharacterController landed = Create("AM_LandedTerrain", 2, 60, FlyManeuverability.Average);
        CharacterController walker = Create("AM_WalkerTerrain", 6, 0, FlyManeuverability.None);
        if (!PlaceOnFreeSquare(landed))
        {
            Assert(false, "a free square for the landed flier");
            return;
        }
        landed.AerialFlight.Landed = true;
        Vector2Int here = landed.GridPosition;
        var next = new Vector2Int(here.x + 1, here.y);
        var cells = new List<Vector2Int> { here, next };
        gm.SetAreaDifficultTerrain(cells, true);
        try
        {
            Assert(!AerialMovementRules.IsFlying(landed) && !MovementTerrain.IgnoresDifficultTerrain(landed)
                   && MovementTerrain.MovesFreeOfDifficultTerrain(landed),
                "A landed flier stands on the ground (the zones' standing effects reach it) but moves as a flier");
            Assert(!SquareGridUtils.IsDifficultTerrainForMovement(landed, next) && !MovementTerrain.OccupiesDifficultTerrainAt(landed, here)
                   && SquareGridUtils.IsDifficultTerrainForMovement(walker, next),
                "Difficult terrain neither slows a landed flier's step nor holds it in its square (a walker's step is slowed)");
            FlightPlan plan = AerialMovementRules.PlanFlight(landed, here, new List<Vector2Int> { next }, 0, 0);
            Assert(plan.Ok && plan.CostSquares == 1, $"Its plan prices the step into difficult terrain as a flier's, 5 ft. ({plan.CostSquares * 5} ft.)");
        }
        finally
        {
            gm.SetAreaDifficultTerrain(cells, false);
            landed.AerialFlight.Landed = false;
        }
    }

    private static void TestSpacesShareSquareByHeight()
    {
        CharacterController low = Create("AM_ShareLow", 6, 0, FlyManeuverability.None);
        CharacterController high = Create("AM_ShareHigh", 2, 60, FlyManeuverability.Good);
        Assert(SquareGrid.SpacesMeetInHeight(high, 0, low), "Two Medium spaces on the ground meet");
        Assert(!SquareGrid.SpacesMeetInHeight(high, 5, low), "A Medium space 5 ft. up is above a Medium creature's: they share the square (DR7)");
        Assert(SquareGrid.SpacesMeetInHeight(null, 5, low), "No mover named: the flat rule");
    }

    private static void TestSpawnedFlier()
    {
        NPCDefinition template = NPCDatabase.Get("lantern_archon");
        if (template == null)
        {
            Assert(false, "lantern_archon exists in NPCDatabase");
            return;
        }
        var go = new GameObject("AerialTest_lantern_archon");
        CharacterController cc = go.AddComponent<CharacterController>();
        _created.Add(cc);
        GameManager.Instance.InitializeNPCFromDefinition(cc, template.Clone(), SpawnPos, null, null);
        Assert(cc.Stats != null && cc.Stats.FlySpeedFeet == 60 && cc.Stats.FlyManeuverability == FlyManeuverability.Perfect
               && cc.Stats.BaseSpeed == 0 && AerialMovementRules.IsFlying(cc) && cc.Stats.EffectiveSpeedFeet == 60,
            $"A spawned lantern archon flies at 60 ft. (perfect) with no land speed (MM p.16) ({(cc.Stats != null ? cc.Stats.EffectiveSpeedFeet : -1)} ft.)");
    }
}
}
