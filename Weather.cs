using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>The weather around one platform, in a window of its own that lets every click through.</summary>
public class Weather
{
    const double Wide = 640, Below = 70, Most = 190;

    readonly Spot spot;
    readonly ScaleTransform zoom = new(1, 1);
    readonly View view = new();
    readonly Window window;
    SkyMode mode;
    double until; // when a surprise, or the rainbow, is over
    double clock;
    bool shown;

    public Weather(Window owner, Spot spot)
    {
        this.spot = spot;
        view.LayoutTransform = zoom;
        window = new Window
        {
            Owner = owner, Title = "Weather", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null, Topmost = true,
            ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Focusable = false, IsHitTestVisible = false, Content = view,
        };
        window.SourceInitialized += (_, _) => WindowStyles.Add(window, WindowStyles.ToolWindow | WindowStyles.NoActivate | WindowStyles.ClickThrough);
    }

    public Sky Now { get; private set; }
    /// <summary>Something moves fast enough to need a quick clock.</summary>
    public bool Falling => Now is Sky.Rain or Sky.Snow or Sky.Wind or Sky.Storm;

    public SkyMode Mode
    {
        get => mode;
        set
        {
            if (mode != value) until = 0;
            mode = value;
            Now = Choose();
            ShowOrHide();
        }
    }

    public void Show() { shown = true; ShowOrHide(); }
    public void Close() => window.Close();

    void ShowOrHide()
    {
        if (!shown || window.IsVisible == (mode != SkyMode.Off)) return;
        if (window.IsVisible) { window.Hide(); return; }
        Follow();
        window.Show();
    }

    /// <summary>Stay around the platform, inside its screen.</summary>
    public void Follow()
    {
        double wide = Math.Min(Wide, spot.Area.Width), ground = Math.Min(Most, spot.Headroom);
        double left = Math.Clamp(spot.Middle - wide / 2, 0, spot.Area.Width - wide);
        double height = ground + Math.Min(Below, Math.Max(0, spot.Area.Height - spot.Headroom));
        (view.Middle, view.Ground, view.Half) = (spot.Middle - left, ground, spot.Width / 2);
        double scale = spot.Scale;
        if (zoom.ScaleX != scale) zoom.ScaleX = zoom.ScaleY = scale;
        (wide, height) = (wide * scale, height * scale);
        (left, double top) = (left * scale + spot.Screen.Left, (spot.Headroom - ground) * scale + spot.Screen.Top);
        if (window.Left != left) window.Left = left;
        if (window.Top != top) window.Top = top;
        if (window.Width != wide) window.Width = wide;
        if (window.Height != height) window.Height = height;
    }

    Sky Choose()
    {
        switch (mode)
        {
            case SkyMode.Off: return Sky.Clear;
            case SkyMode.Surprise:
                if (clock < until) return Now;
                until = clock + 60 * (6 + Random.Shared.NextDouble() * 8);
                Sky next;
                do next = (Sky)Random.Shared.Next((int)Sky.Sun, (int)Sky.Rainbow); while (next == Now);
                return next;
            case SkyMode.ByTime: return DateTime.Now.Hour is >= 6 and < 18 ? Sky.Sun : Sky.Night;
            case SkyMode.Real: return RealSky.Now;
            default: return (Sky)(int)mode; // the fixed ones are in the same order
        }
    }

    public void Step(double time, double dt)
    {
        clock = time;
        if (mode == SkyMode.Off) return;
        if (Now != Sky.Rainbow || clock > until)
        {
            var next = Choose();
            if (next != Now && Now is Sky.Rain or Sky.Storm && next is not (Sky.Rain or Sky.Storm or Sky.Night) && Random.Shared.Next(100) < 60)
                (next, until) = (Sky.Rainbow, clock + 50);
            Now = next;
        }
        Follow();
        view.Step(Now, dt);
    }

    class View : FrameworkElement
    {
        class Bit { public double X, Y, Vx, Vy, Age, Turn; public bool Splash; }

        public double Middle, Ground, Half;
        readonly List<Bit> bits = [];
        readonly double[] snow = new double[48];
        readonly (double X, double Y, double Phase)[] stars = [.. Enumerable.Range(0, 26).Select(_ => (Random.Shared.NextDouble(), Random.Shared.NextDouble(), Random.Shared.NextDouble() * 6))];
        Sky sky;
        double age, wet, strength, flash, nextFlash = 5;
        Point[] bolt = [];

