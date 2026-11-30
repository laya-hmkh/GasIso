using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GasISO.Domain.Licensing;

/// <summary>یک ردیف دفتر مصرف: ثبت یک نقشه.</summary>
public sealed record LedgerEntry(
    int Seq, Guid LicenseId, Guid RegistrationId, string DrawingNumber,
    DateTime AtUtc, string PrevMac, string Mac);

/// <summary>
/// دفتر مصرف توکن‌ها — فقط افزودنی، با زنجیره‌ی MAC.
/// </summary>
/// <remarks>
/// هر ردیف MAC ردیف قبلی را در خود دارد، پس نمی‌شود ردیفی را از وسط برداشت یا
/// ویرایش کرد بی‌آنکه زنجیره بشکند. کلید MAC به دستگاه گره خورده است، پس دفتر
/// یک دستگاه روی دستگاه دیگر معتبر نیست.
/// <para>
/// <b>آنچه این دفتر جلویش را نمی‌گیرد:</b> پاک کردن کل دفتر یا برگرداندن
/// نسخه‌ی قدیمی‌اش. برای همین یک «آینه» از سر زنجیره جای دیگری نگه داشته می‌شود
/// (<see cref="LedgerMirror"/>). آینه‌ای که از دفتر جلوتر است یعنی دفتر به عقب
/// برگردانده شده. حذف هر دو با هم را در گام ۱ نمی‌شود گرفت — این محدودیت
/// پذیرفته‌شده‌ی حالت آفلاین است و سرورِ گام ۲ آن را می‌بندد.
/// </para>
/// </remarks>
public sealed class UsageLedger
{
    /// <summary>MAC «ردیف صفرم» — پیش از اولین ثبت.</summary>
    public const string Genesis = "genesis";

    private static readonly JsonSerializerOptions LineOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly byte[] _key;
    private readonly List<LedgerEntry> _entries;

    private UsageLedger(byte[] key, List<LedgerEntry> entries, bool intact)
    {
        _key = key;
        _entries = entries;
        IsIntact = intact;
    }

    public IReadOnlyList<LedgerEntry> Entries => _entries;

    /// <summary>آیا زنجیره سالم خوانده شد؟</summary>
    public bool IsIntact { get; }

    /// <summary>MAC آخرین ردیف — همان چیزی که آینه نگه می‌دارد.</summary>
    public string Head => _entries.Count == 0 ? Genesis : _entries[^1].Mac;

    public static UsageLedger Empty(byte[] key) => new(key, [], intact: true);

    /// <summary>
    /// خواندن دفتر از سطرهای ذخیره‌شده و سنجش زنجیره.
    /// </summary>
    /// <remarks>
    /// دفتر آسیب‌دیده استثنا نمی‌دهد: <see cref="IsIntact"/> نادرست می‌شود و
    /// تصمیم با سیاست لایسنس است. یک سطر خراب نباید برنامه را از کار بیندازد.
    /// </remarks>
    public static UsageLedger Load(IEnumerable<string> lines, byte[] key)
    {
        var entries = new List<LedgerEntry>();
        string prev = Genesis;

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            LedgerEntry? entry;
            try
            {
                entry = JsonSerializer.Deserialize<LedgerEntry>(line, LineOptions);
            }
            catch (JsonException)
            {
                return new UsageLedger(key, entries, intact: false);
            }

            if (entry is null ||
                entry.Seq != entries.Count + 1 ||
                entry.PrevMac != prev ||
                !FixedEquals(entry.Mac, MacOf(key, entry)))
                return new UsageLedger(key, entries, intact: false);

            entries.Add(entry);
            prev = entry.Mac;
        }

