/// <summary>
/// The alignment ban on divine spells (R6; batch 15 step 6, CHR-078): a cleric (PHB p.32) or a druid (PHB p.35) cannot
/// cast a spell whose alignment descriptor (chaos, evil, good or law) is opposed to his own alignment or to his deity's,
/// if he has one. Preparation refuses such a spell (SpellcastingComponent.IsValidSpellForSlot, PreparationPlan), so no
/// slot of a barred caster holds one, for a PC and an NPC alike. A neutral axis opposes nothing: a true neutral cleric of
/// no deity may prepare good and evil spells alike; a neutral cleric of a good deity may not prepare evil ones (PHB p.32's
/// own example).
/// </summary>
public static class SpellAlignmentRules
{
    /// <summary>True for the classes whose entry carries the ban: the cleric (PHB p.32) and the druid (PHB p.35).</summary>
    public static bool ClassHasBan(string className)
        => string.Equals(className, "Cleric", System.StringComparison.OrdinalIgnoreCase)
        || string.Equals(className, "Druid", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when <paramref name="spell"/>'s alignment descriptors oppose <paramref name="alignment"/>: a [Good] spell an
    /// evil alignment, an [Evil] spell a good one, a [Lawful] spell a chaotic one, a [Chaotic] spell a lawful one.
    /// </summary>
    public static bool Opposes(SpellData spell, Alignment alignment)
    {
        if (spell == null || alignment == Alignment.None)
            return false;
        return (spell.HasDescriptor(SpellDescriptor.Good) && AlignmentHelper.IsEvil(alignment))
            || (spell.HasDescriptor(SpellDescriptor.Evil) && AlignmentHelper.IsGood(alignment))
            || (spell.HasDescriptor(SpellDescriptor.Lawful) && AlignmentHelper.IsChaotic(alignment))
            || (spell.HasDescriptor(SpellDescriptor.Chaotic) && AlignmentHelper.IsLawful(alignment));
    }

    /// <summary>
    /// The reason <paramref name="stats"/> may not prepare <paramref name="spell"/> as a <paramref name="className"/>, or
    /// null: the class has the ban and the spell opposes the caster's alignment or the deity's (CharacterStats.Deity).
    /// </summary>
    public static string Refusal(SpellData spell, CharacterStats stats, string className)
    {
        if (spell == null || stats == null || !ClassHasBan(className))
            return null;
        if (Opposes(spell, stats.CharacterAlignment))
            return $"{spell.Name} opposes {stats.CharacterName}'s alignment ({AlignmentHelper.GetAbbreviation(stats.CharacterAlignment)}): a {className} cannot cast it ({PageFor(className)})";
        DeityData deity = stats.Deity;
        if (deity != null && Opposes(spell, deity.DeityAlignment))
            return $"{spell.Name} opposes the alignment of {stats.CharacterName}'s deity, {deity.Name} ({deity.AlignmentAbbr}): a {className} cannot cast it ({PageFor(className)})";
        return null;
    }

    private static string PageFor(string className)
        => string.Equals(className, "Druid", System.StringComparison.OrdinalIgnoreCase) ? "PHB p.35" : "PHB p.32";
}
