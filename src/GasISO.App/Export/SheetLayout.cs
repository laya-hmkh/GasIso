using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ابعاد برگه‌ی نقشه بر حسب <b>پوینت</b> (واحد بومی PDF، ۷۲ در هر اینچ).
/// </summary>
public static class SheetLayout
{
    private const float MmPerInch = 25.4f;
    private const float PointsPerInch = 72f;

    /// <summary>تبدیل میلی‌متر به پوینت.</summary>
    public static float Mm(float mm) => mm / MmPerInch * PointsPerInch;

    /// <summary>عرض A3 افقی — ۴۲۰ میلی‌متر.</summary>
    public static float WidthPt => Mm(420);

    /// <summary>ارتفاع A3 افقی — ۲۹۷ میلی‌متر.</summary>
    public static float HeightPt => Mm(297);

    /// <summary>حاشیه‌ی برگه.</summary>
    public static float MarginPt => Mm(8);

    /// <summary>
    /// ارتفاع نوار کادر عنوان در پایین برگه.
    /// </summary>
    /// <remarks>
    /// از ۸۶ به ۷۴ میلی‌متر کم شد تا ناحیه‌ی ترسیم بزرگ‌تر شود — خواسته‌ی
    /// کاربران. جا باز شد چون متن تعهدات از ستون مجری به توضیحات رفت و دو
    /// ردیف تکراری از توضیحات حذف شد.
    /// </remarks>
    public static float TitleBlockHeightPt => Mm(74);

    /// <summary>کادر بیرونی نقشه.</summary>
    public static SKRect Frame => new(
        MarginPt, MarginPt, WidthPt - MarginPt, HeightPt - MarginPt);

    /// <summary>ناحیه‌ی کادر عنوان — نوار پایین.</summary>
    public static SKRect TitleBlock => new(
        Frame.Left, Frame.Bottom - TitleBlockHeightPt, Frame.Right, Frame.Bottom);

    /// <summary>
    /// ارتفاع نوار جدول ظرفیت، بین ناحیه‌ی ترسیم و کادر عنوان.
    /// </summary>
    /// <remarks>
    /// جدول ۳۰ طول × ۹ سایز است. اگر مثل فایل اصلی طول‌ها را در ردیف بچینیم
    /// بلوکی بلند و باریک می‌شود که روی برگه‌ی افقی A3 جا ندارد. ترانهاده‌اش —
    /// طول‌ها در ستون، سایزها در ردیف — نواری پهن و کم‌ارتفاع می‌سازد که دقیقاً
    /// به شکل کاغذ می‌خورد و پلان و کروکی را هم دست‌نخورده می‌گذارد.
    /// </remarks>
    public static float CapacityBandHeightPt => Mm(34);

    /// <summary>نوار جدول ظرفیت — بالای کادر عنوان.</summary>
    public static SKRect CapacityBand => new(
        Frame.Left, TitleBlock.Top - CapacityBandHeightPt, Frame.Right, TitleBlock.Top);

    /// <summary>ناحیه‌ی ترسیم — بالای نوار جدول ظرفیت.</summary>
    public static SKRect DrawingArea => new(
        Frame.Left, Frame.Top, Frame.Right, CapacityBand.Top);

    /// <summary>
    /// ناحیه‌ی ایزومتریک. طبق راهنما، پلان سمت راست کاغذ قرار می‌گیرد،
    /// پس ایزومتریک سمت چپ می‌ماند.
    /// </summary>
    public static SKRect IsometricArea
    {
        get
        {
            var a = DrawingArea;
            return new SKRect(a.Left, a.Top, a.Left + a.Width * 0.58f, a.Bottom);
        }
    }

    /// <summary>ناحیه‌ی پلان — سمت راست کاغذ.</summary>
    public static SKRect PlanArea
    {
        get
        {
            var a = DrawingArea;
            return new SKRect(a.Left + a.Width * 0.58f, a.Top, a.Right, a.Bottom);
        }
    }
}
