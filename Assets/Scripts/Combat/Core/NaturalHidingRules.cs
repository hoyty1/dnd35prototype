// ============================================================================
// NaturalHidingRules.cs: the monsters that are hard to see by nature
//
// Batch 17 step 6b (docs/designs/fair_sight_batch17.md; readings R18, DR14 and DR27 of the plan, recorded in
// docs/systems/RULES_COVERAGE.md 4.1; CRE-390, CRE-397, CRE-212). Who hides how is data (CreatureSenses.Hiding, filled by
// MonsterSenseData); SightRules asks here, for PCs and NPCs alike.
// ============================================================================
using UnityEngine;
using Space = CreatureLineOfEffect.Space;

/// <summary>
/// What <see cref="CreatureSenses.Hiding"/> does to sight:
/// <list type="bullet">
/// <item><b>Invisible</b> and <b>InvisibleInLight</b> are invisibility: the creature carries an
/// <see cref="InvisibilityEffectData"/> record with no spell behind it, which nothing ends (<see cref="RecordFor"/>), and whatever
/// pierces, outlines or purges invisibility works on it (a purge not on a <see cref="CreatureSenses.PurgeProof"/> one).</item>
/// <item>The hellcat's hides it only where a human could see (<see cref="IsWhollyLit"/>). In the dark it is a faint outline
/// (<see cref="OutlineShows"/>); in magical darkness, which sheds dim light, it is unseen again (MM p.55; DR27).</item>
/// <item><b>ShadowBlend</b> is no invisibility but total concealment in any light short of a Daylight spell's (MM p.222; DR14):
/// See Invisibility, a purge, darkvision and True Seeing do nothing against it, and it gives no +2 to hit (DR13).</item>
/// </list>
/// </summary>
public static class NaturalHidingRules
{
    /// <summary>How far the hellcat's outline shows in the dark, and to low-light vision (MM p.55).</summary>
    public const int OutlineFeet = 30, OutlineLowLightFeet = 60;

    /// <summary>The name of the mastiff's concealment, for the log.</summary>
    public const string ShadowBlendName = "Shadow Blend";

    /// <summary>How <paramref name="c"/> hides now: a wild shape keeps only what is supernatural (CreatureSenses.SupernaturalPart).</summary>
    public static NaturalHiding Of(CharacterController c)
    {
        CharacterStats stats = c != null ? c.Stats : null;
        NaturalHiding hiding = stats != null && stats.Senses != null ? stats.Senses.Hiding : NaturalHiding.None;
        return hiding == NaturalHiding.InvisibleInLight && WildShapeRules.IsWildShaped(stats) ? NaturalHiding.None : hiding;
    }

    /// <summary>The record of the invisibility <paramref name="stats"/>' creature has by nature; null for every other creature.</summary>
    internal static InvisibilityEffectData RecordFor(CharacterStats stats)
    {
        NaturalHiding hiding = stats != null && stats.Senses != null ? stats.Senses.Hiding : NaturalHiding.None;
        if (hiding != NaturalHiding.Invisible && hiding != NaturalHiding.InvisibleInLight)
            return null;
        InvisibilityEffectData record = InvisibilityEffectData.CreateFromAbility("Natural Invisibility",
            hiding == NaturalHiding.Invisible ? InvisibilitySourceType.Supernatural : InvisibilitySourceType.Extraordinary, breaksOnAttack: false);
        record.IsNatural = true;
        return record;
    }

    /// <summary>Whether the natural invisibility of <paramref name="subject"/> works where it stands, or would at <paramref name="at"/>.</summary>
    internal static bool InvisibilityWorks(CharacterController subject, Space? at)
    {
        NaturalHiding hiding = Of(subject);
        return hiding == NaturalHiding.Invisible
            || hiding == NaturalHiding.InvisibleInLight && (!LightField.CanHide || IsWhollyLit(at ?? Space.Of(subject)));
    }

    /// <summary>
    /// Whether Shadow Blend conceals <paramref name="subject"/>, where it stands or at <paramref name="at"/>: anywhere but in the
    /// bright light of a Daylight spell, which no darkness cancels there (PHB p.216). No other light of the game is full
    /// daylight (DR19).
    /// </summary>
    internal static bool ShadowBlends(CharacterController subject, Space? at)
        => Of(subject) == NaturalHiding.ShadowBlend
           && (SightZones.LightInPlay.Count == 0 || !AnySquare(at ?? Space.Of(subject), LightField.IsInDaylight));

    /// <summary>
    /// Whether a viewer at <paramref name="from"/> makes out the outline of a hellcat at <paramref name="subject"/> in the dark
    /// (MM p.55): within 30 ft., or 60 with low-light vision. Inside that range it is seen without concealment, and darkvision
    /// does not extend it (DR27).
    /// </summary>
    internal static bool OutlineShows(CharacterController viewer, Space from, Space subject)
        => from.DistanceSquaresTo(subject) * VerticalGeometry.FeetPerSquare
           <= (SenseRules.Of(viewer).HasLowLightVision ? OutlineLowLightFeet : OutlineFeet);

    /// <summary>
    /// Whether a human could see in every square of <paramref name="space"/>. A hellcat with one square in the dark shows its
    /// outline there and is seen by it, as any creature that is only partly hidden is.
    /// </summary>
    private static bool IsWhollyLit(Space space) => !AnySquare(space, LightField.IsDark);

    /// <summary>Whether <paramref name="test"/> holds for any one square of <paramref name="space"/>.</summary>
    internal static bool AnySquare(Space space, System.Predicate<Space> test)
    {
        for (int x = space.Base.x; x < space.Base.x + space.Size; x++)
            for (int y = space.Base.y; y < space.Base.y + space.Size; y++)
                if (test(new Space(new Vector2Int(x, y), 1, space.BottomFeet, space.HeightFeet)))
                    return true;
        return false;
    }
}
