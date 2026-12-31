using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

// The odd things that turn up around a war: for the spies, and for the surprises between the acts. None of them takes clicks.

/// <summary>A small drone with four rotors, one big eye, and a hook on a string. It stands on the point of its hook.</summary>
public class Drone : Actor
{
    /// <summary>From the point of the hook up to where a helmet hangs on it.</summary>
    public const double Hook = 9;
    readonly ScaleTransform[] rotors = [new(1, 1, 11, 0), new(1, 1, 11, 0)];
    readonly Canvas cargo = new(), yarn = new();

    public Drone(Finish finish) : base(64, 44, 32)
    {
        Free = Floating = true;
        Art.IsHitTestVisible = false;
        string shell = finish.Choose("#FFC52E", Draw.Olive), line = finish.Choose("#A8690E", Draw.OliveLine), dark = finish.Choose("#4E8FE0", Draw.Black);
        Art.Line("M 32,22 L 32,34 C 32,39 38,39 37.4,34.6", "#3E4654", 1.8);
        Art.Put(cargo, 0, 0);
        Art.Line("M 14,13 L 50,13", dark, 3.6);
        Art.Line("M 24,20 L 19,27 M 40,20 L 45,27 M 15,27 L 23,27 M 41,27 L 49,27", dark, 1.8);
        for (int i = 0; i < 2; i++)
        {
            double x = 1 + i * 40;
            Art.Box(x + 8.4, 6, 5.2, 9, dark, 1.5);
            var rotor = new Canvas { RenderTransform = rotors[i] };
            rotor.Oval(0, 0, 22, 5, finish.Choose("#C8E5383B", "#C898A2A8"), true);
            rotor.Oval(3, 1.2, 16, 1.6, "#A0FFFFFF", true);
            Art.Put(rotor, x, 3);
        }
        Art.Shape("M 20,14 C 20,6 44,6 44,14 C 44,24 20,24 20,14 Z", shell, line);
        if (finish == Finish.Army) Art.Oval(23, 10, 7, 4.6, Draw.Leaf);
        Art.Oval(27, 10, 10, 10, "#FFFFFF").Stroke = Draw.Paint(line);
        Art.Oval(29.8, 12.4, 5.4, 5.4, "#1A1A2E", true);
        Art.Oval(31, 13, 1.8, 1.8, "#FFFFFF");
        Art.Put(yarn, 0, 0);
    }

    /// <summary>What hangs on the hook, 34 by 17.</summary>
    public Action<Canvas>? Load
    {
        set
        {
            cargo.Children.Clear();
            if (value is null) return;
            var art = new Canvas();
            value(art);
            cargo.Put(art, 15, 44 - Hook - 5);
        }
    }

    /// <summary>Wrapped in yarn.</summary>
    public void Tie() => yarn.Line("M 12,8 C 20,26 28,2 36,24 C 42,4 50,22 54,8 M 16,20 C 26,4 38,26 48,10 M 22,6 C 20,20 30,26 42,20 M 48,18 C 54,24 50,32 57,36", "#E8578A", 2);

    public override void Pose(double clock)
    {
        for (int i = 0; i < 2; i++) rotors[i].ScaleX = 0.35 + 0.65 * Math.Abs(Math.Cos(clock * 37 + i));
        base.Pose(clock);
    }
}

/// <summary>A cardboard box, upside down, for one spy. Two eyes look out of it, and two feet come out when it walks.</summary>
public class Carton : Actor
{
    readonly Canvas eyes = new(), feet = new(), box = new();
    readonly ScaleTransform lids = new(1, 1, 0, 23);
    readonly TranslateTransform lift = new();
    readonly RotateTransform waddle = new(0, 30, 48);

    /// <summary>It is only a box.</summary>
    public bool Still;
    /// <summary>Nobody is under it any more.</summary>
    public bool Empty { set => eyes.Visibility = feet.Visibility = value ? Visibility.Hidden : Visibility.Visible; }

