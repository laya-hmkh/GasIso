using System.Text;
using QRCoder;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// رسم کد QR روی برگه.
/// </summary>
/// <remarks>
/// ماژول‌ها یکی‌یکی به‌صورت مستطیل کشیده می‌شوند، نه اینکه تصویر PNG ساخته و
/// جاسازی شود. دلیلش همان قاعده‌ی کادر عنوان است: خروجی PDF برداری می‌ماند و در
/// چاپ A3 لبه‌ها تیز است — کد QRِ محو با موبایل خوانده نمی‌شود.
/// <para>
/// تولید کاملاً آفلاین است؛ هیچ سرویسی صدا زده نمی‌شود.
/// QRCoder با مجوز MIT است، پس توزیعش با برنامه مانعی ندارد.
/// </para>
/// </remarks>
public static class QrBox
{
    /// <summary>
    /// کد QR متن داده‌شده را درون <paramref name="area"/> می‌کشد و مربع نتیجه را
    /// برمی‌گرداند. اگر متن خالی باشد چیزی کشیده نمی‌شود.
    /// </summary>
    public static SKRect? Draw(SKCanvas canvas, SKRect area, string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return null;
        if (area.Width < 8 || area.Height < 8) return null;

        using var generator = new QRCodeGenerator();
        // سطح M تعادل معمول است: در برابر مهر خوردن و تا شدن برگه مقاوم است
        // بدون اینکه ماژول‌ها آن‌قدر ریز شوند که در چاپ به‌هم بچسبند.
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);

        var matrix = data.ModuleMatrix;
        int modules = matrix.Count;
        if (modules == 0) return null;

        // QRCoder چهار ماژول حاشیه‌ی سکوت را خودش در ماتریس گذاشته است.
        float side = Math.Min(area.Width, area.Height);
        float step = side / modules;
        float left = area.Left + (area.Width - side) / 2;
        float top = area.Top + (area.Height - side) / 2;

        using var white = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
        using var black = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };

        var box = new SKRect(left, top, left + side, top + side);
        canvas.DrawRect(box, white);

        for (int y = 0; y < modules; y++)
        {
            var row = matrix[y];
            for (int x = 0; x < modules; x++)
            {
                if (!row[x]) continue;

                // یک سرِ سوزن هم‌پوشانی، تا در چاپ بین ماژول‌ها خط سفید مو نیفتد.
                canvas.DrawRect(
                    left + x * step, top + y * step,
                    step + 0.05f, step + 0.05f, black);
            }
        }

        // همان نشانی را به‌صورت annotation روی همین مربع می‌نشانیم تا در PDF
        // با کلیک هم باز شود، نه فقط با اسکن. روی بوم رستری (خروجی تصویری و
        // پیش‌نمایش) این فراخوانی بی‌اثر است، پس شرط لازم ندارد.
        //
        // <b>ولی فقط وقتی محتوا واقعاً نشانی است.</b> هر کد QR لینک نیست: کد
        // شماره‌ی نقشه یک متن ساده است و annotation کردنش در PDF لینکی می‌سازد
        // که خواننده رویش کلیک می‌کند و هیچ اتفاقی نمی‌افتد. تشخیص اینجا انجام
        // می‌شود نه در صدا‌زننده، تا هیچ‌کس نتواند اشتباه پاسش بدهد.
        if (IsWebLink(payload))
        {
            // تله: بایت صفرِ پایان رشته لازم است. Skia محتوای SKData را رشته‌ی C
            // می‌بیند و تا اولین صفر جلو می‌رود؛ بدون آن، PDF با `/URI ()` خالی
            // ساخته می‌شود — لینک هست ولی به هیچ‌جا نمی‌رود. چون در ظاهر برگه
            // چیزی پیدا نیست، این خرابی بی‌سروصدا رد می‌شود.
            // (SKString.FromCString این کار را می‌کند، ولی SKData معادلش را ندارد.)
            using var url = SKData.CreateCopy(Encoding.UTF8.GetBytes(payload + '\0'));
            canvas.DrawUrlAnnotation(box, url);
        }

        return box;
    }

    /// <summary>آیا این محتوا نشانی وبی است که کلیک روی آن معنا دارد؟</summary>
    private static bool IsWebLink(string payload) =>
        payload.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        payload.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
