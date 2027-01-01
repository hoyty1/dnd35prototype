#if UNITY_EDITOR
using System;

namespace Tests.Scenarios
{
    /// <summary>
    /// The player's windows after a won fight, with the harness at the gate (gameplay loop step 5). The runner sets one for
    /// every job. In a job of one fight the gate says no: the loot window opens at once, as in play, and the job ends there.
    /// In a campaign's leg the gate waits until the runner has taken the leg's last snapshot (<see cref="OpenGate"/>), so
    /// that neither the aftermath nor a policy touches the party before it. What comes after the reset is the game's own
    /// (GameManager.GoOnAfterFight): the encounter list, or in campaign mode the day, which <see cref="DayPolicy"/> answers,
    /// with dice of its own for a day that is rolled there; a break between two fights of a day keeps the leg's. A leg's decider also says whether the party rests after it
    /// (<see cref="CampaignRun.RestsAfter"/>; gameplay loop step 8).
    /// </summary>
    internal class HarnessPostFightDecider : IPostFightDecider
    {
        private readonly bool _waits, _fullRest;
        private readonly DayPolicy _days;
        private Action<bool> _gate;

        /// <summary>Runs when the after-fight stages are over, before the game goes on to the encounter list or the campaign's next stage.</summary>
        public Action BeforeWhatFollows;

        /// <param name="days">Null in the skirmish.</param>
        public HarnessPostFightDecider(bool campaign, bool fullRest = true, DayPolicy days = null)
        {
            _days = days;
            _waits = campaign;
            _fullRest = fullRest;
        }

        public bool IsSynchronous => false;

        /// <summary>What the fight left, once it is won; null before that and after a lost one.</summary>
        public PostFightContext Context { get; private set; }

        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run)
        {
            Context = ctx;
            ctx.FullRest = _fullRest;
            if (_waits)
                _gate = run;
            else
                run(false);
        }

        public IAftermathDecider Aftermath => AftermathPolicy.Instance;

        /// <summary>Lets the after-fight stages go on, aftermath and all; false when none wait (no victory, or a second call).</summary>
        public bool OpenGate()
        {
            Action<bool> gate = _gate;
            _gate = null;
            gate?.Invoke(true);
            return gate != null;
        }

        public virtual void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) => UiPostFightDecider.Instance.ChooseLoot(gm, ctx, done);

        public virtual void ShowExperience(GameManager gm, PostFightContext ctx, Action done) => UiPostFightDecider.Instance.ShowExperience(gm, ctx, done);

        /// <summary>The job's CampaignPolicy answers it (ScenarioHooks.LevelUpDecider), whoever answers the rest.</summary>
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => UiPostFightDecider.Instance.RunLevelUps(gm, ctx, done);

        public void OnFinished(GameManager gm, PostFightContext ctx)
        {
            BeforeWhatFollows?.Invoke();
            _days?.RememberLog(gm);
            FightDay day = _days != null ? gm.Campaign.NextDay : null;
            // The next day is rolled only after a day's last fight. GoOnAfterFight counts this one, so it is not in Fought yet.
            if (day == null || day.Fought + 1 < day.Fights.Count)
                UiPostFightDecider.Instance.OnFinished(gm, ctx);
            else
                _days.WithDayDice(day.Number + 1, () => UiPostFightDecider.Instance.OnFinished(gm, ctx));
        }
    }

    /// <summary>
    /// A campaign's answers without a window (postfight=policy; gameplay loop step 5): takes all the loot and goes on after
    /// the XP.
    /// </summary>
    internal sealed class PolicyPostFightDecider : HarnessPostFightDecider
    {
        private readonly Action _afterExperience;

        /// <param name="afterExperience">Runs once the loot is taken and the XP credited, before the level-ups and the rest.</param>
        public PolicyPostFightDecider(Action afterExperience, bool fullRest = true, DayPolicy days = null) : base(campaign: true, fullRest, days) => _afterExperience = afterExperience;

        public override void ChooseLoot(GameManager gm, PostFightContext ctx, Action done)
        {
            foreach (LootCollectionUI.LootStackEntry stack in ctx.Loot)
                foreach (LootCollectionUI.LootItemInstance item in stack.RemainingInstances)
                    gm.TakeLoot(ctx, item);
            done();
        }

        public override void ShowExperience(GameManager gm, PostFightContext ctx, Action done)
        {
            _afterExperience();
            done();
        }
    }
}
#endif
