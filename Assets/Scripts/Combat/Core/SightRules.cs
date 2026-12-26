// ============================================================================
// SightRules.cs: the one sight rule, "does A see B, and how well?"
//
// Batch 17 step 2 (docs/designs/fair_sight_batch17.md, "One sight rule"; readings R1 and R2). One actor-agnostic rule for
// PCs and NPCs: CharacterController.CanVisuallyPerceive is its Sees, the visual part of CharacterController.GetMissChance
// its Concealment. Step 2 moved both tests here without changing an answer, their known gaps included (the issues named
// below), and Tests.Combat.SightRulesGoldenTests compares them with a copy of the old code. A later step that corrects a
// gap does it here and names its cause in that suite. Step 3 made it the only sight test: CharacterController.CanSee, which
// asked for a miss chance below 50%, is gone. Step 4: fog, sleet, a wall of fire and magical darkness are judged by lines
// between the two spaces (SightZones.cs), not by which creature stands in them. Step 5: the light on the subject
// (LightField.cs) hides or conceals it from a viewer whose eyes that light is too weak for. Step 7: blindsight and true
// seeing (OtherSenses.cs), and creatures without eyes. Step 10: creatures that hide, or wait and look like something else
// (HidingRules.cs).
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>Why a creature is not seen, or what conceals it (<see cref="SightLook.Cause"/>). Later steps add their own.</summary>
public enum SightCause
{
    /// <summary>In plain view.</summary>
    None,
    /// <summary>No creature, or a dead one.</summary>
    NotInPlay,
    /// <summary>The viewer is blinded (DMG p.300).</summary>
    Blinded,
    /// <summary>The viewer has no eyes, or a blindsight by hearing that it has lost, and no blindsight that reaches the subject (MM p.140).</summary>
    Sightless,
    /// <summary>Hide from Undead against this undead viewer (PHB p.241; <see cref="WardSaveLedger"/>).</summary>
    Warded,
    /// <summary>Invisible to the viewer (<see cref="SightRules.IsInvisibleTo"/>).</summary>
    Invisible,
    /// <summary>Behind something opaque (a Wall of Fire, PHB p.298).</summary>
    Opaque,
    /// <summary>Fog, mist or sleet on either creature or between them, or another effect that conceals without a cause of its own here.</summary>
    Obscured,
    /// <summary>Magical darkness on the subject or, for a ranged or reach attack, between the two (PHB p.216-217, p.152).</summary>
    MagicalDarkness,
    /// <summary>The subject is in the dark, and the viewer has no darkvision that reaches it (PHB p.165; DR1).</summary>
    Dark,
    /// <summary>The subject is in dim light, which conceals it (PHB p.164).</summary>
    Shadowy,
    /// <summary>The viewer averts its eyes from the subject's gaze, or has them shut (MM p.310).</summary>
    Averted,
    /// <summary>A Blur spell (PHB p.206).</summary>
    Blur,
    /// <summary>Hidden by its nature, without being invisible: the shadow mastiff's Shadow Blend (MM p.222; DR14).</summary>
    Hidden
}

/// <summary>What one creature sees of another (<see cref="SightRules.Look(CharacterController, CharacterController)"/>).</summary>
public readonly struct SightLook
{
    /// <summary>The viewer sees the subject. A sight test, not a miss chance: independent of <see cref="Concealment"/>.</summary>
    public readonly bool Sees;
    /// <summary>
    /// The percent miss chance of the subject's best visual concealment (PHB p.152: 20, or 50 for total; sources do not
    /// add up; 50 for every subject of a blinded viewer), 0 for none. Miss chances that do not come from being hidden (Blink,
    /// Displacement, a cloak of displacement, Entropic Shield, an incorporeal body) are not in it: CharacterController.GetMissChance
    /// adds them.
    /// </summary>
    public readonly int Concealment;
    /// <summary>Why the subject is not seen; when it is seen, where its concealment comes from.</summary>
    public readonly SightCause Cause;
    /// <summary>The name of what <see cref="Cause"/> stands for, for the log; empty in plain view.</summary>
    public readonly string Why;
    /// <summary>
    /// The viewer's eyes do not see the subject, its blindsight perceives it (batch 17 step 7): as good as sight in a fight
    /// (DMG p.290), but no gaze reaches the viewer that way and it cannot read by it.
    /// </summary>
    public readonly bool ByBlindsight;

    internal SightLook(bool sees, int concealment, SightCause cause, string why, bool byBlindsight = false)
    {
        ByBlindsight = byBlindsight;
        Sees = sees;
        Concealment = concealment;
        Cause = cause;
        Why = why ?? string.Empty;
    }
}

