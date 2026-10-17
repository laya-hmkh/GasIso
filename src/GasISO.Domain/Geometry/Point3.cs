namespace GasISO.Domain.Geometry;

/// <summary>نقطه در فضای سه‌بعدی مدل. واحد: سانتی‌متر.</summary>
/// <remarks>
/// مدل مختصات سه‌بعدی نگه می‌دارد تا طول لوله‌ها <b>طول واقعی</b> باشد، نه طول تصویرشده.
/// اعداد روی نقشه‌های ایزومتریک گاز طول واقعی‌اند.
/// </remarks>
public readonly record struct Point3(double X, double Y, double Z)
{
    public static readonly Point3 Origin = new(0, 0, 0);

    public Point3 Translate(IsoDirection dir, double lengthCm)
    {
        var (dx, dy, dz) = dir.UnitVector();
        return new Point3(X + dx * lengthCm, Y + dy * lengthCm, Z + dz * lengthCm);
    }

    public double DistanceTo(Point3 other)
    {
        double dx = X - other.X, dy = Y - other.Y, dz = Z - other.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>
    /// محور ایزومتریکی که از این نقطه به <paramref name="other"/> می‌رود.
    /// اگر پاره‌خط روی هیچ محوری نباشد (نقشه‌ی دستکاری‌شده)، null برمی‌گرداند.
    /// </summary>
    public IsoDirection? AxisTo(Point3 other)
    {
        const double eps = 1e-6;
        double dx = other.X - X, dy = other.Y - Y, dz = other.Z - Z;

        bool onX = Math.Abs(dx) > eps, onY = Math.Abs(dy) > eps, onZ = Math.Abs(dz) > eps;
        if (onX && !onY && !onZ) return dx > 0 ? IsoDirection.XPlus : IsoDirection.XMinus;
        if (onY && !onX && !onZ) return dy > 0 ? IsoDirection.YPlus : IsoDirection.YMinus;
        if (onZ && !onX && !onY) return dz > 0 ? IsoDirection.ZPlus : IsoDirection.ZMinus;
        return null;
    }

    public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
}
