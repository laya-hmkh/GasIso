using System.IO;
using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using Serilog;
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
    /// <remarks>
    /// <b>اول در فایل موقت، بعد جابه‌جایی.</b> اگر ترسیم برگه وسط کار خطا بدهد، فایلِ
    /// نیمه‌نوشته‌ای که بعضی نمایشگرها «صفحه‌ی سیاه» نشانش می‌دهند هرگز به جای مقصد
    /// نمی‌رسد؛ کاربر پیام خطا می‌گیرد و دلیلش در گزارش برنامه ثبت می‌شود
    /// (گزارش کارفرما، ۱۴۰۵/۰۸/۱۵).
    /// </remarks>
    public void ExportPdf(string path, GasNetwork network, DrawingSummary summary,
                          ProjectMetadata meta, ContractorInfo contractor,
                          BuildingPlan? plan = null, CapacityTable? capacity = null,
                          IReadOnlyList<ConsumerType>? consumers = null) =>
        WriteSafely(path, "PDF", temp =>
        {
            using var stream = File.Create(temp);
            var metadata = new SKDocumentPdfMetadata
            {
                // عنوان PDF (نوار عنوان نمایشگر PDF) انگلیسی است، مثل نام برنامه (۱۴۰۵/۰۸/۱۸).
                Title = meta.DrawingNumber is null
                    ? "Gas Isometric Drawing"
                    : $"Gas Isometric Drawing — {meta.DrawingNumber}",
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
            renderer.Render(canvas, network, summary, meta, contractor, plan, capacity, consumers);
            document.EndPage();

            // صفحه‌ی دوم: فرم بازرسی، A3 ایستاده (۱۴۰۵/۰۸/۲۵).
            canvas = document.BeginPage(InspectionSheetRenderer.WidthPt, InspectionSheetRenderer.HeightPt);
            renderer.RenderInspection(canvas, meta, summary);
            document.EndPage();
            document.Close();
            stream.Flush();

            // PDF بی‌پایان («%%EOF») یعنی سند بسته نشده — همان فایل خراب.
            if (stream.Length < 1024)
                throw new ExportException($"فایل PDF ناقص ساخته شد ({stream.Length} بایت).");
        });

    /// <summary>
    /// نوشتن در فایل موقت کنار مقصد و جابه‌جایی پس از موفقیت؛ هر خطا پیام قابل نمایش
    /// و ردی در گزارش می‌گیرد.
    /// </summary>
    private static void WriteSafely(string path, string what, Action<string> write)
    {
        string temp = path + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            write(temp);
            File.Move(temp, path, overwrite: true);
            Log.Information("{What} exported to {Path} ({Bytes} bytes)", what, path, new FileInfo(path).Length);
        }
        catch (ExportException ex)
        {
            Log.Error(ex, "{What} export failed: {Path}", what, path);
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "{What} export failed: {Path}", what, path);
            throw new ExportException($"نوشتن فایل {what} ناموفق بود:\n{ex.Message}", ex);
        }
        catch (Exception ex)
        {
            // خطای ترسیم (مثلاً تصویر مهر یا کروکیِ خراب): بی‌آن، برنامه فایل نیمه‌کاره
            // می‌گذاشت و پیام درستی نمی‌داد.
            Log.Error(ex, "{What} render failed: {Path}", what, path);
            throw new ExportException(
                $"ساخت فایل {what} ناموفق بود:\n{ex.GetType().Name}: {ex.Message}\n\n" +
                "لطفاً فایل نقشه (.giso) و گزارش برنامه (%AppData%\\GasISO\\logs) را برای پشتیبانی بفرستید.", ex);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch (IOException) { /* فایل موقت ماند؛ زیانی ندارد */ }
        }
    }

    /// <summary>
    /// خروجی تصویری. چون بیت‌مپ است، تراکم نقطه تعیین‌کننده‌ی کیفیت چاپ است؛
    /// پیش‌فرض ۳۰۰ dpi برای چاپ مناسب است.
    /// </summary>
    /// <remarks>
    /// تصویر یک صفحه بیشتر ندارد، پس صفحه‌ی دوم (فرم بازرسی) در فایل جداگانه‌ای کنار
    /// اولی ذخیره می‌شود: <see cref="SecondPagePath"/>.
    /// </remarks>
    public void ExportImage(string path, GasNetwork network, DrawingSummary summary,
                            ProjectMetadata meta, ContractorInfo contractor,
                            BuildingPlan? plan = null, CapacityTable? capacity = null,
                            int dpi = 300, int quality = 92,
                            IReadOnlyList<ConsumerType>? consumers = null)
    {
        WriteSafely(path, "تصویر", temp => WriteImage(temp, path, dpi, quality,
            SheetLayout.WidthPt, SheetLayout.HeightPt,
            canvas => renderer.Render(canvas, network, summary, meta, contractor, plan, capacity, consumers)));

        string second = SecondPagePath(path);
        WriteSafely(second, "تصویر صفحه‌ی دوم", temp => WriteImage(temp, second, dpi, quality,
            InspectionSheetRenderer.WidthPt, InspectionSheetRenderer.HeightPt,
            canvas => renderer.RenderInspection(canvas, meta, summary)));
    }

    /// <summary>نام فایل صفحه‌ی دوم در خروجی تصویری: «نام-صفحه۲.jpg» کنار اولی.</summary>
    public static string SecondPagePath(string path) =>
        Path.Combine(Path.GetDirectoryName(path) ?? "",
                     Path.GetFileNameWithoutExtension(path) + "-صفحه۲" + Path.GetExtension(path));

    private static void WriteImage(string temp, string path, int dpi, int quality,
                                   float widthPt, float heightPt, Action<SKCanvas> draw)
    {
        float scale = dpi / 72f;
        int width = (int)Math.Round(widthPt * scale);
        int height = (int)Math.Round(heightPt * scale);

        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Scale(scale);
            draw(canvas);
        }

        var format = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
            ? SKEncodedImageFormat.Png
            : SKEncodedImageFormat.Jpeg;

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, quality)
            ?? throw new ExportException("کدگذاری تصویر ناموفق بود.");
        using var stream = File.Create(temp);
        data.SaveTo(stream);
    }
}