/// <summary>The options of one look (F10 of the plan). The default is a melee look with nobody in particular.</summary>
internal struct SightQuery
{
    /// <summary>Who looks; null for "anybody" (a creature with ordinary eyes, at no known place).</summary>
    public CharacterController Viewer;
    /// <summary>The concealment is against a ranged attack (PHB p.152). Seeing does not depend on it.</summary>
    public bool Ranged;
    /// <summary>The subject counts as outlined by Faerie Fire (PHB p.229), whether it is or not: it glows, so ordinary darkness hides nothing of it.</summary>
    public bool Outlined;
    /// <summary>As if no Darkness or Deeper Darkness were in play; the light of the room and its sources still decides.</summary>
    public bool IgnoreMagicalDarkness;
    /// <summary>With the eyes alone, without blindsight: the gaze (DMG p.290), figments (PHB p.254) and what a creature must see to fear.</summary>
    public bool EyesOnly;
    /// <summary>As if the subject had just attacked: without the invisibility its attack ends (PHB p.245; InvisibilityEffectData.EndsByAttack).</summary>
    public bool SubjectHasAttacked;
    /// <summary>As if nothing were invisible, or hidden by Shadow Blend: whether something else hides the subject too (a Spot check against the invisible, <see cref="NoticeRules"/>).</summary>
    public bool IgnoreInvisibility;
    /// <summary>As if the subject did not hide (batch 17 step 10): whether a Spot check could find it (<see cref="HidingRules"/>).</summary>
    public bool IgnoreHiding;
    /// <summary>The subject is looked at dead or alive (batch 17 step 16): its body lies in plain view, or does not.</summary>
    public bool EvenDead;
    /// <summary>
    /// As if the viewer had a human's eyes and nothing hid from it, as an onlooker who does not know its senses takes it to see (batch 17
    /// step 20b). That it is blinded or has no eyes is the caller's to ask. Sight only; <see cref="SightLook.Concealment"/> does not read it.
    /// </summary>
    public bool OrdinaryEyes;
    /// <summary>As if the subject stood there and not where it does. Sight only; <see cref="SightLook.Concealment"/> does not read it.</summary>
    public CreatureLineOfEffect.Space? SubjectAt;
}

/// <summary>
/// The one sight rule (batch 17 step 2). It never reads IsControllable, rolls nothing and writes nothing.
/// <para>Everything has total concealment from a blinded viewer (50%; PHB p.152, DMG p.300; step 3).</para>
/// <para>What the areas in play do to a look is <see cref="SightZones"/>' (batch 17 step 4): fog, sleet and a wall of fire can take
/// the line of sight away (<see cref="HasLineOfSight"/>), and they and magical darkness can conceal.</para>
/// <para>The light on the subject decides whether darkness hides or conceals it, whatever light the viewer stands in
/// (<see cref="LightField.For"/>; DR1, step 5): a creature in the dark sees a lit foe and is not seen by it.</para>
/// <para>Step 7 (R17): what blindsight reaches is perceived and has no concealment, whatever hides it from the eyes
/// (<see cref="OtherSenses.PerceivesByBlindsight(CharacterController, CharacterController)"/>); true seeing takes darkness, blur and
/// invisibility away within 120 ft., not fog, nor what hides a creature by its nature without being invisible (PHB p.296).</para>
/// </summary>
public static class SightRules
{
    /// <summary>What <paramref name="viewer"/> sees of <paramref name="subject"/>, with its concealment against a melee attack.</summary>
    public static SightLook Look(CharacterController viewer, CharacterController subject)
        => Look(subject, PlainQuery(viewer, subject));

    /// <summary>What <paramref name="query"/>'s viewer sees of <paramref name="subject"/>, with the query's options.</summary>
    internal static SightLook Look(CharacterController subject, SightQuery query)
    {
        if (subject == null)
            return new SightLook(false, 0, SightCause.NotInPlay, "Not in play");
        SightCause unseen = WhyUnseen(subject, query, out string unseenWhy, out bool byBlindsight);
        if (byBlindsight)
            return new SightLook(true, 0, SightCause.None, string.Empty, byBlindsight: true);
        int concealment = VisualConcealment(subject, query, out SightCause concealedBy, out string concealedWhy);
        return unseen == SightCause.None
            ? new SightLook(true, concealment, concealedBy, concealedWhy)
            : new SightLook(false, concealment, unseen, unseenWhy);
    }

    /// <summary>The Sees of <see cref="Look(CharacterController, CharacterController)"/> alone, without working out the concealment.</summary>
    internal static bool Sees(CharacterController viewer, CharacterController subject)
        => WhyUnseen(viewer, subject, out _) == SightCause.None;

    /// <summary>
    /// Whether <paramref name="viewer"/> sees <paramref name="subject"/> with its eyes, not only by blindsight: what a gaze, a figment
    /// or a frightful sight asks (batch 17 step 7; DMG p.290). <paramref name="ordinaryEyes"/>: the query's option of that name.
    /// </summary>
    internal static bool SeesWithEyes(CharacterController viewer, CharacterController subject, bool ordinaryEyes = false)
    {
        SightQuery query = PlainQuery(viewer, subject);
        query.EyesOnly = true;
        query.OrdinaryEyes = ordinaryEyes;
        query.IgnoreHiding = ordinaryEyes;
        return subject != null && WhyUnseen(subject, query, out _) == SightCause.None;
    }

    /// <summary>
    /// Why <paramref name="viewer"/> does not see <paramref name="subject"/> (None: it does) and that cause's name, without
    /// working out the concealment (batch 17 step 3b: an attacker its target does not see, <see cref="UnseenAttacker"/>).
    /// </summary>
    internal static SightCause WhyUnseen(CharacterController viewer, CharacterController subject, out string why)
    {
        why = string.Empty;
        return subject == null ? SightCause.NotInPlay : WhyUnseen(subject, PlainQuery(viewer, subject), out why);
    }

