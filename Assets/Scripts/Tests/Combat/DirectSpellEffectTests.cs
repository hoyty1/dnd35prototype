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
/// <item>Under fair information the ram goes for the square a foe was last seen in (<see cref="TestAiRamsWhereItSawThem"/>; batch 17 step 21).</item>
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
        TestSharedSquareVictims();
        TestAiSparesAllyInSharedSquare();
        TestAiRamsWhereItSawThem();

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
        public IKnowledgeProvider ProviderBefore;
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
        // The AI asks whom it knows of, which the scene's GameManager answers: here this suite's own does.
        ctx.ProviderBefore = KnowledgeService.Provider;
        KnowledgeService.Provider = new OmniscientKnowledgeProvider(ctx.Gm.GetCombatantsForRules);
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

    /// <summary>
    /// The sphere burns whoever lives in the square it enters (PHB p.232; SPL-555): both creatures that share it (delegated
    /// RAW reading 2026-12-23) and a creature standing on a corpse, on its creation, on a direction and in the AI's list.
    /// </summary>
    private static void TestSharedSquareVictims()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            ctx.Grid.ClearCreatureOccupancy(ctx.Enemy2);
            ctx.Enemy2.GridPosition = Enemy1Start;
            ctx.Grid.SetCreatureOccupancy(ctx.Enemy2, Enemy1Start, 1);
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere on an empty square, two enemies share another");
            System.Collections.Generic.List<GameManager.DirectEffectRam> rams = ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard);
            Assert(rams.Count == 2 && rams.TrueForAll(r => r.Victims.Count == 2),
                "The AI sees both creatures of a shared square, each ram burning both", "rams=" + rams.Count);

            ctx.Enemy1.Stats.CurrentHP = -20;
            Assert(ctx.Enemy1.Stats.IsDead && ctx.Grid.GetCell(Enemy1Start).Occupant == ctx.Enemy1, "Setup: the first occupant is a corpse");
            rams = ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard);
            Assert(rams.Count == 1 && rams[0].Target == ctx.Enemy2 && rams[0].Victims.Count == 1, "The AI sees the creature standing on the corpse", "rams=" + rams.Count);

            ctx.Wizard.ApplyInvisibilityEffect(10, ctx.Wizard, isMoving: false);
            bool directed = ctx.Gm.TryDirectSpellEffect(ctx.Wizard, Enemy1Start, out Legality refusal);
            FlamingSphereEntity sphere = GetSphere(ctx.Gm, ctx.Wizard);
            Assert(directed && sphere != null && SquareGridUtils.GetDistance(sphere.GridPosition, Enemy1Start) == 1,
                "Directed at the corpse's square, it stops beside the living creature there (it rams it)", "refusal=" + refusal.Reason);
            Assert(!ctx.Wizard.HasActiveInvisibilityEffect, "That ram ends the caster's Invisibility");
        }
        finally
        {
            Cleanup(ctx);
        }

        ctx = null;
        try
        {
            ctx = Create();
            ctx.Grid.ClearCreatureOccupancy(ctx.Enemy2);
            ctx.Enemy2.GridPosition = Enemy1Start;
            ctx.Grid.SetCreatureOccupancy(ctx.Enemy2, Enemy1Start, 1);
            Assert(CreateSphere(ctx, Enemy1Start, out string castLog), "Setup: a sphere is created on a shared square");
            castLog = PartyLog.Plain(castLog);
            Assert(castLog.Contains("Initial impact: " + ctx.Enemy1.Stats.CharacterName) && castLog.Contains("Initial impact: " + ctx.Enemy2.Stats.CharacterName),
                "Created on a shared square, the sphere burns each creature there", castLog);
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    /// <summary>
    /// An ally in one square of a Large foe (a grappler): the AI sees a ram that burns both and one that burns the foe alone,
    /// and directs the sphere at a square without the ally.
    /// </summary>
    private static void TestAiSparesAllyInSharedSquare()
    {
        Ctx ctx = null;
        CharacterController ally = null;
        try
        {
            ctx = Create();
            ctx.Grid.ClearCreatureOccupancy(ctx.Enemy1);
            ctx.Enemy1.GridPosition = new Vector2Int(20, 20);
            ctx.Grid.SetCreatureOccupancy(ctx.Enemy1, ctx.Enemy1.GridPosition, 1);
            ctx.Grid.ClearCreatureOccupancy(ctx.Enemy2);
            ctx.Enemy2.Stats.CurrentSizeCategory = SizeCategory.Large;
            ctx.Enemy2.GridPosition = Enemy1Start; // (10,5)-(11,6)
            ctx.Grid.SetCreatureOccupancy(ctx.Enemy2, Enemy1Start, 2);
            ally = Make("DirectAlly", CharacterTeam.Player, Enemy1Start, "Fighter", 1, 1, 8, 1);
            ctx.Gm.PCs.Add(ally);
            ctx.Grid.SetCreatureOccupancy(ally, Enemy1Start, 1);
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere on an empty square, an ally in one square of a Large foe");

            var all = ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard);
            var rams = all.FindAll(r => r.Target == ctx.Enemy2);
            Assert(rams.Count == 2 && rams.Exists(r => r.Victims.Count == 2 && r.Destination == Enemy1Start)
                    && rams.Exists(r => r.Victims.Count == 1 && r.Destination != Enemy1Start),
                "The AI sees the foe burned with the ally and burned alone", "rams=" + rams.Count);
            float value = AIService.BestDirectedRam(ctx.Gm.GetDirectableEffectSpellForAI(ctx.Wizard), ctx.Wizard, all,
                out Vector2Int destination, out CharacterController foe);
            Assert(value > 0f && foe == ctx.Enemy2 && destination != Enemy1Start,
                "It directs the sphere at a square of the foe without the ally", $"value={value} destination={destination}");
        }
        finally
        {
            if (ally != null)
                global::Tests.Utilities.TestHelpers.DestroyCharacters(ally);
            Cleanup(ctx);
        }
    }

    /// <summary>
    /// A foe turns invisible and stays, or walks off: under fair information the AI sends the sphere to where it saw it last, by the same ram in
    /// both cases (the twins), and nowhere once it has no square for it; under open information it follows. The rule then burns the foe that
    /// stayed, or rolls the sphere into the empty square. A sphere that already lies beside the square is no exception, nor is what the caster
    /// cannot see of the foe (a Resilient Sphere).
    /// </summary>
    private static void TestAiRamsWhereItSawThem()
    {
        Ctx ctx = null;
        try
        {
            ctx = Create();
            Assert(CreateSphere(ctx, EmptyCell), "Setup: a sphere on an empty square, a foe in reach");
            IKnowledgeProvider open = KnowledgeService.Provider;
            var fair = new PerceivedKnowledgeProvider(false, ctx.Gm.GetCombatantsForRules);
            System.Collections.Generic.List<GameManager.DirectEffectRam> Rams(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                var rams = ctx.Gm.GetDirectSpellEffectRamsForAI(ctx.Wizard).FindAll(r => r.Target == ctx.Enemy1);
                KnowledgeService.Provider = open;
                return rams;
            }
            var seen = Rams(fair);
            Assert(seen.Count == 1 && seen[0].Destination == Enemy1Start && seen[0].EndCell != Enemy1Start, "A foe in view is rammed from the square beside it", "rams=" + seen.Count);

            global::Tests.Utilities.FairBoard.Saw(ctx.Wizard, ctx.Enemy1);
            ctx.Enemy1.ApplyInvisibilityEffect(10, ctx.Enemy1, isMoving: false);
            Assert(!SightRules.Sees(ctx.Wizard, ctx.Enemy1), "Setup: the foe is out of sight");
            var gone = new Vector2Int(8, 8);
            void Stand(Vector2Int at)
            {
                ctx.Grid.ClearCreatureOccupancy(ctx.Enemy1);
                ctx.Enemy1.GridPosition = at;
                ctx.Grid.SetCreatureOccupancy(ctx.Enemy1, at, 1);
            }
            string Told(System.Collections.Generic.List<GameManager.DirectEffectRam> rams)
                => string.Join("; ", rams.ConvertAll(r => r.Destination + " by " + r.EndCell + " in range " + r.StaysInRange + " burns " + r.Victims.Count));
            FlamingSphereEntity rolling = GetSphere(ctx.Gm, ctx.Wizard);
            // From beside the square (two ways), from a little too far to roll into it, and from its first place.
            foreach (Vector2Int from in new[] { new Vector2Int(9, 5), new Vector2Int(9, 4), new Vector2Int(3, 5), EmptyCell })
            {
                rolling.SetGridPosition(from);
                string stayed = Told(Rams(fair));
                Stand(gone);
                string left = Told(Rams(fair));
                Stand(Enemy1Start);
                Assert(stayed == left && stayed.Length > 0 == (from.x > 3), "Not told: whether an unseen foe is still there, with the sphere at " + from, stayed + " / " + left);
            }
            rolling.SetGridPosition(EmptyCell);
            var there = Rams(fair);
            ctx.Wizard.ApplyInvisibilityEffect(10, ctx.Wizard, isMoving: false);
            Assert(there.Count == 1 && ctx.Gm.TryDirectSpellEffect(ctx.Wizard, there[0].Destination, out _) && rolling.GridPosition == there[0].EndCell
                    && !ctx.Wizard.HasActiveInvisibilityEffect,
                "Sent at an unseen foe that stayed, the sphere stops beside it and rams it (the caster's Invisibility ends)", "at " + rolling.GridPosition);
            ctx.Gm.HandleFlamingSphereTurnStart(ctx.Wizard);
            ctx.Wizard.Actions.Reset();
            rolling.SetGridPosition(EmptyCell);
            Stand(gone);
            var believed = Rams(fair);
            var followed = Rams(open);
            Assert(believed.Count == 1 && believed[0].Destination == Enemy1Start && believed[0].Victims.Count == 1 && believed[0].Victims[0] == ctx.Enemy1,
                "Not told: where an unseen foe has gone, by the way the sphere rolls", "rams=" + believed.Count + (believed.Count > 0 ? " to " + believed[0].Destination : ""));
            Assert(followed.Count == 1 && followed[0].Destination == gone, "And open information tells: where the sphere finds it", "rams=" + followed.Count);
            Assert(ctx.Gm.TryDirectSpellEffect(ctx.Wizard, Enemy1Start, out Legality refusal) && GetSphere(ctx.Gm, ctx.Wizard)?.GridPosition == Enemy1Start,
                "The sphere rolls into the empty square", refusal.Reason);
            LastKnownPositionTracker.Ensure(ctx.Wizard).ClearAllPositions();
            Assert(Rams(fair).Count == 0, "Without a square for the foe there is no ram on it");
        }
        finally
        {
            Cleanup(ctx);
        }
    }

    private static bool CreateSphere(Ctx ctx, Vector2Int cell) => CreateSphere(ctx, cell, out _);

    private static bool CreateSphere(Ctx ctx, Vector2Int cell, out string castLog)
    {
        MethodInfo create = typeof(GameManager).GetMethod("TryResolveFlamingSphereAoECast", PrivateInstance);
        castLog = string.Empty;
        if (create == null || ctx.Sphere == null)
            return false;
        // The sphere's spell is its cast clone (never the database template).
        object[] args = { ctx.Wizard, ctx.Sphere.Clone(), new System.Collections.Generic.HashSet<Vector2Int> { cell }, string.Empty };
        bool created = (bool)create.Invoke(ctx.Gm, args);
        castLog = args[3] as string ?? string.Empty;
        return created;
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
        if (ctx.ProviderBefore != null)
            KnowledgeService.Provider = ctx.ProviderBefore;
        if (ctx.Gm != null)
        {
            FlamingSphereEntity sphere = GetSphere(ctx.Gm, ctx.Wizard);
            if (sphere != null)
                Object.DestroyImmediate(sphere.gameObject);
        }
        global::Tests.Utilities.TestHelpers.DestroyCharacters(ctx.Wizard, ctx.Enemy1, ctx.Enemy2); // out of their grid cells first (TST-058)
        if (ctx.GridObject != null)
            Object.DestroyImmediate(ctx.GridObject);
        if (ctx.GmObject != null)
            Object.DestroyImmediate(ctx.GmObject);
    }
}
}
