using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using static AttendanceIsland.Look;

namespace AttendanceIsland;

/// <summary>Every choice in one place. A change works at once, and can be undone.</summary>
public partial class SettingsWindow : Window
{
    // Each list is in the order of its enum.
    static readonly string[] AnimalNames = ["قطة", "كلبة", "سنجاب", "فار", "أرنب", "تعلب", "باندا", "زرافة", "أسد", "بطريق", "قرد", "فيل"];
    internal static readonly string[] ToolNames = ["حضور وانصراف", "تركيز وراحة (عدّ تنازلي)", "تذكيرات (بتعرض الأقرب)", "ساعة وتاريخ بس", "أذكار"];
    internal static readonly (int Id, string Name)[] ZekrGroups = [(0, "حسب الوقت"), (Azkar.MorningEvening, "الصباح والمساء"), (Azkar.Sleep, "النوم"), (1, "الاستيقاظ من النوم"), (25, "بعد الصلاة"), (Azkar.Praise, "فضل التسبيح والتحميد"), (129, "الاستغفار والتوبة"), (107, "الصلاة على النبي ﷺ"), (34, "الهم والحزن"), (35, "الكرب")];
    static readonly (int Minutes, string Name)[] ZekrTimes = [(0, "لأ"), (15, "كل ربع ساعة"), (30, "كل نص ساعة"), (60, "كل ساعة"), (120, "كل ساعتين"), (180, "كل 3 ساعات")];
    static readonly string[] SkyNames = ["من غير طقس", "شمس", "مطر", "تلج", "هوا", "رعد", "ليل ونجوم", "مفاجأة، بيتغيّر لوحده", "حسب الوقت (شمس وليل)", "طقس مدينتك الحقيقي"];
    static readonly string[] RepeatNames = ["مرة واحدة", "كل يوم", "كل كام دقيقة"];
    static readonly (Tint Tint, string Color, string Name)[] Tints = [(Tint.Green, "#97C459", "أخضر"), (Tint.Blue, "#378ADD", "أزرق"), (Tint.Pink, "#D4537E", "وردي"), (Tint.Amber, "#EF9F27", "برتقالي"), (Tint.Violet, "#7F77DD", "بنفسجي")];
    static readonly DayOfWeek[] Week = Enum.GetValues<DayOfWeek>();

    readonly Hub hub;
    readonly int screens;
    readonly Action<Blast, string, bool> celebrate;
    readonly Updater updater;
    readonly Action install;
    readonly Action<bool> war;
    readonly ResourceDictionary styles = Styles();
    readonly StackPanel page = new() { Margin = new Thickness(20, 16, 20, 16) };
    readonly ScrollViewer scroll;
    readonly List<RadioButton> tabs = [];
    readonly Stack<Action> undo = new();
    readonly Button back;
    readonly (string Name, Action Fill)[] pages;
    int open;
    int filter; // the reminders of one island, or 0 for all
    Reminder? draft, editing;

