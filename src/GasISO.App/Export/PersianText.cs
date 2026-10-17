using System.Text.RegularExpressions;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace GasISO.App.Export;

/// <summary>ترازبندی افقی متن نسبت به نقطه‌ی داده‌شده.</summary>
public enum TextAnchor
{
    /// <summary>نقطه، لبه‌ی راست متن است — پیش‌فرض متن فارسی.</summary>
    Right,
    /// <summary>نقطه، لبه‌ی چپ متن است.</summary>
    Left,
    /// <summary>نقطه، مرکز متن است.</summary>
    Center
}

/// <summary>
/// ترسیم متن فارسی روی بوم Skia.
/// </summary>
/// <remarks>
/// <b>چرا این کلاس لازم است:</b> <c>SKCanvas.DrawText</c> هر نویسه را جداگانه به
/// یک گلیف نگاشت می‌کند. برای فارسی یعنی حروف به هم نمی‌چسبند و ترتیبشان
/// چپ‌به‌راست می‌شود — خروجی کاملاً ناخوانا. HarfBuzz شکل‌دهی و ترتیب راست‌به‌چپ
/// را درست انجام می‌دهد.
/// <para>
/// متن فارسی و عدد را در یک رشته ترکیب نکنید؛ هر کدام را در سلول جداگانه بکشید.
/// شکل‌دهی، الگوریتم کامل دوجهته (bidi) نیست و متن ترکیبی ممکن است جابه‌جا شود.
/// </para>
/// </remarks>
public sealed class PersianText : IDisposable
{
    private readonly SKShaper _shaper;

    public SKTypeface Typeface { get; }

    /// <summary>
    /// قلم از <see cref="FontCatalog"/> گرفته می‌شود: اول قلم همراه برنامه،
    /// و در نبودش قلم سیستم.
    /// </summary>
    public PersianText()
    {
        Typeface = FontCatalog.Resolve();
        _shaper = new SKShaper(Typeface);
    }

    /// <summary>
    /// ترسیم متن بدون شکل‌دهی — برای عدد و حروف لاتین که نیازی به چسبیدن ندارند.
    /// </summary>
    /// <remarks>
    /// <b>حتی برای عدد هم باید از این متد استفاده شود، نه <c>canvas.DrawText</c> خام.</b>
    /// <c>SKPaint</c> بدون <c>Typeface</c> به قلم پیش‌فرض سیستم می‌افتد، و خروجی PDF
    /// آن قلم را جاسازی می‌کند — یعنی قلمِ ویندوز در محصولی که فروخته می‌شود.
    /// </remarks>
    public void DrawPlain(SKCanvas canvas, string? text, float x, float y, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return;
        paint.Typeface = Typeface;
        canvas.DrawText(text, x, y, paint);
    }

    // دنباله‌ی ارقام، به‌همراه جداکننده‌های داخلی مثل ممیز و اسلش.
    private static readonly Regex DigitRun = new(
        @"[0-9۰-۹٠-٩]+(?:[.,:/٫٬][0-9۰-۹٠-٩]+)*",
        RegexOptions.Compiled);

    private static readonly Regex RtlLetter = new(@"[؀-ۿ]", RegexOptions.Compiled);

    /// <summary>
    /// آماده‌سازی متن برای شکل‌دهنده: وارونه کردن دنباله‌های عددی.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم است:</b> شکل‌دهنده کل رشته را راست‌به‌چپ می‌چیند و الگوریتم
    /// کامل دوجهته ندارد، پس عدد چندرقمیِ داخل جمله‌ی فارسی وارونه چاپ می‌شود —
    /// «۴۸ ساعت» می‌شود «۸۴ ساعت» و «۳۰ پوند» می‌شود «۰۳ پوند». روی سندی که به
    /// شرکت گاز می‌رود این یعنی عدد غلط، نه فقط زشتی.
    /// <para>
    /// چاره: پیش از شکل‌دهی هر دنباله‌ی عددی را وارونه می‌کنیم تا وارونه‌سازی
    /// دوباره‌ی شکل‌دهنده آن را به ترتیب درست برگرداند. روی متن بدون حرف فارسی
    /// دست نمی‌زنیم، وگرنه عدد تنها خودش خراب می‌شد.
    /// </para>
    /// </remarks>
    private static string OrderDigitRuns(string text)
    {
        if (!RtlLetter.IsMatch(text)) return text;
        return DigitRun.Replace(text, m => new string(m.Value.Reverse().ToArray()));
    }

