using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Monster Manual creatures: L
/// </summary>
public static partial class NPCDatabase
{
    private static void RegisterCreatures_L()
    {
        RegisterLanternArchon();
        RegisterLemure();
        RegisterLich();
        RegisterLion();
        RegisterDireLion();
    
        RegisterSummonLargeShark();
        RegisterSummonLargeViper();
        RegisterLizardfolk();
        RegisterLocustSwarm();
        RegisterLeopard();

    }

    /// <summary>
    /// Lantern Archon (CR 2) — Small outsider (archon, extraplanar, good, lawful).
    /// MM 3.5e p.16. 1 HD, fly 60 ft (perfect), light rays (ranged touch 1d6),
    /// aura of menace, magic circle against evil, teleport, aid.
    /// </summary>
    private static void RegisterLanternArchon()
    {
        Register(new NPCDefinition
        {
            Id = "lantern_archon",
            Name = "Lantern Archon",
            ChallengeRating = "2",
            Level = 1,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulGood, // always lawful good (MM p.16)
            HitDice = 1,
            SizeCategory = SizeCategory.Small,
            IsTallCreature = false,
            STR = 1, DEX = 11, CON = 12, WIS = 11, INT = 6, CHA = 10,
            BAB = 1,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // Light rays — 2 ranged touch attacks, 1d6 damage each, range 30 ft.
                new NaturalAttackDefinition { Name = "Light Ray", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.None, Range = 6, IsPrimary = true }
            },
            BaseSpeed = 0, // MM p.16: no land speed, fly 60 ft. (perfect)
            FlySpeedFeet = 60,
            FlyManeuverability = FlyManeuverability.Perfect,
            FliesWithoutWings = true,
            BaseHitDieHP = 6, // 1d8+1
            DamageReductionAmount = 10,
            DamageReductionBypass = DamageBypassTag.Evil,
            SpellResistance = 12,
            DamageImmunities = new List<DamageType> { DamageType.Electricity },
            Immunities = new CreatureImmunities
            {
                immuneToElectricity = true
            },
            CreatureTags = new List<string> { "Outsider", "Archon", "Extraplanar", "Good", "Lawful", "MM35", "SummonBase" },
            SpecialAbilities = new List<string>
            {
                "Light rays (2 ranged touch +1, 1d6 each, 30 ft.)",
                "Aura of Menace (Will DC 12 or -2 attacks/AC/saves for 24 hrs; MM p.16)",
                "Magic Circle Against Evil (continuous)",
                "Teleport (at will, self + 50 lbs)",
                "Glow: bright light 20 ft., dim light 40 ft. (MM p.16)",
                MonsterSpellLikeData.Text("lantern_archon"),
                "DR 10/evil and magic",
                "SR 12",
                "Immunity to electricity and petrification",
                "Fly 60 ft. (perfect)",
                "Darkvision 60 ft.",
                "Low-light vision",
                "+4 racial vs poison",
                "Tongues (continuous)",
                "Alignment: Lawful Good"
            },
            // The MM's spell-like abilities as data (MonsterSpellLikeData; batch 16 step 17), printed in the list above.
            SpellLikeAbilities = MonsterSpellLikeData.For("lantern_archon"),
            AIBehavior = NPCAIBehavior.RangedKiter,
            AIProfileArchetype = NPCAIProfileArchetype.Ranged,
            SpriteColor = new Color(1f, 0.98f, 0.7f, 1f),
            PanelColor = new Color(0.3f, 0.28f, 0.12f, 0.85f),
            NameColor = new Color(1f, 1f, 0.85f),
            Glow = LightEmission.TorchlikeGlow, // MM p.16: only its destruction ends the glow
            Description = "Monster Manual lantern archon (CR 2). Glowing orb celestial with light ray attacks, DR 10/evil and magic, SR 12, aura of menace. MM 3.5e p.16."
        });
    }

    private static void RegisterLemure()
    {
        Register(new NPCDefinition
        {
            Id = "lemure",
            Name = "Lemure",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.LawfulEvil, // always lawful evil (MM p.57)
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 11, DEX = 10, CON = 12, WIS = 11, INT = CharacterStats.NO_SCORE, CHA = 5,
            BAB = 2,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 4,
            BaseHitDieHP = 11,
            CreatureTags = new List<string> { "Outsider", "Evil", "Lawful", "Extraplanar", "Baatezu", "MM35", "Devil" },
            DamageReductionAmount = 5,
            DamageReductionBypass = DamageBypassTag.Good | DamageBypassTag.Silver,
            DamageResistances = new List<DamageResistanceEntry>
            {
                new DamageResistanceEntry { Type = DamageType.Acid, Amount = 10 },
                new DamageResistanceEntry { Type = DamageType.Cold, Amount = 10 }
            },
            DamageImmunities = new List<DamageType> { DamageType.Fire },
            Immunities = ImmunityPresets.Combine(ImmunityPresets.DevilImmunities(), ImmunityPresets.MindlessImmunities()),
            IsMindless = true,
            RegenerationAmount = 2,
            RegenerationSuppressedBy = DamageBypassTag.Good | DamageBypassTag.Silver,
            SpecialAbilities = new List<string>
            {
                "DR 5/good or silver",
                "Immunity to fire",
                "See in Darkness (Su)",
                "Darkvision 60 ft.",
                "Poison immunity",
                "Mind-affecting immunity",
                "Resist acid 10",
                "Resist cold 10",
                "Regeneration 2 (suppressed by good or silver)"
            },
            AIProfileArchetype = NPCAIProfileArchetype.Berserk,
            SpriteColor = new Color(0.58f, 0.24f, 0.24f, 1f),
            PanelColor = new Color(0.22f, 0.08f, 0.08f, 0.85f),
            NameColor = new Color(0.95f, 0.66f, 0.66f),
            Description = "Monster Manual lemure devil. Sluggish fiend with infernal resistances and relentless regeneration."
        });
    }

    /// <summary>
    /// Lich (CR 13) — Medium undead.
    /// MM 3.5e p.166. Template applied to an 11th-level human wizard.
    /// Paralyzing touch, fear aura 60 ft., full wizard spell repertoire,
    /// DR 15/bludgeoning+magic, immune to cold/electricity/polymorph/mind-affecting.
    /// </summary>
    private static void RegisterLich()
    {
        Register(new NPCDefinition
        {
            Id = "lich",
            Name = "Lich",
            ChallengeRating = "13", // the wizard 11's CR + 2 (MM p.167)
            Level = 11,
            CharacterClass = "Wizard",
            CreatureType = "Undead",
            CharacterAlignment = Alignment.NeutralEvil,
            HitDice = 11,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 10, DEX = 16, CON = CharacterStats.NO_SCORE, WIS = 14, INT = 22, CHA = 18, // Dex and Wis: MM p.167 (Int and Cha: CRE-333)
            NaturalArmorBonus = 5,
            DamageReductionAmount = 15,
            DamageReductionBypass = DamageBypassTag.Bludgeoning | DamageBypassTag.Magic,
            DamageImmunities = new List<DamageType> { DamageType.Cold, DamageType.Electricity },
            Immunities = new CreatureImmunities
            {
                ImmuneToCriticalHits = true,
                ImmuneToMindAffecting = true,
                ImmuneToPoison = true,
                immuneToElectricity = true,
                immuneToCold = true
            },
            BaseSpeed = 6,
            BaseHitDieHP = 74, // MM p.166: 11d12+3 (74 hp), Toughness included (CRE-041)
            BAB = 5,
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Fear Aura",
                // MM p.167 (batch 16 step 19, R9, DR9): a creature of fewer than 5 HD within 60 ft. that looks at the lich saves
                // at its own turn start (AuraTriggerRules.SightSaveAtTurnStart) or is affected as by the fear spell (PHB
                // p.229: a living creature, panicked 1 round per level) from a sorcerer of the lich's level, 11. A save
                // negates (the entry's "must succeed or be affected", so no shaken round) and gives 24-hour immunity;
                // the entry spares no creature, so allies save too (delegated RAW readings 2026-12-08). The DC is 10 +
                // 1/2 HD + Cha (MM p.167) at this entry's Charisma 18 (the MM sample's is 13, DC 16: CRE-333).
                SaveDC = 19,
                IsWillSave = true,
                RangeFeet = 60,
                Trigger = AuraTrigger.Sight,
                Effect = AuraEffectType.Panicked,
                EffectCasterLevel = 11,
                HdCap = 5,
                GrantsImmunityOnSave = true,
                AffectsAllCreatures = true,
                LivingOnly = true,
                IsFear = true,
                IsMindAffecting = true
            },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Paralyzing Touch", DamageDice = 8, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.None, Range = 1, IsPrimary = true,
                    ParalysisOnHitDC = 19, ParalysisOnHitDurationRounds = 10
                }
            },
            KnownSpellIds = new List<string>
            {
                // Cantrips / Level 0 (not typically tracked but included for completeness)
                SpellNames.RAY_OF_FROST,
                SpellNames.DETECT_MAGIC,
                // Level 1
                SpellNames.MAGIC_MISSILE,
                SpellNames.SHIELD,
                SpellNames.MAGE_ARMOR,
                SpellNames.CAUSE_FEAR,
                SpellNames.RAY_OF_ENFEEBLEMENT,
                SpellNames.CHILL_TOUCH,
                // Level 2
                SpellNames.MIRROR_IMAGE,
                SpellNames.INVISIBILITY,
                SpellNames.WEB,
                SpellNames.GHOUL_TOUCH,
                SpellNames.SPECTRAL_HAND,
                SpellNames.FALSE_LIFE,
                SpellNames.SCORCHING_RAY,
                // Level 3
                SpellNames.FIREBALL,
                SpellNames.LIGHTNING_BOLT,
                SpellNames.DISPEL_MAGIC,
                SpellNames.HASTE,
                SpellNames.SLOW,
                SpellNames.VAMPIRIC_TOUCH,
                SpellNames.DISPLACEMENT,
                SpellNames.FEAR,
                // Level 4
                SpellNames.GREATER_INVISIBILITY,
                SpellNames.STONESKIN,
                SpellNames.WALL_OF_FIRE,
                SpellNames.PHANTASMAL_KILLER,
                SpellNames.BESTOW_CURSE,
                SpellNames.ENERVATION,
                SpellNames.DIMENSION_DOOR,
                // Level 5
                SpellNames.CONE_OF_COLD,
                SpellNames.WALL_OF_FORCE,
                SpellNames.HOLD_MONSTER,
                SpellNames.DOMINATE_PERSON,
                // Level 6
                SpellNames.CHAIN_LIGHTNING,
                SpellNames.CIRCLE_OF_DEATH,
                SpellNames.DISINTEGRATE,
                SpellNames.GLOBE_OF_INVULNERABILITY,
                SpellNames.FLESH_TO_STONE
            },
            PreparedSpellSlotIds = new List<string>
            {
                // Level 1 (4 slots)
                SpellNames.MAGIC_MISSILE,
                SpellNames.SHIELD,
                SpellNames.RAY_OF_ENFEEBLEMENT,
                SpellNames.CAUSE_FEAR,
                // Level 2 (3 slots)
                SpellNames.MIRROR_IMAGE,
                SpellNames.FALSE_LIFE,
                SpellNames.SCORCHING_RAY,
                // Level 3 (3 slots)
                SpellNames.FIREBALL,
                SpellNames.DISPEL_MAGIC,
                SpellNames.HASTE,
                // Level 4 (3 slots)
                SpellNames.GREATER_INVISIBILITY,
                SpellNames.STONESKIN,
                SpellNames.ENERVATION,
                // Level 5 (2 slots)
                SpellNames.CONE_OF_COLD,
                SpellNames.HOLD_MONSTER,
                // Level 6 (1 slot)
                SpellNames.CHAIN_LIGHTNING
            },
            CreatureTags = new List<string> { "Undead", "MM35" },
            Feats = new List<string> { "Combat Casting", "Craft Wondrous Item", "Improved Initiative", "Scribe Scroll", "Spell Focus", "Greater Spell Focus", "Toughness" },
            SpecialAbilities = new List<string>
            {
                "Fear Aura (Su): creatures of fewer than 5 HD within 60 ft. that look at the lich, Will DC 19 or panicked 11 rounds (as fear, CL 11th); immune 24 hours after a save",
                "Paralyzing Touch (Su): DC 19 Fort or paralyzed permanently (remove paralysis/break enchantment)",
                "DR 15/bludgeoning and magic",
                "Immune to cold, electricity, polymorph, mind-affecting",
                "Turn Resistance +4",
                "Darkvision 60 ft.",
                "Undead traits"
            },
            // The sample's possessions (MM p.167). The weapons of its attack lines are carried, so it fights with its touch.
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair(WondrousItemNames.BRACERS_OF_ARMOR_4, EquipSlot.Wrists),
                new EquipmentSlotPair(WondrousItemNames.CLOAK_OF_RESISTANCE_1, EquipSlot.Back),
                new EquipmentSlotPair(RingNames.RING_OF_PROTECTION_1, EquipSlot.LeftRing)
            },
            // Not as printed: the game's wand is caster level 1 (MM 9) with rolled charges (MM 50) and its scroll caster
            // level 7 (MM 8); the potion of gaseous form is missing because the game has no such spell.
            BackpackItemIds = new List<string>
            {
                ItemIDs.QUARTERSTAFF,
                ItemIDs.DAGGER,
                "mw_" + ItemIDs.CROSSBOW_LIGHT, // bolts come with it (GameManager.GrantDefaultAmmunition)
                WandFactory.GenerateWandId(SpellNames.MAGIC_MISSILE),
                ScrollFactory.GenerateScrollId(SpellNames.SUMMON_MONSTER_4, "Arcane")
            },
            AIProfileArchetype = NPCAIProfileArchetype.Lich,
            SpriteColor = new Color(0.2f, 0.35f, 0.2f, 1f),
            PanelColor = new Color(0.06f, 0.14f, 0.06f, 0.9f),
            NameColor = new Color(0.4f, 0.9f, 0.4f),
            Description = "Lich (CR 13). Undead archmage with fear aura, paralyzing touch, and devastating wizard spells. MM 3.5e p.166."
        });
    }

    /// <summary>
    /// Lion (CR 3) — Large animal with pounce and rake.
    /// MM 3.5e p.274. 5 HD, pounce (full attack on charge), rake 1d4+2 (x2).
    /// </summary>
    private static void RegisterLion()
    {
        Register(new NPCDefinition
        {
            Id = "lion",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Lion",
            ChallengeRating = "3",
            Level = 5,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 5,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 21, DEX = 17, CON = 15, WIS = 12, INT = 2, CHA = 6,
            BAB = 3,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 32, // 5d8+10
            HasPounce = true,
            HasRake = true,
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = true },
            HasScent = true,
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Alertness", "Run" },
            SpecialAbilities = new List<string>
            {
                "Pounce (full attack on charge)",
                "Improved Grab (bite)",
                "Rake (2 × 1d4+2)",
                "Low-light vision",
                "Scent",
                "Skills: Balance +7",
                "Alignment: True Neutral"
            },
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Bite",
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.85f, 0.72f, 0.4f, 1f),
            PanelColor = new Color(0.28f, 0.22f, 0.1f, 0.85f),
            NameColor = new Color(1f, 0.92f, 0.7f),
            Description = "Monster Manual lion (CR 3). 2 claws +7 (1d4+5), bite +2 (1d8+2). Pounce, improved grab, rake 2×1d4+2. MM 3.5e p.274."
        });
    }

    /// <summary>
    /// Dire Lion (CR 5) — Large animal with pounce, improved grab, and rake.
    /// MM 3.5e p.63. 8 HD, pounce (full attack on charge), rake 1d6+3 (x2).
    /// Stronger version of lion used by Lion's Shield, Greater.
    /// </summary>
    private static void RegisterDireLion()
    {
        Register(new NPCDefinition
        {
            Id = "dire_lion",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Dire Lion",
            ChallengeRating = "5",
            Level = 8,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (dire animals, MM p.62-65)
            WillSaveOverride = SaveProgression.Good, // dire animals have a good Will save (MM p.62-65 stat blocks; animal type MM p.306)
            HitDice = 8,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 25, DEX = 15, CON = 17, WIS = 12, INT = 2, CHA = 10,
            BAB = 6,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            BaseSpeed = 8, // 40 ft.
            BaseHitDieHP = 60, // 8d8+24
            HasPounce = true,
            HasRake = true,
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 6, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = true },
            HasScent = true,
            CreatureTags = new List<string> { "Animal", "Dire", "MM35" },
            Feats = new List<string> { "Alertness", "Run", "Weapon Focus (Claw)" },
            SpecialAbilities = new List<string>
            {
                "Pounce (full attack on charge)",
                "Improved Grab (bite)",
                "Rake (2 × 1d6+3)",
                "Low-light vision",
                "Scent",
                "Alignment: True Neutral"
            },
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Bite",
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.78f, 0.62f, 0.30f, 1f),
            PanelColor = new Color(0.30f, 0.20f, 0.08f, 0.85f),
            NameColor = new Color(1f, 0.88f, 0.6f),
            Description = "Monster Manual dire lion (CR 5). 2 claws +12 (1d6+7), bite +7 (1d8+3). Pounce, improved grab, rake 2×1d6+3. MM 3.5e p.63."
        });
    }

    private static void RegisterSummonLargeShark()
    {
        Register(new NPCDefinition
        {
            Id = "large_shark",
            Name = "Large Shark",
            ChallengeRating = "2",
            Level = 4,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 17, DEX = 15, CON = 13, WIS = 12, INT = 1, CHA = 2,
            NaturalArmorBonus = 4,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthOneAndHalf, Range = 1, IsPrimary = true }
            },
            BaseSpeed = 8,
            BaseHitDieHP = 26,
            CreatureTags = new List<string> { "Animal", "Aquatic", "SummonBase" },
            Feats = new List<string> { "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10b)
            HasScent = true,
            SpecialAbilities = new List<string> { "Blindsense 30 ft. (underwater only)", "Keen scent 180 ft. (blood in the water up to a mile)" }, // MM p.279
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.62f, 0.7f, 0.78f, 1f),
            PanelColor = new Color(0.14f, 0.18f, 0.22f, 0.85f),
            NameColor = new Color(0.88f, 0.94f, 0.99f),
            Description = "Summon Monster baseline large shark."
        });
    }

    private static void RegisterSummonLargeViper()
    {
        Register(new NPCDefinition
        {
            Id = "large_viper",
            Name = "Large Viper",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral, // always neutral (MM p.268)
            HitDice = 3,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 10, DEX = 17, CON = 11, WIS = 12, INT = 1, CHA = 2,
            NaturalArmorBonus = 3,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // Bite +4 melee (1d4 plus poison) — uses Weapon Finesse (Dex to attack)
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true, PoisonOnHitId = "large_viper_poison" }
            },
            BaseSpeed = 4, // 20 ft., climb 20 ft., swim 20 ft.
            BaseHitDieHP = 13,
            CreatureTags = new List<string> { "Animal", "SummonBase" },
            Feats = new List<string> { "Alertness", "Weapon Finesse" }, // Alertness: MM skill feat added (CHR-067, combat basics step 10b; CRE-138)
            BonusFeats = new List<string> { "Weapon Finesse" }, // MM p.280: Weapon Finesse is a racial bonus feat (B)
            HasScent = true,
            SpecialAbilities = new List<string> { "Poison (Fort DC 11, 1d6 Con/1d6 Con)", "Scent" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.45f, 0.55f, 0.3f, 1f),
            PanelColor = new Color(0.18f, 0.22f, 0.1f, 0.85f),
            NameColor = new Color(0.88f, 0.94f, 0.72f),
            Description = "Large viper snake. Bite +4 (1d4 + poison Fort DC 11, 1d6 Con/1d6 Con). Weapon Finesse. MM 3.5e p.280."
        });
    }
    
    private static void RegisterLizardfolk()
    {
        Register(new NPCDefinition
        {
            Id = "lizardfolk",
            Name = "Lizardfolk",
            ChallengeRating = "1",
            Level = 2,
            CharacterClass = "Warrior",
            CreatureType = "Humanoid",
            ClassLevelsAreRacialHitDice = true, // 2 humanoid racial HD, not warrior levels (MM p.169, p.310)
            EntryShieldProficiency = true, // racial trait: proficient with simple weapons and shields (MM p.169)
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 2,
            BABOverride = BABProgression.Medium,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 10, CON = 13, WIS = 10, INT = 9, CHA = 10,
            NaturalArmorBonus = 5,
            BaseSpeed = 6,
            BaseHitDieHP = 11,
            BAB = 1,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Humanoid", "Reptilian", "MM35" }, // MM p.169: Humanoid (Reptilian); it swims but has no aquatic subtype
            Feats = new List<string> { "Multiattack" },
            SpecialAbilities = new List<string> { "Hold Breath (4× Con rounds)" },
            EquipmentIds = new List<EquipmentSlotPair>
            {
                new EquipmentSlotPair("club", EquipSlot.MainHand),
                new EquipmentSlotPair("heavy_wooden_shield", EquipSlot.OffHand)
            },
            BackpackItemIds = new List<string> { "javelin" },
            AIProfileArchetype = NPCAIProfileArchetype.Humanoid,
            SpriteColor = new Color(0.35f, 0.55f, 0.3f, 1f),
            PanelColor = new Color(0.12f, 0.2f, 0.08f, 0.85f),
            NameColor = new Color(0.6f, 0.85f, 0.5f),
            Description = "Lizardfolk (CR 1). Reptilian humanoid with claws and natural armor. MM 3.5e p.169."
        });
    }

    private static void RegisterLocustSwarm()
    {
        Register(new NPCDefinition
        {
            Id = "locust_swarm",
            Name = "Locust Swarm",
            ChallengeRating = "3",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Vermin",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 6,
            SizeCategory = SizeCategory.Diminutive,
            IsTallCreature = false,
            STR = 1, DEX = 19, CON = 8, WIS = 10, INT = 0, CHA = 2,
            NaturalArmorBonus = 0,
            IsMindless = true,
            IsSwarm = true,
            BaseSpeed = 2, // MM p.239: 10 ft., fly 30 ft. (poor)
            FlySpeedFeet = 30,
            FlyManeuverability = FlyManeuverability.Poor,
            BaseHitDieHP = 21,
            BAB = 4,
            Immunities = new CreatureImmunities { immuneToMindAffecting = true, immuneToWeaponDamage = true },
            SwarmTraits = new SwarmTraits { SwarmDamageDice = "2d6", SwarmDamageType = DamageType.Piercing, DistractionDC = 12 },
            NaturalAttacks = new List<NaturalAttackDefinition>(),
            CreatureTags = new List<string> { "Vermin", "Swarm", "MM35" },
            Feats = new List<string>(),
            SpecialAbilities = new List<string> { "Swarm Attack: 2d6 to creatures in space", "Distraction (Ex): DC 12 Fort or nauseated 1 round", "Immune to weapon damage", "Vermin traits (mindless)", "Fly 30 ft.", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Swarm, // hunts its enemies (MM p.239); Insect Plague sets the uncontrolled profile itself
            SpriteColor = new Color(0.45f, 0.5f, 0.3f, 1f),
            PanelColor = new Color(0.15f, 0.18f, 0.06f, 0.85f),
            NameColor = new Color(0.7f, 0.78f, 0.48f),
            Description = "Locust Swarm (CR 3). Diminutive vermin swarm with distraction. MM 3.5e p.239."
        });
    }

    /// <summary>
    /// Leopard (CR 2) — Medium animal.
    /// MM 3.5e p.274. Stealthy cat with pounce and improved grab.
    /// 3d8+6 HP (19), bite 1d6+3, 2 claws 1d3+1.
    /// </summary>
    private static void RegisterLeopard()
    {
        Register(new NPCDefinition
        {
            Id = "leopard",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Leopard",
            ChallengeRating = "2",
            Level = 3,
            CharacterClass = "Warrior",
            CreatureType = "Animal",
            CharacterAlignment = Alignment.TrueNeutral,
            HitDice = 3,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 16, DEX = 19, CON = 15, WIS = 12, INT = 2, CHA = 6,
            NaturalArmorBonus = 1,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 19,
            BAB = 2,
            HasPounce = true,
            HasImprovedGrab = true,
            IsQuadruped = true, // PHB p.162 quadruped drag multipliers (CMB-163)
            ImprovedGrabTriggerAttackName = "Bite", // MM p.274: "must hit with its bite attack"
            HasScent = true,
            HasRake = true,
            RakeAttack = new NaturalAttackDefinition { Name = "Rake", DamageDice = 3, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false },
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true },
                new NaturalAttackDefinition { Name = "Claw", DamageDice = 3, DamageCount = 1, Count = 2, BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false }
            },
            CreatureTags = new List<string> { "Animal", "MM35" },
            Feats = new List<string> { "Weapon Finesse", "Alertness" }, // MM skill feats added (CHR-067, combat basics step 10c)
            SpecialAbilities = new List<string> { "Pounce (Ex): full attack on charge", "Improved Grab (Ex): bite hit starts grapple", "Rake 1d3+1", "Scent", "Low-light vision", "Skills: Balance +12, Climb +11, Jump +11" },
            AIProfileArchetype = NPCAIProfileArchetype.Animal,
            SpriteColor = new Color(0.8f, 0.7f, 0.4f, 1f),
            PanelColor = new Color(0.28f, 0.22f, 0.1f, 0.85f),
            NameColor = new Color(0.92f, 0.82f, 0.5f),
            Description = "Leopard (CR 2). Stealthy cat with pounce, improved grab, and rake. MM 3.5e p.274."
        });
    }

}
