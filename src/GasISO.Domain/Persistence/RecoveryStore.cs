using System.Text.Json;
using System.Text.Json.Serialization;
using GasISO.Domain.Model;

namespace GasISO.Domain.Persistence;

/// <summary>اطلاعات یک نقشه‌ی بازیابی‌شده، برای نمایش به کاربر پیش از بازگردانی.</summary>
/// <param name="OriginalPath">مسیر فایل اصلی، یا <c>null</c> اگر نقشه هرگز ذخیره نشده بود.</param>
/// <param name="SavedAtUtc">زمان آخرین ذخیره‌ی خودکار.</param>
public sealed record RecoveryInfo(string? OriginalPath, DateTime SavedAtUtc)
{
    /// <summary>نامی که در پیام بازیابی نشان داده می‌شود.</summary>
    public string DisplayName =>
        OriginalPath is null ? "نقشه‌ی بی‌نام" : Path.GetFileName(OriginalPath);
}

/// <summary>
/// ذخیره‌ی خودکار و بازیابی پس از بسته شدن ناگهانی برنامه.
/// </summary>
/// <remarks>
/// <b>تشخیص کرش بر پایه‌ی وجود فایل است:</b> بستن سالم برنامه فایل بازیابی را
/// پاک می‌کند، پس اگر هنگام راه‌اندازی فایلی باقی مانده باشد یعنی جلسه‌ی قبل
/// درست تمام نشده است. این ساده‌تر و مطمئن‌تر از نگه‌داشتن پرچم «در حال اجرا» است
/// که خودش می‌تواند در کرش ناسازگار بماند.
/// </remarks>
public sealed class RecoveryStore(string directory)
{
    /// <summary>فاصله‌ی پیشنهادی ذخیره‌ی خودکار (NFR-3).</summary>
    public const int IntervalSeconds = 120;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string DocumentPath => Path.Combine(directory, "autosave" + GisoFile.Extension);
    public string MetaPath => Path.Combine(directory, "autosave.meta.json");

    /// <summary>
    /// نوشتن وضعیت جاری. خطا پرتاب نمی‌شود — شکست ذخیره‌ی خودکار نباید
    /// کار کاربر را قطع کند.
    /// </summary>
    /// <remarks>
    /// <b>اینجا عمداً هر استثنایی بلعیده می‌شود، حتی ناشناخته‌ها.</b> این متد از دو
    /// جای بسیار حساس صدا زده می‌شود: تایمر ذخیره‌ی خودکار، و
    /// <c>CrashHandler.TryEmergencySave</c>. پیش‌تر فهرست بسته‌ای از استثناها
    /// گرفته می‌شد و یک <c>ArgumentException</c> سریال‌سازی از آن رد می‌شد؛
    /// نتیجه این بود که تایمر خودش دیالوگ کرش می‌ساخت، و بعد ذخیره‌ی اضطراری —
    /// که قرار بود کار کاربر را نجات بدهد — دقیقاً به همان دلیل دوباره می‌شکست.
    /// شبکه‌ی ایمنی درست وقتی لازم بود کار نمی‌کرد.
    /// <para>
    /// شکست، <c>false</c> برمی‌گرداند و صدا‌زننده تصمیم می‌گیرد چه بگوید.
    /// بدترین حالتِ ممکن اینجا «ذخیره‌ی خودکار انجام نشد» است، نه از دست رفتن کار.
    /// </para>
    /// </remarks>
    /// <returns>درست اگر نوشتن موفق بود.</returns>
    public bool TrySave(GisoDocument document, string? originalPath)
    {
        try
        {
            Directory.CreateDirectory(directory);
            GisoFile.Save(DocumentPath, document);

            var meta = new MetaDto { OriginalPath = originalPath, SavedAtUtc = DateTime.UtcNow };
            File.WriteAllText(MetaPath, JsonSerializer.Serialize(meta, Options));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>آیا نقشه‌ی بازیابی‌شده‌ای از جلسه‌ی قبل مانده است؟</summary>
    public bool TryPeek(out RecoveryInfo info)
    {
        info = new RecoveryInfo(null, DateTime.MinValue);
        if (!File.Exists(DocumentPath)) return false;

        try
        {
            // نبود یا خرابی فایل اطلاعات نباید مانع بازیابی خودِ نقشه شود.
            var meta = File.Exists(MetaPath)
                ? JsonSerializer.Deserialize<MetaDto>(File.ReadAllText(MetaPath), Options)
                : null;

            info = new RecoveryInfo(
                meta?.OriginalPath,
                meta?.SavedAtUtc ?? File.GetLastWriteTimeUtc(DocumentPath));
            return true;
        }
        catch (Exception ex) when (ex is IOException or JsonException
                                      or UnauthorizedAccessException)
        {
            info = new RecoveryInfo(null, File.GetLastWriteTimeUtc(DocumentPath));
            return true;
        }
    }

    /// <summary>بارگذاری نقشه‌ی بازیابی‌شده.</summary>
    public GisoDocument Load(IReadOnlyList<PipeSize> sizeCatalog) =>
        GisoFile.Load(DocumentPath, sizeCatalog);

    /// <summary>پاک کردن فایل بازیابی — پس از بستن سالم یا ذخیره‌ی دستی.</summary>
    public void Clear()
    {
        foreach (var path in new[] { DocumentPath, MetaPath })
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // ماندن فایل بازیابی بی‌ضرر است؛ فقط دفعه‌ی بعد پرسیده می‌شود.
            }
        }
    }

    private sealed class MetaDto
    {
        public string? OriginalPath { get; set; }
        public DateTime SavedAtUtc { get; set; }
    }
}