    public SettingsWindow(Hub hub, int screens, Action<Blast, string, bool> celebrate, Updater updater, Action install, Action<bool> war)
    {
        (this.hub, this.screens, this.celebrate, this.updater, this.install, this.war) = (hub, screens, celebrate, updater, install, war);
        updater.Changed += ShowUpdate;
        Closed += (_, _) => updater.Changed -= ShowUpdate;
        Title = "إعدادات Attendance Island";
        (Width, Height, MinWidth, MinHeight) = (800, Math.Min(680, SystemParameters.WorkArea.Height), 640, 420);
        (FlowDirection, FontFamily, FontSize, Foreground, Background) = (FlowDirection.RightToLeft, new FontFamily("Segoe UI"), 14, Draw.Paint(Ink), Draw.Paint(Paper));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true; // or an island would cover it
        Resources = styles;
        pages = [("الويدجتس", Widgets), ("التذكيرات", Reminders), ("الحضور", AttendancePage), ("الاحتفال", PartyPage), ("الحرب", WarPage), ("البروفايلات", Profiles), .. Gallery.Open ? new (string, Action)[] { ("المشاركة", Sharing) } : [], ("عام", General)];

        var side = new StackPanel { Width = 150, Margin = new Thickness(0, 12, 0, 0) };
        for (int i = 0; i < pages.Length; i++)
        {
            int n = i;
            var tab = new RadioButton { Content = pages[i].Name, Style = (Style)styles["Nav"], GroupName = "Page" };
            tab.Checked += (_, _) => { open = n; draft = editing = null; looked = false; Fill(top: true); };
            tabs.Add(tab);
            side.Children.Add(tab);
        }
        back = Button("تراجع", () => { undo.Pop()(); Fill(); });
        back.ToolTip = "Ctrl+Z";
        var foot = new DockPanel { LastChildFill = false, Margin = new Thickness(20, 8, 20, 10) };
        var note = Note("أي تغيير بيظهر فورًا وبيتحفظ لوحده.");
        note.VerticalAlignment = VerticalAlignment.Center;
        foot.Children.Add(note);
        DockPanel.SetDock(back, Dock.Right);
        foot.Children.Add(back);

        scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var body = new DockPanel();
        var edge = new Border { Background = Brushes.White, BorderBrush = Draw.Paint(AttendanceIsland.Look.Edge), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
        DockPanel.SetDock(edge, Dock.Left);
        DockPanel.SetDock(foot, Dock.Bottom);
        body.Children.Add(edge);
        body.Children.Add(foot);
        body.Children.Add(scroll);
        Content = body;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && undo.Count > 0 && Keyboard.FocusedElement is not TextBox) { undo.Pop()(); Fill(); }
        };
        Closing += (_, _) => Keyboard.ClearFocus(); // takes a field that is still being typed in
        tabs[0].IsChecked = true;
    }

    public void ShowWidget(int id)
    {
        Open(0);
        Dispatcher.BeginInvoke(() => (page.Children[Math.Min(id, page.Children.Count - 1)] as FrameworkElement)?.BringIntoView());
    }

    public void NewReminder(int widget)
    {
        Open(1);
        filter = 0;
        StartDraft(widget);
    }

    /// <summary>The animals changed something themselves.</summary>
    public void Reload() { if (open == 0) Fill(); }

    public void Open(int n) { if (tabs[n].IsChecked == true) Fill(); else tabs[n].IsChecked = true; }

    // ---- Changing and undoing ----

    void Fill(bool top = false)
    {
        page.Children.Clear();
        pages[open].Fill();
        back.IsEnabled = undo.Count > 0;
        if (top) scroll.ScrollToTop();
    }

    /// <param name="rebuild">The islands or animals change, not only their look.</param>
    /// <param name="refill">This window shows other fields after it.</param>
    void Change(Action change, bool rebuild = true, bool refill = false)
    {
        string before = Store.Write(hub.Config);
        change();
        hub.Config.Clean();
        undo.Push(() => { hub.Config = Store.Read<Config>(before)!.Clean(); hub.Change(true); });
        hub.Change(rebuild);
        After(refill);
    }

    void ChangePerson(Action<Settings> change)
    {
        var before = hub.Settings;
        var after = Store.Copy(before);
        change(after);
        hub.Use(after);
        undo.Push(() => { hub.Use(before); hub.Change(false); });
        hub.Change(false);
        After(false);
    }

    void ChangeReminders(Action change, Action reverse)
    {
        change();
        undo.Push(() => { reverse(); hub.Change(false); });
        hub.Change(false);
        After(true);
    }

    void After(bool refill)
    {
        back.IsEnabled = true;
        // Not while the control that changed is still busy with its own event.
        if (refill) Dispatcher.BeginInvoke(() => Fill());
    }

    void Add(params UIElement[] items) { foreach (var item in items) page.Children.Add(item); }

    static bool Minutes(string text, out int value) => int.TryParse(text, out value) && value is >= 1 and <= 600;
    static bool Clock(string text, out TimeSpan time) => TimeSpan.TryParseExact(text, @"h\:mm", CultureInfo.InvariantCulture, out time) && time < TimeSpan.FromDays(1);
    static string Clock(TimeSpan time) => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    string WidgetName(int id) => id == 0 ? "كل الويدجتس" : id == 1 ? "الويدجت الرئيسية" : $"ويدجت {id}";

    // ---- Widgets ----

    void Widgets()
    {
        var all = hub.Config.For(screens);
        Add(Note($"متوصل {screens} {(screens == 1 ? "شاشة" : "شاشات")}، وكل شاشة عليها ويدجت لوحدها. اسحب أي ويدجت عشان تحركها، والرئيسية بتتنقل لأي شاشة."));
        foreach (var w in all) Add(WidgetCard(w, all));
    }

    void TradeMenu(Button at, WidgetConfig w, PetConfig pet, List<WidgetConfig> all)
    {
        var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, PlacementTarget = at };
        foreach (var x in all.Where(x => x.Shown))
            foreach (var other in x.Pets.Where(o => o != pet))
            {
                var item = new MenuItem { Header = $"مع {other.Name} ({AnimalNames[(int)other.Species]}، {WidgetName(x.Id)})" };
                item.Click += (_, _) => Change(() =>
                {
                    int i = w.Pets.IndexOf(pet), j = x.Pets.IndexOf(other);
                    if (i >= 0 && j >= 0) (w.Pets[i], x.Pets[j]) = (other, pet);
                }, refill: true);
                menu.Items.Add(item);
            }
        menu.IsOpen = true;
    }

    Border WidgetCard(WidgetConfig w, List<WidgetConfig> all)
    {
        string whose = " " + WidgetName(w.Id);
        var head = new DockPanel { LastChildFill = false };
        head.Children.Add(Title(WidgetName(w.Id)));
        if (w.Id > 1)
        {
            var shown = Switch("ظاهرة", w.Shown, on => Change(() => w.Shown = on, refill: true));
            DockPanel.SetDock(shown, Dock.Right);
            head.Children.Add(shown);
        }
        if (!w.Shown) return Card(head, Note("مخفية. تذكيراتها بترن على الويدجت الرئيسية."));

        var job = Row(Label("بتعمل إيه", 80), Pick("وظيفة" + whose, 220, (int)w.Tool, i => Change(() => { w.Tool = (Tool)i; if (w.Tool != Tool.Focus) hub.State.Timers.Remove(w.Id); }, refill: true), ToolNames));
        if (w.Tool == Tool.Focus)
        {
            job.Children.Add(Field("دقايق التركيز" + whose, 46, w.FocusMinutes.ToString(), t => { if (!Minutes(t, out int m)) return false; Change(() => w.FocusMinutes = m); return true; }, 3));
            job.Children.Add(Label("د تركيز، و"));
            job.Children.Add(Field("دقايق الراحة" + whose, 46, w.BreakMinutes.ToString(), t => { if (!Minutes(t, out int m)) return false; Change(() => w.BreakMinutes = m); return true; }, 3));
            job.Children.Add(Label("د راحة"));
        }

        var animals = new WrapPanel();
        for (int i = 0; i < w.Pets.Count; i++)
        {
            var pet = w.Pets[i];
            var chip = new StackPanel { Orientation = Orientation.Horizontal };
            chip.Children.Add(Pick($"حيوان {i + 1}{whose}", 88, (int)pet.Species, k => Change(() => pet.Species = (Species)k), AnimalNames));
            chip.Children.Add(Field($"اسم حيوان {i + 1}{whose}", 84, pet.Name, t => { Change(() => pet.Name = t); return true; }, 14));
            if (all.Where(x => x.Shown).Sum(x => x.Pets.Count) > 1)
            {
                var trade = Button("⇄", () => { }).Named("بدّل مكان " + pet.Name);
                (trade.Padding, trade.ToolTip) = (new Thickness(7, 3, 7, 3), "بدّل مكانه مع حيوان تاني");
                trade.Click += (_, _) => TradeMenu(trade, w, pet, all);
                chip.Children.Add(trade);
            }
            var remove = Button("✕", () => Change(() => w.Pets.Remove(pet), refill: true)).Named("شيل " + pet.Name);
            (remove.Padding, remove.Margin) = (new Thickness(7, 3, 7, 3), new Thickness(0));
            chip.Children.Add(remove);
            animals.Children.Add(new Border { Background = Draw.Paint("#F7F9FB"), BorderBrush = Draw.Paint(AttendanceIsland.Look.Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 3, 8, 3), Child = chip });
        }
        if (w.Pets.Count < WidgetConfig.MostPets)
            animals.Children.Add(Button("+ ضيف حيوان", () => Change(() =>
            {
                // Somebody who does not live here yet.
                var free = Enum.GetValues<Species>().Except(w.Pets.Select(p => p.Species)).ToArray();
                var names = Enumerable.Range(0, 8).Select(WidgetConfig.NameFor).Except(hub.Config.Profile.Widgets.SelectMany(x => x.Pets).Select(p => p.Name)).ToArray();
                w.Pets.Add(new PetConfig { Species = free[Random.Shared.Next(free.Length)], Name = names.FirstOrDefault("") });
            }, refill: true)));
        var zoo = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var zooLabel = Label("الحيوانات", 80);
        (zooLabel.VerticalAlignment, zooLabel.Margin) = (VerticalAlignment.Top, new Thickness(0, 12, 8, 0));
        zoo.Children.Add(zooLabel);
        zoo.Children.Add(animals);

        var sky = Row(Label("الطقس", 80), Pick("طقس" + whose, 220, (int)w.Sky, i => Change(() => w.Sky = (SkyMode)i, rebuild: false, refill: true), SkyNames));
        if (all.Count > 1) sky.Children.Add(Button("خليه للكل", () => Change(() => { foreach (var x in hub.Config.Profile.Widgets) x.Sky = w.Sky; }, rebuild: false, refill: true)));
        var parts = new List<UIElement> { head, job, zoo, sky };
        if (w.Sky == SkyMode.Real && hub.Config.City == "") parts.Add(Note("اكتب اسم مدينتك في صفحة «عام» عشان الطقس الحقيقي يشتغل.", Bad));

        if (w.Tool != Tool.Azkar)
            parts.Add(Row(Label("ذكر يظهر", 80), Pick("ذكر يظهر" + whose, 220, Math.Max(0, Array.FindIndex(ZekrTimes, x => x.Minutes == w.ZekrEvery)), i => Change(() => w.ZekrEvery = ZekrTimes[i].Minutes, refill: true), [.. ZekrTimes.Select(x => x.Name)])));
        if (w.ShowsAzkar)
        {
            var azkar = Row(Label("الأذكار", 80), Pick("نوع الأذكار" + whose, 220, Math.Max(0, Array.FindIndex(ZekrGroups, x => x.Id == w.Azkar.Group)), i => Change(() => w.Azkar.Group = ZekrGroups[i].Id, rebuild: false), [.. ZekrGroups.Select(x => x.Name)]));
            if (w.Tool == Tool.Azkar)
            {
                azkar.Children.Add(Label("وغيّر الذكر كل"));
                azkar.Children.Add(Field("دقايق الذكر" + whose, 46, w.Azkar.Minutes.ToString(), t => { if (!Minutes(t, out int m)) return false; Change(() => w.Azkar.Minutes = m, rebuild: false); return true; }, 3));
                azkar.Children.Add(Label("دقيقة"));
            }
            parts.Add(azkar);
            parts.Add(Note("النصوص من حصن المسلم عن طريق hisnmuslim.com، وبيتحفظ منها نسخة على الجهاز عشان تشتغل من غير إنترنت. مفيش أي بيانات بتتبعت عنك."));
            if (hub.Azkar.Problem is { } trouble) parts.Add(Note(trouble, Bad));
        }

        int count = hub.State.Reminders.Count(r => r.Widget == w.Id || r.Widget == 0);
        parts.Add(Row(Label("التذكيرات", 80), Label(count == 0 ? "مفيش" : count.ToString()),
            Button("ضيف تذكير", () => NewReminder(w.Id)), Button("اعرضهم", () => { Open(1); filter = w.Id; Fill(); })));

        var look = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        var colours = Row(Label("اللون", 80));
        foreach (var (tint, color, name) in Tints)
        {
            var dot = new RadioButton { GroupName = "Tint" + w.Id, IsChecked = w.Tint == tint, Margin = new Thickness(0, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center, Content = new Ellipse { Width = 16, Height = 16, Fill = Draw.Paint(color) }, ToolTip = name }.Named(name + whose);
            dot.Checked += (_, _) => Change(() => w.Tint = tint, rebuild: false);
            colours.Children.Add(dot);
        }
        look.Children.Add(colours);
        look.Children.Add(Row([Label("الحجم", 80), .. Sizes(w, whose)]));
        look.Children.Add(Row(Label("الوضوح", 80), Pick("وضوح" + whose, 90, Math.Clamp((int)Math.Round((1 - w.Opacity) / 0.15), 0, 3), i => Change(() => w.Opacity = 1 - i * 0.15, rebuild: false), "100%", "85%", "70%", "55%"),
            Switch("صوت مع التنبيه", w.Sound, on => Change(() => w.Sound = on, rebuild: false)),
            Switch("شريط التقدّم", w.Bar, on => Change(() => w.Bar = on, rebuild: false))));
        parts.Add(new Expander { Header = "الشكل والصوت", Content = look, IsExpanded = opened.Contains(w.Id), Margin = new Thickness(0, 4, 0, 0) });
        ((Expander)parts[^1]).Expanded += (_, _) => opened.Add(w.Id);
        ((Expander)parts[^1]).Collapsed += (_, _) => opened.Remove(w.Id);
        return Card([.. parts]);
    }

    /// <summary>Taken when the user lets go, so one pull is one step to undo.</summary>
    UIElement[] Sizes(WidgetConfig w, string whose)
    {
        var text = Label($"{w.Zoom:0%}", 48);
        var slider = new Slider { Minimum = WidgetConfig.LeastZoom * 100, Maximum = WidgetConfig.MostZoom * 100, Value = Math.Round(w.Zoom * 100), Width = 230, TickFrequency = 1, IsSnapToTickEnabled = true, LargeChange = 10, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }.Named("حجم" + whose);
        bool pulling = false;
        void Take()
        {
            double to = Math.Round(slider.Value / 100, 2);
            if (to != w.Zoom) Change(() => w.Scale = to, rebuild: false);
        }
        slider.ValueChanged += (_, _) => { text.Text = $"{slider.Value / 100:0%}"; if (!pulling) Take(); };
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => pulling = true));
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => { pulling = false; Take(); }));
        return [slider, text, Note("أو اسحب طرف الويدجت بالماوس")];
    }

    readonly HashSet<int> opened = [];

    // ---- Reminders ----

    void StartDraft(int widget)
    {
        (editing, draft) = (null, new Reminder { At = TimeSpan.FromMinutes(Math.Floor(DateTime.Now.AddMinutes(30).TimeOfDay.TotalMinutes)), Minutes = 60, From = new(8, 0, 0), Until = new(16, 0, 0), Widget = widget });
        Fill(top: true);
    }

    void Reminders()
    {
        int widgets = Math.Max(hub.Config.Profile.Widgets.Count, screens);
        if (draft is not null) Add(Editor(draft, widgets));
        else Add(Row(Button("+ تذكير جديد", () => StartDraft(Math.Max(1, filter)), main: true), Label("اعرض"),
            Pick("اعرض تذكيرات", 170, filter, i => { filter = i; Dispatcher.BeginInvoke(() => Fill()); }, ["الكل", .. Enumerable.Range(1, widgets).Select(WidgetName)])));

        var shown = hub.State.Reminders.Where(r => filter == 0 || r.Widget == 0 || r.Widget == filter).OrderBy(r => r.Paused).ThenBy(r => r.NextAt).ToList();
        if (shown.Count == 0) Add(Note("مفيش تذكيرات هنا لسه."));
        foreach (var r in shown.Where(r => r != editing))
        {
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            tools.Children.Add(Switch("", !r.Paused, on => { var next = r.NextAt; ChangeReminders(() => hub.Agenda.Pause(r, !on, DateTime.Now), () => (r.Paused, r.NextAt) = (on, next)); }).Named("شغّال: " + r.Text));
            tools.Children.Add(Button("عدّل", () => { editing = r; draft = Store.Copy(r); Fill(top: true); }).Named("عدّل " + r.Text));
            tools.Children.Add(Button("امسح", () => ChangeReminders(() => hub.Agenda.Remove(r), () => hub.State.Reminders.Add(r))).Named("امسح " + r.Text));
            DockPanel.SetDock(tools, Dock.Right);
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = r.Text, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(Note($"{When(r)} · {WidgetName(r.Widget)}{(r.Paused ? " · موقوف" : "")}"));
            Add(Card(new DockPanel { Opacity = r.Paused ? 0.6 : 1, Children = { tools, info } }));
        }
        if (hub.Config.Quiet.On) Add(Note($"ساعات الهدوء شغالة من {Clock(hub.Config.Quiet.From)} لـ {Clock(hub.Config.Quiet.Until)}: أي تذكير فيها بيستنى لحد ما تخلص."));
    }

    static string When(Reminder r)
    {
        string days = r.Days.Length is 0 or 7 ? "كل يوم" : string.Join("، ", r.Days.Order().Select(DayName));
        return r.Repeat switch
        {
            Repeat.Every => $"كل {r.Minutes} دقيقة، {days}{(r.From < r.Until ? $" من {Clock(r.From)} لـ {Clock(r.Until)}" : "")}{(r.Paused ? "" : $" · الجاي {Text.Clock(r.NextAt)}")}",
            Repeat.Daily => $"{days} الساعة {Clock(r.At)}",
            _ => $"{Text.DayName(r.NextAt)} {Text.Clock(r.NextAt)}",
        };
    }

    static string DayName(DayOfWeek d) => Text.DayName(new DateTime(2023, 1, 1).AddDays((int)d)); // a Sunday

    Border Editor(Reminder r, int widgets)
    {
        string text = r.Text, at = Clock(r.At), minutes = r.Minutes.ToString(), from = Clock(r.From), until = Clock(r.Until);
        TextBox Free(string name, double width, string now, Action<string> set, int max = 5, bool ltr = true)
        {
            var box = new TextBox { Text = now, Width = width, MaxLength = max, FlowDirection = ltr ? FlowDirection.LeftToRight : FlowDirection.RightToLeft }.Named(name);
            box.TextChanged += (_, _) => set(box.Text.Trim());
            return box;
        }
        var words = Free("نص التذكير", 400, text, t => text = t, 60, ltr: false);
        words.Loaded += (_, _) => words.Focus();
        var error = Note("", Bad);

        var once = Row(Label("الساعة", 80), Free("الساعة", 64, at, t => at = t));
        var every = Row(Label("كل", 80), Free("عدد الدقايق", 54, minutes, t => minutes = t, 3), Label("دقيقة، من"), Free("من الساعة", 64, from, t => from = t), Label("لـ"), Free("لحد الساعة", 64, until, t => until = t), Note("(نفس الوقت في الاتنين = اليوم كله)"));
        var days = Row(Label("الأيام", 80));
        foreach (var d in Week)
            days.Children.Add(Chip(DayName(d), r.Days.Length == 0 || r.Days.Contains(d), on =>
            {
                var set = (r.Days.Length == 0 ? Week : r.Days).ToHashSet();
                if (on) set.Add(d); else set.Remove(d);
                r.Days = [.. set];
                none = set.Count == 0;
            }, styles));
        none = false;
        void Show()
        {
            once.Visibility = r.Repeat == Repeat.Every ? Visibility.Collapsed : Visibility.Visible;
            every.Visibility = r.Repeat == Repeat.Every ? Visibility.Visible : Visibility.Collapsed;
            days.Visibility = r.Repeat == Repeat.Once ? Visibility.Collapsed : Visibility.Visible;
        }
        var repeat = Row(Label("التكرار", 80), Pick("التكرار", 150, (int)r.Repeat, i => { r.Repeat = (Repeat)i; Show(); }, RepeatNames),
            Label("يرن على"), Pick("يرن على", 170, Math.Min(r.Widget, widgets), i => r.Widget = i, [.. Enumerable.Range(0, widgets + 1).Select(WidgetName)]));
        Show();

        var save = Button(editing is null ? "ضيف" : "احفظ", () =>
        {
            TimeSpan t1 = r.At, t2 = r.From, t3 = r.Until;
            int m = r.Minutes;
            error.Text = text == "" ? "اكتب نص التذكير."
                : r.Repeat != Repeat.Every && !Clock(at, out t1) ? "اكتب الوقت زي 14:30."
                : r.Repeat == Repeat.Every && !Minutes(minutes, out m) ? "اكتب عدد دقايق من 1 لـ 600."
                : r.Repeat == Repeat.Every && (!Clock(from, out t2) || !Clock(until, out t3)) ? "اكتب الساعات زي 8:00 و16:00."
                : r.Repeat == Repeat.Every && t2 > t3 ? "ساعة البداية لازم تبقى قبل النهاية."
                : r.Repeat != Repeat.Once && none ? "اختار يوم واحد على الأقل." : "";
            if (error.Text != "") return;
            (r.Text, r.At, r.Minutes, r.From, r.Until) = (text, t1, m, t2, t3);
            if (r.Days.Length == 7) r.Days = [];
            Agenda.Schedule(r, DateTime.Now);
            r.Paused = false;
            var old = editing;
            draft = editing = null;
            var list = hub.State.Reminders;
            ChangeReminders(() => { if (old is not null) list.Remove(old); list.Add(r); }, () => { list.Remove(r); if (old is not null) list.Add(old); });
        }, main: true);
        save.IsDefault = true;
        return Card(Title(editing is null ? "تذكير جديد" : "تعديل التذكير"), Row(Label("النص", 80), words), repeat, once, every, days, error,
            Row(save, Button("إلغاء", () => { draft = editing = null; Fill(); })));
    }

    bool none; // no day is chosen in the editor

    // ---- Attendance ----

    void AttendancePage()
    {
        var s = hub.Settings;
        var days = Row(Label("أيام الشغل", 110));
        foreach (var d in Week)
            days.Children.Add(Chip(DayName(d), s.WorkDays.Contains(d), on => ChangePerson(x => x.WorkDays = [.. on ? x.WorkDays.Append(d).Distinct().Order() : x.WorkDays.Where(y => y != d)]), styles));
        Add(Card(Title("التذكير بالحضور"), days,
            Row(Label("يفكّرك من", 110), Field("بداية التذكير", 64, Clock(s.RemindFrom), t => { if (!Clock(t, out var v)) return false; ChangePerson(x => x.RemindFrom = v); return true; }, 5, true),
                Label("لـ"), Field("نهاية التذكير", 64, Clock(s.RemindUntil), t => { if (!Clock(t, out var v)) return false; ChangePerson(x => x.RemindUntil = v); return true; }, 5, true)),
            Row(Label("بعد فتح الجهاز بـ", 110), Field("دقايق قبل التذكير", 50, s.RemindAfterMinutes.ToString(), t => { if (!Minutes(t, out int m)) return false; ChangePerson(x => x.RemindAfterMinutes = m); return true; }, 3), Label("دقيقة")),
            Note("بيشتغل لو فيه ويدجت وظيفتها حضور وانصراف.")));
        Add(Card(Title("شريط التقدّم"),
            Row(Label("الدوام الكامل", 110), Field("ساعات الدوام", 54, s.ShiftHours.ToString(CultureInfo.InvariantCulture), t =>
            {
                if (!double.TryParse(t.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double h) || h is < 0.5 or > 24) return false;
                ChangePerson(x => x.ShiftHours = h);
                return true;
            }, 5), Label("ساعة (من 0.5 لـ 24)")),
            Note("الشريط في ويدجت الحضور بيتملي لما تكمّل الساعات دي في اليوم.")));
        Add(Card(Title("بيانات ملف Excel"),
            Row(Label("الاسم", 110), Field("الاسم", 260, s.EmployeeName, t => { ChangePerson(x => x.EmployeeName = t); return true; })),
            Row(Label("QID", 110), Field("QID", 160, s.Qid, t => { ChangePerson(x => x.Qid = t); return true; }, 20, true)),
            Note("بيتكتبوا في الملف اللي بتصدّره بس، وعمرهم ما بيطلعوا مع البروفايلات."),
            Row(Button("السجل", () => new LogWindow(hub.Attendance.Days()) { Owner = this }.Show()), Button("تصدير Excel", () => MainWindow.Export(hub)))));
    }

    // ---- Celebration ----

    void PartyPage()
    {
        Party P() => hub.Config.Party;
        Add(Card(Title("الاحتفال بالساعات"),
            Row(Label("النوع", 80), Pick("نوع الاحتفال", 220, (int)P().Blast, i => Change(() => P().Blast = (Blast)i, rebuild: false), "من غير احتفال", "ألعاب نارية", "تفجير الشاشة", "مفاجأة (واحدة من الاتنين)"),
                Button("جرّب", () => celebrate(P().Blast, "تجربة!", P().Sound))),
            Row(Label("الموعد", 80), Pick("التكرار", 130, P().Once ? 1 : 0, i => Change(() => P().Once = i == 1, rebuild: false), "كل", "مرة واحدة بعد"),
                Field("عدد الساعات", 54, P().Hours.ToString(CultureInfo.InvariantCulture), t =>
                {
                    if (!double.TryParse(t.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double h) || h is < Party.Least or > Party.Most) return false;
                    Change(() => P().Hours = h, rebuild: false);
                    return true;
                }, 5), Label("ساعة (من 0.25 لـ 24)")),
            Row(Label("الحساب من", 80), Pick("الحساب من", 220, (int)P().From, i => Change(() => P().From = (CountFrom)i, rebuild: false), "بداية الدوام", "نص الليل (على راس الساعة)")),
            Row(Switch("بصوت", P().Sound, on => Change(() => P().Sound = on, rebuild: false)))));
    }

    // ---- Profiles ----

    void Profiles()
    {
        Add(Note("البروفايل بيحفظ الويدجتس ووظايفها وشكلها وحيواناتها. سجل الحضور والتذكيرات بيفضلوا زي ما هم لما تبدّل."));
        for (int i = 0; i < hub.Config.Profiles.Count; i++)
        {
            int n = i;
            var p = hub.Config.Profiles[i];
            bool active = i == hub.Config.Active;
            var row = Row(Field("اسم البروفايل", 170, p.Name, t => { if (t == "") return false; Change(() => p.Name = t, rebuild: false); return true; }, 24));
            if (active) row.Children.Add(Label("شغّال دلوقتي ✓"));
            else
            {
                row.Children.Add(Button("شغّله", () => { hub.Backup(); Change(() => hub.Config.Active = n, refill: true); }, main: true));
                row.Children.Add(Button("امسح", () => Change(() => { var now = hub.Config.Profile; hub.Config.Profiles.Remove(p); hub.Config.Active = hub.Config.Profiles.IndexOf(now); }, refill: true)).Named("امسح " + p.Name));
            }
            Add(Card(row));
        }
        Add(Row(Button("+ بروفايل جديد من الحالي", () => Change(() =>
        {
            var copy = Store.Copy(hub.Config.Profile);
            copy.Name = $"بروفايل {hub.Config.Profiles.Count + 1}";
            hub.Config.Profiles.Add(copy);
            hub.Config.Active = hub.Config.Profiles.Count - 1;
        }, refill: true), main: true)));
        Add(Card(Title("نقل الإعدادات"), Note("الملف فيه البروفايلات والاحتفال وساعات الهدوء والحرب. مفيهوش اسمك ولا QID ولا المدينة ولا السجل ولا التذكيرات."),
            Row(Button("تصدير", Export), Button("استيراد", Import))));
    }

    void Export()
    {
        var dialog = new SaveFileDialog { Filter = "إعدادات|*.json", FileName = "Attendance Island settings.json" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, hub.Config.Export()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, "الملف ما اتحفظش.\n" + e.Message, Title); }
    }

    void Import()
    {
        var dialog = new OpenFileDialog { Filter = "إعدادات|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        string text;
        try { text = File.ReadAllText(dialog.FileName); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, "مش قادر أفتح الملف.\n" + e.Message, Title); return; }
        if (Config.Import(text) is not { } config) { MessageBox.Show(this, "ده مش ملف إعدادات بتاع الويدجت.", Title); return; }
        hub.Backup();
        config.City = hub.Config.City;
        Change(() => hub.Config = config, refill: true);
    }

    // ---- General ----

    void General()
    {
        var c = hub.Config;
        Add(Card(Title("التشغيل"), Row(Switch("تشغيل مع ويندوز", App.Autostart, on => App.Autostart = on)),
            Row(Switch("إظهار الحيوانات", c.ShowPets, on => Change(() => hub.Config.ShowPets = on))),
            Row(Switch("حيوانات مجسّمة 3D", c.Solid, on => Change(() => hub.Config.Solid = on))),
            Row(Switch("الحيوانات تبدّل أماكنها لوحدها", c.Trades, on => Change(() => hub.Config.Trades = on, rebuild: false)))));
        Add(Card(Title("مشاركة الشاشة"), Row(Switch("إخفاء الويدجت عن مشاركة الشاشة", c.HideFromCapture, on => Change(() => hub.Config.HideFromCapture = on, rebuild: false))),
            Note("إنت بس اللي بتشوفه. مش هيظهر في الاجتماعات ولا في تسجيل الشاشة ولا في الـ screenshots.")));
        Add(Card(Title("ساعات الهدوء"), Row(Switch("التذكيرات تستنى لحد ما تخلص", c.Quiet.On, on => Change(() => hub.Config.Quiet.On = on, rebuild: false))),
            Row(Label("من"), Field("بداية الهدوء", 64, Clock(c.Quiet.From), t => { if (!Clock(t, out var v)) return false; Change(() => hub.Config.Quiet.From = v, rebuild: false); return true; }, 5, true),
                Label("لـ"), Field("نهاية الهدوء", 64, Clock(c.Quiet.Until), t => { if (!Clock(t, out var v)) return false; Change(() => hub.Config.Quiet.Until = v, rebuild: false); return true; }, 5, true))));
        var city = Card(Title("الطقس الحقيقي"), Row(Label("مدينتك"), Field("المدينة", 200, c.City, t => { Change(() => hub.Config.City = t, rebuild: false); return true; })),
            Note("مقفول إلا لو اخترت «طقس مدينتك الحقيقي» لويدجت. ساعتها اسم المدينة بيتبعت لخدمة open-meteo.com على الإنترنت كل نص ساعة تقريبًا، ومفيش أي حاجة تانية بتتبعت."));
        if (RealSky.Problem is { } problem) ((StackPanel)city.Child).Children.Add(Note(problem, Bad));
        Add(city);
        updates.Children.Clear();
        (updates.Parent as Panel)?.Children.Remove(updates);
        Add(Card(Title("التحديثات"), Row(Switch("تحديث تلقائي", c.AutoUpdate, on => Change(() => hub.Config.AutoUpdate = on, rebuild: false))), updates,
            Note("مرة كل يوم بيسأل GitHub عن نسخة جديدة وينزّلها، ويركّبها وإنت بعيد عن الجهاز. مفيش أي بيانات بتتبعت عنك، وسجلك وإعداداتك بيفضلوا مكانهم.")));
        ShowUpdate();
    }

    readonly StackPanel updates = new();

    void ShowUpdate()
    {
        updates.Children.Clear();
        updates.Children.Add(Row(Label($"النسخة {Updater.Current.ToString(3)}"),
            updater.Ready is { } tag ? Button($"ركّب {tag.TrimStart('v')} دلوقتي", install, main: true) : Button("شوف فيه تحديث", () => _ = updater.Check(asked: true))));
        if (updater.Status != "") updates.Children.Add(Note(updater.Status));
    }
}
