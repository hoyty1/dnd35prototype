using System.Collections.Generic;
using DND35e.Identifiers;

/// <summary>
/// The adept spell list (D&D 3.5e DMG p.108): the adept is a prepared divine caster (Wisdom; R8 of
/// docs/designs/npc_spellcasting_batch15.md) with spells of levels 0-5. The one copy of the list: SpellDatabase.Init gives
/// every listed spell it has an "Adept" class entry at its level (<see cref="AnnotateSpellDatabase"/>), so the slot rule,
/// preparation, the cast tests and the save DC read the adept's level like any other class's (SpellData.GetSpellLevelFor).
/// Ids are SpellNames constants; the few spells the game lacks keep their snake_case id (<see cref="MissingFromDatabase"/>
/// lists them; CHR-110 closed by batch 15 step 10, the missing ones filed as SPL-347).
/// </summary>
public static class AdeptSpellList
{
    private static Dictionary<int, List<string>> _spellsByLevel;
    private static bool _initialized;

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        _spellsByLevel = new Dictionary<int, List<string>>();

        // 0 level (DMG p.108)
        _spellsByLevel[0] = new List<string>
        {
            SpellNames.CREATE_WATER,
            SpellNames.CURE_MINOR_WOUNDS,
            SpellNames.DETECT_MAGIC,
            SpellNames.GHOST_SOUND,
            SpellNames.GUIDANCE,
            SpellNames.LIGHT,
            SpellNames.MENDING,
            SpellNames.PURIFY_FOOD_DRINK,
            SpellNames.READ_MAGIC,
            SpellNames.TOUCH_OF_FATIGUE
        };

        // 1st level (DMG p.108: 17 spells; cause fear, command, comprehend languages and the four detect spells added by
        // batch 15 step 10, CHR-110)
        _spellsByLevel[1] = new List<string>
        {
            SpellNames.BLESS,
            SpellNames.BURNING_HANDS,
            SpellNames.CAUSE_FEAR,
            SpellNames.COMMAND,
            SpellNames.COMPREHEND_LANGUAGES,
            SpellNames.CURE_LIGHT_WOUNDS,
            SpellNames.DETECT_CHAOS,
            SpellNames.DETECT_EVIL,
            SpellNames.DETECT_GOOD,
            SpellNames.DETECT_LAW,
            SpellNames.ENDURE_ELEMENTS,
            SpellNames.OBSCURING_MIST,
            SpellNames.PROTECTION_FROM_CHAOS,
            SpellNames.PROTECTION_FROM_EVIL,
            SpellNames.PROTECTION_FROM_GOOD,
            SpellNames.PROTECTION_FROM_LAW,
            SpellNames.SLEEP
        };

        // 2nd level
        _spellsByLevel[2] = new List<string>
        {
            SpellNames.AID,
            "animal_trance",
            SpellNames.BEARS_ENDURANCE,
            SpellNames.BULLS_STRENGTH,
            SpellNames.CATS_GRACE,
            SpellNames.CURE_MODERATE_WOUNDS,
            SpellNames.DARKNESS,
            SpellNames.DELAY_POISON,
            SpellNames.INVISIBILITY,
            SpellNames.MIRROR_IMAGE,
            SpellNames.RESIST_ENERGY,
            SpellNames.SCORCHING_RAY,
            SpellNames.SEE_INVISIBILITY,
            SpellNames.WEB
        };

        // 3rd level
        _spellsByLevel[3] = new List<string>
        {
            "animate_dead",
            SpellNames.BESTOW_CURSE,
            SpellNames.CONTAGION,
            SpellNames.CONTINUAL_FLAME,
            SpellNames.CURE_SERIOUS_WOUNDS,
            SpellNames.DAYLIGHT,
            SpellNames.DEEPER_DARKNESS,
            SpellNames.LIGHTNING_BOLT,
            SpellNames.NEUTRALIZE_POISON,
            SpellNames.REMOVE_CURSE,
            SpellNames.REMOVE_DISEASE,
            "tongues"
        };

