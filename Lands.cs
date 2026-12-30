using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>The piece of ground that belongs to one kind of animal: what grows on it, what it is made of, what hangs below it, and the home that stands on it.</summary>
/// <param name="Depth">How far the underside reaches at a place along it, 0 to 16.</param>
/// <param name="Trim">Small things on the edge, in the earth and below it.</param>
public record Land(string Top, string Light, string Dark, string Line, Func<double, double> Depth, Action<Land.Pencil> Trim, Action<Canvas> Home)
{
    /// <summary>Draws on one piece. X runs along it, and Under gives the lower edge there.</summary>
    public class Pencil(DrawingContext d, double left, double right, double height, Func<double, double> under)
    {
        public double Height => height;
        /// <summary>Evenly spread places, away from the ends.</summary>
        public IEnumerable<(double X, int I)> Every(double step, double from = 16)
        {
            int i = 0;
            for (double x = left + from; x < right - 14; x += step) yield return (x, i++);
        }
        public double Under(double x) => under(x);
        public void Oval(double x, double y, double rx, double ry, string color, string? line = null) => d.DrawEllipse(Tone(color), line is null ? null : Ink(line, 0.8), new Point(x, y), rx, ry);
        public void Line(string color, double width, params double[] xy)
        {
            var pen = Ink(color, width);
            for (int i = 0; i + 3 < xy.Length; i += 2) d.DrawLine(pen, new Point(xy[i], xy[i + 1]), new Point(xy[i + 2], xy[i + 3]));
        }
        public void Patch(string color, string? line, params double[] xy)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(xy[0], xy[1]), true, true);
                for (int i = 2; i + 1 < xy.Length; i += 2) c.LineTo(new Point(xy[i], xy[i + 1]), true, true);
            }
            g.Freeze();
            d.DrawGeometry(Tone(color), line is null ? null : Ink(line, 0.8), g);
        }
        public void Grass(string color, double step = 7, double tall = 5)
        {
            foreach (var (x, i) in Every(step, 8)) Line(color, 1.5, x, 1.5, x + (i % 3 - 1) * 2, -tall + i % 2 * 2);
        }
    }

    static readonly Dictionary<string, SolidColorBrush> tones = [];
    static readonly Dictionary<(string, double), Pen> inks = [];
    internal static SolidColorBrush Tone(string color) => tones.TryGetValue(color, out var b) ? b : tones[color] = Draw.Paint(color);
    internal static Pen Ink(string color, double width)
    {
        if (inks.TryGetValue((color, width), out var pen)) return pen;
        pen = new Pen(Tone(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return inks[(color, width)] = pen;
    }

    LinearGradientBrush? earth;
    internal Brush Earth
    {
        get
        {
            if (earth is null) { earth = new LinearGradientBrush(Draw.Rgb(Light), Draw.Rgb(Dark), 90); earth.Freeze(); }
            return earth;
        }
    }

    // ---- The lower edges ----

    static double Wave(double x, double length) => (1 - Math.Cos(x / length * 2 * Math.PI)) / 2;
    static double Spike(double x, double width) { double part = x / width - Math.Floor(x / width); return 1 - Math.Abs(2 * part - 1); }
    static double Soft(double x) => 3 + 6 * Wave(x, 58) + 2 * Wave(x, 21);
    static double Crags(double x) => 1 + 10 * Spike(x, 37) + 5 * Spike(x + 9, 17);
    static double Ice(double x) => 1 + Math.Pow(Spike(x, 15), 1.7) * (8 + 6 * Wave(x, 70));
    static double Scallops(double x) => 2 + 9 * Math.Abs(Math.Sin(x / 24 * Math.PI));
    static double Teeth(double x) => 2 + 9 * Spike(x, 26);

    // ---- One for every animal ----

    public static Land Of(Species? who) => who is { } s ? All[s] : Meadow;

    static readonly Land Meadow = new("#8CCB5E", "#A87848", "#6B452A", "#3E2614", Soft, p => { p.Grass("#6FB044"); Stones(p, "#C9A070"); }, _ => { });

    static readonly Dictionary<Species, Land> All = new()
    {
        [Species.Cat] = new("#E58BAA", "#D9A066", "#A4683A", "#5E3418", _ => 1, p =>
        {
            // A rug on a wooden floor.
            foreach (var (x, _) in p.Every(30)) p.Line("#8F5A30", 1, x, 12, x, p.Height - 1);
            foreach (var (x, i) in p.Every(7)) p.Line(i % 2 == 0 ? "#E58BAA" : "#FBE0E8", 2.2, x, p.Under(x), x, p.Under(x) + 9);
            foreach (var (x, _) in p.Every(16)) p.Oval(x, 4, 2, 2, "#FBE0E8");
        }, CatHouse),
        [Species.Dog] = new("#7CC458", "#A9753F", "#6E4526", "#3E2512", Soft, p =>
        {
            p.Grass("#5FA63D", 6, 6);
            foreach (var (x, i) in p.Every(44, 20)) Bone(p, x, p.Under(x) - 5, i % 2 == 0 ? 3 : -3);
        }, DogHouse),
        [Species.Squirrel] = new("#93AE4C", "#94623A", "#573620", "#331D0E", x => 2 + 5 * Wave(x, 40), p =>
        {
            p.Grass("#738C35", 9, 4);
            foreach (var (x, i) in p.Every(13)) { double y = p.Under(x) - 1, s = i % 2 == 0 ? 1 : -1; p.Line("#573620", 2, x, y, x + 3 * s, y + 6, x + s, y + 11); p.Line("#573620", 1.2, x + 3 * s, y + 6, x + 7 * s, y + 9); }
            foreach (var (x, _) in p.Every(52, 30)) { p.Oval(x, 1, 3, 3.5, "#B9773C", "#5E2810"); p.Line("#5E2810", 2.4, x - 2.5, -1.5, x + 2.5, -1.5); }
        }, Tree),
        [Species.Mouse] = new("#FFE27A", "#FBC23F", "#E09A24", "#8F5A0C", Scallops, p =>
        {
            foreach (var (x, i) in p.Every(23, 12)) p.Oval(x, i % 2 == 0 ? p.Under(x) - 6 : 13, i % 3 + 2.6, i % 3 + 2, "#C9811A");
        }, Cheese),
        [Species.Rabbit] = new("#A9DC72", "#B98250", "#7E5230", "#452A14", x => 2 + 3 * Wave(x, 44), p =>
        {
            p.Grass("#83BE4C", 8, 5);
            // Carrots, as seen from below.
            foreach (var (x, _) in p.Every(24, 20)) { double y = p.Under(x) - 3; p.Patch("#F58A2C", "#A8500C", x - 4, y, x + 4, y, x + 0.5, y + 15); p.Line("#A8500C", 0.8, x - 2, y + 5, x + 1, y + 5); }
            foreach (var (x, i) in p.Every(38, 26)) { p.Oval(x, -4, 2.4, 2.4, i % 2 == 0 ? "#FFFFFF" : "#F9B6CC"); p.Oval(x, -4, 1, 1, "#F5B53C"); }
        }, Burrow),
        [Species.Fox] = new("#E8963A", "#8A573A", "#4C2C1E", "#2C170D", Teeth, p =>
        {
            foreach (var (x, i) in p.Every(9, 10)) p.Oval(x, i % 2 * 1.5 - 1, 4, 2, i % 3 == 0 ? "#C8451B" : i % 3 == 1 ? "#F2B63C" : "#DB6B22");
            Stones(p, "#B07C58");
        }, Tent),
        [Species.Panda] = new("#A4D07A", "#A3AE9C", "#66735F", "#39422F", x => 2 + 2 * Wave(x, 30), p =>
        {
            foreach (var (x, i) in p.Every(10, 18))
            {
                double y = p.Under(x) - 2, end = y + 8 + i * 5 % 7;
                p.Line("#4C7A2C", 5.4, x, y, x, end);
                p.Line("#86BE4C", 4, x, y, x, end);
                p.Line("#4C7A2C", 1, x - 2, y + 6, x + 2, y + 6);
            }
            p.Grass("#7FB254", 10, 4);
        }, BambooHut),
        [Species.Giraffe] = new("#EFCB62", "#DB9A50", "#99592A", "#5A300F", x => 1 + 7 * Spike(x, 46) + 2 * Wave(x, 13), p =>
        {
            p.Grass("#CC9F36", 5, 7);
            foreach (var (x, i) in p.Every(28)) p.Line("#7A4218", 1, x, 12, x + 4, 20, x - 1, 28, x + 3, p.Under(x) - 2);
        }, SavannaHut),
        [Species.Lion] = new("#E2BF80", "#A9917A", "#5F4E3E", "#33281C", Crags, p =>
        {
            foreach (var (x, i) in p.Every(31)) p.Line("#4A3C2E", 1.2, x, 13, x + 6, 24, x + 1, p.Under(x) - 3);
            foreach (var (x, i) in p.Every(26, 12)) p.Patch("#C4AC90", "#5F4E3E", x - 5, 1, x - 2, -3 - i % 2 * 2, x + 3, -3, x + 6, 1);
        }, Cave),
        [Species.Penguin] = new("#FFFFFF", "#CDEBFB", "#79B7E0", "#3E7FAE", Ice, p =>
        {
            foreach (var (x, i) in p.Every(19)) p.Line("#FFFFFF", 1.6, x, 15, x - 5, 24);
            foreach (var (x, i) in p.Every(34, 20)) p.Oval(x, 0, 8, 3, "#FFFFFF");
        }, Igloo),
        [Species.Monkey] = new("#58B04F", "#87633A", "#49341F", "#251808", Soft, p =>
        {
            foreach (var (x, i) in p.Every(17))
            {
                double y = p.Under(x) - 2, end = y + 7 + i * 3 % 7;
                p.Line("#3F8A38", 1.6, x, y, x + 2, (y + end) / 2, x, end);
                p.Oval(x - 2.5, y + 4, 2.8, 1.5, "#6CC85E");
                p.Oval(x + 3, end - 2, 2.8, 1.5, "#6CC85E");
            }
            foreach (var (x, _) in p.Every(15, 9)) { p.Line("#3F8A38", 2, x, 1, x - 5, -5); p.Line("#6CC85E", 2, x, 1, x + 5, -5); p.Line("#3F8A38", 2, x, 1, x, -7); }
        }, JungleHut),
        [Species.Elephant] = new("#F1DC9C", "#DDB46A", "#AC7C3E", "#64431A", x => 3 + 5 * Wave(x, 50), p =>
        {
            // A spring that runs over the edge.
            foreach (var (x, i) in p.Every(62, 34))
            {
                double end = p.Under(x) + 5;
                p.Patch("#58AEE8", null, x - 7, 1, x + 7, 1, x + 5, end - 3, x + 2, end + 3, x - 1, end - 2, x - 4, end + 1);
                p.Line("#C6E8FB", 1.4, x - 3, 3, x - 2, end - 5);
                p.Line("#C6E8FB", 1.2, x + 2, 8, x + 2, end - 2);
                p.Oval(x, 1, 11, 2.4, "#8CCBF2");
            }
            foreach (var (x, _) in p.Every(27, 12)) p.Oval(x, p.Under(x) - 6, 3, 1.6, "#8F6630");
        }, Oasis),
    };

    static void Stones(Pencil p, string color) { foreach (var (x, i) in p.Every(33, 20)) p.Oval(x, p.Under(x) - 5, 3.4 - i % 2, 2.2, color); }

    static void Bone(Pencil p, double x, double y, double tilt)
    {
        p.Line("#FFF4DE", 2.6, x - 6, y - tilt / 2, x + 6, y + tilt / 2);
        foreach (int s in new[] { -1, 1 }) { p.Oval(x + 6 * s, y + tilt / 2 * s - 1.6, 2, 2, "#FFF4DE"); p.Oval(x + 6 * s, y + tilt / 2 * s + 1.6, 2, 2, "#FFF4DE"); }
    }

    // ---- Homes, in 64x52 with the ground at the bottom and the door in the middle ----

    const string Inside = "#2A1A14";

    static void Door(Canvas c, string line, double wide = 20, double tall = 25)
    {
        double l = 32 - wide / 2, r = 32 + wide / 2, y = 52 - tall + wide / 2;
        c.Shape(FormattableString.Invariant($"M {l},52 L {l},{y} A {wide / 2},{wide / 2} 0 0 1 {r},{y} L {r},52 Z"), Inside, line).StrokeThickness = 1.8;
    }

    static void CatHouse(Canvas c)
    {
        c.Shape("M 7,24 L 9,3 L 23,14 Z", "#F7A8C0", "#8E3A57");
        c.Shape("M 57,24 L 55,3 L 41,14 Z", "#F7A8C0", "#8E3A57");
        c.Shape("M 11,18 L 12,9 L 18,14 Z", "#FBE0E8");
        c.Shape("M 53,18 L 52,9 L 46,14 Z", "#FBE0E8");
        c.Shape("M 5,52 L 5,28 C 5,8 59,8 59,28 L 59,52 Z", "#F7A8C0", "#8E3A57");
        c.Oval(29, 15, 6, 5, "#8E3A57", true); // a paw over the door
        foreach (var (x, y) in new[] { (26.5, 12.5), (30.7, 11), (34.8, 12.5) }) c.Oval(x, y, 2.8, 3, "#8E3A57", true);
        Door(c, "#8E3A57", 22);
        c.Line("M 10,38 L 16,39 M 10,43 L 16,42 M 54,38 L 48,39 M 54,43 L 48,42", "#8E3A57", 1.2);
    }

    static void DogHouse(Canvas c)
    {
        c.Box(9, 22, 46, 30, "#F0C48A", 2).Stroke = Draw.Paint("#6E4220");
        c.Line("M 10,31 L 54,31 M 10,40 L 54,40", "#CF9656", 1);
        c.Shape("M 32,2 L 62,24 L 57,29 L 32,11 L 7,29 L 2,24 Z", "#E2554A", "#7C1F1A");
        c.Shape("M 32,11 L 53,26 L 53,27 L 11,27 L 11,26 Z", "#F0C48A");
        c.Line("M 27,20 L 37,20", "#FFFFFF", 3);
        foreach (var (x, y) in new[] { (24.5, 17.5), (24.5, 20), (36, 17.5), (36, 20) }) c.Oval(x, y, 3.4, 3.4, "#FFFFFF", true);
        Door(c, "#6E4220", 22, 26);
    }

    static void Tree(Canvas c)
    {
        c.Shape("M 13,52 C 18,44 17,34 16,20 L 48,20 C 47,34 46,44 51,52 Z", "#A8703F", "#4E2C14");
        c.Line("M 20,48 C 22,40 21,32 21,26 M 44,48 C 42,40 43,32 43,26", "#7E4E28", 1.2);
        foreach (var (x, y, d) in new[] { (0, 8, 22), (42, 8, 22), (8, 0, 24), (32, 0, 24), (20, -4, 24), (19, 6, 26) }) c.Oval(x, y, d, d * 0.8, "#8DBB4A").Stroke = Draw.Paint("#4C6E1E");
        foreach (var (x, y) in new[] { (10.0, 14.0), (50.0, 13.0), (30.0, 6.0) }) { c.Oval(x, y, 5, 6, "#C98240"); c.Oval(x - 0.5, y - 1, 6, 3, "#6B3E1C", true); }
        Door(c, "#4E2C14", 19, 25);
    }

    static void Cheese(Canvas c)
    {
        c.Shape("M 2,52 L 2,28 L 50,6 C 58,8 62,14 62,22 L 62,52 Z", "#FFD04A", "#9A6410");
        c.Shape("M 2,28 L 50,6 C 58,8 62,14 62,22 L 62,28 Z", "#FFE68C", "#9A6410");
        foreach (var (x, y, d) in new[] { (7, 34, 7), (49, 33, 9), (10, 44, 5), (47, 45, 6), (38, 15, 6) }) c.Oval(x, y, d, d * 0.85, "#E2A021", true);
        Door(c, "#9A6410", 19, 22);
        c.Line("M 13,22 L 13,10", "#7A4A18", 1.6);
        c.Shape("M 13,9 L 23,12.5 L 13,16 Z", "#E2554A", "#7C1F1A");
    }

    static void Burrow(Canvas c)
    {
        c.Shape("M 20,18 C 15,2 21,-4 25,6 L 27,16 Z", "#FAF1EE", "#97797A");
        c.Shape("M 44,18 C 49,2 43,-4 39,6 L 37,16 Z", "#FAF1EE", "#97797A");
        c.Shape("M 21,14 C 19,5 22,2 24,8 Z M 43,14 C 45,5 42,2 40,8 Z", "#F9B6CC");
        c.Shape("M 1,52 C 4,26 16,13 32,13 C 48,13 60,26 63,52 Z", "#96CE5E", "#4C7A2C");
        c.Shape("M 18,52 L 18,38 A 14,14 0 0 1 46,38 L 46,52 Z", "#C98F58", "#6B431F");
        Door(c, "#6B431F", 20, 24);
        foreach (var (x, y, color) in new[] { (8, 38, "#FFFFFF"), (52, 36, "#F9B6CC"), (15, 25, "#FFE27A"), (46, 23, "#FFFFFF") })
        {
            foreach (var (dx, dy) in new[] { (-2, 0), (2, 0), (0, -2), (0, 2) }) c.Oval(x + dx, y + dy, 3.2, 3.2, color, true);
            c.Oval(x + 0.6, y + 0.6, 2, 2, "#F5A623", true);
        }
    }

    static void Tent(Canvas c)
    {
        c.Line("M 32,8 L 32,-1", "#6B431F", 1.8);
        c.Shape("M 32,-2 L 42,1.5 L 32,5 Z", "#FFD04A", "#9A6410");
        c.Shape("M 32,6 L 63,52 L 1,52 Z", "#2FA79B", "#0F5650");
        c.Shape("M 32,6 L 42,52 L 22,52 Z", "#F6E3BC");
        c.Shape("M 32,6 L 20,52 L 11,52 Z M 32,6 L 44,52 L 53,52 Z", "#F6E3BC");
        c.Shape("M 32,20 L 43,52 L 21,52 Z", Inside, "#0F5650");
        c.Shape("M 32,20 L 21,52 L 15,52 C 22,42 28,32 32,20 Z", "#F47F32", "#5E230C");
        c.Shape("M 32,20 L 43,52 L 49,52 C 42,42 36,32 32,20 Z", "#F47F32", "#5E230C");
        c.Line("M 6,44 L 0,51 M 58,44 L 64,51", "#6B431F", 1.4);
    }

    static void BambooHut(Canvas c)
    {
        foreach (double x in new[] { 9, 15, 21, 38, 44, 50.0 })
        {
            c.Box(x, 20, 5.6, 32, "#A5D063", 2).Stroke = Draw.Paint("#4C7A2C");
            c.Line(FormattableString.Invariant($"M {x},30 L {x + 5.6},30 M {x},41 L {x + 5.6},41"), "#4C7A2C", 1);
        }
        c.Box(26, 20, 13, 10, "#A5D063").Stroke = Draw.Paint("#4C7A2C");
        c.Shape("M 0,24 C 10,22 20,12 24,5 L 40,5 C 44,12 54,22 64,24 C 58,28 6,28 0,24 Z", "#D0553F", "#6E1F14");
        c.Shape("M 18,6 C 24,4 29,1 32,-3 C 35,1 40,4 46,6 C 42,9 22,9 18,6 Z", "#D0553F", "#6E1F14");
        c.Line("M 10,24 L 10,29 M 54,24 L 54,29", "#6E1F14", 1);
        c.Oval(7, 28, 6, 7, "#FFB74A").Stroke = Draw.Paint("#9A4A10");
        c.Oval(51, 28, 6, 7, "#FFB74A").Stroke = Draw.Paint("#9A4A10");
        Door(c, "#4C7A2C", 18, 23);
    }

    static void SavannaHut(Canvas c)
    {
        c.Shape("M 11,52 L 11,24 L 53,24 L 53,52 Z", "#F8CE68", "#7A4A18");
        foreach (var data in new[] { "M 14,28 L 20,27 L 21,33 L 15,35 Z", "M 45,27 L 50,29 L 50,35 L 44,33 Z", "M 13,39 L 19,38 L 18,46 L 13,46 Z", "M 46,39 L 51,38 L 51,47 L 45,45 Z" }) c.Shape(data, "#C27A34");
        c.Shape("M 32,-4 C 26,10 14,20 3,27 C 20,31 44,31 61,27 C 50,20 38,10 32,-4 Z", "#D9A648", "#7A4A18");
        c.Line("M 32,0 L 32,28 M 27,10 L 18,27 M 37,10 L 46,27 M 22,17 L 10,26 M 42,17 L 54,26", "#A8752A", 1.1);
        Door(c, "#7A4A18", 20, 25);
    }

    static void Cave(Canvas c)
    {
        c.Shape("M 0,52 L 4,34 L 11,28 L 14,15 L 24,11 L 30,3 L 41,6 L 47,15 L 55,20 L 58,34 L 64,52 Z", "#A79079", "#40342A");
        c.Shape("M 14,15 L 24,11 L 27,20 L 17,26 Z M 41,6 L 47,15 L 42,21 L 35,12 Z M 55,20 L 58,34 L 51,33 L 48,24 Z M 4,34 L 11,28 L 15,38 L 8,43 Z", "#C6B19A");
        c.Shape("M 17,52 L 18,38 L 23,29 L 31,25 L 40,28 L 46,37 L 47,52 Z", Inside, "#40342A").StrokeThickness = 1.6;
        c.Shape("M 24,29 L 26,35 L 28,27 Z M 34,26 L 36,33 L 39,28 Z", "#8B7661"); // teeth of stone
        c.Shape("M 27,6 L 28.5,-2 L 31,2 L 33.5,-3 L 36,2 L 38.5,-2 L 40,6 Z", "#FFD04A", "#9A6410"); // the king lives here
    }

    static void Igloo(Canvas c)
    {
        c.Shape("M 2,52 C 2,20 14,8 32,8 C 50,8 62,20 62,52 Z", "#E8F6FE", "#4A8AB8");
        c.Line("M 6,33 L 58,33 M 12,21 L 52,21 M 32,8 L 32,21 M 20,21 L 18,33 M 44,21 L 46,33 M 9,33 L 8,52 M 55,33 L 56,52", "#8CC1E2", 1.2);
        c.Shape("M 15,52 L 15,40 A 17,17 0 0 1 49,40 L 49,52 Z", "#D3ECFA", "#4A8AB8");
        Door(c, "#4A8AB8", 21, 24);
        c.Line("M 46,10 L 46,-2", "#6B431F", 1.4);
        c.Shape("M 46,-2 L 56,1 L 46,4.5 Z", "#E2554A", "#7C1F1A");
    }

    static void JungleHut(Canvas c)
    {
        c.Box(11, 22, 42, 30, "#B07A44", 3).Stroke = Draw.Paint("#43240F");
        c.Line("M 12,30 L 52,30 M 12,38 L 52,38 M 12,46 L 52,46", "#7E5228", 1.2);
        foreach (var (data, color) in new[]
        {
            ("M 32,8 C 14,6 4,16 0,29 C 12,26 24,22 32,8 Z", "#4FA647"), ("M 32,8 C 50,6 60,16 64,29 C 52,26 40,22 32,8 Z", "#4FA647"),
            ("M 32,6 C 20,8 14,18 13,30 C 22,26 30,18 32,6 Z", "#74C864"), ("M 32,6 C 44,8 50,18 51,30 C 42,26 34,18 32,6 Z", "#74C864"),
            ("M 32,-2 C 24,8 25,20 32,27 C 39,20 40,8 32,-2 Z", "#4FA647"),
        }) c.Shape(data, color, "#205A1C");
        Door(c, "#43240F", 20, 23);
        c.Shape("M 52,29 C 49,34 50,40 54,42 C 53,37 54,33 55,29 Z M 55,29 C 54,34 56,40 60,41 C 58,36 58,33 57,29 Z", "#FFD84A", "#8F5A0C");
    }

    static void Oasis(Canvas c)
    {
        c.Shape("M 56,52 C 53,38 55,24 58,12 L 61,13 C 59,26 59,40 62,52 Z", "#B07A44", "#5A3416");
        foreach (var data in new[] { "M 59,12 C 50,4 43,7 41,14 C 47,11 53,11 59,12 Z", "M 59,12 C 55,2 48,-3 43,0 C 50,3 54,7 59,12 Z", "M 59,12 C 60,3 63,0 66,-1 C 65,5 63,9 59,12 Z", "M 59,12 C 64,11 67,14 68,20 C 64,17 61,15 59,12 Z" }) c.Shape(data, "#5DB552", "#205A1C");
        c.Shape("M 4,52 L 4,34 C 4,14 18,9 28,5 C 38,9 52,14 52,34 L 52,52 Z", "#EBCB92", "#7A5426");
        c.Line("M 5,31 L 9,27 L 13,31 L 17,27 L 21,31 L 25,27 L 29,31 L 33,27 L 37,31 L 41,27 L 45,31 L 51,27", "#3E7FC0", 2);
        c.Oval(24.5, 0, 7, 7, "#FFD04A").Stroke = Draw.Paint("#9A6410");
        Door(c, "#7A5426", 20, 20);
    }
}

/// <summary>The platform: a floating strip of earth, with a piece for each animal that lives on it.</summary>
public class Ground : FrameworkElement
{
    Land[] lands = [Land.Of(null)];
    double scale = 1;

    /// <summary>From left to right. Empty is a meadow.</summary>
    public void Show(IEnumerable<Species> who, double scale)
    {
        lands = [.. who.Select(s => Land.Of(s))];
        if (lands.Length == 0) lands = [Land.Of(null)];
        this.scale = scale;
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info) => InvalidateVisual();

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 80 || h < 20) return;
        double reach = w / 2 - Spot.Margin / scale;
        double Side(int i) => i == 0 ? 0 : i == lands.Length ? w : w / 2 + reach * (2.0 * i / lands.Length - 1);
        for (int i = 0; i < lands.Length; i++) Piece(d, lands[i], Side(i), Side(i + 1), w, h);
    }

    static void Piece(DrawingContext d, Land land, double left, double right, double w, double h)
    {
        // Round at the outer ends, and thinner below them.
        double End(double x) => Math.Min(x, w - x);
        double Top(double x) => End(x) is < 10 and var e ? 9 * (1 - Math.Sqrt(Math.Max(0, 1 - Math.Pow(1 - e / 10, 2)))) : 0;
        double Under(double x) => (h + land.Depth(x - left) * Math.Min(1, End(x) / 30)) * (0.5 + 0.5 * Math.Sqrt(Math.Clamp(End(x) / 26, 0, 1)));
        double Edge(double at, double y) => at <= 0 || at >= w ? at : at + Math.Sin(y / 6) * 2.2;

        Geometry Shape(Func<double, double> lower)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(left, Top(left)), true, true);
                for (double x = left; x < right; x += 2) c.LineTo(new Point(x, Top(x)), true, true);
                for (double y = Top(right); y < lower(right); y += 3) c.LineTo(new Point(Edge(right, y), y), true, true);
                for (double x = right; x > left; x -= 1.5) c.LineTo(new Point(x, lower(x)), true, true);
                for (double y = lower(left); y > Top(left); y -= 3) c.LineTo(new Point(Edge(left, y), y), true, true);
            }
            g.Freeze();
            return g;
        }

        var outline = Land.Ink(land.Line, 1.2);
        d.DrawGeometry(land.Earth, outline, Shape(Under));
        d.DrawGeometry(Land.Tone(land.Top), null, Shape(x => Math.Min(Under(x), 7 + 2.2 * Math.Sin((x - left) / 5) + Math.Sin((x - left) / 2.3))));
        land.Trim(new Land.Pencil(d, left, right, h, Under));
    }
}

/// <summary>The home of one animal, standing on its piece of ground.</summary>
public class Dwelling
{
    public const double Wide = 64, Tall = 52;
    public readonly Canvas Art = new() { Width = Wide, Height = Tall };
    readonly Canvas eyes = new() { Visibility = Visibility.Hidden };
    readonly ScaleTransform lids = new(1, 1, 32, 39);
    /// <summary>0 while it is still in the ground, 1 when it stands.</summary>
    public double Raise = 1;

    public Dwelling(Species who)
    {
        Land.Of(who).Home(Art);
        foreach (double x in new[] { 26.0, 33.5 }) { eyes.Oval(x, 36, 4.6, 5.6, "#FFF3C4", true); eyes.Oval(x + 1.5, 37.4, 2, 2.8, "#1A0F0A", true); }
        eyes.RenderTransform = lids;
        Art.Children.Add(eyes);
    }

    /// <summary>Somebody looks out of the dark.</summary>
    public bool Lived { get => eyes.Visibility == Visibility.Visible; set => eyes.Visibility = value ? Visibility.Visible : Visibility.Hidden; }
    public bool Shut { set => lids.ScaleY = value ? 0.12 : 1; }
}
