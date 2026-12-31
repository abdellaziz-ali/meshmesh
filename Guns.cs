using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>Where the sniper of an ambush sits. Only two eyes show.</summary>
public class Bush : Actor
{
    readonly Canvas eyes = new();
    readonly TranslateTransform glance = new();

    public Bush() : base(66, 46, 12, Draw.Bush)
    {
        Art.IsHitTestVisible = false;
        var pupils = new Canvas { RenderTransform = glance };
        foreach (double x in new[] { 22.0, 35 })
        {
            eyes.Oval(x, 20, 10, 12, "#FFFFFF", flat: true).Stroke = Draw.Paint("#23380F");
            pupils.Oval(x + 2.6, 23.4, 5, 6, "#1E1210", flat: true);
        }
        eyes.Children.Add(pupils);
        Art.Children.Add(eyes);
    }

    public bool Shut { set => eyes.Visibility = value ? Visibility.Hidden : Visibility.Visible; }
    /// <summary>Where the eyes look: -1 back, 1 ahead.</summary>
    public double Look { set => glance.X = value * 2.4; }
}

/// <summary>Two tanks and two flames on somebody's back. It makes every move with the one who wears it.</summary>
public class Jetpack : Actor
{
    readonly Actor who;
    readonly ScaleTransform fire = new(1, 1, 0, 23);
    /// <summary>How strong the flames are. 0 is out.</summary>
    public double Power;

    public Jetpack(Actor who, Finish finish) : base(24, 26, 9)
    {
        this.who = who;
        Floating = true;
        Art.IsHitTestVisible = false;
        var flames = new Canvas { RenderTransform = fire };
        foreach (double x in new[] { 1.0, 13 })
        {
            flames.Shape(FormattableString.Invariant($"M {x},23 C {x - 1.4},31 {x + 3},35 {x + 5},42 C {x + 7},35 {x + 11.4},31 {x + 10},23 Z"), "#FF9A1F", "#D9480F");
            flames.Shape(FormattableString.Invariant($"M {x + 2.6},23 C {x + 2},28 {x + 4},30 {x + 5},34 C {x + 6},30 {x + 8},28 {x + 7.4},23 Z"), "#FFF0A8");
        }
        Art.Children.Add(flames);
        Draw.Tanks(Art, finish);
        Follow();
    }

    /// <summary>To the same screen and layer. Called once in every frame.</summary>
    public void Follow() => (At, Free) = (who.At, who.Free);

    public override void Pose(double clock)
    {
        // After everybody has moved, so it never trails behind.
        var (sin, cos) = Math.SinCos(who.Angle * Math.PI / 180);
        double back = -who.Face * 21, up = 8;
        (X, Y, Angle, Face) = (who.X + back * cos + up * sin, who.Y + (who.H - H) / 2 - back * sin + up * cos, who.Angle, who.Face);
        Art.Opacity = At == who.At ? 1 : 0;
        fire.ScaleY = Power * (0.8 + 0.3 * Math.Sin(clock * 47));
        base.Pose(clock);
    }
}

public static partial class Draw
{
    // ---- Modern weapons, held like the others: in the 40x28 space of a cat that faces right. None is modelled on a real make. ----

