using GasISO.Domain.Geometry;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// ریاضی نقشه با مقادیر شناخته‌شده سنجیده می‌شود، نه با خودِ پیاده‌سازی.
/// اگر این‌ها بلغزند، پین روی نقشه جای اشتباه می‌افتد و مختصات نقشه‌ی گاز غلط
/// درمی‌آید — خطایی که با چشم دیده نمی‌شود.
/// </summary>
public class WebMercatorTests
{
    /// <summary>در زوم ۰ کل جهان یک کاشی است و مبدأ دقیقاً وسط آن می‌افتد.</summary>
    [Fact]
    public void OriginIsCentreOfTheWorldTile()
    {
        var (x, y) = WebMercator.ToPixel(0, 0, 0);

        Assert.Equal(128, x, 6);
        Assert.Equal(128, y, 6);
    }

    /// <summary>میدان آزادی تهران، مقدار مرجع طرح XYZ در زوم ۱۶.</summary>
    [Fact]
    public void KnownPoint_LandsInExpectedTile()
    {
        var tile = WebMercator.TileAt(35.6997, 51.3380, 16);

        Assert.Equal(16, tile.Zoom);
        Assert.Equal(42113, tile.X);
        Assert.Equal(25802, tile.Y);
    }

    [Theory]
    [InlineData(35.7001, 51.3378, 16)]
    [InlineData(-33.8688, 151.2093, 12)]
    [InlineData(0, 0, 3)]
    [InlineData(60.0, -120.0, 8)]
    public void PixelRoundTrip_ReturnsTheSamePoint(double lat, double lon, int zoom)
    {
        var (x, y) = WebMercator.ToPixel(lat, lon, zoom);
        var (backLat, backLon) = WebMercator.ToLatLon(x, y, zoom);

        Assert.Equal(lat, backLat, 6);
        Assert.Equal(lon, backLon, 6);
    }

    /// <summary>هر پله‌ی زوم، دستگاه پیکسلی را دقیقاً دو برابر می‌کند.</summary>
    [Fact]
    public void EachZoomLevelDoublesThePixelSpace()
    {
        var a = WebMercator.ToPixel(35.7001, 51.3378, 10);
        var b = WebMercator.ToPixel(35.7001, 51.3378, 11);

        Assert.Equal(a.X * 2, b.X, 6);
        Assert.Equal(a.Y * 2, b.Y, 6);
    }

    /// <summary>بیرون بازه‌ی مرکاتور، تصویر به بی‌نهایت می‌رود؛ باید مهار شود.</summary>
    [Fact]
    public void ExtremeLatitudesAreClamped()
    {
        var north = WebMercator.ToPixel(89.9, 0, 5);
        var atLimit = WebMercator.ToPixel(WebMercator.MaxLatitude, 0, 5);

        Assert.Equal(atLimit.Y, north.Y, 6);
        Assert.True(double.IsFinite(north.Y));
    }

    [Fact]
    public void TileIndexNeverLeavesTheGrid()
    {
        var tile = WebMercator.TileAt(89.9, 179.999, 4);

        Assert.True(WebMercator.IsValid(tile));
        Assert.InRange(tile.X, 0, WebMercator.TileCount(4) - 1);
        Assert.InRange(tile.Y, 0, WebMercator.TileCount(4) - 1);
    }

    [Fact]
    public void RejectsTilesOutsideTheirZoom()
    {
        Assert.False(WebMercator.IsValid(new TileId(2, 4, 0)));
        Assert.False(WebMercator.IsValid(new TileId(2, 0, -1)));
        Assert.False(WebMercator.IsValid(new TileId(25, 0, 0)));
        Assert.True(WebMercator.IsValid(new TileId(2, 3, 3)));
    }
}
