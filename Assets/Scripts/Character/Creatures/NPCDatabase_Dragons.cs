using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// NPCDatabase_Dragons.cs — Dragon NPC Registration
// Generates 60 dragon variants (10 types × 6 age categories) from
// DragonData templates and registers them in the NPC database.
// Also defines dragon encounter presets.
// =====================================================================

public static partial class NPCDatabase
{
    /// <summary>
    /// Register all dragon NPCs (10 types × 6 age categories = 60 variants).
    /// Called from NPCDatabase.Initialize().
    /// </summary>
    private static void RegisterCreatures_Dragons()
    {
        foreach (DragonType type in DragonData.AllTypes())
        {
            DragonTypeTemplate template = DragonData.GetTemplate(type);
            if (template == null) continue;

            foreach (DragonAgeCategory age in DragonData.AllAges())
            {
                if (!template.AgeStats.ContainsKey(age)) continue;

                NPCDefinition def = BuildDragonDefinition(template, age);
                if (def != null)
                    Register(def);
            }
        }
    }

    /// <summary>
    /// Factory method: builds a complete NPCDefinition from a dragon template + age category.
    /// </summary>
    private static NPCDefinition BuildDragonDefinition(DragonTypeTemplate template, DragonAgeCategory age)
    {
        DragonAgeStats stats = template.AgeStats[age];
        SizeCategory size = DragonData.GetSize(template.SizeClass, age);
        string id = DragonData.GetNPCId(template.Type, age);
        string displayName = DragonData.GetDisplayName(template.Type, age);
        string ageName = DragonData.GetAgeName(age);

        // --- Natural attacks ---
        List<NaturalAttackDefinition> attacks = BuildDragonNaturalAttacks(stats, size);

        // --- Breath weapon (primary) ---
        BreathWeaponDefinition breathWeapon = new BreathWeaponDefinition
        {
            Shape = template.BreathShape,
            RangeFeet = stats.BreathRangeFeet,
            DamageDice = stats.BreathDamageDice,
            DamageCount = stats.BreathDamageCount,
            DamageType = template.BreathDamageType,
            SaveDC = stats.BreathSaveDC,
            IsReflexSave = true,
            RechargeDice = "1d4" // MM p.69: once a dragon breathes, it can't breathe again until 1d4 rounds later
        };

        // --- The metallic dragons' gas: breath mode 1, sharing the primary's 1d4-round recharge (MM p.69; batch 16 step 10) ---
        BreathWeaponDefinition gasMode = null;
        if (template.IsMetallic && template.SecondaryBreath != SecondaryBreathType.None
            && stats.SecondaryBreathUsesPerDay > 0)
        {
            gasMode = BuildMetallicGasMode(template, stats, size, age);
        }
        var breathModes = new List<BreathWeaponDefinition> { breathWeapon };
        if (gasMode != null)
            breathModes.Add(gasMode);

        // --- Frightful Presence (Young Adult+ only) ---
        FrightfulPresenceDefinition frightfulPresence = null;
        if (stats.FrightfulPresenceDC > 0 && (int)age >= (int)DragonAgeCategory.YoungAdult)
        {
            frightfulPresence = new FrightfulPresenceDefinition
            {
                SaveDC = stats.FrightfulPresenceDC,
                RangeFeet = stats.FrightfulPresenceRangeFeet,
                HDThresholdForPanic = 4,
                DurationDice = 4,
                DurationDieSides = 6
            };
        }

        // --- Immunities ---
        CreatureImmunities immunities = new CreatureImmunities();
        // All dragons immune to sleep and paralysis (handled via condition immunity in creature type)
        // Element immunity (the silver dragon has two, acid and cold: MM p.87)
        List<DamageType> damageImmunities = GetDragonElementImmunities(template);
        foreach (DamageType element in damageImmunities)
        {
            switch (element)
            {
                case DamageType.Fire: immunities.immuneToFire = true; break;
                case DamageType.Cold: immunities.immuneToCold = true; break;
                case DamageType.Acid: immunities.immuneToAcid = true; break;
                case DamageType.Electricity: immunities.immuneToElectricity = true; break;
            }
        }

        // --- Spells (sorcerer casting for applicable dragons) ---
        // A dragon casts as an innate sorcerer of its age's caster level (MM p.69). Its spells known (PHB Table 3-17 counts,
        // the colour's MM sample or DC1; batch 15 step 9, CRE-016) come from DragonData.PopulateSpellcastingData().
        List<string> knownSpells = new List<string>();
        List<string> preparedSlots = new List<string>();
        bool castsAsSorcerer = stats.SorcererCasterLevel > 0 && stats.SorcererSpellIds != null && stats.SorcererSpellIds.Count > 0;
        if (castsAsSorcerer)
        {
            knownSpells.AddRange(stats.SorcererSpellIds);
            // Sorcerer: spontaneous caster — prepared slots = all known spells
            preparedSlots.AddRange(stats.SorcererSpellIds);
        }

        // --- Special abilities display ---
        List<string> specialAbilities = BuildDragonSpecialAbilities(template, stats, age, size);

        // --- Creature tags ---
        List<string> tags = new List<string> { "Dragon", "MM35" };
        if (template.IsMetallic)
            tags.Add("Good");
        else
            tags.Add("Evil");
        if (!string.IsNullOrEmpty(template.Subtype))
            tags.Add(template.Subtype); // the colour's subtype (MM p.70-86)

        // --- Description ---
        string breathDesc = template.BreathShape == BreathWeaponShape.Cone ? "cone" : "line";
        string crStr = stats.ChallengeRating.ToString();
        string description = $"{displayName} (CR {crStr}). {stats.HitDice}d12 HD, {stats.BaseHP} HP. " +
            $"Breath: {stats.BreathRangeFeet}-ft. {breathDesc} {stats.BreathDamageCount}d{stats.BreathDamageDice} {template.BreathDamageType}, DC {stats.BreathSaveDC}. " +
            $"Immune to {string.Join(", ", damageImmunities)}, sleep, paralysis.";
        string vulnerability = GetDragonVulnerability(template);
        if (vulnerability != null)
            description += $" Vulnerable to {vulnerability}.";
        if (gasMode != null)
            description += $" Or a {gasMode.RangeFeet}-ft. cone of {gasMode.ModeName}.";
        if (frightfulPresence != null)
            description += $" Frightful Presence DC {frightfulPresence.SaveDC}.";

        int flySpeedFeet = DragonData.GetFlySpeedFeet(template.Type, age, out FlyManeuverability flyManeuverability);

        // --- Build the NPCDefinition ---
        NPCDefinition def = new NPCDefinition
        {
            Id = id,
            IsExceptionallyStable = true, // true dragons are four-legged (MM p.68): +4 vs bull rush, trip, overrun
            Name = displayName,
            Description = description,
            ChallengeRating = crStr,
            Level = stats.HitDice,
            CharacterClass = "Warrior",
            CreatureType = "Dragon",
            CharacterAlignment = DragonData.GetAlignment(template.Type), // the colour's MM alignment (CRE-056)
            HitDice = stats.HitDice,
            BABOverride = BABProgression.Good,
            FortitudeSaveOverride = SaveProgression.Good,
            ReflexSaveOverride = SaveProgression.Good,
            WillSaveOverride = SaveProgression.Good,
            SizeCategory = size,
            // Blindsense 60 ft. and keen senses: darkvision 120 ft., sight x4 in shadowy and x2 in bright light (MM p.68-69).
            Senses = new CreatureSenses { DarkvisionFeet = 120, BlindsenseFeet = 60, LowLightBright = 2, LowLightShadowy = 4 },
            IsTallCreature = true,
            NaturalArmorBonus = stats.NaturalArmor,
            STR = stats.STR,
            DEX = stats.DEX,
            CON = stats.CON,
            INT = stats.INT,
            WIS = stats.WIS,
            CHA = stats.CHA,
            BAB = stats.BAB,
            // The colour's land speed and the colour and age's fly speed (MM p.70-87; batch 16 step 2, GRID-027).
            BaseSpeed = DragonData.GetLandSpeedSquares(template.Type),
            FlySpeedFeet = flySpeedFeet,
            FlyManeuverability = flyManeuverability,
            BaseHitDieHP = stats.BaseHP,
            NaturalAttacks = attacks,
            BreathModes = breathModes,
            FrightfulPresence = frightfulPresence,
            DamageReductionAmount = stats.DamageReduction,
            DamageReductionBypass = stats.DRBypass,
            SpellResistance = stats.SpellResistance,
            DamageImmunities = damageImmunities,
            Immunities = immunities,
            CreatureTags = tags,
            Feats = stats.Feats != null ? new List<string>(stats.Feats) : new List<string>(),
            KnownSpellIds = knownSpells,
            PreparedSpellSlotIds = preparedSlots,
            // The age's sorcerer caster level (MM p.68-69 age table), stored here for the spawn (CRE-016).
            InnateSpellcastingClass = castsAsSorcerer ? "Sorcerer" : null,
            InnateCasterLevel = castsAsSorcerer ? stats.SorcererCasterLevel : 0,
            // The colour's printed MM sample, or DC1 when it has none (DR1 c, d; batch 15 step 9).
            SpellLoadoutId = castsAsSorcerer
                ? (NpcSpellLoadouts.DragonSampleFor(template.Type) != null ? NpcSpellLoadouts.DragonSampleId(template.Type) : NpcSpellLoadouts.PreferencePrefix + "sorcerer" + stats.SorcererCasterLevel)
                : null,
            SpecialAbilities = specialAbilities,
            // The age's spell-like abilities (MM p.68-91; MonsterSpellLikeData.ForDragon; batch 16 step 17, CRE-015).
            SpellLikeAbilities = SpellLikeAbility.CloneList(stats.SpellLikeAbilities),
            AIProfileArchetype = NPCAIProfileArchetype.Dragon,
            SpriteColor = template.SpriteColor,
            PanelColor = template.PanelColor,
            NameColor = template.NameColor
        };

        return def;
    }

