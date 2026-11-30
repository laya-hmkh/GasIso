using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// چرخه‌ی کامل لایسنس روی یک دستگاه: نصب، ثبت نقشه، سهمیه، انقضا، تمدید،
/// انتقال — و حمله‌هایی که گام ۱ باید بگیرد.
/// </summary>
public class LicenseAuthorityTests
{
    private static readonly DateTime T0 = LicenseFixture.T0;

    // ==================== نصب و وضعیت ====================

    [Fact]
    public void WithoutALicense_StateIsMissing()
    {
        using var f = new LicenseFixture();
        var status = f.Authority().Refresh(T0);

        Assert.Equal(LicenseState.Missing, status.State);
        Assert.False(status.CanRegister);
        Assert.False(status.CanReExport);
    }

    [Fact]
    public void InstalledLicense_IsActive_WithFullQuota()
    {
        using var f = new LicenseFixture();
        var status = f.Installed().Status;

        Assert.Equal(LicenseState.Active, status.State);
        Assert.Equal(50, status.Quota);
        Assert.Equal(50, status.Remaining);
        Assert.Equal(30, status.DaysLeft(T0));
    }

    /// <summary>سناریوی «فلش را در جلسه برداشتند»: لایسنس روی رایانه‌ی دیگر نصب نمی‌شود.</summary>
    [Fact]
    public void LicenseForAnotherMachine_CannotBeInstalled()
    {
        using var f = new LicenseFixture();
        var thief = f.Authority(new MachineFingerprint("guid-X", "board-X", "cpu-X").Id);

        var ex = Assert.Throws<LicenseException>(() => thief.Install(f.Sign(f.NewLicense()), T0));
        Assert.Contains("رایانه‌ی دیگری", ex.Message);
        Assert.Null(f.Store.License);
    }

    /// <summary>
    /// کسی فایل لایسنس و پوشه‌ی داده را با هم روی رایانه‌ی دیگر کپی کند: حتی
    /// بدون نصب، وضعیت «دستگاه اشتباه» است.
    /// </summary>
    [Fact]
    public void CopiedLicenseFile_OnAnotherMachine_IsWrongMachine()
    {
        using var f = new LicenseFixture();
        f.Installed();

        var thief = f.Authority(new MachineFingerprint("guid-X", "board-X", "cpu-X").Id);
        Assert.Equal(LicenseState.WrongMachine, thief.Refresh(T0).State);
    }

    [Fact]
    public void ExpiredLicense_CannotBeInstalled()
    {
        using var f = new LicenseFixture();
        var ex = Assert.Throws<LicenseException>(() =>
            f.Authority().Install(f.Sign(f.NewLicense(from: T0.AddDays(-40))), T0));
        Assert.Contains("مهلت", ex.Message);
    }

    [Fact]
    public void AfterThirtyDays_LicenseExpires()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();

        Assert.Equal(LicenseState.Active, authority.Refresh(T0.AddDays(29.9)).State);
        var expired = authority.Refresh(T0.AddDays(30));

