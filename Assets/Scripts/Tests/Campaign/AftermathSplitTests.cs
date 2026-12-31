#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// The three groups of the rest after a fight, each alone (GameManager.Rest.cs; gameplay loop step 26): what ends with the
/// battlefield, what only the full restore gives, and the start square with a fresh turn; that the groups run in this order;
/// and that the full restore lifts a curse, penalty and record together, as Remove Curse does (PHB p.203, p.270).
/// What the whole rest does to each single value is Tests.Encounters.BetweenFightsTests; its field effects and summons in a
/// real fight are the rules/gl-rest-* scenarios. Play only (a scene GameManager and grid). The party list holds the suite's
/// own characters while it runs.
/// </summary>
public static class AftermathSplitTests
{
    private static readonly AbilityType[] Abilities = { AbilityType.STR, AbilityType.DEX, AbilityType.CON, AbilityType.INT, AbilityType.WIS, AbilityType.CHA };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== AFTERMATH SPLIT TESTS (gameplay loop step 26) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Aftermath split tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            TestGroupsOneByOne(gm);
            TestRestoreAlone(gm);
            TestSquaresAfterTheRestore(gm, "The whole rest", gm.Harness_RestorePartyAfterCombat);
            TestSquaresAfterTheRestore(gm, "The three groups", () =>
            {
                gm.Harness_EndBattlefield();
                gm.Harness_MakePartyFresh();
                gm.Harness_ReadyForNextFight();
            });
            TestAbilityCurses(gm);
            TestOtherCurses(gm);
            TestWhoseCursesStay(gm);
            TestCurseWhenTheTurnOrderRunsDry(gm);
            Random.state = dice;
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