    /// <summary>
    /// Build the natural attack list for a dragon based on size and age stats.
    /// Full attack routine: Bite / 2 Claws / 2 Wings / Tail Slap
    /// Wings and the tail slap are added only when the age row has dice for them (MM p.69: wings from Medium, tail slap from Large).
    /// </summary>
    private static List<NaturalAttackDefinition> BuildDragonNaturalAttacks(DragonAgeStats stats, SizeCategory size)
    {
        var attacks = new List<NaturalAttackDefinition>();

        // Bite (primary, full STR)
        // Reach = 2 for Large+, 1 for Medium/Small
        int biteReach = size >= SizeCategory.Large ? 2 : 1;
        attacks.Add(new NaturalAttackDefinition
        {
            Name = "Bite",
            DamageDice = stats.BiteDamageDice,
            DamageCount = stats.BiteDamageCount,
            Count = 1,
            BonusDamageSource = DamageBonusSource.Strength,
            Range = biteReach,
            IsPrimary = true
        });

        // 2 Claws (secondary, ½ STR)
        if (stats.ClawDamageDice > 0)
        {
            attacks.Add(new NaturalAttackDefinition
            {
                Name = "Claw",
                DamageDice = stats.ClawDamageDice,
                DamageCount = stats.ClawDamageCount,
                Count = 2,
                BonusDamageSource = DamageBonusSource.StrengthHalf,
                Range = 1,
                IsPrimary = false
            });
        }

        // 2 Wings (secondary, ½ STR) — none below Medium (dice = 0, MM p.69)
        if (stats.WingDamageDice > 0)
        {
            attacks.Add(new NaturalAttackDefinition
            {
                Name = "Wing",
                DamageDice = stats.WingDamageDice,
                DamageCount = stats.WingDamageCount,
                Count = 2,
                BonusDamageSource = DamageBonusSource.StrengthHalf,
                Range = 1,
                IsPrimary = false
            });
        }

        // Tail Slap (secondary, 1.5× STR) — none below Large (dice = 0, MM p.69)
        if (stats.TailDamageDice > 0)
        {
            attacks.Add(new NaturalAttackDefinition
            {
                Name = "Tail Slap",
                DamageDice = stats.TailDamageDice,
                DamageCount = stats.TailDamageCount,
                Count = 1,
                BonusDamageSource = DamageBonusSource.StrengthOneAndHalf,
                Range = 1,
                IsPrimary = false
            });
        }

        return attacks;
    }

