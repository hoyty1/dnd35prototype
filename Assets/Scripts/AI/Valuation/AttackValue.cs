using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The AI's estimates of what an attack is worth (batch 14 step 2, docs/designs/personalities_batch14.md, "AI/Valuation"):
    /// the hit chance of a d20 roll against an AC and the average damage of one hit. They are estimates for choosing, never
    /// a rule: the attack code rolls the real attack. Extracted from AIProfile's private HitChance and AverageWeaponDamage
    /// and ThreatSystem's EstimateAverageMeleeDamage, which now delegate here with the same formulas (AttackValueTests pin
    /// them). Batch 22's evaluator reuses them. What an attacker swings, and how well, is read from its numbers as the
    /// optional last parameter, the observer, knows them (KnowledgeService.Numbers; batch 17 step 13b, AI-092): AI code
    /// names its deciding creature, and without an observer they are the true numbers, for rules and tests.
    /// </summary>
    public static class AttackValue
    {
        /// <summary>
        /// The chance that d20 + <paramref name="attackModifier"/> hits <paramref name="targetAC"/>: a natural 1 always
        /// misses and a natural 20 always hits (PHB p.134), so it stays within 0.05 and 0.95. Criticals are not counted.
        /// </summary>
        public static float HitChance(int attackModifier, int targetAC)
            => Mathf.Clamp((21 + attackModifier - targetAC) / 20f, 0.05f, 0.95f);

        /// <summary>
        /// The average damage of one hit with <paramref name="weapon"/>: its dice at the wielder's size, the wielder's
        /// Strength share for that hand (the attack path's own share, CharacterController.WeaponStrengthDamageShare: 1-1/2
        /// times for a one-handed melee weapon held with the off hand empty, PHB p.113; CMB-272; not in a two-weapon turn,
        /// <paramref name="twoWeaponTurn"/>, PHB p.160, CMB-312), and the weapon's flat bonus; at least 1 (PHB p.134). An AI
        /// estimate.
        /// </summary>
        public static float AverageWeaponDamage(CharacterController self, ItemData weapon, bool offHand, bool twoWeaponTurn = false)
        {
            self.GetScaledWeaponDamageDice(weapon, out int count, out int dice);
            bool ranged = weapon.WeaponCat == WeaponCategory.Ranged;
            float average = Mathf.Max(1, count) * (dice + 1) / 2f + self.WeaponStrengthDamageShare(weapon, ranged, offHand, out _, twoWeaponTurn) + weapon.BonusDamage;
            return Mathf.Max(1f, average);
        }

        /// <summary>
        /// The average damage of one hit of <paramref name="attacker"/>'s main attack: its main-hand weapon (dice at its
        /// size, DMG Tables 2-2 and 2-3; the Strength modifier for a melee or thrown weapon), else its primary natural
        /// attack (size-scaled, with its own Strength multiple), else its unarmed strike; at least 1. 0 without a creature.
        /// The dice and bonus are <see cref="MainHitDice"/>'s, averaged by <see cref="AverageOfDice"/>.
        /// </summary>
        public static float AverageMeleeDamage(CharacterController attacker, CharacterController observer = null)
            => MainHitDice(attacker, out int count, out int sides, out int bonus, observer) ? AverageOfDice(count, sides, bonus) : 0f;

        /// <summary>The average damage of one hit with <paramref name="natural"/> (size-scaled dice and its Strength share); at least 1.</summary>
        public static float AverageNaturalDamage(CharacterStats stats, NaturalAttackDefinition natural)
        {
            NaturalHitDice(stats, natural, out int count, out int sides, out int bonus);
            return AverageOfDice(count, sides, bonus);
        }

        /// <summary>
        /// The dice and flat bonus of one hit of <paramref name="attacker"/>'s main attack, the terms
        /// <see cref="AverageMeleeDamage"/> averages: its main-hand weapon's dice at its size (1d4 when it has none) plus
        /// the weapon's bonus and, for a melee or thrown weapon, the Strength modifier; else its primary natural attack
        /// (<see cref="NaturalHitDice"/>); else its unarmed strike plus the Strength modifier. False without a creature.
        /// An AI estimate: no criticals, no feats (Power Attack, Weapon Specialization) and no 1-1/2 times Strength for a
        /// two-handed weapon (AI-094).
        /// </summary>
        public static bool MainHitDice(CharacterController attacker, out int count, out int sides, out int bonus, CharacterController observer = null)
            => KnowledgeService.Numbers(observer, attacker).MainHitDice(out count, out sides, out bonus);

        /// <summary>The dice (size-scaled) and flat bonus (its Strength share) of one hit with <paramref name="natural"/>.</summary>
        public static void NaturalHitDice(CharacterStats stats, NaturalAttackDefinition natural, out int count, out int sides, out int bonus)
        {
            stats.GetScaledNaturalAttackDamage(natural, out count, out sides);
            bonus = stats.GetNaturalAttackDamageBonus(natural);
        }

        /// <summary>The average of <paramref name="count"/>d<paramref name="sides"/> + <paramref name="bonus"/>, at least 1 (PHB p.134).</summary>
        public static float AverageOfDice(int count, int sides, int bonus)
            => Mathf.Max(1f, count * (sides + 1) * 0.5f + bonus);

        /// <summary>
        /// The expected damage of one hit of <paramref name="count"/>d<paramref name="sides"/> + <paramref name="bonus"/>
        /// (at least 1, PHB p.134) after a flat <paramref name="reduction"/> taken off each hit to a minimum of 0 (damage
        /// reduction and resistance cut each hit, not the average: MM p.307, p.314; AI-091): the mean of
        /// max(0, max(1, roll + bonus) - reduction) over the dice's distribution, so a foe whose larger rolls get past the
        /// reduction still counts them. <see cref="AverageOfDice"/> when <paramref name="reduction"/> is 0 or less. No
        /// criticals. Pure.
        /// </summary>
        public static float ExpectedHitAfterReduction(int count, int sides, int bonus, int reduction)
        {
            if (reduction <= 0)
                return AverageOfDice(count, sides, bonus);
            if (count <= 0 || sides <= 0)
                return Mathf.Max(0f, Mathf.Max(1, bonus) - reduction);
            count = Mathf.Min(count, 40);

            // The distribution of the dice's sum by convolution; index j is the sum minus count.
            double[] ways = { 1.0 };
            for (int d = 0; d < count; d++)
            {
                var next = new double[ways.Length + sides - 1];
                for (int j = 0; j < ways.Length; j++)
                {
                    double share = ways[j] / sides;
                    for (int f = 0; f < sides; f++)
                        next[j + f] += share;
                }
                ways = next;
            }

            double expected = 0.0;
            for (int j = 0; j < ways.Length; j++)
            {
                int damage = Mathf.Max(1, count + j + bonus);
                if (damage > reduction)
                    expected += ways[j] * (damage - reduction);
            }
            return (float)expected;
        }

        /// <summary>
        /// The expected damage of <paramref name="attacker"/>'s single attack against <paramref name="targetAC"/> (the attack
        /// action after a move, PHB p.139; batch 15 step 14, the dragon's comparison): with a weapon in the main hand, one
        /// attack at its full melee or ranged estimate; otherwise its best natural attack at the full melee estimate (a
        /// creature with one attack uses its primary attack at its full bonus, MM p.312); otherwise its unarmed strike. As
        /// <see cref="ExpectedRoundDamage"/>: no criticals, riders or feats, each hit after <paramref name="subject"/>'s
        /// mitigation when given, the attacker's numbers as <paramref name="observer"/> knows them (null: the truth).
        /// </summary>
        public static float ExpectedSingleAttackDamage(CharacterController attacker, int targetAC, CharacterController subject = null, CharacterController observer = null)
        {
            if (attacker == null || attacker.Stats == null)
                return 0f;
            SubjectNumbers st = KnowledgeService.Numbers(observer, attacker);
            ItemData weapon = st.MainWeapon;
            if (weapon == null || !weapon.IsWeapon)
            {
                List<NaturalAttackDefinition> naturals = st.NaturalAttacks;
                if (naturals.Count > 0)
                {
                    float hit = HitChance(st.MeleeAttackBonus, targetAC);
                    float best = 0f;
                    for (int i = 0; i < naturals.Count; i++)
                    {
                        st.NaturalHitDice(naturals[i], out int count, out int sides, out int damageBonus);
                        best = Mathf.Max(best, hit * TargetNumbers.HitAfterMitigation(observer, attacker, subject, count, sides, damageBonus, null, isRangedAttack: false, naturals[i]));
                    }
                    return best;
                }
            }
            bool ranged = weapon != null && weapon.IsWeapon && weapon.IsRangedWeapon;
            int bonus = ranged ? st.RangedAttackBonus : st.MeleeAttackBonus;
            st.MainHitDice(out int hitCount, out int hitSides, out int hitBonus);
            return HitChance(bonus, targetAC) * TargetNumbers.HitAfterMitigation(observer, attacker, subject, hitCount, hitSides, hitBonus,
                weapon != null && weapon.IsWeapon ? weapon : null, ranged);
        }

        /// <summary>
        /// The expected damage of <paramref name="attacker"/>'s full attack against <paramref name="targetAC"/> (an AI
        /// estimate of how dangerous it is for a round; no criticals, riders or feats):
        /// <list type="bullet">
        /// <item>with a weapon in the main hand, its iterative steps (CharacterCombatStats.GetBaseAttackLadder) at the
        /// creature's melee or ranged attack estimate (CharacterStats.GetMeleeAttackBonus, GetRangedAttackBonus), each
        /// hit worth <see cref="AverageMeleeDamage"/>, and with a melee weapon the natural attacks it leaves free
        /// (<see cref="ExpectedNaturalAttacksBesideWeapon"/>: secondary attacks, MM p.311; combat basics step 6, CMB-077);</item>
        /// <item>otherwise its natural attacks, each repeated by its count, at the melee estimate plus the secondary
        /// attack penalty (MM p.312), each hit worth its own average against its own damage types (CMB-140);</item>
        /// <item>otherwise its unarmed strike on the iterative steps.</item>
        /// </list>
        /// With <paramref name="subject"/>, each hit is taken after the subject's immunity, resistance and damage reduction
        /// against that attack, roll by roll (TargetNumbers.HitAfterMitigation, AI-091); without one, the raw average as before. The attacker's
        /// numbers are the ones <paramref name="observer"/> knows (AI-092; null: the truth).
        /// </summary>
        public static float ExpectedRoundDamage(CharacterController attacker, int targetAC, CharacterController subject = null, CharacterController observer = null)
        {
            if (attacker == null || attacker.Stats == null)
                return 0f;
            SubjectNumbers st = KnowledgeService.Numbers(observer, attacker);
            int bab = st.BaseAttackBonus;

            ItemData weapon = st.MainWeapon;
            if (weapon == null || !weapon.IsWeapon)
            {
                List<NaturalAttackDefinition> naturals = st.NaturalAttacks;
                if (naturals.Count > 0)
                {
                    int melee = st.MeleeAttackBonus;
                    float natTotal = 0f;
                    for (int i = 0; i < naturals.Count; i++)
                    {
                        NaturalAttackDefinition a = naturals[i];
                        float hit = HitChance(melee + st.NaturalAttackPenalty(a), targetAC);
                        st.NaturalHitDice(a, out int count, out int sides, out int damageBonus);
                        natTotal += Mathf.Max(1, a.Count) * hit
                            * TargetNumbers.HitAfterMitigation(observer, attacker, subject, count, sides, damageBonus, null, isRangedAttack: false, a);
                    }
                    return natTotal;
                }
            }

            bool ranged = weapon != null && weapon.IsWeapon && weapon.IsRangedWeapon;
            int bonus = ranged ? st.RangedAttackBonus : st.MeleeAttackBonus;
            st.MainHitDice(out int hitCount, out int hitSides, out int hitBonus);
            float perHit = TargetNumbers.HitAfterMitigation(observer, attacker, subject, hitCount, hitSides, hitBonus,
                weapon != null && weapon.IsWeapon ? weapon : null, ranged);
            float total = 0f;
            List<int> ladder = CharacterCombatStats.GetBaseAttackLadder(bab);
            for (int i = 0; i < ladder.Count; i++)
                total += HitChance(bonus + (ladder[i] - bab), targetAC) * perHit;
            if (!ranged)
                total += ExpectedNaturalAttacksBesideWeapon(attacker, targetAC, subject, observer);
            return total;
        }

        /// <summary>
        /// The expected damage of the natural attacks <paramref name="attacker"/> adds beside its manufactured melee weapon to a
        /// full attack (CharacterController.GetNaturalAttackIndicesBesideWeapon; MM p.311-312; combat basics step 6, CMB-077):
        /// each a secondary attack at the melee estimate -5 (-2 with Multiattack) with half the Strength bonus, each hit after
        /// <paramref name="subject"/>'s mitigation against its own damage types (CMB-140). 0 when it has none, and 0 against a
        /// <paramref name="subject"/> the weapon reaches from here but the natural reach does not (a reach weapon's foe at
        /// 10 ft.: the executor's natural step refuses it, CharacterController.IsTargetInUnarmedReach). A subject neither
        /// reaches yet, or a pair the observer does not see, is valued as the weapon's steps are, as if the attacker closes in.
        /// </summary>
        public static float ExpectedNaturalAttacksBesideWeapon(CharacterController attacker, int targetAC, CharacterController subject = null, CharacterController observer = null)
        {
            if (attacker == null || attacker.Stats == null)
                return 0f;
            if (subject != null && KnownPlace.IsSeen(observer, attacker) && KnownPlace.IsSeen(observer, subject) && attacker.IsTargetInCurrentWeaponRange(subject) && !attacker.IsTargetInUnarmedReach(subject))
                return 0f;
            SubjectNumbers st = KnowledgeService.Numbers(observer, attacker);
            List<NaturalAttackDefinition> beside = st.NaturalAttacksBesideWeapon;
            if (beside.Count == 0)
                return 0f;
            int melee = st.MeleeAttackBonus;
            float total = 0f;
            for (int i = 0; i < beside.Count; i++)
            {
                NaturalAttackDefinition a = beside[i];
                float hit = HitChance(melee + st.NaturalAttackPenalty(a), targetAC);
                st.NaturalHitDice(a, out int count, out int sides, out int damageBonus);
                total += hit * TargetNumbers.HitAfterMitigation(observer, attacker, subject, count, sides, damageBonus, null, isRangedAttack: false, a);
            }
            return total;
        }
    }
}
