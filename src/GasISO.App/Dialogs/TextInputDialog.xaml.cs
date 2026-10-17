using System.Windows;

namespace GasISO.App.Dialogs;

/// <summary>پرسش یک خط متن از کاربر — برای متن‌های روی پلان.</summary>
public partial class TextInputDialog : Window
{
    public string Value { get; private set; } = "";

    public TextInputDialog(string title, string prompt, string initial = "")
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
        InputBox.Text = initial;
        InputBox.SelectAll();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Value = InputBox.Text;
        DialogResult = true;
    }
}
