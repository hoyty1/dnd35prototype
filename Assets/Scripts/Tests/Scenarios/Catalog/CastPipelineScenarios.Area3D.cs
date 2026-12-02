#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 5 (docs/designs/mm_specials_batch16.md: delegated RAW readings DR11, DR12, R16; GRID-027): areas in
    /// three dimensions. Every creature is still on the ground in play, so these scenarios place creatures at a height
    /// through the scenario seam (ScenarioBuilder.Elevation, step 3).
    /// <list type="bullet">
    /// <item>rules/fireball-flier-above-radius-ui: a Ui Fireball aimed at a dummy on the ground (origin on the ground, the
    /// default height) takes a flier 15 ft. up beside its origin and not one 20 ft. up (PHB p.175's count by DR10: the 15-20
    /// ft. layer is 4 squares from the origin, the 20-25 ft. layer 5). -ai: a Scripted caster's AI aim (AreaAimSearch's
    /// raised origins) lifts the origin to the fliers' height and takes all three. rules/fireball-flier-raised-origin-ui:
    /// the PC raises the origin to 15 ft. (DC9's height control, through the harness seam Harness_AreaAimHeightFeet that
    /// stands for PageUp) and takes all three, as the AI's raised aim does: the PC's raised aim, its 3D range and the
    /// Legality stage on the PC path (batch 16 step 5 review).</item>
    /// <item>rules/grease-flier-unaffected and -ui: Grease (PHB p.237) on a 10-ft. square holding a goblin and a flier at 0
    /// ft. (flying low, DR7): the goblin fails its Reflex save and falls; the flier is not on the greased surface (DR12) and
    /// rolls nothing.</item>
    /// <item>rules/breath-cone-hits-flier-above and -ui: a hell hound's 10-ft. cone (MM p.151) at a flier 5 ft. up beside
    /// it: no level cone reaches its space (the quarter circle, PHB p.175), so the breath tilts up 45 degrees and takes it.
    /// The -ui twin: a controllable creature with the hell hound's breath breathes through its Monster Abilities button
    /// (the same AimBreathWeapon and breath core, as rules/breath-costs-standard-ui).</item>
    /// <item>rules/wall-of-fire-flier-over and -ui: a Wall of Fire (PHB p.298: 20 ft. high, R16) appears across a walker's
    /// square and a flier's square, the flier 25 ft. up under an open sky: the walker takes the wall's damage, the flier
    /// over the wall's top does not (the room's ceiling is raised to 60 ft. for the scenario; the harness's world reset
    /// puts it back even when a job ends early). The wall is made by its component, not cast: no AI casts a wall
    /// (AiCastDecider.CanFill refuses the walls) and the PC's line wall takes three clicks the harness's CastAt does not
    /// drive, so these pin the zone's height rule; the -ui twin's Ui walker and flier only pass.</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> Area3DStep5()
        {
            yield return S("fireball-flier-above-radius-ui", () => FireballFlierAbove(ui: true));
            yield return S("fireball-flier-above-radius-ai", () => FireballFlierAbove(ui: false));
            yield return S("fireball-flier-raised-origin-ui", FireballFlierRaisedOriginUi);
            yield return S("grease-flier-unaffected", () => GreaseFlierUnaffected(ui: false));
            yield return S("grease-flier-unaffected-ui", () => GreaseFlierUnaffected(ui: true));
            yield return S("breath-cone-hits-flier-above", BreathConeHitsFlierAbove);
            yield return S("breath-cone-hits-flier-above-ui", BreathConeHitsFlierAboveUi);
            yield return S("wall-of-fire-flier-over", () => WallOfFireFlierOver(ui: false));
            yield return S("wall-of-fire-flier-over-ui", () => WallOfFireFlierOver(ui: true));
        }

        private static ScenarioBuilder Area3DRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "elevation", "area").Covers("GRID-027", "batch 16 step 5", "DR11", "PC_NPC_PARITY");

        /// <summary>A fly speed of 60 ft. (good), as a fly spell's (PHB p.232), so a creature placed aloft is flying (DR7).</summary>
        private static void Area3DFlier(CharacterController c)
        {
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
        }

        // -- rules/fireball-flier-above-radius-ui, -ai --

        private static ScenarioDef FireballFlierAbove(bool ui)
        {
            string id = ui ? "rules/fireball-flier-above-radius-ui" : "rules/fireball-flier-above-radius-ai";
            ScenarioBuilder b = Area3DRules(id, ui
                    ? "A Ui Fireball on the ground takes a flier 15 ft. up beside its origin, not one 20 ft. up (PHB p.175; DR11)"
                    : "An AI-aimed Fireball raises its origin to the fliers' height and takes all three (DR11)")
                .Covers("PHB p.175", "PHB p.231")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Height Wizard", 5)), 2, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("d1", "target_dummy", 10, 10, Control.Idle)
                .Npc("fLow", "target_dummy", 11, 10, Control.Idle)
                .Npc("fHigh", "target_dummy", 10, 11, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 3, SpellNames.FIREBALL))
                .Tweak("d1", Fails)
                .Tweak("fLow", c => { Fails(c); Area3DFlier(c); })
                .Tweak("fHigh", c => { Fails(c); Area3DFlier(c); })
                .Elevation("fLow", 15)
                .Elevation("fHigh", 20)
                .Initiative("wizard", "d1", "fLow", "fHigh")
                .Force(6, 6, null, -1)
                .Turn("wizard", 1,
                    Step.Assert("record", ctx =>
                    {
                        RecordHp(ctx, "d1", "fLow", "fHigh");
                        Fact(ctx, "heights", ctx.Get("fLow").ElevationFeet + "/" + ctx.Get("fHigh").ElevationFeet);
                        return true;
                    }),
                    Step.Cast(SpellNames.FIREBALL, "d1"),
                    Step.Assert("after", ctx => { FactHpLost(ctx, "fireball", "d1", "fLow", "fHigh"); return true; }))
                .Expect("The cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                .Expect("Fixture: the fliers are at 15 and 20 ft.", FactIs("heights", "15/20"));
            if (ui)
            {
                b = b.Expect("The burst from +(11,11) on the ground takes d1 and the flier at 15 ft. (5d6 = 30)",
                        FactsAre(("fireball.lost.d1", 30), ("fireball.lost.fLow", 30)))
                    .Expect("The flier at 20 ft. is outside the sphere (its layer is 5 squares from the origin)", FactIs("fireball.lost.fHigh", 0));
            }
            else
            {
                b = b.Expect("The AI's raised origin takes all three (5d6 = 30 each)",
                    FactsAre(("fireball.lost.d1", 30), ("fireball.lost.fLow", 30), ("fireball.lost.fHigh", 30)));
            }
            return b.Build();
        }

        // -- rules/fireball-flier-raised-origin-ui --

        private static ScenarioDef FireballFlierRaisedOriginUi()
        {
            return Area3DRules("rules/fireball-flier-raised-origin-ui", "A Ui Fireball with its origin raised to 15 ft. takes all three, as the AI's raised aim does (DC9; DR11)")
                .Covers("PHB p.175", "PHB p.231", "DC9")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Raised Wizard", 5)), 2, 10, Control.Ui)
                .Npc("d1", "target_dummy", 10, 10, Control.Idle)
                .Npc("fLow", "target_dummy", 11, 10, Control.Idle)
                .Npc("fHigh", "target_dummy", 10, 11, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 3, SpellNames.FIREBALL))
                .Tweak("d1", Fails)
                .Tweak("fLow", c => { Fails(c); Area3DFlier(c); })
                .Tweak("fHigh", c => { Fails(c); Area3DFlier(c); })
                .Elevation("fLow", 15)
                .Elevation("fHigh", 20)
                .Initiative("wizard", "d1", "fLow", "fHigh")
                .Force(6, 6, null, -1)
                .Turn("wizard", 1,
                    Step.Assert("record, and raise the aim to 15 ft. (PageUp x3)", ctx =>
                    {
                        RecordHp(ctx, "d1", "fLow", "fHigh");
                        Fact(ctx, "heights", ctx.Get("fLow").ElevationFeet + "/" + ctx.Get("fHigh").ElevationFeet);
                        ctx.Gm.Harness_AreaAimHeightFeet = 15;
                        return true;
                    }),
                    Step.Cast(SpellNames.FIREBALL, "d1"),
                    Step.Assert("after", ctx =>
                    {
                        ctx.Gm.Harness_AreaAimHeightFeet = null;
                        FactHpLost(ctx, "fireball", "d1", "fLow", "fHigh");
                        return true;
                    }))
                .Expect("The cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                .Expect("Fixture: the fliers are at 15 and 20 ft.", FactIs("heights", "15/20"))
                .Expect("The PC's origin at 15 ft. over +(11,11) takes all three (5d6 = 30 each), as the -ai twin's",
                    FactsAre(("fireball.lost.d1", 30), ("fireball.lost.fLow", 30), ("fireball.lost.fHigh", 30)))
                .Build();
        }

        // -- rules/grease-flier-unaffected, -ui --

        private static ScenarioDef GreaseFlierUnaffected(bool ui)
        {
            string id = ui ? "rules/grease-flier-unaffected-ui" : "rules/grease-flier-unaffected";
            ScenarioBuilder b = Area3DRules(id, (ui ? "A Ui" : "A Scripted") + " Grease fells the goblin standing in it, not the flier flying low over it (PHB p.237; DR12)")
                .Covers("PHB p.237", "DR12")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Grease Wizard", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("gob", "goblin", 9, 10, Control.Idle)
                .Npc("flier", "target_dummy", 10, 10, Control.Idle)
                .Tweak("wizard", c => Prepare(c, 1, SpellNames.GREASE))
                .Tweak("gob", Fails)
                .Tweak("flier", c => { Fails(c); Area3DFlier(c); })
                .Force(20, 2, GreaseAreaEffect.ReflexDiceContext, -1)
                .Initiative("wizard", "gob", "flier");
            Step cast = ui ? Step.CastAt(SpellNames.GREASE, 9, 10, "Grease Area") : Step.Cast(SpellNames.GREASE, "gob");
            return b.Turn("wizard", 1,
                    Step.Assert("the flier flies low at 0 ft.", ctx =>
                    {
                        CharacterController f = ctx.Get("flier");
                        Fact(ctx, "flier.flying", f.ElevationFeet == 0 && AerialMovementRules.IsFlying(f));
                        return true;
                    }),
                    cast,
                    Step.Wait(3),
                    Step.Assert("after the cast", ctx =>
                    {
                        Fact(ctx, "gob.prone", ctx.Get("gob").HasCondition(CombatConditionType.Prone));
                        Fact(ctx, "flier.prone", ctx.Get("flier").HasCondition(CombatConditionType.Prone));
                        List<GreaseAreaEffect> g = AreaEffectManager.Instance.GetEffectsOfType<GreaseAreaEffect>();
                        Fact(ctx, "flier.in", g.Count == 1 && g[0].IsCharacterInArea(ctx.Get("flier")));
                        Fact(ctx, "gob.in", g.Count == 1 && g[0].IsCharacterInArea(ctx.Get("gob")));
                        return true;
                    }))
                .Expect("The cast ran", Expect.StepStatus("wizard", 1, "Cast", 0, "done"))
                .Expect("Fixture: the flier at 0 ft. is flying (fly 60 ft. against land 30 ft.; DR7)", FactIs("flier.flying", true))
                .Expect("The goblin is in the grease and falls on its failed Reflex save (PHB p.237)", FactsAre(("gob.in", true), ("gob.prone", true)))
                .Expect("The flier is not on the greased surface and does not fall (DR12)", FactsAre(("flier.in", false), ("flier.prone", false)))
                .Build();
        }

        // -- rules/breath-cone-hits-flier-above --

        private static ScenarioDef BreathConeHitsFlierAbove()
        {
            return Area3DRules("rules/breath-cone-hits-flier-above", "An AI breath cone tilts up to take a flier 5 ft. up beside the breather (PHB p.175; DR11)")
                .Covers("PHB p.175", "MM p.69", "MM p.151")
                .MaxRounds(1)
                .Npc("hound", "hell_hound", 5, 10, Control.Scripted)
                .Pc("flier", ActorSource.Stats(() => Wizard("Low Flier", 1)), 6, 10, Control.Idle)
                .Pc("high", ActorSource.Stats(() => Wizard("High Flier", 1)), 5, 11, Control.Idle)
                .Tweak("flier", c => { Fails(c); Area3DFlier(c); })
                .Tweak("high", c => { Fails(c); Area3DFlier(c); })
                .Elevation("flier", 5)
                .Elevation("high", 15)
                .Initiative("hound", "flier", "high")
                .Force(6, 6, "Breath weapon damage", -1)
                .Script("hound", HoundBreathAtFlier)
                .Expect("The hound breathed", FactIs("breath", "used"))
                .Expect("The aim is a cone tilted up (DR11)", FactIs("breath.tilt", 1))
                .Expect("The flier 5 ft. up takes 2d6 = 12 on its failed save", FactIs("breath.lost.flier", 12))
                .Expect("The flier 15 ft. up is beyond the 10-ft. cone", FactIs("breath.lost.high", 0))
                .Build();
        }

        /// <summary>
        /// The -ui twin: a party-slot fighter given the hell hound's breath (ConfigureBreathWeapon clones the definition, as
        /// rules/breath-costs-standard-ui's dragon) breathes at the flier through its Monster Abilities button: the PC's
        /// target list and the breath core read the same AimBreathWeapon (AoESystem.BestDirectedAimAt in three dimensions).
        /// </summary>
        private static ScenarioDef BreathConeHitsFlierAboveUi()
        {
            return Area3DRules("rules/breath-cone-hits-flier-above-ui", "A Ui breath cone tilts up to take a flier 5 ft. up beside the breather (PHB p.175; DR11)")
                .Covers("PHB p.175", "MM p.69", "MM p.151", "CRE-039")
                .MaxRounds(1)
                .Pc("hound", ActorSource.Stats(() => RulesScenarios.Fighter("Ui Hound", 5)), 5, 10, Control.Ui)
                .Tweak("hound", c =>
                {
                    NPCDefinition def = NPCDatabase.Get("hell_hound");
                    if (def != null)
                        c.ConfigureBreathWeapon(def.BreathWeapon);
                })
                .Npc("flier", "target_dummy", 6, 10, Control.Idle)
                .Npc("high", "target_dummy", 5, 11, Control.Idle)
                .Tweak("flier", c => { Fails(c); Area3DFlier(c); })
                .Tweak("high", c => { Fails(c); Area3DFlier(c); })
                .Elevation("flier", 5)
                .Elevation("high", 15)
                .Initiative("hound", "flier", "high")
                .Force(6, 6, "Breath weapon damage", -1)
                .Turn("hound", 1,
                    Step.Assert("before the breath", ctx =>
                    {
                        AreaAim aim = ctx.Gm.AimBreathWeapon(ctx.Get("hound"), ctx.Get("flier"));
                        Fact(ctx, "breath.tilt", aim != null && aim.Volume != null ? aim.Volume.Tilt : -9);
                        RecordHp(ctx, "flier", "high");
                        return true;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "flier"),
                    Step.Assert("after the breath", ctx => { FactHpLost(ctx, "breath", "flier", "high"); return true; }))
                .Expect("The hound's turn is a Ui turn", Expect.Controller("hound", "ui"))
                .Expect("The Monster Abilities breath step is done", Expect.StepStatus("hound", 1, "MonsterAbility", 0, "done"))
                .Expect("The aim is a cone tilted up (DR11)", FactIs("breath.tilt", 1))
                .Expect("The flier 5 ft. up takes 2d6 = 12 on its failed save", FactIs("breath.lost.flier", 12))
                .Expect("The flier 15 ft. up is beyond the 10-ft. cone", FactIs("breath.lost.high", 0))
                .Build();
        }

        private static IEnumerator HoundBreathAtFlier(ScenarioContext ctx, CharacterController hound)
        {
            CharacterController flier = ctx.Get("flier");
            if (hound == null || flier == null || !hound.HasBreathWeapon || !hound.IsBreathWeaponReady)
            {
                Fact(ctx, "breath", "not-ready");
                yield break;
            }
            AreaAim aim = AoESystem.BestDirectedAimAt(hound, hound.GridPosition, AoEShape.Cone, 2, flier, ctx.Gm.Grid);
            Fact(ctx, "breath.tilt", aim != null && aim.Volume != null ? aim.Volume.Tilt : -9);
            RecordHp(ctx, "flier", "high");
            Fact(ctx, "breath", "used");
            yield return ctx.Gm.StartCoroutine(ctx.Gm.NPCExecuteBreathWeaponForAI(hound, flier));
            FactHpLost(ctx, "breath", "flier", "high");
        }

        // -- rules/wall-of-fire-flier-over, -ui --

        private static ScenarioDef WallOfFireFlierOver(bool ui)
        {
            string id = ui ? "rules/wall-of-fire-flier-over-ui" : "rules/wall-of-fire-flier-over";
            Control control = ui ? Control.Ui : Control.Scripted;
            return Area3DRules(id, "A Wall of Fire burns the " + (ui ? "Ui" : "Scripted") + " walker in it, not the flier 25 ft. up over its 20-ft. top (PHB p.298; R16)")
                .Covers("PHB p.298", "R16")
                .MaxRounds(2)
                .Npc("caster", "target_dummy", 2, 2, Control.Scripted)
                .Pc("walker", ActorSource.Stats(() => Wizard("Wall Walker", 3)), 10, 10, control)
                .Pc("flier", ActorSource.Stats(() => Wizard("Wall Flier", 3)), 10, 12, control)
                .Tweak("walker", c => { Fails(c); })
                .Tweak("flier", c => { Fails(c); Area3DFlier(c); })
                .Elevation("flier", 25)
                .Initiative("caster", "walker", "flier")
                .Turn("caster", 1,
                    Step.Assert("open sky, then the wall", ctx =>
                    {
                        ctx.Gm.Grid.CeilingFeet = 60;
                        RecordHp(ctx, "walker", "flier");
                        var cells = new HashSet<Vector2Int>();
                        for (int y = 8; y <= 14; y++)
                            cells.Add(new Vector2Int(10, y));
                        var go = new GameObject("WallOfFire_Line_Area");
                        Vector3 centre = SquareGridUtils.GridToWorld(new Vector2Int(10, 11));
                        go.transform.position = centre;
                        WallOfFireAreaEffect wall = go.AddComponent<WallOfFireAreaEffect>();
                        wall.CenterPosition = centre;
                        wall.CenterCell = new Vector2Int(10, 11);
                        wall.WallDirection = new Vector2Int(0, 1);
                        wall.RoundsRemaining = 5;
                        wall.CasterLevel = 8;
                        wall.Caster = ctx.Get("caster");
                        wall.IsRingMode = false;
                        wall.LengthSquares = cells.Count;
                        wall.SetExplicitCells(cells);
                        return true;
                    }),
                    Step.Wait(3),
                    Step.Assert("after the wall appears", ctx =>
                    {
                        List<WallOfFireAreaEffect> walls = AreaEffectManager.Instance.GetEffectsOfType<WallOfFireAreaEffect>();
                        Fact(ctx, "walls", walls.Count);
                        Fact(ctx, "walker.in", walls.Count == 1 && walls[0].IsCharacterInArea(ctx.Get("walker")));
                        Fact(ctx, "flier.in", walls.Count == 1 && walls[0].IsCharacterInArea(ctx.Get("flier")));
                        Fact(ctx, "flier.over", walls.Count == 1 && walls[0].IsCellInArea(ctx.Get("flier").GridPosition));
                        FactHpLost(ctx, "appear", "walker", "flier");
                        ctx.Gm.Grid.CeilingFeet = SquareGrid.DefaultDungeonCeilingFeet;
                        return true;
                    }))
                .Turn("walker", 1, Step.Pass())
                .Turn("flier", 1, Step.Pass())
                .Expect("One wall", FactIs("walls", 1))
                .Expect("The walker stands in the wall (on the ground, under its 20 ft.)", FactIs("walker.in", true))
                .Expect("The flier is over a wall square but above its top (R16)", FactsAre(("flier.over", true), ("flier.in", false)))
                .Expect("The walker takes the wall's damage as it appears", v =>
                {
                    string lost = FactOf(v, "appear.lost.walker");
                    if (lost == null)
                        return ExpectResult.Inconclusive("no fact");
                    return int.TryParse(lost, out int n) && n > 0 ? ExpectResult.Pass("walker lost " + n) : ExpectResult.Fail("walker lost " + lost);
                })
                .Expect("The flier over the wall takes nothing", FactIs("appear.lost.flier", 0))
                .Build();
        }
    }
}
#endif
