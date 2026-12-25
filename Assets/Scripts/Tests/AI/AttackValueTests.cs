#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using DND35.AI;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.AI
{
/// <summary>
/// Batch 14 step 2 (docs/designs/personalities_batch14.md, "AI/Valuation"): AttackValue, the AI's hit chance and damage
/// estimates extracted from AIProfile's private HitChance and AverageWeaponDamage and ThreatSystem's
/// EstimateAverageMeleeDamage.
/// <list type="bullet">
/// <item>Each AttackValue member equals the formula it replaced (copied here as it stood before the extraction) on a
/// grid of modifiers and ACs and on live creatures (a longsword, a longbow, a natural attack, an unarmed strike), and
/// the old members, which now delegate, give the same values (reflection, TST-006).</item>
/// <item>ExpectedRoundDamage sums the iterative steps (BAB +6: two steps), the natural attacks by count with the
/// secondary penalty, and gives 0 without a creature; a greataxe wielder adds its gore beside the weapon as a secondary
/// attack (-5, half Strength) and no claw (combat basics step 6, CMB-077; MM p.311-312).</item>
/// <item>AI-091: ExpectedHitAfterReduction takes a flat reduction off each roll of the hit's dice (1d6+3 never passes 10,
/// 1d8+3 passes it only on an 8); with a subject, each hit is taken after the subject's immunity, damage reduction and
/// resistance through TargetNumbers.HitAfterMitigation (the damage pipeline's own rules): a plain longsword keeps only its
/// rolls above DR 10/silver, a silvered one passes it, a swarm's weapon immunity leaves nothing, DR 5/- comes off each
/// roll, a claw passes DR 5/slashing and not DR 5/bludgeoning, its own damage types as on the attack path (combat basics
/// step 6, CMB-140; natural weapons still never count as magic or aligned, CMB-220);
/// TurnOptionValue.AverageHitOn and SingleAttackDamage agree; no subject or nothing that applies gives the raw value.</item>
/// </list>
/// Play mode (CharacterController.Init, TST-009).
/// </summary>
public static class AttackValueTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== ATTACK VALUE TESTS (batch 14 step 2) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();

        var made = new List<CharacterController>();
        try
        {
            TestHitChance();
            TestDamageOnCreatures(made);
            TestExpectedRoundDamage(made);
            TestDamageAfterReduction(made);
            TestDragonSingleActionValuation();
        }
        finally
        {
            foreach (CharacterController c in made)
                if (c != null)
                    Object.DestroyImmediate(c.gameObject);
        }

        Debug.Log($"====== Attack Value Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    // ── The formulas as they stood before the extraction (AIProfile and ThreatSystem at de36b83) ──

    private static float OldProfileHitChance(int attackModifier, int targetAC)
        => Mathf.Clamp((21 + attackModifier - targetAC) / 20f, 0.05f, 0.95f);

    private static float OldAoOHitChance(int attackModifier, int targetAC)
        => Mathf.Clamp((21f + attackModifier - targetAC) / 20f, 0.05f, 0.95f);

    private static float OldAverageWeaponDamage(CharacterController self, ItemData weapon, bool offHand)
    {
        self.GetScaledWeaponDamageDice(weapon, out int count, out int dice);
        float average = Mathf.Max(1, count) * (dice + 1) / 2f + self.Stats.GetWeaponDamageModifier(weapon, offHand) + weapon.BonusDamage;
        return Mathf.Max(1f, average);
    }

    private static float OldEstimateAverageMeleeDamage(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null)
            return 0f;
        ItemData weapon = attacker.GetEquippedMainWeapon();
        if (weapon != null && weapon.IsWeapon)
        {
            attacker.GetScaledWeaponDamageDice(weapon, out int count, out int dice);
            float diceAverage = count > 0 && dice > 0 ? count * (dice + 1) * 0.5f : 2.5f;
            float damageBonus = weapon.BonusDamage;
            if (weapon.WeaponCat == WeaponCategory.Melee || weapon.IsThrown)
                damageBonus += attacker.Stats.STRMod;
            return Mathf.Max(1f, diceAverage + damageBonus);
        }
        NaturalAttackDefinition natural = attacker.Stats.GetPrimaryNaturalAttack();
        if (natural != null)
        {
            attacker.Stats.GetScaledNaturalAttackDamage(natural, out int naturalCount, out int naturalDice);
            return Mathf.Max(1f, naturalCount * (naturalDice + 1) * 0.5f + attacker.Stats.GetNaturalAttackDamageBonus(natural));
        }
        var unarmed = attacker.GetUnarmedDamage();
        return Mathf.Max(1f, unarmed.damageCount * (unarmed.damageDice + 1) * 0.5f + unarmed.bonusDamage + attacker.Stats.STRMod);
    }

    // ── The delegating members, by reflection (TST-006: grep the tests before renaming them) ──

    private static readonly MethodInfo ProfileHitChance = typeof(AIProfile).GetMethod("HitChance", BindingFlags.NonPublic | BindingFlags.Static);
    private static readonly MethodInfo ProfileAverageWeaponDamage = typeof(AIProfile).GetMethod("AverageWeaponDamage", BindingFlags.NonPublic | BindingFlags.Static);
    private static readonly MethodInfo ThreatAverageMeleeDamage = typeof(ThreatSystem).GetMethod("EstimateAverageMeleeDamage", BindingFlags.NonPublic | BindingFlags.Static);

    private static void TestHitChance()
    {
        Assert(ProfileHitChance != null, "AIProfile.HitChance exists (reflection)");
        int mismatches = 0;
        string first = null;
        for (int mod = -15; mod <= 35; mod++)
        {
            for (int ac = 0; ac <= 40; ac++)
            {
                float v = AttackValue.HitChance(mod, ac);
                bool same = v == OldProfileHitChance(mod, ac) && v == OldAoOHitChance(mod, ac)
                    && (ProfileHitChance == null || v == (float)ProfileHitChance.Invoke(null, new object[] { mod, ac }));
                if (!same)
                {
                    mismatches++;
                    if (first == null)
                        first = "mod " + mod + " AC " + ac;
                }
            }
        }
        Assert(mismatches == 0, "AttackValue.HitChance equals the old profile and AoO formulas and AIProfile.HitChance (mod -15..35, AC 0..40)", first);
        Assert(AttackValue.HitChance(5, 15) == 0.55f && AttackValue.HitChance(-20, 15) == 0.05f && AttackValue.HitChance(40, 15) == 0.95f,
            "a natural 1 misses and a natural 20 hits (PHB p.134): +5 against AC 15 is 0.55, clamped to 0.05 and 0.95");
    }

    private static void Equip(CharacterController c, ItemData item)
    {
        InventoryComponent inv = c.GetComponent<InventoryComponent>();
        inv.CharacterInventory.DirectEquip(item, EquipSlot.RightHand);
        inv.CharacterInventory.RecalculateStats();
    }

    private static void TestDamageOnCreatures(List<CharacterController> made)
    {
        Assert(ProfileAverageWeaponDamage != null && ThreatAverageMeleeDamage != null,
            "AIProfile.AverageWeaponDamage and ThreatSystem.EstimateAverageMeleeDamage exist (reflection)");

        CharacterController swordsman = TestHelpers.CreateCharacter(name: "AV Swordsman", level: 4, str: 16, bab: 4);
        CharacterController archer = TestHelpers.CreateCharacter(name: "AV Archer", level: 4, str: 14, dex: 16, bab: 4);
        CharacterController beast = TestHelpers.CreateCharacter(name: "AV Beast", level: 2, str: 15, bab: 1);
        CharacterController brawler = TestHelpers.CreateCharacter(name: "AV Brawler", level: 1, str: 13, bab: 1);
        made.Add(swordsman);
        made.Add(archer);
        made.Add(beast);
        made.Add(brawler);
#pragma warning disable CS0618 // the longsword's and longbow's string ids
        ItemData sword = ItemDatabase.CloneItem(ItemIDs.LONGSWORD);
        ItemData bow = ItemDatabase.CloneItem(ItemIDs.LONGBOW);
#pragma warning restore CS0618
        Equip(swordsman, sword);
        Equip(archer, bow);
        beast.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true });

        // With the off hand empty the longsword is held in two hands: 1-1/2 x STR on the main hand (PHB p.113; R6, CMB-272,
        // combat basics step 2), +4 at STR 16 where the old formula said +3; the off-hand share is unchanged.
        float twoHands = AttackValue.AverageWeaponDamage(swordsman, sword, false);
        Assert(Mathf.Approximately(twoHands, 4.5f + 4f), "AverageWeaponDamage of a longsword in two hands adds 1-1/2 x STR (1d8 + 4 = 8.5)",
            "got " + twoHands);
        // A shield in the off hand: one-handed, so the old formula holds for both hands.
        InventoryComponent swordsmanInv = swordsman.GetComponent<InventoryComponent>();
        swordsmanInv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.ShieldLightWooden), EquipSlot.LeftHand);
        swordsmanInv.CharacterInventory.RecalculateStats();

        foreach (bool offHand in new[] { false, true })
        {
            float v = AttackValue.AverageWeaponDamage(swordsman, sword, offHand);
            float old = OldAverageWeaponDamage(swordsman, sword, offHand);
            float viaProfile = ProfileAverageWeaponDamage != null
                ? (float)ProfileAverageWeaponDamage.Invoke(null, new object[] { swordsman, sword, offHand }) : float.NaN;
            Assert(v == old && v == viaProfile, "AverageWeaponDamage of a longsword (" + (offHand ? "off" : "main") + " hand) equals the old formula and AIProfile's",
                v + " old " + old + " profile " + viaProfile);
        }

        foreach (CharacterController c in new[] { swordsman, archer, beast, brawler })
        {
            float v = AttackValue.AverageMeleeDamage(c);
            float old = OldEstimateAverageMeleeDamage(c);
            float viaThreat = ThreatAverageMeleeDamage != null ? (float)ThreatAverageMeleeDamage.Invoke(null, new object[] { c }) : float.NaN;
            Assert(v == old && v == viaThreat && v >= 1f, "AverageMeleeDamage of " + c.Stats.CharacterName + " equals the old formula and ThreatSystem's",
                v + " old " + old + " threat " + viaThreat);
        }
        Assert(sword != null && AttackValue.AverageMeleeDamage(swordsman) == 4.5f + swordsman.Stats.STRMod + sword.BonusDamage,
            "a Medium longsword's hit averages 4.5 (1d8) plus Strength (PHB p.116)", AttackValue.AverageMeleeDamage(swordsman).ToString());
        Assert(AttackValue.AverageMeleeDamage(null) == 0f, "no creature has no damage");
    }

    private static void TestDamageAfterReduction(List<CharacterController> made)
    {
        // The pure per-roll reduction (MM p.307, p.314: each hit is cut, to a minimum of 0; PHB p.134: a hit deals at least 1).
        Assert(AttackValue.ExpectedHitAfterReduction(1, 6, 3, 10) == 0f && AttackValue.ExpectedHitAfterReduction(1, 8, 3, 10) == 0.125f
               && Mathf.Approximately(AttackValue.ExpectedHitAfterReduction(2, 6, 3, 10), 35f / 36f)
               && Mathf.Approximately(AttackValue.ExpectedHitAfterReduction(1, 8, 3, 5), 21f / 8f)
               && AttackValue.ExpectedHitAfterReduction(1, 8, 3, 0) == AttackValue.AverageOfDice(1, 8, 3)
               && AttackValue.ExpectedHitAfterReduction(1, 4, -3, 1) == 0f && AttackValue.AverageOfDice(1, 4, -3) == 1f,
            "AI-091: the reduction comes off each roll: 1d6+3 never passes 10, 1d8+3 passes it by 1 on an 8, 2d6+3 by 35/36 on average, 1d8+3 keeps 21/8 through 5");

        CharacterController fighter = TestHelpers.CreateCharacter(name: "AV DR Fighter", level: 6, str: 16, bab: 6);
        CharacterController beast = TestHelpers.CreateCharacter(name: "AV DR Clawer", level: 2, str: 14, bab: 2);
        CharacterController wolf = TestHelpers.CreateCharacter(name: "AV DR Werewolf", level: 3, str: 15, bab: 2);
        CharacterController plain = TestHelpers.CreateCharacter(name: "AV DR None", level: 3, str: 15, bab: 2);
        CharacterController swarm = TestHelpers.CreateCharacter(name: "AV DR Swarm", level: 3, str: 15, bab: 2);
        made.Add(fighter);
        made.Add(beast);
        made.Add(wolf);
        made.Add(plain);
        made.Add(swarm);
#pragma warning disable CS0618 // the longsword's string id
        ItemData sword = ItemDatabase.CloneItem(ItemIDs.LONGSWORD);
#pragma warning restore CS0618
        Equip(fighter, sword);
        beast.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = true });
        wolf.Stats.AddDamageReduction(10, DamageBypassTag.Silver);
        swarm.Stats.Immunities.immuneToWeaponDamage = true;

        const int ac = 16;
        float raw = AttackValue.ExpectedRoundDamage(fighter, ac);
        float rawHit = AttackValue.AverageMeleeDamage(fighter);
        Assert(AttackValue.MainHitDice(fighter, out int count, out int sides, out int bonus) && count == 1 && sides == 8
               && bonus == fighter.Stats.STRMod + sword.BonusDamage && AttackValue.AverageOfDice(count, sides, bonus) == rawHit,
            "AI-091: MainHitDice gives the longsword's 1d8 plus Strength, whose average is AverageMeleeDamage", count + "d" + sides + "+" + bonus);
        Assert(raw > 0f && AttackValue.ExpectedRoundDamage(fighter, ac, plain) == raw && AttackValue.ExpectedRoundDamage(fighter, ac, null) == raw
               && TurnOptionValue.AverageHitOn(null, fighter, plain) == rawHit,
            "AI-091: a subject without immunity, damage reduction or resistance leaves the round and the hit unchanged", raw + " / " + rawHit);

        int melee = fighter.Stats.GetMeleeAttackBonus();
        float steps = AttackValue.HitChance(melee, ac) + AttackValue.HitChance(melee - 5, ac);
        float straddle = AttackValue.ExpectedHitAfterReduction(1, 8, bonus, 10);
        Assert(Mathf.Approximately(TurnOptionValue.AverageHitOn(null, fighter, wolf), straddle)
               && Mathf.Approximately(AttackValue.ExpectedRoundDamage(fighter, ac, wolf), steps * straddle)
               && Mathf.Approximately(TurnOptionValue.SingleAttackDamage(null, fighter, ac, subject: wolf), AttackValue.HitChance(melee, ac) * straddle),
            "AI-091: a plain longsword on DR 10/silver keeps only the rolls above 10 (MM p.307, DMG p.291)", "hit " + TurnOptionValue.AverageHitOn(null, fighter, wolf));
        sword.IsSilvered = true;
        Assert(AttackValue.ExpectedRoundDamage(fighter, ac, wolf) == raw && TurnOptionValue.AverageHitOn(null, fighter, wolf) == rawHit,
            "AI-091: a silvered longsword passes DR 10/silver: the raw round");
        sword.IsSilvered = false;

        Assert(AttackValue.ExpectedRoundDamage(fighter, ac, swarm) == 0f && TurnOptionValue.AverageHitOn(null, fighter, swarm) == 0f,
            "AI-091: a swarm's weapon immunity leaves a longsword nothing (MM p.315-316)");

        wolf.Stats.RemoveDamageReduction(10, DamageBypassTag.Silver);
        wolf.Stats.AddDamageReduction(5, DamageBypassTag.None);
        float perHit = AttackValue.ExpectedHitAfterReduction(1, 8, bonus, 5);
        float expected = steps * perHit;
        Assert(Mathf.Approximately(AttackValue.ExpectedRoundDamage(fighter, ac, wolf), expected)
               && Mathf.Approximately(TurnOptionValue.AverageHitOn(null, fighter, wolf), perHit) && perHit > rawHit - 5f,
            "AI-091: DR 5/- comes off each roll of each iterative hit (more than the average less 5)",
            "got " + AttackValue.ExpectedRoundDamage(fighter, ac, wolf) + " expected " + expected);
        wolf.Stats.RemoveDamageReduction(5, DamageBypassTag.None);

        // CMB-140 (combat basics step 6): a natural attack deals its own damage types, as the attack path's packet does
        // (MM p.312: a claw is piercing and slashing): it gets past DR 5/slashing and not DR 5/bludgeoning. Natural weapons
        // still never count as magic or aligned (CMB-220).
        float clawRaw = AttackValue.ExpectedRoundDamage(beast, ac);
        wolf.Stats.AddDamageReduction(5, DamageBypassTag.Slashing);
        Assert(clawRaw > 0f && AttackValue.ExpectedRoundDamage(beast, ac, wolf) == clawRaw,
            "CMB-140: a claw passes DR 5/slashing (MM p.312: piercing and slashing)", clawRaw + " / " + AttackValue.ExpectedRoundDamage(beast, ac, wolf));
        wolf.Stats.RemoveDamageReduction(5, DamageBypassTag.Slashing);
        wolf.Stats.AddDamageReduction(5, DamageBypassTag.Bludgeoning);
        float clawOnBludgeoning = AttackValue.ExpectedRoundDamage(beast, ac, wolf);
        Assert(clawRaw > 0f && clawOnBludgeoning < clawRaw,
            "CMB-140: a claw does not pass DR 5/bludgeoning (it is no longer the old bludgeoning fallback)", clawRaw + " / " + clawOnBludgeoning);
        DamagePacket clawPacket = beast.BuildWeaponHitPacket(null, false, false, 5, "Claw",
            beast.Stats.GetPrimaryNaturalAttack().GetPhysicalDamageTypes());
        DamagePacket unarmedPacket = beast.BuildWeaponHitPacket(null, false, false, 5, "unarmed strike");
        Assert(clawPacket.Types.Contains(DamageType.Piercing) && clawPacket.Types.Contains(DamageType.Slashing)
               && !clawPacket.Types.Contains(DamageType.Bludgeoning)
               && (clawPacket.AttackTags & DamageBypassTag.Bludgeoning) == 0
               && unarmedPacket.Types.Count == 1 && unarmedPacket.Types.Contains(DamageType.Bludgeoning),
            "CMB-140: the hit packet of a claw is piercing and slashing; an unarmed strike's stays bludgeoning (PHB p.121)");
        wolf.Stats.RemoveDamageReduction(5, DamageBypassTag.Bludgeoning);
    }

    private static void TestExpectedRoundDamage(List<CharacterController> made)
    {
        CharacterController fighter = TestHelpers.CreateCharacter(name: "AV Fighter6", level: 6, str: 16, bab: 6);
        CharacterController beast = TestHelpers.CreateCharacter(name: "AV Clawer", level: 2, str: 14, bab: 2);
        made.Add(fighter);
        made.Add(beast);
#pragma warning disable CS0618 // the longsword's string id
        Equip(fighter, ItemDatabase.CloneItem(ItemIDs.LONGSWORD));
#pragma warning restore CS0618
        beast.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = true });
        beast.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = false });

        const int ac = 16;
        int bab = fighter.Stats.BaseAttackBonus;
        int melee = fighter.Stats.GetMeleeAttackBonus();
        float perHit = AttackValue.AverageMeleeDamage(fighter);
        float expected = AttackValue.HitChance(melee, ac) * perHit + (bab >= 6 ? AttackValue.HitChance(melee - 5, ac) * perHit : 0f);
        float got = AttackValue.ExpectedRoundDamage(fighter, ac);
        Assert(bab >= 6 && Mathf.Approximately(got, expected), "a BAB +6 swordsman's round is two iterative steps (+6/+1, PHB p.143) times the hit's average",
            "bab " + bab + " got " + got + " expected " + expected);

        int beastMelee = beast.Stats.GetMeleeAttackBonus();
        List<NaturalAttackDefinition> naturals = beast.Stats.GetValidNaturalAttacks();
        float natExpected = 0f;
        foreach (NaturalAttackDefinition a in naturals)
            natExpected += Mathf.Max(1, a.Count) * AttackValue.HitChance(beastMelee + (a.IsPrimary ? 0 : -5), ac) * AttackValue.AverageNaturalDamage(beast.Stats, a);
        float natGot = AttackValue.ExpectedRoundDamage(beast, ac);
        Assert(naturals.Count == 2 && Mathf.Approximately(natGot, natExpected),
            "a claw/claw/bite round counts each claw and the secondary bite at -5 (MM p.312)", "got " + natGot + " expected " + natExpected);
        Assert(AttackValue.ExpectedRoundDamage(null, ac) == 0f, "no creature deals no damage");

        // CMB-077 (combat basics step 6): a greataxe wielder with a gore adds it to the round as a secondary attack at -5
        // with half Strength (MM p.311-312: the minotaur's greataxe +9/+4 and gore +4); a claw needs a hand the two-handed
        // greataxe leaves none of, so it adds nothing.
        CharacterController horned = TestHelpers.CreateCharacter(name: "AV Horned", level: 6, str: 18, bab: 6);
        made.Add(horned);
