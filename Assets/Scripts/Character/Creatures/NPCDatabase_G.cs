using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Monster Manual creatures: G
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_G()
    {
        RegisterGargoyle();
        RegisterGelatinousCube();
        RegisterGiantCentipede();
        RegisterGiantRat();
        RegisterGnoll();
        RegisterGoblin();
        RegisterGiantOwl();
        RegisterGiantWasp();
        RegisterGiantPrayingMantis();
        RegisterNobleDjinni();
        RegisterGhast();
        RegisterGhoul();
        RegisterGiantConstrictorSnake();
        RegisterGiantStagBeetle();
        RegisterGiantWorkerAnt();
        RegisterGibberingMouther();
        RegisterGorgon();
        RegisterGrayOoze();
        RegisterGreaterShadow();
        RegisterGreenSlaad();
        RegisterGrick();
        RegisterGrimlock();
        RegisterGreenHag();
        RegisterGauth();
        RegisterGoblinWarrior();
        RegisterGirallon();
        RegisterGhost();
        RegisterGiantCrocodile();
    }

    // ════════════════════════════════════════════════════════════
    //  Noble Djinni — MM p.114–115
    //  Outsider (Air, Extraplanar), Large, CR 5
    //  Used by Ring of Djinni Calling (DMG p.232, Sprint 2)
    //  7d8+14 HD (45 HP), AC 16 (-1 size, +3 Dex, +4 natural)
    //  2 slams +10 melee (1d8+6), Fly 60 ft (perfect)
    //  Str 18, Dex 17, Con 14, Int 14, Wis 15, Cha 15
    //  Fort +7, Ref +8, Will +7
    //  Immune: Acid. Telepathy 100 ft. Plane Shift at will.
    // ════════════════════════════════════════════════════════════
    private static void RegisterNobleDjinni()
    {
        Register(new NPCDefinition
        {
            Id = "noble_djinni",
            Name = "Noble Djinni",
            ChallengeRating = "5",
            Level = 7,
            CharacterClass = "Outsider",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticGood, // always chaotic good (MM p.114)
            HitDice = 7,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 18, DEX = 17, CON = 14, WIS = 15, INT = 14, CHA = 15,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Slam",
                    DamageDice = 8,
                    DamageCount = 1,
                    Count = 2, // Two slams in full attack
                    BonusDamageSource = DamageBonusSource.Strength,
                    Range = 2, // 10 ft reach for Large
                    IsPrimary = true
                }
            },
            BaseSpeed = 4, // MM p.114: 20 ft., fly 60 ft. (perfect)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Perfect,
            FliesWithoutWings = true,
            BaseHitDieHP = 45,
            BAB = 7,
            SpellResistance = 0,
            CreatureTags = new List<string> { "Outsider", "Air", "Extraplanar", "Summoned", "Darkvision60", "MM35" },
            Feats = new List<string> { "Combat Casting", "Combat Reflexes", "Dodge", "Improved Initiative" },
            SpecialAbilities = new List<string>
            {
                "Air Mastery: +1 attack/damage vs airborne, -4 vs grounded",
                "Whirlwind (Su): 10-70 ft high, 2d6+4 damage, Ref DC 18",
                "Telepathy 100 ft",
                MonsterSpellLikeData.Text("djinni"), // a noble has the djinni's list (MM p.114-115)
                "Immunity: Acid",
                "Darkvision 60 ft",
                "Fort +7, Ref +8, Will +7"
            },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("djinni"),
            DamageImmunities = new List<DamageType> { DamageType.Acid },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.6f, 0.8f, 1.0f, 1f), // Airy blue
            PanelColor = new Color(0.15f, 0.2f, 0.35f, 0.85f),
            NameColor = new Color(0.8f, 0.9f, 1.0f),
            Description = "A Noble Djinni (MM p.114), an air genie summoned by the Ring of Djinni Calling. Large outsider with 7 HD, powerful melee slams, whirlwind ability, and various spell-like abilities. AC 16 (-1 size, +3 Dex, +4 natural). Fort +7, Ref +8, Will +7."
        });
    }

    /// <summary>
    /// Gargoyle (CR 4) — MM 3.5e p.113. Flying stone creature with DR 10/magic.
    /// 4d8+19 HP (37), 2 claws 1d4+2, bite 1d6+2, gore 1d6+2. Freeze ability.
    /// </summary>
    private static void RegisterGargoyle()
    {
        Register(new NPCDefinition
        {
            Id = "gargoyle",
            Name = "Gargoyle",
            ChallengeRating = "4",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Monstrous Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil, // usually chaotic evil (MM p.113)
            MaterialComposition = MaterialComposition.Stone,
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 14, CON = 18, WIS = 11, INT = 6, CHA = 7,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false },
                new NaturalAttackDefinition { Name = "Gore", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // MM p.113: 40 ft., fly 60 ft. (average)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 37,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Magic,
            CreatureTags = new List<string> { "Monstrous Humanoid", "Earth", "MM35" },
            Feats = new List<string> { "Multiattack", "Toughness" },
            SpecialAbilities = new List<string> { "DR 10/magic", "Darkvision 60 ft.", "Freeze (appear as statue)", "Fly 60 ft. (average)" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.55f, 0.55f, 0.58f, 1f),
            PanelColor = new Color(0.2f, 0.2f, 0.22f, 0.85f),
            NameColor = new Color(0.8f, 0.8f, 0.85f),
            Description = "Gargoyle (CR 4). Stone flyer with 4 natural attacks and DR 10/magic. Claw/claw/bite/gore. MM 3.5e p.113."
        });
    }

    /// <summary>
    /// Gelatinous Cube (CR 3) — MM 3.5e p.201. Transparent ooze with engulf, paralysis, acid.
    /// 4d10+20 HP (42), slam 1d6+1 + acid 1d6 + paralysis DC 13.
    /// </summary>
    private static void RegisterGelatinousCube()
    {
        Register(new NPCDefinition
        {
            Id = "gelatinous_cube",
            Name = "Gelatinous Cube",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Ooze",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.201)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 10, DEX = 1, CON = 26, WIS = 1, INT = 0, CHA = 1,
            NaturalArmorBonus = 0,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Slam", DamageDice = 6, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true,
                    ParalysisOnHitDC = 13, ParalysisOnHitDurationRounds = 4,
                    BonusElementalDamageDice = 6, BonusElementalDamageCount = 1, BonusElementalDamageType = DamageType.Acid
                }
            },
            BaseSpeed = 3, // 15 ft.
            BaseHitDieHP = 42,
            IsMindless = true,
            DamageImmunities = new List<DamageType> { DamageType.Electricity },
            Engulf = new EngulfDefinition
            {
                ReflexSaveDC = 13,
                DamagePerRound = 6, // 1d6 acid
                DamageType = DamageType.Acid,
                ParalysisDC = 13,
                ParalysisDurationRounds = 4,
                EscapeDC = 12
            },
            // It fills its squares to 15 ft.: no creature moves past it, Tumble included (PHB p.148, combat basics step 14).
            CreatureTags = new List<string> { "Ooze", "MM35", CharacterStats.FillsSpaceTag },
            Feats = new List<string>(),
            SpecialAbilities = new List<string> { "Blindsight 60 ft.", "Transparent", "Engulf (DC 13 Ref)", "Paralysis (DC 13 Fort, 3d6 rounds)", "Acid 1d6", "Immunity to electricity", "Mindless" },
            AIProfileArchetype = NPCAIProfileArchetype.None,
            SpriteColor = new Color(0.65f, 0.85f, 0.65f, 0.5f),
            PanelColor = new Color(0.15f, 0.3f, 0.15f, 0.85f),
            NameColor = new Color(0.7f, 1f, 0.7f),
            Description = "Gelatinous Cube (CR 3). Transparent ooze. Slam + acid + paralysis. Engulf. MM 3.5e p.201."
        });
    }

    /// <summary>
    /// Giant Centipede, Medium (CR 1/2) — MM 3.5e p.286. Vermin with poison bite.
    /// 1d8 HP (4), bite 1d6-1 + poison (Fort DC 10, 1d3 Dex).
    /// </summary>
    private static void RegisterGiantCentipede()
    {
        Register(new NPCDefinition
        {
            Id = "giant_centipede",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Centipede",
            ChallengeRating = "1/2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 9, DEX = 15, CON = 10, WIS = 10, INT = 0, CHA = 2,
            NaturalArmorBonus = 2,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = true,
                    PoisonOnHitId = "medium_centipede_poison"
                }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 4,
            IsMindless = true,
            CreatureTags = new List<string> { "Vermin", "MM35" },
            Feats = new List<string> { "Weapon Finesse" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Poison (DC 10 Fort, 1d3 Dex/1d3 Dex)", "Climb 40 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.52f, 0.35f, 0.22f, 1f),
            PanelColor = new Color(0.2f, 0.12f, 0.06f, 0.85f),
            NameColor = new Color(0.85f, 0.65f, 0.45f),
            Description = "Giant centipede (CR 1/2). Venomous vermin with Dex-damaging poison. MM 3.5e p.286."
        });
    }

    /// <summary>
    /// Giant Rat (CR 1/3) — Custom. Essentially a re-skin of dire rat, slightly weaker.
    /// 1d8+1 HP (5), bite 1d4+1. Simpler than dire rat (no disease).
    /// </summary>
    private static void RegisterGiantRat()
    {
        Register(new NPCDefinition
        {
            Id = "giant_rat",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Rat",
            ChallengeRating = "1/3",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 10, DEX = 15, CON = 12, WIS = 12, INT = 1, CHA = 4,
            NaturalArmorBonus = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 6, // 30 ft, climb 20 ft
            BaseHitDieHP = 5,
            HasScent = true,
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Weapon Finesse" },
            SpecialAbilities = new List<string> { "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.5f, 0.45f, 0.4f, 1f),
            PanelColor = new Color(0.18f, 0.16f, 0.14f, 0.85f),
            NameColor = new Color(0.85f, 0.8f, 0.75f),
            Description = "Giant rat (CR 1/3). Small vermin-like animal. Bite +1 (1d4). Low-light vision, scent."
        });
    }

    /// <summary>
    /// Gnoll (CR 1) — MM 3.5e p.130. Hyena-headed humanoid with battleaxe.
    /// 2d8+2 HP (11), battleaxe 1d8+2 or shortbow 1d6. AC 15 (+1 Dex, +1 natural, +2 leather, +1 shield).
    /// </summary>
    private static void RegisterGnoll()
    {
        Register(new NPCDefinition
        {
            Id = "gnoll",
            Name = "Gnoll",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil, // usually chaotic evil (MM p.130)
            ClassLevelsAreRacialHitDice = true, // 2 humanoid racial HD, not warrior levels (MM p.130, p.310)
            EntryWeaponIds = new List<string> { "battleaxe", "shortbow" }, // MM p.130; attacks through the battleaxe stand-in
            EntryArmorCategory = ArmorCategory.Light, // leather armor and heavy steel shield (MM p.130), not carried
            HitDice = 2,
            BABOverride = BABProgression.Medium,
            // A humanoid's good save varies (MM p.310); this one has good Fortitude, not the usual Reflex (gnoll: Fort +4 at CON 13, MM p.130; CRE-004).
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 15, DEX = 10, CON = 13, WIS = 11, INT = 8, CHA = 8,
            NaturalArmorBonus = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Battleaxe", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, PhysicalDamageTypes = DamageBypassTag.Slashing } // weapon stand-in: battleaxe, PHB p.116
            },
            BaseSpeed = 6,
            BaseHitDieHP = 11,
            CreatureTags = new List<string> { "Humanoid", "Gnoll", "MM35" },
            Feats = new List<string> { "Power Attack" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.7f, 0.58f, 0.4f, 1f),
            PanelColor = new Color(0.28f, 0.22f, 0.13f, 0.85f),
            NameColor = new Color(0.95f, 0.82f, 0.6f),
            Description = "Gnoll (CR 1). Hyena-headed warrior. Battleaxe +3 (1d8+2). Darkvision 60 ft. MM 3.5e p.130."
        });
    }

    private static void RegisterGoblin()
    {
        Register(new NPCDefinition
        {
            Id = "goblin",
            Name = "Goblin",
            ChallengeRating = "1/3",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // usually neutral evil (MM p.133)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 11, DEX = 13, CON = 12, WIS = 9, INT = 10, CHA = 6,
            BaseSpeed = 6, // 30 ft.
            BaseHitDieHP = 5,
            CreatureTags = new List<string> { "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string>
            {
                "Darkvision 60 ft",
                "Usually neutral evil",
                "Skills: Ride +4",
                "Attack: Morningstar +2 melee (1d6) or javelin +3 ranged (1d4, 30 ft.)"
            },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.56f, 0.78f, 0.28f, 1f),
            PanelColor = new Color(0.33f, 0.1f, 0.1f, 0.85f),
            NameColor = new Color(0.95f, 0.45f, 0.45f),
            Description = "Monster Manual goblin. Small goblinoid skirmisher with shield, morningstar, and javelin."
        });
    }

    /// <summary>
    /// Giant Owl (CR 3) — Large magical beast, INT 10, fly 70 ft (average).
    /// MM 3.5e p.205. 4 HD, superior low-light vision.
    /// </summary>
    private static void RegisterGiantOwl()
    {
        Register(new NPCDefinition
        {
            Id = "giant_owl",
            Name = "Giant Owl",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.NeutralGood, // usually neutral good (MM p.205)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 18, DEX = 17, CON = 12, WIS = 14, INT = 10, CHA = 10,
            BAB = 4,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 2, // MM p.205: 10 ft., fly 70 ft. (average)
            FlySpeedFeet = 70,
            FlyManeuverability = FlyManeuverability.Average,
            BaseHitDieHP = 26, // 4d10+4
            CreatureTags = new List<string> { "Magical Beast", "MM35" },
            Feats = new List<string> { "Alertness", "Wingover" },
            SpecialAbilities = new List<string>
            {
                "Superior low-light vision (5x human)",
                "Fly 70 ft. (average)",
                "Darkvision 60 ft.",
                "Languages: Common, Sylvan (understands but cannot speak)",
                "Skills: Knowledge (nature) +2",
                "Alignment: Neutral Good"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.7f, 0.65f, 0.55f, 1f),
            PanelColor = new Color(0.2f, 0.18f, 0.13f, 0.85f),
            NameColor = new Color(0.96f, 0.92f, 0.84f),
            Description = "Monster Manual giant owl (CR 3). Intelligent magical beast with exceptional hearing, silent flight, and superior low-light vision. MM 3.5e p.205."
        });
    }

    /// <summary>
    /// Giant Wasp (CR 3) — Large vermin with poison sting and flight.
    /// MM 3.5e p.285. 5 HD, fly 60 ft (good).
    /// </summary>
    private static void RegisterGiantWasp()
    {
        Register(new NPCDefinition
        {
            Id = "giant_wasp",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Wasp",
            ChallengeRating = "3",
            Level = 5,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = 5,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 18, DEX = 12, CON = 21, WIS = 13, INT = CharacterStats.NO_SCORE, CHA = 11,
            BAB = 3,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Sting", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true, PoisonOnHitId = "giant_wasp_poison" }
            },
            BaseSpeed = 4, // MM p.285: 20 ft., fly 60 ft. (good)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Good,
            BaseHitDieHP = 32, // 5d8+10
            IsMindless = true,
            Immunities = ImmunityPresets.MindlessImmunities(),
            CreatureTags = new List<string> { "Vermin", "MM35" },
            SpecialAbilities = new List<string>
            {
                "Poison (Fort DC 18; initial 1d6 Dex; secondary 1d6 Dex)",
                "Fly 60 ft. (good)",
                "Darkvision 60 ft.",
                "Vermin traits (mindless)",
                "Alignment: True Neutral"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.85f, 0.78f, 0.2f, 1f),
            PanelColor = new Color(0.28f, 0.24f, 0.06f, 0.85f),
            NameColor = new Color(1f, 0.95f, 0.6f),
            Description = "Monster Manual giant wasp (CR 3). Sting +6 (1d6+6 + poison Fort DC 18, 1d6 Dex). Fly 60 ft. (good). MM 3.5e p.285."
        });
    }

    /// <summary>
    /// Giant Praying Mantis (CR 3) — Large vermin with improved grab.
    /// MM 3.5e p.285. 4 HD.
    /// </summary>
    private static void RegisterGiantPrayingMantis()
    {
        Register(new NPCDefinition
        {
            Id = "giant_praying_mantis",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Praying Mantis",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.284)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 19, DEX = 12, CON = 17, WIS = 14, INT = CharacterStats.NO_SCORE, CHA = 11,
            BAB = 3,
            NaturalArmorBonus = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claws", DamageDice = 8, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 4, // MM p.285: 20 ft., fly 40 ft. (poor)
            FlySpeedFeet = 40,
            FlyManeuverability = FlyManeuverability.Poor,
            BaseHitDieHP = 30, // 4d8+12
            IsMindless = true,
            HasImprovedGrab = true,
            ImprovedGrabTriggerAttackName = "Claws",
            Immunities = ImmunityPresets.MindlessImmunities(),
            CreatureTags = new List<string> { "Vermin", "MM35" },
            SpecialAbilities = new List<string>
            {
                "Improved Grab (claw attacks)",
                "Squeeze (1d8+4 damage per round on grappled foe)",
                "Fly 40 ft. (poor)",
                "Darkvision 60 ft.",
                "Vermin traits (mindless)",
                "Alignment: True Neutral"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.35f, 0.68f, 0.28f, 1f),
            PanelColor = new Color(0.12f, 0.24f, 0.09f, 0.85f),
            NameColor = new Color(0.8f, 0.95f, 0.72f),
            Description = "Monster Manual giant praying mantis (CR 3). Claws +6 (1d8+4), improved grab, squeeze. Ambush predator with camouflage. MM 3.5e p.285."
        });
    }
    private static void RegisterGhast()
    {
        Register(new NPCDefinition
        {
            Id = "ghast",
            Name = "Ghast",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 17, DEX = 15, CON = CharacterStats.NO_SCORE, WIS = 14, INT = 13, CHA = 16,
            NaturalArmorBonus = 5,
            BaseSpeed = 6,
            BaseHitDieHP = 29,
            BAB = 2,
            // Stench (Ex), MM p.119: living creatures within 10 ft., Fortitude DC 15 (Cha-based) or sickened 1d6+4 minutes;
            // a save gives 24-hour immunity to this ghast's stench; poison immunity and resistance apply (batch 16 step 14).
            Stench = new StenchDefinition { SaveDC = 15, DcAbility = AbilityType.CHA, RangeFeet = 10, DurationDiceCount = 1, DurationDieSides = 6, DurationBonus = 4, RoundsPerUnit = 10 },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, ParalysisOnHitDC = 15, ParalysisOnHitDurationRounds = 4, HasDiseaseOnHit = true, DiseaseOnHitType = DiseaseType.GhoulFever },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false, ParalysisOnHitDC = 15, ParalysisOnHitDurationRounds = 4 }
            },
            CreatureTags = new List<string> { "Undead", "Darkvision60", "MM35" },
            Feats = new List<string> { "Multiattack", "Toughness" },
            SpecialAbilities = new List<string> { "Ghoul Fever (Su): bite, DC 14 Fort, 1 day incubation, 1d3 Con + 1d3 Dex", "Paralysis (Su): DC 15 Fort, 1d4+1 rounds (elves NOT immune)", "Stench (Ex): 10 ft., DC 15 Fort or sickened 1d6+4 min", "Darkvision 60 ft.", "Undead traits", "+2 turn resistance" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadTactical,
            SpriteColor = new Color(0.4f, 0.48f, 0.38f, 1f),
            PanelColor = new Color(0.12f, 0.16f, 0.1f, 0.85f),
            NameColor = new Color(0.65f, 0.78f, 0.6f),
            Description = "Ghast (CR 3). Advanced ghoul with stench aura, paralysis affects even elves. MM 3.5e p.119."
        });
    }

    private static void RegisterGhoul()
    {
        Register(new NPCDefinition
        {
            Id = "ghoul",
            Name = "Ghoul",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 15, CON = CharacterStats.NO_SCORE, WIS = 14, INT = 13, CHA = 12,
            NaturalArmorBonus = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 13,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, ParalysisOnHitDC = 14, ParalysisOnHitDurationRounds = 4, HasDiseaseOnHit = true, DiseaseOnHitType = DiseaseType.GhoulFever },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 3, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false, ParalysisOnHitDC = 14, ParalysisOnHitDurationRounds = 4 }
            },
            CreatureTags = new List<string> { "Undead", "Darkvision60", "MM35" },
            Feats = new List<string> { "Multiattack" },
            SpecialAbilities = new List<string> { "Ghoul Fever (Su): bite, DC 14 Fort, 1 day incubation, 1d3 Con + 1d3 Dex", "Paralysis (Su): DC 14 Fort, 1d4+1 rounds, elves immune", "Darkvision 60 ft.", "Undead traits", "+2 turn resistance" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadTactical,
            SpriteColor = new Color(0.45f, 0.5f, 0.42f, 1f),
            PanelColor = new Color(0.15f, 0.18f, 0.12f, 0.85f),
            NameColor = new Color(0.7f, 0.8f, 0.65f),
            Description = "Ghoul (CR 1). Undead with paralysing bite and claws. Ghoul fever. MM 3.5e p.118."
        });
    }

    private static void RegisterGiantConstrictorSnake()
    {
        Register(new NPCDefinition
        {
            Id = "giant_constrictor_snake",
            Name = "Giant Constrictor Snake",
            ChallengeRating = "5",
            Level = 11,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 11,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 25, DEX = 17, CON = 13, WIS = 12, INT = 1, CHA = 2,
            NaturalArmorBonus = 4,
            BaseSpeed = 4, // 20 ft, climb 20 ft, swim 20 ft
            BaseHitDieHP = 63, // MM p.280: 11d8+14 (63 hp), Toughness included (CRE-041)
            BAB = 8,
            HasImprovedGrab = true,
            ImprovedGrabTriggerAttackName = "Bite",
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 3, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness", "Endurance", "Skill Focus (Hide)", "Toughness" },
            SpecialAbilities = new List<string> { "Improved Grab", "Constrict 1d8+10", "Scent", "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            SpriteColor = new Color(0.4f, 0.45f, 0.3f, 1f),
            PanelColor = new Color(0.12f, 0.15f, 0.06f, 0.85f),
            NameColor = new Color(0.62f, 0.7f, 0.48f),
            Description = "Giant Constrictor Snake (CR 5). Massive snake with constrict. MM 3.5e p.279."
        });
    }

    private static void RegisterGiantStagBeetle()
    {
        Register(new NPCDefinition
        {
            Id = "giant_stag_beetle",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Stag Beetle",
            ChallengeRating = "4",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 7,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 23, DEX = 10, CON = 17, WIS = 10, INT = 0, CHA = 9,
            NaturalArmorBonus = 10,
            IsMindless = true,
            BaseSpeed = 4, // 20 ft
            BaseHitDieHP = 52,
            BAB = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 4, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 2, IsPrimary = true }
            },
            Immunities = new CreatureImmunities { immuneToMindAffecting = true },
            CreatureTags = new List<string> { "Vermin", "Darkvision60", "MM35" },
            Feats = new List<string>(),
            SpecialAbilities = new List<string> { "Trample (Ex): 2d8+3, Ref DC 19 half", "Vermin traits (mindless)", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.3f, 0.28f, 0.22f, 1f),
            PanelColor = new Color(0.08f, 0.06f, 0.03f, 0.85f),
            NameColor = new Color(0.5f, 0.45f, 0.35f),
            Description = "Giant Stag Beetle (CR 4). Large beetle with crushing mandibles. MM 3.5e p.285."
        });
    }

    private static void RegisterGiantWorkerAnt()
    {
        Register(new NPCDefinition
        {
            Id = "giant_worker_ant",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Worker Ant",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 12, DEX = 10, CON = 10, WIS = 11, INT = 0, CHA = 9,
            NaturalArmorBonus = 7,
            IsMindless = true,
            BaseSpeed = 10, // 50 ft, climb 20 ft
            BaseHitDieHP = 9,
            BAB = 1,
            HasImprovedGrab = true,
            ImprovedGrabTriggerAttackName = "Bite",
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            Immunities = new CreatureImmunities { immuneToMindAffecting = true },
            CreatureTags = new List<string> { "Vermin", "Darkvision60", "MM35" },
            Feats = new List<string> { "Track" },
            BonusFeats = new List<string> { "Track" }, // MM p.284: Track is a racial bonus feat (B)
            SpecialAbilities = new List<string> { "Improved Grab", "Acid Sting: 1d4+1 acid (workers have reduced sting)", "Vermin traits (mindless)", "Scent", "Darkvision 60 ft.", "Climb 20 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.35f, 0.25f, 0.15f, 1f),
            PanelColor = new Color(0.1f, 0.06f, 0.02f, 0.85f),
            NameColor = new Color(0.58f, 0.42f, 0.25f),
            Description = "Giant Worker Ant (CR 1). Hive-dwelling vermin with improved grab. MM 3.5e p.284."
        });
    }

    private static void RegisterGibberingMouther()
    {
        Register(new NPCDefinition
        {
            Id = "gibbering_mouther",
            Beheading = BeheadingResult.NoHead, // Vorpal (DMG p.226): an amorphous mass of eyes and mouths, MM p.126; delegated RAW reading 2026-10-14, ITM-067
            Name = "Gibbering Mouther",
            ChallengeRating = "5",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 10, DEX = 13, CON = 22, WIS = 13, INT = 4, CHA = 13,
            NaturalArmorBonus = 8, // MM p.126: AC 19 = 10 + 1 Dex + 8 natural
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Bludgeoning,
            BaseSpeed = 2, // 10 ft, swim 20 ft
            BaseHitDieHP = 42,
            BAB = 3,
            HasImprovedGrab = true,
            ImprovedGrabMaxTargetSize = SizeCategory.Medium, // MM p.126: a mouther grabs Medium or smaller
            ImprovedGrabTriggerAttackName = "Bite",
            
            // ── Aura: Gibbering (Su) — MM p.126 ──
            // 60-ft spread, Will DC 13 (Cha-based: 10 + 2 HD + 1 CHA mod = 13)
            // Confusion for 1d2 rounds. Sonic mind-affecting compulsion.
            // Successful save grants 24-hour immunity.
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Gibbering",
                SaveDC = 13,
                IsWillSave = true,
                RangeFeet = 60,
                Effect = AuraEffectType.Confused,
                DurationRounds = 1,        // Fallback; overridden by DurationDice
                DurationDice = 2,           // 1d2 rounds per MM
                GrantsImmunityOnSave = true, // 24-hour immunity on successful save
                IsMindAffecting = true,      // Sonic mind-affecting compulsion
                IsSonic = true,
                IsEnchantment = true,
                AffectsAllCreatures = true   // MM p.126: all creatures other than mouthers, allies included (D13)
            },
            
            // ── Ranged Special: Spittle (Ex) — MM p.126 ──
            // Free action each round, one target within 30 ft.
            // Ranged touch attack, 1d4 acid damage.
            // On EVERY hit: Fort DC 18 (Con-based: 10 + 2 HD + 6 CON mod = 18) or blinded 1d4 rounds.
            // Eyeless creatures immune to blindness but not acid.
            RangedSpecialAttack = new RangedSpecialAttackDefinition
            {
                Name = "Spittle",
                RangeFeet = 30,
                IsRangedTouchAttack = true,
                DamageDice = 4,             // 1d4 acid
                DamageCount = 1,
                DamageType = DamageType.Acid,
                CooldownRounds = 0,         // Free action each round
                IsFreeAction = true,        // MM p.126: Spittle is a free action, fires every round
                OnHitStatusEffectType = "Blinded",
                OnHitSaveDC = 18,           // Fort DC 18 (Constitution-based)
                OnHitDurationRounds = 2,    // Fallback; overridden by OnHitDurationDice
                OnHitDurationDice = 4,      // 1d4 rounds per MM
                OnHitOnCritOnly = false,    // Blindness on EVERY hit, not just crits
                OnHitSaveIsFortitude = true  // Fortitude save, not Will
            },
            
            // ── Terrain: Ground Manipulation (Su) — MM p.126 ──
            // At will, standard action. Adjacent squares only (5 ft).
            // Ground becomes quicksand-like. Others must take move-equivalent action or become mired.
            TerrainManipulation = new TerrainManipulationDefinition
            {
                Name = "Ground Manipulation",
                RadiusFeet = 5,             // Adjacent squares only per MM (was incorrectly 10)
                EffectType = TerrainEffectType.DifficultTerrain,
                DamagePerRound = 0,
                SetupRounds = 0,            // Instant on earth/sand; stone takes 2 rounds (not modeled)
                DurationRounds = 10,
                FollowsCaster = true
            },
            
            // ── Blood Drain (Ex) — MM p.126 ──
            // Swallowed opponents only: 1d4 points of Constitution damage each round (automatic). Not triggered by a pin
            // (OnPin false): swallow whole is not built (CRE-328; batch 16 step 14).
            BloodDrain = new BloodDrainDefinition
            {
                Name = "Blood Drain",
                AbilityDrainAmount = 1,     // Fallback; overridden by AbilityDrainDice
                AbilityDrainDice = 4,       // 1d4 CON per MM
                AbilityType = "Constitution",
                IsAbilityDamage = true      // MM p.126: Constitution damage, not drain
            },
            
            // ── Engulf (Ex) — MM p.126 ──
            // Successful grapple check required. Medium or smaller; holds 1 Medium or 2 Small creatures.
            // Engulfs within amorphous body, enables Blood Drain (1d4 Con a round), its only per-round effect.
            // No escape check: a swallowed creature cuts its way out by dealing 5 damage to the mouther (not modelled, CMB-024).
            Engulf = new EngulfDefinition
            {
                ReflexSaveDC = 13,          // Not in the MM: the save of the game's one engulf rule (CRE-078)
                DamagePerRound = 0,         // None in the MM; see BloodDrain
                EscapeDC = 0                // None in the MM
            },
            
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 1, DamageCount = 1, Count = 6, BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Aberration", "Amorphous", "Darkvision60", "MM35" },
            Feats = new List<string> { "Lightning Reflexes", "Weapon Finesse" },
            SpecialAbilities = new List<string> { 
                "Gibbering (Su): 60 ft. spread, Will DC 13 or confused 1d2 rounds; sonic mind-affecting compulsion; 24-hr immunity on save", 
                "Spittle (Ex): 30 ft. ranged touch, 1d4 acid; Fort DC 18 or blinded 1d4 rounds (every hit)", 
                "Ground Manipulation (Su): adjacent squares, quicksand-like; move action or mired (pinned)", 
                "Improved Grab (Ex): on bite hit vs Medium or smaller, free action grapple",
                "Blood Drain (Ex): 1d4 CON damage/round (swallowed opponents only)", 
                "Engulf (Ex): grapple check, Medium or smaller; cut out with 5 dmg",
                "DR 5/bludgeoning", 
                "Amorphous (Ex): immune to critical hits, cannot be flanked", 
                "Darkvision 60 ft." 
            },
            Immunities = new CreatureImmunities 
            { 
                immuneToCriticalHits = true,
                immuneToSneakAttack = true   // Amorphous: no discernible anatomy, cannot be flanked
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.55f, 0.35f, 0.4f, 1f),
            PanelColor = new Color(0.2f, 0.1f, 0.12f, 0.85f),
            NameColor = new Color(0.82f, 0.55f, 0.6f),
            Description = "Gibbering Mouther (CR 5). Mass of eyes and mouths that confuses and engulfs prey. MM 3.5e p.126. Uses spittle ranged attacks, creates bog terrain, and drains CON while grappling."
        });
    }

    private static void RegisterGorgon()
    {
        Register(new NPCDefinition
        {
            Id = "gorgon",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Gorgon",
            ChallengeRating = "8",
            Level = 8,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 8,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 21, DEX = 12, CON = 21, WIS = 12, INT = 2, CHA = 9,
            NaturalArmorBonus = 10,
            BaseSpeed = 6,
            BaseHitDieHP = 84,
            BAB = 8,
            HasScent = true,
            BreathWeapon = new BreathWeaponDefinition
            {
                Shape = BreathWeaponShape.Cone,
                RangeFeet = 60,
                DamageDice = 0, // No damage: the breath petrifies (FailedSaveEffect)
                DamageCount = 0,
                DamageType = DamageType.Force, // unused: no damage dice
                SaveDC = 19,
                IsReflexSave = false, // Fort save
                SaveNegates = true,   // MM p.138: Fortitude DC 19 or be turned to stone permanently
                ModeName = "petrifying breath",
                FailedSaveEffect = BreathEffect.Petrification(), // batch 16 step 10, CRE-077
                RechargeDice = "1d4", // MM p.138: once every 1d4 rounds,
                UsesPerDay = 5        // but no more than five times per day
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Gore", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 2, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Magical Beast", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Iron Will" },
            SpecialAbilities = new List<string> { "Breath Weapon (Su): 60 ft. cone, Fort DC 19 or petrified (permanent)", "Trample (Ex): 1d8+7, Ref DC 19 to halve", "Scent", "Darkvision 60 ft., Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.4f, 0.42f, 0.45f, 1f),
            PanelColor = new Color(0.12f, 0.14f, 0.16f, 0.85f),
            NameColor = new Color(0.65f, 0.68f, 0.72f),
            Description = "Gorgon (CR 8). Iron-skinned bull with petrifying breath. MM 3.5e p.137."
        });
    }

    private static void RegisterGrayOoze()
    {
        Register(new NPCDefinition
        {
            Id = "gray_ooze",
            Name = "Gray Ooze",
            ChallengeRating = "4",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Ooze",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 12, DEX = 1, CON = 21, WIS = 1, INT = 0, CHA = 1,
            NaturalArmorBonus = 0,
            IsMindless = true,
            BaseSpeed = 2, // 10 ft
            BaseHitDieHP = 31,
            BAB = 2,
            Immunities = new CreatureImmunities
            {
                immuneToFire = true,
                immuneToCold = true,
                immuneToMindAffecting = true,
                immuneToCriticalHits = true,
                immuneToSneakAttack = true
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Slam", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, BonusElementalDamageDice = 6, BonusElementalDamageCount = 1, BonusElementalDamageType = DamageType.Acid }
            },
            CreatureTags = new List<string> { "Ooze", "Transparent", "Blindsight60", "MM35" },
            Feats = new List<string>(),
            SpecialAbilities = new List<string> { "Acid (Ex): dissolves metal and organic on contact", "Transparent (Ex): DC 15 Spot to notice, surprise on failure", "Improved Grab", "Constrict 1d6+1 + 1d6 acid", "Immune to fire/cold", "Blindsight 60 ft.", "Ooze traits (mindless, immune to crits/sneak/mind-affecting)" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.5f, 0.5f, 0.48f, 0.7f),
            PanelColor = new Color(0.18f, 0.18f, 0.16f, 0.85f),
            NameColor = new Color(0.75f, 0.75f, 0.7f),
            Description = "Gray Ooze (CR 4). Transparent acidic ooze that dissolves metal. MM 3.5e p.202."
        });
    }

    private static void RegisterGreaterShadow()
    {
        Register(new NPCDefinition
        {
            Id = "greater_shadow",
            Name = "Greater Shadow",
            ChallengeRating = "8",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 9,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = CharacterStats.NO_SCORE, DEX = 16, CON = CharacterStats.NO_SCORE, WIS = 12, INT = 6, CHA = 14,
            NaturalArmorBonus = 0,
            IsIncorporeal = true,
            BaseSpeed = 0, // MM p.221: no land speed, fly 40 ft. (good)
            FlySpeedFeet = 40,
            FlyManeuverability = FlyManeuverability.Good,
            FliesWithoutWings = true,
            BaseHitDieHP = 58,
            BAB = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Incorporeal Touch", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = true, AbilityDrainType = AbilityType.STR, AbilityDrainAmount = 8 }
            },
            CreatureTags = new List<string> { "Undead", "Incorporeal", "Darkvision60", "MM35" },
            Feats = new List<string> { "Dodge", "Improved Initiative", "Mobility", "Spring Attack", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            SpecialAbilities = new List<string> { "Strength Damage (Su): 1d8 STR per touch", "Create Spawn (Su): humanoids reduced to 0 STR become shadows", "Incorporeal", "+2 turn resistance", "Darkvision 60 ft.", "Fly 40 ft. (good)" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.15f, 0.15f, 0.2f, 0.5f),
            PanelColor = new Color(0.05f, 0.05f, 0.1f, 0.85f),
            NameColor = new Color(0.4f, 0.4f, 0.55f),
            Description = "Greater Shadow (CR 8). Advanced incorporeal undead draining 1d8 STR per touch. MM 3.5e p.221."
        });
    }

    private static void RegisterGreenSlaad()
    {
        Register(new NPCDefinition
        {
            Id = "green_slaad",
            Name = "Green Slaad",
            ChallengeRating = "9",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.ChaoticNeutral,
            HitDice = 9,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 23, DEX = 13, CON = 19, WIS = 10, INT = 10, CHA = 12, // MM p.230
            NaturalArmorBonus = 13,
            Immunities = new CreatureImmunities { immuneToSonic = true }, // MM p.230
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Electricity, Amount = 5 },
                new DamageResistanceEntry { Type = DamageType.Fire, Amount = 5 }
            },
            RegenerationAmount = 5, // Fast healing 5 (MM p.230), stored as the mephits' is (CRE-017)
            BaseSpeed = 6,
            BaseHitDieHP = 76,
            BAB = 9,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // MM p.230: 2 claws +14 (1d6+6) and bite +12 (2d8+3): the claws are primary, the bite secondary (Multiattack).
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Outsider", "Chaotic", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Cleave", "Improved Initiative", "Multiattack", "Power Attack" },
            SpecialAbilities = new List<string> { "Change Shape (Su): any Medium or Large humanoid form", MonsterSpellLikeData.Text("green_slaad"), "Fast Healing 5", "Immune to sonic", "Resist acid 5, cold 5, electricity 5, fire 5", "Summon Slaad (Sp): 2/day, 40% chance 1 green slaad", "Darkvision 60 ft." },
            // The MM's spell-like abilities as data (MonsterSpellLikeData), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("green_slaad"),
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.2f, 0.6f, 0.25f, 1f),
            PanelColor = new Color(0.04f, 0.22f, 0.06f, 0.85f),
            NameColor = new Color(0.35f, 0.85f, 0.4f),
            Description = "Green Slaad (CR 9). Intelligent shapeshifting slaad with spell-like abilities. MM 3.5e p.230."
        });
    }

    private static void RegisterGrick()
    {
        Register(new NPCDefinition
        {
            Id = "grick",
            Name = "Grick",
            ChallengeRating = "3",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 14, DEX = 14, CON = 13, WIS = 14, INT = 3, CHA = 5,
            NaturalArmorBonus = 4,
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Magic,
            BaseSpeed = 6,
            BaseHitDieHP = 11,
            BAB = 1,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Tentacle", DamageDice = 4, DamageCount = 1, Count = 4, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 3, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Aberration", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Track" },
            SpecialAbilities = new List<string> { "DR 10/magic", "Scent", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.4f, 0.42f, 0.38f, 1f),
            PanelColor = new Color(0.12f, 0.14f, 0.1f, 0.85f),
            NameColor = new Color(0.65f, 0.68f, 0.6f),
            Description = "Grick (CR 3). Worm-like aberration with DR 10/magic and four tentacles. MM 3.5e p.139."
        });
    }

    private static void RegisterGrimlock()
    {
        Register(new NPCDefinition
        {
            Id = "grimlock",
            Name = "Grimlock",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Monstrous Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // often neutral evil (MM p.140)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 16, DEX = 13, CON = 13, WIS = 8, INT = 10, CHA = 6,
            NaturalArmorBonus = 3,
            BaseSpeed = 6,
            BaseHitDieHP = 11,
            BAB = 2,
            HasScent = true,
            Immunities = new CreatureImmunities { immuneToGaze = true }, // MM p.140: immune to gaze attacks (GazeRules, batch 16 step 12)
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Monstrous Humanoid", "Blindsight40", "Sightless", "MM35" }, // blind (MM p.140): Mirror Image cannot fool it (MirrorImageRules.SightlessTag)
            Feats = new List<string> { "Alertness", "Track" },
            SpecialAbilities = new List<string> { "Blindsight 40 ft.", "Immune to gaze attacks/visual effects/illusions", "Scent" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("battleaxe", EquipSlot.MainHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.55f, 0.52f, 0.5f, 1f),
            PanelColor = new Color(0.2f, 0.18f, 0.16f, 0.85f),
            NameColor = new Color(0.8f, 0.75f, 0.7f),
            Description = "Grimlock (CR 1). Blind monstrous humanoid with blindsight 40 ft. MM 3.5e p.140."
        });
    }

    /// <summary>
    /// Green Hag (CR 5) — Medium monstrous humanoid.
    /// MM 3.5e p.143. Spell-like abilities, weakness aura, mimicry.
    /// 9d8+9 HP (49), 2 claws 1d4+4.
    /// </summary>
    private static void RegisterGreenHag()
    {
        Register(new NPCDefinition
        {
            Id = "green_hag",
            Name = "Green Hag",
            ChallengeRating = "5",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Monstrous Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 9,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 19, DEX = 12, CON = 12, WIS = 13, INT = 13, CHA = 14,
            NaturalArmorBonus = 11,
            BaseSpeed = 6, // 30 ft, swim 30 ft
            BaseHitDieHP = 49,
            BAB = 9,
            SpellResistance = 18,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Monstrous Humanoid", "MM35" },
            Feats = new List<string> { "Alertness", "Blind-Fight", "Combat Casting", "Great Fortitude" },
            SpecialAbilities = new List<string> { MonsterSpellLikeData.Text("green_hag"), "Weakness (Su): 30 ft ray, DC 16 Fort or 2d4 Str damage", "Mimicry (Ex): imitate animal sounds or humanoid voices", "Darkvision 90 ft.", "SR 18" },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed by the line above.
            SpellLikeAbilities = MonsterSpellLikeData.For("green_hag"),
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.35f, 0.55f, 0.3f, 1f),
            PanelColor = new Color(0.1f, 0.22f, 0.08f, 0.85f),
            NameColor = new Color(0.5f, 0.8f, 0.45f),
            Description = "Green Hag (CR 5). Cunning hag with weakness ray and spell-like abilities. MM 3.5e p.143."
        });
    }

    /// <summary>
    /// Gauth (CR 6) — Medium aberration.
    /// MM 3.5e p.26. Lesser beholder-kin with eye rays.
    /// 6d8+18 HP (45), bite 1d6.
    /// </summary>
    private static void RegisterGauth()
    {
        Register(new NPCDefinition
        {
            Id = "gauth",
            Beheading = BeheadingResult.NoHead, // Vorpal (DMG p.226): a single orb with eyestalks, no head apart from the body, MM p.26; delegated RAW reading 2026-10-14, ITM-067
            Name = "Gauth",
            ChallengeRating = "6",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.LawfulEvil,
            HitDice = 6,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 10, DEX = 14, CON = 16, WIS = 15, INT = 15, CHA = 13,
            NaturalArmorBonus = 7,
            BaseSpeed = 1, // MM p.26: 5 ft., fly 20 ft. (good)
            FlySpeedFeet = 20,
            FlyManeuverability = FlyManeuverability.Good,
            FliesWithoutWings = true,
            BaseHitDieHP = 45,
            BAB = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Aberration", "MM35" },
            Feats = new List<string> { "Alertness", "Flyby Attack", "Iron Will" },
            // Stunning Gaze (Su): stun 1 round, 30 ft., Will DC 14 negates (MM p.26; batch 16 step 12, CRE-147's gaze part):
            // each creature that looks at the gauth saves at the start of its own turn (GazeRules, MM p.309).
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Stunning Gaze",
                SaveDC = 14,
                IsWillSave = true,
                RangeFeet = 30,
                Effect = AuraEffectType.Stunned,
                DurationRounds = 1,
                IsGaze = true
            },
            SpecialAbilities = new List<string> { "Eye Rays (Su): 6 eye stalks—sleep, inflict moderate wounds, dispel magic, scorching ray, paralysis, exhaustion", "Stunning Gaze (Su): 30 ft, DC 14 Will or stunned 1 round", "All-Around Vision: +4 Spot, cannot be flanked", "Fly 20 ft (good)", "Darkvision 60 ft." },
            AIBehavior = NPCAIBehavior.Ranged,
            AIProfileArchetype = NPCAIProfileArchetype.None,
            SpriteColor = new Color(0.6f, 0.5f, 0.65f, 1f),
            PanelColor = new Color(0.2f, 0.15f, 0.25f, 0.85f),
            NameColor = new Color(0.8f, 0.7f, 0.88f),
            Description = "Gauth (CR 6). Lesser beholder-kin with six eye rays and stunning gaze. MM 3.5e p.26."
        });
    }

    /// <summary>
    /// Goblin Warrior (CR 1/3) — Small humanoid (goblinoid), Warrior 1.
    /// MM 3.5e p.133. Alias variant of goblin for encounter table compatibility.
    /// </summary>
    private static void RegisterGoblinWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "goblin_warrior",
            Name = "Goblin Warrior",
            ChallengeRating = "1/3",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil,
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 11, DEX = 13, CON = 12, WIS = 9, INT = 10, CHA = 6,
            NaturalArmorBonus = 0,
            BaseSpeed = 6, // 30 ft
            BaseHitDieHP = 5,
            CreatureTags = new List<string> { "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string> { "Darkvision 60 ft", "Skills: Ride +4" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.56f, 0.78f, 0.28f, 1f),
            PanelColor = new Color(0.33f, 0.1f, 0.1f, 0.85f),
            NameColor = new Color(0.95f, 0.45f, 0.45f),
            Description = "Goblin Warrior (CR 1/3). Small goblinoid skirmisher. MM 3.5e p.133."
        });
    }

    /// <summary>
    /// Girallon (CR 6) — Large magical beast. Four-armed ape with rend.
    /// MM 3.5e p.126. 7d10+20 HP (58), 4 claws 1d4+6, bite 1d8+3.
    /// Rend: If 2+ claws hit same target, deals 2d4+12 extra damage.
    /// </summary>
    private static void RegisterGirallon()
    {
        Register(new NPCDefinition
        {
            Id = "girallon",
            IsExceptionallyStable = false, // two legs plus four arms (owner decision 2026-10-07, CMB-085)
            Name = "Girallon",
            ChallengeRating = "6",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Magical Beast",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.127)
            HitDice = 7,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 22, DEX = 17, CON = 14, WIS = 12, INT = 2, CHA = 7,
            NaturalArmorBonus = 4,
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 58,
            BAB = 7,
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 4,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 2, IsPrimary = true
                },
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 2, IsPrimary = false
                }
            },
            CreatureTags = new List<string> { "MagicalBeast", "Darkvision60", "MM35" },
            Feats = new List<string> { "Iron Will", "Toughness", "Toughness" }, // MM p.127: Toughness twice, counted in the 58 hp
            SpecialAbilities = new List<string> { "Rend (Ex): if 2+ claws hit same target, auto 2d4+12 extra damage", "Darkvision 60 ft.", "Low-light vision", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.45f, 0.4f, 0.35f, 1f),
            PanelColor = new Color(0.2f, 0.15f, 0.12f, 0.85f),
            NameColor = new Color(0.7f, 0.6f, 0.5f),
            Description = "Girallon (CR 6). Four-armed ape with rend attack. Darkvision, scent. MM 3.5e p.126."
        });
    }

    /// <summary>
    /// Ghost (CR 7) — Medium undead (incorporeal). Template applied to a 5th-level human fighter.
    /// MM 3.5e p.117. Incorporeal touch with manifestation and frightful moan.
    /// </summary>
    private static void RegisterGhost()
    {
        Register(new NPCDefinition
        {
            Id = "ghost",
            Name = "Ghost",
            ChallengeRating = "7",
            // MM p.117 sample: a 5th-level human fighter with the template, 5d12 HD (32 hp), BAB +5 and base saves
            // +4/+1/+1 from the fighter levels (CRE-004).
            Level = 5,
            CharacterClass = "Fighter",
            CreatureType = "Undead",
            // MM p.117-118: the ghost template and this sample read "Alignment: Any", and nothing in the template moves
            // alignment, so the base creature's stands: a human fighter, typically neutral (PHB p.13: humans tend toward
            // no alignment; PHB p.104 Table 6-1: Humans N, fighters unlisted). Delegated RAW reading 2026-10-14 (CRE-056).
            // A neutral ghost is not a target for smite evil or Protection from Evil.
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 16, DEX = 14, CON = CharacterStats.NO_SCORE, WIS = 14, INT = 12, CHA = 16,
            NaturalArmorBonus = 0,
            BaseSpeed = 6, // MM p.117: 30 ft., fly 30 ft. (perfect)
            FlySpeedFeet = 30,
            FlyManeuverability = FlyManeuverability.Perfect,
            FliesWithoutWings = true,
            BaseHitDieHP = 32,
            BAB = 5,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Incorporeal Touch", DamageDice = 6, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.None,
                    Range = 1, IsPrimary = true,
                    AbilityDrainType = AbilityType.None,
                    EnergyDrainOnHit = 1, EnergyDrainRemovalDC = 16
                }
            },
            IsIncorporeal = true,
            CreatureTags = new List<string> { "Undead", "Incorporeal", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Dodge", "Improved Initiative" },
            SpecialAbilities = new List<string>
            {
                "Incorporeal: 50% miss chance from corporeal attacks",
                "Manifestation (Su): can appear as visible but still incorporeal",
                "Frightful Moan (Su): 30 ft radius, Will DC 16 or panicked 2d4 rounds",
                "Corrupting Touch (Su): 1d6 damage ignoring armor",
                "Draining Touch (Su): 1d4 ability damage to any score",
                "Rejuvenation (Su): reforms in 2d4 days unless quest resolved",
                "Turn Resistance +4",
                "Darkvision 60 ft., Fly 30 ft. (perfect)"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.5f, 0.5f, 0.6f, 0.4f),
            PanelColor = new Color(0.1f, 0.1f, 0.2f, 0.85f),
            NameColor = new Color(0.7f, 0.7f, 0.9f),
            Description = "Ghost (CR 7). Incorporeal undead. Touch drains energy. Frightful moan panics foes. Rejuvenates unless laid to rest. MM 3.5e p.117."
        });
    }

    /// <summary>
    /// Giant Crocodile (CR 4) — Huge animal. SNA IV.
    /// MM 3.5e p.271. Improved grab on bite. Hold breath.
    /// 7d8+28 HP (59), bite +11 (2d8+12) or tail slap +11 (1d12+12).
    /// </summary>
    private static void RegisterGiantCrocodile()
    {
        Register(new NPCDefinition
        {
            Id = "giant_crocodile",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Giant Crocodile",
            ChallengeRating = "4",
            Level = 7,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 7,
            SizeCategory = SizeCategory.Huge,
            IsTallCreature = false,
            STR = 27, DEX = 10, CON = 19, WIS = 12, INT = 1, CHA = 2,
            NaturalArmorBonus = 8,
            BaseSpeed = 4, // 20 ft. land, swim 30 ft.
            BaseHitDieHP = 59,
            BAB = 5,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Bite",
            HasScent = true,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 2, IsPrimary = true }
            },
            CreatureTags = new List<string> { "Animal", "Aquatic", "SummonBase", "MM35" },
            Feats = new List<string> { "Alertness", "Endurance", "Skill Focus (Hide)" },
            SpecialAbilities = new List<string> { "Improved grab (bite)", "Hold breath (114 rounds)", "Low-light vision", "Tail slap +11 (1d12+12) — alternate attack", "Swim 30 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.35f, 0.48f, 0.28f, 1f),
            PanelColor = new Color(0.1f, 0.18f, 0.08f, 0.85f),
            NameColor = new Color(0.78f, 0.9f, 0.7f),
            Description = "Giant Crocodile (CR 4). Massive reptile with crushing bite and improved grab. Hold breath 114 rounds. MM 3.5e p.271."
        });
    }

    /// <summary>
    /// Goblin Adept (CR 1/3), a batch 14 test creature (docs/designs/personalities_batch14.md step 4; registered by
    /// <see cref="RegisterPersonalityTestCreatures"/>; no DMG table maps to it). The MM goblin (MM p.133-134: most goblin
    /// spellcasters are adepts; goblins are cowardly by nature) with Adept 1 in place of Warrior 1: the MM goblin's
    /// nonelite array arranged for an adept (Wis 13, Con 12, Dex 11, Int 10, Str 9, Cha 8; DMG p.110), then the goblin's
    /// -2 Str, +2 Dex, -2 Cha. Adept d6 Hit Die, 1d6+1 = 4 hp (MM averages). An adept is proficient with simple weapons
    /// and no armor or shield (DMG p.107): a morningstar and a sling. Since batch 15 step 10 (CHR-024, DC2) it casts as a
    /// 1st-level adept (DMG p.107-108): its prepared list is the adept preference order (NpcSpellLoadouts, DC2) filled to
    /// the slots its own Wisdom 13 gives (BonusSpellRules: Table 4-2's 3 orisons and 1 1st-level spell, plus one Table 1-1
    /// bonus spell): cure minor wounds, touch of fatigue, guidance; cure light wounds, bless. Archetype Healer, behaviour
    /// RangedKiter, personality Cowardly:0.6,Healer:0.4.
    /// </summary>
    private static void RegisterGoblinAdept()
    {
        var def = new NPCDefinition
        {
            Id = "goblin_adept",
            Name = "Goblin Adept",
            ChallengeRating = "1/3", // goblins with NPC class levels: character level -2 (MM p.134), as the 1st-level warrior
            Level = 1,
            CharacterClass = "Adept",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // usually neutral evil (MM p.133)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 7, DEX = 13, CON = 12, WIS = 13, INT = 10, CHA = 6,
            BaseSpeed = 6, // 30 ft.
            BaseHitDieHP = 4, // 1d6+1
            CreatureTags = new List<string> { "Goblinoid", "MM35" },
            Feats = new List<string> { "Alertness" },
            SpecialAbilities = new List<string>
            {
                "Darkvision 60 ft",
                "Usually neutral evil",
                "Adept 1: prepared divine spells (Wisdom; DMG p.107-108)"
            },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SLING, EquipSlot.Ranged)
            },
            BackpackItemIds = new List<string> { ItemIDs.AMMO_SLING_BULLET },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Healer,
            AIPersonality = "Cowardly:0.6,Healer:0.4",
            SpriteColor = new Color(0.5f, 0.72f, 0.36f, 1f),
            PanelColor = new Color(0.33f, 0.1f, 0.1f, 0.85f),
            NameColor = new Color(0.95f, 0.45f, 0.45f),
            Description = "Goblin Adept (CR 1/3). Batch 14 personality test creature: a cowardly goblin healer with morningstar, sling and adept spells. MM 3.5e p.133-134, DMG p.107-108."
        };
        // DC2 (batch 15 step 10): the adept order filled to the slots its Wisdom gives.
        def.PreparedSpellEntries = NpcSpellLoadouts.PreferenceFill("Adept", def.Level, def.WIS);
        Register(def);
    }
}