    public Carton() : base(60, 50, 16)
    {
        Floating = true;
        Art.IsHitTestVisible = false;
        foreach (double x in new[] { 15.0, 34 }) feet.Oval(x, 42, 11, 8, "#8A5A2C").Stroke = Draw.Paint("#4A2C10");
        Art.Children.Add(feet);
        box.RenderTransform = new TransformGroup { Children = { waddle, lift } };
        // The flaps stand off at the bottom.
        box.Shape("M 5,43 L 0,50 L 14,50 L 16,43 Z", "#C08B52", "#6B4520");
        box.Shape("M 55,43 L 60,50 L 46,50 L 44,43 Z", "#C08B52", "#6B4520");
        box.Box(4, 5, 52, 43, "#D9A869", 1.5).Stroke = Draw.Paint("#6B4520");
        box.Shape("M 4,6 L 12,0 L 48,0 L 56,6 Z", "#EBC48C", "#6B4520");
        box.Box(26, 0, 8, 13, "#C8F1E3B4");
        box.Shape("M 40,40 L 40,32 L 37,32 L 41.5,27 L 46,32 L 43,32 L 43,40 Z M 48,40 L 48,32 L 45.4,32 L 49.5,27 L 53.4,32 L 51,32 L 51,40 Z", "#8A5A2C");
        foreach (double x in new[] { 14.0, 32 })
        {
            box.Box(x, 17, 14, 12, "#24170E", 3);
            eyes.Oval(x + 2.6, 18.6, 8.8, 9, "#FFFFFF", true);
            eyes.Oval(x + 6, 21, 4, 4.8, "#14100E", true);
        }
        eyes.RenderTransform = lids;
        box.Children.Add(eyes);
        Art.Children.Add(box);
    }

    public override void Pose(double clock)
    {
        double step = Math.Sin(clock * 15);
        lift.Y = Moving ? -4 - Math.Abs(step) * 2 : 0;
        waddle.Angle = Moving ? step * 4 : 0;
        for (int i = 0; i < 2; i++) Canvas.SetTop(feet.Children[i], Moving ? 42 - Math.Max(0, i == 0 ? step : -step) * 4 : 40);
        lids.ScaleY = Still ? 0 : clock % 2.3 < 0.13 ? 0.1 : 1;
        base.Pose(clock);
    }
}

/// <summary>A fat little plane. The pilot is a bird, which needs no plane at all.</summary>
public class Plane : Actor
{
    readonly ScaleTransform blade = new(1, 1, 0, 15);

    public Plane(Finish finish) : base(86, 42, 30)
    {
        Free = Floating = true;
        Art.IsHitTestVisible = false;
        string body = finish.Choose("#E5483F", Draw.Olive), line = finish.Choose("#7D1518", Draw.OliveLine), wing = finish.Choose("#FFCF3A", Draw.Leaf), edge = finish.Choose("#A8690E", Draw.OliveLine);
        foreach (double x in new[] { 38.0, 54 })
        {
            Art.Line(FormattableString.Invariant($"M {x + 3.6},30 L {x + 3.6},36"), "#5F6E7E", 2);
            Art.Oval(x, 34, 8, 8, "#2C2C34").Stroke = Draw.Paint("#111111");
        }
        Art.Shape("M 5,20 L 0,3 L 11,3 L 22,16 Z", wing, edge);
        Art.Oval(47, 0, 13, 13, "#FFE36A").Stroke = Draw.Paint("#A87A08");
        Art.Shape("M 59,5 L 65,7.4 L 59,9.4 Z", "#F47B20", "#993C1D");
        Art.Oval(53, 2.6, 5.4, 5.4, "#BFE3FF").Stroke = Draw.Paint("#2C2C34");
        Art.Oval(55, 4.4, 2, 2, "#111111");
        Art.Shape("M 4,18 C 20,12 44,10 62,12 C 74,13 79,18 79,23 C 79,29 68,34 54,34 C 34,34 16,29 5,24 Z", body, line);
        Art.Line("M 14,18.4 C 28,14.6 40,14 48,13.6", finish.Choose("#FFB4A8", Draw.Gleam), 1.6);
        if (finish == Finish.Army) foreach (var (x, y, w) in new[] { (20.0, 19.0, 11.0), (60, 17, 10) }) Art.Oval(x, y, w, 7, Draw.Leaf);
        Art.Shape("M 34,22 L 58,22 L 48,31 L 20,30 Z", wing, edge);
        Art.Oval(75, 18.4, 8, 10, "#5F6E7E").Stroke = Draw.Paint("#2C2C34");
        var disc = new Canvas { RenderTransform = blade };
        disc.Oval(-2.4, 0, 4.8, 30, finish.Choose("#D8FFF4DC", "#D898A2A8"), true).Stroke = Draw.Paint("#8A5A2C");
        Art.Put(disc, 82.6, 8);
    }

