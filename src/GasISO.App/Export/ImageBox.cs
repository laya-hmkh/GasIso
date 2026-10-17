using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>ترسیم یک کادر تصویر روی برگه — با عنوان، و خالی‌ماندن در صورت نبود تصویر.</summary>
public sealed class ImageBox(PersianText text)
{
    private static readonly SKColor Frame = new(0x99, 0x99, 0x99);
    private static readonly SKColor Caption = new(0x77, 0x77, 0x77);

    /// <summary>
    /// کادر را می‌کشد و در صورت وجود، تصویر را با حفظ نسبت ابعاد داخلش جا می‌دهد.
    /// نبودِ تصویر خطا نیست: کادر خالی می‌ماند تا کاربر بتواند دستی مهر بزند.
    /// </summary>
    public void Draw(SKCanvas canvas, SKRect box, EmbeddedImage? image, string? caption,
                     float captionSize = 6.2f)
    {
        using var frame = new SKPaint
        {
            Color = Frame,
            StrokeWidth = 0.5f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };
        canvas.DrawRect(box, frame);

        float top = box.Top;
        if (!string.IsNullOrEmpty(caption))
        {
            using var captionPaint = new SKPaint
            { Color = Caption, TextSize = captionSize, IsAntialias = true };
            text.Draw(canvas, caption, box.MidX, box.Top + captionSize + 2f,
                      captionPaint, TextAnchor.Center, box.Width - 4f);
            top += captionSize + 5f;
        }

        using var picture = ImageLoader.Decode(image);
        if (picture is null) return;

        var inner = new SKRect(box.Left + 2f, top, box.Right - 2f, box.Bottom - 2f);
        if (inner.Width <= 1 || inner.Height <= 1) return;

        canvas.Save();
        canvas.ClipRect(box);
        canvas.DrawImage(picture, Fit(picture, inner));
        canvas.Restore();
    }

    /// <summary>بزرگ‌ترین مستطیل هم‌نسبت با تصویر که در <paramref name="area"/> جا شود.</summary>
    private static SKRect Fit(SKImage image, SKRect area)
    {
        float scale = Math.Min(area.Width / image.Width, area.Height / image.Height);
        float w = image.Width * scale, h = image.Height * scale;
        float x = area.MidX - w / 2, y = area.MidY - h / 2;
        return new SKRect(x, y, x + w, y + h);
    }
}
