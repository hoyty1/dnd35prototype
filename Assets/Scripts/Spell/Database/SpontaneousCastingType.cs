/// <summary>
/// D&D 3.5e Spontaneous Casting type for Clerics (PHB p.32).
///
/// Good clerics (or neutral clerics who choose this) can spontaneously convert
/// any prepared spell (except domain spells) into a cure spell of the same level.
///
/// Evil clerics (or neutral clerics who choose this) can spontaneously convert
/// any prepared spell (except domain spells) into an inflict spell of the same level.
///
/// This choice is made at character creation and is permanent.
/// </summary>
using DND35e.Identifiers;
public enum SpontaneousCastingType
{
    /// <summary>No spontaneous casting (non-clerics).</summary>
    None = 0,

    /// <summary>Can convert prepared spells to Cure spells (good clerics / neutral choice).</summary>
    Cure,

    /// <summary>Can convert prepared spells to Inflict spells (evil clerics / neutral choice).</summary>
    Inflict
}

/// <summary>
/// Maps spell levels to the corresponding Cure/Inflict spell IDs for spontaneous casting.
/// D&D 3.5e PHB: Cure Minor Wounds (0), Cure Light Wounds (1), Cure Moderate Wounds (2), etc.
/// </summary>
public static class SpontaneousCastingHelper
{
    /// <summary>
    /// Get the spell ID for spontaneous casting at a given spell level.
    /// Returns null if no spontaneous spell exists for that level.
    /// </summary>
    public static string GetSpontaneousSpellId(SpontaneousCastingType type, int spellLevel)
    {
        if (type == SpontaneousCastingType.None) return null;

        if (type == SpontaneousCastingType.Cure)
        {
            switch (spellLevel)
            {
                case 0: return SpellNames.CURE_MINOR_WOUNDS;
                case 1: return SpellNames.CURE_LIGHT_WOUNDS;
                case 2: return SpellNames.CURE_MODERATE_WOUNDS;
                case 3: return SpellNames.CURE_SERIOUS_WOUNDS;
                case 4: return SpellNames.CURE_CRITICAL_WOUNDS;
                default: return null;
            }
        }
        else // Inflict
        {
            switch (spellLevel)
            {
                case 0: return SpellNames.INFLICT_MINOR_WOUNDS;
                case 1: return SpellNames.INFLICT_LIGHT_WOUNDS;
                case 2: return SpellNames.INFLICT_MODERATE_WOUNDS;
                case 3: return SpellNames.INFLICT_SERIOUS_WOUNDS;
                case 4: return SpellNames.INFLICT_CRITICAL_WOUNDS;
                default: return null;
            }
        }
    }

    /// <summary>
    /// The summon nature's ally of <paramref name="spellLevel"/>, a druid's conversion spell (PHB p.35: a druid may lose a
    /// prepared spell to cast a summon nature's ally of the same level or lower; the game builds the same level only,
    /// SPL-340; batch 15 step 7, SPL-108): I to IV (the game has no summon nature's ally V or higher yet, and no 0-level
    /// one exists). Null otherwise.
    /// </summary>
    public static string GetSummonNaturesAllySpellId(int spellLevel)
    {
        switch (spellLevel)
        {
            case 1: return SpellNames.SUMMON_NATURES_ALLY_1;
            case 2: return SpellNames.SUMMON_NATURES_ALLY_2;
            case 3: return SpellNames.SUMMON_NATURES_ALLY_3;
            case 4: return SpellNames.SUMMON_NATURES_ALLY_4;
            default: return null;
        }
    }

    /// <summary>The level of the summon nature's ally <paramref name="spellId"/> names (1-4), or -1 for any other spell.</summary>
    public static int GetSummonNaturesAllyLevel(string spellId)
    {
        for (int level = 1; level <= 4; level++)
            if (string.Equals(GetSummonNaturesAllySpellId(level), spellId, System.StringComparison.Ordinal))
                return level;
        return -1;
    }

    /// <summary>
    /// Get the display name for the spontaneous casting type.
    /// </summary>
    public static string GetDisplayName(SpontaneousCastingType type)
    {
        switch (type)
        {
            case SpontaneousCastingType.Cure: return "Cure Spells";
            case SpontaneousCastingType.Inflict: return "Inflict Spells";
            default: return "None";
        }
    }

    /// <summary>
    /// Determine the default spontaneous casting type based on alignment.
    /// Good clerics get Cure, Evil clerics get Inflict.
    /// Neutral (on Good/Evil axis) clerics must choose — returns None to indicate choice needed.
    /// </summary>
    public static SpontaneousCastingType GetDefaultForAlignment(Alignment alignment)
    {
        if (AlignmentHelper.IsGood(alignment))
            return SpontaneousCastingType.Cure;
        if (AlignmentHelper.IsEvil(alignment))
            return SpontaneousCastingType.Inflict;
        // Neutral on Good/Evil axis — must choose
        return SpontaneousCastingType.None;
    }
}
