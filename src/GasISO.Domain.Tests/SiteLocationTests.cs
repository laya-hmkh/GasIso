using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// استخراج مختصات از لینک باید برای هر سه سرویسی که کاربر ایرانی عملاً دارد
/// کار کند. عدد غلط بدتر از نبود عدد است، پس ورودی ناشناخته باید رد شود.
/// </summary>
public class SiteLocationTests
{
    [Theory]
    // نشان — مختصات در مسیر پس از @
    [InlineData("https://neshan.org/maps/@35.700100,51.337800,16.1z,0.0p")]
    // بلد — مختصات در پارامترهای نام‌دار
    [InlineData("https://balad.ir/location?latitude=35.700100&longitude=51.337800&zoom=17")]
    // گوگل‌مپ — شکل q=
    [InlineData("https://www.google.com/maps?q=35.700100,51.337800")]
    // گوگل‌مپ — شکل /@ به‌همراه زوم
    [InlineData("https://www.google.com/maps/@35.700100,51.337800,17z")]
    // جفت عدد خام که کاربر دستی می‌نویسد
    [InlineData("35.700100, 51.337800")]
    public void ParsesCoordinates_FromEveryKnownForm(string input)
    {
        var loc = SiteLocation.TryParse(input);

        Assert.NotNull(loc);
        Assert.Equal(35.7001, loc!.Latitude!.Value, 4);
        Assert.Equal(51.3378, loc.Longitude!.Value, 4);
    }

    /// <summary>ارقام فارسی از صفحه‌کلید فارسی هم باید خوانده شوند.</summary>
    [Fact]
    public void ParsesPersianDigits()
    {
        var loc = SiteLocation.TryParse("۳۵٫۷۰۰۱۰۰, ۵۱٫۳۳۷۸۰۰");

        Assert.NotNull(loc);
        Assert.Equal(35.7001, loc!.Latitude!.Value, 4);
        Assert.Equal(51.3378, loc.Longitude!.Value, 4);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("سلام")]
    // لینک کوتاه‌شده مختصات ندارد — باید رد شود نه اینکه عددی حدس زده شود.
    [InlineData("https://maps.app.goo.gl/abc123XYZ")]
    // بیرون بازه‌ی معتبر مختصات
    [InlineData("95.123456, 51.337800")]
    [InlineData("35.700100, 251.337800")]
    public void RejectsWhatItCannotRead(string? input)
    {
        Assert.Null(SiteLocation.TryParse(input));
    }

    [Fact]
    public void BuildsOpenUrl_ForEachProvider()
    {
        var loc = SiteLocation.TryParse("35.700100, 51.337800")!;

        Assert.Contains("nshn.ir", loc.UrlFor(MapProvider.Neshan));
        Assert.Contains("balad.ir", loc.UrlFor(MapProvider.Balad));
        Assert.Contains("google.com", loc.UrlFor(MapProvider.GoogleMaps));

        // عدد باید با ممیز لاتین برود، وگرنه در ویندوز فارسی لینک خراب می‌شود.
        Assert.All(
            new[] { MapProvider.Neshan, MapProvider.Balad, MapProvider.GoogleMaps },
            p => Assert.Contains("35.700100", loc.UrlFor(p)));
    }

    /// <summary>
    /// شکل دقیق لینک نشان قفل می‌شود.
    /// </summary>
    /// <remarks>
    /// کاربران گزارش کردند اسکن کد QR به محل درست نمی‌رساند. علتش این بود که
    /// لینک قبلی <c>neshan.org/maps/@{lat},{lng},18z</c> بود — مسیر داخلی
    /// اپلیکیشن وب نشان، نه نشانی اشتراک؛ پین نمی‌گذاشت و اپ موبایل هم آن را
    /// نمی‌گرفت. این تست هست که کسی ندانسته به آن شکل برنگردد.
    /// </remarks>
    [Fact]
    public void NeshanUrl_IsTheOfficialShareLink()
    {
        var loc = SiteLocation.TryParse("35.700100, 51.337800")!;

        Assert.Equal("https://nshn.ir/?lat=35.700100&lng=51.337800",
                     loc.UrlFor(MapProvider.Neshan));
    }