    /// <summary>
    /// A metallic dragon's gas (MM p.80-91, each entry; batch 16 step 10, R5): always a cone of the dragon's size (MM p.69
    /// table, <see cref="DragonData.BreathConeFeet"/>; CRE-282), at the breath's DC (MM p.69: saves against nondamaging
    /// breath weapons use the same DC), no damage, a save to negate its failed-save effect:
    /// brass sleep (Will, asleep 1d6 rounds + the age category, regardless of HD, MM p.80);
    /// bronze repulsion (Will, compelled to do nothing but move away for 1d6 rounds + the age category, MM p.82);
    /// copper slow (Fortitude, slowed 1d6 rounds + the age category, MM p.83);
    /// gold weakening (Fortitude, 1 point of Strength damage per age category and no duration, MM p.85; CRE-318);
    /// silver paralysis (Fortitude, paralyzed 1d6 rounds + the age category, MM p.87).
    /// The age category is 1 for a wyrmling to 6 for an adult (<see cref="DragonAgeCategory"/>).
    /// </summary>
    private static BreathWeaponDefinition BuildMetallicGasMode(
        DragonTypeTemplate template, DragonAgeStats stats, SizeCategory size, DragonAgeCategory age)
    {
        int ageValue = (int)age; // Wyrmling=1, VeryYoung=2, Young=3, Juvenile=4, YoungAdult=5, Adult=6
        var gas = new BreathWeaponDefinition
        {
            Shape = BreathWeaponShape.Cone,
            RangeFeet = DragonData.BreathConeFeet(size),
            DamageCount = 0,
            DamageDice = 0,
            DamageType = DamageType.Untyped,
            SaveDC = stats.SecondaryBreathSaveDC > 0 ? stats.SecondaryBreathSaveDC : stats.BreathSaveDC,
            SaveNegates = true,
            RechargeDice = "1d4" // read from mode 0 only: every mode shares the primary's recharge (MM p.69)
        };

        switch (template.SecondaryBreath)
        {
            case SecondaryBreathType.WeakeningGas:
                gas.SaveType = SavingThrowType.Fortitude;
                gas.ModeName = "weakening gas";
                gas.FailedSaveEffect = BreathEffect.Weakening("weakening gas", AbilityType.STR, ageValue);
                break;
            case SecondaryBreathType.ParalysisGas:
                gas.SaveType = SavingThrowType.Fortitude;
                gas.ModeName = "paralyzing gas";
                gas.FailedSaveEffect = BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralyzing gas", 1, 6, ageValue);
                break;
            case SecondaryBreathType.RepulsionGas:
                gas.SaveType = SavingThrowType.Will;
                gas.ModeName = "repulsion gas";
                gas.FailedSaveEffect = BreathEffect.Repulsion("repulsion gas", 1, 6, ageValue);
                break;
            case SecondaryBreathType.SlowGas:
                gas.SaveType = SavingThrowType.Fortitude;
                gas.ModeName = "slow gas";
                gas.FailedSaveEffect = BreathEffect.Slow("slow gas", 1, 6, ageValue);
                break;
            case SecondaryBreathType.SleepGas:
                gas.SaveType = SavingThrowType.Will;
                gas.ModeName = "sleep gas";
                gas.FailedSaveEffect = BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep gas", 1, 6, ageValue);
                break;
            default:
                return null;
        }

        return gas;
    }

