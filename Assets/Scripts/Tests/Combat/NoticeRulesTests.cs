using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Noticing the unseen (NoticeRules) and who writes a sighting down when (SightRecorder), batch 17 step 6 (DMG p.32, p.295; PHB
/// p.78-79, p.83; readings R9-R12, DR6-DR9, DR21, DR24): the DCs and the three results as pure functions; the turn-start checks
/// with listeners of +50 or -50, so that the unseeded d20 decides nothing; what a blow tells; how a square is remembered and
/// forgotten; checks that need sight, and Lullaby. The levels at a forced die are in the scenarios rules/fs-hear-*, fs-spot-*.
/// Play mode only: CharacterController.Init and the zones need Awake (TST-009).
/// </summary>
public static class NoticeRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-200, -200);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== NOTICE RULES TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        try
        {
            TestListenDc();
            TestSpotDcAndLevels();
            TestPace();
            TestHeard();
            TestNotHeard();
            TestOneMoveSilentlyRoll();
            TestOnceATurn();
            TestSpot();
            TestTryAgain();
            TestDirections();
            TestStruck();
            TestOtherAttacks();
            TestCommandWords();
            TestSighted();
            TestLearnsBetter();
            TestClearField();
            TestVanishes();
            TestEverybodyLooks();
            TestSkillsWithoutSight();
            TestLullaby();
        }
        finally
        {
            LightField.Clear();
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
        Debug.Log($"====== Notice Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController Create(string name, CharacterTeam team, int east, int north = 0, string cls = "Fighter")
    {
        CharacterController c = TestHelpers.CreateCharacter("NR_" + name, cls, level: 5, gridPosition: Here + new Vector2Int(east, north));
        c.SetTeam(team);
        c.GridPosition = Here + new Vector2Int(east, north);
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    private static CharacterController Hero(int east = 0) => Create("Hero", CharacterTeam.Player, east);

    private static CharacterController Foe(int east, int north = 0, bool invisible = true)
    {
        CharacterController c = Create("Foe", CharacterTeam.Enemy, east, north);
        if (invisible)
            Vanish(c);
        return c;
    }

    private static void Vanish(CharacterController c)
    {
        c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY).Clone(), c.Stats.CharacterName, 10);
        c.ApplyInvisibilityEffect(10, c, isMoving: false);
    }

    private static void Skill(CharacterController c, string skill, int bonus)
        => c.Stats.Bonuses.Set("test_" + skill, BonusTarget.Skill, BonusType.Circumstance, bonus, "Test fixture", skill);

    private static LastKnownPositionTracker Knows(CharacterController c) => LastKnownPositionTracker.Ensure(c);

    /// <summary>The start of <paramref name="actor"/>'s turn, with nobody else on the field but <paramref name="others"/>.</summary>
    private static void Turn(CharacterController actor, params CharacterController[] others)
    {
        Knows(actor).BeginTurn();
        PerceptionRules.ProcessTurnStart(actor, All(actor, others));
    }

    private static List<CharacterController> All(CharacterController actor, params CharacterController[] others)
    {
        var all = new List<CharacterController> { actor };
        all.AddRange(others);
        return all;
    }

    /// <summary>What <paramref name="c"/> knows of <paramref name="foe"/>.</summary>
    private static string Known(CharacterController c, CharacterController foe)
    {
        LastKnownPositionTracker t = Knows(c);
        if (t.IsPinpointedThisRound(foe))
            return "square";
        if (t.TryGetPresence(foe, out NoticedPresence p))
            return p.Direction.HasValue ? "direction " + p.Direction.Value.x + "," + p.Direction.Value.y : "presence";
        return t.HasLastKnownPosition(foe) ? "remembered" : "nothing";
    }

    // ── The numbers ──────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestListenDc()
    {
        Expect("A foe that fought: DC", NoticeRules.ListenDc(true, null, MovePace.Half, true, 5, false), 0);
        Expect("60 ft. away: DC", NoticeRules.ListenDc(true, null, MovePace.Half, true, 60, false), 6);
        Expect("and behind a wall: DC", NoticeRules.ListenDc(true, null, MovePace.Half, true, 60, true), 11);
        Expect("One that crept, Move Silently 17: DC", NoticeRules.ListenDc(false, 17, MovePace.Half, true, 5, false), 17);
        Expect("at full speed, invisible: DC (DMG p.295)", NoticeRules.ListenDc(false, 17, MovePace.Full, true, 5, false), 13);
        Expect("at full speed, in fog: DC (PHB p.79)", NoticeRules.ListenDc(false, 17, MovePace.Full, false, 5, false), 12);
        Expect("running, either way: DC", NoticeRules.ListenDc(false, 17, MovePace.Headlong, true, 5, false), -3);
        Expect("running, in fog: DC", NoticeRules.ListenDc(false, 17, MovePace.Headlong, false, 5, false), -3);
        Expect("One that did neither: DC", NoticeRules.ListenDc(false, null, MovePace.Half, true, 5, false), null);
    }

    private static void TestSpotDcAndLevels()
    {
        Expect("Spot against an active creature", NoticeRules.SpotDc(true, false, false), 20);
        Expect("against one that holds still", NoticeRules.SpotDc(false, false, false), 30);
        Expect("against an immobile one", NoticeRules.SpotDc(false, true, false), 40);
        Expect("against an undead that holds still", NoticeRules.SpotDc(false, false, true), 40);
        Expect("One short", NoticeRules.LevelOf(19, 20), NoticeLevel.None);
        Expect("The DC itself", NoticeRules.LevelOf(20, 20), NoticeLevel.Presence);
        Expect("Beaten by 9", NoticeRules.LevelOf(29, 20), NoticeLevel.Presence);
        Expect("Beaten by 10", NoticeRules.LevelOf(30, 20), NoticeLevel.Direction);
        Expect("Beaten by 19", NoticeRules.LevelOf(39, 20), NoticeLevel.Direction);
        Expect("Beaten by 20", NoticeRules.LevelOf(40, 20), NoticeLevel.Square);
    }

    private static void TestPace()
    {
        Expect("3 squares of a speed of 6", NoticeRules.PaceOf(MoveKind.Move, 3, 6), MovePace.Half);
        Expect("4 squares of a speed of 6", NoticeRules.PaceOf(MoveKind.Move, 4, 6), MovePace.Full);
        Expect("A 5-foot step of a speed of 1", NoticeRules.PaceOf(MoveKind.FiveFootStep, 1, 1), MovePace.Half);
        Expect("A run", NoticeRules.PaceOf(MoveKind.Run, 2, 6), MovePace.Headlong);
        Expect("A charge", NoticeRules.PaceOf(MoveKind.Charge, 2, 6), MovePace.Headlong);

        CharacterController c = Foe(3);
        NoticeRules.Moved(c, MovePace.Full);
        NoticeRules.Moved(c, MovePace.Half);
        Expect("The loudest move of a turn counts", Knows(c).Activity.Pace, MovePace.Full);
        Knows(c).BeginTurn();
        NoticeRules.Moved(c, MovePace.Half);
        Expect("and the next turn starts afresh", Knows(c).Activity.Pace, MovePace.Half);
    }

    // ── Listening and looking ────────────────────────────────────────────────────────────────────────────────────

    private static void TestHeard()
    {
        CharacterController hero = Hero(), foe = Foe(6);
        Skill(hero, "Listen", 50);
        Turn(hero, foe);
        Expect("A foe that did nothing", Known(hero, foe), "nothing");
        NoticeRules.Moved(foe, MovePace.Half);
        Turn(hero, foe);
        Expect("One that moved, never seen before", Known(hero, foe), "square");
        Assert(Knows(hero).GetLastKnownPosition(foe) == foe.GridPosition, "the square is where it stands");
        Turn(hero, foe);
        Expect("No new sound: the square of the last turn", Known(hero, foe), "remembered");
        NoticeRules.FoughtOrSpoke(foe);
        Turn(hero, foe);
        Expect("One that fought", Known(hero, foe), "square");

        // What its entry gives it in this setting counts (batch 17 step 10, CHR-256), its printed total does not have it.
        CharacterController grimlock = Foe(6);
        grimlock.Stats.ConditionalSkillBonuses = new List<ConditionalSkillBonus> { new ConditionalSkillBonus("Move Silently", 100, BonusType.Racial, SkillBonusConditions.Underground, 0) };
        NoticeRules.Moved(grimlock, MovePace.Half);
        Turn(hero, grimlock);
        Expect("One that is quiet underground", Known(hero, grimlock), "nothing");

        // Whatever hides it (DR21).
        CharacterController fogged = Foe(4, 0, invisible: false);
        NoticeRules.Moved(fogged, MovePace.Half);
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 2, Here.x + 5, Here.y - 2, Here.y + 2, () =>
        {
            Assert(!SightRules.Sees(hero, fogged), "control: a foe in fog is unseen");
            Turn(hero, fogged);
            Expect("A foe in fog is heard like an invisible one", Known(hero, fogged), "square");
        });
    }

    private static void TestNotHeard()
    {
        CharacterController foe = Foe(3);
        void Hears(string who, System.Action<CharacterController> change, string want)
        {
            CharacterController hero = Hero();
            Skill(hero, "Listen", 50);
            change(hero);
            NoticeRules.FoughtOrSpoke(foe);
            Turn(hero, foe);
            Expect(who, Known(hero, foe), want);
        }
        Hears("A listener", c => { }, "square");
        Hears("A deaf one", c => c.ApplyCondition(CombatConditionType.Deafened, 10, "NoticeRulesTests"), "nothing");
        Hears("A silenced one", c => c.Stats.SilenceActive = true, "nothing");
        Hears("A blinded one", c => c.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests"), "square");
        Hears("One with poor ears", c => Skill(c, "Listen", -50), "nothing");
        foe.Stats.SilenceActive = true;
        Hears("A listener, to a silenced foe that fought", c => { }, "nothing");
        foe.Stats.SilenceActive = false;
        Hears("and once the silence is over", c => { }, "square");
    }

    private static void TestOneMoveSilentlyRoll()
    {
        CharacterController foe = Foe(3), one = Hero(), other = Create("Other", CharacterTeam.Player, 0, 2);
        NoticeRules.Moved(foe, MovePace.Half);
        Assert(!Knows(foe).Activity.MoveSilently.HasValue, "nobody listens: no Move Silently roll");
        Turn(one, foe);
        int? roll = Knows(foe).Activity.MoveSilently;
        Assert(roll.HasValue, "the first listener has it rolled");
        bool same = true;
        for (int i = 0; i < 12; i++)
        {
            Turn(other, foe);
            same &= Knows(foe).Activity.MoveSilently == roll;
            NoticeRules.Moved(foe, MovePace.Half); // more steps of the same turn
        }
        Assert(same, "and every other listener, and the rest of the walk, has the same result");
        Knows(foe).BeginTurn();
        NoticeRules.Moved(foe, MovePace.Half);
        Assert(!Knows(foe).Activity.MoveSilently.HasValue, "its next turn's walk needs a new one");
    }

    private static void TestOnceATurn()
    {
        CharacterController hero = Hero(), foe = Foe(3);
        Skill(hero, "Listen", 50);
        Turn(hero, foe);
        NoticeRules.FoughtOrSpoke(foe);
        PerceptionRules.ProcessTurnStart(hero, All(hero, foe));
        Expect("A delayed turn that goes on makes no second check", Known(hero, foe), "nothing");
        Turn(hero, foe);
        Expect("the next turn does", Known(hero, foe), "square");
    }

    private static void TestSpot()
    {
        // Deaf, so that only its eyes count. +50 beats the DC of 20 by more than 20.
        CharacterController Watcher(int spot = 50)
        {
            CharacterController c = Hero();
            c.ApplyCondition(CombatConditionType.Deafened, 10, "NoticeRulesTests");
            Skill(c, "Spot", spot);
            return c;
        }
        CharacterController foe = Foe(6);
        CharacterController hero = Watcher();
        Turn(hero, foe);
        Expect("No new chance, no Spot check (R10)", Known(hero, foe), "nothing");
        NoticeRules.Moved(foe, MovePace.Half);
        Turn(hero, foe);
        Expect("An active invisible foe within 30 ft.", Known(hero, foe), "square");
        CharacterController far = Foe(7);
        NoticeRules.Moved(far, MovePace.Half);
        hero = Watcher();
        Turn(hero, far);
        Expect("One 35 ft. away", Known(hero, far), "nothing");
        hero = Watcher(-50);
        NoticeRules.Moved(foe, MovePace.Half);
        Turn(hero, foe);
        Expect("With poor eyes", Known(hero, foe), "nothing");
        hero = Watcher();
        hero.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
        NoticeRules.Moved(foe, MovePace.Half);
        Turn(hero, foe);
        Expect("Blinded (DR7)", Known(hero, foe), "nothing");
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 2, Here.x + 5, Here.y - 2, Here.y + 2, () =>
        {
            hero = Watcher();
            NoticeRules.Moved(foe, MovePace.Half);
            Turn(hero, foe);
            Expect("Behind a fog that would hide it anyway (DR7)", Known(hero, foe), "nothing");
            CharacterController plain = Foe(4, 0, invisible: false);
            NoticeRules.Moved(plain, MovePace.Half);
            Turn(hero, plain);
            Expect("A foe that only the fog hides: no Spot check", Known(hero, plain), "nothing");
        });
    }

    /// <summary>The move action (batch 17 step 9, R10): what the free checks missed, one roll without a penalty, whatever the sense.</summary>
    private static void TestTryAgain()
    {
        CharacterController hero = Hero(), foe = Foe(6);
        Skill(hero, "Listen", -50);
        Skill(hero, "Spot", -50);
        NoticeRules.Moved(foe, MovePace.Half);
        Turn(hero, foe);
        Expect("The free checks fail", Known(hero, foe), "nothing");
        Assert(!NoticeRules.TryAgain(hero, NoticeRules.ListenVariant, All(hero, foe), null) && Known(hero, foe) == "nothing", "a second try can fail too");
        Skill(hero, "Listen", 50);
        Assert(NoticeRules.TryAgain(hero, NoticeRules.ListenVariant, All(hero, foe), null), "Listening again hears what the first check missed");
        Expect("and learns", Known(hero, foe), "square");

        hero = Hero();
        Skill(hero, "Spot", 60);
        CharacterController still = Foe(5), far = Foe(7), seen = Foe(3, 0, invisible: false);
        Turn(hero, still, far);
        Expect("A foe that holds still gives no free Spot check", Known(hero, still), "nothing");
        Assert(!NoticeRules.TryAgain(hero, NoticeRules.ListenVariant, All(hero, still), null), "nor a sound to listen for");
        Assert(NoticeRules.TryAgain(hero, NoticeRules.SpotVariant, All(hero, still, far, seen), null) && Known(hero, still) == "square", "but looking finds it (DMG p.295: DC 30)");
        Expect("one 35 ft. off it does not", Known(hero, far), "nothing");

        Expect("Without scent: smelling", NoticeRules.TryAgainRefusal(hero, NoticeRules.SmellVariant) != null, true);
        hero.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
        Expect("Blinded: looking", NoticeRules.TryAgainRefusal(hero, NoticeRules.SpotVariant) != null, true);
        Expect("Blinded: listening", NoticeRules.TryAgainRefusal(hero, NoticeRules.ListenVariant), null);
        hero.ApplyCondition(CombatConditionType.Deafened, 10, "NoticeRulesTests");
        Expect("Deaf: listening", NoticeRules.TryAgainRefusal(hero, NoticeRules.ListenVariant) != null, true);
    }

    // ── Directions and blows ─────────────────────────────────────────────────────────────────────────────────────

    private static void TestDirections()
    {
        CharacterController hero = Hero();
        void Way(int east, int north, int x, int y)
        {
            CharacterController foe = Foe(east, north, invisible: false);
            Expect($"The way to ({east}, {north})", NoticeRules.DirectionTo(hero, foe), new Vector2Int(x, y));
        }
        Way(5, 0, 1, 0);
        Way(0, 5, 0, 1);
        Way(-5, -5, -1, -1);
        Way(5, 1, 1, 0);
        Way(5, 3, 1, 1);
        Way(-1, 6, 0, 1);
        CharacterController above = Foe(0, 0, invisible: false);
        above.SetElevation(20, "test");
        Expect("The way to one straight above", NoticeRules.DirectionTo(hero, above), Vector2Int.zero);
    }

    private static void TestStruck()
    {
        CharacterController hero = Hero(), foe = Foe(1);
        NoticeRules.OnStruck(hero, foe, ranged: false, null);
        Expect("A blow from beside", Known(hero, foe), "square");
        CharacterController archer = Foe(0, 8);
        NoticeRules.OnStruck(hero, archer, ranged: true, null);
        Expect("An arrow (DR9)", Known(hero, archer), "direction 0,1");
        NoticeRules.OnStruck(hero, archer, ranged: true, null);
        Expect("The next one from there", Known(hero, archer), "direction 0,1");
        CharacterController ogre = Foe(2);
        ogre.Stats.SetBaseSizeCategory(SizeCategory.Large);
        Assert(ogre.HasReachOverFiveFeet(), "control: a Large creature has more reach than 5 ft.");
        NoticeRules.OnStruck(hero, ogre, ranged: false, null);
        Expect("A blow of a creature with a longer reach (R12)", Known(hero, ogre), "direction 1,0");
        CharacterController seen = Foe(-1, 0, invisible: false);
        NoticeRules.OnStruck(hero, seen, ranged: false, null);
        Expect("A blow of one it sees: the square it saw it in", Known(hero, seen), "remembered");
        CharacterController friend = Create("Friend", CharacterTeam.Player, 0, 1);
        Vanish(friend);
        NoticeRules.OnStruck(hero, friend, ranged: false, null);
        Expect("A blow of a friend", Known(hero, friend), "nothing");
        Knows(hero).BeginTurn();
        Expect("The arrow, in its next turn", Known(hero, archer), "direction 0,1");
        Knows(hero).BeginTurn();
        Expect("and in the one after", Known(hero, archer), "nothing");
    }

    /// <summary>Attacks that are neither a weapon's nor a spell's: Lay on Hands on an undead, and a trip that touches and then fails.</summary>
    private static void TestOtherAttacks()
    {
        System.Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        try
        {
            CharacterController undead = Create("Zombie", CharacterTeam.Enemy, 0), paladin = Create("Paladin", CharacterTeam.Player, 1, 0, "Paladin");
            undead.Stats.CreatureType = "Undead";
            undead.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
            undead.Stats.CharacterAlignment = Alignment.NeutralEvil;
            paladin.Stats.CHA = 16;
            ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == LayOnHandsRules.TouchAttackRollContext ? 1 : natural;
            LayOnHandsResult touch = LayOnHandsRules.Resolve(paladin, undead);
            Assert(touch.Performed && !touch.TouchHit, "control: a missed Lay on Hands", touch.Refusal);
            Expect("It tells a blinded undead", Known(undead, paladin), "nothing");
            Assert(Knows(paladin).Activity.FoughtAt > 0, "but it is an attack, and heard");
            paladin.StartNewTurn();
            ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == LayOnHandsRules.TouchAttackRollContext ? 20 : natural;
            touch = LayOnHandsRules.Resolve(paladin, undead);
            Assert(touch.TouchHit, "control: one that hits", touch.Refusal);
            Expect("It tells", Known(undead, paladin), "square");

            CharacterController blind = Hero(), tripper = Foe(1, 0, invisible: false);
            blind.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
            ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == "Trip touch attack" || ctx == "Trip Strength check" ? 1 : ctx == "Trip defense check" ? 20 : natural;
            SpecialAttackResult trip = tripper.ExecuteSpecialAttack(SpecialAttackType.Trip, blind);
            Assert(!trip.Success && !trip.TouchHit, "control: a trip that touches nobody", trip.Log);
            Expect("It tells a blinded victim", Known(blind, tripper), "nothing");
            tripper.StartNewTurn();
            ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == "Trip touch attack" ? 20 : ctx == "Trip Strength check" ? 1 : ctx == "Trip defense check" ? 20 : natural;
            trip = tripper.ExecuteSpecialAttack(SpecialAttackType.Trip, blind);
            Assert(!trip.Success && trip.TouchHit, "control: a trip that touches and fails", trip.Log);
            Expect("The touch tells", Known(blind, tripper), "square");
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
        }
    }

    /// <summary>The word that works a ring or a wondrous item is speech (DMG p.213, p.295).</summary>
    private static void TestCommandWords()
    {
        CharacterController c = Hero();
        c.Actions.Reset();
        Assert(Knows(c).Activity.FoughtAt == 0, "control: silent so far");
        bool worked = RingActivationManager.TryActivateRing(c, RingFactory.CreateInvisibilityRing(), out string message);
        Assert(worked && Knows(c).Activity.FoughtAt > 0, "A ring's command word is heard", message);
        CharacterController other = Hero();
        worked = WondrousItemActivation.TryActivate(other, WondrousItemFactory.CreateBootsOfLevitation(), out message);
        Assert(worked && Knows(other).Activity.FoughtAt > 0, "A wondrous item's too", message);
    }

    // ── What is seen ─────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestSighted()
    {
        CharacterController hero = Hero(), foe = Foe(3, 0, invisible: false);
        SightRecorder.StartOfBattle(All(hero, foe));
        Assert(Knows(hero).StandsWhereBelieved(foe) && Knows(foe).StandsWhereBelieved(hero), "the battle start: each knows where the other stands");
        foe.GridPosition = Here + new Vector2Int(5, 0);
        SightRecorder.OnMoved(foe, All(hero, foe));
        Assert(Knows(hero).StandsWhereBelieved(foe), "a step is seen");
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 7, Here.x + 12, Here.y - 2, Here.y + 2, () =>
        {
            foe.GridPosition = Here + new Vector2Int(6, 0);
            SightRecorder.OnMoved(foe, All(hero, foe));
            foe.GridPosition = Here + new Vector2Int(9, 0);
            SightRecorder.OnMoved(foe, All(hero, foe));
            Assert(Knows(hero).GetLastKnownPosition(foe) == Here + new Vector2Int(6, 0), "walking into fog, it is remembered at the edge",
                "at " + Knows(hero).GetLastKnownPosition(foe));
            Assert(!Knows(hero).StandsWhereBelieved(foe), "and is not there any more");
        });
    }

    private static void TestLearnsBetter()
    {
        CharacterController hero = Hero(), foe = Foe(4, 0, invisible: false);
        SightRecorder.StartOfBattle(All(hero, foe));
        Vanish(foe);
        foe.GridPosition = Here + new Vector2Int(4, 4);
        SightRecorder.OnMoved(foe, All(hero, foe));
        Expect("An invisible foe walks off, and nothing tells the observer", Known(hero, foe), "remembered");
        hero.GridPosition = Here + new Vector2Int(3, 0);
        SightRecorder.OnMoved(hero, All(hero, foe));
        Expect("Beside the empty square it cannot tell either", Known(hero, foe), "remembered");
        hero.GridPosition = Here + new Vector2Int(4, 0);
        SightRecorder.OnMoved(hero, All(hero, foe));
        Expect("Standing in it, it knows better (DR8)", Known(hero, foe), "nothing");

        // A foe that fog hid: once the fog is gone the empty square is plain to see, wherever the foe went.
        CharacterController watcher = Hero(), sneak = Foe(4, 0, invisible: false);
        Knows(watcher).UpdateLastKnownPosition(sneak);
        sneak.GridPosition = Here + new Vector2Int(10, 0);
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 3, Here.x + 11, Here.y - 2, Here.y + 2, () =>
        {
            Turn(watcher, sneak);
            Expect("In the fog the old square may still hold it", Known(watcher, sneak), "remembered");
        });
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 8, Here.x + 11, Here.y - 2, Here.y + 2, () =>
        {
            Turn(watcher, sneak);
            Expect("With the old square in view, it is seen to be empty", Known(watcher, sneak), "nothing");
        });
    }

    private static void TestClearField()
    {
        CharacterController hero = Hero(), foe = Foe(3, 0, invisible: false);
        List<CharacterController> all = All(hero, foe);
        Assert(SightRules.IsClearField(all), "two creatures in a bright room: nothing hides anybody");
        hero.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
        Assert(!SightRules.IsClearField(all), "not with a blinded one");
        hero.RemoveCondition(CombatConditionType.Blinded);
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 50, Here.x + 51, Here.y, Here.y, () => Assert(!SightRules.IsClearField(all), "nor with a fog cloud anywhere"));
        TestHelpers.InLight(LightLevel.Dark, () => Assert(!SightRules.IsClearField(all), "nor in the dark"));
        Vanish(foe);
        Assert(!SightRules.IsClearField(all), "nor with an invisible one");
    }

    /// <summary>What comes into view without a step is noted at the end of the turn; nobody forgets a square there.</summary>
    private static void TestEverybodyLooks()
    {
        CharacterController hero = Hero(), foe = Foe(3), hidden = Foe(5);
        Knows(hero).UpdateLastKnownPosition(hidden);
        hidden.GridPosition = Here + new Vector2Int(8, 0);
        foe.ClearInvisibilityEffect();
        foe.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.INVISIBILITY);
        SightRecorder.EverybodyLooks(All(hero, foe, hidden));
        Assert(Knows(hero).StandsWhereBelieved(foe), "A foe whose invisibility ran out is noted where it stands");
        Expect("An unseen one's old square", Known(hero, hidden), "remembered");
        Assert(!Knows(hero).StandsWhereBelieved(hidden), "is the old one");
    }

    private static void TestVanishes()
    {
        CharacterController hero = Hero(), blind = Create("Blind", CharacterTeam.Player, 0, 1), foe = Foe(3, 0, invisible: false);
        blind.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
        SightRecorder.NoteWhoSees(foe, All(hero, blind, foe), clear: false);
        Vanish(foe);
        Expect("Who saw it vanish knows where", Known(hero, foe), "remembered");
        Expect("Who is blinded does not", Known(blind, foe), "nothing");
    }

    // ── Checks ───────────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestSkillsWithoutSight()
    {
        CharacterController c = Hero();
        Skill(c, "Spot", 50);
        Skill(c, "Listen", 50);
        Skill(c, "Search", 50);
        Assert(c.Stats.RollSkillCheck("Spot") > 50, "control: a sighted creature's Spot check");
        c.ApplyCondition(CombatConditionType.Blinded, 10, "NoticeRulesTests");
        Expect("Blinded: Spot fails (DMG p.300)", c.Stats.RollSkillCheck("Spot"), -1);
        Assert(c.Stats.RollSkillCheck("Listen") > 40, "Listen does not");
        Assert(c.Stats.RollSkillCheck("Search") > 40, "nor Search, with its -4");
        c.RemoveCondition(CombatConditionType.Blinded);
        TestHelpers.InLight(LightLevel.Dark, () => Expect("In the dark: Spot fails (CMB-228)", c.Stats.RollSkillCheck("Spot"), -1));
    }

    private static void TestLullaby()
    {
        CharacterController c = Hero();
        int listen = c.Stats.GetSkillBonus("Listen"), spot = c.Stats.GetSkillBonus("Spot"), hide = c.Stats.GetSkillBonus("Hide");
        c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.LULLABY).Clone(), "Bard", 10);
        Expect("Lullaby on Listen (PHB p.249)", c.Stats.GetSkillBonus("Listen") - listen, -5);
        Expect("on Spot", c.Stats.GetSkillBonus("Spot") - spot, -5);
        Expect("on Hide", c.Stats.GetSkillBonus("Hide") - hide, 0);
    }
}
}
