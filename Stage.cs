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
/// One screen's share of the stage: a see-through strip as wide as the screen, with an island to stand on.
/// The main island has its own window and only lies over the strip. Empty parts of the strip let clicks through.
/// </summary>
public class Spot
{
    const double Up = 230, Down = 290;
    /// <summary>Least room above a platform, so that an animal, its hat and its name always fit.</summary>
    public const double MinHeadroom = 84;
    /// <summary>A giraffe needs more.</summary>
    public static double HeadroomFor(WidgetConfig w) => w.Pets.Any(p => p.Species == Species.Giraffe) ? Animal.Solid ? 119 : 104
        : !Animal.Solid ? MinHeadroom : w.Pets.Any(p => p.Species == Species.Rabbit) ? 105 : 101;

    public readonly string Name;
    /// <summary>In real units, like the places that are saved.</summary>
    public readonly Rect Screen;
    /// <summary>How big the island is, with everything that lives around it.</summary>
    public double Scale { get; private set; } = 1;
    // From here on everything is measured as if the island had its normal size: the strip is drawn bigger or smaller as a whole.
    public Size Area => new(Screen.Width / Scale, Screen.Height / Scale);
    /// <summary>Where this screen starts when all screens are laid side by side.</summary>
    public double Offset;
    public readonly IslandView Island;
    public readonly bool Home;
    public readonly Canvas Homes = new(), Behind = new(), Front = new();
    public readonly Weather Weather;
    public double Middle, Headroom;
    internal readonly Canvas Root = new() { FlowDirection = FlowDirection.LeftToRight };
    readonly Window window;
    readonly MatrixTransform zoom = new();
    /// <summary>While the size is being changed by hand: where the island was. It goes back there when it is made small again.</summary>
    (double Middle, double Top)? before;
    /// <summary>From the top of the window to the ground, in real units.</summary>
    double up;

    public Spot(Window owner, Screens.Info screen, IslandView island, bool home)
    {
        (Name, Screen, Island, Home) = (screen.Name, screen.Area, island, home);
        Homes.RenderTransform = Behind.RenderTransform = Front.RenderTransform = zoom;
        Root.Children.Add(Homes);
        Root.Children.Add(Behind);
        if (!Home)
        {
            Root.Children.Add(island);
            island.SizeChanged += (_, _) => PlaceIsland();
            island.Dragged += Drag;
        }
        Root.Children.Add(Front);
        window = new Window
        {
            Owner = owner, Title = "Animal stage", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Focusable = false,
            Left = Screen.Left, Width = Screen.Width, Content = Root, FontFamily = new FontFamily("Segoe UI"),
        };
        window.SourceInitialized += (_, _) => WindowStyles.Add(window, WindowStyles.ToolWindow | WindowStyles.NoActivate);
        Weather = new Weather(owner, this);
        Fit();
    }

    /// <summary>Take the size that was chosen for the island.</summary>
    void Fit()
    {
        Scale = Island.Config.Zoom;
        // Room for the biggest size while it is being changed, so that the window itself stays still.
        double room = before is null ? Scale : WidgetConfig.MostZoom;
        up = Up * room;
        zoom.Matrix = new Matrix(Scale, 0, 0, Scale, 0, up - Up * Scale);
        // Things on a platform rise from behind it, so that layer ends at the ground.
        Homes.Clip = Behind.Clip = new RectangleGeometry(new Rect(0, 0, Area.Width, Up));
        if (window.Height != (Up + Down) * room) window.Height = (Up + Down) * room;
    }

    /// <param name="busy">The user is still changing the size.</param>
    public void Rescale(bool busy)
    {
        var at = before ?? (RealMiddle, RealTop);
        before = busy ? at : null;
        Fit();
        Put(at.Middle, at.Top);
    }

    public double RealMiddle => Middle * Scale;
    public double RealTop => Headroom * Scale;

    void Drag()
    {
        var from = Mouse.GetPosition(Root);
        double middle = RealMiddle;
        void Follow(object s, MouseEventArgs e)
        {
            var move = e.GetPosition(Root) - from;
            Put(middle + move.X, RealTop + move.Y); // the strip itself moves up and down
        }
        void Drop(object s, MouseEventArgs e)
        {
            Island.MouseMove -= Follow;
            Island.LostMouseCapture -= Drop;
            Island.MouseLeftButtonUp -= Drop;
            Island.ReleaseMouseCapture();
            Moved?.Invoke();
        }
        if (!Island.CaptureMouse()) return;
        Island.MouseMove += Follow;
        Island.LostMouseCapture += Drop;
        Island.MouseLeftButtonUp += Drop;
    }

