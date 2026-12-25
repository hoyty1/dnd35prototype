using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The senses beside plain sight (OtherSenses, LightSensitivityRules), batch 17 step 7 (DMG p.290, p.298-300; PHB p.296; MM
/// p.306, p.314, p.316; readings R17, R20, DR15, DR19 in docs/systems/RULES_COVERAGE.md 4.1): blindsight against everything that
/// hides a creature, its range and its limits, a blinded bearer, the hearing it may need; creatures without eyes; true seeing;
/// blindsense, tremorsense and scent; how a bearer moves in fog; daylight and the creatures of the dark. The monsters come from the
/// real NPC definitions. In play: the scenarios rules/fs-blindsight* and the others of step 7. Play mode only:
/// CharacterController.Init and the zones need Awake (TST-009).
/// </summary>
public static class OtherSensesTests
{
    private const string Seen = "seen 0/0", Unseen = "unseen 50/50", Dim = "seen 20/20";

    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-320, -320);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== OTHER SENSES TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        NPCDatabase.Init();
        LightField.Clear();
        try
        {
            TestBlindsightSees();
            TestBlindsightLimits();
            TestUnseenAttackerOfBearer();
            TestBlindedBearer();
            TestHearing();
            TestEyeless();
            TestTrueSeeing();
            TestErinyes();
            TestRobeOfEyes();
            TestBlindsense();
            TestTremorsense();
            TestScent();
            TestTurnStart();
            TestRemembers();
            TestMovement();
            TestRunAndCharge();
            TestGazeAndFigments();
            TestFrightfulPresence();
            TestLightSensitivity();
            TestLightBlindness();
        }
        finally
        {
            LightField.Clear();
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
        Debug.Log($"====== Other Senses Results: {_passed} passed, {_failed} failed ======");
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

    private static void Expect(string what, object got, object want) => Assert(Equals(got, want), what + ": " + (want ?? "none"), "got " + (got ?? "none"));

    // ── Fixtures ─────────────────────────────────────────────────────────────────────────────────────────────────

    private static CharacterController Hero(int east = 0, string race = "Human", CharacterTeam team = CharacterTeam.Player)
    {
        CharacterController c = TestHelpers.CreateCharacter("OS_Hero", "Fighter", level: 5, dex: 16, gridPosition: Here + new Vector2Int(east, 0));
        c.Stats.Race = RaceDatabase.GetRace(race);
        c.SetTeam(team);
        c.GridPosition = Here + new Vector2Int(east, 0);
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    private static CharacterController Spawn(string id, int east = 0)
    {
        CharacterController c = new GameObject("OS_" + id).AddComponent<CharacterController>();
        _created.Add(c);
        GameManager.Instance.InitializeNPCFromDefinition(c, NPCDatabase.Get(id), Here + new Vector2Int(east, 0), null, null);
        c.SetTeam(CharacterTeam.Enemy);
        c.GridPosition = Here + new Vector2Int(east, 0);
        c.SetElevation(0, "test");
        return c;
    }

    private static string View(CharacterController viewer, CharacterController subject)
        => (viewer.CanVisuallyPerceive(subject) ? "seen " : "unseen ") + subject.GetConcealmentMissChance(viewer, false) + "/" + subject.GetConcealmentMissChance(viewer, true);

    private static void Spell(CharacterController c, string id)
        => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(id).Clone(), c.Stats.CharacterName, 10);

    private static void Vanish(CharacterController c)
    {
        Spell(c, SpellNames.INVISIBILITY);
        c.ApplyInvisibilityEffect(10, c, isMoving: false);
    }

    private static void Deafen(CharacterController c) => c.ApplyCondition(CombatConditionType.Deafened, 10, "OtherSensesTests");

    private static void Blind(CharacterController c) => c.ApplyCondition(CombatConditionType.Blinded, 10, "OtherSensesTests");

    private static void InFog(Action body) => Around<FogCloudAreaEffect>(body);

    private static void Around<T>(Action body) where T : PersistentAreaEffect
        => TestHelpers.InZone<T>(Here.x - 2, Here.x + 20, Here.y - 2, Here.y + 2, body);

    private static string Feels(CharacterController observer, CharacterController foe, bool moving = false, long since = long.MaxValue)
    {
        NoticeLevel level = OtherSenses.Feel(observer, foe, since, moving, out FeltBy by);
        return level == NoticeLevel.None ? "nothing" : level + " by " + by;
    }

    // ── Blindsight ───────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestBlindsightSees()
    {
        CharacterController grim = Spawn("grimlock");
        void Check(string what, Action<CharacterController> has, string human = null)
        {
            CharacterController foe = Hero(3);
            has(foe);
            Expect("A grimlock and a foe " + what, View(grim, foe), Seen);
            if (human != null)
                Expect("which to a human is", View(Hero(), foe), human);
        }
        Check("in plain view", c => { }, Seen);
        Check("invisible", Vanish, Unseen);
        Check("blurred", c => Spell(c, SpellNames.BLUR), Dim);
        Check("displaced", c => Spell(c, SpellNames.DISPLACEMENT), "seen 50/50");
        Check("in a cloak of displacement", c => c.Stats.DisplacementMissChance = 20, Dim);
        CharacterController subject = Hero(3), human = Hero(), fungus = Spawn("phantom_fungus", 3);
        InFog(() => Expect("Through a fog cloud", View(grim, subject) + ", a human " + View(human, subject), Seen + ", a human " + Unseen));
        Around<DarknessAreaEffect>(() => Expect("In magical darkness", View(grim, subject) + ", a human " + View(human, subject), Seen + ", a human " + Dim));
        TestHelpers.InLight(LightLevel.Dark, () => Expect("In the dark", View(grim, subject), Seen));
        Expect("A creature invisible by nature", View(grim, fungus), Seen);

        SightLook look = SightRules.Look(grim, subject);
        Assert(look.Sees && look.ByBlindsight && look.Concealment == 0 && look.Cause == SightCause.None, "The look says that it is by blindsight alone");
        CharacterController mantle = Spawn("darkmantle");
        Assert(!SightRules.Look(mantle, subject).ByBlindsight, "A darkmantle sees with its eyes too");
        Vanish(subject);
        Assert(SightRules.Look(mantle, subject).ByBlindsight && !SightRules.SeesWithEyes(mantle, subject), "but an invisible foe by its blindsight only");
        Assert(!SightRules.IsInvisibleTo(mantle, subject) && SightRules.IsInvisibleTo(null, subject), "To which the foe is not invisible");
    }

    private static void TestBlindsightLimits()
    {
        CharacterController grim = Spawn("grimlock"), at40 = Hero(8), at45 = Hero(9);
        Expect("At 40 ft.", View(grim, at40), Seen);
        Expect("At 45 ft. (MM p.140: total concealment)", View(grim, at45), Unseen);
        Assert(SightRules.Look(grim, at45).Cause == SightCause.Sightless && at45.DescribeConcealment(grim, false).Contains("no eyes"), "Its cause", at45.DescribeConcealment(grim, false));
        at40.SetElevation(10, "test");
        Expect("8 squares off and 10 ft. up", View(grim, at40), Unseen);

        CharacterController ghost = Hero(3), warded = Hero(3);
        ghost.ConfigureIncorporeal(true);
        Assert(grim.CanVisuallyPerceive(ghost), "An incorporeal foe in plain view is perceived");
        Vanish(ghost);
        Expect("An invisible incorporeal one is not (DMG p.296)", grim.CanVisuallyPerceive(ghost), false);
        CharacterController blinker = Hero(3);
        Spell(blinker, SpellNames.BLINK);
        Expect("Blink keeps its 50%: the foe is ethereal (PHB p.206)", blinker.GetMissChance(grim), 50);
    }

    private static void TestUnseenAttackerOfBearer()
    {
        CharacterController grim = Spawn("grimlock"), near = Hero(1), far = Hero(12);
        void Check(string what, CharacterController attacker, int bonus, bool dex)
        {
            UnseenAttacker u = UnseenAttacker.Capture(attacker, grim);
            Expect("Against a grimlock, " + what, u.AttackBonus(true) + " " + u.DeniesTargetDex(true), bonus + " " + dex);
        }
        Check("a foe beside it", near, 0, false);
        Check("one beyond its blindsight takes its Dexterity bonus", far, 0, true);
        Vanish(near);
        Vanish(far);
        Check("an invisible foe beside it gains nothing", near, 0, false);
        Check("an invisible one beyond gains no more than another", far, 0, true);
        CharacterController blinker = Hero(1);
        Spell(blinker, SpellNames.BLINK);
        Check("a blinking one", blinker, 0, false);
        CharacterController bat = Spawn("dire_bat", -1);
        UnseenAttacker toBat = UnseenAttacker.Capture(near, bat);
        Expect("Blindsense gives none of this (MM p.306)", toBat.AttackBonus(false) + " " + toBat.DeniesTargetDex(false), "2 True");
    }

    private static string State(CharacterController c)
        => $"AC {c.Stats.ConditionACPenalty}, Dex denied {c.Stats.DeniedDexToAcByCondition}, speed {c.Stats.ConditionMovementMultiplier}, Search {c.Stats.GetConditionSkillModifier("Search")}";

    private static void TestBlindedBearer()
    {
        const string fit = "AC 0, Dex denied False, speed 1, Search 0", blind = "AC -2, Dex denied True, speed 0.5, Search -4";
        CharacterController mantle = Spawn("darkmantle"), human = Hero(), foe = Hero(3);
        Blind(mantle);
        Blind(human);
        Expect("A blinded darkmantle", State(mantle), fit);
        Expect("A blinded human", State(human), blind);
        Expect("The darkmantle perceives its foe", View(mantle, foe), Seen);
        Expect("The human does not", View(human, foe), Unseen);
        Assert(!SightRules.IsBlind(mantle) && SightRules.HasNoEyes(mantle) && SightRules.IsBlind(human), "Without eyes, not blind");
        Assert(RunRules.StartRefusal(mantle) == null && RunRules.StartRefusal(human) != null, "It may run (PHB p.144)");
        Assert(!MovementTerrain.CannotSeeItsWay(mantle) && MovementTerrain.CannotSeeItsWay(human), "and take a 5-foot step (PHB p.304)");
        Expect("Its Spot fails all the same (DMG p.300)", mantle.Stats.RollSkillCheck("Spot"), -1);
        Expect("Beyond its 90 ft. it is as blind as any", View(mantle, Hero(19)), Unseen);

        CharacterController bat = Spawn("dire_bat");
        Blind(bat);
        Expect("Blindsense does not make up for blindness", State(bat), blind);
    }

    private static void TestHearing()
    {
        CharacterController foe = Hero(3);
        void Check(string id, string without, string with, bool blinded)
        {
            foreach (bool deaf in new[] { true, false })
            {
                int row = deaf ? 2 : 0; // the Deafened row's -2 on every skill (CMB-070)
                CharacterController c = Spawn(id);
                int listen = c.Stats.GetSkillBonus("Listen"), spot = c.Stats.GetSkillBonus("Spot");
                Expect(id, View(c, foe), without);
                if (deaf)
                    Deafen(c);
                else
                    c.Stats.SilenceActive = true;
                Expect(id + " that hears nothing", View(c, foe), with);
                Expect(id + " is blinded then", SightRules.IsBlind(c), blinded);
                if (blinded)
                    Expect(id + "'s state", State(c), "AC -2, Dex denied True, speed 0.5, Search " + (-4 - row));
                Expect(id + ": the racial bonus lost on Listen and Spot", (listen - row - c.Stats.GetSkillBonus("Listen")) + " " + (spot - row - c.Stats.GetSkillBonus("Spot")),
                    id == "destrachan" ? "0 0" : "4 4");
            }
        }
        Check("darkmantle", Seen, Unseen, true);
        Check("destrachan", Seen, Unseen, true);
        Check("dire_bat", Seen, Seen, false);
        Check("bat_swarm", Seen, Seen, false);
        CharacterController grim = Spawn("grimlock");
        Deafen(grim);
        Expect("A deaf grimlock still smells its way (the partial loss is CRE-292's)", View(grim, foe), Seen);
    }

    private static void TestEyeless()
    {
        CharacterController jelly = Spawn("ochre_jelly", -1), at60 = Hero(12), at65 = Hero(13);
        Expect("An ooze at 60 ft.", View(jelly, at60), Seen);
        Expect("and at 65", View(jelly, at65), Unseen);
        Assert(!AISpellcastingStrategist.CanFindSpellTarget(jelly, at65, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.RAY_OF_FROST)), "It has no idea where to send a ray at that foe (batch 17 step 9)");
        Assert(!SightRules.IsClearField(new List<CharacterController> { jelly, at65 }), "The field is not clear to it");
        Expect("It is not blind", State(jelly), "AC 0, Dex denied False, speed 1, Search 0");
        Expect("Its Spot fails", jelly.Stats.RollSkillCheck("Spot"), -1);
    }

    // ── True seeing ──────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestTrueSeeing()
    {
        CharacterController truth = Hero(), foe = Hero(4), far = Hero(25);
        Spell(truth, SpellNames.TRUE_SEEING);
        Assert(!truth.HasActiveSeeInvisibilityEffect, "The spell leaves no See Invisibility record (SPL-485)");
        Vanish(far);
        Expect("An invisible foe at 125 ft.", View(truth, far), Unseen);
        far.GridPosition = Here + new Vector2Int(24, 0);
        Expect("and at 120 (PHB p.296)", View(truth, far), Seen);
        Vanish(foe);
        Spell(foe, SpellNames.BLUR);
        Spell(foe, SpellNames.DISPLACEMENT);
        foe.Stats.DisplacementMissChance = 50;
        Expect("Invisible, blurred, displaced and cloaked", View(truth, foe), Seen);
        Assert(PrecisionRules.WhyNoSneakAttack(truth, foe, false) == null, "It may be sneak attacked", PrecisionRules.WhyNoSneakAttack(truth, foe, false));
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("In the dark as well", View(truth, foe), Seen);
            Assert(!SightRules.IsBlindedByDarkness(truth) && SightRules.IsBlindedByDarkness(Hero()), "The dark does not blind it");
        });
        CharacterController plain = Hero(4);
        Around<DarknessAreaEffect>(() => Expect("In magical darkness", View(truth, plain), Seen));
        InFog(() => Expect("Not in fog", View(truth, plain), Unseen));
        Blind(truth);
        Expect("Not with blinded eyes", View(truth, plain), Unseen);
        truth.RemoveCondition(CombatConditionType.Blinded);
        truth.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.TRUE_SEEING);
        Expect("It ends with the spell", View(truth, foe), "unseen 50/50");
    }

    private static void TestErinyes()
    {
        CharacterController erinyes = Spawn("erinyes"), foe = Hero(3);
        Vanish(foe);
        Spell(foe, SpellNames.BLUR);
        Expect("An erinyes and an invisible, blurred foe (MM p.54)", View(erinyes, foe), Seen);
        Expect("whose attack gains nothing", UnseenAttacker.Capture(foe, erinyes).AttackBonus(false), 0);
        Assert(!SightRules.Look(erinyes, foe).ByBlindsight, "It sees it with its eyes");
        Expect("Another devil does not see it", View(Spawn("bearded_devil"), foe), Unseen);
    }

    private static void TestRobeOfEyes()
    {
        CharacterController hero = Hero(), foe = Hero(24);
        Vanish(foe);
        Assert(hero.GetInventoryData().DirectEquip(WondrousItemFactory.CreateRobeOfEyes(), EquipSlot.Torso), "Fixture: a robe of eyes goes on");
        Expect("With a robe of eyes an invisible foe at 120 ft. is seen (DMG p.265)", View(hero, foe), Seen);
        foe.GridPosition += Vector2Int.right;
        Expect("not one at 125", View(hero, foe), Unseen);
        Assert(hero.CanSeeInvisible() && hero.CanSeeInvisible(Hero(2)) && !hero.CanSeeInvisible(foe), "CanSeeInvisible says the same");
        CharacterController blurred = Hero(2);
        Spell(blurred, SpellNames.BLUR);
        Expect("A blur stays", View(hero, blurred), Dim);
    }

    // ── Blindsense, tremorsense, scent ───────────────────────────────────────────────────────────────────────────

    private static void TestBlindsense()
    {
        CharacterController bat = Spawn("dire_bat", -1), foe = Hero(8);
        Vanish(foe);
        Expect("A dire bat and a still, invisible foe at 40 ft.", Feels(bat, foe), "Square by Blindsense");
        Expect("which stays unseen (MM p.306)", View(bat, foe), Unseen);
        foe.GridPosition += Vector2Int.right;
        Expect("At 45 ft.", Feels(bat, foe), "nothing");
        foe.GridPosition = Here + new Vector2Int(3, 0);
        foe.ConfigureIncorporeal(true);
        Expect("An invisible incorporeal one", Feels(bat, foe), "nothing");
        foe.ConfigureIncorporeal(false);
        Deafen(bat);
        Expect("To a deaf bat", Feels(bat, foe), "nothing");
    }

    private static void TestTremorsense()
    {
        CharacterController spider = Spawn("monstrous_spider_medium"), foe = Hero(12);
        Expect("A foe that keeps still", Feels(spider, foe), "nothing");
        Expect("One that moves, at 60 ft.", Feels(spider, foe, moving: true), "Square by Tremorsense");
        Expect("One that has acted since the spider's last turn", Acted(foe, spider), "Square by Tremorsense");
        foe.GridPosition += Vector2Int.right;
        Expect("At 65 ft.", Feels(spider, foe, moving: true), "nothing");
        foe.GridPosition = Here + new Vector2Int(4, 0);
        foe.SetElevation(10, "test");
        Expect("A foe in the air", Feels(spider, foe, moving: true), "nothing");
        foe.SetElevation(0, "test");
        foe.Stats.FlySpeedFeet = 60;
        Expect("One that flies low (DR7 of batch 16)", Feels(spider, foe, moving: true), "nothing");
        foe.Stats.FlySpeedFeet = 0;
        foe.ConfigureIncorporeal(true);
        Expect("An incorporeal one", Feels(spider, foe, moving: true), "nothing");
        foe.ConfigureIncorporeal(false);
        spider.SetElevation(10, "test");
        Expect("A spider that does not touch the ground", Feels(spider, foe, moving: true), "nothing");
    }

    private static string Acted(CharacterController foe, CharacterController observer)
    {
        long since = NoticeRules.NextReading();
        NoticeRules.FoughtOrSpoke(foe);
        return Feels(observer, foe, false, since);
    }

    private static void TestScent()
    {
        CharacterController wolf = Spawn("wolf"), foe = Hero(6);
        Expect("A wolf and a foe at 30 ft.", Feels(wolf, foe), "Presence by Scent");
        foe.GridPosition = Here + new Vector2Int(1, 0);
        Expect("At 5 ft.", Feels(wolf, foe), "Square by Scent");
        foe.GridPosition = Here + new Vector2Int(7, 0);
        Expect("At 35 ft.", Feels(wolf, foe), "nothing");
        foe.Stats.Senses.SmellStrength = 2;
        Expect("A strong smell at 35 ft. (DMG p.298)", Feels(wolf, foe), "Presence by Scent");
        foe.GridPosition = Here + new Vector2Int(13, 0);
        Expect("At 65 ft.", Feels(wolf, foe), "nothing");
        foe.Stats.Senses.SmellStrength = 3;
        Expect("An overpowering one at 65 ft.", Feels(wolf, foe), "Presence by Scent");
        foe.GridPosition = Here + new Vector2Int(1, 0);
        foe.ConfigureIncorporeal(true);
        Expect("An incorporeal foe has no smell (PHB p.309)", Feels(wolf, foe), "nothing");
        Expect("A human smells nobody", Feels(Hero(), Spawn("wolf", 1)), "nothing");
        CharacterController asleep = Spawn("wolf");
        asleep.ApplyCondition(CombatConditionType.Unconscious, 10, "OtherSensesTests");
        Expect("Nor does an unconscious wolf", Feels(asleep, Hero(1)), "nothing");
    }

    private static string Known(CharacterController c, CharacterController foe)
    {
        LastKnownPositionTracker t = LastKnownPositionTracker.Ensure(c);
        return t.IsPinpointedThisRound(foe) ? "square" : t.TryGetPresence(foe, out NoticedPresence p) ? "presence" : t.HasLastKnownPosition(foe) ? "remembered" : "nothing";
    }

    /// <summary>A foe whose square a sense gives is learned at the start of the turn without a die; one that is only smelled may be heard too.</summary>
    private static void TestTurnStart()
    {
        int rolls = 0;
        ScenarioHooks.RollFilter = (sides, ctx, natural) => { rolls++; return natural; };
        try
        {
            CharacterController wolf = Spawn("wolf"), foe = Hero(1);
            Vanish(foe);
            NoticeRules.FoughtOrSpoke(foe);
            void Turn()
            {
                LastKnownPositionTracker.Ensure(wolf).BeginTurn();
                PerceptionRules.ProcessTurnStart(wolf, new List<CharacterController> { wolf, foe });
            }
            Turn();
            Expect("At the start of its turn the wolf knows the square of a loud foe beside it, and no die is rolled", Known(wolf, foe) + " " + rolls, "square 0");
            foe.GridPosition = Here + new Vector2Int(5, 0);
            LastKnownPositionTracker.Ensure(wolf).ForgetSquare(foe);
            Turn();
            Expect("Of a silent one 25 ft. off that it is there", Known(wolf, foe) + " " + rolls, "presence 0");
        }
        finally { ScenarioHooks.RollFilter = null; }
    }

    private static void TestRemembers()
    {
        CharacterController bat = Spawn("dire_bat", -1), foe = Hero(4);
        var all = new List<CharacterController> { bat, foe };
        SightRecorder.StartOfBattle(all);
        Vanish(foe);
        foe.GridPosition += Vector2Int.right;
        SightRecorder.OnMoved(foe, all);
        Assert(LastKnownPositionTracker.Ensure(bat).StandsWhereBelieved(foe), "A bat follows an invisible foe that walks inside its 40 ft.");
        foe.GridPosition = Here + new Vector2Int(12, 0);
        SightRecorder.OnMoved(foe, all);
        Expect("Gone beyond it, the last square is remembered", LastKnownPositionTracker.Ensure(bat).HasLastKnownPosition(foe), true);
        SightRecorder.AtTurnStart(bat, all, null);
        Expect("and forgotten once the bat feels that nobody is there", LastKnownPositionTracker.Ensure(bat).HasLastKnownPosition(foe), false);
    }

    // ── Moving, gazes ────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestMovement()
    {
        CharacterController grim = Spawn("grimlock"), goblin = Spawn("goblin_warrior"), bat = Spawn("wolf"), seer = Hero();
        Spell(seer, SpellNames.TRUE_SEEING);
        Vector2Int next = Here + Vector2Int.right;
        string Moves(CharacterController c)
            => MoveCost.Into(c, next).Thirds + (MovementTerrain.FogStepRefusal(c, next) == null ? " step" : "")
               + (RunRules.IsSightObscuredAt(c, next, AreaEffectManager.Instance.GetAllAreaEffects(), out _) ? "" : " run");
        string open = Moves(goblin);
        InFog(() =>
        {
            Expect("A grimlock in fog moves as in the open", Moves(grim), open);
            Assert(Moves(goblin) != open && !Moves(goblin).Contains("run") && !Moves(goblin).Contains("step"), "A goblin does not", Moves(goblin));
            Expect("nor a wolf by its nose", Moves(bat), Moves(goblin));
            Expect("nor a human with true seeing", Moves(seer), Moves(goblin));
        });
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("In the dark the grimlock does too", Moves(grim), open);
            Expect("and true seeing", Moves(seer), open);
            Assert(Moves(Hero()) != open, "A human does not");
        });
        Around<SolidFogAreaEffect>(() =>
        {
            Assert(MovementTerrain.FogAt(grim, next, null, out _) == FogHindrance.SolidFog, "Solid Fog holds it (PHB p.281)");
            Assert(!RunRules.IsSightObscuredAt(grim, next, AreaEffectManager.Instance.GetAllAreaEffects(), out _), "though it knows its way");
        });
    }

    /// <summary>
    /// The run and the charge of a grimlock on the map: through fog, not over the ice of a Sleet Storm nor through Solid Fog
    /// (reading 6 of the step in RULES_COVERAGE 4.1).
    /// </summary>
    private static void TestRunAndCharge()
    {
        GameManager gm = GameManager.Instance;
        CharacterController grim = Spawn("grimlock"), foe = Hero();
        Vector2Int from = new Vector2Int(3, 10), next = new Vector2Int(4, 10), end = new Vector2Int(9, 10);
        grim.MoveToCell(gm.Grid.GetCell(from), markAsMoved: false);
        foe.MoveToCell(gm.Grid.GetCell(new Vector2Int(10, 10)), markAsMoved: false);
        grim.Actions.Reset();
        string Ways()
        {
            AoOPathResult run = gm.FindRunPath(grim, end, 24, out _);
            return (run.Path != null && run.Path.Count > 0 ? "run " : "") + (gm.CanChargeTarget(grim, foe, logFailures: false) ? "charge " : "")
                + (MovementTerrain.FogStepRefusal(grim, next) == null ? "step " : "") + MovementTerrain.FogAt(grim, next, null, out _)
                + " " + MovementTerrain.Classify(grim, next, out _) + " " + MoveCost.Into(grim, next).Thirds;
        }
        void In<T>(string what, string want) where T : PersistentAreaEffect
            => TestHelpers.InZone<T>(2, 12, 8, 12, () => Expect(what, Ways(), want));
        const string free = "run charge step None None 3";
        Expect("A grimlock on open ground", Ways(), free);
        In<FogCloudAreaEffect>("In a fog cloud", free);
        In<SleetStormAreaEffect>("On the ice of a Sleet Storm, which it pays for once (PHB p.280)", "PoorVisibility Slows 6");
        In<SolidFogAreaEffect>("In Solid Fog, 5 ft. to a move (PHB p.281)", "SolidFog Slows " + 3 * grim.Stats.MoveRange);
        grim.Stats.FreedomOfMovementActive = true;
        In<SleetStormAreaEffect>("With Freedom of Movement in the sleet", free);
        In<SolidFogAreaEffect>("and in Solid Fog", free);
        grim.Stats.FreedomOfMovementActive = false;
        grim.Stats.FlySpeedFeet = 30;
        grim.SetElevation(10, "test");
        TestHelpers.InZone<SleetStormAreaEffect>(2, 12, 8, 12, () =>
            Assert(MovementTerrain.FogAt(grim, next, null, out _) == FogHindrance.None && MoveCost.OfAir(grim, next, 10).Thirds == 3, "Flying over the ice it is not held"));
        TestHelpers.ReleaseFromGrid(grim);
        TestHelpers.ReleaseFromGrid(foe);
    }

    private static void TestFrightfulPresence()
    {
        CharacterController dragon = Spawn("dragon_red_young_adult", 3);
        bool Witnesses(CharacterController c) => GameManager.Instance.IsFrightfulPresenceWitness(dragon, c, 19, 30, bearerIsDragon: true);
        CharacterController hero = Hero(), grim = Spawn("grimlock"), mantle = Spawn("darkmantle");
        grim.SetTeam(CharacterTeam.Player);
        mantle.SetTeam(CharacterTeam.Player);
        Assert(Witnesses(hero) && Witnesses(mantle), "A human and a darkmantle witness a dragon's frightful presence (MM p.309)");
        Assert(grim.CanVisuallyPerceive(dragon) && !Witnesses(grim), "A grimlock perceives the dragon and sees nothing frightful (MM p.140)");
        Blind(mantle);
        Assert(mantle.CanVisuallyPerceive(dragon) && !Witnesses(mantle), "nor does a blinded darkmantle");
    }

    private static void TestGazeAndFigments()
    {
        CharacterController basilisk = Spawn("basilisk", 1), mantle = Spawn("darkmantle"), caster = Hero(3);
        Assert(GazeRules.LookingTest(mantle, basilisk).Looking, "A darkmantle's eyes meet a gaze", GazeRules.LookingTest(mantle, basilisk).Reason);
        Blind(mantle);
        Assert(mantle.CanVisuallyPerceive(basilisk) && !GazeRules.LookingTest(mantle, basilisk).Looking, "Blinded it perceives the basilisk and meets no gaze (DMG p.290)");
        MirrorImageRules.Grant(caster, 4);
        Assert(MirrorImageRules.WhyNoPick(mantle, caster) != null, "Blinded it is not fooled by figments", MirrorImageRules.WhyNoPick(mantle, caster));
        mantle.RemoveCondition(CombatConditionType.Blinded);
        Assert(MirrorImageRules.WhyNoPick(mantle, caster) == null, "Seeing it is (PHB p.254)", MirrorImageRules.WhyNoPick(mantle, caster));
        InFog(() => Assert(MirrorImageRules.WhyNoPick(mantle, caster) != null && mantle.CanVisuallyPerceive(caster), "In fog it perceives the caster alone"));
        Assert(MirrorImageRules.WhyNoPick(Spawn("erinyes"), caster) == "true seeing", "An erinyes sees through them (MM p.54)");
    }

    // ── Daylight ─────────────────────────────────────────────────────────────────────────────────────────────────

    private static string Dazzled(CharacterController c)
        => $"{LightSensitivityRules.IsDazzled(c)} {c.Stats.ConditionAttackPenalty} {c.Stats.GetConditionSkillModifier("Spot")} {c.Stats.GetConditionSkillModifier("Listen")}";

    private static void TestLightSensitivity()
    {
        const string no = "False 0 0 0", yes = "True -1 -1 0";
        CharacterController orc = Spawn("orc_warrior"), kobold = Spawn("kobold_warrior"), goblin = Spawn("goblin_warrior"), duergar = Hero(0, "Duergar");
        Expect("An orc in a lit room (DR19)", Dazzled(orc), no);
        Around<DaylightAreaEffect>(() =>
        {
            Expect("In a Daylight (MM p.203)", Dazzled(orc), yes);
            Expect("A kobold (MM p.161)", Dazzled(kobold), yes);
            Expect("A duergar (MM p.92)", Dazzled(duergar), yes);
            Expect("A goblin", Dazzled(goblin), no);
            orc.ApplyCondition(CombatConditionType.Dazzled, 5, "OtherSensesTests");
            Expect("Dazzled by something else too: once", Dazzled(orc), yes);
            orc.RemoveCondition(CombatConditionType.Dazzled);
            Around<DarknessAreaEffect>(() => Expect("Where a Darkness cancels the light", Dazzled(orc), no));
            Blind(kobold);
            Expect("Blinded eyes are not dazzled", LightSensitivityRules.IsDazzled(kobold), false);
        });
        Expect("After it", Dazzled(orc), no);
        LightField.Add(new LightSource("Torch", 20, 40).LyingAt(Here));
        Expect("By a torch", Dazzled(orc), no);
        LightField.Clear();
    }

    private static void TestLightBlindness()
    {
        CharacterController drow = Hero(0, "Drow"), orc = Spawn("orc_warrior"), inside = Hero(0, "Drow");
        string State() { LightSensitivityRules.Update(drow, null); return drow.HasCondition(CombatConditionType.Blinded) + " " + LightSensitivityRules.IsDazzled(drow); }
        Expect("A drow in a lit room", State(), "False False");
        Around<DaylightAreaEffect>(() =>
        {
            Expect("Coming into a Daylight it is blinded (MM p.103)", State(), "True False");
            drow.RemoveCondition(CombatConditionType.Blinded);
            Expect("Then dazzled, and not blinded again while it stays", State(), "False True");
            drow.GridPosition = Here + new Vector2Int(40, 0);
            Expect("Outside", State(), "False False");
            drow.GridPosition = Here;
            Expect("Coming in again", State(), "True False");
            LightSensitivityRules.Update(orc, null);
            Assert(!orc.HasCondition(CombatConditionType.Blinded) && LightSensitivityRules.IsDazzled(orc), "An orc is never blinded by it");
            LightSensitivityRules.Update(inside, null);
            inside.ResetForNewCreature("test");
            Assert(!inside.StoodInDaylight, "A slot's next creature comes into the light anew (CRE-046)");
        });
    }
}
}
