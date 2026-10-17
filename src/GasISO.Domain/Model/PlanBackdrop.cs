using System.Text.Json.Serialization;

namespace GasISO.Domain.Model;

/// <summary>
/// جای‌گذاری تصویر پلان زیر بوم ویرایشگر، برای روگرفت.
/// </summary>
/// <remarks>
/// <b>چرا این در فایل نقشه ذخیره می‌شود:</b> کاربر تصویر پلان را زیر بوم
/// می‌گذارد، اندازه و جایش را تنظیم می‌کند و بعد دیوارها و مسیر لوله را رویش
/// می‌کشد. اگر جای‌گذاری ذخیره نشود، دفعه‌ی بعد که ویرایشگر باز شود تصویر به
/// حالت پیش‌فرض برمی‌گردد و دیگر با چیزی که قبلاً کشیده شده جور در نمی‌آید —
/// یعنی ادامه‌ی کار عملاً غیرممکن می‌شود.
/// <para>
/// نیازی به بالا بردن <c>formatVersion</c> نیست: کلید تازه‌ای در بخش
/// <c>metadata</c> است و فایل‌های قدیمی که ندارندش با مقدار پیش‌فرض باز
/// می‌شوند — همان قاعده‌ی <c>TagOffset</c> و <c>ColorHex</c>.
/// </para>
/// <para>
/// خودِ بایت‌های تصویر اینجا نیست؛ در <see cref="ProjectMetadata.PlanImage"/>
/// می‌ماند. این کلاس فقط می‌گوید آن تصویر <b>کجا</b> و با <b>چه اندازه‌ای</b>
/// روی دستگاه مختصات پلان می‌نشیند.
/// </para>
/// </remarks>
public sealed class PlanBackdrop
{
    /// <summary>کمینه و بیشینه‌ی مقیاس مجاز، بر حسب سانتی‌متر به ازای هر پیکسل تصویر.</summary>
    /// <remarks>
    /// کران‌ها سخاوتمندند ولی بی‌کران نیستند: مقیاس صفر تصویر را ناپدید می‌کند و
    /// مقیاس نجومی، تبدیل مختصات را به بی‌نهایت می‌برد و بوم را قفل می‌کند.
    /// </remarks>
    public const double MinCmPerPixel = 0.01;
    public const double MaxCmPerPixel = 100.0;

    /// <summary>سانتی‌متر واقعی به ازای هر پیکسل تصویر.</summary>
    /// <remarks>
    /// پیش‌فرض ۱ یعنی تصویر ۱۴۰۰ پیکسلی (سقف <c>ImageLoader</c>) چهارده متر
    /// عرض می‌گیرد — اندازه‌ی معقول یک پلان مسکونی، پس کاربر معمولاً فقط کمی
    /// تنظیمش می‌کند نه اینکه از صفر شروع کند.
    /// </remarks>
    public double CmPerPixel { get; set; } = 1.0;

    /// <summary>مختصات <b>مرکز</b> تصویر روی دستگاه پلان، به سانتی‌متر.</summary>
    /// <remarks>
    /// مرکز ذخیره می‌شود نه گوشه، تا تغییر مقیاس تصویر را از زیر دست کاربر
    /// بیرون نکشد؛ با گوشه، هر بار بزرگ‌نمایی، تصویر به یک سمت فرار می‌کرد.
    /// </remarks>
    public double CenterXCm { get; set; }
    public double CenterYCm { get; set; }

    /// <summary>آیا پس‌زمینه نمایش داده شود؟</summary>
    /// <remarks>
    /// پس از تمام شدن روگرفت، کاربر معمولاً می‌خواهد فقط خطوط کشیده‌شده را
    /// ببیند. خاموش کردن پس‌زمینه تصویر را از سند حذف نمی‌کند.
    /// </remarks>
    public bool Visible { get; set; } = true;

    /// <summary>شفافیت پس‌زمینه (۰ تا ۱) — تصویر کم‌رنگ، خطوط روی آن خوانا.</summary>
    public double Opacity { get; set; } = 0.55;

    /// <summary>مقیاس معتبر؟ مقدار نامتناهی یا خارج از کران رد می‌شود.</summary>
    /// <remarks>
    /// همان نگهبان <c>IsFinite</c> که در <c>ParseLength</c> و
    /// <c>SiteLocation.Build</c> هست: مقدار <c>NaN</c> در فایل نقشه،
    /// <c>System.Text.Json</c> را هنگام ذخیره می‌شکند و کرش دوره‌ای می‌سازد.
    /// <para>
    /// <c>JsonIgnore</c> لازم است: خاصیت فقط‌خواندنی هم سریال می‌شود و کلید
    /// مرده‌ای در فایل نقشه می‌گذارد که هرگز خوانده نمی‌شود — همان قاعده‌ای که
    /// برای <see cref="EmbeddedImage.IsEmpty"/> رعایت شده است.
    /// </para>
    /// </remarks>
    [JsonIgnore]
    public bool IsUsable =>
        double.IsFinite(CmPerPixel) &&
        CmPerPixel is >= MinCmPerPixel and <= MaxCmPerPixel &&
        double.IsFinite(CenterXCm) && double.IsFinite(CenterYCm);

    /// <summary>عرض تصویر روی پلان، بر حسب متر.</summary>
    public double WidthM(int pixelWidth) => pixelWidth * CmPerPixel / 100.0;

    /// <summary>
    /// تنظیم مقیاس از روی عرض دلخواه کاربر بر حسب متر.
    /// </summary>
    /// <returns><c>false</c> اگر مقدار خواسته‌شده معتبر نباشد؛ مقیاس دست‌نخورده می‌ماند.</returns>
    public bool TrySetWidthM(double widthM, int pixelWidth)
    {
        if (pixelWidth <= 0 || !double.IsFinite(widthM) || widthM <= 0) return false;

        double cmPerPixel = widthM * 100.0 / pixelWidth;
        if (!double.IsFinite(cmPerPixel)) return false;
        if (cmPerPixel is < MinCmPerPixel or > MaxCmPerPixel) return false;

        CmPerPixel = cmPerPixel;
        return true;
    }

    /// <summary>کپی مستقل — ویرایشگر روی نسخه‌ی کاری کار می‌کند تا «انصراف» واقعاً برگرداند.</summary>
    public PlanBackdrop Clone() => new()
    {
        CmPerPixel = CmPerPixel,
        CenterXCm = CenterXCm,
        CenterYCm = CenterYCm,
        Visible = Visible,
        Opacity = Opacity
    };
}
