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
    /// <summary>The screen it is on. Set when it enters the stage.</summary>
    public Spot At = null!;
    /// <summary>In front of everything and not tied to the platform.</summary>
    public bool Free;
    /// <summary>Moved by its script, not by gravity.</summary>
    public bool Floating;
    public bool Airborne;
    public const double Gravity = 420;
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

    public bool InAir => Airborne || !Floating && (Vy != 0 || Y > Floor);

    public void Fall(double dt)
    {
        if (Floating || !InAir) return;
        Y += Vy * dt;
        Vy -= Gravity * dt;
        if (Vy < 0 && Y <= Floor) { Y = Floor; Vy = 0; }
    }

    public virtual void Pose(double clock)
    {
        Scale.ScaleX = Face * Size;
        Scale.ScaleY = Size;
        spin.Angle = Angle;
    }
}

public class Animal : Actor
{
    readonly RotateTransform tail = new(0, 9, 17);
    readonly RotateTransform[] legs = new RotateTransform[4];
    readonly ScaleTransform eyes = new(1, 1, 30, 10);
    readonly TranslateTransform crouch = new();
    readonly Canvas body, held = new(), outfit = new();
    double blinkAt = 2;

    public readonly string Name;
    public readonly Species Species;

    static readonly (string Fur, string Dark)[] CatCoats =
        [("#EF9F27", "#854F0B"), ("#878787", "#444444"), ("#C99B6B", "#6B4423"), ("#F1EFE8", "#B3B3B3")];

