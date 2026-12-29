using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace AttendanceIsland;

/// <summary>The look of the settings window, and small makers for its parts.</summary>
public static class Look
{
    public const string Ink = "#1F2430", Soft = "#6B7280", Accent = "#2F7D5B", Paper = "#F3F5F8", Edge = "#E1E5EB", Bad = "#C0392B";

    const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style TargetType="Button">
            <Setter Property="Background" Value="#FFFFFF"/><Setter Property="Foreground" Value="#1F2430"/><Setter Property="BorderBrush" Value="#D3D9E2"/>
            <Setter Property="Padding" Value="12,5"/><Setter Property="Margin" Value="0,0,8,0"/><Setter Property="Cursor" Value="Hand"/><Setter Property="VerticalAlignment" Value="Center"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
              <Border x:Name="B" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="7" Padding="{TemplateBinding Padding}">
                <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="Opacity" Value="0.8"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="B" Property="BorderBrush" Value="#2F7D5B"/><Setter TargetName="B" Property="BorderThickness" Value="2"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter TargetName="B" Property="Opacity" Value="0.45"/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="TextBox">
            <Setter Property="Padding" Value="6,4"/><Setter Property="Margin" Value="0,0,8,0"/><Setter Property="BorderBrush" Value="#D3D9E2"/><Setter Property="VerticalAlignment" Value="Center"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox">
              <Border x:Name="B" Background="White" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6"><ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}"/></Border>
              <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="B" Property="BorderThickness" Value="2"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ComboBox">
            <Setter Property="Margin" Value="0,0,8,0"/><Setter Property="VerticalAlignment" Value="Center"/><Setter Property="Cursor" Value="Hand"/><Setter Property="MaxDropDownHeight" Value="340"/><Setter Property="Foreground" Value="#1F2430"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox">
              <Grid>
                <ToggleButton Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}">
                  <ToggleButton.Template><ControlTemplate TargetType="ToggleButton">
                    <Border x:Name="B" Background="White" BorderBrush="#D3D9E2" BorderThickness="1" CornerRadius="6"><Path Data="M 0,0 L 4,4 L 8,0" Stroke="#6B7280" StrokeThickness="1.5" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,9,0"/></Border>
                    <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="Background" Value="#F3F6F9"/></Trigger></ControlTemplate.Triggers>
                  </ControlTemplate></ToggleButton.Template>
                </ToggleButton>
                <Border x:Name="F" IsHitTestVisible="False" CornerRadius="6" BorderThickness="2" BorderBrush="Transparent"/>
                <ContentPresenter IsHitTestVisible="False" Content="{TemplateBinding SelectionBoxItem}" Margin="10,5,24,6" VerticalAlignment="Center"/>
                <Popup x:Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False" Placement="Bottom">
                  <Border Background="White" BorderBrush="#D3D9E2" BorderThickness="1" CornerRadius="6" Padding="3" Margin="0,2,0,0" MinWidth="{TemplateBinding ActualWidth}" MaxHeight="{TemplateBinding MaxDropDownHeight}"><ScrollViewer VerticalScrollBarVisibility="Auto"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer></Border>
                </Popup>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="F" Property="BorderBrush" Value="#2F7D5B"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="CheckBox">
            <Setter Property="Cursor" Value="Hand"/><Setter Property="VerticalAlignment" Value="Center"/><Setter Property="Margin" Value="0,0,12,0"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
              <StackPanel Orientation="Horizontal" Background="Transparent">
                <Border x:Name="T" Width="36" Height="20" CornerRadius="10" Background="#C3CAD5" BorderThickness="2" BorderBrush="Transparent"><Ellipse x:Name="K" Width="12" Height="12" Fill="White" HorizontalAlignment="Left" Margin="2,0"/></Border>
                <ContentPresenter Margin="8,0,0,0" VerticalAlignment="Center"/></StackPanel>
              <ControlTemplate.Triggers>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="T" Property="Background" Value="#2F7D5B"/><Setter TargetName="K" Property="HorizontalAlignment" Value="Right"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="T" Property="BorderBrush" Value="#85B7EB"/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Chip" TargetType="ToggleButton">
            <Setter Property="Cursor" Value="Hand"/><Setter Property="Margin" Value="0,0,6,0"/><Setter Property="Foreground" Value="#1F2430"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton">
              <Border x:Name="B" Background="White" BorderBrush="#D3D9E2" BorderThickness="1" CornerRadius="13" Padding="10,3"><ContentPresenter HorizontalAlignment="Center"/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="B" Property="Background" Value="#DDF1E7"/><Setter TargetName="B" Property="BorderBrush" Value="#2F7D5B"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="B" Property="BorderThickness" Value="2"/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Nav" TargetType="RadioButton">
            <Setter Property="Cursor" Value="Hand"/><Setter Property="Foreground" Value="#1F2430"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
              <Border x:Name="B" Background="Transparent" CornerRadius="8" Padding="12,9" Margin="8,2" BorderThickness="1" BorderBrush="Transparent"><ContentPresenter/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="Background" Value="#EDF0F4"/></Trigger>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="B" Property="Background" Value="#DDF1E7"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="B" Property="BorderBrush" Value="#2F7D5B"/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """;

    public static ResourceDictionary Styles() => (ResourceDictionary)XamlReader.Parse(Xaml);

    public static T Named<T>(this T element, string name) where T : DependencyObject { AutomationProperties.SetName(element, name); return element; }

    public static TextBlock Label(string text, double width = double.NaN) =>
        new() { Text = text, Width = width, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), TextWrapping = TextWrapping.Wrap };

    public static TextBlock Note(string text, string color = Soft) =>
        new() { Text = text, FontSize = 12.5, Foreground = Draw.Paint(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };

    public static TextBlock Title(string text) => new() { Text = text, FontSize = 15.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };

    /// <summary>Wraps to a new line when there is no room.</summary>
    public static WrapPanel Row(params UIElement[] items)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var item in items)
        {
            // Room below as well, for when it wraps. Controls still have the margin of their style to come.
            if (item is FrameworkElement f && f.ReadLocalValue(FrameworkElement.MarginProperty) == DependencyProperty.UnsetValue) f.Margin = new Thickness(0, 2, 8, 2);
            row.Children.Add(item);
        }
        return row;
    }

    public static Border Card(params UIElement[] items)
    {
        var stack = new StackPanel();
        foreach (var item in items) stack.Children.Add(item);
        return new Border { Background = Brushes.White, BorderBrush = Draw.Paint(Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 12), Child = stack };
    }

    public static Button Button(string text, Action onClick, bool main = false)
    {
        var b = new Button { Content = text };
        if (main) (b.Background, b.BorderBrush, b.Foreground) = (Draw.Paint(Accent), Draw.Paint(Accent), Brushes.White);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static CheckBox Switch(string text, bool on, Action<bool> set)
    {
        var box = new CheckBox { Content = text, IsChecked = on };
        box.Click += (_, _) => set(box.IsChecked == true);
        return box;
    }

    public static ComboBox Pick(string name, double width, int current, Action<int> set, params string[] options)
    {
        var list = new ComboBox { ItemsSource = options, SelectedIndex = current, Width = width }.Named(name);
        list.SelectionChanged += (_, _) => { if (list.SelectedIndex >= 0) set(list.SelectedIndex); };
        // Scrolling the page must not change a list the mouse happens to pass over.
        list.PreviewMouseWheel += (_, e) =>
        {
            if (list.IsDropDownOpen) return;
            e.Handled = true;
            (list.Parent as UIElement)?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
        };
        return list;
    }

    /// <summary>Taken when the user leaves the field or presses Enter. Red while it holds something that cannot be used.</summary>
    public static TextBox Field(string name, double width, string text, Func<string, bool> take, int max = 60, bool ltr = false)
    {
        var box = new TextBox { Text = text, Width = width, MaxLength = max, FlowDirection = ltr ? FlowDirection.LeftToRight : FlowDirection.RightToLeft }.Named(name);
        string taken = text;
        void Take()
        {
            if (box.Text == taken) { box.BorderBrush = Draw.Paint("#D3D9E2"); return; }
            string now = box.Text;
            bool good = take(now.Trim());
            if (good) taken = now;
            box.BorderBrush = Draw.Paint(good ? "#D3D9E2" : Bad);
            box.ToolTip = good ? null : "القيمة دي مش مظبوطة، فا لسه شغال بالقديمة: " + taken;
        }
        box.LostKeyboardFocus += (_, _) => Take();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Take(); };
        return box;
    }

    public static ToggleButton Chip(string text, bool on, Action<bool> set, ResourceDictionary styles)
    {
        var chip = new ToggleButton { Content = text, IsChecked = on, Style = (Style)styles["Chip"] };
        chip.Click += (_, _) => set(chip.IsChecked == true);
        return chip;
    }
}
