#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 6 (docs/designs/mm_specials_batch16.md: rule R13, delegated RAW readings DR8 and DR13; GRID-027):
    /// falling, the Fly spell and Levitate. Creatures are placed at a height through the scenario seam
    /// (ScenarioBuilder.Elevation, step 3) until step 7 lets them climb.
    /// <list type="bullet">
    /// <item>rules/paralyzed-flier-falls-ai, -ui: a wizard's Hold Person (Scripted, the AI cast path; or the Ui spell menu)
    /// paralyzes an orc flying 20 ft. up; it falls to the ground and takes 2d6 (PHB p.311, DMG p.303, DR13).</item>
    /// <item>rules/fly-spell-pc-crosses-grease-ui, rules/fly-spell-crosses-grease-ai: a Ui (or Scripted, the AI cast path)
    /// wizard casts Fly on itself (PHB p.232) and flies over a grease band with no Balance check at its new 60-ft. fly
    /// speed (DR7, DR12).</item>
    /// <item>rules/fly-spell-ends-aloft-descends, -descends-ui, -falls: a Scripted (or Ui) wizard's Fly ends 130 ft. up
    /// (under an open 200-ft. sky): it floats down 60 ft. at once and rolls 1d6 rounds; with 3 rounds it lands safely,
    /// with 1 it falls the last 70 ft. (7d6) at its next turn (PHB p.232).</item>
    /// <item>rules/stall-recovery-spends-turn, -ui: an average flier 400 ft. up (an open 500-ft. sky) is dazed at its turn's
    /// end, stalls and drops 150 ft. (DMG p.20, DR13); at its next turn it spends the whole turn recovering: the Scripted
    /// one makes the DC 20 Reflex save (forced natural 20), the Ui one fails it (natural 1) and falls the last 250 ft.,
    /// taking 20d6 for the whole 400 ft. (batch 16 step 6 review).</item>
    /// <item>rules/trip-flier-lands-prone, -ui: a fighter trips an orc flying 5 ft. up (DR8): it is prone, falls the 5 ft.
    /// (no damage under 10 ft., DMG p.303) and lies prone on the ground. A flier tripped at 0 ft. is prone where it is
    /// (rules/stability-lost-while-flying).</item>
    /// <item>rules/levitate-move-ai, -ui: a wizard casts Levitate on itself and rises 15 ft. as a move action (PHB p.248),
    /// the catalog's levitate-move entry through RunAIAction or the PC runner; it does not fall.</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> FallingStep6()
        {
            yield return S("paralyzed-flier-falls-ai", () => ParalyzedFlierFalls(ui: false));
            yield return S("paralyzed-flier-falls-ui", () => ParalyzedFlierFalls(ui: true));
            yield return S("fly-spell-pc-crosses-grease-ui", () => FlySpellCrossesGrease(ui: true));
            yield return S("fly-spell-crosses-grease-ai", () => FlySpellCrossesGrease(ui: false));
            yield return S("fly-spell-ends-aloft-descends", () => FlySpellEndsAloft(rounds: 3, ui: false));
            yield return S("fly-spell-ends-aloft-descends-ui", () => FlySpellEndsAloft(rounds: 3, ui: true));
            yield return S("fly-spell-ends-aloft-falls", () => FlySpellEndsAloft(rounds: 1, ui: false));
            yield return S("stall-recovery-spends-turn", () => StallRecoverySpendsTurn(ui: false));
            yield return S("stall-recovery-spends-turn-ui", () => StallRecoverySpendsTurn(ui: true));
            yield return S("trip-flier-lands-prone", () => TripFlierLandsProne(ui: false));
            yield return S("trip-flier-lands-prone-ui", () => TripFlierLandsProne(ui: true));
            yield return S("levitate-move-ai", () => LevitateMove(ui: false));
            yield return S("levitate-move-ui", () => LevitateMove(ui: true));
        }

        private static ScenarioBuilder FallingRules6(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "elevation", "falling").Covers("GRID-027", "batch 16 step 6", "R13", "DR13", "PC_NPC_PARITY");

        /// <summary>A fly speed of 60 ft. (good), as a fly spell's (PHB p.232), unable to make attacks of opportunity.</summary>
        private static void FallingFlier(CharacterController c)
        {
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
            c.Stats.CanMakeAttacksOfOpportunity = false;
        }

        private static string FallMarks(TraceView v, string key)
            => string.Join(";", v.Specials(SpecialTrace.Fall, key).Select(m => m.Detail));

        private static int DiceCount(TraceView v, string ctx)
            => v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(ctx));

        // -- rules/paralyzed-flier-falls-ai, -ui --

        private static ScenarioDef ParalyzedFlierFalls(bool ui)
        {
            string id = ui ? "rules/paralyzed-flier-falls-ui" : "rules/paralyzed-flier-falls-ai";
            return FallingRules6(id, (ui ? "A Ui" : "An AI-path") + " Hold Person paralyzes an orc flying 20 ft. up: it falls and takes 2d6 (PHB p.311, DMG p.303; DR13)")
                .Covers("PHB p.311", "DMG p.303", "PHB p.241")
                .MaxRounds(1)
                .RecordDice()
                .Pc("wizard", ActorSource.Stats(() => Wizard("Hold Wizard", 5)), 2, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 8, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 3, SpellNames.HOLD_PERSON))
                .Tweak("orc", c => { Fails(c); FallingFlier(c); })
                .Tweak("dummy", Sturdy)
                .Elevation("orc", 20)
                .Initiative("wizard", "orc", "dummy")
                .Force(6, 3, FallingRules.FallDiceContext, -1)
                .Turn("wizard", 1,
                    Step.Assert("record: the orc flies 20 ft. up and does not fall", ctx =>
                    {
                        ctx.Gm.Grid.CeilingFeet = 60;
                        CharacterController orc = ctx.Get("orc");
                        RecordHp(ctx, "orc");
                        Fact(ctx, "before", orc.ElevationFeet + "|" + AerialMovementRules.IsFlying(orc) + "|" + FallingRules.ShouldFall(orc));
                        return true;
                    }),
                    Step.Cast(SpellNames.HOLD_PERSON, "orc"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController orc = ctx.Get("orc");
                        FactHpLost(ctx, "fall", "orc");
                        Fact(ctx, "after", orc.ElevationFeet + "|" + orc.HasCondition(CombatConditionType.Paralyzed) + "|" + orc.HasCondition(CombatConditionType.Prone));
                        return true;
                    }))
                .Expect("The caster's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("wizard", ui ? "ui" : "scripted"))
                .Expect("The cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                .Expect("Fixture: the orc flies 20 ft. up and does not fall", FactIs("before", "20|True|False"))
                .Expect("Paralyzed, it falls to the ground (PHB p.311; DR13) and is not prone (delegated RAW reading, DMG p.303)", FactIs("after", "0|True|False"))
                .Expect("The fall is marked: 20 ft. (paralyzed)", v =>
                {
                    string marks = FallMarks(v, "orc");
                    return marks == "20 ft (paralyzed)" ? ExpectResult.Pass(marks) : ExpectResult.Fail("marks '" + marks + "'");
                })
                .Expect("It takes 2d6 falling damage (two dice, 3 each: 6; DMG p.303)", v =>
                {
                    int dice = DiceCount(v, FallingRules.FallDiceContext);
                    string lost = FactOf(v, "fall.lost.orc");
                    return dice == 2 && lost == "6" ? ExpectResult.Pass("2 dice, lost 6") : ExpectResult.Fail(dice + " dice, lost " + lost);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // -- rules/fly-spell-pc-crosses-grease-ui, rules/fly-spell-crosses-grease-ai --

        private static ScenarioDef FlySpellCrossesGrease(bool ui)
        {
            string id = ui ? "rules/fly-spell-pc-crosses-grease-ui" : "rules/fly-spell-crosses-grease-ai";
            return FallingRules6(id, (ui ? "A Ui" : "An AI-path") + " wizard casts Fly on itself and flies over grease at 60 ft. with no Balance check (PHB p.232, p.237; DR7)")
                .Covers("PHB p.232", "PHB p.237", "PHB p.148", "DR7")
                .MaxRounds(1)
                .RecordDice()
                .Pc("greaser", ActorSource.Stats(() => Wizard("Grease Wizard", 3)), 2, 2, Control.Idle)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Fly Wizard", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 2, 18, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 3, SpellNames.FLY))
                .Initiative("greaser", "wizard", "orc")
                .Force(20, 1, null, -1)
                .Turn("wizard", 1,
                    Step.Assert("the grease band is laid; the wizard cannot fly yet", ctx =>
                    {
                        var cells = new HashSet<Vector2Int>();
                        for (int x = 12; x <= 13; x++)
                            for (int y = 8; y <= 13; y++)
                                cells.Add(new Vector2Int(x, y));
                        ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(12, 10)), 10, 11, ctx.Get("greaser"),
                            SpellDatabase.GetSpell(SpellNames.GREASE), cells);
                        Fact(ctx, "before", AerialMovementRules.CanFly(ctx.Get("wizard").Stats));
                        return true;
                    }),
                    Step.Wait(3),
                    Step.Cast(SpellNames.FLY, "wizard"),
                    Step.Assert("the wizard flies, at 60 ft.", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "fly", c.Stats.FlySpellActive + "|" + AerialMovementRules.IsFlying(c) + "|" + c.Stats.SpeedFeetFor(MovementMode.Fly)
                            + "|" + AerialMovementRules.EffectiveManeuverability(c.Stats) + "|" + MovementService.SingleMoveBudgetSquares(c));
                        Fact(ctx, "greaseDifficult", MovementTerrain.IsDifficultTerrain(c, new Vector2Int(12, 10)) + "|" + ctx.Gm.IsDifficultTerrain(new Vector2Int(12, 10)));
                        return true;
                    }),
                    Step.Move(15, 10),
                    Step.Assert("after the move", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "pos", c.GridPosition.x + "," + c.GridPosition.y + "|" + c.HasCondition(CombatConditionType.Prone));
                        return true;
                    }))
                .Expect("The wizard's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("wizard", ui ? "ui" : "scripted"))
                .Expect("The cast and the move ran", Expect.All(Expect.StepStatus("wizard", 1, "Cast", 0, "done"), Expect.StepStatus("wizard", 1, "Move", 0, "done")))
                .Expect("Before the spell the wizard cannot fly", FactIs("before", "False"))
                .Expect("Fly gives 60 ft., good, and the wizard flies low (12 squares a move; PHB p.232, DR7)", FactIs("fly", "True|True|60|Good|12"))
                .Expect("The greased squares are difficult for a walker, not for the flier", FactIs("greaseDifficult", "False|True"))
                .Expect("It crosses to (15,10) and stands", FactIs("pos", "15,10|False"))
                .Expect("No Balance check and no Reflex save (PHB p.237; DR7)", v =>
                {
                    int balance = DiceCount(v, GreaseAreaEffect.BalanceDiceContext), reflex = DiceCount(v, GreaseAreaEffect.ReflexDiceContext);
                    return balance == 0 && reflex == 0 ? ExpectResult.Pass("no grease roll") : ExpectResult.Fail(balance + " Balance, " + reflex + " Reflex");
                })
                .Expect("The move is marked a flying move", v => v.Specials(SpecialTrace.FlightMove, "wizard").Count > 0
                    ? ExpectResult.Pass("flight-move mark") : ExpectResult.Fail("no flight-move mark"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // -- rules/fly-spell-ends-aloft-descends, -falls --

        private static ScenarioDef FlySpellEndsAloft(int rounds, bool ui)
        {
            bool lands = rounds >= 3;
            string id = (lands ? "rules/fly-spell-ends-aloft-descends" : "rules/fly-spell-ends-aloft-falls") + (ui ? "-ui" : "");
            ScenarioBuilder b = FallingRules6(id, lands
                    ? "A fly spell that ends 130 ft. up floats its subject down 60 ft. a round; with 3 rounds of descent it lands safely (PHB p.232)"
                    : "A fly spell that ends 130 ft. up floats its subject down 60 ft.; with 1 round of descent it falls the last 70 ft. (7d6; PHB p.232, DMG p.303)")
                .Covers("PHB p.232", "DMG p.303")
                .MaxRounds(lands ? 3 : 2)
                .RecordDice()
                .Pc("wizard", ActorSource.Stats(() => Wizard("Fly Wizard", 5)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("wizard", c => { AddWizardSlot(c, 3, SpellNames.FLY); c.Stats.AdjustMaxHP(100); c.Stats.CurrentHP += 100; })
                .Tweak("dummy", Sturdy)
                .Initiative("wizard", "dummy")
                .Force(6, rounds, FallingRules.DescentDiceContext, 1)
                .Force(6, 3, FallingRules.FallDiceContext, -1)
                .Turn("wizard", 1,
                    Step.Cast(SpellNames.FLY, "wizard"),
                    Step.Assert("under an open sky, the wizard is placed 130 ft. up, then its fly spell ends", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        ctx.Gm.Grid.CeilingFeet = 200;
                        c.SetElevation(130, "scenario");
                        RecordHp(ctx, "wizard");
                        bool flying = AerialMovementRules.IsFlying(c) && !FallingRules.ShouldFall(c);
                        ActiveSpellEffect fly = c.StatusEffectManager != null ? c.StatusEffectManager.ActiveEffects.FirstOrDefault(e => e.SpellId == SpellNames.FLY) : null;
                        if (fly == null)
                            return false;
                        c.StatusEffectManager.RemoveEffect(fly);
                        Fact(ctx, "ended", flying + "|" + c.Stats.FlySpellActive + "|" + c.ElevationFeet + "|" + c.AerialFall.DescentPending);
                        return true;
                    }),
                    Step.Assert("after the next shared check (GameManager.EvaluateCombatEnd, as after any action)", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        ctx.Gm.EvaluateCombatEnd("scenario");
                        Fact(ctx, "r1", c.ElevationFeet + "|" + c.AerialFall.Descending + "|" + c.AerialFall.DescentRounds);
                        return true;
                    }))
                .Turn("wizard", 2,
                    Step.Assert("round 2", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "r2", c.ElevationFeet);
                        if (!lands)
                            FactHpLost(ctx, "fall", "wizard");
                        return true;
                    }),
                    Step.Pass());
            if (lands)
                b = b.Turn("wizard", 3,
                    Step.Assert("round 3", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "r3", c.ElevationFeet + "|" + c.AerialFall.Active);
                        FactHpLost(ctx, "fall", "wizard");
                        return true;
                    }),
                    Step.Pass());

            b = b.Expect("The wizard's turns are " + (ui ? "Ui turns" : "scripted"), Expect.Controller("wizard", ui ? "ui" : "scripted"))
                .Expect("The cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                .Expect("With the spell it flies 130 ft. up; its end leaves it aloft, the descent waiting for the next check", FactIs("ended", "True|False|130|True"))
                .Expect("The first 60 ft. at once, then 1d6 rounds (forced " + rounds + ")", FactIs("r1", "70|True|" + rounds));
            if (lands)
            {
                b = b.Expect("Round 2: 60 ft. more, to 10 ft.", FactIs("r2", 10))
                    .Expect("Round 3: it lands safely: no falling damage, no fall", FactsAre(("r3", "0|False"), ("fall.lost.wizard", 0)))
                    .Expect("No falling dice", v => DiceCount(v, FallingRules.FallDiceContext) == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(DiceCount(v, FallingRules.FallDiceContext) + " dice"));
            }
            else
            {
                b = b.Expect("Round 2: its one round spent, it falls the last 70 ft. to the ground", FactIs("r2", 0))
                    .Expect("It takes 7d6 (3 each: 21; DMG p.303)", v =>
                    {
                        int dice = DiceCount(v, FallingRules.FallDiceContext);
                        string lost = FactOf(v, "fall.lost.wizard");
                        return dice == 7 && lost == "21" ? ExpectResult.Pass("7 dice, lost 21") : ExpectResult.Fail(dice + " dice, lost " + lost);
                    })
                    .Expect("The fall is marked: 70 ft. (fly descent ended)", v =>
                    {
                        string marks = FallMarks(v, "wizard");
                        return marks == "70 ft (fly descent ended)" ? ExpectResult.Pass(marks) : ExpectResult.Fail("marks '" + marks + "'");
                    });
            }
            return b.Expect("The checks pass", Expect.AssertsPass()).Build();
        }

        // -- rules/stall-recovery-spends-turn, -ui --

        private static ScenarioDef StallRecoverySpendsTurn(bool ui)
        {
            string id = ui ? "rules/stall-recovery-spends-turn-ui" : "rules/stall-recovery-spends-turn";
            bool recovers = !ui;
            return FallingRules6(id, (ui ? "A Ui" : "An AI-path") + " average flier dazed 400 ft. up stalls, drops 150 ft., and spends its next turn recovering"
                    + (recovers ? " (it makes the DC 20 Reflex save)" : " (it fails the save and falls 250 ft., 20d6 for the whole 400 ft.)") + " (DMG p.20, p.303; DR13)")
                .Covers("DMG p.20", "DMG p.303", "DR13")
                .MaxRounds(2)
                .RecordDice()
                .Pc("flier", ActorSource.Stats(() => RulesScenarios.Fighter("Stall Flier", 4)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("flier", c =>
                {
                    c.Stats.FlySpeedFeet = 60;
                    c.Stats.FlyManeuverability = FlyManeuverability.Average;
                    c.Stats.AdjustMaxHP(200);
                    c.Stats.CurrentHP += 200;
                })
                .Tweak("dummy", Sturdy)
                .Initiative("flier", "dummy")
                .Force(20, recovers ? 20 : 1, FallingRules.StallSaveDiceContext, 1)
                .Force(6, 3, FallingRules.FallDiceContext, -1)
                .Turn("flier", 1,
                    Step.Assert("under an open 500-ft. sky the average flier is 400 ft. up, then dazed", ctx =>
                    {
                        CharacterController c = ctx.Get("flier");
                        ctx.Gm.Grid.CeilingFeet = 500;
                        c.SetElevation(400, "scenario");
                        RecordHp(ctx, "flier");
                        Fact(ctx, "before", c.ElevationFeet + "|" + AerialMovementRules.IsFlying(c) + "|" + AerialMovementRules.EffectiveManeuverability(c.Stats));
                        c.ApplyCondition(CombatConditionType.Dazed, 1, "scenario");
                        return true;
                    }),
                    Step.Pass())
                .Turn("flier", 2,
                    Step.Assert("its recovery turn", ctx =>
                    {
                        CharacterController c = ctx.Get("flier");
                        Fact(ctx, "r2", c.ElevationFeet + "|" + c.AerialFall.Stalled + "|" + c.Actions.NoFurtherActions + "|" + c.Actions.HasMoveAction
                            + "|" + c.Actions.HasStandardAction + "|" + MovementService.CanStartMovement(c, MoveKind.Move).Ok);
                        FactHpLost(ctx, "fall", "flier");
                        return true;
                    }),
                    Step.Pass())
                .Expect("The flier's turns are " + (ui ? "Ui turns" : "scripted"), Expect.Controller("flier", ui ? "ui" : "scripted"))
                .Expect("Fixture: an average flier flying 400 ft. up", FactIs("before", "400|True|Average"))
                .Expect(recovers
                        ? "It recovers at 250 ft. and its turn is spent: no move, no standard action, no movement (DMG p.20)"
                        : "It fails, falls the last 250 ft. to the ground, and its turn is spent (DMG p.20)",
                    FactIs("r2", (recovers ? "250" : "0") + "|False|True|False|False|False"))
                .Expect("One recovery save", v => DiceCount(v, FallingRules.StallSaveDiceContext) == 1
                    ? ExpectResult.Pass("one save") : ExpectResult.Fail(DiceCount(v, FallingRules.StallSaveDiceContext) + " saves"))
                .Expect(recovers ? "The stall's drop is marked: 150 ft." : "The drops are marked: 150 ft., then 250 ft.", v =>
                {
                    string want = recovers ? "150 ft (stalled)" : "150 ft (stalled);250 ft (stalled)";
                    string marks = FallMarks(v, "flier");
                    return marks == want ? ExpectResult.Pass(marks) : ExpectResult.Fail("marks '" + marks + "'");
                })
                .Expect(recovers ? "No falling damage while aloft" : "It takes 20d6 for the whole 400-ft. fall (3 each: 60; DMG p.20, p.303)", v =>
                {
                    int dice = DiceCount(v, FallingRules.FallDiceContext);
                    string lost = FactOf(v, "fall.lost.flier");
                    bool ok = recovers ? dice == 0 && lost == "0" : dice == 20 && lost == "60";
                    return ok ? ExpectResult.Pass(dice + " dice, lost " + lost) : ExpectResult.Fail(dice + " dice, lost " + lost);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // -- rules/trip-flier-lands-prone, -ui --

        private static ScenarioDef TripFlierLandsProne(bool ui)
        {
            string id = ui ? "rules/trip-flier-lands-prone-ui" : "rules/trip-flier-lands-prone";
            return FallingRules6(id, (ui ? "A Ui" : "An AI-path") + " fighter trips an orc flying 5 ft. up: it falls 5 ft. (no damage) and lies prone (DR8; PHB p.158, DMG p.303)")
                .Covers("DR8", "PHB p.158", "DMG p.303", "PHB p.311")
                .MaxRounds(1)
                .RecordDice()
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 6, "Improved Trip", "Improved Bull Rush")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("orc", c => { Sturdy(c); FallingFlier(c); })
                .Tweak("dummy", Sturdy)
                .Elevation("orc", 5)
                .Initiative("fighter", "orc", "dummy")
                .Force(20, 20, "Trip touch attack")
                .Force(20, 20, "Trip Strength check")
                .Force(20, 1, "Trip defense check")
                .Turn("fighter", 1,
                    Step.Assert("record: the orc flies 5 ft. up, within reach", ctx =>
                    {
                        CharacterController orc = ctx.Get("orc");
                        RecordHp(ctx, "orc");
                        Fact(ctx, "before", orc.ElevationFeet + "|" + AerialMovementRules.IsFlying(orc));
                        return true;
                    }),
                    Step.Maneuver(SpecialAttackType.Trip, "orc"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController orc = ctx.Get("orc");
                        Fact(ctx, "after", orc.ElevationFeet + "|" + orc.HasCondition(CombatConditionType.Prone));
                        return true;
                    }))
                .Expect("The fighter's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("fighter", ui ? "ui" : "scripted"))
                .Expect("The maneuver step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("Fixture: the orc flies 5 ft. up", FactIs("before", "5|True"))
                .Expect("Tripped, it falls to the ground and lies prone (DR8)", FactIs("after", "0|True"))
                .Expect("The fall is marked: 5 ft. (prone)", v =>
                {
                    string marks = FallMarks(v, "orc");
                    return marks == "5 ft (prone)" ? ExpectResult.Pass(marks) : ExpectResult.Fail("marks '" + marks + "'");
                })
                .Expect("A 5-ft. fall deals no damage (DMG p.303: 1d6 per 10 ft.)", v =>
                    DiceCount(v, FallingRules.FallDiceContext) == 0 ? ExpectResult.Pass("no falling dice") : ExpectResult.Fail(DiceCount(v, FallingRules.FallDiceContext) + " falling dice"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // -- rules/levitate-move-ai, -ui --

        private static ScenarioDef LevitateMove(bool ui)
        {
            string id = ui ? "rules/levitate-move-ui" : "rules/levitate-move-ai";
            return FallingRules6(id, (ui ? "A Ui" : "An AI-path") + " wizard levitates and rises 15 ft. as a move action (PHB p.248)")
                .Covers("PHB p.248")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Levitate Wizard", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 2, SpellNames.LEVITATE))
                .Tweak("dummy", Sturdy)
                .Initiative("wizard", "dummy")
                .Turn("wizard", 1,
                    Step.Assert("no levitate move before the spell", ctx =>
                    {
                        Fact(ctx, "before", ActionCatalog.Get(ActionIds.LevitateMove).Executor.CanStart(ctx.Get("wizard")).Ok);
                        return true;
                    }),
                    Step.Cast(SpellNames.LEVITATE, "wizard"),
                    Step.Action(ActionIds.LevitateMove, null, "+15"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "after", c.ElevationFeet + "|" + FallingRules.IsLevitating(c) + "|" + FallingRules.ShouldFall(c) + "|" + c.Actions.HasMoveAction);
                        return true;
                    }))
                .Expect("The wizard's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("wizard", ui ? "ui" : "scripted"))
                .Expect("The cast and the levitate move ran", Expect.All(Expect.StepStatus("wizard", 1, "Cast", 0, "done"), Expect.StepStatus("wizard", 1, "Action", 0, "done")))
                .Expect("No levitate move before the spell", FactIs("before", "False"))
                .Expect("It rises to 15 ft., levitating, does not fall, and its move action is spent", FactIs("after", "15|True|False|False"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }
    }
}
#endif
