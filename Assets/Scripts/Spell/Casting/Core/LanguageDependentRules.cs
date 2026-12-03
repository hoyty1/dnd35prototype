using DND35e.Identifiers;

/// <summary>
/// The language-dependent rule (PHB p.174; batch 16 step 8c, SPL-334): a language-dependent effect uses intelligible
/// language as its medium, so it fails on a creature that cannot understand the speaker, because it knows no language the
/// speaker uses or because it cannot hear the words. One rule for every caster, PC or NPC, and for every effect with the
/// descriptor: the spells marked <see cref="SpellDescriptor.LanguageDependent"/> (Command, Enthrall, Suggestion, Mass
/// Suggestion), through <see cref="SpellCaster.Cast"/> and the Mass Suggestion handler, and the bard's Suggestion
/// (PHB p.29, through <c>BardicMusicRules.SuggestionTargetProblem</c>).
/// <list type="bullet">
/// <item>The game stores no languages: a creature of Intelligence 3 or more understands the speaker, one of Intelligence
/// 2 or less, or with no Intelligence score, does not (delegated RAW reading 2026-10-14, CHR-026; MM p.6 and p.312:
/// creatures of Intelligence 1-2 have no language).</item>
/// <item>A deafened listener cannot hear the words (PHB p.174, "cannot hear"; the deafened condition, DMG p.300).</item>
/// <item>No sound passes a Silence (PHB p.279): a listener or a speaker under one is not reached. Only the creature a
/// Silence is centred on is known to be under it (<see cref="CharacterStats.SilenceActive"/>; SPL-166).</item>
/// <item>A telepathic speaker (<paramref name="telepathic"/>) needs no sound, so deafness and Silence do not stop it, but
/// the listener still needs a language (delegated RAW reading 2026-12-02 for batch 16 step 17: MM p.187, telepathy
/// reaches any creature that has a language; the mind flayer and the succubus). Step 17 gives the telepathic creatures
/// their spell-like abilities: <see cref="SpellProblem(SpellData, CharacterStats, CharacterStats, CharacterController, CharacterController)"/>
/// passes it for a spell-like use by a telepathic creature (SpellData.SpellLikeTelepathic).</item>
/// </list>
/// </summary>
public static class LanguageDependentRules
{
    /// <summary>The Intelligence a listener needs to understand the speaker (the CHR-026 reading).</summary>
    public const int MinimumIntelligence = 3;

    public const string ReasonNoLanguage = "cannot understand the words (language-dependent; Int 2 or less)";
    public const string ReasonDeafened = "is deafened and cannot hear the words (language-dependent)";
    public const string ReasonListenerSilenced = "is inside a Silence: no words reach it (language-dependent; PHB p.279)";
    public const string ReasonSpeakerSilenced = "cannot hear the speaker, who is inside a Silence (language-dependent; PHB p.279)";

    /// <summary>Whether <paramref name="spell"/> has the [Language-Dependent] descriptor (PHB p.174).</summary>
    public static bool IsLanguageDependent(SpellData spell)
        => spell != null && spell.HasDescriptor(SpellDescriptor.LanguageDependent);

    /// <summary>
    /// Why <paramref name="listener"/> cannot understand a language-dependent effect from <paramref name="speaker"/> now,
    /// or null when it can. The speaker may be null (an effect with no known source): then only the listener is tested.
    /// </summary>
    public static string Problem(CharacterController speaker, CharacterController listener, bool telepathic = false)
    {
        if (listener == null || listener.Stats == null)
            return null;
        bool deafened = listener.HasCondition(CombatConditionType.Deafened);
        return Problem(speaker != null ? speaker.Stats : null, listener.Stats, deafened, telepathic);
    }

    /// <summary>
    /// The stats-level form of <see cref="Problem(CharacterController, CharacterController, bool)"/>:
    /// <paramref name="listenerDeafened"/> is the listener's deafened condition.
    /// </summary>
    public static string Problem(CharacterStats speaker, CharacterStats listener, bool listenerDeafened, bool telepathic = false)
    {
        if (listener == null)
            return null;
        if (!HasLanguage(listener))
            return ReasonNoLanguage;
        if (telepathic)
            return null;
        if (listenerDeafened)
            return ReasonDeafened;
        if (listener.SilenceActive)
            return ReasonListenerSilenced;
        if (speaker != null && speaker != listener && speaker.SilenceActive)
            return ReasonSpeakerSilenced;
        return null;
    }

    /// <summary>
    /// The spell form, read by <see cref="SpellCaster.Cast"/> and the area handlers: null when <paramref name="spell"/> is
    /// not language-dependent, when the target is the caster itself, or when the target understands the caster.
    /// </summary>
    public static string SpellProblem(SpellData spell, CharacterStats casterStats, CharacterStats targetStats,
        CharacterController casterController = null, CharacterController targetController = null)
    {
        if (!IsLanguageDependent(spell) || targetStats == null)
            return null;
        if (targetStats == casterStats || (targetController != null && targetController == casterController))
            return null;
        bool deafened = targetController != null
            ? targetController.HasCondition(CombatConditionType.Deafened)
            : HasDeafenedCondition(targetStats);
        // A telepathic creature's spell-like use (SpellData.SpellLikeTelepathic, set by SpellLikeAbilityRules.BuildSpell;
        // batch 16 step 17): no sound needed.
        return Problem(casterStats, targetStats, deafened, spell.SpellLikeTelepathic);
    }

    /// <summary>The controller form of <see cref="SpellProblem(SpellData, CharacterStats, CharacterStats, CharacterController, CharacterController)"/>.</summary>
    public static string SpellProblem(SpellData spell, CharacterController caster, CharacterController target)
        => target == null || target.Stats == null ? null
            : SpellProblem(spell, caster != null ? caster.Stats : null, target.Stats, caster, target);

    /// <summary>
    /// Whether <paramref name="listener"/> has a language the speaker can use: an Intelligence score of 3 or more (the
    /// CHR-026 reading); a mindless creature or one with no Intelligence score has none. The creature's own score is read
    /// (<see cref="CharacterStats.GetBaseAbilityScore"/>), not one lowered by ability damage, drain or a penalty: the
    /// languages a creature knows come from its Intelligence when it learns them (PHB p.9), and nothing in the rules takes
    /// them away when the score drops, while Feeblemind says outright that its subject can no longer understand language
    /// (PHB p.229), so a lowered score alone does not (delegated RAW reading 2026-12-02, batch 16 step 8c review; the
    /// bard's own test read the same score before step 8c). Feeblemind, when it is built, needs its own case here.
    /// </summary>
    public static bool HasLanguage(CharacterStats listener)
    {
        if (listener == null)
            return false;
        if (listener.IsMindless)
            return false;
        int intelligence = listener.GetBaseAbilityScore(AbilityType.INT);
        return intelligence != CharacterStats.NO_SCORE && intelligence >= MinimumIntelligence;
    }

    private static bool HasDeafenedCondition(CharacterStats stats)
    {
        if (stats == null || stats.ActiveConditions == null)
            return false;
        for (int i = 0; i < stats.ActiveConditions.Count; i++)
        {
            StatusEffect active = stats.ActiveConditions[i];
            if (active != null && ConditionRules.Normalize(active.Type) == CombatConditionType.Deafened)
                return true;
        }
        return false;
    }
}
