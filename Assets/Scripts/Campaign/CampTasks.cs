using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Something between two fights that takes one member more than a round: a long casting, armor, care, later a preparation (gameplay loop step 30).</summary>
public sealed class CampTask
{
    public CharacterController Actor;
    /// <summary>Whoever helps is busy as long as the actor is.</summary>
    public CharacterController[] Helpers = Array.Empty<CharacterController>();
    /// <summary>How many tasks a helper has hands for at once; he never has one of his own beside them.</summary>
    public int HelperServes = 1;
    public long Rounds;

    /// <summary>Why it cannot be begun, or null; it spends nothing. Null: nothing stands in its way.</summary>
    public Func<string> Begin;
    /// <summary>What it brings, when its time is over; returns why it came to nothing, or null.</summary>
    public Func<string> Finish;
    /// <summary>Called instead of <see cref="Finish"/> when somebody in it can no longer act by then, with the reason; returns what the player reads. Null: only the time is lost.</summary>
    public Func<string, string> Lost;

    /// <summary>Why it was not begun or came to nothing; null when it is done.</summary>
    public string Refusal;

    public IEnumerable<CharacterController> Hands => Helpers.Prepend(Actor);
}

/// <summary>
/// The long tasks of several members run side by side: the clock moves once, by the longest (delegated RAW reading R21 of
/// docs/designs/gameplay_loop.md). Short actions run one after another (GameManager.RunOutOfFight).
/// </summary>
public static class CampTasks
{
    /// <summary>
    /// Begins those of <paramref name="tasks"/> that can be begun, in their order: a member has one task at a time, and one that
    /// does not fit in the time left is refused before anything is spent. Each ends at its own time, so that what it brings runs
    /// from then on. Returns the rounds that passed; <see cref="CampTask.Refusal"/> says what was not done.
    /// </summary>
    public static long Start(GameManager gm, IReadOnlyList<CampTask> tasks, TimeReason reason = TimeReason.Action)
    {
        var busy = new HashSet<CharacterController>();
        var helping = new Dictionary<CharacterController, int>(); // how many more each of them can help
        var begun = new List<CampTask>();
        foreach (CampTask task in tasks)
        {
            CharacterController taken = task.Hands.FirstOrDefault(c => busy.Contains(c) || (helping.TryGetValue(c, out int more) && (c == task.Actor || more <= 0)));
            task.Refusal = gm.RefusalBetweenFights(task.Rounds)
                ?? (taken != null ? taken.Stats.CharacterName + " is busy with something else." : null)
                ?? WhoCannotAct(gm, task)
                ?? task.Begin?.Invoke();
            if (task.Refusal != null)
                continue;
            busy.Add(task.Actor);
            foreach (CharacterController helper in task.Helpers)
                helping[helper] = Math.Min(helping.TryGetValue(helper, out int more) ? more : int.MaxValue, task.HelperServes) - 1;
            begun.Add(task);
        }

        long passed = 0;
        foreach (CampTask task in begun.OrderBy(t => t.Rounds))
        {
            gm.Campaign.Clock.Advance(task.Rounds - passed, reason);
            passed = task.Rounds;
            string stopped = WhoCannotAct(gm, task);
            task.Refusal = stopped == null ? task.Finish() : task.Lost != null ? task.Lost(stopped) : stopped;
        }
        return passed;
    }

    private static string WhoCannotAct(GameManager gm, CampTask task) => task.Hands.Select(gm.WhyCannotChoose).FirstOrDefault(why => why != null);
}
