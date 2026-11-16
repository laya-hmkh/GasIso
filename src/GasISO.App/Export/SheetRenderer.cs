using GasISO.App.Rendering;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ترسیم یک برگه‌ی کامل A3: نقشه‌ی ایزومتریک، ناحیه‌ی پلان و کادر عنوان.
/// </summary>
/// <remarks>
/// همان کد روی سه مقصد اجرا می‌شود: بوم صفحه، سند PDF و بیت‌مپ JPG.
/// چون همه‌چیز برداری کشیده می‌شود، PDF در هر بزرگ‌نمایی تیز می‌ماند.
/// </remarks>
public sealed class SheetRenderer(PersianText text)
{
    private readonly TitleBlockRenderer _titleBlock = new(text);
    private readonly ImageBox _imageBox = new(text);
    private readonly PlanRenderer _planRenderer = new(text);
    private readonly CapacityTableRenderer _capacityTable = new(text);
    private readonly InspectionSheetRenderer _inspection = new(text);

    /// <summary>صفحه‌ی دوم برگه — فرم بازرسی، A3 ایستاده.</summary>
    public void RenderInspection(SKCanvas canvas, ProjectMetadata meta, DrawingSummary? summary = null) =>
        _inspection.Render(canvas, meta, summary);

    /// <param name="consumers">
    /// فهرست کامل مصرف‌کننده‌ها برای جدول کادر عنوان (همه‌ی ده نوع، مثل برگه‌ی
    /// نمونه)؛ بی‌آن فقط مصرف‌کننده‌های خود نقشه چاپ می‌شوند.
    /// </param>
    public void Render(SKCanvas canvas, GasNetwork network, DrawingSummary summary,
                       ProjectMetadata meta, ContractorInfo contractor,
                       BuildingPlan? plan = null, CapacityTable? capacity = null,
                       IReadOnlyList<ConsumerType>? consumers = null)
    {
        canvas.Clear(SKColors.White);

        using var frame = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 1.4f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        canvas.DrawRect(SheetLayout.Frame, frame);
        SheetFooter.Draw(canvas, text, SheetLayout.Frame);

        // چیدمان برگه‌ی نمونه‌ی کارفرما: بالا پلان، تعهدات، جدول ظرفیت، توضیحات و
        // کروکی؛ پایین ایزومتریک (چپ) و کادر عنوان (راست). نک. SheetLayout.
        DrawPlan(canvas, SheetLayout.PlanArea, meta, plan);
        _titleBlock.RenderObligations(canvas, SheetLayout.ObligationsArea, meta);
        _capacityTable.Render(canvas, SheetLayout.CapacityArea, capacity, contractor.Stamp);
        _titleBlock.RenderNotes(canvas, SheetLayout.NotesArea, summary, meta);
        DrawSketch(canvas, SheetLayout.SketchArea, meta);
        DrawIsometric(canvas, SheetLayout.IsometricArea, network, meta);
        _titleBlock.RenderTitleBlock(canvas, SheetLayout.TitleBlock, summary, meta, contractor,
                                     consumers, capacity);
    }

    /// <summary>نقشه‌ی ایزومتریک، مقیاس‌شده تا در ناحیه‌ی خود جا شود.</summary>
    /// <remarks>
    /// هر متنی اینجا — حتی عدد — باید از <see cref="PersianText"/> عبور کند.
    /// <c>canvas.DrawText</c> خام قلم سیستم را به کار می‌گیرد و خروجی PDF آن را
    /// جاسازی می‌کند، که برای محصول تجاری مسئله‌ی مجوز درست می‌کند.
    /// </remarks>
    /// <summary>نیم‌اندازه‌ی علامت گره روی برگه، بر حسب پوینت.</summary>
    private const float NodeGlyphPt = 4.6f;

    /// <summary>فاصله‌ی پایه‌ی برچسب از گره روی برگه، بر حسب پوینت.</summary>
    private const float TagRadiusPt = 4f;

    /// <summary>لوله‌ی کوتاه‌تر از این روی برگه، جای نوشتن ندارد.</summary>
    private const float PipeLabelMinPt = 18f;

