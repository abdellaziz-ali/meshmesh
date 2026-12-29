using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>Shared look of the small settings windows.</summary>
public abstract class FormWindow : Window
{
    protected readonly StackPanel Layout = new() { Margin = new Thickness(18) };

    protected FormWindow(string title, double width)
    {
        Title = title;
        Width = width; SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true; // or the island would cover it
        MaxHeight = SystemParameters.WorkArea.Height;
        Content = new ScrollViewer { Content = Layout, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    protected void Heading(string text) =>
        Layout.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, Layout.Children.Count == 0 ? 0 : 16, 0, 6) });

    protected static TextBox Field(string text, string name, double width = double.NaN, int max = 60)
    {
        var box = new TextBox { Text = text, MaxLength = max, Width = width, Padding = new Thickness(6, 4, 6, 4) };
        AutomationProperties.SetName(box, name);
        return box;
    }

    protected static StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    protected static TextBlock Label(string text, double width = double.NaN) =>
        new() { Text = text, Width = width, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };

    protected Func<T> Choice<T>(T current, params (T Value, string Text)[] options) where T : struct, Enum
    {
        var buttons = options.Select(o => (o.Value, Button: new RadioButton
        {
            Content = o.Text, GroupName = typeof(T).Name, IsChecked = o.Value.Equals(current), Margin = new Thickness(0, 4, 0, 4),
        })).ToList();
        foreach (var b in buttons) Layout.Children.Add(b.Button);
        return () => buttons.First(b => b.Button.IsChecked == true).Value;
    }

    /// <summary>A list in the order of the enum or of the flag (false, true).</summary>
    protected static ComboBox Pick(int current, string name, double width, params string[] options)
    {
        var list = new ComboBox { ItemsSource = options, SelectedIndex = current, Width = width, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(list, name);
        return list;
    }

    protected static Button Action(string text, RoutedEventHandler onClick)
    {
        var button = new Button { Content = text, MinWidth = 90, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 8, 0) };
        button.Click += onClick;
        return button;
    }
}

/// <summary>What the island does, which screens are used, and who lives on each.</summary>
public class CustomizeWindow : FormWindow
{
    static readonly string[] AnimalNames = ["قطة", "كلبة", "سنجاب", "فار", "أرنب", "تعلب", "باندا"]; // in the order of Species

