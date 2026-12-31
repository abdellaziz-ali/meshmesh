using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>A vehicle, drawn facing right in two parts, so that an animal fits between them. It never feels the mouse.</summary>
public abstract class Machine : Actor
{
    /// <summary>What is drawn before the one who sits in it.</summary>
    public readonly Actor Front;
    /// <summary>The height of an animal's feet in it. Only its head is seen.</summary>
    readonly double feet;
    /// <summary>What can be seen of the animal lies between these two, measured from the top.</summary>
    readonly double roof, sill;
    readonly double middle;
    int seat;

    /// <param name="seat">The layer of the animal. The two parts lie behind and before it.</param>
    /// <param name="middle">Where its head is, from the left.</param>
    protected Machine(double w, double h, int seat, double middle, double feet, double roof, double sill) : base(w, h, seat - 1)
    {
        (this.seat, this.middle, this.feet, this.roof, this.sill) = (seat, middle, feet, roof, sill);
        Front = new Actor(w, h, seat + 1) { Floating = true };
        Front.Art.RenderTransform = Art.RenderTransform; // the same one: it turns and grows with the other part
        Art.IsHitTestVisible = Front.Art.IsHitTestVisible = false;
        Floating = true;
    }

    /// <summary>Nearer to the front or further back. The animal in it follows with the next move.</summary>
    public void Layer(int seat)
    {
        this.seat = seat;
        Panel.SetZIndex(Art, seat - 1);
        Panel.SetZIndex(Front.Art, seat + 1);
    }

    /// <summary>A place on the drawing, as it is now on the stage: from the middle of the platform, and up from the ground.</summary>
    public (double X, double Y) On(double x, double y)
    {
        var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
        double side = (x - W / 2) * Face * Size, up = (H - y) * Size - H / 2;
        return (X + side * cos + up * sin, Y + H / 2 + up * cos - side * sin);
    }

    /// <summary>Everything that belongs to it comes along. To be called after each move.</summary>
    public void Carry(Animal? rider)
    {
        (Front.At, Front.Free, Front.X, Front.Y) = (At, Free, X, Y);
        if (rider is null) return;
        // The head is before the body, more so in the flat drawings. In 3D it is higher. A giraffe sits lower.
        double low = feet - (Animal.Solid ? 15 : 0) - (rider.Species == Species.Giraffe ? 21 : 0);
        var (x, y) = On(middle - (Animal.Solid ? 7 : 12), H - low);
        var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
        rider.At = At;
        (rider.Free, rider.Floating, rider.Airborne, rider.Vy) = (Free, true, true, 0);
        (rider.Size, rider.Angle, rider.Face) = (Size, Angle, Face < 0 ? -1 : 1);
        // An animal turns round its middle, 14 above its feet.
        (rider.X, rider.Y) = (x + 14 * sin, y - 14 + 14 * cos);
        Panel.SetZIndex(rider.Art, seat);
        double Local(double fromTop) => 28 - (H - fromTop - low) / 1.25; // as big as an animal is drawn
        double top = Local(roof), end = Local(sill);
        if (rider.Art.Clip is not RectangleGeometry { Rect: var seen } || seen.Top != top) rider.Art.Clip = new RectangleGeometry(new Rect(-200, top, 440, end - top));
    }

    /// <summary>All of it can be seen again.</summary>
    public static void Release(Animal rider)
    {
        rider.Art.Clip = null;
        Panel.SetZIndex(rider.Art, 10);
    }
}

/// <summary>A round little helicopter that belongs to no country.</summary>
public class Copter : Machine
{
    public const double Wide = 150, High = 96;
    readonly ScaleTransform blades = new(1, 1), tail = new(1, 1);

    /// <param name="alone">Nobody flies it but a duck.</param>
    public Copter(Side side, Finish finish, bool alone = false) : base(Wide, High, 10, 92, 29, 25, 74)
    {
        Free = Front.Free = true;
        Draw.CopterBack(Art, side, finish);
        if (alone)
        {
            var duck = new Canvas { RenderTransform = new ScaleTransform(3, 3) };
            Draw.Duck(duck);
            Art.Put(duck, 74, 30);
        }
        Art.Put(Draw.Blades(60, finish), 88, 8).RenderTransform = blades;
        Art.Put(Draw.Blades(11, finish), 8, 27).RenderTransform = new TransformGroup { Children = { tail, new RotateTransform(90) } };
        Draw.CopterFront(Front.Art, side, finish);
    }

    public override void Pose(double clock)
    {
        blades.ScaleX = 0.25 + 0.75 * Math.Abs(Math.Sin(clock * 19));
        tail.ScaleX = 0.25 + 0.75 * Math.Abs(Math.Cos(clock * 23));
        base.Pose(clock);
    }
}

