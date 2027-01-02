using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The minute after a won fight and what comes of those it leaves lying (gameplay loop step 31; PHB p.145-146). A campaign only: in
// the skirmish the full rest follows every fight at once. The rolls themselves are in RecoveryRules and in the round that
// passes (TickRoundOutsideFight), so they hold in a break as well.
public partial class GameManager
{
    /// <summary>The members left out of the fight under way, because they could not act when it began.</summary>
    private readonly List<CharacterController> _stayedBehind = new List<CharacterController>();

    /// <summary>Within these every dying roll has long been decided; the minute after the fight ends then, whatever keeps somebody dying.</summary>
    private const int MostRounds = 20 * SpellDurationRules.RoundsPerMinute;

    /// <summary>No run of bad rolls lasts so long; the wait ends then, whatever keeps everybody down.</summary>
    private const long MostHours = 1000;

    internal List<CharacterController> MembersOnField() => PCs.Where(IsMemberOnField).ToList();

    // ── The minute ──────────────────────────────────────────────────────

    /// <summary>
    /// The minute after the fight (R11), round by round: whoever can act helps those who are dying, bleed or lie untended, as
    /// <paramref name="decider"/> says, then the round passes for all. Rounds go on past the tenth while somebody is dying.
    /// If nobody can act then, time passes until somebody can (<see cref="WaitForSomebody"/>). <paramref name="goOn"/> follows,
    /// or the defeat when nobody is left.
    /// </summary>
    private void PassMinute(IAftermathDecider decider, Action goOn)
    {
        EnterTheFallen(); // who died in the fight; who dies in the minute is entered as the clock moves
        foreach (CharacterController member in MembersOnField())
        {
            DropStartedAction(member); // before a helper's fresh turn, whose rule would spend its slot
            member.ClearFellDyingOnOwnTurn(); // the fight's last round is over: he rolls in the first one of the minute
        }
        // A foe who was overcome and still stands, because the party has charmed or commands it, lets the helpers be.
        foreach (CharacterController foe in NPCs.Where(n => n != null && n.Stats != null && n.gameObject.activeSelf))
            foe.Stats.AttacksOfOpportunityUsed = foe.Stats.MaxAttacksOfOpportunity;

        decider.Begin();
        int number = 0;
        void Next()
        {
            bool dying = MembersOnField().Exists(c => c.CurrentHPState == HPState.Dying);
            if (number >= SpellDurationRules.RoundsPerMinute && (!dying || number >= MostRounds))
            {
                if (dying)
                    Debug.LogError($"[Aftermath] Somebody is still dying after {number} rounds.");
                foreach (CharacterController member in MembersOnField())
                    member.ClearRetrievedItem();
                UpdateAllStatsUI();
                if (WaitForSomebody(TimeReason.Aftermath))
                    goOn();
                else
                    LoseWithoutFight();
                return;
            }

            var round = new AftermathRound(this, ++number);
            void Pass()
            {
                if (round.Over)
                {
                    Debug.LogWarning($"[Aftermath] A second end of round {round.Number} is ignored.");
                    return;
                }
                round.Over = true;
                Campaign.Clock.Advance(1, TimeReason.Aftermath);
                Next();
            }
            if (round.InNeed.Count == 0 || round.Free.Count == 0)
            {
                Pass();
                return;
            }
            decider.PlayRound(this, round, Pass);
            if (!round.Over && decider.IsSynchronous)
                Debug.LogError($"[Aftermath] {decider.GetType().Name} did not end round {round.Number}.");
        }
        Next();
    }

    /// <summary>
    /// One action of the minute, by the rules of any action outside a fight (<see cref="RunOutOfFight"/>), but without its time: the
    /// round passes for all together. A casting of more than a round is no help there and is refused.
    /// </summary>
    internal string ActInAftermath(ActionContext ctx, CastChoices choices)
    {
        string refusal = PrepareOutOfFight(ctx, choices);
        if (refusal != null)
            return refusal;
        if (LongCastingRounds(ctx) > 0)
            return "It takes too long.";
        ActionOutcome o = PlayOneRound(ctx, choices);
        bool spent = o.Performed || (o.Spent != ActionCostType.NotAnAction && o.Spent != ActionCostType.Free);
        return spent ? null : Sentence(o.Refusal.Reason);
    }

    // ── Nobody on his feet ──────────────────────────────────────────────