    /// <summary>The energy types the colour is immune to at every age (MM p.70-87): one, or two for silver.</summary>
    private static List<DamageType> GetDragonElementImmunities(DragonTypeTemplate template)
    {
        var elements = new List<DamageType> { template.ElementImmunity };
        if (template.SecondElementImmunity.HasValue)
            elements.Add(template.SecondElementImmunity.Value);
        return elements;
    }

    /// <summary>
    /// The energy the colour is vulnerable to at every age, or null: cold for the fire subtype (red, gold, brass; MM p.76,
    /// p.85, p.80), fire for the cold subtype (white, silver; MM p.78, p.87). Text only: the damage rule is CMB-216.
    /// </summary>
    private static string GetDragonVulnerability(DragonTypeTemplate template)
    {
        switch (template.Subtype)
        {
            case "Fire": return "cold";
            case "Cold": return "fire";
            default: return null;
        }
    }

    /// <summary>
    /// The colour's swim speed in feet at every age, or 0: black 60 (MM p.71), green 40 (MM p.74), bronze 60 (MM p.81),
    /// gold 60 (MM p.85), white 60 (MM p.78). All of them but white have water breathing. Text only: the water rules are CMB-301.
    /// </summary>
    private static int GetDragonSwimSpeedFeet(DragonType type)
    {
        switch (type)
        {
            case DragonType.Black:
            case DragonType.Bronze:
            case DragonType.Gold:
            case DragonType.White: return 60;
            case DragonType.Green: return 40;
            default: return 0;
        }
    }

