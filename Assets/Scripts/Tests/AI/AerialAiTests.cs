using System.Collections.Generic;
using System.Reflection;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 16 step 8 (docs/designs/mm_specials_batch16.md design choice DC10; an AI choice, not a rule): the AI's height
/// values (AiHeightChoice) on the batch 14/15 expected-hit-point scale.
/// - the lowest height out of a Medium foe's 5-ft. reach is 10 ft. (DR10: a 5-ft. gap above its space is two squares);
/// - a melee flier 15 ft. above a foe beside it keeps only the heights it can strike from, so it comes down;
/// - a flier with a ranged attack (or a retreating one) holds a height out of reach, where no foe's melee reaches it;
/// - a flier with a path to climb along prefers the height out of reach over the ground the foe can walk to;
/// - an average flier short of its minimum forward speed counts the stall (DMG p.20, p.303) when it cannot dive to the
///   ground, and lands when it can;
/// - at most four heights per square; a creature that cannot fly weighs none;
/// - a breath weapon or a ranged weapon is an attack that works from any height, a melee weapon alone is not
///   (AIService.HasHeightIndependentAttack, read by reflection); every ready breath counts, the Dragon routine's or
///   not (batch 16 step 11, AI-033: every AI routine breathes);
/// - a ground creature reaches a flier from beneath only within its reach (AiHeightChoice.CanEverReachInMelee);
/// - (step 8 review) a flier whose land speed is the faster weighs no height on the ground (AerialMovementRules.MovesByFlying,
///   the predicate of the PC's Up and Down, DR7), and does once aloft;
/// - (step 8 review) a foe already in reach makes its full attack only within the shared 3D reach (DR10): a flying foe
///   beside a flier 15 ft. up must move first, so it counts its single attack;
/// - (step 8 review) a height plan is read once, only by a move of its mover from where it stood to the square it chose
///   in the round it was made, never by a withdraw; a climb in place is a move (AIService.IsNoMove); the encounter reset
///   drops every plan (reflection on AIService's private plan, TST-006).
/// Needs Play mode with a scene GameManager (CharacterController.Init needs Awake, TST-009).
/// </summary>
public static class AerialAiTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== AERIAL AI TESTS (batch 16 step 8) ==========");

        if (!Application.isPlaying || GameManager.Instance == null)
        {
            Debug.Log("  [SKIP] Needs Play mode with a scene GameManager (TST-009).");
            Debug.Log($"========== Aerial AI Results: {_passed} passed, {_failed} failed ==========");
            return;
        }

        try
        {
            ItemDatabase.Init();
            TestOutOfReachHeight();
            TestMeleeFlierComesDown();
            TestRangedFlierHoldsHeight();
            TestClimbAlongPath();
            TestStallRisk();
            TestCandidatesAndNonFlier();
            TestHeightIndependentAttack();
            TestGroundReach();
            TestLandFasterFlier();
            TestExposureIn3D();
            TestHeightPlanLifetime();
        }
        finally
        {
            foreach (CharacterController c in _created)
            {
                if (c == null)
                    continue;
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Grid != null)
                    gm.Grid.ClearCreatureOccupancy(c);
                TokenView view = c.View;
                Object.DestroyImmediate(c.gameObject);
                if (view != null)
                    Object.DestroyImmediate(view.gameObject);
            }
            _created.Clear();
        }

        Debug.Log($"========== Aerial AI Results: {_passed} passed, {_failed} failed ==========");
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

    // -- Fixtures --

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, int flyFeet = 0,
        FlyManeuverability man = FlyManeuverability.None, int elevation = 0, string weapon = ItemIDs.LONGSWORD, int level = 3)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, level, "Fighter", 14, 12, 12, 10, 10, 10, level, 0, 0, 8, 1, 0, 6, 1, 18);
        controller.Init(stats, pos, null, null);
        inventory.Init(stats);
        controller.SetTeam(team);
        controller.GridPosition = pos;
        stats.FlySpeedFeet = flyFeet;
        stats.FlyManeuverability = man;
        if (weapon != null)
        {
#pragma warning disable CS0618 // the string overload of CloneItem (the norm, CLAUDE.md)
            ItemData item = ItemDatabase.CloneItem(weapon);
#pragma warning restore CS0618
            inventory.CharacterInventory.LeftHandSlot = null;
            inventory.CharacterInventory.HandsSlot = null;
            inventory.CharacterInventory.DirectEquip(item, EquipSlot.RightHand);
            inventory.CharacterInventory.RecalculateStats();
        }
        controller.StartNewTurn();
        if (elevation > 0)
            controller.SetElevation(elevation, "test fixture");
        _created.Add(controller);
        return controller;
    }

    private static List<CharacterController> All(params CharacterController[] cs) => new List<CharacterController>(cs);

    private static AiHeightOption Find(List<AiHeightOption> options, int feet)
    {
        foreach (AiHeightOption o in options)
            if (o.Feet == feet)
                return o;
        return new AiHeightOption { Feet = -1 };
    }

    // -- Tests --

    private static void TestOutOfReachHeight()
    {
        CharacterController foe = Create("AA_OorFoe", new Vector2Int(3, 15), CharacterTeam.Player);
        CharacterController flier = Create("AA_OorFlier", new Vector2Int(2, 15), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        var h = new AiHeightChoice(flier, foe, All(foe, flier), false, 12);
        Assert(h.OutOfReachFeet == 10, $"The lowest height out of a Medium foe's 5-ft. reach is 10 ft. (DR10) ({h.OutOfReachFeet})");
        Assert(h.MeleeOnly, "A flier with a longsword alone is melee-only");
    }

    private static void TestMeleeFlierComesDown()
    {
        CharacterController foe = Create("AA_DownFoe", new Vector2Int(6, 15), CharacterTeam.Player);
        CharacterController flier = Create("AA_DownFlier", new Vector2Int(5, 15), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 15);
        var h = new AiHeightChoice(flier, foe, All(foe, flier), false, 12);
        List<AiHeightOption> options = h.Options(flier.GridPosition, null);
        Assert(options.Count == AiHeightChoice.MaxCandidates && options[0].Kind == "current" && options[0].Feet == 15,
            $"Four heights in its square, the current one first ({AiHeightChoice.Describe(options)})");
        Assert(!options[0].AttackInReach && Find(options, 0).AttackInReach,
            "Its longsword reaches the foe from the ground, not from 15 ft.");
        AiHeightOption best = h.Best(options);
        Assert(best.AttackInReach && best.Feet <= 5 && best.Own > 0f,
            $"A melee-only flier keeps the heights it can strike from: it comes down ({best.Describe()})");
        Assert(best.Exposure > 0f, "Down there the foe's full attack reaches it, and that is counted");
    }

    private static void TestRangedFlierHoldsHeight()
    {
        CharacterController foe = Create("AA_HoldFoe", new Vector2Int(9, 15), CharacterTeam.Player);
        CharacterController flier = Create("AA_HoldFlier", new Vector2Int(8, 15), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 15);
        var h = new AiHeightChoice(flier, foe, All(foe, flier), true, 12);
        List<AiHeightOption> options = h.Options(flier.GridPosition, null);
        AiHeightOption best = h.Best(options);
        Assert(best.Feet == 15 && best.Exposure == 0f && options.Count == 1,
            $"A flier with a ranged attack holds a height out of the foe's reach, and weighs no other where nothing reaches it ({AiHeightChoice.Describe(options)})");

        CharacterController low = Create("AA_HoldLow", new Vector2Int(8, 14), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        var hl = new AiHeightChoice(low, foe, All(foe, low), true, 12);
        List<AiHeightOption> lowOptions = hl.Options(low.GridPosition, null);
        AiHeightOption lowBest = hl.Best(lowOptions);
        Assert(lowBest.Feet >= 10 && lowBest.Exposure == 0f,
            $"Beside the foe on the ground, a good flier with a ranged attack climbs out of its reach in its square ({AiHeightChoice.Describe(lowOptions)})");
        Assert(Find(lowOptions, 0).Exposure > 0f && Find(lowOptions, 0).Value < lowBest.Value,
            "The ground is worth less: the foe's melee damage reaches it there");

        var retreat = new AiHeightChoice(flier, null, All(foe, flier), false, 12);
        AiHeightOption retreatBest = retreat.Best(retreat.Options(flier.GridPosition, null));
        Assert(retreatBest.Feet >= 10 && retreatBest.Exposure == 0f, $"On a retreat (no focus) it holds out of reach as well ({retreatBest.Describe()})");
    }

    private static void TestClimbAlongPath()
    {
        CharacterController foe = Create("AA_PathFoe", new Vector2Int(12, 18), CharacterTeam.Player);
        CharacterController flier = Create("AA_PathFlier", new Vector2Int(12, 15), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        var h = new AiHeightChoice(flier, foe, All(foe, flier), true, 12);
        var path = new List<Vector2Int> { new Vector2Int(12, 14), new Vector2Int(12, 13), new Vector2Int(12, 12) };
        List<AiHeightOption> options = h.Options(new Vector2Int(12, 12), path);
        AiHeightOption oor = Find(options, 10);
        Assert(oor.Feet == 10 && oor.CostSquares > 3, $"After 3 squares of flight a good flier may climb 10 ft. at its cost ({AiHeightChoice.Describe(options)})");
        AiHeightOption best = h.Best(options);
        Assert(best.Feet == 10, $"It prefers that height to the ground the foe can walk to ({best.Describe()})");

        List<AiHeightOption> inPlace = h.Options(flier.GridPosition, null);
        Assert(Find(inPlace, 10).Feet == 10, $"A good flier may climb straight up in place (DMG p.20 Table 2-1, AerialMovementRules.Table21) ({AiHeightChoice.Describe(inPlace)})");
        CharacterController average = Create("AA_PathAverage", new Vector2Int(14, 15), CharacterTeam.Enemy, 60, FlyManeuverability.Average);
        var ha = new AiHeightChoice(average, foe, All(foe, average), true, 12);
        Assert(Find(ha.Options(average.GridPosition, null), 10).Feet < 0, "An average flier cannot climb without flying forward (DMG p.20 Table 2-1)");
    }

    private static void TestStallRisk()
    {
        CharacterController foe = Create("AA_StallFoe", new Vector2Int(16, 16), CharacterTeam.Player);
        CharacterController flier = Create("AA_StallFlier", new Vector2Int(16, 13), CharacterTeam.Enemy, 60, FlyManeuverability.Average, 15);
        var noMove = new AiHeightChoice(flier, null, All(foe, flier), true, 0);
        AiHeightOption stall = noMove.Options(flier.GridPosition, null)[0];
        Assert(stall.FallRisk > 0f && !stall.Lands,
            $"An average flier 15 ft. up that does not fly forward and cannot dive stalls: its falling risk counts (DMG p.20, p.303) ({stall.Describe()})");
        var withMove = new AiHeightChoice(flier, null, All(foe, flier), true, 12);
        AiHeightOption lands = withMove.Options(flier.GridPosition, null)[0];
        Assert(lands.Lands && lands.FallRisk == 0f,
            $"With movement left for the dive it lands instead (DMG p.20) ({lands.Describe()})");

        CharacterController poor = Create("AA_StallPoor", new Vector2Int(18, 13), CharacterTeam.Enemy, 60, FlyManeuverability.Poor, 15);
        var poorChoice = new AiHeightChoice(poor, null, All(foe, poor), true, 12);
        AiHeightOption poorHere = poorChoice.Options(poor.GridPosition, null)[0];
        Assert(!poorHere.Lands && poorHere.FallRisk > 0f,
            $"A poor flier cannot dive in place (down angle 45 degrees), so with movement left it still stalls: its fall counts (DMG p.20) ({poorHere.Describe()})");
    }

    private static void TestCandidatesAndNonFlier()
    {
        CharacterController walker = Create("AA_Walker", new Vector2Int(2, 18), CharacterTeam.Enemy);
        Assert(!AiHeightChoice.ConsidersHeight(walker), "A creature that cannot fly weighs no heights");
        CharacterController flier = Create("AA_CandFlier", new Vector2Int(4, 18), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        Assert(AiHeightChoice.ConsidersHeight(flier), "A creature that can fly weighs heights");
        flier.ApplyCondition(CombatConditionType.Prone, 2, "test");
        Assert(!AiHeightChoice.ConsidersHeight(flier), "A prone flier cannot fly, so it weighs none");
    }

    private static void TestHeightIndependentAttack()
    {
        AIService ai = GameManager.Instance.GetComponent<AIService>();
        MethodInfo m = typeof(AIService).GetMethod("HasHeightIndependentAttack", BindingFlags.Instance | BindingFlags.NonPublic);
        if (ai == null || m == null)
        {
            Assert(false, "AIService.HasHeightIndependentAttack is reachable");
            return;
        }
        CharacterController swordsman = Create("AA_Sword", new Vector2Int(6, 18), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        CharacterController archer = Create("AA_Bow", new Vector2Int(8, 18), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 0, ItemIDs.LONGBOW);
        ItemData arrows = ItemDatabase.CloneItem(ItemID.AmmoArrow);
        arrows.Quantity = 10;
        global::Inventory bowInventory = archer.GetComponent<InventoryComponent>().CharacterInventory;
        bowInventory.AddItem(arrows);
        bowInventory.RecalculateStats();
        CharacterController breather = Create("AA_Breath", new Vector2Int(10, 18), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        breather.ConfigureBreathWeapon(new BreathWeaponDefinition());
        Assert(!(bool)m.Invoke(ai, new object[] { swordsman, null }), "A longsword alone is no attack from a height");
        Assert((bool)m.Invoke(ai, new object[] { archer, null }), "A longbow with arrows is an attack from any height");
        DND35.AI.AIProfile oldProfile = breather.aiProfile;
        breather.aiProfile = null;
        Assert((bool)m.Invoke(ai, new object[] { breather, null }),
            "A ready breath without the Dragon routine (a mephit's) is an attack from any height: every AI routine breathes since batch 16 step 11 (AI-033)");
        var dragonRoutine = ScriptableObject.CreateInstance<DND35.AI.Profiles.DragonAIProfile>();
        breather.aiProfile = dragonRoutine;
        Assert((bool)m.Invoke(ai, new object[] { breather, null }), "A ready breath weapon the Dragon routine uses is an attack from any height (so a breather may hold its height)");
        breather.aiProfile = oldProfile;
        Object.DestroyImmediate(dragonRoutine);
    }

    private static void TestGroundReach()
    {
        CharacterController walker = Create("AA_ReachWalker", new Vector2Int(14, 10), CharacterTeam.Player);
        CharacterController high = Create("AA_ReachHigh", new Vector2Int(15, 10), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 15);
        CharacterController low = Create("AA_ReachLow", new Vector2Int(16, 10), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 5);
        Assert(!AiHeightChoice.CanEverReachInMelee(walker, high), "A 5-ft. reach never reaches a Medium flier 15 ft. up (DR10: three squares)");
        Assert(AiHeightChoice.CanEverReachInMelee(walker, low), "It reaches one 5 ft. up from beneath or beside it");
        Assert(AiHeightChoice.CanEverReachInMelee(high, walker), "A flier reaches a creature on the ground (it can come down)");
    }

    private static void TestLandFasterFlier()
    {
        // Fly 20 ft. against the fixture's land speed of 30 ft.: on the ground it moves on land (DR7), as the PC's Up and Down read it.
        CharacterController slow = Create("AA_SlowFlier", new Vector2Int(2, 6), CharacterTeam.Enemy, 20, FlyManeuverability.Good);
        Assert(!AerialMovementRules.MovesByFlying(slow) && !AiHeightChoice.ConsidersHeight(slow),
            "A flier whose land speed is the faster weighs no height on the ground (MovesByFlying, the PC's predicate; DR7)");
        slow.SetElevation(10, "test fixture");
        Assert(AiHeightChoice.ConsidersHeight(slow), "Aloft it moves by flying, so it weighs heights");
    }

    private static void TestExposureIn3D()
    {
        CharacterController foe = Create("AA_3dFoe", new Vector2Int(4, 3), CharacterTeam.Player, 60, FlyManeuverability.Good, 0, ItemIDs.LONGSWORD, level: 6);
        CharacterController flier = Create("AA_3dFlier", new Vector2Int(5, 3), CharacterTeam.Enemy, 60, FlyManeuverability.Good, 15);
        int ac = DND35.AI.Valuation.TargetNumbers.ArmorClassOf(null, flier);
        float round = DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(foe, ac, flier);
        float single = DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(foe, ac, flier);
        Assert(round > single + 0.01f, $"Fixture: a fighter 6 makes two attacks in a full round ({round:0.##} > {single:0.##})");
        var h = new AiHeightChoice(flier, null, All(foe, flier), true, 12);
        List<AiHeightOption> options = h.Options(flier.GridPosition, null);
        AiHeightOption here = options[0];
        Assert(Mathf.Abs(here.Exposure - single) < 0.01f,
            $"A flying foe beside a flier 15 ft. up is out of its 3D reach (DR10): it must move first, so only its single attack counts ({here.Describe()}, exposure {here.Exposure:0.##})");
        AiHeightOption ground = Find(options, 0);
        Assert(ground.Feet == 0 && Mathf.Abs(ground.Exposure - round) < 0.01f,
            $"On the ground beside it the foe is in reach: its full attack counts ({AiHeightChoice.Describe(options)})");
    }

    private static void TestHeightPlanLifetime()
    {
        GameManager gm = GameManager.Instance;
        AIService ai = gm.GetComponent<AIService>();
        System.Type planType = typeof(AIService).GetNestedType("HeightPlan", BindingFlags.NonPublic);
        FieldInfo plansField = typeof(AIService).GetField("_heightPlans", BindingFlags.Instance | BindingFlags.NonPublic);
        if (ai == null || gm.Grid == null || planType == null || plansField == null)
        {
            Assert(false, "AIService's height plan is reachable (HeightPlan, _heightPlans)");
            return;
        }
        var plans = (System.Collections.IDictionary)plansField.GetValue(ai);
        CharacterController flier = Create("AA_PlanFlier", new Vector2Int(8, 3), CharacterTeam.Enemy, 60, FlyManeuverability.Good);
        Vector2Int here = flier.GridPosition;
        Vector2Int there = new Vector2Int(9, 3);

        object Plan(Vector2Int cell, int feet, int round)
        {
            object plan = System.Activator.CreateInstance(planType, true);
            planType.GetField("From").SetValue(plan, here);
            planType.GetField("FromFeet").SetValue(plan, flier.ElevationFeet);
            planType.GetField("Cell").SetValue(plan, cell);
            planType.GetField("Feet").SetValue(plan, feet);
            planType.GetField("Round").SetValue(plan, round);
            return plan;
        }

        SquareCell own = gm.Grid.GetCell(here);
        Assert(ai.IsNoMove(flier, own), "Its own square with no plan is no move");
        plans[flier] = Plan(here, 10, gm.CurrentRound);
        Assert(!ai.IsNoMove(flier, own), "Its own square with a climb planned there is a move (a climb in place)");

        MoveRequest withdraw = MoveRequest.ForAIWithdraw(flier, here, 0f);
        ai.ApplyPlannedHeight(withdraw);
        Assert(!withdraw.DestinationElevationFeet.HasValue, "A withdraw never takes a height plan");

        MoveRequest elsewhere = MoveRequest.ForAI(flier, there, 0f, MoveSpend.MoveAction);
        ai.ApplyPlannedHeight(elsewhere);
        Assert(!elsewhere.DestinationElevationFeet.HasValue && !plans.Contains(flier),
            "A move to another square does not take the plan, and the plan is dropped (read once)");

        plans[flier] = Plan(there, 10, gm.CurrentRound);
        MoveRequest planned = MoveRequest.ForAI(flier, there, 0f, MoveSpend.MoveAction);
        ai.ApplyPlannedHeight(planned);
        MoveRequest again = MoveRequest.ForAI(flier, there, 0f, MoveSpend.MoveAction);
        ai.ApplyPlannedHeight(again);
        Assert(planned.DestinationElevationFeet == 10 && !again.DestinationElevationFeet.HasValue,
            "The planned move ends at the planned height, once");

        plans[flier] = Plan(there, 10, gm.CurrentRound - 1);
        MoveRequest stale = MoveRequest.ForAI(flier, there, 0f, MoveSpend.MoveAction);
        ai.ApplyPlannedHeight(stale);
        Assert(!stale.DestinationElevationFeet.HasValue, "A plan of an earlier round is never applied");

        plans[flier] = Plan(there, 10, gm.CurrentRound);
        ai.ClearHeightPlans();
        Assert(plans.Count == 0, "The encounter reset drops every plan");
    }
}
}
