#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DND35e.Identifiers;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// What of a fight stays on the party (gameplay loop step 28): the fate of every condition (LastingEffects), the states that
/// end with the fight (FightAftermath.EndFightStates), the links to the fight's creatures, whose controllers are used again,
/// the party's own gear and what it leaves on the field. The creatures are the suite's own, in place of the scene's party
/// (AftermathSplitTests' helpers); the loot runs through GameManager.RunPostFight with a decider that takes nothing. And a curse
/// on an ability score, which is a penalty that only the lifting of the curse ends (CRE-291). Play only.
/// </summary>
public static class LastingEffectsTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== LASTING EFFECTS TESTS (gameplay loop step 28) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Lasting effects tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            TestEveryTypeIsSorted();
            TestEachTypeAfterTheFight(gm);
            TestHelplessness(gm);
            TestAreasAndEyes(gm);
            TestPetrification(gm);
            TestFightStates(gm);
            TestConcentration(gm);
            TestSongs(gm);
            TestGrapple(gm);
            TestMasterGone(gm);
            TestCharmerGone(gm);
            TestSourcesAndAnchors(gm);
            TestCrossbows(gm);
            TestOwnGear(gm);
            TestGateAnsweredNo(gm);
            TestScoreOfZeroAfterTheRest(gm);
            TestWhenTheTurnOrderRunsDry(gm);
            TestAidAnother(gm);
            TestCurseIsNoDamage(gm);
            TestCurseNeverBelowOne(gm);
            TestTwoCurses(gm);
            TestWishLiftsCurses(gm);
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

    private static CharacterController Hero(string name, string characterClass = "Fighter", int wis = 14) => AftermathSplitTests.Make(name, characterClass, wis);
    private static CharacterController Foe(string name, string characterClass = "Fighter") => AftermathSplitTests.Make(name, characterClass, team: CharacterTeam.Enemy);

    /// <summary>Runs <paramref name="test"/> with <paramref name="party"/> as the party and <paramref name="foes"/> as the only enemies; all are destroyed after it.</summary>
    private static void WithFight(GameManager gm, CharacterController[] party, CharacterController[] foes, Action test)
        => AftermathSplitTests.WithParty(gm, party, () =>
        {
            var scene = new List<CharacterController>(gm.NPCs);
            gm.NPCs.Clear();
            gm.NPCs.AddRange(foes);
            try
            {
                test();
            }
            finally
            {
                gm.NPCs.Clear();
                gm.NPCs.AddRange(scene);
            }
        }, foes);

    private static StatusEffect Condition(CharacterController c, CombatConditionType type)
        => c.GetActiveConditions().Find(e => e.Type == ConditionRules.Normalize(type));

    /// <summary>"5", "-1", or "gone".</summary>
    private static string Rounds(CharacterController c, CombatConditionType type)
    {
        StatusEffect e = Condition(c, type);
        return e != null ? e.RemainingRounds.ToString() : "gone";
    }

    private static global::Inventory Pack(CharacterController c) => c.InventoryComp.CharacterInventory;

    /// <summary>Takes nothing, or what <see cref="Look"/> takes, and shows no window.</summary>
    private sealed class QuietDecider : IPostFightDecider
    {
        public bool Gate = true;
        public Action<PostFightContext> Look;
        public Action<PostFightContext> AtEnd;
        public bool IsSynchronous => true;
        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) => run(Gate);
        public IAftermathDecider Aftermath => AftermathPolicy.Instance;
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) { Look?.Invoke(ctx); done(); }
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) => done();
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => done();
        public void OnFinished(GameManager gm, PostFightContext ctx) => AtEnd?.Invoke(ctx);
    }

    // ── The table ───────────────────────────────────────────────────────

    private static void TestEveryTypeIsSorted()
    {
        var unsorted = new List<string>();
        foreach (CombatConditionType type in Enum.GetValues(typeof(CombatConditionType)))
        {
            if (type != CombatConditionType.None && !LastingEffects.TryKindOf(type, out _))
                unsorted.Add(type.ToString());
        }
        Assert(unsorted.Count == 0, "Every condition has its line in LastingEffects: sort a new one there", string.Join(", ", unsorted));

        // A condition the table calls timed and some code gives without an end would stay for ever, and nobody meant it to.
        var endless = new SortedSet<string>();
        var call = new Regex(@"ApplyCondition\w*\([^;]*?CombatConditionType\.(\w+),\s*(?:rounds:\s*)?-1\b");
        foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            string path = file.Replace('\\', '/');
            if (path.Contains("/Tests/") || path.EndsWith("/GameManager.TestConfigs.cs", StringComparison.Ordinal))
                continue;
            foreach (Match match in call.Matches(File.ReadAllText(file)))
                endless.Add(match.Groups[1].Value);
        }
        string[] timed = endless.Where(name => !Enum.TryParse(name, out CombatConditionType type) || !LastingEffects.TryKindOf(type, out LastingEffects.Kind kind)
            || kind == LastingEffects.Kind.Timed).ToArray();
        Assert(endless.Contains("Prone") && endless.Contains("Bleeding") && endless.Contains("Nauseated") && endless.Contains("FlatFooted"),
            "Control: the search finds the conditions that code gives without an end", string.Join(", ", endless));
        Assert(timed.Length == 0, "None of them is sorted as one that always has a count of rounds", string.Join(", ", timed));
    }

    // The plan's table (step 28), written down a second time.
    private static readonly CombatConditionType[] FightStates =
    {
        CombatConditionType.FlatFooted, CombatConditionType.Flanked, CombatConditionType.Feinted, CombatConditionType.ChargePenalty, CombatConditionType.Running,
        CombatConditionType.LostShieldAC, CombatConditionType.Grappled, CombatConditionType.Grappling, CombatConditionType.Pinned, CombatConditionType.KnockedDown,
        CombatConditionType.Checked, CombatConditionType.BlownAway, CombatConditionType.Prone, CombatConditionType.Disarmed, CombatConditionType.Suggested
    };
    private static readonly CombatConditionType[] KeptUp = { CombatConditionType.Entangled, CombatConditionType.Nauseated, CombatConditionType.Helpless };
    /// <summary>They come and go with the hit points; TestHelplessness has them.</summary>
    private static readonly CombatConditionType[] ByHitPoints =
    {
        CombatConditionType.Dead, CombatConditionType.Disabled, CombatConditionType.Staggered, CombatConditionType.Dying, CombatConditionType.Stable, CombatConditionType.Unconscious
    };

    private static void TestEachTypeAfterTheFight(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), foe = Foe("Foe");
        WithFight(gm, new[] { hero }, new[] { foe }, () =>
        {
            foreach (CombatConditionType type in Enum.GetValues(typeof(CombatConditionType)))
            {
                if (type == CombatConditionType.None || ByHitPoints.Contains(type))
                    continue;
                string After(int rounds)
                {
                    gm.RemoveAllConditions(hero);
                    gm.ApplyCondition(hero, type, rounds, foe);
                    if (Rounds(hero, type) != rounds.ToString())
                        return "not applied";
                    gm.Harness_RunAftermath();
                    return Rounds(hero, type);
                }
                string counted = After(5), endless = After(-1);
                bool state = FightStates.Contains(type);
                Assert(counted == (state ? "gone" : "5"), type + (state ? " ends with the fight, with rounds left too" : " with rounds left runs on: no time has passed yet"), counted);
                Assert(endless == (state || KeptUp.Contains(type) ? "gone" : "-1"),
                    type + (state || KeptUp.Contains(type) ? " without an end goes with the fight" : " without an end stays until something ends it"), endless);
            }
        });
    }

    private static void TestHelplessness(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), dull = Hero("Dull"), dying = Hero("Dying"), cube = Foe("Cube");
        WithFight(gm, new[] { hero, dull, dying }, new[] { cube }, () =>
        {
            var engulf = new EngulfDefinition();
            hero.ApplyEngulfedCondition(cube, engulf);
            Assert(Rounds(hero, CombatConditionType.Helpless) == "-1", "Control: today an engulfed hero is helpless without an end (CMB-024)");
            gm.Harness_RunAftermath();
            Assert(Rounds(hero, CombatConditionType.Helpless) == "gone", "The engulf ends with the fight");

            gm.ApplyCondition(hero, CombatConditionType.Paralyzed, 4, cube);
            hero.ApplyEngulfedCondition(cube, engulf);
            gm.Harness_RunAftermath();
            Assert(Rounds(hero, CombatConditionType.Paralyzed) == "4" && Rounds(hero, CombatConditionType.Helpless) == "4",
                "A paralysis with rounds left runs on, and he is helpless as long as it does", Rounds(hero, CombatConditionType.Paralyzed) + ", " + Rounds(hero, CombatConditionType.Helpless));

            dull.ApplyAbilityDrain(AbilityType.WIS, 14, "Test");
            string before = Rounds(dull, CombatConditionType.Unconscious) + " " + Rounds(dull, CombatConditionType.Helpless);
            dull.ApplyEngulfedCondition(cube, engulf); // takes over the name of the source
            gm.Harness_RunAftermath();
            Assert(before == "-1 -1" && Rounds(dull, CombatConditionType.Unconscious) == "-1" && Rounds(dull, CombatConditionType.Helpless) == "-1",
                "Who has an ability score of 0 stays comatose and helpless (PHB p.304)", before + ", " + Rounds(dull, CombatConditionType.Unconscious) + " " + Rounds(dull, CombatConditionType.Helpless));

            dying.Stats.CurrentHP = -4;
            gm.Harness_RunAftermath();
            Assert(dying.CurrentHPState == HPState.Dying && Rounds(dying, CombatConditionType.Dying) == "-1" && Rounds(dying, CombatConditionType.Unconscious) == "-1"
                    && Rounds(dying, CombatConditionType.Helpless) == "-1", "A dying hero is still dying, unconscious and helpless", dying.CurrentHPState.ToString());
            dying.Stats.CurrentHP = 5;
            Assert(Rounds(dying, CombatConditionType.Dying) == "gone" && Rounds(dying, CombatConditionType.Unconscious) == "gone" && Rounds(dying, CombatConditionType.Helpless) == "gone",
                "And all three go with his hit points");
        });
    }

    private static void TestAreasAndEyes(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), foe = Foe("Foe");
        WithFight(gm, new[] { hero }, new[] { foe }, () =>
        {
            gm.ApplyWebEntangledCondition(foe, hero, 40);
            Assert(Rounds(hero, CombatConditionType.Entangled) == "40", "Control: he is stuck in a web");
            gm.Harness_RunAftermath();
            Assert(Rounds(hero, CombatConditionType.Entangled) == "gone", "The web stays behind, whatever rounds it had left");

            hero.ApplyNauseatedCondition(3, "Stinking Cloud (lingering)");
            gm.Harness_RunAftermath();
            Assert(Rounds(hero, CombatConditionType.Nauseated) == "3", "The nausea of one who had left the cloud runs its rounds (PHB p.284)", Rounds(hero, CombatConditionType.Nauseated));

            GazeRules.SetStance(hero, GazeStance.Shut, gm);
            Assert(hero.GazeStance == GazeStance.Shut && Rounds(hero, CombatConditionType.Blinded) == "-1", "Control: he has shut his eyes");
            gm.Harness_RunAftermath();
            Assert(hero.GazeStance == GazeStance.Normal && Rounds(hero, CombatConditionType.Blinded) == "gone", "He opens them after the fight");
            GazeRules.SetStance(hero, GazeStance.Shut, gm);
            hero.ApplyBlindedCondition(5, "Glitterdust");
            gm.Harness_RunAftermath();
            Assert(hero.GazeStance == GazeStance.Normal && Rounds(hero, CombatConditionType.Blinded) == "5", "Another blindness behind shut eyes runs on", Rounds(hero, CombatConditionType.Blinded));

            var fog = new GameObject("LastingEffects_Fog").AddComponent<ObscuringMistAreaEffect>();
            var veil = new ActiveSpellEffect(AftermathSplitTests.Spell(SpellNames.OBSCURING_MIST), "Foe", 5, "Hero") { RemainingRounds = 30, SourceAreaEffect = fog, MissChance = 20 };
            hero.StatusEffectManager.ActiveEffects.Add(veil);
            hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Hero", 5);
            UnityEngine.Object.DestroyImmediate(fog.gameObject);
            gm.Harness_RunAftermath();
            Assert(!hero.StatusEffectManager.ActiveEffects.Contains(veil) && hero.StatusEffectManager.HasEffect(SpellNames.BLESS),
                "What a fog does to whoever stands in it ends, a spell on the hero himself runs on (PHB p.176)");
        });
    }

    private static void TestPetrification(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), gorgon = Foe("Gorgon");
        WithFight(gm, new[] { hero }, new[] { gorgon }, () =>
        {
            hero.ApplyPetrification(gorgon, "Gorgon", "Breath", "test");
            string before = Rounds(hero, CombatConditionType.Petrified);
            gm.ApplyCondition(hero, CombatConditionType.Shaken, 10, gorgon);
            gm.Harness_RunAftermath();
            for (int i = 0; i < 1200; i++)
                hero.TickConditionsDirect();
            Assert(before == "-1" && Rounds(hero, CombatConditionType.Petrified) == "-1" && Rounds(hero, CombatConditionType.Shaken) == "gone",
                "Two hours later he is still stone (PHB p.311), and no longer shaken", before + ", " + Rounds(hero, CombatConditionType.Petrified));
        });
    }

    // ── States of the fight ─────────────────────────────────────────────

    private static void TestFightStates(GameManager gm)
    {
        CharacterController hero = Hero("Barbarian", "Barbarian"), tired = Hero("Tired"), foe = Foe("Foe");
        WithFight(gm, new[] { hero, tired }, new[] { foe }, () =>
        {
            CharacterStats s = hero.Stats;
            int strength = s.STR;
            bool raged = s.ActivateRage();
            s.DeclaredSmite = SmiteSource.PaladinSmiteEvil;
            s.DestructionSmiteActive = true;
            s.DestructionDomainUsesToday = 1;
            s.StunningFistDeclared = true;
            s.CurrentHP -= 20;
            int left = s.CurrentHP;
            gm.ApplyCondition(tired, CombatConditionType.Fatigued, 30, foe);
            Assert(raged && s.IsRaging && s.STR == strength + 4, "Control: he rages");
            gm.Harness_RunAftermath();
            Assert(!s.IsRaging && s.STR == strength && !s.IsFatiguedOrExhausted, "The rage ends, and the fatigue after it with the encounter (PHB p.25)", $"raging {s.IsRaging}, STR {s.STR}, fatigued {s.IsFatiguedState}");
            Assert(s.RagesUsedToday == 1 && s.DestructionDomainUsesToday == 1, "The day's uses stay spent");
            Assert(s.DeclaredSmite == SmiteSource.None && !s.DestructionSmiteActive && !s.StunningFistDeclared, "What was declared and not struck is over");
            Assert(s.CurrentHP <= left && s.CurrentHP < s.TotalMaxHP, "Nobody is healed", $"{s.CurrentHP} of {s.TotalMaxHP}, {left} before");
            Assert(tired.Stats.IsFatiguedState, "Another fatigue is not the rage's and stays");

            s.IsFatigued = true;
            gm.Harness_RunAftermath();
            Assert(!s.IsFatigued, "The fatigue of a rage that ran out in the fight ends too");
        });
    }

    private static void TestConcentration(GameManager gm)
    {
        CharacterController caster = Hero("Caster", "Wizard");
        WithFight(gm, new[] { caster }, new CharacterController[0], () =>
        {
            ConcentrationManager mind = caster.gameObject.AddComponent<ConcentrationManager>();
            mind.Init(caster.Stats, caster);
            ActiveSpellEffect Hold(string id)
            {
                var effect = new ActiveSpellEffect(AftermathSplitTests.Spell(id), "Caster", 5, "Caster");
                caster.StatusEffectManager.ActiveEffects.Add(effect);
                mind.BeginConcentration(effect);
                return effect;
            }
            ActiveSpellEffect image = Hold(SpellNames.SILENT_IMAGE);
            Assert(mind.IsConcentrating && image.RemainingRounds == -2, "Control: he concentrates on an image");
            gm.Harness_RunAftermath();
            Assert(!mind.IsConcentrating && !caster.StatusEffectManager.ActiveEffects.Contains(image), "He stops concentrating when the fight ends, and the spell ends (PHB p.176)");
            ActiveSpellEffect pattern = Hold(SpellNames.HYPNOTIC_PATTERN);
            gm.Harness_RunAftermath();
            Assert(!mind.IsConcentrating && pattern.RemainingRounds == 2 && caster.StatusEffectManager.ActiveEffects.Contains(pattern),
                "A spell that lasts 2 rounds longer has them still to run", pattern.RemainingRounds.ToString());
        });
    }

    private static void TestSongs(GameManager gm)
    {
        CharacterController bard = Hero("Bard", "Bard"), friend = Hero("Friend");
        bard.Stats.InitializeSkills("Bard", 5);
        bard.Stats.Skills[BardicMusicRules.PerformSkill].Ranks = 8;
        WithFight(gm, new[] { bard, friend }, new CharacterController[0], () =>
        {
            AftermathSplitTests.Put(gm, bard, 10, 10);
            AftermathSplitTests.Put(gm, friend, 11, 10);
            bard.Actions.Reset();
            BardicMusicResult song = BardicMusicRules.Start(bard, BardicAbility.InspireCourage, null, null, new[] { bard, friend });
            Assert(song.Performed && friend.Stats.HasInspireCourageBonus, "Control: the bard sings and his friend takes courage", song.Refusal ?? "");
            int used = bard.Stats.BardBardicMusic.UsesExpended;
            gm.Harness_RunAftermath();
            Assert(!bard.Stats.BardBardicMusic.IsPerforming && !friend.Stats.HasInspireCourageBonus && !bard.Stats.HasInspireCourageBonus,
                "The song ends with the fight, and what lingers of it");
            Assert(used == 1 && bard.Stats.BardBardicMusic.UsesExpended == 1, "The day's use stays spent", bard.Stats.BardBardicMusic.UsesExpended.ToString());
        });
    }

    // ── Links ───────────────────────────────────────────────────────────

    private static void TestGrapple(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), friend = Hero("Friend"), ape = Foe("Ape");
        WithFight(gm, new[] { hero, friend }, new[] { ape }, () =>
        {
            AftermathSplitTests.Put(gm, hero, 10, 10);
            AftermathSplitTests.Put(gm, ape, 11, 10);
            AftermathSplitTests.Put(gm, friend, 10, 11);
            int links = CharacterController.Harness_GrappleLinkHolders().Count;
            hero.Harness_GrappleWith(ape);
            Assert(hero.IsGrappling() && hero.HasCondition(CombatConditionType.Grappled), "Control: he grapples a foe");
            gm.Harness_RunAftermath();
            Assert(!hero.IsInAnyGrappleLink(out _) && !ape.IsInAnyGrappleLink(out _) && !hero.HasCondition(CombatConditionType.Grappled), "The grapple ends with the fight (CMB-038)");
            hero.Harness_GrappleWith(friend);
            gm.Harness_RunAftermath();
            Assert(!hero.IsInAnyGrappleLink(out _) && !friend.IsInAnyGrappleLink(out _) && CharacterController.Harness_GrappleLinkHolders().Count == links,
                "So does one between two of the party, and the table holds no link");
        });
    }

    private static CommandUndeadEffectData Dominate(CharacterController master, CharacterController subject)
    {
        var link = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = 14400, CasterLevel = 9, SourceSpellId = SpellNames.DOMINATE_PERSON, SourceName = "Dominate Person" };
        link.SetCaster(master);
        link.SetControlledUndead(subject);
        link.DurationAnchor = master;
        subject.ApplyCommandUndeadEffect(link);
        return link;
    }

    /// <summary>The old vampire's controller holds a goblin in the next fight: it must not command the hero (R13).</summary>
    private static void TestMasterGone(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), friend = Hero("Friend"), vampire = Foe("Vampire", "Wizard");
        WithFight(gm, new[] { hero, friend }, new[] { vampire }, () =>
        {
            CommandUndeadEffectData link = Dominate(vampire, hero);
            Assert(CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, gm.GetActiveConditions(hero)) && ControlWardRules.IsControlledBy(hero, vampire), "Control: the vampire commands the hero");
            gm.Harness_RunAftermath();
            Assert(!CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, gm.GetActiveConditions(hero)) && ControlWardRules.ActiveController(hero) == null
                    && !CharmRules.RefusesToHarm(hero, vampire), "After the fight nobody commands him, and he counts for his own side");
            Assert(hero.ActiveCommandUndeadEffect == link && link.IsActive && link.DurationRemainingRounds == 14400 && link.CasterName == "Vampire" && link.DurationAnchor == null,
                "The spell itself runs on (PHB p.224), at no creature's count", $"active {link.IsActive}, {link.DurationRemainingRounds} rounds");
            Assert(vampire.CommandedUndeadList.Count == 0, "The vampire's controller holds him no longer");
            gm.ResetCharacterSlotForSpawn(vampire);
            Assert(hero.ActiveCommandUndeadEffect == link && ControlWardRules.ActiveController(hero) == null, "Its next creature inherits nothing, and does not end the spell either");
            bool ended = ControlWardRules.TickControlLink(hero, null) != null;
            Assert(!ended && link.DurationRemainingRounds == 14399, "Its rounds are still counted", link.DurationRemainingRounds.ToString());

            // A comrade is still there to give orders.
            CommandUndeadEffectData ours = Dominate(friend, hero);
            gm.Harness_RunAftermath();
            Assert(ours.Caster == friend && ours.DurationAnchor == friend && ControlWardRules.IsControlledBy(hero, friend), "A link between two of the party stays");
            friend.Stats.CurrentHP = -10;
            gm.Harness_RunAftermath();
            Assert(ours.Caster == null && ours.IsActive, "Unless the one who commands is dead");
        });
    }

    private static void TestCharmerGone(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), adept = Foe("Goblin Adept", "Wizard");
        WithFight(gm, new[] { hero }, new[] { adept }, () =>
        {
            var data = new CharmedConditionData { Caster = adept, CasterName = "Goblin Adept", RemainingRounds = 600, SourceSpellId = SpellNames.CHARM_PERSON, SourceEffectName = "Charm Person" };
            gm.ApplyCondition(hero, CombatConditionType.Charmed, 600, adept, data, sourceNameOverride: "Goblin Adept", sourceCategory: "Spell", sourceId: SpellNames.CHARM_PERSON);
            Assert(CharmRules.IsCharmedBy(hero, adept) && CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, gm.GetActiveConditions(hero)) && CharmRules.HasUnsuppressedCharm(hero)
                    && gm.TryGetCharmedTurnDecisionForAI(hero, out _), "Control: the hero is charmed by an adept");
            gm.Harness_RunAftermath();
            // The adept's controller now holds another goblin adept: the same object, team and name.
            Assert(Rounds(hero, CombatConditionType.Charmed) == "600", "The charm runs on", Rounds(hero, CombatConditionType.Charmed));
            Assert(!CharmRules.IsCharmedBy(hero, adept) && !CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, gm.GetActiveConditions(hero)),
                "But the next creature in the adept's place is nobody to him, even with the same name");
            Assert(!CharmRules.HasUnsuppressedCharm(hero) && !gm.TryGetCharmedTurnDecisionForAI(hero, out _), "He acts for himself (R13)");
            ConditionService.ActiveCondition record = gm.GetActiveConditions(hero).Find(c => c.Type == CombatConditionType.Charmed);
            Assert(record.Source == null && record.SourceId == SpellNames.CHARM_PERSON && record.SourceName == "Goblin Adept" + ConditionService.GoneSourceSuffix,
                "The record keeps the spell and says that the adept is gone", record.SourceName);
            gm.Harness_RunAftermath();
            Assert(gm.GetActiveConditions(hero).Find(c => c.Type == CombatConditionType.Charmed).SourceName == record.SourceName, "And says so once, however many fights follow");
            gm.ApplyCondition(hero, CombatConditionType.Charmed, 900, adept, sourceNameOverride: "Charm Person", sourceId: SpellNames.CHARM_PERSON);
            Assert(CharmRules.HasUnsuppressedCharm(hero) && CharmRules.IsCharmedBy(hero, adept), "A new charm in the next fight holds him as any other");

            // A ward against control: a charm that holds nobody is not suppressed either, so its end brings nothing back (PHB p.266).
            hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.PROTECTION_FROM_EVIL), "Hero", 5);
            Assert(ControlWardRules.HasSuppressedControl(hero, gm.GetActiveConditions(hero)), "Control: a ward suppresses the charm");
            gm.Harness_RunAftermath();
            Assert(ControlWardRules.IsWardedAgainstControl(hero) && Rounds(hero, CombatConditionType.Charmed) == "900" && !ControlWardRules.HasSuppressedControl(hero, gm.GetActiveConditions(hero)),
                "With the charmer gone the ward has nothing to suppress");
            hero.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.PROTECTION_FROM_EVIL);
            Assert(!ControlWardRules.IsWardedAgainstControl(hero) && !CharmRules.HasUnsuppressedCharm(hero) && !gm.TryGetCharmedTurnDecisionForAI(hero, out _),
                "A charm without a payload of its own lets him act for himself too");

            gm.RemoveAllConditions(hero);
            gm.ApplyCondition(hero, CombatConditionType.Charmed, 900, adept, sourceNameOverride: SpellDatabase.GetSpell(SpellNames.MASS_SUGGESTION).Name, sourceCategory: "Spell",
                sourceId: SpellNames.MASS_SUGGESTION);
            Assert(CharmRules.HasUnsuppressedCharm(hero), "Control: Mass Suggestion is a charm in this game (SPL-139)");
            gm.Harness_RunAftermath();
            Assert(Rounds(hero, CombatConditionType.Charmed) == "gone", "Mass Suggestion ends with the fight like any suggestion: its course is completed (PHB p.285)", Rounds(hero, CombatConditionType.Charmed));
        });
    }

    private static void TestSourcesAndAnchors(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), friend = Hero("Friend"), shaman = Foe("Shaman", "Cleric");
        WithFight(gm, new[] { hero, friend }, new[] { shaman }, () =>
        {
            var fear = new FrightenedConditionData { Caster = shaman, CasterName = "Shaman", RemainingRounds = 7 };
            using (TurnDurations.Anchor(shaman))
            {
                gm.ApplyCondition(hero, CombatConditionType.Frightened, 7, shaman, fear);
                gm.ApplyCondition(hero, CombatConditionType.Dazzled, 9, shaman, sourceNameOverride: "Color Spray");
                hero.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BANE), "Shaman", 5);
            }
            using (TurnDurations.Anchor(friend))
                gm.ApplyCondition(hero, CombatConditionType.Invisible, 8, friend);
            ActiveSpellEffect bane = hero.StatusEffectManager.ActiveEffects.Find(e => e.SpellId == SpellNames.BANE);
            Assert(Condition(hero, CombatConditionType.Frightened).DurationAnchor == shaman && bane != null && bane.DurationAnchor == shaman, "Control: durations tick at the shaman's count");
            int baneRounds = bane.RemainingRounds;
            gm.Harness_RunAftermath();
            Assert(Condition(hero, CombatConditionType.Frightened).DurationAnchor == null && Condition(hero, CombatConditionType.Dazzled).DurationAnchor == null && bane.DurationAnchor == null,
                "No duration hangs on the count of a creature that is gone");
            Assert(Condition(hero, CombatConditionType.Invisible).DurationAnchor == friend && gm.GetActiveConditions(hero).Find(c => c.Type == CombatConditionType.Invisible).Source == friend,
                "One of a comrade's keeps its count and its source");
            Assert(Rounds(hero, CombatConditionType.Frightened) == "7" && Rounds(hero, CombatConditionType.Dazzled) == "9" && Rounds(hero, CombatConditionType.Invisible) == "8" && bane.RemainingRounds == baneRounds,
                "Every count of rounds is as it was (W10)");
            Assert(gm.GetActiveConditions(hero).TrueForAll(c => c.Source == null || c.Source == friend) && fear.Caster == null && !fear.IsSource(shaman),
                "No condition names the shaman's controller as its source, nor does what it carries with it");
            Assert(Condition(hero, CombatConditionType.Dazzled).SourceName == "Color Spray", "The name of a spell stays", Condition(hero, CombatConditionType.Dazzled).SourceName);

            // Color Spray's second stage is applied from what the first carries, when that runs out in the next fight.
            var spray = new ColorSprayEffectData { Caster = shaman, CasterName = "Shaman", SourceSpellId = SpellNames.COLOR_SPRAY, SourceEffectName = "Color Spray", HitDice = 4, HdTier = 2,
                CurrentStage = 1, NextStage = 2, RemainingDuration = 1, Stage1Duration = 1, Stage2Duration = 3 };
            gm.RemoveAllConditions(hero);
            gm.ApplyCondition(hero, CombatConditionType.Stunned, 1, shaman, spray, sourceNameOverride: "Color Spray", sourceCategory: "Spell", sourceId: SpellNames.COLOR_SPRAY);
            gm.Harness_RunAftermath();
            gm.GetComponent<ConditionService>().UpdateConditionTimers(hero);
            ConditionService.ActiveCondition stunned = gm.GetActiveConditions(hero).Find(c => c.Type == CombatConditionType.Stunned);
            Assert(spray.CurrentStage == 2 && stunned != null && stunned.RemainingRounds == 3 && stunned.Source == null, "The next stage of a Color Spray names nobody in the shaman's place",
                $"stage {spray.CurrentStage}, stunned {Rounds(hero, CombatConditionType.Stunned)}, source {stunned?.Source}");

            hero.ApplyMelfsAcidArrowEffect(3, shaman);
            hero.ApplyEnfeeblementEffect(2, 20, shaman);
            hero.ApplyTouchOfIdiocyEffect(1, 1, 1, 20, friend);
            Assert(hero.ActiveMelfsAcidArrowEffect.Caster == shaman && hero.ActiveEnfeeblementEffect.Caster == shaman, "Control: the shaman's acid burns on the hero");
            gm.Harness_RunAftermath();
            Assert(hero.HasActiveMelfsAcidArrowEffect && hero.ActiveMelfsAcidArrowEffect.RemainingDamageRounds == 3 && ReferenceEquals(hero.ActiveMelfsAcidArrowEffect.Caster, null)
                    && hero.ActiveEnfeeblementEffect.RemainingRounds == 20 && ReferenceEquals(hero.ActiveEnfeeblementEffect.Caster, null),
                "Acid and weakness last their rounds, as nobody's attack");
            Assert(hero.ActiveTouchOfIdiocyEffect.Caster == friend, "A comrade's spell keeps its caster");
        });
    }

    // ── Gear ────────────────────────────────────────────────────────────

    private static void TestCrossbows(GameManager gm)
    {
        CharacterController archer = Hero("Archer"), without = Hero("Without Bolts");
        WithFight(gm, new[] { archer, without }, new CharacterController[0], () =>
        {
            ItemData held = ItemDatabase.CloneItem(ItemID.WeaponCrossbowHeavy), packed = ItemDatabase.CloneItem(ItemID.WeaponCrossbowLight), empty = ItemDatabase.CloneItem(ItemID.WeaponCrossbowLight);
            ItemData bolts = ItemDatabase.CloneItem(ItemID.AmmoCrossbowBolts20);
            int count = bolts.Quantity;
            Pack(archer).RightHandSlot = held;
            Pack(archer).AddItem(packed);
            Pack(archer).AddItem(bolts);
            Pack(without).RightHandSlot = empty;
            held.IsLoaded = packed.IsLoaded = empty.IsLoaded = false;
            archer.Stats.CurrentHP = -2;
            gm.Harness_RunAftermath();
            Assert(held.IsLoaded && packed.IsLoaded, "Every crossbow with bolts at hand is loaded again, in hand and in the pack, whoever loads it (CMB-343; PHB p.115)");
            Assert(bolts.Quantity == count && count > 0, "The bolt is counted when it is shot, as in a fight");
            Assert(!empty.IsLoaded, "Without a bolt it stays unloaded");
        });
    }

    private static bool OnTheMap(GameManager gm, ItemData item) => gm.Grid.Cells.Values.Any(cell => cell.GroundItems.Contains(item));

    /// <summary>
    /// The hero's sword lies on the ground, his dagger is in the pack of the dead foe who disarmed him, a dead comrade's javelin
    /// lies further off; the foe's club lies beside it, and he has a spear. The party takes nothing.
    /// </summary>
    private static void TestOwnGear(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), fallen = Hero("Fallen"), foe = Foe("Foe");
        WithFight(gm, new[] { hero, fallen }, new[] { foe }, () => gm.Harness_KeepSession(() =>
        {
            ItemData sword = ItemDatabase.CloneItem(ItemID.WeaponLongsword), dagger = ItemDatabase.CloneItem(ItemID.WeaponDagger), javelin = ItemDatabase.CloneItem(ItemID.WeaponJavelin),
                club = ItemDatabase.CloneItem(ItemID.WeaponClub), spear = ItemDatabase.CloneItem(ItemID.WeaponSpear);
            Pack(hero).RightHandSlot = sword;
            Pack(hero).AddItem(dagger);
            Pack(fallen).AddItem(javelin);
            foe.Stats.ChallengeRating = "1";
            gm.Harness_NoteGearAtStart(hero, fallen);

            Pack(hero).RightHandSlot = null;
            gm.Grid.GetCell(12, 12).AddGroundItem(sword);
            Pack(hero).RemoveItem(dagger);
            Pack(foe).AddItem(dagger);
            Pack(foe).AddItem(spear);
            Pack(fallen).RemoveItem(javelin);
            gm.Grid.GetCell(13, 12).AddGroundItem(javelin);
            gm.Grid.GetCell(13, 12).AddGroundItem(club);
            foe.Stats.CurrentHP = -10;
            fallen.Stats.CurrentHP = -10;
            int stash = -1;
            var offered = new List<ItemData>();
            bool back = false, clubThere = false;
            gm.Harness_RunPostFight(new PostFightContext { FullRest = false }, new QuietDecider
            {
                Look = ctx =>
                {
                    offered.AddRange(ctx.Loot.SelectMany(l => l.RemainingInstances).Select(i => i.Item));
                    back = Pack(hero).GeneralSlots.Contains(sword) && Pack(hero).GeneralSlots.Contains(dagger) && Pack(fallen).GeneralSlots.Contains(javelin);
                    clubThere = OnTheMap(gm, club);
                    stash = gm.PartyStash.Count;
                }
            });
            Assert(back, "The party's own gear, dropped, thrown or taken from it, is back in its owners' packs before the loot is shown, a dead owner's too (R23)");
            Assert(!offered.Contains(sword) && !offered.Contains(dagger) && !offered.Contains(javelin) && offered.Contains(club) && offered.Contains(spear) && clubThere,
                "The loot offers the foe's gear alone", string.Join(", ", offered.Select(i => i.Name)));
            Assert(!OnTheMap(gm, club) && !OnTheMap(gm, sword) && !OnTheMap(gm, javelin), "What nobody took is gone from the map when the party leaves it (ITM-561)");
            Assert(gm.PartyStash.Count == stash && !Pack(foe).GeneralSlots.Contains(dagger) && Pack(hero).GeneralSlots.Count(i => i == sword) == 1, "Nothing is there twice, and the stash got nothing");
        }));
    }

    /// <summary>A job of one fight answers the gate with no: nothing touches the party, and its gear is offered with the loot as before.</summary>
    private static void TestGateAnsweredNo(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), foe = Foe("Foe");
        WithFight(gm, new[] { hero }, new[] { foe }, () => gm.Harness_KeepSession(() =>
        {
            ItemData sword = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
            Pack(hero).RightHandSlot = sword;
            foe.Stats.ChallengeRating = "1";
            gm.Harness_NoteGearAtStart(hero);
            Pack(hero).RightHandSlot = null;
            gm.Grid.GetCell(12, 12).AddGroundItem(sword);
            gm.ApplyCondition(hero, CombatConditionType.Prone, -1, hero);
            CommandUndeadEffectData link = Dominate(foe, hero);
            foe.Stats.CurrentHP = -10;
            string seen = "";
            gm.Harness_RunPostFight(new PostFightContext { FullRest = false }, new QuietDecider
            {
                Gate = false,
                Look = ctx => seen = $"prone {hero.HasCondition(CombatConditionType.Prone)}, master {link.Caster == foe}, sword {ctx.Loot.Any(l => l.RemainingInstances.Any(i => i.Item == sword))}"
            });
            Assert(seen == "prone True, master True, sword True", "Without the aftermath the party is as the fight left it", seen);
        }));
    }

    // ── The rest, and the other way out of a fight ──────────────────────

    private static void TestScoreOfZeroAfterTheRest(GameManager gm)
    {
        CharacterController dull = Hero("Dull"), weak = Hero("Weak"), frail = Hero("Frail");
        WithFight(gm, new[] { dull, weak, frail }, new CharacterController[0], () =>
        {
            string State(CharacterController c) => $"helpless {Rounds(c, CombatConditionType.Helpless)}, unconscious {Rounds(c, CombatConditionType.Unconscious)}, {c.CurrentHPState}";
            dull.ApplyAbilityDrain(AbilityType.WIS, 14, "Test");
            dull.Stats.CurrentHP = -3; // whose recovery ends an unconsciousness of its own
            weak.ApplyAbilityDamage(AbilityType.STR, 14, "Test");
            frail.ApplyAbilityDamage(AbilityType.CON, 14, "Test");
            Assert(frail.IsDead, "Control: a Constitution of 0 kills");
            gm.Harness_RestorePartyAfterCombat();
            Assert(State(dull) == "helpless -1, unconscious -1, Healthy", "The rest heals no drain, so a hero with Wisdom 0 is still comatose after it (CHR-236)", State(dull));
            Assert(State(weak) == "helpless -1, unconscious gone, Healthy", "One with Strength 0 is still helpless", State(weak));
            Assert(!frail.IsDead, "Today the free rest raises one whose Constitution is 0 too (CORE-015)", State(frail));
            dull.RemoveAbilityDrain(AbilityType.WIS, 1);
            weak.HealAbilityDamage(AbilityType.STR, 1);
            Assert(State(dull) == "helpless gone, unconscious gone, Healthy" && State(weak) == "helpless gone, unconscious gone, Healthy",
                "A point healed wakes them", State(dull) + "; " + State(weak));
        });
    }

    /// <summary>GameManager.OnCombatEnded: the turn order runs dry (CORE-002). An enemy still stands, so no loot window opens.</summary>
    private static void TestWhenTheTurnOrderRunsDry(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), foe = Foe("Foe");
        WithFight(gm, new[] { hero }, new[] { foe }, () => gm.Harness_KeepSession(() =>
        {
            gm.ApplyCondition(hero, CombatConditionType.BestowCurseActionLoss, -1, foe);
            gm.ApplyCondition(hero, CombatConditionType.Shaken, 6, foe, sourceId: "test");
            gm.ApplyCondition(hero, CombatConditionType.Prone, -1, hero);
            gm.ApplyCondition(foe, CombatConditionType.Shaken, 6, hero);
            gm.GetComponent<TurnService>().EndCombat();
            Assert(gm.CurrentPhase == GameManager.TurnPhase.CombatOver, "Control: the turn order ran dry and the fight is over");
            Assert(Rounds(hero, CombatConditionType.BestowCurseActionLoss) == "-1" && Rounds(hero, CombatConditionType.Shaken) == "6" && Rounds(hero, CombatConditionType.Prone) == "gone",
                "This way out of a fight ends what goes with it and leaves the rest", string.Join(", ", hero.GetActiveConditions().Select(e => e.Type)));
            Assert(gm.GetActiveConditions(hero).Find(c => c.Type == CombatConditionType.Shaken).SourceId == "test", "With the record of what caused it");
            Assert(foe.GetActiveConditions().Count == 0, "The enemies' conditions end here as before");
        }));
    }

    private static void TestAidAnother(GameManager gm)
    {
        CharacterController hero = Hero("Hero"), friend = Hero("Friend"), foe = Foe("Foe");
        WithFight(gm, new[] { hero, friend }, new[] { foe }, () => gm.Harness_KeepSession(() =>
        {
            gm.ActiveAidBonuses.Add(new GameManager.AidBonus { Aider = friend, Beneficiary = hero, Target = foe, Type = GameManager.AidType.Offense, Bonus = 2 });
            Assert(gm.GetAidAnotherAttackBonuses(hero, foe).Count == 1, "Control: a friend's help waits for the hero's blow");
            gm.Harness_ResetForNextEncounter();
            Assert(gm.ActiveAidBonuses.Count == 0, "It does not wait for the next creature in the foe's place (CMB-417)");
        }));
    }

    // ── A curse on an ability score (CRE-291) ───────────────────────────

    private static readonly AbilityType[] Scores = { AbilityType.STR, AbilityType.DEX, AbilityType.CON, AbilityType.INT, AbilityType.WIS, AbilityType.CHA };

    /// <summary>A Bestow Curse on <paramref name="ability"/> that lands, through the game's own handler.</summary>
    private static void CurseScore(GameManager gm, CharacterController caster, CharacterController target, AbilityType ability)
        => AftermathSplitTests.Curse(gm, caster, target, 0, Array.IndexOf(Scores, ability));

    private static string CurseState(CharacterController c, AbilityType ability) => AftermathSplitTests.CurseState(c, ability);

    private static void TestCurseIsNoDamage(GameManager gm)
    {
        CharacterController priest = Hero("Priest", "Cleric"), hero = Hero("Hero"), foe = Foe("Foe", "Cleric");
        WithFight(gm, new[] { priest, hero }, new[] { foe }, () =>
        {
            int modifier = hero.Stats.STRMod;
            hero.ApplyAbilityDamage(AbilityType.STR, 4, "Test"); // Strength 14
            CurseScore(gm, foe, hero, AbilityType.STR);
            Assert(CurseState(hero, AbilityType.STR) == "STR 4, damage 4, curse 6, 1 record(s)" && hero.Stats.STRMod == modifier - 5,
                "The curse takes 6 beside the ability damage", CurseState(hero, AbilityType.STR) + $", modifier {hero.Stats.STRMod}");

            hero.HealAbilityDamageDaily();
            Assert(CurseState(hero, AbilityType.STR) == "STR 5, damage 3, curse 6, 1 record(s)", "A day's healing mends the damage", CurseState(hero, AbilityType.STR));
            hero.HealAbilityDamage(AbilityType.STR, 99);
            hero.HealAbilityDamageDaily();
            const string cursed = "STR 8, damage 0, curse 6, 1 record(s)";
            Assert(CurseState(hero, AbilityType.STR) == cursed, "The damage healed, the -6 stays (PHB p.203, DMG p.290)", CurseState(hero, AbilityType.STR));
            foreach (string id in new[] { SpellNames.RESTORATION, SpellNames.GREATER_RESTORATION, SpellNames.HEAL })
            {
                gm.Harness_ApplySpellBuff(priest, hero, AftermathSplitTests.Spell(id));
                Assert(CurseState(hero, AbilityType.STR) == cursed && hero.StatusEffectManager.HasEffect(SpellNames.BESTOW_CURSE), id + " does not lift a curse", CurseState(hero, AbilityType.STR));
            }
            FightAftermath.EndFightStates(gm, hero);
            Assert(CurseState(hero, AbilityType.STR) == cursed, "Nor does the end of the fight", CurseState(hero, AbilityType.STR));

            hero.ApplyAbilityDamage(AbilityType.STR, 2, "Test");
            gm.Harness_RunSingleTargetHandler(priest, hero, AftermathSplitTests.Spell(SpellNames.REMOVE_CURSE));
            Assert(CurseState(hero, AbilityType.STR) == "STR 12, damage 2, curse 0, 0 record(s)" && !hero.StatusEffectManager.HasEffect(SpellNames.BESTOW_CURSE),
                "Remove Curse does, and heals no ability damage (PHB p.270)", CurseState(hero, AbilityType.STR));
        });
    }

    private static void TestCurseNeverBelowOne(GameManager gm)
    {
        CharacterController foe = Foe("Foe", "Cleric"), corpse = Hero("Corpse"), both = Hero("Both");
        CharacterController[] weak = Scores.Select(a => Hero("Weak " + a)).ToArray();
        WithFight(gm, weak.Concat(new[] { corpse, both }).ToArray(), new[] { foe }, () =>
        {
            string Fate(CharacterController c) => $"{CurseState(c, AbilityType.CON)}, helpless {Rounds(c, CombatConditionType.Helpless)}, unconscious {Rounds(c, CombatConditionType.Unconscious)}, dead {c.IsDead}";
            for (int i = 0; i < Scores.Length; i++)
            {
                AbilityType ability = Scores[i];
                CharacterController c = weak[i];
                c.ApplyAbilityDrain(ability, c.Stats.GetEffectiveAbilityScore(ability) - 4, "Test");
                CurseScore(gm, foe, c, ability);
                Assert(c.Stats.GetEffectiveAbilityScore(ability) == 1 && !c.IsDead && !c.HasCondition(CombatConditionType.Helpless) && !c.HasCondition(CombatConditionType.Unconscious),
                    $"A {ability} of 4 falls to 1, and the hero stands (PHB p.203)", CurseState(c, ability) + ", " + Fate(c));
            }

            CharacterController strong = weak[0];
            strong.Stats.WondrousEnhancementSTR = 4;
            Assert(strong.Stats.EffectiveSTRScore == 2, "The minimum is that of the whole score: Strength 4 with a belt's 4 and the curse is 2", strong.Stats.EffectiveSTRScore.ToString());
            strong.Stats.WondrousEnhancementSTR = 0;

            // Damage counts against the creature's own score, whichever came first; only that brings it to 0 (delegated RAW reading).
            CurseScore(gm, foe, both, AbilityType.WIS); // Wisdom 14
            both.ApplyAbilityDamage(AbilityType.WIS, 13, "Test");
            Assert(CurseState(both, AbilityType.WIS) == "WIS 1, damage 13, curse 6, 1 record(s)" && !both.HasCondition(CombatConditionType.Helpless), "Damage that leaves 1 point of the own score leaves 1 under the curse", CurseState(both, AbilityType.WIS));
            both.ApplyAbilityDamage(AbilityType.WIS, 1, "Test");
            Assert(CurseState(both, AbilityType.WIS) == "WIS 0, damage 14, curse 6, 1 record(s)" && both.HasCondition(CombatConditionType.Helpless), "Damage of the whole score brings it to 0", CurseState(both, AbilityType.WIS));
            CurseTracker.LiftAll(both, out _);
            Assert(CurseState(both, AbilityType.WIS) == "WIS 0, damage 14, curse 0, 0 record(s)" && both.HasCondition(CombatConditionType.Helpless), "And the end of the curse does not raise it", CurseState(both, AbilityType.WIS));

            corpse.Stats.CON = CharacterStats.NO_SCORE;
            CurseScore(gm, foe, corpse, AbilityType.CON);
            Assert(corpse.Stats.GetEffectiveAbilityScore(AbilityType.CON) == CharacterStats.NO_SCORE && corpse.Stats.EffectiveCONScore == CharacterStats.NO_SCORE
                    && corpse.Stats.LastingAbilityScore(AbilityType.CON) == CharacterStats.NO_SCORE && !corpse.IsDead,
                "A creature without the score has nothing to lose (MM p.312)", Fate(corpse));
        });
    }

    private static void TestTwoCurses(GameManager gm)
    {
        CharacterController priest = Hero("Priest", "Cleric"), hero = Hero("Hero"), foe = Foe("Foe", "Cleric");
        WithFight(gm, new[] { priest, hero }, new[] { foe }, () =>
        {
            CurseScore(gm, foe, hero, AbilityType.STR);
            CurseScore(gm, foe, hero, AbilityType.STR);
            Assert(CurseState(hero, AbilityType.STR) == "STR 8, damage 0, curse 6, 2 record(s)", "The same curse twice takes 6 once (PHB p.172)", CurseState(hero, AbilityType.STR));
            CurseTracker.RemoveCurseById(hero, CurseTracker.GetCurses(hero)[0].CurseId);
            Assert(CurseState(hero, AbilityType.STR) == "STR 8, damage 0, curse 6, 1 record(s)", "With one of them gone the other still takes it", CurseState(hero, AbilityType.STR));
            CurseTracker.RemoveCurseById(hero, CurseTracker.GetCurses(hero)[0].CurseId);
            Assert(CurseState(hero, AbilityType.STR) == "STR 14, damage 0, curse 0, 0 record(s)", "With both gone nothing is taken", CurseState(hero, AbilityType.STR));
            CurseScore(gm, foe, hero, AbilityType.STR);
            CurseScore(gm, foe, hero, AbilityType.DEX);
            CurseTracker.RemoveCursesBySource(hero, SpellNames.BESTOW_CURSE);
            Assert(CurseState(hero, AbilityType.STR) + ", " + CurseState(hero, AbilityType.DEX) == "STR 14, damage 0, curse 0, 0 record(s), DEX 12, damage 0, curse 0, 0 record(s)",
                "Nor after all curses of one spell go", CurseState(hero, AbilityType.STR) + ", " + CurseState(hero, AbilityType.DEX));

            CurseScore(gm, foe, hero, AbilityType.STR);
            CurseScore(gm, foe, hero, AbilityType.STR);
            gm.Harness_RunSingleTargetHandler(priest, hero, AftermathSplitTests.Spell(SpellNames.REMOVE_CURSE));
            Assert(CurseState(hero, AbilityType.STR) == "STR 14, damage 0, curse 0, 0 record(s)", "Remove Curse lifts every curse (PHB p.270)", CurseState(hero, AbilityType.STR));
        });
    }

    private static void TestWishLiftsCurses(GameManager gm)
    {
        CharacterController mage = Hero("Mage", "Wizard"), hero = Hero("Hero"), foe = Foe("Foe", "Cleric");
        WithFight(gm, new[] { mage, hero }, new[] { foe }, () =>
        {
            CurseScore(gm, foe, hero, AbilityType.STR);
            AftermathSplitTests.Curse(gm, foe, hero, 1);
            WishExecutor.ExecuteWish(mage, WishOption.RemoveInjuriesAfflictions, hero, affliction: WishAfflictionType.AbilityDamage, isItemWish: true);
            Assert(CurseState(hero, AbilityType.STR) == "STR 8, damage 0, curse 6, 2 record(s)" && hero.HasCondition(CombatConditionType.BestowCurseGeneralPenalty),
                "A wish that heals ability damage heals no curse", CurseState(hero, AbilityType.STR));
            WishExecutor.ExecuteWish(mage, WishOption.UndoHarmfulEffects, hero, isItemWish: true);
            Assert(CurseState(hero, AbilityType.STR) == "STR 14, damage 0, curse 0, 0 record(s)" && !hero.HasCondition(CombatConditionType.BestowCurseGeneralPenalty)
                    && !hero.StatusEffectManager.HasEffect(SpellNames.BESTOW_CURSE),
                "One that undoes harmful effects lifts them all, penalty, condition and records (PHB p.203)", CurseState(hero, AbilityType.STR));
        });
    }
}
}
#endif
