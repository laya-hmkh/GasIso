using GasISO.Domain.Sizing;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// تست‌های پذیرش موتور سایزبندی.
/// مرجع صحت: دو مثال کامل حل‌شده در ویدیوهای آموزشی پوشه‌ی Guide.
/// اگر این تست‌ها پاس شوند، هم الگوریتم و هم جدول ظرفیت درست‌اند.
/// </summary>
public class SizingEngineTests
{
    private static string Size(double lengthM, double q) =>
        TestData.Engine.SelectSize(lengthM, q).Key;

    // ===== ویدیو ۱ (bwu5o17) — کلکتور ۶ واحد، L = 5580 cm =====
    private const double L1 = 55.8;

    [Fact]
    public void Video1_LongestRun_SelectsRow60() =>
        Assert.Equal(60, TestData.Table.SelectRow(L1).LengthM);

    [Fact]
    public void Video1_PerUnitDemand_Is4Point2() =>
        Assert.Equal(4.2, TestData.Demand("GC") + TestData.Demand("PK/RCT"), 6);

    [Theory]
    [InlineData(25.2, "2 1/2\"")]   // کلکتور: 4.2 × 6 واحد
    [InlineData(4.2, "1 1/4\"")]    // لوله اصلی
    [InlineData(0.7, "1/2\"")]      // اجاق
    [InlineData(3.5, "1\"")]        // پکیج
    public void Video1_Sizes(double q, string expected) => Assert.Equal(expected, Size(L1, q));

    // ===== ویدیو ۲ (kwcq859) — کلکتور ۵ واحد، L = 2843 cm =====
    private const double L2 = 28.43;

    [Fact]
    public void Video2_LongestRun_SelectsRow30() =>
        Assert.Equal(30, TestData.Table.SelectRow(L2).LengthM);

    [Fact]
    public void Video2_PerUnitDemand_Is3Point4() =>
        Assert.Equal(3.4, TestData.Demand("GC") + TestData.Demand("H", 2) + TestData.Demand("GWH"), 6);

    [Theory]
    [InlineData(17.0, "2\"")]       // کلکتور: 3.4 × 5 واحد
    [InlineData(3.4, "1\"")]        // لوله اصلی
    [InlineData(2.2, "3/4\"")]      // آبگرمکن
    [InlineData(0.7, "1/2\"")]      // اجاق
    [InlineData(1.2, "1/2\"")]      // بخاری ۱ (تجمعی دو بخاری)
    [InlineData(0.6, "1/2\"")]      // بخاری ۲
    public void Video2_Sizes(double q, string expected) => Assert.Equal(expected, Size(L2, q));

    [Fact]
    public void Video2_CumulativeBranches()
    {
        Assert.Equal(2.2, TestData.Demand("GWH") + TestData.Demand("GC"), 6);
        Assert.Equal(1.2, TestData.Demand("H", 2), 6);
    }

    // ===== قید علمک تا کنتور =====
    [Fact]
    public void ServiceLine_NeverBelowOneInch()
    {
        Assert.Equal("1/2\"", TestData.Engine.SelectSize(L2, 0.7).Key);
        Assert.Equal("1\"", TestData.Engine.SelectServiceLineSize(L2, 0.7).Key);
    }

    // ===== یکپارچگی جدول =====
    [Fact]
    public void Capacity_DecreasesMonotonically_DownEveryColumn()
    {
        foreach (var size in TestData.Table.Sizes)
        {
            double previous = double.MaxValue;
            for (double len = 2; len <= TestData.Table.MaxLengthM; len++)
            {
                var row = TestData.Table.SelectRow(len);
                double cap = row.Capacity[size.Key];
                Assert.True(cap <= previous,
                    $"ظرفیت {size.Key} در طول {row.LengthM} افزایش یافته است ({previous} → {cap}).");
                previous = cap;
            }
        }
    }

    [Fact]
    public void LengthBeyondTable_ThrowsDomainError() =>
        Assert.Throws<SizingException>(() => TestData.Engine.SelectSize(500, 1.0));
}