    /// <summary>Everyone has the same build, facing right in 40x28, so hats and tools fit them all.</summary>
    public Animal(Species species, int coat, string name) : base(40, 28, 10)
    {
        (Species, Name) = (species, name);
        var (furColor, darkColor) = species switch
        {
            Species.Dog => ("#E0B585", "#8A5A2B"),
            Species.Squirrel => ("#C4622D", "#7A3413"),
            Species.Mouse => ("#A9A7A0", "#6B6A65"),
            Species.Rabbit => ("#F4EFE6", "#CFC3B0"),
            Species.Fox => ("#E8682A", "#3A2418"),
            Species.Panda => ("#FFFFFF", "#26262A"),
            _ => CatCoats[coat % CatCoats.Length],
        };
        Brush fur = Draw.Paint(furColor), dark = Draw.Paint(darkColor);
        body = new Canvas { RenderTransform = crouch };
        var tailArt = new Canvas { RenderTransform = tail };
        body.Children.Add(tailArt);
        switch (species)
        {
            case Species.Dog:
                tailArt.Line("M 9,16 C 5,14 3,11 4,7", furColor, 4);
                break;
            case Species.Squirrel:
                tailArt.Shape("M 11,20 C -2,24 -8,12 -4,4 C -2,-5 9,-6 11,1 C 12,6 5,6 6,10 C 7,14 12,14 11,20 Z", furColor, darkColor);
                tailArt.Line("M 5,18 C -2,16 -3,8 1,3", "#E39A63", 2);
                break;
            case Species.Mouse:
                tailArt.Line("M 9,19 C 0,22 0,12 -6,14", "#D4537E", 1.8);
                break;
            case Species.Rabbit:
                tailArt.Oval(3, 11, 8, 8, "#FFFFFF").Stroke = dark;
                break;
            case Species.Fox:
                tailArt.Shape("M 10,20 C 0,24 -7,16 -7,6 C -1,8 8,9 11,15 Z", furColor);
                tailArt.Shape("M -7,6 C -7,10 -6,13 -4.5,15.5 C -3,12 0,10 2,9.5 C -1,8 -4,7 -7,6 Z", "#FFFFFF");
                break;
            case Species.Panda:
                tailArt.Oval(4, 13, 6, 6, darkColor);
                break;
            default:
                tailArt.Line("M 9,17 C 1,17 1,8 5,4", furColor, 4);
                break;
        }
        double[] legX = [10, 14, 22, 26];
        for (int i = 0; i < 4; i++)
        {
            legs[i] = new RotateTransform(0, 2, 2);
            bool darkLeg = i % 2 == 0 || species is Species.Fox or Species.Panda;
            Art.Put(new Rectangle { Width = 4, Height = 9, RadiusX = 2, RadiusY = 2, Fill = darkLeg ? dark : fur, RenderTransform = legs[i] }, legX[i], 19);
        }

        var coatLine = species is Species.Rabbit or Species.Panda ? dark : null; // pale fur needs an outline
        body.Oval(7, 11, 25, 14, furColor).Stroke = coatLine;
        if (species == Species.Panda) body.Shape("M 20,11.5 C 25,11 31,13 31,18 C 31,23 26,25 21,24.5 Z", darkColor);
        if (species == Species.Dog) body.Oval(11, 11.5, 9, 7, darkColor);
        if (species == Species.Squirrel) body.Oval(14, 17, 14, 7, "#F2D6BC");
        if (species == Species.Cat)
            foreach (var stripe in new[] { "M 14,12 L 15,16", "M 18,11 L 19,15", "M 22,11 L 23,15" }) body.Line(stripe, darkColor, 1.6);

        switch (species) // ears behind the head
        {
            case Species.Cat or Species.Fox:
                body.Shape("M 22,8 L 22.5,0 L 28,4 Z M 31,4 L 36,0 L 37,8 Z", species == Species.Fox ? darkColor : furColor, darkColor);
                break;
            case Species.Squirrel:
                body.Shape("M 22,8 C 20,2 23,-2 25,-3 C 27,0 28,3 28,5 Z M 31,5 C 31,2 33,-1 35,-3 C 37,-1 38,3 37,8 Z", furColor, darkColor);
                break;
            case Species.Mouse:
                foreach (var x in new[] { 18.5, 31 }) { body.Oval(x, -3, 10.5, 10.5, furColor).Stroke = dark; body.Oval(x + 2.2, -0.8, 6, 6, "#F4C0D1"); }
                break;
            case Species.Rabbit:
                foreach (var x in new[] { 22.5, 31 }) { body.Oval(x, -9, 5.5, 15, furColor).Stroke = dark; body.Oval(x + 1.5, -6.5, 2.5, 10, "#F4C0D1"); }
                break;
            case Species.Panda:
                body.Oval(20, 0, 7, 7, darkColor);
                body.Oval(32, 0, 7, 7, darkColor);
                break;
        }
        body.Oval(21, 3, 17, 15, furColor).Stroke = coatLine;
        if (species == Species.Panda) { body.Oval(24, 6.5, 6, 7, darkColor); body.Oval(31.5, 6.5, 6, 7, darkColor); }
        if (species == Species.Fox) body.Shape("M 21.5,11 C 25,10 28,12 30.5,17.8 C 25,18 22,15 21.5,11 Z M 38,11 C 35,10 33,12 30.5,17.8 C 35,18 37.5,15 38,11 Z", "#FFFFFF");
        else body.Oval(27, 11, 9, 6, species is Species.Rabbit or Species.Panda ? "#FFFFFF" : "#FAEEDA");
        if (species == Species.Dog)
        {
            body.Oval(30, 14, 3.4, 5, "#E8718D"); // tongue
            body.Shape("M 23,4 C 18,4 17,10 18.5,15 C 22,16 24,11 25,6 Z M 35,4 C 40,4 41,10 39.5,15 C 37,16 36,11 34.5,6 Z", darkColor);
            body.Shape("M 29.5,3 L 25,0 L 25,5.5 Z M 29.5,3 L 34,0 L 34,5.5 Z", "#D4537E"); // a bow
            body.Oval(28, 1.6, 3, 3, "#993556");
        }
        var eye = new Canvas { RenderTransform = eyes };
        string eyeColor = species == Species.Panda ? "#FFFFFF" : "#2C1A02";
        eye.Oval(26, 8, 3, 4, eyeColor);
        eye.Oval(33, 8, 3, 4, eyeColor);
        body.Children.Add(eye);
        body.Oval(30.3, 11.5, 2.9, 2.2, species is Species.Dog or Species.Fox or Species.Panda ? "#2C1A02" : "#D4537E");
        if (species is Species.Rabbit or Species.Squirrel) body.Box(30.4, 14.2, 2.6, 2.6, "#FFFFFF", 0.5).Stroke = dark;
        body.Children.Add(outfit);
        body.Children.Add(held);
        Art.Children.Add(body);
    }

