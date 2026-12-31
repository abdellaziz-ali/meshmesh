using System.Text.Json.Serialization;

namespace AttendanceIsland;

/// <summary>A general's plan of battle.</summary>
public enum Tactic { Ambush, Siege, Raid }

/// <summary>One preparation of a massive war, in the order they happen.</summary>
public enum Moment { Council, Training, Spying, Supplies, Oath }

public enum Side { Left, Right }

public enum Alarm { Short, Massive, Prepare }

/// <summary>What the user chooses about the wars.</summary>
public class WarChoices
{
    public const int Most = 12;

    public bool On { get; set; } = true;
    public int PerDay { get; set; } = 4;
    /// <summary>How many of the day's wars are massive.</summary>
    public int Massive { get; set; } = 1;
    [JsonConverter(typeof(KnownName<Arsenal>))] public Arsenal Weapons { get; set; }
    [JsonConverter(typeof(KnownName<Finish>))] public Finish Finish { get; set; }
    [JsonIgnore] public Kit Kit => new(Weapons, Finish);
}

/// <summary>What the preparations changed. Null: not decided.</summary>
public class Edge
{
    public Tactic? Left { get; set; }
    public Tactic? Right { get; set; }
    /// <summary>The army that aims better.</summary>
    public Side? Aim { get; set; }
    /// <summary>The army that strikes first.</summary>
    public Side? First { get; set; }
    /// <summary>The army that stacked more.</summary>
    public Side? Stock { get; set; }
    /// <summary>The army that sent the spy. It was caught when this is not First.</summary>
    public Side? Spy { get; set; }
}

/// <summary>What is remembered of one war day.</summary>
public class WarDay
{
    public DateTime Began { get; set; }
    /// <summary>The places up to here are spent, but the first massive one only once a massive war was fought.</summary>
    public DateTime? Handled { get; set; }
    /// <summary>A massive war was fought before its time: the massive places up to here are spent.</summary>
    public DateTime? Early { get; set; }
    /// <summary>When the battle of the latest war began, and from its end on, when the war ended.</summary>
    public DateTime? Last { get; set; }
    /// <summary>How many massive wars were fought.</summary>
    public int Grands { get; set; }
    /// <summary>A finished shift calls for the massive war now.</summary>
    public bool Called { get; set; }
    /// <summary>The preparations already seen for the coming massive war.</summary>
    public List<Moment> Shown { get; set => field = value ?? []; } = [];
    public Edge Edge { get; set => field = value ?? new(); } = new();
}

/// <summary>What should happen now. The moment is for a preparation. The surprise is for a massive war that is only looked at; otherwise it is drawn by lot.</summary>
public record Call(Alarm Kind, Moment? Moment = null, Surprise? Surprise = null);

/// <summary>When the animals go to war or prepare for one, and what is remembered of it.</summary>
public class Campaign(State state, Func<WarChoices> choices, Func<double> hours)
{
    static readonly TimeSpan Rest = TimeSpan.FromMinutes(20), Retry = TimeSpan.FromMinutes(2), Breath = TimeSpan.FromMinutes(1);

    DateTime? cut;

    // A war day runs from 4 in the morning.
    static DateTime DayOf(DateTime t) => t.AddHours(-4).Date;

    // False too when the clock was set back to before it.
    static bool Within(DateTime? from, TimeSpan time, DateTime now) => now >= from && now < from + time;

    WarDay? Today(DateTime now) => state.War is { } war && DayOf(war.Began) == DayOf(now) ? war : null;

    /// <summary>The user is at the computer. Begins a new war day; true when the state changed.</summary>
    public bool Seen(DateTime now)
    {
        if (Today(now) is not null) return false;
        state.War = new WarDay { Began = now };
        return true;
    }

    // The times of the day's wars, each in the middle of an equal part of the working hours. A place is massive
    // only while fewer massive wars were fought than asked for, so changed choices never repeat one. The first massive
    // war of a day is never lost: its place is spent only by a massive war.
    List<(DateTime At, bool Massive, bool Spent)> Places(WarDay war)
    {
        var chosen = choices();
        int n = chosen.PerDay, m = chosen.Massive;
        double length = hours() * 3600;
        // One massive war is the closest to 60% of the day, the later one on a tie. More are spread evenly.
        var massive = m == 1
            ? [Enumerable.Range(0, n).Reverse().MinBy(k => Math.Abs(10 * k + 5 - 6 * n))]
            : Enumerable.Range(0, m).Select(j => (int)((j + 0.5) * n / m)).ToHashSet();
        return Enumerable.Range(0, n).Select(k =>
        {
            var at = war.Began.AddSeconds(Math.Round(length * (k + 0.5) / n));
            bool big = massive.Contains(k), spent = big && war.Grands == 0 ? false : at <= war.Handled || big && at <= war.Early;
            return (at, big && (spent || war.Grands < m), spent);
        }).ToList();
    }

