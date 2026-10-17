using System.Globalization;

namespace GasISO.Domain.Model;

/// <summary>
/// یک کلاس کنتور گاز خانگی، با کران‌های ظرفیت و زیربنا.
/// </summary>
/// <param name="Name">نام استاندارد کلاس، مثلاً <c>G6</c>.</param>
/// <param name="MinDemandM3H">کمینه‌ی بازه‌ی ظرفیت (مترمکعب بر ساعت) — فقط برای نمایش جدول.</param>
/// <param name="MaxDemandM3H">بیشینه‌ی ظرفیت این کلاس؛ مبنای انتخاب.</param>
/// <param name="MaxAreaM2">بیشترین زیربنایی که این کلاس پوشش می‌دهد.</param>
public sealed record MeterClass(
    string Name, double MinDemandM3H, double MaxDemandM3H, double MaxAreaM2)
{
    public override string ToString() => Name;
}

/// <summary>نتیجه‌ی انتخاب نوع کنتور.</summary>
/// <param name="Class">کلاس انتخاب‌شده، یا <c>null</c> اگر قابل تعیین نبود.</param>
/// <param name="Problem">
/// دلیل تعیین‌نشدن، برای نمایش به کاربر. <c>null</c> یعنی مشکلی نبود.
/// </param>
/// <param name="ByDemand">کلاسی که فقط از روی ظرفیت در می‌آید — برای توضیح به کاربر.</param>
/// <param name="ByArea">کلاسی که فقط از روی زیربنا در می‌آید.</param>
public sealed record MeterSelection(
    MeterClass? Class, string? Problem,
    MeterClass? ByDemand = null, MeterClass? ByArea = null);

/// <summary>
/// جدول انتخاب نوع کنتور — برگرفته از جدول تعرفه‌ی خدمات مهندسی طراحی و نظارت
/// بر اجرای سامانه‌های گاز یک‌چهارم پوند بر اینچ مربع (گاز فشار ضعیف)، سال ۱۴۰۵.
/// </summary>
/// <remarks>
/// <b>قاعده:</b> نوع کنتور یک‌بار از روی <b>مجموع ظرفیت مصرف‌کننده‌ها</b> و یک‌بار
/// از روی <b>زیربنای حرارتی (U.S)</b> تعیین می‌شود، و <b>بزرگ‌ترِ آن دو</b>
/// انتخاب می‌گردد.
/// <para>
/// <b>چرا زیربنای حرارتی و نه زیربنای کل:</b> تصمیم صریح کارفرما. زیربنای کل
/// (T.S) شامل فضاهایی است که گرم نمی‌شوند و کنتور را بی‌دلیل بزرگ می‌کند.
/// </para>
/// <para>
/// <b>چرا در لایه‌ی دامنه:</b> جدول و منطق انتخابش هیچ وابستگی‌ای به رابط کاربری
/// ندارند، و همین‌جا بودن یعنی تست خودکار دارند — همان استدلالی که
/// <see cref="SiteNotes"/> و <c>LabelLayout</c> را به اینجا آورد.
/// </para>
/// <para>
/// <b>هشدار نگه‌داری:</b> این جدول یک بار اصلاح شد. نسخه‌ی اول ردیف
/// «G2.5 و G4» را یکی می‌گرفت (۰٫۱ تا ۶ مترمکعب، ۱۵۰ متر مربع). کارفرما جدول
/// اصلاح‌شده را فرستاد که آن ردیف را به دو کلاس جدا شکسته و برای
/// <c>G2.5</c> کران ۴ مترمکعب و ۶۰ متر مربع گذاشته است. اعداد زیر <b>عیناً</b>
/// از همان جدول‌اند.
/// </para>
/// </remarks>
public static class MeterCatalog
{
    /// <summary>کلاس‌ها به ترتیب <b>صعودی</b>؛ ترتیب مبنای «کدام بزرگ‌تر است» می‌شود.</summary>
    public static readonly IReadOnlyList<MeterClass> Classes =
    [
        new("G2.5",  0.1,   4,   60),
        new("G4",    4.1,   6,  150),
        new("G6",    6.1,  10,  450),
        new("G10",  10.1,  16,  750),
        new("G16",  16.1,  25, 1100),
        new("G25",  25.1,  40, 1800),
        new("G40",  40.1,  65, 3000),
        new("G65",  65.1, 100, 4500)
    ];

