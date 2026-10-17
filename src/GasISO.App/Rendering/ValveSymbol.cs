using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Rendering;

/// <summary>
/// علامت شیر روی نقشه — «پاپیون» استاندارد نقشه‌های ایزومتریک.
/// </summary>
/// <remarks>
/// هر مصرف‌کننده طبق ضوابط شیر قطع اختصاصی دارد، پس علامت آن از روی خود نقشه
/// استنتاج می‌شود و گره‌ی جداگانه‌ای در مدل ساخته نمی‌شود. این تصمیم عمدی است:
/// درج گره، توپولوژی شبکه را عوض می‌کرد و برآورد زانویی و تبدیل را — که بر
/// پایه‌ی تعداد لوله‌های هر گره کار می‌کنند — به‌هم می‌ریخت.
/// <para>
/// هر دو رندرر (بوم صفحه و برگه‌ی A3) از همین‌جا تغذیه می‌شوند تا نقشه‌ی روی
/// صفحه و نقشه‌ی چاپی هرگز از هم جدا نیفتند.
/// </para>
/// </remarks>
public static class ValveSymbol
{
    /// <summary>
    /// علامت شیر هر مصرف‌کننده را روی لوله‌ی ورودی‌اش می‌کشد.
    /// </summary>
    /// <param name="toScreen">تبدیل نقطه‌ی مدل به مختصات سطح ترسیم.</param>
    /// <param name="offset">فاصله‌ی علامت از گره‌ی مصرف‌کننده، در واحد همان سطح.</param>
    /// <param name="size">نیم‌طول پاپیون، در واحد همان سطح.</param>
    public static void DrawConsumerValves(
        SKCanvas canvas, GasNetwork network,
        Func<Domain.Geometry.Point3, SKPoint> toScreen,
        float offset, float size)
    {
        using var paint = new SKPaint
        {
            Color = new SKColor(0x22, 0x22, 0x22),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        foreach (var node in network.Nodes)
        {
            if (node.Kind != NodeKind.Consumer) continue;

            var pipe = network.PipesAt(node).FirstOrDefault();
            if (pipe is null) continue;   // مصرف‌کننده‌ی معلق، هنوز لوله ندارد

            var other = pipe.From == node ? pipe.To : pipe.From;
            var at = toScreen(node.Position);
            var from = toScreen(other.Position);

            float dx = from.X - at.X, dy = from.Y - at.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);

            // روی لوله‌ی خیلی کوتاه جا نیست و علامت روی خود گره می‌افتد.
            if (len < offset + size * 2) continue;

            var centre = new SKPoint(at.X + dx / len * offset, at.Y + dy / len * offset);
            float angle = MathF.Atan2(dy, dx) * 180f / MathF.PI;

            DrawBowtie(canvas, centre, angle, size, paint);
        }
    }

    /// <summary>
    /// پاپیون ►◄ : دو مثلث که نوکشان در مرکز به هم می‌رسد.
    /// </summary>
    /// <remarks>
    /// <b>عمومی است تا شیرهای صریح نقشه هم از همین‌جا بیایند.</b> شیر
    /// مصرف‌کننده از روی توپولوژی استنتاج می‌شود و گره‌ی <c>NodeKind.Valve</c>
    /// را کاربر خودش می‌گذارد؛ ولی هر دو یک چیزند و باید یک شکل داشته باشند.
    /// دو پیاده‌سازی از یک علامت، همان الگویی است که این پروژه بارها بابتش
    /// هزینه داده است.
    /// </remarks>
    public static void DrawBowtie(SKCanvas canvas, SKPoint centre, float angleDeg, float s,
                                  SKPaint paint)
    {
        float h = s * 0.8f;

        using var path = new SKPath();
        path.MoveTo(-s, -h); path.LineTo(-s, h); path.LineTo(0, 0); path.Close();
        path.MoveTo(s, -h); path.LineTo(s, h); path.LineTo(0, 0); path.Close();

        canvas.Save();
        canvas.Translate(centre.X, centre.Y);
        canvas.RotateDegrees(angleDeg);
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }
}
