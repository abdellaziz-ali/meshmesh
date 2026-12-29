using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AttendanceIsland;

/// <summary>Fireworks, or a screen that breaks and mends itself, on every screen at once for a few seconds.</summary>
public class Celebration
{
    static Celebration? running;
    readonly List<Window> windows = [];
    readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(25) };
    DateTime last = DateTime.UtcNow;

    public static void Run(Window owner, Blast blast, string text, bool sound)
    {
        if (running is not null || blast == Blast.None) return;
        if (blast == Blast.Surprise) blast = Random.Shared.Next(2) == 0 ? Blast.Fireworks : Blast.Explosion;
        running = new Celebration(owner, blast == Blast.Explosion, text, sound);
    }

    Celebration(Window owner, bool explode, string text, bool sound)
    {
        var screens = Screens.All();
        // Without animations (a Windows setting) only the text is shown.
        bool still = !SystemParameters.ClientAreaAnimation;
        // Photograph every screen before the first window covers one. The pictures are never saved.
        var photos = screens.Select(s => explode && !still ? Screens.Photo(s.Name) : null).ToList();
        for (int i = 0; i < screens.Count; i++)
        {
            Show show = still ? new Show() : photos[i] is { } photo ? new Shatter(photo) : new Fireworks();
            (show.Text, show.Width, show.Height) = (text, screens[i].Full.Width, screens[i].Full.Height);
            var window = new Window
            {
                Owner = owner, Title = "Celebration", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null,
                Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Focusable = false,
                Left = screens[i].Full.Left, Top = screens[i].Full.Top, Width = show.Width, Height = show.Height, Content = show,
            };
            // Fireworks let clicks through. A broken screen hides what is under it, so there a click ends the show instead.
            int through = show is Shatter ? 0 : WindowStyles.ClickThrough;
            window.SourceInitialized += (_, _) => WindowStyles.Add(window, WindowStyles.ToolWindow | WindowStyles.NoActivate | through);
            window.MouseDown += (_, _) => End();
            windows.Add(window);
        }
        foreach (var w in windows) w.Show();
        timer.Tick += (_, _) => Step();
        timer.Start();
        if (sound) Noise.Play(explode ? [Shatter.Boom] : [0.9, 1.7, 2.2, 3.1, 3.7, 4.6, 5.3]);
    }

    void Step()
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min(0.1, (now - last).TotalSeconds);
        last = now;
        bool over = true;
        foreach (var show in windows.Select(w => (Show)w.Content))
        {
            show.Age += dt;
            show.Step(dt);
            show.InvalidateVisual();
            over &= show.Age > show.Length;
        }
        if (over) End();
    }

    void End()
    {
        if (running != this) return;
        running = null;
        timer.Stop();
        foreach (var w in windows) w.Close();
    }

    /// <summary>A full-screen program or a presentation is running: not the moment.</summary>
    public static bool Unwelcome => SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}

/// <summary>One screen of a celebration. On its own it shows only the text.</summary>
public class Show : FrameworkElement
{
    public string Text = "";
    public double Age;
    public virtual double Length => 4;
    protected virtual double TextFrom => 0.2;

    public virtual void Step(double dt) { }
    protected override void OnRender(DrawingContext dc) => Banner(dc);

    protected static double R(double from, double to) => from + Random.Shared.NextDouble() * (to - from);

