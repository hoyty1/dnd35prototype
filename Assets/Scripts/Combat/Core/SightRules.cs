// ============================================================================
// SightRules.cs: the one sight rule, "does A see B, and how well?"
//
// Batch 17 step 2 (docs/designs/fair_sight_batch17.md, "One sight rule"; readings R1 and R2). One actor-agnostic rule for
// PCs and NPCs: CharacterController.CanVisuallyPerceive is its Sees, the visual part of CharacterController.GetMissChance
// its Concealment. Step 2 moved both tests here without changing an answer, their known gaps included (the issues named
// below), and Tests.Combat.SightRulesGoldenTests compares them with a copy of the old code. A later step that corrects a
// gap does it here and names its cause in that suite. Step 3 made it the only sight test: CharacterController.CanSee, which
// asked for a miss chance below 50%, is gone. Step 4: fog, sleet, a wall of fire and magical darkness are judged by lines
// between the two spaces (SightZones.cs), not by which creature stands in them.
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
    /// <summary>The viewer averts its eyes from the subject's gaze, or has them shut (MM p.310).</summary>
    Averted,
    /// <summary>A Blur spell (PHB p.206).</summary>
    Blur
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

    internal SightLook(bool sees, int concealment, SightCause cause, string why)
    {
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
    /// <summary>The subject counts as outlined by Faerie Fire (PHB p.229), whether it is or not.</summary>
    public bool Outlined;
    /// <summary>As if no Darkness or Deeper Darkness were in play.</summary>
    public bool IgnoreMagicalDarkness;
    /// <summary>As if no Blur spell were on the subject (a sneak attacker with True Seeing, PHB p.206; <see cref="PrecisionRules"/>).</summary>
    public bool IgnoreBlur;
    /// <summary>As if the subject had just attacked: without the invisibility its attack ends (PHB p.245; InvisibilityEffectData.EndsByAttack).</summary>
    public bool SubjectHasAttacked;
}

