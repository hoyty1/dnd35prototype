#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 12 step 22 (docs/designs/pc_npc_parity_batch12.md; GRID-019, GRID-022): every mover passes the same movement
    /// legality (MovementService.CanStartMovement). The NPC executors refuse a move after a 5-foot step and a 5-foot step
    /// after a move (PHB p.144); a creature limited to a single action withdraws as a standard action at its speed
    /// (Restricted Withdraw, PHB p.144), through the PC button and on its own as an AI; a blinded AI creature does not
    /// withdraw (PHB p.143). Batch 13 step 10 (AI-076, D3): an AI move action is spent when the movement starts, so a
    /// move with no path keeps it and a move an attack of opportunity stops is spent.
    /// </summary>
    public static class MovementLegalityScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("ai-no-5ft-then-move", NoFiveFootStepThenMove);
            yield return S("restricted-withdraw-disabled-ui", RestrictedWithdrawDisabledUi);
            yield return S("restricted-withdraw-disabled-ai", RestrictedWithdrawDisabledAi);
            yield return S("blinded-no-withdraw-ai", BlindedNoWithdrawAi);
            yield return S("movement-step-action-converts-standard-ui", StepActionMoveConvertsStandardUi);
            yield return S("ai-move-no-path-keeps-action-ai", () => NoPathKeepsMoveAction(scripted: false));
            yield return S("npc-move-no-path-keeps-action", () => NoPathKeepsMoveAction(scripted: true));
            yield return S("ai-move-spent-when-aoo-stops-it-ai", MoveSpentWhenAoOStopsItAi);
            yield return S("five-foot-step-large-own-space-ai", () => FiveFootStepLargeOwnSpace(ui: false));
            yield return S("five-foot-step-large-own-space-ui", () => FiveFootStepLargeOwnSpace(ui: true));
            yield return S("illegal-end-large-tripped-in-ally-ai", () => LargeTrippedInAllySpace(ui: false));
            yield return S("illegal-end-large-tripped-in-ally-ui", () => LargeTrippedInAllySpace(ui: true));
            yield return S("illegal-end-overrun-tripped-in-ally-ui", OverrunTrippedInAllySpaceUi);
            yield return S("illegal-end-grapple-drag-tripped-ui", GrappleDragTrippedInAllySpaceUi);
            yield return S("illegal-end-overrun-refused-step-ui", OverrunRefusedStepInFoesSpaceUi);
            yield return S("illegal-end-large-grabbed-in-ally-ai", () => LargeGrabbedInAllySpace(ui: false));
            yield return S("illegal-end-large-grabbed-in-ally-ui", () => LargeGrabbedInAllySpace(ui: true));
            yield return S("illegal-end-holder-walks-ai", () => HolderWalksFree(ui: false));
            yield return S("illegal-end-holder-walks-ui", () => HolderWalksFree(ui: true));
            yield return S("illegal-end-space-cases", IllegalEndSpaceCases);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("MovementLegalityScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "movement").Covers("PC_NPC_PARITY", "batch 12 step 22", "PHB p.143-144");

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>Empties the backpack (the hobgoblin's longbow, arrows and potion), so the AI neither shoots nor drinks.</summary>
        private static void EmptyBackpack(CharacterController c)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null || inv.CharacterInventory.GeneralSlots == null)
                return;
            ItemData[] slots = inv.CharacterInventory.GeneralSlots;
            for (int i = 0; i < slots.Length; i++)
                slots[i] = null;
            inv.CharacterInventory.RecalculateStats();
        }

        private static Vector2Int? Pos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        /// <summary>The creature's own movement events (move and path-move; a 5-foot step is a reposition) in a round.</summary>
        private static List<TraceEvent> OwnMoves(TraceView v, string key, int round)
            => v.Moves(key, round).Where(e => e.Str("type") == "move" || e.Str("type") == "path-move").ToList();

        private static JsonObj Econ(TraceView v, string key, int round)
        {
            TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == key && e.Round == round);
            return te != null ? te.Get("econ") as JsonObj : null;
        }

        private static bool Flag(JsonObj econ, string name) => econ != null && econ.Get(name) is bool b && b;

        // ── GRID-019: no 5-foot step in a round with other movement ────

        /// <summary>
        /// GRID-019 (PHB p.144): a Scripted orc (the NPC turn path and its movement executors) takes a 5-foot step and then
        /// tries to move: the move executor (GameManager.ExecuteMoveAction) refuses it, so the orc stays in
        /// the square it stepped to. In round 2 it moves first and then tries a 5-foot step, which is refused. Before the
        /// fix the executor read only the move range, so an AI ranged kiter could step and then walk. A far-off idle hero
        /// keeps the fight going.
        /// </summary>
        private static ScenarioDef NoFiveFootStepThenMove()
        {
            return Rules("rules/ai-no-5ft-then-move", "An NPC takes no move after a 5-foot step and no 5-foot step after a move (PHB p.144; GRID-019)")
                .Covers("GRID-019", "PHB p.144")
                .MaxRounds(2)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 2, 2, Control.Idle)
                .Initiative("orc", "hero")
                .Turn("orc", 1,
                    Step.FiveFootStep(11, 10),
                    Step.Assert("after the 5-foot step the shared legality refuses any other movement", ctx =>
                        !MovementService.CanStartMovement(ctx.Get("orc"), MoveKind.Move).Ok
                        && !MovementService.CanStartMovement(ctx.Get("orc"), MoveKind.Withdraw).Ok),
                    Step.Move(14, 10))
                .Turn("orc", 2,
                    Step.Move(13, 10),
                    Step.Assert("after the move the shared legality refuses a 5-foot step", ctx =>
                        !MovementService.CanStartMovement(ctx.Get("orc"), MoveKind.FiveFootStep).Ok),
                    Step.FiveFootStep(12, 10))
                .Expect("Round 1: the 5-foot step is done and the move after it refused", Expect.All(
                    Expect.StepStatus("orc", 1, "FiveFootStep", 0, "done"),
                    Expect.StepStatus("orc", 1, "Move", 0, "refused")))
                .Expect("Round 1: the orc makes no movement of its own after the step", v =>
                {
                    List<TraceEvent> own = OwnMoves(v, "orc", 1);
                    return own.Count == 0 ? ExpectResult.Pass("no own move") : ExpectResult.Fail(own.Count + " own move(s)", own[0].Seq);
                })
                .Expect("Round 2: the move is done and the 5-foot step after it refused", Expect.All(
                    Expect.StepStatus("orc", 2, "Move", 0, "done"),
                    Expect.StepStatus("orc", 2, "FiveFootStep", 0, "refused")))
                .Expect("The orc ends where its round-2 move took it, (13,10)", v =>
                {
                    Vector2Int? p = Pos(v.Final("orc"));
                    return p == new Vector2Int(13, 10) ? ExpectResult.Pass("at (13,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── GRID-036: a Large creature's 5-foot step into its own space ──

        /// <summary>
        /// GRID-036 (PHB p.144: any creature may take a 5-foot step; batch 16 step 7 review): a Large creature at (10,10)
        /// holds (10,10)-(11,11); a 5-foot step east puts its anchor at (11,10), a square of its own space. The step is
        /// legal (the whole new space is free, MovementService.IsValidAdjacentStepDestination), and the stepper does not
        /// block its own step. Before the fix CharacterController.FiveFootStep refused it with the square's IsOccupied, which
        /// counted the stepper. AI path: a Scripted ogre (MM p.199); Ui: a fighter 2 under Enlarge Person (PHB p.226) through
        /// the 5-Foot Step button. A far-off idle creature keeps the fight going.
        /// </summary>
        private static ScenarioDef FiveFootStepLargeOwnSpace(bool ui)
        {
            string key = ui ? "hero" : "ogre";
            ScenarioBuilder b = Rules(ui ? "rules/five-foot-step-large-own-space-ui" : "rules/five-foot-step-large-own-space-ai",
                    "A Large " + (ui ? "Ui fighter" : "AI-path ogre") + " takes a 5-foot step whose new anchor lies in its own space (PHB p.144; GRID-036)")
                .Covers("GRID-036", "PHB p.144")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                 .Npc("far", "orc_warrior", 18, 18, Control.Idle)
                 .Tweak("hero", c =>
                 {
                     SpellDatabase.Init();
                     SpellData spell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.ENLARGE_PERSON);
                     if (spell != null && c.StatusEffectManager != null)
                         c.StatusEffectManager.AddEffect(spell.Clone(), "ScenarioHarness", 1);
                     Sturdy(c);
                 })
                 .Tweak("far", Sturdy)
                 .Initiative("hero", "far");
            else
                b.Npc("ogre", "ogre", 10, 10, Control.Scripted)
                 .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Far", 2)), 18, 18, Control.Idle)
                 .Tweak("ogre", Sturdy)
                 .Initiative("ogre", "far");
            return b.Turn(key, 1,
                    Step.Assert("fixture: the stepper is Large, holds four squares, and (11,10) is one of them", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        List<Vector2Int> space = c.GetOccupiedSquares();
                        return space.Count == 4 && space.Contains(new Vector2Int(11, 10));
                    }),
                    Step.FiveFootStep(11, 10))
                .Expect(ui ? "The hero's turn is a Ui turn" : "The ogre's turn is scripted", Expect.Controller(key, ui ? "ui" : "scripted"))
                .Expect("The 5-foot step is done", Expect.StepStatus(key, 1, "FiveFootStep", 0, "done"))
                .Expect("It ends at (11,10)", v =>
                {
                    Vector2Int? p = Pos(v.Final(key));
                    return p == new Vector2Int(11, 10) ? ExpectResult.Pass("at (11,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── GRID-022: Restricted Withdraw ──────────────────────────────

        /// <summary>
        /// GRID-022 (PHB p.144, p.145): a disabled Ui fighter (0 hp: a single move or standard action) next to an orc
        /// presses Withdraw. It is a Restricted Withdraw: a standard action up to its speed (not double), so the full-round
        /// withdraw is refused, the budget is one speed, and leaving the start square provokes nothing from the orc it can
        /// see (PHB p.143). Being a standard action it is strenuous, so after it the hero takes 1 damage (PHB p.145).
        /// Before the fix the Withdraw button needed a full-round action, so a disabled or slowed creature could not
        /// withdraw at all. An idle ally far off keeps the party in the fight.
        /// </summary>
        private static ScenarioDef RestrictedWithdrawDisabledUi()
        {
            var destination = new Vector2Int(14, 10);
            return Rules("rules/restricted-withdraw-disabled-ui", "A disabled PC withdraws as a standard action up to its speed: Restricted Withdraw (PHB p.144; GRID-022)")
                .Covers("GRID-022", "PHB p.144", "PHB p.145")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 9, 10, Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 2, 2, Control.Idle)
                .Hp("hero", 0)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero", "ally")
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the disabled hero may only make a Restricted Withdraw, up to its speed (4 squares or more)", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        int speed = MovementService.SingleMoveBudgetSquares(h);
                        return h.Actions.SingleActionOnly && speed >= 4
                            && MovementService.WithdrawKindFor(h) == MoveKind.RestrictedWithdraw
                            && !MovementService.CanStartMovement(h, MoveKind.Withdraw).Ok
                            && MovementService.CanStartMovement(h, MoveKind.RestrictedWithdraw, speed).Ok
                            && !MovementService.CanStartMovement(h, MoveKind.RestrictedWithdraw, speed + 1).Ok
                            && ctx.Gm.GetWithdrawMoveRangeSquares(h) == speed
                            && string.IsNullOrEmpty(ctx.Gm.GetWithdrawDisabledReason(h));
                    }),
                    Step.Withdraw(destination.x, destination.y))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The withdraw is done and ends at (14,10)", v =>
                {
                    ExpectResult r = Expect.StepStatus("hero", 1, "Withdraw", 0, "done")(v);
                    if (!r.IsPass) return r;
                    Vector2Int? p = Pos(v.Final("hero"));
                    return p == destination ? ExpectResult.Pass("at (14,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("It is logged as a Restricted Withdraw", v =>
                    v.Log("Hero begins a Restricted Withdraw").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail("no Restricted Withdraw line"))
                .Expect("Leaving the start square provokes nothing from the orc it can see (PHB p.143)", Expect.None("aoo", null))
                .Expect("The withdraw spent the standard action, not a full-round action", v =>
                {
                    JsonObj econ = Econ(v, "hero", 1);
                    if (econ == null) return ExpectResult.Fail("no turn end");
                    return Flag(econ, "std") && !Flag(econ, "full")
                        ? ExpectResult.Pass("standard spent, no full-round")
                        : ExpectResult.Fail("std " + Flag(econ, "std") + ", full " + Flag(econ, "full"));
                })
                .Expect("A standard action is strenuous for a disabled creature: 1 damage after it (PHB p.145)", v =>
                    v.Log(@"Hero takes 1 damage for acting while disabled").Count == 1
                        ? ExpectResult.Pass("logged once")
                        : ExpectResult.Fail(v.Log(@"Hero takes 1 damage for acting while disabled").Count + " log line(s)"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// GRID-022 (PHB p.144, p.145): an AI hobgoblin sergeant (DefensiveMelee: it withdraws below 30% of its hit points,
        /// AIService.ExecuteDefensiveMeleeTurn) at 0 hp next to a hero is disabled, limited to a single action. It withdraws
        /// on its own as a Restricted Withdraw: a standard action up to its speed (20 ft, 4 squares), never double, and
        /// leaving its start square provokes nothing. The act is strenuous: 1 damage after it (PHB p.145). Before the fix
        /// the AI's withdraw needed a full-round action, so a disabled or slowed creature never withdrew. Its backpack
        /// (a longbow, arrows and a potion) is emptied so it neither shoots nor drinks. An idle dummy far off keeps the enemy side in
        /// the fight once the hobgoblin is dying, so its turn end is traced.
        /// </summary>
        private static ScenarioDef RestrictedWithdrawDisabledAi()
        {
            return Rules("rules/restricted-withdraw-disabled-ai", "A disabled AI creature withdraws as a standard action up to its speed: Restricted Withdraw (PHB p.144; GRID-022)")
                .Covers("GRID-022", "PHB p.144", "PHB p.145")
                .MaxRounds(1)
                .Npc("hob", "hobgoblin_sergeant", 10, 10, Control.Ai)
                .Npc("far", "target_dummy", 18, 2, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 9, 10, Control.Scripted)
                .Hp("hob", 0)
                .Tweak("hob", EmptyBackpack)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Initiative("hero", "hob", "far")
                .Turn("hero", 1, Step.Pass())
                .Expect("The hobgoblin's turn is an AI turn", Expect.Controller("hob", "ai"))
                .Expect("It withdraws from the hero (log)", v =>
                    v.Log("Hobgoblin Sergeant withdraws from Hero").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail("no withdraw line"))
                .Expect("It moves at least one square and at most its speed (4 squares), not double", v =>
                {
                    int moved = OwnMoves(v, "hob", 1).Sum(e => e.Int("sq"));
                    return moved >= 1 && moved <= 4 ? ExpectResult.Pass("moved " + moved) : ExpectResult.Fail("moved " + moved);
                })
                .Expect("Leaving the start square provokes nothing (PHB p.143)", Expect.None("aoo", null))
                .Expect("The withdraw spent its single standard action, not a full-round action", v =>
                {
                    JsonObj econ = Econ(v, "hob", 1);
                    if (econ == null) return ExpectResult.Fail("no turn end");
                    return Flag(econ, "std") && !Flag(econ, "full")
                        ? ExpectResult.Pass("standard spent, no full-round")
                        : ExpectResult.Fail("std " + Flag(econ, "std") + ", full " + Flag(econ, "full"));
                })
                .Expect("A standard action is strenuous for a disabled creature: 1 damage after it (PHB p.145)", v =>
                    v.Log(@"Hobgoblin Sergeant takes 1 damage for acting while disabled").Count == 1
                        ? ExpectResult.Pass("logged once")
                        : ExpectResult.Fail(v.Log(@"Hobgoblin Sergeant takes 1 damage for acting while disabled").Count + " log line(s)"))
                .Build();
        }

        // ── Batch 13 step 9: a Ui catalog move runs the PC's rule ──────

        /// <summary>
        /// Batch 13 step 9 (PC/NPC parity; PHB p.141: a standard action may be taken as a move action): a Ui fighter moves
        /// with the Move button (its move action), then runs the catalog's move entry itself (the harness's Ui Step.Action,
        /// with no MoveRequest on the context). The executor builds the PC's request (MoveActionExecutor.UiRequestFor,
        /// MoveRequest.ForUi): the standard action is converted to a second move before the walk. Before the fix a Ui
        /// context with no request ran the AI's request, which pays after the walk with no conversion, so the second move
        /// was free. A far-off idle orc keeps the fight going.
        /// </summary>
        private static ScenarioDef StepActionMoveConvertsStandardUi()
        {
            return Rules("rules/movement-step-action-converts-standard-ui", "A Ui catalog move with no request converts the standard action as the PC's move does (PHB p.141; batch 13 step 9)")
                .Covers("batch 13 step 9", "PHB p.141")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                .Npc("orc", "orc_warrior", 2, 18, Control.Idle)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Move(13, 10),
                    Step.Assert("after the Move button the move action is spent and the standard action is unused", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        return h.Actions.MoveActionUsed && !h.Actions.StandardConvertedToMove && !h.Actions.StandardActionUsed;
                    }),
                    Step.ActionAt(ActionIds.Move, 16, 10))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The catalog move step is done", Expect.StepStatus("hero", 1, "Action(move", 0, "done"))
                .Expect("The hero's turn ends at (16,10), after both moves (the step waits for the walk)", v =>
                {
                    TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "hero" && e.Round == 1);
                    JsonObj hero = te != null && te.Get("diff") is List<JsonObj> diff ? diff.FirstOrDefault(d => d.Get("k") as string == "hero") : null;
                    Vector2Int? p = Pos(hero);
                    return p == new Vector2Int(16, 10) ? ExpectResult.Pass("at (16,10)") : ExpectResult.Fail("at " + p + " at the turn end");
                })
                .Expect("The hero moves 6 squares in its own turn", v =>
                {
                    int moved = v.Of("move").Where(e => e.Str("actor") == "hero" && e.Round == 1 && e.Turn == 1).Sum(e => e.Int("sq"));
                    return moved == 6 ? ExpectResult.Pass("6 squares") : ExpectResult.Fail(moved + " squares");
                })
                .Expect("The catalog move converted the standard action (PHB p.141)", v =>
                {
                    JsonObj econ = Econ(v, "hero", 1);
                    if (econ == null) return ExpectResult.Fail("no turn end");
                    return Flag(econ, "move") && Flag(econ, "conv")
                        ? ExpectResult.Pass("move spent, standard converted")
                        : ExpectResult.Fail("move " + Flag(econ, "move") + ", conv " + Flag(econ, "conv"));
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── GRID-019: no withdraw while blinded ────────────────────────

        /// <summary>
        /// GRID-019 (PHB p.143: no withdraw while blinded): an AI hobgoblin sergeant (DefensiveMelee) at 5 hp, below the
        /// 30% at which it withdraws, is blinded next to a hero. The shared legality refuses its withdraw, so it does not
        /// withdraw and the routine goes on (it fights where it stands or moves). Before the fix neither side checked
        /// Blinded for a withdraw. Its backpack is emptied so it neither throws nor drinks.
        /// </summary>
        private static ScenarioDef BlindedNoWithdrawAi()
        {
            return Rules("rules/blinded-no-withdraw-ai", "A blinded AI creature does not withdraw (PHB p.143; GRID-019)")
                .Covers("GRID-019", "PHB p.143")
                .MaxRounds(1)
                .Npc("hob", "hobgoblin_sergeant", 10, 10, Control.Ai)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 9, 10, Control.Scripted)
                .Hp("hob", 5)
                .StartCondition("hob", CombatConditionType.Blinded, -1)
                .Tweak("hob", EmptyBackpack)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Initiative("hero", "hob")
                // Blinded from the start, it has never noticed the hero; a creature attacks only a square it believes in (batch 17 step 8).
                .Turn("hero", 1, Step.Assert("the hobgoblin knows the hero's square", ctx => { LastKnownPositionTracker.Ensure(ctx.Get("hob")).Pinpoint(ctx.Get("hero")); return true; }), Step.Pass())
                .Expect("The hobgoblin's turn is an AI turn", Expect.Controller("hob", "ai"))
                .Expect("At its turn start it is blinded and below 30% of its hit points", v =>
                {
                    JsonObj snap = v.Snapshot("hob", 1, "hob");
                    bool blinded = snap != null && snap.Get("conds") is List<string> l && l.Contains("Blinded");
                    int hp = snap != null && snap.Get("hp") is int h ? h : -999;
                    return blinded && hp > 0 && hp <= 5 ? ExpectResult.Pass("blinded, hp " + hp) : ExpectResult.Fail("blinded " + blinded + ", hp " + hp);
                })
                .Expect("It does not withdraw, and no withdraw is even tried", v =>
                {
                    int withdrew = v.Log("Hobgoblin Sergeant withdraws from").Count;
                    int refused = v.Log("Hobgoblin Sergeant cannot withdraw").Count;
                    return withdrew == 0 && refused == 0
                        ? ExpectResult.Pass("no withdraw")
                        : ExpectResult.Fail(withdrew + " withdraw line(s), " + refused + " refusal(s)");
                })
                .Expect("It reached the withdraw decision and fought on: an attack or maneuver of its own on the hero", v =>
                {
                    // Pins that the DefensiveMelee routine (and its withdraw gate) ran, not the no-target search turn,
                    // which would pass the expectation above without ever asking the withdraw legality.
                    int attacks = v.Attacks(by: "hob", target: "hero", aoo: false, round: 1).Count;
                    int maneuvers = v.Of("maneuver").Count(e => e.Round == 1 && e.Str("by") == "hob" && e.Str("target") == "hero");
                    // A trip provokes; when the hero's attack of opportunity drops the hobgoblin first, the AoO event (its
                    // trigger "maneuver") is the only trace of the attempt.
                    int provoked = v.Of("aoo").Count(e => e.Round == 1 && e.Str("by") == "hero" && e.Str("target") == "hob"
                        && (e.Str("trigger") == "maneuver" || e.Str("trigger") == "attack"));
                    return attacks + maneuvers + provoked > 0
                        ? ExpectResult.Pass(attacks + " attack(s), " + maneuvers + " maneuver(s), " + provoked + " provoked AoO(s)")
                        : ExpectResult.Fail("no attack or maneuver by the hobgoblin on the hero");
                })
                .Build();
        }

        // ── Batch 13 step 10 (AI-076, D3): a move action is spent when the movement starts ──

        /// <summary>
        /// AI-076, D3 (delegated RAW reading, PHB p.138: an action is taken, then resolved; a move refused before its first
        /// step spends nothing): an orc stands in a ring of Wall of Force (PHB p.298), placed in the Scripted hero's turn, with
        /// the hero out of reach. The Scripted orc (the NPC turn path's move, MoveRequest.ForAI) is told to move past the wall:
        /// the move executor refuses it (MoveAttempt.Refused and NoPath; a Debug.Log line only), and the orc keeps its move
        /// action. The AI orc (AggressiveMelee) has range to the squares past the wall, but its movement choice
        /// (AIService.EvaluateMovementOptions) names no square that no path leads toward (since 2026-12-23; before, it chose
        /// one and the executor refused the move, AI-052), so it keeps its move action, shows no "advances toward" line and
        /// goes on to its next choice. Before the fix the AI paid that move after a walk that never started
        /// (MoveQuirk.AiSpendsWithoutPath) and logged the advance. Its backpack is emptied so it throws nothing (since combat
        /// basics step 9 a throw through the wall is refused anyway: no line of effect, R10).
        /// </summary>
        private static ScenarioDef NoPathKeepsMoveAction(bool scripted)
        {
            Vector2Int orcAt = new Vector2Int(10, 10);
            Vector2Int[] ring = Enumerable.Range(-1, 3)
                .SelectMany(dx => Enumerable.Range(-1, 3).Select(dy => new Vector2Int(orcAt.x + dx, orcAt.y + dy)))
                .Where(c => c != orcAt).ToArray();
            ScenarioBuilder b = Rules(scripted ? "rules/npc-move-no-path-keeps-action" : "rules/ai-move-no-path-keeps-action-ai",
                    scripted ? "An NPC move with no path is refused and spends nothing; the creature keeps its move action (PHB p.138; AI-076, D3)"
                        : "An AI creature no path leads out for chooses no move and keeps its move action (PHB p.138; AI-076, AI-052, D3)")
                .Covers("AI-076", "D3", "PHB p.138", "PHB p.298", "batch 13 step 10")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", orcAt.x, orcAt.y, scripted ? Control.Scripted : Control.Ai)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 16, 10, Control.Scripted)
                .Tweak("orc", EmptyBackpack)
                .Tweak("hero", Sturdy)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("the Wall of Force ring around the orc stands", ctx => MovementStepHookScenarios.PlaceWallOfForce(ring)),
                    Step.Assert("no path leaves the ring, yet a square past it is in the orc's move range", ctx =>
                    {
                        CharacterController o = ctx.Get("orc");
                        int range = ctx.Gm.GetCurrentMoveRangeSquares(o);
                        AoOPathResult r = ctx.Gm.FindPath(o, new Vector2Int(13, 10), avoidThreats: false, maxRangeOverride: range);
                        return (r == null || r.Path == null || r.Path.Count == 0) && range >= 3;
                    }),
                    Step.Assert("the orc's own movement choice is no square that no path leads toward", ctx =>
                    {
                        CharacterController o = ctx.Get("orc");
                        CharacterController h = ctx.Get("hero");
                        AIService ai = ctx.Gm.GetComponent<AIService>();
                        SquareCell pick = ai != null ? ai.EvaluateMovementOptions(o, h.GridPosition, retreat: false, h, o.aiProfile) : null;
                        if (ai == null) return false;
                        if (pick == null || pick.Coords == o.GridPosition) return true;
                        AoOPathResult r = ctx.Gm.FindPath(o, pick.Coords, avoidThreats: false, maxRangeOverride: ctx.Gm.GetCurrentMoveRangeSquares(o));
                        return r != null && r.Path != null && r.Path.Count > 0;
                    }),
                    Step.Pass());
            b = scripted
                ? b.Turn("orc", 1, Step.Move(13, 10))
                    .Expect("The orc's move past the wall is refused", Expect.StepStatus("orc", 1, "Move", 0, "refused"))
                    .Expect("It is refused for want of a path", v =>
                        v.Of("step").Any(e => e.Str("actor") == "orc" && e.Str("status") == "refused" && e.Str("note") == "no path")
                            ? ExpectResult.Pass("no path") : ExpectResult.Fail("no refusal noted 'no path'"))
                : b.Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"));
            return b
                .Expect("The orc makes no movement of its own and ends in its square", v =>
                {
                    List<TraceEvent> own = OwnMoves(v, "orc", 1);
                    Vector2Int? p = Pos(v.Final("orc"));
                    return own.Count == 0 && p == orcAt
                        ? ExpectResult.Pass("no own move, at (10,10)")
                        : ExpectResult.Fail(own.Count + " own move(s), at " + p);
                })
                .Expect("No advance is logged for the refused move", v =>
                {
                    int lines = v.Log("advances").Count + v.Log("moves toward").Count;
                    return lines == 0 ? ExpectResult.Pass("no advance line") : ExpectResult.Fail(lines + " advance line(s)");
                })
                .Expect("The orc keeps its move action: the refused move spent nothing (D3)", v =>
                {
                    JsonObj econ = Econ(v, "orc", 1);
                    if (econ == null) return ExpectResult.Fail("no turn end");
                    return !Flag(econ, "move") && !Flag(econ, "conv")
                        ? ExpectResult.Pass("move action unspent")
                        : ExpectResult.Fail("move " + Flag(econ, "move") + ", conv " + Flag(econ, "conv"));
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// AI-076, D3 (delegated RAW reading, PHB p.138: a move stopped midway is spent; PHB p.137: leaving a threatened
        /// square provokes): a Scripted orc at 1 hp (the NPC turn path's move, MoveRequest.ForAI) moves away from the hero
        /// next to it. The hero has acted first, so it is not flat-footed (PHB p.137), and its attack of opportunity (every d20 forced to 19) drops it before its first step, so the walk
        /// stops where it began, and the move action is spent: it was paid when the movement started. Before the fix the
        /// AI paid after the walk and not at all for a mover dropped on the way (MoveQuirk.AiNoSpendIfDropped; the harness's
        /// typed Move step paid only a mover still up). An idle dummy far off keeps the enemy side in the fight once the orc
        /// is dying, so its turn end is traced.
        /// </summary>
        private static ScenarioDef MoveSpentWhenAoOStopsItAi()
        {
            Vector2Int orcAt = new Vector2Int(10, 10);
            return Rules("rules/ai-move-spent-when-aoo-stops-it-ai", "An AI move stopped by an attack of opportunity stays spent (PHB p.137-138; AI-076, D3)")
                .Covers("AI-076", "D3", "PHB p.137", "PHB p.138", "batch 13 step 10")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", orcAt.x, orcAt.y, Control.Scripted)
                .Npc("far", "target_dummy", 18, 2, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 11, 10, Control.Scripted)
                .Hp("orc", 1)
                .Tweak("orc", EmptyBackpack)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Force(20, 19, null, -1)
                .Initiative("hero", "orc", "far")
                .Turn("hero", 1, Step.Pass())
                .Turn("orc", 1,
                    Step.Assert("the orc may move and has its move action", ctx =>
                    {
                        CharacterController o = ctx.Get("orc");
                        return MovementService.CanStartMovement(o, MoveKind.Move).Ok && o.Actions.HasMoveAction;
                    }),
                    Step.Move(6, 10))
                .Expect("The hero's attack of opportunity hits the orc as it leaves its square", v =>
                {
                    int hits = v.Of("aoo").Count(e => e.Round == 1 && e.Str("by") == "hero" && e.Str("target") == "orc" && e.Get("hit") is bool h && h);
                    return hits >= 1 ? ExpectResult.Pass(hits + " AoO hit(s)") : ExpectResult.Fail("no AoO hit by the hero on the orc");
                })
                .Expect("The orc is dropped (dying) and its walk stopped where it began", v =>
                {
                    JsonObj fin = v.Final("orc");
                    int hp = fin != null && fin.Get("hp") is int h ? h : 999;
                    Vector2Int? p = Pos(fin);
                    return hp < 0 && p == orcAt ? ExpectResult.Pass("hp " + hp + ", at (10,10)") : ExpectResult.Fail("hp " + hp + ", at " + p);
                })
                .Expect("The stopped move is spent: paid when the movement started (D3)", v =>
                {
                    JsonObj econ = Econ(v, "orc", 1);
                    if (econ == null) return ExpectResult.Fail("no turn end");
                    return Flag(econ, "move") || Flag(econ, "conv")
                        ? ExpectResult.Pass("move spent")
                        : ExpectResult.Fail("move " + Flag(econ, "move") + ", conv " + Flag(econ, "conv"));
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── GRID-029: a move that stops in a space it may only pass (PHB p.148) ──

        private static void Enlarged(CharacterController c)
        {
            RulesScenarios.StripOffHand(c);
            SpellDatabase.Init();
            SpellData spell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.ENLARGE_PERSON);
            if (spell != null && c.StatusEffectManager != null)
                c.StatusEffectManager.AddEffect(spell.Clone(), "ScenarioHarness", 1);
            Sturdy(c);
        }

        private static void SturdyNoAoO(CharacterController c)
        {
            Sturdy(c);
            c.Stats.CanMakeAttacksOfOpportunity = false;
        }

        /// <summary>Every attack roll 19 and every free trip won by the wolf (MM p.283): its attack of opportunity trips.</summary>
        private static ScenarioBuilder WolfAlwaysTrips(ScenarioBuilder b)
            => b.Force(20, 20, "Trip Strength check", -1).Force(20, 2, "Trip defense check", -1).Force(20, 19, null, -1);

        private static Func<TraceView, ExpectResult> Ends(string key, int x, int y)
            => v =>
            {
                Vector2Int? p = Pos(v.Final(key));
                return p == new Vector2Int(x, y) ? ExpectResult.Pass(key + " at " + p) : ExpectResult.Fail(key + " at " + p + ", expected (" + x + ", " + y + ")");
            };

        private static Func<TraceView, ExpectResult> PutBackOnce(string name)
            => v => v.Log(name + " cannot end its movement in another creature's space").Count() == 1
                ? ExpectResult.Pass("put back once") : ExpectResult.Fail("no single put-back line for " + name);

        private static Func<TraceView, ExpectResult> Tripped(string by, string key)
            => v =>
            {
                TraceEvent aoo = v.AoOs(by, key, "movement").FirstOrDefault();
                TraceEvent prone = v.Conds(key, CombatConditionType.Prone).FirstOrDefault(e => e.Bool("added"));
                return aoo != null && prone != null ? ExpectResult.Pass("one movement AoO, prone", aoo.Seq, prone.Seq)
                    : ExpectResult.Fail("AoO " + (aoo != null) + ", prone " + (prone != null));
            };

        /// <summary>No two of the living creatures <paramref name="keys"/> share a square of their whole spaces.</summary>
        private static bool SpacesApart(ScenarioContext ctx, params string[] keys)
        {
            var held = new HashSet<Vector2Int>();
            foreach (string k in keys)
                foreach (Vector2Int sq in ctx.Get(k).GetOccupiedSquares())
                    if (!held.Add(sq))
                        return false;
            return true;
        }

        /// <summary>
        /// GRID-029 (PHB p.148, Ending Your Movement and Accidentally Ending Movement in an Illegal Space): a Large mover at
        /// (10,7), the Ui one at (10,8), walks north through a Large ally's space (10-11, 10-11) to (10,12), the only route its speed allows. A wolf
        /// at (12,11) gets its attack of opportunity when the mover leaves (10,9), where the mover's upper squares already
        /// lie in the ally's space, and trips it: the mover is put back at (10,8), its last legal space, prone, its move
        /// spent. Before the fix the two stayed in one another. AI: a Scripted ogre (the NPC turn path), the wolf on the
        /// party's side. Ui: a fighter under Enlarge Person (PHB p.226) through the Move button.
        /// </summary>
        private static ScenarioDef LargeTrippedInAllySpace(bool ui)
        {
            string key = ui ? "hero" : "ogre";
            ScenarioBuilder b = Rules(ui ? "rules/illegal-end-large-tripped-in-ally-ui" : "rules/illegal-end-large-tripped-in-ally-ai",
                    "A Large " + (ui ? "Ui fighter" : "ogre") + " tripped inside a Large ally's space goes back to its last legal space (PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 8, Control.Ui)
                 .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Friend", 2)), 10, 10, Control.Idle)
                 .Npc("wolf", "wolf", 12, 11, Control.Scripted)
                 .Tweak("hero", Enlarged)
                 .Tweak("friend", Enlarged);
            else
                b.Npc("ogre", "ogre", 10, 7, Control.Scripted)
                 .Npc("friend", "ogre", 10, 10, Control.Idle)
                 .Npc("wolf", "wolf", 12, 11, Control.Scripted, CharacterTeam.Player)
                 .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Far", 2)), 2, 18, Control.Idle)
                 .Tweak("ogre", Sturdy)
                 .Tweak("friend", Sturdy);
            WolfAlwaysTrips(b).Tweak("wolf", Sturdy).Initiative("wolf", key, "friend").Turn("wolf", 0, Step.Pass());
            var steps = new List<Step>
            {
                Step.Assert("fixture: mover and ally are Large and apart", ctx =>
                    ctx.Get(key).GetOccupiedSquares().Count == 4 && ctx.Get("friend").GetOccupiedSquares().Count == 4 && SpacesApart(ctx, key, "friend")),
                Step.Move(10, 12),
            };
            if (ui)
                steps.Add(Step.AnswerAoO(AoOAnswer.Proceed));
            steps.Add(Step.Assert("after the move the two spaces do not meet", ctx => SpacesApart(ctx, key, "friend", "wolf")));
            return b.Turn(key, 1, steps.ToArray())
                .Expect("The mover's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller(key, ui ? "ui" : "scripted"))
                .Expect("The wolf's attack of opportunity trips it on the way", Tripped("wolf", key))
                .Expect("It ends at (10,8), its last legal space", Ends(key, 10, 8))
                .Expect("The log says it is put back (PHB p.148)", PutBackOnce(ui ? "Hero" : "Ogre"))
                .Expect("Its move action is spent", v => Flag(Econ(v, key, 1), "move") ? ExpectResult.Pass("spent") : ExpectResult.Fail("not spent"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// GRID-029 for the overrun's move (PHB p.148, p.157): a Ui fighter at (8,10) overruns the orc at (10,10) through an
        /// ally's square, (9,10). The wolf at (10,11) trips it as it leaves the ally's square, before the attempt: it is put
        /// back at (8,10). Before the fix an overrunner an attack of opportunity stopped stayed in the ally's square.
        /// </summary>
        private static ScenarioDef OverrunTrippedInAllySpaceUi()
        {
            return WolfAlwaysTrips(Rules("rules/illegal-end-overrun-tripped-in-ally-ui", "An overrunner tripped in an ally's square goes back to its last legal one (PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "PHB p.157")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6, "Power Attack", "Improved Overrun")), 8, 10, Control.Ui)
                .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Friend", 2)), 9, 10, Control.Idle)
                .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                .Npc("wolf", "wolf", 10, 11, Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Tweak("friend", Sturdy)
                .Tweak("orc", SturdyNoAoO)
                .Tweak("wolf", Sturdy))
                .Initiative("wolf", "orc", "hero", "friend")
                .Turn("wolf", 0, Step.Pass())
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 1, Step.OverrunTo(11, 10))
                .Expect("The wolf's attack of opportunity trips the hero", Tripped("wolf", "hero"))
                .Expect("No overrun check is made", v => v.Maneuvers("hero", SpecialAttackType.Overrun).Any() ? ExpectResult.Fail("a check") : ExpectResult.Pass("none"))
                .Expect("It ends at (8,10), its last legal square", Ends("hero", 8, 10))
                .Expect("The log says it is put back (PHB p.148)", PutBackOnce("Hero"))
                .Build();
        }

        /// <summary>
        /// GRID-029 for a grapple's move (PHB p.148, p.156): a Ui fighter drags its grapple partner west from (11,10) through
        /// an ally's square, (10,10), toward (9,10). The wolf at (9,11) trips it as it leaves the ally's square: it is put
        /// back at (11,10), still grappling, and the orc stays with it.
        /// </summary>
        private static ScenarioDef GrappleDragTrippedInAllySpaceUi()
        {
            return Rules("rules/illegal-end-grapple-drag-tripped-ui", "A grappler tripped in an ally's square while dragging goes back to its last legal one (PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "PHB p.156")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6, "Improved Grapple")), 12, 10, Control.Ui)
                .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Friend", 2)), 10, 10, Control.Idle)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Npc("wolf", "wolf", 9, 11, Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Tweak("friend", SturdyNoAoO)
                .Tweak("orc", SturdyNoAoO)
                .Tweak("wolf", Sturdy)
                .Initiative("hero", "friend", "orc", "wolf")
                .Force(20, 20, "Trip Strength check", -1)
                .Force(20, 2, "Trip defense check", -1)
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 2)
                .Force(20, 1, "Grapple check", -1)
                .Force(20, 20, "(attacker)", 1)
                .Force(20, 1, "(defender)", 1)
                .Force(20, 19, null, -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("hero", 2,
                    Step.GrappleMove(9, 10),
                    Step.Assert("the hero still grapples and shares no square with its ally", ctx =>
                        ctx.Get("hero").IsGrappling() && SpacesApart(ctx, "hero", "friend")))
                .Turn("orc", 0, Step.Pass())
                .Turn("wolf", 0, Step.Pass())
                .Expect("The wolf's attack of opportunity trips the hero", Tripped("wolf", "hero"))
                .Expect("The hero ends at (11,10), its last legal square", Ends("hero", 11, 10))
                .Expect("The log says it is put back (PHB p.148)", PutBackOnce("Hero"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// GRID-029 for an overrun's other stops (PHB p.148; only a lost block goes back the way it came, PHB p.157-158): a
        /// Large Ui fighter at (8,10) wins its overrun of the orc at (10,10) and is in the orc's space, at (10,10), when a
        /// failed Balance check bars the greased column x 11 (PHB p.237). (8,10), its start, is two squares off and
        /// (9,11), free and out of the grease, one: it ends at (9,11).
        /// </summary>
        private static ScenarioDef OverrunRefusedStepInFoesSpaceUi()
        {
            return Rules("rules/illegal-end-overrun-refused-step-ui", "An overrunner whose next step is refused inside the space it won ends in the closest legal space (PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "PHB p.157")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6, "Power Attack", "Improved Overrun")), 8, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                .Tweak("hero", Enlarged)
                .Tweak("orc", SturdyNoAoO)
                .Initiative("orc", "hero")
                .Force(20, 20, "Overrun attack roll")
                .Force(20, 1, "Overrun defense roll")
                .Force(20, 1, GreaseAreaEffect.BalanceDiceContext, -1)
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("a greased column at x 11", ctx =>
                    {
                        ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(11, 10)), 10, 11, ctx.Get("orc"),
                            SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.GREASE), new HashSet<Vector2Int>(Enumerable.Range(4, 14).Select(y => new Vector2Int(11, y))));
                        return true;
                    }),
                    Step.Wait(3),
                    Step.OverrunTo(11, 10),
                    Step.Assert("the hero shares no square with the orc", ctx => SpacesApart(ctx, "hero", "orc")))
                .Expect("The overrun is won", v => v.Maneuvers("hero", SpecialAttackType.Overrun).Any(e => e.Bool("success"))
                    ? ExpectResult.Pass("won") : ExpectResult.Fail("no won overrun check"))
                .Expect("It ends at (9,11), the closest legal space", Ends("hero", 9, 11))
                .Expect("The log says it is put back (PHB p.148)", PutBackOnce("Hero"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// GRID-029, delegated RAW reading 2026-12-23 (PHB p.148, p.156): the fixture of LargeTrippedInAllySpace with a choker
        /// (Improved Grab, MM p.35) at (12,12) for the wolf. Its attack of opportunity as the Large mover leaves (10,11), its
        /// lower squares still in the Large ally's space, grabs it: the grapple gives no right to the ally's space, so the mover
        /// is put in the closest legal space, (9,12) (its last legal one, (10,8), is three squares off), and the choker comes
        /// along and grapples on.
        /// </summary>
        private static ScenarioDef LargeGrabbedInAllySpace(bool ui)
        {
            string key = ui ? "hero" : "ogre";
            ScenarioBuilder b = Rules(ui ? "rules/illegal-end-large-grabbed-in-ally-ui" : "rules/illegal-end-large-grabbed-in-ally-ai",
                    "A Large " + (ui ? "Ui fighter" : "ogre") + " grabbed inside a Large ally's space ends in the closest legal space, still grappled (PHB p.148, p.156; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "PHB p.156", "MM p.35")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 8, Control.Ui)
                 .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Friend", 2)), 10, 10, Control.Idle)
                 .Npc("choker", "choker", 12, 12, Control.Scripted)
                 .Tweak("hero", Enlarged)
                 .Tweak("friend", Enlarged);
            else
                b.Npc("ogre", "ogre", 10, 7, Control.Scripted)
                 .Npc("friend", "ogre", 10, 10, Control.Idle)
                 .Npc("choker", "choker", 12, 12, Control.Scripted, CharacterTeam.Player)
                 .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Far", 2)), 2, 18, Control.Idle)
                 .Tweak("ogre", Sturdy)
                 .Tweak("friend", Sturdy);
            var steps = new List<Step> { Step.Move(10, 12) };
            steps.Add(Step.Assert("the mover is grappled by the choker, which came along, and shares no square with its ally", ctx =>
                ctx.Get(key).IsGrapplingWith(ctx.Get("choker")) && ctx.Get(key).GetMinimumDistanceToTarget(ctx.Get("choker")) == 0
                && SpacesApart(ctx, key, "friend") && SpacesApart(ctx, "choker", "friend")));
            return b.Tweak("choker", Sturdy)
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(20, 19, null, -1)
                .Initiative("choker", key, "friend")
                .Turn("choker", 0, Step.Pass())
                .Turn(key, 1, steps.ToArray())
                .Expect("The mover's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller(key, ui ? "ui" : "scripted"))
                .Expect("The choker makes an attack of opportunity on the way", v => v.AoOs("choker", key, "movement").Any()
                    ? ExpectResult.Pass("made") : ExpectResult.Fail("none"))
                .Expect("It ends at (9,12), the closest legal space", Ends(key, 9, 12))
                .Expect("The log says it is put back (PHB p.148)", PutBackOnce(ui ? "Hero" : "Ogre"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// A creature that holds another with one body part moves with it (MM p.310), and the held creature's space is no
        /// illegal end for it (GRID-029): the holder walks four squares in the open, ends where it meant to and still holds.
        /// AI: a Large mantis on the NPC turn path, whose move is one segment, so the held creature lands in its space. Ui: a
        /// Medium fighter through the Move button, step by step.
        /// </summary>
        private static ScenarioDef HolderWalksFree(bool ui)
        {
            string key = ui ? "hero" : "mantis";
            ScenarioBuilder b = Rules(ui ? "rules/illegal-end-holder-walks-ui" : "rules/illegal-end-holder-walks-ai",
                    "A " + (ui ? "Ui" : "Large scripted") + " holder walks with the creature it holds and is not put back for it (MM p.310, PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "MM p.310")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6)), 10, 10, Control.Ui)
                 .Npc("held", "goblin", 9, 10, Control.Scripted)
                 .Tweak("hero", c =>
                 {
                     RulesScenarios.StripAllWeapons(c);
                     c.Stats.NaturalAttacks.Clear();
                     c.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true });
                     c.Stats.HasImprovedGrab = true;
                     c.Stats.ImprovedGrabTriggerAttackName = "Bite";
                 });
            else
                b.Npc("mantis", "giant_praying_mantis", 10, 10, Control.Scripted)
                 .Pc("held", ActorSource.Stats(() => RulesScenarios.Fighter("Held", 2)), 9, 10, Control.Scripted);
            return b.Tweak("held", SturdyNoAoO)
                .Initiative(key, "held")
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Turn("held", 0, Step.Pass())
                .Turn(key, 1,
                    Step.Assert("fixture: it holds with one body part and is not grappled", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        c.ResolveImprovedGrabFreeAttempt(ctx.Get("held"), c.GetNaturalAttackByWeaponName(ui ? "Bite" : "Claws"), holdWithBodyPart: true);
                        ctx.Note("holder at " + c.GridPosition + ", held at " + ctx.Get("held").GridPosition);
                        return c.IsHoldingWithImprovedGrab() && !c.IsGrappling();
                    }),
                    Step.Move(13, 10),
                    Step.Assert("it still holds, and the held creature is within its reach", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        return c.TryGetImprovedGrabHold(out CharacterController h, out _) && h == ctx.Get("held")
                            && c.GetMinimumDistanceToTarget(h) <= Mathf.Max(1, c.Stats.NaturalReachSquares);
                    }))
                .Expect("The holder's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller(key, ui ? "ui" : "scripted"))
                .Expect("It ends at (13,10), its destination", Ends(key, 13, 10))
                .Expect("Nobody is put back", Expect.None("log", e => (e.Str("text") ?? "").Contains("cannot end its movement")))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// GameManager.EndMoveInLegalSpace asked directly for the cases a walk seldom gives (PHB p.148; GRID-029): two ogres
        /// put on overlapping spaces. A helpless ally's space is a legal end, and the last legal space of the path when the
        /// mover went on from it; not for a charge (owner interpretation 2026-10-29). A mover whose starting space was shared
        /// too goes to the closest legal space; a rat swarm may end over an enemy and over an ally (MM p.316); a space past
        /// a Wall of Force is no closer legal space (PHB p.298).
        /// </summary>
        private static ScenarioDef IllegalEndSpaceCases()
        {
            void Put(ScenarioContext ctx, string key, int x, int y)
            {
                CharacterController c = ctx.Get(key);
                ctx.Gm.Grid.ClearCreatureOccupancy(c);
                c.GridPosition = new Vector2Int(x, y);
                ctx.Gm.Grid.SetCreatureOccupancy(c, c.GridPosition, c.GetVisualSquaresOccupied());
            }

            // The mover walked from "from" one square to "at", where it stopped; true when it then stands at "want".
            // (endsCharge: a charge's end; through: the squares it walked before "at", after the start.)
            bool Case(ScenarioContext ctx, string key, Vector2Int from, Vector2Int at, Vector2Int want, bool endsCharge = false, params Vector2Int[] through)
            {
                Put(ctx, key, at.x, at.y);
                CharacterController c = ctx.Get(key);
                ctx.Gm.EndMoveInLegalSpace(c, from, new List<Vector2Int>(through) { at }, endsCharge: endsCharge);
                if (c.GridPosition != want)
                    ctx.Note(key + " at " + c.GridPosition + ", expected " + want);
                return c.GridPosition == want;
            }

            Vector2Int V(int x, int y) => new Vector2Int(x, y);
            return Rules("rules/illegal-end-space-cases", "Who may end a move in an occupied space, and where the others are put (PHB p.148; GRID-029)")
                .Covers("GRID-029", "PHB p.148", "MM p.316")
                .MaxRounds(1)
                .Npc("ogre", "ogre", 10, 7, Control.Scripted)
                .Npc("friend", "ogre", 10, 10, Control.Idle)
                .Npc("swarm", "rat_swarm", 15, 15, Control.Idle)
                .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("Far", 2)), 2, 18, Control.Idle)
                .Initiative("ogre", "friend", "swarm", "far")
                .Turn("ogre", 1,
                    Step.Assert("one corner of the space in an ally's: put back at the start", ctx => Case(ctx, "ogre", V(10, 8), V(9, 9), V(10, 8))),
                    Step.Assert("beside the ally: a legal end, left alone", ctx => Case(ctx, "ogre", V(10, 7), V(10, 8), V(10, 8))),
                    Step.Assert("the start shared too: the closest legal space", ctx =>
                    {
                        Case(ctx, "ogre", V(10, 9), V(9, 9), V(9, 9));
                        return ctx.Get("ogre").GridPosition != V(9, 9) && SquareGridUtils.GetDistance(ctx.Get("ogre").GridPosition, V(9, 9)) == 1
                            && SpacesApart(ctx, "ogre", "friend");
                    }),
                    Step.Assert("a helpless ally's space is a legal end, but not a charge's", ctx =>
                    {
                        ctx.Get("friend").ApplyCondition(CombatConditionType.Paralyzed, 1, "fixture");
                        bool stays = Case(ctx, "ogre", V(10, 8), V(10, 9), V(10, 9))
                            && Case(ctx, "ogre", V(10, 8), V(10, 9), V(10, 8), endsCharge: true);
                        ctx.Get("friend").RemoveCondition(CombatConditionType.Paralyzed);
                        return stays;
                    }),
                    Step.Assert("the last legal space is a helpless creature's: put back there, no farther", ctx =>
                    {
                        Put(ctx, "ogre", 12, 10);
                        ctx.Get("friend").ApplyCondition(CombatConditionType.Paralyzed, 1, "fixture");
                        bool back = Case(ctx, "far", V(9, 10), V(12, 10), V(11, 10), false, V(10, 10), V(11, 10));
                        ctx.Get("friend").RemoveCondition(CombatConditionType.Paralyzed);
                        Put(ctx, "far", 2, 18);
                        Put(ctx, "ogre", 10, 7);
                        return back;
                    }),
                    Step.Assert("a swarm over an enemy stays", ctx => Case(ctx, "swarm", V(4, 18), V(2, 18), V(2, 18))),
                    Step.Assert("a swarm over an ally stays too", ctx => Case(ctx, "swarm", V(12, 10), V(11, 10), V(11, 10))),
                    Step.Assert("the fixture's creatures stand apart again", ctx =>
                    {
                        Put(ctx, "ogre", 10, 7);
                        Put(ctx, "swarm", 15, 15);
                        return SpacesApart(ctx, "ogre", "friend", "swarm", "far");
                    }),
                    Step.Assert("a free space past a Wall of Force is no closer: back to the start", ctx =>
                    {
                        Vector2Int[] ring = Enumerable.Range(9, 4).SelectMany(x => Enumerable.Range(9, 4).Select(y => V(x, y)))
                            .Where(c => c.x == 9 || c.x == 12 || c.y == 9 || c.y == 12).ToArray();
                        bool back = Case(ctx, "far", V(8, 10), V(11, 10), V(10, 9)) // with no wall the nearest free square
                            && MovementStepHookScenarios.PlaceWallOfForce(ring) && Case(ctx, "far", V(8, 10), V(11, 10), V(8, 10));
                        Put(ctx, "far", 2, 18);
                        return back;
                    }))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }
    }
}
#endif
