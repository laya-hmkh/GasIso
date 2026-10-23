using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GasISO.Domain.Model;

namespace GasISO.Domain.Licensing;

/// <summary>
/// محل نگهداری وضعیت لایسنس روی دستگاه.
/// </summary>
/// <remarks>
/// جدا شده تا منطق لایسنس بدون دیسک و رجیستری تست شود. پیاده‌سازی واقعی در
/// لایه‌ی برنامه است و <b>آینه‌ی دفتر را عمداً جای دیگری</b> (رجیستری) نگه
/// می‌دارد تا پاک کردن یک پوشه هر دو را با هم پاک نکند.
/// <para>
/// دفتر، آینه و ساعت به ازای هر <b>مشتری</b> جدا نگه داشته می‌شوند: اگر روی
/// یک رایانه لایسنس شرکت دیگری نصب شود، دفتر شرکت قبلی «دستکاری‌شده» به نظر
/// نمی‌رسد — فقط دفتر دیگری است.
/// </para>
/// </remarks>
public interface ILicenseStore
{
    string? ReadLicense();
    void WriteLicense(string text);

    IReadOnlyList<string> ReadLedger(Guid customerId);
    void AppendLedger(Guid customerId, string line);

    string? ReadMirror(Guid customerId);
    void WriteMirror(Guid customerId, string text);

    string? ReadClock(Guid customerId);
    void WriteClock(Guid customerId, string text);
}

/// <summary>آنچه برای ثبت یک نقشه (مصرف یک توکن) لازم است.</summary>
public sealed record RegistrationRequest(
    string? DrawingNumber,
    string? OwnerAddress,
    EmbeddedImage? CompanyStamp,
    EmbeddedImage? UnionStamp,
    GasNetwork Network);

/// <summary>آنچه پس از ثبت منجمد می‌شود، آن‌طور که الان در سند هست.</summary>
/// <param name="UnionStamp">
/// مهر اتحادیه هم منجمد است: وگرنه عوض کردن تصویرش داخل فایل، برگه‌ی ثبت‌شده
/// را با مهری چاپ می‌کرد که هنگام ثبت در لایسنس سنجیده نشده بود.
/// </param>
public sealed record DrawingIdentity(
    string? DrawingNumber, string? OwnerAddress, EmbeddedImage? CompanyStamp,
    EmbeddedImage? UnionStamp = null);

/// <summary>
/// مرجع لایسنس — تنها جایی که برنامه از آن می‌پرسد «مجاز است؟» و «توکن کم کن».
/// </summary>
/// <remarks>
/// <b>این رابط مرز گام ۱ و گام ۲ است.</b> گام ۱ (<see cref="OfflineLicenseAuthority"/>)
/// همه‌چیز را محلی نگه می‌دارد. گام ۲ همین رابط را با سرور پیاده می‌کند؛ رابط
/// کاربری، سنجه‌ی ۵۰٪ و قفل فیلدها دست نمی‌خورند.
/// </remarks>
public interface ILicenseAuthority
{
    /// <summary>آخرین وضعیت سنجیده‌شده.</summary>
    LicenseStatus Status { get; }

    /// <summary>سنجش دوباره‌ی وضعیت — هنگام راه‌اندازی و پیش از هر تصمیم مهم.</summary>
    LicenseStatus Refresh(DateTime nowUtc);

    /// <summary>نصب یک فایل لایسنس تازه.</summary>
    /// <exception cref="LicenseException">لایسنس معتبر نیست یا مال این دستگاه نیست.</exception>
    LicenseStatus Install(string licenseText, DateTime nowUtc);

    /// <summary>جایگاه یک نقشه نسبت به لایسنس.</summary>
    /// <param name="createdUnderCustomer">
    /// نشانی که هنگام ساخت نقشه زیر لایسنس روی سند می‌نشیند. نبودش (و نبودِ
    /// ثبت) یعنی نقشه پیش از لایسنس ساخته شده.
    /// </param>
    DrawingLicenseState Classify(
        DrawingRegistration? registration, Guid? createdUnderCustomer, DrawingIdentity current);

