namespace GasISO.Domain.Geometry;

/// <summary>
/// نقطه در فضای دوبعدی پلان. واحد: سانتی‌متر.
/// </summary>
/// <remarks>
/// پلان برخلاف ایزومتریک، تصویر تخت ساختمان است و مختصات سه‌بعدی لازم ندارد.
/// محور Y رو به <b>پایین</b> مثبت است تا با دستگاه بوم یکی باشد و ترسیم
/// نیازی به وارونه‌سازی نداشته باشد.
/// </remarks>
public readonly record struct Point2(double X, double Y)
{
    public static readonly Point2 Zero = new(0, 0);

    public double DistanceTo(Point2 other)
    {
        double dx = X - other.X, dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>نقطه‌ی میانی این پاره‌خط.</summary>
    public Point2 MidpointTo(Point2 other) => new((X + other.X) / 2, (Y + other.Y) / 2);

    public override string ToString() => $"({X:0.##}, {Y:0.##})";
}