    public override void Pose(double clock)
    {
        blade.ScaleY = 0.3 + 0.7 * Math.Abs(Math.Sin(clock * 41));
        base.Pose(clock);
    }
}

/// <summary>It came to the wrong war.</summary>
public class Hen : Actor
{
    readonly RotateTransform[] legs = [new(0, 14, 24), new(0, 19, 24)];
    readonly RotateTransform wing = new(0, 19, 16);
    readonly TranslateTransform nod = new();
    /// <summary>It beats its wings.</summary>
    public bool Flaps;

    public Hen() : base(34, 34, 27)
    {
        Free = Floating = true;
        Art.IsHitTestVisible = false;
        for (int i = 0; i < 2; i++)
        {
            var leg = new Canvas { RenderTransform = legs[i] };
            double x = 14 + i * 5;
            leg.Line(FormattableString.Invariant($"M {x},24 L {x},33 L {x + 4},33 M {x},33 L {x - 2},33.4"), "#E8881A", 1.8);
            Art.Children.Add(leg);
        }
        Art.Shape("M 24,12 C 26,24 21,28 14,28 C 6,28 3,22 0,11 C 5,14 9,15 13,14 C 17,14 19,9 24,12 Z", "#FFFFFF", "#8A8F98");
        var head = new Canvas { RenderTransform = nod };
        head.Shape("M 20,3 C 19,-1 22,-1.4 23,1 C 23.4,-2.4 27,-2 26.6,1 C 29,-0.6 31,1.6 28.6,4 Z", "#E5383B", "#7D1518");
        head.Shape("M 17,18 C 17,8 18,3 24,3 C 30,3 31,8 29.6,11 C 28,14 26,16 25.6,19 Z", "#FFFFFF", "#8A8F98");
        head.Shape("M 29,7.4 L 34,9.6 L 28.6,11.4 Z", "#FFB020", "#A8690E");
        head.Shape("M 27,11 C 30,12 29.4,15.6 27.4,15.6 C 25.6,15.6 25.6,12 27,11 Z", "#E5383B");
        // Each eye looks somewhere else.
        foreach (var (x, y, d) in new[] { (20.4, 5.0, 5.4), (25, 4.4, 4.6) }) head.Oval(x, y, d, d, "#FFFFFF", true).Stroke = Draw.Paint("#2C1A12");
        head.Oval(21, 5.8, 2, 2, "#111111");
        head.Oval(27, 6.4, 1.8, 1.8, "#111111");
        Art.Children.Add(head);
        var feathers = new Canvas { RenderTransform = wing };
        feathers.Shape("M 19,15 C 18,22 12,24 5,20 C 9,19 10,16 11,15 C 14,14 17,14 19,15 Z", "#E6EAF0", "#8A8F98");
        Art.Children.Add(feathers);
    }

