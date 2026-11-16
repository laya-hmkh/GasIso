using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ابعاد برگه‌ی نقشه بر حسب <b>پوینت</b> (واحد بومی PDF، ۷۲ در هر اینچ).
/// </summary>
/// <remarks>
/// <b>چیدمان از برگه‌ی نمونه‌ی کارفرما می‌آید</b> (<c>new-appeariance</c>، ۱۴۰۵/۰۸/۲۵):
/// <code>
///  ┌──────────────────────────┬──────┬──────────┬──────────┐
///  │                          │ تعهد │  جدول    │ توضیحات  │
///  │          پلان            │  ات  │  ظرفیت   ├──────────┤
///  │                          │ مالک │ تعهد اجناس│  کروکی   │
///  ├──────────────────────────┴───┬──┴──────────┴──────────┤
///  │                              │                        │
///  │         ایزومتریک        [شماره]│      کادر عنوان       │
///  │                              │                        │
///  └──────────────────────────────┴────────────────────────┘
/// </code>
/// نسبت‌ها از روی همان برگه اندازه گرفته شده‌اند. پیش‌تر ایزومتریک چپ، پلان راست و
/// جدول ظرفیت و کادر عنوان دو نوار تمام‌عرض پایین بودند.
/// </remarks>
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

    /// <summary>کادر بیرونی نقشه.</summary>
    public static SKRect Frame => new(
        MarginPt, MarginPt, WidthPt - MarginPt, HeightPt - MarginPt);

    // نسبت‌های برگه‌ی نمونه، از چپ به راست و از بالا به پایین.
    private const float TopBandRatio = 0.43f;      // ارتفاع نوار بالا (پلان، تعهدات، جدول، توضیحات)
    private const float PlanRight = 0.485f;        // پایان پلان / آغاز ستون تعهدات
    private const float ObligationsRight = 0.595f; // پایان ستون تعهدات / آغاز جدول ظرفیت
    private const float CapacityRight = 0.805f;    // پایان جدول ظرفیت / آغاز توضیحات و کروکی
    private const float NotesBottomRatio = 0.52f;  // سهم توضیحات از ستونِ توضیحات و کروکی
    private const float TitleBlockLeft = 0.674f;   // آغاز کادر عنوان در نیمه‌ی پایین

    private static float X(float ratio) => Frame.Left + Frame.Width * ratio;
    private static float TopBandBottom => Frame.Top + Frame.Height * TopBandRatio;

    /// <summary>پلان — بالا، سمت چپ.</summary>
    public static SKRect PlanArea => new(Frame.Left, Frame.Top, X(PlanRight), TopBandBottom);

    /// <summary>متن تعهدات و امضای مالک — ستون باریک کنار پلان.</summary>
    public static SKRect ObligationsArea =>
        new(X(PlanRight), Frame.Top, X(ObligationsRight), TopBandBottom);

    /// <summary>جدول ظرفیت لوله (و تعهد اجناس زیرش).</summary>
    public static SKRect CapacityArea =>
        new(X(ObligationsRight), Frame.Top, X(CapacityRight), TopBandBottom);

    /// <summary>توضیحات — گوشه‌ی بالا-راست.</summary>
    public static SKRect NotesArea => new(
        X(CapacityRight), Frame.Top, Frame.Right,
        Frame.Top + (TopBandBottom - Frame.Top) * NotesBottomRatio);

    /// <summary>کروکی محل — زیر توضیحات.</summary>
    public static SKRect SketchArea =>
        new(X(CapacityRight), NotesArea.Bottom, Frame.Right, TopBandBottom);

    /// <summary>کادر عنوان — پایین، سمت راست.</summary>
    public static SKRect TitleBlock => new(X(TitleBlockLeft), TopBandBottom, Frame.Right, Frame.Bottom);

    /// <summary>ایزومتریک — پایین، سمت چپ (شامل ستون شماره‌ی نقشه در لبه‌ی راستش).</summary>
    public static SKRect IsometricArea => new(Frame.Left, TopBandBottom, X(TitleBlockLeft), Frame.Bottom);
}
