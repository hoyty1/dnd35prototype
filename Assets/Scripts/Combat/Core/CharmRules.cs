using System;
using System.Collections.Generic;

/// <summary>
/// The charm link (batch 13 step 20, decision D14; explicit RAW, PHB p.209 Charm Person, Charm Monster on the same page):
/// a charmed creature regards its charmer as a trusted friend and ally, so it makes no attack, hostile maneuver or hostile
/// spell against it, and no attack of opportunity either (an attack of opportunity is an attack: delegated RAW reading
/// 2026-10-29, D14). One pure predicate for every creature, PC or NPC: the shared direct-attack gate
/// (AttackLegality, <see cref="AttackLegalityChecks.Charm"/>), the attack-of-opportunity gates (ThreatSystem), the AI's
/// target choice (AIService.SelectBestTarget) and the legal set (ActorActionSet) all read it. No dice, no log.
/// </summary>
public static class CharmRules
{
    /// <summary>
    /// True when <paramref name="charmed"/> is charmed by <paramref name="candidate"/>: one of its Charmed conditions has
    /// the candidate as its source (the condition's source, else the charm payload's caster, else the source's name when
    /// neither resolves to a creature).
    /// </summary>
    public static bool IsCharmedBy(CharacterController charmed, CharacterController candidate)
    {
        if (charmed == null || candidate == null || charmed == candidate || charmed.Stats == null)
            return false;
        if (!charmed.HasCondition(CombatConditionType.Charmed))
            return false;

        GameManager gm = GameManager.Instance;
        if (gm == null)
            return IsCharmedByName(charmed, candidate);

        List<ConditionService.ActiveCondition> active = gm.GetActiveConditions(charmed);
        if (active == null || active.Count == 0)
            return false;

        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Charmed)
                continue;
            // A ward against control suppresses the charm while it lasts (PHB p.266; R15, batch 15 step 17).
            if (ControlWardRules.IsSuppressed(charmed, ControlWardRules.CharmSourceSpellId(condition.SourceId, condition.Data)))
                continue;

            CharacterController source = condition.Source;
            if (source == null && condition.Data is CharmedConditionData charmData)
                source = charmData.Caster;

            if (source != null && source == candidate)
                return true;

            if (source == null
                && !string.IsNullOrWhiteSpace(condition.SourceName)
                && candidate.Stats != null
                && string.Equals(condition.SourceName, candidate.Stats.CharacterName, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Without a GameManager (an edit-mode suite): a Charmed condition on the creature's own list naming the candidate.</summary>
    private static bool IsCharmedByName(CharacterController charmed, CharacterController candidate)
    {
        List<StatusEffect> effects = charmed.GetActiveConditions();
        if (effects == null || candidate.Stats == null)
            return false;
        for (int i = 0; i < effects.Count; i++)
        {
            StatusEffect effect = effects[i];
            if (effect != null && ConditionRules.Normalize(effect.Type) == CombatConditionType.Charmed
                && string.Equals(effect.SourceName, candidate.Stats.CharacterName, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when <paramref name="creature"/> is under a charm that holds now: a Charmed condition that no ward against control
    /// suppresses (PHB p.266; R15, batch 15 step 17 review) and whose charmer has not gone with an earlier fight (gameplay
    /// loop step 28, R13). Under any other charm a creature acts freely.
    /// </summary>
    public static bool HasUnsuppressedCharm(CharacterController creature)
    {
        if (creature == null || creature.Stats == null || !creature.HasCondition(CombatConditionType.Charmed))
            return false;
        GameManager gm = GameManager.Instance;
        List<ConditionService.ActiveCondition> active = gm != null ? gm.GetActiveConditions(creature) : null;
        if (active == null || active.Count == 0)
            return true; // the flag alone, with no record to read a source spell from: not suppressible
        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Charmed)
                continue;
            if (condition.SourceGone)
                continue;
            if (!ControlWardRules.IsSuppressed(creature, ControlWardRules.CharmSourceSpellId(condition.SourceId, condition.Data)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when <paramref name="actor"/> makes no attack, hostile maneuver or hostile spell on <paramref name="candidate"/>:
    /// it is charmed by it (<see cref="IsCharmedBy"/>, PHB p.209) or obeys it through a control link (Dominate Person,
    /// Dominate Animal, Command Undead; <see cref="ControlWardRules.IsControlledBy"/>; DC5, batch 15 step 17). Both are
    /// off while a ward suppresses them (PHB p.266). The predicate of the shared attack gate's Charm bit and of every
    /// reader of the charm link.
    /// </summary>
    public static bool RefusesToHarm(CharacterController actor, CharacterController candidate)
        => IsCharmedBy(actor, candidate) || ControlWardRules.IsControlledBy(actor, candidate);

    /// <summary>The refusal text for <see cref="RefusesToHarm"/>: the charm's, else the control link's.</summary>
    public static string RefusalFor(CharacterController actor, CharacterController candidate)
        => IsCharmedBy(actor, candidate) ? Refusal(actor, candidate) : ControlWardRules.Refusal(actor, candidate);

    /// <summary>The refusal text of an attack on the charmer (PHB p.209).</summary>
    public static string Refusal(CharacterController charmed, CharacterController charmer)
        => $"{Name(charmed)} is charmed by {Name(charmer)} and makes no attack on its charmer (PHB p.209)";

    private static string Name(CharacterController c) => c != null && c.Stats != null ? c.Stats.CharacterName : "the creature";
}
