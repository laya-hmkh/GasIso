using System.IO;
using System.Windows;
using GasISO.App.Diagnostics;
using GasISO.App.Export;
using GasISO.App.Localization;
using GasISO.Domain.Persistence;

namespace GasISO.App;

public partial class App : Application
{
    /// <summary>در دسترس پنجره‌ی اصلی تا تابع ذخیره‌ی اضطراری را وصل کند.</summary>
    public CrashHandler CrashHandler { get; } = new();

    /// <summary>
    /// مسیر نقشه‌ای که با آرگومان خط فرمان داده شده — وقتی کاربر روی یک فایل
    /// <c>.giso</c> دوبار کلیک می‌کند، ویندوز مسیرش را این‌طور می‌فرستد.
    /// </summary>
    public string? StartupFile { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        // لاگ پیش از هر چیز راه بیفتد تا خطاهای همان لحظه‌ی راه‌اندازی هم ثبت شوند.
        AppLog.Initialize();
        CrashHandler.Attach(this);

        // قلم رابط کاربری یک‌بار حل و به‌صورت منبع سراسری اعلام می‌شود،
        // تا همه‌ی پنجره‌ها از یک جا تغذیه کنند.
        Resources["AppFont"] = FontCatalog.ResolveUiFamily();

        // زبان پیش از ساخته شدن پنجره‌ها بارگذاری می‌شود تا از همان ابتدا درست باشد.
        Loc.Current.Initialize();

        StartupFile = e.Args.FirstOrDefault(a =>
            a.EndsWith(GisoFile.Extension, StringComparison.OrdinalIgnoreCase)
            && File.Exists(a));

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Shutdown();
        base.OnExit(e);
    }
}
