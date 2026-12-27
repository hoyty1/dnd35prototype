using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Invisibility Sphere — D&D 3.5e PHB p.245 (Bard 3, Sorcerer/Wizard 3).
///
/// Illusion (Glamer). Range Personal or Touch. Area: 10-ft.-radius emanation
/// centered on the recipient. Duration: 1 min/level (D). Will negates
/// (harmless). SR: Yes (harmless).
///
/// MECHANICS:
///   • At cast time, every creature within the 10-ft emanation (including the
///     recipient) becomes invisible — granted total concealment (50% miss
///     chance), +2 to attack rolls, opponents lose Dex bonus to AC.
///   • The emanation moves with the recipient (mobile emanation).
///   • A creature that LEAVES the emanation immediately becomes visible
///     (the spell ends for that creature).
///   • Creatures that ENTER the emanation after the spell was cast do NOT
///     become invisible.
///   • If any AFFECTED creature OTHER THAN the recipient attacks, only that
///     creature becomes visible.
///   • If the RECIPIENT attacks, the entire spell ends and ALL affected
///     creatures become visible at once.
///
/// IMPLEMENTATION:
///   - Inherits from EmanationEffectData: the centre is the recipient, the radius 2 squares (10 ft).
///   - Each member carries a record of invisibility of its own that names this sphere (InvisibilityEffectData.Sphere).
///     <see cref="Hides"/> says whom it hides from whom, SightRules.IsInvisibleTo reads it.
///   - A member that leaves the area loses its record at once (<see cref="OnCreatureMoved"/>: every step of a move, a
///     5-foot step, forced movement, a teleport, a change of height), so coming back does not hide it again (SPL-430).
///   - An attack ends the record or the sphere (<see cref="EndByAttackOf"/>, called by BreakInvisibility).
///   - The sphere ends with the spell's tracked effect on the recipient (StatusEffectManager, <see cref="EndFor"/>).
/// </summary>
[System.Serializable]
public class InvisibilitySphereEffect : EmanationEffectData
{
    // ═══════════════════════════════════════════════════════════════════
    //  CONSTANTS
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>10-ft radius emanation (10 ft / 5 ft per square = 2 squares).</summary>
    public const int SphereRadiusSquares = 2;

    /// <summary>Display radius in feet (for UI / logs).</summary>
    public const float SphereRadiusFeet = 10f;

    // ═══════════════════════════════════════════════════════════════════
    //  STATE
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>Initially-affected creatures (those made invisible at cast time).</summary>
    [System.NonSerialized] public List<CharacterController> InitiallyAffectedCreatures = new List<CharacterController>();

    /// <summary>True once <see cref="EndForAll"/> has run, to make further calls idempotent.</summary>
    [System.NonSerialized] public bool HasEnded;

    // ═══════════════════════════════════════════════════════════════════
    //  CONSTRUCTION
    // ═══════════════════════════════════════════════════════════════════

    public InvisibilitySphereEffect()
    {
        RadiusSquares = SphereRadiusSquares;
        RadiusFeet = SphereRadiusFeet;
        SourceSpellId = SpellNames.INVISIBILITY_SPHERE;
    }

    /// <summary>
    /// Factory that prepares a fully wired Invisibility Sphere emanation.
    /// </summary>
    public static InvisibilitySphereEffect Create(
        CharacterController recipient,
        CharacterController caster,
        int durationRounds,
        int casterLevel)
    {
        var sphere = new InvisibilitySphereEffect
        {
            CenterCreature = recipient,
            RemainingRounds = Mathf.Max(1, durationRounds),
            CasterLevel = Mathf.Max(1, casterLevel),
            CasterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : string.Empty,
        };
        return sphere;
    }

    // ═══════════════════════════════════════════════════════════════════
    //  EMANATION BASE OVERRIDES
    // ═══════════════════════════════════════════════════════════════════

    public override string GetEffectName() => "Invisibility Sphere";

    /// <summary>
    /// Called when a creature enters the area DURING refresh ticks.
    /// Per PHB: New creatures entering the area do NOT become invisible.
    /// </summary>
    public override void OnCreatureEntersArea(CharacterController creature)
    {
        // Intentionally no-op: only initially-affected creatures get invisibility.
    }

    /// <summary>
    /// Called when an initially-affected creature leaves the emanation.
    /// They become visible immediately and are removed from the affected list.
    /// </summary>
    public override void OnCreatureLeavesArea(CharacterController creature)
    {
        if (creature == null)
            return;

        // Only initially-affected creatures had invisibility from this sphere.
        if (!InitiallyAffectedCreatures.Contains(creature))
            return;

        InitiallyAffectedCreatures.Remove(creature);
        ClearSphereInvisibilityOn(creature, "stepped out of the sphere");
    }

    public override void ApplyEffectsToCreature(CharacterController creature)
    {
        // No-op: per-creature invisibility is set up at cast time by ApplyInitialAffectedCreatures.
    }

