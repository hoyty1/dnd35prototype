using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// What a creature guesses about a foe whose numbers it does not know (batch 17 step 15b, docs/designs/fair_sight_batch17.md
    /// "Estimates"). AI tuning, not a rule: nothing here is rolled with, shown to the player or taken from the hidden value.
    /// The inputs are what can be seen (size, worn gear, weapon in hand, creature type) and what was witnessed.
    /// <see cref="EstimatedNumbers"/> is the only reader.
    /// </summary>
    public static class EstimateTable
    {
        /// <summary>Hit points per Hit Die.</summary>
        public const float HitPointsPerHitDie = 5.5f;

        /// <summary>A foe that still stands has at least this many times the damage it was seen to take.</summary>
        public const float HitPointsPerDamageSeen = 1.25f;

        /// <summary>The one hit of a foe whose weapon was never seen: 1d8.</summary>
        public const int UnseenWeaponSides = 8;

        /// <summary>The penalty of a secondary natural attack (MM p.312); Multiattack does not show.</summary>
        public const int SecondaryAttackPenalty = -5;

        /// <summary>Hit Dice: the average of the observer's own side, +2 if Large, +4 if Huge or more, -1 if Small or less; at least 1.</summary>
        public static int HitDice(float ownSideAverage, SizeCategory size)
        {
            int bySize = size >= SizeCategory.Huge ? 4 : size == SizeCategory.Large ? 2 : size <= SizeCategory.Small ? -1 : 0;
            return Mathf.Max(1, Mathf.RoundToInt(ownSideAverage) + bySize);
        }

        /// <summary>Full hit points: 5.5 for each Hit Die, and at least 1.25 times the damage seen.</summary>
        public static int FullHitPoints(int hitDice, int damageSeen)
            => Mathf.Max(1, Mathf.FloorToInt(hitDice * HitPointsPerHitDie), Mathf.CeilToInt(damageSeen * HitPointsPerDamageSeen));

        /// <summary>The Dexterity bonus a foe is given: +1.</summary>
        public const int Dexterity = 1;

        /// <summary>
        /// Armor class: 10, the armor and shield that show (their book bonus, no magic), the size and +1; natural armor by
        /// Hit Dice for a creature without armor whose kind has a hide. A humanoid without armor has none.
        /// </summary>
        public static int ArmorClass(SizeCategory size, int armor, int shield, int hitDice, bool humanoid)
            => TouchArmorClass(size) + Mathf.Max(0, armor) + Mathf.Max(0, shield) + (armor > 0 || humanoid ? 0 : NaturalArmor(hitDice));

        /// <summary>Touch armor class: 10, the size and +1.</summary>
        public static int TouchArmorClass(SizeCategory size) => 10 + size.GetAttackAndAcModifier() + Dexterity;

        /// <summary>Natural armor: one for each Hit Die, at most 10.</summary>
        public static int NaturalArmor(int hitDice) => Mathf.Clamp(hitDice, 0, 10);

        /// <summary>A save bonus: 1 + half the Hit Dice; +2 Fortitude in heavy armor, +2 Reflex in light armor or none.</summary>
        public static int Save(SaveType save, int hitDice, WornArmor armor)
        {
            int bonus = 1 + hitDice / 2;
            if (save == SaveType.Fortitude && armor == WornArmor.Heavy)
                bonus += 2;
            if (save == SaveType.Reflex && (armor == WornArmor.Light || armor == WornArmor.Unarmored))
                bonus += 2;
            return bonus;
        }

        /// <summary>Base attack bonus: three quarters of the Hit Dice.</summary>
        public static int BaseAttackBonus(int hitDice) => hitDice * 3 / 4;

        /// <summary>Attack bonus: three quarters of the Hit Dice and the size.</summary>
        public static int AttackBonus(int hitDice, SizeCategory size) => BaseAttackBonus(hitDice) + size.GetAttackAndAcModifier();

        /// <summary>
        /// The Strength modifier behind a trip, a grapple or a hold on a weapon, by size alone. The steps are those of the MM's
        /// size table (p.291), from +1 for a Medium creature.
        /// </summary>
        public static int Strength(SizeCategory size)
        {
            switch (size)
            {
                case SizeCategory.Fine:
                case SizeCategory.Diminutive: return -4;
                case SizeCategory.Tiny: return -3;
                case SizeCategory.Small: return -1;
                case SizeCategory.Medium: return 1;
                case SizeCategory.Large: return 5;
                case SizeCategory.Huge: return 9;
                case SizeCategory.Gargantuan: return 13;
                default: return 17;
            }
        }

        /// <summary>The squares of one move: 6; 4 for a Small or smaller creature, and in medium or heavy armor; 8 for a Large or larger one that is no humanoid.</summary>
        public static int MoveSquares(SizeCategory size, WornArmor armor, bool humanoid)
        {
            if (size <= SizeCategory.Small || armor == WornArmor.Medium || armor == WornArmor.Heavy)
                return 4;
            return size >= SizeCategory.Large && !humanoid ? 8 : 6;
        }
    }
}
