using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;
using DND35.AI.Valuation;
using Tests.Utilities;

namespace Tests.Combat
{
/// <summary>
/// Batch 17 step 3b (docs/designs/fair_sight_batch17.md): what being unseen, concealment and Blind-Fight do to an attack.
/// The unseen attacker's one answer (UnseenAttacker: CMB-167, CMB-350, CMB-372), the Dexterity bonus lost once (CMB-349), the
/// sneak attack gate of R1's table (PrecisionRules: CMB-302, CMB-311, the coup de grace of CMB-282), favored enemy damage
/// (CRE-300), Deflect Arrows (CHR-212), Blind-Fight's reroll on weapon and touch attacks (MissChanceRoll: CHR-021, CMB-059),
/// Improved Precise Shot on a ray (CHR-210), the miss chance of disarm, counter-disarm and sunder with the AI's odds
/// (CMB-382). Play mode (CharacterController.Init). Run with PrecisionRulesTests.RunAll().
/// </summary>
public static class PrecisionRulesTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> Made = new List<CharacterController>();
    private static readonly List<CharacterController> NoOne = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== PRECISION RULES TESTS (batch 17 step 3b) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        try
        {
            foreach (Action test in new Action[]
            {
                TestUnseenAttackerTable, TestDexterityLostOnce, TestSneakAttackGate, TestSneakAttackFromHiding, TestCoupDeGrace,
                TestFavoredEnemy, TestDeflectArrows, TestManyshotVolley, TestBlindFightReroll, TestTouchMissChance, TestDisarmAndSunder, TestOdds
            })
            {
                try
                {
                    test();
                }
                finally
                {
                    ScenarioHooks.RollFilter = saved;
                    TestHelpers.DestroyCharacters(Made.ToArray());
                    Made.Clear();
                }
            }
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
        }
        Debug.Log($"====== Precision Rules Results: {_passed} passed, {_failed} failed ======");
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
            Debug.LogError($"  FAIL: {testName} ({detail})");
        }
    }

    // ── Fixtures ────────────────────────────────────────────────────

    private static CharacterController Make(string name, string className = "Fighter", int level = 3, int dex = 16, int x = 0)
    {
        CharacterController c = TestHelpers.CreateCharacter(name: name, characterClass: className, level: level, str: 14, dex: dex, bab: 3);
        c.Stats.BaseAttackBonusOverride = 3;
        c.Stats.AdjustMaxHP(500);
        c.Stats.CurrentHP += 500;
        TestHelpers.SetGridPosition(c, x, 60);
        TestHelpers.Arm(c);
        if (c.GetComponent<StatusEffectManager>() == null)
            c.gameObject.AddComponent<StatusEffectManager>().Init(c.Stats);
        Made.Add(c);
        return c;
    }

    private static CharacterController Attacker(string className = "Fighter") => Make("PR Attacker", className, 5, 14, 0);

    private static CharacterController Target(string className = "Fighter", int level = 3, int dex = 16) => Make("PR Target", className, level, dex, 1);

    private static ItemData Hold(CharacterController c, ItemID id)
    {
        ItemData item = ItemDatabase.CloneItem(id);
        global::Inventory inv = c.InventoryComp.CharacterInventory;
        inv.RightHandSlot = item;
        inv.RecalculateStats();
        return item;
    }

    private static void Spell(CharacterController c, string id) => c.GetComponent<StatusEffectManager>().AddEffect(SpellDatabase.GetSpell(id).Clone(), "Test", 5);

    private static void Invisible(CharacterController c) => c.ApplyInvisibilityEffect(10, c, isMoving: false);

    /// <summary>Hidden from everybody by something that is no invisibility, as a Fog Cloud more than 5 ft. deep hides.</summary>
    private static void InFog(CharacterController c) => InFog(c, 50);

    private static void InFog(CharacterController c, int missChance) => c.GetComponent<StatusEffectManager>().ActiveEffects.Add(new ActiveSpellEffect
    {
        Spell = new SpellData { SpellId = SpellNames.FOG_CLOUD, Name = "Fog Cloud" }, CasterName = "Test", CasterLevel = 5, RemainingRounds = 5,
        DurationType = DurationType.Rounds, AffectedCharacterName = c.Stats.CharacterName, IsApplied = true, MissChance = missChance,
        BonusTypeLegacy = "Concealment", BonusTypeEnum = BonusType.Concealment, ConcealmentSource = "Fog Cloud"
    });

    private static void SeeInvisible(CharacterController c) => c.ApplySeeInvisibilityEffect(100, c);

    private static void Blind(CharacterController c) => c.ApplyCondition(CombatConditionType.Blinded, 10, "Test");

    private static void BlindFight(CharacterController c) => c.Stats.Feats.Add("Blind-Fight");

    /// <summary>d20s show <paramref name="d20"/>, the first d% <paramref name="percent"/>, Blind-Fight's second <paramref name="reroll"/>.</summary>
    private static void Dice(int d20, int percent, int reroll = 100)
        => ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 ? (ctx != null && ctx.Contains("defense") ? 1 : d20)
            : sides == 100 ? (ctx == "Blind-Fight concealment reroll" ? reroll : percent) : natural;

    private static RangeInfo Shot => new RangeInfo { IsMelee = false, IsInRange = true, SquareDistance = 1, DistanceFeet = 5 };

    private static CombatResult Strike(CharacterController attacker, CharacterController target, bool ranged = false)
        => attacker.Attack(target, false, 0, null, ranged ? Shot : null);

    private static string Text(CombatResult r) => r == null ? "no result"
        : $"hit {r.Hit}, AC {r.TargetAC}, d% {r.ConcealmentRoll} (from {r.ConcealmentRerolledFrom}) vs {r.ConcealmentMissChance}, sneak {r.SneakAttackApplied} [{r.SneakAttackTriggerReason}], {r.SpecialAttackNote}";

    // ── The unseen attacker ─────────────────────────────────────────

    private static void TestUnseenAttackerTable()
    {
        CheckUnseen("in plain view", null, null, 0, 0, false, false, true);
        CheckUnseen("invisible", Invisible, null, 2, 2, true, true, false);
        CheckUnseen("blinking (seen, but striking as an invisible one)", c => Spell(c, SpellNames.BLINK), null, 2, 2, true, true, true);
        CheckUnseen("invisible and blinking: +2 once (CMB-372)", c => { Invisible(c); Spell(c, SpellNames.BLINK); }, null, 2, 2, true, true, false);
        CheckUnseen("in fog: no +2 (DR13), Dexterity lost (CMB-350)", InFog, null, 0, 0, true, true, false);
        CheckUnseen("invisible against See Invisibility", Invisible, SeeInvisible, 0, 0, false, false, true);
        CheckUnseen("blinking against See Invisibility", c => Spell(c, SpellNames.BLINK), SeeInvisible, 0, 0, false, false, true);
        CheckUnseen("invisible against a blinded target: no +2 (Table 8-5 note 2)", Invisible, Blind, 0, 0, true, true, false);
        CheckUnseen("invisible inside an ooze's blindsight (batch 17 step 7)", Invisible, c => c.Stats.Senses = new CreatureSenses { Sightless = true, BlindsightFeet = 60 }, 0, 0, false, false, true);
        CheckUnseen("in plain view that no blindsight reaches", null, c => c.Stats.Senses = new CreatureSenses { Sightless = true }, 0, 0, true, true, false);
        CheckUnseen("invisible against Blind-Fight: nothing in melee", Invisible, BlindFight, 0, 2, false, true, false);
        CheckUnseen("in fog against Blind-Fight (DR25)", InFog, BlindFight, 0, 0, false, true, false);
        CheckUnseen("blinking against Blind-Fight: no help (PHB p.89)", c => Spell(c, SpellNames.BLINK), BlindFight, 2, 2, true, true, true);
        CheckUnseen("invisible and incorporeal against Blind-Fight: no help (DMG p.296)", c => { Invisible(c); c.ConfigureIncorporeal(true); }, BlindFight, 2, 2, true, true, false);
        CheckUnseen("invisible against a blinded target with Blind-Fight: its blindness denies the bonus", Invisible, c => { BlindFight(c); Blind(c); }, 0, 0, true, true, false);

        foreach (string who in new[] { "Rogue", "Barbarian" })
        {
            CharacterController a = Attacker(), t = Target(who, 4);
            Invisible(a);
            UnseenAttacker u = UnseenAttacker.Capture(a, t);
            Assert(u.AttackBonus(false) == 2 && !u.DeniesTargetDex(false) && !u.DeniesTargetDex(true) && u.NotPerceived,
                $"Uncanny dodge ({who} 4) keeps the Dexterity bonus against an invisible attacker, not the +2 off (PHB p.26, p.50; CMB-167)");
            int touch = TouchAttackRules.ArmorClass(t, t.Stats, a, a.Stats, false).DexDenied;
            Assert(touch == 0, "and its touch AC keeps it too", touch.ToString());
            Spell(a, SpellNames.BLINK);
            Assert(!UnseenAttacker.Capture(a, t).DeniesTargetDex(false), "and against a blinking one");
        }
    }

    private static void CheckUnseen(string label, Action<CharacterController> attackerHas, Action<CharacterController> targetHas,
        int melee, int ranged, bool dexMelee, bool dexRanged, bool perceived)
    {
        CharacterController a = Attacker(), t = Target();
        attackerHas?.Invoke(a);
        targetHas?.Invoke(t);
        UnseenAttacker u = UnseenAttacker.Capture(a, t);
        Assert(u.AttackBonus(false) == melee && u.AttackBonus(true) == ranged && u.DeniesTargetDex(false) == dexMelee
               && u.DeniesTargetDex(true) == dexRanged && u.NotPerceived == !perceived
               && a.GetInvisibleAttackerBonus(t) == melee && a.ShouldDenyTargetDexToAC(t) == dexMelee,
            "An attacker " + label, $"+{u.AttackBonus(false)}/{u.AttackBonus(true)}, denies {u.DeniesTargetDex(false)}/{u.DeniesTargetDex(true)}, not perceived {u.NotPerceived}, '{u.Label}'");
        TouchAttackTerms touch = TouchAttackRules.Attack(a, a.Stats, t, t.Stats, false);
        TouchArmorClassTerms ac = TouchAttackRules.ArmorClass(t, t.Stats, a, a.Stats, false);
        Assert(touch.UnseenAttackerBonus == melee && ac.DexDenied == -(dexMelee ? CharacterController.DexBonusAppliedToArmorClass(t) : 0),
            "and a touch attack of the same attacker takes the same terms", $"+{touch.UnseenAttackerBonus}, DEX {ac.DexDenied}");
    }

    private static void TestDexterityLostOnce()
    {
        Dice(18, 100);
        CharacterController a = Attacker(), t = Target();
        int plain = Strike(a, t).TargetAC, dex = CharacterController.DexBonusAppliedToArmorClass(t);
        Invisible(a);
        CombatResult invisible = Strike(a, t);
        Assert(dex == 3 && invisible.TargetAC == plain - dex, "An invisible attacker takes the Dexterity bonus off the AC", Text(invisible));
        Invisible(a);
        Spell(a, SpellNames.BLINK);
        CombatResult both = Strike(a, t);
        Assert(both.TargetAC == plain - dex && both.TotalRoll == invisible.TotalRoll, "An invisible blinking one takes it once, with +2 once (CMB-349, CMB-372)", Text(both));

        CharacterController b = Attacker(), held = Target();
        held.ApplyCondition(CombatConditionType.Grappled, 5, "Test");
        CombatResult seen = Strike(b, held);
        Invisible(b);
        CombatResult unseen = Strike(b, held);
        Assert(seen.TargetAC == plain - dex && seen.GrappleDexDeniedToAc == dex && unseen.TargetAC == plain - dex && unseen.GrappleDexDeniedToAc == 0,
            "A target grappled by another loses it once to an invisible attacker, not twice (CMB-349)", Text(seen) + " ;; " + Text(unseen));
    }

    // ── Precision damage ────────────────────────────────────────────

    private static void TestSneakAttackGate()
    {
        CheckSneak("a stunned target in plain view", null, null, false, true);
        CheckSneak("a blinded rogue (CMB-302)", null, Blind, false, false);
        CheckSneak("Blur", c => Spell(c, SpellNames.BLUR), null, false, false);
        CheckSneak("Blur and True Seeing (PHB p.206)", c => Spell(c, SpellNames.BLUR), c => Spell(c, SpellNames.TRUE_SEEING), false, true);
        CheckSneak("Blur in fog, and True Seeing, which does not pierce fog (PHB p.296)", c => { Spell(c, SpellNames.BLUR); InFog(c, 20); },
            c => Spell(c, SpellNames.TRUE_SEEING), false, false);
        CheckSneak("an invisible target", Invisible, null, false, false);
        CheckSneak("an invisible target and See Invisibility (DR26, CMB-311)", Invisible, SeeInvisible, false, true);
        CheckSneak("Displacement", c => Spell(c, SpellNames.DISPLACEMENT), null, false, false);
        CheckSneak("Displacement and True Seeing (PHB p.223)", c => Spell(c, SpellNames.DISPLACEMENT), c => Spell(c, SpellNames.TRUE_SEEING), false, true);
        CheckSneak("a cloak of displacement", c => c.Stats.DisplacementMissChance = 20, null, false, false);
        CheckSneak("Blink", c => Spell(c, SpellNames.BLINK), null, false, false);
        CheckSneak("Blink and See Invisibility (PHB p.206)", c => Spell(c, SpellNames.BLINK), SeeInvisible, false, true);
        CheckSneak("Entropic Shield against a shot (DR40)", c => c.Stats.EntropicShieldActive = true, null, true, true);
        CheckSneak("an incorporeal body (DMG p.295)", c => c.ConfigureIncorporeal(true), c => c.GetEquippedWeapon().EnhancementBonus = 1, false, false);
    }

    private static void CheckSneak(string label, Action<CharacterController> targetHas, Action<CharacterController> rogueHas, bool ranged, bool wants)
    {
        CharacterController rogue = Attacker("Rogue"), t = Target();
        t.ApplyCondition(CombatConditionType.Stunned, 5, "Test");
        if (ranged)
            Hold(rogue, ItemID.WeaponShortbow);
        targetHas?.Invoke(t);
        rogueHas?.Invoke(rogue);
        Dice(18, 100);
        CombatResult r = Strike(rogue, t, ranged);
        Assert(r != null && r.Hit && r.SneakAttackApplied == wants, (wants ? "Sneak attack: " : "No sneak attack: ") + label, Text(r));
    }

    /// <summary>The Dexterity bonus an unseen rogue denies earns the sneak attack (CMB-167); uncanny dodge and Blind-Fight keep it.</summary>
    private static void TestSneakAttackFromHiding()
    {
        CheckHiding("an invisible rogue", Invisible, Target(), false, true);
        CheckHiding("a blinking rogue", c => Spell(c, SpellNames.BLINK), Target(), false, true);
        CheckHiding("a rogue shooting out of fog", InFog, Target(), true, true);
        CheckHiding("a rogue in plain view", null, Target(), false, false);
        CheckHiding("an invisible rogue against uncanny dodge", Invisible, Target("Barbarian", 4), false, false);
        CharacterController fighter = Target();
        BlindFight(fighter);
        CheckHiding("an invisible rogue against Blind-Fight in melee", Invisible, fighter, false, false);
        CheckHiding("an invisible rogue's shot against Blind-Fight", Invisible, fighter, true, true);
    }

    private static void CheckHiding(string label, Action<CharacterController> rogueHas, CharacterController target, bool ranged, bool wants)
    {
        CharacterController rogue = Attacker("Rogue");
        if (ranged)
            Hold(rogue, ItemID.WeaponShortbow);
        rogueHas?.Invoke(rogue);
        Dice(18, 100);
        CombatResult r = Strike(rogue, target, ranged);
        Assert(r != null && r.Hit && r.SneakAttackApplied == wants, (wants ? "Sneak attack: " : "No sneak attack: ") + label, Text(r));
    }

    private static void TestCoupDeGrace()
    {
        foreach (bool sees in new[] { false, true })
        {
            CharacterController rogue = Attacker("Rogue"), t = Target();
            t.ApplyCondition(CombatConditionType.Paralyzed, 5, "Test");
            Invisible(t);
            if (sees)
                SeeInvisible(rogue);
            SpecialAttackResult r = rogue.ExecuteSpecialAttack(SpecialAttackType.CoupDeGrace, t);
            Assert(r != null && r.Success && (r.SneakAttackDamage > 0) == sees,
                "A coup de grace on an invisible creature " + (sees ? "adds the sneak dice of a rogue that sees it" : "adds no sneak dice (DMG p.295; CMB-282)"),
                r != null ? r.Log : "no result");
        }
    }

    private static void TestFavoredEnemy()
    {
        CheckFavored("a humanoid", null, null, 2);
        CheckFavored("a blurred one: plain concealment does not matter (PHB p.47)", c => Spell(c, SpellNames.BLUR), null, 2);
        CheckFavored("an incorporeal one (DMG p.295)", c => c.ConfigureIncorporeal(true), null, 0);
        CheckFavored("an invisible one", Invisible, null, 0);
        CheckFavored("an invisible one the ranger sees (DR26)", Invisible, SeeInvisible, 2);
        CheckFavored("an invisible one, See Invisibility on a blinded ranger", Invisible, c => { SeeInvisible(c); Blind(c); }, 0);
        CheckFavored("a visible one, struck by a blinded ranger", null, Blind, 2);
    }

    private static void CheckFavored(string label, Action<CharacterController> targetHas, Action<CharacterController> rangerHas, int bonus)
    {
        CharacterController ranger = Attacker("Ranger"), t = Target();
        t.Stats.CreatureType = "Undead";
        var favored = new FavoredEnemyData();
        RangerRules.TryApplyFavoredEnemySelection(favored, 1, "Undead", null, out _);
        ranger.Stats.RangerFavoredEnemies = favored;
        targetHas?.Invoke(t);
        rangerHas?.Invoke(ranger);
        int got = RangerRules.FavoredEnemyDamageBonus(ranger, t);
        Assert(got == bonus && RangerRules.FavoredEnemySkillBonus(ranger.Stats, t.Stats, "Spot") == 2,
            $"Favored enemy damage +{bonus} against {label}; the skill bonus stays (CRE-300)", "+" + got);
    }

    // ── Deflect Arrows ──────────────────────────────────────────────

    private static void TestDeflectArrows()
    {
        CheckDeflect("an archer in plain view", null, null, true);
        CheckDeflect("a blinking archer, who is seen", c => Spell(c, SpellNames.BLINK), null, true);
        CheckDeflect("an invisible archer (CHR-212)", Invisible, null, false);
        CheckDeflect("an invisible archer she sees", Invisible, SeeInvisible, true);
        CheckDeflect("an archer in fog", InFog, null, false);
        CheckDeflect("any archer while blinded", null, Blind, false);
    }

    private static void CheckDeflect(string label, Action<CharacterController> archerHas, Action<CharacterController> monkHas, bool deflects)
    {
        CharacterController archer = Attacker(), monk = Target();
        Hold(archer, ItemID.WeaponShortbow);
        monk.Stats.Feats.Add("Deflect Arrows");
        archerHas?.Invoke(archer);
        monkHas?.Invoke(monk);
        Dice(18, 100);
        CombatResult r = Strike(archer, monk, ranged: true);
        Assert(r != null && r.ArrowDeflected == deflects && r.Hit == !deflects, $"Deflect Arrows {(deflects ? "stops" : "does not stop")} the arrow of {label}", Text(r));
    }

    /// <summary>All the arrows of an invisible archer's Manyshot fly at once: none is deflected, though the first ends the invisibility.</summary>
    private static void TestManyshotVolley()
    {
        foreach (bool invisible in new[] { true, false })
        {
            CharacterController archer = Attacker("Rogue"), monk = Target();
            ItemData bow = Hold(archer, ItemID.WeaponLongbow);
            monk.Stats.Feats.Add("Deflect Arrows");
            if (invisible)
                Invisible(archer);
            Dice(18, 100);
            var further = new List<CombatResult>();
            CombatResult first = archer.ResolveManyshotAttack(monk, false, 0, null, Shot, bow, 3, further);
            bool ok = first != null && further.Count == 2 && first.ArrowDeflected == !invisible && !further[0].ArrowDeflected && !further[1].ArrowDeflected
                      && first.SneakAttackApplied == invisible && !further[0].SneakAttackApplied && !further[1].SneakAttackApplied;
            Assert(ok, invisible ? "An invisible rogue's Manyshot: no arrow deflected, the sneak attack once, with the first" : "A visible one's: the first arrow deflected, no sneak attack",
                Text(first) + " ;; " + string.Join(" ;; ", further.ConvertAll(Text)));
        }
    }

    // ── Blind-Fight's reroll ────────────────────────────────────────

    private static void TestBlindFightReroll()
    {
        CheckReroll("a blurred target", c => Spell(c, SpellNames.BLUR), BlindFight, false, true);
        CheckReroll("a blurred target, without the feat", c => Spell(c, SpellNames.BLUR), null, false, false);
        CheckReroll("a blurred target, a shot", c => Spell(c, SpellNames.BLUR), BlindFight, true, false);
        CheckReroll("an invisible target", Invisible, BlindFight, false, true);
        CheckReroll("any target, a blinded attacker", null, c => { BlindFight(c); Blind(c); }, false, true);
        CheckReroll("a blinking target (PHB p.89)", c => Spell(c, SpellNames.BLINK), BlindFight, false, false);
        CheckReroll("an incorporeal body", c => c.ConfigureIncorporeal(true), c => { BlindFight(c); c.GetEquippedWeapon().EnhancementBonus = 1; }, false, false);
        CheckReroll("an invisible incorporeal one (DMG p.296)", c => { Invisible(c); c.ConfigureIncorporeal(true); },
            c => { BlindFight(c); c.GetEquippedWeapon().EnhancementBonus = 1; }, false, false);

        CharacterController a = Attacker(), t = Target();
        BlindFight(a);
        Spell(t, SpellNames.BLUR);
        Dice(18, 5, 20);
        CombatResult r = Strike(a, t);
        Assert(!r.Hit && r.MissedDueToConcealment && r.ConcealmentRoll == 20 && r.ConcealmentRerolledFrom == 5, "The second roll counts, a miss too, and there is no third", Text(r));
    }

    private static void CheckReroll(string label, Action<CharacterController> targetHas, Action<CharacterController> attackerHas, bool ranged, bool rerolls)
    {
        CharacterController a = Attacker(), t = Target();
        if (ranged)
            Hold(a, ItemID.WeaponShortbow);
        targetHas?.Invoke(t);
        attackerHas?.Invoke(a);
        Dice(18, 5, 100);
        CombatResult r = Strike(a, t, ranged);
        Assert(r != null && r.Hit == rerolls && r.MissedDueToConcealment == !rerolls && r.ConcealmentRerolledFrom == (rerolls ? 5 : 0) && r.ConcealmentRoll == (rerolls ? 100 : 5),
            (rerolls ? "Blind-Fight rerolls: " : "No reroll: ") + label, Text(r));
        bool touchMisses = TouchAttackRules.MissesByConcealment(a, t, ranged, out int roll, out _);
        Assert(touchMisses == !rerolls && roll == (rerolls ? 100 : 5), "and the same for a touch attack", $"misses {touchMisses}, d% {roll}");
        float share = MissChanceRoll.ExpectedMissShare(a, t, ranged, t.GetConcealmentMissChance(a, ranged), t.GetNonConcealmentMissChance(a, ranged));
        float once = t.GetMissChance(a, ranged) / 100f;
        Assert(Mathf.Approximately(share, rerolls ? once * once : once), "and the AI's estimate counts it", share.ToString());
    }

    /// <summary>Improved Precise Shot on a ray (PHB p.96; CHR-210): concealment short of total goes, the rest stays.</summary>
    private static void TestTouchMissChance()
    {
        CheckRay("Blur", c => Spell(c, SpellNames.BLUR), null, 20, 0);
        CheckRay("invisibility", Invisible, null, 50, 50);
        CheckRay("the attacker's own blindness", null, Blind, 50, 50);
        CheckRay("Entropic Shield", c => c.Stats.EntropicShieldActive = true, null, 20, 20);
        CheckRay("Blur and Entropic Shield", c => { Spell(c, SpellNames.BLUR); c.Stats.EntropicShieldActive = true; }, null, 20, 20);
    }

    private static void CheckRay(string label, Action<CharacterController> targetHas, Action<CharacterController> attackerHas, int without, int with)
    {
        CharacterController a = Attacker(), t = Target();
        targetHas?.Invoke(t);
        attackerHas?.Invoke(a);
        Dice(18, 1);
        TouchAttackRules.MissesByConcealment(a, t, true, out _, out int plain);
        a.Stats.Feats.Add("Improved Precise Shot");
        TouchAttackRules.MissesByConcealment(a, t, true, out _, out int feat);
        TouchAttackRules.MissesByConcealment(a, t, false, out _, out int melee);
        Assert(plain == without && feat == with && melee == t.GetMissChance(a), $"A ray against {label}: {without}%, with Improved Precise Shot {with}%; a melee touch is not helped",
            $"{plain}, {feat}, melee {melee}");
    }

    // ── Disarm, counter-disarm and sunder ───────────────────────────

    private static void TestDisarmAndSunder()
    {
        // A won disarm of a blurred creature lost to a d% of 5; the counter wins its rolls too and is not concealed from.
        CharacterController a = Attacker(), t = Target();
        Spell(t, SpellNames.BLUR);
        ItemData blade = t.GetEquippedWeapon();
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 100 ? 5 : ctx == "Disarm attack roll" ? 20 : ctx == "Disarm defense roll" ? 1 : natural;
        SpecialAttackResult lost = a.ExecuteSpecialAttack(SpecialAttackType.Disarm, t, EquipSlot.RightHand);
        Assert(lost != null && !lost.Success && lost.CheckTotal > lost.OpposedTotal && t.GetEquippedWeapon() == blade && lost.Log.Contains("misses due to concealment (5 ≤ 20%)"),
            "A disarm that wins the opposed rolls is lost to the miss chance (PHB p.155, p.152; CMB-382)", lost != null ? lost.Log : "no result");
        Assert(lost != null && lost.Log.Contains("Immediate counter-disarm") && a.GetEquippedWeapon() == null, "The attempt failed, so the defender tries back, and disarms", lost != null ? lost.Log : "no result");
        TakeDroppedItems(a, t);

        // The counter-disarm by a blinded defender meets its own 50%.
        CharacterController b = Attacker(), u = Target();
        Blind(u);
        int disarms = 0;
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 100 ? 5 : ctx == "Disarm attack roll" ? (disarms++ == 0 ? 1 : 20) : ctx == "Disarm defense roll" ? (disarms == 1 ? 20 : 1) : natural;
        SpecialAttackResult countered = b.ExecuteSpecialAttack(SpecialAttackType.Disarm, u, EquipSlot.RightHand);
        Assert(countered != null && !countered.Success && b.GetEquippedWeapon() != null && countered.Log.Contains("misses due to concealment (5 ≤ 50%)"),
            "A blinded creature's counter-disarm wins the rolls and is lost to its 50%", countered != null ? countered.Log : "no result");
        TakeDroppedItems(b, u);

        // A sunder of a blurred creature's sword: 5 loses it, with Blind-Fight a second roll of 100 does not.
        CharacterController c = Attacker(), v = Target();
        Spell(v, SpellNames.BLUR);
        ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 100 ? (ctx == "Blind-Fight concealment reroll" ? 100 : 5) : ctx == "Sunder attack roll" ? 20 : ctx == "Sunder defense roll" ? 1 : natural;
        SpecialAttackResult sunder = c.ExecuteSpecialAttack(SpecialAttackType.Sunder, v, sunderTargetSlot: EquipSlot.RightHand);
        Assert(sunder != null && !sunder.Success && sunder.CheckTotal > sunder.OpposedTotal && sunder.DamageDealt == 0 && sunder.Log.Contains("misses due to concealment (5 ≤ 20%)"),
            "A sunder that wins the opposed rolls is lost to the miss chance (PHB p.158, p.152)", sunder != null ? sunder.Log : "no result");
        BlindFight(c);
        SpecialAttackResult again = c.ExecuteSpecialAttack(SpecialAttackType.Sunder, v, sunderTargetSlot: EquipSlot.RightHand);
        Assert(again != null && again.Success, "Blind-Fight rerolls it, a melee attack", again != null ? again.Log : "no result");
    }

    /// <summary>A disarmed weapon lies in a square of the scene's grid: take it away again.</summary>
    private static void TakeDroppedItems(params CharacterController[] creatures)
    {
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : SquareGrid.Instance;
        foreach (CharacterController c in creatures)
        {
            SquareCell cell = grid != null ? grid.GetCell(c.GridPosition) : null;
            if (cell == null)
                continue;
            foreach (ItemData item in new List<ItemData>(cell.GroundItems))
                cell.RemoveGroundItem(item);
        }
    }

    private static void TestOdds()
    {
        CharacterController a = Attacker(), t = Target();
        ManeuverOddsEstimate disarm = ManeuverOdds.Estimate(a, t, SpecialAttackType.Disarm, 3, EquipSlot.RightHand, NoOne);
        ManeuverOddsEstimate sunder = ManeuverOdds.Estimate(a, t, SpecialAttackType.Sunder, 3, EquipSlot.RightHand, NoOne);
        Assert(disarm.NotConcealedChance == 1f && sunder.NotConcealedChance == 1f && Mathf.Approximately(disarm.SuccessChance + disarm.LostCheckChance, disarm.NotFoiledChance),
            "Against a target in plain view the odds are the opposed rolls alone");
        Spell(t, SpellNames.BLUR);
        Blind(a);
        ManeuverOddsEstimate blind = ManeuverOdds.Estimate(a, t, SpecialAttackType.Disarm, 3, EquipSlot.RightHand, NoOne);
        ManeuverOddsEstimate blindSunder = ManeuverOdds.Estimate(a, t, SpecialAttackType.Sunder, 3, EquipSlot.RightHand, NoOne);
        Assert(Mathf.Approximately(blind.SuccessChance, disarm.SuccessChance * 0.5f) && Mathf.Approximately(blindSunder.SuccessChance, sunder.SuccessChance * 0.5f)
               && Mathf.Approximately(blind.SuccessChance + blind.LostCheckChance, blind.NotFoiledChance) && Mathf.Approximately(blind.CounterChance, disarm.CounterChance),
            "A blinded attacker's disarm and sunder succeed half as often, and the lost half is open to the counter (CMB-382)",
            $"disarm {disarm.SuccessChance} -> {blind.SuccessChance}, sunder {sunder.SuccessChance} -> {blindSunder.SuccessChance}");
        BlindFight(a);
        Assert(Mathf.Approximately(ManeuverOdds.Estimate(a, t, SpecialAttackType.Disarm, 3, EquipSlot.RightHand, NoOne).NotConcealedChance, 0.75f), "With Blind-Fight three times in four");
        Blind(t);
        Assert(Mathf.Approximately(ManeuverOdds.Estimate(a, t, SpecialAttackType.Disarm, 3, EquipSlot.RightHand, NoOne).CounterChance, disarm.CounterChance * 0.5f),
            "A blinded defender's counter-disarm succeeds half as often");

        CheckCounter("Invisibility, which the disarm ends (PHB p.245)", Invisible, null, disarm.CounterChance);
        CheckCounter("Greater Invisibility, which stays", Greater, null, disarm.CounterChance * 0.5f);
        CheckCounter("both", c => { Invisible(c); Greater(c); }, null, disarm.CounterChance * 0.5f);
        CheckCounter("Invisibility and Blur, which stays", c => { Invisible(c); Spell(c, SpellNames.BLUR); }, null, disarm.CounterChance * 0.8f);
        CheckCounter("Invisibility, against a blinded defender", Invisible, Blind, disarm.CounterChance * 0.5f);
        CharacterController hidden = Attacker(), seer = Target();
        Invisible(hidden);
        Assert(hidden.GetConcealmentMissChance(seer) == 50 && hidden.InvisibilityRecords.Count == 1, "The estimate ends no invisibility and the miss chance now is still 50%");
    }

    private static void Greater(CharacterController c) => c.ApplyInvisibilityEffectData(InvisibilityEffectData.CreateGreaterInvisibility(10, c));

    /// <summary>The AI's price of a counter-disarm by a defender whose disarmer had <paramref name="disarmerHas"/> when it struck.</summary>
    private static void CheckCounter(string label, Action<CharacterController> disarmerHas, Action<CharacterController> defenderHas, float wants)
    {
        CharacterController a = Attacker(), t = Target();
        disarmerHas(a);
        defenderHas?.Invoke(t);
        float got = ManeuverOdds.Estimate(a, t, SpecialAttackType.Disarm, 3, EquipSlot.RightHand, NoOne).CounterChance;
        Assert(got > 0f && Mathf.Approximately(got, wants), "The counter-disarm's odds against a disarmer under " + label, $"{got}, wanted {wants}");
    }
}
}