    /// <summary>0 before, 1 after, and smooth in between.</summary>
    protected static double Ease(double value, double from, double to)
    {
        double t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    protected void Banner(DrawingContext dc)
    {
        double shown = Ease(Age, TextFrom, TextFrom + 0.4) * (1 - Ease(Age, Length - 0.9, Length - 0.4));
        if (shown <= 0) return;
        var text = new FormattedText(Text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.RightToLeft,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 54, Brushes.White, 1);
        double w = text.Width + 100, h = text.Height + 36;
        dc.PushOpacity(shown);
        dc.PushTransform(new ScaleTransform(0.7 + 0.3 * shown, 0.7 + 0.3 * shown, ActualWidth / 2, ActualHeight * 0.42));
        dc.DrawRoundedRectangle(Brushes.Black, new Pen(Draw.Paint("#FFCF4A"), 3), new Rect((ActualWidth - w) / 2, ActualHeight * 0.42 - h / 2, w, h), h / 2, h / 2);
        // The origin of right-to-left text is its right edge.
        dc.DrawText(text, new Point((ActualWidth + text.Width) / 2, ActualHeight * 0.42 - text.Height / 2));
        dc.Pop();
        dc.Pop();
    }
}

public class Fireworks : Show
{
    class Spark { public double X, Y, Vx, Vy, Age, Life; public required Pen[] Pens; }
    class Rocket { public double X, Y, Speed, Top; public required Pen[] Pens; }

    const int Shades = 8;
    static readonly Pen[][] Colors = [.. new[] { "#FF5A5F", "#FFCF4A", "#5DE2A5", "#5AB8FF", "#C58BFF", "#FF8AC4", "#FFFFFF" }.Select(Fading)];
    readonly List<Spark> sparks = [];
    readonly List<Rocket> rockets = [];
    double next = 0.1;

    public override double Length => 8;
    protected override double TextFrom => 0.8;

    /// <summary>One colour from faint to full: changing the pen is cheaper than changing the opacity.</summary>
    static Pen[] Fading(string hex) => [.. Enumerable.Range(1, Shades).Select(i =>
    {
        var c = Draw.Rgb(hex);
        c.A = (byte)(255 * i / Shades);
        var pen = new Pen(new SolidColorBrush(c), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    })];

    static T Pick<T>(IReadOnlyList<T> list) => list[Random.Shared.Next(list.Count)];

    public override void Step(double dt)
    {
        if (Age > next && Age < Length - 2.8)
        {
            next = Age + R(0.12, 0.38);
            double top = ActualHeight * R(0.14, 0.5);
            rockets.Add(new Rocket { X = ActualWidth * R(0.1, 0.9), Y = ActualHeight, Top = top, Speed = (ActualHeight - top) / R(0.6, 0.9), Pens = Pick(Colors) });
        }
        foreach (var r in rockets.ToList())
        {
            r.Y -= r.Speed * dt;
            sparks.Add(new Spark { X = r.X, Y = r.Y, Vx = R(-15, 15), Vy = R(20, 90), Life = 0.4, Pens = Colors[1] });
            if (r.Y > r.Top) continue;
            rockets.Remove(r);
            Burst(r);
        }
        double drag = Math.Exp(-1.7 * dt);
        foreach (var s in sparks)
        {
            s.Age += dt;
            s.Vx *= drag;
            s.Vy = s.Vy * drag + 95 * dt;
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;
        }
        sparks.RemoveAll(s => s.Age > s.Life);
    }

    void Burst(Rocket r)
    {
        double size = R(330, 560);
        int shape = Random.Shared.Next(6);
        var other = Pick(Colors);
        for (int i = 0; i < 120; i++)
        {
            double turn = R(0, Math.Tau);
            var (x, y) = shape switch
            {
                0 => Heart(turn),
                1 => Paw(i),
                2 => (Math.Cos(turn), Math.Sin(turn) * 0.45), // ring
                _ => Disc(0, 0, 1),
            };
            sparks.Add(new Spark { X = r.X, Y = r.Y, Vx = x * size, Vy = y * size, Life = R(1.3, 2.1), Pens = i % 3 == 0 ? other : r.Pens });
        }
    }

    static (double, double) Heart(double t) =>
        (Math.Pow(Math.Sin(t), 3), -(13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t)) / 16);

    static (double, double) Paw(int i) => (i % 9) switch
    {
        0 => Disc(-0.75, -0.1, 0.2),
        1 => Disc(-0.28, -0.62, 0.22),
        2 => Disc(0.28, -0.62, 0.22),
        3 => Disc(0.75, -0.1, 0.2),
        _ => Disc(0, 0.38, 0.46),
    };