    /// <summary>Whether <paramref name="viewer"/> would see <paramref name="subject"/> if it stood at <paramref name="there"/> as it is now (<see cref="SightRecorder"/>).</summary>
    internal static bool WouldSeeAt(CharacterController viewer, CharacterController subject, CreatureLineOfEffect.Space there)
    {
        SightQuery query = PlainQuery(viewer, subject);
        query.SubjectAt = there;
        query.EvenDead = true; // a living creature is asked for: whether the real one has died since is not told (PartyView)
        return subject != null && WhyUnseen(subject, query, out _) == SightCause.None;
    }

    /// <summary>
    /// Whether <paramref name="viewer"/> sees the body of a dead <paramref name="corpse"/> with its eyes where it lies. For the
    /// party's map (PartyView, DR23): to every other question the dead are not in play.
    /// </summary>
    internal static bool SeesBody(CharacterController viewer, CharacterController corpse)
    {
        SightQuery query = PlainQuery(viewer, corpse);
        query.EvenDead = true;
        query.EyesOnly = true;
        query.IgnoreHiding = true; // the dead do not hide
        return corpse != null && WhyUnseen(corpse, query, out _) == SightCause.None;
    }

    /// <summary>Whether only invisibility, or Shadow Blend, keeps <paramref name="viewer"/> from seeing <paramref name="subject"/>: it can see the place (DR7).</summary>
    internal static bool WouldSeeIfVisible(CharacterController viewer, CharacterController subject)
    {
        SightQuery query = PlainQuery(viewer, subject);
        query.IgnoreInvisibility = true;
        query.IgnoreHiding = true;
        return subject != null && WhyUnseen(subject, query, out _) == SightCause.None;
    }

    /// <summary>Whether the eyes of <paramref name="viewer"/> would show it <paramref name="subject"/> if that did not hide (<see cref="HidingRules"/>).</summary>
    internal static bool SeesButForHiding(CharacterController viewer, CharacterController subject)
    {
        SightQuery query = PlainQuery(viewer, subject);
        query.IgnoreHiding = true;
        query.EyesOnly = true;
        return subject != null && WhyUnseen(subject, query, out _) == SightCause.None;
    }

    /// <summary>
    /// Whether <paramref name="subject"/> has what hiding from <paramref name="viewer"/> needs (PHB p.76, p.151-152): concealment from it, or
    /// cover that is not soft. Dim light is none within the viewer's darkvision (PHB p.165); fog and cover are. Averted eyes do not count.
    /// <paramref name="at"/>: as if the subject stood there (null: where it does); then what it wears or has on it is left out.
    /// </summary>
    internal static bool OffersHidingPlace(CharacterController viewer, CharacterController subject, CreatureLineOfEffect.Space? at)
    {
        SightQuery query = PlainQuery(viewer, subject);
        query.IgnoreHiding = true;
        query.EyesOnly = true;
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.Of(viewer), there = at ?? CreatureLineOfEffect.Space.Of(subject);
        if (!at.HasValue)
        {
            if (VisualConcealment(subject, query, out SightCause cause, out _) > 0 && cause != SightCause.Averted)
                return true;
        }
        else
        {
            if (LightOn(subject, viewer, query.Outlined, ranged: false, subjectAt: at) != LightLevel.Bright)
                return true;
            CreatureSenses senses = SightZones.Any ? SenseRules.Of(viewer) : null;
            if (senses != null && (!SightZones.HasLineOfSight(from, there, out _, out _) || SightZones.IsConcealed(from, there, ranged: false,
                darkness: !senses.SeesInMagicalDarkness && !OtherSenses.SeesTruly(viewer, subject, at), senses.LowLightBright, out _, out _)))
                return true;
        }
        return LineOfEffectService.HasBlockers
            && CoverRules.AgainstAttackAt(viewer, subject, there.Base, there.BottomFeet, isRanged: true, NoCreatures) >= CoverKind.Hard;
    }

    /// <summary>No soft cover: it is not enough to hide in (PHB p.151).</summary>
    private static readonly List<CharacterController> NoCreatures = new List<CharacterController>();

