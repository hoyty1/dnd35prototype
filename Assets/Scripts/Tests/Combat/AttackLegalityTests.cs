using System.Collections.Generic;
using System.Reflection;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The one "may this creature directly attack that one" gate, AttackLegality.CanDirectlyAttack, and the ward save ledger,
/// WardSaveLedger (batch 12 step 12; CMB-092, CMB-093, CMB-104, AI-005; decision D6), as a pure table, for any attacker:
/// - Otiluke's Resilient Sphere blocks every kind of direct attack in both directions, not inside one sphere (PHB p.258);
/// - the Improved Grab hold bar refuses every attack on the held creature but not a spell (MM p.310, CMB-163);
/// - maneuver reach (PHB p.155-158): trip and grapple are unarmed melee touch attacks at natural reach, disarm and sunder
///   use the weapon's reach, so nothing at 10 ft without reach, and a longspear trips an adjacent foe but disarms only at
///   10 ft;
/// - the ledger: Predict never rolls; Commit rolls the Will save once per (attacker, casting) and keeps the result (a
///   failed save refuses every later attack on that creature, AoOs included; a new casting rolls again); a spell meets a
///   ward only when it is hostile, whatever the teams; Hide from Undead binds undead only, a mindless undead never sees
///   through it, an intelligent undead's one save is rolled at its perception step or first attack, a failure leaves the
///   creature unseen (total concealment) without losing an attack, and a success does not end the spell (PHB p.274, p.241).
/// - the AI attack guard, AiAttackGuard (batch 13 step 5, decision D1): reach and a reach weapon's dead zone (PHB p.112,
///   p.137), five increments thrown (PHB p.134), ammunition (PHB p.113), a loaded or reloadable crossbow (PHB p.114), a
///   ward save still to roll allowed with its risk, the sphere refused with the Ward bar.
/// - line of effect between two creatures, CreatureLineOfEffect (combat basics step 9, R10; PHB p.151, p.176): on the
///   ground some corner-to-corner line clear (a line grazing a wall's end passes), a diagonal wall and the gap between
///   two blocking squares meeting at a corner block, a creature aloft is judged on the one line between the middles, a
///   Resilient Sphere seals its squares, the cache follows the blockers, and AttackLegality refuses a target with total
///   cover with the Terrain bar (the AI guard too).
/// Dice are forced through ScenarioHooks.RollFilter. Play mode only: CharacterController.Init needs Awake (TST-009).
/// </summary>
public static class AttackLegalityTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<Object> _created = new List<Object>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== ATTACK LEGALITY TESTS (CMB-092, CMB-093, CMB-104, AI-005, D6) ==========");

        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        SpellDatabase.Init();
        ItemDatabase.Init();

        System.Func<int, string, int, int> savedFilter = ScenarioHooks.RollFilter;
        try
        {
            Run(TestSphereBothWays);
            Run(TestHoldBar);
            Run(TestManeuverReachUnarmed);
            Run(TestManeuverReachLongspear);
            Run(TestManeuverReachTripWeaponAndChosenHand);
            Run(TestDispelReachesSphere);
            Run(TestSanctuaryPredictAndCommit);
            Run(TestSanctuarySpellOnlyAgainstOpponents);
            Run(TestHideFromUndead);
            Run(TestAiGuardReachAndDeadZone);
            Run(TestAiGuardRangeIncrements);
            Run(TestAiGuardAmmunition);
            Run(TestAiGuardCrossbowLoad);
            Run(TestAiGuardWardAndSphere);
            Run(TestCharmLink);
            Run(TestLineOfEffectGroundCorners);
            Run(TestLineOfEffectDiagonalWallAndPinch);
            Run(TestLineOfEffectAloftUsesMiddles);
            Run(TestLineOfEffectSphere);
            Run(TestLineOfEffectCacheFollowsBlockers);
            Run(TestLineOfEffectGatesAttack);
            Run(TestSolidFogStopsRangedWeapons);
            Run(TestCoverFromWall);
            Run(TestCoverAdjacentMelee);
            Run(TestSoftCover);
            Run(TestSoftCoverAloft);
            Run(TestCoverImprovedPreciseShotAndAoO);
            Run(TestShootingIntoMelee);
            Run(TestReflexCover);
            Run(TestAttackAtBelievedSquare);
            Run(TestRandomStrikeInTheDark);
            Run(TestBothDiceAtTheUnseen);
            Run(TestPlayersSquareClick);
            Run(TestPlayersClickInTheDark);
            Run(TestPlayersClickOnABigFoe);
            Run(TestSquareAtAHeight);
            Run(TestGropeSquares);
            Run(TestGropeIsAnAttack);
            Run(TestGropeAboveOrBelow);
            Run(TestManeuverAtSquare);
            Run(TestRayAtSquare);
        }
        finally
        {
            ScenarioHooks.RollFilter = savedFilter;
            WardSaveLedger.Clear();
            foreach (Object o in _created)
                if (o != null)
                    global::Tests.Utilities.TestHelpers.Cleanup(o is Component comp ? comp.gameObject : o); // out of its grid cells first (TST-058)
            _created.Clear();
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Run(System.Action test)
    {
        try
        {
            WardSaveLedger.Clear();
            test();
        }
        catch (System.Exception ex)
        {
            Assert(false, $"{test.Method.Name} threw {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            ScenarioHooks.RollFilter = null;
        }
    }

    private static void Assert(bool condition, string testName, string detail)
        => Assert(condition, condition ? testName : testName + " (" + detail + ")");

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

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team)
    {
        var go = new GameObject($"{name}_GO");
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, 3, "Fighter", 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 8, 1, 18);
        controller.Init(stats, pos, null, null);
        inventory.Init(stats);
        controller.SetTeam(team);
        controller.GridPosition = pos;
        controller.StartNewTurn();
        _created.Add(controller);
        return controller;
    }

    private static void Equip(CharacterController c, ItemData item)
    {
        InventoryComponent inv = c.GetComponent<InventoryComponent>();
        inv.CharacterInventory.DirectEquip(item, EquipSlot.RightHand);
        inv.CharacterInventory.RecalculateStats();
    }

    private static ResilientSphereAreaEffect Sphere(params Vector2Int[] cells)
    {
        var go = new GameObject("AttackLegalityTests_Sphere");
        ResilientSphereAreaEffect sphere = go.AddComponent<ResilientSphereAreaEffect>();
        foreach (Vector2Int cell in cells)
            sphere.AffectedCells.Add(cell);
        AreaEffectManager.Instance.RegisterAreaEffect(sphere);
        _created.Add(sphere);
        return sphere;
    }

    private static void RemoveSphere(ResilientSphereAreaEffect sphere)
    {
        if (sphere == null)
            return;
        AreaEffectManager.Instance.UnregisterAreaEffect(sphere);
        Object.DestroyImmediate(sphere.gameObject);
    }

    private static System.Func<int, string, int, int> ForceSave(string effect, int value)
        => (sides, ctx, natural) => sides == 20 && ctx != null && ctx.Contains("save vs " + effect) ? value : natural;

    private static ActiveSpellEffect Ward(CharacterController target, string spellId, int dc)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId).Clone();
        var effect = new ActiveSpellEffect(spell, "Test Cleric", 5, target.Stats.CharacterName);
        if (spellId == SpellNames.SANCTUARY)
        {
            target.Stats.SanctuaryActive = true;
            target.Stats.SanctuaryDC = dc;
            target.Stats.ActiveSanctuaryEffect = effect;
        }
        else
        {
            target.Stats.HideFromUndeadActive = true;
            target.Stats.HideFromUndeadDC = dc;
            target.Stats.ActiveHideFromUndeadEffect = effect;
        }
        return effect;
    }

    // ── Line of effect between two creatures (combat basics step 9, R10) ───────────────────────

    /// <summary>A test blocker owning <see cref="Cells"/> with no top (a floor-to-ceiling wall); its own pair test is a straight crossing.</summary>
    private sealed class CellBlocker : ILineOfEffectBlocker
    {
        public readonly HashSet<Vector2Int> Cells = new HashSet<Vector2Int>();

        public CellBlocker(params Vector2Int[] cells)
        {
            foreach (Vector2Int c in cells)
                Cells.Add(c);
        }

        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => false;
        public HashSet<Vector2Int> GetBlockerCells() => Cells;
    }

    /// <summary>A test Resilient Sphere: its squares, and its own boundary test (a line in or out of it is blocked, PHB p.258).</summary>
    private sealed class SphereBlocker : ILineOfEffectBlocker
    {
        public readonly HashSet<Vector2Int> Cells = new HashSet<Vector2Int>();

        public SphereBlocker(Vector2Int centre)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    Cells.Add(centre + new Vector2Int(dx, dy));
        }

        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => Cells.Contains(from) != Cells.Contains(to);
        public HashSet<Vector2Int> GetBlockerCells() => Cells;
    }

    private static CreatureLineOfEffect.Space Sq(int x, int y, int bottomFeet = 0, int size = 1)
        => new CreatureLineOfEffect.Space(new Vector2Int(x, y), size, bottomFeet, 5f * size);

    private static bool Loe(CreatureLineOfEffect.Space a, CreatureLineOfEffect.Space b, bool spheres = true)
        => CreatureLineOfEffect.HasLineOfEffect(a, b, spheres);

    private static void WithBlocker(ILineOfEffectBlocker blocker, System.Action body)
    {
        LineOfEffectService.Register(blocker);
        try { body(); }
        finally { LineOfEffectService.Unregister(blocker); }
    }

    private static Vector2Int[] Column(int x, int y0, int y1)
    {
        var cells = new List<Vector2Int>();
        for (int y = y0; y <= y1; y++)
            cells.Add(new Vector2Int(x, y));
        return cells.ToArray();
    }

    private static void TestLineOfEffectGroundCorners()
    {
        Assert(Loe(Sq(1002, 1000), Sq(1008, 1000)), "LoE: no blocker, line of effect");
        WithBlocker(new CellBlocker(Column(1005, 990, 1010)), () =>
            Assert(!Loe(Sq(1002, 1000), Sq(1008, 1000)) && !Loe(Sq(1008, 1000), Sq(1002, 1000)),
                "LoE: a wall across the whole field blocks both ways (PHB p.176)"));
        WithBlocker(new CellBlocker(Column(1005, 1000, 1001)), () =>
        {
            Assert(!Loe(Sq(1002, 1000), Sq(1008, 1000)),
                "LoE: a wall whose end lies on the creatures' row blocks: every line touches its last section (PHB p.310; GRID-055)");
            Assert(Loe(Sq(1002, 1000), Sq(1008, 999)) && Loe(Sq(1008, 999), Sq(1002, 1000)),
                "LoE: a creature one row past the wall's end is reached round it, both ways (PHB p.310: any clear line)");
        });
        WithBlocker(new CellBlocker(new Vector2Int(1001, 1000)), () =>
        {
            Assert(!Loe(Sq(1000, 1000), Sq(1002, 1000)), "LoE: a wall one square wide stands between two creatures on either side of it in one row");
            Assert(Loe(Sq(1000, 1000), Sq(1000, 1001)) && Loe(Sq(1000, 1000), Sq(1001, 1001)) && Loe(Sq(1000, 1000), Sq(1000, 1005)),
                "LoE: its own corner does not cut off a creature that stands beside a wall");
        });
        WithBlocker(new CellBlocker(Column(1005, 999, 1001)), () =>
        {
            Assert(!Loe(Sq(1002, 1000), Sq(1008, 1000)),
                "LoE: a wall reaching a square past the creatures' row on both sides blocks");
            Assert(!Loe(Sq(1004, 1000), Sq(1006, 1000)),
                "LoE: a creature on each side right at a three-square wall has no clear line");
            Assert(Loe(Sq(1004, 1000), Sq(1004, 1001)) && Loe(Sq(1004, 1000), Sq(1005, 1002)),
                "LoE: neighbours on the same side, and a creature past the wall's end, are reached");
            Assert(Loe(Sq(1000, 1000, 0, 2), Sq(1006, 1002)),
                "LoE: a Large creature reaches out of any of its squares (PHB p.310)");
        });
        // A block of blocking squares across the row, then with its edge on the row: a line that touches the edge is not clear.
        var block = new List<Vector2Int>();
        for (int x = 1001; x <= 1002; x++)
            for (int y = 999; y <= 1002; y++)
                block.Add(new Vector2Int(x, y));
        WithBlocker(new CellBlocker(block.ToArray()), () =>
            Assert(!Loe(Sq(1000, 1000), Sq(1003, 1000)),
                "LoE: a line along the border between two blocking squares is blocked"));
        block.RemoveAll(c => c.y == 999);
        WithBlocker(new CellBlocker(block.ToArray()), () =>
        {
            Assert(!Loe(Sq(1000, 1000), Sq(1003, 1000)),
                "LoE: a block whose edge is the edge of the creatures' row blocks: touching an edge counts (PHB p.310)");
            Assert(Loe(Sq(1000, 999), Sq(1003, 999)), "LoE: one row further out the block is beside them, not between them");
        });
    }

    private static void TestLineOfEffectDiagonalWallAndPinch()
    {
        // A wall laid on a diagonal: every line from one side to the other passes a square or a point where two meet.
        WithBlocker(new CellBlocker(new Vector2Int(1000, 1000), new Vector2Int(1001, 1001), new Vector2Int(1002, 1002), new Vector2Int(1003, 1003),
                new Vector2Int(999, 999), new Vector2Int(1004, 1004)),
            () =>
            {
                Assert(!Loe(Sq(1000, 1003), Sq(1003, 1000)),
                    "LoE: a diagonal wall blocks as a straight one does (the line through the point where two of its squares meet is blocked)");
                Assert(Loe(Sq(1000, 1003), Sq(1000, 1002)), "LoE: two creatures on the same side of a diagonal wall");
            });
        // Two blocking squares meeting at the corner the two creatures share.
        WithBlocker(new CellBlocker(new Vector2Int(1001, 1000), new Vector2Int(1000, 1001)), () =>
        {
            Assert(!Loe(Sq(1000, 1000), Sq(1001, 1001)) && !Loe(Sq(1001, 1001), Sq(1000, 1000)),
                "LoE: no line slips between two blocking squares that meet at the corner two diagonal neighbours share");
            Assert(Loe(Sq(1000, 1000), Sq(999, 999)), "LoE: the same creature reaches its open diagonal");
        });
    }

    private static void TestLineOfEffectAloftUsesMiddles()
    {
        // Floor-to-ceiling stub (no top): aloft the same lines are tried as on the ground, each between the two middle heights.
        WithBlocker(new CellBlocker(Column(1005, 1000, 1001)), () =>
        {
            Assert(!Loe(Sq(1002, 1000), Sq(1008, 1000)) && !Loe(Sq(1002, 1000), Sq(1008, 1000, 30)) && !Loe(Sq(1002, 1000, 15), Sq(1008, 1000)),
                "LoE aloft: a wall that blocks on the ground blocks as well with either creature aloft");
            Assert(Loe(Sq(1002, 1002, 30), Sq(1008, 1002, 30)), "LoE aloft: past the wall's end is clear");
            Assert(Loe(Sq(1002, 1002), Sq(1008, 1001)) && Loe(Sq(1002, 1002, 15), Sq(1008, 1001)) && Loe(Sq(1002, 1002), Sq(1008, 1001, 30)),
                "LoE aloft: round the wall's end a flier is reached as one on the ground is, though the line between the middles meets the wall (GRID-056)");
        });
    }

    private static void TestLineOfEffectSphere()
    {
        WithBlocker(new SphereBlocker(new Vector2Int(1020, 1000)), () =>
        {
            Assert(!Loe(Sq(1020, 1000), Sq(1025, 1000)) && !Loe(Sq(1025, 1000), Sq(1020, 1000)),
                "LoE sphere: nothing passes the sphere's boundary, either way (PHB p.258)");
            Assert(Loe(Sq(1020, 1000), Sq(1025, 1000), spheres: false),
                "LoE sphere: a caller that tests the boundary itself (AttackLegality's Sphere check) leaves it out");
            Assert(Loe(Sq(1019, 1000), Sq(1021, 1001)), "LoE sphere: two creatures inside the same sphere");
            Assert(!Loe(Sq(1017, 1000), Sq(1023, 1000)), "LoE sphere: the sphere's squares block a line between two creatures outside it");
            Assert(Loe(Sq(1017, 1000), Sq(1017, 1005)), "LoE sphere: a line that misses the sphere");
        });
    }

    private static void TestLineOfEffectCacheFollowsBlockers()
    {
        var wall = new CellBlocker(new Vector2Int(1050, 1060)); // off the creatures' row at first
        WithBlocker(wall, () =>
        {
            bool before = Loe(Sq(1048, 1050), Sq(1052, 1050));
            foreach (Vector2Int c in Column(1050, 1040, 1060))
                wall.Cells.Add(c);
            bool stale = Loe(Sq(1048, 1050), Sq(1052, 1050));
            LineOfEffectService.NotifyBlockersChanged();
            bool after = Loe(Sq(1048, 1050), Sq(1052, 1050));
            Assert(before && !after, "LoE cache: a blocker change drops the cached answers (LineOfEffectService.Version)", $"before={before} stale={stale} after={after}");
        });
    }

    private static void TestLineOfEffectGatesAttack()
    {
        var a = Create("AL_LoeA", new Vector2Int(5, 3), CharacterTeam.Player);
        var b = Create("AL_LoeB", new Vector2Int(5, 8), CharacterTeam.Enemy);
        var wall = new CellBlocker();
        for (int x = -5; x <= 15; x++)
            wall.Cells.Add(new Vector2Int(x, 5));
        Assert(AttackLegality.Check(a, b, DirectAttackKind.Spell, null, AttackLegalityChecks.LineOfEffect).Ok,
            "LoE gate: no wall, the spell target is legal");
        WithBlocker(wall, () =>
        {
            Legality spell = AttackLegality.Check(a, b, DirectAttackKind.Spell, null, AttackLegalityChecks.All);
            Assert(!spell.Ok && spell.Bar == LegalityBar.Terrain, "LoE gate: a target with total cover is refused with the Terrain bar (PHB p.151, p.176)", spell.Reason);
            Equip(a, ItemDatabase.CloneItem(ItemID.WeaponLongbow));
            Legality guard = AiAttackGuard.CheckTarget(a, b, null);
            Assert(!guard.Ok && guard.Bar == LegalityBar.Terrain, "LoE gate: the AI attack guard refuses the shot with the Terrain bar", guard.Reason);
        });
        Assert(AiAttackGuard.CheckTarget(a, b, null).Bar != LegalityBar.Terrain, "LoE gate: the wall gone, no terrain bar");
    }

    // ── Solid Fog and ranged weapons (batch 17 step 4b, SPL-469) ───────────────────────

    private static void TestSolidFogStopsRangedWeapons()
    {
        var a = Create("AL_FogA", new Vector2Int(5, 3), CharacterTeam.Player);
        var b = Create("AL_FogB", new Vector2Int(5, 8), CharacterTeam.Enemy);
        ItemData bow = ItemDatabase.CloneItem(ItemID.WeaponLongbow), dagger = ItemDatabase.CloneItem(ItemID.WeaponDagger);
        bool Stopped(ItemData weapon, AttackMode mode)
            => AttackLegality.Check(a, b, DirectAttackKind.Weapon, new AttackIntent { Mode = mode, Weapon = weapon }, AttackLegalityChecks.LineOfEffect).Bar == LegalityBar.Terrain;
        string Look() => (Stopped(bow, AttackMode.Ranged) ? "bow " : "") + (Stopped(dagger, AttackMode.Thrown) ? "throw " : "") + (Stopped(dagger, AttackMode.Melee) ? "melee " : "")
            + (AttackLegality.Check(a, b, DirectAttackKind.Spell, null, AttackLegalityChecks.LineOfEffect).Ok ? "" : "spell");
        void Expect(string want, string what) => Assert(Look() == want, what, "stopped: " + Look());

        Expect("", "No fog stops nothing");
        TestHelpers.InZone<SolidFogAreaEffect>(3, 7, 2, 4, () => Expect("bow throw ", "Solid Fog on the archer stops a bow and a thrown dagger, no melee blow and no ray (PHB p.281)"));
        TestHelpers.InZone<SolidFogAreaEffect>(3, 7, 7, 9, () => Expect("bow throw ", "Solid Fog on the target too"));
        TestHelpers.InZone<SolidFogAreaEffect>(-3, 15, 5, 5, () => Expect("bow throw ", "And between them, when every line crosses it"));
        TestHelpers.InZone<SolidFogAreaEffect>(6, 9, 5, 6, () => Expect("", "Beside the straight lines it stops nothing"));
        TestHelpers.InZone<FogCloudAreaEffect>(-3, 15, 2, 9, () => Expect("", "A Fog Cloud stops no missile (PHB p.232)"));
        // The weapon that attacks decides, not the one in the main hand: a javelin there, a dagger in the off hand; and a
        // natural attack beside a bow.
        Equip(a, ItemDatabase.CloneItem(ItemID.WeaponJavelin));
        TestHelpers.InZone<SolidFogAreaEffect>(3, 7, 2, 9, () =>
        {
            Expect("bow throw ", "A javelin in the main hand changes nothing for a dagger's melee blow, nor for its throw");
            Assert(AttackLegality.Check(a, b, DirectAttackKind.Weapon, AttackIntent.ForNaturalBesideWeapon(), AttackLegalityChecks.LineOfEffect).Ok,
                "Nor for a natural attack beside it");
            Assert(!AttackLegality.Check(a, b, DirectAttackKind.Weapon, AttackIntent.ForUi(GameManager.Instance, a), AttackLegalityChecks.LineOfEffect).Ok,
                "The javelin itself is stopped");
        });
        TestHelpers.InZone<SolidFogAreaEffect>(-3, 15, 5, 5, () =>
        {
            a.SetElevation(40, "test");
            b.SetElevation(40, "test");
            Expect("", "Two fliers shoot over a fog 20 ft. high");
            a.SetElevation(0, "test");
            b.SetElevation(0, "test");
            a.Stats.FreedomOfMovementActive = true;
            Expect("bow throw ", "Freedom of Movement does not carry an arrow through it (DR29)");
            a.Stats.FreedomOfMovementActive = false;
        });
    }

    // ── Cover (combat basics step 10, R2, R10; CoverRules, ShootingIntoMeleeRules) ───────────────────────

    private static CoverKind CoverOf(CharacterController a, CharacterController t, bool ranged, params CharacterController[] all)
        => CoverRules.AgainstAttack(a, t, ranged, new List<CharacterController>(all));

    private static void TestCoverFromWall()
    {
        var a = Create("CV_WallA", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var t = Create("CV_WallT", new Vector2Int(1006, 1000), CharacterTeam.Enemy);
        Assert(CoverOf(a, t, true, a, t) == CoverKind.None, "Cover: nothing between, no cover");
        // Past a wall's end a line is clear (line of effect), but from every corner some line to a corner of the target's
        // square crosses it (PHB p.150-151). On the wall's own row there is none (PHB p.310; GRID-055): total cover.
        var past = Create("CV_WallPast", new Vector2Int(1006, 1001), CharacterTeam.Enemy);
        WithBlocker(new CellBlocker(Column(1003, 1001, 1004)), () =>
        {
            Assert(CreatureLineOfEffect.HasLineOfEffect(a, past), "Cover: past the wall's end there is line of effect");
            Assert(CoverOf(a, past, true, a, past) == CoverKind.Hard, "Cover: a wall across part of the lines gives cover to a ranged attack (+4)");
            Assert(CoverRules.AttackArmorClassBonus(a, past, true, new List<CharacterController> { a, past }) == CoverRules.ArmorClassBonus,
                "Cover: the AC bonus is +4 (PHB p.151 Table 8-6)");
            past.SetElevation(10, "test");
            Assert(CoverOf(a, past, true, a, past) == CoverKind.Hard, "Cover: the same wall gives a flier behind its end the same cover (GRID-056)");
            past.SetElevation(0, "test");
        });
        WithBlocker(new CellBlocker(Column(1003, 1000, 1004)), () =>
            Assert(CoverOf(a, t, true, a, t) == CoverKind.Total, "Cover: a wall whose last section stands on the row between them is total cover"));
        WithBlocker(new CellBlocker(Column(1003, 1002, 1004)), () =>
            Assert(CoverOf(a, t, true, a, t) == CoverKind.None, "Cover: a wall off the lines between them gives none"));
        WithBlocker(new CellBlocker(Column(1003, 990, 1010)), () =>
            Assert(CoverOf(a, t, true, a, t) == CoverKind.Total, "Cover: a wall across the whole field is total cover"));
    }

    private static void TestCoverAdjacentMelee()
    {
        var a = Create("CV_AdjA", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var diag = Create("CV_AdjDiag", new Vector2Int(1001, 1001), CharacterTeam.Enemy);
        var side = Create("CV_AdjSide", new Vector2Int(1001, 1000), CharacterTeam.Enemy);
        Equip(a, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        // Round a wall's corner: some line from the attacker's square to the target's goes through the wall (PHB p.151).
        WithBlocker(new CellBlocker(new Vector2Int(1001, 1000)), () =>
            Assert(CoverOf(a, diag, false, a, diag) == CoverKind.Hard, "Cover: a melee attack round a wall's corner meets cover"));
        WithBlocker(new CellBlocker(new Vector2Int(1000, 1001)), () =>
            Assert(CoverOf(a, side, false, a, side) == CoverKind.None, "Cover: a wall beside two adjacent creatures gives none"));
        var body = Create("CV_AdjBody", new Vector2Int(1000, 1001), CharacterTeam.Player);
        Assert(CoverOf(a, diag, false, a, diag, body) == CoverKind.None, "Cover: an adjacent melee attack takes no soft cover (PHB p.151)");
    }

    private static void TestSoftCover()
    {
        var a = Create("CV_SoftA", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var t = Create("CV_SoftT", new Vector2Int(1004, 1000), CharacterTeam.Enemy);
        var body = Create("CV_SoftBody", new Vector2Int(1002, 1000), CharacterTeam.Enemy);
        var off = Create("CV_SoftOff", new Vector2Int(1002, 1003), CharacterTeam.Player);
        Assert(CoverOf(a, t, true, a, t, body) == CoverKind.Soft, "Soft cover: a creature on the line gives the target cover against a ranged attack (R2)");
        Assert(CoverOf(a, t, true, a, t, off) == CoverKind.None, "Soft cover: a creature off the lines gives none");
        var reachT = Create("CV_SoftReachT", new Vector2Int(1000, 1002), CharacterTeam.Enemy);
        var between = Create("CV_SoftBetween", new Vector2Int(1000, 1001), CharacterTeam.Player);
        Assert(CoverOf(a, reachT, false, a, reachT, between) == CoverKind.Soft,
            "Soft cover: a reach attack over a creature uses the ranged rule (PHB p.151)");
        // The AI's hit estimate reads the same term (FactKey.CoverFromObserver; combat basics step 10).
        Equip(a, ItemDatabase.CloneItem(ItemID.WeaponLongbow));
        var provider = new DND35.AI.Knowledge.OmniscientKnowledgeProvider(() => new List<CharacterController> { a, t, body, off });
        Assert(provider.GetView(a, t).Get(DND35.AI.Knowledge.FactKey.CoverFromObserver).Number == CoverRules.ArmorClassBonus
            && provider.GetView(a, off).Get(DND35.AI.Knowledge.FactKey.CoverFromObserver).Number == 0,
            "Soft cover: the AI's CoverFromObserver fact is the attack's cover bonus (4 behind the creature, 0 in the open)");
        Equip(a, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        Assert(provider.GetView(a, t).Get(DND35.AI.Knowledge.FactKey.CoverFromObserver).Number == 0,
            "Soft cover: a melee observer out of reach reads no cover (it attacks from the square it moves to)");
        body.Stats.CurrentHP = -20;
        Assert(body.Stats.IsDead && CoverOf(a, t, true, a, t, body) == CoverKind.None, "Soft cover: a dead creature gives none");
    }

    private static void TestSoftCoverAloft()
    {
        var a = Create("CV_AloftA", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var flier = Create("CV_AloftFlier", new Vector2Int(1004, 1000), CharacterTeam.Enemy);
        var ground = Create("CV_AloftGround", new Vector2Int(1005, 1000), CharacterTeam.Enemy);
        var body = Create("CV_AloftBody", new Vector2Int(1002, 1000), CharacterTeam.Enemy);
        flier.SetElevation(15, "test");
        try
        {
            // The one middle line climbs over a creature on the ground (R10).
            Assert(CoverOf(a, flier, true, a, flier, body) == CoverKind.None, "Soft cover aloft: the middle line passes over a creature on the ground");
            body.SetElevation(10, "test");
            Assert(CoverOf(a, flier, true, a, flier, body) == CoverKind.Soft, "Soft cover aloft: a creature aloft on the middle line gives soft cover");
            // The same creature 10 ft up between the archer and a creature on the ground beside the flier.
            Assert(CoverOf(a, ground, true, a, ground, body) == CoverKind.None,
                "Soft cover: a creature aloft gives none between two creatures on the ground (R10)");
            body.SetElevation(0, "test");
            Assert(CoverOf(a, ground, true, a, ground, body) == CoverKind.Soft,
                "Soft cover: the same creature on the ground gives soft cover");
        }
        finally
        {
            flier.SetElevation(0, "test");
            body.SetElevation(0, "test");
        }
    }

    private static void TestCoverImprovedPreciseShotAndAoO()
    {
        var a = Create("CV_IpsA", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var t = Create("CV_IpsT", new Vector2Int(1004, 1000), CharacterTeam.Enemy);
        var body = Create("CV_IpsBody", new Vector2Int(1002, 1000), CharacterTeam.Enemy);
        var all = new List<CharacterController> { a, t, body };
        a.Stats.AddFeat("Improved Precise Shot");
        int bonus = CoverRules.AttackArmorClassBonus(a, t, true, out CoverKind kind, out bool ignored, all);
        Assert(bonus == 0 && ignored && kind == CoverKind.Soft, "Cover: Improved Precise Shot ignores anything short of total cover (PHB p.98)",
            "bonus " + bonus + " ignored " + ignored + " kind " + kind);
        WithBlocker(new CellBlocker(Column(1002, 990, 1010)), () =>
            Assert(CoverRules.AgainstAttack(a, t, true, all) == CoverKind.Total, "Cover: total cover stays total with the feat"));

        // No attack of opportunity against an opponent with cover (PHB p.151): a reach threatener over a creature.
        var reacher = Create("CV_AoOReach", new Vector2Int(1010, 1000), CharacterTeam.Enemy);
        var mover = Create("CV_AoOMover", new Vector2Int(1010, 1002), CharacterTeam.Player);
        var between = Create("CV_AoOBetween", new Vector2Int(1010, 1001), CharacterTeam.Enemy);
        Assert(CoverRules.BlocksAttackOfOpportunity(reacher, mover, new List<CharacterController> { reacher, mover, between }),
            "Cover: no attack of opportunity at reach over a creature (soft cover, PHB p.151)");
        Assert(!CoverRules.BlocksAttackOfOpportunity(reacher, between, new List<CharacterController> { reacher, mover, between }),
            "Cover: an adjacent foe with no wall between can be attacked");
        Assert(CoverRules.BlocksAttackOfOpportunityAt(reacher, mover, new Vector2Int(1010, 1002), 0, new List<CharacterController> { reacher, mover, between })
            && !CoverRules.BlocksAttackOfOpportunityAt(reacher, mover, new Vector2Int(1012, 1000), 0, new List<CharacterController> { reacher, mover, between }),
            "Cover: the square a mover leaves decides (behind the creature, cover; beside the reacher in the open, none)");
    }

    private static void TestShootingIntoMelee()
    {
        var archer = Create("SIM_Archer", new Vector2Int(1000, 1000), CharacterTeam.Player);
        var friend = Create("SIM_Friend", new Vector2Int(1005, 1003), CharacterTeam.Player);
        var foe = Create("SIM_Foe", new Vector2Int(1006, 1003), CharacterTeam.Enemy);
        Equip(friend, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        Equip(foe, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        var all = new List<CharacterController> { archer, friend, foe };
        Assert(ShootingIntoMeleeRules.IsShootingIntoMelee(archer, foe, all)
            && ShootingIntoMeleeRules.Modifier(archer, foe, true, out bool negated, all) == -4 && !negated,
            "Into melee: a foe beside a friend that threatens it takes the -4 (PHB p.140)");
        Assert(ShootingIntoMeleeRules.Modifier(archer, foe, false, out _, all) == 0, "Into melee: no penalty on a melee attack");

        // Either threatens the other: a friend with no melee weapon is still engaged by a foe that threatens it.
        Equip(friend, ItemDatabase.CloneItem(ItemID.WeaponLongbow));
        Assert(ShootingIntoMeleeRules.IsShootingIntoMelee(archer, foe, all), "Into melee: the foe threatening the friend is enough (either threatens the other)");
        Equip(friend, ItemDatabase.CloneItem(ItemID.WeaponLongsword));

        // A paralyzed (helpless) foe nobody is attacking is not engaged (PHB p.140).
        foe.ApplyConditionDirect(CombatConditionType.Paralyzed, 3, "cb10 test");
        Assert(ShootingIntoMeleeRules.IsImmobilized(foe) && !ShootingIntoMeleeRules.IsShootingIntoMelee(archer, foe, all),
            "Into melee: a paralyzed foe not being attacked is not engaged");
        foe.RemoveConditionDirect(CombatConditionType.Paralyzed);
        foe.RemoveConditionDirect(CombatConditionType.Helpless);
        Assert(!ShootingIntoMeleeRules.IsImmobilized(foe), "Into melee: the paralysis gone, the foe moves again");

        // 10 ft or more from the nearest friend: no penalty, engaged or not (a reach friend).
        friend.GridPosition = new Vector2Int(1004, 1003);
#pragma warning disable CS0618 // the longspear has no ItemID value; the string id is the only key
        Equip(friend, ItemDatabase.CloneItem(ItemIDs.LONGSPEAR));
#pragma warning restore CS0618
        Assert(ShootingIntoMeleeRules.AreEngagedInMelee(friend, foe) && !ShootingIntoMeleeRules.IsShootingIntoMelee(archer, foe, all),
            "Into melee: a foe 10 ft from the nearest friend takes no penalty, though engaged (PHB p.140)");

        archer.Stats.AddFeat("Precise Shot");
        friend.GridPosition = new Vector2Int(1005, 1003);
        Equip(friend, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        Assert(ShootingIntoMeleeRules.Modifier(archer, foe, true, out bool cancelled, all) == 0 && cancelled,
            "Into melee: Precise Shot cancels the penalty (PHB p.98)");
    }

    private static void TestReflexCover()
    {
        var saver = Create("CV_Saver", new Vector2Int(1006, 1000), CharacterTeam.Player);
        var breather = Create("CV_Breather", new Vector2Int(1000, 1000), CharacterTeam.Enemy);
        CoverOrigin point = CoverOrigin.AtIntersection(new GridIntersection(1002, 1002), 0);
        Assert(!CoverRules.HasReflexCover(point, saver), "Reflex cover: no wall, no cover");
        WithBlocker(new CellBlocker(new Vector2Int(1004, 1001), new Vector2Int(1004, 1002)), () =>
        {
            Assert(CoverRules.HasReflexCover(point, saver), "Reflex cover: a wall across some lines from the point of origin gives cover (PHB p.151)");
            SaveContext ctx = SaveContext.CreatureAbility("test burst").WithEffectOrigin(point);
            int reflex = SaveRules.SituationalBonus(saver.Stats, SavingThrowType.Reflex, ctx, out string sources);
            int fort = SaveRules.SituationalBonus(saver.Stats, SavingThrowType.Fortitude, ctx, out _);
            Assert(reflex == CoverRules.ReflexSaveBonus && sources.Contains("cover") && fort == 0,
                "Reflex cover: +2 on the Reflex save only, through SaveRules.SituationalBonus", "reflex " + reflex + " (" + sources + "), fort " + fort);
        });
        saver.GridPosition = new Vector2Int(1006, 1001);
        WithBlocker(new CellBlocker(Column(1003, 1001, 1004)), () =>
        {
            Assert(CoverRules.HasReflexCover(CoverOrigin.FromCreature(breather), saver),
                "Reflex cover: a breath from beyond a wall's end (the breather's best corner) meets cover");
            breather.SetElevation(15, "test");
            Assert(CoverRules.HasReflexCover(CoverOrigin.FromCreature(breather), saver), "Reflex cover: the same with the breather aloft (GRID-056)");
            breather.SetElevation(0, "test");
        });
        saver.GridPosition = new Vector2Int(1006, 1000);
        Create("CV_SaverSoft", new Vector2Int(1003, 1000), CharacterTeam.Player);
        Assert(!CoverRules.HasReflexCover(CoverOrigin.FromCreature(breather), saver), "Reflex cover: soft cover gives no Reflex bonus (PHB p.151)");
        Assert(CoverRules.IsSpread(SpellDatabase.GetSpell(SpellNames.FIREBALL)) && !CoverRules.IsSpread(SpellDatabase.GetSpell(SpellNames.LIGHTNING_BOLT)),
            "Reflex cover: Fireball is a spread (no cover bonus, PHB p.175), Lightning Bolt is not");
    }

    // ── Attacks at a square (batch 17 step 8; R4, R11, DR10, DR11) ──────

    private static Legality AtSquare(CharacterController a, CharacterController t, out AttackAim aim)
        => SquareAttackRules.Check(a, t, DirectAttackKind.Weapon, null, AttackLegalityChecks.All, stepRange: false, out aim);

    /// <summary>What a player's click on a square attacks (GameManager.PickAttackAt), with whatever is in the cell.</summary>
    private static AttackPick Click(CharacterController a, int x, int y, params CharacterController[] inCell)
    {
        var go = new GameObject("AL_Cell");
        try
        {
            SquareCell cell = go.AddComponent<SquareCell>();
            cell.Init(x, y);
            foreach (CharacterController c in inCell)
                cell.AddOccupant(c);
            return GameManager.PickAttackAt(a, cell, a.IsTargetInCurrentWeaponRange);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    private static Legality Judge(CharacterController a, AttackPick pick, out AttackAim aim)
        => SquareAttackRules.Check(a, pick.Target, pick.Square, DirectAttackKind.Weapon, null, AttackLegalityChecks.All, stepRange: false, out aim);

    /// <summary>The player's click (batch 17 step 8b): a creature it sees, the foe it believes there, or the square itself.</summary>
    private static void TestPlayersSquareClick()
    {
        CharacterController a = Swordsman("AL_ClickA", -40, -80), t = Create("AL_ClickT", new Vector2Int(-39, -80), CharacterTeam.Enemy);
        CharacterController friend = Create("AL_ClickFriend", new Vector2Int(-40, -79), CharacterTeam.Player);
        GameManager gm = GameManager.Instance;
        gm.PCs.Add(a);
        gm.PCs.Add(friend);
        gm.NPCs.Add(t);
        try
        {
            LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
            AttackPick pick = Click(a, -39, -80, t);
            Assert(pick.Target == t && !AttackSquare.IsFree(pick.Square), "Click: a foe it sees is attacked as a creature");
            Assert(Click(a, -40, -79, friend).Target == friend, "Click: so is a friend");
            pick = Click(a, -41, -80);
            Assert(pick.Square?.Coords == new Vector2Int(-41, -80) && Judge(a, pick, out AttackAim aim).Ok && aim.Meant == null && !aim.Random && aim.Feet == 0, "Click: any square in reach may be attacked, at the attacker's own height");
            Assert(Judge(a, Click(a, -37, -80), out _).Bar == LegalityBar.Reach, "Click: not one out of reach");
            Assert(Click(a, -40, -80).IsNone, "Click: nor its own");
            Place(t, -37, -80);
            Assert(Click(a, -37, -80, t).IsNone, "Click: a creature it sees out of reach is no square to strike at");

            Place(t, -39, -80);
            Hide(t);
            knows.ForgetTarget(t);
            pick = Click(a, -39, -80, t);
            Assert(pick.Square?.Coords == new Vector2Int(-39, -80) && AttackSquare.IsFree(pick.Square), "Click: with no idea of the unseen foe the click names the square, not the foe");
            Judge(a, pick, out aim);
            SquareAttackRules.FindStruck(aim, a, pick.Target, DirectAttackKind.Weapon, null, ranged: false);
            Assert(aim.Struck == t, "Click: and strikes whoever is there (DMG p.295)");
            Assert(!SquareAttackRules.SuspectsAnUnseenFoe(a), "Click: it has no cause to suspect anybody");

            t.SetElevation(5, "test");
            knows.Pinpoint(t);
            Place(t, -37, -80);
            t.SetElevation(0, "test");
            pick = Click(a, -39, -80);
            Assert(pick.Target == t && !AttackSquare.IsFree(pick.Square) && Judge(a, pick, out aim).Ok && aim.Feet == 5 && aim.Meant == t, "Click: where it believes the foe to be, the attack goes to that height");
            Assert(SquareAttackRules.SuspectsAnUnseenFoe(a), "Click: now it has");
            pick = Click(a, -37, -80, t);
            Assert(AttackSquare.IsFree(pick.Square) && Judge(a, pick, out _).Bar == LegalityBar.Reach, "Click: the foe's true square is a square like any other");
            pick = Click(a, -39, -80, friend);
            Assert(pick.Target == t, "Click: a foe it has just pinpointed comes before a friend in the same square");
            knows.BeginTurn();
            Assert(Click(a, -39, -80, friend).Target == friend, "Click: one it only remembers does not");
        }
        finally
        {
            gm.PCs.Remove(a);
            gm.PCs.Remove(friend);
            gm.NPCs.Remove(t);
        }
        Object.DestroyImmediate(friend.gameObject);
    }

    /// <summary>The player's click in the dark (R4, DR10; DMG p.302).</summary>
    private static void TestPlayersClickInTheDark()
    {
        CharacterController a = Swordsman("AL_DarkClickA", -40, -100), t = Create("AL_DarkClickT", new Vector2Int(-39, -100), CharacterTeam.Enemy);
        GameManager gm = GameManager.Instance;
        gm.PCs.Add(a);
        gm.NPCs.Add(t);
        try
        {
            LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
            global::Tests.Utilities.TestHelpers.InLight(LightLevel.Dark, () =>
            {
                knows.Pinpoint(t);
                AttackAim aim;
                Assert(Judge(a, Click(a, -39, -100, t), out aim).Ok && !aim.Random && aim.Meant == t, "Dark click: a square where it believes a foe to be is struck");
                Assert(Judge(a, Click(a, -41, -100), out aim).Ok && aim.Random && aim.Meant == null, "Dark click: any other goes astray (DMG p.302)");
                knows.ForgetTarget(t);
                Assert((ManyshotRules.TargetRefusal(a, t) ?? "").Contains("does not know where"), "Dark click: a Manyshot needs one target, so it goes at no foe the archer has no idea of (PHB p.97)");
                Assert(Judge(a, Click(a, -39, -100, t), out aim).Ok && aim.Random, "Dark click: the foe's own square too, when it has no idea of the foe");
                Assert(!Judge(a, Click(a, -37, -100), out aim).Ok && aim == null, "Dark click: a click out of reach strikes nowhere");
                a.ApplyCondition(CombatConditionType.Blinded, 2, "test");
                Assert(Judge(a, Click(a, -41, -100), out aim).Ok && !aim.Random, "Dark click: one that is blinded chooses its square (DR10)");
                a.RemoveCondition(CombatConditionType.Blinded);
            });
            global::Tests.Utilities.TestHelpers.InLight(LightLevel.Dark, () =>
                Assert(Judge(a, Click(a, -41, -100), out AttackAim aim).Ok && !aim.Random, "Dark click: a square it can see into is struck as chosen"),
                new LightSource("Ember", 0, 5).LyingAt(new Vector2Int(-42, -100)));
        }
        finally
        {
            gm.PCs.Remove(a);
            gm.NPCs.Remove(t);
        }
    }

    /// <summary>The square clicked of a big foe's believed space is the one attacked (DMG p.295), not the nearest.</summary>
    private static void TestPlayersClickOnABigFoe()
    {
        CharacterController a = Swordsman("AL_BigClickA", -40, -120), t = Create("AL_BigClickT", new Vector2Int(-39, -120), CharacterTeam.Enemy);
        CharacterController friend = Create("AL_BigClickFriend", new Vector2Int(-39, -120), CharacterTeam.Player);
        t.Stats.CurrentSizeCategory = SizeCategory.Large;
        GameManager gm = GameManager.Instance;
        gm.PCs.Add(a);
        gm.NPCs.Add(t);
        try
        {
            Hide(t);
            LastKnownPositionTracker.Ensure(a).Pinpoint(t);
            AttackPick pick = Click(a, -39, -119);
            AttackAim aim = null;
            Assert(pick.Target == t && !AttackSquare.IsFree(pick.Square) && Judge(a, pick, out aim).Ok && aim.Square == new Vector2Int(-39, -119) && aim.Meant == t,
                "Big foe: the square clicked of its believed space is attacked");
            Assert(AtSquare(a, t, out AttackAim nearest).Ok && nearest != null && nearest.Square == new Vector2Int(-39, -120), "Big foe: with no square picked, the nearest");
            Assert(Judge(a, Click(a, -38, -119), out _).Bar == LegalityBar.Reach, "Big foe: a square of it out of reach is refused");

            Place(t, -39, -119);
            Assert(SquareAttackRules.OccupantOf(aim.Square, aim.Feet, a, t) == t && SquareAttackRules.OccupantOf(nearest.Square, nearest.Feet, a, t) == null,
                "Big foe: it has slipped along by a square, and only the clicked one finds it");

            gm.PCs.Add(friend);
            Assert(!AtSquare(a, t, out _).Ok && Judge(a, Click(a, -39, -119), out _).Ok, "Big foe: a friend in the nearest square bars that one only");
            gm.PCs.Remove(friend);

#pragma warning disable CS0618 // the longspear has no ItemID value
            Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSPEAR));
#pragma warning restore CS0618
            Assert(Judge(a, Click(a, -38, -120), out _).Bar == LegalityBar.Reach && Judge(a, Click(a, -39, -120), out _).Bar == LegalityBar.Reach,
                "Big foe: beside its believed space a longspear strikes none of its squares (PHB p.113)");
            LastKnownPositionTracker.Ensure(a).ForgetTarget(t);
            Assert(Judge(a, Click(a, -38, -119), out aim).Ok && aim.Square == new Vector2Int(-38, -119), "Big foe: with no idea of it the longspear may go into a square 10 ft. off");
            SquareAttackRules.FindStruck(aim, a, t, DirectAttackKind.Weapon, null, ranged: false);
            Assert(aim.Struck == null, "Big foe: and finds nobody, as the foe there fills an adjacent square too");
            Place(t, -39, -120);
            LastKnownPositionTracker.Ensure(a).Pinpoint(t);
            Assert(MoveAttackMoveRules.CanAttackFrom(a, MoveAttackMoveKind.SpringAttack, t, new Vector2Int(-41, -120), 0)
                && !MoveAttackMoveRules.CanAttackFrom(a, MoveAttackMoveKind.SpringAttack, t, new Vector2Int(-41, -120), 0, new Vector2Int(-38, -120)),
                "Big foe: a split move's attack is judged at the square picked too");
        }
        finally
        {
            gm.PCs.Remove(a);
            gm.PCs.Remove(friend);
            gm.NPCs.Remove(t);
        }
        Object.DestroyImmediate(friend.gameObject);
    }

    /// <summary>A free square may be struck at a given height: the player's touch at a foe that hovers beside a blinded caster.</summary>
    private static void TestSquareAtAHeight()
    {
        CharacterController a = Swordsman("AL_HeightA", -40, -140), t = Create("AL_HeightT", new Vector2Int(-39, -140), CharacterTeam.Enemy);
        GameManager gm = GameManager.Instance;
        gm.NPCs.Add(t);
        try
        {
            t.SetElevation(5, "test");
            a.ApplyCondition(CombatConditionType.Blinded, 2, "test");
            LastKnownPositionTracker.Ensure(a).ForgetTarget(t);
            Assert(StruckAt(a, t, 5) == t, "Height: a touch at the height of a hovering foe finds it");
            Assert(StruckAt(a, t, null) == null, "Height: one at the attacker's own does not");
            Assert(SquareAttackRules.CheckSquare(a, t.GridPosition, 15, DirectAttackKind.Touch, null, out _).Bar == LegalityBar.Reach, "Height: nor is a height out of reach allowed");
        }
        finally
        {
            gm.NPCs.Remove(t);
        }
    }

    private static GropeRequest Grope(int x, int y, int x2, int y2, int? feet = null, int? feet2 = null)
        => new GropeRequest(AttackSquare.Free(new Vector2Int(x, y), feet), AttackSquare.Free(new Vector2Int(x2, y2), feet2));

    /// <summary>Which two squares may be groped in, and what a touch there finds (batch 17 step 9, DMG p.295).</summary>
    private static void TestGropeSquares()
    {
        CharacterController a = Swordsman("AL_GropeA", -40, -150), t = Create("AL_GropeT", new Vector2Int(-39, -150), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        GameManager gm = GameManager.Instance;
        gm.PCs.Add(a);
        gm.NPCs.Add(t);
        try
        {
            Assert(!GropeRules.Check(a, Grope(-39, -150, -39, -149)).Ok, "Grope: not where it sees a creature");
            Hide(t);
            knows.ForgetTarget(t);
            Assert(GropeRules.Check(a, Grope(-39, -150, -39, -149)).Ok && GropeRules.Check(a, Grope(-41, -150, -41, -149)).Ok, "Grope: any two adjacent squares in reach, whoever is there");
            Assert(!GropeRules.Check(a, Grope(-39, -150, -41, -150)).Ok, "Grope: not two squares apart");
            Assert(!GropeRules.Check(a, Grope(-39, -150, -39, -150)).Ok, "Grope: nor the same one twice");
            Assert(!GropeRules.Check(a, Grope(-40, -150, -39, -150)).Ok, "Grope: nor its own");
            Assert(GropeRules.Check(a, Grope(-39, -150, -38, -150)).Bar == LegalityBar.Reach, "Grope: nor one out of reach");
            Assert(GropeRules.Check(a, Grope(-39, -150, -39, -150, 0, 5)).Ok, "Grope: a square and the one above it are adjacent");
            Assert(GropeRules.AimFor(a, gm.GetCombatantsForRules()) == null, "Grope: the AI has no cause to, though a foe stands beside it");

            int d20 = 19, d100 = 90;
            var rolled = new List<int>();
            ScenarioHooks.RollFilter = (sides, ctx, natural) => { rolled.Add(sides); return sides == 20 ? d20 : sides == 100 ? d100 : natural; };
            int hp = t.Stats.CurrentHP;
            Assert(GropeRules.Resolve(a, Grope(-39, -150, -39, -149), gm) && knows.IsPinpointedThisRound(t) && t.Stats.CurrentHP == hp, "Grope: a touch finds the foe's square and does no damage");
            string foundDice = string.Join(",", rolled.FindAll(s => s == 20 || s == 100));
            knows.ForgetTarget(t);
            d100 = 10;
            rolled.Clear();
            Assert(!GropeRules.Resolve(a, Grope(-39, -150, -39, -149), gm) && !knows.HasLastKnownPosition(t), "Grope: half of them miss");
            d100 = 90;
            d20 = 2;
            t.Stats.DEX = 30;
            rolled.Clear();
            Assert(!GropeRules.Resolve(a, Grope(-39, -150, -39, -149), gm) && foundDice == string.Join(",", rolled.FindAll(s => s == 20 || s == 100)), "Grope: a touch that misses rolls the same dice", foundDice + " / " + string.Join(",", rolled));
        }
        finally
        {
            ScenarioHooks.RollFilter = null;
            gm.PCs.Remove(a);
            gm.NPCs.Remove(t);
        }
    }

    /// <summary>Wards and bodies that a groping touch cannot reach (PHB p.241, p.274, MM p.310-311).</summary>
    private static void TestGropeIsAnAttack()
    {
        CharacterController a = Swordsman("AL_GropeWardA", -40, -180), t = Create("AL_GropeWardT", new Vector2Int(-39, -180), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        GameManager gm = GameManager.Instance;
        gm.PCs.Add(a);
        gm.NPCs.Add(t);
        int touches = 0, percents = 0, save = 2;
        bool Finds()
        {
            knows.ForgetTarget(t);
            touches = percents = 0;
            return GropeRules.Resolve(a, Grope(-39, -180, -39, -179), gm);
        }
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
        {
            if (sides == 20 && ctx == GropeRules.TouchDiceContext) { touches++; return 19; }
            if (sides == 100) { percents++; return 90; }
            return sides == 20 && ctx != null && ctx.Contains("save vs") ? save : natural;
        };
        try
        {
            Hide(t);
            Ward(a, SpellNames.SANCTUARY, 15);
            Assert(Finds() && !a.Stats.SanctuaryActive, "Grope: finds the foe, and ends the groper's own Sanctuary (PHB p.274)");

            Ward(t, SpellNames.SANCTUARY, 15);
            Assert(!Finds() && touches == 2 && percents == 2, "Grope: a failed save against Sanctuary finds nothing, with the same dice", touches + "/" + percents);
            Ward(t, SpellNames.SANCTUARY, 15);
            save = 20;
            Assert(Finds(), "Grope: one that saves is not kept off");
            t.Stats.SanctuaryActive = false;
            t.Stats.ActiveSanctuaryEffect = null;

            string type = a.Stats.CreatureType;
            bool mindless = a.Stats.IsMindless;
            Ward(t, SpellNames.HIDE_FROM_UNDEAD, 14);
            a.Stats.CreatureType = "Undead";
            a.Stats.IsMindless = true;
            Assert(!Finds() && touches == 2, "Grope: a mindless undead finds nobody hidden from undead (PHB p.241)");
            a.Stats.CreatureType = type;
            a.Stats.IsMindless = mindless;
            t.Stats.HideFromUndeadActive = false;
            t.Stats.ActiveHideFromUndeadEffect = null;

            t.ConfigureIncorporeal(true);
            Assert(!Finds() && touches == 2 && percents == 2, "Grope: a mundane sword passes through the incorporeal, with the same dice");
            a.GetEquippedMainWeapon().EnhancementBonus = 1;
            Assert(Finds(), "Grope: a magic one can meet it (MM p.310)");
        }
        finally
        {
            ScenarioHooks.RollFilter = null;
            gm.PCs.Remove(a);
            gm.NPCs.Remove(t);
        }
    }

    /// <summary>What the AI noticed straight above or below it is felt for there.</summary>
    private static void TestGropeAboveOrBelow()
    {
        CharacterController a = Swordsman("AL_GropeHighA", -40, -190), t = Create("AL_GropeHighT", new Vector2Int(-40, -190), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        a.SetElevation(10, "test");
        Hide(t);
        knows.ForgetTarget(t);
        var all = new List<CharacterController> { a, t };
        knows.NotePresence(t, Vector2Int.zero, below: true);
        GropeRequest down = GropeRules.AimFor(a, all);
        knows.NotePresence(t, Vector2Int.zero);
        GropeRequest up = GropeRules.AimFor(a, all);
        Assert(down != null && down.First.Feet == 5 && down.First.Coords == a.GridPosition && down.Second.Feet == 5, "Grope: below, for what it noticed below");
        Assert(up != null && up.First.Feet > 10, "Grope: above, for what it noticed above");
        t.SetElevation(0, "test");
        knows.ForgetTarget(t);
    }

    private static Legality TripAt(CharacterController a, CharacterController t, AttackSquare? square, out AttackAim aim, SpecialAttackType type = SpecialAttackType.Trip)
        => ManeuverAimRules.Check(new ManeuverRequest { Attacker = a, Target = t, Type = type, Intent = AttackIntent.ForManeuver(type), Square = square }, out aim);

    /// <summary>A maneuver at an unseen foe goes to the square where the attacker believes it to be (batch 17 step 9, CMB-447).</summary>
    private static void TestManeuverAtSquare()
    {
        CharacterController a = Swordsman("AL_ManA", -40, -160), t = Create("AL_ManT", new Vector2Int(-39, -160), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        Assert(!ManeuverAimRules.IsAtSquare(new ManeuverRequest { Attacker = a, Target = t, Type = SpecialAttackType.Trip }), "Maneuver: a foe it sees is tripped as a creature");
        Hide(t);
        knows.ForgetTarget(t);
        Assert(ManeuverAimRules.IsAtSquare(new ManeuverRequest { Attacker = a, Target = t, Type = SpecialAttackType.Trip })
            && !ManeuverAimRules.IsAtSquare(new ManeuverRequest { Attacker = a, Target = t, Type = SpecialAttackType.CoupDeGrace }), "Maneuver: one it does not see, at a square (a coup de grace is CMB-282's)");
        Assert(!TripAt(a, t, null, out _).Ok, "Maneuver: with no idea where it is there is nothing to trip");
        knows.Pinpoint(t);
        Place(t, -39, -159);
        foreach (SpecialAttackType type in new[] { SpecialAttackType.Trip, SpecialAttackType.Grapple, SpecialAttackType.Disarm, SpecialAttackType.Sunder, SpecialAttackType.BullRushAttack, SpecialAttackType.Feint })
            Assert(TripAt(a, t, null, out AttackAim aim, type).Ok && aim.Square == new Vector2Int(-39, -160) && aim.Meant == t, "Maneuver: the square it remembers is tried, not the true one: " + type);
        TripAt(a, t, null, out AttackAim gone);
        var req = new ManeuverRequest { Attacker = a, Target = t, Type = SpecialAttackType.Trip, Intent = AttackIntent.ForManeuver(SpecialAttackType.Trip) };
        Assert(ManeuverAimRules.FindStruck(req, gone) == null, "Maneuver: nobody is there");
        SpecialAttackResult missed = ManeuverAimRules.AsTold(req, gone, new SpecialAttackResult { Log = "AL_ManT dodges" });
        SpecialAttackResult empty = ManeuverAimRules.MeetNobody(req, gone);
        Assert(missed.Log == empty.Log && !missed.Log.Contains("AL_ManT"), "Maneuver: a miss and nobody there read the same", missed.Log + " / " + empty.Log);
        var held = new SpecialAttackResult { Log = "full", TouchHit = true };
        Assert(ManeuverAimRules.AsTold(req, gone, held) == held, "Maneuver: one that laid hands on somebody is told in full");

        var push = new ManeuverRequest { Attacker = a, Target = t, Type = SpecialAttackType.BullRushAttack, Intent = AttackIntent.ForManeuver(SpecialAttackType.BullRushAttack) };
        var withstood = new SpecialAttackResult { Log = "withstood" };
        Assert(!ManeuverAimRules.MissedTheSquare(gone, t, withstood, ManeuverAimRules.AsTold(push, gone, withstood)) && ManeuverAimRules.MissedTheSquare(gone, null, empty, ManeuverAimRules.AsTold(req, gone, empty))
            && ManeuverAimRules.MissedTheSquare(gone, t, withstood, ManeuverAimRules.AsTold(req, gone, withstood)), "Maneuver: only one that touched nobody counts as a miss at the square");

        AttackSquare free = AttackSquare.Free(new Vector2Int(-39, -159));
        TripAt(a, t, free, out AttackAim guess);
        Assert(guess != null && ManeuverAimRules.FindStruck(req, guess) == t, "Maneuver: a guessed square can find it");
        Assert(TripAt(a, t, AttackSquare.Free(new Vector2Int(-38, -160)), out _).Bar == LegalityBar.Reach, "Maneuver: a square out of reach is refused");
        Assert(TripAt(a, t, AttackSquare.Free(new Vector2Int(-38, -160)), out _, SpecialAttackType.BullRushAttack).Bar == LegalityBar.Reach, "Maneuver: a bull rush needs an adjacent one (PHB p.154)");
    }

    /// <summary>A ray or a touch goes at a square within the spell's range (batch 17 step 9, SPL-329; PHB p.175).</summary>
    private static void TestRayAtSquare()
    {
        CharacterController a = Swordsman("AL_RayA", -40, -170), t = Create("AL_RayT", new Vector2Int(-35, -170), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        SpellData ray = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.RAY_OF_FROST), missile = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.MAGIC_MISSILE),
            grasp = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SHOCKING_GRASP);
        Assert(SpellAimRules.GoesAtSquares(ray) && SpellAimRules.IsRay(ray) && SpellAimRules.GoesAtSquares(grasp) && !SpellAimRules.IsRay(grasp) && !SpellAimRules.GoesAtSquares(missile),
            "Ray: rays and touches go at squares, a targeted spell does not (PHB p.175)");
        Hide(t);
        knows.ForgetTarget(t);
        Assert(!SpellAimRules.KnowsWhereToAimRay(a, t) && SpellTargetingService.CanSeeOrTouch(a, t, ray) && !SpellTargetingService.CanSeeOrTouch(a, t, missile), "Ray: legal at the unseen, but the caster must have an idea where");
        knows.Pinpoint(t);
        Place(t, -35, -168);
        Assert(SpellAimRules.KnowsWhereToAimRay(a, t) && SpellAimRules.Check(a, t, null, ray, 6, out AttackAim aim).Ok && aim.Square == new Vector2Int(-35, -170), "Ray: it goes to the square the caster remembers");
        Assert(SpellAimRules.Check(a, t, AttackSquare.Free(new Vector2Int(-35, -168)), ray, 6, out aim).Ok, "Ray: or to one it names");
        Assert(SpellAimRules.Check(a, t, null, ray, 4, out _).Bar == LegalityBar.Range, "Ray: not beyond its range");
        Assert(SpellAimRules.Check(a, t, null, grasp, 1, out _).Bar != LegalityBar.None, "Ray: nor a touch beyond reach");
    }

    private static CharacterController StruckAt(CharacterController a, CharacterController t, int? feet)
    {
        if (!SquareAttackRules.Check(a, t, AttackSquare.Free(t.GridPosition, feet), DirectAttackKind.Touch, null, AttackLegalityChecks.All, stepRange: false, out AttackAim aim).Ok)
            return null;
        SquareAttackRules.FindStruck(aim, a, t, DirectAttackKind.Touch, null, ranged: false);
        return aim.Struck;
    }

    private static CharacterController Swordsman(string name, int x, int y)
    {
        CharacterController c = Create(name, new Vector2Int(x, y), CharacterTeam.Player);
        Equip(c, ItemDatabase.CloneItem(ItemID.WeaponLongsword));
        return c;
    }

    private static void Hide(CharacterController c) => c.ApplyInvisibilityEffect(10, c, isMoving: false);

    private static void Place(CharacterController c, int x, int y) => c.GridPosition = new Vector2Int(x, y);

    private static void TestAttackAtBelievedSquare()
    {
        CharacterController a = Swordsman("AL_SquareA", -40, -20), t = Create("AL_SquareT", new Vector2Int(-39, -20), CharacterTeam.Enemy);
        Assert(AtSquare(a, t, out AttackAim aim).Ok && aim == null, "Square: a foe it sees is attacked as a creature");
        Hide(t);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        knows.ForgetTarget(t);
        Legality lost = AtSquare(a, t, out aim);
        Assert(!lost.Ok && lost.Bar == LegalityBar.Target && !AiAttackGuard.Check(a, t).Ok, "Square: with no idea where the unseen foe is there is nothing to attack, though it stands in reach");

        knows.Pinpoint(t);
        Assert(AtSquare(a, t, out aim).Ok && aim != null && aim.Square == t.GridPosition && aim.Meant == t, "Square: a pinpointed foe is attacked at its square");
        SquareAttackRules.FindStruck(aim, a, t, DirectAttackKind.Weapon, null, ranged: false);
        Assert(SquareAttackRules.OccupantOf(aim.Square, aim.Feet, a, t) == t && aim.Struck == t, "Square: and is there to be struck (PHB p.152)");

        Place(t, -36, -20);
        Assert(AtSquare(a, t, out aim).Ok && aim.Square == new Vector2Int(-39, -20) && AiAttackGuard.Check(a, t).Ok, "Square: gone unnoticed, it is still attacked where it is believed to be");
        SquareAttackRules.FindStruck(aim, a, t, DirectAttackKind.Weapon, null, ranged: false);
        Assert(aim.Struck == null, "Square: and nobody is there (DMG p.295)");
        Assert(SquareAttackRules.InWeaponRange(a, t) && !a.IsTargetInCurrentWeaponRange(t), "Square: reach is what the attacker believes");

        Place(t, -39, -20);
        t.SetElevation(10, "test");
        AtSquare(a, t, out aim);
        SquareAttackRules.FindStruck(aim, a, t, DirectAttackKind.Weapon, null, ranged: false);
        Assert(aim.Feet == 0 && aim.Struck == null, "Square: a foe that has climbed in its own column is not there (DMG p.295)");
        t.SetElevation(0, "test");

        Place(t, -36, -20);
        knows.Pinpoint(t);
        Place(t, -39, -20);
        Legality far = AtSquare(a, t, out _);
        Assert(!far.Ok && far.Bar == LegalityBar.Reach && !AiAttackGuard.Check(a, t).Ok, "Square: a square out of reach is refused, though the foe has come closer");

        knows.Pinpoint(t);
        ResilientSphereAreaEffect sphere = Sphere(t.GridPosition);
        Assert(!AtSquare(a, t, out _).Ok && !AttackLegality.CheckSquare(a, t.GridPosition, 0, DirectAttackKind.Weapon, null).Ok, "Square: naming the square gets round no Resilient Sphere (PHB p.258)");
        RemoveSphere(sphere);
        Assert(AttackLegality.CheckSquare(a, t.GridPosition, 0, DirectAttackKind.Weapon, null).Ok
            && AttackLegality.CheckSquare(a, t.GridPosition, 15, DirectAttackKind.Weapon, null).Bar == LegalityBar.Reach, "Square: the height counts for its reach");

        CharacterController friend = Create("AL_SquareFriend", new Vector2Int(-39, -20), CharacterTeam.Player);
        Place(t, -30, -20);
        GameManager.Instance.PCs.Add(friend);
        try
        {
            Assert(!AtSquare(a, t, out _).Ok, "Square: nobody strikes at a square where it sees a friend stand");
        }
        finally
        {
            GameManager.Instance.PCs.Remove(friend);
        }
        Object.DestroyImmediate(friend.gameObject);
    }

    private static void TestRandomStrikeInTheDark()
    {
        CharacterController a = Swordsman("AL_DarkA", -40, -40), t = Create("AL_DarkT", new Vector2Int(-39, -40), CharacterTeam.Enemy);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(a);
        global::Tests.Utilities.TestHelpers.InLight(LightLevel.Dark, () =>
        {
            knows.ForgetTarget(t);
            Assert(SquareAttackRules.StrikesAtRandom(a, t) && AtSquare(a, t, out AttackAim aim).Ok && aim.Random && aim.Meant == null, "Dark: without an idea of the square it strikes at random (DMG p.302)");
            Assert(AiTargetFilter.Notices(a, t), "Dark: the AI may still choose the foe");
            knows.Pinpoint(t);
            Assert(!SquareAttackRules.StrikesAtRandom(a, t) && AtSquare(a, t, out aim).Ok && !aim.Random && aim.Square == t.GridPosition, "Dark: a pinpointed foe is attacked at its square (DR10)");
            Place(t, -36, -40);
            knows.BeginTurn();
            Assert(!SquareAttackRules.StrikesAtRandom(a, t) && AtSquare(a, t, out aim).Ok && !aim.Random && aim.Square == new Vector2Int(-39, -40),
                "Dark: a remembered square too, though the foe has left it: a sudden random strike would tell that it has");
        });
        Hide(t);
        knows.ForgetTarget(t);
        Assert(!SquareAttackRules.StrikesAtRandom(a, t) && !AiTargetFilter.Notices(a, t), "Lit: an invisible foe of unknown whereabouts draws no random strike");
    }

    /// <summary>DR11: whatever the attack die shows and whoever is in the square, both dice are rolled in the same order, and a miss reads the same.</summary>
    private static void TestBothDiceAtTheUnseen()
    {
        string there = null, missed = null, gone = null;
        foreach (int scene in new[] { 0, 1, 2 }) // the foe is there and the d% misses; the attack die misses; nobody is there
        {
            CharacterController a = Swordsman("AL_Dice" + "A", -40, -60), t = Create("AL_DiceT", new Vector2Int(-39, -60), CharacterTeam.Enemy);
            Hide(t);
            AttackAim aim = AttackAim.At(new Vector2Int(-39, -60), 0);
            aim.Meant = t;
            if (scene != 2)
                aim.Strike(t);
            var rolled = new List<int>();
            ScenarioHooks.RollFilter = (sides, ctx, natural) => { rolled.Add(sides); return sides == 20 ? (scene == 1 ? 2 : 19) : sides == 100 ? 10 : natural; };
            CombatResult r;
            long foughtBefore = LastKnownPositionTracker.Ensure(a).Activity.FoughtAt;
            a.StepAim = aim;
            try
            {
                r = a.Attack(t);
            }
            finally
            {
                a.StepAim = null;
                ScenarioHooks.RollFilter = null;
            }
            string text = PartyLog.Plain(r.GetAttackBreakdown("Attack 1") + "|" + r.GetDetailedSummary());
            if (scene == 0) there = text; else if (scene == 1) missed = text; else gone = text;
            rolled.RemoveAll(s => s != 20 && s != 100);
            int first = rolled.IndexOf(20), percent = rolled.LastIndexOf(100);
            Assert(!r.Hit && r.IsPlainMiss && r.StruckEmptySquare == (scene == 2) && first >= 0 && percent > first && rolled.FindAll(s => s == 100).Count == 1,
                "Dice: the attack die, then one d%, scene " + scene, string.Join(",", rolled));
            Assert(LastKnownPositionTracker.Ensure(a).Activity.FoughtAt > foughtBefore, "Dice: a blow at the unseen is heard, at nobody too (DMG p.295), scene " + scene);
            Object.DestroyImmediate(a.gameObject);
            Object.DestroyImmediate(t.gameObject);
        }
        Assert(there == missed && missed == gone && gone.Contains("the square (-39, -60)") && !gone.Contains("AL_DiceT"), "Dice: every miss at an unseen foe has one text, without its name", there + " / " + missed + " / " + gone);
    }

    // ── The AI attack guard (batch 13 step 5, D1) ───────────────────────

    private static void TestAiGuardReachAndDeadZone()
    {
        var a = Create("AL_GuardA", new Vector2Int(5, 5), CharacterTeam.Player);
        var near = Create("AL_GuardNear", new Vector2Int(6, 5), CharacterTeam.Enemy);
        var far = Create("AL_GuardFar", new Vector2Int(7, 5), CharacterTeam.Enemy);
        var farther = Create("AL_GuardFarther", new Vector2Int(9, 5), CharacterTeam.Enemy);
#pragma warning disable CS0618 // the longsword's and longspear's string ids
        Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSWORD));
        Legality sword = AiAttackGuard.Check(a, far);
        Assert(AiAttackGuard.Check(a, near).Ok && !sword.Ok && sword.Bar == LegalityBar.Reach,
            "Guard: a longsword hits an adjacent foe, not one 10 ft away (Bar Reach; PHB p.137)");
        Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSPEAR));
#pragma warning restore CS0618
        Legality deadZone = AiAttackGuard.Check(a, near);
        Assert(!deadZone.Ok && deadZone.Bar == LegalityBar.Reach && AiAttackGuard.Check(a, far).Ok && !AiAttackGuard.Check(a, farther).Ok,
            "Guard: a longspear hits at 10 ft only, not an adjacent foe (its dead zone) nor one 20 ft away (PHB p.112, p.137)");
        Assert(AiOutOfReach.ApproachRangeSquares(a) == 2, "Out-of-reach approach: a longspear wielder closes to its reach of 10 ft, outside its dead zone");
    }

    private static void TestAiGuardRangeIncrements()
    {
        var a = Create("AL_RangeA", new Vector2Int(0, 5), CharacterTeam.Player);
        var at10 = Create("AL_Range10", new Vector2Int(10, 5), CharacterTeam.Enemy);
        var at11 = Create("AL_Range11", new Vector2Int(11, 5), CharacterTeam.Enemy);
        Equip(a, ItemDatabase.CloneItem(ItemID.WeaponDagger));
        // A second dagger in the pack: the interim chooser throws only when a weapon is left to fight with (AI-074,
        // AttackIntent.KeepsAWeaponAfterThrowing, batch 13 step 15).
        a.GetComponent<InventoryComponent>().CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemID.WeaponDagger));
        // A thrown dagger: range increment 10 ft, five increments (PHB p.134): 50 ft, 10 squares.
        Assert(AiAttackGuard.Check(a, at10).Ok && AttackIntent.ForAI(null, a, at10).Mode == AttackMode.Thrown,
            "Guard: the AI throws a dagger at 50 ft, its fifth increment (PHB p.134; AttackIntent.ChooseAiMode)");
        Legality beyond = AiAttackGuard.Check(a, at11);
        Assert(!beyond.Ok && beyond.Bar == LegalityBar.Reach,
            "Guard: a target 55 ft away is beyond five increments and out of the dagger's reach");
        Legality meleeOnly = AiAttackGuard.Check(a, at10, allowThrow: false);
        Assert(!meleeOnly.Ok && meleeOnly.Bar == LegalityBar.Reach,
            "Guard without throws (the melee routines, C1): the dagger reaches only adjacent foes, so no far target is picked to throw at");

        // A swarm attacks only creatures in its own squares (MM p.316): the guard's melee probe and the attack sequence's
        // stage-3 reach test (GameManager.IsTargetInStepRange) agree on an adjacent foe.
        var swarm = Create("AL_Swarm", new Vector2Int(0, 8), CharacterTeam.Player);
        var swarmFoe = Create("AL_SwarmFoe", new Vector2Int(1, 8), CharacterTeam.Enemy);
        swarm.Stats.IsSwarm = true;
        AttackIntent swarmProbe = AttackIntent.ForMode(AttackMode.Melee, swarm.GetEquippedMainWeapon());
        Assert(!AiAttackGuard.CheckTarget(swarm, swarmFoe, swarmProbe).Ok && !GameManager.IsTargetInStepRange(swarm, swarmFoe, swarmProbe),
            "Guard: a swarm does not attack an adjacent foe outside its squares, the same answer as the sequence's reach test (MM p.316)");
    }

    private static void TestAiGuardAmmunition()
    {
        var archer = Create("AL_AmmoArcher", new Vector2Int(5, 5), CharacterTeam.Player);
        var foe = Create("AL_AmmoFoe", new Vector2Int(10, 5), CharacterTeam.Enemy);
        Equip(archer, ItemDatabase.CloneItem(ItemID.WeaponLongbow));
        global::Inventory inv = archer.GetComponent<InventoryComponent>().CharacterInventory;
        RemoveAmmo(inv, AmmunitionType.Arrow);
        Legality empty = AiAttackGuard.Check(archer, foe);
        Assert(!empty.Ok && empty.Bar == LegalityBar.Ammunition,
            "Guard: a longbow with no arrows declares no shot (Bar Ammunition; PHB p.113, AI-073)");
        Assert(!DND35.AI.AIProfile.HasUsableRangedWeapon(archer), "AIProfile.HasUsableRangedWeapon: a longbow without arrows is no usable ranged weapon (C1)");
        ItemData arrows = ItemDatabase.CloneItem(ItemID.AmmoArrow);
        arrows.Quantity = 5;
        inv.AddItem(arrows);
        inv.RecalculateStats();
        Assert(AiAttackGuard.Check(archer, foe).Ok && DND35.AI.AIProfile.HasUsableRangedWeapon(archer),
            "Guard: with arrows the same shot is allowed, and the longbow is a usable ranged weapon");
    }

    private static void TestAiGuardCrossbowLoad()
    {
        var xbow = Create("AL_Xbow", new Vector2Int(5, 5), CharacterTeam.Player);
        var foe = Create("AL_XbowFoe", new Vector2Int(10, 5), CharacterTeam.Enemy);
        Equip(xbow, ItemDatabase.CloneItem(ItemID.WeaponCrossbowLight));
        global::Inventory inv = xbow.GetComponent<InventoryComponent>().CharacterInventory;
#pragma warning disable CS0618 // the bolts' string id
        ItemData bolts = ItemDatabase.CloneItem(ItemIDs.AMMO_BOLT);
#pragma warning restore CS0618
        if (bolts != null)
        {
            bolts.Quantity = 5;
            inv.AddItem(bolts);
            inv.RecalculateStats();
        }
        ItemData held = xbow.GetEquippedMainWeapon();
        Assert(held != null && held.RequiresReload && AiAttackGuard.Check(xbow, foe).Ok, "Guard: a loaded light crossbow with bolts may shoot (fixture check)");
        if (held == null)
            return;
        held.IsLoaded = false;
        Assert(AiAttackGuard.Check(xbow, foe).Ok, "Guard: unloaded, with the move action left to reload it, the shot can still follow (PHB p.114)");
        xbow.Actions.UseMoveAction();
        Legality late = AiAttackGuard.Check(xbow, foe);
        Assert(!late.Ok && late.Bar == LegalityBar.Ammunition, "Guard: unloaded with no move action left, no shot this turn (Bar Ammunition)");
        Assert(AiAttackGuard.CheckWeapon(xbow, null, anyReload: true).Ok,
            "Guard with anyReload (the NPC attack prelude): the standard action converted to a move still reloads, so the prelude reloads");

        // No bolt, no reload (PHB p.113-114): the shared reload rule the PC's Reload button and the AI's reload call.
        RemoveAmmo(inv, AmmunitionType.Bolt);
        xbow.StartNewTurn();
        Legality noBolts = AiAttackGuard.Check(xbow, foe);
        Assert(!noBolts.Ok && noBolts.Bar == LegalityBar.Ammunition, "Guard: an unloaded crossbow without bolts declares no shot (Bar Ammunition)");
        if (GameManager.Instance != null)
            Assert(!GameManager.Instance.CanReloadEquippedWeapon(xbow, out _, out _),
                "Reload: an unloaded crossbow cannot be reloaded without a bolt (GameManager.CanReloadEquippedWeapon; PHB p.113-114)");
        held.IsLoaded = true;
    }

    private static void TestAiGuardWardAndSphere()
    {
        var a = Create("AL_GWardA", new Vector2Int(5, 5), CharacterTeam.Player);
        var warded = Create("AL_GWarded", new Vector2Int(6, 5), CharacterTeam.Enemy);
#pragma warning disable CS0618 // the longsword's string id
        Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSWORD));
#pragma warning restore CS0618
        Ward(warded, SpellNames.SANCTUARY, 30);
        Legality unrolled = AiAttackGuard.Check(a, warded);
        Assert(unrolled.Ok && unrolled.Risk == LegalityRisk.WardSaveUnrolled,
            "Guard: a Sanctuary save still to roll is allowed, with its risk (D1: the save may succeed)");
        warded.Stats.SanctuaryActive = false;
        warded.Stats.ActiveSanctuaryEffect = null;

        ResilientSphereAreaEffect sphere = Sphere(warded.GridPosition);
        try
        {
            Legality blocked = AiAttackGuard.Check(a, warded);
            Assert(!blocked.Ok && blocked.Bar == LegalityBar.Ward, "Guard: a Resilient Sphere refuses the attack with the Ward bar (PHB p.258)");
        }
        finally
        {
            RemoveSphere(sphere);
        }
    }

    private static void RemoveAmmo(global::Inventory inv, AmmunitionType type)
    {
        if (inv == null || inv.GeneralSlots == null)
            return;
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].IsAmmunition && inv.GeneralSlots[i].AmmoType == type)
                inv.GeneralSlots[i] = null;
        inv.RecalculateStats();
    }

    // ── The sphere ─────────────────────────────────────────────────────

    private static void TestSphereBothWays()
    {
        var a = Create("AL_SphereA", new Vector2Int(2, 2), CharacterTeam.Player);
        var b = Create("AL_SphereB", new Vector2Int(3, 2), CharacterTeam.Enemy);

        Assert(AttackLegality.CanDirectlyAttack(a, b, DirectAttackKind.Weapon).Ok && AttackLegality.CanDirectlyAttack(b, a, DirectAttackKind.Weapon).Ok,
            "Without a sphere two adjacent foes may attack each other");

        ResilientSphereAreaEffect sphere = Sphere(new Vector2Int(2, 2));
        try
        {
            bool allOut = true, allIn = true;
            foreach (DirectAttackKind kind in new[] { DirectAttackKind.Weapon, DirectAttackKind.Natural, DirectAttackKind.Touch,
                         DirectAttackKind.AoO, DirectAttackKind.Charge, DirectAttackKind.Spell })
            {
                allOut &= !AttackLegality.CanDirectlyAttack(a, b, kind).Ok;
                allIn &= !AttackLegality.CanDirectlyAttack(b, a, kind).Ok;
            }
            allOut &= !AttackLegality.CanDirectlyAttack(a, b, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Trip)).Ok;
            allIn &= !AttackLegality.CanDirectlyAttack(b, a, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Grapple)).Ok;
            Assert(allOut, "Nothing the sphered creature does passes the boundary outward: weapon, natural, touch, maneuver, AoO, charge, spell (PHB p.258)");
            Assert(allIn, "Nothing passes the boundary inward either: the creature outside cannot attack or target the sphered one (CMB-092)");
            Assert(AttackLegality.CanDirectlyAttack(a, a, DirectAttackKind.Spell).Ok, "A self-targeted spell inside the sphere stays legal");

            sphere.AffectedCells.Add(new Vector2Int(3, 2));
            Assert(AttackLegality.CanDirectlyAttack(a, b, DirectAttackKind.Weapon).Ok && AttackLegality.CanDirectlyAttack(b, a, DirectAttackKind.Spell).Ok,
                "Two creatures inside the same sphere attack and target each other normally");
        }
        finally
        {
            RemoveSphere(sphere);
        }
    }

    // ── The charm link (batch 13 step 20, D14) ─────────────────────────

    /// <summary>
    /// PHB p.209 (D14): a charmed creature makes no attack, maneuver, AoO or hostile spell on its charmer, both sides; a
    /// beneficial spell on it and attacks on anyone else stay legal; the AoO gate (ThreatSystem.CanMakeAoOAgainst) and the
    /// AI's attack guard agree; a mask without the Charm bit does not test it.
    /// </summary>
    private static void TestCharmLink()
    {
        var charmer = Create("AL_Charmer", new Vector2Int(20, 2), CharacterTeam.Player);
        var charmed = Create("AL_Charmed", new Vector2Int(21, 2), CharacterTeam.Enemy);
        var other = Create("AL_CharmOther", new Vector2Int(21, 3), CharacterTeam.Player);
        // Armed (a longsword): an empty-handed creature makes no attack of opportunity (PHB p.139; combat basics step 8, CMB-268).
        Tests.Utilities.TestHelpers.Arm(charmed);
        charmed.ApplyCondition(CombatConditionType.Charmed, 10, charmer.Stats.CharacterName);
        try
        {
            Assert(CharmRules.IsCharmedBy(charmed, charmer) && !CharmRules.IsCharmedBy(charmed, other) && !CharmRules.IsCharmedBy(charmer, charmed),
                "The charm link names the charmer only, one way");

            bool allBarred = true;
            foreach (DirectAttackKind kind in new[] { DirectAttackKind.Weapon, DirectAttackKind.Natural, DirectAttackKind.Touch,
                         DirectAttackKind.AoO, DirectAttackKind.Charge })
            {
                Legality l = AttackLegality.CanDirectlyAttack(charmed, charmer, kind);
                allBarred &= !l.Ok && l.Bar == LegalityBar.Charm;
            }
            Legality trip = AttackLegality.CanDirectlyAttack(charmed, charmer, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Trip));
            Legality feint = AttackLegality.CanDirectlyAttack(charmed, charmer, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Feint));
            allBarred &= !trip.Ok && trip.Bar == LegalityBar.Charm && !feint.Ok && feint.Bar == LegalityBar.Charm;
            Assert(allBarred, "PHB p.209: no weapon, natural, touch, AoO, charge attack or maneuver on the charmer (Charm bar)");

            SpellData hold = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON);
            SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
            Legality holdOn = AttackLegality.CanDirectlyAttack(charmed, charmer, DirectAttackKind.Spell, AttackIntent.ForSpell(hold));
            Assert(hold != null && !holdOn.Ok && holdOn.Bar == LegalityBar.Charm, "PHB p.209: no hostile spell (Hold Person) on the charmer");
            Assert(cure != null && AttackLegality.CanDirectlyAttack(charmed, charmer, DirectAttackKind.Spell, AttackIntent.ForSpell(cure)).Ok,
                "A cure on the living charmer is no attack: legal");
            Assert(AttackLegality.CanDirectlyAttack(charmed, other, DirectAttackKind.Weapon).Ok, "The charmed creature may still attack someone else");
            Assert(AttackLegality.CanDirectlyAttack(charmer, charmed, DirectAttackKind.Weapon).Ok, "The charmer may attack the charmed creature (the link binds the charmed one)");
            Assert(AttackLegality.Check(charmed, charmer, DirectAttackKind.Weapon, null, AttackLegalityChecks.Sphere | AttackLegalityChecks.Ward).Ok,
                "A mask without the Charm bit does not test the link");
            Assert(!ThreatSystem.CanMakeAoOAgainst(charmed, charmer) && ThreatSystem.CanMakeAoOAgainst(charmed, other),
                "D14 (delegated RAW reading): no attack of opportunity on the charmer; one on anyone else");
            Legality guard = AiAttackGuard.CheckTarget(charmed, charmer, AttackIntent.ForMode(AttackMode.Melee));
            Assert(!guard.Ok && guard.Bar == LegalityBar.Charm,
                "The AI attack guard refuses an attack on the charmer (the shared gate)");

            // Batch 13 step 20 review: a dispel on an opposing charmer is hostile (IsHostileSpellAt), the one test the
            // legal set's charm check reads too (ActorActionSet.IsCharmBarred delegates to IsCharmBarredAttempt).
            SpellData dispel = SpellDatabase.GetSpell(SpellNames.DISPEL_MAGIC);
            Assert(dispel != null && AttackLegality.IsCharmBarredAttempt(charmed, charmer, DirectAttackKind.Spell, AttackIntent.ForSpell(dispel))
                && !AttackLegality.CanDirectlyAttack(charmed, charmer, DirectAttackKind.Spell, AttackIntent.ForSpell(dispel)).Ok,
                "PHB p.209: a targeted Dispel Magic on the opposing charmer is a hostile spell (charm-barred)");

            // Lay on hands that would harm an undead charmer is an attack on it (LayOnHandsRules.IsValidTarget, the Charm bit).
            string savedType = charmer.Stats.CreatureType;
            charmer.Stats.CreatureType = "Undead";
            try
            {
                bool legal = LayOnHandsRules.IsValidTarget(charmed, charmer, out bool harms, out string reason);
                Assert(!legal && harms && reason != null && reason.Contains("charmed"),
                    "PHB p.209: no lay on hands to harm an undead charmer (" + reason + ")");
            }
            finally
            {
                charmer.Stats.CreatureType = savedType;
            }

            // The overrun's per-opponent test (GameManager.IsLegalOverrunOpponent, which the path's opponent loop and the AI
            // plan read): the charmer is no legal overrun opponent.
            GameManager gm = GameManager.Instance;
            MethodInfo overrun = typeof(GameManager).GetMethod("IsLegalOverrunOpponent", BindingFlags.NonPublic | BindingFlags.Instance);
            if (gm != null && overrun != null)
            {
                object[] args = { charmed, charmer, null };
                bool legal = (bool)overrun.Invoke(gm, args);
                string reason = args[2] as string;
                Assert(!legal && reason != null && reason.Contains("charmed"), "PHB p.209: no overrun on the charmer (" + reason + ")");
            }
            else
            {
                Assert(overrun != null, "GameManager.IsLegalOverrunOpponent exists for the overrun charm test (TST-006)");
            }
        }
        finally
        {
            charmed.Stats.RemoveCondition(CombatConditionType.Charmed);
        }
    }

    // ── The hold bar ───────────────────────────────────────────────────

    private static void TestHoldBar()
    {
        var holder = Create("AL_Holder", new Vector2Int(0, 0), CharacterTeam.Player);
        var held = Create("AL_Held", new Vector2Int(1, 0), CharacterTeam.Enemy);
        var other = Create("AL_Other", new Vector2Int(0, 1), CharacterTeam.Enemy);
        holder.Stats.BaseAttackBonusOverride = 11;
        holder.Stats.NaturalAttacks.Clear();
        holder.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true });
        holder.Stats.HasImprovedGrab = true;
        holder.Stats.ImprovedGrabTriggerAttackName = "Bite";
        holder.Stats.CurrentSizeCategory = SizeCategory.Large;
        held.Stats.AdjustMaxHP(200);
        held.Stats.CurrentHP += 200;

        int n = 0;
        ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == "Grapple check" ? (n++ % 2 == 0 ? 20 : 1) : natural;
        SpecialAttackResult hold = holder.ResolveImprovedGrabFreeAttempt(held, holder.GetNaturalAttackByWeaponName("Bite"), holdWithBodyPart: true);
        ScenarioHooks.RollFilter = null;
        Assert(hold != null && hold.Success && holder.IsHoldingWithImprovedGrab(), "Setup: the holder holds its foe with the bite (MM p.310)");

        Assert(!AttackLegality.CanDirectlyAttack(holder, held, DirectAttackKind.Weapon).Ok
               && !AttackLegality.CanDirectlyAttack(holder, held, DirectAttackKind.AoO).Ok
               && !AttackLegality.CanDirectlyAttack(holder, held, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Trip)).Ok,
            "The holder may not attack the creature it holds with one body part, by weapon, AoO or trip (MM p.310, CMB-163)");
        Assert(AttackLegality.CanDirectlyAttack(holder, held, DirectAttackKind.Spell).Ok,
            "A spell is not an attack, so the hold bar does not refuse it");
        Assert(AttackLegality.Check(holder, other, DirectAttackKind.Weapon, null, AttackLegalityChecks.HoldBar).Ok,
            "The holder's other attacks go on against other opponents");
    }

    // ── Maneuver reach ─────────────────────────────────────────────────

    private static bool Can(CharacterController a, CharacterController t, SpecialAttackType type)
        => AttackLegality.CanDirectlyAttack(a, t, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(type)).Ok;

    private static void TestManeuverReachUnarmed()
    {
        var a = Create("AL_ReachA", new Vector2Int(5, 5), CharacterTeam.Player);
        var far = Create("AL_ReachFar", new Vector2Int(7, 5), CharacterTeam.Enemy);
        var near = Create("AL_ReachNear", new Vector2Int(6, 6), CharacterTeam.Enemy);
#pragma warning disable CS0618 // the longsword's string id
        Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSWORD));