    public override void RemoveEffectsFromCreature(CharacterController creature)
    {
        if (creature == null)
            return;

        ClearSphereInvisibilityOn(creature, "spell ended");
    }

    // ═══════════════════════════════════════════════════════════════════
    //  PUBLIC API
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// At cast time, capture every creature currently in the emanation
    /// (allies, enemies, the recipient itself) and apply per-creature
    /// invisibility tagged as belonging to this sphere.
    /// </summary>
    /// <param name="allCharacters">All characters to consider for area membership.</param>
    public void ApplyInitialAffectedCreatures(List<CharacterController> allCharacters)
    {
        InitiallyAffectedCreatures.Clear();

        if (allCharacters == null || allCharacters.Count == 0)
        {
            // Always include the recipient even if no other characters were supplied.
            if (CenterCreature != null && !CenterCreature.IsDead)
                ApplySphereInvisibilityTo(CenterCreature, isRecipient: true);
            return;
        }

        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController creature = allCharacters[i];
            if (creature == null || creature.IsDead)
                continue;

            if (!IsCreatureInArea(creature))
                continue;

            ApplySphereInvisibilityTo(creature, isRecipient: creature == CenterCreature);
        }

        // Defensive: ensure the recipient is always tracked.
        if (CenterCreature != null && !CenterCreature.IsDead && !InitiallyAffectedCreatures.Contains(CenterCreature))
            ApplySphereInvisibilityTo(CenterCreature, isRecipient: true);
    }

    /// <summary>
    /// Refresh per-tick: prune creatures that have left the emanation and
    /// remove their invisibility. Does NOT add new creatures (per PHB).
    /// </summary>
    public void RefreshMembership()
    {
        if (HasEnded)
            return;

        // Iterate over a snapshot because OnCreatureLeavesArea mutates the list.
        var snapshot = new List<CharacterController>(InitiallyAffectedCreatures);
        for (int i = 0; i < snapshot.Count; i++)
        {
            CharacterController c = snapshot[i];
            if (c == null)
            {
                InitiallyAffectedCreatures.Remove(c);
                continue;
            }

            // A dead member stays listed: its record ends as the others do, with the sphere or outside its area.
            if (!IsCreatureInArea(c))
                OnCreatureLeavesArea(c);
        }
    }

    /// <summary>
    /// Ends invisibility for one specific affected creature without ending
    /// the entire sphere. Used when an affected creature OTHER THAN the
    /// recipient attacks.
    /// </summary>
    public bool EndForCreature(CharacterController creature, string reason = "attacked")
    {
        if (creature == null || HasEnded)
            return false;

        if (!InitiallyAffectedCreatures.Contains(creature))
            return false;

        InitiallyAffectedCreatures.Remove(creature);
        ClearSphereInvisibilityOn(creature, reason);
        return true;
    }

    /// <summary>
    /// Ends the sphere for ALL initially-affected creatures and marks the
    /// emanation as expired (so GameManager's tick will purge it).
    /// Used when the recipient attacks, the duration expires, or it is
    /// dispelled/dismissed.
    /// </summary>
    public void EndForAll(string reason = "spell ended")
    {
        if (HasEnded)
            return;

        HasEnded = true;
        IsActive = false;

        // Snapshot to avoid mutation during iteration.
        var snapshot = new List<CharacterController>(InitiallyAffectedCreatures);
        for (int i = 0; i < snapshot.Count; i++)
        {
            CharacterController c = snapshot[i];
            if (c != null)
                ClearSphereInvisibilityOn(c, reason);
        }
        InitiallyAffectedCreatures.Clear();

        RemainingRounds = 0; // mark expired so emanation tick removes us
    }

    /// <summary>
    /// <paramref name="attacker"/>, a member, attacked (PHB p.245): the recipient's attack ends the sphere for everyone, its
    /// tracked effect included; another member's attack ends it for that member alone. Returns true when it ended something.
    /// </summary>
    public bool EndByAttackOf(CharacterController attacker, string reason = "attacked")
    {
        if (attacker == null || HasEnded)
            return false;
        if (attacker != CenterCreature)
            return EndForCreature(attacker, reason);

        EndForAll(reason);
        // Also the recipient's tracked effect, so the duration bar and the dismiss button clear at once.
        attacker.StatusEffectManager?.RemoveEffectsBySpellId(SpellNames.INVISIBILITY_SPHERE);
        return true;
    }

    /// <summary>Ends every sphere centred on <paramref name="recipient"/>: its tracked effect ended (expiry, dispel, dismissal, rest).</summary>
    public static void EndFor(CharacterController recipient, string reason)
    {
        if (recipient == null)
            return;
        List<InvisibilitySphereEffect> spheres = EffectService.GetActiveEmanationsOfType<InvisibilitySphereEffect>();
        for (int i = 0; i < spheres.Count; i++)
        {
            if (spheres[i].CenterCreature == recipient)
                spheres[i].EndForAll(reason);
        }
    }

    /// <summary>
    /// <paramref name="mover"/> stands in a new square or at a new height, by any kind of movement: a sphere it has left ends
    /// for it, and a sphere it carries ends for the members it left behind (PHB p.245; SPL-430).
    /// </summary>
    public static void OnCreatureMoved(CharacterController mover)
    {
        if (mover == null || !mover.HasActiveInvisibilityEffect)
            return; // the recipient and every member carry a record
        foreach (InvisibilityEffectData record in new List<InvisibilityEffectData>(mover.InvisibilityRecords))
            record.Sphere?.RefreshMembership();
    }

    /// <summary>An unregistered sphere (its recipient's slot reused, the fight over) hides nobody any more; no log line.</summary>
    public override void OnUnregistered() => EndForAll(null);

    /// <summary>The members' records show the rounds the spell has left (the area is kept one round longer than the spell).</summary>
    protected override void OnTick()
    {
        for (int i = 0; i < InitiallyAffectedCreatures.Count; i++)
        {
            InvisibilityEffectData record = RecordOf(InitiallyAffectedCreatures[i]);
            if (record != null)
                record.DurationRemainingRounds = Mathf.Max(0, RemainingRounds - 1);
        }
    }

    private InvisibilityEffectData RecordOf(CharacterController creature)
    {
        if (creature == null)
            return null;
        for (int i = 0; i < creature.InvisibilityRecords.Count; i++)
        {
            if (creature.InvisibilityRecords[i].Sphere == this)
                return creature.InvisibilityRecords[i];
        }
        return null;
    }

    /// <summary>
    /// True if the supplied creature is currently invisible because of THIS
    /// sphere (i.e. is in the initially-affected list and still in the area).
    /// </summary>
    public bool IsCreatureAffected(CharacterController creature)
    {
        if (HasEnded || creature == null)
            return false;

        return InitiallyAffectedCreatures.Contains(creature) && IsCreatureInArea(creature);
    }

    /// <summary>
    /// Whether this sphere hides <paramref name="subject"/>, whose record of it is asked about, from <paramref name="viewer"/>
    /// (null: a creature outside): not once the subject is out of the area, and not from another member, for members see each
    /// other normally (PHB p.245; SPL-431). Read through <see cref="InvisibilityEffectData.HidesFrom"/>. Pure: it ends nothing.
    /// </summary>
    internal bool Hides(CharacterController subject, CharacterController viewer)
        => !HasEnded && IsCreatureInArea(subject) && !IsCreatureAffected(viewer);

    // ═══════════════════════════════════════════════════════════════════
    //  INTERNAL HELPERS
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Apply per-creature invisibility tagged with this sphere's spell id.
    /// </summary>
    /// <param name="creature">Target creature.</param>
    /// <param name="isRecipient">Whether the creature is the sphere's center.</param>
    private void ApplySphereInvisibilityTo(CharacterController creature, bool isRecipient)
    {
        if (creature == null || creature.IsDead)
            return;

        // BreaksOnAttack is false because CharacterController.BreakInvisibility hands a sphere's record to
        // EndByAttackOf: the recipient's attack ends the sphere for all, another member's only its own invisibility.
        var data = new InvisibilityEffectData
        {
            IsInvisible = true,
            DurationRemainingRounds = Mathf.Max(1, RemainingRounds),
            IsMoving = false,
            BreaksOnAttack = false,
            IsDismissible = true,
            ConcealmentMissChance = 50,
            HideBonusMoving = 20,
            HideBonusStationary = 40,
            SourceType = InvisibilitySourceType.Spell,
            SourceSpellId = SpellNames.INVISIBILITY_SPHERE,
            SourceName = "Invisibility Sphere",
            Sphere = this,
        };

        CharacterController casterRef = CenterCreature; // best caster reference we have without a separate field
        data.SetCaster(casterRef);

        creature.ApplyInvisibilityEffectData(data);

        if (!InitiallyAffectedCreatures.Contains(creature))
            InitiallyAffectedCreatures.Add(creature);

        Debug.Log($"[InvisibilitySphere] {creature.Stats?.CharacterName} becomes invisible inside {GetEffectName()}{(isRecipient ? " (recipient/center)" : string.Empty)}.");
    }

    /// <summary>
    /// Ends this sphere's record on a creature; its invisibility from any other source stays. A null
    /// <paramref name="reason"/> logs nothing.
    /// </summary>
    private void ClearSphereInvisibilityOn(CharacterController creature, string reason)
    {
        if (RecordOf(creature) == null)
            return;

        creature.DropInvisibilityRecords(r => r.Sphere == this);
        if (reason == null)
            return;

        string actorName = creature.Stats != null ? creature.Stats.CharacterName : creature.name;
        GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("👁", $"{PartyLog.Who(creature, actorName)}'s Invisibility Sphere fades ({reason})."));
    }
}