#pragma warning disable CS0618 // the greataxe's string id
        Equip(horned, ItemDatabase.CloneItem(ItemIDs.GREATAXE));
#pragma warning restore CS0618
        float axeOnly = AttackValue.ExpectedRoundDamage(horned, ac);
        horned.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = true,
            BonusDamageSource = DamageBonusSource.Strength });
        float withClaws = AttackValue.ExpectedRoundDamage(horned, ac);
        horned.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Gore", DamageDice = 8, DamageCount = 1, Count = 1, IsPrimary = true,
            BonusDamageSource = DamageBonusSource.Strength });
        float withGore = AttackValue.ExpectedRoundDamage(horned, ac);
        int hornedMelee = horned.Stats.GetMeleeAttackBonus();
        float goreHit = AttackValue.HitChance(hornedMelee - 5, ac) * AttackValue.AverageOfDice(1, 8, horned.Stats.STRMod / 2);
        List<int> beside = horned.GetNaturalAttackIndicesBesideWeapon();
        Assert(Mathf.Approximately(withClaws, axeOnly) && Mathf.Approximately(withGore, axeOnly + goreHit) && beside.Count == 1,
            "CMB-077: the round adds the gore beside the greataxe (-5, half STR) and no claw (both hands on the greataxe)",
            "axe " + axeOnly + " claws " + withClaws + " gore " + withGore + " expected " + (axeOnly + goreHit) + " beside " + beside.Count);
        Assert(AttackValue.ExpectedRoundDamage(fighter, 40) < AttackValue.ExpectedRoundDamage(fighter, 10),
            "a higher AC lowers the expected damage");
    }

    /// <summary>
    /// AI-102 (batch 15 follow-up, a regression of step 14): the dragon's breath and melee values for a creature limited
    /// to a single action (ActionEconomy.SingleActionOnly; Stats.IsSingleActionsOnly here). A Large breather at (14,4)
    /// with a 40-ft cone, Hero at (9,4) inside its cone, and two fighters at (14,15) and (15,15) beyond it, whom a move of
    /// about six squares south brings into one cone: the best breath plan (BreathValue.FindBestPosition) needs
    /// that move. A single-action dragon cannot move and still breathe (MM p.69: a standard action), so its breath is
    /// valued at the best aim from where it stands (BreathValue.FindBestStandStill, the aim the routine fires), not at
    /// the moved plan's aim fired from its square (worth 0); with both actions the moved plan stays. Its melee on a foe it
    /// does not threaten is only the partial charge the charge core allows (PHB p.154: a creature that can take only a
    /// standard action may charge up to its speed; GameManager.CanChargeTarget), never a move and an attack; fatigued (no
    /// charge) it is worth only the foes it threatens. BreathValue.ModeThisTurn (was AIService.DragonBreathValueThisTurn) and AttackValueThisTurn. Play
    /// mode only (the scene grid and CharacterController.Init); skipped in edit mode.
    /// </summary>
    private static void TestDragonSingleActionValuation()
    {
        GameManager gm = GameManager.Instance;
        if (!Application.isPlaying || gm == null || gm.Grid == null)
        {
            Debug.Log("  [SKIP] AI-102 dragon valuation: needs Play mode (GameManager and grid)");
            return;
        }

        var made = new List<CharacterController>();
        DND35.AI.Profiles.DragonAIProfile profile = null;
        try
        {
            CharacterController dragon = MakeActor(gm, made, "AI102 Slow Dragon", CharacterTeam.Enemy, new Vector2Int(14, 4), SizeCategory.Large);
            // Armed (a longsword): an empty-handed creature threatens nothing and charges no one (PHB p.139; combat basics step 8).
            Tests.Utilities.TestHelpers.Arm(dragon);
            dragon.ConfigureBreathWeapon(new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Cone, RangeFeet = 40, DamageCount = 6, DamageDice = 10,
                DamageType = global::DamageType.Fire, SaveDC = 17, SaveType = SavingThrowType.Reflex
            });
            CharacterController hero = MakeActor(gm, made, "AI102 Hero", CharacterTeam.Player, new Vector2Int(9, 4), SizeCategory.Medium);
            CharacterController far1 = MakeActor(gm, made, "AI102 Far1", CharacterTeam.Player, new Vector2Int(14, 15), SizeCategory.Medium);
            CharacterController far2 = MakeActor(gm, made, "AI102 Far2", CharacterTeam.Player, new Vector2Int(15, 15), SizeCategory.Medium);
            var all = new List<CharacterController> { dragon, hero, far1, far2 };
            profile = DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.DragonAIProfile>();

            bool placed = dragon.GridPosition == new Vector2Int(14, 4) && hero.GridPosition == new Vector2Int(9, 4)
                && far1.GridPosition == new Vector2Int(14, 15) && far2.GridPosition == new Vector2Int(15, 15)
                && dragon.GetVisualSquaresOccupied() == 2;
            Assert(placed, "AI-102 setup: the Large dragon at (14,4), Hero at (9,4), the two far fighters at (14,15) and (15,15)");
            if (!placed)
                return;

            SetSingleAction(dragon, true);
            Assert(dragon.Actions.SingleActionOnly && !AIService.CanMoveBeforeBreath(gm, dragon),
                "AI-102: a single-action dragon cannot move and still breathe");

            DND35.AI.Valuation.BreathPlan? moved = DND35.AI.Valuation.BreathValue.FindBestPosition(dragon, 0, profile.BreathThresholds, all, gm);
            Assert(moved.HasValue && moved.Value.RequiresMove && moved.Value.EnemyHits == 2 && moved.Value.AimTarget != hero,
                "AI-102 setup: the best breath plan moves to catch the two far fighters",
                moved.HasValue ? $"(move={moved.Value.RequiresMove}, hits={moved.Value.EnemyHits}, aim={moved.Value.AimTarget?.Stats?.CharacterName})" : "(none)");
            if (moved.HasValue)
                Assert(DND35.AI.Valuation.BreathValue.ExpectedValue(dragon, 0, dragon.GridPosition, moved.Value.AimTarget, all, gm) == 0f,
                    "AI-102: the moved plan's aim fired from where it stands reaches no foe (the old value, 0)");

            float breath = DND35.AI.Valuation.BreathValue.ModeThisTurn(gm, dragon, 0, profile.BreathThresholds, all, out DND35.AI.Valuation.BreathPlan? plan);
            float standStill = DND35.AI.Valuation.BreathValue.ExpectedValue(dragon, 0, dragon.GridPosition, hero, all, gm);
            Assert(plan.HasValue && !plan.Value.RequiresMove && plan.Value.Position == dragon.GridPosition && plan.Value.AimTarget == hero && plan.Value.EnemyHits == 1,
                "AI-102: a single-action dragon's breath plan is the stand-still aim at Hero",
                plan.HasValue ? $"(move={plan.Value.RequiresMove}, at {plan.Value.Position}, aim={plan.Value.AimTarget?.Stats?.CharacterName}, hits={plan.Value.EnemyHits})" : "(none)");
            Assert(breath > 0f && Mathf.Approximately(breath, standStill),
                "AI-102: its breath is worth the stand-still breath on Hero", $"(value {breath}, stand-still {standStill})");
            Assert(DND35.AI.Valuation.BreathValue.FindBestStandStill(dragon, 0, profile.BreathThresholds, all, gm)?.AimTarget == hero,
                "AI-102: the breath it fires from where it stands is aimed where it was valued (Hero)");

            float melee = AIService.AttackValueThisTurn(gm, dragon, all, out string why, out CharacterController foe, out bool partialCharge);
            bool canCharge = gm.CanChargeTarget(dragon, hero, logFailures: false);
            Assert(canCharge, "AI-102 setup: the single-action dragon may make a partial charge on Hero (PHB p.154)");
            int heroAc = DND35.AI.Valuation.TargetNumbers.ArmorClassOf(null, hero);
            Assert(partialCharge && foe == hero && why.StartsWith("partial charge")
                && Mathf.Approximately(melee, DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(dragon, heroAc - 2, hero)),
                "AI-102: a single-action creature's melee on a foe it does not threaten is the partial charge (one attack at +2)", $"({why}: {melee})");
            Assert(AIService.ChooseBreathOption(0f, breath, melee) == AIService.BreathOption.Breath,
                "AI-102: the single-action dragon breathes from where it stands rather than charge", $"(breath {breath}, melee {melee})");

            dragon.Stats.IsFatigued = true;
            float noCharge = AIService.AttackValueThisTurn(gm, dragon, all, out string whyFatigued, out _, out bool chargeFatigued);
            Assert(!gm.CanChargeTarget(dragon, hero, logFailures: false) && noCharge == 0f && !chargeFatigued && !whyFatigued.Contains("move and attack"),
                "AI-102: a fatigued single-action creature (no charge) threatening no foe has no melee value, never a move and attack", $"({whyFatigued}: {noCharge})");
            dragon.Stats.IsFatigued = false;

            SetSingleAction(dragon, false);
            Assert(AIService.CanMoveBeforeBreath(gm, dragon), "AI-102 control: with both actions the dragon can move and still breathe");
            float movedValue = DND35.AI.Valuation.BreathValue.ModeThisTurn(gm, dragon, 0, profile.BreathThresholds, all, out DND35.AI.Valuation.BreathPlan? movedPlan);
            Assert(movedPlan.HasValue && movedPlan.Value.RequiresMove && movedPlan.Value.EnemyHits == 2
                && Mathf.Approximately(movedValue, DND35.AI.Valuation.BreathValue.ExpectedValue(dragon, 0, movedPlan.Value.Position, movedPlan.Value.AimTarget, all, gm))
                && movedValue > breath,
                "AI-102 control: with both actions the moved plan is valued from its square (two foes, more than the stand-still breath)", $"({movedValue} against {breath})");
            AIService.AttackValueThisTurn(gm, dragon, all, out string whyBoth, out _, out bool chargeBoth);
            Assert(!chargeBoth && whyBoth.StartsWith("move and attack"),
                "AI-102 control: with both actions a foe one move away is a move and an attack", $"({whyBoth})");

            SetSingleAction(dragon, true);
            hero.MoveToCell(gm.Grid.GetCell(new Vector2Int(13, 4)), markAsMoved: false);
            float adjacent = AIService.AttackValueThisTurn(gm, dragon, all, out string whyAdjacent, out CharacterController adjacentFoe, out bool chargeAdjacent);
            Assert(hero.GridPosition == new Vector2Int(13, 4) && !chargeAdjacent && adjacentFoe == hero && whyAdjacent.StartsWith("one attack")
                && Mathf.Approximately(adjacent, DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(dragon, heroAc, hero)),
                "AI-102: a single-action creature's melee on a foe it threatens is one attack from where it stands", $"({whyAdjacent}: {adjacent})");

            // AI-102 review: a foe it could partial-charge does not outrank the foe it threatens (the charge away would
            // provoke and cost it 2 AC, neither counted), even at the same AC, where the charge's +2 alone would win.
            far1.MoveToCell(gm.Grid.GetCell(new Vector2Int(14, 9)), markAsMoved: false);
            bool chargeable = far1.GridPosition == new Vector2Int(14, 9) && gm.CanChargeTarget(dragon, far1, logFailures: false)
                && !AiAttackGuard.Passes(dragon, far1, allowThrow: false)
                && DND35.AI.Valuation.TargetNumbers.ArmorClassOf(null, far1) == heroAc;
            Assert(chargeable, "AI-102 setup: a second foe of Hero's AC within partial-charge range, not threatened");
            float threatenedFirst = AIService.AttackValueThisTurn(gm, dragon, all, out string whyBoth2, out CharacterController foeBoth2, out bool chargeBoth2);
            Assert(!chargeBoth2 && foeBoth2 == hero && whyBoth2.StartsWith("one attack") && Mathf.Approximately(threatenedFirst, adjacent),
                "AI-102: a single-action creature that threatens a foe values one attack on it, not a partial charge on another", $"({whyBoth2}: {threatenedFirst})");
        }
        catch (System.Exception ex)
        {
            Assert(false, "AI-102 dragon valuation threw", ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] == null)
                    continue;
                gm.Grid.ClearCreatureOccupancy(made[i]);
                Object.DestroyImmediate(made[i].gameObject);
            }
            if (profile != null)
                Object.DestroyImmediate(profile);
        }
    }

    private static CharacterController MakeActor(GameManager gm, List<CharacterController> made, string name, CharacterTeam team, Vector2Int anchor, SizeCategory size)
    {
        CharacterController actor = Tests.Utilities.TestHelpers.CreateWarrior(name, 5);
        made.Add(actor);
        actor.ConfigureTeamControl(team, false);
        actor.Stats.SetBaseSizeCategory(size);
        actor.Stats.AdjustMaxHP(200);
        actor.Stats.CurrentHP += 200;
        SquareCell cell = gm.Grid.GetCell(anchor);
        if (cell != null)
            actor.MoveToCell(cell, markAsMoved: false);
        actor.Actions.Reset();
        return actor;
    }

    private static void SetSingleAction(CharacterController actor, bool on)
    {
        actor.Stats.IsSingleActionsOnly = on;
        actor.Actions.Reset();
        actor.RefreshActionLimits();
    }
}
}
#endif
