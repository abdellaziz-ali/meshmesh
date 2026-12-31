using System.Windows;

namespace AttendanceIsland;

/// <summary>How the animals are called to war.</summary>
public partial class World
{
    const string Alarmed = "الحرب";

    /// <summary>The weapons that are chosen now. A war or a preparation takes them when it begins, and keeps them.</summary>
    public Kit Kit => config.War.Kit;

    /// <summary>The two islands of the last short war.</summary>
    (Spot, Spot)? lastFront;

    /// <summary>The animals are shown, animations are on, and someone lives here.</summary>
    public bool CanFight => !closed && pets.Count > 0 && SystemParameters.ClientAreaAnimation;
    public War? Fighting => acts.OfType<War>().FirstOrDefault();
    /// <summary>The war or preparation that is on the stage now.</summary>
    public Act? Marching => acts.FirstOrDefault(OfWar);
    /// <summary>A war or a preparation is planned or running.</summary>
    public bool Mustering => plans.Any(p => p.Name == Alarmed) || acts.Any(OfWar);
    /// <summary>A war or a preparation left the stage. True when it played to its end: not after a truce.</summary>
    public event Action<Act, bool>? Ended;
    public event Action<War>? BattleBegan;

    static bool OfWar(Act act) => act is War or Drill;

    /// <summary>
    /// Plans a war, or a preparation for the massive one. Other plans of those who take part are dropped. Nothing happens while a war is fought.
    /// </summary>
    /// <param name="island">A short war is fought here, if there is a choice.</param>
    /// <param name="atOnce">Whatever they do now is cut off, also a preparation. Otherwise it begins as soon as all of them are done with it.</param>
    public void Muster(Call call, Edge edge, int? island = null, bool atOnce = false)
    {
        if (!CanFight || Fighting is not null) return;
        if (call.Kind == Alarm.Prepare)
        {
            if (call.Moment is { } moment && Practice(moment, edge) is { } practice) Send(practice);
            return;
        }
        bool massive = call.Kind == Alarm.Massive;
        var row = Spots.Where(s => Living(s).Length > 0).ToList();
        if (!massive && row.Count > 1) row = Front(row, island);
        var (left, right) = Armies(row);
        Pet[] cast = [.. left.Pets, .. right.Pets];
        Send(new Plan(Alarmed, cast, row.Count > 1, () =>
        {
            var war = new War(this, cast, massive, edge, Kit, call.Surprise);
            war.BattleBegan += () => BattleBegan?.Invoke(war);
            return war;
        }));

        void Send(Plan alarm)
        {
            CallOff();
            if (atOnce) Begin(alarm); else Announce(alarm);
        }
    }

    /// <summary>Drops a war or a preparation that has not begun.</summary>
    public void CallOff() => plans.RemoveAll(p => p.Name == Alarmed);

    void Announce(Plan alarm)
    {
        plans.RemoveAll(p => p.Cast.Any(alarm.Cast.Contains));
        plans.Add(alarm);
    }

    /// <summary>Two neighbours, and not the same two again if others can fight.</summary>
    List<Spot> Front(List<Spot> row, int? island)
    {
        var pairs = row.Zip(row.Skip(1)).ToList();
        if (pairs.Where(p => p.First.Island.Id == island || p.Second.Island.Id == island).ToList() is { Count: > 0 } wanted) pairs = wanted;
        if (pairs.Where(p => p != lastFront).ToList() is { Count: > 0 } others) pairs = others;
        var front = Pick(pairs);
        lastFront = front;
        return [front.First, front.Second];
    }
}
