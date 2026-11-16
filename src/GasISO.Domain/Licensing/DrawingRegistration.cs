using System.Security.Cryptography;
using System.Text.Json;

namespace GasISO.Domain.Licensing;

/// <summary>
/// گواهی ثبت یک نقشه — همان «توکنی» که شرکتِ کشنده‌ی نقشه از لایسنسش مصرف کرده.
/// </summary>
/// <remarks>
/// داخل خود فایل <c>.giso</c> ذخیره می‌شود، پس همراه نقشه جابه‌جا می‌شود — از
/// شرکت به اتحادیه و بازرس و برگشت. هویت نقشه را منجمد می‌کند — شماره، آدرس،
/// موقعیت و کروکی — و خط مبنای سنجش ۵۰٪ را نگه می‌دارد.
/// <para>
/// <b>مهرها جدا از هویت‌اند (<see cref="Endorsements"/>):</b> هر مهر را طرف دیگری
/// و در زمان دیگری می‌زند — شرکت هنگام ثبت، اتحادیه پس از دریافت فایل — و هر کدام
/// مُهر خودش را با کلید <b>مشتری زننده</b> دارد. پس افزودن مهر اتحادیه، مُهر ثبت
/// شرکت را نمی‌شکند و هیچ طرفی نمی‌تواند مهر طرف دیگر را جعل یا عوض کند.
/// </para>
/// <para>
/// <b>مُهرها با کلیدی ساخته می‌شوند که از شناسه‌ی مشتری مشتق می‌شود</b> و هر
/// نسخه‌ی برنامه می‌تواند آن را بسازد؛ پس اتحادیه ثبت شرکت را تأیید می‌کند و شرکت
/// مهر اتحادیه را. این مُهرها جلوی ویرایش فایل با ویرایشگر متن را می‌گیرند — در
/// گام ۲ امضای سرور جایشان را می‌گیرد و شکل این کلاس عوض نمی‌شود.
/// </para>
/// </remarks>
public sealed class DrawingRegistration
{
    public Guid RegistrationId { get; init; }

    /// <summary>لایسنسی که توکن ثبت از آن مصرف شد.</summary>
    public Guid LicenseId { get; init; }

    /// <summary>مشتری صاحب ثبت (شرکت) — مبنای کلید مُهر هویت.</summary>
    public Guid CustomerId { get; init; }

    /// <summary>نام شرکت ثبت‌کننده، برای پیام «این نقشه را … ثبت کرده».</summary>
    public string CustomerName { get; init; } = "";

    /// <summary>شماره‌ی نقشه، از نظام مهندسی. هرگز عوض نمی‌شود.</summary>
    public string DrawingNumber { get; init; } = "";

    /// <summary>آدرس ملک لحظه‌ی ثبت. هرگز عوض نمی‌شود.</summary>
    public string OwnerAddress { get; init; } = "";

    /// <summary>موقعیت ملک (عرض جغرافیایی) — <c>null</c> اگر انتخاب نشده بود.</summary>
    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    /// <summary>هش تصویر کروکی محل لحظه‌ی ثبت، اگر بود.</summary>
    public string? SketchSha256 { get; init; }

    public DateTime RegisteredAtUtc { get; init; }

    public DrawingBaseline Baseline { get; init; } = new();

    /// <summary>
    /// ثبت بی‌مهر طراح انجام شد (مهر نبود یا در لایسنس نبود — ۱۴۰۵/۰۸/۱۵)؛ مهرش را
    /// ثبت‌کننده بعداً می‌زند.
    /// </summary>
    /// <remarks>
    /// زیر مُهر است: بی‌آن، پاک کردن رکورد مهر طراح از فایل همان ثبت بی‌مهر به نظر
    /// می‌رسید و مهر زده‌شده عوض‌شدنی می‌شد. فقط وقتی <c>true</c> است در محتوای مُهر
    /// می‌آید، تا مُهر ثبت‌های پیشین دست نخورد.
    /// </remarks>
    public bool RegisteredUnstamped { get; init; }

    /// <summary>مُهر ضد دستکاری روی همه‌ی فیلدهای بالا.</summary>
    public string Seal { get; set; } = "";

    /// <summary>
    /// مهرهای زده‌شده روی این نقشه، هرکدام با مُهر زننده‌اش. از هر نوع حداکثر یکی.
    /// </summary>
    /// <remarks>
    /// بیرون از <see cref="SealedContent"/> است، چون پس از ثبت هم اضافه می‌شود.
    /// حذف یک رکورد از فایل ممکن است، ولی نتیجه‌اش فقط «مهر نخورده» است — و تصویر
    /// مهرِ بی‌رکورد در فایل، نقشه را «دستکاری‌شده» می‌کند.
    /// </remarks>
    public List<StampEndorsement> Endorsements { get; init; } = [];