    static (double, double) Disc(double x, double y, double radius)
    {
        double turn = R(0, Math.Tau), far = radius * Math.Sqrt(R(0, 1));
        return (x + Math.Cos(turn) * far, y + Math.Sin(turn) * far);
    }

    protected override void OnRender(DrawingContext dc)
    {
        // A little night, so the colours also show over white windows.
        byte dark = (byte)(150 * Ease(Age, 0, 0.6) * (1 - Ease(Age, Length - 0.9, Length)));
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(dark, 6, 8, 24)), null, new Rect(RenderSize));
        foreach (var s in sparks)
        {
            int shade = Math.Clamp((int)((1 - s.Age / s.Life) * Shades * 1.6), 0, Shades - 1);
            dc.DrawLine(s.Pens[shade], new Point(s.X, s.Y), new Point(s.X - s.Vx * 0.05, s.Y - s.Vy * 0.05));
        }
        Banner(dc);
    }
}

/// <summary>A picture of the screen cracks, blows apart, and then plays backwards until it is whole again.</summary>
public class Shatter(BitmapSource photo) : Show
{
    class Shard { public required Geometry Shape; public Point Middle; public double Vx, Vy, Spin, Grow; }

    public const double Boom = 0.9;
    const double Rewind = 3.2, Whole = 4.6;
    static readonly Brush Night = Draw.Paint("#0B0B18");
    static readonly Pen Crack = Line("#FFFFFF", 1.4), Depth = Line("#B0101018", 3.4), Edge = Line("#66FFFFFF", 1);
    static readonly Brush[] Fire = [.. new[] { "#FFF3B0", "#FFB13D", "#FF6B2C", "#B8B2AE" }.Select(Glow)];
    readonly List<Shard> shards = [];
    readonly List<(Point A, Point B, double Far)> cracks = [];
    readonly List<(double Angle, double Speed, double Size, Brush Fill)> flames = [];
    ImageBrush? picture;
    Point heart;

    public override double Length => 5;
    protected override double TextFrom => 1.3;

    static Pen Line(string color, double width) { var pen = new Pen(Draw.Paint(color), width); pen.Freeze(); return pen; }

