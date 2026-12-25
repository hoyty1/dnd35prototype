using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

public static partial class NPCDatabase
{
    private static void RegisterCreatures_K()
    {
        RegisterKrenshar();
        RegisterKoboldWarrior();
    }

    private static void RegisterKrenshar()
    {
        Register(new NPCDefinition
        {
            Id = "krenshar",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Krenshar",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 13, DEX = 15, CON = 11, WIS = 12, INT = 6, CHA = 13,
            NaturalArmorBonus = 3,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 11,
            BAB = 2,
            HasScent = true,
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Scare",
                // MM p.163 (batch 16 step 18, CRE-079, CRE-161): the face display with a screech, a standard action, works as
                // the scare spell from a 3rd-level caster (PHB p.274: one living creature of fewer than 6 HD within medium
                // range, 100 + 10 x 3 = 130 ft.; frightened 3 rounds, Will DC 13 partial: shaken 1 round). A creature that
                // saves is immune to this krenshar's scare for 24 hours; other krenshars are not affected. A supernatural,
                // sonic, mind-affecting fear effect (Charisma-based DC: 10 + 1 + 1 = 12, plus the scare spell's level, 2,
                // read as the MM's 13).
                SaveDC = 13,
                IsWillSave = true,
                RangeFeet = 130,
                Trigger = AuraTrigger.StandardAction,
                Area = AuraArea.Single,
                Effect = AuraEffectType.Frightened,
                DurationRounds = 3,
                HasPartialEffect = true,
                PartialEffect = AuraEffectType.Shaken,
                PartialRounds = 1,
                LivingOnly = true,
                HdCap = 6,
                EffectCasterLevel = 3,
                GrantsImmunityOnSave = true,
                AffectsAllCreatures = true,
                IsFear = true,
                IsMindAffecting = true,
                IsSonic = true
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Magical Beast", "MM35", CharacterStats.NoSpeechTag },
            Feats = new List<string> { "Multiattack", "Track" },
            SpecialAbilities = new List<string> { "Scare (Su, standard action): face display and screech as the scare spell (CL 3), one living creature of fewer than 6 HD within 130 ft., Will DC 13 or frightened 3 rounds (shaken 1 round on a save)", "Scent", "Darkvision 60 ft.", "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.6f, 0.5f, 0.4f, 1f),
            PanelColor = new Color(0.22f, 0.18f, 0.12f, 0.85f),
            NameColor = new Color(0.85f, 0.75f, 0.6f),
            Description = "Krenshar (CR 1). Feline beast that retracts face skin to frighten prey. MM 3.5e p.163."
        });
    }

    /// <summary>
    /// Kobold Warrior (CR 1/4) — Small humanoid (reptilian), Warrior 1.
    /// MM 3.5e p.161. Light sensitivity, trap-affinity.
    /// </summary>
    private static void RegisterKoboldWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "kobold_warrior",
            Name = "Kobold Warrior",
            ChallengeRating = "1/4",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 9, DEX = 13, CON = 10, WIS = 9, INT = 10, CHA = 8,
            NaturalArmorBonus = 1,
            BaseSpeed = 6,
            BaseHitDieHP = 4,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Reptilian", "Kobold", "MM35" }, // Kobold: the gnome's +1 attack (PHB p.17)
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Light Sensitivity: dazzled in bright sunlight", "Natural Armor +1" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.SPEAR, EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.SLING },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.55f, 0.45f, 0.35f, 1f),
            PanelColor = new Color(0.2f, 0.15f, 0.1f, 0.85f),
            NameColor = new Color(0.8f, 0.68f, 0.52f),
            Description = "Kobold Warrior (CR 1/4). Small reptilian humanoid with light sensitivity. MM 3.5e p.161."
        });
    }
}