    /// <summary>The user finished dragging this platform.</summary>
    public event Action? Moved;

    public double Width => Island.PillWidth / Scale;
    /// <summary>From the end of a platform to where an animal can stand.</summary>
    public const double Margin = 26;
    public double Reach => Math.Max(10, Width / 2 - Margin);
    /// <summary>Lowest height, below the ground, that is still on the screen and on the stage.</summary>
    public double Floor => -Math.Min(170, Area.Height - Headroom - 30);

    public void Show() { Weather.Show(); window.Show(); }
    public void Close() { Weather.Close(); window.Close(); }

    /// <summary>In real units, from the left and the top of the screen.</summary>
    public void Put(double middle, double headroom)
    {
        (middle, headroom) = (middle / Scale, headroom / Scale);
        Middle = Math.Clamp(middle, Width / 2, Math.Max(Width / 2, Area.Width - Width / 2));
        Headroom = Home ? headroom : Math.Clamp(headroom, HeadroomFor(Island.Config), Math.Max(HeadroomFor(Island.Config), Area.Height - 72));
        double top = Screen.Top + RealTop - up;
        if (window.Top != top) window.Top = top;
        // Never spill onto a screen above or below this one.
        double hidden = Math.Max(0, up - RealTop);
        Root.Clip = new RectangleGeometry(new Rect(0, hidden, Screen.Width, Math.Max(0, Math.Min(window.Height, up - RealTop + Screen.Height) - hidden)));
        PlaceIsland();
        Weather.Follow();
    }

    void PlaceIsland()
    {
        if (Home) return;
        Canvas.SetLeft(Island, RealMiddle - Island.PillWidth / 2);
        Canvas.SetTop(Island, up);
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
        // See-through windows that are drawn by the graphics card take hundreds of megabytes. These are small, so the processor is enough.
        if (HwndSource.FromHwnd(handle)?.CompositionTarget is { } target) target.RenderMode = RenderMode.SoftwareOnly;
    }
}

/// <summary>All the screens as one row, the animals that live there, and the clock that moves them.</summary>
public partial class World
{
    class Particle { public required UIElement Art; public required Spot At; public double X, Y, Vx, Vy, Pull, Life, Age, Low; public bool Said; }
    record Plan(string Name, Pet[] Cast, bool Trip, Func<Act> Make);

    public readonly List<Spot> Spots = [];
    /// <summary>A single animal and several platforms: it travels between them.</summary>
    public readonly bool Roaming;
    public double Clock, Dt;
    readonly List<Pet> pets = [];
    readonly List<Actor> actors = [];
    readonly List<Particle> particles = [];
    readonly Config config;
    readonly Action? traded;
    readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    readonly List<Act> acts = [];
    readonly List<Plan> plans = [];
    readonly Dictionary<Spot, double> nextGroup = [];
    readonly Dictionary<Spot, (Mood Mood, string? Notice)> feelings = [];
    double nextTrip = 40;
    DateTime last = DateTime.UtcNow;
    bool away, resting, closed, resizing;

    /// <param name="main">The island that lies on the main window, whose top middle is at <paramref name="island"/>.</param>
    /// <param name="others">Makes the islands of the other screens.</param>
    /// <param name="traded">Two animals traded places, so the choices changed.</param>
    public World(Window owner, Config config, State state, IslandView main, Point island, Func<WidgetConfig, IslandView> others, Action save, Action? traded = null)
    {
        (this.config, this.traded) = (config, traded);
        Animal.Solid = config.Solid;
        var screens = Screens.All();
        int home = Screens.Nearest(screens, island);
        var widgets = config.For(screens.Count);

        for (int i = 0, other = 1; i < screens.Count; i++)
        {
            var widget = i == home ? widgets[0] : widgets[other++];
            if (!widget.Shown) continue;
            var spot = new Spot(owner, screens[i], i == home ? main : others(widget), i == home);
            Spots.Add(spot);
            spot.Weather.Mode = widget.Sky;
            spot.Island.Felt += (mood, text) => Feel(spot, mood, text);
            feelings[spot] = (Mood.Normal, null);
            nextGroup[spot] = 12 + Random.Shared.NextDouble() * 10;
            if (spot.Home) continue;
            var saved = state.Platforms.GetValueOrDefault(spot.Name);
            spot.Put(saved?.Middle ?? spot.Screen.Width / 2, saved?.Top ?? 90);
            spot.Moved += () => { state.Platforms[spot.Name] = new Platform(spot.RealMiddle, spot.RealTop); save(); };
        }
        LineUp();
        MoveIsland(island);

        if (config.ShowPets)
        {
            var living = Spots.Select(s => (Spot: s, s.Island.Config.Pets)).ToList();
            Roaming = living.Sum(l => l.Pets.Count) == 1 && Spots.Count > 1;
            foreach (var (spot, mates) in living)
                for (int i = 0; i < mates.Count; i++)
                {
                    string name = string.IsNullOrWhiteSpace(mates[i].Name) ? WidgetConfig.NameFor(pets.Count) : mates[i].Name.Trim();
                    int coat = mates[i].Coat ??= spot.Island.Config.Id - 1 + i;
                    pets.Add(new Pet(this, new Animal(mates[i].Species, coat, name) { At = spot }, mates[i], spot, i, mates.Count));
                }
            foreach (var p in pets) p.Animal.X = p.Lane;
        }

        timer.Tick += (_, _) => Step();
        foreach (var spot in Spots) { spot.Show(); Feel(spot, spot.Island.Mood, spot.Island.Notice); }
        Wake();
    }

