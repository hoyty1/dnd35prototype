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
        Assert(n != null && n.IsGaze, "The spirit naga's charming gaze is a gaze (its charm is step 19, CRE-076)", Describe(n));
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
            Assert(!a.IsGaze, id + "'s " + a.Name + " is a turn-start aura, not a gaze", Describe(a));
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

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, string creatureType = "Humanoid", int con = 12, string kind = null)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, 3, "Fighter", 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 18);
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
}
}
