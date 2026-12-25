// ============================================================================
// OtherSenses.cs: what a creature perceives without its eyes, and with true seeing
//
// Batch 17 step 7 (docs/designs/fair_sight_batch17.md; reading R17, DR15; CRE-308, CRE-292, CRE-357, SPL-131, SPL-485). The data
// is CreatureSenses, read through SenseRules. SightRules asks here what blindsight and true seeing show, NoticeRules and
// SightRecorder what blindsense, tremorsense and scent tell. The same for PCs and NPCs; nothing here rolls, logs or writes.
// ============================================================================
using System;
using DND35e.Identifiers;
using Space = CreatureLineOfEffect.Space;

/// <summary>
/// The senses beside plain sight (R17):
/// <list type="bullet">
/// <item><b>Blindsight</b> perceives what is in its range and in line of effect as sight does (<see cref="PerceivesByBlindsight"/>;
/// DMG p.290, MM p.306): no invisibility, darkness, fog or blur matters. An invisible incorporeal creature escapes it (DMG p.296).
/// Its bearer moves and fights as if it saw, blinded or not.</item>
/// <item><b>Blindsense</b> tells the square of what is in range and in line of effect, which stays unseen (MM p.306).</item>
/// <item><b>Tremorsense</b> tells the square of a foe that touches the ground and has moved or acted lately, if the bearer touches
/// the ground too (DMG p.299); the foe stays unseen (DR15). Nothing between the two stops it.</item>
/// <item><b>Scent</b> tells that a foe is near, within 5 ft. its square (DMG p.298, MM p.314). A strong smell doubles the range, an
/// overpowering one triples it; an incorporeal creature has none (PHB p.309). The wind is not modelled (CRE-308), nor is noting
/// the direction as a move action (CMB-183).</item>
/// <item><b>True seeing</b> sees through darkness, invisibility, blur and displacement within 120 ft. (<see cref="SeesTruly"/>; PHB
/// p.296), not through fog.</item>
/// </list>
/// A sense that works by hearing (<see cref="CreatureSenses.SensesByHearing"/>) ends while its bearer is deafened or in a silence.
/// A SenseRules record is new on each call, so every question looks for the sense in the parts first.
/// </summary>
public static class OtherSenses
{
    /// <summary>How far true seeing reaches (PHB p.296).</summary>
    public const int TrueSeeingFeet = 120;
    /// <summary>Within this distance scent tells the square (DMG p.298).</summary>
    public const int ScentPinpointFeet = 5;

    /// <summary>Whether a part of <paramref name="c"/>'s senses, its data, its race's or its items', has something: a cheap first question.</summary>
    private static bool AnyPart(CharacterController c, Func<CreatureSenses, bool> has)
    {
        CharacterStats s = c != null ? c.Stats : null;
        return s != null && ((s.Senses != null && has(s.Senses)) || (s.Race != null && s.Race.Senses != null && has(s.Race.Senses))
            || (s.ItemSenses != null && has(s.ItemSenses)));
    }

    private static bool HearingFails(CharacterController c) => c.IsDeaf() || AuraEffectRules.IsSilenced(c);

    /// <summary>
    /// What <paramref name="c"/> loses of its racial bonus on Listen and Spot while deafness or a silence ends its sense by hearing
    /// (the darkmantle and the bats, MM p.38, p.63, p.238; <see cref="CreatureSenses.HearingSkillBonus"/>).
    /// </summary>
    internal static int LostSkillBonus(CharacterController c)
        => AnyPart(c, s => s.HearingSkillBonus > 0) && HearingFails(c) ? SenseRules.Of(c).HearingSkillBonus : 0;

    // ── Sight, or the want of it ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether <paramref name="c"/> has no sight although nothing blinds its eyes: an ooze, a grimlock, a destrachan (MM p.313,
    /// p.140, p.50), or a creature that a lost blindsight leaves in effect blinded (the darkmantle, MM p.38).
    /// </summary>
    public static bool LacksSight(CharacterController c)
    {
        if (!AnyPart(c, s => s.Sightless || (s.SensesByHearing && s.BlindsightFeet > 0)))
            return false;
        CreatureSenses senses = SenseRules.Of(c);
        return senses.Sightless || (senses.SensesByHearing && senses.BlindsightFeet > 0 && HearingFails(c));
    }

    // ── Blindsight ───────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The range in feet of the blindsight <paramref name="c"/> has now; 0 when it has none or it has lost it.</summary>
    public static int BlindsightFeetOf(CharacterController c)
    {
        if (!AnyPart(c, s => s.BlindsightFeet > 0))
            return 0;
        CreatureSenses senses = SenseRules.Of(c);
        return senses.SensesByHearing && HearingFails(c) ? 0 : senses.BlindsightFeet;
    }

    /// <summary>Whether <paramref name="viewer"/>'s blindsight reaches <paramref name="subject"/>, where it stands or as if at <paramref name="at"/>.</summary>
    public static bool PerceivesByBlindsight(CharacterController viewer, CharacterController subject) => PerceivesByBlindsight(viewer, subject, null);