    /// <summary>What the animals of one island can be asked to do.</summary>
    public List<(string Name, Action Play)> SceneMenu(int island)
    {
        var menu = new List<(string, Action)>();
        if (Spots.FirstOrDefault(s => s.Island.Id == island) is not { } spot || Living(spot) is not { Length: > 0 } mates) return menu;
        var star = mates[0];
        foreach (var (name, play) in star.Scenes)
            menu.Add((name, mates.Length == 1 ? () => { Interrupt(mates); star.Play(play); } : () => Begin(new Plan(name, mates, false, () => new Group(this, mates, g => g.Star(play))))));
        foreach (var piece in Group.Pieces.Where(p => p.Fits(mates))) menu.Add((piece.Name, () => Begin(Together(spot, piece))));
        foreach (var piece in Trips) menu.Add((piece.Name, () => { if (Cast(piece, spot) is { } plan) Begin(plan); }));
        return menu;
    }

    /// <summary>The animals of the main island show their weapons until the program closes.</summary>
    public void ShowArms(Weapon weapon, Finish finish)
    {
        if (Living(Home) is { Length: > 0 } mates) Begin(new Plan("", mates, false, () => new Group(this, mates, g => g.Arms(weapon, finish))));
    }

    /// <summary>For each animal of one island, everybody it can trade places with.</summary>
    public List<(string Name, List<(string Name, Action Play)> With)> TradeMenu(int island) =>
        [.. pets.Where(p => p.Home.Island.Id == island && pets.Count > 1).Select(p => (p.Animal.Name, pets.Where(o => o != p)
            .OrderBy(o => o.Home != p.Home).Select(o => (o.Animal.Name, (Action)(() => AskTrade(p, o)))).ToList()))];

    void AskTrade(Pet a, Pet b)
    {
        Pet[] cast = [a, b, .. pets.Where(p => p != a && p != b && (p.Home == a.Home || p.Home == b.Home))];
        Begin(a.Home == b.Home
            ? new Plan(Group.Moving, cast, false, () => new Group(this, cast, g => g.Move(a, b)))
            : new Plan(Duet.Moving, cast, true, () => new Duet(this, cast, true, Duet.Pieces.First(p => p.Name == Duet.Moving))));
    }

    /// <summary>Each gets the other's place. Their homes and ground move with them.</summary>
    public void Trade(Pet a, Pet b)
    {
        List<PetConfig> one = a.Home.Island.Config.Pets, two = b.Home.Island.Config.Pets;
        int i = one.IndexOf(a.Choice), j = two.IndexOf(b.Choice);
        if (i < 0 || j < 0) return; // the choices changed meanwhile, and the world is about to be made again
        (one[i], two[j]) = (b.Choice, a.Choice);
        Pet.Exchange(a, b);
        CallOff(); // a war that is planned counts on them where they were
        a.House.Raise = b.House.Raise = 0;
        foreach (var spot in new[] { a.Home, b.Home })
        {
            spot.Island.Lay();
            if (!spot.Home) spot.Put(spot.RealMiddle, spot.RealTop); // a giraffe needs more sky
        }
        traded?.Invoke();
    }

