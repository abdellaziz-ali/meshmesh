using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AttendanceIsland;

public enum Mood { Normal, Alert, Party }

/// <summary>The connected screens, left to right, in the same units as Window.Left and Window.Top.</summary>
public static class Screens
{
    public record Info(string Name, Rect Area, Rect Full);

    public static List<Info> All()
    {
        double scale = GetDpiForSystem() / 96.0;
        var found = new List<Info>();
        EnumDisplayMonitors(0, 0, (nint monitor, nint _, ref Edges _, nint _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info))
                found.Add(new Info(info.Name, info.Work.ToRect(scale), info.Full.ToRect(scale)));
            return true;
        }, 0);
        return [.. found.OrderBy(s => s.Area.Left).ThenBy(s => s.Area.Top)];
    }

    /// <summary>What a screen shows now, in its real pixels. Null if Windows does not allow it.</summary>
    public static BitmapSource? Photo(string name)
    {
        const int copyWithLayers = 0x40CC0020;
        nint before = SetThreadDpiAwarenessContext(-4); // per monitor: real pixels, also on a scaled screen
        nint screen = GetDC(0), memory = CreateCompatibleDC(screen), bitmap = 0;
        try
        {
            Edges at = default;
            EnumDisplayMonitors(0, 0, (nint monitor, nint _, ref Edges _, nint _) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info) && info.Name == name) at = info.Full;
                return true;
            }, 0);
            int width = at.Right - at.Left, height = at.Bottom - at.Top;
            bitmap = CreateCompatibleBitmap(screen, width, height);
            if (width == 0 || bitmap == 0) return null;
            nint old = SelectObject(memory, bitmap);
            bool copied = BitBlt(memory, 0, 0, width, height, screen, at.Left, at.Top, copyWithLayers);
            SelectObject(memory, old);
            if (!copied) return null;
            var photo = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            photo.Freeze();
            return photo;
        }
        finally
        {
            if (bitmap != 0) DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(0, screen);
            SetThreadDpiAwarenessContext(before);
        }
    }

    [DllImport("user32.dll")] static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleBitmap(nint dc, int width, int height);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint item);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, int how);

    /// <summary>Index of the screen that holds this point, or the closest one.</summary>
    public static int Nearest(List<Info> all, Point p) => all.IndexOf(all.MinBy(s =>
        Math.Pow(p.X - Math.Clamp(p.X, s.Area.Left, s.Area.Right), 2) + Math.Pow(p.Y - Math.Clamp(p.Y, s.Area.Top, s.Area.Bottom), 2))!);

    delegate bool MonitorFound(nint monitor, nint hdc, ref Edges area, nint data);
    [StructLayout(LayoutKind.Sequential)] struct Edges
    {
        public int Left, Top, Right, Bottom;
        public readonly Rect ToRect(double scale) => new(Left / scale, Top / scale, (Right - Left) / scale, (Bottom - Top) / scale);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorInfo
    {
        public int Size;
        public Edges Full, Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorFound found, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
}

/// <summary>
/// One screen's share of the stage: a see-through strip as wide as the screen, with a platform to stand on.
/// On the home screen the platform is the island itself. Empty parts of the strip let clicks through.
/// </summary>
public class Spot
{
    const double Up = 230, Down = 200, PlatformWidth = 210;
    /// <summary>Least room above a platform, so that an animal, its hat and its name always fit.</summary>
    public const double MinHeadroom = 84;

    public readonly string Name;
    public readonly Rect Area;
    public readonly double Offset;
    public readonly Canvas Behind = new(), Front = new();
    public double Middle, Headroom;
    readonly Func<double>? islandWidth;
    readonly Canvas root = new() { FlowDirection = FlowDirection.LeftToRight };
    readonly Window window;
    readonly Border? platform;
    readonly TextBlock label = new() { Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    /// <param name="offset">Where this screen starts when all screens are laid side by side.</param>
    /// <param name="islandWidth">Set on the home screen only.</param>
    public Spot(Window owner, Screens.Info screen, double offset, Func<double>? islandWidth)
    {
        (Name, Area, Offset, this.islandWidth) = (screen.Name, screen.Area, offset, islandWidth);
        // Things on a platform rise from behind it, so that layer ends at the ground.
        Behind.Clip = new RectangleGeometry(new Rect(0, 0, Area.Width, Up));
        root.Children.Add(Behind);
        if (islandWidth is null)
        {
            platform = new Border
            {
                Width = PlatformWidth, Height = 26, CornerRadius = new CornerRadius(13), Background = Brushes.Black,
                BorderBrush = Draw.Paint("#333333"), BorderThickness = new Thickness(1), Child = label, Cursor = Cursors.SizeAll,
            };
            root.Children.Add(platform);
            Point grip = default;
            platform.MouseLeftButtonDown += (_, e) => { grip = e.GetPosition(platform); platform.CaptureMouse(); };
            platform.MouseLeftButtonUp += (_, _) => { platform.ReleaseMouseCapture(); Moved?.Invoke(); };
            platform.MouseMove += (_, e) =>
            {
                if (!platform.IsMouseCaptured) return;
                var move = e.GetPosition(platform) - grip;
                Put(Middle + move.X, Headroom + move.Y);
            };
        }
        root.Children.Add(Front);
        window = new Window
        {
            Owner = owner, Title = "Animal stage", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Focusable = false,
            Left = Area.Left, Width = Area.Width, Height = Up + Down, Content = root, FontFamily = new FontFamily("Segoe UI"),
        };
        window.SourceInitialized += (_, _) => WindowStyles.Add(window, WindowStyles.ToolWindow | WindowStyles.NoActivate);
    }

    /// <summary>The user finished dragging this platform.</summary>
    public event Action? Moved;

    public bool Home => platform is null;
    public double Width => islandWidth?.Invoke() ?? PlatformWidth;
    public double Reach => Math.Max(10, Width / 2 - 26);
    /// <summary>Lowest height, below the ground, that is still on the screen and on the stage.</summary>
    public double Floor => -Math.Min(Down - 30, Area.Height - Headroom - 30);
    public string Label { set => label.Text = value; }

    public void Show() => window.Show();
    public void Close() => window.Close();

    public void Put(double middle, double headroom)
    {
        Middle = Math.Clamp(middle, Width / 2, Math.Max(Width / 2, Area.Width - Width / 2));
        Headroom = Home ? headroom : Math.Clamp(headroom, MinHeadroom, Math.Max(MinHeadroom, Area.Height - 40));
        double top = Area.Top + Headroom - Up;
        if (window.Top != top) window.Top = top;
        // Never spill onto a screen above or below this one.
        double hidden = Math.Max(0, Up - Headroom);
        root.Clip = new RectangleGeometry(new Rect(0, hidden, Area.Width, Math.Max(0, Math.Min(Up + Down, Up - Headroom + Area.Height) - hidden)));
        if (platform is not null) Set(platform, -PlatformWidth / 2, 0);
    }

    /// <summary>Place art with x measured from the platform's middle and y from the ground up.</summary>
    public void Set(UIElement art, double x, double y)
    {
        Canvas.SetLeft(art, Middle + x);
        Canvas.SetTop(art, Up - y);
    }
}

public static class WindowStyles
{
    public const int ToolWindow = 0x80, NoActivate = 0x08000000, ClickThrough = 0x20;
    [DllImport("user32.dll")] static extern int GetWindowLong(nint window, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint window, int index, int value);

    public static void Add(Window window, int styles)
    {
        const int exStyle = -20;
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowLong(handle, exStyle, GetWindowLong(handle, exStyle) | styles);
    }
}

/// <summary>All the screens as one row, the animals that live there, and the clock that moves them.</summary>
public class World
{
    class Particle { public required UIElement Art; public required Spot At; public double X, Y, Vx, Vy, Pull, Life, Age, Low; }

    public readonly List<Spot> Spots = [];
    public readonly bool Roaming;
    public double Clock, Dt;
    readonly List<Pet> pets = [];
    readonly List<Actor> actors = [];
    readonly List<Particle> particles = [];
    readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    readonly List<(string Name, Action Play)> menu = [];
    Duet? duet;
    (Duet.Piece Piece, Pet A, Pet? B)? planned;
    double nextDuet = 40;
    DateTime last = DateTime.UtcNow;
    Mood mood;
    string? notice;
    bool away, resting, closed;

    public World(Window owner, State state, Func<double> islandWidth, Point island, Action save)
    {
        var screens = Screens.All();
        int home = Screens.Nearest(screens, island);
        if (state.Screens == ScreenMode.One) { screens = [screens[home]]; home = 0; }
        Roaming = state.Screens == ScreenMode.Roam && screens.Count > 1;

        double offset = 0;
        for (int i = 0; i < screens.Count; i++)
        {
            var spot = new Spot(owner, screens[i], offset, i == home ? islandWidth : null);
            offset += spot.Area.Width;
            Spots.Add(spot);
            if (spot.Home) continue;
            var saved = state.Platforms.GetValueOrDefault(spot.Name);
            spot.Put(saved?.Middle ?? spot.Area.Width / 2, saved?.Top ?? 90);
            spot.Moved += () => { state.Platforms[spot.Name] = new Platform(spot.Middle, spot.Headroom); save(); };
        }
        MoveIsland(island);

        // The first animal lives on the island.
        foreach (var spot in Spots.OrderByDescending(s => s.Home))
        {
            if (!spot.Home && state.Screens != ScreenMode.Each) continue;
            int i = pets.Count;
            var pet = new Pet(this, new Animal(state.AnimalOf(i), i, state.NameOf(i)) { At = spot }, spot, hasNeighbours: state.Screens == ScreenMode.Each && Spots.Count > 1);
            spot.Label = pet.Animal.Name;
            pets.Add(pet);
        }

        foreach (var (name, play) in pets[0].Scenes) menu.Add((name, () => { StopDuet(pets[0]); pets[0].Play(play); }));
        foreach (var piece in Pieces) menu.Add((piece.Name, () => { StopDuet(); Perform(Cast(piece)); }));

        timer.Tick += (_, _) => Step();
        foreach (var spot in Spots) spot.Show();
        Wake();
    }

    public IReadOnlyList<string> SceneNames => [.. menu.Select(m => m.Name)];
    public void Play(int scene) => menu[scene % menu.Count].Play();
    public Spot Home => Spots.Single(s => s.Home);

    /// <summary>The island was dragged. False when it is now on another screen and the world must be rebuilt.</summary>
    public bool MoveIsland(Point top)
    {
        var screens = Screens.All();
        if (screens[Screens.Nearest(screens, top)].Name != Home.Name) return false;
        Home.Put(top.X - Home.Area.Left, top.Y - Home.Area.Top);
        return true;
    }

    public void Close()
    {
        closed = true;
        timer.Stop();
        foreach (var spot in Spots) spot.Close();
    }

    /// <summary>With a text, the animals on every screen hold it up; without one, only the island's animal reacts.</summary>
    public void Feel(Mood next, string? text)
    {
        if (mood == next && notice == text) return;
        bool all = text is not null || notice is not null;
        (mood, notice) = (next, text);
        if (mood != Mood.Normal) planned = null;
        // Animals in a shared scene finish it first: cut short, a visitor would vanish halfway and be back home.
        foreach (var p in all ? pets : pets.Take(1)) if (duet?.Has(p) != true) p.Feel(mood, text);
    }

    /// <summary>Nobody at the computer: the animals sleep and the animation stops completely, once a shared scene is over.</summary>
    public bool Away { set { away = value; RestOrWake(); } }

    void RestOrWake()
    {
        bool rest = away && duet is null;
        if (resting == rest) return;
        resting = rest;
        if (rest) planned = null;
        foreach (var p in pets) if (duet?.Has(p) != true) p.Rest(rest);
        Wake();
    }

    void Wake()
    {
        last = DateTime.UtcNow;
        timer.IsEnabled = !closed && !resting && SystemParameters.ClientAreaAnimation;
        Place();
    }

    void Step()
    {
        var now = DateTime.UtcNow;
        Dt = Math.Min(0.15, (now - last).TotalSeconds);
        last = now;
        Clock += Dt;
        foreach (var a in actors) { a.Moving = false; a.Fall(Dt); }

        foreach (var p in pets) if (duet?.Has(p) != true) p.Step(planned is { } plan && (plan.A == p || plan.B == p));
        if (duet is not null && !duet.Advance()) StopDuet();
        if (planned is { } next && next.A.Waiting && next.B?.Waiting != false) Perform(next);
        else if (planned is null && duet is null && Clock > nextDuet && mood == Mood.Normal) planned = Cast(Pick(Pieces));

        bool calm = duet is null && particles.Count == 0 && pets.All(p => p.Calm);
        timer.Interval = TimeSpan.FromMilliseconds(calm ? 120 : 33);
        MoveParticles();
        Place();
    }

    // ---- Scenes for several screens ----

    List<Duet.Piece> Pieces => [.. Duet.Pieces.Where(p => p.ForTwo ? pets.Count > 1 : p.Name != Duet.Tour || pets.Count == 1)];

    static T Pick<T>(IReadOnlyList<T> list) => list[Random.Shared.Next(list.Count)];

    (Duet.Piece, Pet, Pet?) Cast(Duet.Piece piece)
    {
        if (pets.Count == 1) return (piece, pets[0], null);
        // Two neighbours, in either order.
        var row = pets.OrderBy(p => p.Home.Offset).ToList();
        int i = Random.Shared.Next(row.Count - 1);
        return Random.Shared.Next(2) == 0 ? (piece, row[i], row[i + 1]) : (piece, row[i + 1], row[i]);
    }

    void Perform((Duet.Piece Piece, Pet A, Pet? B) next)
    {
        planned = null;
        next.A.ClearStage();
        next.B?.ClearStage();
        duet = new Duet(this, next.A, next.B);
        duet.Run(next.Piece.Play(duet));
    }

    /// <summary>End the shared scene (only if this one is in it, when given) and send everyone home.</summary>
    void StopDuet(Pet? who = null)
    {
        planned = null;
        if (duet is null || who is not null && !duet.Has(who)) return;
        var ended = duet;
        duet = null;
        nextDuet = Clock + 45 + Random.Shared.NextDouble() * 60;
        ended.ClearStage();
        foreach (var p in pets.Where(ended.Has))
        {
            p.Settle();
            // What happened meanwhile.
            if (notice is not null || p == pets[0]) p.Feel(mood, notice); else p.Feel(Mood.Normal, null);
        }
        RestOrWake();
    }

    // ---- Places. "Row" x runs across all screens as if they stood side by side. ----

    public double Row(Spot at, double x) => at.Offset + at.Middle + x;
    public double Row(Actor a) => Row(a.At, a.X);
    public Spot SpotAt(double row) => Spots.LastOrDefault(s => row >= s.Offset) ?? Spots[0];
    public void MoveTo(Actor a, double row)
    {
        a.At = SpotAt(row);
        a.X = row - a.At.Offset - a.At.Middle;
    }

    public void Add(Actor a) => actors.Add(a);
    public void Remove(Actor a)
    {
        actors.Remove(a);
        (a.Art.Parent as Canvas)?.Children.Remove(a.Art);
    }

    void Place()
    {
        foreach (var a in actors)
        {
            if (!a.Free) a.X = Math.Clamp(a.X, -a.At.Reach - 8, a.At.Reach + 8);
            var layer = a.Free ? a.At.Front : a.At.Behind;
            if (a.Art.Parent != layer)
            {
                (a.Art.Parent as Canvas)?.Children.Remove(a.Art);
                layer.Children.Add(a.Art);
            }
            a.Pose(Clock);
            a.At.Set(a.Art, a.X - a.W / 2, a.H + a.Y);
        }
    }

    public void Emit(Spot at, UIElement art, double x, double y, double vx, double vy, double life, double pull)
    {
        if (particles.Count > 90) return;
        art.IsHitTestVisible = false;
        at.Front.Children.Add(art);
        particles.Add(new Particle { At = at, Art = art, X = x, Y = y, Vx = vx, Vy = vy, Life = life, Pull = pull, Low = y < 4 ? -500 : 0 });
    }

    void MoveParticles()
    {
        foreach (var p in particles)
        {
            p.Age += Dt;
            p.Vy -= p.Pull * Dt;
            p.X += p.Vx * Dt;
            p.Y += p.Vy * Dt;
            p.Art.Opacity = Math.Clamp((p.Life - p.Age) * 3, 0, 1);
            p.At.Set(p.Art, p.X, Math.Min(p.Y, p.At.Headroom));
        }
        foreach (var p in particles.Where(p => p.Age > p.Life || p.Y < p.Low).ToList())
        {
            particles.Remove(p);
            p.At.Front.Children.Remove(p.Art);
        }
    }
}