    internal static bool PerceivesByBlindsight(CharacterController viewer, CharacterController subject, Space? at)
    {
        if (viewer == null || subject == null || viewer == subject)
            return false;
        int feet = BlindsightFeetOf(viewer);
        return feet > 0 && Reaches(viewer, subject, feet, at);
    }

    /// <summary>
    /// Whether blindsight or blindsense of <paramref name="feet"/> reaches <paramref name="subject"/>: in range, in line of effect,
    /// and neither an invisible incorporeal creature (DMG p.296, MM p.311) nor one Hide from Undead hides (PHB p.241).
    /// </summary>
    private static bool Reaches(CharacterController observer, CharacterController subject, int feet, Space? at)
    {
        // Of a place it is asked as if the subject lived (SightRecorder.FindsNobodyAt).
        if (subject.Stats == null || (subject.Stats.IsDead && !at.HasValue))
            return false;
        Space from = Space.Of(observer), to = at ?? Space.Of(subject);
        return from.DistanceSquaresTo(to) * VerticalGeometry.FeetPerSquare <= feet
            && !(subject.IsIncorporeal && SightRules.IsInvisibleTo(null, subject))
            && !WardSaveLedger.IsHiddenFromUndead(observer, subject)
            && CreatureLineOfEffect.HasLineOfEffect(from, to);
    }

    // ── True seeing, and sight of the invisible ──────────────────────────────────────────────────────────────────

    /// <summary>Whether <paramref name="c"/> has true seeing: the spell's effect (PHB p.296), or always (the erinyes, MM p.54).</summary>
    public static bool HasTrueSeeing(CharacterController c)
    {
        if (c == null)
            return false;
        StatusEffectManager effects = c.StatusEffectManager;
        return (effects != null && effects.HasEffect(SpellNames.TRUE_SEEING))
            || (AnyPart(c, s => s.TrueSeeing) && SenseRules.Of(c.Stats).TrueSeeing);
    }

    /// <summary>Whether <paramref name="viewer"/> has true seeing and <paramref name="subject"/> is within its 120 ft. Whether its eyes work at all is SightRules'.</summary>
    public static bool SeesTruly(CharacterController viewer, CharacterController subject) => SeesTruly(viewer, subject, null);

    internal static bool SeesTruly(CharacterController viewer, CharacterController subject, Space? at)
        => viewer != null && subject != null && viewer != subject && HasTrueSeeing(viewer) && IsWithin(viewer, subject, TrueSeeingFeet, at);

    /// <summary>
    /// Whether <paramref name="viewer"/> sees the invisible as far as <paramref name="subject"/> (null: at all): by See
    /// Invisibility as far as it sees (PHB p.275), by the robe of eyes or true seeing within 120 ft. (DMG p.265, PHB p.296).
    /// </summary>
    internal static bool SeesInvisible(CharacterController viewer, CharacterController subject, Space? at)
    {
        if (viewer == null)
            return false;
        if (viewer.HasActiveSeeInvisibilityEffect)
            return true;
        if (!AnyPart(viewer, s => s.SeeInvisibleFeet > 0) && !HasTrueSeeing(viewer))
            return false;
        int feet = SenseRules.Of(viewer).SeeInvisibleFeet;
        return feet > 0 && (subject == null || IsWithin(viewer, subject, feet, at));
    }

    private static bool IsWithin(CharacterController viewer, CharacterController subject, int feet, Space? at)
        => Space.Of(viewer).DistanceSquaresTo(at ?? Space.Of(subject)) <= feet / VerticalGeometry.FeetPerSquare;

    // ── Blindsense, tremorsense and scent ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What <paramref name="observer"/> learns without a check of <paramref name="foe"/>, which it does not see, and by which sense.
    /// <paramref name="since"/>: a reading of NoticeRules' clock; tremorsense feels only a foe that has moved or acted after it, or
    /// that is <paramref name="moving"/> now.
    /// </summary>
    internal static NoticeLevel Feel(CharacterController observer, CharacterController foe, long since, bool moving, out FeltBy by)
    {
        by = FeltBy.None;
        if (foe == null || foe.Stats == null || !AnyPart(observer, s => s.BlindsenseFeet > 0 || s.TremorsenseFeet > 0 || s.ScentFeet > 0)
            || EncounterAwareness.IsUnconscious(observer) || WardSaveLedger.IsHiddenFromUndead(observer, foe))
            return NoticeLevel.None;
        CreatureSenses senses = SenseRules.Of(observer);
        if (SenseAt(observer, foe, senses, null, out by))
            return NoticeLevel.Square;
        int feet = EncounterAwareness.DistanceFeet(observer, foe);
        if (senses.TremorsenseFeet > 0 && feet <= senses.TremorsenseFeet && TouchesGround(observer) && TouchesGround(foe)
            && (moving || NoticeRules.HasActedSince(foe, since)))
        {
            by = FeltBy.Tremorsense;
            return NoticeLevel.Square;
        }
        if (feet > ScentFeet(senses, foe))
            return NoticeLevel.None;
        by = FeltBy.Scent;
        return NoticeLevel.Presence;
    }

