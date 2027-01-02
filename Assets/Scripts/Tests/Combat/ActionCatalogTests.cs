using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The action catalog (batch 13 step 3, docs/architecture/combat-actions.md) as data, plus the rules of its executors:
/// - one entry per ActionIds constant, and every entry's cost, provocation, rules page, status and issues;
/// - a golden PHB p.141 Table 8-2 manifest (cost and provocation of every entry, the text extract's offset move-action
///   and full-round columns realigned: loading a hand or light crossbow, standing up, picking up, sheathing provoke;
///   drawing and readying a shield do not; a coup de grace provokes);
/// - every SpecialAttackType has one entry that agrees with ManeuverActionCost.For (cost, one melee attack);
/// - ActionCosts.From maps every CastActionCost; ActionCosts.CanAfford and SpentBetween on an action economy;
/// - Legality's bar (Refused(string) is Other; no reason text changes) and the ActionLegality adapters;
/// - ActionDeciders.For by source;
/// - the move and withdraw entries (batch 13 step 9): Extracted over the one move executor (GameManager.ExecuteMoveAction,
///   whose file the source scan covers), the PC's tail as their UiAfter (ShowChoices), a pre-check that asks only for a
///   destination, and the AI request the executor builds when the caller gave none;
/// - the posture and reload entries (batch 13 step 12, D4, D5): crawl, drop prone and reload are Extracted over their
///   shared executors with the PC's tail (ShowChoices); a load's cost by the weapon and Rapid Reload (ReloadRules: hand
///   and light a move action, heavy full-round; Rapid Reload free and a move action; PHB p.115, p.99) and the crawl's
///   destination pre-check;
/// - the support and wall entries (batch 13 step 13, D6, CORE-040): aid another, wake an ally and attack a wall are
///   Extracted over their shared executors with the PC's attack follow-up (AttackDelay: 0.9 s, 0.9 s, 1.0 s); the aid's
///   variants map to its two aids, and each pre-check refuses a context with no actor, no aid, no ally or no wall square;
///   all three refuse a grappling or pinned actor on the Condition bar (PHB p.156; the step's review);
/// - the monster-ability entries (batch 13 step 18, D11, AI-040, CRE-039): breath weapon, spittle, engulf and ranged
///   special are Extracted (no AiOnly entry is left), the breath a standard action that does not provoke (MM p.69,
///   p.306, p.315; PHB p.141), the spittle a free action; their start gates refuse a breath with no standard action
///   left and a recharging breath, and a second spittle in the round (MM p.126); their pre-checks refuse a missing context;
/// - a source scan: the executor files (Combat/Actions/Executors) never continue the UI (ShowActionChoices,
///   AfterAttackDelay, EndActivePCTurn, DelayedEndActivePCTurn) nor read IsControllable, ActivePC or IsPlayerTurn, and
///   ActionDeciders.cs is the only catalog file that reads IsControllable (its assertion count grows with the files);
/// - in Play mode only (a scene GameManager): the runner's refusal paths through GameManager.RunAIAction (a Missing
///   entry, no actor, a stand-up refused for a creature that is not prone, with nothing spent) and
///   ResolveActionProvocation's early exit when nobody threatens. The executors' live paths are first run by step 6's
///   scenarios.
/// The data part needs no GameManager, so the suite runs in either editor mode.
/// </summary>
public static class ActionCatalogTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== ACTION CATALOG TESTS (batch 13 steps 3-18) ==========");

        Run(TestOneEntryPerId);
        Run(TestEveryEntryComplete);
        Run(TestStatusAndExecutors);
        Run(TestGoldenTable82);
        Run(TestManeuversAgreeWithCostTable);
        Run(TestCastCostMapping);
        Run(TestCostsOnActionEconomy);
        Run(TestLegalityBar);
        Run(TestLegalityAdapters);
        Run(TestDeciders);
        Run(TestLookups);
        Run(TestExecutorSourceScan);
        Run(TestInlineAction);
        Run(TestMoveEntries);
        Run(TestPostureAndReloadEntries);
        Run(TestSupportAndWallEntries);
        Run(TestItemEntries);
        Run(TestEquipmentEntries);
        Run(TestClassAbilityEntries);
        Run(TestMonsterAbilityEntries);
        Run(TestDelayEntry);
        Run(TestMoveAttackMoveEntries);
        Run(TestFeatAttackEntries);
        if (Application.isPlaying && GameManager.Instance != null)
            Run(TestRunnerRefusalsInPlay);
        else
            Debug.Log("  [SKIP] TestRunnerRefusalsInPlay (needs Play mode and a scene GameManager)");

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    /// <summary>
    /// GameManager.InlineAction (batch 13 step 6, the pure-move form of RunAIAction for the AI wrappers): the runner's and
    /// the executor's enumerators are inlined, so the core's own yields (a wait, a nested coroutine) reach the caller as
    /// the core yields them, in order, and no extra frame is added.
    /// </summary>
    private static void TestInlineAction()
    {
        var log = new List<string>();
        var wait = new WaitForSeconds(0.5f);
        System.Collections.IEnumerator Deep() { log.Add("deep"); yield return null; }
        System.Collections.IEnumerator Core() { log.Add("core"); yield return wait; yield return Deep(); log.Add("core-end"); }
        System.Collections.IEnumerator Executor() { log.Add("executor"); yield return Core(); log.Add("executor-end"); }
        System.Collections.IEnumerator Runner() { log.Add("runner"); yield return Executor(); log.Add("runner-end"); }

        var yielded = new List<object>();
        System.Collections.IEnumerator inline = GameManager.InlineAction(Runner(), 2);
        while (inline.MoveNext())
            yielded.Add(inline.Current);
        Assert(yielded.Count == 2 && ReferenceEquals(yielded[0], wait) && yielded[1] is System.Collections.IEnumerator,
            "InlineAction passes the core's wait and its nested enumerator through unchanged (two levels inlined)",
            yielded.Count.ToString());
        Assert(string.Join(",", log) == "runner,executor,core,core-end,executor-end,runner-end",
            "InlineAction runs the runner, the executor and the core in order (the nested enumerator is the caller's)", string.Join(",", log));
    }

    /// <summary>
    /// The move and withdraw entries (batch 13 step 9): both run the one move executor, status Extracted; their UiAfter is
    /// the PC's tail (the action panel; the runner ends the turn of a PC dropped on the way); CanExecute asks only for a
    /// destination (the movement legality is the executor's first step, which logs its refusal); CanStart asks the shared
    /// movement legality for the legal set; a catalog AI pick with no MoveRequest (AiOutOfReach) gets the AI request that
    /// pays the move before its first step and spends nothing for a move refused before it (D3, batch 13 step 10); and a
    /// Ui context with no MoveRequest (the harness's Ui Step.Action) gets the PC's own (MoveRequest.ForUi, no quirk bit).
    /// </summary>
    private static void TestMoveEntries()
    {
        ActionDefinition move = ActionCatalog.Get(ActionIds.Move);
        ActionDefinition withdraw = ActionCatalog.Get(ActionIds.Withdraw);
        Assert(move != null && move.Status == ImplStatus.Extracted && move.Executor is MoveActionExecutor && move.UiAfter == ActionUiAfter.ShowChoices,
            "The move entry is Extracted over MoveActionExecutor, with the PC's tail (ShowChoices)", move != null ? move.Status + "/" + move.UiAfter : "null");
        Assert(withdraw != null && withdraw.Status == ImplStatus.Extracted && withdraw.Executor is MoveActionExecutor && withdraw.UiAfter == ActionUiAfter.ShowChoices,
            "The withdraw entry is Extracted over MoveActionExecutor, with the PC's tail (ShowChoices)", withdraw != null ? withdraw.Status + "/" + withdraw.UiAfter : "null");

        if (move != null && move.Executor != null)
        {
            var noWhere = new ActionContext { Definition = move };
            Assert(!move.Executor.CanExecute(noWhere).Ok, "The move pre-check refuses a context with no actor and no destination");
        }

        MoveRequest ai = MoveActionExecutor.DefaultAiRequest(false, null, new Vector2Int(3, 4), 0.1f);
        Assert(ai.Spend == MoveSpend.MoveAction && ai.Quirks == MoveQuirk.AiSegmentLoop && !ai.AllowConvertStandard
               && ai.Destination == new Vector2Int(3, 4) && ai.Path == null,
            "A catalog AI move with no request pays its move before the first step (D3; only the AiSegmentLoop walker bit)", ai.Quirks.ToString());
        MoveRequest aiWithdraw = MoveActionExecutor.DefaultAiRequest(true, null, new Vector2Int(3, 4), 0.1f);
        Assert(aiWithdraw.Spend == MoveSpend.ExecutorOwned && aiWithdraw.IsWithdraw && aiWithdraw.Label == "AoO (Withdraw)",
            "A catalog AI withdraw pays its own action (ExecutorOwned)", aiWithdraw.Spend.ToString());

        // A Ui context with no request (the harness's Ui Step.Action) gets the PC's own rule, never the AI's segment walker.
        MoveRequest ui = MoveActionExecutor.UiRequestFor(null, false, null, new Vector2Int(3, 4));
        Assert(ui.Quirks == MoveQuirk.None && ui.Spend == MoveSpend.MoveAction && ui.AllowConvertStandard && ui.PcRefusalText && ui.Path != null,
            "A Ui catalog move with no request runs MoveRequest.ForUi: paid before the walk, the standard action converted, no quirk bit", ui.Quirks.ToString());
        MoveRequest uiWithdraw = MoveActionExecutor.UiRequestFor(null, true, null, new Vector2Int(3, 4));
        Assert(uiWithdraw.Quirks == MoveQuirk.None && uiWithdraw.Spend == MoveSpend.ExecutorOwned && uiWithdraw.IsWithdraw,
            "A Ui catalog withdraw with no request runs MoveRequest.ForUi's withdraw (its own action, no quirk bit)", uiWithdraw.Quirks.ToString());

        // The run (combat basics step 13, CMB-202): the same executor with MoveKind.Run, status New, provoking as movement;
        // its requests pay its own full-round action (ExecutorOwned) and never convert the standard action.
        ActionDefinition run = ActionCatalog.Get(ActionIds.Run);
        Assert(run != null && run.Status == ImplStatus.New && run.Executor is MoveActionExecutor runExec && runExec.Kind == MoveKind.Run
               && run.UiAfter == ActionUiAfter.ShowChoices && run.Cost == ActionCostType.FullRound && run.Provokes == ProvokeRule.ByMovement
               && (run.IssueIds == null || run.IssueIds.Length == 0),
            "The run entry is New over MoveActionExecutor(Run): full-round, provokes as movement, the PC's tail, no issue id",
            run != null ? run.Status + "/" + run.Cost + "/" + run.Provokes : "null");
        MoveRequest aiRun = MoveRequest.ForAIRun(null, new Vector2Int(3, 4), 0.1f);
        Assert(aiRun.IsRun && aiRun.Spend == MoveSpend.ExecutorOwned && aiRun.Quirks == MoveQuirk.AiSegmentLoop && !aiRun.AllowConvertStandard
               && aiRun.Destination == new Vector2Int(3, 4) && aiRun.Path == null,
            "A catalog AI run pays its own full-round action (ExecutorOwned) and walks by the segment walker", aiRun.Spend + "/" + aiRun.Quirks);
        MoveRequest uiRun = MoveActionExecutor.UiFullRoundRequestFor(null, MoveKind.Run, null, new Vector2Int(3, 4));
        Assert(uiRun.IsRun && uiRun.Spend == MoveSpend.ExecutorOwned && uiRun.Quirks == MoveQuirk.None && !uiRun.AllowConvertStandard
               && uiRun.PcRefusalText && uiRun.Path != null && uiRun.Destination == new Vector2Int(3, 4),
            "A Ui catalog run with no request runs MoveRequest.ForUiRun (its own full-round action, no quirk bit)", uiRun.Spend + "/" + uiRun.Quirks);

        // The 5-foot full-round move of a creature too slow for a square (batch 17 step 4b, PHB p.163): the same executor.
        ActionDefinition slow = ActionCatalog.Get(ActionIds.MinimumMove);
        Assert(slow != null && slow.Status == ImplStatus.New && slow.Executor is MoveActionExecutor slowExec && slowExec.Kind == MoveKind.MinimumMove
               && slow.UiAfter == ActionUiAfter.ShowChoices && slow.Cost == ActionCostType.FullRound && slow.Provokes == ProvokeRule.ByMovement
               && slow.Availability != null,
            "The minimum move is New over MoveActionExecutor(MinimumMove): full-round, provokes as movement, only for a creature too slow for a square",
            slow != null ? slow.Status + "/" + slow.Cost + "/" + slow.Provokes : "null");
        MoveRequest uiSlow = MoveActionExecutor.UiFullRoundRequestFor(null, MoveKind.MinimumMove, null, new Vector2Int(3, 4));
        MoveRequest aiSlow = MoveRequest.ForAIFullRound(MoveKind.MinimumMove, null, new Vector2Int(3, 4), 0.1f);
        Assert(uiSlow.IsMinimumMove && aiSlow.IsMinimumMove && uiSlow.Spend == MoveSpend.ExecutorOwned && aiSlow.Spend == MoveSpend.ExecutorOwned
               && !uiSlow.AllowConvertStandard && !aiSlow.AllowConvertStandard,
            "Both sides' minimum move pays its own full-round action", uiSlow.Spend + "/" + aiSlow.Spend);
    }

    /// <summary>
    /// The posture and reload entries (batch 13 step 12, D4, D5): Extracted over their executors, the PC's tail
    /// (ShowChoices), crawl provoking as movement; the load's action type by the crossbow and Rapid Reload (ReloadRules,
    /// ItemData.GetEffectiveReloadAction; PHB p.115, p.99), read from the item templates through clones.
    /// </summary>
    private static void TestPostureAndReloadEntries()
    {
        ActionDefinition crawl = ActionCatalog.Get(ActionIds.Crawl);
        ActionDefinition drop = ActionCatalog.Get(ActionIds.DropProne);
        ActionDefinition reload = ActionCatalog.Get(ActionIds.Reload);
        Assert(crawl != null && crawl.Status == ImplStatus.Extracted && crawl.Executor is CrawlActionExecutor && crawl.UiAfter == ActionUiAfter.ShowChoices
               && crawl.Provokes == ProvokeRule.Yes && crawl.Cost == ActionCostType.Move,
            "Crawl is Extracted over CrawlActionExecutor: a move action that provokes from every foe threatening any point of it (PHB p.143, D5), the PC's tail",
            crawl != null ? crawl.ToString() : "null");
        Assert(drop != null && drop.Status == ImplStatus.Extracted && drop.Executor is DropProneActionExecutor && drop.UiAfter == ActionUiAfter.ShowChoices
               && drop.Provokes == ProvokeRule.No && drop.Cost == ActionCostType.Free,
            "Drop prone is Extracted over DropProneActionExecutor: a free action that does not provoke (Table 8-2, D5)",
            drop != null ? drop.ToString() : "null");
        Assert(reload != null && reload.Status == ImplStatus.Extracted && reload.Executor is ReloadActionExecutor && reload.UiAfter == ActionUiAfter.ShowChoices
               && reload.Provokes == ProvokeRule.Yes && reload.CostRule != null,
            "Reload is Extracted over ReloadActionExecutor: it provokes (PHB p.115, p.99, D4) and its cost is per weapon",
            reload != null ? reload.ToString() : "null");

        Assert(ReloadRules.CostOf(ReloadActionType.FreeAction) == ActionCostType.Free
               && ReloadRules.CostOf(ReloadActionType.MoveAction) == ActionCostType.Move
               && ReloadRules.CostOf(ReloadActionType.FullRound) == ActionCostType.FullRound,
            "ReloadRules.CostOf maps a free, move and full-round load to the catalog's action types");
        Assert(ReloadRules.CostFor(null) == ActionCostType.Move, "With no actor the reload entry's cost is its table cost (a move action)");

        ItemData light = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponCrossbowLight);
        ItemData heavy = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponCrossbowHeavy);
        Assert(light != null && light.RequiresReload
               && ReloadRules.CostOf(light.GetEffectiveReloadAction(false)) == ActionCostType.Move
               && ReloadRules.CostOf(light.GetEffectiveReloadAction(true)) == ActionCostType.Free,
            "A light crossbow loads as a move action, free with Rapid Reload (PHB p.115, p.99)",
            light != null ? light.ReloadAction.ToString() : "no item");
        Assert(heavy != null && heavy.RequiresReload
               && ReloadRules.CostOf(heavy.GetEffectiveReloadAction(false)) == ActionCostType.FullRound
               && ReloadRules.CostOf(heavy.GetEffectiveReloadAction(true)) == ActionCostType.Move,
            "A heavy crossbow loads as a full-round action, a move action with Rapid Reload (PHB p.115, p.99)",
            heavy != null ? heavy.ReloadAction.ToString() : "no item");

        if (crawl != null && crawl.Executor != null)
            Assert(!crawl.Executor.CanExecute(new ActionContext { Definition = crawl }).Ok,
                "The crawl pre-check refuses a context with no actor and no destination");
        Assert(!ReloadRules.Check(null, out string noActor, out _) && !string.IsNullOrEmpty(noActor),
            "ReloadRules refuses with no actor, with a reason", noActor);
    }

    /// <summary>
    /// The item entries (batch 13 step 14, D7): use-item Extracted over UseItemActionExecutor and retrieve-item New over
    /// RetrieveItemActionExecutor (a move action that provokes, PHB p.141), both with the PC's action panel as follow-up;
    /// ItemUseRules' kinds and provocations (a potion provokes, a scroll as casting unless free, a wand, staff or worn item
    /// never; DMG p.213, p.229) and the cast-action mapping; each pre-check refuses an empty context.
    /// </summary>
    private static void TestItemEntries()
    {
        ActionDefinition use = ActionCatalog.Get(ActionIds.UseItem);
        ActionDefinition retrieve = ActionCatalog.Get(ActionIds.RetrieveItem);
        Assert(use != null && use.Status == ImplStatus.Extracted && use.Executor is UseItemActionExecutor && use.UiAfter == ActionUiAfter.ShowChoices
               && use.Provokes == ProvokeRule.Varies && (use.IssueIds == null || use.IssueIds.Length == 0),
            "Use an item is Extracted over UseItemActionExecutor with no open issue (D7)", use != null ? use.ToString() : "null");
        Assert(retrieve != null && retrieve.Status == ImplStatus.New && retrieve.Executor is RetrieveItemActionExecutor
               && retrieve.UiAfter == ActionUiAfter.ShowChoices && retrieve.Cost == ActionCostType.Move && retrieve.Provokes == ProvokeRule.Yes,
            "Retrieving a stored item is New over RetrieveItemActionExecutor: a move action that provokes (PHB p.141, Table 8-2)",
            retrieve != null ? retrieve.ToString() : "null");

        Assert(ItemUseRules.KindOf(new ItemData { IsScroll = true }) == ItemUseKind.Scroll
               && ItemUseRules.KindOf(new ItemData { IsWand = true }) == ItemUseKind.Wand
               && ItemUseRules.KindOf(new ItemData { IsStaff = true }) == ItemUseKind.Staff
               && ItemUseRules.KindOf(new ItemData { IsPotion = true }) == ItemUseKind.Potion
               && ItemUseRules.MustBeInHand(ItemUseKind.Potion) && ItemUseRules.MustBeInHand(ItemUseKind.Wand) && !ItemUseRules.MustBeInHand(ItemUseKind.Activated),
            "ItemUseRules: scrolls, wands, staves and potions are stored kinds that must be in hand; a worn item's power is not retrieved");
        Assert(ItemUseRules.UseProvocation(ItemUseKind.Potion, ActionCostType.Standard) == AoOProvokingAction.DrinkPotion
               && ItemUseRules.UseProvocation(ItemUseKind.Potion, ActionCostType.FullRound) == AoOProvokingAction.DrinkPotion
               && ItemUseRules.UseProvocation(ItemUseKind.Scroll, ActionCostType.Standard) == AoOProvokingAction.UseScroll
               && ItemUseRules.UseProvocation(ItemUseKind.Scroll, ActionCostType.Free) == null
               && ItemUseRules.UseProvocation(ItemUseKind.Wand, ActionCostType.Standard) == null
               && ItemUseRules.UseProvocation(ItemUseKind.Staff, ActionCostType.Standard) == null
               && ItemUseRules.UseProvocation(ItemUseKind.Activated, ActionCostType.Standard) == null,
            "A potion provokes (drunk or administered, DMG p.229), a scroll as casting unless free, a wand, staff or worn item never (DMG p.213)");
        Assert(ItemUseRules.FromCastingAction(CastActionCost.Free) == ActionCostType.Free
               && ItemUseRules.FromCastingAction(CastActionCost.Standard) == ActionCostType.Standard
               && ItemUseRules.FromCastingAction(CastActionCost.Swift) == ActionCostType.Standard
               && ItemUseRules.FromCastingAction(CastActionCost.FullRound) == ActionCostType.FullRound,
            "An item cast's action maps to the action economy (a scroll is at least a standard action, DMG p.213)");

        foreach (ActionDefinition d in new[] { use, retrieve })
        {
            if (d == null || d.Executor == null)
                continue;
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }
    }

    /// <summary>
    /// The equipment entries (batch 13 step 15, D8): drawing (a move action that does not provoke, free with Quick Draw or
    /// a regular move at base attack bonus +1), sheathing (a move action that provokes) and readying or loosing a shield (a
    /// move action that does not provoke) are New; picking up (a move action that provokes) and dropping (free, no
    /// provocation) are Extracted; donning armor is done outside a fight only (ITM-095). Their rules: the free draw's credit
    /// clears with the turn, the costs map to the action economy, a wand is drawable and a two-handed weapon is not paired,
    /// the hand slots are the only ones that change in combat; each pre-check refuses an empty context.
    /// </summary>
    private static void TestEquipmentEntries()
    {
        var expected = new (string id, System.Type executor, ImplStatus status, ActionCostType cost, ProvokeRule provokes)[]
        {
            (ActionIds.DrawWeapon, typeof(DrawWeaponActionExecutor), ImplStatus.New, ActionCostType.Move, ProvokeRule.No),
            (ActionIds.SheatheWeapon, typeof(SheatheWeaponActionExecutor), ImplStatus.New, ActionCostType.Move, ProvokeRule.Yes),
            (ActionIds.ReadyShield, typeof(ReadyShieldActionExecutor), ImplStatus.New, ActionCostType.Move, ProvokeRule.No),
            (ActionIds.PickUpItem, typeof(PickUpItemActionExecutor), ImplStatus.Extracted, ActionCostType.Move, ProvokeRule.Yes),
            (ActionIds.DropItem, typeof(DropItemActionExecutor), ImplStatus.Extracted, ActionCostType.Free, ProvokeRule.No),
        };
        foreach (var e in expected)
        {
            ActionDefinition d = ActionCatalog.Get(e.id);
            Assert(d != null && d.Status == e.status && d.Executor != null && d.Executor.GetType() == e.executor
                   && d.UiAfter == ActionUiAfter.ShowChoices && d.Cost == e.cost && d.Provokes == e.provokes,
                e.id + " is " + e.status + " over " + e.executor.Name + " (" + e.cost + ", provokes " + e.provokes + "; PHB p.141-143, D8)",
                d != null ? d.ToString() : "null");
            if (d != null && d.Executor != null)
            {
                Assert(!d.Executor.CanExecute(null).Ok, e.id + ": the pre-check refuses a missing context");
                Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, e.id + ": the pre-check refuses a context with no actor");
            }
        }
        ActionDefinition armor = ActionCatalog.Get(ActionIds.DonArmor);
        Assert(armor != null && armor.Status == ImplStatus.New && armor.Executor is DonArmorActionExecutor && armor.OutOfFight != null && !armor.IsAvailableTo(null)
               && Array.IndexOf(armor.IssueIds, "ITM-095") >= 0 && !armor.Executor.CanExecute(null).Ok && !armor.Executor.CanExecute(new ActionContext { Definition = armor }).Ok,
            "Donning armor is done outside a fight only: no creature has it in one (PHB Table 7-7 p.123; ITM-095)", armor != null ? armor.ToString() : "null");
        Assert(ActionCatalog.Get(ActionIds.DrawWeapon).CostFor(null, null) == ActionCostType.Move
               && ActionCatalog.Get(ActionIds.ReadyShield).CostFor(null, null) == ActionCostType.Move,
            "With no actor the draw and the shield cost a move action (their table cost)");

        Assert(EquipmentActionRules.CostOf(DrawPayment.MoveAction) == ActionCostType.Move
               && EquipmentActionRules.CostOf(DrawPayment.QuickDraw) == ActionCostType.Free
               && EquipmentActionRules.CostOf(DrawPayment.WithMove) == ActionCostType.Free
               && EquipmentActionRules.CostOf(DrawPayment.Paired) == ActionCostType.Free,
            "A draw costs a move action, or nothing with Quick Draw, a regular move at BAB +1 or the paired Two-Weapon Fighting draw (PHB p.142, p.98)");
        var a = new ActionEconomy { FreeDrawsWithMove = 2, PairedDrawAvailable = true };
        a.Reset();
        Assert(a.FreeDrawsWithMove == 0 && !a.PairedDrawAvailable, "The free draws of a turn's moves and the paired draw clear with the turn");
        bool closedByEveryAction = true;
        foreach (Action<ActionEconomy> spend in new Action<ActionEconomy>[] { e => e.UseMoveAction(), e => e.UseStandardAction(), e => e.UseFullRoundAction(), e => e.UseSwiftAction(), e => { e.UseMoveAction(); e.PairedDrawAvailable = true; e.PairedDrawFirst = new ItemData(); e.ConvertStandardToMove(); } })
        {
            var e2 = new ActionEconomy { PairedDrawAvailable = true, PairedDrawFirst = new ItemData() };
            spend(e2);
            closedByEveryAction &= !e2.PairedDrawAvailable && e2.PairedDrawFirst == null;
        }
        Assert(closedByEveryAction, "Any action spent closes the paired Two-Weapon Fighting draw: the two draws are one act (PHB p.142 note 4; delegated RAW reading 2026-10-29)");

        ItemData longsword = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponLongsword);
        ItemData greatsword = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponGreatsword);
        Assert(longsword != null && greatsword != null && EquipmentActionRules.IsDrawable(longsword) && EquipmentActionRules.IsPairable(longsword)
               && EquipmentActionRules.IsDrawable(greatsword) && !EquipmentActionRules.IsPairable(greatsword)
               && EquipmentActionRules.IsDrawable(new ItemData { Type = ItemType.Consumable, IsWand = true }) && !EquipmentActionRules.IsDrawable(new ItemData { Type = ItemType.Consumable, IsPotion = true }),
            "Weapons and wands are drawn (PHB p.142); Two-Weapon Fighting pairs light and one-handed weapons only; a potion is retrieved");
        Assert(EquipmentActionRules.IsHandSlot(EquipSlot.RightHand) && EquipmentActionRules.IsHandSlot(EquipSlot.LeftHand)
               && !EquipmentActionRules.IsHandSlot(EquipSlot.Armor) && !EquipmentActionRules.IsHandSlot(EquipSlot.Neck),
            "Only the hand slots change in combat; armor and worn slots are locked (ITM-095)");
        Assert(EquipmentActionRules.WornSlotLockedReason(EquipSlot.Armor, null).Contains("Table 7-7"),
            "The armor lock names PHB Table 7-7");
    }

    /// <summary>
    /// Delay (combat basics step 15, CMB-029; PHB p.160, D2): New over DelayActionExecutor, no action and no provocation,
    /// aimed at a creature (the one to act after), its PC follow-up EndTurn (the delayer takes no action now); the
    /// pre-check refuses a missing context and no actor, and DelayRules refuses no actor and no creature to act after.
    /// Ready (combat basics step 16, CMB-029; PHB p.160): New over ReadyActionExecutor, a standard action with no
    /// provocation, its PC follow-up ShowChoices; since step 17 (the PC panel and the AI's choice built) it cites CMB-322
    /// (the readied kinds and trigger points not built); its pre-check
    /// refuses a missing context, no actor and a context with no readied action named.
    /// </summary>
    private static void TestDelayEntry()
    {
        ActionDefinition d = ActionCatalog.Get(ActionIds.Delay);
        Assert(d != null && d.Status == ImplStatus.New && d.Executor is DelayActionExecutor && d.UiAfter == ActionUiAfter.EndTurn
               && d.Cost == ActionCostType.NotAnAction && d.Provokes == ProvokeRule.No && d.Target == ActionTargetKind.Creature
               && (d.IssueIds == null || d.IssueIds.Length == 0),
            "Delay is New over DelayActionExecutor: no action, no provocation, aimed at the creature to act after, ending the turn (PHB p.160)",
            d != null ? d.ToString() : "null");
        if (d != null && d.Executor != null)
        {
            Assert(!d.Executor.CanExecute(null).Ok, "delay: the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, "delay: the pre-check refuses a context with no actor");
        }
        Assert(!DelayRules.StartRefusal(null, null).Ok && !DelayRules.TargetRefusal(null, null, null).Ok,
            "DelayRules refuses no actor and no creature to act after");
        ActionDefinition ready = ActionCatalog.Get(ActionIds.Ready);
        Assert(ready != null && ready.Status == ImplStatus.New && ready.Executor is ReadyActionExecutor && ready.UiAfter == ActionUiAfter.ShowChoices
               && ready.Cost == ActionCostType.Standard && ready.Provokes == ProvokeRule.No
               && ready.IssueIds != null && Array.IndexOf(ready.IssueIds, "CMB-322") >= 0,
            "Ready is New over ReadyActionExecutor: a standard action, no provocation, the choices after it; CMB-322 keeps the readied kinds and trigger points not built (PHB p.160)",
            ready != null ? ready.ToString() : "null");
        if (ready != null && ready.Executor != null)
        {
            Assert(!ready.Executor.CanExecute(null).Ok, "ready: the pre-check refuses a missing context");
            Assert(!ready.Executor.CanExecute(new ActionContext { Definition = ready }).Ok, "ready: the pre-check refuses a context with no actor");
        }
        Assert(!ReadyRules.StartRefusal(null, null).Ok && !ReadyRules.TemplateRefusal(null, null).Ok,
            "ReadyRules refuses no actor and no readied action");

        // Start/Complete Full-Round Action (combat basics step 22, CMB-278; PHB p.142): New over
        // StartFullRoundActionExecutor, a standard action with no provocation (the action provokes where it is completed,
        // delegated RAW reading 2026-12-20), the choices after it; CMB-278 keeps the item uses and the rest not built.
        ActionDefinition start = ActionCatalog.Get(ActionIds.StartFullRound);
        Assert(start != null && start.Status == ImplStatus.New && start.Executor is StartFullRoundActionExecutor && start.UiAfter == ActionUiAfter.ShowChoices
               && start.Cost == ActionCostType.Standard && start.Provokes == ProvokeRule.No && start.Category == ActionCategory.TurnOrder
               && start.IssueIds != null && Array.IndexOf(start.IssueIds, "CMB-278") >= 0,
            "Start Full-Round is New over StartFullRoundActionExecutor: a standard action, no provocation, the choices after it (PHB p.142)",
            start != null ? start.ToString() : "null");
        if (start != null && start.Executor != null)
        {
            Assert(!start.Executor.CanExecute(null).Ok, "start-full-round: the pre-check refuses a missing context");
            Assert(!start.Executor.CanExecute(new ActionContext { Definition = start }).Ok, "start-full-round: the pre-check refuses a context with no actor");
        }
        Assert(!StartedFullRoundRules.ActorRefusal(null, null).Ok && !StartedFullRoundRules.TemplateRefusal(null, null).Ok
               && StartedFullRoundRules.Candidates(null).Count == 0 && StartedFullRoundRules.FromVariant(null, "reload", null, null) == null,
            "StartedFullRoundRules refuses no actor and no template, and lists nothing for no actor");
        Assert(StartedFullRoundRules.FromVariant(null, "full-attack", null, null) == null
               && StartedFullRoundRules.VariantOf(StartedFullRoundKind.Reload) == "reload"
               && StartedFullRoundRules.VariantOf(StartedFullRoundKind.CoupDeGrace) == "coup-de-grace"
               && StartedFullRoundRules.VariantOf(StartedFullRoundKind.CastSpell) == "cast",
            "StartedFullRoundRules names three kinds only: never a full attack, charge, run or withdraw (PHB p.142)");
    }

    /// <summary>
    /// Spring Attack and Shot on the Run (combat basics step 18, CMB-023; PHB p.100): New entries over
    /// MoveAttackMoveActionExecutor, the attack action with a move (FullRound in the catalog: both actions unspent), shown
    /// only to a creature with the feat; the rule's gates (the feat, heavy armor for Spring Attack, the 5-ft legs) and
    /// Spring Attack's suppression of the target's attack of opportunity.
    /// </summary>
    private static void TestMoveAttackMoveEntries()
    {
        ActionDefinition spring = ActionCatalog.Get(ActionIds.SpringAttack);
        ActionDefinition shot = ActionCatalog.Get(ActionIds.ShotOnTheRun);
        Assert(spring != null && spring.Status == ImplStatus.New && spring.Executor is MoveAttackMoveActionExecutor se && se.Kind == MoveAttackMoveKind.SpringAttack
               && spring.Cost == ActionCostType.FullRound && spring.Provokes == ProvokeRule.ByMovement && spring.Target == ActionTargetKind.Creature
               && spring.UiAfter == ActionUiAfter.AttackDelay && (spring.IssueIds == null || spring.IssueIds.Length == 0),
            "Spring Attack is New over MoveAttackMoveActionExecutor: the attack action and a move, provoking by movement (PHB p.100)",
            spring != null ? spring.ToString() : "null");
        Assert(shot != null && shot.Status == ImplStatus.New && shot.Executor is MoveAttackMoveActionExecutor sh && sh.Kind == MoveAttackMoveKind.ShotOnTheRun
               && shot.Cost == ActionCostType.FullRound && shot.Provokes == ProvokeRule.ByMovement,
            "Shot on the Run is New over MoveAttackMoveActionExecutor (PHB p.100)", shot != null ? shot.ToString() : "null");
        foreach (ActionDefinition d in new[] { spring, shot })
        {
            if (d == null || d.Executor == null)
                continue;
            // The split move's attack is an attack: no Retreat or Escape role, so ActorActionSet.CompulsionFilter refuses it
            // to a frightened or turned creature on a chosen flight (PHB p.309, p.159; D15; step 18 review).
            Assert((d.Roles & ActionRoles.Attack) != 0 && (d.Roles & (ActionRoles.Retreat | ActionRoles.Escape)) == 0,
                d.Id + ": an Attack entry with no Retreat or Escape role (refused on a chosen flight)", d.Roles.ToString());
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }
        Assert(MoveAttackMoveRules.MinimumLegSquares(MoveAttackMoveKind.SpringAttack) == 1 && MoveAttackMoveRules.MinimumLegSquares(MoveAttackMoveKind.ShotOnTheRun) == 0,
            "Spring Attack moves at least 5 ft before and after the attack; Shot on the Run has no minimum (PHB p.100)");
        Assert(!MoveAttackMoveRules.StartRefusal(null, MoveAttackMoveKind.SpringAttack).Ok && !MoveAttackMoveRules.SuppressesAttackOfOpportunity(null, null),
            "The rules refuse no actor and suppress nothing without one");

        var goA = new GameObject("ActionCatalogTest_Springer");
        var goB = new GameObject("ActionCatalogTest_SpringTarget");
        try
        {
            var springer = goA.AddComponent<CharacterController>();
            var target = goB.AddComponent<CharacterController>();
            springer.Stats = MoveAttackMoveFighter("ACT_Springer", 4);
            target.Stats = MoveAttackMoveFighter("ACT_Target", 1);
            Legality noFeat = MoveAttackMoveRules.StartRefusal(springer, MoveAttackMoveKind.SpringAttack);
            Assert(!noFeat.Ok && noFeat.Bar == LegalityBar.Resource, "Without the feat Spring Attack is refused on the Resource bar", noFeat.ToString());
            springer.Stats.AddFeat("Dodge");
            springer.Stats.AddFeat("Mobility");
            springer.Stats.AddFeat(MoveAttackMoveRules.SpringAttackFeat);
            Assert(MoveAttackMoveRules.HasFeat(springer, MoveAttackMoveKind.SpringAttack) && !MoveAttackMoveRules.HasFeat(springer, MoveAttackMoveKind.ShotOnTheRun),
                "Spring Attack with Dodge, Mobility and BAB +4 is usable; Shot on the Run is not (no feat, no Point Blank Shot)");
            springer.Stats.DEX = 12;
            Legality lowDex = MoveAttackMoveRules.StartRefusal(springer, MoveAttackMoveKind.SpringAttack);
            Assert(!lowDex.Ok && lowDex.Bar == LegalityBar.Resource && lowDex.Reason.Contains("Dexterity 13"),
                "Below Dex 13 (its prerequisite lost, PHB p.87, p.100) Spring Attack is refused on the Resource bar", lowDex.ToString());
            springer.Stats.DEX = 13;
#pragma warning disable CS0618 // the string overload of CloneItem (the norm, CLAUDE.md)
            springer.Stats.EquippedArmorItem = ItemDatabase.CloneItem(DND35e.Identifiers.ItemIDs.FULL_PLATE);
#pragma warning restore CS0618
            Legality heavy = MoveAttackMoveRules.StartRefusal(springer, MoveAttackMoveKind.SpringAttack);
            Assert(MoveAttackMoveRules.WearsHeavyArmor(springer) && !heavy.Ok && heavy.Bar == LegalityBar.Equipment && heavy.Reason.Contains("heavy armor"),
                "Spring Attack is barred in heavy armor (PHB p.100)", heavy.ToString());
            springer.Stats.EquippedArmorItem = null;
            Assert(!MoveAttackMoveRules.WearsHeavyArmor(springer), "No armor is not heavy armor");

            Assert(!MoveAttackMoveRules.SuppressesAttackOfOpportunity(target, springer), "No suppression before a Spring Attack starts");
            MoveAttackMoveRules.BeginSuppression(springer, MoveAttackMoveKind.ShotOnTheRun, target);
            Assert(!MoveAttackMoveRules.SuppressesAttackOfOpportunity(target, springer), "Shot on the Run suppresses no attack of opportunity (PHB p.100 has no such clause)");
            MoveAttackMoveRules.BeginSuppression(springer, MoveAttackMoveKind.SpringAttack, target);
            Assert(MoveAttackMoveRules.SuppressesAttackOfOpportunity(target, springer) && !MoveAttackMoveRules.SuppressesAttackOfOpportunity(springer, target),
                "Spring Attack suppresses only its target's attack of opportunity against the mover (PHB p.100)");
            MoveAttackMoveRules.EndSuppression(springer);
            Assert(!MoveAttackMoveRules.SuppressesAttackOfOpportunity(target, springer) && springer.Stats.SpringAttackTarget == null,
                "The suppression ends with the Spring Attack");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(goA);
            UnityEngine.Object.DestroyImmediate(goB);
        }
    }

    /// <summary>
    /// Whirlwind Attack, Manyshot and Stunning Fist (combat basics step 19, CMB-022; PHB p.102, p.97, p.101): New entries
    /// over their executors, shown only to a creature with the feat; the pure rules (Manyshot's arrows and penalty, the
    /// Stunning Fist DC and unarmed test) and the refusals without an actor.
    /// </summary>
    private static void TestFeatAttackEntries()
    {
        ActionDefinition whirl = ActionCatalog.Get(ActionIds.WhirlwindAttack);
        ActionDefinition many = ActionCatalog.Get(ActionIds.Manyshot);
        ActionDefinition fist = ActionCatalog.Get(ActionIds.StunningFist);
        Assert(whirl != null && whirl.Status == ImplStatus.New && whirl.Executor is WhirlwindAttackActionExecutor
               && whirl.Cost == ActionCostType.FullRound && whirl.Target == ActionTargetKind.None && whirl.UiAfter == ActionUiAfter.AttackDelay
               && (whirl.Roles & ActionRoles.Attack) != 0,
            "Whirlwind Attack is New over WhirlwindAttackActionExecutor: a full attack with no target named (PHB p.102)", whirl != null ? whirl.ToString() : "null");
        Assert(many != null && many.Status == ImplStatus.New && many.Executor is ManyshotActionExecutor
               && many.Cost == ActionCostType.Standard && many.Provokes == ProvokeRule.Yes && many.Target == ActionTargetKind.Creature,
            "Manyshot is New over ManyshotActionExecutor: a standard action, a ranged attack that provokes (PHB p.97, Table 8-2)", many != null ? many.ToString() : "null");
        Assert(fist != null && fist.Status == ImplStatus.New && fist.Executor is StunningFistActionExecutor
               && fist.Cost == ActionCostType.Free && fist.Provokes == ProvokeRule.No && fist.Target == ActionTargetKind.Self && fist.UiAfter == ActionUiAfter.ShowChoices,
            "Stunning Fist is New over StunningFistActionExecutor: a free declaration before the attack (PHB p.101)", fist != null ? fist.ToString() : "null");
        foreach (ActionDefinition d in new[] { whirl, many, fist })
        {
            if (d == null || d.Executor == null)
                continue;
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }
        Assert(ManyshotRules.ArrowCount(6) == 2 && ManyshotRules.ArrowCount(11) == 3 && ManyshotRules.ArrowCount(16) == 4 && ManyshotRules.ArrowCount(5) == 0,
            "Manyshot: two arrows at BAB +6, three at +11, four at +16, none below +6 (PHB p.97)");
        Assert(ManyshotRules.Penalty(2) == -4 && ManyshotRules.Penalty(3) == -6 && ManyshotRules.Penalty(4) == -8,
            "Manyshot: -4 for two arrows, -2 more for each further arrow (PHB p.97)");
        Assert(StunningFistRules.IsUnarmedAttack(null, false, false) && !StunningFistRules.IsUnarmedAttack(null, true, false) && !StunningFistRules.IsUnarmedAttack(null, false, true),
            "Stunning Fist: an unarmed strike is an unarmed attack; a natural or ranged attack is not");
        CharacterStats monk = MoveAttackMoveFighter("ACT_Fist", 8);
        monk.WIS = 14;
        Assert(StunningFistRules.Dc(monk) == 10 + monk.GetHitDice() / 2 + 2, "Stunning Fist DC 10 + half the character level + Wisdom modifier (PHB p.101)", StunningFistRules.Dc(monk).ToString());
        Assert(!WhirlwindAttackRules.StartRefusal(null, null).Ok && !ManyshotRules.StartRefusal(null).Ok && !StunningFistRules.DeclareRefusal(null, null).Ok,
            "The feat rules refuse no actor");
    }

    private static CharacterStats MoveAttackMoveFighter(string name, int level)
    {
        var s = new CharacterStats(
            name: name, level: level, characterClass: "Fighter",
            str: 16, dex: 13, con: 14, wis: 10, intelligence: 10, cha: 10,
            bab: level, armorBonus: 0, shieldBonus: 0,
            damageDice: 8, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 8 * level, raceName: "Human");
        s.BaseAttackBonusOverride = level;
        return s;
    }

    /// <summary>
    /// The support and wall entries (batch 13 step 13, D6, CORE-040): aid another (a standard action whose provocation is
    /// the aided action's, Table 8-2 note 2), waking an ally (a standard action, no provocation, PHB p.280) and attacking a
    /// wall (a standard action) are Extracted over their executors, with the PC's attack follow-up as their UiAfter; the
    /// aid's two variants map to its two aids and back; each pre-check refuses an empty context with nothing to act on.
    /// </summary>
    private static void TestSupportAndWallEntries()
    {
        ActionDefinition aid = ActionCatalog.Get(ActionIds.AidAnother);
        ActionDefinition wake = ActionCatalog.Get(ActionIds.WakeAlly);
        ActionDefinition wall = ActionCatalog.Get(ActionIds.AttackWall);
        ActionDefinition firstAid = ActionCatalog.Get(ActionIds.FirstAid);
        Assert(firstAid != null && firstAid.Status == ImplStatus.New && firstAid.Executor is FirstAidActionExecutor
               && firstAid.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(firstAid.UiAfterSeconds, 0.9f)
               && firstAid.Cost == ActionCostType.Standard && firstAid.Provokes == ProvokeRule.Yes && firstAid.Category == ActionCategory.Skill
               && firstAid.Target == ActionTargetKind.Creature && (firstAid.Roles & ActionRoles.Heal) != 0
               && GameManager.FirstAidDc == 15,
            "First aid is New over FirstAidActionExecutor: a standard action that provokes, Heal DC 15 on a creature (PHB p.75-76, Table 8-2; combat basics step 12, CMB-224)",
            firstAid != null ? firstAid.ToString() : "null");
        Assert(aid != null && aid.Status == ImplStatus.Extracted && aid.Executor is AidAnotherActionExecutor
               && aid.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(aid.UiAfterSeconds, 0.9f)
               && aid.Cost == ActionCostType.Standard && aid.Provokes == ProvokeRule.Maybe && aid.Maneuver == SpecialAttackType.AidAnother,
            "Aid another is Extracted over AidAnotherActionExecutor: a standard action that provokes only when the aided action would (D6), the PC's 0.9 s attack follow-up",
            aid != null ? aid.ToString() : "null");
        Assert(wake != null && wake.Status == ImplStatus.Extracted && wake.Executor is WakeAllyActionExecutor
               && wake.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(wake.UiAfterSeconds, 0.9f)
               && wake.Cost == ActionCostType.Standard && wake.Provokes == ProvokeRule.No && wake.Maneuver == SpecialAttackType.WakeSleepingAlly,
            "Waking an ally is Extracted over WakeAllyActionExecutor: a standard action that does not provoke (PHB p.280, D6)",
            wake != null ? wake.ToString() : "null");
        Assert(wall != null && wall.Status == ImplStatus.Extracted && wall.Executor is AttackWallActionExecutor
               && wall.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(wall.UiAfterSeconds, 1.0f)
               && wall.Cost == ActionCostType.Standard && (wall.IssueIds == null || wall.IssueIds.Length == 0),
            "Attacking a wall is Extracted over AttackWallActionExecutor with the PC's 1.0 s attack follow-up and no open issue (CORE-040)",
            wall != null ? wall.ToString() : "null");

        Assert(AidAnotherActionExecutor.AidTypeOf(AidAnotherActionExecutor.OffenseVariant) == GameManager.AidType.Offense
               && AidAnotherActionExecutor.AidTypeOf(AidAnotherActionExecutor.DefenseVariant) == GameManager.AidType.Defense
               && !AidAnotherActionExecutor.AidTypeOf(null).HasValue && !AidAnotherActionExecutor.AidTypeOf("attack").HasValue
               && AidAnotherActionExecutor.VariantOf(GameManager.AidType.Offense) == AidAnotherActionExecutor.OffenseVariant
               && AidAnotherActionExecutor.VariantOf(GameManager.AidType.Defense) == AidAnotherActionExecutor.DefenseVariant,
            "The aid-another variants map to its two aids (+2 attack, +2 AC) and back");

        foreach (ActionDefinition d in new[] { aid, wake, wall, firstAid })
        {
            if (d == null || d.Executor == null)
                continue;
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }

        // The grapple bar (PHB p.156: a grappler takes only the grapple actions, a pinned creature none of these): one
        // shared refusal that all three disabled reasons read, mapped to the Condition bar (batch 13 step 13 review).
        Assert(SupportLegality.FromReason("grappling").Bar == LegalityBar.Condition && SupportLegality.FromReason("pinned").Bar == LegalityBar.Condition
               && SupportLegality.FromReason("no standard action left").Bar == LegalityBar.Action && SupportLegality.FromReason(null).Ok
               && GameManager.IsGrappleBarReason("grappling") && GameManager.IsGrappleBarReason("pinned") && !GameManager.IsGrappleBarReason("no ally")
               && GameManager.GetSupportActionGrappleRefusal(null) == null,
            "The support and wall entries map grappling and pinned to the Condition bar and the spent action to the Action bar (PHB p.156)");
        string cores = StripComments(Path.Combine(Application.dataPath, "Scripts/Combat/Actions/Executors/GameManager.ActionCores.cs"));
        foreach (string method in new[] { "GetAidAnotherDisabledReason", "GetWakeAllyDisabledReason", "GetAttackWallDisabledReason", "GetFirstAidDisabledReason" })
        {
            int at = cores.IndexOf("internal string " + method + "(", StringComparison.Ordinal);
            int next = at >= 0 ? cores.IndexOf("internal ", at + 20, StringComparison.Ordinal) : -1;
            string body = at >= 0 ? cores.Substring(at, (next > at ? next : cores.Length) - at) : "";
            Assert(body.Contains("GetSupportActionGrappleRefusal(actor)"), method + " refuses a grappling or pinned actor (GetSupportActionGrappleRefusal; PHB p.156)");
        }
    }

    /// <summary>
    /// The monster-ability entries (batch 13 step 18, D11): status, costs, UiAfter, the AoO rule and their start gates on
    /// a bare controller (the once-per-round spittle, the standard-action breath, the shared actor bars: nauseated,
    /// no further action, grappling; review), engulf's target gate (Large or smaller, adjacent space to space) and the
    /// breath's availability (not a once-per-round reaction).
    /// </summary>
    private static void TestMonsterAbilityEntries()
    {
        ActionDefinition breath = ActionCatalog.Get(ActionIds.BreathWeapon);
        ActionDefinition spittle = ActionCatalog.Get(ActionIds.Spittle);
        ActionDefinition engulf = ActionCatalog.Get(ActionIds.Engulf);
        ActionDefinition ranged = ActionCatalog.Get(ActionIds.RangedSpecial);
        Assert(breath != null && breath.Status == ImplStatus.Extracted && breath.Executor is BreathWeaponActionExecutor
               && breath.Cost == ActionCostType.Standard && breath.Provokes == ProvokeRule.No
               && breath.UiAfter == ActionUiAfter.AttackDelay && breath.Target == ActionTargetKind.Creature,
            "The breath weapon is Extracted: a standard action that does not provoke (MM p.69, p.306, p.315; PHB p.141; D11)",
            breath != null ? breath.ToString() : "null");
        Assert(spittle != null && spittle.Status == ImplStatus.Extracted && spittle.Executor is RangedSpecialActionExecutor
               && spittle.Cost == ActionCostType.Free && spittle.UiAfter == ActionUiAfter.ShowChoices && spittle.Provokes == ProvokeRule.No,
            "The spittle is Extracted: a free action that does not provoke (MM p.126; PHB p.141 Table 8-2, Ex; D11)", spittle != null ? spittle.ToString() : "null");
        Assert(engulf != null && engulf.Status == ImplStatus.Extracted && engulf.Executor is EngulfActionExecutor && engulf.Cost == ActionCostType.Standard,
            "Engulf is Extracted: a standard action (MM p.202; D11)", engulf != null ? engulf.ToString() : "null");
        Assert(ranged != null && ranged.Status == ImplStatus.Extracted && ranged.Executor is RangedSpecialActionExecutor && ranged.Cost == ActionCostType.Standard
               && ranged.Provokes == ProvokeRule.No,
            "The ranged special is Extracted: a standard action that does not provoke (MM p.315; PHB p.141; D11)", ranged != null ? ranged.ToString() : "null");
        foreach (ActionDefinition d in ActionCatalog.All)
            Assert(d.Status != ImplStatus.AiOnly, d.Id + " is not AI-only (batch 13 step 18 shared the last ones)");

        foreach (ActionDefinition d in new[] { breath, spittle, engulf, ranged })
        {
            if (d == null || d.Executor == null)
                continue;
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }
        if (breath == null || spittle == null || engulf == null || ranged == null)
            return;

        var go = new GameObject("ActionCatalogTest_Breather");
        try
        {
            var c = go.AddComponent<CharacterController>();
            c.Stats = new CharacterStats(
                name: "ACT_Breather", level: 1, characterClass: "Warrior",
                str: 12, dex: 12, con: 12, wis: 10, intelligence: 10, cha: 10,
                bab: 1, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 8, raceName: "Human");
            c.Stats.EnsureMulticlassDataInitialized();
            c.Stats.CurrentHP = c.Stats.TotalMaxHP;
            c.ConfigureBreathWeapon(new BreathWeaponDefinition { DamageCount = 2, DamageDice = 6, RechargeDice = "1d4", RangeFeet = 15 });
            c.ConfigureRangedSpecialAttack(new RangedSpecialAttackDefinition { Name = "Spittle", RangeFeet = 30, IsFreeAction = true });
            c.Actions.Reset();

            Assert(breath.IsAvailableTo(c) && spittle.IsAvailableTo(c) && !ranged.IsAvailableTo(c) && !engulf.IsAvailableTo(c),
                "AvailableTo lists the breath and the spittle for a creature with their data, not engulf or a standard-action ranged special");
            Assert(breath.Executor.CanStart(c).Ok, "A ready breath with a standard action left can start");
            Assert(spittle.Executor.CanStart(c).Ok, "The spittle can start while unused this round");

            c.Actions.UseStandardAction();
            Legality noStandard = breath.Executor.CanStart(c);
            Assert(!noStandard.Ok && noStandard.Bar == LegalityBar.Action, "With the standard action spent the breath is refused on the Action bar (MM p.69; AI-040)",
                noStandard.Bar + " " + noStandard.Reason);
            Assert(spittle.Executor.CanStart(c).Ok, "The spittle, a free action, still starts with the standard action spent (MM p.126)");

            c.SetFreeRangedSpecialUsedThisRound(true);
            Legality second = spittle.Executor.CanStart(c);
            Assert(!second.Ok && second.Bar == LegalityBar.Resource, "A second spittle in the round is refused on the Resource bar (MM p.126; D11)",
                second.Bar + " " + second.Reason);
            c.ClearOncePerRoundFlags();
            Assert(spittle.Executor.CanStart(c).Ok && !c.FreeRangedSpecialUsedThisRound, "The turn start's once-per-round reset makes the spittle available again");

            // The shared actor bars (review): a nauseated creature (a move action only, PHB p.311: unable to attack) and one
            // with no further action this turn take no monster ability, the free spittle included.
            c.Actions.Reset();
            c.Actions.MoveActionOnly = true;
            Legality nauseatedSpit = spittle.Executor.CanStart(c);
            Legality nauseatedBreath = breath.Executor.CanStart(c);
            Assert(!nauseatedSpit.Ok && nauseatedSpit.Bar == LegalityBar.Condition && !nauseatedBreath.Ok && nauseatedBreath.Bar == LegalityBar.Condition,
                "A nauseated creature (a move action only) can neither spit nor breathe: the Condition bar (PHB p.311)",
                nauseatedSpit.Bar + " " + nauseatedSpit.Reason + " / " + nauseatedBreath.Bar + " " + nauseatedBreath.Reason);
            c.Actions.Reset();
            c.Actions.NoFurtherActions = true;
            Legality spentSpit = spittle.Executor.CanStart(c);
            Assert(!spentSpit.Ok && spentSpit.Bar == LegalityBar.Condition, "With no further action this turn the spittle is refused (PHB p.145)",
                spentSpit.Bar + " " + spentSpit.Reason);
            c.Actions.Reset();
            Assert(spittle.Executor.CanStart(c).Ok && breath.Executor.CanStart(c).Ok, "A fresh turn's economy lets both start again");

            Assert(c.UseBreathWeapon() != null && c.BreathWeaponCooldownRemaining >= 1, "A breath starts its 1d4-round recharge (MM p.69)");
            Legality recharging = breath.Executor.CanStart(c);
            Assert(!recharging.Ok && recharging.Bar == LegalityBar.Resource, "A recharging breath is refused on the Resource bar", recharging.Bar + " " + recharging.Reason);

            // A once-per-round breath (the bombardier beetle's acid spray, a reaction: batch 12 D1) is not an action entry.
            c.ConfigureBreathWeapon(new BreathWeaponDefinition { DamageCount = 1, DamageDice = 4, RangeFeet = 10, OncePerRound = true });
            Assert(!breath.IsAvailableTo(c), "A once-per-round breath (the acid spray reaction) is not listed as the breath entry");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }

        // Engulf's target gate (MM p.202; review): a Large engulfer reaches a creature next to any square of its space, and
        // a creature larger than Large is refused on the Target bar.
        var cubeGo = new GameObject("ActionCatalogTest_Cube");
        var preyGo = new GameObject("ActionCatalogTest_Prey");
        try
        {
            CharacterController cube = BareController(cubeGo, "ACT_Cube");
            CharacterController prey = BareController(preyGo, "ACT_Prey");
            cube.Stats.CurrentSizeCategory = SizeCategory.Large;
            cube.GridPosition = new Vector2Int(0, 0);           // the space (0..1, 0..1)
            prey.GridPosition = new Vector2Int(2, 1);           // next to (1, 1), two squares from the anchor
            Assert(EngulfActionExecutor.TargetRefusal(cube, prey).Ok && EngulfActionExecutor.IsAdjacent(cube, prey),
                "A creature next to a Large engulfer's far square is adjacent (space to space)", EngulfActionExecutor.TargetRefusal(cube, prey).Reason);
            prey.GridPosition = new Vector2Int(3, 1);
            Legality far = EngulfActionExecutor.TargetRefusal(cube, prey);
            Assert(!far.Ok && far.Bar == LegalityBar.Reach, "A creature two squares from the engulfer's space is not adjacent", far.Bar + " " + far.Reason);
            prey.GridPosition = new Vector2Int(2, 1);
            prey.Stats.CurrentSizeCategory = SizeCategory.Huge;
            Legality huge = EngulfActionExecutor.TargetRefusal(cube, prey);
            Assert(!huge.Ok && huge.Bar == LegalityBar.Target, "A Huge creature cannot be engulfed (MM p.202: Large or smaller)", huge.Bar + " " + huge.Reason);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cubeGo);
            UnityEngine.Object.DestroyImmediate(preyGo);
        }

        // Each executor's start gate takes the shared actor bars, whose grapple bar is the support entries' (PHB p.156).
        string monsterSrc = StripComments(Path.Combine(Application.dataPath, "Scripts/Combat/Actions/Executors/MonsterAbilityExecutors.cs"));
        int bars = 0;
        for (int at = monsterSrc.IndexOf("MonsterAbilityRules.ActorRefusal(actor", StringComparison.Ordinal); at >= 0;
             at = monsterSrc.IndexOf("MonsterAbilityRules.ActorRefusal(actor", at + 1, StringComparison.Ordinal))
            bars++;
        // Four since batch 16 step 13: the active gaze's start gate shares the bars; five since step 18, the sonic attack's.
        Assert(bars == 5 && monsterSrc.Contains("GameManager.GetSupportActionGrappleRefusal(actor)"),
            "The breath, ranged special, engulf, active gaze and sonic attack start gates refuse a grappling or pinned actor (GetSupportActionGrappleRefusal; PHB p.156)", bars + " start gates");
    }

    /// <summary>A bare living controller for the monster-ability target tests.</summary>
    private static CharacterController BareController(GameObject go, string name)
    {
        var c = go.AddComponent<CharacterController>();
        c.Stats = new CharacterStats(
            name: name, level: 1, characterClass: "Warrior",
            str: 12, dex: 12, con: 12, wis: 10, intelligence: 10, cha: 10,
            bab: 1, armorBonus: 0, shieldBonus: 0,
            damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 8, raceName: "Human");
        c.Stats.EnsureMulticlassDataInitialized();
        c.Stats.CurrentHP = c.Stats.TotalMaxHP;
        return c;
    }

    /// <summary>
    /// The class-ability entries (batch 13 step 16, D9, D10, AI-054): turn undead, rage and the domain powers are Extracted
    /// over their executors (no PC-only entry is left), with the PC follow-ups the buttons had; rage takes no action and
    /// only on the barbarian's own turn; a domain power's action is its own (a standard action for the touch and the
    /// turnings); Table 8-9's turning limits; the turning refusals' bars; each pre-check refuses an empty context.
    /// </summary>

    private static void TestClassAbilityEntries()
    {
        ActionDefinition turn = ActionCatalog.Get(ActionIds.TurnUndead);
        ActionDefinition rage = ActionCatalog.Get(ActionIds.Rage);
        ActionDefinition domain = ActionCatalog.Get(ActionIds.DomainPower);
        Assert(turn != null && turn.Status == ImplStatus.Extracted && turn.Executor is TurnUndeadActionExecutor
               && turn.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(turn.UiAfterSeconds, 0.9f)
               && turn.Cost == ActionCostType.Standard && turn.Provokes == ProvokeRule.No && (turn.IssueIds == null || turn.IssueIds.Length == 0),
            "Turn undead is Extracted over TurnUndeadActionExecutor: a standard action that does not provoke (PHB p.159, D9)",
            turn != null ? turn.ToString() : "null");
        Assert(rage != null && rage.Status == ImplStatus.Extracted && rage.Executor is RageActionExecutor
               && rage.UiAfter == ActionUiAfter.ShowChoices && rage.Cost == ActionCostType.Free && rage.Provokes == ProvokeRule.No,
            "Rage is Extracted over RageActionExecutor and takes no action (PHB p.25, D10)", rage != null ? rage.ToString() : "null");
        Assert(domain != null && domain.Status == ImplStatus.Extracted && domain.Executor is DomainPowerActionExecutor
               && domain.UiAfter == ActionUiAfter.AttackDelay && Mathf.Approximately(domain.UiAfterSeconds, 0.6f),
            "The domain powers are Extracted over DomainPowerActionExecutor", domain != null ? domain.ToString() : "null");

        foreach (ActionDefinition d in ActionCatalog.All)
            Assert(d.Status != ImplStatus.PcOnly, d.Id + " is not PC-only (batch 13 step 16 extracted the last ones)");

        Assert(DomainPowerActionExecutor.CostOf("Death") == ActionCostType.Standard && DomainPowerActionExecutor.CostOf("Sun") == ActionCostType.Standard
               && DomainPowerActionExecutor.CostOf("Plant") == ActionCostType.Standard && DomainPowerActionExecutor.CostOf("Fire") == ActionCostType.Standard
               && DomainPowerActionExecutor.CostOf("Strength") == ActionCostType.Free && DomainPowerActionExecutor.CostOf("Luck") == ActionCostType.Free,
            "A domain power costs the action it takes: the touch and the turnings a standard action, the others none");
        var sunCtx = new ActionContext { Definition = domain, Variant = DomainPowerActionExecutor.SunVariant };
        var strengthCtx = new ActionContext { Definition = domain, Variant = "Strength" };
        Assert(domain != null && domain.CostFor(null, sunCtx) == ActionCostType.Standard && domain.CostFor(null, strengthCtx) == ActionCostType.Free,
            "The domain-power entry's cost follows the context's domain");

        // Table 8-9 (PHB p.159): a check of 0 or less affects level - 4, 13-15 level + 1, 22 or more level + 4.
        Assert(GameManager.ComputeTurnUndeadMaxHitDice(0, 5) == 1 && GameManager.ComputeTurnUndeadMaxHitDice(10, 5) == 5
               && GameManager.ComputeTurnUndeadMaxHitDice(13, 5) == 6 && GameManager.ComputeTurnUndeadMaxHitDice(22, 5) == 9
               && GameManager.ComputeTurnUndeadMaxHitDice(19, 1) == 4,
            "Table 8-9 gives the most Hit Dice a turning check affects (PHB p.159; the 1st-level cleric's 19 turns 4 HD)");

        Assert(GameManager.TurnUndeadRefusalBar("Standard action used") == LegalityBar.Action
               && GameManager.TurnUndeadRefusalBar("Grappling (not a grapple action, PHB p.156)") == LegalityBar.Condition
               && GameManager.TurnUndeadRefusalBar("No attempts left") == LegalityBar.Resource
               && GameManager.TurnUndeadRefusalBar("Paladin level 4 required") == LegalityBar.Other,
            "The turning refusals map to the Action, Condition, Resource and Other bars");

        foreach (ActionDefinition d in new[] { turn, rage, domain })
        {
            if (d == null || d.Executor == null)
                continue;
            Assert(!d.Executor.CanExecute(null).Ok, d.Id + ": the pre-check refuses a missing context");
            Assert(!d.Executor.CanExecute(new ActionContext { Definition = d }).Ok, d.Id + ": the pre-check refuses a context with no actor");
        }

        // Rage only on the barbarian's own turn (PHB p.25): a barbarian who is not the current turn's creature is refused.
        var go = new GameObject("ActionCatalogTest_Barbarian");
        try
        {
            var barb = go.AddComponent<CharacterController>();
            barb.Stats = new CharacterStats(
                name: "ACT_Barbarian", level: 1, characterClass: "Barbarian",
                str: 16, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 10,
                bab: 1, armorBonus: 0, shieldBonus: 0,
                damageDice: 12, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 12, raceName: "Human");
            barb.Stats.EnsureMulticlassDataInitialized();
            string refusal = RageActionExecutor.RefusalOf(barb, out LegalityBar bar);
            Assert(refusal != null && refusal.Contains("own turn") && bar == LegalityBar.Action,
                "A barbarian may not rage outside its own turn (PHB p.25)", refusal ?? "allowed");
            barb.Stats.RagesUsedToday = barb.Stats.MaxRagesPerDay;
            Assert(RageActionExecutor.RefusalOf(barb, out LegalityBar usedBar) == "no rages left today" && usedBar == LegalityBar.Resource,
                "A barbarian with no rage left today is refused on the Resource bar");
            Assert(!barb.Stats.IsRaging, "The legality checks rage nothing");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static void Run(Action test)
    {
        try
        {
            test();
        }
        catch (Exception ex)
        {
            Assert(false, $"{test.Method.Name} threw {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static List<string> AllIdConstants()
    {
        var ids = new List<string>();
        foreach (FieldInfo f in typeof(ActionIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            if (f.IsLiteral && f.FieldType == typeof(string))
                ids.Add((string)f.GetRawConstantValue());
        return ids;
    }

    private static void TestOneEntryPerId()
    {
        List<string> ids = AllIdConstants();
        Assert(ids.Count >= 40, "ActionIds has the catalog's constants", ids.Count.ToString());
        Assert(new HashSet<string>(ids).Count == ids.Count, "Every ActionIds constant is distinct");

        var seen = new Dictionary<string, int>();
        foreach (ActionDefinition d in ActionCatalog.All)
            seen[d.Id] = seen.TryGetValue(d.Id, out int n) ? n + 1 : 1;

        var missing = new List<string>();
        var doubled = new List<string>();
        foreach (string id in ids)
        {
            if (!seen.TryGetValue(id, out int n))
                missing.Add(id);
            else if (n > 1)
                doubled.Add(id);
        }
        Assert(missing.Count == 0, "Every ActionIds constant has an entry", string.Join(", ", missing));
        Assert(doubled.Count == 0, "No ActionIds constant has two entries", string.Join(", ", doubled));

        var stray = new List<string>();
        var idSet = new HashSet<string>(ids);
        foreach (ActionDefinition d in ActionCatalog.All)
            if (!idSet.Contains(d.Id))
                stray.Add(d.Id);
        Assert(stray.Count == 0, "Every entry's id is an ActionIds constant", string.Join(", ", stray));
        Assert(ActionCatalog.All.Count == ids.Count, "The catalog has exactly one entry per constant", ActionCatalog.All.Count + " vs " + ids.Count);
    }

    private static void TestEveryEntryComplete()
    {
        var bad = new List<string>();
        foreach (ActionDefinition d in ActionCatalog.All)
        {
            if (string.IsNullOrWhiteSpace(d.Name)) bad.Add(d.Id + ": no name");
            if (!Enum.IsDefined(typeof(ActionCostType), d.Cost)) bad.Add(d.Id + ": cost");
            if (!Enum.IsDefined(typeof(ProvokeRule), d.Provokes)) bad.Add(d.Id + ": provocation");
            if (string.IsNullOrWhiteSpace(d.RulesRef)) bad.Add(d.Id + ": no RulesRef");
            else if (!(d.RulesRef.Contains("PHB") || d.RulesRef.Contains("DMG") || d.RulesRef.Contains("MM"))) bad.Add(d.Id + ": RulesRef names no book");
            if (d.IssueIds == null) bad.Add(d.Id + ": null IssueIds");
            // EndTurn with no seconds ends the turn at once (EndActivePCTurn; the Delay entry, combat basics step 15): with seconds it
            // ends it only when nothing is left (DelayedEndActivePCTurn), else returns the choices.
            if (d.UiAfter == ActionUiAfter.AttackDelay && d.UiAfterSeconds <= 0f) bad.Add(d.Id + ": UiAfter without seconds");
        }
        Assert(bad.Count == 0, "Every entry has a name, a cost, a provocation and a RulesRef that names a book", string.Join("; ", bad));
    }

    private static void TestStatusAndExecutors()
    {
        var bad = new List<string>();
        foreach (ActionDefinition d in ActionCatalog.All)
        {
            bool built = d.Status == ImplStatus.Delegating || d.Status == ImplStatus.Extracted || d.Status == ImplStatus.New;
            if (built && d.Executor == null) bad.Add(d.Id + ": " + d.Status + " without an executor");
            // An AiOnly entry may wrap the AI's own core (none is left since batch 13 step 18 shared the monster specials).
            if (!built && d.Executor != null && d.Status != ImplStatus.AiOnly) bad.Add(d.Id + ": " + d.Status + " with an executor");
            if (!built && (d.IssueIds == null || d.IssueIds.Length == 0)) bad.Add(d.Id + ": " + d.Status + " with no issue");
            if (d.IssueIds != null)
                foreach (string issue in d.IssueIds)
                    if (string.IsNullOrEmpty(issue) || !System.Text.RegularExpressions.Regex.IsMatch(issue, @"^[A-Z]+-\d{3}$"))
                        bad.Add(d.Id + ": issue id '" + issue + "'");
        }
        Assert(bad.Count == 0, "Built entries have an executor; unbuilt ones have none and name their issue", string.Join("; ", bad));
    }

    // id, cost, provocation, status, issues ("" for none). Table 8-2 (PHB p.141) realigned; see the class summary.
    private static readonly object[][] Golden =
    {
        new object[] { ActionIds.Attack, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.Delegating, "" },
        new object[] { ActionIds.FullAttack, ActionCostType.FullRound, ProvokeRule.Varies, ImplStatus.Delegating, "" },
        new object[] { ActionIds.FlurryOfBlows, ActionCostType.FullRound, ProvokeRule.Varies, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Charge, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.Delegating, "" },
        new object[] { ActionIds.DeliverHeldCharge, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.AttackWall, ActionCostType.Standard, ProvokeRule.Maybe, ImplStatus.Extracted, "" },
        new object[] { ActionIds.SpringAttack, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.New, "" },
        new object[] { ActionIds.ShotOnTheRun, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.New, "" },
        new object[] { ActionIds.WhirlwindAttack, ActionCostType.FullRound, ProvokeRule.Varies, ImplStatus.New, "" },
        new object[] { ActionIds.Manyshot, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.New, "" },
        new object[] { ActionIds.Trip, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Disarm, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Grapple, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Sunder, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.BullRush, ActionCostType.Standard, ProvokeRule.ByMovement, ImplStatus.Delegating, "" },
        new object[] { ActionIds.BullRushCharge, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Overrun, ActionCostType.Standard, ProvokeRule.ByMovement, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Feint, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.CoupDeGrace, ActionCostType.FullRound, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.AidAnother, ActionCostType.Standard, ProvokeRule.Maybe, ImplStatus.Extracted, "" },
        new object[] { ActionIds.WakeAlly, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.FirstAid, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.New, "" },
        new object[] { ActionIds.Grope, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.New, "" },
        new object[] { ActionIds.LookAgain, ActionCostType.Move, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.TurnUndead, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.TotalDefense, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.GazeStance, ActionCostType.Free, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.CastSpell, ActionCostType.Standard, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.MaintainConcentration, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.DismissSummon, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.DirectSpellEffect, ActionCostType.Move, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.UseItem, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.Extracted, "" },
        new object[] { ActionIds.RetrieveItem, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.New, "" },
        new object[] { ActionIds.Move, ActionCostType.Move, ProvokeRule.ByMovement, ImplStatus.Extracted, "" },
        new object[] { ActionIds.Withdraw, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.Extracted, "" },
        new object[] { ActionIds.FiveFootStep, ActionCostType.NotAnAction, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Run, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.New, "" },
        new object[] { ActionIds.MinimumMove, ActionCostType.FullRound, ProvokeRule.ByMovement, ImplStatus.New, "" },
        new object[] { ActionIds.Crawl, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.Extracted, "" },
        new object[] { ActionIds.StandUp, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.Delegating, "" },
        new object[] { ActionIds.DropProne, ActionCostType.Free, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.LevitateMove, ActionCostType.Move, ProvokeRule.ByMovement, ImplStatus.New, "" },
        new object[] { ActionIds.Smite, ActionCostType.Free, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.StunningFist, ActionCostType.Free, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.LayOnHands, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.WildShape, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Delegating, "" },
        new object[] { ActionIds.BardicMusic, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.Delegating, "" },
        new object[] { ActionIds.Rage, ActionCostType.Free, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.DomainPower, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.Reload, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.Extracted, "" },
        new object[] { ActionIds.DrawWeapon, ActionCostType.Move, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.SheatheWeapon, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.New, "" },
        new object[] { ActionIds.ReadyShield, ActionCostType.Move, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.DonArmor, ActionCostType.FullRound, ProvokeRule.No, ImplStatus.New, "ITM-095" },
        new object[] { ActionIds.PickUpItem, ActionCostType.Move, ProvokeRule.Yes, ImplStatus.Extracted, "" },
        new object[] { ActionIds.DropItem, ActionCostType.Free, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.BreathWeapon, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.Spittle, ActionCostType.Free, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.Engulf, ActionCostType.Standard, ProvokeRule.Varies, ImplStatus.Extracted, "" },
        new object[] { ActionIds.RangedSpecial, ActionCostType.Standard, ProvokeRule.No, ImplStatus.Extracted, "" },
        new object[] { ActionIds.Gaze, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.SonicAttack, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.Ready, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "CMB-322" },
        new object[] { ActionIds.Delay, ActionCostType.NotAnAction, ProvokeRule.No, ImplStatus.New, "" },
        new object[] { ActionIds.StartFullRound, ActionCostType.Standard, ProvokeRule.No, ImplStatus.New, "CMB-278" },
    };

    private static void TestGoldenTable82()
    {
        var covered = new HashSet<string>();
        var bad = new List<string>();
        foreach (object[] row in Golden)
        {
            string id = (string)row[0];
            covered.Add(id);
            ActionDefinition d = ActionCatalog.Get(id);
            if (d == null)
            {
                bad.Add(id + ": no entry");
                continue;
            }
            if (d.Cost != (ActionCostType)row[1]) bad.Add($"{id}: cost {d.Cost}, expected {row[1]}");
            if (d.Provokes != (ProvokeRule)row[2]) bad.Add($"{id}: provokes {d.Provokes}, expected {row[2]}");
            if (d.Status != (ImplStatus)row[3]) bad.Add($"{id}: status {d.Status}, expected {row[3]}");
            string issues = d.IssueIds != null ? string.Join(",", d.IssueIds) : "";
            if (issues != (string)row[4]) bad.Add($"{id}: issues '{issues}', expected '{row[4]}'");
        }
        Assert(bad.Count == 0, "Every entry matches the golden Table 8-2 manifest (cost, provocation, status, issues)", string.Join("; ", bad));

        var uncovered = new List<string>();
        foreach (ActionDefinition d in ActionCatalog.All)
            if (!covered.Contains(d.Id))
                uncovered.Add(d.Id);
        Assert(uncovered.Count == 0, "The golden manifest covers every entry", string.Join(", ", uncovered));
    }

    private static void TestManeuversAgreeWithCostTable()
    {
        var bad = new List<string>();
        foreach (SpecialAttackType type in (SpecialAttackType[])Enum.GetValues(typeof(SpecialAttackType)))
        {
            int count = 0;
            ActionDefinition entry = null;
            foreach (ActionDefinition d in ActionCatalog.All)
                if (d.Maneuver.HasValue && d.Maneuver.Value == type)
                {
                    count++;
                    entry = d;
                }
            if (count != 1)
            {
                bad.Add(type + ": " + count + " entries");
                continue;
            }
            ManeuverCost cost = ManeuverActionCost.For(type, null);
            if (entry.Cost != cost.Action) bad.Add($"{type}: catalog {entry.Cost}, ManeuverActionCost {cost.Action}");
            if (entry.SubstitutesForMeleeAttack != cost.ReplacesMeleeAttack) bad.Add($"{type}: substitute {entry.SubstitutesForMeleeAttack}, ManeuverActionCost {cost.ReplacesMeleeAttack}");
            if (entry.CostFor(null, null) != cost.Action) bad.Add($"{type}: CostFor(null) {entry.CostFor(null, null)}");
            if (ActionCatalog.ForManeuver(type) != entry) bad.Add(type + ": ForManeuver");
        }
        Assert(bad.Count == 0, "Every SpecialAttackType has one entry that agrees with ManeuverActionCost.For", string.Join("; ", bad));
    }

    private static void TestCastCostMapping()
    {
        var expected = new Dictionary<CastActionCost, ActionCostType>
        {
            { CastActionCost.Delivery, ActionCostType.NotAnAction },
            { CastActionCost.Free, ActionCostType.Free },
            { CastActionCost.Swift, ActionCostType.Swift },
            { CastActionCost.Standard, ActionCostType.Standard },
            { CastActionCost.FullRound, ActionCostType.FullRound },
        };
        var bad = new List<string>();
        foreach (CastActionCost c in (CastActionCost[])Enum.GetValues(typeof(CastActionCost)))
        {
            if (!expected.TryGetValue(c, out ActionCostType want))
                bad.Add(c + ": not in the test's map");
            else if (ActionCosts.From(c) != want)
                bad.Add($"{c}: {ActionCosts.From(c)}, expected {want}");
        }
        Assert(bad.Count == 0, "ActionCosts.From maps every CastActionCost", string.Join("; ", bad));
    }

    private static void TestCostsOnActionEconomy()
    {
        var a = new ActionEconomy();
        Assert(ActionCosts.CanAfford(a, ActionCostType.FullRound) && ActionCosts.CanAfford(a, ActionCostType.Standard)
               && ActionCosts.CanAfford(a, ActionCostType.Move) && ActionCosts.CanAfford(a, ActionCostType.Swift)
               && ActionCosts.CanAfford(a, ActionCostType.Free), "A fresh turn can afford every action type");

        var before = new ActionCosts.Snapshot(a);
        a.UseMoveAction();
        Assert(ActionCosts.SpentBetween(before, new ActionCosts.Snapshot(a)) == ActionCostType.Move, "A move action spent reads as Move");
        Assert(!ActionCosts.CanAfford(a, ActionCostType.FullRound), "After a move no full-round action is left");
        Assert(ActionCosts.CanAfford(a, ActionCostType.Move), "After a move the standard action converts to a second move (PHB p.141)");

        var b = new ActionEconomy();
        var beforeB = new ActionCosts.Snapshot(b);
        b.UseStandardAction();
        b.UseMoveAction();
        Assert(ActionCosts.SpentBetween(beforeB, new ActionCosts.Snapshot(b)) == ActionCostType.FullRound, "A standard and a move together read as FullRound");

        var c = new ActionEconomy();
        var beforeC = new ActionCosts.Snapshot(c);
        Assert(ActionCosts.SpentBetween(beforeC, new ActionCosts.Snapshot(c)) == ActionCostType.Free, "Nothing spent reads as Free");
        c.UseSwiftAction();
        Assert(ActionCosts.SpentBetween(beforeC, new ActionCosts.Snapshot(c)) == ActionCostType.Swift, "A swift action spent reads as Swift");
        Assert(!ActionCosts.CanAfford(c, ActionCostType.Immediate), "An immediate action needs the unspent swift action");

        var single = new ActionEconomy { SingleActionOnly = true };
        var beforeSingle = new ActionCosts.Snapshot(single);
        single.UseStandardAction();
        Assert(ActionCosts.SpentBetween(beforeSingle, new ActionCosts.Snapshot(single)) == ActionCostType.Standard,
            "A disabled creature's standard action reads as Standard, not FullRound (PHB p.145)");
        var singleMove = new ActionEconomy { SingleActionOnly = true };
        var beforeSingleMove = new ActionCosts.Snapshot(singleMove);
        singleMove.UseMoveAction();
        Assert(ActionCosts.SpentBetween(beforeSingleMove, new ActionCosts.Snapshot(singleMove)) == ActionCostType.Move,
            "A disabled creature's move action reads as Move");

        var n = new ActionEconomy { MoveActionOnly = true };
        Assert(!ActionCosts.CanAfford(n, ActionCostType.Standard) && ActionCosts.CanAfford(n, ActionCostType.Move),
            "A nauseated turn affords a move action and no standard action (PHB p.310)");
        Assert(!ActionCosts.CanAfford((ActionEconomy)null, ActionCostType.Free), "No action economy affords nothing");
    }

    private static void TestLegalityBar()
    {
        Legality old = Legality.Refused("some reason");
        Assert(!old.Ok && old.Bar == LegalityBar.Other && old.Reason == "some reason", "Refused(string) maps to Other with its reason unchanged");
        Legality reach = Legality.Refused(LegalityBar.Reach, "out of reach");
        Assert(!reach.Ok && reach.Bar == LegalityBar.Reach && reach.Reason == "out of reach", "Refused(bar, reason) keeps both");
        Assert(Legality.Allowed().Ok && Legality.Allowed().Bar == LegalityBar.None, "Allowed has no bar");
        Assert(Legality.Refused(LegalityBar.None, "x").Bar == LegalityBar.Other, "A refusal never has the None bar");
        Assert(new Legality(true, "", LegalityRisk.WardSaveUnrolled).Risk == LegalityRisk.WardSaveUnrolled
               && new Legality(true, "", LegalityRisk.WardSaveUnrolled).Bar == LegalityBar.None, "The risk constructor is unchanged");
        Assert(old.ToString() == "refused(some reason)" && Legality.Allowed().ToString() == "ok", "ToString is unchanged");
    }

    private static void TestLegalityAdapters()
    {
        Assert(ActionLegality.FromDisabledReason("").Ok && ActionLegality.FromDisabledReason(null).Ok, "An empty disabled reason is allowed");
        Legality r = ActionLegality.FromDisabledReason("Prone creatures cannot charge", LegalityBar.Condition);
        Assert(!r.Ok && r.Reason == "Prone creatures cannot charge" && r.Bar == LegalityBar.Condition, "A disabled reason is refused with its text and bar");
        Assert(ActionLegality.FromCheck(true, "ignored").Ok, "FromCheck(true) is allowed");
        Assert(!ActionLegality.FromCheck(false, "no").Ok && ActionLegality.FromCheck(false, "no").Reason == "no", "FromCheck(false) keeps the reason");
        Legality range = ActionLegality.FromCast(new CastOutcome(CastOutcomeKind.Refused, CastStage.Legality, "out-of-range"));
        Assert(!range.Ok && range.Bar == LegalityBar.Range && range.Reason == "out-of-range", "A cast refused out of range is a Range bar");
        Assert(ActionLegality.FromCast(new CastOutcome(CastOutcomeKind.Refused, CastStage.Legality, "invalid-target")).Bar == LegalityBar.Target,
            "A cast refused for its target is a Target bar");
        Assert(ActionLegality.FromCast(new CastOutcome(CastOutcomeKind.Resolved, CastStage.Legality, "ok")).Ok, "A legal cast is allowed");
        Assert(!ActionLegality.FromCast(null).Ok, "No cast outcome is refused");
    }

    private static void TestDeciders()
    {
        Assert(ActionDeciders.For(null, ActorSource.AI) is AiActionDecider, "The AI source gives the AI decider");
        Assert(ActionDeciders.For(null, ActorSource.Ui) is UiActionDecider, "The Ui source gives the UI decider");
        Assert(ActionDeciders.For(null) is AiActionDecider, "No actor and no source gives the AI decider");
        ProvocationAnswer? answer = null;
        AiActionDecider.Instance.ConfirmProvocation(null, null, AoOProvokingAction.DrinkPotion, "drink", null, a => answer = a);
        Assert(answer == ProvocationAnswer.Proceed && AiActionDecider.Instance.IsSynchronous, "The AI decider always goes on, at once");
        ProvocationAnswer? castAnswer = null;
        UiActionDecider.Instance.ConfirmProvocation(GameManager.Instance, null, AoOProvokingAction.CastSpell, "cast", null, a => castAnswer = a);
        Assert(castAnswer == (GameManager.Instance != null ? ProvocationAnswer.Unavailable : ProvocationAnswer.Proceed),
            "The UI decider shows no catalog prompt for a cast (the cast core has its own, with Cast Defensively)", castAnswer?.ToString());
    }

    private static void TestLookups()
    {
        Assert(ActionCatalog.Get("no-such-action") == null && ActionCatalog.Get(null) == null, "An unknown id has no entry");
        Assert(ActionCatalog.AvailableTo(null).Count == 0, "A missing actor has no actions");
        Assert(ActionCatalog.Get(ActionIds.Feint).CostFor(null, null) == ActionCostType.Standard, "A feint without Improved Feint is a standard action (PHB p.155)");
        Assert(ActionCatalog.Get(ActionIds.CastSpell).CostFor(null, null) == ActionCostType.Standard, "A cast with no spell given costs its default, a standard action");
        Assert(ActionCatalog.Get(ActionIds.BardicMusic).CostFor(null, new ActionContext { Variant = BardicMusicActionExecutor.StopVariant }) == ActionCostType.Free,
            "Stopping bardic music is a free action");
        // C2 (batch 13 step 6): the attack entries carry the stopgap formula unchanged, labelled as the interim rule.
        AiModeValuation attackValuation = ActionCatalog.Get(ActionIds.Attack).AiModeValuation;
        AiModeValuation fullValuation = ActionCatalog.Get(ActionIds.FullAttack).AiModeValuation;
        Assert(attackValuation != null && attackValuation == fullValuation && AiModeValuation.ForAttack == attackValuation,
            "C2: the attack and full attack entries share one AiModeValuation, the one AttackIntent.ForAI reads");
        Assert(attackValuation != null && attackValuation.Label == "interim rule, replaced by batch 22's evaluator",
            "C2: the valuation is labelled the interim rule, replaced by batch 22's evaluator");
        Assert(attackValuation != null && attackValuation.RapidShot != null && attackValuation.RapidShot.Method.Name == "DefaultShouldUseRapidShot"
               && attackValuation.TwoWeapon != null && attackValuation.TwoWeapon.Method.Name == "DefaultShouldUseTwoWeaponFighting",
            "C2: its formula is the stopgap's, unchanged (AIProfile.DefaultShouldUseRapidShot, DefaultShouldUseTwoWeaponFighting)");
        foreach (ActionDefinition d in ActionCatalog.All)
            if (d.Id != ActionIds.Attack && d.Id != ActionIds.FullAttack)
                Assert(d.AiModeValuation == null, d.Id + " has no AiModeValuation (the attack entries only)");
        foreach (ActionDefinition d in ActionCatalog.All)
            if (d.Status == ImplStatus.OutOfScope)
                Assert(d.Availability == null, d.Id + " (out of scope) has no availability rule");
    }

    private static readonly string[] ForbiddenInExecutors =
    {
        "ShowActionChoices", "AfterAttackDelay", "EndActivePCTurn", "DelayedEndActivePCTurn", "IsControllable", "ActivePC", "IsPlayerTurn",
    };

    private static void TestExecutorSourceScan()
    {
        string dir = Path.Combine(Application.dataPath, "Scripts/Combat/Actions/Executors");
        if (!Directory.Exists(dir))
        {
            Assert(false, "Combat/Actions/Executors exists for the source scan", dir);
            return;
        }

        string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
        Assert(files.Length >= 2, "The executor files are found", files.Length.ToString());
        foreach (string file in files)
        {
            string src = StripComments(file);
            foreach (string forbidden in ForbiddenInExecutors)
                Assert(!System.Text.RegularExpressions.Regex.IsMatch(src, @"\b" + forbidden + @"\b"),
                    Path.GetFileName(file) + " does not use " + forbidden);
        }

        string catalogDir = Path.Combine(Application.dataPath, "Scripts/Combat/Actions");
        foreach (string file in Directory.GetFiles(catalogDir, "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == "ActionDeciders.cs")
                continue;
            Assert(!StripComments(file).Contains("IsControllable"), Path.GetFileName(file) + " does not read IsControllable (only ActionDeciders.For does)");
        }
        Assert(StripComments(Path.Combine(catalogDir, "ActionDeciders.cs")).Contains("IsControllable"), "ActionDeciders.For reads IsControllable");
    }

    private static string StripComments(string path)
    {
        string text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path), @"/\*.*?\*/", " ",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        var code = new StringBuilder();
        foreach (string line in text.Split('\n'))
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            code.AppendLine(comment >= 0 ? line.Substring(0, comment) : line);
        }
        return code.ToString();
    }

    /// <summary>Runs <paramref name="routine"/> to its end in one go (only for paths that never wait); false if it waits.</summary>
    private static bool Drain(System.Collections.IEnumerator routine, int maxSteps = 1000)
    {
        var stack = new Stack<System.Collections.IEnumerator>();
        stack.Push(routine);
        for (int i = 0; i < maxSteps && stack.Count > 0; i++)
        {
            System.Collections.IEnumerator top = stack.Peek();
            if (!top.MoveNext())
            {
                stack.Pop();
                continue;
            }
            if (top.Current is System.Collections.IEnumerator nested)
                stack.Push(nested);
            else if (top.Current != null)
                return false;
        }
        return stack.Count == 0;
    }

    /// <summary>Every entry: <see cref="ActorActionSet.AllowsNow"/> answers as the full set's Allows (batch 14 step 10, AI-080).</summary>
    private static void TestAllowsNowMatchesBuild(GameManager gm, CharacterController actor, string label)
    {
        ActorActionSet set = ActorActionSet.Build(gm, actor, ActorSource.AI);
        var mismatches = new List<string>();
        foreach (ActionDefinition d in ActionCatalog.All)
            if (ActorActionSet.AllowsNow(gm, actor, d.Id) != set.Allows(d.Id))
                mismatches.Add(d.Id);
        Assert(mismatches.Count == 0, "AllowsNow agrees with Build + Allows on every entry (" + label + ")", string.Join(", ", mismatches));
    }

    private static void TestRunnerRefusalsInPlay()
    {
        GameManager gm = GameManager.Instance;
        var go = new GameObject("ActionCatalogTest_Actor");
        try
        {
            var actor = go.AddComponent<CharacterController>();
            actor.Stats = new CharacterStats(
                name: "Catalog Tester", level: 1, characterClass: "Fighter",
                str: 12, dex: 12, con: 12, wis: 10, intelligence: 10, cha: 10,
                bab: 1, armorBonus: 0, shieldBonus: 0,
                damageDice: 8, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 10, raceName: "Human");

            // No catalog entry is Missing since combat basics step 16 built Ready: a stand-in Missing entry.
            var missingDef = new ActionDefinition { Id = "test_missing", Name = "Test Missing", Status = ImplStatus.Missing, IssueIds = new[] { "TST-999" } };
            var missing = new ActionOutcome();
            bool drained = Drain(gm.RunAIAction(new ActionContext { Definition = missingDef, Actor = actor }, missing));
            Assert(drained && !missing.Performed && missing.Refusal.Bar == LegalityBar.Other
                   && missing.Refusal.Reason.Contains("TST-999") && missing.Spent == ActionCostType.NotAnAction,
                "RunAIAction refuses a Missing entry with its issue id, before any executor runs", missing.ToString());

            var noActor = new ActionOutcome();
            Drain(gm.RunAIAction(ActionContext.For(ActionIds.Attack, null, ActorSource.AI), noActor));
            Assert(!noActor.Performed && noActor.Refusal.Bar == LegalityBar.Target, "RunAIAction refuses a run with no actor", noActor.ToString());

            ActionSetShadow.Clear();
            var standUp = new ActionOutcome();
            drained = Drain(gm.RunAIAction(ActionContext.For(ActionIds.StandUp, actor, ActorSource.AI), standUp));
            Assert(drained && !standUp.Performed && standUp.Refusal.Bar == LegalityBar.Condition && !standUp.RefusalLogged
                   && !actor.Actions.MoveActionUsed && standUp.Spent == ActionCostType.Free,
                "A stand-up for a creature that is not prone is refused unlogged and spends nothing (TryStandUpFromProneForAI's gate)",
                standUp.ToString());
            // C8: RunAIAction's shadow check records the pick outside the legal set in the sink the harness reads (fast mode
            // drops the "[ActionSet]" Debug.Log line), and the pick still ran (the refusal above is the core's own).
            Assert(ActionSetShadow.Total == 1 && ActionSetShadow.Counts.Count == 1
                   && ActionSetShadow.Lines.Count == 1 && ActionSetShadow.Lines[0].Contains(ActionIds.StandUp + ": Condition"),
                "RunAIAction records a pick outside the legal set in ActionSetShadow (stand-up while not prone: Condition bar)",
                string.Join(" | ", ActionSetShadow.Lines));

            ActionSetShadow.Clear();
            actor.CurrentTurnStart.Compulsion = new TurnCompulsion { Turned = true };
            gm.ActionSetShadowCheck(ActionContext.For(ActionIds.Attack, actor, ActorSource.AI));
            actor.CurrentTurnStart.Clear();
            Assert(ActionSetShadow.Total == 1 && ActionSetShadow.Lines.Count == 1 && ActionSetShadow.Lines[0].Contains(ActionIds.Attack + ": Compulsion"),
                "The shadow check records a turned creature's attack as one Compulsion entry (PHB p.159, D15)",
                string.Join(" | ", ActionSetShadow.Lines));
            Assert(ActionSetShadow.AiRunTotal == 1 && ActionSetShadow.ProbeTotal == 0 && ActionSetShadow.AiRunCounts.Count == 1
                   && ActionSetShadow.ProbeCounts.Count == 0,
                "A pick with no probe mark counts as AI-run (batch 14 step 10, AI-080)",
                $"aiRun={ActionSetShadow.AiRunTotal} probe={ActionSetShadow.ProbeTotal}");
            ActionSetShadow.Clear();

            // AI-080 (batch 14 step 10): a probe (a fixture's flag, or a scripted step's actor through BeginProbe) is
            // counted apart from an AI-run pick, and the scope restores the previous actor.
            ActionContext probeCtx = ActionContext.For(ActionIds.StandUp, actor, ActorSource.AI);
            probeCtx.Probe = true;
            gm.ActionSetShadowCheck(probeCtx);
            using (ActionContext.BeginProbe(actor))
            {
                Assert(ActionContext.ProbeActor == actor && ActionContext.IsProbe(ActionContext.For(ActionIds.Attack, actor, ActorSource.AI)),
                    "Inside BeginProbe the actor's contexts are probes");
                gm.ActionSetShadowCheck(ActionContext.For(ActionIds.StandUp, actor, ActorSource.AI));
            }
            Assert(ActionContext.ProbeActor == null && !ActionContext.IsProbe(ActionContext.For(ActionIds.Attack, actor, ActorSource.AI)),
                "The probe scope restores the previous probe actor (none)");
            Assert(ActionSetShadow.Total == 2 && ActionSetShadow.ProbeTotal == 2 && ActionSetShadow.AiRunTotal == 0
                   && ActionSetShadow.ProbeCounts.Count == 1 && ActionSetShadow.AiRunCounts.Count == 0
                   && ActionSetShadow.Lines.Count == 2 && ActionSetShadow.Lines[0].EndsWith(" (probe)"),
                "Probe picks (the flag and the scope) are counted apart from AI-run picks and their lines are marked",
                string.Join(" | ", ActionSetShadow.Lines));
            ActionSetShadow.Clear();
            ActionContext.ClearProbe();

            // ActorActionSet.AllowsNow reads one entry as Build + Allows would (batch 14 step 10, AI-080), and AiLegal reads it.
            TestAllowsNowMatchesBuild(gm, actor, "fresh turn");
            actor.Actions.UseStandardAction();
            TestAllowsNowMatchesBuild(gm, actor, "standard action spent");
            Assert(!AiLegal.CanAttackNow(actor, gm) && AiLegal.CanMoveNow(actor, gm),
                "With the standard action spent the AI may move but declares no attack (PHB p.139)");
            actor.Actions.UseMoveAction();
            TestAllowsNowMatchesBuild(gm, actor, "both actions spent");
            Assert(!AiLegal.CanAttackNow(actor, gm) && !AiLegal.CanMoveNow(actor, gm) && !AiLegal.CanUse(actor, ActionIds.TotalDefense, gm),
                "With both actions spent the AI may neither attack, move nor take total defense");
            actor.Actions.Reset();
            actor.CurrentTurnStart.Compulsion = new TurnCompulsion { Turned = true };
            TestAllowsNowMatchesBuild(gm, actor, "turned");
            Assert(!AiLegal.CanAttackNow(actor, gm) && AiLegal.CanMoveNow(actor, gm),
                "A turned creature may move (its flight) but not attack (the compulsion filter, PHB p.159, D15)");
            actor.CurrentTurnStart.Clear();
            Assert(!ActorActionSet.AllowsNow(gm, actor, "no_such_action") && !ActorActionSet.AllowsNow(gm, null, ActionIds.Attack)
                   && !ActorActionSet.AllowsNow(gm, actor, ActionIds.Spittle),
                "AllowsNow refuses an unknown entry, no actor, and an entry the actor does not have (a fighter's spittle)");

            // AI-080 kinds 11 and 12 (batch 14 step 10, review): a nauseated engulfer (a single move action, PHB p.310) picks
            // no engulf and no ranged special; TryExecuteEngulf and TryExecuteRangedSpecialAttack ask the legal set before
            // the runner, so the shadow records no AI-run pick (before the gate each reached RunAIActionNow and the core
            // refused it, one AI-run shadow entry apiece).
            AIService aiService = gm.GetComponent<AIService>();
            var preyGo = new GameObject("ActionCatalogTest_EngulfPrey");
            try
            {
                CharacterController prey = BareController(preyGo, "ACT_EngulfPrey");
                prey.GridPosition = actor.GridPosition + Vector2Int.right;
                actor.ConfigureEngulf(new EngulfDefinition());
                actor.Actions.Reset();
                actor.Actions.MoveActionOnly = true;
                ActionSetShadow.Clear();
                bool engulfed = aiService != null && aiService.TryExecuteEngulf(actor, prey);
                bool specialed = aiService != null && aiService.TryExecuteRangedSpecialAttack(actor, prey);
                Assert(aiService != null && !engulfed && !specialed && !AiLegal.CanUse(actor, ActionIds.Engulf, gm)
                       && ActionSetShadow.AiRunTotal == 0 && ActionSetShadow.Total == 0,
                    "A nauseated engulfer's AI picks no engulf or ranged special: the legal set refuses both before the runner (AI-080 kinds 11, 12)",
                    $"ai={(aiService != null)} engulfed={engulfed} special={specialed} aiRun={ActionSetShadow.AiRunTotal} | {string.Join(" | ", ActionSetShadow.Lines)}");
                actor.Actions.MoveActionOnly = false;
                Assert(AiLegal.CanUse(actor, ActionIds.Engulf, gm),
                    "Without the nausea the engulf entry is allowed (positive control)");
            }
            finally
            {
                actor.ConfigureEngulf(null);
                actor.Actions.Reset();
                ActionSetShadow.Clear();
                UnityEngine.Object.DestroyImmediate(preyGo);
            }

            var provoke = new ActionOutcome();
            drained = Drain(gm.ResolveActionProvocation(actor, AoOProvokingAction.DrinkPotion, ActionDeciders.For(actor, ActorSource.Ui), provoke));
            Assert(drained && provoke.Refusal.Ok && !provoke.Cancelled && !provoke.Provoked,
                "ResolveActionProvocation asks nothing and provokes nothing when nobody threatens", provoke.ToString());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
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
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " -- " + detail));
        }
    }
}
}