    private void DrawIsometric(SKCanvas canvas, SKRect area, GasNetwork network,
                               ProjectMetadata meta)
    {
        // مثل برگه‌ی نمونه، ایزومتریک کادر جدا ندارد؛ ستون باریکی در لبه‌ی راستش
        // نوع اجرا (توکار/روکار)، شماره‌ی نقشه و کد QR آن را نگه می‌دارد.
        //
        // این ستون پیش از خروج زودهنگام کشیده می‌شود: برگه‌ی بدون لوله هم هویت
        // خودش را دارد. و از ناحیه‌ی ترسیم **کم می‌شود**، نه اینکه روی نقشه
        // بنشیند — مقیاس نقشه کل کادر را پر می‌کند و کد روی نقشه‌ی شلوغ لوله یا
        // عددی را می‌پوشاند؛ روی سندی که مهر و امضا می‌شود، پوشاندن بدتر از نبودن است.
        var plot = DrawNumberStrip(canvas, area, meta);

        if (network.Pipes.Count == 0) return;

        // محدوده‌ی تصویرشده‌ی نقشه
        var pts = network.Nodes.Select(n => IsoProjection.Project(n.Position)).ToList();
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X);
        double minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);

        // حاشیه فقط برای خود گره‌ها نیست: برچسب گره، عدد طول، سایز و علامت شیر
        // همه با اندازه‌ی <b>ثابت</b> کشیده می‌شوند و با مقیاس کوچک نمی‌شوند.
        // اگر حاشیه به اندازه‌ی بلندترین برچسب نباشد، نقشه‌ای که تا لبه می‌رسد
        // متنش بیرون کادر می‌افتد — همان چیزی که کاربران گزارش کردند.
        float pad = 16f + LabelMargin(network);

        double w = Math.Max(maxX - minX, 1), h = Math.Max(maxY - minY, 1);
        double scale = Math.Min((plot.Width - pad * 2) / w, (plot.Height - pad * 2) / h);
        scale = Math.Max(scale, 0.0001);

        SKPoint ToSheet(Point3 p)
        {
            var (x, y) = IsoProjection.Project(p);
            return new SKPoint(
                (float)(plot.MidX + (x - (minX + maxX) / 2) * scale),
                (float)(plot.MidY + (y - (minY + maxY) / 2) * scale));
        }

        // ضمانت نهایی: هرچه از اینجا کشیده شود به کادر بریده می‌شود. حاشیه‌ی
        // بالا حالت‌های عادی را پوشش می‌دهد، ولی این خط تضمین می‌کند حتی در
        // حالت‌های استثنایی هم چیزی بیرون کادر نیفتد.
        canvas.Save();
        canvas.ClipRect(plot);

        using var pipePaint = new SKPaint
        {
            StrokeWidth = 1.3f,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        using var lengthPaint = new SKPaint
        { Color = SKColors.Black, TextSize = 5.2f, TextAlign = SKTextAlign.Center, IsAntialias = true };
        using var sizePaint = new SKPaint
        { Color = SKColors.Black, TextSize = 4.8f, TextAlign = SKTextAlign.Center, IsAntialias = true };
        using var tagPaint = new SKPaint
        { Color = SKColors.Black, TextSize = 5.8f, IsAntialias = true };

        // همان قاعده‌ی بوم صفحه: بی‌سایز خط‌چین خاکستری، تا با ½ اینچِ مشکی
        // اشتباه گرفته نشود.
        using var unsized = SKPathEffect.CreateDash([3f, 2f], 0);

        // برچسب‌ها از همان جای‌گذارِ بوم صفحه می‌آیند، تا چیدمان چاپی با آنچه
        // کاربر دیده یکی باشد. ترتیب مهم است: اول برچسب گره‌ها (مانع ثابت)،
        // بعد عددهای لوله که از کنارشان رد می‌شوند.
        var labels = Rendering.LabelPlacer.Place(
            network, ToSheet, t => text.Measure(t, tagPaint), tagPaint.TextSize,
            TagRadiusPt, NodeGlyphPt);

        var pipeLabels = Rendering.LabelPlacer.PlacePipeLabels(
            network, ToSheet,
            p => (Math.Max(
                      text.Measure($"{p.LengthCm:0}", lengthPaint),
                      p.EffectiveSize is { } s ? text.Measure(s.Key, sizePaint) : 0f),
                  // ارتفاع واقعی بلوک: طول در y=-3 با قلم ۵٫۲ (تا ‎-8) و سایز
                  // در y=+8 با قلم ۴٫۸ (تا ‎+9). فاصله‌ی دو خط پایه کافی نیست.
                  18f),
            PipeLabelMinPt, labels);

        foreach (var pipe in network.Pipes)
        {
            bool sized = pipe.EffectiveSize is not null;
            pipePaint.Color = pipe.EffectiveSize is { ColorHex: var hex } && SKColor.TryParse(hex, out var c)
                ? c : new SKColor(0x9E, 0x9E, 0x9E);
            pipePaint.PathEffect = sized ? null : unsized;

            var a = ToSheet(pipe.From.Position);
            var b = ToSheet(pipe.To.Position);
            canvas.DrawLine(a, b, pipePaint);

            if (!pipeLabels.TryGetValue(pipe.Id, out double t)) continue;

            float angle = (float)(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180.0 / Math.PI);
            if (angle > 90 || angle < -90) angle += 180;

            canvas.Save();
            // عدد در امتداد همان لوله لغزیده تا از شلوغی دور شود.
            canvas.Translate(a.X + (b.X - a.X) * (float)t, a.Y + (b.Y - a.Y) * (float)t);
            canvas.RotateDegrees(angle);
            text.DrawPlain(canvas, $"{pipe.LengthCm:0}", 0, -3f, lengthPaint);

            // سایز زیر خط، با رنگ خودِ لوله — فقط وقتی سایزبندی معتبر است.
            if (pipe.EffectiveSize is { } size)
            {
                sizePaint.Color = pipePaint.Color;
                text.DrawPlain(canvas, size.Key, 0, 8f, sizePaint);
            }
            canvas.Restore();
        }

        // شیر قطع هر مصرف‌کننده — پیش از گره‌ها تا نقطه‌ی گره رویش بماند.
        Rendering.ValveSymbol.DrawConsumerValves(canvas, network, ToSheet, 9f, 2.6f);

        foreach (var node in network.Nodes)
        {
            var p = ToSheet(node.Position);

            // همان منبعی که بوم صفحه از آن تغذیه می‌شود؛ فقط اندازه کوچک‌تر
            // است چون برگه در ۳۰۰ dpi چاپ می‌شود.
            float angle = Rendering.NodeSymbol.HasGlyph(node.Kind)
                ? Rendering.NodeSymbol.PipeAngle(network, node, ToSheet)
                : 0f;

            Rendering.NodeSymbol.Draw(canvas, node, p, NodeGlyphPt, angle);

            // برچسب مؤثر: نقشه‌های ساخته‌شده پیش از برچسب‌دار شدن شیر، گره‌ی
            // شیرِ بی‌برچسب دارند و باید همان V را بگیرند.
            if (NodeTags.Effective(node) is { Length: > 0 } tag &&
                labels.TryGetValue(node.Id, out var label))
                text.DrawPlain(canvas, tag, label.Origin.X, label.Origin.Y, tagPaint);
        }

        canvas.Restore();
    }

    /// <summary>نیم‌ضلع کد QR شماره‌ی نقشه، بر حسب پوینت.</summary>
    /// <remarks>
    /// کوچک‌تر از کد موقعیت است چون بارش هم کمتر است (فقط یک شماره)، و
    /// ماژول‌هایش با همین اندازه هم درشت می‌مانند — شرط اسکن شدن از روی برگه‌ی
    /// مهرخورده و فتوکپی‌شده.
    /// </remarks>
    private const float DrawingCodeSidePt = 40f;

    /// <summary>سهم ستون شماره‌ی نقشه از پهنای ناحیه‌ی ایزومتریک.</summary>
    private const float NumberStripRatio = 0.17f;

    /// <summary>
    /// ستون راستِ ناحیه‌ی ایزومتریک، از پایین به بالا: کد QR شماره‌ی نقشه با
    /// عنوان «شماره نقشه»، خود شماره با خط زیرش، و کادر «اجرا بصورت توکار/روکار».
    /// </summary>
    /// <remarks>
    /// <b>محتوای کد دقیقاً همان شماره‌ای است که کاربر وارد کرده</b> — نه لینک و
    /// نه بسته‌ی چندفیلدی. لینک به سامانه‌ی استعلام معنا می‌داد ولی چنین سروری
    /// هنوز وجود ندارد، و کدی که به هیچ‌جا نمی‌رسد بدتر از نبودنش است.
    /// خودِ شماره درشت چاپ می‌شود: برگه باید بدون موبایل هم خوانده شود.
    /// <para>
    /// جای این ستون همیشه کنار گذاشته می‌شود، حتی بی‌شماره: نوع اجرا هم اینجاست، و
    /// اگر نقشه با پر شدن شماره جابه‌جا شود، دو چاپ یک نقشه با هم نمی‌خوانند.
    /// </para>
    /// </remarks>
    /// <returns>ناحیه‌ی باقی‌مانده برای نقشه.</returns>
    private SKRect DrawNumberStrip(SKCanvas canvas, SKRect area, ProjectMetadata meta)
    {
        const float pad = 6f;
        float width = area.Width * NumberStripRatio;
        var strip = new SKRect(area.Right - width, area.Top, area.Right, area.Bottom);
        float cx = strip.MidX;

        using var caption = new SKPaint
        { Color = SKColors.Black, TextSize = 7f, IsAntialias = true, FakeBoldText = true };
        using var big = new SKPaint
        { Color = SKColors.Black, TextSize = 15f, IsAntialias = true, FakeBoldText = true };
        using var line = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 0.8f, Style = SKPaintStyle.Stroke, IsAntialias = true };

        // ---- کد QR و عنوانش، پایین ستون
        float y = strip.Bottom - pad;
        if (meta.DrawingCodePayload() is { } number)
        {
            text.Draw(canvas, "شماره نقشه", cx, y, caption, TextAnchor.Center);
            float side = Math.Min(DrawingCodeSidePt * 1.3f, strip.Width - pad * 2);
            var qr = new SKRect(cx - side / 2f, y - 10f - side, cx + side / 2f, y - 10f);
            if (QrBox.Draw(canvas, qr, number) is not null) y = qr.Top - 8f;

            // ---- شماره، درشت و زیرخط‌دار
            float max = strip.Width - pad * 2;
            text.Draw(canvas, number, cx, y, big, TextAnchor.Center, max);
            float w = Math.Min(text.Measure(number, big), max);
            canvas.DrawLine(cx - w / 2f - 3f, y + 4f, cx + w / 2f + 3f, y + 4f, line);
            y -= big.TextSize + 14f;
        }

        // ---- نوع اجرا، در کادر دولبه — مثل نمونه. خواست کارفرما (۱۴۰۵/۰۸/۲۵): اگر
        // «توکار» زده شده توکار، وگرنه روکار — دیگر «توکار / روکار» دوپهلو چاپ نمی‌شود.
        string install = meta.Installation == InstallationType.Concealed
            ? "اجرا بصورت توکار"
            : "اجرا بصورت روکار";
        float boxW = Math.Min(text.Measure(install, caption) + 16f, strip.Width - pad);
        var box = new SKRect(cx - boxW / 2f, y - 18f, cx + boxW / 2f, y);
        canvas.DrawRect(box, line);
        var inner = box;
        inner.Inflate(-2.2f, -2.2f);
        canvas.DrawRect(inner, line);
        text.Draw(canvas, install, cx, box.MidY + 2.6f, caption, TextAnchor.Center, inner.Width - 4f);

        return new SKRect(area.Left, area.Top, strip.Left, area.Bottom);
    }

    /// <summary>
    /// پهن‌ترین برچسبی که ممکن است از لبه‌ی نقشه بیرون بزند.
    /// </summary>
    /// <remarks>
    /// برچسب‌ها با اندازه‌ی ثابت کشیده می‌شوند، پس اندازه‌شان به مقیاس نقشه
    /// بستگی ندارد و باید به‌صورت حاشیه‌ی ثابت کنار گذاشته شوند.
    /// </remarks>
    private float LabelMargin(GasNetwork network)
    {
        using var probe = new SKPaint { TextSize = 5.8f, IsAntialias = true };

        float widest = 0f;
        foreach (var node in network.Nodes)
            if (NodeTags.Effective(node) is { Length: > 0 } tag)
                widest = Math.Max(widest, text.Measure(tag, probe) + 3.5f);

        foreach (var pipe in network.Pipes)
            if (pipe.EffectiveSize is { } size)
                widest = Math.Max(widest, text.Measure(size.Key, probe) / 2f);

        return widest;
    }

    /// <summary>
    /// پلان — بالا، سمت چپ برگه، بی‌قاب و با عنوان «پلان» زیرش، مثل نمونه.
    /// اگر نه پلانی کشیده شده نه تصویری هست، کادر خالی می‌ماند تا دستی کشیده شود.
    /// </summary>
    private void DrawPlan(SKCanvas canvas, SKRect area, ProjectMetadata meta, BuildingPlan? plan)
    {
        // سه حالت:
        //
        //   تصویر + خطوط  →  تصویر زیر، خطوط رویش (همان چیزی که در ویرایشگر دیده شد)
        //   فقط خطوط      →  پلان دست‌کشیده
        //   فقط تصویر     →  تصویر، جا داده در کادر
        //
        // پیش‌تر «خطوط بر تصویر اولویت دارد» بود، یعنی کاربری که تصویر پلان
        // می‌گذاشت و مسیر لوله را رویش می‌کشید، در خروجی PDF **تصویر را از دست
        // می‌داد**. جای‌گذاری تصویر در فایل نقشه ذخیره می‌شود (PlanBackdrop)، پس
        // بازتولید همان ترکیب روی برگه دقیق است.
        bool hasDrawing = plan is not null && !plan.IsEmpty;
        using var planImage = ImageLoader.Decode(meta.PlanImage);

        if (!hasDrawing && planImage is null)
        {
            _imageBox.Draw(canvas, Inset(area, 6f), null, "پلان", 8f);
            return;
        }

        const float captionH = 16f;
        var drawing = new SKRect(area.Left, area.Top, area.Right, area.Bottom - captionH);
        if (hasDrawing && planImage is not null && meta.PlanBackdrop.IsUsable)
            DrawTracedPlan(canvas, drawing, plan!, planImage, meta.PlanBackdrop);
        else if (hasDrawing)
            DrawHandDrawnPlan(canvas, drawing, plan!);
        else
            DrawFitted(canvas, Inset(drawing, 8f), planImage!);

        using var caption = new SKPaint
        { Color = SKColors.Black, TextSize = 9f, IsAntialias = true, FakeBoldText = true };
        text.Draw(canvas, "پلان", area.MidX, area.Bottom - 5f, caption, TextAnchor.Center);
    }

    /// <summary>
    /// کروکی محل — زیر توضیحات، با کد QR و مختصات موقعیت در گوشه‌اش.
    /// </summary>
    private void DrawSketch(SKCanvas canvas, SKRect area, ProjectMetadata meta)
    {
        using var border = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        canvas.DrawRect(area, border);

        using var caption = new SKPaint
        { Color = SKColors.Black, TextSize = 8f, IsAntialias = true, FakeBoldText = true };
        text.Draw(canvas, "کروکی", area.Right - 5f, area.Top + 11f, caption);

        // کد موقعیت ستون چپ را می‌گیرد و تصویر کروکی باقی کادر را، تا هیچ‌کدام
        // روی دیگری نیفتد.
        var body = new SKRect(area.Left + 4f, area.Top + 15f, area.Right - 4f, area.Bottom - 4f);
        float left = DrawLocation(canvas, body, meta);
        var picture = new SKRect(left, body.Top, body.Right, body.Bottom);

        using var image = ImageLoader.Decode(meta.SiteSketch);
        if (image is not null && picture.Width > 4 && picture.Height > 4)
        {
            canvas.Save();
            canvas.ClipRect(area);
            DrawFitted(canvas, picture, image);
            canvas.Restore();
        }
    }

    private static SKRect Inset(SKRect r, float by) =>
        new(r.Left + by, r.Top + by, r.Right - by, r.Bottom - by);

    /// <summary>تصویر، هم‌نسبت و وسط کادر.</summary>
    private static void DrawFitted(SKCanvas canvas, SKRect area, SKImage image)
    {
        float scale = Math.Min(area.Width / image.Width, area.Height / image.Height);
        float w = image.Width * scale, h = image.Height * scale;
        float x = area.MidX - w / 2, y = area.MidY - h / 2;
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawImage(image, new SKRect(x, y, x + w, y + h), paint);
    }

    /// <summary>
    /// مختصات ملک و کد QR آن، گوشه‌ی کادر کروکی.
    /// </summary>
    /// <remarks>
    /// ناظر و شرکت گاز برگه‌ی کاغذی در دست دارند؛ کد QR تنها راهی است که از روی
    /// کاغذ مستقیم به همان نقطه روی نقشه می‌رساند. عدد مختصات هم چاپ می‌شود تا
    /// اگر کسی موبایل نداشت یا کد خط خورد، دستی قابل خواندن باشد.
    /// </remarks>
    /// <returns>لبه‌ی راست ستونی که کد گرفته — تصویر کروکی از آنجا شروع می‌شود.</returns>
    private float DrawLocation(SKCanvas canvas, SKRect body, ProjectMetadata meta)
    {
        var location = meta.Location;
        if (!location.HasValue) return body.Left;

        float qrSide = Math.Min(body.Height - 12f, 46f);
        if (qrSide < 16f) return body.Left;

        using var coord = new SKPaint
        { Color = SKColors.Black, TextSize = 5.4f, IsAntialias = true };
        string coords = location.Format();
        float coordWidth = text.Measure(coords, coord);
        float column = Math.Max(qrSide, coordWidth);

        var qrArea = new SKRect(body.Left, body.Bottom - qrSide, body.Left + qrSide, body.Bottom);

        // نشان پیش‌فرض است چون سرویس بومی و در دسترس است؛ گوگل‌مپ از ایران
        // قابل اتکا نیست و کد QR باید برای گیرنده‌ی داخلی کار کند.
        // انتخاب نشانی در SiteLocation.QrPayload است، نه اینجا.
        QrBox.Draw(canvas, qrArea, location.QrPayload());

        // مختصات لاتین است؛ با DrawPlain تا شکل‌دهی فارسی رویش اثر نگذارد.
        text.DrawPlain(canvas, coords, body.Left, qrArea.Top - 3f, coord);
        return body.Left + column + 6f;
    }

    /// <summary>
    /// تصویر پلان با خطوطی که کاربر رویش کشیده — همان ترکیبی که در ویرایشگر دید.
    /// </summary>
    /// <remarks>
    /// تصویر و خطوط <b>یک دستگاه مختصات مشترک</b> دارند (سانتی‌متر روی پلان)، پس
    /// هر دو با یک تبدیل روی برگه می‌نشینند و نسبتشان دقیقاً همان می‌ماند که
    /// کاربر تنظیم کرده. جای تصویر از <see cref="PlanBackdrop"/> می‌آید که در
    /// فایل نقشه ذخیره شده است.
    /// <para>
    /// <b>محدوده‌ی هر دو با هم حساب می‌شود</b>، نه فقط تصویر یا فقط خطوط: اگر
    /// کاربر خطی بیرون از کادر تصویر کشیده باشد، بریده شدنش روی سند تحویلی
    /// یعنی از دست رفتن اطلاعات.
    /// </para>
    /// <para>
    /// <b>تصویر با شفافیت کامل چاپ می‌شود، نه کم‌رنگ.</b> کم‌رنگی
    /// (<c>PlanBackdrop.Opacity</c>) کمکِ روگرفت در ویرایشگر است تا خط تازه روی
    /// عکس پرجزئیات گم نشود؛ روی برگه‌ی چاپی، خودِ پلان محتوای اصلی است و
    /// کم‌رنگ چاپ کردنش آن را ناخوانا می‌کند. به همین دلیل <c>Visible</c> هم
    /// خوانده نمی‌شود: آن هم یک کلید نمای ویرایشگر است، نه تصمیم چاپ.
    /// </para>
    /// </remarks>
    private void DrawTracedPlan(SKCanvas canvas, SKRect area, BuildingPlan plan,
                                SKImage image, PlanBackdrop backdrop)
    {
        // کادر تصویر روی دستگاه پلان — همان حسابی که ویرایشگر می‌کند.
        double halfW = image.Width * backdrop.CmPerPixel / 2.0;
        double halfH = image.Height * backdrop.CmPerPixel / 2.0;
        double left = backdrop.CenterXCm - halfW, right = backdrop.CenterXCm + halfW;
        double top = backdrop.CenterYCm - halfH, bottom = backdrop.CenterYCm + halfH;

        double minX = left, maxX = right, minY = top, maxY = bottom;
        if (plan.TryGetBounds(out var planMin, out var planMax))
        {
            minX = Math.Min(minX, planMin.X); maxX = Math.Max(maxX, planMax.X);
            minY = Math.Min(minY, planMin.Y); maxY = Math.Max(maxY, planMax.Y);
        }

        const float pad = 14f;
        var inner = new SKRect(area.Left + pad, area.Top + pad,
                               area.Right - pad, area.Bottom - pad);

        double w = Math.Max(maxX - minX, 1), h = Math.Max(maxY - minY, 1);
        double scale = Math.Min(inner.Width / w, inner.Height / h);

        SKPoint ToSheet(Point2 p) => new(
            (float)(inner.MidX + (p.X - (minX + maxX) / 2) * scale),
            (float)(inner.MidY + (p.Y - (minY + maxY) / 2) * scale));

        canvas.Save();
        canvas.ClipRect(area);

        var topLeft = ToSheet(new Point2(left, top));
        var bottomRight = ToSheet(new Point2(right, bottom));

        using var picture = new SKPaint
        { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawImage(image,
            new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y), picture);

        // روی برگه خطوط باید نازک‌تر از ویرایشگر باشند تا نقشه شلوغ نشود.
        _planRenderer.WallWidth = 1.6f;
        _planRenderer.LabelSize = 6f;
        _planRenderer.Render(canvas, plan, ToSheet);

        canvas.Restore();
    }

    /// <summary>پلانی که کاربر در ویرایشگر کشیده، مقیاس‌شده تا در کادر جا شود.</summary>
    private void DrawHandDrawnPlan(SKCanvas canvas, SKRect area, BuildingPlan plan)
    {
        if (!plan.TryGetBounds(out var min, out var max)) return;

        const float pad = 14f;
        var inner = new SKRect(area.Left + pad, area.Top + pad,
                               area.Right - pad, area.Bottom - pad);

        double w = Math.Max(max.X - min.X, 1), h = Math.Max(max.Y - min.Y, 1);
        double scale = Math.Min(inner.Width / w, inner.Height / h);

        SKPoint ToSheet(Point2 p) => new(
            (float)(inner.MidX + (p.X - (min.X + max.X) / 2) * scale),
            (float)(inner.MidY + (p.Y - (min.Y + max.Y) / 2) * scale));

        canvas.Save();
        canvas.ClipRect(area);
        // روی برگه خطوط باید نازک‌تر از ویرایشگر باشند تا نقشه شلوغ نشود.
        _planRenderer.WallWidth = 1.6f;
        _planRenderer.LabelSize = 6f;
        _planRenderer.Render(canvas, plan, ToSheet);
        canvas.Restore();
    }
}
