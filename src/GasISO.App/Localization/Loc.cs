using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Serilog;

namespace GasISO.App.Localization;

/// <summary>زبان‌های پشتیبانی‌شده‌ی رابط کاربری.</summary>
public enum AppLanguage
{
    /// <summary>فارسی، راست‌به‌چپ</summary>
    Persian,
    /// <summary>English, left-to-right</summary>
    English
}

/// <summary>
/// مخزن متن‌های رابط کاربری و تعویض زنده‌ی زبان.
/// </summary>
/// <remarks>
/// تعویض زبان <b>بدون راه‌اندازی مجدد</b> انجام می‌شود: همه‌ی متن‌ها به نمایه‌ی
/// این کلاس بایند می‌شوند و با اعلام تغییرِ <c>Item[]</c>، وردست بایندینگ WPF
/// همه را یک‌جا تازه می‌کند.
/// <para>
/// متن‌ها در <c>assets/lang/fa.json</c> و <c>en.json</c> نگه‌داری می‌شوند تا
/// ویرایش و افزودنشان بدون کامپایل دوباره ممکن باشد.
/// </para>
/// </remarks>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Current { get; } = new();

    private Dictionary<string, string> _strings = [];
    private AppLanguage _language = AppLanguage.Persian;

    private Loc() { }

    /// <summary>پوشه‌ی فایل‌های زبان، کنار فایل اجرایی.</summary>
    public static string Directory { get; } =
        Path.Combine(AppContext.BaseDirectory, "assets", "lang");

    /// <summary>مسیر ذخیره‌ی انتخاب کاربر.</summary>
    private static string SettingPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "language.txt");

    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value && _strings.Count > 0) return;
            _language = value;
            Load(value);

            // اعلام تغییر نمایه، همه‌ی بایندینگ‌های متن را تازه می‌کند.
            Raise("Item[]");
            Raise(nameof(Language));
            Raise(nameof(FlowDirection));
            Raise(nameof(IsPersian));
        }
    }

    /// <summary>جهت چیدمان رابط، متناسب با زبان جاری.</summary>
    public FlowDirection FlowDirection =>
        _language == AppLanguage.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public bool IsPersian => _language == AppLanguage.Persian;

    /// <summary>
    /// متن متناظر با کلید. اگر کلید نباشد، خودِ کلید برگردانده می‌شود تا
    /// کمبود در رابط <b>دیده شود</b>، نه اینکه بی‌صدا خالی بماند.
    /// </summary>
    public string this[string key] =>
        _strings.TryGetValue(key, out var value) ? value : $"[{key}]";

    /// <summary>دسترسی کوتاه برای کد پشت صحنه.</summary>
    public static string T(string key) => Current[key];

    /// <summary>متن با جای‌گذاری پارامتر، مانند <c>string.Format</c>.</summary>
    public static string T(string key, params object?[] args)
    {
        try
        {
            return string.Format(Current[key], args);
        }
        catch (FormatException)
        {
            return Current[key];
        }
    }

    private void Load(AppLanguage language)
    {
        var file = Path.Combine(Directory, language == AppLanguage.Persian ? "fa.json" : "en.json");
        try
        {
            var json = File.ReadAllText(file);
            _strings = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
            Log.Information("Language {Lang}: {Count} strings", language, _strings.Count);
        }
        catch (Exception ex) when (ex is IOException or JsonException
                                      or UnauthorizedAccessException)
        {
            // نبودِ فایل زبان نباید برنامه را از کار بیندازد؛ کلیدها نمایش
            // داده می‌شوند که خودش نشانه‌ی روشن مشکل است.
            Log.Error(ex, "Could not load language file {File}", file);
            _strings = [];
        }
    }

    /// <summary>بارگذاری زبان ذخیره‌شده، یا فارسی به‌عنوان پیش‌فرض.</summary>
    public void Initialize()
    {
        var saved = AppLanguage.Persian;
        try
        {
            if (File.Exists(SettingPath) &&
                Enum.TryParse<AppLanguage>(File.ReadAllText(SettingPath).Trim(), out var parsed))
                saved = parsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not read saved language");
        }
        Language = saved;
    }

    /// <summary>ذخیره‌ی انتخاب کاربر برای اجرای بعدی.</summary>
    public void SaveChoice()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingPath);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            File.WriteAllText(SettingPath, _language.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not save language choice");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
