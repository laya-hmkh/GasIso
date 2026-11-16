using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ترسیم بخش‌های متنی و جدولی برگه، به‌صورت کاملاً <b>برداری</b>: توضیحات، ستون
/// تعهدات و کادر عنوان.
/// </summary>
/// <remarks>
/// <b>چیدمان و خانه‌ها از برگه‌ی نمونه‌ی کارفرماست</b> (<c>new-appeariance</c>،
/// ۱۴۰۵/۰۸/۲۵) — خانه‌به‌خانه: «نوع اجناس بکار برده شده» با طول به تفکیک سایز و
/// اتصالات جوشی/دنده‌ای، پوشش لوله و فشارسنج، شرح رنگ‌ها، مجری و مالک، L/U.S/T.S،
/// جدول ده مصرف‌کننده با علائم اختصاری، و ستون‌های مهر و امضا.
/// <para>
/// افزوده‌های برنامه که در نمونه نیستند و به خواست کارفرما ماندند: مهر و امضای
/// اتحادیه، نوع کنتور، کد و مدیرعامل و تلفن مجری، تلفن مالک و کد بازرس.
/// </para>
/// <para>
/// خانه‌ای که برنامه داده‌اش را ندارد (پوشش لوله، فشارسنج، کد کامپیوتری، نام
/// جوشکار) <b>خالی</b> چاپ می‌شود تا دستی پر شود —
/// عدد ساختگی روی سندی که مهر و امضا می‌شود بدتر از جای خالی است.
/// </para>
/// برداری بودن عمدی است: کادر باید در زوم و در چاپ A3 تیز بماند.
/// </remarks>
public sealed class TitleBlockRenderer(PersianText text)
{
    private static readonly SKColor Ink = new(0x11, 0x11, 0x11);

