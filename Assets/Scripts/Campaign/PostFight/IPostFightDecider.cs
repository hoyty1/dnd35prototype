using System;

/// <summary>
/// Who answers between a won fight and the next one (gameplay loop step 5): windows for the player
/// (<see cref="UiPostFightDecider"/>), a policy in the scenario harness. It holds no rule: the treasure, the XP and the
/// rest are GameManager's stages (GameManager.RunPostFight), as a cast's rules are not in <see cref="ICastDecider"/>.
/// Each question's callback is called once, at once or later; until then the flow waits.
/// </summary>
public interface IPostFightDecider
{
    /// <summary>True when every question is answered before its call returns; a missing answer is then logged as an error.</summary>
    bool IsSynchronous { get; }

    /// <summary>
    /// The gate: whether the aftermath of the fight runs. Only the harness has a reason to say no or to wait: nothing new
    /// may touch a creature before a job's last snapshot.
    /// </summary>
    void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run);

    /// <summary>Who decides in the minute after the fight, which a campaign plays when the gate was answered with yes (GameManager.PassMinute).</summary>
    IAftermathDecider Aftermath { get; }

    /// <summary>What of <see cref="PostFightContext.Loot"/> goes into the stash, item by item through GameManager.TakeLoot.</summary>
    void ChooseLoot(GameManager gm, PostFightContext ctx, Action done);

    /// <summary>Shows <see cref="PostFightContext.Experience"/>, which is already credited. Not asked when there is none.</summary>
    void ShowExperience(GameManager gm, PostFightContext ctx, Action done);

    /// <summary>Takes <see cref="PostFightContext.LevelledUp"/> through their new levels. Not asked when nobody gained one.</summary>
    void RunLevelUps(GameManager gm, PostFightContext ctx, Action done);

    /// <summary>The party has rested (<see cref="PostFightContext.FullRest"/>) and the battlefield is cleared: what comes next.</summary>
    void OnFinished(GameManager gm, PostFightContext ctx);
}