    /// <summary>
    /// By which sense <paramref name="observer"/> notices <paramref name="foe"/> as the two sides come up to each other, without a check
    /// (DR30): scent and tremorsense, which need no line to it. Tremorsense feels only what moves (DMG p.299): a foe on its way does, an
    /// unconscious one does not, and of those that wait (<paramref name="waits"/>, DR35) only one that is <see cref="CreatureSenses.OnTheMove"/>.
    /// Blindsight counts only for a foe that waits.
    /// </summary>
    internal static FeltBy AtContact(CharacterController observer, CharacterController foe, bool waits)
    {
        if (foe == null || foe.Stats == null || foe.Stats.IsDead || !AnyPart(observer, s => s.ScentFeet > 0 || s.TremorsenseFeet > 0 || s.BlindsightFeet > 0)
            || EncounterAwareness.IsUnconscious(observer) || WardSaveLedger.IsHiddenFromUndead(observer, foe))
            return FeltBy.None;
        CreatureSenses senses = SenseRules.Of(observer);
        int feet = EncounterAwareness.DistanceFeet(observer, foe);
        if (feet <= ScentFeet(senses, foe))
            return FeltBy.Scent;
        if (senses.TremorsenseFeet > 0 && feet <= senses.TremorsenseFeet && TouchesGround(observer) && TouchesGround(foe) && !EncounterAwareness.IsUnconscious(foe)
            && (!waits || foe.Stats.Senses.OnTheMove))
            return FeltBy.Tremorsense;
        return waits && PerceivesByBlindsight(observer, foe) ? FeltBy.Blindsight : FeltBy.None;
    }

    /// <summary>
    /// Whether <paramref name="observer"/> smells <paramref name="foe"/>: then a move action tells from where (MM p.314;
    /// <see cref="NoticeRules.TryAgain"/>). A square that a sense gives is told without one.
    /// </summary>
    internal static bool Smells(CharacterController observer, CharacterController foe)
        => HasScent(observer) && !EncounterAwareness.IsUnconscious(observer) && !WardSaveLedger.IsHiddenFromUndead(observer, foe)
           && EncounterAwareness.DistanceFeet(observer, foe) <= ScentFeet(SenseRules.Of(observer), foe);

    internal static bool HasScent(CharacterController c) => AnyPart(c, s => s.ScentFeet > 0) && SenseRules.Of(c).ScentFeet > 0;

    /// <summary>
    /// Whether <paramref name="observer"/> would know the square of <paramref name="foe"/> if it were at <paramref name="there"/>, however
    /// still it held: by blindsense, or by its smell within 5 ft. Not finding it there tells that it has left (SightRecorder).
    /// </summary>
    internal static bool WouldFeelAt(CharacterController observer, CharacterController foe, Space there)
        => foe != null && AnyPart(observer, s => s.BlindsenseFeet > 0 || s.ScentFeet > 0) && !EncounterAwareness.IsUnconscious(observer)
           && !WardSaveLedger.IsHiddenFromUndead(observer, foe) && SenseAt(observer, foe, SenseRules.Of(observer), there, out _);

    private static bool SenseAt(CharacterController observer, CharacterController foe, CreatureSenses senses, Space? at, out FeltBy by)
    {
        by = FeltBy.Blindsense;
        if (senses.BlindsenseFeet > 0 && !(senses.SensesByHearing && HearingFails(observer)) && Reaches(observer, foe, senses.BlindsenseFeet, at))
            return true;
        by = FeltBy.Scent;
        if (ScentFeet(senses, foe) > 0 && IsWithin(observer, foe, ScentPinpointFeet, at))
            return true;
        by = FeltBy.None;
        return false;
    }

    /// <summary>How far a creature with <paramref name="senses"/> smells <paramref name="foe"/>, in feet; -1 without scent, or for an incorporeal foe.</summary>
    private static int ScentFeet(CreatureSenses senses, CharacterController foe)
        => senses.ScentFeet > 0 && !foe.IsIncorporeal ? senses.ScentFeet * SenseRules.Of(foe).SmellStrength : -1;

    /// <summary>Whether <paramref name="c"/> stands on the ground: not in the air, not even low (DR7 of batch 16), nor incorporeal.</summary>
    private static bool TouchesGround(CharacterController c)
        => c.ElevationFeet <= 0 && !AerialMovementRules.IsFlying(c) && !c.IsIncorporeal;
}

/// <summary>Which sense told of a foe without a check (<see cref="OtherSenses.Feel"/>, <see cref="OtherSenses.AtContact"/>).</summary>
internal enum FeltBy
{
    None,
    Blindsight,
    Blindsense,
    Tremorsense,
    Scent
}