    /// <summary>محتوای کد QR باید همان مختصات ثبت‌شده در برنامه باشد.</summary>
    [Fact]
    public void QrPayload_CarriesTheExactCoordinates()
    {
        var loc = SiteLocation.TryParse("35.700100, 51.337800")!;

        var payload = loc.QrPayload();

        Assert.Equal(loc.UrlFor(MapProvider.Neshan), payload);
        Assert.Contains("lat=35.700100", payload);
        Assert.Contains("lng=51.337800", payload);
    }

    /// <summary>
    /// لینکی که خودمان می‌سازیم باید دوباره خوانده شود.
    /// </summary>
    /// <remarks>
    /// همین لینک در <c>SourceUrl</c> فایل <c>.giso</c> ذخیره می‌شود و دیالوگ
    /// انتخاب نقشه هم آن را برمی‌گرداند؛ اگر <c>TryParse</c> نتواند بخواندش،
    /// موقعیت ملک در بازکردن دوباره‌ی فایل گم می‌شود.
    /// </remarks>
    [Theory]
    [InlineData(MapProvider.Neshan)]
    [InlineData(MapProvider.Balad)]
    [InlineData(MapProvider.GoogleMaps)]
    public void OwnUrls_ParseBackToTheSamePoint(MapProvider provider)
    {
        var original = SiteLocation.TryParse("35.700100, 51.337800")!;

        var again = SiteLocation.TryParse(original.UrlFor(provider));

        Assert.NotNull(again);
        Assert.Equal(original.Latitude!.Value, again!.Latitude!.Value, 6);
        Assert.Equal(original.Longitude!.Value, again.Longitude!.Value, 6);
    }

    [Fact]
    public void EmptyLocation_HasNoValueAndNoUrl()
    {
        var loc = new SiteLocation();

        Assert.False(loc.HasValue);
        Assert.Equal("", loc.Format());
        Assert.Null(loc.UrlFor(MapProvider.Neshan));
        Assert.Null(loc.QrPayload());
    }

    /// <summary>لینک اصلی نگه داشته می‌شود تا منشأ عدد بعداً قابل ردیابی باشد.</summary>
    [Fact]
    public void KeepsSourceUrl()
    {
        const string url = "https://neshan.org/maps/@35.700100,51.337800,16z";
        Assert.Equal(url, SiteLocation.TryParse(url)!.SourceUrl);
    }

    // ==================== مرکز پیش‌فرض نقشه ====================

    /// <summary>
    /// نقشه باید روی کرمانشاه باز شود، نه تهران.
    /// </summary>
    /// <remarks>
    /// کاربران این برنامه در کرمانشاه کار می‌کنند. باز شدن روی تهران یعنی هر
    /// بار صدها کیلومتر پن و زوم تا رسیدن به محله‌ی ملک — و چون کاشی‌های میان
    /// راه هم از OSM گرفته می‌شوند، آن پیمایش بی‌فایده مصرف شبکه هم دارد.
    /// </remarks>
    [Fact]
    public void DefaultMapCentre_IsKermanshah()
    {
        // کرمانشاه حدود ۳۴٫۳۲ شمالی و ۴۷٫۰۷ شرقی است.
        Assert.InRange(SiteLocation.DefaultLatitude, 34.2, 34.45);
        Assert.InRange(SiteLocation.DefaultLongitude, 46.95, 47.2);
    }

    /// <summary>
    /// مرکز پیش‌فرض باید خودش یک مختصات معتبر باشد و از همان مسیرِ
    /// اعتبارسنجی رد شود که مختصات کاربر رد می‌شود.
    /// </summary>
    [Fact]
    public void DefaultMapCentre_IsAValidCoordinate()
    {
        var parsed = SiteLocation.TryParse(
            $"{SiteLocation.DefaultLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}, " +
            $"{SiteLocation.DefaultLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

        Assert.NotNull(parsed);
        Assert.True(parsed!.HasValue);
        Assert.Equal(SiteLocation.DefaultLatitude, parsed.Latitude!.Value, 6);
        Assert.Equal(SiteLocation.DefaultLongitude, parsed.Longitude!.Value, 6);
    }
}
