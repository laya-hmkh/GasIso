using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// سطر معرفی نرم‌افزار در حاشیه‌ی پایین هر صفحه‌ی برگه (۱۴۰۵/۰۸/۲۵).
/// </summary>
/// <remarks>
/// زیر کادر بیرونی چاپ می‌شود، در حاشیه‌ی سفید کاغذ، تا روی هیچ خانه‌ای از فرم
/// نیفتد. نسخه از خود برنامه خوانده می‌شود، پس با هر انتشار خودش درست می‌ماند.
/// </remarks>
public static class SheetFooter
{
    /// <summary>نسخه‌ی برنامه، سه‌بخشی (مثلاً 2.0.0).</summary>
    public static string Version =>
        typeof(SheetFooter).Assembly.GetName().Version?.ToString(3) ?? "";

    public static string Credit =>
        $"نرم‌افزار ایزوگاز نسخه‌ی {Version}  ـ  طراحی شرکت دیجیتال ارتباطات ایرانیان  ـ  شماره تماس 09919221773";

    /// <param name="frame">کادر بیرونی صفحه؛ سطر زیر آن، وسط‌چین، نوشته می‌شود.</param>
    public static void Draw(SKCanvas canvas, PersianText text, SKRect frame)
    {
        using var paint = new SKPaint { Color = new SKColor(0x44, 0x44, 0x44), TextSize = 7f, IsAntialias = true };
        text.Draw(canvas, Credit, frame.MidX, frame.Bottom + 13f, paint, TextAnchor.Center);
    }
}
