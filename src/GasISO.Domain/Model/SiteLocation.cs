using System.Globalization;
using System.Text.RegularExpressions;

namespace GasISO.Domain.Model;

/// <summary>سرویس‌های نقشه‌ای که برنامه لینکشان را می‌شناسد.</summary>
public enum MapProvider
{
    /// <summary>نشان</summary>
    Neshan,
    /// <summary>بلد</summary>
    Balad,
    /// <summary>گوگل‌مپ</summary>
    GoogleMaps
}

/// <summary>
/// موقعیت جغرافیایی ملک — فیلد ۷ کادر عنوان («کروکی محل»).
/// </summary>
/// <remarks>
/// <b>چرا لینک را می‌خوانیم و نقشه را داخل برنامه نشان نمی‌دهیم:</b>
/// API گوگل‌مپ از ایران در دسترس نیست و نشان کلید ثبت‌شده می‌خواهد؛ نمایش
/// نقشه‌ی زنده هم WebView2 را به نصب‌کننده تحمیل می‌کند و برنامه را به اینترنت
/// وابسته می‌سازد. کاربر پین را در همان اپی که دارد می‌گذارد و لینک اشتراک را
/// می‌چسباند؛ استخراج مختصات کاملاً آفلاین انجام می‌شود و هر سه سرویس با یک
/// کد پشتیبانی می‌شوند.
/// </remarks>
public sealed class SiteLocation
{
    /// <summary>
    /// مرکز پیش‌فرض نقشه، وقتی هنوز موقعیتی انتخاب نشده — کرمانشاه.
    /// </summary>
    /// <remarks>
    /// <b>چرا کرمانشاه و نه تهران:</b> کاربران این برنامه در کرمانشاه کار
    /// می‌کنند. باز شدن نقشه روی تهران یعنی هر بار باید صدها کیلومتر پن و زوم
    /// شود تا به محله‌ی ملک برسد — و چون کاشی‌های میان راه هم از OSM گرفته
    /// می‌شوند، آن پیمایش بی‌فایده مصرف شبکه هم دارد.
    /// <para>
    /// اینجا در لایه‌ی دامنه است تا هم <c>MapView</c> و هم هر جای دیگری که
    /// روزی نقطه‌ی شروع لازم داشت از یک مرجع تغذیه کنند.
    /// </para>
    /// </remarks>
    public const double DefaultLatitude = 34.3142;

    /// <summary>طول جغرافیایی مرکز پیش‌فرض — کرمانشاه.</summary>
    public const double DefaultLongitude = 47.0650;

    /// <summary>عرض جغرافیایی. <c>null</c> یعنی هنوز انتخاب نشده.</summary>
    public double? Latitude { get; set; }

    /// <summary>طول جغرافیایی.</summary>
    public double? Longitude { get; set; }

    /// <summary>لینکی که کاربر چسبانده — برای اینکه منشأ عدد گم نشود.</summary>
    public string? SourceUrl { get; set; }

    public bool HasValue => Latitude is not null && Longitude is not null;

    /// <summary>نمایش استاندارد مختصات، مثلاً <c>35.700100, 51.337800</c>.</summary>
    public string Format() => HasValue
        ? string.Format(CultureInfo.InvariantCulture, "{0:0.000000}, {1:0.000000}",
                        Latitude, Longitude)
        : "";

    /// <summary>نشانی باز کردن این نقطه در سرویس خواسته‌شده.</summary>
    /// <remarks>
    /// همین نشانی هم روی دکمه‌های دیالوگ مشخصات می‌نشیند و هم داخل کد QR برگه
    /// می‌رود؛ پس باید نشانی‌ای باشد که موبایل هم بشناسد، نه فقط مرورگر رومیزی.
    /// </remarks>
    public string? UrlFor(MapProvider provider)
    {
        if (!HasValue) return null;

        string lat = Latitude!.Value.ToString("0.000000", CultureInfo.InvariantCulture);
        string lng = Longitude!.Value.ToString("0.000000", CultureInfo.InvariantCulture);

        return provider switch
        {
            // نشانی رسمی اشتراک موقعیت در نشان. مسیر پیشین
            // `neshan.org/maps/@lat,lng,18z` نشانی اشتراک نبود؛ یک مسیر داخلی
            // اپلیکیشن وب بود که فقط دوربین نقشه را جابه‌جا می‌کرد، پین
            // نمی‌گذاشت، و توکن زومش هم ناقص بود (نشان `18.0z,0.0p` می‌نویسد).
            // نتیجه اینکه اسکن کد QR سر از نمای پیش‌فرض در می‌آورد نه محل ملک.
            // `nshn.ir` با ۳۰۱ به `neshan.org/maps/share/{lat},{lng}` می‌رود و
            // روی موبایل مستقیم اپ نشان را روی همین نقطه باز می‌کند.
            MapProvider.Neshan => $"https://nshn.ir/?lat={lat}&lng={lng}",
            MapProvider.Balad => $"https://balad.ir/location?latitude={lat}&longitude={lng}&zoom=18",
            MapProvider.GoogleMaps => $"https://www.google.com/maps?q={lat},{lng}",
            _ => null
        };
    }

