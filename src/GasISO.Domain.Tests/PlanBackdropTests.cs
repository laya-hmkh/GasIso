using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// جای‌گذاری تصویر پلان زیر بوم ویرایشگر، برای روگرفت.
/// </summary>
/// <remarks>
/// <b>چرا ذخیره‌شدنش تست دارد:</b> اگر جای‌گذاری در فایل نماند، دفعه‌ی بعد که
/// ویرایشگر باز شود تصویر به حالت پیش‌فرض برمی‌گردد و دیگر با دیوارهای
/// کشیده‌شده جور در نمی‌آید — یعنی ادامه‌ی کار روی یک نقشه‌ی نیمه‌تمام ناممکن
/// می‌شود.
/// </remarks>
public class PlanBackdropTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-backdrop-{Guid.NewGuid():N}");

    public PlanBackdropTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    // ==================== پیش‌فرض‌ها ====================

    [Fact]
    public void NewBackdrop_IsVisibleAndUsable()
    {
        var backdrop = new PlanBackdrop();

        Assert.True(backdrop.Visible);
        Assert.True(backdrop.IsUsable);
        Assert.Equal(0, backdrop.CenterXCm);
        Assert.Equal(0, backdrop.CenterYCm);
    }

    /// <summary>
    /// تصویر با بیشترین اندازه‌ی مجاز <c>ImageLoader</c> باید در پیش‌فرض،
    /// اندازه‌ی یک ساختمان معقول در بیاید نه یک نقطه یا یک قاره.
    /// </summary>
    [Fact]
    public void DefaultScale_MakesAFullSizeImageABuildingSizedThing()
    {
        double widthM = new PlanBackdrop().WidthM(1400);

        Assert.InRange(widthM, 5, 40);
    }

    // ==================== تعیین عرض ====================

    [Fact]
    public void SettingWidth_ChangesTheScale()
    {
        var backdrop = new PlanBackdrop();

        Assert.True(backdrop.TrySetWidthM(20, 1000));

        Assert.Equal(2.0, backdrop.CmPerPixel, 6);
        Assert.Equal(20, backdrop.WidthM(1000), 6);
    }

    /// <summary>
    /// ورودی نامتناهی باید رد شود و مقیاس قبلی دست‌نخورده بماند.
    /// </summary>
    /// <remarks>
    /// همان نگهبانی که در <c>ParseLength</c> و <c>SiteLocation.Build</c> هست:
    /// <c>double.TryParse</c> نام «NaN» را می‌پذیرد، و مقدار NaN در فایل نقشه
    /// هنگام ذخیره <c>System.Text.Json</c> را می‌شکند و کرش دوره‌ای می‌سازد.
    /// </remarks>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0)]
    [InlineData(-5)]
    public void InvalidWidth_IsRejectedAndLeavesTheScaleAlone(double widthM)
    {
        var backdrop = new PlanBackdrop { CmPerPixel = 1.5 };

        Assert.False(backdrop.TrySetWidthM(widthM, 1000));
        Assert.Equal(1.5, backdrop.CmPerPixel);
    }

    [Fact]
    public void WidthOutsideTheAllowedScaleRange_IsRejected()
    {
        var backdrop = new PlanBackdrop { CmPerPixel = 1.0 };

        // ۰٫۰۰۱ متر روی ۱۰۰۰ پیکسل یعنی مقیاسی زیر کمینه
        Assert.False(backdrop.TrySetWidthM(0.001, 1000));
        // ۵۰ کیلومتر یعنی مقیاسی بالای بیشینه
        Assert.False(backdrop.TrySetWidthM(50_000, 1000));

        Assert.Equal(1.0, backdrop.CmPerPixel);
    }

    [Fact]
    public void ZeroPixelImage_IsRejectedInsteadOfDividingByZero()
    {
        var backdrop = new PlanBackdrop();
        Assert.False(backdrop.TrySetWidthM(10, 0));
        Assert.True(backdrop.IsUsable);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(0)]
    [InlineData(PlanBackdrop.MaxCmPerPixel * 2)]
    public void BrokenScale_ReportsItselfAsUnusable(double cmPerPixel)
    {
        Assert.False(new PlanBackdrop { CmPerPixel = cmPerPixel }.IsUsable);
    }

    [Fact]
    public void NonFiniteCentre_ReportsItselfAsUnusable()
    {
        Assert.False(new PlanBackdrop { CenterXCm = double.NaN }.IsUsable);
        Assert.False(new PlanBackdrop { CenterYCm = double.PositiveInfinity }.IsUsable);
    }

    // ==================== کپی ====================

    /// <summary>
    /// ویرایشگر روی کپی کار می‌کند تا «انصراف» جابه‌جایی تصویر را هم برگرداند.
    /// </summary>
    [Fact]
    public void Clone_IsIndependentOfTheOriginal()
    {
        var original = new PlanBackdrop
        { CmPerPixel = 2, CenterXCm = 100, CenterYCm = -50, Visible = false, Opacity = 0.3 };

        var copy = original.Clone();
        copy.CmPerPixel = 9;
        copy.CenterXCm = 0;
        copy.Visible = true;

        Assert.Equal(2, original.CmPerPixel);
        Assert.Equal(100, original.CenterXCm);
        Assert.False(original.Visible);
        Assert.Equal(-50, copy.CenterYCm);
        Assert.Equal(0.3, copy.Opacity);
    }

    // ==================== ماندگاری ====================

    [Fact]
    public void Backdrop_SurvivesASaveAndLoadRoundTrip()
    {
        var document = new GisoDocument();
        document.Metadata.PlanBackdrop = new PlanBackdrop
        {
            CmPerPixel = 1.75,
            CenterXCm = 320,
            CenterYCm = -140,
            Visible = false,
            Opacity = 0.4
        };

        var path = Path.Combine(_dir, "backdrop.giso");
        GisoFile.Save(path, document);
        var back = GisoFile.Load(path, TestData.Table.Sizes);

        var backdrop = back.Metadata.PlanBackdrop;
        Assert.Equal(1.75, backdrop.CmPerPixel, 6);
        Assert.Equal(320, backdrop.CenterXCm, 6);
        Assert.Equal(-140, backdrop.CenterYCm, 6);
        Assert.False(backdrop.Visible);
        Assert.Equal(0.4, backdrop.Opacity, 6);
    }

    /// <summary>
    /// نقشه‌ی ساخته‌شده پیش از این قابلیت، کلید پس‌زمینه ندارد و باید با
    /// پیش‌فرض سالم باز شود — همان قاعده‌ی <c>TagOffset</c> و <c>ColorHex</c>.
    /// </summary>
    [Fact]
    public void FileFromBeforeThisFeature_LoadsWithDefaultBackdrop()
    {
        string json = """
        {
          "formatVersion": 1,
          "metadata": { "ownerName": "آزمون" },
          "nodes": [], "pipes": [], "planElements": [], "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "legacy.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.NotNull(back.Metadata.PlanBackdrop);
        Assert.True(back.Metadata.PlanBackdrop.IsUsable);
        Assert.True(back.Metadata.PlanBackdrop.Visible);
        Assert.Equal("آزمون", back.Metadata.OwnerName);
    }

    /// <summary>
    /// افزودن پس‌زمینه نباید نسخه‌ی قالب فایل را بالا برده باشد؛ کلید تازه‌ی
    /// داخل <c>metadata</c> است و نگارش‌های قبلی هم باید بتوانند فایل را بخوانند.
    /// </summary>
    [Fact]
    public void Backdrop_DidNotBumpTheFileFormatVersion()
    {
        Assert.Equal(1, GisoFile.CurrentFormatVersion);
    }

    /// <summary>
    /// خاصیت محاسباتی نباید در فایل نوشته شود.
    /// </summary>
    /// <remarks>
    /// <c>System.Text.Json</c> خاصیت فقط‌خواندنی را هم سریال می‌کند. بدون
    /// <c>JsonIgnore</c>، کلید <c>isUsable</c> در هر نقشه می‌نشست: کلیدی که
    /// هنگام خواندن دور انداخته می‌شود ولی خواننده‌ی فایل فکر می‌کند داده است.
    /// همان قاعده‌ای که <c>EmbeddedImage.IsEmpty</c> رعایت می‌کند.
    /// </remarks>
    [Fact]
    public void ComputedFlag_IsNotWrittenToTheFile()
    {
        var path = Path.Combine(_dir, "no-computed.giso");
        GisoFile.Save(path, new GisoDocument());

        Assert.DoesNotContain("isUsable", File.ReadAllText(path));
    }
}