#pragma warning restore CS0618

        Assert(!Can(a, far, SpecialAttackType.Trip) && !Can(a, far, SpecialAttackType.Disarm)
               && !Can(a, far, SpecialAttackType.Sunder) && !Can(a, far, SpecialAttackType.Grapple),
            "From 10 ft without reach, no trip, disarm, sunder or grapple (PHB p.155-158; CMB-104)");
        Assert(Can(a, near, SpecialAttackType.Trip) && Can(a, near, SpecialAttackType.Disarm)
               && Can(a, near, SpecialAttackType.Sunder) && Can(a, near, SpecialAttackType.Grapple),
            "An adjacent foe (diagonal) can be tripped, disarmed, sundered and grappled");
    }

    private static void TestManeuverReachLongspear()
    {
        var a = Create("AL_SpearA", new Vector2Int(5, 5), CharacterTeam.Player);
        var far = Create("AL_SpearFar", new Vector2Int(7, 5), CharacterTeam.Enemy);
        var near = Create("AL_SpearNear", new Vector2Int(6, 5), CharacterTeam.Enemy);
#pragma warning disable CS0618 // the longspear has no ItemID value
        Equip(a, ItemDatabase.CloneItem(ItemIDs.LONGSPEAR));
#pragma warning restore CS0618

        Assert(Can(a, near, SpecialAttackType.Trip) && Can(a, near, SpecialAttackType.Grapple),
            "A longspear wielder trips and grapples an adjacent foe: both are unarmed melee touch attacks (PHB p.155-158; CMB-104)");
        Assert(!Can(a, near, SpecialAttackType.Disarm) && Can(a, far, SpecialAttackType.Disarm),
            "The longspear disarms at its reach of 10 ft, not adjacent (PHB p.113, p.155)");
        Assert(!Can(a, far, SpecialAttackType.Trip) && !Can(a, far, SpecialAttackType.Grapple),
            "Trip and grapple at 10 ft need natural reach, which the longspear does not give");
        Assert(AttackLegality.CanDirectlyAttack(a, far, DirectAttackKind.Weapon).Ok && !AttackLegality.CanDirectlyAttack(a, near, DirectAttackKind.Weapon).Ok,
            "The longspear's own attack reaches 10 ft and not an adjacent foe");
    }

    private static void TestManeuverReachTripWeaponAndChosenHand()
    {
        var a = Create("AL_GuisarmeA", new Vector2Int(5, 5), CharacterTeam.Player);
        var far = Create("AL_GuisarmeFar", new Vector2Int(7, 5), CharacterTeam.Enemy);
        var near = Create("AL_GuisarmeNear", new Vector2Int(6, 5), CharacterTeam.Enemy);
#pragma warning disable CS0618 // string item ids
        ItemData guisarme = ItemDatabase.CloneItem(ItemIDs.GUISARME);
        ItemData longspear = ItemDatabase.CloneItem(ItemIDs.LONGSPEAR);
        ItemData longsword = ItemDatabase.CloneItem(ItemIDs.LONGSWORD);
        bool flags = guisarme.CanMakeTripAttacks && ItemDatabase.CloneItem(ItemIDs.HALBERD).CanMakeTripAttacks && ItemDatabase.CloneItem(ItemIDs.WHIP).CanMakeTripAttacks
                     && ItemDatabase.CloneItem(ItemIDs.SICKLE).CanMakeTripAttacks && !longspear.CanMakeTripAttacks && !longsword.CanMakeTripAttacks;
#pragma warning restore CS0618
        Assert(flags, "The PHB trip weapons carry the trip-weapon flag through CloneItem; a longspear and a longsword do not (PHB p.115-122)");

        Equip(a, guisarme);
        Assert(Can(a, far, SpecialAttackType.Trip) && Can(a, near, SpecialAttackType.Trip),
            "A guisarme trips at its 10-ft reach (a trip weapon), and an adjacent foe by the unarmed trip (PHB p.118, p.158; CMB-104)");
        Assert(!Can(a, far, SpecialAttackType.Grapple), "A trip weapon's reach does not help a grapple");

        // Disarm and sunder test the hand chosen: the weapon used, or natural reach for an unarmed attempt.
        Equip(a, longspear);
        Assert(!AttackLegality.CanDirectlyAttack(a, far, DirectAttackKind.Maneuver, AttackIntent.ForManeuverWith(SpecialAttackType.Disarm, longsword)).Ok
               && AttackLegality.CanDirectlyAttack(a, far, DirectAttackKind.Maneuver, AttackIntent.ForManeuverWith(SpecialAttackType.Disarm, longspear)).Ok,
            "A disarm with a 5-ft weapon in the chosen hand does not reach 10 ft, whatever the other hand holds");
        Assert(AttackLegality.CanDirectlyAttack(a, near, DirectAttackKind.Maneuver, AttackIntent.ForManeuverWith(SpecialAttackType.Sunder, null)).Ok
               && !AttackLegality.CanDirectlyAttack(a, far, DirectAttackKind.Maneuver, AttackIntent.ForManeuverWith(SpecialAttackType.Sunder, null)).Ok,
            "An unarmed sunder reaches as far as natural reach (PHB p.158)");
    }

    // ── Dispel Magic and the sphere ────────────────────────────────────

    private static void TestDispelReachesSphere()
    {
        var cleric = Create("AL_DispelCleric", new Vector2Int(2, 4), CharacterTeam.Player);
        var friend = Create("AL_DispelFriend", new Vector2Int(3, 4), CharacterTeam.Player);
        SpellData dispel = SpellDatabase.GetSpell(SpellNames.DISPEL_MAGIC);
        SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
        ResilientSphereAreaEffect sphere = Sphere(new Vector2Int(3, 4));
        try
        {
            Assert(GameManager.IsTargetedDispelAtSphere(cleric, friend, dispel)
                   && !GameManager.IsTargetedDispelAtSphere(cleric, friend, cure)
                   && !GameManager.IsTargetedDispelAtSphere(friend, cleric, dispel),
                "A targeted Dispel Magic from outside at a sphered creature reaches the sphere (PHB p.258); nothing else does, and not outward");
            Assert(!AttackLegality.CanDirectlyAttack(cleric, friend, DirectAttackKind.Spell, AttackIntent.ForSpell(cure)).Ok
                   && AttackLegality.Check(cleric, friend, DirectAttackKind.Spell, AttackIntent.ForSpell(dispel), AttackLegalityChecks.All & ~AttackLegalityChecks.Sphere).Ok,
                "The cast core's gate refuses a cure into the sphere and lets the dispel through (it drops only the sphere test)");
        }
        finally
        {
            RemoveSphere(sphere);
        }
    }

    // ── The ward ledger ────────────────────────────────────────────────

    private static void TestSanctuaryPredictAndCommit()
    {
        var foe = Create("AL_SancFoe", new Vector2Int(0, 0), CharacterTeam.Enemy);
        var cleric = Create("AL_SancCleric", new Vector2Int(1, 0), CharacterTeam.Player);
        Ward(cleric, SpellNames.SANCTUARY, 15);

        int rolled = WardSaveLedger.SavesRolled;
        Legality before = AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Weapon);
        bool knownBefore = WardSaveLedger.HasKnownFailure(foe, cleric);
        float score = AttackLegality.WardTargetScoreAdjustment(foe, cleric);
        Assert(before.Ok && before.Risk == LegalityRisk.WardSaveUnrolled && !knownBefore && score < 0f && WardSaveLedger.SavesRolled == rolled,
            $"Before any attempt the ward is legal but unrolled, scores lower, and predicting rolls nothing (risk {before.Risk}, score {score})");

        ScenarioHooks.RollFilter = ForceSave("Sanctuary", 2);
        WardVerdict first = AttackLegality.CommitWard(foe, cleric, DirectAttackKind.Weapon);
        Assert(first == WardVerdict.Failed && WardSaveLedger.SavesRolled == rolled + 1,
            $"The first attempt rolls the Will save once and a failure loses the attack (PHB p.274; got {first})");

        ScenarioHooks.RollFilter = ForceSave("Sanctuary", 20);
        WardVerdict second = AttackLegality.CommitWard(foe, cleric, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Trip));
        Legality after = AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Weapon);
        Assert(second == WardVerdict.Failed && WardSaveLedger.SavesRolled == rolled + 1 && !after.Ok,
            "One save per casting: a later attack (a trip) rolls nothing and fails again; the gate refuses the creature for the duration");
        Assert(WardSaveLedger.HasKnownFailure(foe, cleric) && !AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.AoO).Ok,
            "Nor may the foe take an AoO against it (the known failure, which ThreatSystem.CanMakeAoOAgainst reads)");

        Ward(cleric, SpellNames.SANCTUARY, 15); // a new casting
        Legality recast = AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Weapon);
        WardVerdict third = AttackLegality.CommitWard(foe, cleric, DirectAttackKind.Weapon);
        WardVerdict fourth = AttackLegality.CommitWard(foe, cleric, DirectAttackKind.AoO);
        Assert(recast.Ok && recast.Risk == LegalityRisk.WardSaveUnrolled && third == WardVerdict.Passed && fourth == WardVerdict.Passed
               && WardSaveLedger.SavesRolled == rolled + 2,
            "A new casting is a new save: it rolls once more, and a success leaves the foe unaffected by that casting (no further rolls)");

        WardSaveLedger.ForgetAttacker(foe);
        Assert(AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Weapon).Risk == LegalityRisk.WardSaveUnrolled,
            "A reused slot forgets its old creature's saves (ForgetAttacker)");

        // A cast cancelled at the AoO prompt attempted nothing: the cast core forgets the save its Ward stage rolled.
        ScenarioHooks.RollFilter = ForceSave("Sanctuary", 20);
        WardVerdict cancelled = AttackLegality.CommitWard(foe, cleric, DirectAttackKind.Spell);
        WardSaveLedger.ForgetSanctuarySave(foe, cleric);
        Assert(cancelled == WardVerdict.Passed && AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Weapon).Risk == LegalityRisk.WardSaveUnrolled,
            "A cancelled cast's Sanctuary save is forgotten, so the next attempt rolls again (ForgetSanctuarySave, SPL-152)");
    }

    private static void TestSanctuarySpellOnlyAgainstOpponents()
    {
        var friend = Create("AL_SancFriend", new Vector2Int(0, 0), CharacterTeam.Player);
        var foe = Create("AL_SancSpellFoe", new Vector2Int(2, 0), CharacterTeam.Enemy);
        var cleric = Create("AL_SancSpellCleric", new Vector2Int(1, 0), CharacterTeam.Player);
        Ward(cleric, SpellNames.SANCTUARY, 15);

        int rolled = WardSaveLedger.SavesRolled;
        WardVerdict ally = AttackLegality.CommitWard(friend, cleric, DirectAttackKind.Spell);
        Assert(ally == WardVerdict.NoWard && WardSaveLedger.SavesRolled == rolled
               && AttackLegality.CanDirectlyAttack(friend, cleric, DirectAttackKind.Spell).Risk == LegalityRisk.None,
            "An ally's spell on the warded creature is no attack: no save");
        Assert(AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Spell).Risk == LegalityRisk.WardSaveUnrolled,
            "An opponent's targeted spell meets the ward (PHB p.274 \"even with a targeted spell\")");
        Assert(AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Feint)).Risk == LegalityRisk.None,
            "A feint is not an attack, so it meets no ward");

        // The spell's hostility decides, not the teams (PHB p.274 binds only a creature that attempts to attack).
        SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
        SpellData hold = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON);
        Assert(cure != null && hold != null
               && AttackLegality.CommitWard(foe, cleric, DirectAttackKind.Spell, AttackIntent.ForSpell(cure)) == WardVerdict.NoWard
               && AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Spell, AttackIntent.ForSpell(cure)).Risk == LegalityRisk.None
               && WardSaveLedger.SavesRolled == rolled,
            "A cure cast by an opponent on the warded creature is no attack: no save");
        Assert(AttackLegality.CanDirectlyAttack(friend, cleric, DirectAttackKind.Spell, AttackIntent.ForSpell(hold)).Risk == LegalityRisk.WardSaveUnrolled,
            "A hostile spell from the warded creature's own side (a confused ally) meets the ward");
        Assert(AttackLegality.CanDirectlyAttack(foe, cleric, DirectAttackKind.Spell, AttackIntent.ForSpell(hold)).Risk == LegalityRisk.WardSaveUnrolled,
            "An opponent's Hold Person meets the ward");
    }

    private static void TestHideFromUndead()
    {
        var zombie = Create("AL_Zombie", new Vector2Int(0, 0), CharacterTeam.Enemy);
        var wight = Create("AL_Wight", new Vector2Int(0, 1), CharacterTeam.Enemy);
        var orc = Create("AL_Orc", new Vector2Int(2, 1), CharacterTeam.Enemy);
        var hidden = Create("AL_Hidden", new Vector2Int(1, 0), CharacterTeam.Player);
        zombie.Stats.CreatureType = "Undead";
        zombie.Stats.IsMindless = true;
        wight.Stats.CreatureType = "Undead";
        wight.Stats.IsMindless = false;
        Ward(hidden, SpellNames.HIDE_FROM_UNDEAD, 14);

        int rolled = WardSaveLedger.SavesRolled;
        Assert(!AttackLegality.CanDirectlyAttack(zombie, hidden, DirectAttackKind.Weapon).Ok
               && AttackLegality.CommitWard(zombie, hidden, DirectAttackKind.Weapon) == WardVerdict.Failed
               && WardSaveLedger.SavesRolled == rolled,
            "A mindless undead never perceives the warded creature: no save (PHB p.241)");
        Assert(AttackLegality.CommitWard(orc, hidden, DirectAttackKind.Weapon) == WardVerdict.NoWard,
            "Hide from Undead does not bind a living attacker");

        // Before its save an intelligent undead cannot perceive the warded creature: total concealment, but no refusal
        // and no attack lost (PHB p.241: it may still try to strike an unseen foe it suspects; delegated RAW reading D6).
        Legality wightBefore = AttackLegality.CanDirectlyAttack(wight, hidden, DirectAttackKind.Weapon);
        Assert(wightBefore.Ok && wightBefore.Risk == LegalityRisk.None
               && WardSaveLedger.IsHiddenFromUndead(wight, hidden) && hidden.HasTotalConcealment(wight)
               && !wight.CanVisuallyPerceive(hidden) && !hidden.HasTotalConcealment(orc),
            "Before its save an intelligent undead does not perceive the warded creature (total concealment), and is not barred from attacking");

        var ghast = Create("AL_Ghast", new Vector2Int(2, 0), CharacterTeam.Enemy);
        ghast.Stats.CreatureType = "Undead";
        ghast.Stats.IsMindless = false;
        var all = new List<CharacterController> { zombie, wight, orc, hidden, ghast };

        // A failed save at the turn-start perception step: still unseen, the attack still goes on (no attack lost).
        ScenarioHooks.RollFilter = ForceSave("Hide from Undead", 1);
        WardSaveLedger.RollHideFromUndeadSaves(ghast, all);
        WardSaveLedger.RollHideFromUndeadSaves(ghast, all);
        Assert(WardSaveLedger.SavesRolled == rolled + 1 && WardSaveLedger.IsHiddenFromUndead(ghast, hidden)
               && hidden.GetMissChance(ghast) >= 50
               && AttackLegality.CanDirectlyAttack(ghast, hidden, DirectAttackKind.Weapon).Ok
               && AttackLegality.CommitWard(ghast, hidden, DirectAttackKind.Weapon) == WardVerdict.Passed
               && WardSaveLedger.SavesRolled == rolled + 1,
            "A failed Hide from Undead save is rolled once, leaves the creature unseen (50% miss chance) and loses no attack");

        // The mindless zombie rolls nothing at its perception step.
        WardSaveLedger.RollHideFromUndeadSaves(zombie, all);
        Assert(WardSaveLedger.SavesRolled == rolled + 1, "A mindless undead makes no Hide from Undead save at its perception step");

        // An attack attempted before the perception step rolls the one save; a success lets it perceive the creature.
        ScenarioHooks.RollFilter = ForceSave("Hide from Undead", 20);
        WardVerdict wightCommit = AttackLegality.CommitWard(wight, hidden, DirectAttackKind.Weapon);
        Assert(wightCommit == WardVerdict.Passed && WardSaveLedger.SavesRolled == rolled + 2 && hidden.Stats.HideFromUndeadActive
               && !WardSaveLedger.IsHiddenFromUndead(wight, hidden) && !hidden.HasTotalConcealment(wight),
            "An intelligent undead saves once and, on a success, perceives the creature; the spell is not ended (AI-005)");
        Assert(AttackLegality.CanDirectlyAttack(zombie, hidden, DirectAttackKind.Weapon).Ok == false
               && WardSaveLedger.IsHiddenFromUndead(ghast, hidden),
            "The spell goes on for the undead that did not see through it");
    }
}
}
