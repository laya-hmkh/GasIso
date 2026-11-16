using System.Globalization;
using GasISO.App.Localization;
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
    /// نقش «شرکت» جدا در <see cref="ReadOnlyReason"/> سنجیده می‌شود.
    /// تمام شدن <b>توکن‌ها</b> جلوی ویرایش نقشه‌های ثبت‌شده را نمی‌گیرد — هنوز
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
    /// <param name="localized">
    /// متن به زبان جاری رابط (برای نوار پنجره‌ی اصلی و نوار وضعیت)؛ وگرنه فارسی،
    /// برای دیالوگ‌ها که همیشه فارسی‌اند.
    /// </param>
    public string? ReadOnlyReason(ProjectMetadata meta, bool localized = false)
    {
        if (!LicenseAllowsEditing)
            return localized
                ? Loc.T("License.ViewMode", Loc.T("License.Describe." + Status.State))
                : "حالت نمایش — " + LicensePolicy.Describe(Status.State);

        switch (Classify(meta))
        {
            case DrawingLicenseState.Legacy:
                return localized
                    ? Loc.T("License.ReadOnly.Legacy")
                    : "این نقشه پیش از فعال شدن لایسنس ساخته شده و فقط‌خواندنی است.";

            case DrawingLicenseState.Unverified:
                return localized ? Loc.T("License.ReadOnly.Unverified") : LicensePolicy.UnverifiedReason;

            case DrawingLicenseState.Received:
            {
                // نقشه‌ی شرکت دیگر: ترسیم و مشخصاتش قفل است؛ فقط مهر نقش‌های خودم.
                string owner = OwnerName(meta);
                var kinds = StampableKinds(meta);
                string roles = string.Join(" و ", kinds.Select(k => StampRoles.Name(k)));
                if (localized)
                    return kinds.Count > 0
                        ? Loc.T("License.ReadOnly.Received", owner, roles)
                        : Loc.T("License.ReadOnly.ReceivedViewOnly", owner);
                return kinds.Count > 0
                    ? $"این نقشه را «{owner}» ثبت کرده است. نقشه و مشخصاتش قفل است؛ " +
                      $"فقط می‌توانید مهر {roles} را بزنید (مشخصات ‹ زدن مهر)."
                    : $"این نقشه را «{owner}» ثبت کرده است و فقط برای دیدن و چاپ باز شده.";
            }
        }

        // کشیدن و ویرایش نقشه با نقش شرکت یا بازرس؛ اتحادیه فقط مهر می‌زند.
        if (Status.License is { CanDraw: false } license)
            return localized
                ? Loc.T("License.ReadOnly.NoCompany", StampRoles.Describe(license.Roles))
                : LicensePolicy.NoDrawRole(license);

        return null;
    }

    /// <summary>نام ثبت‌کننده‌ی نقشه، برای پیام‌ها.</summary>
    public static string OwnerName(ProjectMetadata meta) =>
        meta.Registration?.CustomerName is { Length: > 0 } n ? n
        : meta.Contractor?.CompanyName is { Length: > 0 } c ? c
        : "شرکت دیگری";

    /// <summary>
    /// مهرهایی که این لایسنس هنوز می‌تواند روی این نقشه بزند: نقش‌های لایسنس در
    /// جاهای خالی — از جمله مهر شرکت روی نقشه‌ای که بازرس طراحی و ثبت کرده.
    /// نقشه‌ی ثبت‌نشده هیچ.
    /// </summary>
    public IReadOnlyList<StampKind> StampableKinds(ProjectMetadata meta)
    {
        if (Status.License is not { } license || !Status.CanReExport) return [];
        if (meta.Registration is not { } reg) return [];
        if (Classify(meta) is not (DrawingLicenseState.Registered or DrawingLicenseState.Received)) return [];

        return [.. new[] { StampKind.Company, StampKind.Inspector, StampKind.Union }
            .Where(k => license.HasRole(k) && reg.EndorsementOf(k) is null)];
    }

    /// <summary>آیا زدن مهر روی این نقشه یک توکن تازه می‌خواهد؟</summary>
    public bool EndorsementCostsToken(ProjectMetadata meta) =>
        meta.Registration is not { } reg || _authority.EndorsementCostsToken(reg);

    /// <summary>
    /// زدن مهر روی نقشه‌ی ثبت‌شده یا دریافتی؛ رکورد و تصویر مهر به سند اضافه می‌شوند.
    /// </summary>
    /// <exception cref="LicenseException">زدن این مهر مجاز نیست؛ پیام دلیلش را می‌گوید.</exception>
    public void Endorse(ProjectMetadata meta, StampKind kind, EmbeddedImage stamp,
                        string? inspectorName = null, string? inspectorCode = null)
    {
        if (meta.Registration is not { } reg)
            throw new LicenseException("این نقشه هنوز ثبت نشده است؛ مهر روی نقشه‌ی ثبت‌شده زده می‌شود.");

        string? name = string.IsNullOrWhiteSpace(inspectorName) ? null : inspectorName.Trim();
        string? code = string.IsNullOrWhiteSpace(inspectorCode) ? null : inspectorCode.Trim();
        string? details = kind == StampKind.Inspector ? StampEndorsement.InspectorDetails(name, code) : null;

        var endorsement = _authority.Endorse(reg, kind, stamp, details, DateTime.UtcNow);

        reg.Endorsements.Add(endorsement);
        switch (kind)
        {
            case StampKind.Inspector:
                meta.InspectorStamp = stamp.Copy();
                meta.InspectorName = name;
                meta.InspectorCode = code;
                break;
            case StampKind.Company:
                // نقشه‌ی بازرس: مهر شرکت مجری در برش منجمد مجری می‌نشیند و همان‌جا چاپ می‌شود.
                meta.Contractor ??= new ContractorInfo();
                meta.Contractor.Stamp = stamp.Copy();
                break;
            default:
                meta.UnionStamp = stamp.Copy();
                break;
        }

        Log.Information("Stamp {Kind} endorsed on {Number} ({Id}), {Remaining} left",
                        kind, reg.DrawingNumber, reg.RegistrationId, Status.Remaining);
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

    /// <summary>کمبودهای ثبت، پیش از نشان دادن هر پنجره‌ای — فقط آنچه جلوی ثبت را می‌گیرد.</summary>
    public IReadOnlyList<string> RegistrationProblems(ProjectMetadata meta, GasNetwork network)
    {
        if (Status.License is not { } license) return [LicensePolicy.Describe(Status.State)];

        var problems = LicensePolicy.RegistrationProblems(
            license, meta.DrawingNumber, meta.OwnerAddress, null, network).ToList();

        if (_authority.IsNumberRegistered(meta.DrawingNumber))
            // شماره در سطر جدا: MessageBox ویندوز متن را چپ‌به‌راست می‌چیند و شماره‌ی
            // لاتین وسط جمله‌ی فارسی، با گیومه‌ها و خط‌تیره‌اش به‌هم می‌ریخت.
            problems.Add("این شماره‌ی نقشه قبلاً ثبت شده است:\n   " + meta.DrawingNumber!.Trim() +
                         "\n   هر نقشه‌ی تازه شماره‌ی تازه‌ای از نظام مهندسی لازم دارد.");
        return problems;
    }

    /// <summary>
    /// مهرهای طراح برای پنجره‌ی ثبت، هر تصویر یک بار. کسی که برای چند شرکت (یا چند بازرس)
    /// نقشه می‌کشد، برای هر نقشه یکی را برمی‌گزیند (درخواست کارفرما، ۱۴۰۵/۰۸/۱۶).
    /// </summary>
    /// <remarks>
    /// شرکت: اول شرکت جاری «مشخصات مجری»، بعد دفترچه‌ی شرکت‌ها، بعد مهرهای شرکتِ «مهرهای
    /// من». بازرسِ طراح: مهرهای بازرسِ «مهرهای من» با نام و کد هر کدام.
    /// <para>
    /// مهرهای لایسنس اول می‌آیند و اولی پیش‌فرض است. مهرهای بارگذاری‌شده‌ای که هنوز در
    /// لایسنس نیستند هم با <see cref="DesignerChoice.Licensed"/> = false در آخر فهرست
    /// می‌آیند تا پنجره‌ی ثبت آن‌ها را خاکستری نشان دهد — وگرنه کاربر نمی‌فهمید مهرش کجا
    /// رفته (مثل «زدن مهر…»؛ ۱۴۰۵/۰۸/۱۸). زدنشان همچنان ممکن نیست.
    /// </para>
    /// </remarks>
    public IReadOnlyList<DesignerChoice> DesignerChoices(
        ContractorInfo contractor, ContractorDirectory directory, OwnStampBook own)
    {
        if (Status.License is not { CanDraw: true } license) return [];
        var kind = license.DesignerKind;
        bool Licensed(EmbeddedImage image) => license.AllowsStamp(StampHash.Of(image), kind);

        IEnumerable<DesignerChoice> all = kind == StampKind.Company
            ? directory.Companies.Prepend(contractor)
                .Where(c => !c.Stamp.IsEmpty)
                .Select(c => new DesignerChoice(kind, c.Stamp,
                    CompanyLabel(c), ReferenceEquals(c, contractor) ? null : c, null, null, Licensed(c.Stamp)))
                .Concat(own.Of(kind).Where(o => !o.Image.IsEmpty)
                    .Select(o => new DesignerChoice(kind, o.Image, o.Label ?? "مهر شرکت", null, null, null,
                                                    Licensed(o.Image))))
            : own.Of(kind).Where(o => !o.Image.IsEmpty)
                .Select(o => new DesignerChoice(kind, o.Image,
                    Trimmed(o.InspectorName) ?? o.Label ?? "مهر بازرس", null,
                    Trimmed(o.InspectorName), Trimmed(o.InspectorCode), Licensed(o.Image)));

        // OrderBy پایدار است: ترتیب هر گروه همان می‌ماند، فقط مهرهای لایسنس جلو می‌آیند.
        return [.. all.DistinctBy(c => StampHash.Of(c.Image)).OrderBy(c => c.Licensed ? 0 : 1)];
    }

    private static string CompanyLabel(ContractorInfo c) =>
        Trimmed(c.CompanyName) is { } name
            ? Trimmed(c.CompanyCode) is { } code ? $"{name} (کد {code})" : name
            : Trimmed(c.CompanyCode) ?? "شرکت";

    /// <summary>
    /// تذکرهای ثبت که جلوی کار را نمی‌گیرند — وقتی هیچ مهر طراحی در لایسنس برای انتخاب نیست.
    /// </summary>
    public IReadOnlyList<string> RegistrationNotes(
        ContractorInfo contractor, OwnStampBook own, IReadOnlyList<DesignerChoice> choices)
    {
        if (Status.License is not { } license || choices.Any(c => c.Licensed)) return [];
        var company = own.Of(StampKind.Company).FirstOrDefault()?.Image ?? contractor.Stamp;
        var inspector = own.Of(StampKind.Inspector).FirstOrDefault()?.Image;
        return LicensePolicy.RegistrationNotes(license, company, inspector);
    }

    private static string? Trimmed(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>
    /// ثبت نقشه با مهر طراحِ انتخاب‌شده (شرکت، یا بازرسی که خودش طراحی می‌کند) — یک توکن.
    /// بی‌انتخاب (هیچ مهری در لایسنس نیست) نقشه بی‌مهر طراح ثبت و مهر بعداً زده می‌شود.
    /// </summary>
    /// <remarks>
    /// موقعیت و کروکی هم زیر مُهر ثبت می‌روند. مهرهای دیگر جدا و پس از ثبت زده
    /// می‌شوند (<see cref="Endorse"/>) — برای همین مشتری رایگان، چون توکن این نقشه را داده.
    /// <para>
    /// ثبت بازرس: مهر و نام و کدش همین‌جا روی سند می‌نشینند — نام و کدِ خود مهر، وگرنه
    /// «مشخصات پروژه». مهر شرکت را شرکت مجری بعداً با لایسنس خودش می‌زند.
    /// </para>
    /// </remarks>
    /// <exception cref="LicenseException">ثبت ممکن نشد؛ پیام دلیلش را می‌گوید.</exception>
    public DrawingRegistration Register(ProjectMetadata meta, GasNetwork network, DesignerChoice? choice)
    {
        if (choice is { Licensed: false }) choice = null;   // مهر خاکستری = ثبت بی‌مهر طراح
        bool inspector = choice is { Kind: StampKind.Inspector };
        string? name = inspector ? choice!.InspectorName ?? Trimmed(meta.InspectorName) : null;
        string? code = inspector ? choice!.InspectorCode ?? Trimmed(meta.InspectorCode) : null;

        var reg = _authority.Register(new RegistrationRequest(
            meta.DrawingNumber, meta.OwnerAddress, meta.Location, meta.SiteSketch,
            choice is { Kind: StampKind.Company } ? choice.Image : null, network,
            inspector ? choice!.Image : null,
            inspector ? StampEndorsement.InspectorDetails(name, code) : null),
            DateTime.UtcNow);

        if (inspector && reg.EndorsementOf(StampKind.Inspector) is not null)
        {
            meta.InspectorStamp = choice!.Image.Copy();
            meta.InspectorName = name;
            meta.InspectorCode = code;
        }

        Log.Information("Drawing registered: {Number} ({Id}), {Remaining} left",
                        reg.DrawingNumber, reg.RegistrationId, Status.Remaining);
        return reg;
    }

    /// <summary>
    /// درخواست فعال‌سازی: نقش‌های خواسته‌شده و مهرهای هر نقش — مهرهای شرکت از
    /// مشخصات مجری و دفترچه‌ی شرکت‌ها، مهرهای بازرس و اتحادیه از «مهرهای من».
    /// </summary>
    public ActivationRequest CreateRequest(
        string customerName, string? companyCode, LicenseRole roles,
        ContractorInfo current, ContractorDirectory directory, OwnStampBook own)
    {
        string version = typeof(LicenseService).Assembly.GetName().Version?.ToString(3) ?? "?";
        return _authority.CreateActivationRequest(customerName, companyCode, roles,
            AvailableStamps(roles, current, directory, own), version, DateTime.UtcNow);
    }

    /// <summary>مهرهایی که این رایانه برای نقش‌های داده‌شده می‌شناسد.</summary>
    public static List<LicensedStamp> AvailableStamps(
        LicenseRole roles, ContractorInfo current, ContractorDirectory directory, OwnStampBook own)
    {
        var stamps = new List<LicensedStamp>();

        void Add(EmbeddedImage? image, StampKind kind, string? label)
        {
            if (roles.HasFlag(StampRoles.RoleOf(kind)) && StampHash.Of(image) is { } hash)
                stamps.Add(new LicensedStamp(hash, kind, label));
        }

        foreach (var company in directory.Companies.Prepend(current))
            Add(company.Stamp, StampKind.Company, company.CompanyName ?? company.CompanyCode ?? "");

        // اتحادیه فقط یک مهر دارد (کارفرما، ۱۴۰۵/۰۸/۱۶)؛ شرکت و بازرس هر چند تا.
        foreach (var stamp in own.Stamps.Where(o => o.Kind != StampKind.Union).Concat(own.Of(StampKind.Union).Take(1)))
            Add(stamp.Image, stamp.Kind, stamp.Label ?? stamp.InspectorName);

        return [.. stamps.DistinctBy(s => (s.Kind, s.Sha256))];
    }

    /// <summary>
    /// آیا لایسنس نصب‌شده نقش این مهر را دارد؟ بی‌لایسنس آری. بارگذاری مهر همیشه آزاد
    /// است — مهر نقش تازه با درخواست بعدی (تمدید) فرستاده می‌شود؛ <i>زدنش</i> فقط با
    /// نقش و مهرِ ثبت‌شده در لایسنس ممکن است.
    /// </summary>
    public bool LicenseHasRoleOf(StampKind kind) =>
        Status.License is not { } license || license.HasRole(kind);

    /// <summary>یک سطر خلاصه برای نوار وضعیت، به زبان جاری رابط.</summary>
    public string StatusLine()
    {
        var s = Status;
        return s.State switch
        {
            LicenseState.Active =>
                Loc.T("License.Status.Active", s.Remaining, s.DaysLeft(DateTime.UtcNow)),
            LicenseState.QuotaExhausted =>
                Loc.T("License.Status.QuotaExhausted", s.DaysLeft(DateTime.UtcNow)),
            LicenseState.Missing => Loc.T("License.Status.Missing"),
            _ => Loc.T("License.Status.Other", Loc.T("License.Short." + s.State))
        };
    }

    /// <summary>
    /// وضعیت نقشه‌ی ثبت‌شده برای نوار وضعیت — با درصد تغییر و سقفش، تا کاربر
    /// پیش از رسیدن به خروجی ببیند به ۵۰٪ نزدیک می‌شود.
    /// </summary>
    public string? DrawingLine(ProjectMetadata meta, GasNetwork network)
    {
        if (meta.Registration is not { } reg) return null;
        string line = Loc.T("License.Registered", Bidi.Ltr(reg.DrawingNumber)) + " · " +
                      Loc.T("License.Stamps", string.Join(Loc.T("List.Separator"),
                          reg.Endorsements.Select(e => Loc.T("Stamp.Kind." + e.Kind))));
        return Change(meta, network) is { } c
            ? line + " · " + Loc.T("License.Change", c.Percent, (int)(ChangeMeter.Limit * 100))
            : line;
    }

    /// <summary>تاریخ شمسی برای نمایش.</summary>
    public static string Jalali(DateTime utc)
    {
        var local = utc.ToLocalTime();
        var pc = new PersianCalendar();
        return string.Create(CultureInfo.InvariantCulture,
            $"{pc.GetYear(local)}/{pc.GetMonth(local):00}/{pc.GetDayOfMonth(local):00}");
    }
}

/// <summary>
/// یکی از مهرهایی که طراح می‌تواند نقشه را با آن ثبت کند.
/// </summary>
/// <param name="Company">
/// شرکتِ دفترچه که مشخصاتش (نام، کد، مدیرعامل…) همراه این مهر روی برگه می‌آید؛
/// <c>null</c> = مشخصات مجری جاری.
/// </param>
/// <param name="Licensed">
/// در لایسنس هست و می‌شود با آن ثبت کرد؛ false = بارگذاری شده ولی هنوز با درخواست تمدید
/// به لایسنس نیامده — فقط برای نمایش خاکستری.
/// </param>
public sealed record DesignerChoice(
    StampKind Kind, EmbeddedImage Image, string Label, ContractorInfo? Company,
    string? InspectorName, string? InspectorCode, bool Licensed = true);
