using System.Collections.Generic;

/// <summary>
/// The AI's spontaneous conversion (CHR-070; batch 12 step 24; the druid since batch 15 step 7, SPL-108): a cleric gives up a prepared spell, other than a domain
/// spell, to cast a cure spell (a good cleric, or a neutral one that chose cure) or an inflict spell (an evil one, or a
/// neutral one that chose inflict) of the same level (PHB p.32); a druid gives up any prepared spell to cast a summon
/// nature's ally of the same level or lower (PHB p.35; I to IV, the ones the game has; the AI and the shared rule offer
/// only the same level, SPL-340). Tactics only: the candidate it gives is cast through the
/// same cast core as the PC's Convert button (SpellCastRequest.AiSourceFor builds the same SpontaneousConversion source
/// as GameManager.BuildSpellMenuCastSource), whose Legality stage checks the convertible slot and whose Spend stage gives
/// up the chosen spell (SpellcastingComponent.SpontaneousCastFromSpecificSpell), so PCs and NPCs share one rule.
/// <list type="bullet">
/// <item><see cref="Candidates"/> gives one candidate per converting class (the cleric, then the druid) and spell level
/// at which that class has a convertible prepared spell and its conversion spell of that level is not already held by an
/// unspent prepared slot (the prepared one is cast instead, so no other spell is given up: an AI choice, RULES_COVERAGE
/// 4.1; a multiclass caster's spontaneous class's known copy does not count). Each is a clone of the spell carrying the conversion (SpellData.AiConversionLevel and
/// AiConversionSacrificeId); AIService.ScoreCastableSpells scores it with the other candidates and casts it only if it
/// scores best.</item>
/// <item>The sacrifice is the convertible spell the cleric holds the most copies of at that level, the first such slot on
/// a tie: the AI keeps the widest choice of spells. It does not yet weigh the worth of the spell it gives up (a stopgap
/// for the action catalog, docs/systems/tactics/README.md), and it converts without metamagic.</item>
/// <item>Same-level slots only: PHB p.32 also lets a cleric give up a higher-level prepared spell for a lower-level cure
/// or inflict spell, which this stopgap never offers (a cleric whose 1st-level slots are spent does not turn a 2nd-level
/// spell into Cure Light Wounds). A limit of the AI's choice, not of the shared rule (CHR-070).</item>
/// </list>
/// </summary>
public static class AiConversionPlanner
{
    /// <summary>The highest spell level a conversion can be (PHB p.32: cure and inflict spells up to 9th level).</summary>
    private const int MaxConversionLevel = 9;

    /// <summary>The classes that convert prepared spells, in the order their candidates are listed (PHB p.32, p.35).</summary>
    private static readonly string[] ConversionClasses = { "Cleric", "Druid" };

    /// <summary>
    /// The conversion candidates of <paramref name="caster"/>: for each converting class (SpellcastingComponent.HasConversion:
    /// a cleric with a cure or inflict choice, a druid) and spell level with a convertible prepared spell of that class, a
    /// clone of the class's conversion spell of that level (SpellcastingComponent.GetSpontaneousSpell) marked with the
    /// level and the sacrifice, unless <paramref name="castable"/> already holds that spell in an unspent prepared slot
    /// (SpellcastingComponent.CountAvailablePreparedSpell). Empty for a caster with no conversion.
    /// </summary>
    public static List<SpellData> Candidates(CharacterController caster, IList<SpellData> castable)
    {
        var result = new List<SpellData>();
        SpellcastingComponent sc = caster != null ? caster.Spellcasting : null;
        if (sc == null || sc.Stats == null)
            return result;
        bool anyConversion = false;
        foreach (string cls in ConversionClasses)
            anyConversion |= sc.HasConversion(cls);
        if (!anyConversion)
            return result;

        var prepared = new HashSet<string>();
        if (castable != null)
        {
            for (int i = 0; i < castable.Count; i++)
            {
                SpellData s = castable[i];
                // Only a spell an unspent prepared slot holds: a multiclass caster's spontaneous spell (a Bard/Cleric's
                // known Cure Light Wounds) is in the castable list too, and does not stand in for a conversion (batch 15
                // step 7 review).
                if (s != null && !string.IsNullOrEmpty(s.SpellId) && !s.IsPreparedMetamagicSlotSpell
                    && sc.CountAvailablePreparedSpell(s) > 0)
                    prepared.Add(s.SpellId);
            }
        }

        foreach (string cls in ConversionClasses)
        {
            if (!sc.HasConversion(cls))
                continue;
            for (int level = 0; level <= MaxConversionLevel; level++)
            {
                SpellData spont = sc.GetSpontaneousSpell(level, cls);
                if (spont == null || prepared.Contains(spont.SpellId))
                    continue;
                // The shared rule's test (the caster's form: a wild-shaped druid without Natural Spell, PHB p.37; bardic
                // music), as the cast core's Legality stage reads it (batch 15 step 7 review).
                if (!sc.CanSpontaneousCast(level, null, cls))
                    continue;
                string sacrifice = ChooseSacrifice(sc.GetConvertiblePreparedSpellIds(level, cls));
                if (sacrifice == null)
                    continue;
                SpellData candidate = spont.Clone();
                candidate.AiConversionLevel = level;
                candidate.AiConversionSacrificeId = sacrifice;
                result.Add(candidate);
            }
        }
        return result;
    }

    /// <summary>
    /// The prepared spell to give up among <paramref name="convertible"/> (one entry per convertible slot): the one held
    /// most often, the first on a tie; null when there is none.
    /// </summary>
    public static string ChooseSacrifice(IList<string> convertible)
    {
        if (convertible == null || convertible.Count == 0)
            return null;
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < convertible.Count; i++)
        {
            string id = convertible[i];
            counts[id] = counts.TryGetValue(id, out int n) ? n + 1 : 1;
        }
        string best = null;
        int bestCount = 0;
        for (int i = 0; i < convertible.Count; i++)
        {
            string id = convertible[i];
            if (counts[id] > bestCount)
            {
                best = id;
                bestCount = counts[id];
            }
        }
        return best;
    }
}