        static double R(double min, double max) => min + Random.Shared.NextDouble() * (max - min);
        static Brush Paint(string hex) => Draw.Paint(hex);
        static Pen Pen(string hex, double width)
        {
            var pen = new Pen(Paint(hex), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }
        static readonly Brush White = Paint("#FFFFFF"), Leaf1 = Paint("#D9822B"), Leaf2 = Paint("#7DB83C"), Water = Paint("#8078B4F0"), Star = Paint("#FFE08A"), Moon = Paint("#FFF0B8"), Disc = Paint("#FFC93C");
        static readonly Pen Wet = Pen("#C05FA4E6", 1.5), FlakeEdge = Pen("#90A8C8E8", 0.7), Gust = Pen("#70A8C0D4", 1.4), Ray = Pen("#D0FFB52E", 3), BoltPen = Pen("#FFE98A", 2.2), LeafEdge = Pen("#7A4A18", 0.6);
        static readonly Pen[] Arc = [.. new[] { "#90E24B4A", "#90EF9F27", "#90FFD84A", "#905DCA7A", "#905FA4E6", "#907F77DD" }.Select(c => Pen(c, 4.5))];
        static readonly Brush Glow = Fade("#70FFD468", "#00FFD468"), Dusk = Fade("#90101A3C", "#00101A3C"), Light = Fade("#FFFFFFFF", "#00FFFFFF");
        static readonly Brush[] Clouds = [Fade("#F0F4F8FC", "#D0C4D0DE"), Fade("#F08894A8", "#D0586478")];

        static Brush Fade(string from, string to)
        {
            var brush = new RadialGradientBrush(Draw.Rgb(from), Draw.Rgb(to));
            brush.Freeze();
            return brush;
        }

        public void Step(Sky now, double dt)
        {
            if (now != sky) { sky = now; strength = 0; bits.RemoveAll(b => !b.Splash); }
            age += dt;
            strength = Math.Min(1, strength + dt / 1.5);
            wet = Math.Clamp(wet + (sky is Sky.Rain or Sky.Storm ? dt / 25 : -dt / 12), 0, 1);
            if (sky != Sky.Snow) for (int i = 0; i < snow.Length; i++) snow[i] = Math.Max(0, snow[i] - dt * 0.5);

            int wanted = (int)(strength * sky switch { Sky.Rain => 46, Sky.Storm => 60, Sky.Snow => 44, Sky.Wind => 16, _ => 0 });
            double wide = ActualWidth, low = ActualHeight;
            if (wide == 0) return;
            for (int i = bits.Count(b => !b.Splash); i < wanted; i++)
            {
                var b = new Bit { X = R(0, wide), Y = R(-60, 24) };
                (b.Vx, b.Vy) = sky switch { Sky.Snow => (R(-8, 8), R(24, 44)), Sky.Wind => (R(110, 220), R(-6, 14)), _ => (-34, R(300, 380)) };
                if (sky == Sky.Wind) (b.X, b.Y) = (R(-wide / 2, 0), R(6, low - 20));
                bits.Add(b);
            }
            foreach (var b in bits.ToList())
            {
                b.Age += dt;
                if (b.Splash) { if (b.Age > 0.25) bits.Remove(b); continue; }
                double before = b.Y;
                b.X += (b.Vx + (sky == Sky.Snow ? Math.Sin(age * 1.6 + b.Y * 0.05) * 14 : 0)) * dt;
                b.Y += (b.Vy + (sky == Sky.Wind ? Math.Sin(age * 3 + b.X * 0.02) * 26 : 0)) * dt;
                b.Turn += 220 * dt;
                double side = b.X - Middle;
                if (sky != Sky.Wind && Math.Abs(side) < Half - 4 && before <= Ground && b.Y > Ground - 1)
                {
                    bits.Remove(b); // it landed on the platform
                    if (sky == Sky.Snow) { int at = Column(side); snow[at] = Math.Min(7, snow[at] + 0.9); }
                    else if (bits.Count < 90) bits.Add(new Bit { X = b.X, Y = Ground, Splash = true });
                }
                else if (b.Y > low || b.X > wide + 20) bits.Remove(b);
            }
            if (sky == Sky.Snow)
                for (int i = 1; i < snow.Length - 1; i++) snow[i] += (snow[i - 1] + snow[i + 1] - 2 * snow[i]) * Math.Min(0.3, dt * 2); // it settles

            flash = Math.Max(0, flash - dt * 1.6);
            if (sky == Sky.Storm && (nextFlash -= dt) < 0)
            {
                // One soft light at a time, far apart.
                nextFlash = R(7, 14);
                flash = 1;
                double x = Middle + R(-190, 190), y = 26;
                bolt = [new(x, y), .. Enumerable.Range(1, 5).Select(i => new Point(x + R(-14, 14) + i * 3, y + i * (Ground - 34) / 5))];
            }
            InvalidateVisual();
        }

        int Column(double side) => Math.Clamp((int)((side + Half) / (2 * Half) * snow.Length), 0, snow.Length - 1);

        protected override void OnRender(DrawingContext d)
        {
            double wide = ActualWidth, low = ActualHeight;
            d.PushClip(new RectangleGeometry(new Rect(0, 0, wide, low)));
            d.PushOpacity(strength);
            switch (sky)
            {
                case Sky.Sun: Sun(d, wide); break;
                case Sky.Night: Night(d, wide); break;
                case Sky.Rainbow:
                    for (int i = 0; i < Arc.Length; i++) d.DrawEllipse(null, Arc[i], new Point(Middle, Ground + 34), Math.Min(Half + 120, wide / 2 - 10) - i * 4.5, Ground + 24 - i * 4.5);
                    break;
                case Sky.Rain or Sky.Storm or Sky.Snow:
                    for (int i = 0; i < 5; i++) Cloud(d, wide * (i + 0.5) / 5 + Math.Sin(age * 0.2 + i * 2) * 16, 14 + i % 2 * 7, 1 - i % 2 * 0.2, Clouds[sky == Sky.Storm ? 1 : 0]);
                    break;
            }
            d.Pop();
            if (flash > 0)
            {
                d.PushOpacity(flash * 0.3);
                d.DrawEllipse(Light, null, new Point(bolt[0].X, 40), 170, 90);
                d.Pop();
                d.PushOpacity(Math.Min(1, flash * 1.4));
                for (int i = 1; i < bolt.Length; i++) d.DrawLine(BoltPen, bolt[i - 1], bolt[i]);
                d.Pop();
            }
            foreach (var b in bits)
            {
                if (b.Splash)
                {
                    double r = 2 + b.Age * 18;
                    d.DrawEllipse(null, Wet, new Point(b.X, b.Y - 1), r, r * 0.35);
                    continue;
                }
                double fade = Math.Clamp((low - b.Y) / 40, 0, 1);
                if (fade <= 0) continue;
                d.PushOpacity(fade);
                if (sky == Sky.Snow) d.DrawEllipse(White, FlakeEdge, new Point(b.X, b.Y), 1.4 + b.Vy / 26, 1.4 + b.Vy / 26);
                else if (sky != Sky.Wind) d.DrawLine(Wet, new Point(b.X, b.Y), new Point(b.X + 1, b.Y - 10));
                else if (b.Vx > 170) d.DrawLine(Gust, new Point(b.X, b.Y), new Point(b.X - 46, b.Y + 2));
                else
                {
                    d.PushTransform(new RotateTransform(b.Turn, b.X, b.Y));
                    d.DrawEllipse(b.Vx > 140 ? Leaf1 : Leaf2, LeafEdge, new Point(b.X, b.Y), 5, 2.6);
                    d.Pop();
                }
                d.Pop();
            }
            if (wet > 0.05)
                foreach (var (x, size) in new[] { (-0.55, 26.0), (0.1, 34.0), (0.66, 22.0) }) d.DrawEllipse(Water, null, new Point(Middle + x * Half, Ground), size * wet, 2.6 * wet);
            if (snow.Any(h => h > 0.2)) Pile(d);
            d.Pop();
        }

        void Pile(DrawingContext d)
        {
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                double from = Middle - Half + 10, width = 2 * Half - 20;
                g.BeginFigure(new Point(from, Ground + 3), true, true);
                for (int i = 0; i < snow.Length; i++)
                {
                    double part = (i + 0.5) / snow.Length;
                    g.LineTo(new Point(from + part * width, Ground + 1 - snow[i] * Math.Min(1, Math.Min(part, 1 - part) * 9)), true, true);
                }
                g.LineTo(new Point(from + width, Ground + 3), true, false);
            }
            d.DrawGeometry(White, FlakeEdge, shape);
        }

