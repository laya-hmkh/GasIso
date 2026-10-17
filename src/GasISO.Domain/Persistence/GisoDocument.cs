using GasISO.Domain.Model;

namespace GasISO.Domain.Persistence;

/// <summary>یک سند کامل GasISO — شبکه به‌همراه اطلاعات پروژه و وضعیت نما.</summary>
public sealed class GisoDocument
{
    public GasNetwork Network { get; init; } = new();

    /// <summary>پلان دست‌کشیده — برای نقشه‌های قدیمی که تصویر پلان ندارند.</summary>
    public BuildingPlan Plan { get; init; } = new();

    public ProjectMetadata Metadata { get; init; } = new();
    public ViewState View { get; set; } = new();

    /// <summary>
    /// چیزهایی که هنگام خواندن فایل درست نبودند ولی مانع باز شدن نقشه نشدند.
    /// </summary>
    /// <remarks>
    /// میان دو حالت افراطی است: پرتاب استثنا نقشه را کلاً غیرقابل‌باز می‌کند و
    /// کار کاربر را گروگان می‌گیرد؛ بی‌صدا رد شدن هم داده را بدون اطلاع او دور
    /// می‌ریزد. اینجا نقشه باز می‌شود و <b>کاربر می‌فهمد چه چیزی از دست رفت</b>.
    /// <para>
    /// نمونه‌ی واقعی که این را لازم کرد: سایز دستیِ لوله با کلیدی ذخیره می‌شود که
    /// اگر در کاتالوگ نباشد، پیش‌تر بی‌صدا <c>null</c> می‌شد و لوله به سایز
    /// محاسبه‌شده برمی‌گشت. روی سندی که قرار است سال‌ها بعد همان اعداد را
    /// بازتولید کند، این از دست رفتن خاموشِ تصمیم مهندس است.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>وضعیت نما، تا فایل با همان زوم و موقعیت قبلی باز شود.</summary>
public sealed class ViewState
{
    /// <summary>کران‌های مجاز بزرگ‌نمایی — پیکسل به ازای هر سانتی‌متر.</summary>
    /// <remarks>
    /// اینجا در لایه‌ی دامنه‌اند تا هم بارگذاری فایل و هم زوم بوم از یک مرجع
    /// تغذیه کنند؛ پیش‌تر همین دو عدد در سه جای لایه‌ی رابط تکرار شده بودند.
    /// </remarks>
    public const double MinScale = 0.02;
    public const double MaxScale = 20.0;

    /// <summary>مقدار پیش‌فرض بزرگ‌نمایی برای نقشه‌ی تازه.</summary>
    public const double DefaultScale = 0.5;

    public double Scale { get; set; } = DefaultScale;
    public double PanX { get; set; }
    public double PanY { get; set; }

    /// <summary>
    /// برگرداندن مقدارهای نامعتبر به حالت سالم، هنگام خواندن فایل.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم است:</b> وضعیت نما تنها بخشی از فایل بود که هیچ نگهبانی
    /// نداشت. یک <c>.giso</c> دستکاری‌شده یا آسیب‌دیده با <c>"scale": 0</c>
    /// سالم بارگذاری می‌شد و بعد <c>IsoCanvasRenderer.ToModel</c> بر صفر تقسیم
    /// می‌کرد: مختصات <c>NaN</c> و <c>Infinity</c> می‌شدند، گره‌ی بعدی با همان
    /// مختصات ساخته می‌شد، و دو دقیقه بعد ذخیره‌ی خودکار می‌شکست — همان چرخه‌ی
    /// کرشی که <c>NonFiniteNumberTests</c> برای کادر طول بسته بود، فقط از یک
    /// در دیگر.
    /// <para>
    /// مقدار خراب <b>اصلاح</b> می‌شود نه اینکه فایل رد شود: وضعیت نما تزئین
    /// است، و گروگان گرفتن کل نقشه به‌خاطر یک عدد زوم درست نیست — همان قاعده‌ای
    /// که <c>PlanBackdrop.IsUsable</c> رعایت می‌کند.
    /// </para>
    /// </remarks>
    public void Sanitize()
    {
        Scale = double.IsFinite(Scale)
            ? Math.Clamp(Scale, MinScale, MaxScale)
            : DefaultScale;

        if (!double.IsFinite(PanX)) PanX = 0;
        if (!double.IsFinite(PanY)) PanY = 0;
    }
}
