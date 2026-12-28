using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttendanceIsland;

/// <summary>Anything standing on the stage. X is measured from the middle, Y is height above the ground.</summary>
public class Actor
{
    public readonly Canvas Art;
    public readonly double W, H;
    public double X, Y, Vy, Floor, Face = 1, Angle, Size = 1;
    public bool Moving, Sleeping;
    protected readonly ScaleTransform Scale;
    readonly RotateTransform spin;

    public Actor(double w, double h, int z, Action<Canvas>? draw = null)
    {
        (W, H) = (w, h);
        Art = new Canvas { Width = w, Height = h };
        Panel.SetZIndex(Art, z);
        Scale = new ScaleTransform(1, 1, w / 2, h);
        spin = new RotateTransform(0, w / 2, h / 2);
        Art.RenderTransform = new TransformGroup { Children = { Scale, spin } };
        draw?.Invoke(Art);
    }

    public bool InAir => Vy != 0 || Y > Floor;

    public void Fall(double dt)
    {
        if (!InAir) return;
        Y += Vy * dt;
        Vy -= 420 * dt;
        if (Vy < 0 && Y <= Floor) { Y = Floor; Vy = 0; }
    }

    public virtual void Pose(double clock)
    {
        Scale.ScaleX = Face * Size;
        Scale.ScaleY = Size;
        spin.Angle = Angle;
    }
}

public class Cat : Actor
{
    readonly RotateTransform tail = new(0, 9, 17);
    readonly RotateTransform[] legs = new RotateTransform[4];
    readonly ScaleTransform eyes = new(1, 1, 30, 10);
    readonly TranslateTransform crouch = new();
    readonly Canvas body, held = new(), outfit = new();
    double blinkAt = 2;

    public Cat(string furColor, string darkColor) : base(40, 28, 10)
    {
        Brush fur = Draw.Paint(furColor), dark = Draw.Paint(darkColor);
        body = new Canvas { RenderTransform = crouch };
        body.Line("M 9,17 C 1,17 1,8 5,4", furColor, 4).RenderTransform = tail;
        double[] legX = [10, 14, 22, 26];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = new RotateTransform(0, 2, 2);
            Art.Put(new Rectangle { Width = 4, Height = 9, RadiusX = 2, RadiusY = 2, Fill = i % 2 == 0 ? dark : fur, RenderTransform = legs[i] }, legX[i], 19);
        }
        body.Oval(7, 11, 25, 14, furColor);
        foreach (var stripe in new[] { "M 14,12 L 15,16", "M 18,11 L 19,15", "M 22,11 L 23,15" }) body.Line(stripe, darkColor, 1.6);
        body.Shape("M 22,8 L 22.5,0 L 28,4 Z M 31,4 L 36,0 L 37,8 Z", furColor, darkColor);
        body.Oval(21, 3, 17, 15, furColor);
        body.Oval(27, 11, 9, 6, "#FAEEDA");
        var eye = new Canvas { RenderTransform = eyes };
        eye.Oval(26, 8, 3, 4, "#2C1A02");
        eye.Oval(33, 8, 3, 4, "#2C1A02");
        body.Children.Add(eye);
        body.Oval(30.5, 11.5, 2.6, 2, "#D4537E");
        body.Children.Add(outfit);
        body.Children.Add(held);
        Art.Children.Add(body);
    }

    /// <summary>Something used during one scene (rod, bag, shower cap).</summary>
    public void Hold(Action<Canvas>? draw) { held.Children.Clear(); draw?.Invoke(held); }
    /// <summary>Something kept after the scene ends (new sunglasses).</summary>
    public void Dress(Action<Canvas>? draw) { outfit.Children.Clear(); draw?.Invoke(outfit); }

    public override void Pose(double clock)
    {
        base.Pose(clock);
        double step = Math.Sin(clock * 16), swing = InAir ? 38 : Moving ? step * 30 : 0;
        for (int i = 0; i < 4; i++) legs[i].Angle = i is 0 or 3 ? swing : -swing;
        crouch.Y = Sleeping ? 5 : Moving && !InAir ? -Math.Abs(step) : 0;
        tail.Angle = Sleeping ? 35 : Math.Sin(clock * (Moving ? 10 : 4)) * 16;
        if (clock > blinkAt + 0.2) blinkAt = clock + 1.5 + Random.Shared.NextDouble() * 3;
        eyes.ScaleY = Sleeping || clock > blinkAt ? 0.12 : 1;
        double stretch = InAir ? 1 + Math.Min(0.12, Math.Abs(Vy) / 900) : Sleeping ? 1 + Math.Sin(clock * 2) * 0.03 : 1;
        Scale.ScaleX = Face * Size / stretch;
        Scale.ScaleY = Size * stretch;
    }
}

