using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AttendanceIsland;

public partial class MainWindow : Window
{
    enum View { Idle, Run, Nudge, Open, Ask, Done }

    readonly Store store;
    readonly Attendance attendance;
    Settings settings;
    readonly Pet pet;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    View view = View.Idle;
    DateTime proposal;
    bool askingFinish;
    Session? finished;
    Point? pressedAt;

    public MainWindow(Store store)
    {
        this.store = store;
        settings = store.LoadSettings();
        attendance = new Attendance(store.LoadState(), settings);
        InitializeComponent();
        pet = new Pet(() => Island.ActualWidth) { VerticalAlignment = VerticalAlignment.Top };
        Root.Children.Add(pet);
        foreach (var (name, i) in pet.SceneNames.Select((name, i) => (name, i)))
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => PlayScene(i);
            PlayItem.Items.Add(item);
        }
        PetItem.IsChecked = attendance.State.ShowPet;
        ApplyPet();
        PlaceOnScreen();
        AutostartItem.IsChecked = App.Autostart;

        NudgeDot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.8))
        { AutoReverse = true, RepeatBehavior = Motion ? RepeatBehavior.Forever : new RepeatBehavior(1) });

        PreviewMouseLeftButtonDown += (_, e) => pressedAt = e.GetPosition(this);
        PreviewMouseLeftButtonUp += (_, _) => pressedAt = null;
        PreviewMouseMove += DragIfMoved;
        SourceInitialized += (_, _) => HideFromAltTab();

        Show(attendance.State.ActiveStart is null ? View.Idle : View.Run);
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
        pet.Away = idle > TimeSpan.FromMinutes(3);
        if (idle < TimeSpan.FromMinutes(1) && attendance.Seen(now)) Save();

        bool finish = attendance.ForgotToFinish(now), start = attendance.ReminderDue(now);
        if ((finish || start) && view is (View.Idle or View.Run or View.Open))
        {
            askingFinish = finish;
            proposal = finish ? attendance.SuggestedFinish() : attendance.State.FirstSeen!.Value;
            Show(View.Nudge);
        }
        else if (view is View.Nudge or View.Ask && !finish && !start) Show(Resting);

        if (view is View.Run or View.Open && attendance.State.ActiveStart is { } since)
            SmallTimer.Text = BigTimer.Text = Text.Timer(now - since);
    }

    View Resting => attendance.State.ActiveStart is null ? View.Idle : View.Run;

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

    void StartNow(object s, RoutedEventArgs e) => Begin(DateTime.Now);

    void Begin(DateTime at)
    {
        attendance.Begin(at);
        Save();
        Show(View.Run);
        Tick();
    }

    void MoveStart(object s, RoutedEventArgs e)
    {
        attendance.MoveStart(Step(s), DateTime.Now);
        Save();
        Refresh();
        Tick();
    }

    void FinishNow(object s, RoutedEventArgs e) => Finish(DateTime.Now);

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
        var min = askingFinish ? attendance.State.ActiveStart!.Value : DateTime.Today;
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

    void Expand(object s, RoutedEventArgs e) => Show(view == View.Nudge ? View.Ask : View.Open);
    void Collapse(object s, RoutedEventArgs e) => Show(view == View.Ask ? View.Nudge : View.Run);

    void Show(View next)
    {
        view = next;
        foreach (var (v, panel) in new (View, FrameworkElement)[]
            { (View.Idle, IdleView), (View.Run, RunView), (View.Nudge, NudgeView), (View.Open, OpenView), (View.Ask, AskView), (View.Done, DoneView) })
        {
            panel.Visibility = v == next ? Visibility.Visible : Visibility.Collapsed;
            if (v == next && Motion) panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.3)));
        }
        pet.Mood = next switch { View.Nudge or View.Ask => Mood.Alert, View.Done => Mood.Party, _ => Mood.Normal };
        Refresh();
        var (width, height) = next switch
        {
            View.Open => (350, 196),
            View.Ask => (350, 184),
            View.Done => (350, 156),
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
            case View.Open:
                StartClock.Text = Text.Clock(attendance.State.ActiveStart!.Value);
                break;
            case View.Nudge or View.Ask:
                NudgeText.Text = askingFinish ? "نسيت تنهي الدوام؟" : "نسيت تبدأ الحضور؟";
                NudgeTime.Text = AskClock.Text = Text.Clock(proposal);
                AskTitle.Text = NudgeText.Text;
                AskDetail.Text = askingFinish
                    ? $"دوام {Text.DayName(attendance.State.ActiveStart!.Value)} لسه مفتوح، وآخر نشاط {Text.Clock(attendance.SuggestedFinish())}"
                    : $"الجهاز اتفتح {Text.Clock(attendance.State.FirstSeen!.Value)}، نبدأ من إمتى؟";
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
    public void PlayScene(int scene) => pet.Play(scene % PlayItem.Items.Count);

    void TogglePet(object s, RoutedEventArgs e)
    {
        attendance.State.ShowPet = PetItem.IsChecked;
        ApplyPet();
        Save();
    }

    // The cat needs headroom above the island; without it the island moves back up.
    void ApplyPet()
    {
        bool show = attendance.State.ShowPet;
        PlayItem.IsEnabled = show;
        pet.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Island.Margin = new Thickness(0, show ? Pet.Ground : 6, 0, 0);
    }

    void Quit(object s, RoutedEventArgs e) => Close();

    // ---- Window ----

    void PlaceOnScreen()
    {
        double left = SystemParameters.VirtualScreenLeft, top = SystemParameters.VirtualScreenTop;
        var work = SystemParameters.WorkArea;
        Left = attendance.State.Left ?? work.Left + (work.Width - Width) / 2;
        Top = attendance.State.Top ?? work.Top;
        bool visible = Left >= left - 80 && Left + Width <= left + SystemParameters.VirtualScreenWidth + 80
            && Top >= top - 10 && Top + 100 <= top + SystemParameters.VirtualScreenHeight;
        if (visible) return;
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
        attendance.State.Left = Left;
        attendance.State.Top = Top;
        Save();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size; public uint Tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint window, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint window, int index, int value);

    static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info)
            ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Tick))
            : TimeSpan.Zero;
    }

    void HideFromAltTab()
    {
        const int exStyle = -20, toolWindow = 0x80;
        var handle = new WindowInteropHelper(this).Handle;
        SetWindowLong(handle, exStyle, GetWindowLong(handle, exStyle) | toolWindow);
    }
}
