using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AttendanceIsland;

/// <summary>Holds the main island, keeps time for all of them, and rebuilds the world when a choice or a screen changes.</summary>
public partial class MainWindow : Window
{
    /// <summary>Room above the island inside this window.</summary>
    const double Above = 52;

    readonly Hub hub;
    readonly Updater updater;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer rebuild = new() { Interval = TimeSpan.FromMilliseconds(250) };
    World? world;
    IslandView island = null!;
    SettingsWindow? settings;
    DateTime lastTick = DateTime.Now;
    /// <summary>The animals of the main island only show their weapons: this one, in this look.</summary>
    public (Weapon Weapon, Finish Finish)? Arms;
    /// <summary>A celebration waiting for the user to be back, or to leave a full-screen program.</summary>
    string? owed;

    public MainWindow(Store store)
    {
        hub = new Hub(store);
        updater = new Updater(hub);
        Capture.Hide(hub.Config.HideFromCapture); // before the first window is made
        InitializeComponent();
        PlaceOnScreen();
        MakeIsland();
        SourceInitialized += (_, _) => WindowStyles.Add(this, WindowStyles.ToolWindow);
        Loaded += (_, _) => BuildWorld();
        LocationChanged += (_, _) => { if (world?.MoveIsland(IslandTop) == false) Later(BuildWorld); };
        SystemEvents.DisplaySettingsChanged += ScreensChanged;
        Closed += (_, _) => { SystemEvents.DisplaySettingsChanged -= ScreensChanged; rebuild.Stop(); timer.Stop(); world?.Close(); };
        hub.SaveFailed += e =>
        {
            timer.Stop();
            MessageBox.Show("مش قادر أحفظ البيانات:\n" + e.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            timer.Start();
        };
        hub.Changed += all =>
        {
            hub.SaveChoices();
            Capture.Hide(hub.Config.HideFromCapture);
            if (all) { rebuild.Stop(); rebuild.Start(); }
            else Restyle();
            Tick();
        };
        rebuild.Tick += (_, _) => { rebuild.Stop(); MakeIsland(); BuildWorld(); };
        timer.Tick += (_, _) => Tick();
        timer.Start();
        Tick();
    }

    State state => hub.State;

    void Tick()
    {
        var now = DateTime.Now;
        var idle = IdleTime();
        if (world is not null) world.Away = idle > TimeSpan.FromMinutes(3);
        if (idle < TimeSpan.FromMinutes(1) && hub.Attendance.Seen(now)) hub.Save();

        var party = hub.Config.Party;
        var shiftStart = hub.Attendance.ForgotToFinish(now) ? null : state.ActiveStart;
        owed = party.Due(shiftStart, lastTick, now) ?? owed;
        lastTick = now;
        if (party.From == CountFrom.Shift && shiftStart is null) owed = null;
        if (owed is not null && idle < TimeSpan.FromMinutes(3) && !Celebration.Unwelcome)
        {
            Celebrate(party.Blast, owed, party.Sound);
            owed = null;
        }
        updater.Tick();
        if (updater.Ready is not null && hub.Config.AutoUpdate && idle > TimeSpan.FromMinutes(3) && settings is null && !Celebration.Unwelcome) Install();
        RealSky.Update(hub.Config, hub.Config.Profile.Widgets);
        hub.Azkar.Update(hub.Config, now);
        foreach (var view in world?.Views.ToList() ?? [island]) view.Tick(now);
        TickWars(now, idle);
    }

    void Install() => _ = updater.Install(App.StepAside);

    public async void UpdateNow()
    {
        await updater.Check(asked: true);
        if (updater.Ready is not null) Install();
    }

    public void Celebrate(Blast blast, string text, bool sound) => Celebration.Run(this, blast, text, sound);

    // ---- Islands ----

    IslandView NewIsland(WidgetConfig config)
    {
        var view = new IslandView(hub, config);
        view.SettingsWanted += reminder => OpenSettings(config.Id, reminder);
        view.ContextMenu = Menu(config.Id);
        view.Resized += (zoom, busy) => ResizeIsland(config, zoom, busy);
        view.Felt += (mood, _) => { if (mood == Mood.Alert) StopWar(); };
        return view;
    }

    /// <summary>Where the main window was before its island began to grow.</summary>
    double? topBefore;

    void ResizeIsland(WidgetConfig config, double zoom, bool busy)
    {
        config.Scale = Math.Round(Math.Clamp(zoom, WidgetConfig.LeastZoom, WidgetConfig.MostZoom), 2);
        if (config == island.Config) KeepHeadroom(topBefore ??= Top);
        if (busy) { Restyle(config.Id); return; }
        topBefore = null;
        hub.Config.Clean();
        hub.Change(false);
        settings?.Reload();
    }

    void Restyle(int? resizing = null)
    {
        KeepHeadroom();
        world?.Restyle(resizing);
        world?.MoveIsland(IslandTop); // measured in the new size
    }

    void MakeIsland()
    {
        island = NewIsland(hub.Config.For(1)[0]);
        (island.HorizontalAlignment, island.VerticalAlignment, island.Margin) = (HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, Above, 0, 0));
        island.Dragged += () =>
        {
            DragMove();
            KeepHeadroom();
            (state.Middle, state.Above) = (IslandTop.X, IslandTop.Y);
            hub.Save();
        };
        Content = island;
    }