public static class Draw
{
    public static SolidColorBrush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static T Put<T>(this Canvas c, T child, double left, double top) where T : UIElement
    {
        Canvas.SetLeft(child, left);
        Canvas.SetTop(child, top);
        c.Children.Add(child);
        return child;
    }

    public static Ellipse Oval(this Canvas c, double x, double y, double w, double h, string fill) =>
        c.Put(new Ellipse { Width = w, Height = h, Fill = Paint(fill) }, x, y);

    public static Rectangle Box(this Canvas c, double x, double y, double w, double h, string fill, double round = 0) =>
        c.Put(new Rectangle { Width = w, Height = h, Fill = Paint(fill), RadiusX = round, RadiusY = round }, x, y);

    public static Path Shape(this Canvas c, string data, string fill, string? stroke = null) =>
        c.Put(new Path { Data = Geometry.Parse(data), Fill = Paint(fill), Stroke = stroke is null ? null : Paint(stroke), StrokeThickness = 0.8, StrokeLineJoin = PenLineJoin.Round }, 0, 0);

    public static Path Line(this Canvas c, string data, string color, double width) =>
        c.Put(new Path { Data = Geometry.Parse(data), Stroke = Paint(color), StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, 0, 0);

    // ---- Props. Those drawn on a cat use the cat's 40x28 space, facing right. ----

    public static void Tub(Canvas c)
    {
        foreach (var (x, y, d) in new[] { (4, -3, 9), (11, -5, 9), (31, -5, 10), (38, -3, 9) }) c.Oval(x, y, d, d, "#FFFFFF").Stroke = Paint("#B5D4F4");
        c.Shape("M 2,3 L 50,3 C 50,12 46,15 40,15 L 12,15 C 6,15 2,12 2,3 Z", "#E6F1FB", "#378ADD");
        c.Box(0, 2, 52, 3, "#85B7EB", 1.5);
    }

    public static void Duck(Canvas c)
    {
        c.Oval(0, 4, 10, 6, "#FAC775");
        c.Oval(5, 0, 6, 6, "#FAC775");
        c.Shape("M 10,2 L 13,3.5 L 10,5 Z", "#D85A30");
        c.Oval(7.5, 1.5, 1.4, 1.4, "#2C1A02");
    }

    public static void ShowerCap(Canvas c)
    {
        c.Shape("M 20,6 C 19,-5 40,-5 39,6 Z", "#ED93B1", "#993556");
        c.Oval(24, 0, 2.5, 2.5, "#FFFFFF");
        c.Oval(29, -1, 2.5, 2.5, "#FFFFFF");
        c.Oval(34, 1, 2.5, 2.5, "#FFFFFF");
    }

    public static void Shop(Canvas c)
    {
        c.Box(3, 12, 46, 32, "#F5C4B3");
        c.Box(29, 23, 13, 21, "#712B13", 1);
        c.Oval(38, 33, 2, 2, "#FAC775");
        c.Box(8, 23, 16, 11, "#E6F1FB", 1);
        c.Shape("M 11,28.5 C 13,25 17,25 19,28.5 L 21.5,26 L 21.5,31 L 19,28.5 C 17,32 13,32 11,28.5 Z", "#378ADD");
        for (int i = 0; i < 5; i++) c.Shape($"M {1 + i * 10},9 L {11 + i * 10},9 L {11 + i * 10},16 A 5,4 0 0 1 {1 + i * 10},16 Z", i % 2 == 0 ? "#E24B4A" : "#FFFFFF", "#A32D2D");
        c.Box(14, 1, 24, 8, "#A32D2D", 2);
        c.Put(new TextBlock { Text = "SHOP", FontSize = 7, FontWeight = FontWeights.Bold, Foreground = Brushes.White }, 16, -0.5);
    }

    public static void Bag(Canvas c)
    {
        c.Line("M 32,17 C 32,12 38,12 38,17", "#854F0B", 1.2);
        c.Box(30, 16, 10, 10, "#9FE1CB", 1);
        c.Line("M 33,21 L 37,21", "#0F6E56", 1.4);
    }

    public static void Fish(Canvas c)
    {
        c.Shape("M 11,4.5 L 16,0.5 L 16,8.5 Z", "#378ADD");
        c.Oval(0, 1, 13, 7, "#85B7EB");
        c.Oval(2.5, 3, 1.6, 1.6, "#042C53");
    }

    public static void Shades(Canvas c)
    {
        c.Line("M 21,8.5 L 37,8.5", "#111111", 1.4);
        c.Box(24.5, 7.5, 5.5, 4.5, "#111111", 1.5);
        c.Box(31.8, 7.5, 5.5, 4.5, "#111111", 1.5);
        c.Line("M 26,9 L 27,8.7 M 33.3,9 L 34.3,8.7", "#FFFFFF", 0.8);
    }

    public static void TopHat(Canvas c)
    {
        c.Box(20, 2, 19, 2.6, "#3C3489", 1.3);
        c.Box(24, -8, 11, 11, "#534AB7", 1);
        c.Box(24, -1, 11, 2.2, "#FAC775");
    }

    public static void Glasses(Canvas c)
    {
        foreach (var x in new[] { 24.5, 31.5 }) c.Put(new Ellipse { Width = 6, Height = 6, Stroke = Paint("#26215C"), StrokeThickness = 1.1 }, x, 7);
    }

    public static void Rod(Canvas c)
    {
        c.Line("M 27,20 L 46,0", "#854F0B", 1.8);
        c.Line("M 46,0 L 46,40", "#878787", 0.8);
        c.Oval(44, 22, 4, 4, "#E24B4A");
    }

    public static void Laptop(Canvas c)
    {
        c.Line("M 1,12 L 14,12 L 19,1", "#878787", 2.4);
        c.Line("M 13,10 L 17,2", "#85B7EB", 1.4);
    }

    public static void Mug(Canvas c)
    {
        c.Put(new Ellipse { Width = 5, Height = 5, Stroke = Paint("#D85A30"), StrokeThickness = 1.2 }, 5, 1.5);
        c.Box(0, 0, 7, 8, "#D85A30", 1.5);
    }

    public static void Board(Canvas c)
    {
        c.Line("M 4,27.5 L 7,29 L 32,29 L 35,27.5", "#7F77DD", 2.2);
        c.Oval(8, 30, 4, 4, "#444444");
        c.Oval(27, 30, 4, 4, "#444444");
    }

    public static void Mouse(Canvas c)
    {
        c.Line("M 4,9 C -3,9 0,3 -4,3", "#D4537E", 1.3);
        c.Oval(2, 3, 16, 9, "#B3B3B3");
        c.Oval(9, -1, 7, 7, "#878787");
        c.Oval(10.5, 0.5, 4, 4, "#F4C0D1");
        c.Oval(15, 5, 1.8, 2, "#111111");
        c.Oval(17.5, 7, 2, 2, "#D4537E");
    }

    public static void Cheese(Canvas c)
    {
        c.Shape("M 0,8 L 11,8 L 11,3 L 3,0 Z", "#FAC775", "#BA7517");
        c.Oval(4, 4, 2, 2, "#BA7517");
        c.Oval(7.5, 5, 1.6, 1.6, "#BA7517");
    }

    public static void Ball(Canvas c)
    {
        c.Oval(0, 0, 10, 10, "#D4537E");
        c.Line("M 1.5,4 C 4,2 6,8 8.5,6 M 4,1.5 C 3,4 7,6 6,8.5", "#F4C0D1", 1);
    }
}