    /// <summary>
    /// Whether nothing on the field can keep anybody from seeing anybody: no fog, sleet, fire wall or magical darkness, a bright
    /// room, and no creature of <paramref name="all"/> blinded or without eyes, invisible, hiding, hidden from the undead, by its nature or totally concealed. Then every
    /// <see cref="Sees"/> between two living ones is true, and need not be asked.
    /// </summary>
    internal static bool IsClearField(IList<CharacterController> all)
    {
        if (LightField.CanHide || SightZones.Any)
            return false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;
            if (c.HasActiveInvisibilityEffect || c.Hiding != null || NaturalHidingRules.Of(c) == NaturalHiding.ShadowBlend || c.Stats.HideFromUndeadActive || HasNoEyes(c))
                return false;
            StatusEffectManager effects = c.StatusEffectManager;
            for (int e = 0; effects != null && effects.ActiveEffects != null && e < effects.ActiveEffects.Count; e++)
            {
                ActiveSpellEffect effect = effects.ActiveEffects[e];
                if (effect != null && effect.MissChance > 0 && (effect.IsTotalConcealment || effect.MissChance >= CombatCalculationService.TotalConcealmentMissChance)
                    && IsVisual(effect))
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Whether a line of sight between the two creatures is clear (PHB p.310: any one line between their spaces is enough;
    /// batch 17 step 4): no fog, sleet or wall of fire takes them all. It says nothing of who can see (blindness,
    /// invisibility): that is <see cref="Look(CharacterController, CharacterController)"/>'s. The same both ways.
    /// </summary>
    public static bool HasLineOfSight(CharacterController a, CharacterController b)
        => a != null && b != null && (a == b || !SightZones.Any
            || SightZones.HasLineOfSight(CreatureLineOfEffect.Space.Of(a), CreatureLineOfEffect.Space.Of(b), out _, out _));

    /// <summary>
    /// The percent concealment that fog, sleet, magical darkness or dim light gives <paramref name="subject"/> from
    /// <paramref name="viewer"/> where they stand, 0 to 20, by the lines a ranged attack would take (PHB p.152): the chance to
    /// need no save against a gaze (DMG p.294; GazeRules). Blur, Displacement, Blink, a wall and averted eyes are not in it.
    /// Whether the viewer sees the subject at all is the caller's question (DR41). <paramref name="ordinaryEyes"/>: as if the viewer had a
    /// human's eyes (SightQuery.OrdinaryEyes).
    /// </summary>
    internal static int ObscuredPercent(CharacterController viewer, CharacterController subject, out string why, bool ordinaryEyes = false)
    {
        why = string.Empty;
        if (viewer == null || subject == null || viewer == subject)
            return 0;
        if (SightZones.Any)
        {
            CreatureSenses senses = SenseRules.Of(ordinaryEyes ? null : viewer);
            if (SightZones.IsConcealed(CreatureLineOfEffect.Space.Of(viewer), CreatureLineOfEffect.Space.Of(subject), ranged: true,
                darkness: !senses.SeesInMagicalDarkness && (ordinaryEyes || !OtherSenses.SeesTruly(viewer, subject)), senses.LowLightBright, out _, out why))
                return CombatCalculationService.ConcealmentMissChance;
        }
        if (LightOn(subject, viewer, subject.IsOutlinedByFaerieFire, ranged: true, ordinaryEyes: ordinaryEyes) != LightLevel.Shadowy)
            return 0;
        why = DimLight;
        return CombatCalculationService.ConcealmentMissChance;
    }

    private const string Darkness = "Darkness", DimLight = "dim light", NoSight = "No sight";

    /// <summary>
    /// How well <paramref name="subject"/> is lit for <paramref name="viewer"/> (<see cref="LightField.For"/>). An outline of
    /// Faerie Fire takes the concealment of ordinary darkness away (PHB p.229). Bright without a viewer or for the creature itself.
    /// So does true seeing within its range (PHB p.296).
    /// <paramref name="ignoreMagicalDarkness"/>: the query's option of that name; the room's own darkness still counts.
    /// <paramref name="ordinaryEyes"/>: likewise.
    /// </summary>
    private static LightLevel LightOn(CharacterController subject, CharacterController viewer, bool outlined, bool ranged, bool ignoreMagicalDarkness = false,
        CreatureLineOfEffect.Space? subjectAt = null, bool ordinaryEyes = false)
    {
        if (!LightField.CanHide || outlined || viewer == null || viewer == subject)
            return LightLevel.Bright;
        if (!ordinaryEyes && OtherSenses.SeesTruly(viewer, subject, subjectAt))
            return LightLevel.Bright;
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.Of(viewer), at = subjectAt ?? CreatureLineOfEffect.Space.Of(subject);
        // Where the hellcat is not invisible it is an outline in the dark: its own range decides, not light or darkvision (DR27).
        if (NaturalHidingRules.Of(subject) == NaturalHiding.InvisibleInLight && !NaturalHidingRules.InvisibilityWorks(subject, at))
            return SenseRules.Of(viewer).Sightless || NaturalHidingRules.OutlineShows(viewer, from, at) ? LightLevel.Bright : LightLevel.Dark;
        return LightField.For(ordinaryEyes ? null : viewer, from, at, ranged, ignoreMagicalDarkness);
    }

    /// <summary>Whether magical darkness conceals anything from <paramref name="viewer"/>: not from a creature that sees in it (a devil, MM p.51) or has true seeing (PHB p.296).</summary>
    internal static bool MeetsMagicalDarkness(CharacterController viewer)
    {
        CreatureSenses senses = SenseRules.Of(viewer);
        return !senses.SeesInMagicalDarkness && !senses.TrueSeeing;
    }

    /// <summary>
    /// Whether the eyes of <paramref name="viewer"/> are no use at all: it is blinded (DMG p.300), or it has none
    /// (<see cref="OtherSenses.LacksSight"/>). It may still have blindsight; whether it fights as a blinded creature is <see cref="IsBlind"/>.
    /// </summary>
    internal static bool HasNoEyes(CharacterController viewer)
        => viewer != null && (viewer.HasCondition(CombatConditionType.Blinded) || OtherSenses.LacksSight(viewer));

    /// <summary>
    /// Whether <paramref name="creature"/> suffers what a blinded creature does (DMG p.300): it has no use of its eyes and no
    /// blindsight that works, which makes up for them (DMG p.290: it moves and fights as if it saw).
    /// </summary>
    public static bool IsBlind(CharacterController creature) => HasNoEyes(creature) && OtherSenses.BlindsightFeetOf(creature) == 0;

    /// <summary><see cref="IsBlind"/>, or in effect blinded by the dark it stands in (<see cref="IsBlindedByDarkness"/>).</summary>
    public static bool IsBlindOrInTheDark(CharacterController creature) => IsBlind(creature) || IsBlindedByDarkness(creature);

    /// <summary>
    /// Whether <paramref name="creature"/> stands in darkness it cannot see through and is in effect blinded (DMG p.302;
    /// reading R4 of the plan), with its whole space. For what follows the creature itself (DR2): its AC, its Strength and
    /// Dexterity skills, running, charging and withdrawing, reading. What it pays for a dark square it enters is
    /// <see cref="MovementTerrain.FogAt"/>'s, and whether it can see one other creature is <see cref="IsHiddenByDarkness"/>. Never
    /// in a bright room, and never a creature with blindsight or true seeing. The Blinded condition is not in it.
    /// </summary>
    public static bool IsBlindedByDarkness(CharacterController creature) => LightField.StandsInTheDark(creature) && OtherSenses.BlindsightFeetOf(creature) == 0;

    /// <summary>
    /// Whether darkness keeps <paramref name="viewer"/> from seeing <paramref name="subject"/> (DMG p.302), judged for the pair
    /// (DR1, DR2): a viewer in the dark sees a lit foe, and one in the light does not see a foe in the dark. <see
    /// cref="Look(CharacterController, CharacterController)"/> knows it too; this is for the rules that ask of darkness alone (the
    /// favored enemy bonus, <see cref="PrecisionRules"/>; a gazer that cannot see whom it gazes at). Of the eyes alone: blindsight is
    /// the caller's to ask. <paramref name="ordinaryEyes"/>: as if the viewer had a human's eyes (SightQuery.OrdinaryEyes); no rule asks that.
    /// </summary>
    public static bool IsHiddenByDarkness(CharacterController viewer, CharacterController subject, bool ordinaryEyes = false)
        => subject != null && LightOn(subject, viewer, subject.IsOutlinedByFaerieFire, ranged: false, ordinaryEyes: ordinaryEyes) == LightLevel.Dark;

    /// <summary>Whether <paramref name="viewer"/> is blinded or without eyes, or darkness keeps it from seeing <paramref name="subject"/> (DR2): its eyes are no use against it.</summary>
    internal static bool CannotUseEyesOn(CharacterController viewer, CharacterController subject)
        => viewer != null && (HasNoEyes(viewer) || IsHiddenByDarkness(viewer, subject));

    /// <summary>The Concealment of <see cref="Look(CharacterController, SightQuery)"/> alone, without the sight test.</summary>
    internal static int Concealment(CharacterController subject, SightQuery query)
        => subject != null ? VisualConcealment(subject, query, out _, out _) : 0;

    /// <summary>The Concealment of a look with where it comes from (its own cause, also when the subject is unseen for another), for the log.</summary>
    internal static void Concealment(CharacterController subject, SightQuery query, out SightCause cause, out string why, out int percent)
        => percent = VisualConcealment(subject, query, out cause, out why);

    private static SightQuery PlainQuery(CharacterController viewer, CharacterController subject)
        => new SightQuery { Viewer = viewer, Outlined = subject != null && subject.IsOutlinedByFaerieFire };

    /// <summary>
    /// Whether the miss chance of <paramref name="effect"/> comes from hiding its bearer from view. Not so: Blink (the
    /// bearer is ethereal, PHB p.206), Displacement (its bearer is seen, PHB p.223) and an effect against ranged attacks
    /// only (Entropic Shield, PHB p.227).
    /// </summary>
    internal static bool IsVisual(ActiveSpellEffect effect)
        => !CharacterController.IsBlinkConcealmentEffect(effect) && !effect.MissChanceAgainstRangedOnly && !IsSpell(effect, SpellNames.DISPLACEMENT);

    /// <summary>
    /// The miss chance <paramref name="effect"/> on <paramref name="subject"/> gives it against <paramref name="viewer"/>
    /// (null: anybody), whatever pierces it left to the caller; Blink's has its own rule
    /// (CharacterController.GetBlinkMissChanceAgainst).
    /// </summary>
    internal static int EffectMissChance(ActiveSpellEffect effect, CharacterController subject, CharacterController viewer, bool ranged)
    {
        // The mark a zone leaves on a creature inside it speaks for the zone only when nobody in particular looks; for a
        // viewer the lines between the two decide (SightZones, below).
        if (viewer != null && IsZoneMark(effect))
            return 0;
        // A blinded viewer cannot tell a concealed creature from another: VisualConcealment gives it its own 50% for all.
        if (HasNoEyes(viewer))
            return 0;
        if (effect.MissChanceAgainstRangedOnly && !ranged)
            return 0;
        if (effect.MissChanceAgainstMeleeOnly && ranged)
            return 0;

        return Mathf.Clamp(effect.MissChance, 0, 100);
    }

    /// <summary>Why the query's viewer does not see <paramref name="subject"/> (None: it does), and that cause's name.</summary>
    private static SightCause WhyUnseen(CharacterController subject, SightQuery query, out string why) => WhyUnseen(subject, query, out why, out _);

    /// <summary>The same, with whether only blindsight perceives it: whatever keeps the eyes from it, blindsight in range does not mind (R17).</summary>
    private static SightCause WhyUnseen(CharacterController subject, SightQuery query, out string why, out bool byBlindsight)
    {
        SightCause unseen = WhyUnseenByEyes(subject, query, out why);
        byBlindsight = unseen != SightCause.None && unseen != SightCause.NotInPlay && !query.EyesOnly
            && OtherSenses.PerceivesByBlindsight(query.Viewer, subject, query.SubjectAt);
        if (!byBlindsight)
            return unseen;
        why = string.Empty;
        return SightCause.None;
    }

    private static SightCause WhyUnseenByEyes(CharacterController subject, SightQuery query, out string why)
    {
        why = string.Empty;
        CharacterController viewer = query.Viewer;
        if (subject.Stats == null || (subject.Stats.IsDead && !query.EvenDead))
        {
            why = "Not in play";
            return SightCause.NotInPlay;
        }
        if (viewer == subject)
            return SightCause.None;
        if (viewer != null && !query.OrdinaryEyes && viewer.HasCondition(CombatConditionType.Blinded))
        {
            why = "Blinded";
            return SightCause.Blinded;
        }
        if (OtherSenses.LacksSight(viewer))
        {
            why = NoSight;
            return SightCause.Sightless;
        }
        // Hide from Undead (PHB p.241): no undead sense perceives the warded creature until it sees through the ward.
        if (WardSaveLedger.IsHiddenFromUndead(viewer, subject))
        {
            why = "Hide from Undead";
            return SightCause.Warded;
        }
        if (IsInvisible(subject, query))
        {
            why = "Invisibility";
            return SightCause.Invisible;
        }
        if (IsBlended(subject, query))
        {
            why = NaturalHidingRules.ShadowBlendName;
            return SightCause.Hidden;
        }

        bool truly = !query.OrdinaryEyes && OtherSenses.SeesTruly(viewer, subject, query.SubjectAt);
        StatusEffectManager effects = subject.StatusEffectManager;
        for (int i = 0; effects != null && effects.ActiveEffects != null && i < effects.ActiveEffects.Count; i++)
        {
            ActiveSpellEffect effect = effects.ActiveEffects[i];
            if (effect == null || effect.MissChance <= 0 || !IsVisual(effect) || ((query.IgnoreMagicalDarkness || truly) && IsMagicalDarkness(effect)))
                continue;

            bool hides = CharacterController.IsInvisibilityConcealmentEffect(effect)
                ? InvisibilityHides(subject, query)
                // Any other effect that gives total concealment hides its bearer (PHB p.152).
                : effect.IsTotalConcealment || EffectMissChance(effect, subject, viewer, ranged: false) >= 50;
            if (hides)
                return CauseOf(effect, out why);
        }
        if (viewer != null && SightZones.Any
            && !SightZones.HasLineOfSight(CreatureLineOfEffect.Space.Of(viewer), query.SubjectAt ?? CreatureLineOfEffect.Space.Of(subject), out SightCause cause, out why))
            return cause;
        if (LightOn(subject, viewer, query.Outlined, ranged: false, query.IgnoreMagicalDarkness, query.SubjectAt, query.OrdinaryEyes) == LightLevel.Dark)
        {
            why = Darkness;
            return SightCause.Dark;
        }
        // In plain view but for its Hide check, or for looking like something else (batch 17 step 10).
        if (IsHiding(subject, query))
        {
            why = HidingName;
            return SightCause.Hidden;
        }
        return SightCause.None;
    }

    /// <summary>The best visual concealment of <paramref name="subject"/> against the query's viewer (0: none) and its source.</summary>
    private static int VisualConcealment(CharacterController subject, SightQuery query, out SightCause cause, out string why)
    {
        int best = 0;
        cause = SightCause.None;
        why = string.Empty;
        CharacterController viewer = query.Viewer;
        // What blindsight reaches has no concealment, the bearer's own blindness included (DMG p.290).
        if (!query.EyesOnly && OtherSenses.PerceivesByBlindsight(viewer, subject))
            return 0;
        bool noEyes = HasNoEyes(viewer);
        bool truly = !noEyes && OtherSenses.SeesTruly(viewer, subject);

        StatusEffectManager effects = subject.StatusEffectManager;
        if (effects != null && effects.ActiveEffects != null)
        {
            for (int i = 0; i < effects.ActiveEffects.Count; i++)
            {
                ActiveSpellEffect effect = effects.ActiveEffects[i];
                if (effect == null || effect.MissChance <= 0 || !IsVisual(effect) || ((query.IgnoreMagicalDarkness || truly) && IsMagicalDarkness(effect)))
                    continue;
                // See Invisibility, an outline and a purge take away the concealment of invisibility; a Faerie Fire outline
                // Blur's too (PHB p.229). Fog, mist and magical darkness of 2nd level or higher keep theirs.
                if (CharacterController.IsInvisibilityConcealmentEffect(effect) && !InvisibilityHides(subject, query))
                    continue;
                if (query.Outlined && CharacterController.FaerieFireNegatesConcealment(effect))
                    continue;
                if (truly && IsSpell(effect, SpellNames.BLUR)) // PHB p.206, p.296
                    continue;

                int chance = EffectMissChance(effect, subject, viewer, query.Ranged);
                if (chance > best)
                {
                    best = chance;
                    cause = CauseOf(effect, out why);
                }
            }
        }

        // Invisibility without a tracked effect of its own conceals as much (PHB p.152, p.245; SPL-429): the members of an
        // Invisibility Sphere other than its recipient, and Mislead. A blinded viewer cannot tell it from the rest (below).
        if (!noEyes && IsInvisible(subject, query))
        {
            InvisibilityEffectData record = subject.ActiveInvisibilityEffect;
            Raise(record.ConcealmentMissChance, SightCause.Invisible, record.SourceName, ref best, ref cause, ref why);
        }

        // Shadow Blend (MM p.222): total concealment, by the same rule.
        if (!noEyes && viewer != subject && IsBlended(subject, query))
            Raise(CombatCalculationService.TotalConcealmentMissChance, SightCause.Hidden, NaturalHidingRules.ShadowBlendName, ref best, ref cause, ref why);

        // A creature that hides, and is not noticed, likewise (batch 17 step 10).
        if (!noEyes && viewer != subject && IsHiding(subject, query))
            Raise(CombatCalculationService.TotalConcealmentMissChance, SightCause.Hidden, HidingName, ref best, ref cause, ref why);

        if (viewer == null)
            return best;

        // Whoever is blinded, or has no eyes, has no line of sight to anyone, so everyone else has total concealment from it (PHB p.152, DMG p.300).
        if (viewer != subject && noEyes)
        {
            bool blinded = viewer.HasCondition(CombatConditionType.Blinded);
            Raise(CombatCalculationService.TotalConcealmentMissChance, blinded ? SightCause.Blinded : SightCause.Sightless, blinded ? "Blinded" : NoSight,
                ref best, ref cause, ref why);
        }
        // Fog, sleet, a wall of fire and magical darkness, by the lines between the two (batch 17 step 4; a blinded viewer's
        // 50% is all there is).
        else if (viewer != subject)
        {
            if (SightZones.Any)
                RaiseByZones(subject, query, ref best, ref cause, ref why);
            // The light on the subject (step 5): total concealment in the dark, 20% in dim light (PHB p.164-165).
            LightLevel light = LightOn(subject, viewer, query.Outlined, query.Ranged, query.IgnoreMagicalDarkness);
            if (light == LightLevel.Dark)
                Raise(CombatCalculationService.TotalConcealmentMissChance, SightCause.Dark, Darkness, ref best, ref cause, ref why);
            else if (light == LightLevel.Shadowy)
                Raise(CombatCalculationService.ConcealmentMissChance, SightCause.Shadowy, DimLight, ref best, ref cause, ref why);
        }
        // Hide from Undead (PHB p.241): total concealment from an undead that has not seen through the ward (D6).
        if (WardSaveLedger.IsHiddenFromUndead(viewer, subject))
            Raise(50, SightCause.Warded, "Hide from Undead", ref best, ref cause, ref why);
        // A gazer against a viewer that averts its eyes (20%) or has them shut (50%) (MM p.310; GazeRules.StanceMissChance).
        Raise(GazeRules.StanceMissChance(viewer, subject), SightCause.Averted, "Averted eyes", ref best, ref cause, ref why);
        return best;
    }

    /// <summary>
    /// The concealment of the zones in play (<see cref="SightZones"/>): total without a line of sight, else 20% from fog,
    /// sleet, darkness or a wall of fire that hides a part of the subject (PHB p.152).
    /// </summary>
    private static void RaiseByZones(CharacterController subject, SightQuery query, ref int best, ref SightCause cause, ref string why)
    {
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.Of(query.Viewer), to = CreatureLineOfEffect.Space.Of(subject);
        if (!SightZones.HasLineOfSight(from, to, out SightCause blocker, out string blockerName))
        {
            Raise(CombatCalculationService.TotalConcealmentMissChance, blocker, blockerName, ref best, ref cause, ref why);
            return;
        }
        if (best >= CombatCalculationService.ConcealmentMissChance)
            return;
        CreatureSenses senses = SenseRules.Of(query.Viewer);
        bool darkness = !query.IgnoreMagicalDarkness && !senses.SeesInMagicalDarkness && !OtherSenses.SeesTruly(query.Viewer, subject);
        if (SightZones.IsConcealed(from, to, query.Ranged, darkness, senses.LowLightBright, out SightCause source, out string name))
            Raise(CombatCalculationService.ConcealmentMissChance, source, name, ref best, ref cause, ref why);
        else if (SightZones.IsPartlyBehindOpaque(from, to, query.Ranged, out string wall))
            Raise(CombatCalculationService.ConcealmentMissChance, SightCause.Opaque, wall, ref best, ref cause, ref why);
    }

    /// <summary>Whether <paramref name="effect"/> is the mark a zone that touches sight keeps on a creature inside it (PersistentAreaEffect.SightEffect).</summary>
    private static bool IsZoneMark(ActiveSpellEffect effect)
        => effect.SourceAreaEffect != null && effect.SourceAreaEffect.SightEffect != SightEffect.None;

    /// <summary>Takes <paramref name="chance"/> and its source when it is higher than the best so far (PHB p.152: no stacking).</summary>
    private static void Raise(int chance, SightCause source, string name, ref int best, ref SightCause cause, ref string why)
    {
        if (chance <= best)
            return;
        best = chance;
        cause = source;
        why = name;
    }

    /// <summary>
    /// Whether <paramref name="subject"/> is invisible to <paramref name="viewer"/> (null: anybody with ordinary eyes, and
    /// outside its Invisibility Sphere): the one test of what invisibility gives, whatever it comes from (a spell, a sphere,
    /// Mislead, a ring): the sight tests, the attack and Hide bonuses, the denied Dexterity, the gaze (batch 17 step 3). Not
    /// so when a Glitterdust or Faerie Fire outline shows where it is, when it stands in an Invisibility Purge, or when the
    /// viewer sees the invisible, perceives it by blindsight or shares the only source that hides it. Whether there is a record at all is
    /// CharacterController.HasActiveInvisibilityEffect. Not for Blink, whose bearer is ethereal. Pure.
    /// </summary>
    public static bool IsInvisibleTo(CharacterController viewer, CharacterController subject)
        => subject != null && IsInvisible(subject, PlainQuery(viewer, subject)) && !OtherSenses.PerceivesByBlindsight(viewer, subject);

    private static bool IsInvisible(CharacterController subject, SightQuery query)
        => subject.HasActiveInvisibilityEffect && InvisibilityHides(subject, query);

    /// <summary>
    /// Whether <paramref name="subject"/> is invisible to <paramref name="viewer"/>, or hidden by Shadow Blend, for the Spot check
    /// against what cannot be seen (<see cref="NoticeRules"/>): the mastiff has no DC of its own, so the invisible's serve (DR14).
    /// Nothing else of invisibility holds for it.
    /// </summary>
    internal static bool IsInvisibleOrBlended(CharacterController viewer, CharacterController subject)
        => IsInvisibleTo(viewer, subject) || (subject != null && IsBlended(subject, PlainQuery(viewer, subject)));

    /// <summary>
    /// Whether Shadow Blend hides <paramref name="subject"/> (<see cref="NaturalHidingRules.ShadowBlends"/>). An outline of Faerie
    /// Fire takes it away as it does every like effect (PHB p.229); Glitterdust shows only the invisible (PHB p.236).
    /// </summary>
    private static bool IsBlended(CharacterController subject, SightQuery query)
        => !query.IgnoreInvisibility && !query.Outlined && NaturalHidingRules.ShadowBlends(subject, query.SubjectAt);

    private const string HidingName = "Hiding";

    /// <summary>Whether <paramref name="subject"/> hides from the query's viewer (<see cref="HidingRules.IsHiddenFrom"/>); its attack gives it away.</summary>
    private static bool IsHiding(CharacterController subject, SightQuery query)
        => subject.Hiding != null && !query.IgnoreHiding && !query.SubjectHasAttacked && HidingRules.IsHiddenFrom(query.Viewer, subject, query.SubjectAt);

    /// <summary>
    /// Whether the invisibility on <paramref name="subject"/> hides it from the query's viewer: nothing pierces or suppresses
    /// it, and one of its records hides it (each source by its own rule, InvisibilityEffectData.HidesFrom). True for a tracked
    /// effect that has no record.
    /// </summary>
    private static bool InvisibilityHides(CharacterController subject, SightQuery query)
    {
        if (query.IgnoreInvisibility || query.Outlined || subject.IsOutlinedByGlitterdust || (!query.OrdinaryEyes && OtherSenses.SeesInvisible(query.Viewer, subject, query.SubjectAt))
            || EffectService.IsInvisibilityPurged(subject))
            return false;
        IReadOnlyList<InvisibilityEffectData> records = subject.InvisibilityRecords;
        if (records.Count == 0)
            return true;
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].HidesFrom(query.Viewer, subject, query.SubjectAt) && !(query.SubjectHasAttacked && records[i].EndsByAttack))
                return true;
        }
        return false;
    }

    /// <summary>A darkness zone's mark on a creature inside it, or the tracked effect of a Darkness spell.</summary>
    private static bool IsMagicalDarkness(ActiveSpellEffect effect)
        => effect.SourceAreaEffect is DarknessAreaEffect || IsSpell(effect, SpellNames.DARKNESS) || IsSpell(effect, SpellNames.DEEPER_DARKNESS);

    /// <summary>The cause a visual <paramref name="effect"/> stands for, and its name for the log.</summary>
    private static SightCause CauseOf(ActiveSpellEffect effect, out string why)
    {
        why = !string.IsNullOrWhiteSpace(effect.ConcealmentSource) ? effect.ConcealmentSource
            : effect.Spell != null ? effect.Spell.Name
            : string.Empty;
        if (CharacterController.IsInvisibilityConcealmentEffect(effect))
            return SightCause.Invisible;
        if (IsMagicalDarkness(effect))
            return SightCause.MagicalDarkness;
        return IsSpell(effect, SpellNames.BLUR) ? SightCause.Blur : SightCause.Obscured;
    }

    private static bool IsSpell(ActiveSpellEffect effect, string spellId)
        => effect.Spell != null && string.Equals(effect.Spell.SpellId, spellId, StringComparison.Ordinal);
}
