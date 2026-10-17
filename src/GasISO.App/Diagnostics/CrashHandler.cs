using System.Windows;
using System.Windows.Threading;
using GasISO.App.Dialogs;
using Serilog;

namespace GasISO.App.Diagnostics;

/// <summary>
/// گرفتن خطاهای مدیریت‌نشده و گزارش آن‌ها به کاربر (FR-28).
/// </summary>
/// <remarks>
/// <b>ترتیب کارها عمدی است: اول نجات کار کاربر، بعد پیام.</b> اگر اول پیام
/// نشان داده شود و کاربر پنجره را ببندد، نقشه‌ی ذخیره‌نشده از بین می‌رود.
/// </remarks>
public sealed class CrashHandler
{
    /// <summary>
    /// تلاش برای ذخیره‌ی اضطراری وضعیت جاری.
    /// برنامه این را تنظیم می‌کند تا گیرنده به مخزن بازیابی دسترسی داشته باشد.
    /// </summary>
    public Func<bool>? EmergencySave { get; set; }

    public void Attach(Application application)
    {
        application.DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainException;
        TaskScheduler.UnobservedTaskException += OnTaskException;
    }

    /// <summary>خطای رشته‌ی رابط کاربری — معمولاً می‌توان پس از آن ادامه داد.</summary>
    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = Report(e.Exception, canContinue: true);
    }

    /// <summary>خطای مهلک — امکان ادامه نیست، فقط نجات کار و اطلاع‌رسانی.</summary>
    private void OnDomainException(object sender, UnhandledExceptionEventArgs e)
    {
        Report(e.ExceptionObject as Exception ?? new Exception("خطای ناشناخته"),
               canContinue: false);
    }

    /// <summary>خطای وظیفه‌ی پس‌زمینه که کسی منتظرش نبوده.</summary>
    private void OnTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }

    /// <returns>درست اگر کاربر خواست ادامه دهد.</returns>
    private bool Report(Exception exception, bool canContinue)
    {
        Log.Fatal(exception, "Unhandled exception (canContinue={CanContinue})", canContinue);

        bool rescued = TryEmergencySave();

        try
        {
            var dialog = new CrashDialog(exception, rescued, canContinue);
            if (Application.Current?.MainWindow is { IsLoaded: true } owner)
                dialog.Owner = owner;

            dialog.ShowDialog();
            return canContinue && dialog.ContinueRequested;
        }
        catch (Exception ex)
        {
            // اگر خودِ پنجره‌ی خطا هم بالا نیامد، دست‌کم چیزی نشان بده.
            Log.Error(ex, "Crash dialog itself failed");
            MessageBox.Show(
                "خطای غیرمنتظره‌ای رخ داد و برنامه باید بسته شود.\n\n" + exception.Message,
                "GasISO", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private bool TryEmergencySave()
    {
        if (EmergencySave is null) return false;
        try
        {
            bool ok = EmergencySave();
            Log.Information("Emergency save {Result}", ok ? "succeeded" : "failed");
            return ok;
        }
        catch (Exception ex)
        {
            // شکست نجات نباید مانع نمایش گزارش خطا شود.
            Log.Error(ex, "Emergency save threw");
            return false;
        }
    }
}