    public CustomizeWindow(State state, int screens, int home, Action<Blast, string, bool> celebrate) : base("تخصيص", 430)
    {
        Heading("الويدجت بتعمل إيه؟");
        var tool = Choice(state.Tool,
            (Tool.Attendance, "حضور وانصراف"),
            (Tool.Focus, "تركيز وراحة (عدّ تنازلي)"),
            (Tool.Reminders, "تذكيرات (بتعرض أقرب تذكير)"));
        var focus = Field(state.FocusMinutes.ToString(), "دقايق التركيز", 50, 3);
        var rest = Field(state.BreakMinutes.ToString(), "دقايق الراحة", 50, 3);
        Layout.Children.Add(Row(Label("التركيز"), focus, Label("  دقيقة، والراحة"), rest, Label("  دقيقة")));

        Heading($"الشاشات (متوصل {screens})");
        var mode = Choice(state.Screens,
            (ScreenMode.One, "حيوان واحد على شاشة الويدجت بس"),
            (ScreenMode.Roam, "حيوان واحد يتنقّل بين الشاشات"),
            (ScreenMode.Each, "حيوان لكل شاشة، يلعبوا ويتخانقوا مع بعض"));

        Heading("الحيوانات والأسماء");
        var rows = new List<(ComboBox Animal, TextBox Name)>();
        for (int i = 0; i < screens; i++)
        {
            // The island's screen comes first, then the others from left to right.
            int screen = i == 0 ? home : i <= home ? i - 1 : i;
            string label = i == 0 ? "شاشة الويدجت" : $"شاشة {screen + 1} من الشمال";
            var animal = Pick((int)state.AnimalOf(i), "حيوان " + label, 100, AnimalNames);
            var name = Field(state.NameOf(i), "اسم " + label, 130, 14);
            rows.Add((animal, name));
            Layout.Children.Add(Row(Label(label, 130), animal, name));
        }
        // Only the first animal shows unless every screen has its own: say so instead of taking choices that do nothing.
        var alone = new TextBlock { Text = "في الوضع ده بيظهر أول حيوان بس. عشان يظهروا كلهم اختار «حيوان لكل شاشة».", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick, Margin = new Thickness(0, 4, 0, 0) };
        Layout.Children.Add(alone);
        void ShowUsed()
        {
            bool each = mode() == ScreenMode.Each;
            foreach (var row in rows.Skip(1)) row.Animal.IsEnabled = row.Name.IsEnabled = each;
            alone.Visibility = each || rows.Count < 2 ? Visibility.Collapsed : Visibility.Visible;
        }
        Layout.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => ShowUsed()));
        ShowUsed();

        Heading("الاحتفال بالساعات");
        var party = state.Party;
        var blast = Pick((int)party.Blast, "نوع الاحتفال", 230, "من غير احتفال", "ألعاب نارية", "تفجير الشاشة", "مفاجأة (واحدة من الاتنين)");
        var sound = new CheckBox { Content = "بصوت", IsChecked = party.Sound, VerticalAlignment = VerticalAlignment.Center };
        var once = Pick(party.Once ? 1 : 0, "التكرار", 130, "كل", "مرة واحدة بعد");
        var hours = Field(party.Hours.ToString(CultureInfo.InvariantCulture), "عدد الساعات", 50, 5);
        var from = Pick((int)party.From, "الحساب من", 230, "بداية الدوام", "نص الليل (على راس الساعة)");
        Layout.Children.Add(Row(blast, Action("جرّب", (_, _) => celebrate((Blast)blast.SelectedIndex, "تجربة!", sound.IsChecked == true))));
        Layout.Children.Add(Row(once, hours, Label("  ساعة", 60), sound));
        Layout.Children.Add(Row(Label("الحساب من"), from));

        var error = new TextBlock { Foreground = Brushes.Firebrick, Margin = new Thickness(0, 8, 0, 0) };
        Layout.Children.Add(error);
        var save = Action("حفظ", (_, _) =>
        {
            if (!Minutes(focus, out int focusMinutes) || !Minutes(rest, out int restMinutes))
            {
                error.Text = "اكتب عدد دقايق من 1 لـ 600.";
                return;
            }
            if (!double.TryParse(hours.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double every)
                || every is < Party.Least or > Party.Most)
            {
                error.Text = "اكتب عدد ساعات من 0.25 (ربع ساعة) لـ 24.";
                return;
            }
            state.Party = new Party
            {
                Blast = (Blast)blast.SelectedIndex, Hours = every, Once = once.SelectedIndex == 1,
                From = (CountFrom)from.SelectedIndex, Sound = sound.IsChecked == true,
            };
            (state.FocusMinutes, state.BreakMinutes, state.Tool, state.Screens) = (focusMinutes, restMinutes, tool(), mode());
            // Keep the choices made for screens that are not connected now.
            state.Animals = [.. rows.Select(r => (Species)r.Animal.SelectedIndex), .. state.Animals.Skip(rows.Count)];
            state.Names = [.. rows.Select(r => r.Name.Text), .. state.Names.Skip(rows.Count)];
            DialogResult = true;
        });
        save.IsDefault = true;
        var cancel = Action("إلغاء", (_, _) => DialogResult = false);
        cancel.IsCancel = true;
        var buttons = Row(save, cancel);
        buttons.Margin = new Thickness(0, 10, 0, 0);
        Layout.Children.Add(buttons);
    }

    public static bool Minutes(TextBox box, out int value) => int.TryParse(box.Text.Trim(), out value) && value is >= 1 and <= 600;
}