    /// <summary>عرض متن پس از شکل‌دهی، بر حسب واحد بوم.</summary>
    public float Measure(string text, SKPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        paint.Typeface = Typeface;
        return _shaper.Shape(OrderDigitRuns(text), paint).Width;
    }

    /// <summary>ترسیم متن با شکل‌دهی درست فارسی.</summary>
    /// <param name="x">نقطه‌ی مبنا؛ معنایش را <paramref name="anchor"/> تعیین می‌کند.</param>
    /// <param name="y">خط پایه‌ی متن.</param>
    /// <param name="maxWidth">
    /// در صورت تعیین، متن بلندتر کوتاه و با «…» نشان داده می‌شود.
    /// بدون این، مقدار طولانی از کادر بیرون می‌زند و روی بلوک همسایه می‌افتد.
    /// </param>
    public void Draw(SKCanvas canvas, string? text, float x, float y,
                     SKPaint paint, TextAnchor anchor = TextAnchor.Right,
                     float? maxWidth = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        paint.Typeface = Typeface;

        if (maxWidth is { } limit) text = Truncate(text, paint, limit);
        text = OrderDigitRuns(text);

        float width = _shaper.Shape(text, paint).Width;
        float left = anchor switch
        {
            TextAnchor.Right => x - width,
            TextAnchor.Center => x - width / 2,
            _ => x
        };

        canvas.DrawShapedText(_shaper, text, left, y, paint);
    }

    /// <summary>
    /// شکستن متن به سطرهایی که در عرض داده‌شده جا شوند.
    /// </summary>
    /// <remarks>
    /// شکستن روی فاصله انجام می‌شود و عرض هر نامزد با خودِ شکل‌دهنده سنجیده
    /// می‌شود، نه با تخمین از تعداد نویسه — در فارسی عرض حرف‌ها بسیار متفاوت
    /// است و تخمین، سطر را از کادر بیرون می‌اندازد.
    /// </remarks>
    public IReadOnlyList<string> Wrap(string? text, SKPaint paint, float maxWidth)
    {
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0) return [];
        paint.Typeface = Typeface;

        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            if (paragraph.Trim().Length == 0)
            {
                lines.Add("");          // سطر خالی، فاصله‌ی میان بندها
                continue;
            }

            var line = new System.Text.StringBuilder();
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : $"{line} {word}";
                if (_shaper.Shape(candidate, paint).Width <= maxWidth)
                {
                    line.Clear();
                    line.Append(candidate);
                    continue;
                }

                if (line.Length > 0) lines.Add(line.ToString());
                line.Clear();
                line.Append(word);      // واژه‌ی تنهای بلندتر از کادر هم می‌ماند
            }
            if (line.Length > 0) lines.Add(line.ToString());
        }
        return lines;
    }

    /// <summary>
    /// ترسیم متن چندسطری راست‌چین و بازگرداندن خط پایه‌ی پس از آخرین سطر.
    /// </summary>
    public float DrawWrapped(SKCanvas canvas, string? text, float right, float y,
                            float maxWidth, float lineHeight, SKPaint paint)
    {
        foreach (var line in Wrap(text, paint, maxWidth))
        {
            if (line.Length > 0) Draw(canvas, line, right, y, paint);
            y += lineHeight;
        }
        return y;
    }

    /// <summary>کوتاه کردن متن تا در عرض داده‌شده جا شود.</summary>
    private string Truncate(string text, SKPaint paint, float maxWidth)
    {
        if (_shaper.Shape(text, paint).Width <= maxWidth) return text;

        const string ellipsis = "…";
        for (int len = text.Length - 1; len > 0; len--)
        {
            var candidate = text[..len].TrimEnd() + ellipsis;
            if (_shaper.Shape(candidate, paint).Width <= maxWidth) return candidate;
        }
        return ellipsis;
    }

    public void Dispose()
    {
        _shaper.Dispose();
        Typeface.Dispose();
    }
}
