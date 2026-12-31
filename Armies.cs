namespace AttendanceIsland;

public partial class World
{
    /// <summary>One side of a war or a preparation: its animals from left to right, and the islands they live on.
    /// Without animals it is an army of dummies, on the island of the lone animal it faces.</summary>
    public record Force(Pet[] Pets, Spot[] Islands);

    /// <summary>
    /// Who stands on the left and on the right. The row of islands is cut where the numbers are closest and each island stays whole.
    /// One island is cut into its two halves. A lone animal is on the left. Both are empty when nobody lives here.
    /// </summary>
    /// <param name="among">Only these islands. All of them when it is left out.</param>
    public (Force Left, Force Right) Armies(IEnumerable<Spot>? among = null)
    {
        Spot[] row = [.. Spots.Where(s => Living(s).Length > 0 && among?.Contains(s) != false)];
        if (row.Length > 1)
        {
            int cut = Campaign.CutAt([.. row.Select(s => Living(s).Length)]);
            Force Of(Spot[] islands) => new([.. islands.SelectMany(s => Living(s).OrderBy(p => p.Index))], islands);
            return (Of(row[..cut]), Of(row[cut..]));
        }
        Pet[] mates = [.. row.SelectMany(Living).OrderBy(p => p.Index)];
        int half = (mates.Length + 1) / 2;
        return (new(mates[..half], row), new(mates[half..], row));
    }

    /// <summary>Everybody prepares for the massive war. Null when nobody lives here.</summary>
    Plan? Practice(Moment moment, Edge edge, Ruse? ruse = null)
    {
        var (left, right) = Armies();
        Pet[] cast = [.. left.Pets, .. right.Pets];
        return cast.Length == 0 ? null : new Plan(Alarmed, cast, Roaming || cast.Any(p => p.Home != cast[0].Home), () => new Drill(this, cast, moment, edge, Kit, ruse));
    }

    /// <summary>Show a preparation at once.</summary>
    /// <param name="ruse">How the spying is done. By lot when it is left out.</param>
    public void Rehearse(Moment moment, Edge edge, Ruse? ruse = null) { if (Practice(moment, edge, ruse) is { } plan) Begin(plan); }

    readonly List<Actor> heaps = [];

    /// <summary>Sandbags beside the outermost island of each army, outside any scene, so they stay.</summary>
    public void Pile(bool shown)
    {
        foreach (var heap in heaps) Remove(heap);
        heaps.Clear();
        var (left, right) = Armies();
        if (shown && left.Islands.Length > 0)
        {
            var (first, last) = (left.Islands[0], right.Islands[^1]);
            heaps.AddRange([new Heap(-1, first == last) { At = first }, new Heap(1, first == last) { At = last }]);
        }
        foreach (var heap in heaps) Add(heap);
        Place();
    }
}

/// <summary>A dummy of hay. It looks to the left, where the lone animal is.</summary>
public class HayMan : Actor
{
    public HayMan() : base(38, 50, 9, Draw.HayMan) => Face = -1;
}

/// <summary>A few sandbags on a clod of grass, just outside an island, where they cover no home.</summary>
/// <param name="side">-1 for the left end of the island, 1 for the right.</param>
/// <param name="shared">The other army has its heap at the other end of the same island.</param>
public class Heap : Actor
{
    public const double Small = 0.7;
    const double Half = 38 * Small / 2 + 2;
    readonly int side;
    readonly bool shared;

    public Heap(int side, bool shared) : base(38, 21, 4, Draw.Sandbags)
    {
        (this.side, this.shared) = (side, shared);
        (Size, Free, Floating, Art.IsHitTestVisible) = (Small, true, true, false);
        var clod = new System.Windows.Controls.Canvas { Width = 42 };
        Draw.Step(clod);
        Art.Put(clod, -2, 20);
    }

    /// <summary>It follows the end of its island. Where the screen ends there, it stands at the other end, behind the heap that may be there.</summary>
    public override void Pose(double clock)
    {
        double beside = At.Width / 2 + Half - 6;
        bool Fits(double x) => At.Middle + x >= Half && At.Middle + x <= At.Area.Width - Half;
        X = side * beside;
        if (!Fits(X) && -side * (beside + (shared ? 2 * Half : 0)) is var other && Fits(other)) X = other;
        base.Pose(clock);
    }
}
