using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Rendering;

/// <summary>
/// رندر بوم ایزومتریک با SkiaSharp.
/// فقط ناحیه‌ی دید ترسیم می‌شود تا نقشه‌های بزرگ هم روان بمانند (NFR-1).
/// </summary>
public sealed class IsoCanvasRenderer
{
    /// <summary>فاصله‌ی خطوط شبکه بر حسب واحد مدل (سانتی‌متر).</summary>
    public double GridSpacingCm { get; set; } = 50;

    /// <summary>پیکسل به ازای هر سانتی‌متر.</summary>
    public double Scale { get; set; } = 0.5;

    /// <summary>جابه‌جایی بوم بر حسب پیکسل.</summary>
    public SKPoint PanOffset { get; set; }

    public bool ShowGrid { get; set; } = true;

    /// <summary>نمایش عدد طول روی هر لوله — مانند نقشه‌های واقعی.</summary>
    public bool ShowLengths { get; set; } = true;

    /// <summary>نمایش سایز لوله زیر خط — کنار رنگ، تا سایز بدون حفظ کد رنگ خوانده شود.</summary>
    public bool ShowSizes { get; set; } = true;

    /// <summary>گره یا لوله‌ی انتخاب‌شده و زیر نشانگر، برای برجسته‌سازی.</summary>
    public Node? SelectedNode { get; set; }
    public Pipe? SelectedPipe { get; set; }
    public Node? HoverNode { get; set; }
    public Pipe? HoverPipe { get; set; }

    /// <summary>
    /// گره‌ی فعال ترسیم دقیق. بدون نشان دادنش، کار بدون ماوس کور است —
    /// کاربر نمی‌داند لوله‌ی بعدی از کجا شروع می‌شود.
    /// </summary>
    public Node? AnchorNode { get; set; }

    private static readonly SKColor GridColor = new(0xE0, 0xE4, 0xE8);
    private static readonly SKColor AxisColor = new(0xB0, 0xB8, 0xC0);
    private static readonly SKColor BackgroundColor = new(0xFA, 0xFA, 0xFB);
    private static readonly SKColor SelectionColor = new(0x1E, 0x88, 0xE5);
    private static readonly SKColor HoverColor = new(0x90, 0xCA, 0xF9);
    private static readonly SKColor AnchorColor = new(0xE0, 0x6C, 0x00);

    /// <summary>رنگ لوله‌ی بدون سایز معتبر — عمداً هیچ سایزی این رنگ را ندارد.</summary>
    private static readonly SKColor UnsizedColor = new(0x9E, 0x9E, 0x9E);

    /// <summary>تبدیل نقطه‌ی مدل به مختصات پیکسلی بوم.</summary>
    public SKPoint ToScreen(Point3 p, SKSize viewport)
    {
        var (x, y) = IsoProjection.Project(p);
        return new SKPoint(
            (float)(x * Scale) + viewport.Width / 2 + PanOffset.X,
            (float)(y * Scale) + viewport.Height / 2 + PanOffset.Y);
    }

    /// <summary>تبدیل مختصات پیکسلی به نقطه‌ی مدل روی صفحه‌ی ارتفاع <paramref name="atZ"/>.</summary>
    public Point3 ToModel(SKPoint screen, SKSize viewport, double atZ = 0)
    {
        double x = (screen.X - viewport.Width / 2 - PanOffset.X) / Scale;
        double y = (screen.Y - viewport.Height / 2 - PanOffset.Y) / Scale;
        return IsoProjection.Unproject(x, y, atZ);
    }

    public void Render(SKCanvas canvas, SKSize viewport, GasNetwork network)
    {
        canvas.Clear(BackgroundColor);
        if (ShowGrid) DrawGrid(canvas, viewport);
        DrawAxes(canvas, viewport);
        DrawHighlights(canvas, viewport);
        DrawPipes(canvas, viewport, network);

        // ترتیب محاسبه مهم است: برچسب گره‌ها مانع ثابت‌اند و عددهای لوله از
        // کنارشان رد می‌شوند. پس اول جای برچسب‌ها، بعد جای عددها، بعد ترسیم.
        MeasureLabels(viewport, network);

        if (ShowLengths || ShowSizes) DrawPipeLabels(canvas, viewport, network);
        ValveSymbol.DrawConsumerValves(canvas, network, p => ToScreen(p, viewport), 18f, 5f);
        DrawNodes(canvas, viewport, network);
    }

