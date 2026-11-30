// ============================================================================
// D&D 3.5e bonus spells and the minimum key ability score (batch 15 step 3, SPL-041, CHR-116, CHR-181).
// One rule for PCs and NPCs: every class's slots (SpellcastingComponent, SpontaneousCastingData, PartialCasterData)
// and every cast's key-score test read it.
// ============================================================================

using System;

/// <summary>
/// PHB Table 1-1 p.8 and each caster class's entry (R2 of docs/designs/npc_spellcasting_batch15.md):
/// <list type="bullet">
/// <item>Bonus spells of a level from 1st up: one at a key modifier equal to the level, one more for every 4 points of
/// modifier above it; none at 0 level.</item>
/// <item>A caster needs a key score of at least 10 + the spell level to learn, prepare or cast a spell of that level
/// (PHB p.8: a score of 9 or lower casts nothing tied to that ability; PHB p.28, p.32, p.35, p.44, p.48, p.54, p.56;
/// DMG p.108), so a level it cannot reach has no slot at all, base or bonus.</item>
/// <item>Bonus spells come only at a level the class table gives (a number or a 0, never a dash: PHB p.8, the 2nd-level
/// bonus spell of a 1st-level wizard waits for wizard 3); a 0 entry gives the bonus spells alone (PHB p.28, p.44, p.48;
/// DMG p.108).</item>
/// </list>
/// </summary>
public static class BonusSpellRules
{
    /// <summary>The ability modifier of <paramref name="score"/> (PHB Table 1-1).</summary>
    public static int Modifier(int score) => (int)Math.Floor((score - 10) / 2.0);

    /// <summary>
    /// Bonus spells of <paramref name="spellLevel"/> for a key score of <paramref name="keyScore"/> (PHB Table 1-1): 0 at
    /// 0 level and below, else 1 + (modifier - level) / 4 when the modifier reaches the level.
    /// </summary>
    public static int BonusSpells(int keyScore, int spellLevel)
    {
        if (spellLevel < 1)
            return 0;
        int modifier = Modifier(keyScore);
        if (modifier < spellLevel)
            return 0;
        return 1 + (modifier - spellLevel) / 4;
    }

    /// <summary>
    /// True when a key score of <paramref name="keyScore"/> lets a caster learn, prepare or cast a spell of
    /// <paramref name="spellLevel"/>: at least 10 + the level (a creature without the score, CharacterStats.NO_SCORE,
    /// casts nothing).
    /// </summary>
    public static bool CanUseLevel(int keyScore, int spellLevel)
        => keyScore >= 0 && spellLevel >= 0 && keyScore >= 10 + spellLevel;

    /// <summary>
    /// Spells per day of <paramref name="spellLevel"/> for <paramref name="className"/> at <paramref name="classLevel"/>
    /// with key score <paramref name="keyScore"/>: 0 for a dash or a score below 10 + the level, else the table's number
    /// (0 included) plus the bonus spells. A cleric's domain slot and a specialist's school slot are not counted here
    /// (CasterClassRegistry's HasDomains and HasSpecialistSlots; SpellcastingComponent adds them at a level this gives).
    /// </summary>
    public static int SlotsFor(string className, int classLevel, int spellLevel, int keyScore)
    {
        int perDay = SpellSlotTables.PerDay(className, classLevel, spellLevel);
        if (perDay == SpellSlotTables.Dash || !CanUseLevel(keyScore, spellLevel))
            return 0;
        return perDay + BonusSpells(keyScore, spellLevel);
    }

    /// <summary>
    /// True when <paramref name="className"/> at <paramref name="classLevel"/> may cast spells of
    /// <paramref name="spellLevel"/> at all: the table gives the level (no dash) and the key score reaches it. A 0 entry
    /// with no bonus spell is accessible with no slot (the slot count is <see cref="SlotsFor"/>).
    /// </summary>
    public static bool CanCastLevel(string className, int classLevel, int spellLevel, int keyScore)
        => SpellSlotTables.PerDay(className, classLevel, spellLevel) != SpellSlotTables.Dash && CanUseLevel(keyScore, spellLevel);

    /// <summary>
    /// Spells known of <paramref name="spellLevel"/> (sorcerer, bard): the class's known table, 0 for a dash or a key score
    /// below 10 + the level (a caster cannot learn such a spell: PHB p.28, p.54), and 0 for a bard at a level whose
    /// spells per day are 0 when the Charisma gives no bonus spell of that level (Table 3-5's footnote, PHB p.28).
    /// </summary>
    public static int KnownFor(string className, int classLevel, int spellLevel, int keyScore)
    {
        int known = SpellSlotTables.Known(className, classLevel, spellLevel);
        if (known <= 0 || !CanUseLevel(keyScore, spellLevel))
            return 0;
        if (SpellSlotTables.PerDay(className, classLevel, spellLevel) == 0 && BonusSpells(keyScore, spellLevel) == 0)
            return 0;
        return known;
    }
}
