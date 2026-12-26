using System.Collections.Generic;

/// <summary>
/// The Delay special initiative action (combat basics step 15, CMB-029; PHB p.160, Table 8-2; design choice D2, reading
/// R3), the same rule for every creature, PC or NPC. A creature that has taken no action on its turn may delay: it takes no
/// action now and acts right after a creature it names in the initiative order, this round when that creature comes later,
/// the next round when it already acted (TurnService.BeginDelay). Its new initiative count is the count it acts on
/// (TurnService.MoveInInitiative keeps its entry and its d20). Acting in the next round before its regular turn raises its
/// count and takes that round's regular action; if its own count comes up first, the delayed action is lost and it takes its
/// regular turn (it may delay again). It cannot interrupt another creature's action: it acts between turns. Its own turn
/// events move with it (its end-of-turn effects come at the end of the delayed turn, or just before its next turn starts
/// when it takes no delayed turn in the round of the delay, TurnService.OnSuspendedTurnClosing; its turn starts at the new
/// count from the next round on; a resumed turn re-runs perception and the compulsion pass); the durations anchored to its
/// old count stay there (R3). The AI never delays (D3); the PC's
/// Delay button and the harness's Step.Delay take the catalog's delay entry (DelayActionExecutor).
/// </summary>
public static class DelayRules
{
    /// <summary>
    /// True when <paramref name="actor"/> has spent any action or moved this turn (PHB p.160: a delayer takes no action),
    /// a quickened spell (a free action that sets only its once-a-round flag, reset each round; a creature casts only on its
    /// own turn, so a set flag at its turn means it cast this turn; step 15 review) included. An attack of opportunity
    /// made while it waited is no action of its turn (PHB p.137): GameManager.OnDelayedTurnResumed clears the attack flag.
    /// </summary>
    public static bool HasActedThisTurn(CharacterController actor)
    {
        if (actor == null)
            return false;
        ActionEconomy act = actor.Actions;
        if (act != null && (act.StandardActionUsed || act.MoveActionUsed || act.FullRoundActionUsed || act.SwiftActionUsed
                            || act.StandardConvertedToMove || act.HasMoved5Ft))
            return true;
        if (actor.Spellcasting != null && actor.Spellcasting.HasCastQuickenedSpellThisRound)
            return true;
        return actor.HasMovedThisTurn || actor.HasTakenFiveFootStep || actor.HasAttackedThisTurn;
    }

    /// <summary>
    /// Whether <paramref name="actor"/> may delay now: alive and able to act, in a fight (<paramref name="turns"/> active),
    /// on its own turn, with no action taken yet, no compulsion deciding its turn (confused, suggested, compelled to flee:
    /// the compulsion is rolled for this turn; delegated RAW reading 2026-12-20), and another living combatant to act
    /// after (<see cref="Choices"/>).
    /// </summary>
    public static Legality StartRefusal(CharacterController actor, TurnService turns)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor))
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (turns == null || !turns.IsCombatActive || turns.GetInitiative(actor) == null)
            return Legality.Refused(LegalityBar.Other, "not in an initiative order");
        if (!turns.IsCurrentTurnOf(actor) || turns.VacatedTurnOwner != null)
            return Legality.Refused(LegalityBar.Action, "only on its own turn (PHB p.160)");
        if (HasActedThisTurn(actor))
            return Legality.Refused(LegalityBar.Action, "it has already acted this turn (PHB p.160: a delaying creature takes no action)");
        if (ConditionRules.DeniesAllActions(actor))
            return Legality.Refused(LegalityBar.Condition, "it can take no action");
        TurnCompulsion compulsion = actor.CurrentTurnStart != null ? actor.CurrentTurnStart.Compulsion : null;
        if (compulsion != null && (compulsion.ForcesTurn || compulsion.Confused != null || compulsion.ChoosesFlight))
            return Legality.Refused(LegalityBar.Compulsion, "a compulsion decides this turn");
        if (Choices(actor, turns).Count == 0)
            return Legality.Refused(LegalityBar.Target, "no other creature in the fight");
        return Legality.Allowed();
    }

    /// <summary>
    /// Whether <paramref name="actor"/> may delay to act after <paramref name="actAfter"/>: a combatant (one of
    /// <see cref="Choices"/>), or the actor itself (wait for its own next count, where the delayed action is lost). A dead one
    /// too: a delayer names a point in the order, and a dead creature's count still comes and passes (PHB p.160; delegated RAW
    /// reading 2026-12-26, RULES_COVERAGE 4.1; batch 17 step 22). Nobody is told by a refusal that an unseen foe has died.
    /// </summary>
    public static Legality TargetRefusal(CharacterController actor, CharacterController actAfter, TurnService turns)
    {
        if (actAfter == null)
            return Legality.Refused(LegalityBar.Target, "no creature named to act after");
        if (ReferenceEquals(actAfter, actor))
            return Legality.Allowed();
        if (!Choices(actor, turns, evenDead: true).Contains(actAfter))
            return Legality.Refused(LegalityBar.Target, (actAfter.Stats != null ? actAfter.Stats.CharacterName : "that creature") + " is not in the fight");
        return Legality.Allowed();
    }

    /// <summary>
    /// The creatures <paramref name="actor"/> may delay to act after, in the order its delayed turn would come: those after
    /// it this round, then those before it (next round, before its own count). In the surprise round the unaware come last:
    /// they have not rolled initiative yet, but a delayer may wait into the next round without knowing the count (PHB
    /// p.160), and acts after the creature's turn in round 1 unless its own count comes up first. Living creatures only,
    /// unless <paramref name="evenDead"/>; the actor itself is not listed (the "until my next turn" choice is the actor).
    /// </summary>
    public static List<CharacterController> Choices(CharacterController actor, TurnService turns, bool evenDead = false)
    {
        var list = new List<CharacterController>();
        if (actor == null || turns == null)
            return list;
        IReadOnlyList<TurnService.InitiativeEntry> order = turns.InitiativeOrder;
        int own = -1;
        for (int i = 0; i < order.Count; i++)
            if (order[i] != null && ReferenceEquals(order[i].Character, actor))
                own = i;
        if (own < 0)
            return list;
        for (int k = 1; k < order.Count; k++)
        {
            CharacterController c = order[(own + k) % order.Count].Character;
            if (c != null && c.Stats != null && (evenDead || !c.Stats.IsDead) && !ReferenceEquals(c, actor))
                list.Add(c);
        }
        foreach (CharacterController c in turns.Surprised)
            if (c != null && c.Stats != null && (evenDead || !c.Stats.IsDead) && !list.Contains(c))
                list.Add(c);
        return list;
    }

    /// <summary>True when a delay after <paramref name="actAfter"/> is taken in the next round (it already acted this round, it is surprised and acts from round 1 on, or it is the actor).</summary>
    public static bool ActsNextRound(CharacterController actor, CharacterController actAfter, TurnService turns)
    {
        if (turns == null || actAfter == null || ReferenceEquals(actor, actAfter) || turns.IsSurprised(actAfter))
            return true;
        int own = IndexOf(turns, actor);
        int other = IndexOf(turns, actAfter);
        return other >= 0 && own >= 0 && other < own;
    }

    private static int IndexOf(TurnService turns, CharacterController c)
    {
        IReadOnlyList<TurnService.InitiativeEntry> order = turns.InitiativeOrder;
        for (int i = 0; i < order.Count; i++)
            if (order[i] != null && ReferenceEquals(order[i].Character, c))
                return i;
        return -1;
    }
}
