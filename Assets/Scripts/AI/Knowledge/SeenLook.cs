using System.Collections.Generic;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// What a foe looked like when it was last seen (batch 17 step 15b): the size, the reach of its limbs, its claws and jaws, the worn
    /// armor, what it held, its race and its kind. What it does with its gear or its shape out of sight does not reach it.
    /// </summary>
    public sealed class SeenLook
    {
        public SizeCategory Size { get; private set; } = SizeCategory.Medium;
        /// <summary>How far its limbs reach at that size, in squares: a tall creature's farther than a long one's.</summary>
        public int NaturalReachSquares { get; private set; } = 1;
        /// <summary>What it wears on its body; armor or a robe, null for nothing.</summary>
        public ItemData Body { get; private set; }
        public ItemData RightHand { get; private set; }
        public ItemData LeftHand { get; private set; }
        /// <summary>The weapon it attacks with (CharacterController.GetEquippedMainWeapon); null without one.</summary>
        public ItemData MainWeapon { get; private set; }
        public string Race { get; private set; }
        /// <summary>CharacterStats.CreatureType as written; KnowledgeFacts parses it.</summary>
        public string CreatureType { get; private set; }
        /// <summary>What more than two legs, or a dwarf's build, give it against a trip (CharacterController.GetManeuverStabilityBonus); 0 for one in disguise.</summary>
        public int StabilityBonus { get; private set; }
        /// <summary>It was fleeing from a turning.</summary>
        public bool Turned { get; private set; }

        // Both lists are the creature's own at that moment: a new shape gets a new list (CharacterStats.SetNaturalAttacks).
        private List<NaturalAttackDefinition> _naturalAttacks;
        private List<string> _tags;
        /// <summary>The size its natural attacks' dice are written for.</summary>
        private SizeCategory _baseSize = SizeCategory.Medium;

        public List<NaturalAttackDefinition> NaturalAttacks => CharacterStats.ValidNaturalAttacksOf(_naturalAttacks);

        public NaturalAttackDefinition PrimaryNaturalAttack => CharacterStats.PrimaryNaturalAttackOf(_naturalAttacks);

        /// <summary>The dice of <paramref name="natural"/> at the size it showed.</summary>
        public void NaturalHitDice(NaturalAttackDefinition natural, out int count, out int sides)
            => CharacterStats.ScaleNaturalAttackDamage(natural, _baseSize, Size, out count, out sides);

        /// <summary>Whether it looked to be of the kind <paramref name="tag"/>; false for a tag that does not show (<see cref="KnowledgeFacts.IsKindTag"/>).</summary>
        public bool IsOfKind(string tag)
            => _tags != null && KnowledgeFacts.IsKindTag(tag) && _tags.Exists(t => t != null && string.Equals(t.Trim(), tag.Trim(), System.StringComparison.OrdinalIgnoreCase));

        /// <summary>The look of <paramref name="creature"/> now.</summary>
        public static SeenLook Of(CharacterController creature)
        {
            var look = new SeenLook();
            look.Take(creature);
            return look;
        }

        internal void Take(CharacterController creature)
        {
            Inventory worn = creature.Inventory != null ? creature.Inventory.GetInventory() : null;
            Size = creature.GetCurrentSizeCategory();
            Body = worn != null ? worn.ArmorRobeSlot : null;
            RightHand = worn != null ? worn.RightHandSlot : null;
            LeftHand = worn != null ? worn.LeftHandSlot : null;
            MainWeapon = creature.GetEquippedMainWeapon();
            Race = creature.DisplayedRace;
            CharacterStats stats = creature.Stats;
            CreatureType = stats != null ? stats.CreatureType : null;
            Turned = creature.HasConditionDirect(CombatConditionType.Turned);
            NaturalReachSquares = stats != null ? System.Math.Max(1, stats.NaturalReachSquares) : 1;
            _naturalAttacks = stats != null ? stats.NaturalAttacks : null;
            _baseSize = stats != null ? stats.BaseSizeCategory : SizeCategory.Medium;
            // A disguise or another shape hides the kind that the tags name.
            bool undisguised = creature.DisplayedRace == creature.ActualRace;
            _tags = stats != null && undisguised ? stats.CreatureTags : null;
            StabilityBonus = undisguised ? creature.GetManeuverStabilityBonus() : 0;
        }
    }
}
