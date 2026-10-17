using GasISO.Domain.Geometry;
using SkiaSharp;

namespace GasISO.App.Maps;

/// <summary>
/// رندر نقشه‌ی کاشی‌ای روی بوم SkiaSharp، به‌همراه پین و نام‌گذاری اثر.
/// </summary>
/// <remarks>
/// همان استک ترسیم برنامه استفاده شده تا رابط یکدست بماند و WebView2 به
/// نصب‌کننده تحمیل نشود.
/// </remarks>
public sealed class MapView(TileCache tiles)
{
    /// <summary>محدوده‌ی زوم — بیش از این OSM کاشی ندارد.</summary>
    public const int MinZoom = 3;
    public const int MaxZoom = 19;

    public int Zoom { get; set; } = 16;

    /// <summary>مرکز نما — پیش‌فرضش از لایه‌ی دامنه می‌آید، نه عددِ درجا.</summary>
    public double CenterLatitude { get; set; } = Domain.Model.SiteLocation.DefaultLatitude;
    public double CenterLongitude { get; set; } = Domain.Model.SiteLocation.DefaultLongitude;

    /// <summary>نقطه‌ی انتخاب‌شده؛ <c>null</c> یعنی هنوز پینی گذاشته نشده.</summary>
    public double? PinLatitude { get; set; }
    public double? PinLongitude { get; set; }

    private static readonly SKColor Backdrop = new(0xE8, 0xE4, 0xDD);

    /// <summary>مختصات جغرافیایی نقطه‌ای از صفحه.</summary>
    public (double Latitude, double Longitude) ToLatLon(SKPoint screen, SKSize viewport)
    {
        var (cx, cy) = WebMercator.ToPixel(CenterLatitude, CenterLongitude, Zoom);
        return WebMercator.ToLatLon(
            cx + (screen.X - viewport.Width / 2),
            cy + (screen.Y - viewport.Height / 2),
            Zoom);
    }

    /// <summary>موقعیت یک نقطه‌ی جغرافیایی روی صفحه.</summary>
    public SKPoint ToScreen(double latitude, double longitude, SKSize viewport)
    {
        var (cx, cy) = WebMercator.ToPixel(CenterLatitude, CenterLongitude, Zoom);
        var (px, py) = WebMercator.ToPixel(latitude, longitude, Zoom);
        return new SKPoint(
            (float)(px - cx) + viewport.Width / 2,
            (float)(py - cy) + viewport.Height / 2);
    }

    /// <summary>جابه‌جایی نما بر حسب پیکسل صفحه.</summary>
    public void PanBy(float dx, float dy, SKSize viewport)
    {
        var (cx, cy) = WebMercator.ToPixel(CenterLatitude, CenterLongitude, Zoom);
        var (lat, lon) = WebMercator.ToLatLon(cx - dx, cy - dy, Zoom);
        CenterLatitude = lat;
        CenterLongitude = lon;
    }

    /// <summary>زوم حول یک نقطه‌ی صفحه، تا همان نقطه زیر نشانگر ثابت بماند.</summary>
    public void ZoomAt(SKPoint anchor, int delta, SKSize viewport)
    {
        int target = Math.Clamp(Zoom + delta, MinZoom, MaxZoom);
        if (target == Zoom) return;

        var (lat, lon) = ToLatLon(anchor, viewport);
        Zoom = target;

        // مرکز را چنان جابه‌جا می‌کنیم که نقطه‌ی زیر نشانگر سر جایش بماند.
        var after = ToScreen(lat, lon, viewport);
        PanBy(anchor.X - after.X, anchor.Y - after.Y, viewport);
    }

    /// <summary>
    /// عکس PNG از نمای جاری، برای درج به‌عنوان «کروکی محل» در برگه.
    /// </summary>
    /// <remarks>
    /// نام‌گذاری اثر داخل خود تصویر پخته می‌شود، چون همان تصویر در PDF بازنشر
    /// می‌شود و مجوز OSM آن را الزامی کرده — نه به این دلیل که روی صفحه دیده شده.
    /// </remarks>
    /// <param name="format">
    /// قالب کدگذاری. کاشی نقشه تصویر عکس‌گونه است و با JPEG چند برابر کوچک‌تر
    /// در می‌آید؛ شفافیت هم لازم ندارد.
    /// </param>
    public byte[]? Snapshot(int width, int height,
                            SKEncodedImageFormat format = SKEncodedImageFormat.Png,
                            int quality = 90)
    {
        if (width <= 0 || height <= 0) return null;

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        if (surface is null) return null;

        Render(surface.Canvas, new SKSize(width, height));
        surface.Canvas.Flush();

        using var image = surface.Snapshot();
        using var data = image.Encode(format, quality);
        return data?.ToArray();
    }

