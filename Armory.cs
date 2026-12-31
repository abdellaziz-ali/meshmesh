using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>What one kind of animal fights with.</summary>
/// <param name="Weapon">Held in the paw.</param>
/// <param name="Shot">What flies out of it, drawn flying to the right in a box of ShotWide by ShotTall.</param>
/// <param name="Splash">The colour of a hit.</param>
public record Arm(Action<Canvas> Weapon, Action<Canvas> Shot, double ShotWide, double ShotTall, string Splash);

/// <summary>The flag of an army on a high pole. It waves by itself, away from the island if the screen has room there.</summary>
public class Banner : Actor
{
    const double Pole = 160, Long = 74, High = 46;
    readonly Side side;
    readonly Path cloth;
    readonly Canvas mark = new();
    readonly Brush colour;

    public Banner(Side side) : base(8, Pole, 3)
    {
        this.side = side;
        Floating = true;
        Art.IsHitTestVisible = false;
        Art.Line(FormattableString.Invariant($"M 4,{Pole} L 4,5"), "#8A5A2C", 3.6);
        Art.Oval(0, 0, 8, 8, "#FFCF3A").Stroke = Draw.Paint("#A8690E");
        var (fill, line) = Draw.Colours(side);
        cloth = new Path { Fill = Draw.Paint(fill), Stroke = Draw.Paint(line), StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round };
        colour = cloth.Fill;
        Art.Put(cloth, 4, 9);
        Draw.Emblem(mark, side, 0, 0, 1.3);
        Art.Put(mark, 0, 0);
    }

    /// <summary>It gives up.</summary>
    public bool White
    {
        set
        {
            cloth.Fill = value ? System.Windows.Media.Brushes.White : colour;
            mark.Visibility = value ? System.Windows.Visibility.Hidden : System.Windows.Visibility.Visible;
        }
    }

    public override void Pose(double clock)
    {
        Size = Math.Min(1, (At.Headroom - 3) / Pole);
        double away = side == Side.Left ? -1 : 1, end = At.Middle + X + away * (Long + 8) * Size;
        Face = end > 0 && end < At.Area.Width ? away : -away;
        double Wave(double x) => Math.Sin(clock * 5.5 - x * 0.08) * 6 * x / Long;
        // The left one ends in two points, the right one in a single point.
        double Thin(double x) => side == Side.Left ? 0 : x / Long * High * 0.42;
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            const int parts = 9;
            pen.BeginFigure(new(0, 0), true, true);
            for (int i = 1; i <= parts; i++) Go(Long * i / parts, top: true);
            if (side == Side.Left) pen.LineTo(new(Long - 17, High / 2 + Wave(Long - 17)), true, true);
            for (int i = parts; i >= 0; i--) Go(Long * i / parts, top: false);
            void Go(double x, bool top) => pen.LineTo(new(x, Wave(x) + (top ? Thin(x) : High - Thin(x))), true, true);
        }
        shape.Freeze();
        cloth.Data = shape;
        Canvas.SetLeft(mark, 11);
        Canvas.SetTop(mark, 9 + High / 2 - 13 + Wave(24));
        base.Pose(clock);
    }
}

/// <summary>Every weapon in every look. Each is made once, as the 3D pieces are kept by their drawing.</summary>
public static class Armory
{
    static readonly Dictionary<(Species, Finish), Arm> own = [];
    static readonly Dictionary<(Weapon, Finish), Arm> modern = [];

    /// <summary>The weapon that belongs to this kind of animal.</summary>
    public static Arm Of(Species kind, Finish finish) => own.TryGetValue((kind, finish), out var known) ? known : own[(kind, finish)] = Make(kind, finish);

    /// <summary>What a soldier of this kind holds.</summary>
    public static Arm Of(Weapon weapon, Species kind, Finish finish) =>
        weapon == Weapon.Own ? Of(kind, finish) : modern.TryGetValue((weapon, finish), out var known) ? known : modern[(weapon, finish)] = Make(weapon, finish);