/// <summary>A small tank with one hatch. It stands before the soldiers of its own island until it breaks down.</summary>
public class Tank : Machine
{
    public const double Wide = 126, High = 58, WithDriver = 92;
    /// <summary>The end of its barrel, from the left and from the top.</summary>
    public const double MuzzleX = 126, MuzzleY = 18;
    readonly TranslateTransform barrel = new();
    readonly RotateTransform[] wheels;
    double last = double.NaN, then;
    /// <summary>1 right after a shot. The barrel comes forward again by itself.</summary>
    public double Kick;

    public Tank(Side side, Finish finish) : base(Wide, High, 12, 62, 37, -200, 16)
    {
        Draw.TankBack(Art, finish);
        Front.Art.Put(Draw.Barrel(finish), 0, 0).RenderTransform = barrel;
        Draw.TankFront(Front.Art, side, finish);
        wheels = [.. Enumerable.Range(0, 5).Select(i =>
        {
            var turn = new RotateTransform(i * 25, 6.5, 6.5);
            Front.Art.Put(Draw.Wheel(finish), 13 + i * 21.8, 43).RenderTransform = turn;
            return turn;
        })];
    }

    public override void Pose(double clock)
    {
        double way = double.IsNaN(last) ? 0 : (X - last) * Face / Size;
        last = X;
        foreach (var wheel in wheels) wheel.Angle += way * 180 / Math.PI / 6.5;
        barrel.X = -13 * Kick;
        Kick = Math.Max(0, Kick - 3.6 * (clock - then));
        then = clock;
        base.Pose(clock);
    }
}

public static partial class Draw
{
    // ---- Vehicles. Bright: the colour of the army. Military: olive with camouflage, and the badge on its colour. ----

    static (string Fill, string Line, string Dark) Body(Side side, Finish finish)
    {
        var (fill, line) = Colours(side);
        return finish == Finish.Toy ? (fill, line, "#4E8FE0") : (Olive, OliveLine, Black);
    }

    /// <summary>The paw or the fish of the army on a round badge, 26 by 26.</summary>
    static void Badge(Canvas c, Side side, double x, double y)
    {
        var (fill, line) = Colours(side);
        c.Oval(x, y, 26, 26, fill).Stroke = Paint(line);
        Emblem(c, side, x + 5, y + (side == Side.Left ? 3.6 : 5), 0.8);
    }

    public static Canvas Blades(double half, Finish finish)
    {
        var c = new Canvas();
        c.Put(new System.Windows.Shapes.Ellipse { Width = half * 2, Height = half * 0.16, Fill = Paint("#40A8B4BE") }, -half, -half * 0.08);
        c.Line(FormattableString.Invariant($"M {-half},0 L {half},0"), finish.Choose("#E5483F", BlackLine), half > 20 ? 3.6 : 2.4);
        foreach (int s in new[] { -1, 1 }) c.Line(FormattableString.Invariant($"M {s * half * 0.8},0 L {s * half},0"), "#FFCF3A", half > 20 ? 3.6 : 2.4);
        return c;
    }

    public static void CopterBack(Canvas c, Side side, Finish finish)
    {
        var (fill, line, dark) = Body(side, finish);
        c.Shape("M 56,42 L 12,36 C 6,36 6,46 12,47 L 56,68 Z", fill, line);
        c.Shape("M 14,42 L 1,22 C 1,18 10,18 13,22 L 26,39 Z", dark, line);
        if (finish == Finish.Army) c.Shape("M 24,40 C 30,38 34,42 40,41 L 42,50 C 36,54 28,50 24,47 Z", Leaf);
        c.Line("M 88,8 L 88,24", finish.Choose("#8A94A0", Metal), 5);
        c.Oval(83, 3, 10, 9, finish.Choose("#FFCF3A", Black)).Stroke = Paint(finish.Choose("#A8690E", BlackLine));
        // Inside.
        c.Shape("M 56,60 L 56,28 C 70,20 108,20 120,28 C 128,36 133,48 134,62 L 134,70 L 56,70 Z", finish.Choose("#D8EEFB", "#C3CEB4"), line);
        c.Box(58, 38, 9, 32, finish.Choose("#E5483F", Black), 4);
    }