    /// <summary>A cat has seven, as everybody knows.</summary>
    public int Lives => Species == Species.Cat ? 7 : 5;

    public string Voice => Species switch
    {
        Species.Dog => "هوهو",
        Species.Squirrel => "تشك تشك",
        Species.Mouse => "سيك سيك",
        Species.Cat => "مياو",
        _ => "♥",
    };

    public Actor Snack() => Species switch
    {
        Species.Dog => new Actor(18, 9, 15, Draw.Bone),
        Species.Squirrel => new Actor(10, 12, 15, Draw.Acorn),
        Species.Mouse => new Actor(11, 8, 15, Draw.Cheese),
        Species.Rabbit => new Actor(18, 8, 15, Draw.Carrot),
        Species.Panda => new Actor(18, 9, 15, Draw.Bamboo),
        _ => new Actor(16, 9, 15, Draw.Fish),
    };

    /// <summary>Something used during one scene (rod, bag, shower cap).</summary>
    public void Hold(Action<Canvas>? draw) { held.Children.Clear(); draw?.Invoke(held); }
    /// <summary>Something kept after the scene ends (new sunglasses).</summary>
    public void Dress(Action<Canvas>? draw) { Outfit = draw; outfit.Children.Clear(); draw?.Invoke(outfit); }

    public Action<Canvas>? Outfit { get; private set; }

    public override void Pose(double clock)
    {
        base.Pose(clock);
        double step = Math.Sin(clock * 16), swing = InAir ? 38 : Moving ? step * 30 : 0;
        for (int i = 0; i < 4; i++) legs[i].Angle = i is 0 or 3 ? swing : -swing;
        crouch.Y = Sleeping ? 5 : Moving && !InAir ? -Math.Abs(step) : 0;
        tail.Angle = Species == Species.Squirrel ? Math.Sin(clock * 4) * 5
            : Sleeping ? 35 : Math.Sin(clock * (Species == Species.Dog ? 14 : Moving ? 10 : 4)) * 16;
        if (clock > blinkAt + 0.2) blinkAt = clock + 1.5 + Random.Shared.NextDouble() * 3;
        eyes.ScaleY = Sleeping || clock > blinkAt ? 0.12 : 1;
        double stretch = InAir ? 1 + Math.Min(0.12, Math.Abs(Vy) / 900) : Sleeping ? 1 + Math.Sin(clock * 2) * 0.03 : 1;
        Scale.ScaleX = Face * Size / stretch;
        Scale.ScaleY = Size * stretch;
    }
}

/// <summary>A name or a score floating over a cat.</summary>
public class Sign : Actor
{
    readonly TextBlock text = new() { Foreground = Brushes.White, FontSize = 11, FlowDirection = FlowDirection.RightToLeft, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center };