    /// <summary>
    /// Lets time pass, minute by minute, until a living member can act: none when one can now, and hours, by the rolls of RecoveryRules, when
    /// all of them lie unconscious; days when ability damage has taken a score to 0, which heals meanwhile. They lie still, which
    /// is rest: a night that eight hours or more of it fill heals as any other, and a whole day and night of it as a day in bed (RestRules.Heal).
    /// False when nobody is left whom time alone could bring back (delegated RAW reading 2026-12-31, RULES_COVERAGE 4.1: with nobody
    /// to cure them, the petrified and those with a score drained to 0 are lost).
    /// </summary>
    private bool WaitForSomebody(TimeReason reason)
    {
        List<CharacterController> living = Campaign.Living().Select(m => m.Controller).Where(c => c != null && c.Stats != null).ToList();
        if (living.Exists(c => WhyCannotAct(c) == null))
            return true;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", "Nobody of the party can act. Time passes."));
        long giveUp = Campaign.Clock.Now + MostHours * SpellDurationRules.RoundsPerHour;
        long restedFrom = Campaign.Clock.Now;
        while (living.Exists(RecoveryRules.ComesRoundAlone))
        {
            if (Campaign.Clock.Now >= giveUp)
            {
                Debug.LogError($"[Aftermath] Nobody came round in {MostHours} hours: " + string.Join(", ", living.Select(WhyCannotAct)));
                return false;
            }
            long dawn = Campaign.LastDawn;
            Campaign.Clock.Advance(SpellDurationRules.RoundsPerMinute, reason);
            long rested = Campaign.Clock.Now - restedFrom;
            if (rested % SpellDurationRules.RoundsPerHour == 0)
                living.ForEach(c => RestRules.AfterHours(c, rested / SpellDurationRules.RoundsPerHour));
            if (Campaign.LastDawn != dawn && Campaign.LastDawn - restedFrom >= RestRules.NightRounds)
            {
                RestKind kind = Campaign.LastDawn - restedFrom < SpellDurationRules.RoundsPerDay ? RestKind.Night : RestKind.BedRest;
                living.ForEach(c => RestRules.Heal(this, c, kind, RestRules.HadCare(c, Campaign.LastDawn - 1)));
                restedFrom = Campaign.LastDawn;
                UpdateAllStatsUI(); // the clock's hour drew the panels before the healing
            }
            if (!living.Exists(c => WhyCannotAct(c) == null))
                continue;
            if (Campaign.NextDay != null) // the fight does not come before somebody can fight (R27)
                Campaign.NextDay.NextFightAt = Math.Max(Campaign.NextDay.NextFightAt, Campaign.Clock.Now);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"It is {Campaign.Clock}, and somebody of the party can act again."));
            return true;
        }
        return false;
    }

    /// <summary>The fight was won and nobody of the party comes back from it: the defeat, as after a lost fight.</summary>
    private void LoseWithoutFight()
    {
        Debug.Log("[Aftermath] Nobody of the party is left who could go on.");
        WaitingForLootCollection = false;
        PartyStash?.Unlock();
        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("☠", "DEFEAT! Nobody of the party is left who could go on."));
        CombatUI?.SetTurnIndicator("DEFEAT! All heroes have fallen!");
        CombatUI?.SetActionButtonsVisible(false);
        ShowDefeatScreen();
    }

    /// <summary>What a death outside a fight's turn leaves to be done (as ProcessEndOfTurnHPState does after a dying roll).</summary>
    internal void CleanUpIfDead(CharacterController c)
    {
        if (c.CurrentHPState != HPState.Dead)
            return;
        _conditionService?.CleanupOnDeath(c);
        HandleSummonDeathCleanup(c);
    }

    // ── Who stays behind ────────────────────────────────────────────────

    /// <summary>
    /// In a campaign a living member who cannot fight is left out of the fight that begins (R27): no square, no turn, no share of the
    /// XP. Time passes for him between the fights as for the others, and he is with them again after it (<see cref="RejoinParty"/>).
    /// </summary>
    private bool StaysBehind(CharacterController pc) => Mode == SessionMode.Campaign && RecoveryRules.CannotFight(pc);

    /// <summary>The members who stayed behind are with the party again: on their squares, or beside a friend when those are taken.</summary>
    private void RejoinParty()
    {
        if (Mode == SessionMode.Campaign)
        {
            foreach ((CharacterController pc, GameObject panel) in PartySlots())
            {
                if (pc == null || !_stayedBehind.Contains(pc) || Campaign.MemberOf(pc) == null)
                    continue;
                CharacterController friend = PCs.Find(IsMemberOnField);
                bool free = Grid == null || friend == null || Grid.CanPlaceCreature(pc.GridPosition, pc.GetVisualSquaresOccupied(), pc);
                if (free)
                {
                    SetPCActiveState(pc, true, panel);
                    continue;
                }
                pc.gameObject.SetActive(true);
                if (panel != null)
                    panel.SetActive(true);
                StepBeside(pc, friend);
            }
        }
        _stayedBehind.Clear();
    }

    private void AnnounceStayedBehind()
    {
        foreach (CharacterController pc in _stayedBehind)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("💤", $"{PartyLog.Who(pc)} cannot fight and stays behind."));
    }
}
