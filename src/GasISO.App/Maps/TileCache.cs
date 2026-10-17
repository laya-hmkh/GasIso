using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using GasISO.Domain.Geometry;
using Serilog;
using SkiaSharp;

namespace GasISO.App.Maps;

/// <summary>
/// گرفتن کاشی‌های نقشه از OpenStreetMap و نگهداری‌شان روی دیسک.
/// </summary>
/// <remarks>
/// <b>شرط‌های سیاست استفاده‌ی OSM که اینجا رعایت شده‌اند</b> (متن رسمی:
/// operations.osmfoundation.org/policies/tiles):
/// <list type="bullet">
/// <item>User-Agent یکتا که نام برنامه و راه تماس را دارد — نه UA پیش‌فرض کتابخانه.</item>
/// <item>کش روی دیسک؛ کاشی تازه دوباره گرفته نمی‌شود و هدر no-cache فرستاده نمی‌شود.</item>
/// <item><b>هیچ pre-fetch و دانلود انبوهی انجام نمی‌شود</b> — فقط کاشی‌های همان
/// نمای روی صفحه. سیاست OSM این را صریح ممنوع کرده و «قابلیت دانلود آفلاین»
/// به همین دلیل عمداً ساخته نشده است.</item>
/// <item>نام‌گذاری اثر روی نقشه، در <see cref="MapView"/>.</item>
/// </list>
/// <para>
/// اگر روزی OSM بسته شود، فقط همین کلاس عوض می‌شود؛ مختصات در فایل <c>.giso</c>
/// ذخیره شده و مهاجرت به سرویس دیگر داده‌ای را از بین نمی‌برد.
/// </para>
/// </remarks>
public sealed class TileCache : IDisposable
{
    /// <summary>کاشی کهنه‌تر از این دوباره گرفته می‌شود.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(14);

    /// <summary>سقف درخواست هم‌زمان — فشار نیاوردن به سرویس رایگان.</summary>
    private const int MaxParallelRequests = 6;

    /// <summary>پس از این تعداد شکست پیاپی، همه‌ی درخواست‌ها موقتاً قطع می‌شوند.</summary>
    private const int FailuresBeforeCooldown = 8;

    /// <summary>مدت سکوت کامل پس از باز شدن مدارشکن.</summary>
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(20);

    /// <summary>پس از این تعداد تلاش، کاشی تا تعامل بعدی کاربر رها می‌شود.</summary>
    private const int MaxAttemptsPerTile = 6;

    private readonly HttpClient _http;
    private readonly SemaphoreSlim _gate = new(MaxParallelRequests);
    private readonly Dictionary<TileId, SKImage> _memory = [];
    private readonly HashSet<TileId> _inFlight = [];

    /// <summary>کاشی‌هایی که سرویس گفته وجود ندارند — تلاش دوباره بی‌فایده است.</summary>
    private readonly HashSet<TileId> _missing = [];

    /// <summary>کاشی‌هایی که گذرا نگرفته‌اند: شماره‌ی تلاش و زمان تلاش بعدی.</summary>
    private readonly Dictionary<TileId, (int Attempt, DateTime NotBefore)> _retry = [];

    private readonly object _lock = new();

    private int _consecutiveFailures;
    private DateTime _silentUntil = DateTime.MinValue;

    /// <summary>یک درخواست آزمایشی در جریان است؛ تا نتیجه‌اش نیاید بقیه صبر می‌کنند.</summary>
    private bool _probing;

    /// <summary>
    /// از اولین شکست تا اولین موفقیت true می‌ماند.
    /// </summary>
    /// <remarks>
    /// جدا از <see cref="_consecutiveFailures"/> نگه داشته می‌شود چون آن شمارنده
    /// هنگام باز شدن مدارشکن صفر می‌شود؛ اگر شرط «فقط یک درخواست آزمایشی» به آن
    /// وصل می‌شد، لحظه‌ی پایان سکوت دوباره همه‌ی کاشی‌ها با هم شلیک می‌کردند.
    /// </remarks>
    private bool _degraded;

    public string Directory { get; }

    /// <summary>پس از رسیدن هر کاشی صدا زده می‌شود تا بوم دوباره کشیده شود.</summary>
    public Action TileArrived { get; init; } = () => { };

    /// <summary>پس از تغییر وضعیت دسترسی به سرویس نقشه صدا زده می‌شود.</summary>
    public Action<bool> ServiceReachableChanged { get; init; } = _ => { };

    /// <summary>آیا سرویس نقشه هم‌اکنون در دسترس است؟</summary>
    public bool ServiceReachable
    {
        get { lock (_lock) return _silentUntil <= DateTime.UtcNow; }
    }

