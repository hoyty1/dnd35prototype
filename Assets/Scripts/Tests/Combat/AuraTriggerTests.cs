using System.Collections.Generic;
using System.Linq;
using DND35.AI.Valuation;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Batch 16 step 18 (docs/designs/mm_specials_batch16.md R9, R11, DR9; CRE-079, CRE-161): the sight and fear auras'
/// own triggers (<see cref="AuraTriggerRules"/>).
/// - data (edit and Play mode): the mummy's despair (a sight trigger, Will DC 16, paralyzed with fear 1d4 rounds, immune
///   either way, MM p.190), the allip's babble (a turn-start aura on every creature, fascinated 2d4 rounds, immune after a
///   save, MM p.10), the shadow mastiff's bay (a standard action, a 300-ft. spread sparing evil outsiders, panicked 2d4
///   rounds, immune either way, MM p.222), the krenshar's scare (a standard action at one living creature of fewer than 6
///   HD within 130 ft., Will DC 13, frightened 3 rounds or shaken 1, MM p.163; PHB p.274) and the cloaker's moan with its
///   four effects (MM p.36); Clone copies the modes; the duration texts and expected rounds; the new effect ids and the
///   moan's condition; the sonic-attack catalog entry;
/// - Play only (a scene GameManager): the sight test; SightSaveAtTurnStart with forced dice (a failure paralyzes with
///   Helpless, every save marked "|sight|", immune either way, undead immune, the turn-start aura does not fire); the
///   scare (range, the HD cap, a non-living target, the partial shaken round, immunity after a save, other krenshars
///   spared); the bay (evil outsiders spared, allies saved, immune either way); the moan's unnerve (no save, -2 on attack
///   and damage), fear (panicked), stupor (paralyzed, no immunity after a save) and the cloakers spared; the executor's
///   gates, the legal set, the Monster Abilities labels and the AI's value; since the step's review (2026-12-08) silence
///   and deafness (PHB p.279; MM p.315), freedom of movement (PHB p.233), the spread round a wall and out of a sealed
///   sphere (PHB p.175), the charm link (PHB p.209), the per-effect immunity, no prone aloft, and no AI value in a foe
///   that is already worse off.
/// </summary>
public static class AuraTriggerTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== AURA TRIGGER TESTS (batch 16 step 18) ==========");
        NPCDatabase.Init();

        TestData();
        TestCloneAndModes();
        TestDurationsAndIds();
        TestCatalogEntry();

        if (Application.isPlaying && GameManager.Instance != null)
        {
            System.Func<int, string, int, int> savedFilter = ScenarioHooks.RollFilter;
            System.Action<string, CharacterController, string> savedSpecial = ScenarioHooks.Special;
            try
            {
                ItemDatabase.Init();
                TestSightTrigger();
                TestLichFearAura();
                TestScare();
                TestBay();
                TestMoan();
                TestExecutorAndLabels();
                TestAiValue();
                TestSilenceAndDeafness();
                TestFreedomOfMovement();
                TestSpreadAndBarriers();
                TestCharmLink();
            }
            finally
            {
                ScenarioHooks.RollFilter = savedFilter;
                ScenarioHooks.Special = savedSpecial;
                foreach (CharacterController c in _created)
                {
                    if (c == null)
                        continue;
                    AIService.ForgetAuraSaveImmunities(c);
                    GameManager gm = GameManager.Instance;
                    if (gm != null && gm.Grid != null)
                        gm.Grid.ClearCreatureOccupancy(c);
                    TokenView view = c.View;
                    Object.DestroyImmediate(c.gameObject);
                    if (view != null)
                        Object.DestroyImmediate(view.gameObject);
                }
                _created.Clear();
            }
        }
        else
        {
            Debug.Log("  [SKIP] The controller checks need Play mode with a scene GameManager (TST-009).");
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

    private static AuraAbilityDefinition AuraOf(string npcId)
    {
        NPCDefinition d = NPCDatabase.Get(npcId);
        return d != null ? d.AuraAbility : null;
    }

    private static string Describe(AuraAbilityDefinition a)
        => a == null ? "none"
            : a.FullName + "|" + a.Trigger + "|" + a.Area + "|" + (a.NoSave ? "no save" : (a.IsWillSave ? "Will" : "Fort") + " " + a.SaveDC) + "|" + a.RangeFeet
              + "|" + a.Effect + "|" + AuraEffectRules.DescribeDuration(a) + "|fear=" + a.IsFear + "|all=" + a.AffectsAllCreatures
              + "|immuneAny=" + a.ImmuneAfterAnySave + "|immuneSave=" + a.GrantsImmunityOnSave;

    // ── Data ─────────────────────────────────────────────────────────────────────────────────────────

    private static void TestData()
    {
        AuraAbilityDefinition d = AuraOf("mummy");
        Assert(d != null && d.Name == "Despair" && d.Trigger == AuraTrigger.Sight && !d.IsGaze && d.IsWillSave && d.SaveDC == 16 && d.RangeFeet == 0
               && d.Effect == AuraEffectType.Paralyzed && d.DurationDice == 4 && d.DurationDiceCount == 1 && d.ImmuneAfterAnySave
               && d.AffectsAllCreatures && d.IsFear && d.IsMindAffecting,
            "The mummy's despair: at sight, Will DC 16 or paralyzed with fear 1d4 rounds, immune either way (MM p.190)", Describe(d));

        // Batch 16 step 19: the lich's fear aura, no frightful presence.
        AuraAbilityDefinition l = AuraOf("lich");
        Assert(l != null && l.Name == "Fear Aura" && l.Trigger == AuraTrigger.Sight && !l.IsGaze && l.IsWillSave && l.SaveDC == 19 && l.RangeFeet == 60 && l.HdCap == 5
               && l.Effect == AuraEffectType.Panicked && l.EffectCasterLevel == 11 && l.GrantsImmunityOnSave && !l.ImmuneAfterAnySave && l.AffectsAllCreatures
               && l.LivingOnly && l.IsFear && l.IsMindAffecting && NPCDatabase.Get("lich").FrightfulPresence == null,
            "The lich's fear aura: fewer than 5 HD within 60 ft. at sight, Will or panicked as fear at caster level 11, immune after a save; no frightful presence (MM p.167)", Describe(l));
        Assert(AuraEffectRules.RollDurationRounds(l, "test") == 11, "Fear at caster level 11 panics for 11 rounds (PHB p.229)");

        AuraAbilityDefinition b = AuraOf("allip");
        Assert(b != null && b.Name == "Babble" && b.Trigger == AuraTrigger.BearerTurnStart && b.RangeFeet == 60 && b.SaveDC == 16 && b.IsWillSave
               && b.Effect == AuraEffectType.Fascinated && AuraEffectRules.DescribeDuration(b) == "2d4" && b.GrantsImmunityOnSave && !b.ImmuneAfterAnySave
               && b.AffectsAllCreatures && b.IsMindAffecting && b.IsSonic && b.IsEnchantment,
            "The allip's babble: every creature within 60 ft., Will DC 16 or fascinated 2d4 rounds, immune after a save (MM p.10)", Describe(b));

        AuraAbilityDefinition bay = AuraOf("shadow_mastiff");
        Assert(bay != null && bay.Name == "Bay" && bay.Trigger == AuraTrigger.StandardAction && bay.Area == AuraArea.Spread && bay.RangeFeet == 300
               && bay.SaveDC == 13 && bay.Effect == AuraEffectType.Panicked && AuraEffectRules.DescribeDuration(bay) == "2d4" && bay.ImmuneAfterAnySave
               && bay.ExemptEvilOutsiders && bay.AffectsAllCreatures && bay.IsFear && bay.IsSonic && bay.IsMindAffecting,
            "The shadow mastiff's bay: a 300-ft. spread, all but evil outsiders, Will DC 13 or panicked 2d4 rounds, immune either way (MM p.222)", Describe(bay));

        AuraAbilityDefinition s = AuraOf("krenshar");
        Assert(s != null && s.Name == "Scare" && s.Trigger == AuraTrigger.StandardAction && s.Area == AuraArea.Single && s.RangeFeet == 130
               && s.SaveDC == 13 && s.IsWillSave && s.Effect == AuraEffectType.Frightened && s.DurationRounds == 3 && s.DurationDice == 0
               && s.HasPartialEffect && s.PartialEffect == AuraEffectType.Shaken && s.PartialRounds == 1 && s.LivingOnly && s.HdCap == 6
               && s.GrantsImmunityOnSave && s.OwnKindImmune && s.IsFear && s.IsSonic && s.IsMindAffecting,
            "The krenshar's scare: as the scare spell at caster level 3, one living creature of fewer than 6 HD within 130 ft., Will DC 13 or frightened 3 rounds, shaken 1 round on a save (MM p.163; PHB p.274; CRE-161's DC)", Describe(s));
        NPCDefinition kren = NPCDatabase.Get("krenshar");
        Assert(kren != null && kren.SpecialAbilities.Any(t => t.Contains("Will DC 13")) && !kren.SpecialAbilities.Any(t => t.Contains("DC 12")),
            "The krenshar's text names the scare's DC 13 (it said 12, CRE-161)");

        AuraAbilityDefinition moan = AuraOf("cloaker");
        List<AuraAbilityDefinition> modes = AuraTriggerRules.ModesOf(moan);
        Assert(moan != null && moan.Trigger == AuraTrigger.StandardAction && modes.Count == 4
               && string.Join(",", modes.Select(m => m.ModeLabel)) == "unnerve,fear,nausea,stupor",
            "The cloaker's moan is a standard action with four effects (MM p.36)", string.Join(" / ", modes.Select(Describe)));
        if (modes.Count == 4)
        {
            AuraAbilityDefinition un = modes[0], fe = modes[1], na = modes[2], st = modes[3];
            Assert(un.Area == AuraArea.Spread && un.RangeFeet == 60 && un.NoSave && un.Effect == AuraEffectType.AttackDamagePenalty && un.DurationRounds == 1,
                "Unnerve: a 60-ft. spread, no save, -2 on attack and damage rolls until the cloaker's next turn", Describe(un));
            Assert(fe.Area == AuraArea.Spread && fe.RangeFeet == 30 && fe.IsWillSave && fe.SaveDC == 15 && fe.Effect == AuraEffectType.Panicked
                   && fe.DurationRounds == 2 && fe.IsFear && fe.GrantsImmunityOnSave,
                "Fear: a 30-ft. spread, Will DC 15 or panicked 2 rounds", Describe(fe));
            Assert(na.Area == AuraArea.Cone && na.RangeFeet == 30 && !na.IsWillSave && na.SaveDC == 15 && na.Effect == AuraEffectType.Nauseated
                   && AuraEffectRules.DescribeDuration(na) == "1d4+1" && na.KnocksProne && na.GrantsImmunityOnSave,
                "Nausea: a 30-ft. cone, Fortitude DC 15 or prone and nauseated 1d4+1 rounds", Describe(na));
            Assert(st.Area == AuraArea.Single && st.RangeFeet == 30 && !st.IsWillSave && st.Effect == AuraEffectType.Paralyzed && st.DurationRounds == 5
                   && !st.GrantsImmunityOnSave && !st.ImmuneAfterAnySave,
                "Stupor: one creature within 30 ft., Fortitude DC 15 or held 5 rounds; a save gives no immunity", Describe(st));
            Assert(modes.All(m => m.AffectsAllCreatures && m.OwnKindImmune && m.IsSonic && m.IsMindAffecting && m.Name == "Moan"),
                "Every moan effect is sonic and mind-affecting, reaches allies, and spares cloakers (MM p.36)");
        }
    }

    private static void TestCloneAndModes()
    {
        AuraAbilityDefinition moan = AuraOf("cloaker");
        AuraAbilityDefinition copy = moan.Clone();
        Assert(copy.Modes != null && copy.Modes.Count == 4 && copy.Modes != moan.Modes && !copy.Modes.Where((m, i) => ReferenceEquals(m, moan.Modes[i])).Any(),
            "Clone copies the moan's modes, never sharing the template's (CRE-023)");
        Assert(copy.Modes[1].FullName == "Moan (fear)" && AuraOf("krenshar").FullName == "Scare",
            "FullName: a mode's name with its label; an ability with one effect keeps its name");
        Assert(AuraTriggerRules.ModesOf(AuraOf("krenshar")).Count == 1 && AuraTriggerRules.ModesOf(null).Count == 0,
            "ModesOf: an ability with one effect is its own only mode; none without one");
        var t = new AuraAbilityDefinition();
        Assert(t.Trigger == AuraTrigger.BearerTurnStart && t.Area == AuraArea.Spread && !t.IsFear && !t.NoSave && t.DurationDiceCount == 1 && t.DurationBonus == 0
               && !t.HasPartialEffect && !t.KnocksProne && !t.LivingOnly && !t.ExemptEvilOutsiders && t.Modes == null,
            "A new aura fires at its bearer's turn start, with none of the step 18 options");
    }

    private static void TestDurationsAndIds()
    {
        Assert(AuraEffectRules.DescribeDuration(new AuraAbilityDefinition { DurationRounds = 3 }) == "3"
               && AuraEffectRules.DescribeDuration(new AuraAbilityDefinition { DurationDice = 4 }) == "1d4"
               && AuraEffectRules.DescribeDuration(new AuraAbilityDefinition { DurationDice = 4, DurationDiceCount = 2 }) == "2d4"
               && AuraEffectRules.DescribeDuration(new AuraAbilityDefinition { DurationDice = 4, DurationBonus = 1 }) == "1d4+1",
            "DescribeDuration: fixed rounds, 1d4, 2d4, 1d4+1");
        System.Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        try
        {
            ScenarioHooks.RollFilter = (sides, ctx, natural) => sides;
            int max2d4 = AuraEffectRules.RollDurationRounds(new AuraAbilityDefinition { DurationDice = 4, DurationDiceCount = 2 }, "test");
            int max1d4p1 = AuraEffectRules.RollDurationRounds(new AuraAbilityDefinition { DurationDice = 4, DurationBonus = 1 }, "test");
            ScenarioHooks.RollFilter = (sides, ctx, natural) => 1;
            int min2d4 = AuraEffectRules.RollDurationRounds(new AuraAbilityDefinition { DurationDice = 4, DurationDiceCount = 2 }, "test");
            Assert(max2d4 == 8 && max1d4p1 == 5 && min2d4 == 2, "RollDurationRounds: 2d4 from 2 to 8, 1d4+1 up to 5", max2d4 + " / " + max1d4p1 + " / " + min2d4);
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
        }
        Assert(Mathf.Approximately(SonicAttackValue.ExpectedRounds(new AuraAbilityDefinition { DurationDice = 4, DurationDiceCount = 2 }), 5f)
               && Mathf.Approximately(SonicAttackValue.ExpectedRounds(new AuraAbilityDefinition { DurationDice = 4, DurationBonus = 1 }), 3.5f)
               && Mathf.Approximately(SonicAttackValue.ExpectedRounds(new AuraAbilityDefinition { DurationRounds = 3 }), 3f),
            "ExpectedRounds: 2d4 is 5, 1d4+1 is 3.5, fixed 3 is 3");
        Assert(AuraEffectRules.ConditionFor(AuraEffectType.Panicked) == CombatConditionType.Panicked
               && AuraEffectRules.ConditionFor(AuraEffectType.Nauseated) == CombatConditionType.Nauseated
               && AuraEffectRules.ConditionFor(AuraEffectType.Shaken) == CombatConditionType.Shaken
               && AuraEffectRules.ConditionFor(AuraEffectType.AttackDamagePenalty) == CombatConditionType.UnnervedByMoan,
            "The new effect ids map to panicked, nauseated, shaken and the moan's unnerve");
        ConditionDefinition um = ConditionRules.GetDefinition(CombatConditionType.UnnervedByMoan);
        Assert(um != null && um.AttackModifier == -2 && um.WeaponDamageModifier == -2,
            "The moan's unnerve: -2 on attack and damage rolls (MM p.36)", um != null ? um.AttackModifier + "/" + um.WeaponDamageModifier : "no definition");
        Assert(Mathf.Approximately(GazeValue.EffectWeight(new AuraAbilityDefinition { Effect = AuraEffectType.AttackDamagePenalty }), 0.2f)
               && Mathf.Approximately(GazeValue.EffectWeight(new AuraAbilityDefinition { Effect = AuraEffectType.Shaken }), 0.2f)
               && Mathf.Approximately(GazeValue.EffectWeight(new AuraAbilityDefinition { Effect = AuraEffectType.Panicked }), 0.5f),
            "The AI's effect weights: a penalty 0.2, panic 0.5");
    }

    private static void TestCatalogEntry()
    {
        ActionDefinition d = ActionCatalog.Get(ActionIds.SonicAttack);
        Assert(d != null && d.Category == ActionCategory.MonsterAbility && d.Cost == ActionCostType.Standard && d.Provokes == ProvokeRule.No
               && d.Executor is SonicAttackActionExecutor,
            "The sonic-attack entry: a monster ability, a standard action, no AoO, run by SonicAttackActionExecutor (MM p.315; PHB p.141)");
    }

    // ── Play: helpers ────────────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, string creatureType = "Humanoid", string kind = null, int level = 3)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, level, "Fighter", 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 18);
        controller.Init(stats, pos, null, null);
        inventory.Init(stats);
        controller.SetTeam(team);
        controller.GridPosition = pos;
        stats.CreatureType = creatureType;
        stats.BaseCreatureId = kind;
        stats.AdjustMaxHP(200);
        stats.CurrentHP += 200;
        controller.StartNewTurn();
        _created.Add(controller);
        return controller;
    }

    private static CharacterController Bearer(string name, Vector2Int pos, string npcId, CharacterTeam team = CharacterTeam.Enemy, string creatureType = "Magical Beast")
    {
        CharacterController b = Create(name, pos, team, creatureType, npcId);
        b.ConfigureAuraAbility(AuraOf(npcId));
        return b;
    }

    private static List<string> CaptureMarks()
    {
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        return marks;
    }

    private static void ForceD20(int value, string context)
        => ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(context) ? value : natural;

    // ── Play: the sight trigger (the mummy's despair) ───────────────────────────────────────────────

    private static void TestSightTrigger()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController mummy = Bearer("AT_Mummy", new Vector2Int(-70, -70), "mummy", CharacterTeam.Enemy, "Undead");
        CharacterController viewer = Create("AT_Viewer", new Vector2Int(-60, -70), CharacterTeam.Player);
        CharacterController saver = Create("AT_Saver", new Vector2Int(-70, -60), CharacterTeam.Player);
        CharacterController blind = Create("AT_Blind", new Vector2Int(-66, -70), CharacterTeam.Player);
        gm.ApplyCondition(blind, CombatConditionType.Blinded, 10);
        CharacterController undead = Create("AT_Zombie", new Vector2Int(-66, -66), CharacterTeam.Player, "Undead");
        CharacterController ally = Create("AT_MummyAlly", new Vector2Int(-72, -70), CharacterTeam.Enemy);
        var all = new List<CharacterController> { mummy, viewer, saver, blind, undead, ally };

        Assert(AuraTriggerRules.SightAuraOf(mummy) != null && AuraTriggerRules.ActionAuraOf(mummy) == null, "The despair is a sight aura, not an action");
        GazeRules.Look far = GazeRules.SightTest(viewer, mummy, 0);
        Assert(far.Looking, "50 ft. away a viewer sees the mummy: the despair has no range but sight", far.Reason);
        Assert(!GazeRules.SightTest(blind, mummy, 0).Looking, "A blinded creature does not see the mummy", GazeRules.SightTest(blind, mummy, 0).Reason);
        Assert(!gm.ProcessTurnStartAura(mummy), "The mummy's turn start fires no aura (its despair is a sight trigger)");

        ForceD20(1, AuraTriggerRules.SightSaveDiceContext);
        bool affected = AuraTriggerRules.SightSaveAtTurnStart(viewer, all, gm);
        Assert(affected && viewer.HasCondition(CombatConditionType.Paralyzed) && viewer.HasCondition(CombatConditionType.Helpless)
               && marks.Count(m => m.StartsWith(SpecialTrace.AuraSave + ":AT_Viewer:") && m.Contains("|Despair|sight|") && m.EndsWith("|failed")) == 1,
            "A natural 1: the viewer is paralyzed with fear (and helpless), its save marked", string.Join(" / ", marks));
        marks.Clear();
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(viewer, all, gm) && marks.Count == 0,
            "It is immune for 24 hours after its save: no second save", string.Join(" / ", marks));

        ForceD20(20, AuraTriggerRules.SightSaveDiceContext);
        affected = AuraTriggerRules.SightSaveAtTurnStart(saver, all, gm);
        Assert(!affected && !saver.HasCondition(CombatConditionType.Paralyzed) && marks.Count == 1 && marks[0].EndsWith("|saved"),
            "A natural 20: the viewer saves, one mark", string.Join(" / ", marks));
        marks.Clear();
        ForceD20(1, AuraTriggerRules.SightSaveDiceContext);
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(saver, all, gm) && marks.Count == 0 && !saver.HasCondition(CombatConditionType.Paralyzed),
            "Whether or not the save succeeds, the viewer is immune to this mummy's despair for 24 hours (MM p.190)");

        Assert(!AuraTriggerRules.SightSaveAtTurnStart(blind, all, gm) && !AuraTriggerRules.SightSaveAtTurnStart(undead, all, gm) && marks.Count == 0,
            "A blinded creature and an undead (mind-affecting immunity) make no save");
        Assert(AuraTriggerRules.SightSaveAtTurnStart(ally, all, gm) && ally.HasCondition(CombatConditionType.Paralyzed),
            "The mummy's ally that sees it saves too, and a failure paralyzes it (every viewer; delegated RAW reading 2026-12-03)", string.Join(" / ", marks));
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(mummy, all, gm), "The mummy makes no save against its own despair");
    }

    /// <summary>Batch 16 step 19: the lich's fear aura (MM p.167).</summary>
    private static void TestLichFearAura()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController lich = Bearer("AT_Lich", new Vector2Int(-320, -320), "lich", CharacterTeam.Enemy, "Undead");
        CharacterController weak = Create("AT_Weak", new Vector2Int(-316, -320), CharacterTeam.Player, level: 4);
        CharacterController saver = Create("AT_LichSaver", new Vector2Int(-316, -318), CharacterTeam.Player, level: 4);
        CharacterController strong = Create("AT_Strong", new Vector2Int(-316, -322), CharacterTeam.Player, level: 5);
        CharacterController far = Create("AT_FarWeak", new Vector2Int(-307, -320), CharacterTeam.Player, level: 4);
        CharacterController zombie = Create("AT_LichZombie", new Vector2Int(-322, -320), CharacterTeam.Enemy, "Undead");
        CharacterController ally = Create("AT_LichAlly", new Vector2Int(-322, -318), CharacterTeam.Enemy);
        var all = new List<CharacterController> { lich, weak, saver, strong, far, zombie, ally };

        ForceD20(1, AuraTriggerRules.SightSaveDiceContext);
        Assert(AuraTriggerRules.SightSaveAtTurnStart(weak, all, gm) && weak.HasCondition(CombatConditionType.Panicked) && marks.Count == 1 && marks[0].EndsWith("|failed"),
            "A 4 HD viewer that fails is panicked", string.Join(" / ", marks));
        marks.Clear();
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(weak, all, gm) && marks.Count == 0, "Still panicked by this lich, it makes no new save", string.Join(" / ", marks));
        gm.RemoveCondition(weak, CombatConditionType.Panicked);
        Assert(AuraTriggerRules.SightSaveAtTurnStart(weak, all, gm) && marks.Count == 1, "Once the panic is gone it saves again: only a success gives immunity (MM p.167)", string.Join(" / ", marks));
        marks.Clear();
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(strong, all, gm) && !AuraTriggerRules.SightSaveAtTurnStart(far, all, gm)
               && !AuraTriggerRules.SightSaveAtTurnStart(zombie, all, gm) && marks.Count == 0,
            "A 5 HD viewer, one 65 ft. away and an undead make no save", string.Join(" / ", marks));
        Assert(AuraTriggerRules.SightSaveAtTurnStart(ally, all, gm) && ally.HasCondition(CombatConditionType.Panicked),
            "The lich's living ally of 3 HD saves too (no creature is spared; delegated RAW reading 2026-12-08)");
        marks.Clear();
        ForceD20(20, AuraTriggerRules.SightSaveDiceContext);
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(saver, all, gm) && marks.Count == 1 && !saver.HasCondition(CombatConditionType.Shaken),
            "A save negates: no shaken round (delegated RAW reading 2026-12-08)", string.Join(" / ", marks));
        marks.Clear();
        ForceD20(1, AuraTriggerRules.SightSaveDiceContext);
        Assert(!AuraTriggerRules.SightSaveAtTurnStart(saver, all, gm) && marks.Count == 0, "After a successful save it is immune to this lich for 24 hours", string.Join(" / ", marks));
    }

    // ── Play: the krenshar's scare ───────────────────────────────────────────────────────────────────

    private static void TestScare()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController kren = Bearer("AT_Krenshar", new Vector2Int(-90, -90), "krenshar");
        CharacterController kren2 = Bearer("AT_Krenshar2", new Vector2Int(-90, -88), "krenshar");
        CharacterController near = Create("AT_ScareNear", new Vector2Int(-86, -90), CharacterTeam.Player);
        CharacterController far = Create("AT_ScareFar", new Vector2Int(-63, -90), CharacterTeam.Player);
        CharacterController veteran = Create("AT_Veteran", new Vector2Int(-86, -88), CharacterTeam.Player, "Humanoid", null, 6);
        CharacterController skeleton = Create("AT_Skeleton", new Vector2Int(-86, -92), CharacterTeam.Player, "Undead");
        var all = new List<CharacterController> { kren, kren2, near, far, veteran, skeleton };
        AuraAbilityDefinition scare = AuraTriggerRules.ModeOf(kren, null);

        Assert(scare != null && AuraTriggerRules.NeedsTarget(scare) && AuraTriggerRules.AimRefusal(kren, scare, near, gm) == null,
            "The scare is aimed at one creature within 130 ft.", AuraTriggerRules.AimRefusal(kren, scare, near, gm));
        string farWhy = AuraTriggerRules.AimRefusal(kren, scare, far, gm);
        Assert((farWhy ?? "").Contains(" is beyond the "), "135 ft. away is beyond the scare's medium range (PHB p.274, caster level 3)", farWhy);
        Assert((AuraEffectRules.Immunity(veteran, kren, scare) ?? "").Contains("fewer than 6 HD"),
            "A creature of 6 HD is immune to the scare (PHB p.274)", AuraEffectRules.Immunity(veteran, kren, scare));
        Assert(AuraEffectRules.Immunity(skeleton, kren, scare) != null, "An undead is immune (not living; mind-affecting)", AuraEffectRules.Immunity(skeleton, kren, scare));
        Assert(AuraEffectRules.ScopeRefusal(kren, kren2, scare) != null, "The shriek does not affect other krenshars (MM p.163)", AuraEffectRules.ScopeRefusal(kren, kren2, scare));

        ForceD20(20, AuraTriggerRules.ActionSaveDiceContext);
        bool affected = AuraTriggerRules.Use(kren, scare, near, all, gm);
        Assert(affected && near.HasCondition(CombatConditionType.Shaken) && !near.HasCondition(CombatConditionType.Frightened)
               && marks.Count(m => m.StartsWith(SpecialTrace.AuraSave + ":AT_ScareNear:") && m.Contains("|Scare|action|") && m.EndsWith("|saved")) == 1,
            "A save: shaken for 1 round, not frightened (Will partial, PHB p.274)", string.Join(" / ", marks));
        marks.Clear();
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        bool again = AuraTriggerRules.Use(kren, scare, near, all, gm);
        Assert(!again && !near.HasCondition(CombatConditionType.Frightened) && marks.Count == 0,
            "After a save the creature is immune to this krenshar's scare for 24 hours (MM p.163)", string.Join(" / ", marks));
        Assert(AuraTriggerRules.Use(kren2, scare, near, all, gm) && near.HasCondition(CombatConditionType.Frightened),
            "Another krenshar's scare still reaches it: a failure frightens it");
    }

    // ── Play: the shadow mastiff's bay ───────────────────────────────────────────────────────────────

    private static void TestBay()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController mastiff = Bearer("AT_Mastiff", new Vector2Int(-110, -110), "shadow_mastiff", CharacterTeam.Enemy, "Outsider");
        mastiff.Stats.CharacterAlignment = Alignment.NeutralEvil;
        CharacterController devil = Create("AT_Devil", new Vector2Int(-108, -110), CharacterTeam.Enemy, "Outsider");
        devil.Stats.CharacterAlignment = Alignment.LawfulEvil;
        CharacterController goblin = Create("AT_BayAlly", new Vector2Int(-110, -108), CharacterTeam.Enemy);
        CharacterController hero = Create("AT_BayHero", new Vector2Int(-100, -110), CharacterTeam.Player);
        CharacterController distant = Create("AT_BayFar", new Vector2Int(-49, -110), CharacterTeam.Player);
        var all = new List<CharacterController> { mastiff, devil, goblin, hero, distant };
        AuraAbilityDefinition bay = AuraTriggerRules.ModeOf(mastiff, null);

        Assert(bay != null && !AuraTriggerRules.NeedsTarget(bay) && AuraTriggerRules.AimRefusal(mastiff, bay, null, gm) == null,
            "The bay is a spread from the mastiff: no target");
        List<CharacterController> subjects = AuraTriggerRules.Subjects(mastiff, bay, null, all, gm);
        Assert(subjects.Contains(hero) && subjects.Contains(goblin) && !subjects.Contains(devil) && !subjects.Contains(distant) && !subjects.Contains(mastiff),
            "Every creature within 300 ft. but evil outsiders, allies included; 305 ft. is out (MM p.222)", string.Join(",", subjects.Select(c => c.Stats.CharacterName)));

        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 20 && (ctx ?? "").Contains(AuraTriggerRules.ActionSaveDiceContext) ? 20 : natural;
        AuraTriggerRules.Use(mastiff, bay, null, all, gm);
        Assert(!hero.HasCondition(CombatConditionType.Panicked) && marks.Count(m => m.Contains(":AT_BayHero:") && m.EndsWith("|saved")) == 1,
            "The hero saves on a natural 20", string.Join(" / ", marks));
        marks.Clear();
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(mastiff, bay, null, all, gm);
        Assert(!hero.HasCondition(CombatConditionType.Panicked) && !marks.Any(m => m.Contains(":AT_BayHero:")),
            "Whether or not it saved, the hero is immune to this mastiff's bay for 24 hours (MM p.222)", string.Join(" / ", marks));
        CharacterController late = Create("AT_BayLate", new Vector2Int(-104, -110), CharacterTeam.Player);
        all.Add(late);
        AuraTriggerRules.Use(mastiff, bay, null, all, gm);
        Assert(late.HasCondition(CombatConditionType.Panicked) && marks.Count(m => m.Contains(":AT_BayLate:") && m.EndsWith("|failed")) == 1,
            "A natural 1: panicked (the bay is a fear effect)", string.Join(" / ", marks));
    }

    // ── Play: the cloaker's moan ─────────────────────────────────────────────────────────────────────

    private static void TestMoan()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController cloaker = Bearer("AT_Cloaker", new Vector2Int(-130, -130), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController cloaker2 = Bearer("AT_Cloaker2", new Vector2Int(-127, -130), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController a = Create("AT_MoanA", new Vector2Int(-125, -130), CharacterTeam.Player);
        CharacterController b = Create("AT_MoanB", new Vector2Int(-130, -120), CharacterTeam.Player);
        CharacterController ally = Create("AT_MoanAlly", new Vector2Int(-130, -133), CharacterTeam.Enemy);
        var all = new List<CharacterController> { cloaker, cloaker2, a, b, ally };

        AuraAbilityDefinition unnerve = AuraTriggerRules.ModeOf(cloaker, "unnerve");
        int before = a.Stats.ConditionAttackPenalty;
        int dmgBefore = a.Stats.ConditionWeaponDamageModifier;
        Assert(AuraTriggerRules.Use(cloaker, unnerve, null, all, gm) && a.HasCondition(CombatConditionType.UnnervedByMoan) && b.HasCondition(CombatConditionType.UnnervedByMoan)
               && ally.HasCondition(CombatConditionType.UnnervedByMoan) && !cloaker2.HasCondition(CombatConditionType.UnnervedByMoan),
            "Unnerve: everyone within 60 ft. but the cloakers is unnerved, allies too, no save (MM p.36)");
        Assert(a.Stats.ConditionAttackPenalty == before - 2 && a.Stats.ConditionWeaponDamageModifier == dmgBefore - 2,
            "The moan's -2 on attack and damage rolls", before + " -> " + a.Stats.ConditionAttackPenalty + ", " + dmgBefore + " -> " + a.Stats.ConditionWeaponDamageModifier);
        Assert(marks.Count(m => m.Contains("|Moan (unnerve)|action|no save|")) == 3, "Each unnerved creature is marked, with no save", string.Join(" / ", marks));

        marks.Clear();
        AuraAbilityDefinition fear = AuraTriggerRules.ModeOf(cloaker, "fear");
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(cloaker, fear, null, all, gm);
        Assert(a.HasCondition(CombatConditionType.Panicked) && !b.HasCondition(CombatConditionType.Panicked),
            "Fear: within the 30-ft. spread a natural 1 panics; 50 ft. away is outside it", string.Join(" / ", marks));

        marks.Clear();
        AuraAbilityDefinition stupor = AuraTriggerRules.ModeOf(cloaker, "stupor");
        Assert(AuraTriggerRules.AimRefusal(cloaker, stupor, a, gm) == null && (AuraTriggerRules.AimRefusal(cloaker, stupor, b, gm) ?? "").Contains(" is beyond the "),
            "Stupor: one creature within 30 ft.", AuraTriggerRules.AimRefusal(cloaker, stupor, b, gm));
        CharacterController c = Create("AT_MoanC", new Vector2Int(-128, -128), CharacterTeam.Player);
        all.Add(c);
        ForceD20(20, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(cloaker, stupor, c, all, gm);
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(cloaker, stupor, c, all, gm);
        Assert(marks.Count(m => m.Contains(":AT_MoanC:") && m.Contains("|Moan (stupor)|")) == 2 && c.HasCondition(CombatConditionType.Paralyzed),
            "Stupor: after a save the creature saves again the next time, and a failure holds it (MM p.36)", string.Join(" / ", marks));
        Assert(AIService.HasAuraSaveImmunity(a, cloaker, "Moan (fear)") == false && !AIService.HasAuraSaveImmunity(c, cloaker, "Moan (stupor)"),
            "A failed save gives no immunity; the stupor never does");

        // The 24-hour immunity is per effect and per cloaker (MM p.36).
        marks.Clear();
        // On the grid: a cone's aim lists grid squares only.
        AuraAbilityDefinition nausea = AuraTriggerRules.ModeOf(cloaker, "nausea");
        CharacterController gridCloaker = Bearer("AT_CloakerG", new Vector2Int(4, 4), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController gridCloaker2 = Bearer("AT_CloakerG2", new Vector2Int(4, 6), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController d = Create("AT_MoanD", new Vector2Int(7, 4), CharacterTeam.Player);
        var onGrid = new List<CharacterController> { gridCloaker, gridCloaker2, d };
        ForceD20(20, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(gridCloaker, fear, null, onGrid, gm);
        Assert(AIService.HasAuraSaveImmunity(d, gridCloaker, "Moan (fear)") && !AuraTriggerRules.Subjects(gridCloaker, fear, null, onGrid, gm).Contains(d),
            "A save against the fear moan makes the creature immune to that cloaker's fear moan (MM p.36)");
        Assert(!AIService.HasAuraSaveImmunity(d, gridCloaker, "Moan (nausea)") && AuraTriggerRules.Subjects(gridCloaker, nausea, d, onGrid, gm).Contains(d)
               && AuraTriggerRules.Subjects(gridCloaker2, fear, null, onGrid, gm).Contains(d),
            "It is still a subject of that cloaker's nausea and of another cloaker's fear");

        // The cone goes along the aim that was chosen, wherever its target has gone since, and only from where it was chosen (batch 17 step 21).
        AreaAim chosen = AuraTriggerRules.ConeAim(gridCloaker, nausea, d, gm);
        global::Tests.Utilities.TestHelpers.SetGridPosition(d, 4, 0);
        Assert(chosen != null && !AoESystem.IsCreatureInArea(chosen, d) && SonicAttackActionExecutor.TargetRefusal(gridCloaker, nausea, d, chosen).Ok
               && AuraTriggerRules.CreaturesInArea(gridCloaker, nausea, d, onGrid, gm, cone: chosen).Count == 0,
            "A moan's cone that was aimed may be let go though its target has left it, and then takes nobody");
        global::Tests.Utilities.TestHelpers.SetGridPosition(d, 7, 4);
        Assert(AuraTriggerRules.CreaturesInArea(gridCloaker, nausea, d, onGrid, gm, cone: chosen).Contains(d)
               && !SonicAttackActionExecutor.TargetRefusal(gridCloaker2, nausea, d, chosen).Ok && AuraTriggerRules.ConeAim(gridCloaker, fear, d, gm) == null,
            "It takes whoever is in it; it starts at its user's space, and a spread has no aim");

        // The nausea moan's prone needs ground (delegated RAW reading 2026-12-03).
        CharacterController flier = Create("AT_MoanFlier", new Vector2Int(7, 5), CharacterTeam.Player);
        flier.Stats.FlySpeedFeet = 60;
        flier.Stats.FlyManeuverability = FlyManeuverability.Perfect;
        flier.SetElevation(10, "test");
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(gridCloaker, nausea, flier, new List<CharacterController> { gridCloaker, flier, d }, gm);
        Assert(flier.ElevationFeet > 0 && flier.HasCondition(CombatConditionType.Nauseated) && !flier.HasCondition(CombatConditionType.Prone),
            "Nausea on a creature aloft: nauseated, not prone", flier.ElevationFeet + " ft.; " + string.Join(" / ", marks));
        AuraTriggerRules.Use(gridCloaker, nausea, d, new List<CharacterController> { gridCloaker, d }, gm);
        Assert(d.HasCondition(CombatConditionType.Nauseated) && d.HasCondition(CombatConditionType.Prone), "On the ground: nauseated and prone", string.Join(" / ", marks));
    }

    // ── Play: the executor, the legal set and the labels ────────────────────────────────────────────

    private static void TestExecutorAndLabels()
    {
        GameManager gm = GameManager.Instance;
        CharacterController cloaker = Bearer("AT_CloakerX", new Vector2Int(-150, -150), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController foe = Create("AT_FoeX", new Vector2Int(-147, -150), CharacterTeam.Player);
        var exec = new SonicAttackActionExecutor();
        Assert(exec.CanStart(cloaker).Ok, "A cloaker with its standard action may moan", exec.CanStart(cloaker).Reason);
        Assert(!exec.CanStart(foe).Ok, "A creature without a sonic attack may not");
        ActionContext unknown = ActionContext.For(ActionIds.SonicAttack, cloaker, ActorSource.AI);
        unknown.Variant = "howl";
        Assert(!exec.CanExecute(unknown).Ok, "An effect the creature lacks is refused", exec.CanExecute(unknown).Reason);
        ActionContext stupor = ActionContext.For(ActionIds.SonicAttack, cloaker, ActorSource.AI);
        stupor.Variant = "stupor";
        Assert(!exec.CanExecute(stupor).Ok, "The stupor needs a target", exec.CanExecute(stupor).Reason);
        stupor.Target = foe;
        ActionContext fear = ActionContext.For(ActionIds.SonicAttack, cloaker, ActorSource.AI);
        fear.Variant = "fear";
        Assert(exec.CanExecute(stupor).Ok && exec.CanExecute(fear).Ok, "The stupor at a creature 15 ft. away and the fear spread are allowed",
            exec.CanExecute(stupor).Reason + " / " + exec.CanExecute(fear).Reason);
        Assert(ActorActionSet.Build(gm, cloaker, ActorSource.AI).Allows(ActionIds.SonicAttack),
            "The sonic attack joins the cloaker's legal set (AI-080)");
        gm.ApplyCondition(cloaker, CombatConditionType.Nauseated, 2);
        Assert(!exec.CanStart(cloaker).Ok, "A nauseated cloaker cannot moan (only a move action, PHB p.311)", exec.CanStart(cloaker).Reason);

        ActionDefinition def = ActionCatalog.Get(ActionIds.SonicAttack);
        int count = GameManager.MonsterAbilityModeCount(cloaker, def);
        var labels = Enumerable.Range(0, count).Select(i => GameManager.MonsterAbilityLabel(cloaker, def, i, count)).ToList();
        Assert(count == 4 && string.Join(",", labels) == "Moan: unnerve (Std),Moan: fear (Std),Moan: nausea (Std),Moan: stupor (Std)",
            "The Monster Abilities list offers each moan effect", string.Join(",", labels));
        CharacterController kren = Bearer("AT_KrenX", new Vector2Int(-150, -146), "krenshar");
        Assert(GameManager.MonsterAbilityLabel(kren, def, 0, GameManager.MonsterAbilityModeCount(kren, def)) == "Scare (Std)"
               && GameManager.MonsterAbilityEntries(kren).Any(e => e.Id == ActionIds.SonicAttack),
            "A krenshar's entry is \"Scare (Std)\"");
    }

    // ── Play: the AI's value ─────────────────────────────────────────────────────────────────────────

    private static void TestAiValue()
    {
        GameManager gm = GameManager.Instance;
        CharacterController kren = Bearer("AT_KrenAI", new Vector2Int(-170, -170), "krenshar");
        CharacterController foe = Create("AT_KrenFoe", new Vector2Int(-168, -170), CharacterTeam.Player);
        var all = new List<CharacterController> { kren, foe };
        SonicAttackPlan? plan = SonicAttackValue.Best(gm, kren, all);
        Assert(plan.HasValue && plan.Value.Aim == foe && plan.Value.Value > 0f && plan.Value.Foes == 1,
            "The krenshar values its scare at the one foe in range", plan.HasValue ? plan.Value.Value.ToString("0.00") : "none");
        AIService.GrantAuraSaveImmunity(foe, kren, "Scare");
        Assert(!SonicAttackValue.Best(gm, kren, all).HasValue, "A foe immune to its scare is worth nothing");

        CharacterController cloaker = Bearer("AT_CloakerAI", new Vector2Int(-190, -190), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController hero = Create("AT_CloakerFoe", new Vector2Int(-187, -190), CharacterTeam.Player);
        CharacterController friend = Create("AT_CloakerFriend", new Vector2Int(-190, -187), CharacterTeam.Enemy);
        var all2 = new List<CharacterController> { cloaker, hero, friend };
        SonicAttackPlan fearWithFriend = SonicAttackValue.Value(gm, cloaker, AuraTriggerRules.ModeOf(cloaker, "fear"), null, all2);
        SonicAttackPlan fearAlone = SonicAttackValue.Value(gm, cloaker, AuraTriggerRules.ModeOf(cloaker, "fear"), null, new List<CharacterController> { cloaker, hero });
        Assert(fearWithFriend.Allies == 1 && fearWithFriend.Foes == 1 && fearWithFriend.Value < fearAlone.Value,
            "An ally in the moan's spread counts against it", fearWithFriend.Value.ToString("0.00") + " vs " + fearAlone.Value.ToString("0.00"));

        // A foe that is already worse off adds nothing (the step's review).
        var lone = new List<CharacterController> { cloaker, hero };
        Assert(SonicAttackValue.Best(gm, cloaker, lone).HasValue, "A lone hero on its feet is worth a moan");
        gm.ApplyCondition(hero, CombatConditionType.Nauseated, 3);
        SonicAttackPlan? onSick = SonicAttackValue.Best(gm, cloaker, lone);
        Assert(onSick.HasValue && onSick.Value.Variant == "stupor", "A nauseated hero, who makes no attack, is worth only the stupor",
            onSick.HasValue ? onSick.Value.Variant : "none");
        gm.ApplyCondition(hero, CombatConditionType.Paralyzed, 5);
        gm.ApplyCondition(hero, CombatConditionType.Helpless, 5);
        Assert(!SonicAttackValue.Best(gm, cloaker, lone).HasValue, "A held hero is worth no moan: the cloaker attacks it");

        CharacterController kren2 = Bearer("AT_KrenAI2", new Vector2Int(-210, -170), "krenshar");
        CharacterController runner = Create("AT_KrenRunner", new Vector2Int(-208, -170), CharacterTeam.Player);
        var all3 = new List<CharacterController> { kren2, runner };
        Assert(SonicAttackValue.Best(gm, kren2, all3).HasValue, "A foe that is not afraid is worth the scare");
        gm.ApplyCondition(runner, CombatConditionType.Frightened, 3);
        Assert(!SonicAttackValue.Best(gm, kren2, all3).HasValue, "A frightened foe is worth no second scare, not even for its shaken round");
    }

    // ── Play: the step's review (2026-12-08) ─────────────────────────────────────────────────────────

    private static void TestSilenceAndDeafness()
    {
        GameManager gm = GameManager.Instance;
        List<string> marks = CaptureMarks();
        CharacterController mastiff = Bearer("AT_MastiffS", new Vector2Int(-230, -230), "shadow_mastiff", CharacterTeam.Enemy, "Outsider");
        CharacterController hearing = Create("AT_Hearing", new Vector2Int(-227, -230), CharacterTeam.Player);
        CharacterController deaf = Create("AT_Deaf", new Vector2Int(-227, -229), CharacterTeam.Player);
        CharacterController silenced = Create("AT_Silenced", new Vector2Int(-227, -231), CharacterTeam.Player);
        gm.ApplyCondition(deaf, CombatConditionType.Deafened, 10);
        silenced.Stats.SilenceActive = true;
        var all = new List<CharacterController> { mastiff, hearing, deaf, silenced };
        AuraAbilityDefinition bay = AuraTriggerRules.ModeOf(mastiff, null);

        Assert((AuraEffectRules.Immunity(deaf, mastiff, bay) ?? "").Contains("MM p.315"), "A deafened creature avoids a mind-affecting sonic attack (MM p.315)",
            AuraEffectRules.Immunity(deaf, mastiff, bay));
        Assert((AuraEffectRules.Immunity(silenced, mastiff, bay) ?? "").Contains("PHB p.279"), "No sound reaches a silenced creature (PHB p.279)",
            AuraEffectRules.Immunity(silenced, mastiff, bay));
        ForceD20(1, AuraTriggerRules.ActionSaveDiceContext);
        AuraTriggerRules.Use(mastiff, bay, null, all, gm);
        Assert(hearing.HasCondition(CombatConditionType.Panicked) && !deaf.HasCondition(CombatConditionType.Panicked) && !silenced.HasCondition(CombatConditionType.Panicked)
               && marks.Count == 1, "The bay: only the creature that hears it saves", string.Join(" / ", marks));
        gm.ApplyCondition(hearing, CombatConditionType.Deafened, 10);
        Assert(hearing.HasCondition(CombatConditionType.Panicked), "Deafness after the effect took hold does not end it (MM p.315)");
        var thunder = new AuraAbilityDefinition { Name = "Boom", IsSonic = true, IsMindAffecting = false, Effect = AuraEffectType.Stunned };
        Assert(AuraEffectRules.SonicRefusal(deaf, mastiff, thunder) == null && AuraEffectRules.SonicRefusal(silenced, mastiff, thunder) != null,
            "A sonic attack that is not mind-affecting still reaches a deafened creature, never a silenced one (MM p.315; PHB p.279)");
        Assert(AuraEffectRules.SonicRefusal(deaf, mastiff, AuraOf("mummy")) == null, "The despair is no sound: deafness does not help");

        var exec = new SonicAttackActionExecutor();
        Assert(exec.CanStart(mastiff).Ok, "The mastiff may bay", exec.CanStart(mastiff).Reason);
        mastiff.Stats.SilenceActive = true;
        Assert(!exec.CanStart(mastiff).Ok && exec.CanStart(mastiff).Reason.Contains("PHB p.279")
               && !ActorActionSet.Build(gm, mastiff, ActorSource.AI).Allows(ActionIds.SonicAttack)
               && AuraTriggerRules.Subjects(mastiff, bay, null, all, gm).Count == 0,
            "A silenced mastiff cannot bay: the executor, the legal set and the subjects agree", exec.CanStart(mastiff).Reason);
        CharacterController allip = Bearer("AT_AllipS", new Vector2Int(-230, -226), "allip", CharacterTeam.Enemy, "Undead");
        allip.Stats.SilenceActive = true;
        Assert(!gm.ProcessTurnStartAura(allip), "A silenced allip's babble makes no sound");
    }

    private static void TestFreedomOfMovement()
    {
        CharacterController mummy = Bearer("AT_MummyF", new Vector2Int(-250, -250), "mummy", CharacterTeam.Enemy, "Undead");
        CharacterController cloaker = Bearer("AT_CloakerF", new Vector2Int(-250, -248), "cloaker", CharacterTeam.Enemy, "Aberration");
        CharacterController hero = Create("AT_FreeHero", new Vector2Int(-247, -250), CharacterTeam.Player);
        AuraAbilityDefinition despair = AuraTriggerRules.SightAuraOf(mummy);
        AuraAbilityDefinition stupor = AuraTriggerRules.ModeOf(cloaker, "stupor");
        AuraAbilityDefinition fear = AuraTriggerRules.ModeOf(cloaker, "fear");
        Assert(AuraEffectRules.Immunity(hero, mummy, despair) == null && AuraEffectRules.Immunity(hero, cloaker, stupor) == null,
            "Without freedom of movement the hero saves against the despair and the stupor");
        hero.Stats.FreedomOfMovementActive = true;
        Assert((AuraEffectRules.Immunity(hero, mummy, despair) ?? "").Contains("PHB p.233") && (AuraEffectRules.Immunity(hero, cloaker, stupor) ?? "").Contains("PHB p.233")
               && AuraEffectRules.Immunity(hero, cloaker, fear) == null,
            "Freedom of movement: no paralysis from the despair or the stupor (PHB p.233); the fear moan still reaches the hero");
        hero.Stats.FreedomOfMovementActive = false;
        hero.Stats.TravelDomainFreedomRounds = 2;
        Assert((AuraEffectRules.Immunity(hero, mummy, despair) ?? "").Contains("PHB p.233") && (AuraEffectRules.Immunity(hero, cloaker, stupor) ?? "").Contains("PHB p.233"),
            "The Travel domain's granted power works alike (PHB p.188)");
    }

    /// <summary>A wall (a line across one of its squares is blocked) or, sealed, a sphere (only a line in or out is).</summary>
    private sealed class TestBarrier : ILineOfEffectBlocker
    {
        private readonly HashSet<Vector2Int> _cells;
        private readonly bool _sphere;
        public TestBarrier(IEnumerable<Vector2Int> cells, bool sphere) { _cells = new HashSet<Vector2Int>(cells); _sphere = sphere; }
        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to)
            => _sphere ? _cells.Contains(from) != _cells.Contains(to) : WindWallAreaEffect.LineSegmentCrossesAnyCellPublic(from, to, _cells);
        public HashSet<Vector2Int> GetBlockerCells() => new HashSet<Vector2Int>(_cells);
    }

    private static void TestSpreadAndBarriers()
    {
        GameManager gm = GameManager.Instance;
        CharacterController cloaker = Bearer("AT_CloakerW", new Vector2Int(-270, -270), "cloaker", CharacterTeam.Enemy, "Aberration");
        Vector2Int at = cloaker.GridPosition;
        CharacterController near = Create("AT_WallNear", at + new Vector2Int(4, 0), CharacterTeam.Player);
        var all = new List<CharacterController> { cloaker, near };
        AuraAbilityDefinition fear = AuraTriggerRules.ModeOf(cloaker, "fear");
        bool Heard() => AuraTriggerRules.Subjects(cloaker, fear, null, all, gm).Contains(near);
        bool HeardBehind(ILineOfEffectBlocker barrier)
        {
            LineOfEffectService.Register(barrier);
            try { return Heard(); }
            finally { LineOfEffectService.Unregister(barrier); }
        }
        TestBarrier Wall(int halfLength) => new TestBarrier(Enumerable.Range(-halfLength, 2 * halfLength + 1).Select(y => at + new Vector2Int(3, y)), false);

        Assert(Heard(), "20 ft. away in the open the 30-ft. fear moan reaches the hero");
        Assert(HeardBehind(Wall(0)), "The spread turns the corner of a short wall (PHB p.175)");
        Assert(!HeardBehind(Wall(5)), "Behind a long wall the way round is more than 30 ft.: not reached");
        Assert(!HeardBehind(new TestBarrier(Enumerable.Range(-6, 13).Select(y => at + new Vector2Int(3 + (y & 1), y)), false)), "The spread does not slip between wall squares that touch at a corner");
        Assert(!HeardBehind(new TestBarrier(new[] { near.GridPosition }, true)), "A sealed sphere keeps the moan out");
        Assert(HeardBehind(new TestBarrier(from x in Enumerable.Range(-8, 17) from y in Enumerable.Range(-8, 17) select at + new Vector2Int(x, y), true)),
            "Inside one sphere with the cloaker, the hero hears it");
    }

    private static void TestCharmLink()
    {
        GameManager gm = GameManager.Instance;
        CharacterController kren = Bearer("AT_KrenCharmed", new Vector2Int(-290, -290), "krenshar");
        CharacterController charmer = Create("AT_Charmer", new Vector2Int(-287, -290), CharacterTeam.Player);
        CharacterController other = Create("AT_CharmOther", new Vector2Int(-287, -288), CharacterTeam.Player);
        gm.ApplyCondition(kren, CombatConditionType.Charmed, 10, source: charmer, sourceNameOverride: "AT_Charmer", sourceCategory: "Spell", sourceId: "test_charm");
        AuraAbilityDefinition scare = AuraTriggerRules.ModeOf(kren, null);
        Assert(CharmRules.RefusesToHarm(kren, charmer) && AuraTriggerRules.AimRefusal(kren, scare, charmer, gm) != null
               && !SonicAttackActionExecutor.TargetRefusal(kren, scare, charmer).Ok && SonicAttackActionExecutor.TargetRefusal(kren, scare, other).Ok,
            "A charmed krenshar does not aim its scare at its charmer (PHB p.209); another creature may be aimed at", AuraTriggerRules.AimRefusal(kren, scare, charmer, gm));
        Assert(!SonicAttackValue.Best(gm, kren, new List<CharacterController> { kren, charmer }).HasValue, "The AI finds no scare with only the charmer there");
        CharacterController cloaker = Bearer("AT_CloakerCharmed", new Vector2Int(-290, -286), "cloaker", CharacterTeam.Enemy, "Aberration");
        gm.ApplyCondition(cloaker, CombatConditionType.Charmed, 10, source: charmer, sourceNameOverride: "AT_Charmer", sourceCategory: "Spell", sourceId: "test_charm");
        SonicAttackPlan spread = SonicAttackValue.Value(gm, cloaker, AuraTriggerRules.ModeOf(cloaker, "fear"), null, new List<CharacterController> { cloaker, charmer });
        Assert(spread.Foes == 0 && spread.Allies == 1 && spread.Value < 0f, "In a spread the charmer counts against the moan, as an ally", spread.Value.ToString("0.00"));
    }
}
}