    public static void Pistol(Canvas c, Finish finish)
    {
        bool toy = finish == Finish.Toy;
        c.Line("M 43.6,13.4 C 43.6,20 50.4,19.6 50.4,13.4", finish.Choose("#1F4E8A", Black), 1.7);
        c.Shape("M 35.4,12 L 43.4,12 L 41.6,24.4 L 33.6,24.4 Z", finish.Choose("#4E8FE0", Black), finish.Choose("#1F4E8A", BlackLine));
        c.Box(34, 4, 21.4, 9.6, finish.Choose("#FF9A3D", Olive), 2.4).Stroke = Paint(finish.Choose("#A8480E", OliveLine));
        c.Box(54, 5, 4.4, 7.4, finish.Choose("#FFD04A", Black), 1.2).Stroke = Paint(finish.Choose("#A8690E", BlackLine));
        c.Shape("M 34.6,4.4 L 33,0.6 L 38,1.4 L 39,4.4 Z", finish.Choose("#FFD04A", Black), finish.Choose("#A8690E", BlackLine));
        if (toy)
        {
            c.Shape("M 58,6.2 L 64.4,4.8 L 64.4,12.6 L 58,11.2 Z", "#D9A56A", "#7A4A18"); // the cork waits in the muzzle
            c.Oval(41.6, 6.2, 5.2, 5.2, "#FFFFFF");
        }
        else
        {
            c.Oval(38.4, 6.6, 6, 4.6, Leaf);
            c.Line("M 37,5.4 L 52.4,5.4", Gleam, 1);
            c.Line("M 47.6,7.6 L 47.6,11.4 M 50.2,7.6 L 50.2,11.4", OliveLine, 1.1);
        }
    }

    public static void Sniper(Canvas c, Finish finish)
    {
        bool toy = finish == Finish.Toy;
        c.Line("M 62,13 L 57.6,23 M 62,13 L 66.4,23", finish.Choose("#5B3FB0", Black), 1.8);
        c.Line("M 50,12 L 75,12", finish.Choose("#FFD04A", Black), 3.4);
        c.Shape("M 41,14.6 L 46,14.6 L 44.4,22.4 L 39.6,22.4 Z", finish.Choose("#5B3FB0", Black), finish.Choose("#35227A", BlackLine));
        c.Shape("M 29.6,11 L 38,9 L 53,9 L 53,15.4 L 38,15.4 L 30.2,20 Z", finish.Choose("#6CC04A", Olive), finish.Choose("#2F6A1C", OliveLine));
        c.Line("M 45.4,5.6 L 45.4,8.8 M 51,5.6 L 51,8.8", finish.Choose("#5B3FB0", Black), 1.8);
        c.Box(39.6, -2.4, 17, 7.6, finish.Choose("#8E6BE8", Black), 2.4).Stroke = Paint(finish.Choose("#35227A", BlackLine));
        c.Oval(54.4, -3.4, 5, 9.6, finish.Choose("#8FD8FF", "#E0584A")).Stroke = Paint(finish.Choose("#35227A", BlackLine));
        if (toy)
        {
            c.Shape("M 72,9.4 L 77,6.6 L 77,17.4 L 72,14.6 Z", "#FFD04A", "#A8690E");
            c.Oval(74.4, 6.4, 11, 11, "#EE4B3C").Stroke = Paint("#8E1F18");
            c.Shape("M 77,7.4 L 80,5 L 83.4,7 L 80.4,8.6 Z", "#4FA33A");
        }
        else
        {
            c.Oval(39, 10, 6, 4.4, Leaf);
            c.Oval(31.6, 12, 5, 3.8, Leaf);
            c.Line("M 42,-1 L 51,-1", Gleam, 1);
            c.Box(73, 9.6, 6, 4.8, Black, 1).Stroke = Paint(BlackLine);
        }
    }

    public static void MachineGun(Canvas c, Finish finish)
    {
        bool toy = finish == Finish.Toy;
        c.Line("M 56,9.6 L 69,9.6", finish.Choose("#FFD04A", Black), 5);
        c.Line("M 60,6.4 L 60,12.8 M 64.4,6.4 L 64.4,12.8", finish.Choose("#E5383B", Metal), 1.6);
        c.Shape("M 36,14 L 42,14 L 40.4,24 L 34.4,24 Z", finish.Choose("#E5383B", Black), finish.Choose("#7D1518", BlackLine));
        c.Line("M 56,13.6 L 55,20.4", finish.Choose("#E5383B", Black), 3.4);
        c.Box(33, 4.6, 24, 10.4, finish.Choose("#35B6C9", Olive), 2.4).Stroke = Paint(finish.Choose("#0F5F6C", OliveLine));
        if (toy)
        {
            // A box of popcorn on top.
            c.Shape("M 38,5 L 36,-8 L 53.4,-8 L 51.4,5 Z", "#FFFFFF", "#A32D2D");
            c.Line("M 41,-6.6 L 42,3.6 M 48.4,-6.6 L 47.4,3.6", "#E5383B", 2.8);
            foreach (var (x, y) in new[] { (35.0, -13.0), (41, -15.4), (47, -13.4) }) c.Oval(x, y, 7.4, 7, "#FFF0BE").Stroke = Paint("#C79A3A");
        }
        else
        {
            c.Oval(41, 11, 13, 13, Black).Stroke = Paint(BlackLine);
            c.Oval(45.4, 15.4, 4.2, 4.2, Metal);
            c.Oval(35, 7, 6.4, 4.8, Leaf);
            c.Line("M 37,5.8 L 54,5.8", Gleam, 1);
            c.Line("M 39.4,4 L 41,0 L 51,0 L 52.6,4", Black, 2);
        }
    }