    public void Render(SKCanvas canvas, SKSize viewport)
    {
        canvas.Clear(Backdrop);
        DrawTiles(canvas, viewport);
        DrawPin(canvas, viewport);
        DrawAttribution(canvas, viewport);
    }

    private void DrawTiles(SKCanvas canvas, SKSize viewport)
    {
        var (cx, cy) = WebMercator.ToPixel(CenterLatitude, CenterLongitude, Zoom);
        double left = cx - viewport.Width / 2;
        double top = cy - viewport.Height / 2;

        int firstX = (int)Math.Floor(left / WebMercator.TileSize);
        int firstY = (int)Math.Floor(top / WebMercator.TileSize);
        int countX = (int)Math.Ceiling(viewport.Width / WebMercator.TileSize) + 1;
        int countY = (int)Math.Ceiling(viewport.Height / WebMercator.TileSize) + 1;

        using var paint = new SKPaint { IsAntialias = false, FilterQuality = SKFilterQuality.Medium };

        // فقط کاشی‌های همین نما — هیچ کاشی بیرون صفحه گرفته نمی‌شود.
        for (int ty = firstY; ty < firstY + countY; ty++)
        {
            for (int tx = firstX; tx < firstX + countX; tx++)
            {
                var image = tiles.Get(new TileId(Zoom, tx, ty));
                if (image is null) continue;

                float sx = (float)(tx * WebMercator.TileSize - left);
                float sy = (float)(ty * WebMercator.TileSize - top);
                canvas.DrawImage(image, new SKRect(
                    sx, sy, sx + WebMercator.TileSize, sy + WebMercator.TileSize), paint);
            }
        }
    }

    /// <summary>پین به‌شکل قطره، با نوکش دقیقاً روی نقطه.</summary>
    private void DrawPin(SKCanvas canvas, SKSize viewport)
    {
        if (PinLatitude is not { } lat || PinLongitude is not { } lon) return;

        var p = ToScreen(lat, lon, viewport);

        using var shadow = new SKPaint
        { Color = new SKColor(0, 0, 0, 0x33), IsAntialias = true, Style = SKPaintStyle.Fill };
        canvas.DrawOval(p.X, p.Y, 6f, 2.5f, shadow);

        using var body = new SKPaint
        { Color = new SKColor(0xD3, 0x2F, 0x2F), IsAntialias = true, Style = SKPaintStyle.Fill };
        using var edge = new SKPaint
        {
            Color = SKColors.White, IsAntialias = true,
            Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f
        };

        using var path = new SKPath();
        path.MoveTo(p.X, p.Y);
        path.LineTo(p.X - 7f, p.Y - 15f);
        path.LineTo(p.X + 7f, p.Y - 15f);
        path.Close();
        canvas.DrawPath(path, body);

        canvas.DrawCircle(p.X, p.Y - 20f, 8f, body);
        canvas.DrawCircle(p.X, p.Y - 20f, 8f, edge);
        canvas.DrawCircle(p.X, p.Y - 20f, 3f, edge);
    }

    /// <summary>
    /// نام‌گذاری اثر — الزام مجوز OSM، نه تزئین.
    /// </summary>
    /// <remarks>
    /// سیاست رسمی می‌گوید نباید زیر عناصر رابط پنهان شود یا پشت کلید خاموش برود،
    /// پس همیشه و روی زمینه‌ی خوانا کشیده می‌شود.
    /// </remarks>
    private static void DrawAttribution(SKCanvas canvas, SKSize viewport)
    {
        const string text = "© OpenStreetMap contributors";

        using var label = new SKPaint
        {
            Color = new SKColor(0x22, 0x22, 0x22),
            TextSize = 11,
            IsAntialias = true
        };
        float width = label.MeasureText(text);

        using var plate = new SKPaint
        { Color = new SKColor(0xFF, 0xFF, 0xFF, 0xCC), Style = SKPaintStyle.Fill };

        var box = new SKRect(
            viewport.Width - width - 10f, viewport.Height - 18f,
            viewport.Width, viewport.Height);
        canvas.DrawRect(box, plate);
        canvas.DrawText(text, box.Left + 4f, viewport.Height - 5f, label);
    }
}
