#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>Options for a run, parsed from "key=value;..." (see <see cref="ScenarioHarness.Start(string,string,string)"/>).</summary>
    public sealed class RunOptions
    {
        public string Mode = "fast";
        public int? MaxRounds;
        public int Repeat = 1;
        public int Sweep;
        public bool RecordDice;
        public bool Keep;
        public float WallCapSeconds = DefaultWallCapSeconds;
        /// <summary>True when the options set wallCap (it then overrides a definition's own cap).</summary>
        public bool WallCapSet;
        /// <summary>
        /// difficulty=easy|normal|hard: the AI difficulty of every job whose scenario does not pin one
        /// (ScenarioBuilder.AiDifficulty wins); null is Normal (batch 14 step 4, C11).
        /// </summary>
        public AIService.AIDifficultyLevel? Difficulty;
        /// <summary>
        /// aiSpeed=1|1.5|2|3|4: GameSettings.aiTurnSpeed for every job (grouped AI turns step 6); default 1, so a run's
        /// pacing does not follow the play default (2x). Saved and restored around each job beside hpCalculationMode. The
        /// speed is presentation only: every trace hash must be the same at any speed (docs/TESTING.md 3.4).
        /// </summary>
        public float AiSpeed = 1f;
        /// <summary>
        /// group=off|on|pair: GameSettings.groupAiTurns for every job whose scenario does not pin it (grouped AI turns step
        /// 9; ScenarioBuilder.Grouping wins). Default off. pair runs each (scenario, seed) twice, rep 1 with grouping off
        /// and rep 2 with it on, and compares them (RepeatCheck on the trace hash, PresentationCheck on the presentation
        /// sidecar's log channel and token keyframes). Grouping is presentation only: every hash must be the same.
        /// </summary>
        public GroupMode Group = GroupMode.Off;
        /// <summary>
        /// playback=instant|timed: how the presentation plays a group back (CombatPresentation.Playback); null takes the
        /// mode's default, instant in fast and fine mode, timed in watch mode.
        /// </summary>
        public PlaybackMode? Playback;
        /// <summary>
        /// awareness=all|rule: the battle-start awareness of every job whose scenario pins none (combat basics step 22b,
        /// CMB-028; ScenarioBuilder.Awareness and AwareOnly win). Default all: every combatant is aware, no dice are rolled
        /// and no log line is written, so every scenario written before step 22b keeps its hash. rule applies
        /// EncounterAwareness.Decide (its Move Silently and Listen d20s and one log line per creature).
        /// </summary>
        public AwarenessMode Awareness = AwarenessMode.All;
        /// <summary>
        /// light=bright|shadowy|dark: the light of the battlefield (LightField.Ambient) for every job whose scenario pins none
        /// (batch 17 step 5, CMB-342; ScenarioBuilder.Light wins). Default bright, as in play, so every hash is kept.
        /// </summary>
        public LightLevel Light = LightLevel.Bright;
        /// <summary>
        /// info=open|sight|fair|pair: what the AI knows (GameSettings.information) in every job whose scenario pins none (batch 17
        /// step 15b; ScenarioBuilder.Information wins). Default open, so a run does not follow the play setting. sight: perceived
        /// squares with true numbers. pair plays each scenario in which every actor is scripted (ScenarioDef.EveryActorScripted) twice,
        /// rep 1 open and rep 2 fair, and compares the trace hashes: information must never change a rule (DC3). The other
        /// scenarios of the filter are left out and listed as "infoPairLeftOut".
        /// </summary>
        public InfoMode Info = InfoMode.Open;
        /// <summary>
        /// probe=on: the truth probe (TruthProbe, batch 17 step 13b) reports the AI code that reads a foe's true numbers and
        /// place in a decision, in truth-probe.tsv and the summary's "truthProbe". It changes no hash; the run is slow and its
        /// aiTiming means nothing.
        /// </summary>
        public bool Probe;
        /// <summary>legs=N: the most fights of a campaign job, over its definition's MaxLegs (gameplay loop step 4); with another number than that the campaign's own checks are skipped.</summary>
        public int? Legs;
        /// <summary>
        /// postfight=windows|policy: what answers between a campaign's fights (gameplay loop step 5): the player's windows, whose
        /// buttons the runner presses, or PolicyPostFightDecider, which opens none. Both must give the same record. Other jobs ignore it.
        /// </summary>
        public PostFightMode PostFight = PostFightMode.Windows;
        /// <summary>
        /// multiclass=&lt;class&gt;: each hero of a campaign who does not have this class takes his next level in it and goes on in
        /// his own (CampaignPolicy; gameplay loop step 7). Null: nobody multiclasses. Other jobs ignore it.
        /// </summary>
        public string Multiclass;
        /// <summary>
        /// break=full: the party of a campaign in campaign mode waits all but the last minute of every break; break=none, the
        /// default: it sets out at once, unless its scenario waits (the two ends of what the player may choose, the owner's
        /// decision W10; gameplay loop step 25). Other jobs ignore it.
        /// </summary>
        public bool FullBreaks;
        /// <summary>
        /// carry=fresh|day|carryon: what the party of a campaign keeps between two fights (LegCarry; gameplay loop step 29), over its
        /// scenario's own; the campaign's checks, which are written for that one, are then skipped. Null: the scenario's. Other
        /// jobs ignore it.
        /// </summary>
        public LegCarry? Carry;

        public const float DefaultWallCapSeconds = 120f;

        /// <summary>
        /// mode=fine runs with a tenth of fast mode's game time per frame (timeScale 3 against 30); frame-bound work does
        /// not slow down, so a job's default wall-clock cap is 5 times its usual one, not 10 (step 6). An explicit wallCap=
        /// is used as given.
        /// </summary>
        public const float FineWallCapFactor = 5f;

        public static RunOptions Parse(string text, out string error)
        {
            error = null;
            var o = new RunOptions();
            if (string.IsNullOrWhiteSpace(text))
                return o;
            foreach (string part in text.Split(';'))
            {
                string p = part.Trim();
                if (p.Length == 0)
                    continue;
                int eq = p.IndexOf('=');
                string key = (eq >= 0 ? p.Substring(0, eq) : p).Trim().ToLowerInvariant();
                string val = eq >= 0 ? p.Substring(eq + 1).Trim() : "true";
                switch (key)
                {
                    case "mode":
                        if (val != "fast" && val != "watch" && val != "fine") { error = "mode must be fast, watch or fine"; return null; }
                        o.Mode = val;
                        break;
                    case "maxrounds":
                        if (!int.TryParse(val, out int mr) || mr < 1) { error = "maxRounds must be a positive integer"; return null; }
                        o.MaxRounds = mr;
                        break;
                    case "repeat":
                        if (!int.TryParse(val, out int rep) || rep < 1 || rep > 10) { error = "repeat must be 1-10"; return null; }
                        o.Repeat = rep;
                        break;
                    case "legs":
                        if (!int.TryParse(val, out int legs) || legs < 1 || legs > 99) { error = "legs must be 1-99"; return null; }
                        o.Legs = legs;
                        break;
                    case "postfight":
                        if (val != "windows" && val != "policy") { error = "postfight must be windows or policy"; return null; }
                        o.PostFight = val == "policy" ? PostFightMode.Policy : PostFightMode.Windows;
                        break;
                    case "multiclass":
                        o.Multiclass = ReadyMadeCharacters.Classes.FirstOrDefault(c => string.Equals(c, val, StringComparison.OrdinalIgnoreCase));
                        if (o.Multiclass == null) { error = "multiclass must be one of " + string.Join(", ", ReadyMadeCharacters.Classes); return null; }
                        break;
                    case "break":
                        if (val != "full" && val != "none") { error = "break must be full or none"; return null; }
                        o.FullBreaks = val == "full";
                        break;
                    case "carry":
                        switch (val.ToLowerInvariant())
                        {
                            case "fresh": o.Carry = LegCarry.Fresh; break;
                            case "day": o.Carry = LegCarry.Day; break;
                            case "carryon": o.Carry = LegCarry.CarryOn; break;
                            default: error = "carry must be fresh, day or carryon"; return null;
                        }
                        break;
                    case "sweep":
                        if (!int.TryParse(val, out int sw) || sw < 1 || sw > 200) { error = "sweep must be 1-200"; return null; }
                        o.Sweep = sw;
                        break;
                    case "record":
                        o.RecordDice = val == "dice";
                        break;
                    case "keep":
                        o.Keep = val != "false";
                        break;
                    case "wallcap":
                        if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float wc) || wc < 5f) { error = "wallCap must be at least 5 seconds"; return null; }
                        o.WallCapSeconds = wc;
                        o.WallCapSet = true;
                        break;
                    case "difficulty":
                        switch (val.ToLowerInvariant())
                        {
                            case "easy": o.Difficulty = AIService.AIDifficultyLevel.Easy; break;
                            case "normal": o.Difficulty = AIService.AIDifficultyLevel.Normal; break;
                            case "hard": o.Difficulty = AIService.AIDifficultyLevel.Hard; break;
                            default: error = "difficulty must be easy, normal or hard"; return null;
                        }
                        break;
                    case "group":
                        switch (val.ToLowerInvariant())
                        {
                            case "off": o.Group = GroupMode.Off; break;
                            case "on": o.Group = GroupMode.On; break;
                            case "pair": o.Group = GroupMode.Pair; break;
                            default: error = "group must be off, on or pair"; return null;
                        }
                        break;
                    case "playback":
                        switch (val.ToLowerInvariant())
                        {
                            case "instant": o.Playback = PlaybackMode.Instant; break;
                            case "timed": o.Playback = PlaybackMode.Timed; break;
                            default: error = "playback must be instant or timed"; return null;
                        }
                        break;
                    case "awareness":
                        switch (val.ToLowerInvariant())
                        {
                            case "all": o.Awareness = AwarenessMode.All; break;
                            case "rule": o.Awareness = AwarenessMode.Rule; break;
                            default: error = "awareness must be all or rule"; return null;
                        }
                        break;
                    case "light":
                        switch (val.ToLowerInvariant())
                        {
                            case "bright": o.Light = LightLevel.Bright; break;
                            case "shadowy": o.Light = LightLevel.Shadowy; break;
                            case "dark": o.Light = LightLevel.Dark; break;
                            default: error = "light must be bright, shadowy or dark"; return null;
                        }
                        break;
                    case "info":
                        switch (val.ToLowerInvariant())
                        {
                            case "open": o.Info = InfoMode.Open; break;
                            case "sight": o.Info = InfoMode.Sight; break;
                            case "fair": o.Info = InfoMode.Fair; break;
                            case "pair": o.Info = InfoMode.Pair; break;
                            default: error = "info must be open, sight, fair or pair"; return null;
                        }
                        break;
                    case "probe":
                        switch (val.ToLowerInvariant())
                        {
                            case "on": o.Probe = true; break;
                            case "off": o.Probe = false; break;
                            default: error = "probe must be on or off"; return null;
                        }
                        break;
                    case "aispeed":
                        if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float sp) || !GameSettings.IsAiTurnSpeedChoice(sp))
                        { error = "aiSpeed must be 1, 1.5, 2, 3 or 4"; return null; }
                        o.AiSpeed = sp;
                        break;
                    default:
                        error = "unknown option '" + key + "'";
                        return null;
                }
            }
            if (o.Info == InfoMode.Pair && o.Group == GroupMode.Pair)
            {
                error = "info=pair and group=pair cannot be combined: a difference would have two causes";
                return null;
            }
            return o;
        }

        public override string ToString()
            => "mode=" + Mode + (MaxRounds.HasValue ? ";maxRounds=" + MaxRounds : "") + ";repeat=" + Repeat
               + (Sweep > 0 ? ";sweep=" + Sweep : "") + (RecordDice ? ";record=dice" : "") + (Keep ? ";keep" : "")
               + (WallCapSet ? ";wallCap=" + WallCapSeconds.ToString(CultureInfo.InvariantCulture) : "")
               + (Difficulty.HasValue ? ";difficulty=" + Difficulty.Value.ToString().ToLowerInvariant() : "")
               + (AiSpeed != 1f ? ";aiSpeed=" + AiSpeed.ToString(CultureInfo.InvariantCulture) : "")
               + (Group != GroupMode.Off ? ";group=" + Group.ToString().ToLowerInvariant() : "")
               + (Playback.HasValue ? ";playback=" + Playback.Value.ToString().ToLowerInvariant() : "")
               + (Awareness != AwarenessMode.All ? ";awareness=" + Awareness.ToString().ToLowerInvariant() : "")
               + (Light != LightLevel.Bright ? ";light=" + Light.ToString().ToLowerInvariant() : "")
               + (Info != InfoMode.Open ? ";info=" + Info.ToString().ToLowerInvariant() : "")
               + (Probe ? ";probe=on" : "")
               + (Legs.HasValue ? ";legs=" + Legs : "")
               + (PostFight != PostFightMode.Windows ? ";postfight=policy" : "")
               + (Multiclass != null ? ";multiclass=" + Multiclass : "")
               + (FullBreaks ? ";break=full" : "")
               + (Carry.HasValue ? ";carry=" + Carry.Value.ToString().ToLowerInvariant() : "");

        /// <summary>The playback a job runs with: the playback= option, else timed in watch mode and instant otherwise.</summary>
        public PlaybackMode PlaybackFor(string mode) => Playback ?? (mode == "watch" ? PlaybackMode.Timed : PlaybackMode.Instant);
    }

    /// <summary>
    /// The harness's battle-start awareness option (RunOptions.Awareness, ScenarioBuilder.Awareness; combat basics step
    /// 22b): All makes every combatant aware with no dice (ScenarioHooks.AwarenessOverride answers them all); Rule applies
    /// EncounterAwareness.Decide (the hook answers null).
    /// </summary>
    public enum AwarenessMode
    {
        All,
        Rule,
    }

    /// <summary>The harness's information option (RunOptions.Info; batch 17 step 15b): the settings of InformationMode, or a pair.</summary>
    public enum InfoMode
    {
        Open,
        Sight,
        Fair,
        /// <summary>Two reps per (scenario, seed): rep 1 open, rep 2 fair, compared.</summary>
        Pair,
    }

    /// <summary>What answers after a campaign's fights (RunOptions.PostFight; gameplay loop step 5).</summary>
    public enum PostFightMode
    {
        Windows,
        Policy,
    }

    /// <summary>The harness's grouping option (RunOptions.Group, ScenarioBuilder.Grouping; grouped AI turns step 9).</summary>
    public enum GroupMode
    {
        Off,
        On,
        /// <summary>Two reps per (scenario, seed): rep 1 off, rep 2 on, compared.</summary>
        Pair,
    }

    /// <summary>The result of one job, as written to summary.json.</summary>
    public sealed class JobResult
    {
        public string Id;
        public int Seed;
        public int Rep;
        public Outcome Outcome;
        public string Reason;
        public Verdict Verdict;
        public string Hash;
        public string Path;
        public int Rounds;
        public int Events;
        public float WallSec;
        public int Frames;
        public int FocusedFrames;
        public int UnfocusedFrames;
        public int FirstDiffSeq;
        public string RepeatCheck;
        /// <summary>"off" or "on": GameSettings.groupAiTurns during the job (grouped AI turns step 9); null when off and unpaired.</summary>
        public string Grouping;
        /// <summary>"open", "sight" or "fair": what the AI knew during the job (batch 17 step 15b); null when open and unpaired.</summary>
        public string Information;
        /// <summary>The AI actions aimed at a foe their actor did not know of (UnknownTargets); one fails the job. Outside the trace hash.</summary>
        public int UnknownTargetCount;
        public List<string> UnknownTargetLines = new List<string>();
        /// <summary>The log lines of a fair job that name an unseen creature (ScenarioTrace.NamesLeft). A report, never a verdict; outside the trace hash.</summary>
        public Dictionary<string, int> NamesLeft;
        /// <summary>The job's recorded groups (CombatPresentation.GroupLog), or 0 with grouping off.</summary>
        public int Groups;
        /// <summary>
        /// The scenario's group expectations (ScenarioBuilder.ExpectGroups), checked by the runner on a grouping-on job
        /// against the in-memory group record: "pass", or "fail: ..." per failed expectation; null when none ran. Never a
        /// trace event, so the hash cannot depend on it.
        /// </summary>
        public string GroupCheck;
        /// <summary>
        /// The pair's presentation check (group=pair, rep 2 against rep 1): "same" when the log channel and every token's
        /// keyframe sequence of presentation.jsonl are equal (scale compared at rest, since the size tween runs on wall
        /// time), "differs: ..." otherwise; null for an unpaired job or rep 1.
        /// </summary>
        public string PresentationCheck;
        /// <summary>
        /// The S3 fallbacks the job took (grouped AI turns step 10, CombatPresentation.CatchUpFallbacks): the CatchUp-class
        /// CombatUI methods called while the presentation held or was behind, each unexpected. A warning, never a verdict
        /// change and never a trace event; summary.json counts them over the run.
        /// </summary>
        public List<string> PresentationFallbacks = new List<string>();
        public List<string> Violations = new List<string>();
        public List<string> Expectations = new List<string>();
        public List<string> Notes = new List<string>();
        /// <summary>Per-job soak record (scenarios tagged "soak"; SoakStats), or null.</summary>
        public JsonObj Soak;
        /// <summary>What GenerateActors produced for this job, or null.</summary>
        public JsonObj Generated;
        /// <summary>
        /// The legal set's shadow record (batch 13 step 6, C8; global::ActionSetShadow): AI picks run outside the actor's
        /// legal set during this job. Outside the trace hash; 0 when there were none. Split since batch 14 step 10 (AI-080)
        /// into AI-run picks and probes (a scripted step's or fixture's pick, refused on purpose; ActionContext.IsProbe).
        /// </summary>
        public int ActionSetTotal;
        public int ActionSetAiRun;
        public int ActionSetProbe;
        public Dictionary<string, int> ActionSetCounts;
        public Dictionary<string, int> ActionSetAiRunCounts;
        public List<string> ActionSetLines;
        public List<string> ActionSetAiRunLines;
        /// <summary>
        /// The AI decision time of this job (batch 14 step 1, global::AiDecisionTimer): {turns, p50, p95, max, over50,
        /// warmup} in milliseconds and the time per bucket, or null when no AI turn ran. Outside the trace hash.
        /// </summary>
        public JsonObj AiTiming;
        /// <summary>The job's AI turns for ai-timing.tsv and the run's timing summary (not serialized per job).</summary>
        internal List<SoakStats.TimingRow> AiTurns;
        /// <summary>A soak job's rounds for foe-squares.tsv (FoeSquareCount; not serialized per job), or null.</summary>
        internal List<FoeSquareCount.RoundRow> FoeSquares;
        /// <summary>The job's decision time charged to no open turn (AiDecisionTimer.OutsideMs summed over the buckets).</summary>
        internal double AiOutsideMs;
        /// <summary>
        /// The job's decision trace (batch 14 step 1, global::AiDecisionTrace): {turns, counts per "site: verdict", the
        /// collapsed lines of the ring's last turns}, or null when no AI turn was traced. Outside the trace hash.
        /// </summary>
        public JsonObj AiTrace;
        /// <summary>The job's leg record when it is one of a campaign's (gameplay loop step 4), or null. Outside the trace hash.</summary>
        internal LegRecord Leg;

        public JsonObj ToJson()
        {
            var o = new JsonObj();
            o.Set("id", Id).Set("seed", Seed).Set("rep", Rep).Set("verdict", Verdict).Set("outcome", Outcome).Set("reason", Reason)
             .Set("rounds", Rounds).Set("events", Events).Set("hash", Hash).Set("path", Path).Set("wallSec", WallSec)
             .Set("frames", Frames).Set("fps", WallSec > 0f ? Frames / WallSec : 0f)
             .Set("editorFocusedFrames", FocusedFrames).Set("editorUnfocusedFrames", UnfocusedFrames);
            if (RepeatCheck != null)
                o.Set("repeat", RepeatCheck).Set("firstDiffSeq", FirstDiffSeq);
            if (Grouping != null)
                o.Set("grouping", Grouping).Set("groups", Groups);
            if (Information != null)
                o.Set("information", Information);
            if (UnknownTargetCount > 0)
                o.Set("unknownTargets", UnknownTargetCount).Set("unknownTargetLines", UnknownTargetLines);
            if (GroupCheck != null)
                o.Set("groupCheck", GroupCheck);
            if (PresentationCheck != null)
                o.Set("presentationCheck", PresentationCheck);
            if (PresentationFallbacks.Count > 0)
                o.Set("presentationFallbacks", PresentationFallbacks);
            o.Set("expectations", Expectations).Set("violations", Violations);
            if (Notes.Count > 0)
                o.Set("notes", Notes);
            if (Generated != null)
                o.Set("generated", Generated);
            if (Soak != null)
                o.Set("soak", Soak.Set("wallSec", WallSec));
            if (ActionSetTotal > 0)
            {
                var counts = new JsonObj();
                foreach (KeyValuePair<string, int> kv in ActionSetCounts)
                    counts.Set(kv.Key, kv.Value);
                var aiRunCounts = new JsonObj();
                if (ActionSetAiRunCounts != null)
                    foreach (KeyValuePair<string, int> kv in ActionSetAiRunCounts)
                        aiRunCounts.Set(kv.Key, kv.Value);
                o.Set("actionSet", new JsonObj().Set("total", ActionSetTotal).Set("aiRun", ActionSetAiRun).Set("probe", ActionSetProbe)
                    .Set("distinct", ActionSetCounts.Count).Set("counts", counts).Set("aiRunCounts", aiRunCounts).Set("lines", ActionSetLines)
                    .Set("aiRunLines", ActionSetAiRunLines ?? new List<string>()));
            }
            if (AiTiming != null)
                o.Set("aiTiming", AiTiming);
            if (AiTrace != null)
                o.Set("aiTrace", AiTrace);
            if (Leg != null)
                o.Set("leg", Leg.ToJson());
            return o;
        }
    }

    /// <summary>One (scenario, seed, repetition) run and its live state.</summary>
    internal sealed class ScenarioJob
    {
        public ScenarioDef Def;
        public int Seed;
        public int Rep;
        public int Index;
        public int MaxRounds;
        public float WallCapSeconds;
        public RunOptions Options;
        /// <summary>The job's repetitions of its (scenario, seed): the repeat= option, or 2 under group=pair.</summary>
        public int Reps = 1;
        /// <summary>The job's grouping (grouped AI turns step 9): the scenario's pin, else the group= option; pair: rep 2 on.</summary>
        public bool GroupOn;
        /// <summary>True when this job is one rep of a group=pair (rep 1 off, rep 2 on).</summary>
        public bool Paired;
        /// <summary>What the AI knows in this job (batch 17 step 15b): the scenario's pin, else the info= option; pair: rep 2 fair.</summary>
        public InformationMode Information;
        /// <summary>True when this job is one rep of an info=pair (rep 1 open, rep 2 fair).</summary>
        public bool InfoPaired;
        /// <summary>The job's AI difficulty: the scenario's pin, else the run's difficulty= option, else Normal (batch 14 step 4).</summary>
        public AIService.AIDifficultyLevel Difficulty => Def?.AiDifficulty ?? Options?.Difficulty ?? AIService.AIDifficultyLevel.Normal;
        public ScenarioRunner Runner;
        /// <summary>The campaign this job is a leg of (gameplay loop step 4), its leg and that leg's record; null for every other job.</summary>
        public CampaignRun Campaign;
        public CampaignLeg Leg;
        public LegRecord LegRecord;
        /// <summary>Who answers after the job's fight (ScenarioHooks.PostFightDecider; gameplay loop step 5).</summary>
        public HarnessPostFightDecider PostFight;
        /// <summary>The next leg is in the list: the party, the stash and the gold stay, and the cleanup leaves the world alone.</summary>
        public bool CampaignGoesOn;
        /// <summary>A later leg: the party is there already.</summary>
        public bool PartyCarriedOver => Campaign != null && Leg.Number > 1;
        /// <summary>The seed of the job's dice: its own, or its leg's.</summary>
        public int DiceSeed => Campaign != null ? Leg.Seed : Seed;
        /// <summary>The recorded result (<see cref="ResultRecorded"/>).</summary>
        public JobResult Result;
        public GameManager Gm;
        public ScenarioContext Ctx;
        public ScenarioTrace Trace;
        public ScenarioChecks Checks;
        public int InitiativeCount;
        public bool Started;
        public bool CombatOverSeen;
        public bool Halting;
        public Outcome Outcome;
        public string OutcomeReason;
        public string OutcomeDiag;
        public bool ResultRecorded;
        public bool HaltRequested;
        public int StartFrame;
        public float StartRealtime;
        public int PauseCount;
        public int ErrorPauses;
        public bool RunnerFailed;
        public int FocusedFrames;
        public int UnfocusedFrames;
        /// <summary>The Ui actor whose turn is being driven, or null (ScenarioSteps.cs).</summary>
        public UiTurnDriver Ui;
        public readonly Dictionary<CharacterController, ActorSpec> SpecOf = new Dictionary<CharacterController, ActorSpec>();
        public readonly List<Waiver> Waivers = new List<Waiver>();
        public readonly List<KeyValuePair<Expectation, ExpectResult>> ExpectationResults = new List<KeyValuePair<Expectation, ExpectResult>>();
        public readonly List<string> Notes = new List<string>();
        public int Unwaived;
        public int Waived;
        public int HookErrorViolations;
        /// <summary>The definition's GenerateActors result for this job (Def is then a per-job copy), or null.</summary>
        public GeneratedActors Generated;
        /// <summary>
        /// A soak job's consumable uses held by each Enemy-team actor at the start (SoakStats.ItemUsesHeld, by actor key), for
        /// the npcItemUses column (batch 15 step 1); null for other jobs. Read from the live game, never traced.
        /// </summary>
        public Dictionary<string, int> SoakItemUsesAtStart;
        /// <summary>Stray combat-log lines destroyed during this job by the leak sweep (a leak like the fixed UI-001).</summary>
        public int LogLeakSwept;
        /// <summary>The last out-of-bound combat-log panel state the sweep recorded this job: {pool holders, line objects}, or null.</summary>
        public int[] LogPanelOver;
        /// <summary>Sweeps that found a leak before the trace was written. Emitted as 'log-leak' events after the verdict event, so no other event's seq moves.</summary>
        public readonly List<LogLeakFind> LogLeakFinds = new List<LogLeakFind>();
        /// <summary>
        /// The first job of this Play session whose AI turns ran decision code (JIT and first-use costs): its AI decision time is
        /// warm-up. Set by RecordAiTiming at the job's end (a job that ends before any AI turn passes the warm-up on).
        /// </summary>
        public bool WarmUp;

        public bool Decided => Outcome != Outcome.None;

        /// <summary>One sweep that found a combat-log leak: frames since the job started, round, which sweep, root lines destroyed, and the panel's pool holders and line objects when they were out of bounds (else -1).</summary>
        public sealed class LogLeakFind
        {
            public int AtF, AtR, Destroyed, Holders = -1, Lines = -1;
            public string When;
        }

        /// <summary>Ends the job with <paramref name="outcome"/>; the trace stops recording game events. haltNow halts combat inside the current callback (safe only where TurnService returns right after, e.g. a TurnStarted handler).</summary>
        public void Decide(Outcome outcome, string reason, bool haltNow, string diag = null)
        {
            if (Decided)
                return;
            Outcome = outcome;
            OutcomeReason = reason;
            OutcomeDiag = diag;
            if (Trace != null)
            {
                TraceEvent ev = Trace.Emit("decision").Set("outcome", outcome).Set("reason", reason);
                if (diag != null)
                    ev.Set("diag", diag); // timing-dependent detail; left out of the trace hash
                Trace.Closed = true;
            }
            if (Campaign != null)
            {
                // The game rolls the treasure right after a victory's phase change: a leg's loot does not depend on how many
                // dice its fight used, and an error of that code counts as one between two fights.
                Random.InitState(unchecked(DiceSeed * 7919 + 31));
                Runner?.WatchBetweenFights(this);
            }
            HaltRequested = true;
            if (haltNow && Gm != null && Started)
            {
                Halting = true;
                ScenarioRunner.HaltCaughtUp(Gm, outcome.ToString());
            }
        }

        public void AddViolation(string inv, string detail, string actorKey)
        {
            Waiver match = null;
            if (inv != ScenarioChecks.HookError)
            {
                foreach (Waiver w in Waivers)
                {
                    if (w.Matches(inv, detail))
                    {
                        match = w;
                        break;
                    }
                }
            }

            if (inv == ScenarioChecks.HookError)
                HookErrorViolations++;
            else if (match != null)
                Waived++;
            else
                Unwaived++;

            if (match != null)
                Runner?.CountWaiverHit(match, Def);

            Trace?.Emit("violation").Set("inv", inv).Set("detail", detail).Set("actor", actorKey).Set("waivedBy", match != null ? match.IssueId : null);
        }

        public bool IsFeared(CharacterController a)
            => a.HasCondition(CombatConditionType.Frightened) || a.HasCondition(CombatConditionType.Panicked) || a.HasCondition(CombatConditionType.Turned);

        /// <summary>"ui", "ai", "scripted" or "idle": who decides this turn.</summary>
        public string ControllerLabel(CharacterController a)
        {
            if (a.IsControllable)
                return "ui";
            if (!SpecOf.TryGetValue(a, out ActorSpec spec))
                return "ai";
            if ((spec.Control == Control.Scripted || spec.Control == Control.Idle) && IsFeared(a))
                return "ai";
            // The same test as GetScriptedTurn: no typed turn and no non-null coroutine script.
            if (spec.Control == Control.Scripted && Def.AiWhenUnscripted.Contains(spec.Key)
                && Def.FindTurn(spec.Key, ScriptRound) == null
                && !(Def.Scripts.TryGetValue(spec.Key, out Func<ScenarioContext, CharacterController, IEnumerator> script) && script != null))
                return "ai";
            return spec.Control.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// Adopts <paramref name="c"/>, a creature the game brought into the fight (a summon), as the Adopted actor
        /// <paramref name="key"/> (ScenarioContext.Adopt, grouped AI turns step 4): the context and SpecOf know it, its
        /// control is set (Ui: controllable, the PC turn path; Scripted or Idle: the NPC turn path and its typed steps), and
        /// the trace and the checks register it under the key with an actor line. False when the key is no Adopted actor,
        /// it or the creature is taken, or the trace already named the creature otherwise (adopt it right after the spawn).
        /// </summary>
        internal bool AdoptActor(string key, CharacterController c)
        {
            ActorSpec spec = Def != null ? Def.Find(key) : null;
            if (c == null || spec == null || spec.Source == null || !spec.Source.IsAdopted)
                return false;
            if (Ctx.Actors.ContainsKey(key) || SpecOf.ContainsKey(c))
                return false;
            string known = Trace != null ? Trace.TryKeyOf(c) : null;
            if (known != null && known != key)
                return false;
            Ctx.Actors[key] = c;
            SpecOf[c] = spec;
            c.ConfigureTeamControl(spec.Team, spec.Control == Control.Ui);
            if (Trace != null)
            {
                Trace.RegisterActor(key, c);
                Trace.EmitActor(key, c, spec);
            }
            Checks?.RegisterActor(c);
            return true;
        }

        /// <summary>
        /// The trace's turn end (before its turn_end event): a Ui step still in flight when the game ends the Ui actor's
        /// turn (an AoO drops the hero mid-maneuver, say) is emitted here, at rules time, and the rest dropped. Before
        /// grouped AI turns step 9 the driver's next tick emitted it, so its place among the next turn's events depended on
        /// how many frames the turn hand-off took (a group's one-frame waits put the next actor's first step ahead of it).
        /// </summary>
        public void OnTurnEnded(CharacterController a)
        {
            if (Ui != null && !Ui.Done && Ui.Actor == a)
                Ui.TurnLeft(Gm);
        }

        /// <summary>
        /// The steps after a Delay step that delayed (combat basics step 15), per actor: they run on its delayed turn
        /// (<see cref="TakeTurnSteps"/>); a lost delay drops them.
        /// </summary>
        private readonly Dictionary<CharacterController, List<Step>> _delayedSteps = new Dictionary<CharacterController, List<Step>>();

        /// <summary>Keeps <paramref name="steps"/> for <paramref name="a"/>'s delayed turn (a Delay step delayed; combat basics step 15).</summary>
        internal void SetDelayedSteps(CharacterController a, List<Step> steps)
        {
            if (a != null)
                _delayedSteps[a] = steps ?? new List<Step>();
        }

        /// <summary>
        /// The typed steps of <paramref name="a"/>'s turn starting now: on a delayed turn the steps its Delay step left
        /// (combat basics step 15), else its script for the round (the kept steps of a lost delay are dropped, emitted as
        /// such); null when it has neither.
        /// </summary>
        private List<Step> TakeTurnSteps(CharacterController a, ActorSpec spec, string path)
        {
            if (_delayedSteps.TryGetValue(a, out List<Step> kept))
            {
                _delayedSteps.Remove(a);
                if (Gm != null && Gm.CurrentTurnIsDelayed)
                    return kept;
                ScriptedSteps.DropRest(this, a, path, kept, 0, "the delayed action was lost (its own count came first)");
            }
            return Def.FindTurn(spec.Key, ScriptRound)?.Steps;
        }

        /// <summary>
        /// The turn-script number of the current round: the round, or <see cref="ScenarioBuilder.SurpriseRound"/> in the
        /// surprise round (round 0, combat basics step 22c), whose own script falls back to a round-0 ("every round") one.
        /// </summary>
        private int ScriptRound => Gm == null ? 0 : Gm.IsSurpriseRound ? ScenarioBuilder.SurpriseRound : Gm.CurrentRound;

        public void OnTurnStarted(CharacterController a, string controller)
        {
            if (controller != "ui")
                return;
            // The Ui driver runs the actor's typed steps for this round through the PC callbacks, from the next
            // frame, and presses End Turn when they run out (at once when there are none).
            List<Step> steps = null;
            if (SpecOf.TryGetValue(a, out ActorSpec spec))
                steps = TakeTurnSteps(a, spec, "ui");
            // The game can end a Ui turn inside a step (an actor incapacitated while standing up, say); the old
            // driver then has not seen its turn pass yet, so flush it before the next one starts.
            if (Ui != null && !Ui.Done)
                Ui.Abandon("turn passed");
            Ui = new UiTurnDriver(this, a, steps);
        }

        /// <summary>
        /// ScenarioHooks.ScriptedTurn provider: null lets the AI run the turn. For a Scripted actor: its typed steps
        /// for the round, else its coroutine script, else an empty turn (the AI for AiWhenUnscripted actors).
        /// </summary>
        public IEnumerator GetScriptedTurn(CharacterController actor)
        {
            if (Decided || actor == null || !SpecOf.TryGetValue(actor, out ActorSpec spec))
                return null;
            if (spec.Control != Control.Scripted && spec.Control != Control.Idle)
                return null;
            // Fear compulsions stay with the AI (the hook sits after the confused, charmed and fascinated gates only).
            if (IsFeared(actor))
            {
                // A fear that began while it delayed decides its delayed turn (combat basics step 15 review): the steps its
                // Delay step kept are dropped as such, not later as a lost delay.
                if (Gm != null && Gm.CurrentTurnIsDelayed && _delayedSteps.TryGetValue(actor, out List<Step> kept))
                {
                    _delayedSteps.Remove(actor);
                    ScriptedSteps.DropRest(this, actor, "ai", kept, 0, "a fear compulsion decides the delayed turn (the AI runs the flight)");
                }
                return null;
            }
            if (spec.Control == Control.Idle)
                return EmptyTurn();
            List<Step> turnSteps = TakeTurnSteps(actor, spec, "ai");
            if (turnSteps != null)
                return ScriptedSteps.RunAi(this, actor, turnSteps);
            if (Def.Scripts.TryGetValue(spec.Key, out Func<ScenarioContext, CharacterController, IEnumerator> script) && script != null)
                return script(Ctx, actor) ?? EmptyTurn();
            if (Def.AiWhenUnscripted.Contains(spec.Key))
                return null;
            return EmptyTurn();
        }

        private static IEnumerator EmptyTurn()
        {
            yield break;
        }
    }

    /// <summary>
    /// Runs scenario jobs in Play mode on its own DontDestroyOnLoad object (never on GameManager, whose coroutines
    /// the game and the halt stop, CORE-013). For each job: preflight, boot (once), reset and clean check, seed,
    /// spawn, control, hooks, start, monitor, finalize, cleanup. Results go to Logs/Scenarios/&lt;runId&gt;/.
    /// Drive it through <see cref="ScenarioHarness"/>.
    /// </summary>
    public sealed class ScenarioRunner : MonoBehaviour
    {
        public enum RunState { Idle, Running, Done, Interrupted }

        /// <summary>The bonus key of the scenarios' save tweaks (Bonuses.Set("scenario:save-tweak", AllSaves, ...)).</summary>
        internal const string SaveTweakKey = "scenario:save-tweak";

        /// <summary>True when <paramref name="c"/> carries a scenario save tweak of 20 or more either way (the save fallback).</summary>
        private static bool HasDecidingSaveTweak(CharacterController c)
            => c != null && c.Stats != null && Math.Abs(c.Stats.Bonuses.OwnerValue(SaveTweakKey, BonusTarget.AllSaves)) >= 20;

        internal static ScenarioRunner Instance;
        /// <summary>Jobs that started a fight in this domain (this Play session); the static-suite runner warns when it runs after them (docs/TESTING.md 2.6).</summary>
        internal static int JobsStartedThisDomain;
        /// <summary>A job of this domain (this Play session) has recorded an AI turn, so the warm-up job is taken.</summary>
        private static bool _aiWarmUpTaken;
        /// <summary>Raised once when a run finishes normally (after its summary is written; not on an interruption).</summary>
        internal static event Action<ScenarioRunner> RunEnded;
        internal static bool SessionDirty;
        internal static string DirtyReason;
        private static bool _booted;
        private static Dictionary<string, int> _baselineSubs;

        public const int PhaseFrameTimeout = 600;
        /// <summary>Frames between combat-log leak sweeps while a job runs (a safety net since UI-001 was fixed).</summary>
        public const int LogLeakSweepFrames = 30;
        public static readonly string[] DefaultParty = { "Fighter", "Rogue", "Cleric", "Wizard" };

        internal RunState State = RunState.Idle;
        /// <summary>Run-level warnings for the summary (for example a combat-log leak the sweep had to clean up).</summary>
        internal readonly List<string> RunWarnings = new List<string>();
        internal string RunId;
        internal string RunDir;
        internal string Filter;
        internal string SeedsText;
        internal RunOptions Options;
        internal readonly List<ScenarioJob> Jobs = new List<ScenarioJob>();
        internal readonly List<JobResult> Results = new List<JobResult>();
        internal ScenarioJob Current;
        internal int JobIndex;
        internal bool AbortRequested;
        internal string AbortReason;
        internal string SummaryJson;
        internal string RunVerdict;
        internal string SummaryError;
        internal string InterruptReason;
        internal List<string> LoadErrors = new List<string>();
        private int _lastErrorFrame = -10;
        private readonly Dictionary<string, int> _waiverHits = new Dictionary<string, int>();
        private readonly Dictionary<string, List<string>> _firstRepLines = new Dictionary<string, List<string>>();
        private readonly Dictionary<string, string> _firstRepHash = new Dictionary<string, string>();
        private float _lastStatusWrite = -10f;
        private float _runStartRealtime;

        // Per-job restore state
        private readonly List<KeyValuePair<CharacterController, (CharacterTeam team, bool controllable, DND35.AI.AIProfile profile)>> _savedControl =
            new List<KeyValuePair<CharacterController, (CharacterTeam, bool, DND35.AI.AIProfile)>>();
        private readonly List<Object> _createdProfiles = new List<Object>();
        private Random.State _savedRandom;
        private bool _randomSaved;
        private HPCalculationMode _savedHpMode;
        private bool _hpModeSaved;
        private float _savedAiSpeed;
        private bool _aiSpeedSaved;
        private bool _savedGroupAiTurns;
        private InformationMode _savedInformation;
        private bool _informationSaved;
        private PlaybackMode _savedPlayback;
        private bool _groupingSaved;
        private readonly Dictionary<string, List<string>> _firstRepPresentation = new Dictionary<string, List<string>>();
        private AIService _difficultyService;
        private AIService.AIDifficultyLevel? _savedDifficultyOverride;
        private Application.LogCallback _logHandler;
        /// <summary>The leg that the errors between two fights are counted for (<see cref="WatchBetweenFights"/>), or null while a fight runs.</summary>
        private ScenarioJob _watched;
        private readonly Dictionary<string, List<string>> _firstRepLegs = new Dictionary<string, List<string>>();

        /// <summary>True while a run is going (StaticSuiteRunner refuses to start then: it would clear the hooks mid-job).</summary>
        internal static bool IsRunActive => Instance != null && Instance.State == RunState.Running;

        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string ScenariosDir => Path.Combine(ProjectRoot, "Logs", "Scenarios");

        // ── Start ───────────────────────────────────────────────────────

        /// <summary>The scenarios of the filter that info=pair left out (ScenarioHarness.StartDefs); null without a pair.</summary>
        internal List<string> LeftOutOfPair;

        /// <summary>Whether info=pair can compare <paramref name="def"/>: no AI chooses in it, and it pins neither its information nor a grouping pair.</summary>
        internal static bool CanPairInformation(ScenarioDef def) => def.EveryActorScripted && def.Campaign == null && !def.Information.HasValue && def.Grouping != GroupMode.Pair;

        /// <summary>What the AI knows in rep <paramref name="rep"/> of <paramref name="def"/>: the scenario's pin, else the option.</summary>
        internal static InformationMode InformationFor(ScenarioDef def, InfoMode option, int rep)
        {
            if (def.Information.HasValue)
                return def.Information.Value;
            switch (option)
            {
                case InfoMode.Sight: return InformationMode.Sight;
                case InfoMode.Fair: return InformationMode.Fair;
                case InfoMode.Pair: return rep > 1 ? InformationMode.Fair : InformationMode.Open;
                default: return InformationMode.Open;
            }
        }

        internal void Begin(List<ScenarioDef> defs, List<int> seeds, RunOptions options, string filter, string seedsText, List<string> loadErrors = null)
        {
            Instance = this;
            if (loadErrors != null)
                LoadErrors.AddRange(loadErrors);
            Options = options;
            Filter = filter;
            SeedsText = seedsText;
            RunId = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            RunDir = Path.Combine(ScenariosDir, RunId);
            int suffix = 1;
            while (Directory.Exists(RunDir))
                RunDir = Path.Combine(ScenariosDir, RunId + "-" + (++suffix));
            RunId = Path.GetFileName(RunDir);
            Directory.CreateDirectory(RunDir);

            int index = 0;
            foreach (ScenarioDef def in defs)
            {
                // Grouping (grouped AI turns step 9): the scenario's pin, else the run's group= option. A pair is two reps,
                // rep 1 off and rep 2 on, compared by RepeatCheck and PresentationCheck.
                GroupMode group = def.Grouping ?? options.Group;
                bool pair = group == GroupMode.Pair;
                bool infoPair = options.Info == InfoMode.Pair && CanPairInformation(def);
                int reps = pair || infoPair ? Math.Max(2, options.Repeat) : options.Repeat;
                foreach (int seed in seeds)
                    for (int rep = 1; rep <= reps; rep++)
                    {
                        var job = new ScenarioJob
                        {
                            Def = def,
                            Seed = seed,
                            Rep = rep,
                            Reps = reps,
                            Paired = pair,
                            GroupOn = pair ? rep > 1 : group == GroupMode.On,
                            InfoPaired = infoPair,
                            Information = InformationFor(def, options.Info, rep),
                            Index = index++,
                            MaxRounds = options.MaxRounds ?? def.MaxRounds,
                            WallCapSeconds = options.WallCapSet
                                ? options.WallCapSeconds
                                : (def.WallCapSeconds ?? options.WallCapSeconds)
                                  * (options.Mode == "fine" ? RunOptions.FineWallCapFactor : 1f),
                            Options = options,
                            Runner = this
                        };
                        if (def.Campaign != null)
                        {
                            var campaign = new CampaignRun(def, seed, rep, options.Legs, options.FullBreaks, options.Carry);
                            campaign.Enter(job, campaign.NextLeg(null, def.Campaign.StartLevel));
                        }
                        Jobs.Add(job);
                    }
            }

            State = RunState.Running;
            if (options.Probe)
            {
                global::TruthProbe.Start();
                DND35.AI.Knowledge.FrameCheck.Start();
            }
            else
            {
                global::TruthProbe.Stop();
                DND35.AI.Knowledge.FrameCheck.Stop();
            }
            _runStartRealtime = Time.realtimeSinceStartup;
            EditorApplication.update -= EditorTick;
            EditorApplication.update += EditorTick;
            Application.logMessageReceived -= OnAnyLog;
            Application.logMessageReceived += OnAnyLog;
            WriteStatus(true);
            // RunAll yields before any game work, so the MCP call that starts the run only schedules it.
            StartCoroutine(RunAll());
        }

        /// <summary>Remembers the frame of the last error, assert or exception (a pause right after one is Error Pause).</summary>
        private void OnAnyLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                _lastErrorFrame = Time.frameCount;
        }

        /// <summary>Counts frames with and without editor focus (an unfocused editor may be throttled).</summary>
        private void Update()
        {
            ScenarioJob job = Current;
            if (job == null)
                return;
            if (UnityEditorInternal.InternalEditorUtility.isApplicationActive)
                job.FocusedFrames++;
            else
                job.UnfocusedFrames++;
        }

        /// <summary>
        /// Runs when Play mode ends, when the object is destroyed, and before a domain reload (a recompile while
        /// playing). The coroutine dies with any of these, so a live run is written out as interrupted here.
        /// </summary>
        private void OnDisable()
        {
            EditorApplication.update -= EditorTick;
            Application.logMessageReceived -= OnAnyLog;
            if (State == RunState.Running)
                MarkInterrupted(Application.isPlaying ? "runner disabled (script reload or object destroyed)" : "Play mode ended");
        }

        private void OnApplicationQuit()
        {
            if (State == RunState.Running)
                MarkInterrupted("Play mode ended");
        }

        private void OnDestroy()
        {
            EditorApplication.update -= EditorTick;
            Application.logMessageReceived -= OnAnyLog;
            if (Instance == this && State == RunState.Running)
                Instance = null;
        }

        /// <summary>
        /// Writes a live run out as interrupted now (summary, soak rows and status) instead of in OnApplicationQuit,
        /// which runs after EditorApplication's ExitingPlayMode: the batch driver merges the rows right away.
        /// </summary>
        internal void InterruptNow(string reason)
        {
            if (State == RunState.Running)
                MarkInterrupted(reason);
        }

        private void MarkInterrupted(string reason)
        {
            State = RunState.Interrupted;
            InterruptReason = reason;
            if (Current != null && !Current.Decided)
                Current.Notes.Add("interrupted: " + reason);
            StopWatchingBetweenFights();
            foreach (CampaignRun campaign in StartedCampaigns())
                if (campaign.StopReason == null)
                    campaign.StopReason = campaign.Legs[campaign.Legs.Count - 1].StopReason = CampaignRun.Interrupted;
            try { ScenarioSessionGuard.CleanUp("ScenarioRunner interrupted"); } catch (Exception) { }
            try { WriteSummary(); } catch (Exception ex) { SummaryError = ex.Message; }
            WriteStatus(true);
        }

        /// <summary>Editor-side tick (runs while Play is paused): handles Error Pause and keeps frames coming while unfocused.</summary>
        private void EditorTick()
        {
            if (State != RunState.Running)
            {
                EditorApplication.update -= EditorTick;
                return;
            }

            if (EditorApplication.isPaused)
                HandlePause();
            if (!UnityEditorInternal.InternalEditorUtility.isApplicationActive)
                EditorApplication.QueuePlayerLoopUpdate();
        }

        internal void HandlePause()
        {
            ScenarioJob job = Current;
            if (job == null)
            {
                EditorApplication.isPaused = false;
                return;
            }
            // Console Error Pause stops Play on every logged error. Those errors are judged by the no-errors invariant
            // and its waivers, so a pause right after one is undone without counting; only other pauses count.
            if (Time.frameCount - _lastErrorFrame <= 1)
            {
                job.ErrorPauses++;
                if (job.ErrorPauses == 1)
                {
                    job.Notes.Add("Error Pause stopped Play after a logged error at frame " + Time.frameCount + "; unpaused (not counted)");
                    job.Trace?.Emit("watchdog").Set("kind", "error-pause");
                }
                EditorApplication.isPaused = false;
                return;
            }
            job.PauseCount++;
            if (job.PauseCount == 1)
            {
                job.Notes.Add("editor paused with no error just before it at frame " + Time.frameCount + "; unpaused once");
                job.Trace?.Emit("watchdog").Set("kind", "paused").Set("count", 1);
            }
            else
            {
                job.Decide(Outcome.Paused, "editor paused again (a human or debugger pause)", haltNow: false);
            }
            EditorApplication.isPaused = false;
        }

        internal void CountWaiverHit(Waiver w, ScenarioDef def)
        {
            string key = WaiverKey(w, def);
            _waiverHits.TryGetValue(key, out int n);
            _waiverHits[key] = n + 1;
        }

        private static string WaiverKey(Waiver w, ScenarioDef def)
            => KnownIssueWaivers.Global.Contains(w) ? "global " + w : def.Id + " " + w;

        // ── Run loop ────────────────────────────────────────────────────

        private IEnumerator RunAll()
        {
            // Nothing runs inside the MCP call that started the run: Unity runs a coroutine up to its first yield at once.
            yield return null;
            try
            {
                for (JobIndex = 0; JobIndex < Jobs.Count; JobIndex++)
                {
                    if (AbortRequested || State != RunState.Running)
                    {
                        if (State == RunState.Running && Jobs[JobIndex].PartyCarriedOver)
                            LeaveCampaign(Jobs[JobIndex]);
                        break;
                    }
                    ScenarioJob job = Jobs[JobIndex];
                    Current = job;

                    // Driven by hand so an exception in any phase ends this job (as Exception, with a result) instead of
                    // silently killing the coroutine and leaving the run at "running" for the rest of the Play session.
                    IEnumerator it = RunJob(job);
                    while (true)
                    {
                        object step;
                        try
                        {
                            if (!it.MoveNext())
                                break;
                            step = it.Current;
                        }
                        catch (Exception ex)
                        {
                            RecoverFromRunnerException(job, ex);
                            break;
                        }
                        yield return step;
                    }

                    Current = null;
                    WriteStatus(true);
                    if (SessionDirty && (job.Outcome == Outcome.Contaminated || job.RunnerFailed))
                        break;
                    if (job.Options.Keep)
                    {
                        if (Results.Count > 0)
                            Results[Results.Count - 1].Notes.Add("keep: the run stopped after this job and left the world as it was");
                        break;
                    }
                }

                if (!AbortRequested && Jobs.Count > 0 && !Options.Keep && State == RunState.Running)
                {
                    yield return null;
                    GameManager gm = GameManager.Instance;
                    string dirty;
                    try { dirty = gm != null ? CleanCheck(gm) : null; }
                    catch (Exception ex) { dirty = "clean check threw " + ex.GetType().Name + ": " + ex.Message; }
                    if (dirty != null)
                    {
                        SessionDirty = true;
                        DirtyReason = "after the last job: " + dirty;
                    }
                }
            }
            finally
            {
                Finish();
            }
        }

        /// <summary>Writes the summary and the final status once (not after an interruption, which wrote its own).</summary>
        private void Finish()
        {
            if (State != RunState.Running)
                return;
            Current = null;
            StopWatchingBetweenFights();
            try { WriteSummary(); }
            catch (Exception ex) { SummaryError = ex.GetType().Name + ": " + ex.Message; }
            global::TruthProbe.Stop(); // the record stays readable
            DND35.AI.Knowledge.FrameCheck.Stop();
            State = RunState.Done;
            WriteStatus(true);
            EditorApplication.update -= EditorTick;
            Application.logMessageReceived -= OnAnyLog;
            try { RunEnded?.Invoke(this); }
            catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] RunEnded handler: " + ex); }
        }

        /// <summary>An exception escaped a job phase: end the job as Exception with a result, clean up, and stop the run (the session is dirty).</summary>
        private void RecoverFromRunnerException(ScenarioJob job, Exception ex)
        {
            Debug.LogWarning("[ScenarioHarness] runner failed in " + job.Def.Id + " s" + job.Seed + ": " + ex);
            string reason = "runner: " + ex.GetType().Name + ": " + ex.Message;
            job.Notes.Add(reason);
            job.Decide(Outcome.Exception, reason, false);
            job.RunnerFailed = true;
            GameManager gm = job.Gm ?? GameManager.Instance;
            if (job.Started && gm != null)
            {
                job.Halting = true;
                try { HaltCaughtUp(gm, "runner-failed"); } catch (Exception hex) { job.Notes.Add("halt: " + hex.Message); }
            }
            if (!job.ResultRecorded)
                RecordResult(job, ErrorResult(job, reason));
            else if (job.Campaign != null)
            {
                // It came between two fights, after the leg's result.
                job.Result.Verdict = Verdict.Error;
                job.Result.Notes.Add(reason);
            }
            if (job.Campaign != null)
                job.LegRecord.StopReason = job.Campaign.StopReason = CampaignRun.Fault + ": " + reason;
            job.CampaignGoesOn = false;
            try { Cleanup(job, gm); } catch (Exception cex) { job.Notes.Add("cleanup: " + cex.Message); }
            SessionDirty = true;
            DirtyReason = job.Def.Id + " s" + job.Seed + ": " + reason;
        }

        /// <summary>A result for a job that has none (finalize or a runner phase threw); writes whatever trace exists.</summary>
        private JobResult ErrorResult(ScenarioJob job, string reason)
        {
            var r = new JobResult { Id = job.Def.Id, Seed = job.Seed, Rep = job.Rep, Outcome = job.Outcome, Reason = reason, Verdict = Verdict.Error };
            r.Notes.AddRange(job.Notes);
            if (job.Trace != null)
            {
                try
                {
                    string path = Path.Combine(RunDir, Slug(job.Def.Id) + "__s" + job.Seed + (job.Reps > 1 ? "__r" + job.Rep : "") + ".jsonl");
                    job.Trace.WriteJsonl(path);
                    r.Path = path.Replace('\\', '/');
                    WriteCastStages(job, Path.GetFileNameWithoutExtension(path), r.Notes);
                    WriteSpecialMarks(job, Path.GetFileNameWithoutExtension(path), r.Notes);
                    WritePresentation(Path.GetFileNameWithoutExtension(path), r.Notes);
                    r.Events = job.Trace.Events.Count;
                }
                catch (Exception ex)
                {
                    r.Notes.Add("trace write: " + ex.Message);
                }
            }
            else
            {
                // No trace, no sidecar: the presentation recording still ends with the job (Cleanup stops it again).
                global::PresentationTrace.Stop();
            }
            return r;
        }

        private void RecordResult(ScenarioJob job, JobResult result)
        {
            result.WallSec = Time.realtimeSinceStartup - job.StartRealtime;
            result.Frames = Time.frameCount - job.StartFrame;
            result.FocusedFrames = job.FocusedFrames;
            result.UnfocusedFrames = job.UnfocusedFrames;
            if (job.OutcomeDiag != null)
                result.Notes.Insert(0, "diag: " + job.OutcomeDiag);
            Results.Add(result);
            result.Leg = job.LegRecord;
            job.Result = result;
            job.ResultRecorded = true;
        }

        private IEnumerator RunJob(ScenarioJob job)
        {
            job.StartFrame = Time.frameCount;
            job.StartRealtime = Time.realtimeSinceStartup;
            GameManager gm = GameManager.Instance;
            job.Gm = gm;
            job.Ctx = new ScenarioContext { Def = job.Def, Seed = job.Seed, Rep = job.Rep, Gm = gm, Leg = job.Leg };
            if (job.Campaign != null)
            {
                job.Leg.Gm = gm;
                job.Campaign.Legs.Add(job.LegRecord);
            }
            job.Waivers.AddRange(job.Def.Waivers);
            job.Waivers.AddRange(KnownIssueWaivers.Global);

            // a. Preflight
            string pre = Preflight(gm);
            if (pre != null)
                job.Decide(pre.StartsWith("needsFresh", StringComparison.Ordinal) ? Outcome.Contaminated : Outcome.SetupFailed, "preflight: " + pre, false);

            // b. Boot, once per Play session
            if (!job.Decided && !_booted)
            {
                if (gm.WaitingForCharacterCreation)
                {
                    bool ok = TryRun(job, "boot", () =>
                    {
                        CharacterCreationData[] data = BuildCreationParty(job.Def, true);
                        if (gm.CharacterCreationUI == null || !gm.CharacterCreationUI.CompleteWithParty(data, "ScenarioHarness"))
                            throw new InvalidOperationException("CompleteWithParty refused the party");
                    });
                    int waited = 0;
                    while (ok && !gm.WaitingForEncounterSelection && waited < PhaseFrameTimeout)
                    {
                        waited++;
                        yield return null;
                    }
                    if (ok && !gm.WaitingForEncounterSelection)
                        job.Decide(Outcome.SetupFailed, "boot: encounter selection did not open within " + PhaseFrameTimeout + " frames (level-up UI?) " + gm.Harness_DumpState(), false);
                }
                if (!job.Decided)
                    _booted = true;
            }

            // c. Reset and clean check; a campaign's later leg takes the world as the game left it
            if (!job.Decided && job.PartyCarriedOver)
            {
                yield return null; // summons are destroyed at the end of the frame
                TryRun(job, "leg check", () => LegCheck(job, gm));
            }
            else if (!job.Decided)
            {
                string resetErr = null;
                TryRun(job, "reset", () => resetErr = gm.Harness_ResetWorld("job " + job.Def.Id + " s" + job.Seed));
                yield return null; // summons are destroyed at the end of the frame
                if (!job.Decided)
                {
                    string dirty;
                    try { dirty = resetErr != null ? "reset failed: " + resetErr : CleanCheck(gm); }
                    catch (Exception ex) { dirty = "clean check threw " + ex.GetType().Name + ": " + ex.Message; }
                    if (dirty != null)
                    {
                        SessionDirty = true;
                        DirtyReason = dirty;
                        job.Decide(Outcome.Contaminated, dirty, false);
                    }
                }
                if (!job.Decided && job.Campaign != null)
                    TryRun(job, "campaign start", () => gm.Harness_BeginCampaign(job.Campaign.Spec.KeepStartingStash, job.Campaign.Spec.Mode));
            }

            // d-g. Seed, spawn, control, hooks (the legal set's shadow record starts empty for each job)
            global::ActionSetShadow.Clear();
            global::UnknownTargets.Clear();
            global::ActionContext.ClearProbe();
            // The AI decision time and decision trace start empty too (batch 14 step 1; outside the trace hash).
            global::AiDecision.Reset();
            global::AiDecisionTimer.Reset();
            global::AiDecisionTrace.Clear();
            // The presentation trace (grouped AI turns step 8): the job's applied presentation events, for the unhashed
            // presentation.jsonl sidecar; nothing reaches the trace or its hash.
            global::PresentationTrace.Begin();
            if (!job.Decided)
                TryRun(job, "setup", () => Setup(job, gm));
            // The recording restarts after the setup (grouped AI turns step 9): what the setup shows (the log lines of a
            // reused pool slot's previous creature, say) depends on the job before, as the hashed trace's scope does not,
            // and a group=pair's two reps follow different jobs.
            if (!job.Decided)
                global::PresentationTrace.Begin();

            // h. Start (from this coroutine, never from an MCP call or a game callback, CORE-012)
            if (!job.Decided)
            {
                Random.InitState(unchecked(job.DiceSeed * 7919 + 17));
                job.Started = true;
                StopWatchingBetweenFights(); // from here the job's own handler counts
                JobsStartedThisDomain++;
                TryRun(job, "start", job.Campaign?.Days != null ? job.Campaign.Days.Begin : (Action)gm.Harness_StartCombat, Outcome.Exception);
            }

            // i. Monitor
            while (!job.Decided)
            {
                yield return null;
                if (AbortRequested)
                {
                    job.Decide(Outcome.Halted, "aborted: " + AbortReason, false);
                    break;
                }
                // A static-suite pass in this Play session clears the hooks and replaces the singletons mid-job.
                string contamination = Tests.Runner.StaticSuiteRunner.RanInPlayModeThisDomain ? "static suites ran during the job"
                    : ScenarioHooks.ScriptedTurn == null ? "the scenario hooks were cleared during the job" : null;
                if (contamination != null)
                {
                    SessionDirty = true;
                    DirtyReason = contamination;
                    job.Decide(Outcome.Contaminated, contamination, false);
                    break;
                }
                job.Checks.Frame();
                if ((Time.frameCount - job.StartFrame) % LogLeakSweepFrames == 0)
                    SweepLogLeak(job, "monitor");
                if (!job.Decided && job.WallCapSeconds > 0 && Time.realtimeSinceStartup - job.StartRealtime > job.WallCapSeconds)
                    job.Decide(Outcome.Timeout, "wall-clock cap " + job.WallCapSeconds + " s", false, diag: GameManager.Harness_PresentationState());
                // The prompt answerers wait for the playback, as a player would (grouped AI turns steps 9 and 10): a dialog the
                // presentation still holds is never answered before it shows.
                if (!job.Decided && !gm.PresentationBlocksInput)
                    TryRun(job, "counter-trip", () => HandleCounterTripPrompt(job, gm), Outcome.Exception);
                if (!job.Decided && !gm.PresentationBlocksInput)
                    TryRun(job, "escape-opposition", () => HandleEscapeOppositionPrompt(job, gm), Outcome.Exception);
                if (!job.Decided && !gm.PresentationBlocksInput)
                    TryRun(job, "readied-action", () => HandleReadiedActionPrompt(job, gm), Outcome.Exception);
                if (!job.Decided && !gm.PresentationBlocksInput)
                    TryRun(job, "overrun-response", () => HandleOverrunResponsePrompt(job, gm), Outcome.Exception);
                if (!job.Decided && !gm.PresentationBlocksInput)
                    TryRun(job, "attacked-reaction", () => HandleAttackedReactionPrompt(job, gm), Outcome.Exception);
                if (!job.Decided)
                    TryRun(job, "ui-steps", () => HandleUiTurn(job, gm), Outcome.Exception);
                WriteStatus(false);
            }

            // Halt, and halt again next frame: StartPCTurn or a started NPC coroutine can still change the phase.
            if (job.Started)
            {
                job.Halting = true;
                TryRun(job, "halt", () => HaltCaughtUp(gm, job.Outcome.ToString()), Outcome.Exception);
                yield return null;
                TryRun(job, "halt-recheck", () => gm.Harness_HaltCombat(job.Outcome.ToString() + "-recheck"), Outcome.Exception);
            }

            // j. Finalize (sweep first, so a leak during the job is in the trace). The presentation catches up first (grouped
            // AI turns step 9): what the sweep and the clean check read is what the playback would have shown by now.
            global::CombatPresentation.CatchUpNow();
            SweepLogLeak(job, "end");
            JobResult result = null;
            Exception finalizeError = TryRunFinal(() => result = Finalize(job, gm), job);
            if (result == null)
                result = ErrorResult(job, "finalize: " + (finalizeError != null ? finalizeError.GetType().Name + ": " + finalizeError.Message : "no result"));
            RecordResult(job, result);

            // A campaign's leg: the loot, the XP and the rest, and the next leg into the list.
            if (job.Campaign != null)
            {
                IEnumerator between = RunBetweenLegs(job, gm, result);
                while (between.MoveNext())
                    yield return between.Current;
            }

            // k. Cleanup (the wall time and frames below include it)
            Cleanup(job, gm);
            SweepLogLeak(job, "cleanup");
            var leaks = new List<string>();
            if (job.LogLeakSwept > 0)
                leaks.Add("combat-log leak: the sweep destroyed " + job.LogLeakSwept + " inactive " + CombatLogPanel.PooledLineName
                    + " root objects (CombatLogPanel keeps its free lines under its pool holder, so none should exist; UI-001 was this leak)");
            if (job.LogPanelOver != null)
                leaks.Add("combat-log leak: the panel held " + job.LogPanelOver[1] + " line objects in " + job.LogPanelOver[0] + " "
                    + CombatLogPanel.PoolHolderName + " holders (at most " + CombatLogPanel.MaxLineObjects + " in 1 expected; UI-001 rebuilt its pool like this)");
            foreach (string leak in leaks)
            {
                result.Notes.Add(leak);
                RunWarnings.Add(job.Def.Id + " s" + job.Seed + (job.Reps > 1 ? " r" + job.Rep : "") + ": " + leak);
            }
            result.WallSec = Time.realtimeSinceStartup - job.StartRealtime;
            result.Frames = Time.frameCount - job.StartFrame;
            result.FocusedFrames = job.FocusedFrames;
            result.UnfocusedFrames = job.UnfocusedFrames;
            if (job.Outcome == Outcome.SoftLock || job.Outcome == Outcome.SkipChainRunaway || job.Outcome == Outcome.Exception)
            {
                SessionDirty = true;
                DirtyReason = job.Def.Id + " s" + job.Seed + " ended " + job.Outcome;
            }
            yield return null;
        }

        /// <summary>
        /// Safety net for combat-log leaks. Sweeps stray root lines (see <see cref="SweepLogLeak()"/>) and checks the
        /// game's CombatLogPanel (<see cref="CombatLogPanel.CountLineObjects"/>): more than one pool holder or more
        /// than <see cref="CombatLogPanel.MaxLineObjects"/> line objects is a leak that is not at the scene root; it
        /// is reported, not cleaned up. A find is reported as a 'log-leak' trace event (written after the verdict
        /// event and left out of the trace hash, because what a sweep finds depends on frame timing; the event's own
        /// atF and atR give the sweep's frame and round), a console warning on the job's first find, and at the end of
        /// the job a result note and a run warning in the summary. A panel state is recorded again only when its
        /// holder or line count grew past the last one recorded. <paramref name="when"/> is "monitor", "end" or
        /// "cleanup"; the cleanup sweep runs after the trace is written, so it only counts.
        /// </summary>
        private static void SweepLogLeak(ScenarioJob job, string when)
        {
            int n = SweepLogLeak();
            int holders = -1, lines = -1;
            try
            {
                CombatLogPanel panel = job.Gm != null && job.Gm.CombatUI != null ? job.Gm.CombatUI.GetComponent<CombatLogPanel>() : null;
                if (panel != null)
                {
                    int h;
                    int l = panel.CountLineObjects(out h);
                    bool over = h > 1 || l > CombatLogPanel.MaxLineObjects;
                    bool grew = job.LogPanelOver == null || h > job.LogPanelOver[0] || l > job.LogPanelOver[1];
                    if (over && grew)
                    {
                        holders = h;
                        lines = l;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioHarness] combat-log panel check: " + ex.Message);
            }
            if (n <= 0 && holders < 0)
                return;
            bool first = job.LogLeakSwept == 0 && job.LogPanelOver == null;
            job.LogLeakSwept += n;
            if (holders >= 0)
                job.LogPanelOver = new[] { holders, lines };
            if (when != "cleanup")
                job.LogLeakFinds.Add(new ScenarioJob.LogLeakFind
                {
                    AtF = Time.frameCount - job.StartFrame,
                    AtR = job.Gm != null ? job.Gm.CurrentRound : 0,
                    Destroyed = n,
                    Holders = holders,
                    Lines = lines,
                    When = when
                });
            if (first)
                Debug.LogWarning("[ScenarioHarness] combat-log leak in " + job.Def.Id + " s" + job.Seed + " (sweep: " + when + "): "
                    + (n > 0 ? "destroyed " + n + " inactive " + CombatLogPanel.PooledLineName + " root objects" : "")
                    + (n > 0 && holders >= 0 ? "; " : "")
                    + (holders >= 0 ? "the panel holds " + lines + " line objects in " + holders + " " + CombatLogPanel.PoolHolderName + " holders" : ""));
        }

        /// <summary>
        /// Destroys every inactive "PooledLogMsg" root object in the active scene and returns the count. Since UI-001
        /// was fixed (2026-10-08) CombatLogPanel builds its pool once and parks free lines under an inactive holder
        /// object, so the sweep normally finds nothing; anything it does find is a new leak, which the caller reports.
        /// Before the fix every combat log call orphaned about 50 of them: 175,466 after 28 soak fights on 2026-10-07,
        /// below 1 frame per second. The pool's Get skips destroyed entries. The sweep never touches game state or
        /// the RNG.
        /// </summary>
        internal static int SweepLogLeak()
        {
            int n = 0;
            try
            {
                foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (go != null && !go.activeSelf && go.name == CombatLogPanel.PooledLineName)
                    {
                        go.name = CombatLogPanel.PooledLineName + " (swept)"; // Destroy is deferred: a later sweep this frame must not count it again
                        Destroy(go);
                        n++;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioHarness] log-leak sweep: " + ex.Message);
            }
            return n;
        }

        private static bool TryRun(ScenarioJob job, string phase, Action body, Outcome onFail = Outcome.SetupFailed)
        {
            try
            {
                body();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioHarness] " + phase + " failed: " + ex);
                job.Notes.Add(phase + ": " + ex.GetType().Name + ": " + ex.Message);
                job.Decide(onFail, phase + ": " + ex.GetType().Name + ": " + ex.Message, false);
                return false;
            }
        }

        private static Exception TryRunFinal(Action body, ScenarioJob job)
        {
            try
            {
                body();
                return null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioHarness] finalize failed: " + ex);
                job.Notes.Add("finalize: " + ex.GetType().Name + ": " + ex.Message);
                return ex;
            }
        }

        // ── Campaigns (gameplay loop step 4) ────────────────────────────

        /// <summary>The leg's record as text, party lines and all (Logs/Scenarios/&lt;runId&gt;/&lt;jobId&gt;/leg.txt; unhashed).</summary>
        public const string LegFileName = "leg.txt";

        private static List<HeroRecord> PartyNow(ScenarioJob job)
            => PartyControllers(job).Select(p => HeroRecord.Of(p.Key, p.Value)).ToList();

        private static List<KeyValuePair<string, CharacterController>> PartyControllers(ScenarioJob job)
            => job.Def.Actors.Where(a => a.Source.IsPcSlot && job.Ctx.Actors.ContainsKey(a.Key)).Select(a => new KeyValuePair<string, CharacterController>(a.Key, job.Ctx.Actors[a.Key])).ToList();

        /// <summary>
        /// The world check before a later leg: what a clean world would not hold is a note and stays in the record, and a
        /// grapple left over (CMB-038) is then released, so that one fault does not end the run.
        /// </summary>
        private static void LegCheck(ScenarioJob job, GameManager gm)
        {
            List<string> found = WorldProblems(gm, betweenLegs: true);
            int loose = gm.Grid != null && gm.Grid.Cells != null ? gm.Grid.Cells.Values.Sum(c => c != null ? c.GroundItems.Count : 0) : 0;
            if (loose > 0)
                found.Add(loose + " loose items on the map");
            job.LegRecord.CheckNotes.AddRange(found);
            job.Notes.AddRange(found.Select(f => "leg check: " + f));
            if (CharacterController.Harness_GrappleLinkHolders().Count == 0)
                return;
            foreach (CharacterController c in gm.PCs.Concat(gm.NPCs))
                if (c != null)
                    c.ReleaseGrappleState("ScenarioHarness leg check");
        }

        /// <summary>
        /// The party at the start of a leg, before the scenario's own setup. It must be the party the last leg handed over,
        /// but for its squares: a difference is a fault of the harness, not of the game, and fails the leg.
        /// </summary>
        private static void RecordLegStart(ScenarioJob job, GameManager gm)
        {
            LegRecord record = job.LegRecord;
            record.Start = PartyNow(job);
            record.GoldStart = gm.PartyGold;
            record.StashStart = gm.PartyStash != null ? gm.PartyStash.Count : 0;
            record.ClockStart = gm.Campaign.Clock.Now;
            if (job.Campaign.Days != null)
            {
                FightDay day = gm.Campaign.NextDay;
                record.GameDay = day.Number;
                record.GameFight = day.Fought + 1;
                record.FightsPlanned = day.Fights.Count;
                record.LevelAtRoll = day.PartyLevelAtRoll;
                record.DaysOff = job.Campaign.Days.DaysOff;
            }
            record.StayedBehind.AddRange(PartyControllers(job).Where(p => !p.Value.gameObject.activeSelf && !p.Value.IsDead).Select(p => p.Key));
            record.Members = gm.Campaign.Members.Select(m => m.Id).ToList();
            List<CharacterController> party = job.Def.Actors.Where(a => a.Source.IsPcSlot).Select(a => job.Ctx.Actors[a.Key]).ToList();
            if (gm.Campaign.Members.Count != party.Count || party.Any(c => gm.Campaign.MemberOf(c) == null))
                record.Errors.Add("the campaign's members are not the party: " + string.Join(", ", gm.Campaign.Members.Select(m => m.Name)));
            ReadStats(job, "the start", () =>
            {
                List<CharacterController> enemies = job.Def.Actors.Where(a => a.Team == CharacterTeam.Enemy && job.Ctx.Actors.ContainsKey(a.Key)).Select(a => job.Ctx.Actors[a.Key]).ToList();
                record.Enemies = enemies.Count;
                record.ComputedLevel = EncounterService.CalculateEncounterLevel(enemies);
                record.DungeonLevel = job.Generated?.Info.Get("dungeonLevel") as int? ?? 0;
                record.TableLevel = job.Generated?.Info.Get("targetEL") as int? ?? 0;
                record.SceneObjects = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length;
            });
            if (!job.PartyCarriedOver)
                return;
            LegRecord last = job.Campaign.Legs[job.Leg.Number - 2];
            foreach (HeroRecord hero in record.Start)
            {
                HeroRecord before = last.Hero(last.HandedOver, hero.Key);
                string changes = before != null ? HeroRecord.Changes(before, hero) : "was not in the last leg";
                if (changes.Length > 0)
                    record.Errors.Add("the harness changed " + hero.Key + " between the legs: " + changes);
            }
            if (!record.Members.SequenceEqual(last.Members))
                record.Errors.Add("the party's members are not those of the last leg");
            if (record.GoldStart != last.GoldEnd || record.StashStart != last.StashEnd)
                record.Errors.Add("gold or stash changed between the legs: " + last.GoldEnd + " gp and " + last.StashEnd + " items -> "
                    + record.GoldStart + " gp and " + record.StashStart + " items");
        }

        /// <summary>
        /// Counts every error, assert and exception of project code from the decision of <paramref name="job"/>'s fight until
        /// the next fight starts or the campaign is over; the job's own handler is silent then. The buttons are pressed from
        /// here, and a scripted blow that ends the fight runs below ScenarioHooks, so harness frames can stand in every stack
        /// trace: only a trace without any project frame (an editor window, say) is left out.
        /// </summary>
        internal void WatchBetweenFights(ScenarioJob job)
        {
            StopWatchingBetweenFights();
            _watched = job;
            Application.logMessageReceived += OnLogBetweenFights;
        }

        private void OnLogBetweenFights(string condition, string stack, LogType type)
        {
            if (_watched == null || type == LogType.Log || type == LogType.Warning)
                return;
            List<string> errors = _watched.LegRecord.Errors;
            string first = type.ToString().ToLowerInvariant() + ": " + (condition ?? "").Split('\n')[0];
            if (ScenarioChecks.LogOrigin(stack) == "foreign")
                (_watched.Result != null ? _watched.Result.Notes : _watched.Notes).Add("foreign, between fights (not counted): " + first);
            else if (errors.Count < 50)
                errors.Add(first);
        }

        private void StopWatchingBetweenFights()
        {
            Application.logMessageReceived -= OnLogBetweenFights;
            _watched = null;
        }

        /// <summary>Reads numbers that only CampaignStats uses: a fault in them is noted on the leg and its line, and ends neither the fight nor the campaign.</summary>
        private static void ReadStats(ScenarioJob job, string what, Action read)
        {
            try { read(); }
            catch (Exception ex)
            {
                string error = what + ": " + ex.GetType().Name + ": " + ex.Message;
                job.LegRecord.StatsErrors.Add(error);
                (job.Result != null ? job.Result.Notes : job.Notes).Add("campaign stats: " + error);
            }
        }

        /// <summary>The leg's record with the loot taken and the XP credited, before the level-ups and the rest.</summary>
        private static void RecordAfterLoot(ScenarioJob job, GameManager gm)
        {
            LegRecord record = job.LegRecord;
            List<ItemData> looted = gm.PartyStash.GetItems().Skip(record.StashStart).ToList();
            record.Looted.AddRange(looted.Select(i => i.Name));
            ReadStats(job, "the XP share", () =>
            {
                ExperienceCalculator.CombatXPResult xp = job.PostFight?.Context?.Experience;
                record.XpEach = xp != null ? xp.CharacterXPAward.Values.DefaultIfEmpty(0).Average() : 0;
            });
            // The store pays half the listed price (PHB p.112; a wand's by its charges, a gem's by its appraisal): twice that is the list value.
            ReadStats(job, "the loot's value", () =>
            {
                StoreInventory store = gm.Economy != null ? gm.Economy.EnsureStoreInventoryInitialized() : null;
                record.LootedListGp = store != null ? (int)looted.Sum(i => 2m * store.GetSellValue(i) * StoreSelling.UnitsIn(i)) : 0;
            });
            record.AfterLoot = PartyNow(job);
        }

        /// <summary>
        /// Between two legs: records the party, and after a victory opens the gate (HarnessPostFightDecider) and presses what
        /// the player presses (Loot All, Continue), or lets the policy answer (postfight=policy). The choices of a new level are
        /// always the CampaignPolicy's. Then it waits for the game to rest the party and to be ready for the next fight, runs the
        /// scenario's break or day off and puts the next leg into the list. A lost fight, a stalemate and the last leg end the
        /// campaign: results, no failures. An error on the way fails the leg and ends it too.
        /// </summary>
        private IEnumerator RunBetweenLegs(ScenarioJob job, GameManager gm, JobResult result)
        {
            CampaignRun campaign = job.Campaign;
            LegRecord record = job.LegRecord;
            string stop = null;
            record.Outcome = job.Outcome;
            record.Rounds = result.Rounds;
            record.TraceHash = result.Hash;
            record.Encounter = job.Generated != null ? job.Generated.Info.Get("name") as string : string.Join(", ",
                job.Def.Actors.Where(a => a.Team == CharacterTeam.Enemy).Select(a => a.Source.ToString()));
            record.FightEnd = PartyNow(job);
            record.ClockEnd = gm != null ? gm.Campaign.Clock.Now : 0;
            // A fight that was halted may have begun rounds after its trace was closed; a won one has not.
            int startedRounds = job.Trace != null ? job.Trace.Events.Count(e => e.Ev == "round") : 0; // no trace: the setup failed
            if (job.Outcome == Outcome.Victory && gm != null && record.ClockEnd - record.ClockStart != startedRounds)
                record.Errors.Add("the clock counted " + (record.ClockEnd - record.ClockStart) + " rounds in a fight of " + startedRounds);

            bool Press(string what, Action press)
            {
                try
                {
                    press();
                    return true;
                }
                catch (Exception ex)
                {
                    record.Errors.Add(what + ": " + ex.GetType().Name + ": " + ex.Message);
                    LeftDirty(job.Def.Id + " s" + job.Seed + ": " + what + " threw"); // the chain broke off in its middle
                    return false;
                }
            }

            if (job.Options.Keep || gm == null)
            {
                stop = gm == null ? "ended " + job.Outcome : "kept";
                if (gm != null && job.Options.PostFight == PostFightMode.Windows)
                    Press("the gate", () => job.PostFight?.OpenGate()); // the world is kept as in play, the loot window open
            }
            else if (job.Outcome != Outcome.Victory)
                stop = job.Outcome == Outcome.Defeat ? CampaignRun.Lost : job.Outcome == Outcome.Stalemate ? CampaignRun.Stalemate : "ended " + job.Outcome;
            else if (gm.WaitingForDefeatChoice)
                stop = CampaignRun.LostAfterVictory;
            else
            {
                record.Coins = gm.LastGeneratedTreasure != null ? gm.LastGeneratedTreasure.CoinsGPValue : 0;
                record.TreasureGp = gm.LastGeneratedTreasure != null ? (int)gm.LastGeneratedTreasure.TotalGPValue : 0;
                bool goesOn = false; // to the rest and what follows it
                bool opened = Press("the gate", () =>
                {
                    if (!job.PostFight.OpenGate())
                        throw new InvalidOperationException("the after-fight stages do not wait at the gate");
                });
                LootCollectionUI loot = gm.LootCollectionUI;
                if (!opened)
                    stop = CampaignRun.Fault;
                else if (gm.WaitingForDefeatChoice && record.AfterLoot.Count == 0) // the minute after the fight (gameplay loop step 31)
                {
                    stop = CampaignRun.LostInAftermath;
                    record.AfterLoot = PartyNow(job);
                }
                else if (job.Options.PostFight == PostFightMode.Policy)
                {
                    // Its answers came at once: the game is at the encounter list, or in front of the next fight, already.
                    if (record.AfterLoot.Count == 0)
                        record.Errors.Add("no XP was awarded after the victory; " + gm.Harness_DumpState());
                    goesOn = true;
                }
                else if (loot == null || !loot.IsOpen)
                    record.Errors.Add("the loot window is not open after the victory; " + gm.Harness_DumpState());
                else if (Press("Loot All", () =>
                         {
                             loot.Harness_PressLootAll();
                             if (loot.IsOpen)
                                 loot.Close(); // nothing was moved
                         }))
                {
                    RecordAfterLoot(job, gm);
                    CombatEndXPUI xp = gm.Harness_XPWindow();
                    bool xpOpen = xp != null && xp.Harness_IsOpen;
                    if (!xpOpen)
                        record.Errors.Add("the XP window is not open after the loot window closed; " + gm.Harness_DumpState());
                    goesOn = !xpOpen // the game went on without it
                             || Press("Continue", () =>
                             {
                                 if (!xp.Harness_PressContinue())
                                     throw new InvalidOperationException("the button cannot be pressed");
                             });
                }
                if (goesOn)
                {
                    IEnumerator wait = WaitForGameAfterFight(gm, job);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    if (gm.WaitingForDefeatChoice)
                        stop = CampaignRun.LostInAftermath; // nobody could go on at the end of the break or of the day off
                    else if (campaign.Days != null)
                        Press("the look between the fights", () => record.Errors.AddRange(campaign.Days.ShownBetweenFights(gm)));
                    record.AfterRest = PartyNow(job);
                    foreach (HeroRecord hero in record.AfterRest)
                        if (hero.PendingLevelUps > 0)
                            record.Errors.Add(hero.Key + " still has " + hero.PendingLevelUps + " level-ups waiting after the rest");
                    bool dayOver = job.Leg.FightOfDay >= job.Leg.FightsToday;
                    if (record.Errors.Count == 0 && dayOver)
                        Press("DayOff", () => campaign.Spec.DayOff?.Invoke(job.Leg));
                    else if (record.Errors.Count == 0 && job.Leg.Number < campaign.MaxLegs)
                        Press("Break", () => campaign.Spec.Break?.Invoke(job.Leg));
                    record.HandedOver = PartyNow(job);
                    record.CountersAfter = CounterRecord.Of(PartyControllers(job), gm);
                    record.Errors.AddRange(CounterRecord.Problems(record.CountersBefore, record.CountersAfter));
                }
            }
            record.GoldEnd = gm != null ? gm.PartyGold : 0;
            record.StashEnd = gm != null && gm.PartyStash != null ? gm.PartyStash.Count : 0;

            if (record.Errors.Count > 0)
                stop = CampaignRun.Fault;
            else if (stop == null)
                stop = job.Leg.Number >= campaign.MaxLegs ? CampaignRun.AllPlayed : AbortRequested ? CampaignRun.Aborted : null;
            record.StopReason = campaign.StopReason = stop;
            if (stop != null)
                StopWatchingBetweenFights();

            var problems = new List<string>(record.Errors.Select(e => "between fights: " + e));
            if (CampaignRun.IsResult(stop) && campaign.ChecksSkipped > 0)
                result.Notes.Add(campaign.ChecksSkipped + " campaign checks skipped: " + campaign.MaxLegs + " legs, carry=" + campaign.Carry + ", and they are written for " + campaign.Spec.MaxLegs + ", " + campaign.Spec.Carry);
            else if (CampaignRun.IsResult(stop))
                foreach (KeyValuePair<string, Func<CampaignRun, string>> check in campaign.Spec.Checks)
                {
                    string problem;
                    try { problem = check.Value(campaign); }
                    catch (Exception ex) { problem = "threw " + ex.GetType().Name + ": " + ex.Message; }
                    result.Expectations.Add((problem == null ? "PASS " : "FAIL ") + "[campaign] " + check.Key + (problem != null ? ": " + problem : ""));
                    if (problem != null)
                        problems.Add("campaign check: " + check.Key + ": " + problem);
                }
            if (problems.Count > 0)
            {
                result.Violations.AddRange(problems);
                if (result.Verdict != Verdict.Error)
                    result.Verdict = Verdict.Fail;
            }
            CompareLegWithFirstRep(job, result);
            try
            {
                string file = Path.Combine(RunDir, Slug(job.Def.Id) + "__s" + job.Seed + (job.Reps > 1 ? "__r" + job.Rep : ""), LegFileName);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, string.Join("\n", record.Lines()) + "\n");
            }
            catch (Exception ex) { result.Notes.Add("leg write: " + ex.Message); }

            if (stop != null)
                yield break;
            var next = new ScenarioJob
            {
                Seed = job.Seed, Rep = job.Rep, Reps = job.Reps, Paired = job.Paired, GroupOn = job.GroupOn, InfoPaired = job.InfoPaired,
                Information = job.Information, Index = job.Index, MaxRounds = job.MaxRounds, WallCapSeconds = job.WallCapSeconds,
                Options = job.Options, Runner = this
            };
            campaign.Enter(next, campaign.NextLeg(job.Leg, FightDayRoller.PartyLevel(record.HandedOver.Where(h => !h.Dead).Select(h => h.Level))));
            Jobs.Insert(JobIndex + 1, next);
            job.CampaignGoesOn = true;
            _watched = next; // this leg's record is written: what comes until the next fight starts is the next leg's
        }

        /// <summary>
        /// Waits until the game is ready for the next fight after the player pressed Continue: until the encounter list waits for
        /// a choice, or in campaign mode until the DayPolicy has been asked and stands in front of the next fight.
        /// </summary>
        private IEnumerator WaitForGameAfterFight(GameManager gm, ScenarioJob job)
        {
            for (int frames = 0; frames < PhaseFrameTimeout; frames++)
            {
                yield return null; // one at least: what the rest destroys goes at the end of the frame
                if (gm.WaitingForDefeatChoice || (job.Campaign.Days != null ? job.Campaign.Days.Waits : gm.WaitingForEncounterSelection))
                    yield break;
                WriteStatus(false); // a run that waits here is alive
            }
            job.LegRecord.Errors.Add("soft lock: the game was not ready for the next fight within " + PhaseFrameTimeout + " frames; " + gm.Harness_DumpState());
            LeftDirty(job.Def.Id + " s" + job.Seed + ": soft lock between fights");
        }

        /// <summary>A repeated campaign must give the same record as its first repetition, leg by leg, between the fights too.</summary>
        private void CompareLegWithFirstRep(ScenarioJob job, JobResult result)
        {
            if (job.Reps <= 1)
                return;
            string key = job.Def.Id + "|" + job.Seed;
            List<string> lines = job.LegRecord.Lines();
            if (job.Rep == 1)
            {
                _firstRepLegs[key] = lines;
                return;
            }
            string difference = null;
            if (!_firstRepLegs.TryGetValue(key, out List<string> first))
                difference = "the first repetition has no such leg";
            else
                for (int i = 0; i < Math.Max(first.Count, lines.Count) && difference == null; i++)
                    if (i >= first.Count || i >= lines.Count || first[i] != lines[i])
                        difference = "line " + (i + 1) + ": '" + (i < first.Count ? first[i] : "none") + "' then '" + (i < lines.Count ? lines[i] : "none") + "'";
            if (job.Rep >= job.Reps)
                _firstRepLegs.Remove(key);
            if (difference == null)
                return;
            result.Notes.Add("the leg's record differs from the first repetition's, " + difference);
            if (result.RepeatCheck == null || result.RepeatCheck == "same")
                result.RepeatCheck = job.Paired ? RepeatDiffersGrouping : "differs";
        }

        /// <summary>The end of a campaign in the cleanup, after the reset and the rest: no window stays open and no loot stays for the next job.</summary>
        private static void EndCampaign(ScenarioJob job, GameManager gm)
        {
            try { gm.Harness_EndCampaign(); }
            catch (Exception ex)
            {
                job.Notes.Add("campaign end: " + ex.Message);
                LeftDirty("campaign end failed after " + job.Def.Id + ": " + ex.Message);
            }
        }

        /// <summary>An abort came after the next leg was listed: its world is cleaned up as after a campaign's last leg.</summary>
        private void LeaveCampaign(ScenarioJob job)
        {
            StopWatchingBetweenFights();
            job.Campaign.StopReason = CampaignRun.Aborted;
            GameManager gm = GameManager.Instance;
            if (gm == null)
                return;
            string error = gm.Harness_ResetWorld("campaign aborted");
            if (error != null)
                LeftDirty("campaign aborted: " + error);
            gm.Harness_RestorePartyAfterCombat();
            EndCampaign(job, gm);
        }

        /// <summary>The session is no good for another run (Preflight refuses it).</summary>
        private static void LeftDirty(string reason)
        {
            SessionDirty = true;
            DirtyReason = reason;
        }

        // ── Phases ──────────────────────────────────────────────────────

        internal static string Preflight(GameManager gm)
        {
            if (!Application.isPlaying)
                return "not in Play mode";
            if (gm == null)
                return "GameManager.Instance is null";
            if (!gm.Harness_IsReady())
                return "GameManager is not ready (grid, combat UI or turn service missing)";
            string dataPath = Application.dataPath.Replace('\\', '/');
            if (!dataPath.EndsWith("DNDPrototype/Assets", StringComparison.Ordinal))
                return "unexpected project " + dataPath;
            if (Tests.Runner.StaticSuiteRunner.RanInPlayModeThisDomain)
                return "needsFresh: static suites ran in this Play session";
            if (SessionDirty)
                return "needsFresh: " + DirtyReason;
            return null;
        }

        private static CharacterCreationData[] BuildCreationParty(ScenarioDef def, bool defaultWhenNone)
        {
            var data = new List<CharacterCreationData>();
            foreach (ActorSpec a in def.Actors)
                if (a.Source.Kind == ActorSourceKind.QuickStart)
                    data.Add(ActorSource.CreateQuickStart(a.Source.ClassName, a.Source.Level));
            if (data.Count == 0 && defaultWhenNone)
                foreach (string className in DefaultParty)
                    data.Add(ActorSource.CreateQuickStart(className));
            return data.ToArray();
        }

        /// <summary>Null when the world is clean, else the problems.</summary>
        internal static string CleanCheck(GameManager gm)
        {
            List<string> problems = WorldProblems(gm, betweenLegs: false);
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>
        /// What a clean world would not hold. Between two legs of a campaign the destroyed summons in the NPC list are no
        /// problem: the game drops them at the next spawn (EnsureNPCPoolSize).
        /// </summary>
        private static List<string> WorldProblems(GameManager gm, bool betweenLegs)
        {
            var problems = new List<string>();
            for (int i = 0; i < gm.NPCs.Count; i++)
            {
                CharacterController npc = gm.NPCs[i];
                if (npc != null && npc.gameObject != null && npc.gameObject.activeSelf)
                    problems.Add("pool slot " + i + " (" + (npc.Stats != null ? npc.Stats.CharacterName : npc.name) + ") is active");
            }
            // The pool grows with a larger encounter (ENC-001), so the list's length is no baseline: every entry
            // must be a pool slot, and anything else (a summon, a destroyed controller) was left behind.
            for (int i = 0; i < gm.NPCs.Count; i++)
            {
                CharacterController npc = gm.NPCs[i];
                if (npc == null)
                {
                    if (!betweenLegs)
                        problems.Add("NPC list entry " + i + " is a destroyed controller");
                }
                else if (!npc.IsEncounterPoolSlot)
                    problems.Add("NPC list entry " + i + " (" + npc.name + ") is not a pool slot: a summon was left");
            }

            foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude))
                if (!gm.PCs.Contains(cc))
                    problems.Add("live controller " + cc.name + " outside the party");

            // Token views (grouped AI turns step 3): every controller has its own view, on its own root without a
            // controller, every view shows its model and no view outlives its model. This coroutine resumes after Update
            // and before LateUpdate, so a model changed earlier in this frame (a size animation, the grapple blink) is one
            // copy ahead of its view: the check runs the view's own copy (SyncFromModel, what LateUpdate runs) first and
            // then checks the wiring and the copy, so frame timing never marks a session dirty. The exact frame-by-frame
            // copy is TokenViewTests' (it calls LateUpdate itself).
            foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include))
            {
                string who = cc.name + (cc.Stats != null && !string.IsNullOrEmpty(cc.Stats.CharacterName) ? " (" + cc.Stats.CharacterName + ")" : "");
                if (cc.View == null)
                    problems.Add("controller " + who + " has no token view");
                else if (cc.View.Model != cc.gameObject)
                    problems.Add("controller " + who + "'s token view mirrors another object");
                else if (cc.View.transform.parent != null || cc.View.GetComponentInChildren<CharacterController>(true) != null)
                    problems.Add("controller " + who + "'s token view is not its own controller-free root");
            }
            foreach (TokenView view in TokenView.Live)
            {
                if (view.Model == null)
                {
                    problems.Add("token view " + view.Describe() + " outlived its model");
                    continue;
                }
                view.SyncFromModel();
                if (!view.IsSyncedWithModel(out string viewProblem))
                    problems.Add("token view " + view.Describe() + " is not synced: " + viewProblem);
            }

            // The presentation (grouped AI turns step 9): the caller caught the playback up, so nothing is queued, held or
            // waiting for a drain, and no view is held or waits for its spawn.
            if (global::CombatPresentation.Holding)
                problems.Add("the presentation still holds a group");
            if (global::CombatPresentation.PendingBeats > 0)
                problems.Add(global::CombatPresentation.PendingBeats + " presentation beats still queued");
            if (global::CombatPresentation.PendingDrainActions > 0)
                problems.Add(global::CombatPresentation.PendingDrainActions + " presentation drain actions still pending");
            foreach (TokenView view in TokenView.Live)
                if (view.IsHeld || view.IsHiddenUntilSpawn)
                    problems.Add("token view " + view.Describe() + " is still held by the presentation");
            // A view that left Live but still exists (its Removed beat never applied): an orphan root from job to job. A
            // despawn fade still in flight is allowed.
            foreach (TokenView view in UnityEngine.Object.FindObjectsByType<TokenView>(FindObjectsInactive.Include))
                if (view != null && (view.IsPendingRemoval || view.IsReleased) && !view.IsDespawning && !TokenView.Live.Contains(view))
                    problems.Add("token view " + view.Describe() + " left play but was never removed");

            if (AreaEffectManager.HasInstance && AreaEffectManager.Instance.GetActiveEffectCount() > 0)
                problems.Add(AreaEffectManager.Instance.GetActiveEffectCount() + " active area effects");

            var subs = new Dictionary<string, int>
            {
                { "TurnStarted", GameEventSystem.Instance.GetSubscriberCount<TurnStartedEvent>() },
                { "TurnEnded", GameEventSystem.Instance.GetSubscriberCount<TurnEndedEvent>() },
                { "NewRound", GameEventSystem.Instance.GetSubscriberCount<NewRoundEvent>() },
                { "CombatStarted", GameEventSystem.Instance.GetSubscriberCount<CombatStartedEvent>() }
            };
            if (_baselineSubs == null)
                _baselineSubs = subs;
            else
                foreach (KeyValuePair<string, int> kv in subs)
                    if (_baselineSubs.TryGetValue(kv.Key, out int b) && b != kv.Value)
                        problems.Add(kv.Key + " has " + kv.Value + " subscribers (baseline " + b + ")");

            // Grapple links are static and outlive a fight (CMB-038); the reset releases them, so one left here is a
            // leak. Read the table without IsGrappling, which would quietly end a link whose partner is gone.
            List<string> holders = CharacterController.Harness_GrappleLinkHolders();
            if (holders.Count > 0)
                problems.Add("grapple link table still holds " + string.Join(", ", holders) + " (CMB-038)");

            string hooks = ScenarioHooks.DescribeSet();
            if (hooks != null)
                problems.Add("scenario hooks still set: " + hooks);

            return problems;
        }

        /// <summary>
        /// The enemies of a leg in campaign mode: the game itself goes on from where its last fight left it (the first time from
        /// the finished party) and puts the next held fight on the field, which waits there for the job's start.
        /// </summary>
        private static GeneratedActors PlaceHeldFight(ScenarioJob job, GameManager gm)
        {
            CampaignRun campaign = job.Campaign;
            ScenarioHooks.DayDecider = campaign.Days;
            ScenarioHooks.HeldFightPlaced = campaign.Days.Hold;
            if (!job.PartyCarriedOver)
            {
                gm.Harness_CloseScreensBetweenFights(); // the harness boots in the skirmish
                CharacterCreationData[] party = BuildCreationParty(job.Def, false);
                // As Play Now! begins a campaign: the PHB package of each class and its gold. A party of 3rd level, which no
                // campaign begins with, has the classes' own kits, as in the old soaks, and an empty purse.
                if (campaign.Spec.StartLevel == 1)
                    foreach (CharacterCreationData hero in party)
                        hero.TakePackage(StartingKits.For(hero.ClassName)[0].Id);
                string reason = gm.Harness_SetupPartyFromCreation(party);
                if (reason != null)
                    throw new InvalidOperationException("party setup: " + reason);
                campaign.Days.WithDayDice(1, gm.Harness_RunCreationLevelUps); // nobody has one: the first day is rolled and its morning begins
            }
            GeneratedActors foes = campaign.Days.SetOut(gm);
            job.LegRecord.Errors.AddRange(campaign.Days.ProblemsAtTheStart(gm, job.Leg, job.PartyCarriedOver ? campaign.Legs[job.Leg.Number - 2] : null));
            return foes;
        }

        private void Setup(ScenarioJob job, GameManager gm)
        {
            ScenarioDef def = job.Def;

            // d. Seed and HP mode
            _savedRandom = Random.state;
            _randomSaved = true;
            Random.InitState(job.DiceSeed);
            _savedHpMode = GameSettings.Instance.hpCalculationMode;
            _hpModeSaved = true;
            GameSettings.Instance.hpCalculationMode = HPCalculationMode.Average;
            // AI turn speed (grouped AI turns step 6): the run's aiSpeed= (default 1), never the play default.
            _savedAiSpeed = GameSettings.Instance.aiTurnSpeed;
            _aiSpeedSaved = true;
            GameSettings.Instance.aiTurnSpeed = job.Options.AiSpeed;
            if (gm.CombatUI != null) gm.CombatUI.RefreshAiSpeedButton();
            // Grouping and playback (grouped AI turns step 9): the job's (off unless the scenario or group= says so), never
            // the play setting; the group log starts empty. Saved and restored beside the AI speed.
            _savedGroupAiTurns = GameSettings.Instance.groupAiTurns;
            _savedPlayback = global::CombatPresentation.Playback;
            _groupingSaved = true;
            GameSettings.Instance.groupAiTurns = job.GroupOn;
            if (gm.CombatUI != null) gm.CombatUI.RefreshGroupAiTurnsButton();
            // What the AI knows (batch 17 step 15b): the job's, open unless the scenario or info= says so, never the play setting.
            _savedInformation = GameSettings.Instance.information;
            _informationSaved = true;
            GameSettings.Instance.information = job.Information;
            if (gm.CombatUI != null) gm.CombatUI.RefreshInformationButton();
            global::CombatPresentation.Playback = job.Options.PlaybackFor(job.Options.Mode);
            global::CombatPresentation.ResetGroupLog();

            // AI difficulty (batch 14 step 4, C11): the scenario's own, else the run option's, else Normal, so a job never
            // reads the editor's setting. Only a personality reads it.
            AIService difficultyService = gm.GetComponent<AIService>();
            if (difficultyService != null)
            {
                _savedDifficultyOverride = difficultyService.DifficultyOverride; // null: the live game setting
                _difficultyService = difficultyService;
                difficultyService.Difficulty = job.Difficulty;
            }

            // Per-job actors, drawn first after seeding so the same seed gives the same actors.
            Func<ScenarioContext, GeneratedActors> generate = def.GenerateActors;
            if (job.Campaign != null && job.Campaign.Spec.Encounter != null)
                generate = ctx => job.Campaign.Spec.Encounter(ctx.Leg);
            bool placedByTheGame = job.Campaign?.Days != null;
            if (placedByTheGame)
                generate = ctx => PlaceHeldFight(job, gm);
            if (generate != null)
            {
                GeneratedActors gen = generate(job.Ctx);
                if (gen == null)
                    throw new InvalidOperationException("GenerateActors returned nothing");
                job.Generated = gen;
                ScenarioDef concrete = def.WithExtraActors(gen.Actors);
                List<string> problems = concrete.Validate();
                if (problems.Count > 0)
                    throw new InvalidOperationException("generated actors are invalid: " + string.Join("; ", problems));
                job.Def = concrete;
                job.Ctx.Def = concrete;
                def = concrete;
            }

            CharacterController[] slots = { gm.PC1, gm.PC2, gm.PC3, gm.PC4 };
            _savedControl.Clear();
            foreach (CharacterController pc in slots)
                if (pc != null)
                    _savedControl.Add(new KeyValuePair<CharacterController, (CharacterTeam, bool, DND35.AI.AIProfile)>(pc, (pc.Team, pc.IsControllable, pc.aiProfile)));

            // e. Spawn. Party slots: QuickStart actors first (in def order), then Stats actors.
            var quick = def.Actors.Where(a => a.Source.Kind == ActorSourceKind.QuickStart).ToList();
            var built = def.Actors.Where(a => a.Source.Kind == ActorSourceKind.Stats).ToList();
            var npcs = def.Actors.Where(a => a.Source.Kind == ActorSourceKind.Npc).ToList();

            // A campaign builds its party for the first leg only.
            if (quick.Count > 0 && !job.PartyCarriedOver && !placedByTheGame)
            {
                string reason = gm.Harness_SetupPartyFromCreation(BuildCreationParty(def, false));
                if (reason != null)
                    throw new InvalidOperationException("party setup: " + reason);
            }

            var placed = new List<KeyValuePair<ActorSpec, CharacterController>>();
            for (int i = 0; i < quick.Count; i++)
                placed.Add(new KeyValuePair<ActorSpec, CharacterController>(quick[i], slots[i]));
            for (int j = 0; j < built.Count; j++)
            {
                int slot = quick.Count + j;
                CharacterController pc = job.PartyCarriedOver ? slots[slot] : gm.Harness_SetupPartySlot(slot, built[j].Source.Build(), built[j].Pos);
                if (pc == null)
                    throw new InvalidOperationException("could not set up PC slot " + slot + " for " + built[j].Key);
                placed.Add(new KeyValuePair<ActorSpec, CharacterController>(built[j], pc));
            }
            for (int slot = quick.Count + built.Count; slot < slots.Length && !job.PartyCarriedOver; slot++)
                gm.Harness_DeactivatePartySlot(slot);

            // A game-placed actor passes (-1,-1): the game's own layout places it (ENC-001), and it stays there.
            if (!placedByTheGame)
                gm.Harness_SpawnEnemies(npcs.Select(a => a.Source.NpcId).ToList(), npcs.Select(a => a.GamePlaced ? new Vector2Int(-1, -1) : a.Pos).ToArray());
            for (int i = 0; i < npcs.Count; i++)
            {
                CharacterController npc = i < gm.NPCs.Count ? gm.NPCs[i] : null;
                if (npc == null || npc.Stats == null || !npc.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("NPC '" + npcs[i].Source.NpcId + "' for " + npcs[i].Key + " did not spawn");
                placed.Add(new KeyValuePair<ActorSpec, CharacterController>(npcs[i], npc));
            }

            // Save every actor's control (pool slots are reused by later jobs).
            foreach (KeyValuePair<ActorSpec, CharacterController> kv in placed)
                if (!_savedControl.Any(s => s.Key == kv.Value))
                    _savedControl.Add(new KeyValuePair<CharacterController, (CharacterTeam, bool, DND35.AI.AIProfile)>(kv.Value, (kv.Value.Team, kv.Value.IsControllable, kv.Value.aiProfile)));

            // Exact placement: clear everyone's occupancy, then place in def order. Game-placed actors keep the square
            // the game gave them (an exact actor whose square they hold fails setup).
            foreach (KeyValuePair<ActorSpec, CharacterController> kv in placed)
                if (!kv.Key.GamePlaced)
                    gm.Grid.ClearCreatureOccupancy(kv.Value);
            foreach (ActorSpec spec in def.Actors)
            {
                if (spec.Source.IsAdopted)
                    continue; // the game brings it in during the fight; ScenarioContext.Adopt (ScenarioJob.AdoptActor)
                CharacterController c = placed.First(p => p.Key == spec).Value;
                if (spec.GamePlaced)
                {
                    job.Ctx.Actors[spec.Key] = c;
                    job.SpecOf[c] = spec;
                    continue;
                }
                SquareCell cell = gm.Grid.GetCell(spec.Pos);
                if (cell == null)
                    throw new InvalidOperationException(spec.Key + ": no grid cell at " + spec.Pos);
                c.MoveToCell(cell, markAsMoved: false);
                if (c.GridPosition != spec.Pos)
                    throw new InvalidOperationException(spec.Key + " could not be placed at " + spec.Pos + " (it is at " + c.GridPosition + "; footprint " + c.GetVisualSquaresOccupied() + ")");
                job.Ctx.Actors[spec.Key] = c;
                job.SpecOf[c] = spec;
            }

            // The light of the battlefield (batch 17 step 5), before anything of the fight reads it.
            LightField.Ambient = def.Light ?? job.Options.Light;

            // f. Control
            foreach (ActorSpec spec in def.Actors)
            {
                if (spec.Source.IsAdopted)
                    continue;
                CharacterController c = job.Ctx.Actors[spec.Key];
                if (spec.Control == Control.Ui)
                {
                    c.ConfigureTeamControl(spec.Team, true);
                }
                else
                {
                    c.ConfigureTeamControl(spec.Team, false);
                    if (spec.Source.IsPcSlot || spec.Profile != null)
                    {
                        DND35.AI.AIProfile profile;
                        bool owned;
                        if (spec.Profile != null)
                        {
                            // Destroy only an override instance the harness can own: never an asset, and never one
                            // another controller (or a saved control state) still uses.
                            profile = spec.Profile();
                            owned = profile != null && !EditorUtility.IsPersistent(profile) && !IsProfileInUse(profile);
                        }
                        else
                        {
                            profile = AiProfileForClass.Create(c);
                            owned = profile != null;
                        }
                        if (owned)
                            _createdProfiles.Add(profile);
                        c.aiProfile = profile;
                    }
                }
            }

            foreach (ActorSpec spec in def.Actors)
            {
                if (spec.Source.IsAdopted)
                    continue;
                CharacterController c = job.Ctx.Actors[spec.Key];
                // A campaign's hero starts so once; later he is as the last fight and the rest left him.
                bool carriedOver = job.PartyCarriedOver && spec.Source.IsPcSlot;
                if (!carriedOver)
                    foreach (KeyValuePair<CombatConditionType, int> cond in spec.StartConditions)
                        gm.ApplyCondition(c, cond.Key, cond.Value, sourceNameOverride: "ScenarioHarness", sourceCategory: "Harness");
                if (spec.Hp.HasValue && !carriedOver)
                {
                    c.Stats.CurrentHP = spec.Hp.Value;
                    c.SyncHPStateFromCurrentHP(emitLog: false);
                }
                if (!string.IsNullOrEmpty(spec.PriorityTarget))
                    c.PriorityTargetName = job.Ctx.Actors[spec.PriorityTarget].Stats.CharacterName;
                if (spec.PersonalitySet)
                    ApplyPersonality(job, spec, c);
                if (!carriedOver)
                    spec.Tweak?.Invoke(c);
                if (spec.ElevationFeet.HasValue)
                    c.SetElevation(spec.ElevationFeet.Value, "scenario"); // batch 16 step 3: the scenario seam for heights
            }
            if (job.Campaign != null)
                RecordLegStart(job, gm);
            def.OnSetup?.Invoke(job.Ctx);

            if (def.InitiativeOrder != null && def.InitiativeOrder.Count > 0)
                ScenarioHooks.ForcedFirstInitiative = def.InitiativeOrder.Select(k => job.Ctx.Actors[k]).ToList();
            // Battle-start awareness (combat basics step 22b): a scripted list, else the pinned or run mode; Rule leaves
            // the hook null so the game applies EncounterAwareness.Decide.
            if (def.AwareKeys != null)
            {
                List<CharacterController> aware = def.AwareKeys.Select(k => job.Ctx.Actors[k]).ToList();
                ScenarioHooks.AwarenessOverride = combatants => aware;
            }
            else if ((def.Awareness ?? job.Options.Awareness) == AwarenessMode.All)
                ScenarioHooks.AwarenessOverride = combatants => combatants;
            ScenarioHooks.ScriptedTurn = ScenarioHooks.SafeTurn(job.GetScriptedTurn);
            // After the fight (gameplay loop step 5): nothing new touches a creature before the job's last snapshot.
            job.PostFight = job.Campaign == null ? new HarnessPostFightDecider(campaign: false)
                : job.Options.PostFight == PostFightMode.Policy ? new PolicyPostFightDecider(() => RecordAfterLoot(job, gm), job.Campaign.RestsAfter(job.Leg), job.Campaign.Days)
                : new HarnessPostFightDecider(campaign: true, fullRest: job.Campaign.RestsAfter(job.Leg), days: job.Campaign.Days);
            if (job.Campaign != null)
                job.PostFight.BeforeWhatFollows = () => job.LegRecord.CountersBefore = CounterRecord.Of(PartyControllers(job), gm);
            ScenarioHooks.PostFightDecider = job.PostFight;
            if (job.Campaign != null)
                ScenarioHooks.LevelUpDecider = new CampaignPolicy(job.Options.Multiclass, line => job.LegRecord.LevelUps.Add(line));

            // g. Trace, checks, dice, input, log, fast mode
            job.Trace = new ScenarioTrace(job, gm);
            job.Ctx.Trace = job.Trace;
            job.Checks = new ScenarioChecks(job, gm) { WallClockCapSeconds = job.WallCapSeconds };
            foreach (ActorSpec spec in def.Actors)
            {
                if (spec.Source.IsAdopted)
                    continue;
                CharacterController c = job.Ctx.Actors[spec.Key];
                job.Trace.RegisterActor(spec.Key, c);
                job.Checks.RegisterActor(c);
            }
            job.Trace.Install();
            job.Ctx.AdoptSink = job.AdoptActor;

            bool record = def.RecordDice || job.Options.RecordDice;
            // Save fallback: when an actor carries a scenario save tweak of 20 or more either way, every save d20 the
            // scenario does not force itself is a 10, so the tweak decides the save; an unforced natural 1 or 20 would
            // decide it instead (PHB p.177; SaveRollRules since batch 12 step 10). Appended last, so a scenario's own
            // forces win.
            bool saveFallback = def.Actors.Any(spec => !spec.Source.IsAdopted && HasDecidingSaveTweak(job.Ctx.Actors[spec.Key]));
            if (def.DiceForces.Count > 0 || record || saveFallback)
            {
                List<DiceForce> forces = def.DiceForces.Select(f => f.Clone()).ToList();
                if (saveFallback)
                    forces.Add(new DiceForce { Sides = 20, Value = 10, CtxContains = SaveRollRules.SaveDiceTag, Remaining = -1 });
                ScenarioTrace trace = job.Trace;
                ScenarioHooks.RollFilter = (sides, ctx, natural) =>
                {
                    int value = natural;
                    bool forced = false;
                    foreach (DiceForce f in forces)
                    {
                        if (!f.Matches(sides, ctx))
                            continue;
                        value = f.Value;
                        if (f.Remaining > 0)
                            f.Remaining--;
                        forced = true;
                        break;
                    }
                    if (forced || record)
                        trace.EmitDice(sides, ctx, natural, value, forced);
                    return value;
                };
            }
            ScenarioHooks.SuppressPlayerInput = true;

            _logHandler = (condition, stack, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning)
                    return;
                if (job.Checks == null || job.Halting || !job.Started)
                    return;
                if (job.Campaign != null && job.Decided)
                    return; // WatchBetweenFights counts it
                job.Checks.OnLogMessage(condition, stack, type);
            };
            Application.logMessageReceived += _logHandler;

            if (!ScenarioFastMode.Apply(job.Options.Mode))
                throw new InvalidOperationException("fast mode '" + job.Options.Mode + "' refused");

            job.Trace.EmitMeta(job.Options.Mode);
            if (job.Generated != null)
                job.Trace.Emit("generated").Set("info", job.Generated.Info);
            if (job.Campaign != null)
            {
                job.Trace.Emit("leg").Set("number", job.Leg.Number).Set("day", job.Leg.Day).Set("fight", job.Leg.FightOfDay).Set("fightsToday", job.Leg.FightsToday)
                    .Set("partyLevel", job.Leg.PartyLevel).Set("gold", job.LegRecord.GoldStart).Set("stash", job.LegRecord.StashStart);
                // The party as the leg gets it (gameplay loop step 9), so that a change between two fights moves the next leg's hash.
                job.Trace.Emit("party").Set("heroes", job.LegRecord.Start.Select(CampaignStats.EventLine).ToList());
            }
            foreach (ActorSpec spec in def.Actors)
                if (!spec.Source.IsAdopted)
                    job.Trace.EmitActor(spec.Key, job.Ctx.Actors[spec.Key], spec);
            // The soak's NPC item-use column (batch 15 step 1): what each enemy holds now. A read only: no event, no die.
            // A failure here only costs the statistics column (a job note, outside the hash), never the job's verdict.
            if (def.Tags.Contains(SoakStats.Tag))
            {
                try
                {
                    var held = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (ActorSpec spec in def.Actors)
                        if (!spec.Source.IsAdopted && spec.Team == CharacterTeam.Enemy && job.Ctx.Actors.TryGetValue(spec.Key, out CharacterController c) && c != null)
                            held[spec.Key] = SoakStats.ItemUsesHeld(c);
                    job.SoakItemUsesAtStart = held;
                }
                catch (Exception ex)
                {
                    job.SoakItemUsesAtStart = null;
                    job.Notes.Add("npc columns (start): " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            // Only a non-default difficulty or a personality warning adds a note, so a scenario with neither keeps its hash.
            if (job.Difficulty != AIService.AIDifficultyLevel.Normal)
                job.Ctx.Note("ai difficulty " + job.Difficulty);
            foreach (string warning in job.Ctx.PersonalityWarnings)
                job.Ctx.Note("personality warning: " + warning);
        }

        /// <summary>
        /// Gives <paramref name="c"/> the personality of <paramref name="spec"/> (ActorSpec.Personality; batch 14 step 4),
        /// replacing the one its definition built; an empty spec removes it (a "-plain" twin). Validated as a definition's
        /// is (PersonalityFactory, with the spawn's own spells test, GameManager.HasCastableSpellForPersonality); its warning is logged and kept in ScenarioContext.PersonalityWarnings, and each becomes
        /// a trace note once the trace is installed.
        /// </summary>
        private static void ApplyPersonality(ScenarioJob job, ActorSpec spec, CharacterController c)
        {
            string owner = spec.Source != null && !string.IsNullOrEmpty(spec.Source.NpcId) ? spec.Source.NpcId + " (" + spec.Key + ")" : spec.Key;
            c.Personality = DND35.AI.Personality.PersonalityFactory.Create(spec.Personality, c.Stats, owner,
                warning =>
                {
                    job.Ctx.PersonalityWarnings.Add(warning);
                    Debug.LogWarning(warning);
                },
                hasCastableSpell: GameManager.HasCastableSpellForPersonality(
                    spec.Source != null && spec.Source.Kind == ActorSourceKind.Npc ? NPCDatabase.Get(spec.Source.NpcId) : null, c));
        }

        private bool IsProfileInUse(DND35.AI.AIProfile profile)
        {
            if (_createdProfiles.Contains(profile))
                return true;
            foreach (KeyValuePair<CharacterController, (CharacterTeam team, bool controllable, DND35.AI.AIProfile profile)> kv in _savedControl)
                if (kv.Value.profile == profile)
                    return true;
            foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include))
                if (cc != null && cc.aiProfile == profile)
                    return true;
            return false;
        }

        /// <summary>
        /// Answers an open counter-trip prompt (a controllable defender after a failed trip, PHB p.158, CMB-079) through
        /// the same answer the prompt's buttons give, as the scenario says (<see cref="ScenarioDef.CounterTripAnswers"/>;
        /// trip back by default), and notes it in the trace. It can open on any turn, so it is answered here, not by a step.
        /// </summary>
        private static void HandleCounterTripPrompt(ScenarioJob job, GameManager gm)
        {
            CharacterController defender = gm.Harness_PendingCounterTripDefender;
            if (defender == null)
                return;

            string key = job.Trace != null ? job.Trace.KeyOf(defender) : null;
            bool tripBack = key == null || !job.Def.CounterTripAnswers.TryGetValue(key, out bool answer) || answer;
            bool answered = gm.Harness_AnswerCounterTrip(tripBack);
            job.Ctx?.Note("counter-trip prompt for " + (key ?? "?") + " answered " + (tripBack ? "TripBack" : "Decline") + (answered ? string.Empty : " (not open)"));
        }

        /// <summary>
        /// Answers an open escape-opposition prompt (a controllable grappler whose opponent tries to escape, PHB p.156, D10)
        /// as the scenario says (<see cref="ScenarioDef.EscapeOppositionAnswers"/>; oppose by default), and notes it.
        /// </summary>
        private static void HandleEscapeOppositionPrompt(ScenarioJob job, GameManager gm)
        {
            CharacterController grappler = gm.Harness_PendingEscapeOppositionGrappler;
            if (grappler == null)
                return;

            string key = job.Trace != null ? job.Trace.KeyOf(grappler) : null;
            bool oppose = key == null || !job.Def.EscapeOppositionAnswers.TryGetValue(key, out bool answer) || answer;
            bool answered = gm.Harness_AnswerEscapeOpposition(oppose);
            job.Ctx?.Note("escape-opposition prompt for " + (key ?? "?") + " answered " + (oppose ? "Oppose" : "Allow") + (answered ? string.Empty : " (not open)"));
        }

        /// <summary>
        /// Answers an open readied-action prompt (a player-run readier whose trigger fired, PHB p.160; combat basics step 17)
        /// as the scenario says (<see cref="ScenarioDef.ReadiedActionAnswers"/>; take by default), and notes it.
        /// </summary>
        private static void HandleReadiedActionPrompt(ScenarioJob job, GameManager gm)
        {
            CharacterController readier = gm.Harness_PendingReadiedActionReadier;
            if (readier == null)
                return;

            string key = job.Trace != null ? job.Trace.KeyOf(readier) : null;
            bool take = key == null || !job.Def.ReadiedActionAnswers.TryGetValue(key, out bool answer) || answer;
            bool answered = gm.Harness_AnswerReadiedAction(take);
            job.Ctx?.Note("readied-action prompt for " + (key ?? "?") + " answered " + (take ? "Take" : "Decline") + (answered ? string.Empty : " (not open)"));
        }

        /// <summary>
        /// Answers an open overrun prompt (a controllable defender an overrunner reaches, PHB p.157 step 2, D11) as the
        /// scenario says (<see cref="ScenarioDef.OverrunResponseAnswers"/>; block by default), and notes it.
        /// </summary>
        private static void HandleOverrunResponsePrompt(ScenarioJob job, GameManager gm)
        {
            CharacterController defender = gm.Harness_PendingOverrunResponseDefender;
            if (defender == null)
                return;

            string key = job.Trace != null ? job.Trace.KeyOf(defender) : null;
            bool block = key == null || !job.Def.OverrunResponseAnswers.TryGetValue(key, out bool answer) || answer;
            bool answered = gm.Harness_AnswerOverrunResponse(block);
            job.Ctx?.Note("overrun-response prompt for " + (key ?? "?") + " answered " + (block ? "Block" : "Avoid") + (answered ? string.Empty : " (not open)"));
        }

        /// <summary>
        /// Answers an open acid-spray menu (a controllable giant bombardier beetle attacked or disturbed where the resolving
        /// path can wait, MM p.285, D1; GameManager.PromptAttackedReaction) through the menu's own option buttons, as the
        /// scenario says (<see cref="ScenarioDef.AttackedReactionAnswers"/>; spray by default), and notes it (grouped AI
        /// turns step 10).
        /// </summary>
        private static void HandleAttackedReactionPrompt(ScenarioJob job, GameManager gm)
        {
            CharacterController reactor = gm.Harness_PendingAttackedReactionReactor;
            if (reactor == null || gm.CombatUI == null)
                return;

            string key = job.Trace != null ? job.Trace.KeyOf(reactor) : null;
            bool spray = key == null || !job.Def.AttackedReactionAnswers.TryGetValue(key, out bool answer) || answer;
            string reaction = GameManager.AcidSprayReactionName;
            UnityEngine.UI.Button option = gm.CombatUI.Harness_FindSpecialStyleOption(spray ? reaction + ":" : "No " + reaction);
            bool answered = option != null && option.interactable;
            if (answered)
            {
                option.onClick.Invoke();
                job.Ctx?.Note("attacked-reaction prompt for " + (key ?? "?") + " answered " + (spray ? "Spray" : "Decline"));
                return;
            }
            // No usable option: close the menu the way a player declines (PromptAttackedReaction's wait sees the menu gone,
            // so the reaction is declined), and note it once; the menu is closed, so a later tick does not see it again.
            gm.CombatUI.HideSpecialStyleSelectionMenu();
            job.Ctx?.Note("attacked-reaction prompt for " + (key ?? "?") + " had no usable " + (spray ? "Spray" : "Decline") + " option; declined");
        }

        private static void HandleUiTurn(ScenarioJob job, GameManager gm)
        {
            UiTurnDriver ui = job.Ui;
            if (ui == null)
                return;
            ui.Tick(gm);
            if (ui.Done && job.Ui == ui)
                job.Ui = null;
        }

        /// <summary>
        /// The live half of a soak job's NPC columns (batch 15 step 1, SoakStats.NpcColumns), read before the cleanup: the
        /// slots each Enemy-team actor the spawn gave spellcasting can still cast, and the consumable uses spent since the
        /// start. Reads only; nothing reaches the trace.
        /// </summary>
        private static SoakStats.NpcLive SoakNpcLive(ScenarioJob job)
        {
            var live = new SoakStats.NpcLive();
            foreach (ActorSpec spec in job.Def.Actors)
            {
                if (spec.Source.IsAdopted || spec.Team != CharacterTeam.Enemy || !job.Ctx.Actors.TryGetValue(spec.Key, out CharacterController c) || c == null)
                    continue;
                NPCDefinition def = spec.Source.Kind == ActorSourceKind.Npc ? NPCDatabase.Get(spec.Source.NpcId) : null;
                if (def != null && GameManager.HasCastableSpellForPersonality(def, c))
                    live.SlotsLeftAtEnd += SoakStats.SlotsLeft(c);
                if (job.SoakItemUsesAtStart != null && job.SoakItemUsesAtStart.TryGetValue(spec.Key, out int atStart))
                    live.ItemUses += Math.Max(0, atStart - SoakStats.ItemUsesHeld(c));
            }
            return live;
        }

        private JobResult Finalize(ScenarioJob job, GameManager gm)
        {
            var result = new JobResult
            {
                Id = job.Def.Id,
                Seed = job.Seed,
                Rep = job.Rep,
                Outcome = job.Outcome,
                Reason = job.OutcomeReason
            };
            result.Notes.AddRange(job.Notes);

            if (job.Trace == null)
            {
                result.Verdict = VerdictRules.IsErrorOutcome(job.Outcome) ? Verdict.Error : Verdict.Inconclusive;
                return result;
            }

            job.Checks.CheckHookErrors();
            ScenarioTrace trace = job.Trace;
            trace.Emit("end").Set("outcome", job.Outcome).Set("reason", job.OutcomeReason).Set("final", trace.SnapshotAll())
                 .Set("wallSec", Time.realtimeSinceStartup - job.StartRealtime);

            var view = new TraceView(trace.Events, job.Outcome, job.OutcomeReason, trace.SpecialRecords);
            foreach (Expectation e in job.Def.Expectations)
            {
                ExpectResult r;
                try
                {
                    r = e.Check(view);
                }
                catch (Exception ex)
                {
                    r = ExpectResult.Fail("check threw " + ex.GetType().Name + ": " + ex.Message);
                }
                if (r.Status == null)
                    r = ExpectResult.Inconclusive("check returned no status");
                job.ExpectationResults.Add(new KeyValuePair<Expectation, ExpectResult>(e, r));
                TraceEvent expectation = trace.Emit("expectation").Set("name", e.Name).Set("status", r.Status).Set("detail", r.Detail)
                     .Set("xfail", e.XFailIssue).Set("seqs", r.Seqs ?? new int[0]);
                // Set only for a pin, so the expectation events (and hashes) of every other scenario stay as they were.
                if (!string.IsNullOrEmpty(e.KnownIssue))
                    expectation.Set("known", e.KnownIssue);
                result.Expectations.Add((string.IsNullOrEmpty(e.XFailIssue) ? "" : "[xfail " + e.XFailIssue + "] ")
                    + (string.IsNullOrEmpty(e.KnownIssue) ? "" : "[known " + e.KnownIssue + "] ")
                    + r.Status.ToUpperInvariant() + " " + e.Name + ": " + r.Detail);
            }

            result.Verdict = VerdictRules.Compute(job.Outcome, job.ExpectationResults, job.Unwaived, job.Waived, job.HookErrorViolations);
            trace.Emit("verdict").Set("verdict", result.Verdict).Set("unwaived", job.Unwaived).Set("waived", job.Waived).Set("hookErrors", job.HookErrorViolations);
            // Last, so a leak shifts no other event's seq (the hash leaves these events out).
            foreach (ScenarioJob.LogLeakFind leak in job.LogLeakFinds)
            {
                TraceEvent le = trace.Emit("log-leak").Set("destroyed", leak.Destroyed).Set("when", leak.When)
                     .Set("atF", leak.AtF).Set("atR", leak.AtR);
                if (leak.Holders >= 0)
                    le.Set("holders", leak.Holders).Set("lines", leak.Lines);
            }

            foreach (TraceEvent v in trace.Events)
            {
                if (v.Ev != "violation" || result.Violations.Count >= 50)
                    continue;
                string by = v.Str("waivedBy");
                result.Violations.Add((by != null ? "[" + by + "] " : "") + v.Str("inv") + ": " + v.Str("detail"));
            }

            result.Rounds = trace.Events.Where(e => e.Ev == "round").Select(e => e.Int("n")).DefaultIfEmpty(0).Max();
            result.Events = trace.Events.Count;
            if (job.Generated != null)
                result.Generated = job.Generated.Info;
            if (job.Def.Tags.Contains(SoakStats.Tag))
            {
                // The live reads are statistics only: a failure leaves the live columns at 0 with a note (outside the
                // hash) instead of turning the job into a finalize error without a hash.
                SoakStats.NpcLive live = null;
                try { live = SoakNpcLive(job); }
                catch (Exception ex) { result.Notes.Add("npc columns (end): " + ex.GetType().Name + ": " + ex.Message); }
                result.Soak = SoakStats.ForJob(trace.Events, job.Outcome, result.Rounds, trace.CastStageRecords, live, trace.SpecialRecords);
                result.FoeSquares = trace.FoeSquares?.Rows;
                foreach (FoeSquareCount.RoundRow row in result.FoeSquares ?? new List<FoeSquareCount.RoundRow>())
                {
                    row.Id = result.Id;
                    row.Seed = result.Seed;
                    row.Rep = result.Rep;
                }
            }
            List<string> lines = trace.HashLines();
            result.Hash = ScenarioTrace.Hash(lines);
            global::ActionContext.ClearProbe();
            if (job.Information != InformationMode.Open || job.InfoPaired)
                result.Information = job.Information.ToString().ToLowerInvariant();
            // An AI action at a foe its actor did not know of fails the job (batch 17 step 15b); outside the trace and its hash.
            result.NamesLeft = trace.NamesLeft;
            result.UnknownTargetCount = global::UnknownTargets.Total;
            result.UnknownTargetLines.AddRange(global::UnknownTargets.Lines);
            if (result.UnknownTargetCount > 0)
            {
                result.Notes.Add("unknown targets: " + result.UnknownTargetCount + " AI action(s) aimed at a foe the actor does not know of");
                if (result.Verdict != Verdict.Error)
                    result.Verdict = Verdict.Fail;
            }
            result.ActionSetTotal = global::ActionSetShadow.Total;
            result.ActionSetAiRun = global::ActionSetShadow.AiRunTotal;
            result.ActionSetProbe = global::ActionSetShadow.ProbeTotal;
            result.ActionSetCounts = new Dictionary<string, int>(global::ActionSetShadow.Counts.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> kv in global::ActionSetShadow.Counts)
                result.ActionSetCounts[kv.Key] = kv.Value;
            result.ActionSetAiRunCounts = new Dictionary<string, int>(global::ActionSetShadow.AiRunCounts.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> kv in global::ActionSetShadow.AiRunCounts)
                result.ActionSetAiRunCounts[kv.Key] = kv.Value;
            result.ActionSetLines = new List<string>(global::ActionSetShadow.Lines);
            result.ActionSetAiRunLines = new List<string>(global::ActionSetShadow.AiRunLines);
            RecordAiTiming(job, result);
            RecordAiTrace(result);

            string slug = Slug(job.Def.Id) + "__s" + job.Seed + (job.Reps > 1 ? "__r" + job.Rep : "");
            string path = Path.Combine(RunDir, slug + ".jsonl");
            trace.WriteJsonl(path);
            result.Path = path.Replace('\\', '/');
            // Grouping (grouped AI turns step 9): the job's group record, its expectations and the groups.jsonl sidecar.
            RecordGrouping(job, result, slug);
            // The presentation sidecar's lines, kept before WritePresentation stops the recording (a pair's rep 2 compares them).
            List<string> presentation = new List<string>(global::PresentationTrace.Lines);
            // The sidecars' notes go on the result: job.Notes was copied into it above.
            WriteCastStages(job, slug, result.Notes);
            WriteSpecialMarks(job, slug, result.Notes);
            WritePresentation(slug, result.Notes);

            string repKey = job.Def.Id + "|" + job.Seed;
            if (job.Paired)
            {
                if (job.Rep == 1)
                    _firstRepPresentation[repKey] = presentation;
                else if (_firstRepPresentation.TryGetValue(repKey, out List<string> firstPresentation))
                    result.PresentationCheck = PresentationCompare.Compare(firstPresentation, presentation);
                else
                    result.PresentationCheck = PresentationCompare.InconclusivePrefix + "no rep 1 presentation";
            }
            if (job.Reps > 1)
            {
                if (job.Rep == 1)
                {
                    _firstRepLines[repKey] = lines;
                    _firstRepHash[repKey] = result.Hash;
                }
                else if (_firstRepHash.TryGetValue(repKey, out string firstHash))
                {
                    if (firstHash == result.Hash)
                    {
                        result.RepeatCheck = "same";
                    }
                    else
                    {
                        // A pair's reps differ only by grouping: a hash that moves is grouping changing a rules outcome
                        // (a hidden frame or time dependency), not a nondeterministic game.
                        result.RepeatCheck = job.Paired ? RepeatDiffersGrouping : job.InfoPaired ? RepeatDiffersInformation : "differs";
                        List<string> first = _firstRepLines[repKey];
                        int n = Math.Min(first.Count, lines.Count);
                        int diff = n + 1;
                        for (int i = 0; i < n; i++)
                        {
                            if (first[i] != lines[i])
                            {
                                diff = i + 1;
                                break;
                            }
                        }
                        result.FirstDiffSeq = diff;
                    }
                }
                // The last rep has been compared: drop the rep 1 copies, so a long pair sweep holds at most one at a time.
                if (job.Rep >= job.Reps)
                {
                    _firstRepLines.Remove(repKey);
                    _firstRepHash.Remove(repKey);
                    _firstRepPresentation.Remove(repKey);
                }
            }
            return result;
        }

        /// <summary>RepeatCheck of a group=pair whose trace hashes differ: grouping changed a rules outcome.</summary>
        public const string RepeatDiffersGrouping = "differs (grouping)";

        /// <summary>RepeatCheck of an info=pair whose trace hashes differ: what a creature is told changed a rules outcome (DC3).</summary>
        public const string RepeatDiffersInformation = "differs (information)";

        /// <summary>Every step has its own guard: one failing restore must not skip the others or end the run.</summary>
        private void Cleanup(ScenarioJob job, GameManager gm)
        {
            job.Halting = true;
            if (_logHandler != null)
            {
                Application.logMessageReceived -= _logHandler;
                _logHandler = null;
            }
            if (!job.CampaignGoesOn)
                StopWatchingBetweenFights();
            try { job.Trace?.Uninstall(); } catch (Exception ex) { job.Notes.Add("uninstall: " + ex.Message); }
            try { ScenarioHooks.ClearAll(); } catch (Exception ex) { job.Notes.Add("clear hooks: " + ex.Message); }
            // Every job end stops the presentation recording, whichever exit it took (Finalize and ErrorResult stop it
            // after their write; a job with no trace never wrote one), so no later job, suite or hand play runs with it on.
            global::PresentationTrace.Stop();

            // While a campaign goes on nothing of the world is touched: no reset, and no second rest (it would count as another day).
            if (!job.Options.Keep && !job.CampaignGoesOn && gm != null && gm.Harness_IsReady() && job.Outcome != Outcome.Contaminated)
            {
                try { gm.Harness_HaltCombat("cleanup"); } catch (Exception ex) { job.Notes.Add("cleanup halt: " + ex.Message); }
                try
                {
                    string err = gm.Harness_ResetWorld("cleanup " + job.Def.Id);
                    if (err != null)
                    {
                        job.Notes.Add("cleanup reset: " + err);
                        SessionDirty = true;
                        DirtyReason = "dirty reset after " + job.Def.Id + ": " + err;
                    }
                }
                catch (Exception ex) { job.Notes.Add("cleanup reset: " + ex.Message); }
                try { gm.Harness_RestorePartyAfterCombat(); } catch (Exception ex) { job.Notes.Add("cleanup rest: " + ex.Message); }
                if (job.Campaign != null)
                    EndCampaign(job, gm);
            }
            if (job.Generated != null && job.Generated.Cleanup != null)
            {
                try { job.Generated.Cleanup(); }
                catch (Exception ex) { job.Notes.Add("generated cleanup: " + ex.Message); }
            }

            foreach (KeyValuePair<CharacterController, (CharacterTeam team, bool controllable, DND35.AI.AIProfile profile)> kv in _savedControl)
            {
                if (kv.Key == null)
                    continue;
                try
                {
                    kv.Key.ConfigureTeamControl(kv.Value.team, kv.Value.controllable);
                    kv.Key.aiProfile = kv.Value.profile;
                    kv.Key.PriorityTargetName = null;
                    kv.Key.Personality = null; // a harness personality never outlives its job (batch 14 step 4)
                }
                catch (Exception ex)
                {
                    job.Notes.Add("restore control of " + kv.Key.name + ": " + ex.Message);
                    SessionDirty = true;
                    DirtyReason = "control restore failed after " + job.Def.Id + ": " + ex.Message;
                }
            }
            _savedControl.Clear();
            foreach (Object p in _createdProfiles)
            {
                try { if (p != null) Destroy(p); }
                catch (Exception ex) { job.Notes.Add("destroy profile: " + ex.Message); }
            }
            _createdProfiles.Clear();
            LightField.Clear(); // no scenario's light outlives its job (batch 17 step 5)

            if (_randomSaved)
            {
                Random.state = _savedRandom;
                _randomSaved = false;
            }
            if (_hpModeSaved)
            {
                try { GameSettings.Instance.hpCalculationMode = _savedHpMode; }
                catch (Exception ex) { job.Notes.Add("restore HP mode: " + ex.Message); }
                _hpModeSaved = false;
            }
            if (_aiSpeedSaved)
            {
                try
                {
                    GameSettings.Instance.aiTurnSpeed = _savedAiSpeed;
                    CombatUI hud = GameManager.Instance != null ? GameManager.Instance.CombatUI : null;
                    if (hud != null) hud.RefreshAiSpeedButton();
                }
                catch (Exception ex) { job.Notes.Add("restore AI speed: " + ex.Message); }
                _aiSpeedSaved = false;
            }
            if (_groupingSaved)
            {
                try
                {
                    GameSettings.Instance.groupAiTurns = _savedGroupAiTurns;
                    global::CombatPresentation.Playback = _savedPlayback;
                    CombatUI groupHud = GameManager.Instance != null ? GameManager.Instance.CombatUI : null;
                    if (groupHud != null) groupHud.RefreshGroupAiTurnsButton();
                }
                catch (Exception ex) { job.Notes.Add("restore grouping: " + ex.Message); }
                _groupingSaved = false;
            }
            if (_informationSaved)
            {
                try
                {
                    GameSettings.Instance.information = _savedInformation;
                    CombatUI infoHud = GameManager.Instance != null ? GameManager.Instance.CombatUI : null;
                    if (infoHud != null) infoHud.RefreshInformationButton();
                }
                catch (Exception ex) { job.Notes.Add("restore information: " + ex.Message); }
                _informationSaved = false;
            }
            if (_difficultyService != null)
            {
                try { _difficultyService.DifficultyOverride = _savedDifficultyOverride; }
                catch (Exception ex) { job.Notes.Add("restore AI difficulty: " + ex.Message); }
                _difficultyService = null;
            }
            try { ScenarioFastMode.Restore(); }
            catch (Exception ex) { job.Notes.Add("restore fast mode: " + ex.Message); }
        }

        /// <summary>
        /// Writes the job's cast stages (CastStageTrace, batch 11) to &lt;RunDir&gt;/&lt;jobId&gt;/caststages.jsonl, where the
        /// job id is the trace file's name without .jsonl. Only jobs that marked a stage get the file; it is not hashed,
        /// and a failed write is a note on <paramref name="notes"/> (the job result's, which already holds the job's notes),
        /// never a verdict change.
        /// </summary>
        private void WriteCastStages(ScenarioJob job, string jobId, List<string> notes)
        {
            if (job.Trace == null || job.Trace.CastStageCount == 0)
                return;
            try
            {
                job.Trace.WriteCastStages(Path.Combine(RunDir, jobId, CastStagesFileName));
            }
            catch (Exception ex)
            {
                notes.Add("caststages write: " + ex.Message);
            }
        }

        /// <summary>
        /// Writes the job's special-ability and flight marks (SpecialTrace.Mark, batch 16 step 1) to
        /// &lt;RunDir&gt;/&lt;jobId&gt;/special-marks.jsonl, beside caststages.jsonl. Only jobs that recorded a mark get the file
        /// (none before the batch 16 step that builds an ability adds its marks); it is not hashed, and a failed write is a
        /// note, never a verdict change. Also notes the marks no soak column can count as intended
        /// (<see cref="SoakStats.SpecialMarkNote"/>): a kind without a column, or a mark of an "npc" column's kind whose
        /// actor the trace had not keyed.
        /// </summary>
        private void WriteSpecialMarks(ScenarioJob job, string jobId, List<string> notes)
        {
            if (job.Trace == null || job.Trace.SpecialRecords.Count == 0)
                return;
            try
            {
                job.Trace.WriteSpecialMarks(Path.Combine(RunDir, jobId, SpecialMarksFileName));
            }
            catch (Exception ex)
            {
                notes.Add("special-marks write: " + ex.Message);
            }
            string note = SoakStats.SpecialMarkNote(job.Trace.SpecialRecords);
            if (note != null)
                notes.Add(note);
        }

        /// <summary>
        /// Writes the job's presentation trace (global::PresentationTrace, grouped AI turns step 8) to
        /// &lt;RunDir&gt;/&lt;jobId&gt;/presentation.jsonl, beside caststages.jsonl and after the job's AI timing was taken, then
        /// stops the recording. Unhashed: step 9's PresentationCheck compares two runs' files (the log channel and each
        /// token's keyframes). The file is written when the job's trace recorded at least one line; a trace that faulted
        /// (PresentationTrace.FaultMessage: it stopped itself and wrote one "error" line) is still written, with a note. A
        /// failed write is a note on <paramref name="notes"/> (the job result's), never a verdict change; soak-rows.tsv is
        /// untouched.
        /// </summary>
        private void WritePresentation(string jobId, List<string> notes)
        {
            try
            {
                string fault = global::PresentationTrace.FaultMessage;
                if (fault != null)
                    notes.Add("presentation trace faulted (the rest of the job ran untraced): " + fault);
                if ((global::PresentationTrace.Recording || fault != null) && global::PresentationTrace.Lines.Count > 0)
                    global::PresentationTrace.Write(Path.Combine(RunDir, jobId, PresentationFileName));
            }
            catch (Exception ex)
            {
                notes.Add("presentation write: " + ex.Message);
            }
            finally
            {
                global::PresentationTrace.Stop();
            }
        }

        /// <summary>
        /// The names that the combat log of the run's fair jobs did not hide (batch 17 step 22d): "namesLeft" in summary.json (lines and jobs)
        /// and names-left.tsv, one row per kind of line, the most frequent first. Nothing when there are none.
        /// </summary>
        private void WriteNamesLeft(JsonObj summary)
        {
            List<JobResult> jobs = Results.Where(r => r.NamesLeft != null && r.NamesLeft.Count > 0).ToList();
            if (jobs.Count == 0)
                return;
            var rows = jobs.SelectMany(r => r.NamesLeft.Select(n => (Line: n.Key, Lines: n.Value, Job: r.Id + " s" + r.Seed)))
                .GroupBy(x => x.Line).Select(g => (Line: g.Key, Lines: g.Sum(x => x.Lines), Jobs: g.Count(), First: g.First().Job))
                .OrderByDescending(x => x.Lines).ThenBy(x => x.Line, StringComparer.Ordinal).ToList();
            summary.Set("namesLeft", new JsonObj().Set("lines", rows.Sum(x => x.Lines)).Set("kinds", rows.Count).Set("jobs", jobs.Count));
            try
            {
                Json.WriteFileAtomic(Path.Combine(RunDir, "names-left.tsv"), "#lines\tjobs\tfirst\tline\n"
                    + string.Concat(rows.Select(x => x.Lines + "\t" + x.Jobs + "\t" + x.First + "\t" + x.Line + "\n")));
            }
            catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] names left: " + ex.Message); }
        }

        /// <summary>
        /// The grouping problems of a run as "id s(seed) r(rep): text" (summary.json's groupCheckFailures,
        /// presentationDiffs and groupingDiffs; a job's own verdict does not show them); null when none.
        /// </summary>
        private List<string> GroupingIds(Func<JobResult, bool> pick, Func<JobResult, string> text)
        {
            var ids = Results.Where(pick).Select(r => r.Id + " s" + r.Seed + " r" + r.Rep + ": " + text(r)).ToList();
            return ids.Count > 0 ? ids : null;
        }

        /// <summary>
        /// Halts combat after the presentation caught up (grouped AI turns step 9): the halt's Clear drops the queue, so the
        /// lines and keyframes a group still held are applied first and the job's presentation trace is complete, as with
        /// grouping off. Used for every halt a job takes before its result (Decide with haltNow, the runner's halt, a
        /// runner failure).
        /// </summary>
        internal static void HaltCaughtUp(GameManager gm, string reason)
        {
            if (gm == null)
                return;
            try { global::CombatPresentation.CatchUpNow(); }
            catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] presentation catch-up before the halt: " + ex.Message); }
            gm.Harness_HaltCombat(reason);
        }

        /// <summary>The per-job group record (grouped AI turns step 9; unhashed).</summary>
        public const string GroupsFileName = "groups.jsonl";

        /// <summary>
        /// The job's grouping (grouped AI turns step 9): JobResult.Grouping and Groups, the scenario's group expectations
        /// (ScenarioBuilder.ExpectGroups, checked here on a grouping-on job against the in-memory group record into
        /// JobResult.GroupCheck, never a trace event) and the groups.jsonl sidecar beside caststages.jsonl (one line per
        /// group: id, lanes as round and actor, stop kind and seq, the window stops (step 10), beats, the beats still to play
        /// at the close, playback seconds). A CatchUp fallback (step 10) is a note. A failed write is a note.
        /// </summary>
        private void RecordGrouping(ScenarioJob job, JobResult result, string jobId)
        {
            IReadOnlyList<global::GroupRecord> groups = global::CombatPresentation.GroupLog;
            if (job.GroupOn || job.Paired)
            {
                result.Grouping = job.GroupOn ? "on" : "off";
                result.Groups = groups.Count;
            }
            if (job.GroupOn && job.Def.GroupExpectations.Count > 0)
            {
                var failures = new List<string>();
                foreach (GroupExpectation e in job.Def.GroupExpectations)
                {
                    string problem;
                    try { problem = e.Check(groups); }
                    catch (Exception ex) { problem = "check threw " + ex.GetType().Name + ": " + ex.Message; }
                    if (problem != null)
                        failures.Add(e.Name + ": " + problem);
                }
                result.GroupCheck = failures.Count == 0 ? "pass" : "fail: " + string.Join("; ", failures);
            }
            // The S3 fallback (grouped AI turns step 10): a CatchUp-class prompt shown while the presentation held or was
            // behind is unexpected; each one is a job note (summary.json only, never a trace event).
            foreach (string method in global::CombatPresentation.CatchUpFallbacks)
            {
                result.Notes.Add("presentation fallback: " + method + " caught the playback up");
                result.PresentationFallbacks.Add(method);
            }
            if (groups.Count == 0)
                return;
            try
            {
                var sb = new StringBuilder();
                foreach (global::GroupRecord g in groups)
                {
                    var o = new JsonObj();
                    var stops = new List<string>();
                    foreach (global::StopMark s in g.Stops)
                        stops.Add(s.Kind + ":" + s.Actor + "@" + s.Seq + (s.Lane != null ? " in " + s.Lane : string.Empty));
                    o.Set("id", g.Id).Set("lanes", new List<string>(g.Lanes)).Set("stop", g.Stop.HasValue ? g.Stop.Value.ToString() : "open")
                     .Set("stops", stops)
                     .Set("openSeq", g.OpenSeq).Set("closeSeq", g.CloseSeq).Set("beats", g.Beats).Set("pendingAtClose", g.PendingAtClose)
                     .Set("windowBreaks", g.WindowBreaks).Set("playbackSec", (float)Math.Round(g.PlaybackSeconds, 3));
                    sb.Append(Json.Serialize(o)).Append('\n');
                }
                string file = Path.Combine(RunDir, jobId, GroupsFileName);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, sb.ToString());
            }
            catch (Exception ex)
            {
                result.Notes.Add("groups write: " + ex.Message);
            }
        }

        /// <summary>Turns over the decision-time budget named one by one in a job's notes; the rest are counted.</summary>
        public const int MaxAiTimingNotes = 5;

        /// <summary>
        /// The job's AI decision time (batch 14 step 1, docs/TESTING.md 3.5): the timer's turns (an open turn, whose
        /// coroutine the job's end stopped, is closed as unclosed) into <see cref="JobResult.AiTiming"/> and the rows of
        /// ai-timing.tsv. A turn whose decisions took more than <see cref="global::AiDecisionTimer.WarnMs"/> is a Notes
        /// warning, never a Fail; nothing here reaches the trace or its hash.
        /// </summary>
        private static void RecordAiTiming(ScenarioJob job, JobResult result)
        {
            global::AiDecisionTimer.FlushOpenTurns();
            IReadOnlyList<global::AiDecisionTimer.TurnSample> turns = global::AiDecisionTimer.Completed;
            // Time a scope charged to no open turn (a decision made outside ExecuteNPCTurn's records): reported, never hidden.
            var outside = new JsonObj();
            double outsideTotal = 0.0;
            foreach (AiTimeBucket b in (AiTimeBucket[])Enum.GetValues(typeof(AiTimeBucket)))
            {
                double ms = global::AiDecisionTimer.OutsideMs(b);
                outside.Set(b.ToString(), ms);
                outsideTotal += ms;
            }
            result.AiOutsideMs = outsideTotal;
            if (turns.Count == 0 && outsideTotal <= 0.0)
                return;
            // The warm-up is the first job of the session whose AI turns ran decision code (a turn with time above 0), not
            // merely the first to start a fight: a job that ends before any decision (smoke/boot's 0 ms unclosed turn, soak
            // seeds 24 and 36) passes it on.
            if (!_aiWarmUpTaken && turns.Any(t => t.Ticks > 0))
            {
                job.WarmUp = true;
                _aiWarmUpTaken = true;
            }
            result.AiTurns = SoakStats.RowsFor(result.Id, result.Seed, result.Rep, job.WarmUp, turns);
            result.AiTiming = SoakStats.JobTiming(result.AiTurns, job.WarmUp);
            result.AiTiming.Set("outsideMs", outside);
            if (global::AiDecisionTimer.Dropped > 0)
                result.AiTiming.Set("dropped", global::AiDecisionTimer.Dropped);
            int over = 0;
            foreach (SoakStats.TimingRow r in result.AiTurns)
            {
                if (r.Ms <= global::AiDecisionTimer.WarnMs)
                    continue;
                over++;
                if (over <= MaxAiTimingNotes)
                    result.Notes.Add("ai-timing warning: " + r.Actor + "'s round " + r.Round + " decisions took "
                        + r.Ms.ToString("0.#", CultureInfo.InvariantCulture) + " ms, over the "
                        + global::AiDecisionTimer.WarnMs.ToString("0", CultureInfo.InvariantCulture) + " ms budget"
                        + (job.WarmUp ? " (warm-up job)" : "") + "; a warning, never a Fail");
            }
            if (over > MaxAiTimingNotes)
                result.Notes.Add("ai-timing warning: " + (over - MaxAiTimingNotes) + " more turns over the budget");
        }

        /// <summary>
        /// The job's decision trace (batch 14 step 1) into <see cref="JobResult.AiTrace"/>: the turns recorded, the counts
        /// per "site: verdict" and the collapsed lines of the ring (its last <see cref="global::AiDecisionTrace.RingSize"/>
        /// turns). The trace's Debug.Log lines are dropped under the harness's fast mode, so summary.json is where to read
        /// it; nothing here reaches the trace or its hash.
        /// </summary>
        private static void RecordAiTrace(JobResult result)
        {
            if (global::AiDecisionTrace.TurnsRecorded == 0)
                return;
            var counts = new JsonObj();
            foreach (KeyValuePair<string, int> kv in global::AiDecisionTrace.Counts.OrderBy(k => k.Key, StringComparer.Ordinal))
                counts.Set(kv.Key, kv.Value);
            List<string> lines = global::AiDecisionTrace.Ring.Select(t => t.Collapsed()).ToList();
            result.AiTrace = new JsonObj().Set("turns", global::AiDecisionTrace.TurnsRecorded).Set("counts", counts).Set("lines", lines);
        }

        /// <summary>The per-job cast-stage side file (Logs/Scenarios/&lt;runId&gt;/&lt;jobId&gt;/caststages.jsonl).</summary>
        public const string CastStagesFileName = "caststages.jsonl";

        /// <summary>The per-job special-mark side file (Logs/Scenarios/&lt;runId&gt;/&lt;jobId&gt;/special-marks.jsonl; batch 16 step 1; unhashed).</summary>
        public const string SpecialMarksFileName = "special-marks.jsonl";

        /// <summary>The job's presentation trace sidecar (grouped AI turns step 8; unhashed).</summary>
        public const string PresentationFileName = "presentation.jsonl";

        private static string Slug(string id)
        {
            var sb = new StringBuilder(id.Length);
            foreach (char c in id)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        // ── Status and summary ──────────────────────────────────────────

        internal JsonObj StatusObject()
        {
            var o = new JsonObj();
            o.Set("runId", RunId).Set("state", State.ToString().ToLowerInvariant())
             .Set("heartbeatUtc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))
             .Set("job", Math.Min(JobIndex + 1, Jobs.Count)).Set("jobs", Jobs.Count)
             .Set("frame", Time.frameCount)
             .Set("wallSec", Time.realtimeSinceStartup - _runStartRealtime);
            if (InterruptReason != null)
                o.Set("interrupted", InterruptReason);
            ScenarioJob job = Current;
            GameManager gm = GameManager.Instance;
            if (job != null)
            {
                o.Set("id", job.Def.Id).Set("seed", job.Seed).Set("rep", job.Rep)
                 .Set("round", gm != null ? gm.CurrentRound : 0)
                 .Set("jobFrames", Time.frameCount - job.StartFrame)
                 .Set("outcome", job.Outcome);
                if (job.Campaign != null)
                    o.Set("leg", job.Leg.Number).Set("day", job.Leg.Day).Set("phase", job.ResultRecorded ? "between fights" : job.Started ? "fight" : "setup");
                CharacterController cur = gm != null ? gm.CurrentCharacter : null;
                // TryKeyOf: a status write (timed by the wall clock) must never register an actor into the trace.
                if (cur != null && job.Trace != null)
                    o.Set("actor", job.Trace.TryKeyOf(cur) ?? cur.name).Set("controller", job.ControllerLabel(cur));
                if (job.Trace != null)
                    o.Set("events", job.Trace.Events.Count).Set("last", job.Trace.LastLines(5));
            }
            o.Set("totals", Totals());
            if (RunVerdict != null)
                o.Set("verdict", RunVerdict);
            if (LoadErrors.Count > 0)
                o.Set("loadErrors", LoadErrors);
            List<string> inconclusive = InconclusiveIds();
            if (inconclusive.Count > 0)
                o.Set("inconclusiveIds", inconclusive);
            o.Set("summaryPath", Path.Combine(RunDir ?? "", "summary.json").Replace('\\', '/'));
            if (SummaryError != null)
                o.Set("summaryError", SummaryError);
            if (SessionDirty)
                o.Set("needsFresh", true).Set("dirtyReason", DirtyReason);
            else if (Tests.Runner.StaticSuiteRunner.RanInPlayModeThisDomain)
                o.Set("needsFresh", true).Set("dirtyReason", "static suites ran in this Play session");
            return o;
        }

        /// <summary>Scenario ids whose seeds all came out Inconclusive: the run proved nothing for them.</summary>
        private List<string> InconclusiveIds()
            => Results.GroupBy(r => r.Id).Where(g => VerdictRules.Aggregate(g.Select(r => r.Verdict)) == Verdict.Inconclusive)
                      .Select(g => g.Key).ToList();

        private JsonObj Totals()
        {
            var t = new JsonObj();
            foreach (Verdict v in Enum.GetValues(typeof(Verdict)))
            {
                int n = Results.Count(r => r.Verdict == v);
                if (n > 0)
                    t.Set(v.ToString(), n);
            }
            return t;
        }

        /// <summary>
        /// The run's legal-set shadow record (batch 13 step 6, C8): the picks outside the legal set summed over the jobs,
        /// with each distinct "actionId: bar: reason" and the jobs it came up in. The regressions read this count (fast
        /// mode drops the "[ActionSet]" Debug.Log lines). Outside every trace hash. Since batch 14 step 10 (AI-080) the
        /// AI-run picks and the probes (scripted steps and fixtures) are counted apart: "aiRun" and "aiRunJobs" are the count
        /// that should be 0, "probe" the picks refused on purpose; each distinct entry has its "aiRun" picks too.
        /// </summary>
        private JsonObj ActionSetSummary()
        {
            var distinct = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var aiRunOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var jobsOf = new Dictionary<string, int>(StringComparer.Ordinal);
            int total = 0, aiRun = 0, probe = 0, jobs = 0, aiRunJobs = 0;
            foreach (JobResult r in Results)
            {
                if (r.ActionSetTotal <= 0 || r.ActionSetCounts == null)
                    continue;
                total += r.ActionSetTotal;
                aiRun += r.ActionSetAiRun;
                probe += r.ActionSetProbe;
                jobs++;
                if (r.ActionSetAiRun > 0)
                    aiRunJobs++;
                foreach (KeyValuePair<string, int> kv in r.ActionSetCounts)
                {
                    distinct.TryGetValue(kv.Key, out int n);
                    distinct[kv.Key] = n + kv.Value;
                    jobsOf.TryGetValue(kv.Key, out int j);
                    jobsOf[kv.Key] = j + 1;
                }
                if (r.ActionSetAiRunCounts != null)
                    foreach (KeyValuePair<string, int> kv in r.ActionSetAiRunCounts)
                    {
                        aiRunOf.TryGetValue(kv.Key, out int a);
                        aiRunOf[kv.Key] = a + kv.Value;
                    }
            }
            var counts = new JsonObj();
            foreach (KeyValuePair<string, int> kv in distinct)
            {
                aiRunOf.TryGetValue(kv.Key, out int a);
                counts.Set(kv.Key, new JsonObj().Set("picks", kv.Value).Set("aiRun", a).Set("jobs", jobsOf[kv.Key]));
            }
            return new JsonObj().Set("total", total).Set("aiRun", aiRun).Set("probe", probe).Set("distinct", distinct.Count)
                .Set("jobs", jobs).Set("aiRunJobs", aiRunJobs).Set("counts", counts);
        }

        internal void WriteStatus(bool force)
        {
            if (RunDir == null)
                return;
            if (!force && Time.realtimeSinceStartup - _lastStatusWrite < 1f)
                return;
            _lastStatusWrite = Time.realtimeSinceStartup;
            try
            {
                Json.WriteFileAtomic(Path.Combine(RunDir, "status.json"), Json.Serialize(StatusObject()));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioHarness] status.json: " + ex.Message);
            }
        }

        /// <summary>The campaigns with a leg begun, in order.</summary>
        private List<CampaignRun> StartedCampaigns()
            => Jobs.Where(j => j.Campaign != null && j.Campaign.Legs.Count > 0).Select(j => j.Campaign).Distinct().ToList();

        private void WriteSummary()
        {
            var byId = new JsonObj();
            foreach (IGrouping<string, JobResult> g in Results.GroupBy(r => r.Id))
            {
                Verdict agg = VerdictRules.Aggregate(g.Select(r => r.Verdict));
                var o = new JsonObj();
                o.Set("verdict", agg).Set("seeds", g.Select(r => r.Seed).Distinct().ToList())
                 .Set("verdicts", g.Select(r => r.Seed + (r.Rep > 1 ? "r" + r.Rep : "") + ":" + r.Verdict).ToList());
                byId.Set(g.Key, o);
            }

            var unused = new List<string>();
            var hits = new JsonObj();
            // Generated actors give each job its own copy of the definition; the waivers are shared, so one per id.
            var usedDefs = Jobs.Select(j => j.Def).GroupBy(d => d.Id).Select(g => g.First()).ToList();
            foreach (Waiver w in KnownIssueWaivers.Global)
            {
                string key = "global " + w;
                _waiverHits.TryGetValue(key, out int n);
                if (n == 0) unused.Add(key); else hits.Set(key, n);
            }
            foreach (ScenarioDef d in usedDefs)
                foreach (Waiver w in d.Waivers)
                {
                    string key = d.Id + " " + w;
                    _waiverHits.TryGetValue(key, out int n);
                    if (n == 0) unused.Add(key); else hits.Set(key, n);
                }

            bool interrupted = State == RunState.Interrupted;
            bool error = Results.Any(r => r.Verdict == Verdict.Error) || (Results.Count < Jobs.Count && !AbortRequested && !Options.Keep);
            bool fail = Results.Any(r => r.Verdict == Verdict.Fail);
            bool xpass = Results.Any(r => r.Verdict == Verdict.XPass);
            bool repeatDiff = Results.Any(r => r.RepeatCheck == "differs");
            // Grouping (step 9): a pair whose hashes differ is GROUPING-DIFFERS; one whose presentation differs is
            // PRESENTATION-DIFFERS; a presentation trace that faulted (an inconclusive check) is an ERROR; a failed group
            // expectation fails the run.
            bool groupingDiff = Results.Any(r => r.RepeatCheck == RepeatDiffersGrouping);
            bool informationDiff = Results.Any(r => r.RepeatCheck == RepeatDiffersInformation); // info=pair (batch 17 step 15b)
            bool presentationDiff = Results.Any(r => r.PresentationCheck != null && r.PresentationCheck.StartsWith("differs", StringComparison.Ordinal));
            bool presentationInconclusive = Results.Any(r => r.PresentationCheck != null && r.PresentationCheck.StartsWith(PresentationCompare.InconclusivePrefix, StringComparison.Ordinal));
            bool groupFail = Results.Any(r => r.GroupCheck != null && r.GroupCheck != "pass");
            fail = fail || groupFail;
            error = error || presentationInconclusive;
            // The frame check (probe=on): a decision used or ended with an answer that was no longer true.
            bool staleAnswers = Options.Probe && DND35.AI.Knowledge.FrameCheck.Found().Count > 0;
            // A catalog source that threw drops its remaining definitions, so the run may be a silent subset.
            bool loadError = LoadErrors.Count > 0;
            RunVerdict = interrupted ? "INTERRUPTED" : error ? "ERROR" : loadError ? "LOADERROR" : fail ? "FAIL" : xpass ? "XPASS" : repeatDiff ? "NONDETERMINISTIC" : groupingDiff ? "GROUPING-DIFFERS" : informationDiff ? "INFORMATION-DIFFERS" : presentationDiff ? "PRESENTATION-DIFFERS" : staleAnswers ? "STALE-ANSWERS" : AbortRequested ? "ABORTED" : "OK";
            List<string> inconclusiveIds = InconclusiveIds();
            if (RunVerdict == "OK" && inconclusiveIds.Count > 0)
                RunVerdict = "OK (" + inconclusiveIds.Count + " inconclusive)";

            // Jobs without a result (a dirty session, an abort or an interruption stopped the run), campaigns that were cut off
            // after a leg's result, before the next leg was listed, and how to resume them.
            List<ScenarioJob> notRun = Jobs.Where(j => !j.ResultRecorded).ToList();
            List<CampaignRun> campaigns = StartedCampaigns();
            List<CampaignRun> cutOff = campaigns.Where(c => c.IsCutOff && !notRun.Any(j => j.Campaign == c)).ToList();
            var notRunList = notRun.Select(j => j.Def.Id + " s" + j.Seed + (j.Reps > 1 ? " r" + j.Rep : ""))
                .Concat(cutOff.Select(c => c.Def.Id + " s" + c.Seed + (c.Rep > 1 ? " r" + c.Rep : "") + " (stopped after leg " + c.Legs.Count + ")")).ToList();
            JsonObj resume = null;
            if (notRunList.Count > 0)
            {
                resume = new JsonObj();
                bool adhoc = Filter != null && Filter.StartsWith("adhoc:", StringComparison.Ordinal);
                resume.Set("filter", adhoc ? null : string.Join(",", notRun.Select(j => j.Campaign != null ? j.Campaign.Def.Id : j.Def.Id).Concat(cutOff.Select(c => c.Def.Id)).Distinct()))
                      .Set("seeds", string.Join(",", notRun.Select(j => j.Seed).Concat(cutOff.Select(c => c.Seed)).Distinct()))
                      .Set("options", Options.ToString())
                      .Set("note", adhoc ? "an inline definition: pass the same definition to Start again" : "Start(filter, seeds, options) in a fresh Play session (filter and seeds cover every not-run pair, plus any finished pair they combine with)");
            }

            var s = new JsonObj();
            s.Set("runId", RunId).Set("verdict", RunVerdict).Set("filter", Filter).Set("seeds", SeedsText).Set("options", Options.ToString())
             .Set("utc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))
             .Set("jobs", Jobs.Count).Set("completed", Results.Count)
             .Set("aborted", AbortRequested ? AbortReason ?? "yes" : null)
             .Set("interrupted", InterruptReason)
             .Set("notRun", notRunList).Set("resume", resume)
             .Set("loadErrors", LoadErrors.Count > 0 ? LoadErrors : null)
             .Set("inconclusiveIds", inconclusiveIds)
             .Set("groupCheckFailures", GroupingIds(r => r.GroupCheck != null && r.GroupCheck != "pass", r => r.GroupCheck))
             .Set("presentationDiffs", GroupingIds(r => r.PresentationCheck != null && r.PresentationCheck != "same", r => r.PresentationCheck))
             .Set("groupingDiffs", GroupingIds(r => r.RepeatCheck == RepeatDiffersGrouping, r => "first diff at seq " + r.FirstDiffSeq))
             .Set("informationDiffs", GroupingIds(r => r.RepeatCheck == RepeatDiffersInformation, r => "first diff at seq " + r.FirstDiffSeq))
             .Set("infoPairLeftOut", LeftOutOfPair)
             .Set("unknownTargets", GroupingIds(r => r.UnknownTargetCount > 0, r => string.Join("; ", r.UnknownTargetLines)))
             // The S3 fallbacks over the run (step 10): unexpected, a warning only, never part of the verdict.
             .Set("presentationFallbackCount", Results.Sum(r => r.PresentationFallbacks.Count))
             .Set("presentationFallbacks", GroupingIds(r => r.PresentationFallbacks.Count > 0, r => string.Join(", ", r.PresentationFallbacks)))
             .Set("totals", Totals()).Set("byId", byId)
             .Set("waiverHits", hits).Set("unusedWaivers", unused)
             .Set("needsFresh", SessionDirty).Set("dirtyReason", DirtyReason)
             .Set("warnings", RunWarnings.Count > 0 ? RunWarnings : null)
             .Set("wallSec", Time.realtimeSinceStartup - _runStartRealtime);
            if (Results.Any(r => r.Soak != null))
            {
                JsonObj soak = SoakStats.Aggregate(Results.Where(r => r.Soak != null).ToList());
                List<FoeSquareCount.RoundRow> foeSquares = Results.Where(r => r.FoeSquares != null).SelectMany(r => r.FoeSquares).ToList();
                s.Set("soak", soak.Set("foeSquares", FoeSquareCount.Aggregate(foeSquares)));
                try { SoakStats.WriteRows(RunDir, Results); }
                catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] soak rows: " + ex.Message); }
                try { FoeSquareCount.WriteRows(RunDir, foeSquares); }
                catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] foe squares: " + ex.Message); }
            }
            if (campaigns.Count > 0)
            {
                s.Set("campaigns", campaigns.Select(c => c.ToJson()).ToList());
                // A failed report or file is a warning of the run (summary.json, batch.json): the merged report lacks this run then.
                void Try(string what, Action act)
                {
                    try { act(); }
                    catch (Exception ex)
                    {
                        RunWarnings.Add("campaign " + what + ": " + ex.GetType().Name + ": " + ex.Message);
                        s.Set("warnings", RunWarnings);
                        Debug.LogWarning("[ScenarioHarness] campaign " + what + ": " + ex.Message);
                    }
                }
                Try("report", () => s.Set("campaign", CampaignStats.Aggregate(RunId, campaigns)));
                Try("files", () => CampaignStats.WriteRows(RunDir, campaigns));
            }
            WriteNamesLeft(s);
            s.Set("actionSet", ActionSetSummary());
            // The AI decision time over the run (batch 14 step 1): the whole-run summary without the warm-up job, and
            // ai-timing.tsv, one line per AI turn. Outside every trace hash.
            List<SoakStats.TimingRow> aiTurns = Results.Where(r => r.AiTurns != null).SelectMany(r => r.AiTurns).ToList();
            JsonObj runTiming = SoakStats.TimingSummary(aiTurns);
            runTiming.Set("outsideMs", Results.Sum(r => r.AiOutsideMs));
            s.Set("aiTiming", runTiming);
            if (aiTurns.Count > 0)
            {
                try { SoakStats.WriteTimingRows(RunDir, aiTurns); }
                catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] ai timing rows: " + ex.Message); }
            }
            // The truth probe's work list (batch 17 step 13b, probe=on). Outside every trace hash.
            if (Options.Probe)
            {
                s.Set("truthProbe", new JsonObj().Set("sites", global::TruthProbe.Sites().Count)
                    .Set("reads", global::TruthProbe.Sites().Sum(x => x.Reads)).Set("answered", global::TruthProbe.Answered)
                    .Set("unplaced", global::TruthProbe.Unplaced));
                try { Json.WriteFileAtomic(Path.Combine(RunDir, global::TruthProbe.FileName), global::TruthProbe.Tsv()); }
                catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] truth probe: " + ex.Message); }
                // The frame check of the decisions' kept answers (batch 17 step 15); one that went stale fails the run.
                List<DND35.AI.Knowledge.FrameCheck.Stale> stale = DND35.AI.Knowledge.FrameCheck.Found();
                s.Set("frameCheck", new JsonObj().Set("decisions", DND35.AI.Knowledge.FrameCheck.Decisions)
                    .Set("answers", DND35.AI.Knowledge.FrameCheck.Answers).Set("stopped", DND35.AI.Knowledge.FrameCheck.Stopped)
                    .Set("staleKinds", stale.Count).Set("stale", stale.Sum(x => x.Times)));
                try { Json.WriteFileAtomic(Path.Combine(RunDir, DND35.AI.Knowledge.FrameCheck.FileName), DND35.AI.Knowledge.FrameCheck.Tsv()); }
                catch (Exception ex) { Debug.LogWarning("[ScenarioHarness] frame check: " + ex.Message); }
            }
            s.Set("results", Results.Select(r => r.ToJson()).ToList());
            SummaryJson = Json.Serialize(s);
            try
            {
                Json.WriteFileAtomic(Path.Combine(RunDir, "summary.json"), SummaryJson);
                SummaryError = null;
                var idx = new JsonObj();
                idx.Set("runId", RunId).Set("utc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)).Set("verdict", RunVerdict)
                   .Set("filter", Filter).Set("seeds", SeedsText).Set("options", Options.ToString()).Set("totals", Totals())
                   .Set("warnings", RunWarnings.Count > 0 ? (object)RunWarnings.Count : null);
                File.AppendAllText(Path.Combine(ScenariosDir, "index.jsonl"), Json.Serialize(idx) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                SummaryError = ex.GetType().Name + ": " + ex.Message;
                Debug.LogWarning("[ScenarioHarness] summary: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// The pair's presentation check (grouped AI turns step 9, JobResult.PresentationCheck): rep 1's presentation.jsonl
    /// (grouping off) against rep 2's (grouping on). Compared: the log channel ("log" and "sep" lines, in order) and each
    /// token's keyframe sequence ("kf" lines per tok). A keyframe's scale ("|s=") is compared at rest only, the token's last
    /// one, since the size tween runs on wall time; with it stripped, repeated keyframes collapse. Rules boundaries, steps,
    /// state flushes and beat classes are not compared: grouping moves when they apply, not what they show.
    /// </summary>
    internal static class PresentationCompare
    {
        /// <summary>The prefix of a check that could not compare (a trace faulted or was cut, or rep 1 left none).</summary>
        public const string InconclusivePrefix = "inconclusive: ";

        public static string Compare(IReadOnlyList<string> first, IReadOnlyList<string> second)
        {
            if (first == null || second == null)
                return null;
            string broken = Broken(first, 1) ?? Broken(second, 2);
            if (broken != null)
                return InconclusivePrefix + broken;
            if (first.Count == 0 && second.Count == 0)
                return "same";
            Digest a = Digest.Of(first);
            Digest b = Digest.Of(second);
            int n = Math.Min(a.Log.Count, b.Log.Count);
            for (int i = 0; i < n; i++)
                if (a.Log[i] != b.Log[i])
                    return "differs: log line " + i + " (off " + Short(a.Log[i]) + ", on " + Short(b.Log[i]) + ")";
            if (a.Log.Count != b.Log.Count)
                return "differs: log lines " + a.Log.Count + " off, " + b.Log.Count + " on";
            var tokens = new SortedSet<string>(a.Frames.Keys, StringComparer.Ordinal);
            tokens.UnionWith(b.Frames.Keys);
            foreach (string tok in tokens)
            {
                a.Frames.TryGetValue(tok, out List<string> fa);
                b.Frames.TryGetValue(tok, out List<string> fb);
                fa = fa ?? new List<string>();
                fb = fb ?? new List<string>();
                int m = Math.Min(fa.Count, fb.Count);
                for (int i = 0; i < m; i++)
                    if (fa[i] != fb[i])
                        return "differs: " + tok + " keyframe " + i + " (off " + Short(fa[i]) + ", on " + Short(fb[i]) + ")";
                if (fa.Count != fb.Count)
                    return "differs: " + tok + " keyframes " + fa.Count + " off, " + fb.Count + " on";
                a.RestScale.TryGetValue(tok, out string sa);
                b.RestScale.TryGetValue(tok, out string sb);
                if (sa != sb)
                    return "differs: " + tok + " rest scale (off " + sa + ", on " + sb + ")";
            }
            return "same";
        }

        private static string Short(string v) => v == null ? "none" : v.Length <= 80 ? v : v.Substring(0, 80) + "...";

        /// <summary>Why one rep's presentation trace cannot be compared (its "error" or "truncated" line), or null.</summary>
        private static string Broken(IReadOnlyList<string> lines, int rep)
        {
            foreach (string line in lines)
            {
                if (line.IndexOf("\"ch\":\"error\"", StringComparison.Ordinal) >= 0)
                    return "presentation trace faulted in rep " + rep + " (" + Short(line) + ")";
                if (line.IndexOf("\"ch\":\"truncated\"", StringComparison.Ordinal) >= 0)
                    return "presentation trace cut at its line cap in rep " + rep;
            }
            return null;
        }

        private sealed class Digest
        {
            public readonly List<string> Log = new List<string>();
            public readonly Dictionary<string, List<string>> Frames = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> RestScale = new Dictionary<string, string>(StringComparer.Ordinal);

            public static Digest Of(IReadOnlyList<string> lines)
            {
                var d = new Digest();
                foreach (string line in lines)
                {
                    string ch = Field(line, "ch");
                    if (ch == "log" || ch == "sep")
                        d.Log.Add(ch + ":" + Field(line, "v"));
                    else if (ch == "kf")
                    {
                        string tok = Field(line, "tok") ?? "?";
                        string v = Field(line, "v") ?? "";
                        string scale = null;
                        int s = v.IndexOf("|s=", StringComparison.Ordinal);
                        if (s >= 0)
                        {
                            int e = v.IndexOf('|', s + 1);
                            scale = e < 0 ? v.Substring(s + 3) : v.Substring(s + 3, e - s - 3);
                            v = e < 0 ? v.Substring(0, s) : v.Substring(0, s) + v.Substring(e);
                        }
                        if (!d.Frames.TryGetValue(tok, out List<string> frames))
                            d.Frames[tok] = frames = new List<string>();
                        if (frames.Count == 0 || frames[frames.Count - 1] != v)
                            frames.Add(v);
                        if (scale != null)
                            d.RestScale[tok] = scale;
                    }
                }
                return d;
            }

            /// <summary>A string field of one trace line ({"n":..,"ch":"..",...,"v":".."}), escapes kept as written.</summary>
            private static string Field(string line, string key)
            {
                string probe = "\"" + key + "\":\"";
                int i = line.IndexOf(probe, StringComparison.Ordinal);
                if (i < 0)
                    return null;
                int start = i + probe.Length;
                var sb = new StringBuilder();
                for (int j = start; j < line.Length; j++)
                {
                    char c = line[j];
                    if (c == '\\' && j + 1 < line.Length)
                    {
                        sb.Append(c).Append(line[j + 1]);
                        j++;
                        continue;
                    }
                    if (c == '"')
                        return sb.ToString();
                    sb.Append(c);
                }
                return sb.ToString();
            }
        }
    }
}
#endif
