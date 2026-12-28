using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Tests.Encounters
{
/// <summary>
/// ENC-042: the treasure after a fight is one roll on the DMG Table 3-5 row of that encounter's own Encounter Level
/// (DMG p.49, p.51-52), for the enemies overcome in it, whichever way: the same list as the XP award
/// (GameManager.GetDefeatedEnemiesForXP). Drives the game's own encounter setup (GameManager.SetupEnemyEncounter), its
/// victory snapshot, treasure roll and loot gathering on the scene's enemy pool: a dead creature an earlier, larger fight
/// left in a pool slot does not count again; a sleeping, knocked out, petrified or charmed enemy does; a petrified one keeps
/// its gear, which is stone too (PHB p.232); an enemy without a CR counts with the rating its XP award uses (CRE-035).
/// Play only (a scene GameManager and grid); the pool is left empty and hidden.
/// </summary>
public static class PostCombatTreasureTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== POST-COMBAT TREASURE TESTS (ENC-042) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Post-combat treasure tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            try
            {
                TestSecondFightCountsOnlyItsOwnEnemies(gm);
                TestEnemiesOvercomeAliveCount(gm);
                TestPetrifiedEnemyDeadBeforeTheVictoryKeepsItsGear(gm);
                TestEnemyWithoutChallengeRatingCounts(gm);
                TestNoEnemyNoTreasure(gm);
                TestOnCombatEndedCapturesBeforeTheCleanup();
            }
            finally
            {
                StartFight(gm);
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

    private static object Call(GameManager gm, string method, params object[] args)
    {
        MethodInfo m = typeof(GameManager).GetMethod(method, Private);
        if (m == null)
            throw new MissingMethodException("GameManager." + method);
        return m.Invoke(gm, args);
    }

    /// <summary>Sets up an encounter as the game does (every pool slot it does not use is hidden) and returns its enemies.</summary>
    private static List<CharacterController> StartFight(GameManager gm, params string[] enemyIds)
    {
        Call(gm, "ClearDefeatedEnemies"); // StartCombat's reset
        Call(gm, "SetupEnemyEncounter", enemyIds.ToList());
        return gm.NPCs.Take(enemyIds.Length).ToList();
    }

    private static void Capture(GameManager gm) => Call(gm, "CaptureDefeatedEnemiesSnapshotForXP", "PostCombatTreasureTests", true);

    private static int TreasureLevel(GameManager gm)
    {
        gm.GeneratePostCombatTreasure();
        return gm.LastGeneratedTreasure != null ? gm.LastGeneratedTreasure.EncounterLevel : 0;
    }

    /// <summary>The creatures whose carried gear the loot window offers.</summary>
    private static HashSet<CharacterController> LootedCreatures(GameManager gm)
    {
        var entries = new List<LootCollectionUI.LootStackEntry>();
        Call(gm, "GatherLootFromDefeatedEnemies", entries);
        return new HashSet<CharacterController>(entries.SelectMany(e => e.RemainingInstances).Select(i => i.SourceEnemy));
    }

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>Eight orc warriors (CR 1/2), then one ogre (CR 3) in the same session: the ogre's treasure is EL 3 (DMG p.49).</summary>
    private static void TestSecondFightCountsOnlyItsOwnEnemies(GameManager gm)
    {
        List<CharacterController> orcs = StartFight(gm, Enumerable.Repeat("orc_warrior", 8).ToArray());
        foreach (CharacterController orc in orcs)
            orc.Stats.CurrentHP = -10;
        Capture(gm);
        Assert(gm.GetDefeatedEnemiesForXP().Count == 8, "Control: the first fight's eight orcs are defeated",
            $"got {gm.GetDefeatedEnemiesForXP().Count}");

        CharacterController ogre = StartFight(gm, "ogre")[0];
        ogre.Stats.CurrentHP = -10;
        Assert(orcs.Skip(1).All(o => o.Stats != null && o.Stats.IsDead && !o.gameObject.activeInHierarchy),
            "Control: seven hidden pool slots still hold the first fight's dead orcs");
        Capture(gm);

        int el = TreasureLevel(gm);
        Assert(el == 3, "One ogre after eight orcs gives EL 3 treasure (DMG p.49, p.51)", $"got EL {el}");

        HashSet<CharacterController> looted = LootedCreatures(gm);
        Assert(looted.Count == 1 && looted.Contains(ogre), "Only the ogre's gear is offered, not gear left on the first fight's orcs",
            $"got {looted.Count} creatures");

        long before = gm.TotalEncounterXPDefeated;
        gm.RegisterCombatLoopCompletion(0);
        long added = gm.TotalEncounterXPDefeated - before;
        Assert(added == ChallengeRatingUtils.GetXpForCr(3f), "The session statistic adds only the ogre", $"added {added}");
    }

    /// <summary>
    /// Four ogres overcome without reaching 0 hit points: asleep, knocked out by nonlethal damage, petrified and charmed by a
    /// party member. EL 3 + 4 = 7 (DMG p.49, Table 3-1: four CR 3 creatures); all but the petrified one give up their gear.
    /// </summary>
    private static void TestEnemiesOvercomeAliveCount(GameManager gm)
    {
        List<CharacterController> ogres = StartFight(gm, "ogre", "ogre", "ogre", "ogre");
        CharacterController asleep = ogres[0], knockedOut = ogres[1], stone = ogres[2], charmed = ogres[3];
        var go = new GameObject("ENC042_Charmer");
        go.AddComponent<SpriteRenderer>();
        CharacterController charmer = go.AddComponent<CharacterController>();
        charmer.Init(new CharacterStats("ENC042 Charmer", 5, "Wizard", 10, 10, 10, 10, 16, 10, 2, 0, 0, 4, 1, 0, 6, 1, 4),
            new Vector2Int(0, 19), null, null);
        charmer.SetTeam(CharacterTeam.Player);
        try
        {
            asleep.ApplyConditionDirect(CombatConditionType.Asleep, -1, "PostCombatTreasureTests");
            knockedOut.Stats.ApplyNonlethalDamage(knockedOut.Stats.CurrentHP + 1);
            stone.ApplyConditionDirect(CombatConditionType.Petrified, -1, "PostCombatTreasureTests");
            gm.ApplyCondition(charmed, CombatConditionType.Charmed, -1, charmer);
            Assert(ogres.All(o => o.Stats.CurrentHP > 0), "Control: all four ogres have hit points left");

            Capture(gm);
            Assert(gm.GetDefeatedEnemiesForXP().Count == 4, "All four count as overcome for XP",
                $"got {gm.GetDefeatedEnemiesForXP().Count}");
            int el = TreasureLevel(gm);
            Assert(el == 7, "Four CR 3 enemies overcome alive give EL 7 treasure (DMG p.49, p.51)", $"got EL {el}");

            stone.RemoveConditionDirect(CombatConditionType.Petrified); // as OnCombatEnded's cleanup does before the loot step
            HashSet<CharacterController> looted = LootedCreatures(gm);
            Assert(looted.Contains(asleep) && looted.Contains(knockedOut), "The sleeping and the knocked out ogre's gear is offered (DMG p.51)");
            Assert(looted.Contains(charmed), "The charmed ogre's gear is offered (delegated RAW reading 2026-12-23)");
            Assert(!looted.Contains(stone), "The petrified ogre's gear is stone and not offered (PHB p.232)");
        }
        finally
        {
            Tests.Utilities.TestHelpers.DestroyCharacters(charmer);
        }
    }

    /// <summary>
    /// A petrified ogre at -9 bleeds to death while the fight goes on; its death ends its conditions, but its body and gear
    /// are still stone (PHB p.232). Its ally, dead of the same rolls, was never petrified.
    /// </summary>
    private static void TestPetrifiedEnemyDeadBeforeTheVictoryKeepsItsGear(GameManager gm)
    {
        List<CharacterController> ogres = StartFight(gm, "ogre", "ogre");
        CharacterController stone = ogres[0], flesh = ogres[1];
        stone.ApplyConditionDirect(CombatConditionType.Petrified, -1, "PostCombatTreasureTests");
        foreach (CharacterController ogre in ogres)
        {
            // One roll in ten stabilizes it: heal it and drop it again until a dying roll kills it.
            for (int i = 0; i < 200 && !ogre.Stats.IsDead; i++)
            {
                ogre.Stats.CurrentHP = 1;
                ogre.Stats.CurrentHP = -9;
                Call(gm, "ProcessEndOfTurnHPState", ogre, true);
            }
        }
        Assert(ogres.All(o => o.Stats.IsDead) && !stone.HasConditionDirect(CombatConditionType.Petrified),
            "Control: both ogres died of their dying rolls, which ended the petrified condition");

        Capture(gm);
        HashSet<CharacterController> looted = LootedCreatures(gm);
        Assert(!looted.Contains(stone), "The gear of an ogre that died petrified before the victory is stone and not offered (PHB p.232)");
        Assert(looted.Contains(flesh), "Its ally's gear is offered");
    }

    /// <summary>Two CR 3 enemies, one with its rating blank: both count, the blank one as its XP award rates it (CRE-035).</summary>
    private static void TestEnemyWithoutChallengeRatingCounts(GameManager gm)
    {
        List<CharacterController> ogres = StartFight(gm, "ogre", "ogre");
        foreach (CharacterController ogre in ogres)
        {
            ogre.Stats.ChallengeRating = "";
            ogre.Stats.CurrentHP = -10;
        }
        Capture(gm);
        int cr = Mathf.RoundToInt(ExperienceCalculator.PreviewXPForCombat(null, gm.GetDefeatedEnemiesForXP()).Awards[0].ChallengeRating);
        int el = TreasureLevel(gm);
        Assert(cr > 1 && el == cr + 2, "Two enemies without a CR give the EL of their XP ratings + 2, not EL 1 (DMG p.49)",
            $"rating {cr}, got EL {el}");
    }

    private static void TestNoEnemyNoTreasure(GameManager gm)
    {
        StartFight(gm, "ogre");
        Capture(gm);
        Assert(gm.GeneratePostCombatTreasure() == null && gm.LastGeneratedTreasure == null,
            "With no enemy overcome there is no treasure, and the last fight's result is not kept");
    }

    /// <summary>
    /// OnCombatEnded ends every condition; it must note the overcome enemies first, or a sleeping or charmed one gives neither
    /// XP nor treasure on that route. Source check: running the route here would open the loot window.
    /// </summary>
    private static void TestOnCombatEndedCapturesBeforeTheCleanup()
    {
        string code = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/_Core/GameManager.cs"));
        int start = code.IndexOf("private void OnCombatEnded()", StringComparison.Ordinal);
        int capture = start >= 0 ? code.IndexOf("CaptureDefeatedEnemiesSnapshotForXP(", start, StringComparison.Ordinal) : -1;
        int cleanup = start >= 0 ? code.IndexOf("CleanupOnCombatEnd(", start, StringComparison.Ordinal) : -1;
        int loot = start >= 0 ? code.IndexOf("BeginPostCombatLootCollection();", start, StringComparison.Ordinal) : -1;
        Assert(capture > start && start >= 0 && cleanup > capture && loot > cleanup,
            "OnCombatEnded captures the defeated enemies before it clears their conditions, then collects the loot",
            $"(capture={capture} cleanup={cleanup} loot={loot})");
    }
}
}