    /// <summary>Held at the hip: over it both eyes can be seen.</summary>
    public static void Bazooka(Canvas c, Finish finish)
    {
        bool toy = finish == Finish.Toy;
        c.Shape("M 41.4,20.6 L 46.6,20.6 L 45.6,27 L 40.4,27 Z", finish.Choose("#FFD04A", Black), finish.Choose("#A8690E", BlackLine));
        c.Line("M 54,20.6 L 54,25.6", finish.Choose("#FFD04A", Black), 3.2);
        if (toy) Rind(c, 60, 9.6, 12.8);
        else c.Shape("M 62,11.4 C 68,11.4 72,13.4 75.4,16 C 72,18.6 68,20.6 62,20.6 Z", "#C8402C", "#6A1A10"); // the nose of the rocket
        c.Shape("M 36.4,11 L 32.8,9.4 L 32.8,22.6 L 36.4,21 Z", finish.Choose("#4E8FE0", Black), finish.Choose("#1F4E8A", BlackLine));
        c.Box(35.4, 10.4, 27.6, 11.2, finish.Choose("#F0699A", Olive), 3).Stroke = Paint(finish.Choose("#98264E", OliveLine));
        c.Box(60, 9.2, 5, 13.6, finish.Choose("#4E8FE0", Black), 1.6).Stroke = Paint(finish.Choose("#1F4E8A", BlackLine));
        if (toy) foreach (double x in new[] { 38.4, 45.6, 52.8 }) c.Oval(x, 13.8, 4.4, 4.4, "#FFFFFF");
        else
        {
            foreach (var (x, y) in new[] { (37.8, 15.2), (45, 12.2), (51.6, 15.8) }) c.Oval(x, y, 6.4, 4.4, Leaf);
            c.Line("M 38.4,12.2 L 58,12.2", Gleam, 1.1);
        }
        c.Line("M 49,10 L 49,6.6 L 53,6.6", finish.Choose("#4E8FE0", Black), 1.9); // to aim with
    }

    public static void Grenade(Canvas c, Finish finish)
    {
        if (finish == Finish.Toy)
        {
            c.Oval(36.4, 1, 17, 21.6, "#FFF4E2").Stroke = Paint("#B79A74");
            c.Line("M 38.4,12 L 41.4,9 L 44.4,12.6 L 47.6,9 L 51,12", "#E5383B", 1.9);
            foreach (var (x, y, colour) in new[] { (40.4, 4.4, "#4E8FE0"), (46.4, 4, "#6CC04A"), (41, 15, "#6CC04A"), (46.4, 15.4, "#4E8FE0") }) c.Oval(x, y, 3, 3, colour);
            return;
        }
        c.Oval(36, 5, 17, 18, Olive).Stroke = Paint(OliveLine);
        c.Oval(44, 13, 5.6, 5, Leaf);
        c.Line("M 37.4,12 L 51.6,12", OliveLine, 1.2);
        c.Line("M 39,10.4 C 40,8.4 41.4,7.2 43.4,6.6", Gleam, 1.2);
        c.Box(41, 0.6, 7.4, 5.4, Black, 1).Stroke = Paint(BlackLine);
        c.Line("M 47,1.4 C 53,1.4 55.4,5 55.6,11.4", Metal, 2);
        c.Line("M 41,2.6 C 36.6,-2.4 32.4,1.4 34.6,4 C 36,5.8 39,5 41,2.6", Metal, 1.3); // the ring
    }