    /// <summary>تعداد کاشی‌هایی که هنوز در راه‌اند — برای انتظار پیش از عکس‌برداری.</summary>
    public int PendingCount
    {
        get { lock (_lock) return _inFlight.Count; }
    }

    public TileCache(string appDataDirectory)
    {
        Directory = Path.Combine(appDataDirectory, "tiles");
        System.IO.Directory.CreateDirectory(Directory);

        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        // UA یکتا و قابل شناسایی — الزام صریح سیاست OSM.
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("GasISO", "1.0"));
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("(+https://github.com/gasiso; Windows desktop)"));
    }

    /// <summary>
    /// کاشی آماده، یا <c>null</c> اگر هنوز نرسیده است.
    /// </summary>
    /// <remarks>
    /// هرگز منتظر شبکه نمی‌ماند: نبودِ کاشی یعنی «فعلاً نیست» و رندر بدون آن
    /// ادامه می‌یابد. وگرنه هر بار کشیدن نقشه، رابط کاربری قفل می‌شد.
    /// </remarks>
    public SKImage? Get(TileId tile)
    {
        if (!WebMercator.IsValid(tile)) return null;

        lock (_lock)
        {
            if (_memory.TryGetValue(tile, out var cached)) return cached;
            if (_missing.Contains(tile)) return null;

            // خطای گذرا کاشی را برای همیشه کنار نمی‌گذارد؛ فقط تا سررسید بعدی
            // صبر می‌کند. وگرنه یک قطعی چند ثانیه‌ای اینترنت، آن تکه‌ی نقشه را
            // تا بسته شدن پنجره خالی نگه می‌داشت.
            if (DateTime.UtcNow < _silentUntil) return null;

            if (_retry.TryGetValue(tile, out var pending))
            {
                if (DateTime.UtcNow < pending.NotBefore) return null;
                if (pending.Attempt >= MaxAttemptsPerTile) return null;
            }

            // حالت «نیمه‌باز»: پس از پایان سکوت، فقط **یک** درخواست آزمایشی
            // اجازه دارد برود تا معلوم شود سرویس برگشته یا نه.
            //
            // بدون این قید، لحظه‌ی پایان سکوت همه‌ی کاشی‌های سررسیدشده با هم
            // شلیک می‌کنند و اندازه‌گیری نشان داد هر انفجار به ۲۴۰ تا ۲۸۸
            // درخواست می‌رسد — همان «تضعیف سرویس» که سیاست OSM دسترسی را
            // به‌خاطرش می‌بندد. با یک درخواست آزمایشی، هزینه‌ی یک قطعی از
            // صدها درخواست به یکی در هر دوره می‌رسد.
            if (_degraded && (_probing || _inFlight.Count > 0)) return null;

            if (!_inFlight.Add(tile)) return null;
            if (_degraded) _probing = true;
        }

        _ = LoadAsync(tile);
        return null;
    }

    /// <summary>
    /// عقب‌نشینی پلکانی پس از شکست گذرا: ۲، ۴، ۸، ۱۶ ثانیه و سقف ۳۰ ثانیه.
    /// </summary>
    /// <remarks>
    /// سقف و پلکان هر دو عمدی‌اند: سیاست OSM می‌گوید استفاده‌ای که سرویس را
    /// تضعیف کند بسته می‌شود، پس تلاش دوباره نباید به کوبیدن سرور تبدیل شود.
    /// </remarks>
    private static TimeSpan BackoffFor(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(attempt, 5))));

    /// <summary>ثبت شکست گذرا و برنامه‌ریزی ترسیم مجدد در زمان سررسید.</summary>
    private void ScheduleRetry(TileId tile)
    {
        TimeSpan delay;
        bool justWentSilent = false;

        lock (_lock)
        {
            int attempt = _retry.TryGetValue(tile, out var previous) ? previous.Attempt + 1 : 1;
            delay = BackoffFor(attempt);
            _retry[tile] = (attempt, DateTime.UtcNow + delay);
            _inFlight.Remove(tile);
            _probing = false;

            bool wasDegraded = _degraded;
            _degraded = true;

            // دو راه برای ساکت شدن:
            //   ۱) در حالت سالم، پس از چند شکست پیاپی — یعنی سرویس تازه از کار افتاده.
            //   ۲) در حالت خراب، با **هر** شکستِ درخواست آزمایشی.
            //
            // شرط دوم لازم است چون شکستِ اتصال آنی است؛ بدون آن، «فقط یک
            // درخواست در لحظه» عملاً به صدها درخواست در ثانیه تبدیل می‌شد —
            // اندازه‌گیری در قطعی نود ثانیه‌ای، انفجار ۲۸۸ تایی نشان داد.
            bool shouldGoSilent =
                wasDegraded || ++_consecutiveFailures >= FailuresBeforeCooldown;

            if (shouldGoSilent && _silentUntil <= DateTime.UtcNow)
            {
                _silentUntil = DateTime.UtcNow + Cooldown;
                justWentSilent = !wasDegraded;
                _consecutiveFailures = 0;
                delay = Cooldown;
            }
        }

        if (justWentSilent) ServiceReachableChanged(false);

        // بدون این، تا وقتی کاربر ماوس تکان ندهد بومی دوباره کشیده نمی‌شود و
        // سررسید تلاش بعدی هرگز به کار نمی‌آید.
        _ = Task.Delay(delay).ContinueWith(_ => TileArrived(),
                                           TaskScheduler.Default);
    }

    private async Task LoadAsync(TileId tile)
    {
        try
        {
            var bytes = ReadFresh(tile);
            if (bytes is null)
            {
                var (downloaded, permanent) = await DownloadAsync(tile);
                if (downloaded is null)
                {
                    if (permanent) lock (_lock) { _missing.Add(tile); _inFlight.Remove(tile); _probing = false; }
                    else ScheduleRetry(tile);
                    return;
                }
                bytes = downloaded;
            }

            var image = SKImage.FromEncodedData(bytes);
            if (image is null)
            {
                // بایت‌ها رسیده‌اند ولی تصویر نیستند؛ دوباره گرفتنش کمکی نمی‌کند.
                lock (_lock) { _missing.Add(tile); _inFlight.Remove(tile); _probing = false; }
                return;
            }

            bool wasSilent;
            lock (_lock)
            {
                _inFlight.Remove(tile);
                _retry.Remove(tile);
                _memory[tile] = image;
                _probing = false;
                _degraded = false;

                wasSilent = _silentUntil > DateTime.MinValue;
                _consecutiveFailures = 0;
                _silentUntil = DateTime.MinValue;
            }

            if (wasSilent) ServiceReachableChanged(true);
            TileArrived();
        }
        catch (Exception ex)
        {
            // قطعی شبکه، تایم‌اوت و مانند آن‌ها گذرا هستند.
            Log.Debug(ex, "Tile load failed for {Tile}", tile);
            ScheduleRetry(tile);
        }
    }

    private string PathOf(TileId tile) =>
        Path.Combine(Directory, tile.Zoom.ToString(), tile.X.ToString(), $"{tile.Y}.png");

    private byte[]? ReadFresh(TileId tile)
    {
        var path = PathOf(tile);
        if (!File.Exists(path)) return null;

        try
        {
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > MaxAge) return null;
            return File.ReadAllBytes(path);
        }
        catch (IOException)
        {
            return null;   // فایل نیمه‌نوشته یا قفل — مثل نبودنش رفتار می‌شود
        }
    }

    /// <param name="Permanent">
    /// اگر true باشد، تلاش دوباره بی‌فایده است و کاشی کنار گذاشته می‌شود.
    /// </param>
    private async Task<(byte[]? Bytes, bool Permanent)> DownloadAsync(TileId tile)
    {
        await _gate.WaitAsync();
        try
        {
            string url = $"https://tile.openstreetmap.org/{tile.Zoom}/{tile.X}/{tile.Y}.png";
            using var response = await _http.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                int status = (int)response.StatusCode;
                Log.Debug("Tile {Tile} returned {Status}", tile, status);

                // ۴۰۴ و ۴۱۰ یعنی چنین کاشی‌ای وجود ندارد — دوباره پرسیدن بی‌فایده
                // و از نظر سیاست استفاده هم ناپسند است. بقیه (۴۲۹ محدودیت نرخ،
                // ۵xx، ۴۰۳) وضعیت‌های گذرایی‌اند که باید بعداً دوباره امتحان شوند.
                bool permanent = status is 404 or 410;
                return (null, permanent);
            }

            var bytes = await response.Content.ReadAsByteArrayAsync();
            WriteToDisk(tile, bytes);
            return (bytes, false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void WriteToDisk(TileId tile, byte[] bytes)
    {
        try
        {
            var path = PathOf(tile);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // نوشتن در فایل موقت و جابه‌جایی — همان قاعده‌ی ذخیره‌ی نقشه، تا
            // قطع وسط نوشتن یک فایل نیم‌بند در کش جا نگذارد.
            var temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex)
        {
            // نوشتن کش شکست بخورد اشکالی ندارد؛ کاشی در حافظه هست.
            Log.Debug(ex, "Caching tile {Tile} failed", tile);
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _gate.Dispose();
        lock (_lock)
        {
            foreach (var image in _memory.Values) image.Dispose();
            _memory.Clear();
        }
    }
}
