using System.IO;
using System.Management;
using GasISO.Domain.Licensing;
using Microsoft.Win32;
using Serilog;

namespace GasISO.App.Licensing;

/// <summary>خواندن اجزای خام اثرانگشت دستگاه از ویندوز.</summary>
/// <remarks>
/// ریاضیِ اثرانگشت و قاعده‌ی «دو از سه» در لایه‌ی دامنه است
/// (<see cref="MachineFingerprint"/>)؛ اینجا فقط خواندن است.
/// <para>
/// هر جزء جداگانه در <c>try</c> است: اگر WMI روی یک دستگاه خراب باشد (که روی
/// ویندوزهای دستکاری‌شده پیش می‌آید)، آن جزء «خوانده نشد» می‌شود و بقیه کار
/// می‌کنند. برنامه هرگز به‌خاطر نخواندن یک سریال باز نشدن را تجربه نمی‌کند.
/// </para>
/// </remarks>
internal static class WindowsMachineInfo
{
    public static MachineFingerprint Read() => new(
        MachineGuid(),
        Wmi("Win32_BaseBoard", "SerialNumber"),
        Wmi("Win32_Processor", "ProcessorId"));

    /// <summary>شناسه‌ی نصب ویندوز — با نصب دوباره‌ی ویندوز عوض می‌شود.</summary>
    /// <remarks>
    /// نمای ۶۴ بیتی رجیستری صریحاً خوانده می‌شود: برنامه‌ی ۳۲ بیتی بدون آن به
    /// شاخه‌ی WOW6432Node می‌رسد که این مقدار را ندارد.
    /// </remarks>
    private static string? MachineGuid()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            return key?.GetValue("MachineGuid") as string;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Warning(ex, "Could not read MachineGuid");
            return null;
        }
    }

    private static string? Wmi(string wmiClass, string property)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher($"SELECT {property} FROM {wmiClass}");
            foreach (var item in searcher.Get())
            {
                using (item)
                {
                    if (item[property]?.ToString() is { Length: > 0 } value && !string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }
        }
        catch (Exception ex) when (ex is ManagementException or System.Runtime.InteropServices.COMException
                                      or UnauthorizedAccessException or TypeInitializationException)
        {
            Log.Warning(ex, "WMI read failed for {Class}.{Property}", wmiClass, property);
        }
        return null;
    }
}
