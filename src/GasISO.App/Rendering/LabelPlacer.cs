using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Rendering;

/// <summary>جای نهایی یک برچسب، در مختصات سطح ترسیم Skia.</summary>
/// <param name="Origin">خط پایه‌ی متن — همان چیزی که به <c>DrawText</c> می‌رود.</param>
/// <param name="Bounds">کادر برچسب، برای آزمون برخورد ماوس.</param>
public readonly record struct LabelPlacement(SKPoint Origin, SKRect Bounds);

/// <summary>
/// پل میان جای‌گذارِ برچسبِ لایه‌ی دامنه و بوم SkiaSharp.
/// </summary>
/// <remarks>
/// <b>هیچ منطقی اینجا نیست.</b> انتخاب جای برچسب در
/// <see cref="LabelLayout"/> است تا تست خودکار داشته باشد و لایه‌ی دامنه به
/// SkiaSharp وابسته نشود؛ اینجا فقط <c>Point2</c> و <c>Rect2</c> به
/// <c>SKPoint</c> و <c>SKRect</c> ترجمه می‌شوند.
/// </remarks>
public static class LabelPlacer
{
    /// <param name="toSurface">تبدیل نقطه‌ی مدل به مختصات سطح ترسیم.</param>
    /// <param name="measure">عرض متن با قلم واقعی همان سطح، نه تخمین از تعداد نویسه.</param>
    public static IReadOnlyDictionary<Guid, LabelPlacement> Place(
        GasNetwork network,
        Func<Point3, SKPoint> toSurface,
        Func<string, float> measure,
        float textHeight,
        float radius,
        float glyphRadius)
    {
        var boxes = LabelLayout.Place(
            network,
            p => ToPoint2(toSurface(p)),
            t => measure(t),
            textHeight, radius, glyphRadius);

        return boxes.ToDictionary(
            kv => kv.Key,
            kv => new LabelPlacement(ToSk(kv.Value.Origin), ToSk(kv.Value.Bounds)));
    }

    /// <summary>
    /// جای عدد طول و سایز روی هر لوله، به‌صورت نسبت روی طول آن.
    /// </summary>
    /// <remarks>
    /// باید <b>پس از</b> <see cref="Place"/> صدا زده شود: برچسب گره‌ها مانع
    /// ثابت‌اند و عددهای لوله از کنارشان رد می‌شوند، نه برعکس.
    /// </remarks>
    public static IReadOnlyDictionary<Guid, double> PlacePipeLabels(
        GasNetwork network,
        Func<Point3, SKPoint> toSurface,
        Func<Pipe, (float Width, float Height)> measure,
        float minLength,
        IReadOnlyDictionary<Guid, LabelPlacement> nodeLabels)
    {
        // آداپتور دوباره کادرها را به نوع دامنه برمی‌گرداند؛ هیچ منطقی اینجا نیست.
        var boxes = nodeLabels.ToDictionary(
            kv => kv.Key,
            kv => new LabelBox(
                ToPoint2(kv.Value.Origin),
                new Rect2(kv.Value.Bounds.Left, kv.Value.Bounds.Top,
                          kv.Value.Bounds.Right, kv.Value.Bounds.Bottom),
                Automatic: true));

        return LabelLayout.PlacePipeLabels(
            network,
            p => ToPoint2(toSurface(p)),
            pipe => { var (w, h) = measure(pipe); return ((double)w, (double)h); },
            minLength,
            boxes);
    }

    private static Point2 ToPoint2(SKPoint p) => new(p.X, p.Y);

    private static SKPoint ToSk(Point2 p) => new((float)p.X, (float)p.Y);

    private static SKRect ToSk(Rect2 r) =>
        new((float)r.Left, (float)r.Top, (float)r.Right, (float)r.Bottom);
}