        Assert.Equal(LicenseState.Expired, expired.State);
        Assert.False(expired.CanRegister);
        Assert.False(expired.CanReExport);
    }

    /// <summary>لایسنسی که امروز صادر شده ولی دوره‌اش از پنج روز دیگر شروع می‌شود.</summary>
    [Fact]
    public void LicenseStartingLater_IsNotYetValid()
    {
        using var f = new LicenseFixture();
        var t = f.NewLicense();
        f.Store.License = f.Sign(new License
        {
            LicenseId = t.LicenseId,
            CustomerId = t.CustomerId,
            CustomerName = t.CustomerName,
            MachineId = t.MachineId,
            IssuedAtUtc = T0,
            ValidFromUtc = T0.AddDays(5),
            ValidUntilUtc = T0.AddDays(35),
            DrawingQuota = t.DrawingQuota,
            Roles = t.Roles,
            Stamps = t.Stamps
        });

        var status = f.Authority().Refresh(T0);
        Assert.Equal(LicenseState.NotYetValid, status.State);
        Assert.False(status.CanRegister);
    }

    /// <summary>
    /// ساعت رایانه عقب‌تر از لحظه‌ی صدور لایسنس است — یعنی ساعت را عقب کشیده‌اند
    /// تا لایسنسی که بعداً منقضی می‌شود، «هنوز تازه» بماند.
    /// </summary>
    [Fact]
    public void ClockBehindTheIssueDate_IsTampering()
    {
        using var f = new LicenseFixture();
        f.Store.License = f.Sign(f.NewLicense(from: T0.AddDays(5)));

        Assert.Equal(LicenseState.ClockTampered, f.Authority().Refresh(T0).State);
    }

    [Fact]
    public void BrokenLicenseFile_IsMissing_WithTheReason()
    {
        using var f = new LicenseFixture();
        f.Store.License = "{ broken";

        var status = f.Authority().Refresh(T0);
        Assert.Equal(LicenseState.Missing, status.State);
        Assert.NotNull(status.Detail);
    }

    // ==================== ثبت نقشه و سهمیه ====================

    [Fact]
    public void Registering_ConsumesOneToken()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();

        var reg = authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));

        Assert.Equal("1405-0001", reg.DrawingNumber);
        Assert.Equal(49, authority.Status.Remaining);
        Assert.Equal(DrawingLicenseState.Registered,
                     authority.Classify(reg, f.CustomerId, f.Identity(reg)));
    }

    [Fact]
    public void FiftyDrawings_ExhaustTheMonthlyQuota()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var net = LicenseFixture.Network();

        for (int i = 1; i <= 50; i++)
            authority.Register(f.Request(net, $"N-{i}"), T0.AddMinutes(i));

        Assert.Equal(LicenseState.QuotaExhausted, authority.Status.State);
        Assert.Equal(0, authority.Status.Remaining);

        var ex = Assert.Throws<LicenseException>(() =>
            authority.Register(f.Request(net, "N-51"), T0.AddHours(2)));
        Assert.Contains("توکن", ex.Message);

        // نقشه‌های ثبت‌شده هنوز دوباره چاپ می‌شوند.
        Assert.True(authority.Status.CanReExport);
    }

    [Fact]
    public void SameDrawingNumberTwice_IsRefused()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();

        authority.Register(f.Request(LicenseFixture.Network(), "1405-777"), T0.AddHours(1));
        var ex = Assert.Throws<LicenseException>(() =>
            authority.Register(f.Request(LicenseFixture.Network(), " 1405-777 "), T0.AddHours(2)));

        Assert.Contains("قبلاً ثبت شده", ex.Message);
        Assert.Equal(49, authority.Status.Remaining);   // ثبت ناموفق توکن نمی‌خورد
    }

    /// <summary>
    /// شماره‌ی تکراری باید پیش از هر پنجره‌ای گفته شود، نه پس از اینکه کاربر مسیر
    /// PDF را انتخاب و ثبت را تأیید کرد.
    /// </summary>
    [Fact]
    public void DuplicateNumber_IsKnownBeforeRegistering()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();

        Assert.False(authority.IsNumberRegistered("1405-777"));
        authority.Register(f.Request(LicenseFixture.Network(), "1405-777"), T0.AddHours(1));

        Assert.True(authority.IsNumberRegistered("1405-777"));
        Assert.True(authority.IsNumberRegistered(" 1405-777 "));
        Assert.False(authority.IsNumberRegistered("1405-778"));
        Assert.False(authority.IsNumberRegistered(null));
    }

    // Replaced this: /// <summary>شماره و آدرس لازم‌اند؛ نبودِ مهر جلوی ثبت را نمی‌گیرد (۱۴۰۵/۰۸/۱۵).</summary>
    /// <summary>آدرس لازم است و شماره اختیاری؛ نبودِ مهر جلوی ثبت را نمی‌گیرد.</summary>
    [Fact]
    public void RegistrationRequires_NumberAndAddress_ButNotAStamp()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var net = LicenseFixture.Network();

        var ex = Assert.Throws<LicenseException>(() =>
            authority.Register(new RegistrationRequest(null, " ", null, null, null, net), T0.AddHours(1)));

        // Replaced this: Assert.Contains("شماره‌ی نقشه", ex.Message);
        Assert.DoesNotContain("شماره‌ی نقشه", ex.Message);
        Assert.Contains("آدرس ملک", ex.Message);
        Assert.DoesNotContain("مهر", ex.Message);
        Assert.Equal(50, authority.Status.Remaining);

        // Replaced this: var reg = authority.Register(new RegistrationRequest("N-1", "آدرس", null, null, null, net), T0.AddHours(1));
        var reg = authority.Register(new RegistrationRequest(null, "آدرس", null, null, null, net), T0.AddHours(1));
        Assert.True(reg.RegisteredUnstamped);
        Assert.Empty(reg.Endorsements);
        Assert.Equal(49, authority.Status.Remaining);
    }

    // Added: two drawings without a number must both register.
    [Fact]
    public void TwoDrawingsWithoutANumber_BothRegister()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var net = LicenseFixture.Network();
        var request = new RegistrationRequest(null, "آدرس", null, null, null, net);

        var first = authority.Register(request, T0.AddHours(1));
        authority.Register(request, T0.AddHours(2));

        Assert.Equal(48, authority.Status.Remaining);
        var identity = new DrawingIdentity(null, first.OwnerAddress, null, null, null, null, null);
        Assert.Equal(DrawingLicenseState.Registered, authority.Classify(first, f.CustomerId, identity));
    }

    /// <summary>
    /// لایسنس شرکت «الف» مهر شرکت «ب» را نمی‌زند — قلب قاعده‌ی ثبت مهر در لایسنس.
    /// ثبت انجام می‌شود ولی بی‌مهر، و تذکرش گفته می‌شود.
    /// </summary>
    [Fact]
    public void UnlicensedCompanyStamp_IsNotApplied_ButTheDrawingRegisters()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var otherCompany = EmbeddedImage.FromBytes([42, 42, 42], "other.png");

        var reg = authority.Register(
            new RegistrationRequest("N-1", "آدرس", null, null, otherCompany, LicenseFixture.Network()),
            T0.AddHours(1));

        Assert.Null(reg.EndorsementOf(StampKind.Company));
        Assert.Contains("در لایسنس شما ثبت نشده",
            Assert.Single(LicensePolicy.RegistrationNotes(authority.Status.License!, otherCompany, null)));
        Assert.Empty(LicensePolicy.RegistrationNotes(authority.Status.License!, f.CompanyStamp, null));

        // مهر بیگانه را نه حالا و نه بعداً نمی‌شود زد.
        Assert.Contains("در لایسنس", Assert.Throws<LicenseException>(() =>
            authority.Endorse(reg, StampKind.Company, otherCompany, null, T0.AddDays(1))).Message);
    }

    /// <summary>
    /// ثبت بی‌مهر، بعد زدن مهر شرکت — رایگان، چون توکن این نقشه داده شده؛ نقشه سالم می‌ماند.
    /// </summary>
    [Fact]
    public void AnUnstampedRegistration_GetsItsStampLater_ForFree()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(
            new RegistrationRequest("N-1", "آدرس", null, null, null, LicenseFixture.Network()), T0.AddHours(1));
        var bare = new DrawingIdentity(reg.DrawingNumber, reg.OwnerAddress, null, null, null, null, null, null);
        Assert.Equal(DrawingLicenseState.Registered, authority.Classify(reg, f.CustomerId, bare));

        Assert.False(authority.EndorsementCostsToken(reg));
        reg.Endorsements.Add(authority.Endorse(reg, StampKind.Company, f.CompanyStamp, null, T0.AddDays(1)));

        Assert.Equal(DrawingLicenseState.Registered, authority.Classify(reg, f.CustomerId, f.Identity(reg)));
        Assert.Equal(1, authority.Status.Used);
    }

    /// <summary>
    /// «ثبت بی‌مهر» زیر مُهر ثبت است: کسی که رکورد مهر طراح را پاک کند نمی‌تواند وانمود
    /// کند نقشه بی‌مهر ثبت شده بود، و برعکس.
    /// </summary>
    [Fact]
    public void TheUnstampedFlag_CannotBeForged()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(
            new RegistrationRequest("N-1", "آدرس", null, null, null, LicenseFixture.Network()), T0.AddHours(1));
        var forged = new DrawingRegistration
        {
            RegistrationId = reg.RegistrationId, LicenseId = reg.LicenseId, CustomerId = reg.CustomerId,
            CustomerName = reg.CustomerName, DrawingNumber = reg.DrawingNumber, OwnerAddress = reg.OwnerAddress,
            SketchSha256 = reg.SketchSha256, RegisteredAtUtc = reg.RegisteredAtUtc, Baseline = reg.Baseline,
            RegisteredUnstamped = false, Seal = reg.Seal
        };
        var bare = new DrawingIdentity(reg.DrawingNumber, reg.OwnerAddress, null, null, null, null, null, null);
        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(forged, f.CustomerId, bare));
    }

    /// <summary>ثبت‌های پیش از این قاعده (بی‌پرچم) مُهرشان دست نخورده است.</summary>
    [Fact]
    public void AStampedRegistration_SealsLikeBefore()
    {
        using var f = new LicenseFixture();
        var reg = f.Installed().Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));
        Assert.False(reg.RegisteredUnstamped);
        Assert.DoesNotContain("registeredUnstamped",
            System.Text.Encoding.UTF8.GetString(reg.SealedContent()), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>کشیدن و ثبت نقشه فقط با نقش طراح — شرکت یا بازرس؛ اتحادیه نه.</summary>
    [Fact]
    public void WithoutADesignerRole_NothingCanBeRegistered()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed(f.NewLicense(roles: LicenseRole.Union));

        var ex = Assert.Throws<LicenseException>(() =>
            authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1)));

        Assert.Contains("نقش «شرکت» یا «بازرس» ندارد", ex.Message);
        Assert.Equal(50, authority.Status.Remaining);
    }

    [Fact]
    public void EmptyDrawing_CannotBeRegistered()
    {
        using var f = new LicenseFixture();
        var ex = Assert.Throws<LicenseException>(() =>
            f.Installed().Register(f.Request(new GasNetwork()), T0.AddHours(1)));
        Assert.Contains("لوله", ex.Message);
    }

    // ==================== جایگاه نقشه ====================

    [Fact]
    public void Classify_LegacyAndUnregistered()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var nobody = new DrawingIdentity(null, null, null, null, null, null, null);

        Assert.Equal(DrawingLicenseState.Legacy, authority.Classify(null, null, nobody));
        Assert.Equal(DrawingLicenseState.Unregistered, authority.Classify(null, f.CustomerId, nobody));
    }

    /// <summary>
    /// شماره‌ی نقشه در فایل JSON با ویرایشگر متن عوض شد. گواهی ثبت سالم است،
    /// ولی برگه چیز دیگری چاپ می‌کرد — پس نقشه تأییدشده نیست.
    /// </summary>
    [Fact]
    public void EditingTheFrozenFieldsInTheFile_IsCaught()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));

        var good = f.Identity(reg);
        Assert.Equal(DrawingLicenseState.Registered, authority.Classify(reg, f.CustomerId, good));

        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(reg, f.CustomerId,
            good with { DrawingNumber = "1405-9999" }));
        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(reg, f.CustomerId,
            good with { OwnerAddress = "آدرس دیگر" }));
        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(reg, f.CustomerId,
            good with { CompanyStamp = EmbeddedImage.FromBytes([7], "x") }));
        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(reg, f.CustomerId,
            good with { Location = new SiteLocation { Latitude = 34.3, Longitude = 47.1 } }));
        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(reg, f.CustomerId,
            good with { SiteSketch = EmbeddedImage.FromBytes([5, 5], "sketch.png") }));
    }

    /// <summary>کسی گواهی ثبت را هم دستکاری کند — مثلاً خط مبنا را بزرگ‌تر کند.</summary>
    [Fact]
    public void EditingTheRegistrationItself_BreaksTheSeal()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));

        var forged = new DrawingRegistration
        {
            RegistrationId = reg.RegistrationId,
            LicenseId = reg.LicenseId,
            CustomerId = reg.CustomerId,
            CustomerName = reg.CustomerName,
            DrawingNumber = "1405-9999",
            OwnerAddress = reg.OwnerAddress,
            RegisteredAtUtc = reg.RegisteredAtUtc,
            Baseline = reg.Baseline,
            Seal = reg.Seal,
            Endorsements = reg.Endorsements
        };

        Assert.Equal(DrawingLicenseState.Unverified, authority.Classify(forged, f.CustomerId,
            f.Identity(reg) with { DrawingNumber = "1405-9999" }));
    }

    /// <summary>
    /// نقشه‌ای که با راز دیگری مُهر شده (نسخه‌ی جعلی برنامه) تأیید نمی‌شود.
    /// </summary>
    [Fact]
    public void ADrawingSealedWithAnotherSecret_IsUnverified()
    {
        using var mine = new LicenseFixture();
        using var theirs = new LicenseFixture();
        var reg = theirs.Installed().Register(theirs.Request(LicenseFixture.Network()), T0.AddHours(1));

        Assert.Equal(DrawingLicenseState.Unverified,
                     mine.Installed().Classify(reg, theirs.CustomerId, theirs.Identity(reg)));
    }

    // ==================== تمدید و انتقال ====================

    /// <summary>تمدید ماهانه: سهمیه‌ی تازه، ولی نقشه‌های ماه قبل معتبر می‌مانند.</summary>
    [Fact]
    public void Renewal_GivesAFreshQuota_AndKeepsOldDrawingsValid()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(f.Request(LicenseFixture.Network()), T0.AddDays(1));

        var nextMonth = T0.AddDays(30);
        authority.Install(f.Sign(f.NewLicense(from: nextMonth)), nextMonth);

        Assert.Equal(LicenseState.Active, authority.Status.State);
        Assert.Equal(50, authority.Status.Remaining);
        Assert.Equal(DrawingLicenseState.Registered,
                     authority.Classify(reg, f.CustomerId, f.Identity(reg)));

        // و شماره‌ی ماه قبل را نمی‌شود دوباره ثبت کرد.
        Assert.Throws<LicenseException>(() =>
            authority.Register(f.Request(LicenseFixture.Network(), reg.DrawingNumber), nextMonth));
    }

    /// <summary>
    /// انتقال به رایانه‌ی تازه با صدور دوباره: نقشه‌های قبلی مشتری روی دستگاه
    /// تازه هم ثبت‌شده‌اند، چون مُهرشان به مشتری گره خورده نه به دستگاه.
    /// </summary>
    [Fact]
    public void Transfer_KeepsTheCustomersDrawingsValid()
    {
        using var oldPc = new LicenseFixture();
        var reg = oldPc.Installed().Register(oldPc.Request(LicenseFixture.Network()), T0.AddHours(1));

        var newMachine = new MachineFingerprint("guid-NEW", "board-NEW", "cpu-NEW").Id;
        var newPc = new OfflineLicenseAuthority(oldPc.PublicKey, newMachine, new MemoryLicenseStore(), oldPc.Secret);
        newPc.Install(oldPc.Sign(oldPc.NewLicense(machineId: newMachine)), T0.AddDays(2));

        Assert.Equal(DrawingLicenseState.Registered,
                     newPc.Classify(reg, oldPc.CustomerId, oldPc.Identity(reg)));
    }

    [Fact]
    public void ActivationRequest_CarriesTheCustomerForRenewals()
    {
        using var f = new LicenseFixture();

        var first = f.Authority().CreateActivationRequest("شرکت", "117", LicenseRole.Company, [], "2.0.0", T0);
        Assert.Null(first.CustomerId);
        Assert.Equal(f.MachineId, first.MachineId);
        Assert.Equal(LicenseRole.Company, first.Roles);

        var renewal = f.Installed().CreateActivationRequest("شرکت", "117", LicenseRole.Company, [], "2.0.0", T0);
        Assert.Equal(f.CustomerId, renewal.CustomerId);
    }

    // ==================== حمله‌ها ====================

    /// <summary>عقب کشیدن ساعت ویندوز تا دوباره در بازه‌ی لایسنس باشد.</summary>
    [Fact]
    public void RollingTheClockBack_IsCaught()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();

        authority.Refresh(T0.AddDays(20));                // برنامه روز بیستم را دیده
        var status = authority.Refresh(T0.AddDays(5));    // ساعت به روز پنجم برگشت

        Assert.Equal(LicenseState.ClockTampered, status.State);
        Assert.False(status.CanRegister);
    }

    /// <summary>
    /// پاک کردن فایل ساعت و بعد عقب کشیدن: زمان آخرین ثبت در دفتر هنوز کف است.
    /// </summary>
    [Fact]
    public void DeletingTheClockFile_DoesNotHelp_AfterARegistration()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        authority.Register(f.Request(LicenseFixture.Network()), T0.AddDays(20));

        f.Store.Clocks.Clear();

        Assert.Equal(LicenseState.ClockTampered, authority.Refresh(T0.AddDays(5)).State);
    }

    /// <summary>برگرداندن نسخه‌ی قدیمی دفتر، با توکن‌های مصرف‌نشده‌ی بیشتر.</summary>
    [Fact]
    public void RestoringAnOlderLedger_IsCaught()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var net = LicenseFixture.Network();

        authority.Register(f.Request(net, "N-1"), T0.AddHours(1));
        var backup = f.Store.Ledgers[f.CustomerId].ToList();
        authority.Register(f.Request(net, "N-2"), T0.AddHours(2));
        authority.Register(f.Request(net, "N-3"), T0.AddHours(3));

        f.Store.Ledgers[f.CustomerId] = backup;

        Assert.Equal(LicenseState.LedgerTampered, authority.Refresh(T0.AddHours(4)).State);
    }

    /// <summary>برگرداندن دفتر و پاک کردن آینه با هم — باز هم گرفته می‌شود.</summary>
    [Fact]
    public void RestoringAnOlderLedger_AndDeletingTheMirror_IsCaught()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var net = LicenseFixture.Network();

        authority.Register(f.Request(net, "N-1"), T0.AddHours(1));
        var backup = f.Store.Ledgers[f.CustomerId].ToList();
        authority.Register(f.Request(net, "N-2"), T0.AddHours(2));

        f.Store.Ledgers[f.CustomerId] = backup;
        f.Store.Mirrors.Clear();

        Assert.Equal(LicenseState.LedgerTampered, authority.Refresh(T0.AddHours(4)).State);
    }

    [Fact]
    public void CorruptedMirror_IsTampering_NotAbsence()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));

        f.Store.Mirrors[f.CustomerId] = "garbage";

        Assert.Equal(LicenseState.LedgerTampered, authority.Refresh(T0.AddHours(2)).State);
    }

    /// <summary>
    /// حدِ پذیرفته‌شده‌ی گام ۱، که اینجا ثبت می‌شود تا کسی آن را باگ نپندارد:
    /// پاک کردن <b>همه‌ی</b> وضعیت محلی با هم، سهمیه‌ی همان دوره را برمی‌گرداند.
    /// سرورِ گام ۲ این را می‌بندد. اگر روزی این تست شکست، یعنی گام ۲ رسیده —
    /// تست را با «گرفته می‌شود» جایگزین کنید.
    /// </summary>
    [Fact]
    public void Step1Limit_WipingAllLocalStateResetsTheQuota()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1));
        Assert.Equal(49, authority.Status.Remaining);

        f.Store.Ledgers.Clear();
        f.Store.Mirrors.Clear();
        f.Store.Clocks.Clear();

        Assert.Equal(50, authority.Refresh(T0.AddHours(2)).Remaining);
    }

    // ==================== تصمیم خروجی ====================

    [Fact]
    public void Export_LegacyAndUnverified_AreReadOnly()
    {
        using var f = new LicenseFixture();
        var active = f.Installed().Status;

        Assert.Equal(ExportVerdict.Blocked,
            LicensePolicy.DecideExport(active, DrawingLicenseState.Legacy, null).Verdict);
        Assert.Equal(ExportVerdict.Blocked,
            LicensePolicy.DecideExport(active, DrawingLicenseState.Unverified, null).Verdict);
    }

    [Fact]
    public void Export_FirstTime_RequiresRegistration()
    {
        using var f = new LicenseFixture();
        Assert.Equal(ExportVerdict.RequiresRegistration, LicensePolicy.DecideExport(
            f.Installed().Status, DrawingLicenseState.Unregistered, null).Verdict);
    }

    [Fact]
    public void Export_Registered_WithinLimit_IsFree()
    {
        using var f = new LicenseFixture();
        var decision = LicensePolicy.DecideExport(
            f.Installed().Status, DrawingLicenseState.Registered, new ChangeReport(10, 5, 0, 0));
        Assert.Equal(ExportVerdict.Allowed, decision.Verdict);
    }

    [Fact]
    public void Export_Registered_OverLimit_RequiresNewRegistration()
    {
        using var f = new LicenseFixture();
        var decision = LicensePolicy.DecideExport(
            f.Installed().Status, DrawingLicenseState.Registered, new ChangeReport(10, 6, 0, 0));

        Assert.Equal(ExportVerdict.RequiresNewRegistration, decision.Verdict);
        Assert.Contains("60٪", decision.Reason);
    }

    [Fact]
    public void Export_QuotaExhausted_ReprintsButCannotRegister()
    {
        var exhausted = new LicenseStatus(LicenseState.QuotaExhausted, new License { DrawingQuota = 50 }, 50);

        Assert.Equal(ExportVerdict.Allowed, LicensePolicy.DecideExport(
            exhausted, DrawingLicenseState.Registered, new ChangeReport(10, 1, 0, 0)).Verdict);
        Assert.Equal(ExportVerdict.Blocked, LicensePolicy.DecideExport(
            exhausted, DrawingLicenseState.Unregistered, null).Verdict);
        Assert.Equal(ExportVerdict.Blocked, LicensePolicy.DecideExport(
            exhausted, DrawingLicenseState.Registered, new ChangeReport(10, 9, 0, 0)).Verdict);
    }

    [Fact]
    public void Export_Expired_BlocksEverything()
    {
        var expired = new LicenseStatus(LicenseState.Expired, new License { DrawingQuota = 50 }, 3);

        Assert.Equal(ExportVerdict.Blocked, LicensePolicy.DecideExport(
            expired, DrawingLicenseState.Registered, new ChangeReport(10, 0, 0, 0)).Verdict);
        Assert.Equal(ExportVerdict.Blocked, LicensePolicy.DecideExport(
            expired, DrawingLicenseState.Unregistered, null).Verdict);
    }

    // ==================== مُهر ====================

    /// <summary>
    /// گواهی ثبت داخل فایل نقشه ذخیره و دوباره خوانده می‌شود. اگر بایت‌های مُهر
    /// پس از رفت‌وبرگشت JSON عوض می‌شدند، هر نقشه پس از باز شدن دوباره «دستکاری‌شده»
    /// به نظر می‌رسید.
    /// </summary>
    [Fact]
    public void Seal_SurvivesAJsonRoundTrip()
    {
        using var f = new LicenseFixture();
        var authority = f.Installed();
        var reg = authority.Register(f.Request(LicenseFixture.Network()), T0.AddHours(1.123456789));

        var json = System.Text.Json.JsonSerializer.Serialize(reg);
        var back = System.Text.Json.JsonSerializer.Deserialize<DrawingRegistration>(json)!;

        Assert.Equal(DrawingLicenseState.Registered,
                     authority.Classify(back, f.CustomerId, f.Identity(back)));
    }
}
