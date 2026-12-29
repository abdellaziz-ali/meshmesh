using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AttendanceIsland;

public partial class MainWindow : Window
{
    enum View { Idle, Run, Nudge, Open, Ask, Alert, Done }

    /// <summary>Something to answer: a due reminder, or a timer that ran out.</summary>
    record Alert(object Key, string Text, DateTime At, string Yes, Action OnYes, string No, Action OnNo);

    readonly Store store;
    readonly Attendance attendance;
    Settings settings;
    World? world;
    Mood mood;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    View view = View.Idle;
    DateTime proposal;
    bool askingFinish;
    readonly Agenda agenda;
    Alert? alert;
    DateTime lastTick = DateTime.Now;
    /// <summary>A celebration waiting for the user to be back, or to leave a full-screen program.</summary>
    string? owed;
    Session? finished;
    Point? pressedAt;

    public MainWindow(Store store)
    {
        this.store = store;
        settings = store.LoadSettings();
        attendance = new Attendance(store.LoadState(), settings);
        agenda = new Agenda(state.Reminders);
        InitializeComponent();
        PetItem.IsChecked = state.ShowPet;
        PlaceOnScreen();
        AutostartItem.IsChecked = App.Autostart;

        NudgeDot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.8))
        { AutoReverse = true, RepeatBehavior = Motion ? RepeatBehavior.Forever : new RepeatBehavior(1) });

        PreviewMouseLeftButtonDown += (_, e) => pressedAt = e.GetPosition(this);
        PreviewMouseLeftButtonUp += (_, _) => pressedAt = null;
        PreviewMouseMove += DragIfMoved;
        SourceInitialized += (_, _) => WindowStyles.Add(this, WindowStyles.ToolWindow);
        Loaded += (_, _) => BuildWorld();
        LocationChanged += (_, _) => { if (world?.MoveIsland(IslandTop) == false) Later(BuildWorld); };
        SystemEvents.DisplaySettingsChanged += ScreensChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= ScreensChanged;

        Show(Resting);
        timer.Tick += (_, _) => Tick();
        timer.Start();
        Tick();
    }

    static bool Motion => SystemParameters.ClientAreaAnimation;

    // ---- State ----

    void Tick()
    {
        var now = DateTime.Now;
        var idle = IdleTime();
        if (world is not null) world.Away = idle > TimeSpan.FromMinutes(3);
        if (idle < TimeSpan.FromMinutes(1) && attendance.Seen(now)) Save();

        var shiftStart = attendance.ForgotToFinish(now) ? null : state.ActiveStart;
        owed = state.Party.Due(shiftStart, lastTick, now) ?? owed;
        lastTick = now;
        if (state.Party.From == CountFrom.Shift && shiftStart is null) owed = null;
        if (owed is not null && idle < TimeSpan.FromMinutes(3) && !Celebration.Unwelcome)
        {
            Celebrate(state.Party.Blast, owed, state.Party.Sound);
            owed = null;
        }

        var wanted = FindAlert(now);
        if (!Equals(wanted?.Key, alert?.Key))
        {
            alert = wanted;
            Show(alert is null ? Resting : View.Nudge);
            if (alert is not null) SystemSounds.Asterisk.Play();
        }
        if (alert is not null) return;

        bool shift = state.Tool == Tool.Attendance;
        bool finish = shift && attendance.ForgotToFinish(now), start = shift && attendance.ReminderDue(now);
        if ((finish || start) && view is (View.Idle or View.Run or View.Open))
        {
            askingFinish = finish;
            proposal = finish ? attendance.SuggestedFinish() : state.FirstSeen!.Value;
            Show(View.Nudge);
        }
        else if (view is View.Nudge or View.Ask && !finish && !start) Show(Resting);

        if (view is View.Run or View.Open)
            SmallTimer.Text = BigTimer.Text = state.Tool == Tool.Focus
                ? Text.Timer(TimeSpan.FromSeconds(Math.Ceiling((state.TimerEnds!.Value - now).TotalSeconds)))
                : Text.Timer(now - state.ActiveStart!.Value);
    }

    View Resting => state.Tool switch
    {
        Tool.Attendance when state.ActiveStart is not null => View.Run,
        Tool.Focus when state.TimerEnds is not null => View.Run,
        _ => View.Idle,
    };

    // ---- Focus timer and reminders ----

    Alert? FindAlert(DateTime now)
    {
        if (agenda.Due(now) is { } r)
            return new Alert((r, r.NextAt), r.Text, r.NextAt, "تم", () => agenda.Done(r, DateTime.Now), "بعد 10 دقايق", () => agenda.Snooze(r, DateTime.Now));
        if (state.Tool != Tool.Focus || state.TimerEnds is not { } ends || ends > now) return null;
        if (now - ends > TimeSpan.FromHours(1)) { StartTimer(null); return null; } // the computer was off
        return state.OnBreak
            ? new Alert(ends, "الراحة خلصت", ends, "ركّز تاني", () => StartTimer(onBreak: false), "كفاية كده", () => StartTimer(null))
            : new Alert(ends, "خلصت التركيز، خد راحة", ends, $"راحة {state.BreakMinutes} دقايق", () => StartTimer(onBreak: true), "كفاية كده", () => StartTimer(null));
    }

    /// <summary>Null stops the timer.</summary>
    void StartTimer(bool? onBreak)
    {
        state.OnBreak = onBreak == true;
        state.TimerEnds = onBreak is null ? null : DateTime.Now.AddMinutes(state.OnBreak ? state.BreakMinutes : state.FocusMinutes);
        Save();
    }

    void AcceptAlert(object s, RoutedEventArgs e) => Answer(alert!.OnYes);
    void DeclineAlert(object s, RoutedEventArgs e) => Answer(alert!.OnNo);

    void Answer(Action action)
    {
        action();
        Save();
        alert = null;
        Show(Resting);
        Tick();
    }

    void OpenReminders(object s, RoutedEventArgs e) => OpenReminders();

    void OpenReminders()
    {
        new RemindersWindow(state.Reminders, agenda, Save).ShowDialog();
        Refresh();
        Tick();
    }

    State state => attendance.State;

    void Save()
    {
        try { store.SaveState(attendance.State); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            timer.Stop();
            MessageBox.Show("مش قادر أحفظ سجل الحضور:\n" + e.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            timer.Start();
        }
    }

    void StartNow(object s, RoutedEventArgs e)
    {
        switch (state.Tool)
        {
            case Tool.Attendance: Begin(DateTime.Now); break;
            case Tool.Focus: StartTimer(onBreak: false); Show(View.Run); Tick(); break;
            case Tool.Reminders: OpenReminders(); break;
        }
    }

    void Begin(DateTime at)
    {
        attendance.Begin(at);
        Save();
        Show(View.Run);
        Tick();
    }

    void MoveStart(object s, RoutedEventArgs e)
    {
        if (state.Tool == Tool.Focus)
        {
            var soonest = DateTime.Now.AddMinutes(1);
            var ends = state.TimerEnds!.Value.AddMinutes(Step(s));
            state.TimerEnds = ends < soonest ? soonest : ends;
        }
        else attendance.MoveStart(Step(s), DateTime.Now);
        Save();
        Refresh();
        Tick();
    }

    void FinishNow(object s, RoutedEventArgs e)
    {
        if (state.Tool == Tool.Focus) { StartTimer(null); Show(View.Idle); }
        else Finish(DateTime.Now);
    }

    void Finish(DateTime at)
    {
        finished = attendance.Finish(at);
        Save();
        Show(View.Done);
    }

    void UndoFinish(object s, RoutedEventArgs e)
    {
        attendance.Resume(finished!);
        Save();
        Show(View.Run);
        Tick();
    }

    void CloseSummary(object s, RoutedEventArgs e) { Show(View.Idle); Tick(); }

    // ---- Reminders ----

    void MoveProposal(object s, RoutedEventArgs e)
    {
        var min = askingFinish ? state.ActiveStart!.Value : DateTime.Today;
        proposal = Attendance.Clamp(proposal.AddMinutes(Step(s)), min, DateTime.Now);
        Refresh();
    }

    void AcceptProposal(object s, RoutedEventArgs e)
    {
        if (askingFinish) Finish(proposal); else Begin(proposal);
    }

    void DeclineProposal(object s, RoutedEventArgs e)
    {
        if (askingFinish) { Show(View.Nudge); return; }
        attendance.DismissToday(DateTime.Now);
        Save();
        Show(View.Idle);
    }

    static int Step(object button) => int.Parse((string)((FrameworkElement)button).Tag);

    // ---- Look ----

    void Expand(object s, RoutedEventArgs e) => Show(view != View.Nudge ? View.Open : alert is null ? View.Ask : View.Alert);
    void Collapse(object s, RoutedEventArgs e) => Show(view is View.Ask or View.Alert ? View.Nudge : View.Run);

    void Show(View next)
    {
        view = next;
        foreach (var (v, panel) in new (View, FrameworkElement)[]
            { (View.Idle, IdleView), (View.Run, RunView), (View.Nudge, NudgeView), (View.Open, OpenView), (View.Ask, AskView), (View.Alert, AlertView), (View.Done, DoneView) })
        {
            panel.Visibility = v == next ? Visibility.Visible : Visibility.Collapsed;
            if (v == next && Motion) panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.3)));
        }
        mood = next switch { View.Nudge or View.Ask or View.Alert => Mood.Alert, View.Done => Mood.Party, _ => Mood.Normal };
        world?.Feel(mood, alert?.Text);
        Refresh();
        var (width, height) = next switch
        {
            View.Open => (350, 196),
            View.Ask => (350, 184),
            View.Done => (350, 156),
            View.Alert => (350, 152),
            View.Nudge => (260, 46),
            _ => (230, 46),
        };
        Island.CornerRadius = new CornerRadius(height > 46 ? 34 : 23);
        Resize(WidthProperty, width);
        Resize(HeightProperty, height);
    }

    void Resize(DependencyProperty property, double to) =>
        Island.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromSeconds(Motion ? 0.4 : 0))
        { EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut } });

    void Refresh()
    {
        switch (view)
        {
            case View.Idle:
                var next = agenda.Next;
                bool list = state.Tool == Tool.Reminders;
                IdleText.Text = state.Tool switch
                {
                    Tool.Focus => $"ابدأ التركيز ({state.FocusMinutes} د)",
                    Tool.Reminders => next?.Text ?? "ضيف تذكير",
                    _ => "ابدأ الحضور",
                };
                IdleClock.Text = list && next is not null ? Text.Clock(next.NextAt) : "";
                IdleIcon.Visibility = list && next is not null ? Visibility.Collapsed : Visibility.Visible;
                AutomationProperties.SetName(IdleView, IdleText.Text);
                break;
            case View.Run:
                RunLabel.Text = state.Tool != Tool.Focus ? "حاضر" : state.OnBreak ? "راحة" : "تركيز";
                break;
            case View.Alert:
                AlertText.Text = alert!.Text;
                AlertTime.Text = "الساعة " + Text.Clock(alert.At);
                AlertYes.Content = alert.Yes;
                AlertNo.Content = alert.No;
                break;
            case View.Nudge when alert is not null:
                NudgeText.Text = alert.Text;
                NudgeTime.Text = Text.Clock(alert.At);
                break;
            case View.Open when state.Tool == Tool.Focus:
                OpenTitle.Text = state.OnBreak ? "باقي من الراحة" : "باقي من التركيز";
                OpenRow.Text = "بيخلص الساعة";
                OpenEnd.Content = "إيقاف";
                StartClock.Text = Text.Clock(state.TimerEnds!.Value);
                break;
            case View.Open:
                OpenTitle.Text = "مدة الحضور";
                OpenRow.Text = "وقت البدء";
                OpenEnd.Content = "إنهاء الدوام";
                StartClock.Text = Text.Clock(state.ActiveStart!.Value);
                break;
            case View.Nudge or View.Ask:
                NudgeText.Text = askingFinish ? "نسيت تنهي الدوام؟" : "نسيت تبدأ الحضور؟";
                NudgeTime.Text = AskClock.Text = Text.Clock(proposal);
                AskTitle.Text = NudgeText.Text;
                AskDetail.Text = askingFinish
                    ? $"دوام {Text.DayName(state.ActiveStart!.Value)} لسه مفتوح، وآخر نشاط {Text.Clock(attendance.SuggestedFinish())}"
                    : $"الجهاز اتفتح {Text.Clock(state.FirstSeen!.Value)}، نبدأ من إمتى؟";
                AskYes.Content = (askingFinish ? "أنهيه " : "ابدأ من ") + Text.Clock(proposal);
                AskNo.Content = askingFinish ? "بعدين" : "مش النهارده";
                break;
            case View.Done:
                var day = finished!.Start.Date;
                var total = attendance.Days().Single(d => d.Date == day);
                DoneTitle.Text = day == DateTime.Today ? "حضرت النهارده" : "حضرت يوم " + Text.DayName(day);
                DoneTotal.Text = Text.Duration(total.Worked);
                DoneRange.Text = $"من {Text.Clock(total.First)} إلى {Text.Clock(total.Last)}";
                break;
        }
    }

    // ---- Menu ----

    void OpenLog(object s, RoutedEventArgs e) => new LogWindow(attendance.Days()).Show();

    void Export(object s, RoutedEventArgs e)
    {
        var days = attendance.Days();
        if (days.Count == 0) { MessageBox.Show("السجل لسه فاضي.", Title); return; }
        var dialog = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = $"Attendance {Text.Date(DateTime.Today)}.xlsx" };
        if (dialog.ShowDialog() != true) return;
        settings = store.LoadSettings();
        try { Excel.Write(dialog.FileName, days, settings); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("الملف ما اتحفظش. لو مفتوح في Excel اقفله وجرّب تاني.\n" + x.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void OpenSettings(object s, RoutedEventArgs e)
    {
        MessageBox.Show("هيفتح ملف الإعدادات: الاسم وQID للتصدير، وأيام ومواعيد التذكير.\nتعديل التذكير بيشتغل بعد إعادة تشغيل الويدجت.", Title);
        Process.Start("notepad.exe", [store.SettingsPath]);
    }

    void ToggleAutostart(object s, RoutedEventArgs e) => App.Autostart = AutostartItem.IsChecked;
    public void Celebrate(Blast blast, string text, bool sound) => Celebration.Run(this, blast, text, sound);
    public void PlayScene(int scene) => world?.Play(scene);

    // ---- Animals ----

    /// <summary>The middle of the island's top edge.</summary>
    Point IslandTop => new(Left + Width / 2, Top + Island.Margin.Top);

    void Later(Action action) => Dispatcher.BeginInvoke(action, DispatcherPriority.Background);

    void BuildWorld()
    {
        world?.Close();
        world = null;
        PlayItem.Items.Clear();
        PlayItem.IsEnabled = state.ShowPet;
        if (!state.ShowPet) return;
        KeepHeadroom();
        world = new World(this, attendance.State, () => Island.ActualWidth, IslandTop, Save);
        world.Feel(mood, alert?.Text);
        foreach (var (name, i) in world.SceneNames.Select((name, i) => (name, i)))
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => PlayScene(i);
            PlayItem.Items.Add(item);
        }
    }

    void ScreensChanged(object? s, EventArgs e) => Later(() => { PlaceOnScreen(); BuildWorld(); });

    void TogglePet(object s, RoutedEventArgs e)
    {
        state.ShowPet = PetItem.IsChecked;
        BuildWorld();
        Save();
    }

    void Customize(object s, RoutedEventArgs e)
    {
        var screens = Screens.All();
        if (new CustomizeWindow(state, screens.Count, Screens.Nearest(screens, IslandTop), Celebrate).ShowDialog() != true) return;
        if (state.Tool != Tool.Focus) state.TimerEnds = null;
        Save();
        Show(alert is null ? Resting : View.Nudge);
        Tick();
        BuildWorld();
    }

    /// <summary>Leave the animal enough sky: at the very top of the screen its jumps would be cut off.</summary>
    void KeepHeadroom()
    {
        var screens = Screens.All();
        var area = screens[Screens.Nearest(screens, IslandTop)].Area;
        Top = Math.Max(Top, area.Top + Spot.MinHeadroom - Island.Margin.Top);
    }

    void Quit(object s, RoutedEventArgs e) => Close();

    // ---- Window ----

    void PlaceOnScreen()
    {
        var work = SystemParameters.WorkArea;
        Left = state.Left ?? work.Left + (work.Width - Width) / 2;
        Top = state.Top ?? work.Top;
        if (Screens.All().Any(s => s.Area.Contains(new Point(IslandTop.X, IslandTop.Y + 20)))) return;
        Left = work.Left + (work.Width - Width) / 2;
        Top = work.Top;
    }

    void DragIfMoved(object s, MouseEventArgs e)
    {
        if (pressedAt is not { } from || e.LeftButton != MouseButtonState.Pressed) return;
        var move = e.GetPosition(this) - from;
        if (Math.Abs(move.X) < 6 && Math.Abs(move.Y) < 6) return;
        pressedAt = null;
        Mouse.Capture(null); // cancels the button press, so a drag is never a click
        DragMove();
        if (state.ShowPet) KeepHeadroom();
        state.Left = Left;
        state.Top = Top;
        Save();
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