        // 4th level
        _spellsByLevel[4] = new List<string>
        {
            SpellNames.CURE_CRITICAL_WOUNDS,
            "minor_creation",
            "polymorph",
            SpellNames.RESTORATION,
            SpellNames.STONESKIN,
            SpellNames.WALL_OF_FIRE
        };

        // 5th level
        _spellsByLevel[5] = new List<string>
        {
            "baleful_polymorph",
            SpellNames.BREAK_ENCHANTMENT,
            "commune",
            SpellNames.HEAL,
            "major_creation",
            "raise_dead",
            SpellNames.TRUE_SEEING,
            "wall_of_stone"
        };
    }

    /// <summary>
    /// Gives every listed spell that SpellDatabase holds (<paramref name="lookup"/>) an "Adept" class entry at its adept
    /// level (DMG p.108), so SpellData.GetSpellLevelFor("Adept") and SpellcastingComponent.IsOnClassList read the list.
    /// Called once by SpellDatabase.Init while it builds the database (never on a clone). Returns the ids it found no spell
    /// for (<see cref="MissingFromDatabase"/>).
    /// </summary>
    public static List<string> AnnotateSpellDatabase(System.Func<string, SpellData> lookup)
    {
        Init();
        var missing = new List<string>();
        if (lookup == null)
            return missing;
        foreach (KeyValuePair<int, List<string>> kvp in _spellsByLevel)
        {
            foreach (string id in kvp.Value)
            {
                SpellData spell = lookup(id);
                if (spell == null)
                    missing.Add(id);
                else
                    spell.AddAvailability(ClassName, kvp.Key);
            }
        }
        return missing;
    }

    /// <summary>The class name the list's entries carry ("Adept").</summary>
    public const string ClassName = "Adept";

    /// <summary>The listed ids SpellDatabase has no spell for (DMG p.108 spells the game lacks; SPL-347).</summary>
    public static List<string> MissingFromDatabase()
    {
        Init();
        var missing = new List<string>();
        foreach (KeyValuePair<int, List<string>> kvp in _spellsByLevel)
        {
            foreach (string id in kvp.Value)
            {
                if (SpellDatabase.GetSpellQuiet(id) == null)
                    missing.Add(id);
            }
        }
        return missing;
    }

    /// <summary>Get all spell IDs for a given spell level.</summary>
    public static List<string> GetSpellsForLevel(int spellLevel)
    {
        Init();
        if (_spellsByLevel.TryGetValue(spellLevel, out var list))
            return new List<string>(list);
        return new List<string>();
    }

    /// <summary>Check if a spell is on the Adept spell list at the given level.</summary>
    public static bool IsAdeptSpell(string spellId, int spellLevel)
    {
        Init();
        if (_spellsByLevel.TryGetValue(spellLevel, out var list))
            return list.Contains(spellId);
        return false;
    }

    /// <summary>Check if a spell is on the Adept spell list at any level.</summary>
    public static bool IsAdeptSpell(string spellId)
    {
        Init();
        foreach (var kvp in _spellsByLevel)
        {
            if (kvp.Value.Contains(spellId)) return true;
        }
        return false;
    }

    /// <summary>Get the spell level for a spell on the Adept list. Returns -1 if not found.</summary>
    public static int GetSpellLevel(string spellId)
    {
        Init();
        foreach (var kvp in _spellsByLevel)
        {
            if (kvp.Value.Contains(spellId)) return kvp.Key;
        }
        return -1;
    }

    /// <summary>Total number of spells on the Adept list.</summary>
    public static int TotalSpellCount
    {
        get
        {
            Init();
            int count = 0;
            foreach (var kvp in _spellsByLevel)
                count += kvp.Value.Count;
            return count;
        }
    }

    /// <summary>Number of spell levels (0-5 = 6 levels).</summary>
    public static int MaxSpellLevel => 5;
}
