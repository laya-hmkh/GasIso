using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// گزینه‌های تیک‌دار کادر عنوان: بند ۳ توضیحات (علمک) و بند ۳ تعهدات (الزامات).
/// </summary>
/// <remarks>
/// پیش‌تر هر دو <b>همیشه</b> مربع خالی چاپ می‌شدند و هیچ راهی برای ثبت انتخاب
/// نبود؛ گزارش کارفرما همین بود. حالا انتخاب در سند ذخیره می‌شود و روی برگه
/// تیک برداری می‌خورد.
/// </remarks>
public class CheckboxChoiceTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-ticks-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    // ==================== بند ۳ توضیحات — تک‌انتخابی ====================

    /// <summary>«نصب گردیده» گزینه‌ی اول است، «نگردیده» گزینه‌ی دوم.</summary>
    [Fact]
    public void Installed_TicksTheFirstOptionOnly()
    {
        Assert.True(SiteNotes.IsServiceLineOptionTicked(0, installed: true));
        Assert.False(SiteNotes.IsServiceLineOptionTicked(1, installed: true));
    }

    [Fact]
    public void NotInstalled_TicksTheSecondOptionOnly()
    {
        Assert.False(SiteNotes.IsServiceLineOptionTicked(0, installed: false));
        Assert.True(SiteNotes.IsServiceLineOptionTicked(1, installed: false));
    }

    /// <summary>
    /// تعیین‌نشده یعنی هر دو مربع خالی می‌مانند تا روی کاغذ تیک بخورند.
    /// </summary>
    [Fact]
    public void Undecided_TicksNothing()
    {
        Assert.False(SiteNotes.IsServiceLineOptionTicked(0, installed: null));
        Assert.False(SiteNotes.IsServiceLineOptionTicked(1, installed: null));
    }

    /// <summary>نگاشت اندیس با خودِ فهرست گزینه‌ها بخواند، نه با فرض.</summary>
    [Fact]
    public void OptionOrder_MatchesTheTickMapping()
    {
        Assert.Equal(2, SiteNotes.ServiceLineOptions.Length);
        Assert.Equal("نصب گردیده", SiteNotes.ServiceLineOptions[0]);
        Assert.Equal("نگردیده", SiteNotes.ServiceLineOptions[1]);
    }

    // ==================== ماندگاری در فایل نقشه ====================

    private void RoundTrip(Action<ProjectMetadata> arrange, Action<ProjectMetadata> assert)
    {
        var meta = new ProjectMetadata();
        arrange(meta);

        GisoFile.Save(_path, new GisoDocument { Metadata = meta });
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        assert(loaded.Metadata);
    }

    [Fact]
    public void ServiceLineChoice_SurvivesSaveAndLoad()
    {
        RoundTrip(m => m.ServiceLineInstalled = true,
                  m => Assert.True(m.ServiceLineInstalled));

        RoundTrip(m => m.ServiceLineInstalled = false,
                  m => Assert.False(m.ServiceLineInstalled));
    }

    /// <summary>نقشه‌ی بدون این کلید (فایل قدیمی) باید «تعیین‌نشده» باز شود.</summary>
    [Fact]
    public void MissingServiceLineChoice_LoadsAsUndecided() =>
        RoundTrip(_ => { }, m => Assert.Null(m.ServiceLineInstalled));

    [Fact]
    public void ApplianceChoices_SurviveSaveAndLoad() =>
        RoundTrip(
            m => m.RequiredAppliances =
                [RequiredAppliance.FannedWaterHeater, RequiredAppliance.FluelessHeater],
            m =>
            {
                Assert.Equal(2, m.RequiredAppliances.Count);
                Assert.Contains(RequiredAppliance.FannedWaterHeater, m.RequiredAppliances);
                Assert.Contains(RequiredAppliance.FluelessHeater, m.RequiredAppliances);
                Assert.DoesNotContain(RequiredAppliance.FannedPackage, m.RequiredAppliances);
            });

    [Fact]
    public void NoApplianceChosen_LoadsAsEmpty() =>
        RoundTrip(_ => { }, m => Assert.Empty(m.RequiredAppliances));

    /// <summary>
    /// گزینه‌ها با <b>نام</b> ذخیره می‌شوند، نه عدد.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ی <c>NodeKind</c>: اگر عدد بود، جابه‌جا شدن ترتیب اعضا در
    /// آینده تیک نقشه‌های قدیمی را بی‌صدا روی گزینه‌ی دیگری می‌انداخت.
    /// </remarks>
    [Fact]
    public void Appliances_AreStoredByName()
    {
        var meta = new ProjectMetadata
        { RequiredAppliances = [RequiredAppliance.FannedPackage] };

        GisoFile.Save(_path, new GisoDocument { Metadata = meta });

        Assert.Contains("FannedPackage", File.ReadAllText(_path));
    }
}
