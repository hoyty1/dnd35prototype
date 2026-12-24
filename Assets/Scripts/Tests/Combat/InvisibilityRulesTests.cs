using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Regression checks for Invisibility mechanics.
/// </summary>
public static class InvisibilityRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void invisibility_test() => RunAll();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== INVISIBILITY RULES TESTS ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestSpellDefinition();
        TestConcealmentAndHideBonuses();
        TestBreaksOnAttackRoll();
        TestDirectVisibilityBlockedWhileInvisible();
        TestGlitterdustRevealsInvisibleCreatures();
        TestInvisibleAttackerBonus();
        TestDenyTargetDexToAC();
        TestNoArmorClassBonus();
        TestBreaksOnAttackFlag();
        TestFactoryMethods();
        TestSourceTracking();
        TestGreaterInvisibilityEndsWithItsSpell();
        TestInvisibilitySphereMembers();
        TestSourcesEndOneByOne();
        TestSphereSourcesAndMovement();
        TestMisleadAndRing();
        TestInvisibilityPurge();

        Debug.Log($"====== Invisibility Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterController CreateController(string name, string className = "Wizard", int level = 5, int baseSpeedSquares = 6)
    {
        CharacterStats stats = new CharacterStats(
            name: name,
            level: level,
            characterClass: className,
            str: 12,
            dex: 14,
            con: 12,
            wis: 10,
            intelligence: 16,
            cha: 10,
            bab: Mathf.Max(1, level / 2),
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 6,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: baseSpeedSquares,
            atkRange: 1,
            baseHitDieHP: 30,
            raceName: "Human");

        stats.InitializeSkills(className, level);

        GameObject go = new GameObject($"Invisibility_{name}");
        CharacterController controller = go.AddComponent<CharacterController>();
        controller.Init(stats, Vector2Int.zero, null, null);

        InventoryComponent inv = go.AddComponent<InventoryComponent>();
        inv.Init(stats);

        StatusEffectManager statusMgr = go.AddComponent<StatusEffectManager>();
        statusMgr.Init(stats);

        return controller;
    }

    private static void DestroyController(CharacterController controller)
    {
        if (controller != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static void ApplyInvisibility(CharacterController target, CharacterController caster, int casterLevel = 5)
    {
        StatusEffectManager statusMgr = target.GetComponent<StatusEffectManager>();
        SpellData spell = SpellDatabase.GetSpell(SpellNames.INVISIBILITY);
        ActiveSpellEffect effect = statusMgr.AddEffect(spell, caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster", casterLevel);
        if (effect != null)
            target.ApplyInvisibilityEffect(effect.RemainingRounds, caster, isMoving: false);
    }

    private static void TestSpellDefinition()
    {
        SpellData spell = SpellDatabase.GetSpell(SpellNames.INVISIBILITY);
        Assert(spell != null, "Invisibility definition exists");
        if (spell == null)
            return;

        Assert(spell.SpellLevel == 2, "Spell level is 2");
        Assert(spell.School == "Illusion", "School is Illusion");
        Assert(spell.TargetType == SpellTargetType.SingleAlly, "Target type supports ally/self touch cast flow");
        Assert(spell.RangeCategory == SpellRangeCategory.Touch, "Range is touch");
        Assert(spell.DurationType == DurationType.Minutes && spell.DurationValue == 1 && spell.DurationScalesWithLevel,
            "Duration is 1 minute/level");
        Assert(spell.IsDismissible, "Spell is dismissible");
        Assert(spell.ClassList != null
               && System.Array.Exists(spell.ClassList, c => c == "Wizard")
               && System.Array.Exists(spell.ClassList, c => c == "Sorcerer")
               && System.Array.Exists(spell.ClassList, c => c == "Bard"),
            "Class list includes Wizard/Sorcerer/Bard");
    }

    private static void TestConcealmentAndHideBonuses()
    {
        CharacterController caster = null;
        CharacterController target = null;
        CharacterController attacker = null;

        try
        {
            caster = CreateController("Caster", "Wizard", 5);
            target = CreateController("Target", "Rogue", 5);
            attacker = CreateController("Attacker", "Fighter", 5);

            int baseHide = target.Stats.GetSkillBonus("Hide");
            ApplyInvisibility(target, caster, 5);

            Assert(target.HasActiveInvisibilityEffect, "Target tracks active invisibility effect data");
            Assert(target.GetMissChance(attacker, incomingIsRangedAttack: false) == 50,
                "Invisibility grants 50% miss chance vs melee");
            Assert(target.GetMissChance(attacker, incomingIsRangedAttack: true) == 50,
                "Invisibility grants 50% miss chance vs ranged");

            int stationaryHide = target.Stats.GetSkillBonus("Hide");
            Assert(stationaryHide - baseHide == 40,
                "Hide bonus is +40 while stationary",
                $"base={baseHide}, actual={stationaryHide}");

            target.UpdateInvisibilityMovementState(true);
            int movingHide = target.Stats.GetSkillBonus("Hide");
            Assert(movingHide - baseHide == 20,
                "Hide bonus is +20 while moving",
                $"base={baseHide}, actual={movingHide}");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(target);
            DestroyController(attacker);
        }
    }

    private static void TestBreaksOnAttackRoll()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController("InvisibleAttacker", "Rogue", 5);
            defender = CreateController("Defender", "Fighter", 5);

            ApplyInvisibility(attacker, attacker, 5);
            StatusEffectManager statusMgr = attacker.GetComponent<StatusEffectManager>();

            CombatResult result = attacker.Attack(defender, false, 0, null, null, null, null);
            Assert(result != null, "Attack resolves while invisible");
            Assert(!attacker.HasActiveInvisibilityEffect, "Invisibility effect data clears on attack action");
            Assert(statusMgr != null && !statusMgr.HasEffect(SpellNames.INVISIBILITY), "Invisibility spell effect removed on attack action");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    private static void TestDirectVisibilityBlockedWhileInvisible()
    {
        CharacterController caster = null;
        CharacterController invisibleTarget = null;

        try
        {
            caster = CreateController("Spellcaster", "Wizard", 5);
            invisibleTarget = CreateController("InvisibleTarget", "Wizard", 5);

            ApplyInvisibility(invisibleTarget, invisibleTarget, 5);
            Assert(!caster.CanVisuallyPerceive(invisibleTarget),
                "Direct visibility check fails while target is invisible");

            StatusEffectManager statusMgr = invisibleTarget.GetComponent<StatusEffectManager>();
            statusMgr.RemoveEffectsBySpellId(SpellNames.INVISIBILITY);
            invisibleTarget.ClearInvisibilityEffect();

            Assert(caster.CanVisuallyPerceive(invisibleTarget),
                "Visibility check succeeds after invisibility ends");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(invisibleTarget);
        }
    }

    /// <summary>
    /// PHB p.141: An invisible attacker gains +2 bonus on attack rolls.
    /// Verify the bonus is applied during the attack action.
    /// </summary>
    private static void TestInvisibleAttackerBonus()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController("InvisAttacker", "Rogue", 5);
            defender = CreateController("Defender", "Fighter", 5);

            // Verify no bonus when visible
            int visibleBonus = attacker.GetInvisibleAttackerBonus(defender);
            Assert(visibleBonus == 0, "No invisible attacker bonus when visible", $"got={visibleBonus}");

            // Apply invisibility and verify +2 bonus
            ApplyInvisibility(attacker, attacker, 5);
            int invisBonus = attacker.GetInvisibleAttackerBonus(defender);
            Assert(invisBonus == 2, "Invisible attacker gets +2 attack bonus (PHB p.141)", $"got={invisBonus}");

            attacker.ClearInvisibilityEffect();
            attacker.ApplyInvisibilityEffectData(InvisibilityEffectData.CreateFromMagicItem("Cloak of Invisibility", breaksOnAttack: false, durationRounds: 100));
            int itemBonus = UnseenAttacker.Capture(attacker, defender).AttackBonus(false);
            Assert(itemBonus == 2, "Magic item invisibility still gives +2 attack bonus", $"got={itemBonus}");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    /// <summary>
    /// PHB p.141: An invisible attacker denies the target's Dex bonus to AC.
    /// </summary>
    private static void TestDenyTargetDexToAC()
    {
        CharacterController attacker = null;
        CharacterController defender = null;

        try
        {
            attacker = CreateController("InvisAttacker2", "Rogue", 5);
            defender = CreateController("DexDefender", "Fighter", 5);

            // When visible, should NOT deny Dex to AC
            bool deniesWhenVisible = attacker.ShouldDenyTargetDexToAC(defender);
            Assert(!deniesWhenVisible, "Visible attacker does not deny target Dex to AC");

            // When invisible, SHOULD deny Dex to AC
            ApplyInvisibility(attacker, attacker, 5);
            bool deniesWhenInvis = attacker.ShouldDenyTargetDexToAC(defender);
            Assert(deniesWhenInvis, "Invisible attacker denies target Dex to AC (PHB p.141)");
        }
        finally
        {
            DestroyController(attacker);
            DestroyController(defender);
        }
    }

    /// <summary>
    /// DMG p.301, PHB p.152: invisibility gives total concealment and nothing on AC (CMB-068): neither the spell effect nor
    /// the Invisible condition row raises the defender's AC.
    /// </summary>
    private static void TestNoArmorClassBonus()
    {
        CharacterController defender = null;
        try
        {
            defender = CreateController("InvisDefender", "Rogue", 5);
            int before = defender.Stats.ArmorClass;
            ApplyInvisibility(defender, defender, 5);
            Assert(defender.Stats.ArmorClass == before, "Invisibility gives no AC bonus (CMB-068)",
                $"before={before}, after={defender.Stats.ArmorClass}");
            Assert(ConditionRules.GetDefinition(CombatConditionType.Invisible).ArmorClassModifier == 0,
                "The Invisible condition row has no AC modifier (CMB-068)");
        }
        finally
        {
            DestroyController(defender);
        }
    }

    /// <summary>
    /// Verify that BreaksOnAttack flag works correctly:
    /// - Standard Invisibility breaks on attack (BreaksOnAttack = true)
    /// - Greater Invisibility does NOT break on attack (BreaksOnAttack = false)
    /// </summary>
    private static void TestBreaksOnAttackFlag()
    {
        // Test standard invisibility effect data
        var stdEffect = InvisibilityEffectData.CreateStandardInvisibility(10, null);
        Assert(stdEffect.BreaksOnAttack, "Standard invisibility BreaksOnAttack is true");
        Assert(stdEffect.IsStandardInvisibility, "Standard invisibility IsStandardInvisibility is true");

        // Test greater invisibility effect data
        var greaterEffect = InvisibilityEffectData.CreateGreaterInvisibility(10, null);
        Assert(!greaterEffect.BreaksOnAttack, "Greater invisibility BreaksOnAttack is false");
        Assert(!greaterEffect.IsStandardInvisibility, "Greater invisibility IsStandardInvisibility is false");

        // Both should have 50% miss chance
        Assert(stdEffect.ConcealmentMissChance == 50, "Standard invisibility has 50% miss chance");
        Assert(greaterEffect.ConcealmentMissChance == 50, "Greater invisibility has 50% miss chance");
    }

    /// <summary>
    /// Verify factory methods produce correct configurations for different sources.
    /// </summary>
    private static void TestFactoryMethods()
    {
        // Standard Invisibility (spell-based)
        var std = InvisibilityEffectData.CreateStandardInvisibility(10, null);
        Assert(std.SourceType == InvisibilitySourceType.Spell, "Standard factory: SourceType is Spell");
        Assert(std.SourceSpellId == SpellNames.INVISIBILITY, "Standard factory: SourceSpellId is 'invisibility'");
        Assert(std.IsDismissible, "Standard factory: IsDismissible is true");
        Assert(std.HideBonusStationary == 40, "Standard factory: +40 Hide stationary");
        Assert(std.HideBonusMoving == 20, "Standard factory: +20 Hide moving");

        // Greater Invisibility (spell-based)
        var greater = InvisibilityEffectData.CreateGreaterInvisibility(10, null);
        Assert(greater.SourceType == InvisibilitySourceType.Spell, "Greater factory: SourceType is Spell");
        Assert(greater.SourceSpellId == "greater_invisibility", "Greater factory: SourceSpellId is 'greater_invisibility'");
        Assert(!greater.BreaksOnAttack, "Greater factory: BreaksOnAttack is false");
        Assert(greater.IsDismissible, "Greater factory: IsDismissible is true");

        // Magic Item source
        var ring = InvisibilityEffectData.CreateFromMagicItem("Ring of Invisibility", breaksOnAttack: true, durationRounds: 100);
        Assert(ring.SourceType == InvisibilitySourceType.MagicItem, "MagicItem factory: SourceType is MagicItem");
        Assert(ring.SourceName == "Ring of Invisibility", "MagicItem factory: SourceName is correct");
        Assert(ring.BreaksOnAttack, "MagicItem factory: BreaksOnAttack respected");

        // Supernatural ability source
        var ability = InvisibilityEffectData.CreateFromAbility("Pixie Invisibility",
            InvisibilitySourceType.Supernatural, breaksOnAttack: false, durationRounds: 5);
        Assert(ability.SourceType == InvisibilitySourceType.Supernatural, "Ability factory: SourceType is Supernatural");
        Assert(!ability.BreaksOnAttack, "Ability factory: BreaksOnAttack=false respected");
        Assert(ability.SourceName == "Pixie Invisibility", "Ability factory: SourceName correct");
    }

    /// <summary>
    /// Verify source tracking fields: SourceSpellId, SourceName, SourceType, and helper methods.
    /// </summary>
    private static void TestSourceTracking()
    {
        // Spell-based source tracking
        var spellEffect = InvisibilityEffectData.CreateStandardInvisibility(10, null);
        Assert(spellEffect.IsSpellBased, "Spell effect IsSpellBased is true");
        Assert(spellEffect.MatchesSpellId(SpellNames.INVISIBILITY), "MatchesSpellId matches 'invisibility'");
        Assert(!spellEffect.MatchesSpellId("greater_invisibility"), "MatchesSpellId does not match 'greater_invisibility'");

        // Magic item source tracking
        var itemEffect = InvisibilityEffectData.CreateFromMagicItem("Cloak of Invisibility", breaksOnAttack: false, durationRounds: 100);
        Assert(!itemEffect.IsSpellBased, "Magic item IsSpellBased is false");
        Assert(itemEffect.SourceType == InvisibilitySourceType.MagicItem, "Magic item SourceType correct");

        // Hide bonus based on movement state
        var effect = InvisibilityEffectData.CreateStandardInvisibility(10, null);
        effect.IsMoving = false;
        Assert(effect.GetCurrentHideBonus() == 40, "GetCurrentHideBonus stationary = 40");
        effect.IsMoving = true;
        Assert(effect.GetCurrentHideBonus() == 20, "GetCurrentHideBonus moving = 20");
    }

    /// <summary>
    /// The record of Greater Invisibility ends with its tracked effect, whatever removes it (a dispel, the rest; PHB p.223; batch
    /// 17 step 3, SPL-058): the creature is seen again and has no attack benefit. A record of another source stays.
    /// </summary>
    private static void TestGreaterInvisibilityEndsWithItsSpell()
    {
        CharacterController subject = null, viewer = null;
        try
        {
            subject = CreateController("GreaterSubject", "Wizard", 7);
            viewer = CreateController("GreaterViewer", "Fighter", 5);
            StatusEffectManager statusMgr = subject.GetComponent<StatusEffectManager>();
            SpellData greater = SpellDatabase.GetSpell(SpellNames.GREATER_INVISIBILITY);

            statusMgr.AddEffect(greater, "Test", 7);
            subject.ApplyInvisibilityEffectData(InvisibilityEffectData.CreateGreaterInvisibility(7, subject));
            Assert(!viewer.CanVisuallyPerceive(subject) && subject.GetInvisibleAttackerBonus(viewer) == 2, "Greater Invisibility hides its subject and gives +2");

            statusMgr.RemoveEffectsBySpellId(SpellNames.GREATER_INVISIBILITY);
            Assert(!subject.HasActiveInvisibilityEffect && viewer.CanVisuallyPerceive(subject) && subject.GetMissChance(viewer) == 0
                   && subject.GetInvisibleAttackerBonus(viewer) == 0 && !subject.ShouldDenyTargetDexToAC(viewer),
                "Its spell removed, the subject is seen, with no miss chance, no +2 and no denied Dexterity",
                $"record {subject.HasActiveInvisibilityEffect}, seen {viewer.CanVisuallyPerceive(subject)}");

            statusMgr.AddEffect(greater, "Test", 7);
            subject.ApplyInvisibilityEffectData(InvisibilityEffectData.CreateFromMagicItem("Ring of Invisibility", breaksOnAttack: true, durationRounds: 100));
            statusMgr.RemoveEffectsBySpellId(SpellNames.GREATER_INVISIBILITY);
            Assert(subject.HasActiveInvisibilityEffect, "The end of the spell leaves another source's record");
        }
        finally
        {
            DestroyController(subject);
            DestroyController(viewer);
        }
    }

    /// <summary>
    /// Invisibility Sphere (PHB p.245; batch 17 step 3, SPL-431, SPL-430): its members see each other normally, so one may aim
    /// Haste at another; an outsider sees neither; a member that has left the area is visible, and one that another spell also
    /// makes invisible stays unseen.
    /// </summary>
    private static void TestInvisibilitySphereMembers()
    {
        CharacterController center = null, member = null, outsider = null;
        InvisibilitySphereEffect sphere = null;
        try
        {
            center = CreateController("SphereCenter", "Wizard", 5);
            member = CreateController("SphereMember", "Rogue", 5);
            outsider = CreateController("SphereOutsider", "Wizard", 5);
            center.GridPosition = new Vector2Int(-300, -300);
            member.GridPosition = new Vector2Int(-299, -300);
            outsider.GridPosition = new Vector2Int(-296, -300);
            sphere = InvisibilitySphereEffect.Create(center, center, 50, 5);
            EffectService.RegisterEmanation(sphere);
            sphere.ApplyInitialAffectedCreatures(new System.Collections.Generic.List<CharacterController> { center, member, outsider });
            center.GetComponent<StatusEffectManager>().AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY_SPHERE), "Test", 5);

            SpellData haste = SpellDatabase.GetSpell(SpellNames.HASTE);
            Assert(center.CanVisuallyPerceive(member) && member.CanVisuallyPerceive(center) && center.GetMissChance(member) == 0,
                "Members of one sphere see each other, with no miss chance (PHB p.245)", $"miss {center.GetMissChance(member)}");
            Assert(SpellTargetingService.CanSeeOrTouch(center, member, haste) && !SpellTargetingService.CanSeeOrTouch(outsider, member, haste),
                "A member may aim Haste at another; an outsider may not");
            Assert(member.GetInvisibleAttackerBonus(center) == 0 && !member.ShouldDenyTargetDexToAC(center) && member.GetInvisibilityHideBonusAgainst(center) == 0
                   && member.GetInvisibleAttackerBonus(outsider) == 2 && member.ShouldDenyTargetDexToAC(outsider),
                "A member's invisibility gives it nothing against another member, and +2 and the denied Dexterity against an outsider");
            Assert(!outsider.CanVisuallyPerceive(center) && !outsider.CanVisuallyPerceive(member) && center.GetMissChance(outsider) == 50,
                "An outsider sees neither");

            ApplyInvisibility(member, member, 5);
            Assert(!center.CanVisuallyPerceive(member), "A member that Invisibility hides as well stays unseen by the others");
            member.GetComponent<StatusEffectManager>().RemoveEffectsBySpellId(SpellNames.INVISIBILITY);
            Assert(center.CanVisuallyPerceive(member) && !outsider.CanVisuallyPerceive(member) && member.GetMissChance(outsider) == 50,
                "Invisibility over, the sphere still hides it from the outsider alone, with the 50% miss chance (SPL-418, SPL-429)", $"miss {member.GetMissChance(outsider)}");

            member.GridPosition = new Vector2Int(-292, -300);
            Assert(outsider.CanVisuallyPerceive(member) && member.GetInvisibleAttackerBonus(outsider) == 0, "A member that has left the sphere is visible");
            Assert(!member.CanVisuallyPerceive(center), "And it no longer sees those inside");
        }
        finally
        {
            sphere?.EndForAll("test");
            if (center != null)
                EffectService.UnregisterEmanation(center);
            DestroyController(center);
            DestroyController(member);
            DestroyController(outsider);
        }
    }

    private static ActiveSpellEffect AddTracked(CharacterController c, string spellId, int casterLevel = 7)
        => c.GetComponent<StatusEffectManager>().AddEffect(SpellDatabase.GetSpell(spellId), "Test", casterLevel);

    private static bool Hidden(CharacterController from, CharacterController subject)
        => !from.CanVisuallyPerceive(subject) && subject.GetMissChance(from) == 50 && subject.GetInvisibleAttackerBonus(from) == 2
           && subject.ShouldDenyTargetDexToAC(from) && subject.GetInvisibilityHideBonusAgainst(from) > 0;

    private static bool Plain(CharacterController from, CharacterController subject)
        => from.CanVisuallyPerceive(subject) && subject.GetMissChance(from) == 0 && subject.GetInvisibleAttackerBonus(from) == 0
           && !subject.ShouldDenyTargetDexToAC(from) && subject.GetInvisibilityHideBonusAgainst(from) == 0;

    /// <summary>
    /// Invisibility beside Greater Invisibility (PHB p.245; SPL-418): each source has its own record and ends alone. An attack
    /// ends Invisibility only, a dispel only the spell it beats, and the one that is left hides on.
    /// </summary>
    private static void TestSourcesEndOneByOne()
    {
        CharacterController subject = null, viewer = null;
        try
        {
            viewer = CreateController("SourcesViewer", "Fighter", 5);
            foreach (bool greaterFirst in new[] { true, false })
            {
                DestroyController(subject);
                subject = CreateController("SourcesSubject", "Sorcerer", 7);
                StatusEffectManager statusMgr = subject.GetComponent<StatusEffectManager>();
                string order = greaterFirst ? " (greater first)" : " (greater last)";
                AddTracked(subject, greaterFirst ? SpellNames.GREATER_INVISIBILITY : SpellNames.INVISIBILITY);
                AddTracked(subject, greaterFirst ? SpellNames.INVISIBILITY : SpellNames.GREATER_INVISIBILITY);
                Assert(subject.InvisibilityRecords.Count == 2 && Hidden(viewer, subject), "Two spells, two records, one 50% and one +2" + order, "records " + subject.InvisibilityRecords.Count);

                Assert(subject.BreakInvisibility("test attack") && !statusMgr.HasEffect(SpellNames.INVISIBILITY) && statusMgr.HasEffect(SpellNames.GREATER_INVISIBILITY)
                       && Hidden(viewer, subject), "An attack ends Invisibility and leaves the greater spell" + order);
                Assert(!subject.BreakInvisibility("test attack") && Hidden(viewer, subject), "The next attack ends nothing" + order);
                statusMgr.RemoveEffectsBySpellId(SpellNames.GREATER_INVISIBILITY);
                Assert(Plain(viewer, subject) && !subject.HasActiveInvisibilityEffect, "The greater spell over, nothing hides it any more" + order);

                AddTracked(subject, SpellNames.INVISIBILITY);
                AddTracked(subject, SpellNames.GREATER_INVISIBILITY);
                subject.ForceEndInvisibility("dispelled", SpellNames.INVISIBILITY);
                Assert(!statusMgr.HasEffect(SpellNames.INVISIBILITY) && statusMgr.HasEffect(SpellNames.GREATER_INVISIBILITY) && Hidden(viewer, subject),
                    "A dispel that beats Invisibility alone leaves the greater spell" + order);
            }
        }
        finally
        {
            DestroyController(subject);
            DestroyController(viewer);
        }
    }

    /// <summary>
    /// Leaving an Invisibility Sphere (PHB p.245; SPL-430): the record ends when the creature stands outside, by any movement or
    /// a change of height, and does not come back; the recipient that moves away leaves its members visible. An attack ends
    /// the record of a member and the whole sphere of the recipient; two spheres are two sources.
    /// </summary>
    private static void TestSphereSourcesAndMovement()
    {
        var made = new System.Collections.Generic.List<CharacterController>();
        CharacterController Make(string name, int x)
        {
            CharacterController c = CreateController(name, "Wizard", 5);
            c.GridPosition = new Vector2Int(x, -320);
            made.Add(c);
            return c;
        }
        InvisibilitySphereEffect Raise(CharacterController on)
        {
            AddTracked(on, SpellNames.INVISIBILITY_SPHERE);
            var s = InvisibilitySphereEffect.Create(on, on, 50, 5);
            EffectService.RegisterEmanation(s);
            s.ApplyInitialAffectedCreatures(made);
            return s;
        }
        void MoveTo(CharacterController c, int x)
        {
            c.GridPosition = new Vector2Int(x, -320);
            InvisibilitySphereEffect.OnCreatureMoved(c);
        }
        try
        {
            CharacterController outsider = Make("LeaveOutsider", -290);
            CharacterController center = Make("LeaveCenter", -320), walker = Make("LeaveWalker", -319), flier = Make("LeaveFlier", -321), stayer = Make("LeaveStayer", -318);
            Raise(center);
            Assert(Hidden(outsider, walker) && Hidden(outsider, flier) && Hidden(outsider, stayer) && Hidden(outsider, center), "Every member is hidden from the outsider");

            MoveTo(walker, -318);
            Assert(Hidden(outsider, walker), "A move inside the sphere ends nothing");
            MoveTo(walker, -317);
            MoveTo(walker, -319);
            Assert(Plain(outsider, walker) && walker.InvisibilityRecords.Count == 0, "A member that has been outside is visible, and stays so when it comes back (SPL-430)");
            flier.SetElevation(30, "test");
            flier.SetElevation(0, "test");
            Assert(Plain(outsider, flier), "So is one that rose out of the sphere");

            CharacterController second = Make("LeaveSecond", -316);
            InvisibilitySphereEffect other = Raise(second);
            Assert(stayer.InvisibilityRecords.Count == 2 && !second.CanVisuallyPerceive(center), "Two spheres are two records; the second sphere's recipient does not see into the first");
            MoveTo(center, -310);
            Assert(stayer.InvisibilityRecords.Count == 1 && Hidden(outsider, stayer) && Hidden(outsider, center), "The first recipient walks away: the member it leaves behind keeps the second sphere");
            Assert(stayer.BreakInvisibility("test attack") && Plain(outsider, stayer) && Hidden(outsider, second), "A member's attack ends its own invisibility only");
            Assert(second.BreakInvisibility("test attack") && other.HasEnded && Plain(outsider, second)
                   && !second.GetComponent<StatusEffectManager>().HasEffect(SpellNames.INVISIBILITY_SPHERE), "The recipient's attack ends its sphere and the tracked effect");

            Raise(second);
            Assert(Hidden(outsider, stayer), "A new sphere hides the member again");
            stayer.Stats.CurrentHP = -10;
            stayer.SyncHPStateFromCurrentHP();
            InvisibilitySphereEffect.OnCreatureMoved(second);
            Assert(stayer.IsDead && stayer.InvisibilityRecords.Count == 1, "A member that died in the sphere keeps its record while the sphere lasts");
            second.GetComponent<StatusEffectManager>().RemoveEffectsBySpellId(SpellNames.INVISIBILITY_SPHERE);
            Assert(stayer.InvisibilityRecords.Count == 0 && Plain(outsider, second), "The end of the spell (dispel, expiry) ends it for all, the dead included");
        }
        finally
        {
            foreach (CharacterController c in made)
                EffectService.UnregisterEmanation(c);
            foreach (CharacterController c in made)
                DestroyController(c);
        }
    }

    /// <summary>Mislead (PHB p.255) and the Ring of Invisibility (DMG p.232) make their subject as invisible as the spells do, and end with their tracked effect.</summary>
    private static void TestMisleadAndRing()
    {
        CharacterController subject = null, viewer = null;
        try
        {
            subject = CreateController("MisleadSubject", "Wizard", 12);
            viewer = CreateController("MisleadViewer", "Fighter", 5);
            StatusEffectManager statusMgr = subject.GetComponent<StatusEffectManager>();
            AddTracked(subject, SpellNames.MISLEAD, 12);
            Assert(Hidden(viewer, subject) && !subject.BreakInvisibility("test attack") && Hidden(viewer, subject), "Mislead hides like Greater Invisibility, attacks included");
            statusMgr.RemoveEffectsBySpellId(SpellNames.MISLEAD);
            Assert(Plain(viewer, subject), "And ends with its spell");

            subject.Actions.Reset();
            bool activated = RingActivationManager.TryActivateRing(subject, RingFactory.CreateInvisibilityRing(), out string message);
            Assert(activated && Hidden(viewer, subject) && statusMgr.GetRemainingRounds(SpellNames.INVISIBILITY) == 30,
                "The ring's invisibility is the spell's at caster level 3: tracked for 30 rounds", message + ", rounds " + statusMgr.GetRemainingRounds(SpellNames.INVISIBILITY));
            Assert(subject.BreakInvisibility("test attack") && Plain(viewer, subject), "And an attack ends it");
        }
        finally
        {
            DestroyController(subject);
            DestroyController(viewer);
        }
    }

    /// <summary>
    /// Invisibility Purge (PHB p.245; SPL-428): whatever its source, invisibility gives nothing inside the area and is there
    /// again outside; the area moves with the caster and ends with its spell; the monsters whose invisibility is their nature
    /// are not revealed (MM p.161, p.207).
    /// </summary>
    private static void TestInvisibilityPurge()
    {
        CharacterController cleric = null, subject = null, viewer = null;
        try
        {
            cleric = CreateController("PurgeCleric", "Cleric", 5);
            subject = CreateController("PurgeSubject", "Wizard", 5);
            viewer = CreateController("PurgeViewer", "Fighter", 5);
            cleric.GridPosition = new Vector2Int(-340, -340);
            subject.GridPosition = new Vector2Int(-335, -340);
            viewer.GridPosition = new Vector2Int(-334, -340);
            SpellData purge = SpellDatabase.GetSpell(SpellNames.INVISIBILITY_PURGE);
            ActiveSpellEffect tracked = AddTracked(cleric, SpellNames.INVISIBILITY_PURGE, 5);
            EffectService.RegisterEmanation(InvisibilityPurgeEffect.Create(cleric, purge, tracked.RemainingRounds, 5));

            foreach (string id in new[] { SpellNames.INVISIBILITY, SpellNames.GREATER_INVISIBILITY, SpellNames.MISLEAD })
            {
                AddTracked(subject, id);
                Assert(Plain(viewer, subject) && subject.HasActiveInvisibilityEffect && !SightRules.IsInvisibleTo(null, subject), id + ": nothing of it is left in the purge, but it runs on");
                if (id != SpellNames.MISLEAD)
                    subject.GetComponent<StatusEffectManager>().RemoveEffectsBySpellId(id);
            }
            subject.GridPosition = new Vector2Int(-333, -340);
            Assert(Hidden(viewer, subject), "35 ft. away, outside a 5th-level caster's 25 ft., it is invisible");
            cleric.GridPosition = new Vector2Int(-338, -340);
            Assert(Plain(viewer, subject), "The area moves with the caster");
            subject.SetElevation(60, "test");
            Assert(Hidden(viewer, subject), "It is a sphere: 60 ft. up is outside");
            subject.SetElevation(0, "test");

            subject.Stats.Senses = new CreatureSenses { PurgeProof = true };
            Assert(Hidden(viewer, subject), "A creature invisible by nature (invisible stalker, phantom fungus) is not revealed");
            subject.Stats.Senses = new CreatureSenses();

            AddTracked(cleric, SpellNames.GREATER_INVISIBILITY);
            Assert(Plain(viewer, cleric), "The caster itself is revealed too");
            cleric.Stats.CurrentHP = -10;
            cleric.SyncHPStateFromCurrentHP();
            EffectService.TickEmanations();
            Assert(cleric.IsDead && Plain(viewer, subject), "The caster dead, the spell runs on for its duration round the body (PHB p.176)");
            cleric.GetComponent<StatusEffectManager>().RemoveEffectsBySpellId(SpellNames.INVISIBILITY_PURGE);
            Assert(Hidden(viewer, cleric) && Hidden(viewer, subject), "The purge over, both are invisible again");
        }
        finally
        {
            EffectService.UnregisterEmanation(cleric);
            DestroyController(cleric);
            DestroyController(subject);
            DestroyController(viewer);
        }
    }

    private static void TestGlitterdustRevealsInvisibleCreatures()
    {
        CharacterController caster = null;
        CharacterController invisibleTarget = null;
        CharacterController observer = null;

        try
        {
            caster = CreateController("GlitterCaster", "Wizard", 5);
            invisibleTarget = CreateController("GlitterTarget", "Rogue", 5);
            observer = CreateController("Observer", "Fighter", 5);

            SpellData glitterdust = SpellDatabase.GetSpell(SpellNames.GLITTERDUST);
            Assert(glitterdust != null, "Glitterdust definition exists");
            if (glitterdust == null)
                return;

            int baseHide = invisibleTarget.Stats.GetSkillBonus("Hide");
            ApplyInvisibility(invisibleTarget, caster, 5);

            StatusEffectManager statusMgr = invisibleTarget.GetComponent<StatusEffectManager>();
            ActiveSpellEffect glitterEffect = statusMgr.AddEffect(glitterdust, caster.Stats.CharacterName, 5);
            int duration = glitterEffect != null ? glitterEffect.RemainingRounds : 5;
            invisibleTarget.ApplyGlitterdustEffect(duration, caster, blindedByFailedSave: false);

            Assert(invisibleTarget.HasActiveGlitterdustEffect, "Glitterdust outlined effect is active on target");
            Assert(invisibleTarget.GetMissChance(observer, incomingIsRangedAttack: false) == 0,
                "Glitterdust removes invisibility concealment for all observers");
            Assert(observer.CanVisuallyPerceive(invisibleTarget),
                "Observer can directly see glitterdusted invisible target");

            int hideAfterGlitterdust = invisibleTarget.Stats.GetSkillBonus("Hide");
            Assert(hideAfterGlitterdust - baseHide == -40,
                "Glitterdust applies net Hide -40 and suppresses invisibility Hide bonus",
                $"base={baseHide}, actual={hideAfterGlitterdust}");
        }
        finally
        {
            DestroyController(caster);
            DestroyController(invisibleTarget);
            DestroyController(observer);
        }
    }
}
}
