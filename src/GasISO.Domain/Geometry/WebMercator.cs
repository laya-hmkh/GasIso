namespace GasISO.Domain.Geometry;

/// <summary>یک کاشی نقشه در طرح استاندارد XYZ.</summary>
public readonly record struct TileId(int Zoom, int X, int Y)
{
    public override string ToString() => $"{Zoom}/{X}/{Y}";
}

/// <summary>
/// تبدیل بین مختصات جغرافیایی و دستگاه پیکسلی «وب‌مرکاتور» — همان طرحی که
/// همه‌ی نقشه‌های کاشی‌ای (OSM، نشان، بلد، گوگل) از آن استفاده می‌کنند.
/// </summary>
/// <remarks>
/// اینجا در لایه‌ی دامنه است چون ریاضی خالص است و هیچ وابستگی به رابط کاربری
/// ندارد؛ همین باعث می‌شود بشود بدون اجرای برنامه درستی‌اش را سنجید.
/// </remarks>
public static class WebMercator
{
    /// <summary>اندازه‌ی هر کاشی به پیکسل — استاندارد جهانی ۲۵۶ است.</summary>
    public const int TileSize = 256;

    /// <summary>
    /// بیشترین عرض جغرافیایی که در وب‌مرکاتور قابل نمایش است.
    /// فراتر از آن، تصویر به بی‌نهایت کشیده می‌شود.
    /// </summary>
    public const double MaxLatitude = 85.05112878;

    /// <summary>موقعیت پیکسلی جهانی یک نقطه در زوم داده‌شده.</summary>
    public static (double X, double Y) ToPixel(double latitude, double longitude, int zoom)
    {
        double lat = Math.Clamp(latitude, -MaxLatitude, MaxLatitude);
        double lon = WrapLongitude(longitude);

        double scale = TileSize * Math.Pow(2, zoom);
        double x = (lon + 180.0) / 360.0 * scale;

        double sin = Math.Sin(lat * Math.PI / 180.0);
        double y = (0.5 - Math.Log((1 + sin) / (1 - sin)) / (4 * Math.PI)) * scale;

        return (x, y);
    }

    /// <summary>عکس <see cref="ToPixel"/>.</summary>
    public static (double Latitude, double Longitude) ToLatLon(double x, double y, int zoom)
    {
        double scale = TileSize * Math.Pow(2, zoom);

        double lon = x / scale * 360.0 - 180.0;
        double n = Math.PI * (1 - 2 * y / scale);
        double lat = Math.Atan(Math.Sinh(n)) * 180.0 / Math.PI;

        return (lat, WrapLongitude(lon));
    }

    /// <summary>کاشی‌ای که این نقطه در آن می‌افتد.</summary>
    public static TileId TileAt(double latitude, double longitude, int zoom)
    {
        var (x, y) = ToPixel(latitude, longitude, zoom);
        int max = (1 << zoom) - 1;
        return new TileId(
            zoom,
            Math.Clamp((int)Math.Floor(x / TileSize), 0, max),
            Math.Clamp((int)Math.Floor(y / TileSize), 0, max));
    }

    /// <summary>تعداد کاشی‌ها در هر ضلع، در زوم داده‌شده.</summary>
    public static int TileCount(int zoom) => 1 << zoom;

    /// <summary>آیا این کاشی در محدوده‌ی معتبر زوم خودش است؟</summary>
    public static bool IsValid(TileId tile)
    {
        if (tile.Zoom is < 0 or > 19) return false;
        int count = TileCount(tile.Zoom);
        return tile.X >= 0 && tile.X < count && tile.Y >= 0 && tile.Y < count;
    }

    /// <summary>طول جغرافیایی به بازه‌ی [-۱۸۰، ۱۸۰) برگردانده می‌شود.</summary>
    private static double WrapLongitude(double longitude)
    {
        double lon = (longitude + 180.0) % 360.0;
        if (lon < 0) lon += 360.0;
        return lon - 180.0;
    }
}
