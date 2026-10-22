using System.Security.Cryptography;
using GasISO.Domain.Model;

namespace GasISO.Domain.Licensing;

/// <summary>نوع مهری که در لایسنس ثبت می‌شود.</summary>
public enum StampKind
{
    /// <summary>مهر و امضای شرکت مجری.</summary>
    Company,

    /// <summary>مهر و امضای اتحادیه.</summary>
    Union
}

/// <summary>یک مهر ثبت‌شده در لایسنس — فقط هش تصویر، نه خود تصویر.</summary>
/// <param name="Sha256">هش SHA-256 بایت‌های تصویر، به‌صورت hex کوچک.</param>
/// <param name="Label">نام نمایشی، فقط برای اینکه صاحب نرم‌افزار بداند کدام مهر است.</param>
public sealed record LicensedStamp(string Sha256, StampKind Kind, string? Label = null);

/// <summary>ثابت‌های پلن‌های فروش.</summary>
/// <remarks>
/// فعلاً فقط پلن یک‌ماهه وجود دارد. پلن‌های دیگر در نسخه‌های بعد اضافه می‌شوند،
/// و چون نام پلن داخل لایسنس امضا می‌شود، برنامه همیشه می‌داند هر لایسنس از
/// کدام پلن آمده است.
/// </remarks>
public static class Plans
{
    public const string Monthly = "monthly";

    /// <summary>طول پلن ماهانه.</summary>
    public const int MonthlyDays = 30;

    /// <summary>سهمیه‌ی نقشه‌ی پلن ماهانه — هر کدام زودتر تمام شد، روز یا نقشه.</summary>
    public const int MonthlyDrawings = 50;
}

/// <summary>
/// محتوای یک لایسنس. این شیء هرگز به‌تنهایی معتبر نیست؛ فقط وقتی از
/// <see cref="LicenseCodec.Read"/> با امضای درست بیرون بیاید.
/// </summary>
/// <remarks>
/// <b>چرا مهرها داخل لایسنس‌اند:</b> تا یک لایسنس نتواند به شرکت دیگری قرض داده
/// شود. برگه‌ی خروجی فقط با مهری چاپ می‌شود که هشش در لایسنس امضا شده است؛
/// پس لایسنسِ شرکت «الف» روی رایانه‌ی شرکت «ب» هم برگه‌ای با مهر «ب» نمی‌دهد.
/// <para>
/// خودِ تصویر مهر به صاحب نرم‌افزار فرستاده نمی‌شود، فقط هشش — هم فایل درخواست
/// کوچک می‌ماند، هم تصویر مهر شرکت از دست مشتری بیرون نمی‌رود.
/// </para>
/// </remarks>
public sealed class License
{
    public const int CurrentFormatVersion = 1;

    /// <summary>بیشترین تعداد مهری که یک لایسنس می‌تواند داشته باشد.</summary>
    public const int MaxStamps = 100;

    public int FormatVersion { get; init; } = CurrentFormatVersion;

    /// <summary>شناسه‌ی همین لایسنس؛ هر تمدید یا انتقال، لایسنس تازه با شناسه‌ی تازه است.</summary>
    public Guid LicenseId { get; init; }

    /// <summary>
    /// شناسه‌ی پایدار مشتری؛ در تمدید و انتقال دستگاه <b>عوض نمی‌شود</b>.
    /// </summary>
    /// <remarks>
    /// مهر ثبت نقشه‌ها با همین شناسه ساخته می‌شود، نه با شناسه‌ی دستگاه یا لایسنس.
    /// اگر با شناسه‌ی دستگاه ساخته می‌شد، پس از انتقال به رایانه‌ی تازه همه‌ی
    /// نقشه‌های ثبت‌شده‌ی مشتری «بیگانه» می‌شدند؛ و اگر با شناسه‌ی لایسنس، هر
    /// تمدید ماهانه همین کار را می‌کرد.
    /// </remarks>
    public Guid CustomerId { get; init; }

    public string Plan { get; init; } = Plans.Monthly;
    public string CustomerName { get; init; } = "";
    public string? CompanyCode { get; init; }

    /// <summary>اثرانگشت دستگاهی که لایسنس برایش صادر شده (<see cref="MachineFingerprint.Id"/>).</summary>
    public string MachineId { get; init; } = "";

    public DateTime ValidFromUtc { get; init; }
    public DateTime ValidUntilUtc { get; init; }

    /// <summary>تعداد نقشه‌ای که در این دوره می‌شود ثبت کرد.</summary>
    public int DrawingQuota { get; init; }

    public List<LicensedStamp> Stamps { get; init; } = [];

    public DateTime IssuedAtUtc { get; init; }

    /// <summary>آیا این مهر از این نوع در لایسنس ثبت شده است؟</summary>
    public bool AllowsStamp(string? sha256, StampKind kind) =>
        sha256 is not null && Stamps.Any(s => s.Kind == kind && s.Sha256 == sha256);
}

/// <summary>
/// درخواستی که برنامه‌ی کاربر می‌سازد و برای صاحب نرم‌افزار فرستاده می‌شود.
/// </summary>
/// <remarks>
/// محرمانه نیست و امضا ندارد: چیزی در آن نیست که با جعلش بشود لایسنس گرفت.
/// صاحب نرم‌افزار پیش از صدور، محتوایش را می‌بیند و تأیید می‌کند.
/// </remarks>
public sealed class ActivationRequest
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public string MachineId { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string? CompanyCode { get; init; }

    /// <summary>
    /// شناسه‌ی مشتری از لایسنس قبلی، برای تمدید یا انتقال. <c>null</c> یعنی مشتری تازه.
    /// </summary>
    public Guid? CustomerId { get; init; }

    public List<LicensedStamp> Stamps { get; init; } = [];
    public DateTime RequestedAtUtc { get; init; }
    public string? AppVersion { get; init; }
}

/// <summary>هش تصویر مهر — همان چیزی که در لایسنس ثبت و موقع خروجی سنجیده می‌شود.</summary>
public static class StampHash
{
    /// <summary>
    /// هش بایت‌های ذخیره‌شده‌ی تصویر، یا <c>null</c> برای تصویر خالی.
    /// </summary>
    /// <remarks>
    /// هش روی بایت‌های <b>ذخیره‌شده</b> گرفته می‌شود نه روی فایل اصلی کاربر.
    /// <c>ImageLoader</c> تصویر را هنگام بارگذاری کوچک و دوباره کدگذاری می‌کند؛
    /// پس از آن بایت‌ها در فایل‌ها عیناً جابه‌جا می‌شوند و هش پایدار می‌ماند.
    /// </remarks>
    public static string? Of(EmbeddedImage? image) =>
        image is { IsEmpty: false, Data: { } data }
            ? Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()
            : null;
}
