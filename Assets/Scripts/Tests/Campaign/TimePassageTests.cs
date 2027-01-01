#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// Time passes for the party outside a fight (TimePassage, RoundCounters; gameplay loop step 29). Every kind of count that runs on a
/// member: ten rounds one by one and ten at once leave the same creature and the same lines in the log, a count of n is over after
/// n rounds and not after n - 1, and one round does what the round boundary of a fight does. Then the order of the ends, what never
/// runs out, members off the field, the gear of the dead and of the stash, the hour (nonlethal damage, a ring of regeneration),
/// the clock as the only caller, and a day's spells by the clock (W10). Play only. The heroes are the suite's own
/// (AftermathSplitTests.Make); no count is on the scene's party while it runs.
/// </summary>
public static class TimePassageTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== TIME PASSAGE TESTS (gameplay loop step 29) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Time passage tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            Action<string> hook = ScenarioHooks.CombatLog;
            try
            {
                foreach (Kind kind in Kinds())
                    TestKind(gm, kind);
                foreach (Kind kind in EachRoundKinds())
                    TestEachRound(gm, kind);
                TestTrackedFlag(gm);
                TestOrder(gm);
                TestNextStage(gm);
                TestEndless(gm);
                TestDeathInBetween(gm);
                TestWhereTheyAre(gm);
                TestLooseItems(gm);
                TestMeldedGearComesBack(gm);
                TestRecordsEndWithTheirCondition(gm);
                gm.Harness_KeepSession(() => TestNonlethalByTheHour(gm));
                gm.Harness_KeepSession(() => TestRegenerationRing(gm));
                gm.Harness_KeepSession(() => TestFightTime(gm));
                gm.Harness_KeepSession(() => TestADayByTheClock(gm));
                gm.Harness_KeepSession(() => TestDawn(gm));
            }
            finally
            {
                ScenarioHooks.CombatLog = hook;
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

    private sealed class Kind
    {
        public string Name, Class = "Fighter";
        /// <summary>The start of the counter's name in RoundCounters.</summary>
        public string Counter;
        /// <summary>Puts it on the hero with this many rounds.</summary>
        public Action<GameManager, CharacterController, int> Start;
        /// <summary>The round boundary of a fight ticks it; else a creature's own count or turn does.</summary>
        public bool AtTheBoundary = true;
    }

    private static List<CampaignMember> Members(params CharacterController[] heroes)
        => heroes.Select(h => new CampaignMember { Id = h.Stats.CharacterName, Name = h.Stats.CharacterName, Controller = h }).ToList();

    private static ElapseReport Pass(GameManager gm, long rounds, params CharacterController[] heroes) => TimePassage.PassRounds(gm, Members(heroes), rounds);

    /// <summary>Runs <paramref name="act"/> and returns what it wrote into the combat log, but for a rage's line of every round.</summary>
    private static List<string> LogOf(Action act)
    {
        var lines = new List<string>();
        ScenarioHooks.CombatLog = lines.Add;
        try { act(); }
        finally { ScenarioHooks.CombatLog = null; }
        lines.RemoveAll(l => l.Contains(": Rage - "));
        return lines.Select(PartyLog.Plain).ToList(); // a name in a line carries the creature's number
    }

    private static List<RoundCounter> CountersOf(CharacterController hero)
        => RoundCounters.Of(hero).Concat(RoundCounters.OfItems(RoundCounters.ItemsOn(hero)))
            .Concat(EffectService.GetActiveEmanations().Exists(e => e.CenterCreature == hero) ? RoundCounters.OfEmanations() : new List<RoundCounter>()).ToList();

    /// <summary>The creature as text: every number and flag of its stats, what runs on it, its hit points and shape.</summary>
    internal static string State(CharacterController hero)
    {
        IEnumerable<string> fields = typeof(CharacterStats).GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(int) || f.FieldType == typeof(bool) || f.FieldType == typeof(float)).Select(f => f.Name + "=" + f.GetValue(hero.Stats));
        return $"hp {hero.Stats.CurrentHP}/{hero.Stats.TotalMaxHP}, nonlethal {hero.Stats.NonlethalDamage}, {hero.CurrentHPState}, shaped {WildShapeRules.IsWildShaped(hero.Stats)}, "
            + string.Join(",", ((AbilityType[])Enum.GetValues(typeof(AbilityType))).Select(a => hero.Stats.GetEffectiveAbilityScore(a))) + " | "
            + string.Join(", ", CountersOf(hero).Select(c => c.Name + " " + c.RoundsLeft)) + " | " + string.Join(";", fields);
    }

    /// <summary>The first field in which two states differ.</summary>
    internal static string Difference(string a, string b)
    {
        string[] x = a.Split(';', '|'), y = b.Split(';', '|');
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
            if (x[i] != y[i])
                return x[i] + " / " + y[i];
        return x.Length == y.Length ? "" : "another number of fields";
    }

    private static void With(string characterClass, int heroes, Action<CharacterController[]> test)
    {
        // One name for all, so that the lines in the log can be compared.
        CharacterController[] made = Enumerable.Range(0, heroes).Select(i => AftermathSplitTests.Make("Hero", characterClass)).ToArray();
        try { test(made); }
        finally
        {
            foreach (CharacterController hero in made)
                EffectService.UnregisterEmanation(hero);
            TestHelpers.DestroyCharacters(made);
        }
    }

    private static ItemData Sword(int rounds)
    {
        ItemData sword = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
        sword.ActiveSpellEffects.Add(new ItemSpellEffect(SpellNames.MAGIC_WEAPON, "Magic Weapon", "Hero", 5, rounds));
        return sword;
    }

    // ── The kinds ───────────────────────────────────────────────────────

    private static IEnumerable<Kind> Kinds()
    {
        yield return new Kind { Name = "a tracked spell", Counter = "spell bless", Start = (gm, c, n) => c.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5, durationRounds: n) };
        yield return new Kind { Name = "a condition", Counter = "condition Shaken", Start = (gm, c, n) => gm.ApplyCondition(c, CombatConditionType.Shaken, n, null) };
        yield return new Kind { Name = "Resist Energy", Counter = "resist energy", Start = (gm, c, n) => c.Stats.SetResistEnergyEffect(new ResistEnergyEffectData { EnergyType = ResistEnergyType.Fire, ResistanceAmount = 10, DurationRemainingRounds = n }) };
        yield return new Kind { Name = "Protection from Energy", Counter = "protection from energy", Start = (gm, c, n) => (c.Stats.ActiveProtectionFromEnergyEffects ??= new List<ProtectionFromEnergyEffectData>())
            .Add(new ProtectionFromEnergyEffectData { EnergyType = ResistEnergyType.Cold, MaxAbsorptionPoints = 60, RemainingAbsorptionPoints = 60, DurationRemainingRounds = n }) };
        yield return new Kind { Name = "Ray of Enfeeblement", Counter = "enfeeblement", Start = (gm, c, n) => c.ApplyEnfeeblementEffect(4, n, null) };
        yield return new Kind { Name = "Touch of Idiocy", Counter = "touch of idiocy", Start = (gm, c, n) => c.ApplyTouchOfIdiocyEffect(2, 3, 1, n, null) };
        yield return new Kind { Name = "Vampiric Touch's hit points", Counter = "temporary hit points", Start = (gm, c, n) => c.ApplyFalseLifeEffect(FalseLifeEffectData.CreateGenericTempHP(SpellNames.VAMPIRIC_TOUCH, "Vampiric Touch", 9, 5, n, c)) };
        yield return new Kind { Name = "a control link", Counter = "control", Start = (gm, c, n) => c.ApplyCommandUndeadEffect(CommandUndeadEffectData.CreateForNonintelligent(null, c, 5, n)) };
        yield return new Kind { Name = "a spell on an item", Counter = "item spell", Start = (gm, c, n) => c.InventoryComp.CharacterInventory.AddItem(Sword(n)) };
        yield return new Kind { Name = "a magic circle", Counter = "emanation", Start = (gm, c, n) => EffectService.RegisterEmanation(new MagicCircleEffectData { CenterCreature = c, WardedAlignment = AlignmentProtectionType.Evil, SourceSpellId = SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, CasterLevel = 5, RemainingRounds = n }) };
        yield return new Kind { Name = "wild shape", Class = "Druid", Counter = "wild shape", Start = (gm, c, n) =>
        {
            c.StartNewTurn();
            WildShapeResult shaped = WildShapeRules.Assume(c, "wolf_pack_hunter");
            if (!shaped.Performed)
                throw new InvalidOperationException("no wild shape: " + shaped.Refusal);
            c.Stats.ActiveWildShape.DurationRounds = n;
        } };

        foreach ((string spell, Action<CharacterStats, int> set) in new (string, Action<CharacterStats, int>)[]
        {
            (SpellNames.DEATH_KNELL, (s, n) => { s.DeathKnellActive = true; s.DeathKnellRoundsRemaining = n; }),
            (SpellNames.SILENCE, (s, n) => { s.SilenceActive = true; s.SilenceRoundsRemaining = n; }),
            (SpellNames.ALIGN_WEAPON, (s, n) => { s.AlignWeaponActive = true; s.AlignWeaponRoundsRemaining = n; }),
            (SpellNames.PRAYER, (s, n) => { s.PrayerActive = true; s.PrayerRoundsRemaining = n; }),
            (SpellNames.DEATH_WARD, (s, n) => { s.DeathWardActive = true; s.DeathWardRoundsRemaining = n; }),
            (SpellNames.DIVINE_POWER, (s, n) => { s.DivinePowerActive = true; s.DivinePowerRoundsRemaining = n; }),
            (SpellNames.FREEDOM_OF_MOVEMENT, (s, n) => { s.FreedomOfMovementActive = true; s.FreedomOfMovementRoundsRemaining = n; }),
            (SpellNames.SPELL_IMMUNITY, (s, n) => { s.SpellImmunityActive = true; s.SpellImmunityRoundsRemaining = n; }),
            (SpellNames.REPEL_VERMIN, (s, n) => { s.RepelVerminActive = true; s.RepelVerminRoundsRemaining = n; }),
            (SpellNames.NEUTRALIZE_POISON, (s, n) => { s.NeutralizePoisonImmunityActive = true; s.NeutralizePoisonImmunityRoundsRemaining = n; }),
        })
            yield return new Kind { Name = "the flag of " + spell + " without a tracked effect", Counter = "flag " + spell, Start = (gm, c, n) => set(c.Stats, n) };

        yield return new Kind { Name = "rage", Class = "Barbarian", Counter = "rage", AtTheBoundary = false, Start = (gm, c, n) => { c.Stats.ActivateRage(); c.Stats.RageRoundsRemaining = n; } };
        yield return new Kind { Name = "the strength domain's power", Class = "Cleric", Counter = "strength domain", AtTheBoundary = false, Start = (gm, c, n) => { c.Stats.TemporarySTRBonus += 5; c.Stats.StrengthDomainBonusRounds = n; } };
        yield return new Kind { Name = "the travel domain's power", Class = "Cleric", Counter = "travel domain", AtTheBoundary = false, Start = (gm, c, n) => c.Stats.TravelDomainFreedomRounds = n };
        yield return new Kind { Name = "a breath's recharge", Counter = "breath recharge", AtTheBoundary = false, Start = (gm, c, n) =>
        {
            c.ConfigureBreathWeapon(new BreathWeaponDefinition { RechargeRounds = n });
            c.UseBreathWeapon();
        } };
        yield return new Kind { Name = "a ranged special attack's recharge", Counter = "ranged special recharge", AtTheBoundary = false, Start = (gm, c, n) =>
        {
            c.ConfigureRangedSpecialAttack(new RangedSpecialAttackDefinition { Name = "Test", CooldownRounds = n });
            c.ApplyRangedSpecialAttackCooldown();
        } };
        yield return new Kind { Name = "a terrain power", Counter = "terrain manipulation", AtTheBoundary = false, Start = (gm, c, n) => c.ConfigureTerrainManipulation(new TerrainManipulationDefinition { DurationRounds = n }) };
    }

    private static void TestKind(GameManager gm, Kind kind)
    {
        bool Runs(CharacterController c) => CountersOf(c).Exists(x => x.Name.StartsWith(kind.Counter, StringComparison.Ordinal));
        // An area around a creature ticks for everybody, so one hero at a time has his.
        string After(CharacterController hero, int n, Action<CharacterController> pass, List<string> log)
        {
            kind.Start(gm, hero, n);
            log.AddRange(LogOf(() => pass(hero)));
            string state = State(hero);
            if (kind.Counter == "emanation")
                EffectService.UnregisterEmanation(hero);
            return state;
        }
        void TenTimesOne(CharacterController hero) { for (int i = 0; i < 10; i++) Pass(gm, 1, hero); }

        var problems = new List<string>();
        int ends = 0;
        foreach (int n in new[] { 1, 9, 10, 11, 2 * Hour, 8 * Hour })
            With(kind.Class, 3, heroes =>
            {
                List<string> oneByOne = new List<string>(), atOnce = new List<string>();
                string difference = Difference(After(heroes[0], n, TenTimesOne, oneByOne), After(heroes[1], n, h => Pass(gm, 10, h), atOnce));
                if (difference.Length > 0)
                    problems.Add(n + ": ten rounds one by one and at once: " + difference);
                if (!oneByOne.SequenceEqual(atOnce))
                    problems.Add(n + ": log '" + string.Join(" / ", oneByOne) + "' and '" + string.Join(" / ", atOnce) + "'");
                if (n <= 10 && atOnce.Count > 0)
                    ends++;

                CharacterController last = heroes[2];
                kind.Start(gm, last, n);
                RoundCounter counter = CountersOf(last).Find(x => x.Name.StartsWith(kind.Counter, StringComparison.Ordinal));
                if (counter == null || counter.RoundsLeft != n || counter.EachRound)
                    problems.Add(n + ": RoundCounters has " + (counter != null ? counter.Name + " " + counter.RoundsLeft : "nothing"));
                ElapseReport before = Pass(gm, n - 1, last);
                if (!Runs(last) || before.Ticks > 1)
                    problems.Add(n + ": over after " + (n - 1) + " rounds, or played round by round (" + before.Ticks + ")");
                Pass(gm, 1, last);
                if (Runs(last))
                    problems.Add(n + ": still there after " + n + " rounds");
            });
        Assert(problems.Count == 0, "Outside a fight " + kind.Name + " counts down: ten rounds at once are ten rounds, n rounds end it and n - 1 do not", string.Join("; ", problems));
        if (ends > 0)
            Assert(ends == 3, "Its end says so in the log, however the time passes: " + kind.Name, ends + " of 3");

        if (!kind.AtTheBoundary)
            return;
        problems.Clear();
        foreach (int n in new[] { 1, 5 })
            With(kind.Class, 2, heroes =>
            {
                List<string> fight = new List<string>(), outside = new List<string>();
                var party = new List<CharacterController>(gm.PCs);
                gm.PCs.Clear();
                gm.PCs.Add(heroes[0]);
                string inFight;
                try { inFight = After(heroes[0], n, h => gm.Harness_TickRoundBoundary(), fight); }
                finally
                {
                    gm.PCs.Clear();
                    gm.PCs.AddRange(party);
                }
                string difference = Difference(inFight, After(heroes[1], n, h => Pass(gm, 1, h), outside));
                if (difference.Length > 0 || !fight.SequenceEqual(outside))
                    problems.Add(n + ": " + difference + ", log '" + string.Join(" / ", fight) + "' and '" + string.Join(" / ", outside) + "'");
            });
        Assert(problems.Count == 0, "One round does to " + kind.Name + " what the round boundary of a fight does", string.Join("; ", problems));
    }

    // ── What acts each round ────────────────────────────────────────────

    private static IEnumerable<Kind> EachRoundKinds()
    {
        yield return new Kind { Name = "an acid arrow", Counter = "acid arrow", Start = (gm, c, n) => c.ApplyMelfsAcidArrowEffect(4, null) };
        yield return new Kind { Name = "a bleeding wound", Counter = "bleeding", Start = (gm, c, n) => gm.ApplyCondition(c, CombatConditionType.Bleeding, -1, null) };
        yield return new Kind { Name = "a dying hero", Counter = "dying", Start = (gm, c, n) => c.Stats.CurrentHP = -1 };
        yield return new Kind { Name = "regeneration held up for a round", Counter = "regeneration", Start = (gm, c, n) =>
        {
            c.ConfigureRegeneration(2, DamageBypassTag.None);
            c.Stats.CurrentHP -= 11;
        } };
        yield return new Kind { Name = "a song that lingers", Class = "Bard", Counter = "bardic music", Start = (gm, c, n) =>
        {
            c.Stats.InitializeSkills("Bard", 5);
            c.Stats.Skills[BardicMusicRules.PerformSkill].Ranks = 8;
            c.Actions.Reset();
            BardicMusicRules.Start(c, BardicAbility.InspireCourage, null, null, new[] { c });
            c.Stats.BardBardicMusic.StopPerformance(); // the song's bonus stays for a while
        } };
        yield return new Kind { Name = "True Strike", Class = "Wizard", Counter = "true strike", Start = (gm, c, n) => c.gameObject.AddComponent<TrueStrikeEffect>().Initialize(c, gm, 3) };
    }

    private static void TestEachRound(GameManager gm, Kind kind)
        => With(kind.Class, 2, heroes =>
        {
            foreach (CharacterController hero in heroes)
                kind.Start(gm, hero, 0);
            RoundCounter counter = CountersOf(heroes[0]).Find(x => x.Name == kind.Counter);
            string start = State(heroes[0]);
            Random.InitState(29);
            List<string> oneByOne = LogOf(() => { for (int i = 0; i < 10; i++) Pass(gm, 1, heroes[0]); });
            Random.InitState(29);
            List<string> atOnce = LogOf(() => Pass(gm, 10, heroes[1]));
            string difference = Difference(State(heroes[0]), State(heroes[1]));
            Assert(counter != null && counter.EachRound && counter.RoundsLeft == 1 && difference.Length == 0 && oneByOne.SequenceEqual(atOnce) && State(heroes[1]) != start,
                "No round of " + kind.Name + " is jumped over", $"{(counter != null ? "each round " + counter.EachRound : "no counter")}, {difference}, {oneByOne.Count} and {atOnce.Count} lines, changed {State(heroes[1]) != start}");
            Assert(kind.Counter == "bleeding" ? heroes[1].Stats.CurrentHP == heroes[1].Stats.TotalMaxHP - 10 : !CountersOf(heroes[1]).Exists(x => x.Name == kind.Counter),
                kind.Counter == "bleeding" ? "It costs a hit point in each (MM p.238)" : "It is over in its time: " + kind.Name, State(heroes[1]).Split('|')[0]);
        });

    // ── What only repeats a tracked effect ──────────────────────────────

    private static void TestTrackedFlag(GameManager gm)
        => With("Cleric", 1, heroes =>
        {
            CharacterController hero = heroes[0];
            gm.Harness_RunSingleTargetHandler(hero, hero, AftermathSplitTests.Spell(SpellNames.DEATH_WARD));
            int rounds = hero.StatusEffectManager.GetRemainingRounds(SpellNames.DEATH_WARD);
            bool once = CountersOf(hero).Count == 1;
            Pass(gm, rounds - 1, hero);
            bool shown = hero.Stats.DeathWardActive && hero.Stats.DeathWardRoundsRemaining == 1;
            List<string> log = LogOf(() => Pass(gm, 1, hero));
            Assert(rounds > 1 && once && shown && !hero.Stats.DeathWardActive && log.Count == 1, "A flag with a tracked effect has no count of its own: it shows the effect's rounds and goes with it, with one line in the log",
                $"{rounds} rounds, one counter {once}, shown {shown}, {log.Count} lines");
        });

    // ── Ends ────────────────────────────────────────────────────────────

    private static void TestOrder(GameManager gm)
        => With("Fighter", 2, heroes =>
        {
            CharacterController a = heroes[0], b = heroes[1];
            a.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5, durationRounds: 8);
            b.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.SHIELD_OF_FAITH), "Hero", 5, durationRounds: 5);
            a.Stats.SetResistEnergyEffect(new ResistEnergyEffectData { EnergyType = ResistEnergyType.Fire, ResistanceAmount = 10, DurationRemainingRounds = 700 });
            ElapseReport report = null;
            List<string> log = LogOf(() => report = Pass(gm, 600, a, b));
            Assert(log.Count == 2 && log[0].Contains("Shield of Faith") && log[1].Contains("Bless"), "Two effects with different ends finish in their order, whoever bears them", string.Join(" / ", log));
            Assert(report.Rounds == 600 && report.Ticks == 3 && a.Stats.ActiveResistEnergyEffects[0].DurationRemainingRounds == 100, "Six hundred rounds are three played ones: two ends and the last", report.Ticks + " played");
            report = Pass(gm, 0, a, b);
            Assert(report.Rounds == 0 && report.Ticks == 0 && a.Stats.ActiveResistEnergyEffects[0].DurationRemainingRounds == 100, "No time, no change");
        });

    /// <summary>Color Spray's stages: the end of one begins the next, whose rounds are part of the same time.</summary>
    private static void TestNextStage(GameManager gm)
    {
        string After(int rounds)
        {
            string left = null;
            With("Fighter", 1, heroes =>
            {
                CharacterController hero = heroes[0];
                var spray = new ColorSprayEffectData { SourceSpellId = SpellNames.COLOR_SPRAY, SourceEffectName = "Color Spray", HitDice = 4, HdTier = 2, CurrentStage = 1, NextStage = 2,
                    RemainingDuration = 4, Stage1Duration = 4, Stage2Duration = 3 };
                gm.ApplyCondition(hero, CombatConditionType.Stunned, 4, null, spray, sourceNameOverride: "Color Spray", sourceCategory: "Spell", sourceId: SpellNames.COLOR_SPRAY);
                Pass(gm, rounds, hero);
                left = spray.CurrentStage + ": " + string.Join(", ", CountersOf(hero).Select(c => c.Name + " " + c.RoundsLeft));
            });
            return left;
        }
        string at3 = After(3), at6 = After(6), at20 = After(20);
        Assert(at3 == "1: condition Stunned 1" && at6 == "2: condition Stunned 1" && !at20.Contains("condition"), "An effect that leaves another one behind: both run in the time that passes", at3 + " / " + at6 + " / " + at20);
    }

    private static void TestEndless(GameManager gm)
        => With("Wizard", 1, heroes =>
        {
            CharacterController hero = heroes[0];
            ActiveSpellEffect lasting = hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5), held = hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.SHIELD_OF_FAITH), "Hero", 5);
            lasting.RemainingRounds = -1;
            held.RemainingRounds = -2;
            hero.ApplyPetrification(null, "Gorgon", "Breath", "test");
            hero.InventoryComp.CharacterInventory.AddItem(Sword(-1));
            hero.Stats.RingGrantsFreedomOfMovement = hero.Stats.FreedomOfMovementActive = true; // a worn ring: a flag without a count
            ElapseReport report = Pass(gm, 8 * Hour, hero);
            Assert(report.Ticks == 0 && report.Rounds == 8 * Hour, "Nothing with an end runs: eight hours pass in one jump", report.Ticks + " played");
            gm.ApplyCondition(hero, CombatConditionType.Shaken, 20, null);
            Pass(gm, 8 * Hour, hero);
            Assert(lasting.RemainingRounds == -1 && held.RemainingRounds == -2 && hero.StatusEffectManager.ActiveEffects.Count == 2 && hero.GetActiveConditions().Exists(c => c.Type == CombatConditionType.Petrified && c.RemainingRounds == -1)
                   && hero.Stats.FreedomOfMovementActive && !hero.HasCondition(CombatConditionType.Shaken), "A permanent effect, one held by concentration, petrification and a worn ring never run out", State(hero).Split('|')[1]);
        });

    private static void TestDeathInBetween(GameManager gm)
        => With("Fighter", 2, heroes =>
        {
            CharacterController bleeding = heroes[0], other = heroes[1];
            bleeding.Stats.CurrentHP = -5;
            gm.ApplyCondition(bleeding, CombatConditionType.Bleeding, -1, null);
            other.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5, durationRounds: 200);
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            ScenarioHooks.RollFilter = (sides, context, natural) => context == CharacterController.StabilizationCheckContext ? 50 : natural;
            ElapseReport report;
            try { report = Pass(gm, 100, bleeding, other); }
            finally { ScenarioHooks.RollFilter = filter; }
            // From -5 by 2 a round, the wound and the failed dying roll: dead in the third, then one stretch for the rest.
            Assert(bleeding.IsDead && report.Ticks == 4 && other.StatusEffectManager.GetRemainingRounds(SpellNames.BLESS) == 100,
                "Who bleeds to death on the way is left out from there on, and time goes on for the others", $"dead {bleeding.IsDead}, {report.Ticks} played");
        });

    // ── Who and where ───────────────────────────────────────────────────

    private static void TestWhereTheyAre(GameManager gm)
        => With("Fighter", 2, heroes =>
        {
            CharacterController here = heroes[0], away = heroes[1];
            foreach (CharacterController hero in heroes)
                foreach (Kind kind in Kinds().Where(k => k.Class == "Fighter" && k.Counter != "emanation"))
                    kind.Start(gm, hero, 700);
            away.gameObject.SetActive(false);
            Pass(gm, 650, here, away);
            string difference = Difference(State(here), State(away));
            int counts = CountersOf(away).Count;
            Assert(difference.Length == 0 && counts > 15 && CountersOf(away).TrueForAll(c => c.RoundsLeft == 50), "A member on an inactive object, one who stays in town, loses the same rounds", difference + ", " + counts + " counts");
            Pass(gm, 50, here, away);
            Assert(CountersOf(away).Count == 0 && Difference(State(here), State(away)).Length == 0, "and everything ends for him too", string.Join(", ", CountersOf(away).Select(c => c.Name)));
        });

    private static void TestLooseItems(GameManager gm)
        => With("Druid", 3, heroes =>
        {
            CharacterController dead = heroes[0], druid = heroes[1], living = heroes[2];
            ItemData inStash = Sword(20), onTheDead = Sword(20), melded = Sword(20), carried = Sword(20);
            gm.Campaign.Stash.Unlock();
            gm.Campaign.Stash.AddItem(inStash);
            dead.InventoryComp.CharacterInventory.AddItem(onTheDead);
            dead.Stats.CurrentHP = -10;
            living.InventoryComp.CharacterInventory.AddItem(carried);
            druid.StartNewTurn();
            WildShapeRules.Assume(druid, "wolf_pack_hunter");
            druid.Stats.ActiveWildShape.MeldedEquipment.Add(new KeyValuePair<EquipSlot, ItemData>(EquipSlot.RightHand, melded));
            CampaignMember fallen = gm.Campaign.Join("Dead", -1, dead);
            try
            {
                ItemData[] all = { inStash, onTheDead, melded, carried };
                Pass(gm, 19, druid, living);
                string at19 = string.Join(" ", all.Select(i => i.ActiveSpellEffects.Count > 0 ? i.ActiveSpellEffects[0].RemainingRounds : 0));
                List<string> log = LogOf(() => Pass(gm, 1, druid, living));
                Assert(at19 == "1 1 1 1" && all.All(i => i.ActiveSpellEffects.Count == 0) && log.Count == 4, "The spells on what lies in the stash, on a dead member and in a wild shape run on like those at hand", at19 + ", " + string.Join(" / ", log));
            }
            finally
            {
                gm.Campaign.Members.Remove(fallen);
                gm.Campaign.Stash.RemoveItem(inStash);
            }
        });

    /// <summary>The round that ends a wild shape gives the gear back; the spells on it lose that one round, whichever way it ends.</summary>
    private static void TestMeldedGearComesBack(GameManager gm)
        => With("Druid", 2, heroes =>
        {
            var swords = new List<ItemData>();
            foreach (CharacterController druid in heroes)
            {
                ItemData sword = Sword(7);
                druid.InventoryComp.CharacterInventory.RightHandSlot = sword;
                druid.StartNewTurn();
                WildShapeRules.Assume(druid, "wolf_pack_hunter");
                druid.Stats.ActiveWildShape.DurationRounds = 5;
                swords.Add(sword);
            }
            bool melded = heroes.All(d => d.InventoryComp.CharacterInventory.RightHandSlot == null && d.Stats.ActiveWildShape.MeldedEquipment.Exists(p => swords.Contains(p.Value)));
            string Left() => string.Join(" ", swords.Select(s => s.ActiveSpellEffects.Count > 0 ? s.ActiveSpellEffects[0].RemainingRounds : 0));
            Pass(gm, 4, heroes);
            string at4 = Left();
            Pass(gm, 1, heroes);
            string at5 = Left();
            bool back = Enumerable.Range(0, 2).All(i => !WildShapeRules.IsWildShaped(heroes[i].Stats) && heroes[i].InventoryComp.CharacterInventory.RightHandSlot == swords[i]);
            Pass(gm, 1, heroes);
            string at6 = Left();
            Pass(gm, 1, heroes);
            Assert(melded && back && at4 == "3 3" && at5 == "2 2" && at6 == "1 1" && Left() == "0 0", "The spells on melded gear lose one round, not two, in the round that ends the wild shape and gives the gear back",
                $"melded {melded}, back {back}, {at4} / {at5} / {at6} / {Left()}");
        });

    private static void TestRecordsEndWithTheirCondition(GameManager gm)
        => With("Fighter", 3, heroes =>
        {
            CharacterController caster = heroes[2], scared = heroes[0], held = heroes[1];
            scared.ApplyScareEffect(ScareEffectData.CreateFrightened(5, caster, 4));
            held.ApplyGhoulTouchEffect(GhoulTouchEffectData.CreateGhoulTouchWithDuration(4, caster, held));
            Pass(gm, 3, scared, held);
            bool before = scared.IsFrightened() && scared.HasActiveScareEffect && held.IsParalyzed() && held.HasActiveGhoulTouchEffect;
            Pass(gm, 1, scared, held);
            Assert(before && !scared.IsFrightened() && scared.ActiveScareEffect == null && !held.IsParalyzed() && held.ActiveGhoulTouchEffect == null && !held.HasCondition(CombatConditionType.Helpless),
                "The records of Scare and Ghoul Touch go with the condition they stand for", $"before {before}, fear {scared.ActiveScareEffect != null}, paralysis {held.ActiveGhoulTouchEffect != null}");
            scared.ApplyScareEffect(ScareEffectData.CreateShaken(caster, 4));
            gm.ApplyCondition(scared, CombatConditionType.Frightened, 1, null);
            gm.RemoveCondition(scared, CombatConditionType.Frightened);
            bool stays = scared.ActiveScareEffect != null;
            gm.RemoveAllConditions(scared);
            Assert(stays && scared.ActiveScareEffect == null, "The end of another fear leaves Scare's record, a cure of its own takes it", $"({stays})");
        });

    // ── By the clock ────────────────────────────────────────────────────

    /// <summary>A new session in which only <paramref name="heroes"/> belong to the party; inside Harness_KeepSession.</summary>
    private static CampaignClock Campaign(GameManager gm, params CharacterController[] heroes)
    {
        gm.Harness_BeginCampaign(false);
        for (int i = 0; i < heroes.Length; i++)
            gm.Campaign.Join(heroes[i].Stats.CharacterName, i, heroes[i]);
        return gm.Campaign.Clock;
    }

    private static void TestNonlethalByTheHour(GameManager gm)
        => With("Fighter", 2, heroes =>
        {
            CharacterController fighter = heroes[0], stone = heroes[1];
            CampaignClock clock = Campaign(gm, fighter, stone);
            fighter.Stats.CurrentHP = 10;
            fighter.Stats.ApplyNonlethalDamage(12);
            stone.Stats.ApplyNonlethalDamage(12);
            stone.ApplyPetrification(null, "Gorgon", "Breath", "test");
            bool out0 = fighter.CurrentHPState == HPState.Unconscious;
            clock.Advance(Hour - 1, TimeReason.Break);
            int before = fighter.Stats.NonlethalDamage;
            List<string> log = LogOf(() => clock.Advance(1, TimeReason.Break));
            int after = fighter.Stats.NonlethalDamage;
            Assert(out0 && before == 12 && after == 7 && fighter.CurrentHPState != HPState.Unconscious && log.Exists(l => l.Contains("recovers from 5 nonlethal damage")), "A 5th-level fighter loses 5 nonlethal damage with each full hour (PHB p.146), and wakes when his hit points exceed it",
                $"{before} -> {after}, {fighter.CurrentHPState}, {string.Join(" / ", log)}");
            clock.Advance(3 * Hour, TimeReason.Break);
            Assert(fighter.Stats.NonlethalDamage == 0 && fighter.Stats.CurrentHP == 10, "Three hours later it is gone, and no other wound is healed", $"{fighter.Stats.NonlethalDamage}, {fighter.Stats.CurrentHP} hp");
            Assert(stone.Stats.NonlethalDamage == 12, "A petrified hero heals nothing, as by any other healing", stone.Stats.NonlethalDamage.ToString());
        });

    private static void TestRegenerationRing(GameManager gm)
        => With("Fighter", 4, heroes =>
        {
            CharacterController wearer = heroes[0], other = heroes[1], stone = heroes[2], untrained = heroes[3];
            CampaignClock clock = Campaign(gm, heroes);
            foreach (CharacterController hero in new[] { wearer, stone, untrained })
                hero.gameObject.AddComponent<RegenerationEffect>().IsActive = true;
            stone.ApplyPetrification(null, "Gorgon", "Breath", "test");
            untrained.Stats.Level++; // a level gained and not taken yet
            untrained.Stats.PendingLevelUps = 1;
            foreach (CharacterController hero in heroes)
            {
                hero.Stats.CurrentHP = hero.Stats.TotalMaxHP - 12;
                hero.Stats.ApplyNonlethalDamage(8);
            }
            clock.Advance(Hour, TimeReason.Break);
            int max = wearer.Stats.TotalMaxHP;
            Assert(wearer.Stats.CurrentHP == max - 7 && wearer.Stats.NonlethalDamage == 0 && other.Stats.CurrentHP == max - 12 && other.Stats.NonlethalDamage == 3,
                "A ring of regeneration heals 1 hit point a level each hour, and nonlethal damage twelve times as fast (DMG p.232)", $"{wearer.Stats.CurrentHP - max}, {wearer.Stats.NonlethalDamage} / {other.Stats.CurrentHP - max}, {other.Stats.NonlethalDamage}");
            Assert(stone.Stats.CurrentHP == max - 12 && stone.Stats.NonlethalDamage == 8, "A petrified wearer regains nothing", $"{stone.Stats.CurrentHP - max}, {stone.Stats.NonlethalDamage}");
            Assert(untrained.Stats.CurrentHP == max - 7, "A level gained and not taken yet heals no point", (untrained.Stats.CurrentHP - max).ToString());
            RingActivationManager.OnRest(new List<CharacterController> { wearer });
            Assert(wearer.Stats.CurrentHP == max - 7, "The rest gives it no hours of its own: only the clock does", (wearer.Stats.CurrentHP - max).ToString());
        });

    /// <summary>The rounds of a fight are ticked by the fight; the hour and the dawn it crossed are worked off right after it.</summary>
    private static void TestFightTime(GameManager gm)
        => With("Fighter", 1, heroes =>
        {
            CharacterController hero = heroes[0];
            CampaignClock clock = Campaign(gm, hero);
            clock.Advance(Hour - 5, TimeReason.Preparation);
            hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5, durationRounds: 50);
            hero.Stats.ApplyNonlethalDamage(12);
            for (int i = 0; i < 9; i++)
                clock.AddCombatRound();
            string fight = hero.StatusEffectManager.GetRemainingRounds(SpellNames.BLESS) + " " + hero.Stats.NonlethalDamage;
            var party = new List<CharacterController>(gm.PCs);
            gm.PCs.Clear();
            gm.PCs.Add(hero);
            try
            {
                gm.Harness_RunAftermath();
                string aftermath = hero.StatusEffectManager.GetRemainingRounds(SpellNames.BLESS) + " " + hero.Stats.NonlethalDamage;
                gm.Harness_RunAftermath();
                Assert(fight == "50 12" && aftermath == "50 7" && hero.Stats.NonlethalDamage == 7, "The aftermath works off the hour that fell inside the fight, once, and takes no rounds: the fight ticked those itself", fight + " -> " + aftermath);
            }
            finally
            {
                gm.PCs.Clear();
                gm.PCs.AddRange(party);
            }
        });

    /// <summary>
    /// Fights at 8:00, about 10:00 and about 12:00 when the party waits out its breaks, and earlier when it does not (W10). Mage Armor lasts
    /// an hour a level (PHB p.249), See Invisibility 10 minutes a level (PHB p.275).
    /// </summary>
    private static void TestADayByTheClock(GameManager gm)
        => With("Wizard", 2, heroes =>
        {
            CharacterController third = heroes[0], fifth = heroes[1];
            CampaignClock clock = Campaign(gm, third, fifth);
            clock.AdvanceTo(CampaignClock.FirstFightHour, TimeReason.Preparation);
            third.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.MAGE_ARMOR), "Hero", 3);
            fifth.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.MAGE_ARMOR), "Hero", 5);
            fifth.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.SEE_INVISIBLE), "Hero", 5);
            gm.ApplyCondition(third, CombatConditionType.Shaken, 40, null);
            string Up() => clock.HourOfDay + ":" + clock.MinuteOfHour.ToString("00") + (third.StatusEffectManager.HasEffect(SpellNames.MAGE_ARMOR) ? " third" : "")
                + (fifth.StatusEffectManager.HasEffect(SpellNames.MAGE_ARMOR) ? " fifth" : "") + (fifth.StatusEffectManager.HasEffect(SpellNames.SEE_INVISIBLE) ? " sight" : "")
                + (third.HasCondition(CombatConditionType.Shaken) ? " shaken" : "");
            var seen = new List<string>();
            foreach (int minutes in new[] { 3, 46, 71, 59, 1, 60, 60 })
            {
                clock.Advance(minutes * Minute, TimeReason.Break);
                seen.Add(Up());
            }
            string got = string.Join(", ", seen);
            Assert(got == "8:03 third fifth sight shaken, 8:49 third fifth sight, 10:00 third fifth, 10:59 third fifth, 11:00 fifth, 12:00 fifth, 13:00",
                "Mage Armor of a 3rd-level caster is up at the second fight and gone at the third, that of a 5th-level one is up for all three; ten minutes a level reach the next fight only when the party sets out early, and so does what the foes left", got);
        });

    private static void TestDawn(GameManager gm)
        => With("Fighter", 1, heroes =>
        {
            CampaignClock clock = Campaign(gm, heroes[0]);
            long before = gm.Campaign.LastDawn;
            clock.AdvanceTo(CampaignClock.DawnHour, TimeReason.Night);
            Assert(before == -1 && gm.Campaign.LastDawn == clock.Now, "The campaign knows the last dawn", gm.Campaign.LastDawn + " at " + clock.Now);
        });
}
}
#endif
