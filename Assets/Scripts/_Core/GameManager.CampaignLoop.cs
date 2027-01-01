using System;
using UnityEngine;

// The campaign from fight to fight (gameplay loop step 24). CampaignLoop says what comes next, an IDayDecider when; what a
// stage does is here. The skirmish has none of it: it goes to its encounter list.
public partial class GameManager
{
    /// <summary>A new party is ready: the skirmish opens the encounter list, a campaign its first morning.</summary>
    private void BeginPlay()
    {
        if (Mode == SessionMode.Skirmish)
        {
            PromptEncounterSelection();
            return;
        }
        RollNextDay(1);
        EnterStage(LoopStage.Morning);
    }

    /// <summary>A won fight is over, down to the reset (IPostFightDecider.OnFinished): the encounter list, or what the campaign has next.</summary>
    internal void GoOnAfterFight()
    {
        if (Mode == SessionMode.Skirmish)
        {
            PromptEncounterSelection();
            return;
        }
        Campaign.NextDay.Fought++;
        EnterStage(CampaignLoop.Next(LoopStage.Fight, Campaign.NextDay));
    }

    private void RollNextDay(int number) => Campaign.NextDay = FightDayRoller.Roll(number, GetCurrentPartyAverageLevel());

    /// <summary>Begins a stage. Its decider's answer, or its end, leads to the next one.</summary>
    private void EnterStage(LoopStage stage)
    {
        CampaignClock clock = Campaign.Clock;
        IDayDecider decider = ScenarioHooks.DayDecider ?? UiDayDecider.Instance;
        Campaign.Stage = stage;
        Debug.Log($"[CampaignLoop] {stage} | {clock}");

        switch (stage)
        {
            case LoopStage.Morning:
                Campaign.NextDay.NextFightAt = clock.Now + clock.RoundsUntil(CampaignClock.FirstFightHour);
                decider.Morning(this, StageContext(CampKind.Morning), GoOnOnce(stage, () =>
                    clock.Advance(Campaign.NextDay.NextFightAt - clock.Now, TimeReason.Preparation)));
                break;

            case LoopStage.Break:
                Campaign.NextDay.NextFightAt = clock.Now + CampaignLoop.BreakRounds;
                decider.Break(this, StageContext(CampKind.Break), GoOnOnce(stage));
                break;

            case LoopStage.DayOff:
                RollNextDay(Campaign.NextDay.Number + 1); // now, so that nothing done on the day off changes it (R29)
                // Two nights with a whole calendar day between them (the owner's decision W12, reading R10).
                long morning = clock.Now + clock.RoundsUntil(CampaignClock.DawnHour) + SpellDurationRules.RoundsPerDay
                    + (CampaignClock.StartHour - CampaignClock.DawnHour) * SpellDurationRules.RoundsPerHour;
                Campaign.NextDay.NextFightAt = morning + (CampaignClock.FirstFightHour - CampaignClock.StartHour) * SpellDurationRules.RoundsPerHour;
                decider.DayOff(this, StageContext(CampKind.DayOff), GoOnOnce(stage, () => clock.Advance(morning - clock.Now, TimeReason.DayOff)));
                break;

            case LoopStage.Fight:
                StartHeldFight();
                break;
        }
    }

    private CampContext StageContext(CampKind kind)
    {
        FightDay day = Campaign.NextDay;
        return new CampContext(Campaign.Clock)
        {
            Kind = kind,
            EndsAt = day.NextFightAt,
            NextFight = day.Fights[day.Fought].Known,
            FightNumber = day.Fought + 1,
            FightsToday = day.Fights.Count
        };
    }

    /// <summary>The way out of a stage: what ends it, then the next one. Only the first call counts; a second is an error of the decider.</summary>
    private Action GoOnOnce(LoopStage stage, Action end = null)
    {
        bool gone = false;
        return () =>
        {
            if (gone)
            {
                Debug.LogError($"[CampaignLoop] The stage {stage} was left already; the second call is ignored.");
                return;
            }
            gone = true;
            end?.Invoke();
            // Nobody can go on: it lasts until somebody can (R27).
            if (WaitForSomebody(TimeReason.Break))
                EnterStage(CampaignLoop.Next(stage, Campaign.NextDay));
            else
                LoseWithoutFight();
        };
    }

    /// <summary>Time passes in a morning or a break, for the player's "Wait" and for a policy alike; never more than is left.</summary>
    internal void WaitInCamp(CampContext c, long rounds)
        => Campaign.Clock.Advance(Math.Min(rounds, c.TimeLeft), c.Kind == CampKind.Morning ? TimeReason.Preparation : TimeReason.Break);

    /// <summary>
    /// The next held encounter takes the field and the fight begins, all in one call: until then nothing of the foes is on the
    /// map, in the creature list or in the log.
    /// </summary>
    private void StartHeldFight()
    {
        FightDay day = Campaign.NextDay;
        HeldEncounter held = day.Fights[day.Fought];
        DungeonEncounterSpawner.SpawnResult who = DungeonEncounterSpawner.PrepareEncounter(held.Definition);
        // Later work applies held.Changes (sabotage) to the blocks here.
        if (!held.WithSpawnDice(() => StartDungeonEncounterFromResult(who)))
            throw new InvalidOperationException($"nobody of {held.Id} could be placed, though the roll had checked it");

        Action begin = () => ForceStartEncounterFromPreCombat("Campaign");
        if (ScenarioHooks.HeldFightPlaced != null)
            ScenarioHooks.HeldFightPlaced(who, begin);
        else
            begin();
    }

    /// <summary>The first line of a held fight's log. It names nobody.</summary>
    private void AnnounceHeldFight()
    {
        if (Campaign.Stage != LoopStage.Fight)
            return;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⚔", $"Fight {Campaign.NextDay.Fought + 1} of {Campaign.NextDay.Fights.Count} of the day begins."));
        AnnounceStayedBehind();
    }
}
