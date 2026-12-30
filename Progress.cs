namespace AttendanceIsland;

/// <summary>How far an island's own job has come: from 0 to 1, or null when there is nothing to measure.</summary>
public static class Progress
{
    /// <summary>All the work of the day the shift began on, against the hours it should have.</summary>
    public static double? Shift(State state, double hours, DateTime now)
    {
        if (state.ActiveStart is not { } start) return null;
        var before = state.Sessions.Where(s => s.Start.Date == start.Date).Sum(s => (s.End - s.Start).TotalHours);
        return Part(before + (now - start).TotalHours, hours);
    }

    /// <summary>A timer that was made longer counts from its new length.</summary>
    public static double? Timer(Countdown? timer, int minutes, DateTime now)
    {
        if (timer is null) return null;
        double left = (timer.Ends - now).TotalMinutes, all = Math.Max(minutes, left);
        return Part(all - left, all);
    }

    /// <summary>The wait for a reminder: since the last one when it repeats by minutes, otherwise its last 24 hours.</summary>
    public static double? Wait(Reminder? next, DateTime now)
    {
        if (next is null) return null;
        double all = next.Repeat == Repeat.Every ? Math.Max(1, next.Minutes) : 24 * 60;
        return Part(all - (next.NextAt - now).TotalMinutes, all);
    }

    public static double Day(DateTime now) => now.TimeOfDay / TimeSpan.FromDays(1);

    /// <summary>The place of a zekr in its chapter, counted from 0.</summary>
    public static double? Reading(int at, int count) => count < 1 ? null : Part(at + 1, count);

    static double Part(double done, double all) => Math.Clamp(done / all, 0, 1);
}