    public static void CopterFront(Canvas c, Side side, Finish finish)
    {
        var (fill, line, dark) = Body(side, finish);
        c.Line("M 70,82 L 64,92 M 112,82 L 118,92", finish.Choose("#56606C", Black), 3.4);
        c.Line("M 46,92.4 L 130,92.4 C 135,92.4 137,90 138,87", finish.Choose("#56606C", Black), 3.6);
        // The windscreen, the roof and the hump of the engine behind the seat.
        c.Shape("M 118,28 C 128,36 134,48 135,60 L 126,60 C 125,48 120,38 112,29 Z", "#66BFE6FB", line);
        c.Shape("M 44,32 C 50,20 66,17 88,17 C 108,17 118,22 124,30 C 112,26 72,25 64,31 L 62,60 L 40,54 C 38,46 40,38 44,32 Z", fill, line);
        c.Shape("M 38,50 C 46,54 54,59 66,59 L 128,59 C 142,60 146,72 134,79 C 114,88 72,88 56,80 C 46,74 38,62 38,50 Z", fill, line);
        if (finish == Finish.Army)
        {
            c.Shape("M 46,34 C 52,28 60,32 60,38 C 60,46 50,48 45,44 Z", Leaf);
            c.Shape("M 104,61 C 112,60 122,61 126,66 C 122,72 110,72 104,68 Z", Leaf);
            c.Shape("M 52,64 C 58,62 64,66 66,72 C 62,78 56,76 53,72 Z", Leaf);
            c.Line("M 70,20.6 C 82,19.2 100,19.4 110,22.6", Gleam, 1.4);
        }
        else
        {
            c.Line("M 50,71 C 66,79 116,80 137,71", "#FFFFFF", 3.4);
            c.Line("M 70,20.6 C 82,19.2 100,19.4 110,22.6", "#FFFFFF", 1.8);
        }
        c.Oval(133, 63, 8, 8, "#FFF3B0").Stroke = Paint(line);
        Badge(c, side, 76, 58);
    }

    public static void TankBack(Canvas c, Finish finish)
    {
        // The open lid of the hatch.
        c.Shape("M 44,14 C 36,8 36,-4 42,-10 C 46,-8 49,6 49,14 Z", finish.Choose("#4E8FE0", Leaf), finish.Choose("#1F4E8A", OliveLine));
    }

    public static Canvas Barrel(Finish finish)
    {
        var c = new Canvas();
        c.Shape("M 84,14 L 118,12 L 118,24 L 84,26 Z", finish.Choose("#FFFFFF", Olive), finish.Choose("#85B7EB", OliveLine));
        c.Box(114, 9.6, 12, 17, finish.Choose("#E5483F", Black), 3).Stroke = Paint(finish.Choose("#7D1518", BlackLine));
        if (finish == Finish.Army) c.Line("M 90,15.6 L 111,14.6", Gleam, 1.2); else c.Line("M 95,14 L 95,25 M 105,13.4 L 105,24.4", "#E5483F", 3);
        return c;
    }

    public static Canvas Wheel(Finish finish)
    {
        var c = new Canvas();
        c.Oval(0, 0, 13, 13, finish.Choose("#FFCF3A", Metal)).Stroke = Paint(finish.Choose("#A8690E", BlackLine));
        c.Line("M 6.5,2.6 L 6.5,10.4 M 2.6,6.5 L 10.4,6.5", finish.Choose("#A8690E", Black), 1.6);
        return c;
    }

    public static void TankFront(Canvas c, Side side, Finish finish)
    {
        var (fill, line, dark) = Body(side, finish);
        c.Shape("M 36,32 C 36,18 42,12 52,12 L 78,12 C 90,13 96,22 96,32 Z", fill, line);
        c.Box(46, 9, 32, 5, dark, 2.4).Stroke = Paint(line);
        c.Shape("M 4,40 L 16,29 L 108,29 L 122,38 L 118,46 L 8,46 Z", fill, line);
        if (finish == Finish.Army)
        {
            c.Shape("M 76,16 C 84,14 92,20 92,26 C 86,30 78,27 76,22 Z", Leaf);
            c.Shape("M 18,31 C 26,29 34,33 38,38 C 32,42 22,41 17,38 Z", Leaf);
            c.Shape("M 92,32 C 100,30 108,32 111,36 C 106,41 96,40 92,37 Z", Leaf);
            c.Line("M 20,30.8 L 52,30.8", Gleam, 1.2);
        }
        else c.Line("M 14,36 L 116,36", "#FFFFFF", 2.6);
        c.Box(3, 41, 120, 17, finish.Choose("#4A5361", BlackLine), 8.5).Stroke = Paint("#15181A");
        c.Oval(113, 31, 6, 6, "#FFF3B0").Stroke = Paint(line);
        Badge(c, side, 48, 15);
    }

