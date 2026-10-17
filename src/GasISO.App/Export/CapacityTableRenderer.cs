using GasISO.Domain.Sizing;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// چاپ جدول ظرفیت لوله روی برگه، به‌عنوان مرجع کنار نقشه.
/// </summary>
/// <remarks>
/// <b>جدول ترانهاده چاپ می‌شود:</b> در فایل مرجع، طول‌ها در ستون سمت راست و
/// سایزها در سرستون‌اند — بلوکی بلند و باریک با ۳۰ ردیف. روی کاغذ افقی A3 چنین
/// شکلی جا نمی‌شود مگر با کوچک کردن نقشه. با جابه‌جا کردن محورها، همان داده
/// نواری پهن و کم‌ارتفاع می‌شود که به شکل کاغذ می‌خورد و خوانا می‌ماند.
/// <para>
/// اعداد <b>عیناً</b> از همان داده‌ای می‌آیند که موتور سایزبندی استفاده می‌کند،
/// نه از یک نسخه‌ی جداگانه — وگرنه روزی جدولِ چاپ‌شده و جدولِ محاسبه از هم
/// جدا می‌افتادند و کاربر نمی‌فهمید کدام درست است.
/// </para>
/// </remarks>
public sealed class CapacityTableRenderer(PersianText text)
{
    private static readonly SKColor Ink = new(0x11, 0x11, 0x11);
    private static readonly SKColor Line = new(0x44, 0x44, 0x44);
    private static readonly SKColor Muted = new(0x66, 0x66, 0x66);
    private static readonly SKColor HeaderFill = new(0xEE, 0xEE, 0xEE);

    public void Render(SKCanvas canvas, SKRect area, CapacityTable table)
    {
        using var border = new SKPaint
        { Color = SKColors.Black, StrokeWidth = 1.1f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        using var hair = new SKPaint
        { Color = Line, StrokeWidth = 0.4f, Style = SKPaintStyle.Stroke, IsAntialias = true };
        using var fill = new SKPaint { Color = HeaderFill, Style = SKPaintStyle.Fill };

        canvas.DrawRect(area, border);

        const float pad = 4f;
        float right = area.Right - pad;

        using var head = new SKPaint
        { Color = Ink, TextSize = 7f, IsAntialias = true, FakeBoldText = true };
        using var note = new SKPaint { Color = Muted, TextSize = 5.2f, IsAntialias = true };

        text.Draw(canvas, "جدول ظرفیت لوله", right, area.Top + 10f, head);
        text.Draw(canvas, "ظرفیت بر حسب مترمکعب بر ساعت · L/N طول مسیر بر حسب متر",
                  right - text.Measure("جدول ظرفیت لوله", head) - 8f, area.Top + 10f, note);

        float tableTop = area.Top + 14f;
        float tableBottom = area.Bottom - pad;

        var rows = table.Rows;
        var sizes = table.Sizes;

        // یک ردیف سرستون برای طول‌ها، به‌علاوه‌ی یک ردیف برای هر سایز.
        float rowHeight = (tableBottom - tableTop) / (sizes.Count + 1);

        // ستون برچسب سمت راست است چون برگه راست‌به‌چپ خوانده می‌شود؛
        // طول‌ها از راست به چپ صعودی می‌روند.
        float labelWidth = 34f;
        float dataRight = right - labelWidth;
        float colWidth = (dataRight - (area.Left + pad)) / rows.Count;

        using var cell = new SKPaint { Color = Ink, TextSize = 4.6f, IsAntialias = true };
        using var label = new SKPaint
        { Color = Ink, TextSize = 5f, IsAntialias = true, FakeBoldText = true };

        canvas.DrawRect(new SKRect(area.Left + pad, tableTop, right, tableTop + rowHeight), fill);

        // ردیف سرستون: L/N و طول‌ها
        float y = tableTop + rowHeight - 2f;
        text.Draw(canvas, "L/N", right, y, label, TextAnchor.Right, labelWidth - 2f);
        for (int i = 0; i < rows.Count; i++)
        {
            float cx = dataRight - i * colWidth - colWidth / 2f;
            text.DrawPlain(canvas, Trim(rows[i].LengthM),
                           cx - text.Measure(Trim(rows[i].LengthM), label) / 2f, y, label);
        }

        // ردیف هر سایز
        for (int s = 0; s < sizes.Count; s++)
        {
            float top = tableTop + (s + 1) * rowHeight;
            y = top + rowHeight - 2f;

            canvas.DrawLine(area.Left + pad, top, right, top, hair);

            // نام سایز لاتین است و نباید از شکل‌دهی فارسی رد شود.
            string key = sizes[s].Key;
            text.DrawPlain(canvas, key, right - text.Measure(key, label), y, label);

            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Capacity.TryGetValue(key, out double capacity)) continue;

                string value = Trim(capacity);
                float cx = dataRight - i * colWidth - colWidth / 2f;
                text.DrawPlain(canvas, value, cx - text.Measure(value, cell) / 2f, y, cell);
            }
        }

        // خط جداکننده‌ی ستون برچسب از داده
        canvas.DrawLine(dataRight, tableTop, dataRight, tableBottom, hair);
    }

    /// <summary>عدد بدون صفر اضافی — جدول باید فشرده و خوانا بماند.</summary>
    private static string Trim(double value) =>
        value == Math.Floor(value) ? $"{value:0}" : $"{value:0.#}";
}
