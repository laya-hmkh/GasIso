using System.IO;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// خواندن یک فایل تصویری از دیسک و آماده‌سازی آن برای جاسازی در فایل نقشه.
/// </summary>
/// <remarks>
/// تصاویر پیش از جاسازی کوچک می‌شوند. عکس گوشی امروزی چند مگابایت است و بدون
/// کوچک‌سازی، چند تصویر کافی است تا فایل نقشه غیرقابل جابه‌جایی شود — در حالی که
/// روی برگه‌ی A3 هیچ‌کدام بزرگ‌تر از چند سانتی‌متر چاپ نمی‌شوند.
/// </remarks>
public static class ImageLoader
{
    /// <summary>بیشترین بُعد پس از کوچک‌سازی، بر حسب پیکسل.</summary>
    public const int MaxDimension = 1400;

    public const int JpegQuality = 85;

    public const string DialogFilter =
        "تصویر (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|همه‌ی فایل‌ها (*.*)|*.*";

    /// <summary>
    /// بارگذاری و کوچک‌سازی. در صورت خطا null برمی‌گرداند و پیام را در
    /// <paramref name="error"/> می‌گذارد.
    /// </summary>
    public static EmbeddedImage? Load(string path, out string? error)
    {
        error = null;
        try
        {
            using var source = SKBitmap.Decode(path);
            if (source is null)
            {
                error = "این فایل یک تصویر معتبر نیست.";
                return null;
            }

            using var scaled = Downscale(source);
            bool keepAlpha = Path.GetExtension(path)
                .Equals(".png", StringComparison.OrdinalIgnoreCase);

            using var image = SKImage.FromBitmap(scaled);
            using var data = image.Encode(
                keepAlpha ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg,
                JpegQuality);

            if (data is null)
            {
                error = "کدگذاری تصویر ناموفق بود.";
                return null;
            }

            var bytes = data.ToArray();
            if (bytes.Length > EmbeddedImage.MaxBytes)
            {
                error = $"تصویر حتی پس از کوچک‌سازی بزرگ‌تر از "
                      + $"{EmbeddedImage.MaxBytes / (1024 * 1024)} مگابایت است.";
                return null;
            }

            return EmbeddedImage.FromBytes(bytes, Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"خواندن فایل ناموفق بود:\n{ex.Message}";
            return null;
        }
    }

    /// <summary>کوچک‌سازی با حفظ نسبت ابعاد؛ تصویر کوچک‌تر از حد، دست‌نخورده می‌ماند.</summary>
    private static SKBitmap Downscale(SKBitmap source)
    {
        int longest = Math.Max(source.Width, source.Height);
        if (longest <= MaxDimension) return source.Copy();

        double factor = (double)MaxDimension / longest;
        int w = Math.Max(1, (int)Math.Round(source.Width * factor));
        int h = Math.Max(1, (int)Math.Round(source.Height * factor));

        return source.Resize(new SKImageInfo(w, h), SKFilterQuality.High) ?? source.Copy();
    }

    /// <summary>رمزگشایی تصویر جاسازی‌شده برای ترسیم. در صورت خرابی داده، null.</summary>
    public static SKImage? Decode(EmbeddedImage? image)
    {
        if (image is null || image.IsEmpty) return null;
        try
        {
            return SKImage.FromEncodedData(image.Data);
        }
        catch (Exception)
        {
            // تصویر خراب نباید جلوی ترسیم کل برگه را بگیرد.
            return null;
        }
    }
}