        return new UsageLedger(key, entries, intact: true);
    }

    /// <summary>افزودن یک ثبت و برگرداندن سطر تازه برای نوشتن روی دیسک.</summary>
    public string Append(Guid licenseId, Guid registrationId, string drawingNumber, DateTime atUtc)
    {
        if (!IsIntact)
            throw new LicenseException("دفتر مصرف لایسنس آسیب دیده است.");

        var draft = new LedgerEntry(_entries.Count + 1, licenseId, registrationId,
                                    drawingNumber, atUtc, Head, "");
        var entry = draft with { Mac = MacOf(_key, draft) };
        _entries.Add(entry);
        return JsonSerializer.Serialize(entry, LineOptions);
    }

    /// <summary>تعداد نقشه‌هایی که از این لایسنس ثبت شده.</summary>
    public int CountFor(Guid licenseId) => _entries.Count(e => e.LicenseId == licenseId);

    /// <summary>آیا این شماره‌ی نقشه قبلاً در این دفتر ثبت شده است؟</summary>
    /// <summary>آیا این مشتری برای این ثبت (ثبت خودش یا مهر روی نقشه‌ی دیگری) توکن داده؟</summary>
    public bool ContainsRegistration(Guid registrationId) =>
        _entries.Any(e => e.RegistrationId == registrationId);

    public bool ContainsNumber(string drawingNumber) =>
        // Line 121 is being added to avoid the exception when drawingNumber is null or whitespace
        !string.IsNullOrWhiteSpace(drawingNumber) &&
        _entries.Any(e => string.Equals(e.DrawingNumber, drawingNumber, StringComparison.Ordinal));

    private static string MacOf(byte[] key, LedgerEntry e)
    {
        var text = string.Join('|',
            e.Seq.ToString(CultureInfo.InvariantCulture),
            e.LicenseId.ToString("N"),
            e.RegistrationId.ToString("N"),
            e.DrawingNumber,
            e.AtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            e.PrevMac);
        return Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(text)));
    }

    private static bool FixedEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}

/// <summary>
/// رونوشت سر زنجیره‌ی دفتر، جای دیگری از دیسک — برای گرفتن «برگرداندن دفتر».
/// </summary>
public sealed record LedgerMirror(int Count, string Head, string Mac)
{
    public static LedgerMirror Of(UsageLedger ledger, byte[] key) =>
        new(ledger.Entries.Count, ledger.Head, MacOf(key, ledger.Entries.Count, ledger.Head));

    public bool IsAuthentic(byte[] key) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Mac), Encoding.UTF8.GetBytes(MacOf(key, Count, Head)));

    /// <summary>
    /// آیا دفتر با آینه سازگار است؟
    /// </summary>
    /// <remarks>
    /// دفتر می‌تواند <b>جلوتر</b> از آینه باشد — اگر برنامه درست میان نوشتن دفتر
    /// و نوشتن آینه بسته شد. ولی آینه هرگز نباید جلوتر باشد: یعنی کسی دفتر را به
    /// نسخه‌ای قدیمی‌تر (با توکن‌های مصرف‌نشده‌ی بیشتر) برگردانده است.
    /// </remarks>
    public bool IsConsistentWith(UsageLedger ledger)
    {
        if (Count > ledger.Entries.Count) return false;
        if (Count == 0) return Head == UsageLedger.Genesis;
        return ledger.Entries[Count - 1].Mac == Head;
    }

    private static string MacOf(byte[] key, int count, string head) =>
        Convert.ToBase64String(HMACSHA256.HashData(
            key, Encoding.UTF8.GetBytes($"mirror|{count}|{head}")));
}

/// <summary>
/// نگهبان عقب کشیدن ساعت سیستم.
/// </summary>
/// <remarks>
/// لایسنس زمان‌دار با ساعت خودِ رایانه سنجیده می‌شود، و ساعت را با دو کلیک
/// می‌شود عقب برد. این نگهبان «آخرین زمانی که برنامه دیده» را با MAC نگه
/// می‌دارد؛ اگر ساعت از آن عقب‌تر برود، دستکاری شده است.
/// <para>
/// همه‌چیز به UTC است، پس تغییر منطقه‌ی زمانی یا ساعت تابستانی اثری ندارد.
/// تحمل یک‌ساعته فقط برای همگام‌سازی خودکار ساعت ویندوز است.
/// </para>
/// </remarks>
public sealed record ClockRecord(DateTime LastSeenUtc, string Mac)
{
    public static readonly TimeSpan Tolerance = TimeSpan.FromHours(1);

    public static ClockRecord Create(DateTime lastSeenUtc, byte[] key) =>
        new(lastSeenUtc, MacOf(key, lastSeenUtc));

    public bool IsAuthentic(byte[] key) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Mac), Encoding.UTF8.GetBytes(MacOf(key, LastSeenUtc)));

    /// <summary>آیا ساعت جاری از آخرین زمان دیده‌شده (با تحمل) عقب‌تر است؟</summary>
    public bool IsRolledBack(DateTime nowUtc) => nowUtc < LastSeenUtc - Tolerance;

    /// <summary>رکورد تازه — هرگز به عقب نمی‌رود.</summary>
    public ClockRecord Advance(DateTime nowUtc, byte[] key) =>
        nowUtc > LastSeenUtc ? Create(nowUtc, key) : this;

    private static string MacOf(byte[] key, DateTime at) =>
        Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(
            "clock|" + at.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))));
}