    /// <summary>
    /// Build the special abilities display list for tooltips/UI.
    /// </summary>
    private static List<string> BuildDragonSpecialAbilities(
        DragonTypeTemplate template, DragonAgeStats stats, DragonAgeCategory age, SizeCategory size)
    {
        var abilities = new List<string>();

        // Breath weapon
        string breathShape = template.BreathShape == BreathWeaponShape.Cone ? "cone" : "line";
        abilities.Add($"Breath Weapon ({stats.BreathRangeFeet}-ft. {breathShape}, " +
            $"{stats.BreathDamageCount}d{stats.BreathDamageDice} {template.BreathDamageType}, " +
            $"Reflex DC {stats.BreathSaveDC} half, 1d4 rds recharge)");

        // The gas, from the same data as breath mode 1 (BuildMetallicGasMode; batch 16 step 10, CRE-318, CRE-319)
        if (template.IsMetallic && template.SecondaryBreath != SecondaryBreathType.None
            && stats.SecondaryBreathUsesPerDay > 0)
        {
            BreathWeaponDefinition gas = BuildMetallicGasMode(template, stats, size, age);
            if (gas != null)
                abilities.Add($"Breath Weapon ({gas.RangeFeet}-ft. cone of {gas.ModeName}: {gas.FailedSaveEffect.Describe()}, " +
                    $"{gas.SaveType} DC {gas.SaveDC} negates; shares the 1d4 rds recharge)");
        }

        // Frightful Presence
        if (stats.FrightfulPresenceDC > 0 && (int)age >= (int)DragonAgeCategory.YoungAdult)
        {
            abilities.Add($"Frightful Presence ({stats.FrightfulPresenceRangeFeet} ft., Will DC {stats.FrightfulPresenceDC})");
        }

        // Damage reduction
        if (stats.DamageReduction > 0)
        {
            abilities.Add($"Damage Reduction {stats.DamageReduction}/magic");
        }

        // Spell resistance
        if (stats.SpellResistance > 0)
        {
            abilities.Add($"Spell Resistance {stats.SpellResistance}");
        }

        // Sorcerer casting
        if (stats.SorcererCasterLevel > 0)
        {
            abilities.Add($"Casts as {GetOrdinal(stats.SorcererCasterLevel)}-level Sorcerer");
        }

        // Spell-like abilities, printed from the same data the spawn grants (MM p.69: the caster level is the age category
        // or the sorcerer caster level, whichever is higher; batch 16 step 17, CRE-015)
        if (stats.SpellLikeAbilities != null && stats.SpellLikeAbilities.Count > 0)
            abilities.Add(MonsterSpellLikeData.Describe(stats.SpellLikeAbilities,
                GetOrdinal(System.Math.Max((int)age, stats.SorcererCasterLevel)), "MM p.68-91"));

        // Standard dragon qualities
        abilities.Add($"Immunity to {string.Join(", ", GetDragonElementImmunities(template))}, sleep, paralysis");
        string vulnerability = GetDragonVulnerability(template);
        if (vulnerability != null)
            abilities.Add($"Vulnerability to {vulnerability}");
        int swimSpeedFeet = GetDragonSwimSpeedFeet(template.Type);
        if (swimSpeedFeet > 0)
        {
            abilities.Add($"Swim {swimSpeedFeet} ft.");
            if (template.Type != DragonType.White)
                abilities.Add("Water breathing (Ex)");
        }
        abilities.Add("Darkvision 120 ft., keen senses (sees 4 times as far as a human in shadowy light, twice as far in bright light), blindsense 60 ft.");

        return abilities;
    }

    /// <summary>Helper: ordinal number string (1st, 2nd, 3rd, etc.)</summary>
    private static string GetOrdinal(int n)
    {
        if (n <= 0) return n.ToString();
        switch (n % 100)
        {
            case 11: case 12: case 13: return n + "th";
        }
        switch (n % 10)
        {
            case 1: return n + "st";
            case 2: return n + "nd";
            case 3: return n + "rd";
            default: return n + "th";
        }
    }

    // ================================================================
    // Dragon Encounter Presets
    // ================================================================

