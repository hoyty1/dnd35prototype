using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// Batch 16 step 10 (docs/designs/mm_specials_batch16.md R4-R6; CRE-077, CRE-282, CRE-017's breath half, AI-008's data
/// half, CRE-074's stream half, CRE-318, CRE-319): breath modes and their failed-save effects.
/// - every mode's shape, save and effect: the gorgon's petrifying breath (MM p.138); the digester's cone and stream (MM
///   p.59); the ten mephits' breaths (MM p.181-184); every metallic dragon's gas (MM p.80-91), a cone of its size's length
///   (MM p.69 table) at the breath's DC, the gold gas 1 point of Strength damage per age category;
/// - the immunities (BreathEffectRules.Immunity): the breather's own breath (MM p.306), no Constitution score against a
///   Fortitude effect (MM p.312), sleep and paralysis for dragons and the type traits (MM p.70, p.307-317), an elf's sleep
///   immunity (PHB p.15), ability damage for constructs and undead, the repulsion for the mind-immune (PHB p.309), the
///   mephits' torment for the unliving and the energy-protected;
/// - Play only: every effect through GameManager.ApplyBreathEffect (Petrified; Asleep and Unconscious; Paralyzed and
///   Helpless; the Slow spell's effect; Strength damage; the Suggested compulsion away from the breather; Tormented at -4 AC
///   and -2 on attack rolls); the shared recharge (one counter, rolled from mode 0's dice, MM p.69); the template unchanged
///   after a spawn and a use (CRE-023).
/// The data checks run in edit and Play mode; the controller checks need Play mode with a scene GameManager.
/// </summary>
public static class BreathModeTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int SpawnPos = new Vector2Int(-64, -64);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== BREATH MODE TESTS (batch 16 step 10) ==========");
        NPCDatabase.Init();

        TestGorgonData();
        TestDigesterData();
        TestMephitData();
        TestMetallicGasData();
        TestConeLengthTable();
        TestDefinitionClone();

        if (Application.isPlaying && GameManager.Instance != null)
        {
            try
            {
                ItemDatabase.Init();
                TestImmunities();
                TestAppliedEffects();
                TestSharedRecharge();
                TestTemplateUnchangedAfterSpawn();
                TestEnchantmentSaveAndFreedom();
                TestStreamAim();
            }
            finally
            {
                foreach (CharacterController c in _created)
                {
                    if (c == null)
                        continue;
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

    private static string Describe(BreathWeaponDefinition b)
        => b == null ? "none"
            : b.Shape + "|" + b.RangeFeet + "|" + b.DamageCount + "d" + b.DamageDice + "|" + b.DamageType + "|" + b.SaveType + "|" + b.SaveDC
              + "|" + (b.SaveNegates ? "negates" : "half") + "|" + (b.FailedSaveEffect == null ? "none" : b.FailedSaveEffect.Kind + ":" + b.FailedSaveEffect.Condition + ":" + b.FailedSaveEffect.DurationText() + ":" + b.FailedSaveEffect.Amount)
              + "|" + b.RechargeDice;

    // ── Data ─────────────────────────────────────────────────────────────────────────────────────────

    private static void TestGorgonData()
    {
        NPCDefinition g = NPCDatabase.Get("gorgon");
        BreathWeaponDefinition b = g != null ? g.BreathWeapon : null;
        Assert(g != null && g.BreathModes != null && g.BreathModes.Count == 1, "The gorgon has one breath mode");
        Assert(b != null && b.Shape == BreathWeaponShape.Cone && b.RangeFeet == 60 && !b.DealsDamage && b.SaveType == SavingThrowType.Fortitude
               && b.SaveDC == 19 && b.SaveNegates && b.UsesPerDay == 5 && b.RechargeDice == "1d4",
            "The gorgon's breath: a 60-ft. cone, no damage, Fortitude DC 19 negates, 1d4 rounds, five a day (MM p.138)", Describe(b));
        Assert(b != null && b.FailedSaveEffect != null && b.FailedSaveEffect.Kind == BreathEffectKind.Petrify && b.FailedSaveEffect.IsPermanent,
            "A failed save turns the creature to stone permanently (MM p.138; CRE-077)", Describe(b));
    }

    private static void TestDigesterData()
    {
        NPCDefinition d = NPCDatabase.Get("digester");
        Assert(d != null && d.BreathModes != null && d.BreathModes.Count == 2, "The digester has two acid spray modes (MM p.59)");
        if (d == null || d.BreathModes == null || d.BreathModes.Count < 2)
            return;
        Assert(Describe(d.BreathModes[0]) == "Cone|20|4d8|Acid|Reflex|17|half|none|1d4", "Mode 0: a 20-ft. cone of 4d8 acid, Reflex DC 17 half (MM p.59)", Describe(d.BreathModes[0]));
        Assert(Describe(d.BreathModes[1]) == "Stream|5|8d8|Acid|Reflex|17|half|none|1d4", "Mode 1: a stream at one target within 5 ft., 8d8 acid, Reflex DC 17 half (MM p.59; CRE-074)", Describe(d.BreathModes[1]));
        Assert(d.BreathModes[1].Label() == "acid stream", "The stream's label in the PC list is \"acid stream\"", d.BreathModes[1].Label());
    }

    private static void TestMephitData()
    {
        var want = new Dictionary<string, string>
        {
            { "air_mephit", "Cone|15|1d8|Untyped|Reflex|12|half|none|1d4" },
            { "dust_mephit", "Cone|10|1d4|Untyped|Reflex|12|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "earth_mephit", "Cone|15|1d8|Untyped|Reflex|13|half|none|1d4" },
            { "fire_mephit", "Cone|15|1d8|Fire|Reflex|12|half|none|1d4" },
            { "ice_mephit", "Cone|10|1d4|Cold|Reflex|12|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "magma_mephit", "Cone|10|1d4|Fire|Reflex|12|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "ooze_mephit", "Cone|10|1d4|Acid|Reflex|13|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "salt_mephit", "Cone|10|1d4|Untyped|Reflex|13|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "steam_mephit", "Cone|10|1d4|Fire|Reflex|12|half|AttackAcPenalty:None:3 rounds:0|1d4" },
            { "water_mephit", "Cone|15|1d8|Acid|Reflex|13|half|none|1d4" },
        };
        foreach (KeyValuePair<string, string> kv in want)
        {
            NPCDefinition m = NPCDatabase.Get(kv.Key);
            string got = m != null ? Describe(m.BreathWeapon) : "no entry";
            Assert(got == kv.Value, kv.Key + "'s breath weapon (MM p.181-184; CRE-017)", got);
            bool text = m != null && m.SpecialAbilities != null && m.SpecialAbilities.Any(t => t.StartsWith("Breath Weapon (Su): ", System.StringComparison.Ordinal));
            Assert(text, kv.Key + "'s ability text is built from its breath definition");
        }
        // The energy clause: ice, magma, ooze and steam spare a creature the energy did not harm; dust and salt do not.
        foreach (string id in new[] { "ice_mephit", "magma_mephit", "ooze_mephit", "steam_mephit" })
        {
            BreathEffect e = NPCDatabase.Get(id)?.BreathWeapon?.FailedSaveEffect;
            Assert(e != null && e.SparedWhenEnergyHarmless && e.LivingOnly, id + ": the torment spares the energy-protected and the unliving (MM p.183-184)");
        }
        foreach (string id in new[] { "dust_mephit", "salt_mephit" })
        {
            BreathEffect e = NPCDatabase.Get(id)?.BreathWeapon?.FailedSaveEffect;
            Assert(e != null && !e.SparedWhenEnergyHarmless && e.LivingOnly, id + ": the torment has no energy clause, living creatures only (MM p.182, p.184)");
        }
    }

    private static void TestMetallicGasData()
    {
        int checkedCount = 0;
        foreach (DragonType type in new[] { DragonType.Brass, DragonType.Bronze, DragonType.Copper, DragonType.Gold, DragonType.Silver })
        {
            foreach (DragonAgeCategory age in new[] { DragonAgeCategory.Wyrmling, DragonAgeCategory.VeryYoung, DragonAgeCategory.Young, DragonAgeCategory.Juvenile, DragonAgeCategory.YoungAdult, DragonAgeCategory.Adult })
            {
                NPCDefinition d = NPCDatabase.Get(DragonData.GetNPCId(type, age));
                if (d == null)
                    continue;
                checkedCount++;
                string id = d.Id;
                bool two = d.BreathModes != null && d.BreathModes.Count == 2;
                Assert(two, id + " has its primary breath and its gas (MM p.69, p.80-91)");
                if (!two)
                    continue;
                BreathWeaponDefinition primary = d.BreathModes[0], gas = d.BreathModes[1];
                int ageValue = (int)age;
                bool shape = gas.Shape == BreathWeaponShape.Cone && gas.RangeFeet == DragonData.BreathConeFeet(d.SizeCategory)
                             && !gas.DealsDamage && gas.SaveNegates && gas.SaveDC == primary.SaveDC && gas.FailedSaveEffect != null;
                Assert(shape, id + "'s gas: a cone of its size's length (" + d.SizeCategory + ", MM p.69), no damage, the breath's DC, the save negates (CRE-282)", Describe(gas));
                if (!shape)
                    continue;
                BreathEffect e = gas.FailedSaveEffect;
                bool ok;
                switch (type)
                {
                    case DragonType.Brass:
                        ok = gas.SaveType == SavingThrowType.Will && e.Kind == BreathEffectKind.Condition && e.Condition == CombatConditionType.Asleep
                             && e.DurationDiceCount == 1 && e.DurationDieSides == 6 && e.DurationBonus == ageValue;
                        break;
                    case DragonType.Bronze:
                        ok = gas.SaveType == SavingThrowType.Will && e.Kind == BreathEffectKind.Repel && e.DurationDiceCount == 1 && e.DurationDieSides == 6 && e.DurationBonus == ageValue;
                        break;
                    case DragonType.Copper:
                        ok = gas.SaveType == SavingThrowType.Fortitude && e.Kind == BreathEffectKind.Slowed && e.DurationDiceCount == 1 && e.DurationDieSides == 6 && e.DurationBonus == ageValue;
                        break;
                    case DragonType.Gold:
                        ok = gas.SaveType == SavingThrowType.Fortitude && e.Kind == BreathEffectKind.AbilityDamage && e.Ability == AbilityType.STR && e.Amount == ageValue && e.IsPermanent;
                        break;
                    default:
                        ok = gas.SaveType == SavingThrowType.Fortitude && e.Kind == BreathEffectKind.Condition && e.Condition == CombatConditionType.Paralyzed
                             && e.DurationDiceCount == 1 && e.DurationDieSides == 6 && e.DurationBonus == ageValue;
                        break;
                }
                Assert(ok, id + "'s gas effect and save follow its MM entry (1d6 rounds + the age category; the gold gas 1 Str per age category; CRE-318, CRE-319)", Describe(gas));
            }
        }
        Assert(checkedCount >= 5, "Metallic dragons were checked (not vacuous)", "count " + checkedCount);
    }

    private static void TestConeLengthTable()
    {
        int[] want = { 15, 20, 30, 40, 50, 60, 70 };
        SizeCategory[] sizes = { SizeCategory.Tiny, SizeCategory.Small, SizeCategory.Medium, SizeCategory.Large, SizeCategory.Huge, SizeCategory.Gargantuan, SizeCategory.Colossal };
        bool ok = true;
        string got = "";
        for (int i = 0; i < sizes.Length; i++)
        {
            int f = DragonData.BreathConeFeet(sizes[i]);
            got += sizes[i] + "=" + f + " ";
            ok &= f == want[i];
        }
        Assert(ok, "The cone length table: Tiny 15 to Colossal 70 ft. (MM p.69)", got);
    }

    private static void TestDefinitionClone()
    {
        NPCDefinition d = NPCDatabase.Get(DragonData.GetNPCId(DragonType.Brass, DragonAgeCategory.Wyrmling)) ?? NPCDatabase.Get("digester");
        if (d == null || d.BreathModes == null || d.BreathModes.Count < 2)
        {
            Assert(false, "A two-mode definition exists for the clone check");
            return;
        }
        string before = string.Join(";", d.BreathModes.Select(Describe));
        NPCDefinition c = d.Clone();
        bool distinct = c.BreathModes != d.BreathModes && c.BreathModes.Count == d.BreathModes.Count
                        && Enumerable.Range(0, c.BreathModes.Count).All(i => c.BreathModes[i] != d.BreathModes[i]
                            && (d.BreathModes[i].FailedSaveEffect == null || c.BreathModes[i].FailedSaveEffect != d.BreathModes[i].FailedSaveEffect));
        Assert(distinct, "NPCDefinition.Clone deep-copies every breath mode and effect (CRE-023)");
        c.BreathModes[1].SaveDC = 99;
        if (c.BreathModes[1].FailedSaveEffect != null)
            c.BreathModes[1].FailedSaveEffect.DurationBonus = 99;
        c.BreathWeapon = null;
        Assert(string.Join(";", d.BreathModes.Select(Describe)) == before && c.BreathModes == null,
            "Changing the clone (and clearing its breath) leaves the template's modes unchanged");
    }

    // ── Play: controllers ───────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, Vector2Int pos, CharacterTeam team, string creatureType = "Humanoid", int con = 12)
    {
        var go = new GameObject($"{name}_GO");
        go.AddComponent<SpriteRenderer>();
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        var stats = new CharacterStats(name, 3, "Fighter", 14, 12, 12, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 18);
        if (con != 12)
            stats.CON = con; // CharacterStats.NO_SCORE: no Constitution score (MM p.312), as the undead and constructs since step 1b
        controller.Init(stats, pos, null, null);
        inventory.Init(stats);
        controller.SetTeam(team);
        controller.GridPosition = pos;
        stats.CreatureType = creatureType;
        controller.StartNewTurn();
        _created.Add(controller);
        return controller;
    }

    private static CharacterController Spawn(string npcId)
    {
        NPCDefinition template = NPCDatabase.Get(npcId);
        if (template == null)
        {
            Assert(false, npcId + " exists in NPCDatabase");
            return null;
        }
        var go = new GameObject("BreathModeTest_" + npcId);
        CharacterController cc = go.AddComponent<CharacterController>();
        GameManager.Instance.InitializeNPCFromDefinition(cc, template.Clone(), SpawnPos, null, null);
        _created.Add(cc);
        return cc;
    }

    private static void TestImmunities()
    {
        CharacterController breather = Create("BM_Breather", new Vector2Int(-60, -60), CharacterTeam.Enemy);
        CharacterController human = Create("BM_Human", new Vector2Int(-59, -60), CharacterTeam.Player);
        CharacterController dragon = Create("BM_Dragon", new Vector2Int(-58, -60), CharacterTeam.Player, "Dragon");
        CharacterController undead = Create("BM_Undead", new Vector2Int(-57, -60), CharacterTeam.Player, "Undead", CharacterStats.NO_SCORE);
        CharacterController construct = Create("BM_Construct", new Vector2Int(-56, -60), CharacterTeam.Player, "Construct", CharacterStats.NO_SCORE);
        CharacterController elf = Create("BM_Elf", new Vector2Int(-55, -60), CharacterTeam.Player);
        elf.Stats.Race = RaceDatabase.GetRace("Elf");
        CharacterController mindless = Create("BM_Mindless", new Vector2Int(-54, -60), CharacterTeam.Player);
        if (mindless.Stats.Immunities == null)
            mindless.Stats.Immunities = new CreatureImmunities();
        mindless.Stats.Immunities.immuneToMindAffecting = true;

        BreathWeaponDefinition fortMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Fortitude, DamageCount = 0, DamageDice = 0, SaveNegates = true };
        BreathWeaponDefinition willMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Will, DamageCount = 0, DamageDice = 0, SaveNegates = true };
        BreathWeaponDefinition coldMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Reflex, DamageCount = 1, DamageDice = 4, DamageType = DamageType.Cold };

        BreathEffect petrify = BreathEffect.Petrification();
        BreathEffect sleep = BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, 1);
        BreathEffect paralysis = BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralyzing gas", 1, 6, 1);
        BreathEffect weakening = BreathEffect.Weakening("weakening gas", AbilityType.STR, 1);
        BreathEffect repel = BreathEffect.Repulsion("repulsion gas", 1, 6, 1);
        BreathEffect tormentSpared = BreathEffect.Torment("torment", true);
        BreathEffect tormentPlain = BreathEffect.Torment("torment", false);

        System.Func<BreathEffect, BreathWeaponDefinition, CharacterController, bool, bool> immune =
            (e, m, t, harmed) => BreathEffectRules.Immunity(e, m, breather, t, harmed) != null;

        Assert(immune(petrify, fortMode, breather, true), "A creature is immune to its own breath weapon (MM p.306)");
        Assert(!immune(petrify, fortMode, human, true), "A living humanoid is subject to the gorgon's breath");
        Assert(immune(petrify, fortMode, undead, true) && immune(petrify, fortMode, construct, true),
            "No Constitution score: immune to an effect that requires a Fortitude save (MM p.312)");
        Assert(immune(sleep, willMode, dragon, true) && immune(paralysis, fortMode, dragon, true),
            "Dragons are immune to magic sleep and paralysis (MM p.70)");
        Assert(immune(sleep, willMode, undead, true) && immune(sleep, willMode, construct, true), "Undead and constructs are immune to sleep (MM p.307, p.317)");
        Assert(immune(sleep, willMode, elf, true) && !immune(paralysis, fortMode, elf, true), "An elf is immune to magic sleep, not to paralysis (PHB p.15)");
        Assert(!immune(sleep, willMode, mindless, true), "Mind-affecting immunity alone does not stop the sleep gas (delegated RAW reading 2026-12-02)");
        Assert(!immune(sleep, willMode, human, true) && !immune(paralysis, fortMode, human, true), "A human is subject to sleep and paralysis");
        Assert(immune(weakening, fortMode, construct, true) && immune(weakening, fortMode, undead, true) && !immune(weakening, fortMode, human, true),
            "Constructs and undead take no Strength damage; a human does (MM p.307, p.317)");
        Assert(immune(repel, willMode, mindless, true) && !immune(repel, willMode, human, true),
            "The repulsion is a mind-affecting compulsion (MM p.82, PHB p.309)");
        Assert(immune(tormentPlain, coldMode, undead, true) && immune(tormentPlain, coldMode, construct, true) && !immune(tormentPlain, coldMode, human, true),
            "The mephits' torment affects living creatures only (MM p.181-184)");
        Assert(immune(tormentSpared, coldMode, human, false) && !immune(tormentSpared, coldMode, human, true) && !immune(tormentPlain, coldMode, human, false),
            "The ice, magma, ooze and steam torment spares a creature the energy did not harm; dust and salt have no such clause (MM p.182-184)");
    }

    private static void TestAppliedEffects()
    {
        GameManager gm = GameManager.Instance;
        CharacterController breather = Create("BM_Breather2", new Vector2Int(-60, -58), CharacterTeam.Enemy);
        BreathWeaponDefinition fortMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Fortitude, DamageCount = 0, DamageDice = 0, SaveNegates = true, SaveDC = 14 };
        BreathWeaponDefinition willMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Will, DamageCount = 0, DamageDice = 0, SaveNegates = true, SaveDC = 14 };

        CharacterController a = Create("BM_Petrified", new Vector2Int(-59, -58), CharacterTeam.Player);
        gm.ApplyBreathEffect(breather, a, fortMode, BreathEffect.Petrification(), 0);
        Assert(a.HasCondition(CombatConditionType.Petrified), "Petrification: Petrified, as the cockatrice applies it");
        ConditionService.ActiveCondition pc = gm.GetActiveConditions(a).FirstOrDefault(x => ConditionRules.Normalize(x.Type) == CombatConditionType.Petrified);
        Assert(pc != null && pc.Source == breather && pc.SourceCategory == "Breath" && pc.SourceId == "breath:petrification",
            "Petrification goes through GameManager.ApplyCondition and records its source, category and id (batch 16 step 10 review)",
            pc == null ? "no condition" : pc.SourceCategory + "|" + pc.SourceId);

        CharacterController b = Create("BM_Asleep", new Vector2Int(-58, -58), CharacterTeam.Player);
        gm.ApplyBreathEffect(breather, b, willMode, BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, 1), 4);
        Assert(b.HasCondition(CombatConditionType.Asleep) && b.HasCondition(CombatConditionType.Unconscious) && gm.GetConditionDuration(b, CombatConditionType.Asleep) == 4,
            "The sleep gas: the Sleep spell's asleep state for the rolled rounds", "duration " + gm.GetConditionDuration(b, CombatConditionType.Asleep));

        CharacterController c = Create("BM_Paralyzed", new Vector2Int(-57, -58), CharacterTeam.Player);
        gm.ApplyBreathEffect(breather, c, fortMode, BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralyzing gas", 1, 6, 1), 3);
        Assert(c.HasCondition(CombatConditionType.Paralyzed) && c.HasCondition(CombatConditionType.Helpless), "The paralyzing gas: Paralyzed and Helpless, as Hold Person");

        CharacterController d = Create("BM_Slowed", new Vector2Int(-56, -58), CharacterTeam.Player);
        SpellData slowTemplate = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SLOW);
        string templateName = slowTemplate != null ? slowTemplate.Name : null;
        gm.ApplyBreathEffect(breather, d, fortMode, BreathEffect.Slow("slow gas", 1, 6, 1), 5);
        Assert(d.HasActiveSlowEffect && d.ActiveSlowEffect.DurationRemainingRounds == 5 && d.Stats.SlowAttackPenalty == -1 && d.Stats.SlowACPenalty == -1,
            "The slow gas: the Slow spell's effect for the rolled rounds (PHB p.280)");
        Assert(slowTemplate == null || slowTemplate.Name == templateName, "The Slow spell's database template is not changed (a clone is applied, CRE-023)");

        CharacterController e = Create("BM_Weakened", new Vector2Int(-55, -58), CharacterTeam.Player);
        int strBefore = e.Stats.GetAbilityDamage(AbilityType.STR);
        gm.ApplyBreathEffect(breather, e, fortMode, BreathEffect.Weakening("weakening gas", AbilityType.STR, 3), 0);
        Assert(e.Stats.GetAbilityDamage(AbilityType.STR) == strBefore + 3, "The weakening gas: Strength damage through the ability-damage path (MM p.85)",
            "damage " + e.Stats.GetAbilityDamage(AbilityType.STR));

        CharacterController f = Create("BM_Repelled", new Vector2Int(-54, -58), CharacterTeam.Player);
        gm.ApplyBreathEffect(breather, f, willMode, BreathEffect.Repulsion("repulsion gas", 1, 6, 1), 4);
        ConditionService.ActiveCondition sc = gm.GetActiveConditions(f).FirstOrDefault(x => ConditionRules.Normalize(x.Type) == CombatConditionType.Suggested);
        SuggestedConditionData sd = sc != null ? sc.Data as SuggestedConditionData : null;
        Assert(sd != null && sd.Course == SuggestedCourse.CompelledAway && sd.Caster == breather && sd.SaveDC == 0,
            "The repulsion gas: the Suggested compulsion away from the breather, no countersong save (MM p.82)");

        CharacterController g = Create("BM_Tormented", new Vector2Int(-53, -58), CharacterTeam.Player);
        int acBefore = g.Stats.ConditionACPenalty, atkBefore = g.Stats.ConditionAttackPenalty;
        gm.ApplyBreathEffect(breather, g, fortMode, BreathEffect.Torment("torment", true), 3);
        Assert(g.HasCondition(CombatConditionType.Tormented) && g.Stats.ConditionACPenalty == acBefore - 4 && g.Stats.ConditionAttackPenalty == atkBefore - 2,
            "The mephits' torment: -4 AC and -2 on attack rolls (MM p.181-184)", "AC " + g.Stats.ConditionACPenalty + ", attack " + g.Stats.ConditionAttackPenalty);
    }

    private static void TestSharedRecharge()
    {
        CharacterController d = Spawn("digester");
        if (d == null)
            return;
        Assert(d.BreathModeCount == 2 && d.IsBreathWeaponReady, "A spawned digester has both modes, ready");
        BreathWeaponDefinition used = d.UseBreathWeapon(1);
        Assert(used != null && used.Shape == BreathWeaponShape.Stream, "Mode 1 (the stream) can be used");
        Assert(!d.IsBreathWeaponReady && d.BreathWeaponCooldownRemaining >= 1 && d.BreathWeaponCooldownRemaining <= 4,
            "Using mode 1 starts the one recharge both modes share, rolled from mode 0's 1d4 (MM p.59, p.69)", "cooldown " + d.BreathWeaponCooldownRemaining);
        Assert(d.UseBreathWeapon(0) == null && d.UseBreathWeapon(1) == null, "Neither mode can be used while the shared recharge runs");
        Assert(d.UseBreathWeapon(5) == null && d.GetBreathMode(5) == null && d.GetBreathMode(-1) == null, "A mode the creature does not have is never used");

        CharacterController g = Spawn("gorgon");
        if (g == null)
            return;
        for (int i = 0; i < 5; i++)
        {
            while (g.BreathWeaponCooldownRemaining > 0)
                g.TickBreathWeaponCooldown();
            g.UseBreathWeapon();
        }
        while (g.BreathWeaponCooldownRemaining > 0)
            g.TickBreathWeaponCooldown();
        Assert(g.BreathWeaponUsesToday == 5 && !g.IsBreathWeaponReady && g.UseBreathWeapon() == null, "The gorgon's daily limit (mode 0's) stops a sixth breath (MM p.138)");

        Assert(BreathWeaponActionExecutor.ModeRefusal(d, 1).Ok && !BreathWeaponActionExecutor.ModeRefusal(d, 2).Ok,
            "The executor's mode gate: mode 1 exists, mode 2 does not");
    }

    private static void TestTemplateUnchangedAfterSpawn()
    {
        string id = DragonData.GetNPCId(DragonType.Brass, DragonAgeCategory.Wyrmling);
        NPCDefinition template = NPCDatabase.Get(id);
        if (template == null || template.BreathModes == null)
        {
            Assert(false, id + " exists with breath modes");
            return;
        }
        string before = string.Join(";", template.BreathModes.Select(Describe));
        CharacterController w = Spawn(id);
        if (w == null)
            return;
        Assert(w.BreathModeCount == 2 && w.GetBreathMode(1) != template.BreathModes[1], "The spawned wyrmling holds its own copies of both modes");
        w.GetBreathMode(1).SaveDC = 77;
        w.GetBreathMode(1).FailedSaveEffect.DurationBonus = 77;
        w.UseBreathWeapon(1);
        Assert(string.Join(";", template.BreathModes.Select(Describe)) == before, "The database template is unchanged after a spawn, a change and a use (CRE-023)");
        w.ConfigureBreathWeapon(null);
        Assert(w.BreathModeCount == 0 && !w.HasBreathWeapon && w.BreathWeaponUsesToday == 0, "Clearing the breath (the slot reset, CRE-046) leaves no mode and no spent use");
    }

    /// <summary>
    /// Batch 16 step 10 review: the bronze repulsion gas is an enchantment (MM p.82), so an elf's +2 against enchantments
    /// applies to its save (PHB p.16) and not to the sleep gas's; freedom of movement stops the paralyzing and slow gases
    /// (PHB p.233), not the sleep gas.
    /// </summary>
    private static void TestEnchantmentSaveAndFreedom()
    {
        CharacterController breather = Create("BM_Breather3", new Vector2Int(-60, -54), CharacterTeam.Enemy);
        CharacterController elf = Create("BM_Elf2", new Vector2Int(-59, -54), CharacterTeam.Player);
        elf.Stats.Race = RaceDatabase.GetRace("Elf");
        BreathWeaponDefinition repulsion = new BreathWeaponDefinition { SaveType = SavingThrowType.Will, SaveNegates = true, SaveDC = 14, FailedSaveEffect = BreathEffect.Repulsion("repulsion gas", 1, 6, 1) };
        BreathWeaponDefinition sleepGas = new BreathWeaponDefinition { SaveType = SavingThrowType.Will, SaveNegates = true, SaveDC = 14, FailedSaveEffect = BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, 1) };
        SaveContext repelCtx = BreathEffectRules.SaveContextFor(repulsion, breather);
        SaveContext sleepCtx = BreathEffectRules.SaveContextFor(sleepGas, breather);
        int repelBonus = SaveRules.SituationalBonus(elf.Stats, SavingThrowType.Will, repelCtx, out string repelSources);
        int sleepBonus = SaveRules.SituationalBonus(elf.Stats, SavingThrowType.Will, sleepCtx, out string sleepSources);
        Assert(repelCtx.IsEnchantment && !sleepCtx.IsEnchantment && repelCtx.SourceCaster == breather && sleepCtx.SourceCaster == breather,
            "The repulsion gas's save is against an enchantment (MM p.82); the sleep gas's is a plain creature ability");
        Assert(repelBonus == sleepBonus + 2, "An elf gets its +2 against enchantments on the repulsion gas's save, not on the sleep gas's (PHB p.16)",
            "repulsion " + repelBonus + " (" + repelSources + "), sleep " + sleepBonus + " (" + sleepSources + ")");

        CharacterController free = Create("BM_Free", new Vector2Int(-58, -54), CharacterTeam.Player);
        BreathWeaponDefinition fortMode = new BreathWeaponDefinition { SaveType = SavingThrowType.Fortitude, SaveNegates = true };
        BreathEffect paralysis = BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralyzing gas", 1, 6, 1);
        BreathEffect slow = BreathEffect.Slow("slow gas", 1, 6, 1);
        BreathEffect sleep = sleepGas.FailedSaveEffect;
        bool before = BreathEffectRules.Immunity(paralysis, fortMode, breather, free, true) == null && BreathEffectRules.Immunity(slow, fortMode, breather, free, true) == null;
        free.Stats.FreedomOfMovementActive = true;
        Assert(before && BreathEffectRules.Immunity(paralysis, fortMode, breather, free, true) != null && BreathEffectRules.Immunity(slow, fortMode, breather, free, true) != null
               && BreathEffectRules.Immunity(sleep, sleepGas, breather, free, true) == null,
            "Freedom of movement stops the paralyzing and slow gases (PHB p.233), not the sleep gas");
        free.Stats.FreedomOfMovementActive = false;
    }

    /// <summary>A line-of-effect blocker that blocks every line (the stream test's wall).</summary>
    private sealed class BlockEverything : ILineOfEffectBlocker
    {
        public bool BlocksLineOfEffect(Vector2Int from, Vector2Int to) => true;
        public HashSet<Vector2Int> GetBlockerCells() => new HashSet<Vector2Int>();
    }

    /// <summary>
    /// Batch 16 step 10 review: the digester's acid stream (MM p.59) aims at one target within 5 ft. (its squares only), never
    /// at a target 10 ft. away, and never through a wall (PHB p.176); the PC list and the executor refuse it with the reason.
    /// </summary>
    private static void TestStreamAim()
    {
        GameManager gm = GameManager.Instance;
        CharacterController digester = Create("BM_Digester", new Vector2Int(-60, -50), CharacterTeam.Enemy);
        NPCDefinition def = NPCDatabase.Get("digester");
        digester.ConfigureBreathModes(def != null ? def.BreathModes : null);
        CharacterController near = Create("BM_Near", new Vector2Int(-59, -50), CharacterTeam.Player);
        CharacterController far = Create("BM_Far", new Vector2Int(-58, -50), CharacterTeam.Player);

        AreaAim nearAim = gm.AimBreathWeapon(digester, near, 1);
        Assert(nearAim != null && nearAim.Cells.Count == 1 && nearAim.Cells.Contains(near.GridPosition),
            "The stream fills the adjacent target's square only (MM p.59)", nearAim == null ? "null" : nearAim.Cells.Count + " cells");
        Assert(gm.AimBreathWeapon(digester, far, 1) == null, "A target 10 ft. away is beyond the stream's 5 ft. (MM p.59)");
        Legality farRefusal = BreathWeaponActionExecutor.TargetRefusal(digester, far, 1);
        Assert(!farRefusal.Ok && (farRefusal.Reason ?? "").Contains("no stream of the breath reaches"),
            "The PC list and the executor refuse the far target with the stream's reason", farRefusal.Reason);

        var wall = new BlockEverything();
        LineOfEffectService.Register(wall);
        try
        {
            Legality blocked = BreathWeaponActionExecutor.TargetRefusal(digester, near, 1);
            Assert(gm.AimBreathWeapon(digester, near, 1) == null && !blocked.Ok && (blocked.Reason ?? "").Contains("no stream of the breath reaches"),
                "No stream through a wall: line of effect to the target's space is needed (PHB p.176)", blocked.Reason);
        }
        finally
        {
            LineOfEffectService.Unregister(wall);
        }
        Assert(gm.AimBreathWeapon(digester, near, 1) != null, "With the wall gone the stream reaches again");

        // Batch 17 step 21: the aim that was chosen is the one that is checked and fired, wherever the target has gone since.
        AreaAim stream = gm.AimBreathWeapon(digester, near, 1);
        global::Tests.Utilities.TestHelpers.SetGridPosition(near, -40, -50);
        Assert(BreathWeaponActionExecutor.AimRefusal(digester, near, 1, stream).Ok && !BreathWeaponActionExecutor.TargetRefusal(digester, near, 1).Ok,
            "A stream that was aimed may be fired though its target has gone, and none can be aimed at it now");
        global::Tests.Utilities.TestHelpers.SetGridPosition(near, -59, -50);
        // From above beside a tall foe: the gate measures to the whole space, as the choice of the aim does.
        CharacterController tall = Create("BM_Tall", new Vector2Int(-59, -54), CharacterTeam.Player);
        tall.Stats.CurrentSizeCategory = SizeCategory.Large;
        CharacterController flier = Create("BM_FlyingDigester", new Vector2Int(-60, -54), CharacterTeam.Enemy);
        flier.ConfigureBreathModes(def != null ? def.BreathModes : null);
        flier.Stats.FlySpeedFeet = 60;
        flier.Stats.FlyManeuverability = FlyManeuverability.Perfect;
        flier.SetElevation(10, "test");
        AreaAim down = gm.AimBreathWeapon(flier, tall, 1);
        Assert(flier.ElevationFeet == 10 && down != null && BreathWeaponActionExecutor.AimRefusal(flier, tall, 1, down).Ok,
            "A stream aimed at a Large foe from 10 ft. up may be fired: the gate makes the chooser's test", down == null ? "no aim" : BreathWeaponActionExecutor.AimRefusal(flier, tall, 1, down).Reason);
        var cone = new AreaAim(new GridIntersection(-59, -49), 0, new HashSet<Vector2Int> { near.GridPosition });
        Assert(!BreathWeaponActionExecutor.AimRefusal(digester, near, 0, cone).Ok && !BreathWeaponActionExecutor.AimRefusal(digester, near, 0, stream).Ok,
            "An aim of another kind is refused for the cone");
        AreaAim coneAim = AoESystem.GetDirectedAimsAt3D(AoEShape.Cone, 4, digester, digester.GridPosition, near, null).Find(a => a.Volume != null);
        Legality from = BreathWeaponActionExecutor.AimRefusal(digester, near, 0, coneAim);
        global::Tests.Utilities.TestHelpers.SetGridPosition(digester, -50, -50);
        Legality moved = BreathWeaponActionExecutor.AimRefusal(digester, near, 0, coneAim);
        Assert(from.Ok && !moved.Ok && (moved.Reason ?? "").Contains("does not start from here"), "The 20-ft. cone may be fired from where it was aimed, not after a move (PHB p.175)",
            from.Reason + " / " + moved.Reason);
        global::Tests.Utilities.TestHelpers.SetGridPosition(digester, -60, -50);
    }
}
}
