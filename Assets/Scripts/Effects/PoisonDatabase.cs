using System.Collections.Generic;

/// <summary>
/// Complete D&D 3.5e DMG poison catalog (Table 8-3, p.297).
/// Includes all core injury, contact, ingested, and inhaled poisons.
/// </summary>
public static class PoisonDatabase
{
    private static Dictionary<string, PoisonData> _poisons;

    public static void Initialize()
    {
        _poisons = new Dictionary<string, PoisonData>();

        // ========================================
        // INJURY POISONS (DMG p. 296-297)
        // ========================================

        _poisons["black_adder_venom"] = new PoisonData
        {
            Id = "black_adder_venom",
            Name = "Black Adder Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 120,
            Description = "Venom from black adder snake."
        };

        _poisons["bloodroot"] = new PoisonData
        {
            Id = "bloodroot",
            Name = "Bloodroot",
            Type = PoisonType.Injury,
            FortitudeDC = 12,
            InitialDamage = Damage(AbilityType.CON, "0"),
            SecondaryDamage = new List<AbilityDamageEffect>
            {
                new AbilityDamageEffect { Ability = AbilityType.CON, DamageAmount = "1d4", IsDrain = false },
                new AbilityDamageEffect { Ability = AbilityType.WIS, DamageAmount = "1d3", IsDrain = false }
            },
            PriceInGold = 100,
            Description = "Reddish root poison causing confusion and weakness."
        };

        _poisons["blue_whinnis"] = new PoisonData
        {
            Id = "blue_whinnis",
            Name = "Blue Whinnis",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.CON, "1"),
            SecondaryDamage = new List<AbilityDamageEffect>(),
            SecondarySpecialEffects = new List<PoisonSpecialEffect>
            {
                new PoisonSpecialEffect
                {
                    EffectType = PoisonEffectType.Unconsciousness,
                    DurationFormula = "1d3 hours",
                    AppliesToInitial = false,
                    AppliesToSecondary = true,
                    Description = "Victim falls unconscious for 1d3 hours."
                }
            },
            PriceInGold = 120,
            Description = "Blue crystalline powder poison."
        };

