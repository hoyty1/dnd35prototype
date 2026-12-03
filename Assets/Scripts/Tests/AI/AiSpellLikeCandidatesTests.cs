#if UNITY_EDITOR
using System.Collections.Generic;
using DND35.AI;
using DND35.AI.Profiles;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 16 step 16 (docs/designs/mm_specials_batch16.md, b16-spell-like-ai; design choice DC5): the AI's spell-like
/// candidates (<see cref="AiSpellLikeCandidates"/>) and the Caster archetype rule. Pure (either mode): the cap of 6, the
/// candidate tag, the definition test (a combat ability counts, an out-of-combat or missing one does not) and the profile it
/// picks for a Caster archetype (SpellcasterAIProfile with a combat ability, the Brute fallback without), the spawn's
/// spell-list test kept apart (no SpellcastingComponent for an SLA). Play mode only (a scene GameManager; skipped
/// otherwise): an SLA-only fighter's candidates, capped at 6 and ordered by spell level, then uses left (at will first);
/// out-of-combat abilities skipped before the cap; a spent 1/day ability dropped and an at-will one kept; the caster level
/// and range at the stated level or the Hit Dice; the trace description with the use count; the AI's cast gates
/// (CanCastAnything, only for a combat ability since the step 16 review; the melee routines' cast-first default, the
/// ranged-means test); the legal set's cast entry (ActorActionSet, AI-080); a self-only ability and the shared target rule
/// (SpellLikeAbilityRules.TargetRefusal, SPL-364); a slot caster's candidate (the MM p.315 level, no slot reserve, no
/// conserve term).
/// </summary>
public static class AiSpellLikeCandidatesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== AI SPELL-LIKE CANDIDATES TESTS (batch 16 step 16) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        NPCDatabase.Init();

        TestPure();
        TestDefinitions();

        if (GameManager.Instance != null)
        {
            TestCandidates();
            TestGates(GameManager.Instance);
            TestSlotCaster(GameManager.Instance);
        }
        else
        {
            Debug.Log("  SKIP: the creature checks (no scene GameManager; they run in the Play pass)");
        }

        Debug.Log($"====== AI Spell-Like Candidates Results: {_passed} passed, {_failed} failed ======");
    }

    private static void TestPure()
    {
        Assert(AiSpellLikeCandidates.MaxSpellLikeCandidates == 6, "DC5: at most 6 spell-like candidates per decision");
        SpellData template = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
        SpellData tagged = template.Clone();
        tagged.AiSpellLikeSource = new CastSource { Kind = CastSourceKind.SpellLike, SpellLikeId = SpellNames.MAGIC_MISSILE, SpellLikeCasterLevel = 9 };
        Assert(AiSpellLikeCandidates.IsSpellLikeCandidate(tagged) && !AiSpellLikeCandidates.IsSpellLikeCandidate(template)
               && !AiSpellLikeCandidates.IsSpellLikeCandidate(null),
            "IsSpellLikeCandidate reads SpellData.AiSpellLikeSource");
        Assert(AiSpellLikeCandidates.CasterLevelFor(null, tagged) == 9 && AiSpellLikeCandidates.CasterLevelFor(null, template) == null,
            "CasterLevelFor: the ability's stated caster level, null for another spell");
        Assert(AiItemCastCandidates.CasterLevelFor(null, tagged) == 9,
            "The AI's caster level for valuing (AiItemCastCandidates.CasterLevelFor) reads the ability's (MM p.315)");
        Assert(AiItemCastCandidates.RangeSquaresFor(null, tagged) == tagged.GetRangeSquaresForCasterLevel(9),
            "The AI's range reads the ability's caster level", "" + AiItemCastCandidates.RangeSquaresFor(null, tagged));
        Assert(AiMetamagicPlanner.RangeSquaresFor(null, tagged) == tagged.GetRangeSquaresForCasterLevel(9),
            "The planner's range (the target prefilters, the approach) reads it too");
        Assert(SpellCastRequest.AiMetamagicFor(tagged) == null, "A spell-like candidate carries no metamagic (DR2)");
    }

    private static void TestDefinitions()
    {
        NPCDefinition goblin = NPCDatabase.Get("goblin");
        if (goblin == null)
        {
            Assert(false, "The goblin exists in NPCDatabase");
            return;
        }
        Assert(!AiSpellLikeCandidates.DefinitionHasCombatAbility(null) && !AiSpellLikeCandidates.DefinitionHasCombatAbility(goblin),
            "A definition with no list has no combat ability");

        NPCDefinition combat = goblin.Clone();
        combat.AIProfileArchetype = NPCAIProfileArchetype.Caster;
        combat.SpellLikeAbilities = new List<SpellLikeAbility> { new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 } };
        NPCDefinition utility = goblin.Clone();
        utility.AIProfileArchetype = NPCAIProfileArchetype.Caster;
        utility.SpellLikeAbilities = new List<SpellLikeAbility>
        {
            new SpellLikeAbility { SpellId = SpellNames.DETECT_MAGIC, UsesPerDay = 0 },
            new SpellLikeAbility { SpellId = SpellNames.LIGHT, UsesPerDay = 0 },
            new SpellLikeAbility { SpellId = "no_such_spell", UsesPerDay = 1 }
        };
        Assert(AiSpellLikeCandidates.DefinitionHasCombatAbility(combat), "A combat spell-like ability counts (magic missile)");
        Assert(!AiSpellLikeCandidates.DefinitionHasCombatAbility(utility),
            "Out-of-combat abilities (detect magic, light; DC5) and a missing spell (DR4) do not");
        Assert(GameManager.DefinitionGivesSpells(combat, null) && !GameManager.DefinitionGivesSpellList(combat, null),
            "DefinitionGivesSpells counts the ability; the spawn's spell-list test does not (no SpellcastingComponent for an SLA, F3)");
        Assert(GameManager.RuntimeAIProfileTypeFor(combat, null) == typeof(SpellcasterAIProfile),
            "A Caster archetype with a combat spell-like ability gets SpellcasterAIProfile (step 16)",
            "" + GameManager.RuntimeAIProfileTypeFor(combat, null));
        Assert(GameManager.RuntimeAIProfileTypeFor(utility, null) == typeof(BruteAIProfile),
            "A Caster archetype whose abilities have no combat effect keeps the Brute fallback (batch 13's rule, AI-038)",
            "" + GameManager.RuntimeAIProfileTypeFor(utility, null));
        Assert(goblin.SpellLikeAbilities == null || goblin.SpellLikeAbilities.Count == 0, "The database template is unchanged (CRE-023)");
    }

    private static void TestCandidates()
    {
        CharacterController c = null;
        try
        {
            c = Create("SLA AI Fixture", 5);
            int granted = SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.RAY_OF_FROST, UsesPerDay = 0 },
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1, CasterLevel = 9 },
                new SpellLikeAbility { SpellId = SpellNames.SLEEP, UsesPerDay = 0 },
                new SpellLikeAbility { SpellId = SpellNames.SCORCHING_RAY, UsesPerDay = 3 },
                new SpellLikeAbility { SpellId = SpellNames.BLINDNESS_DEAFNESS, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.FIREBALL, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.LIGHTNING_BOLT, UsesPerDay = 2 },
                new SpellLikeAbility { SpellId = SpellNames.DAZE, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.DETECT_MAGIC, UsesPerDay = 0 },
                new SpellLikeAbility { SpellId = SpellNames.LIGHT, UsesPerDay = 0 }
            }, "test");
            Assert(granted == 10, "The fixture is granted its ten abilities", "" + granted);

            List<SpellData> list = AiSpellLikeCandidates.Candidates(c, false, out int considered);
            string ids = string.Join(",", list.ConvertAll(s => s.SpellId));
            Assert(considered == 10, "Every granted ability is looked at", "" + considered);
            Assert(list.Count == 6, "DC5: at most 6 candidates", ids);
            string expected = string.Join(",", new[]
            {
                SpellNames.LIGHTNING_BOLT, SpellNames.FIREBALL, SpellNames.SCORCHING_RAY, SpellNames.BLINDNESS_DEAFNESS,
                SpellNames.SLEEP, SpellNames.MAGIC_MISSILE
            });
            Assert(ids == expected, "DC5's order: the highest spell level first, then the most uses left (at will first)", ids);
            // Exact ids: "light" is a substring of "lightning_bolt".
            Assert(!list.Exists(s => s.SpellId == SpellNames.DETECT_MAGIC) && !list.Exists(s => s.SpellId == SpellNames.LIGHT),
                "Out-of-combat abilities are skipped before the cap (HasNoModelledCombatEffect)", ids);
            bool tagged = true;
            for (int i = 0; i < list.Count; i++)
                tagged &= list[i].AiSpellLikeSource != null && list[i].AiSpellLikeSource.IsSpellLike
                          && list[i].AiSpellLikeSource.SpellLikeId == list[i].SpellId && !ReferenceEquals(list[i], SpellDatabase.GetSpell(list[i].SpellId));
            Assert(tagged, "Each candidate is a clone carrying its ability's source (never the template)");

            SpellData missile = list.Find(s => s.SpellId == SpellNames.MAGIC_MISSILE);
            SpellData sleep = list.Find(s => s.SpellId == SpellNames.SLEEP);
            Assert(missile != null && AiItemCastCandidates.CasterLevelFor(c, missile) == 9
                   && AiItemCastCandidates.RangeSquaresFor(c, missile) == missile.GetRangeSquaresForCasterLevel(9),
                "A stated caster level (9) is the AI's caster level and range (MM p.315)");
            Assert(sleep != null && AiItemCastCandidates.CasterLevelFor(c, sleep) == c.Stats.GetHitDice(),
                "With none stated, the Hit Dice", sleep != null ? "" + AiItemCastCandidates.CasterLevelFor(c, sleep) : "none");
            float missileDamage = missile != null ? DND35.AI.Valuation.SpellValue.AverageDamage(missile, c) : -1f;
            Assert(Mathf.Approximately(missileDamage, 17.5f),
                "The valuation counts a spell-like magic missile's missiles at its caster level 9 (five, 17.5; PHB p.251), not the fixture's 5 Hit Dice (three)",
                "" + missileDamage);
            string describe = missile != null ? AiSpellLikeCandidates.Describe(c, missile) : "";
            Assert(describe.Contains("spell-like") && describe.Contains("1/1") && describe.Contains("CL 9"),
                "The trace names the use count and caster level", describe);
            Assert(AiSpellLikeCandidates.Describe(c, SpellDatabase.GetSpell(SpellNames.FIREBALL)) == SpellDatabase.GetSpell(SpellNames.FIREBALL).Name,
                "Another spell's description is the planner's (unchanged)");

            // Uses left: spending the 1/day abilities drops them; the at-will ones stay.
            SpellLikeAbilityRules.Spend(c, SpellNames.MAGIC_MISSILE);
            SpellLikeAbilityRules.Spend(c, SpellNames.FIREBALL);
            SpellLikeAbilityRules.Spend(c, SpellNames.BLINDNESS_DEAFNESS);
            SpellLikeAbilityRules.Spend(c, SpellNames.DAZE);
            List<SpellData> after = AiSpellLikeCandidates.Candidates(c, false, out _);
            string afterIds = string.Join(",", after.ConvertAll(s => s.SpellId));
            Assert(!afterIds.Contains(SpellNames.MAGIC_MISSILE) && !afterIds.Contains(SpellNames.FIREBALL) && !afterIds.Contains(SpellNames.DAZE),
                "A spent 1/day ability is no candidate (MM p.315)", afterIds);
            Assert(afterIds.Contains(SpellNames.SLEEP) && afterIds.Contains(SpellNames.RAY_OF_FROST),
                "An at-will ability is always a candidate, the spent ones' places freed for it", afterIds);
            Assert(AiSpellLikeCandidates.Build(c, SpellNames.MAGIC_MISSILE, out string refusal) == null && refusal == SpellLikeAbilityRules.RefusalNoUsesLeft,
                "Build names the refusal of a spent ability", refusal);
            Assert(AiSpellLikeCandidates.Build(c, SpellNames.LIGHT, out string noEffect) == null && noEffect == "no modelled combat effect",
                "Build names the no-effect skip", noEffect);
        }
        finally
        {
            TestHelpers.Cleanup(Go(c));
        }
    }

    private static void TestGates(GameManager gm)
    {
        CharacterController c = null;
        CharacterController utility = null;
        try
        {
            c = Create("SLA Gate Fixture", 1);
            utility = Create("SLA Utility Fixture", 1);
            bool rangedBefore = AiRangeRules.HasRangedMeans(c);
            Assert(!c.Stats.IsSpellcaster && c.Spellcasting == null && !AiSpellLikeCandidates.CanCastAnything(c)
                   && !AIProfile.DefaultShouldTryCastBeforeMelee(c),
                "A fighter with no ability has nothing to cast");
            Assert(!ActorActionSet.AllowsNow(gm, c, ActionIds.CastSpell), "Nor the legal set's cast entry");

            SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 }
            }, "test");
            Assert(AiSpellLikeCandidates.CanCastAnything(c), "An SLA-only creature can cast (F3: no SpellcastingComponent needed)");
            Assert(AIProfile.DefaultShouldTryCastBeforeMelee(c) && AIProfile.HasCastFirstSpellLikeAbility(c),
                "The melee routines' cast-first default counts a combat spell-like ability");
            Assert(!rangedBefore && AiRangeRules.HasRangedMeans(c),
                "The ranged-means test counts a spell-like magic missile (range beyond touch)");
            Assert(ActorActionSet.AllowsNow(gm, c, ActionIds.CastSpell) && AiLegal.CanUse(c, ActionIds.CastSpell, gm),
                "The legal set allows its cast entry (AI-080: the AI's spell-like cast is in the set)");

            SpellLikeAbilityRules.Spend(c, SpellNames.MAGIC_MISSILE);
            Assert(!AiSpellLikeCandidates.CanCastAnything(c) && !AIProfile.DefaultShouldTryCastBeforeMelee(c),
                "Its one use spent, it has nothing to cast");

            SpellLikeAbilityRules.GrantAll(utility.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.LIGHT, UsesPerDay = 0 }
            }, "test");
            Assert(SpellLikeAbilityRules.HasUsable(utility) && !AiSpellLikeCandidates.HasUsableCombatAbility(utility)
                   && !AiSpellLikeCandidates.CanCastAnything(utility) && !AIProfile.DefaultShouldTryCastBeforeMelee(utility)
                   && !AiRangeRules.HasRangedMeans(utility) && AiSpellLikeCandidates.Candidates(utility, false, out _).Count == 0,
                "An at-will light is usable (the rules' gate) but no candidate: the AI's cast gates stay shut, no cast-first, no ranged means (DC5)");

            SpellLikeAbilityRules.GrantAll(utility.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 0, SelfOnly = true }
            }, "self");
            SpellData self = AiSpellLikeCandidates.Candidates(utility, false, out _).Find(s => s.SpellId == SpellNames.MAGIC_MISSILE);
            Assert(self != null && AiSpellLikeCandidates.IsSelfOnly(utility, self)
                   && !AiSpellLikeCandidates.IsSelfOnly(c, SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE)),
                "IsSelfOnly reads the ability's self-only flag (the AI aims it at the user alone)");
            Assert(SpellLikeAbilityRules.TargetRefusal(utility, SpellNames.MAGIC_MISSILE, c) == SpellLikeAbilityRules.RefusalSelfOnlyTarget
                   && SpellLikeAbilityRules.TargetRefusal(utility, SpellNames.MAGIC_MISSILE, utility) == null
                   && SpellLikeAbilityRules.TargetRefusal(utility, SpellNames.MAGIC_MISSILE, null) == null
                   && SpellLikeAbilityRules.TargetRefusal(utility, SpellNames.LIGHT, c) == null,
                "The shared rule (SPL-364): a self-only ability refuses another target, not its user or an area's aim; another ability refuses none");
            Assert(SpellLikeAbilityRules.IsSelfOnlyUse(utility, SpellLikeAbilityRules.SourceFor(utility, SpellNames.MAGIC_MISSILE))
                   && !SpellLikeAbilityRules.IsSelfOnlyUse(utility, SpellLikeAbilityRules.SourceFor(utility, SpellNames.LIGHT))
                   && !SpellLikeAbilityRules.IsSelfOnlyUse(utility, null),
                "IsSelfOnlyUse (the PC aim's test) reads the use's source");
            Assert(AiSpellLikeCandidates.Build(utility, SpellNames.FIREBALL, out string notGranted) == null && notGranted == SpellLikeAbilityRules.RefusalNotGranted,
                "Build names the refusal of an ability it was not granted", notGranted);
        }
        finally
        {
            TestHelpers.Cleanup(Go(c), Go(utility));
        }
    }

    /// <summary>
    /// A cleric 5 with its class slots (a SpellcastingComponent) and spell-like abilities (batch 16 step 16 review): the
    /// valuation reads a candidate's MM p.315 level, not the class list's (blindness/deafness: cleric 3, spell-like 2); the
    /// resource term spends no slot; the profile's conserve term skips a 3rd-level spell-like ability while it still
    /// applies to the cleric's 3rd-level slot spell; a lightning bolt with a stated caster level 9 is valued at 9d6; the
    /// hold of a self-only barkskin is refused.
    /// </summary>
    private static void TestSlotCaster(GameManager gm)
    {
        CharacterController cleric = null;
        SpellcasterAIProfile profile = null;
        try
        {
            cleric = TestHelpers.CreateCleric("SLA Slot Cleric", 5);
            SpellcastingComponent sc = cleric.Spellcasting;
            if (sc == null)
            {
                sc = cleric.gameObject.AddComponent<SpellcastingComponent>();
                sc.Init(cleric.Stats);
            }
            SpellLikeAbilityRules.GrantAll(cleric.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.BLINDNESS_DEAFNESS, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.LIGHTNING_BOLT, UsesPerDay = 1, CasterLevel = 9 },
                new SpellLikeAbility { SpellId = SpellNames.BARKSKIN, UsesPerDay = 1, SelfOnly = true }
            }, "test");
            SpellData blind = AiSpellLikeCandidates.Build(cleric, SpellNames.BLINDNESS_DEAFNESS, out string blindRefusal);
            int classLevel = blind != null ? sc.GetCastingSpellLevel(blind) : -1;
            Assert(blind != null && blind.SpellLevel == 2 && classLevel == 3,
                "The fixture: a spell-like blindness/deafness is 2nd level (sorcerer/wizard, MM p.315), the cleric list's 3rd",
                blind != null ? blind.SpellLevel + " vs " + classLevel : blindRefusal);
            Assert(blind != null && DND35.AI.Valuation.SpellValue.CastingLevel(cleric, blind) == blind.SpellLevel,
                "The valuation's level of a candidate is its clone's MM p.315 level, not the class list's",
                blind != null ? "" + DND35.AI.Valuation.SpellValue.CastingLevel(cleric, blind) : "none");
            string resourceReason = null;
            float resource = blind != null ? AISpellcastingStrategist.GetResourceManagementScore(cleric, blind, sc, 10f, out resourceReason) : -1f;
            Assert(resource == 0f && resourceReason == "spell-like: a use, no slot spent",
                "No slot reserve for a spell-like candidate of a slot caster", resource + " " + resourceReason);

            SpellData boltValue = AiSpellLikeCandidates.Build(cleric, SpellNames.LIGHTNING_BOLT, out _);
            float boltDamage = boltValue != null ? DND35.AI.Valuation.SpellValue.AverageDamage(boltValue, cleric) : -1f;
            Assert(Mathf.Approximately(boltDamage, 31.5f),
                "The valuation sizes a spell-like lightning bolt's custom dice at its caster level 9 (9d6 = 31.5), not the cleric's 5 (5d6)",
                "" + boltDamage);

            // The self-only rule holds for a held charge too (batch 16 step 16 review): a slot caster may hold a touch
            // spell's charge (PHB p.141), but a self-only ability's use is refused at the hold, so it is never delivered to
            // another creature.
            SpellData bark = AiSpellLikeCandidates.Build(cleric, SpellNames.BARKSKIN, out string barkRefusal);
            CastOutcome hold = bark != null ? gm.CheckLegality(SpellCastRequest.ForAIHoldCharge(cleric, bark)) : null;
            Assert(bark != null && bark.CanHoldCharge() && hold != null && hold.Kind == CastOutcomeKind.Refused
                   && hold.Reason == SpellLikeAbilityRules.RefusalSelfOnlyTarget,
                "The cast core refuses holding a self-only touch ability's charge, for every caster",
                bark == null ? barkRefusal : hold == null ? "no outcome" : hold.Kind + " " + hold.Reason);

            profile = ScriptableObject.CreateInstance<SpellcasterAIProfile>();
            profile.SpellSelection.ConserveHighLevelSpells = true;
            var all = new List<CharacterController> { cleric };
            SpellData bolt = AiSpellLikeCandidates.Build(cleric, SpellNames.LIGHTNING_BOLT, out string boltRefusal);
            SpellData slotSpell = SpellDatabase.GetSpell(SpellNames.BLINDNESS_DEAFNESS).Clone();
            SpellScoreTerms boltTerms = ScoreTerms(profile, bolt, cleric, all, gm);
            SpellScoreTerms slotTerms = ScoreTerms(profile, slotSpell, cleric, all, gm);
            Assert(bolt != null && bolt.SpellLevel == 3 && boltTerms != null && !boltTerms.Has("conserve"),
                "A 3rd-level spell-like ability takes no conserve term (a use is not a slot)",
                bolt != null ? (boltTerms != null ? boltTerms.Describe() : "no terms") : boltRefusal);
            Assert(slotTerms != null && slotTerms.Has("conserve"),
                "The cleric's 3rd-level slot spell still does (the term is unchanged for slots)",
                slotTerms != null ? slotTerms.Describe() : "no terms");
        }
        finally
        {
            if (profile != null)
                Object.DestroyImmediate(profile);
            TestHelpers.Cleanup(Go(cleric));
        }
    }

    private static SpellScoreTerms ScoreTerms(SpellcasterAIProfile profile, SpellData spell, CharacterController caster,
        List<CharacterController> all, GameManager gm)
    {
        if (spell == null)
            return null;
        SpellScoreTerms terms = null;
        SpellScoreTerms.Begin();
        try
        {
            profile.ScoreSpell(spell, caster, null, all, gm);
        }
        finally
        {
            terms = SpellScoreTerms.End();
        }
        return terms;
    }

    private static CharacterController Create(string name, int level)
    {
        var go = new GameObject(name + "_TestGO");
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        CharacterStats stats = TestHelpers.CreateStats(name: name, level: level, characterClass: "Fighter", cha: 12, bab: level, raceName: "Human");
        controller.Init(stats, Vector2Int.zero, null, null);
        inventory.Init(stats);
        return controller;
    }

    private static GameObject Go(CharacterController c) => c != null ? c.gameObject : null;

    private static void Assert(bool condition, string name, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log("  PASS: " + name);
        }
        else
        {
            _failed++;
            Debug.LogError("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }
}
}
#endif
