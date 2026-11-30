using System.Reflection;
using DND35.AI;
using DND35.AI.Knowledge;
using DND35.AI.Personality;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Batch 15 step 14 (b15-sphere-and-dragon, R12; AI-029, AI-037; docs/designs/npc_spellcasting_batch15.md): directing a
/// spell effect, one rule for every creature.
/// <list type="bullet">
/// <item>The catalog entry: a move action that does not provoke (PHB p.141 Table 8-2, direct or redirect an active spell;
/// PHB p.232), run by DirectSpellEffectExecutor; it refuses a context with no destination.</item>
/// <item>The shared rule (GameManager.CheckDirectSpellEffect, TryDirectSpellEffect): no sphere, no move action left (the
/// standard converts, PHB p.141), once a round (PHB p.232: the sphere stops for the round in a creature's space; its
/// creation on a creature counts, delegated RAW reading 2026-11-30), a ram from the square beside the creature, the move
/// action paid; the caster's next turn opens it again.</item>
/// <item>The AI's reach (GetDirectSpellEffectRamsForAI) and value (SpellValue.DirectedRamValue), and the after-standard
/// choice (AIProfile.DefaultChooseAfterStandardAction, DirectEffectBeats): a ram beats staying or approaching, and beats
/// keeping distance only when worth more than the threateners' round damage; the traits keep it (AiBlend).</item>
/// </list>
/// Builds a GameManager and a grid as FlamingSphereRulesTests does, so it runs in Play mode.
/// </summary>
public static class DirectSpellEffectTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int WizardStart = new Vector2Int(5, 5);
    private static readonly Vector2Int Enemy1Start = new Vector2Int(10, 5);
    private static readonly Vector2Int Enemy2Start = new Vector2Int(15, 5);
    private static readonly Vector2Int EmptyCell = new Vector2Int(7, 5);

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== DIRECT SPELL EFFECT TESTS (batch 15 step 14, R12, AI-029, AI-037) ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestCatalogEntry();
        TestSharedRule();
        TestCreationOnCreatureStopsForTheRound();
        TestRamGate();
        TestConditionRefusals();
        TestOutOfRangeWinksOut();
        TestAiReachAndValue();
        TestAfterStandardChoice();

        Debug.Log($"====== Direct Spell Effect Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    private static void TestCatalogEntry()
    {
        ActionDefinition def = ActionCatalog.Get(ActionIds.DirectSpellEffect);
        Assert(def != null, "The catalog has the direct-spell-effect entry");
        if (def == null)
            return;
        Assert(def.Cost == ActionCostType.Move, "Directing a spell effect is a move action (PHB p.141 Table 8-2)", "cost=" + def.Cost);
        Assert(def.Provokes == ProvokeRule.No, "Directing a spell effect does not provoke (PHB p.141 Table 8-2)", "provokes=" + def.Provokes);
        Assert(def.Executor is DirectSpellEffectExecutor, "DirectSpellEffectExecutor runs the entry");
        var executor = new DirectSpellEffectExecutor();
        Assert(!executor.CanExecute(null).Ok, "The executor refuses a missing context");
    }

    private static void TestSharedRule()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            GameManager gm = ctx.Gm;
            Legality none = gm.CheckDirectSpellEffect(ctx.Enemy1, null);
            Assert(!none.Ok && none.Reason == "No active sphere" && !gm.HasDirectableSpellEffect(ctx.Enemy1),
                "A creature with no sphere has nothing to direct", "reason=" + none.Reason);

            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere is created on an empty square");
            Assert(gm.HasDirectableSpellEffect(ctx.Wizard), "The caster has a directable effect");
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, null).Ok, "A sphere created on an empty square may be directed at once");

            var executor = new DirectSpellEffectExecutor();
            Legality noCell = executor.CanExecute(ActionContext.For(ActionIds.DirectSpellEffect, ctx.Wizard, ActorSource.AI));
            Assert(!noCell.Ok && noCell.Bar == LegalityBar.Target, "The executor refuses a context with no destination", "reason=" + noCell.Reason);

            ctx.Wizard.ApplyInvisibilityEffect(10, ctx.Wizard, isMoving: false);
            Assert(ctx.Wizard.HasActiveInvisibilityEffect, "Setup: the caster is invisible");
            bool directed = gm.TryDirectSpellEffect(ctx.Wizard, Enemy1Start, out Legality refusal);
            FlamingSphereEntity sphere = GetSphere(gm, ctx.Wizard);
            Assert(directed, "The sphere is directed at the creature's square", "refusal=" + refusal.Reason);
            // A square beside the creature (SPL-120: the cheapest adjacent square, not its space).
            Assert(sphere != null && SquareGridUtils.GetDistance(sphere.GridPosition, Enemy1Start) == 1,
                "It stops in a square beside the creature it rams (SPL-120)",
                "at=" + (sphere != null ? sphere.GridPosition.ToString() : "<null>"));
            Assert(!ctx.Wizard.Actions.HasMoveAction && ctx.Wizard.Actions.HasStandardAction, "Directing it spent the move action, not the standard");
            Assert(!ctx.Wizard.HasActiveInvisibilityEffect,
                "A ram ends the caster's Invisibility (PHB p.245: its effect includes a foe; delegated RAW reading 2026-11-30)");

            Legality again = gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!again.Ok && again.Reason == "Already moved", "It cannot be directed twice in a round", "reason=" + again.Reason);

            gm.HandleFlamingSphereTurnStart(ctx.Wizard);
            ctx.Wizard.Actions.Reset();
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, null).Ok, "The caster's next turn opens it again");

            ctx.Wizard.Actions.UseMoveAction();
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, null).Ok, "With the move action spent, the standard converts (PHB p.141)");
            ctx.Wizard.Actions.UseStandardAction();
            Legality spent = gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!spent.Ok && spent.Bar == LegalityBar.Action, "With no move action and no standard left it is refused", "reason=" + spent.Reason);
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    private static void TestCreationOnCreatureStopsForTheRound()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, Enemy1Start), "Setup: a sphere is created on a creature");
            Legality legal = ctx.Gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!legal.Ok && legal.Reason == "Already moved",
                "Created on a creature, it stopped for the round (delegated RAW reading 2026-11-30)", "reason=" + legal.Reason);
            Assert(ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard).Count == 0, "The AI sees no ram that round");
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    /// <summary>
    /// The ram gate (GameManager.CheckRamTarget, batch 15 step 14 review): a charmed caster makes no hostile spell on its
    /// charmer (PHB p.209) and nothing passes a Resilient Sphere's boundary (PHB p.258); the AI sees no such ram.
    /// </summary>
    private static void TestRamGate()
    {
        Ctx ctx = null;
        ResilientSphereAreaEffect globe = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere is created on an empty square");
            GameManager gm = ctx.Gm;

            ctx.Wizard.ApplyCondition(CombatConditionType.Charmed, 10, ctx.Enemy1.Stats.CharacterName);
            Assert(CharmRules.IsCharmedBy(ctx.Wizard, ctx.Enemy1), "Setup: the caster is charmed by the first goblin");
            Legality charm = gm.CheckDirectSpellEffect(ctx.Wizard, Enemy1Start);
            Assert(!charm.Ok && charm.Bar == LegalityBar.Charm, "A charmed caster cannot ram its charmer (PHB p.209)", "reason=" + charm.Reason);
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, EmptyCell + Vector2Int.up).Ok,
                "It may still direct the sphere to an empty square");
            Assert(gm.GetDirectSpellEffectRamsForAI(ctx.Wizard).TrueForAll(r => r.Target != ctx.Enemy1),
                "The AI sees no ram on the charmer");
            ctx.Wizard.RemoveCondition(CombatConditionType.Charmed);
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, Enemy1Start).Ok, "Without the charm the ram is legal again");

            var go = new GameObject("DirectSpellEffectTest_ResilientSphere");
            globe = go.AddComponent<ResilientSphereAreaEffect>();
            globe.AffectedCells.Add(Enemy1Start);
            AreaEffectManager.Instance.RegisterAreaEffect(globe);
            Legality sealedIn = gm.CheckDirectSpellEffect(ctx.Wizard, Enemy1Start);
            Assert(!sealedIn.Ok && sealedIn.Bar == LegalityBar.Target,
                "A creature inside a Resilient Sphere cannot be rammed (PHB p.258)", "reason=" + sealedIn.Reason);
            Assert(gm.GetDirectSpellEffectRamsForAI(ctx.Wizard).TrueForAll(r => r.Target != ctx.Enemy1),
                "The AI sees no ram on a creature inside a Resilient Sphere");
        }
        finally
        {
            if (globe != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(globe);
                Object.DestroyImmediate(globe.gameObject);
            }
            if (ctx != null && ctx.Wizard != null)
                ctx.Wizard.RemoveCondition(CombatConditionType.Charmed);
            Cleanup(ctx);
        }
    }

    /// <summary>
    /// The caster's own state: a paralyzed caster takes no action ("Cannot act"); a nauseated one cannot direct it (PHB
    /// p.310: nothing requiring attention; delegated RAW reading 2026-11-30); a grappling one cannot (PHB p.156; delegated
    /// RAW reading 2026-11-30).
    /// </summary>
    private static void TestConditionRefusals()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere is created on an empty square");
            GameManager gm = ctx.Gm;

            ctx.Wizard.ApplyCondition(CombatConditionType.Paralyzed, 2, "test");
            Legality paralyzed = gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!paralyzed.Ok && paralyzed.Reason == "Cannot act", "A paralyzed caster cannot direct its sphere", "reason=" + paralyzed.Reason);
            ctx.Wizard.RemoveCondition(CombatConditionType.Paralyzed);

            ctx.Wizard.ApplyCondition(CombatConditionType.Nauseated, 2, "test");
            Legality nauseated = gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!nauseated.Ok && nauseated.Reason == "Nauseated" && nauseated.Bar == LegalityBar.Condition,
                "A nauseated caster cannot direct its sphere (delegated RAW reading 2026-11-30)", "reason=" + nauseated.Reason);
            ctx.Wizard.RemoveCondition(CombatConditionType.Nauseated);
            ctx.Wizard.Actions.Reset();
            Assert(gm.CheckDirectSpellEffect(ctx.Wizard, null).Ok, "Without the conditions it may direct the sphere");

            MethodInfo establish = typeof(CharacterController).GetMethod("EstablishGrappleWith", PrivateInstance);
            Assert(establish != null, "CharacterController.EstablishGrappleWith exists (TST-006)");
            if (establish != null)
            {
                establish.Invoke(ctx.Wizard, new object[] { ctx.Enemy2 });
                Legality grappling = gm.CheckDirectSpellEffect(ctx.Wizard, null);
                Assert(ctx.Wizard.IsGrappling() && !grappling.Ok && grappling.Reason == "Grappling" && grappling.Bar == LegalityBar.Condition,
                    "A grappling caster cannot direct its sphere (delegated RAW reading 2026-11-30)", "reason=" + grappling.Reason);
                ctx.Wizard.ReleaseGrappleState("test");
            }
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    /// <summary>A sphere beyond the spell's range of its caster is refused and winks out when directed (PHB p.232).</summary>
    private static void TestOutOfRangeWinksOut()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere is created on an empty square");
            GameManager gm = ctx.Gm;
            FlamingSphereEntity sphere = GetSphere(gm, ctx.Wizard);
            Assert(sphere != null, "Setup: the sphere exists");
            if (sphere == null)
                return;
            // The same sphere with a 5-ft. range, two squares from its caster.
            sphere.Initialize(ctx.Wizard, sphere.SourceSpell, sphere.GridPosition, sphere.RemainingRounds, 1);
            Legality far = gm.CheckDirectSpellEffect(ctx.Wizard, null);
            Assert(!far.Ok && far.Reason == "Out of range" && far.Bar == LegalityBar.Range,
                "A sphere beyond the spell's range cannot be directed", "reason=" + far.Reason);
            Assert(!gm.TryDirectSpellEffect(ctx.Wizard, EmptyCell + Vector2Int.up, out _), "The direction is refused");
            Assert(!gm.HasDirectableSpellEffect(ctx.Wizard), "The sphere winked out (PHB p.232)");
            Assert(ctx.Wizard.Actions.HasMoveAction, "The refused direction spent nothing");
            // The wink-out destroys the sphere at the end of the frame (Destroy); the suite runs in one frame.
            if (sphere != null)
                Object.DestroyImmediate(sphere.gameObject);
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    private static void TestAiReachAndValue()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere is created on an empty square");
            var rams = ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard);
            Assert(rams.Count == 1 && rams[0].Target == ctx.Enemy1 && rams[0].Destination == Enemy1Start && rams[0].StaysInRange,
                "The AI sees one ram: the creature within the sphere's 30 ft. (the far one is out of its move)",
                "count=" + rams.Count);
            Assert(rams.Count == 1 && SquareGridUtils.GetDistance(rams[0].EndCell, Enemy1Start) == 1, "The ram ends beside the creature");

            SpellData spell = ctx.Gm.GetDirectableEffectSpellForAI(ctx.Wizard);
            Assert(spell != null && spell.SpellId == SpellNames.FLAMING_SPHERE, "The directable effect's spell is the sphere's");
            float average = SpellValue.AverageDamage(spell, ctx.Wizard);
            float low = SpellValue.DirectedRamValue(spell, ctx.Wizard, ctx.Enemy2);
            float high = SpellValue.DirectedRamValue(spell, ctx.Wizard, ctx.Enemy1);
            Assert(low > 0f && low <= average + 0.001f, "A ram on a foe with a poor Reflex save is worth up to the sphere's 2d6 average",
                $"value={low} average={average}");
            Assert(high < low, "A ram on a foe with a high Reflex save is worth less (Reflex negates, PHB p.232)", $"high={high} low={low}");
            Assert(SpellValue.DirectedRamValue(spell, ctx.Wizard, null) == 0f, "No foe, no value");
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    private static void TestAfterStandardChoice()
    {
        var meleeStuck = new AfterStandardActionContext { CanMove = true, Style = CombatStyle.Melee, DirectEffectValue = 5f };
        Assert(AIProfile.DefaultChooseAfterStandardAction(meleeStuck) == AfterStandardActionChoice.DirectEffect,
            "A ram beats staying put");
        meleeStuck.FocusOutOfReach = true;
        Assert(AIProfile.DefaultChooseAfterStandardAction(meleeStuck) == AfterStandardActionChoice.DirectEffect,
            "A ram beats approaching (an approach deals nothing this turn)");

        var noMove = new AfterStandardActionContext { CanMove = false, Style = CombatStyle.Ranged, CastingRole = true, DirectEffectValue = 3f };
        Assert(AIProfile.DefaultChooseAfterStandardAction(noMove) == AfterStandardActionChoice.DirectEffect,
            "A caster that cannot move itself may still direct its sphere");

        var threatened = new AfterStandardActionContext
        {
            CanMove = true, Style = CombatStyle.Ranged, CastingRole = true, Threatened = true, CanFightFromRange = true,
            DirectEffectValue = 5f, ThreatenedDamage = 10f
        };
        Assert(AIProfile.DefaultChooseAfterStandardAction(threatened) == AfterStandardActionChoice.KeepDistance,
            "A threatened caster steps away when the threateners' round is worth more than the ram");
        threatened.DirectEffectValue = 12f;
        Assert(AIProfile.DefaultChooseAfterStandardAction(threatened) == AfterStandardActionChoice.DirectEffect,
            "A ram worth more than the threateners' round wins");

        var nothing = new AfterStandardActionContext { CanMove = true, Style = CombatStyle.Melee, FocusOutOfReach = true };
        Assert(AIProfile.DefaultChooseAfterStandardAction(nothing) == AfterStandardActionChoice.Approach,
            "With no ram open the Role's move is unchanged");

        PersonalityProfile coward = PersonalityFactory.Create("Cowardly:1", CognitionTier.Average, Alignment.None, "direct_effect_test", _ => { });
        Assert(AiBlend.AfterStandardAction(coward, AfterStandardActionChoice.DirectEffect, meleeStuck) == AfterStandardActionChoice.DirectEffect,
            "The traits keep a chosen ram (it is valued in expected damage, not a movement)");
    }

    // ---------------------------------------------------------------- setup

    private sealed class Ctx
    {
        public GameObject GmObject;
        public GameObject GridObject;
        public GameManager Gm;
        public SquareGrid Grid;
        public CharacterController Wizard;
        public CharacterController Enemy1;
        public CharacterController Enemy2;
        public SpellData Sphere;
    }

    private static Ctx Create()
    {
        var ctx = new Ctx();
        ctx.GmObject = new GameObject("DirectSpellEffectTest_GM");
        ctx.Gm = ctx.GmObject.AddComponent<GameManager>();
        ctx.Gm.CombatUI = ctx.GmObject.AddComponent<CombatUI>();
        ctx.GridObject = new GameObject("DirectSpellEffectTest_Grid");
        ctx.Grid = ctx.GridObject.AddComponent<SquareGrid>();
        ctx.Grid.Width = 25;
        ctx.Grid.Height = 25;
        ctx.Grid.GenerateGrid();
        ctx.Gm.Grid = ctx.Grid;

        ctx.Wizard = Make("DirectWizard", CharacterTeam.Player, WizardStart, "Wizard", 10, 14, 34, 5);
        // A high Reflex save (Dexterity 34) and a poor one (Dexterity 1).
        ctx.Enemy1 = Make("DirectGoblin_A", CharacterTeam.Enemy, Enemy1Start, "Rogue", 20, 34, 10, 15);
        ctx.Enemy2 = Make("DirectGoblin_B", CharacterTeam.Enemy, Enemy2Start, "Fighter", 1, 1, 8, 1);

        ctx.Gm.PCs.Clear();
        ctx.Gm.NPCs.Clear();
        ctx.Gm.PCs.Add(ctx.Wizard);
        ctx.Gm.NPCs.Add(ctx.Enemy1);
        ctx.Gm.NPCs.Add(ctx.Enemy2);
        ctx.Grid.SetCreatureOccupancy(ctx.Wizard, WizardStart, 1);
        ctx.Grid.SetCreatureOccupancy(ctx.Enemy1, Enemy1Start, 1);
        ctx.Grid.SetCreatureOccupancy(ctx.Enemy2, Enemy2Start, 1);

        ctx.Sphere = SpellDatabase.GetSpell(SpellNames.FLAMING_SPHERE);
        return ctx;
    }

    private static CharacterController Make(string name, CharacterTeam team, Vector2Int at, string cls, int level, int dex, int intelligence, int bab)
    {
        var stats = new CharacterStats(
            name: name, level: level, characterClass: cls,
            str: 10, dex: dex, con: 12, wis: 10, intelligence: intelligence, cha: 8,
            bab: bab, armorBonus: 0, shieldBonus: 0, damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 80, raceName: "Human");
        stats.InitializeSkills(cls, level);
        var go = new GameObject("DirectSpellEffectTest_" + name);
        CharacterController c = go.AddComponent<CharacterController>();
        c.Init(stats, at, null, null);
        c.ConfigureTeamControl(team, controllable: team == CharacterTeam.Player);
        go.AddComponent<InventoryComponent>().Init(stats);
        return c;
    }

    private static bool CreateSphere(Ctx ctx, Vector2Int cell)
    {
        MethodInfo create = typeof(GameManager).GetMethod("TryResolveFlamingSphereAoECast", PrivateInstance);
        if (create == null || ctx.Sphere == null)
            return false;
        // The sphere's spell is its cast clone (never the database template).
        object[] args = { ctx.Wizard, ctx.Sphere.Clone(), new System.Collections.Generic.HashSet<Vector2Int> { cell }, string.Empty };
        return (bool)create.Invoke(ctx.Gm, args);
    }

    private static FlamingSphereEntity GetSphere(GameManager gm, CharacterController caster)
    {
        MethodInfo getter = typeof(GameManager).GetMethod("GetPrimaryFlamingSphereForCaster", PrivateInstance);
        return getter != null ? getter.Invoke(gm, new object[] { caster }) as FlamingSphereEntity : null;
    }

    private static void Cleanup(Ctx ctx)
    {
        if (ctx == null)
            return;
        if (ctx.Gm != null)
        {
            FlamingSphereEntity sphere = GetSphere(ctx.Gm, ctx.Wizard);
            if (sphere != null)
                Object.DestroyImmediate(sphere.gameObject);
        }
        foreach (CharacterController c in new[] { ctx.Wizard, ctx.Enemy1, ctx.Enemy2 })
            if (c != null)
                Object.DestroyImmediate(c.gameObject);
        if (ctx.GridObject != null)
            Object.DestroyImmediate(ctx.GridObject);
        if (ctx.GmObject != null)
            Object.DestroyImmediate(ctx.GmObject);
    }
}
}
