using System.Collections.Generic;
using UnityEngine;

public static partial class NPCDatabase
{
    private static void RegisterCreatures_N()
    {
        RegisterNightmare();
        RegisterSpiritNaga();
    }

    /// <summary>
    /// Nightmare (CR 5) — Large outsider (evil, extraplanar).
    /// MM 3.5e p.194. 6d8+18 HP (45), bite 1d8+4 + 1d4 fire, 2 hooves 1d6+2 + 1d4 fire.
    /// Flaming hooves, smoke aura (sickened DC 16 Fort), astral/ethereal travel.
    /// Can carry a rider. Flies 90 ft (good).
    /// </summary>
    private static void RegisterNightmare()
    {
        Register(new NPCDefinition
        {
            Id = "nightmare",
            IsExceptionallyStable = true, // PHB p.154/157/158: more than two legs (MM)
            Name = "Nightmare",
            ChallengeRating = "5",
            Level = 6,
            CharacterClass = "Warrior",
            CreatureType = "Outsider",
            CharacterAlignment = Alignment.NeutralEvil,
            HitDice = 6,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false, // MM p.194: space 10 ft., reach 5 ft.
            STR = 18, DEX = 15, CON = 16, WIS = 13, INT = 13, CHA = 12,
            NaturalArmorBonus = 13,
            BaseSpeed = 8, // MM p.194: 40 ft., fly 90 ft. (good)
            FlySpeedFeet = 90,
            FlyManeuverability = FlyManeuverability.Good,
            FliesWithoutWings = true,
            BaseHitDieHP = 45,
            BAB = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                // MM p.194: 2 hooves +9 (1d8+4 plus 1d4 fire) and bite +4 (1d8+2): the flaming
                // hooves are primary, the bite secondary and without fire.
                new NaturalAttackDefinition
                {
                    Name = "Hoof", DamageDice = 8, DamageCount = 1, Count = 2,
                    BonusDamageSource = DamageBonusSource.Strength, Range = 1, IsPrimary = true,
                    BonusElementalDamageDice = 4, BonusElementalDamageCount = 1, BonusElementalDamageType = DamageType.Fire
                },
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 8, DamageCount = 1, Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf, Range = 1, IsPrimary = false
                }
            },
            // MM p.194: its Smoke (Su) is a 15-ft. cone each round (Fortitude DC 16 or -2 on attack and damage rolls until 1d6
            // minutes after leaving it) with concealment, not a stench: its old stench data (DC 16, 15 ft.) is removed and
            // the smoke is not modelled (CRE-327; batch 16 step 14).
            CreatureTags = new List<string> { "Outsider", "Evil", "Extraplanar", "Darkvision60", "MM35" },
            Feats = new List<string> { "Alertness", "Improved Initiative", "Run" },
            SpecialAbilities = new List<string> { "Flaming Hooves (Su): +1d4 fire on all attacks", "Smoke (Su): 15-ft. cone each round, Fort DC 16 or -2 attack and damage until 1d6 minutes after leaving it; concealment (not modelled, CRE-327)", "Astral Projection (Su): self + 1 rider", "Etherealness (Su): self + 1 rider", "Fly 90 ft. (good)", "Darkvision 60 ft." },
            AIProfileArchetype = NPCAIProfileArchetype.Brute,
            SpriteColor = new Color(0.15f, 0.1f, 0.15f, 1f),
            PanelColor = new Color(0.05f, 0.02f, 0.05f, 0.85f),
            NameColor = new Color(0.6f, 0.3f, 0.6f),
            Description = "Nightmare (CR 5). Flaming evil steed from lower planes. Fly, ethereal travel. MM 3.5e p.194."
        });
    }

    /// <summary>
    /// Spirit Naga (CR 9) — Large aberration.
    /// MM 3.5e p.192-193. Serpentine creature with charming gaze, poison bite, and sorcerer spells.
    /// </summary>
    private static void RegisterSpiritNaga()
    {
        Register(new NPCDefinition
        {
            Id = "spirit_naga",
            Name = "Spirit Naga",
            ChallengeRating = "9",
            Level = 9,
            CharacterClass = "Warrior",
            CreatureType = "Aberration",
            CharacterAlignment = Alignment.ChaoticEvil,
            HitDice = 9,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false, // serpentine
            STR = 18, DEX = 17, CON = 16, WIS = 17, INT = 12, CHA = 17,
            NaturalArmorBonus = 5,
            BaseSpeed = 8, // 40 ft
            BaseHitDieHP = 76,
            BAB = 6,
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 4, DamageCount = 2, Count = 1,
                    BonusDamageSource = DamageBonusSource.Strength,
                    Range = 1, IsPrimary = true,
                    PoisonOnHitId = "phase_spider_poison" // similar CON poison
                }
            },
            AuraAbility = new AuraAbilityDefinition
            {
                Name = "Charming Gaze",
                Range = 30,
                // MM p.193: a gaze (MM p.309) that works as charm person (PHB p.209), Will DC 19 negates (Ability Focus
                // included). The entry gives no caster level, so it is the naga's 9 Hit Dice. Batch 16 step 19.
                EffectType = AuraEffectType.CharmPerson,
                EffectCasterLevel = 9,
                SaveDC = 19,
                SaveType = SavingThrowType.Will,
                IsMindAffecting = true,
                IsEnchantment = true,
                IsCharm = true,
                IsGaze = true
            },
            CreatureTags = new List<string> { "Aberration", "Darkvision60", "MM35" },
            Feats = new List<string> { "Ability Focus (charming gaze)", "Alertness", "Combat Casting", "Eschew Materials", "Lightning Reflexes" },
            SpecialAbilities = new List<string>
            {
                "Charming Gaze (Su): 30 ft., Will DC 19 or charmed as charm person (CL 9th)",
                "Poison (Ex): bite, Fort DC 17, 1d8 Con/1d8 Con",
                "Spells: casts as 7th-level sorcerer",
                "Darkvision 60 ft."
            },
            // MM p.193: casts spells as a 7th-level sorcerer (Charisma-based), with the typical list known (7/5/3/2, PHB Table
            // 3-17) but for the cleric spells the game cannot give a sorcerer (NpcSpellLoadouts.InnateMissing, CRE-313); a
            // caster level only, through the innate path (batch 16 step 19, R9 of batch 15).
            InnateSpellcastingClass = "Sorcerer",
            InnateCasterLevel = 7,
            KnownSpellIds = NpcSpellLoadoutBuilder.InnateKnownSpells(NpcSpellLoadouts.InnateSampleFor(NpcSpellLoadouts.SpiritNagaId), 7),
            SpellLoadoutId = NpcSpellLoadouts.SpiritNagaId,
            AIProfileArchetype = NPCAIProfileArchetype.Caster,
            SpriteColor = new Color(0.4f, 0.55f, 0.3f, 1f),
            PanelColor = new Color(0.12f, 0.2f, 0.08f, 0.85f),
            NameColor = new Color(0.6f, 0.85f, 0.45f),
            Description = "Spirit Naga (CR 9). Serpentine aberration with charming gaze and poisonous bite. Casts as 7th-level sorcerer. MM 3.5e p.192."
        });
    }
}
