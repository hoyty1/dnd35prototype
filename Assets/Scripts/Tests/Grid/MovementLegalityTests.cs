using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Grid
{
/// <summary>
/// The one movement legality check (MovementService.CanStartMovement; batch 12 step 22, GRID-019, GRID-022), for PCs and
/// NPCs alike (the PC buttons, the NPC movement executors, the AI's 5-foot steps and withdraws and the compulsion
/// controllers all ask it):
/// - a 5-foot step: not in a round with other movement, only one a round, not with a speed of 5 ft or less (PHB p.144);
/// - no other movement after a 5-foot step (PHB p.144; p.143 for the withdraw);
/// - no movement while prone (PHB p.142-143), pinned or held by a condition that prevents movement;
/// - withdraw: a full-round action at double speed, never while blinded (PHB p.143);
/// - Restricted Withdraw: a creature limited to a single action (slowed, disabled) withdraws as a standard action at its
///   speed, and never with the full-round withdraw (PHB p.144);
/// - a nauseated creature (a move action only) may move but never double move, run, withdraw or charge;
/// - the budgets: a move its speed, a double move or withdraw double, a run four times (three times in heavy armor or
///   with a heavy load, PHB p.144, p.162);
/// - no run or charge while entangled (PHB p.309), fatigued (p.308) or exhausted;
/// - the run (combat basics step 13, CMB-202; RunRules): five times with the Run feat in light or no armor and a light
///   load, else four (PHB p.99); no run while blinded or resting after its limit (PHB p.144), while a move, double move,
///   withdraw, charge and partial charge stay legal during the rest (delegated RAW reading 2026-12-20); the rest ends
///   after 10 rounds; the flight cache's key moves when the run's legality does (combat basics step 13 review);
///   the Constitution limit (free for rounds equal to the score, then a DC 10 +1 check; a failure starts a 1-minute rest;
///   none for a creature with no Constitution score, MM p.312); the count restarts after a turn without a run; the
///   runner's Dexterity loss (the Running condition) unless it has the Run feat;
/// - CombatFlowService.CanPerformWithdraw and GameManager.GetWithdrawMoveRangeSquares read the same rule;
/// - the charge's clear path (PHB p.154; CMB-132, CMB-199): the squares every line between the starting and ending spaces
///   passes through (their convex hull; an edge or corner touch is not a crossing), the straight steps inside it, and which
///   creatures a charge may pass (helpless or dead ones only; ChargeRules.LetsChargePass);
/// - the per-mover square question (MovementTerrain; owner interpretation 2026-10-29): difficult terrain slows every mover
///   but an incorporeal one or a flier (batch 16 step 2), for a plain move's path cost as for a charge line; Freedom of Movement ignores only a Web's;
/// - fog (batch 17 step 4b, R6): what a fogged square costs each mover, no 5-foot step in it or while blinded, and the 5-foot
///   full-round move of a creature too slow for a square (PHB p.163; MinimumMoveRules);
/// - the one move executor's requests (batch 13 step 9, GameManager.ExecuteMoveAction): MoveRequest.ForUi sets no quirk bit
///   and converts the standard action; MoveRequest.ForAI sets only AiSegmentLoop; the builders' modifiers (LoggingOnStart
///   included); a pathless move is refused with MoveAttempt.NoPath and spends nothing, and the spend precedes the first step
///   (D3, batch 13 step 10); and the classification of the AI's move sites as a source scan, its one
///   standard-action second move included (AI-122).
/// Play mode only: CharacterController.Init needs Awake (TST-009).
/// </summary>
public static class MovementLegalityTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== MOVEMENT LEGALITY TESTS ==========");

        try
        {
            TestHealthyMayStartEveryFullTurnMovement();
            TestBudgets();
            TestNoMovementAfterFiveFootStep();
            TestNoFiveFootStepAfterMoving();
            TestOneFiveFootStepOnly();
            TestSpeedFiveFeetHasNoFiveFootStep();
            TestProneRefusesMovement();
            TestPinnedRefusesMovement();
            TestParalyzedRefusesMovement();
            TestBlindedCannotWithdraw();
            TestSlowedRestrictedWithdraw();
            TestDisabledRestrictedWithdraw();
            TestNauseatedMoveOnly();
            TestNoMoveActionLeft();
            TestSecondMoveLegality();
            TestEntangledNoRunOrCharge();
            TestFatiguedNoRunOrCharge();
            TestRunMultiplierHeavyArmorAndLoad();
            TestRunFeatMultiplier();
            TestRunRefusalsBlindedAndResting();
            TestRunConstitutionLimit();
            TestRunDexterityLoss();
            TestWithdrawServiceAgrees();
            TestChargeLineGeometry();
            TestChargePassesOnlyHelplessCreatures();
            TestMovementTerrainExemptions();
            TestFogCosts();
            TestFiveFootStepInFog();
            TestDarkCosts();
            TestMovesInTheDark();
            TestMinimumMove();
            TestMoveRequestBuilders();
            TestTumbleRules();
            TestCutShortPathEndsInLegalSpace();
            TestExecuteMoveActionSpends();
            TestMoveSiteClassification();
        }
        finally
        {
            foreach (CharacterController c in _created)
                if (c != null)
                    Object.DestroyImmediate(c.gameObject);
            _created.Clear();
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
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

    /// <summary>A level 2 fighter (speed 30 ft, 6 squares) at the start of its turn.</summary>
    private static CharacterController Create(string name)
    {
        var go = new GameObject($"{name}_GO");
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        controller.Init(stats, new Vector2Int(40, 40), null, null);
        controller.SetTeam(CharacterTeam.Player);
        _created.Add(controller);
        controller.StartNewTurn();
        return controller;
    }

    private static bool Ok(CharacterController c, MoveKind kind, int squares = 0) => MovementService.CanStartMovement(c, kind, squares).Ok;

    private static string Why(CharacterController c, MoveKind kind, int squares = 0) => MovementService.CanStartMovement(c, kind, squares).ToString();

    private static int Speed(CharacterController c) => MovementService.SingleMoveBudgetSquares(c);

    private static void TestHealthyMayStartEveryFullTurnMovement()
    {
        var c = Create("ML_Healthy");
        Assert(Speed(c) == 6, $"Fixture: speed 30 ft is 6 squares ({Speed(c)})");
        Assert(Ok(c, MoveKind.Move) && Ok(c, MoveKind.DoubleMove) && Ok(c, MoveKind.Run) && Ok(c, MoveKind.Withdraw)
               && Ok(c, MoveKind.FiveFootStep) && Ok(c, MoveKind.Charge),
            $"A healthy creature may move, double move, run, withdraw, 5-foot step and charge ({Why(c, MoveKind.Withdraw)})");
        Assert(!Ok(c, MoveKind.RestrictedWithdraw),
            $"Restricted Withdraw is only for a creature limited to a single action ({Why(c, MoveKind.RestrictedWithdraw)})");
        Assert(MovementService.WithdrawKindFor(c) == MoveKind.Withdraw, "A healthy creature withdraws with the full-round withdraw");
    }

    private static void TestBudgets()
    {
        var c = Create("ML_Budgets");
        int s = Speed(c);
        Assert(Ok(c, MoveKind.Move, s) && !Ok(c, MoveKind.Move, s + 1), $"A move covers up to the speed ({Why(c, MoveKind.Move, s + 1)})");
        Assert(Ok(c, MoveKind.DoubleMove, 2 * s) && !Ok(c, MoveKind.DoubleMove, 2 * s + 1), "A double move covers up to double speed");
        Assert(Ok(c, MoveKind.Withdraw, 2 * s) && !Ok(c, MoveKind.Withdraw, 2 * s + 1), "A withdraw covers up to double speed (PHB p.143)");
        Assert(Ok(c, MoveKind.Run, 4 * s) && !Ok(c, MoveKind.Run, 4 * s + 1), "A run covers up to four times the speed (PHB p.144)");
        Assert(Ok(c, MoveKind.FiveFootStep, 1) && !Ok(c, MoveKind.FiveFootStep, 2), "A 5-foot step moves one square");
        Assert(Ok(c, MoveKind.Charge, 2 * s) && !Ok(c, MoveKind.Charge, 2 * s + 1), "A charge covers up to double speed (PHB p.154)");
        Assert(MovementService.WithdrawBudgetSquares(c) == 2 * s, "The withdraw budget is double speed");
        if (GameManager.Instance != null)
            Assert(GameManager.Instance.GetWithdrawMoveRangeSquares(c) == 2 * s, "GameManager.GetWithdrawMoveRangeSquares reads the same budget");
    }

    private static void TestNoMovementAfterFiveFootStep()
    {
        var c = Create("ML_After5ft");
        c.HasTakenFiveFootStep = true;
        Assert(!Ok(c, MoveKind.Move) && !Ok(c, MoveKind.DoubleMove) && !Ok(c, MoveKind.Run) && !Ok(c, MoveKind.Withdraw) && !Ok(c, MoveKind.Charge),
            $"No move, double move, run, withdraw or charge after a 5-foot step (PHB p.144) ({Why(c, MoveKind.Move)}; {Why(c, MoveKind.Withdraw)})");
    }

    private static void TestNoFiveFootStepAfterMoving()
    {
        var c = Create("ML_AfterMove");
        c.Actions.UseMoveAction();
        c.HasMovedThisTurn = true;
        Assert(!Ok(c, MoveKind.FiveFootStep), $"No 5-foot step in a round with other movement (PHB p.144) ({Why(c, MoveKind.FiveFootStep)})");
        Assert(Ok(c, MoveKind.Move), $"A second move (the standard action converted) is still legal ({Why(c, MoveKind.Move)})");
    }

    private static void TestOneFiveFootStepOnly()
    {
        var c = Create("ML_Second5ft");
        c.HasTakenFiveFootStep = true;
        Assert(!Ok(c, MoveKind.FiveFootStep), $"Only one 5-foot step a round (PHB p.144) ({Why(c, MoveKind.FiveFootStep)})");
    }

    private static void TestSpeedFiveFeetHasNoFiveFootStep()
    {
        var c = Create("ML_Speed5");
        c.Stats.BaseSpeed = 1;
        Assert(Speed(c) == 1, $"Fixture: speed 5 ft ({Speed(c)} square)");
        Assert(!Ok(c, MoveKind.FiveFootStep) && Ok(c, MoveKind.Move),
            $"A creature with a speed of 5 ft takes no 5-foot step but may move (PHB p.144) ({Why(c, MoveKind.FiveFootStep)})");
    }

    private static void TestProneRefusesMovement()
    {
        var c = Create("ML_Prone");
        c.ApplyCondition(CombatConditionType.Prone, -1, "Test");
        Assert(!Ok(c, MoveKind.Move) && !Ok(c, MoveKind.Withdraw) && !Ok(c, MoveKind.FiveFootStep) && !Ok(c, MoveKind.Charge),
            $"A prone creature takes no ordinary movement or 5-foot step (PHB p.142-143) ({Why(c, MoveKind.Move)})");
    }

    private static void TestPinnedRefusesMovement()
    {
        var c = Create("ML_Pinned");
        c.ApplyCondition(CombatConditionType.Pinned, -1, "Test");
        Assert(!Ok(c, MoveKind.Move) && !Ok(c, MoveKind.Withdraw) && !Ok(c, MoveKind.FiveFootStep),
            $"A pinned creature takes no movement (PHB p.156) ({Why(c, MoveKind.Withdraw)})");
    }

    private static void TestParalyzedRefusesMovement()
    {
        var c = Create("ML_Paralyzed");
        c.ApplyCondition(CombatConditionType.Paralyzed, 2, "Test");
        Assert(!Ok(c, MoveKind.Move) && !Ok(c, MoveKind.FiveFootStep) && !Ok(c, MoveKind.Withdraw),
            $"A condition that prevents movement refuses every movement ({Why(c, MoveKind.Move)})");
    }

    private static void TestBlindedCannotWithdraw()
    {
        var c = Create("ML_Blinded");
        c.ApplyCondition(CombatConditionType.Blinded, 3, "Test");
        Assert(!Ok(c, MoveKind.Withdraw), $"A blinded creature cannot withdraw (PHB p.143) ({Why(c, MoveKind.Withdraw)})");
        Assert(Ok(c, MoveKind.Move) && !Ok(c, MoveKind.FiveFootStep), $"A blinded creature may still move, but takes no 5-foot step (PHB p.304; DR22) ({Why(c, MoveKind.FiveFootStep)})");

        var slowed = Create("ML_BlindedSlowed");
        slowed.ApplyCondition(CombatConditionType.Blinded, 3, "Test");
        slowed.ApplySlowEffect(3, null);
        Assert(!Ok(slowed, MoveKind.RestrictedWithdraw), $"Nor a Restricted Withdraw ({Why(slowed, MoveKind.RestrictedWithdraw)})");
    }

    private static void TestSlowedRestrictedWithdraw()
    {
        var c = Create("ML_Slowed");
        c.ApplySlowEffect(3, null);
        int s = Speed(c);
        Assert(c.Actions.SingleActionOnly, "Fixture: a slowed creature is limited to a single action (PHB p.280)");
        Assert(!Ok(c, MoveKind.Withdraw), $"A slowed creature has no full-round withdraw ({Why(c, MoveKind.Withdraw)})");
        Assert(MovementService.WithdrawKindFor(c) == MoveKind.RestrictedWithdraw, "Its withdraw is a Restricted Withdraw");
        Assert(Ok(c, MoveKind.RestrictedWithdraw, s) && !Ok(c, MoveKind.RestrictedWithdraw, s + 1),
            $"A Restricted Withdraw moves up to the speed, not double (PHB p.144) ({Why(c, MoveKind.RestrictedWithdraw, s + 1)})");
        Assert(MovementService.WithdrawBudgetSquares(c) == s, $"The withdraw budget is the speed ({MovementService.WithdrawBudgetSquares(c)} vs {s})");
        Assert(!Ok(c, MoveKind.DoubleMove) && !Ok(c, MoveKind.Run), "A single-action creature neither double moves nor runs");
        Assert(Ok(c, MoveKind.Move) && Ok(c, MoveKind.Charge, s) && !Ok(c, MoveKind.Charge, s + 1),
            "It may move, and its charge is a partial charge at speed (PHB p.154, D2)");

        c.CommitStandardAction();
        Assert(!Ok(c, MoveKind.RestrictedWithdraw) && !Ok(c, MoveKind.Move),
            $"After its single standard action no withdraw or move is left ({Why(c, MoveKind.RestrictedWithdraw)})");
    }

    private static void TestDisabledRestrictedWithdraw()
    {
        var c = Create("ML_Disabled");
        c.Stats.CurrentHP = 0;
        Assert(c.CurrentHPState == HPState.Disabled && c.Actions.SingleActionOnly, "Fixture: 0 hp is disabled, a single action (PHB p.145)");
        Assert(Ok(c, MoveKind.RestrictedWithdraw, Speed(c)) && !Ok(c, MoveKind.Withdraw),
            $"A disabled creature may make a Restricted Withdraw, not the full-round withdraw ({Why(c, MoveKind.RestrictedWithdraw)})");
        if (GameManager.Instance != null)
            Assert(GameManager.Instance.GetWithdrawMoveRangeSquares(c) == Speed(c), "GameManager's withdraw budget is the speed for it");
    }

    private static void TestNauseatedMoveOnly()
    {
        var c = Create("ML_Nauseated");
        c.ApplyCondition(CombatConditionType.Nauseated, 2, "Test");
        Assert(c.Actions.MoveActionOnly, "Fixture: nauseated is a move action only");
        Assert(Ok(c, MoveKind.Move), $"A nauseated creature may move ({Why(c, MoveKind.Move)})");
        Assert(!Ok(c, MoveKind.DoubleMove) && !Ok(c, MoveKind.Run) && !Ok(c, MoveKind.Withdraw)
               && !Ok(c, MoveKind.RestrictedWithdraw) && !Ok(c, MoveKind.Charge),
            $"but never double moves, runs, withdraws or charges ({Why(c, MoveKind.Withdraw)}; {Why(c, MoveKind.Charge)})");
    }

    private static void TestNoMoveActionLeft()
    {
        var c = Create("ML_NoActions");
        c.Actions.UseMoveAction();
        c.Actions.UseStandardAction();
        Assert(!Ok(c, MoveKind.Move) && !Ok(c, MoveKind.Withdraw), $"No move or withdraw with the actions spent ({Why(c, MoveKind.Move)})");
        Assert(Ok(c, MoveKind.FiveFootStep), $"A 5-foot step needs no action, only no other movement this round ({Why(c, MoveKind.FiveFootStep)})");
    }

    /// <summary>
    /// AiLegal.CanMoveAgainNow (AI-122; PHB p.135-136: a standard action given up for a second move action): only with the
    /// move action spent and the standard action left, and never on a turn limited to one action.
    /// </summary>
    private static void TestSecondMoveLegality()
    {
        var c = Create("ML_SecondMove");
        Assert(AiLegal.CanMoveNow(c) && !AiLegal.CanMoveAgainNow(c), "A fresh turn has its first move, not a second one");
        c.Actions.UseMoveAction();
        Assert(!AiLegal.CanMoveNow(c) && AiLegal.CanMoveAgainNow(c), "With the move action spent the standard action may become a second move (PHB p.135)");
        c.Actions.ConvertStandardToMove();
        Assert(!AiLegal.CanMoveAgainNow(c), "There is no third move");

        var acted = Create("ML_SecondMoveActed");
        acted.Actions.UseMoveAction();
        acted.Actions.UseStandardAction();
        Assert(!AiLegal.CanMoveAgainNow(acted), "No second move once the standard action is used");

        var single = Create("ML_SecondMoveSingle");
        single.Actions.SingleActionOnly = true;
        single.Actions.UseMoveAction();
        Assert(!AiLegal.CanMoveAgainNow(single), "No second move on a turn limited to one action");
    }

    private static void TestEntangledNoRunOrCharge()
    {
        var c = Create("ML_Entangled");
        c.ApplyCondition(CombatConditionType.Entangled, 3, "Test");
        Assert(c.Stats.IsEntangledState, "Fixture: the creature is entangled");
        Assert(!Ok(c, MoveKind.Run) && !Ok(c, MoveKind.Charge),
            $"An entangled creature can neither run nor charge (PHB p.309) ({Why(c, MoveKind.Run)}; {Why(c, MoveKind.Charge)})");
        Assert(Ok(c, MoveKind.Move), $"It may still move ({Why(c, MoveKind.Move)})");
    }

    private static void TestFatiguedNoRunOrCharge()
    {
        var c = Create("ML_Fatigued");
        c.ApplyCondition(CombatConditionType.Fatigued, 10, "Test");
        Assert(c.Stats.IsFatiguedOrExhausted, "Fixture: the creature is fatigued");
        Assert(!Ok(c, MoveKind.Run) && !Ok(c, MoveKind.Charge),
            $"A fatigued creature can neither run nor charge (PHB p.308) ({Why(c, MoveKind.Run)}; {Why(c, MoveKind.Charge)})");
        Assert(Ok(c, MoveKind.Move) && Ok(c, MoveKind.DoubleMove) && Ok(c, MoveKind.Withdraw),
            $"It may move, double move and withdraw ({Why(c, MoveKind.DoubleMove)})");

        var e = Create("ML_Exhausted");
        e.ApplyCondition(CombatConditionType.Exhausted, 10, "Test");
        Assert(!Ok(e, MoveKind.Run) && !Ok(e, MoveKind.Charge),
            $"An exhausted creature can neither run nor charge ({Why(e, MoveKind.Run)}; {Why(e, MoveKind.Charge)})");
    }

    private static void TestRunMultiplierHeavyArmorAndLoad()
    {
        var c = Create("ML_RunLight");
        Assert(MovementService.RunMultiplier(c) == 4, "Unarmored with a light load, a run is four times the speed (PHB p.144)");

        var loaded = Create("ML_RunHeavyLoad");
        loaded.Stats.CurrentEncumbrance = EncumbranceLevel.Heavy;
        int s = Speed(loaded);
        Assert(MovementService.RunMultiplier(loaded) == 3 && Ok(loaded, MoveKind.Run, 3 * s) && !Ok(loaded, MoveKind.Run, 3 * s + 1),
            $"With a heavy load a run is three times the speed (PHB p.162) ({Why(loaded, MoveKind.Run, 3 * s + 1)})");

        var armored = Create("ML_RunHeavyArmor");
        armored.Stats.EquippedArmorItem = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.ArmorPlate);
        Assert(armored.Stats.EquippedArmorItem != null && MovementService.RunMultiplier(armored) == 3,
            "In heavy armor (full plate) a run is three times the speed (PHB p.144)");
    }

    /// <summary>The Run feat's multiplier (PHB p.99, its Benefit line; combat basics step 13): five times unarmored with a
    /// light load, four times with a heavy load or in medium armor; the feat's runner keeps its Dexterity bonus.</summary>
    private static void TestRunFeatMultiplier()
    {
        var c = Create("ML_RunFeat");
        c.Stats.Feats.Add(RunRules.RunFeat);
        int s = Speed(c);
        Assert(MovementService.RunMultiplier(c) == 5 && Ok(c, MoveKind.Run, 5 * s) && !Ok(c, MoveKind.Run, 5 * s + 1) && RunRules.KeepsDexterityWhileRunning(c),
            $"With the Run feat, unarmored with a light load, a run is five times the speed and keeps the Dexterity bonus (PHB p.99) ({Why(c, MoveKind.Run, 5 * s + 1)})");

        var loaded = Create("ML_RunFeatHeavyLoad");
        loaded.Stats.Feats.Add(RunRules.RunFeat);
        loaded.Stats.CurrentEncumbrance = EncumbranceLevel.Heavy;
        Assert(MovementService.RunMultiplier(loaded) == 4, "With the Run feat and a heavy load a run is four times the speed (PHB p.99)");

        var medium = Create("ML_RunFeatMediumArmor");
        medium.Stats.Feats.Add(RunRules.RunFeat);
        medium.Stats.EquippedArmorItem = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.ArmorBreastplate);
        Assert(medium.Stats.EquippedArmorItem != null && MovementService.RunMultiplier(medium) == 4,
            "With the Run feat in medium armor (a breastplate) a run is four times the speed (PHB p.99)");

        var plain = Create("ML_RunNoFeat");
        Assert(!RunRules.KeepsDexterityWhileRunning(plain), "Without the Run feat a runner loses its Dexterity bonus (PHB p.144)");
    }

    /// <summary>No run while blinded (it cannot see where it is going) or resting after running to its limit; a move, a
    /// double move, a withdraw, a charge and a partial charge stay open while resting (each at normal speed per move: "no
    /// faster than a normal move action", PHB p.144; delegated RAW reading 2026-12-20); the flight cache's board key moves
    /// when the rest starts (FlightRules.BoardKey, combat basics step 13 review).</summary>
    private static void TestRunRefusalsBlindedAndResting()
    {
        var blind = Create("ML_RunBlind");
        blind.ApplyCondition(CombatConditionType.Blinded, 3, "MovementLegalityTests");
        Assert(!Ok(blind, MoveKind.Run) && Ok(blind, MoveKind.Move) && Why(blind, MoveKind.Run).Contains("blinded"),
            $"A blinded creature cannot run (PHB p.144) but may move ({Why(blind, MoveKind.Run)})");

        var tired = Create("ML_RunResting");
        GameManager gm = GameManager.Instance;
        int round = gm != null ? gm.CurrentRound : 0;
        int keyBefore = gm != null ? FlightBoardKey(gm, tired) : 0;
        tired.RunTracker.RestThroughRound = round + RunRules.RestRounds - 1;
        Assert(!Ok(tired, MoveKind.Run) && Ok(tired, MoveKind.Charge) && Ok(tired, MoveKind.Withdraw) && Ok(tired, MoveKind.Move) && Ok(tired, MoveKind.DoubleMove),
            $"Resting after running to its limit: no run; a move, double move, withdraw and charge (each at normal speed per move) allowed (PHB p.144) ({Why(tired, MoveKind.Run)}; {Why(tired, MoveKind.Charge)}; {Why(tired, MoveKind.Withdraw)})");
        if (gm != null)
            Assert(FlightBoardKey(gm, tired) != keyBefore,
                "The flight cache's board key moves when the rest refuses the run, so HasMoveFlight and EndTurnRefusal see it (combat basics step 13 review)");

        var slowedResting = Create("ML_RunRestingSlowed");
        slowedResting.ApplySlowEffect(3, null);
        slowedResting.RunTracker.RestThroughRound = round + RunRules.RestRounds - 1;
        int ss = Speed(slowedResting);
        Assert(Ok(slowedResting, MoveKind.Charge, ss) && !Ok(slowedResting, MoveKind.Run),
            $"A resting creature limited to a single action may still make a partial charge at its speed (PHB p.144, p.154) ({Why(slowedResting, MoveKind.Charge, ss)})");
        tired.ResetForNewCreature();
        Assert(tired.RunTracker.RestThroughRound == 0 && tired.RunTracker.RoundsInARow == 0, "ResetForNewCreature clears the running record (CRE-046)");
    }

    /// <summary>The Constitution limit (PHB p.144, MM p.312): free below the score; at the score a check whose DC climbs
    /// with each check; a failure refuses the run and starts the minute's rest; no check without a Constitution score;
    /// the count restarts after a turn with no run.</summary>
    private static void TestRunConstitutionLimit()
    {
        var c = Create("ML_RunCon");
        int con = c.Stats.EffectiveCONScore;
        c.RunTracker.RoundsInARow = con - 1;
        Assert(RunRules.TryKeepRunning(c, out string none) && none == null && c.RunTracker.ChecksMade == 0,
            $"Below rounds equal to its Constitution score ({con}) a runner runs on with no check (PHB p.144)");

        c.RunTracker.RoundsInARow = con;
        c.RunTracker.ChecksMade = 40; // DC 50: no d20 total reaches it
        bool kept = RunRules.TryKeepRunning(c, out string failLine);
        GameManager gm = GameManager.Instance;
        int round = gm != null ? gm.CurrentRound : 0;
        Assert(!kept && failLine != null && c.RunTracker.RoundsInARow == 0 && c.RunTracker.ChecksMade == 0 && !Ok(c, MoveKind.Run)
               && RunRules.IsResting(c, round + RunRules.RestRounds - 1) && !RunRules.IsResting(c, round + RunRules.RestRounds),
            $"A failed Constitution check in round N stops the run and rests it a minute: no run through round N + 9, a run again in round N + 10 (PHB p.144) ({failLine})");

        var tough = Create("ML_RunTough");
        tough.Stats.CON = 30; // +10: d20 + 10 always meets DC 10
        tough.RunTracker.RoundsInARow = tough.Stats.EffectiveCONScore;
        Assert(RunRules.TryKeepRunning(tough, out string passLine) && passLine != null && tough.RunTracker.ChecksMade == 1,
            $"At its limit a runner checks Constitution (DC 10, then +1 per check made) and runs on when it succeeds ({passLine})");

        var undead = Create("ML_RunNoCon");
        undead.Stats.CON = CharacterStats.NO_SCORE;
        undead.RunTracker.RoundsInARow = 500;
        undead.RunTracker.ChecksMade = 40;
        Assert(!undead.Stats.HasConstitution() && RunRules.TryKeepRunning(undead, out string noLine) && noLine == null,
            "A creature with no Constitution score never tires: no check however long it runs (MM p.312)");

        var rested = Create("ML_RunTurnStart");
        rested.RunTracker.RoundsInARow = 5;
        rested.RunTracker.ChecksMade = 2;
        rested.RunTracker.RanSinceTurnStart = true;
        RunRules.OnTurnStart(rested);
        bool keptAfterRun = rested.RunTracker.RoundsInARow == 5 && rested.RunTracker.ChecksMade == 2 && !rested.RunTracker.RanSinceTurnStart;
        RunRules.OnTurnStart(rested);
        Assert(keptAfterRun && rested.RunTracker.RoundsInARow == 0 && rested.RunTracker.ChecksMade == 0,
            "A turn start keeps the count after a turn with a run and restarts it after a turn without one");
    }

    /// <summary>FlightRules' private move-flight cache key (TST-006: reflected by name).</summary>
    private static int FlightBoardKey(GameManager gm, CharacterController actor)
    {
        var method = typeof(FlightRules).GetMethod("BoardKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (method == null)
            return int.MinValue;
        return (int)method.Invoke(null, new object[] { gm, actor, null, false });
    }

    /// <summary>The runner's Dexterity loss (PHB p.144): the Running condition, which denies the Dexterity bonus to AC,
    /// unless it has the Run feat (PHB p.99).</summary>
    private static void TestRunDexterityLoss()
    {
        var c = Create("ML_RunDex");
        RunRules.OnRunStarted(c, GameManager.Instance);
        Assert(c.HasCondition(CombatConditionType.Running) && c.Stats.DeniedDexToAcByCondition && c.RunTracker.RoundsInARow == 1 && c.RunTracker.RanSinceTurnStart,
            "A runner without the Run feat is Running: no Dexterity bonus to AC (PHB p.144)");

        var feat = Create("ML_RunDexFeat");
        feat.Stats.Feats.Add(RunRules.RunFeat);
        RunRules.OnRunStarted(feat, GameManager.Instance);
        Assert(!feat.HasCondition(CombatConditionType.Running) && !feat.Stats.DeniedDexToAcByCondition && feat.RunTracker.RoundsInARow == 1,
            "A runner with the Run feat keeps its Dexterity bonus (PHB p.99)");
    }

    /// <summary>
    /// The charge line (PHB p.154, CMB-132): SquareGridUtils.GetSquaresCoveredBySweptSpace (every line between the starting
    /// and ending spaces: their convex hull; an edge or corner touch is not a crossing) and GetStraightLinePath.
    /// </summary>
    private static void TestChargeLineGeometry()
    {
        var straight = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(0, 0), new Vector2Int(4, 0), 1));
        Assert(straight.Count == 5 && straight.Contains(new Vector2Int(2, 0)) && !straight.Contains(new Vector2Int(2, 1))
               && !straight.Contains(new Vector2Int(2, -1)),
            $"A straight charge along a row covers the 5 squares of its row only ({straight.Count})");

        var diagonal = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(0, 0), new Vector2Int(2, 2), 1));
        Assert(diagonal.Count == 7 && diagonal.Contains(new Vector2Int(1, 1))
               && diagonal.Contains(new Vector2Int(1, 0)) && diagonal.Contains(new Vector2Int(0, 1))
               && !diagonal.Contains(new Vector2Int(2, 0)) && !diagonal.Contains(new Vector2Int(0, 2)),
            $"A diagonal charge covers the squares orthogonally beside the diagonal, not the corners it only touches ({diagonal.Count})");

        var shallow = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(0, 0), new Vector2Int(3, 1), 1));
        Assert(shallow.Contains(new Vector2Int(1, 1)) && shallow.Contains(new Vector2Int(2, 0)) && shallow.Count == 8,
            $"A charge from (0,0) to (3,1) covers (1,1) and (2,0), which some line between the two spaces crosses ({shallow.Count})");

        var large = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(0, 0), new Vector2Int(3, 1), 2));
        Assert(large.Contains(new Vector2Int(1, 2)) && large.Contains(new Vector2Int(4, 2)) && !large.Contains(new Vector2Int(0, 3)),
            "A 2x2 charger's swept space from anchor (0,0) to (3,1) covers (1,2), beyond its footprint's own rows at the start");

        var largeStraight = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(0, 0), new Vector2Int(3, 0), 2));
        Assert(largeStraight.Count == 10 && largeStraight.Contains(new Vector2Int(4, 1)) && !largeStraight.Contains(new Vector2Int(1, 2)),
            $"A 2x2 charger moving along its rows covers those two rows only ({largeStraight.Count})");

        List<Vector2Int> path = SquareGridUtils.GetStraightLinePath(new Vector2Int(10, 10), new Vector2Int(13, 9));
        var swept = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(10, 10), new Vector2Int(13, 9), 1));
        Assert(path.Count == 3 && path[path.Count - 1] == new Vector2Int(13, 9) && path.TrueForAll(swept.Contains)
               && SquareGridUtils.CalculatePathCost(new Vector2Int(10, 10), path) == SquareGridUtils.GetDistance(new Vector2Int(10, 10), new Vector2Int(13, 9)),
            $"The straight steps end at the end space, stay in the swept space and cost the open-ground distance ({string.Join(" ", path)})");

        List<Vector2Int> back = SquareGridUtils.GetStraightLinePath(new Vector2Int(5, 5), new Vector2Int(1, 3));
        var backSwept = new HashSet<Vector2Int>(SquareGridUtils.GetSquaresCoveredBySweptSpace(new Vector2Int(5, 5), new Vector2Int(1, 3), 1));
        Assert(back.Count == 4 && back[3] == new Vector2Int(1, 3) && back.TrueForAll(backSwept.Contains),
            $"The steps toward lower coordinates also stay in the swept space ({string.Join(" ", back)})");
    }

    /// <summary>Helpless creatures do not stop a charge, every other one does, an ally too (PHB p.154; ChargeRules.LetsChargePass).</summary>
    private static void TestChargePassesOnlyHelplessCreatures()
    {
        CharacterController awake = Create("ChargeAwake");
        Assert(!ChargeRules.LetsChargePass(awake), "A creature that is not helpless stops a charge, even an ally (PHB p.154)");

        CharacterController paralyzed = Create("ChargeParalyzed");
        paralyzed.ApplyCondition(CombatConditionType.Paralyzed, 10, "test");
        Assert(ChargeRules.LetsChargePass(paralyzed), "A paralyzed (helpless) creature does not stop a charge (PHB p.154)");

        CharacterController asleep = Create("ChargeAsleep");
        asleep.ApplyCondition(CombatConditionType.Asleep, 10, "test");
        Assert(ChargeRules.LetsChargePass(asleep), "A sleeping (helpless) creature does not stop a charge");

        CharacterController dying = Create("ChargeDying");
        dying.Stats.CurrentHP = -3;
        Assert(ChargeRules.LetsChargePass(dying), $"A dying (unconscious, helpless) creature does not stop a charge (hp {dying.Stats.CurrentHP})");

        CharacterController prone = Create("ChargeProne");
        prone.ApplyCondition(CombatConditionType.Prone, 10, "test");
        Assert(!ChargeRules.LetsChargePass(prone), "A prone creature is not helpless and stops a charge");
    }

    /// <summary>
    /// The per-mover square question (MovementTerrain; owner interpretation 2026-10-29; PHB p.148, p.233, MM p.310-311):
    /// a difficult-terrain square slows a fighter and costs it 2 on a path, but not an incorporeal creature; Freedom of
    /// Movement does not lift difficult terrain that is not a Web's; the exemption predicates read the movement abilities.
    /// </summary>
    private static void TestMovementTerrainExemptions()
    {
        CharacterController fighter = Create("MT_Fighter");
        CharacterController ghost = Create("MT_Incorporeal");
        ghost.ConfigureIncorporeal(true);
        CharacterController free = Create("MT_Freedom");
        free.Stats.FreedomOfMovementActive = true;
        CharacterController traveler = Create("MT_Travel");
        traveler.Stats.TravelDomainFreedomRounds = 3;
        CharacterController flier = Create("MT_Flier");
        flier.Stats.BaseSpeed = 0;
        flier.Stats.FlySpeedFeet = 60;
        flier.Stats.FlyManeuverability = FlyManeuverability.Perfect;

        Assert(!MovementTerrain.IgnoresDifficultTerrain(fighter) && MovementTerrain.IgnoresDifficultTerrain(ghost)
               && MovementTerrain.IgnoresDifficultTerrain(flier) && !MovementTerrain.IgnoresDifficultTerrain(null),
            "The incorporeal creature and the flier ignore difficult terrain (PHB p.148; a flier flies low at elevation 0, DR7, batch 16 step 2)");
        Assert(!MovementTerrain.PassesSolidObjects(fighter) && MovementTerrain.PassesSolidObjects(ghost) && !MovementTerrain.PassesSolidObjects(flier),
            "Only the incorporeal creature passes solid objects (MM p.310-311); a flier does not");
        Assert(!MovementTerrain.IgnoresMagicalImpediment(fighter) && MovementTerrain.IgnoresMagicalImpediment(free)
               && MovementTerrain.IgnoresMagicalImpediment(traveler),
            "Freedom of Movement (the spell or ring flag, or the Travel domain power) ignores magical impediments (PHB p.233)");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "MovementTerrain: no GameManager grid to test the difficult-terrain set on");
            return;
        }

        var cell = new Vector2Int(1, 1);
        bool wasDifficult = gm.IsDifficultTerrain(cell);
        try
        {
            gm.SetAreaDifficultTerrain(new[] { cell }, true);
            Assert(MovementTerrain.IsDifficultTerrain(fighter, cell)
                   && MovementTerrain.Classify(fighter, cell, out string why) == SquareHindrance.Slows && why == "difficult terrain",
                "A difficult-terrain square slows a fighter and bars its charge line (PHB p.148, p.154)");
            Assert(!MovementTerrain.IsDifficultTerrain(ghost, cell) && MovementTerrain.Classify(ghost, cell, out _) == SquareHindrance.None,
                "The same square does not hamper an incorporeal creature (PHB p.148)");
            Assert(!MovementTerrain.IsDifficultTerrain(flier, cell) && MovementTerrain.Classify(flier, cell, out _) == SquareHindrance.None,
                "Nor a flier (PHB p.148, batch 16 step 2)");
            Assert(MovementTerrain.IsDifficultTerrain(free, cell),
                "Freedom of Movement does not lift difficult terrain that no Web makes (PHB p.233 names magic, not terrain)");

            var path = new List<Vector2Int> { new Vector2Int(1, 0), cell, new Vector2Int(1, 2) };
            int fighterCost = SquareGridUtils.CalculatePathCost(fighter, new Vector2Int(1, -1), path);
            int ghostCost = SquareGridUtils.CalculatePathCost(ghost, new Vector2Int(1, -1), path);
            int flierCost = SquareGridUtils.CalculatePathCost(flier, new Vector2Int(1, -1), path);
            int noMoverCost = SquareGridUtils.CalculatePathCost(new Vector2Int(1, -1), path);
            Assert(fighterCost == 4 && noMoverCost == 4 && ghostCost == 3 && flierCost == 3,
                $"A plain move's path cost reads the same question: 4 for the fighter and for no mover, 3 for the incorporeal one and the flier ({fighterCost}, {noMoverCost}, {ghostCost}, {flierCost})");
        }
        finally
        {
            if (!wasDifficult)
                gm.SetAreaDifficultTerrain(new[] { cell }, false);
        }

        Assert(MovementTerrain.Classify(fighter, new Vector2Int(-1, 5), out string edge) == SquareHindrance.Blocks
               && edge == "the edge of the battlefield",
            "A square off the grid blocks every mover");
    }

    // ── Fog (batch 17 step 4b, R6) ───────────────────────────────────────────────────────────────────────────────────

    private static int Cost(CharacterController c, params Vector2Int[] path)
        => SquareGridUtils.CalculatePathCost(c, new Vector2Int(1, 2), new List<Vector2Int>(path));

    /// <summary>The cost of 1, 2 and 3 squares east and of 1 and 2 diagonal ones from (1,2).</summary>
    private static string Costs(CharacterController c)
    {
        Vector2Int a = new Vector2Int(2, 2), b = new Vector2Int(3, 2), d = new Vector2Int(4, 2), x = new Vector2Int(2, 3), y = new Vector2Int(3, 4);
        return Cost(c, a) + " " + Cost(c, a, b) + " " + Cost(c, a, b, d) + " / " + Cost(c, x) + " " + Cost(c, x, y);
    }

    private static void ExpectCosts(string what, string got, string want) => Assert(got == want, $"{what}: {want} ({got})");

    private static void TestFogCosts()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Fog costs: no GameManager grid");
            return;
        }
        CharacterController fighter = Create("FC_Fighter");
        CharacterController blindFighter = Create("FC_BlindFight");
        blindFighter.Stats.Feats.Add("Blind-Fight");
        CharacterController ghost = Create("FC_Ghost");
        ghost.ConfigureIncorporeal(true);
        CharacterController free = Create("FC_Free");
        free.Stats.FreedomOfMovementActive = true;
        CharacterController blinded = Create("FC_Blinded");
        blinded.ApplyCondition(CombatConditionType.Blinded, 10, "Test");
        CharacterController slow = Create("FC_Slow");
        slow.Stats.BaseSpeed = 4;

        ExpectCosts("No fog: 1 a square, 1 and 2 a diagonal", Costs(fighter), "1 2 3 / 1 3");
        void Check(string where, string f, string bf, string g)
        {
            ExpectCosts(where + ", a fighter", Costs(fighter), f);
            ExpectCosts(where + ", with Blind-Fight (PHB p.89)", Costs(blindFighter), bf);
            ExpectCosts(where + ", an incorporeal creature (MM p.311)", Costs(ghost), g);
            ExpectCosts(where + ", with Freedom of Movement (DR29)", Costs(free), "1 2 3 / 1 3");
        }
        TestHelpers.InZone<FogCloudAreaEffect>(1, 8, 0, 6, () =>
        {
            Check("Fog Cloud doubles the cost (PHB p.163)", "2 4 6 / 3 6", "2 3 4 / 2 4", "1 2 3 / 1 3");
            ExpectCosts("A blinded creature pays with its speed, not twice", Costs(blinded), "1 2 3 / 1 3");
            Assert(MovementTerrain.Classify(fighter, new Vector2Int(4, 2), out string why) == SquareHindrance.Slows && why == "Fog Cloud"
                   && MovementTerrain.Classify(ghost, new Vector2Int(4, 2), out _) == SquareHindrance.None
                   && MovementTerrain.Classify(free, new Vector2Int(4, 2), out _) == SquareHindrance.None,
                $"Fog on a charge's line slows a fighter (CMB-411), not an incorporeal or a free creature ({why})");
            var cell = new Vector2Int(2, 2);
            bool was = gm.IsDifficultTerrain(cell);
            try
            {
                gm.SetAreaDifficultTerrain(new[] { cell }, true);
                Assert(Cost(fighter, cell) == 4 && Cost(ghost, cell) == 1,
                    $"Fog on difficult terrain: the two costs multiply, 4 a square (PHB p.163) ({Cost(fighter, cell)}, {Cost(ghost, cell)})");
            }
            finally
            {
                if (!was)
                    gm.SetAreaDifficultTerrain(new[] { cell }, false);
            }
        });
        CharacterController blindBlindFighter = Create("FC_BlindedBlindFight");
        blindBlindFighter.Stats.Feats.Add("Blind-Fight");
        blindBlindFighter.ApplyCondition(CombatConditionType.Blinded, 10, "Test");
        CharacterController flier = Create("FC_Flier");
        flier.Stats.Feats.Add("Blind-Fight");
        flier.Stats.FlySpeedFeet = 60;
        flier.Stats.FlyManeuverability = FlyManeuverability.Good;
        TestHelpers.InZone<SleetStormAreaEffect>(1, 8, 0, 6, () =>
        {
            Check("Sleet's half speed is the ice's, once (PHB p.280, DR33)", "2 4 6 / 3 6", "2 4 6 / 3 6", "1 2 3 / 1 3");
            ExpectCosts("Sleet, a blinded walker: the ice besides its own half speed (PHB p.304)", Costs(blinded), "2 4 6 / 3 6");
            ExpectCosts("Sleet, the same with Blind-Fight", Costs(blindBlindFighter), "2 4 6 / 3 6");
            Assert(AerialMovementRules.MovesByFlying(flier), "Fixture: the flier flies");
            ExpectCosts("Sleet, a flier with Blind-Fight: off the ice, only the sleet in its eyes (PHB p.89)", Costs(flier), "2 3 4 / 2 4");
            var cell = new Vector2Int(2, 2);
            bool was = gm.IsDifficultTerrain(cell);
            try
            {
                gm.SetAreaDifficultTerrain(new[] { cell }, true);
                Assert(Cost(fighter, cell) == 4 && Cost(blindFighter, cell) == 4,
                    $"Sleet over difficult terrain: 4 a square, with Blind-Fight too ({Cost(fighter, cell)}, {Cost(blindFighter, cell)})");
            }
            finally
            {
                if (!was)
                    gm.SetAreaDifficultTerrain(new[] { cell }, false);
            }
        });
        TestHelpers.InZone<SolidFogAreaEffect>(1, 8, 0, 6, () =>
        {
            Check("Solid Fog: a move of 30 ft. a square (PHB p.281)", "6 12 18 / 6 12", "6 12 18 / 6 12", "6 12 18 / 6 12");
            ExpectCosts("Solid Fog, speed 20 ft.: a move of 20 ft. a square", Costs(slow), "4 8 12 / 4 8");
            Assert(Speed(fighter) == 6, $"Solid Fog leaves the speed itself alone (SPL-208) ({Speed(fighter)})");
            Assert(Cost(blinded, new Vector2Int(2, 2)) == 3 && Speed(blinded) == 3,
                $"Solid Fog holds a blinded creature to 5 ft. a move of its halved speed ({Cost(blinded, new Vector2Int(2, 2))} of {Speed(blinded)})");
        });
        // The square entered sets the price, at the mover's own height.
        TestHelpers.InZone<FogCloudAreaEffect>(3, 8, 0, 6, () =>
        {
            ExpectCosts("Into the fog from outside", Costs(fighter), "1 3 5 / 1 4");
            fighter.SetElevation(20, "test");
            ExpectCosts("Above the fog's 20 ft.", Costs(fighter), "1 2 3 / 1 3");
            fighter.SetElevation(0, "test");
        });
    }

    /// <summary>Darkness is poor visibility on fog's terms, for whom it blinds (PHB p.163 Table 9-4, DMG p.302; batch 17 step 5, R4).</summary>
    private static void TestDarkCosts()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Dark costs: no GameManager grid");
            return;
        }
        CharacterController fighter = Create("DC_Fighter");
        CharacterController dwarf = Create("DC_Dwarf");
        dwarf.Stats.Race = RaceDatabase.GetRace("Dwarf");
        CharacterController elf = Create("DC_Elf");
        elf.Stats.Race = RaceDatabase.GetRace("Elf");
        CharacterController blindFighter = Create("DC_BlindFight");
        blindFighter.Stats.Feats.Add("Blind-Fight");
        CharacterController ghost = Create("DC_Ghost");
        ghost.ConfigureIncorporeal(true);
        CharacterController free = Create("DC_Free");
        free.Stats.FreedomOfMovementActive = true;
        CharacterController blinded = Create("DC_Blinded");
        blinded.ApplyCondition(CombatConditionType.Blinded, 10, "Test");
        CharacterController ogre = Create("DC_Ogre");
        ogre.Stats.CurrentSizeCategory = SizeCategory.Large;
        CharacterController flier = Create("DC_Flier");
        flier.Stats.FlySpeedFeet = 60;
        flier.Stats.FlyManeuverability = FlyManeuverability.Good;
        AerialMovementRules.ManeuverabilityRow good = AerialMovementRules.Table21(FlyManeuverability.Good);
        string Climb() => AerialMovementRules.VerticalCostSquares(flier, good, new Vector2Int(2, 2), 0, 10) + " " + AerialMovementRules.VerticalCostSquares(flier, good, new Vector2Int(2, 2), 10, 0);
        string climbLit = Climb();

        TestHelpers.InLight(LightLevel.Shadowy, () => ExpectCosts("Dim light slows nobody", Costs(fighter), "1 2 3 / 1 3"));
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            ExpectCosts("Darkness doubles the cost for a human (DMG p.302)", Costs(fighter), "2 4 6 / 3 6");
            ExpectCosts("Not for a dwarf's darkvision", Costs(dwarf), "1 2 3 / 1 3");
            ExpectCosts("An elf sees no more than a human where nothing shines", Costs(elf), "2 4 6 / 3 6");
            ExpectCosts("With Blind-Fight half the loss (PHB p.89)", Costs(blindFighter), "2 3 4 / 2 4");
            ExpectCosts("An incorporeal creature none (MM p.311)", Costs(ghost), "1 2 3 / 1 3");
            ExpectCosts("Freedom of Movement does not light the way", Costs(free), "2 4 6 / 3 6");
            ExpectCosts("A blinded creature pays with its speed, not twice", Costs(blinded), "1 2 3 / 1 3");
            Assert(climbLit == "4 1" && Climb() == "8 2", $"A flier pays double to climb and to dive in the dark ({climbLit} lit, {Climb()} dark)");
            Assert(MovementTerrain.Classify(fighter, new Vector2Int(4, 2), out string why) == SquareHindrance.Slows && why == "darkness"
                   && MovementTerrain.Classify(dwarf, new Vector2Int(4, 2), out _) == SquareHindrance.None, $"A dark square on a charge's line slows a human, not a dwarf ({why})");
            TestHelpers.InZone<FogCloudAreaEffect>(1, 8, 0, 6, () =>
            {
                ExpectCosts("Fog in the dark is one poor visibility", Costs(fighter), "2 4 6 / 3 6");
                ExpectCosts("With Freedom of Movement the dark's stays", Costs(free), "2 4 6 / 3 6");
            });
            TestHelpers.InZone<SolidFogAreaEffect>(1, 8, 0, 6, () => ExpectCosts("Solid Fog in the dark keeps its own price", Costs(fighter), "6 12 18 / 6 12"));
            TestHelpers.InZone<SleetStormAreaEffect>(1, 8, 0, 6, () =>
            {
                ExpectCosts("Sleet's ice in the dark: the two multiply", Costs(fighter), "4 8 12 / 6 12");
                ExpectCosts("For a dwarf the ice alone", Costs(dwarf), "2 4 6 / 3 6");
            });
            TestHelpers.InZone<DarknessAreaEffect>(1, 8, 0, 6, () => ExpectCosts("A Darkness spell sheds dim light: no slowing in it (PHB p.216, DR20)", Costs(fighter), "1 2 3 / 1 3"));
            var cell = new Vector2Int(2, 2);
            bool was = gm.IsDifficultTerrain(cell);
            try
            {
                gm.SetAreaDifficultTerrain(new[] { cell }, true);
                Assert(Cost(fighter, cell) == 4 && Cost(dwarf, cell) == 2, $"Dark difficult terrain: 4 a square (PHB p.163) ({Cost(fighter, cell)}, {Cost(dwarf, cell)})");
            }
            finally
            {
                if (!was)
                    gm.SetAreaDifficultTerrain(new[] { cell }, false);
            }
        });
        // Light to (3,2): 5 ft. bright, 10 ft. dim, from (1,2); an elf's twice as far.
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            ExpectCosts("Out of the light: the dark square alone costs double", Costs(fighter), "1 2 4 / 1 4");
            ExpectCosts("An elf's light reaches it", Costs(elf), "1 2 3 / 1 3");
            Assert(Cost(ogre, new Vector2Int(2, 2)) == 1 && Cost(ogre, new Vector2Int(2, 2), new Vector2Int(3, 2)) == 3,
                $"A Large creature pays when any of its squares is dark ({Cost(ogre, new Vector2Int(2, 2))}, {Cost(ogre, new Vector2Int(2, 2), new Vector2Int(3, 2))})");
        }, new LightSource("Test light", 5, 10).LyingAt(new Vector2Int(1, 2)));
        TestHelpers.InLight(LightLevel.Dark, () => ExpectCosts("A creature with a light of its own walks in it", Costs(fighter), "1 2 3 / 1 3"),
            new LightSource("Ember", 5, 5).BorneBy(fighter));
    }

    /// <summary>In the dark a human neither runs, withdraws, charges nor takes a 5-foot step (PHB p.143, p.144, p.304; DMG p.302); a dwarf does.</summary>
    private static void TestMovesInTheDark()
    {
        GameManager gm = GameManager.Instance;
        Vector2Int? spot = gm != null && gm.Grid != null ? FreePair(gm.Grid) : null;
        if (!spot.HasValue)
        {
            Assert(false, "Moves in the dark: no two free squares");
            return;
        }
        Vector2Int from = spot.Value, to = from + Vector2Int.right;
        CharacterController fighter = Create("MD_Fighter"), dwarf = Create("MD_Dwarf"), ghost = Create("MD_Ghost"), free = Create("MD_Free");
        dwarf.Stats.Race = RaceDatabase.GetRace("Dwarf");
        ghost.ConfigureIncorporeal(true);
        free.Stats.FreedomOfMovementActive = true;
        foreach (CharacterController c in new[] { fighter, dwarf, ghost, free })
            c.GridPosition = from;
        MovementService moves = gm.GetComponent<MovementService>();
        bool Step(CharacterController c) => Ok(c, MoveKind.FiveFootStep) && moves.CanTake5FootStep(c, to);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Assert(!Step(fighter) && !Step(free) && Step(dwarf) && Step(ghost), $"No 5-foot step in the dark (PHB p.144), Freedom of Movement or not; a dwarf and an incorporeal creature take one ({Why(fighter, MoveKind.FiveFootStep)})");
            foreach (MoveKind kind in new[] { MoveKind.Run, MoveKind.Withdraw })
                Assert(!Ok(fighter, kind) && !Ok(ghost, kind) && Ok(dwarf, kind), $"{kind}: not by a creature that the dark blinds ({Why(fighter, kind)})");
            Assert(Ok(fighter, MoveKind.Move) && Ok(fighter, MoveKind.DoubleMove), "It may still move");
            Assert(RunRules.IsSightObscuredAt(fighter, to, null, out string what) && what == "darkness" && !RunRules.IsSightObscuredAt(dwarf, to, null, out _), "A runner cannot see its way over a dark square");
        });
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Assert(Ok(fighter, MoveKind.FiveFootStep) && !Step(fighter) && Ok(fighter, MoveKind.Run) && Ok(fighter, MoveKind.Withdraw), "On a lit square it may start each; the 5-foot step into the dark is refused");
            Assert(!RunRules.IsSightObscuredAt(fighter, from, null, out _) && RunRules.IsSightObscuredAt(fighter, to, null, out _), "The run stops at the edge of the light");
        }, new LightSource("Ember", 0, 1).LyingAt(from));
        Assert(Step(fighter) && Ok(fighter, MoveKind.Run) && Ok(fighter, MoveKind.Withdraw), "In a bright room all of it is open again");
    }

    private static void TestFiveFootStepInFog()
    {
        GameManager gm = GameManager.Instance;
        Vector2Int? spot = gm != null && gm.Grid != null ? FreePair(gm.Grid) : null;
        if (!spot.HasValue)
        {
            Assert(false, "5-foot step in fog: no two free squares");
            return;
        }
        Vector2Int from = spot.Value, to = from + Vector2Int.right;
        CharacterController fighter = Create("FS_Fighter");
        CharacterController ghost = Create("FS_Ghost");
        ghost.ConfigureIncorporeal(true);
        CharacterController free = Create("FS_Free");
        free.Stats.FreedomOfMovementActive = true;
        foreach (CharacterController c in new[] { fighter, ghost, free })
            c.GridPosition = from;
        MovementService moves = gm.GetComponent<MovementService>();
        bool Step(CharacterController c) => Ok(c, MoveKind.FiveFootStep) && moves.CanTake5FootStep(c, to);

        Assert(Step(fighter) && Step(ghost) && Step(free), "Fixture: a step east is open to all three");
        TestHelpers.InZone<FogCloudAreaEffect>(from.x, from.x, from.y, from.y, () =>
            Assert(!Step(fighter) && Step(ghost) && Step(free),
                $"No 5-foot step out of fog (PHB p.144), but with Freedom of Movement or incorporeal ({Why(fighter, MoveKind.FiveFootStep)})"));
        TestHelpers.InZone<FogCloudAreaEffect>(to.x, to.x, to.y, to.y, () =>
            Assert(!Step(fighter) && Ok(fighter, MoveKind.FiveFootStep) && Step(ghost) && Step(free), "Nor into it; another square may do"));
        TestHelpers.InZone<SolidFogAreaEffect>(from.x, to.x, from.y, from.y, () =>
            Assert(!Step(fighter) && !Step(ghost) && Step(free), "None in Solid Fog, an incorporeal creature's either (PHB p.281); Freedom of Movement allows it"));
        fighter.ApplyCondition(CombatConditionType.Blinded, 5, "Test");
        ghost.ApplyCondition(CombatConditionType.Blinded, 5, "Test");
        Assert(Speed(ghost) == 6 && Speed(fighter) == 3, $"Blinded, an incorporeal creature keeps its full speed (MM p.311; CHR-249), a fighter half ({Speed(ghost)}, {Speed(fighter)})");
        Assert(!Step(fighter) && Step(ghost), $"A blinded creature takes no 5-foot step (PHB p.304), an incorporeal one does (MM p.311) ({Why(fighter, MoveKind.FiveFootStep)})");
    }

    /// <summary>The west one of two free squares side by side, clear of the walls' and zones' marks.</summary>
    private static Vector2Int? FreePair(SquareGrid grid)
    {
        for (int y = 1; y < grid.Height - 1; y++)
            for (int x = 1; x < grid.Width - 2; x++)
                if (grid.CanPlaceCreature(new Vector2Int(x, y), 1, null, bottomFeet: 0) && grid.CanPlaceCreature(new Vector2Int(x + 1, y), 1, null, bottomFeet: 0)
                    && !GameManager.Instance.IsDifficultTerrain(new Vector2Int(x, y)) && !GameManager.Instance.IsDifficultTerrain(new Vector2Int(x + 1, y)))
                    return new Vector2Int(x, y);
        return null;
    }

    private static void TestMinimumMove()
    {
        GameManager gm = GameManager.Instance;
        Vector2Int? spot = gm != null && gm.Grid != null ? FreePair(gm.Grid) : null;
        if (!spot.HasValue)
        {
            Assert(false, "Minimum move: no two free squares");
            return;
        }
        Vector2Int from = spot.Value, to = from + Vector2Int.right;
        CharacterController c = Create("MM_Slow");
        c.GridPosition = from;
        Assert(!Ok(c, MoveKind.MinimumMove) && !MinimumMoveRules.IsTooSlow(c),
            $"A speed of 30 ft. has no need of the 5-foot full-round move ({Why(c, MoveKind.MinimumMove)})");
        ActionDefinition entry = ActionCatalog.Get(ActionIds.MinimumMove);
        Assert(entry != null && !entry.IsAvailableTo(c), "Such a creature does not have the action");

        c.Stats.BaseSpeed = 1;
        TestHelpers.InZone<FogCloudAreaEffect>(from.x - 1, to.x, from.y - 1, from.y + 1, () =>
        {
            Assert(MinimumMoveRules.IsTooSlow(c) && Ok(c, MoveKind.MinimumMove) && entry.IsAvailableTo(c),
                $"With a speed of 5 ft. a fogged square (2) is too far for a move: 5 ft. as a full-round action (PHB p.163) ({Why(c, MoveKind.MinimumMove)})");
            AoOPathResult way = MinimumMoveRules.FindPath(c, to, out string no);
            Assert(no == null && way.Path != null && way.Path.Count == 1 && way.Path[0] == to, $"Its way is the one square ({no})");
            Assert(MinimumMoveRules.Refusal(c, from + new Vector2Int(3, 0)) != null, "Never farther than one square");
            Assert(MinimumMoveRules.BestSquare(c, s => s == to ? 1f : 0f, 0f) == to && MinimumMoveRules.BestSquare(c, s => 0f, 0f) == null,
                "The best square is the one the score puts above the floor");

            c.Actions.UseMoveAction();
            Assert(!Ok(c, MoveKind.MinimumMove), $"It takes a full-round action ({Why(c, MoveKind.MinimumMove)})");
            c.StartNewTurn();
            c.HasTakenFiveFootStep = true;
            Assert(!Ok(c, MoveKind.MinimumMove), "Not after a 5-foot step (PHB p.144)");
            c.HasTakenFiveFootStep = false;
            c.Stats.FreedomOfMovementActive = true;
            Assert(!MinimumMoveRules.IsTooSlow(c), "Freedom of Movement: the fog costs nothing extra, so an ordinary move does");
            c.Stats.FreedomOfMovementActive = false;
            c.ApplyCondition(CombatConditionType.Blinded, 5, "Test");
            Assert(Speed(c) == 0 && Ok(c, MoveKind.MinimumMove),
                $"Half of 5 ft. is no square at all: the full-round move is still there ({Speed(c)}; {Why(c, MoveKind.MinimumMove)})");
            c.RemoveCondition(CombatConditionType.Blinded);
            c.ApplyCondition(CombatConditionType.Paralyzed, 5, "Test");
            Assert(!Ok(c, MoveKind.MinimumMove), $"A paralyzed creature may not move at all (PHB p.163) ({Why(c, MoveKind.MinimumMove)})");
            Assert(!MinimumMoveRules.IsTooSlow(c) && !entry.IsAvailableTo(c), "Held, it is not too slow: it does not have the action");
            c.RemoveCondition(CombatConditionType.Paralyzed);
            c.ApplyCondition(CombatConditionType.Prone, 5, "Test");
            Assert(!MinimumMoveRules.IsTooSlow(c) && !entry.IsAvailableTo(c), "Nor does a prone one, which stands up or crawls");
            c.RemoveCondition(CombatConditionType.Prone);
            Assert(MinimumMoveRules.IsTooSlow(c) && entry.IsAvailableTo(c), "Free and on its feet it has it again");
        });
        c.Stats.BaseSpeed = 0;
        Assert(!Ok(c, MoveKind.MinimumMove), $"A creature with no speed of its own does not move ({Why(c, MoveKind.MinimumMove)})");
    }

    // ── The one move executor (batch 13 steps 9-10) ──────────────────────────────────────────────────────────────────

    /// <summary>The builders' bits: the PC's request has no quirk, the AI's only the segment walker (batch 13 step 10
    /// deleted the spend bits, D3), and the modifiers set only theirs.</summary>
    private static void TestMoveRequestBuilders()
    {
        var path = new List<Vector2Int> { new Vector2Int(1, 0), new Vector2Int(2, 0) };
        MoveRequest ui = MoveRequest.ForUi(null, path, null, false, 0.08f);
        Assert(ui.Quirks == MoveQuirk.None && ui.AllowConvertStandard && ui.Spend == MoveSpend.MoveAction && ui.Kind == MoveKind.Move
               && ui.Destination == new Vector2Int(2, 0) && ui.Path == path && !string.IsNullOrEmpty(ui.CombatEndContext),
            $"ForUi: no quirk bit, the standard action converts, the move action is spent before the walk ({ui.Quirks})");
        MoveRequest uiWithdraw = MoveRequest.ForUi(null, path, null, true, 0.08f);
        Assert(uiWithdraw.IsWithdraw && uiWithdraw.Spend == MoveSpend.ExecutorOwned && uiWithdraw.Quirks == MoveQuirk.None && uiWithdraw.Label == "AoO",
            "ForUi withdraw: the withdraw pays its own action, no quirk bit, the PC's AoO label");

        MoveRequest ai = MoveRequest.ForAI(null, new Vector2Int(5, 5), 0.08f, MoveSpend.MoveAction);
        Assert(ai.Quirks == MoveQuirk.AiSegmentLoop && ai.Spend == MoveSpend.MoveAction,
            $"ForAI: only the segment walker bit, the move action spent by the executor before the first step (D3) ({ai.Quirks})");
        Assert(!ai.AllowConvertStandard && ai.Path == null && ai.Destination == new Vector2Int(5, 5) && ai.Label == "AoO"
               && ai.CombatEndContext == null && ai.StartLogLine == null,
            "ForAI: no conversion, the executor finds the path, no combat-end check of its own, no start line");
        MoveRequest aiWithdraw = MoveRequest.ForAIWithdraw(null, new Vector2Int(5, 5), 0.08f);
        Assert(aiWithdraw.IsWithdraw && aiWithdraw.Spend == MoveSpend.ExecutorOwned && aiWithdraw.Label == "AoO (Withdraw)" && aiWithdraw.Has(MoveQuirk.AiSegmentLoop),
            "ForAIWithdraw: its own action, the segment walker, the withdraw AoO label");

        MoveRequest charmed = MoveRequest.ForAI(null, Vector2Int.zero, 0.08f, MoveSpend.MoveAction).ConvertingStandard();
        Assert(charmed.AllowConvertStandard && charmed.Quirks == MoveQuirk.AiSegmentLoop,
            $"ConvertingStandard: the compulsion moves convert the standard action and keep only the walker bit ({charmed.Quirks})");
        MoveRequest logged = MoveRequest.ForAI(null, Vector2Int.zero, 0.08f, MoveSpend.MoveAction).LoggingOnStart("X moves to touch Y.");
        Assert(logged.StartLogLine == "X moves to touch Y." && logged.Quirks == MoveQuirk.AiSegmentLoop,
            "LoggingOnStart sets only the line shown once the move starts");
    }

    /// <summary>
    /// Tumble (combat basics step 14, CMB-027; PHB p.84; TumbleRules, AiTumbleChoice): trained only and not when armor or
    /// load slows the creature; only an ordinary move tumbles; half speed halves the budget (rounded down); DC 15 past and
    /// 25 through, +2 for each enemy after the first, plus the surface; accelerated -10; the chance of a skill check
    /// (no natural 1 or 20); the requests (ForUi none, ForAI the AI's choice, WithTumble); the AI tumbles only when every
    /// check is at least even, at half speed when the route fits, and never against no provoker; the per-move record is
    /// cleared on slot reuse (CRE-046).
    /// </summary>
    private static void TestTumbleRules()
    {
        var untrained = Create("ML_TumbleUntrained");
        Assert(!TumbleRules.CanTumble(untrained) && TumbleRules.Refusal(untrained).Contains("trained"),
            $"Tumble is trained only (PHB p.84) ({TumbleRules.Refusal(untrained)})");

        var acrobat = Create("ML_Tumbler");
        acrobat.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = 4 };
        Assert(TumbleRules.CanTumble(acrobat) && TumbleRules.Ranks(acrobat.Stats) == 4, $"4 ranks: may tumble ({TumbleRules.Refusal(acrobat)})");
        Assert(TumbleRules.MoveRefusal(acrobat, MoveKind.Move) == null
               && TumbleRules.MoveRefusal(acrobat, MoveKind.Withdraw) != null && TumbleRules.MoveRefusal(acrobat, MoveKind.Run) != null
               && TumbleRules.MoveRefusal(acrobat, MoveKind.Charge) != null,
            "Tumbling is part of a move action (PHB p.84): an ordinary move tumbles, a withdraw, run or charge does not (delegated RAW reading 2026-12-20)");

        Assert(TumbleRules.BudgetSquares(6, TumbleMode.HalfSpeed) == 3 && TumbleRules.BudgetSquares(4, TumbleMode.HalfSpeed) == 2
               && TumbleRules.BudgetSquares(5, TumbleMode.HalfSpeed) == 2 && TumbleRules.BudgetSquares(6, TumbleMode.Accelerated) == 6
               && TumbleRules.BudgetSquares(6, TumbleMode.None) == 6,
            "PHB p.84: half speed halves the move (30 ft. -> 15 ft., 25 ft. -> 10 ft. in whole squares); accelerated keeps it");
        Assert(TumbleRules.CheckDC(false, 0, 0) == 15 && TumbleRules.CheckDC(false, 1, 0) == 17 && TumbleRules.CheckDC(false, 2, 0) == 19
               && TumbleRules.CheckDC(true, 0, 0) == 25 && TumbleRules.CheckDC(true, 1, 0) == 27 && TumbleRules.CheckDC(false, 0, 5) == 20
               && TumbleRules.CheckDC(true, 0, 2) == 27,
            "PHB p.84: DC 15 past, 25 through, +2 for each enemy after the first, + the surface (+2 or +5)");
        int mod = TumbleRules.CheckModifier(acrobat.Stats, TumbleMode.HalfSpeed);
        Assert(TumbleRules.CheckModifier(acrobat.Stats, TumbleMode.Accelerated) == mod - 10 && mod == acrobat.Stats.GetSkillBonus("Tumble"),
            $"PHB p.84: the skill's modifier (armor check penalty included), -10 accelerated ({mod})");
        Assert(Mathf.Approximately(TumbleRules.SuccessChance(5, 15), 0.55f) && Mathf.Approximately(TumbleRules.SuccessChance(0, 25), 0f)
               && Mathf.Approximately(TumbleRules.SuccessChance(20, 15), 1f) && Mathf.Approximately(TumbleRules.SuccessChance(4, 15), 0.5f),
            "A skill check has no automatic success or failure (PHB p.64): d20 + 5 vs 15 is 55%, + 4 is 50%");

        var path = new List<Vector2Int> { new Vector2Int(41, 40), new Vector2Int(42, 40) };
        MoveRequest ui = MoveRequest.ForUi(null, path, null, false, 0.08f);
        MoveRequest ai = MoveRequest.ForAI(null, new Vector2Int(5, 5), 0.08f, MoveSpend.MoveAction);
        Assert(ui.Tumble == TumbleMode.None && ai.Tumble == TumbleMode.AiDecides && !ai.TumblesExplicitly
               && ui.WithTumble(TumbleMode.Accelerated).Tumble == TumbleMode.Accelerated && ui.TumblesExplicitly,
            "ForUi tumbles only by the PC's toggle (WithTumble); ForAI leaves the choice to the AI (D3)");

        // An armed enemy (an unarmed fighter without Improved Unarmed Strike threatens nothing, PHB p.139).
        var threat = Tests.Utilities.TestHelpers.CreateCharacter(name: "ML_TumbleThreat", characterClass: "Fighter", level: 3, str: 14, dex: 14, bab: 3);
        _created.Add(threat);
        InventoryComponent threatInv = threat.GetComponent<InventoryComponent>();
        if (threatInv != null && threatInv.CharacterInventory != null)
        {
            threatInv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponShortsword), EquipSlot.RightHand);
            threatInv.CharacterInventory.RecalculateStats();
        }
        threat.SetTeam(CharacterTeam.Enemy);
        threat.StartNewTurn();
        var provoked = new List<AoOThreatInfo> { new AoOThreatInfo(threat, acrobat.GridPosition, 0) };
        Assert(AiTumbleChoice.Choose(acrobat, path, null, new List<AoOThreatInfo>(), 6, 2) == TumbleMode.None,
            "D3: no provoker on the route, no tumble");
        Assert(AiTumbleChoice.Choose(untrained, path, null, provoked, 6, 2) == TumbleMode.None, "D3: an untrained creature never tumbles");
        bool canAoO = ThreatSystem.CanMakeAoOAgainstAt(threat, acrobat, acrobat.GridPosition, 0);
        if (canAoO)
        {
            acrobat.Stats.Skills["Tumble"].Ranks = 40;
            Assert(AiTumbleChoice.Choose(acrobat, path, null, provoked, 6, 2) == TumbleMode.HalfSpeed,
                "D3: a sure check and a route within half its speed: it tumbles at half speed");
            Assert(AiTumbleChoice.Choose(acrobat, path, null, provoked, 6, 5) == TumbleMode.Accelerated,
                "D3: a sure check at -10 and a route beyond half its speed: it tumbles at full speed");
            acrobat.Stats.Skills["Tumble"].Ranks = 1;
            int low = TumbleRules.CheckModifier(acrobat.Stats, TumbleMode.HalfSpeed);
            TumbleMode lowChoice = AiTumbleChoice.Choose(acrobat, path, null, provoked, 6, 2);
            Assert(low >= 4 ? lowChoice == TumbleMode.HalfSpeed : lowChoice == TumbleMode.None,
                $"D3: below an even chance (d20 + {low} vs DC 15) it does not tumble ({lowChoice})");
        }
        else
            Assert(false, "Fixture: the off-map enemy fighter could make an attack of opportunity (ThreatSystem.CanMakeAoOAgainstAt)");

        // The +2 per additional enemy counts each enemy once, in the order first checked (PHB p.84; step 14 review): an enemy
        // passed (DC 15) and then tumbled through is still the first enemy (DC 25), a new one after it the second (DC 27).
        var record = new TumbleMove(TumbleMode.HalfSpeed);
        Assert(record.EnemiesBefore(threat) == 0, "No enemy counted yet: the first is DC 15 past");
        record.Count(threat);
        record.Count(threat);
        Assert(record.Counted.Count == 1 && TumbleRules.CheckDC(true, record.EnemiesBefore(threat), 0) == 25
               && TumbleRules.CheckDC(true, record.EnemiesBefore(untrained), 0) == 27 && TumbleRules.CheckDC(false, record.EnemiesBefore(untrained), 0) == 17,
            "PHB p.84: past A then through A is DC 25 (A is not its own additional enemy); a new enemy B after it is DC 27 through, 17 past");

        // A creature that fills its space cannot be tumbled past (PHB p.148, the gelatinous cube).
        NPCDefinition cube = NPCDatabase.Get("gelatinous_cube");
        Assert(cube != null && cube.CreatureTags != null && cube.CreatureTags.Contains(CharacterStats.FillsSpaceTag),
            "PHB p.148: the gelatinous cube fills its squares (FillsSpace tag)");
        Assert(!TumbleRules.CannotBeTumbledThrough(threat), "An ordinary enemy may be tumbled through");
        threat.Stats.CreatureTags.Add(CharacterStats.FillsSpaceTag);
        Assert(TumbleRules.CannotBeTumbledThrough(threat), "PHB p.148: a creature that fills its space cannot be tumbled past");
        threat.Stats.CreatureTags.Remove(CharacterStats.FillsSpaceTag);

        acrobat.ActiveTumble = new TumbleMove(TumbleMode.HalfSpeed);
        acrobat.ResetForNewCreature();
        Assert(acrobat.ActiveTumble == null, "ResetForNewCreature clears the tumbling move (CRE-046)");
    }

    /// <summary>A probe step hook (batch 13 step 10): for its one mover it records whether the move action was already
    /// spent when the first step was asked, and refuses the step, so the per-step walk ends before any coroutine.</summary>
    private sealed class SpendOrderProbe : IMovementStepHook
    {
        public CharacterController Mover;
        public bool Asked;
        public bool SpentWhenAsked;

        public void BeforeStep(CharacterController actor, Vector2Int from, Vector2Int to, MoveKind kind, ref bool stop)
        {
            if (actor == null || actor != Mover)
                return;
            if (!Asked)
                SpentWhenAsked = actor.Actions != null && actor.Actions.MoveActionUsed;
            Asked = true;
            stop = true;
        }

        public void OnStep(CharacterController actor, Vector2Int from, Vector2Int to, MoveKind kind, ref bool stop) { }
    }

    /// <summary>
    /// A route that cannot reach its destination is cut back to a square where the mover's whole space may stop, not to the
    /// ally's space it was passing (PHB p.148; GRID-029): a Large creature at (1,3) heads for (6,3), which an enemy holds,
    /// past a Large ally. Before the fix the path ended at (5,3), on the ally at (4,3).
    /// </summary>
    private static void TestCutShortPathEndsInLegalSpace()
    {
        SquareGrid previousGrid = SquareGrid.Instance;
        var gridGo = new GameObject("ML_CutShort_Grid");
        try
        {
            SquareGrid grid = gridGo.AddComponent<SquareGrid>();
            grid.Width = 12;
            grid.Height = 8;
            grid.GenerateGrid();
            var mover = Create("ML_CutShortMover");
            var ally = Create("ML_CutShortAlly");
            var enemy = Create("ML_CutShortEnemy");
            enemy.SetTeam(CharacterTeam.Enemy);
            mover.Stats.CurrentSizeCategory = SizeCategory.Large;
            ally.Stats.CurrentSizeCategory = SizeCategory.Large;
            var start = new Vector2Int(1, 3);
            grid.SetCreatureOccupancy(mover, start, 2);
            grid.SetCreatureOccupancy(ally, new Vector2Int(4, 3), 2);
            grid.SetCreatureOccupancy(enemy, new Vector2Int(7, 3), 1);

            List<Vector2Int> path = grid.FindPathAoOAware(start, new Vector2Int(6, 3), null, 8, 2, mover).Path;
            Assert(path != null && path.Count == 1 && path[0] == new Vector2Int(2, 3),
                $"A path cut short of a held square ends where a Large mover fits, (2,3), not on the Large ally (PHB p.148; GRID-029) ({Show(path)})");

            // The ally next to the mover, the enemy right behind it: no square of the line takes the mover, so it does not move.
            grid.ClearCreatureOccupancy(ally);
            grid.SetCreatureOccupancy(ally, new Vector2Int(3, 3), 2);
            grid.ClearCreatureOccupancy(enemy);
            grid.SetCreatureOccupancy(enemy, new Vector2Int(6, 3), 1);
            path = grid.FindPathAoOAware(start, new Vector2Int(5, 3), null, 8, 2, mover).Path;
            Assert(path == null || path.Count == 0, $"With the ally in every square of the line there is no path at all (GRID-029) ({Show(path)})");

            // The whole way is still open through the ally when the end is free (PHB p.147, Friend).
            grid.ClearCreatureOccupancy(enemy);
            path = grid.FindPathAoOAware(start, new Vector2Int(6, 3), null, 5, 2, mover).Path;
            Assert(path != null && path.Count == 5 && path[path.Count - 1] == new Vector2Int(6, 3),
                $"A Large mover still walks through the Large ally to a free space beyond (PHB p.147) ({Show(path)})");
        }
        finally
        {
            Object.DestroyImmediate(gridGo);
            // SquareGrid.Awake replaced the static Instance; put the previous grid back (GRID-010).
            typeof(SquareGrid).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, previousGrid);
        }

        string Show(List<Vector2Int> p) => p == null ? "null" : string.Join(" ", p);
    }

    /// <summary>
    /// GameManager.ExecuteMoveAction runs to its end without a walk here (no coroutine may start; RunToEnd stops and fails
    /// one that does). D3 (batch 13 step 10, delegated RAW reading of PHB p.138): an AI move with no path (its own square,
    /// a destination it cannot reach) is refused with <see cref="MoveAttempt.NoPath"/> and spends nothing; the move action
    /// is spent before the first step (a probe step hook sees it spent) and stays spent when the walk stops at that step; a
    /// prone PC's move or withdraw is refused by the shared legality with nothing spent. Each case first checks its
    /// precondition and is skipped without it, so a later rule change cannot start a real walk for a fixture the suite
    /// destroys.
    /// </summary>
    private static void TestExecuteMoveActionSpends()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.Log("  [SKIP] TestExecuteMoveActionSpends (needs a scene GameManager)");
            return;
        }

        // A pathless AI move: its own square.
        var nowhere = Create("ML_MoveNowhere");
        MoveRequest req = MoveRequest.ForAI(nowhere, nowhere.GridPosition, 0.01f, MoveSpend.MoveAction);
        bool waited = RunToEnd(gm.ExecuteMoveAction(req));
        Assert(!waited && req.Attempt != null && !req.Attempt.Started && req.Attempt.Refused && req.Attempt.NoPath
               && !nowhere.Actions.MoveActionUsed && !nowhere.Actions.StandardConvertedToMove,
            $"A pathless AI move (its own square) is refused and spends nothing (D3, AI-076) ({req.Attempt?.Reason})");

        // A pathless AI move: a destination no path reaches (off the grid).
        if (gm.Grid != null)
        {
            var unreachable = Create("ML_MoveUnreachable");
            Vector2Int offGrid = new Vector2Int(-500, -500);
            MoveRequest far = MoveRequest.ForAI(unreachable, offGrid, 0.01f, MoveSpend.MoveAction).ConvertingStandard();
            waited = RunToEnd(gm.ExecuteMoveAction(far));
            Assert(!waited && far.Attempt.Refused && far.Attempt.NoPath && !far.Attempt.Started
                   && !unreachable.Actions.MoveActionUsed && !unreachable.Actions.StandardConvertedToMove,
                $"An AI move no path reaches is refused and spends nothing, the standard action not converted either (D3) ({far.Attempt.Reason}, {Why(unreachable, MoveKind.Move)})");
        }
        else
        {
            Debug.Log("  [SKIP] An unreachable AI move (needs the scene grid)");
        }

        var callerPays = Create("ML_MoveNowhereCallerPays");
        var given = new MoveAttempt();
        MoveRequest callerReq = MoveRequest.ForAI(callerPays, callerPays.GridPosition, 0.01f, MoveSpend.None, given);
        RunToEnd(gm.ExecuteMoveAction(callerReq));
        Assert(!callerPays.Actions.MoveActionUsed, "MoveSpend.None spends nothing (the caller pays)");
        Assert(ReferenceEquals(callerReq.Attempt, given), "The request's attempt is the one record the executor fills");

        // The spend precedes the first step, and a walk stopped at that step stays spent (D3). An AI-built request on the
        // per-step walk (its walker bit cleared: the spend does not depend on the walker), the probe refusing the step.
        var payer = Create("ML_MovePaysFirst");
        if (!Ok(payer, MoveKind.Move))
        {
            Debug.Log($"  [SKIP] The spend-before-the-first-step case (the fixture may not move: {Why(payer, MoveKind.Move)})");
        }
        else
        {
            var probe = new SpendOrderProbe { Mover = payer };
            MovementService.RegisterStepHook(probe);
            try
            {
                Vector2Int start = payer.GridPosition;
                MoveRequest first = MoveRequest.ForAI(payer, start + Vector2Int.right, 0.01f, MoveSpend.MoveAction);
                first.Path = new List<Vector2Int> { start + Vector2Int.right };
                first.Quirks = MoveQuirk.None;
                waited = RunToEnd(gm.ExecuteMoveAction(first));
                Assert(probe.Asked && probe.SpentWhenAsked,
                    $"The AI move action is spent before the first step (D3): the step hook saw it spent (asked {probe.Asked}, spent {probe.SpentWhenAsked})");
                Assert(first.Attempt.Started && !first.Attempt.Refused && payer.Actions.MoveActionUsed && payer.GridPosition == start,
                    "A move stopped at its first step (a step hook) stays spent, and the mover stays in its square");
            }
            finally
            {
                MovementService.UnregisterStepHook(probe);
            }
        }

        var pronePc = Create("ML_PronePcMove");
        pronePc.ApplyCondition(CombatConditionType.Prone, -1, "Test");
        if (MovementService.CanStartMovement(pronePc, MoveKind.Move).Ok)
        {
            Debug.Log("  [SKIP] A prone PC's move (the shared legality allows it now: a real walk would start)");
        }
        else
        {
            var path = new List<Vector2Int> { pronePc.GridPosition + Vector2Int.right };
            MoveRequest prone = MoveRequest.ForUi(pronePc, path, null, false, 0.01f);
            waited = RunToEnd(gm.ExecuteMoveAction(prone));
            Assert(!waited && prone.Attempt.Refused && !prone.Attempt.NoPath && !prone.Attempt.Started && !pronePc.Actions.MoveActionUsed && !pronePc.Actions.StandardConvertedToMove,
                $"A prone PC's move is refused by the shared legality with nothing spent ({prone.Attempt.Reason})");
        }

        var proneWithdraw = Create("ML_PronePcWithdraw");
        proneWithdraw.ApplyCondition(CombatConditionType.Prone, -1, "Test");
        if (MovementService.CanStartMovement(proneWithdraw, MovementService.WithdrawKindFor(proneWithdraw)).Ok)
        {
            Debug.Log("  [SKIP] A prone PC's withdraw (the shared legality allows it now: a real walk would start)");
        }
        else
        {
            MoveRequest proneW = MoveRequest.ForUi(proneWithdraw, new List<Vector2Int> { proneWithdraw.GridPosition + Vector2Int.right }, null, true, 0.01f);
            RunToEnd(gm.ExecuteMoveAction(proneW));
            Assert(proneW.Attempt.Refused && !proneWithdraw.Actions.FullRoundActionUsed && !proneWithdraw.IsWithdrawing,
                $"A prone PC's withdraw is refused with nothing spent ({proneW.Attempt.Reason})");
        }
    }

    /// <summary>Runs <paramref name="routine"/> to its end, inlining nested enumerators; true when it yielded anything. A
    /// coroutine or a wait (a walk started on the real GameManager) is stopped and fails the suite: these cases must
    /// return before the walk.</summary>
    private static bool RunToEnd(System.Collections.IEnumerator routine)
    {
        bool yielded = false;
        var stack = new Stack<System.Collections.IEnumerator>();
        stack.Push(routine);
        for (int i = 0; i < 1000 && stack.Count > 0; i++)
        {
            System.Collections.IEnumerator top = stack.Peek();
            if (!top.MoveNext())
            {
                stack.Pop();
                continue;
            }
            yielded = true;
            if (top.Current is System.Collections.IEnumerator nested)
            {
                stack.Push(nested);
                continue;
            }
            if (top.Current is Coroutine started && GameManager.Instance != null)
                GameManager.Instance.StopCoroutine(started);
            Assert(false, $"ExecuteMoveAction started a walk in a static test ({(top.Current != null ? top.Current.GetType().Name : "null")})");
            return true;
        }
        return yielded;
    }

    /// <summary>
    /// The AI's move sites (batch 13 step 9's 24 move calls; batch 13 step 10, AI-076: every move pays before its first
    /// step, D3) are classified as their source reads: every move call builds a MoveRequest (no caller-pays form is left),
    /// each file has its expected number of executor-paid (MoveSpend.MoveAction) and caller-paid (MoveSpend.None) moves,
    /// inside the methods that make a move call no routine spends a move action of its own (the held charge's touch move
    /// and the harness's typed Move step pass MoveSpend.MoveAction since step 10), and no after-walk spend modifier is
    /// left. A move action spent for something other than movement, outside those methods, is not counted. The frightened
    /// run is the catalog's run since combat basics step 13 (GameManager.ExecuteRunMovementForAI, its own full-round action
    /// in the executor), so no caller-paid move is left; AiOutOfReach's catalog pick runs the entry's own request.
    /// </summary>
    private static void TestMoveSiteClassification()
    {
        const string owner = " (pinned by batch 13 step 10, AI-076, D3)";
        // file, executor-paid moves, caller-paid moves, the move routines' own move spends left
        var expected = new (string File, int Paid, int CallerPays, int OwnSpends)[]
        {
            // 13 since batch 16 step 8: TryHeightOnlyMove, a flier's climb or dive in place after its standard action
            // through the catalog's move entry, paid before its first step (D3). 14 since AI-122: RunSecondMove, the one
            // AI routine move that converts the standard action (PHB p.135-136).
            ("Services/AIService.cs", 14, 0, 0),
            ("_Core/GameManager.NPCTurns.cs", 3, 0, 0),
            ("Combat/Behaviors/CharmedBehaviorController.cs", 1, 0, 0),
            ("Combat/Behaviors/ConfusedBehaviorController.cs", 1, 0, 0),
            ("Combat/Behaviors/FrightenedBehaviorController.cs", 1, 0, 0),
            ("Combat/Behaviors/SuggestedBehaviorController.cs", 1, 0, 0),
        };
        string root = Path.Combine(Application.dataPath, "Scripts");
        foreach (var e in expected)
        {
            string src = ReadCode(root, e.File);
            if (src == null)
                continue;
            int calls = Regex.Matches(src, @"MoveCharacterAlongComputedPathForAI\(").Count;
            int requestCalls = Regex.Matches(src, @"MoveCharacterAlongComputedPathForAI\(\s*(MoveRequest\.ForAI|CharmedMove|ConfusedMove)\(").Count;
            int paid = Regex.Matches(src, @"MoveSpend\.MoveAction\b").Count;
            int callerPays = Regex.Matches(src, @"MoveSpend\.None\b").Count;
            var ownIn = new List<string>();
            int own = 0;
            foreach (var m in MethodsContaining(src, @"MoveCharacterAlongComputedPathForAI\("))
            {
                int n = Regex.Matches(m.Body, @"\.UseMoveAction\(\)").Count + Regex.Matches(m.Body, @"\bConsumeMoveAction\(").Count
                        + Regex.Matches(m.Body, @"\.ConvertStandardToMove\(\)").Count;
                own += n;
                if (n > 0)
                    ownIn.Add(m.Name);
            }
            Assert(calls > 0 && calls == requestCalls, $"{e.File}: every AI move call builds a MoveRequest ({requestCalls} of {calls}){owner}");
            Assert(paid == e.Paid && callerPays == e.CallerPays && own == e.OwnSpends,
                $"{e.File}: {e.Paid} executor-paid, {e.CallerPays} caller-paid moves, {e.OwnSpends} own move spends in the move routines (found {paid}, {callerPays}, {own}: {string.Join(", ", ownIn)}){owner}");
            Assert(!Regex.IsMatch(src, @"\.Spending(EvenIfDropped|AfterCombatEnd|OnlyIfStarted)\(") && !src.Contains("ShouldSpendAfterWalk"),
                $"{e.File}: no after-walk spend modifier is left{owner}");
        }

        // The harness's typed Move step pays through the executor too (no caller-pays overload is left).
        string steps = ReadCode(root, "Tests/Scenarios/ScenarioSteps.cs");
        string gmCore = ReadCode(root, "_Core/GameManager.cs");
        if (steps != null)
        {
            // The step's runner case is the "case StepKind.Move:" that builds the attempt (the first one is the step's ToString).
            string moveCase = string.Empty;
            for (int from = steps.IndexOf("case StepKind.Move:", System.StringComparison.Ordinal); from >= 0 && moveCase.Length == 0;
                 from = steps.IndexOf("case StepKind.Move:", from + 1, System.StringComparison.Ordinal))
            {
                int to = steps.IndexOf("case StepKind.Withdraw:", from, System.StringComparison.Ordinal);
                string body = to > from ? steps.Substring(from, to - from) : string.Empty;
                if (body.Contains("MoveCharacterAlongComputedPathForAI("))
                    moveCase = body;
            }
            Assert(moveCase.Contains("MoveSpend.MoveAction") && !moveCase.Contains("UseMoveAction") && !moveCase.Contains("ConvertStandardToMove()"),
                "The harness's typed Move step passes MoveSpend.MoveAction and spends nothing itself" + owner);
        }
        if (gmCore != null)
            Assert(!Regex.IsMatch(gmCore, @"MoveCharacterAlongComputedPathForAI\(\s*CharacterController"),
                "The caller-pays MoveCharacterAlongComputedPathForAI overload is gone" + owner);

        string charmed = ReadCode(root, "Combat/Behaviors/CharmedBehaviorController.cs");
        string confused = ReadCode(root, "Combat/Behaviors/ConfusedBehaviorController.cs");
        string npcTurns = ReadCode(root, "_Core/GameManager.NPCTurns.cs");
        string outOfReach = ReadCode(root, "AI/AiOutOfReach.cs");
        if (charmed != null)
            Assert(Regex.Matches(charmed, @"ForAI\(\s*CharmedMove\(").Count == 3 && charmed.Contains(".ConvertingStandard()"),
                "The charmed creature's three moves convert the standard action" + owner);
        if (confused != null)
            Assert(Regex.Matches(confused, @"ForAI\(\s*ConfusedMove\(").Count == 2 && confused.Contains(".ConvertingStandard()")
                   && confused.Contains(".LoggingOnStart("),
                "The confused creature's two moves convert the standard action; its flight line shows only once it starts" + owner);
        if (npcTurns != null)
            Assert(npcTurns.Contains(".LoggingOnStart(") && !npcTurns.Contains(".ConvertingStandard()"),
                "The search rush's line shows only once its move starts (no line for a refused move); no summon move converts the standard action itself" + owner);
        string aiService = ReadCode(root, "Services/AIService.cs");
        if (aiService != null)
            Assert(Regex.Matches(aiService, @"\.ConvertingStandard\(\)").Count == 1,
                "AIService converts the standard action in one place, RunSecondMove (AI-122, PHB p.135-136)");
        if (outOfReach != null)
            Assert(outOfReach.Contains("ActionIds.Move") && !outOfReach.Contains("MoveRequest"),
                "AiOutOfReach's move is the catalog pick with no request (the executor's DefaultAiRequest pays it before the first step)" + owner);
    }

    /// <summary>The file's code with comments removed, or null (and a failed assertion) when it is missing.</summary>
    private static string ReadCode(string root, string relative)
    {
        string file = Path.Combine(root, relative);
        if (!File.Exists(file))
        {
            Assert(false, $"{relative} exists for the move-site scan (moved? update TestMoveSiteClassification)");
            return null;
        }
        return StripComments(file);
    }

    /// <summary>The class-member methods (4-space indent) of <paramref name="code"/> whose body matches
    /// <paramref name="pattern"/>: name and body, found by brace matching from the signature.</summary>
    private static List<(string Name, string Body)> MethodsContaining(string code, string pattern)
    {
        var result = new List<(string Name, string Body)>();
        var signature = new Regex(@"^    (?:(?:private|public|internal|protected|static|override|virtual|async|sealed)\s+)+[\w<>\[\],\.\s\?]*?(\w+)\s*\(",
            RegexOptions.Multiline);
        MatchCollection signatures = signature.Matches(code);
        var seen = new HashSet<int>();
        foreach (Match call in Regex.Matches(code, pattern))
        {
            Match owner = null;
            foreach (Match sig in signatures)
            {
                if (sig.Index > call.Index)
                    break;
                owner = sig;
            }
            if (owner == null || !seen.Add(owner.Index))
                continue;
            int open = code.IndexOf('{', owner.Index);
            if (open < 0 || open > call.Index)
                continue;
            int depth = 0;
            int end = open;
            for (; end < code.Length; end++)
            {
                if (code[end] == '{') depth++;
                else if (code[end] == '}' && --depth == 0) break;
            }
            result.Add((owner.Groups[1].Value, code.Substring(open, Mathf.Min(end, code.Length - 1) - open + 1)));
        }
        return result;
    }

    /// <summary>The file's text without comments: block comments, and a line's "//" tail outside a string or char literal.</summary>
    private static string StripComments(string path)
    {
        string text = Regex.Replace(File.ReadAllText(path), @"/\*.*?\*/", " ", RegexOptions.Singleline);
        var code = new System.Text.StringBuilder();
        foreach (string line in text.Split('\n'))
        {
            int cut = -1;
            bool inString = false;
            bool inChar = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (inString || inChar)
                {
                    if (ch == '\\') { i++; continue; }
                    if (inString && ch == '"') inString = false;
                    else if (inChar && ch == '\'') inChar = false;
                    continue;
                }
                if (ch == '"') { inString = true; continue; }
                if (ch == '\'') { inChar = true; continue; }
                if (ch == '/' && i + 1 < line.Length && line[i + 1] == '/') { cut = i; break; }
            }
            code.AppendLine(cut >= 0 ? line.Substring(0, cut) : line);
        }
        return code.ToString();
    }

    private static void TestWithdrawServiceAgrees()
    {
        var go = new GameObject("ML_CombatFlowService_GO");
        try
        {
            var service = go.AddComponent<CombatFlowService>();
            var healthy = Create("ML_ServiceHealthy");
            var blinded = Create("ML_ServiceBlinded");
            blinded.ApplyCondition(CombatConditionType.Blinded, 3, "Test");
            var slowed = Create("ML_ServiceSlowed");
            slowed.ApplySlowEffect(3, null);
            var stepped = Create("ML_ServiceStepped");
            stepped.HasTakenFiveFootStep = true;

            Assert(service.CanPerformWithdraw(healthy, out _), "CombatFlowService.CanPerformWithdraw: a healthy creature may withdraw");
            Assert(!service.CanPerformWithdraw(blinded, out string blindReason) && blindReason.Contains("blind"),
                $"CanPerformWithdraw refuses a blinded creature ({blindReason})");
            Assert(service.CanPerformWithdraw(slowed, out string slowReason),
                $"CanPerformWithdraw allows a slowed creature its Restricted Withdraw ({slowReason})");
            Assert(!service.CanPerformWithdraw(stepped, out string stepReason),
                $"CanPerformWithdraw refuses a withdraw after a 5-foot step ({stepReason})");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
}