    public override void Pose(double clock)
    {
        double step = Math.Sin(clock * 17);
        for (int i = 0; i < 2; i++) legs[i].Angle = Moving ? step * (i == 0 ? 32 : -32) : 0;
        nod.X = Moving ? step * 1.8 : 0;
        wing.Angle = Flaps ? 45 + Math.Sin(clock * 38) * 50 : 0;
        base.Pose(clock);
    }
}

/// <summary>From very far away. The one who steers it is green, and curious.</summary>
public class FlyingSaucer : Actor
{
    readonly Ellipse[] lamps;

    public FlyingSaucer() : base(92, 44, 31)
    {
        Free = Floating = true;
        Art.IsHitTestVisible = false;
        Art.Oval(36, 6, 20, 18, "#8EDB4F").Stroke = Draw.Paint("#3B6D11");
        Art.Line("M 41,8 L 38,2 M 51,8 L 54,2", "#3B6D11", 1.4);
        foreach (double x in new[] { 38.6, 46.6 }) Art.Oval(x, 10, 6.6, 8.4, "#14240A", true);
        foreach (double x in new[] { 41.6, 49.6 }) Art.Oval(x, 11.4, 2.2, 2.6, "#FFFFFF");
        Art.Shape("M 26,24 C 26,-7 66,-7 66,24 Z", "#5CBFE8FF", "#5B8DB8");
        Art.Line("M 32,17 C 33,10 36,6 40,4", "#D0FFFFFF", 2);
        Art.Shape("M 30,33 L 62,33 C 60,42 54,44 46,44 C 38,44 32,42 30,33 Z", "#6C7A92", "#2F3A50");
        Art.Shape("M 0,28 C 10,19 30,18 46,18 C 62,18 82,19 92,28 C 80,37 62,38 46,38 C 30,38 12,37 0,28 Z", "#B9C3D6", "#46566F");
        Art.Line("M 10,25.4 C 24,20.8 40,20.4 54,20.6", "#FFFFFF", 1.6);
        lamps = [.. new[] { 10.0, 26, 42.6, 59, 75 }.Select((x, i) => Art.Oval(x, i is 0 or 4 ? 25.6 : 28.6, 6.8, 5.6, "#FFE36A", true))];
        foreach (var lamp in lamps) lamp.Stroke = Draw.Paint("#46566F");
    }

    static readonly Brush[] colours = [Draw.Paint("#FF5D8F"), Draw.Paint("#FFE36A"), Draw.Paint("#5DF0C0")];

    public override void Pose(double clock)
    {
        for (int i = 0; i < lamps.Length; i++) lamps[i].Fill = colours[(i + (int)(clock * 6)) % colours.Length];
        base.Pose(clock);
    }
}

public static partial class Draw
{
    // ---- Helmets ----

    /// <summary>The one from the sky. Worn like the other one.</summary>
    public static void GoldHelmet(Canvas c)
    {
        c.Shape("M 20,5 C 19.6,-8.6 39.4,-8.6 39,5 Z", "#FFC52E", "#9A6208");
        c.Box(17.4, 3.4, 24.2, 3.4, "#E09A1A", 1.7).Stroke = Paint("#9A6208");
        c.Shape("M 30.6,-4.8 L 31.8,-2 L 34.8,-1.8 L 32.5,0.2 L 33.2,3.1 L 30.6,1.5 L 28,3.1 L 28.7,0.2 L 26.4,-1.8 L 29.4,-2 Z", "#E5383B", "#7D1518");
        c.Line("M 23,1 C 23.6,-2 25,-3.4 27,-4.2", "#FFF6C8", 1.3);
    }

    /// <summary>Without a head in it, 34 by 17: as big as it looks on a head.</summary>
    public static void LooseHelmet(Canvas c) => Loose(c, Helmet);
    public static void LooseGoldHelmet(Canvas c) => Loose(c, GoldHelmet);

    static void Loose(Canvas c, Action<Canvas> hat)
    {
        var art = new Canvas { RenderTransform = new MatrixTransform(1.36, 0, 0, 1.36, -23.4, 7.6) };
        hat(art);
        c.Children.Add(art);
    }