        _poisons["deathblade"] = new PoisonData
        {
            Id = "deathblade",
            Name = "Deathblade",
            Type = PoisonType.Injury,
            FortitudeDC = 20,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "2d6"),
            PriceInGold = 1800,
            Description = "One of the deadliest poisons, distilled from rare nightshade."
        };

        // The first unconsciousness lasts until the second save, 1 minute later (MM p.103, drow).
        _poisons["drow_poison"] = new PoisonData
        {
            Id = "drow_poison",
            Name = "Drow Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 13,
            InitialDamage = new List<AbilityDamageEffect>(),
            SecondaryDamage = new List<AbilityDamageEffect>(),
            InitialSpecialEffects = new List<PoisonSpecialEffect>
            {
                new PoisonSpecialEffect
                {
                    EffectType = PoisonEffectType.Unconsciousness,
                    DurationFormula = "1 minute",
                    AppliesToInitial = true,
                    AppliesToSecondary = false,
                    Description = "Victim falls unconscious for 1 minute."
                }
            },
            SecondarySpecialEffects = new List<PoisonSpecialEffect>
            {
                new PoisonSpecialEffect
                {
                    EffectType = PoisonEffectType.Unconsciousness,
                    DurationFormula = "2d4 hours",
                    AppliesToInitial = false,
                    AppliesToSecondary = true,
                    Description = "Victim stays unconscious for 2d4 hours."
                }
            },
            PriceInGold = 75,
            Description = "Knockout poison of the drow. Fort DC 13 or unconscious; a failed second save makes it last 2d4 hours."
        };

        _poisons["giant_wasp_poison"] = new PoisonData
        {
            Id = "giant_wasp_poison",
            Name = "Giant Wasp Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.DEX, "1d6"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d6"),
            PriceInGold = 210,
            Description = "Potent venom from giant wasp."
        };

        _poisons["giant_bee_poison"] = new PoisonData
        {
            Id = "giant_bee_poison",
            Name = "Giant Bee Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.CON, "1d4"), // MM p.284: 1d4 Con initial and secondary
            SecondaryDamage = Damage(AbilityType.CON, "1d4"),
            PriceInGold = 0,
            Description = "Venom delivered by a giant bee sting."
        };

        _poisons["greenblood_oil"] = new PoisonData
        {
            Id = "greenblood_oil",
            Name = "Greenblood Oil",
            Type = PoisonType.Injury,
            FortitudeDC = 13,
            InitialDamage = Damage(AbilityType.CON, "1"),
            SecondaryDamage = Damage(AbilityType.CON, "1d2"),
            PriceInGold = 100,
            Description = "Greenish, oily poison extracted from certain plants."
        };

        _poisons["large_scorpion_venom"] = new PoisonData
        {
            Id = "large_scorpion_venom",
            Name = "Large Scorpion Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.STR, "1d6"),
            SecondaryDamage = Damage(AbilityType.STR, "1d6"),
            PriceInGold = 200,
            Description = "Venom from large monstrous scorpion."
        };

        _poisons["medium_spider_venom"] = new PoisonData
        {
            Id = "medium_spider_venom",
            Name = "Medium Spider Venom (Vial)",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.STR, "1d4"),
            SecondaryDamage = Damage(AbilityType.STR, "1d4"),
            PriceInGold = 150,
            Description = "Bottled venom of a medium monstrous spider."
        };

        // The bite of the living Medium monstrous spider (MM p.288); medium_spider_venom is the DMG p.297 vial, DC 14.
        _poisons["medium_spider_poison"] = new PoisonData
        {
            Id = "medium_spider_poison",
            Name = "Medium Spider Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 12,
            InitialDamage = Damage(AbilityType.STR, "1d4"),
            SecondaryDamage = Damage(AbilityType.STR, "1d4"),
            PriceInGold = 0,
            Description = "Venom from a medium monstrous spider. Fort DC 12, initial and secondary 1d4 Str damage."
        };

        _poisons["large_spider_poison"] = new PoisonData
        {
            Id = "large_spider_poison",
            Name = "Large Spider Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 13,
            InitialDamage = Damage(AbilityType.STR, "1d6"),
            SecondaryDamage = Damage(AbilityType.STR, "1d6"),
            PriceInGold = 0,
            Description = "Venom from large monstrous spider. Fort DC 13, initial and secondary 1d6 Str damage."
        };

        _poisons["purple_worm_poison"] = new PoisonData
        {
            Id = "purple_worm_poison",
            Name = "Purple Worm Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 24,
            InitialDamage = Damage(AbilityType.STR, "1d6"),
            SecondaryDamage = Damage(AbilityType.STR, "2d6"),
            PriceInGold = 700,
            Description = "Extremely potent venom from purple worm."
        };

        _poisons["shadow_essence"] = new PoisonData
        {
            Id = "shadow_essence",
            Name = "Shadow Essence",
            Type = PoisonType.Injury,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.STR, "1", drain: true),
            SecondaryDamage = Damage(AbilityType.STR, "2d6"),
            PriceInGold = 250,
            Description = "Magical poison distilled from shadows; drains Strength, then damages it."
        };

        _poisons["small_centipede_poison"] = new PoisonData
        {
            Id = "small_centipede_poison",
            Name = "Small Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.DEX, "1d2"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d2"),
            PriceInGold = 90,
            Description = "Venom from small monstrous centipede."
        };

        _poisons["huge_centipede_poison"] = new PoisonData
        {
            Id = "huge_centipede_poison",
            Name = "Huge Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.DEX, "1d6"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d6"),
            PriceInGold = 0,
            Description = "Venom from huge monstrous centipede. Fort DC 14, initial and secondary 1d6 Dex damage."
        };

        _poisons["medium_centipede_poison"] = new PoisonData
        {
            Id = "medium_centipede_poison",
            Name = "Medium Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.DEX, "1d3"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d3"),
            PriceInGold = 0,
            Description = "Venom from medium monstrous centipede (giant centipede). Fort DC 10, initial and secondary 1d3 Dex damage."
        };

        // The natural poisons of MM creatures (no price: the bottled ones are the DMG entries above).
        // Monstrous centipedes (MM p.287); small_centipede_poison is the DMG p.297 vial, DC 11.
        _poisons["tiny_centipede_poison"] = new PoisonData
        {
            Id = "tiny_centipede_poison",
            Name = "Tiny Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.DEX, "1"),
            SecondaryDamage = Damage(AbilityType.DEX, "1"),
            PriceInGold = 0,
            Description = "Venom of a Tiny monstrous centipede. Fort DC 10, initial and secondary 1 Dex damage."
        };

        _poisons["small_monstrous_centipede_poison"] = new PoisonData
        {
            Id = "small_monstrous_centipede_poison",
            Name = "Small Monstrous Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.DEX, "1d2"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d2"),
            PriceInGold = 0,
            Description = "Venom of a Small monstrous centipede. Fort DC 10, initial and secondary 1d2 Dex damage."
        };

        _poisons["large_centipede_poison"] = new PoisonData
        {
            Id = "large_centipede_poison",
            Name = "Large Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.DEX, "1d4"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d4"),
            PriceInGold = 0,
            Description = "Venom of a Large monstrous centipede. Fort DC 11, initial and secondary 1d4 Dex damage."
        };

        _poisons["gargantuan_centipede_poison"] = new PoisonData
        {
            Id = "gargantuan_centipede_poison",
            Name = "Gargantuan Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.DEX, "1d8"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d8"),
            PriceInGold = 0,
            Description = "Venom of a Gargantuan monstrous centipede. Fort DC 17, initial and secondary 1d8 Dex damage."
        };

        _poisons["colossal_centipede_poison"] = new PoisonData
        {
            Id = "colossal_centipede_poison",
            Name = "Colossal Centipede Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 23,
            InitialDamage = Damage(AbilityType.DEX, "2d6"),
            SecondaryDamage = Damage(AbilityType.DEX, "2d6"),
            PriceInGold = 0,
            Description = "Venom of a Colossal monstrous centipede. Fort DC 23, initial and secondary 2d6 Dex damage."
        };

        // Monstrous scorpions (MM p.288); large_scorpion_venom is the DMG p.297 vial.
        _poisons["tiny_scorpion_poison"] = new PoisonData
        {
            Id = "tiny_scorpion_poison",
            Name = "Tiny Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 12,
            InitialDamage = Damage(AbilityType.CON, "1"),
            SecondaryDamage = Damage(AbilityType.CON, "1"),
            PriceInGold = 0,
            Description = "Venom of a Tiny monstrous scorpion. Fort DC 12, initial and secondary 1 Con damage."
        };

        _poisons["small_scorpion_poison"] = new PoisonData
        {
            Id = "small_scorpion_poison",
            Name = "Small Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 12,
            InitialDamage = Damage(AbilityType.CON, "1d2"),
            SecondaryDamage = Damage(AbilityType.CON, "1d2"),
            PriceInGold = 0,
            Description = "Venom of a Small monstrous scorpion. Fort DC 12, initial and secondary 1d2 Con damage."
        };

        _poisons["medium_scorpion_poison"] = new PoisonData
        {
            Id = "medium_scorpion_poison",
            Name = "Medium Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 13,
            InitialDamage = Damage(AbilityType.CON, "1d3"),
            SecondaryDamage = Damage(AbilityType.CON, "1d3"),
            PriceInGold = 0,
            Description = "Venom of a Medium monstrous scorpion. Fort DC 13, initial and secondary 1d3 Con damage."
        };

        _poisons["large_scorpion_poison"] = new PoisonData
        {
            Id = "large_scorpion_poison",
            Name = "Large Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.CON, "1d4"),
            SecondaryDamage = Damage(AbilityType.CON, "1d4"),
            PriceInGold = 0,
            Description = "Venom of a Large monstrous scorpion. Fort DC 14, initial and secondary 1d4 Con damage."
        };

        _poisons["huge_scorpion_poison"] = new PoisonData
        {
            Id = "huge_scorpion_poison",
            Name = "Huge Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 0,
            Description = "Venom of a Huge monstrous scorpion. Fort DC 18, initial and secondary 1d6 Con damage."
        };

        _poisons["gargantuan_scorpion_poison"] = new PoisonData
        {
            Id = "gargantuan_scorpion_poison",
            Name = "Gargantuan Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 23,
            InitialDamage = Damage(AbilityType.CON, "1d8"),
            SecondaryDamage = Damage(AbilityType.CON, "1d8"),
            PriceInGold = 0,
            Description = "Venom of a Gargantuan monstrous scorpion. Fort DC 23, initial and secondary 1d8 Con damage."
        };

        _poisons["colossal_scorpion_poison"] = new PoisonData
        {
            Id = "colossal_scorpion_poison",
            Name = "Colossal Scorpion Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 33,
            InitialDamage = Damage(AbilityType.CON, "1d10"),
            SecondaryDamage = Damage(AbilityType.CON, "1d10"),
            PriceInGold = 0,
            Description = "Venom of a Colossal monstrous scorpion. Fort DC 33, initial and secondary 1d10 Con damage."
        };

        // Monstrous spiders (MM p.288) and the spider swarm (MM p.239-240).
        _poisons["spider_swarm_poison"] = new PoisonData
        {
            Id = "spider_swarm_poison",
            Name = "Spider Swarm Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.STR, "1d3"),
            SecondaryDamage = Damage(AbilityType.STR, "1d3"),
            PriceInGold = 0,
            Description = "Venom of a spider swarm. Fort DC 11, initial and secondary 1d3 Str damage."
        };

        _poisons["tiny_spider_poison"] = new PoisonData
        {
            Id = "tiny_spider_poison",
            Name = "Tiny Spider Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.STR, "1d2"),
            SecondaryDamage = Damage(AbilityType.STR, "1d2"),
            PriceInGold = 0,
            Description = "Venom of a Tiny monstrous spider. Fort DC 10, initial and secondary 1d2 Str damage."
        };

        _poisons["small_spider_poison"] = new PoisonData
        {
            Id = "small_spider_poison",
            Name = "Small Spider Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.STR, "1d3"),
            SecondaryDamage = Damage(AbilityType.STR, "1d3"),
            PriceInGold = 0,
            Description = "Venom of a Small monstrous spider. Fort DC 10, initial and secondary 1d3 Str damage."
        };

        _poisons["huge_spider_poison"] = new PoisonData
        {
            Id = "huge_spider_poison",
            Name = "Huge Spider Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 16,
            InitialDamage = Damage(AbilityType.STR, "1d8"),
            SecondaryDamage = Damage(AbilityType.STR, "1d8"),
            PriceInGold = 0,
            Description = "Venom of a Huge monstrous spider. Fort DC 16, initial and secondary 1d8 Str damage."
        };

        _poisons["gargantuan_spider_poison"] = new PoisonData
        {
            Id = "gargantuan_spider_poison",
            Name = "Gargantuan Spider Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 20,
            InitialDamage = Damage(AbilityType.STR, "2d6"),
            SecondaryDamage = Damage(AbilityType.STR, "2d6"),
            PriceInGold = 0,
            Description = "Venom of a Gargantuan monstrous spider. Fort DC 20, initial and secondary 2d6 Str damage."
        };

        _poisons["colossal_spider_poison"] = new PoisonData
        {
            Id = "colossal_spider_poison",
            Name = "Colossal Spider Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 28,
            InitialDamage = Damage(AbilityType.STR, "2d8"),
            SecondaryDamage = Damage(AbilityType.STR, "2d8"),
            PriceInGold = 0,
            Description = "Venom of a Colossal monstrous spider. Fort DC 28, initial and secondary 2d8 Str damage."
        };

        // Small viper (MM p.281), hellwasp swarm (MM p.239), purple worm (MM p.211: the sting is DC 25, the DMG p.297 vial DC 24).
        _poisons["small_viper_poison"] = new PoisonData
        {
            Id = "small_viper_poison",
            Name = "Small Viper Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 10,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 0,
            Description = "Venom of a Small viper. Fort DC 10, initial and secondary 1d6 Con damage."
        };

        _poisons["hellwasp_swarm_poison"] = new PoisonData
        {
            Id = "hellwasp_swarm_poison",
            Name = "Hellwasp Swarm Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.DEX, "1d6"),
            SecondaryDamage = Damage(AbilityType.DEX, "1d6"),
            PriceInGold = 0,
            Description = "Venom of a hellwasp swarm. Fort DC 18, initial and secondary 1d6 Dex damage."
        };

        _poisons["purple_worm_sting"] = new PoisonData
        {
            Id = "purple_worm_sting",
            Name = "Purple Worm Sting",
            Type = PoisonType.Injury,
            FortitudeDC = 25,
            InitialDamage = Damage(AbilityType.STR, "1d6"),
            SecondaryDamage = Damage(AbilityType.STR, "2d6"),
            PriceInGold = 0,
            Description = "Venom of a living purple worm. Fort DC 25, initial 1d6 Str, secondary 2d6 Str damage."
        };

        _poisons["large_viper_poison"] = new PoisonData
        {
            Id = "large_viper_poison",
            Name = "Large Viper Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 0,
            Description = "Venom from large viper snake. Fort DC 11, initial and secondary 1d6 Con damage."
        };

        _poisons["huge_viper_poison"] = new PoisonData
        {
            Id = "huge_viper_poison",
            Name = "Huge Viper Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 0,
            Description = "Venom from huge viper snake. Fort DC 14, initial and secondary 1d6 Con damage."
        };

        _poisons["wyvern_poison"] = new PoisonData
        {
            Id = "wyvern_poison",
            Name = "Wyvern Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.CON, "2d6"),
            SecondaryDamage = Damage(AbilityType.CON, "2d6"),
            PriceInGold = 3000,
            Description = "Potent venom from wyvern stinger."
        };

        _poisons["phase_spider_poison"] = new PoisonData
        {
            Id = "phase_spider_poison",
            Name = "Phase Spider Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.CON, "1d6"),
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 0,
            Description = "Potent venom from a phase spider. Fort DC 17, 1d6 Con/1d6 Con."
        };

        _poisons["medusa_snake_poison"] = new PoisonData
        {
            Id = "medusa_snake_poison",
            Name = "Medusa Snake Venom",
            Type = PoisonType.Injury,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.STR, "1d6"),
            SecondaryDamage = Damage(AbilityType.STR, "2d6"),
            PriceInGold = 0,
            Description = "Venom from a medusa's snake hair. Fort DC 14, 1d6 Str/2d6 Str."
        };

        _poisons["wyvern_poison"] = new PoisonData
        {
            Id = "wyvern_poison",
            Name = "Wyvern Poison",
            Type = PoisonType.Injury,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.CON, "2d6"),
            SecondaryDamage = Damage(AbilityType.CON, "2d6"),
            PriceInGold = 3000,
            Description = "Potent venom from a wyvern's tail stinger. Fort DC 17, 2d6 Con/2d6 Con."
        };

        // ========================================
        // CONTACT POISONS (DMG p. 297)
        // ========================================

        _poisons["black_lotus_extract"] = new PoisonData
        {
            Id = "black_lotus_extract",
            Name = "Black Lotus Extract",
            Type = PoisonType.Contact,
            FortitudeDC = 20,
            InitialDamage = Damage(AbilityType.CON, "3d6"),
            SecondaryDamage = Damage(AbilityType.CON, "3d6"),
            PriceInGold = 4500,
            Description = "Deadly poison from the legendary black lotus flower."
        };

        _poisons["carrion_crawler_brain_juice"] = new PoisonData
        {
            Id = "carrion_crawler_brain_juice",
            Name = "Carrion Crawler Brain Juice",
            Type = PoisonType.Contact,
            FortitudeDC = 13,
            InitialDamage = new List<AbilityDamageEffect>(),
            SecondaryDamage = new List<AbilityDamageEffect>(),
            InitialSpecialEffects = new List<PoisonSpecialEffect>
            {
                new PoisonSpecialEffect
                {
                    EffectType = PoisonEffectType.Paralysis,
                    DurationFormula = "2d6 minutes",
                    AppliesToInitial = true,
                    AppliesToSecondary = false,
                    Description = "Paralyzes victim for 2d6 minutes."
                }
            },
            SecondarySpecialEffects = new List<PoisonSpecialEffect>(),
            PriceInGold = 200,
            Description = "Paralyzing toxin from carrion crawler tentacles."
        };

        _poisons["dragon_bile"] = new PoisonData
        {
            Id = "dragon_bile",
            Name = "Dragon Bile",
            Type = PoisonType.Contact,
            FortitudeDC = 26,
            InitialDamage = Damage(AbilityType.STR, "3d6"),
            SecondaryDamage = Damage(AbilityType.STR, "0"),
            PriceInGold = 1500,
            Description = "Incredibly potent poison from dragon digestive system."
        };

        _poisons["malyss_root_paste"] = new PoisonData
        {
            Id = "malyss_root_paste",
            Name = "Malyss Root Paste",
            Type = PoisonType.Contact,
            FortitudeDC = 16,
            InitialDamage = Damage(AbilityType.DEX, "1"),
            SecondaryDamage = Damage(AbilityType.DEX, "2d4"),
            PriceInGold = 500,
            Description = "Sticky paste from malyss root, causing numbness and weakness."
        };

        _poisons["nitharit"] = new PoisonData
        {
            Id = "nitharit",
            Name = "Nitharit",
            Type = PoisonType.Contact,
            FortitudeDC = 13,
            InitialDamage = Damage(AbilityType.CON, "0"),
            SecondaryDamage = Damage(AbilityType.CON, "3d6"),
            PriceInGold = 650,
            Description = "Contact poison with delayed but severe effect."
        };

        _poisons["sassone_leaf_residue"] = new PoisonData
        {
            Id = "sassone_leaf_residue",
            Name = "Sassone Leaf Residue",
            Type = PoisonType.Contact,
            FortitudeDC = 16,
            InitialDamage = new List<AbilityDamageEffect>(), // 2d12 hit points, not ability damage: PoisonData has no field for it yet
            SecondaryDamage = Damage(AbilityType.CON, "1d6"),
            PriceInGold = 300,
            Description = "Dangerous residue from sassone leaves, causing 2d12 points of damage and then weakness."
        };

        _poisons["terinav_root"] = new PoisonData
        {
            Id = "terinav_root",
            Name = "Terinav Root",
            Type = PoisonType.Contact,
            FortitudeDC = 16,
            InitialDamage = Damage(AbilityType.DEX, "1d6"),
            SecondaryDamage = Damage(AbilityType.DEX, "2d6"),
            PriceInGold = 750,
            Description = "Poison from terinav root, causing muscle spasms and weakness."
        };

        // ========================================
        // INGESTED POISONS (DMG p. 297)
        // ========================================

        _poisons["arsenic"] = new PoisonData
        {
            Id = "arsenic",
            Name = "Arsenic",
            Type = PoisonType.Ingested,
            FortitudeDC = 13,
            InitialDamage = Damage(AbilityType.CON, "1"),
            SecondaryDamage = Damage(AbilityType.CON, "1d8"),
            PriceInGold = 120,
            Description = "Classic poison, tasteless white powder."
        };

        _poisons["dark_reaver_powder"] = new PoisonData
        {
            Id = "dark_reaver_powder",
            Name = "Dark Reaver Powder",
            Type = PoisonType.Ingested,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.CON, "2d6"),
            SecondaryDamage = new List<AbilityDamageEffect>
            {
                new AbilityDamageEffect { Ability = AbilityType.CON, DamageAmount = "1d6", IsDrain = false },
                new AbilityDamageEffect { Ability = AbilityType.STR, DamageAmount = "1d6", IsDrain = false }
            },
            PriceInGold = 300,
            Description = "Deadly poison made from rare fungi and dark magic."
        };

        _poisons["id_moss"] = new PoisonData
        {
            Id = "id_moss",
            Name = "Id Moss",
            Type = PoisonType.Ingested,
            FortitudeDC = 14,
            InitialDamage = Damage(AbilityType.INT, "1d4"),
            SecondaryDamage = Damage(AbilityType.INT, "2d6"),
            PriceInGold = 125,
            Description = "Psychoactive moss that damages the mind."
        };

        _poisons["lich_dust"] = new PoisonData
        {
            Id = "lich_dust",
            Name = "Lich Dust",
            Type = PoisonType.Ingested,
            FortitudeDC = 17,
            InitialDamage = Damage(AbilityType.STR, "2d6"),
            SecondaryDamage = Damage(AbilityType.STR, "1d6"),
            PriceInGold = 250,
            Description = "Necrotic powder from ground lich bones."
        };

        _poisons["oil_of_taggit"] = new PoisonData
        {
            Id = "oil_of_taggit",
            Name = "Oil of Taggit",
            Type = PoisonType.Ingested,
            FortitudeDC = 15,
            InitialDamage = new List<AbilityDamageEffect>(),
            SecondaryDamage = new List<AbilityDamageEffect>(),
            InitialSpecialEffects = new List<PoisonSpecialEffect>(),
            SecondarySpecialEffects = new List<PoisonSpecialEffect>
            {
                new PoisonSpecialEffect
                {
                    EffectType = PoisonEffectType.Unconsciousness,
                    DurationFormula = "1d3 hours",
                    AppliesToInitial = false,
                    AppliesToSecondary = true,
                    Description = "Victim falls unconscious for 1d3 hours."
                }
            },
            PriceInGold = 90,
            Description = "Sleep-inducing poison. Victim becomes unconscious for 1d3 hours on a failed secondary save."
        };

        _poisons["striped_toadstool"] = new PoisonData
        {
            Id = "striped_toadstool",
            Name = "Striped Toadstool",
            Type = PoisonType.Ingested,
            FortitudeDC = 11,
            InitialDamage = Damage(AbilityType.WIS, "1"),
            SecondaryDamage = new List<AbilityDamageEffect>
            {
                new AbilityDamageEffect { Ability = AbilityType.WIS, DamageAmount = "2d6", IsDrain = false },
                new AbilityDamageEffect { Ability = AbilityType.INT, DamageAmount = "1d4", IsDrain = false }
            },
            PriceInGold = 180,
            Description = "Toxic mushroom that damages the mind."
        };

        // ========================================
        // INHALED POISONS (DMG p. 297)
        // ========================================

        _poisons["burnt_othur_fumes"] = new PoisonData
        {
            Id = "burnt_othur_fumes",
            Name = "Burnt Othur Fumes",
            Type = PoisonType.Inhaled,
            FortitudeDC = 18,
            InitialDamage = Damage(AbilityType.CON, "1", drain: true),
            SecondaryDamage = Damage(AbilityType.CON, "3d6"),
            PriceInGold = 2100,
            Description = "Toxic fumes causing Constitution drain and damage."
        };

        _poisons["insanity_mist"] = new PoisonData
        {
            Id = "insanity_mist",
            Name = "Insanity Mist",
            Type = PoisonType.Inhaled,
            FortitudeDC = 15,
            InitialDamage = Damage(AbilityType.WIS, "1d4"),
            SecondaryDamage = Damage(AbilityType.WIS, "2d6"),
            PriceInGold = 1500,
            Description = "Mind-altering gas that causes confusion and madness."
        };

        _poisons["ungol_dust"] = new PoisonData
        {
            Id = "ungol_dust",
            Name = "Ungol Dust",
            Type = PoisonType.Inhaled,
            FortitudeDC = 15,
            InitialDamage = Damage(AbilityType.CHA, "1"),
            SecondaryDamage = new List<AbilityDamageEffect>
            {
                new AbilityDamageEffect { Ability = AbilityType.CHA, DamageAmount = "1d6", IsDrain = false },
                new AbilityDamageEffect { Ability = AbilityType.CHA, DamageAmount = "1", IsDrain = true }
            },
            PriceInGold = 1000,
            Description = "Rare poison that damages personality and life force."
        };
    }

    public static PoisonData GetPoison(string id)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(id))
            return null;

        string key = id.Trim().ToLowerInvariant();
        return _poisons.TryGetValue(key, out PoisonData poison) ? poison : null;
    }

    public static IReadOnlyDictionary<string, PoisonData> GetAllPoisons()
    {
        EnsureInitialized();
        return _poisons;
    }

    public static List<PoisonData> GetPoisonsByType(PoisonType type)
    {
        EnsureInitialized();
        List<PoisonData> result = new List<PoisonData>();
        foreach (PoisonData poison in _poisons.Values)
        {
            if (poison.Type == type)
                result.Add(poison);
        }

        return result;
    }

    private static void EnsureInitialized()
    {
        if (_poisons == null)
            Initialize();
    }

    private static List<AbilityDamageEffect> Damage(AbilityType ability, string amount, bool drain = false)
    {
        return new List<AbilityDamageEffect>
        {
            new AbilityDamageEffect { Ability = ability, DamageAmount = amount, IsDrain = drain }
        };
    }
}
