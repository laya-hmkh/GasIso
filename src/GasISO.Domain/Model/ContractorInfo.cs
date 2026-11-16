using System.Text.Json;
using System.Text.Json.Serialization;

namespace GasISO.Domain.Model;

/// <summary>
/// مشخصات شرکت مجری. یک‌بار ثبت می‌شود و در هر نقشه‌ی تازه به‌طور خودکار در
/// فیلدهای ۵، ۱۰، ۱۲، ۱۳، ۲۱ و ۲۷ کادر عنوان درج می‌گردد.
/// برخلاف <see cref="ProjectMetadata"/> که مخصوص یک نقشه است، این اطلاعات
/// در تنظیمات برنامه ذخیره می‌شود نه در فایل نقشه.
/// </summary>
public sealed class ContractorInfo
{
    /// <summary>فیلد ۲۷ — کد شرکت.</summary>
    public string? CompanyCode { get; set; }

    /// <summary>فیلد ۱۰ — نام شرکت.</summary>
    public string? CompanyName { get; set; }

    /// <summary>فیلد ۵ و ۲۱ — نام مدیرعامل.</summary>
    public string? CeoName { get; set; }

    /// <summary>فیلد ۱۲ — آدرس شرکت.</summary>
    public string? Address { get; set; }

    /// <summary>شماره تماس شرکت.</summary>
    public string? Phone { get; set; }

    /// <summary>فیلد ۱۳ — مهر و امضای شرکت مجری در یک تصویر، جاسازی‌شده تا با نقشه جابه‌جا شود.</summary>
    /// <remarks>
    /// <b>مهر و امضا یک جایگاه‌اند، همان‌طور که فرم رسمی می‌گوید.</b> مدتی جدا
    /// گرفته می‌شدند، ولی روی برگه فقط یک کادر «مهر و امضای شرکت» هست و تصویر
    /// امضا هرگز چاپ نمی‌شد — کاربر بارگذاری می‌کرد و بی‌صدا گم می‌شد. مهر
    /// شرکت‌ها هم عملاً مهر و امضا را با هم اسکن‌شده دارند.
    /// </remarks>
    public EmbeddedImage Stamp { get; set; } = new();

    /// <summary>مهر و امضای اتحادیه (تأییدیه‌ی اتحادیه).</summary>
    /// <remarks>
    /// <b>چرا کنار مشخصات مجری و نه در فایل نقشه:</b> تأییدیه‌ی اتحادیه به
    /// <b>شرکت مجری</b> تعلق دارد، نه به یک نقشه‌ی خاص — همان‌طور که مهر خود
    /// شرکت. یک‌بار ثبت می‌شود و روی همه‌ی نقشه‌های آن شرکت می‌نشیند، و در
    /// دفترچه‌ی چند‌شرکتی هم با کد شرکت برمی‌گردد.
    /// <para>
    /// کلید تازه‌ای در <c>contractor.json</c> است؛ فایل‌های قدیمی بدون آن با
    /// مقدار خالی خوانده می‌شوند و کادرش روی برگه خالی می‌ماند تا دستی مهر بخورد.
    /// </para>
    /// </remarks>
    public EmbeddedImage UnionStamp { get; set; } = new();

    /// <summary>
    /// جایگاه قدیمیِ «امضای مجری» — فقط برای خواندن دفترچه‌های پیش از ادغام.
    /// </summary>
    /// <remarks>
    /// نوعش nullable است تا پس از مهاجرت نوشته نشود. نام کلید JSON صریح ثابت
    /// مانده، وگرنه امضای شرکت‌های ثبت‌شده بی‌صدا دور ریخته می‌شد.
    /// <para>هرگز مستقیم استفاده نشود؛ <see cref="MergeLegacyImages"/> کارش را می‌کند.</para>
    /// </remarks>
    [JsonPropertyName("signature")]
    public EmbeddedImage? LegacySignature { get; set; }

    /// <summary>
    /// انتقال امضای جداگانه‌ی قدیمی به جایگاه واحد «مهر و امضا».
    /// </summary>
    /// <remarks>
    /// هم <see cref="Load"/> و هم <c>ContractorDirectory.Load</c> صدایش می‌زنند،
    /// چون هر دو فایل ممکن است از نگارش پیش از ادغام مانده باشند. اگر هر دو
    /// جایگاه پر باشند، مهر برنده است — همان چیزی که تا امروز روی برگه چاپ
    /// می‌شده و کاربر دیده است.
    /// </remarks>
    public void MergeLegacyImages()
    {
        if (LegacySignature is { } signature && !signature.IsEmpty && Stamp.IsEmpty)
            Stamp = signature;

        LegacySignature = null;
    }

    /// <summary>
    /// رونوشت مستقل — برای منجمد کردن داخل نقشه‌ای که ثبت می‌شود.
    /// </summary>
    /// <remarks>
    /// تصویرها هم کپی می‌شوند، نه ارجاع: اگر نقشه به همان شیء تنظیمات اشاره
    /// می‌کرد، عوض کردن مهر در «مشخصات مجری» مهرِ منجمدِ نقشه‌ی ثبت‌شده را هم عوض
    /// می‌کرد — دقیقاً همان چیزی که منجمد کردن قرار است جلویش را بگیرد.
    /// </remarks>
    public ContractorInfo Snapshot() => new()
    {
        CompanyCode = CompanyCode,
        CompanyName = CompanyName,
        CeoName = CeoName,
        Address = Address,
        Phone = Phone,
        Stamp = Stamp.Copy(),
        UnionStamp = UnionStamp.Copy()
    };

    /// <summary>
    /// نام، کد، مدیرعامل، آدرس و تلفن را از شرکت دیگری می‌گیرد — مهرها دست نمی‌خورند.
    /// </summary>
    /// <remarks>
    /// برای نقشه‌ای که بازرس طراحی کرده و شرکت مجری بعداً مهرش را می‌زند
    /// (۱۴۰۵/۰۸/۲۵): مهر شرکت روی برگه بی نام و آدرس همان شرکت بی‌معناست. این
    /// مشخصات زیر مُهر ثبت نیستند، پس نوشتنشان نقشه را «دستکاری‌شده» نمی‌کند.
    /// </remarks>
    public void CopyDetailsFrom(ContractorInfo other)
    {
        CompanyCode = other.CompanyCode;
        CompanyName = other.CompanyName;
        CeoName = other.CeoName;
        Address = other.Address;
        Phone = other.Phone;
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>بارگذاری از مسیر داده‌شده؛ در صورت نبود یا خرابی، نمونه‌ی خالی.</summary>
    public static ContractorInfo Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new ContractorInfo();

            var loaded = JsonSerializer.Deserialize<ContractorInfo>(File.ReadAllText(path), Options)
                         ?? new ContractorInfo();
            loaded.MergeLegacyImages();
            return loaded;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // نبودِ مشخصات مجری نباید جلوی باز شدن برنامه را بگیرد.
            return new ContractorInfo();
        }
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
    }
}