    /// <summary>شبکه‌ی ایزومتریک ۳۰ درجه روی صفحه‌ی افقی Z=۰.</summary>
    private void DrawGrid(SKCanvas canvas, SKSize viewport)
    {
        using var paint = new SKPaint
        {
            Color = GridColor,
            StrokeWidth = 1,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };

        int steps = (int)Math.Ceiling(
            Math.Max(viewport.Width, viewport.Height) / (GridSpacingCm * Scale)) + 4;

        for (int i = -steps; i <= steps; i++)
        {
            double offset = i * GridSpacingCm;
            double span = steps * GridSpacingCm;

            canvas.DrawLine(
                ToScreen(new Point3(-span, offset, 0), viewport),
                ToScreen(new Point3(span, offset, 0), viewport), paint);

            canvas.DrawLine(
                ToScreen(new Point3(offset, -span, 0), viewport),
                ToScreen(new Point3(offset, span, 0), viewport), paint);
        }
    }

    /// <summary>سه محور اصلی از مبدأ.</summary>
    private void DrawAxes(SKCanvas canvas, SKSize viewport)
    {
        using var paint = new SKPaint
        {
            Color = AxisColor,
            StrokeWidth = 1.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };

        var origin = ToScreen(Point3.Origin, viewport);
        foreach (var dir in new[] { IsoDirection.XPlus, IsoDirection.YPlus, IsoDirection.ZPlus })
            canvas.DrawLine(origin, ToScreen(Point3.Origin.Translate(dir, 200), viewport), paint);
    }