    /// <summary>ثبت نقشه و مصرف یک توکن.</summary>
    /// <exception cref="LicenseException">ثبت ممکن نیست؛ پیام دلیلش را می‌گوید.</exception>
    DrawingRegistration Register(RegistrationRequest request, DateTime nowUtc);

    /// <summary>ساخت درخواست فعال‌سازی برای فرستادن به صاحب نرم‌افزار.</summary>
    ActivationRequest CreateActivationRequest(
        string customerName, string? companyCode, IEnumerable<LicensedStamp> stamps,
        string? appVersion, DateTime nowUtc);
}

/// <summary>
/// گام ۱: مرجع لایسنس کاملاً آفلاین.
/// </summary>
/// <remarks>
/// <b>حد این پیاده‌سازی را باید صادقانه دانست.</b> امضای ECDSA جلوی <b>ساختن</b>
/// لایسنس جعلی را می‌گیرد — کلید خصوصی هرگز در برنامه نیست. ولی کلید MAC دفتر و
/// مُهر نقشه‌ها از رازی مشتق می‌شود که داخل برنامه است؛ کسی که برنامه را مهندسی
/// معکوس کند می‌تواند دفتر را بازنویسی کند. این محدودیت پذیرفته‌شده‌ی حالت آفلاین
/// است و سرور گام ۲ آن را می‌بندد.
/// </remarks>
public sealed class OfflineLicenseAuthority : ILicenseAuthority
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly ECDsa _publicKey;
    private readonly string _machineId;
    private readonly ILicenseStore _store;
    private readonly byte[] _secret;

    /// <param name="publicKey">کلید عمومی صاحب نرم‌افزار — تنها کلیدی که برنامه دارد.</param>
    /// <param name="machineId">اثرانگشت دستگاه جاری (<see cref="MachineFingerprint.Id"/>).</param>
    /// <param name="secret">راز برنامه برای مشتق کردن کلیدهای MAC.</param>
    public OfflineLicenseAuthority(ECDsa publicKey, string machineId, ILicenseStore store, byte[] secret)
    {
        _publicKey = publicKey;
        _machineId = machineId;
        _store = store;
        _secret = secret;
        Status = LicenseStatus.Missing();
    }

    public LicenseStatus Status { get; private set; }

    public string MachineId => _machineId;

    // ==================== کلیدها ====================

    /// <summary>کلید دفتر، آینه و ساعت — به ازای هر مشتری.</summary>
    private byte[] StateKey(Guid customerId) =>
        HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes("state|" + customerId.ToString("N")));

    /// <summary>
    /// کلید مُهر ثبت نقشه — از شناسه‌ی <b>مشتری</b>، نه دستگاه و نه لایسنس، تا
    /// نقشه‌های ثبت‌شده پس از تمدید ماهانه و انتقال دستگاه معتبر بمانند.
    /// </summary>
    private byte[] SealKey(Guid customerId) =>
        HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes("seal|" + customerId.ToString("N")));

    // ==================== وضعیت ====================

    /// <remarks>
    /// <b>هرگز استثنا نمی‌دهد.</b> این متد هنگام راه‌اندازی برنامه صدا زده
    /// می‌شود؛ خطای خواندن دیسک یا رجیستری نباید برنامه را از باز شدن بیندازد.
    /// خطا به یک وضعیت غیرفعال تبدیل می‌شود و متن واقعی‌اش در
    /// <see cref="LicenseStatus.Detail"/> می‌ماند تا پشتیبانی بفهمد چه شده.
    /// </remarks>
    public LicenseStatus Refresh(DateTime nowUtc)
    {
        string? text;
        try
        {
            text = _store.ReadLicense();
        }
        catch (LicenseException ex)
        {
            return Status = LicenseStatus.Missing(ex.Message);
        }

        if (string.IsNullOrWhiteSpace(text))
            return Status = LicenseStatus.Missing();

        License license;
        try
        {
            license = LicenseCodec.Read(text, _publicKey);
        }
        catch (LicenseException ex)
        {
            return Status = LicenseStatus.Missing(ex.Message);
        }

        try
        {
            return Status = Evaluate(license, nowUtc, persistClock: true);
        }
        catch (LicenseException ex)
        {
            // دفتر یا ساعت خوانده یا نوشته نشد. «دستکاری» نیست، ولی تا وقتی
            // نمی‌شود سهمیه را شمرد، نمی‌شود ثبت را هم اجازه داد.
            return Status = new LicenseStatus(LicenseState.LedgerTampered, license, 0, ex.Message);
        }
    }

    public LicenseStatus Install(string licenseText, DateTime nowUtc)
    {
        var license = LicenseCodec.Read(licenseText, _publicKey);

        if (!MachineFingerprint.Matches(license.MachineId, _machineId))
            throw new LicenseException(LicensePolicy.Describe(LicenseState.WrongMachine));

        // پیش از نوشتن روی دیسک سنجیده می‌شود: لایسنسی که همین الان منقضی است
        // یا ساعت سیستم با آن نمی‌خواند، نباید جای لایسنس سالم قبلی را بگیرد.
        var status = Evaluate(license, nowUtc, persistClock: false);
        if (status.State is LicenseState.Expired or LicenseState.ClockTampered or LicenseState.LedgerTampered)
            throw new LicenseException(LicensePolicy.Describe(status.State));

        _store.WriteLicense(licenseText);
        return Refresh(nowUtc);
    }

    private LicenseStatus Evaluate(License license, DateTime nowUtc, bool persistClock)
    {
        if (!MachineFingerprint.Matches(license.MachineId, _machineId))
            return new(LicenseState.WrongMachine, license, 0);

        var key = StateKey(license.CustomerId);

        // ---- دفتر و آینه ----
        var ledger = UsageLedger.Load(_store.ReadLedger(license.CustomerId), key);
        int used = ledger.CountFor(license.LicenseId);

        if (!ledger.IsIntact)
            return new(LicenseState.LedgerTampered, license, used);

        // آینه‌ای که نیست ولی دفتر ردیف دارد، دستکاری شمرده می‌شود — نه اینکه
        // بی‌صدا از نو ساخته شود. وگرنه «برگرداندن دفتر قدیمی + پاک کردن آینه»
        // سهمیه را پس می‌داد و آینه بی‌فایده می‌شد. تنها راه دور زدنش پاک کردن
        // همه‌چیز با هم است، که همان محدودیت پذیرفته‌شده‌ی گام ۱ است.
        if (!TryReadJson<LedgerMirror>(_store.ReadMirror(license.CustomerId), out var mirror))
            return new(LicenseState.LedgerTampered, license, used);

        if (mirror is null
                ? ledger.Entries.Count > 0
                : !mirror.IsAuthentic(key) || !mirror.IsConsistentWith(ledger))
            return new(LicenseState.LedgerTampered, license, used);

        // ---- ساعت ----
        // «آخرین زمان دیده‌شده» فقط از فایل ساعت نیست: زمان صدور لایسنس و زمان
        // آخرین ثبت دفتر هم کف آن‌اند. پس پاک کردن فایل ساعت و عقب کشیدن ساعت،
        // از هیچ‌کدام از این دو عقب‌تر نمی‌برد.
        if (!TryReadJson<ClockRecord>(_store.ReadClock(license.CustomerId), out var clock) ||
            (clock is not null && !clock.IsAuthentic(key)))
            return new(LicenseState.ClockTampered, license, used);

        var floor = license.IssuedAtUtc;
        if (clock is not null && clock.LastSeenUtc > floor) floor = clock.LastSeenUtc;
        if (ledger.Entries.Count > 0 && ledger.Entries[^1].AtUtc > floor) floor = ledger.Entries[^1].AtUtc;

        if (nowUtc < floor - ClockRecord.Tolerance)
            return new(LicenseState.ClockTampered, license, used);

        if (persistClock)
        {
            var next = (clock ?? ClockRecord.Create(floor, key)).Advance(nowUtc, key);
            if (!ReferenceEquals(next, clock))
                _store.WriteClock(license.CustomerId, JsonSerializer.Serialize(next, Options));
        }

        // ---- بازه و سهمیه ----
        if (nowUtc < license.ValidFromUtc - ClockRecord.Tolerance)
            return new(LicenseState.NotYetValid, license, used);

        if (nowUtc >= license.ValidUntilUtc)
            return new(LicenseState.Expired, license, used);

        if (used >= license.DrawingQuota)
            return new(LicenseState.QuotaExhausted, license, used);

        return new(LicenseState.Active, license, used);
    }

    // ==================== نقشه‌ها ====================

    public DrawingLicenseState Classify(
        DrawingRegistration? registration, Guid? createdUnderCustomer, DrawingIdentity current)
    {
        if (registration is null)
            return createdUnderCustomer is null ? DrawingLicenseState.Legacy : DrawingLicenseState.Unregistered;

        var license = Status.License;
        if (license is null || registration.CustomerId != license.CustomerId)
            return DrawingLicenseState.Unverified;

        if (!registration.HasValidSeal(SealKey(license.CustomerId)))
            return DrawingLicenseState.Unverified;

        // مُهر از گواهی ثبت محافظت می‌کند، ولی فیلدهای منجمد یک نسخه هم در خود
        // سند دارند که چاپ می‌شود. اگر کسی آن نسخه را در ویرایشگر متن عوض کند،
        // گواهی سالم می‌ماند ولی برگه چیز دیگری نشان می‌دهد — پس باید یکی باشند.
        bool same =
            string.Equals(current.DrawingNumber?.Trim(), registration.DrawingNumber, StringComparison.Ordinal) &&
            string.Equals(current.OwnerAddress?.Trim(), registration.OwnerAddress, StringComparison.Ordinal) &&
            string.Equals(StampHash.Of(current.CompanyStamp), registration.CompanyStampSha256, StringComparison.Ordinal) &&
            string.Equals(StampHash.Of(current.UnionStamp), registration.UnionStampSha256, StringComparison.Ordinal);

        return same ? DrawingLicenseState.Registered : DrawingLicenseState.Unverified;
    }

    /// <summary>
    /// آیا این شماره‌ی نقشه قبلاً از لایسنس‌های این مشتری روی این دستگاه ثبت شده؟
    /// </summary>
    /// <remarks>
    /// <see cref="Register"/> خودش هم می‌سنجد؛ این برای گفتنِ زودتر است — پیش از
    /// اینکه کاربر مسیر PDF را انتخاب و ثبت را تأیید کند و تازه بشنود نمی‌شود.
    /// </remarks>
    public bool IsNumberRegistered(string? drawingNumber)
    {
        if (string.IsNullOrWhiteSpace(drawingNumber) || Status.License is not { } license) return false;
        try
        {
            return UsageLedger.Load(_store.ReadLedger(license.CustomerId), StateKey(license.CustomerId))
                              .ContainsNumber(drawingNumber.Trim());
        }
        catch (LicenseException)
        {
            return false;   // خطای خواندن را خودِ Register با پیام درست گزارش می‌کند
        }
    }

    public DrawingRegistration Register(RegistrationRequest request, DateTime nowUtc)
    {
        var status = Refresh(nowUtc);
        if (!status.CanRegister || status.License is not { } license)
            throw new LicenseException(LicensePolicy.Describe(status.State));

        var problems = LicensePolicy.RegistrationProblems(
            license, request.DrawingNumber, request.OwnerAddress,
            request.CompanyStamp, request.UnionStamp, request.Network);
        if (problems.Count > 0)
            throw new LicenseException(string.Join("\n", problems));

        var key = StateKey(license.CustomerId);
        var ledger = UsageLedger.Load(_store.ReadLedger(license.CustomerId), key);
        string number = request.DrawingNumber!.Trim();

        // شماره‌ی نظام مهندسی مال یک پروژه است. ثبت دوباره‌اش یعنی همان پروژه
        // دو توکن خورده یا یک شماره برای دو ساختمان به کار رفته — هر دو خطاست.
        if (ledger.ContainsNumber(number))
            // شماره در سطر جدا: MessageBox ویندوز متن را چپ‌به‌راست می‌چیند و شماره‌ی
            // لاتین وسط جمله‌ی فارسی، با گیومه‌ها و خط‌تیره‌اش به‌هم می‌ریخت.
            throw new LicenseException(
                "این شماره‌ی نقشه قبلاً ثبت شده است:\n" + number + "\n" +
                "هر نقشه‌ی تازه شماره‌ی تازه‌ای از نظام مهندسی لازم دارد.");

        var registration = new DrawingRegistration
        {
            RegistrationId = Guid.NewGuid(),
            LicenseId = license.LicenseId,
            CustomerId = license.CustomerId,
            DrawingNumber = number,
            OwnerAddress = request.OwnerAddress!.Trim(),
            CompanyStampSha256 = StampHash.Of(request.CompanyStamp)!,
            UnionStampSha256 = StampHash.Of(request.UnionStamp),
            RegisteredAtUtc = nowUtc,
            Baseline = DrawingBaseline.Capture(request.Network)
        };
        registration.Seal = registration.ComputeSeal(SealKey(license.CustomerId));

        // ترتیب نوشتن عمدی است: اول دفتر، بعد آینه. اگر برنامه میان این دو بسته
        // شود، دفتر یک ردیف از آینه جلوتر است — که سازگار شمرده می‌شود. ترتیب
        // برعکس، بسته شدن ناگهانی را «دستکاری» نشان می‌داد.
        _store.AppendLedger(license.CustomerId,
            ledger.Append(license.LicenseId, registration.RegistrationId, number, nowUtc));
        _store.WriteMirror(license.CustomerId,
            JsonSerializer.Serialize(LedgerMirror.Of(ledger, key), Options));

        Refresh(nowUtc);
        return registration;
    }

    public ActivationRequest CreateActivationRequest(
        string customerName, string? companyCode, IEnumerable<LicensedStamp> stamps,
        string? appVersion, DateTime nowUtc) => new()
    {
        MachineId = _machineId,
        CustomerName = customerName.Trim(),
        CompanyCode = string.IsNullOrWhiteSpace(companyCode) ? null : companyCode.Trim(),
        // در تمدید و انتقال، شناسه‌ی مشتری قبلی همراه درخواست می‌رود تا ثبت‌های
        // پیشین معتبر بمانند.
        CustomerId = Status.License?.CustomerId,
        Stamps = stamps.DistinctBy(s => (s.Kind, s.Sha256)).ToList(),
        RequestedAtUtc = nowUtc,
        AppVersion = appVersion
    };

    /// <summary>
    /// خواندن یک رکورد کوچک. «نبودن» و «خراب بودن» عمداً از هم جدا می‌شوند.
    /// </summary>
    /// <returns>
    /// <c>false</c> اگر متن هست ولی خوانده نمی‌شود — که دستکاری است، نه نبودن.
    /// <c>true</c> با <paramref name="value"/> تهی یعنی اصلاً نبود.
    /// </returns>
    private static bool TryReadJson<T>(string? text, out T? value) where T : class
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        try
        {
            value = JsonSerializer.Deserialize<T>(text, Options);
            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
