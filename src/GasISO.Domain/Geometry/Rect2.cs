namespace GasISO.Domain.Geometry;

/// <summary>
/// مستطیل هم‌راستا با محورها روی سطح ترسیم.
/// </summary>
/// <remarks>
/// دستگاهش همان دستگاه بوم است: <c>Top</c> از <c>Bottom</c> کوچک‌تر است چون
/// محور Y رو به پایین مثبت است — مثل <see cref="Point2"/>.
/// <para>
/// <b>چرا نوع خودمان و نه <c>SKRect</c>:</b> این ریاضی در لایه‌ی دامنه است تا
/// تست خودکار داشته باشد، و دامنه طبق قاعده‌ی معماری هرگز به SkiaSharp وابسته
/// نمی‌شود. لایه‌ی رابط، تبدیلش را انجام می‌دهد.
/// </para>
/// </remarks>
public readonly record struct Rect2(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;

    public bool Contains(Point2 p) =>
        p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    /// <summary>آیا دو مستطیل هم‌پوشانی دارند؟ تماس لبه‌به‌لبه هم‌پوشانی نیست.</summary>
    public bool Overlaps(Rect2 other) =>
        Left < other.Right && Right > other.Left &&
        Top < other.Bottom && Bottom > other.Top;

    /// <summary>فاصله‌ی نقطه تا نزدیک‌ترین جای مستطیل؛ داخل مستطیل صفر است.</summary>
    public double DistanceTo(Point2 p)
    {
        double dx = Math.Max(Math.Max(Left - p.X, 0), p.X - Right);
        double dy = Math.Max(Math.Max(Top - p.Y, 0), p.Y - Bottom);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public override string ToString() =>
        $"[{Left:0.##},{Top:0.##} → {Right:0.##},{Bottom:0.##}]";
}