    /// <summary>What flies is the same in both looks: a fish stays a fish.</summary>
    static Arm Make(Species kind, Finish finish)
    {
        Action<Canvas> In(Action<Canvas, Finish> draw) => c => draw(c, finish);
        return kind switch
        {
            Species.Cat => new(In(Draw.Slingshot), Draw.Yarn, 15, 15, "#ED93B1"),
            Species.Dog => new(Draw.Boomerang, Draw.Bone, 18, 9, "#F1EFE8"),
            Species.Squirrel => new(In(Draw.Catapult), Draw.Acorn, 10, 12, "#B9772F"),
            Species.Mouse => new(In(Draw.CheeseCannon), Draw.Cheese, 11, 8, "#EF9F27"),
            Species.Rabbit => new(In(Draw.CarrotLauncher), Turned(Draw.Carrot, new(-1, 0, 0, 1, 18, 0)), 18, 9, "#EF9F27"),
            Species.Fox => new(In(Draw.SmokeBomb), Draw.Snowball, 11, 11, "#E6F1FB"),
            Species.Panda => new(Draw.Spear, Turned(Draw.Spear, Level), 35, 15, "#5DCAA5"),
            Species.Giraffe => new(In(Draw.LeafBow), Draw.Arrow, 22, 7, "#5DCAA5"),
            Species.Lion => new(In(Draw.WoodSword), Draw.Snowball, 11, 11, "#EF9F27"),
            Species.Penguin => new(In(Draw.FishLauncher), Turned(Draw.Fish, new(-1, 0, 0, 1, 16, 0)), 16, 9, "#85B7EB"),
            Species.Monkey => new(In(Draw.PeelLauncher), Draw.Snowball, 11, 11, "#EF9F27"),
            Species.Elephant => new(In(Draw.WaterCannon), Draw.WaterDrop, 12, 9, "#85B7EB"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    static Arm Make(Weapon weapon, Finish finish)
    {
        bool toy = finish == Finish.Toy;
        return weapon switch
        {
            Weapon.Pistol => toy ? new(In(Draw.Pistol), Draw.Cork, 10, 8, "#D9A56A") : new(In(Draw.Pistol), Draw.Bullet, 13, 6, "#FFD23F"),
            Weapon.Sniper => toy ? new(In(Draw.Sniper), Draw.Tomato, 12, 12, "#EE4B3C") : new(In(Draw.Sniper), Draw.Bullet, 13, 6, "#FFD23F"),
            Weapon.Gun => toy ? new(In(Draw.MachineGun), Draw.Popcorn, 11, 10, "#FFF0BE") : new(In(Draw.MachineGun), Draw.Bullet, 13, 6, "#FFD23F"),
            Weapon.Bazooka => toy ? new(In(Draw.Bazooka), Draw.Watermelon, 16, 16, "#F2526A") : new(In(Draw.Bazooka), Draw.Rocket, 26, 13, "#F47B20"),
            Weapon.Grenade => toy ? new(In(Draw.Grenade), Draw.PaintedEgg, 13, 15, "#FFFFFF") : new(In(Draw.Grenade), Draw.RoundGrenade, 13, 16, "#F47B20"),
            _ => throw new ArgumentOutOfRangeException(nameof(weapon)),
        };

        Action<Canvas> In(Action<Canvas, Finish> draw) => c => draw(c, finish);
    }

    /// <summary>The spear stands aslant in the paw. In the air it lies flat, its pole in the middle of the box and the ribbon below.</summary>
    static Matrix Level
    {
        get
        {
            var m = Matrix.Identity;
            m.Translate(-30, -28);
            m.Rotate(53.4);
            m.Scale(0.715, 0.715);
            m.Translate(1.3, 7.5);
            return m;
        }
    }

    static Action<Canvas> Turned(Action<Canvas> draw, Matrix by) => c =>
    {
        var art = new Canvas { RenderTransform = new MatrixTransform(by) };
        draw(art);
        c.Children.Add(art);
    };
}

public static partial class Draw
{
    // What is made is black and olive in the military look, with a metal gleam and a patch of camouflage.
    public const string Olive = "#74803E", OliveLine = "#333A1A", Leaf = "#46532A", Black = "#34383C", BlackLine = "#15181A", Metal = "#98A2A8", Gleam = "#D5DCDF";

    /// <summary>One of two colours, by the look.</summary>
    public static string Choose(this Finish finish, string toy, string army) => finish == Finish.Toy ? toy : army;

    // ---- Weapons, in the 40x28 space of a cat that faces right. Food, bone, bamboo, yarn and water look the same in both looks. ----

    public static void Slingshot(Canvas c, Finish finish)
    {
        c.Line("M 33.4,22.6 L 45,13", finish.Choose("#A5652A", Black), 3.6);
        c.Line("M 40.4,-3 C 38.4,5 39.6,11.4 45,13 C 51,14 55.4,8 57,1", finish.Choose("#A5652A", Olive), 3.2);
        if (finish == Finish.Army)
        {
            c.Line("M 40.2,3 L 41,7.4 M 54.6,7 L 52,10.6", Leaf, 3.3);
            c.Line("M 35.4,20 L 42.4,14", Gleam, 0.9);
        }
        c.Line("M 40.4,-2 L 46,4 M 56.8,2 L 50,5.4", finish.Choose("#E5383B", Black), 1.8);
        c.Oval(43.4, 1, 8.4, 8.4, "#F0699A").Stroke = Paint("#98264E");
        c.Line("M 44.6,4.4 C 47,3 49.6,4 50.8,7 M 44.8,7 C 46.6,5.8 48.4,6.6 49,8.6", "#FBC3D6", 1);
    }

    public static void Boomerang(Canvas c)
    {
        foreach (var (x, y) in new[] { (34.6, 19.2), (38.2, 22.6), (39.2, -6.6), (44, -7.8) }) c.Oval(x, y, 6, 6, "#FFF8E8").Stroke = Paint("#8A7F6A");
        c.Shape("M 37.4,20.4 L 48.6,10.4 L 41.8,-2.4 L 47,-5 L 55.6,9 C 56.4,10.8 56,12 54.8,13.2 L 41.4,24.8 Z", "#FFF8E8", "#8A7F6A");
        c.Line("M 42.6,16.4 L 46.4,20 M 45.2,14 L 49,17.6 M 45.6,4 L 50.6,1.2", "#E5383B", 1.8);
    }

    public static void Catapult(Canvas c, Finish finish)
    {
        c.Line("M 35,20 L 55,20", finish.Choose("#A5652A", Olive), 3.4);
        c.Line("M 39.6,19 L 45.6,9 L 52,19", finish.Choose("#7A4A18", Black), 2.4);
        c.Line("M 39,18 L 50,1", finish.Choose("#D79A4E", Metal), 2.4);
        foreach (var x in new[] { 34.0, 49 }) c.Oval(x, 18, 8, 8, finish.Choose("#E5483F", Black)).Stroke = Paint(finish.Choose("#7D1518", BlackLine));
        c.Shape("M 44.6,-2 L 56.6,-2 C 56.6,5 44.6,5 44.6,-2 Z", finish.Choose("#D79A4E", Olive), finish.Choose("#6B3F12", OliveLine));
        if (finish == Finish.Army)
        {
            c.Line("M 43,20 L 47,20", Leaf, 3.5);
            foreach (var x in new[] { 36.6, 51.6 }) c.Oval(x, 20.6, 2.8, 2.8, Gleam);
        }
        c.Oval(46.8, -9, 7.6, 8.6, "#D08A2C").Stroke = Paint("#5E3A08");
        c.Shape("M 45.6,-5.6 C 45.6,-12.4 55.6,-12.4 55.6,-5.6 Z", "#6B3F12");
    }

    public static void CheeseCannon(Canvas c, Finish finish)
    {
        c.Line("M 45,19 L 33.4,21.4", finish.Choose("#A5652A", Black), 3.4);
        c.Shape("M 36.6,11.4 L 54,-0.6 L 60,10.6 L 40,18.4 Z", finish.Choose("#FFD04A", Olive), finish.Choose("#A8690E", OliveLine));
        foreach (var (x, y, d) in new[] { (41.6, 10.0, 3.6), (47, 5.4, 4.4), (50.4, 9.4, 3) }) c.Oval(x, y, d, d, finish.Choose("#D9901A", Leaf)); // holes in the cheese, or camouflage
        c.Line("M 54.4,0.6 L 59.6,10.2", finish.Choose("#7A4A08", Black), 3.2);
        if (finish == Finish.Army)
        {
            c.Shape("M 57,3.4 L 64.4,3 L 60.6,8.6 Z", "#FFD04A", "#A8690E"); // it still shoots cheese
            c.Line("M 40,11.4 L 52.6,2.6", Gleam, 1);
        }
        c.Oval(39, 13, 12, 12, finish.Choose("#4E8FE0", Black)).Stroke = Paint(finish.Choose("#1F4E8A", BlackLine));
        c.Line("M 45,14.6 L 45,23.4 M 40.6,19 L 49.4,19", finish.Choose("#FFFFFF", Metal), 1.2);
    }

    public static void CarrotLauncher(Canvas c, Finish finish)
    {
        c.Line("M 45,17 L 41,22 L 33.4,22", finish.Choose("#1F4E8A", Black), 3.2);
        c.Line("M 40,14 L 33.4,12 M 40,15 L 33,17 M 40,15 L 35,21", "#5FA52A", 2.2);
        c.Shape("M 52,5.4 C 57,2.4 63,0.6 68,0 C 65,5 60.6,9.6 55,12.6 Z", "#F58A2C", "#993C1D");
        c.Shape("M 38.6,11 L 52.6,4 L 56.4,13 L 42.4,20 Z", finish.Choose("#4E8FE0", Olive), finish.Choose("#1F4E8A", OliveLine));
        c.Line("M 42.4,9.8 L 46,17.6 M 49.4,6.4 L 53,14", finish.Choose("#FFFFFF", Black), 1.8);
        if (finish == Finish.Army)
        {
            c.Oval(46, 10.4, 4.6, 3.8, Leaf);
            c.Line("M 44,9.6 L 51.4,5.8", Gleam, 1);
        }
    }

    public static void SmokeBomb(Canvas c, Finish finish)
    {
        c.Line("M 49,9 C 51,3 55,6 56,1", finish.Choose("#C89A5A", Metal), 1.8);
        c.Oval(37, 7.6, 16, 16, finish.Choose("#7A6CE0", Olive)).Stroke = Paint(finish.Choose("#352C86", OliveLine));
        if (finish == Finish.Army)
        {
            c.Oval(47, 14.6, 4.6, 4, Leaf);
            c.Line("M 39.8,12.6 C 40.6,10.8 42,9.8 43.8,9.4", Gleam, 1.1);
            c.Line("M 46.6,8.4 L 50.4,9.8", Black, 3);
        }
        c.Shape("M 41,18.4 C 38.4,18.4 38.4,14.6 41,14.6 C 41,11.4 46,11 47,13.6 C 50.4,13 51,18.4 48,18.4 Z", "#FFFFFF");
        c.Shape("M 56,-6 L 57.6,-1.8 L 62,-1.6 L 58.6,1 L 59.8,5.2 L 56,2.8 L 52.2,5.2 L 53.4,1 L 50,-1.6 L 54.4,-1.8 Z", "#FFCF3A", "#C8720F");
    }

    /// <summary>Of bamboo. Also what the panda throws.</summary>
    public static void Spear(Canvas c)
    {
        c.Line("M 30,28 L 50,1", "#6FB03A", 3.4);
        c.Line("M 34.2,19.6 L 37,21.7 M 39.8,12 L 42.6,14.1", "#2F5E14", 1.2);
        c.Shape("M 49,0.3 L 48.6,-3.8 L 57.7,-9.4 L 55,1 L 51,1.7 Z", "#FFE9A0", "#8A5A2C");
        c.Line("M 50.4,0.4 L 55.2,-6", "#D9A84A", 1);
        c.Line("M 48.6,3 L 50.4,4.4 M 50,4 C 53,5 53,8 56,8.4 M 49.6,4.4 C 51,7 49.6,9.4 51.6,12", "#E5383B", 2.2);
    }

    public static void LeafBow(Canvas c, Finish finish)
    {
        c.Line("M 41,-5 L 36,12 L 43,27", "#F1EFE8", 0.9);
        c.Line("M 41,-5 C 54,1 55,20 43,27", finish.Choose("#8A5A2C", Black), 3);
        c.Line("M 36,12 L 56,10", finish.Choose("#C89A5A", Metal), 1.6);
        if (finish == Finish.Army)
        {
            c.Line("M 51.2,8 C 51.8,11.4 51.4,15 50,18.4", Olive, 4);
            c.Line("M 46.4,-0.8 C 48,0.8 49,2.6 49.8,4.6", Gleam, 0.9);
        }
        c.Shape("M 55,6.4 L 63,9.4 L 55.6,13.4 Z", "#7DC83C", "#2F5E14");
        // Three small shapes are far quicker to give depth than one that spans the bow.
        foreach (var leaf in new[] { "M 41,-4 C 41,-10 46,-13 50,-12 C 50,-7 46,-3 41,-4 Z", "M 43,26 C 48,23 53,25 54.6,29 C 50,31.6 45,30.6 43,26 Z", "M 50,3 C 50,-2 54,-5 58,-4.6 C 58,0 55,3.6 50,3 Z" }) c.Shape(leaf, "#7DC83C", "#2F5E14");
    }

    public static void WoodSword(Canvas c, Finish finish)
    {
        c.Line("M 34.6,22.4 L 40,15", finish.Choose("#7A3E1C", Black), 3.2);
        c.Shape("M 38.6,12.4 L 51.4,-6.4 C 53.4,-8.6 57.6,-9 58.6,-8 C 59.4,-6.6 58.6,-3 57,-0.6 L 44.4,17 Z", "#EDBE7A", "#8A5A2C");
        c.Line("M 43.4,11.6 L 54.6,-4.6", "#C08A44", 1.2);
        c.Line("M 35.8,10.6 L 46.4,18.4", finish.Choose("#E5383B", Olive), 3.4);
        if (finish == Finish.Army)
        {
            c.Line("M 39.4,13.2 L 42,15.2", Leaf, 3.5);
            c.Line("M 36.4,10.2 L 38.4,11.6", Gleam, 1);
        }
        c.Oval(31.8, 20.6, 5, 5, finish.Choose("#FFCF3A", Metal)).Stroke = Paint(finish.Choose("#A8690E", BlackLine));
    }

    public static void FishLauncher(Canvas c, Finish finish)
    {
        c.Line("M 45,17 L 36,22.6", finish.Choose("#7A4A18", Black), 3.2);
        c.Shape("M 41.4,13 L 34,6.4 C 35.6,11 35.6,15 34,19.8 Z", finish.Choose("#2F78C8", Black), finish.Choose("#143F70", BlackLine));
        c.Shape("M 57,9 L 53,5.4 L 53,12.6 Z M 56,9 C 58,4.6 65,4.4 67.6,9 C 65,13.4 58,13.4 56,9 Z", "#FF9A4A", "#A8440E");
        c.Oval(62.6, 6.8, 1.8, 1.8, "#2C1A12");
        c.Shape("M 40,13 C 43,4.8 51,1.8 58.4,2.8 L 56.4,9 L 59.6,15.4 C 52,21 43.6,20.4 40,13 Z", finish.Choose("#6FB4F0", Olive), finish.Choose("#143F70", OliveLine));
        if (finish == Finish.Army)
        {
            c.Oval(43, 11.6, 5.4, 4.4, Leaf);
            c.Oval(50, 13, 4.4, 3.6, Leaf);
            c.Line("M 44.4,7 C 46.4,5 49.4,4 53,3.8", Gleam, 1);
        }
        c.Oval(48.6, 5.8, 4.6, 4.6, "#FFFFFF");
        c.Oval(50.4, 7, 2.2, 2.2, "#0E2038");
    }

    public static void PeelLauncher(Canvas c, Finish finish)
    {
        c.Line("M 35,18.8 L 31.6,19", finish.Choose("#6B4A08", Black), 2.8);
        c.Shape("M 34,21.4 C 43,24.4 52.4,19.6 56.8,10.6 L 50,6 C 47.4,12.4 41,16 35,16 Z", "#FFD84A", "#A87A08");
        c.Line("M 43.4,13.6 L 47.6,20.6 M 44.4,20.6 L 43,26", finish.Choose("#8E5BD0", Olive), 3);
        if (finish == Finish.Army)
        {
            c.Line("M 45,16.2 L 46.2,18.2", Leaf, 3.1);
            c.Line("M 43.8,22 L 43.2,25", Gleam, 1);
        }
        c.Shape("M 50.2,7 C 51,3 48.6,-1 44,-2.4 C 49.6,-5.4 55.4,-2.4 56.2,2.6 C 59.6,-0.6 65,-0.4 67.8,3.4 C 63,3.4 60.4,5.8 60,8.2 C 63.6,10 64.8,14.8 62.6,19 C 61,14.6 58,12.8 54.4,12.6 Z", "#FFE36A", "#A87A08");
    }

    public static void WaterCannon(Canvas c, Finish finish)
    {
        c.Line("M 46,14 L 42,21.4 L 33.4,21.4", finish.Choose("#E5383B", Black), 3.6);
        c.Oval(41, -3, 14, 12, "#5AB4F0").Stroke = Paint("#1F5E98");
        c.Box(38.6, 7.6, 19, 8, finish.Choose("#FFD04A", Olive), 3).Stroke = Paint(finish.Choose("#A8690E", OliveLine));
        if (finish == Finish.Army)
        {
            c.Oval(43, 10, 5, 4, Leaf);
            c.Oval(50.4, 9, 4.4, 3.6, Leaf);
            c.Line("M 41,9 L 55,9", Gleam, 1);
        }
        c.Box(56.6, 8.8, 5.6, 5.6, finish.Choose("#E5383B", Black), 1).Stroke = Paint(finish.Choose("#7D1518", BlackLine));
        c.Shape("M 63,11.6 C 66,10.8 66.6,8 69,8 C 73,8 73,15.2 69,15.2 C 66.6,15.2 66,12.4 63,11.6 Z", "#8FD0F8", "#1F5E98");
    }

    // ---- The two armies ----

    /// <summary>Orange for the left army and violet for the right one: no country's flag, and far apart for every eye.</summary>
    public static (string Fill, string Line) Colours(Side side) => side == Side.Left ? ("#FF9A3D", "#A8480E") : ("#7C62E6", "#33237E");

    /// <summary>A paw for the left army, a fish for the right one. 20 by 20.</summary>
    public static void Emblem(Canvas c, Side side, double x, double y, double size)
    {
        const string cream = "#FFF6E0";
        void Spot(double left, double top, double wide, double tall) => c.Oval(x + left * size, y + top * size, wide * size, tall * size, cream, true);
        if (side == Side.Left)
        {
            Spot(4.6, 9, 10.8, 9);
            foreach (var (left, top) in new[] { (0.2, 5.6), (5, 1), (10.4, 1), (15.2, 5.6) }) Spot(left, top, 4.6, 6);
            return;
        }
        Spot(0, 5, 14, 10);
        c.Shape(FormattableString.Invariant($"M {x + 12 * size},{y + 10 * size} L {x + 20 * size},{y + 4 * size} L {x + 18 * size},{y + 10 * size} L {x + 20 * size},{y + 16 * size} Z"), cream);
        c.Oval(x + 3 * size, y + 8 * size, 2.4 * size, 2.4 * size, Colours(side).Line, true);
    }

    /// <summary>In the paw of a winner on parade.</summary>
    public static void PawFlag(Canvas c) => SmallFlag(c, Side.Left);
    public static void FishFlag(Canvas c) => SmallFlag(c, Side.Right);

    static void SmallFlag(Canvas c, Side side)
    {
        var (fill, line) = Colours(side);
        c.Line("M 36,24 L 36,-14", "#8A5A2C", 2);
        c.Shape(side == Side.Left ? "M 36,-14 C 43,-17 51,-11 59,-14 L 54,-6 L 59,2 C 51,5 43,-1 36,2 Z" : "M 36,-14 C 44,-14 53,-10 61,-6 C 53,-2 44,2 36,2 Z", fill, line);
        Emblem(c, side, 39, -12, 0.6);
    }

    // ---- What flies, to the right ----

    public static void Arrow(Canvas c)
    {
        c.Line("M 3,3.5 L 17,3.5", "#A5652A", 1.6);
        c.Shape("M 15,0 L 22,3.5 L 15,7 Z", "#7DC83C", "#2F5E14");
        c.Shape("M 0,0.4 L 4,0.4 L 7,3.5 L 4,6.6 L 0,6.6 L 2.4,3.5 Z", "#7DC83C", "#2F5E14");
    }

    public static void WaterDrop(Canvas c)
    {
        c.Shape("M 0,4.5 C 4,3.6 5,0 7.6,0 C 13.4,0 13.4,9 7.6,9 C 5,9 4,5.4 0,4.5 Z", "#5AB4F0", "#1F5E98");
        c.Oval(7.4, 1.8, 2.6, 2.2, "#FFFFFF");
    }

    /// <summary>What a dummy throws: some of itself.</summary>
    public static void Hay(Canvas c)
    {
        c.Line("M 7,6 L 0.6,1 M 7,6 L 0,4.4 M 7,6 L 0.4,8 M 7,6 L 1.6,11", "#EDB93A", 2);
        c.Line("M 7,6 L 13.4,1 M 7,6 L 14,4.4 M 7,6 L 13.6,8 M 7,6 L 12.4,11", "#D9A02A", 2);
        c.Line("M 7,3.6 L 7,8.4", "#E5483F", 2.6);
    }

    // ---- For the head ----

    public static void Helmet(Canvas c)
    {
        c.Shape("M 20,5 C 19.6,-8.6 39.4,-8.6 39,5 Z", "#7DB83C", "#3B6D11");
        c.Box(17.4, 3.4, 24.2, 3.4, "#6AA02E", 1.7).Stroke = Paint("#3B6D11");
        c.Shape("M 30.6,-4.8 L 31.8,-2 L 34.8,-1.8 L 32.5,0.2 L 33.2,3.1 L 30.6,1.5 L 28,3.1 L 28.7,0.2 L 26.4,-1.8 L 29.4,-2 Z", "#FFCF3A", "#A8690E");
    }

    /// <summary>Glasses with a nose and a moustache. Nobody will know.</summary>
    public static void Disguise(Canvas c)
    {
        c.Line("M 23.4,5.6 C 25,3.8 27.4,3.8 29,5.2 M 32.6,5.2 C 34.2,3.8 36.6,3.8 38.2,5.6", "#2C1A12", 1.9);
        foreach (var x in new[] { 22.6, 31.4 }) c.Put(new Ellipse { Width = 8, Height = 8, Fill = Paint("#33FFFFFF"), Stroke = Paint("#111111"), StrokeThickness = 1.3 }, x, 5.8);
        c.Shape("M 31,14.4 C 28,12.8 24.6,14 21.6,17.6 C 25,19.4 29,18.8 31,16.6 C 33,18.8 37,19.4 40.4,17.6 C 37.4,14 34,12.8 31,14.4 Z", "#2C1A12");
        c.Oval(28.4, 9.4, 5.2, 6, "#FF9E8A").Stroke = Paint("#B8503A");
    }

    // ---- Props on the ground ----

    /// <summary>A dummy of straw, 38 by 50. The bucket is its helmet.</summary>
    public static void HayMan(Canvas c)
    {
        c.Line("M 19,50 L 19,30", "#7A4A18", 3);
        c.Line("M 1,20 L 5,26 M 0,24.6 L 5,26 M 1.4,29.6 L 5,26 M 37,17 L 33,23 M 38,21.6 L 33,23 M 37,27 L 33,23 M 12,40 L 10,46 M 16,41 L 15,47 M 22,41 L 23,47 M 26,40 L 28,46", "#E0A92E", 1.8);
        c.Line("M 5,26 L 33,23", "#4E8FE0", 5.4);
        c.Shape("M 11,23 C 15,21 23,21 27,23 L 29,40 C 23,42.4 15,42.4 9,40 Z", "#4E8FE0", "#1F4E8A");
        c.Box(20, 30, 6, 6, "#FFCF4A", 0.8).Stroke = Paint("#A8690E");
        c.Oval(8.6, 5, 21, 18.6, "#F2D288").Stroke = Paint("#9A6E1E");
        c.Line("M 10,6 C 5,13 8,20 13,21.6", "#5F6E7E", 1);
        c.Shape("M 9.4,8 L 12,-4 L 26.2,-4 L 28.8,8 Z", "#8FA3B8", "#46566F");
        c.Box(8, 6.4, 22.2, 3, "#B4C4D6", 1.5).Stroke = Paint("#46566F");
        c.Oval(12.6, 11, 5, 5, "#2C1A12");
        c.Oval(22, 11.6, 3.6, 3.6, "#2C1A12");
        c.Line("M 13.4,18 C 16,21.6 22,21.6 25,17.4", "#9A3A22", 1.4);
    }

    /// <summary>50 by 27. Its middle is left free for the arrows of a plan.</summary>
    public static void MapTable(Canvas c)
    {
        c.Line("M 6,14 L 4,26 M 44,14 L 46,26 M 11,8 L 11,20 M 39,8 L 39,20", "#7A4A18", 2.6);
        c.Shape("M 8,2 L 42,2 L 50,14 L 50,17 L 0,17 L 0,14 Z", "#B9773A", "#5E3410");
        c.Shape("M 10.6,1 L 39.4,1 L 45,13 L 5,13 Z", "#FFF4DC", "#A8906A");
        foreach (var x in new[] { 10.4, 30.0 }) c.Oval(x, 4.4, 9.6, 5, "#7DC06A").Stroke = Paint("#3B6D11");
        c.Line("M 22.6,3 C 25,5 23,8 26,11.6", "#8FC0F4", 1.4);
        c.Line("M 9.6,0.6 L 40.4,0.6", "#E8D3A4", 2.6);
    }

    /// <summary>38 by 21.</summary>
    public static void Sandbags(Canvas c)
    {
        foreach (var (x, y, color) in new[] { (0.0, 13.0, "#E6C894"), (12.4, 13, "#D9B478"), (24.8, 13, "#E6C894"), (6.2, 6.4, "#D9B478"), (18.6, 6.4, "#E6C894"), (12.4, 0, "#E6C894") })
            c.Shape(FormattableString.Invariant($"M {x},{y} C {x + 3},{y + 1} {x + 3},{y - 0.6} {x + 6.6},{y - 0.6} C {x + 10.2},{y - 0.6} {x + 10.2},{y + 1} {x + 13.2},{y} C {x + 12.4},{y + 3} {x + 12.4},{y + 5} {x + 13.2},{y + 8} C {x + 10},{y + 7.4} {x + 3.2},{y + 7.4} {x},{y + 8} C {x + 0.8},{y + 5} {x + 0.8},{y + 3} {x},{y} Z"), color, "#80592A");
    }

    /// <summary>30 by 42.</summary>
    public static void Target(Canvas c)
    {
        c.Line("M 10,24 L 4,41 M 20,24 L 26,41 M 15,24 L 15,38", "#7A4A18", 2.4);
        foreach (var (d, color) in new[] { (30.0, "#E5483F"), (22, "#FFFFFF"), (14, "#E5483F"), (6, "#FFCF3A") }) c.Oval(15 - d / 2, 15 - d / 2, d, d, color).Stroke = Paint("#7D1518");
    }

    /// <summary>24 by 20.</summary>
    public static void Crate(Canvas c)
    {
        c.Box(1, 1, 22, 19, "#D9A05A").Stroke = Paint("#6B3F12");
        c.Line("M 4,17 L 20,4 M 4,4 L 20,17", "#B9773A", 2.6);
        foreach (var y in new[] { 0.4, 16.4 }) c.Box(0, y, 24, 4, "#C08542", 0.6).Stroke = Paint("#6B3F12");
    }
}
