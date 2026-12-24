using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Monster Manual creatures: H
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_H()
    {
        RegisterHawk();
        RegisterHowler();
    
        RegisterSummonHellHound();
        RegisterSummonHippogriff();
        RegisterSummonHugeMonstruousCentipede();
        RegisterHalflingWarrior();
        RegisterHarpy();
        RegisterHellcat();
        RegisterHellwaspSwarm();
        RegisterHillGiant();
        RegisterHobgoblin();
        RegisterHoundArchon();
        RegisterHyena();
        RegisterHalfOrcWarrior();
        RegisterHumanWarrior();
        RegisterHumanCommoner();
        RegisterHobgoblinWarrior();
        RegisterHydra5Head();
        RegisterHydra7Head();
        RegisterHydra9Head();
    }

    private static void RegisterHawk()
    {
        Register(new NPCDefinition
        {
            Id = "hawk",
            Name = "Hawk",
            ChallengeRating = "1/3",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 1,
            SizeCategory = SizeCategory.Tiny,
            IsTallCreature = false,
            STR = 4, DEX = 17, CON = 10, WIS = 14, INT = 2, CHA = 6,
            NaturalArmorBonus = 2,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Talons", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 2, // MM p.273: 10 ft., fly 60 ft. (average)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 4,
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness", "Weapon Finesse" },
            SpecialAbilities = new List<string> { "Low-light vision", "Fly 60 ft (average)" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.62f, 0.52f, 0.38f, 1f),
            PanelColor = new Color(0.2f, 0.14f, 0.1f, 0.85f),
            NameColor = new Color(0.95f, 0.86f, 0.72f),
            Description = "Monster Manual hawk. Tiny raptor with high-accuracy talons and exceptional spotting capability."
        });
    }



    /// <summary>
    /// Howler (CR 3) — Large outsider (chaotic, evil, extraplanar).
    /// MM 3.5e p.154. 6 HD, quills strike along with the bite, an hour of its howl costs Wisdom (no use in combat).
    /// </summary>
    private static void RegisterHowler()
    {
        Register(new NPCDefinition
        {
            Id = "howler",
            IsExceptionallyStable = true, // PHB p.154/157/158: hound- or feline-like, four legs (MM p.154; owner decision 2026-10-07, CMB-085)
            Name = "Howler",
            ChallengeRating = "3",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticEvil, // always chaotic evil (MM p.155)
            HitDice = 6,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 21, DEX = 17, CON = 15, WIS = 14, INT = 6, CHA = 8,
            BAB = 6,
            NaturalArmorBonus = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Quills", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 12, // 60 ft.
            BaseHitDieHP = 39, // 6d8+12
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Evil", "Extraplanar", "MM35" },
            Feats = new List<string> { "Alertness", "Improved Initiative" },
            SpecialAbilities = new List<string>
            {
                "Howl (Ex): Will DC 12 after each full hour of hearing it or 1 Wisdom damage (not outsiders); no effect in combat",
                "Quills (Ex): 1d4 quill attacks with the bite in a full attack; each hit Ref DC 16 or a quill lodges, -1 on attacks, saves and checks per quill; Heal DC 20 removes it safely, else 1d6 damage",
                "Darkvision 60 ft.",
                "Skills: Climb +14, Search +7, Survival +2 (+4 when following tracks)",
                "Alignment: Chaotic Evil"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.55f, 0.22f, 0.22f, 1f),
            PanelColor = new Color(0.22f, 0.08f, 0.08f, 0.85f),
            NameColor = new Color(0.95f, 0.6f, 0.6f),
            Description = "Monster Manual howler (CR 3). Bites and strikes with its quills. Hours of its howling cost Wisdom. Fast outsider. MM 3.5e p.154."
        });
    }

    private static void RegisterSummonHellHound()
    {
        Register(new NPCDefinition
        {
            Id = "hell_hound",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Hell Hound",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil, // always lawful evil (MM p.152)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 13, DEX = 13, CON = 13, WIS = 10, INT = 6, CHA = 6,
            NaturalArmorBonus = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // Bite 1d8+1 plus 1d6 fire (fire damage is special ability)
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 22,
            Immunities = new CreatureImmunities
            {
                immuneToFire = true
            },
            DamageImmunities = new List<DamageType> { DamageType.Fire },
            CreatureTags = new List<string> { "Outsider", "Evil", "Extraplanar", "Fire", "Lawful", "SummonBase" },
            HasScent = true,
            BreathWeapon = new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Cone,
                RangeFeet = 10,
                DamageDice = 6,
                DamageCount = 2,
                DamageType = DamageType.Fire,
                SaveDC = 13,
                IsReflexSave = true,
                RechargeDice = "2d4" // MM p.151: once every 2d4 rounds
            },
            SpecialAbilities = new List<string> { "Breath weapon (10-ft. cone, 2d6 fire, Ref DC 13 half, 1/2d4 rds)", "Fiery bite (+1d6 fire)", "Immunity to fire", "Vulnerability to cold (+50%)", "Darkvision 60 ft.", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Dragon,
            SpriteColor = new Color(0.82f, 0.28f, 0.15f, 1f),
            PanelColor = new Color(0.32f, 0.08f, 0.05f, 0.85f),
            NameColor = new Color(1f, 0.65f, 0.45f),
            Description = "Hell hound (CR 3). Bite +5 (1d8+1 + 1d6 fire). Breath weapon 2d6 fire cone. Immune to fire, vulnerable to cold. MM 3.5e p.151."
        });
    }

    private static void RegisterSummonHippogriff()
    {
        Register(new NPCDefinition
        {
            Id = "hippogriff",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Hippogriff",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.152)
            HitDice = 3,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 18, DEX = 15, CON = 16, WIS = 13, INT = 2, CHA = 8,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 10, // MM p.152: 50 ft., fly 100 ft. (average)
            FlySpeedFeet = 100,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 25,
            CreatureTags = new List<string> { "Magical Beast", "SummonBase" },
            HasScent = true,
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Low-light vision", "Scent", "Fly 100 ft. (average)" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.72f, 0.62f, 0.48f, 1f),
            PanelColor = new Color(0.26f, 0.2f, 0.14f, 0.85f),
            NameColor = new Color(0.94f, 0.88f, 0.78f),
            Description = "Hippogriff. 2 claws +6 (1d4+4), bite +1 (1d8+2). Fly 100 ft. (average). +4 Spot in daylight. MM 3.5e p.152."
        });
    }

    private static void RegisterSummonHugeMonstruousCentipede()
    {
        Register(new NPCDefinition
        {
            Id = "huge_monstrous_centipede",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Huge Monstrous Centipede",
            ChallengeRating = "2",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = 6,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 17, DEX = 15, CON = 12, WIS = 10, INT = CharacterStats.NO_SCORE, CHA = 2,
            NaturalArmorBonus = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true, PoisonOnHitId = "huge_centipede_poison" }
            },
            BaseSpeed = 8, // 40 ft., climb 40 ft.
            BaseHitDieHP = 33,
            IsMindless = true,
            CreatureTags = new List<string> { "Vermin", "SummonBase" },
            Immunities = new CreatureImmunities { immuneToMindAffecting = true },
            SpecialAbilities = new List<string> { "Poison (Fort DC 14, 1d6 Dex/1d6 Dex)", "Darkvision 60 ft.", "Vermin traits (mindless)" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.45f, 0.28f, 0.22f, 1f),
            PanelColor = new Color(0.2f, 0.1f, 0.08f, 0.85f),
            NameColor = new Color(0.9f, 0.72f, 0.65f),
            Description = "Huge monstrous centipede. Bite +5 (2d6+4 + poison Fort DC 14, 1d6 Dex). 15 ft. space, 10 ft. reach. MM 3.5e p.286."
        });
    }
    
    private static void RegisterHalflingWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "halfling_warrior",
            Name = "Halfling Warrior",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            RaceName = "Halfling", // racial traits (CRE-038, CHR-019)
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = true,
            STR = 11, DEX = 13, CON = 12, WIS = 9, INT = 10, CHA = 8, // MM p.149 statblock (racial adjustments included)
            NaturalArmorBonus = 0,
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 5,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Halfling", "MM35" },
            Feats = new List<string> { "Weapon Focus (longsword)" },
            SpecialAbilities = new List<string> { "+2 morale saves vs. fear", "+1 attack with thrown/slings", "+1 size bonus to AC/attack" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("longsword", EquipSlot.MainHand),
                new EquipmentSlotPair("light_crossbow", EquipSlot.Ranged),
                // MM p.149: studded leather and a light shield (AC 16), not chainmail, which would also slow it to 15 ft
                // (PHB p.123; found re-auditing armored entries for ITM-010).
                new EquipmentSlotPair(ItemIDs.STUDDED_LEATHER, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.OffHand)
            },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Ranged,
            SpriteColor = new Color(0.85f, 0.75f, 0.55f, 1f),
            PanelColor = new Color(0.3f, 0.25f, 0.15f, 0.85f),
            NameColor = new Color(0.95f, 0.85f, 0.65f),
            Description = "Halfling Warrior (CR 1/2). Small but brave humanoid fighter. MM 3.5e p.149."
        });
    }

    private static void RegisterHarpy()
    {
        Register(new NPCDefinition
        {
            Id = "harpy",
            Name = "Harpy",
            ChallengeRating = "4",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Monstrous Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 7,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 10, DEX = 13, CON = 10, WIS = 10, INT = 7, CHA = 17,
            NaturalArmorBonus = 2,
            BaseSpeed = 4, // MM p.151: 20 ft., fly 80 ft. (average)
            FlySpeedFeet = 80,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 31,
            BAB = 7,
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Captivating Song",
                SaveDC = 16,
                IsWillSave = true,
                RangeFeet = 300,
                Effect = AuraEffectType.Fascinated,
                DurationRounds = 10,
                // MM p.150: a sonic mind-affecting charm effect
                IsMindAffecting = true,
                IsSonic = true,
                IsEnchantment = true,
                IsCharm = true,
                // MM p.150: all creatures other than harpies (allies included), and a creature that saves cannot be
                // affected again by the same harpy's song for 24 hours (batch 13 step 19, D13).
                AffectsAllCreatures = true,
                GrantsImmunityOnSave = true
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // The harpy's claws are its feet's talons (MM p.151: its full attack is the club and both claws), so the club leaves
                // them free (combat basics step 6, CMB-077).
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 3, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, UsesHand = false }
            },
            CreatureTags = new List<string> { "Monstrous Humanoid", "Darkvision60", "MM35" },
            Feats = new List<string> { "Dodge", "Flyby Attack", "Persuasive" },
            SpecialAbilities = new List<string> { "Captivating Song (Su): 300 ft., Will DC 16 or captivated (approach, no new save while singing)", "Flight: 80 ft. (average)", "Darkvision 60 ft." },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("club", EquipSlot.MainHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.55f, 0.45f, 0.4f, 1f),
            PanelColor = new Color(0.2f, 0.15f, 0.12f, 0.85f),
            NameColor = new Color(0.82f, 0.68f, 0.62f),
            Description = "Harpy (CR 4). Flying creature with captivating song that lures victims. MM 3.5e p.150."
        });
    }

    private static void RegisterHellcat()
    {
        Register(new NPCDefinition
        {
            Id = "hellcat",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Hellcat",
            ChallengeRating = "7",
            Level = 10,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 10,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 21, DEX = 19, CON = 15, WIS = 14, INT = 10, CHA = 10,
            NaturalArmorBonus = 8,
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Good,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 65,
            BAB = 10,
            HasPounce = true,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Claw",
            HasRake = true,
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false },
            HasScent = true,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // MM p.54: 2 claws +13 (1d8+6) and bite +8 (2d8+3): the claws are primary, the bite secondary.
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 8, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Evil", "Lawful", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Dodge", "Improved Initiative", "Lightning Reflexes", "Track" },
            SpecialAbilities = new List<string> { "Invisible in Light (Ex): invisible in any light brighter than darkness", "Pounce", "Improved Grab", "Rake: 2 claws 1d6+2 each (grapple)", "DR 5/good", "Resist fire 10", "Scent", "Telepathy 100 ft.", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.6f, 0.4f, 0.25f, 1f),
            PanelColor = new Color(0.22f, 0.12f, 0.06f, 0.85f),
            NameColor = new Color(0.88f, 0.62f, 0.38f),
            Description = "Hellcat (CR 7). Fiendish feline invisible in light, with pounce and rake. MM 3.5e p.54."
        });
    }

    private static void RegisterHellwaspSwarm()
    {
        Register(new NPCDefinition
        {
            Id = "hellwasp_swarm",
            Name = "Hellwasp Swarm",
            ChallengeRating = "8",
            Level = 12,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 12,
            SizeCategory = SizeCategory.Diminutive,
            IsTallCreature = false,
            STR = 1, DEX = 22, CON = 14, WIS = 13, INT = 6, CHA = 9,
            NaturalArmorBonus = 0,
            IsSwarm = true,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Magic,
            BaseSpeed = 1, // MM p.238: 5 ft., fly 40 ft. (good)
            FlySpeedFeet = 40,
            FlyManeuverability = FlyManeuverability.Good,
            BaseHitDieHP = 93,
            BAB = 12,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            Immunities = new CreatureImmunities { immuneToWeaponDamage = true },
            SwarmTraits = new SwarmTraits { SwarmDamageDice = "3d6", SwarmDamageType = DamageType.Piercing, DistractionDC = 18, HasPoison = true, PoisonId = "hellwasp_swarm_poison", AttackBypassTags = DamageBypassTag.Magic | DamageBypassTag.Evil }, // MM p.239: Fort DC 18 as printed, 1d6 Dex / 1d6 Dex
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Magical Beast", "Extraplanar", "Evil", "Swarm", CharacterStats.SwarmHiveMindTag, "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            SpecialAbilities = new List<string> { "Swarm Attack: 3d6 + poison", "Poison (Ex): DC 18 Fort, 1d6 Dex/1d6 Dex", "Distraction (Ex): DC 18 Fort or nauseated", "Inhabit (Ex): can fill and animate a dead body", "Immune to weapon damage", "DR 10/magic", "Resist fire 10", "Fly 40 ft. (good)", "Hive Mind", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Swarm, // hunts living prey (MM p.238)
            SpriteColor = new Color(0.5f, 0.35f, 0.2f, 1f),
            PanelColor = new Color(0.18f, 0.1f, 0.04f, 0.85f),
            NameColor = new Color(0.78f, 0.55f, 0.3f),
            Description = "Hellwasp Swarm (CR 8). Fiendish wasp swarm that can inhabit corpses. MM 3.5e p.238."
        });
    }

    private static void RegisterHillGiant()
    {
        Register(new NPCDefinition
        {
            Id = "hill_giant",
            Name = "Hill Giant",
            ChallengeRating = "7",
            Level = 12,
            CharacterClass = "Warrior",
            CreatureType = "Giant",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 12,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 25, DEX = 8, CON = 19, WIS = 10, INT = 6, CHA = 7,
            NaturalArmorBonus = 9,
            BaseSpeed = 8, // 40 ft base; hide armor slows it to 30 ft (MM p.123, PHB p.123, ITM-010)
            BaseHitDieHP = 102,
            BAB = 9,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Giant", "RockThrowing", "MM35" },
            Feats = new List<string> { "Cleave", "Improved Bull Rush", "Power Attack", "Improved Sunder", "Weapon Focus (greatclub)" },
            SpecialAbilities = new List<string> { "Rock Throwing (Ex): 120 ft., 2d6+7", "Rock Catching (Ex): Ref DC 20", "Low-light vision" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("greatclub", EquipSlot.MainHand),
                new EquipmentSlotPair("hide_armor", EquipSlot.Armor)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.55f, 0.45f, 0.32f, 1f),
            PanelColor = new Color(0.2f, 0.15f, 0.08f, 0.85f),
            NameColor = new Color(0.8f, 0.65f, 0.45f),
            Description = "Hill Giant (CR 7). Brutish giant with rock throwing. MM 3.5e p.123."
        });
    }

    private static void RegisterHobgoblin()
    {
        Register(new NPCDefinition
        {
            Id = "hobgoblin",
            Name = "Hobgoblin",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 13, CON = 14, WIS = 9, INT = 10, CHA = 8,
            NaturalArmorBonus = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 6,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft." },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("longsword", EquipSlot.MainHand),
                new EquipmentSlotPair("light_steel_shield", EquipSlot.OffHand),
                new EquipmentSlotPair("studded_leather", EquipSlot.Armor)
            },
            BackpackItemIds = new List<string> { "javelin" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.7f, 0.45f, 0.3f, 1f),
            PanelColor = new Color(0.25f, 0.15f, 0.08f, 0.85f),
            NameColor = new Color(0.9f, 0.6f, 0.4f),
            Description = "Hobgoblin (CR 1/2). Disciplined goblinoid warrior. MM 3.5e p.153."
        });
    }

    private static void RegisterHoundArchon()
    {
        Register(new NPCDefinition
        {
            Id = "hound_archon",
            Name = "Hound Archon",
            ChallengeRating = "4",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulGood,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 10, CON = 13, WIS = 13, INT = 10, CHA = 12,
            NaturalArmorBonus = 9,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Evil,
            SpellResistance = 16,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 33,
            BAB = 6,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Slam", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Archon", "Good", "Lawful", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Improved Initiative", "Power Attack" },
            SpecialAbilities = new List<string> { "Change Shape (Su): any canine form", MonsterSpellLikeData.Text("hound_archon"), "DR 10/evil", "SR 16", "Aura of Menace (Su): 20 ft., Will DC 16 or -2 attacks/AC/saves", "Immune to electricity/petrification", "Magic Circle Against Evil (constant)", "+4 saves vs. poison", "Scent", "Darkvision 60 ft., Low-light vision" },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("hound_archon"),
            Immunities = new CreatureImmunities { immuneToElectricity = true },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                // MM p.17: AC 19 (+9 natural), speed 40 ft; no armor (the full plate is the hound archon hero's, MM
                // p.17-18; found re-auditing armored entries for ITM-010: it slowed the archon to 30 ft).
                new EquipmentSlotPair("greatsword", EquipSlot.MainHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.7f, 0.65f, 0.5f, 1f),
            PanelColor = new Color(0.25f, 0.22f, 0.15f, 0.85f),
            NameColor = new Color(0.92f, 0.88f, 0.7f),
            Description = "Hound Archon (CR 4). Dog-headed celestial warrior with aura of menace. MM 3.5e p.16."
        });
    }

    private static void RegisterHyena()
    {
        Register(new NPCDefinition
        {
            Id = "hyena",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Hyena",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 14, DEX = 15, CON = 15, WIS = 13, INT = 2, CHA = 6,
            NaturalArmorBonus = 2,
            BaseSpeed = 10, // 50 ft
            BaseHitDieHP = 13,
            BAB = 1,
            HasTripAttack = true,
            TripAttackCheckBonus = 2, // MM p.274 trip modifier (reference only)
            TripTriggerAttackName = "Bite", // MM p.274: a bite hit trips (CMB-125)
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Trip (Ex): free trip on bite", "Scent", "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.6f, 0.52f, 0.35f, 1f),
            PanelColor = new Color(0.22f, 0.18f, 0.1f, 0.85f),
            NameColor = new Color(0.85f, 0.75f, 0.55f),
            Description = "Hyena (CR 1). Pack hunter with trip attack. MM 3.5e p.274."
        });
    }

    /// <summary>
    /// Half-Orc Warrior (CR 1/2) — Medium humanoid, Warrior 1.
    /// Based on SRD half-orc. Darkvision, orc blood.
    /// </summary>
    private static void RegisterHalfOrcWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "half_orc_warrior",
            Name = "Half-Orc Warrior",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            RaceName = "Half-Orc", // racial traits (CRE-038, CHR-019)
            CharacterAlignment = Alignment.ChaoticNeutral,
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 11, CON = 12, WIS = 9, INT = 8, CHA = 6,
            NaturalArmorBonus = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 5,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Orc", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Orc Blood" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.SCALE_MAIL, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.GREATAXE, EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.48f, 0.52f, 0.38f, 1f),
            PanelColor = new Color(0.18f, 0.2f, 0.12f, 0.85f),
            NameColor = new Color(0.72f, 0.8f, 0.58f),
            Description = "Half-Orc Warrior (CR 1/2). Rugged humanoid fighter with darkvision. SRD."
        });
    }

    /// <summary>
    /// Human Warrior (CR 1/2) — Medium humanoid, Warrior 1.
    /// SRD. Generic human soldier for encounter tables.
    /// </summary>
    private static void RegisterHumanWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "human_warrior",
            Name = "Human Warrior",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            RaceName = "Human", // racial traits (CRE-038, CHR-019)
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 11, CON = 12, WIS = 9, INT = 10, CHA = 8,
            NaturalArmorBonus = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 5,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Human", "MM35" },
            Feats = new List<string> { "Weapon Focus (longsword)", "Improved Initiative" }, // one feat at 1st level and one more for a human (PHB p.22, p.13)
            SpecialAbilities = new List<string> { "Extra skill points (human)" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.CHAIN_SHIRT, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_WOODEN, EquipSlot.LeftHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.65f, 0.58f, 0.48f, 1f),
            PanelColor = new Color(0.22f, 0.18f, 0.14f, 0.85f),
            NameColor = new Color(0.88f, 0.82f, 0.72f),
            Description = "Human Warrior (CR 1/2). Generic human soldier. SRD."
        });
    }

    /// <summary>
    /// Human Commoner (CR 1/2) — Medium humanoid, Commoner 1.
    /// SRD. Unarmed civilian for encounter tables.
    /// </summary>
    private static void RegisterHumanCommoner()
    {
        Register(new NPCDefinition
        {
            Id = "human_commoner",
            Name = "Human Commoner",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Commoner",
            CreatureType = "Humanoid",
            RaceName = "Human", // racial traits (CRE-038, CHR-019)
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 11, DEX = 10, CON = 11, WIS = 10, INT = 10, CHA = 10,
            NaturalArmorBonus = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 5, // average commoner: d4 averaged, 2 (DMG p.110), plus Toughness +3, which the total counts (CRE-041)
            BAB = 0,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Humanoid", "Human", "MM35" },
            Feats = new List<string> { "Toughness", "Alertness" }, // the second is the human bonus feat (PHB p.13)
            SpecialAbilities = new List<string> { "NPC class (Commoner)" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.CLUB, EquipSlot.RightHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.6f, 0.55f, 0.5f, 1f),
            PanelColor = new Color(0.2f, 0.18f, 0.16f, 0.85f),
            NameColor = new Color(0.82f, 0.78f, 0.72f),
            Description = "Human Commoner (CR 1/2). Civilian with club. SRD."
        });
    }

    /// <summary>
    /// Hobgoblin Warrior (CR 1/2) — Medium humanoid (goblinoid), Warrior 1.
    /// MM 3.5e p.153. Disciplined goblinoid soldier.
    /// </summary>
    private static void RegisterHobgoblinWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "hobgoblin_warrior",
            Name = "Hobgoblin Warrior",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 13, CON = 14, WIS = 10, INT = 10, CHA = 8,
            NaturalArmorBonus = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 6,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft." },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.STUDDED_LEATHER, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.6f, 0.45f, 0.3f, 1f),
            PanelColor = new Color(0.22f, 0.15f, 0.08f, 0.85f),
            NameColor = new Color(0.85f, 0.68f, 0.48f),
            Description = "Hobgoblin Warrior (CR 1/2). Disciplined goblinoid soldier. MM 3.5e p.153."
        });
    }

    /// <summary>
    /// Five-Headed Hydra (CR 4) — Huge magical beast.
    /// MM 3.5e p.155. Multiple bite attacks. Heads regrow.
    /// </summary>
    private static void RegisterHydra5Head()
    {
        Register(new NPCDefinition
        {
            Id = "hydra_5head",
            Beheading = BeheadingResult.Unaffected, // Vorpal (DMG p.226): a severed head does not kill a hydra, which dies only when every head is severed or its body is slain, MM p.155-156; head severing is not modelled; delegated RAW reading 2026-10-14, ITM-067
            IsExceptionallyStable = true, // PHB p.154/157/158: reptile-like body, legs not counted in MM p.155; stable by owner decision 2026-10-07 (CMB-085)
            Name = "Five-Headed Hydra",
            ChallengeRating = "4",
            Level = 5,
            CharacterClass = "Warrior",
            CreatureType = "MagicalBeast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 5,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = true,
            STR = 17, DEX = 12, CON = 20, WIS = 10, INT = 2, CHA = 9,
            NaturalArmorBonus = 5,
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 55, // MM p.156: 5d10+28 (55 hp), Toughness included (CRE-041)
            BAB = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 10, DamageCount = 1, Count = 5,
                    BonusDamageSource = DamageBonusSource.Strength,
                    Range = 2, IsPrimary = true
                }
            },
            CreatureTags = new List<string> { "MagicalBeast", "Darkvision60", "LowLightVision", "HasScent", "MM35" },
            Feats = new List<string> { "Combat Reflexes", "Iron Will", "Toughness" }, // MM p.156 five-headed column: Weapon Focus (bite) starts at six heads (CRE-186)
            HasScent = true,
            SpecialAbilities = new List<string>
            {
                "5 heads: 5 bite attacks per round",
                "Fast Healing 15 (regrows severed heads)",
                "Can only be killed by fire or acid to neck stumps",
                "Combat Reflexes: can make 5 AoO per round (one per head)",
                "Darkvision 60 ft., Low-light vision, Scent",
                "Swim 20 ft."
            },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.35f, 0.45f, 0.30f, 1f),
            PanelColor = new Color(0.12f, 0.18f, 0.08f, 0.85f),
            NameColor = new Color(0.55f, 0.75f, 0.45f),
            Description = "Five-Headed Hydra (CR 4). Huge reptilian beast with 5 biting heads. Regrows severed heads unless cauterized. MM 3.5e p.155."
        });
    }

    /// <summary>
    /// Seven-Headed Hydra (CR 6) — Huge magical beast.
    /// MM 3.5e p.155. More heads = more bite attacks.
    /// </summary>
    private static void RegisterHydra7Head()
    {
        Register(new NPCDefinition
        {
            Id = "hydra_7head",
            Beheading = BeheadingResult.Unaffected, // Vorpal (DMG p.226): a severed head does not kill a hydra, which dies only when every head is severed or its body is slain, MM p.155-156; head severing is not modelled; delegated RAW reading 2026-10-14, ITM-067
            IsExceptionallyStable = true, // PHB p.154/157/158: reptile-like body, legs not counted in MM p.155; stable by owner decision 2026-10-07 (CMB-085)
            Name = "Seven-Headed Hydra",
            ChallengeRating = "6",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "MagicalBeast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 7,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = true,
            STR = 19, DEX = 12, CON = 20, WIS = 10, INT = 2, CHA = 9,
            NaturalArmorBonus = 7,
            BaseSpeed = 4,
            BaseHitDieHP = 77, // MM p.156: 7d10+38 (77 hp), Toughness included (CRE-041)
            BAB = 7,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 10, DamageCount = 1, Count = 7,
                    BonusDamageSource = DamageBonusSource.Strength,
                    Range = 2, IsPrimary = true
                }
            },
            CreatureTags = new List<string> { "MagicalBeast", "Darkvision60", "LowLightVision", "HasScent", "MM35" },
            Feats = new List<string> { "Combat Reflexes", "Iron Will", "Toughness", "Weapon Focus (bite)" },
            HasScent = true,
            SpecialAbilities = new List<string>
            {
                "7 heads: 7 bite attacks per round",
                "Fast Healing 17 (regrows severed heads)",
                "Can only be killed by fire or acid to neck stumps",
                "Combat Reflexes: can make 7 AoO per round (one per head)",
                "Darkvision 60 ft., Low-light vision, Scent",
                "Swim 20 ft."
            },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.35f, 0.45f, 0.30f, 1f),
            PanelColor = new Color(0.12f, 0.18f, 0.08f, 0.85f),
            NameColor = new Color(0.55f, 0.75f, 0.45f),
            Description = "Seven-Headed Hydra (CR 6). Huge reptilian beast with 7 biting heads. More heads means more attacks. MM 3.5e p.155."
        });
    }

    /// <summary>
    /// Nine-Headed Hydra (CR 8) — Huge magical beast.
    /// MM 3.5e p.155. Maximum standard hydra variant.
    /// </summary>
    private static void RegisterHydra9Head()
    {
        Register(new NPCDefinition
        {
            Id = "hydra_9head",
            Beheading = BeheadingResult.Unaffected, // Vorpal (DMG p.226): a severed head does not kill a hydra, which dies only when every head is severed or its body is slain, MM p.155-156; head severing is not modelled; delegated RAW reading 2026-10-14, ITM-067
            IsExceptionallyStable = true, // PHB p.154/157/158: reptile-like body, legs not counted in MM p.155; stable by owner decision 2026-10-07 (CMB-085)
            Name = "Nine-Headed Hydra",
            ChallengeRating = "8",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "MagicalBeast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 9,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false, // reach 10 ft. (MM p.157)
            STR = 21, DEX = 12, CON = 20, WIS = 10, INT = 2, CHA = 9,
            NaturalArmorBonus = 10,
            BaseSpeed = 4,
            BaseHitDieHP = 97, // MM p.157: 9d10+48 (97 hp), Toughness included (CRE-041)
            BAB = 9,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 10, DamageCount = 1, Count = 9,
                    BonusDamageSource = DamageBonusSource.Strength,
                    Range = 2, IsPrimary = true
                }
            },
            RegenerationAmount = 19, // fast healing 19 (MM p.157), stored as the mephits' is: nothing suppresses it (CRE-017)
            CreatureTags = new List<string> { "MagicalBeast", "Darkvision60", "LowLightVision", "HasScent", "MM35" },
            Feats = new List<string> { "Blind-Fight", "Combat Reflexes", "Iron Will", "Toughness", "Weapon Focus (bite)" },
            HasScent = true,
            SpecialAbilities = new List<string>
            {
                "9 heads: 9 bite attacks per round",
                "Fast Healing 19 (regrows severed heads)",
                "Can only be killed by fire or acid to neck stumps",
                "Combat Reflexes: can make 9 AoO per round (one per head)",
                "Darkvision 60 ft., Low-light vision, Scent",
                "Swim 20 ft."
            },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.35f, 0.45f, 0.30f, 1f),
            PanelColor = new Color(0.12f, 0.18f, 0.08f, 0.85f),
            NameColor = new Color(0.55f, 0.75f, 0.45f),
            Description = "Nine-Headed Hydra (CR 8). Huge reptilian beast with 9 biting heads. Most dangerous standard hydra. MM 3.5e p.155."
        });
    }

    /// <summary>
    /// Hobgoblin Captain (CR 3), a batch 14 test creature (docs/designs/personalities_batch14.md step 4; registered by
    /// <see cref="RegisterPersonalityTestCreatures"/>; no DMG table maps to it). A kit of its own (chainmail,
    /// longsword, heavy steel shield; the sergeant's is better, DMG p.117) on a hobgoblin Fighter 3 (MM p.153: hobgoblin leaders tend to be fighters; a PC
    /// class level replaces its 1 racial HD, so CR = character level): the elite array arranged for a fighter who needs
    /// Int 13 for Combat Expertise (PHB p.92; Str 15, Con 14, Int 13, Dex 12, Wis 10, Cha 8; DMG p.110), then the
    /// hobgoblin's +2 Dex, +2 Con; Int 13 is the Keen tier. Four feats (1st and 3rd level, fighter bonus feats at 1st and
    /// 2nd; PHB p.37-38): Alertness, Combat Expertise, Weapon Focus (longsword), Improved Initiative. Hit points 10 + 2 x
    /// 5.5 + 3 x 3 = 30 (an elite first die at its maximum, DMG p.110, CRE-058). Behaviour AggressiveMelee, because the
    /// defensive routine swaps its target for the lowest-hp foe (AI-049). Personality Smart:0.5.
    /// </summary>
    private static void RegisterHobgoblinCaptain()
    {
        Register(new NPCDefinition
        {
            Id = "hobgoblin_captain",
            Name = "Hobgoblin Captain",
            ChallengeRating = "3",
            Level = 3,
            CharacterClass = "Fighter",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulEvil, // usually lawful evil (MM p.153)
            HitDice = 3,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 14, CON = 16, WIS = 10, INT = 13, CHA = 8,
            BAB = 3,
            BaseSpeed = 6, // 30 ft.; the chainmail slows it to 20 ft. (PHB p.123, ITM-010)
            BaseHitDieHP = 30,
            FirstHitDieMaximized = true,
            CreatureTags = new List<string> { "Humanoid", "Goblinoid" },
            Feats = new List<string> { "Alertness", "Combat Expertise", "Weapon Focus (longsword)", "Improved Initiative" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft." },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.CHAINMAIL, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN, ItemIDs.JAVELIN },
            AIBehavior = NPCAIBehavior.AggressiveMelee,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            AIPersonality = "Smart:0.5",
            SpriteColor = new Color(0.82f, 0.45f, 0.25f, 1f),
            PanelColor = new Color(0.15f, 0.15f, 0.3f, 0.85f),
            NameColor = new Color(1f, 0.8f, 0.5f),
            Description = "Hobgoblin Captain (CR 3). Batch 14 personality test creature: a smart hobgoblin fighter who picks its target. MM 3.5e p.153."
        });
    }
}
