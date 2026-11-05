using System.Windows;
using System.Windows.Threading;

namespace GasISO.LicenseStudio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // خطای پیش‌بینی‌نشده نباید پنجره را بی‌صدا ببندد — صاحب نرم‌افزار باید پیامش را ببیند.
        DispatcherUnhandledException += (_, args) =>
        {
            Ui.Error("خطای پیش‌بینی‌نشده:\n" + args.Exception.Message);
            args.Handled = true;
        };
        base.OnStartup(e);
    }
}
