using System.Collections.Generic;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// CRE-044 (batch 16 step 1b): creatures without a Constitution or Strength score. MM p.312 ("Nonabilities"): a
/// creature that lacks an ability does not have a score of 0; it lacks the ability, and the modifier of a nonability is
/// +0. A creature with no Constitution is immune to ability damage and drain; one with no Strength applies its
/// Dexterity modifier to its base attack bonus when it attacks. Undead (MM p.317) and constructs (MM p.307) have no
/// Constitution score; an incorporeal creature (MM p.311) has no Strength score and adds its Dexterity modifier to its
/// melee attacks. The ghost keeps its base creature's Strength (MM p.117: the template changes Con and Cha only; the
/// sample prints Str 16).
/// <para>Each of the fifteen MM entries CRE-044 listed (and the wight and the custom undead, whose MM entries print a
/// dash too) spawns alive, not helpless, at its MM hit point total, with a Fortitude save that has no Constitution
/// penalty; ability damage, drain and penalties aimed at a missing score do nothing; the same CharacterStats rules
/// serve a PC-built stats object (docs/systems/PC_NPC_PARITY.md). The spawn tests go through
/// GameManager.InitializeNPCFromDefinition and need Play mode (a scene GameManager).</para>
/// </summary>
public static class NonabilityRulesTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int SpawnPos = new Vector2Int(-57, -57);

    /// <summary>The MM entries (id, MM hit points, MM Fortitude save, no Strength score). MM pages in the comments.</summary>
    private static readonly (string id, int hp, int fort, bool noStrength)[] Entries =
    {
        ("allip", 26, 1, true),          // MM p.10: 4d12 (26 hp), Fort +1, Str -
        ("bodak", 58, 3, false),         // MM p.28: 9d12 (58 hp), Fort +3
        ("flesh_golem", 79, 3, false),   // MM p.135: 9d10+30 (79 hp), Fort +3 (construct)
        ("ghast", 29, 1, false),         // MM p.119: 4d12+3 (29 hp), Fort +1
        ("ghoul", 13, 0, false),         // MM p.119: 2d12 (13 hp), Fort +0
        ("greater_shadow", 58, 3, true), // MM p.221: 9d12 (58 hp), Fort +3, Str -
        ("ghost", 32, 4, false),         // MM p.117: 5d12 (32 hp), Fort +4, Str 16
        ("mohrg", 91, 4, false),         // MM p.189: 14d12 (91 hp), Fort +4
        ("mummy", 55, 4, false),         // MM p.190: 8d12+3 (55 hp), Fort +4 (Great Fortitude)
        ("shadow", 19, 1, true),         // MM p.221: 3d12 (19 hp), Fort +1, Str -
        ("spectre", 45, 2, true),        // MM p.232: 7d12 (45 hp), Fort +2, Str -
        ("vampire_spawn", 29, 1, false), // MM p.253: 4d12+3 (29 hp), Fort +1
        ("wraith", 32, 1, true),         // MM p.258: 5d12 (32 hp), Fort +1, Str -
        ("wight", 26, 1, false),         // MM p.255: 4d12 (26 hp), Fort +1
    };

    /// <summary>The two class-level samples whose Fortitude the MM gives with gear; checked for no Constitution penalty only.</summary>
    private static readonly (string id, int hp)[] ClassedEntries =
    {
        ("lich", 74),    // MM p.166: 11d12+3 (74 hp)
        ("vampire", 32), // MM p.250: 5d12 (32 hp)
    };

    /// <summary>Undead outside the MM's own entries that store no Constitution score either.</summary>
    private static readonly string[] CustomUndead = { "skeleton_warrior", "skeleton_archer", "zombie_shambler", "wight_dreadwalker" };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        NPCDatabase.Init();
        ItemDatabase.Init();
        FeatDefinitions.Init();
        ClassRegistry.Init();

        Debug.Log("====== NONABILITY RULES TESTS (CRE-044) ======");

        TestDefinitionsStoreNoScore();
        TestModifierAndZeroReading();
        TestBonusesToANonabilityDoNothing();
        TestNoStrengthAttackUsesDexterity();

        if (GameManager.Instance == null)
        {
            Assert(false, "Nonability spawn tests need Play mode with a scene GameManager");
        }
        else
        {
            TestEntriesSpawnAlive();
            TestClassedEntriesSpawnAlive();
            TestCustomUndeadSpawnAlive();
            TestNoAbilityDamageOrDrain();
        }

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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
            Debug.LogError($"  FAIL: {testName}{(string.IsNullOrEmpty(detail) ? "" : " - " + detail)}");
        }
    }

    private static CharacterController Spawn(NPCDefinition def, string label)
    {
        var go = new GameObject("NonabilityRulesTest_" + label);
        CharacterController cc = go.AddComponent<CharacterController>();
        GameManager.Instance.InitializeNPCFromDefinition(cc, def, SpawnPos, null, null);
        return cc;
    }

    private static void Cleanup(CharacterController cc)
    {
        if (cc == null)
            return;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        Object.DestroyImmediate(cc.gameObject);
    }

    private static string Describe(CharacterController cc)
    {
        CharacterStats s = cc.Stats;
        return $"STR {s.STR}, CON {s.CON}, hp {s.CurrentHP}/{s.TotalMaxHP}, dead {cc.IsDead}, helpless {cc.HasCondition(CombatConditionType.Helpless)}, "
            + $"unconscious {cc.HasCondition(CombatConditionType.Unconscious)}, Fort {CharacterStats.FormatMod(s.FortitudeSave)} (base {CharacterStats.FormatMod(s.ClassFortSave)})";
    }

    // ── Data ────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestDefinitionsStoreNoScore()
    {
        Debug.Log("--- The definitions store a missing score as NO_SCORE, never 0 (MM p.312) ---");
        foreach (var e in Entries)
        {
            NPCDefinition def = NPCDatabase.Get(e.id);
            Assert(def != null, e.id + " is in NPCDatabase");
            if (def == null) continue;
            Assert(def.CON == CharacterStats.NO_SCORE, e.id + ": CON is NO_SCORE", "got " + def.CON);
            Assert(e.noStrength ? def.STR == CharacterStats.NO_SCORE : def.STR > 0,
                e.id + (e.noStrength ? ": STR is NO_SCORE (incorporeal, MM p.311)" : ": STR is a score"), "got " + def.STR);
            NPCDefinition clone = def.Clone();
            Assert(clone.CON == def.CON && clone.STR == def.STR, e.id + ": Clone keeps the missing scores");
        }
        foreach (var e in ClassedEntries)
        {
            NPCDefinition def = NPCDatabase.Get(e.id);
            Assert(def != null && def.CON == CharacterStats.NO_SCORE, e.id + ": CON is NO_SCORE", def == null ? "missing" : "got " + def.CON);
        }
        foreach (string id in CustomUndead)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            Assert(def != null && def.CON == CharacterStats.NO_SCORE, id + ": CON is NO_SCORE", def == null ? "missing" : "got " + def.CON);
        }

        NPCDefinition ghost = NPCDatabase.Get("ghost");
        Assert(ghost != null && ghost.STR == 16, "ghost: Str 16, the MM p.117 sample's (the template keeps the base creature's Strength)",
            ghost == null ? "missing" : "got " + ghost.STR);

        int zeros = 0;
        var names = new List<string>();
        foreach (NPCDefinition d in NPCDatabase.AllNPCs)
        {
            if (d == null) continue;
            if (d.CON == 0 || d.STR == 0) { zeros++; names.Add(d.Id); }
        }
        Assert(zeros == 0, "no definition stores a Strength or Constitution of 0", string.Join(", ", names));
    }

    // ── The one reading of a missing score ──────────────────────────────────────────────────────────

    private static CharacterStats BuildPcStats(int str, int con)
    {
        // A PC-built stats object (the positional constructor takes WIS before INT, CHR-032).
        return new CharacterStats("Nonability Test", 3, "Fighter", str, 14, con, 10, 10, 10, 3, 0, 0, 8, 1, 0, 6, 1, 20);
    }

    private static void TestModifierAndZeroReading()
    {
        Debug.Log("--- A nonability's modifier is +0, and it is not a score reduced to 0 (MM p.312) ---");
        Assert(CharacterStats.GetModifier(CharacterStats.NO_SCORE) == 0, "GetModifier(NO_SCORE) = 0");
        Assert(CharacterStats.GetModifier(0) == -5, "GetModifier(0) = -5 (a real score of 0)");

        CharacterStats s = BuildPcStats(CharacterStats.NO_SCORE, CharacterStats.NO_SCORE);
        Assert(!s.HasStrength() && !s.HasConstitution(), "a stats object built with no Str and no Con has neither");
        Assert(s.STRMod == 0 && s.CONMod == 0, "STRMod and CONMod are +0", $"got {s.STRMod}, {s.CONMod}");
        Assert(!s.IsAbilityReducedToZero(AbilityType.STR) && !s.IsAbilityReducedToZero(AbilityType.CON),
            "IsAbilityReducedToZero is false for a missing score");
        Assert(!s.IsHelplessFromAbilityScore() && !s.IsComatoseFromAbilityScore(), "no helplessness or coma from a missing score");
        Assert(s.EffectiveStrengthScore == CharacterStats.NO_SCORE, "EffectiveStrengthScore stays NO_SCORE", "got " + s.EffectiveStrengthScore);
        Assert(s.MaxHP == 20, "hit points add no Constitution term (20 from the dice alone)", "got " + s.MaxHP);

        CharacterStats zero = BuildPcStats(10, 10);
        zero.ApplyAbilityDamage(AbilityType.CON, 10);
        Assert(zero.IsAbilityReducedToZero(AbilityType.CON), "a real Constitution damaged to 0 is a score of 0 (DMG p.290)");
    }

    private static void TestBonusesToANonabilityDoNothing()
    {
        Debug.Log("--- Bonuses and penalties to a missing score do nothing (MM p.312) ---");
        CharacterStats s = BuildPcStats(CharacterStats.NO_SCORE, CharacterStats.NO_SCORE);
        var owner = new object();
        s.Bonuses.Add(owner, BonusTarget.Strength, BonusType.Enhancement, 4, "test bull's strength");
        s.Bonuses.Add(owner, BonusTarget.Constitution, BonusType.Enhancement, 4, "test bear's endurance");
        int strDelta = s.SyncAbilityScoreWithBonuses(AbilityType.STR);
        int conDelta = s.SyncAbilityScoreWithBonuses(AbilityType.CON);
        Assert(strDelta == 0 && conDelta == 0 && s.STR == CharacterStats.NO_SCORE && s.CON == CharacterStats.NO_SCORE,
            "an enhancement bonus leaves a missing score missing", $"deltas {strDelta}/{conDelta}, STR {s.STR}, CON {s.CON}");
        s.Bonuses.RemoveOwner(owner);
        s.SyncAbilityScoreWithBonuses(AbilityType.STR);
        s.SyncAbilityScoreWithBonuses(AbilityType.CON);
        Assert(s.STR == CharacterStats.NO_SCORE && s.CON == CharacterStats.NO_SCORE, "its end leaves it missing too", $"STR {s.STR}, CON {s.CON}");
        Assert(s.NaturalAbilityScore(AbilityType.STR) == CharacterStats.NO_SCORE, "NaturalAbilityScore of a missing score is NO_SCORE");

        s.SetEnfeeblementStrengthPenalty(4);
        Assert(s.EnfeeblementStrengthPenalty == 0 && !s.IsHelplessFromAbilityScore(), "a Strength penalty (ray of enfeeblement) to no Strength does nothing",
            "got " + s.EnfeeblementStrengthPenalty);
        Assert(s.GrantInherentBonus(AbilityType.CON, 1) == -1 && s.CON == CharacterStats.NO_SCORE, "an inherent bonus cannot raise a missing score");

        Assert(s.ApplyAbilityDamage(AbilityType.STR, 3) == 0 && s.ApplyAbilityDrain(AbilityType.CON, 2) == 0,
            "CharacterStats takes no ability damage or drain to a missing score");
        Assert(s.GetAbilityDamage(AbilityType.STR) == 0 && s.GetAbilityDrain(AbilityType.CON) == 0, "nothing is recorded");

        CharacterStats living = BuildPcStats(12, 12);
        living.Bonuses.Add(owner, BonusTarget.Strength, BonusType.Enhancement, 4, "test bull's strength");
        Assert(living.SyncAbilityScoreWithBonuses(AbilityType.STR) == 4 && living.STR == 16, "a real score still takes the bonus", "STR " + living.STR);
    }

    private static void TestNoStrengthAttackUsesDexterity()
    {
        Debug.Log("--- A creature without Strength adds its Dexterity modifier to melee attacks (MM p.312, p.311) ---");
        CharacterStats s = BuildPcStats(CharacterStats.NO_SCORE, CharacterStats.NO_SCORE); // Dex 14: +2
        AttackCalculator.GetAttackAbilityModifier(s, null, false, out int mod, out string name);
        Assert(mod == 2 && name == "DEX(no Str)", "melee: DEX +2", $"got {mod} {name}");
        Assert(s.MeleeAttackAbilityModifier == 2, "MeleeAttackAbilityModifier = DEX without Strength");
        Assert(CombatCalculationService.MeleeTouchAttackBonus(s) == s.BaseAttackBonus + 2 + s.SizeModifier, "the melee touch attack adds DEX too");
        // The estimates and labels read the same rule as the roll (the AI's hit chances, the stat block, the PC panel).
        int estimate = s.BaseAttackBonus + 2 + s.SizeModifier + s.EffectAttackBonus + s.ConditionAttackPenalty;
        Assert(s.GetMeleeAttackBonus() == estimate, "GetMeleeAttackBonus adds DEX without Strength", $"got {s.GetMeleeAttackBonus()}, want {estimate}");
        Assert(s.AttackBonus == estimate, "AttackBonus adds DEX without Strength", $"got {s.AttackBonus}, want {estimate}");
        Assert(s.GetNaturalAttackBonus(null) == s.BaseAttackBonus + 2 + s.SizeModifier, "GetNaturalAttackBonus adds DEX without Strength", $"got {s.GetNaturalAttackBonus(null)}");

        CharacterStats strong = BuildPcStats(16, 12);
        AttackCalculator.GetAttackAbilityModifier(strong, null, false, out int strMod, out string strName);
        Assert(strMod == 3 && strName == "STR", "a creature with Strength still adds STR", $"got {strMod} {strName}");
    }

    // ── Spawns (Play mode) ──────────────────────────────────────────────────────────────────────────

    private static void TestEntriesSpawnAlive()
    {
        Debug.Log("--- The MM entries without Con (and Str) spawn alive, not helpless, at their MM hit points (CRE-044) ---");
        foreach (var e in Entries)
        {
            NPCDefinition def = NPCDatabase.Get(e.id);
            if (def == null) continue;
            CharacterController cc = Spawn(def.Clone(), e.id);
            try
            {
                CharacterStats s = cc.Stats;
                Assert(!cc.IsDead && s.CurrentHP == e.hp && s.TotalMaxHP == e.hp, $"{e.id} spawns alive with {e.hp} hp", Describe(cc));
                Assert(!cc.HasCondition(CombatConditionType.Helpless) && !cc.HasCondition(CombatConditionType.Unconscious),
                    $"{e.id} is not helpless or unconscious", Describe(cc));
                Assert(s.CONMod == 0 && s.FortitudeSave == e.fort, $"{e.id}: Fortitude {CharacterStats.FormatMod(e.fort)} with no Constitution term", Describe(cc));
                if (e.noStrength)
                {
                    AttackCalculator.GetAttackAbilityModifier(s, null, false, out int mod, out string name);
                    Assert(!s.HasStrength() && mod == s.DEXMod && name == "DEX(no Str)", $"{e.id}: its touch adds Dex {CharacterStats.FormatMod(s.DEXMod)}",
                        $"got {mod} {name}");
                }
            }
            finally
            {
                Cleanup(cc);
            }
        }
    }

    private static void TestClassedEntriesSpawnAlive()
    {
        Debug.Log("--- The lich and the vampire samples spawn alive with no Constitution penalty ---");
        foreach (var e in ClassedEntries)
        {
            NPCDefinition def = NPCDatabase.Get(e.id);
            if (def == null) continue;
            CharacterController cc = Spawn(def.Clone(), e.id);
            try
            {
                CharacterStats s = cc.Stats;
                Assert(!cc.IsDead && s.CurrentHP == e.hp && !cc.HasCondition(CombatConditionType.Helpless), $"{e.id} spawns alive with {e.hp} hp", Describe(cc));
                Assert(s.CONMod == 0 && s.FortitudeSave >= s.ClassFortSave, $"{e.id}: Fortitude has no Constitution penalty", Describe(cc));
            }
            finally
            {
                Cleanup(cc);
            }
        }
    }

    private static void TestCustomUndeadSpawnAlive()
    {
        Debug.Log("--- The custom undead store no Constitution and spawn alive ---");
        foreach (string id in CustomUndead)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            if (def == null) continue;
            CharacterController cc = Spawn(def.Clone(), id);
            try
            {
                Assert(!cc.IsDead && cc.Stats.CurrentHP > 0 && !cc.Stats.HasConstitution() && !cc.HasCondition(CombatConditionType.Helpless),
                    $"{id} spawns alive with no Con score", Describe(cc));
            }
            finally
            {
                Cleanup(cc);
            }
        }
    }

    private static void TestNoAbilityDamageOrDrain()
    {
        Debug.Log("--- Ability damage and drain to a missing score do nothing, for the controller too ---");
        NPCDefinition shadowDef = NPCDatabase.Get("shadow");
        if (shadowDef == null) return;
        CharacterController shadow = Spawn(shadowDef.Clone(), "shadow_damage");
        try
        {
            int hp = shadow.Stats.CurrentHP;
            shadow.ApplyAbilityDamage(AbilityType.STR, 4, "test");
            shadow.ApplyAbilityDrain(AbilityType.CON, 4, "test");
            CharacterStats s = shadow.Stats;
            Assert(s.GetAbilityDamage(AbilityType.STR) == 0 && s.GetAbilityDrain(AbilityType.CON) == 0 && s.STR == CharacterStats.NO_SCORE
                && s.CON == CharacterStats.NO_SCORE, "the shadow takes no Strength damage and no Constitution drain");
            Assert(!shadow.IsDead && s.CurrentHP == hp && !shadow.HasCondition(CombatConditionType.Helpless), "and stays alive and able", Describe(shadow));
            shadow.CheckAbilityScoreZeroEffects();
            Assert(!shadow.IsDead && !shadow.HasCondition(CombatConditionType.Helpless), "CheckAbilityScoreZeroEffects reads a missing score as no score", Describe(shadow));
            s.SetEnfeeblementStrengthPenalty(6);
            Assert(s.EnfeeblementStrengthPenalty == 0, "a ray of enfeeblement penalty does not apply to it");
        }
        finally
        {
            Cleanup(shadow);
        }

        NPCDefinition mummyDef = NPCDatabase.Get("mummy");
        if (mummyDef == null) return;
        CharacterController mummy = Spawn(mummyDef.Clone(), "mummy_damage");
        try
        {
            mummy.ApplyAbilityDamage(AbilityType.CON, 30, "test");
            Assert(!mummy.IsDead && mummy.Stats.GetAbilityDamage(AbilityType.CON) == 0, "the mummy takes no Constitution damage and lives", Describe(mummy));
        }
        finally
        {
            Cleanup(mummy);
        }
    }
}
}
