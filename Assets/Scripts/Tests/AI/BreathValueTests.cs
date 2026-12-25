#if UNITY_EDITOR
using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.AI
{
/// <summary>
/// Batch 16 step 11 (docs/designs/mm_specials_batch16.md, design choice DC2; AI-033, AI-008): BreathValue
/// (AI/Valuation), the AI's value of a breath weapon in expected hit points, moved out of DragonAIProfile and
/// AIService.DragonBreathValueThisTurn so every AI routine weighs a ready breath, every mode.
/// <list type="bullet">
/// <item>DC2's effect weights (EffectWeight): petrification and paralysis 1.0, sleep 0.8, slow, repulsion and any other
/// condition 0.5, the mephits' torment 0.2, ability damage 0.3 per point per 10 hit points (at most 1.0), nothing 0.</item>
/// <item>An effect mode's value (ExpectedValue): the foe's hit points times its chance to fail the save times the weight;
/// nothing for a foe already under the effect (AlreadyAffected) or immune to it (BreathEffectRules.Immunity); a damage
/// mode at a foe immune to its energy is worth nothing.</item>
/// <item>The mode choice (ThisTurn): the mode worth the most, its plan carrying the mode; the fire line at fire-immune
/// foes loses to the sleep gas; at foes already asleep neither mode is worth anything (the gas adds nothing, and the fire
/// would wake them: damage costs DC2's sleep value of a sleeper, PHB p.280; step 11 review).</item>
/// <item>An effect-only mode's search counts only the foes it can still affect (step 11 review): a petrifying cone aims at
/// the one living foe, not at two statues.</item>
/// <item>A non-dragon breather takes BreathThresholds.Default (one foe, no ally): an aim that spares an ally behind it;
/// no aim through an ally; its 6d6 cone chosen over its attacks through AIService.ChooseBreathOption (the breath on a tie,
/// the melee above it).</item>
/// <item>AI-102 kept: a breather limited to a single action whose best plan needs a move values the stand-still aim
/// (ModeThisTurn).</item>
/// </list>
/// Play mode (the scene grid and CharacterController.Init, TST-009); the pure weight checks also run in edit mode.
/// </summary>
public static class BreathValueTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== BREATH VALUE TESTS (batch 16 step 11) ======");
        Tests.Utilities.TestHelpers.EnsureCoreDatabasesInitialized();

        TestEffectWeights();
        TestChooseBreathOption();
        TestOnGrid();

        Debug.Log($"====== Breath Value Results: {_passed} passed, {_failed} failed ======");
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

    private static void TestEffectWeights()
    {
        Assert(BreathValue.EffectWeight(null, 30) == 0f, "DC2: no effect weighs 0");
        Assert(BreathValue.EffectWeight(BreathEffect.Petrification(), 30) == 1f, "DC2: petrification weighs 1.0");
        Assert(BreathValue.EffectWeight(BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralyzing gas", 1, 6, 3), 30) == 1f, "DC2: paralysis weighs 1.0");
        Assert(Mathf.Approximately(BreathValue.EffectWeight(BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, 1), 30), 0.8f), "DC2: sleep weighs 0.8");
        Assert(Mathf.Approximately(BreathValue.EffectWeight(BreathEffect.Slow("slow gas", 1, 6, 3), 30), 0.5f), "DC2: slow weighs 0.5");
        Assert(Mathf.Approximately(BreathValue.EffectWeight(BreathEffect.Repulsion("repulsion gas", 1, 6, 3), 30), 0.5f), "DC2: repulsion weighs 0.5");
        Assert(Mathf.Approximately(BreathValue.EffectWeight(BreathEffect.Torment("torment", true), 30), 0.2f), "DC2: the mephits' torment weighs 0.2");
        float str = BreathValue.EffectWeight(BreathEffect.Weakening("weakening gas", AbilityType.STR, 2), 60);
        Assert(Mathf.Approximately(str, 0.1f), "DC2: 2 points of Strength damage on a 60-hp foe weigh 0.3 x 2 x 10 / 60 = 0.1", str.ToString("0.###"));
        Assert(BreathValue.EffectWeight(BreathEffect.Weakening("weakening gas", AbilityType.STR, 6), 10) == 1f, "DC2: ability damage weighs at most 1.0");
    }

    private static void TestChooseBreathOption()
    {
        Assert(AIService.ChooseBreathOption(0f, 12f, 12f) == AIService.BreathOption.Breath, "ChooseBreathOption: with no spell, a breath equal to the attacks wins");
        Assert(AIService.ChooseBreathOption(0f, 11f, 12f) == AIService.BreathOption.Melee, "ChooseBreathOption: attacks worth more than the breath win");
        Assert(AIService.ChooseBreathOption(0f, 0f, 0f) == AIService.BreathOption.Melee, "ChooseBreathOption: a breath worth nothing never wins");
        Assert(BreathThresholds.Default.MinFoes == 1 && BreathThresholds.Default.MaxAllies == 0, "BreathThresholds.Default: one foe, no ally");
    }

    private static BreathWeaponDefinition FireCone(int count) => new BreathWeaponDefinition
    {
        Shape = BreathWeaponShape.Cone, RangeFeet = 30, DamageCount = count, DamageDice = 6,
        DamageType = global::DamageType.Fire, SaveDC = 15, SaveType = SavingThrowType.Reflex
    };

    private static BreathWeaponDefinition Gas(BreathEffect effect, SavingThrowType save) => new BreathWeaponDefinition
    {
        Shape = BreathWeaponShape.Cone, RangeFeet = 30, DamageCount = 0, DamageDice = 0, DamageType = global::DamageType.Untyped,
        SaveDC = 15, SaveType = save, SaveNegates = true, ModeName = effect.Name, FailedSaveEffect = effect, RechargeDice = "1d4"
    };

    private static void TestOnGrid()
    {
        GameManager gm = GameManager.Instance;
        if (!Application.isPlaying || gm == null || gm.Grid == null)
        {
            Debug.Log("  [SKIP] breath values on the grid: needs Play mode (GameManager and grid)");
            return;
        }

        var made = new List<CharacterController>();
        try
        {
            CharacterController b = MakeActor(gm, made, "BV Breather", CharacterTeam.Enemy, new Vector2Int(12, 9), SizeCategory.Medium);
            CharacterController h1 = MakeActor(gm, made, "BV Hero1", CharacterTeam.Player, new Vector2Int(11, 9), SizeCategory.Medium);
            CharacterController h2 = MakeActor(gm, made, "BV Hero2", CharacterTeam.Player, new Vector2Int(10, 9), SizeCategory.Medium);
            var all = new List<CharacterController> { b, h1, h2 };
            Assert(b.GridPosition == new Vector2Int(12, 9) && h1.GridPosition == new Vector2Int(11, 9) && h2.GridPosition == new Vector2Int(10, 9),
                "setup: the breather at (12,9), two foes west of it in one cone");

            // ── An effect mode's value ──
            BreathEffect sleep = BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, 1);
            b.ConfigureBreathModes(new List<BreathWeaponDefinition> { FireCone(2), Gas(sleep, SavingThrowType.Will) });
            Assert(b.BreathModeCount == 2 && b.IsBreathWeaponReady, "setup: two modes, ready");
            float gas = BreathValue.ExpectedValue(b, 1, b.GridPosition, h1, all, gm);
            float want = 0f;
            foreach (CharacterController h in new[] { h1, h2 })
            {
                int? bonus = TargetNumbers.SaveBonusAgainst(null, h, "Will");
                float success = bonus.HasValue ? Mathf.Clamp((21f + bonus.Value - 15) / 20f, 0.05f, 0.95f) : 0f;
                want += (1f - success) * TargetNumbers.CurrentHitPoints(null, h) * 0.8f;
            }
            Assert(gas > 0f && Mathf.Approximately(gas, want), "ExpectedValue: the sleep gas is worth each foe's hit points x its chance to fail x 0.8", $"({gas} against {want})");

            // ── The mode choice: fire-immune foes, the gas wins ──
            h1.Stats.AddDamageImmunity(global::DamageType.Fire);
            h2.Stats.AddDamageImmunity(global::DamageType.Fire);
            Assert(BreathValue.ExpectedValue(b, 0, b.GridPosition, h1, all, gm) == 0f, "ExpectedValue: a fire cone at fire-immune foes is worth nothing");
            float v = BreathValue.ThisTurn(gm, b, BreathThresholds.Default, all, out BreathPlan? plan, out string why);
            Assert(plan.HasValue && plan.Value.Mode == 1 && v > 0f && plan.Value.EnemyHits == 2,
                "ThisTurn: at fire-immune foes the breather picks the sleep gas (mode 1)", why);

            // ── Already asleep: the gas adds nothing, and the fire cone would wake them (step 11 review) ──
            h1.Stats.RemoveDamageImmunity(global::DamageType.Fire);
            h2.Stats.RemoveDamageImmunity(global::DamageType.Fire);
            gm.ApplyCondition(h1, CombatConditionType.Asleep, 5, b);
            gm.ApplyCondition(h2, CombatConditionType.Asleep, 5, b);
            bool asleep = h1.HasCondition(CombatConditionType.Asleep) && h2.HasCondition(CombatConditionType.Asleep);
            Assert(asleep, "setup: both foes asleep");
            Assert(BreathValue.AlreadyAffected(null, sleep, h1) && BreathValue.ExpectedValue(b, 1, b.GridPosition, h1, all, gm) == 0f,
                "AlreadyAffected: the sleep gas is worth nothing at foes already asleep");
            Assert(BreathValue.ExpectedValue(b, 0, b.GridPosition, h1, all, gm) == 0f,
                "ExpectedValue: a 2d6 fire cone at sleeping 200-hp foes is worth nothing (it would wake them: less than DC2's 0.8 of their hit points)");
            v = BreathValue.ThisTurn(gm, b, BreathThresholds.Default, all, out plan, out why);
            Assert(!plan.HasValue && v == 0f, "ThisTurn: at sleeping foes neither mode is worth anything", why);
            gm.RemoveCondition(h1, CombatConditionType.Asleep);
            gm.RemoveCondition(h2, CombatConditionType.Asleep);

            // ── An effect-only mode aims at the foes it can still affect (step 11 review) ──
            CharacterController east = MakeActor(gm, made, "BV East", CharacterTeam.Player, new Vector2Int(13, 9), SizeCategory.Medium);
            all.Add(east);
            b.ConfigureBreathModes(new List<BreathWeaponDefinition> { Gas(BreathEffect.Petrification(), SavingThrowType.Fortitude) });
            gm.ApplyCondition(h1, CombatConditionType.Petrified, 50, b);
            gm.ApplyCondition(h2, CombatConditionType.Petrified, 50, b);
            Assert(h1.HasCondition(CombatConditionType.Petrified) && h2.HasCondition(CombatConditionType.Petrified), "setup: the two west foes are petrified");
            v = BreathValue.ThisTurn(gm, b, BreathThresholds.Default, all, out plan, out why);
            Assert(plan.HasValue && plan.Value.AimTarget == east && plan.Value.EnemyHits == 1 && v > 0f,
                "ThisTurn: a petrifying cone aims at the one living foe east, not at the two statues west", why);
            gm.RemoveCondition(h1, CombatConditionType.Petrified);
            gm.RemoveCondition(h2, CombatConditionType.Petrified);
            all.Remove(east);
            gm.Grid.ClearCreatureOccupancy(east);
            east.gameObject.SetActive(false);

            // ── A non-dragon breather: no aim through an ally (Default), and its breath against its attacks ──
            b.ConfigureBreathWeapon(FireCone(6));
            CharacterController behind = MakeActor(gm, made, "BV Ally Behind", CharacterTeam.Enemy, new Vector2Int(14, 9), SizeCategory.Medium);
            all.Add(behind);
            BreathPlan? spare = BreathValue.FindBestStandStill(b, 0, BreathThresholds.Default, all, gm);
            Assert(spare.HasValue && spare.Value.AllyHits == 0 && spare.Value.EnemyHits == 2,
                "FindBestStandStill: with an ally behind it the breather aims at both foes and spares the ally",
                spare.HasValue ? $"(aim {spare.Value.AimTarget?.Stats?.CharacterName}, {spare.Value.EnemyHits} foes, {spare.Value.AllyHits} allies)" : "(none)");
            all.Remove(behind);
            gm.Grid.ClearCreatureOccupancy(behind);
            behind.gameObject.SetActive(false);
            CharacterController ally = MakeActor(gm, made, "BV Ally", CharacterTeam.Enemy, new Vector2Int(11, 10), SizeCategory.Medium);
            all.Add(ally);
            BreathPlan? still = BreathValue.FindBestStandStill(b, 0, BreathThresholds.Default, all, gm);
            Assert(!still.HasValue || still.Value.AllyHits == 0, "FindBestStandStill: at the default thresholds no aim it returns takes an ally in its area",
                still.HasValue ? $"(aim {still.Value.AimTarget?.Stats?.CharacterName}, {still.Value.AllyHits} allies)" : "(none)");
            all.Remove(ally);
            gm.Grid.ClearCreatureOccupancy(ally);
            ally.gameObject.SetActive(false);

            float breath = BreathValue.ThisTurn(gm, b, BreathThresholds.Default, all, out plan, out why);
            float melee = AIService.AttackValueThisTurn(gm, b, all, out string meleeWhy, out CharacterController _, out bool _);
            Assert(breath > 0f && plan.HasValue, "ThisTurn: a non-dragon's 6d6 fire cone at two foes is worth something", why);
            Assert(AIService.ChooseBreathOption(0f, breath, melee) == AIService.BreathOption.Breath,
                "ChooseBreathOption: the non-dragon's 6d6 cone at two foes is worth more than a 5th-level warrior's attacks, so it breathes",
                $"(breath {breath}, melee {melee}: {meleeWhy})");

            // ── AI-102 kept: a single-action breather values the stand-still aim ──
            h2.MoveToCell(gm.Grid.GetCell(new Vector2Int(12, 17)), markAsMoved: false);
            h1.MoveToCell(gm.Grid.GetCell(new Vector2Int(13, 17)), markAsMoved: false);
            CharacterController near = MakeActor(gm, made, "BV Near", CharacterTeam.Player, new Vector2Int(10, 9), SizeCategory.Medium);
            all.Add(near);
            b.Stats.IsSingleActionsOnly = true;
            b.Actions.Reset();
            b.RefreshActionLimits();
            Assert(!AIService.CanMoveBeforeBreath(gm, b), "AI-102 setup: a single-action breather cannot move and still breathe");
            BreathValue.ModeThisTurn(gm, b, 0, BreathThresholds.Default, all, out BreathPlan? single);
            Assert(single.HasValue && !single.Value.RequiresMove && single.Value.AimTarget == near,
                "AI-102: the single-action breather's plan is the stand-still aim (at the near foe)",
                single.HasValue ? $"(move={single.Value.RequiresMove}, aim={single.Value.AimTarget?.Stats?.CharacterName})" : "(none)");
            b.Stats.IsSingleActionsOnly = false;
            b.Actions.Reset();
            b.RefreshActionLimits();
            BreathValue.ModeThisTurn(gm, b, 0, BreathThresholds.Default, all, out BreathPlan? both);
            Assert(both.HasValue && both.Value.EnemyHits >= 1, "AI-102 control: with both actions the breather has a plan",
                both.HasValue ? $"(move={both.Value.RequiresMove}, hits={both.Value.EnemyHits})" : "(none)");
        }
        catch (System.Exception ex)
        {
            Assert(false, "breath values on the grid threw", ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] == null)
                    continue;
                gm.Grid.ClearCreatureOccupancy(made[i]);
                Object.DestroyImmediate(made[i].gameObject);
            }
        }
    }

    private static CharacterController MakeActor(GameManager gm, List<CharacterController> made, string name, CharacterTeam team, Vector2Int anchor, SizeCategory size)
    {
        CharacterController actor = Tests.Utilities.TestHelpers.CreateWarrior(name, 5);
        made.Add(actor);
        actor.ConfigureTeamControl(team, false);
        actor.Stats.SetBaseSizeCategory(size);
        actor.Stats.AdjustMaxHP(200);
        actor.Stats.CurrentHP += 200;
        SquareCell cell = gm.Grid.GetCell(anchor);
        if (cell != null)
            actor.MoveToCell(cell, markAsMoved: false);
        actor.Actions.Reset();
        return actor;
    }
}
}
#endif
