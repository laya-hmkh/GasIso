using System.Globalization;
using System.Security.Cryptography;
using GasISO.Domain.Licensing;

namespace GasISO.Issuing;

/// <summary>نوع صدور، از دید صاحب نرم‌افزار.</summary>
public enum IssueKind
{
    /// <summary>مشتری تازه — شناسه‌ی مشتری تازه ساخته می‌شود.</summary>
    New,

    /// <summary>تمدید روی همان رایانه — شناسه‌ی مشتری از درخواست.</summary>
    Renewal,

    /// <summary>
    /// انتقال به رایانه‌ی تازه — درخواست شناسه ندارد، صاحب نرم‌افزار مشتری را از
    /// سابقه انتخاب می‌کند تا نقشه‌های ثبت‌شده‌ی قبلی‌اش معتبر بمانند.
    /// </summary>
    Transfer
}

/// <summary>
/// تصمیم‌های صاحب نرم‌افزار برای یک لایسنس — همان چیزهایی که در پنجره پر می‌شوند.
/// </summary>
/// <param name="StartLocal">روز شروع (به وقت محلی؛ ساعت نادیده گرفته می‌شود مگر امروز باشد).</param>
/// <param name="Stamps">مهرهای انتخاب‌شده از درخواست — فقط مهرهای نقش‌های انتخاب‌شده می‌مانند.</param>
/// <param name="TransferTo">برای انتقال: شناسه‌ی مشتری از سابقه.</param>
public sealed record IssueSpec(
    DateTime StartLocal,
    int Days,
    int Tokens,
    LicenseRole Roles,
    IReadOnlyList<LicensedStamp> Stamps,
    Guid? TransferTo = null,
    string? Template = null);

/// <summary>ساخت و امضای لایسنس از روی درخواست و تصمیم‌های صاحب نرم‌افزار.</summary>
public static class Issuer
{
    /// <summary>نوع این صدور.</summary>
    public static IssueKind KindOf(ActivationRequest request, Guid? transferTo) =>
        transferTo is not null ? IssueKind.Transfer
        : request.CustomerId is not null ? IssueKind.Renewal
        : IssueKind.New;

    public static string Describe(IssueKind kind) => kind switch
    {
        IssueKind.Transfer => "انتقال به رایانه‌ی تازه",
        IssueKind.Renewal => "تمدید",
        _ => "مشتری تازه"
    };

    /// <summary>
    /// زمان شروع به UTC: اگر روز شروع امروز است، از همین لحظه؛ وگرنه از ابتدای آن روز.
    /// </summary>
    public static DateTime StartUtc(DateTime startLocal, DateTime nowUtc)
    {
        var today = nowUtc.ToLocalTime().Date;
        var day = startLocal.Date;
        return day <= today
            ? nowUtc
            : DateTime.SpecifyKind(day, DateTimeKind.Local).ToUniversalTime();
    }

    /// <summary>ساخت لایسنس (بی‌امضا). همه‌ی قواعد کدک همین‌جا سنجیده می‌شوند.</summary>
    /// <exception cref="LicenseException">تصمیم‌ها با هم یا با درخواست نمی‌خوانند.</exception>
    public static License Build(ActivationRequest request, IssueSpec spec, DateTime nowUtc)
    {
        if (spec.Days is < 1 or > License.MaxDays)
            throw new LicenseException($"مدت باید بین ۱ و {License.MaxDays} روز باشد.");
        if (spec.Tokens is < 1 or > License.MaxQuota)
            throw new LicenseException($"تعداد توکن باید بین ۱ و {License.MaxQuota} باشد.");
        if (spec.Roles == LicenseRole.None)
            throw new LicenseException("دست‌کم یک نقش (بازرس، اتحادیه، شرکت) را انتخاب کنید.");

        // انتقال به رایانه‌ی تازه: روی دستگاه جدید هنوز لایسنسی نیست، پس درخواست
        // شناسه‌ی مشتری ندارد. بدون انتخاب مشتری از سابقه، او مشتری تازه شمرده
        // می‌شد و همه‌ی نقشه‌های ثبت‌شده‌ی قبلی‌اش «مال دیگری» می‌شدند.
        if (spec.TransferTo is { } transfer && request.CustomerId is { } existing && existing != transfer)
            throw new LicenseException(
                "این درخواست از قبل شناسه‌ی مشتری دیگری دارد؛ انتقال فقط برای رایانه‌ای است " +
                "که هنوز لایسنس ندارد.");

        var stamps = spec.Stamps
            .Where(s => spec.Roles.HasFlag(StampRoles.RoleOf(s.Kind)))
            .DistinctBy(s => (s.Kind, s.Sha256))
            .ToList();

        foreach (var s in stamps)
            if (!request.Stamps.Any(r => r.Kind == s.Kind && r.Sha256 == s.Sha256))
                throw new LicenseException("یکی از مهرهای انتخاب‌شده در درخواست مشتری نیست.");

        foreach (var role in StampRoles.All.Where(r => spec.Roles.HasFlag(r)))
            if (!stamps.Any(s => StampRoles.RoleOf(s.Kind) == role))
                throw new LicenseException(
                    $"نقش «{StampRoles.Name(role)}» انتخاب شده ولی هیچ مهر {StampRoles.Name(role)}ی " +
                    "در درخواست نیست. یا نقش را بردارید یا از مشتری بخواهید مهرش را در درخواست بگذارد.");

        var from = StartUtc(spec.StartLocal, nowUtc);
        var license = new License
        {
            LicenseId = Guid.NewGuid(),
            // تمدید و انتقال همان شناسه‌ی مشتری را نگه می‌دارند تا نقشه‌های ثبت‌شده‌ی
            // قبلی معتبر بمانند.
            CustomerId = spec.TransferTo ?? request.CustomerId ?? Guid.NewGuid(),
            Plan = spec.Template ?? Plans.Custom,
            CustomerName = request.CustomerName,
            CompanyCode = request.CompanyCode,
            MachineId = request.MachineId,
            ValidFromUtc = from,
            ValidUntilUtc = from.AddDays(spec.Days),
            DrawingQuota = spec.Tokens,
            Roles = spec.Roles,
            Stamps = stamps,
            IssuedAtUtc = nowUtc
        };

        LicenseCodec.Validate(license);
        return license;
    }