    // ---- For the spies ----

    /// <summary>In the paw of the one who flies the drone.</summary>
    public static void Remote(Canvas c)
    {
        c.Line("M 50,7 L 56,-7", "#98A2A8", 1.6);
        c.Oval(54, -10, 4.4, 4.4, "#E5383B");
        c.Box(35, 7, 19, 11, "#3E4654", 2.5).Stroke = Paint("#15181A");
        c.Oval(37.4, 9.6, 5, 5, "#FFCF3A");
        c.Oval(46.4, 9.6, 5, 5, "#5DCAA5");
    }

    // ---- The airdrop ----

    /// <summary>34 by 28. Nobody knows what is in it.</summary>
    public static void Supply(Canvas c, Finish finish)
    {
        string line = finish.Choose("#6B3F12", OliveLine), band = finish.Choose("#4E8FE0", Black);
        c.Box(1, 2, 32, 26, finish.Choose("#E0A95E", Olive), 1).Stroke = Paint(line);
        c.Line("M 2,10.6 L 32,10.6 M 2,19.4 L 32,19.4", finish.Choose("#B9773A", Leaf), 1);
        foreach (double x in new[] { 4.0, 25.6 }) c.Box(x, 1, 4.4, 27, band);
        c.Oval(9.4, 7, 15.2, 15.2, "#FFF6E0").Stroke = Paint(line);
        c.Line("M 14,12.6 C 14,8.6 20.4,8.8 20,12.4 C 19.8,14.4 17,14.2 17,16.6", "#E5383B", 2.2);
        c.Oval(15.7, 18, 2.6, 2.6, "#E5383B");
    }

    /// <summary>The same one without its lid.</summary>
    public static void OpenSupply(Canvas c, Finish finish)
    {
        c.Shape("M 2,11 L 5,6 L 29,6 L 32,11 Z", "#3E2614", "#1E1208");
        var art = new Canvas { Clip = new RectangleGeometry(new Rect(0, 10, 34, 18.6)) };
        Supply(art, finish);
        c.Children.Add(art);
    }

    /// <summary>36 by 7.</summary>
    public static void SupplyLid(Canvas c, Finish finish) => c.Box(0, 0, 36, 6.4, finish.Choose("#EBBE7A", Olive), 1.4).Stroke = Paint(finish.Choose("#6B3F12", OliveLine));

    /// <summary>78 by 80, for a crate: its lines meet at the bottom.</summary>
    public static void CargoChute(Canvas c, Finish finish)
    {
        string line = finish.Choose("#1F4E8A", OliveLine);
        c.Line("M 3,30 L 31,80 M 28,33 L 34,80 M 50,33 L 44,80 M 75,30 L 47,80", "#6B665F", 1);
        c.Shape("M 1,31 C 0,-10 78,-10 77,31 C 70,25 58,25 52,32 C 46,26 32,26 26,32 C 20,25 8,25 1,31 Z", finish.Choose("#4E8FE0", Olive), line);
        c.Shape("M 26,32 C 25,12 31,1.6 39,0.6 C 47,1.6 53,12 52,32 C 46,26 32,26 26,32 Z", finish.Choose("#FFE36A", Leaf), line);
    }

    /// <summary>28 by 22. A heart, and no sign of anybody real.</summary>
    public static void FirstAid(Canvas c)
    {
        c.Line("M 9.4,5 L 9.4,1.4 L 18.6,1.4 L 18.6,5", "#8A8F98", 2);
        c.Box(1, 4.4, 26, 17, "#FFFFFF", 3).Stroke = Paint("#8A8F98");
        c.Shape("M 14,19 C 7,14.6 6.4,12 6.4,10.4 C 6.4,6.6 11.8,6 14,9.4 C 16.2,6 21.6,6.6 21.6,10.4 C 21.6,12 21,14.6 14,19 Z", "#E5383B", "#98264E");
    }
}
