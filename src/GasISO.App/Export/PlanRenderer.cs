using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ترسیم پلان ساختمان. همین کلاس هم در ویرایشگر پلان و هم روی برگه‌ی A3
/// استفاده می‌شود تا آنچه کاربر می‌بیند دقیقاً همان چیزی باشد که چاپ می‌شود.
/// </summary>
public sealed class PlanRenderer(PersianText text)
{
    /// <summary>ضخامت دیوار روی بوم، بر حسب واحد بوم.</summary>
    public float WallWidth { get; set; } = 3f;

    public float LabelSize { get; set; } = 11f;

    private static readonly SKColor WallColor = new(0x22, 0x22, 0x22);

    /// <summary>
    /// رنگ مؤثر یک خط: رنگ دلخواه کاربر، وگرنه پیش‌فرض نوعش.
    /// </summary>
    /// <remarks>
    /// مرجع رنگ‌ها <see cref="PlanPalette"/> در لایه‌ی دامنه است، نه اینجا —
    /// چون ویرایشگر پلان هم باید همان فهرست را نشان بدهد و دو جا نگه داشتنش
    /// یعنی روزی از هم دور می‌افتند.
    /// </remarks>
    private static SKColor ColorOf(PlanElement element) =>
        SKColor.TryParse(PlanPalette.EffectiveColor(element), out var c) ? c : WallColor;