    public Sign(string words, double width = 170) : base(width, 17, 40)
    {
        Floating = Free = true;
        Art.IsHitTestVisible = false;
        var pill = new Border { Background = Draw.Paint("#CC000000"), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 0, 8, 1), HorizontalAlignment = HorizontalAlignment.Center, Child = text };
        Art.Children.Add(new Grid { Width = width, Height = 17, Children = { pill } });
        Text = words;
    }

    public string Text { set => text.Text = value; }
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

    public static void Step(Canvas c)
    {
        double w = c.Width;
        c.Box(0, 0, w, 11, "#000000", 5.5).Stroke = Paint("#5F5E5A");
        c.Line($"M 8,3.5 L {w - 8},3.5", "#444444", 1);
    }

    public static void SpiderSuit(Canvas c)
    {
        c.Shape("M 8,17 C 9,11 20,10 30,13 L 31,20 C 26,26 11,26 8,20 Z", "#185FA5");
        c.Shape("M 9,15 C 13,10 25,10 30,13 L 30,18 L 9,18 Z", "#E24B4A");
        c.Oval(21, 3, 17, 15, "#E24B4A");
        c.Line("M 29.5,3 L 29.5,18 M 21.5,10.5 L 37.5,10.5 M 24,5 L 35,16 M 35,5 L 24,16", "#791F1F", 0.6);
        c.Shape("M 23.5,7 L 29,10.5 C 28,13 24,12.5 23.5,7 Z M 36,7 L 30.5,10.5 C 31.5,13 35.5,12.5 36,7 Z", "#FFFFFF", "#111111");
        c.Line("M 18,14 L 21,17 M 21,14 L 18,17 M 19.5,13 L 19.5,18", "#111111", 0.9);
    }

    public static void Gift(Canvas c)
    {
        c.Box(1, 5, 18, 12, "#7F77DD", 1);
        c.Box(0, 3, 20, 4, "#534AB7", 1);
        c.Box(8.5, 3, 3, 14, "#FAC775");
        c.Line("M 10,3 C 5,-3 3,2 10,3 C 17,2 15,-3 10,3", "#FAC775", 1.4);
    }

    public static void Parcel(Canvas c)
    {
        c.Line("M 10,33 L 4,14 M 10,33 L 10,12 M 10,33 L 17,14", "#878787", 0.8);
        c.Oval(-2, 2, 11, 13, "#85B7EB");
        c.Oval(12, 2, 11, 13, "#5DCAA5");
        c.Oval(5, 0, 11, 13, "#E24B4A");
        c.Oval(7, 2, 3, 4, "#F09595");
        var box = new Canvas();
        Gift(box);
        c.Put(box, 0, 31);
    }

    public static void PaperPlane(Canvas c)
    {
        c.Shape("M 0,2 L 20,6 L 0,11 L 4,6.5 Z", "#FFFFFF", "#B5D4F4");
        c.Line("M 4,6.5 L 19,6", "#B5D4F4", 0.8);
        c.Shape("M 6,5 C 6,3.5 8,3.5 8,5 C 8,3.5 10,3.5 10,5 C 10,6.5 8,7 8,8 C 8,7 6,6.5 6,5 Z", "#ED93B1");
    }

    public static void Glove(Canvas c)
    {
        c.Line("M 0,20 L 4,14 L 7,19 L 11,13", "#878787", 1.6);
        c.Oval(9, 2, 16, 14, "#E24B4A");
        c.Oval(8, 8, 8, 7, "#A32D2D");
    }

    public static void Fort(Canvas c)
    {
        foreach (var (x, y) in new[] { (0, 9), (9, 9), (18, 9), (4, 1), (13, 1) }) c.Box(x, y, 8.5, 7.5, "#E6F1FB", 2).Stroke = Paint("#85B7EB");
    }

    public static void Snowball(Canvas c)
    {
        c.Oval(0, 0, 11, 11, "#FFFFFF").Stroke = Paint("#85B7EB");
        c.Oval(6, 5, 3, 3, "#B5D4F4");
    }

    public static void Tomato(Canvas c)
    {
        c.Oval(0, 1, 12, 11, "#E24B4A");
        c.Shape("M 6,3 L 2,1 L 5,1 L 6,-1 L 7,1 L 10,1 Z", "#639922");
    }

    public static void WhiteFlag(Canvas c)
    {
        c.Line("M 36,24 L 36,-4", "#854F0B", 1.6);
        c.Shape("M 36,-4 C 41,-7 45,-1 51,-4 L 51,6 C 45,9 41,3 36,6 Z", "#FFFFFF", "#878787");
    }

    public static void Crown(Canvas c)
    {
        c.Shape("M 23,4 L 22,-5 L 26,-1 L 29.5,-7 L 33,-1 L 37,-5 L 36,4 Z", "#FAC775", "#BA7517");
        c.Oval(28.3, -1, 2.6, 2.6, "#E24B4A");
    }

    public static void Racket(Canvas c)
    {
        c.Line("M 32,22 L 38,14", "#854F0B", 2);
        c.Put(new Ellipse { Width = 11, Height = 14, Stroke = Paint("#D85A30"), StrokeThickness = 1.6, Fill = Paint("#66FFFFFF"), RenderTransform = new RotateTransform(30, 5.5, 7) }, 36, 2);
    }

    public static void TennisBall(Canvas c)
    {
        c.Oval(0, 0, 8, 8, "#C0DD97").Stroke = Paint("#639922");
        c.Line("M 1.5,1.5 C 4,3 4,5 1.5,6.5", "#FFFFFF", 0.8);
    }

    public static void Cup(Canvas c)
    {
        c.Line("M 33,4 C 28,3 29,10 35,10 M 43,4 C 48,3 47,10 41,10", "#BA7517", 1.3);
        c.Shape("M 33,1 L 43,1 C 43,9 41,12 39.5,12 L 39.5,16 L 42,18 L 34,18 L 36.5,16 L 36.5,12 C 35,12 33,9 33,1 Z", "#FAC775", "#BA7517");
    }

    public static void Wand(Canvas c)
    {
        c.Line("M 33,20 L 44,10", "#111111", 2);
        c.Line("M 43,11 L 45,9", "#FFFFFF", 2.2);
    }

    public static void MagicHat(Canvas c)
    {
        c.Shape("M 4,3 L 22,3 L 20,18 L 6,18 Z", "#534AB7", "#26215C");
        c.Box(5, 13, 16, 3, "#FAC775");
        c.Box(0, 0, 26, 4, "#3C3489", 2);
    }

    public static void Rabbit(Canvas c)
    {
        foreach (var x in new[] { 4.5, 10.5 }) { c.Oval(x, 0, 5, 13, "#F1EFE8"); c.Oval(x + 1.3, 2, 2.4, 9, "#F4C0D1"); }
        c.Oval(3, 9, 14, 12, "#F1EFE8");
        c.Oval(4, 18, 12, 10, "#F1EFE8");
        c.Oval(6.5, 13, 2, 2.6, "#2C1A02");
        c.Oval(11.5, 13, 2, 2.6, "#2C1A02");
        c.Oval(9, 16, 2.4, 1.8, "#D4537E");
    }

    public static void Speaker(Canvas c)
    {
        c.Box(0, 0, 18, 26, "#2C2C2A", 2).Stroke = Paint("#5F5E5A");
        c.Oval(5.5, 2.5, 7, 7, "#888780");
        c.Oval(3, 11, 12, 12, "#888780");
        c.Oval(6.5, 14.5, 5, 5, "#2C2C2A");
    }

    public static void Guitar(Canvas c)
    {
        c.Line("M 25,20 L 43,9", "#633806", 2.4);
        c.Line("M 42,9.6 L 46,7", "#111111", 3.4);
        c.Oval(12, 16, 11, 11, "#D85A30");
        c.Oval(19, 14.5, 9, 9, "#D85A30");
        c.Oval(18, 17.5, 4.5, 4.5, "#4A1B0C");
        c.Line("M 18,21 L 43,9", "#F1EFE8", 0.6);
    }

    public static void Goal(Canvas c)
    {
        c.Line("M 5,8 L 25,30 M 5,16 L 20,33 M 5,24 L 13,33 M 12,3 L 25,18 M 12,33 L 25,20 M 5,20 L 20,4 M 5,31 L 25,9", "#B4B2A9", 0.6);
        c.Line("M 4,33 L 4,2 L 17,2 L 25,33", "#A32D2D", 3.2);
        c.Line("M 4,33 L 4,2 L 17,2 L 25,33", "#FFFFFF", 1.4);
    }

    public static void Football(Canvas c)
    {
        c.Oval(0, 0, 10, 10, "#FFFFFF").Stroke = Paint("#444441");
        c.Shape("M 5,3 L 7.2,4.6 L 6.4,7 L 3.6,7 L 2.8,4.6 Z", "#2C2C2A");
    }

    public static void Balloons(Canvas c)
    {
        c.Line("M 30,16 L 20,-14 M 30,16 L 30,-18 M 30,16 L 41,-14", "#878787", 0.8);
        c.Oval(12, -30, 14, 17, "#85B7EB");
        c.Oval(35, -30, 14, 17, "#FAC775");
        c.Oval(23, -36, 15, 19, "#E24B4A");
        c.Oval(26, -33, 4, 5, "#F09595");
    }

    public static void Pot(Canvas c)
    {
        c.Shape("M 2,3 L 16,3 L 14,13 L 4,13 Z", "#D85A30");
        c.Box(0, 0, 18, 4, "#993C1D", 1);
    }

    public static void WateringCan(Canvas c)
    {
        c.Line("M 38,19 L 45,14", "#0F6E56", 2);
        c.Box(30, 15, 9, 9, "#1D9E75", 1.5);
        c.Line("M 32,15 C 32,10 38,10 38,15", "#0F6E56", 1.4);
    }

    public static void Flower(Canvas c)
    {
        c.Line("M 10,34 C 8,26 12,20 10,12", "#639922", 2);
        c.Shape("M 10,26 C 4,26 2,21 2,20 C 7,19 10,22 10,26 Z M 10,23 C 15,23 18,18 18,17 C 13,16 10,19 10,23 Z", "#97C459");
        foreach (var (x, y) in new[] { (6.5, 0), (12, 4), (10, 10), (3, 10), (1, 4) }) c.Oval(x, y, 7.5, 7.5, "#ED93B1");
        c.Oval(6.8, 5.5, 6.5, 6.5, "#FAC775");
    }

    public static void Butterfly(Canvas c)
    {
        var wings = new Canvas { RenderTransform = new ScaleTransform(1, 1, 7, 5) };
        foreach (var x in new[] { 0.0, 7.5 }) { wings.Oval(x, 0, 6.5, 6.5, "#AFA9EC"); wings.Oval(x + 0.8, 5.5, 5, 5, "#D4537E"); }
        c.Children.Add(wings);
        c.Line("M 7,2 L 7,10 M 7,2 L 5,-1 M 7,2 L 9,-1", "#26215C", 1.2);
    }

    public static void Bone(Canvas c)
    {
        foreach (var (x, y) in new[] { (0.0, 0.0), (0.0, 4.0), (13.0, 0.0), (13.0, 4.0) }) c.Oval(x, y, 5, 5, "#F1EFE8").Stroke = Paint("#B4B2A9");
        c.Box(3, 2.5, 12, 4, "#F1EFE8");
    }

    public static void Acorn(Canvas c)
    {
        c.Shape("M 1,4 L 9,4 C 9,9 6,11 5,12 C 4,11 1,9 1,4 Z", "#BA7517");
        c.Shape("M 0,5 C 0,0 10,0 10,5 Z", "#633806");
        c.Line("M 5,1 L 5.5,-1", "#633806", 1.4);
    }

    public static void Carrot(Canvas c)
    {
        c.Line("M 13,4 L 18,0 M 13,4 L 18,4 M 13,4 L 17,8", "#639922", 1.6);
        c.Shape("M 0,5 L 12,1 C 15,2 15,7 12,8 Z", "#EF7F27", "#993C1D");
    }

    public static void Bamboo(Canvas c)
    {
        c.Line("M 1,7 L 17,3", "#639922", 3.4);
        c.Line("M 6,3.8 L 7,7.4 M 11.5,2.6 L 12.5,6", "#27500A", 0.9);
        c.Shape("M 12,3 C 12,-1 16,-2 18,-1 C 17,2 15,3 12,3 Z", "#97C459");
    }

    /// <summary>One life leaving.</summary>
    public static void Ghost(Canvas c)
    {
        c.Put(new Ellipse { Width = 10, Height = 3.5, Stroke = Paint("#EF9F27"), StrokeThickness = 1.2 }, 2, -5);
        c.Shape("M 0,16 L 0,6 C 0,-1.5 14,-1.5 14,6 L 14,16 L 11.5,13.5 L 9.3,16 L 7,13.5 L 4.7,16 L 2.5,13.5 Z", "#E6FFFFFF", "#85B7EB");
        c.Oval(3.5, 5, 2, 3, "#26215C");
        c.Oval(8.5, 5, 2, 3, "#26215C");
    }
}