    /// <summary>هاله‌ی انتخاب و hover — زیر خود اجزاء کشیده می‌شود تا آن‌ها را نپوشاند.</summary>
    private void DrawHighlights(SKCanvas canvas, SKSize viewport)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round
        };

        if (HoverPipe is not null && HoverPipe != SelectedPipe)
        {
            paint.Color = HoverColor;
            paint.StrokeWidth = 8f;
            canvas.DrawLine(ToScreen(HoverPipe.From.Position, viewport),
                            ToScreen(HoverPipe.To.Position, viewport), paint);
        }

        if (SelectedPipe is not null)
        {
            paint.Color = SelectionColor.WithAlpha(0x66);
            paint.StrokeWidth = 9f;
            canvas.DrawLine(ToScreen(SelectedPipe.From.Position, viewport),
                            ToScreen(SelectedPipe.To.Position, viewport), paint);
        }

        paint.Style = SKPaintStyle.Fill;

        if (HoverNode is not null && HoverNode != SelectedNode)
        {
            paint.Color = HoverColor;
            canvas.DrawCircle(ToScreen(HoverNode.Position, viewport), 9f, paint);
        }

        if (SelectedNode is not null)
        {
            paint.Color = SelectionColor.WithAlpha(0x66);
            canvas.DrawCircle(ToScreen(SelectedNode.Position, viewport), 10f, paint);
        }

        if (AnchorNode is not null)
        {
            using var ring = new SKPaint
            {
                Color = AnchorColor,
                StrokeWidth = 2.5f,
                Style = SKPaintStyle.Stroke,
                IsAntialias = true
            };
            var p = ToScreen(AnchorNode.Position, viewport);
            canvas.DrawCircle(p, 12f, ring);

            // دو خط متقاطع، نقطه را در نقشه‌ی شلوغ هم پیدا می‌کنند.
            canvas.DrawLine(p.X - 18, p.Y, p.X - 14, p.Y, ring);
            canvas.DrawLine(p.X + 14, p.Y, p.X + 18, p.Y, ring);
            canvas.DrawLine(p.X, p.Y - 18, p.X, p.Y - 14, ring);
            canvas.DrawLine(p.X, p.Y + 14, p.X, p.Y + 18, ring);
        }
    }

    private void DrawPipes(SKCanvas canvas, SKSize viewport, GasNetwork network)
    {
        using var paint = new SKPaint
        {
            StrokeWidth = 2.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round
        };

        // لوله‌ی بی‌سایز خط‌چین خاکستری کشیده می‌شود، نه مشکی توپر.
        // کد رنگ استاندارد، ½ اینچ را مشکی می‌داند؛ اگر بی‌سایز هم مشکی باشد
        // این دو از هم تشخیص داده نمی‌شوند و کاربر «هنوز محاسبه نشده» را
        // «نیم اینچ» می‌خواند — دقیقاً اشتباهی که کاربران گزارش کردند.
        using var unsized = SKPathEffect.CreateDash([5f, 3f], 0);

        foreach (var pipe in network.Pipes)
        {
            bool sized = pipe.EffectiveSize is not null;

            // رنگ لوله بر اساس سایز — کد رنگ استاندارد نقشه (FR-33)
            paint.Color = pipe.EffectiveSize is { ColorHex: var hex } && SKColor.TryParse(hex, out var c)
                ? c
                : UnsizedColor;
            paint.PathEffect = sized ? null : unsized;

            canvas.DrawLine(
                ToScreen(pipe.From.Position, viewport),
                ToScreen(pipe.To.Position, viewport), paint);
        }
        paint.PathEffect = null;
    }

    /// <summary>
    /// طول و سایز، چرخیده در امتداد لوله — مانند نقشه‌های واقعی گاز.
    /// طول بالای خط و سایز زیر آن می‌نشیند تا با هم قاطی نشوند، و سایز رنگ
    /// خودِ لوله را می‌گیرد تا به کد رنگ استاندارد گره بخورد.
    /// </summary>
    /// <summary>
    /// جای برچسب گره‌ها و عددهای لوله، یک بار برای کل شبکه.
    /// </summary>
    /// <remarks>
    /// گره‌به‌گره نمی‌شود: هر برچسب باید بداند بقیه کجا نشسته‌اند تا رویشان
    /// نیفتد. نتیجه در فیلدها می‌ماند تا هم ترسیم و هم آزمون برخورد ماوس از
    /// یک منبع بخوانند.
    /// </remarks>
    private void MeasureLabels(SKSize viewport, GasNetwork network)
    {
        using var tagPaint = new SKPaint { TextSize = 11, IsAntialias = true };
        using var lengthPaint = new SKPaint { TextSize = 11, IsAntialias = true };
        using var sizePaint = new SKPaint { TextSize = 10, IsAntialias = true };

        _labels = LabelPlacer.Place(
            network, q => ToScreen(q, viewport), t => tagPaint.MeasureText(t),
            tagPaint.TextSize, TagRadiusPx, NodeGlyphPx);

        _pipeLabels = LabelPlacer.PlacePipeLabels(
            network, q => ToScreen(q, viewport),
            pipe => MeasurePipeLabel(pipe, lengthPaint, sizePaint),
            PipeLabelMinPx, _labels);
    }

    /// <summary>عرض و ارتفاع بلوک «طول روی خط، سایز زیر خط».</summary>
    private (float Width, float Height) MeasurePipeLabel(
        Pipe pipe, SKPaint lengthPaint, SKPaint sizePaint)
    {
        float width = ShowLengths ? lengthPaint.MeasureText($"{pipe.LengthCm:0}") : 0;

        if (ShowSizes && pipe.EffectiveSize is { } size)
            width = Math.Max(width, sizePaint.MeasureText(size.Key));

        // ارتفاع واقعی بلوک، نه فاصله‌ی دو خط پایه: طول در y=-5 با قلم ۱۱ کشیده
        // می‌شود (پس تا ‎-16 بالا می‌رود) و سایز در y=+15 با قلم ۱۰ (تا ‎+17).
        //
        // این عدد یک بار کم گرفته شد و نتیجه‌اش این بود که جای‌گذار هیچ برخوردی
        // نمی‌دید و هیچ عددی جابه‌جا نمی‌شد — رفعِ اشکالی که بی‌صدا بی‌اثر بود.
        return (width, 33f);
    }

    private void DrawPipeLabels(SKCanvas canvas, SKSize viewport, GasNetwork network)
    {
        using var lengthPaint = new SKPaint
        {
            Color = new SKColor(0x33, 0x33, 0x33),
            IsAntialias = true,
            TextSize = 11,
            TextAlign = SKTextAlign.Center
        };
        using var sizePaint = new SKPaint
        {
            IsAntialias = true,
            TextSize = 10,
            TextAlign = SKTextAlign.Center
        };

        foreach (var pipe in network.Pipes)
        {
            double lengthCm = pipe.LengthCm;
            if (lengthCm < 1) continue;

            var a = ToScreen(pipe.From.Position, viewport);
            var b = ToScreen(pipe.To.Position, viewport);

            // لوله‌ی خیلی کوتاه اصلاً برچسب نمی‌گیرد؛ همان لوله‌ها در
            // PlacePipeLabels هم کنار گذاشته شده‌اند.
            if (!_pipeLabels.TryGetValue(pipe.Id, out double t)) continue;

            float angle = (float)(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180.0 / Math.PI);
            // متن هرگز وارونه نشود
            if (angle > 90 || angle < -90) angle += 180;

            canvas.Save();
            // عدد در امتداد همان لوله لغزیده تا از شلوغی دور شود؛ روی لوله‌ی
            // خلوت t همان ۰٫۵ است، یعنی وسط — مثل قبل.
            canvas.Translate(a.X + (b.X - a.X) * (float)t, a.Y + (b.Y - a.Y) * (float)t);
            canvas.RotateDegrees(angle);

            if (ShowLengths)
                canvas.DrawText($"{lengthCm:0}", 0, -5, lengthPaint);

            // سایز فقط وقتی نوشته می‌شود که محاسبه‌ی معتبری پشتش باشد؛
            // عدد ساختگی بدتر از نبود عدد است.
            if (ShowSizes && pipe.EffectiveSize is { } size)
            {
                sizePaint.Color = SKColor.TryParse(size.ColorHex, out var c) ? c : SKColors.Black;
                canvas.DrawText(size.Key, 0, 15, sizePaint);
            }

            canvas.Restore();
        }
    }

    /// <summary>نیم‌اندازه‌ی علامت گره روی بوم صفحه، بر حسب پیکسل.</summary>
    private const float NodeGlyphPx = 9f;

    /// <summary>فاصله‌ی پایه‌ی برچسب از گره روی بوم صفحه، بر حسب پیکسل.</summary>
    private const float TagRadiusPx = 8f;

    /// <summary>لوله‌ی کوتاه‌تر از این روی صفحه، جای نوشتن ندارد.</summary>
    private const float PipeLabelMinPx = 24f;

    /// <summary>جای عدد هر لوله روی طول خودش، از آخرین رندر.</summary>
    private IReadOnlyDictionary<Guid, double> _pipeLabels = new Dictionary<Guid, double>();

    /// <summary>
    /// جای برچسب‌های آخرین رندر.
    /// </summary>
    /// <remarks>
    /// آزمون برخورد ماوس باید <b>از همین‌جا</b> بخواند، نه از یک فرمول جدا:
    /// جای برچسب حالا به کل شبکه بستگی دارد و با فرمول تک‌گرهی قابل بازتولید
    /// نیست. اگر دو منبع داشته باشیم، جای دیده‌شده و جای قابل‌گرفتن از هم جدا
    /// می‌افتند — همان اشکالی که یک‌بار سراغ ماوس آمد.
    /// </remarks>
    private IReadOnlyDictionary<Guid, LabelPlacement> _labels =
        new Dictionary<Guid, LabelPlacement>();

    /// <summary>کادر برچسب یک گره در آخرین رندر، اگر برچسبی داشته باشد.</summary>
    public bool TryGetLabel(Node node, out LabelPlacement placement) =>
        _labels.TryGetValue(node.Id, out placement);

    private void DrawNodes(SKCanvas canvas, SKSize viewport, GasNetwork network)
    {
        using var text = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true,
            TextSize = 11,
            TextAlign = SKTextAlign.Left
        };

        foreach (var node in network.Nodes)
        {
            var p = ToScreen(node.Position, viewport);

            // شکل و رنگ گره از NodeSymbol می‌آید، نه از یک switch محلی —
            // وگرنه بوم صفحه و برگه‌ی چاپی از هم جدا می‌افتند.
            float angle = NodeSymbol.HasGlyph(node.Kind)
                ? NodeSymbol.PipeAngle(network, node, q => ToScreen(q, viewport))
                : 0f;

            NodeSymbol.Draw(canvas, node, p, NodeGlyphPx, angle);

            // برچسب مؤثر، نه فقط Tag: نقشه‌های قدیمی گره‌ی شیرِ بی‌برچسب دارند.
            if (NodeTags.Effective(node) is { Length: > 0 } tag &&
                _labels.TryGetValue(node.Id, out var label))
            {
                canvas.DrawText(tag, label.Origin.X, label.Origin.Y, text);
            }
        }
    }

    /// <summary>
    /// آفستی که برچسبِ خودکارِ این گره را همان‌جا نگه می‌دارد.
    /// </summary>
    /// <remarks>
    /// وقتی کاربر شروع به کشیدن برچسبی می‌کند که تا حالا خودکار جای گرفته،
    /// آفستش صفر است ولی روی صفحه جای دیگری دیده می‌شود. بدون این تبدیل،
    /// برچسب در همان لحظه‌ی گرفتن به جای پیش‌فرض <b>می‌پرد</b>.
    /// </remarks>
    public (double X, double Y) TagOffsetOf(Node node, SKSize viewport)
    {
        if (!_labels.TryGetValue(node.Id, out var label)) return (0, 0);

        var at = ToScreen(node.Position, viewport);
        return (label.Origin.X - (at.X + TagRadiusPx),
                label.Origin.Y - (at.Y - TagRadiusPx * 0.7f));
    }
}
