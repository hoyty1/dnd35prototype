using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 5 (R14 of docs/designs/npc_spellcasting_batch15.md; SPL-178, SPL-196): the Hit Dice pool of Sleep
/// (PHB p.280) and Deep Slumber (PHB p.217), SleepRules, the one rule the cast (GameManager.ResolveSleepSpell,
/// ResolveDeepSlumberSpell) and the AI's area aim (AreaAimSearch) read. Sleep's pool is a fixed 4 HD (no 4d4), the fewest
/// Hit Dice go first, equal Hit Dice by the count from the point of origin (not from the caster), Hit Dice that cannot pay
/// for the next creature are wasted, exact ties go by the creature's square (lower row, then column) and a creature immune
/// to sleep effects (an elf) is no candidate and costs nothing (delegated RAW readings, RULES_COVERAGE 4.1).
/// The Sleep and Summon Monster I-IV data of the same step are pinned here too (SPL-021, SPL-266, SPL-267). Either mode
/// (the controllers are plain components on new GameObjects, positioned without a grid).
/// </summary>
public static class SleepRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SLEEP RULES TESTS (batch 15 step 5) ======");

        SpellDatabase.Init();

        TestPools();
        TestPhbExample();
        TestHitDiceCap();
        TestTieByOriginCount();
        TestExactTieBySquare();
        TestControllersByOriginNotCaster();
        TestPoolCandidates();
        TestSummonMonsterData();

        Debug.Log($"====== Sleep Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static string Flags(bool[] taken)
    {
        var parts = new List<string>();
        for (int i = 0; i < taken.Length; i++)
            parts.Add(taken[i] ? "1" : "0");
        return string.Join("", parts);
    }

    private static bool[] Run(int[] hd, int[] counts, int pool, out int remaining)
    {
        List<int> order = SleepRules.Order(hd, counts);
        return SleepRules.Taken(hd, order, pool, out remaining);
    }

    private static void TestPools()
    {
        Assert(SleepRules.HitDicePoolFor(SpellDatabase.GetSpell(SpellNames.SLEEP)) == 4, "Sleep's pool is 4 HD (PHB p.280; was 4d4, SPL-178)");
        Assert(SleepRules.HitDicePoolFor(SpellDatabase.GetSpell(SpellNames.DEEP_SLUMBER)) == 10, "Deep Slumber's pool is 10 HD (PHB p.217)");
        Assert(SleepRules.HitDicePoolFor(SpellDatabase.GetSpell(SpellNames.COLOR_SPRAY)) == 0, "Color Spray has no Hit Dice pool");
        Assert(SleepRules.HitDicePoolFor(null) == 0, "No spell, no pool");
    }

    /// <summary>PHB p.280's example with whole Hit Dice (CRE-066 stores the rat's 1/4 HD as 1, so it is left out).</summary>
    private static void TestPhbExample()
    {
        // a kobold (1 HD), two gnolls (2 HD), an ogre (4 HD), all at the same count from the origin.
        int[] hd = { 4, 2, 1, 2 };
        int[] counts = { 1, 1, 1, 1 };
        bool[] taken = Run(hd, counts, SleepRules.SleepHitDicePool, out int remaining);
        Assert(Flags(taken) == "0110", "The kobold and the first gnoll sleep; the second gnoll and the ogre do not", Flags(taken));
        Assert(remaining == 1, "The 1 HD left cannot pay for the second gnoll and is wasted", "remaining=" + remaining);

        List<int> order = SleepRules.Order(hd, counts);
        Assert(order.Count == 4 && order[0] == 2 && order[3] == 0, "The fewest Hit Dice come first, the ogre last",
            string.Join(",", order));
    }

    private static void TestHitDiceCap()
    {
        bool[] fiveHd = Run(new[] { 5 }, new[] { 0 }, SleepRules.SleepHitDicePool, out int left5);
        Assert(!fiveHd[0] && left5 == 4, "A 5 HD creature is never affected by Sleep");

        bool[] fourHd = Run(new[] { 4 }, new[] { 0 }, SleepRules.SleepHitDicePool, out int left4);
        Assert(fourHd[0] && left4 == 0, "A lone 4 HD creature is affected and spends the whole pool");

        bool[] sixOnes = Run(new[] { 1, 1, 1, 1, 1, 1 }, new[] { 0, 1, 2, 3, 4, 5 }, SleepRules.SleepHitDicePool, out int left1);
        Assert(Flags(sixOnes) == "111100" && left1 == 0, "Of six 1 HD creatures only four sleep (4 HD, not up to 16)", Flags(sixOnes));

        bool[] deep = Run(new[] { 6, 5 }, new[] { 0, 1 }, SleepRules.DeepSlumberHitDicePool, out int leftDeep);
        Assert(Flags(deep) == "01" && leftDeep == 5, "Deep Slumber: the 5 HD creature first, then the 6 HD one does not fit the 5 left", Flags(deep));

        bool[] zero = Run(new[] { 0 }, new[] { 0 }, SleepRules.SleepHitDicePool, out int leftZero);
        Assert(zero[0] && leftZero == 3, "A creature of less than 1 HD costs 1 (CRE-066)");
    }

    private static void TestTieByOriginCount()
    {
        // Three 2 HD creatures, at counts 5, 1 and 3 from the origin: the pool of 4 takes the two nearest (SPL-196).
        bool[] taken = Run(new[] { 2, 2, 2 }, new[] { 5, 1, 3 }, SleepRules.SleepHitDicePool, out int remaining);
        Assert(Flags(taken) == "011" && remaining == 0, "Equal Hit Dice: the nearest to the point of origin first (PHB p.280)", Flags(taken));

        // Hit Dice still come before the count: a 1 HD creature far away goes before a 2 HD creature at the origin.
        List<int> order = SleepRules.Order(new[] { 2, 1 }, new[] { 0, 9 });
        Assert(order[0] == 1, "Fewer Hit Dice before a smaller count");
    }

    private static void TestExactTieBySquare()
    {
        List<int> plain = SleepRules.Order(new[] { 2, 2, 2 }, new[] { 2, 2, 2 });
        Assert(plain[0] == 0 && plain[1] == 1 && plain[2] == 2, "With no squares an exact tie keeps the input order",
            string.Join(",", plain));

        var squares = new[] { new Vector2Int(5, 3), new Vector2Int(4, 3), new Vector2Int(9, 1) };
        List<int> order = SleepRules.Order(new[] { 2, 2, 2 }, new[] { 2, 2, 2 }, squares);
        Assert(order[0] == 2 && order[1] == 1 && order[2] == 0,
            "An exact tie goes by the creature's square: the lower row first, then the lower column (delegated RAW reading)",
            string.Join(",", order));

        var shared = new[] { new Vector2Int(4, 4), new Vector2Int(4, 4) };
        List<int> same = SleepRules.Order(new[] { 1, 1 }, new[] { 1, 1 }, shared);
        Assert(same[0] == 0 && same[1] == 1, "Two creatures on one square (a rider and its mount) keep the input order",
            string.Join(",", same));

        List<int> hdFirst = SleepRules.Order(new[] { 2, 1 }, new[] { 1, 1 }, new[] { new Vector2Int(0, 0), new Vector2Int(9, 9) });
        Assert(hdFirst[0] == 1, "Hit Dice still come before the square");
    }

    private static CharacterController Creature(string name, int hitDice, Vector2Int square)
    {
        var stats = new CharacterStats(name: name, level: hitDice, characterClass: "Warrior", str: 10, dex: 10, con: 10, wis: 10,
            intelligence: 10, cha: 10, bab: 1, armorBonus: 0, shieldBonus: 0, damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 8, raceName: "Human");
        stats.CreatureType = "Humanoid";
        stats.HitDice = hitDice;
        var go = new GameObject("SleepRulesTests_" + name);
        CharacterController c = go.AddComponent<CharacterController>();
        c.Stats = stats;
        c.GridPosition = square;
        return c;
    }

    /// <summary>
    /// The count is from the point of origin, not from the caster (SPL-196): a caster at (0,0) aims the burst at the
    /// intersection (10,0); a 2 HD creature at (2,0) is next to the caster but 8 from the origin, one at (10,0) is 1 from
    /// it. With a pool of 2 the far one sleeps; with no recorded origin the old caster measure would pick the near one.
    /// </summary>
    private static void TestControllersByOriginNotCaster()
    {
        CharacterController nearCaster = null, nearOrigin = null;
        try
        {
            nearCaster = Creature("NearCaster", 2, new Vector2Int(2, 0));
            nearOrigin = Creature("NearOrigin", 2, new Vector2Int(10, 0));
            var origin = new GridIntersection(10, 0);
            var list = new List<CharacterController> { nearCaster, nearOrigin };

            Assert(SleepRules.CountFromOrigin(nearOrigin, origin, Vector2Int.zero) == 1, "The count from the origin to the square beside it is 1",
                "got " + SleepRules.CountFromOrigin(nearOrigin, origin, Vector2Int.zero));
            Assert(SleepRules.CountFromOrigin(nearCaster, origin, Vector2Int.zero) == 8, "The count from the origin to the square by the caster is 8",
                "got " + SleepRules.CountFromOrigin(nearCaster, origin, Vector2Int.zero));

            HashSet<CharacterController> byOrigin = SleepRules.TakenByPool(list, 2, origin, Vector2Int.zero);
            Assert(byOrigin.Count == 1 && byOrigin.Contains(nearOrigin), "With the origin, the creature nearest the origin sleeps (PHB p.280)");

            HashSet<CharacterController> fallback = SleepRules.TakenByPool(list, 2, null, Vector2Int.zero);
            Assert(fallback.Count == 1 && fallback.Contains(nearCaster), "With no recorded origin, the caster's square is the fallback");

            List<CharacterController> ordered = SleepRules.InPoolOrder(list, origin, Vector2Int.zero);
            Assert(ordered.Count == 2 && ordered[0] == nearOrigin, "InPoolOrder puts the creature nearest the origin first");
        }
        finally
        {
            if (nearCaster != null) Object.DestroyImmediate(nearCaster.gameObject);
            if (nearOrigin != null) Object.DestroyImmediate(nearOrigin.gameObject);
        }
    }

    /// <summary>
    /// The pool's candidates (SleepRules.IsPoolCandidate, the cast's and the AI's one test): an elf (racial immunity to
    /// sleep effects, PHB p.15) is no candidate and costs no Hit Dice (delegated RAW reading), a 5 HD creature is too many
    /// for Sleep but not for Deep Slumber, and a dead creature is none. Sleep cast on an elf (1 HD, nearest the origin), two
    /// 1 HD goblins and a 2 HD gnoll puts the goblins and the gnoll to sleep (4 HD); were the elf charged, the gnoll
    /// would be left out.
    /// </summary>
    private static void TestPoolCandidates()
    {
        var made = new List<CharacterController>();
        try
        {
            CharacterController elf = Creature("Elf", 1, new Vector2Int(10, 0));
            elf.Stats.Race = RaceDatabase.GetRace("Elf");
            CharacterController goblinA = Creature("GoblinA", 1, new Vector2Int(11, 0));
            CharacterController goblinB = Creature("GoblinB", 1, new Vector2Int(11, 1));
            CharacterController gnoll = Creature("Gnoll", 2, new Vector2Int(12, 0));
            CharacterController ogre = Creature("Ogre", 5, new Vector2Int(10, 1));
            CharacterController corpse = Creature("Corpse", 1, new Vector2Int(9, 0));
            made.AddRange(new[] { elf, goblinA, goblinB, gnoll, ogre, corpse });
            corpse.Stats.CurrentHP = -10;

            Assert(elf.Stats.Race != null && SpellUtilities.IsImmuneToSleepEffects(elf), "The test elf is immune to sleep effects");
            Assert(!SleepRules.IsPoolCandidate(elf, SleepRules.SleepHitDicePool), "An elf is no candidate for Sleep's pool");
            Assert(SleepRules.IsPoolCandidate(goblinA, SleepRules.SleepHitDicePool), "A 1 HD goblin is a candidate");
            Assert(!SleepRules.IsPoolCandidate(ogre, SleepRules.SleepHitDicePool), "A 5 HD creature is no candidate for Sleep (4 HD)");
            Assert(SleepRules.IsPoolCandidate(ogre, SleepRules.DeepSlumberHitDicePool), "A 5 HD creature is a candidate for Deep Slumber (10 HD)");
            Assert(corpse.Stats.IsDead && !SleepRules.IsPoolCandidate(corpse, SleepRules.SleepHitDicePool), "A dead creature is no candidate",
                "dead=" + corpse.Stats.IsDead);
            Assert(!SleepRules.IsPoolCandidate(null, SleepRules.SleepHitDicePool), "No creature, no candidate");

            var candidates = new List<CharacterController>();
            foreach (CharacterController c in made)
                if (SleepRules.IsPoolCandidate(c, SleepRules.SleepHitDicePool))
                    candidates.Add(c);
            HashSet<CharacterController> taken = SleepRules.TakenByPool(candidates, SleepRules.SleepHitDicePool, new GridIntersection(10, 0), Vector2Int.zero);
            Assert(taken.Count == 3 && taken.Contains(goblinA) && taken.Contains(goblinB) && taken.Contains(gnoll) && !taken.Contains(elf),
                "The elf costs nothing: both goblins and the gnoll sleep (4 HD)", "taken " + taken.Count);
        }
        finally
        {
            foreach (CharacterController c in made)
                if (c != null)
                    Object.DestroyImmediate(c.gameObject);
        }
    }

    /// <summary>Summon Monster I-IV (PHB p.285-286): unflagged, Close range, dismissible, on the bard list (SPL-021, SPL-266, SPL-267).</summary>
    private static void TestSummonMonsterData()
    {
        string[] ids = { SpellNames.SUMMON_MONSTER_1, SpellNames.SUMMON_MONSTER_2, SpellNames.SUMMON_MONSTER_3, SpellNames.SUMMON_MONSTER_4 };
        for (int i = 0; i < ids.Length; i++)
        {
            int level = i + 1;
            SpellData spell = SpellDatabase.GetSpell(ids[i]);
            Assert(spell != null, ids[i] + " exists");
            if (spell == null)
                continue;
            Assert(!spell.IsPlaceholder, ids[i] + " is not a placeholder (SPL-021)");
            Assert(spell.GetEffectiveRangeCategory() == SpellRangeCategory.Close, ids[i] + " has Close range (PHB p.285)",
                "got " + spell.GetEffectiveRangeCategory());
            Assert(spell.GetRangeSquaresForCasterLevel(3) == 6, ids[i] + " reaches 30 ft. at caster level 3",
                "got " + spell.GetRangeSquaresForCasterLevel(3));
            Assert(spell.IsDismissible, ids[i] + " is dismissible (D)");
            Assert(spell.ActionType == SpellActionType.FullRound, ids[i] + " takes 1 round to cast (a full-round action)");
            Assert(!spell.SpellResistanceApplies && !spell.AllowsSavingThrow, ids[i] + " has no save and no spell resistance");
            foreach (string cls in new[] { "Bard", "Cleric", "Sorcerer", "Wizard" })
                Assert(spell.IsAvailableFor(cls, level), $"{ids[i]} is {cls} {level} (PHB p.285-286)");
        }
    }
}
}
