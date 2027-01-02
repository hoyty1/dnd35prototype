#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// The minute after a won fight and the way back of those it leaves lying (GameManager.Aftermath.cs, RecoveryRules, AftermathPolicy,
/// UiAftermathDecider; gameplay loop step 31; PHB p.75, p.145-146), with forced dice: tended and untended, by the hour and by the
/// day, what a loss does to the state, who is an enemy or has Diehard; the dying roll while time passes; the minute with first
/// aid, a cure and a potion; nobody on his feet; who stays behind and comes back; the player's window. Play only (a scene
/// GameManager, grid and screens). The heroes are the suite's own; session, screens and party slots are put back.
/// </summary>
public static class StableTrackTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== STABLE TRACK TESTS (gameplay loop step 31) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CombatUI == null || gm.CharacterCreationUI == null)
        {
            Assert(false, "Stable track tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            IDayDecider days = ScenarioHooks.DayDecider;
            Action<DungeonEncounterSpawner.SpawnResult, Action> placed = ScenarioHooks.HeldFightPlaced;
            ScenarioHooks.RollFilter = (sides, context, natural) => _forced.TryGetValue(context ?? "", out Func<int> roll) ? roll() : natural;
            try
            {
                TestTended(gm);
                TestUntended(gm);
                TestTheHourIsHisOwn(gm);
                TestHelpAndHarm(gm);
                TestFirstAidForTheUntended(gm);
                TestNotOnTheTrack(gm);
                TestRingOfAnUntended(gm);
                TestDyingWhileTimePasses(gm);
                TestFallOfTheLastToAct(gm);
                TestResetForNewCreature(gm);
                gm.Harness_KeepScreens(() =>
                {
                    TestMinuteWithHelp(gm);
                    TestFellOnOwnTurn(gm);
                    TestStandingFoe(gm);
                    TestNotHisOwnMaster(gm);
                    TestLastChance(gm);
                    TestNoMinuteInTheSkirmish(gm);
                    TestNobodyOnHisFeet(gm);
                    TestNobodyComesBack(gm);
                    TestScoreOfZero(gm);
                    TestRestInTheWait(gm);
                    TestWindow(gm);
                    TestWindowInTheNextMinute(gm);
                    gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party => TestStaysBehind(gm, party)));
                });
            }
            finally
            {
                _forced.Clear();
                ScenarioHooks.RollFilter = filter;
                ScenarioHooks.DayDecider = days;
                ScenarioHooks.HeldFightPlaced = placed;
                Random.state = dice;
            }
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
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

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>The dice by their context.</summary>
    private static readonly Dictionary<string, Func<int>> _forced = new Dictionary<string, Func<int>>();

    /// <summary>The next rolls of <paramref name="context"/>, the last one for all that follow. Returns how many were made.</summary>
    private static Func<int> Force(string context, params int[] rolls)
    {
        int made = 0;
        _forced[context] = () => rolls[Math.Min(made++, rolls.Length - 1)];
        return () => made;
    }

    private const string Stabilize = CharacterController.StabilizationCheckContext, Wake = RecoveryRules.WakeContext, Heal = RecoveryRules.HealAloneContext, Aid = GameManager.FirstAidCheckContext;

    /// <summary>Runs <paramref name="test"/> with the heroes as the whole party of a campaign, on their start squares, at 7:00 of day 1.</summary>
    private static void With(GameManager gm, Action<CharacterController[]> test, params string[] classes)
        => gm.Harness_KeepSession(() =>
        {
            _forced.Clear();
            CharacterController[] party = classes.Select((c, i) => AftermathSplitTests.Make(c + i, c, wis: 18)).ToArray();
            AftermathSplitTests.WithParty(gm, party, () =>
            {
                gm.BeginSession(SessionMode.Campaign);
                gm.Campaign.Stage = LoopStage.Fight;
                for (int i = 0; i < party.Length; i++)
                {
                    foreach (string id in new[] { ItemIDs.COMPONENT_SPELL_POUCH, ItemIDs.HOLY_SYMBOL_WOODEN })
                        Scenarios.CastPipelineScenarios.GiveItem(party[i], id);
                    AftermathSplitTests.Put(gm, party[i], 3, 6 + 3 * i);
                    gm.Campaign.Join(party[i].Stats.CharacterName, i, party[i]);
                }
                test(party);
            });
        });

    private static void PassHours(GameManager gm, int hours) => gm.Campaign.Clock.Advance(hours * Hour, TimeReason.Break);

    /// <summary>At <paramref name="hp"/> and stable by his own roll.</summary>
    private static void StableAlone(CharacterController c, int hp)
    {
        c.Stats.CurrentHP = hp;
        _forced[Stabilize] = () => 10;
        c.ProcessEndOfTurnHPState(rollOut: true);
        _forced.Remove(Stabilize);
    }

    private static string Of(CharacterController c) => $"{c.CurrentHPState} at {c.Stats.CurrentHP}{(c.Stats.StabilizedWithHelp ? ", helped" : "")}{(c.Stats.NaturalHealingStarted ? ", healing" : "")}";

    private static void Is(CharacterController c, string want, string testName) => Assert(Of(c) == want, testName, $"({Of(c)}, expected {want})");

    /// <summary>The stages after a fight that is won, with no foe on the field: which were asked, and what the party was like at the loot.</summary>
    private sealed class Decider : IPostFightDecider
    {
        public readonly List<string> Asked = new List<string>();
        public Action AtLoot;
        public IAftermathDecider Aftermath { get; set; } = AftermathPolicy.Instance;
        public bool IsSynchronous => false;
        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) { Asked.Add("gate"); run(true); }
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) { Asked.Add("loot"); AtLoot?.Invoke(); done(); }
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) { Asked.Add("XP"); done(); }
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) { Asked.Add("level-ups"); done(); }
        public void OnFinished(GameManager gm, PostFightContext ctx) => Asked.Add("finished");
    }

    /// <summary>Runs the stages; <paramref name="atLoot"/> looks at the party after the minute, before the rest that follows makes it fresh.</summary>
    private static Decider AfterFight(GameManager gm, Action atLoot = null, IAftermathDecider aftermath = null)
    {
        var decider = new Decider { AtLoot = atLoot };
        if (aftermath != null)
            decider.Aftermath = aftermath;
        gm.Harness_RunPostFight(new PostFightContext(), decider);
        return decider;
    }

    private static void SpendSlots(CharacterController c)
    {
        foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
            slot.IsUsed = true;
        c.Spellcasting.SyncPreparedSpellsFromSlots();
    }

    // ── The hours and the days ──────────────────────────────────────────

    private static void TestTended(GameManager gm)
        => With(gm, party =>
        {
            CharacterController hero = party[0];
            hero.Stats.CurrentHP = -4;
            Is(hero, "Dying at -4", "Control: a hero at -4 is dying");
            hero.Stabilize("a friend");
            Is(hero, "Stable at -4, helped", "Whoever is made stable has had help");
            Func<int> rolls = Force(Wake, 11);
            PassHours(gm, 3);
            Is(hero, "Stable at -4, helped", "An 11 does not wake him, and he loses nothing (PHB p.146)");
            Assert(rolls() == 3, "He rolls once for each hour", $"({rolls()} rolls)");
            Force(Wake, 10);
            PassHours(gm, 1);
            Is(hero, "Disabled at -4, helped", "With a 10 he wakes and is disabled, still at -4");
            Assert(gm.WhyCannotAct(hero) == null && !hero.IsUnconscious && !hero.HasCondition(CombatConditionType.Unconscious) && hero.HasCondition(CombatConditionType.Disabled), "Awake, he can act again", gm.WhyCannotAct(hero));
            hero.SyncHPStateFromCurrentHP();
            hero.Stats.ApplyNonlethalDamage(1);
            Is(hero, "Disabled at -4, helped", "A refresh of his state leaves him awake");
            rolls = Force(Heal, 11);
            PassHours(gm, 48);
            Assert(Of(hero) == "Disabled at -4, helped" && rolls() == 0, "The days cost him nothing either", Of(hero) + $", {rolls()} rolls");
        }, "Fighter");

    private static void TestUntended(GameManager gm)
        => With(gm, party =>
        {
            CharacterController hero = party[0];
            StableAlone(hero, -3);
            Is(hero, "Stable at -3", "Whoever becomes stable by his own roll has had no help");
            Force(Wake, 11);
            PassHours(gm, 1);
            Is(hero, "Stable at -4", "An hour without waking costs him a hit point, and he is as stable as before (PHB p.146)");
            Assert(hero.HasCondition(CombatConditionType.Stable) && !hero.HasCondition(CombatConditionType.Dying), "His conditions say so too", hero.GetConditionSummary());
            Func<int> dyingRolls = Force(Stabilize, 50);
            gm.Campaign.Clock.Advance(20, TimeReason.Break);
            Assert(Of(hero) == "Stable at -4" && dyingRolls() == 0, "He rolls no more each round", Of(hero));
            Force(Wake, 10);
            PassHours(gm, 1);
            Is(hero, "Disabled at -4", "He wakes");
            Func<int> days = Force(Heal, 11, 10);
            gm.Campaign.Clock.AdvanceTo(CampaignClock.DawnHour, TimeReason.Night);
            Is(hero, "Disabled at -5", "At dawn an 11 costs him a hit point, and he stays awake");
            PassHours(gm, 24);
            Is(hero, "Disabled at -5, healing", "At the next dawn a 10 lets him begin to heal");
            PassHours(gm, 48);
            Assert(Of(hero) == "Disabled at -5, healing" && days() == 2, "From then on he loses nothing and rolls no more", Of(hero) + $", {days()} rolls");

            StableAlone(hero, -8);
            Force(Wake, 11);
            PassHours(gm, 1);
            Is(hero, "Stable at -9", "Another one at -9");
            PassHours(gm, 1);
            Assert(hero.IsDead && hero.CurrentHPState == HPState.Dead && hero.Stats.CurrentHP == -10, "dies of the next hour", Of(hero));
            PassHours(gm, 2);
            Assert(hero.Stats.CurrentHP == -10, "after which nothing is rolled for him", Of(hero));
        }, "Fighter");

    /// <summary>The hour runs from the round in which he became stable, not by the clock, and the rounds of a fight are part of it.</summary>
    private static void TestTheHourIsHisOwn(GameManager gm)
        => With(gm, party =>
        {
            CharacterController hero = party[0];
            gm.Campaign.Clock.Advance(Hour / 2, TimeReason.Break);
            StableAlone(hero, -3);
            Func<int> rolls = Force(Wake, 11);
            gm.Campaign.Clock.Advance(Hour - 1, TimeReason.Break);
            Assert(rolls() == 0 && Of(hero) == "Stable at -3", "No roll before an hour has passed since he became stable, though the clock has struck (PHB p.146)", $"{rolls()} rolls, {Of(hero)}");
            gm.Campaign.Clock.Advance(1, TimeReason.Break);
            Assert(rolls() == 1 && Of(hero) == "Stable at -4", "With the last round of it he rolls", $"{rolls()} rolls, {Of(hero)}");
            for (int i = 0; i < 5; i++)
                gm.Harness_TickRoundBoundary();
            gm.Campaign.Clock.Advance(Hour - 6, TimeReason.Break);
            int before = rolls();
            gm.Campaign.Clock.Advance(1, TimeReason.Break);
            Assert(before == 1 && rolls() == 2, "The rounds of a fight are part of his hour", $"{before}, then {rolls()} rolls");
        }, "Fighter");

    /// <summary>Healing, a new wound, and what each makes of the two marks.</summary>
    private static void TestHelpAndHarm(GameManager gm)
        => With(gm, party =>
        {
            CharacterStats s = party[0].Stats;
            s.CurrentHP = -6;
            s.HealDamage(1, out _);
            Is(party[0], "Stable at -5, helped", "One point of healing magic makes a dying hero stable, and that is help (PHB p.145)");
            Force(Wake, 1);
            PassHours(gm, 1);
            s.HealDamage(2, out _);
            Is(party[0], "Disabled at -3, helped", "Healing that leaves an awake hero below 0 leaves him awake");
            s.TakeDamage(1);
            Is(party[0], "Dying at -4", "A new wound makes him dying again, and the help is gone");
            StableAlone(party[0], -5);
            party[0].Stats.NaturalHealingStarted = true;
            s.HealDamage(50, out _);
            Assert(party[0].CurrentHPState == HPState.Healthy && !s.StabilizedWithHelp && !s.NaturalHealingStarted, "Well again, he keeps neither mark", Of(party[0]));
            StableAlone(party[0], -5);
            s.HealDamage(1, out _);
            Is(party[0], "Stable at -4, helped", "Healing magic helps one who became stable alone too");
        }, "Fighter");

    private static void TestFirstAidForTheUntended(GameManager gm)
        => With(gm, party =>
        {
            StableAlone(party[1], -5);
            Force(Aid, 1, 20);
            OutOfFightAction first = gm.RunOutOfFight(AftermathPolicy.FirstAid(party[0], party[1]));
            Assert(first.Refusal == null && Of(party[1]) == "Stable at -5", "First aid is for a stable hero too who loses hit points by the hour (PHB p.75); a failed check changes nothing", $"{first.Refusal}, {Of(party[1])}");
            OutOfFightAction second = gm.RunOutOfFight(AftermathPolicy.FirstAid(party[0], party[1]));
            Assert(second.Refusal == null && Of(party[1]) == "Stable at -5, helped", "It may be tried again", $"{second.Refusal}, {Of(party[1])}");
            Assert(gm.RunOutOfFight(AftermathPolicy.FirstAid(party[0], party[1])).Refusal != null, "and is refused once he is tended");
            party[1].Stats.StabilizedWithHelp = false;
            party[1].WakeFromStable();
            Force(Aid, 20);
            gm.RunOutOfFight(AftermathPolicy.FirstAid(party[0], party[1]));
            Is(party[1], "Disabled at -5, helped", "Who loses them by the day is tended likewise, and stays awake");
        }, "Cleric", "Fighter");

    /// <summary>Who does not lose hit points this way, and an enemy, who does.</summary>
    private static void TestNotOnTheTrack(GameManager gm)
        => With(gm, party =>
        {
            Func<int> hours = Force(Wake, 50), days = Force(Heal, 50);
            party[0].Stats.AddFeat("Diehard");
            party[0].Stats.CurrentHP = -3;
            StableAlone(party[1], -3);
            gm.ApplyCondition(party[1], CombatConditionType.Petrified, -1);
            PassHours(gm, 48);
            Assert(Of(party[0]) == "Disabled at -3" && party[1].Stats.CurrentHP == -3 && hours() + days() == 0, "Diehard and stone lose nothing", $"{Of(party[0])}; {Of(party[1])}; {hours()}, {days()} rolls");

            CharacterController foe = AftermathSplitTests.Make("Foe", team: CharacterTeam.Enemy);
            try
            {
                StableAlone(foe, -3);
                var one = new List<CampaignMember> { new CampaignMember { Id = "foe", Controller = foe } };
                TimePassage.PassRounds(gm, one, Hour);
                string first = Of(foe);
                Force(Wake, 10);
                TimePassage.PassRounds(gm, one, Hour);
                Assert(first == "Stable at -4" && Of(foe) == "Disabled at -4", "The same rolls do the same for an enemy", first + ", " + Of(foe));
            }
            finally
            {
                TestHelpers.DestroyCharacters(foe);
            }
        }, "Fighter", "Fighter");

    /// <summary>A ring of regeneration speeds up natural healing, which an untended hero has none of yet (PHB p.146, DMG p.232).</summary>
    private static void TestRingOfAnUntended(GameManager gm)
        => With(gm, party =>
        {
            CharacterController hero = party[0];
            hero.gameObject.AddComponent<RegenerationEffect>().IsActive = true;
            StableAlone(hero, -3);
            Force(Wake, 11);
            PassHours(gm, 1);
            Is(hero, "Stable at -4", "A ring of regeneration mends nothing of a hero whom nobody has tended");
            hero.Stabilize("a friend");
            PassHours(gm, 1);
            Assert(hero.Stats.CurrentHP == -4 + hero.Stats.GetHitDice(), "Once he is tended it does", Of(hero));
        }, "Fighter");

    // ── By the round ────────────────────────────────────────────────────

    private static void TestDyingWhileTimePasses(GameManager gm)
        => With(gm, party =>
        {
            CharacterController hero = party[0], bleeder = party[1];
            Func<int> rolls = Force(Stabilize, 11, 11, 10);
            hero.Stats.CurrentHP = -2;
            gm.Campaign.Clock.Advance(100, TimeReason.Break);
            Assert(Of(hero) == "Stable at -4" && rolls() == 3, "A dying hero rolls in each round that passes, until he is stable", Of(hero) + $", {rolls()} rolls");

            Force(Stabilize, 11);
            bleeder.Stats.CurrentHP = 0;
            gm.ApplyCondition(bleeder, CombatConditionType.Bleeding, -1);
            gm.Campaign.Clock.Advance(1, TimeReason.Break);
            Is(bleeder, "Dying at -1", "Who falls in a round rolls first in the next (PHB p.145)");
            gm.Campaign.Clock.Advance(1, TimeReason.Break);
            Is(bleeder, "Dying at -3", "In that one he bleeds and loses a hit point for the roll");
            gm.Campaign.Clock.Advance(10, TimeReason.Break);
            Assert(bleeder.IsDead, "and nobody lives through a minute of it", Of(bleeder));
        }, "Fighter", "Fighter");

    /// <summary>Through the minute the turn service still names the creature that acted last in the fight; a fall then is none on its own turn.</summary>
    private static void TestFallOfTheLastToAct(GameManager gm)
        => With(gm, party =>
        {
            TurnService turns = gm.GetComponent<TurnService>();
            CharacterController before = turns.CurrentCharacter;
            turns.Harness_SetCurrentCharacter(party[0]);
            try
            {
                Force(Stabilize, 11);
                party[0].Stats.CurrentHP = 0;
                gm.ApplyCondition(party[0], CombatConditionType.Bleeding, -1);
                gm.Campaign.Clock.Advance(1, TimeReason.Break);
                Assert(gm.CurrentCharacter == party[0] && Of(party[0]) == "Dying at -1", "Control: the one who acted last bleeds and falls", Of(party[0]));
                gm.Campaign.Clock.Advance(1, TimeReason.Break);
                Is(party[0], "Dying at -3", "He too rolls first in the next round, and not a round later (PHB p.145)");
            }
            finally
            {
                turns.Harness_SetCurrentCharacter(before);
            }
        }, "Fighter");

    private static void TestResetForNewCreature(GameManager gm)
        => With(gm, party =>
        {
            CharacterStats s = party[0].Stats;
            s.StabilizedWithHelp = s.NaturalHealingStarted = true;
            party[0].ResetForNewCreature();
            Assert(!s.StabilizedWithHelp && !s.NaturalHealingStarted, "A slot that gets a new creature keeps neither mark (CRE-046)");
        }, "Fighter");

    // ── The minute ──────────────────────────────────────────────────────

    private static void TestMinuteWithHelp(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1], rogue = party[2];
            fighter.Stats.CurrentHP = -5;
            StableAlone(rogue, -4);
            Func<int> dying = Force(Stabilize, 50);
            Force(Aid, 2, 20);
            int slots = cleric.Spellcasting.SpellSlots.Count(s => !s.IsUsed);
            string squares = cleric.GridPosition + " " + fighter.GridPosition;
            cleric.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.CastSpell, Spell = cleric.Spellcasting.SpellSlots.First(s => s.HasSpell && !s.IsUsed).PreparedSpell, CompletionTurnReached = true };
            var wind = new WindEffect { EffectName = "Test Wind", RoundsRemaining = 10 };
            WindEffectManager.Instance.RegisterWindEffect(wind);
            bool windGone = false;
            string atLoot = null;
            Decider decider = AfterFight(gm, () =>
            {
                atLoot = $"{Of(fighter)}; {Of(rogue)}; {cleric.Spellcasting.SpellSlots.Count(s => !s.IsUsed) - slots} slots; {cleric.GridPosition} {fighter.GridPosition}";
                WindEffectManager.Instance.OnRoundStart();
                windGone = wind.RoundsRemaining == 10;
            });
            Assert(windGone, "The party has left what lies on the field before anybody loots", $"({wind.RoundsRemaining} rounds)");
            Assert(atLoot == $"Stable at -6, helped; Stable at -4, helped; 0 slots; {squares}", "A cleric on his feet saves the dying fighter in the second round, then tends the rogue, by first aid alone; a casting he had begun in the fight costs no slot", atLoot);
            Assert(dying() == 1 && gm.Campaign.Clock.Now == Minute, "It takes a minute", $"({dying()} dying rolls, clock {gm.Campaign.Clock.Now})");
            Assert(decider.Asked.First() == "gate" && decider.Asked[1] == "loot" && decider.Asked.Last() == "finished", "The loot comes after it", string.Join(", ", decider.Asked));
        }, "Cleric", "Fighter", "Rogue");

    private sealed class Watcher : IAftermathDecider
    {
        public Action<AftermathRound> Look;
        public bool IsSynchronous => true;
        public void Begin() { }
        public void PlayRound(GameManager gm, AftermathRound round, Action done) { Look(round); done(); }
    }

    /// <summary>Who fell on his own turn, the last of the fight, has had that turn: he rolls in the first round of the minute (PHB p.145).</summary>
    private static void TestFellOnOwnTurn(GameManager gm)
        => With(gm, party =>
        {
            using (TurnDurations.Anchor(party[1]))
                party[1].Stats.CurrentHP = -5;
            bool fell = party[1].FellDyingOnOwnTurn;
            Force(Stabilize, 50, 50, 5);
            var hitPoints = new List<string>();
            AfterFight(gm, aftermath: new Watcher { Look = round => hitPoints.Add(round.Number + ": " + party[1].Stats.CurrentHP) });
            Assert(fell && string.Join(", ", hitPoints.Take(3)) == "1: -5, 2: -6, 3: -7", "Who fell on his own turn in the fight rolls from the first round of the minute on", $"fell {fell}; {string.Join(", ", hitPoints)}");
        }, "Cleric", "Fighter");

    /// <summary>A foe on its feet beside the patient, as one that the party has charmed: a won fight can leave it there.</summary>
    private static void TestStandingFoe(GameManager gm)
        => With(gm, party =>
        {
            CharacterController foe = AftermathSplitTests.Make("Foe", team: CharacterTeam.Enemy);
            foe.Stats.AddFeat("Improved Unarmed Strike"); // so that its bare hands threaten
            var scene = new List<CharacterController>(gm.NPCs);
            gm.NPCs.Clear();
            gm.NPCs.Add(foe);
            try
            {
                party[1].Stats.CurrentHP = -5;
                AftermathSplitTests.Put(gm, foe, party[1].GridPosition.x - 1, party[1].GridPosition.y); // beside the square where a helper kneels first
                Assert(ThreatSystem.GetActionAoOProvokers(party[1], new List<CharacterController> { party[0], party[1], foe }).Contains(foe), "Control: it threatens who kneels there");
                Force(Aid, 20);
                Force(Stabilize, 50);
                string state = "";
                AfterFight(gm, () => state = Of(party[1]));
                Assert(state == "Stable at -5, helped", "An overcome foe that still stands does not keep the helpers away", state);
            }
            finally
            {
                gm.NPCs.Clear();
                gm.NPCs.AddRange(scene);
                TestHelpers.DestroyCharacters(foe);
            }
        }, "Cleric", "Fighter");

    /// <summary>A helper who is confused or flees in panic does not choose what he does, so he helps nobody until it is over (DMG p.300-301).</summary>
    private static void TestNotHisOwnMaster(GameManager gm)
    {
        foreach (CombatConditionType state in new[] { CombatConditionType.Confused, CombatConditionType.Panicked })
            With(gm, party =>
            {
                party[1].Stats.CurrentHP = -5;
                gm.ApplyCondition(party[0], state, 3);
                Force(Aid, 20);
                Force(Stabilize, 50);
                string refusal = gm.RunOutOfFight(AftermathPolicy.FirstAid(party[0], party[1])).Refusal;
                string after = "";
                AfterFight(gm, () => after = Of(party[1]));
                Assert(refusal != null && after == "Stable at -8, helped", $"{state} for three rounds, a cleric gives first aid in the fourth", $"{refusal}, {after}");
            }, "Cleric", "Fighter");
    }

    /// <summary>Whom one more round would kill gets a cure, or a potion begun a round earlier.</summary>
    private static void TestLastChance(GameManager gm)
    {
        With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            foreach (SpellSlot slot in cleric.Spellcasting.SpellSlots.Where(s => s.Level == 1 && !s.IsDomainSlot))
                slot.PreparedSpell = AftermathSplitTests.Spell(SpellNames.CURE_LIGHT_WOUNDS);
            cleric.Spellcasting.SyncPreparedSpellsFromSlots();
            fighter.Stats.CurrentHP = -7;
            Force(Stabilize, 50);
            Force(Aid, 1);
            int used = 0;
            bool lives = false;
            AfterFight(gm, () => { used = cleric.Spellcasting.SpellSlots.Count(s => s.IsUsed); lives = !fighter.IsDead && fighter.Stats.CurrentHP > -9; });
            Assert(lives && used == 1, "When first aid fails, a cure is cast at -9, and one is enough", $"({lives}, {used} slots)");
        }, "Cleric", "Fighter");
        With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            foreach (SpellSlot slot in cleric.Spellcasting.SpellSlots.Where(s => s.Level == 1 && !s.IsDomainSlot))
                slot.PreparedSpell = AftermathSplitTests.Spell(SpellNames.CURE_LIGHT_WOUNDS);
            cleric.Spellcasting.SyncPreparedSpellsFromSlots();
            gm.ApplyCondition(cleric, CombatConditionType.Deafened, -1);
            fighter.Stats.CurrentHP = -9;
            Func<int> lost = Force(CastComponentRules.DeafenedFailureDiceContext, 1);
            Force(Stabilize, 50);
            Force(Aid, 20);
            string state = "";
            AfterFight(gm, () => state = Of(fighter));
            Assert(lost() == 1 && state == "Stable at -9, helped", "When a deafened cleric loses the cure, a friend gives first aid in the same round", $"({lost()} rolls, {state})");
        }, "Cleric", "Fighter", "Rogue");
        With(gm, party =>
        {
            CharacterController rogue = party[0], fighter = party[1];
            Scenarios.CastPipelineScenarios.GiveItem(rogue, ItemIDs.POTION_HEALING);
            fighter.Stats.CurrentHP = -7;
            Force(Stabilize, 50);
            Force(Aid, 1);
            bool lives = false, held = true;
            int left = -1;
            AfterFight(gm, () =>
            {
                lives = !fighter.IsDead && fighter.Stats.CurrentHP > -9;
                left = rogue.InventoryComp.CharacterInventory.GeneralSlots.Count(i => i != null && i.Id == ItemIDs.POTION_HEALING);
                held = rogue.InventoryComp.CharacterInventory.GeneralSlots.Any(i => i != null && rogue.IsHoldingRetrievedItem(i));
            });
            Assert(lives && left == 0 && !held, "Without a spell a potion is taken out at -8 and given at -9 (DMG p.229)", $"({lives}, {left} left, in hand {held})");
        }, "Rogue", "Fighter");
        With(gm, party =>
        {
            CharacterController rogue = party[0];
            Scenarios.CastPipelineScenarios.GiveItem(rogue, ItemIDs.POTION_HEALING);
            party[1].Stats.CurrentHP = -7;
            Force(Stabilize, 50, 5);
            Force(Aid, 1);
            bool held = true;
            int left = -1;
            AfterFight(gm, () =>
            {
                left = rogue.InventoryComp.CharacterInventory.GeneralSlots.Count(i => i != null && i.Id == ItemIDs.POTION_HEALING);
                held = rogue.InventoryComp.CharacterInventory.GeneralSlots.Any(i => i != null && rogue.IsHoldingRetrievedItem(i));
            });
            Assert(left == 1 && !held, "One taken out at -8 and not needed, for he became stable, is stowed again", $"({Of(party[1])}, {left} left, in hand {held})");
        }, "Rogue", "Fighter");
        With(gm, party =>
        {
            party[1].Stats.CurrentHP = -7;
            Force(Stabilize, 50);
            Force(Aid, 1);
            bool dead = false;
            Decider decider = AfterFight(gm, () => dead = party[1].IsDead);
            Assert(dead && decider.Asked.Contains("loot"), "With neither he dies, and the others go on", string.Join(", ", decider.Asked));
        }, "Rogue", "Fighter");
        With(gm, party =>
        {
            party[0].Stats.CurrentHP = 0;
            party[1].Stats.CurrentHP = -7;
            Func<int> aid = Force(Aid, 20);
            Force(Stabilize, 50);
            string state = "";
            AfterFight(gm, () => state = Of(party[0]));
            Assert(aid() == 0 && state == "Disabled at 0", "Nobody is made to help who would be dying of the strain (PHB p.145)", $"({aid()} checks, {state})");
        }, "Fighter", "Fighter");
    }

    private static void TestNoMinuteInTheSkirmish(GameManager gm)
        => With(gm, party =>
        {
            gm.Campaign.Mode = SessionMode.Skirmish;
            party[1].Stats.CurrentHP = -5;
            Func<int> rolls = Force(Stabilize, 50);
            string state = "";
            AfterFight(gm, () => state = Of(party[1]));
            Assert(state == "Dying at -5" && rolls() == 0 && gm.Campaign.Clock.Now == 0, "The skirmish has no minute after the fight: its full rest follows at once", $"({state}, clock {gm.Campaign.Clock.Now})");
        }, "Cleric", "Fighter");

    // ── Nobody on his feet ──────────────────────────────────────────────

    private static void TestNobodyOnHisFeet(GameManager gm)
        => With(gm, party =>
        {
            StableAlone(party[0], -3);
            party[1].Stats.CurrentHP = -2;
            party[1].Stabilize("a friend");
            Force(Wake, 50, 50, 50, 50, 5, 50); // two rolls an hour: the first hero wakes in the third
            string state = "";
            long when = 0;
            Decider decider = AfterFight(gm, () => { state = $"{Of(party[0])}; {Of(party[1])}"; when = gm.Campaign.Clock.Now; });
            Assert(state == "Disabled at -5; Stable at -2, helped", "With everybody down the hours pass until the first one wakes", state);
            Assert(when == 3 * Hour, "They go on as soon as he does", $"(clock {when})");
            Assert(decider.Asked.Contains("loot") && !gm.WaitingForDefeatChoice, "and then the campaign goes on", string.Join(", ", decider.Asked));
        }, "Fighter", "Rogue");

    private static void TestNobodyComesBack(GameManager gm)
    {
        With(gm, party =>
        {
            StableAlone(party[0], -3);
            StableAlone(party[1], -6);
            Force(Wake, 50);
            Decider decider = AfterFight(gm);
            Assert(party.All(c => c.IsDead) && gm.Campaign.Clock.Now == 7 * Hour, "Without help and without luck the last one dies in the seventh hour", $"({Of(party[0])}; {Of(party[1])}; clock {gm.Campaign.Clock.Now})");
            Assert(string.Join(", ", decider.Asked) == "gate" && gm.WaitingForDefeatChoice && gm.Campaign.Stage == LoopStage.Over && !gm.WaitingForLootCollection, "That is a defeat: nobody loots, and the campaign is over", $"{string.Join(", ", decider.Asked)}; {gm.Campaign.Stage}");
        }, "Fighter", "Rogue");
        With(gm, party =>
        {
            party[0].Stats.CurrentHP = -10;
            gm.ApplyCondition(party[1], CombatConditionType.Petrified, -1);
            Decider decider = AfterFight(gm);
            Assert(gm.WaitingForDefeatChoice && !decider.Asked.Contains("loot") && gm.Campaign.Clock.Now == Minute, "Nor does anybody wait for a hero of stone whom nobody can turn back", $"(clock {gm.Campaign.Clock.Now})");
        }, "Fighter", "Rogue");
        With(gm, party =>
        {
            gm.ApplyCondition(party[0], CombatConditionType.Paralyzed, 15);
            string state = "";
            long when = 0;
            Decider decider = AfterFight(gm, () => { state = gm.WhyCannotAct(party[0]) ?? "can act"; when = gm.Campaign.Clock.Now; });
            Assert(state == "can act" && when == 2 * Minute && decider.Asked.Contains("loot"), "A paralysis with rounds left is waited out, and no longer than it lasts", $"{state}, clock {when}");
        }, "Fighter");
    }

    /// <summary>A hero who lies unconscious until he heals rests (gameplay loop step 35): a night at the first dawn, a whole day and night in bed at the second, with the care of the day before.</summary>
    private static void TestRestInTheWait(GameManager gm)
    {
        void Wait(int hp, int careDay, string want, int hours, string testName)
            => With(gm, party =>
            {
                CharacterController hero = party[1];
                party[0].Stats.CurrentHP = -10;
                StableAlone(hero, hp);
                hero.Stats.StabilizedWithHelp = true;
                hero.LongTermCareDay = careDay;
                gm.ApplyCondition(hero, CombatConditionType.Exhausted, -1);
                Force(Wake, 50);
                string state = "";
                long when = 0;
                AfterFight(gm, () => { state = Of(hero) + (hero.Stats.IsExhaustedState || hero.Stats.IsFatiguedState ? ", tired" : ""); when = gm.Campaign.Clock.Now; });
                Assert(state == want && when == hours * Hour, testName, $"({state}, clock {when / (float)Hour} hours; expected {want}, {hours})");
            }, "Fighter", "Rogue");
        Wait(-4, 0, "Healthy at 1", 23, "Unconscious at -4 after first aid a 5th-level hero has 5 hit points back at the first dawn, and is rested");
        Wait(-9, 0, "Healthy at 6", 47, "From -9 he has 5 at the first dawn and 10 at the second");
        Wait(-9, 1, "Healthy at 1", 23, "With the care of that day 10 at the first");
    }

    /// <summary>A score that ability damage took to 0 comes back with time (PHB p.146), one that is drained does not (DMG p.289).</summary>
    private static void TestScoreOfZero(GameManager gm)
    {
        With(gm, party =>
        {
            CharacterController hero = party[1];
            party[0].Stats.CurrentHP = -10;
            int strength = hero.Stats.GetEffectiveAbilityScore(AbilityType.STR);
            hero.ApplyAbilityDamage(AbilityType.STR, strength + 1, "Test");
            hero.ApplyAbilityDamage(AbilityType.DEX, 2, "Test");
            bool helpless = gm.WhyCannotAct(hero) != null;
            string state = "";
            long when = 0;
            Decider decider = AfterFight(gm, () => { state = $"Strength {hero.Stats.GetEffectiveAbilityScore(AbilityType.STR)}, Dexterity damage {hero.Stats.GetAbilityDamage(AbilityType.DEX)}, {gm.WhyCannotAct(hero) ?? "can act"}"; when = gm.Campaign.Clock.Now; });
            Assert(helpless && state == "Strength 2, Dexterity damage 0, can act" && when == 47 * Hour,
                "Alone with Strength 0 from damage a hero has 1 point back after a night and 2 after the next whole day, and can act again at the second dawn", $"{state}, clock {when}");
            Assert(decider.Asked.Contains("loot") && !gm.WaitingForDefeatChoice, "and the campaign goes on", string.Join(", ", decider.Asked));
        }, "Fighter", "Rogue");
        With(gm, party =>
        {
            CharacterController hero = party[1];
            party[0].Stats.CurrentHP = -10;
            hero.ApplyAbilityDrain(AbilityType.STR, hero.Stats.GetEffectiveAbilityScore(AbilityType.STR), "Test");
            Decider decider = AfterFight(gm);
            Assert(gm.WaitingForDefeatChoice && !decider.Asked.Contains("loot") && gm.Campaign.Clock.Now == Minute, "Nobody waits for one whose Strength is drained to 0", $"(clock {gm.Campaign.Clock.Now})");
        }, "Fighter", "Rogue");
    }

    // ── Who stays behind ────────────────────────────────────────────────

    private sealed class DayRecorder : IDayDecider
    {
        public CampContext Context;
        public Action GoOn;
        private void Ask(CampContext c, Action goOn) { Context = c; GoOn = goOn; }
        public void Morning(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
        public void Break(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
        public void DayOff(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
    }

    /// <summary>Ends the fight that is placed as a won one, without the full rest, and goes on to the break.</summary>
    internal sealed class DayModeDecider : IPostFightDecider
    {
        public IAftermathDecider Aftermath => AftermathPolicy.Instance;
        public bool IsSynchronous => true;
        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) { ctx.FullRest = false; run(true); }
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) => done();
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) => done();
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => done();
        public void OnFinished(GameManager gm, PostFightContext ctx) => gm.GoOnAfterFight();
    }

    private static void TestStaysBehind(GameManager gm, CharacterController[] slots)
    {
        _forced.Clear();
        var days = new DayRecorder();
        ScenarioHooks.DayDecider = days;
        ScenarioHooks.HeldFightPlaced = (who, begin) => { };
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Campaign);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Fighter", "Rogue", "Cleric", "Wizard" }.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "StableTrackTests");
        CharacterController rogue = slots[1];
        CampaignClock clock = gm.Campaign.Clock;

        void WinFight()
        {
            foreach (CharacterController foe in gm.NPCs.Where(n => n != null && n.gameObject.activeSelf))
                foe.Stats.CurrentHP = -10;
            gm.Harness_RunPostFight(new PostFightContext { Fighters = gm.GetPartyForXP() }, new DayModeDecider());
        }

        days.GoOn();
        Assert(gm.GetPartyForXP().Count == 4, "Control: all four are in the first fight");
        rogue.Stats.CurrentHP = -3;
        rogue.Stabilize("a friend");
        Force(Wake, 50);
        long end = clock.Now;
        WinFight();
        Assert(clock.Now == end + Minute && days.Context.Kind == CampKind.Break && days.Context.TimeLeft == CampaignLoop.BreakRounds && gm.Campaign.NextDay.NextFightAt == end + Minute + CampaignLoop.BreakRounds,
            "The two hours begin when the minute after the fight is over (R15)", $"({clock.Now - end} rounds, {days.Context.TimeLeft} left)");
        Is(rogue, "Stable at -3, helped", "The rogue lies there still");
        Func<int> rolls = Force(Wake, 50);
        gm.WaitInCamp(days.Context, CampaignLoop.BreakRounds);
        Assert(rolls() == 2, "In a break that is used in full he rolls twice", $"({rolls()})");

        int xp = rogue.Stats.ExperiencePoints, others = slots[0].Stats.ExperiencePoints;
        Vector2Int square = rogue.GridPosition;
        days.GoOn();
        List<CharacterController> fighters = gm.GetPartyForXP();
        Assert(!rogue.gameObject.activeSelf && !gm.Grid.GetCell(square).ContainsOccupant(rogue) && fighters.Count == 3 && !fighters.Contains(rogue), "In the next fight he has no square and no share (R27)", string.Join(", ", fighters.Select(c => c.Stats.CharacterName)));
        Assert(gm.Campaign.Living().Count() == 4 && gm.Campaign.MemberOf(rogue) != null, "He is a member as before");
        WinFight();
        Assert(rogue.gameObject.activeSelf && gm.Grid.GetCell(rogue.GridPosition).ContainsOccupant(rogue) && rogue.Stats.ExperiencePoints == xp && slots[0].Stats.ExperiencePoints > others,
            "After it he is with the party again, and only the others have XP for it", $"({rogue.Stats.ExperiencePoints - xp}, {slots[0].Stats.ExperiencePoints - others})");
        Force(Wake, 1);
        gm.WaitInCamp(days.Context, Hour);
        Is(rogue, "Disabled at -3, helped", "He wakes in the break");
        days.GoOn();
        Assert(rogue.gameObject.activeSelf && gm.GetPartyForXP().Count == 4, "and fights again");
        WinFight();

        // The last fight of the day was the third. On the next day's first one everybody lies there when the morning is over.
        days.GoOn();
        long eight = clock.Now + Hour;
        foreach (CharacterController hero in slots)
        {
            hero.Stats.CurrentHP = hero.Stats.TotalMaxHP;
            hero.Stats.CurrentHP = -1;
            hero.Stabilize("a friend");
        }
        Force(Wake, 50, 50, 50, 50, 5, 50); // four rolls an hour, the first with the morning's own hour
        days.GoOn();
        Assert(gm.Campaign.Stage == LoopStage.Fight && clock.Now == eight + Hour && string.Join(", ", gm.GetPartyForXP().Select(c => c.Stats.CharacterName)) == slots[0].Stats.CharacterName,
            "When nobody can act the fight waits, by the hour, for the first one who can", $"({clock.Now - eight} rounds after eight; {string.Join(", ", gm.GetPartyForXP().Select(c => c.Stats.CharacterName))})");
    }

    // ── The player's window ─────────────────────────────────────────────

    private static AftermathUI Window() => Object.FindObjectsByType<AftermathUI>(FindObjectsInactive.Include).FirstOrDefault();

    private static Button Find(string start) => Window().GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == start || (b.GetComponentInChildren<Text>()?.text ?? "").Contains(start));

    private static bool Shown() => Window() != null && Window().IsOpen;

    private static void TestWindow(GameManager gm)
    {
        With(gm, party =>
        {
            party[1].Stats.CurrentHP = -5;
            Force(Stabilize, 50);
            Force(Aid, 1, 20);
            string state = "";
            Decider decider = AfterFight(gm, () => state = Of(party[1]), UiAftermathDecider.Instance);
            Assert(Shown() && gm.WaitingForLootCollection && !decider.Asked.Contains("loot") && gm.Campaign.Clock.Now == 0, "With a dying hero the player's window opens, and the map takes no input", string.Join(", ", decider.Asked));
            if (!Shown())
                return;
            Find("first aid for").onClick.Invoke();
            Assert(Shown() && gm.Campaign.Clock.Now == 1 && party[1].Stats.CurrentHP == -6, "The cleric's failed first aid ends the first round, for nobody else can act", $"(clock {gm.Campaign.Clock.Now}, {Of(party[1])})");
            Find("AftermathNext").onClick.Invoke();
            Assert(Shown() && gm.Campaign.Clock.Now == 2 && party[1].Stats.CurrentHP == -7, "\"Next round\" lets one pass", $"(clock {gm.Campaign.Clock.Now}, {Of(party[1])})");
            Find("AftermathLeave").onClick.Invoke();
            Assert(!Shown() && state == "Stable at -7, helped" && gm.Campaign.Clock.Now == Minute, "\"Help until everyone is stable\" plays the rest of the minute", $"({state}, clock {gm.Campaign.Clock.Now})");
        }, "Cleric", "Fighter");
        With(gm, party =>
        {
            StableAlone(party[1], -5);
            Force(Aid, 20);
            string state = "";
            AfterFight(gm, () => state = Of(party[1]), UiAftermathDecider.Instance);
            Assert(!Shown() && state == "Stable at -5, helped", "With nobody dying no window opens, and a stable friend is tended by himself", state);
        }, "Cleric", "Fighter");
    }

    /// <summary>"Help until everyone is stable" holds for its own minute, also when in the next one nobody can be asked before the second round.</summary>
    private static void TestWindowInTheNextMinute(GameManager gm)
        => With(gm, party =>
        {
            party[1].Stats.CurrentHP = -5;
            Force(Stabilize, 50);
            Force(Aid, 20);
            AfterFight(gm, aftermath: UiAftermathDecider.Instance);
            bool first = Shown();
            if (first)
                Find("AftermathLeave").onClick.Invoke();
            long start = gm.Campaign.Clock.Now;
            party[1].Stats.CurrentHP = -5;
            gm.ApplyCondition(party[0], CombatConditionType.Paralyzed, 1);
            AfterFight(gm, aftermath: UiAftermathDecider.Instance);
            Assert(first && Shown() && gm.Campaign.Clock.Now == start + 1, "After the next fight the window opens again, in the second round when the cleric was paralyzed in the first", $"({first}, {Shown()}, {gm.Campaign.Clock.Now - start} rounds)");
            if (Shown())
                Find("AftermathLeave").onClick.Invoke();
        }, "Cleric", "Fighter");
}
}
#endif
