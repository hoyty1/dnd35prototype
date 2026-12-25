using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Batch 16 step 12 (docs/designs/mm_specials_batch16.md R7, DR5; CRE-076, CRE-112, CRE-174, CRE-220): the gaze rule
/// (MM p.309-310, <see cref="GazeRules"/>) and the effect ids of the auras and gazes (<see cref="AuraEffectRules"/>).
/// - data: every gaze of the levels 1-8 tables is a gaze with the MM's save, DC, range, effect and duration (the basilisk
///   and the medusa petrify, MM p.24, p.180; the umber hulk confuses as the spell at caster level 8, MM p.249; the chain
///   devil's -2 on attack rolls for 1d3 rounds, MM p.54; the gauth stuns 1 round at Will DC 14, MM p.26; the bodak's
///   death gaze at Fort DC 15, MM p.28); the grimlock and the destrachan are immune to gaze attacks (MM p.140, p.49); the turn-start auras are no
///   gazes; the effect ids' conditions; the durations; the new fields survive Clone;
/// - Play only: the looking test (range, blinded, sightless, line of effect, the gazer's own gaze, a gazer out of the
///   fight, a creature tagged Sightless); the immunities (own kind by base creature id, no Constitution score,
///   mind-affecting, death and stun by type, death ward, the Hit Dice cap; the same shared immunities for a non-gaze aura,
///   AuraEffectRules.Immunity, batch 16 step 12 review); the shared applier (GameManager.ApplyAuraEffect: petrified, death, stunned, the
///   Unnerved -2 on attack rolls, confusion for 8 rounds); SaveAtTurnStart with forced dice (a failed save applies the
///   effect, a saved one does not; an ally averts on a d% of 50 or less and saves above; every save and avert marked).
/// - Batch 16 step 13 (DR5, DC3, DC4): the stance names and the catalog entries (gaze-stance: free, self; gaze: a standard
///   action, no AoO, a creature target), GazeValue's weights and fail chance (edit mode); in Play mode the stances (an
///   averting opponent rolls the 50%, shut eyes: blinded, no save, opening them removes only that blindness, the 20% and
///   50% miss chance at a gazer in GetMissChance), the stance executor's own-turn gate, the active gaze (its refusals,
///   a forced failed and saved active save marked "active", the executor's shut-eyes refusal) and the AI's values.
/// The data checks run in edit and Play mode; the controller checks need Play mode with a scene GameManager.
/// </summary>
public static class GazeRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== GAZE RULES TESTS (batch 16 step 12) ==========");
        NPCDatabase.Init();

        TestGazeData();
        TestNonGazeAuras();
        TestEffectIds();
        TestDurations();
        TestCloneCarriesFields();
        TestStanceNamesAndCatalog();
        TestGazeValueTable();

        if (Application.isPlaying && GameManager.Instance != null)
        {
            System.Func<int, string, int, int> savedFilter = ScenarioHooks.RollFilter;
            System.Action<string, CharacterController, string> savedSpecial = ScenarioHooks.Special;
            try
            {
                ItemDatabase.Init();
                TestLookingTest();
                TestImmunities();
                TestAppliedEffects();
                TestSaveAtTurnStart();
                TestCharmingGaze();
                TestStances();
                TestStanceHoldsForTheRound();
                TestGazeSwitch();
                TestShutEyesBlindnessAuthority();
                TestActiveGaze();
                TestInvisibleGazer();
                TestAvertedRogueNoSneakAttack();
                TestGazeValues();
                TestGazeThroughFogAndDarkness();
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

    private static string Describe(AuraAbilityDefinition a)
        => a == null ? "none"
            : a.Name + "|" + (a.IsWillSave ? "Will" : "Fort") + "|" + a.SaveDC + "|" + a.RangeFeet + "|" + a.Effect + "|" + a.DurationRounds
              + "|1d" + a.DurationDice + "|CL" + a.EffectCasterLevel + "|gaze=" + a.IsGaze + "|mind=" + a.IsMindAffecting + "|ownKind=" + a.OwnKindImmune;

    private static AuraAbilityDefinition AuraOf(string npcId)
    {
        NPCDefinition d = NPCDatabase.Get(npcId);
        return d != null ? d.AuraAbility : null;
    }

    // ── Data ─────────────────────────────────────────────────────────────────────────────────────────

    private static void TestGazeData()
    {
        AuraAbilityDefinition b = AuraOf("basilisk");
        Assert(b != null && b.IsGaze && !b.IsWillSave && b.SaveDC == 13 && b.RangeFeet == 30 && b.Effect == AuraEffectType.Petrified && b.OwnKindImmune,
            "The basilisk's gaze: 30 ft., Fortitude DC 13 or turned to stone (MM p.24)", Describe(b));
        AuraAbilityDefinition m = AuraOf("medusa");
        Assert(m != null && m.IsGaze && !m.IsWillSave && m.SaveDC == 15 && m.RangeFeet == 30 && m.Effect == AuraEffectType.Petrified,
            "The medusa's gaze: 30 ft., Fortitude DC 15 or turned to stone (MM p.180)", Describe(m));
        AuraAbilityDefinition u = AuraOf("umber_hulk");
        Assert(u != null && u.IsGaze && u.IsWillSave && u.SaveDC == 15 && u.RangeFeet == 30 && u.Effect == AuraEffectType.Confused
               && u.EffectCasterLevel == 8 && u.IsMindAffecting && u.IsEnchantment,
            "The umber hulk's gaze: 30 ft., Will DC 15 or confused as the spell, caster level 8, a mind-affecting enchantment (MM p.249)", Describe(u));
        AuraAbilityDefinition c = AuraOf("chain_devil");
        Assert(c != null && c.IsGaze && c.IsWillSave && c.SaveDC == 15 && c.RangeFeet == 30 && c.Effect == AuraEffectType.AttackPenalty && c.DurationDice == 3,
            "The chain devil's gaze: 30 ft., Will DC 15 or -2 on attack rolls for 1d3 rounds (MM p.54)", Describe(c));
        AuraAbilityDefinition g = AuraOf("gauth");
        Assert(g != null && g.IsGaze && g.IsWillSave && g.SaveDC == 14 && g.RangeFeet == 30 && g.Effect == AuraEffectType.Stunned && g.DurationRounds == 1,
            "The gauth's gaze: 30 ft., Will DC 14 or stunned 1 round (MM p.26)", Describe(g));
        NPCDefinition gauth = NPCDatabase.Get("gauth");
        Assert(gauth != null && gauth.SpecialAbilities != null && gauth.SpecialAbilities.Any(t => t.Contains("DC 14 Will")) && !gauth.SpecialAbilities.Any(t => t.Contains("DC 16")),
            "The gauth's text names the gaze's DC 14 (it said 16)");
        AuraAbilityDefinition bo = AuraOf("bodak");
        Assert(bo != null && bo.IsGaze && !bo.IsWillSave && bo.SaveDC == 15 && bo.RangeFeet == 30 && bo.Effect == AuraEffectType.Death,
            "The bodak's death gaze: 30 ft., Fortitude DC 15 or die (MM p.28)", Describe(bo));
        NPCDefinition bodak = NPCDatabase.Get("bodak");
        Assert(bodak != null && bodak.SpecialAbilities != null && !bodak.SpecialAbilities.Any(t => t.Contains("negative level") || t.Contains("Flashback")),
            "The bodak's text has no negative level on a save and no Flashback (neither is in MM p.28)");
        AuraAbilityDefinition n = AuraOf("spirit_naga");
        Assert(n != null && n.IsGaze && n.IsWillSave && n.SaveDC == 19 && n.RangeFeet == 30 && n.Effect == AuraEffectType.CharmPerson && n.EffectCasterLevel == 9
               && n.IsMindAffecting && n.IsCharm && n.IsEnchantment,
            "The spirit naga's charming gaze: 30 ft., Will DC 19 or charmed as charm person (MM p.193; batch 16 step 19)", Describe(n));
        NPCDefinition grim = NPCDatabase.Get("grimlock");
        Assert(grim != null && grim.Immunities != null && grim.Immunities.immuneToGaze, "The grimlock is immune to gaze attacks (MM p.140)");
        NPCDefinition destrachan = NPCDatabase.Get("destrachan");
        Assert(destrachan != null && destrachan.Immunities != null && destrachan.Immunities.immuneToGaze,
            "The destrachan is immune to gaze attacks (MM p.49; batch 16 step 12 review)");
        Assert(grim != null && destrachan != null && grim.CreatureTags.Contains(MirrorImageRules.SightlessTag) && destrachan.CreatureTags.Contains(MirrorImageRules.SightlessTag),
            "Both blind creatures carry the Sightless tag, which the looking test also reads");
    }

    private static void TestNonGazeAuras()
    {
        foreach (string id in new[] { "gibbering_mouther", "mummy", "allip", "cloaker", "gibbering_mouther" })
        {
            AuraAbilityDefinition a = AuraOf(id);
            if (a == null)
                continue;
            // Not a gaze: a turn-start aura (the mouther's gibbering, the allip's babble), a sight-triggered one (the mummy's
            // despair) or a standard action (the cloaker's moan) since batch 16 step 18 (AuraTriggerTests).
            Assert(!a.IsGaze, id + "'s " + a.Name + " is not a gaze (" + a.Trigger + ")", Describe(a));
        }
        Assert(!new AuraAbilityDefinition().IsGaze && new AuraAbilityDefinition().OwnKindImmune && new AuraAbilityDefinition().HdCap == 0
               && !new AuraAbilityDefinition().ImmuneAfterAnySave && new AuraAbilityDefinition().EffectCasterLevel == 0,
            "A new aura is no gaze, its own kind immune, with no Hit Dice cap, no immunity after any save and no caster level");
    }

    private static void TestEffectIds()
    {
        Assert(AuraEffectRules.ConditionFor(AuraEffectType.Petrified) == CombatConditionType.Petrified
               && AuraEffectRules.ConditionFor(AuraEffectType.Confused) == CombatConditionType.Confused
               && AuraEffectRules.ConditionFor(AuraEffectType.AttackPenalty) == CombatConditionType.Unnerved
               && AuraEffectRules.ConditionFor(AuraEffectType.Stunned) == CombatConditionType.Stunned
               && AuraEffectRules.ConditionFor(AuraEffectType.Paralyzed) == CombatConditionType.Paralyzed
               && AuraEffectRules.ConditionFor(AuraEffectType.Fear) == CombatConditionType.Frightened
               && AuraEffectRules.ConditionFor(AuraEffectType.Frightened) == CombatConditionType.Frightened
               && AuraEffectRules.ConditionFor(AuraEffectType.Sickened) == CombatConditionType.Sickened
               && AuraEffectRules.ConditionFor(AuraEffectType.Fascinated) == CombatConditionType.Fascinated
               && AuraEffectRules.ConditionFor(AuraEffectType.CharmPerson) == CombatConditionType.Charmed
               && AuraEffectRules.ConditionFor(AuraEffectType.Death) == null,
            "Each effect id's condition (death is none)");
        ConditionDefinition unnerved = ConditionRules.GetDefinition(CombatConditionType.Unnerved);
        Assert(unnerved != null && unnerved.AttackModifier == -2 && !ConditionRules.DeniesAllActions(CombatConditionType.Unnerved),
            "Unnerved: -2 on attack rolls and nothing else (MM p.54)");
        Assert(ConditionRules.DeniesAllActions(CombatConditionType.Petrified) && ConditionRules.DeniesAllActions(CombatConditionType.Stunned),
            "A petrified or stunned looker cannot act: the turn-skip gate after the turn-start gaze takes its turn (CRE-326)");
    }

    private static void TestDurations()
    {
        AuraAbilityDefinition u = AuraOf("umber_hulk");
        Assert(AuraEffectRules.RollDurationRounds(u, "test") == 8, "Confusion as the spell at caster level 8 lasts 8 rounds (PHB p.212)");
        int charmRounds = AuraEffectRules.RollDurationRounds(AuraOf("spirit_naga"), "test");
        Assert(charmRounds == 5400, "Charm person at caster level 9 lasts 9 hours, 5400 rounds (PHB p.209)", charmRounds.ToString());
        AuraAbilityDefinition c = AuraOf("chain_devil");
        bool inRange = true;
        for (int i = 0; i < 40; i++)
        {
            int r = AuraEffectRules.RollDurationRounds(c, "test");
            inRange &= r >= 1 && r <= 3;
        }
        Assert(inRange, "The chain devil's penalty lasts 1d3 rounds (MM p.54)");
        Assert(AuraEffectRules.RollDurationRounds(AuraOf("gauth"), "test") == 1, "The gauth's stun lasts 1 round (MM p.26)");
        Assert(AuraEffectRules.SaveTypeOf(AuraOf("bodak")) == SaveType.Fortitude && AuraEffectRules.SaveTypeOf(AuraOf("gauth")) == SaveType.Will,
            "The save type follows IsWillSave");
    }

    private static void TestCloneCarriesFields()
    {
        var a = new AuraAbilityDefinition { Name = "Test", IsGaze = true, OwnKindImmune = false, HdCap = 5, ImmuneAfterAnySave = true, EffectCasterLevel = 7 };
        AuraAbilityDefinition c = a.Clone();
        Assert(c != a && c.IsGaze && !c.OwnKindImmune && c.HdCap == 5 && c.ImmuneAfterAnySave && c.EffectCasterLevel == 7,
            "AuraAbilityDefinition.Clone carries the gaze fields");
        NPCDefinition basilisk = NPCDatabase.Get("basilisk");
        NPCDefinition clone = basilisk.Clone();
        clone.AuraAbility.SaveDC = 99;
        Assert(basilisk.AuraAbility.SaveDC == 13, "Changing a clone's gaze leaves the template's unchanged (CRE-023)");
        clone.BaseCreatureId = "x";
        Assert(basilisk.BaseCreatureId != "x", "The base creature id is per definition");
        NPCDefinition withBase = new NPCDefinition { Id = "spawn_basilisk_1", BaseCreatureId = "basilisk" };
        Assert(withBase.Clone().BaseCreatureId == "basilisk", "NPCDefinition.Clone carries the base creature id");
    }

    // ── Play: controllers ───────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, string creatureType = "Humanoid", int con = 12, string kind = null, string className = "Fighter")
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, 3, className, 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 18);
        if (con != 12)
            stats.CON = con;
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

    private static CharacterController Gazer(string name, Vector2Int pos, string npcId, CharacterTeam team = CharacterTeam.Enemy)
    {
        CharacterController g = Create(name, pos, team, "Magical Beast", 12, npcId);
        g.ConfigureAuraAbility(AuraOf(npcId));
        return g;
    }

    private sealed class BlockEverything : ILineOfEffectBlocker
    {
        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => true;
        public HashSet<Vector2Int> GetBlockerCells() => new HashSet<Vector2Int>();
    }

    /// <summary>Wall squares that block every line through them; with <see cref="IGazeTransparentBlocker"/>, a Wall of Force's stand-in.</summary>
    private class WallCells : ILineOfEffectBlocker
    {
        private readonly HashSet<Vector2Int> _cells;
        public WallCells(IEnumerable<Vector2Int> cells) { _cells = new HashSet<Vector2Int>(cells); }
        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => true;
        public HashSet<Vector2Int> GetBlockerCells() => new HashSet<Vector2Int>(_cells);
    }

    private sealed class ForceWallCells : WallCells, IGazeTransparentBlocker
    {
        public ForceWallCells(IEnumerable<Vector2Int> cells) : base(cells) { }
    }

    private static void TestLookingTest()
    {
        CharacterController bas = Gazer("GZ_Basilisk", new Vector2Int(-60, -60), "basilisk");
        CharacterController near = Create("GZ_Near", new Vector2Int(-57, -60), CharacterTeam.Player);
        CharacterController edge = Create("GZ_Edge", new Vector2Int(-54, -60), CharacterTeam.Player);
        CharacterController far = Create("GZ_Far", new Vector2Int(-53, -60), CharacterTeam.Player);
        CharacterController blind = Create("GZ_Blind", new Vector2Int(-58, -60), CharacterTeam.Player);
        GameManager.Instance.ApplyCondition(blind, CombatConditionType.Blinded, 10);
        CharacterController ooze = Create("GZ_Ooze", new Vector2Int(-59, -59), CharacterTeam.Player, "Ooze", 12);

        GazeRules.Look look = GazeRules.LookingTest(near, bas);
        Assert(look.Looking && look.Reason.StartsWith("looking ("), "A fighter 15 ft. from the basilisk, seeing it, looks at its gaze", look.Reason);
        Assert(GazeRules.IsLooking(edge, bas), "30 ft. away is within the gaze's range (MM p.309)", GazeRules.LookingTest(edge, bas).Reason);
        look = GazeRules.LookingTest(far, bas);
        Assert(!look.Looking && look.Reason.StartsWith("out of range"), "35 ft. away is out of range", look.Reason);
        look = GazeRules.LookingTest(blind, bas);
        Assert(!look.Looking && look.Reason.StartsWith("blinded"), "A blinded creature is safe from gaze attacks (MM p.310)", look.Reason);
        look = GazeRules.LookingTest(ooze, bas);
        Assert(!look.Looking && look.Reason.StartsWith("immune to gaze attacks"), "An ooze is blind: immune to gaze attacks (MM p.313)", look.Reason);
        look = GazeRules.LookingTest(bas, bas);
        Assert(!look.Looking, "A gazer never meets its own gaze", look.Reason);
        Assert(!GazeRules.IsLooking(bas, near), "A creature with no gaze has nothing to look at");

        NPCDefinition grimDef = NPCDatabase.Get("grimlock");
        CharacterController grim = Create("GZ_Grimlock", new Vector2Int(-59, -61), CharacterTeam.Enemy);
        grim.Stats.Immunities = grimDef.Immunities.Clone();
        look = GazeRules.LookingTest(grim, bas);
        Assert(!look.Looking && look.Reason.StartsWith("immune to gaze attacks"), "A grimlock is immune to gaze attacks (MM p.140)", look.Reason);

        CharacterController tagged = Create("GZ_TaggedBlind", new Vector2Int(-58, -61), CharacterTeam.Player);
        tagged.Stats.CreatureTags.Add(MirrorImageRules.SightlessTag);
        look = GazeRules.LookingTest(tagged, bas);
        Assert(!look.Looking && look.Reason.StartsWith("immune to gaze attacks"),
            "A creature tagged Sightless (the destrachan's and the grimlock's blindness) is immune to gaze attacks without the immunity flag", look.Reason);

        var wall = new BlockEverything();
        LineOfEffectService.Register(wall);
        try
        {
            look = GazeRules.LookingTest(near, bas);
            Assert(!look.Looking && look.Reason == "no line of effect", "No line of effect, no gaze", look.Reason);
        }
        finally
        {
            LineOfEffectService.Unregister(wall);
        }

        // A gaze operates through a Wall of Force (PHB p.299), not through a Wall of Ice (combat basics step 9 review): a
        // wall down the column between the basilisk (-60) and the fighter (-57), three squares long.
        var column = new[] { new Vector2Int(-59, -61), new Vector2Int(-59, -60), new Vector2Int(-59, -59) };
        var force = new ForceWallCells(column);
        LineOfEffectService.Register(force);
        try
        {
            look = GazeRules.LookingTest(near, bas);
            Assert(look.Looking, "A gaze operates through a Wall of Force (PHB p.299)", look.Reason);
            Assert(!CreatureLineOfEffect.HasLineOfEffect(bas, near), "The same Wall of Force still blocks line of effect for attacks and spells");
        }
        finally
        {
            LineOfEffectService.Unregister(force);
        }
        var ice = new WallCells(column);
        LineOfEffectService.Register(ice);
        try
        {
            look = GazeRules.LookingTest(near, bas);
            Assert(!look.Looking && look.Reason == "no line of effect", "A Wall of Ice blocks the gaze", look.Reason);
        }
        finally
        {
            LineOfEffectService.Unregister(ice);
        }

        bas.Stats.CurrentHP = -1;
        bas.SyncHPStateFromCurrentHP(emitLog: false);
        look = GazeRules.LookingTest(near, bas);
        Assert(!look.Looking && look.Reason.Contains("gazer is out of the fight"), "An unconscious gazer has no gaze (its eyes are shut)", look.Reason);
    }

    private static void TestImmunities()
    {
        CharacterController bas = Gazer("GZ_Basilisk2", new Vector2Int(-60, -56), "basilisk");
        CharacterController bas2 = Gazer("GZ_Basilisk3", new Vector2Int(-59, -56), "basilisk");
        CharacterController bodak = Gazer("GZ_Bodak", new Vector2Int(-58, -56), "bodak");
        CharacterController gauth = Gazer("GZ_Gauth", new Vector2Int(-57, -56), "gauth");
        CharacterController hulk = Gazer("GZ_Hulk", new Vector2Int(-56, -56), "umber_hulk");
        CharacterController human = Create("GZ_Human", new Vector2Int(-60, -55), CharacterTeam.Player);
        CharacterController undead = Create("GZ_Undead", new Vector2Int(-59, -55), CharacterTeam.Player, "Undead", CharacterStats.NO_SCORE);
        CharacterController construct = Create("GZ_Construct", new Vector2Int(-58, -55), CharacterTeam.Player, "Construct", CharacterStats.NO_SCORE);
        CharacterController plant = Create("GZ_Plant", new Vector2Int(-57, -55), CharacterTeam.Player, "Plant");
        CharacterController mindless = Create("GZ_Mindless", new Vector2Int(-56, -55), CharacterTeam.Player);
        if (mindless.Stats.Immunities == null)
            mindless.Stats.Immunities = new CreatureImmunities();
        mindless.Stats.Immunities.immuneToMindAffecting = true;
        CharacterController warded = Create("GZ_Warded", new Vector2Int(-55, -55), CharacterTeam.Player);
        warded.Stats.DeathWardActive = true;

        string Immune(CharacterController looker, CharacterController gazer) => GazeRules.Immunity(looker, gazer, GazeRules.GazeOf(gazer));

        Assert(GazeRules.SameKind(bas, bas2) && (Immune(bas, bas2) ?? "").StartsWith("immune to the gaze of its own kind"),
            "A basilisk is immune to another basilisk's gaze (MM p.310; DR5, the same base creature id)", Immune(bas, bas2));
        Assert(!GazeRules.SameKind(bas, human) && Immune(human, bas) == null, "A human saves against the basilisk's gaze");
        Assert(Immune(undead, bas) != null, "No Constitution score: immune to a Fortitude gaze (MM p.312)", Immune(undead, bas));
        Assert(Immune(construct, bodak) != null && Immune(warded, bodak) != null && Immune(human, bodak) == null,
            "The death gaze: constructs and a creature under death ward are immune, a human is not", Immune(warded, bodak));
        Assert(Immune(construct, gauth) != null && Immune(undead, gauth) != null && Immune(plant, gauth) != null && Immune(human, gauth) == null,
            "The stunning gaze: constructs, undead and plants are immune to stunning (MM p.307-317), a human is not");
        Assert(Immune(mindless, hulk) != null && Immune(human, hulk) == null,
            "The umber hulk's confusing gaze is mind-affecting: a mind-immune creature makes no save", Immune(mindless, hulk));

        var capped = new AuraAbilityDefinition { Name = "Capped", IsGaze = true, SaveDC = 10, RangeFeet = 30, Effect = AuraEffectType.Stunned, HdCap = 3 };
        Assert(GazeRules.Immunity(human, gauth, capped) != null, "A 3 HD creature is not affected by a gaze capped at fewer than 3 HD");
        var notOwn = GazeRules.GazeOf(bas2).Clone();
        notOwn.OwnKindImmune = false;
        Assert(GazeRules.Immunity(bas, bas2, notOwn) == null, "A gaze noted to affect its own kind (OwnKindImmune false) asks for a save");

        AIService.GrantAuraSaveImmunity(human, gauth, "Stunning Gaze");
        var onSave = GazeRules.GazeOf(gauth).Clone();
        onSave.ImmuneAfterAnySave = true;
        Assert(GazeRules.Immunity(human, gauth, onSave) != null && GazeRules.Immunity(human, gauth, GazeRules.GazeOf(gauth)) == null,
            "The 24-hour ledger is read only for a gaze that grants it");

        // The immunities that go with an effect id are shared by the turn-start aura (AuraEffectRules.Immunity, read by
        // GameManager.ProcessTurnStartAura) and the gaze (batch 16 step 12 review).
        CharacterController dragon = Create("GZ_Dragon", new Vector2Int(-54, -55), CharacterTeam.Player, "Dragon");
        var paralyzingAura = new AuraAbilityDefinition { Name = "Test Despair", IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = AuraEffectType.Paralyzed };
        Assert(AuraEffectRules.Immunity(undead, bas, paralyzingAura) != null && AuraEffectRules.Immunity(dragon, bas, paralyzingAura) != null
               && AuraEffectRules.Immunity(human, bas, paralyzingAura) == null,
            "An aura that paralyzes spares undead and dragons (MM p.317, p.70) and asks a human for a save",
            AuraEffectRules.Immunity(undead, bas, paralyzingAura) + " / " + AuraEffectRules.Immunity(dragon, bas, paralyzingAura));
        var fortAura = new AuraAbilityDefinition { Name = "Test Shriek", IsWillSave = false, SaveDC = 12, RangeFeet = 60, Effect = AuraEffectType.Frightened };
        Assert((AuraEffectRules.Immunity(construct, bas, fortAura) ?? "").StartsWith("no Constitution score") && AuraEffectRules.Immunity(human, bas, fortAura) == null,
            "An aura with a Fortitude save spares a creature with no Constitution score (MM p.312)", AuraEffectRules.Immunity(construct, bas, fortAura));
        var deathAura = new AuraAbilityDefinition { Name = "Test Death", IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = AuraEffectType.Death };
        Assert(AuraEffectRules.Immunity(warded, bas, deathAura) != null && AuraEffectRules.Immunity(human, bas, deathAura) == null,
            "An aura with a death effect spares a creature under death ward (PHB p.217)");
        Assert(GazeRules.Immunity(undead, gauth, GazeRules.GazeOf(gauth)) == AuraEffectRules.Immunity(undead, gauth, GazeRules.GazeOf(gauth)),
            "Past its own-kind test the gaze reads the shared immunities");
    }

    private static void TestAppliedEffects()
    {
        GameManager gm = GameManager.Instance;
        CharacterController bas = Gazer("GZ_Basilisk4", new Vector2Int(-60, -52), "basilisk");
        CharacterController bodak = Gazer("GZ_Bodak2", new Vector2Int(-59, -52), "bodak");
        CharacterController gauth = Gazer("GZ_Gauth2", new Vector2Int(-58, -52), "gauth");
        CharacterController devil = Gazer("GZ_Devil", new Vector2Int(-57, -52), "chain_devil");
        CharacterController hulk = Gazer("GZ_Hulk2", new Vector2Int(-56, -52), "umber_hulk");

        CharacterController a = Create("GZ_Stone", new Vector2Int(-60, -51), CharacterTeam.Player);
        gm.ApplyAuraEffect(bas, a, GazeRules.GazeOf(bas), 0, GazeRules.SourceCategory);
        Assert(a.HasCondition(CombatConditionType.Petrified) && CombatEndRules.IsOutOfFight(a), "The petrifying gaze turns the looker to stone (MM p.24)");

        CharacterController b = Create("GZ_Dead", new Vector2Int(-59, -51), CharacterTeam.Player);
        gm.ApplyAuraEffect(bodak, b, GazeRules.GazeOf(bodak), 0, GazeRules.SourceCategory);
        Assert(b.IsDead && b.Stats.CurrentHP <= -10, "The death gaze slays the looker (MM p.28)", "HP " + b.Stats.CurrentHP);

        CharacterController c = Create("GZ_Stunned", new Vector2Int(-58, -51), CharacterTeam.Player);
        gm.ApplyAuraEffect(gauth, c, GazeRules.GazeOf(gauth), 1, GazeRules.SourceCategory);
        Assert(c.HasCondition(CombatConditionType.Stunned), "The stunning gaze stuns (MM p.26)");

        CharacterController d = Create("GZ_Unnerved", new Vector2Int(-57, -51), CharacterTeam.Player);
        int before = d.Stats.ConditionAttackPenalty;
        gm.ApplyAuraEffect(devil, d, GazeRules.GazeOf(devil), 2, GazeRules.SourceCategory);
        Assert(d.HasCondition(CombatConditionType.Unnerved) && d.Stats.ConditionAttackPenalty == before - 2,
            "The unnerving gaze: -2 on attack rolls (MM p.54)", before + " -> " + d.Stats.ConditionAttackPenalty);

        CharacterController e = Create("GZ_Confused", new Vector2Int(-56, -51), CharacterTeam.Player);
        string line = gm.ApplyAuraEffect(hulk, e, GazeRules.GazeOf(hulk), AuraEffectRules.RollDurationRounds(GazeRules.GazeOf(hulk), "test"), GazeRules.SourceCategory);
        Assert(e.HasCondition(CombatConditionType.Confused) && (line ?? "").Contains("caster level 8") && (line ?? "").Contains("8 round"),
            "The confusing gaze confuses for 8 rounds, as the spell at caster level 8 (MM p.249)", line);
    }

    private static void TestSaveAtTurnStart()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        CharacterController bas = Gazer("GZ_Basilisk5", new Vector2Int(-40, -40), "basilisk");
        CharacterController looker = Create("GZ_Looker", new Vector2Int(-38, -40), CharacterTeam.Player);
        CharacterController ally = Create("GZ_Ally", new Vector2Int(-40, -38), CharacterTeam.Enemy);
        var all = new List<CharacterController> { bas, looker, ally };

        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        bool affected = GazeRules.SaveAtTurnStart(looker, all, gm);
        Assert(!affected && !looker.HasCondition(CombatConditionType.Petrified) && marks.Count(m => m.StartsWith(SpecialTrace.GazeSave + ":GZ_Looker:")) == 1
               && marks.Any(m => m.Contains("|opponent|") && m.EndsWith("|saved")),
            "A natural 20: the looker saves, one mark, nothing applied", string.Join(" / ", marks));

        Assert(!GazeRules.SaveAtTurnStart(bas, all, gm) && !marks.Any(m => m.Contains(":GZ_Basilisk5:")), "The gazer makes no save against its own gaze");

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 100 && (ctx ?? "").Contains(GazeRules.AvertDiceContext) ? 50
            : sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        GazeRules.SaveAtTurnStart(ally, all, gm);
        Assert(marks.Count == 1 && marks[0].StartsWith(SpecialTrace.GazeAvert + ":GZ_Ally:"),
            "An ally of the gazer averts its eyes on a d% of 50 (MM p.310): no save", string.Join(" / ", marks));

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 100 && (ctx ?? "").Contains(GazeRules.AvertDiceContext) ? 51
            : sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        GazeRules.SaveAtTurnStart(ally, all, gm);
        Assert(marks.Count == 1 && marks[0].StartsWith(SpecialTrace.GazeSave + ":GZ_Ally:") && marks[0].Contains("|ally, did not avert|"),
            "On a d% of 51 the ally does not avert and saves", string.Join(" / ", marks));

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        affected = GazeRules.SaveAtTurnStart(looker, all, gm);
        Assert(affected && looker.HasCondition(CombatConditionType.Petrified) && marks.Count == 1 && marks[0].EndsWith("|failed"),
            "A natural 1: the looker fails and is turned to stone", string.Join(" / ", marks));
        marks.Clear();
        Assert(!GazeRules.SaveAtTurnStart(looker, all, gm) && marks.Count == 0, "A petrified creature looks at nothing");
    }

    /// <summary>Batch 16 step 19: the spirit naga's gaze charms as charm person (MM p.193; PHB p.209).</summary>
    private static void TestCharmingGaze()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        CharacterController naga = Gazer("GZ_Naga", new Vector2Int(-80, -40), "spirit_naga");
        CharacterController looker = Create("GZ_Charmed", new Vector2Int(-76, -40), CharacterTeam.Player);
        looker.Stats.HitDice = 12;
        CharacterController wounded = Create("GZ_Wounded", new Vector2Int(-76, -38), CharacterTeam.Player);
        CharacterController beast = Create("GZ_Beast", new Vector2Int(-76, -42), CharacterTeam.Player, "Magical Beast");
        var all = new List<CharacterController> { naga, looker, wounded, beast };
        AuraAbilityDefinition gaze = GazeRules.GazeOf(naga);

        SaveContext ctx = AIService.AuraSaveContext(gaze, CombatConditionType.Charmed, naga);
        bool threatened = SpellCaster.IsBeingThreatenedBy(wounded, naga);
        int withNaga = SaveRules.Modifier(wounded.Stats, "Will", ctx);
        int without = SaveRules.Modifier(wounded.Stats, "Will", AIService.AuraSaveContext(gaze, CombatConditionType.Charmed, null));
        Assert(withNaga - without == (threatened ? 5 : 0), "The gaze's save gives charm person's +5 exactly when the naga's side threatens or attacks the looker (PHB p.209)",
            without + " / " + withNaga + " threatened " + threatened);
        wounded.Stats.CurrentHP -= 1;
        Assert(SpellCaster.IsBeingThreatenedBy(wounded, naga) && SaveRules.Modifier(wounded.Stats, "Will", ctx) == without + 5
               && DND35.AI.Valuation.TargetNumbers.CharmThreatBonus(null, wounded, naga) == 5,
            "A creature already under attack gets the +5, and the AI's value reads it", SaveRules.Modifier(wounded.Stats, "Will", ctx).ToString());

        ScenarioHooks.RollFilter = (sides, c, natural) => sides == 20 && (c ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        Assert(!GazeRules.SaveAtTurnStart(beast, all, gm) && marks.Count == 0 && (GazeRules.Immunity(beast, naga, gaze) ?? "").Contains("humanoid"),
            "A magical beast makes no save: charm person affects a humanoid only (PHB p.209)", string.Join(" / ", marks));
        bool affected = GazeRules.SaveAtTurnStart(looker, all, gm);
        Assert(affected && looker.HasCondition(CombatConditionType.Charmed) && CharmRules.RefusesToHarm(looker, naga) && marks.Count == 1 && marks[0].EndsWith("|failed"),
            "A natural 1: the 12 HD looker is charmed (the gaze has no Hit Dice cap) and will not harm the naga", string.Join(" / ", marks));
        marks.Clear();
        Assert(!GazeRules.SaveAtTurnStart(looker, all, gm) && marks.Count == 0 && DND35.AI.Valuation.GazeValue.SelfLossPerSave(looker, naga) == 0f,
            "A creature the naga already charmed makes no new save", string.Join(" / ", marks));

        // An ally of the naga meets its gaze too (it fails to avert 50% of the time, MM p.310): charmed, it keeps its own
        // turn, since a charm from its own side changes nothing it would do (PHB p.209; CharmedBehaviorController).
        CharacterController friend = Create("GZ_NagaFriend", new Vector2Int(-82, -40), CharacterTeam.Enemy);
        all.Add(friend);
        marks.Clear();
        ScenarioHooks.RollFilter = (sides, c, natural) =>
            sides == 100 && (c ?? "").Contains(GazeRules.AvertDiceContext) ? 51
            : sides == 20 && (c ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        bool friendCharmed = GazeRules.SaveAtTurnStart(friend, all, gm);
        bool friendDecision = gm.TryGetCharmedTurnDecisionForAI(friend, out CharmedBehaviorController.CharmedTurnDecision _);
        bool lookerDecision = gm.TryGetCharmedTurnDecisionForAI(looker, out CharmedBehaviorController.CharmedTurnDecision _);
        Assert(friendCharmed && friend.HasCondition(CombatConditionType.Charmed) && !friendDecision && lookerDecision
               && CharmRules.RefusesToHarm(friend, naga),
            "An ally that fails (d% 51, natural 1) is charmed but keeps its normal turn; the charmed foe's turn is the charm's",
            "charmed " + friendCharmed + " allyDecision " + friendDecision + " foeDecision " + lookerDecision + " / " + string.Join(" / ", marks));

        // The AI's value of the active gaze asks the rule's own test: a foe the naga holds is worth nothing, one charmed by
        // another creature still makes the save and keeps its value.
        gm.ApplyCondition(wounded, CombatConditionType.Charmed, 10, friend, null, false, false, null, "Spell", DND35e.Identifiers.SpellNames.CHARM_PERSON);
        float heldValue = DND35.AI.Valuation.GazeValue.ActiveValue(naga, looker);
        float otherValue = DND35.AI.Valuation.GazeValue.ActiveValue(naga, wounded);
        Assert(DND35.AI.Valuation.TargetNumbers.HeldByAura(null, looker, naga, gaze) && !DND35.AI.Valuation.TargetNumbers.HeldByAura(null, wounded, naga, gaze)
               && heldValue == 0f && otherValue > 0f,
            "The active charm gaze is worth nothing against a foe the naga holds and something against one another creature charmed",
            heldValue + " / " + otherValue);
    }

    // ── Batch 16 step 13: stances and the active gaze ──

    private static void TestStanceNamesAndCatalog()
    {
        bool parsed = GazeRules.TryParseStance("averted", out GazeStance a) && a == GazeStance.Averted
                      && GazeRules.TryParseStance("SHUT", out GazeStance sh) && sh == GazeStance.Shut
                      && GazeRules.TryParseStance("normal", out GazeStance n) && n == GazeStance.Normal
                      && !GazeRules.TryParseStance("squint", out GazeStance _);
        Assert(parsed, "The stance variants parse (normal, averted, shut) and nothing else does");
        Assert(GazeRules.VariantOf(GazeStance.Shut) == GazeRules.ShutVariant && GazeRules.VariantOf(GazeStance.Averted) == GazeRules.AvertedVariant
               && GazeRules.StanceLabel(GazeStance.Averted) == "eyes averted" && GazeRules.StanceLabel(GazeStance.Normal) == "normal",
            "Each stance has its variant and its label");
        Assert(GazeRules.AvertedMissChancePercent == 20 && GazeRules.ShutMissChancePercent == 50,
            "Averting gives the gazer 20% concealment, shut eyes 50% (MM p.310, PHB p.152)");

        ActionDefinition stance = ActionCatalog.Get(ActionIds.GazeStance);
        Assert(stance != null && stance.Cost == ActionCostType.Free && stance.Provokes == ProvokeRule.No && stance.Target == ActionTargetKind.Self
               && stance.Status == ImplStatus.New && stance.Executor is GazeStanceActionExecutor,
            "gaze-stance: a free action on the creature itself, run by its executor (DR5, DC4)");
        ActionDefinition gaze = ActionCatalog.Get(ActionIds.Gaze);
        Assert(gaze != null && gaze.Cost == ActionCostType.Standard && gaze.Provokes == ProvokeRule.No && gaze.Target == ActionTargetKind.Creature
               && gaze.Status == ImplStatus.New && gaze.Executor is ActiveGazeActionExecutor,
            "gaze: the active gaze is a standard action with no AoO at a creature (MM p.310, p.315; PHB p.141)");
    }

    private static void TestGazeValueTable()
    {
        Assert(Mathf.Approximately(DND35.AI.Valuation.GazeValue.EffectWeight(AuraOf("basilisk")), 1f)
               && Mathf.Approximately(DND35.AI.Valuation.GazeValue.EffectWeight(AuraOf("bodak")), 1f)
               && Mathf.Approximately(DND35.AI.Valuation.GazeValue.EffectWeight(AuraOf("umber_hulk")), 0.5f)
               && Mathf.Approximately(DND35.AI.Valuation.GazeValue.EffectWeight(AuraOf("gauth")), 0.5f)
               && Mathf.Approximately(DND35.AI.Valuation.GazeValue.EffectWeight(AuraOf("chain_devil")), 0.2f),
            "The gaze effect weights: petrify and death 1, confusion and stun 0.5, the -2 on attacks 0.2 (DC2, DC3)");
        Assert(Mathf.Abs(DND35.AI.Valuation.GazeValue.FailChance(4, 13) - 0.4f) < 0.001f
               && Mathf.Abs(DND35.AI.Valuation.GazeValue.FailChance(20, 5) - 0.05f) < 0.001f
               && Mathf.Abs(DND35.AI.Valuation.GazeValue.FailChance(-5, 30) - 0.95f) < 0.001f
               && DND35.AI.Valuation.GazeValue.FailChance(null, 13) == 0f,
            "The fail chance: +4 against DC 13 fails 40%; a natural 20 saves and a natural 1 fails");
    }

    private static void TestStances()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        CharacterController bas = Gazer("GZ_Basilisk6", new Vector2Int(-40, -30), "basilisk");
        CharacterController looker = Create("GZ_Averter", new Vector2Int(-38, -30), CharacterTeam.Player);
        CharacterController plain = Create("GZ_Plain", new Vector2Int(-38, -28), CharacterTeam.Enemy);
        var all = new List<CharacterController> { bas, looker };

        Assert(GazeRules.GazerInSight(looker, all) && !GazeRules.GazerInSight(bas, new List<CharacterController> { bas, looker }),
            "A gazer in sight: the looker sees the basilisk; the basilisk sees no other gazer");

        string line = GazeRules.SetStance(looker, GazeStance.Averted, gm);
        Assert(looker.GazeStance == GazeStance.Averted && (line ?? "").Contains("averts its eyes") && !looker.HasCondition(CombatConditionType.Blinded),
            "Averting the eyes is a stance, not blindness", line);
        Assert(GazeRules.StanceMissChance(looker, bas) == 20 && GazeRules.StanceMissChance(looker, plain) == 0 && bas.GetMissChance(looker) >= 20,
            "Averted: the gazer has 20% concealment against its attacks, a creature with no gaze none",
            bas.GetMissChance(looker) + "%");

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 100 && (ctx ?? "").Contains(GazeRules.AvertDiceContext) ? 50
            : sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        bool affected = GazeRules.SaveAtTurnStart(looker, all, gm);
        Assert(!affected && marks.Count == 1 && marks[0].StartsWith(SpecialTrace.GazeAvert + ":GZ_Averter:") && marks[0].Contains("|averted|"),
            "An averting opponent rolls the 50% (MM p.310): on 50 it needs no save", string.Join(" / ", marks));

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 100 && (ctx ?? "").Contains(GazeRules.AvertDiceContext) ? 51
            : sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        affected = GazeRules.SaveAtTurnStart(looker, all, gm);
        Assert(!affected && marks.Count == 1 && marks[0].StartsWith(SpecialTrace.GazeSave + ":GZ_Averter:")
               && marks[0].Contains("|opponent, averted, did not avert|") && marks[0].Contains("|stance eyes averted|") && marks[0].EndsWith("|saved"),
            "On 51 the averting opponent saves as usual, its stance in the mark", string.Join(" / ", marks));

        line = GazeRules.SetStance(looker, GazeStance.Shut, gm);
        Assert(looker.GazeStance == GazeStance.Shut && looker.HasCondition(CombatConditionType.Blinded) && (line ?? "").Contains("shuts its eyes"),
            "Shut eyes: the creature is blinded (DR5, DMG p.300)", line);
        Assert(GazeRules.StanceMissChance(looker, bas) == 50 && bas.GetMissChance(looker) >= 50,
            "Shut: the gazer has total concealment, 50% (MM p.310)", bas.GetMissChance(looker) + "%");
        marks.Clear();
        GazeRules.Look look = GazeRules.LookingTest(looker, bas);
        Assert(!look.Looking && look.Reason.Contains("eyes shut") && !GazeRules.SaveAtTurnStart(looker, all, gm) && marks.Count == 0,
            "Shut eyes meet no gaze: no save, no mark", look.Reason);
        Assert(GazeRules.SetStance(looker, GazeStance.Shut, gm) == null, "The same stance again changes nothing");
        GazeRules.SetStance(looker, GazeStance.Normal, gm);
        Assert(looker.GazeStance == GazeStance.Normal && !looker.HasCondition(CombatConditionType.Blinded) && GazeRules.StanceMissChance(looker, bas) == 0,
            "Opening the eyes ends the blindness the stance imposed");

        CharacterController blinded = Create("GZ_BlindShut", new Vector2Int(-38, -26), CharacterTeam.Player);
        gm.ApplyCondition(blinded, CombatConditionType.Blinded, 10);
        GazeRules.SetStance(blinded, GazeStance.Shut, gm);
        GazeRules.SetStance(blinded, GazeStance.Normal, gm);
        Assert(blinded.HasCondition(CombatConditionType.Blinded), "Opening the eyes keeps a blindness from another source");

        GazeRules.SetStance(looker, GazeStance.Shut, gm);
        GazeRules.ClearStance(looker, gm);
        Assert(looker.GazeStance == GazeStance.Normal && !looker.HasCondition(CombatConditionType.Blinded), "ClearStance opens the eyes (a new encounter, a reused slot)");

        // The start gate (GazeStanceActionExecutor.StartGate, pure): the fight's creatures and whose turn it is passed in.
        Legality notMyTurn = GazeStanceActionExecutor.StartGate(looker, all, plain);
        Assert(!notMyTurn.Ok && notMyTurn.Bar == LegalityBar.Action,
            "With a gazer in sight, the stance is refused off the creature's own turn (DR5)", notMyTurn.ToString());
        Legality myTurn = GazeStanceActionExecutor.StartGate(looker, all, looker);
        Assert(myTurn.Ok, "With a gazer in sight, the stance is allowed on its own turn", myTurn.ToString());
        Legality noGazer = GazeStanceActionExecutor.StartGate(plain, new List<CharacterController> { plain, looker }, plain);
        Assert(!noGazer.Ok && noGazer.Bar == LegalityBar.Other, "With no gazer in sight, a creature looking normally has no stance to take", noGazer.ToString());
        Legality veil = GazeStanceActionExecutor.StartGate(bas, new List<CharacterController> { bas }, bas);
        Assert(veil.Ok, "A gazer may veil its eyes with no other gazer in sight (MM p.310)", veil.ToString());
        string veiled = GazeRules.SetStance(bas, GazeStance.Shut, gm);
        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => natural;
        Assert((veiled ?? "").Contains("veils its eyes") && bas.HasCondition(CombatConditionType.Blinded)
               && !GazeRules.SaveAtTurnStart(looker, all, gm) && marks.Count == 0,
            "A veiled gazer has no gaze: its foe makes no turn-start save; the veil blinds it (delegated RAW reading 2026-12-03)",
            veiled + " / " + string.Join(" / ", marks));
        GazeRules.SetStance(bas, GazeStance.Normal, gm);
        Assert(!bas.HasCondition(CombatConditionType.Blinded), "Lifting the veil ends its blindness");
    }

    /// <summary>
    /// DR38 of batch 17 (CRE-469): a stance holds for the round. A stricter one takes effect at once; a looser one waits for the
    /// creature's next turn start, so the stance that met one save cannot be dropped for the attacks after it.
    /// </summary>
    private static void TestStanceHoldsForTheRound()
    {
        GameManager gm = GameManager.Instance;
        CharacterController c = Create("GZ_Holder", new Vector2Int(-34, -40), CharacterTeam.Player);
        Assert(GazeRules.ChooseStance(c, GazeStance.Averted, gm) != null && c.GazeStance == GazeStance.Averted, "Averting, a stricter stance, takes effect at once");
        Assert(GazeRules.ChooseStance(c, GazeStance.Shut, gm) != null && c.GazeStance == GazeStance.Shut && c.HasCondition(CombatConditionType.Blinded), "So does shutting the eyes");
        string line = GazeRules.ChooseStance(c, GazeStance.Normal, gm);
        Assert(line != null && c.GazeStance == GazeStance.Shut && c.PendingGazeStance == GazeStance.Normal && c.HasCondition(CombatConditionType.Blinded),
            "Opening them waits: still shut, still blinded", line);
        Assert(GazeRules.ChooseStance(c, GazeStance.Normal, gm) == null && !GazeRules.IsStanceChange(c, GazeStance.Normal), "The same choice again changes nothing");
        Assert(GazeRules.ChooseStance(c, GazeStance.Averted, gm) != null && c.PendingGazeStance == GazeStance.Averted, "Another looser stance replaces the waiting one");
        Assert(GazeRules.ChooseStance(c, GazeStance.Shut, gm) != null && c.PendingGazeStance == null && c.GazeStance == GazeStance.Shut, "Choosing the held stance takes the choice back");
        Assert(GazeRules.ApplyPendingStance(c, gm) == null && c.GazeStance == GazeStance.Shut, "Then the next turn start changes nothing");
        GazeRules.ChooseStance(c, GazeStance.Normal, gm);
        Assert(GazeRules.ApplyPendingStance(c, gm) != null && c.GazeStance == GazeStance.Normal && c.PendingGazeStance == null && !c.HasCondition(CombatConditionType.Blinded),
            "At the next turn start the looser stance takes effect and the eyes open");
        GazeRules.ChooseStance(c, GazeStance.Averted, gm);
        GazeRules.ChooseStance(c, GazeStance.Normal, gm);
        GazeRules.ChooseStance(c, GazeStance.Shut, gm);
        Assert(c.GazeStance == GazeStance.Shut && c.PendingGazeStance == null, "A stricter stance drops a waiting looser one");
        GazeRules.ChooseStance(c, GazeStance.Normal, gm);
        GazeRules.ClearStance(c, gm);
        Assert(c.GazeStance == GazeStance.Normal && c.PendingGazeStance == null && !c.HasCondition(CombatConditionType.Blinded), "ClearStance also drops the waiting stance");
        Assert(GazeRules.TryParseGazeSwitch("Gaze-Off", out bool off) && off && GazeRules.TryParseGazeSwitch("gaze-on", out off) && !off && !GazeRules.TryParseGazeSwitch("shut", out _),
            "The gaze switch's variants parse");
    }

    /// <summary>DMG p.294 (CRE-470): a gazer turns its gaze off and on, its eyes open.</summary>
    private static void TestGazeSwitch()
    {
        GameManager gm = GameManager.Instance;
        CharacterController bas = Gazer("GZ_Switcher", new Vector2Int(-34, -44), "basilisk");
        CharacterController foe = Create("GZ_Switched", new Vector2Int(-32, -44), CharacterTeam.Player);
        Assert(GazeRules.LookingTest(foe, bas).Looking && GazeRules.ActiveGazeRefusal(bas, foe) == null, "The gaze is on: the foe looks into it");
        string line = GazeRules.SetGazeOff(bas, true);
        Assert(line != null && bas.GazeTurnedOff && !bas.HasCondition(CombatConditionType.Blinded) && bas.CanVisuallyPerceive(foe)
               && !GazeRules.LookingTest(foe, bas).Looking && GazeRules.ActiveGazeRefusal(bas, foe) != null,
            "Turned off: nobody saves, no active gaze, and the gazer still sees", line);
        Assert(GazeRules.GazerInSight(foe, new List<CharacterController> { bas, foe }), "Nothing shows that it is off: a creature may still avert its eyes");
        Assert(GazeRules.SetGazeOff(bas, true) == null, "Off twice changes nothing");
        GazeRules.ClearStance(bas, gm);
        Assert(!bas.GazeTurnedOff && GazeRules.LookingTest(foe, bas).Looking, "A new encounter finds the gaze on");
        Assert(GazeRules.SetGazeOff(foe, true) == null && !foe.GazeTurnedOff, "A creature with no gaze has none to turn off");
    }

    /// <summary>
    /// The stance is the authority for the blindness of shut eyes (batch 16 step 13 review; Blinded keeps one entry per
    /// creature, ConditionStackingRule.Refresh): another source's blindness runs for its own rounds while the eyes are shut
    /// and stays when they open; the shut eyes' blindness returns when another blindness ends or is cured while they are
    /// still shut; and the turn-start check puts it back if something swept it away.
    /// </summary>
    private static void TestShutEyesBlindnessAuthority()
    {
        GameManager gm = GameManager.Instance;
        CharacterController c = Create("GZ_ShutAuthority", new Vector2Int(-36, -30), CharacterTeam.Player);

        // Shut, then glitterdusted for 3 rounds, then opened: the glitterdust's rounds remain.
        GazeRules.SetStance(c, GazeStance.Shut, gm);
        gm.ApplyCondition(c, CombatConditionType.Blinded, 3, null, null, false, false, "Glitterdust");
        StatusEffect blind = c.Stats.ActiveConditions.FirstOrDefault(e => e.Type == CombatConditionType.Blinded);
        Assert(blind != null && blind.SourceName == "Glitterdust" && blind.RemainingRounds == 3
               && c.Stats.ActiveConditions.Count(e => e.Type == CombatConditionType.Blinded) == 1,
            "Shut, then glitterdusted: one blindness, the glitterdust's, for its 3 rounds", blind != null ? blind.SourceName + " " + blind.RemainingRounds : "none");
        GazeRules.SetStance(c, GazeStance.Normal, gm);
        blind = c.Stats.ActiveConditions.FirstOrDefault(e => e.Type == CombatConditionType.Blinded);
        Assert(blind != null && blind.SourceName == "Glitterdust" && blind.RemainingRounds == 3,
            "Opening the eyes leaves the glitterdust's blindness and its rounds", blind != null ? blind.SourceName + " " + blind.RemainingRounds : "none");
        gm.RemoveCondition(c, CombatConditionType.Blinded);

        // Blinded for 1 round, then shut: when that round ends, the shut eyes keep it blind.
        gm.ApplyCondition(c, CombatConditionType.Blinded, 1, null, null, false, false, "Color Spray");
        GazeRules.SetStance(c, GazeStance.Shut, gm);
        blind = c.Stats.ActiveConditions.FirstOrDefault(e => e.Type == CombatConditionType.Blinded);
        Assert(blind != null && blind.SourceName == "Color Spray", "Shut while blinded: the other source's blindness stands for it");
        c.TickConditionsDirect();
        c.TickConditionsDirect();
        blind = c.Stats.ActiveConditions.FirstOrDefault(e => e.Type == CombatConditionType.Blinded);
        Assert(c.GazeStance == GazeStance.Shut && blind != null && blind.SourceName == GazeRules.ShutEyesSource && blind.RemainingRounds < 0,
            "When the other blindness expires, the shut eyes' blindness follows, with no end (DR5)", blind != null ? blind.SourceName + " " + blind.RemainingRounds : "none");

        // Remove Blindness/Deafness while shut: the eyes are still shut.
        gm.RemoveCondition(c, CombatConditionType.Blinded);
        Assert(c.HasCondition(CombatConditionType.Blinded), "A cure of blindness does not open shut eyes: still blinded");

        // Something sweeps the entry away without the condition hook: the turn-start check puts it back.
        c.Stats.ActiveConditions.RemoveAll(e => e.Type == CombatConditionType.Blinded);
        bool put = GazeRules.EnsureShutEyesBlindness(c, gm);
        Assert(put && c.HasCondition(CombatConditionType.Blinded) && !GazeRules.EnsureShutEyesBlindness(c, gm),
            "EnsureShutEyesBlindness restores the shut eyes' blindness once, and does nothing while it holds");

        GazeRules.SetStance(c, GazeStance.Normal, gm);
        Assert(!c.HasCondition(CombatConditionType.Blinded), "Opening the eyes then ends it");
    }

    /// <summary>
    /// PHB p.50: no sneak attack on a creature with concealment; MM p.310: a gazer has concealment against a creature
    /// averting its eyes (batch 16 step 13 review). A flanking rogue's hit on a basilisk: no sneak attack while it averts,
    /// sneak attack while it looks normally.
    /// </summary>
    private static void TestAvertedRogueNoSneakAttack()
    {
        GameManager gm = GameManager.Instance;
        CharacterController bas = Gazer("GZ_BasiliskSneak", new Vector2Int(-26, -34), "basilisk");
        CharacterController rogue = Create("GZ_Rogue", new Vector2Int(-25, -34), CharacterTeam.Player, className: "Rogue");
        System.Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        try
        {
            // A natural 19 hits; the concealment d% of 100 does not miss.
            ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 ? 19 : sides == 100 ? 100 : natural;
            GazeRules.SetStance(rogue, GazeStance.Averted, gm);
            CombatResult averted = rogue.Attack(bas, true, 2, "Partner");
            Assert(averted != null && averted.Hit && !averted.SneakAttackApplied && averted.SneakAttackTriggerReason == "target has concealment (Averted eyes)",
                "An averting rogue flanking a basilisk deals no sneak attack (MM p.310, PHB p.50)",
                averted != null ? $"hit {averted.Hit}, sneak {averted.SneakAttackApplied} ({averted.SneakAttackTriggerReason})" : "no result");
            GazeRules.SetStance(rogue, GazeStance.Normal, gm);
            CombatResult looking = rogue.Attack(bas, true, 2, "Partner");
            Assert(looking != null && looking.Hit && looking.SneakAttackApplied,
                "Looking normally, the flanking rogue's hit is a sneak attack",
                looking != null ? $"hit {looking.Hit}, sneak {looking.SneakAttackApplied} ({looking.SneakAttackTriggerReason})" : "no result");
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
            GazeRules.ClearStance(rogue, gm);
        }
    }

    /// <summary>
    /// An invisible creature cannot use a gaze, not even on a viewer that sees it (DMG p.294, p.296; R18, CRE-471); one that an
    /// outline or an Invisibility Purge shows can.
    /// </summary>
    private static void TestInvisibleGazer()
    {
        CharacterController bas = Gazer("GZ_Unseen", new Vector2Int(-90, -30), "basilisk");
        CharacterController foe = Create("GZ_Seer", new Vector2Int(-88, -30), CharacterTeam.Player);
        foe.ApplySeeInvisibilityEffect(100, foe);
        bool Works() => GazeRules.LookingTest(foe, bas).Looking && GazeRules.ActiveGazeRefusal(bas, foe) == null && new ActiveGazeActionExecutor().CanStart(bas).Ok;
        bool Refused() => !GazeRules.LookingTest(foe, bas).Looking && GazeRules.ActiveGazeRefusal(bas, foe) != null && !new ActiveGazeActionExecutor().CanStart(bas).Ok;
        Assert(Works(), "A basilisk in plain view has its gaze");

        bas.ApplyInvisibilityEffect(100, bas);
        Assert(foe.CanVisuallyPerceive(bas) && Refused(), "Invisible, it has none, though the viewer sees the invisible", GazeRules.LookingTest(foe, bas).Reason);
        bas.ApplyGlitterdustEffect(10, foe, false);
        Assert(Works(), "Outlined by Glitterdust, it has it again", GazeRules.LookingTest(foe, bas).Reason);
        bas.ClearGlitterdustEffect();
        EffectService.RegisterEmanation(InvisibilityPurgeEffect.Create(foe, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.INVISIBILITY_PURGE), 50, 5));
        Assert(Works(), "So has it in an Invisibility Purge", GazeRules.LookingTest(foe, bas).Reason);
        EffectService.UnregisterEmanation(foe);
        bas.ClearInvisibilityEffect();

        var sphere = InvisibilitySphereEffect.Create(bas, bas, 50, 5);
        EffectService.RegisterEmanation(sphere);
        sphere.ApplyInitialAffectedCreatures(new List<CharacterController> { bas, foe });
        foe.ClearSeeInvisibilityEffect();
        Assert(foe.CanVisuallyPerceive(bas) && Refused(), "Nor against a fellow member of its Invisibility Sphere, who sees it", GazeRules.LookingTest(foe, bas).Reason);
        sphere.EndForAll("test");
        EffectService.UnregisterEmanation(bas);
        Assert(Works(), "The sphere over, it has its gaze");
    }

    private static void TestActiveGaze()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        CharacterController bas = Gazer("GZ_Basilisk7", new Vector2Int(-30, -30), "basilisk");
        CharacterController foe = Create("GZ_Target", new Vector2Int(-28, -30), CharacterTeam.Player);
        CharacterController far = Create("GZ_TargetFar", new Vector2Int(-30, -22), CharacterTeam.Player);
        CharacterController friend = Create("GZ_Friend", new Vector2Int(-31, -30), CharacterTeam.Enemy);

        Assert(GazeRules.ActiveGazeRefusal(bas, foe) == null, "An opponent within 30 ft. may be gazed at (MM p.310)");
        Assert(GazeRules.ActiveGazeRefusal(bas, far) != null && GazeRules.ActiveGazeRefusal(bas, far).Contains("beyond"),
            "An opponent beyond the gaze's range may not", GazeRules.ActiveGazeRefusal(bas, far));
        Assert(GazeRules.ActiveGazeRefusal(bas, friend) != null && GazeRules.ActiveGazeRefusal(bas, bas) != null && GazeRules.ActiveGazeRefusal(foe, bas) == "no gaze",
            "No active gaze at an ally, at itself, or by a creature with no gaze");
        // The gazer chooses its target (MM p.310): one it cannot see is no choice (batch 16 step 13 review).
        gm.ApplyCondition(bas, CombatConditionType.Blinded, 2, null, null, false, false, "Glitterdust");
        string blindRefusal = GazeRules.ActiveGazeRefusal(bas, foe);
        Legality blindBar = ActiveGazeActionExecutor.TargetRefusal(bas, foe);
        Assert(blindRefusal != null && blindRefusal.Contains("no gaze") && !blindBar.Ok && blindBar.Bar == LegalityBar.Target
               && !new ActiveGazeActionExecutor().CanStart(bas).Ok,
            "A blinded gazer has no active gaze (DMG p.302; DR39 of batch 17)", blindRefusal + " / " + blindBar);
        Assert(!GazeRules.LookingTest(foe, bas).Looking && GazeRules.LookingTest(foe, bas).Reason.Contains("no gaze")
               && !GazeRules.GazerInSight(foe, new List<CharacterController> { bas, foe }),
            "Nor a passive one: nobody saves against it, and it asks for no stance", GazeRules.LookingTest(foe, bas).Reason);
        gm.RemoveCondition(bas, CombatConditionType.Blinded);
        Assert(GazeRules.ActiveGazeRefusal(bas, foe) == null, "Seeing again, it may gaze at the foe");

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        bool affected = GazeRules.ActiveGaze(bas, foe, gm);
        Assert(!affected && marks.Count == 1 && marks[0].StartsWith(SpecialTrace.GazeSave + ":GZ_Target:") && marks[0].Contains("|active") && marks[0].EndsWith("|saved"),
            "An active gaze: the target saves now, marked active", string.Join(" / ", marks));

        GazeRules.SetStance(foe, GazeStance.Shut, gm);
        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        affected = GazeRules.ActiveGaze(bas, foe, gm);
        Assert(!affected && !foe.HasCondition(CombatConditionType.Petrified) && !marks.Any(m => m.StartsWith(SpecialTrace.GazeSave + ":")),
            "Shut eyes avoid an active gaze too: no save (MM p.310)", string.Join(" / ", marks));
        GazeRules.SetStance(foe, GazeStance.Normal, gm);

        GazeRules.SetStance(bas, GazeStance.Shut, gm);
        Legality shutGazer = new ActiveGazeActionExecutor().CanStart(bas);
        Assert(!shutGazer.Ok && GazeRules.ActiveGazeRefusal(bas, foe) == "its eyes are shut" && !GazeRules.LookingTest(foe, bas).Looking,
            "A gazer with its eyes shut has no gaze, active or passive", shutGazer.ToString());
        GazeRules.SetStance(bas, GazeStance.Normal, gm);
        Assert(new ActiveGazeActionExecutor().CanStart(bas).Ok && !new ActiveGazeActionExecutor().CanStart(foe).Ok,
            "The active gaze can start for the gazer with its standard action, not for a creature with no gaze");

        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 1 : natural;
        affected = GazeRules.ActiveGaze(bas, foe, gm);
        Assert(affected && foe.HasCondition(CombatConditionType.Petrified) && marks.Count == 1 && marks[0].Contains("|active") && marks[0].EndsWith("|failed"),
            "A failed save against the active gaze turns the target to stone (MM p.24)", string.Join(" / ", marks));
    }

    private static void TestGazeValues()
    {
        GameManager gm = GameManager.Instance;
        CharacterController bas = Gazer("GZ_Basilisk8", new Vector2Int(-20, -30), "basilisk");
        CharacterController foe = Create("GZ_Valued", new Vector2Int(-18, -30), CharacterTeam.Player);
        CharacterController kin = Gazer("GZ_Kin", new Vector2Int(-18, -28), "basilisk", CharacterTeam.Player);

        float open = DND35.AI.Valuation.GazeValue.ActiveValue(bas, foe);
        Assert(open > 0f, "The active gaze is worth something against a looking foe", open.ToString("0.00"));
        GazeRules.SetStance(foe, GazeStance.Averted, gm);
        float averted = DND35.AI.Valuation.GazeValue.ActiveValue(bas, foe);
        Assert(Mathf.Abs(averted - open * 0.5f) < 0.01f, "Against an averting foe it is worth half (50% to need no save)", averted.ToString("0.00"));
        GazeRules.SetStance(foe, GazeStance.Shut, gm);
        Assert(DND35.AI.Valuation.GazeValue.ActiveValue(bas, foe) == 0f, "Against shut eyes it is worth nothing");
        GazeRules.SetStance(foe, GazeStance.Normal, gm);
        Assert(DND35.AI.Valuation.GazeValue.ActiveValue(bas, kin) == 0f && DND35.AI.Valuation.GazeValue.SelfLossPerSave(kin, bas) == 0f,
            "Its own kind is immune: no value, no loss");
        float loss = DND35.AI.Valuation.GazeValue.SelfLossPerSave(foe, bas);
        Assert(loss > 0f && loss <= foe.Stats.CurrentHP, "One save against a petrifying gaze costs the looker part of its hit points (DC3)", loss.ToString("0.00"));

        // What the passive gaze costs a creature near it (the choice to turn it off, batch 17 step 3): nothing one that cannot meet it.
        float passive = DND35.AI.Valuation.GazeValue.PassiveValue(bas, foe);
        Assert(passive > 0f && Mathf.Abs(passive - loss) < 0.01f, "The passive gaze costs a looker its expected loss of one save", passive.ToString("0.00"));
        foe.ApplyCondition(CombatConditionType.Blinded, 3, "Test");
        float blinded = DND35.AI.Valuation.GazeValue.PassiveValue(bas, foe);
        foe.RemoveCondition(CombatConditionType.Blinded);
        GazeRules.SetStance(foe, GazeStance.Shut, gm);
        float shut = DND35.AI.Valuation.GazeValue.PassiveValue(bas, foe);
        GazeRules.SetStance(foe, GazeStance.Normal, gm);
        Assert(blinded == 0f && shut == 0f && DND35.AI.Valuation.GazeValue.PassiveValue(bas, kin) == 0f,
            "It costs a blinded creature, one with its eyes shut and its own kind nothing", $"{blinded:0.00}, {shut:0.00}");
    }

    /// <summary>Whether the AI values a gaze that <paramref name="looker"/> does not meet at nothing: turned on it, kept from it, and as the looker's own loss.</summary>
    private static bool Unmet(CharacterController gazer, CharacterController looker)
        => DND35.AI.Valuation.GazeValue.ActiveValue(gazer, looker) == 0f && DND35.AI.Valuation.GazeValue.PassiveValue(gazer, looker) == 0f
           && DND35.AI.Valuation.GazeValue.SelfLossPerSave(looker, gazer) == 0f;

    private static string Values(CharacterController gazer, CharacterController looker)
        => $"{DND35.AI.Valuation.GazeValue.ActiveValue(gazer, looker):0.00}, {DND35.AI.Valuation.GazeValue.PassiveValue(gazer, looker):0.00}, {DND35.AI.Valuation.GazeValue.SelfLossPerSave(looker, gazer):0.00}";

    /// <summary>
    /// DMG p.294 (batch 17 step 4, CRE-468, DR41): a gazer that fog or magical darkness conceals is met without a save 20% of the
    /// time, by a d% of its own before the one for averted eyes; one that fog or sleet hides is not met at all. Blur gives no
    /// such chance.
    /// </summary>
    private static void TestGazeThroughFogAndDarkness()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + detail);
        CharacterController bas = Gazer("GZ_Fogged", new Vector2Int(-60, -60), "basilisk");
        CharacterController looker = Create("GZ_FogLooker", new Vector2Int(-59, -60), CharacterTeam.Player);
        var all = new List<CharacterController> { bas, looker };
        int d100 = 0;
        string rolled = string.Empty;
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
        {
            if (sides == 100)
                rolled += (ctx ?? "").Contains(GazeRules.ObscuredDiceContext) ? "o" : (ctx ?? "").Contains(GazeRules.AvertDiceContext) ? "a" : "?";
            return sides == 100 ? d100 : sides == 20 && (ctx ?? "").Contains(GazeRules.SaveDiceContext) ? 20 : natural;
        };
        string Meet(int d)
        {
            marks.Clear();
            rolled = string.Empty;
            d100 = d;
            GazeRules.SaveAtTurnStart(looker, all, gm);
            return string.Join(",", marks.Select(m => m.Substring(0, m.IndexOf(':')))) + " " + rolled;
        }

        float open = DND35.AI.Valuation.GazeValue.ActiveValue(bas, looker), openLoss = DND35.AI.Valuation.GazeValue.SelfLossPerSave(looker, bas);
        Assert(Meet(1) == SpecialTrace.GazeSave + " ", "In the clear: a save, no d%", Meet(1));
        foreach (System.Type type in new[] { typeof(ObscuringMistAreaEffect), typeof(DarknessAreaEffect), typeof(SleetStormAreaEffect) })
        {
            var zone = (PersistentAreaEffect)new GameObject("GazeRulesTests_" + type.Name).AddComponent(type);
            try
            {
                for (int x = -64; x <= -56; x++)
                    for (int y = -64; y <= -56; y++)
                        zone.AffectedCells.Add(new Vector2Int(x, y));
                AreaEffectManager.Instance.RegisterAreaEffect(zone);
                DarknessAreaEffect.InvalidateVisionCache();
                looker.GridPosition = new Vector2Int(-59, -60);
                string near20 = Meet(20), near21 = Meet(21);
                if (type == typeof(SleetStormAreaEffect))
                {
                    Assert(near20 == " " && GazeRules.LookingTest(looker, bas).Reason == "cannot see the gazer", "Sleet: a neighbour's gaze is not met, and nothing is rolled (DR41)", near20);
                    Assert(Unmet(bas, looker), "Sleet: the AI counts nothing for a gaze that is not met", Values(bas, looker));
                    continue;
                }
                Assert(near20 == SpecialTrace.GazeObscured + " o" && near21 == SpecialTrace.GazeSave + " o", zone.EffectName + ": 20 needs no save, 21 does", near20 + " / " + near21);
                float value = DND35.AI.Valuation.GazeValue.ActiveValue(bas, looker), loss = DND35.AI.Valuation.GazeValue.SelfLossPerSave(looker, bas);
                Assert(Mathf.Abs(value - open * 0.8f) < 0.01f && Mathf.Abs(loss - openLoss * 0.8f) < 0.01f, zone.EffectName + ": the AI counts a fifth less, for the gazer and for the looker",
                    value.ToString("0.00") + " of " + open.ToString("0.00"));
                GazeRules.SetStance(looker, GazeStance.Averted, gm);
                string averted = Meet(50);
                looker.GazeStance = GazeStance.Normal;
                Assert(averted == SpecialTrace.GazeAvert + " oa", zone.EffectName + ": averted eyes roll their own d% after it", averted);
                looker.GridPosition = new Vector2Int(-57, -60);
                string far = Meet(20);
                Assert(far == (type == typeof(DarknessAreaEffect) ? SpecialTrace.GazeObscured + " o" : " "),
                    zone.EffectName + ", 15 ft off: " + (type == typeof(DarknessAreaEffect) ? "still seen, the same chance" : "the gazer is not seen, nothing is rolled (DR41)"), far);
                if (type != typeof(DarknessAreaEffect))
                    Assert(Unmet(bas, looker), zone.EffectName + ", 15 ft off: the AI counts nothing for a gaze that is not met, a friend's save included", Values(bas, looker));
            }
            finally
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
                DarknessAreaEffect.InvalidateVisionCache();
            }
        }
        looker.GridPosition = new Vector2Int(-59, -60);
        // Light (batch 17 step 5): a gazer in dim light is as hard to catch, not for eyes that the light is enough for; in the
        // dark a creature without darkvision meets no gaze, and a gazer without it has none.
        CharacterController dwarf = Create("GZ_DimDwarf", new Vector2Int(-59, -60), CharacterTeam.Player);
        dwarf.Stats.Race = RaceDatabase.GetRace("Dwarf");
        Assert(SenseRules.Of(bas).DarkvisionFeet == 0, "Fixture: this gazer has no darkvision");
        CharacterController[] both = { looker, dwarf };
        string MeetBoth(int d) => string.Join(" / ", both.Select(l => { looker = l; return Meet(d); }));
        Tests.Utilities.TestHelpers.InLight(LightLevel.Shadowy, () =>
        {
            string at20 = MeetBoth(20);
            Assert(at20 == SpecialTrace.GazeObscured + " o / " + SpecialTrace.GazeSave + " ", "Dim light: 20 needs no save, a dwarf's darkvision makes the gaze as plain as ever (DMG p.294)", at20);
            string at21 = MeetBoth(21);
            Assert(at21 == SpecialTrace.GazeSave + " o / " + SpecialTrace.GazeSave + " ", "Dim light: 21 saves", at21);
            looker = both[0];
            float dim = DND35.AI.Valuation.GazeValue.ActiveValue(bas, looker);
            Assert(Mathf.Abs(dim - open * 0.8f) < 0.01f, "Dim light: the AI counts a fifth less", dim.ToString("0.00") + " of " + open.ToString("0.00"));
        });
        Tests.Utilities.TestHelpers.InLight(LightLevel.Dark, () =>
        {
            string dark = MeetBoth(1);
            Assert(dark == "  /  ", "Dark: a human sees no gazer, and the gazer does not see the dwarf that sees it (DMG p.302)", dark);
            Assert(GazeRules.LookingTest(dwarf, bas).Reason.StartsWith("the gazer cannot see it in the dark"), "The dwarf's reason", GazeRules.LookingTest(dwarf, bas).Reason);
            foreach (CharacterController l in both)
                Assert(Unmet(bas, l), "Dark: the AI counts nothing for it", Values(bas, l));
        });
        Tests.Utilities.TestHelpers.InLight(LightLevel.Dark, () =>
        {
            string lit = MeetBoth(1);
            Assert(lit == SpecialTrace.GazeSave + "  / " + SpecialTrace.GazeSave + " ", "A light on them all: both meet it", lit);
        }, new LightSource("Torch", 20, 40).LyingAt(new Vector2Int(-60, -60)));
        looker = both[0];
        dwarf.GridPosition = new Vector2Int(-40, -40);
        StatusEffectManager effects = bas.StatusEffectManager ?? bas.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(bas.Stats);
        effects.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.BLUR).Clone(), "Test", 5);
        Assert(bas.GetConcealmentMissChance(looker) == 20 && Meet(1) == SpecialTrace.GazeSave + " ", "A blurred gazer is met as ever: the chance is for poor visibility", Meet(1));
    }
}
}