    /// <summary>Colours, sizes and weather that changed while the animals stay.</summary>
    /// <param name="resizing">The island whose size the user is changing now.</param>
    public void Restyle(int? resizing = null)
    {
        // Whoever is between two screens has measured a way that is about to change.
        if (Spots.Any(s => s.Scale != s.Island.Config.Zoom))
        {
            plans.RemoveAll(plan => plan.Trip);
            foreach (var act in acts.Where(a => a.Trip).ToList()) End(act);
        }
        this.resizing = resizing is not null;
        foreach (var spot in Spots)
        {
            spot.Island.Restyle();
            spot.Rescale(spot.Island.Id == resizing);
            spot.Weather.Mode = spot.Island.Config.Sky;
        }
        LineUp();
        Wake();
    }

    /// <summary>Lay the screens side by side. A big island makes its screen shorter for those who live there.</summary>
    void LineUp()
    {
        double offset = 0;
        foreach (var spot in Spots) { spot.Offset = offset; offset += spot.Area.Width; }
    }

    public Spot Home => Spots.Single(s => s.Home);
    public IEnumerable<int> Islands => Spots.Select(s => s.Island.Id);
    public IEnumerable<IslandView> Views => Spots.Select(s => s.Island);
    Pet[] Living(Spot spot) => pets.Where(p => p.Home == spot).ToArray();

    /// <summary>The main island was dragged. False when it is now on another screen and the world must be rebuilt.</summary>
    public bool MoveIsland(Point top)
    {
        var screens = Screens.All();
        if (screens[Screens.Nearest(screens, top)].Name != Home.Name) return false;
        Home.Put(top.X - Home.Screen.Left, top.Y - Home.Screen.Top);
        return true;
    }

    public void Close()
    {
        closed = true;
        timer.Stop();
        foreach (var spot in Spots) spot.Close();
    }

    /// <summary>The animals around one island react to it. With a text, one of them holds it up.</summary>
    void Feel(Spot spot, Mood mood, string? notice)
    {
        if (feelings[spot] == (mood, notice)) return;
        feelings[spot] = (mood, notice);
        var living = Living(spot);
        if (mood != Mood.Normal) plans.RemoveAll(plan => plan.Cast.Any(living.Contains));
        // Animals in a shared scene finish it first: cut short, a visitor would vanish halfway and be back home.
        foreach (var p in living) if (!Busy(p)) Tell(p);
    }

    void Tell(Pet p) => p.Feel(feelings[p.Home].Mood, p.Index == 0 ? feelings[p.Home].Notice : null);

    /// <summary>Nobody at the computer: the animals sleep and the animation stops completely, once the shared scenes are over.</summary>
    public bool Away { set { away = value; RestOrWake(); } }

    void RestOrWake()
    {
        bool rest = away && acts.Count == 0;
        if (away) plans.Clear();
        if (resting == rest) return;
        resting = rest;
        foreach (var p in pets) if (!Busy(p)) p.Rest(rest);
        Wake();
    }

    void Wake()
    {
        last = DateTime.UtcNow;
        timer.IsEnabled = !closed && !resting && SystemParameters.ClientAreaAnimation && (pets.Count > 0 || Spots.Any(s => s.Weather.Mode != SkyMode.Off));
        if (!timer.IsEnabled) foreach (var p in pets) p.House.Raise = 1;
        Place();
    }

    void Step()
    {
        var now = DateTime.UtcNow;
        Dt = Math.Min(0.15, (now - last).TotalSeconds);
        last = now;
        Advance();
    }

    void Advance()
    {
        Clock += Dt;
        foreach (var a in actors) { a.Moving = false; a.Fall(Dt); }

        foreach (var p in pets) if (!Busy(p)) p.Step(plans.Any(plan => plan.Cast.Contains(p)));
        foreach (var act in acts.ToList()) if (!act.Advance()) End(act, played: act is not War { Truced: true });
        foreach (var plan in plans.ToList()) if (plan.Cast.All(p => p.Waiting && !Busy(p))) Begin(plan);
        if (!away) Schedule();

        foreach (var spot in Spots) spot.Weather.Step(Clock, Dt);
        bool calm = acts.Count == 0 && particles.Count == 0 && pets.All(p => p.Calm);
        timer.Interval = TimeSpan.FromMilliseconds(!calm ? 33 : Spots.Any(s => s.Weather.Falling) ? 50 : 120);
        MoveParticles();
        Place();
    }

    // ---- Shared scenes: on one platform, or across the screens ----

    public bool Busy(Pet p) => acts.Any(a => a.Has(p));
    bool Taken(Pet p) => Busy(p) || plans.Any(plan => plan.Cast.Contains(p));

