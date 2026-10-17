using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// مهر و امضای اتحادیه (تأییدیه‌ی اتحادیه) — گزارش کارفرما.
/// </summary>
/// <remarks>
/// کنار مشخصات مجری ثبت می‌شود، نه در فایل نقشه: تأییدیه به <b>شرکت</b> تعلق
/// دارد نه به یک نقشه‌ی خاص، پس یک‌بار وارد می‌شود و روی همه‌ی نقشه‌های آن شرکت
/// می‌نشیند. روی برگه، کادر بزرگِ «مهر و امضای مالک» به دو نیمه‌ی مساوی تقسیم
/// شده و نیمه‌ی چپ به این مهر رسیده است.
/// </remarks>
public class UnionStampTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), $"gasiso-union-{Guid.NewGuid():N}");

    private string ContractorPath => Path.Combine(_dir, "contractor.json");
    private string DirectoryPath => Path.Combine(_dir, "contractors.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static EmbeddedImage Image(byte marker) =>
        EmbeddedImage.FromBytes([marker, 2, 3], $"union-{marker}.png");

    [Fact]
    public void NewContractor_HasNoUnionStamp() =>
        Assert.True(new ContractorInfo().UnionStamp.IsEmpty);

    [Fact]
    public void UnionStamp_SurvivesSaveAndLoad()
    {
        new ContractorInfo
        {
            CompanyCode = "11",
            CompanyName = "شرکت الف",
            Stamp = Image(1),
            UnionStamp = Image(9)
        }.Save(ContractorPath);

        var loaded = ContractorInfo.Load(ContractorPath);

        Assert.Equal([9, 2, 3], loaded.UnionStamp.Data);
        Assert.Equal("union-9.png", loaded.UnionStamp.FileName);

        // مهر شرکت نباید با مهر اتحادیه قاطی شود.
        Assert.Equal([1, 2, 3], loaded.Stamp.Data);
    }

    /// <summary>مشخصات مجریِ نگارش قبل، بدون این کلید، با مقدار خالی باز می‌شود.</summary>
    [Fact]
    public void ContractorFileWithoutTheKey_LoadsWithAnEmptyUnionStamp()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(ContractorPath,
            """{ "companyCode": "11", "companyName": "شرکت قدیمی" }""");

        var loaded = ContractorInfo.Load(ContractorPath);

        Assert.Equal("شرکت قدیمی", loaded.CompanyName);
        Assert.True(loaded.UnionStamp.IsEmpty);
    }

    [Fact]
    public void UnionStamp_SurvivesTheCompanyDirectory()
    {
        var directory = new ContractorDirectory();
        directory.Save(new ContractorInfo
        {
            CompanyCode = "۲۲",
            CompanyName = "شرکت ب",
            UnionStamp = Image(7)
        });
        directory.SaveTo(DirectoryPath);

        var found = ContractorDirectory.Load(DirectoryPath).Find("22");

        Assert.NotNull(found);
        Assert.Equal([7, 2, 3], found!.UnionStamp.Data);
    }

    /// <summary>
    /// دفترچه باید <b>کپی</b> نگه دارد، نه ارجاع.
    /// </summary>
    /// <remarks>
    /// با ارجاع، عوض کردن مهر اتحادیه برای نقشه‌ی جاری بی‌صدا رکورد دفترچه را هم
    /// عوض می‌کرد — همان تله‌ای که برای فیلدهای متنی و مهر شرکت قبلاً گرفته شد.
    /// </remarks>
    [Fact]
    public void DirectoryKeepsACopy_NotAReference()
    {
        var live = new ContractorInfo
        {
            CompanyCode = "33",
            CompanyName = "شرکت ج",
            Stamp = Image(1),
            UnionStamp = Image(5)
        };

        var directory = new ContractorDirectory();
        directory.Save(new ContractorInfo
        {
            CompanyCode = live.CompanyCode,
            CompanyName = live.CompanyName,
            Stamp = live.Stamp.Copy(),
            UnionStamp = live.UnionStamp.Copy()
        });

        // کاربر مهر اتحادیه‌ی نقشه‌ی جاری را عوض می‌کند.
        live.UnionStamp = Image(6);

        Assert.Equal([5, 2, 3], directory.Find("33")!.UnionStamp.Data);
    }

    /// <summary>
    /// مهاجرت امضای قدیمی نباید به مهر اتحادیه دست بزند.
    /// </summary>
    /// <remarks>
    /// <c>MergeLegacyImages</c> فقط «امضای مجری» را به «مهر مجری» می‌برد؛
    /// اتحادیه جایگاه تازه‌ای است و ربطی به آن مهاجرت ندارد.
    /// </remarks>
    [Fact]
    public void LegacyMigration_LeavesTheUnionStampAlone()
    {
        var info = new ContractorInfo
        {
            LegacySignature = Image(1),
            UnionStamp = Image(8)
        };

        info.MergeLegacyImages();

        Assert.Equal([1, 2, 3], info.Stamp.Data);      // امضا به مهر مجری رفت
        Assert.Equal([8, 2, 3], info.UnionStamp.Data); // اتحادیه دست‌نخورده
        Assert.Null(info.LegacySignature);
    }
}
