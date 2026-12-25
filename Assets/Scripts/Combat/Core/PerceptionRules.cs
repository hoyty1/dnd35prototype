using System.Collections.Generic;

/// <summary>
/// The turn-start perception of every combatant, PC or NPC (batch 12 step 8, CMB-094; docs/systems/PC_NPC_PARITY.md).
/// <c>GameManager.BeginActingTurn</c> calls <see cref="ProcessTurnStart"/> for every creature that acts, before the
/// Turn Undead check and the compulsion pass, and <c>ResumeActingTurn</c> again for a delayed turn. Only the order is here:
/// an intelligent undead's Hide from Undead saves (WardSaveLedger, batch 12 step 12, D6), what the creature sees
/// (<see cref="SightRecorder"/>), then its one free Listen and one free Spot check of the round against the foes it does not
/// see (<see cref="NoticeRules"/>; DMG p.295, PHB p.78-79). What it learns is in its LastKnownPositionTracker; the AI's
/// target choice reads that and rolls nothing (AI-007). Looking or listening a second time is a move action, the
/// catalog's look-again entry (<see cref="NoticeRules.TryAgain"/>, batch 17 step 9).
/// </summary>
public static class PerceptionRules
{
    /// <summary>The perception step at the start of <paramref name="actor"/>'s turn, against its foes in <paramref name="all"/>.</summary>
    /// <param name="gameManager">The GameManager whose combat log the checks write to; <c>GameManager.Instance</c> when null.</param>
    public static void ProcessTurnStart(CharacterController actor, List<CharacterController> all, GameManager gameManager = null)
    {
        if (actor == null || actor.Stats == null || actor.Stats.IsDead || all == null)
            return;

        // An intelligent undead makes its one Will save per casting the first time it would perceive a warded creature
        // (PHB p.241); a failure leaves that creature unseen by it.
        WardSaveLedger.RollHideFromUndeadSaves(actor, all);

        var unseen = new List<CharacterController>();
        SightRecorder.AtTurnStart(actor, all, unseen);
        NoticeRules.AtTurnStart(actor, unseen, gameManager);
    }
}