    /// <summary>What should happen now. Asks only, changes nothing.</summary>
    public Call? Due(DateTime now)
    {
        if (!choices().On || Today(now) is not { } war || Within(cut, Retry, now)) return null;
        if (war.Called) return new Call(Alarm.Massive);
        var places = Places(war);
        var waiting = places.Where(p => p.At <= now && !p.Spent).ToList();
        bool massive = waiting.Any(p => p.Massive);
        if (waiting.Count > 0 && !Within(war.Last, Rest, now)) return new Call(massive ? Alarm.Massive : Alarm.Short);
        // A massive war that is held back still needs what was prepared for it. Nothing is prepared on the heels of a war.
        return !massive && !Within(war.Last, Breath, now) && Preparation(war, places, now) is { } moment ? new Call(Alarm.Prepare, moment) : null;
    }

    // Five moments, evenly spread between the massive war before (or the start of the day) and the next one.
    static Moment? Preparation(WarDay war, List<(DateTime At, bool Massive, bool Spent)> places, DateTime now)
    {
        if (now < war.Began) return null; // the clock was set back
        var from = war.Began;
        foreach (var place in places.Where(p => p.Massive))
        {
            if (place.At <= now) { from = place.At; continue; }
            if (place.Spent) return null;
            int i = (int)((now - from).Ticks * 6 / (place.At - from).Ticks) - 1;
            return i >= 0 && !war.Shown.Contains((Moment)i) ? (Moment)i : null;
        }
        return null;
    }

    /// <summary>Supplies lie ready for the coming massive war.</summary>
    public bool Stocked(DateTime now) => Today(now)?.Shown.Contains(Moment.Supplies) == true;

    /// <summary>The next war, for the settings page: when Due will first ask for it. Null when there is none.</summary>
    public DateTime? Next(DateTime now)
    {
        if (!choices().On || Today(now) is not { } war) return null;
        var at = now;
        if (!war.Called)
        {
            var left = Places(war).Where(p => !p.Spent).ToList();
            if (left.Count == 0) return null;
            if (left[0].At > at) at = left[0].At;
            if (Within(war.Last, Rest, at)) at = war.Last!.Value + Rest;
        }
        if (Within(cut, Retry, at)) at = cut!.Value + Retry;
        return DayOf(at) == DayOf(now) ? at : null;
    }

    /// <summary>A copy of today's results with what this moment decides.</summary>
    public Edge Prepare(Moment m, Random dice)
    {
        var edge = Store.Copy(state.War?.Edge ?? new Edge());
        Side Any() => (Side)dice.Next(2);
        Tactic Plan() => (Tactic)dice.Next(3);
        switch (m)
        {
            case Moment.Council: (edge.Left, edge.Right) = (Plan(), Plan()); break;
            case Moment.Training: edge.Aim = Any(); break;
            case Moment.Spying:
                var spy = Any();
                (edge.Spy, edge.First) = (spy, dice.Next(100) < 65 ? spy : spy == Side.Left ? Side.Right : Side.Left);
                break;
            case Moment.Supplies: edge.Stock = Any(); break;
        }
        return edge;
    }

    /// <summary>The scene of a preparation ended.</summary>
    public void Prepared(Moment m, Edge edge)
    {
        if (state.War is not { } war) return;
        war.Shown.Add(m);
        war.Edge = edge;
    }

    /// <summary>The battle of a war began.</summary>
    public void Fought(bool massive, DateTime now)
    {
        if (state.War is not { } war) return;
        // Started by a finished shift, it takes the place of the next massive war.
        if (massive && war.Called)
            foreach (var place in Places(war))
                if (place.Massive && !place.Spent) { war.Early = place.At; break; }
        war.Handled = war.Last = now;
        if (!massive) return;
        (war.Grands, war.Called, war.Shown, war.Edge) = (war.Grands + 1, false, [], new Edge());
    }

    /// <summary>A war ended. For one that was started by hand this is all that counts, from its battle on.</summary>
    public void Over(DateTime now)
    {
        if (state.War is { } war) war.Last = now;
    }

    /// <summary>A war or preparation ended before its battle: nothing again for two minutes. Not saved.</summary>
    public void Cut(DateTime now) => cut = now;

    /// <summary>A shift was finished. A day without its massive war has it now.</summary>
    public void Finished(Session shift, DateTime now)
    {
        if (choices().On && Today(now) is { Grands: 0 } war && DayOf(shift.Start) == DayOf(war.Began)) war.Called = true;
    }

    /// <summary>How many islands are in the left army, so that the two have about as many animals.</summary>
    public static int CutAt(IReadOnlyList<int> animals)
    {
        int all = animals.Sum(), left = 0, best = 1, least = int.MaxValue;
        for (int i = 1; i < animals.Count; i++)
        {
            left += animals[i - 1];
            if (Math.Abs(all - 2 * left) is var gap && gap < least) (best, least) = (i, gap);
        }
        return best;
    }

    /// <summary>The chance that a shot hits, in percent.</summary>
    public static int Odds(bool aim, bool archer, bool cover, bool smoke) =>
        smoke ? 0 : 65 + (aim ? 10 : 0) + (archer ? 15 : 0) - (cover ? 15 : 0);
}
