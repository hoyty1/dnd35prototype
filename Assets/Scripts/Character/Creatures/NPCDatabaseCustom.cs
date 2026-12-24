using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Custom and scenario-specific NPC creature registrations (non-Monster Manual).
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterGoblinWarchief()
    {
        Register(new NPCDefinition
        {
            Id = "goblin_warchief",
            Name = "Goblin Warchief",
            ChallengeRating = "1/2", // NPC class: character level - 2 (MM p.133) is 0 at 2nd level; read as the step between 1/3 and 1
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // goblin: usually neutral evil (MM p.133)
            HitDice = 2,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Small,
            // The MM goblin's nonelite array with its racial adjustments (MM p.133-134; NPC class, CRE-058)
            STR = 11, DEX = 13, CON = 12, WIS = 9, INT = 10, CHA = 6,
            BAB = 1,
            BaseSpeed = 6,    // 30 ft (MM p.134)
            BaseHitDieHP = 11, // 2d8 averaged + CON 2
            Feats = new List<string> { "Alertness" }, // MM p.133
            CreatureTags = new List<string> { "Goblinoid" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.STUDDED_LEATHER, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.6f, 0.8f, 0.3f, 1f),  // greenish
            PanelColor = new Color(0.4f, 0.1f, 0.1f, 0.85f), // dark red
            NameColor = new Color(1f, 0.4f, 0.4f),
            Description = "A cunning goblin leader who rallies lesser goblins. Fights with a morningstar and shield."
        });
    }

    /// <summary>
    /// Goblin Feint Drill (CR 1/3-ish) — stripped-down goblin target used for
    /// Feint + Sneak Attack validation scenarios.
    /// </summary>
    private static void RegisterGoblinFeintDrill()
    {
        Register(new NPCDefinition
        {
            Id = "goblin_feint_drill",
            Name = "Goblin Warrior",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // goblin: usually neutral evil (MM p.133)
            HitDice = 1,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Small,
            STR = 11, DEX = 13, CON = 12, WIS = 9, INT = 10, CHA = 6,
            BAB = 0,
            BaseSpeed = 6,    // 30 ft (MM p.134)
            BaseHitDieHP = 6,
            CreatureTags = new List<string> { "Goblinoid" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_LIGHT_WOODEN, EquipSlot.LeftHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.58f, 0.8f, 0.3f, 1f),
            PanelColor = new Color(0.36f, 0.1f, 0.1f, 0.85f),
            NameColor = new Color(1f, 0.45f, 0.45f),
            Description = "A basic goblin melee trainee used to validate feint-driven sneak attacks."
        });
    }

    /// <summary>
    /// Mirror Image Test Goblin (CR 1/3-ish) — lightweight ranged shooter used in
    /// the dedicated Mirror Image test arena. Keeps pressure on the wizard from
    /// distance with shortbow attacks while dying quickly for rapid iteration.
    /// </summary>
    private static void RegisterMirrorImageTestGoblin()
    {
        Register(new NPCDefinition
        {
            Id = "mirror_image_test_goblin",
            Name = "Mirror Test Goblin Archer",
            ChallengeRating = "1/3",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // goblin: usually neutral evil (MM p.133)
            HitDice = 1,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Small,
            STR = 11,
            DEX = 15,
            CON = 12,
            WIS = 9,
            INT = 10,
            CHA = 6,
            BAB = 0,
            BaseSpeed = 6,    // 30 ft (MM p.134)
            BaseHitDieHP = 6,
            CreatureTags = new List<string> { "Goblinoid", "MirrorImageTest" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.SHORTBOW, EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.DAGGER },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Ranged,
            SpriteColor = new Color(0.58f, 0.8f, 0.3f, 1f),
            PanelColor = new Color(0.36f, 0.1f, 0.1f, 0.85f),
            NameColor = new Color(1f, 0.45f, 0.45f),
            Description = "Shortbow goblin used in the Mirror Image Test Arena to validate the random figure pick and image destruction."
        });
    }

    /// <summary>
    /// Skeleton Archer (CR 1) — Undead ranged attacker.
    /// An animated skeleton wielding a shortbow from distance. Keeps away from
    /// melee, preferring to pepper targets with arrows. Falls back to a short
    /// sword if cornered. Low HP but hard to reach.
    /// 
    /// D&D 3.5 Skeleton stats: immune to cold, half damage from slashing/piercing,
    /// +2 natural armor. Simplified here for the prototype.
    /// </summary>
    private static void RegisterSkeletonArcher()
    {
        Register(new NPCDefinition
        {
            Id = "skeleton_archer",
            Name = "Skeleton Archer",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.NeutralEvil, // skeletons: always neutral evil (MM p.226)
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            NaturalArmorBonus = 2,
            // Skeleton: mindless undead with no Intelligence score in D&D 3.5e.
            STR = 13, DEX = 15, CON = CharacterStats.NO_SCORE, WIS = 10, INT = CharacterStats.NO_SCORE, CHA = 1,
            BAB = 0,
            BaseSpeed = 6,    // 30 ft (Medium undead)
            BaseHitDieHP = 8, // 1 HD undead, fragile
            CreatureTags = new List<string> { "Undead" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.SHORTBOW, EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.SHORT_SWORD },
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Bludgeoning,
            DamageImmunities = new List<DamageType> { DamageType.Cold },
            IsMindless = true,
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.85f, 0.85f, 0.75f, 1f),  // bone white
            PanelColor = new Color(0.2f, 0.2f, 0.3f, 0.85f),   // dark grey-blue
            NameColor = new Color(0.7f, 0.85f, 1f),             // pale blue
            Description = "An animated skeleton with hollow eye sockets that glow faintly. Fires arrows with eerie precision."
        });
    }

    /// <summary>
    /// Skeleton Warrior (CR 2-ish) — armored undead melee template used to validate
    /// explicit BAB overrides.
    /// </summary>
    private static void RegisterSkeletonWarrior()
    {
        Register(new NPCDefinition
        {
            Id = "skeleton_warrior",
            Name = "Skeleton Warrior",
            ChallengeRating = "2", // a skeleton of 4-5 Hit Dice (MM p.226)
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.NeutralEvil, // skeletons: always neutral evil (MM p.226)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            NaturalArmorBonus = 2,
            BaseAttackBonusOverride = 4,
            STR = 15, DEX = 13, CON = CharacterStats.NO_SCORE, WIS = 10, INT = CharacterStats.NO_SCORE, CHA = 1,
            BAB = 4,
            BaseSpeed = 6,
            BaseHitDieHP = 26, // 4d12 averaged (MM p.225)
            CreatureTags = new List<string> { "Undead" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.BANDED_MAIL, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand)
            },
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Bludgeoning,
            DamageImmunities = new List<DamageType> { DamageType.Cold },
            IsMindless = true,
            AIBehavior = NPCAIBehavior.AggressiveMelee, // mindless: fights until destroyed (MM p.225)
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.82f, 0.82f, 0.74f, 1f),
            PanelColor = new Color(0.22f, 0.22f, 0.28f, 0.85f),
            NameColor = new Color(0.75f, 0.85f, 1f),
            Description = "An armored skeletal champion animated with unnatural precision. Uses a manually overridden BAB profile for encounter tuning."
        });
    }

    /// <summary>
    /// Wight Dreadwalker (CR 3) — the MM wight (MM p.255) used to validate
    /// Turn Undead's "turned and fleeing" outcome when not outright destroyed.
    /// </summary>
    private static void RegisterWightDreadwalker()
    {
        Register(new NPCDefinition
        {
            Id = "wight_dreadwalker",
            Name = "Wight Dreadwalker",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.LawfulEvil, // wight: always lawful evil (MM p.255)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            NaturalArmorBonus = 4,
            STR = 12, DEX = 12, CON = CharacterStats.NO_SCORE, WIS = 13, INT = 11, CHA = 15,
            BAB = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Slam", DamageDice = 4, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true,
                    EnergyDrainOnHit = 1, EnergyDrainRemovalDC = 14
                }
            },
            BaseSpeed = 6,
            BaseHitDieHP = 26,
            CreatureTags = new List<string> { "Undead", "MM35" },
            Feats = new List<string> { "Alertness", "Blind-Fight" }, // MM p.255
            SpecialAbilities = new List<string> { "Energy drain (1 negative level on slam)", "Create spawn", "Darkvision 60 ft.", "Undead traits" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadTactical,
            SpriteColor = new Color(0.78f, 0.82f, 0.9f, 1f),
            PanelColor = new Color(0.19f, 0.18f, 0.3f, 0.85f),
            NameColor = new Color(0.72f, 0.9f, 1f),
            Description = "Wight Dreadwalker (CR 3). Undead with energy drain (1 negative level per slam). MM 3.5e p.255."
        });
    }

    /// <summary>
    /// Zombie Shambler (CR 1/2) — the human commoner zombie (MM p.266), used in template tests.
    /// </summary>
    private static void RegisterZombieShambler()
    {
        Register(new NPCDefinition
        {
            Id = "zombie_shambler",
            Name = "Zombie",
            ChallengeRating = "1/2",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.NeutralEvil, // zombies: always neutral evil (MM p.266)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            NaturalArmorBonus = 2,
            STR = 12, DEX = 8, CON = CharacterStats.NO_SCORE, WIS = 10, INT = CharacterStats.NO_SCORE, CHA = 1,
            BAB = 1,
            BaseSpeed = 6,    // 30 ft
            BaseHitDieHP = 16, // 2d12 averaged + Toughness 3, which the total counts (CRE-041)
            Feats = new List<string> { "Toughness" },
            CreatureTags = new List<string> { "Undead" },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Slam", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Slashing,
            IsMindless = true,
            IsSingleActionsOnly = true, // MM p.266
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.62f, 0.75f, 0.62f, 1f),
            PanelColor = new Color(0.17f, 0.28f, 0.17f, 0.85f),
            NameColor = new Color(0.72f, 0.9f, 0.72f),
            Description = "A shambling corpse that batters enemies with heavy slams. Slow to act (a single action each round), resilient, and mindless."
        });
    }

    /// <summary>
    /// Orc Berserker (CR 3) — Aggressive melee brute.
    /// A ferocious orc warrior who charges headlong into battle swinging a
    /// greataxe. High STR and decent HP, in a masterwork breastplate (AC 17).
    /// Represents a serious melee threat to level 3 characters.
    /// 
    /// D&D 3.5 Orc: STR +4, INT -2, WIS -2, CHA -2. Darkvision 60ft.
    /// Light sensitivity (not implemented in this prototype).
    /// </summary>
    private static void RegisterOrcBerserker()
    {
        Register(new NPCDefinition
        {
            Id = "orc_berserker",
            Name = "Orc Berserker",
            ChallengeRating = "3", // PC class: CR = level (DMG p.37)
            Level = 3,
            CharacterClass = "Barbarian",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil, // orc: often chaotic evil (MM p.203); a barbarian may not be lawful (PHB p.24)
            HitDice = 3,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            // The elite array as the DMG NPC barbarian arranges it (DMG p.112: Str 15, Dex 14, Con 13, Int 10, Wis 12, Cha 8)
            // with the orc's +4 Str, -2 Int, -2 Wis, -2 Cha (MM p.204; CRE-058)
            STR = 19, DEX = 14, CON = 13, WIS = 10, INT = 8, CHA = 6,
            BAB = 3,
            BaseSpeed = 6,    // 30 ft base (orc speed), +10 ft barbarian fast movement
            BaseHitDieHP = 28, // 12 (maximum first die) + 2d12 averaged 13 + CON 3
            FirstHitDieMaximized = true,
            CreatureTags = new List<string> { "Orc" },
            Feats = new List<string> { "Power Attack", "Cleave" },
            // DMG p.113 Table 4-12, gear at 3rd; the javelins are the mundane ranged weapon.
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("mw_breastplate", EquipSlot.Armor),
                new EquipmentSlotPair("mw_greataxe", EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN, ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.5f, 0.6f, 0.4f, 1f),     // olive-green skin
            PanelColor = new Color(0.35f, 0.15f, 0.05f, 0.85f), // dark brown
            NameColor = new Color(1f, 0.6f, 0.3f),              // orange
            Description = "A hulking orc driven by bloodlust. Charges into melee with a massive greataxe, caring nothing for defense."
        });
    }

    /// <summary>
    /// Orc Grapple Drill (CR ~2) — focused test target for grapple mechanics.
    /// Medium orc with solid STR/BAB and a light weapon (dagger) for
    /// "Use Opponent's Weapon" grapple action testing.
    /// </summary>
    private static void RegisterOrcGrappleDrill()
    {
        Register(new NPCDefinition
        {
            Id = "orc_grapple_drill",
            Name = "Orc Grapple Drill",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.ChaoticEvil, // orc: often chaotic evil (MM p.203)
            HitDice = 3,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            STR = 16, DEX = 11, CON = 14, WIS = 10, INT = 8, CHA = 8,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 20,
            CreatureTags = new List<string> { "Orc" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.DAGGER, EquipSlot.RightHand)
            },
            BackpackItemIds = new List<string> { ItemIDs.DAGGER },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            SpriteColor = new Color(0.55f, 0.68f, 0.45f, 1f),
            PanelColor = new Color(0.32f, 0.14f, 0.08f, 0.85f),
            NameColor = new Color(1f, 0.72f, 0.42f),
            Description = "An orc sparring target tuned for grappling tests. Carries a dagger to validate weapon-in-grapple interactions."
        });
    }


    /// <summary>
    /// Dedicated grapple-heavy enemies for grease scenario validation.
    /// All are configured with weak Reflex progression so Grease saves are easy to observe.
    /// </summary>
    private static void RegisterGreaseTestGrapplers()
    {
        Register(new NPCDefinition
        {
            Id = "grease_test_grappler1",
            Name = "Brutus the Grappler",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 3,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            STR = 16, DEX = 8, CON = 14, WIS = 10, INT = 8, CHA = 8,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 28,
            Feats = new List<string> { "Improved Grapple" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.STUDDED_LEATHER, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            AITargetPriority = "Slippery Sam",
            SpriteColor = new Color(0.64f, 0.54f, 0.42f, 1f),
            PanelColor = new Color(0.35f, 0.14f, 0.08f, 0.85f),
            NameColor = new Color(1f, 0.72f, 0.44f),
            Description = "Brutish grappler with very low Reflex save for Grease area/object save validation."
        });

        Register(new NPCDefinition
        {
            Id = "grease_test_grappler2",
            Name = "Thug Crusher",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            STR = 15, DEX = 9, CON = 13, WIS = 10, INT = 8, CHA = 8,
            BAB = 1,
            BaseSpeed = 6,
            BaseHitDieHP = 18,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.CLUB, EquipSlot.RightHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            AITargetPriority = "Slippery Sam",
            SpriteColor = new Color(0.60f, 0.5f, 0.38f, 1f),
            PanelColor = new Color(0.33f, 0.13f, 0.08f, 0.85f),
            NameColor = new Color(0.98f, 0.68f, 0.42f),
            Description = "Low-Reflex thug wielding a club to repeatedly pressure grapple defenses."
        });

        Register(new NPCDefinition
        {
            Id = "grease_test_grappler3",
            Name = "Brawler Grog",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            STR = 14, DEX = 10, CON = 12, WIS = 10, INT = 8, CHA = 8,
            BAB = 1,
            BaseSpeed = 6,
            BaseHitDieHP = 16,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.QUARTERSTAFF, EquipSlot.RightHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            AITargetPriority = "Slippery Sam",
            SpriteColor = new Color(0.62f, 0.52f, 0.4f, 1f),
            PanelColor = new Color(0.34f, 0.13f, 0.08f, 0.85f),
            NameColor = new Color(0.99f, 0.7f, 0.43f),
            Description = "Quarterstaff brawler with baseline Reflex save for additional Grease save sampling."
        });

        Register(new NPCDefinition
        {
            Id = "grease_test_grappler4",
            Name = "Weak Grappler",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 1,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            STR = 13, DEX = 8, CON = 12, WIS = 10, INT = 8, CHA = 8,
            BAB = 1,
            BaseSpeed = 6,
            BaseHitDieHP = 12,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor),
                new EquipmentSlotPair(ItemIDs.DAGGER, EquipSlot.RightHand)
            },
            AIProfileArchetype = NPCAIProfileArchetype.Grappler,
            AITargetPriority = "Slippery Sam",
            SpriteColor = new Color(0.58f, 0.48f, 0.37f, 1f),
            PanelColor = new Color(0.31f, 0.12f, 0.07f, 0.85f),
            NameColor = new Color(0.96f, 0.66f, 0.41f),
            Description = "Fragile backup grappler used to verify repeated Grease + grapple defense interactions."
        });
    }

    /// <summary>
    /// Hobgoblin Sergeant (CR 3) — Tactical armored melee fighter.
    /// A disciplined hobgoblin warrior in full plate with a masterwork longsword
    /// and heavy steel shield (AC 21), a tough nut to crack. More dangerous than
    /// goblins — organized, methodical, and well-equipped.
    /// 
    /// D&D 3.5 Hobgoblin: +2 DEX, +2 CON. Darkvision 60ft.
    /// Goblinoid subtype (triggers Dwarf racial bonus).
    /// </summary>
    private static void RegisterHobgoblinSergeant()
    {
        Register(new NPCDefinition
        {
            Id = "hobgoblin_sergeant",
            Name = "Hobgoblin Sergeant",
            ChallengeRating = "3", // PC class: CR = level (DMG p.37)
            Level = 3,
            CharacterClass = "Fighter",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulEvil, // hobgoblin: usually lawful evil (MM p.153)
            HitDice = 3,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            SizeCategory = SizeCategory.Medium,
            // Hobgoblin: DEX +2, CON +2 already factored in
            STR = 15, DEX = 14, CON = 14, WIS = 12, INT = 10, CHA = 10,
            BAB = 2,
            BaseSpeed = 6,    // 30 ft base; the full plate slows it to 20 ft (PHB p.123, ITM-010)
            BaseHitDieHP = 25, // 3d10 + CON, solid HP
            CreatureTags = new List<string> { "Goblinoid" },
            Feats = new List<string> { "Weapon Focus (longsword)", "Combat Expertise" },
            // DMG p.117 Table 4-16, gear at 3rd
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.FULL_PLATE, EquipSlot.Armor),
                new EquipmentSlotPair("mw_longsword", EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand)
            },
            BackpackItemIds = new List<string> { "mw_longbow", ItemIDs.AMMO_ARROW, ItemIDs.POTION_HEALING },
            AIBehavior = NPCAIBehavior.DefensiveMelee,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.8f, 0.5f, 0.3f, 1f),     // orange-brown
            PanelColor = new Color(0.15f, 0.15f, 0.3f, 0.85f),  // dark blue-grey
            NameColor = new Color(1f, 0.8f, 0.5f),              // golden
            Description = "A disciplined hobgoblin officer in gleaming full plate. Commands lesser troops and fights with precision swordplay."
        });
    }

    /// <summary>
    /// Ogre Brute (CR 3) — Large giant with high STR and natural armor.
    /// Uses a massive club and has extended natural reach from size.
    /// </summary>
    private static void RegisterOgreBrute()
    {
        Register(new NPCDefinition
        {
            Id = "ogre_brute",
            Name = "Ogre Brute",
            ChallengeRating = "3",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Giant",
            CharacterAlignment = Alignment.ChaoticEvil, // ogre: usually chaotic evil (MM p.199)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 21, DEX = 8, CON = 15, WIS = 10, INT = 6, CHA = 7,
            BAB = 3,
            NaturalArmorBonus = 5,
            BaseSpeed = 8,     // 40 ft
            BaseHitDieHP = 29, // MM p.199, Toughness included (CRE-041)
            CreatureTags = new List<string> { "Giant" },
            Feats = new List<string> { "Toughness", "Weapon Focus (greatclub)" }, // MM p.199
            SpecialAbilities = new List<string> { "Darkvision 60 ft.", "Low-light vision" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.GREATCLUB, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.HIDE_ARMOR, EquipSlot.Armor)
            },
            BackpackItemIds = new List<string> { ItemIDs.JAVELIN, ItemIDs.JAVELIN },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.65f, 0.55f, 0.45f, 1f),
            PanelColor = new Color(0.25f, 0.12f, 0.08f, 0.85f),
            NameColor = new Color(1f, 0.78f, 0.52f),
            Description = "A hulking ogre that smashes foes with brutal overhead swings. Its long reach threatens nearby squares."
        });
    }

    /// <summary>
    /// Dire Wolf (CR 3) — Large long quadruped with trip attack.
    /// Reach is intentionally short for size because wolves are long creatures.
    /// </summary>
    private static void RegisterDireWolf()
    {
        Register(new NPCDefinition
        {
            Id = "dire_wolf",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Dire Wolf",
            ChallengeRating = "3",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (dire animals, MM p.62-65)
            WillSaveOverride = SaveProgression.Good, // dire animals have a good Will save (MM p.62-65 stat blocks; animal type MM p.306)
            HitDice = 6,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 25, DEX = 15, CON = 17, WIS = 12, INT = 2, CHA = 10,
            BAB = 4,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 10,   // 50 ft
            BaseHitDieHP = 45,
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness", "Run", "Track", "Weapon Focus (bite)" }, // MM p.65
            BonusFeats = new List<string> { "Track" }, // MM p.65: Track is a racial bonus feat (B)
            HasScent = true,
            HasTripAttack = true,
            TripAttackCheckBonus = 11, // Str +7, size +4 = +11 trip check bonus
            TripTriggerAttackName = "Bite", // MM p.66: a bite hit trips (CMB-125)
            SpecialAbilities = new List<string>
            {
                "Trip (free trip attempt on bite hit, opposed Str +11)",
                "Low-light vision",
                "Scent",
                "Skills: Survival +2 (+6 tracking by scent)",
                "Alignment: True Neutral"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.62f, 0.62f, 0.62f, 1f),
            PanelColor = new Color(0.18f, 0.18f, 0.18f, 0.85f),
            NameColor = new Color(0.95f, 0.95f, 1f),
            Description = "Monster Manual dire wolf (CR 3). Bite +11 (1d8+10), trip +11. 6 HD Large animal with scent and pack tactics. MM 3.5e p.65."
        });
    }

    /// <summary>
    /// Tiger (CR 4) — 2 primary claws and a secondary bite.
    /// </summary>
    private static void RegisterTiger()
    {
        Register(new NPCDefinition
        {
            Id = "tiger",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Tiger",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 6,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 23, DEX = 15, CON = 17, WIS = 12, INT = 2, CHA = 6,
            BAB = 4,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 8, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // 40 ft. (MM p.281)
            BaseHitDieHP = 45,
            CreatureTags = new List<string> { "Animal" },
            Feats = new List<string> { "Improved Natural Attack (bite)", "Improved Natural Attack (claw)", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10c)
            HasScent = true,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Claw,Bite", // MM p.281: "a claw or bite attack"
            HasPounce = true,
            HasRake = true,
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 8, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = true },
            SpecialAbilities = new List<string> { "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.88f, 0.66f, 0.32f, 1f),
            PanelColor = new Color(0.35f, 0.2f, 0.08f, 0.85f),
            NameColor = new Color(1f, 0.82f, 0.5f),
            Description = "A massive striped predator with raking claws and a crushing bite. Uses proper primary/secondary natural attack sequencing."
        });
    }

    /// <summary>
    /// Dire Tiger (CR 8), MM p.65: Large animal, 16d8+48 (120 hp), speed 40 ft., AC 17 (-1 size, +2 Dex, +6 natural),
    /// BAB +12, grapple +24; 2 claws +20 (2d4+8) and bite +14 (2d6+4); improved grab with the bite, pounce, rake +18
    /// (2d4+4); Fort +13, Ref +12, Will +11. Scenario-specific allegiance/control is applied at spawn time in GameManager,
    /// so the same definition serves as hostile or allied (ogre_battle_test).
    /// </summary>
    private static void RegisterDireTiger()
    {
        Register(new NPCDefinition
        {
            Id = "dire_tiger",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Dire Tiger",
            ChallengeRating = "8",
            Level = 16,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.65)
            WillSaveOverride = SaveProgression.Good, // dire animals have a good Will save (MM p.65: Will +11 = 10 + Wis 1)
            HitDice = 16,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 27, DEX = 15, CON = 17, WIS = 12, INT = 2, CHA = 10,
            BAB = 12,
            NaturalArmorBonus = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 2, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 120,
            CreatureTags = new List<string> { "Animal", "MM35" },
            // As printed (MM p.65). Weapon Focus (claw) gives the claws +1 (combat basics step 4, CHR-008); Improved Natural
            // Attack has no rule of its own, the MM's printed damage dice already include it.
            Feats = new List<string> { "Alertness", "Improved Natural Attack (claw)", "Improved Natural Attack (bite)", "Run", "Stealthy", "Weapon Focus (claw)" },
            HasScent = true,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Bite", // MM p.65: "must hit with its bite attack"
            HasPounce = true,
            HasRake = true,
            // MM p.65 prints rake +18, one below BAB +12, Str +8 and size -1 (+19); the game rolls +19 (stat-block mismatch, CRE-045).
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 4, DamageCount = 2, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = true },
            SpecialAbilities = new List<string> { "Improved Grab (Ex): bite hit starts a grapple", "Pounce (Ex): full attack with two rakes on a charge", "Rake 2d4+4 (attack +18)", "Scent", "Low-light vision", "Skills: Jump +14, Swim +10" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.9f, 0.72f, 0.38f, 1f),
            PanelColor = new Color(0.2f, 0.3f, 0.14f, 0.85f),
            NameColor = new Color(0.86f, 1f, 0.78f),
            Description = "Dire Tiger (CR 8). An immense prehistoric tiger: pounce, improved grab with its bite, and raking rear claws. MM 3.5e p.65."
        });
    }

    /// <summary>
    /// Brown Bear (CR 4) — 2 primary claws and a secondary bite.
    /// </summary>
    private static void RegisterBrownBear()
    {
        Register(new NPCDefinition
        {
            Id = "brown_bear",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Brown Bear",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 6,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 27, DEX = 13, CON = 19, WIS = 12, INT = 2, CHA = 6,
            BAB = 4,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 8, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8,
            BaseHitDieHP = 57,
            HasScent = true,
            CreatureTags = new List<string> { "Animal" },
            HasTripAttack = false,
            SpecialAbilities = new List<string> { "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.5f, 0.38f, 0.28f, 1f),
            PanelColor = new Color(0.25f, 0.17f, 0.12f, 0.85f),
            NameColor = new Color(0.95f, 0.8f, 0.62f),
            Description = "A towering bear that mauls prey with two claws before following up with a secondary bite."
        });
    }

    /// <summary>
    /// Dire Bear (CR 7) — high-HD bear used for template scaling tests.
    /// </summary>
    private static void RegisterDireBear()
    {
        Register(new NPCDefinition
        {
            Id = "dire_bear",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Dire Bear",
            ChallengeRating = "7",
            Level = 12,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (dire animals, MM p.62-65)
            WillSaveOverride = SaveProgression.Good, // dire animals have a good Will save (MM p.62-65 stat blocks; animal type MM p.306)
            HitDice = 12,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 31, DEX = 13, CON = 19, WIS = 12, INT = 2, CHA = 10,
            BAB = 9,
            NaturalArmorBonus = 7,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 2, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 2, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8,
            BaseHitDieHP = 105, // MM p.63, Toughness included (CRE-041)
            CreatureTags = new List<string> { "Animal" },
            Feats = new List<string> { "Alertness", "Endurance", "Run", "Toughness", "Weapon Focus (claw)" }, // MM p.63
            HasScent = true,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Claw",
            SpecialAbilities = new List<string> { "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.44f, 0.3f, 0.22f, 1f),
            PanelColor = new Color(0.2f, 0.14f, 0.1f, 0.85f),
            NameColor = new Color(0.95f, 0.82f, 0.7f),
            Description = "A hulking dire bear that tears foes apart with heavy claws before biting. Used as a high-HD celestial template benchmark."
        });
    }

    /// <summary>
    /// Wolf (CR 1) — D&D 3.5e Monster Manual baseline wolf.
    /// Uses bite attacks and free trip attempts on hit.
    /// </summary>
    private static void RegisterWolfPackHunter()
    {
        Register(new NPCDefinition
        {
            Id = "wolf_pack_hunter",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Wolf",
            ChallengeRating = "1",
            Level = 2,          // 2 HD animal
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 13, DEX = 15, CON = 15, WIS = 12, INT = 2, CHA = 6,
            BAB = 1,
            NaturalArmorBonus = 2,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },  // Str bonus to bite damage
            BaseSpeed = 10,   // 50 ft
            BaseHitDieHP = 13,
            CreatureTags = new List<string> { "Animal" },
            HasScent = true,
            HasTripAttack = true,
            TripAttackCheckBonus = 1,
            TripTriggerAttackName = "Bite", // MM p.283: a bite hit trips (CMB-125)
            Feats = new List<string> { "Weapon Focus (bite)", "Track" }, // MM p.283
            BonusFeats = new List<string> { "Track" }, // MM p.283: Track is a racial bonus feat (B)
            SpecialAbilities = new List<string> { "Low-light vision" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.72f, 0.72f, 0.72f, 1f),
            PanelColor = new Color(0.2f, 0.2f, 0.2f, 0.85f),
            NameColor = new Color(0.9f, 0.9f, 0.95f),
            Description = "A swift pack hunter from the Monster Manual baseline. It bites to pull enemies prone with free trip attempts."
        });
    }


    private static void RegisterFiendishWolf()
    {
        NPCDefinition baseWolf = Get("wolf_pack_hunter");
        if (baseWolf == null)
            return;

        NPCDefinition fiendishWolf = baseWolf.Clone();
        fiendishWolf.Id = "fiendish_wolf";
        fiendishWolf.Name = "Fiendish Wolf";
        fiendishWolf.AppliedTemplateIds = new List<string> { "fiendish" };
        fiendishWolf.Description = "A lower-planar wolf infused with fiendish power. Benchmark for 1-3 HD fiendish template scaling.";
        fiendishWolf.SpriteColor = new Color(0.62f, 0.22f, 0.24f, 1f);
        fiendishWolf.PanelColor = new Color(0.24f, 0.08f, 0.1f, 0.9f);
        fiendishWolf.NameColor = new Color(0.98f, 0.74f, 0.74f);
        Register(fiendishWolf);
    }

    private static void RegisterFiendishDireBear()
    {
        NPCDefinition baseBear = Get("dire_bear");
        if (baseBear == null)
            return;

        NPCDefinition fiendishBear = baseBear.Clone();
        fiendishBear.Id = "fiendish_dire_bear";
        fiendishBear.Name = "Fiendish Dire Bear";
        fiendishBear.ChallengeRating = "9"; // fiendish creature of 8 or more Hit Dice: base CR 7 + 2 (MM p.108)
        fiendishBear.AppliedTemplateIds = new List<string> { "fiendish" };
        fiendishBear.Description = "A towering dire bear warped by infernal essence. Benchmark for 12+ HD fiendish template scaling.";
        fiendishBear.SpriteColor = new Color(0.55f, 0.2f, 0.16f, 1f);
        fiendishBear.PanelColor = new Color(0.21f, 0.07f, 0.05f, 0.9f);
        fiendishBear.NameColor = new Color(1f, 0.76f, 0.7f);
        Register(fiendishBear);
    }

    private static void RegisterHumanPaladin()
    {
        Register(new NPCDefinition
        {
            Id = "human_paladin",
            Name = "Human Paladin",
            ChallengeRating = "5", // PC class: CR = level (DMG p.37)
            Level = 5,
            CharacterClass = "Paladin",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.LawfulGood, // paladins are lawful good (PHB p.43)
            RaceName = "Human", // racial traits (CRE-038, CHR-019)
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            // Scores, hit points and feats of the DMG p.118 sample 5th-level NPC paladin (elite, CRE-058), as human_paladin_5
            STR = 14, DEX = 8, CON = 12, WIS = 14, INT = 10, CHA = 15,
            BAB = 5,
            BaseSpeed = 6,
            BaseHitDieHP = 37, // 10 (maximum first die) + 4d10 averaged 22 + CON 5
            FirstHitDieMaximized = true,
            Feats = new List<string> { "Mounted Combat", "Ride-By Attack", "Weapon Focus (longsword)" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand),
                new EquipmentSlotPair(ItemIDs.CHAINMAIL, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "Human", "Good" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.84f, 0.88f, 0.98f, 1f),
            PanelColor = new Color(0.2f, 0.2f, 0.35f, 0.85f),
            NameColor = new Color(0.95f, 0.95f, 1f),
            Description = "A righteous knight in chainmail who serves as a good-aligned smite target for fiendish template verification."
        });
    }

    private static void RegisterHumanCleric()
    {
        Register(new NPCDefinition
        {
            Id = "human_cleric",
            Name = "Human Cleric",
            ChallengeRating = "5", // PC class: CR = level (DMG p.37)
            Level = 5,
            CharacterClass = "Cleric",
            CreatureType = "Humanoid",
            RaceName = "Human", // racial traits (CRE-038, CHR-019)
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            // Scores and hit points of the DMG p.114 sample 5th-level NPC cleric (elite, CRE-058)
            STR = 13, DEX = 8, CON = 14, WIS = 16, INT = 10, CHA = 12,
            BAB = 3,
            BaseSpeed = 6,    // 30 ft base; the full plate slows it to 20 ft (PHB p.123, ITM-010)
            BaseHitDieHP = 36,
            // The DMG p.114 sample cleric's feats, Weapon Focus with this cleric's own weapon
            Feats = new List<string> { "Brew Potion", "Lightning Reflexes", "Weapon Focus (mace, heavy)" },
            // DMG p.115 Table 4-14, gear at 5th, with the sample's crossbow and scrolls
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("mw_mace_heavy", EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand),
                new EquipmentSlotPair(ItemIDs.FULL_PLATE, EquipSlot.Armor)
            },
            BackpackItemIds = new List<string>
            {
                ItemIDs.CROSSBOW_LIGHT, ItemIDs.AMMO_BOLT,
                "scroll_divine_cure_light_wounds", "scroll_divine_cure_light_wounds"
            },
            // Spells and domains of the DMG's sample 5th-level NPC cleric (DMG p.114: neutral good, Healing and
            // Protection domains, 5/5/4/3 prepared with Wis 16). Slot order of SpellcastingComponent: orisons; then
            // per level the regular slots, then the domain slot (CRE-062).
            CharacterAlignment = Alignment.NeutralGood,
            ClericDomains = new List<string> { "Healing", "Protection" },
            PreparedSpellSlotIds = new List<string>
            {
                // 0 (5): detect magic, guidance x2, light, resistance
                SpellNames.DETECT_MAGIC, SpellNames.GUIDANCE, SpellNames.GUIDANCE, SpellNames.LIGHT, SpellNames.RESISTANCE,
                // 1st (3 + 1 Wis + Protection domain): bane, bless x2, shield of faith; sanctuary
                SpellNames.BANE, SpellNames.BLESS, SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH, SpellNames.SANCTUARY,
                // 2nd (2 + 1 Wis + Healing domain): aid, bull's strength, sound burst; cure moderate wounds
                SpellNames.AID, SpellNames.BULLS_STRENGTH, SpellNames.SOUND_BURST, SpellNames.CURE_MODERATE_WOUNDS,
                // 3rd (1 + 1 Wis + Protection domain): dispel magic, magic circle against evil; protection from energy
                SpellNames.DISPEL_MAGIC, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellNames.PROTECTION_FROM_ENERGY
            },
            CreatureTags = new List<string> { "Humanoid", "Human", "Good" },
            AIBehavior = NPCAIBehavior.DefensiveMelee,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.82f, 0.86f, 0.95f, 1f),
            PanelColor = new Color(0.22f, 0.24f, 0.34f, 0.85f),
            NameColor = new Color(0.93f, 0.96f, 1f),
            Description = "A devoted battle-priest used as a good-aligned divine caster target for fiendish smite testing."
        });
    }

    private static void RegisterArcaneMissileAdept()
    {
        Register(new NPCDefinition
        {
            Id = "arcane_missile_adept",
            IsTestFixture = true,
            Name = "Arcane Missile Adept",
            Level = 5,
            CharacterClass = "Wizard",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            STR = 8,
            DEX = 14,
            CON = 12,
            WIS = 10,
            INT = 18,
            CHA = 10,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 19, // 4 (maximum first die) + 4d4 averaged 10 + CON 5 (elite, DMG p.110; CRE-058)
            FirstHitDieMaximized = true,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.QUARTERSTAFF, EquipSlot.RightHand)
            },
            KnownSpellIds = new List<string> { SpellNames.MAGIC_MISSILE },
            PreparedSpellSlotIds = new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE },
            CreatureTags = new List<string> { "Humanoid", "Arcane", "AI:MagicMissileOnly" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Evoker,
            SpriteColor = new Color(0.62f, 0.66f, 0.92f, 1f),
            PanelColor = new Color(0.16f, 0.14f, 0.32f, 0.85f),
            NameColor = new Color(0.9f, 0.9f, 1f),
            Description = "Enemy wizard test NPC configured to only cast Magic Missile; Shield mitigation happens during resolution."
        });
    }

    private static void RegisterProtectionFromEvilTestCasters()
    {
        Register(new NPCDefinition
        {
            Id = "evil_enchanter_test",
            Name = "Vhalzor the Corrupter",
            Level = 10,
            CharacterClass = "Wizard",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // test fixture: the evil enchanter (CRE-056)
            HitDice = 10,
            SizeCategory = SizeCategory.Medium,
            STR = 8,
            DEX = 14,
            CON = 12,
            WIS = 12,
            INT = 30,
            CHA = 16,
            BAB = 5,
            BaseSpeed = 6,
            BaseHitDieHP = 58,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.QUARTERSTAFF, EquipSlot.RightHand)
            },
            KnownSpellIds = new List<string> { SpellNames.CHARM_PERSON },
            PreparedSpellSlotIds = new List<string>
            {
                SpellNames.CHARM_PERSON, SpellNames.CHARM_PERSON, SpellNames.CHARM_PERSON, SpellNames.CHARM_PERSON, SpellNames.CHARM_PERSON, SpellNames.CHARM_PERSON
            },
            CreatureTags = new List<string> { "Humanoid", "Arcane", "Evil", "ProtectionFromEvilTest" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.74f, 0.42f, 0.78f, 1f),
            PanelColor = new Color(0.22f, 0.1f, 0.26f, 0.88f),
            NameColor = new Color(0.96f, 0.82f, 1f),
            Description = "Dedicated Protection from Evil benchmark caster: repeatedly casts Charm Person with extremely high save DC pressure."
        });
    }

    private static void RegisterProtectionFromEvilTestMelee()
    {
        Register(new NPCDefinition
        {
            Id = "evil_goblin_test",
            Name = "Goblin Ravager",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // goblin: usually neutral evil (MM p.133)
            HitDice = 4,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = true,
            STR = 14,
            DEX = 14,
            CON = 12,
            WIS = 8,
            INT = 8,
            CHA = 8,
            BAB = 4,
            BaseSpeed = 6,
            BaseHitDieHP = 32,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.MORNINGSTAR, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "Goblin", "Evil", "ProtectionFromEvilTest" },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.52f, 0.76f, 0.52f, 1f),
            PanelColor = new Color(0.18f, 0.28f, 0.16f, 0.88f),
            NameColor = new Color(0.9f, 1f, 0.9f),
            Description = "Melee evil humanoid used to verify Protection from Evil's +2 deflection AC against standard weapon attacks."
        });
    }

    private static void RegisterProtectionFromEvilTestControls()
    {
        Register(new NPCDefinition
        {
            Id = "neutral_bandit_test",
            Name = "Neutral Bandit",
            Level = 3,
            CharacterClass = "Rogue",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture: the neutral melee control (CRE-056)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            STR = 12,
            DEX = 16,
            CON = 12,
            WIS = 11,
            INT = 10,
            CHA = 10,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 18,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.SHORT_SWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "Human", "ProtectionFromEvilTest", "ControlTest" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.76f, 0.74f, 0.62f, 1f),
            PanelColor = new Color(0.2f, 0.2f, 0.2f, 0.88f),
            NameColor = new Color(0.96f, 0.94f, 0.84f),
            Description = "Neutral melee control for Protection from Evil AC validation (should NOT trigger +2 deflection bonus)."
        });

        Register(new NPCDefinition
        {
            Id = "neutral_mage_test",
            Name = "Neutral Mage",
            Level = 3,
            CharacterClass = "Wizard",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture: the neutral caster control (CRE-056)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 13,
            CON = 12,
            WIS = 14,
            INT = 16,
            CHA = 10,
            BAB = 1,
            BaseSpeed = 6,
            BaseHitDieHP = 15,
            KnownSpellIds = new List<string> { SpellNames.DAZE },
            PreparedSpellSlotIds = new List<string> { SpellNames.DAZE, SpellNames.DAZE, SpellNames.DAZE, SpellNames.DAZE },
            CreatureTags = new List<string> { "Humanoid", "Arcane", "ProtectionFromEvilTest", "ControlTest" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.62f, 0.72f, 0.92f, 1f),
            PanelColor = new Color(0.14f, 0.18f, 0.34f, 0.88f),
            NameColor = new Color(0.88f, 0.94f, 1f),
            Description = "Neutral caster control for Protection from Evil save validation (Daze should NOT gain +2 save bonus)."
        });

        Register(new NPCDefinition
        {
            Id = "evil_acolyte_test",
            Name = "Evil Acolyte",
            Level = 3,
            CharacterClass = "Cleric",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // test fixture: the evil caster control (CRE-056)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 11,
            CON = 12,
            WIS = 16,
            INT = 12,
            CHA = 13,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 20,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.CHAIN_SHIRT, EquipSlot.Armor)
            },
            KnownSpellIds = new List<string> { SpellNames.DAZE },
            PreparedSpellSlotIds = new List<string> { SpellNames.DAZE, SpellNames.DAZE, SpellNames.DAZE, SpellNames.DAZE },
            CreatureTags = new List<string> { "Humanoid", "Divine", "Evil", "ProtectionFromEvilTest", "ControlTest" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Spellcaster,
            SpriteColor = new Color(0.86f, 0.52f, 0.52f, 1f),
            PanelColor = new Color(0.34f, 0.14f, 0.14f, 0.88f),
            NameColor = new Color(1f, 0.9f, 0.9f),
            Description = "Evil caster control for Protection from Evil save validation (Daze should gain +2 resistance bonus)."
        });
    }

    private static void RegisterWindDispersionTestCasters()
    {
        Register(new NPCDefinition
        {
            Id = "gust_druid",
            IsTestFixture = true,
            Name = "Zephyr Windcaller",
            Level = 5,
            CharacterClass = "Wizard",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 12,
            CON = 14,
            WIS = 12,
            INT = 16,
            CHA = 12,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 22,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.QUARTERSTAFF, EquipSlot.RightHand)
            },
            KnownSpellIds = new List<string> { SpellNames.OBSCURING_MIST },
            PreparedSpellSlotIds = new List<string> { SpellNames.OBSCURING_MIST, SpellNames.OBSCURING_MIST, SpellNames.OBSCURING_MIST },
            CreatureTags = new List<string> { "Humanoid", "Arcane", "WindDispersionTest" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Evoker,
            SpriteColor = new Color(0.58f, 0.84f, 0.72f, 1f),
            PanelColor = new Color(0.14f, 0.28f, 0.22f, 0.88f),
            NameColor = new Color(0.86f, 1f, 0.92f),
            Description = "Primary caster for Obscuring Mist concealment test coverage."
        });

        Register(new NPCDefinition
        {
            Id = "mist_wizard",
            IsTestFixture = true,
            Name = "Misty Veilweaver",
            Level = 5,
            CharacterClass = "Wizard",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 5,
            SizeCategory = SizeCategory.Medium,
            STR = 8,
            DEX = 14,
            CON = 12,
            WIS = 12,
            INT = 18,
            CHA = 10,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 20,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.QUARTERSTAFF, EquipSlot.RightHand)
            },
            KnownSpellIds = new List<string> { SpellNames.OBSCURING_MIST, SpellNames.MAGIC_MISSILE },
            PreparedSpellSlotIds = new List<string> { SpellNames.OBSCURING_MIST, SpellNames.MAGIC_MISSILE },
            CreatureTags = new List<string> { "Humanoid", "Arcane", "WindDispersionTest" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Evoker,
            SpriteColor = new Color(0.76f, 0.80f, 0.92f, 1f),
            PanelColor = new Color(0.18f, 0.20f, 0.30f, 0.88f),
            NameColor = new Color(0.92f, 0.94f, 1f),
            Description = "Support wizard for concealment verification and force spell control."
        });

        Register(new NPCDefinition
        {
            Id = "test_halfling_gust",
            Name = "Finn Lightfoot",
            Level = 2,
            CharacterClass = "Rogue",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            SizeCategory = SizeCategory.Small,
            STR = 8,
            DEX = 14,
            CON = 10,
            WIS = 10,
            INT = 10,
            CHA = 12,
            BAB = 1,
            BaseSpeed = 4,
            BaseHitDieHP = 12,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.SHORT_SWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "WindDispersionTest", "SmallTarget" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.92f, 0.84f, 0.55f, 1f),
            PanelColor = new Color(0.24f, 0.20f, 0.10f, 0.88f),
            NameColor = new Color(1f, 0.96f, 0.8f),
            Description = "Small target used to validate failed-save prone + knockback from Gust of Wind."
        });

        Register(new NPCDefinition
        {
            Id = "test_fighter_gust",
            Name = "Roland Ironheart",
            Level = 2,
            CharacterClass = "Fighter",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            STR = 14,
            DEX = 12,
            CON = 14,
            WIS = 10,
            INT = 10,
            CHA = 10,
            BAB = 2,
            BaseSpeed = 6, // 30 ft base; the chainmail slows it to 20 ft (PHB p.123, ITM-010)
            BaseHitDieHP = 20,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_WOODEN, EquipSlot.LeftHand),
                new EquipmentSlotPair(ItemIDs.CHAINMAIL, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "WindDispersionTest", "MediumTarget" },
            AIBehavior = NPCAIBehavior.DefensiveMelee,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.76f, 0.78f, 0.82f, 1f),
            PanelColor = new Color(0.20f, 0.22f, 0.28f, 0.88f),
            NameColor = new Color(0.94f, 0.96f, 1f),
            Description = "Medium target used to validate prone-only Gust of Wind effect on failed Fortitude save."
        });

        Register(new NPCDefinition
        {
            Id = "test_barbarian_gust",
            Name = "Throk the Mighty",
            Level = 2,
            CharacterClass = "Barbarian",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            STR = 16,
            DEX = 10,
            CON = 16,
            WIS = 10,
            INT = 8,
            CHA = 8,
            BAB = 2,
            BaseSpeed = 6, // 30 ft base: fast movement adds its 10 ft (PHB p.25) and the hide armor then slows 40 ft to 30 ft (PHB p.123, ITM-010)
            BaseHitDieHP = 24,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.GREATAXE, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.HIDE_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "WindDispersionTest", "MediumTarget", "HighFortitude" },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.78f, 0.52f, 0.42f, 1f),
            PanelColor = new Color(0.30f, 0.14f, 0.10f, 0.88f),
            NameColor = new Color(1f, 0.88f, 0.82f),
            Description = "High-Fortitude medium target used to demonstrate successful save resistance."
        });

        Register(new NPCDefinition
        {
            Id = "test_ogre_gust",
            Name = "Gruumsh Bonecrusher",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Giant",
            CharacterAlignment = Alignment.ChaoticEvil, // ogre: usually chaotic evil (MM p.199)
            HitDice = 1,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = true,
            STR = 19,
            DEX = 8,
            CON = 13,
            WIS = 10,
            INT = 6,
            CHA = 7,
            BAB = 1,
            BaseSpeed = 8,
            BaseHitDieHP = 20,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.GREATCLUB, EquipSlot.RightHand)
            },
            CreatureTags = new List<string> { "Giant", "WindDispersionTest", "LargeTarget" },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.65f, 0.55f, 0.45f, 1f),
            PanelColor = new Color(0.25f, 0.12f, 0.08f, 0.88f),
            NameColor = new Color(1f, 0.85f, 0.65f),
            Description = "Large target used to validate checked (cannot advance) Gust of Wind result on failed save."
        });

        Register(new NPCDefinition
        {
            Id = "test_archer_gust",
            Name = "Elara Keeneye",
            Level = 2,
            CharacterClass = "Ranger",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 14,
            CON = 10,
            WIS = 12,
            INT = 10,
            CHA = 10,
            BAB = 2,
            BaseSpeed = 6,
            BaseHitDieHP = 14,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LONGBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LONGSWORD, EquipSlot.LeftHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "WindDispersionTest", "ArcherControl" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.70f, 0.86f, 0.70f, 1f),
            PanelColor = new Color(0.15f, 0.24f, 0.15f, 0.88f),
            NameColor = new Color(0.88f, 1f, 0.88f),
            Description = "Ranged control target positioned off the wind line to validate concealment attacks."
        });
    }

    private static void RegisterObscuringMistRangedOnlyTestNPCs()
    {
        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_north",
            Name = "Aelindra Swiftarrow",
            Level = 4,
            CharacterClass = "Ranger",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            STR = 12,
            DEX = 18,
            CON = 12,
            WIS = 14,
            INT = 10,
            CHA = 10,
            BAB = 4,
            BaseSpeed = 6,
            BaseHitDieHP = 28,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LONGBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "North" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.74f, 0.92f, 0.74f, 1f),
            PanelColor = new Color(0.15f, 0.23f, 0.14f, 0.88f),
            NameColor = new Color(0.93f, 1f, 0.92f),
            Description = "Elven longbow specialist positioned north of the mist for ranged-only concealment tests."
        });

        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_ne",
            Name = "Marcus Longshot",
            Level = 4,
            CharacterClass = "Ranger",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            STR = 14,
            DEX = 16,
            CON = 14,
            WIS = 14,
            INT = 10,
            CHA = 10,
            BAB = 4,
            BaseSpeed = 6,
            BaseHitDieHP = 32,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.LONGBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "Northeast" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.80f, 0.86f, 0.72f, 1f),
            PanelColor = new Color(0.20f, 0.24f, 0.14f, 0.88f),
            NameColor = new Color(0.98f, 0.96f, 0.84f),
            Description = "Human ranger on the northeast lane for diagonal concealment targeting checks."
        });

        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_east",
            Name = "Garrick Strongbow",
            Level = 4,
            CharacterClass = "Fighter",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            STR = 16,
            DEX = 16,
            CON = 14,
            WIS = 10,
            INT = 10,
            CHA = 10,
            BAB = 4,
            BaseSpeed = 6,
            BaseHitDieHP = 34,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.COMPOSITE_LONGBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "East" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.84f, 0.76f, 0.66f, 1f),
            PanelColor = new Color(0.24f, 0.18f, 0.12f, 0.88f),
            NameColor = new Color(1f, 0.92f, 0.84f),
            Description = "Fighter archer using a composite longbow to validate Strength-to-damage ranged output."
        });

        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_se",
            Name = "Pip Quickfingers",
            Level = 4,
            CharacterClass = "Rogue",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 4,
            SizeCategory = SizeCategory.Small,
            STR = 10,
            DEX = 18,
            CON = 12,
            WIS = 12,
            INT = 12,
            CHA = 10,
            BAB = 3,
            BaseSpeed = 4,
            BaseHitDieHP = 22,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.SHORTBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "Southeast", "SmallTarget" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.95f, 0.84f, 0.56f, 1f),
            PanelColor = new Color(0.28f, 0.22f, 0.10f, 0.88f),
            NameColor = new Color(1f, 0.97f, 0.86f),
            Description = "Halfling shortbow shooter for small-size ranged accuracy and concealment behavior checks."
        });

        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_south",
            Name = "Borlin Ironbolt",
            Level = 4,
            CharacterClass = "Fighter",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 4,
            SizeCategory = SizeCategory.Medium,
            STR = 14,
            DEX = 14,
            CON = 16,
            WIS = 10,
            INT = 10,
            CHA = 8,
            BAB = 4,
            BaseSpeed = 6, // 30 ft base; the chainmail slows it to 20 ft (PHB p.123, ITM-010)
            BaseHitDieHP = 38,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.CROSSBOW_HEAVY, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.CHAINMAIL, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "South", "Crossbow" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.76f, 0.78f, 0.84f, 1f),
            PanelColor = new Color(0.18f, 0.20f, 0.26f, 0.88f),
            NameColor = new Color(0.94f, 0.96f, 1f),
            Description = "Dwarven heavy crossbowman testing slower, high-impact ranged attacks into total concealment."
        });

        Register(new NPCDefinition
        {
            Id = "ranged_test_archer_west",
            Name = "Kira Windrunner",
            Level = 3,
            CharacterClass = "Ranger",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 16,
            CON = 12,
            WIS = 14,
            INT = 10,
            CHA = 12,
            BAB = 3,
            BaseSpeed = 6,
            BaseHitDieHP = 24,
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(ItemIDs.SHORTBOW, EquipSlot.RightHand),
                new EquipmentSlotPair(ItemIDs.LEATHER_ARMOR, EquipSlot.Armor)
            },
            CreatureTags = new List<string> { "Humanoid", "ObscuringMistRangedOnly", "Archer", "West", "Scout" },
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.70f, 0.90f, 0.86f, 1f),
            PanelColor = new Color(0.12f, 0.24f, 0.22f, 0.88f),
            NameColor = new Color(0.88f, 1f, 0.98f),
            Description = "Mobile western scout with shortbow used to validate ranged-only reposition/search behavior."
        });
    }

    private static void RegisterTargetDummy()
    {
        Register(new NPCDefinition
        {
            Id = "target_dummy",
            Name = "Arcane Target Dummy",
            Level = 1,
            CharacterClass = "Commoner",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.TrueNeutral, // test fixture without a Monster Manual entry: neutral (CRE-056)
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            STR = 10,
            DEX = 10,
            CON = 1,
            WIS = 1,
            INT = 1,
            CHA = 1,
            BAB = 0,
            BaseSpeed = 6,
            NaturalArmorBonus = -4,
            FortitudeSaveOverride = SaveProgression.Poor,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            BaseHitDieHP = 50,
            CreatureTags = new List<string> { "Humanoid", "Training" },
            AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless,
            SpriteColor = new Color(0.62f, 0.58f, 0.46f, 1f),
            PanelColor = new Color(0.28f, 0.24f, 0.18f, 0.85f),
            NameColor = new Color(1f, 0.92f, 0.78f),
            Description = "Training target with very low defenses that only performs basic melee attacks."
        });
    }

    private static void RegisterXPPinataGoblin()
    {
        Register(new NPCDefinition
        {
            Id = "xp_pinata_goblin",
            Name = "XP Piñata Goblin",
            Description = "A magically weakened goblin used for XP/level-up validation. It dies in one hit but awards CR 15 XP.",
            ChallengeRating = "15",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            CharacterAlignment = Alignment.NeutralEvil, // goblin: usually neutral evil (MM p.133)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            STR = 6,
            DEX = 8,
            CON = 6,
            WIS = 6,
            INT = 6,
            CHA = 6,
            BAB = 0,
            BaseSpeed = 6,
            BaseHitDieHP = 1,
            NaturalArmorBonus = -5,
            FortitudeSaveOverride = SaveProgression.Poor,
            ReflexSaveOverride = SaveProgression.Poor,
            WillSaveOverride = SaveProgression.Poor,
            CreatureTags = new List<string> { "Humanoid", "Goblin", "Goblinoid", "Training", "Test", "XP" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.84f, 0.96f, 0.42f, 1f),
            PanelColor = new Color(0.35f, 0.3f, 0.08f, 0.88f),
            NameColor = new Color(1f, 0.96f, 0.62f)
        });
    }
}
