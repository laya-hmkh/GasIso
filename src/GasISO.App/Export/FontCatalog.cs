using System.IO;
using Serilog;
using SkiaSharp;

namespace GasISO.App.Export;

/// <summary>
/// یافتن قلم فارسی برای ترسیم روی بوم و جاسازی در خروجی PDF.
/// </summary>
/// <remarks>
/// <b>چرا قلم همراه برنامه بسته‌بندی می‌شود:</b> خروجی PDF قلم را داخل فایل
/// <i>جاسازی</i> می‌کند، و جاسازی یعنی توزیع. قلم‌های ویندوز مانند Tahoma یا
/// قلم‌های تجاری سری B اجازه‌ی توزیع در یک محصول فروختنی را نمی‌دهند.
/// <para>
/// Vazirmatn با مجوز SIL Open Font License 1.1 عرضه می‌شود که جاسازی در سند و
/// همراه‌کردن با نرم‌افزار تجاری را صراحتاً مجاز می‌داند.
/// </para>
/// <para>
/// اگر قلم همراه پیدا نشود، برنامه از کار نمی‌افتد و به قلم سیستم برمی‌گردد،
/// ولی این وضعیت در لاگ <b>هشدار</b> ثبت می‌شود چون یعنی بسته‌بندی ناقص است.
/// </para>
/// </remarks>
public static class FontCatalog
{
    /// <summary>پوشه‌ی قلم‌های همراه برنامه، کنار فایل اجرایی.</summary>
    public static string BundledDirectory { get; } =
        Path.Combine(AppContext.BaseDirectory, "assets", "fonts");

    /// <summary>ترتیب ترجیح قلم‌های همراه.</summary>
    private static readonly string[] PreferredFiles =
    [
        "Vazirmatn-Regular.ttf",
        "Vazirmatn.ttf",
        "Sahel.ttf",
        "Samim.ttf"
    ];

    /// <summary>قلم‌های سیستمی، فقط به‌عنوان پشتیبان اضطراری.</summary>
    private static readonly string[] SystemFallbacks = ["Tahoma", "Segoe UI", "Arial"];

    /// <summary>نام قلمی که در نهایت انتخاب شد — برای لاگ و تشخیص مشکل.</summary>
    public static string ResolvedName { get; private set; } = "?";

    /// <summary>آیا قلم از بسته‌ی همراه آمده است؟ اگر نه، خروجی PDF مسئله‌ی مجوز دارد.</summary>
    public static bool IsBundled { get; private set; }

    /// <summary>یافتن بهترین قلم فارسی موجود.</summary>
    public static SKTypeface Resolve()
    {
        if (TryBundled() is { } bundled)
        {
            IsBundled = true;
            ResolvedName = bundled.FamilyName;
            Log.Information("Persian font: {Name} (bundled)", ResolvedName);
            return bundled;
        }

        IsBundled = false;
        var fallback = TrySystem();
        ResolvedName = fallback.FamilyName;

        Log.Warning(
            "Bundled Persian font not found in {Dir}; falling back to system font {Name}. " +
            "Exported PDFs will embed a font that may not be licensed for redistribution.",
            BundledDirectory, ResolvedName);

        return fallback;
    }

    private static SKTypeface? TryBundled()
    {
        if (!Directory.Exists(BundledDirectory)) return null;

        try
        {
            // اول ترتیب ترجیحی، بعد هر ttf دیگری که آنجا باشد.
            var candidates = PreferredFiles
                .Select(name => Path.Combine(BundledDirectory, name))
                .Concat(Directory.GetFiles(BundledDirectory, "*.ttf"))
                .Where(File.Exists);

            foreach (var path in candidates)
            {
                var face = SKTypeface.FromFile(path);
                if (HasPersianGlyphs(face)) return face;
                face?.Dispose();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not read bundled fonts from {Dir}", BundledDirectory);
        }
        return null;
    }

    private static SKTypeface TrySystem()
    {
        foreach (var family in SystemFallbacks)
        {
            var face = SKTypeface.FromFamilyName(family);
            if (HasPersianGlyphs(face)) return face;
            face?.Dispose();
        }
        return SKTypeface.Default;
    }

    /// <summary>نویسه‌ی «ب» آزمون خوبی است: قلم‌های بدون پشتیبانی فارسی آن را ندارند.</summary>
    private static bool HasPersianGlyphs(SKTypeface? face) =>
        face is not null && face.GetGlyph('ب') != 0;

    /// <summary>
    /// همان قلم، این‌بار برای رابط کاربری WPF.
    /// </summary>
    /// <remarks>
    /// اینجا مسئله‌ی مجوز نیست — نمایش روی صفحه توزیع نیست — ولی یکدست بودن
    /// ظاهر صفحه و چاپ ارزش دارد: کاربر همان چیزی را می‌بیند که چاپ می‌شود.
    /// در نبود قلم همراه، به قلم سیستم برمی‌گردد تا رابط هرگز بی‌قلم نماند.
    /// </remarks>
    public static System.Windows.Media.FontFamily ResolveUiFamily()
    {
        try
        {
            if (Directory.Exists(BundledDirectory))
            {
                // برای بارگذاری قلم‌های آزاد (نه جاسازی‌شده در اسمبلی)،
                // نشانی باید به جداکننده‌ی پوشه ختم شود.
                var folder = new Uri(BundledDirectory + Path.DirectorySeparatorChar);

                var family = System.Windows.Media.Fonts.GetFontFamilies(folder)
                    .FirstOrDefault(f =>
                        f.Source.Contains("Vazirmatn", StringComparison.OrdinalIgnoreCase));

                if (family is not null)
                {
                    Log.Information("UI font: {Source}", family.Source);
                    return family;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not load bundled UI font from {Dir}", BundledDirectory);
        }

        Log.Information("UI font: system fallback");
        return new System.Windows.Media.FontFamily("Segoe UI, Tahoma");
    }
}
