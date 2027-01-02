#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>
    /// Who decides an actor's turns in a scenario.
    /// Ai: the game AI (AIService.ExecuteNPCTurn); a PC-slot actor is made non-controllable and gets a class AI profile.
    /// Scripted: the AI turn path up to the compulsion gates, then the def's typed steps for that actor and round
    /// (ScenarioDef.TurnScripts), else its coroutine script (ScenarioDef.Scripts), else an empty turn (or the AI, for
    /// an actor listed in ScenarioDef.AiWhenUnscripted).
    /// Ui: a controllable PC driven through the PC menu callbacks by its typed steps for the round; End Turn is pressed
    /// when the steps run out (at once when there are none).
    /// Idle: the AI turn path with an empty turn (the actor takes no actions).
    /// </summary>
    public enum Control { Ai, Scripted, Ui, Idle }

    /// <summary>How a scenario job ended. None while it runs.</summary>
    public enum Outcome
    {
        None,
        Victory,
        Defeat,
        VictoryUndetected,
        DefeatUndetected,
        Stalemate,
        SoftLock,
        SkipChainRunaway,
        Exception,
        Paused,
        Timeout,
        SetupFailed,
        Contaminated,
        Halted
    }

    /// <summary>The judgement on one job (see docs/TESTING.md 3.4).</summary>
    public enum Verdict { Pass, Fail, Known, XFail, XPass, Inconclusive, Error }

    /// <summary>
    /// Where an actor comes from. <see cref="Adopted"/>: a creature the game brings into the fight while the job runs (a
    /// summon), which the scenario adopts under the actor's key with <see cref="ScenarioContext.Adopt"/> (grouped AI turns
    /// step 4); the harness spawns and places nothing for it.
    /// </summary>
    public enum ActorSourceKind { QuickStart, Stats, Npc, Adopted }

    /// <summary>Where an actor comes from: a class Quick Start character, an exactly built CharacterStats, or an NPC database id.</summary>
    public sealed class ActorSource
    {
        public ActorSourceKind Kind { get; private set; }
        public string ClassName { get; private set; }
        /// <summary>QuickStart sources: the ready-made character's level, 3 unless the scenario asks for 1 (<see cref="ReadyMadeCharacters"/>).</summary>
        public int Level { get; private set; } = 3;
        public Func<CharacterStats> Build { get; private set; }
        public string NpcId { get; private set; }
        /// <summary>Optional stable name for the trace (an Npc source whose id is generated per job, e.g. a DMG spawn id).</summary>
        public string Label { get; private set; }

        /// <summary>True for QuickStart and Stats actors, which take a party (PC) slot.</summary>
        public bool IsPcSlot => Kind == ActorSourceKind.QuickStart || Kind == ActorSourceKind.Stats;

        /// <summary>True for an actor the scenario adopts during the fight (<see cref="ActorSourceKind.Adopted"/>).</summary>
        public bool IsAdopted => Kind == ActorSourceKind.Adopted;

        /// <summary>A creature the game brings in during the fight (a summon), adopted by <see cref="ScenarioContext.Adopt"/>.</summary>
        public static ActorSource Adopted()
            => new ActorSource { Kind = ActorSourceKind.Adopted };

        public static ActorSource QuickStart(string className)
            => new ActorSource { Kind = ActorSourceKind.QuickStart, ClassName = className };

        /// <summary>The ready-made character of <paramref name="className"/> at <paramref name="level"/> 1 or 3 (<see cref="ReadyMadeCharacters.Get"/>).</summary>
        public static ActorSource QuickStart(string className, int level)
            => new ActorSource { Kind = ActorSourceKind.QuickStart, ClassName = className, Level = level };

        /// <summary>
        /// An exactly built character for a PC slot. Set BAB through BaseAttackBonusOverride; writes to
        /// BaseAttackBonus are ignored for classed characters (CHR-068). The function runs once per job.
        /// </summary>
        public static ActorSource Stats(Func<CharacterStats> build)
            => new ActorSource { Kind = ActorSourceKind.Stats, Build = build };

        public static ActorSource Npc(string npcId)
            => new ActorSource { Kind = ActorSourceKind.Npc, NpcId = npcId };

        /// <summary>
        /// An NPC id registered for this job only (for example a DungeonEncounterSpawner "spawn_..." id, whose counter
        /// differs between sessions). The trace shows <paramref name="label"/> instead of the id, so hashes stay comparable.
        /// </summary>
        public static ActorSource Npc(string npcId, string label)
            => new ActorSource { Kind = ActorSourceKind.Npc, NpcId = npcId, Label = label };

        public override string ToString()
        {
            switch (Kind)
            {
                case ActorSourceKind.QuickStart: return "quickstart:" + ClassName + (Level == 3 ? "" : ":" + Level);
                case ActorSourceKind.Stats: return "stats";
                case ActorSourceKind.Adopted: return "adopted";
                default: return "npc:" + (Label ?? NpcId);
            }
        }

        /// <summary>The classes that have a Quick Start character.</summary>
        public static readonly string[] QuickStartClasses = ReadyMadeCharacters.Classes;

        /// <summary>A new 3rd-level Quick Start creation record for <paramref name="className"/>, or null for an unknown class.</summary>
        public static CharacterCreationData CreateQuickStart(string className) => CreateQuickStart(className, 3);

        /// <summary>A new ready-made creation record for <paramref name="className"/> at <paramref name="level"/> 1 or 3, or null for an unknown class.</summary>
        public static CharacterCreationData CreateQuickStart(string className, int level) => ReadyMadeCharacters.Get(className, level);
    }

    /// <summary>One combatant of a scenario.</summary>
    public sealed class ActorSpec
    {
        /// <summary>Stable key used in the trace and in expectations (unique per scenario).</summary>
        public string Key;
        public CharacterTeam Team = CharacterTeam.Player;
        public ActorSource Source;
        public Vector2Int Pos;
        /// <summary>
        /// Npc actors only: the game picks the square (GameManager.SetupEnemyEncounter's default layout through
        /// EncounterSpawnPlacement, ENC-001) and the runner leaves the actor there; <see cref="Pos"/> is ignored. The heroes
        /// of a job in campaign mode too: they stand on the party's start squares.
        /// </summary>
        public bool GamePlaced;
        public Control Control = Control.Ai;
        /// <summary>
        /// Optional AI profile override for an AI-run PC-slot actor (default: AiProfileForClass). Return a fresh
        /// AIProfile.CreateRuntime (the type's tuning defaults, AI-017): the harness destroys it after the job. An asset, or an instance another
        /// controller already uses, is assigned but never destroyed.
        /// </summary>
        public Func<DND35.AI.AIProfile> Profile;
        /// <summary>Optional key of the enemy this actor's AI should prefer (CharacterController.PriorityTargetName).</summary>
        public string PriorityTarget;
        public List<KeyValuePair<CombatConditionType, int>> StartConditions = new List<KeyValuePair<CombatConditionType, int>>();
        public int? Hp;
        /// <summary>
        /// Batch 14 step 4: the actor's personality spec ("Smart:0.5"), applied after spawn and before <see cref="Tweak"/>
        /// when <see cref="PersonalitySet"/>; it replaces the definition's (empty removes it: a "-plain" twin). A party
        /// actor has none otherwise (C12).
        /// </summary>
        public string Personality;
        public bool PersonalitySet;
        public Action<CharacterController> Tweak;
        /// <summary>
        /// Batch 16 step 3: the actor's elevation in feet, set through CharacterController.SetElevation (reason
        /// "scenario") after its <see cref="Tweak"/>; null leaves it on the ground.
        /// </summary>
        public int? ElevationFeet;
    }

    /// <summary>
    /// Forces dice through ScenarioHooks.RollFilter: the first force whose Sides match and whose CtxContains
    /// (ordinal substring of the DiceService context; null matches any roll, including context-free DiceRoller dice)
    /// matches replaces the natural roll with Value. Remaining counts down per use; -1 never runs out.
    /// </summary>
    public sealed class DiceForce
    {
        public int Sides;
        public int Value;
        public string CtxContains;
        public int Remaining = 1;

        public DiceForce Clone() => new DiceForce { Sides = Sides, Value = Value, CtxContains = CtxContains, Remaining = Remaining };

        public bool Matches(int sides, string ctx)
        {
            if (Remaining == 0 || sides != Sides)
                return false;
            if (string.IsNullOrEmpty(CtxContains))
                return true;
            return ctx != null && ctx.IndexOf(CtxContains, StringComparison.Ordinal) >= 0;
        }
    }

    /// <summary>
    /// Accepts a known violation: an invariant id (or "*") and an optional regex on its detail, tied to the
    /// issue that explains it. Waived violations make a job Known instead of Fail; unused waivers are reported.
    /// </summary>
    public sealed class Waiver
    {
        public string IssueId;
        public string Invariant;
        public string DetailRegex;

        private Regex _regex;

        public bool Matches(string invariant, string detail)
        {
            if (Invariant != "*" && !string.Equals(Invariant, invariant, StringComparison.Ordinal))
                return false;
            if (string.IsNullOrEmpty(DetailRegex))
                return true;
            if (_regex == null)
                _regex = new Regex(DetailRegex, RegexOptions.CultureInvariant);
            return _regex.IsMatch(detail ?? "");
        }

        public override string ToString() => IssueId + ":" + Invariant + (string.IsNullOrEmpty(DetailRegex) ? "" : "/" + DetailRegex);
    }

    /// <summary>
    /// A named check over the finished trace. A non-null XFailIssue marks it as expected to fail until that issue is fixed.
    /// A non-null KnownIssue marks a known-behaviour pin: the check passes on today's behaviour, which that filed issue says
    /// is not (or not yet shown to be) the rule; a pass makes the job Known, a fail makes it Fail (the behaviour changed:
    /// a fix rewrites the pin as a plain expectation of the rule, anything else is a regression). A pin is not a ruling.
    /// </summary>
    public sealed class Expectation
    {
        public string Name;
        public Func<TraceView, ExpectResult> Check;
        public string XFailIssue;
        public string KnownIssue;
    }

    /// <summary>
    /// A check of a grouping-on job's group record (grouped AI turns step 9, ScenarioBuilder.ExpectGroups): returns null
    /// when it holds, else what failed. Run by the runner on the in-memory CombatPresentation.GroupLog after the job, into
    /// JobResult.GroupCheck; never a trace event, so the hash cannot depend on it.
    /// </summary>
    public sealed class GroupExpectation
    {
        public string Name;
        public Func<IReadOnlyList<GroupRecord>, string> Check;
    }

    /// <summary>
    /// Actors a scenario generates per job (<see cref="ScenarioDef.GenerateActors"/>), for example a DMG random
    /// encounter: the actors, an optional cleanup run after the job's reset, and a description for the trace
    /// ("encounter" event) and the job result.
    /// </summary>
    public sealed class GeneratedActors
    {
        public List<ActorSpec> Actors = new List<ActorSpec>();
        /// <summary>Runs in the job's cleanup, after the world reset (for example to unregister per-job NPC ids).</summary>
        public Action Cleanup;
        /// <summary>What was generated (name, level, creature list); written to the trace and to the job result.</summary>
        public JsonObj Info = new JsonObj();
    }

    /// <summary>
    /// What a campaign's party keeps between two fights (<see cref="CampaignSpec.Carry"/>). Fresh: the game's full rest after
    /// every fight (today's game). Day: the party carries on between the fights of one day and the full rest stands in for
    /// the day off. CarryOn: nothing is given; breaks and days off run the real rules. The time that passes between two fights is
    /// the campaign clock's (gameplay loop step 29): in campaign mode the breaks pass it, in the skirmish only a
    /// <see cref="CampaignSpec.Break"/> that advances it. The run's carry= wins over the definition. Under CarryOn wounds heal
    /// by the nights that <see cref="CampaignSpec.DayOff"/> gives (RestRules; step 35); until step 36 no rest renews a slot or a daily use.
    /// </summary>
    public enum LegCarry { Fresh, Day, CarryOn }

    /// <summary>
    /// Makes a scenario a campaign (gameplay loop step 4; docs/TESTING.md 3.4, "Campaign jobs"): the definition's party is
    /// built once and goes through several fights ("legs"), each a job of its own, with the game's own way from the loot
    /// window to the next fight between them.
    /// </summary>
    public sealed class CampaignSpec
    {
        /// <summary>
        /// Skirmish: each leg's enemies come from <see cref="Encounter"/> or the definition, and the legs' days are labels.
        /// Campaign: the game plays its own days (gameplay loop step 24); a leg is the next fight that it holds, a
        /// <see cref="DayPolicy"/> answers between the fights, and everybody stands where the game puts him.
        /// </summary>
        public SessionMode Mode = SessionMode.Skirmish;
        /// <summary>In campaign mode: the party waits all but the last minute of each break; else it sets out at once. The run's break=full wins.</summary>
        public bool WaitsOutBreaks;
        /// <summary>The level the party starts at, 1 or 3 (the old ready-made party); its Quick Start actors must be of it.</summary>
        public int StartLevel = 1;
        /// <summary>The most fights; the run's legs= option wins.</summary>
        public int MaxLegs = 12;
        /// <summary>The fights of a day for the party's level, asked at the day's first fight.</summary>
        public Func<int, int> FightsPerDay = FightDayRoller.FightsFor;
        public LegCarry Carry = LegCarry.Fresh;
        /// <summary>False: the party starts with an empty stash in place of the default items.</summary>
        public bool KeepStartingStash = true;
        /// <summary>The enemies of one leg, drawn right after its dice are seeded; null: the definition's own enemies in every leg.</summary>
        public Func<CampaignLeg, GeneratedActors> Encounter;
        /// <summary>Runs after a leg is recorded, when another fight follows the same day.</summary>
        public Action<CampaignLeg> Break;
        /// <summary>Runs after the last fight of a day is recorded.</summary>
        public Action<CampaignLeg> DayOff;
        /// <summary>Checks of the whole record, run when the campaign is over; a problem fails its last leg.</summary>
        internal readonly List<KeyValuePair<string, Func<CampaignRun, string>>> Checks = new List<KeyValuePair<string, Func<CampaignRun, string>>>();

        /// <summary>Adds a check of the whole record: null when it holds, else what is wrong. A run whose legs= is not MaxLegs skips the checks.</summary>
        internal CampaignSpec Check(string name, Func<CampaignRun, string> check)
        {
            Checks.Add(new KeyValuePair<string, Func<CampaignRun, string>>(name, check));
            return this;
        }
    }

    /// <summary>One fight of a campaign, for its encounter and its hooks.</summary>
    public sealed class CampaignLeg
    {
        /// <summary>The leg's number, the day and the fight of that day, each from 1; the fights that day holds, fixed at its first.</summary>
        public int Number, Day, FightOfDay, FightsToday;
        /// <summary>The seed of this leg's dice (<see cref="CampaignRun.LegSeed"/>).</summary>
        public int Seed;
        /// <summary>The party's average level, rounded, when the leg begins.</summary>
        public int PartyLevel;
        public GameManager Gm;
    }

    /// <summary>A scenario: actors on exact squares, who controls them, forced dice, expectations and waivers.</summary>
    public sealed class ScenarioDef
    {
        public string Id;
        public string Title;
        public List<string> Tags = new List<string>();
        /// <summary>Issue IDs and rule cites the scenario covers.</summary>
        public List<string> Covers = new List<string>();
        public int MaxRounds = 12;
        public List<ActorSpec> Actors = new List<ActorSpec>();
        /// <summary>Actor keys forced to the head of initiative in this order (null: rolled). List every actor for an exact order.</summary>
        public List<string> InitiativeOrder;
        /// <summary>Turn scripts for Scripted actors, by key: (context, actor) returns the turn coroutine. None means an empty turn.</summary>
        public Dictionary<string, Func<ScenarioContext, CharacterController, IEnumerator>> Scripts =
            new Dictionary<string, Func<ScenarioContext, CharacterController, IEnumerator>>();
        /// <summary>Typed steps per (actor, round) for Scripted and Ui actors (ScenarioSteps.cs). Round 0 means every round without its own script.</summary>
        public List<TurnScript> TurnScripts = new List<TurnScript>();
        /// <summary>Scripted actors whose rounds without a typed script or coroutine are run by the AI instead of being empty.</summary>
        public HashSet<string> AiWhenUnscripted = new HashSet<string>();
        public List<DiceForce> DiceForces = new List<DiceForce>();
        public List<Expectation> Expectations = new List<Expectation>();
        public List<Waiver> Waivers = new List<Waiver>();
        public bool RecordDice;
        public Action<ScenarioContext> OnSetup;
        /// <summary>
        /// Optional per-job actors, generated at setup right after the RNG is seeded with the job seed (so the same
        /// seed gives the same actors) and before anything spawns. They join <see cref="Actors"/> in a per-job copy of
        /// this definition, which is validated again (keys, squares, slot limits). Their keys must not be named by
        /// static parts of the definition (scripts, initiative), which are validated before generation.
        /// </summary>
        public Func<ScenarioContext, GeneratedActors> GenerateActors;
        /// <summary>Not null: the scenario is a campaign, one party through several fights. Null for every other scenario.</summary>
        public CampaignSpec Campaign;
        /// <summary>Wall-clock cap per job in seconds when the run options do not set wallCap (null: the 120 s default).</summary>
        public float? WallCapSeconds;
        /// <summary>
        /// The AI difficulty this scenario pins (batch 14 step 4, C11), over the run's difficulty= option; null takes the
        /// option's, else Normal.
        /// </summary>
        public AIService.AIDifficultyLevel? AiDifficulty;
        /// <summary>
        /// The grouping this scenario pins (grouped AI turns step 9), over the run's group= option; null takes the option's.
        /// A scenario that reads token views or log lines mid-job, as they apply, pins Off.
        /// </summary>
        public GroupMode? Grouping;
        /// <summary>
        /// The battle-start awareness this scenario pins (combat basics step 22b), over the run's awareness= option; null
        /// takes the option's (default All). Ignored when <see cref="AwareKeys"/> is set.
        /// </summary>
        public AwarenessMode? Awareness;
        /// <summary>
        /// The light of the battlefield this scenario pins (batch 17 step 5; LightField.Ambient), over the run's light= option;
        /// null takes the option's (default bright). Its OnSetup may add light sources.
        /// </summary>
        public LightLevel? Light;
        /// <summary>
        /// What the AI knows in this scenario (batch 17 step 15b; GameSettings.information), over the run's info= option; null takes
        /// the option's (default open).
        /// </summary>
        public InformationMode? Information;
        /// <summary>
        /// Every actor is Scripted, Ui or Idle in each of its turns, so no AI chooses an action: what info=pair can compare.
        /// </summary>
        public bool EveryActorScripted => GenerateActors == null && AiWhenUnscripted.Count == 0 && !AiDecidesInStep && Actors.TrueForAll(a => a.Control != Control.Ai);
        /// <summary>The AI chooses part of a scripted step, as a monk's Stunning Fist before its scripted attack.</summary>
        public bool AiDecidesInStep;
        /// <summary>
        /// A scripted aware list (combat basics step 22b): these actors are aware at the battle start and every other is
        /// not, with no dice and no log line (ScenarioHooks.AwarenessOverride). Null: <see cref="Awareness"/>.
        /// </summary>
        public List<string> AwareKeys;
        /// <summary>The scenario's group expectations, checked on its grouping-on jobs (GroupExpectation).</summary>
        public List<GroupExpectation> GroupExpectations = new List<GroupExpectation>();
        /// <summary>
        /// How the runner answers a controllable actor's counter-trip prompt (PHB p.158, CMB-079), by actor key:
        /// true trips back, false declines. An actor not listed trips back.
        /// </summary>
        public Dictionary<string, bool> CounterTripAnswers = new Dictionary<string, bool>();
        /// <summary>
        /// How the runner answers a controllable grappler's escape-opposition prompt (PHB p.156, D10), by actor key: true
        /// opposes, false lets the escaper go. An actor not listed opposes.
        /// </summary>
        public Dictionary<string, bool> EscapeOppositionAnswers = new Dictionary<string, bool>();
        /// <summary>
        /// How the runner answers a player-run readier's readied-action prompt (PHB p.160; combat basics step 17), by actor
        /// key: true takes the readied action, false declines it (it stays readied). An actor not listed takes it.
        /// </summary>
        public Dictionary<string, bool> ReadiedActionAnswers = new Dictionary<string, bool>();
        /// <summary>
        /// How the runner answers a controllable defender's overrun prompt (PHB p.157 step 2, D11), by actor key: true
        /// blocks, false avoids. An actor not listed blocks.
        /// </summary>
        public Dictionary<string, bool> OverrunResponseAnswers = new Dictionary<string, bool>();
        /// <summary>
        /// How the runner answers a controllable reactor's attacked-reaction menu (a giant bombardier beetle's acid spray,
        /// MM p.285, D1; GameManager.PromptAttackedReaction), by actor key: true sprays, false declines. An actor not listed
        /// sprays (grouped AI turns step 10).
        /// </summary>
        public Dictionary<string, bool> AttackedReactionAnswers = new Dictionary<string, bool>();

        /// <summary>A copy for one job with <paramref name="extra"/> actors appended (the lists are new, the rest is shared).</summary>
        internal ScenarioDef WithExtraActors(IEnumerable<ActorSpec> extra)
        {
            var d = (ScenarioDef)MemberwiseClone();
            d.Actors = new List<ActorSpec>(Actors);
            if (extra != null)
                d.Actors.AddRange(extra);
            d.GenerateActors = null;
            return d;
        }

        /// <summary>The copy of a campaign's definition for one leg, with an id of its own ("campaign/smoke/leg-03").</summary>
        internal ScenarioDef ForLeg(int number)
        {
            var d = (ScenarioDef)MemberwiseClone();
            d.Id = Id + "/leg-" + number.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            return d;
        }

        /// <summary>The problems of the campaign part (<see cref="Validate"/>).</summary>
        private void ValidateCampaign(List<string> problems)
        {
            if (Campaign.StartLevel != 1 && Campaign.StartLevel != 3)
                problems.Add("campaign: StartLevel must be 1 or 3");
            if (Campaign.MaxLegs < 1 || Campaign.MaxLegs > 99)
                problems.Add("campaign: MaxLegs must be 1-99");
            if (Campaign.FightsPerDay == null)
                problems.Add("campaign: no FightsPerDay");
            if (GenerateActors != null)
                problems.Add("campaign: use Encounter in place of GenerateActors");
            if (Campaign.Mode == SessionMode.Campaign && Campaign.Encounter != null)
                problems.Add("campaign: in campaign mode the game rolls the enemies");
            if (Campaign.Mode == SessionMode.Campaign && Actors.Exists(a => a != null && a.Source != null && (!a.GamePlaced || a.Source.Kind == ActorSourceKind.Stats)))
                problems.Add("campaign: in campaign mode the heroes are Quick Start ones, and the game places everybody");
            if (!Actors.Exists(a => a != null && a.Source != null && a.Source.IsPcSlot))
                problems.Add("campaign: no party");
            foreach (ActorSpec a in Actors)
                if (a != null && a.Source != null && a.Source.Kind == ActorSourceKind.QuickStart && a.Source.Level != Campaign.StartLevel)
                    problems.Add("campaign: " + a.Key + " is of level " + a.Source.Level + ", the campaign starts at " + Campaign.StartLevel);
        }

        /// <summary>
        /// The typed script for <paramref name="key"/> in <paramref name="round"/> (a round-0 script applies to every round
        /// without its own, the surprise round included), or null. <see cref="ScenarioBuilder.SurpriseRound"/> (-1) names
        /// the surprise round (combat basics step 22c; the game numbers it 0, which a script's round 0 already means "every
        /// round").
        /// </summary>
        public TurnScript FindTurn(string key, int round)
        {
            TurnScript any = null;
            foreach (TurnScript t in TurnScripts)
            {
                if (t.Actor != key)
                    continue;
                if (t.Round == round)
                    return t;
                if (t.Round == 0 && any == null)
                    any = t;
            }
            return any;
        }

        public ActorSpec Find(string key)
        {
            for (int i = 0; i < Actors.Count; i++)
                if (Actors[i].Key == key)
                    return Actors[i];
            return null;
        }

        /// <summary>Checks the definition; returns the problems (empty when valid).</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(Id))
                problems.Add("missing id");
            if (MaxRounds < 1)
                problems.Add("MaxRounds must be at least 1");
            if (WallCapSeconds.HasValue && WallCapSeconds.Value < 5f)
                problems.Add("WallCapSeconds must be at least 5");
            if (Campaign != null)
                ValidateCampaign(problems);

            var keys = new HashSet<string>();
            var squares = new Dictionary<Vector2Int, string>();
            int pcSlots = 0, pool = 0;
            foreach (ActorSpec a in Actors)
            {
                if (a == null || string.IsNullOrWhiteSpace(a.Key))
                {
                    problems.Add("actor without a key");
                    continue;
                }
                if (!keys.Add(a.Key))
                    problems.Add("duplicate key " + a.Key);
                if (a.Source == null)
                {
                    problems.Add(a.Key + ": no source");
                    continue;
                }

                if (a.Source.IsAdopted)
                {
                    // Spawned and placed by the game during the fight; adopted by ScenarioContext.Adopt.
                    if (a.Control != Control.Scripted && a.Control != Control.Ui && a.Control != Control.Idle)
                        problems.Add(a.Key + ": an adopted actor is Scripted, Ui or Idle");
                    if (InitiativeOrder != null && InitiativeOrder.Contains(a.Key))
                        problems.Add(a.Key + ": an adopted actor joins the initiative when the game brings it in, not in Initiative(...)");
                    continue;
                }

                if (a.Source.IsPcSlot)
                {
                    pcSlots++;
                    if (a.Source.Kind == ActorSourceKind.QuickStart && Array.IndexOf(ActorSource.QuickStartClasses, a.Source.ClassName) < 0)
                        problems.Add(a.Key + ": no Quick Start character for class '" + a.Source.ClassName + "'");
                    if (a.Source.Kind == ActorSourceKind.QuickStart && a.Source.Level != 1 && a.Source.Level != 3)
                        problems.Add(a.Key + ": no Quick Start character of level " + a.Source.Level + " (1 or 3)");
                    if (a.Source.Kind == ActorSourceKind.Stats && a.Source.Build == null)
                        problems.Add(a.Key + ": Stats source without a build function");
                }
                else
                {
                    pool++;
                    if (string.IsNullOrWhiteSpace(a.Source.NpcId))
                        problems.Add(a.Key + ": Npc source without an id");
                    // A Ui pool creature on the Player team is controllable like a player's summon (the PC turn path);
                    // grouped AI turns step 10's player-run bombardier beetle needs one.
                    if (a.Control == Control.Ui && a.Team != CharacterTeam.Player)
                        problems.Add(a.Key + ": Ui control is only for PC-slot (QuickStart or Stats) actors and Player-team Npc actors");
                }

                if (a.Source.IsPcSlot && a.Team != CharacterTeam.Player)
                    problems.Add(a.Key + ": PC-slot actors are on the Player team");
                if (a.GamePlaced)
                {
                    if (a.Source.IsPcSlot && (Campaign == null || Campaign.Mode != SessionMode.Campaign))
                        problems.Add(a.Key + ": only Npc actors can be placed by the game");
                }
                else if (a.Pos.x < 0 || a.Pos.y < 0 || a.Pos.x >= ScenarioLimits.GridWidth || a.Pos.y >= ScenarioLimits.GridHeight)
                    problems.Add(a.Key + ": position " + a.Pos + " is off the " + ScenarioLimits.GridWidth + "x" + ScenarioLimits.GridHeight + " grid");
                if (a.GamePlaced)
                {
                    // the game picks the square
                }
                else if (squares.TryGetValue(a.Pos, out string other))
                    problems.Add(a.Key + ": position " + a.Pos + " is taken by " + other);
                else
                    squares[a.Pos] = a.Key;
                if (!string.IsNullOrEmpty(a.PriorityTarget) && Find(a.PriorityTarget) == null)
                    problems.Add(a.Key + ": priority target '" + a.PriorityTarget + "' is not an actor");
            }

            if (pcSlots > ScenarioLimits.PcSlots)
                problems.Add("at most " + ScenarioLimits.PcSlots + " QuickStart or Stats actors (PC slots), got " + pcSlots);
            if (pool > ScenarioLimits.MaxNpcActors)
                problems.Add("at most " + ScenarioLimits.MaxNpcActors + " Npc actors, got " + pool);

            if (InitiativeOrder != null)
            {
                foreach (string k in InitiativeOrder)
                    if (Find(k) == null)
                        problems.Add("initiative key '" + k + "' is not an actor");
            }

            if (AwareKeys != null)
            {
                foreach (string k in AwareKeys)
                    if (Find(k) == null)
                        problems.Add("aware key '" + k + "' is not an actor");
            }

            foreach (string k in CounterTripAnswers.Keys)
                if (Find(k) == null)
                    problems.Add("counter-trip answer for unknown actor '" + k + "'");
            foreach (string k in EscapeOppositionAnswers.Keys)
                if (Find(k) == null)
                    problems.Add("escape-opposition answer for unknown actor '" + k + "'");
            foreach (string k in ReadiedActionAnswers.Keys)
                if (Find(k) == null)
                    problems.Add("readied-action answer for unknown actor '" + k + "'");
            foreach (string k in OverrunResponseAnswers.Keys)
                if (Find(k) == null)
                    problems.Add("overrun-response answer for unknown actor '" + k + "'");
            foreach (string k in AttackedReactionAnswers.Keys)
                if (Find(k) == null)
                    problems.Add("attacked-reaction answer for unknown actor '" + k + "'");

            foreach (string k in Scripts.Keys)
            {
                ActorSpec a = Find(k);
                if (a == null)
                    problems.Add("script for unknown actor '" + k + "'");
                else if (a.Control != Control.Scripted)
                    problems.Add("script for '" + k + "', whose control is " + a.Control);
            }

            var turnKeys = new HashSet<string>();
            foreach (TurnScript t in TurnScripts)
            {
                ActorSpec a = t != null ? Find(t.Actor) : null;
                if (a == null)
                {
                    problems.Add("turn script for unknown actor '" + (t != null ? t.Actor : "null") + "'");
                    continue;
                }
                if (a.Control != Control.Scripted && a.Control != Control.Ui)
                    problems.Add("turn script for '" + t.Actor + "', whose control is " + a.Control + " (Scripted or Ui only)");
                if (t.Round < 0 && t.Round != ScenarioBuilder.SurpriseRound)
                    problems.Add("turn script for '" + t.Actor + "' has round " + t.Round);
                if (!turnKeys.Add(t.Actor + "|" + t.Round))
                    problems.Add("two turn scripts for '" + t.Actor + "' in round " + t.Round);
                foreach (Step step in t.Steps)
                {
                    string problem = step == null ? "null step" : step.Problem(a.Control, this);
                    if (problem != null)
                        problems.Add(t.Actor + " r" + t.Round + ": " + problem);
                }
            }
            foreach (string k in AiWhenUnscripted)
            {
                ActorSpec a = Find(k);
                if (a == null || a.Control != Control.Scripted)
                    problems.Add("AiWhenUnscripted '" + k + "' is not a Scripted actor");
                else if (TurnScripts.Exists(t => t != null && t.Actor == k && t.Round == 0) || Scripts.ContainsKey(k))
                    problems.Add("AiWhenUnscripted '" + k + "' has a round-0 turn script or a coroutine script, so the AI never runs");
            }

            foreach (DiceForce f in DiceForces)
                if (f.Sides < 2 || f.Value < 1 || f.Value > f.Sides)
                    problems.Add("dice force d" + f.Sides + "=" + f.Value + " is out of range");

            return problems;
        }
    }

    /// <summary>Fixed sizes the scenario model validates against (the MainScene grid and party size, and a cap on Npc actors).</summary>
    public static class ScenarioLimits
    {
        public const int GridWidth = 20;
        public const int GridHeight = 20;
        public const int PcSlots = 4;
        /// <summary>
        /// A sanity cap on Npc actors. The game's enemy pool starts at 15 slots and grows to the encounter's size
        /// (GameManager.EnsureNPCPoolSize, ENC-001), so this is not a pool size.
        /// </summary>
        public const int MaxNpcActors = 40;
    }

    /// <summary>The live side of a job, passed to scripts and OnSetup.</summary>
    public sealed class ScenarioContext
    {
        public ScenarioDef Def { get; internal set; }
        public int Seed { get; internal set; }
        public int Rep { get; internal set; }
        public GameManager Gm { get; internal set; }
        /// <summary>The leg this job is, or null when the scenario is no campaign.</summary>
        public CampaignLeg Leg { get; internal set; }
        internal ScenarioTrace Trace;
        internal readonly Dictionary<string, CharacterController> Actors = new Dictionary<string, CharacterController>();

        /// <summary>The controller for <paramref name="key"/>, or null.</summary>
        public CharacterController Get(string key)
            => key != null && Actors.TryGetValue(key, out CharacterController c) ? c : null;

        /// <summary>The trace key of <paramref name="c"/> (actor key, or a summon key).</summary>
        public string KeyOf(CharacterController c) => Trace != null ? Trace.KeyOf(c) : null;

        /// <summary>Adds a 'note' event to the trace (scripts use it to mark steps).</summary>
        public void Note(string text) => Trace?.Emit("note").Set("text", text);

        /// <summary>Set by the runner for the job: adopts a creature under an Adopted actor's key (see <see cref="Adopt"/>).</summary>
        internal Func<string, CharacterController, bool> AdoptSink;

        /// <summary>
        /// Adopts <paramref name="c"/>, a creature the game brought into the fight (a summon), as the actor
        /// <paramref name="key"/>, declared with <see cref="ScenarioBuilder.Adopted"/>: <see cref="Get"/> returns it, its turns
        /// run the actor's typed steps, its control is set and the trace records it under the key. False when the key is
        /// no Adopted actor, is already adopted, or the creature is null.
        /// </summary>
        public bool Adopt(string key, CharacterController c) => AdoptSink != null && AdoptSink(key, c);

        /// <summary>The warnings of the personalities the harness gave actors (ActorSpec.Personality), in order (batch 14 step 4).</summary>
        public List<string> PersonalityWarnings { get; } = new List<string>();
    }

    /// <summary>Fluent builder: <c>Scenario.Define(id, title).Pc(...).Npc(...).Expect(...).Build()</c>.</summary>
    public sealed class ScenarioBuilder
    {
        private readonly ScenarioDef _def;

        internal ScenarioBuilder(string id, string title)
        {
            _def = new ScenarioDef { Id = id, Title = title ?? id };
        }

        public ScenarioBuilder Covers(params string[] ids) { _def.Covers.AddRange(ids); return this; }
        public ScenarioBuilder Tags(params string[] tags) { _def.Tags.AddRange(tags); return this; }
        public ScenarioBuilder MaxRounds(int rounds) { _def.MaxRounds = rounds; return this; }
        public ScenarioBuilder RecordDice(bool on = true) { _def.RecordDice = on; return this; }
        public ScenarioBuilder OnSetup(Action<ScenarioContext> setup) { _def.OnSetup = setup; return this; }
        /// <summary>Per-job actors generated after seeding (see <see cref="ScenarioDef.GenerateActors"/>).</summary>
        public ScenarioBuilder GenerateActors(Func<ScenarioContext, GeneratedActors> generate) { _def.GenerateActors = generate; return this; }
        /// <summary>Makes the scenario a campaign: one party through several fights (<see cref="CampaignSpec"/>).</summary>
        public ScenarioBuilder Campaign(CampaignSpec spec) { _def.Campaign = spec; return this; }
        /// <summary>The wall-clock cap per job when the run options do not set wallCap.</summary>
        public ScenarioBuilder WallCap(float seconds) { _def.WallCapSeconds = seconds; return this; }
        /// <summary>Pins the AI difficulty of every job of this scenario (batch 14 step 4, C11; over the difficulty= option).</summary>
        public ScenarioBuilder AiDifficulty(AIService.AIDifficultyLevel level) { _def.AiDifficulty = level; return this; }
        /// <summary>Pins the grouping of every job of this scenario (grouped AI turns step 9; over the group= option).</summary>
        public ScenarioBuilder Grouping(GroupMode mode) { _def.Grouping = mode; return this; }
        /// <summary>Pins the battle-start awareness (combat basics step 22b): All (no dice) or Rule (EncounterAwareness.Decide).</summary>
        public ScenarioBuilder Awareness(AwarenessMode mode) { _def.Awareness = mode; return this; }
        /// <summary>Pins the light of the battlefield (batch 17 step 5): shadowy or dark, or bright whatever the light= option says.</summary>
        public ScenarioBuilder Light(LightLevel level) { _def.Light = level; return this; }
        /// <summary>Pins what the AI knows (batch 17 step 15b): fair, or open whatever the info= option says.</summary>
        public ScenarioBuilder Information(InformationMode mode) { _def.Information = mode; return this; }
        /// <summary>The AI chooses part of a scripted step, by what it knows: info=pair leaves the scenario out (batch 17 step 15b).</summary>
        public ScenarioBuilder AiDecidesInStep() { _def.AiDecidesInStep = true; return this; }
        /// <summary>A scripted aware list (combat basics step 22b): only these actors are aware at the battle start; no dice.</summary>
        public ScenarioBuilder AwareOnly(params string[] keys) { _def.AwareKeys = new List<string>(keys); return this; }
        /// <summary>A check of the group record of this scenario's grouping-on jobs (GroupExpectation; null means it holds).</summary>
        public ScenarioBuilder ExpectGroups(string name, Func<IReadOnlyList<GroupRecord>, string> check)
        {
            _def.GroupExpectations.Add(new GroupExpectation { Name = name, Check = check });
            return this;
        }

        /// <summary>A party (PC-slot) actor from a QuickStart or Stats source.</summary>
        public ScenarioBuilder Pc(string key, ActorSource source, int x, int y, Control control = Control.Ai)
        {
            _def.Actors.Add(new ActorSpec { Key = key, Team = CharacterTeam.Player, Source = source, Pos = new Vector2Int(x, y), Control = control });
            return this;
        }

        /// <summary>A hero of a campaign-mode job, who stands where the game puts him (<see cref="ActorSpec.GamePlaced"/>).</summary>
        public ScenarioBuilder PcPlacedByGame(string key, ActorSource source, Control control = Control.Ai)
        {
            _def.Actors.Add(new ActorSpec { Key = key, Team = CharacterTeam.Player, Source = source, GamePlaced = true, Control = control });
            return this;
        }

        /// <summary>A pool actor from the NPC database (Enemy team unless <paramref name="team"/> says otherwise).</summary>
        public ScenarioBuilder Npc(string key, string npcId, int x, int y, Control control = Control.Ai, CharacterTeam team = CharacterTeam.Enemy)
        {
            _def.Actors.Add(new ActorSpec { Key = key, Team = team, Source = ActorSource.Npc(npcId), Pos = new Vector2Int(x, y), Control = control });
            return this;
        }

        /// <summary>
        /// An actor the game brings into the fight while the job runs (a summon): nothing is spawned for it; a step adopts
        /// the creature under <paramref name="key"/> with <see cref="ScenarioContext.Adopt"/>, which records it in the trace
        /// and gives it <paramref name="control"/> (Scripted or Idle: the NPC turn path and its typed steps; Ui: the PC turn
        /// path, the creature made controllable). Its turn scripts are validated like any actor's.
        /// </summary>
        public ScenarioBuilder Adopted(string key, Control control, CharacterTeam team)
        {
            _def.Actors.Add(new ActorSpec { Key = key, Team = team, Source = ActorSource.Adopted(), Pos = new Vector2Int(-1, -1), Control = control });
            return this;
        }

        /// <summary>
        /// A pool actor the game places itself (<see cref="ActorSpec.GamePlaced"/>): the encounter's default layout,
        /// as a random or DMG encounter spawns (ENC-001). The actor event's <c>pos</c> records where it landed.
        /// </summary>
        public ScenarioBuilder NpcPlacedByGame(string key, string npcId, Control control = Control.Ai, CharacterTeam team = CharacterTeam.Enemy)
        {
            _def.Actors.Add(new ActorSpec { Key = key, Team = team, Source = ActorSource.Npc(npcId), GamePlaced = true, Control = control });
            return this;
        }

        public ScenarioBuilder Actor(ActorSpec spec) { _def.Actors.Add(spec); return this; }

        public ScenarioBuilder StartCondition(string key, CombatConditionType type, int rounds)
            => With(key, a => a.StartConditions.Add(new KeyValuePair<CombatConditionType, int>(type, rounds)));

        public ScenarioBuilder Hp(string key, int hp) => With(key, a => a.Hp = hp);
        public ScenarioBuilder Tweak(string key, Action<CharacterController> tweak) => With(key, a => a.Tweak = tweak);
        /// <summary>
        /// Places actor <paramref name="key"/> at <paramref name="feet"/> above the ground (batch 16 step 3, the scenario
        /// seam for heights: CharacterController.SetElevation after the Tweak; DR7's 5-ft steps). A Tweak may call
        /// SetElevation itself instead.
        /// </summary>
        public ScenarioBuilder Elevation(string key, int feet) => With(key, a => a.ElevationFeet = feet);
        /// <summary>
        /// Gives actor <paramref name="key"/> the personality <paramref name="spec"/> (batch 14 step 4; validated as a
        /// definition's); an empty spec removes the definition's (a "-plain" twin). Applied just before the Tweak.
        /// </summary>
        public ScenarioBuilder Personality(string key, string spec) => With(key, a => { a.Personality = spec; a.PersonalitySet = true; });
        public ScenarioBuilder Profile(string key, Func<DND35.AI.AIProfile> profile) => With(key, a => a.Profile = profile);
        public ScenarioBuilder PriorityTarget(string key, string targetKey) => With(key, a => a.PriorityTarget = targetKey);

        public ScenarioBuilder Script(string key, Func<ScenarioContext, CharacterController, IEnumerator> script)
        {
            _def.Scripts[key] = script;
            return this;
        }

        /// <summary>
        /// The round number of a turn script for the surprise round (combat basics step 22c): the game numbers the surprise
        /// round 0, which in <see cref="Turn"/> already means "every round without its own script".
        /// </summary>
        public const int SurpriseRound = -1;

        /// <summary>The typed steps <paramref name="actor"/> takes in <paramref name="round"/> (0: every round without its own script; <see cref="SurpriseRound"/>: the surprise round). The actor must be Scripted or Ui.</summary>
        public ScenarioBuilder Turn(string actor, int round, params Step[] steps)
        {
            _def.TurnScripts.Add(new TurnScript { Actor = actor, Round = round, Steps = new List<Step>(steps ?? new Step[0]) });
            return this;
        }

        /// <summary>
        /// One catalog action as <paramref name="actor"/>'s turn in <paramref name="round"/> (batch 13 step 6):
        /// <c>Turn(actor, round, Step.Action(actionId, target, variant))</c>, or with a square (<paramref name="cell"/>)
        /// <c>Step.ActionAt</c>, or with an item (<paramref name="itemId"/>) <c>Step.ActionItem</c>.
        /// </summary>
        public ScenarioBuilder Action(string actor, int round, string actionId, string target = null, Vector2Int? cell = null,
            string itemId = null, string variant = null)
        {
            Step step = cell.HasValue ? Step.ActionAt(actionId, cell.Value.x, cell.Value.y, variant)
                : itemId != null ? Step.ActionItem(actionId, itemId, target)
                : Step.Action(actionId, target, variant);
            return Turn(actor, round, step);
        }

        /// <summary>Makes these actors Idle (the AI turn path with an empty turn).</summary>
        public ScenarioBuilder Idle(params string[] keys)
        {
            foreach (string k in keys)
                With(k, a => a.Control = Control.Idle);
            return this;
        }

        /// <summary>Rounds without a typed script or coroutine are run by the AI for these Scripted actors (instead of an empty turn).</summary>
        public ScenarioBuilder AiWhenUnscripted(params string[] keys)
        {
            foreach (string k in keys)
                _def.AiWhenUnscripted.Add(k);
            return this;
        }

        public ScenarioBuilder Initiative(params string[] keys) { _def.InitiativeOrder = new List<string>(keys); return this; }

        /// <summary>
        /// How the runner answers <paramref name="key"/>'s counter-trip prompt (a controllable defender after a failed
        /// trip, PHB p.158): true trips back (the default for every actor), false declines.
        /// </summary>
        public ScenarioBuilder CounterTripAnswer(string key, bool tripBack) { _def.CounterTripAnswers[key] = tripBack; return this; }
        public ScenarioBuilder EscapeOppositionAnswer(string key, bool oppose) { _def.EscapeOppositionAnswers[key] = oppose; return this; }
        public ScenarioBuilder ReadiedActionAnswer(string key, bool take) { _def.ReadiedActionAnswers[key] = take; return this; }
        public ScenarioBuilder OverrunResponseAnswer(string key, bool block) { _def.OverrunResponseAnswers[key] = block; return this; }
        /// <summary>
        /// How the runner answers <paramref name="key"/>'s acid-spray menu (a controllable giant bombardier beetle attacked
        /// where its path can wait, D1): true sprays (the default for every actor), false declines.
        /// </summary>
        public ScenarioBuilder AttackedReactionAnswer(string key, bool spray) { _def.AttackedReactionAnswers[key] = spray; return this; }

        /// <summary>Forces <paramref name="count"/> d<paramref name="sides"/> rolls (whose context contains <paramref name="ctx"/>, null for any) to <paramref name="value"/>; count -1 forces every one.</summary>
        public ScenarioBuilder Force(int sides, int value, string ctx = null, int count = 1)
        {
            _def.DiceForces.Add(new DiceForce { Sides = sides, Value = value, CtxContains = ctx, Remaining = count });
            return this;
        }

        public ScenarioBuilder Expect(string name, Func<TraceView, ExpectResult> check)
        {
            _def.Expectations.Add(new Expectation { Name = name, Check = check });
            return this;
        }

        /// <summary>An expectation that should fail until <paramref name="issue"/> is fixed; a pass is reported as XPASS.</summary>
        public ScenarioBuilder ExpectXFail(string issue, string name, Func<TraceView, ExpectResult> check)
        {
            _def.Expectations.Add(new Expectation { Name = name, Check = check, XFailIssue = issue });
            return this;
        }

        /// <summary>
        /// A known-behaviour pin (<see cref="Expectation.KnownIssue"/>): <paramref name="check"/> passes on today's
        /// behaviour, which <paramref name="issue"/> describes. Its pass makes the job Known; its fail makes the job Fail.
        /// Name it after today's behaviour and the issue, never as a ruling.
        /// </summary>
        public ScenarioBuilder ExpectKnown(string issue, string name, Func<TraceView, ExpectResult> check)
        {
            if (string.IsNullOrEmpty(issue))
                throw new ArgumentException("Scenario '" + _def.Id + "': a known-behaviour pin needs an issue id");
            _def.Expectations.Add(new Expectation { Name = name, Check = check, KnownIssue = issue });
            return this;
        }

        public ScenarioBuilder Waive(string issue, string invariant, string detailRegex = null)
        {
            _def.Waivers.Add(new Waiver { IssueId = issue, Invariant = invariant, DetailRegex = detailRegex });
            return this;
        }

        /// <summary>Validates and returns the definition; throws ArgumentException listing every problem.</summary>
        public ScenarioDef Build()
        {
            List<string> problems = _def.Validate();
            if (problems.Count > 0)
                throw new ArgumentException("Scenario '" + _def.Id + "' is invalid: " + string.Join("; ", problems));
            return _def;
        }

        private ScenarioBuilder With(string key, Action<ActorSpec> change)
        {
            ActorSpec a = _def.Find(key);
            if (a == null)
                throw new ArgumentException("Scenario '" + _def.Id + "': no actor '" + key + "' (declare it before configuring it)");
            change(a);
            return this;
        }
    }

    public static class Scenario
    {
        public static ScenarioBuilder Define(string id, string title) => new ScenarioBuilder(id, title);
    }

    /// <summary>
    /// Marks a <c>public static IEnumerable&lt;ScenarioDef&gt; Name()</c> method as a catalog source
    /// (files under Tests/Scenarios/Catalog). <see cref="ScenarioCatalog"/> finds them by reflection.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ScenarioSourceAttribute : Attribute { }

    /// <summary>Every catalog scenario, by id.</summary>
    public static class ScenarioCatalog
    {
        private static List<ScenarioDef> _all;
        private static readonly List<string> _loadErrors = new List<string>();

        /// <summary>Problems met while loading the catalog (a source that threw, duplicate ids).</summary>
        public static IReadOnlyList<string> LoadErrors { get { Load(); return _loadErrors; } }

        public static IReadOnlyList<ScenarioDef> All { get { Load(); return _all; } }

        /// <summary>Rebuilds the catalog on next use (definitions are built fresh).</summary>
        public static void Reload() { _all = null; }

        /// <summary>
        /// Builds one definition for a catalog source, recording a builder that throws (an invalid definition) as a
        /// load error and returning null (skipped), so one bad definition does not drop the rest of the source.
        /// Wrap every <c>yield return</c> of a source in it.
        /// </summary>
        public static ScenarioDef Safe(string source, Func<ScenarioDef> build)
        {
            try
            {
                return build();
            }
            catch (Exception ex)
            {
                _loadErrors.Add(source + ": " + ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>What to tell somebody whose filter matched nothing; a campaign's leg is no scenario of its own.</summary>
        internal static string NoMatch(string filter)
        {
            string text = "no scenario matches '" + filter + "'";
            System.Text.RegularExpressions.Match leg = System.Text.RegularExpressions.Regex.Match(filter ?? "", @"^\s*(.+)/leg-0*(\d+)\s*$");
            return !leg.Success ? text : text + ": a leg cannot be run alone; run '" + leg.Groups[1].Value + "' with the same seed and legs=" + leg.Groups[2].Value
                + ", which plays the legs up to it with the same dice";
        }

        /// <summary>Scenarios whose id matches any of the comma-separated globs (* and ?), in catalog order.</summary>
        public static List<ScenarioDef> Find(string glob)
        {
            var result = new List<ScenarioDef>();
            string[] parts = (string.IsNullOrWhiteSpace(glob) ? "*" : glob).Split(',');
            var regexes = new List<Regex>();
            foreach (string p in parts)
            {
                string t = p.Trim();
                if (t.Length == 0)
                    continue;
                regexes.Add(new Regex("^" + Regex.Escape(t).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.CultureInvariant));
            }

            foreach (ScenarioDef d in All)
            {
                foreach (Regex r in regexes)
                {
                    if (r.IsMatch(d.Id))
                    {
                        result.Add(d);
                        break;
                    }
                }
            }
            return result;
        }

        private static void Load()
        {
            if (_all != null)
                return;

            _all = new List<ScenarioDef>();
            _loadErrors.Clear();
            var ids = new HashSet<string>();
            var methods = new List<MethodInfo>();
            foreach (Type t in typeof(ScenarioCatalog).Assembly.GetTypes())
            {
                if (t.Namespace == null || !t.Namespace.StartsWith("Tests.Scenarios", StringComparison.Ordinal))
                    continue;
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    if (m.GetCustomAttribute<ScenarioSourceAttribute>() != null && m.GetParameters().Length == 0
                        && typeof(IEnumerable<ScenarioDef>).IsAssignableFrom(m.ReturnType))
                        methods.Add(m);
            }
            methods.Sort((a, b) => string.CompareOrdinal(a.DeclaringType.FullName + "." + a.Name, b.DeclaringType.FullName + "." + b.Name));

            foreach (MethodInfo m in methods)
            {
                try
                {
                    foreach (ScenarioDef d in (IEnumerable<ScenarioDef>)m.Invoke(null, null))
                    {
                        if (d == null)
                            continue;
                        if (!ids.Add(d.Id))
                        {
                            _loadErrors.Add("duplicate scenario id " + d.Id + " in " + m.DeclaringType.Name + "." + m.Name);
                            continue;
                        }
                        _all.Add(d);
                    }
                }
                catch (Exception ex)
                {
                    Exception inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                    _loadErrors.Add(m.DeclaringType.Name + "." + m.Name + ": " + inner.GetType().Name + ": " + inner.Message);
                }
            }
        }

        /// <summary>One line per scenario: id, title, tags and covers.</summary>
        public static string Describe(IEnumerable<ScenarioDef> defs)
        {
            var sb = new StringBuilder();
            foreach (ScenarioDef d in defs)
                sb.Append(d.Id).Append(" | ").Append(d.Title)
                  .Append(" | tags=").Append(string.Join(",", d.Tags))
                  .Append(" | covers=").Append(string.Join(",", d.Covers)).Append('\n');
            return sb.ToString();
        }
    }
}
#endif
