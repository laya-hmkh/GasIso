using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// چاپ جدول ظرفیت لوله روی برگه، به‌عنوان مرجع کنار نقشه.
/// </summary>
/// <remarks>
/// <b>چیدمان برگه‌ی نمونه‌ی کارفرما (۱۴۰۵/۰۸/۲۵):</b> جدول ایستاده است — طول‌ها
/// (L/N) در ستون سمت راست، سایزها در سرستون — و زیرش تعهد اجناس شرکت مجری با جای
/// «مهر و امضاء». پیش‌تر جدول ترانهاده و نواری تمام‌عرض بالای کادر عنوان بود.
/// <para>
/// اعداد <b>عیناً</b> از همان داده‌ای می‌آیند که موتور سایزبندی استفاده می‌کند،
/// نه از یک نسخه‌ی جداگانه — وگرنه روزی جدولِ چاپ‌شده و جدولِ محاسبه از هم
/// جدا می‌افتادند و کاربر نمی‌فهمید کدام درست است.
/// </para>
/// </remarks>
public sealed class CapacityTableRenderer(PersianText text)
{
    private static readonly SKColor Ink = new(0x11, 0x11, 0x11);
    private static readonly SKColor Line = new(0x33, 0x33, 0x33);
    private static readonly SKColor Muted = new(0x55, 0x55, 0x55);

    /// <summary>سهم کادر تعهد اجناس از ارتفاع ستون جدول.</summary>
    private const float UndertakingRatio = 0.15f;

    /// <summary>سهم ستون «مهر و امضاء» از پهنای کادر تعهد اجناس.</summary>
    private const float StampColumnRatio = 0.28f;

    /// <param name="contractorStamp">مهر شرکت مجری، برای خانه‌ی «مهر و امضاء» زیر تعهد اجناس.</param>
    public void Render(SKCanvas canvas, SKRect area, CapacityTable? table, EmbeddedImage? contractorStamp = null)
    {
        using var border = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        using var hair = new SKPaint
        { Color = Line, StrokeWidth = 0.4f, Style = SKPaintStyle.Stroke, IsAntialias = true };

        canvas.DrawRect(area, border);

        float boxTop = area.Bottom - area.Height * UndertakingRatio;
        DrawUndertaking(canvas, new SKRect(area.Left, boxTop, area.Right, area.Bottom), border, contractorStamp);

        if (table is null || table.Rows.Count == 0) return;
        DrawTable(canvas, new SKRect(area.Left, area.Top, area.Right, boxTop), table, hair);
    }

    private void DrawTable(SKCanvas canvas, SKRect r, CapacityTable table, SKPaint hair)
    {
        var rows = table.Rows;
        var sizes = table.Sizes;

        // ستون‌ها از راست: L/N، سپس سایزها صعودی به سمت چپ — همان ترتیب نمونه.
        int columns = sizes.Count + 1;
        float colWidth = r.Width / columns;
        float rowHeight = r.Height / (rows.Count + 1);

        float cellSize = Math.Min(5.2f, rowHeight * 0.62f);
        using var cell = new SKPaint { Color = Ink, TextSize = cellSize, IsAntialias = true };
        using var head = new SKPaint
        { Color = Ink, TextSize = Math.Min(5.8f, rowHeight * 0.7f), IsAntialias = true, FakeBoldText = true };

        float ColumnMid(int c) => r.Right - c * colWidth - colWidth / 2f;   // c=0 → L/N
        float Baseline(int row) => r.Top + row * rowHeight + rowHeight / 2f + cellSize * 0.36f;

        // خطوط جدول
        for (int c = 1; c < columns; c++)
            canvas.DrawLine(r.Right - c * colWidth, r.Top, r.Right - c * colWidth, r.Bottom, hair);
        for (int row = 1; row <= rows.Count; row++)
            canvas.DrawLine(r.Left, r.Top + row * rowHeight, r.Right, r.Top + row * rowHeight, hair);

        // سرستون
        Centered(canvas, "L/N", ColumnMid(0), Baseline(0), head);
        for (int s = 0; s < sizes.Count; s++)
            Centered(canvas, sizes[s].Key, ColumnMid(s + 1), Baseline(0), head);

        for (int i = 0; i < rows.Count; i++)
        {
            float y = Baseline(i + 1);
            Centered(canvas, Trim(rows[i].LengthM), ColumnMid(0), y, head);

            for (int s = 0; s < sizes.Count; s++)
                if (rows[i].Capacity.TryGetValue(sizes[s].Key, out double capacity))
                    Centered(canvas, Trim(capacity), ColumnMid(s + 1), y, cell);
        }
    }

    /// <summary>
    /// تعهد اجناس شرکت مجری و جای مهر و امضاء — زیر جدول، مثل برگه‌ی نمونه.
    /// </summary>
    /// <remarks>
    /// تعهد از آنِ شرکت مجری است، پس مهر شرکت (۱۴۰۵/۰۸/۲۵) در ستون چپ همین کادر
    /// می‌نشیند؛ متن به ستون راست می‌رود تا مهر رویش نیفتد.
    /// </remarks>
    private void DrawUndertaking(SKCanvas canvas, SKRect r, SKPaint border, EmbeddedImage? stamp)
    {
        canvas.DrawLine(r.Left, r.Top, r.Right, r.Top, border);

        const float pad = 4f;
        float stampRight = r.Left + r.Width * StampColumnRatio;
        float textWidth = r.Right - stampRight - pad * 2;
        using var body = new SKPaint { Color = Ink, TextSize = 5.6f, IsAntialias = true, FakeBoldText = true };
        using var label = new SKPaint { Color = Muted, TextSize = 5.4f, IsAntialias = true };

        // اندازه‌ی قلم از پیش قفل نمی‌شود؛ بزرگ‌ترین اندازه‌ای که کامل جا شود.
        float available = r.Height - 6f;
        foreach (var size in new[] { 5.6f, 5.2f, 4.8f, 4.4f })
        {
            body.TextSize = size;
            if (text.Wrap(SiteNotes.MaterialsUndertaking, body, textWidth).Count * size * 1.3f <= available)
                break;
        }

        text.DrawWrapped(canvas, SiteNotes.MaterialsUndertaking, r.Right - pad, r.Top + body.TextSize + 3f,
                         textWidth, body.TextSize * 1.3f, body);

        float labelX = (r.Left + stampRight) / 2f;
        text.Draw(canvas, "مهر و امضاء", labelX, r.Bottom - 3f, label, TextAnchor.Center);
        FitStamp(canvas, stamp, new SKRect(r.Left + 3f, r.Top + 3f, stampRight - 2f, r.Bottom - label.TextSize - 5f));
    }

    /// <summary>تصویر مهر، هم‌نسبت و وسط کادر؛ نبودش خطا نیست — جای مهر دستی.</summary>
    private static void FitStamp(SKCanvas canvas, EmbeddedImage? image, SKRect area)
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

    /// <summary>عدد یا سایز لاتین، وسط‌چین — بی‌شکل‌دهی فارسی.</summary>
    private void Centered(SKCanvas canvas, string value, float x, float y, SKPaint paint) =>
        text.DrawPlain(canvas, value, x - text.Measure(value, paint) / 2f, y, paint);

    /// <summary>عدد بدون صفر اضافی — جدول باید فشرده و خوانا بماند.</summary>
    private static string Trim(double value) =>
        value == Math.Floor(value) ? $"{value:0}" : $"{value:0.#}";
}