    /// <summary>
    /// Returns dragon-specific encounter presets for the encounter selector.
    /// </summary>
    public static List<EncounterPreset> GetDragonEncounterPresets()
    {
        return new List<EncounterPreset>
        {
            // --- Single Dragon Encounters ---
            new EncounterPreset("dragon_red_young_solo", "🐉 Young Red Dragon",
                "Classic boss encounter: a Young Red Dragon (CR 7). 123 HP, 40-ft fire cone, full melee routine.",
                new List<string> { "dragon_red_young" }),

            new EncounterPreset("dragon_gold_young_solo", "🐉 Young Gold Dragon",
                "Powerful metallic dragon (CR 9). 133 HP, fire cone + weakening gas, 1st-level sorcerer.",
                new List<string> { "dragon_gold_young" }),

            new EncounterPreset("dragon_white_wyrmling_pair", "🐉 White Dragon Wyrmling Pair",
                "Two White Dragon Wyrmlings (CR 2 each). Low-level dragon encounter for new adventurers.",
                new List<string> { "dragon_white_wyrmling", "dragon_white_wyrmling" }),

            new EncounterPreset("dragon_black_young_swamp", "🐉 Young Black Dragon + Gnoll War Party",
                "A Young Black Dragon (CR 5) with gnoll minions in an ambush.",
                new List<string> { "dragon_black_young", "gnoll", "gnoll", "gnoll" }),

            // --- Chromatic vs Metallic ---
            new EncounterPreset("dragon_red_vs_silver", "⚔️ Red vs Silver Dragon",
                "Young Red Dragon (Large) vs Young Silver Dragon (Medium). Epic dragon-on-dragon battle.",
                new List<string> { "dragon_red_young", "dragon_silver_young" }),

            // --- Young Adult Encounters (with Frightful Presence) ---
            new EncounterPreset("dragon_red_young_adult", "🐉 Young Adult Red Dragon",
                "Fearsome Young Adult Red Dragon (CR 13). Frightful Presence, DR 5/magic, SR 19, 10d10 fire breath.",
                new List<string> { "dragon_red_young_adult" }),

            new EncounterPreset("dragon_blue_young_adult", "🐉 Young Adult Blue Dragon",
                "Young Adult Blue Dragon (CR 11). Lightning line breath, Frightful Presence, 189 HP.",
                new List<string> { "dragon_blue_young_adult" }),

            // --- Adult Dragon Boss Encounters ---
            new EncounterPreset("dragon_red_adult", "🐉 Adult Red Dragon",
                "Ultimate boss: Adult Red Dragon (CR 15). 253 HP, 12d10 fire cone, DR 5/magic, SR 21.",
                new List<string> { "dragon_red_adult" }),

            new EncounterPreset("dragon_gold_adult", "🐉 Adult Gold Dragon",
                "Mightiest metallic: Adult Gold Dragon (CR 16). 264 HP, 12d10 fire + weakening gas, 7th-level sorcerer.",
                new List<string> { "dragon_gold_adult" }),

            // --- Wyrmling Gauntlet ---
            new EncounterPreset("dragon_wyrmling_gauntlet", "🐉 Wyrmling Gauntlet",
                "Face five chromatic wyrmlings: Red, Blue, Green, Black, White. Low-level dragon menagerie.",
                new List<string> {
                    "dragon_red_wyrmling", "dragon_blue_wyrmling", "dragon_green_wyrmling",
                    "dragon_black_wyrmling", "dragon_white_wyrmling"
                }),

            // --- Metallic Dragon Encounter ---
            new EncounterPreset("dragon_metallic_trio", "🐉 Metallic Dragon Trio",
                "Three Very Young metallic dragons: Gold, Silver, Bronze. Powerful allies or foes.",
                new List<string> {
                    "dragon_gold_very_young", "dragon_silver_very_young", "dragon_bronze_very_young"
                }),

            // --- Juvenile Dragon ---
            new EncounterPreset("dragon_blue_juvenile", "🐉 Juvenile Blue Dragon",
                "Juvenile Blue Dragon (CR 8). 142 HP, 80-ft lightning line, 1st-level sorcerer.",
                new List<string> { "dragon_blue_juvenile" }),

            // --- Mixed Dragon + Minion Encounters ---
            new EncounterPreset("dragon_green_goblins", "🐉 Young Green Dragon + Goblin Warband",
                "A Young Green Dragon commands a goblin raiding party in the forest.",
                new List<string> { "dragon_green_young", "goblin", "goblin", "goblin", "goblin", "goblin", "goblin" }),

            new EncounterPreset("dragon_brass_desert", "🐉 Young Brass Dragon (Desert)",
                "A talkative Young Brass Dragon (CR 6). Prefers sleep gas over direct combat.",
                new List<string> { "dragon_brass_young" }),

            new EncounterPreset("dragon_copper_young_solo", "🐉 Young Copper Dragon",
                "Playful Young Copper Dragon (CR 7). Acid line + slow gas. Loves jokes.",
                new List<string> { "dragon_copper_young" })
        };
    }
}