/// <summary>
/// The one sight rule (batch 17 step 2). It never reads IsControllable, rolls nothing and writes nothing.
/// <para>Everything has total concealment from a blinded viewer (50%; PHB p.152, DMG p.300; step 3).</para>
/// <para>What the areas in play do to a look is <see cref="SightZones"/>' (batch 17 step 4): fog, sleet and a wall of fire can take
/// the line of sight away (<see cref="HasLineOfSight"/>), and they and magical darkness can conceal.</para>
/// <para>Known gap: ordinary light does not exist (CMB-342, step 5).</para>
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
        SightCause unseen = WhyUnseen(subject, query, out string unseenWhy);
        int concealment = VisualConcealment(subject, query, out SightCause concealedBy, out string concealedWhy);
        return unseen == SightCause.None
            ? new SightLook(true, concealment, concealedBy, concealedWhy)
            : new SightLook(false, concealment, unseen, unseenWhy);
    }

    /// <summary>The Sees of <see cref="Look(CharacterController, CharacterController)"/> alone, without working out the concealment.</summary>
    internal static bool Sees(CharacterController viewer, CharacterController subject)
        => WhyUnseen(viewer, subject, out _) == SightCause.None;

    /// <summary>
    /// Why <paramref name="viewer"/> does not see <paramref name="subject"/> (None: it does) and that cause's name, without
    /// working out the concealment (batch 17 step 3b: an attacker its target does not see, <see cref="UnseenAttacker"/>).
    /// </summary>
    internal static SightCause WhyUnseen(CharacterController viewer, CharacterController subject, out string why)
    {
        why = string.Empty;
        return subject == null ? SightCause.NotInPlay : WhyUnseen(subject, PlainQuery(viewer, subject), out why);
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
    /// The percent concealment that fog, sleet or magical darkness gives <paramref name="subject"/> from
    /// <paramref name="viewer"/> where they stand, 0 to 20, by the lines a ranged attack would take (PHB p.152): the chance to
    /// need no save against a gaze (DMG p.294; GazeRules). Blur, Displacement, Blink, a wall and averted eyes are not in it.
    /// Whether the viewer sees the subject at all is the caller's question (DR41).
    /// </summary>
    internal static int ObscuredPercent(CharacterController viewer, CharacterController subject, out string why)
    {
        why = string.Empty;
        if (viewer == null || subject == null || viewer == subject || !SightZones.Any)
            return 0;
        return SightZones.IsConcealed(CreatureLineOfEffect.Space.Of(viewer), CreatureLineOfEffect.Space.Of(subject), ranged: true,
            darkness: MeetsMagicalDarkness(viewer), out _, out why) ? CombatCalculationService.ConcealmentMissChance : 0;
    }

    /// <summary>Whether magical darkness conceals anything from <paramref name="viewer"/>: not from a creature that sees in it (a devil, MM p.51).</summary>
    internal static bool MeetsMagicalDarkness(CharacterController viewer) => !SenseRules.Of(viewer).SeesInMagicalDarkness;

    /// <summary>
    /// Whether <paramref name="creature"/> stands in darkness it cannot see through and is in effect blinded (DMG p.302;
    /// reading R4 of the plan). Nothing in the game is that dark yet, so never (CMB-342); batch 17 step 5 answers it here for
    /// what follows the creature itself (DR2), its Dexterity bonus to AC (<see cref="UnseenAttacker"/>). Whether it can see one
    /// other creature is <see cref="IsHiddenByDarkness"/>.
    /// </summary>
    public static bool IsBlindedByDarkness(CharacterController creature) => false;

    /// <summary>
    /// Whether darkness keeps <paramref name="viewer"/> from seeing <paramref name="subject"/> (DMG p.302), judged for the pair
    /// (DR1, DR2): a viewer in the dark sees a lit foe, and one in the light does not see a foe in the dark. Never yet, as
    /// <see cref="IsBlindedByDarkness"/>; batch 17 step 5 answers it here with the darkness that <see
    /// cref="Look(CharacterController, CharacterController)"/> then knows. Read by the favored enemy bonus (<see cref="PrecisionRules"/>).
    /// </summary>
    public static bool IsHiddenByDarkness(CharacterController viewer, CharacterController subject) => false;

    /// <summary>
    /// Whether <paramref name="attacker"/> may aim an attack at <paramref name="target"/> as a creature: it sees it, or it is
    /// blinded and strikes blind at every foe it could attack if it saw nothing amiss. The second half is a stopgap of
    /// batch 17 step 3, so a blinded creature keeps its targets until an attack can name a square (steps 8 and 8b); those
    /// steps delete it. It leaves out a creature Hide from Undead hides from the attacker and, for shut eyes, the gazers they
    /// are shut against, as before step 3.
    /// </summary>
    internal static bool SeesOrStrikesBlind(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null)
            return false;
        if (Sees(attacker, target))
            return true;
        return target.Stats != null && !target.Stats.IsDead
            && attacker.HasCondition(CombatConditionType.Blinded)
            && !WardSaveLedger.IsHiddenFromUndead(attacker, target)
            && GazeRules.StanceMissChance(attacker, target) < CombatCalculationService.TotalConcealmentMissChance;
    }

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
        if (viewer != null && viewer.HasCondition(CombatConditionType.Blinded))
            return 0;
        if (effect.MissChanceAgainstRangedOnly && !ranged)
            return 0;
        if (effect.MissChanceAgainstMeleeOnly && ranged)
            return 0;

        return Mathf.Clamp(effect.MissChance, 0, 100);
    }

    /// <summary>Why the query's viewer does not see <paramref name="subject"/> (None: it does), and that cause's name.</summary>
    private static SightCause WhyUnseen(CharacterController subject, SightQuery query, out string why)
    {
        why = string.Empty;
        CharacterController viewer = query.Viewer;
        if (subject.Stats == null || subject.Stats.IsDead)
        {
            why = "Not in play";
            return SightCause.NotInPlay;
        }
        if (viewer == subject)
            return SightCause.None;
        if (viewer != null && viewer.HasCondition(CombatConditionType.Blinded))
        {
            why = "Blinded";
            return SightCause.Blinded;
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

        StatusEffectManager effects = subject.StatusEffectManager;
        for (int i = 0; effects != null && effects.ActiveEffects != null && i < effects.ActiveEffects.Count; i++)
        {
            ActiveSpellEffect effect = effects.ActiveEffects[i];
            if (effect == null || effect.MissChance <= 0 || !IsVisual(effect) || (query.IgnoreMagicalDarkness && IsMagicalDarkness(effect)))
                continue;

            bool hides = CharacterController.IsInvisibilityConcealmentEffect(effect)
                ? InvisibilityHides(subject, query)
                // Any other effect that gives total concealment hides its bearer (PHB p.152).
                : effect.IsTotalConcealment || EffectMissChance(effect, subject, viewer, ranged: false) >= 50;
            if (hides)
                return CauseOf(effect, out why);
        }
        if (viewer != null && SightZones.Any
            && !SightZones.HasLineOfSight(CreatureLineOfEffect.Space.Of(viewer), CreatureLineOfEffect.Space.Of(subject), out SightCause cause, out why))
            return cause;
        return SightCause.None;
    }

    /// <summary>The best visual concealment of <paramref name="subject"/> against the query's viewer (0: none) and its source.</summary>
    private static int VisualConcealment(CharacterController subject, SightQuery query, out SightCause cause, out string why)
    {
        int best = 0;
        cause = SightCause.None;
        why = string.Empty;
        CharacterController viewer = query.Viewer;

        StatusEffectManager effects = subject.StatusEffectManager;
        if (effects != null && effects.ActiveEffects != null)
        {
            for (int i = 0; i < effects.ActiveEffects.Count; i++)
            {
                ActiveSpellEffect effect = effects.ActiveEffects[i];
                if (effect == null || effect.MissChance <= 0 || !IsVisual(effect) || (query.IgnoreMagicalDarkness && IsMagicalDarkness(effect)))
                    continue;
                // See Invisibility, an outline and a purge take away the concealment of invisibility; a Faerie Fire outline
                // Blur's too (PHB p.229). Fog, mist and magical darkness of 2nd level or higher keep theirs.
                if (CharacterController.IsInvisibilityConcealmentEffect(effect) && !InvisibilityHides(subject, query))
                    continue;
                if (query.Outlined && CharacterController.FaerieFireNegatesConcealment(effect))
                    continue;
                if (query.IgnoreBlur && IsSpell(effect, SpellNames.BLUR))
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
        if (IsInvisible(subject, query) && (viewer == null || !viewer.HasCondition(CombatConditionType.Blinded)))
        {
            InvisibilityEffectData record = subject.ActiveInvisibilityEffect;
            Raise(record.ConcealmentMissChance, SightCause.Invisible, record.SourceName, ref best, ref cause, ref why);
        }

        if (viewer == null)
            return best;

        // Whoever is blinded has no line of sight to anyone, so everyone else has total concealment from it (PHB p.152, DMG p.300).
        if (viewer != subject && viewer.HasCondition(CombatConditionType.Blinded))
            Raise(CombatCalculationService.TotalConcealmentMissChance, SightCause.Blinded, "Blinded", ref best, ref cause, ref why);
        // Fog, sleet, a wall of fire and magical darkness, by the lines between the two (batch 17 step 4; a blinded viewer's
        // 50% is all there is).
        else if (viewer != subject && SightZones.Any)
            RaiseByZones(subject, query, ref best, ref cause, ref why);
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
        bool darkness = !query.IgnoreMagicalDarkness && MeetsMagicalDarkness(query.Viewer);
        if (SightZones.IsConcealed(from, to, query.Ranged, darkness, out SightCause source, out string name))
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
    /// viewer sees the invisible or shares the only source that hides it. Whether there is a record at all is
    /// CharacterController.HasActiveInvisibilityEffect. Not for Blink, whose bearer is ethereal. Pure.
    /// </summary>
    public static bool IsInvisibleTo(CharacterController viewer, CharacterController subject)
        => subject != null && IsInvisible(subject, PlainQuery(viewer, subject));

    private static bool IsInvisible(CharacterController subject, SightQuery query)
        => subject.HasActiveInvisibilityEffect && InvisibilityHides(subject, query);

    /// <summary>
    /// Whether the invisibility on <paramref name="subject"/> hides it from the query's viewer: nothing pierces or suppresses
    /// it, and one of its records hides it (each source by its own rule, InvisibilityEffectData.HidesFrom). True for a tracked
    /// effect that has no record.
    /// </summary>
    private static bool InvisibilityHides(CharacterController subject, SightQuery query)
    {
        if (query.Outlined || subject.IsOutlinedByGlitterdust || (query.Viewer != null && query.Viewer.CanSeeInvisible(subject))
            || EffectService.IsInvisibilityPurged(subject))
            return false;
        IReadOnlyList<InvisibilityEffectData> records = subject.InvisibilityRecords;
        if (records.Count == 0)
            return true;
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].HidesFrom(query.Viewer, subject) && !(query.SubjectHasAttacked && records[i].EndsByAttack))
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
