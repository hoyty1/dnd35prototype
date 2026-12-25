using System.Collections.Generic;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Hide against Spot, creatures that wait, and skill bonuses by setting (HidingRules, SkillSettingRules; batch 17 step 10; PHB p.64, p.76,
/// p.83, p.151; MM p.36, p.38, p.113, p.140, p.202, p.222; readings R19, DR7, DR35). The checks are at +60 or -60, so that the unseeded d20
/// decides nothing. Play mode only: CharacterController.Init and the zones need Awake (TST-009).
/// </summary>
public static class HidingRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-300, -300);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== HIDING RULES TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        try
        {
            Each(TestHiddenAtTheStart);
            Each(TestSeenAtTheStart);
            Each(TestWhoMayHide);
            Each(TestHidingPlaceLost);
            Each(TestMoveAndAttack);
            Each(TestCubeIsLookedForAgain);
            Each(TestStillUntilItMoves);
            Each(TestScriptedAwareness);
            Each(TestSecondLook);
            Each(TestSecondLookAtKnownSquare);
            Each(TestFirstCheckLater);
            Each(TestUnconsciousHidesNoMore);
            Each(TestOtherSensesFindIt);
            Each(TestForgotten);
            Each(TestTie);
            Each(TestSettings);
        }
        finally
        {
            Clean();
        }
        Debug.Log($"====== Hiding Rules Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Each(System.Action test)
    {
        try { test(); }
        finally { Clean(); }
    }

    private static void Clean()
    {
        LightField.Clear();
        TestHelpers.DestroyCharacters(_created.ToArray());
        _created.Clear();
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

    // ── Fixtures ─────────────────────────────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, CharacterTeam team, int east, string className = "Fighter")
    {
        CharacterController c = TestHelpers.CreateCharacter("HR_" + name, className, level: 5, gridPosition: Here + new Vector2Int(east, 0));
        c.SetTeam(team);
        c.GridPosition = Here + new Vector2Int(east, 0);
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    private static CharacterController Hero(int spot, int east = 0)
    {
        CharacterController c = Create("Hero", CharacterTeam.Player, east);
        Skill(c, "Spot", spot);
        return c;
    }

    private static CharacterController Foe(int hide, int east = 5)
    {
        CharacterController c = Create("Foe", CharacterTeam.Enemy, east);
        Skill(c, "Hide", hide);
        return c;
    }

    private static CharacterController Waiter(CreatureSenses senses, int east = 5)
    {
        CharacterController c = Foe(0, east);
        c.Stats.Senses = senses;
        return c;
    }

    private static CreatureSenses Cube() => new CreatureSenses { OwnSpotDc = 15 };
    private static CreatureSenses Gargoyle() => new CreatureSenses { OwnSpotDc = 20, OwnSpotDcOnlyWhenStill = true };
    private static CreatureSenses Cloaker() => new CreatureSenses { WaitsByHide = true };

    private static void Skill(CharacterController c, string skill, int bonus)
        => c.Stats.Bonuses.Set("test_" + skill, BonusTarget.Skill, BonusType.Circumstance, bonus, "Test fixture", skill);

    private static List<CharacterController> All(params CharacterController[] all) => new List<CharacterController>(all);

    /// <summary>The battle start as GameManager.StartCombat runs it, by the rule.</summary>
    private static EncounterAwarenessResult Start(params CharacterController[] all)
    {
        EncounterAwarenessResult awareness = EncounterAwareness.Decide(all);
        HidingRules.StartOfBattle(awareness, all, null);
        SightRecorder.StartOfBattle(all);
        return awareness;
    }

    private static bool Hidden(CharacterController viewer, CharacterController subject)
        => !SightRules.Sees(viewer, subject) && SightRules.WhyUnseen(viewer, subject, out _) == SightCause.Hidden;

    // ── Hide in cover or concealment ─────────────────────────────────────────────────────────────────────────────

    private static void TestHiddenAtTheStart()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(60);
        Start(hero, foe);
        Assert(Hidden(hero, foe), "In dim light a foe that wins its Hide check is not seen when the fight begins (PHB p.76)");
        SightLook look = SightRules.Look(hero, foe);
        Assert(look.Concealment == 50 && look.Cause == SightCause.Hidden, "and has total concealment", look.Concealment + " " + look.Cause);
        Assert(!LastKnownPositionTracker.Ensure(hero).HasLastKnownPosition(foe), "Nobody remembers a square of it");
        Assert(!SightRules.IsClearField(All(hero, foe)), "The field is not clear");
        Assert(UnseenAttacker.Capture(foe, hero).DeniesTargetDex(isRanged: false), "It attacks unseen");
    }

    private static void TestSeenAtTheStart()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(60), foe = Foe(-60);
        Start(hero, foe);
        Assert(SightRules.Sees(hero, foe) && foe.Hiding == null, "A foe that loses the check is seen");
        Clean();
        CharacterController lit = Hero(-60), open = Foe(60);
        Start(lit, open);
        Assert(SightRules.Sees(lit, open) && open.Hiding == null && lit.Hiding == null, "In a lit open field nobody hides (PHB p.76)");
    }

    private static void TestWhoMayHide()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), dwarf = Hero(-60, 1), foe = Foe(60);
        dwarf.Stats.Race = RaceDatabase.GetRace("Dwarf");
        Start(hero, dwarf, foe);
        Assert(Hidden(hero, foe) && SightRules.Sees(dwarf, foe), "Dim light does not hide it from darkvision within its range (PHB p.165)");
        CharacterController ally = Create("Ally", CharacterTeam.Enemy, 6);
        Assert(SightRules.Sees(ally, foe), "It does not hide from its own side");
        LightField.Clear();
        Clean();
        CharacterController a = Hero(-60), b = Foe(60);
        CharacterController between = Create("Between", CharacterTeam.Enemy, 3);
        Start(a, between, b);
        Assert(SightRules.Sees(a, b), "Soft cover is not enough to hide in (PHB p.151)");
        TestHelpers.InZone<FogCloudAreaEffect>(Here.x + 4, Here.x + 6, Here.y - 1, Here.y + 1, () =>
        {
            Assert(SightRules.OffersHidingPlace(a, b, null), "Fog offers a hiding place");
        });
    }

    private static void TestHidingPlaceLost()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(60);
        Start(hero, foe);
        LightField.Ambient = LightLevel.Bright;
        Assert(SightRules.Sees(hero, foe), "Without cover and concealment it is seen at once (PHB p.76)");
        SightRecorder.EverybodyLooks(All(hero, foe));
        LightField.Ambient = LightLevel.Shadowy;
        Assert(SightRules.Sees(hero, foe) && foe.Hiding == null, "and stays seen when the light fades again: it was observed");
    }

    private static void TestMoveAndAttack()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(60);
        Start(hero, foe);
        HidingRules.AfterMove(foe, MovePace.Full, All(hero, foe));
        Assert(Hidden(hero, foe) && foe.Hiding.HideRoll <= 15, "A fast move costs 5 on the new Hide check (PHB p.76)", "roll " + foe.Hiding?.HideRoll);
        HidingRules.AfterAttack(foe, All(hero, foe));
        Assert(Hidden(hero, foe) && foe.Hiding.HideRoll <= 0, "An attack costs 20 (PHB p.76)", "roll " + foe.Hiding?.HideRoll);
        Skill(hero, "Spot", 60);
        Assert(Hidden(hero, foe), "Its result stands until it moves or attacks, or the observer looks again");
        HidingRules.AfterMove(foe, MovePace.Half, All(hero, foe));
        Assert(SightRules.Sees(hero, foe) && foe.Hiding == null, "A new Spot roll meets the new Hide check");
        Clean();

        // Movement that no check has answered is answered at the end of the turn.
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController watcher = Hero(-60), pushed = Foe(60);
        Start(watcher, pushed);
        Skill(watcher, "Spot", 60);
        HidingRules.AtTurnEnd(pushed, All(watcher, pushed), null);
        Assert(Hidden(watcher, pushed), "A turn without a move changes nothing");
        NoticeRules.Moved(pushed, MovePace.Half);
        HidingRules.AtTurnEnd(pushed, All(watcher, pushed), null);
        Assert(SightRules.Sees(watcher, pushed), "One with a move is looked for at its end");
    }

    // ── Creatures that wait ──────────────────────────────────────────────────────────────────────────────────────

    private static void TestCubeIsLookedForAgain()
    {
        CharacterController hero = Hero(-60), friend = Hero(60, 1), cube = Waiter(Cube());
        EncounterAwarenessResult r = Start(hero, friend, cube);
        Assert(Hidden(hero, cube) && SightRules.Sees(friend, cube), "Who meets DC 15 sees the cube in a lit room, who does not does not (MM p.202)");
        Assert(r.EntryOf(friend).Reason == AwarenessReason.Spotted && r.EntryOf(hero).Reason == AwarenessReason.Warned, "The one that spots it warns the other (DR34)",
            r.EntryOf(friend).Reason + " " + r.EntryOf(hero).Reason);
        HidingRules.AfterMove(cube, MovePace.Half, All(hero, friend, cube));
        Assert(Hidden(hero, cube), "It may stay unnoticed when it moves");
        CharacterController late = Hero(-60, 2);
        Assert(Hidden(late, cube), "One that arrives later has not noticed it either");
        Skill(hero, "Spot", 60);
        HidingRules.AfterMove(cube, MovePace.Half, All(hero, friend, cube));
        Assert(SightRules.Sees(hero, cube), "Its next move gives a new check");
        NoticeRules.OnStruck(late, cube, ranged: false, null);
        Assert(SightRules.Sees(late, cube), "Whoever it touches has noticed it");
    }

    private static void TestStillUntilItMoves()
    {
        foreach (CreatureSenses kind in new[] { Gargoyle(), Cloaker() })
        {
            CharacterController hero = Hero(-60), waiter = Waiter(kind);
            Start(hero, waiter);
            Assert(Hidden(hero, waiter), kind + ": unnoticed while it holds still");
            NoticeRules.Moved(waiter, MovePace.Half);
            Assert(SightRules.Sees(hero, waiter) && waiter.Hiding == null, kind + ": one step gives it away (MM p.36, p.113)");
            Clean();
            hero = Hero(-60);
            waiter = Waiter(kind);
            Start(hero, waiter);
            NoticeRules.FoughtOrSpoke(waiter);
            Assert(Hidden(hero, waiter), kind + ": a sound alone does not");
            NoticeRules.Attacked(waiter);
            Assert(SightRules.Sees(hero, waiter), kind + ": an attack does");
            Clean();
        }
    }

    private static void TestScriptedAwareness()
    {
        CharacterController hero = Hero(-60), other = Hero(-60, 1), cube = Waiter(Cube());
        LightField.Ambient = LightLevel.Shadowy;
        HidingRules.StartOfBattle(EncounterAwareness.FromList(All(hero, other, cube), All(hero)), All(hero, other, cube), null);
        Assert(SightRules.Sees(hero, cube) && Hidden(other, cube), "A scripted list: the aware have noticed the cube, the others not");
        Assert(hero.Hiding == null && other.Hiding == null, "and nobody rolls to hide");
    }

    private static void TestSecondLook()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(20);
        Start(hero, foe);
        Assert(Hidden(hero, foe), "control: hidden");
        Assert(!NoticeRules.TryAgain(hero, NoticeRules.SpotVariant, All(hero, foe), null) && Hidden(hero, foe), "A second look can fail");
        Skill(hero, "Spot", 60);
        Assert(NoticeRules.TryAgain(hero, NoticeRules.SpotVariant, All(hero, foe), null) && SightRules.Sees(hero, foe), "or find it, though it holds still (PHB p.83)");
        Assert(LastKnownPositionTracker.Ensure(hero).StandsWhereBelieved(foe), "and then its square is known");
    }

    /// <summary>Its square is told, but Spot gives the sight of it that is still missing.</summary>
    private static void TestSecondLookAtKnownSquare()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(20);
        Start(hero, foe);
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(hero);
        knows.Pinpoint(foe);
        Assert(knows.IsPinpointedThisRound(foe) && Hidden(hero, foe), "control: its square is known, and it is not seen");
        Assert(!NoticeRules.TryAgain(hero, NoticeRules.ListenVariant, All(hero, foe), null), "Ears tell nothing more of a known square");
        Skill(hero, "Spot", 60);
        Assert(NoticeRules.TryAgain(hero, NoticeRules.SpotVariant, All(hero, foe), null) && SightRules.Sees(hero, foe), "Eyes find the hider at a known square");
    }

    private static void NextTurn(CharacterController who, List<CharacterController> all)
    {
        LastKnownPositionTracker.Ensure(who).BeginTurn();
        PerceptionRules.ProcessTurnStart(who, all);
    }

    /// <summary>Who had no chance to spot it at the start gets its free check when it has one (PHB p.83).</summary>
    private static void TestFirstCheckLater()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(20), asleep = Create("Asleep", CharacterTeam.Player, 1);
        asleep.ApplyConditionDirect(CombatConditionType.Asleep, -1, "HidingRulesTests");
        Start(hero, asleep, foe);
        CharacterController late = Create("Late", CharacterTeam.Player, 2);
        List<CharacterController> all = All(hero, asleep, late, foe);
        Skill(hero, "Spot", 60);
        NextTurn(hero, all);
        Assert(Hidden(hero, foe), "One that failed gets no second free check");
        Assert(Hidden(late, foe), "One that comes later does not see it at once");
        Skill(late, "Spot", -60);
        NextTurn(late, all);
        Assert(Hidden(late, foe), "It can fail its free check");
        Skill(late, "Spot", 60);
        NextTurn(late, all);
        Assert(Hidden(late, foe), "and has only the one");
        asleep.RemoveConditionDirect(CombatConditionType.Asleep);
        Skill(asleep, "Spot", 60);
        Assert(Hidden(asleep, foe), "Nor does one that wakes");
        NextTurn(asleep, all);
        Assert(SightRules.Sees(asleep, foe) && Hidden(late, foe), "which finds it by its own check");
        foe.ForgetCreature(asleep);
        Assert(Hidden(asleep, foe) && HidingRules.OwesCheck(asleep, foe), "A new creature in its slot starts anew (CRE-046)");
        Clean();

        LightField.Ambient = LightLevel.Shadowy;
        CharacterController dwarf = Hero(-60), blind = Hero(-60, 1), hider = Foe(60);
        dwarf.Stats.Race = RaceDatabase.GetRace("Dwarf");
        Start(dwarf, blind, hider);
        dwarf.Stats.Race = RaceDatabase.GetRace("Human");
        Assert(SightRules.Sees(dwarf, hider), "Who saw it in plain view at the start goes on seeing it");
        Clean();

        CharacterController hurt = Hero(60), cube = Waiter(Cube());
        hurt.ApplyConditionDirect(CombatConditionType.Blinded, -1, "HidingRulesTests");
        Start(hurt, cube);
        hurt.RemoveConditionDirect(CombatConditionType.Blinded);
        Assert(Hidden(hurt, cube), "control: a cured creature has not noticed the cube");
        NextTurn(hurt, All(hurt, cube));
        Assert(SightRules.Sees(hurt, cube), "and may spot it at DC 15 when its turn begins");
    }

    private static void TestUnconsciousHidesNoMore()
    {
        LightField.Ambient = LightLevel.Shadowy;
        CharacterController hero = Hero(-60), foe = Foe(60);
        Start(hero, foe);
        foe.ApplyConditionDirect(CombatConditionType.Unconscious, -1, "HidingRulesTests");
        Assert(SightRules.Sees(hero, foe), "One that is struck down hides no more");
        HidingRules.AfterMove(foe, MovePace.Half, All(hero, foe));
        Assert(foe.Hiding == null, "and makes no new Hide check at the end of its move");
    }

    private static void TestOtherSensesFindIt()
    {
        CharacterController ooze = Hero(-60), cube = Waiter(Cube());
        ooze.Stats.Senses = new CreatureSenses { BlindsightFeet = 60 };
        EncounterAwarenessResult r = Start(ooze, cube);
        Assert(r.EntryOf(ooze).Reason == AwarenessReason.Blindsight && !r.EntryOf(ooze).SpotTotal.HasValue && SightRules.Sees(ooze, cube),
            "Blindsight shows a creature that waits, without a check (DR35)", r.EntryOf(ooze).Reason.ToString());
        Clean();
        CharacterController nose = Hero(-60), still = Waiter(Gargoyle());
        nose.Stats.Senses = new CreatureSenses { ScentFeet = 30 };
        r = Start(nose, still);
        Assert(r.EntryOf(nose).Reason == AwarenessReason.Smelled && SightRules.Sees(nose, still), "So does scent", r.EntryOf(nose).Reason.ToString());
        Clean();
        CharacterController blind = Hero(60), waits = Waiter(Gargoyle());
        blind.ApplyConditionDirect(CombatConditionType.Blinded, -1, "HidingRulesTests");
        r = Start(blind, waits);
        Assert(!r.EntryOf(blind).SpotTotal.HasValue && !waits.Hiding.Who.Contains(blind), "A blinded creature rolls no Spot and has not noticed it");
    }

    private static void TestForgotten()
    {
        CharacterController hero = Hero(60), cube = Waiter(Cube());
        Start(hero, cube);
        Assert(SightRules.Sees(hero, cube), "control: noticed");
        cube.ForgetCreature(hero);
        Assert(Hidden(hero, cube), "A new creature in a reused slot has not noticed what the old one had (CRE-046)");
        cube.ResetForNewCreature("test");
        Assert(cube.Hiding == null, "nor does a new creature hide because the old one did");
    }

    /// <summary>PHB p.64: on a tie the higher modifier wins, for either side.</summary>
    private static void TestTie()
    {
        CharacterController hero = Hero(8), foe = Foe(20);
        Assert(!HidingRules.SpotBeatsHide(hero, 25, foe, 25), "A tie goes to the hider with the higher modifier");
        Skill(hero, "Spot", 40);
        Assert(HidingRules.SpotBeatsHide(hero, 25, foe, 25), "and to the spotter with the higher one");
        CharacterController ranger = Create("Ranger", CharacterTeam.Player, 0, "Ranger");
        Skill(ranger, "Spot", foe.Stats.GetHideSkillBonusAgainstObserver(ranger) - ranger.Stats.GetSkillBonus("Spot") - 1);
        Assert(!HidingRules.SpotBeatsHide(ranger, 25, foe, 25), "control: one point lower loses the tie");
        ranger.Stats.RangerFavoredEnemies = new FavoredEnemyData();
        ranger.Stats.RangerFavoredEnemies.Enemies.Add(new FavoredEnemyEntry("Humanoid", 2));
        Assert(HidingRules.SpotBeatsHide(ranger, 25, foe, 25), "A ranger's bonus against its favored enemy is part of its modifier (PHB p.47)",
            "bonus " + RangerRules.FavoredEnemySkillBonus(ranger.Stats, foe.Stats, "Spot"));
        Assert(HidingRules.SpotAdjustment(hero, foe) == -2, "25 ft. cost 2 on Spot (PHB p.83)", "got " + HidingRules.SpotAdjustment(hero, foe));
    }

    // ── Skill bonuses by setting ─────────────────────────────────────────────────────────────────────────────────

    private static void TestSettings()
    {
        CharacterController c = Hero(0);
        int plain = c.Stats.GetSkillBonus("Hide");
        c.Stats.ConditionalSkillBonuses = new List<ConditionalSkillBonus>
        {
            new ConditionalSkillBonus("Hide", 10, BonusType.Racial, SkillBonusConditions.MountainsOrUnderground, 140),
            new ConditionalSkillBonus("Hide", 4, BonusType.Untyped, SkillBonusConditions.ShadowyIllumination, 222),
            new ConditionalSkillBonus("Hide", -4, BonusType.Untyped, SkillBonusConditions.BrightLight, 222),
            new ConditionalSkillBonus("Hide", 8, BonusType.Racial, SkillBonusConditions.Foliage, 245),
            new ConditionalSkillBonus("Move Silently", 8, BonusType.Untyped, SkillBonusConditions.InFlight, 205)
        };
        c.Stats.Bonuses.Add(NpcSkillRules.RacialBonusOwner, BonusTarget.Skill, BonusType.Racial, 4, "MM racial Hide", detail: "Hide");
        Assert(c.Stats.GetSkillBonus("Hide") == plain + 4, "The printed total leaves the setting out");
        Assert(SkillSettingRules.Modifier(c, "Hide") == 6, "Underground and in bright light: +10 -4 (MM p.140, p.222)", "got " + SkillSettingRules.Modifier(c, "Hide"));
        LightField.Ambient = LightLevel.Shadowy;
        Assert(SkillSettingRules.Modifier(c, "Hide") == 14 && SkillSettingRules.Bonus(c, "Hide") == plain + 18, "In dim light +10 +4, over the racial +4",
            "got " + SkillSettingRules.Modifier(c, "Hide"));
        LightField.Ambient = LightLevel.Dark;
        Assert(SkillSettingRules.Modifier(c, "Hide") == 10, "In the dark neither light's");
        Assert(SkillSettingRules.Modifier(c, "Move Silently") == 0 && SkillSettingRules.Modifier(c, "Spot") == 0, "On the ground no bonus for flying, and none for another skill");
        foreach (string never in new[] { SkillBonusConditions.TallGrassOrUndergrowth, SkillBonusConditions.NaturalSetting, SkillBonusConditions.Foliage, SkillBonusConditions.InWater,
            SkillBonusConditions.InLair, SkillBonusConditions.UsingOwnWebs, SkillBonusConditions.ChameleonPower, SkillBonusConditions.WolfForm, SkillBonusConditions.CanineForm,
            SkillBonusConditions.StoneBackground })
            Assert(!SkillSettingRules.Holds(never, c), never + " is not modelled");
        c.Stats.ApplyMindlessTrait(true);
        Assert(SkillSettingRules.Roll(c, "Hide", null) >= plain + 15, "A mindless creature may hide");
    }
}
}
