using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

/// <summary>
/// Static database of D&D 3.5 racial data.
/// Contains all PHB races starting with Dwarf and Elf.
/// </summary>
public static class RaceDatabase
{
    private static Dictionary<string, RaceData> _races;
    private static readonly Dictionary<SizeCategory, List<string>> _raceNamesBySizeCategory = new Dictionary<SizeCategory, List<string>>();
    private static bool _initialized;

    /// <summary>Initialize the race database with all available races.</summary>
    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        _races = new Dictionary<string, RaceData>();

        RegisterDwarf();
        RegisterElf();
        RegisterGnome();
        RegisterHalfElf();
        RegisterHalfOrc();
        RegisterHalfling();
        RegisterHuman();

        // Monster Manual subraces, for NPCs only (CRE-038, CHR-019).
        RegisterDrow();
        RegisterDuergar();
        RegisterSvirfneblin();

        RebuildRaceSizeLookup();
    }

    /// <summary>Get a race by name (case-insensitive).</summary>
    public static RaceData GetRace(string raceName)
    {
        Init();
        if (raceName == null) return null;
        string key = raceName.ToLower();
        return _races.ContainsKey(key) ? _races[key] : null;
    }

    /// <summary>Get all player race names (keys), without the Monster Manual subraces.</summary>
    public static List<string> GetAllRaceNames()
    {
        Init();
        var names = new List<string>();
        foreach (KeyValuePair<string, RaceData> kvp in _races)
            if (kvp.Value != null && !kvp.Value.IsMonsterSubrace)
                names.Add(kvp.Key);
        return names;
    }

    /// <summary>
    /// Returns all races whose size category matches <paramref name="sizeCategory"/>.
    /// Results are display names (for UI) sorted alphabetically.
    /// </summary>
    public static List<string> GetRaceNamesBySizeCategory(SizeCategory sizeCategory)
    {
        Init();

        if (_raceNamesBySizeCategory.TryGetValue(sizeCategory, out List<string> raceNames) && raceNames != null)
            return new List<string>(raceNames);

        return new List<string>();
    }

    /// <summary>Resolve a race's size category from race name. Returns false if race is unknown.</summary>
    public static bool TryGetRaceSizeCategory(string raceName, out SizeCategory sizeCategory)
    {
        sizeCategory = SizeCategory.Medium;
        RaceData race = GetRace(raceName);
        if (race == null)
            return false;

        sizeCategory = race.RaceSize.ToSizeCategory();
        return true;
    }

    private static void RebuildRaceSizeLookup()
    {
        _raceNamesBySizeCategory.Clear();

        foreach (RaceData race in _races.Values)
        {
            if (race == null || string.IsNullOrWhiteSpace(race.RaceName) || race.IsMonsterSubrace)
                continue;

            SizeCategory size = race.RaceSize.ToSizeCategory();
            if (!_raceNamesBySizeCategory.TryGetValue(size, out List<string> namesForSize))
            {
                namesForSize = new List<string>();
                _raceNamesBySizeCategory[size] = namesForSize;
            }

            if (!namesForSize.Contains(race.RaceName, StringComparer.OrdinalIgnoreCase))
                namesForSize.Add(race.RaceName);
        }

        foreach (List<string> names in _raceNamesBySizeCategory.Values)
            names.Sort(StringComparer.OrdinalIgnoreCase);
    }

    // ========== DWARF ==========
    private static void RegisterDwarf()
    {
        var dwarf = new RaceData
        {
            RaceName = "Dwarf",
            RaceSize = RaceData.Size.Medium,
            Type = RaceData.CreatureType.Humanoid,

            // Ability Score Modifiers: +2 CON, -2 CHA
            STRModifier = 0,
            DEXModifier = 0,
            CONModifier = +2,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = -2,

            // Physical Traits
            BaseSpeedFeet = 20,  // 20 ft = 4 squares
            SpeedNotReducedByArmor = true,  // Dwarf special: speed not reduced by armor/encumbrance

            // Vision
            Vision = RaceData.VisionType.Darkvision,
            DarkvisionRange = 60,

            // Combat: Stability +4 on checks to resist bull rush/trip
            StabilityBonus = 4,

            // Saving throws (CharacterStats.RacialAllSavesBonus, SaveRules)
            SaveVsPoison = 2,
            SaveVsSpells = 2,
            SaveVsEnchantment = 0,

            // Special traits
            Stonecunning = true,
            ImmunityToSleep = false,
            AutoSearchSecretDoors = false,
            FavoredClass = "Fighter",

            // Weapon Familiarity: dwarven waraxe and dwarven urgrosh treated as martial
            WeaponFamiliarity = new List<string> { "dwarven_waraxe", "dwarven_urgrosh" },

            // Racial weapon proficiencies (none beyond familiarity for dwarves)
            RacialWeaponProficiencies = new List<string>(),

            // Racial attack bonuses: +1 vs orcs and goblinoids
            RacialAttackBonuses = new Dictionary<string, int>
            {
                { "Orc", 1 },
                { "Goblinoid", 1 }
            },

            // Racial AC bonuses: +4 dodge vs giants (RacialTraitRules.KindDodgeACBonusAgainst)
            RacialACBonuses = new Dictionary<string, int>
            {
                { "Giant", 4 }
            },

            // Racial skill bonuses: conditional on stone or metal, so they name no skill and stay display-only
            RacialSkillBonuses = new Dictionary<string, int>
            {
                { "Appraise_Stone", 2 },  // Stonecunning-related
                { "Search_Stone", 2 },     // Stonecunning-related
                { "Craft_Stone", 2 },
                { "Craft_Metal", 2 }
            }
        };

        _races["dwarf"] = dwarf;
    }

    // ========== ELF ==========
    private static void RegisterElf()
    {
        var elf = new RaceData
        {
            RaceName = "Elf",
            RaceSize = RaceData.Size.Medium,
            Type = RaceData.CreatureType.Humanoid,

            // Ability Score Modifiers: +2 DEX, -2 CON
            STRModifier = 0,
            DEXModifier = +2,
            CONModifier = -2,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = 0,

            // Physical Traits
            BaseSpeedFeet = 30,  // 30 ft = 6 squares (standard speed)
            SpeedNotReducedByArmor = false,

            // Vision
            Vision = RaceData.VisionType.LowLight,
            DarkvisionRange = 0,

            // Combat
            StabilityBonus = 0,

            // Saving throws (CharacterStats.RacialAllSavesBonus, SaveRules)
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 2,  // +2 vs enchantment spells and effects

            // Special traits
            Stonecunning = false,
            ImmunityToSleep = true,     // Immune to sleep spells and effects
            AutoSearchSecretDoors = true, // Auto Search within 5 ft of secret door
            FavoredClass = "Wizard",

            // Weapon Familiarity (none for elves)
            WeaponFamiliarity = new List<string>(),

            // Racial weapon proficiencies: longsword, rapier, longbow, shortbow,
            // composite longbow, composite shortbow (PHB p.16), any copy of them included (CharacterStats.WeaponKindKey)
            RacialWeaponProficiencies = new List<string>
            {
                ItemIDs.LONGSWORD,
                ItemIDs.RAPIER,
                ItemIDs.LONGBOW,
                ItemIDs.SHORTBOW,
                ItemIDs.COMPOSITE_LONGBOW,
                ItemIDs.COMPOSITE_SHORTBOW
            },

            // No racial attack bonuses
            RacialAttackBonuses = new Dictionary<string, int>(),

            // No racial AC bonuses
            RacialACBonuses = new Dictionary<string, int>(),

            // Racial skill bonuses: +2 Listen, Search, Spot
            RacialSkillBonuses = new Dictionary<string, int>
            {
                { "Listen", 2 },
                { "Search", 2 },
                { "Spot", 2 }
            }
        };

        _races["elf"] = elf;
    }

    // ========== GNOME ==========
    private static void RegisterGnome()
    {
        var gnome = new RaceData
        {
            RaceName = "Gnome",
            RaceSize = RaceData.Size.Small,  // Small size: +1 AC, +1 attack, +4 Hide, -4 grapple
            Type = RaceData.CreatureType.Humanoid,

            // Ability Score Modifiers: +2 CON, -2 STR
            STRModifier = -2,
            DEXModifier = 0,
            CONModifier = +2,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = 0,

            // Physical Traits
            BaseSpeedFeet = 20,  // 20 ft = 4 squares (Small size)
            SpeedNotReducedByArmor = false,

            // Vision
            Vision = RaceData.VisionType.LowLight,
            DarkvisionRange = 0,

            // Combat
            StabilityBonus = 0,

            // Saving throws
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 0,
            SaveVsIllusion = 2,  // +2 racial bonus on saves vs illusions
            SaveVsFear = 0,
            IllusionSpellDCBonus = 1,  // +1 to the DC of the gnome's illusion spells (PHB p.17)

            // Special traits
            Stonecunning = false,
            ImmunityToSleep = false,
            AutoSearchSecretDoors = false,
            ExtraFeatAtFirstLevel = false,
            ExtraSkillPointsPerLevel = 0,
            FavoredClass = "Bard",

            // Weapon Familiarity: gnome hooked hammer treated as martial
            WeaponFamiliarity = new List<string> { "gnome_hooked_hammer" },

            // Racial weapon proficiencies (none beyond familiarity)
            RacialWeaponProficiencies = new List<string>(),

            // Racial attack bonuses: +1 vs kobolds and goblinoids
            RacialAttackBonuses = new Dictionary<string, int>
            {
                { "Kobold", 1 },
                { "Goblinoid", 1 }
            },

            // Racial AC bonuses: +4 dodge vs giants
            RacialACBonuses = new Dictionary<string, int>
            {
                { "Giant", 4 }
            },

            // Racial skill bonuses: +2 Listen, +2 Craft (alchemy)
            RacialSkillBonuses = new Dictionary<string, int>
            {
                { "Listen", 2 },
                { "Craft_Alchemy", 2 }
            },

            ThrownAndSlingAttackBonus = 0,

            // Spell-like abilities (PHB p.17; batch 16 step 15, R3): with Charisma 10 or more, 1/day each of dancing lights,
            // ghost sound and prestidigitation, caster level 1st, save DC 10 + the gnome's Charisma modifier + the spell's
            // level. Every gnome also has speak with animals (burrowing mammals only, 1 minute) 1/day, but SpellDatabase has
            // no speak with animals, so it is left out (delegated RAW reading DR4; filed as SPL-363).
            SpellLikeAbilities = new List<SpellLikeAbility>
            {
                GnomeSla(SpellNames.DANCING_LIGHTS),
                GnomeSla(SpellNames.GHOST_SOUND),
                GnomeSla(SpellNames.PRESTIDIGITATION)
            }
        };

        _races["gnome"] = gnome;
    }

    /// <summary>A gnome's Charisma-gated 1/day spell-like ability at caster level 1 (PHB p.17).</summary>
    private static SpellLikeAbility GnomeSla(string spellId) => new SpellLikeAbility
    {
        SpellId = spellId,
        UsesPerDay = 1,
        CasterLevel = 1,
        MinCharisma = 10,
        Source = SpellLikeAbility.SourceRace
    };

    // ========== HALF-ELF ==========
    private static void RegisterHalfElf()
    {
        var halfElf = new RaceData
        {
            RaceName = "Half-Elf",
            RaceSize = RaceData.Size.Medium,
            Type = RaceData.CreatureType.Humanoid,

            // No ability score modifiers
            STRModifier = 0,
            DEXModifier = 0,
            CONModifier = 0,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = 0,

            // Physical Traits
            BaseSpeedFeet = 30,  // 30 ft = 6 squares
            SpeedNotReducedByArmor = false,

            // Vision
            Vision = RaceData.VisionType.LowLight,
            DarkvisionRange = 0,

            // Combat
            StabilityBonus = 0,

            // Saving throws
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 2,  // +2 vs enchantment spells and effects
            SaveVsIllusion = 0,
            SaveVsFear = 0,

            // Special traits
            Stonecunning = false,
            ImmunityToSleep = true,  // Immunity to sleep spells and effects
            AutoSearchSecretDoors = false,
            ExtraFeatAtFirstLevel = false,
            ExtraSkillPointsPerLevel = 0,
            CountsAsRace = "Elf",  // Elven Blood: counts as elf for prerequisites
            FavoredClass = "Any",  // Favored class: Any (like human, note for future)

            // No weapon familiarity or racial proficiencies
            WeaponFamiliarity = new List<string>(),
            RacialWeaponProficiencies = new List<string>(),

            // No racial attack or AC bonuses
            RacialAttackBonuses = new Dictionary<string, int>(),
            RacialACBonuses = new Dictionary<string, int>(),

            // Racial skill bonuses: +1 Listen, Search, Spot; +2 Diplomacy, Gather Information
            RacialSkillBonuses = new Dictionary<string, int>
            {
                { "Listen", 1 },
                { "Search", 1 },
                { "Spot", 1 },
                { "Diplomacy", 2 },
                { "Gather Information", 2 }
            },

            ThrownAndSlingAttackBonus = 0
        };

        _races["half-elf"] = halfElf;
    }

    // ========== HALF-ORC ==========
    private static void RegisterHalfOrc()
    {
        var halfOrc = new RaceData
        {
            RaceName = "Half-Orc",
            RaceSize = RaceData.Size.Medium,
            Type = RaceData.CreatureType.Humanoid,

            // Ability Score Modifiers: +2 STR, -2 INT, -2 CHA
            STRModifier = +2,
            DEXModifier = 0,
            CONModifier = 0,
            WISModifier = 0,
            INTModifier = -2,
            CHAModifier = -2,

            // Physical Traits
            BaseSpeedFeet = 30,  // 30 ft = 6 squares
            SpeedNotReducedByArmor = false,

            // Vision
            Vision = RaceData.VisionType.Darkvision,
            DarkvisionRange = 60,

            // Combat
            StabilityBonus = 0,

            // No racial saving throw bonuses
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 0,
            SaveVsIllusion = 0,
            SaveVsFear = 0,

            // Special traits
            Stonecunning = false,
            ImmunityToSleep = false,
            AutoSearchSecretDoors = false,
            ExtraFeatAtFirstLevel = false,
            ExtraSkillPointsPerLevel = 0,
            CountsAsRace = "Orc",  // Orc Blood: counts as orc for prerequisites
            FavoredClass = "Barbarian",

            // No weapon familiarity or racial proficiencies
            WeaponFamiliarity = new List<string>(),
            RacialWeaponProficiencies = new List<string>(),

            // No racial attack or AC bonuses
            RacialAttackBonuses = new Dictionary<string, int>(),
            RacialACBonuses = new Dictionary<string, int>(),

            // No racial skill bonuses
            RacialSkillBonuses = new Dictionary<string, int>(),

            ThrownAndSlingAttackBonus = 0
        };

        _races["half-orc"] = halfOrc;
    }

    // ========== HALFLING ==========
    private static void RegisterHalfling()
    {
        var halfling = new RaceData
        {
            RaceName = "Halfling",
            RaceSize = RaceData.Size.Small,  // Small size: +1 AC, +1 attack, +4 Hide, -4 grapple
            Type = RaceData.CreatureType.Humanoid,

            // Ability Score Modifiers: +2 DEX, -2 STR
            STRModifier = -2,
            DEXModifier = +2,
            CONModifier = 0,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = 0,

            // Physical Traits
            BaseSpeedFeet = 20,  // 20 ft = 4 squares (Small size)
            SpeedNotReducedByArmor = false,

            // Vision
            Vision = RaceData.VisionType.Normal,
            DarkvisionRange = 0,

            // Combat
            StabilityBonus = 0,

            // Saving throws
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 0,
            SaveVsIllusion = 0,
            SaveVsFear = 2,  // +2 morale bonus on saving throws against fear (PHB p.20)
            SaveBonusAllSaves = 1,  // +1 racial bonus on all saving throws (PHB p.20)

            // Special traits
            Stonecunning = false,
            ImmunityToSleep = false,
            AutoSearchSecretDoors = false,
            ExtraFeatAtFirstLevel = false,
            ExtraSkillPointsPerLevel = 0,
            FavoredClass = "Rogue",

            // No weapon familiarity or racial proficiencies
            WeaponFamiliarity = new List<string>(),
            RacialWeaponProficiencies = new List<string>(),

            // No racial attack bonuses vs specific creatures
            RacialAttackBonuses = new Dictionary<string, int>(),

            // No racial AC bonuses
            RacialACBonuses = new Dictionary<string, int>(),

            // Racial skill bonuses: +2 Climb, Jump, Listen, Move Silently
            RacialSkillBonuses = new Dictionary<string, int>
            {
                { "Climb", 2 },
                { "Jump", 2 },
                { "Listen", 2 },
                { "Move Silently", 2 }
            },

            // +1 racial bonus on attack rolls with thrown weapons and slings
            ThrownAndSlingAttackBonus = 1
        };

        _races["halfling"] = halfling;
    }

    // ========== HUMAN (baseline, no modifiers) ==========
    private static void RegisterHuman()
    {
        var human = new RaceData
        {
            RaceName = "Human",
            RaceSize = RaceData.Size.Medium,
            Type = RaceData.CreatureType.Humanoid,

            // No ability score modifiers
            STRModifier = 0,
            DEXModifier = 0,
            CONModifier = 0,
            WISModifier = 0,
            INTModifier = 0,
            CHAModifier = 0,

            BaseSpeedFeet = 30,
            SpeedNotReducedByArmor = false,

            Vision = RaceData.VisionType.Normal,
            DarkvisionRange = 0,

            StabilityBonus = 0,
            SaveVsPoison = 0,
            SaveVsSpells = 0,
            SaveVsEnchantment = 0,
            SaveVsIllusion = 0,
            SaveVsFear = 0,

            Stonecunning = false,
            ImmunityToSleep = false,
            AutoSearchSecretDoors = false,

            // Human special traits
            ExtraFeatAtFirstLevel = true,       // Extra feat at 1st level (FeatDefinitions.GetsRacialBonusFeat, character creation)
            ExtraSkillPointsPerLevel = 1,       // +1 skill point per level, +4 at 1st (InitializeSkills, LevelUpCalculator)
            FavoredClass = "Any",               // Favored class: Any

            WeaponFamiliarity = new List<string>(),
            RacialWeaponProficiencies = new List<string>(),
            RacialAttackBonuses = new Dictionary<string, int>(),
            RacialACBonuses = new Dictionary<string, int>(),
            RacialSkillBonuses = new Dictionary<string, int>(),

            ThrownAndSlingAttackBonus = 0
        };

        _races["human"] = human;
    }

    // ========== MONSTER MANUAL SUBRACES (NPCs only) ==========
    // Each is "in addition to" its base race's traits "except where noted" (MM p.92, p.103, p.132), so it starts from a
    // clone of the PHB race. Ability adjustments are kept for display only: an NPC's scores come from its MM entry and
    // RaceData never changes them (RacialTraitRules.AttachNpcRace).

    /// <summary>Drow (MM p.103): darkvision 120 ft. instead of low-light vision; +2 racial bonus on Will saves against
    /// spells and spell-like abilities; proficiency with the hand crossbow, rapier and short sword instead of the elf's
    /// weapons. Spell resistance, spell-like abilities and light blindness come from the NPC entry.</summary>
    private static void RegisterDrow()
    {
        RaceData drow = _races["elf"].Clone();
        drow.RaceName = "Drow";
        drow.IsMonsterSubrace = true;
        drow.CountsAsRace = "Elf";
        drow.INTModifier = +2;
        drow.CHAModifier = +2;
        drow.Vision = RaceData.VisionType.Darkvision;
        drow.DarkvisionRange = 120;
        drow.WillSaveVsSpells = 2;
        drow.RacialWeaponProficiencies = new List<string> { "hand_crossbow", ItemIDs.RAPIER, ItemIDs.SHORT_SWORD };
        drow.FavoredClass = "Wizard"; // male; cleric for a female drow
        _races["drow"] = drow;
    }

    /// <summary>Duergar (MM p.92): darkvision 120 ft.; immunity to paralysis, phantasms and poison (the NPC entry's
    /// immunities), which replaces the +2 against poison; +4 Move Silently, +1 Listen and Spot; no weapon familiarity
    /// with the dwarven waraxe and urgrosh (MM p.92). The other dwarf traits stay: stability, +2 against spells, +1
    /// attack against orcs and goblinoids, +4 dodge against giants.</summary>
    private static void RegisterDuergar()
    {
        RaceData duergar = _races["dwarf"].Clone();
        duergar.RaceName = "Duergar";
        duergar.IsMonsterSubrace = true;
        duergar.CountsAsRace = "Dwarf";
        duergar.CHAModifier = -4;
        duergar.DarkvisionRange = 120;
        duergar.SaveVsPoison = 0;
        duergar.WeaponFamiliarity = new List<string>();
        duergar.RacialSkillBonuses["Move Silently"] = 4;
        duergar.RacialSkillBonuses["Listen"] = 1;
        duergar.RacialSkillBonuses["Spot"] = 1;
        _races["duergar"] = duergar;
    }

    /// <summary>Svirfneblin (MM p.132): darkvision 120 ft. (and low-light vision); +2 racial bonus on all saves instead of
    /// +2 against illusions; +4 dodge bonus to AC against all creatures instead of against giants; +2 Hide. The +1 attack
    /// against kobolds and goblinoids and the +1 DC of illusion spells stay. Spell resistance, nondetection and the
    /// spell-like abilities come from the NPC entry.</summary>
    private static void RegisterSvirfneblin()
    {
        RaceData svirf = _races["gnome"].Clone();
        svirf.RaceName = "Svirfneblin";
        svirf.IsMonsterSubrace = true;
        svirf.CountsAsRace = "Gnome";
        svirf.STRModifier = -2;
        svirf.DEXModifier = +2;
        svirf.CONModifier = 0;
        svirf.WISModifier = +2;
        svirf.CHAModifier = -4;
        svirf.Vision = RaceData.VisionType.Darkvision;
        svirf.DarkvisionRange = 120;
        svirf.SaveBonusAllSaves = 2;
        svirf.SaveVsIllusion = 0;
        svirf.RacialACBonuses = new Dictionary<string, int>();
        svirf.DodgeACBonusAllCreatures = 4;
        svirf.RacialSkillBonuses["Hide"] = 2; // +4 underground; the grid has no underground flag
        svirf.FavoredClass = "Rogue";
        // MM p.132: the svirfneblin's spell-like abilities replace the rock gnome's; its own come from the NPC entry
        // (MonsterSpellLikeData, batch 16 step 17), like every monster subrace's.
        svirf.SpellLikeAbilities = new List<SpellLikeAbility>();
        _races["svirfneblin"] = svirf;
    }
}
