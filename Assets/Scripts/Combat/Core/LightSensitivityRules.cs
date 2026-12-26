// ============================================================================
// LightSensitivityRules.cs: what a Daylight spell does to creatures of the dark
//
// Batch 17 step 7 (docs/designs/fair_sight_batch17.md; readings R20 and DR19; CHR-019, CRE-012). The same for PCs and NPCs.
// ============================================================================

/// <summary>
/// Light sensitivity (orc MM p.203, kobold p.161, duergar p.92): dazzled, -1 on attack rolls, Search and Spot, while in the
/// bright light of a Daylight spell that no darkness cancels there. Light blindness (drow, MM p.103): blinded for 1 round when it
/// comes into such light, and dazzled as long as it stays. No lit room is bright sunlight (DR19).
/// <para>
/// Being dazzled is no condition with a duration: it follows from where the creature stands, as being in the dark does
/// (<see cref="CharacterStats.ConditionAttackPenalty"/> and the skill checks ask <see cref="IsDazzled"/>). A creature with a
/// Dazzled condition of its own takes the penalty once, and one that is blinded sees no light to be dazzled by.
/// </para>
/// </summary>
public static class LightSensitivityRules
{
    /// <summary>The source name of the drow's round of blindness.</summary>
    public const string BlindnessSource = "Daylight (light blindness)";

    /// <summary>Whether the light where <paramref name="c"/> stands dazzles it.</summary>
    public static bool IsDazzled(CharacterController c)
        => IsSensitive(c, out _) && StandsInDaylight(c) && !SightRules.HasNoEyes(c);

    /// <summary>
    /// <paramref name="c"/> stands somewhere else, or the light there has changed (DaylightAreaEffect, AreaZoneEntryStepHook, <see cref="LightChanged"/>): a
    /// creature that was not in daylight before and is now is dazzled, and a drow loses its sight for 1 round first, unless it has
    /// none to lose.
    /// </summary>
    internal static void Update(CharacterController c, GameManager gm)
    {
        if (!IsSensitive(c, out bool blinds))
            return;
        bool now = StandsInDaylight(c), before = c.StoodInDaylight;
        c.StoodInDaylight = now;
        if (!now || before || SightRules.HasNoEyes(c))
            return;
        if (!blinds)
        {
            gm?.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("☀", $"{c.Stats.CharacterName} is dazzled by the daylight (light sensitivity: -1 on attack rolls, Search and Spot)."));
            return;
        }
        if (gm != null)
            gm.ApplyCondition(c, CombatConditionType.Blinded, 1, null, sourceNameOverride: BlindnessSource, sourceCategory: "Light");
        else
            c.ApplyCondition(CombatConditionType.Blinded, 1, BlindnessSource);
        gm?.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("☀", $"{c.Stats.CharacterName} is blinded by the daylight for 1 round, and dazzled as long as it stays in it (light blindness)."));
    }

    /// <summary>A Daylight or a magical darkness has come into play or left it (AreaEffectManager): <see cref="Update"/> for everybody.</summary>
    internal static void LightChanged()
    {
        GameManager gm = GameManager.Instance;
        System.Collections.Generic.List<CharacterController> all = gm != null ? gm.GetCombatantsForRules() : null;
        for (int i = 0; all != null && i < all.Count; i++)
            Update(all[i], gm);
    }

    /// <summary>Whether bright daylight troubles <paramref name="c"/>'s eyes, and whether it <paramref name="blinds"/> it at first.</summary>
    internal static bool IsSensitive(CharacterController c, out bool blinds)
    {
        blinds = false;
        CharacterStats s = c != null ? c.Stats : null;
        if (s == null || s.IsDead)
            return false;
        // A cheap first question: SenseRules builds a new record on each call.
        if (!(s.Senses != null && (s.Senses.LightSensitive || s.Senses.LightBlind))
            && !(s.Race != null && s.Race.Senses != null && (s.Race.Senses.LightSensitive || s.Race.Senses.LightBlind)))
            return false;
        CreatureSenses senses = SenseRules.Of(s);
        blinds = senses.LightBlind;
        return senses.LightBlind || senses.LightSensitive;
    }

    /// <summary>Whether any square of <paramref name="c"/>'s space is in the bright light of a Daylight spell.</summary>
    private static bool StandsInDaylight(CharacterController c)
        => SightZones.LightInPlay.Count > 0 && NaturalHidingRules.AnySquare(CreatureLineOfEffect.Space.Of(c), LightField.IsInDaylight);
}
