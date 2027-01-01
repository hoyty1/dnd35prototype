#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using DND35e.Treasure;
using Tests.Scenarios;
using Tests.Utilities;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Tests.Encounters
{
/// <summary>
/// The stages after a won fight (GameManager.RunPostFight; gameplay loop step 5) with a decider that opens no window: their
/// order, what each has done when the next question is asked, answers that come later or twice, the gate, a fight without a
/// defeated enemy, who shares the XP, and the order of the dice. The player's windows themselves are played by the
/// campaign/* scenarios, but for the level-up windows, whose order is checked here. Play only (a scene GameManager and
/// grid): the party and enemy lists hold the suite's own characters while it runs, and the session is put back afterwards.
/// </summary>
public static class PostFightFlowTests
{
    private const string AllStages = "gate, loot, XP, level-ups, finished";

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== POST FIGHT FLOW TESTS (gameplay loop step 5) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Post-fight flow tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepSession(() =>
            {
                TestStagesInOrder(gm);
                TestAnswersThatComeLater(gm);
                TestGateAnsweredNo(gm);
                TestWithoutRest(gm);
                TestNoDefeatedEnemy(gm);
                TestWhoSharesTheXP(gm);
                TestOrderOfDice(gm);
                TestNoLootWindow(gm);
                TestLevelUpWindows(gm);
                TestLevelUpsAfterCreation(gm);
            });
            Random.state = dice;
            TestDecidersAtTheGate();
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

    /// <summary>Writes down each question and answers it at once, or keeps the answer in <see cref="Pending"/> when <see cref="Later"/>.</summary>
    private sealed class Recorder : IPostFightDecider
    {
        public readonly List<string> Asked = new List<string>();
        public bool Gate = true, Later;
        public Action Pending;
        public Action<PostFightContext> OnGate, OnLoot, OnExperience, OnLevelUps, OnEnd;

        public bool IsSynchronous => !Later;
        public string Stages => string.Join(", ", Asked);

        private void Ask(string stage, Action<PostFightContext> look, PostFightContext ctx, Action answer)
        {
            Asked.Add(stage);
            look?.Invoke(ctx);
            Pending = answer;
            if (!Later)
                answer();
        }

        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) => Ask("gate", OnGate, ctx, () => run(Gate));
        public IAftermathDecider Aftermath => AftermathPolicy.Instance;
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) => Ask("loot", OnLoot, ctx, done);
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) => Ask("XP", OnExperience, ctx, done);
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => Ask("level-ups", OnLevelUps, ctx, done);

        public void OnFinished(GameManager gm, PostFightContext ctx)
        {
            Asked.Add("finished");
            OnEnd?.Invoke(ctx);
        }
    }

    private static CharacterController Make(string name, CharacterTeam team)
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        var go = new GameObject("PostFightFlow_" + name);
        go.AddComponent<SpriteRenderer>();
        CharacterController c = go.AddComponent<CharacterController>();
        CharacterStats stats = TestHelpers.CreateStats(name, 1, "Fighter", bab: 1);
        c.Init(stats, new Vector2Int(-1, -1), null, null);
        c.SetTeam(team);
        go.AddComponent<InventoryComponent>().Init(stats);
        (c.StatusEffectManager ?? go.AddComponent<StatusEffectManager>()).Init(stats);
        return c;
    }

    /// <summary>
    /// A won fight of two 1st-level heroes, each 3 hit points short, the first 100 XP short of 2nd level, against two enemies
    /// of CR 1 with a longsword each: the first is dead, the second stands.
    /// </summary>
    private static void WithFight(GameManager gm, Action<CharacterController[], CharacterController[]> test)
    {
        var party = new[] { Make("First", CharacterTeam.Player), Make("Second", CharacterTeam.Player) };
        var enemies = new[] { Make("Enemy", CharacterTeam.Enemy), Make("Late Enemy", CharacterTeam.Enemy) };
        foreach (CharacterController hero in party)
            hero.Stats.CurrentHP -= 3;
        party[0].Stats.ExperiencePoints = ExperienceCalculator.GetXPForLevel(2) - 100;
        foreach (CharacterController enemy in enemies)
        {
            enemy.Stats.ChallengeRating = "1";
            enemy.InventoryComp.CharacterInventory.AddItem(new ItemData { Id = ItemIDs.LONGSWORD, Name = "Longsword", Type = ItemType.Weapon });
        }
        enemies[0].Stats.CurrentHP = -10;

        var sceneParty = new List<CharacterController>(gm.PCs);
        var sceneEnemies = new List<CharacterController>(gm.NPCs);
        gm.PCs.Clear();
        gm.PCs.AddRange(party);
        gm.NPCs.Clear();
        gm.NPCs.AddRange(enemies);
        try
        {
            test(party, enemies);
        }
        finally
        {
            gm.PCs.Clear();
            gm.PCs.AddRange(sceneParty);
            gm.NPCs.Clear();
            gm.NPCs.AddRange(sceneEnemies);
            TestHelpers.DestroyCharacters(party);
            TestHelpers.DestroyCharacters(enemies);
        }
    }

    private static PostFightContext Context(params CharacterController[] fighters) => new PostFightContext { Fighters = fighters.ToList() };

    private static bool Wounded(CharacterController c) => c.Stats.CurrentHP == c.Stats.TotalMaxHP - 3;

    private static LevelUpUI LevelUpWindow() => Object.FindObjectsByType<LevelUpUI>(FindObjectsInactive.Include).FirstOrDefault();

    private static LootCollectionUI.LootItemInstance SwordOf(PostFightContext ctx, CharacterController enemy)
        => ctx.Loot.SelectMany(s => s.RemainingInstances).FirstOrDefault(i => i.SourceEnemy == enemy && i.Item.Id == ItemIDs.LONGSWORD);

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>What each stage has done, and has not done yet, when the next question is asked.</summary>
    private static void TestStagesInOrder(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            CharacterController first = party[0], second = party[1];
            int xp = first.Stats.ExperiencePoints, gold = gm.PartyGold, fights = gm.CompletedCombatCount, looted = gm.TotalLootItemsCollected, stash = 0;
            var decider = new Recorder
            {
                OnGate = ctx =>
                {
                    stash = gm.PartyStash.Count;
                    Assert(ctx.Treasure != null && ctx.CoinsGp == ctx.Treasure.CoinsGPValue && gm.PartyGold == gold + ctx.CoinsGp,
                        "At the gate the treasure is rolled and its coins are in the purse", $"({gold} -> {gm.PartyGold})");
                    Assert(SwordOf(ctx, enemies[0]) != null && SwordOf(ctx, enemies[1]) == null, "The gear of the dead enemy is in the loot, that of the standing one is not");
                    Assert(gm.WaitingForLootCollection && !gm.PartyStash.IsLocked, "The game waits for the loot, and the stash is open");
                    Assert(!ctx.AftermathRan && ctx.Experience == null && first.Stats.ExperiencePoints == xp && party.All(Wounded),
                        "Before the gate no creature is touched: no XP, no healing, no aftermath");
                },
                OnLoot = ctx =>
                {
                    Assert(ctx.AftermathRan, "A gate answered yes runs the aftermath, before the loot");
                    LootCollectionUI.LootItemInstance sword = SwordOf(ctx, enemies[0]);
                    bool once = gm.TakeLoot(ctx, sword), twice = gm.TakeLoot(ctx, sword);
                    Assert(once && !twice && ctx.LootedCount == 1 && gm.PartyStash.Count == stash + 1 && gm.PartyStash.GetItems().Contains(sword.Item),
                        "An item goes into the stash once and is counted once", $"({once}, {twice}, {ctx.LootedCount}, stash {stash} -> {gm.PartyStash.Count})");
                },
                OnExperience = ctx =>
                {
                    Assert(!gm.WaitingForLootCollection, "After the loot the game waits for it no more");
                    Assert(ctx.Experience != null && first.Stats.ExperiencePoints == xp + 150 && second.Stats.ExperiencePoints == 150,
                        "The XP is credited when it is shown: 150 for each of two of 1st level against CR 1 (DMG p.38)",
                        $"({first.Stats.ExperiencePoints - xp}, {second.Stats.ExperiencePoints})");
                    Assert(party.All(Wounded), "Nobody has rested yet");
                },
                OnLevelUps = ctx => Assert(ctx.LevelledUp.SequenceEqual(new[] { first }) && party.All(Wounded),
                    "Only the hero who gained a level is asked about it, before the rest", string.Join(", ", ctx.LevelledUp.Select(c => c.Stats.CharacterName))),
                OnEnd = ctx => Assert(party.All(c => c.Stats.CurrentHP == c.Stats.TotalMaxHP) && !gm.WaitingForLootCollection && !enemies[1].gameObject.activeSelf,
                    "What comes next is asked after the rest and the reset")
            };
            gm.Harness_RunPostFight(Context(party), decider);
            Assert(decider.Stages == AllStages, "The stages run in order, each once", decider.Stages);
            Assert(gm.CompletedCombatCount == fights + 1 && gm.TotalLootItemsCollected == looted + 1, "The session counts one fight and one item more");
        });
    }

    private static void TestAnswersThatComeLater(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            var decider = new Recorder { Later = true };
            gm.Harness_RunPostFight(Context(party), decider);
            var seen = new List<string> { decider.Stages };
            Action first = decider.Pending;
            for (int i = 0; i < 4; i++)
            {
                Action answer = decider.Pending;
                answer();
                seen.Add(decider.Stages);
            }
            Assert(string.Join(" | ", seen) == "gate | gate, loot | gate, loot, XP | gate, loot, XP, level-ups | " + AllStages,
                "The flow waits at each question until it is answered", string.Join(" | ", seen));
            int xp = party[1].Stats.ExperiencePoints;
            party[1].Stats.CurrentHP -= 3;
            first();
            decider.Pending();
            Assert(decider.Stages == AllStages && party[1].Stats.ExperiencePoints == xp && Wounded(party[1]),
                "A second answer to a question already answered does nothing", decider.Stages);
        });
    }

    private static void TestGateAnsweredNo(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            PostFightContext ctx = Context(party);
            var decider = new Recorder { Gate = false };
            gm.Harness_RunPostFight(ctx, decider);
            Assert(!ctx.AftermathRan && decider.Stages == AllStages && !party.Any(Wounded), "A gate answered no leaves out the aftermath only", decider.Stages);
        });
    }

    /// <summary>
    /// FullRest false (gameplay loop step 8): the same stages, but the party carries on as the fight left it. It still leaves
    /// the field: each member on it stands on his start square with a fresh turn, without a started action or a poison.
    /// </summary>
    private static void TestWithoutRest(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            CharacterController first = party[0], second = party[1];
            first.Stats.TurnUndeadAttemptsUsedToday = 1;
            first.Stats.TempHP = 4;
            gm.ApplyCondition(first, CombatConditionType.Shaken, 10, enemies[1]);
            first.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.SHIELD_OF_FAITH).Clone(), "Wizard", 5);
            first.CommitStandardAction();
            second.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload, CompletionTurnReached = true };
            second.ActivePoisons.Add(new ActivePoison(PoisonDatabase.GetPoison("medium_spider_venom")));
            int rests = RingUseTracker.Instance.RestsSinceWeeklyReset;
            PostFightContext ctx = Context(party);
            ctx.FullRest = false;
            var logged = new List<string>();
            Text panel = gm.CombatUI != null ? gm.CombatUI.PC1HPText : null;
            var decider = new Recorder { OnLevelUps = c => { if (panel != null) panel.text = "not refreshed"; } };
            Action<string> before = ScenarioHooks.CombatLog;
            ScenarioHooks.CombatLog = logged.Add;
            try { gm.Harness_RunPostFight(ctx, decider); }
            finally { ScenarioHooks.CombatLog = before; }
            Assert(decider.Stages == AllStages && !enemies[1].gameObject.activeSelf && gm.CurrentPhase == GameManager.TurnPhase.CombatOver,
                "Without a rest the stages are the same, and the reset runs", decider.Stages);
            Assert(party.All(Wounded) && first.Stats.TempHP == 4 && first.Stats.TurnUndeadAttemptsUsedToday == 1
                   && first.HasCondition(CombatConditionType.Shaken) && first.StatusEffectManager.HasEffect(SpellNames.SHIELD_OF_FAITH)
                   && RingUseTracker.Instance.RestsSinceWeeklyReset == rests,
                "Without a rest wounds, temporary hit points, spent uses, conditions and spells stay, and no rest is counted",
                $"({first.Stats.CurrentHP} and {second.Stats.CurrentHP} hp, {first.Stats.TempHP} temporary, {first.Stats.TurnUndeadAttemptsUsedToday} used)");
            Assert(first.GridPosition == new Vector2Int(3, 6) && second.GridPosition == new Vector2Int(3, 9) && first.Actions.HasStandardAction,
                "Without a rest each stands on his start square all the same, with a fresh turn", $"({first.GridPosition}, {second.GridPosition})");
            Assert(second.StartedFullRound == null && !logged.Any(l => l.Contains("lapses")) && second.ActivePoisons.Count == 0,
                "Without a rest a started action is dropped, not lost, and a poison ends all the same", string.Join(" / ", logged));
            Assert(panel != null && panel.text != "not refreshed", "Without a rest the panels are refreshed all the same", panel != null ? panel.text : "no panel");
        });
    }

    private static void TestNoDefeatedEnemy(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            gm.NPCs.Remove(enemies[0]);
            PostFightContext ctx = Context(party);
            int gold = gm.PartyGold;
            var decider = new Recorder();
            gm.Harness_RunPostFight(ctx, decider);
            Assert(ctx.Treasure == null && ctx.Converted == null && gm.PartyGold == gold
                   && ctx.Loot.SelectMany(l => l.RemainingInstances).All(i => i.SourceType == LootCollectionUI.LootSourceType.Ground), // another suite's item may lie on the map
                "Without a defeated enemy there is no treasure, and no gear but what lies on the ground", $"({ctx.Loot.Count} stacks)");
            Assert(ctx.Experience == null && decider.Stages == "gate, loot, finished" && !party.Any(Wounded), "Nor XP, but the party rests all the same", decider.Stages);
        });
    }

    private static void TestWhoSharesTheXP(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            PostFightContext ctx = Context(party[1]);
            gm.Harness_RunPostFight(ctx, new Recorder());
            Assert(party[1].Stats.ExperiencePoints == 300 && party[0].Stats.ExperiencePoints == ExperienceCalculator.GetXPForLevel(2) - 100,
                "The XP goes to the ones who fought, not to every party member on the map", $"({party[1].Stats.ExperiencePoints})");
        });
        WithFight(gm, (party, enemies) =>
        {
            PostFightContext ctx = Context(party);
            var decider = new Recorder { OnLoot = c => enemies[1].Stats.CurrentHP = -10 };
            gm.Harness_RunPostFight(ctx, decider);
            Assert(ctx.Experience != null && ctx.Experience.Awards.Count == 2 && party[1].Stats.ExperiencePoints == 300,
                "An enemy that dies between the victory and the XP counts too", $"({ctx.Experience?.Awards.Count} awards, {party[1].Stats.ExperiencePoints} XP)");
        });
    }

    /// <summary>The treasure is rolled first, then the gems and art are appraised, with nothing between them.</summary>
    private static void TestOrderOfDice(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            string Items(IEnumerable<ItemData> items) => string.Join(", ", items.Select(i => i.Name + " " + i.AppraisedValueGp));
            int seed = 0;
            TreasureResult rolled;
            do
            {
                Random.InitState(++seed);
                rolled = TreasureGenerator.Generate(1);
            } while ((rolled.CoinsGPValue == 0 || rolled.Gems.Count + rolled.ArtObjects.Count == 0) && seed < 5000);
            string expected = Items(TreasureItemConverter.ConvertAll(rolled, party.ToList()).Items);
            Assert(rolled.CoinsGPValue > 0 && expected.Length > 0, "Control: a treasure of encounter level 1 with coins and gems or art", $"(seed {seed})");

            PostFightContext ctx = Context(party);
            string looted = null;
            var decider = new Recorder { OnGate = c => looted = Items(c.Loot.Where(s => s.SourceGroupKey == "treasure:hoard").SelectMany(s => s.RemainingInstances).Select(i => i.Item)) };
            Random.InitState(seed);
            gm.Harness_RunPostFight(ctx, decider);
            Assert(ctx.Treasure.TotalGPValue == rolled.TotalGPValue && ctx.CoinsGp == rolled.CoinsGPValue && Items(ctx.Converted.Items) == expected,
                "The dice go to the treasure, then to the appraisal", $"({expected} / {Items(ctx.Converted.Items)})");
            // The loot list is sorted before the treasure is added, and the treasure keeps its own order.
            Assert(looted == expected, "Every item of the treasure is in the loot", looted);
        });
    }

    /// <summary>Without a canvas the loot window cannot be built: the player's decider says so and goes on.</summary>
    private static void TestNoLootWindow(GameManager gm)
    {
        LootCollectionUI window = gm.LootCollectionUI;
        CombatUI log = gm.CombatUI; // on the canvas that is switched off
        List<GameObject> hidden = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Select(c => c.gameObject).ToList();
        int answers = 0;
        try
        {
            gm.LootCollectionUI = null;
            gm.CombatUI = null;
            hidden.ForEach(c => c.SetActive(false));
            UiPostFightDecider.Instance.ChooseLoot(gm, new PostFightContext(), () => answers++);
        }
        finally
        {
            hidden.ForEach(c => c.SetActive(true));
            gm.LootCollectionUI = window;
            gm.CombatUI = log;
        }
        Assert(answers == 1, "A loot window that cannot be built does not stop the game", $"({answers} answers)");
    }

    /// <summary>The player's decider shows the level-up window for one hero after the other, and goes on after the last.</summary>
    private static void TestLevelUpWindows(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            LevelUpUI before = LevelUpWindow(), window = null;
            int answers = 0;
            try
            {
                UiPostFightDecider.Instance.RunLevelUps(gm, new PostFightContext { LevelledUp = party.ToList() }, () => answers++);
                window = LevelUpWindow();
                CharacterController one = window != null ? window.Harness_Shown : null;
                Assert(one == party[0] && answers == 0, "The level-up window opens for the first hero, and the flow waits");
                if (one == null)
                    return;
                window.Harness_SkipCharacter();
                Assert(window.Harness_Shown == party[1] && answers == 0, "Then for the second");
                window.Harness_SkipCharacter();
                Assert(window.Harness_Shown == null && answers == 1, "After the last one the flow goes on, once", $"({answers} answers)");
            }
            finally
            {
                if (window != null && window != before)
                    Object.DestroyImmediate(window.gameObject);
            }
        });
    }

    /// <summary>After character creation the levels still waiting are taken first, then the encounter list opens.</summary>
    private static void TestLevelUpsAfterCreation(GameManager gm)
    {
        WithFight(gm, (party, enemies) =>
        {
            ILevelUpDecider before = ScenarioHooks.LevelUpDecider;
            try
            {
                ScenarioHooks.LevelUpDecider = new CampaignPolicy();
                party[1].Stats.Level = 2;
                party[1].Stats.PendingLevelUps = 1;
                bool waited = gm.WaitingForEncounterSelection;
                gm.Harness_RunCreationLevelUps();
                Assert(party[1].Stats.PendingLevelUps == 0 && party[1].Stats.GetClassLevel("Fighter") == 2 && party[0].Stats.GetClassLevel("Fighter") == 1
                       && !waited && gm.WaitingForEncounterSelection, "After character creation the waiting levels are taken, then the encounter list opens",
                    $"({party[1].Stats.PendingLevelUps} pending, fighter {party[1].Stats.GetClassLevel("Fighter")}, list {waited} -> {gm.WaitingForEncounterSelection})");
            }
            finally
            {
                ScenarioHooks.LevelUpDecider = before;
                gm.EncounterSelectionUI?.Close();
            }
        });
    }

    /// <summary>Who says yes, no and "wait" at the gate: the player's windows, a job of one fight, a campaign's leg.</summary>
    private static void TestDecidersAtTheGate()
    {
        var answers = new List<bool>();
        UiPostFightDecider.Instance.AskAftermath(null, null, answers.Add);
        var ctx = new PostFightContext();
        new HarnessPostFightDecider(campaign: false).AskAftermath(null, ctx, answers.Add);
        Assert(answers.SequenceEqual(new[] { true, false }) && ctx.FullRest, "In play the aftermath runs at once; after a job of one fight it does not run");

        var leg = new HarnessPostFightDecider(campaign: true);
        bool early = leg.OpenGate();
        leg.AskAftermath(null, ctx, answers.Add);
        bool rests = ctx.FullRest, waited = answers.Count == 2, opened = leg.OpenGate(), again = leg.OpenGate();
        Assert(!early && waited && opened && !again && answers.Count == 3 && answers[2], "A campaign's leg waits until the runner opens the gate, once");

        var onward = new PostFightContext();
        new HarnessPostFightDecider(campaign: true, fullRest: false).AskAftermath(null, onward, answers.Add);
        var policy = new PostFightContext();
        new PolicyPostFightDecider(null, fullRest: false).AskAftermath(null, policy, answers.Add);
        Assert(rests && !onward.FullRest && !policy.FullRest, "A leg's decider says whether the party rests, with the windows and with the policy");
    }
}
}
#endif
