using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// صفحه‌ی دوم برگه: فرم بازرسی، A3 ایستاده.
/// </summary>
/// <remarks>
/// <b>خانه‌به‌خانه از فرم نمونه‌ی کارفرماست</b> (<c>new-appeariance/page-2.jpg</c>،
/// ۱۴۰۵/۰۸/۲۵). نسبت‌ها از روی همان برگه اندازه گرفته شده‌اند (بر حسب پیکسل
/// تصویر نمونه، که اینجا به کاغذ مقیاس می‌شوند).
/// <para>
/// به خواست کارفرما <b>فقط چهار ردیف نوبت بازرسی</b> از برنامه پر می‌شود: مهر بازرس
/// در خانه‌ی «مهر و امضاء» آن ردیف، نام، شماره‌ی کارمندی و تاریخ، علامت «قبول» یا
/// «مردود»، و متن اشکالات یا «تأیید می‌باشد» در خانه‌ی «شرح اشکالات». باقی فرم
/// (جدول قبول/مردود هر مورد، تیک‌های بالای فرم، مبالغ، تأیید رییس بازرسی،
/// ملاحظات) خالی چاپ می‌شود تا دستی پر شود.
/// </para>
/// </remarks>
public sealed class InspectionSheetRenderer(PersianText text)
{
    /// <summary>عرض A3 ایستاده — ۲۹۷ میلی‌متر.</summary>
    public static float WidthPt => SheetLayout.Mm(297);

    /// <summary>ارتفاع A3 ایستاده — ۴۲۰ میلی‌متر.</summary>
    public static float HeightPt => SheetLayout.Mm(420);

    public static SKRect Frame => new(
        SheetLayout.MarginPt, SheetLayout.MarginPt,
        WidthPt - SheetLayout.MarginPt, HeightPt - SheetLayout.MarginPt);

    // ---- اندازه‌های فرم نمونه، بر حسب پیکسل تصویر نمونه
    private const float SampleTopBox = 561, SampleGap = 49, SampleBottomBox = 565;
    private const float SampleAddress = 27, SampleOwner = 26, SampleHeader = 142;

    /// <summary>سهم بلوک متن سمت راست از عرض کادر بالا.</summary>
    private const float RightBlockRatio = 0.314f;

    /// <summary>سهم ستون «قبول / مردود / شرح اشکالات».</summary>
    private const float LabelColumnRatio = 0.036f;

    /// <summary>سهم خانه‌ی «موقعیت ملک» در ردیف مالک.</summary>
    private const float PropertySideRatio = 0.204f;

    /// <summary>ارتفاع هر زیرردیف قبول/مردود، از ارتفاع یک نوبت.</summary>
    private const float StripRatio = 0.155f;

    private static readonly SKColor Ink = new(0x11, 0x11, 0x11);

