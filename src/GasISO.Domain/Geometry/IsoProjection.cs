namespace GasISO.Domain.Geometry;

/// <summary>
/// تصویر ایزومتریک: تبدیل مختصات سه‌بعدی مدل به مختصات دوبعدی صفحه و بالعکس.
/// محورهای X و Y روی صفحه با زاویه ۳۰ درجه دیده می‌شوند و Z قائم است.
/// </summary>
/// <remarks>
/// دستگاه صفحه: X به راست، Y به <b>پایین</b> مثبت است (قرارداد رایج بوم گرافیکی).
/// </remarks>
public static class IsoProjection
{
    /// <summary>کسینوس ۳۰ درجه — ضریب افقی محورهای مایل.</summary>
    public static readonly double Cos30 = Math.Sqrt(3) / 2.0;

    /// <summary>سینوس ۳۰ درجه — ضریب قائم محورهای مایل.</summary>
    public const double Sin30 = 0.5;

    /// <summary>تصویر نقطه‌ی سه‌بعدی روی صفحه.</summary>
    public static (double X, double Y) Project(Point3 p) =>
        ((p.X - p.Y) * Cos30,
         -(p.Z + (p.X + p.Y) * Sin30));

    /// <summary>
    /// بازگرداندن نقطه‌ی صفحه به فضای سه‌بعدی روی صفحه‌ی افقی <paramref name="atZ"/>.
    /// چون تصویر ایزومتریک یک‌به‌یک نیست، ارتفاع باید داده شود.
    /// </summary>
    public static Point3 Unproject(double screenX, double screenY, double atZ = 0)
    {
        // screenX = (x - y) * cos30            → x - y = screenX / cos30
        // screenY = -(z + (x + y) * sin30)     → x + y = (-screenY - z) / sin30
        double diff = screenX / Cos30;
        double sum = (-screenY - atZ) / Sin30;
        return new Point3((sum + diff) / 2.0, (sum - diff) / 2.0, atZ);
    }

    /// <summary>زاویه‌ی نمایش هر جهت روی صفحه، بر حسب درجه (۰ = راست، پادساعتگرد).</summary>
    public static double ScreenAngleDegrees(IsoDirection d)
    {
        var (dx, dy, dz) = d.UnitVector();
        var (sx, sy) = Project(new Point3(dx, dy, dz));
        double deg = Math.Atan2(-sy, sx) * 180.0 / Math.PI;
        return deg < 0 ? deg + 360 : deg;
    }

    /// <summary>
    /// نزدیک‌ترین جهت ایزومتریک به بردار کشیده‌شده روی صفحه — پایه‌ی snapping.
    /// </summary>
    public static IsoDirection SnapToNearestDirection(double dxScreen, double dyScreen)
    {
        IsoDirection best = IsoDirection.XPlus;
        double bestDot = double.NegativeInfinity;
        double len = Math.Sqrt(dxScreen * dxScreen + dyScreen * dyScreen);
        if (len < 1e-9) return best;

        foreach (var d in IsoDirectionExtensions.All)
        {
            var (ux, uy, uz) = d.UnitVector();
            var (px, py) = Project(new Point3(ux, uy, uz));
            double plen = Math.Sqrt(px * px + py * py);
            if (plen < 1e-9) continue;
            double dot = (dxScreen * px + dyScreen * py) / (len * plen);
            if (dot > bestDot) { bestDot = dot; best = d; }
        }
        return best;
    }
}