    internal static CharacterController Make(string name, string characterClass = "Fighter", int wis = 14, CharacterTeam team = CharacterTeam.Player)
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        var go = new GameObject("AftermathSplit_" + name);
        go.AddComponent<SpriteRenderer>();
        CharacterController c = go.AddComponent<CharacterController>();
        CharacterStats stats = TestHelpers.CreateStats(name, 5, characterClass, str: 14, dex: 12, con: 14, wis: wis, intelligence: 16, cha: 16, bab: 2);
        stats.EnsureMulticlassDataInitialized();
        c.Init(stats, new Vector2Int(-1, -1), null, null);
        c.SetTeam(team);
        go.AddComponent<InventoryComponent>().Init(stats);
        if (stats.IsSpellcaster)
            go.AddComponent<SpellcastingComponent>().Init(stats);
        (c.StatusEffectManager ?? go.AddComponent<StatusEffectManager>()).Init(stats);
        return c;
    }

    /// <summary>
    /// Runs <paramref name="test"/> with <paramref name="party"/> in place of the scene's party, then puts that back and destroys
    /// them and the <paramref name="outsiders"/>, whatever the test did.
    /// </summary>
    internal static void WithParty(GameManager gm, CharacterController[] party, Action test, params CharacterController[] outsiders)
    {
        var scene = new List<CharacterController>(gm.PCs);
        gm.PCs.Clear();
        gm.PCs.AddRange(party);
        try
        {
            test();
        }
        finally
        {
            gm.PCs.Clear();
            gm.PCs.AddRange(scene);
            CharacterController[] all = party.Concat(outsiders).ToArray();
            foreach (CharacterController c in all)
                CurseTracker.ClearForCharacter(c);
            TestHelpers.DestroyCharacters(all);
        }
    }

    internal static SpellData Spell(string id) => SpellDatabase.GetSpell(id).Clone();

    internal static void Put(GameManager gm, CharacterController c, int x, int y) => c.MoveToCell(gm.Grid.GetCell(x, y), markAsMoved: false);

    private static bool Stands(GameManager gm, CharacterController c, int x, int y) => gm.Grid.GetCell(x, y).ContainsOccupant(c);

    /// <summary>A Bestow Curse that lands, through the game's own handler, with the dice that give <paramref name="kind"/> (0 an ability, 1 the -4, 2 lost actions) and <paramref name="ability"/>.</summary>
    internal static void Curse(GameManager gm, CharacterController caster, CharacterController target, int kind, int ability = 0)
    {
        int seed = 0;
        do
            Random.InitState(++seed);
        while (Random.Range(0, 3) != kind || (kind == 0 && Random.Range(0, Abilities.Length) != ability));
        Random.InitState(seed);
        gm.Harness_RunSingleTargetHandler(caster, target, Spell(SpellNames.BESTOW_CURSE));
    }

    internal static string CurseState(CharacterController c, AbilityType ability)
        => $"{ability} {c.Stats.GetEffectiveAbilityScore(ability)}, damage {c.Stats.GetAbilityDamage(ability)}, curse {c.Stats.GetCursePenalty(ability)}, {CurseTracker.GetCurseCount(c)} record(s)";

    /// <summary>Asked by the game's melee reactions as long as it is registered.</summary>
    private sealed class ReactionProbe : IMeleeReactionEffect
    {
        private int _asked;
        public string EffectName => "Aftermath split probe";
        public bool IsActiveOn(CharacterController character) { _asked++; return false; }
        public void OnMeleeAttackHit(CharacterController attacker, CharacterController defender, CombatResult attackResult) { }

        public bool Registered(CharacterController a, CharacterController b)
        {
            int before = _asked;
            MeleeReactionService.TriggerReactions(a, b, null);
            return _asked > before;
        }
    }

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>EndBattlefield, then ReadyForNextFight, as between two fights without a rest.</summary>
    private static void TestGroupsOneByOne(GameManager gm)
    {
        CharacterController caster = Make("Caster", "Wizard"), other = Make("Other");
        WithParty(gm, new[] { caster, other }, () =>
        {
            CharacterStats s = caster.Stats;
            List<SpellSlot> slots = caster.Spellcasting.SpellSlots;
            Put(gm, caster, 10, 10);
            Put(gm, other, 11, 10);
            s.CurrentHP -= 3;
            caster.StatusEffectManager.AddEffect(Spell(SpellNames.HASTE), "Other", 5);
            for (int i = 0; i < slots.Count / 2; i++)
                slots[i].IsUsed = true;
            int spent = slots.Count(x => x.IsUsed);
            s.TempHP = 4;
            s.ApplyNonlethalDamage(1);
            s.TurnUndeadAttemptsUsedToday = 1;
            gm.ApplyCondition(caster, CombatConditionType.Shaken, 10, other);
            caster.Spellcasting.SetHeldTouchCharge(Spell(SpellNames.SHOCKING_GRASP), null);
            Curse(gm, other, caster, 0, 0);
            caster.CommitStandardAction();
            other.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload, CompletionTurnReached = true };
            other.ActivePoisons.Add(new ActivePoison(PoisonDatabase.GetPoison("medium_spider_venom")));
            var wind = new WindEffect { EffectName = "Test Wind", RoundsRemaining = 10 };
            WindEffectManager.Instance.RegisterWindEffect(wind);
            var probe = new ReactionProbe();
            MeleeReactionService.Register(probe);
            int rests = gm.Campaign.RestsTaken, ringRests = RingUseTracker.Instance.RestsSinceWeeklyReset;

            string Kept() => $"hp {s.CurrentHP - s.TotalMaxHP}, nonlethal {s.NonlethalDamage}, temporary {s.TempHP}, haste {caster.StatusEffectManager.HasEffect(SpellNames.HASTE)}, "
                + $"slots spent {slots.Count(x => x.IsUsed)}, turning {s.TurnUndeadAttemptsUsedToday}, shaken {caster.HasCondition(CombatConditionType.Shaken)}, "
                + $"charge {caster.Spellcasting.HasHeldTouchCharge}, {CurseState(caster, AbilityType.STR)}, reaction {probe.Registered(other, caster)}, "
                + $"rests {gm.Campaign.RestsTaken - rests} {RingUseTracker.Instance.RestsSinceWeeklyReset - ringRests}";
            string before = Kept();
            Assert(before == $"hp -3, nonlethal 1, temporary 4, haste True, slots spent {spent}, turning 1, shaken True, charge True, STR 8, damage 0, curse 6, 1 record(s), reaction True, rests 0 0"
                    && spent > 0 && spent < slots.Count,
                "Control: a wounded, hasted, half-spent, shaken and cursed caster", before);

            try
            {
                gm.Harness_EndBattlefield();
                int windLeft = wind.RoundsRemaining;
                WindEffectManager.Instance.OnRoundStart();
                Assert(Kept() == before, "What ends with the battlefield leaves wounds, spells, slots, uses, conditions and curses alone", Kept());
                Assert(wind.RoundsRemaining == windLeft, "A wind on the field goes with it");
                Assert(other.StartedFullRound == null && other.ActivePoisons.Count == 0, "A started action and a poison go with it");
                Assert(!Stands(gm, caster, 10, 10) && !Stands(gm, other, 11, 10), "The party's old squares are free");
                Assert(caster.GridPosition == new Vector2Int(10, 10) && !caster.Actions.HasStandardAction, "But nobody is moved, and no turn begins", caster.GridPosition.ToString());

                gm.Harness_ReadyForNextFight();
                Assert(Kept() == before, "To be ready for the next fight heals and gives back nothing either", Kept());
                Assert(caster.GridPosition == new Vector2Int(3, 6) && other.GridPosition == new Vector2Int(3, 9) && Stands(gm, caster, 3, 6) && Stands(gm, other, 3, 9),
                    "Each stands on his start square", $"({caster.GridPosition}, {other.GridPosition})");
                Assert(caster.Actions.HasStandardAction && !caster.HasMovedThisTurn, "With a fresh turn");
            }
            finally
            {
                MeleeReactionService.Unregister(probe);
            }
        });
    }

    private static void TestRestoreAlone(GameManager gm)
    {
        CharacterController caster = Make("Caster", "Wizard");
        WithParty(gm, new[] { caster }, () =>
        {
            Put(gm, caster, 10, 10);
            caster.Stats.CurrentHP -= 3;
            caster.StatusEffectManager.AddEffect(Spell(SpellNames.HASTE), "Other", 5);
            caster.Spellcasting.SpellSlots[0].IsUsed = true;
            caster.CommitStandardAction();
            var probe = new ReactionProbe();
            MeleeReactionService.Register(probe);
            int rests = gm.Campaign.RestsTaken;
            try
            {
                gm.Harness_MakePartyFresh();
                Assert(caster.Stats.CurrentHP == caster.Stats.TotalMaxHP && !caster.StatusEffectManager.HasEffect(SpellNames.HASTE) && caster.Spellcasting.SpellSlots.All(x => !x.IsUsed),
                    "The full restore alone gives hit points and slots back and ends spells");
                Assert(!probe.Registered(caster, caster), "It ends melee reactions such as Fire Shield's");
                Assert(gm.Campaign.RestsTaken == rests + 1, "It counts as one rest");
                Assert(caster.GridPosition == new Vector2Int(10, 10) && !caster.Actions.HasStandardAction, "It moves nobody and begins no turn", caster.GridPosition.ToString());
            }
            finally
            {
                MeleeReactionService.Unregister(probe);
            }
        });

        WithParty(gm, new CharacterController[0], () =>
        {
            int rests = gm.Campaign.RestsTaken;
            string shown = gm.CombatUI.TurnIndicatorText.text;
            gm.CombatUI.SetTurnIndicator("Nobody rests");
            string line = gm.CombatUI.TurnIndicatorText.text;
            gm.Harness_RestorePartyAfterCombat();
            Assert(gm.Campaign.RestsTaken == rests, "Without a party no rest is counted");
            Assert(line != "" && gm.CombatUI.TurnIndicatorText.text == line, "And none is reported on the screen", gm.CombatUI.TurnIndicatorText.text);
            gm.CombatUI.TurnIndicatorText.text = shown;
        });
    }

    /// <summary>
    /// The start squares and the fresh turn come after the restore, in the whole rest, which takes one hero after the other, and
    /// when the three groups run one after the other for the whole party. The second hero is enlarged and stands on the first one's
    /// start square: when the spell ends, his smaller body takes its old square again, which must not keep the first one off it.
    /// The fourth is enlarged too, and a creature that is no member stands where only his own size leaves it room.
    /// </summary>
    private static void TestSquaresAfterTheRestore(GameManager gm, string way, Action rest)
    {
        CharacterController first = Make("First"), big = Make("Big"), sick = Make("Sick"), tight = Make("Tight"),
            bystander = Make("Bystander", team: CharacterTeam.Enemy);
        WithParty(gm, new[] { first, big, sick, tight }, () =>
        {
            Put(gm, bystander, 4, 16);
            Put(gm, tight, 16, 10);
            tight.StatusEffectManager.AddEffect(Spell(SpellNames.ENLARGE_PERSON), "Other", 5);
            Assert(tight.GetCurrentSizeCategory() == global::SizeCategory.Large && Stands(gm, bystander, 4, 16) && !gm.Grid.CanPlaceCreature(new Vector2Int(3, 15), 2, tight),
                "Control: enlarged, the fourth hero has no room on his start square");
            Put(gm, first, 12, 10);
            Put(gm, big, 3, 6);
            Put(gm, sick, 14, 10);
            big.StatusEffectManager.AddEffect(Spell(SpellNames.ENLARGE_PERSON), "Other", 5);
            Assert(big.GetCurrentSizeCategory() == global::SizeCategory.Large && Stands(gm, big, 3, 6) && Stands(gm, big, 4, 7),
                "Control: the enlarged hero fills four squares, the first one's start square among them", big.GetCurrentSizeCategory().ToString());
            gm.ApplyCondition(sick, CombatConditionType.Nauseated, 10, first);
            sick.StartNewTurn();
            Assert(!sick.Actions.HasStandardAction, "Control: a nauseated hero begins his turn without a standard action");

            rest();

            Assert(first.GridPosition == new Vector2Int(3, 6) && big.GridPosition == new Vector2Int(3, 9) && sick.GridPosition == new Vector2Int(3, 12),
                way + ": everybody stands on his own start square, whoever stood there before", $"({first.GridPosition}, {big.GridPosition}, {sick.GridPosition})");
            Assert(big.GetCurrentSizeCategory() == global::SizeCategory.Medium && !Stands(gm, big, 3, 6) && !Stands(gm, big, 4, 7) && Stands(gm, big, 3, 9),
                way + ": the enlarged one has his own size again and holds no old square");
            Assert(tight.GridPosition == new Vector2Int(3, 15) && tight.GetCurrentSizeCategory() == global::SizeCategory.Medium,
                way + ": the squares are given out after the restore, so he has room again", tight.GridPosition.ToString());
            Assert(sick.Actions.HasStandardAction, way + ": the turn that begins is that of a healthy hero, without nausea");
        }, bystander);
    }

    /// <summary>The -6 to an ability score, for each score: with the full restore the score is back and the record gone.</summary>
    private static void TestAbilityCurses(GameManager gm)
    {
        CharacterController caster = Make("Enemy Caster", "Cleric", team: CharacterTeam.Enemy), hero = Make("Cursed"), weak = Make("Weak", wis: 5);
        WithParty(gm, new[] { hero, weak }, () =>
        {
            CharacterStats s = hero.Stats;
            int maxHp = s.TotalMaxHP;
            for (int i = 0; i < Abilities.Length; i++)
            {
                AbilityType ability = Abilities[i];
                int score = s.GetEffectiveAbilityScore(ability);
                Curse(gm, caster, hero, 0, i);
                Assert(s.GetEffectiveAbilityScore(ability) == score - 6 && CurseTracker.HasCurseOfType(hero, CurseType.BestowCurseAbilityPenalty),
                    "Control: a curse takes 6 from " + ability, CurseState(hero, ability));
                gm.Harness_MakePartyFresh();
                Assert(s.GetEffectiveAbilityScore(ability) == score && !CurseTracker.IsCursed(hero) && !hero.StatusEffectManager.HasEffect(SpellNames.BESTOW_CURSE),
                    "The full restore gives back the score a curse took, and drops its record: " + ability, CurseState(hero, ability));
            }
            Assert(s.TotalMaxHP == maxHp && s.CurrentHP == maxHp, "After a cursed Constitution all hit points are back", $"({s.CurrentHP} of {s.TotalMaxHP}, {maxHp} before)");

            // Ordinary damage beside the curse is not the curse's.
            int strength = s.GetEffectiveAbilityScore(AbilityType.STR);
            hero.ApplyAbilityDamage(AbilityType.STR, 2, "Test");
            Curse(gm, caster, hero, 0, 0);
            gm.Harness_MakePartyFresh();
            string once = CurseState(hero, AbilityType.STR);
            gm.Harness_MakePartyFresh();
            Assert(once == $"STR {strength - 2}, damage 2, curse 0, 0 record(s)" && CurseState(hero, AbilityType.STR) == once,
                "Only the curse's 6 are lifted, and only once: other ability damage stays (CORE-035)", once);

            Curse(gm, caster, weak, 0, Array.IndexOf(Abilities, AbilityType.WIS));
            Assert(weak.Stats.GetEffectiveAbilityScore(AbilityType.WIS) == 1 && !weak.HasCondition(CombatConditionType.Helpless),
                "Control: a curse on a score of 5 leaves 1 (PHB p.203)", CurseState(weak, AbilityType.WIS));
            gm.Harness_MakePartyFresh();
            Assert(weak.Stats.GetEffectiveAbilityScore(AbilityType.WIS) == 5 && !weak.HasCondition(CombatConditionType.Helpless) && !weak.HasCondition(CombatConditionType.Unconscious),
                "Lifted, it gives all 5 back", CurseState(weak, AbilityType.WIS));
        }, caster);
    }

    private static void TestOtherCurses(GameManager gm)
    {
        CharacterController caster = Make("Enemy Caster", "Cleric", team: CharacterTeam.Enemy), hero = Make("Cursed");
        WithParty(gm, new[] { hero }, () =>
        {
            Curse(gm, caster, hero, 1);
            Curse(gm, caster, hero, 2);
            Assert(hero.HasCondition(CombatConditionType.BestowCurseGeneralPenalty) && hero.HasCondition(CombatConditionType.BestowCurseActionLoss) && CurseTracker.GetCurseCount(hero) == 2,
                "Control: the other two curses are conditions with a record each");
            gm.Harness_MakePartyFresh();
            Assert(!hero.HasCondition(CombatConditionType.BestowCurseGeneralPenalty) && !hero.HasCondition(CombatConditionType.BestowCurseActionLoss) && !CurseTracker.IsCursed(hero),
                "The full restore ends them with their records");
        }, caster);
    }

    /// <summary>A curse nobody lifted is still there to be lifted: the penalty never outlives its record (SPL-581).</summary>
    private static void TestWhoseCursesStay(GameManager gm)
    {
        CharacterController priest = Make("Priest", "Cleric"), hero = Make("Cursed"), hidden = Make("Hidden"), enemy = Make("Enemy", team: CharacterTeam.Enemy);
        WithParty(gm, new[] { priest, hero, hidden }, () =>
        {
            int strength = hero.Stats.GetEffectiveAbilityScore(AbilityType.STR);
            string cursed = $"STR {strength - 6}, damage 0, curse 6, 1 record(s)", healthy = $"STR {strength}, damage 0, curse 0, 0 record(s)";
            foreach (CharacterController c in new[] { hero, hidden, enemy })
                Curse(gm, priest, c, 0, 0);
            hidden.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload, CompletionTurnReached = true };
            hidden.ActivePoisons.Add(new ActivePoison(PoisonDatabase.GetPoison("medium_spider_venom")));
            hidden.gameObject.SetActive(false);

            gm.Harness_EndBattlefield();
            Assert(hidden.StartedFullRound != null && hidden.ActivePoisons.Count == 1, "A member who is not on the field keeps his started action and his poison",
                $"(started {hidden.StartedFullRound != null}, {hidden.ActivePoisons.Count} poison(s))");
            gm.Harness_ReadyForNextFight();
            Assert(hidden.GridPosition == new Vector2Int(-1, -1) && hero.GridPosition == new Vector2Int(3, 9), "A member who is not on the field is given no start square", hidden.GridPosition.ToString());
            Assert(CurseState(hero, AbilityType.STR) == cursed, "Without a rest a curse stays, penalty and record", CurseState(hero, AbilityType.STR));
            gm.Harness_RunSingleTargetHandler(priest, hero, Spell(SpellNames.REMOVE_CURSE));
            Assert(CurseState(hero, AbilityType.STR) == healthy && !hero.StatusEffectManager.HasEffect(SpellNames.BESTOW_CURSE),
                "So Remove Curse finds it, and lifts both (PHB p.270)", CurseState(hero, AbilityType.STR));

            gm.Harness_RestorePartyAfterCombat();
            Assert(CurseState(hidden, AbilityType.STR) == cursed, "A member who is not on the field keeps his curse, penalty and record", CurseState(hidden, AbilityType.STR));
            Assert(CurseState(enemy, AbilityType.STR) == cursed, "So does an enemy: the party's rest is not his", CurseState(enemy, AbilityType.STR));
            gm.ResetCharacterSlotForSpawn(enemy);
            Assert(CurseState(enemy, AbilityType.STR) == healthy, "An enemy's record and its penalty go when his slot is used again", CurseState(enemy, AbilityType.STR));
        }, enemy);
    }

    /// <summary>
    /// The other way out of a fight, when the turn order runs dry (GameManager.OnCombatEnded, CORE-002): it must not forget a
    /// curse either, or the rest that follows would find nothing to lift. An enemy still stands, so no loot window opens.
    /// </summary>
    private static void TestCurseWhenTheTurnOrderRunsDry(GameManager gm)
    {
        CharacterController hero = Make("Cursed"), enemy = Make("Enemy", team: CharacterTeam.Enemy);
        WithParty(gm, new[] { hero }, () => gm.Harness_KeepSession(() =>
        {
            int strength = hero.Stats.GetEffectiveAbilityScore(AbilityType.STR);
            Curse(gm, enemy, hero, 0, 0);
            gm.NPCs.Add(enemy);
            try
            {
                gm.GetComponent<TurnService>().EndCombat();
            }
            finally
            {
                gm.NPCs.Remove(enemy);
            }
            Assert(gm.CurrentPhase == GameManager.TurnPhase.CombatOver && !gm.WaitingForLootCollection, "Control: the turn order ran dry and the fight is over", gm.CurrentPhase.ToString());
            Assert(CurseState(hero, AbilityType.STR) == $"STR {strength - 6}, damage 0, curse 6, 1 record(s)", "A fight that ends so leaves the curse its record", CurseState(hero, AbilityType.STR));
            gm.Harness_RestorePartyAfterCombat();
            Assert(CurseState(hero, AbilityType.STR) == $"STR {strength}, damage 0, curse 0, 0 record(s)", "The rest after it lifts the curse", CurseState(hero, AbilityType.STR));
        }), enemy);
    }
}
}
#endif