    /// <summary>متنی که در کد QR برگه کدگذاری می‌شود.</summary>
    /// <remarks>
    /// ناظر و شرکت گاز برگه‌ی کاغذی در دست دارند و با دوربین موبایل اسکن
    /// می‌کنند؛ پس محتوای کد باید یک نشانی https معمولی باشد تا هر اسکنری
    /// بازش کند. نشانی نشان انتخاب شده چون سرویس بومی است و از ایران در
    /// دسترس. جایگزینِ `geo:` روی اندروید بهتر است ولی روی iOS و رومیزی
    /// عملاً بی‌اثر می‌ماند، پس کنار گذاشته شد.
    /// </remarks>
    public string? QrPayload() => UrlFor(MapProvider.Neshan);

    // مختصات ممکن است در مسیر (@۳۵٫۷,۵۱٫۳) یا در پارامتر پرسش بیاید؛ هر دو
    // شکل در لینک‌های واقعی هر سه سرویس دیده می‌شود.
    private static readonly Regex PairInPath = new(
        @"[@/](-?\d{1,2}\.\d+)\s*,\s*(-?\d{1,3}\.\d+)", RegexOptions.Compiled);

    private static readonly Regex NamedLat = new(
        @"\b(?:lat|latitude)\s*[=:]\s*(-?\d{1,2}\.\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex NamedLng = new(
        @"\b(?:lng|lon|long|longitude)\s*[=:]\s*(-?\d{1,3}\.\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // گوگل‌مپ جفت مختصات را در پارامترهایی مثل q= یا ll= هم می‌گذارد.
    private static readonly Regex PairInParam = new(
        @"\b(?:q|ll|sll|center|query|destination)=(-?\d{1,2}\.\d+)\s*,\s*(-?\d{1,3}\.\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex BarePair = new(
        @"^\s*(-?\d{1,2}\.\d+)\s*,\s*(-?\d{1,3}\.\d+)\s*$", RegexOptions.Compiled);

    /// <summary>
    /// استخراج مختصات از لینک نشان، بلد، گوگل‌مپ یا از یک جفت عدد خام.
    /// </summary>
    /// <remarks>
    /// لینک‌های کوتاه‌شده (مثل <c>maps.app.goo.gl</c>) مختصات را در خود ندارند و
    /// بدون درخواست شبکه قابل باز کردن نیستند؛ برای آن‌ها <c>null</c> برمی‌گردد
    /// تا کاربر لینک کامل را بردارد، نه اینکه عدد غلطی حدس زده شود.
    /// </remarks>
    public static SiteLocation? TryParse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        // ارقام فارسی و عربی به لاتین تبدیل می‌شوند؛ کاربر ممکن است از صفحه‌کلید
        // فارسی عدد چسبانده باشد و آن‌وقت هیچ الگویی نمی‌گیرد.
        string text = Latinize(input.Trim());

        if (BarePair.Match(text) is { Success: true } bare)
            return Build(bare.Groups[1].Value, bare.Groups[2].Value, input.Trim());

        var lat = NamedLat.Match(text);
        var lng = NamedLng.Match(text);
        if (lat.Success && lng.Success)
            return Build(lat.Groups[1].Value, lng.Groups[1].Value, input.Trim());

        if (PairInParam.Match(text) is { Success: true } param)
            return Build(param.Groups[1].Value, param.Groups[2].Value, input.Trim());

        if (PairInPath.Match(text) is { Success: true } pair)
            return Build(pair.Groups[1].Value, pair.Groups[2].Value, input.Trim());

        return null;
    }

    private static SiteLocation? Build(string lat, string lng, string source)
    {
        if (!double.TryParse(lat, NumberStyles.Float, CultureInfo.InvariantCulture, out var la) ||
            !double.TryParse(lng, NumberStyles.Float, CultureInfo.InvariantCulture, out var lo))
            return null;

        // بیرون این بازه مختصات نیست؛ عدد بی‌معنا نباید روی نقشه چاپ شود.
        // NaN جداگانه رد می‌شود: هر مقایسه‌ای با NaN نادرست است، پس از هر دو
        // شرط بازه سالم رد می‌شد. الگوی حروف امروز اجازه‌ی رسیدن NaN را نمی‌دهد،
        // ولی نگهبان اینجاست تا تغییر آینده‌ی الگو دوباره درش را باز نکند.
        if (!double.IsFinite(la) || !double.IsFinite(lo)) return null;
        if (la is < -90 or > 90 || lo is < -180 or > 180) return null;

        return new SiteLocation { Latitude = la, Longitude = lo, SourceUrl = source };
    }

    private static string Latinize(string s)
    {
        Span<char> buffer = s.Length <= 512 ? stackalloc char[s.Length] : new char[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            buffer[i] = c switch
            {
                >= '۰' and <= '۹' => (char)(c - '۰' + '0'),   // ارقام فارسی
                >= '٠' and <= '٩' => (char)(c - '٠' + '0'),   // ارقام عربی
                '٫' => '.',                                             // ممیز عربی
                _ => c
            };
        }
        return new string(buffer);
    }
}
