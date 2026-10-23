using System.Security.Cryptography;
using System.Text;

namespace GasISO.Domain.Licensing;

/// <summary>
/// اثرانگشت سخت‌افزاری دستگاه، برای گره زدن لایسنس به یک رایانه.
/// </summary>
/// <remarks>
/// <b>سه جزء، تطبیق «دو از سه»:</b> شناسه‌ی نصب ویندوز (MachineGuid)، سریال
/// مادربرد و شناسه‌ی پردازنده. تعویض یک قطعه (مثلاً نصب دوباره‌ی ویندوز یا
/// ارتقای پردازنده) لایسنس را باطل نمی‌کند؛ کپی برنامه روی رایانه‌ی دیگر —
/// که هر سه جزء را عوض می‌کند — باطلش می‌کند.
/// <para>
/// <b>چرا نشانی MAC نه:</b> طرح اولیه‌ی سند انتقال MAC را هم داشت، ولی روی
/// سیستمی که VPN (مثل v2rayN) یا ماشین مجازی دارد، آداپتورهای مجازی می‌آیند و
/// می‌روند و ترتیبشان عوض می‌شود. لایسنسی که با روشن کردن VPN باطل شود، برای
/// کاربر ایرانی عملاً غیرقابل استفاده است.
/// </para>
/// <para>
/// هر جزء جداگانه هش می‌شود و فقط ده نویسه‌ی اولش نگه داشته می‌شود؛ سریال
/// واقعی سخت‌افزار هرگز در فایل درخواست یا لایسنس نمی‌نشیند.
/// </para>
/// <para>
/// خواندن مقادیر خام کار لایه‌ی برنامه است (رجیستری و WMI)؛ اینجا فقط ریاضی
/// خالص است تا تست‌پذیر باشد.
/// </para>
/// </remarks>
public sealed record MachineFingerprint(string? MachineGuid, string? BoardSerial, string? CpuId)
{
    public const string Version = "m1";

    private const int PartLength = 10;
    private static readonly string Empty = new('0', PartLength);

    /// <summary>
    /// مقادیری که سازنده‌ها به‌جای سریال واقعی می‌گذارند. اگر سریال‌شان شمرده
    /// شود، هر دو رایانه‌ی با مادربرد ارزان «یک سریال» خواهند داشت.
    /// </summary>
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "", "0", "none", "null", "n/a", "na", "default", "defaultstring",
        "tobefilledbyo.e.m.", "tobefilledbyoem", "systemserialnumber",
        "basebroadserialnumber", "baseboardserialnumber", "0123456789",
        "123456789", "xxxxxxxxxx", "notapplicable", "notspecified"
    };

    /// <summary>شناسه‌ی دستگاه، مثل <c>m1-3fa0c9e1b2-0000000000-9c1d7e44a0</c>.</summary>
    public string Id => $"{Version}-{Part(MachineGuid)}-{Part(BoardSerial)}-{Part(CpuId)}";

    private static string Part(string? raw)
    {
        var normalized = Normalize(raw);
        if (normalized.Length == 0) return Empty;

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))
                      [..PartLength].ToLowerInvariant();
    }

    private static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var compact = new string(raw.Where(c => !char.IsWhiteSpace(c)).ToArray());
        return Placeholders.Contains(compact) ? "" : compact.ToUpperInvariant();
    }

    /// <summary>
    /// آیا دستگاه جاری همان دستگاهی است که لایسنس برایش صادر شده؟
    /// </summary>
    /// <remarks>
    /// جزء صفر (یعنی «خوانده نشد») هرگز تطبیق شمرده نمی‌شود — وگرنه دو رایانه که
    /// هیچ‌کدام سریال مادربرد ندارند، در همان جزء «یکی» حساب می‌شدند.
    /// <para>
    /// آستانه دو تطبیق است؛ ولی اگر دستگاه اصلی فقط دو جزء خوانا داشت، هر دو
    /// باید بخوانند. اگر فقط یک جزء داشت، همان یکی کافی است — بدون این، لایسنسی
    /// صادر می‌شد که روی همان دستگاه هم هرگز باز نمی‌شد.
    /// </para>
    /// </remarks>
    public static bool Matches(string licensedId, string currentId)
    {
        var licensed = Parse(licensedId);
        var current = Parse(currentId);
        if (licensed is null || current is null) return false;

        int available = licensed.Count(p => p != Empty);
        if (available == 0) return false;

        int matching = licensed.Zip(current).Count(pair => pair.First != Empty && pair.First == pair.Second);
        return matching >= Math.Min(2, available);
    }

    private static string[]? Parse(string id)
    {
        var parts = id.Split('-');
        if (parts.Length != 4 || parts[0] != Version) return null;
        if (parts.Skip(1).Any(p => p.Length != PartLength)) return null;
        return parts[1..];
    }
}
