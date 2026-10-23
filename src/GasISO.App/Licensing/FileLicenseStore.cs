using System.IO;
using System.Text;
using GasISO.Domain.Licensing;
using Microsoft.Win32;

namespace GasISO.App.Licensing;

/// <summary>
/// نگهداری وضعیت لایسنس روی دیسک و رجیستری.
/// </summary>
/// <remarks>
/// <b>سه جای جدا، عمداً:</b>
/// <list type="bullet">
/// <item>لایسنس و دفتر مصرف — <c>%AppData%\GasISO\license\</c></item>
/// <item>آینه‌ی دفتر — رجیستری <c>HKCU\Software\GasISO\State</c></item>
/// <item>رکورد ساعت — <c>%LocalAppData%\GasISO\</c></item>
/// </list>
/// کسی که پوشه‌ی GasISO را پاک کند تا سهمیه برگردد، آینه و ساعت را جا گذاشته و
/// دستکاری گرفته می‌شود. تنها راه دور زدن، پاک کردن هر سه با هم است — که حد
/// پذیرفته‌شده‌ی گام ۱ است.
/// <para>
/// هر نوشتن، اتمی است (فایل موقت و جابه‌جایی) — همان قاعده‌ی فایل نقشه. نیم‌نوشته
/// ماندن دفتر در قطع برق، زنجیره را می‌شکست و مشتری را «دستکاری‌شده» قفل می‌کرد.
/// </para>
/// </remarks>
internal sealed class FileLicenseStore : ILicenseStore
{
    private const string MirrorKey = @"Software\GasISO\State";

    private static readonly string Roaming = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GasISO", "license");

    private static readonly string Local = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GasISO");

    /// <summary>مسیر فایل لایسنس نصب‌شده — برای نمایش در پنجره‌ی لایسنس.</summary>
    public static string LicensePath => Path.Combine(Roaming, "license" + LicenseCodec.LicenseExtension);

    private static string LedgerPath(Guid c) => Path.Combine(Roaming, $"usage-{c:N}.log");
    private static string ClockPath(Guid c) => Path.Combine(Local, $"state-{c:N}.dat");

    public string? ReadLicense() => ReadFile(LicensePath);
    public void WriteLicense(string text) => WriteAtomic(LicensePath, text);

    public IReadOnlyList<string> ReadLedger(Guid customerId) =>
        ReadFile(LedgerPath(customerId)) is { } text
            ? text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

    /// <summary>
    /// افزودن یک ردیف — با بازنویسی اتمی کل فایل، نه افزودن به ته آن.
    /// </summary>
    /// <remarks>
    /// <c>AppendAllText</c> در قطع برق می‌تواند نیم‌سطر بنویسد. دفتر کوچک است
    /// (حداکثر چند صد سطر در سال)، پس بازنویسی کامل ارزان است و ایمن.
    /// </remarks>
    public void AppendLedger(Guid customerId, string line)
    {
        var lines = ReadLedger(customerId).Append(line);
        WriteAtomic(LedgerPath(customerId), string.Join('\n', lines) + "\n");
    }

    public string? ReadMirror(Guid customerId)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(MirrorKey);
            return key?.GetValue(customerId.ToString("N")) as string;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            throw new LicenseException("خواندن اطلاعات لایسنس از رجیستری ممکن نشد.", ex);
        }
    }

    public void WriteMirror(Guid customerId, string text)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(MirrorKey);
            key.SetValue(customerId.ToString("N"), text, RegistryValueKind.String);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            throw new LicenseException("نوشتن اطلاعات لایسنس در رجیستری ممکن نشد.", ex);
        }
    }

    public string? ReadClock(Guid customerId) => ReadFile(ClockPath(customerId));
    public void WriteClock(Guid customerId, string text) => WriteAtomic(ClockPath(customerId), text);

    // ==================== کمکی ====================

    private static string? ReadFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LicenseException($"خواندن اطلاعات لایسنس ممکن نشد:\n{ex.Message}", ex);
        }
    }

    /// <summary>
    /// همه‌ی خطاهای دیسک به <see cref="LicenseException"/> تبدیل می‌شوند تا
    /// صدا‌زننده فقط یک نوع خطا را بگیرد. اگر نوشتن دفتر شکست بخورد، ثبت پیش از
    /// برگرداندن گواهی متوقف می‌شود — پس توکنی بی‌صدا مصرف نمی‌شود.
    /// </summary>
    private static void WriteAtomic(string path, string text)
    {
        var temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            throw new LicenseException($"ذخیره‌ی اطلاعات لایسنس ممکن نشد:\n{ex.Message}", ex);
        }
    }
}