    // ---- What they shoot, flying to the right ----

    /// <summary>10 by 8.</summary>
    public static void Cork(Canvas c)
    {
        c.Shape("M 0,1.4 L 10,0 L 10,8 L 0,6.6 Z", "#D9A56A", "#7A4A18");
        c.Oval(3, 2.4, 1.6, 1.6, "#9A6A34");
        c.Oval(6.4, 4.4, 1.6, 1.6, "#9A6A34");
    }

    /// <summary>11 by 10.</summary>
    public static void Popcorn(Canvas c)
    {
        foreach (var (x, y) in new[] { (0.0, 3.4), (4.6, 4), (2.6, 0) }) c.Oval(x, y, 6.2, 6, "#FFF4CC").Stroke = Paint("#C79A3A");
        c.Oval(4.4, 4.6, 2.6, 2.4, "#E0A030");
    }

    /// <summary>16 by 16.</summary>
    public static void Watermelon(Canvas c) => Rind(c, 0, 0, 16);

    static void Rind(Canvas c, double x, double y, double wide)
    {
        c.Oval(x, y, wide, wide, "#4DAF4A").Stroke = Paint("#1F5A1E");
        double k = wide / 16;
        string P(double a, double b) => FormattableString.Invariant($"{x + a * k:0.##},{y + b * k:0.##}");
        c.Line($"M {P(5, 1.6)} C {P(2.6, 5)} {P(2.6, 11)} {P(5, 14.4)} M {P(8.6, 1.2)} C {P(8, 5)} {P(8, 11)} {P(8.6, 14.8)} M {P(12, 2.2)} C {P(14, 6)} {P(14, 10)} {P(12, 13.8)}", "#1F6E2A", 1.5 * k);
    }

    /// <summary>13 by 15.</summary>
    public static void PaintedEgg(Canvas c)
    {
        c.Oval(0, 0, 13, 15, "#FFF4E2").Stroke = Paint("#B79A74");
        c.Line("M 1.4,8 L 4,6 L 6.4,8.6 L 9,6 L 11.6,8", "#E5383B", 1.5);
        c.Oval(3.6, 2.2, 2.2, 2.2, "#4E8FE0");
        c.Oval(7.6, 10.6, 2.2, 2.2, "#6CC04A");
    }

    /// <summary>13 by 6.</summary>
    public static void Bullet(Canvas c)
    {
        c.Shape("M 0,0.4 L 6,0.4 L 6,5.6 L 0,5.6 Z", "#F2B632", "#8A5A0A");
        c.Shape("M 6,0.4 C 10,0.4 12,1.8 13,3 C 12,4.2 10,5.6 6,5.6 Z", "#D98A4A", "#7A3E14");
    }

    /// <summary>26 by 13.</summary>
    public static void Rocket(Canvas c)
    {
        c.Shape("M 7,3.4 L 1,0 L 3,6.5 L 1,13 L 7,9.6 Z", Black, BlackLine);
        c.Box(4, 3, 14, 7, Olive, 1).Stroke = Paint(OliveLine);
        c.Shape("M 18,3 C 22,3 24.6,4.8 26,6.5 C 24.6,8.2 22,10 18,10 Z", "#C8402C", "#6A1A10");
        c.Line("M 6.4,4.6 L 16,4.6", Gleam, 0.9);
        c.Oval(10, 5.8, 4.6, 3, Leaf);
    }

