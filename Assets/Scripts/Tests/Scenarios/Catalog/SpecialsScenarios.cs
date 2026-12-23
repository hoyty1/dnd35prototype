#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 (docs/designs/mm_specials_batch16.md): Monster Manual special abilities as data.
    /// <para>Step 1 (the specials soak, NEUTRAL): rules/specials-spawn-&lt;slug&gt;, one scenario per group of the specials
    /// soak (SoakScenarios.SpecialGroups): the group's DMG row, spawned through DungeonEncounterSpawner.PrepareEncounter
    /// (the soak's path), stands beside four sturdy idle fighters for one round. The spawn's facts are read from the live
    /// creatures in the scenario's OnSetup (after the spawn, before the fight) and written into the job's generated info,
    /// so they are in the trace even when no turn is ever taken. A plain expectation checks that the row gives the
    /// creature with its special ability configured; a known-behaviour pin (ScenarioBuilder.ExpectKnown) states what the
    /// game does with it today, which the group's issue describes, so each job is Known until the batch 16 step that
    /// closes the issue turns its pin into an expectation of the rule:</para>
    /// <list type="bullet">
    /// <item>basilisk, medusa, umber hulk (CRE-076): step 12 turned the pin into a plain expectation of the gaze rule: each
    /// fighter in range that looks at the gaze saves against it at the start of its own turn (MM p.309;
    /// GazeRules.SaveAtTurnStart), and the gazer's turn fires no aura. The gaze saves are forced to a natural 20 so the
    /// gazer still takes its turn. The averted and shut-eyes stances and the active gaze are step 13.</item>
    /// <item>ghasts (CRE-031): step 14 turned the pin into a plain expectation of the stench rule: each fighter within 10
    /// ft. of a ghast at the start of the ghast's turn saves (StenchRules.SaveAtBearerTurnStart), no ghast saves, and the
    /// fighters that fail are sickened. Until step 1b (CRE-044) the ghasts spawned dead; that second pin is now the plain
    /// expectation that every creature is alive and takes its turn.</item>
    /// <item>mummy (CRE-079): step 18 turned the pin into a plain expectation of the sight trigger: each fighter that sees
    /// the mummy saves against its despair at the start of its own turn, once, and exactly the fighters that fail are
    /// paralyzed (MM p.190; AuraTriggerRules.SightSaveAtTurnStart). The mummy lives since step 1b (CRE-044) as well.</item>
    /// <item>behir (AI-033): step 11 turned the pin into a plain expectation: every AI routine weighs a ready breath
    /// (AIService.TryBreathOptionTurn), so the AI-run behir breathes its line at the four foes in round 1.</item>
    /// <item>gorgon (CRE-077): step 10 turned the pin into a plain expectation of the rule: its breath (mode 0) turns a
    /// creature that fails its Fortitude save to stone (BreathWeaponDefinition.FailedSaveEffect, Fortitude negates); since
    /// step 11 (AI-033) the AI-run gorgon also breathes in round 1.</item>
    /// <item>brass wyrmling (AI-008): step 11 turned the pin into a plain expectation: the AI values every breath mode
    /// (BreathValue.ThisTurn), so against four fire-immune foes the AI-run wyrmling breathes its sleep gas (breath mode 1,
    /// a 15-ft. cone, Will negates; MM p.69, p.80) in round 1.</item>
    /// <item>fire mephits (CRE-017; step 17): step 10 configured the breath (a 15-ft. cone of fire, 1d8, Reflex DC 12 half;
    /// MM p.182) and since step 11 a mephit breathes it (AI-033); step 17 turned the spell-like half into a plain
    /// expectation of the data: every mephit is granted scorching ray 1/hour and heat metal 1/day, printed by its
    /// entry.</item>
    /// <item>barghest (CRE-017): step 17 turned the pin into a plain expectation of the data: the spawn grants its spell-like
    /// abilities (misdirection left out, DR4) and its entry prints them; the lantern archons' group gained the same check
    /// for aid, detect evil and continual flame.</item>
    /// <item>lantern archons, manticore (GRID-027): no fly speed existed until step 2, which turned both pins by hand into
    /// plain expectations of the MM's fly speed and maneuverability (60 ft. perfect with no land speed; 50 ft. clumsy beside
    /// 30 ft. on land), of the flight rule (AerialMovementRules.IsFlying) and of the movement budget in the fly mode. The
    /// group still names GRID-027, which stays open for elevation (steps 3-8).</item>
    /// </list>
    /// <para>The breath expectations (behir, gorgon, brass wyrmling, fire mephits; step 11) find a breath both by the
    /// combat log line (<see cref="BreathLine"/>) and by a breath mark of a spawned creature (TraceView.Specials;
    /// SpecialTrace.Breath, with the mode in its detail), so a reworded line cannot fake or hide one. A known-behaviour pin
    /// requires that the job holds no special mark of its ability's kind: the step that builds the ability adds its marks
    /// for the soak's columns, and the pin then fails whatever the member or the log line is called.</para>
    /// <para>A pin that still names an issue must find the issue open: SoakStatsSpecialColumnsTests checks that every
    /// known-behaviour pin here names an entry of docs/issues/&lt;PREFIX&gt;.md, so deleting a fixed issue with its pin still
    /// in place fails the static pass.</para>
    /// </summary>
    public static class SpecialsScenarios
    {
        /// <summary>The breath weapon line of the combat log (GameManager.NPCExecuteBreathWeaponForAI), any breather.</summary>
        private const string BreathLine = @"unleashes a \d+-ft (cone|line|stream) of";

        /// <summary>What a job generated: the spawn id of each actor key (the spawn ids are per job) and the generated info the facts go into.</summary>
        private sealed class JobData
        {
            public readonly Dictionary<string, string> KeyToSpawn = new Dictionary<string, string>(StringComparer.Ordinal);
            public JsonObj Info;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, JobData> _jobs
            = new System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, JobData>();

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            foreach (SoakScenarios.SpecialGroup g in SoakScenarios.SpecialGroups)
            {
                SoakScenarios.SpecialGroup group = g;
                yield return ScenarioCatalog.Safe("SpecialsScenarios " + IdOf(group), () => SpecialsSpawn(group));
            }
        }

        public static string IdOf(SoakScenarios.SpecialGroup g) => "rules/specials-spawn-" + g.Slug;

        /// <summary>What one group's scenario expects: the row's count, what is configured, and today's known behaviour.</summary>
        private sealed class Pin
        {
            public int MinCount = 1, MaxCount = 1;
            public string RulesRef;
            public string ConfiguredName;
            public Func<TraceView, ExpectResult> Configured;
            public string KnownName;
            public Func<TraceView, ExpectResult> Known;
            /// <summary>The step that closed the group's behaviour turned its pin into a plain expectation of the rule.</summary>
            public bool KnownIsRule;
            /// <summary>The party is immune to fire (the brass wyrmling's fire line is then worth nothing).</summary>
            public bool FireImmuneParty;
            /// <summary>A further plain expectation of the group (null: none), as the gorgon's and the mephits' breath (step 11).</summary>
            public string ExtraName;
            public Func<TraceView, ExpectResult> Extra;
            /// <summary>Every gaze save is forced to a natural 20 (batch 16 step 12), so no fighter is turned to stone, confused or slain before the gazer's turn.</summary>
            public bool GazeSavesSucceed;
        }

        private static ScenarioDef SpecialsSpawn(SoakScenarios.SpecialGroup g)
        {
            Pin pin = PinFor(g);
            Action<CharacterController> hero = c =>
            {
                c.Stats.AdjustMaxHP(300);
                c.Stats.CurrentHP += 300;
                if (pin.FireImmuneParty)
                    c.Stats.AddDamageImmunity(DamageType.Fire);
            };
            ScenarioBuilder b = Scenario.Define(IdOf(g), "The DMG row " + g.Row + " (" + g.Label + ") spawns with its " + g.Special + " configured; today's use of it is pinned (" + g.Issue + ")")
                .Tags("rules")
                .Covers(g.Issue, "DMG p.78 Random Dungeon Encounters", pin.RulesRef, "batch 16 step 1")
                .MaxRounds(1)
                // Four sturdy fighters in a row west of the first creature's square (12, 9): all within 20 ft of it, in one
                // line and one cone from it. None acts.
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 11, 9, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero2", 3)), 10, 9, Control.Idle)
                .Pc("hero3", ActorSource.Stats(() => RulesScenarios.Fighter("Hero3", 3)), 9, 9, Control.Idle)
                .Pc("hero4", ActorSource.Stats(() => RulesScenarios.Fighter("Hero4", 3)), 8, 9, Control.Idle)
                .Tweak("hero", hero)
                .Tweak("hero2", hero)
                .Tweak("hero3", hero)
                .Tweak("hero4", hero)
                .GenerateActors(ctx => GenerateGroup(ctx, g))
                .OnSetup(RecordFacts)
                .Initiative("hero", "hero2", "hero3", "hero4")
                .Expect("The row spawned its creature: " + (pin.MinCount == pin.MaxCount ? pin.MinCount.ToString() : pin.MinCount + "-" + pin.MaxCount)
                        + " " + g.CreatureId, v =>
                {
                    string count = FactOf(v, "count"), ids = FactOf(v, "ids");
                    if (count == null)
                        return ExpectResult.Inconclusive("no facts in the generated info");
                    int n = int.TryParse(count, out int parsed) ? parsed : -1;
                    bool sameKind = (ids ?? "").Split(',').All(id => id == g.CreatureId || id.StartsWith(g.CreatureId + "_", StringComparison.Ordinal));
                    string detail = n + " spawned (" + ids + ")";
                    return n >= pin.MinCount && n <= pin.MaxCount && sameKind ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect(pin.ConfiguredName, pin.Configured);
            if (pin.GazeSavesSucceed)
                b = b.Force(20, 20, GazeRules.SaveDiceContext, -1);
            // Every spawned creature lives and acts: the undead groups too since step 1b (MM p.312 nonabilities; CRE-044).
            b = b.Expect("Every spawned creature is alive and the first takes its turn in round 1", v =>
            {
                string alive = FactOf(v, "alive"), count = FactOf(v, "count");
                if (alive == null)
                    return ExpectResult.Inconclusive("no facts in the generated info");
                int n = int.TryParse(count, out int parsed) ? parsed : 0;
                int acted = Enumerable.Range(1, Math.Max(0, n)).Count(i => v.TurnsOf("e" + i).Count > 0);
                string detail = "alive " + alive + ", " + acted + " took a turn";
                return alive == count + " of " + count && v.TurnsOf("e1").Count > 0 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
            });
            if (pin.Extra != null)
                b = b.Expect(pin.ExtraName, pin.Extra);
            return (pin.KnownIsRule ? b.Expect(pin.KnownName, pin.Known) : b.ExpectKnown(g.Issue, pin.KnownName, pin.Known)).Build();
        }

        // ── The groups' pins ────────────────────────────────────────────────────────────────────────────

        private static Pin PinFor(SoakScenarios.SpecialGroup g)
        {
            switch (g.Slug)
            {
                case "basilisk":
                    return GazePin("MM p.23-24", "Petrifying Gaze", "Petrifying Gaze|Fort|13|30|Petrified");
                case "medusa":
                    return GazePin("MM p.180", "Petrifying Gaze", "Petrifying Gaze|Fort|15|30|Petrified");
                case "umber-hulk":
                    return GazePin("MM p.248-249", "Confusing Gaze", "Confusing Gaze|Will|15|30|Confused");
                case "ghasts":
                    return new Pin
                    {
                        MinCount = 2, MaxCount = 4, RulesRef = "MM p.119",
                        ConfiguredName = "Every ghast has its stench configured (10 ft., Fortitude DC 15; MM p.119)",
                        Configured = v => FactIs(v, "stench", FactOf(v, "count") + " of " + FactOf(v, "count") + "|15|10"),
                        // Batch 16 step 14 (CRE-031) turned the pin into the rule (StenchRules.SaveAtBearerTurnStart).
                        KnownIsRule = true,
                        KnownName = "Each fighter within 10 ft. of a ghast at the start of the ghast's turn saves against its stench, no ghast saves, and exactly the fighters that fail are sickened (MM p.119; batch 16 step 14, CRE-031)",
                        Known = v => FactOf(v, "count") == null
                            ? ExpectResult.Inconclusive("no facts in the generated info")
                            : StenchSavedAtBearerTurns(v, "Stench", new[] { "hero", "hero2", "hero3", "hero4" }, mustSave: "hero"),
                    };
                case "mummy":
                    return new Pin
                    {
                        RulesRef = "MM p.190",
                        ConfiguredName = "The mummy has its despair configured (at sight, Will DC 16, paralyzed with fear 1d4 rounds; MM p.190)",
                        Configured = v => FactIs(v, "aura", "Despair|Will|16|0|Paralyzed|1d4"),
                        // Batch 16 step 18 (CRE-079) turned the pin into the rule (AuraTriggerRules.SightSaveAtTurnStart).
                        KnownIsRule = true,
                        KnownName = "Each fighter that sees the mummy saves against its despair at the start of its own turn, once (immune for 24 hours either way), no turn-start aura fires, and exactly the fighters that fail are paralyzed (MM p.190; batch 16 step 18, CRE-079)",
                        Known = v => FactOf(v, "count") == null
                            ? ExpectResult.Inconclusive("no facts in the generated info")
                            : SightSavedAtEachViewerTurn(v, "Despair", new[] { "hero", "hero2", "hero3", "hero4" }, CombatConditionType.Paralyzed),
                    };
                case "behir":
                    return new Pin
                    {
                        RulesRef = "MM p.25",
                        ConfiguredName = "The behir has its breath configured and ready (a 20-ft. line, 7d6 electricity, Reflex DC 19; MM p.25)",
                        Configured = v => FactIs(v, "breath", "Line|20|7d6|Electricity|Reflex|19|ready"),
                        KnownIsRule = true,
                        KnownName = "Every AI routine weighs a ready breath: the AI-run behir, its breath ready and four foes in its line, breathes in round 1 (batch 16 step 11, AI-033)",
                        Known = v => BreathesInRoundOne(v, @"unleashes a 20-ft line of", "mode 0"),
                    };
                case "gorgon":
                    return new Pin
                    {
                        RulesRef = "MM p.137-138",
                        ConfiguredName = "The gorgon has its breath configured and ready (a 60-ft. cone, Fortitude DC 19, five times per day; MM p.138)",
                        Configured = v => FactIs(v, "breath", "Cone|60|0d0|Fortitude|19|ready").And(FactIs(v, "breathUsesPerDay", "5")),
                        KnownIsRule = true,
                        KnownName = "The gorgon's breath turns a creature that fails its Fortitude save to stone, permanently; the save negates (MM p.138; batch 16 step 10, CRE-077)",
                        Known = v => FactIs(v, "breathEffect", "Petrify|permanent|negates").And(FactIs(v, "breathModes", "1")),
                        ExtraName = "The AI-run gorgon, its breath ready and four foes in its cone, breathes its petrifying breath in round 1 (batch 16 step 11, AI-033)",
                        Extra = v => BreathesInRoundOne(v, @"Gorgon unleashes a 60-ft cone of petrifying breath", "mode 0"),
                    };
                case "brass-wyrmling":
                    return new Pin
                    {
                        RulesRef = "MM p.80", FireImmuneParty = true,
                        ConfiguredName = "The brass wyrmling has its fire line and its sleep gas configured (MM p.80: Will negates the gas)",
                        Configured = v => FactStartsWith(v, "breath", "Line|").And(FactContains(v, "breath", "|Fire|")).And(FactIs(v, "breathModes", "2"))
                            .And(FactStartsWith(v, "gas", "Cone|15|Will|")).And(FactContains(v, "gas", "|Condition:Asleep|1d6+1 rounds|negates")),
                        KnownIsRule = true,
                        KnownName = "The AI values every breath mode: against four fire-immune foes the AI-run wyrmling breathes its sleep gas (mode 1), not its fire line, in round 1 (batch 16 step 11, AI-008)",
                        Known = v => BreathesInRoundOne(v, @"unleashes a 15-ft cone of sleep gas", "mode 1")
                            .And(v.Log(@"unleashes a \d+-ft line of Fire").Count == 0 ? ExpectResult.Pass("no fire line") : ExpectResult.Fail("a fire line at fire-immune foes")),
                    };
                case "fire-mephits":
                    return new Pin
                    {
                        MinCount = 2, MaxCount = 4, RulesRef = "MM p.181-182",
                        ConfiguredName = "The group's fire mephits (the DMG row mixes kinds) have an entry that names the breath weapon, and every one has it configured and ready (a 15-ft. cone of fire, 1d8, Reflex DC 12 half, recharge 1d4 rounds; MM p.182; batch 16 step 10)",
                        Configured = v => FactIs(v, "breathText", FactOf(v, "count") + " of " + FactOf(v, "count"))
                            .And(FactIs(v, "withBreath", FactOf(v, "count"))).And(FactIs(v, "breath", "Cone|15|1d8|Fire|Reflex|12|ready")),
                        // Batch 16 step 17 (CRE-017's spell-like half) turned the pin into the data rule.
                        KnownIsRule = true,
                        KnownName = "Every fire mephit is granted its spell-like abilities, printed by its entry: scorching ray 1/hour as a 3rd-level sorcerer and heat metal 1/day at caster level 6th (MM p.182; batch 16 step 17, CRE-017)",
                        Known = v => FactIs(v, "withSla", FactOf(v, "count") + " of " + FactOf(v, "count"))
                            .And(FactIs(v, "slaText", FactOf(v, "count") + " of " + FactOf(v, "count")))
                            .And(FactIs(v, "sla", "scorching_ray 1/hour CL3,heat_metal 1/day CL6"))
                            .And(FactIs(v, "castable", FactOf(v, "count"))),
                        ExtraName = "An AI-run fire mephit breathes its cone of fire in round 1 (batch 16 step 11, AI-033)",
                        Extra = v => BreathesInRoundOne(v, @"unleashes a 15-ft cone of Fire", "mode 0"),
                    };
                case "barghest":
                    return new Pin
                    {
                        RulesRef = "MM p.22-23",
                        ConfiguredName = "The barghest's entry prints its seven spell-like abilities from the data in one line (blink, levitate, misdirection, rage, charm monster, crushing despair, dimension door; MM p.22-23; batch 16 step 17, CRE-320)",
                        Configured = v => FactIs(v, "slaText", "1 of 1"),
                        // Batch 16 step 17 (CRE-017) turned the pin into the data rule.
                        KnownIsRule = true,
                        KnownName = "The spawn grants the barghest its spell-like abilities at its Hit Dice, misdirection left out (not in the game, DR4), and it may cast them (MM p.22; batch 16 step 17, CRE-017)",
                        Known = v => FactIs(v, "sla", "blink at will,levitate at will,rage at will,charm_monster 1/day,crushing_despair 1/day,dimension_door 1/day")
                            .And(FactIs(v, "withSla", "1 of 1")).And(FactIs(v, "castable", "1")),
                    };
                case "lantern-archons":
                    return new Pin
                    {
                        MinCount = 1, MaxCount = 3, RulesRef = "MM p.16-17",
                        ConfiguredName = "The row spawns lantern archons, whose entry names the 60-ft. perfect flight (MM p.16)",
                        Configured = v => FactIs(v, "flyText", FactOf(v, "count") + " of " + FactOf(v, "count")),
                        KnownIsRule = true,
                        KnownName = "Every archon flies at 60 ft. (perfect) with no land speed, so it moves 12 squares in the fly mode, and keeps no Fly tag (MM p.16; batch 16 step 2)",
                        Known = v => FactIs(v, "baseSpeed", "0").And(FactIs(v, "flySpeed", "60|Perfect")).And(FactIs(v, "flying", FactOf(v, "count") + " of " + FactOf(v, "count")))
                            .And(FactIs(v, "moveRange", "12")).And(FactIs(v, "flyTag", "none")),
                        // Its spell-like half (batch 16 step 17): the data, printed by the entry.
                        ExtraName = "Every archon is granted aid, detect evil and continual flame at will at caster level 3rd, printed by its entry (MM p.16; batch 16 step 17)",
                        Extra = v => FactIs(v, "withSla", FactOf(v, "count") + " of " + FactOf(v, "count"))
                            .And(FactIs(v, "slaText", FactOf(v, "count") + " of " + FactOf(v, "count")))
                            .And(FactIs(v, "sla", "aid at will CL3,detect_evil at will CL3,continual_flame at will CL3")),
                    };
                case "manticore":
                    return new Pin
                    {
                        RulesRef = "MM p.179",
                        ConfiguredName = "The manticore has Flyby Attack and its entry names the 50-ft. clumsy flight (MM p.179)",
                        Configured = v => FactIs(v, "flyby", "1 of 1").And(FactIs(v, "flyText", "1 of 1")),
                        KnownIsRule = true,
                        KnownName = "The manticore walks 30 ft. and flies 50 ft. (clumsy); it moves in its faster mode, flying 10 squares (MM p.179; DR7, batch 16 step 2)",
                        Known = v => FactIs(v, "baseSpeed", "6").And(FactIs(v, "flySpeed", "50|Clumsy")).And(FactIs(v, "flying", "1 of 1"))
                            .And(FactIs(v, "moveRange", "10")).And(FactIs(v, "flyTag", "none")),
                    };
                default:
                    throw new ArgumentException("no pin for specials group '" + g.Slug + "'");
            }
        }

        private static Pin GazePin(string rulesRef, string gazeName, string aura)
        {
            return new Pin
            {
                RulesRef = rulesRef,
                GazeSavesSucceed = true,
                ConfiguredName = "Its gaze is configured: " + aura.Replace("|", ", ") + " (" + rulesRef + ")",
                Configured = v => FactStartsWith(v, "aura", aura + "|"),
                KnownIsRule = true,
                KnownName = "Each fighter in range that looks at the gaze saves against it at the start of its own turn, once, and the gazer's turn fires no aura (MM p.309; batch 16 step 12, CRE-076)",
                Known = v => GazeSavedAtEachLookerTurn(v, gazeName, new[] { "hero", "hero2", "hero3", "hero4" }),
            };
        }

        /// <summary>
        /// The gaze rule (MM p.309; batch 16 step 12, GazeRules.SaveAtTurnStart): each of <paramref name="lookers"/> has
        /// exactly one gaze-save mark (SpecialTrace.GazeSave, outside the hash) and it falls inside its own turn (after its
        /// turn_start event, before the next one; an active gaze's save, marked "|active" since batch 16 step 13, is not
        /// counted); no spawned creature (e*) saves against its own gaze; and the gazer's turn
        /// fires no aura (GameManager.ProcessTurnStartAura's "echoes across the battlefield" line) for the gaze
        /// <paramref name="gazeName"/>. Shared by the gaze groups of the specials spawn and the gaze scenarios.
        /// </summary>
        internal static ExpectResult GazeSavedAtEachLookerTurn(TraceView v, string gazeName, string[] lookers)
        {
            List<TraceEvent> echo = v.Log("'s " + gazeName + " echoes across the battlefield");
            if (echo.Count > 0)
                return ExpectResult.Fail(echo.Count + " aura line(s): the gaze still fires as the gazer's aura", echo[0].Seq);
            List<TraceEvent> starts = v.Of("turn_start").OrderBy(e => e.Seq).ToList();
            // An active gaze's save (batch 16 step 13, "|active" in the mark) falls in the gazer's turn, not the looker's.
            List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.GazeSave).Where(r => !(r.Detail ?? "").Contains("|active")).ToList();
            var parts = new List<string>();
            foreach (string key in lookers)
            {
                List<TraceEvent> own = starts.Where(e => e.Str("actor") == key).ToList();
                if (own.Count == 0)
                    return ExpectResult.Fail(key + " took no turn");
                foreach (TraceEvent t in own)
                {
                    TraceEvent next = starts.FirstOrDefault(e => e.Seq > t.Seq);
                    int end = next != null ? next.Seq : int.MaxValue;
                    int inTurn = marks.Count(r => r.By == key && r.AfterSeq >= t.Seq && r.AfterSeq < end);
                    if (inTurn != 1)
                        return ExpectResult.Fail(key + ": " + inTurn + " gaze save(s) in its turn starting at seq " + t.Seq, t.Seq);
                }
                int all = marks.Count(r => r.By == key);
                if (all != own.Count)
                    return ExpectResult.Fail(key + ": " + all + " gaze save(s) in " + own.Count + " turn(s)");
                parts.Add(key + " " + all);
            }
            ScenarioTrace.SpecialRecord bySpawn = marks.FirstOrDefault(r => (r.By ?? "").StartsWith("e", StringComparison.Ordinal));
            if (bySpawn.Kind != null)
                return ExpectResult.Fail("a gaze save by the spawned creature " + bySpawn.By + " (" + bySpawn.Detail + ")", bySpawn.AfterSeq);
            return ExpectResult.Pass("one gaze save in each looker turn: " + string.Join(", ", parts) + "; no aura line");
        }

        /// <summary>
        /// The sight trigger (MM p.190; batch 16 step 18, AuraTriggerRules.SightSaveAtTurnStart): each of
        /// <paramref name="viewers"/> has exactly one aura-save mark (SpecialTrace.AuraSave, outside the hash) naming
        /// <paramref name="auraName"/> and "|sight|", made inside its first turn (between its turn_start and the next one),
        /// and none later (immune for 24 hours whether or not it saves); no spawned creature (e*) saves; the bearer's turn
        /// fires no aura ("echoes across the battlefield"); and exactly the viewers that fail gain <paramref name="effect"/>.
        /// Shared by the mummy's spawn and the sight scenarios.
        /// </summary>
        internal static ExpectResult SightSavedAtEachViewerTurn(TraceView v, string auraName, string[] viewers, CombatConditionType effect)
        {
            List<TraceEvent> echo = v.Log("'s " + auraName + " echoes across the battlefield");
            if (echo.Count > 0)
                return ExpectResult.Fail(echo.Count + " aura line(s): the " + auraName + " still fires as the bearer's turn-start aura", echo[0].Seq);
            List<TraceEvent> starts = v.Of("turn_start").OrderBy(e => e.Seq).ToList();
            List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.AuraSave)
                .Where(r => (r.Detail ?? "").Contains("|" + auraName + "|sight|")).ToList();
            var parts = new List<string>();
            foreach (string key in viewers)
            {
                TraceEvent first = starts.FirstOrDefault(e => e.Str("actor") == key);
                if (first == null)
                    return ExpectResult.Fail(key + " took no turn");
                TraceEvent next = starts.FirstOrDefault(e => e.Seq > first.Seq);
                int end = next != null ? next.Seq : int.MaxValue;
                List<ScenarioTrace.SpecialRecord> own = marks.Where(r => r.By == key).ToList();
                if (own.Count != 1)
                    return ExpectResult.Fail(key + ": " + own.Count + " sight save(s) against the " + auraName + " (one, then 24 hours immune)");
                if (own[0].AfterSeq < first.Seq || own[0].AfterSeq >= end)
                    return ExpectResult.Fail(key + "'s sight save falls outside its first turn (seq " + own[0].AfterSeq + ")", own[0].AfterSeq);
                bool failed = (own[0].Detail ?? "").EndsWith("|failed", StringComparison.Ordinal);
                bool affected = v.Conds(key, effect).Any(e => e.Bool("added"));
                if (affected != failed)
                    return ExpectResult.Fail(key + ": " + (failed ? "failed" : "saved") + " but " + (affected ? "gained " : "never gained ") + effect, own[0].AfterSeq);
                parts.Add(key + " " + (failed ? "failed" : "saved"));
            }
            ScenarioTrace.SpecialRecord bySpawn = marks.FirstOrDefault(r => (r.By ?? "").StartsWith("e", StringComparison.Ordinal));
            if (bySpawn.Kind != null)
                return ExpectResult.Fail("a sight save by the spawned creature " + bySpawn.By + " (" + bySpawn.Detail + ")", bySpawn.AfterSeq);
            return ExpectResult.Pass("one sight save in each viewer's first turn: " + string.Join(", ", parts) + "; no aura line");
        }

        /// <summary>
        /// The stench rule (MM p.119, p.247; batch 16 step 14, StenchRules.SaveAtBearerTurnStart): every stench save mark
        /// (SpecialTrace.StenchSave, outside the hash) names the stench <paramref name="stenchName"/> and falls inside a
        /// bearer's turn (between its turn_start and the next turn_start; the bearers are <paramref name="bearers"/>, or the
        /// spawned creatures e* when null); no bearer saves (the ghasts are undead, the troglodytes their own kind);
        /// <paramref name="mustSave"/>, the fighter beside the first creature, saves at least once; and of
        /// <paramref name="victims"/> exactly those with a failed save gain the Sickened condition. Shared by the ghasts'
        /// spawn and the stench scenarios.
        /// </summary>
        internal static ExpectResult StenchSavedAtBearerTurns(TraceView v, string stenchName, string[] victims, string mustSave, string[] bearers = null)
        {
            Func<string, bool> isBearer = k => bearers != null ? bearers.Contains(k) : (k ?? "").StartsWith("e", StringComparison.Ordinal);
            List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.StenchSave);
            List<TraceEvent> starts = v.Of("turn_start").OrderBy(e => e.Seq).ToList();
            foreach (ScenarioTrace.SpecialRecord r in marks)
            {
                if (isBearer(r.By))
                    return ExpectResult.Fail("a stench save by the bearer " + r.By + " (" + r.Detail + ")", r.AfterSeq);
                string[] parts = (r.Detail ?? "").Split('|');
                if (parts.Length < 2 || parts[1] != stenchName)
                    return ExpectResult.Fail(r.By + ": the mark '" + r.Detail + "' does not name " + stenchName, r.AfterSeq);
                TraceEvent start = starts.LastOrDefault(e => e.Seq <= r.AfterSeq);
                if (start == null || !isBearer(start.Str("actor")))
                    return ExpectResult.Fail(r.By + "'s stench save falls in " + (start != null ? start.Str("actor") : "no") + "'s turn, not a bearer's", r.AfterSeq);
            }
            if (mustSave != null && !marks.Any(r => r.By == mustSave))
                return ExpectResult.Fail(mustSave + " made no stench save (" + marks.Count + " mark(s) in all)");
            var parts2 = new List<string>();
            foreach (string key in victims)
            {
                int failed = marks.Count(r => r.By == key && (r.Detail ?? "").EndsWith("|failed", StringComparison.Ordinal));
                int saved = marks.Count(r => r.By == key && (r.Detail ?? "").EndsWith("|saved", StringComparison.Ordinal));
                bool sick = v.Conds(key, CombatConditionType.Sickened).Any(e => e.Bool("added"));
                if (sick != (failed > 0))
                    return ExpectResult.Fail(key + ": " + failed + " failed stench save(s) but " + (sick ? "sickened" : "never sickened"));
                parts2.Add(key + " " + saved + "s/" + failed + "f");
            }
            return ExpectResult.Pass(marks.Count + " stench save(s) in the bearers' turns: " + string.Join(", ", parts2));
        }

        /// <summary>
        /// A spawned creature breathes in round 1 (batch 16 step 11, AI-033, AI-008: every AI routine weighs a ready breath,
        /// every mode): a breath line of the combat log matching <paramref name="line"/> (within <see cref="BreathLine"/>)
        /// and a breath mark (SpecialTrace.Breath, outside the hash) by a spawned creature whose detail starts with
        /// <paramref name="mode"/> ("mode N"), so a reworded line cannot fake a breath. The job's only round is round 1.
        /// </summary>
        private static ExpectResult BreathesInRoundOne(TraceView v, string line, string mode)
        {
            if (FactOf(v, "count") == null)
                return ExpectResult.Inconclusive("no facts in the generated info");
            if (v.TurnsOf("e1").Count == 0)
                return ExpectResult.Inconclusive("the breather took no turn");
            List<TraceEvent> all = v.Log(BreathLine);
            List<TraceEvent> lines = v.Log(line);
            List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.Breath)
                .Where(r => (r.By ?? "").StartsWith("e", StringComparison.Ordinal) && (mode == null || (r.Detail ?? "").StartsWith(mode, StringComparison.Ordinal)))
                .ToList();
            string detail = lines.Count + " matching breath line(s) of " + all.Count + ", " + marks.Count + " " + (mode ?? "breath") + " mark(s)"
                + (marks.Count > 0 ? " (the first by " + marks[0].By + ": " + marks[0].Detail + ")" : string.Empty);
            return lines.Count >= 1 && marks.Count >= 1
                ? ExpectResult.Pass(detail, lines[0].Seq)
                : ExpectResult.Fail(detail, all.Count > 0 ? all[0].Seq : 0);
        }

        /// <summary>
        /// The job holds no special mark of <paramref name="kind"/> (TraceView.Specials). True of every job today: no rules
        /// code marks anything before the batch 16 step that builds the ability, and that step's marks then fail the pin.
        /// </summary>
        private static ExpectResult NoMarks(TraceView v, string kind)
        {
            List<ScenarioTrace.SpecialRecord> marks = v.Specials(kind);
            return marks.Count == 0 ? ExpectResult.Pass("no " + kind + " mark")
                : ExpectResult.Fail(marks.Count + " " + kind + " mark(s), the first by " + (marks[0].By ?? "nobody") + " after seq " + marks[0].AfterSeq, marks[0].AfterSeq);
        }

        // ── Generation and the record step ──────────────────────────────────────────────────────────────

        /// <summary>
        /// The group's DMG row through SoakScenarios.PrepareSpecialGroup (the specials soak's path), placed on fixed squares:
        /// the first creature's anchor at (12, 9), beside the first fighter, the others in a block east and south of it with
        /// one free square between them. AI-run, as in the soak.
        /// </summary>
        private static GeneratedActors GenerateGroup(ScenarioContext ctx, SoakScenarios.SpecialGroup g)
        {
            DungeonEncounterSpawner.SpawnResult spawn = SoakScenarios.PrepareSpecialGroup(g, out EncounterDefinition encounter);
            var gen = new GeneratedActors();
            gen.Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
            try
            {
                JobData job = _jobs.GetOrCreateValue(ctx);
                Dictionary<string, string> keyToSpawn = job.KeyToSpawn;
                keyToSpawn.Clear();
                job.Info = gen.Info;
                int width = 1;
                for (int i = 0; i < spawn.Count; i++)
                {
                    NPCDefinition def = i < spawn.Definitions.Count ? spawn.Definitions[i] : null;
                    width = Math.Max(width, def != null ? Math.Max(1, def.SizeCategory.GetSpaceWidthSquares()) : 1);
                }
                int pitch = width + 1;
                for (int i = 0; i < spawn.Count; i++)
                {
                    // Columns of three, top to bottom: (12, 9), (12, 9 + pitch), (12, 9 - pitch), then the next column east.
                    int column = i / 3, slot = i % 3;
                    var pos = new Vector2Int(12 + column * pitch, 9 + (slot == 1 ? pitch : slot == 2 ? -pitch : 0));
                    if (pos.x + width > ScenarioLimits.GridWidth || pos.y < 0 || pos.y + width > ScenarioLimits.GridHeight)
                        throw new InvalidOperationException("no room on the grid for creature " + (i + 1) + " of " + encounter.Name);
                    string key = "e" + (i + 1);
                    keyToSpawn[key] = spawn.EnemyIds[i];
                    gen.Actors.Add(new ActorSpec
                    {
                        Key = key,
                        Team = CharacterTeam.Enemy,
                        Source = ActorSource.Npc(spawn.EnemyIds[i], "dmg:" + SoakScenarios.Label(spawn.EnemyIds[i])),
                        Pos = pos,
                        Control = Control.Ai
                    });
                }
                gen.Info.Set("name", encounter.Name).Set("specialGroup", g.Group).Set("row", g.Row).Set("count", spawn.Count)
                        .Set("warnings", spawn.Warnings.Count > 0 ? spawn.Warnings : null);
                return gen;
            }
            catch
            {
                DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                throw;
            }
        }

        /// <summary>
        /// The scenario's OnSetup (after the spawn and the tweaks, before the trace and the fight): writes what the spawn
        /// configured on every generated creature into the job's generated info as "facts", which the trace's "generated"
        /// event then carries: ids, how many are alive and the first one's hit points, the first creature's aura, breath and
        /// secondary breath, how many have a stench, a breath weapon, a castable spell, the feat Flyby Attack, their land
        /// speed, Fly tag, fly speed and maneuverability, how many fly and their movement budget (batch 16 step 2), the
        /// entry's text lines, and whether the planned member exists.
        /// </summary>
        private static void RecordFacts(ScenarioContext ctx)
        {
            if (!_jobs.TryGetValue(ctx, out JobData job) || job.Info == null)
                return;
            var facts = new JsonObj();
            job.Info.Set("facts", facts);
            Dictionary<string, string> keyToSpawn = job.KeyToSpawn;
            var ids = new List<string>();
            int count = 0, alive = 0, stench = 0, withBreath = 0, castable = 0, flyby = 0, breathText = 0, flyText = 0, spLines = 0, flying = 0;
            string stenchData = null, baseSpeed = null, flyTag = null, flySpeed = null, moveRange = null;
            int withSla = 0, slaText = 0;
            string slaList = null;
            foreach (KeyValuePair<string, string> kv in keyToSpawn.OrderBy(kv => kv.Key.Length).ThenBy(kv => kv.Key, StringComparer.Ordinal))
            {
                CharacterController c = ctx.Get(kv.Key);
                if (c == null || c.Stats == null)
                    continue;
                count++;
                if (c.Stats.CurrentHP > 0 && !c.Stats.IsDead)
                    alive++;
                NPCDefinition def = NPCDatabase.Get(kv.Value);
                ids.Add(SoakScenarios.Label(kv.Value));
                if (c.HasStenchAura)
                {
                    stench++;
                    StenchDefinition sd = c.GetStenchDefinition(); // batch 16 step 14: the definition replaced StenchAuraDC/Range; same text
                    stenchData = (sd != null ? sd.SaveDC : 0) + "|" + (sd != null ? sd.RangeFeet : 0);
                }
                if (c.HasBreathWeapon)
                    withBreath++;
                if (def != null && GameManager.HasCastableSpellForPersonality(def, c))
                    castable++;
                if (c.Stats.HasFeat("Flyby Attack"))
                    flyby++;
                List<string> text = def != null && def.SpecialAbilities != null ? def.SpecialAbilities : new List<string>();
                if (text.Any(t => t.IndexOf("Breath Weapon", StringComparison.OrdinalIgnoreCase) >= 0))
                    breathText++;
                if (text.Any(t => t.StartsWith("Fly ", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Flight", StringComparison.OrdinalIgnoreCase)))
                    flyText++;
                spLines = Math.Max(spLines, text.Count(t => t.Contains("(Sp)")));
                // The spell-like abilities the spawn granted and the entry's printed line (batch 16 step 17, CRE-017).
                SpellLikeAbilityState slaState = SpellLikeAbilityRules.StateOf(c);
                if (slaState != null && slaState.Count > 0)
                    withSla++;
                if (text.Any(t => t.StartsWith("Spell-Like Abilities (Sp):", StringComparison.Ordinal)))
                    slaText++;
                if (count == 1)
                    slaList = slaState == null ? "none"
                        : string.Join(",", slaState.Abilities.Select(a => a.SpellId + " " + a.DescribeFrequency()
                            + (a.CasterLevel > 0 ? " CL" + a.CasterLevel : "")));
                string speed = c.Stats.BaseSpeed.ToString();
                baseSpeed = baseSpeed == null || baseSpeed == speed ? speed : "mixed";
                string tag = c.Stats.CreatureTags != null ? c.Stats.CreatureTags.FirstOrDefault(t => t.StartsWith("Fly", StringComparison.Ordinal)) : null;
                flyTag = flyTag == null || flyTag == "none" ? tag ?? "none" : flyTag;
                string fly = c.Stats.FlySpeedFeet + "|" + c.Stats.FlyManeuverability;
                flySpeed = flySpeed == null || flySpeed == fly ? fly : "mixed";
                string range = c.Stats.MoveRange.ToString();
                moveRange = moveRange == null || moveRange == range ? range : "mixed";
                if (AerialMovementRules.IsFlying(c))
                    flying++;

                if (count > 1)
                    continue;
                // The first creature's own abilities.
                Fact(facts, "hp", c.Stats.CurrentHP);
                AuraAbilityDefinition aura = c.HasAuraAbility ? c.GetAuraAbilityDefinition() : null;
                Fact(facts, "aura", aura == null ? "none"
                    : aura.Name + "|" + (aura.IsWillSave ? "Will" : "Fort") + "|" + aura.SaveDC + "|" + aura.RangeFeet + "|"
                      + (AuraEffectRules.ConditionFor(aura.Effect)?.ToString() ?? aura.Effect.ToString()) + "|" + AuraEffectRules.DescribeDuration(aura));
                BreathWeaponDefinition bw = c.HasBreathWeapon ? c.GetBreathWeaponDefinition() : null;
                bool damaging = bw != null && bw.DamageCount > 0 && bw.DamageDice > 0;
                Fact(facts, "breath", bw == null ? "none"
                    : bw.Shape + "|" + bw.RangeFeet + "|" + bw.DamageCount + "d" + bw.DamageDice + "|" + (damaging ? bw.DamageType + "|" : "")
                      + bw.SaveType + "|" + bw.SaveDC + "|" + (c.IsBreathWeaponReady ? "ready" : "not ready"));
                Fact(facts, "breathUsesPerDay", bw != null ? bw.UsesPerDay : 0);
                // The breath modes (batch 16 step 10): how many, mode 0's failed-save effect, and mode 1 (a metallic gas, the
                // digester's stream).
                Fact(facts, "breathModes", c.BreathModeCount);
                Fact(facts, "breathEffect", bw == null || bw.FailedSaveEffect == null ? "none"
                    : bw.FailedSaveEffect.Kind + "|" + bw.FailedSaveEffect.DurationText() + "|" + (bw.SaveNegates ? "negates" : "half"));
                BreathWeaponDefinition gas = c.GetBreathMode(1);
                Fact(facts, "gas", gas == null ? "none"
                    : gas.Shape + "|" + gas.RangeFeet + "|" + gas.SaveType + "|" + gas.SaveDC + "|"
                      + (gas.FailedSaveEffect == null ? "none" : gas.FailedSaveEffect.Kind + ":" + gas.FailedSaveEffect.Condition + "|" + gas.FailedSaveEffect.DurationText())
                      + "|" + (gas.SaveNegates ? "negates" : "half"));
            }
            Fact(facts, "count", count);
            Fact(facts, "alive", alive + " of " + count);
            Fact(facts, "ids", string.Join(",", ids));
            Fact(facts, "stench", stench + " of " + count + "|" + (stenchData ?? "0|0"));
            Fact(facts, "withBreath", withBreath);
            Fact(facts, "castable", castable);
            Fact(facts, "flyby", flyby + " of " + count);
            Fact(facts, "breathText", breathText + " of " + count);
            Fact(facts, "flyText", flyText + " of " + count);
            Fact(facts, "spLines", spLines);
            // Spell-like abilities (batch 16 step 17): how many were granted any, how many entries print the data's line, and
            // the first creature's list ("<spell id> <frequency>[ CL<n>]", comma-separated, in the MM's order).
            Fact(facts, "withSla", withSla + " of " + count);
            Fact(facts, "slaText", slaText + " of " + count);
            Fact(facts, "sla", slaList ?? "none");
            Fact(facts, "baseSpeed", baseSpeed ?? "none");
            Fact(facts, "flyTag", flyTag ?? "none");
            // The fly speed and maneuverability, how many fly and the movement budget (batch 16 step 2).
            Fact(facts, "flySpeed", flySpeed ?? "none");
            Fact(facts, "flying", flying + " of " + count);
            Fact(facts, "moveRange", moveRange ?? "none");
        }

        // ── Facts ───────────────────────────────────────────────────────────────────────────────────────

        private static void Fact(JsonObj facts, string key, object value)
            => facts.Set(key, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        /// <summary>The fact <paramref name="key"/> of the job's generated info (the trace's "generated" event), or null.</summary>
        private static string FactOf(TraceView v, string key)
        {
            TraceEvent generated = v.Of("generated").FirstOrDefault();
            JsonObj facts = (generated?.Get("info") as JsonObj)?.Get("facts") as JsonObj;
            return facts?.Get(key) as string;
        }

        private static ExpectResult FactTest(TraceView v, string key, Func<string, bool> test, string want)
        {
            string got = FactOf(v, key);
            if (got == null)
                return ExpectResult.Inconclusive("no fact " + key + " in the generated info");
            return test(got) ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + want);
        }

        private static ExpectResult FactIs(TraceView v, string key, string want) => FactTest(v, key, got => got == want, want);

        private static ExpectResult FactStartsWith(TraceView v, string key, string prefix)
            => FactTest(v, key, got => got.StartsWith(prefix, StringComparison.Ordinal), prefix + "...");

        private static ExpectResult FactContains(TraceView v, string key, string part)
            => FactTest(v, key, got => got.Contains(part), "..." + part + "...");

        /// <summary>Both results: the first that is not a pass, else a pass with both details and both results' seqs.</summary>
        private static ExpectResult And(this ExpectResult a, ExpectResult b)
        {
            if (!a.IsPass)
                return a;
            if (!b.IsPass)
                return b;
            return ExpectResult.Pass(a.Detail + "; " + b.Detail, (a.Seqs ?? new int[0]).Concat(b.Seqs ?? new int[0]).ToArray());
        }
    }
}
#endif
