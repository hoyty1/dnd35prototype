using System;
using UnityEngine;
using DND35e.Identifiers;
using Object = UnityEngine.Object;

namespace Tests.Combat
{
/// <summary>
/// Faerie Fire (PHB p.229; batch 16 step 8b, docs/designs/mm_specials_batch16.md): the data, then one check per
/// concealment source against an outlined creature (CharacterController.GetMissChance and GetMissChanceIfOutlined), the
/// outline's other effects on invisibility (CharacterController.IsVisiblyOutlined: the attack bonus, the Dexterity denial,
/// the Hide bonus; delegated RAW readings of 2026-12-02), and the outline's end (expiry, a dispel, slot reuse). Every
/// invisibility effect, Blur, Displacement and a cloak of displacement lose their concealment; magical darkness (2nd level
/// or higher), fog, Blink and Entropic Shield keep theirs. Play only, like ConcealmentRulesTests.
/// </summary>
public static class FaerieFireRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== FAERIE FIRE RULES TESTS (batch 16 step 8b) ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestData();
        TestConcealmentSources();
        TestInvisibilityRiders();
        TestOutlineEnds();

        Debug.Log($"====== Faerie Fire Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController CreateController(string name, string cls, int level, Vector2Int at)
    {
        var stats = new CharacterStats(name: name, level: level, characterClass: cls, str: 14, dex: 14, con: 12, wis: 12,
            intelligence: 10, cha: 10, bab: level, armorBonus: 0, shieldBonus: 0, damageDice: 6, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 30, raceName: "Human");
        var go = new GameObject("FaerieFireTest_" + name);
        var controller = go.AddComponent<CharacterController>();
        controller.Stats = stats;
        go.AddComponent<SpellcastingComponent>().Init(stats);
        go.AddComponent<StatusEffectManager>().Init(stats);
        controller.GridPosition = at;
        return controller;
    }

    private static void Destroy(CharacterController c)
    {
        if (c != null)
            Object.DestroyImmediate(c.gameObject);
    }

    private static ActiveSpellEffect Add(CharacterController c, string spellId, int casterLevel = 5)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId);
        return spell != null ? c.StatusEffectManager.AddEffect(spell.Clone(), "Test", casterLevel) : null;
    }

    private static ActiveSpellEffect Outline(CharacterController c) => Add(c, SpellNames.FAERIE_FIRE);

    private static void TestData()
    {
        SpellData ff = SpellDatabase.GetSpell(SpellNames.FAERIE_FIRE);
        Assert(ff != null, "Faerie Fire is in SpellDatabase");
        if (ff == null)
            return;
        Assert(ff.GetSpellLevelFor("Druid") == 1 && ff.GetSpellLevelFor("Wizard") < 0, "Faerie Fire is Drd 1 only (PHB p.229)");
        Assert(ff.School != null && ff.School.StartsWith("Evocation") && (ff.Descriptors & SpellDescriptor.Light) != 0,
            "Faerie Fire is Evocation [Light] (PHB p.229)", ff.School + " " + ff.Descriptors);
        Assert(ff.TargetType == SpellTargetType.Area && ff.AoEShapeType == AoEShape.Burst && ff.AoESizeSquares == 1
               && ff.GetEffectiveRangeCategory() == SpellRangeCategory.Long,
            "Faerie Fire is a 5-ft.-radius burst at long range (PHB p.229)");
        Assert(ff.DurationType == DurationType.Minutes && ff.DurationValue == 1 && ff.DurationScalesWithLevel && ff.IsDismissible,
            "Faerie Fire lasts 1 min./level (D) (PHB p.229)");
        Assert(!ff.AllowsSavingThrow && ff.SpellResistanceApplies, "Faerie Fire has no save and spell resistance applies (PHB p.229)");
    }

    /// <summary>One concealment source on the defender at a time: its miss chance before and after the outline.</summary>
    private static void CheckSource(string label, Action<CharacterController> give, int before, int after, bool ranged = false)
    {
        CharacterController attacker = null;
        CharacterController defender = null;
        try
        {
            attacker = CreateController("Attacker", "Fighter", 5, new Vector2Int(0, 0));
            defender = CreateController("Defender", "Rogue", 5, new Vector2Int(1, 0));
            give(defender);
            int was = defender.GetMissChance(attacker, ranged);
            int predicted = defender.GetMissChanceIfOutlined(attacker, ranged);
            Outline(defender);
            int now = defender.GetMissChance(attacker, ranged);
            Assert(defender.IsOutlinedByFaerieFire && was == before && now == after && predicted == after,
                label, $"outlined={defender.IsOutlinedByFaerieFire} before={was} after={now} predicted={predicted}");
        }
        finally
        {
            Destroy(attacker);
            Destroy(defender);
        }
    }

    private static void TestConcealmentSources()
    {
        CheckSource("Invisibility loses its 50% miss chance to the outline (PHB p.229)", d => Add(d, SpellNames.INVISIBILITY), 50, 0);
        CheckSource("Greater Invisibility loses its 50% miss chance to the outline (PHB p.229)", d => Add(d, SpellNames.GREATER_INVISIBILITY), 50, 0);
        CheckSource("Invisibility Sphere's effect loses its 50% miss chance to the outline (it is an invisibility effect)",
            d => Add(d, SpellNames.INVISIBILITY_SPHERE), 50, 0);
        CheckSource("Blur loses its 20% miss chance to the outline (PHB p.229)", d => Add(d, SpellNames.BLUR), 20, 0);
        CheckSource("Displacement loses its 50% miss chance to the outline (PHB p.229)", d => Add(d, SpellNames.DISPLACEMENT), 50, 0);
        CheckSource("A cloak of displacement loses its miss chance to the outline (it works as the spell, DMG p.253)",
            d => d.Stats.DisplacementMissChance = 50, 50, 0);
        CheckSource("Blink keeps its miss chance (ethereal, not concealment; delegated RAW reading 2026-12-02)",
            d => Add(d, SpellNames.BLINK), 50, 50);
        CheckSource("Obscuring Mist's concealment stays (fog and mist block the glow; delegated RAW reading 2026-12-02)",
            d => Add(d, SpellNames.OBSCURING_MIST), 20, 20);
        CheckSource("Entropic Shield's ranged miss chance stays (not concealment)",
            d => d.Stats.EntropicShieldActive = true, 20, 20, ranged: true);

        // Magical darkness of 2nd level or higher still conceals (PHB p.229): Darkness (2nd) and Deeper Darkness (3rd).
        CheckDarkness<DarknessAreaEffect>("Darkness (2nd level) still conceals an outlined creature (PHB p.229)");
        CheckDarkness<DeeperDarknessAreaEffect>("Deeper Darkness (3rd level) still conceals an outlined creature (PHB p.229)");

        // Both: invisible in darkness keeps the darkness's 20% only.
        CheckSource("An outlined invisible creature in fog keeps the fog's 20% only",
            d => { Add(d, SpellNames.INVISIBILITY); Add(d, SpellNames.FOG_CLOUD); }, 50, 20);
        Assert(CharacterController.FaerieFireNegatesConcealment(new ActiveSpellEffect { Spell = SpellDatabase.GetSpell(SpellNames.INVISIBILITY_SPHERE) })
               && !CharacterController.FaerieFireNegatesConcealment(new ActiveSpellEffect { Spell = SpellDatabase.GetSpell(SpellNames.DARKNESS) }),
            "FaerieFireNegatesConcealment: Invisibility Sphere yes, Darkness no");
    }

    private static void CheckDarkness<T>(string label) where T : DarknessAreaEffect
    {
        CharacterController attacker = null;
        CharacterController defender = null;
        T zone = null;
        try
        {
            attacker = CreateController("Attacker", "Fighter", 5, new Vector2Int(0, 0));
            defender = CreateController("Defender", "Rogue", 5, new Vector2Int(1, 0));
            zone = new GameObject("FaerieFireTest_Darkness").AddComponent<T>();
            zone.AffectedCells.Add(defender.GridPosition);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            int was = defender.GetMissChance(attacker, false);
            Outline(defender);
            int now = defender.GetMissChance(attacker, false);
            Assert(was == 20 && now == 20, label, $"before={was} after={now}");
        }
        finally
        {
            if (zone != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
                DarknessAreaEffect.InvalidateVisionCache();
            }
            Destroy(attacker);
            Destroy(defender);
        }
    }

    private static void TestInvisibilityRiders()
    {
        CharacterController observer = null;
        CharacterController invisible = null;
        try
        {
            observer = CreateController("Observer", "Fighter", 5, new Vector2Int(0, 0));
            invisible = CreateController("Invisible", "Rogue", 5, new Vector2Int(1, 0));
            invisible.ApplyInvisibilityEffect(10, invisible);
            Assert(invisible.HasActiveInvisibilityEffect && !observer.CanVisuallyPerceive(invisible) && !invisible.IsVisiblyOutlined,
                "Control: an invisible creature is not seen and not outlined");
            Outline(invisible);
            Assert(invisible.IsOutlinedByFaerieFire && invisible.IsVisiblyOutlined, "The outline is the shared outline question (IsVisiblyOutlined)");
            Assert(observer.CanVisuallyPerceive(invisible), "An outlined invisible creature is seen (its outline shows where it is; PHB p.229)");
        }
        finally
        {
            Destroy(observer);
            Destroy(invisible);
        }
    }

    private static void TestOutlineEnds()
    {
        CharacterController c = null;
        try
        {
            c = CreateController("Outlined", "Rogue", 5, new Vector2Int(0, 0));
            ActiveSpellEffect effect = Outline(c);
            Assert(effect != null && c.IsOutlinedByFaerieFire, "Control: the outline is on");
            int rounds = c.StatusEffectManager.GetRemainingRounds(SpellNames.FAERIE_FIRE);
            Assert(rounds == 50, "The outline lasts 1 minute per level (caster level 5: 50 rounds)", "rounds " + rounds);

            for (int i = 0; i < rounds + 1 && c.IsOutlinedByFaerieFire; i++)
                c.StatusEffectManager.TickAllEffects();
            Assert(!c.IsOutlinedByFaerieFire, "The outline ends when its duration expires");

            Outline(c);
            c.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.FAERIE_FIRE);
            Assert(!c.IsOutlinedByFaerieFire, "A dispel (the effect removed) ends the outline");

            Outline(c);
            Assert(c.IsOutlinedByFaerieFire, "Control: outlined again before the slot reuse");
            try
            {
                c.ResetForNewCreature("FaerieFireRulesTests");
                Assert(!c.IsOutlinedByFaerieFire, "Slot reuse ends the outline (the spell-effect manager goes with the old creature, CRE-046)");
            }
            catch (Exception ex)
            {
                Assert(false, "Slot reuse ends the outline", "ResetForNewCreature threw " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        finally
        {
            Destroy(c);
        }
    }
}
}