    ContextMenu Menu(int id)
    {
        var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
        MenuItem Item(string text, Action onClick)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => onClick();
            return item;
        }
        var job = new MenuItem { Header = "بتعرض إيه" };
        menu.Items.Add(job);
        var size = new MenuItem { Header = "الحجم" };
        menu.Items.Add(size);
        menu.Items.Add(Item("الإعدادات", () => OpenSettings(id, false)));
        menu.Items.Add(Item("تذكير جديد", () => OpenSettings(id, true)));
        var play = new MenuItem { Header = "شغّل مشهد" };
        menu.Items.Add(play);
        var trade = new MenuItem { Header = "بدّل مكان" };
        menu.Items.Add(trade);
        menu.Opened += (_, _) =>
        {
            FillJobs(job, id);
            size.Items.Clear();
            if (hub.Config.Profile.Widgets.FirstOrDefault(w => w.Id == id) is { } widget)
                foreach (double zoom in new[] { 0.75, 1, 1.25, 1.5, 1.75 })
                {
                    var item = Item($"{zoom:0%}", () => ResizeIsland(widget, zoom, busy: false));
                    item.IsChecked = widget.Zoom == zoom;
                    size.Items.Add(item);
                }
            trade.Items.Clear();
            foreach (var (name, with) in world?.TradeMenu(id) ?? [])
            {
                var who = new MenuItem { Header = name };
                foreach (var (other, act) in with) who.Items.Add(Item("مع " + other, act));
                trade.Items.Add(who);
            }
            trade.IsEnabled = trade.Items.Count > 0;
            play.Items.Clear();
            foreach (var (name, act) in world?.SceneMenu(id) ?? []) play.Items.Add(Item(name, act));
            // After the scenes, so that the numbers of --play stay the same.
            if (play.Items.Count > 0)
            {
                play.Items.Add(Item("حرب سريعة", () => War(false, id)));
                play.Items.Add(Item("الحرب الكبيرة", () => War(true, id)));
            }
            play.IsEnabled = play.Items.Count > 0;
        };
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("السجل", () => new LogWindow(hub.Attendance.Days()).Show()));
        menu.Items.Add(Item("تصدير Excel", () => Export(hub)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("خروج", Close));
        return menu;
    }

    /// <summary>What this island can show, with a mark on what it shows now.</summary>
    void FillJobs(MenuItem menu, int id)
    {
        menu.Items.Clear();
        if (hub.Config.Profile.Widgets.FirstOrDefault(w => w.Id == id) is not { } now) return;
        for (int i = 0; i < SettingsWindow.ToolNames.Length; i++)
        {
            var tool = (Tool)i;
            var item = new MenuItem { Header = SettingsWindow.ToolNames[i], IsChecked = now.Tool == tool };
            if (tool == Tool.Azkar)
                foreach (var (group, name) in SettingsWindow.ZekrGroups)
                {
                    var chapter = new MenuItem { Header = name, IsChecked = now.Tool == tool && now.Azkar.Group == group };
                    chapter.Click += (_, _) => GiveJob(id, tool, group);
                    item.Items.Add(chapter);
                }
            else item.Click += (_, _) => GiveJob(id, tool, null);
            menu.Items.Add(item);
        }
    }

    void GiveJob(int id, Tool tool, int? group)
    {
        if (hub.Config.Profile.Widgets.FirstOrDefault(w => w.Id == id) is not { } w) return;
        w.Tool = tool;
        if (group is { } chapter) w.Azkar.Group = chapter;
        if (tool != Tool.Focus) state.Timers.Remove(id);
        hub.Change(true);
        settings?.Reload();
    }

    void OpenSettings(int id, bool reminder)
    {
        if (settings is null)
        {
            settings = new SettingsWindow(hub, Screens.All().Count, Celebrate, updater, Install, massive => War(massive));
            settings.Closed += (_, _) => settings = null;
            settings.Show();
        }
        if (reminder) settings.NewReminder(id); else settings.ShowWidget(id);
        settings.Activate();
    }

    public static void Export(Hub hub)
    {
        const string title = "Attendance Island";
        var days = hub.Attendance.Days();
        if (days.Count == 0) { MessageBox.Show("السجل لسه فاضي.", title); return; }
        var dialog = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = $"Attendance {Text.Date(DateTime.Today)}.xlsx" };
        if (dialog.ShowDialog() != true) return;
        try { Excel.Write(dialog.FileName, days, hub.Settings); }
        catch (Exception x) when (x is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("الملف ما اتحفظش. لو مفتوح في Excel اقفله وجرّب تاني.\n" + x.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void PlayScene(int scene) => world?.SceneMenu(1).ElementAtOrDefault(scene).Play?.Invoke();

    /// <summary>"short" or "massive". "short:Ambush-Siege" gives the plans of the left and the right army, and
    /// "massive:Ambush-Siege-Left-Right-Left" also who strikes first, who has more hearts and who aims better.
    /// "massive:Airdrop" or "massive:Saucer" brings that surprise.</summary>
    public void StartWar(string order)
    {
        var parts = order.Split(':', '-');
        if (parts[0] is not ("short" or "massive")) return;
        this.order = null;
        T? Of<T>(int i) where T : struct => Enum.TryParse(parts.ElementAtOrDefault(i), true, out T found) ? found : null;
        Muster(new Call(parts[0] == "short" ? Alarm.Short : Alarm.Massive, Surprise: Of<Surprise>(1)),
            new Edge { Left = Of<Tactic>(1), Right = Of<Tactic>(2), First = Of<Side>(3), Stock = Of<Side>(4), Aim = Of<Side>(5) });
    }

    /// <summary>A preparation at once, only to look at it: nothing of it is remembered.</summary>
    /// <param name="ruse">How the spying is done. By lot when it is left out.</param>
    public void Rehearse(Moment moment, Ruse? ruse = null)
    {
        order = null;
        if (world is null) return;
        world.Rehearse(moment, new Campaign(new State(), () => new(), () => 8).Prepare(moment, Random.Shared), ruse);
    }

    // ---- Wars ----

    /// <summary>The scene that the campaign asked for, planned or running. Null: what is planned or running was asked for by hand, and only the time of its battle is remembered.</summary>
    Call? order;
    bool piled;

    /// <summary>A war asked for now, to try it. From a menu, the island it was asked on.</summary>
    public void War(bool massive, int? island = null)
    {
        if (world is not { CanFight: true, Fighting: null } || Unwelcome) return; // it would stop at once
        // It may cut off a scheduled preparation, which is then asked for again. So the order is forgotten after that.
        Muster(new Call(massive ? Alarm.Massive : Alarm.Short), new Edge(), island, atOnce: true);
        order = null;
    }

    void Muster(Call call, Edge edge, int? island = null, bool atOnce = false) => world?.Muster(call, edge, island, atOnce);

    /// <summary>An island needs the user, or a full-screen program runs.</summary>
    bool Unwelcome => Celebration.Unwelcome || world?.Views.Any(v => v.Mood == Mood.Alert) == true;

    void TickWars(DateTime now, TimeSpan idle)
    {
        if (world is null) return;
        bool dawn = idle < TimeSpan.FromMinutes(1) && hub.Campaign.Seen(now);
        bool unwelcome = Unwelcome;
        if (unwelcome) StopWar();
        bool calm = idle < TimeSpan.FromMinutes(3) && !unwelcome && hub.Config.Quiet.After(now) == now;
        // What has not begun is asked for again at a better moment.
        if (order is not null && (dawn || !calm || !hub.Config.War.On)) world.CallOff();
        if (dawn)
        {
            order = null; // what still runs belongs to the day before
            hub.Save();
        }
        // A plan that was dropped for something else is asked for again here.
        if (calm && world is { CanFight: true, Mustering: false } && hub.Campaign.Due(now) is { } call)
        {
            order = call;
            Muster(call, call switch
            {
                { Kind: Alarm.Massive } => state.War!.Edge,
                { Moment: { } moment } => hub.Campaign.Prepare(moment, Random.Shared),
                _ => new Edge(),
            });
        }
        ShowPile();
    }

    /// <summary>Somebody needs the user: a war that is fought ends in a truce, and one that is only planned is dropped.</summary>
    void StopWar()
    {
        world?.Fighting?.Truce();
        world?.CallOff();
    }

    void BattleBegan(War war)
    {
        if (order is null) hub.Campaign.Over(DateTime.Now); // only the rest until the next war counts
        else hub.Campaign.Fought(war.Massive, DateTime.Now);
        Remember();
    }

    void SceneEnded(Act act, bool played)
    {
        bool ordered = order is not null;
        order = null;
        if (act is War { Begun: true }) hub.Campaign.Over(DateTime.Now);
        else if (!ordered) return;
        else if (act is Drill drill && played) hub.Campaign.Prepared(drill.Moment, drill.Edge);
        else hub.Campaign.Cut(DateTime.Now);
        Remember();
    }

    void Remember()
    {
        ShowPile();
        // Just after this frame: when saving fails, the message would let the next frame begin inside this one.
        Dispatcher.BeginInvoke(hub.Save);
    }

    /// <summary>The sandbags lie there from the supplies to the massive battle, unless the wars are switched off.</summary>
    void ShowPile()
    {
        bool stocked = hub.Config.War.On && hub.Campaign.Stocked(DateTime.Now);
        if (stocked == piled) return;
        piled = stocked;
        world?.Pile(stocked);
    }

    // ---- The world ----

    /// <summary>The middle of the island's top edge.</summary>
    Point IslandTop => new(Left + Width / 2, Top + Above);

    void Later(Action action) => Dispatcher.BeginInvoke(action, DispatcherPriority.Background);

    void BuildWorld()
    {
        // What is cut off by this does not start over at once after every changed choice.
        if (world?.Marching is { } scene) SceneEnded(scene, played: false);
        world?.Close();
        KeepHeadroom();
        world = new World(this, hub.Config, state, island, IslandTop, NewIsland, hub.Save, () => { hub.SaveChoices(); KeepHeadroom(); settings?.Reload(); });
        (order, piled) = (null, false);
        world.BattleBegan += BattleBegan;
        world.Ended += SceneEnded;
        hub.OnScreen = [.. world.Islands];
        if (Arms is { } arms) world.ShowArms(arms.Weapon, arms.Finish);
        Tick();
    }

    void ScreensChanged(object? s, EventArgs e) => Later(() => { PlaceOnScreen(); MakeIsland(); BuildWorld(); });

    /// <summary>Leave the animals enough sky: at the very top of the screen their jumps would be cut off.</summary>
    /// <param name="wish">Where it would like to be, if there is room.</param>
    void KeepHeadroom(double? wish = null)
    {
        double top = wish ?? Top;
        Animal.Solid = hub.Config.Solid;
        if (!hub.Config.ShowPets && island.Config.Sky == SkyMode.Off) { if (Top != top) Top = top; return; }
        var screens = Screens.All();
        var area = screens[Screens.Nearest(screens, IslandTop)].Area;
        top = Math.Max(top, area.Top + Spot.HeadroomFor(island.Config) * island.Config.Zoom - Above);
        if (Top != top) Top = top;
    }

    void PlaceOnScreen()
    {
        var work = SystemParameters.WorkArea;
        Left = (state.Middle ?? work.Left + work.Width / 2) - Width / 2;
        Top = (state.Above ?? work.Top) - Above;
        if (Screens.All().Any(s => s.Area.Contains(new Point(IslandTop.X, IslandTop.Y + 20)))) return;
        Left = work.Left + (work.Width - Width) / 2;
        Top = work.Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size; public uint Tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);

    static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info)
            ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Tick))
            : TimeSpan.Zero;
    }
}
