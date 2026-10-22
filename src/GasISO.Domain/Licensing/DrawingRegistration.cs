using System.Security.Cryptography;
using System.Text.Json;

namespace GasISO.Domain.Licensing;

/// <summary>
/// گواهی ثبت یک نقشه — همان «توکنی» که از لایسنس مصرف شده است.
/// </summary>
/// <remarks>
/// داخل خود فایل <c>.giso</c> ذخیره می‌شود، پس همراه نقشه جابه‌جا می‌شود.
/// سه چیز را منجمد می‌کند که پس از ثبت دیگر عوض نمی‌شوند — شماره‌ی نقشه، آدرس
/// ملک و مهر شرکت — و خط مبنای سنجش ۵۰٪ را نگه می‌دارد.
/// <para>
/// <b>مُهر (<see cref="Seal"/>) جلوی دستکاری فایل را می‌گیرد.</b> فایل نقشه
/// JSON خواناست؛ بدون مُهر، کسی می‌توانست شماره‌ی نقشه یا آدرس را در یک ویرایشگر
/// متن عوض کند و همان ثبت را برای ساختمان دیگری به کار ببرد.
/// </para>
/// <para>
/// در گام ۱ (آفلاین) مُهر یک HMAC با کلیدی است که از شناسه‌ی مشتری مشتق
/// می‌شود؛ در گام ۲ امضای سرور جایش را می‌گیرد. شکل این کلاس عوض نمی‌شود.
/// </para>
/// </remarks>
public sealed class DrawingRegistration
{
    public Guid RegistrationId { get; init; }

    /// <summary>لایسنسی که توکن از آن مصرف شد.</summary>
    public Guid LicenseId { get; init; }

    /// <summary>مشتری صاحب ثبت — مبنای کلید مُهر.</summary>
    public Guid CustomerId { get; init; }

    /// <summary>شماره‌ی نقشه، از نظام مهندسی. پس از ثبت هرگز عوض نمی‌شود.</summary>
    public string DrawingNumber { get; init; } = "";

    /// <summary>آدرس ملک لحظه‌ی ثبت. پس از ثبت هرگز عوض نمی‌شود.</summary>
    public string OwnerAddress { get; init; } = "";

    /// <summary>هش مهر شرکت مجری لحظه‌ی ثبت.</summary>
    public string CompanyStampSha256 { get; init; } = "";

    /// <summary>هش مهر اتحادیه لحظه‌ی ثبت، اگر بود.</summary>
    public string? UnionStampSha256 { get; init; }

    public DateTime RegisteredAtUtc { get; init; }

    public DrawingBaseline Baseline { get; init; } = new();

    /// <summary>مُهر ضد دستکاری روی همه‌ی فیلدهای بالا.</summary>
    public string Seal { get; set; } = "";

    private static readonly JsonSerializerOptions CanonicalOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>
    /// بایت‌هایی که مُهر روی آن‌ها گرفته می‌شود — همه‌چیز جز خودِ مُهر.
    /// </summary>
    /// <remarks>
    /// ترتیب ثابت است (ترتیب اعلام خاصیت‌ها) و قالب عدد هم: <c>System.Text.Json</c>
    /// عدد اعشاری را با کوتاه‌ترین نمایش بازگشت‌پذیر می‌نویسد، پس خواندن و نوشتن
    /// دوباره‌ی فایل همان بایت‌ها را می‌سازد.
    /// </remarks>
    public byte[] SealedContent() => JsonSerializer.SerializeToUtf8Bytes(new
    {
        RegistrationId,
        LicenseId,
        CustomerId,
        DrawingNumber,
        OwnerAddress,
        CompanyStampSha256,
        UnionStampSha256,
        RegisteredAtUtc,
        Baseline
    }, CanonicalOptions);

    /// <summary>محاسبه‌ی مُهر با یک کلید HMAC.</summary>
    public string ComputeSeal(byte[] key) =>
        Convert.ToBase64String(HMACSHA256.HashData(key, SealedContent()));

    /// <summary>آیا مُهر با این کلید درست است؟ مقایسه در زمان ثابت.</summary>
    public bool HasValidSeal(byte[] key)
    {
        byte[] expected = HMACSHA256.HashData(key, SealedContent());
        byte[] actual;
        try
        {
            actual = Convert.FromBase64String(Seal);
        }
        catch (FormatException)
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