    void Schedule()
    {
        if (Clock > nextTrip && !resizing && !plans.Any(p => p.Trip) && !acts.Any(a => a.Trip))
        {
            nextTrip = Clock + 5; // try again soon if they are busy now
            var trips = Trips.Where(t => config.Trades || t.Name != Duet.Moving).ToList();
            // Everybody likes a visit best.
            var piece = Random.Shared.Next(100) < 40 && trips.Find(t => t.Name == Duet.VisitName) is { } visit ? visit : trips.Count > 0 ? Pick(trips) : null;
            if (piece is not null && Cast(piece, null) is { } plan && plan.Cast.All(p => !Taken(p) && feelings[p.Home].Mood == Mood.Normal)) plans.Add(plan);
        }
        foreach (var spot in Spots)
        {
            if (Clock < nextGroup[spot]) continue;
            nextGroup[spot] = Clock + 4;
            var mates = Living(spot);
            if (mates.Length < 2 || feelings[spot].Mood != Mood.Normal || mates.Any(Taken)) continue;
            plans.Add(Together(spot, Pick(Group.Pieces.Where(p => p.Fits(mates) && (config.Trades || p.Name != Group.Moving)).SelectMany(p => Enumerable.Repeat(p, p.Weight)).ToList())));
        }
    }

    Plan Together(Spot spot, Group.Piece piece)
    {
        var mates = Living(spot);
        return new Plan(piece.Name, mates, false, () => new Group(this, mates, piece.Play));
    }

    List<Duet.Piece> Trips
    {
        get
        {
            if (pets.Count == 0) return [];
            bool neighbours = Spots.Count(s => Living(s).Length > 0) > 1;
            return [.. Duet.Pieces.Where(p => p.ForTwo ? neighbours : !neighbours || p.Name != Duet.Tour)];
        }
    }

    static T Pick<T>(IReadOnlyList<T> list) => list[Random.Shared.Next(list.Count)];

    /// <summary>One animal from each of two neighbouring platforms, then everyone else who lives there.</summary>
    Plan? Cast(Duet.Piece piece, Spot? wanted)
    {
        var row = Spots.Where(s => Living(s).Length > 0).ToList();
        if (row.Count == 0) return null;
        Pet[] cast;
        int pair = 0;
        if (row.Count == 1)
        {
            var star = Pick(Living(row[0]));
            cast = [star, .. Living(row[0]).Where(p => p != star)];
        }
        else
        {
            var starts = Enumerable.Range(0, row.Count - 1).Where(n => wanted is null || row[n] == wanted || row[n + 1] == wanted).ToList();
            if (starts.Count == 0) return null;
            int i = Pick(starts);
            var (from, to) = wanted is not null ? wanted == row[i] ? (row[i], row[i + 1]) : (row[i + 1], row[i])
                : Random.Shared.Next(2) == 0 ? (row[i], row[i + 1]) : (row[i + 1], row[i]);
            Pet a = Pick(Living(from)), b = Pick(Living(to));
            cast = [a, b, .. Living(from).Concat(Living(to)).Where(p => p != a && p != b)];
            pair = 1;
        }
        return new Plan(piece.Name, cast, true, () => new Duet(this, cast, pair == 1, piece));
    }

    void Begin(Plan plan)
    {
        plans.RemoveAll(p => p.Cast.Any(plan.Cast.Contains));
        Interrupt(plan.Cast);
        foreach (var p in plan.Cast)
        {
            if (p.Animal.Free) p.Settle(goHome: true); // it was in the air on its own
            p.ClearStage();
        }
        var act = plan.Make();
        acts.Add(act);
        act.Start();
        if (resting) RestOrWake();
    }

    void Interrupt(Pet[] who)
    {
        foreach (var act in acts.Where(a => who.Any(a.Has)).ToList()) End(act);
    }

    void End(Act act, bool played = false)
    {
        acts.Remove(act);
        if (act.Trip) nextTrip = Clock + 35 + Random.Shared.NextDouble() * 40;
        else nextGroup[act.Cast[0].Home] = Clock + 15 + Random.Shared.NextDouble() * 20;
        act.ClearStage();
        // Then hear what happened meanwhile.
        foreach (var p in act.Cast) { p.Settle(); Tell(p); }
        RestOrWake();
        if (OfWar(act)) Ended?.Invoke(act, played);
    }

    // ---- Places. "Row" x runs across all screens as if they stood side by side. ----

