using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The call at the end of a turn (CallRules), batch 17 step 7b (PHB p.37, p.144, MM p.108, p.313, p.316; readings R23, DR12 and
/// DR34): what is told, what is no news, who can call and who can hear, telepathy and the hive mind, and which creatures of the
/// bestiary do not speak. The turn end itself is in the scenarios rules/fs-call-*.
/// Play mode only: CharacterController.Init needs Awake (TST-009).
/// </summary>
public static class CallRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-300, -300);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== CALL RULES TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        try
        {
            TestTold();
            TestBelievedNotTrue();
            TestFreshness();
            TestNoNews();
            TestWhoCalls();
            TestWhoHears();
            TestFriendsOfTheFoe();
            TestIncorporealIsHeard();
            TestTelepathy();
            TestHiveMind();
            TestForgotten();
            TestBestiary();
        }
        finally
        {
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
        Debug.Log($"====== Call Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController Create(string name, CharacterTeam team, int east, int intelligence = 10)
    {
        Vector2Int square = Here + new Vector2Int(east, 0);
        CharacterController c = TestHelpers.CreateCharacter("CR_" + name, "Fighter", level: 5, intelligence: intelligence, gridPosition: square);
        c.SetTeam(team);
        c.GridPosition = square;
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    /// <summary>A caller that has just pinpointed an invisible foe 25 ft. off, and an ally that knows nothing of it.</summary>
    private sealed class Scene
    {
        public readonly CharacterController Caller = Create("Caller", CharacterTeam.Player, 0);
        public readonly CharacterController Ally;
        public readonly CharacterController Foe = Create("Foe", CharacterTeam.Enemy, 5);
        public readonly List<CharacterController> All = new List<CharacterController>();

        public Scene(int allyEast = 2, int allyIntelligence = 10)
        {
            Ally = Create("Ally", CharacterTeam.Player, allyEast, allyIntelligence);
            Foe.ApplyInvisibilityEffect(10, Foe, isMoving: false);
            All.AddRange(new[] { Caller, Ally, Foe });
            Knows(Caller).Pinpoint(Foe);
        }

        public LastKnownPositionTracker AllyKnows => Knows(Ally);
        public bool Told => AllyKnows.HasLastKnownPosition(Foe);
        /// <summary>Whether the caller has made a sound.</summary>
        public bool Aloud => Knows(Caller).Activity.FoughtAt > 0;

        public Scene Call()
        {
            CallRules.AtTurnEnd(Caller, All, GameManager.Instance);
            return this;
        }
    }

    private static LastKnownPositionTracker Knows(CharacterController c) => LastKnownPositionTracker.Ensure(c);

    private static void Tag(CharacterController c, string tag) => c.Stats.CreatureTags.Add(tag);

    // ── What is told ─────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestTold()
    {
        var s = new Scene();
        CharacterController other = Create("Other", CharacterTeam.Enemy, 7);
        s.All.Add(other);
        s.Foe.SetElevation(10, "CallRulesTests");
        s.AllyKnows.NotePresence(s.Foe, null);
        Knows(s.Caller).Pinpoint(s.Foe);
        s.Call();
        Assert(s.AllyKnows.StandsWhereBelieved(s.Foe), "The ally knows the square and the height");
        Assert(s.AllyKnows.IsPinpointedThisRound(s.Foe), "pinpointed until its next turn begins (DR8)");
        Assert(!s.AllyKnows.TryGetPresence(s.Foe, out _), "and no longer only that something is there");
        Assert(!s.AllyKnows.HasHeardOrSpotted(s.Foe), "It has not heard the foe itself (its fear stays at rest)");
        Assert(!Knows(other).HasLastKnownPosition(s.Caller) && Knows(other).IsEmpty, "The other side is told nothing");
        Assert(s.Aloud, "The call is heard like any speech (DMG p.295)");
        s.AllyKnows.BeginTurn();
        Assert(!s.AllyKnows.IsPinpointedThisRound(s.Foe) && s.AllyKnows.StandsWhereBelieved(s.Foe), "In its own turn the ally remembers the square");
        s.Foe.SetElevation(0, "CallRulesTests");
    }

    private static void TestBelievedNotTrue()
    {
        var s = new Scene();
        s.Foe.GridPosition = Here + new Vector2Int(9, 0);
        s.Call();
        Assert(s.AllyKnows.GetLastKnownPosition(s.Foe) == Here + new Vector2Int(5, 0), "The caller tells the square it believes in, not where the foe has gone");
        Assert(!s.AllyKnows.StandsWhereBelieved(s.Foe), "so the ally is wrong too");
    }

    private static void TestFreshness()
    {
        var s = new Scene();
        s.AllyKnows.BeginTurn();
        s.Call();
        Assert(s.Told && !s.AllyKnows.IsPinpointedThisRound(s.Foe), "A square learned before the ally's last turn is only remembered");
        Assert(s.AllyKnows.LearnedAt(s.Foe) == Knows(s.Caller).LearnedAt(s.Foe), "It is as old as the caller's knowledge");
    }

    private static void TestNoNews()
    {
        var s = new Scene();
        s.Call();
        Knows(s.Caller).Activity.Clear();
        Assert(!s.Call().Aloud, "What the ally knows is not called again");
        Knows(s.Caller).Pinpoint(s.Foe);
        Assert(!s.Call().Aloud, "nor the same square noticed anew");
        s.Foe.GridPosition = Here + new Vector2Int(6, 0);
        Knows(s.Caller).Pinpoint(s.Foe);
        Assert(s.Call().Aloud && s.AllyKnows.StandsWhereBelieved(s.Foe), "another square is");

        s = new Scene();
        s.Foe.GridPosition = Here + new Vector2Int(6, 0);
        s.AllyKnows.Pinpoint(s.Foe);
        Assert(!s.Call().Aloud && s.AllyKnows.StandsWhereBelieved(s.Foe), "An old square replaces no newer one");
        CallRules.AtTurnEnd(s.Ally, s.All, GameManager.Instance);
        Assert(Knows(s.Caller).StandsWhereBelieved(s.Foe), "The ally tells the newer one");

        s = new Scene();
        s.Call();
        s.AllyKnows.ForgetSquare(s.Foe);
        Assert(!s.Call().Told, "An ally that found the square empty is not sent back");
        s = new Scene();
        s.Call();
        s.AllyKnows.LoseTrackOf(s.Foe);
        Assert(!s.Call().Told, "nor one that gave the foe up");
        Knows(s.Caller).Pinpoint(s.Foe);
        Assert(s.Call().Told, "until the caller learns the square anew");

        // Another square than the one found wrong is news, though the caller learned it before that.
        foreach (bool gaveUp in new[] { false, true })
        {
            s = new Scene();
            Vector2Int left = Here + new Vector2Int(4, 0);
            s.Foe.GridPosition = left;
            s.AllyKnows.Pinpoint(s.Foe);
            s.Foe.GridPosition = Here + new Vector2Int(5, 0);
            Knows(s.Caller).Pinpoint(s.Foe);
            if (gaveUp) s.AllyKnows.LoseTrackOf(s.Foe); else s.AllyKnows.ForgetSquare(s.Foe);
            Assert(s.Call().Told && s.AllyKnows.StandsWhereBelieved(s.Foe), "An ally that " + (gaveUp ? "gave up" : "found empty") + " the old square is told the new one");
        }
        s = new Scene();
        s.AllyKnows.Pinpoint(s.Foe);
        s.AllyKnows.ForgetSquare(s.Foe);
        s.Foe.GridPosition = Here + new Vector2Int(6, 0);
        Assert(!s.Call().Told, "but none older than the last one it knew");

        // A direction noticed later than the told square was learned.
        s = new Scene();
        s.AllyKnows.NotePresence(s.Foe, Vector2Int.up);
        Assert(s.Call().Told && s.AllyKnows.TryGetPresence(s.Foe, out NoticedPresence later) && later.Direction == Vector2Int.up, "A told square takes no newer direction away");

        s = new Scene();
        Knows(s.Caller).ForgetSquare(s.Foe);
        Knows(s.Caller).NotePresence(s.Foe, Vector2Int.right);
        Assert(!s.Call().Aloud && s.AllyKnows.IsEmpty, "A direction is no square, and is not called");
        s = new Scene();
        s.Foe.Stats.CurrentHP = -50;
        s.Foe.SyncHPStateFromCurrentHP();
        Assert(s.Foe.Stats.IsDead && !s.Call().Aloud, "Nobody calls out a dead foe");
    }

    // ── Who calls, who hears ─────────────────────────────────────────────────────────────────────────────────────

    private static void Silent(string why, Action<Scene> change)
    {
        var s = new Scene();
        change(s);
        s.Call();
        Assert(!s.Told && !s.Aloud, why);
    }

    private static void TestWhoCalls()
    {
        Silent("Silenced, a creature calls nothing (PHB p.279)", s => s.Caller.Stats.SilenceActive = true);
        foreach (CombatConditionType type in new[] { CombatConditionType.Paralyzed, CombatConditionType.Unconscious, CombatConditionType.Asleep,
            CombatConditionType.Nauseated, CombatConditionType.Panicked, CombatConditionType.Stunned, CombatConditionType.Dazed, CombatConditionType.Fascinated, CombatConditionType.Cowering, CombatConditionType.Confused })
            Silent(type + ", it calls nothing", s => s.Caller.ApplyCondition(type, 10, "CallRulesTests"));
        Silent("A nauseated telepath tells nothing either (DMG p.301)", s => { Tag(s.Caller, "Telepathy100"); s.Caller.ApplyCondition(CombatConditionType.Nauseated, 10, "CallRulesTests"); });
        Silent("A creature that does not speak calls nothing", s => Tag(s.Caller, CharacterStats.NoSpeechTag));
        Silent("nor does a druid in an animal's form (PHB p.37)", s => s.Caller.Stats.ActiveWildShape = new WildShapeState());

        var animal = Create("Animal", CharacterTeam.Player, 0, intelligence: 2);
        Scene scene = new Scene();
        scene.All.Add(animal);
        Knows(animal).Pinpoint(scene.Foe);
        CallRules.AtTurnEnd(animal, scene.All, GameManager.Instance);
        Assert(!scene.Told, "nor one of Intelligence 2 (MM p.6)");
        CallRules.AtTurnEnd(null, scene.All, GameManager.Instance);
        Assert(!scene.Told, "No turn, no call");

        foreach (CombatConditionType type in new[] { CombatConditionType.Shaken, CombatConditionType.Frightened, CombatConditionType.Sickened, CombatConditionType.Blinded, CombatConditionType.Deafened })
        {
            var s = new Scene();
            s.Caller.ApplyCondition(type, 10, "CallRulesTests");
            Assert(s.Call().Told, type + ", it still calls");
        }
    }

    private static void TestWhoHears()
    {
        Silent("A deafened ally is not reached", s => s.Ally.ApplyCondition(CombatConditionType.Deafened, 10, "CallRulesTests"));
        Silent("nor a silenced one", s => s.Ally.Stats.SilenceActive = true);
        Silent("nor an unconscious one", s => s.Ally.ApplyCondition(CombatConditionType.Unconscious, 10, "CallRulesTests"));
        Silent("nor one asleep", s => s.Ally.ApplyCondition(CombatConditionType.Asleep, 10, "CallRulesTests"));
        var animal = new Scene(allyIntelligence: 2);
        Assert(!animal.Call().Told, "nor one that knows no language (PHB p.174)");
        var mute = new Scene();
        Tag(mute.Ally, CharacterStats.NoSpeechTag);
        Assert(mute.Call().Told, "One that does not speak understands");
        var held = new Scene();
        held.Ally.ApplyCondition(CombatConditionType.Paralyzed, 10, "CallRulesTests");
        Assert(held.Call().Told, "So does a paralyzed one");

        var two = new Scene();
        CharacterController deaf = Create("Deaf", CharacterTeam.Player, 1);
        deaf.ApplyCondition(CombatConditionType.Deafened, 10, "CallRulesTests");
        two.All.Insert(0, deaf);
        two.Call();
        Assert(two.Told && !Knows(deaf).HasLastKnownPosition(two.Foe), "One call reaches the ally that hears and not the deaf one");
    }

    /// <summary>A charmed or controlled creature gives its charmer or master away to nobody (PHB p.209), but it does other foes.</summary>
    private static void TestFriendsOfTheFoe()
    {
        foreach (bool charm in new[] { true, false })
        {
            var s = new Scene();
            CharacterController other = Create("Other", CharacterTeam.Enemy, 7);
            s.All.Add(other);
            Knows(s.Caller).Pinpoint(other);
            if (charm)
                GameManager.Instance.ApplyCondition(s.Caller, CombatConditionType.Charmed, 10, s.Foe,
                    new CharmedConditionData { Caster = s.Foe, CasterName = s.Foe.Stats.CharacterName, RemainingRounds = 10, SourceSpellId = SpellNames.CHARM_PERSON });
            else
            {
                var link = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = 10, CasterLevel = 9, SourceSpellId = SpellNames.DOMINATE_PERSON, SourceName = "Dominate Person" };
                link.SetCaster(s.Foe);
                link.SetControlledUndead(s.Caller);
                s.Caller.ApplyCommandUndeadEffect(link);
            }
            string who = charm ? "A charmed creature" : "A controlled creature";
            Assert(CharmRules.RefusesToHarm(s.Caller, s.Foe), "control: " + who + " harms no friend");
            s.Call();
            Assert(!s.Told, who + " does not give away its " + (charm ? "charmer" : "master"));
            Assert(s.AllyKnows.StandsWhereBelieved(other), "but another foe it does");
        }
    }

    /// <summary>An incorporeal creature is heard when it wishes to be, and one that calls out does (MM p.311).</summary>
    private static void TestIncorporealIsHeard()
    {
        foreach (bool calls in new[] { false, true })
        {
            var s = new Scene();
            s.Caller.ConfigureIncorporeal(true);
            s.Caller.ApplyInvisibilityEffect(10, s.Caller, isMoving: false);
            s.Foe.Stats.Bonuses.Set("test_Listen", BonusTarget.Skill, BonusType.Circumstance, 60, "Test fixture", "Listen");
            Knows(s.Foe).BeginTurn();
            if (calls)
                s.Call();
            else
                NoticeRules.FoughtOrSpoke(s.Caller);
            Knows(s.Foe).BeginTurn();
            PerceptionRules.ProcessTurnStart(s.Foe, new List<CharacterController> { s.Foe, s.Caller });
            Assert(Knows(s.Foe).IsPinpointedThisRound(s.Caller) == calls, calls ? "Its foe hears it call" : "control: an incorporeal creature that fights is not heard");
        }
    }

    private static void TestTelepathy()
    {
        var s = new Scene();
        Tag(s.Caller, "Telepathy100");
        s.Caller.Stats.SilenceActive = true;
        s.Ally.ApplyCondition(CombatConditionType.Deafened, 10, "CallRulesTests");
        s.Call();
        Assert(s.Told && !s.Aloud, "Telepathy reaches a deafened ally out of a Silence, and nobody hears it (MM p.316)");

        s = new Scene(allyEast: 21);
        Tag(s.Caller, "Telepathy100");
        s.Call();
        Assert(s.Told && s.Aloud, "Beyond its range the creature speaks");
        s = new Scene(allyEast: 21);
        Tag(s.Caller, "Telepathy100");
        Tag(s.Caller, CharacterStats.NoSpeechTag);
        Assert(!s.Call().Told, "and one that cannot speak reaches nobody there");
        s = new Scene(allyIntelligence: 2);
        Tag(s.Caller, "Telepathy100");
        Assert(!s.Call().Told, "Telepathy needs a creature that knows a language");
    }

    private static void TestHiveMind()
    {
        var s = new Scene(allyEast: 40);
        Tag(s.Caller, CharacterStats.HiveMindTag);
        Tag(s.Caller, CharacterStats.NoSpeechTag);
        s.Ally.ApplyCondition(CombatConditionType.Deafened, 10, "CallRulesTests");
        Assert(!s.Call().Told, "control: a formian that cannot speak tells no stranger");
        Tag(s.Ally, CharacterStats.HiveMindTag);
        s.Call();
        Assert(s.Told && !s.Aloud, "The hive mind tells every formian of the side, without a sound (MM p.108)");

        s = new Scene();
        Tag(s.Ally, CharacterStats.SwarmHiveMindTag);
        s.Ally.Stats.CurrentHP = s.Ally.Stats.GetHitDice() - 1;
        s.Ally.SyncHPStateFromCurrentHP();
        Assert(!s.Call().Told, "A hellwasp swarm of fewer hit points than Hit Dice is mindless and understands nothing (MM p.238)");
        s.Ally.Stats.CurrentHP = s.Ally.Stats.GetHitDice();
        s.Ally.SyncHPStateFromCurrentHP();
        Assert(s.Call().Told, "with more it understands");
    }

    // ── Bookkeeping and data ─────────────────────────────────────────────────────────────────────────────────────

    private static void TestForgotten()
    {
        var s = new Scene();
        s.Call();
        s.AllyKnows.ForgetTarget(s.Foe);
        Assert(s.AllyKnows.LearnedAt(s.Foe) == 0 && s.AllyKnows.IsEmpty, "A new creature in the foe's slot is a new foe (CRE-046)");
        s.Call();
        s.AllyKnows.ClearAllPositions();
        Assert(s.AllyKnows.IsEmpty, "A cleared tracker is empty");
    }

    /// <summary>
    /// The creatures that do not speak: the MM entry says so, or it names no language and the Intelligence gives no bonus (MM p.7).
    /// And the telepaths.
    /// </summary>
    private static void TestBestiary()
    {
        foreach (string id in new[] { "celestial_lion", "fiendish_dire_rat", "grick", "hellwasp_swarm", "krenshar", "mohrg", "thoqqua", "allip", "chaos_beast", "destrachan", "dretch", "ethereal_filcher", "ethereal_marauder", "formian_taskmaster", "formian_worker",
            "greater_shadow", "hell_hound", "howler", "phase_spider", "shadow", "shadow_mastiff", "yeth_hound" })
        {
            NPCDefinition def = NPCDatabase.Get(id);
            Assert(def != null && def.CreatureTags.Contains(CharacterStats.NoSpeechTag), id + " does not speak");
        }
        // The celestial and fiendish templates give an animal Intelligence 3, but no language.
        foreach (string template in new[] { "celestial", "fiendish" })
            foreach (KeyValuePair<string, bool> beast in new Dictionary<string, bool> { { "eagle", true }, { "wolf", true }, { "human_warrior", false } })
            {
                NPCDefinition def = NPCDatabase.Get(beast.Key).Clone();
                def.AppliedTemplateIds = new List<string> { template };
                def = CreatureTemplateRegistry.ApplyTemplatesClone(def);
                Assert(def.INT >= 3 && def.CreatureTags.Contains(CharacterStats.NoSpeechTag) == beast.Value, $"A {template} {beast.Key} " + (beast.Value ? "does not speak" : "speaks"));
            }
        Assert(!NPCDatabase.Get("eagle").CreatureTags.Contains(CharacterStats.NoSpeechTag), "control: the database entry is untouched");

        var feet = new Dictionary<string, int> { { "bearded_devil", 100 }, { "couatl", 90 }, { "dretch", 100 }, { "erinyes", 100 }, { "formian_taskmaster", 100 },
            { "hellcat", 100 }, { "mind_flayer", 100 }, { "noble_djinni", 100 }, { "succubus", 100 }, { "goblin", 0 } };
        foreach (KeyValuePair<string, int> pair in feet)
        {
            CharacterController c = Create(pair.Key, CharacterTeam.Enemy, 0);
            c.Stats.CreatureTags = new List<string>(NPCDatabase.Get(pair.Key).CreatureTags);
            int got = SpellLikeAbilityRules.TelepathyFeet(c.Stats);
            Assert(got == pair.Value && SpellLikeAbilityRules.IsTelepathic(c.Stats) == pair.Value > 0, pair.Key + ": telepathy " + pair.Value + " ft. (CRE-452)", "got " + got);
        }
    }
}
}
