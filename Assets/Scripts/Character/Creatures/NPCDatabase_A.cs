using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Monster Manual creatures: A
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_A()
    {
        RegisterAllip();
        RegisterSummonApe();
        RegisterAboleth();
        RegisterAverageSalamander();
        RegisterAnnis();
        RegisterAnkheg();
        RegisterArrowhawkJuvenile();

    }

    /// <summary>
    /// Allip (CR 3) — MM 3.5e p.10. Incorporeal undead with Wisdom drain and babble aura.
    /// 4d12 HP (26), incorporeal touch +3 (1d4 Wis drain). Babble: DC 15 Will or hypnotized (fascinated).
    /// </summary>
    private static void RegisterAllip()
    {
        Register(new NPCDefinition
        {
            Id = "allip",
            Name = "Allip",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.NeutralEvil, // always neutral evil (MM p.10)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = CharacterStats.NO_SCORE, DEX = 12, CON = CharacterStats.NO_SCORE, WIS = 11, INT = 11, CHA = 18,
            NaturalArmorBonus = 0,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Incorporeal Touch", DamageDice = 4, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = true,
                    AbilityDrainType = AbilityType.WIS, AbilityDrainAmount = 1
                }
            },
            BaseSpeed = 0, // MM p.10: no land speed, fly 30 ft. (perfect)
            FlySpeedFeet = 30,
            FlyManeuverability = FlyManeuverability.Perfect,
            FliesWithoutWings = true,
            BaseHitDieHP = 26,
            IsIncorporeal = true,
            IsMindless = false,
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Babble",
                SaveDC = 16,
                IsWillSave = true,
                RangeFeet = 60,
                // MM p.10 (batch 16 step 18, CRE-079): the allip constantly mutters (a turn-start aura); all sane creatures
                // within 60 ft. save or are affected as by hypnotism (fascinated, PHB p.242) for 2d4 rounds; a creature that
                // saves is immune to this allip's babble for 24 hours. Every creature in play is sane, so "all sane
                // creatures" is every creature, allies included, but other allips (delegated RAW reading 2026-12-03).
                Effect = AuraEffectType.Fascinated,
                DurationDice = 4,
                DurationDiceCount = 2,
                GrantsImmunityOnSave = true,
                AffectsAllCreatures = true,
                // MM p.10: a sonic mind-affecting compulsion effect
                IsMindAffecting = true,
                IsSonic = true,
                IsEnchantment = true
            },
            CreatureTags = new List<string> { "Undead", "Incorporeal", "MM35" },
            Feats = new List<string> { "Improved Initiative", "Lightning Reflexes" },
            SpecialAbilities = new List<string> { "Incorporeal", "Wisdom drain (1d4)", "Babble (DC 16 Will, hypnotism 2d4 rounds, 60 ft.)", "Madness (+4 CHA for save DC, -6 WIS)", "Darkvision 60 ft.", "Undead traits", "Fly 30 ft. (perfect)" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadIncorporeal,
            SpriteColor = new Color(0.4f, 0.35f, 0.55f, 0.5f),
            PanelColor = new Color(0.12f, 0.1f, 0.22f, 0.85f),
            NameColor = new Color(0.7f, 0.6f, 0.9f),
            Description = "Allip (CR 3). Incorporeal undead. Touch drains 1d4 WIS. Babble aura fascinates (DC 16 Will). MM 3.5e p.10."
        });
    }

    private static void RegisterSummonApe()
    {
        Register(new NPCDefinition
        {
            Id = "ape",
            IsExceptionallyStable = false, // two legs plus arms (owner decision 2026-10-07, CMB-085)
            Name = "Ape",
            ChallengeRating = "2",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 21, DEX = 15, CON = 14, WIS = 12, INT = 2, CHA = 7,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 6, // 30 ft., climb 30 ft.
            BaseHitDieHP = 29,
            CreatureTags = new List<string> { "Animal", "SummonBase" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            HasScent = true,
            SpecialAbilities = new List<string> { "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.45f, 0.32f, 0.25f, 1f),
            PanelColor = new Color(0.18f, 0.12f, 0.09f, 0.85f),
            NameColor = new Color(0.95f, 0.84f, 0.75f),
            Description = "Ape. 2 claws +7 (1d6+5), bite +2 (1d6+2). +8 racial Climb. 10 ft. reach. MM 3.5e p.268."
        });
    }
    private static void RegisterAboleth()
    {
        Register(new NPCDefinition
        {
            Id = "aboleth",
            Name = "Aboleth",
            ChallengeRating = "7",
            Level = 8,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 8,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 26, DEX = 12, CON = 20, WIS = 17, INT = 15, CHA = 17,
            NaturalArmorBonus = 7,
            BaseSpeed = 2, // 10 ft, swim 60 ft
            BaseHitDieHP = 76,
            BAB = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Tentacle", DamageDice = 6, DamageCount = 1, Count = 4, BonusDamageSource = DamageBonusSource.Strength, Range = 3, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Aberration", "Aquatic", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Combat Casting", "Iron Will" },
            SpecialAbilities = new List<string> { "Slime (Ex): tentacle hit, DC 19 Fort or skin transforms in 1d4+1 rounds", "Enslave (Su): 3/day, Will DC 17, as dominate person, unlimited range on same plane", "Mucus Cloud (Ex): 1 ft. cloud in water, DC 19 Fort or breathe water only for 3 hours", MonsterSpellLikeData.Text("aboleth"), "Darkvision 60 ft.", "Swim 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("aboleth"),
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.3f, 0.45f, 0.5f, 1f),
            PanelColor = new Color(0.08f, 0.16f, 0.2f, 0.85f),
            NameColor = new Color(0.5f, 0.7f, 0.8f),
            Description = "Aboleth (CR 7). Ancient aquatic aberration with enslave and transformative slime. MM 3.5e p.8."
        });
    }

    private static void RegisterAverageSalamander()
    {
        Register(new NPCDefinition
        {
            Id = "average_salamander",
            Name = "Average Salamander",
            ChallengeRating = "6",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.NeutralEvil,
            HitDice = 7,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 16, DEX = 13, CON = 14, WIS = 15, INT = 14, CHA = 13,
            NaturalArmorBonus = 7,
            Immunities = new CreatureImmunities { immuneToFire = true },
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Magic,
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 45,
            BAB = 7,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Tail Slap", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false, BonusElementalDamageDice = 6, BonusElementalDamageCount = 1, BonusElementalDamageType = DamageType.Fire }
            },
            CreatureTags = new List<string> { "Outsider", "Fire", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Cleave", "Power Attack", "Improved Natural Attack (tail)", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            SpecialAbilities = new List<string> { "Heat (Ex): +1d6 fire on all melee attacks", "Constrict (Ex): 2d6+1 + 1d6 fire", "DR 10/magic", "Immune to fire", "Vulnerable to cold (×1.5 damage)", "Darkvision 60 ft." },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("longspear", EquipSlot.MainHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.75f, 0.4f, 0.12f, 1f),
            PanelColor = new Color(0.28f, 0.12f, 0.02f, 0.85f),
            NameColor = new Color(0.92f, 0.6f, 0.2f),
            Description = "Average Salamander (CR 6). Fire outsider warrior with DR 10/magic and heat. MM 3.5e p.218."
        });
    }

    /// <summary>
    /// Annis (CR 6) — Large monstrous humanoid.
    /// MM 3.5e p.142. Powerful hag with rend and improved grab.
    /// 7d8+14 HP (45), 2 claws 1d6+6, bite 1d6+3.
    /// </summary>
    private static void RegisterAnnis()
    {
        Register(new NPCDefinition
        {
            Id = "annis",
            Name = "Annis",
            ChallengeRating = "6",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Monstrous Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 7,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 25, DEX = 15, CON = 14, WIS = 13, INT = 13, CHA = 10,
            NaturalArmorBonus = 10,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 45,
            BAB = 7,
            DamageReductionAmount = 2,
            DamageReductionBypass = DamageBypassTag.Bludgeoning,
            HasImprovedGrab = true,
            ImprovedGrabMaxTargetSize = SizeCategory.Large, // MM p.143: an annis grabs Large or smaller
            ImprovedGrabTriggerAttackName = "Claw",
            SpellResistance = 17,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Monstrous Humanoid", "MM35" },
            Feats = new List<string> { "Alertness", "Blind-Fight", "Great Fortitude" },
            SpecialAbilities = new List<string> { "Improved Grab (Ex): claw hit starts grapple", "Rend (Ex): both claws hit → +2d6+10 damage", MonsterSpellLikeData.Text("annis"), "DR 2/bludgeoning", "SR 17", "Darkvision 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("annis"),
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            SpriteColor = new Color(0.45f, 0.35f, 0.5f, 1f),
            PanelColor = new Color(0.15f, 0.1f, 0.2f, 0.85f),
            NameColor = new Color(0.7f, 0.55f, 0.8f),
            Description = "Annis (CR 6). Powerful hag with rend, improved grab, and DR. MM 3.5e p.142."
        });
    }

    /// <summary>
    /// Ankheg (CR 3) — Large magical beast (burrowing insect).
    /// MM 3.5e p.14. 3d10+12 HP (28), bite 2d6+7 + 1d4 acid.
    /// Spit acid 30-ft line once every 6 hours: 4d4 acid (Ref DC 14 half).
    /// Improved grab on bite. Burrows 20 ft.
    /// NOTE: Acid spit uses BreathWeapon system (line shape): the line starts at an intersection on the edge of the
    /// creature's space (AoESystem.BestDirectedAimAt / GetLineCells; batch 11 step 24). BreathWeaponDefinition supports Line shape natively.
    /// </summary>
    private static void RegisterAnkheg()
    {
        Register(new NPCDefinition
        {
            Id = "ankheg",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Ankheg",
            ChallengeRating = "3",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.14)
            HitDice = 3,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 21, DEX = 10, CON = 17, WIS = 13, INT = 1, CHA = 6,
            NaturalArmorBonus = 9,
            BaseSpeed = 6, // 30 ft.
            BaseHitDieHP = 28,
            BAB = 3,
            HasImprovedGrab = true,
            ImprovedGrabTriggerAttackName = "Bite",
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 6, DamageCount = 2, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 2, IsPrimary = true,
                    BonusElementalDamageDice = 4, BonusElementalDamageCount = 1, BonusElementalDamageType = DamageType.Acid
                }
            },
            BreathWeapon = new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Line,
                RangeFeet = 30,
                DamageDice = 4, DamageCount = 4,
                DamageType = DamageType.Acid,
                SaveDC = 14,
                IsReflexSave = true,
                RechargeRounds = 3600 // MM p.15: once every 6 hours (3,600 rounds), so once per fight
            },
            DamageResistances = new List<DamageResistanceEntry>(),
            CreatureTags = new List<string> { "MagicalBeast", "Burrowing", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Toughness" },
            SpecialAbilities = new List<string> { "Improved Grab (bite)", "Spit Acid (Ex): 30-ft. line, 4d4 acid, Ref DC 14 half (once per 6 hours)", "Tremorsense 60 ft.", "Darkvision 60 ft., Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.45f, 0.55f, 0.3f, 1f),
            PanelColor = new Color(0.15f, 0.2f, 0.08f, 0.85f),
            NameColor = new Color(0.7f, 0.85f, 0.45f),
            Description = "Ankheg (CR 3). Burrowing insect with acid spit and improved grab. MM 3.5e p.14."
        });
    }

    /// <summary>
    /// Arrowhawk, Juvenile (CR 3) — MM 3.5e p.19. Small Outsider (Air, Extraplanar).
    /// 3d8+3 HP (16), bite +9 (1d6+1). AC 20 (size +1, DEX +5, natural +4).
    /// Fly 60 ft. (perfect). Immune acid, electricity, poison. Resist cold 10, fire 10.
    /// Electricity ray omitted (ranged touch not supported); melee bite only.
    /// </summary>
    private static void RegisterArrowhawkJuvenile()
    {
        Register(new NPCDefinition
        {
            Id = "arrowhawk_juvenile",
            IsExceptionallyStable = false, // no legs (owner decision 2026-10-07, CMB-085)
            Name = "Arrowhawk, Juvenile",
            ChallengeRating = "3",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 3,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 12, DEX = 21, CON = 12, WIS = 13, INT = 10, CHA = 13,
            BAB = 3,
            NaturalArmorBonus = 4,
            BaseSpeed = 0, // MM p.19: no land speed, fly 60 ft. (perfect)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Perfect,
            BaseHitDieHP = 16, // 3d8+3 = 3*4.5+3 = 16.5 → 16
            Immunities = new CreatureImmunities
            {
                immuneToAcid = true,
                immuneToElectricity = true,
                immuneToPoison = true
            },
            DamageImmunities = new List<DamageType> { DamageType.Acid, DamageType.Electricity },
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Outsider", "Air", "Extraplanar", "MM35", "SummonBase" },
            Feats = new List<string> { "Dodge", "Weapon Finesse" },
            SpecialAbilities = new List<string>
            {
                "Fly 60 ft. (perfect)",
                "Immunity to acid, electricity, poison",
                "Resistance to cold 10, fire 10",
                "Electricity ray (50 ft., 2d6 electricity — not implemented, melee only)",
                "Darkvision 60 ft."
            },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.6f, 0.7f, 0.9f, 1f),
            PanelColor = new Color(0.15f, 0.2f, 0.3f, 0.85f),
            NameColor = new Color(0.7f, 0.8f, 1f),
            Description = "Arrowhawk, Juvenile (CR 3). Flying outsider immune to acid and electricity. Electricity ray not implemented. MM 3.5e p.19."
        });
    }

}
