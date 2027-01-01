using System;
using System.Collections.Generic;

/// <summary>Where a campaign stands (gameplay loop step 24). Over: every hero has fallen.</summary>
public enum LoopStage { Morning, Fight, Break, DayOff, Over }

/// <summary>
/// The campaign's round of days (the owner's definition, W1): a morning, three or four fights with a break after each but the
/// last, a day off, and the next morning. It only says what comes next; GameManager.CampaignLoop.cs carries it out.
/// </summary>
public static class CampaignLoop
{
    /// <summary>The longest a break may last, two hours; the party may set out at any moment of it (the owner's decision W10, reading R24).</summary>
    public const int BreakRounds = 2 * SpellDurationRules.RoundsPerHour;

    /// <summary>What follows <paramref name="done"/>. <see cref="FightDay.Fought"/> counts the fight that is over.</summary>
    public static LoopStage Next(LoopStage done, FightDay day)
    {
        switch (done)
        {
            case LoopStage.Morning:
            case LoopStage.Break:
                return LoopStage.Fight;
            case LoopStage.Fight:
                return day.Fought < day.Fights.Count ? LoopStage.Break : LoopStage.DayOff;
            case LoopStage.DayOff:
                return LoopStage.Morning;
            default:
                return LoopStage.Over;
        }
    }

    /// <summary>
    /// How long the party can wait with <paramref name="timeLeft"/> rounds left: always these three, in this order. One of no
    /// rounds, or of more than are left, cannot be chosen. A break offers all of them, a morning, whose hour passes in any case
    /// (R3), only the last.
    /// </summary>
    public static IReadOnlyList<(string Label, long Rounds)> Waits(long timeLeft) => new[]
    {
        ("10 minutes", 10L * SpellDurationRules.RoundsPerMinute),
        ("An hour", (long)SpellDurationRules.RoundsPerHour),
        ("All but the last minute", Math.Max(0, timeLeft - SpellDurationRules.RoundsPerMinute)),
    };

    public static bool CanWait(long rounds, long timeLeft) => rounds > 0 && rounds <= timeLeft;
}

/// <summary>
/// Who decides what the party does between fights (gameplay loop step 24): the player's screen (<see cref="UiDayDecider"/>), a
/// policy in the scenario harness; the pattern of <see cref="IPostFightDecider"/>. Each question's <c>goOn</c> is called once,
/// at once or later, and leads to the next stage; until then the campaign waits.
/// </summary>
public interface IDayDecider
{
    /// <summary>The hour before the day's first fight. Going on passes what is left of it.</summary>
    void Morning(GameManager gm, CampContext c, Action goOn);

    /// <summary>Between two fights of a day, two hours at most: GameManager.WaitInCamp lets time pass, going on starts the fight in the next round.</summary>
    void Break(GameManager gm, CampContext c, Action goOn);

    /// <summary>After the day's last fight; the next fight day is rolled. Going on passes two nights and the free day between them.</summary>
    void DayOff(GameManager gm, CampContext c, Action goOn);
}
