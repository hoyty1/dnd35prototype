#if UNITY_EDITOR
using System;

namespace Tests.Scenarios
{
    /// <summary>
    /// The player's windows after a won fight, with the harness at the gate (gameplay loop step 5). The runner sets one for
    /// every job. In a job of one fight the gate says no: the loot window opens at once, as in play, and the job ends there.
    /// In a campaign's leg the gate waits until the runner has taken the leg's last snapshot (<see cref="OpenGate"/>), so
    /// that neither the aftermath nor a policy touches the party before it.
    /// </summary>
    internal class HarnessPostFightDecider : IPostFightDecider
    {
        private readonly bool _waits;
        private Action<bool> _gate;

        public HarnessPostFightDecider(bool campaign) => _waits = campaign;

        public bool IsSynchronous => false;

        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run)
        {
            if (_waits)
                _gate = run;
            else
                run(false);
        }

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

        public virtual void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => UiPostFightDecider.Instance.RunLevelUps(gm, ctx, done);

        public void OnFinished(GameManager gm, PostFightContext ctx) => UiPostFightDecider.Instance.OnFinished(gm, ctx);
    }

    /// <summary>
    /// A campaign's answers without a window (postfight=policy; gameplay loop step 5): takes all the loot and goes on after
    /// the XP. It has no answer to a level-up yet (step 7), so there the campaign stops.
    /// </summary>
    internal sealed class PolicyPostFightDecider : HarnessPostFightDecider
    {
        private readonly Func<bool> _goOnAfterExperience;

        /// <param name="goOnAfterExperience">Runs once the loot is taken and the XP credited, before the rest; false stops the flow there.</param>
        public PolicyPostFightDecider(Func<bool> goOnAfterExperience) : base(campaign: true) => _goOnAfterExperience = goOnAfterExperience;

        public override void ChooseLoot(GameManager gm, PostFightContext ctx, Action done)
        {
            foreach (LootCollectionUI.LootStackEntry stack in ctx.Loot)
                foreach (LootCollectionUI.LootItemInstance item in stack.RemainingInstances)
                    gm.TakeLoot(ctx, item);
            done();
        }

        public override void ShowExperience(GameManager gm, PostFightContext ctx, Action done)
        {
            if (_goOnAfterExperience())
                done();
        }

        public override void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) { }
    }
}
#endif