    /// <summary>بیشترین ظرفیتی که جدول پوشش می‌دهد (مترمکعب بر ساعت).</summary>
    public static double MaxDemandM3H => Classes[^1].MaxDemandM3H;

    /// <summary>بیشترین زیربنایی که جدول پوشش می‌دهد (متر مربع).</summary>
    public static double MaxAreaM2 => Classes[^1].MaxAreaM2;

    /// <summary>
    /// پیامی که وقتی طرح از جدول فشار ضعیف بیرون می‌زند نشان داده می‌شود.
    /// </summary>
    /// <remarks>
    /// واژه‌ها از خودِ کارفرما است؛ فراتر از این جدول، طرح دیگر گاز فشار ضعیف
    /// نیست و انتخاب کنتورش از این مسیر در نمی‌آید.
    /// </remarks>
    public const string OutOfRange = "در محدوده گاز فشار قوی می‌باشد.";

    /// <summary>کوچک‌ترین کلاسی که این ظرفیت را پوشش می‌دهد.</summary>
    public static MeterClass? ByDemand(double demandM3H) =>
        Classes.FirstOrDefault(c => demandM3H <= c.MaxDemandM3H);

    /// <summary>کوچک‌ترین کلاسی که این زیربنا را پوشش می‌دهد.</summary>
    public static MeterClass? ByArea(double areaM2) =>
        Classes.FirstOrDefault(c => areaM2 <= c.MaxAreaM2);

    /// <summary>
    /// انتخاب نوع کنتور: بزرگ‌ترِ نتیجه‌ی ظرفیت و نتیجه‌ی زیربنا.
    /// </summary>
    /// <param name="totalDemandM3H">مجموع ظرفیت مصرف‌کننده‌های نقشه.</param>
    /// <param name="heatedAreaM2">
    /// زیربنای حرارتی (U.S) از مشخصات پروژه. <c>null</c> یعنی کاربر واردش نکرده.
    /// </param>
    /// <remarks>
    /// نبودِ هر کدام از دو ورودی <b>خطا</b> می‌دهد، نه حدس: انتخاب کنتور با یک
    /// ورودی، عددی می‌سازد که ممکن است کوچک‌تر از لازم باشد و روی سند مهرشده
    /// بنشیند. تصمیم صریح کارفرما.
    /// </remarks>
    public static MeterSelection Select(double totalDemandM3H, double? heatedAreaM2)
    {
        if (!double.IsFinite(totalDemandM3H) || totalDemandM3H <= 0)
            return new MeterSelection(null,
                "مصرف‌کننده‌ای روی نقشه نیست؛ ظرفیت کنتور قابل تعیین نیست.");

        if (heatedAreaM2 is not { } area || !double.IsFinite(area) || area <= 0)
            return new MeterSelection(null,
                "زیربنای حرارتی (U.S) وارد نشده؛ نوع کنتور قابل تعیین نیست.");

        var byDemand = ByDemand(totalDemandM3H);
        var byArea = ByArea(area);

        // فراتر از جدول، طرح از محدوده‌ی فشار ضعیف بیرون است.
        if (byDemand is null || byArea is null)
            return new MeterSelection(null, OutOfRange, byDemand, byArea);

        // «هر کدام بیشتر بود». مقایسه با کران ظرفیت انجام می‌شود نه با نام:
        // نام‌ها («G6»، «G10») رشته‌اند و مرتب‌سازی متنی‌شان G10 را پیش از G6
        // می‌گذارد — همان تله‌ای که در ترتیب سایز لوله هم هست.
        var chosen = byArea.MaxDemandM3H > byDemand.MaxDemandM3H ? byArea : byDemand;
        return new MeterSelection(chosen, null, byDemand, byArea);
    }

    /// <summary>یافتن کلاس با نام — برای بازخوانی انتخاب دستی کاربر از فایل نقشه.</summary>
    public static MeterClass? ByName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : Classes.FirstOrDefault(
                c => string.Equals(c.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>بازه‌ی ظرفیت یک کلاس، همان‌طور که در جدول مرجع نوشته شده.</summary>
    public static string DemandRange(MeterClass c) =>
        string.Format(CultureInfo.InvariantCulture, "{0:0.#} تا {1:0.#}",
                      c.MinDemandM3H, c.MaxDemandM3H);
}