    static Brush Glow(string hex)
    {
        var c = Draw.Rgb(hex);
        var brush = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    void Break()
    {
        double w = ActualWidth, h = ActualHeight;
        picture = new ImageBrush(photo) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, w, h), Stretch = Stretch.Fill };
        picture.Freeze();
        heart = new Point(w * R(0.35, 0.65), h * R(0.35, 0.6));
        int columns = Math.Max(4, (int)(w / 190)), rows = Math.Max(4, (int)(h / 180));
        var grid = new Point[columns + 1, rows + 1];
        for (int x = 0; x <= columns; x++)
            for (int y = 0; y <= rows; y++)
                grid[x, y] = new Point((x + (x == 0 || x == columns ? 0 : R(-0.36, 0.36))) * w / columns, (y + (y == 0 || y == rows ? 0 : R(-0.36, 0.36))) * h / rows);
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
            {
                Point a = grid[x, y], b = grid[x + 1, y], c = grid[x + 1, y + 1], d = grid[x, y + 1];
                if (Random.Shared.Next(2) == 0) { Add(a, b, c); Add(a, c, d); }
                else { Add(a, b, d); Add(b, c, d); }
            }
        for (int i = 0; i < 46; i++) flames.Add((R(0, Math.Tau), R(80, 900), R(90, 260), Fire[i % Fire.Length]));
    }

    void Add(Point a, Point b, Point c)
    {
        var shape = new StreamGeometry();
        using (var pen = shape.Open()) { pen.BeginFigure(a, true, true); pen.LineTo(b, true, true); pen.LineTo(c, true, true); }
        shape.Freeze();
        var middle = new Point((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3);
        var away = middle - heart;
        double far = Math.Max(60, away.Length), push = 90000 / (far + 160) + R(60, 260);
        shards.Add(new Shard { Shape = shape, Middle = middle, Vx = away.X / far * push, Vy = away.Y / far * push - R(60, 260), Spin = R(-260, 260), Grow = R(-0.12, 0.4) });
        foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) cracks.Add((p, q, ((p - heart).Length + (q - heart).Length) / 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth == 0) return;
        if (picture is null) Break();
        var all = new Rect(RenderSize);
        dc.PushOpacity(1 - Ease(Age, Whole, Length));
        dc.DrawRectangle(Night, null, all);

        // Time as the pieces see it: forwards from the bang, then quickly back to it.
        double t = Age < Rewind ? Math.Max(0, Age - Boom) : (Rewind - Boom) * (1 - Ease(Age, Rewind, Whole));
        if (t == 0)
        {
            double shake = Age < Boom ? 7 * Ease(Age, 0.1, Boom) : 0;
            dc.PushTransform(new TranslateTransform(R(-shake, shake), R(-shake, shake)));
            dc.DrawRectangle(picture, null, all);
            if (Age < Boom)
            {
                double reach = Math.Pow(Age / Boom, 2) * new Vector(ActualWidth, ActualHeight).Length;
                foreach (var c in cracks) if (c.Far < reach) { dc.DrawLine(Depth, c.A, c.B); dc.DrawLine(Crack, c.A, c.B); }
            }
            dc.Pop();
        }
        else foreach (var s in shards)
        {
            double y = s.Vy * t + 330 * t * t, grow = Math.Max(0.1, 1 + s.Grow * t);
            if (s.Middle.Y + y > ActualHeight + 260) continue;
            var move = new Matrix();
            move.ScaleAt(grow, grow, s.Middle.X, s.Middle.Y);
            move.RotateAt(s.Spin * t, s.Middle.X, s.Middle.Y);
            move.Translate(s.Vx * t, y);
            dc.PushTransform(new MatrixTransform(move));
            dc.DrawGeometry(picture, Edge, s.Shape);
            dc.Pop();
        }

        double since = Age - Boom;
        if (since is > 0 and < 1.4)
        {
            dc.PushOpacity(1 - Ease(since, 0.25, 1.4));
            foreach (var f in flames)
            {
                double far = f.Speed * (1 - Math.Exp(-2.6 * since)), size = f.Size * (0.4 + since);
                dc.DrawEllipse(f.Fill, null, heart + new Vector(Math.Cos(f.Angle), Math.Sin(f.Angle)) * far, size, size);
            }
            dc.Pop();
            // A single soft flash.
            byte flash = (byte)(170 * Math.Max(0, 1 - since / 0.4));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(flash, 255, 240, 214)), null, all);
        }
        Banner(dc);
        dc.Pop();
    }
}

/// <summary>Bangs made on the spot, so no sound files are needed.</summary>
static class Noise
{
    const int Rate = 22050;

    public static void Play(double[] bangs)
    {
        var samples = new double[(int)((bangs.Max() + 2) * Rate)];
        double loud = bangs.Length == 1 ? 0.8 : 0.35, fade = bangs.Length == 1 ? 2.6 : 5;
        foreach (double at in bangs)
        {
            double low = 0;
            for (int i = 0, start = (int)(at * Rate); i < 1.8 * Rate && start + i < samples.Length; i++)
            {
                double t = (double)i / Rate;
                low += (Random.Shared.NextDouble() * 2 - 1 - low) * (0.05 + 0.4 * Math.Exp(-14 * t)); // sharp at first, then a rumble
                samples[start + i] += low * loud * 2.4 * Math.Exp(-fade * t);
            }
        }
        var file = new MemoryStream();
        var w = new BinaryWriter(file);
        w.Write("RIFF"u8); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples.Length * 2);
        foreach (double s in samples) w.Write((short)(Math.Clamp(s, -1, 1) * short.MaxValue));
        file.Position = 0;
        new SoundPlayer(file).Play();
    }
}