        static void Cloud(DrawingContext d, double x, double y, double size, Brush brush)
        {
            foreach (var (dx, dy, r) in new[] { (-30.0, 4.0, 15.0), (-12.0, -3.0, 20.0), (10.0, -2.0, 22.0), (31.0, 4.0, 15.0) }) d.DrawEllipse(brush, null, new Point(x + dx * size, y + dy * size), r * 1.25 * size, r * 0.72 * size);
        }

        /// <summary>Beside the platform, where no animal stands in front of it.</summary>
        double Beside(double wide) => Middle + Half + 60 < wide ? Middle + Half + 46 : Middle - Half - 46;

        void Sun(DrawingContext d, double wide)
        {
            var at = new Point(Beside(wide), Math.Min(48, Ground - 30));
            d.DrawEllipse(Glow, null, at, 62, 62);
            for (int i = 0; i < 10; i++)
            {
                double turn = age * 0.25 + i * Math.PI / 5, far = 29 + Math.Sin(age * 2 + i) * 2;
                d.DrawLine(Ray, at + new Vector(Math.Cos(turn), Math.Sin(turn)) * 22, at + new Vector(Math.Cos(turn), Math.Sin(turn)) * far);
            }
            d.DrawEllipse(Disc, null, at, 17, 17);
        }