    public StampEndorsement? EndorsementOf(StampKind kind) =>
        Endorsements.FirstOrDefault(e => e.Kind == kind);

    internal static readonly JsonSerializerOptions CanonicalOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>
    /// بایت‌هایی که مُهر روی آن‌ها گرفته می‌شود — هویت نقشه، بی مهرها و بی خودِ مُهر.
    /// </summary>
    /// <remarks>
    /// ترتیب ثابت است (ترتیب اعلام خاصیت‌ها) و قالب عدد هم: <c>System.Text.Json</c>
    /// عدد اعشاری را با کوتاه‌ترین نمایش بازگشت‌پذیر می‌نویسد، پس خواندن و نوشتن
    /// دوباره‌ی فایل همان بایت‌ها را می‌سازد.
    /// </remarks>
    public byte[] SealedContent() => RegisteredUnstamped
        ? JsonSerializer.SerializeToUtf8Bytes(new
        {
            RegistrationId,
            LicenseId,
            CustomerId,
            CustomerName,
            DrawingNumber,
            OwnerAddress,
            Latitude,
            Longitude,
            SketchSha256,
            RegisteredAtUtc,
            Baseline,
            RegisteredUnstamped
        }, CanonicalOptions)
        : JsonSerializer.SerializeToUtf8Bytes(new
        {
            RegistrationId,
            LicenseId,
            CustomerId,
            CustomerName,
            DrawingNumber,
            OwnerAddress,
            Latitude,
            Longitude,
            SketchSha256,
            RegisteredAtUtc,
            Baseline
        }, CanonicalOptions);

    public string ComputeSeal(byte[] key) => SealMath.Compute(key, SealedContent());

    public bool HasValidSeal(byte[] key) => SealMath.Matches(key, SealedContent(), Seal);
}

/// <summary>
/// یک مهر زده‌شده روی نقشه‌ی ثبت‌شده — چه کسی، کدام مهر، کِی.
/// </summary>
/// <remarks>
/// مُهرش با کلید <see cref="CustomerId"/> (زننده) ساخته می‌شود و به
/// <c>RegistrationId</c> نقشه گره می‌خورد، تا نشود رکورد را از نقشه‌ای برداشت و
/// روی نقشه‌ی دیگری گذاشت.
/// </remarks>
public sealed class StampEndorsement
{
    public StampKind Kind { get; init; }

    /// <summary>هش تصویر مهری که روی برگه است.</summary>
    public string StampSha256 { get; init; } = "";

    /// <summary>مشتری‌ای که مهر را زد — مبنای کلید مُهر این رکورد.</summary>
    public Guid CustomerId { get; init; }

    public Guid LicenseId { get; init; }

    /// <summary>نام زننده، برای نمایش.</summary>
    public string CustomerName { get; init; } = "";

    /// <summary>
    /// متن‌های همراه مهر که روی برگه چاپ می‌شوند — برای بازرس «نام|کد بازرس».
    /// </summary>
    public string? Details { get; init; }

    public DateTime AtUtc { get; init; }

    public string Seal { get; set; } = "";

    public byte[] SealedContent(Guid registrationId) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        RegistrationId = registrationId,
        Kind = Kind.ToString(),
        StampSha256,
        CustomerId,
        LicenseId,
        CustomerName,
        Details,
        AtUtc
    }, DrawingRegistration.CanonicalOptions);

    public string ComputeSeal(byte[] key, Guid registrationId) =>
        SealMath.Compute(key, SealedContent(registrationId));

    public bool HasValidSeal(byte[] key, Guid registrationId) =>
        SealMath.Matches(key, SealedContent(registrationId), Seal);

    /// <summary>متن «جزئیات» بازرس از نام و کد.</summary>
    public static string? InspectorDetails(string? name, string? code) =>
        string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(code)
            ? null
            : (name?.Trim() ?? "") + "|" + (code?.Trim() ?? "");
}

internal static class SealMath
{
    public static string Compute(byte[] key, byte[] content) =>
        Convert.ToBase64String(HMACSHA256.HashData(key, content));

    /// <summary>مقایسه در زمان ثابت.</summary>
    public static bool Matches(byte[] key, byte[] content, string seal)
    {
        byte[] expected = HMACSHA256.HashData(key, content);
        byte[] actual;
        try
        {
            actual = Convert.FromBase64String(seal);
        }
        catch (FormatException)
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
