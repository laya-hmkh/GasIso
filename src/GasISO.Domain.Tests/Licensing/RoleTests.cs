using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// نقش‌ها و گردش فایل میان طرف‌ها: شرکت نقشه را می‌کشد و ثبت می‌کند، فایل را
/// می‌فرستد؛ اتحادیه و بازرس هر کدام با لایسنس خودشان فقط مهر خودشان را می‌زنند.
/// </summary>
public class RoleTests
{
    private static readonly DateTime T0 = LicenseFixture.T0;
    private const string Inspector = "مهندس رضایی|۱۲۳۴";

    private static (LicenseFixture F, OfflineLicenseAuthority Company, DrawingRegistration Reg) Registered(
        LicenseRole companyRoles = LicenseRole.Company)
    {
        var f = new LicenseFixture();
        var company = f.Installed(f.NewLicense(roles: companyRoles));
        var reg = company.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));
        return (f, company, reg);
    }

    // ==================== کدک ====================

    [Fact]
    public void Roles_SurviveSigningAndReading()
    {
        using var f = new LicenseFixture();
        var read = LicenseCodec.Read(
            f.Sign(f.NewLicense(roles: LicenseRole.Union | LicenseRole.Inspector)), f.PublicKey);

        Assert.True(read.HasRole(LicenseRole.Union));
        Assert.True(read.HasRole(LicenseRole.Inspector));
        // بازرس طراح هم هست؛ فقط لایسنسِ تنها-اتحادیه نقشه نمی‌کشد.
        Assert.True(read.CanDraw);
        Assert.Equal(StampKind.Inspector, read.DesignerKind);
        Assert.False(f.NewLicense(roles: LicenseRole.Union).CanDraw);
        Assert.Equal(StampKind.Company,
            f.NewLicense(roles: LicenseRole.Company | LicenseRole.Inspector).DesignerKind);
    }

    [Fact]
    public void ALicenseWithoutRoles_IsRefused()
    {
        using var f = new LicenseFixture();
        var license = f.NewLicense(roles: LicenseRole.None);
        Assert.Contains("نقش", Assert.Throws<LicenseException>(() => f.Sign(license)).Message);
    }

    /// <summary>نقش بی‌مهر مجاز است (۱۴۰۵/۰۸/۱۵): کار می‌کند، فقط آن مهر را نمی‌زند.</summary>
    [Fact]
    public void ARoleWithoutStamps_IsAccepted()
    {
        using var f = new LicenseFixture();
        var basis = f.NewLicense(roles: LicenseRole.Company);
        var license = new License
        {
            LicenseId = basis.LicenseId, CustomerId = basis.CustomerId, MachineId = basis.MachineId,
            ValidFromUtc = basis.ValidFromUtc, ValidUntilUtc = basis.ValidUntilUtc,
            DrawingQuota = 5, IssuedAtUtc = T0,
            Roles = LicenseRole.Company | LicenseRole.Union, Stamps = basis.Stamps
        };
        var read = LicenseCodec.Read(f.Sign(license), f.PublicKey);
        Assert.True(read.HasRole(LicenseRole.Union));
        Assert.Empty(read.StampsOf(StampKind.Union));
    }

    [Fact]
    public void StampsWithoutTheirRole_AreRefused()
    {
        using var f = new LicenseFixture();
        var stray = f.NewLicense(roles: LicenseRole.Company);
        stray.Stamps.Add(new(StampHash.Of(f.UnionStamp)!, StampKind.Union));
        Assert.Contains("نقشش را ندارد", Assert.Throws<LicenseException>(() => f.Sign(stray)).Message);
    }

    /// <summary>لایسنس‌های بی‌نقش نگارش ۱ — پیش از کلید نهایی، فقط آزمایشی بودند.</summary>
    [Fact]
    public void AVersionOneLicense_IsRefusedAsOld()
    {
        using var f = new LicenseFixture();
        var basis = f.NewLicense();
        var old = new License
        {
            FormatVersion = 1, LicenseId = basis.LicenseId, CustomerId = basis.CustomerId,
            MachineId = basis.MachineId, ValidFromUtc = basis.ValidFromUtc,
            ValidUntilUtc = basis.ValidUntilUtc, DrawingQuota = 5, IssuedAtUtc = T0,
            Roles = basis.Roles, Stamps = basis.Stamps
        };
        var ex = Assert.Throws<LicenseException>(() => LicenseCodec.Read(f.Sign(old), f.PublicKey));
        Assert.Contains("قدیمی", ex.Message);
    }

    // ==================== گردش فایل ====================

    /// <summary>سناریوی اصلی: شرکت ثبت می‌کند، اتحادیه مهر می‌زند، شرکت دوباره باز می‌کند.</summary>
    [Fact]
    public void TheUnion_StampsTheCompanysDrawing_WithItsOwnToken()
    {
        var (f, company, reg) = Registered();
        using var _ = f;
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");

        Assert.Equal(DrawingLicenseState.Received, union.Classify(reg, f.CustomerId, f.Identity(reg)));
        Assert.True(union.EndorsementCostsToken(reg));

        reg.Endorsements.Add(union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(1)));

        Assert.Equal(1, union.Status.Used);       // توکن اتحادیه
        Assert.Equal(1, company.Status.Used);     // فقط توکن ثبت؛ مهر اتحادیه از شرکت کم نکرد
        Assert.Equal(DrawingLicenseState.Registered, company.Classify(reg, f.CustomerId, f.Identity(reg)));
        Assert.Equal(DrawingLicenseState.Received, union.Classify(reg, f.CustomerId, f.Identity(reg)));
    }

    [Fact]
    public void TheUnion_CannotStampAnythingButTheUnionStamp()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");

        Assert.Contains("نقش «بازرس» ندارد", Assert.Throws<LicenseException>(() =>
            union.Endorse(reg, StampKind.Inspector, f.InspectorStamp, Inspector, T0.AddDays(1))).Message);
        Assert.Throws<LicenseException>(() =>
            union.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(1)));
        Assert.Equal(0, union.Status.Used);
    }

    [Fact]
    public void AStampMustBeOneOfTheLicensedImages()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");

        var ex = Assert.Throws<LicenseException>(() => union.Endorse(
            reg, StampKind.Union, EmbeddedImage.FromBytes([1, 1, 1], "other.png"), null, T0.AddDays(1)));
        Assert.Contains("در لایسنس شما ثبت نشده", ex.Message);
    }

    [Fact]
    public void AStamp_CannotBeReplaced()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");
        var (union2, _) = f.Party(LicenseRole.Union, "اتحادیه‌ی دوم");

        reg.Endorsements.Add(union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(1)));

        var ex = Assert.Throws<LicenseException>(() =>
            union2.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(2)));
        Assert.Contains("قابل تغییر نیست", ex.Message);
    }

    /// <summary>
    /// شرکتی که نقش بازرس هم دارد: ثبت یک توکن، مهر بازرس روی همان نقشه رایگان.
    /// </summary>
    [Fact]
    public void ACompanyWithTheInspectorRole_PaysOneTokenPerDrawing()
    {
        var (f, company, reg) = Registered(LicenseRole.Company | LicenseRole.Inspector);
        using var _ = f;

        Assert.False(company.EndorsementCostsToken(reg));
        reg.Endorsements.Add(company.Endorse(reg, StampKind.Inspector, f.InspectorStamp, Inspector, T0.AddHours(2)));

        Assert.Equal(1, company.Status.Used);
        Assert.Equal(DrawingLicenseState.Registered,
                     company.Classify(reg, f.CustomerId, f.Identity(reg, Inspector)));
    }

    [Fact]
    public void TheInspectorsNameIsSealedWithTheStamp()
    {
        var (f, company, reg) = Registered(LicenseRole.Company | LicenseRole.Inspector);
        using var _ = f;
        reg.Endorsements.Add(company.Endorse(reg, StampKind.Inspector, f.InspectorStamp, Inspector, T0.AddHours(2)));

        Assert.Equal(DrawingLicenseState.Unverified,
                     company.Classify(reg, f.CustomerId, f.Identity(reg, "بازرس دیگر|۱۲۳۴")));
    }

    /// <summary>نام بازرس اختیاری است (۱۴۰۵/۰۸/۱۵).</summary>
    [Fact]
    public void AnInspectorStamp_WithoutAName_IsAccepted()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (inspector, _) = f.Party(LicenseRole.Inspector, "بازرس");

        var e = inspector.Endorse(reg, StampKind.Inspector, f.InspectorStamp, null, T0.AddDays(1));
        reg.Endorsements.Add(e);
        Assert.Null(e.Details);
        Assert.Equal(DrawingLicenseState.Received, inspector.Classify(reg, f.CustomerId, f.Identity(reg)));
    }

    /// <summary>هر طرف یک توکن برای هر نقشه — اتحادیه با ۲ توکن، نقشه‌ی سوم را مهر نمی‌کند.</summary>
    [Fact]
    public void TheUnionRunsOutOfTokens_AfterItsQuota()
    {
        using var f = new LicenseFixture();
        var company = f.Installed();
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه", quota: 2);

        for (int i = 0; i < 3; i++)
        {
            var reg = company.Register(f.Request(LicenseFixture.Network(), $"N-{i}"), T0.AddHours(1 + i));
            if (i < 2)
                reg.Endorsements.Add(union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(1)));
            else
                Assert.Contains("توکن", Assert.Throws<LicenseException>(() =>
                    union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(1))).Message);
        }
        Assert.Equal(LicenseState.QuotaExhausted, union.Status.State);
    }

    /// <summary>کسی که مهر طرف دیگر را در فایل دستکاری کند.</summary>
    [Fact]
    public void ForgingAnEndorsement_IsCaughtByEveryone()
    {
        var (f, company, reg) = Registered();
        using var _ = f;
        var (union, unionId) = f.Party(LicenseRole.Union, "اتحادیه");
        var real = union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(1));

        // همان رکورد و همان مُهر، ولی برای تصویر دیگری.
        var other = EmbeddedImage.FromBytes([0xAA], "x");
        reg.Endorsements.Add(new StampEndorsement
        {
            Kind = real.Kind, StampSha256 = StampHash.Of(other)!, CustomerId = unionId,
            LicenseId = real.LicenseId, CustomerName = real.CustomerName, AtUtc = real.AtUtc, Seal = real.Seal
        });
        var forgedIdentity = f.Identity(reg) with { UnionStamp = other };

        Assert.Equal(DrawingLicenseState.Unverified, company.Classify(reg, f.CustomerId, forgedIdentity));
        Assert.Equal(DrawingLicenseState.Unverified, union.Classify(reg, f.CustomerId, forgedIdentity));
    }

    /// <summary>رکورد مهر یک نقشه روی نقشه‌ی دیگری کپی شود.</summary>
    [Fact]
    public void AnEndorsement_IsBoundToItsDrawing()
    {
        using var f = new LicenseFixture();
        var company = f.Installed();
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");
        var first = company.Register(f.Request(LicenseFixture.Network(), "N-1"), T0.AddHours(1));
        var second = company.Register(f.Request(LicenseFixture.Network(), "N-2"), T0.AddHours(2));

        second.Endorsements.Add(union.Endorse(first, StampKind.Union, f.UnionStamp, null, T0.AddDays(1)));

        Assert.Equal(DrawingLicenseState.Unverified, company.Classify(second, f.CustomerId, f.Identity(second)));
    }

    /// <summary>بی‌نقش شرکت، نقشه‌ی تازه خروجی نمی‌گیرد ولی نقشه‌ی دریافتی چاپ می‌شود.</summary>
    [Fact]
    public void WithoutTheCompanyRole_ReceivedDrawingsPrint_ButNewOnesDoNot()
    {
        using var f = new LicenseFixture();
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");

        Assert.Equal(ExportVerdict.Allowed,
            LicensePolicy.DecideExport(union.Status, DrawingLicenseState.Received, null).Verdict);
        var blocked = LicensePolicy.DecideExport(union.Status, DrawingLicenseState.Unregistered, null);
        Assert.Equal(ExportVerdict.Blocked, blocked.Verdict);
        Assert.Contains("نقش «شرکت»", blocked.Reason);
    }

    // ==================== بازرسِ طراح ====================

    /// <summary>بازرسی که خودش طراحی می‌کند: هویت سندش — بی‌مهر شرکت تا شرکت بزند.</summary>
    private static DrawingIdentity InspectorDrawing(LicenseFixture f, DrawingRegistration r, bool withCompany = false) =>
        new(r.DrawingNumber, r.OwnerAddress, null, null,
            withCompany ? f.CompanyStamp : null,
            r.EndorsementOf(StampKind.Union) is null ? null : f.UnionStamp,
            f.InspectorStamp, Inspector);

    /// <summary>ثبت بازرسِ تنها: مهر بازرس، نام و کدش زیر مُهر؛ یک توکن.</summary>
    private static (OfflineLicenseAuthority Inspector, Guid Customer, DrawingRegistration Reg) InspectorRegisters(
        LicenseFixture f)
    {
        var (inspector, customer) = f.Party(LicenseRole.Inspector, "بازرس طراح");
        var reg = inspector.Register(
            new RegistrationRequest("1405-0777", "کرمانشاه، میدان آزادی", null, null, null,
                                    LicenseFixture.Network(), f.InspectorStamp, Inspector),
            T0.AddHours(1));
        return (inspector, customer, reg);
    }

    [Fact]
    public void AnInspector_DesignsAndRegisters_WithTheInspectorStamp()
    {
        using var f = new LicenseFixture();
        var (inspector, customer, reg) = InspectorRegisters(f);

        var stamp = Assert.Single(reg.Endorsements);
        Assert.Equal(StampKind.Inspector, stamp.Kind);
        Assert.Equal(Inspector, stamp.Details);
        Assert.Null(reg.EndorsementOf(StampKind.Company));
        Assert.Equal(1, inspector.Status.Used);
        Assert.Equal(DrawingLicenseState.Registered,
                     inspector.Classify(reg, customer, InspectorDrawing(f, reg)));
        // نام بازرس زیر مُهر است.
        Assert.Equal(DrawingLicenseState.Unverified, inspector.Classify(reg, customer,
            InspectorDrawing(f, reg) with { InspectorDetails = "بازرس دیگر|۱" }));
    }

    /// <summary>
    /// بازرس طراح بی‌مهر یا با مهر بیرون از لایسنس یا بی‌نام: ثبت انجام می‌شود (۱۴۰۵/۰۸/۱۵)؛
    /// مهری که در لایسنس نیست زده نمی‌شود — مهر شرکتی که بازرس فرستاده هم نه.
    /// </summary>
    [Fact]
    public void AnInspectorRegistration_GoesAhead_WithoutAUsableStampOrAName()
    {
        using var f = new LicenseFixture();
        var (inspector, _) = f.Party(LicenseRole.Inspector, "بازرس طراح");
        RegistrationRequest Req(string number, EmbeddedImage? stamp, string? details) =>
            new(number, "کرمانشاه", null, null, f.CompanyStamp, LicenseFixture.Network(), stamp, details);

        var none = inspector.Register(Req("1405-0778", null, Inspector), T0.AddHours(1));
        var alien = inspector.Register(Req("1405-0779", EmbeddedImage.FromBytes([7, 7], "x.png"), Inspector), T0.AddHours(2));
        var nameless = inspector.Register(Req("1405-0780", f.InspectorStamp, null), T0.AddHours(3));

        Assert.Empty(none.Endorsements);
        Assert.Empty(alien.Endorsements);
        Assert.True(none.RegisteredUnstamped && alien.RegisteredUnstamped);
        Assert.Null(Assert.Single(nameless.Endorsements).Details);
        Assert.False(nameless.RegisteredUnstamped);
        Assert.Equal(3, inspector.Status.Used);
    }

    /// <summary>
    /// نقشه‌ی بازرس به شرکت مجری می‌رود؛ شرکت فقط مهر خودش را می‌زند (یک توکن از
    /// لایسنس خودش)، بعد اتحادیه — و همه همدیگر را تأیید می‌کنند.
    /// </summary>
    [Fact]
    public void TheCompany_AddsItsStamp_ToTheInspectorsDrawing()
    {
        using var f = new LicenseFixture();
        var (inspector, inspectorId, reg) = InspectorRegisters(f);
        var (company, _) = f.Party(LicenseRole.Company, "شرکت مجری");
        var (union, _) = f.Party(LicenseRole.Union, "اتحادیه");

        Assert.Equal(DrawingLicenseState.Received, company.Classify(reg, inspectorId, InspectorDrawing(f, reg)));
        Assert.True(company.EndorsementCostsToken(reg));
        reg.Endorsements.Add(company.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(1)));
        reg.Endorsements.Add(union.Endorse(reg, StampKind.Union, f.UnionStamp, null, T0.AddDays(2)));

        var full = InspectorDrawing(f, reg, withCompany: true);
        Assert.Equal(1, company.Status.Used);
        Assert.Equal(1, union.Status.Used);
        Assert.Equal(1, inspector.Status.Used);
        Assert.Equal(DrawingLicenseState.Registered, inspector.Classify(reg, inspectorId, full));
        Assert.Equal(DrawingLicenseState.Received, company.Classify(reg, inspectorId, full));
        Assert.Equal(DrawingLicenseState.Received, union.Classify(reg, inspectorId, full));

        // جای مهر شرکت پر است و عوض نمی‌شود.
        var (other, _) = f.Party(LicenseRole.Company, "شرکت دیگر");
        Assert.Contains("قابل تغییر نیست", Assert.Throws<LicenseException>(() =>
            other.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(3))).Message);
    }

    [Fact]
    public void ACompanysOwnDrawing_HasNoEmptyCompanySlot()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (other, _) = f.Party(LicenseRole.Company, "شرکت دیگر");

        Assert.Contains("قابل تغییر نیست", Assert.Throws<LicenseException>(() =>
            other.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(1))).Message);
        Assert.Equal(0, other.Status.Used);
    }

    /// <summary>تصویر مهر شرکتِ بی‌رکورد روی نقشه‌ی بازرس = دستکاری.</summary>
    [Fact]
    public void ACompanyStampPastedIntoTheInspectorsFile_IsCaught()
    {
        using var f = new LicenseFixture();
        var (inspector, inspectorId, reg) = InspectorRegisters(f);

        Assert.Equal(DrawingLicenseState.Unverified,
                     inspector.Classify(reg, inspectorId, InspectorDrawing(f, reg, withCompany: true)));
    }

    /// <summary>بی‌مهرِ ثبت‌کننده، گواهی ثبت پذیرفته نمی‌شود — حتی با مهر سالم دیگران.</summary>
    [Fact]
    public void ARegistrationStrippedOfItsDesignerStamp_IsCaught()
    {
        using var f = new LicenseFixture();
        var (inspector, inspectorId, reg) = InspectorRegisters(f);
        var (company, _) = f.Party(LicenseRole.Company, "شرکت مجری");
        reg.Endorsements.Add(company.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(1)));

        reg.Endorsements.RemoveAll(e => e.Kind == StampKind.Inspector);
        var identity = InspectorDrawing(f, reg, withCompany: true) with { InspectorStamp = null, InspectorDetails = null };
        Assert.Equal(DrawingLicenseState.Unverified, inspector.Classify(reg, inspectorId, identity));
    }

    /// <summary>
    /// کسی که برای چند شرکت یا چند بازرس نقشه می‌کشد: هر نقشه با مهری که برگزیده ثبت
    /// می‌شود و همان مهر تأیید می‌شود (کارفرما، ۱۴۰۵/۰۸/۱۶).
    /// </summary>
    [Fact]
    public void OneDesigner_RegistersDrawingsForSeveralCompaniesAndInspectors()
    {
        using var f = new LicenseFixture();
        var companyB = EmbeddedImage.FromBytes([5, 5, 5, 1], "company-b.png");
        var inspectorB = EmbeddedImage.FromBytes([6, 6, 6, 2], "inspector-b.png");
        var license = f.NewLicense(roles: LicenseRole.Company | LicenseRole.Inspector);
        license.Stamps.Add(new(StampHash.Of(companyB)!, StampKind.Company, "شرکت ب"));
        license.Stamps.Add(new(StampHash.Of(inspectorB)!, StampKind.Inspector, "بازرس ب"));
        var designer = f.Installed(license);

        var first = designer.Register(f.Request(LicenseFixture.Network(), "N-A"), T0.AddHours(1));
        var second = designer.Register(
            new RegistrationRequest("N-B", "آدرس", null, null, companyB, LicenseFixture.Network()), T0.AddHours(2));
        second.Endorsements.Add(designer.Endorse(second, StampKind.Inspector, inspectorB, "بازرس ب|۹", T0.AddHours(3)));

        Assert.Equal(StampHash.Of(f.CompanyStamp), first.EndorsementOf(StampKind.Company)!.StampSha256);
        Assert.Equal(StampHash.Of(companyB), second.EndorsementOf(StampKind.Company)!.StampSha256);
        var identity = new DrawingIdentity(second.DrawingNumber, second.OwnerAddress, null, null,
                                           companyB, null, inspectorB, "بازرس ب|۹");
        Assert.Equal(DrawingLicenseState.Registered, designer.Classify(second, f.CustomerId, identity));
        // مهر شرکت «الف» روی نقشه‌ی «ب» جا زده شود: دستکاری.
        Assert.Equal(DrawingLicenseState.Unverified, designer.Classify(second, f.CustomerId,
            identity with { CompanyStamp = f.CompanyStamp }));
        Assert.Equal(2, designer.Status.Used);
    }

    [Fact]
    public void AnInspectorLicense_ExportsNewDrawingsThroughRegistration()
    {
        using var f = new LicenseFixture();
        var (inspector, _) = f.Party(LicenseRole.Inspector, "بازرس طراح");
        Assert.Equal(ExportVerdict.RequiresRegistration,
            LicensePolicy.DecideExport(inspector.Status, DrawingLicenseState.Unregistered, null).Verdict);
    }
}