    /// <summary>بارگذاری کلید خصوصی رمزدار.</summary>
    /// <exception cref="LicenseException">رمز نادرست یا فایل نامعتبر.</exception>
    public static ECDsa LoadPrivateKey(string pemPath, string password)
    {
        var pem = File.ReadAllText(pemPath);
        var key = ECDsa.Create();
        try
        {
            key.ImportFromEncryptedPem(pem, password);
            return key;
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            key.Dispose();
            throw new LicenseException("رمز عبور کلید خصوصی نادرست است یا فایل کلید معتبر نیست.");
        }
    }

    /// <summary>نام پیشنهادی فایل لایسنس: «نام مشتری-تاریخ.gisolic».</summary>
    public static string SuggestFileName(License license) =>
        SafeName(license.CustomerName) + "-" +
        DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + LicenseCodec.LicenseExtension;

    public static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return clean.Length == 0 ? "customer" : clean;
    }

    /// <summary>
    /// خواندن تاریخ شمسی «۱۴۰۵/۰۸/۱۴» (ارقام فارسی یا لاتین، «/» یا «-») به روز محلی.
    /// </summary>
    /// <returns><c>null</c> اگر تاریخ خوانده نشد یا وجود ندارد (مثلاً ۱۴۰۵/۱۲/۳۱).</returns>
    public static DateTime? ParseJalali(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var normalized = new string(text.Trim().Select(c => c switch
        {
            >= '۰' and <= '۹' => (char)(c - '۰' + '0'),
            >= '٠' and <= '٩' => (char)(c - '٠' + '0'),
            '-' or '.' => '/',
            _ => c
        }).ToArray());

        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int y) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int m) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int d))
            return null;
        if (y < 100) y += 1400;   // «05/08/14» یعنی ۱۴۰۵

        try
        {
            return DateTime.SpecifyKind(new PersianCalendar().ToDateTime(y, m, d, 0, 0, 0, 0), DateTimeKind.Local);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>تاریخ شمسی یک روز محلی (بی‌تبدیل منطقه‌ی زمانی).</summary>
    public static string JalaliDate(DateTime localDate)
    {
        var pc = new PersianCalendar();
        return string.Create(CultureInfo.InvariantCulture,
            $"{pc.GetYear(localDate)}/{pc.GetMonth(localDate):00}/{pc.GetDayOfMonth(localDate):00}");
    }

    /// <summary>تاریخ شمسی برای نمایش.</summary>
    public static string Jalali(DateTime utc, bool withTime = false)
    {
        var d = utc.ToLocalTime();
        var pc = new PersianCalendar();
        string date = string.Create(CultureInfo.InvariantCulture,
            $"{pc.GetYear(d)}/{pc.GetMonth(d):00}/{pc.GetDayOfMonth(d):00}");
        return withTime ? date + " " + d.ToString("HH:mm", CultureInfo.InvariantCulture) : date;
    }
}
