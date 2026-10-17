using System.Text.Json;
using System.Text.Json.Serialization;

namespace GasISO.Domain.Model;

/// <summary>
/// دفترچه‌ی شرکت‌های مجری — چند شرکت ذخیره می‌شود و با کد شرکت بازیابی می‌گردد.
/// </summary>
/// <remarks>
/// <b>چرا چند شرکت:</b> کاربران گزارش کردند یک نفر برای چند شرکت نقشه می‌کشد و
/// هر بار باید همه‌ی فیلدها را دستی پر کند. با ثبت شرکت‌ها و انتخاب کد، همه‌ی
/// مشخصات یکجا در نقشه می‌نشیند.
/// <para>
/// کد شرکت کلید یکتاست و مقایسه‌اش به بزرگی و کوچکی حروف و فاصله‌های اضافه
/// حساس نیست — کاربر «۱۱» و «11 » را یک شرکت می‌داند و برنامه هم باید همین‌طور.
/// </para>
/// <para>
/// دفترچه در تنظیمات برنامه ذخیره می‌شود نه در فایل نقشه؛ فایل نقشه همچنان
/// <b>خودبسنده</b> است و مشخصات مجریِ همان نقشه داخل خودش ذخیره می‌گردد.
/// </para>
/// </remarks>
public sealed class ContractorDirectory
{
    private readonly List<ContractorInfo> _companies = [];

    public IReadOnlyList<ContractorInfo> Companies => _companies;

    /// <summary>کد شرکتی که آخرین بار استفاده شده، تا دفعه‌ی بعد پیش‌فرض باشد.</summary>
    public string? LastUsedCode { get; set; }

    /// <summary>یافتن شرکت با کد. کد خالی هیچ‌وقت مطابقت نمی‌کند.</summary>
    public ContractorInfo? Find(string? code)
    {
        var key = Normalise(code);
        if (key.Length == 0) return null;
        return _companies.FirstOrDefault(c => Normalise(c.CompanyCode) == key);
    }

    /// <summary>
    /// افزودن یا به‌روزرسانی یک شرکت بر پایه‌ی کد.
    /// </summary>
    /// <returns><c>false</c> اگر کد خالی باشد؛ بدون کد، بازیابی ممکن نیست.</returns>
    public bool Save(ContractorInfo company)
    {
        var key = Normalise(company.CompanyCode);
        if (key.Length == 0) return false;

        int index = _companies.FindIndex(c => Normalise(c.CompanyCode) == key);
        if (index >= 0) _companies[index] = company;
        else _companies.Add(company);

        LastUsedCode = company.CompanyCode;
        return true;
    }

    /// <summary>حذف یک شرکت با کد.</summary>
    public bool Remove(string? code)
    {
        var key = Normalise(code);
        if (key.Length == 0) return false;

        int removed = _companies.RemoveAll(c => Normalise(c.CompanyCode) == key);
        if (removed > 0 && Normalise(LastUsedCode) == key) LastUsedCode = null;
        return removed > 0;
    }

    /// <summary>بیشترین طولی که روی پشته گرفته می‌شود؛ بلندتر از آن روی هیپ می‌رود.</summary>
    /// <remarks>
    /// <b>چرا کران لازم است:</b> پیش‌تر <c>stackalloc char[code.Length]</c> بی‌قید
    /// بود و <c>code</c> از کادر «کد شرکت» می‌آید یا از <c>contractors.json</c> —
    /// هیچ‌کدام طولشان محدود نیست. روی پشته‌ی یک‌مگابایتیِ نخ رابط WPF، حدود
    /// نیم‌میلیون نویسه کافی بود تا فرآیند با <c>Stack overflow.</c> کشته شود، و
    /// <c>StackOverflowException</c> در دات‌نت <b>گرفتنی نیست</b>: نه
    /// <c>try/catch</c>، نه <c>CrashHandler</c>، نه ذخیره‌ی اضطراری — پنجره
    /// بی‌هیچ پیامی ناپدید می‌شود و نقشه‌ی ذخیره‌نشده می‌رود.
    /// <para>
    /// تابع خواهرش <c>SiteLocation.Latinize</c> از اول همین کران را داشت؛ این
    /// یکی جا مانده بود.
    /// </para>
    /// </remarks>
    private const int MaxStackChars = 512;

    /// <summary>
    /// مقایسه‌ی کدها بدون حساسیت به فاصله، حروف بزرگ و کوچک، و رقم فارسی.
    /// </summary>
    private static string Normalise(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "";

        Span<char> buffer = code.Length <= MaxStackChars
            ? stackalloc char[MaxStackChars]
            : new char[code.Length];
        int n = 0;
        foreach (char c in code)
        {
            if (char.IsWhiteSpace(c)) continue;
            buffer[n++] = c switch
            {
                >= '۰' and <= '۹' => (char)(c - '۰' + '0'),
                >= '٠' and <= '٩' => (char)(c - '٠' + '0'),
                _ => char.ToUpperInvariant(c)
            };
        }
        return new string(buffer[..n]);
    }

    // ==================== ذخیره و بازیابی ====================

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private sealed class Dto
    {
        public string? LastUsedCode { get; set; }
        public List<ContractorInfo> Companies { get; set; } = [];
    }

    /// <summary>بارگذاری؛ در صورت نبود یا خرابی فایل، دفترچه‌ی خالی.</summary>
    public static ContractorDirectory Load(string path)
    {
        var directory = new ContractorDirectory();
        try
        {
            if (!File.Exists(path)) return directory;

            var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), Options);
            if (dto is null) return directory;

            directory.LastUsedCode = dto.LastUsedCode;
            foreach (var company in dto.Companies)
            {
                // دفترچه ممکن است از نگارش پیش از ادغامِ مهر و امضا مانده باشد.
                company.MergeLegacyImages();
                directory._companies.Add(company);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // خرابی دفترچه نباید جلوی باز شدن برنامه را بگیرد.
        }
        return directory;
    }

    public void SaveTo(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var dto = new Dto { LastUsedCode = LastUsedCode, Companies = _companies };

        // نوشتن در فایل موقت و جابه‌جایی — قطع برق وسط ذخیره نباید دفترچه‌ی
        // شرکت‌ها را نابود کند، همان قاعده‌ای که برای فایل نقشه به کار رفت.
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(dto, Options));
        File.Move(temp, path, overwrite: true);
    }
}
