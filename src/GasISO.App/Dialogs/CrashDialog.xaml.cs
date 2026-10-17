using System.Text;
using System.Windows;
using System.Windows.Media;
using GasISO.App.Diagnostics;
using Serilog;

namespace GasISO.App.Dialogs;

/// <summary>گزارش خطای غیرمنتظره به کاربر، با جزئیات قابل ارسال به پشتیبانی.</summary>
public partial class CrashDialog : Window
{
    /// <summary>آیا کاربر خواست کار را ادامه دهد؟</summary>
    public bool ContinueRequested { get; private set; }

    private readonly string _details;

    /// <param name="rescued">آیا ذخیره‌ی اضطراری موفق بود؟</param>
    /// <param name="canContinue">آیا ادامه‌ی کار پس از این خطا ممکن است؟</param>
    public CrashDialog(Exception exception, bool rescued, bool canContinue)
    {
        InitializeComponent();

        _details = BuildDetails(exception);
        DetailsBox.Text = _details;

        // مهم‌ترین چیزی که کاربر باید بداند: کارش از بین رفته یا نه.
        if (rescued)
        {
            RescueBanner.Background = new SolidColorBrush(Color.FromRgb(0xE8, 0xF5, 0xE9));
            RescueText.Text =
                "نقشه‌ی شما به‌صورت اضطراری ذخیره شد. " +
                "دفعه‌ی بعد که برنامه را باز کنید، بازگردانی آن پیشنهاد می‌شود.";
        }
        else
        {
            RescueBanner.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xE0));
            RescueText.Text =
                "ذخیره‌ی اضطراری انجام نشد. اگر پنجره‌ی برنامه هنوز باز است، " +
                "پیش از هر کاری نقشه را با «ذخیره با نام» جای دیگری ذخیره کنید.";
        }

        ContinueButton.IsEnabled = canContinue;
        if (!canContinue)
            ContinueButton.ToolTip = "این خطا اجازه‌ی ادامه‌ی کار را نمی‌دهد.";
    }

    private static string BuildDetails(Exception exception)
    {
        var text = new StringBuilder();
        text.AppendLine($"GasISO {typeof(CrashDialog).Assembly.GetName().Version}");
        text.AppendLine($"OS: {Environment.OSVersion.VersionString} ({(Environment.Is64BitProcess ? "x64" : "x86")})");
        text.AppendLine($".NET: {Environment.Version}");
        text.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var log = AppLog.LatestFile();
        if (log is not null) text.AppendLine($"Log: {log}");

        text.AppendLine();
        text.AppendLine(exception.ToString());
        return text.ToString();
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        ContinueRequested = true;
        Close();
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        ContinueRequested = false;
        Close();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_details);
            MessageBox.Show("جزئیات در کلیپ‌بورد کپی شد.", "GasISO");
        }
        catch (Exception ex)
        {
            // کلیپ‌بورد گاهی توسط برنامه‌ی دیگری قفل است؛ ارزش کرش کردن ندارد.
            Log.Warning(ex, "Clipboard copy failed");
        }
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e) => AppLog.OpenFolder();
}
