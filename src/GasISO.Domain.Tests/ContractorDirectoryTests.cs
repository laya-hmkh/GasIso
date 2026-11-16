using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// دفترچه‌ی شرکت‌ها: کاربران خواستند اطلاعات شرکت ذخیره شود و با انتخاب کد،
/// همه‌ی فیلدها یکجا برگردد.
/// </summary>
public class ContractorDirectoryTests
{
    private static ContractorInfo Company(string code, string name) =>
        new() { CompanyCode = code, CompanyName = name, CeoName = "مدیر " + name };

    /// <summary>
    /// مهر شرکت روی نقشه‌ی بازرس: نام و آدرس شرکت می‌آید، مهرهای نقشه دست نمی‌خورند.
    /// </summary>
    [Fact]
    public void CopyDetailsFrom_TakesDetails_KeepsStamps()
    {
        var stamp = EmbeddedImage.FromBytes([1, 2, 3], "stamp.png");
        var onSheet = new ContractorInfo { CompanyName = "بازرس", Stamp = stamp };
        var company = Company("22", "گاز پویا");
        company.Address = "کرمانشاه، خیابان مدرس";
        company.Phone = "08312345678";

        onSheet.CopyDetailsFrom(company);

        Assert.Equal("گاز پویا", onSheet.CompanyName);
        Assert.Equal("22", onSheet.CompanyCode);
        Assert.Equal("مدیر گاز پویا", onSheet.CeoName);
        Assert.Equal("کرمانشاه، خیابان مدرس", onSheet.Address);
        Assert.Equal("08312345678", onSheet.Phone);
        Assert.Same(stamp, onSheet.Stamp);
    }

    [Fact]
    public void SavedCompany_IsFoundByItsCode()
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("11", "ایران نما"));

        var found = dir.Find("11");

        Assert.NotNull(found);
        Assert.Equal("ایران نما", found!.CompanyName);
    }

    /// <summary>کد با فاصله، رقم فارسی یا حروف بزرگ همان شرکت است.</summary>
    [Theory]
    [InlineData(" 11 ")]
    [InlineData("۱۱")]
    public void CodeLookup_IgnoresSpacingAndPersianDigits(string lookup)
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("11", "ایران نما"));

        Assert.NotNull(dir.Find(lookup));
    }

    [Fact]
    public void CodeLookup_IsCaseInsensitive()
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("gc-7", "گاز کاران"));

        Assert.NotNull(dir.Find("GC-7"));
    }

    /// <summary>ذخیره‌ی دوباره با همان کد، جایگزین می‌شود نه تکراری.</summary>
    [Fact]
    public void SavingSameCodeTwice_ReplacesInsteadOfDuplicating()
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("11", "نام قدیم"));
        dir.Save(Company("11", "نام تازه"));

        Assert.Single(dir.Companies);
        Assert.Equal("نام تازه", dir.Find("11")!.CompanyName);
    }

    /// <summary>بدون کد، بازیابی ممکن نیست؛ پس ذخیره هم پذیرفته نمی‌شود.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CompanyWithoutCode_IsRejected(string? code)
    {
        var dir = new ContractorDirectory();

        Assert.False(dir.Save(Company(code!, "بی‌کد")));
        Assert.Empty(dir.Companies);
    }

    [Fact]
    public void EmptyCode_NeverMatchesAnything()
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("11", "ایران نما"));

        Assert.Null(dir.Find(""));
        Assert.Null(dir.Find(null));
    }

    [Fact]
    public void RemovedCompany_IsGoneAndStopsBeingLastUsed()
    {
        var dir = new ContractorDirectory();
        dir.Save(Company("11", "ایران نما"));

        Assert.True(dir.Remove("۱۱"));
        Assert.Empty(dir.Companies);
        Assert.Null(dir.LastUsedCode);
    }

    [Fact]
    public void DirectorySurvivesSaveAndLoad()
    {
        string path = Path.Combine(Path.GetTempPath(), $"giso-dir-{Guid.NewGuid():N}.json");
        try
        {
            var dir = new ContractorDirectory();
            dir.Save(Company("11", "ایران نما"));
            dir.Save(Company("22", "گاز گستر"));
            dir.SaveTo(path);

            var loaded = ContractorDirectory.Load(path);

            Assert.Equal(2, loaded.Companies.Count);
            Assert.Equal("گاز گستر", loaded.Find("22")!.CompanyName);
            Assert.Equal("22", loaded.LastUsedCode);
        }
        finally { File.Delete(path); }
    }

    /// <summary>فایل خراب نباید جلوی باز شدن برنامه را بگیرد.</summary>
    [Fact]
    public void CorruptFile_LoadsAsEmptyDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"giso-dir-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ این فایل خراب است");
        try
        {
            Assert.Empty(ContractorDirectory.Load(path).Companies);
        }
        finally { File.Delete(path); }
    }

    /// <summary>
    /// کد بسیار بلند نباید فرآیند را بکشد.
    /// </summary>
    /// <remarks>
    /// <c>Normalise</c> با <c>stackalloc char[code.Length]</c> بی‌قید کار می‌کرد.
    /// کد شرکت از یک کادر متنی می‌آید (چسباندن نامحدود) یا از
    /// <c>contractors.json</c>. روی پشته‌ی یک‌مگابایتیِ نخ رابط WPF، نیم‌میلیون
    /// نویسه فرآیند را با <c>Stack overflow.</c> می‌کشت — و آن استثنا در دات‌نت
    /// گرفتنی نیست، پس نه لاگی نوشته می‌شد و نه ذخیره‌ی اضطراری اجرا می‌شد.
    /// <para>
    /// این تست روی نخی با پشته‌ی ۱ مگابایت اجرا می‌شود تا شرایط نخ رابط را
    /// بازسازی کند؛ روی پشته‌ی پیش‌فرضِ اجراکننده‌ی تست، اشکال دیده نمی‌شد.
    /// </para>
    /// </remarks>
    [Fact]
    public void VeryLongCode_DoesNotOverflowTheStack()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var directory = new ContractorDirectory();
                directory.Save(new ContractorInfo
                { CompanyCode = new string('A', 500_000), CompanyName = "شرکت الف" });

                Assert.NotNull(directory.Find(new string('a', 500_000)));
                Assert.Null(directory.Find("11"));
            }
            catch (Exception ex) { failure = ex; }
        }, maxStackSize: 1024 * 1024);

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "نرمال‌سازی کد نباید معلق بماند.");
        Assert.Null(failure);
    }

    /// <summary>رفتار کدهای معمولی نباید با کران تازه عوض شده باشد.</summary>
    [Theory]
    [InlineData("11", "  11  ")]
    [InlineData("ab-7", "AB-7")]
    [InlineData("۱۲۳", "123")]
    public void NormalisationStillMatchesEquivalentCodes(string stored, string looked)
    {
        var directory = new ContractorDirectory();
        directory.Save(new ContractorInfo { CompanyCode = stored, CompanyName = "الف" });

        Assert.NotNull(directory.Find(looked));
    }
}
