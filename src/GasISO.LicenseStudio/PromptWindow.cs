using System.Windows;
using System.Windows.Controls;

namespace GasISO.LicenseStudio;

/// <summary>پرسش یک خط متن — برای نام الگو.</summary>
internal static class PromptWindow
{
    public static string? Ask(Window owner, string title, string hint, string initial)
    {
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 8, 0, 0) };
        var ok = new Button { Content = "تأیید", IsDefault = true, Width = 90 };
        var cancel = new Button { Content = "انصراف", IsCancel = true, Width = 90, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { ok, cancel }
        };

        var window = new Window
        {
            Title = title,
            Owner = owner,
            Width = 380,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["AppFont"],
            FontSize = 13,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.DimGray },
                    box,
                    buttons
                }
            }
        };
        ok.Click += (_, _) => window.DialogResult = true;
        window.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };

        return window.ShowDialog() == true ? box.Text : null;
    }
}
