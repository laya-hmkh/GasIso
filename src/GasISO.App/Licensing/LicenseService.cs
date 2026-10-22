using System.Globalization;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Serilog;

namespace GasISO.App.Licensing;

/// <summary>
/// تنها نقطه‌ی تماس برنامه با لایسنس.
/// </summary>
/// <remarks>
/// پنجره‌ی اصلی از اینجا می‌پرسد «این نقشه قابل ویرایش است؟»، «خروجی مجاز
/// است؟» و «ثبت کن». همه‌ی قاعده‌ها در لایه‌ی دامنه‌اند (<see cref="LicensePolicy"/>)؛
/// این کلاس فقط سیم‌کشی است: کلید محصول، اثرانگشت این دستگاه، و مخزن دیسک.
/// </remarks>
internal sealed class LicenseService
{
    private readonly OfflineLicenseAuthority _authority;

    public LicenseService()
    {
        var fingerprint = WindowsMachineInfo.Read();
        MachineId = fingerprint.Id;

        _authority = new OfflineLicenseAuthority(
            LicenseKeys.FromPem(ProductKey.PublicKeyPem), MachineId,
            new FileLicenseStore(), LicenseSecrets.Secret);

        if (ProductKey.IsDevelopment)
            Log.Warning("Running with the DEVELOPMENT license key — this build must not ship");

        Refresh();
    }

    /// <summary>اثرانگشت این دستگاه — کاربر آن را برای صاحب نرم‌افزار می‌فرستد.</summary>
    public string MachineId { get; }

    public LicenseStatus Status => _authority.Status;

    public LicenseStatus Refresh()
    {
        var status = _authority.Refresh(DateTime.UtcNow);
        Log.Information("License: {State} ({Used}/{Quota}) {Detail}",
                        status.State, status.Used, status.Quota, status.Detail ?? "");
        return status;
    }

    /// <exception cref="LicenseException">لایسنس نامعتبر یا مال دستگاه دیگر.</exception>
    public LicenseStatus Install(string licenseText)
    {
        var status = _authority.Install(licenseText, DateTime.UtcNow);
        Log.Information("License installed: {Id} for {Customer}, until {Until:u}",
                        status.License?.LicenseId, status.License?.CustomerName, status.License?.ValidUntilUtc);
        return status;
    }

    /// <summary>آیا لایسنس به‌طور کلی اجازه‌ی ویرایش می‌دهد؟</summary>
    /// <remarks>
    /// تمام شدن <b>سهمیه</b> جلوی ویرایش نقشه‌های ثبت‌شده را نمی‌گیرد — هنوز
    /// می‌شود اصلاحشان کرد و تا ۵۰٪ دوباره چاپشان کرد. هر وضعیت دیگری (بی‌لایسنس،
    /// منقضی، دستگاه دیگر، دستکاری) برنامه را به حالت نمایش می‌برد.
    /// </remarks>
    public bool LicenseAllowsEditing =>
        Status.State is LicenseState.Active or LicenseState.QuotaExhausted;

    public DrawingLicenseState Classify(ProjectMetadata meta) =>
        _authority.Classify(meta.Registration, meta.CreatedUnderCustomer, meta.Identity());

    /// <summary>
    /// اگر این نقشه نباید ویرایش شود، دلیلش؛ وگرنه <c>null</c>.
    /// </summary>
    /// <remarks>
    /// دلیلِ لایسنس پیش از دلیلِ نقشه می‌آید: بدون لایسنس، هر نقشه‌ای فقط‌خواندنی
    /// است، و گفتن «این نقشه پیش از لایسنس ساخته شده» کاربر را گمراه می‌کرد.
    /// </remarks>
    public string? ReadOnlyReason(ProjectMetadata meta)
    {
        if (!LicenseAllowsEditing)
            return "حالت نمایش — " + LicensePolicy.Describe(Status.State);

        return Classify(meta) switch
        {
            DrawingLicenseState.Legacy =>
                "این نقشه پیش از فعال شدن لایسنس ساخته شده و فقط‌خواندنی است.",
            DrawingLicenseState.Unverified =>
                "ثبت این نقشه با لایسنس شما تأیید نمی‌شود — متعلق به شرکت دیگری است " +
                "یا فایلش پس از ثبت دستکاری شده. فقط‌خواندنی است.",
            _ => null
        };
    }

    /// <summary>میزان تغییر نسبت به نسخه‌ی ثبت‌شده، یا <c>null</c> اگر ثبت نشده.</summary>
    public ChangeReport? Change(ProjectMetadata meta, GasNetwork network) =>
        meta.Registration is { } reg && Classify(meta) == DrawingLicenseState.Registered
            ? ChangeMeter.Measure(reg.Baseline, network)
            : null;

