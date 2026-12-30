using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AttendanceIsland;

/// <summary>One island: a floating piece of ground that grows when it has something to show or to ask.</summary>
public partial class IslandView : UserControl
{
    enum View { Idle, Run, Nudge, Open, Ask, Alert, Done, ZekrBar, Zekr }

    /// <summary>Something to answer: a due reminder, or a timer that ran out.</summary>
    record Alert(object Key, string Text, DateTime At, string Yes, Action OnYes, string No, Action OnNo, Reminder? Reminder = null);

    readonly Hub hub;
    readonly WidgetConfig config;
    View view = View.Idle;
    DateTime proposal;
    bool askingFinish;
    Alert? alert;
    Session? finished;
    Point? pressedAt;
    double scale = 1;
    ZekrGroup? chapter;
    int zekr = -1;
    DateTime zekrUntil;
    /// <summary>The last time a zekr could appear by itself, counted in steps of ZekrEvery.</summary>
    long zekrTurn;
    DateTime? visitUntil;

    public IslandView(Hub hub, WidgetConfig config)
    {
        (this.hub, this.config) = (hub, config);
        InitializeComponent();
        NudgeDot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.8))
        { AutoReverse = true, RepeatBehavior = Motion ? RepeatBehavior.Forever : new RepeatBehavior(1) });
        PreviewMouseLeftButtonDown += (_, e) => pressedAt = Grip.IsMouseOver ? null : e.GetPosition(this);
        PreviewMouseLeftButtonUp += (_, _) => pressedAt = null;
        PreviewMouseMove += (_, e) =>
        {
            if (pressedAt is not { } from || e.LeftButton != MouseButtonState.Pressed) return;
            var move = e.GetPosition(this) - from;
            if (Math.Abs(move.X) < 6 && Math.Abs(move.Y) < 6) return;
            pressedAt = null;
            Mouse.Capture(null); // cancels the button press, so a drag is never a click
            Dragged?.Invoke();
        };
        WatchSize();
        zekrTurn = ZekrTurn(DateTime.Now);
        Restyle();
        Show(Resting);
        Tick(DateTime.Now);
    }

    /// <summary>Grass and icicles reach out of the island, whatever its size.</summary>
    protected override Geometry? GetLayoutClip(Size slot) => null;

    public int Id => config.Id;
    public WidgetConfig Config => config;
    /// <summary>The user started to drag the island.</summary>
    public event Action? Dragged;
    /// <summary>The user changes the size with the mouse: to what, and whether there is more to come.</summary>
    public event Action<double, bool>? Resized;
    /// <summary>The user asked for the settings: of this island, or for a new reminder on it.</summary>
    public event Action<bool>? SettingsWanted;
    /// <summary>How the animals around it should feel.</summary>
    public event Action<Mood, string?>? Felt;
    public Mood Mood { get; private set; }
    public string? Notice => alert?.Text;
    /// <summary>On the screen, after its size is applied.</summary>
    public double PillWidth => (Island.ActualWidth > 0 ? Island.ActualWidth : RestWidth) * scale;

    static bool Motion => SystemParameters.ClientAreaAnimation;
    State state => hub.State;
    Attendance attendance => hub.Attendance;
    Countdown? timer => state.Timers.GetValueOrDefault(config.Id);
    /// <summary>Wide enough for its animals and their homes to stand side by side.</summary>
    double RestWidth => Math.Max(250, !hub.Config.ShowPets ? 0 : config.Pets.Count switch { <= 1 => 0, 2 => 310, 3 => 400, _ => 490 });

    /// <summary>Apply the look that was chosen.</summary>
    public void Restyle()
    {
        if (scale != config.Zoom || LayoutTransform is not ScaleTransform)
        {
            scale = config.Zoom;
            LayoutTransform = new ScaleTransform(scale, scale);
        }
        Opacity = config.Opacity;
        var (strong, soft) = config.Tint switch
        {
            Tint.Blue => ("#378ADD", "#85B7EB"), Tint.Pink => ("#D4537E", "#F4C0D1"), Tint.Amber => ("#EF9F27", "#FAC775"), Tint.Violet => ("#7F77DD", "#CECBF6"),
            _ => ("#97C459", "#C0DD97"),
        };
        RunDot.Fill = IdleIcon.Foreground = Draw.Paint(strong);
        SmallTimer.Foreground = BigTimer.Foreground = ZekrLine.Foreground = Draw.Paint(soft);
        TrackFill.Background = Draw.Paint(strong);
        Plate.BorderBrush = Draw.Paint("#80" + strong[1..]);
        Lay();
        IdleClock.Foreground = config.Tool == Tool.Clock ? Draw.Paint(soft) : Draw.Paint("#FAC775");
    }

    /// <summary>Give every animal its own ground, in the order they live here.</summary>
    public void Lay() => Earth.Show(hub.Config.ShowPets ? config.Pets.Select(p => p.Species) : []);

    // ---- Size ----

    readonly DispatcherTimer settled = new() { Interval = TimeSpan.FromMilliseconds(700) };
    bool turning; // the wheel moved, and may move again

    void WatchSize()
    {
        MouseEnter += (_, _) => Grip.Opacity = 1;
        MouseLeave += (_, _) => { if (!Grip.IsMouseCaptured) Grip.Opacity = 0; };

        Vector grabbed = default;
        double from = 1;
        bool pulled = false;
        Grip.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2) { Zoom(1, busy: false); return; }
            (grabbed, from, pulled) = (Pull(), scale, false);
            Grip.CaptureMouse();
        };
        Grip.MouseMove += (_, _) =>
        {
            if (!Grip.IsMouseCaptured) return;
            // The middle of the top edge stays where it is, and the corner follows the mouse.
            double to = Math.Round(Math.Clamp(from * (Pull() * grabbed) / grabbed.LengthSquared, WidgetConfig.LeastZoom, WidgetConfig.MostZoom), 2);
            if (to == scale) return;
            pulled = true;
            Zoom(to, busy: true);
        };
        Grip.MouseLeftButtonUp += (_, e) => { e.Handled = true; Grip.ReleaseMouseCapture(); };
        Grip.LostMouseCapture += (_, _) =>
        {
            Grip.Opacity = IsMouseOver ? 1 : 0;
            if (pulled) Zoom(scale, busy: false);
            pulled = false;
        };

        PreviewMouseWheel += (_, e) =>
        {
            const int control = 0x11;
            // The island never has the keyboard, so WPF does not know which keys are down.
            if (GetAsyncKeyState(control) >= 0 || Grip.IsMouseCaptured) return;
            e.Handled = true;
            turning = true;
            Zoom(Math.Clamp(Math.Round(scale + Math.Sign(e.Delta) * 0.05, 2), WidgetConfig.LeastZoom, WidgetConfig.MostZoom), busy: true);
        };
        settled.Tick += (_, _) =>
        {
            settled.Stop();
            if (Grip.IsMouseCaptured) return;
            Percent.Visibility = Visibility.Collapsed;
            if (!turning) return;
            turning = false;
            Resized?.Invoke(scale, false);
        };
        Unloaded += (_, _) => { settled.Stop(); if (turning) { turning = false; Resized?.Invoke(scale, false); } };
    }

    /// <summary>From the middle of the top edge to the mouse. Asked from Windows, as the island's own window may be moving.</summary>
    Vector Pull()
    {
        return pointer() - Island.PointToScreen(new Point(Island.ActualWidth / 2, 0));
    }

    /// <summary>Where the mouse is, in pixels of the screen. The tests put another one here.</summary>
    static Func<Point> pointer = () => { GetCursorPos(out var at); return new Point(at.X, at.Y); };

    void Zoom(double to, bool busy)
    {
        Resized?.Invoke(to, busy);
        PercentText.Text = $"{to:0%}";
        Percent.Visibility = Visibility.Visible;
        settled.Stop();
        settled.Start();
    }

    [StructLayout(LayoutKind.Sequential)] struct Pixel { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pixel at);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    // ---- State ----

    public void Tick(DateTime now)
    {
        Follow(now);
        ShowProgress(now);
    }

    void Follow(DateTime now)
    {
        var wanted = FindAlert(now);
        if (!Equals(wanted?.Key, alert?.Key))
        {
            alert = wanted;
            Show(alert is null ? Resting : View.Nudge);
            if (alert is not null && hub.FirstRing(config.Id, alert.Key) && config.Sound) SystemSounds.Asterisk.Play();
        }
        if (alert is not null) return;
        TickZekr(now);

        bool shift = config.Tool == Tool.Attendance;
        bool finish = shift && attendance.ForgotToFinish(now), start = shift && attendance.ReminderDue(now);
        if ((finish || start) && view is (View.Idle or View.Run or View.Open or View.ZekrBar))
        {
            askingFinish = finish;
            proposal = finish ? attendance.SuggestedFinish() : state.FirstSeen!.Value;
            Show(View.Nudge);
        }
        else if (view is View.Nudge or View.Ask && !finish && !start) Show(Resting);
        // Another island may have started or finished the same shift.
        else if (view is View.Idle && Resting == View.Run || view is View.Run or View.Open && Resting == View.Idle) Show(Resting);

        if (view is View.Run or View.Open)
            SmallTimer.Text = BigTimer.Text = config.Tool == Tool.Focus
                ? Text.Timer(TimeSpan.FromSeconds(Math.Ceiling((timer!.Ends - now).TotalSeconds)))
                : Text.Timer(now - state.ActiveStart!.Value);
        else if (view is View.Idle && config.Tool is Tool.Clock or Tool.Reminders) Refresh();
    }

    View Resting => config.Tool switch
    {
        Tool.Attendance when state.ActiveStart is not null => View.Run,
        Tool.Focus when timer is not null => View.Run,
        Tool.Azkar => View.ZekrBar,
        _ => View.Idle,
    };

    /// <summary>Hidden while the island asks something, and when its job has nothing to measure.</summary>
    void ShowProgress(DateTime now)
    {
        double? part = !config.Bar || view is View.Nudge or View.Ask or View.Alert or View.Done ? null : config.Tool switch
        {
            Tool.Attendance => Progress.Shift(state, hub.Settings.ShiftHours, now),
            Tool.Focus => Progress.Timer(timer, timer?.OnBreak == true ? config.BreakMinutes : config.FocusMinutes, now),
            Tool.Reminders => Progress.Wait(hub.NextOn(config.Id), now),
            Tool.Clock => Progress.Day(now),
            Tool.Azkar => chapter is null ? null : Progress.Reading(zekr, chapter.Items.Count),
            _ => null,
        };
        Track.Visibility = part is null ? Visibility.Collapsed : Visibility.Visible;
        if (part is not { } done) return;
        (TrackDone.Width, TrackLeft.Width) = (new GridLength(done, GridUnitType.Star), new GridLength(1 - done, GridUnitType.Star));
        AutomationProperties.SetHelpText(this, $"{done:0%}");
    }

    // ---- Azkar ----

    long ZekrTurn(DateTime now) => config.ZekrEvery > 0 ? now.Ticks / (config.ZekrEvery * TimeSpan.TicksPerMinute) : 0;

    void TickZekr(DateTime now)
    {
        if (config.Tool == Tool.Azkar)
        {
            // Never change the words while they are being read.
            if (view == View.ZekrBar) { if (PickZekr(now)) Refresh(); }
            return;
        }
        if (view == View.ZekrBar && now >= visitUntil) { visitUntil = null; Show(Resting); }
        long turn = ZekrTurn(now);
        if (turn == zekrTurn) return;
        zekrTurn = turn;
        if (config.ZekrEvery == 0 || view is not (View.Idle or View.Run)) return;
        if (hub.Config.Quiet.After(now) != now || Celebration.Unwelcome) return;
        zekrUntil = default; // a new one each time
        PickZekr(now);
        if (chapter is null) return;
        visitUntil = now.AddMinutes(1);
        Show(View.ZekrBar);
    }

    /// <summary>Move on when it is time to, or when another chapter begins. True when something changed.</summary>
    bool PickZekr(DateTime now)
    {
        int minutes = config.Azkar.Minutes;
        var current = hub.Azkar.For(config.Azkar.Group, now);
        if (current is null) { bool had = chapter is not null; chapter = null; return had || ZekrLine.Text != ZekrWait; }
        if (current != chapter)
        {
            // Not the same one after every start, nor on every island.
            zekr = (int)((now.Ticks / (minutes * TimeSpan.TicksPerMinute) + config.Id) % current.Items.Count);
            chapter = current;
        }
        else if (now >= zekrUntil) zekr = (zekr + 1) % chapter.Items.Count;
        else return false;
        zekrUntil = now.AddMinutes(minutes);
        return true;
    }

    string ZekrWait => hub.Azkar.Problem is null ? "بحمّل الأذكار…" : "الأذكار محتاجة إنترنت أول مرة";

    void NextZekr(object s, RoutedEventArgs e)
    {
        zekr = (zekr + 1) % chapter!.Items.Count;
        zekrUntil = DateTime.Now.AddMinutes(config.Azkar.Minutes);
        Refresh();
    }

    // ---- Focus timer and reminders ----

    Alert? FindAlert(DateTime now)
    {
        if (hub.DueOn(config.Id, now) is { } r)
            return new Alert((r, r.NextAt), r.Text, r.NextAt, "تم", () => hub.Agenda.Done(r, DateTime.Now), "", () => { }, r);
        if (config.Tool != Tool.Focus || timer is not { } t || t.Ends > now) return null;
        if (now - t.Ends > TimeSpan.FromHours(1)) { StartTimer(null); return null; } // the computer was off
        return t.OnBreak
            ? new Alert(t.Ends, "الراحة خلصت", t.Ends, "ركّز تاني", () => StartTimer(onBreak: false), "كفاية كده", () => StartTimer(null))
            : new Alert(t.Ends, "خلصت التركيز، خد راحة", t.Ends, $"راحة {config.BreakMinutes} دقايق", () => StartTimer(onBreak: true), "كفاية كده", () => StartTimer(null));
    }

    /// <summary>Null stops the timer.</summary>
    void StartTimer(bool? onBreak)
    {
        if (onBreak is { } rest) state.Timers[config.Id] = new Countdown(DateTime.Now.AddMinutes(rest ? config.BreakMinutes : config.FocusMinutes), rest);
        else state.Timers.Remove(config.Id);
        hub.Save();
    }

    void AcceptAlert(object s, RoutedEventArgs e) => Answer(alert!.OnYes);
    void DeclineAlert(object s, RoutedEventArgs e) => Answer(alert!.OnNo);
    void SnoozeAlert(object s, RoutedEventArgs e) { var r = alert!.Reminder!; int minutes = Step(s); Answer(() => hub.Agenda.Snooze(r, DateTime.Now, minutes)); }

    void Answer(Action action)
    {
        action();
        hub.Save();
        alert = null;
        Show(Resting);
        Tick(DateTime.Now);
    }

    // ---- Attendance ----

    void StartNow(object s, RoutedEventArgs e)
    {
        switch (config.Tool)
        {
            case Tool.Attendance: Begin(DateTime.Now); break;
            case Tool.Focus: StartTimer(onBreak: false); Show(View.Run); Tick(DateTime.Now); break;
            case Tool.Reminders: SettingsWanted?.Invoke(true); break;
        }
    }

    void Begin(DateTime at)
    {
        attendance.Begin(at);
        hub.Save();
        Show(View.Run);
        Tick(DateTime.Now);
    }

    void MoveStart(object s, RoutedEventArgs e)
    {
        if (config.Tool == Tool.Focus)
        {
            var soonest = DateTime.Now.AddMinutes(1);
            var ends = timer!.Ends.AddMinutes(Step(s));
            state.Timers[config.Id] = timer with { Ends = ends < soonest ? soonest : ends };
        }
        else attendance.MoveStart(Step(s), DateTime.Now);
        hub.Save();
        Refresh();
        Tick(DateTime.Now);
    }

    void FinishNow(object s, RoutedEventArgs e)
    {
        if (config.Tool == Tool.Focus) { StartTimer(null); Show(View.Idle); }
        else Finish(DateTime.Now);
    }

    void Finish(DateTime at)
    {
        finished = attendance.Finish(at);
        hub.Campaign.Finished(finished, DateTime.Now);
        hub.Save();
        Show(View.Done);
    }

    void UndoFinish(object s, RoutedEventArgs e)
    {
        attendance.Resume(finished!);
        hub.Save();
        Show(View.Run);
        Tick(DateTime.Now);
    }

    void CloseSummary(object s, RoutedEventArgs e) { Show(Resting); Tick(DateTime.Now); }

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
        hub.Save();
        Show(View.Idle);
    }

    static int Step(object button) => int.Parse((string)((FrameworkElement)button).Tag);

    // ---- Look ----

    void Expand(object s, RoutedEventArgs e)
    {
        if (view == View.ZekrBar) { if (chapter is not null) Show(View.Zekr); return; }
        Show(view != View.Nudge ? View.Open : alert is null ? View.Ask : View.Alert);
    }

    void Collapse(object s, RoutedEventArgs e)
    {
        if (view != View.Zekr) { Show(view is View.Ask or View.Alert ? View.Nudge : View.Run); return; }
        Show(Resting);
        Tick(DateTime.Now);
    }

    void Show(View next)
    {
        view = next;
        foreach (var (v, panel) in new (View, FrameworkElement)[]
            { (View.Idle, IdleView), (View.Run, RunView), (View.Nudge, NudgeView), (View.Open, OpenView), (View.Ask, AskView), (View.Alert, AlertView), (View.Done, DoneView), (View.ZekrBar, ZekrBar), (View.Zekr, ZekrView) })
        {
            panel.Visibility = v == next ? Visibility.Visible : Visibility.Collapsed;
            if (v == next && Motion) panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.3)));
        }
        Mood = next switch { View.Nudge or View.Ask or View.Alert => Mood.Alert, View.Done => Mood.Party, _ => Mood.Normal };
        Felt?.Invoke(Mood, alert?.Text);
        Refresh();
        var (width, height) = next switch
        {
            View.Open => (350, 206),
            View.Ask => (350, 194),
            View.Done => (350, 164),
            View.Alert => (350, 162),
            View.Nudge or View.ZekrBar => (280, 54),
            View.Zekr => (350, 248),
            _ => (250, 54),
        };
        Resize(WidthProperty, Math.Max(width, RestWidth));
        Resize(HeightProperty, height);
    }

    void Resize(DependencyProperty property, double to) =>
        Island.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromSeconds(Motion ? 0.4 : 0))
        { EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut } });

    void Refresh()
    {
        ShowProgress(DateTime.Now);
        switch (view)
        {
            case View.Idle:
                var next = config.Tool == Tool.Reminders ? hub.NextOn(config.Id) : null;
                IdleText.Text = config.Tool switch
                {
                    Tool.Focus => $"ابدأ التركيز ({config.FocusMinutes} د)",
                    Tool.Reminders => next?.Text ?? "ضيف تذكير",
                    Tool.Clock => $"{Text.DayName(DateTime.Now)} {DateTime.Now.Day}/{DateTime.Now.Month}",
                    _ => "ابدأ الحضور",
                };
                IdleClock.Text = config.Tool == Tool.Clock ? Text.Clock(DateTime.Now) : next is not null ? Text.Clock(next.NextAt) : "";
                IdleIcon.Text = config.Tool == Tool.Reminders ? "\uE710" : "\uE768"; // plus, play
                IdleIcon.Visibility = IdleClock.Text != "" ? Visibility.Collapsed : Visibility.Visible;
                AutomationProperties.SetName(IdleView, IdleText.Text);
                break;
            case View.ZekrBar:
                ZekrLine.Text = chapter is null ? ZekrWait : chapter.Items[zekr].Brief;
                AutomationProperties.SetName(ZekrBar, ZekrLine.Text);
                break;
            case View.Zekr:
                var (words, times) = chapter!.Items[zekr];
                ZekrTitle.Text = chapter.Title;
                ZekrText.Text = words;
                ZekrTimes.Text = times > 1 ? $"التكرار: {times}" : "";
                ZekrNext.Visibility = chapter.Items.Count > 1 ? Visibility.Visible : Visibility.Hidden;
                ZekrScroll.ScrollToTop();
                break;
            case View.Run:
                RunLabel.Text = config.Tool != Tool.Focus ? "حاضر" : timer!.OnBreak ? "راحة" : "تركيز";
                break;
            case View.Alert:
                AlertText.Text = alert!.Text;
                AlertTime.Text = "الساعة " + Text.Clock(alert.At);
                AlertYes.Content = alert.Yes;
                AlertNo.Content = alert.No;
                AlertNo.Visibility = alert.Reminder is null ? Visibility.Visible : Visibility.Collapsed;
                AlertLater.Visibility = alert.Reminder is null ? Visibility.Collapsed : Visibility.Visible;
                break;
            case View.Nudge when alert is not null:
                NudgeText.Text = alert.Text;
                NudgeTime.Text = Text.Clock(alert.At);
                break;
            case View.Open when config.Tool == Tool.Focus:
                OpenTitle.Text = timer!.OnBreak ? "باقي من الراحة" : "باقي من التركيز";
                OpenRow.Text = "بيخلص الساعة";
                OpenEnd.Content = "إيقاف";
                StartClock.Text = Text.Clock(timer.Ends);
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
}
