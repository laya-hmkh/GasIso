using System.Security.Cryptography;
using GasISO.Domain.Model;

namespace GasISO.Domain.Licensing;

/// <summary>نوع مهری که در لایسنس ثبت و روی برگه زده می‌شود.</summary>
/// <remarks>
/// نام عضوها در فایل‌ها ذخیره می‌شود (نه عدد)، پس ترتیب این فهرست آزاد است.
/// </remarks>
public enum StampKind
{
    /// <summary>مهر و امضای شرکت مجری.</summary>
    Company,

    /// <summary>مهر و امضای اتحادیه.</summary>
    Union,

    /// <summary>مهر و امضای بازرس — همان مهر مهندس.</summary>
    Inspector
}

/// <summary>
/// نقش‌هایی که لایسنس به دارنده‌اش می‌دهد — هر نقش اجازه‌ی بارگذاری و زدن یک نوع مهر.
/// </summary>
/// <remarks>
/// ترکیب آزاد است: شرکتی که با بازرس کار می‌کند ممکن است «شرکت + بازرس» بگیرد؛
/// اتحادیه معمولاً فقط «اتحادیه» دارد و جز مهر خودش به چیزی دست نمی‌زند.
/// <para>
/// <b>کشیدن و ثبت نقشه فقط با نقش «شرکت»</b> است. دارنده‌ی بازرس یا اتحادیه‌ی تنها
/// نقشه‌ی دریافتی را باز می‌کند و فقط مهر خودش را به آن اضافه می‌کند.
/// </para>
/// </remarks>
[Flags]
public enum LicenseRole
{
    None = 0,
    Inspector = 1,
    Union = 2,
    Company = 4
}

/// <summary>نگاشت نقش و نوع مهر، و نام فارسی‌شان.</summary>
public static class StampRoles
{
    /// <summary>همه‌ی نقش‌ها به ترتیب نمایش (بازرس، اتحادیه، شرکت).</summary>
    public static readonly IReadOnlyList<LicenseRole> All =
        [LicenseRole.Inspector, LicenseRole.Union, LicenseRole.Company];

    public static LicenseRole RoleOf(StampKind kind) => kind switch
    {
        StampKind.Company => LicenseRole.Company,
        StampKind.Union => LicenseRole.Union,
        StampKind.Inspector => LicenseRole.Inspector,
        _ => LicenseRole.None
    };

    public static StampKind KindOf(LicenseRole role) => role switch
    {
        LicenseRole.Union => StampKind.Union,
        LicenseRole.Inspector => StampKind.Inspector,
        _ => StampKind.Company
    };

    /// <summary>نام نقش برای پیام‌ها: «بازرس»، «اتحادیه»، «شرکت».</summary>
    public static string Name(LicenseRole role) => role switch
    {
        LicenseRole.Inspector => "بازرس",
        LicenseRole.Union => "اتحادیه",
        LicenseRole.Company => "شرکت",
        _ => "—"
    };

    public static string Name(StampKind kind) => Name(RoleOf(kind));

    /// <summary>نام همه‌ی نقش‌های یک ترکیب، مثل «شرکت و بازرس».</summary>
    public static string Describe(LicenseRole roles)
    {
        var names = All.Where(r => roles.HasFlag(r)).Select(Name).ToList();
        return names.Count == 0 ? "هیچ" : string.Join(" و ", names);
    }
}

/// <summary>یک مهر ثبت‌شده در لایسنس — فقط هش تصویر، نه خود تصویر.</summary>
/// <param name="Sha256">هش SHA-256 بایت‌های تصویر، به‌صورت hex کوچک.</param>
/// <param name="Label">نام نمایشی، فقط برای اینکه صاحب نرم‌افزار بداند کدام مهر است.</param>
public sealed record LicensedStamp(string Sha256, StampKind Kind, string? Label = null);