    private readonly SKPaint _border = new()
    { Color = SKColors.Black, StrokeWidth = 1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    private readonly SKPaint _grid = new()
    { Color = new SKColor(0x22, 0x22, 0x22), StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    private readonly SKPaint _box = new()
    { Color = Ink, StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    private readonly SKPaint _bold = new()
    { Color = Ink, TextSize = 8.4f, IsAntialias = true, FakeBoldText = true };
    private readonly SKPaint _head = new()
    { Color = Ink, TextSize = 6.8f, IsAntialias = true, FakeBoldText = true };
    private readonly SKPaint _value = new() { Color = new SKColor(0x0B, 0x2E, 0x6B), TextSize = 8f, IsAntialias = true };

    /// <summary>ستون‌های جدول بازرسی، از راست به چپ.</summary>
    private static readonly string[] Columns =
    [
        "فشار هوا",
        "جهت قرار گرفتن شیرها", "ارتفاع شیرها", "نوع شیر",
        "نحوه نوارپیچی", "نوع نوار و پرایمر", "نوع بستها", "رنگ‌آمیزی",
        "نوع اتصالات", "نحوه جوشکاری", "فاصله علمک جهت نصب رگلاتور", "قطر انتهای لوله رابط",
        "وجود تهویه هوای کافی", "فاصله شیر اصلی و مهره ماسوره", "موقعیت شیر اصلی",
        "چپ و راست محل کنتور", "نوع شیر", "قطر شیر اصلی", "ارتفاع شیر اصلی"
    ];

    /// <summary>سرگروه‌ها: (اولین ستون، آخرین ستون، عنوان، ردیف ۰ یا ۱).</summary>
    private static readonly (int From, int To, string Title, int Level)[] Groups =
    [
        (1, 3, "شیرهای مصرف کننده", 0),
        (4, 7, "موقعیت لوله", 0),
        (4, 5, "روی کار", 1),
        (6, 7, "توی کار", 1),
        (12, 18, "محل کنتور", 0)
    ];

    /// <summary>عنوان چهار ردیف نوبت، عیناً از فرم نمونه.</summary>
    private static readonly string[] RoundTitles =
    [
        "نوبت اول مبلغ",
        "هزینه بازرسی نوبت اول مبلغ",
        "هزینه بازرسی نوبت اول مبلغ دوم",
        "هزینه بازرسی نوبت اول مبلغ سوم"
    ];

    /// <param name="summary">
    /// خلاصه‌ی نقشه، برای «تعداد گاز سوزها»؛ بی‌آن این خانه خالی می‌ماند.
    /// </param>
    public void Render(SKCanvas canvas, ProjectMetadata meta, DrawingSummary? summary = null)
    {
        canvas.Clear(SKColors.White);
        using var frame = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 1.4f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        canvas.DrawRect(Frame, frame);

        float left = SheetLayout.Mm(14), right = WidthPt - SheetLayout.Mm(14);
        float top = SheetLayout.Mm(16), bottom = HeightPt - SheetLayout.Mm(14);
        float k = (bottom - top) / (SampleTopBox + SampleGap + SampleBottomBox);

        var topBox = new SKRect(left, top, right, top + SampleTopBox * k);
        var bottomBox = new SKRect(left, topBox.Bottom + SampleGap * k, right, bottom);

        DrawTopBox(canvas, topBox, meta, summary);
        DrawBottomBox(canvas, bottomBox, meta);
        SheetFooter.Draw(canvas, text, Frame);
    }

    // ======================================================================
    //  کادر بالا: مالک و آدرس، جدول موارد بازرسی، چهار نوبت
    // ======================================================================

    /// <remarks>
    /// <b>هیچ داده‌ای دو بار وارد نمی‌شود</b> (کارفرما، ۱۴۰۵/۰۸/۲۵): آنچه برنامه از
    /// صفحه‌ی اول دارد — مالک، آدرس، نوع کار (جوشی/دنده‌ای از اتصالات) و تعداد
    /// گازسوزها — خودکار پر می‌شود. خانه‌هایی که داوری بازرس در محل‌اند (موقعیت ملک،
    /// درب، دودکش، مطابقت با نقشه، جدول قبول/مردود) خالی می‌مانند.
    /// </remarks>
    private void DrawTopBox(SKCanvas canvas, SKRect r, ProjectMetadata meta, DrawingSummary? summary)
    {
        canvas.DrawRect(r, _border);
        float k = r.Height / SampleTopBox;
        float yAddress = r.Top + SampleAddress * k;
        float yOwner = yAddress + SampleOwner * k;
        float yHeader = yOwner + SampleHeader * k;

        float xGrid = r.Right - r.Width * RightBlockRatio;             // لبه‌ی راست جدول
        float xLabel = xGrid + r.Width * LabelColumnRatio;             // لبه‌ی راست ستون قبول/مردود
        float xSide = xGrid - r.Width * PropertySideRatio;             // «موقعیت ملک» | «درب قابل دسترس»
        const float pad = 4f;

        // ---- آدرس
        text.Draw(canvas, "آدرس:", r.Right - pad, yAddress - 6f, _bold);
        float addressRight = r.Right - pad - text.Measure("آدرس:", _bold) - 6f;
        text.Draw(canvas, Blank(meta.OwnerAddress), addressRight, yAddress - 6f, _value,
                  TextAnchor.Right, addressRight - r.Left - pad);
        canvas.DrawLine(r.Left, yAddress, r.Right, yAddress, _grid);

        // ---- مالک | موقعیت ملک | درب قابل دسترس کلیه طبقات
        float ownerBase = yOwner - 5.5f;
        text.Draw(canvas, "مالک:", r.Right - pad, ownerBase, _bold);
        float ownerRight = r.Right - pad - text.Measure("مالک:", _bold) - 6f;
        text.Draw(canvas, Blank(meta.OwnerName), ownerRight, ownerBase, _value,
                  TextAnchor.Right, ownerRight - xGrid - pad);
        canvas.DrawLine(xGrid, yAddress, xGrid, r.Bottom, _grid);
        canvas.DrawLine(xSide, yAddress, xSide, yOwner, _grid);
        FitInline(canvas, xGrid - pad, ownerBase, xGrid - xSide - pad * 2, _bold,
                  "موقعیت ملک", "_10", "شمالی", "[]", "جنوبی", "[]");
        FitInline(canvas, xSide - pad, ownerBase, xSide - r.Left - pad * 2, _bold,
                  "درب قابل دسترس کلیه طبقات", "_14", "شمالی", "[]", "جنوبی", "[]", "شرقی", "[]", "غربی", "[]");
        canvas.DrawLine(r.Left, yOwner, r.Right, yOwner, _grid);

        // ---- چک‌لیست سمت راست، هم‌ارتفاع سرستون جدول
        // نوع کار از اتصالات صفحه‌ی اول؛ تعداد گازسوزها از جدول مصرف‌کننده‌ها.
        var kinds = Enum.GetValues<FittingKind>();
        bool welded = kinds.Any(k => meta.Fittings[k].Welded > 0);
        bool threaded = kinds.Any(k => meta.Fittings[k].Threaded > 0);
        int appliances = summary?.TotalConsumerCount ?? 0;
        string[][] checklist =
        [
            ["انجام کار مطابق نقشه تایید شده می باشد", "[]", "نمی باشد", "[]"],
            ["دودکش برای گازسوزها", "_16", "نصب شده", "[]", "نشده", "[]"],
            ["مسیر لوله ها از حریم همسایه عبور می کند", "[]", "نمی کند", "[]"],
            ["نوع کار", "_30", "جوشی", welded ? "[x]" : "[]", "دنده ای", threaded ? "[x]" : "[]"],
            appliances > 0 ? ["تعداد گاز سوزها:", "~" + ToPersianDigits(appliances)] : ["تعداد گاز سوزها:"]
        ];
        float step = (yHeader - yOwner) / (checklist.Length + 0.3f);
        for (int i = 0; i < checklist.Length; i++)
            FitInline(canvas, r.Right - pad, yOwner + step * (i + 0.95f), r.Right - xGrid - pad * 2,
                      _bold, checklist[i]);

        DrawColumnHeads(canvas, new SKRect(r.Left, yOwner, xGrid, yHeader));
        canvas.DrawLine(r.Left, yHeader, r.Right, yHeader, _grid);

        // ---- چهار نوبت
        float roundHeight = (r.Bottom - yHeader) / InspectionRound.Count;
        canvas.DrawLine(xLabel, yHeader, xLabel, r.Bottom, _grid);
        for (int i = 0; i < InspectionRound.Count; i++)
        {
            var row = new SKRect(r.Left, yHeader + i * roundHeight, r.Right, yHeader + (i + 1) * roundHeight);
            if (i > 0) canvas.DrawLine(r.Left, row.Top, r.Right, row.Top, _grid);
            DrawRound(canvas, row, xGrid, xLabel, i, meta.Inspections[i], meta.InspectorStamp);
        }
    }

    /// <summary>سرستون‌های عمودی جدول موارد بازرسی، با سرگروه‌ها.</summary>
    private void DrawColumnHeads(SKCanvas canvas, SKRect r)
    {
        float cw = r.Width / Columns.Length;
        float band = r.Height * 19f / SampleHeader;   // ارتفاع ردیف سرگروه

        float ColumnRight(int i) => r.Right - i * cw;
        int LevelOf(int column) =>
            Groups.Where(g => column >= g.From && column <= g.To).Select(g => g.Level + 1).DefaultIfEmpty(0).Max();

        foreach (var g in Groups)
        {
            float top = r.Top + g.Level * band;
            float gr = ColumnRight(g.From), gl = ColumnRight(g.To + 1);
            text.Draw(canvas, g.Title, (gr + gl) / 2f, top + band / 2f + 2.4f, _head, TextAnchor.Center, gr - gl - 2f);
            canvas.DrawLine(gl, top + band, gr, top + band, _grid);
            if (g.Level == 1)
                canvas.DrawLine(gl, top, gl, top + band, _grid);
        }

        for (int i = 0; i < Columns.Length; i++)
        {
            float labelTop = r.Top + LevelOf(i) * band;
            VLabel(canvas, Columns[i], new SKRect(ColumnRight(i + 1), labelTop, ColumnRight(i), r.Bottom), _head);
        }

        // خط میان دو ستون از پایین‌ترین سرگروهِ مشترکشان شروع می‌شود.
        for (int i = 1; i < Columns.Length; i++)
        {
            int shared = Groups.Where(g => i - 1 >= g.From && i <= g.To).Select(g => g.Level + 1)
                               .DefaultIfEmpty(0).Max();
            canvas.DrawLine(ColumnRight(i), r.Top + shared * band, ColumnRight(i), r.Bottom, _grid);
        }
    }

    /// <summary>یک ردیف نوبت: جدول قبول/مردود، شرح اشکالات، و بلوک بازرس.</summary>
    private void DrawRound(SKCanvas canvas, SKRect row, float xGrid, float xLabel, int index,
                           InspectionRound round, EmbeddedImage stamp)
    {
        float sh = row.Height * StripRatio;
        float y1 = row.Top + sh, y2 = row.Top + 2 * sh;

        // ---- جدول قبول/مردود (خالی، برای علامت دستی)
        canvas.DrawLine(row.Left, y1, xLabel, y1, _grid);
        canvas.DrawLine(row.Left, y2, xLabel, y2, _grid);
        float cw = (xGrid - row.Left) / Columns.Length;
        for (int i = 1; i < Columns.Length; i++)
            canvas.DrawLine(xGrid - i * cw, row.Top, xGrid - i * cw, y2, _grid);

        // ---- ستون برچسب
        using var small = new SKPaint { Color = Ink, TextSize = 5.6f, IsAntialias = true, FakeBoldText = true };
        float mid = (xGrid + xLabel) / 2f;
        text.Draw(canvas, "قبول", mid, y1 - sh / 2f + 2f, small, TextAnchor.Center);
        text.Draw(canvas, "مردود", mid, y2 - sh / 2f + 2f, small, TextAnchor.Center);
        VLabel(canvas, "شرح اشکالات", new SKRect(xGrid, y2, xLabel, row.Bottom), _head);

        if (round.IsComplete)
        {
            // علامت نتیجه: دور واژه‌ی «قبول» یا «مردود» خط کشیده می‌شود، مثل علامت دستی.
            float cy = round.Outcome == InspectionOutcome.Approved ? y1 - sh / 2f : y2 - sh / 2f;
            using var pen = new SKPaint
            { Color = _value.Color, StrokeWidth = 0.9f, Style = SKPaintStyle.Stroke, IsAntialias = true };
            canvas.DrawOval(new SKRect(xGrid + 1.5f, cy - sh / 2f + 1f, xLabel - 1.5f, cy + sh / 2f - 1f), pen);

            DrawFindings(canvas, new SKRect(row.Left + 6f, y2 + 3f, xGrid - 6f, row.Bottom - 3f), round);
        }

        DrawInspectorBlock(canvas, new SKRect(xLabel, row.Top, row.Right, row.Bottom), index, round, stamp);
    }

    /// <summary>«تأیید می‌باشد»، یا فهرست شماره‌دار اشکالات با بزرگ‌ترین قلمی که جا شود.</summary>
    private void DrawFindings(SKCanvas canvas, SKRect r, InspectionRound round)
    {
        canvas.Save();
        canvas.ClipRect(r);

        var defects = round.CleanDefects;
        if (round.Outcome == InspectionOutcome.Approved || defects.Count == 0)
        {
            string verdict = round.Outcome == InspectionOutcome.Approved ? "تأیید می‌باشد" : "دارای اشکال";
            using var big = new SKPaint { Color = _value.Color, TextSize = 13f, IsAntialias = true, FakeBoldText = true };
            text.Draw(canvas, verdict, r.MidX, r.MidY + 4.5f, big, TextAnchor.Center);
            canvas.Restore();
            return;
        }

        var items = defects.Select((d, i) => $"{ToPersianDigits(i + 1)}- {d}").ToList();
        using var body = new SKPaint { Color = _value.Color, IsAntialias = true, FakeBoldText = true };
        float lineHeight = 0;
        foreach (var size in new[] { 8.4f, 7.6f, 6.8f, 6f, 5.4f, 4.8f })
        {
            body.TextSize = size;
            lineHeight = size * 1.35f;
            int lines = items.Sum(t => text.Wrap(t, body, r.Width).Count);
            if (lines * lineHeight <= r.Height) break;
        }

        float y = r.Top + body.TextSize;
        foreach (var item in items)
            y = text.DrawWrapped(canvas, item, r.Right, y, r.Width, lineHeight, body);
        canvas.Restore();
    }

    /// <summary>
    /// بلوک راست هر نوبت: عنوان و «ریال»، نام بازرس، شماره کارمندی، تاریخ، و مهر.
    /// </summary>
    private void DrawInspectorBlock(SKCanvas canvas, SKRect r, int index, InspectionRound round,
                                    EmbeddedImage stamp)
    {
        const float pad = 4f;
        float right = r.Right - pad;
        float stampRight = r.Left + r.Width * 0.42f;

        float Line(float share) => r.Top + r.Height * share;

        text.Draw(canvas, RoundTitles[index], right, Line(0.17f), _bold);
        text.Draw(canvas, "ریال", r.Left + pad + 4f, Line(0.17f), _bold, TextAnchor.Left);

        string[] labels = ["نام بازرس:", "شماره کارمندی:", "تاریخ:"];
        float[] shares = [0.40f, 0.61f, 0.83f];
        string?[] values = round.IsComplete
            ? [round.InspectorName, round.EmployeeNumber, round.Date]
            : [null, null, null];

        for (int i = 0; i < labels.Length; i++)
        {
            float y = Line(shares[i]);
            text.Draw(canvas, labels[i], right, y, _bold);
            float valueRight = right - text.Measure(labels[i], _bold) - 4f;
            if (!string.IsNullOrWhiteSpace(values[i]))
                text.Draw(canvas, values[i], valueRight, y, _value, TextAnchor.Right, valueRight - stampRight - 2f);
            else if (i == 2)
                text.Draw(canvas, "/   /", valueRight - 6f, y, _bold);
        }
        text.Draw(canvas, "مهر وامضاء", r.Left + r.Width * 0.34f, Line(0.83f), _bold);

        // مهر ثابت بازرس، فقط در نوبت تکمیل‌شده؛ نبودش خطا نیست — جای مهر دستی می‌ماند.
        if (round.IsComplete)
            FitImage(canvas, stamp, new SKRect(r.Left + 3f, Line(0.22f), stampRight, Line(0.83f) - _bold.TextSize - 1f));
    }

    // ======================================================================
    //  کادر پایین: تأیید لوله‌کشی، تأیید رییس بازرسی، مقررات، ملاحظات
    // ======================================================================

    private void DrawBottomBox(SKCanvas canvas, SKRect r, ProjectMetadata meta)
    {
        canvas.DrawRect(r, _border);
        float xLabel = r.Right - r.Width * 0.05f;
        canvas.DrawLine(xLabel, r.Top, xLabel, r.Bottom, _grid);

        float[] shares = [90, 95, 260, 120];
        string[] titles =
        [
            "تایید لوله‌کشی", "تایید رییس بازرسی",
            "قسمتی از مقررات و شرایط اجرای لوله‌کشی و بازرسی", "ملاحظات"
        ];
        float total = shares.Sum(), y = r.Top;
        var sections = new SKRect[shares.Length];
        for (int i = 0; i < shares.Length; i++)
        {
            float h = r.Height * shares[i] / total;
            sections[i] = new SKRect(r.Left, y, xLabel, y + h);
            VLabel(canvas, titles[i], new SKRect(xLabel, y, r.Right, y + h), _bold);
            y += h;
            if (i < shares.Length - 1) canvas.DrawLine(r.Left, y, r.Right, y, _grid);
        }

        DrawPipingApproval(canvas, sections[0], meta);
        DrawChiefApproval(canvas, sections[1]);
        DrawRegulations(canvas, sections[2]);
        // ملاحظات: خالی.
    }

    private static readonly string[] Ordinals = ["اول", "دوم", "سوم", "چهارم"];

    /// <summary>
    /// «تایید لوله‌کشی». با تأیید یک نوبت (۱۴۰۵/۰۸/۲۵) از همان نوبت پر می‌شود: شماره‌ی
    /// نوبت، تاریخ، نام بازرس، شماره‌ی کارمندی و مهر بازرس؛ وگرنه خالی، برای پر کردن دستی.
    /// </summary>
    /// <remarks>
    /// اگر چند نوبت «تأیید» داشته باشند، <b>آخرین</b> آن‌ها مبناست — تأییدی که پرونده
    /// را بسته است.
    /// </remarks>
    private void DrawPipingApproval(SKCanvas canvas, SKRect r, ProjectMetadata meta)
    {
        float right = r.Right - 8f, w = r.Width;
        int index = meta.Inspections.FindLastIndex(x => x.Outcome == InspectionOutcome.Approved);
        var approved = index >= 0 ? meta.Inspections[index] : null;
        string? date = Blank(approved?.Date);

        string[] dateItems = date is null ? ["_8", "/", "_14", "/", "_50"] : ["~" + date];
        FitInline(canvas, right, r.Top + r.Height * 0.26f, w - 16f, _bold,
                  ["پرونده فوق در نوبت", approved is null ? "_60" : "~" + Ordinals[index], "بازرسی در تاریخ",
                   .. dateItems,
                   "که طبق استانداردهای شرکت ملی گاز ایران اجرا گردیده بود مورد تأیید قرار گرفت."]);

        float y = r.Top + r.Height * 0.55f;
        (string Label, float Right, float Left, string? Value)[] fields =
        [
            ("نام بازرس:", right, right - w * 0.37f, Blank(approved?.InspectorName)),
            ("شماره کارمندی:", right - w * 0.37f, right - w * 0.61f, Blank(approved?.EmployeeNumber)),
            ("تاریخ:", right - w * 0.61f, right - w * 0.77f, date)
        ];
        foreach (var f in fields)
        {
            text.Draw(canvas, f.Label, f.Right, y, _bold);
            float valueRight = f.Right - text.Measure(f.Label, _bold) - 4f;
            if (f.Value is not null)
                text.Draw(canvas, f.Value, valueRight, y, _value, TextAnchor.Right, valueRight - f.Left - 6f);
        }

        float stampLabel = right - w * 0.77f;
        text.Draw(canvas, "مهر و امضاء", stampLabel, y, _bold);
        // مهر ثابت بازرس، کنار «مهر و امضاء» — مثل خانه‌ی همان نوبت در جدول بالا.
        if (approved is not null)
        {
            float labelLeft = stampLabel - text.Measure("مهر و امضاء", _bold) - 4f;
            FitImage(canvas, meta.InspectorStamp,
                     new SKRect(r.Left + 6f, r.Top + 3f, labelLeft, r.Bottom - 3f));
        }
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void DrawChiefApproval(SKCanvas canvas, SKRect r)
    {
        float right = r.Right - 8f, w = r.Width;
        FitInline(canvas, right, r.Top + r.Height * 0.24f, w - 16f, _bold,
                  "جمع هزینه‌های دریافت شده بابت بازرسی مجدد", "_130", "ریال می‌باشد.");
        text.Draw(canvas, "کلیه مدارک مورد نیاز دریافت گردیده است.", right, r.Top + r.Height * 0.40f, _bold);
        float y = r.Top + r.Height * 0.70f;
        text.Draw(canvas, "مقررات در مورد مجری (اخطار- تعلیق- محرومیت) اجرا گردیده است.", right, y, _bold);
        text.Draw(canvas, "مهر و امضاء", right - w * 0.77f, y, _bold);
    }

    private void DrawRegulations(SKCanvas canvas, SKRect r)
    {
        float right = r.Right - 8f, width = r.Width - 24f;
        float lh = _bold.TextSize * 1.95f;
        float y = r.Top + r.Height * 0.08f + _bold.TextSize;

        y = text.DrawWrapped(canvas,
            "۱- مجریان موظفند قرارداد لوله‌کشی گاز را با متقاضی امضاء نموده و یک برگ آن را ضمیمه نقشه پایان کار به شرکت ملی گاز ارائه نمایند.",
            right, y, width, lh, _bold);
        y = text.DrawWrapped(canvas,
            "۲- بازرسی از سیستم‌های لوله‌کشی هر محل برای مرحله اول مجانی و برای مراحل بعد هزینه بازرسی به شرح زیر از متقاضی به حساب مجری لوله‌کشی گاز اخذ خواهد شد:",
            right, y, width, lh, _bold);
        text.Draw(canvas, "نوبت اول مجانی", right, y, _bold); y += lh;
        Inline(canvas, right, y, _bold, true, "نوبت دوم", "_40", "ریال"); y += lh;
        Inline(canvas, right, y, _bold, true, "نوبت سوم", "_40", "ریال"); y += lh;
        Inline(canvas, right, y, _bold, true, "و در صورت نیاز به بازرسی بعدی", "_110", "ریال بر مبلغ قبلی اضافه خواهد شد.");
        y += lh;
        y = text.DrawWrapped(canvas,
            "۳- چنانچه پرونده لوله‌کشی گاز اجرا شده توسط هر یک از مجریان به سه نوبت بازرسی کشانده شود برای بار اول به مجری اخطار کتبی و برای بار دوم دو ماه تعلیق(عدم دریافت نقشه) و برای بار سوم به مدت یکسال از کار گازرسانی محروم خواهد شد.",
            right, y, width, lh, _bold);
        text.DrawWrapped(canvas,
            "۴- نقشه لوله‌کشی گاز باید در دو برگ ممهور به نام مجری و شامل جداول مصرفی گاز لوله و اتصالات مصرف شده باشد.",
            right, y, width, lh, _bold);
    }

    // ==================== ابزارهای کمکی ====================

    /// <summary>
    /// متن پشت‌سرهم از راست به چپ. <c>"[]"</c> مربع انتخاب برداری است،
    /// <c>"_N"</c> فاصله‌ی خالی N پوینتی (جای نوشتن دستی) و <c>"~متن"</c> مقداری
    /// که برنامه پر کرده (به رنگ مقدارها).
    /// </summary>
    /// <returns>عرض کل.</returns>
    private float Inline(SKCanvas canvas, float right, float y, SKPaint paint, bool draw, params string[] items)
    {
        float x = right;
        using var value = new SKPaint
        { Color = _value.Color, TextSize = paint.TextSize, IsAntialias = true, FakeBoldText = true };
        foreach (var item in items)
        {
            if (item.StartsWith('~'))
            {
                x -= 2f;
                if (draw) text.Draw(canvas, item[1..], x, y, value);
                x -= text.Measure(item[1..], value) + 5f;
            }
            else if (item is "[]" or "[x]")
            {
                float s = paint.TextSize * 0.85f;
                var square = new SKRect(x - s, y - s * 0.92f, x, y + s * 0.08f);
                if (draw) canvas.DrawRect(square, _box);
                if (draw && item == "[x]") DrawTick(canvas, square);
                x -= s + 5f;
            }
            else if (item.StartsWith('_') && float.TryParse(item[1..], out float gap))
            {
                x -= gap * paint.TextSize / 8.4f;
            }
            else
            {
                if (draw) text.Draw(canvas, item, x, y, paint);
                x -= text.Measure(item, paint) + 3f;
            }
        }
        return right - x;
    }

    /// <summary>مثل <see cref="Inline"/>، با کوچک کردن قلم تا در عرض داده‌شده جا شود.</summary>
    private void FitInline(SKCanvas canvas, float right, float y, float maxWidth, SKPaint paint,
                           params string[] items)
    {
        float original = paint.TextSize;
        float width = Inline(canvas, right, y, paint, false, items);
        if (width > maxWidth) paint.TextSize = original * maxWidth / width;
        Inline(canvas, right, y, paint, true, items);
        paint.TextSize = original;
    }

    /// <summary>برچسب عمودی (از پایین به بالا)، وسط خانه؛ اگر بلندتر بود کوچک می‌شود.</summary>
    private void VLabel(SKCanvas canvas, string label, SKRect cell, SKPaint paint)
    {
        float original = paint.TextSize;
        float width = text.Measure(label, paint), room = cell.Height - 6f;
        if (width > room && width > 0) paint.TextSize = original * room / width;

        canvas.Save();
        canvas.Translate(cell.MidX, cell.MidY);
        canvas.RotateDegrees(-90);
        text.Draw(canvas, label, 0, paint.TextSize * 0.36f, paint, TextAnchor.Center);
        canvas.Restore();
        paint.TextSize = original;
    }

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

    /// <summary>تیک برداری درون مربع، به رنگ مقدارها (پرشده از برنامه).</summary>
    private void DrawTick(SKCanvas canvas, SKRect box)
    {
        using var tick = new SKPaint
        {
            Color = _value.Color, StrokeWidth = Math.Max(0.8f, box.Width * 0.16f),
            Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };
        float w = box.Width, h = box.Height;
        using var path = new SKPath();
        path.MoveTo(box.Left + w * 0.20f, box.Top + h * 0.52f);
        path.LineTo(box.Left + w * 0.43f, box.Bottom - h * 0.20f);
        path.LineTo(box.Right - w * 0.12f, box.Top + h * 0.16f);
        canvas.DrawPath(path, tick);
    }

    private static string ToPersianDigits(int n) =>
        string.Concat(n.ToString().Select(c => (char)('۰' + (c - '0'))));
}
