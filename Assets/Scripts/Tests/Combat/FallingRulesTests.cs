using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Falling, stalling, the fly spell and Levitate (batch 16 step 6, docs/designs/mm_specials_batch16.md: rule R13,
/// delegated RAW readings DR8 and DR13; <see cref="FallingRules"/>). Checks:
/// - the dice of a fall (DMG p.303): one d6 per full 10 ft., none under 10 ft., at most 20d6; the fly spell's descent
///   (PHB p.232: 60 ft. a round); the falling packet is untyped and not a weapon, so damage reduction does not apply
///   (MM p.307);
/// - in Play mode, who falls (DR13: no creature on the ground; a flier that cannot fly, paralyzed, prone, asleep or dead;
///   a placed creature with no fly speed; not a levitating one), the fall itself (to the ground, the damage in its dice
///   range, none for a dead body, a 5-ft. drop or a ring of feather falling, through damage reduction), the fly spell's
///   speed (60 ft., 40 ft. in medium armor; good maneuverability; the better of two fly speeds), its end aloft (a short
///   descent lands safely; a long one floats then falls the rest), the stall (DMG p.20: average fliers that are dazed
///   stall and drop 150 ft.; good ones hover; the recovery save or 300 ft. more) and Levitate's 20-ft. move.
/// The pure checks run in either mode; the controller checks need Play mode (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class FallingRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== FALLING RULES TESTS (batch 16 step 6) ==========");

        GameManager gm = GameManager.Instance;
        int ceiling = gm != null && gm.Grid != null ? gm.Grid.CeilingFeet : SquareGrid.DefaultDungeonCeilingFeet;
        try
        {
            TestDice();
            TestDescentMath();
            TestFallingPacket();
            if (Application.isPlaying && gm != null)
            {
                TestHelpers.EnsureCoreDatabasesInitialized();
                TestWhoFalls();
                TestFall();
                TestFlySpellSpeed();
                TestFlySpellEndsLow();
                TestFlySpellEndsHigh();
                TestStall();
                TestLevitate();
                TestReviewFixes();
                TestTumbleSoftensFall();
                TestSolidFogSlowsFall();
            }
            else
            {
                Debug.Log("  [SKIP] The controller checks need Play mode with a scene GameManager (TST-009).");
            }
        }
        finally
        {
            if (gm != null && gm.Grid != null)
                gm.Grid.CeilingFeet = ceiling;
            foreach (CharacterController c in _created)
            {
                if (c == null)
                    continue;
                if (gm != null && gm.Grid != null)
                    gm.Grid.ClearCreatureOccupancy(c);
                TokenView view = c.View;
                Object.DestroyImmediate(c.gameObject);
                if (view != null)
                    Object.DestroyImmediate(view.gameObject);
            }
            _created.Clear();
        }

        Debug.Log($"========== Falling Rules Results: {_passed} passed, {_failed} failed ==========");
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

    // ── Pure ──

    private static void TestDice()
    {
        var table = new (int feet, int dice)[] { (-5, 0), (0, 0), (5, 0), (9, 0), (10, 1), (15, 1), (20, 2), (55, 5), (150, 15), (200, 20), (300, 20), (450, 20) };
        foreach (var row in table)
            Assert(FallingRules.DiceFor(row.feet) == row.dice, $"A fall of {row.feet} ft. deals {row.dice}d6 (DMG p.303: 1d6 per 10 ft., at most 20d6); got {FallingRules.DiceFor(row.feet)}");
    }

    private static void TestDescentMath()
    {
        Assert(FallingRules.FeetLeftAfterDescent(100, 1) == 40, "100 ft. up, 1 round of descent: 40 ft. left to fall (PHB p.232: 60 ft. a round)");
        Assert(FallingRules.FeetLeftAfterDescent(100, 2) == 0, "100 ft. up, 2 rounds: it lands");
        Assert(FallingRules.FeetLeftAfterDescent(60, 1) == 0, "60 ft. up, 1 round: it lands");
        Assert(FallingRules.FeetLeftAfterDescent(400, 6) == 40, "400 ft. up, 6 rounds (the most 1d6 gives): 40 ft. left");
        Assert(FallingRules.FeetLeftAfterDescent(30, 0) == 30, "No round of descent: the whole height");
    }

    private static void TestFallingPacket()
    {
        DamagePacket p = DamagePackets.Falling("test");
        Assert(p != null && p.Source == AttackSource.Other && p.Types.Count == 1 && p.Types.Contains(DamageType.Untyped) && !p.IsNonlethal,
            "Falling damage is untyped lethal damage that is not a weapon or natural attack");
        var stats = new CharacterStats("FR_Packet", 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        stats.AddDamageReduction(10, DamageBypassTag.None);
        Assert(stats.PickDamageReduction(p).Amount == 0, "Damage reduction does not apply to a fall (MM p.307: only weapon and natural attacks)");
    }

    // ── Controllers (Play mode) ──

    /// <summary>A level 2 fighter with 200 hp at the start of its turn, made a flier when asked, at <paramref name="feet"/>.</summary>
    private static CharacterController Create(string name, int flyFeet, FlyManeuverability man, int feet)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        controller.Init(stats, new Vector2Int(-64, -64), null, null);
        controller.SetTeam(CharacterTeam.Player);
        _created.Add(controller);
        stats.FlySpeedFeet = flyFeet;
        stats.FlyManeuverability = man;
        stats.AdjustMaxHP(200 - stats.MaxHP);
        stats.CurrentHP = 200;
        controller.StartNewTurn();
        controller.SetElevation(feet, "test");
        return controller;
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

    private static StatusEffectManager Effects(CharacterController c)
    {
        StatusEffectManager m = c.StatusEffectManager;
        if (m == null)
            m = c.gameObject.AddComponent<StatusEffectManager>();
        m.Init(c.Stats);
        return m;
    }

    private static ActiveSpellEffect AddSpell(CharacterController c, string spellId)
        => Effects(c).AddEffect(SpellDatabase.GetSpell(spellId), "FR_Caster", 5);

    private static void TestWhoFalls()
    {
        CharacterController ground = Create("FR_Ground", 0, FlyManeuverability.None, 0);
        ground.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        Assert(!FallingRules.ShouldFall(ground), "A creature on the ground never falls (DR13)");

        CharacterController flier = Create("FR_Flier", 60, FlyManeuverability.Good, 20);
        Assert(!FallingRules.ShouldFall(flier), "A flier aloft that can fly does not fall");
        flier.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        Assert(FallingRules.ShouldFall(flier), "A paralyzed flier falls (PHB p.311)");

        CharacterController prone = Create("FR_Prone", 60, FlyManeuverability.Good, 10);
        prone.ApplyCondition(CombatConditionType.Prone, 10, "test");
        Assert(FallingRules.ShouldFall(prone), "A prone flier aloft falls (DR8: a trip aloft)");

        CharacterController asleep = Create("FR_Asleep", 60, FlyManeuverability.Good, 10);
        asleep.ApplyCondition(CombatConditionType.Asleep, 10, "test");
        Assert(FallingRules.ShouldFall(asleep), "A sleeping flier falls (DR13: helpless)");

        CharacterController walker = Create("FR_Walker", 0, FlyManeuverability.None, 10);
        Assert(FallingRules.ShouldFall(walker), "A creature with no fly speed placed aloft falls");

        CharacterController dazed = Create("FR_Dazed", 60, FlyManeuverability.Average, 10);
        dazed.ApplyCondition(CombatConditionType.Dazed, 1, "test");
        Assert(!FallingRules.ShouldFall(dazed), "A dazed flier does not fall at once (it may stall at its turn's end, DMG p.20)");

        CharacterController levitating = Create("FR_Levitating", 0, FlyManeuverability.None, 10);
        AddSpell(levitating, SpellNames.LEVITATE);
        Assert(FallingRules.IsLevitating(levitating) && !FallingRules.ShouldFall(levitating), "A levitating creature does not fall (PHB p.248)");
    }

    private static void TestFall()
    {
        CharacterController flier = Create("FR_Fall", 60, FlyManeuverability.Good, 20);
        flier.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        int hp = flier.Stats.CurrentHP;
        bool any = FallingRules.ResolveAll(new List<CharacterController> { flier });
        int lost = hp - flier.Stats.CurrentHP;
        Assert(any && flier.ElevationFeet == 0 && lost >= 2 && lost <= 12,
            $"A paralyzed flier at 20 ft. falls to the ground and takes 2d6 ({lost}; DMG p.303)");
        Assert(!flier.HasCondition(CombatConditionType.Prone), "A fall does not make the creature prone (delegated RAW reading 2026-12-02, DMG p.20, p.303)");
        Assert(!FallingRules.ResolveAll(new List<CharacterController> { flier }), "On the ground it falls no more");

        CharacterController high = Create("FR_High", 0, FlyManeuverability.None, 300);
        hp = high.Stats.CurrentHP;
        FallingRules.Fall(high, 300, "test");
        lost = hp - high.Stats.CurrentHP;
        Assert(high.ElevationFeet == 0 && lost >= 20 && lost <= 120, $"A 300-ft. fall deals at most 20d6 ({lost})");

        CharacterController warded = Create("FR_DR", 0, FlyManeuverability.None, 20);
        warded.Stats.AddDamageReduction(10, DamageBypassTag.None);
        hp = warded.Stats.CurrentHP;
        FallingRules.Fall(warded, 20, "test");
        lost = hp - warded.Stats.CurrentHP;
        Assert(lost >= 2, $"Damage reduction 10/- does not reduce falling damage ({lost} of 2d6)");

        CharacterController shortDrop = Create("FR_Short", 0, FlyManeuverability.None, 5);
        hp = shortDrop.Stats.CurrentHP;
        Assert(FallingRules.Fall(shortDrop, 5, "test") == 0 && shortDrop.Stats.CurrentHP == hp && shortDrop.ElevationFeet == 0,
            "A 5-ft. drop deals no damage (less than 10 ft.)");

        CharacterController ringed = Create("FR_Ring", 0, FlyManeuverability.None, 50);
        ringed.Stats.RingGrantsFeatherFall = true;
        hp = ringed.Stats.CurrentHP;
        Assert(FallingRules.Fall(ringed, 50, "test") == 0 && ringed.Stats.CurrentHP == hp && ringed.ElevationFeet == 0,
            "A ring of feather falling lands its wearer safely (DMG p.231)");

        CharacterController dead = Create("FR_Dead", 60, FlyManeuverability.Good, 20);
        dead.Stats.CurrentHP = -10;
        Assert(FallingRules.ShouldFall(dead), "A dead flier falls");
        FallingRules.ResolveAll(new List<CharacterController> { dead });
        Assert(dead.ElevationFeet == 0 && dead.Stats.CurrentHP == -10, "A body falls without a damage roll");
    }

    /// <summary>CMB-306 (combat basics step 14; PHB p.84): a DC 15 Tumble check treats a fall as 10 ft. shorter, once per
    /// fall, for a trained creature that can act; none for a helpless or untrained one. The check's margin is fixed by the
    /// ranks: 40 ranks always succeed.</summary>
    private static void TestTumbleSoftensFall()
    {
        CharacterController acrobat = Create("FR_Tumbler", 0, FlyManeuverability.None, 10);
        acrobat.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = 40 };
        int hp = acrobat.Stats.CurrentHP;
        Assert(FallingRules.Fall(acrobat, 10, "test") == 0 && acrobat.Stats.CurrentHP == hp && acrobat.ElevationFeet == 0,
            "PHB p.84: a successful DC 15 Tumble check makes a 10-ft. fall count as 0 ft.: no damage (CMB-306)");

        CharacterController twenty = Create("FR_Tumbler20", 0, FlyManeuverability.None, 20);
        twenty.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = 40 };
        hp = twenty.Stats.CurrentHP;
        FallingRules.Fall(twenty, 20, "test");
        int lost = hp - twenty.Stats.CurrentHP;
        Assert(lost >= 1 && lost <= 6, $"PHB p.84: once per fall, a 20-ft. fall counts as 10 ft. (1d6, {lost})");

        CharacterController helpless = Create("FR_TumblerHeld", 60, FlyManeuverability.Good, 10);
        helpless.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = 40 };
        helpless.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        hp = helpless.Stats.CurrentHP;
        FallingRules.Fall(helpless, 10, "test");
        lost = hp - helpless.Stats.CurrentHP;
        Assert(lost >= 1 && lost <= 6, $"A paralyzed tumbler cannot react: the whole 10 ft. counts (1d6, {lost})");

        CharacterController untrained = Create("FR_Untrained", 0, FlyManeuverability.None, 10);
        Assert(!TumbleRules.CanTumble(untrained), "Tumble is trained only (PHB p.84): no check untrained");
        hp = untrained.Stats.CurrentHP;
        FallingRules.Fall(untrained, 10, "test");
        lost = hp - untrained.Stats.CurrentHP;
        Assert(lost >= 1 && lost <= 6, $"An untrained creature takes the whole 10-ft. fall (1d6, {lost})");
        Assert(TumbleRules.SoftenFall(untrained, 30, out string none) == 30 && none == null, "SoftenFall makes no check for an untrained creature");
    }

    private static void TestFlySpellSpeed()
    {
        CharacterController c = Create("FR_FlySpeed", 0, FlyManeuverability.None, 0);
        Assert(!AerialMovementRules.HasFlySpeed(c.Stats) && !AerialMovementRules.CanFly(c.Stats), "No fly speed before the spell");
        ActiveSpellEffect e = AddSpell(c, SpellNames.FLY);
        Assert(e != null && c.Stats.FlySpellActive && AerialMovementRules.CanFly(c.Stats) && c.Stats.SpeedFeetFor(MovementMode.Fly) == 60
               && AerialMovementRules.EffectiveManeuverability(c.Stats) == FlyManeuverability.Good,
            $"Fly gives a fly speed of 60 ft., good (PHB p.232); got {c.Stats.SpeedFeetFor(MovementMode.Fly)} ft., {AerialMovementRules.EffectiveManeuverability(c.Stats)}");
        Assert(AerialMovementRules.IsFlying(c), "With the spell the subject flies (60 ft. is not less than its land speed, DR7)");

        c.Stats.CurrentEncumbrance = EncumbranceLevel.Medium;
        Assert(c.Stats.SpeedFeetFor(MovementMode.Fly) == 40, $"Fly in a medium load: 40 ft. (PHB p.232); got {c.Stats.SpeedFeetFor(MovementMode.Fly)}");
        c.Stats.CurrentEncumbrance = EncumbranceLevel.Light;

        CharacterController clumsy = Create("FR_TwoSpeeds", 30, FlyManeuverability.Clumsy, 0);
        AddSpell(clumsy, SpellNames.FLY);
        Assert(clumsy.Stats.SpeedFeetFor(MovementMode.Fly) == 60 && AerialMovementRules.EffectiveManeuverability(clumsy.Stats) == FlyManeuverability.Good,
            "A clumsy 30-ft. flier under Fly flies 60 ft., good (the faster flight and its maneuverability; delegated RAW reading 2026-12-02)");
        CharacterController fast = Create("FR_FastFlier", 90, FlyManeuverability.Average, 0);
        AddSpell(fast, SpellNames.FLY);
        Assert(fast.Stats.SpeedFeetFor(MovementMode.Fly) == 90 && AerialMovementRules.EffectiveManeuverability(fast.Stats) == FlyManeuverability.Average,
            "A 90-ft. average flier under Fly keeps its own flight");

        Effects(c).RemoveEffect(e);
        Assert(!c.Stats.FlySpellActive && !AerialMovementRules.CanFly(c.Stats) && !c.AerialFall.Active,
            "The spell's end on the ground takes the fly speed and starts no descent");
    }

    private static void TestFlySpellEndsLow()
    {
        CharacterController c = Create("FR_FlyLow", 0, FlyManeuverability.None, 0);
        ActiveSpellEffect e = AddSpell(c, SpellNames.FLY);
        c.SetElevation(15, "test");
        Assert(!FallingRules.ShouldFall(c), "A fly spell's subject aloft does not fall");
        int hp = c.Stats.CurrentHP;
        Effects(c).RemoveEffect(e);
        Assert(c.AerialFall.DescentPending && c.ElevationFeet == 15 && !FallingRules.ShouldFall(c),
            "The spell's end aloft waits for the next check and the subject does not fall");
        FallingRules.ResolveAll(new List<CharacterController> { c });
        Assert(c.ElevationFeet == 0 && c.Stats.CurrentHP == hp && !c.AerialFall.Active,
            "At 15 ft. the first round of descent (60 ft.) lands it safely (PHB p.232)");

        CharacterController recast = Create("FR_FlyRecast", 0, FlyManeuverability.None, 0);
        AddSpell(recast, SpellNames.FLY);
        recast.SetElevation(15, "test");
        AddSpell(recast, SpellNames.FLY);
        FallingRules.ResolveAll(new List<CharacterController> { recast });
        Assert(recast.ElevationFeet == 15 && recast.Stats.FlySpellActive && !recast.AerialFall.Active,
            "A fly spell recast aloft (the old copy removed first) starts no descent");
    }

    private static void TestFlySpellEndsHigh()
    {
        GameManager.Instance.Grid.CeilingFeet = 500;
        CharacterController c = Create("FR_FlyHigh", 0, FlyManeuverability.None, 0);
        ActiveSpellEffect e = AddSpell(c, SpellNames.FLY);
        c.SetElevation(130, "test");
        int hp = c.Stats.CurrentHP;
        Effects(c).RemoveEffect(e);
        FallingRules.ResolveAll(new List<CharacterController> { c });
        int rounds = c.AerialFall.DescentRounds;
        Assert(c.ElevationFeet == 70 && c.AerialFall.Descending && rounds >= 1 && rounds <= 6 && c.AerialFall.DescentRoundsDone == 1,
            $"At 130 ft. the first round floats it down to 70 ft. and rolls 1d6 rounds ({rounds}; PHB p.232)");
        Assert(!FallingRules.ShouldFall(c), "A descending subject does not fall");
        for (int i = 0; i < 8 && c.ElevationFeet > 0; i++)
            FallingRules.AtTurnStart(c);
        int lost = hp - c.Stats.CurrentHP;
        bool ok = rounds >= 3
            ? lost == 0
            : rounds == 2 ? lost == 0 : lost >= 7 && lost <= 42;
        // rounds 1: it falls the last 70 ft. at its next turn start (7d6); rounds 2: 70 -> 10 ft., then falls 10 ft. (1d6);
        // rounds 3 or more: 70 -> 10 -> lands.
        if (rounds == 2)
            ok = lost >= 1 && lost <= 6;
        Assert(c.ElevationFeet == 0 && !c.AerialFall.Active && ok,
            $"It floats 60 ft. a round for its {rounds} rounds and falls the rest ({lost} damage)");
    }

    private static void TestStall()
    {
        GameManager.Instance.Grid.CeilingFeet = 500;
        CharacterController good = Create("FR_GoodDazed", 60, FlyManeuverability.Good, 400);
        good.ApplyCondition(CombatConditionType.Dazed, 1, "test");
        Assert(!FallingRules.StallsAtTurnEnd(good), "A good flier that is dazed hovers and does not stall (DR13)");

        CharacterController ok = Create("FR_AverageFine", 60, FlyManeuverability.Average, 400);
        // It flew its minimum forward speed this turn (half its 60 ft., DMG p.20; batch 16 step 7's rule, TST-055).
        ok.AerialFlight.ForwardSquaresThisTurn = 6;
        Assert(!FallingRules.StallsAtTurnEnd(ok), "An average flier that can act does not stall");

        CharacterController c = Create("FR_Stall", 60, FlyManeuverability.Average, 400);
        c.ApplyCondition(CombatConditionType.Dazed, 1, "test");
        Assert(FallingRules.StallsAtTurnEnd(c), "An average flier that is dazed at its turn's end stalls (DMG p.20, DR13)");
        int hp = c.Stats.CurrentHP;
        FallingRules.AtTurnEnd(c);
        Assert(c.ElevationFeet == 250 && c.AerialFall.Stalled && c.AerialFall.StallFeetFallen == 150 && c.Stats.CurrentHP == hp,
            "The stall drops it 150 ft. that round, no damage while still aloft");
        Assert(!FallingRules.StallsAtTurnEnd(c), "A stalled flier does not stall again");
        FallingRules.AtTurnStart(c);
        int lost = hp - c.Stats.CurrentHP;
        bool recovered = c.ElevationFeet == 250 && !c.AerialFall.Stalled && lost == 0;
        bool fell = c.ElevationFeet == 0 && !c.AerialFall.Active && lost >= 20 && lost <= 120;
        Assert(recovered || fell,
            $"At its next turn it recovers (DC 20 Reflex) or falls the last 250 ft. and takes 20d6 for the whole 400-ft. fall ({c.ElevationFeet} ft., {lost} damage)");
        Assert(c.Actions.NoFurtherActions && !c.Actions.HasMoveAction && !c.Actions.HasStandardAction && !c.Actions.HasFullRoundAction
               && !c.Actions.HasSwiftAction && !MovementService.CanStartMovement(c, MoveKind.FiveFootStep).Ok,
            "The recovery takes its whole turn, whatever the save gave: no move, standard, full-round, swift action or 5-ft. step (DMG p.20)");
        c.StartNewTurn();
        Assert(!c.Actions.NoFurtherActions && c.Actions.HasStandardAction, "The turn after, it acts again");
    }

    /// <summary>Each 10 ft. of solid fog that a faller passes takes 1d6 off the damage (PHB p.281; batch 17 step 4b, SPL-470).</summary>
    private static void TestSolidFogSlowsFall()
    {
        CharacterController c = Create("FR_Fog", 0, FlyManeuverability.None, 40);
        Vector2Int at = c.GridPosition;
        int Lost(int feet)
        {
            c.SetElevation(feet, "test");
            c.Stats.CurrentHP = 200;
            FallingRules.Fall(c, feet, "test");
            return 200 - c.Stats.CurrentHP;
        }
        TestHelpers.InZone<SolidFogAreaEffect>(at.x, at.x, at.y, at.y, () =>
        {
            Assert(SolidFogAreaEffect.FeetFallenThrough(c, 40, 0) == 20 && SolidFogAreaEffect.FeetFallenThrough(c, 15, 0) == 15
                   && SolidFogAreaEffect.FeetFallenThrough(c, 60, 40) == 0,
                $"The fog is 20 ft. high: a fall from 40 ft. passes 20 ft. of it, one from 15 ft. 15 ft. ({SolidFogAreaEffect.FeetFallenThrough(c, 40, 0)}, {SolidFogAreaEffect.FeetFallenThrough(c, 15, 0)})");
            int max = 0, min = 99;
            for (int i = 0; i < 60; i++)
            {
                int lost = Lost(40);
                max = Mathf.Max(max, lost);
                min = Mathf.Min(min, lost);
            }
            Assert(min >= 2 && max <= 12, $"A 40-ft. fall through 20 ft. of solid fog deals 2d6, not 4d6 ({min}-{max} in 60 falls)");
            Assert(Lost(20) == 0 && c.ElevationFeet == 0, "A 20-ft. fall inside it deals nothing");
            Assert(FallingRules.CanLevitateMove(c, 5, out _) == false, "Fixture: no levitate move without the spell");
            c.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = 40 };
            Assert(Lost(30) == 0, "A 30-ft. fall through 20 ft. of it, tumbled: 3d6 less one for the tumble and two for the fog (PHB p.84, p.281)");
        });
        TestHelpers.InZone<FogCloudAreaEffect>(at.x, at.x, at.y, at.y, () =>
            Assert(SolidFogAreaEffect.FeetFallenThrough(c, 40, 0) == 0 && Lost(40) >= 4, "A Fog Cloud does not slow a fall"));

        GameManager.Instance.Grid.CeilingFeet = 60;
        CharacterController lifted = Create("FR_FogLevitate", 0, FlyManeuverability.None, 0);
        if (!PlaceOnFreeSquare(lifted))
        {
            Assert(false, "a free square for levitating in fog");
            return;
        }
        AddSpell(lifted, SpellNames.LEVITATE);
        at = lifted.GridPosition;
        TestHelpers.InZone<SolidFogAreaEffect>(at.x, at.x, at.y, at.y, () =>
        {
            Assert(FallingRules.CanLevitateMove(lifted, 5, out _) && !FallingRules.CanLevitateMove(lifted, 10, out string why),
                "A levitating creature moves 5 ft. at a time in solid fog (PHB p.281)");
            lifted.Stats.FreedomOfMovementActive = true;
            Assert(FallingRules.CanLevitateMove(lifted, 10, out _), "Freedom of Movement lifts that (DR29)");
            lifted.Stats.FreedomOfMovementActive = false;
        });
        TestHelpers.InZone<FogCloudAreaEffect>(at.x, at.x, at.y, at.y, () =>
            Assert(FallingRules.CanLevitateMove(lifted, 10, out _), "A Fog Cloud does not slow the spell's lift"));
    }

    private static void TestLevitate()
    {
        GameManager.Instance.Grid.CeilingFeet = SquareGrid.DefaultDungeonCeilingFeet;
        CharacterController c = Create("FR_Levitate", 0, FlyManeuverability.None, 0);
        // Levitate's move tests the creature's space on the map (batch 16 step 7): the fixture stands on a free square,
        // not off the map where every fixture is made (TST-055).
        if (!PlaceOnFreeSquare(c))
        {
            Assert(false, "a free square for the levitate checks");
            return;
        }
        Assert(!FallingRules.CanLevitateMove(c, 5, out _), "Without Levitate there is no levitate move");
        ActionDefinition entry = ActionCatalog.Get(ActionIds.LevitateMove);
        Assert(entry != null && !entry.Executor.CanStart(c).Ok, "The levitate move entry is refused to a creature not levitating");
        AddSpell(c, SpellNames.LEVITATE);
        Assert(entry.Executor.CanStart(c).Ok, "A levitating creature has the levitate move");
        Assert(FallingRules.CanLevitateMove(c, 10, out _), "Up 10 ft. from the ground");
        Assert(FallingRules.CanLevitateMove(c, 15, out _), "Up 15 ft. (its 5-ft. space reaches the 20-ft. ceiling)");
        Assert(!FallingRules.CanLevitateMove(c, 20, out _), "Not up 20 ft. under a 20-ft. ceiling (Q4)");
        Assert(!FallingRules.CanLevitateMove(c, -5, out _), "Not below the ground");
        Assert(!FallingRules.CanLevitateMove(c, 0, out _) && !FallingRules.CanLevitateMove(c, 7, out _) && !FallingRules.CanLevitateMove(c, 25, out _),
            "Only 5 to 20 ft. in 5-ft. steps (PHB p.248)");
        GameManager.Instance.Grid.CeilingFeet = 60;
        Assert(FallingRules.CanLevitateMove(c, 20, out _), "Up 20 ft. under a higher ceiling");
        c.SetElevation(10, "test");
        Assert(!FallingRules.ShouldFall(c) && FallingRules.CanLevitateMove(c, -10, out _), "Aloft it does not fall and can come down 10 ft.");
        Assert(LevitateMoveActionExecutor.DeltaOf("+20") == 20 && LevitateMoveActionExecutor.DeltaOf("-10") == -10 && LevitateMoveActionExecutor.DeltaOf(null) == 0,
            "The entry's variant names the height change");
        c.AerialFall.LevitateFeetThisTurn = 15;
        Assert(!FallingRules.CanLevitateMove(c, -10, out _) && FallingRules.CanLevitateMove(c, -5, out _),
            "After 15 ft. this turn, only 5 ft. more (PHB p.248: as much as 20 ft. each round)");
        FallingRules.AtTurnStart(c);
        Assert(c.AerialFall.LevitateFeetThisTurn == 0 && FallingRules.CanLevitateMove(c, -10, out _), "Its next turn starts a new 20 ft.");
        c.Actions.UseMoveAction();
        Assert(!FallingRules.CanLevitateMove(c, -10, out _), "No move action left: no levitate move");
        c.StartNewTurn();
        Assert(c.ElevationFeet == 10 && !MovementService.CanStartMovement(c, MoveKind.Move).Ok && !MovementService.CanStartMovement(c, MoveKind.FiveFootStep).Ok,
            "Levitating aloft, it has no movement across the ground (PHB p.248: up or down only)");
        c.SetElevation(0, "test");
        Assert(MovementService.CanStartMovement(c, MoveKind.Move).Ok, "On the ground the levitating creature walks");
    }

    /// <summary>The batch 16 step 6 review's fixes (2026-12-02).</summary>
    private static void TestReviewFixes()
    {
        GameManager.Instance.Grid.CeilingFeet = 500;

        // One comparison for the speed and the maneuverability: fly 60 (average) in medium armor is 40 ft., the spell's 40 ft.
        CharacterController armored = Create("FR_ArmoredFlier", 60, FlyManeuverability.Average, 0);
        armored.Stats.EquippedArmorItem = ItemDatabase.CloneItem(ItemID.ArmorBreastplate);
        AddSpell(armored, SpellNames.FLY);
        armored.SetElevation(100, "test");
        Assert(armored.Stats.ArmorReducesSpeed && AerialMovementRules.OwnFlySpeedUsableFeet(armored.Stats) == 40
               && AerialMovementRules.FlySpellUsableFeet(armored.Stats) == 40 && armored.Stats.SpeedFeetFor(MovementMode.Fly) == 40,
            $"An average 60-ft. flier in a breastplate under Fly: its own flight 40 ft., the spell's 40 ft. (PHB p.123, p.232); got {AerialMovementRules.OwnFlySpeedUsableFeet(armored.Stats)}, {AerialMovementRules.FlySpellUsableFeet(armored.Stats)}");
        Assert(AerialMovementRules.FliesByFlySpell(armored.Stats) && AerialMovementRules.EffectiveManeuverability(armored.Stats) == FlyManeuverability.Good,
            "On the tie it flies by the spell, good (the better maneuverability; delegated RAW reading 2026-12-02)");
        armored.ApplyCondition(CombatConditionType.Stunned, 1, "test");
        Assert(!FallingRules.StallsAtTurnEnd(armored), "Stunned, the good flight hovers and does not stall (DR13)");

        // A fly spell's subject can charge but not run (PHB p.232).
        CharacterController runner = Create("FR_FlyRunner", 0, FlyManeuverability.None, 0);
        Assert(MovementService.CanStartMovement(runner, MoveKind.Run).Ok, "Walking, it can run");
        AddSpell(runner, SpellNames.FLY);
        Assert(AerialMovementRules.IsFlying(runner) && !AerialMovementRules.CanRunInCurrentMode(runner)
               && !MovementService.CanStartMovement(runner, MoveKind.Run).Ok && runner.Stats.CanCharge,
            "Flying by its fly spell it cannot run (PHB p.232) but may charge");
        CharacterController ownFaster = Create("FR_OwnFaster", 90, FlyManeuverability.Average, 0);
        AddSpell(ownFaster, SpellNames.FLY);
        Assert(AerialMovementRules.IsFlying(ownFaster) && AerialMovementRules.CanRunInCurrentMode(ownFaster)
               && MovementService.CanStartMovement(ownFaster, MoveKind.Run).Ok,
            "Flying by its own faster flight it may run");

        // No dropping prone above the ground (PHB p.311: prone is lying on the ground).
        CharacterController aloft = Create("FR_DropProneAloft", 60, FlyManeuverability.Good, 20);
        ActionDefinition dropProne = ActionCatalog.Get(ActionIds.DropProne);
        Assert(!string.IsNullOrEmpty(GameManager.Instance.GetDropProneDisabledReason(aloft)) && dropProne != null && !dropProne.Executor.CanStart(aloft).Ok,
            "A flier aloft cannot drop prone (the PC button, the catalog entry and the AI's legal set)");
        aloft.SetElevation(0, "test");
        Assert(string.IsNullOrEmpty(GameManager.Instance.GetDropProneDisabledReason(aloft)), "On the ground it can");

        // A stall's damage counts the whole fall since the stall began, also when it comes down because it cannot fly.
        CharacterController staller = Create("FR_StallParalyzed", 60, FlyManeuverability.Average, 400);
        staller.ApplyCondition(CombatConditionType.Dazed, 1, "test");
        FallingRules.AtTurnEnd(staller);
        staller.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        int hp = staller.Stats.CurrentHP;
        FallingRules.ResolveAll(new List<CharacterController> { staller });
        int lost = hp - staller.Stats.CurrentHP;
        Assert(staller.ElevationFeet == 0 && !staller.AerialFall.Active && lost >= 20 && lost <= 120,
            $"Stalled 150 ft., then paralyzed at 250 ft.: it falls and takes 20d6 for the whole 400 ft. ({lost})");

        // A new fly spell ends a running descent, so a later paralysis drops the subject at once (DR13).
        CharacterController recast = Create("FR_DescentRecast", 0, FlyManeuverability.None, 0);
        ActiveSpellEffect first = AddSpell(recast, SpellNames.FLY);
        recast.SetElevation(130, "test");
        Effects(recast).RemoveEffect(first);
        FallingRules.ResolveAll(new List<CharacterController> { recast });
        bool descending = recast.AerialFall.Descending;
        AddSpell(recast, SpellNames.FLY);
        Assert(descending && !recast.AerialFall.Active && recast.ElevationFeet == 70, "A fly spell cast on a descending subject ends the descent");
        recast.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        Assert(FallingRules.ShouldFall(recast), "Then paralyzed, it falls (DR13)");
        FallingRules.ResolveAll(new List<CharacterController> { recast });
        Assert(recast.ElevationFeet == 0, "It reaches the ground");
    }
}
}