    /// <summary>What a fly-past pulls along: words on a cloth, 150 by 26, and a rope to whoever pulls it.</summary>
    /// <param name="way">Where the helicopter is: 1 to the right, -1 to the left.</param>
    public static void Streamer(Canvas c, Side side, string words, double way)
    {
        var (fill, line) = Colours(side);
        double end = way > 0 ? 150 : 0;
        c.Line(FormattableString.Invariant($"M {end},13 L {end + way * 34},13"), "#6B665F", 1.2);
        c.Shape(way > 0 ? "M 150,1 C 110,5 60,-3 0,2 L 10,13 L 0,25 C 60,21 110,29 150,25 Z" : "M 0,1 C 40,5 90,-3 150,2 L 140,13 L 150,25 C 90,21 40,29 0,25 Z", fill, line);
        c.Put(new TextBlock { Text = words, Width = 150, TextAlignment = TextAlignment.Center, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, FlowDirection = FlowDirection.RightToLeft }, 0, 3);
    }

    // ---- What they drop and shoot ----

    /// <summary>Full of water, 18 by 24, with the knot on top.</summary>
    public static void WaterBalloon(Canvas c)
    {
        c.Shape("M 6.4,0 L 11.6,0 L 9.8,4 L 8.2,4 Z", "#D84A86", "#98264E");
        c.Shape("M 9,3 C 14,6 18,10 18,15 C 18,21 14,24 9,24 C 4,24 0,21 0,15 C 0,10 4,6 9,3 Z", "#F0699A", "#98264E");
        c.Line("M 4,13 C 4,11 5,9.6 6.6,8.6", "#FFD3E2", 1.8);
    }

    /// <summary>Round and black as in every cartoon, 18 by 24, nose down.</summary>
    public static void Bomb(Canvas c)
    {
        c.Shape("M 2,0 L 16,0 L 12,8 L 6,8 Z", Metal, BlackLine);
        c.Shape("M 9,4 C 15,7 18,11 18,15 C 18,21 13,24 9,24 C 5,24 0,21 0,15 C 0,11 3,7 9,4 Z", Black, BlackLine);
        c.Line("M 1.4,11.6 C 6,13.6 12,13.6 16.6,11.6", "#FFCF3A", 1.8);
        c.Line("M 3.6,18.6 C 3,17.4 2.8,16.4 3,15.4", Gleam, 1.4);
    }

    /// <summary>26 by 12, to the right.</summary>
    public static void Shell(Canvas c)
    {
        c.Shape("M 0,0.6 L 15,0.6 C 21,1 25,4 26,6 C 25,8 21,11 15,11.4 L 0,11.4 Z", "#F2B632", "#8A5A0A");
        c.Shape("M 15,0.6 C 21,1 25,4 26,6 C 25,8 21,11 15,11.4 Z", Black, BlackLine);
        c.Line("M 2,3 L 13,3", "#FFF0A8", 1.3);
    }

    /// <summary>Water or snow that bursts, 72 by 44, standing on the ground.</summary>
    public static void Splosh(Canvas c, string fill, string line)
    {
        c.Shape("M 8,44 C 2,34 0,24 2,14 C 8,20 12,24 16,30 C 15,18 17,8 22,0 C 27,8 29,16 30,24 C 33,16 38,8 46,3 C 46,13 45,20 44,28 C 50,20 57,15 66,12 C 67,24 66,34 62,44 Z", fill, line);
        c.Shape("M 18,44 C 16,38 16,34 18,30 C 22,34 24,36 27,39 C 28,33 30,28 34,24 C 38,30 39,34 40,38 C 44,33 48,30 54,28 C 54,34 53,40 50,44 Z", "#FFFFFF");
        foreach (var (x, y, d) in new[] { (10.0, 3.0, 6.0), (56, 0, 7), (32, -8, 5), (70, 26, 5), (-6, 28, 5) }) c.Oval(x, y, d, d, fill).Stroke = Paint(line);
    }

    // ---- The radio of a general, in the paw. One drawing for each look, as the 3D pieces are kept by their drawing. ----

    public static void ToyRadio(Canvas c) => Radio(c, Finish.Toy);
    public static void ArmyRadio(Canvas c) => Radio(c, Finish.Army);

    public static Action<Canvas> Radio(this Finish finish) => finish == Finish.Toy ? ToyRadio : ArmyRadio;

    static void Radio(Canvas c, Finish finish)
    {
        c.Line("M 47,3 L 51,-13", finish.Choose("#8A94A0", Metal), 1.6);
        c.Oval(49.4, -16, 4, 4, "#E5483F");
        c.Box(36, 2, 14, 21, finish.Choose("#4E8FE0", Olive), 2.4).Stroke = Paint(finish.Choose("#1F4E8A", OliveLine));
        c.Line("M 39,6 L 47,6 M 39,9 L 47,9 M 39,12 L 47,12", finish.Choose("#FFFFFF", Black), 1.4);
        c.Oval(40.6, 15.4, 5, 5, finish.Choose("#FFCF3A", "#E5483F"));
    }
}