    public double Row(Spot at, double x) => at.Offset + at.Middle + x;
    public double Row(Actor a) => Row(a.At, a.X);
    public Spot SpotAt(double row) => Spots.LastOrDefault(s => row >= s.Offset) ?? Spots[0];

    /// <summary>All screens side by side.</summary>
    public double Whole => Spots[^1].Offset + Spots[^1].Area.Width;
    /// <summary>The screens as a ring: what leaves the last one comes in at the first.</summary>
    public double Wrap(double row) => row - Math.Floor(row / Whole) * Whole;
    /// <summary>How many screens it is from one to the other on a ring.</summary>
    public int Apart(Spot a, Spot b)
    {
        int k = Math.Abs(Spots.IndexOf(a) - Spots.IndexOf(b));
        return Math.Min(k, Spots.Count - k);
    }
    /// <summary>The same place on a ring, as seen from there: before the first screen or after the last one when fewer screens lie between that way.</summary>
    public double Nearest(double from, double row)
    {
        double whole = Whole;
        // Outside already: such a way round was chosen before, or it is a miss that leaves the last screen.
        if (Spots.Count < 3 || row < 0 || row >= whole) return row;
        double turn = Math.Floor(from / whole) * whole;
        int i = Spots.IndexOf(SpotAt(from - turn)), j = Spots.IndexOf(SpotAt(row)), k = Math.Abs(i - j);
        return turn + (Spots.Count - k < k ? row + (j > i ? -whole : whole) : row);
    }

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
        foreach (var p in pets)
        {
            var house = p.House;
            if (house.Art.Parent != p.Home.Homes)
            {
                (house.Art.Parent as Canvas)?.Children.Remove(house.Art);
                p.Home.Homes.Children.Add(house.Art);
            }
            // Out of the ground, a little too far, and back.
            if (house.Raise < 1) house.Raise = Math.Min(1, house.Raise + Dt * 1.3);
            double up = 1 + 2.7 * Math.Pow(house.Raise - 1, 3) + 1.7 * Math.Pow(house.Raise - 1, 2);
            p.Home.Set(house.Art, p.Door - Dwelling.Wide / 2, Dwelling.Tall * up);
        }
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

    /// <summary>Words over a head. They cover no other words, no sign and no helicopter as long as there is room higher up or beside it.</summary>
    public void Speak(Spot at, TextBlock words, double x, double y, double vx, double vy, double life)
    {
        words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = words.DesiredSize;
        y = Math.Min(y, at.Headroom);
        Rect[] taken = [.. particles.Where(p => p.At == at && p.Said).Select(p => new Rect(p.X, Math.Min(p.Y, at.Headroom) - p.Art.DesiredSize.Height, p.Art.DesiredSize.Width, p.Art.DesiredSize.Height)),
            .. Signs(at).Select(s => s.Place), .. actors.OfType<Copter>().Where(c => c.At == at).Select(c => new Rect(c.X - c.W / 2 * c.Size, c.Y, c.W * c.Size, c.H * c.Size))];
        // The free place that is nearest to the head.
        double nearest = double.PositiveInfinity, x0 = x, y0 = y;
        foreach (double aside in (double[])[0, 30, -30, 60, -60, 90, -90])
        {
            var place = new Rect(x0 + aside, y0 - size.Height, size.Width, size.Height);
            if (place.Left < -at.Middle || place.Right > at.Area.Width - at.Middle || Above(place, taken, at.Headroom, vy * life) is not { } free) continue;
            double far = Math.Abs(aside) + free - place.Y;
            if (far < nearest) (nearest, x, y) = (far, place.X, free + size.Height);
        }
        int before = particles.Count;
        Emit(at, words, x, y, vx, vy, life, 0);
        if (particles.Count > before) particles[^1].Said = true;
    }

    /// <summary>The signs on a platform that can be seen now.</summary>
    public IEnumerable<Sign> Signs(Spot at) => actors.OfType<Sign>().Where(s => s.At == at && s.Art.Opacity > 0);

    /// <summary>The lowest free height from here up, for something that may rise a little more. Null when the screen ends before.</summary>
    public static double? Above(Rect place, IReadOnlyCollection<Rect> taken, double top, double rise = 0)
    {
        while (true)
        {
            double y = place.Y;
            foreach (var r in taken)
                if (place.Left < r.Right && r.Left < place.Right && y < r.Bottom && r.Top < y + place.Height + rise) y = r.Bottom + 1;
            if (y + place.Height > top + 0.01) return null;
            if (y == place.Y) return y;
            place.Y = y;
        }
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