/// <summary>نام پلن داخل لایسنس — برای گزارش؛ قاعده‌ای به آن بسته نیست.</summary>
public static class Plans
{
    public const string Custom = "custom";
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
    /// <summary>
    /// نگارش ۲: نقش‌ها. نگارش ۱ (بی‌نقش) دیگر پذیرفته نمی‌شود — پیش از صدور کلید
    /// نهایی هیچ لایسنس واقعی‌ای از آن ساخته نشد.
    /// </summary>
    public const int CurrentFormatVersion = 2;

    /// <summary>بیشترین تعداد مهری که یک لایسنس می‌تواند داشته باشد.</summary>
    public const int MaxStamps = 100;

    /// <summary>سقف معقول توکن، تا اشتباه تایپی (۵۰۰۰۰ به‌جای ۵۰) امضا نشود.</summary>
    public const int MaxQuota = 10_000;

    /// <summary>سقف معقول مدت، به روز.</summary>
    public const int MaxDays = 3660;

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

    public string Plan { get; init; } = Plans.Custom;
    public string CustomerName { get; init; } = "";
    public string? CompanyCode { get; init; }

    /// <summary>اثرانگشت دستگاهی که لایسنس برایش صادر شده (<see cref="MachineFingerprint.Id"/>).</summary>
    public string MachineId { get; init; } = "";

    public DateTime ValidFromUtc { get; init; }
    public DateTime ValidUntilUtc { get; init; }

    /// <summary>
    /// توکن‌های این دوره: هر نقشه‌ای که این دارنده ثبت یا مهر می‌کند، یکی.
    /// </summary>
    /// <remarks>
    /// یک عدد برای کل لایسنس، هر چند نقش داشته باشد. هر طرف برای هر نقشه فقط یک
    /// توکن می‌دهد: شرکتی که هم مهر شرکت و هم مهر بازرس می‌زند، یک توکن.
    /// </remarks>
    public int DrawingQuota { get; init; }

    /// <summary>نقش‌های دارنده — کدام مهرها را می‌تواند بارگذاری کند و بزند.</summary>
    public LicenseRole Roles { get; init; }

    public List<LicensedStamp> Stamps { get; init; } = [];

    public DateTime IssuedAtUtc { get; init; }

    public bool HasRole(LicenseRole role) => role != LicenseRole.None && (Roles & role) == role;

    public bool HasRole(StampKind kind) => HasRole(StampRoles.RoleOf(kind));

    /// <summary>کشیدن، ویرایش و ثبت نقشه — نقش شرکت یا بازرس (طراح). اتحادیه فقط مهر می‌زند.</summary>
    public bool CanDraw => HasRole(LicenseRole.Company) || HasRole(LicenseRole.Inspector);

    /// <summary>
    /// مهری که هنگام ثبت زده می‌شود: مهر شرکت اگر نقشش هست، وگرنه مهر بازرس
    /// (بازرسی که خودش طراحی می‌کند). شرکت مجری بعداً مهر خودش را با «زدن مهر» می‌افزاید.
    /// </summary>
    public StampKind DesignerKind => HasRole(LicenseRole.Company) ? StampKind.Company : StampKind.Inspector;

    /// <summary>
    /// آیا این مهر از این نوع در لایسنس ثبت شده <b>و</b> دارنده نقشش را دارد؟
    /// </summary>
    public bool AllowsStamp(string? sha256, StampKind kind) =>
        sha256 is not null && HasRole(kind) &&
        Stamps.Any(s => s.Kind == kind && s.Sha256 == sha256);

    public IEnumerable<LicensedStamp> StampsOf(StampKind kind) => Stamps.Where(s => s.Kind == kind);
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
    public const int CurrentFormatVersion = 2;

    /// <summary>
    /// نقش‌هایی که متقاضی می‌خواهد؛ صاحب نرم‌افزار هنگام صدور تأیید یا اصلاحشان می‌کند.
    /// </summary>
    public LicenseRole Roles { get; init; }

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
