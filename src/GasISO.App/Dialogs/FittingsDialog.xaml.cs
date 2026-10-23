using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

public partial class FittingsDialog : Window
{
    private readonly FittingCounts _counts;
    private readonly IReadOnlyDictionary<FittingKind, int> _suggested;

    /// <param name="readOnlyReason">اگر سند فقط‌خواندنی است: جدول دیده می‌شود، «تأیید» غیرفعال است.</param>
    public FittingsDialog(FittingCounts counts, IReadOnlyDictionary<FittingKind, int> suggested,
                          string? readOnlyReason = null)
    {
        InitializeComponent();
        _counts = counts;
        _suggested = suggested;

        Load(FittingKind.Elbow, ElbowW, ElbowT, ElbowHint);
        Load(FittingKind.Reducer, ReducerW, ReducerT, ReducerHint);
        Load(FittingKind.Coupling, CouplingW, CouplingT, null);
        Load(FittingKind.Tee, TeeW, TeeT, TeeHint);
        Load(FittingKind.Valve, ValveW, ValveT, ValveHint);

        if (readOnlyReason is not null)
        {
            OkButton.IsEnabled = false;
            OkButton.ToolTip = readOnlyReason;
            Title += " — فقط‌خواندنی";
        }
    }

    private void Load(FittingKind kind, TextBox welded, TextBox threaded, TextBlock? hint)
    {
        var c = _counts[kind];
        welded.Text = c.Welded == 0 ? "" : c.Welded.ToString();
        threaded.Text = c.Threaded == 0 ? "" : c.Threaded.ToString();

        if (hint is not null)
            hint.Text = _suggested.TryGetValue(kind, out var n) ? n.ToString() : "0";
    }

    /// <summary>
    /// پرکردن ستون جوشی با مقادیر برآوردشده. ستون دنده‌ای دست نمی‌خورد چون
    /// تقسیم بین جوشی و دنده‌ای از نقشه قابل تشخیص نیست.
    /// </summary>
    private void OnApplySuggestion(object sender, RoutedEventArgs e)
    {
        Apply(FittingKind.Elbow, ElbowW);
        Apply(FittingKind.Reducer, ReducerW);
        Apply(FittingKind.Tee, TeeW);
        Apply(FittingKind.Valve, ValveW);
    }

    private void Apply(FittingKind kind, TextBox box)
    {
        if (!_suggested.TryGetValue(kind, out var n)) return;
        box.Text = n == 0 ? "" : n.ToString();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Store(FittingKind.Elbow, ElbowW, ElbowT);
        Store(FittingKind.Reducer, ReducerW, ReducerT);
        Store(FittingKind.Coupling, CouplingW, CouplingT);
        Store(FittingKind.Tee, TeeW, TeeT);
        Store(FittingKind.Valve, ValveW, ValveT);

        DialogResult = true;
    }

    private void Store(FittingKind kind, TextBox welded, TextBox threaded)
    {
        var c = _counts[kind];
        c.Welded = ParseCount(welded.Text);
        c.Threaded = ParseCount(threaded.Text);
    }

    /// <summary>ورودی نامعتبر یا منفی صفر در نظر گرفته می‌شود.</summary>
    private static int ParseCount(string s) =>
        int.TryParse(Normalize(s), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
        && v > 0 ? v : 0;

    /// <summary>ارقام فارسی و عربی به لاتین تبدیل می‌شوند.</summary>
    private static string Normalize(string s)
    {
        var chars = s.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '۰' && chars[i] <= '۹') chars[i] = (char)(chars[i] - '۰' + '0');
            else if (chars[i] >= '٠' && chars[i] <= '٩') chars[i] = (char)(chars[i] - '٠' + '0');
        }
        return new string(chars);
    }
}
