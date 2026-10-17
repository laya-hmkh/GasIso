using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// ادغام «مهر» و «امضا» در یک جایگاه — برای مالک و برای مجری.
/// </summary>
/// <remarks>
/// <b>چرا ادغام:</b> روی برگه‌ی A3 هر کدام فقط <b>یک</b> کادر دارند و فرم رسمی
/// هم «مهر و امضای شرکت مجری» را یک فیلد می‌داند. جایگاه دومِ هر جفت اصلاً
/// کشیده نمی‌شد: کاربر تصویر را بارگذاری می‌کرد و بی‌صدا هیچ‌جا چاپ نمی‌شد.
/// <para>
/// <b>چرا مهاجرت تست دارد:</b> فایل‌های نقشه و دفترچه‌ی شرکت‌های موجود، تصویر
/// را در کلید قدیمی دارند. اگر مهاجرت نباشد، مهرِ ثبت‌شده‌ی کاربر با یک
/// به‌روزرسانی <b>بی‌صدا</b> از بین می‌رود.
/// </para>
/// </remarks>
public class StampMergeTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-stamp-{Guid.NewGuid():N}");

    public StampMergeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    private static byte[] Bytes(byte seed) => [seed, (byte)(seed + 1), (byte)(seed + 2)];

    // ==================== مالک — داخل فایل نقشه ====================

    /// <summary>نقشه‌ی قدیمی که فقط «مهر مالک» داشت، باید تصویرش را نگه دارد.</summary>
    [Fact]
    public void LegacyOwnerStamp_MovesIntoTheMergedSlot()
    {
        string json = """
        {
          "formatVersion": 1,
          "metadata": {
            "ownerName": "مالک آزمون",
            "ownerStamp": { "fileName": "stamp.png", "data": "AQID" }
          },
          "nodes": [], "pipes": [], "planElements": [], "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "legacy-owner.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Equal([1, 2, 3], back.Metadata.OwnerSignature.Data);
        Assert.Equal("stamp.png", back.Metadata.OwnerSignature.FileName);
        Assert.Null(back.Metadata.LegacyOwnerStamp);
    }

    /// <summary>
    /// اگر هر دو جایگاه پر بودند، امضا برنده است.
    /// </summary>
    /// <remarks>
    /// امضا همان چیزی است که تا امروز واقعاً روی برگه چاپ می‌شده و کاربر
    /// دیده و تأیید کرده؛ مهر هرگز کشیده نمی‌شد. جایگزین کردنش یعنی عوض کردن
    /// ظاهر نقشه‌ای که قبلاً مهر و امضا شده است.
    /// </remarks>
    [Fact]
    public void WhenBothSlotsHaveImages_TheOneThatWasPrinted_Wins()
    {
        string json = """
        {
          "formatVersion": 1,
          "metadata": {
            "ownerSignature": { "fileName": "sign.png", "data": "CgsM" },
            "ownerStamp": { "fileName": "stamp.png", "data": "AQID" }
          },
          "nodes": [], "pipes": [], "planElements": [], "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "both.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Equal("sign.png", back.Metadata.OwnerSignature.FileName);
        Assert.Equal([10, 11, 12], back.Metadata.OwnerSignature.Data);
        Assert.Null(back.Metadata.LegacyOwnerStamp);
    }

    /// <summary>نقشه‌ی تازه نباید کلید مرده‌ی «مهر مالک» را بنویسد.</summary>
    [Fact]
    public void SavedFile_NoLongerWritesTheLegacyKey()
    {
        var document = new GisoDocument();
        document.Metadata.OwnerSignature =
            EmbeddedImage.FromBytes(Bytes(1), "seal.png");

        var path = Path.Combine(_dir, "fresh.giso");
        GisoFile.Save(path, document);

        string text = File.ReadAllText(path);
        Assert.Contains("ownerSignature", text);
        Assert.DoesNotContain("ownerStamp", text);
    }

    /// <summary>پس از یک بار باز و ذخیره، فایل قدیمی هم پاک‌سازی می‌شود.</summary>
    [Fact]
    public void OpeningAndSavingALegacyFile_CleansItUpWithoutLosingTheImage()
    {
        string json = """
        {
          "formatVersion": 1,
          "metadata": { "ownerStamp": { "fileName": "s.png", "data": "AQID" } },
          "nodes": [], "pipes": [], "planElements": [], "planLabels": []
        }
        """;
        var oldPath = Path.Combine(_dir, "old.giso");
        File.WriteAllText(oldPath, json);

        var document = GisoFile.Load(oldPath, TestData.Table.Sizes);
        var newPath = Path.Combine(_dir, "new.giso");
        GisoFile.Save(newPath, document);

        string text = File.ReadAllText(newPath);
        Assert.DoesNotContain("ownerStamp", text);

        var back = GisoFile.Load(newPath, TestData.Table.Sizes);
        Assert.Equal([1, 2, 3], back.Metadata.OwnerSignature.Data);
    }

    [Fact]
    public void FileWithoutAnyOwnerImage_StaysEmpty()
    {
        var path = Path.Combine(_dir, "empty.giso");
        GisoFile.Save(path, new GisoDocument());

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.True(back.Metadata.OwnerSignature.IsEmpty);
        Assert.Null(back.Metadata.LegacyOwnerStamp);
    }

    // ==================== مجری — فایل مشخصات و دفترچه ====================

    [Fact]
    public void LegacyContractorSignature_MovesIntoTheStampSlot()
    {
        var path = Path.Combine(_dir, "contractor.json");
        File.WriteAllText(path, """
        {
          "companyCode": "11",
          "companyName": "شرکت آزمون",
          "signature": { "fileName": "sign.png", "data": "AQID" }
        }
        """);

        var info = ContractorInfo.Load(path);

        Assert.Equal([1, 2, 3], info.Stamp.Data);
        Assert.Equal("sign.png", info.Stamp.FileName);
        Assert.Null(info.LegacySignature);
    }

    /// <summary>مهر همان چیزی است که روی برگه چاپ می‌شده، پس برنده است.</summary>
    [Fact]
    public void ContractorWithBothImages_KeepsTheStamp()
    {
        var path = Path.Combine(_dir, "both-contractor.json");
        File.WriteAllText(path, """
        {
          "companyCode": "11",
          "stamp": { "fileName": "stamp.png", "data": "CgsM" },
          "signature": { "fileName": "sign.png", "data": "AQID" }
        }
        """);

        var info = ContractorInfo.Load(path);

        Assert.Equal("stamp.png", info.Stamp.FileName);
        Assert.Null(info.LegacySignature);
    }

    [Fact]
    public void SavedContractorFile_NoLongerWritesTheLegacyKey()
    {
        var info = new ContractorInfo
        {
            CompanyCode = "11",
            Stamp = EmbeddedImage.FromBytes(Bytes(4), "seal.png")
        };

        var path = Path.Combine(_dir, "saved-contractor.json");
        info.Save(path);

        string text = File.ReadAllText(path);
        Assert.Contains("stamp", text);
        Assert.DoesNotContain("\"signature\"", text);
    }

    /// <summary>
    /// دفترچه‌ی شرکت‌ها هم ممکن است از نگارش پیش از ادغام مانده باشد.
    /// </summary>
    /// <remarks>
    /// این مسیر جدا از <c>ContractorInfo.Load</c> است: دفترچه فهرستی از
    /// شرکت‌ها را یکجا سریال‌زدایی می‌کند و اگر مهاجرت آنجا صدا زده نشود،
    /// امضای همه‌ی شرکت‌های ثبت‌شده بی‌صدا دور ریخته می‌شود.
    /// </remarks>
    [Fact]
    public void EveryCompanyInTheDirectory_IsMigratedToo()
    {
        var path = Path.Combine(_dir, "contractors.json");
        File.WriteAllText(path, """
        {
          "lastUsedCode": "11",
          "companies": [
            { "companyCode": "11", "companyName": "الف",
              "signature": { "fileName": "a.png", "data": "AQID" } },
            { "companyCode": "22", "companyName": "ب",
              "stamp": { "fileName": "b.png", "data": "CgsM" } }
          ]
        }
        """);

        var directory = ContractorDirectory.Load(path);

        var first = directory.Find("11")!;
        Assert.Equal([1, 2, 3], first.Stamp.Data);
        Assert.Null(first.LegacySignature);

        var second = directory.Find("22")!;
        Assert.Equal([10, 11, 12], second.Stamp.Data);
        Assert.Null(second.LegacySignature);
    }

    /// <summary>مهاجرت باید پس از رفت‌وبرگشت دفترچه هم پایدار بماند.</summary>
    [Fact]
    public void MigratedDirectory_RoundTripsWithoutTheLegacyKey()
    {
        var path = Path.Combine(_dir, "round-trip.json");
        File.WriteAllText(path, """
        {
          "companies": [
            { "companyCode": "11",
              "signature": { "fileName": "a.png", "data": "AQID" } }
          ]
        }
        """);

        var directory = ContractorDirectory.Load(path);
        directory.SaveTo(path);

        Assert.DoesNotContain("\"signature\"", File.ReadAllText(path));
        Assert.Equal([1, 2, 3], ContractorDirectory.Load(path).Find("11")!.Stamp.Data);
    }
}
