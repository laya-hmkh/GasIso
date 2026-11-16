using System.IO;
using System.Text.Json;
using System.Windows;

namespace GasISO.LicenseStudio;

/// <summary>پیام‌های راست‌به‌چپ.</summary>
internal static class Ui
{
    private const string Title = "GasISO License Issuer";
    private const MessageBoxOptions Rtl = MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign;

    public static void Info(string text) =>
        MessageBox.Show(text, Title, MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, Rtl);

    public static void Warn(string text) =>
        MessageBox.Show(text, Title, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, Rtl);

    public static void Error(string text) =>
        MessageBox.Show(text, Title, MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, Rtl);

    public static bool Ask(string text, bool defaultYes = false) =>
        MessageBox.Show(text, Title, MessageBoxButton.YesNo, MessageBoxImage.Question,
                        defaultYes ? MessageBoxResult.Yes : MessageBoxResult.No, Rtl) == MessageBoxResult.Yes;
}

/// <summary>
/// تنظیمات پنجره: فقط مسیر کلید خصوصی. <b>رمز هرگز ذخیره نمی‌شود.</b>
/// </summary>
internal sealed class StudioSettings
{
    public string? KeyPath { get; set; }

    private static string PathOf => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GasISO-Issuer", "settings.json");

    public static StudioSettings Load()
    {
        try
        {
            return File.Exists(PathOf)
                ? JsonSerializer.Deserialize<StudioSettings>(File.ReadAllText(PathOf)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf)!);
            File.WriteAllText(PathOf, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // نبودِ تنظیمات فقط یعنی دفعه‌ی بعد پوشه دوباره پرسیده می‌شود.
        }
    }
}