    /// <summary>13 by 16.</summary>
    public static void RoundGrenade(Canvas c)
    {
        c.Oval(0, 3.6, 12.4, 12.4, Olive).Stroke = Paint(OliveLine);
        c.Line("M 1,9 L 11.4,9", OliveLine, 1);
        c.Oval(6, 10, 4, 3.4, Leaf);
        c.Line("M 2.4,7.6 C 3,6.2 4,5.4 5.4,5", Gleam, 1);
        c.Box(3.6, 0, 5.4, 4.4, Black, 0.8).Stroke = Paint(BlackLine);
        c.Line("M 8.4,1 C 12,1 12.6,3.6 12.6,7", Metal, 1.5);
    }

    // ---- What comes with them ----

    /// <summary>A quarter of a watermelon, 15 by 10.</summary>
    public static void MelonSlice(Canvas c)
    {
        c.Shape("M 0,1 L 15,1 C 14.4,7 11.4,10 7.5,10 C 3.6,10 0.6,7 0,1 Z", "#4DAF4A", "#1F5A1E");
        c.Shape("M 1.8,1 L 13.2,1 C 12.6,5.6 10.4,8 7.5,8 C 4.6,8 2.4,5.6 1.8,1 Z", "#F2526A");
        foreach (var (x, y) in new[] { (4.4, 2.6), (7.0, 4.6), (9.8, 2.6) }) c.Oval(x, y, 1.2, 1.8, "#2C1A02");
    }

    /// <summary>The light of the sniper, 9 by 9.</summary>
    public static void RedDot(Canvas c)
    {
        c.Oval(0, 0, 9, 9, "#66FF2A2A", flat: true);
        c.Oval(2, 2, 5, 5, "#FF1F1F", flat: true);
        c.Oval(3.6, 3.4, 1.8, 1.8, "#FFFFFF", flat: true);
    }

    /// <summary>What a dud has to say, 34 by 36.</summary>
    public static void BoomFlag(Canvas c)
    {
        c.Line("M 3,36 L 3,2", "#8A5A2C", 2);
        c.Shape("M 3,1.4 C 12,-1.4 22,4 34,1.4 L 34,20 C 22,22.6 12,17.4 3,20 Z", "#FFF6E0", "#A8480E");
        c.Put(new TextBlock { Text = "بوم", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Paint("#D9382A"), Width = 30, TextAlignment = TextAlignment.Center }, 3.6, 0.6);
    }

    public static void Bush(Canvas c)
    {
        foreach (var (x, y, d, colour) in new[] { (0.0, 20.0, 26.0, "#4E8C2C"), (40, 20, 26, "#4E8C2C"), (8, 6, 27, "#5FA035"), (31, 6, 27, "#5FA035"), (20, 0, 26, "#74B843") })
            c.Oval(x, y, d, d, colour).Stroke = Paint("#2F5E14");
        c.Shape("M 6,28 C 14,22 52,22 60,28 L 62,46 L 4,46 Z", "#5FA035");
        c.Line("M 12,14 L 15,10 M 50,13 L 53,17 M 29,6 L 33,4 M 10,36 L 14,33 M 52,38 L 56,35 M 30,40 L 34,37", "#A6DC6E", 1.8);
        foreach (var (x, y) in new[] { (14.0, 38.0), (48, 30) }) c.Oval(x, y, 3.4, 3.4, "#E5383B");
    }

    public static void Tanks(Canvas c, Finish finish)
    {
        foreach (double x in new[] { 1.0, 13 })
        {
            c.Shape(FormattableString.Invariant($"M {x + 1.6},20 L {x + 8.4},20 L {x + 10},25 L {x},25 Z"), finish.Choose("#5B6B7E", Black), finish.Choose("#2F3B4A", BlackLine));
            c.Box(x, 1, 10, 20, finish.Choose("#E5483F", Olive), 5).Stroke = Paint(finish.Choose("#7D1518", OliveLine));
            c.Line(FormattableString.Invariant($"M {x + 3},5 L {x + 3},15"), finish.Choose("#FFC0B8", Gleam), 1.3);
        }
        c.Box(3, 9, 18, 4, finish.Choose("#FFD04A", Black), 1).Stroke = Paint(finish.Choose("#A8690E", BlackLine));
    }
}
