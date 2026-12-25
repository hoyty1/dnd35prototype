using System.Collections.Generic;
using DND35.AI.Profiles;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 15 step 12 (docs/designs/npc_spellcasting_batch15.md, b15-ai-spell-scale; AI-022, AI-082, AI-069, AI-011): the
/// AI's spell scores on the attack scale, expected hit points.
/// <list type="bullet">
/// <item>The school term is bounded 0-12 (AISpellcastingStrategist.SchoolTerm; an Evoker's Evocation 12, its Abjuration
/// 3.6), not priority x 10 (AI-022).</item>
/// <item>The effect term is expected hit points: a no-save spell on a foe with no resistance is worth its average damage
/// (SpellValue.AverageDamage, the unit of AttackValue); a Reflex-half spell between half and all of it; a foe immune to its
/// energy 0; a cure worth what the subject lost, 0 with nobody hurt; a protective buff at most the foe's round damage
/// over the horizon.</item>
/// <item>The resource term counts slots (AI-082): a prepared wizard with two slots of its only 2nd-level spell takes no
/// last-slot reserve on its first cast and takes it on its second; a sorcerer's slots left at the level are its spells per
/// day left, not its distinct known spells; the reserve takes at most half the effect.</item>
/// <item>Placeholders and spells with no combat effect are no AI candidates (HasNoModelledCombatEffect, AI-069); a spell
/// whose valued effect is 0 scores no more than doing nothing, and a profile's preferences do not lift it.</item>
/// <item>No flat setup bonus for plain buffs (AI-011 narrowed); a registered plan's follow-up still scores.</item>
/// <item>Every term is reported with its value and reason (SpellScoreTerms), and the terms sum to the score.</item>
/// <item>The step 12 review: ability buffs valued by ability (PHB p.8-9), energy immunity read through the damage
/// pipeline's getters, AC bonuses of one type not stacked (PHB p.171), Magic Missile's missiles by caster level (PHB
/// p.251), partial-caster and metamagic slot levels in the resource count, the last-cure count, the Healer's role term
/// noted; Ghost Sound and Disguise Self skipped.</item>
/// </list>
/// Builds controllers without CharacterController.Init (as AiMetamagicPlannerTests does), so it runs in edit or Play mode.
/// </summary>
public static class AiSpellScaleTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        Debug.Log("====== AI SPELL SCALE TESTS (batch 15 step 12, AI-022, AI-082, AI-069, AI-011) ======");

        TestSchoolTermRange();
        TestNoCombatEffectSpells();
        TestDamageEffectIsExpectedHitPoints();
        TestHealingAndBuffEffect();
        TestResourceTwoCopies();
        TestResourceSpontaneousSlots();
        TestNoSetupBonus();
        TestWorthlessSpellStaysAtNothing();
        TestHealerPenaltyKeepsSpellWorthCasting();
        TestControlBonusIsShareOfEffect();
        TestTermsSumToScore();
        // Batch 15 step 12 review.
        TestAbilityBuffsByAbility();
        TestImmunityFlagMakesEnergyWorthNothing();
        TestArmorClassBonusStacking();
        TestMissileCountFollowsCasterLevel();
        TestResourcePartialCaster();
        TestResourceMetamagicSlotLevel();
        TestCuresLeftCountsCureSlots();
        TestHealerRoleIsNoted();

        Debug.Log($"====== AI Spell Scale Results: {_passed} passed, {_failed} failed ======");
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

    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.01f;

    // ========== HELPERS ==========

    private static CharacterController CreateCaster(string cls, int level, int intelligence, int wis, int cha, List<string> known)
    {
        var go = new GameObject($"AiSpellScaleTest_{cls}{level}");
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: cls + " " + level, level: level, characterClass: cls,
            str: 10, dex: 14, con: 12, wis: wis, intelligence: intelligence, cha: cha,
            bab: level / 2, armorBonus: 0, shieldBonus: 0,
            damageDice: 4, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 4 * level, raceName: "Human");
        controller.Stats = stats;

        var inventory = go.AddComponent<InventoryComponent>();
        inventory.Init(stats);
        SpellComponentKit.Give(stats, inventory.CharacterInventory);

        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.SelectedSpellIds = known;
        spellComp.Init(stats);
        controller.SetTeam(CharacterTeam.Enemy);
        controller.GridPosition = new Vector2Int(10, 10);
        return controller;
    }

    private static CharacterController CreateFoe(string name, int hp, Vector2Int at)
    {
        var go = new GameObject("AiSpellScaleTest_" + name);
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: name, level: 3, characterClass: "Fighter",
            str: 16, dex: 10, con: 12, wis: 10, intelligence: 10, cha: 10,
            bab: 3, armorBonus: 0, shieldBonus: 0,
            damageDice: 8, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: hp, raceName: "Human");
        controller.Stats = stats;
        stats.CurrentHP = hp;
        var inventory = go.AddComponent<InventoryComponent>();
        inventory.Init(stats);
        controller.SetTeam(CharacterTeam.Player);
        controller.GridPosition = at;
        return controller;
    }

    private static void Cleanup(params CharacterController[] controllers)
    {
        foreach (CharacterController c in controllers)
            if (c != null && c.gameObject != null)
                Object.DestroyImmediate(c.gameObject);
    }

    // ========== TESTS ==========

    private static void TestSchoolTermRange()
    {
        Assert(Near(AISpellcastingStrategist.SchoolTerm(0f), 0f), "AI-022: school priority 0 is worth 0");
        Assert(Near(AISpellcastingStrategist.SchoolTerm(10f), 12f), "AI-022: school priority 10 is worth 12, the bound");
        Assert(Near(AISpellcastingStrategist.SchoolTerm(1f), 1.2f), "AI-022: an unlisted school (priority 1) is worth 1.2");
        Assert(Near(AISpellcastingStrategist.SchoolTerm(25f), 12f) && Near(AISpellcastingStrategist.SchoolTerm(-3f), 0f),
            "AI-022: the term is clamped to 0-12");
        Assert(Near(AISpellcastingStrategist.SchoolTermMax, 12f), "AI-022: the bound is 12 expected hit points");

        EvokerAIProfile evoker = DND35.AI.AIProfile.CreateRuntime<EvokerAIProfile>();
        try
        {
            float evocation = AISpellcastingStrategist.SchoolTerm(evoker.GetSchoolPriority(SpellSchool.Evocation));
            float abjuration = AISpellcastingStrategist.SchoolTerm(evoker.GetSchoolPriority(SpellSchool.Abjuration));
            Assert(Near(evocation, 12f) && Near(abjuration, 3.6f),
                "AI-022: the Evoker's Evocation term is 12 and its Abjuration 3.6 (was +100 and +30)", $"({evocation}, {abjuration})");
        }
        finally
        {
            Tests.Utilities.TestHelpers.Cleanup(evoker);
        }
    }

    private static void TestNoCombatEffectSpells()
    {
        foreach (string id in new[] { SpellNames.LIGHT, SpellNames.DETECT_MAGIC, SpellNames.PRESTIDIGITATION, SpellNames.READ_MAGIC,
                     SpellNames.IDENTIFY, SpellNames.GHOST_SOUND, SpellNames.DISGUISE_SELF })
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Assert(spell != null && AISpellcastingStrategist.HasNoModelledCombatEffect(spell), "AI-069: the AI skips " + id);
        }
        // Batch 15 step 19 (SPL-135): Alter Self's form is modelled now, so the AI weighs it (SpellValue.AlterSelfValue).
        Assert(!AISpellcastingStrategist.HasNoModelledCombatEffect(SpellDatabase.GetSpell(SpellNames.ALTER_SELF)), "SPL-135: the AI weighs alter_self");

        SpellData placeholder = null;
        foreach (SpellData s in SpellDatabase.GetAllSpells())
            if (s != null && s.IsPlaceholder) { placeholder = s; break; }
        Assert(placeholder != null && AISpellcastingStrategist.HasNoModelledCombatEffect(placeholder)
                && !DND35.AI.AIProfile.IsCastFirstCandidate(placeholder),
            "AI-069: a placeholder spell is no AI candidate", placeholder != null ? placeholder.SpellId : "no placeholder in the database");

        foreach (string id in new[] { SpellNames.MAGIC_MISSILE, SpellNames.BLESS, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.SEE_INVISIBILITY })
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Assert(spell != null && !AISpellcastingStrategist.HasNoModelledCombatEffect(spell), "AI-069: the AI may cast " + id);
        }
    }

    private static void TestDamageEffectIsExpectedHitPoints()
    {
        CharacterController sorc = null, foe = null;
        try
        {
            sorc = CreateCaster("Sorcerer", 3, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.BURNING_HANDS });
            foe = CreateFoe("Target", 30, new Vector2Int(12, 10));
            var all = new List<CharacterController> { sorc, foe };

            SpellData mm = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
            float mmEffect = SpellValue.Effect(mm, sorc, foe, all, null, out string mmWhy);
            Assert(mmEffect > 0f && Near(mmEffect, SpellValue.AverageDamage(mm, sorc)),
                "Magic Missile (no save, force) is worth its average damage, AttackValue's unit", $"effect {mmEffect}, average {SpellValue.AverageDamage(mm, sorc)} [{mmWhy}]");

            SpellData hands = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS);
            float average = SpellValue.AverageDamage(hands, sorc);
            float handsEffect = SpellValue.Effect(hands, sorc, foe, all, null, out string handsWhy);
            Assert(handsEffect < average && handsEffect >= average * 0.5f - 0.01f,
                "Burning Hands (Reflex half) is worth between half and all of its average", $"effect {handsEffect}, average {average} [{handsWhy}]");

            float three = SpellValue.Effect(hands, sorc, foe, all, new AreaPlacement { EnemiesHit = 3 }, out _);
            Assert(Near(three, handsEffect * 3f), "An aimed area counts each foe it reaches", $"{three} vs 3 x {handsEffect}");

            foe.Stats.DamageImmunities.Add(DamageType.Fire);
            float immune = SpellValue.Effect(hands, sorc, foe, all, null, out string immuneWhy);
            Assert(Near(immune, 0f), "A foe immune to fire makes Burning Hands worth 0", $"{immune} [{immuneWhy}]");
            float immuneScore = AISpellcastingStrategist.ScoreSpellComprehensive(hands, sorc, foe, all, null);
            Assert(immuneScore <= AISpellcastingStrategist.DoingNothingScore,
                "and its score is not above doing nothing", $"score {immuneScore}");
        }
        finally
        {
            Cleanup(sorc, foe);
        }
    }

    private static void TestHealingAndBuffEffect()
    {
        CharacterController cleric = null, foe = null;
        try
        {
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            foe = CreateFoe("Brute", 30, new Vector2Int(11, 10));
            var all = new List<CharacterController> { cleric, foe };

            SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
            float unhurt = SpellValue.Effect(cure, cleric, cleric, all, null, out string unhurtWhy);
            Assert(Near(unhurt, 0f), "A cure is worth 0 when nobody it heals is hurt", $"{unhurt} [{unhurtWhy}]");

            cleric.Stats.CurrentHP = cleric.Stats.TotalMaxHP - 2;
            float lost2 = SpellValue.Effect(cure, cleric, cleric, all, null, out string lostWhy);
            Assert(Near(lost2, 2f), "A cure is worth no more than the 2 hit points lost", $"{lost2} [{lostWhy}]");

            cleric.Stats.CurrentHP = 1;
            float lostMany = SpellValue.Effect(cure, cleric, cleric, all, null, out _);
            float average = SpellDiceRules.Healing(cure, SpellDiceRules.CasterLevelFor(cleric.Stats, cure)).Average;
            Assert(Near(lostMany, average), "A cure on a badly hurt subject is worth its average healing", $"{lostMany} vs {average}");

            SpellData shield = SpellDatabase.GetSpell(SpellNames.SHIELD_OF_FAITH);
            if (shield != null)
            {
                float buff = SpellValue.Effect(shield, cleric, cleric, all, null, out string buffWhy);
                float ceiling = SpellValue.HorizonRounds * AttackValue.ExpectedRoundDamage(foe, cleric.Stats.ArmorClass, cleric);
                Assert(buff > 0f && buff <= ceiling + 0.01f,
                    "Shield of Faith is worth the brute's damage it prevents, at most its round damage over the horizon",
                    $"{buff} (ceiling {ceiling}) [{buffWhy}]");
            }
            else
            {
                Assert(false, "Shield of Faith is in the database");
            }
        }
        finally
        {
            Cleanup(cleric, foe);
        }
    }

    private static void TestResourceTwoCopies()
    {
        CharacterController wiz = null;
        try
        {
            // A wizard 3 with INT 14 has 1 + 1 bonus 2nd-level slots (PHB Table 3-18, Table 1-1).
            wiz = CreateCaster("Wizard", 3, 14, 10, 10, new List<string> { SpellNames.SCORCHING_RAY, SpellNames.MAGIC_MISSILE });
            SpellcastingComponent sc = wiz.Spellcasting;
            SpellData ray = SpellDatabase.GetSpell(SpellNames.SCORCHING_RAY);
            var level2 = new List<SpellSlot>();
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot != null && slot.Level == 2)
                {
                    slot.PreparedSpell = ray;
                    slot.IsUsed = false;
                    level2.Add(slot);
                }
            }
            Assert(level2.Count == 2, "AI-082 fixture: the wizard 3 (INT 14) has two 2nd-level slots", "found " + level2.Count);
            if (level2.Count != 2)
                return;

            AISpellcastingStrategist.SlotsLeft left = AISpellcastingStrategist.CountSlotsLeft(sc, ray);
            Assert(left.AtLevel == 2 && left.SpellLevel == 2,
                "AI-082: two copies of its only 2nd-level spell are two slots left at 2nd level, not one",
                $"atLevel {left.AtLevel}, level {left.SpellLevel}");
            Assert(left.CasterLevel == 3, "AI-082: the caster level is the wizard's", "cl " + left.CasterLevel);

            float first = AISpellcastingStrategist.GetResourceManagementScore(wiz, ray, sc, 10f, out string firstWhy);
            Assert(Near(first, 0f), "AI-082: the first of two copies takes no last-slot reserve", $"{first} [{firstWhy}]");

            level2[0].IsUsed = true;
            float second = AISpellcastingStrategist.GetResourceManagementScore(wiz, ray, sc, 10f, out string secondWhy);
            float share = AISpellcastingStrategist.LAST_SLOT_SHARE + 0.05f * 2;
            Assert(Near(second, -share * 10f), "AI-082: the last copy keeps 0.3 of a 10-point effect in reserve", $"{second} [{secondWhy}]");

            for (int level = 2; level <= 9; level++)
            {
                float s = AISpellcastingStrategist.LAST_SLOT_SHARE + 0.05f * level + (level >= 4 ? AISpellcastingStrategist.CRITICAL_SLOT_SHARE : 0f);
                if (Mathf.Min(s, AISpellcastingStrategist.MAX_RESERVE_SHARE) > 0.5f)
                {
                    Assert(false, "The reserve never takes more than half the effect", "level " + level);
                    return;
                }
            }
            Assert(true, "The reserve never takes more than half the effect (levels 2-9)");
        }
        finally
        {
            Cleanup(wiz);
        }
    }

    private static void TestResourceSpontaneousSlots()
    {
        CharacterController sorc = null;
        try
        {
            sorc = CreateCaster("Sorcerer", 4, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE });
            SpellcastingComponent sc = sorc.Spellcasting;
            SpellData mm = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
            AISpellcastingStrategist.SlotsLeft left = AISpellcastingStrategist.CountSlotsLeft(sc, mm);
            int perDay = sc.SpontaneousData != null ? sc.SpontaneousData.GetSlotsRemaining(1) : -1;
            Assert(perDay > 1 && left.AtLevel == perDay,
                "AI-082: a sorcerer's 1st-level slots left are its spells per day left, not its one known spell",
                $"atLevel {left.AtLevel}, per day {perDay}");
            Assert(left.Total >= left.AtLevel && left.CasterLevel == 4, "AI-082: the total counts every 1st-level and higher slot, at caster level 4",
                $"total {left.Total}, cl {left.CasterLevel}");
        }
        finally
        {
            Cleanup(sorc);
        }
    }

    private static void TestNoSetupBonus()
    {
        CharacterController wiz = null;
        try
        {
            wiz = CreateCaster("Sorcerer", 1, 10, 10, 16, new List<string> { SpellNames.MAGE_ARMOR });
            SpellData armor = SpellDatabase.GetSpell(SpellNames.MAGE_ARMOR);
            Assert(Near(AISpellcastingStrategist.GetMultiRoundPlanScore(wiz, armor, 1), 0f)
                    && Near(AISpellcastingStrategist.GetMultiRoundPlanScore(wiz, armor, 2), 0f),
                "AI-011/AI-022: a plain buff gets no flat setup bonus in rounds 1-2");
#pragma warning disable CS0618 // the strategist keys its plans by GetInstanceID
            AISpellcastingStrategist.RegisterPlan(wiz.GetInstanceID(), SpellNames.MAGE_ARMOR, 3);
#pragma warning restore CS0618
            Assert(AISpellcastingStrategist.GetMultiRoundPlanScore(wiz, armor, 3) > 0f, "A registered plan's follow-up still scores");
            Assert(Near(AISpellcastingStrategist.GetMultiRoundPlanScore(wiz, armor, 3), 0f), "and only once");
        }
        finally
        {
            AISpellcastingStrategist.ResetCombatState();
            Cleanup(wiz);
        }
    }

    private static void TestHealerPenaltyKeepsSpellWorthCasting()
    {
        // HealerAIProfile's turn-priority penalties order spells worth casting; on the hit-point scale a flat -18 took a
        // Sound Burst worth 18 to nothing, so a Healer holding only that spell did not cast it (rules/ai-area-aim).
        Assert(Near(HealerAIProfile.Penalize(18f, 18f), 4.5f), "A Healer penalty takes at most 3/4 of a spell's score",
            "got " + HealerAIProfile.Penalize(18f, 18f));
        Assert(Near(HealerAIProfile.Penalize(60f, 18f), 42f), "A small penalty on a large score is taken in full",
            "got " + HealerAIProfile.Penalize(60f, 18f));
        Assert(HealerAIProfile.Penalize(0.5f, 40f) > 0f, "A spell worth casting stays above doing nothing after the penalty");
    }

    private static void TestControlBonusIsShareOfEffect()
    {
        // The step's first caster soak: a flat +12 "outnumbered" area term lifted Daze (worth under 1) over Magic Missile (6).
        CharacterController sorc = null, foe1 = null, foe2 = null;
        try
        {
            sorc = CreateCaster("Sorcerer", 3, 10, 10, 16, new List<string> { SpellNames.DAZE });
            foe1 = CreateFoe("Foe One", 20, new Vector2Int(12, 10));
            foe2 = CreateFoe("Foe Two", 20, new Vector2Int(12, 11));
            var all = new List<CharacterController> { sorc, foe1, foe2 };
            SpellData daze = SpellDatabase.GetSpell(SpellNames.DAZE);
            Assert(daze != null && daze.EffectType == SpellEffectType.Control, "Daze is a Control spell", daze != null ? daze.EffectType.ToString() : "missing");
            Assert(Near(AISpellcastingStrategist.GetAreaDenialScore(sorc, daze, all, null, 0f), 0f),
                "A control spell worth nothing gains nothing for being outnumbered");
            Assert(Near(AISpellcastingStrategist.GetAreaDenialScore(sorc, daze, all, null, 4f), 4f * AISpellcastingStrategist.OUTNUMBERED_CONTROL_SHARE),
                "Outnumbered, a control spell gains a share of its own effect", "got " + AISpellcastingStrategist.GetAreaDenialScore(sorc, daze, all, null, 4f));
        }
        finally
        {
            Cleanup(sorc, foe1, foe2);
        }
    }

    private static void TestWorthlessSpellStaysAtNothing()
    {
        CharacterController cleric = null;
        EvokerAIProfile evoker = null;
        try
        {
            Assert(Near(AISpellcastingStrategist.DoingNothingScore, 0f), "AI-069: doing nothing is worth 0");
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            var all = new List<CharacterController> { cleric };
            SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
            float strategist = AISpellcastingStrategist.ScoreSpellComprehensive(cure, cleric, cleric, all, null);
            Assert(strategist <= AISpellcastingStrategist.DoingNothingScore,
                "AI-069: a cure with nobody hurt scores no more than doing nothing (its domain bonus does not lift it)", $"score {strategist}");

            evoker = DND35.AI.AIProfile.CreateRuntime<EvokerAIProfile>();
            float profiled = evoker.ScoreSpell(cure, cleric, cleric, all, null);
            Assert(profiled <= AISpellcastingStrategist.DoingNothingScore,
                "AI-069: a profile's school and single-target preferences do not lift it either", $"score {profiled}");
        }
        finally
        {
            if (evoker != null) Tests.Utilities.TestHelpers.Cleanup(evoker);
            Cleanup(cleric);
        }
    }

    private static void TestTermsSumToScore()
    {
        CharacterController sorc = null, foe = null;
        EvokerAIProfile evoker = null;
        try
        {
            sorc = CreateCaster("Sorcerer", 3, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE });
            foe = CreateFoe("Target", 30, new Vector2Int(13, 10));
            var all = new List<CharacterController> { sorc, foe };
            SpellData mm = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);

            Assert(SpellScoreTerms.Current == null, "No collector is open outside the cast walk");
            float silent = AISpellcastingStrategist.ScoreSpellComprehensive(mm, sorc, foe, all, null);

            SpellScoreTerms terms = SpellScoreTerms.Begin();
            float score;
            try { score = AISpellcastingStrategist.ScoreSpellComprehensive(mm, sorc, foe, all, null); }
            finally { SpellScoreTerms.End(); }
            Assert(Near(score, silent), "Collecting the terms does not change the score", $"{score} vs {silent}");
            Assert(Near(terms.Total, score), "The strategist's terms sum to its score", $"{terms.Total} vs {score}: {terms.Describe()}");
            Assert(terms.Has("effect") && Near(terms.ValueOf("effect"), SpellValue.AverageDamage(mm, sorc)),
                "The effect term is the expected damage", terms.Describe());
            bool reasons = true;
            foreach (SpellScoreTerms.Term t in terms.Terms)
                reasons &= !string.IsNullOrEmpty(t.Reason) && t.Value != 0f;
            Assert(reasons && terms.Describe().Contains("effect +"), "Every term carries a value and a reason", terms.Describe());

            evoker = DND35.AI.AIProfile.CreateRuntime<EvokerAIProfile>();
            SpellScoreTerms profileTerms = SpellScoreTerms.Begin();
            float profiled;
            try { profiled = evoker.ScoreSpell(mm, sorc, foe, all, null); }
            finally { SpellScoreTerms.End(); }
            Assert(Near(profileTerms.Total, profiled), "The profile's terms and the strategist's sum to the profile's score",
                $"{profileTerms.Total} vs {profiled}: {profileTerms.Describe()}");
            Assert(Near(profileTerms.ValueOf("school"), 12f), "The Evoker's Magic Missile carries the 12-point Evocation term", profileTerms.Describe());
            Assert(profiled < 40f, "Magic Missile at caster level 3 scores in tens of hit points, not hundreds (AI-022)", "score " + profiled);
        }
        finally
        {
            if (evoker != null) Tests.Utilities.TestHelpers.Cleanup(evoker);
            Cleanup(sorc, foe);
        }
    }

    // ========== BATCH 15 STEP 12 REVIEW ==========

    private static void TestAbilityBuffsByAbility()
    {
        // PHB p.8-9: only Strength adds to melee attack and damage; Wisdom gives Will saves, Constitution hit points.
        CharacterController cleric = null, fighter = null, foe = null;
        try
        {
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            fighter = CreateFoe("Ally Fighter", 30, new Vector2Int(11, 10));
            fighter.SetTeam(CharacterTeam.Enemy);
            foe = CreateFoe("Brute", 30, new Vector2Int(12, 10));
            var all = new List<CharacterController> { cleric, fighter, foe };

            float bull = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.BULLS_STRENGTH), cleric, fighter, all, null, out string bullWhy);
            float owl = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.OWLS_WISDOM), cleric, fighter, all, null, out string owlWhy);
            Assert(owl > 0f && owl < bull,
                "Owl's Wisdom on a fighter (+2 Will) is worth less than Bull's Strength (+2 melee attack and damage)",
                $"owl {owl} [{owlWhy}], bull {bull} [{bullWhy}]");
            Assert(owl < 2f, "Owl's Wisdom is worth a Will save bonus, not attack and damage", $"owl {owl}");

            float bear = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.BEARS_ENDURANCE), cleric, fighter, all, null, out string bearWhy);
            Assert(bear >= 2f * fighter.Stats.GetHitDice(), "Bear's Endurance is worth +1 hit point per hit die per 2 points (PHB p.8)",
                $"bear {bear} [{bearWhy}], HD {fighter.Stats.GetHitDice()}");

            float cat = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.CATS_GRACE), cleric, fighter, all, null, out string catWhy);
            Assert(cat > 0f && cat < bull + bear, "Cat's Grace is worth the foe damage +2 AC prevents and a Reflex bonus", $"cat {cat} [{catWhy}]");

            // PHB p.226, p.269: Enlarge Person is +2 Str, -2 Dex, -1 attack and AC for size and a larger weapon die;
            // Reduce Person the reverse, so on a melee fighter Enlarge is worth more.
            Assert(SpellValue.SizeChangeShift(SpellDatabase.GetSpell(SpellNames.ENLARGE_PERSON)) == 1
                    && SpellValue.SizeChangeShift(SpellDatabase.GetSpell(SpellNames.REDUCE_PERSON)) == -1,
                "Enlarge Person grows its subject one size, Reduce Person shrinks it");
            Assert(Near(DND35.AI.Valuation.TargetNumbers.SizeStepHitChange(null, fighter, 1), 0f)
                    || DND35.AI.Valuation.TargetNumbers.SizeStepHitChange(null, fighter, 1) > 0f,
                "A size step up never lowers a hit's dice", "got " + DND35.AI.Valuation.TargetNumbers.SizeStepHitChange(null, fighter, 1));
            SpellScoreTerms.Begin();
            float enlarge, reduce;
            string enlargeWhy, reduceWhy;
            try
            {
                enlarge = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.ENLARGE_PERSON), cleric, fighter, all, null, out enlargeWhy);
                reduce = SpellValue.Effect(SpellDatabase.GetSpell(SpellNames.REDUCE_PERSON), cleric, fighter, all, null, out reduceWhy);
            }
            finally { SpellScoreTerms.End(); }
            Assert(enlarge > reduce && enlargeWhy != null && enlargeWhy.Contains("-2 AC"),
                "On a melee fighter Enlarge Person (larger weapon, -2 AC) is worth more than Reduce Person (+2 AC, smaller weapon)",
                $"enlarge {enlarge} [{enlargeWhy}], reduce {reduce} [{reduceWhy}]");
        }
        finally
        {
            Cleanup(cleric, fighter, foe);
        }
    }

    private static void TestImmunityFlagMakesEnergyWorthNothing()
    {
        // Many MM creatures declare energy immunity in CreatureImmunities, not DamageImmunities (NPCDatabase).
        CharacterController sorc = null, foe = null;
        try
        {
            sorc = CreateCaster("Sorcerer", 3, 10, 10, 16, new List<string> { SpellNames.BURNING_HANDS });
            foe = CreateFoe("Fire Beetle", 30, new Vector2Int(12, 10));
            foe.Stats.Immunities.immuneToFire = true;
            var all = new List<CharacterController> { sorc, foe };
            SpellData hands = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS);
            float effect = SpellValue.Effect(hands, sorc, foe, all, null, out string why);
            Assert(Near(effect, 0f), "A foe with the fire immunity flag makes Burning Hands worth 0", $"{effect} [{why}]");
            Assert(AISpellcastingStrategist.ScoreSpellComprehensive(hands, sorc, foe, all, null) <= AISpellcastingStrategist.DoingNothingScore,
                "and its score is not above doing nothing");
            foe.Stats.Immunities.immuneToFire = false;
            Assert(DND35.AI.Valuation.TargetNumbers.EnergyResistance(null, foe, DamageType.Fire) == 0, "Without it the foe resists nothing");
        }
        finally
        {
            Cleanup(sorc, foe);
        }
    }

    private static void TestArmorClassBonusStacking()
    {
        // PHB p.171: two deflection bonuses do not stack; Mage Armor's armor bonus does not stack with worn armor.
        CharacterController cleric = null, foe = null;
        try
        {
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            foe = CreateFoe("Brute", 30, new Vector2Int(11, 10));
            var all = new List<CharacterController> { cleric, foe };
            SpellData shield = SpellDatabase.GetSpell(SpellNames.SHIELD_OF_FAITH);
            float bare = SpellValue.Effect(shield, cleric, cleric, all, null, out _);
            cleric.Stats.DeflectionBonus = 2;
            float ringed = SpellValue.Effect(shield, cleric, cleric, all, null, out string why);
            Assert(bare > 0f && Near(ringed, 0f), "Shield of Faith +2 adds nothing to a subject that has a +2 deflection bonus",
                $"bare {bare}, with deflection {ringed} [{why}]");
            cleric.Stats.DeflectionBonus = 0;

            Assert(DND35.AI.Valuation.TargetNumbers.ArmorClassGain(null, cleric, 4, 0, 0, 0) == 4 - Mathf.Max(cleric.Stats.ArmorBonus, cleric.Stats.SpellACBonus),
                "Mage Armor adds the part of its armor bonus above the armor bonus the subject has");
            cleric.Stats.ArmorBonus = 5;
            Assert(DND35.AI.Valuation.TargetNumbers.ArmorClassGain(null, cleric, 4, 0, 0, 0) == 0, "Mage Armor adds nothing over +5 armor");
        }
        finally
        {
            Cleanup(cleric, foe);
        }
    }

    private static void TestMissileCountFollowsCasterLevel()
    {
        // PHB p.251: one missile, one more per two caster levels above 1st, at most five; each 1d4+1 (3.5).
        CharacterController sorc1 = null, sorc9 = null;
        try
        {
            sorc1 = CreateCaster("Sorcerer", 1, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE });
            sorc9 = CreateCaster("Sorcerer", 9, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE });
            SpellData mm = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
            float one = SpellValue.AverageDamage(mm, sorc1);
            float nine = SpellValue.AverageDamage(mm, sorc9);
            Assert(Near(one, 3.5f), "Magic Missile at caster level 1 is one missile, 3.5", "got " + one);
            Assert(Near(nine, 17.5f), "Magic Missile at caster level 9 is five missiles, 17.5", "got " + nine);
        }
        finally
        {
            Cleanup(sorc1, sorc9);
        }
    }

    private static void TestResourcePartialCaster()
    {
        CharacterController paladin = null;
        try
        {
            // A paladin 8 with WIS 14: 1st- and 2nd-level slots (PHB Table 3-12, Table 1-1), kept in PartialCasterData.
            paladin = CreateCaster("Paladin", 8, 10, 14, 10, new List<string>());
            SpellcastingComponent sc = paladin.Spellcasting;
            Assert(sc != null && sc.IsPartialCaster, "AI-082 fixture: the paladin 8 is a partial caster");
            if (sc == null || !sc.IsPartialCaster)
                return;
            SpellData spell = SpellDatabase.GetSpell(SpellNames.BULLS_STRENGTH);
            int level = spell != null ? spell.GetSpellLevelFor("Paladin") : -1;
            Assert(level == 2, "AI-082 fixture: Bull's Strength is a 2nd-level paladin spell", "level " + level);
            if (level != 2)
                return;
            int[] left = sc.PartialData.SlotsRemaining;
            int total = 0;
            for (int i = 1; i < left.Length; i++)
                total += left[i];
            AISpellcastingStrategist.SlotsLeft slots = AISpellcastingStrategist.CountSlotsLeft(sc, spell);
            Assert(total > 0 && slots.AtLevel == left[2] && slots.Total == total && slots.SpellLevel == 2,
                "AI-082: a paladin's slots left are its partial-caster slots", $"atLevel {slots.AtLevel} (has {left[2]}), total {slots.Total} (has {total}), level {slots.SpellLevel}");
            Assert(slots.CasterLevel == paladin.Stats.GetCasterLevel("Paladin"), "AI-082: at the paladin's caster level", "cl " + slots.CasterLevel);
        }
        finally
        {
            Cleanup(paladin);
        }
    }

    private static void TestResourceMetamagicSlotLevel()
    {
        CharacterController sorc = null;
        try
        {
            // An Empowered Magic Missile spends a 3rd-level spell per day (PHB p.88, p.94).
            sorc = CreateCaster("Sorcerer", 6, 10, 10, 16, new List<string> { SpellNames.MAGIC_MISSILE });
            SpellcastingComponent sc = sorc.Spellcasting;
            SpellData empowered = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE).Clone();
            empowered.AiChosenMetamagic = new MetamagicData();
            empowered.AiChosenMetamagic.AppliedMetamagic.Add(MetamagicFeatId.EmpowerSpell);
            AISpellcastingStrategist.SlotsLeft slots = AISpellcastingStrategist.CountSlotsLeft(sc, empowered);
            int third = sc.SpontaneousData != null ? sc.SpontaneousData.GetSlotsRemaining(3) : -1;
            Assert(slots.SpellLevel == 3 && slots.AtLevel == third && third > 0,
                "AI-082: an Empowered Magic Missile counts the 3rd-level slots it spends", $"level {slots.SpellLevel}, atLevel {slots.AtLevel}, 3rd left {third}");
        }
        finally
        {
            Cleanup(sorc);
        }
    }

    private static void TestCuresLeftCountsCureSlots()
    {
        CharacterController cleric = null;
        try
        {
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            SpellcastingComponent sc = cleric.Spellcasting;
            SpellData bless = SpellDatabase.GetSpell(SpellNames.BLESS);
            SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
            bool placed = false;
            int nonDomain = 0;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot == null)
                    continue;
                slot.IsUsed = false;
                slot.PreparedSpell = bless;
                if (!slot.IsDomainSlot)
                    nonDomain++;
                if (!placed && !slot.IsDomainSlot && slot.Level == 1)
                {
                    slot.PreparedSpell = cure;
                    placed = true;
                }
            }
            cleric.Stats.SpontaneousCasting = SpontaneousCastingType.None;
            Assert(placed && AISpellcastingStrategist.CountCuresLeft(sc) == 1,
                "The last-cure reserve counts one Cure Light Wounds among three other 1st-level slots as one cure",
                "cures " + AISpellcastingStrategist.CountCuresLeft(sc));
            cleric.Stats.SpontaneousCasting = SpontaneousCastingType.Cure;
            Assert(AISpellcastingStrategist.CountCuresLeft(sc) == nonDomain,
                "A cleric who converts to cures counts each non-domain slot (PHB p.32)", $"cures {AISpellcastingStrategist.CountCuresLeft(sc)}, non-domain {nonDomain}");
        }
        finally
        {
            Cleanup(cleric);
        }
    }

    private static void TestHealerRoleIsNoted()
    {
        CharacterController cleric = null, foe = null;
        HealerAIProfile healer = null;
        try
        {
            cleric = CreateCaster("Cleric", 3, 10, 16, 10, new List<string>());
            foe = CreateFoe("Brute", 30, new Vector2Int(11, 10));
            var all = new List<CharacterController> { cleric, foe };
            healer = DND35.AI.AIProfile.CreateRuntime<HealerAIProfile>();
            SpellData shield = SpellDatabase.GetSpell(SpellNames.SHIELD_OF_FAITH);
            SpellScoreTerms terms = SpellScoreTerms.Begin();
            float score;
            try { score = healer.ScoreSpell(shield, cleric, cleric, all, null); }
            finally { SpellScoreTerms.End(); }
            Assert(score > 0f && Near(terms.Total, score) && terms.Has("role"),
                "The Healer's role adjustment is a noted term, so its terms sum to its score (no untraced gap)",
                $"{terms.Total} vs {score}: {terms.Describe()}");
        }
        finally
        {
            if (healer != null) Tests.Utilities.TestHelpers.Cleanup(healer);
            Cleanup(cleric, foe);
        }
    }
}
}
