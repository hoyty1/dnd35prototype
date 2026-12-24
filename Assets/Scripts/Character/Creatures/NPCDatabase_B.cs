using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Monster Manual creatures: B
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_B()
    {
        RegisterBadger();
        RegisterBatSwarm();
        RegisterBugbear();
        RegisterGiantBee();
        RegisterGiantBombardierBeetle();
    
        RegisterSummonBlackBear();
        RegisterSummonBison();
        RegisterSummonBoar();
        RegisterBabau();
        RegisterBarghest();
        RegisterBasilisk();
        RegisterBeardedDevil();
        RegisterBehir();
        RegisterBlackPudding();
        RegisterBlueSlaad();
        RegisterBodak();
        RegisterBralani();
        RegisterGreaterBarghest();
        RegisterBeholder();
        RegisterBulette();

    }

    private static void RegisterBadger()
    {
        Register(new NPCDefinition
        {
            Id = "badger",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Badger",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 8, DEX = 17, CON = 15, WIS = 12, INT = 2, CHA = 6,
            NaturalArmorBonus = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 2, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 3, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 6,
            BaseHitDieHP = 6,
            CreatureTags = new List<string> { "Animal", "MM35", "Burrow" },
            Feats = new List<string> { "Track", "Multiattack" }, // MM p.268: Multiattack, Track (bonus)
            BonusFeats = new List<string> { "Track" }, // MM p.268: Track is a racial bonus feat (B)
            HasScent = true,
            SpecialAbilities = new List<string> { "Low-light vision", "Scent", "Rage (as barbarian)", "Burrow 10 ft", "Skills: Escape Artist +7" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.62f, 0.55f, 0.52f, 1f),
            PanelColor = new Color(0.22f, 0.19f, 0.18f, 0.85f),
            NameColor = new Color(0.93f, 0.9f, 0.9f),
            Description = "Monster Manual badger. Tunnel-capable skirmisher with claw/claw/bite routine and rage trait."
        });
    }

    private static void RegisterBatSwarm()
    {
        Register(new NPCDefinition
        {
            Id = "bat_swarm",
            Name = "Bat Swarm",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.237-239)
            HitDice = 3,
            BaseAttackBonusOverride = 2, // Monster Manual BAB +2
            SizeCategory = SizeCategory.Large, // Swarm occupies 2×2 space in this prototype
            IsTallCreature = false,
            STR = 3, DEX = 15, CON = 10, WIS = 12, INT = 2, CHA = 4,
            NaturalArmorBonus = 0, // AC 16 = 10 +4 size +2 Dex
            BaseSpeed = 1, // MM p.237: 5 ft., fly 40 ft. (good)
            FlySpeedFeet = 40,
            FlyManeuverability = FlyManeuverability.Good,
            BaseHitDieHP = 13,
            CreatureTags = new List<string> { "Animal", "Swarm", "MM35" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            IsSwarm = true,
            CanMakeAttacksOfOpportunity = false,
            Immunities = ImmunityPresets.SwarmImmunities(),
            SwarmTraits = new SwarmTraits
            {
                IsSwarm = true,
                SwarmDamageDice = "1d6",
                SwarmDamageType = DamageType.Piercing,
                DistractionDC = 11,
                HasWounding = true
            },
            SpecialAbilities = new List<string>
            {
                "Swarm attack (1d6)",
                "Distraction (Fort DC 11)",
                "Wounding (a living creature it damages bleeds 1 hp per round until a DC 10 Heal check or healing magic)",
                "Blindsense 20 ft",
                "Fly 40 ft (good)",
                "Swarm traits",
                "Alignment: True Neutral"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Swarm,
            SpriteColor = new Color(0.3f, 0.3f, 0.34f, 1f),
            PanelColor = new Color(0.12f, 0.12f, 0.16f, 0.85f),
            NameColor = new Color(0.86f, 0.86f, 0.92f),
            Description = "Monster Manual bat swarm. Diminutive animal swarm with blindsense, distraction, and wounding blood-loss pressure."
        });
    }

    /// <summary>
    /// Bugbear (CR 2) — MM 3.5e p.29. Goblinoid brute with natural armor and stealth.
    /// 3d8+3 HP (16), morningstar 1d8+2 or javelin 1d6+2. AC 17 (+1 Dex, +3 natural, +2 leather, +1 shield).
    /// </summary>
    private static void RegisterBugbear()
    {
        Register(new NPCDefinition
        {
            Id = "bugbear",
            Name = "Bugbear",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil, // usually chaotic evil (MM p.29)
            ClassLevelsAreRacialHitDice = true, // 3 humanoid racial HD, not warrior levels (MM p.29, p.310)
            HitDice = 3,
            BABOverride = BABProgression.Medium,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 12, CON = 13, WIS = 10, INT = 10, CHA = 9,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            BaseSpeed = 6,
            BaseHitDieHP = 16,
            HasScent = true,
            CreatureTags = new List<string> { "Humanoid", "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness", "Weapon Focus (morningstar)" }, // MM p.29
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Scent" },
            EquipmentIds = new List<EquipmentSlotPair> // MM p.29
            {
                new EquipmentSlotPair("morningstar", EquipSlot.MainHand),
                new EquipmentSlotPair("shield_light_wooden", EquipSlot.OffHand),
                new EquipmentSlotPair("leather_armor", EquipSlot.Armor)
            },
            BackpackItemIds = new List<string> { "javelin" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.62f, 0.48f, 0.32f, 1f),
            PanelColor = new Color(0.25f, 0.18f, 0.1f, 0.85f),
            NameColor = new Color(0.9f, 0.75f, 0.55f),
            Description = "Bugbear (CR 2). Stealthy goblinoid brute. Morningstar +5 (1d8+2). Darkvision, scent. MM 3.5e p.29."
        });
    }

    private static void RegisterGiantBee()
    {
        Register(new NPCDefinition
        {
            Id = "giant_bee",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Bee",
            ChallengeRating = "1",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            // MM p.284: Str 11, Dex 14, Con 11, Int -, Wis 12, Cha 9; AC 14 (+2 Dex, +2 natural); 3d8 (13 hp); no feats.
            STR = 11, DEX = 14, CON = 11, WIS = 12, INT = CharacterStats.NO_SCORE, CHA = 9,
            BAB = 2,
            NaturalArmorBonus = 2,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Sting",
                    DamageDice = 4,
                    DamageCount = 1,
                    Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthOneAndHalf,
                    Range = 1,
                    IsPrimary = true,
                    PoisonOnHitId = "giant_bee_poison"
                }
            },
            BaseSpeed = 4, // MM p.284: 20 ft., fly 80 ft. (good)
            FlySpeedFeet = 80,
            FlyManeuverability = FlyManeuverability.Good,
            BaseHitDieHP = 13, // 3d8
            IsMindless = true,
            Immunities = ImmunityPresets.MindlessImmunities(),
            CreatureTags = new List<string> { "Vermin", "MM35" },
            SpecialAbilities = new List<string>
            {
                "Poison (Fort DC 11; initial 1d4 Con; secondary 1d4 Con)",
                "Fly 80 ft (good)",
                "Darkvision 60 ft",
                "Vermin traits",
                "Mindless"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.95f, 0.78f, 0.2f, 1f),
            PanelColor = new Color(0.24f, 0.18f, 0.06f, 0.85f),
            NameColor = new Color(1f, 0.92f, 0.62f),
            Description = "Monster Manual giant bee. Flying vermin whose sting deals Constitution damage (MM p.284); a bee that stings successfully dies, which is not modelled yet (CRE-065)."
        });
    }

    private static void RegisterGiantBombardierBeetle()
    {
        // MM p.285: 2d8 HD, Con 14. The acid spray's DC is Constitution-based: 10 + half its HD + its Con modifier = 13.
        const int beetleHitDice = 2;
        const int beetleCon = 14;
        Register(new NPCDefinition
        {
            Id = "giant_bombardier_beetle",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Bombardier Beetle",
            ChallengeRating = "2",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = beetleHitDice,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 13, DEX = 10, CON = beetleCon, WIS = 10, INT = 1, CHA = 9,
            BAB = 2,
            NaturalArmorBonus = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 6,
            BaseHitDieHP = 13,
            // Acid Spray (Ex), MM p.285: when attacked or disturbed, once per round, a 10-ft cone; Fortitude DC 13 or
            // 1d4+2 acid (a success negates). A reaction that costs no action (MM p.315, D1), resolved by
            // GameManager.AttackedReactions.cs (ResolveAcidSpray), never by the generic breath executor.
            BreathWeapon = new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Cone,
                RangeFeet = 10,
                DamageDice = 4,
                DamageCount = 1,
                DamageBonus = 2,
                DamageType = DamageType.Acid,
                SaveDC = 10 + beetleHitDice / 2 + (beetleCon - 10) / 2,
                SaveType = SavingThrowType.Fortitude,
                SaveNegates = true,
                OncePerRound = true,
                RechargeRounds = 0
            },
            CreatureTags = new List<string> { "Vermin", "MM35" },
            SpecialAbilities = new List<string>
            {
                "Acid Spray (when attacked or disturbed, once per round: 10-ft cone, 1d4+2 acid, Fortitude DC 13 negates)",
                "Darkvision 60 ft",
                "Vermin traits",
                "Mindless"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.48f, 0.28f, 0.16f, 1f),
            PanelColor = new Color(0.16f, 0.1f, 0.06f, 0.85f),
            NameColor = new Color(0.92f, 0.8f, 0.62f),
            Description = "Monster Manual giant bombardier beetle. Armored vermin that sprays boiling acid in a short cone."
        });
    }



    private static void RegisterSummonBlackBear()
    {
        Register(new NPCDefinition
        {
            Id = "black_bear",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Black Bear",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 19, DEX = 13, CON = 15, WIS = 12, INT = 2, CHA = 6,
            NaturalArmorBonus = 2,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 19,
            CreatureTags = new List<string> { "Animal", "SummonBase" },
            HasScent = true,
            SpecialAbilities = new List<string> { "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.28f, 0.2f, 0.13f, 1f),
            PanelColor = new Color(0.14f, 0.09f, 0.06f, 0.85f),
            NameColor = new Color(0.9f, 0.78f, 0.62f),
            Description = "Black bear. 2 claws +6 (1d4+4), bite +1 (1d6+2). +4 racial Swim. MM 3.5e p.269."
        });
    }

    private static void RegisterSummonBison()
    {
        Register(new NPCDefinition
        {
            Id = "bison",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Bison",
            ChallengeRating = "2",
            Level = 5,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 5,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 22, DEX = 10, CON = 16, WIS = 11, INT = 2, CHA = 4,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Gore", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 37,
            CreatureTags = new List<string> { "Animal", "SummonBase" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            HasScent = true,
            SpecialAbilities = new List<string> { "Stampede (1d12 per 5 bison, Ref DC 18 half)", "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.55f, 0.42f, 0.28f, 1f),
            PanelColor = new Color(0.22f, 0.16f, 0.1f, 0.85f),
            NameColor = new Color(0.92f, 0.82f, 0.68f),
            Description = "Bison. Gore +8 (1d8+9). Stampede ability. MM 3.5e p.270."
        });
    }

    private static void RegisterSummonBoar()
    {
        Register(new NPCDefinition
        {
            Id = "boar",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Boar",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 15, DEX = 10, CON = 17, WIS = 13, INT = 2, CHA = 4,
            NaturalArmorBonus = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Gore", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 25,
            CreatureTags = new List<string> { "Animal", "SummonBase" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            HasScent = true,
            SpecialAbilities = new List<string> { "Ferocity (fights below 0 hp until −10)", "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.52f, 0.38f, 0.3f, 1f),
            PanelColor = new Color(0.2f, 0.14f, 0.1f, 0.85f),
            NameColor = new Color(0.9f, 0.8f, 0.72f),
            Description = "Boar with ferocity — continues fighting below 0 HP until −10. Gore +4 (1d8+3). MM 3.5e p.270."
        });
    }
    
    private static void RegisterBabau()
    {
        Register(new NPCDefinition
        {
            Id = "babau",
            Name = "Babau",
            ChallengeRating = "6",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 7,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 21, DEX = 12, CON = 20, WIS = 13, INT = 14, CHA = 16,
            NaturalArmorBonus = 8,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.ColdIron | DamageBypassTag.Good,
            SpellResistance = 14,
            BaseSpeed = 6,
            BaseHitDieHP = 66,
            BAB = 7,
            Immunities = new CreatureImmunities { immuneToElectricity = true, immuneToPoison = true },
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Evil", "Extraplanar", "Tanarri", "Telepathy100", "Darkvision60", "MM35" },
            Feats = new List<string> { "Cleave", "Multiattack", "Power Attack" },
            SpecialAbilities = new List<string> { "Protective Slime (Su): 1d8 acid to melee attackers/weapons", "Sneak Attack +2d6", "DR 10/cold iron or good", "SR 14", "Immune to electricity/poison", "Resist acid 10, cold 10, fire 10", MonsterSpellLikeData.Text("babau"), "Telepathy 100 ft.", "Darkvision 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("babau"),
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.35f, 0.25f, 0.3f, 1f),
            PanelColor = new Color(0.12f, 0.06f, 0.08f, 0.85f),
            NameColor = new Color(0.6f, 0.4f, 0.5f),
            Description = "Babau (CR 6). Skeletal demon assassin with protective acid slime and sneak attack. MM 3.5e p.40."
        });
    }

    private static void RegisterBarghest()
    {
        Register(new NPCDefinition
        {
            Id = "barghest",
            IsExceptionallyStable = false, // stable only in wolf form (owner decision 2026-10-07, CMB-085); the data is the natural goblin-wolf hybrid form (bite and claws, MM p.22-23) and Change Shape is text only, so no +4
            Name = "Barghest",
            ChallengeRating = "4",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 17, DEX = 15, CON = 13, WIS = 14, INT = 14, CHA = 14,
            NaturalArmorBonus = 6,
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Magic,
            BaseSpeed = 6,
            BaseHitDieHP = 33,
            BAB = 6,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Evil", "Lawful", "Extraplanar", "Shapechanger", "Darkvision60", "MM35" },
            Feats = new List<string> { "Combat Reflexes", "Improved Initiative" },
            SpecialAbilities = new List<string> { "Feed (Su): devour corpse of HD 0-3 creature, gains growth", "Change Shape (Su): goblin or wolf form", "DR 5/magic", MonsterSpellLikeData.Text("barghest"), "Scent", "Darkvision 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("barghest"),
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.35f, 0.3f, 0.25f, 1f),
            PanelColor = new Color(0.1f, 0.08f, 0.06f, 0.85f),
            NameColor = new Color(0.6f, 0.5f, 0.4f),
            Description = "Barghest (CR 4). Fiendish wolf-goblin shapechanger that grows by feeding. MM 3.5e p.22."
        });
    }

    private static void RegisterBasilisk()
    {
        Register(new NPCDefinition
        {
            Id = "basilisk",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Basilisk",
            ChallengeRating = "5",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 15, DEX = 8, CON = 15, WIS = 12, INT = 2, CHA = 11,
            NaturalArmorBonus = 7,
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 45,
            BAB = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Petrifying Gaze",
                SaveDC = 13,
                IsWillSave = false, // Fort save
                RangeFeet = 30,
                Effect = AuraEffectType.Petrified,
                DurationRounds = 999, // Permanent
                IsGaze = true // MM p.24, p.309: each looker saves at its own turn start (GazeRules, batch 16 step 12)
            },
            CreatureTags = new List<string> { "Magical Beast", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Blind-Fight", "Great Fortitude" },
            SpecialAbilities = new List<string> { "Petrifying Gaze (Su): 30 ft., Fort DC 13 or permanently turned to stone", "Darkvision 60 ft.", "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.5f, 0.52f, 0.42f, 1f),
            PanelColor = new Color(0.18f, 0.2f, 0.12f, 0.85f),
            NameColor = new Color(0.75f, 0.78f, 0.62f),
            Description = "Basilisk (CR 5). Eight-legged reptile with petrifying gaze. MM 3.5e p.23."
        });
    }

    private static void RegisterBeardedDevil()
    {
        Register(new NPCDefinition
        {
            Id = "bearded_devil",
            Name = "Bearded Devil",
            ChallengeRating = "5",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 15, CON = 17, WIS = 10, INT = 6, CHA = 10,
            NaturalArmorBonus = 7,
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Silver | DamageBypassTag.Good,
            SpellResistance = 17,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 45,
            BAB = 6,
            Immunities = new CreatureImmunities { immuneToFire = true, immuneToPoison = true },
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 10 }
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Outsider", "Evil", "Lawful", "Extraplanar", "Baatezu", "Darkvision60", "MM35" },
            Feats = new List<string> { "Improved Initiative", "Power Attack" },
            SpecialAbilities = new List<string> { "Infernal Wound (Su): glaive wound bleeds 2 HP/round (DC 16 Heal or Heal spell to stop)", "Beard (Ex): touch attack, DC 16 Fort or devil chills disease", "Battle Frenzy (Ex): +4 Str for 6 rounds, 1/day", "DR 5/silver or good", "SR 17", "Immune to fire/poison", "Resist acid 10, cold 10", MonsterSpellLikeData.Text("bearded_devil"), "See in Darkness (Su)", "Telepathy 100 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("bearded_devil"),
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("glaive", EquipSlot.MainHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.5f, 0.3f, 0.25f, 1f),
            PanelColor = new Color(0.2f, 0.08f, 0.05f, 0.85f),
            NameColor = new Color(0.78f, 0.45f, 0.38f),
            Description = "Bearded Devil (CR 5). Glaive-wielding devil with infernal wounds and disease. MM 3.5e p.52."
        });
    }

    private static void RegisterBehir()
    {
        Register(new NPCDefinition
        {
            Id = "behir",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Behir",
            ChallengeRating = "8",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 9,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 26, DEX = 13, CON = 21, WIS = 14, INT = 7, CHA = 12,
            NaturalArmorBonus = 8,
            BaseSpeed = 8, // 40 ft, climb 15 ft
            BaseHitDieHP = 94,
            BAB = 9,
            HasImprovedGrab = true,
            ImprovedGrabMaxTargetSize = SizeCategory.Colossal, // MM p.25: a behir grabs a creature of any size
            ImprovedGrabTriggerAttackName = "Bite",
            HasScent = true,
            HasRake = true,
            // MM p.25: six claws, +15, 1d4+4: half the Strength bonus (+8).
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 4, DamageCount = 1, Count = 6, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false },
            Immunities = new CreatureImmunities { immuneToElectricity = true },
            BreathWeapon = new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Line,
                RangeFeet = 20,
                DamageDice = 6,
                DamageCount = 7,
                DamageType = DamageType.Electricity,
                SaveDC = 19,
                IsReflexSave = true,
                RechargeRounds = 10 // MM p.25: once every 10 rounds
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 3, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Magical Beast", "Darkvision60", "MM35" },
            Feats = new List<string> { "Cleave", "Power Attack", "Track", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            SpecialAbilities = new List<string> { "Breath Weapon (Su): 20 ft. line, 7d6 electricity, Ref DC 19 half", "Improved Grab", "Constrict 2d8+8", "Rake: 6 claws 1d4+4 each (grapple)", "Swallow Whole: bite → grapple → swallow, 2d8+8 crush + 8 acid/round", "Immune to electricity", "Scent", "Can't be tripped", "Darkvision 60 ft., Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            SpriteColor = new Color(0.3f, 0.4f, 0.55f, 1f),
            PanelColor = new Color(0.08f, 0.14f, 0.22f, 0.85f),
            NameColor = new Color(0.5f, 0.65f, 0.82f),
            Description = "Behir (CR 8). Huge serpentine beast with lightning breath and swallow whole. MM 3.5e p.25."
        });
    }

    private static void RegisterBlackPudding()
    {
        Register(new NPCDefinition
        {
            Id = "black_pudding",
            Name = "Black Pudding",
            ChallengeRating = "7",
            Level = 10,
            CharacterClass = "Warrior",
            CreatureType = "Ooze",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 10,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 17, DEX = 1, CON = 22, WIS = 1, INT = 0, CHA = 1,
            NaturalArmorBonus = 0,
            IsMindless = true,
            BaseSpeed = 4, // 20 ft, climb 20 ft
            BaseHitDieHP = 115,
            BAB = 7,
            HasImprovedGrab = true,
            ImprovedGrabTriggerAttackName = "Slam",
            Immunities = new CreatureImmunities
            {
                immuneToMindAffecting = true,
                immuneToCriticalHits = true,
                immuneToSneakAttack = true
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Slam", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 3, IsPrimary = true, BonusElementalDamageDice = 6, BonusElementalDamageCount = 2, BonusElementalDamageType = DamageType.Acid }
            },
            CreatureTags = new List<string> { "Ooze", "Blindsight60", "MM35" },
            Feats = new List<string>(),
            SpecialAbilities = new List<string> { "Acid (Ex): dissolves organic and metal, 21 dmg to wood/metal per round of contact", "Improved Grab", "Constrict 2d6+4 + 2d6 acid", "Split (Ex): slashing/piercing splits into two smaller puddings", "Blindsight 60 ft.", "Ooze traits (mindless, immune to crits/sneak/mind-affecting)", "Climb 20 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.1f, 0.1f, 0.12f, 0.9f),
            PanelColor = new Color(0.03f, 0.03f, 0.05f, 0.85f),
            NameColor = new Color(0.25f, 0.25f, 0.32f),
            Description = "Black Pudding (CR 7). Huge acidic ooze that splits when cut. MM 3.5e p.201."
        });
    }

    private static void RegisterBlueSlaad()
    {
        Register(new NPCDefinition
        {
            Id = "blue_slaad",
            Name = "Blue Slaad",
            ChallengeRating = "8",
            Level = 8,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticNeutral,
            HitDice = 8,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 19, DEX = 15, CON = 19, WIS = 6, INT = 6, CHA = 10,
            NaturalArmorBonus = 7,
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Lawful,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Electricity, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 5 }
            },
            SpellResistance = 19,
            BaseSpeed = 6,
            BaseHitDieHP = 68,
            BAB = 8,
            HasPounce = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 2, Count = 4, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Dodge", "Mobility", "Multiattack" },
            SpecialAbilities = new List<string> { "Pounce (Ex): full attack on charge", "Chaos Phage (Su): claw hit, DC 18 Fort or infected; transforms to red slaad in 1d4 weeks", MonsterSpellLikeData.Text("blue_slaad"), "Summon Slaad: 40% chance 1 blue slaad", "DR 5/lawful", "SR 19", "Fast Healing 5", "Resist acid 5, cold 5, electricity 5, fire 5", "Darkvision 60 ft.", "Telepathy 100 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("blue_slaad"),
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.2f, 0.3f, 0.7f, 1f),
            PanelColor = new Color(0.04f, 0.08f, 0.28f, 0.85f),
            NameColor = new Color(0.35f, 0.48f, 0.95f),
            Description = "Blue Slaad (CR 8). Slaad that spreads chaos phage via claw rakes. MM 3.5e p.229."
        });
    }

    private static void RegisterBodak()
    {
        Register(new NPCDefinition
        {
            Id = "bodak",
            Name = "Bodak",
            ChallengeRating = "8",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 9,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 15, CON = CharacterStats.NO_SCORE, WIS = 12, INT = 6, CHA = 12,
            NaturalArmorBonus = 8,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.ColdIron,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 58,
            BAB = 4,
            Immunities = new CreatureImmunities { immuneToElectricity = true },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Slam", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            // Death Gaze (Su): death, 30 ft., Fortitude DC 15 negates, a death effect (MM p.28); each creature that looks at the
            // bodak saves at the start of its own turn (GazeRules, MM p.309; batch 16 step 12, CRE-112). A humanoid slain by it
            // rising as a bodak 24 hours later is outside the encounter.
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Death Gaze",
                SaveDC = 15,
                IsWillSave = false, // Fortitude
                RangeFeet = 30,
                Effect = AuraEffectType.Death,
                DurationRounds = 0,
                IsGaze = true
            },
            CreatureTags = new List<string> { "Undead", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Dodge", "Improved Initiative", "Toughness", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            SpecialAbilities = new List<string> { "Death Gaze (Su): 30 ft., Fort DC 15 negates or die; humanoids slain rise as bodaks in 24 hours", "DR 10/cold iron", "Resist acid 10, fire 10", "Immune to electricity", "Vulnerable to sunlight (1 HP damage/round)", "Darkvision 60 ft.", "Undead traits" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadBrute,
            SpriteColor = new Color(0.25f, 0.2f, 0.3f, 1f),
            PanelColor = new Color(0.08f, 0.06f, 0.12f, 0.85f),
            NameColor = new Color(0.5f, 0.4f, 0.65f),
            Description = "Bodak (CR 8). Undead with death gaze that kills on failed Fort save. MM 3.5e p.28."
        });
    }

    private static void RegisterBralani()
    {
        Register(new NPCDefinition
        {
            Id = "bralani",
            Name = "Bralani",
            ChallengeRating = "6",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticGood,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 17, DEX = 18, CON = 17, WIS = 14, INT = 13, CHA = 14,
            NaturalArmorBonus = 6,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.ColdIron | DamageBypassTag.Evil,
            SpellResistance = 17,
            BaseSpeed = 8, // MM p.93: 40 ft., fly 100 ft. (perfect)
            FlySpeedFeet = 100,
            FlyManeuverability = FlyManeuverability.Perfect,
            FliesWithoutWings = true,
            BaseHitDieHP = 45,
            BAB = 6,
            Immunities = new CreatureImmunities { immuneToElectricity = true },
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }
            },
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Good", "Extraplanar", "Eladrin", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Blind-Fight", "Improved Initiative" },
            SpecialAbilities = new List<string> { "Whirlwind Blast (Su), whirlwind form only: 20-ft. line, 3d6, Ref DC 16 half", "Alternate Form: whirlwind or humanoid", "Tongues (Su): constant", "DR 10/cold iron or evil", "SR 17", "Immune to electricity/petrification", "Resist cold 10, fire 10", MonsterSpellLikeData.Text("bralani"), "Darkvision 60 ft., Low-light vision" },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("bralani"),
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("scimitar", EquipSlot.MainHand),
                new EquipmentSlotPair("composite_longbow", EquipSlot.Ranged)
            },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Ranged,
            SpriteColor = new Color(0.5f, 0.65f, 0.8f, 1f),
            PanelColor = new Color(0.15f, 0.22f, 0.3f, 0.85f),
            NameColor = new Color(0.7f, 0.85f, 0.95f),
            Description = "Bralani (CR 6). Wind eladrin that shifts between humanoid and whirlwind forms. MM 3.5e p.93."
        });
    }

    private static void RegisterGreaterBarghest()
    {
        Register(new NPCDefinition
        {
            Id = "greater_barghest",
            IsExceptionallyStable = false, // stable only in dire wolf form (owner decision 2026-10-07, CMB-085); the data is the natural goblin-wolf hybrid form (bite and claws, MM p.22-23) and Change Shape is text only, so no +4
            Name = "Greater Barghest",
            ChallengeRating = "7",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 9,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 23, DEX = 15, CON = 17, WIS = 18, INT = 18, CHA = 18,
            NaturalArmorBonus = 9,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Magic,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 67,
            BAB = 9,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Evil", "Lawful", "Extraplanar", "Shapechanger", "Darkvision60", "MM35" },
            Feats = new List<string> { "Combat Casting", "Combat Reflexes", "Improved Initiative" },
            SpecialAbilities = new List<string> { "Feed (Su): as barghest but HD 0-8", "Change Shape (Su): goblin or dire wolf form", "DR 10/magic", MonsterSpellLikeData.Text("greater_barghest"), "Scent", "Darkvision 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("greater_barghest"),
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.3f, 0.25f, 0.2f, 1f),
            PanelColor = new Color(0.08f, 0.06f, 0.04f, 0.85f),
            NameColor = new Color(0.55f, 0.45f, 0.35f),
            Description = "Greater Barghest (CR 7). Fully grown fiendish wolf with at-will charm monster. MM 3.5e p.23."
        });
    }

    /// <summary>
    /// Beholder (CR 13) — Large aberration.
    /// MM 3.5e p.26. 11d8+44 HP (93), bite 2d4, 10 eye rays + central antimagic cone.
    /// NOTE: Eye rays are complex unique abilities — each is a different spell-like effect.
    /// The existing AuraAbilityDefinition is used for the central eye's antimagic cone (150 ft).
    /// Individual eye ray effects (charm, disintegrate, flesh to stone, etc.) are documented
    /// in SpecialAbilities. Full eye ray targeting would require a dedicated EyeRaySystem.
    /// The existing gauth entry (NPCDatabase_G.cs) uses a similar pattern for its 6 eye stalks.
    /// </summary>
    private static void RegisterBeholder()
    {
        Register(new NPCDefinition
        {
            Id = "beholder",
            Beheading = BeheadingResult.NoHead, // Vorpal (DMG p.226): a single orb with eyestalks, no head apart from the body, MM p.26; delegated RAW reading 2026-10-14, ITM-067
            Name = "Beholder",
            ChallengeRating = "13",
            Level = 11,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 11,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 10, DEX = 14, CON = 18, WIS = 15, INT = 17, CHA = 15,
            NaturalArmorBonus = 15,
            BaseSpeed = 1, // MM p.26: 5 ft., fly 20 ft. (good)
            FlySpeedFeet = 20,
            FlyManeuverability = FlyManeuverability.Good,
            FliesWithoutWings = true,
            BaseHitDieHP = 93,
            BAB = 8,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 4, DamageCount = 2, Count = 1,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true
                }
            },
            // NOTE: Central eye projects a 150-ft antimagic cone (suppresses all magic).
            // Eye rays fire up to 3 per round at different targets within 150 ft.
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Antimagic Cone",
                SaveDC = 0, // No save — suppresses magic in area
                IsWillSave = false,
                RangeFeet = 150,
                Effect = AuraEffectType.Frightened, // Placeholder — real effect is antimagic
                DurationRounds = 0
            },
            CreatureTags = new List<string> { "Aberration", "AllAroundVision", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Flyby Attack", "Great Fortitude", "Improved Initiative", "Iron Will" },
            SpecialAbilities = new List<string>
            {
                "Antimagic Cone (Su): central eye, 150-ft. cone, suppresses all magic",
                "Eye Rays (Su): 10 eye stalks, each different effect, 3 rays/round at different targets (150 ft range):",
                "  1. Charm Monster (Will DC 17)", "  2. Charm Person (Will DC 17)", "  3. Disintegrate (Fort DC 17, 5d6)",
                "  4. Fear (Will DC 17)", "  5. Finger of Death (Fort DC 17)", "  6. Flesh to Stone (Fort DC 17)",
                "  7. Inflict Moderate Wounds (DC 17, 2d8+10)", "  8. Sleep (Will DC 17, single target)",
                "  9. Slow (Will DC 17)", "  10. Telekinesis (Will DC 17, 325 lb)",
                "All-Around Vision: +4 Search, cannot be flanked",
                "Fly 20 ft. (good)", "Darkvision 60 ft."
            },
            AIBehavior = NPCAIBehavior.Ranged,
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.5f, 0.3f, 0.5f, 1f),
            PanelColor = new Color(0.2f, 0.08f, 0.2f, 0.85f),
            NameColor = new Color(0.9f, 0.5f, 0.9f),
            Description = "Beholder (CR 13). Iconic aberration with antimagic central eye and 10 eye rays. MM 3.5e p.26."
        });
    }

    /// <summary>
    /// Bulette (CR 7) — Huge magical beast ("land shark").
    /// MM 3.5e p.30. 9d10+45 HP (94), bite 2d8+8, 2 claws 2d6+4.
    /// Leap: can jump 10 ft high, land on targets for extra damage.
    /// Tremorsense 60 ft. Burrows 10 ft.
    /// </summary>
    private static void RegisterBulette()
    {
        Register(new NPCDefinition
        {
            Id = "bulette",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Bulette",
            ChallengeRating = "7",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.30)
            HitDice = 9,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 27, DEX = 15, CON = 20, WIS = 13, INT = 2, CHA = 6,
            NaturalArmorBonus = 12,
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 94,
            BAB = 9,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true
                },
                new NaturalAttackDefinition
                {
                    Name = "Claw", DamageDice = 6, DamageCount = 2, Count = 2,
                    BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false
                }
            },
            CreatureTags = new List<string> { "MagicalBeast", "Burrowing", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Iron Will", "Track", "Weapon Focus (bite)" },
            SpecialAbilities = new List<string> { "Leap (Ex): jump up to 10 ft. high, land on targets for 4d6+16 damage (Ref DC 22 to avoid)", "Tremorsense 60 ft.", "Darkvision 60 ft., Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.55f, 0.5f, 0.4f, 1f),
            PanelColor = new Color(0.2f, 0.18f, 0.12f, 0.85f),
            NameColor = new Color(0.85f, 0.75f, 0.55f),
            Description = "Bulette (CR 7). Land shark that burrows and leaps on prey. Tremorsense. MM 3.5e p.30."
        });
    }

}