        void Night(DrawingContext d, double wide)
        {
            d.DrawEllipse(Dusk, null, new Point(Middle, Ground * 0.55), Math.Min(Half + 130, wide / 2), Ground * 0.75);
            foreach (var (x, y, phase) in stars)
            {
                double r = 0.9 + Math.Max(0, Math.Sin(age * 1.4 + phase)) * 1.2;
                d.DrawEllipse(Star, null, new Point(Middle + (x - 0.5) * 2 * (Half + 80), 8 + y * (Ground - 34)), r, r);
            }
            var at = new Point(Beside(wide), Math.Min(42, Ground - 34));
            d.DrawEllipse(Glow, null, at, 34, 34);
            d.DrawGeometry(Moon, null, new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(at, 15, 15), new EllipseGeometry(at + new Vector(8, -5), 13, 13)));
        }
    }
}

/// <summary>The real weather of the chosen city, from open-meteo.com. Asks only after the user has chosen it and typed a city.</summary>
public static class RealSky
{
    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(15) };
    static string? asked;
    static DateTime again;
    static (double Lat, double Lon)? place;

    public static Sky Now { get; private set; }
    /// <summary>For the settings window: what went wrong, or null.</summary>
    public static string? Problem { get; private set; }

    /// <summary>Call often: it goes online at most every half hour, or when the city changes.</summary>
    public static async void Update(Config config, IEnumerable<WidgetConfig> widgets)
    {
        string city = config.City.Trim();
        if (city == "" || !widgets.Any(w => w.Shown && w.Sky == SkyMode.Real)) return;
        if (city == asked && DateTime.Now < again) return;
        if (city != asked) (place, Now) = (null, Sky.Clear);
        (asked, again) = (city, DateTime.Now.AddMinutes(30));
        try
        {
            if (place is null)
            {
                using var found = JsonDocument.Parse(await Web.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city)));
                if (!found.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) { Problem = "المدينة دي مش موجودة. جرّب تكتبها بالإنجليزي."; return; }
                place = (results[0].GetProperty("latitude").GetDouble(), results[0].GetProperty("longitude").GetDouble());
            }
            var (lat, lon) = place.Value;
            using var got = JsonDocument.Parse(await Web.GetStringAsync(FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={lat:0.##}&longitude={lon:0.##}&current=weather_code,is_day,wind_speed_10m")));
            if (city != asked) return; // changed meanwhile
            var now = got.RootElement.GetProperty("current");
            Now = Read((int)now.GetProperty("weather_code").GetDouble(), now.GetProperty("is_day").GetDouble() > 0, now.GetProperty("wind_speed_10m").GetDouble());
            Problem = null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Problem = "مش قادر أوصل لخدمة الطقس دلوقتي. هجرّب تاني لوحدي.";
            if (city == asked) again = DateTime.Now.AddMinutes(5);
        }
    }

    /// <summary>The weather codes of the World Meteorological Organization.</summary>
    static Sky Read(int code, bool day, double wind) => code switch
    {
        >= 95 => Sky.Storm,
        >= 71 and <= 77 or 85 or 86 => Sky.Snow,
        >= 51 => Sky.Rain,
        _ when wind >= 35 => Sky.Wind,
        _ => day ? Sky.Sun : Sky.Night,
    };
}