    /// <summary>
    /// تصمیم خروجی — هر بار با وضعیت تازه‌ی لایسنس، چون ممکن است برنامه از دیروز
    /// باز مانده و مهلت وسط کار تمام شده باشد.
    /// </summary>
    public ExportDecision DecideExport(ProjectMetadata meta, GasNetwork network)
    {
        Refresh();
        return LicensePolicy.DecideExport(Status, Classify(meta), Change(meta, network));
    }

    /// <summary>کمبودهای ثبت، پیش از نشان دادن هر پنجره‌ای.</summary>
    public IReadOnlyList<string> RegistrationProblems(
        ProjectMetadata meta, ContractorInfo contractor, GasNetwork network)
    {
        if (Status.License is not { } license) return [LicensePolicy.Describe(Status.State)];

        var problems = LicensePolicy.RegistrationProblems(
            license, meta.DrawingNumber, meta.OwnerAddress,
            contractor.Stamp, contractor.UnionStamp, network).ToList();

        if (_authority.IsNumberRegistered(meta.DrawingNumber))
            // شماره در سطر جدا: MessageBox ویندوز متن را چپ‌به‌راست می‌چیند و شماره‌ی
            // لاتین وسط جمله‌ی فارسی، با گیومه‌ها و خط‌تیره‌اش به‌هم می‌ریخت.
            problems.Add("این شماره‌ی نقشه قبلاً ثبت شده است:\n   " + meta.DrawingNumber!.Trim() +
                         "\n   هر نقشه‌ی تازه شماره‌ی تازه‌ای از نظام مهندسی لازم دارد.");
        return problems;
    }

    /// <exception cref="LicenseException">ثبت ممکن نشد؛ پیام دلیلش را می‌گوید.</exception>
    public DrawingRegistration Register(ProjectMetadata meta, ContractorInfo contractor, GasNetwork network)
    {
        var reg = _authority.Register(new RegistrationRequest(
            meta.DrawingNumber, meta.OwnerAddress, contractor.Stamp, contractor.UnionStamp, network),
            DateTime.UtcNow);

        Log.Information("Drawing registered: {Number} ({Id}), {Remaining} left",
                        reg.DrawingNumber, reg.RegistrationId, Status.Remaining);
        return reg;
    }

    /// <summary>
    /// درخواست فعال‌سازی با همه‌ی مهرهای شرکت و اتحادیه‌ای که برنامه می‌شناسد —
    /// مشخصات جاری مجری به‌علاوه‌ی همه‌ی شرکت‌های دفترچه.
    /// </summary>
    public ActivationRequest CreateRequest(
        string customerName, string? companyCode, ContractorInfo current, ContractorDirectory directory)
    {
        var stamps = new List<LicensedStamp>();

        void Add(EmbeddedImage? image, StampKind kind, string? label)
        {
            if (StampHash.Of(image) is { } hash)
                stamps.Add(new LicensedStamp(hash, kind, label));
        }

        foreach (var company in directory.Companies.Prepend(current))
        {
            string label = company.CompanyName ?? company.CompanyCode ?? "";
            Add(company.Stamp, StampKind.Company, label);
            Add(company.UnionStamp, StampKind.Union, label);
        }

        string version = typeof(LicenseService).Assembly.GetName().Version?.ToString(3) ?? "?";
        return _authority.CreateActivationRequest(customerName, companyCode, stamps, version, DateTime.UtcNow);
    }

    /// <summary>یک سطر خلاصه برای نوار وضعیت.</summary>
    public string StatusLine()
    {
        var s = Status;
        return s.State switch
        {
            LicenseState.Active =>
                $"لایسنس: {s.Remaining} نقشه · {s.DaysLeft(DateTime.UtcNow)} روز",
            LicenseState.QuotaExhausted =>
                $"لایسنس: سهمیه تمام شد · {s.DaysLeft(DateTime.UtcNow)} روز",
            LicenseState.Missing => "بدون لایسنس — حالت نمایش",
            _ => "لایسنس: " + ShortName(s.State)
        };
    }

    private static string ShortName(LicenseState state) => state switch
    {
        LicenseState.Expired => "منقضی",
        LicenseState.NotYetValid => "هنوز شروع نشده",
        LicenseState.WrongMachine => "مال دستگاه دیگر",
        LicenseState.ClockTampered => "ساعت سیستم نادرست",
        LicenseState.LedgerTampered => "اطلاعات آسیب‌دیده",
        _ => state.ToString()
    };

    /// <summary>تاریخ شمسی برای نمایش.</summary>
    public static string Jalali(DateTime utc)
    {
        var local = utc.ToLocalTime();
        var pc = new PersianCalendar();
        return string.Create(CultureInfo.InvariantCulture,
            $"{pc.GetYear(local)}/{pc.GetMonth(local):00}/{pc.GetDayOfMonth(local):00}");
    }
}
