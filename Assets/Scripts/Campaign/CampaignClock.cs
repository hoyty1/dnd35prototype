using System;
using System.Collections.Generic;

/// <summary>What a stretch of time outside a fight was spent on.</summary>
public enum TimeReason { Rest, Preparation, Action, Aftermath, Gear, Care, Break, Shopping, DayOff, Night }

/// <summary>
/// The campaign's one count of time (gameplay loop step 14), in rounds: 6 seconds each, 600 an hour, 14,400 a day (PHB p.138,
/// SpellDurationRules). GameManager.Campaign has the one that is played. A fight adds its rounds as they begin; whatever takes
/// time outside a fight advances it. A campaign begins at 7:00 with spells prepared, and the day turns at dawn, 6:00
/// (delegated RAW readings R2 and R3 of docs/designs/gameplay_loop.md). The campaign's stages advance it
/// (GameManager.CampaignLoop.cs) and each action outside a fight (GameManager.RunOutOfFight; step 30), and the party lives
/// through what it passes (TimePassage; step 29). It never learns what a spell or a disease is: who wants to know the time listens.
/// </summary>
[Serializable]
public sealed class CampaignClock
{
    public const int DawnHour = 6, StartHour = 7, FirstFightHour = 8, NightHour = 22;

    private const int Hour = SpellDurationRules.RoundsPerHour, DayLength = SpellDurationRules.RoundsPerDay;

    /// <summary>Whole rounds since the campaign began.</summary>
    public long Now { get; private set; }

    /// <summary>How many full hours have been reported. Behind <see cref="Now"/> only while a fight's time is not reported yet.</summary>
    private long _hoursReported;

    /// <summary>What listeners asked for while the clock is telling them something; null while it tells nothing.</summary>
    [NonSerialized] private List<(long Rounds, TimeReason Reason)> _asked;

    /// <summary>The calendar day, from midnight to midnight; the campaign begins on day 1.</summary>
    public int Day => DayAt(Now);
    public int HourOfDay => HourAt(Now);
    public int MinuteOfHour => (int)(SinceMidnightOfDayOne % Hour) / SpellDurationRules.RoundsPerMinute;

    private long SinceMidnightOfDayOne => Now + StartHour * Hour;

    /// <summary>The calendar day of a time of this clock.</summary>
    public static int DayAt(long time) => (int)((time + StartHour * Hour) / DayLength) + 1;

    private static int HourAt(long time) => (int)((time / Hour + StartHour) % 24);

    /// <summary>A stretch of time outside a fight has passed: how many rounds (an hour at most) and for what.</summary>
    [field: NonSerialized] public event Action<long, TimeReason> Advanced;
    /// <summary>A full hour was reached, at this value of <see cref="Now"/>.</summary>
    [field: NonSerialized] public event Action<long> HourPassed;
    /// <summary>It was 6:00, at this value of <see cref="Now"/>; follows <see cref="HourPassed"/>.</summary>
    [field: NonSerialized] public event Action<long> DawnPassed;

    /// <summary>A round of a fight begins, the surprise round included. It raises nothing: the fight ticks its own durations.</summary>
    public void AddCombatRound() => Now++;

    /// <summary>
    /// Time passes outside a fight. It is cut at every full hour: for each stretch <see cref="Now"/> moves, then
    /// <see cref="Advanced"/> is raised, then the hour and the dawn it ends with. What a fight before it crossed and nobody
    /// reported comes first. A listener may call this too: its time passes as soon as everybody has heard of the stretch, its
    /// hour and its dawn, before the rest of the running advance; so inside a listener the call returns before the time has passed.
    /// </summary>
    public void Advance(long rounds, TimeReason reason)
    {
        if (rounds < 0)
            throw new ArgumentOutOfRangeException(nameof(rounds), rounds, "time does not run back");
        if (rounds == 0)
            return;
        if (_asked != null)
        {
            _asked.Add((rounds, reason));
            return;
        }
        Tell(0, reason);
        Pass(rounds, reason);
    }

    private void Pass(long rounds, TimeReason reason)
    {
        while (rounds > 0)
        {
            long stretch = Math.Min(rounds, Hour - Now % Hour);
            rounds -= stretch;
            Now += stretch;
            Tell(stretch, reason);
        }
    }

    /// <summary>Raises a stretch (none when 0) and the hours not reported yet, then passes the time that listeners asked for.</summary>
    private void Tell(long stretch, TimeReason reason)
    {
        List<(long Rounds, TimeReason Reason)> asked = _asked = new List<(long Rounds, TimeReason Reason)>();
        try
        {
            if (stretch > 0)
                Advanced?.Invoke(stretch, reason);
            ReportHours();
        }
        finally
        {
            _asked = null;
        }
        foreach ((long rounds, TimeReason why) in asked)
            Pass(rounds, why);
    }

    /// <summary>Advances to the next time the clock shows <paramref name="hour"/>:00; when it shows it now, to tomorrow's.</summary>
    public void AdvanceTo(int hour, TimeReason reason) => Advance(RoundsUntil(hour), reason);

    /// <summary>The rounds to the next <paramref name="hour"/>:00 (0-23), at least one and at most a day.</summary>
    public long RoundsUntil(int hour)
    {
        if (hour < 0 || hour > 23)
            throw new ArgumentOutOfRangeException(nameof(hour), hour, "an hour of the day is 0 to 23");
        long rounds = hour * Hour - SinceMidnightOfDayOne % DayLength;
        return rounds > 0 ? rounds : rounds + DayLength;
    }

    /// <summary>After a fight: raises the hours and dawns it crossed, in order, each once. <see cref="Advanced"/> is not raised.</summary>
    public void ReportFightTime()
    {
        if (_asked == null) // else the hours are being reported already
            Tell(0, TimeReason.Aftermath);
    }

    private void ReportHours()
    {
        while ((_hoursReported + 1) * Hour <= Now)
        {
            long at = ++_hoursReported * Hour;
            HourPassed?.Invoke(at);
            if (HourAt(at) == DawnHour)
                DawnPassed?.Invoke(at);
        }
    }

    /// <summary>Day 1, 7:00 again, for a new campaign. Whoever listens stays. Not for a listener: the rest of a running advance would go on.</summary>
    public void StartOver() => Now = _hoursReported = 0;

    public override string ToString() => $"day {Day}, {HourOfDay}:{MinuteOfHour:00}";
}
