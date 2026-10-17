using System.IO;
using Serilog;
using Serilog.Events;

namespace GasISO.App.Diagnostics;

/// <summary>
/// راه‌اندازی لاگ‌گیری ساخت‌یافته‌ی برنامه (NFR-10).
/// </summary>
/// <remarks>
/// لاگ‌ها روزانه در پوشه‌ی کاربر نوشته می‌شوند و پس از چند روز خودکار پاک
/// می‌شوند، تا روی رایانه‌ی مشتری بی‌رویه بزرگ نشوند.
/// </remarks>
public static class AppLog
{
    /// <summary>تعداد روزهایی که لاگ نگه داشته می‌شود.</summary>
    public const int RetainedDays = 14;

    /// <summary>پوشه‌ی لاگ‌ها.</summary>
    public static string Directory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "logs");

    public static void Initialize()
    {
        System.IO.Directory.CreateDirectory(Directory);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(Directory, "gasiso-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedDays,
                restrictedToMinimumLevel: LogEventLevel.Information,
                // زمان محلی با ترتیب ثابت، تا خواندن لاگ توسط پشتیبانی ساده باشد.
                outputTemplate:
                    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
                shared: true)
            .CreateLogger();

        var version = typeof(AppLog).Assembly.GetName().Version?.ToString() ?? "?";
        Log.Information("=== GasISO {Version} started on {OS} ===",
            version, Environment.OSVersion.VersionString);
    }

    public static void Shutdown()
    {
        Log.Information("=== GasISO closed ===");
        Log.CloseAndFlush();
    }

    /// <summary>مسیر تازه‌ترین فایل لاگ، برای نمایش یا پیوست کردن به گزارش خطا.</summary>
    public static string? LatestFile()
    {
        try
        {
            return new DirectoryInfo(Directory)
                .GetFiles("gasiso-*.log")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault()?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>باز کردن پوشه‌ی لاگ‌ها در ویندوز اکسپلورر.</summary>
    public static void OpenFolder()
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(Directory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open log folder");
        }
    }
}
