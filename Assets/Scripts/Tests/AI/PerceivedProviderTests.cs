using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Scenarios;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Fair information (batch 17 step 15b, docs/designs/fair_sight_batch17.md "What Where answers" and "What each side knows, fact by
/// fact"; R16, DR23, DC8-DC10): PerceivedKnowledgeProvider's roster, squares and facts, what of a condition shows
/// (ConditionVisibility), the setting that chooses the provider, "no view, no term", and the harness' check for an action at an
/// unknown creature. The guesses are in EstimateTests, and that no hidden fact shows through in FairTwinTests. Play mode only.
/// </summary>
public static class PerceivedProviderTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== PERCEIVED PROVIDER TESTS (batch 17 step 15b) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        TestWhere();
        TestHowASquareWasLearned();
        TestRosterAndAllies();
        TestDeadAndNeutral();
        TestSeenFacts();
        TestStateFacts();
        TestAnimalsDoNotWeighArmor();
        TestRememberedLook();
        TestCasterAndHealer();
        TestConditions();
        TestDyingAndStable();
        TestEveryConditionIsClassified();
        TestRelations();
        TestSightMode();
        TestAskingWritesNothing();
        TestAskingLeavesTheConditionRecords();
        TestSetting();
        TestNoViewNoTerm();
        TestUnknownTargets();
        TestTraceSources();
        TestHarnessOption();
        Debug.Log($"====== Perceived Provider Results: {_passed} passed, {_failed} failed ======");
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
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static void Expect(string what, object got, object want) => Assert(Equals(got, want), what + ": " + (want ?? "none"), "got " + (got ?? "none"));

    private static readonly FactKey[] AllFacts = (FactKey[])Enum.GetValues(typeof(FactKey));

    // ── Who and where ──

    private static void TestWhere()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        Sighting self = KnowledgeService.Where(watcher, watcher), seen = KnowledgeService.Where(watcher, foe);
        Assert(self.Kind == LocationKind.Seen && self.Square == watcher.GridPosition && self.Concealment == 0, "It knows where it stands itself", self.ToString());
        Assert(seen.Kind == LocationKind.Seen && seen.Square == foe.GridPosition && seen.Concealment == 0, "A foe in plain view: seen, its true square", seen.ToString());

        FairBoard.Vanish(foe);
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.None && !KnowledgeService.KnownTo(watcher).Contains(foe), "An invisible foe that nobody noticed is not known at all");
        Assert(AllFacts.All(k => !KnowledgeService.ViewOf(watcher, foe).Get(k).IsKnown) && !KnowledgeService.ViewOf(watcher, foe).Has(FactKey.Condition, "Invisible")
               && !KnowledgeService.ViewOf(watcher, foe).Has(FactKey.Subtype, "Human"), "And no fact about it is");

        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(watcher);
        tracker.NotePresence(foe, Vector2Int.right);
        Sighting noticed = KnowledgeService.Where(watcher, foe);
        Assert(noticed.Kind == LocationKind.Presence && !noticed.HasSquare && KnowledgeService.KnownTo(watcher).Contains(foe), "Noticed, not placed: on the roster without a square", noticed.ToString());

        tracker.Pinpoint(foe);
        Vector2Int heardAt = foe.GridPosition;
        Sighting placed = KnowledgeService.Where(watcher, foe);
        Assert(placed.Kind == LocationKind.Pinpointed && placed.Square == heardAt && placed.Concealment == 50, "Heard this round: pinpointed, with total concealment", placed.ToString());
        TestHelpers.SetGridPosition(foe, 70, 66);
        Sighting left = KnowledgeService.Where(watcher, foe);
        Assert(left.Kind == LocationKind.Pinpointed && left.Square == heardAt, "Nothing tells it that the foe has left the square (R11)", left.ToString());
        tracker.BeginTurn();
        Sighting older = KnowledgeService.Where(watcher, foe);
        Assert(older.Kind == LocationKind.Remembered && older.Square == heardAt, "From its next turn on the square is only remembered (DR8)", older.ToString());
        tracker.LoseTrackOf(foe);
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.None, "Given up: not known any more");

        CharacterController friend = board.Add("Friend", CharacterTeam.Player, 60, 62);
        FairBoard.Saw(watcher, foe);
        LastKnownPositionTracker told = LastKnownPositionTracker.Ensure(friend);
        told.LearnFrom(tracker, foe);
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.Pinpointed && KnowledgeService.Where(friend, foe).Kind == LocationKind.Pinpointed,
            "A foe that it saw since its turn began and that vanished: as fresh to the eyewitness as to the ally it told");
        tracker.BeginTurn();
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.Remembered, "And from its next turn on remembered");
        board.Creatures.Remove(friend);
        TestHelpers.DestroyCharacters(friend);

        Sighting truth = board.Provider.Where(null, foe);
        Assert(truth.Kind == LocationKind.Seen && truth.Square == foe.GridPosition && board.Provider.Roster(null).Count == 2 && board.Provider.Numbers(null, foe) is TrueNumbers
               && board.Provider.Where(watcher, null).Kind == LocationKind.None, "Without an observer the answer is the truth, for rules and tests; without a subject there is none");
    }

    private static void TestHowASquareWasLearned()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 62), foe = board.Foe();
        LastKnownPositionTracker mine = LastKnownPositionTracker.Ensure(watcher), theirs = LastKnownPositionTracker.Ensure(friend);
        Assert(mine.HowLearned(foe) == SquareSource.None && mine.LookOf(foe) == null, "No square, no source and no look");
        FairBoard.Saw(friend, foe);
        Assert(theirs.HowLearned(foe) == SquareSource.Seen && theirs.LookOf(foe) != null, "Seen: the square and the look");
        mine.LearnFrom(theirs, foe);
        Assert(mine.HowLearned(foe) == SquareSource.Told && mine.RoundLearned(foe) == theirs.RoundLearned(foe) && mine.LookOf(foe) == null, "Told: the square and the ally's round, not the look");
        mine.Pinpoint(foe);
        Assert(mine.HowLearned(foe) == SquareSource.Heard, "Heard");
        theirs.LoseTrackOf(foe);
        Assert(theirs.HowLearned(foe) == SquareSource.None && theirs.LookOf(foe) != null, "A square given up has no source; what the foe looked like is still remembered");
        theirs.ForgetTarget(foe);
        mine.ClearAllPositions();
        Assert(theirs.LookOf(foe) == null && mine.HowLearned(foe) == SquareSource.None && mine.IsEmpty, "A new creature in the slot, or a new fight, starts with nothing (CRE-046)");
    }

    private static void TestRosterAndAllies()
    {
        using var board = new FairBoard();
        CharacterController foe = board.Foe(), watcher = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 62), second = board.Add("Second", CharacterTeam.Enemy, 64, 63);
        FairBoard.Vanish(friend);
        FairBoard.Vanish(second);
        Assert(KnowledgeService.KnownTo(watcher).SequenceEqual(new[] { foe, watcher, friend }), "The roster: the foe it sees, itself and an ally it does not see, in the fight's order");
        Assert(KnowledgeService.RulesRoster(watcher).SequenceEqual(new[] { foe, watcher }), "Reach and flanking are asked about those it sees alone");
        ITargetView ally = KnowledgeService.ViewOf(watcher, friend);
        Assert(KnowledgeService.Where(watcher, friend).Kind == LocationKind.None && !ally.Get(FactKey.Distance).IsKnown, "An unseen ally has no square");
        Assert(ally.Get(FactKey.HpCurrent).Level == KnowledgeLevel.Confirmed && ally.Get(FactKey.HpCurrent).Number == friend.Stats.CurrentHP
               && KnowledgeService.Numbers(watcher, friend) is TrueNumbers && KnowledgeService.Numbers(watcher, watcher) is TrueNumbers, "Its own side's numbers are the true ones (DC10)");
        Assert(KnowledgeService.Numbers(watcher, foe) is EstimatedNumbers, "A foe's are estimates");
        CharacterController foesView = foe;
        Assert(KnowledgeService.KnownTo(foesView).SequenceEqual(new[] { foe, watcher, second }), "The foe's side is told by the same rule");
    }

    private static void TestDeadAndNeutral()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(), neutral = board.Add("Bystander", CharacterTeam.Neutral, 62, 64);
        Assert(KnowledgeService.KnownTo(watcher).Contains(neutral) && KnowledgeService.Numbers(watcher, neutral) is EstimatedNumbers, "A neutral creature in view is a stranger, not an ally");
        foe.Stats.CurrentHP = -30;
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.None && !KnowledgeService.KnownTo(watcher).Contains(foe) && !KnowledgeService.Numbers(watcher, foe).Alive,
            "The dead are out of the fight: not on the roster, and known not to live");
        FairBoard.Saw(watcher, neutral);
        FairBoard.Vanish(neutral);
        neutral.Stats.CurrentHP = -30;
        Assert(KnowledgeService.Where(watcher, neutral).Kind == LocationKind.None, "Nor is one that died out of sight answered for at its old square");
    }

    // ── Facts ──

    private static void TestSeenFacts()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        foe.SetDisplayedRace("Half-Elf");
        ITargetView view = KnowledgeService.ViewOf(watcher, foe);
        Assert(view.Get(FactKey.Species).Level == KnowledgeLevel.Apparent && view.Has(FactKey.Species, "Half-Elf") && view.Has(FactKey.CreatureType, "Humanoid"), "In view it knows the kind and the creature type (DC9)");
        Assert(view.Has(FactKey.Size, "Medium") && view.Has(FactKey.ArmorCategory, "Heavy") && view.Get(FactKey.WieldsMelee).Flag && !view.Get(FactKey.WieldsRanged).Flag
               && !view.Get(FactKey.ShieldCarried).Flag, "And its size, worn armor and what it holds");
        Assert(view.Get(FactKey.AcEstimate).Level == KnowledgeLevel.Inferred && view.Get(FactKey.HpMax).Level == KnowledgeLevel.Inferred && view.Get(FactKey.TouchAcEstimate).IsKnown,
            "Its armor class and hit points are guesses");
        Assert(!view.Get(FactKey.Mindless).IsKnown && !view.Get(FactKey.Caster).IsKnown && !view.Get(FactKey.Healer).IsKnown, "Whether it thinks, casts or heals does not show");
        foe.Stats.CreatureTags = new List<string> { "Goblinoid", "Evil", "Arcane", CharacterStats.NeverFlatFootedTag };
        foe.ResetDisplayedRaceToActual();
        view = KnowledgeService.ViewOf(watcher, foe);
        Assert(view.Has(FactKey.Subtype, "goblinoid") && !view.Has(FactKey.Subtype, "Evil") && !view.Has(FactKey.Subtype, "Arcane") && !view.Has(FactKey.Subtype, CharacterStats.NeverFlatFootedTag),
            "Of its tags the kind shows, not its alignment, its class or what it can do");
        foe.SetDisplayedRace("Half-Elf");
        Assert(!KnowledgeService.ViewOf(watcher, foe).Has(FactKey.Subtype, "goblinoid"), "Nor the kind under a disguise");
        foe.Stats.CreatureType = "Ooze";
        Assert(KnowledgeService.ViewOf(watcher, foe).Get(FactKey.Mindless).Flag, "That an ooze has no mind does");
    }

    private static void TestStateFacts()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        FactValue Fact(FactKey key) => KnowledgeService.ViewOf(watcher, foe).Get(key);
        Expect("At full hit points it looks", Fact(FactKey.WoundBand).Text, "Unhurt");
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP - 1;
        Expect("One point down it looks", Fact(FactKey.WoundBand).Text, "Hurt");
        foe.Stats.CurrentHP = 1;
        Expect("With one point left it looks no worse (PHB p.145, R16)", Fact(FactKey.WoundBand).Text, "Hurt");
        foe.Stats.CurrentHP = -3;
        Expect("Below 0", Fact(FactKey.WoundBand).Text, "Down");
        Assert(Fact(FactKey.Down).Flag == foe.IsUnconscious && Fact(FactKey.HpState).IsKnown, "And its state shows (DR23)", Fact(FactKey.HpState).ToString());
        FairBoard.Saw(watcher, foe);
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP;
        FairBoard.Vanish(foe);
        Assert(!Fact(FactKey.WoundBand).IsKnown && !Fact(FactKey.HpState).IsKnown && !Fact(FactKey.Down).IsKnown && !Fact(FactKey.Fleeing).IsKnown, "Out of sight its state is not known");
    }

    private static void TestAnimalsDoNotWeighArmor()
    {
        using var board = new FairBoard();
        CharacterController wolf = board.Add("Wolf", CharacterTeam.Player, 60, intelligence: 2), man = board.Add("Man", CharacterTeam.Player, 60, 62), foe = board.Foe();
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        ITargetView asWolf = KnowledgeService.ViewOf(wolf, foe), asMan = KnowledgeService.ViewOf(man, foe);
        Assert(!asWolf.Get(FactKey.ArmorCategory).IsKnown && !asWolf.Get(FactKey.ShieldCarried).IsKnown && asMan.Get(FactKey.ArmorCategory).IsKnown, "Armor means nothing to an animal (DC8)");
        Assert(asWolf.Get(FactKey.AcEstimate).Number < asMan.Get(FactKey.AcEstimate).Number && asWolf.Get(FactKey.Size).IsKnown, "So it takes a knight for easier prey than a man does",
            asWolf.Get(FactKey.AcEstimate).Number + " against " + asMan.Get(FactKey.AcEstimate).Number);
    }

    private static void TestRememberedLook()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FairBoard.Saw(watcher, foe);
        int before = KnowledgeService.Numbers(watcher, foe).ArmorClass;
        FairBoard.Vanish(foe);
        global::Inventory worn = foe.GetComponent<InventoryComponent>().CharacterInventory;
        worn.ArmorRobeSlot = null;
        worn.RightHandSlot = null;
        ITargetView view = KnowledgeService.ViewOf(watcher, foe);
        Assert(view.Has(FactKey.ArmorCategory, "Heavy") && view.Get(FactKey.ArmorCategory).Level == KnowledgeLevel.Inferred && view.Get(FactKey.WieldsMelee).Flag,
            "Out of sight it still wears and holds what it was last seen with");
        Expect("And its armor class is guessed as before", KnowledgeService.Numbers(watcher, foe).ArmorClass, before);
        CharacterController stranger = board.Add("Stranger", CharacterTeam.Enemy, 66);
        FairBoard.Vanish(stranger);
        LastKnownPositionTracker.Ensure(watcher).Pinpoint(stranger);
        ITargetView heard = KnowledgeService.ViewOf(watcher, stranger);
        Assert(!heard.Get(FactKey.Species).IsKnown && !heard.Get(FactKey.Size).IsKnown && !heard.Get(FactKey.WieldsMelee).IsKnown && heard.Get(FactKey.Distance).IsKnown && heard.Get(FactKey.AcEstimate).IsKnown,
            "Of a foe it only heard it knows the square, and guesses the rest");
        Expect("Such a foe has no name", KnowledgeService.Numbers(watcher, stranger).Name, "an unseen creature");
    }

    private static void TestCasterAndHealer()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Add("Foe", CharacterTeam.Enemy, 63, cls: "Cleric");
        bool Caster() => KnowledgeService.ViewOf(watcher, foe).Get(FactKey.Caster).Flag;
        bool Healer() => KnowledgeService.ViewOf(watcher, foe).Get(FactKey.Healer).Flag;
        void Saw(CastSourceKind source, bool healed) => watcher.Memory.Open(foe).NoteSpell(new SpellSeen(SpellNames.CURE_LIGHT_WOUNDS, 1, source, healed, false, 1, null));
        Assert(!Caster() && !Healer(), "A cleric that has cast nothing looks like anybody");
        Saw(CastSourceKind.Wand, healed: false);
        Saw(CastSourceKind.Scroll, healed: false);
        Saw(CastSourceKind.SpellLike, healed: false);
        Assert(!Caster() && !Healer(), "A wand, a scroll and a power of its kind make no spellcaster");
        Saw(CastSourceKind.Wand, healed: true);
        Assert(!Caster() && Healer(), "A wand that heals shows a healer");
        Saw(CastSourceKind.PreparedSlot, healed: false);
        Assert(Caster(), "A spell of its own shows a caster");
    }

    private static void TestConditions()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 62), foe = board.Foe();
        bool Knows(CharacterController who, string condition) => KnowledgeService.ViewOf(who, foe).Has(FactKey.Condition, condition);
        foe.ApplyCondition(CombatConditionType.Prone, 5, "Test");
        foe.ApplyCondition(CombatConditionType.Sickened, 5, "Test");
        Assert(Knows(watcher, "prone") && !Knows(watcher, "Sickened") && KnowledgeService.Numbers(watcher, foe).Suffers(CombatConditionType.Prone)
               && !KnowledgeService.Numbers(watcher, foe).Suffers(CombatConditionType.Sickened), "Lying on the ground shows, feeling sick does not");
        Assert(!Knows(watcher, "Stunned") && !Knows(watcher, "NoSuchThing"), "What it does not have is not known");
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            gm.ApplyCondition(foe, CombatConditionType.Shaken, 5, watcher);
            Assert(Knows(watcher, "Shaken") && !Knows(friend, "Shaken"), "Who shook it knows that it is shaken; its ally does not");
            gm.ApplyCondition(foe, CombatConditionType.Dazzled, 5, null, sourceId: SpellNames.FLARE);
            Assert(!Knows(friend, "Dazzled"), "A condition whose cause it did not see is not known");
            friend.Memory.Open(watcher).NoteSpell(new SpellSeen(SpellNames.FLARE, 0, CastSourceKind.PreparedSlot, false, false, 1, new[] { foe.EncounterEntityId }));
            Assert(Knows(friend, "Dazzled") && !Knows(watcher, "Dazzled"), "Whoever saw the spell cast at it knows what came of it");
        }
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), "Somebody", 5);
        Assert(!ConditionVisibility.KnowsSpellOn(watcher, foe, SpellNames.BLESS) && ConditionVisibility.KnowsSpellOn(foe, foe, SpellNames.BLESS), "A spell on a creature does not show; the creature itself knows");
        watcher.Memory.Open(friend).NoteSpell(new SpellSeen(SpellNames.BLESS, 1, CastSourceKind.PreparedSlot, false, false, 1, new[] { foe.EncounterEntityId }));
        Assert(ConditionVisibility.KnowsSpellOn(watcher, foe, SpellNames.BLESS) && !ConditionVisibility.KnowsSpellOn(watcher, foe, SpellNames.HASTE), "Who saw it cast knows, while it lasts");
        FairBoard.Saw(watcher, foe);
        FairBoard.Vanish(foe);
        Assert(!Knows(watcher, "Prone"), "Out of sight nothing of the kind is known");
    }

    private static void TestDyingAndStable()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(), comrade = board.Add("Comrade", CharacterTeam.Enemy, 64);
        foe.Stats.CurrentHP = -5;
        foe.Stats.CurrentHP = -4;
        bool Knows(CharacterController who, string condition) => KnowledgeService.ViewOf(who, foe).Has(FactKey.Condition, condition);
        Assert(foe.HasCondition(CombatConditionType.Stable) && Knows(watcher, "Dying") && !Knows(watcher, "Stable") && KnowledgeService.Numbers(watcher, foe).Suffers(CombatConditionType.Dying)
               && KnowledgeService.ViewOf(watcher, foe).Has(FactKey.HpState, "Dying"), "A foe that has become stable still looks to be dying, by every question");
        Assert(Knows(comrade, "Stable") && ConditionVisibility.Knows(comrade, foe, CombatConditionType.Stable) && !Knows(comrade, "Dying"), "Its own side knows");
    }

    /// <summary>A new condition needs a decision: does it show? Add it to ConditionVisibility or here.</summary>
    private static void TestEveryConditionIsClassified()
    {
        var hidden = new HashSet<string>
        {
            "None", "Charmed", "Commanded", "Suggested", "Shaken", "Sickened", "Dazzled", "Deafened", "Fatigued", "Poisoned", "EnergyDrained",
            "Tormented", "Unnerved", "UnnervedByMoan", "BestowCurseGeneralPenalty", "BestowCurseActionLoss", "Stable"
        };
        List<string> wrong = Enum.GetValues(typeof(CombatConditionType)).Cast<CombatConditionType>()
            .Where(c => ConditionVisibility.HasVisibleSign(c) == hidden.Contains(c.ToString())).Select(c => c.ToString()).ToList();
        Assert(wrong.Count == 0, "Every condition is either one that shows or one of the list that does not", string.Join(", ", wrong));
    }

    private static void TestRelations()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61), second = board.Add("Second", CharacterTeam.Enemy, 61, 61);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FactValue Fact(FactKey key) => KnowledgeService.ViewOf(watcher, foe).Get(key);
        Assert(Fact(FactKey.Distance).Number == 1 && Fact(FactKey.ThreatensObserver).Flag && Fact(FactKey.FoesNear).Number == 1 && Fact(FactKey.ThreatPerRound).Amount > 0f,
            "In view: the distance, the threat and the foes beside it");
        FairBoard.Vanish(second);
        Expect("A foe it does not see is not counted beside another", Fact(FactKey.FoesNear).Number, 0);
        foe.ApplyCondition(CombatConditionType.Paralyzed, 5, "Test");
        Expect("Held fast it threatens nothing this round", Fact(FactKey.ThreatPerRound).Amount, 0f);
        watcher.DamageMemory.Record(watcher, foe, 6);
        Expect("It knows who hurt it", Fact(FactKey.DamagedObserver).Number, 6);
        FairBoard.Saw(watcher, foe);
        FairBoard.Vanish(foe);
        TestHelpers.SetGridPosition(foe, 75, 60);
        Assert(Fact(FactKey.Distance).Number == 1 && Fact(FactKey.Distance).Level == KnowledgeLevel.Inferred, "Out of sight the distance is to the square it is believed in", Fact(FactKey.Distance).ToString());
        Assert(!Fact(FactKey.ThreatensObserver).IsKnown && !Fact(FactKey.FlankingNow).IsKnown && !Fact(FactKey.CoverFromObserver).IsKnown && !Fact(FactKey.ThreatPerRound).IsKnown && !Fact(FactKey.EngagedByAlly).IsKnown,
            "And what reads true positions is not answered (the geometry rule)");
    }

    private static void TestSightMode()
    {
        using var board = new FairBoard(trueNumbers: true);
        CharacterController watcher = board.Watcher(), foe = board.Foe();
        ITargetView view = KnowledgeService.ViewOf(watcher, foe);
        Assert(KnowledgeService.Numbers(watcher, foe) is TrueNumbers && view.Get(FactKey.HpCurrent).Number == foe.Stats.CurrentHP && view.Get(FactKey.AcEstimate).Number == foe.Stats.ArmorClass,
            "info=sight: the numbers are true");
        FairBoard.Vanish(foe);
        Assert(KnowledgeService.Where(watcher, foe).Kind == LocationKind.None && !KnowledgeService.ViewOf(watcher, foe).Get(FactKey.HpCurrent).IsKnown, "And the squares perceived: an unnoticed foe is not known");
        LastKnownPositionTracker.Ensure(watcher).Pinpoint(foe);
        Assert(KnowledgeService.ViewOf(watcher, foe).Get(FactKey.HpCurrent).IsKnown && !KnowledgeService.ViewOf(watcher, foe).Get(FactKey.ThreatensObserver).IsKnown, "Once placed its numbers are, its true position is not");
    }

    private static void TestAskingWritesNothing()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(), second = board.Add("Second", CharacterTeam.Enemy, 64, 63);
        FairBoard.Vanish(second);
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(watcher);
        tracker.ClearAllPositions();
        UnityEngine.Random.State dice = UnityEngine.Random.state;
        foreach (CharacterController subject in new[] { watcher, foe, second })
        {
            ITargetView view = KnowledgeService.ViewOf(watcher, subject);
            foreach (FactKey key in AllFacts)
            {
                view.Get(key);
                view.Has(key, "Human");
            }
            FrameCheck.Describe(KnowledgeService.Numbers(watcher, subject));
            KnowledgeService.Where(watcher, subject);
        }
        KnowledgeService.KnownTo(watcher);
        KnowledgeService.RulesRoster(watcher);
        Assert(tracker.IsEmpty && watcher.Memory.Count == 0 && foe.Memory.Count == 0 && dice.Equals(UnityEngine.Random.state), "Every question together writes no sighting and no memory, and rolls no die");
    }

    /// <summary>The rule's own test of a charm or an aura rebuilds the records and finds each source again by its name; a question must not.</summary>
    private static void TestAskingLeavesTheConditionRecords()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        using var board = new FairBoard();
        CharacterController namesake = board.Watcher(), watcher = board.Watcher(), foe = board.Foe();
        var dread = new AuraAbilityDefinition { Name = "Dread", Effect = AuraEffectType.Shaken };
        foreach (CharacterController subject in new[] { foe, namesake })
        {
            gm.ApplyCondition(subject, CombatConditionType.Shaken, 5, watcher, sourceId: dread.FullName);
            ConditionService.ActiveCondition record = gm.PeekCondition(subject, CombatConditionType.Shaken);
            bool held = KnowledgeService.Numbers(watcher, subject).HeldByAura(watcher, dread), heldByOther = KnowledgeService.Numbers(watcher, subject).HeldByAura(foe, dread);
            Assert(record != null && record.Source == watcher && held && !heldByOther && ReferenceEquals(gm.PeekCondition(subject, CombatConditionType.Shaken), record) && record.Source == watcher,
                "Asking whose aura holds " + (subject == foe ? "a foe" : "an ally") + " leaves the record as it was");
        }
    }

    // ── The setting, the choices and the checks ──

    private static void TestSetting()
    {
        IKnowledgeProvider before = KnowledgeService.Provider;
        Func<InformationMode> source = KnowledgeService.InformationSource;
        try
        {
            KnowledgeService.Provider = null;
            KnowledgeService.InformationSource = null;
            Assert(ReferenceEquals(KnowledgeService.Provider, OmniscientKnowledgeProvider.Instance), "Without a game the information is open");
            InformationMode mode = InformationMode.Fair;
            KnowledgeService.InformationSource = () => mode;
            Assert(ReferenceEquals(KnowledgeService.Provider, PerceivedKnowledgeProvider.Fair), "The setting chooses the provider: fair");
            IKnowledgeProvider found = KnowledgeService.Provider;
            var mine = new OmniscientKnowledgeProvider();
            KnowledgeService.Provider = mine;
            bool overridden = ReferenceEquals(KnowledgeService.Provider, mine);
            KnowledgeService.Provider = found;
            mode = InformationMode.Sight;
            Assert(overridden && ReferenceEquals(KnowledgeService.Provider, PerceivedKnowledgeProvider.Sight), "A test's provider goes before the setting, and putting back what was found pins nothing");
            mode = InformationMode.Open;
            Assert(ReferenceEquals(KnowledgeService.Provider, OmniscientKnowledgeProvider.Instance) && GameSettings.DefaultInformation == InformationMode.Open, "The default is open");
        }
        finally
        {
            KnowledgeService.InformationSource = source;
            KnowledgeService.Provider = before;
        }
    }

    private static void TestNoViewNoTerm()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
        DND35.AI.ManeuverScoreInputs seen = DND35.AI.AiManeuverChooser.Gather(watcher, foe, SpecialAttackType.Trip);
        Assert(TargetNumbers.KnownArmorClass(watcher, foe) == KnowledgeService.Numbers(watcher, foe).ArmorClass && seen.AttackValue > 0f && seen.OwnWeaponValue > 0f, "A foe in view has an armor class to go by");
        FairBoard.Vanish(foe);
        DND35.AI.ManeuverScoreInputs unknown = DND35.AI.AiManeuverChooser.Gather(watcher, foe, SpecialAttackType.Trip);
        Assert(TargetNumbers.KnownArmorClass(watcher, foe) == null && unknown.AttackValue == 0f && unknown.ProneHitGain == 0f && unknown.OwnWeaponValue == 0f,
            "One it does not know has none, and the attack on it is worth nothing: no view, no term");
        Assert(TargetNumbers.KnownArmorClass(null, foe) == foe.Stats.ArmorClass, "Without an observer it is the true one");
    }

    private static void TestUnknownTargets()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 62), foe = board.Foe();
        FairBoard.Vanish(friend);
        UnknownTargets.Clear();
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, foe));
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, friend));
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI));
        Expect("An action at a foe in view, at an unseen ally or at nobody is no fault", UnknownTargets.Total, 0);
        FairBoard.Vanish(foe);
        ActionContext scripted = ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, foe);
        scripted.Probe = true;
        UnknownTargets.Check(scripted);
        Expect("Nor is a scripted one", UnknownTargets.Total, 0);
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, foe));
        Assert(UnknownTargets.Total == 1 && UnknownTargets.Lines[0].StartsWith("Watcher aimed ") && UnknownTargets.Lines[0].Contains("at Foe, which it does not know of"), "An action at a foe it never noticed is reported",
            string.Join("; ", UnknownTargets.Lines));
        LastKnownPositionTracker.Ensure(watcher).Pinpoint(foe);
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, foe));
        Expect("Once it has a square for the foe it may aim there", UnknownTargets.Total, 1);
        KnowledgeService.Provider = OmniscientKnowledgeProvider.Instance;
        LastKnownPositionTracker.Ensure(watcher).ClearAllPositions();
        UnknownTargets.Check(ActionContext.For(ActionIds.Attack, watcher, ActorSource.AI, foe));
        Expect("Under open information nothing is", UnknownTargets.Total, 1);
        UnknownTargets.Clear();
    }

    private static void TestTraceSources()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 62), foe = board.Foe();
        try
        {
            AiDecisionTrace.OverrideEnabled(true);
            AiDecisionTrace.BeginTurn(watcher, "Watcher", 1, "Role", "");
            AiDecisionTrace.Record(watcher, "Target", "Foe", "Foe", 0f, null);
            AiDecisionTrace.Record(watcher, "Action", "Attack", "Attack", 0f, null);
            FairBoard.Attack(foe, 14, hit: false);
            FairBoard.Saw(friend, foe);
            FairBoard.Vanish(foe);
            LastKnownPositionTracker.Ensure(watcher).LearnFrom(LastKnownPositionTracker.Ensure(friend), foe);
            AiDecisionTrace.Record(watcher, "Step", "None", "None", 0f, null);
            LastKnownPositionTracker.Ensure(watcher).Pinpoint(foe);
            LastKnownPositionTracker.Ensure(watcher).BeginTurn();
            AiDecisionTrace.Record(watcher, "Step", "None", "None", 0f, null);
            AiDecisionTrace.TurnRecord turn = AiDecisionTrace.EndTurn(watcher);
            string lines = string.Join(" | ", turn.KnownFrom);
            Assert(turn.KnownFrom.Count == 3 && turn.KnownFrom[0] == "Foe: square seen; numbers estimated" && turn.KnownFrom[1].Contains("told (round ")
                   && turn.KnownFrom[1].EndsWith("numbers estimated, armor class within the rolls seen") && turn.KnownFrom[2].Contains("square remembered, heard (round ") && turn.Collapsed().EndsWith("{" + lines + "}"),
                "The decision trace says where each square and number came from, once for each change", lines);
            KnowledgeService.Provider = OmniscientKnowledgeProvider.Instance;
            AiDecisionTrace.BeginTurn(watcher, "Watcher", 2, "Role", "");
            AiDecisionTrace.Record(watcher, "Target", "Foe", "Foe", 0f, null);
            turn = AiDecisionTrace.EndTurn(watcher);
            Assert(turn.KnownFrom.Count == 0 && !turn.Collapsed().Contains("{"), "Under open information it says nothing of it");
        }
        finally
        {
            AiDecisionTrace.OverrideEnabled(null);
            AiDecisionTrace.Clear();
        }
    }

    private static void TestHarnessOption()
    {
        RunOptions none = RunOptions.Parse("", out string e1), fair = RunOptions.Parse("info=fair;aiSpeed=2", out string e2), pair = RunOptions.Parse("info=pair", out string e3);
        Assert(e1 == null && none.Info == InfoMode.Open && !none.ToString().Contains("info=") && e2 == null && fair.Info == InfoMode.Fair && fair.ToString().Contains("info=fair")
               && e3 == null && pair.Info == InfoMode.Pair, "The harness reads info=fair and info=pair; without the option the information is open", e1 + e2 + e3);
        RunOptions.Parse("info=maybe", out string unknown);
        RunOptions.Parse("info=pair;group=pair", out string both);
        Assert(unknown != null && both != null, "It refuses an unknown value, and two pairings at once");
        var free = new ScenarioDef();
        Assert(ScenarioRunner.InformationFor(free, InfoMode.Pair, 1) == InformationMode.Open && ScenarioRunner.InformationFor(free, InfoMode.Pair, 2) == InformationMode.Fair
               && ScenarioRunner.InformationFor(free, InfoMode.Open, 2) == InformationMode.Open && ScenarioRunner.InformationFor(free, InfoMode.Sight, 1) == InformationMode.Sight,
            "A pair runs open first and fair second");
        var pinned = new ScenarioDef { Information = InformationMode.Fair };
        Assert(ScenarioRunner.InformationFor(pinned, InfoMode.Open, 1) == InformationMode.Fair && !ScenarioRunner.CanPairInformation(pinned), "A scenario that names its information keeps it, and is not paired");
    }
}
}
