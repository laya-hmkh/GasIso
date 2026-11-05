using System.IO;
using System.Windows.Media.Imaging;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>پیش‌نمایش کوچک تصویرهای جاسازی‌شده، برای پنجره‌های مهر.</summary>
internal static class Thumbnails
{
    public static BitmapImage? Of(EmbeddedImage? image, int width = 192)
    {
        if (image is null || image.IsEmpty) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(image.Data!);
            bmp.DecodePixelWidth = width;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException)
        {
            return null;   // تصویر خراب فقط پیش‌نمایش ندارد؛ هشش همچنان سنجیده می‌شود
        }
    }
}