    private readonly SKPaint _border = new()
    { Color = SKColors.Black, StrokeWidth = 1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    private readonly SKPaint _grid = new()
    { Color = new SKColor(0x33, 0x33, 0x33), StrokeWidth = 0.5f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    private readonly SKPaint _label = new()
    { Color = Ink, TextSize = 5.6f, IsAntialias = true, FakeBoldText = true };
    private readonly SKPaint _value = new() { Color = Ink, TextSize = 6.6f, IsAntialias = true };
    private readonly SKPaint _small = new() { Color = Ink, TextSize = 5.6f, IsAntialias = true };
    private readonly SKPaint _head = new()
    { Color = Ink, TextSize = 7.4f, IsAntialias = true, FakeBoldText = true };

    private const float Pad = 3f;

    // ======================================================================
    //  توضیحات — گوشه‌ی بالا-راست
    // ======================================================================

    /// <summary>
    /// «** توضیحات **» با شش بند، و در پایین «نام جوشکار» و «امضاء مالک».
    /// </summary>
    public void RenderNotes(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        InClip(canvas, r, () =>
        {
            float right = r.Right - 5f, maxWidth = r.Width - 10f;
            text.Draw(canvas, $"** {SiteNotes.Title} **", right, r.Top + 11f, _head);

            // پایین کادر برای «نام جوشکار» و «امضاء مالک» (با تصویر امضا) کنار گذاشته می‌شود.
            float footer = r.Bottom - SignatureReserve;
            float top = r.Top + 22f;

            using var body = new SKPaint { Color = Ink, IsAntialias = true, FakeBoldText = true };
            float lineHeight = 0;
            foreach (var size in new[] { 6.4f, 6f, 5.6f, 5.2f, 4.8f, 4.4f })
            {
                body.TextSize = size;
                lineHeight = size * 1.45f;
                if (NotesHeight(body, maxWidth, lineHeight, s, m) <= footer - top) break;
            }

            float y = top;
            foreach (var note in SiteNotes.Before)
                y = text.DrawWrapped(canvas, SiteNotes.Fill(note, s, m), right, y, maxWidth, lineHeight, body);
            y = text.DrawWrapped(canvas, SiteNotes.BuildingLine(m), right, y, maxWidth, lineHeight, body);
            y = DrawServiceLineChoice(canvas, right, y, lineHeight, body, m.ServiceLineInstalled);
            foreach (var note in SiteNotes.After)
                y = text.DrawWrapped(canvas, SiteNotes.Fill(note, s, m), right, y, maxWidth, lineHeight, body);

            text.Draw(canvas, "نام جوشکار :", right, r.Bottom - 8f, _label);
            float signX = r.Left + r.Width * 0.30f;
            text.Draw(canvas, "امضاء مالک", signX, r.Bottom - 8f, _label, TextAnchor.Center);

            // امضای مالک (۱۴۰۵/۰۸/۲۵): همان تصویر «امضاء و اثر انگشت مالک»، بالای برچسبش،
            // در فضای خالی زیر آخرین بند — هرگز روی متن توضیحات.
            float signTop = Math.Max(y - lineHeight + body.TextSize * 0.4f + 2f, r.Bottom - 72f);
            float half = r.Width * 0.27f;
            FitImage(canvas, m.OwnerSignature,
                     new SKRect(Math.Max(r.Left + 3f, signX - half), signTop, signX + half, r.Bottom - 15f));
        });
    }

    /// <summary>کمترین فضای پایین کادر توضیحات برای امضای مالک و برچسب‌ها.</summary>
    private const float SignatureReserve = 40f;

    private float NotesHeight(SKPaint body, float maxWidth, float lineHeight, DrawingSummary s, ProjectMetadata m)
    {
        int lines = SiteNotes.Before.Sum(n => text.Wrap(SiteNotes.Fill(n, s, m), body, maxWidth).Count)
                  + text.Wrap(SiteNotes.BuildingLine(m), body, maxWidth).Count
                  + 1
                  + SiteNotes.After.Sum(n => text.Wrap(SiteNotes.Fill(n, s, m), body, maxWidth).Count);
        return lines * lineHeight;
    }

    /// <summary>بند ۴ — «نصب گردیده ⊗ نگردیده ○»: دایره، مثل نمونه.</summary>
    private float DrawServiceLineChoice(SKCanvas canvas, float right, float y, float lineHeight,
                                        SKPaint body, bool? installed)
    {
        text.Draw(canvas, SiteNotes.ServiceLineLead, right, y, body);
        float x = right - text.Measure(SiteNotes.ServiceLineLead, body) - 5f;
        float d = body.TextSize * 1.05f;

        for (int i = 0; i < SiteNotes.ServiceLineOptions.Length; i++)
        {
            var option = SiteNotes.ServiceLineOptions[i];
            text.Draw(canvas, option, x, y, body);
            x -= text.Measure(option, body) + 2.5f;

            var circle = new SKRect(x - d, y - d * 0.88f, x, y + d * 0.12f);
            DrawChoiceCircle(canvas, circle, SiteNotes.IsServiceLineOptionTicked(i, installed));
            x -= d + 6f;
        }
        return y + lineHeight;
    }

    // ======================================================================
    //  ستون تعهدات — کنار پلان
    // ======================================================================

    /// <summary>متن ثابت تعهدات و در پایینش «امضاء و اثر انگشت مالک».</summary>
    /// <remarks>
    /// مربع‌های انتخاب <b>برداری</b> کشیده می‌شوند نه با نویسه‌ی <c>☐</c>:
    /// قلم Vazirmatn آن گلیف را ندارد و اگر خام نوشته شود یا تهی چاپ می‌شود یا
    /// به قلم سیستم می‌افتد — همان چیزی که به‌خاطر مجوز، کل برگه از آن پرهیز دارد.
    /// </remarks>
    public void RenderObligations(SKCanvas canvas, SKRect r, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        InClip(canvas, r, () =>
        {
            float right = r.Right - 4f, maxWidth = r.Width - 8f;

            // پایین ستون: امضا و اثر انگشت مالک.
            float signTop = r.Bottom - r.Height * 0.27f;
            canvas.DrawLine(r.Left, signTop, r.Right, signTop, _grid);
            text.Draw(canvas, "امضاء و اثر انگشت مالک :", right, signTop + 9f, _label, TextAnchor.Right, maxWidth);
            FitImage(canvas, m.OwnerSignature, new SKRect(r.Left + 3f, signTop + 13f, r.Right - 3f, r.Bottom - 3f));

            // متن حقوقی نباید نه از کادر بیرون بزند نه کوتاه شود: بزرگ‌ترین قلمی که کامل جا شود.
            float top = r.Top + 4f, available = signTop - top - 4f;
            using var body = new SKPaint { Color = Ink, IsAntialias = true, FakeBoldText = true };
            float lineHeight = 0;
            foreach (var size in new[] { 6f, 5.6f, 5.2f, 4.8f, 4.4f, 4f })
            {
                body.TextSize = size;
                lineHeight = size * 1.32f;
                if (MeasureObligations(body, maxWidth, lineHeight) <= available) break;
            }

            float y = top + body.TextSize + 1f;
            y = text.DrawWrapped(canvas, Obligations.First, right, y, maxWidth, lineHeight, body);
            y = text.DrawWrapped(canvas, Obligations.Second, right, y, maxWidth, lineHeight, body);
            y = text.DrawWrapped(canvas, Obligations.ThirdLead, right, y, maxWidth, lineHeight, body);
            y = DrawApplianceChoices(canvas, right, y, maxWidth, lineHeight, body, m.RequiredAppliances);
            text.DrawWrapped(canvas, Obligations.ThirdTail, right, y, maxWidth, lineHeight, body);
        });
    }

    private float MeasureObligations(SKPaint body, float maxWidth, float lineHeight)
    {
        int lines = text.Wrap(Obligations.First, body, maxWidth).Count
                  + text.Wrap(Obligations.Second, body, maxWidth).Count
                  + text.Wrap(Obligations.ThirdLead, body, maxWidth).Count
                  + text.Wrap(Obligations.ThirdTail, body, maxWidth).Count
                  + ApplianceRows(body, maxWidth);
        return lines * lineHeight + body.TextSize;
    }

    /// <summary>گزینه‌های بند سوم؛ هر جا سطر پر شد، به سطر بعد می‌روند (ستون باریک است).</summary>
    private float DrawApplianceChoices(SKCanvas canvas, float right, float y, float maxWidth,
                                       float lineHeight, SKPaint body,
                                       IReadOnlyList<RequiredAppliance> selected)
    {
        using var box = new SKPaint
        { Color = Ink, StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        float size = body.TextSize * 0.95f;
        float x = right;

        foreach (var appliance in Obligations.Appliances)
        {
            var option = Obligations.NameOf(appliance);
            float width = text.Measure(option, body) + 3f + size;
            if (x - width < right - maxWidth)
            {
                y += lineHeight;
                x = right;
            }

            text.Draw(canvas, option, x, y, body);
            x -= text.Measure(option, body) + 2f;
            var square = new SKRect(x - size, y - size * 0.92f, x, y + size * 0.08f);
            canvas.DrawRect(square, box);
            if (selected.Contains(appliance)) DrawTick(canvas, square, box);
            x -= size + 6f;
        }
        return y + lineHeight;
    }

    private int ApplianceRows(SKPaint body, float maxWidth)
    {
        int rows = 1;
        float used = 0, size = body.TextSize * 0.95f;
        foreach (var option in Obligations.Options)
        {
            float width = text.Measure(option, body) + 3f + size + 6f;
            if (used + width > maxWidth && used > 0) { rows++; used = 0; }
            used += width;
        }
        return rows;
    }

    // ======================================================================
    //  کادر عنوان — پایین، سمت راست
    // ======================================================================

    /// <param name="catalog">
    /// فهرست کامل مصرف‌کننده‌ها (<c>data/consumers.json</c>): جدول نمونه همه‌ی ده
    /// نوع را با ضریبشان دارد، نه فقط آن‌هایی که در نقشه هست. بی‌آن، فقط
    /// مصرف‌کننده‌های نقشه چاپ می‌شوند.
    /// </param>
    /// <param name="capacity">برای فهرست سایزها و رنگشان؛ بی‌آن، سایزهای خود نقشه.</param>
    public void RenderTitleBlock(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m,
                                 ContractorInfo c, IReadOnlyList<ConsumerType>? catalog,
                                 CapacityTable? capacity)
    {
        canvas.DrawRect(r, _border);
        InClip(canvas, r, () =>
        {
            float W = r.Width;
            float materialsBottom = r.Top + r.Height * 0.325f;
            const float bankRowHeight = 14f;
            float bankTop = r.Bottom - bankRowHeight;

            var sizes = capacity?.Sizes ?? s.LengthBySizeM.Select(e => e.Size).ToList();
            DrawMaterials(canvas, new SKRect(r.Left, r.Top, r.Right, materialsBottom), s, m, sizes);

            float xLeft = r.Left + W * 0.26f;        // پایان ستون چپ (امضاها)
            float xRight = r.Right - W * 0.21f;      // آغاز ستون راست (مجری)
            var left = new SKRect(r.Left, materialsBottom, xLeft, bankTop);
            var middle = new SKRect(xLeft, materialsBottom, xRight, bankTop);
            var rightCol = new SKRect(xRight, materialsBottom, r.Right, bankTop);

            canvas.DrawLine(r.Left, materialsBottom, r.Right, materialsBottom, _border);
            canvas.DrawLine(xLeft, materialsBottom, xLeft, bankTop, _border);

            float yAfterOwner = DrawContractorAndOwner(canvas, new SKRect(xLeft, materialsBottom, r.Right, bankTop), c, m);
            canvas.DrawLine(xRight, yAfterOwner, xRight, bankTop, _border);

            float yConsumers = DrawFigures(canvas, new SKRect(middle.Left, yAfterOwner, middle.Right, bankTop), s, m);
            DrawConsumers(canvas, new SKRect(middle.Left, yConsumers, middle.Right, bankTop), s, catalog);
            DrawContractorColumn(canvas, new SKRect(rightCol.Left, yAfterOwner, rightCol.Right, bankTop), c);
            DrawSignatures(canvas, left, s, m);

            // ردیف پایانی: شماره فیش بانکی
            canvas.DrawLine(r.Left, bankTop, r.Right, bankTop, _border);
            text.Draw(canvas, "شماره فیش بانکی :", r.Right - Pad - 2f, r.Bottom - 4f, _label);
            text.Draw(canvas, m.BankReceiptNumber, r.Right - Pad - 6f - text.Measure("شماره فیش بانکی :", _label),
                      r.Bottom - 4f, _value);
        });
    }

    /// <summary>
    /// بالای کادر عنوان: «نوع اجناس بکار برده شده» (طول به تفکیک سایز و اتصالات)،
    /// پوشش لوله و فشارسنج، و شرح رنگ‌ها.
    /// </summary>
    private void DrawMaterials(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m,
                               IReadOnlyList<PipeSize> sizes)
    {
        float W = r.Width;
        // ستون‌ها از راست به چپ، با نسبت‌های نمونه.
        float x0 = r.Right;
        float x1 = x0 - W * 0.04f;                // سرستون عمودی «نوع اجناس بکار برده شده»
        float x2 = x1 - W * 0.17f;                // برچسب‌ها (اندازه لوله / طول / نام اتصال)
        float sizeWidth = W * 0.048f;
        int n = Math.Max(sizes.Count, 1);
        float x3 = x2 - sizeWidth * n;            // سایزها
        float x4 = x3 - sizeWidth;                // جمع
        float x5 = x4 - W * 0.035f;               // برچسب عمودی پوشش لوله / فشارسنج
        float x6 = x5 - W * 0.10f;                // دایره‌ها
        // باقی (تا r.Left): شرح رنگ‌ها

        float headerH = r.Height * 0.115f, lengthH = r.Height * 0.19f;
        float y1 = r.Top + headerH, y2 = y1 + lengthH;
        float fittingH = (r.Bottom - y2) / 5f;

        // ---- سرستون عمودی
        VLabel(canvas, "نوع اجناس بکار برده شده", new SKRect(x1, r.Top, x0, r.Bottom), _label);
        canvas.DrawLine(x1, r.Top, x1, r.Bottom, _grid);

        // ---- ردیف سایزها و طول‌ها
        text.Draw(canvas, "اندازه لوله به اینچ", x1 - Pad, y1 - headerH / 2f + 2f, _label, TextAnchor.Right, x1 - x2 - 4f);
        text.Draw(canvas, "طول لوله به متر", x1 - Pad, y2 - lengthH / 2f + 2f, _label, TextAnchor.Right, x1 - x2 - 4f);
        canvas.DrawLine(x2, r.Top, x2, r.Bottom, _grid);

        var lengths = s.LengthBySizeM.ToDictionary(e => e.Size.Key, e => e.LengthM);
        using var lengthPaint = new SKPaint { Color = Ink, TextSize = 5.4f, IsAntialias = true };
        for (int i = 0; i <= n; i++)
        {
            float right = x2 - i * sizeWidth;
            float mid = right - sizeWidth / 2f;
            if (i < n)
            {
                string key = i < sizes.Count ? sizes[i].Key : "";
                Plain(canvas, key, mid, y1 - headerH / 2f + 2f, _label);
                if (lengths.TryGetValue(key, out double len) && len > 0)
                    Plain(canvas, $"{len:0.##}", mid, y2 - lengthH / 2f + 2f, lengthPaint, sizeWidth - 2f);
            }
            else
            {
                text.Draw(canvas, "جمع", mid, y1 - headerH / 2f + 2f, _label, TextAnchor.Center);
                if (s.TotalLengthM > 0)
                    Plain(canvas, $"{s.TotalLengthM:0.##}", mid, y2 - lengthH / 2f + 2f, lengthPaint, sizeWidth - 2f);
            }
            canvas.DrawLine(right - sizeWidth, r.Top, right - sizeWidth, y2, _grid);
        }
        canvas.DrawLine(x4, r.Top, r.Right - (r.Right - x1), r.Top, _grid);
        canvas.DrawLine(x4, y1, x1, y1, _grid);
        canvas.DrawLine(x4, y2, x1, y2, _grid);
        canvas.DrawLine(x4, r.Top, x4, r.Bottom, _grid);

        // ---- اتصالات: نام | جوشی | مقدار جوشی | مقدار دنده‌ای | دنده‌ای
        float xName = x2 + (x1 - x2) * 0.27f;    // نوار عمودی «جوشی» میان نام و مقدار
        float xSplit = x2 - sizeWidth * n / 2f;  // مرز مقدار جوشی و دنده‌ای
        canvas.DrawLine(xName, y2, xName, r.Bottom, _grid);
        canvas.DrawLine(xSplit, y2, xSplit, r.Bottom, _grid);
        VLabel(canvas, "جوشی", new SKRect(x2, y2, xName, r.Bottom), _label);
        VLabel(canvas, "دنده ای", new SKRect(x4, y2, x3, r.Bottom), _label);

        var kinds = Enum.GetValues<FittingKind>();
        for (int i = 0; i < kinds.Length && i < 5; i++)
        {
            float top = y2 + i * fittingH;
            if (i > 0) canvas.DrawLine(xName, top, x1, top, _grid);
            if (i > 0) canvas.DrawLine(x3, top, x2, top, _grid);
            float baseline = top + fittingH / 2f + 2.2f;
            var count = m.Fittings[kinds[i]];
            text.Draw(canvas, FittingCounts.PersianName(kinds[i]), x1 - Pad, baseline, _label);
            if (count.Welded > 0) Plain(canvas, $"{count.Welded}", (x2 + xSplit) / 2f, baseline, _value);
            if (count.Threaded > 0) Plain(canvas, $"{count.Threaded}", (xSplit + x3) / 2f, baseline, _value);
        }

        // ---- پوشش لوله ای و فشارسنج: داده‌اش در برنامه نیست؛ دایره‌ی خالی برای علامت دستی.
        canvas.DrawLine(x5, r.Top, x5, r.Bottom, _grid);
        canvas.DrawLine(x6, r.Top, x6, r.Bottom, _grid);
        float half = r.Top + r.Height / 2f;
        canvas.DrawLine(x6, half, x4, half, _grid);
        VLabel(canvas, "پوشش لوله ای", new SKRect(x5, r.Top, x4, half), _label);
        VLabel(canvas, "فشارسنج", new SKRect(x5, half, x4, r.Bottom), _label);

        string[] options = ["نوار پیچی", "رنگ آمیزی", "کنتوگرمی", "پوندی"];
        float cellH = r.Height / 4f;
        for (int i = 0; i < options.Length; i++)
        {
            float top = r.Top + i * cellH;
            text.Draw(canvas, options[i], (x6 + x5) / 2f, top + 8f, _label, TextAnchor.Center, x5 - x6 - 2f);
            float d = Math.Min(10f, cellH - 16f);
            float cx = (x6 + x5) / 2f, cy = top + 10f + (cellH - 10f) / 2f;
            DrawChoiceCircle(canvas, new SKRect(cx - d / 2f, cy - d / 2f, cx + d / 2f, cy + d / 2f), false);
        }

        // ---- شرح رنگ‌ها
        float legendHeadH = r.Height * 0.115f;
        text.Draw(canvas, "شرح رنگ ها", (r.Left + x6) / 2f, r.Top + legendHeadH / 2f + 2f, _label, TextAnchor.Center);
        canvas.DrawLine(r.Left, r.Top + legendHeadH, x6, r.Top + legendHeadH, _grid);
        float rowH = (r.Height - legendHeadH) / Math.Max(sizes.Count, 1);
        using var swatch = new SKPaint { StrokeWidth = 1.8f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        for (int i = 0; i < sizes.Count; i++)
        {
            float top = r.Top + legendHeadH + i * rowH;
            if (i > 0) canvas.DrawLine(r.Left, top, x6, top, _grid);
            float mid = top + rowH / 2f;
            swatch.Color = SKColor.TryParse(sizes[i].ColorHex, out var col) ? col : SKColors.Gray;
            float lineRight = x6 - Pad - text.Measure(sizes[i].Key, _small) - 3f;
            canvas.DrawLine(r.Left + Pad, mid, lineRight, mid, swatch);
            text.DrawPlain(canvas, sizes[i].Key, x6 - Pad - text.Measure(sizes[i].Key, _small), mid + 2f, _small);
        }
    }

    /// <summary>
    /// «شرکت مجری» و «مالک / آدرس» — دو ستون میانی و راست. خط پایه‌ی پایین را برمی‌گرداند.
    /// </summary>
    private float DrawContractorAndOwner(SKCanvas canvas, SKRect r, ContractorInfo c, ProjectMetadata m)
    {
        float right = r.Right - Pad;
        float labelW = r.Width * 0.21f / 0.74f;   // ستون برچسب = پهنای ستون راست کادر
        float valueRight = r.Right - labelW + 6f;
        float maxValue = valueRight - r.Left - Pad;

        // شرکت مجری: نام، کد و تلفن
        float rowH = 19f;
        text.Draw(canvas, "شرکت مجری :", right, r.Top + 12f, _label);
        // نام از مشخصات منجمد مجری؛ اگر خالی بود، نام دارنده‌ی لایسنسی که مهر شرکت را زده.
        string company = !string.IsNullOrWhiteSpace(c.CompanyName) ? c.CompanyName
            : m.Registration?.EndorsementOf(Domain.Licensing.StampKind.Company)?.CustomerName ?? "";
        if (!string.IsNullOrWhiteSpace(c.CompanyCode)) company += $"  (کد {c.CompanyCode})";
        if (!string.IsNullOrWhiteSpace(c.Phone)) company += $"   تلفن: {c.Phone}";
        text.Draw(canvas, company, valueRight, r.Top + 12f, _value, TextAnchor.Right, maxValue);
        float y = r.Top + rowH;
        canvas.DrawLine(r.Left, y, r.Right, y, _grid);

        // مالک و آدرس ملک
        text.Draw(canvas, "مالک : آقای / خانم", right, y + 11f, _label, TextAnchor.Right, labelW - 4f);
        string owner = m.OwnerName ?? "";
        if (!string.IsNullOrWhiteSpace(m.OwnerPhone)) owner += $"     تلفن: {m.OwnerPhone}";
        text.Draw(canvas, owner, valueRight, y + 11f, _value, TextAnchor.Right, maxValue);
        text.Draw(canvas, "آدرس :", right, y + 26f, _label);
        text.Draw(canvas, m.OwnerAddress, valueRight, y + 26f, _value, TextAnchor.Right, maxValue);
        y += 32f;
        canvas.DrawLine(r.Left, y, r.Right, y, _border);
        return y;
    }

    /// <summary>L، U.S، T.S و نوع کنتور. خط پایه‌ی پایین را برمی‌گرداند.</summary>
    private float DrawFigures(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m)
    {
        const float rowH = 14f;
        float labelLeft = r.Left + r.Width * 0.55f;
        canvas.DrawLine(labelLeft, r.Top, labelLeft, r.Top + rowH * 4, _grid);

        string meter = s.Meter.Class?.Name is { } name ? name + (s.MeterIsManual ? "  (دستی)" : "") : "";
        (string Label, string Symbol, string? Value, string Unit)[] rows =
        [
            ("دورترین نقطه مصرفی", "L =", s.LongestRunM > 0 ? $"{s.LongestRunM:0.##}" : null, "m"),
            ("زیر بنای حرارتی", "U.S =", m.HeatedAreaM2?.ToString("0.##"), "m²"),
            ("زیر بنای کل", "T.S =", m.TotalAreaM2?.ToString("0.##"), "m²"),
            ("نوع کنتور", "", meter, "")
        ];

        for (int i = 0; i < rows.Length; i++)
        {
            float top = r.Top + i * rowH, baseline = top + rowH / 2f + 2.4f;
            if (i > 0) canvas.DrawLine(r.Left, top, r.Right, top, _grid);
            text.Draw(canvas, rows[i].Label, r.Right - Pad, baseline, _label, TextAnchor.Right, r.Right - labelLeft - 4f);
            text.DrawPlain(canvas, rows[i].Symbol, r.Left + Pad, baseline, _small);
            text.DrawPlain(canvas, rows[i].Unit, labelLeft - Pad - text.Measure(rows[i].Unit, _small), baseline, _small);
            if (!string.IsNullOrWhiteSpace(rows[i].Value))
                Plain(canvas, rows[i].Value!, (r.Left + labelLeft) / 2f, baseline, _value);
        }

        float bottom = r.Top + rowH * rows.Length;
        canvas.DrawLine(r.Left, bottom, r.Right, bottom, _border);
        return bottom;
    }

    /// <summary>
    /// جدول مصرف‌کننده‌ها — همه‌ی ده نوع با ضریبشان، مثل نمونه؛ ردیف آخر TOTAL.
    /// </summary>
    private void DrawConsumers(SKCanvas canvas, SKRect r, DrawingSummary s, IReadOnlyList<ConsumerType>? catalog)
    {
        // ردیف‌ها: فهرست کامل به ترتیب داده، به‌علاوه‌ی هر مصرف‌کننده‌ی نقشه که در فهرست نیست.
        var used = s.Consumers.ToDictionary(x => x.Code);
        var lines = new List<(string Code, string Name, double Unit, int Count)>();
        foreach (var t in catalog ?? [])
            lines.Add((t.Code, t.NameFa, t.Demand, used.TryGetValue(t.Code, out var u) ? u.Count : 0));
        foreach (var u in s.Consumers.Where(x => lines.All(l => l.Code != x.Code)))
            lines.Add((u.Code, u.NameFa, u.UnitDemand, u.Count));

        // ستون‌ها از راست: نام مصرف کننده | متر مکعب | تعداد | علائم اختصاری
        float xName = r.Right - r.Width * 0.38f;
        float xVolume = xName - r.Width * 0.18f;
        float xCount = xVolume - r.Width * 0.16f;
        foreach (var x in new[] { xName, xVolume, xCount })
            canvas.DrawLine(x, r.Top, x, r.Bottom, _grid);

        int rows = lines.Count + 2;    // سرستون + ردیف‌ها + TOTAL
        float rowH = (r.Bottom - r.Top) / rows;
        float fontScale = Math.Min(1f, rowH / 12f);
        using var name = new SKPaint { Color = Ink, TextSize = 5.6f * fontScale, IsAntialias = true, FakeBoldText = true };
        using var cell = new SKPaint { Color = Ink, TextSize = 6.2f * fontScale, IsAntialias = true };
        using var code = new SKPaint { Color = Ink, TextSize = 6.2f * fontScale, IsAntialias = true, FakeBoldText = true };

        float Baseline(int row) => r.Top + row * rowH + rowH / 2f + cell.TextSize * 0.36f;

        text.Draw(canvas, "نام مصرف کننده", (r.Right + xName) / 2f, Baseline(0), _label, TextAnchor.Center);
        text.Draw(canvas, "متر مکعب", (xName + xVolume) / 2f, Baseline(0), _label, TextAnchor.Center);
        text.Draw(canvas, "تعداد", (xVolume + xCount) / 2f, Baseline(0), _label, TextAnchor.Center);
        text.Draw(canvas, "علائم اختصاری", (xCount + r.Left) / 2f, Baseline(0), _label, TextAnchor.Center);

        for (int i = 0; i < lines.Count; i++)
        {
            int row = i + 1;
            canvas.DrawLine(r.Left, r.Top + row * rowH, r.Right, r.Top + row * rowH, _grid);
            var l = lines[i];
            float y = Baseline(row);
            text.Draw(canvas, l.Name, r.Right - Pad, y, name, TextAnchor.Right, r.Right - xName - 4f);
            text.DrawPlain(canvas, l.Code, r.Left + Pad, y, code);
            text.DrawPlain(canvas, $"{l.Unit:0.##}", xCount - Pad - text.Measure($"{l.Unit:0.##}", cell), y, cell);
            if (l.Count > 0)
            {
                Plain(canvas, $"{l.Count}", (xVolume + xCount) / 2f, y, cell);
                Plain(canvas, $"{l.Unit * l.Count:0.##}", (xName + xVolume) / 2f, y, cell);
            }
        }

        int total = lines.Count + 1;
        canvas.DrawLine(r.Left, r.Top + total * rowH, r.Right, r.Top + total * rowH, _grid);
        text.Draw(canvas, "جمع کل مصرف", r.Right - Pad, Baseline(total), name);
        text.DrawPlain(canvas, "TOTAL", r.Left + Pad, Baseline(total), code);
        if (s.TotalConsumerCount == 0) return;
        Plain(canvas, $"{s.TotalConsumerCount}", (xVolume + xCount) / 2f, Baseline(total), code);
        Plain(canvas, $"{s.TotalDemand:0.##}", (xName + xVolume) / 2f, Baseline(total), code);
    }

    /// <summary>ستون راست: آدرس کامل مجری، مهر و امضاء مجری، تاریخ ترسیم، کد کامپیوتری.</summary>
    private void DrawContractorColumn(SKCanvas canvas, SKRect r, ContractorInfo c)
    {
        float right = r.Right - Pad, width = r.Width - Pad * 2;
        float addressBottom = r.Top + r.Height * 0.30f;
        float dateTop = r.Bottom - r.Height * 0.25f;
        float codeTop = r.Bottom - r.Height * 0.125f;

        text.Draw(canvas, "آدرس کامل مجری", right, r.Top + 9f, _label);
        float y = text.DrawWrapped(canvas, c.Address, right, r.Top + 18f, width, 7.4f, _small);
        if (!string.IsNullOrWhiteSpace(c.CeoName) && y < addressBottom - 2f)
            text.Draw(canvas, $"مدیرعامل: {c.CeoName}", right, Math.Max(y, addressBottom - 4f), _small, TextAnchor.Right, width);
        canvas.DrawLine(r.Left, addressBottom, r.Right, addressBottom, _grid);

        text.Draw(canvas, "مهر و امضاء مجری", right, addressBottom + 9f, _label);
        FitImage(canvas, c.Stamp, new SKRect(r.Left + 2f, addressBottom + 12f, r.Right - 2f, dateTop - 2f));
        canvas.DrawLine(r.Left, dateTop, r.Right, dateTop, _grid);

        text.Draw(canvas, "تاریخ ترسیم :", right, dateTop + 9f, _label);
        var jalali = new System.Globalization.PersianCalendar();
        var now = DateTime.Now;
        Plain(canvas, $"{jalali.GetYear(now)}/{jalali.GetMonth(now):00}/{jalali.GetDayOfMonth(now):00}",
              r.MidX, codeTop - 4f, _value);
        canvas.DrawLine(r.Left, codeTop, r.Right, codeTop, _grid);
        text.Draw(canvas, "کد کامپیوتری :", right, codeTop + 9f, _label);
    }

    /// <summary>
    /// ستون چپ: شماره نقشه (با QR و نام طراح)، تاریخ تأیید، مهر و امضاهای تأییدکننده،
    /// بازرس و اتحادیه، بازرس، جمع کل مصرف.
    /// </summary>
    /// <remarks>
    /// به خواست کارفرما (۱۴۰۵/۰۸/۲۵) «ترسیم نقشه از» برداشته شد و با «شماره پرونده» —
    /// که «شماره نقشه» شد — یک خانه شد: شماره، کد QR آن و نام دارنده‌ی لایسنسی که
    /// نقشه را طراحی و ثبت کرده.
    /// </remarks>
    private void DrawSignatures(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m)
    {
        // سهم هر ردیف از ارتفاع ستون، از بالا به پایین.
        float[] shares = [0.237f, 0.062f, 0.17f, 0.17f, 0.157f, 0.102f, 0.10f];
        float total = shares.Sum();
        var rows = new SKRect[shares.Length];
        float y = r.Top;
        for (int i = 0; i < shares.Length; i++)
        {
            float h = r.Height * shares[i] / total;
            rows[i] = new SKRect(r.Left, y, r.Right, y + h);
            y += h;
            if (i < shares.Length - 1) canvas.DrawLine(r.Left, y, r.Right, y, _grid);
        }

        float right = r.Right - Pad, width = r.Width - Pad * 2;

        DrawDrawingNumber(canvas, rows[0], m);
        InlineField(canvas, rows[1], "تاریخ تایید نقشه", m.ApprovalDate);

        SignBox(canvas, rows[2], "مهر و امضاء تایید کننده", m.ApproverStamp, m.ApproverName);
        SignBox(canvas, rows[3], "مهر و امضاء بازرس", m.InspectorStamp, null);
        SignBox(canvas, rows[4], "مهر و امضاء اتحادیه", m.UnionStamp, null);

        text.Draw(canvas, "بازرس", right, rows[5].Top + 9f, _label);
        text.Draw(canvas, m.InspectorName, right, rows[5].Bottom - 4f, _value, TextAnchor.Right, width * 0.62f);
        if (!string.IsNullOrWhiteSpace(m.InspectorCode))
            text.Draw(canvas, $"کد {m.InspectorCode}", r.Left + Pad, rows[5].Bottom - 4f, _small, TextAnchor.Left, width * 0.36f);

        text.Draw(canvas, "جمع کل مصرف", right, rows[6].Top + 9f, _label);
        if (s.TotalDemand > 0)
            text.DrawPlain(canvas, $"{s.TotalDemand:0.##} m³/h", r.Left + Pad, rows[6].Bottom - 4f, _value);
    }

    /// <summary>
    /// خانه‌ی «شماره نقشه»: برچسب و شماره در راست، کد QR در چپ، نام طراح در پایین.
    /// </summary>
    /// <remarks>
    /// محتوای QR همان <see cref="ProjectMetadata.DrawingCodePayload"/> است که ستون
    /// میانه‌ی برگه هم چاپ می‌کند — یک منبع. طراح نام مشتری لایسنسی است که نقشه را
    /// ثبت کرده (<c>Registration.CustomerName</c>)؛ نقشه‌ی ثبت‌نشده طراحی ندارد.
    /// </remarks>
    private void DrawDrawingNumber(SKCanvas canvas, SKRect row, ProjectMetadata m)
    {
        float right = row.Right - Pad;
        string? number = m.DrawingCodePayload();

        float qrRight = row.Left + 2f;
        if (number is not null)
        {
            float side = Math.Min(row.Height - 6f, row.Width * 0.46f);
            var qr = new SKRect(row.Left + 3f, row.MidY - side / 2f, row.Left + 3f + side, row.MidY + side / 2f);
            if (QrBox.Draw(canvas, qr, number) is not null) qrRight = qr.Right + 3f;
        }

        float textWidth = right - qrRight - 2f;
        text.Draw(canvas, "شماره نقشه :", right, row.Top + 10f, _label);
        if (number is not null)
        {
            // شماره هرگز با «…» کوتاه نمی‌شود؛ قلم کوچک می‌شود تا کامل جا شود.
            using var big = new SKPaint { Color = Ink, TextSize = 9f, IsAntialias = true, FakeBoldText = true };
            float measured = text.Measure(number, big);
            if (measured > textWidth && measured > 0) big.TextSize *= textWidth / measured * 0.98f;
            text.Draw(canvas, number, right, row.Top + row.Height * 0.52f, big);
        }

        if (m.Registration?.CustomerName is { Length: > 0 } designer)
        {
            text.Draw(canvas, "طراح :", right, row.Bottom - 12f, _label);
            text.Draw(canvas, designer, right, row.Bottom - 4f, _small, TextAnchor.Right, textWidth);
        }
    }

    // ==================== ابزارهای کمکی ====================

    private void InlineField(SKCanvas canvas, SKRect row, string label, string? value)
    {
        float baseline = row.MidY + 2.2f;
        text.Draw(canvas, label, row.Right - Pad, baseline, _label);
        float width = row.Width - Pad * 3 - text.Measure(label, _label);
        text.Draw(canvas, value, row.Left + Pad, baseline, _value, TextAnchor.Left, width);
    }

    /// <summary>خانه‌ی مهر و امضا: برچسب بالا-راست، تصویر در باقی خانه، نام (اگر هست) پایین.</summary>
    private void SignBox(SKCanvas canvas, SKRect row, string label, EmbeddedImage? image, string? name)
    {
        text.Draw(canvas, label, row.Right - Pad, row.Top + 9f, _label, TextAnchor.Right, row.Width - Pad * 2);
        float bottom = row.Bottom - 2f;
        if (!string.IsNullOrWhiteSpace(name))
        {
            text.Draw(canvas, name, row.MidX, row.Bottom - 3.5f, _small, TextAnchor.Center, row.Width - 4f);
            bottom -= 8f;
        }
        FitImage(canvas, image, new SKRect(row.Left + 2f, row.Top + 12f, row.Right - 2f, bottom));
    }

    /// <summary>تصویر، هم‌نسبت و وسط کادر؛ نبودش خطا نیست — جای خالی برای مهر دستی.</summary>
    private static void FitImage(SKCanvas canvas, EmbeddedImage? image, SKRect area)
    {
        if (area.Width <= 2 || area.Height <= 2) return;
        using var picture = ImageLoader.Decode(image);
        if (picture is null) return;

        float scale = Math.Min(area.Width / picture.Width, area.Height / picture.Height);
        float w = picture.Width * scale, h = picture.Height * scale;
        float x = area.MidX - w / 2, y = area.MidY - h / 2;

        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawImage(picture, new SKRect(x, y, x + w, y + h), paint);
    }

    /// <summary>برچسب عمودی، وسط خانه — مثل سرستون‌های عمودی نمونه.</summary>
    private void VLabel(SKCanvas canvas, string label, SKRect cell, SKPaint paint)
    {
        canvas.Save();
        canvas.Translate(cell.MidX, cell.MidY);
        canvas.RotateDegrees(-90);
        text.Draw(canvas, label, 0, paint.TextSize * 0.36f, paint, TextAnchor.Center, cell.Height - 4f);
        canvas.Restore();
    }

    /// <summary>عدد یا رشته‌ی لاتین، وسط‌چین، بی‌شکل‌دهی فارسی؛ اگر پهن‌تر از خانه بود کوچک می‌شود.</summary>
    private void Plain(SKCanvas canvas, string value, float centerX, float y, SKPaint paint, float? maxWidth = null)
    {
        float width = text.Measure(value, paint);
        if (maxWidth is { } limit && width > limit && width > 0)
        {
            float original = paint.TextSize;
            paint.TextSize = original * limit / width;
            text.DrawPlain(canvas, value, centerX - limit / 2f, y, paint);
            paint.TextSize = original;
            return;
        }
        text.DrawPlain(canvas, value, centerX - width / 2f, y, paint);
    }

    /// <summary>دایره‌ی انتخاب؛ انتخاب‌شده با ضربدر درونش (⊗)، مثل نمونه.</summary>
    private static void DrawChoiceCircle(SKCanvas canvas, SKRect box, bool selected)
    {
        using var pen = new SKPaint
        { Color = Ink, StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        canvas.DrawOval(box, pen);
        if (!selected) return;

        float k = box.Width * 0.5f * 0.7071f;
        canvas.DrawLine(box.MidX - k, box.MidY - k, box.MidX + k, box.MidY + k, pen);
        canvas.DrawLine(box.MidX - k, box.MidY + k, box.MidX + k, box.MidY - k, pen);
    }

    /// <summary>
    /// تیک داخل مربع انتخاب — <b>برداری</b>، مثل خودِ مربع.
    /// </summary>
    /// <remarks>
    /// با نویسه‌ی <c>✓</c> کشیده نمی‌شود: قلم Vazirmatn آن گلیف را ندارد و
    /// <c>SKPaint</c> بی‌قلم به قلم سیستم می‌افتد — که خروجی PDF جاسازی‌اش می‌کند.
    /// </remarks>
    private static void DrawTick(SKCanvas canvas, SKRect box, SKPaint reference)
    {
        using var tick = new SKPaint
        {
            Color = reference.Color,
            StrokeWidth = Math.Max(0.7f, box.Width * 0.16f),
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };

        float w = box.Width, h = box.Height;
        using var path = new SKPath();
        path.MoveTo(box.Left + w * 0.20f, box.Top + h * 0.52f);
        path.LineTo(box.Left + w * 0.43f, box.Bottom - h * 0.20f);
        path.LineTo(box.Right - w * 0.12f, box.Top + h * 0.16f);
        canvas.DrawPath(path, tick);
    }

    /// <summary>ترسیم یک بخش با برش به کادر خودش، تا هرگز روی بخش همسایه نیفتد.</summary>
    private static void InClip(SKCanvas canvas, SKRect r, Action draw)
    {
        canvas.Save();
        canvas.ClipRect(r);
        draw();
        canvas.Restore();
    }
}
