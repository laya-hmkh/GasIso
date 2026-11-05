using System.Text.Json;
using System.Text.Json.Nodes;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// نقشه‌ی ثبت‌شده روی دیسک: گواهی ثبت و مشخصات منجمد مجری باید از ذخیره و
/// بازکردن سالم بگذرند، و دستکاری فایل با ویرایشگر متن باید گرفته شود.
/// </summary>
public class RegisteredFileTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-reg-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    /// <summary>یک نقشه‌ی ثبت‌شده، همان‌طور که برنامه پس از ثبت می‌سازد.</summary>
    private static (GisoDocument Doc, OfflineLicenseAuthority Authority) Registered(LicenseFixture f)
    {
        var authority = f.Installed();
        var network = LicenseFixture.Network();
        var contractor = new ContractorInfo
        {
            CompanyName = "شرکت آزمون",
            CompanyCode = "117",
            Stamp = f.CompanyStamp
        };
        // عدد اعشاری با رقم‌های زیاد، تا رفت‌وبرگشت JSON آن هم سنجیده شود.
        var location = new SiteLocation { Latitude = 34.31423456789, Longitude = 47.06501234567 };
        var sketch = EmbeddedImage.FromBytes([3, 1, 4, 1, 5], "sketch.png");

        var reg = authority.Register(new RegistrationRequest(
            " 1405-0042 ", " کرمانشاه، بلوار بهشتی ", location, sketch, contractor.Stamp, network),
            LicenseFixture.T0.AddHours(3.7654321));

        // همان شرکت نقش بازرس هم دارد و مهر بازرس را می‌زند.
        string details = StampEndorsement.InspectorDetails("مهندس رضایی", "۱۲۳۴")!;
        reg.Endorsements.Add(authority.Endorse(reg, StampKind.Inspector, f.InspectorStamp, details,
                                               LicenseFixture.T0.AddHours(4)));

        var meta = new ProjectMetadata
        {
            DrawingNumber = reg.DrawingNumber,
            OwnerAddress = reg.OwnerAddress,
            Location = location,
            LocationLocked = true,
            SiteSketch = sketch,
            InspectorStamp = f.InspectorStamp,
            InspectorName = "مهندس رضایی",
            InspectorCode = "۱۲۳۴",
            DrawingNumberLocked = true,
            Registration = reg,
            CreatedUnderCustomer = f.CustomerId,
            Contractor = contractor.Snapshot()
        };
        return (new GisoDocument { Network = network, Metadata = meta }, authority);
    }

    private DrawingLicenseState Reopen(OfflineLicenseAuthority authority)
    {
        var meta = GisoFile.Load(_path, TestData.Table.Sizes).Metadata;
        return authority.Classify(meta.Registration, meta.CreatedUnderCustomer, meta.Identity());
    }

    /// <summary>
    /// مهم‌ترین تست این فایل. فایل نقشه با سریال‌ساز دیگری نوشته می‌شود (با
    /// مبدل enum، تصویر base64، نام‌گذاری camelCase) تا گواهی ثبت. اگر حتی یک
    /// بایت از محتوای مُهرشده در رفت‌وبرگشت عوض می‌شد، هر نقشه‌ی ثبت‌شده پس از
    /// باز شدن دوباره «دستکاری‌شده» و فقط‌خواندنی می‌شد.
    /// </summary>
    [Fact]
    public void RegisteredDrawing_IsStillRegistered_AfterSaveAndLoad()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);

        GisoFile.Save(_path, doc);

        Assert.Equal(DrawingLicenseState.Registered, Reopen(authority));
    }

    [Fact]
    public void FrozenContractor_SurvivesSaveAndLoad()
    {
        using var f = new LicenseFixture();
        var (doc, _) = Registered(f);
        GisoFile.Save(_path, doc);

        var loaded = GisoFile.Load(_path, TestData.Table.Sizes).Metadata;

        Assert.Equal("شرکت آزمون", loaded.Contractor!.CompanyName);
        Assert.Equal(StampHash.Of(f.CompanyStamp), StampHash.Of(loaded.Contractor.Stamp));
        Assert.Equal(f.CustomerId, loaded.CreatedUnderCustomer);
        Assert.True(loaded.DrawingNumberLocked);
        Assert.True(loaded.LocationLocked);
        Assert.Equal(2, loaded.Registration!.Endorsements.Count);
    }

    /// <summary>فایل‌های پیش از ۲٫۰ هیچ‌کدام از کلیدهای لایسنس را ندارند.</summary>
    [Fact]
    public void OldFile_IsLegacy()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        GisoFile.Save(_path, new GisoDocument
        {
            Network = LicenseFixture.Network(),
            Metadata = new ProjectMetadata { DrawingNumber = "۳۱۰۱۲", DrawingNumberLocked = true }
        });

        Assert.Equal(DrawingLicenseState.Legacy, Reopen(authority));
    }

    // ==================== دستکاری فایل ====================

    private void Edit(Action<JsonObject> change)
    {
        var json = JsonNode.Parse(File.ReadAllText(_path))!.AsObject();
        change(json["metadata"]!.AsObject());
        File.WriteAllText(_path, json.ToJsonString(new JsonSerializerOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }));
    }

    /// <summary>
    /// حمله‌ی اصلی‌ای که منجمد کردن برای آن ساخته شده: یک نقشه‌ی پولی، با عوض
    /// کردن شماره و آدرس در ویرایشگر متن، برای ساختمان دیگری تحویل شود.
    /// </summary>
    [Theory]
    [InlineData("drawingNumber", "1405-9999")]
    [InlineData("ownerAddress", "تهران، خیابان دیگر")]
    [InlineData("inspectorName", "بازرس دیگر")]
    [InlineData("inspectorCode", "9999")]
    public void EditingAFrozenFieldInTheFile_MakesItUnverified(string field, string value)
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta => meta[field] = value);

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    /// <summary>عوض کردن هر دو جا — سند و گواهی — با هم. مُهر می‌شکند.</summary>
    [Fact]
    public void EditingTheNumberEverywhere_BreaksTheSeal()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta =>
        {
            meta["drawingNumber"] = "1405-9999";
            meta["registration"]!["drawingNumber"] = "1405-9999";
        });

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    /// <summary>موقعیت و کروکی هم پس از ثبت منجمدند.</summary>
    [Fact]
    public void MovingTheLocationOrSwappingTheSketch_MakesItUnverified()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);
        Edit(meta => meta["location"]!["latitude"] = 35.7);
        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));

        GisoFile.Save(_path, doc);
        Edit(meta => meta["siteSketch"]!["data"] = Convert.ToBase64String([66, 66]));
        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    [Fact]
    public void SwappingTheCompanyStampImage_MakesItUnverified()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta => meta["contractor"]!["stamp"]!["data"] = Convert.ToBase64String([66, 66, 66]));

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    [Fact]
    public void SwappingTheInspectorStampImage_MakesItUnverified()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta => meta["inspectorStamp"]!["data"] = Convert.ToBase64String([66, 66, 66]));

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    /// <summary>
    /// گذاشتن تصویر مهر اتحادیه در فایل با ویرایشگر متن، بی‌آنکه لایسنسی آن را زده باشد.
    /// </summary>
    [Fact]
    public void AUnionStampWithoutAnEndorsement_MakesItUnverified()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        doc.Metadata.UnionStamp = f.UnionStamp;
        GisoFile.Save(_path, doc);

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    /// <summary>برداشتن رکورد مهر بازرس ولی نگه داشتن تصویرش.</summary>
    [Fact]
    public void RemovingAnEndorsementButKeepingTheImage_MakesItUnverified()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta =>
        {
            var list = meta["registration"]!["endorsements"]!.AsArray();
            list.RemoveAt(1);
        });

        Assert.Equal(DrawingLicenseState.Unverified, Reopen(authority));
    }

    /// <summary>
    /// برداشتن گواهی ثبت و نشانِ «ساخت زیر لایسنس» با هم — تا نقشه به‌جای
    /// «ثبت‌شده‌ی منجمد» یک «نقشه‌ی پیش از لایسنس» به نظر برسد. نتیجه فقط‌خواندنی
    /// است، پس هیچ سودی ندارد.
    /// </summary>
    [Fact]
    public void StrippingTheRegistration_LeavesALegacyReadOnlyFile()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta =>
        {
            meta.Remove("registration");
            meta.Remove("createdUnderCustomer");
        });

        var state = Reopen(authority);
        Assert.Equal(DrawingLicenseState.Legacy, state);
        Assert.Equal(ExportVerdict.Blocked,
                     LicensePolicy.DecideExport(authority.Status, state, null).Verdict);
    }

    /// <summary>
    /// برداشتن فقط گواهی ثبت: نقشه «ثبت‌نشده» می‌شود و خروجی‌اش یک توکن تازه
    /// می‌خواهد، با شماره‌ای که قبلاً در دفتر ثبت شده و پذیرفته نمی‌شود.
    /// پس دور زدن «۵۰٪» با حذف گواهی هم هزینه دارد و هم شماره‌ی تازه.
    /// </summary>
    [Fact]
    public void StrippingOnlyTheRegistration_CostsATokenAndANewNumber()
    {
        using var f = new LicenseFixture();
        var (doc, authority) = Registered(f);
        GisoFile.Save(_path, doc);

        Edit(meta => meta.Remove("registration"));
        var meta = GisoFile.Load(_path, TestData.Table.Sizes).Metadata;

        var state = authority.Classify(meta.Registration, meta.CreatedUnderCustomer, meta.Identity());
        Assert.Equal(DrawingLicenseState.Unregistered, state);
        Assert.Equal(ExportVerdict.RequiresRegistration,
                     LicensePolicy.DecideExport(authority.Status, state, null).Verdict);

        var ex = Assert.Throws<LicenseException>(() => authority.Register(new RegistrationRequest(
            meta.DrawingNumber, meta.OwnerAddress, null, null, f.CompanyStamp, LicenseFixture.Network()),
            LicenseFixture.T0.AddDays(1)));
        Assert.Contains("قبلاً ثبت شده", ex.Message);
    }

    [Fact]
    public void Snapshot_IsIndependentOfTheSettings()
    {
        var settings = new ContractorInfo
        {
            CompanyName = "الف",
            Stamp = EmbeddedImage.FromBytes([1, 2, 3], "s.png")
        };
        var frozen = settings.Snapshot();

        settings.CompanyName = "ب";
        settings.Stamp = EmbeddedImage.FromBytes([9, 9, 9], "new.png");

        Assert.Equal("الف", frozen.CompanyName);
        Assert.Equal(new byte[] { 1, 2, 3 }, frozen.Stamp.Data);
    }
}
