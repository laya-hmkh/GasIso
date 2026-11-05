using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// ترسیم کادر عنوان استاندارد نقشه‌ی گاز، به‌صورت کاملاً <b>برداری</b>.
/// </summary>
/// <remarks>
/// برداری بودن عمدی است: کادر باید در زوم و در چاپ A3 تیز بماند. اگر تصویر
/// جدول اکسل گذاشته می‌شد، در چاپ پیکسلی و ناخوانا می‌شد.
/// شماره‌ی فیلدها با <c>data/titleblock-fields.json</c> مطابقت دارد.
/// </remarks>
public sealed class TitleBlockRenderer(PersianText text)
{
    private readonly ImageBox _imageBox = new(text);

    private static readonly SKColor Ink = new(0x1A, 0x1A, 0x1A);
    private static readonly SKColor Line = new(0x44, 0x44, 0x44);
    private static readonly SKColor Muted = new(0x66, 0x66, 0x66);

    /// <summary>مهر مجری در ستون «مشخصات پروژه» کشیده می‌شود، پس باید نگه داشته شود.</summary>
    private EmbeddedImage? _contractorStamp;

    /// <summary>
    /// مهر اتحادیه کنار مهر مالک در ستون «مشخصات مجری» کشیده می‌شود.
    /// </summary>
    /// <remarks>
    /// مثل <see cref="_contractorStamp"/> نگه داشته می‌شود چون بلوکی که آن را
    /// می‌کشد <c>ContractorInfo</c> را در دست ندارد — <c>DrawContractor</c>
    /// امضای مالک را از <c>ProjectMetadata</c> می‌گیرد.
    /// </remarks>
    private EmbeddedImage? _unionStamp;

    private SKPaint _border = null!;
    private SKPaint _hair = null!;
    private SKPaint _label = null!;
    private SKPaint _value = null!;
    private SKPaint _small = null!;
    private SKPaint _head = null!;

    /// <summary>ترسیم یک بلوک با برش به کادر خودش، تا هرگز روی بلوک همسایه نیفتد.</summary>
    private static void InBlock(SKCanvas canvas, SKRect r, Action draw)
    {
        canvas.Save();
        canvas.ClipRect(r);
        draw();
        canvas.Restore();
    }