    /// <summary>
    /// ترسیم پلان با تبدیل دلخواه از مختصات مدل به بوم.
    /// </summary>
    /// <param name="toCanvas">تبدیل نقطه‌ی پلان (سانتی‌متر) به مختصات بوم.</param>
    public void Render(SKCanvas canvas, BuildingPlan plan, Func<Point2, SKPoint> toCanvas)
    {
        // رنگ هر قلم پیش از ترسیم هر خط تنظیم می‌شود؛ بقیه‌ی مشخصات ثابت است.
        using var wall = new SKPaint
        {
            StrokeWidth = WallWidth,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Square,
            IsAntialias = true
        };
        using var door = new SKPaint
        {
            StrokeWidth = WallWidth * 0.7f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };
        using var window = new SKPaint
        {
            StrokeWidth = WallWidth * 0.5f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        // ترتیب ترسیم مهم است: بازشوها باید روی دیوار بنشینند، نه زیر آن.
        // در و پنجره اول دیوار زیرشان را با یک نوار سفید پاک می‌کنند.
        using var mask = new SKPaint
        {
            Color = SKColors.White,
            StrokeWidth = WallWidth * 1.8f,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Butt
        };

        foreach (var element in plan.Elements.Where(e => e.Kind == PlanElementKind.Wall))
        {
            wall.Color = ColorOf(element);
            canvas.DrawLine(toCanvas(element.Start), toCanvas(element.End), wall);
        }

        foreach (var element in plan.Elements)
        {
            // بازشوها فقط در و پنجره‌اند. شرط صریح نوشته شده نه «هرچه دیوار
            // نیست»: با آن شکل، هر نوع تازه‌ای که به enum اضافه شود بی‌صدا
            // به‌شکل پنجره کشیده می‌شد — دقیقاً همان اتفاقی که برای «مسیر لوله»
            // نزدیک بود بیفتد.
            if (element.Kind is not (PlanElementKind.Door or PlanElementKind.Window)) continue;

            var a = toCanvas(element.Start);
            var b = toCanvas(element.End);

            canvas.DrawLine(a, b, mask);

            if (element.Kind == PlanElementKind.Door)
            {
                door.Color = ColorOf(element);
                DrawDoor(canvas, a, b, door);
            }
            else
            {
                window.Color = ColorOf(element);
                DrawWindow(canvas, a, b, window, WallWidth);
            }
        }

        DrawPipeRoutes(canvas, plan, toCanvas);
        DrawSymbols(canvas, plan, toCanvas);

        using var labelPaint = new SKPaint
        {
            Color = WallColor,
            TextSize = LabelSize,
            IsAntialias = true
        };

        foreach (var label in plan.Labels)
        {
            var p = toCanvas(label.Position);
            text.Draw(canvas, label.Text, p.X, p.Y, labelPaint, TextAnchor.Center);
        }
    }

    /// <summary>نیم‌اندازه‌ی نماد نسبت به ضخامت دیوار — تا با مقیاس برگه کوچک شود.</summary>
    private float SymbolSize => WallWidth * 2.6f;

    /// <summary>
    /// نمادهای علمک، کنتور و شیر روی پلان.
    /// </summary>
    /// <remarks>
    /// شکل‌ها از <see cref="Rendering.NodeSymbol"/> می‌آیند — <b>همان</b> مرجعی
    /// که نقشه‌ی ایزومتریک از آن تغذیه می‌شود — و برچسبشان از
    /// <see cref="NodeTags"/>. کاربر همان علامتی را روی پلان می‌بیند که روی
    /// ایزومتریک دیده، و اگر روزی شکل کنتور عوض شود هر دو با هم عوض می‌شوند.
    /// <para>
    /// <b>پس از مسیر لوله کشیده می‌شوند:</b> نماد باید روی خط بنشیند نه زیرش —
    /// همان ترتیبی که بازشوها نسبت به دیوار دارند.
    /// </para>
    /// </remarks>
    private void DrawSymbols(SKCanvas canvas, BuildingPlan plan, Func<Point2, SKPoint> toCanvas)
    {
        if (plan.Symbols.Count == 0) return;

        using var labelPaint = new SKPaint
        {
            Color = WallColor,
            TextSize = LabelSize * 0.92f,
            IsAntialias = true
        };

        float size = SymbolSize;

        foreach (var symbol in plan.Symbols)
        {
            var at = toCanvas(symbol.Position);
            var kind = symbol.ToNodeKind();

            // زاویه از نزدیک‌ترین مسیر لوله می‌آید، نه از مقداری ذخیره‌شده:
            // مسیر لوله ممکن است بعداً بازکشیده شود و زاویه‌ی کهنه جا بماند.
            float angle = (float)plan.SymbolAngleDegrees(symbol);

            Rendering.NodeSymbol.Draw(canvas, kind, at, size, angle);

            // حرف کنار نماد از همان مرجع برچسب‌های ایزومتریک (R / M / V).
            if (NodeTags.DefaultFor(kind) is { Length: > 0 } tag)
                text.DrawPlain(canvas, tag, at.X + size * 0.9f, at.Y - size * 0.7f, labelPaint);
        }
    }

    /// <summary>
    /// مسیر لوله‌کشی روی پلان — خط‌چین، روی همه‌چیز.
    /// </summary>
    /// <remarks>
    /// <b>چرا آخر از همه و بدون نوار ماسک سفید:</b> مسیر لوله روی دیوار عبور
    /// می‌کند، پس نباید زیر آن گم شود؛ و برخلاف در و پنجره، دیوار زیرش را هم
    /// نباید پاک کند — دیوار همچنان آنجاست.
    /// <para>
    /// <b>چرا خط‌چین:</b> همان قاعده‌ی لوله‌ی بی‌سایز روی بوم ایزومتریک —
    /// ظاهر باید بگوید این خط از چه جنسی است. خط ممتد، مسیر لوله را با دیوار
    /// اشتباه‌گرفتنی می‌کرد، و روی برگه‌ی سیاه‌وسفیدِ چاپ‌شده رنگ به‌تنهایی
    /// کافی نیست.
    /// </para>
    /// </remarks>
    private void DrawPipeRoutes(SKCanvas canvas, BuildingPlan plan, Func<Point2, SKPoint> toCanvas)
    {
        // طول خط‌چین با ضخامت خط مقیاس می‌خورد، وگرنه روی برگه (که خطوط
        // نازک‌تر از ویرایشگر است) خط‌چین به خط ممتد می‌چسبد.
        float dashOn = WallWidth * 2.2f, dashOff = WallWidth * 1.4f;

        using var dash = SKPathEffect.CreateDash([dashOn, dashOff], 0);
        using var route = new SKPaint
        {
            StrokeWidth = WallWidth * 0.85f,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            PathEffect = dash,
            IsAntialias = true
        };

        foreach (var element in plan.Elements)
        {
            if (element.Kind != PlanElementKind.PipeRoute) continue;

            route.Color = ColorOf(element);
            canvas.DrawLine(toCanvas(element.Start), toCanvas(element.End), route);
        }
    }

    /// <summary>در: بازشو به‌همراه کمان چرخش لنگه — نماد استاندارد پلان.</summary>
    private static void DrawDoor(SKCanvas canvas, SKPoint a, SKPoint b, SKPaint paint)
    {
        canvas.DrawLine(a, b, paint);

        float dx = b.X - a.X, dy = b.Y - a.Y;
        float length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (length < 4) return;

        // کمان یک‌چهارم دایره از نقطه‌ی لولا
        var box = new SKRect(a.X - length, a.Y - length, a.X + length, a.Y + length);
        float start = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);

        using var arc = new SKPaint
        {
            Color = paint.Color.WithAlpha(0x88),
            StrokeWidth = paint.StrokeWidth * 0.6f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };
        canvas.DrawArc(box, start, -90, false, arc);
    }

    /// <summary>پنجره: دو خط موازی — نماد استاندارد پلان.</summary>
    /// <param name="wallWidth">
    /// فاصله‌ی دو خط از ضخامت دیوار گرفته می‌شود، وگرنه پنجره زیر خط دیوار گم می‌شود.
    /// </param>
    private static void DrawWindow(SKCanvas canvas, SKPoint a, SKPoint b, SKPaint paint,
                                   float wallWidth)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
        {
            canvas.DrawLine(a, b, paint);
            return;
        }

        float offset = wallWidth * 0.7f;
        float nx = -dy / length * offset, ny = dx / length * offset;

        canvas.DrawLine(a.X + nx, a.Y + ny, b.X + nx, b.Y + ny, paint);
        canvas.DrawLine(a.X - nx, a.Y - ny, b.X - nx, b.Y - ny, paint);
    }
}
