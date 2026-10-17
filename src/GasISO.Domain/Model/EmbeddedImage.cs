using System.Text.Json.Serialization;

namespace GasISO.Domain.Model;

/// <summary>
/// تصویری که <b>داخل</b> فایل نقشه ذخیره می‌شود، نه به‌صورت ارجاع به مسیر.
/// </summary>
/// <remarks>
/// دلیل جاسازی: نقشه اغلب برای همکار یا شرکت گاز فرستاده می‌شود. اگر فقط مسیر
/// ذخیره می‌شد، مهر و امضا و کروکی روی رایانه‌ی مقصد گم می‌شدند و نقشه ناقص
/// می‌رسید. همان اصلی که برای مشخصات مصرف‌کننده‌ها هم به‌کار رفت: فایل خودبسنده باشد.
/// <para>
/// <see cref="Data"/> از نوع <c>byte[]</c> است و <c>System.Text.Json</c> آن را
/// خودکار به base64 تبدیل می‌کند.
/// </para>
/// </remarks>
public sealed class EmbeddedImage
{
    /// <summary>بیشینه‌ی حجم مجاز پس از کوچک‌سازی — نگهبان بزرگ شدن بی‌رویه‌ی فایل نقشه.</summary>
    public const int MaxBytes = 3 * 1024 * 1024;

    /// <summary>نام فایل اصلی، فقط برای نمایش به کاربر.</summary>
    public string? FileName { get; set; }

    /// <summary>بایت‌های تصویر (PNG یا JPEG).</summary>
    public byte[]? Data { get; set; }

    [JsonIgnore]
    public bool IsEmpty => Data is null || Data.Length == 0;

    public static EmbeddedImage FromBytes(byte[] data, string? fileName) =>
        new() { Data = data, FileName = fileName };

    /// <summary>
    /// نسخه‌ی جدا از همین تصویر — تا دیالوگ‌ها روی <b>کپی</b> کار کنند و
    /// «انصراف» واقعاً چیزی را تغییر نداده باشد.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم شد:</b> <c>ImagePicker</c> مستقیم روی همان شیئی می‌نوشت که
    /// در سند نشسته بود. کاربر مهر مالک را عوض یا حذف می‌کرد، «انصراف» می‌زد،
    /// و تغییر <b>می‌ماند</b> — بدتر اینکه سند «ذخیره‌نشده» هم علامت نمی‌خورد،
    /// چون آن کار فقط در <c>OnOk</c> انجام می‌شد. یعنی بستن برنامه بدون هیچ
    /// هشداری، و از دست رفتن خاموشِ تصویر. همان قاعده‌ای که ویرایشگر پلان از
    /// اول رعایتش می‌کرد.
    /// <para>
    /// بایت‌ها <b>به اشتراک گذاشته می‌شوند</b> نه کپی: هیچ‌جا محتوای آرایه در
    /// جا تغییر نمی‌کند و همیشه کل مرجع جایگزین می‌شود، پس کپی کردن تا سه
    /// مگابایت بی‌دلیل بود.
    /// </para>
    /// </remarks>
    public EmbeddedImage Copy() => new() { Data = Data, FileName = FileName };
}
