using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace AttendanceIsland;

public class LogWindow : Window
{
    record Row(string Day, string Date, string First, string Last, string Worked);

    public LogWindow(List<DaySummary> days)
    {
        Title = "سجل الحضور والانصراف";
        Width = 560; Height = 460;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var month = days.Where(d => d.Date.Year == DateTime.Today.Year && d.Date.Month == DateTime.Today.Month).ToList();
        var total = new TextBlock
        {
            Margin = new Thickness(14),
            Text = $"الشهر ده: {month.Count} يوم، {Text.Duration(TimeSpan.FromTicks(month.Sum(d => d.Worked.Ticks)))}",
        };
        var grid = new GridView();
        foreach (var (title, path, width) in new[]
            { ("اليوم", "Day", 90), ("التاريخ", "Date", 110), ("الحضور", "First", 80), ("الانصراف", "Last", 80), ("المدة", "Worked", 160) })
            grid.Columns.Add(new GridViewColumn { Header = title, Width = width, DisplayMemberBinding = new Binding(path) });

        var list = new ListView
        {
            View = grid,
            BorderThickness = new Thickness(0),
            ItemsSource = days.AsEnumerable().Reverse()
                .Select(d => new Row(Text.DayName(d.Date), Text.Date(d.Date), Text.Clock(d.First), Text.Clock(d.Last), Text.Duration(d.Worked)))
                .ToList(),
        };
        var layout = new DockPanel();
        DockPanel.SetDock(total, Dock.Top);
        layout.Children.Add(total);
        layout.Children.Add(list);
        Content = layout;
    }
}
