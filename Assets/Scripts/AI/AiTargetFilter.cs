using System;
using System.Collections.Generic;

/// <summary>
/// Whom an AI-run creature may pick as a target at all (batch 17 step 6b; AI-049, AI-050): the one filter in front of every
/// chooser, whatever the chooser then prefers. Two questions, each asked alone where only one of them is the rule:
/// <list type="bullet">
/// <item><see cref="Notices"/>: does it know the creature is there? It sees it, or it remembers a square of it (what it heard,
/// spotted or felt; NoticeRules). A confused creature (PHB p.212; DR37) and a swarm (its damage is no attack on one creature, so
/// Sanctuary does not stop it; DR28) are asked only this.</item>
/// <item><see cref="MayAttack"/>: would it attack that creature? Not its charmer or master, the source of its fear, one whose
/// Sanctuary it failed to overcome, nor one behind a barrier that nothing or no summoned creature passes.</item>
/// </list>
/// <see cref="MayTarget"/> is both: AIService.SelectBestTarget, the defensive creature's weakest foe, a charmed creature's and a
/// summon's target. Which side the candidate is on is the chooser's to ask. Actor-agnostic; rolls nothing, writes nothing.
/// </summary>
public static class AiTargetFilter
{
    /// <summary>Whether <paramref name="npc"/> may choose <paramref name="candidate"/>, a living creature it has noticed and would attack.</summary>
    public static bool MayTarget(CharacterController npc, CharacterController candidate)
        => npc != null && npc != candidate && IsInPlay(candidate) && MayAttack(npc, candidate) && Notices(npc, candidate);

    /// <summary>
    /// Whether <paramref name="npc"/> knows that <paramref name="candidate"/> is there: it sees it, or it has a square to go by; or
    /// darkness blinds it and it flails at whoever is near (SquareAttackRules.StrikesAtRandom, DMG p.302). Its own side is not tracked, so a friend it does not see goes unnoticed. That it stands
    /// where it is remembered is not promised (TargetNumbers.BelievedSquareOf has the square).
    /// </summary>
    public static bool Notices(CharacterController npc, CharacterController candidate)
    {
        if (npc == null || !IsInPlay(candidate))
            return false;
        if (npc == candidate || SightRules.Sees(npc, candidate))
            return true;
        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();
        return (tracker != null && tracker.HasLastKnownPosition(candidate)) || SquareAttackRules.StrikesAtRandom(npc, candidate);
    }

    /// <summary>Whether nothing keeps <paramref name="npc"/> from attacking <paramref name="candidate"/>, noticed or not. A prediction: no save is rolled.</summary>
    public static bool MayAttack(CharacterController npc, CharacterController candidate)
    {
        if (npc == null || !IsInPlay(candidate))
            return false;

        // The charm link (PHB p.209; batch 13 step 20, D14) and the control link (DC5, batch 15 step 17): the shared
        // predicate the attack gate's Charm bit reads.
        if (CharmRules.RefusesToHarm(npc, candidate))
            return false;

        if (IsFrightenedOf(npc, candidate))
            return false;

        // Sanctuary (PHB p.274) and Hide from Undead (PHB p.241): a prediction, never a roll (AI-005, decision D6). A known
        // failed Sanctuary save against the casting excludes the target; an unrolled one only scores it lower
        // (AIService.GetPerceptionTargetingAdjustment), and the attack's commit rolls the save. A mindless undead acts as though
        // the creature under Hide from Undead is not there; for an intelligent one it is unseen until its save (Notices).
        if ((candidate.Stats.SanctuaryActive || candidate.Stats.HideFromUndeadActive) && WardSaveLedger.HasKnownFailure(npc, candidate))
            return false;

        // Otiluke's Resilient Sphere (PHB p.258; CMB-092): nothing passes its boundary.
        if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(npc, candidate))
            return false;

        // The protection barrier keeps a summoned creature's bodily contact out (PHB p.266): the shared gate's test
        // (owner 2026-10-29: no attack on a target it cannot hit).
        return !AttackLegality.IsSummonBarredAttempt(npc, candidate, DirectAttackKind.Weapon, null);
    }

    /// <summary>
    /// Whether <paramref name="candidate"/> is the source of a fear on <paramref name="npc"/>. An AI choice, no rule: an AI-run
    /// creature leaves the source alone, and does not go looking for it, even while its fear is at rest (FlightRules.IsFearAtRest),
    /// when it may act as it wants (DMG p.294) and a PC may attack the source.
    /// </summary>
    internal static bool IsFrightenedOf(CharacterController npc, CharacterController candidate)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !npc.HasCondition(CombatConditionType.Frightened))
            return false;

        List<ConditionService.ActiveCondition> active = gm.GetActiveConditions(npc);
        for (int i = 0; active != null && i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Frightened)
                continue;

            CharacterController source = condition.Source;
            if (source == null && condition.Data is FrightenedConditionData fearData)
                source = fearData.Caster;

            if (source != null ? source == candidate
                : !string.IsNullOrWhiteSpace(condition.SourceName) && string.Equals(condition.SourceName, candidate.Stats.CharacterName, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static bool IsInPlay(CharacterController c) => c != null && c.Stats != null && !c.Stats.IsDead;
}