    public void Render(SKCanvas canvas, SKRect area,
                       DrawingSummary summary, ProjectMetadata meta, ContractorInfo contractor)
    {
        using var border = new SKPaint
        { Color = Line, StrokeWidth = 1.1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        using var hair = new SKPaint
        { Color = Line, StrokeWidth = 0.5f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        using var label = new SKPaint { Color = Muted, TextSize = 6.2f, IsAntialias = true };
        using var value = new SKPaint { Color = Ink, TextSize = 7.4f, IsAntialias = true };
        using var small = new SKPaint { Color = Ink, TextSize = 6f, IsAntialias = true };
        using var head = new SKPaint { Color = Ink, TextSize = 7f, IsAntialias = true, FakeBoldText = true };

        _border = border; _hair = hair; _label = label;
        _value = value; _small = small; _head = head;
        _contractorStamp = contractor.Stamp;
        // مهر اتحادیه از ۲٫۰ مال سند است — آن را خود اتحادیه روی نقشه‌ی ثبت‌شده می‌زند.
        _unionStamp = meta.UnionStamp;

        canvas.DrawRect(area, border);

        // برگه راست‌به‌چپ خوانده می‌شود: مجری سمت راست، تأییدها سمت چپ.
        //
        // ستون مجری پهن‌ترین است چون افزون بر مشخصات مجری و مالک، متن ثابت
        // تعهدات را هم در انتهای اطلاعات مالک در خود دارد. عرضش از دو جدول
        // مصرف‌کننده و اجناس گرفته شده که جا داشتند.
        float w = area.Width;
        float xContractor = area.Right - w * 0.25f;
        float xNotes = xContractor - w * 0.19f;
        float xFigures = xNotes - w * 0.16f;
        float xConsumers = xFigures - w * 0.15f;
        float xMaterial = xConsumers - w * 0.14f;

        var rContractor = new SKRect(xContractor, area.Top, area.Right, area.Bottom);
        var rNotes = new SKRect(xNotes, area.Top, xContractor, area.Bottom);
        var rFigures = new SKRect(xFigures, area.Top, xNotes, area.Bottom);
        var rConsumers = new SKRect(xConsumers, area.Top, xFigures, area.Bottom);
        var rMaterial = new SKRect(xMaterial, area.Top, xConsumers, area.Bottom);
        var rApproval = new SKRect(area.Left, area.Top, xMaterial, area.Bottom);

        InBlock(canvas, rContractor, () => DrawContractor(canvas, rContractor, contractor, meta));
        InBlock(canvas, rNotes, () => DrawNotes(canvas, rNotes, summary, meta));
        InBlock(canvas, rFigures, () => DrawFigures(canvas, rFigures, summary, meta));
        InBlock(canvas, rConsumers, () => DrawConsumers(canvas, rConsumers, summary));
        InBlock(canvas, rMaterial, () => DrawMaterial(canvas, rMaterial, summary, meta));
        InBlock(canvas, rApproval, () => DrawApproval(canvas, rApproval, meta));
    }

    // ==================== بلوک‌ها ====================

    /// <summary>فیلدهای ۵، ۱۰، ۱۲، ۱۳، ۱۴، ۲۱، ۲۷ — مشخصات مجری و مالک.</summary>
    private void DrawContractor(SKCanvas canvas, SKRect r, ContractorInfo c, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        float pad = 5f, y = r.Top + 11f, right = r.Right - pad;

        text.Draw(canvas, "مشخصات مجری", right, y, _head);
        y += 12f;

        y = Field(canvas, right, y, r.Left + pad, "شرکت مجری", c.CompanyName);
        y = Field(canvas, right, y, r.Left + pad, "مدیرعامل", c.CeoName);
        y = Field(canvas, right, y, r.Left + pad, "کد شرکت", c.CompanyCode);
        y = Field(canvas, right, y, r.Left + pad, "آدرس", c.Address);
        y = Field(canvas, right, y, r.Left + pad, "تلفن", c.Phone);

        y += 4f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += 11f;

        text.Draw(canvas, "مالک", right, y, _head);
        y += 12f;
        y = Field(canvas, right, y, r.Left + pad, "نام مالک", m.OwnerName);
        y = Field(canvas, right, y, r.Left + pad, "آدرس ملک", m.OwnerAddress);
        // قرینه‌ی «تلفن» شرکت مجری در بالای همین ستون: ناظر و شرکت گاز باید
        // بتوانند با مالک هم تماس بگیرند، نه فقط با مجری.
        y = Field(canvas, right, y, r.Left + pad, "شماره تماس", m.OwnerPhone);

        // فیلد ۱۴ — تاریخ ترسیم شمسی از سیستم
        var jalali = new System.Globalization.PersianCalendar();
        var now = DateTime.Now;
        string date = $"{jalali.GetYear(now)}/{jalali.GetMonth(now):00}/{jalali.GetDayOfMonth(now):00}";
        y = Field(canvas, right, y + 2f, r.Left + pad, "تاریخ ترسیم", date);

        // متن تعهدات اینجا نیست: به ستون «توضیحات» منتقل شده تا کنار بقیه‌ی
        // متن‌های ثابت بنشیند و این ستون جا برای کادر امضا باز کند.
        //
        // فیلدهای ۶ و ۲۰ — امضا و اثر انگشت مالک، و کنارش تأییدیه‌ی اتحادیه.
        //
        // کادر واحدِ قبلی تمام پهنای ستون را می‌گرفت و برای یک مهر بیش از حد بزرگ
        // بود؛ حالا به **دو نیمه‌ی مساوی** تقسیم می‌شود. تقسیم افقی است نه عمودی:
        // این نوار پهن و کم‌ارتفاع است و نصف کردنِ ارتفاعش دو کادری می‌ساخت که
        // هیچ مهری در آن‌ها جا نمی‌شد.
        //
        // مالک سمت راست است چون برگه راست‌به‌چپ خوانده می‌شود و در فرم رسمی هم
        // اول از مالک نام برده شده.
        float boxTop = y + 6f;
        float boxBottom = r.Bottom - 6f;
        float boxLeft = r.Left + pad;

        const float gap = 5f;
        float middle = (boxLeft + right) / 2f;

        _imageBox.Draw(canvas,
            new SKRect(middle + gap / 2f, boxTop, right, boxBottom),
            m.OwnerSignature, "مهر، امضا و اثر انگشت مالک");

        _imageBox.Draw(canvas,
            new SKRect(boxLeft, boxTop, middle - gap / 2f, boxBottom),
            _unionStamp, "مهر و امضای اتحادیه");
    }

    /// <summary>
    /// ستون «توضیحات» — برگرفته از <c>Guide/یادداشت .xlsx</c>.
    /// </summary>
    /// <remarks>
    /// جاهای خالیِ بندها هرجا برنامه عدد را می‌داند پر می‌شوند و هرجا نمی‌داند
    /// خط‌چین می‌مانند تا دستی نوشته شوند — همان رفتاری که بقیه‌ی کادر عنوان دارد.
    /// </remarks>
    private void DrawNotes(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        const float pad = 5f;
        float right = r.Right - pad;
        float maxWidth = r.Width - pad * 2;

        text.Draw(canvas, SiteNotes.Title, right, r.Top + 11f, _head);

        using var body = new SKPaint { Color = Ink, IsAntialias = true, TextSize = 5.6f };
        float lineHeight = body.TextSize * 1.3f;
        float y = r.Top + 24f;

        foreach (var note in SiteNotes.Before)
            y = DrawNote(canvas, note, right, y, maxWidth, lineHeight, body, s, m) + 1.5f;

        y = DrawServiceLineChoice(canvas, right, y, maxWidth, lineHeight, body,
                                  m.ServiceLineInstalled);

        foreach (var note in SiteNotes.After)
            y = DrawNote(canvas, note, right, y, maxWidth, lineHeight, body, s, m) + 1.5f;

        y += 2f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += lineHeight;
        y = text.DrawWrapped(canvas, SiteNotes.MaterialsUndertaking,
                             right, y, maxWidth, lineHeight, body);

        // متن تعهدات از ستون مجری به اینجا منتقل شده تا همه‌ی متن‌های ثابت
        // یکجا باشند.
        DrawObligations(canvas, r, y + lineHeight, r.Bottom - 8f, m);
    }

    /// <summary>یک بند توضیحات، با پر کردن جای خالی از داده‌ی نقشه.</summary>
    /// <remarks>
    /// پرکردن جای خالی در <see cref="SiteNotes.Fill"/> است، نه اینجا. پیش‌تر
    /// همین‌جا و از روی <b>شماره‌ی بند</b> حدس زده می‌شد؛ وقتی بندها دوباره
    /// شماره خوردند، شرط بی‌صدا از کار افتاد و متراژ کل روی هر برگه‌ی
    /// چاپ‌شده به‌جای عدد «.........» می‌شد.
    /// </remarks>
    private float DrawNote(SKCanvas canvas, NoteLine note, float right, float y,
                           float maxWidth, float lineHeight, SKPaint body,
                           DrawingSummary s, ProjectMetadata m) =>
        text.DrawWrapped(canvas, SiteNotes.Fill(note, s, m),
                         right, y, maxWidth, lineHeight, body);

    /// <summary>بند ۴ — دو گزینه‌ی علمک، هرکدام با مربع انتخاب برداری.</summary>
    private float DrawServiceLineChoice(SKCanvas canvas, float right, float y,
                                        float maxWidth, float lineHeight, SKPaint body,
                                        bool? installed)
    {
        text.Draw(canvas, SiteNotes.ServiceLineLead, right, y, body, TextAnchor.Right, maxWidth);

        using var box = new SKPaint
        { Color = Ink, StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };

        float size = body.TextSize * 0.9f;
        float x = right - text.Measure(SiteNotes.ServiceLineLead, body) - 6f;

        for (int i = 0; i < SiteNotes.ServiceLineOptions.Length; i++)
        {
            var option = SiteNotes.ServiceLineOptions[i];
            text.Draw(canvas, option, x, y, body);
            x -= text.Measure(option, body) + 3f;

            var square = new SKRect(x - size, y - size, x, y);
            canvas.DrawRect(square, box);

            // کدام گزینه تیک بخورد را لایه‌ی دامنه می‌گوید، نه اندیس محلی.
            if (SiteNotes.IsServiceLineOptionTicked(i, installed))
                DrawTick(canvas, square, box);

            x -= size + 7f;
        }
        return y + lineHeight + 1.5f;
    }

    /// <summary>فیلدهای ۱، ۲، ۳، ۱۵، ۱۶، ۱۷، ۲۹ — ارقام پروژه.</summary>
    private void DrawFigures(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        float pad = 5f, y = r.Top + 11f, right = r.Right - pad;

        text.Draw(canvas, "مشخصات پروژه", right, y, _head);
        y += 12f;

        y = Field(canvas, right, y, r.Left + pad, "تعداد طبقات", m.FloorCount?.ToString());
        y = Field(canvas, right, y, r.Left + pad, "تعداد واحد", m.UnitCount?.ToString());
        y = Field(canvas, right, y, r.Left + pad, "زیربنای حرارتی (U.S)", Num(m.HeatedAreaM2, "m²"));
        y = Field(canvas, right, y, r.Left + pad, "زیربنای کل (T.S)", Num(m.TotalAreaM2, "m²"));

        y += 4f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += 11f;

        // مقادیر خودکار از نقشه
        y = Field(canvas, right, y, r.Left + pad, "دورترین نقطه مصرف (L)",
                  $"{s.LongestRunM:0.##} m");
        y = Field(canvas, right, y, r.Left + pad, "متراژ کل لوله‌کشی",
                  $"{s.TotalLengthM:0.##} m");

        string install = m.Installation switch
        {
            InstallationType.Concealed => "توکار",
            InstallationType.Exposed => "روکار",
            _ => "—"
        };
        y = Field(canvas, right, y, r.Left + pad, "نوع پروژه", install);
        y = Field(canvas, right, y, r.Left + pad, "شماره فیش بانکی", m.BankReceiptNumber);

        // فیلد ۱۳ — مهر و امضای شرکت مجری، یک کادر واحد تا ته ستون.
        float boxTop = y + 3f;
        _imageBox.Draw(canvas,
            new SKRect(r.Left + pad, boxTop, right, r.Bottom - 6f),
            _contractorStamp, "مهر و امضای شرکت");
    }

    /// <summary>
    /// متن ثابت تعهدات — همیشه و بدون وابستگی به داده‌ی پروژه چاپ می‌شود.
    /// </summary>
    /// <remarks>
    /// مربع‌های انتخاب <b>برداری</b> کشیده می‌شوند نه با نویسه‌ی <c>☐</c>:
    /// قلم Vazirmatn آن گلیف را ندارد و اگر خام نوشته شود یا تهی چاپ می‌شود یا
    /// به قلم سیستم می‌افتد — همان چیزی که به‌خاطر مجوز، کل برگه از آن پرهیز دارد.
    /// </remarks>
    /// <returns>خط پایه‌ی پس از آخرین سطر، تا هرچه زیرش می‌آید جا داشته باشد.</returns>
    private float DrawObligations(SKCanvas canvas, SKRect r, float top, float bottomLimit,
                                  ProjectMetadata meta)
    {
        const float pad = 5f;
        float right = r.Right - pad;
        float maxWidth = r.Width - pad * 2;

        // اندازه‌ی قلم از پیش قفل نمی‌شود: عرض ستون و طول متن هر دو ممکن است
        // عوض شوند، و متن حقوقی نباید نه از کادر بیرون بزند نه کوتاه شود. پس
        // بزرگ‌ترین اندازه‌ای انتخاب می‌شود که کامل جا شود.
        float available = bottomLimit - top - 8f;
        using var body = new SKPaint { Color = Ink, IsAntialias = true };

        float size = 5.4f, lineHeight = 6.7f;
        foreach (var candidate in new[] { 5.4f, 5.1f, 4.8f, 4.5f, 4.2f })
        {
            body.TextSize = candidate;
            float lh = candidate * 1.26f;
            if (MeasureObligations(body, maxWidth, lh) <= available)
            {
                size = candidate;
                lineHeight = lh;
                break;
            }
            size = candidate;
            lineHeight = lh;
        }
        body.TextSize = size;

        canvas.DrawLine(r.Left + pad, top - 3f, right, top - 3f, _hair);

        float y = top + size + 2f;
        y = text.DrawWrapped(canvas, Obligations.First, right, y, maxWidth, lineHeight, body);
        y += 2f;
        y = text.DrawWrapped(canvas, Obligations.Second, right, y, maxWidth, lineHeight, body);
        y += 2f;

        // بند سوم سه مربع انتخاب دارد که میان متن می‌نشینند.
        y = text.DrawWrapped(canvas, Obligations.ThirdLead, right, y, maxWidth, lineHeight, body);
        y = DrawCheckboxRow(canvas, right, y, body, lineHeight, meta.RequiredAppliances);
        y = text.DrawWrapped(canvas, Obligations.ThirdTail, right, y, maxWidth, lineHeight, body);
        return y;
    }

    /// <summary>ارتفاع کل متن تعهدات در اندازه‌ی قلم داده‌شده.</summary>
    private float MeasureObligations(SKPaint body, float maxWidth, float lineHeight)
    {
        int lines = text.Wrap(Obligations.First, body, maxWidth).Count
                  + text.Wrap(Obligations.Second, body, maxWidth).Count
                  + text.Wrap(Obligations.ThirdLead, body, maxWidth).Count
                  + text.Wrap(Obligations.ThirdTail, body, maxWidth).Count
                  + 1;                       // ردیف مربع‌های انتخاب
        return lines * lineHeight + 4f;      // به‌علاوه‌ی فاصله‌ی میان بندها
    }

    /// <summary>ردیف سه گزینه‌ی بند سوم، هرکدام با یک مربع خالی برداری.</summary>
    private float DrawCheckboxRow(SKCanvas canvas, float right, float y, SKPaint body,
                                  float lineHeight,
                                  IReadOnlyList<RequiredAppliance> selected)
    {
        using var box = new SKPaint
        { Color = Ink, StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };

        float size = body.TextSize * 0.9f;
        float x = right;

        foreach (var appliance in Obligations.Appliances)
        {
            var option = Obligations.NameOf(appliance);
            float labelWidth = text.Measure(option, body);
            text.Draw(canvas, option, x, y, body);
            x -= labelWidth + 3f;

            var square = new SKRect(x - size, y - size, x, y);
            canvas.DrawRect(square, box);
            if (selected.Contains(appliance)) DrawTick(canvas, square, box);

            x -= size + 8f;
        }
        return y + lineHeight;
    }

    /// <summary>فیلدهای ۱۸ و ۱۹ — جدول مصرف‌کننده‌ها.</summary>
    private void DrawConsumers(SKCanvas canvas, SKRect r, DrawingSummary s)
    {
        canvas.DrawRect(r, _border);
        float pad = 4f, right = r.Right - pad, y = r.Top + 11f;

        text.Draw(canvas, "مصرف‌کننده‌ها", right, y, _head);
        y += 11f;

        // ستون‌ها از راست: نام | علامت | مترمکعب | تعداد | جمع
        // «علامت» همان کد استانداردی است که روی خود نقشه کنار گره نوشته می‌شود،
        // پس جدول و نقشه با یک نگاه به هم وصل می‌شوند.
        float cName = right;
        float cCode = r.Left + r.Width * 0.60f;
        float cUnit = r.Left + r.Width * 0.44f;
        float cCount = r.Left + r.Width * 0.28f;
        float cTotal = r.Left + pad + 22f;

        text.Draw(canvas, "نام", cName, y, _label);
        text.Draw(canvas, "علامت", cCode, y, _label);
        text.Draw(canvas, "م.مکعب", cUnit, y, _label);
        text.Draw(canvas, "تعداد", cCount, y, _label);
        text.Draw(canvas, "جمع", cTotal, y, _label);
        y += 3f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += 9f;

        // ردیف نوع کنتور و ردیف جمع، هر دو زیر فهرست می‌نشینند؛ جا برایشان
        // کنار گذاشته می‌شود تا فهرستِ بلند رویشان نیفتد.
        const float rowHeight = 8.5f;
        const float totalBlockHeight = 26f;
        float listLimit = r.Bottom - totalBlockHeight;

        foreach (var c in s.Consumers)
        {
            if (y > listLimit) break;   // بیش از این جا نیست
            text.Draw(canvas, c.NameFa, cName, y, _small, TextAnchor.Right, cName - cCode - 4f);
            // کد لاتین است؛ با DrawPlain کشیده می‌شود تا شکل‌دهی فارسی رویش اثر نگذارد.
            text.DrawPlain(canvas, c.Code, cCode - text.Measure(c.Code, _small), y, _small);
            text.Draw(canvas, $"{c.UnitDemand:0.##}", cUnit, y, _small);
            text.Draw(canvas, $"{c.Count}", cCount, y, _small);
            text.Draw(canvas, $"{c.TotalDemand:0.##}", cTotal, y, _small);
            y += rowHeight;
        }

        // ردیف جمع **دنبال فهرست می‌آید**، نه اینکه به کف ستون میخ شود.
        //
        // پیش‌تر `yTotal = r.Bottom - 8f` بود و روی نقشه‌ی چهار مصرف‌کننده‌ای،
        // TOTAL ته ستون می‌افتاد با یک فضای خالی بزرگ وسطش — کارفرما همین را
        // گزارش کرد. حالا درست زیر آخرین ردیف می‌نشیند، و فقط اگر فهرست بلند
        // باشد تا کف ستون پایین می‌رود.
        float yTotal = Math.Min(y + 4f, r.Bottom - totalBlockHeight + rowHeight);

        canvas.DrawLine(r.Left + pad, yTotal - 8f, right, yTotal - 8f, _hair);
        text.Draw(canvas, "TOTAL", cName, yTotal, _head);
        text.Draw(canvas, $"{s.TotalConsumerCount}", cCount, yTotal, _head);
        text.Draw(canvas, $"{s.TotalDemand:0.##}", cTotal, yTotal, _head);

        DrawMeterType(canvas, r, yTotal + 13f, s);
    }

    /// <summary>
    /// نوع کنتور، بلافاصله زیر ردیف جمع.
    /// </summary>
    /// <remarks>
    /// از مجموع ظرفیت مصرف‌کننده‌ها و زیربنای حرارتی (U.S) حساب می‌شود — هر کدام
    /// بزرگ‌تر بود. منطقش در <see cref="MeterCatalog"/> است، نه اینجا: رندرر
    /// نباید قاعده‌ی مهندسی را بداند، همان‌طور که سایز لوله را هم نمی‌داند.
    /// <para>
    /// اگر قابل تعیین نباشد «—» چاپ می‌شود، نه حدس. عدد ساختگی روی سندی که مهر
    /// و امضا می‌شود بدتر از جای خالی است — همان قاعده‌ی جاهای خالی توضیحات.
    /// </para>
    /// </remarks>
    private void DrawMeterType(SKCanvas canvas, SKRect r, float y, DrawingSummary s)
    {
        if (y > r.Bottom - 4f) return;   // ستون جا ندارد

        const float pad = 4f;
        float right = r.Right - pad;

        text.Draw(canvas, "نوع کنتور", right, y, _label);

        // نام کلاس لاتین است (G6)؛ با DrawPlain تا شکل‌دهی فارسی رویش اثر نگذارد.
        string value = s.Meter.Class?.Name ?? "—";
        text.DrawPlain(canvas, value, r.Left + pad + 22f, y, _head);

        // انتخاب دستی علامت می‌خورد، تا معلوم باشد عدد از جدول نیامده.
        if (s.MeterIsManual)
            text.Draw(canvas, "(دستی)", r.Left + pad + 22f + text.Measure(value, _head) + 14f,
                      y, _label, TextAnchor.Left);
    }

    /// <summary>
    /// فیلدهای ۸ و ۹ — «نوع اجناس بکار برده شده»: متراژ لوله به تفکیک اینچ
    /// و جدول اتصالات، مانند فرم اصلی در یک بلوک.
    /// </summary>
    private void DrawMaterial(SKCanvas canvas, SKRect r, DrawingSummary s, ProjectMetadata meta)
    {
        canvas.DrawRect(r, _border);
        float pad = 4f, right = r.Right - pad, y = r.Top + 11f;

        text.Draw(canvas, "نوع اجناس بکار برده شده", right, y, _head);
        y += 11f;

        text.Draw(canvas, "سایز", right, y, _label);
        text.Draw(canvas, "طول (m)", r.Left + pad + 30f, y, _label);
        y += 3f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += 9f;

        using var swatch = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };

        // ترتیب از خودِ فهرست می‌آید و صعودی بر حسب اینچ است. اینجا دوباره مرتب
        // نمی‌شود: مرتب‌سازی الفبایی روی رشته، «1/2"» را وسط جدول می‌انداخت.
        foreach (var (size, lengthM) in s.LengthBySizeM)
        {
            if (y > r.Bottom - 16f) break;

            // نوار رنگ — همان کد رنگ استاندارد نقشه، از خودِ سایز
            if (SKColor.TryParse(size.ColorHex, out var col))
            {
                swatch.Color = col;
                canvas.DrawRect(new SKRect(right - 46f, y - 5f, right - 34f, y - 1f), swatch);
            }

            text.Draw(canvas, size.Key, right - 50f, y, _small, TextAnchor.Right);
            text.Draw(canvas, $"{lengthM:0.##}", r.Left + pad + 30f, y, _small);
            y += 8.5f;
        }

        canvas.DrawLine(r.Left + pad, y - 4f, right, y - 4f, _hair);
        text.Draw(canvas, "جمع کل", right, y + 4f, _head);
        text.Draw(canvas, $"{s.TotalLengthM:0.##}", r.Left + pad + 30f, y + 4f, _head);
        y += 16f;

        DrawFittings(canvas, r, y, meta.Fittings);
    }

    /// <summary>فیلد ۹ — جدول اتصالات، به تفکیک جوشی و دنده‌ای.</summary>
    private void DrawFittings(SKCanvas canvas, SKRect r, float y, FittingCounts f)
    {
        float pad = 4f, right = r.Right - pad;

        canvas.DrawLine(r.Left + pad, y - 6f, right, y - 6f, _border);
        text.Draw(canvas, "اتصالات", right, y + 4f, _head);
        y += 14f;

        // سه ستون عددی با فاصله‌ی مساوی چیده می‌شوند، نه با آفست ثابت. آفست
        // ثابت وقتی عرض بلوک کم شد باعث شد «دنده‌ای» و «جمع» روی هم بیفتند.
        float numericRight = r.Left + r.Width * 0.56f;
        float slot = (numericRight - (r.Left + pad)) / 3f;

        float cWelded = numericRight;
        float cThreaded = numericRight - slot;
        float cTotal = numericRight - slot * 2f;

        text.Draw(canvas, "نوع", right, y, _label);
        text.Draw(canvas, "جوشی", cWelded, y, _label);
        text.Draw(canvas, "دنده‌ای", cThreaded, y, _label);
        text.Draw(canvas, "جمع", cTotal, y, _label);
        y += 3f;
        canvas.DrawLine(r.Left + pad, y, right, y, _hair);
        y += 9f;

        foreach (var kind in Enum.GetValues<FittingKind>())
        {
            if (y > r.Bottom - 4f) break;
            var c = f[kind];

            text.Draw(canvas, FittingCounts.PersianName(kind), right, y, _small);
            text.Draw(canvas, Count(c.Welded), cWelded, y, _small);
            text.Draw(canvas, Count(c.Threaded), cThreaded, y, _small);
            text.Draw(canvas, Count(c.Total), cTotal, y, _small);
            y += 8.5f;
        }
    }

    /// <summary>
    /// تیک داخل مربع انتخاب — <b>برداری</b>، مثل خودِ مربع.
    /// </summary>
    /// <remarks>
    /// با نویسه‌ی <c>✓</c> کشیده نمی‌شود: قلم Vazirmatn آن گلیف را ندارد و
    /// <c>SKPaint</c> بی‌قلم به قلم سیستم می‌افتد — که خروجی PDF جاسازی‌اش
    /// می‌کند و همان مسئله‌ی مجوزی را می‌سازد که کل برگه از آن پرهیز دارد.
    /// همان دلیلی که مربع‌ها هم برداری‌اند.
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

    /// <summary>صفر به‌صورت خط تیره نشان داده می‌شود تا جدول شلوغ نشود.</summary>
    private static string Count(int n) => n == 0 ? "—" : n.ToString();

    /// <summary>فیلدهای ۲۲ تا ۲۶ — تأیید و بازرسی؛ همه دستی پر می‌شوند.</summary>
    private void DrawApproval(SKCanvas canvas, SKRect r, ProjectMetadata m)
    {
        canvas.DrawRect(r, _border);
        float pad = 5f, right = r.Right - pad, y = r.Top + 11f;

        text.Draw(canvas, "تأیید و بازرسی", right, y, _head);
        y += 12f;

        // فیلدهای ۲۲، ۲۳، ۲۴، ۲۶
        y = Field(canvas, right, y, r.Left + pad, "شماره نقشه", m.DrawingNumber);
        y = Field(canvas, right, y, r.Left + pad, "تاریخ تأیید", m.ApprovalDate);
        y = Field(canvas, right, y, r.Left + pad, "تأییدکننده", m.ApproverName);
        y = Field(canvas, right, y, r.Left + pad, "بازرس", m.InspectorName);
        y = Field(canvas, right, y, r.Left + pad, "کد بازرس", m.InspectorCode);

        // فیلدهای ۲۴ و ۲۵ در یک کادر واحد. در صورت نبود تصویر، کادر خالی می‌ماند
        // تا روی چاپ مهر و امضا بخورد و کد بازرس دستی نوشته شود.
        //
        // مهر مجری (فیلد ۱۳) اینجا نیست: به ستون «مشخصات مجری» منتقل شده، وگرنه
        // همان یک مهر دو بار روی برگه چاپ می‌شد.
        _imageBox.Draw(canvas,
            new SKRect(r.Left + pad, y + 4f, right, r.Bottom - 6f),
            m.InspectorStamp, "مهر و امضا بازرس");
    }

    // ==================== ابزارهای کمکی ====================

    /// <summary>یک ردیف «برچسب: مقدار» و بازگرداندن مختصات y ردیف بعد.</summary>
    private float Field(SKCanvas canvas, float right, float y, float left,
                        string label, string? value)
    {
        text.Draw(canvas, label, right, y, _label);
        float labelWidth = text.Measure(label, _label);

        float valueRight = right - labelWidth - 5f;
        float available = Math.Max(valueRight - left, 8f);
        text.Draw(canvas, string.IsNullOrWhiteSpace(value) ? "—" : value,
                  valueRight, y, _value, TextAnchor.Right, available);

        // خط راهنمای پرکردن دستی
        canvas.DrawLine(left, y + 2f, right - labelWidth - 7f, y + 2f, _hair);
        return y + 11f;
    }

    private static string? Num(double? v, string unit) => v is null ? null : $"{v:0.##} {unit}";

}
