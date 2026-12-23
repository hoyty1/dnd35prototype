using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>
/// Monster Manual creatures: R
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_R()
    {
        RegisterRatSwarm();
        RegisterRaven();
        RegisterRedSlaad();
        RegisterRustMonster();
        RegisterRakshasa();

    }

    private static void RegisterRatSwarm()
    {
        Register(new NPCDefinition
        {
            Id = "rat_swarm",
            Name = "Rat Swarm",
            ChallengeRating = "2",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.237-239)
            HitDice = 4,
            BaseAttackBonusOverride = 3, // Monster Manual BAB +3
            SizeCategory = SizeCategory.Large, // Swarm occupies 2×2 space in this prototype
            IsTallCreature = false,
            STR = 2, DEX = 15, CON = 10, WIS = 12, INT = 2, CHA = 2,
            NaturalArmorBonus = 0, // AC 14 = 10 +2 size +2 Dex
            BaseSpeed = 3, // 15 ft
            BaseHitDieHP = 18,
            CreatureTags = new List<string> { "Animal", "Swarm", "MM35" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10c)
            HasScent = true,
            IsSwarm = true,
            CanMakeAttacksOfOpportunity = false,
            Immunities = ImmunityPresets.SwarmImmunities(),
            SwarmTraits = new SwarmTraits
            {
                IsSwarm = true,
                SwarmDamageDice = "1d6",
                SwarmDamageType = DamageType.Piercing,
                DistractionDC = 12,
                HasDisease = true,
                DiseaseType = DiseaseType.FilthFever,
                DiseaseDcModifier = 0 // Filth fever already uses Fort DC 12
            },
            SpecialAbilities = new List<string>
            {
                "Swarm attack (1d6)",
                "Distraction (Fort DC 12)",
                "Disease (filth fever, Fort DC 12)",
                "Low-light vision",
                "Scent",
                "Climb 15 ft",
                "Swarm traits",
                "Alignment: True Neutral"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Swarm,
            SpriteColor = new Color(0.42f, 0.34f, 0.28f, 1f),
            PanelColor = new Color(0.16f, 0.12f, 0.1f, 0.85f),
            NameColor = new Color(0.9f, 0.84f, 0.78f),
            Description = "Monster Manual rat swarm. Tiny animal swarm with distraction, filth fever transmission, and scent tracking."
        });
    }

    private static void RegisterRaven()
    {
        Register(new NPCDefinition
        {
            Id = "raven",
            Name = "Raven",
            ChallengeRating = "1/6",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 1,
            SizeCategory = SizeCategory.Tiny,
            IsTallCreature = false,
            STR = 1, DEX = 15, CON = 10, WIS = 14, INT = 2, CHA = 6,
            NaturalArmorBonus = 0,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claws", DamageDice = 2, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 2, // MM p.278: 10 ft., fly 40 ft. (average)
            FlySpeedFeet = 40,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 1,
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness", "Weapon Finesse" }, // MM p.278: Alertness, Weapon Finesse (bonus)
            SpecialAbilities = new List<string> { "Low-light vision", "Fly 40 ft (average)" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.24f, 0.24f, 0.28f, 1f),
            PanelColor = new Color(0.1f, 0.1f, 0.14f, 0.85f),
            NameColor = new Color(0.84f, 0.84f, 0.9f),
            Description = "Monster Manual raven. Tiny aerial scavenger with agile claws and perceptive vision."
        });
    }
    
    private static void RegisterRedSlaad()
    {
        Register(new NPCDefinition
        {
            Id = "red_slaad",
            Name = "Red Slaad",
            ChallengeRating = "7",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticNeutral,
            HitDice = 7,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 17, DEX = 14, CON = 17, WIS = 6, INT = 6, CHA = 9,
            NaturalArmorBonus = 5,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Electricity, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 5 }
            },
            BaseSpeed = 6,
            BaseHitDieHP = 52,
            BAB = 7,
            HasPounce = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Multiattack" },
            SpecialAbilities = new List<string> { "Pounce (Ex): full attack on charge", "Stunning Croak (Su): 20 ft., Fort DC 16 or stunned 1 round, 1/hour", "Implant (Ex): claw hit may implant egg (no save)", "Summon Slaad: 40% chance 1 red slaad", "Fast Healing 5", "Resist acid 5, cold 5, electricity 5, fire 5", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.7f, 0.25f, 0.2f, 1f),
            PanelColor = new Color(0.28f, 0.06f, 0.04f, 0.85f),
            NameColor = new Color(0.95f, 0.4f, 0.3f),
            Description = "Red Slaad (CR 7). Chaotic toad-like outsider with pounce and egg implantation. MM 3.5e p.228."
        });
    }

    private static void RegisterRustMonster()
    {
        Register(new NPCDefinition
        {
            Id = "rust_monster",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Rust Monster",
            ChallengeRating = "3",
            Level = 5,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 10, DEX = 17, CON = 13, WIS = 13, INT = 2, CHA = 8,
            NaturalArmorBonus = 5,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 27,
            BAB = 3,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Antennae", DamageDice = 0, DamageCount = 0, Count = 1, BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 3, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Aberration", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Track" },
            SpecialAbilities = new List<string> { "Rust (Ex): metal touched by antennae corrodes/destroyed", "Scent: detects metal within 90 ft.", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.7f, 0.45f, 0.25f, 1f),
            PanelColor = new Color(0.25f, 0.15f, 0.06f, 0.85f),
            NameColor = new Color(0.9f, 0.6f, 0.35f),
            Description = "Rust Monster (CR 3). Corrodes metal on contact. MM 3.5e p.216."
        });
    }

    /// <summary>
    /// Rakshasa (CR 10) — Medium outsider (native).
    /// MM 3.5e p.211. 7d8+21 HP (52), 2 claws 1d4+1, bite 1d6.
    /// Change Shape, Detect Thoughts, SR 27, DR 15/good and piercing.
    /// Casts as a 7th-level sorcerer (InnateSpellcastingClass, KnownSpellIds; MM p.212).
    /// </summary>
    private static void RegisterRakshasa()
    {
        Register(new NPCDefinition
        {
            Id = "rakshasa",
            Name = "Rakshasa",
            ChallengeRating = "10",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 7,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 12, DEX = 14, CON = 16, WIS = 13, INT = 13, CHA = 17,
            NaturalArmorBonus = 9,
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 52,
            BAB = 7,
            SpellResistance = 27,
            DamageReductionAmount = 15,
            DamageReductionBypass = DamageBypassTag.Good, // DR 15/good and piercing
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // MM p.211: 2 claws +8 (1d4+1) and bite +3 (1d6): the claws are primary, the bite secondary.
                new NaturalAttackDefinition
                {
                    Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true
                },
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false
                }
            },
            CreatureTags = new List<string> { "Outsider", "Native", "Shapechanger", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Combat Casting", "Dodge" },
            SpecialAbilities = new List<string>
            {
                "Change Shape (Su): assume humanoid form at will",
                "Detect Thoughts (Su): continuous, DC 15 Will negates",
                "DR 15/good and piercing", "SR 27",
                "Spells as 7th-level Sorcerer (key spells: charm person, suggestion, silent image, invisibility, shield, mage armor, magic missile, Melf's acid arrow, haste)",
                "Darkvision 60 ft."
            },
            // MM p.212: casts as a 7th-level sorcerer (Charisma-based) with the typical list known (7/5/3/2, PHB Table 3-17).
            // A caster level only, through the innate path (GameManager.InitializeNPCFromDefinition).
            InnateSpellcastingClass = "Sorcerer",
            InnateCasterLevel = 7,
            KnownSpellIds = new List<string>
            {
                SpellNames.DETECT_MAGIC, SpellNames.LIGHT, SpellNames.MAGE_HAND, SpellNames.MESSAGE, SpellNames.READ_MAGIC, SpellNames.RESISTANCE, SpellNames.TOUCH_OF_FATIGUE,
                SpellNames.CHARM_PERSON, SpellNames.MAGE_ARMOR, SpellNames.MAGIC_MISSILE, SpellNames.SHIELD, SpellNames.SILENT_IMAGE,
                SpellNames.BEARS_ENDURANCE, SpellNames.INVISIBILITY, SpellNames.MELFS_ACID_ARROW,
                SpellNames.HASTE, SpellNames.SUGGESTION
            },
            AIBehavior = NPCAIBehavior.Ranged,
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.55f, 0.35f, 0.2f, 1f),
            PanelColor = new Color(0.22f, 0.1f, 0.05f, 0.85f),
            NameColor = new Color(0.85f, 0.55f, 0.3f),
            Description = "Rakshasa (CR 10). Shapeshifting tiger-headed outsider with sorcerer spells. DR 15/good+piercing, SR 27. MM 3.5e p.211."
        });
    }

}
