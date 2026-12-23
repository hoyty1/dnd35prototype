using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Regression checks for concealment and fog-area mechanics.
/// Run with ConcealmentRulesTests.RunAll().
/// </summary>
public static class ConcealmentRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== CONCEALMENT RULES TESTS ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestFogSpellsAreImplementedAsAoEConcealment();
        TestDarknessSpellDefinitionAndConcealment();
        TestDarknessDoesNotBlockVisionAndGrantsConcealmentThroughArea();
        TestAttackMissesWhenDefenderHasGuaranteedConcealment();
        TestTotalConcealmentPreventsAttackOfOpportunity();
        TestObscuringMistAppliesConcealmentToTargetsInsideWhenAttackerOutside();
        TestZoneConcealmentOfABigCreaturePartlyInside();
        TestDarknessOnABigCreaturePartlyLit();
        TestDeeperDarknessDefinitionAndZone();
        TestLightAgainstDarknessRule();
        TestDaylightMeetsDarknessBothOrders(typeof(DarknessAreaEffect), "Darkness");
        TestDaylightMeetsDarknessBothOrders(typeof(DeeperDarknessAreaEffect), "Deeper Darkness");
        TestHeightenedDarknessOutranksDaylight();

        Debug.Log($"====== Concealment Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterStats BuildStats(
        string name,
        string className,
        int level,
        Alignment alignment,
        int str,
        int dex,
        int con,
        int wis,
        int intelligence,
        int cha,
        int bab)
    {
        var stats = new CharacterStats(
            name: name,
            level: level,
            characterClass: className,
            str: str,
            dex: dex,
            con: con,
            wis: wis,
            intelligence: intelligence,
            cha: cha,
            bab: bab,
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 6,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 6,
            atkRange: 1,
            baseHitDieHP: 30,
            raceName: "Human");

        stats.CharacterAlignment = alignment;
        return stats;
    }

    private static CharacterController CreateController(CharacterStats stats)
    {
        var go = new GameObject($"ConcealmentTest_{stats.CharacterName}");
        var controller = go.AddComponent<CharacterController>();
        controller.Stats = stats;

        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.Init(stats);

        var statusMgr = go.AddComponent<StatusEffectManager>();
        statusMgr.Init(stats);

        return controller;
    }

    private static void DestroyController(CharacterController controller)
    {
        if (controller != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static void TestFogSpellsAreImplementedAsAoEConcealment()
    {
        SpellData obscuringMist = SpellDatabase.GetSpell(SpellNames.OBSCURING_MIST);
        SpellData fogCloud = SpellDatabase.GetSpell(SpellNames.FOG_CLOUD);

        Assert(obscuringMist != null, "Obscuring Mist definition exists");
        Assert(fogCloud != null, "Fog Cloud definition exists");

        if (obscuringMist != null)
        {
            Assert(!obscuringMist.IsPlaceholder, "Obscuring Mist is not placeholder");
            Assert(obscuringMist.TargetType == SpellTargetType.Area, "Obscuring Mist targets area");
            Assert(obscuringMist.AoEShapeType == AoEShape.Burst && obscuringMist.AoESizeSquares == 4,
                "Obscuring Mist uses 20-ft burst",
                $"shape={obscuringMist.AoEShapeType}, size={obscuringMist.AoESizeSquares}");
            Assert(obscuringMist.DurationType == DurationType.Minutes && obscuringMist.DurationValue == 1 && obscuringMist.DurationScalesWithLevel,
                "Obscuring Mist duration is 1 min/level");
        }

        if (fogCloud != null)
        {
            Assert(!fogCloud.IsPlaceholder, "Fog Cloud is not placeholder");
            Assert(fogCloud.TargetType == SpellTargetType.Area, "Fog Cloud targets area");
            Assert(fogCloud.AoEShapeType == AoEShape.Burst && fogCloud.AoESizeSquares == 4,
                "Fog Cloud uses 20-ft burst",
                $"shape={fogCloud.AoEShapeType}, size={fogCloud.AoESizeSquares}");
            Assert(fogCloud.DurationType == DurationType.Minutes && fogCloud.DurationValue == 10 && fogCloud.DurationScalesWithLevel,
                "Fog Cloud duration is 10 min/level");
        }
    }

    private static void TestDarknessSpellDefinitionAndConcealment()
    {
        SpellData darkness = SpellDatabase.GetSpell(SpellNames.DARKNESS);
        Assert(darkness != null, "Darkness definition exists");

        if (darkness != null)
        {
            Assert(!darkness.IsPlaceholder, "Darkness is not placeholder");
            Assert(darkness.TargetType == SpellTargetType.Area, "Darkness targets area");
            Assert(darkness.RangeCategory == SpellRangeCategory.Touch, "Darkness uses touch range");
            Assert(darkness.AoEShapeType == AoEShape.Burst && darkness.AoESizeSquares == 4,
                "Darkness uses 20-ft radius burst",
                $"shape={darkness.AoEShapeType}, size={darkness.AoESizeSquares}");
            Assert(darkness.DurationType == DurationType.Minutes && darkness.DurationValue == 10 && darkness.DurationScalesWithLevel,
                "Darkness duration is 10 min/level");
            Assert(darkness.IsDismissible, "Darkness is dismissible");
        }

        CharacterController attacker = null;
        CharacterController target = null;
        DarknessAreaEffect darknessArea = null;

        try
        {
            attacker = CreateController(BuildStats("DarknessAttacker", "Fighter", 6, Alignment.TrueNeutral, 16, 14, 14, 10, 10, 10, 6));
            target = CreateController(BuildStats("DarknessTarget", "Wizard", 6, Alignment.TrueNeutral, 10, 12, 10, 10, 16, 10, 3));

            attacker.GridPosition = new Vector2Int(0, 0);
            target.GridPosition = new Vector2Int(2, 0);

            GameObject darknessObject = new GameObject("ConcealmentTest_Darkness");
            darknessArea = darknessObject.AddComponent<DarknessAreaEffect>();
            darknessArea.AffectedCells.Add(target.GridPosition);

            int missChance = darknessArea.GetConcealmentMissChance(attacker, target);
            Assert(missChance == 20,
                "Darkness grants 20% miss chance to targets inside area",
                $"missChance={missChance}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(target);

            if (darknessArea != null)
                Object.DestroyImmediate(darknessArea.gameObject);
        }
    }

    private static void TestDarknessDoesNotBlockVisionAndGrantsConcealmentThroughArea()
    {
        CharacterController observer = null;
        CharacterController target = null;
        DarknessAreaEffect darknessArea = null;

        try
        {
            observer = CreateController(BuildStats("VisionObserver", "Fighter", 5, Alignment.TrueNeutral, 16, 12, 14, 10, 10, 10, 5));
            target = CreateController(BuildStats("VisionTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));

            observer.GridPosition = new Vector2Int(0, 0);
            target.GridPosition = new Vector2Int(6, 0);

            GameObject darknessObject = new GameObject("ConcealmentTest_DarknessVision");
            darknessArea = darknessObject.AddComponent<DarknessAreaEffect>();

            // Create a darkness strip between observer and target to verify "through" concealment.
            darknessArea.AffectedCells.Add(new Vector2Int(3, 0));
            darknessArea.AffectedCells.Add(new Vector2Int(4, 0));
            AreaEffectManager.Instance.RegisterAreaEffect(darknessArea);

            Assert(!DarknessAreaEffect.BlocksVision(observer, target),
                "Darkness does not block vision through an intervening dark area");
            Assert(observer.CanSee(target),
                "CharacterController.CanSee is not blocked by darkness");

            int throughMissChance = DarknessAreaEffect.GetAttackConcealmentMissChance(observer, target);
            Assert(throughMissChance == 20,
                "Attacks through darkness get 20% miss chance",
                $"missChance={throughMissChance}");

            // Move target into darkness to verify target-in-darkness concealment.
            target.GridPosition = new Vector2Int(3, 0);
            int targetInDarknessMissChance = DarknessAreaEffect.GetAttackConcealmentMissChance(observer, target);
            Assert(targetInDarknessMissChance == 20,
                "Targets in darkness get 20% miss chance",
                $"missChance={targetInDarknessMissChance}");

            // Move observer into darkness and target outside to verify attacker-in-darkness concealment.
            observer.GridPosition = new Vector2Int(4, 0);
            target.GridPosition = new Vector2Int(7, 0);
            int attackerInDarknessMissChance = DarknessAreaEffect.GetAttackConcealmentMissChance(observer, target);
            Assert(attackerInDarknessMissChance == 20,
                "Attackers in darkness get 20% miss chance",
                $"missChance={attackerInDarknessMissChance}");
        }
        finally
        {
            DestroyController(observer);
            DestroyController(target);

            if (darknessArea != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(darknessArea);
                Object.DestroyImmediate(darknessArea.gameObject);
            }
        }
    }

    // -- Deeper Darkness and light against darkness (batch 16 step 8b) --

    private static void TestDeeperDarknessDefinitionAndZone()
    {
        SpellData deeper = SpellDatabase.GetSpell(SpellNames.DEEPER_DARKNESS);
        Assert(deeper != null, "Deeper Darkness definition exists (batch 16 step 8b)");
        if (deeper == null)
            return;
        Assert(deeper.GetSpellLevelFor("Cleric") == 3 && deeper.GetSpellLevelFor("Adept") == 3, "Deeper Darkness is Clr 3 and Adept 3 (PHB p.217, DMG p.108)");
        Assert((deeper.Descriptors & SpellDescriptor.Darkness) != 0 && deeper.School != null && deeper.School.StartsWith("Evocation"),
            "Deeper Darkness is Evocation [Darkness] (PHB p.217)");
        Assert(deeper.TargetType == SpellTargetType.Area && deeper.RangeCategory == SpellRangeCategory.Touch
               && deeper.AoEShapeType == AoEShape.Burst && deeper.AoESizeSquares == 12,
            "Deeper Darkness is a 60-ft. radius from an object touched (PHB p.217)", $"size={deeper.AoESizeSquares}");
        Assert(deeper.DurationType == DurationType.Days && deeper.DurationValue == 1 && deeper.DurationScalesWithLevel && deeper.IsDismissible,
            "Deeper Darkness lasts one day per level (D) (PHB p.217)");
        Assert(SpellDurationRules.Rounds(deeper, 5) == 5 * 14400, "Deeper Darkness at caster level 5 lasts 5 days (72,000 rounds)",
            "rounds " + SpellDurationRules.Rounds(deeper, 5));
        Assert(!deeper.AllowsSavingThrow && !deeper.SpellResistanceApplies, "Deeper Darkness has no save and no spell resistance (PHB p.217)");
        SpellData daylight = SpellDatabase.GetSpell(SpellNames.DAYLIGHT);
        Assert(daylight != null && (daylight.Descriptors & SpellDescriptor.Light) != 0, "Daylight has its Light descriptor (PHB p.216; SPL-213)");

        DeeperDarknessAreaEffect zone = null;
        CharacterController attacker = null;
        CharacterController target = null;
        try
        {
            zone = new GameObject("ConcealmentTest_DeeperDarkness").AddComponent<DeeperDarknessAreaEffect>();
            Assert(zone.SpellId == SpellNames.DEEPER_DARKNESS && Mathf.Approximately(zone.Radius, 12f) && zone.EffectName == "Deeper Darkness",
                "The Deeper Darkness zone is a 12-square (60-ft.) radius darkness zone of its own name and id");
            Assert(zone is DarknessAreaEffect, "The Deeper Darkness zone is a Darkness zone, read wherever Darkness is");
            attacker = CreateController(BuildStats("DeeperAttacker", "Fighter", 5, Alignment.TrueNeutral, 16, 12, 14, 10, 10, 10, 5));
            target = CreateController(BuildStats("DeeperTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));
            attacker.GridPosition = new Vector2Int(0, 0);
            target.GridPosition = new Vector2Int(10, 0);
            zone.AffectedCells.Add(target.GridPosition);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            Assert(DarknessAreaEffect.GetAttackConcealmentMissChance(attacker, target) == 20 && zone.GetConcealmentMissChance(attacker, target) == 20,
                "A target in Deeper Darkness has the 20% concealment of Darkness (PHB p.217)");
        }
        finally
        {
            if (zone != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
            DestroyController(attacker);
            DestroyController(target);
        }
    }

    private static void TestLightAgainstDarknessRule()
    {
        Assert(LightAgainstDarkness.LevelOf(SpellNames.DARKNESS) == 2 && LightAgainstDarkness.LevelOf(SpellNames.DEEPER_DARKNESS) == 3
               && LightAgainstDarkness.LevelOf(SpellNames.DAYLIGHT) == 3,
            "Light against darkness: Darkness 2nd, Deeper Darkness and Daylight 3rd");
        Assert(LightAgainstDarkness.LightSuppresses(3, 2) && LightAgainstDarkness.LightSuppresses(3, 3) && !LightAgainstDarkness.LightSuppresses(2, 3),
            "A light of an equal or higher level suppresses a darkness where they overlap; a lower one does not (delegated RAW reading 2026-12-02)");
        var dark = new System.Collections.Generic.HashSet<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) };
        var lit = new System.Collections.Generic.HashSet<Vector2Int> { new Vector2Int(2, 0), new Vector2Int(3, 0) };
        var darkness = new System.Collections.Generic.List<LightAgainstDarkness.Zone> { new LightAgainstDarkness.Zone(dark, 2) };
        var light = new System.Collections.Generic.List<LightAgainstDarkness.Zone> { new LightAgainstDarkness.Zone(lit, 3) };
        var cells = LightAgainstDarkness.DarkCells(darkness, light);
        Assert(cells.Count == 2 && cells.Contains(new Vector2Int(0, 0)) && !cells.Contains(new Vector2Int(2, 0)) && !cells.Contains(new Vector2Int(3, 0)),
            "DarkCells: the shared square is not dark, the rest of the darkness is, the light's own squares are not");
        Assert(LightAgainstDarkness.AttackInvolvesDarkness(new Vector2Int(-3, 0), new Vector2Int(5, 0), cells)
               && !LightAgainstDarkness.AttackInvolvesDarkness(new Vector2Int(2, 0), new Vector2Int(3, 0), cells),
            "AttackInvolvesDarkness: a line through a dark square is concealed; one in the lit overlap is not");
    }

    /// <summary>
    /// A zone's level is its cast's (batch 16 step 8b review; PHB p.95: a heightened spell is a higher-level spell): a
    /// Darkness heightened to 4th outranks a 3rd-level Daylight, so its shared square stays dark (PHB p.216: lower-level
    /// light spells cannot brighten magical darkness); a plain cast's zone reads its listed level.
    /// </summary>
    private static void TestHeightenedDarknessOutranksDaylight()
    {
        SpellData darknessSpell = SpellDatabase.GetSpell(SpellNames.DARKNESS);
        SpellData heightened = darknessSpell != null ? darknessSpell.Clone() : null;
        if (heightened != null)
        {
            var heighten = new MetamagicData();
            heighten.AppliedMetamagic.Add(MetamagicFeatId.HeightenSpell);
            heighten.HeightenToLevel = 4;
            heightened.MetamagicDataRef = heighten;
        }
        Assert(heightened != null && LightAgainstDarkness.CastLevelOf(heightened) == 4 && LightAgainstDarkness.CastLevelOf(darknessSpell) == 2,
            "A cast's zone level: Darkness heightened to 4th is 4th, a plain Darkness 2nd (PHB p.95)");

        DarknessAreaEffect darkness = null;
        DaylightAreaEffect daylight = null;
        CharacterController attacker = null;
        CharacterController inOverlap = null;
        try
        {
            attacker = CreateController(BuildStats("HeightenAttacker", "Fighter", 5, Alignment.TrueNeutral, 16, 12, 14, 10, 10, 10, 5));
            inOverlap = CreateController(BuildStats("HeightenTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));
            attacker.GridPosition = new Vector2Int(3, 5);
            inOverlap.GridPosition = new Vector2Int(3, 0);
            darkness = new GameObject("ConcealmentTest_HeightenedDarkness").AddComponent<DarknessAreaEffect>();
            for (int x = 0; x <= 3; x++)
                darkness.AffectedCells.Add(new Vector2Int(x, 0));
            darkness.CastSpellLevel = 4;
            AreaEffectManager.Instance.RegisterAreaEffect(darkness);
            daylight = new GameObject("ConcealmentTest_HeightenedDaylight").AddComponent<DaylightAreaEffect>();
            for (int x = 3; x <= 6; x++)
                daylight.AffectedCells.Add(new Vector2Int(x, 0));
            AreaEffectManager.Instance.RegisterAreaEffect(daylight);
            Assert(LightAgainstDarkness.LevelOf(darkness) == 4 && LightAgainstDarkness.LevelOf(daylight) == 3,
                "LevelOf reads the zone's cast level (4) and falls back to the listed level (Daylight 3)");
            int miss = DarknessAreaEffect.GetAttackConcealmentMissChance(attacker, inOverlap);
            Assert(miss == 20 && darkness.GetConcealmentMissChance(attacker, inOverlap) == 20,
                "A Darkness heightened to 4th is not suppressed by a 3rd-level Daylight where they overlap", "miss " + miss);
        }
        finally
        {
            if (darkness != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(darkness);
                Object.DestroyImmediate(darkness.gameObject);
            }
            if (daylight != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(daylight);
                Object.DestroyImmediate(daylight.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
            DestroyController(attacker);
            DestroyController(inOverlap);
        }
    }

    /// <summary>
    /// Daylight meets a darkness zone in both orders (darkness first, then daylight; daylight first, then darkness): the
    /// shared squares give no darkness concealment, the darkness's other squares still do, and both zones stay
    /// (LightAgainstDarkness; until batch 16 step 8b Daylight ended the whole Darkness zone).
    /// </summary>
    private static void TestDaylightMeetsDarknessBothOrders(System.Type darknessType, string label)
    {
        for (int order = 0; order < 2; order++)
        {
            string orderText = order == 0 ? label + " first, then Daylight" : "Daylight first, then " + label;
            DarknessAreaEffect darkness = null;
            DaylightAreaEffect daylight = null;
            CharacterController attacker = null;
            CharacterController inOverlap = null;
            CharacterController inDarkOnly = null;
            try
            {
                attacker = CreateController(BuildStats("OverlapAttacker", "Fighter", 5, Alignment.TrueNeutral, 16, 12, 14, 10, 10, 10, 5));
                inOverlap = CreateController(BuildStats("OverlapTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));
                inDarkOnly = CreateController(BuildStats("DarkTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));
                attacker.GridPosition = new Vector2Int(3, 5);
                inOverlap.GridPosition = new Vector2Int(3, 0);
                inDarkOnly.GridPosition = new Vector2Int(0, 0);

                System.Action addDarkness = () =>
                {
                    darkness = (DarknessAreaEffect)new GameObject("ConcealmentTest_OverlapDarkness").AddComponent(darknessType);
                    for (int x = 0; x <= 3; x++)
                        darkness.AffectedCells.Add(new Vector2Int(x, 0));
                    AreaEffectManager.Instance.RegisterAreaEffect(darkness);
                    DarknessAreaEffect.InvalidateVisionCache();
                };
                System.Action addDaylight = () =>
                {
                    daylight = new GameObject("ConcealmentTest_OverlapDaylight").AddComponent<DaylightAreaEffect>();
                    for (int x = 3; x <= 6; x++)
                        daylight.AffectedCells.Add(new Vector2Int(x, 0));
                    AreaEffectManager.Instance.RegisterAreaEffect(daylight);
                    DarknessAreaEffect.InvalidateVisionCache();
                };
                if (order == 0) { addDarkness(); addDaylight(); }
                else { addDaylight(); addDarkness(); }

                int overlapMiss = DarknessAreaEffect.GetAttackConcealmentMissChance(attacker, inOverlap);
                int overlapInstance = darkness.GetConcealmentMissChance(attacker, inOverlap);
                int darkMiss = DarknessAreaEffect.GetAttackConcealmentMissChance(attacker, inDarkOnly);
                Assert(overlapMiss == 0 && overlapInstance == 0, orderText + ": no darkness concealment in the shared square",
                    $"static={overlapMiss} instance={overlapInstance}");
                Assert(darkMiss == 20, orderText + ": the darkness's own squares still conceal", "miss " + darkMiss);
                var zones = AreaEffectManager.Instance.GetEffectsOfType<DarknessAreaEffect>();
                Assert(zones != null && zones.Contains(darkness), orderText + ": both zones stay (the Daylight does not end the darkness)");
            }
            finally
            {
                if (darkness != null)
                {
                    AreaEffectManager.Instance.UnregisterAreaEffect(darkness);
                    Object.DestroyImmediate(darkness.gameObject);
                }
                if (daylight != null)
                {
                    AreaEffectManager.Instance.UnregisterAreaEffect(daylight);
                    Object.DestroyImmediate(daylight.gameObject);
                }
                DarknessAreaEffect.InvalidateVisionCache();
                DestroyController(attacker);
                DestroyController(inOverlap);
                DestroyController(inDarkOnly);
            }
        }
    }

    private static void TestAttackMissesWhenDefenderHasGuaranteedConcealment()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController(BuildStats("Attacker", "Fighter", 6, Alignment.TrueNeutral, 20, 14, 14, 10, 10, 10, 6));
            defender = CreateController(BuildStats("Defender", "Wizard", 6, Alignment.TrueNeutral, 10, 10, 10, 10, 16, 10, 3));

            StatusEffectManager statusMgr = defender.GetComponent<StatusEffectManager>();
            var concealmentEffect = new ActiveSpellEffect
            {
                Spell = new SpellData { SpellId = "test_total_concealment", Name = "Test Total Concealment" },
                CasterName = "UnitTest",
                CasterLevel = 1,
                RemainingRounds = 5,
                DurationType = DurationType.Rounds,
                AffectedCharacterName = defender.Stats.CharacterName,
                BonusTypeLegacy = "Concealment",
                BonusTypeEnum = BonusType.Concealment,
                IsApplied = true,
                MissChance = 100,
                IsTotalConcealment = true,
                ConcealmentSource = "Unit Test"
            };
            statusMgr.ActiveEffects.Add(concealmentEffect);

            Random.InitState(123456);
            CombatResult result = attacker.Attack(defender, false, 0, null, null, null, null);

            Assert(result != null, "Attack result returned for concealment test");
            if (result != null)
            {
                Assert(result.MissedDueToConcealment, "Attack misses due to concealment");
                Assert(!result.Hit, "Hit flag cleared after concealment miss");
                Assert(result.ConcealmentMissChance == 100, "Concealment miss chance recorded in result", $"value={result.ConcealmentMissChance}");
            }
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    private static void TestTotalConcealmentPreventsAttackOfOpportunity()
    {
        CharacterController threatener = null;
        CharacterController target = null;

        try
        {
            threatener = CreateController(BuildStats("Threatener", "Fighter", 5, Alignment.TrueNeutral, 18, 12, 14, 10, 10, 10, 5));
            target = CreateController(BuildStats("ConcealedTarget", "Rogue", 5, Alignment.TrueNeutral, 12, 16, 12, 10, 10, 10, 3));

            threatener.SetTeam(CharacterTeam.Player);
            target.SetTeam(CharacterTeam.Enemy);

            StatusEffectManager statusMgr = target.GetComponent<StatusEffectManager>();
            var invisEffect = new ActiveSpellEffect
            {
                Spell = new SpellData { SpellId = SpellNames.INVISIBILITY, Name = "Invisibility" },
                CasterName = "UnitTest",
                CasterLevel = 5,
                RemainingRounds = 5,
                DurationType = DurationType.Rounds,
                AffectedCharacterName = target.Stats.CharacterName,
                BonusTypeLegacy = "Concealment",
                BonusTypeEnum = BonusType.Concealment,
                IsApplied = true,
                MissChance = 50,
                IsTotalConcealment = true,
                ConcealmentSource = "Invisibility"
            };
            statusMgr.ActiveEffects.Add(invisEffect);

            ThreatSystem.ResetAoOForTurn(threatener);
            int usedBefore = threatener.Stats.AttacksOfOpportunityUsed;

            CombatResult aooResult = ThreatSystem.ExecuteAoO(threatener, target);

            Assert(aooResult == null, "AoO prevented by total concealment");
            Assert(threatener.Stats.AttacksOfOpportunityUsed == usedBefore,
                "AoO pool not consumed when total concealment blocks AoO",
                $"before={usedBefore}, after={threatener.Stats.AttacksOfOpportunityUsed}");
        }
        finally
        {
            DestroyController(threatener);
            DestroyController(target);
        }
    }

    /// <summary>
    /// A Large creature with half its space in a mist (PHB p.152): from an adjacent melee attacker it has concealment only
    /// when its whole space is inside; from afar a square of it in the mist gives concealment, and only a creature wholly
    /// inside has total concealment (the attacker still sees the rest of the other).
    /// </summary>
    private static void TestZoneConcealmentOfABigCreaturePartlyInside()
    {
        CharacterController attacker = null;
        CharacterController target = null;
        ObscuringMistAreaEffect mist = null;
        try
        {
            attacker = CreateController(BuildStats("MistAttacker", "Fighter", 6, Alignment.TrueNeutral, 14, 16, 12, 10, 10, 10, 6));
            target = CreateController(BuildStats("MistOgre", "Fighter", 6, Alignment.TrueNeutral, 18, 10, 14, 10, 8, 8, 6));
            target.Stats.CurrentSizeCategory = SizeCategory.Large;
            target.GridPosition = new Vector2Int(3, 0); // (3,0)-(4,1)
            mist = new GameObject("ConcealmentTest_HalfMist").AddComponent<ObscuringMistAreaEffect>();
            mist.AffectedCells.Add(new Vector2Int(4, 0));
            mist.AffectedCells.Add(new Vector2Int(4, 1));
            target.StatusEffectManager.ActiveEffects.Add(new ActiveSpellEffect
            {
                Spell = new SpellData { SpellId = "concealment_test_mist", Name = "Mist" },
                RemainingRounds = 1,
                IsApplied = true,
                MissChance = 20,
                SourceAreaEffect = mist
            });

            attacker.GridPosition = new Vector2Int(2, 0);
            int meleeHalf = target.GetMissChance(attacker, incomingIsRangedAttack: false);
            Assert(meleeHalf == 0, "Adjacent melee: a Large creature half in the mist has no concealment (PHB p.152)", $"missChance={meleeHalf}");
            attacker.GridPosition = new Vector2Int(0, 0);
            int ranged = target.GetMissChance(attacker, incomingIsRangedAttack: true);
            Assert(ranged == 20, "From beyond 5 ft a creature half in the mist has concealment, not total (PHB p.152)", $"missChance={ranged}");
            Assert(attacker.CanVisuallyPerceive(target) && !target.HasTotalConcealment(attacker, true), "The attacker sees the half in clear air");
            mist.AffectedCells.Add(new Vector2Int(3, 0));
            mist.AffectedCells.Add(new Vector2Int(3, 1));
            attacker.GridPosition = new Vector2Int(2, 0);
            int meleeWhole = target.GetMissChance(attacker, incomingIsRangedAttack: false);
            Assert(meleeWhole == 20, "Adjacent melee: wholly in the mist it has concealment", $"missChance={meleeWhole}");
            attacker.GridPosition = new Vector2Int(0, 0);
            int rangedWhole = target.GetMissChance(attacker, incomingIsRangedAttack: true);
            Assert(rangedWhole == 50 && !attacker.CanVisuallyPerceive(target), "From beyond 5 ft, wholly in the mist it has total concealment", $"missChance={rangedWhole}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(target);
            if (mist != null)
                Object.DestroyImmediate(mist.gameObject);
        }
    }

    /// <summary>
    /// A Large creature whose space lies in a Darkness with half of it lit by a Daylight (LightAgainstDarkness): its space is
    /// not wholly in the darkness, so an adjacent melee attacker in the light has no miss chance (PHB p.152); an archer has.
    /// </summary>
    private static void TestDarknessOnABigCreaturePartlyLit()
    {
        CharacterController attacker = null;
        CharacterController target = null;
        DarknessAreaEffect darkness = null;
        DaylightAreaEffect daylight = null;
        try
        {
            attacker = CreateController(BuildStats("LitAttacker", "Fighter", 6, Alignment.TrueNeutral, 14, 16, 12, 10, 10, 10, 6));
            target = CreateController(BuildStats("HalfLitOgre", "Fighter", 6, Alignment.TrueNeutral, 18, 10, 14, 10, 8, 8, 6));
            target.Stats.CurrentSizeCategory = SizeCategory.Large;
            target.GridPosition = new Vector2Int(3, 0); // (3,0)-(4,1)
            darkness = new GameObject("ConcealmentTest_HalfLitDarkness").AddComponent<DarknessAreaEffect>();
            daylight = new GameObject("ConcealmentTest_HalfLitDaylight").AddComponent<DaylightAreaEffect>();
            for (int y = 0; y <= 1; y++)
            {
                darkness.AffectedCells.Add(new Vector2Int(3, y));
                darkness.AffectedCells.Add(new Vector2Int(4, y));
            }
            AreaEffectManager.Instance.RegisterAreaEffect(darkness);
            AreaEffectManager.Instance.RegisterAreaEffect(daylight);
            DarknessAreaEffect.InvalidateVisionCache();
            target.StatusEffectManager.ActiveEffects.Add(new ActiveSpellEffect
            {
                Spell = new SpellData { SpellId = "concealment_test_darkness", Name = "Darkness" },
                RemainingRounds = 1,
                IsApplied = true,
                MissChance = 20,
                SourceAreaEffect = darkness
            });
            attacker.GridPosition = new Vector2Int(2, 0);
            Assert(darkness.IsWholeSpaceInArea(target) && target.GetMissChance(attacker, incomingIsRangedAttack: false) == 20,
                "Adjacent melee: a Large creature wholly in the dark has concealment");

            daylight.AffectedCells.Add(new Vector2Int(3, 0));
            daylight.AffectedCells.Add(new Vector2Int(3, 1));
            DarknessAreaEffect.InvalidateVisionCache();
            int melee = target.GetMissChance(attacker, incomingIsRangedAttack: false);
            Assert(!darkness.IsWholeSpaceInArea(target) && melee == 0, "Adjacent melee: with half its space lit it has none (PHB p.152)", $"missChance={melee}");
            attacker.GridPosition = new Vector2Int(0, 0);
            int ranged = target.GetMissChance(attacker, incomingIsRangedAttack: true);
            Assert(ranged == 20, "At range its dark half still conceals it", $"missChance={ranged}");
        }
        finally
        {
            foreach (PersistentAreaEffect zone in new PersistentAreaEffect[] { darkness, daylight })
            {
                if (zone == null)
                    continue;
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
            DestroyController(attacker);
            DestroyController(target);
        }
    }

    private static void TestObscuringMistAppliesConcealmentToTargetsInsideWhenAttackerOutside()
    {
        CharacterController attacker = null;
        CharacterController target = null;
        ObscuringMistAreaEffect mist = null;

        try
        {
            attacker = CreateController(BuildStats("OutsideArcher", "Fighter", 6, Alignment.TrueNeutral, 14, 16, 12, 10, 10, 10, 6));
            target = CreateController(BuildStats("InsideTarget", "Wizard", 6, Alignment.TrueNeutral, 10, 12, 10, 10, 16, 10, 3));

            attacker.GridPosition = new Vector2Int(0, 0);
            target.GridPosition = new Vector2Int(3, 0);

            GameObject mistObject = new GameObject("ConcealmentTest_ObscuringMist");
            mist = mistObject.AddComponent<ObscuringMistAreaEffect>();

            // Simulate only the target being inside the mist area.
            mist.AffectedCells.Add(target.GridPosition);

            int farMissChance = mist.GetConcealmentMissChance(attacker, target);
            Assert(farMissChance == 50,
                "Obscuring Mist grants total concealment to target inside mist when attacker is outside beyond 5 ft",
                $"missChance={farMissChance}");

            // Move attacker adjacent to the target while still outside the mist area.
            attacker.GridPosition = new Vector2Int(2, 0);
            int nearMissChance = mist.GetConcealmentMissChance(attacker, target);
            Assert(nearMissChance == 20,
                "Obscuring Mist grants 20% concealment to target inside mist when attacker is outside within 5 ft",
                $"missChance={nearMissChance}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(target);

            if (mist != null)
                Object.DestroyImmediate(mist.gameObject);
        }
    }
}
}
