using System.IO;
using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>خطای خروجی‌گیری با پیام قابل نمایش به کاربر.</summary>
public sealed class ExportException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>تولید خروجی PDF و JPG از برگه‌ی A3.</summary>
public sealed class SheetExporter(SheetRenderer renderer)
{
    public const string PdfFilter = "سند PDF (*.pdf)|*.pdf";
    public const string JpgFilter = "تصویر JPEG (*.jpg)|*.jpg|تصویر PNG (*.png)|*.png";

    /// <summary>
    /// خروجی PDF <b>برداری</b> — متن و خطوط به‌صورت بردار ذخیره می‌شوند،
    /// پس در هر بزرگ‌نمایی و در چاپ A3 کاملاً تیز می‌مانند.
    /// </summary>
    public void ExportPdf(string path, GasNetwork network, DrawingSummary summary,
                          ProjectMetadata meta, ContractorInfo contractor,
                          BuildingPlan? plan = null, CapacityTable? capacity = null)
    {
        try
        {
            using var stream = File.Create(path);
            var metadata = new SKDocumentPdfMetadata
            {
                Title = meta.DrawingNumber is null
                    ? "نقشه ایزومتریک گاز"
                    : $"نقشه ایزومتریک گاز — {meta.DrawingNumber}",
                Author = contractor.CompanyName ?? "",
                Creator = "GasISO",
                Creation = DateTime.Now,

                // تله: پیش‌فرض *مستندشده* ۱۰۱ (بدون اتلاف) است، ولی آن مقدار روی
                // SKDocumentPdfMetadata.Default نشسته؛ ساختن نمونه‌ی تازه با
                // مقداردهی شیء، این فیلد را صفر می‌گذارد و آن‌وقت هر تصویر برگه
                // با JPEG کیفیت صفر جاسازی می‌شود — مهر و امضا و کروکی همه لهیده.
                EncodingQuality = 101
            };

            using var document = SKDocument.CreatePdf(stream, metadata)
                ?? throw new ExportException("ساخت سند PDF ممکن نشد.");

            var canvas = document.BeginPage(SheetLayout.WidthPt, SheetLayout.HeightPt);
            renderer.Render(canvas, network, summary, meta, contractor, plan, capacity);
            document.EndPage();
            document.Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ExportException($"نوشتن فایل PDF ناموفق بود:\n{ex.Message}", ex);
        }
    }

    /// <summary>
    /// خروجی تصویری. چون بیت‌مپ است، تراکم نقطه تعیین‌کننده‌ی کیفیت چاپ است؛
    /// پیش‌فرض ۳۰۰ dpi برای چاپ مناسب است.
    /// </summary>
    public void ExportImage(string path, GasNetwork network, DrawingSummary summary,
                            ProjectMetadata meta, ContractorInfo contractor,
                            BuildingPlan? plan = null, CapacityTable? capacity = null,
                            int dpi = 300, int quality = 92)
    {
        try
        {
            float scale = dpi / 72f;
            int width = (int)Math.Round(SheetLayout.WidthPt * scale);
            int height = (int)Math.Round(SheetLayout.HeightPt * scale);

            using var bitmap = new SKBitmap(width, height);
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Scale(scale);
                renderer.Render(canvas, network, summary, meta, contractor, plan, capacity);
            }

            var format = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
                ? SKEncodedImageFormat.Png
                : SKEncodedImageFormat.Jpeg;

            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, quality)
                ?? throw new ExportException("کدگذاری تصویر ناموفق بود.");
            using var stream = File.Create(path);
            data.SaveTo(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ExportException($"نوشتن فایل تصویر ناموفق بود:\n{ex.Message}", ex);
        }
    }
}
