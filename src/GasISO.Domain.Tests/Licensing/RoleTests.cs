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
        Assert.False(read.CanDraw);
    }

    [Fact]
    public void ALicenseWithoutRoles_IsRefused()
    {
        using var f = new LicenseFixture();
        var license = f.NewLicense(roles: LicenseRole.None);
        Assert.Contains("نقش", Assert.Throws<LicenseException>(() => f.Sign(license)).Message);
    }

    [Fact]
    public void ARoleWithoutStamps_IsRefused()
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
        Assert.Contains("اتحادیه", Assert.Throws<LicenseException>(() => f.Sign(license)).Message);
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

    [Fact]
    public void AnInspectorStamp_NeedsTheInspectorsName()
    {
        var (f, _, reg) = Registered();
        using var _ = f;
        var (inspector, _) = f.Party(LicenseRole.Inspector, "بازرس");

        Assert.Contains("نام بازرس", Assert.Throws<LicenseException>(() =>
            inspector.Endorse(reg, StampKind.Inspector, f.InspectorStamp, null, T0.AddDays(1))).Message);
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
}
