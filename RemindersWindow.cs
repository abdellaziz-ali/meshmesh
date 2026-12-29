using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace AttendanceIsland;

public class RemindersWindow : FormWindow
{
    static readonly string[] RepeatNames = ["مرة واحدة الساعة", "كل يوم الساعة", "كل كام دقيقة"]; // in the order of Repeat

    readonly StackPanel list = new();
    readonly List<Reminder> reminders;
    readonly Agenda agenda;
    readonly Action save;

    public RemindersWindow(List<Reminder> reminders, Agenda agenda, Action save) : base("التذكيرات", 430)
    {
        (this.reminders, this.agenda, this.save) = (reminders, agenda, save);
        Layout.Children.Add(new ScrollViewer { Content = list, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        Heading("تذكير جديد");
        var text = Field("", "نص التذكير");
        var repeat = new ComboBox { ItemsSource = RepeatNames, SelectedIndex = 0, Width = 150, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(repeat, "التكرار");
        string soon = Text.Clock(DateTime.Now.AddMinutes(30));
        var when = Field(soon, "الوقت أو عدد الدقايق", 70, 5);
        when.FlowDirection = FlowDirection.LeftToRight;
        repeat.SelectionChanged += (_, _) => when.Text = (Repeat)repeat.SelectedIndex == Repeat.Every ? "60" : soon;
        var error = new TextBlock { Foreground = Brushes.Firebrick, VerticalAlignment = VerticalAlignment.Center };
        var add = Action("ضيف", (_, _) =>
        {
            var r = new Reminder { Text = text.Text.Trim(), Repeat = (Repeat)repeat.SelectedIndex };
            bool good;
            if (r.Repeat == Repeat.Every) { good = CustomizeWindow.Minutes(when, out int minutes); r.Minutes = minutes; }
            else { good = TimeSpan.TryParseExact(when.Text.Trim(), @"h\:mm", CultureInfo.InvariantCulture, out var at); r.At = at; }
            error.Text = r.Text == "" ? "اكتب نص التذكير." : good ? "" : r.Repeat == Repeat.Every ? "اكتب عدد دقايق من 1 لـ 600." : "اكتب الوقت زي 14:30.";
            if (error.Text != "") return;
            agenda.Add(r, DateTime.Now);
            save();
            text.Text = "";
            Fill();
        });
        add.IsDefault = true;
        Layout.Children.Add(text);
        var row = Row(repeat, when, add, error);
        row.Margin = new Thickness(0, 8, 0, 0);
        ((FrameworkElement)add).Margin = new Thickness(8, 0, 8, 0);
        Layout.Children.Add(row);
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        Fill();
    }

    void Fill()
    {
        list.Children.Clear();
        if (reminders.Count == 0) list.Children.Add(new TextBlock { Text = "مفيش تذكيرات لسه.", Foreground = Brushes.DimGray });
        foreach (var r in reminders.OrderBy(r => r.NextAt))
        {
            string when = r.Repeat switch
            {
                Repeat.Every => $"كل {r.Minutes} دقيقة، الجاي {Text.Clock(r.NextAt)}",
                Repeat.Daily => $"كل يوم {Text.Clock(DateTime.Today + r.At)}",
                _ => $"{Text.DayName(r.NextAt)} {Text.Clock(r.NextAt)}",
            };
            var delete = Action("امسح", (_, _) => { agenda.Remove(r); save(); Fill(); });
            delete.MinWidth = 60;
            AutomationProperties.SetName(delete, "امسح " + r.Text);
            DockPanel.SetDock(delete, Dock.Right);
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = r.Text, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = when, FontSize = 12, Foreground = Brushes.DimGray });
            list.Children.Add(new DockPanel { Margin = new Thickness(0, 4, 0, 4), Children = { delete, info } });
        }
    }
}
