using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Rendering;

/// <summary>
/// علامت هر گره روی نقشه.
/// </summary>
/// <remarks>
/// <b>چرا کنتور و شیر نقطه‌ی رنگی نیستند:</b> نقشه‌ی گاز روی کاغذ سفید و
/// اغلب <b>سیاه‌وسفید</b> چاپ می‌شود. نقطه‌ی آبیِ کنتور و نقطه‌ی طلاییِ شیر در
/// چاپ سیاه‌وسفید هر دو خاکستری می‌شدند و از هم — و از گره‌ی ساده — تشخیص
/// داده نمی‌شدند. علامت شکلی این وابستگی را قطع می‌کند: کنتور سه خط موازی و
/// شیر پاپیون استاندارد.
/// <para>
/// <b>هر دو رندرر از همین‌جا تغذیه می‌شوند</b> — بوم صفحه و برگه‌ی A3 — وگرنه
/// آنچه کاربر می‌بیند با آنچه چاپ می‌شود از هم جدا می‌افتد. همان قاعده‌ای که
/// برای <see cref="ValveSymbol"/> ثبت شده است.
/// </para>
/// </remarks>
public static class NodeSymbol
{
    /// <summary>رنگ علامت‌های شکلی — همان جوهر تیره‌ی پاپیون مصرف‌کننده.</summary>
    private static readonly SKColor Ink = new(0x22, 0x22, 0x22);

    /// <summary>آیا این نوع گره علامت شکلی دارد یا نقطه‌ی رنگی؟</summary>
    public static bool HasGlyph(NodeKind kind) =>
        kind is NodeKind.Meter or NodeKind.Valve;

    /// <summary>رنگ نقطه‌ی گره، برای نوع‌هایی که علامت شکلی ندارند.</summary>
    public static SKColor DotColor(NodeKind kind) => kind switch
    {
        NodeKind.ServiceInlet => SKColors.OrangeRed,
        NodeKind.Regulator => SKColors.MediumPurple,
        NodeKind.Consumer => SKColors.SeaGreen,
        _ => SKColors.DimGray
    };

    /// <summary>
    /// کشیدن یک گره: علامت شکلی برای کنتور و شیر، وگرنه نقطه‌ی رنگی.
    /// </summary>
    /// <param name="at">موقعیت گره روی سطح ترسیم.</param>
    /// <param name="size">
    /// نیم‌اندازه‌ی علامت در واحد همان سطح. روی بوم صفحه بزرگ‌تر از برگه است،
    /// چون برگه در ۳۰۰ dpi چاپ می‌شود و علامتِ درشت نقشه را شلوغ می‌کند.
    /// </param>
    /// <param name="alongDegrees">
    /// زاویه‌ی لوله‌ای که گره روی آن نشسته. <b>هر دو علامت</b> — پاپیون شیر و
    /// سه خط کنتور — در امتداد لوله می‌چرخند تا مثل نقشه‌های واقعی «روی خط»
    /// بنشینند، نه عمود یا زاویه‌دار روی آن.
    /// </param>
    public static void Draw(SKCanvas canvas, Node node, SKPoint at, float size,
                            float alongDegrees = 0f) =>
        Draw(canvas, node.Kind, at, size, alongDegrees);

    /// <summary>
    /// همان علامت، از روی <b>نوع</b> گره — بدون نیاز به یک شیء <c>Node</c>.
    /// </summary>
    /// <remarks>
    /// ویرایشگر پلان و رندرر پلان نماد می‌گذارند بی‌آنکه گره‌ای در شبکه‌ی
    /// ایزومتریک داشته باشند. این سربار وجود دارد تا آن‌ها هم از <b>همین</b>
    /// مرجع تغذیه کنند؛ کپی محلیِ شکل‌ها یعنی روزی علامت کنتور روی پلان با
    /// علامت کنتور روی ایزومتریک فرق می‌کند.
    /// </remarks>
    public static void Draw(SKCanvas canvas, NodeKind kind, SKPoint at, float size,
                            float alongDegrees = 0f)
    {
        switch (kind)
        {
            case NodeKind.Meter:
                DrawMeter(canvas, at, size, alongDegrees);
                return;

            case NodeKind.Valve:
                using (var paint = new SKPaint
                { Color = Ink, IsAntialias = true, Style = SKPaintStyle.Fill })
                {
                    ValveSymbol.DrawBowtie(canvas, at, alongDegrees, size, paint);
                }
                return;

            default:
                using (var fill = new SKPaint
                {
                    Color = DotColor(kind),
                    IsAntialias = true,
                    Style = SKPaintStyle.Fill
                })
                {
                    canvas.DrawCircle(at, kind == NodeKind.Junction
                        ? size * 0.28f : size * 0.48f, fill);
                }
                return;
        }
    }

    /// <summary>
    /// کنتور: سه خط موازی، <b>در امتداد لوله</b>.
    /// </summary>
    /// <remarks>
    /// خطوط با جهت لوله می‌چرخند تا موازی آن بمانند — نه عمود و نه زاویه‌دار.
    /// روی نقشه‌ی ایزومتریک هر لوله یکی از شش جهت را دارد و علامتِ ثابتِ افقی
    /// روی لوله‌ی قائم به‌شکل عمود در می‌آمد، که خلاف قرارداد نقشه‌کشی است:
    /// علامت باید «روی خط» بنشیند، مثل پاپیون شیر.
    /// </remarks>
    private static void DrawMeter(SKCanvas canvas, SKPoint at, float size, float angleDeg)
    {
        using var plate = new SKPaint
        { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Fill };

        using var line = new SKPaint
        {
            Color = Ink,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(0.5f, size * 0.16f),
            StrokeCap = SKStrokeCap.Butt
        };

        // در دستگاه چرخیده کشیده می‌شود تا خطوط با لوله هم‌راستا بمانند.
        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.RotateDegrees(angleDeg);

        // زمینه‌ی سفید زیر علامت: خط لوله از پشت گره رد می‌شود و بدون آن،
        // خطوط کنتور با خط لوله قاطی می‌شوند.
        canvas.DrawRect(-size, -size * 0.75f, size * 2, size * 1.5f, plate);

        float gap = size * 0.55f;
        for (int i = -1; i <= 1; i++)
            canvas.DrawLine(-size, i * gap, size, i * gap, line);

        canvas.Restore();
    }

    /// <summary>
    /// زاویه‌ی نمایشیِ لوله‌ای که گره روی آن نشسته، بر حسب درجه.
    /// </summary>
    /// <remarks>
    /// اگر گره لوله‌ای نداشته باشد (هنوز وصل نشده) صفر برمی‌گردد، یعنی علامت
    /// افقی کشیده می‌شود — بهتر از پرتاب استثنا روی نقشه‌ی نیمه‌کاره.
    /// </remarks>
    public static float PipeAngle(GasNetwork network, Node node, Func<Point3, SKPoint> toScreen)
    {
        var pipe = network.PipesAt(node).FirstOrDefault();
        if (pipe is null) return 0f;

        var other = pipe.From == node ? pipe.To : pipe.From;
        var a = toScreen(node.Position);
        var b = toScreen(other.Position);

        float dx = b.X - a.X, dy = b.Y - a.Y;
        if (MathF.Abs(dx) < 1e-4f && MathF.Abs(dy) < 1e-4f) return 0f;

        return MathF.Atan2(dy, dx) * 180f / MathF.PI;
    }
}
