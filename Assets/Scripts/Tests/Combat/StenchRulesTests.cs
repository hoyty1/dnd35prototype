using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Batch 16 step 14 (docs/designs/mm_specials_batch16.md R8, DR6; CRE-031): the stench rule (MM p.119, p.247,
/// <see cref="StenchRules"/>) and the grapple blood drain (MM p.251, p.253, <see cref="BloodDrainRules"/>).
/// - data (edit and Play mode): the ghast's stench (10 ft., Fortitude DC 15, sickened 1d6+4 minutes), the troglodyte's
///   (30 ft., Fortitude DC 13, sickened 10 rounds, own kind exempt), both living-only poison effects; the nightmare has no
///   stench (its smoke is not one, CRE-327); Clone and the skeleton and zombie templates; the durations; the blood drains
///   of the vampire and the vampire spawn (on a pin, 1d4 Constitution drain, 5 temporary hit points) and the gibbering
///   mouther's (not on a pin, Constitution damage);
/// - Play only (a scene GameManager): the immunities (not living, own kind, poison immunity, neutralize poison, no
///   Constitution score, the 24-hour ledger, already sickened by this bearer; a living ally of the bearer saves), the
///   range, SaveAtBearerTurnStart with forced dice (a failure sickens for the rolled duration with the bearer as the
///   source; a success records the immunity; every save marked; the bearer never saves), neutralize poison's removal,
///   and BloodDrainRules.ApplyOnPin (the drain, the temporary hit points that do not stack, no drain on an undead
///   victim or by a creature without a pin drain).
/// </summary>
public static class StenchRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== STENCH RULES TESTS (batch 16 step 14) ==========");
        NPCDatabase.Init();

        TestStenchData();
        TestCloneAndTemplates();
        TestDurations();
        TestBloodDrainData();

        if (Application.isPlaying && GameManager.Instance != null)
        {
            System.Func<int, string, int, int> savedFilter = ScenarioHooks.RollFilter;
            System.Action<string, CharacterController, string> savedSpecial = ScenarioHooks.Special;
            try
            {
                TestImmunities();
                TestSaveDc();
                TestLedgerAcrossBearersAndSources();
                TestSaveAtBearerTurnStart();
                TestNeutralizePoisonRemoves();
                TestBloodDrainOnPin();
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

    private static string Describe(StenchDefinition s)
        => s == null ? "none"
            : s.Name + "|" + s.Save + "|" + s.SaveDC + "|" + s.RangeFeet + "|" + s.Condition + "|" + s.DurationDiceCount + "d" + s.DurationDieSides
              + "+" + s.DurationBonus + "x" + s.RoundsPerUnit + "|living=" + s.LivingOnly + "|ownKind=" + s.OwnKindExempt + "|poison=" + s.PoisonEffect;

    private static string Describe(BloodDrainDefinition d)
        => d == null ? "none"
            : d.AbilityType + "|1d" + d.AbilityDrainDice + "|" + d.AbilityDrainAmount + "|pin=" + d.OnPin + "|temp=" + d.TempHitPoints + "|damage=" + d.IsAbilityDamage;

    // ── Data ─────────────────────────────────────────────────────────────────────────────────────────

    private static void TestStenchData()
    {
        StenchDefinition g = NPCDatabase.Get("ghast")?.Stench;
        Assert(g != null && g.Save == SavingThrowType.Fortitude && g.SaveDC == 15 && g.RangeFeet == 10 && g.Condition == CombatConditionType.Sickened
               && g.DurationDiceCount == 1 && g.DurationDieSides == 6 && g.DurationBonus == 4 && g.RoundsPerUnit == 10
               && g.LivingOnly && !g.OwnKindExempt && g.PoisonEffect,
            "The ghast's stench: living creatures within 10 ft., Fortitude DC 15 or sickened 1d6+4 minutes, a poison effect (MM p.119)", Describe(g));
        StenchDefinition t = NPCDatabase.Get("troglodyte")?.Stench;
        Assert(t != null && t.Save == SavingThrowType.Fortitude && t.SaveDC == 13 && t.RangeFeet == 30 && t.Condition == CombatConditionType.Sickened
               && t.DurationDiceCount == 0 && t.DurationBonus == 10 && t.RoundsPerUnit == 1 && t.LivingOnly && t.OwnKindExempt && t.PoisonEffect,
            "The troglodyte's stench: living creatures but troglodytes within 30 ft., Fortitude DC 13 or sickened 10 rounds (MM p.247)", Describe(t));
        NPCDefinition n = NPCDatabase.Get("nightmare");
        Assert(n != null && n.Stench == null, "The nightmare has no stench: its smoke is a cone, not a stench (MM p.194; CRE-327)", n != null ? Describe(n.Stench) : "no nightmare");
        int bearers = NPCDatabase.AllNPCs.Count(d => d != null && d.Stench != null);
        Assert(bearers >= 2, "At least the ghast and the troglodyte bear a stench", bearers.ToString());
    }

    private static void TestCloneAndTemplates()
    {
        NPCDefinition ghast = NPCDatabase.Get("ghast");
        NPCDefinition clone = ghast?.Clone();
        Assert(clone != null && clone.Stench != null && !ReferenceEquals(clone.Stench, ghast.Stench) && clone.Stench.SaveDC == 15,
            "Clone copies the stench into a new definition (CRE-023)");
        if (clone != null && clone.Stench != null)
        {
            clone.Stench.SaveDC = 99;
            Assert(ghast.Stench.SaveDC == 15, "Changing the clone's stench leaves the template alone (CRE-023)");
        }
        NPCDefinition vampire = NPCDatabase.Get("vampire");
        NPCDefinition vclone = vampire?.Clone();
        Assert(vclone != null && vclone.BloodDrain != null && !ReferenceEquals(vclone.BloodDrain, vampire.BloodDrain) && vclone.BloodDrain.OnPin,
            "Clone copies the blood drain into a new definition (CRE-023)");

        NPCDefinition trog = NPCDatabase.Get("troglodyte");
        NPCDefinition skel = trog != null ? SkeletonTemplate.Apply(trog) : null;
        NPCDefinition zombie = trog != null ? ZombieTemplate.Apply(trog) : null;
        Assert(skel != null && skel.Stench == null && zombie != null && zombie.Stench == null && trog.Stench != null,
            "A troglodyte skeleton or zombie has no stench (MM p.226, p.266: no special attacks); the template keeps its own");
    }

    private static void TestDurations()
    {
        StenchDefinition g = NPCDatabase.Get("ghast")?.Stench;
        bool inRange = true;
        var seen = new HashSet<int>();
        for (int i = 0; i < 60 && g != null; i++)
        {
            int r = StenchRules.RollDurationRounds(g);
            seen.Add(r);
            if (r < 50 || r > 100 || r % 10 != 0)
                inRange = false;
        }
        Assert(g != null && inRange, "The ghast's 1d6+4 minutes are 50 to 100 rounds, whole minutes (DR6: 10 rounds a minute)", string.Join(",", seen.OrderBy(x => x)));
        StenchDefinition t = NPCDatabase.Get("troglodyte")?.Stench;
        Assert(t != null && StenchRules.RollDurationRounds(t) == 10, "The troglodyte's stench lasts 10 rounds");
        Assert(StenchRules.RollDurationRounds(null) == 0 && StenchRules.RangeSquares(g) == 2 && StenchRules.RangeSquares(t) == 6,
            "No stench, no duration; 10 ft. is 2 squares and 30 ft. 6");
    }

    private static void TestBloodDrainData()
    {
        BloodDrainDefinition v = NPCDatabase.Get("vampire")?.BloodDrain;
        Assert(v != null && v.OnPin && v.AbilityDrainDice == 4 && BloodDrainRules.AbilityOf(v) == AbilityType.CON && v.TempHitPoints == 5 && !v.IsAbilityDamage,
            "The vampire drains 1d4 Constitution from a victim it pins and gains 5 temporary hit points (MM p.251)", Describe(v));
        BloodDrainDefinition s = NPCDatabase.Get("vampire_spawn")?.BloodDrain;
        Assert(s != null && s.OnPin && s.AbilityDrainDice == 4 && BloodDrainRules.AbilityOf(s) == AbilityType.CON && s.TempHitPoints == 5 && !s.IsAbilityDamage,
            "The vampire spawn drains 1d4 Constitution from a victim it pins and gains 5 temporary hit points (MM p.253)", Describe(s));
        BloodDrainDefinition m = NPCDatabase.Get("gibbering_mouther")?.BloodDrain;
        Assert(m != null && !m.OnPin && m.IsAbilityDamage && m.AbilityDrainDice == 4,
            "The gibbering mouther's blood drain is Constitution damage to a swallowed opponent, not a pin (MM p.126; CRE-328)", Describe(m));
        Assert(BloodDrainRules.AbilityOf(new BloodDrainDefinition { AbilityType = "Strength" }) == AbilityType.STR
               && BloodDrainRules.AbilityOf(new BloodDrainDefinition { AbilityType = "nonsense" }) == AbilityType.None,
            "The drained ability is read from the definition's name");
    }

    // ── Play: controllers ───────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, string creatureType = "Humanoid", string kind = null, int con = 12)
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

    private static CharacterController Bearer(string name, Vector2Int pos, string npcId, string creatureType)
    {
        CharacterController b = Create(name, pos, CharacterTeam.Enemy, creatureType, npcId);
        b.ConfigureStench(NPCDatabase.Get(npcId)?.Stench);
        return b;
    }

    private static void TestImmunities()
    {
        GameManager gm = GameManager.Instance;
        CharacterController trog = Bearer("ST_Trog", new Vector2Int(-60, -60), "troglodyte", "Humanoid");
        StenchDefinition stench = trog.GetStenchDefinition();
        Assert(trog.HasStenchAura && stench != null && stench.SaveDC == 13, "ConfigureStench stores the troglodyte's stench");
        Assert(!ReferenceEquals(stench, NPCDatabase.Get("troglodyte").Stench), "The controller keeps a copy, not the template (CRE-023)");

        CharacterController fighter = Create("ST_Fighter", new Vector2Int(-58, -60), CharacterTeam.Player);
        CharacterController ally = Create("ST_LizardAlly", new Vector2Int(-59, -60), CharacterTeam.Enemy, "Animal");
        CharacterController kin = Create("ST_Kin", new Vector2Int(-60, -59), CharacterTeam.Enemy, "Humanoid", "troglodyte");
        CharacterController zombie = Create("ST_Zombie", new Vector2Int(-61, -60), CharacterTeam.Player, "Undead");
        CharacterController golem = Create("ST_Golem", new Vector2Int(-61, -61), CharacterTeam.Player, "Construct");
        CharacterController poisonProof = Create("ST_PoisonProof", new Vector2Int(-59, -61), CharacterTeam.Player);
        poisonProof.Stats.Immunities = new CreatureImmunities { immuneToPoison = true };
        CharacterController neutralized = Create("ST_Neutralized", new Vector2Int(-58, -61), CharacterTeam.Player);
        neutralized.Stats.NeutralizePoisonImmunityActive = true;
        CharacterController noCon = Create("ST_NoCon", new Vector2Int(-58, -59), CharacterTeam.Player, "Aberration", null, CharacterStats.NO_SCORE);
        CharacterController far = Create("ST_Far", new Vector2Int(-53, -60), CharacterTeam.Player);
        CharacterController edge = Create("ST_Edge", new Vector2Int(-54, -60), CharacterTeam.Player);

        Assert(StenchRules.Immunity(fighter, trog, stench) == null, "A living opponent within range saves");
        Assert(StenchRules.Immunity(ally, trog, stench) == null, "A living ally of the bearer saves too (MM p.247: all living creatures)");
        Assert(StenchRules.Immunity(trog, trog, stench) != null, "The bearer is not affected by its own stench");
        Assert((StenchRules.Immunity(kin, trog, stench) ?? "").Contains("own kind"), "Another troglodyte is unaffected (MM p.247)", StenchRules.Immunity(kin, trog, stench));
        Assert((StenchRules.Immunity(zombie, trog, stench) ?? "").Contains("not a living") && (StenchRules.Immunity(golem, trog, stench) ?? "").Contains("not a living"),
            "Undead and constructs are not living: unaffected");
        Assert((StenchRules.Immunity(poisonProof, trog, stench) ?? "").Contains("poison"), "A creature immune to poison is unaffected (MM p.247)");
        Assert((StenchRules.Immunity(neutralized, trog, stench) ?? "").Contains("poison"), "Neutralize poison's immunity keeps the stench off");
        Assert((StenchRules.Immunity(noCon, trog, stench) ?? "").Contains("Constitution"), "No Constitution score: no Fortitude effect (MM p.312)", StenchRules.Immunity(noCon, trog, stench));
        Assert(StenchRules.InRange(trog, edge, stench) && !StenchRules.InRange(trog, far, stench), "30 ft. is in the troglodyte's range, 35 ft. is not");

        AIService.GrantAuraSaveImmunity(fighter, trog, StenchRules.LedgerName);
        Assert((StenchRules.Immunity(fighter, trog, stench) ?? "").Contains("24 hours"), "A creature that saved is immune to this bearer's stench for 24 hours");
        CharacterController trog2 = Bearer("ST_Trog2", new Vector2Int(-57, -61), "troglodyte", "Humanoid");
        Assert(StenchRules.Immunity(fighter, trog2, trog2.GetStenchDefinition()) == null, "The immunity is to that one bearer: another troglodyte's stench still works");
        AIService.ForgetAuraSaveImmunities(trog);
        Assert(StenchRules.Immunity(fighter, trog, stench) == null, "ForgetAuraSaveImmunities drops the stench immunity with the aura ones (CRE-046)");

        System.Func<int, string, int, int> savedFilter = ScenarioHooks.RollFilter;
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 1 : natural;
        StenchRules.SaveAtBearerTurnStart(trog, new List<CharacterController> { trog, ally }, gm);
        ScenarioHooks.RollFilter = savedFilter;
        int round = Mathf.Max(0, gm.CurrentRound);
        Assert(ally.HasCondition(CombatConditionType.Sickened) && (StenchRules.Immunity(ally, trog, stench, round) ?? "").Contains("already"),
            "A creature still sickened by this bearer's stench makes no new save");
        Assert(StenchRules.Immunity(ally, trog2, trog2.GetStenchDefinition(), round) == null,
            "Sickened by one troglodyte, it still saves against another's");
        Assert(StenchRules.Immunity(ally, trog, stench) == null, "A negative round skips the still-sickened test (a pure check)");
        StenchRules.Forget(ally);
        Assert(StenchRules.Immunity(ally, trog, stench, round) == null, "Forget drops the creature's stench records (CRE-046)");
        gm.RemoveCondition(ally, CombatConditionType.Sickened);
    }

    /// <summary>The DC is 10 + half the bearer's racial Hit Dice + the entry's ability modifier (MM p.7, p.119, p.247).</summary>
    private static void TestSaveDc()
    {
        StenchDefinition trogStench = NPCDatabase.Get("troglodyte")?.Stench;
        StenchDefinition ghastStench = NPCDatabase.Get("ghast")?.Stench;
        Assert(trogStench != null && trogStench.DcAbility == AbilityType.CON && ghastStench != null && ghastStench.DcAbility == AbilityType.CHA,
            "The troglodyte's DC is Constitution-based, the ghast's Charisma-based (MM p.247, p.119)");

        CharacterController trog = Bearer("ST_DcTrog", new Vector2Int(-70, -70), "troglodyte", "Humanoid");
        trog.Stats.RacialHitDice = 2;
        trog.Stats.CON = 14;
        Assert(StenchRules.SaveDC(trog, trog.GetStenchDefinition()) == 13, "A troglodyte (2 racial HD, Con 14): DC 13, the printed DC",
            StenchRules.SaveDC(trog, trog.GetStenchDefinition()).ToString());
        trog.Stats.CON = 18;
        Assert(StenchRules.SaveDC(trog, trog.GetStenchDefinition()) == 15, "A troglodyte cleric with Con 18 (2 racial HD): DC 10 + 1 + 4 = 15",
            StenchRules.SaveDC(trog, trog.GetStenchDefinition()).ToString());

        CharacterController ghast = Bearer("ST_DcGhast", new Vector2Int(-72, -70), "ghast", "Undead");
        ghast.Stats.RacialHitDice = 4;
        ghast.Stats.CHA = 16;
        Assert(StenchRules.SaveDC(ghast, ghast.GetStenchDefinition()) == 15, "A ghast (4 racial HD, Cha 16): DC 15, the printed DC",
            StenchRules.SaveDC(ghast, ghast.GetStenchDefinition()).ToString());

        CharacterController noCon = Bearer("ST_DcNoCon", new Vector2Int(-74, -70), "troglodyte", "Humanoid");
        noCon.Stats.CON = CharacterStats.NO_SCORE;
        Assert(StenchRules.SaveDC(noCon, noCon.GetStenchDefinition()) == 13, "A bearer without the DC's ability score keeps the printed DC");
    }

    /// <summary>
    /// Several bearers and another sickness: the still-sickened test is per bearer (a second bearer's failure does not make
    /// the first one's victim save again), and neutralize poison ends only the stench's sickness.
    /// </summary>
    private static void TestLedgerAcrossBearersAndSources()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 1 : natural;

        CharacterController t1 = Bearer("ST_LT1", new Vector2Int(-80, -80), "troglodyte", "Humanoid");
        CharacterController t2 = Bearer("ST_LT2", new Vector2Int(-80, -78), "troglodyte", "Humanoid");
        CharacterController victim = Create("ST_LVictim", new Vector2Int(-79, -79), CharacterTeam.Player);
        var all = new List<CharacterController> { t1, t2, victim };
        StenchRules.SaveAtBearerTurnStart(t1, all, gm);
        StenchRules.SaveAtBearerTurnStart(t2, all, gm);
        int afterBoth = marks.Count;
        StenchRules.SaveAtBearerTurnStart(t1, all, gm);
        StenchRules.SaveAtBearerTurnStart(t2, all, gm);
        Assert(afterBoth == 2 && marks.Count == 2 && victim.HasCondition(CombatConditionType.Sickened),
            "Two troglodytes: the victim fails against each once; at their next turns it makes no save against either (the second failure relabelled the condition)",
            string.Join(" / ", marks));

        // (b) A Ghoul Touch sickness applied over the stench's: neutralize poison ends the stench's part, the other stays.
        CharacterController ghast = Bearer("ST_LGhast", new Vector2Int(-90, -80), "ghast", "Undead");
        CharacterController b = Create("ST_LB", new Vector2Int(-89, -80), CharacterTeam.Player);
        StenchRules.SaveAtBearerTurnStart(ghast, new List<CharacterController> { ghast, b }, gm);
        gm.ApplyCondition(b, CombatConditionType.Sickened, 5, sourceCategory: "Spell", sourceId: "ghoul_touch");
        marks.Clear();
        StenchRules.SaveAtBearerTurnStart(ghast, new List<CharacterController> { ghast, b }, gm);
        Assert(marks.Count == 0, "Relabelled by a Ghoul Touch, the ghast's victim still makes no new save against the ghast", string.Join(" / ", marks));
        Assert(StenchRules.RemoveStenchSickness(b, gm) && b.HasCondition(CombatConditionType.Sickened),
            "Neutralize poison ends the stench's sickness but the Ghoul Touch sickness stays (PHB p.236)");

        // (c) A stench failure over a Ghoul Touch sickness: neutralize poison puts the Ghoul Touch sickness back for its rounds.
        CharacterController c = Create("ST_LC", new Vector2Int(-91, -79), CharacterTeam.Player);
        gm.ApplyCondition(c, CombatConditionType.Sickened, 5, sourceCategory: "Spell", sourceId: "ghoul_touch");
        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 1
            : sides == 6 && (ctx ?? "").Contains(StenchRules.DurationDiceContext) ? 3 : natural;
        StenchRules.SaveAtBearerTurnStart(ghast, new List<CharacterController> { ghast, c }, gm);
        ConditionService.ActiveCondition before = gm.GetActiveConditions(c).FirstOrDefault(x => x.Type == CombatConditionType.Sickened);
        bool removed = StenchRules.RemoveStenchSickness(c, gm);
        ConditionService.ActiveCondition after = gm.GetActiveConditions(c).FirstOrDefault(x => x.Type == CombatConditionType.Sickened);
        Assert(before != null && before.SourceCategory == StenchRules.SourceCategory && before.RemainingRounds == 70,
            "The stench's failure relabels the Ghoul Touch sickness (70 rounds)", before != null ? before.SourceCategory + " " + before.RemainingRounds : "none");
        Assert(removed && after != null && after.SourceCategory == "Spell" && after.SourceId == "ghoul_touch" && after.RemainingRounds == 5,
            "Neutralize poison ends the stench's sickness; the Ghoul Touch sickness is back for its 5 rounds, not removed",
            after != null ? after.SourceCategory + " " + after.SourceId + " " + after.RemainingRounds : "none");

        // Every living creature saves, conscious or not: an unconscious one too.
        CharacterController sleeper = Create("ST_LSleeper", new Vector2Int(-100, -80), CharacterTeam.Player);
        CharacterController ghast2 = Bearer("ST_LGhast2", new Vector2Int(-101, -80), "ghast", "Undead");
        gm.ApplyCondition(sleeper, CombatConditionType.Unconscious, 10, sourceCategory: "Spell", sourceId: "sleep");
        marks.Clear();
        StenchRules.SaveAtBearerTurnStart(ghast2, new List<CharacterController> { ghast2, sleeper }, gm);
        Assert(marks.Count == 1 && sleeper.HasCondition(CombatConditionType.Sickened),
            "An unconscious creature beside a ghast saves and is sickened (MM p.119: living creatures)", string.Join(" / ", marks));
    }

    private static void TestSaveAtBearerTurnStart()
    {
        GameManager gm = GameManager.Instance;
        var marks = new List<string>();
        ScenarioHooks.Special = (kind, actor, detail) => marks.Add(kind + ":" + (actor != null && actor.Stats != null ? actor.Stats.CharacterName : "?") + ":" + detail);
        CharacterController ghast = Bearer("ST_Ghast", new Vector2Int(-40, -40), "ghast", "Undead");
        CharacterController near = Create("ST_Near", new Vector2Int(-39, -40), CharacterTeam.Player);
        CharacterController mid = Create("ST_Mid", new Vector2Int(-38, -40), CharacterTeam.Player);
        CharacterController out3 = Create("ST_Out", new Vector2Int(-37, -40), CharacterTeam.Player);
        CharacterController undeadAlly = Create("ST_GhoulAlly", new Vector2Int(-40, -39), CharacterTeam.Enemy, "Undead");
        var all = new List<CharacterController> { ghast, near, mid, out3, undeadAlly };

        ScenarioHooks.RollFilter = (sides, ctx, natural) =>
            sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 1
            : sides == 6 && (ctx ?? "").Contains(StenchRules.DurationDiceContext) ? 3 : natural;
        bool affected = StenchRules.SaveAtBearerTurnStart(ghast, all, gm);
        int nearRounds = gm.GetActiveConditions(near).Where(c => c.Type == CombatConditionType.Sickened).Select(c => c.RemainingRounds).FirstOrDefault();
        CharacterController source = gm.GetActiveConditions(near).Where(c => c.Type == CombatConditionType.Sickened).Select(c => c.Source).FirstOrDefault();
        Assert(affected && near.HasCondition(CombatConditionType.Sickened) && mid.HasCondition(CombatConditionType.Sickened)
               && !out3.HasCondition(CombatConditionType.Sickened),
            "Natural 1s: the two fighters within 10 ft. are sickened, the one 15 ft. away is not");
        Assert(nearRounds == 70 && source == ghast, "1d6 forced to 3: sickened for 7 minutes, 70 rounds, with the ghast as the source", nearRounds + " rounds");
        Assert(marks.Count(m => m.StartsWith(SpecialTrace.StenchSave + ":")) == 2
               && marks.All(m => m.Contains(":ST_Ghast|Stench|opponent|Fort 1+") && m.EndsWith("|failed")),
            "Two stench saves marked, each naming the ghast, the side and the failed roll", string.Join(" / ", marks));
        Assert(!marks.Any(m => m.Contains(":ST_GhoulAlly:") || m.Contains(":ST_Ghast:") || m.Contains(":ST_Out:")),
            "Neither the ghast, its undead ally nor the fighter out of range saves");

        marks.Clear();
        Assert(!StenchRules.SaveAtBearerTurnStart(ghast, all, gm) && marks.Count == 0,
            "At the ghast's next turn the sickened fighters make no new save");

        // A success records the 24-hour immunity.
        CharacterController ghast2 = Bearer("ST_Ghast2", new Vector2Int(-30, -30), "ghast", "Undead");
        CharacterController saver = Create("ST_Saver", new Vector2Int(-29, -30), CharacterTeam.Player);
        var all2 = new List<CharacterController> { ghast2, saver };
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 20 : natural;
        marks.Clear();
        Assert(!StenchRules.SaveAtBearerTurnStart(ghast2, all2, gm) && !saver.HasCondition(CombatConditionType.Sickened)
               && AIService.HasAuraSaveImmunity(saver, ghast2, StenchRules.LedgerName) && marks.Count == 1 && marks[0].EndsWith("|saved"),
            "A natural 20: the fighter saves, is not sickened and is immune to this ghast's stench", string.Join(" / ", marks));
        marks.Clear();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 && (ctx ?? "").Contains(StenchRules.SaveDiceContext) ? 1 : natural;
        Assert(!StenchRules.SaveAtBearerTurnStart(ghast2, all2, gm) && marks.Count == 0 && !saver.HasCondition(CombatConditionType.Sickened),
            "Next round the immune fighter makes no save, even on a forced 1");

        // A dead bearer's stench is gone.
        CharacterController ghast3 = Bearer("ST_Ghast3", new Vector2Int(-20, -20), "ghast", "Undead");
        CharacterController next = Create("ST_Next", new Vector2Int(-19, -20), CharacterTeam.Player);
        ghast3.Stats.CurrentHP = -10;
        marks.Clear();
        Assert(!StenchRules.SaveAtBearerTurnStart(ghast3, new List<CharacterController> { ghast3, next }, gm) && marks.Count == 0,
            "A bearer out of the fight has no stench");
    }

    private static void TestNeutralizePoisonRemoves()
    {
        GameManager gm = GameManager.Instance;
        CharacterController ghast = Bearer("ST_Ghast4", new Vector2Int(-10, -40), "ghast", "Undead");
        CharacterController sick = Create("ST_Sick", new Vector2Int(-9, -40), CharacterTeam.Player);
        gm.ApplyCondition(sick, CombatConditionType.Sickened, 50, source: ghast, sourceCategory: StenchRules.SourceCategory, sourceId: "Stench");
        CharacterController otherSick = Create("ST_OtherSick", new Vector2Int(-8, -40), CharacterTeam.Player);
        gm.ApplyCondition(otherSick, CombatConditionType.Sickened, 5, sourceCategory: "Spell", sourceId: "some_spell");
        Assert(StenchRules.RemoveStenchSickness(sick, gm) && !sick.HasCondition(CombatConditionType.Sickened),
            "Neutralize poison's removal ends a stench's sickness (MM p.119, p.247)");
        Assert(!StenchRules.RemoveStenchSickness(otherSick, gm) && otherSick.HasCondition(CombatConditionType.Sickened),
            "It leaves a sickness from another source");
    }

    private static void TestBloodDrainOnPin()
    {
        CharacterController spawn = Create("ST_Spawn", new Vector2Int(-10, -20), CharacterTeam.Enemy, "Undead", "vampire_spawn", CharacterStats.NO_SCORE);
        spawn.ConfigureBloodDrain(NPCDatabase.Get("vampire_spawn")?.BloodDrain);
        CharacterController victim = Create("ST_Victim", new Vector2Int(-9, -20), CharacterTeam.Player);
        CharacterController skeleton = Create("ST_Skeleton", new Vector2Int(-11, -20), CharacterTeam.Player, "Undead", null, CharacterStats.NO_SCORE);
        CharacterController mouther = Create("ST_Mouther", new Vector2Int(-12, -20), CharacterTeam.Enemy, "Aberration", "gibbering_mouther");
        mouther.ConfigureBloodDrain(NPCDatabase.Get("gibbering_mouther")?.BloodDrain);

        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 4 && (ctx ?? "").Contains(BloodDrainRules.DiceContext) ? 3 : natural;
        int before = victim.Stats.AbilityScoreDamage.GetDrain(AbilityType.CON);
        string line = BloodDrainRules.ApplyOnPin(spawn, victim);
        int after = victim.Stats.AbilityScoreDamage.GetDrain(AbilityType.CON);
        Assert(line != null && after - before == 3 && spawn.Stats.TempHP == 5,
            "A pin: 1d4 (forced 3) Constitution drain and 5 temporary hit points (MM p.253)", (line ?? "null") + " drain " + (after - before) + " temp " + spawn.Stats.TempHP);
        line = BloodDrainRules.ApplyOnPin(spawn, victim);
        Assert(line != null && victim.Stats.AbilityScoreDamage.GetDrain(AbilityType.CON) - before == 6 && spawn.Stats.TempHP == 5,
            "The pin kept a round: 3 more drain; the temporary hit points do not stack (the higher stays, 5)", line);
        Assert(BloodDrainRules.ApplyOnPin(spawn, skeleton) == null && BloodDrainRules.Refusal(spawn, skeleton) != null,
            "No blood from an undead victim (a living victim, MM p.253)");
        Assert(BloodDrainRules.ApplyOnPin(mouther, victim) == null && BloodDrainRules.Refusal(mouther, victim).Contains("pin"),
            "The gibbering mouther's drain is not a pin's (its swallowed opponent, CRE-328)");
        Assert(BloodDrainRules.ApplyOnPin(victim, spawn) == null, "A creature without blood drain drains nothing");

        // The pin's pending drain (the grapple flows call ResolvePending after the pin's log): a drain to Constitution 0 kills.
        CharacterController frail = Create("ST_Frail", new Vector2Int(-9, -21), CharacterTeam.Player, "Humanoid", null, 3);
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 4 && (ctx ?? "").Contains(BloodDrainRules.DiceContext) ? 4 : natural;
        var result = new SpecialAttackResult { ManeuverName = "Pin Opponent", Success = true, BloodDrainVictim = frail };
        bool drank = BloodDrainRules.ResolvePending(spawn, result, GameManager.Instance);
        Assert(drank && result.TargetKilled && frail.IsDead && result.BloodDrainVictim == null,
            "A drain that takes the victim's Constitution to 0 kills it and the pin's result reports the kill (MM p.312)",
            "drank " + drank + " killed " + result.TargetKilled + " dead " + frail.IsDead);
        Assert(!BloodDrainRules.ResolvePending(spawn, result, GameManager.Instance), "The pending drain is spent once");
    }
}
}
