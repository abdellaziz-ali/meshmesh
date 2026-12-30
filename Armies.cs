namespace AttendanceIsland;

public partial class World
{
    /// <summary>One side of a massive war: its animals from left to right, and the islands they live on.
    /// Without animals it is an army of dummies, on the island of the lone animal it faces.</summary>
    public record Force(Pet[] Pets, Spot[] Islands);

    /// <summary>
    /// Who stands on the left and on the right. The row of islands is cut where the numbers are closest and each island stays whole.
    /// One island is cut into its two halves. A lone animal is on the left. Both are empty when nobody lives here.
    /// </summary>
    public (Force Left, Force Right) Armies()
    {
        Spot[] row = [.. Spots.Where(s => Living(s).Length > 0)];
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
    Plan? Practice(Moment moment, Edge edge)
    {
        var (left, right) = Armies();
        Pet[] cast = [.. left.Pets, .. right.Pets];
        return cast.Length == 0 ? null : new Plan("", cast, cast.Any(p => p.Home != cast[0].Home), () => new Drill(this, cast, moment, edge));
    }

    /// <summary>Show a preparation at once.</summary>
    public void Rehearse(Moment moment, Edge edge) { if (Practice(moment, edge) is { } plan) Begin(plan); }

    readonly List<Actor> heaps = [];

    /// <summary>Sandbags beside the outermost island of each army, outside any scene, so they stay.</summary>
    public void Pile(bool shown)
    {
        foreach (var heap in heaps) Remove(heap);
        heaps.Clear();
        var (left, right) = Armies();
        if (shown && left.Islands.Length > 0) heaps.AddRange([new Heap(-1) { At = left.Islands[0] }, new Heap(1) { At = right.Islands[^1] }]);
        foreach (var heap in heaps) Add(heap);
        Place();
    }
}

/// <summary>A few sandbags on a clod of grass, just outside an island, where they cover no home.</summary>
/// <param name="side">-1 for the left end of the island, 1 for the right.</param>
public class Heap : Actor
{
    public const double Small = 0.7;
    readonly int side;

    public Heap(int side) : base(38, 21, 4, Draw.Sandbags)
    {
        this.side = side;
        (Size, Free, Floating, Art.IsHitTestVisible) = (Small, true, true, false);
        var clod = new System.Windows.Controls.Canvas { Width = 42 };
        Draw.Step(clod);
        Art.Put(clod, -2, 20);
    }

    /// <summary>It keeps to the end of its island when that gets wider, and on the screen.</summary>
    public override void Pose(double clock)
    {
        double half = W * Small / 2 + 2;
        X = Math.Clamp(At.Middle + side * (At.Width / 2 + half - 6), half, Math.Max(half, At.Area.Width - half)) - At.Middle;
        base.Pose(clock);
    }
}
