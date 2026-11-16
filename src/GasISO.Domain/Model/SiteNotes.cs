using System.Globalization;

namespace GasISO.Domain.Model;

/// <summary>
/// منبع مقداری که جای خالی یک بند توضیحات را پر می‌کند.
/// </summary>
/// <remarks>
/// <b>چرا enum و نه تشخیص از روی متن:</b> پیش‌تر پرکننده از روی <b>شماره‌ی
/// بند</b> حدس زده می‌شد (<c>Text.StartsWith("۵")</c>). وقتی بندهای «طبقه/واحد»
/// حذف شدند و بقیه دوباره شماره خوردند، آن شرط بی‌صدا از کار افتاد و متراژ کل
/// روی <b>هر برگه‌ی چاپ‌شده</b> به‌جای عدد، «.........» می‌نشست — خرابی‌ای که
/// نه کامپایلر می‌گرفت نه تست، چون متن هنوز درست بود و فقط عددش نبود.
/// <para>
/// حالا هر بند خودش می‌گوید جای خالی‌اش از کجا پر می‌شود، پس شماره‌گذاری مجدد
/// هیچ اثری ندارد.
/// </para>
/// </remarks>
public enum NoteBlank
{
    /// <summary>جای خالی ندارد، یا دستی پر می‌شود.</summary>
    None,

    /// <summary>متراژ کل لوله‌کشی، از خود نقشه — فیلد ۳ کادر عنوان.</summary>
    TotalLengthM,

    /// <summary>تعداد طبقات، از مشخصات پروژه — فیلد ۱.</summary>
    FloorCount,

    /// <summary>تعداد واحد، از مشخصات پروژه — فیلد ۲.</summary>
    UnitCount
}

/// <summary>
/// گزینه‌های بند سوم تعهدات — «در این ملک الزاماتی بایست…».
/// </summary>
/// <remarks>
/// <b>چرا enum و نه رشته:</b> این گزینه‌ها در فایل نقشه ذخیره می‌شوند و باید
/// سال‌ها بعد هم درست خوانده شوند. با رشته، ویرایش واژه‌های متن حقوقی —
/// که صریحاً مجاز است — انتخاب کاربر را بی‌صدا از کار می‌انداخت. نام عضو
/// ذخیره می‌شود نه عدد، پس جابه‌جا شدن ترتیب هم بی‌خطر است.
/// <para>
/// خودِ متن در <c>Export/Obligations</c> می‌ماند (متن حقوقی، کنار بقیه‌ی
/// بندها)؛ اینجا فقط <b>هویت</b> گزینه است.
/// </para>
/// </remarks>
public enum RequiredAppliance
{
    /// <summary>آبگرمکن فن دار</summary>
    FannedWaterHeater,

    /// <summary>پکیج فن دار</summary>
    FannedPackage,

    /// <summary>بخاری بدون دودکش</summary>
    FluelessHeater
}

/// <summary>
/// یک بند از «توضیحات» که ممکن است جای پرکردنی داشته باشد.
/// </summary>
/// <param name="Text">متن بند. جای خالی با <c>{0}</c> مشخص می‌شود.</param>
/// <param name="Blank">مقدار جای خالی از کجا می‌آید.</param>
public readonly record struct NoteLine(string Text, NoteBlank Blank = NoteBlank.None);

/// <summary>
/// متن ثابت «توضیحات» کادر عنوان، برگرفته از <c>Guide/یادداشت .xlsx</c>.
/// </summary>
/// <remarks>
/// واژه‌ها <b>عیناً</b> از همان فایل آمده‌اند و عمداً اصلاح نشده‌اند — این متن
/// روی سندی می‌رود که به شرکت گاز تحویل می‌شود و بازنویسی‌اش تصمیم کاربر است
/// نه برنامه.
/// <para>
/// <b>از ۱۴۰۵/۰۸/۲۵ مرجع برگه‌ی نمونه‌ی کارفرماست</b> (<c>new-appeariance</c>): بند
/// «ساختمان … طبقه … واحد است» برگشت (۳)، بقیه یکی جلو رفتند، و متراژ کل «متر»
/// است نه «متر مربع» — همان واژه‌ی نمونه.
/// </para>
/// <para>
/// دو جای متن در فایل اصلی علامت انتخاب داشت (<c>x</c> و <c>¨</c> که در
/// Wingdings مربع است). روی برگه، مربع‌ها برداری کشیده می‌شوند چون قلم برنامه
/// گلیف مربع ندارد.
/// </para>
/// <para>
/// <b>چرا در لایه‌ی دامنه است و نه کنار رندرر:</b> متن و منطق پرکردنش هیچ
/// وابستگی‌ای به WPF یا SkiaSharp ندارند، و همین‌جا بودن یعنی
/// <see cref="Fill"/> تست خودکار دارد. قاعده‌ی «متن ثابت جدا از کد ترسیم»
/// هم برقرار می‌ماند.
/// </para>
/// </remarks>
public static class SiteNotes
{
    public const string Title = "توضیحات";

    /// <summary>بندهای پیش از بند ساختمان (۳) و گزینه‌ی علمک (۴).</summary>
    public static readonly NoteLine[] Before =
    [
        new("۱- لوله کشی در محدوده گازرسانی است."),
        new("۲- محل کنتور در دسترس کلیه طبقات است.")
    ];

    /// <summary>بند ۳ — دو گزینه‌ی «نصب گردیده / نگردیده» با مربع انتخاب.</summary>
    /// <remarks>
    /// <b>تک‌انتخابی است:</b> علمک یا نصب شده یا نشده. کدام‌یک تیک بخورد در
    /// <c>ProjectMetadata.ServiceLineInstalled</c> ذخیره می‌شود؛ <c>null</c>
    /// یعنی هنوز تعیین نشده و هر دو مربع خالی چاپ می‌شوند تا روی کاغذ تیک بخورند.
    /// </remarks>
    public const string ServiceLineLead = "۴- علمک شرکت ملی گاز";
    public static readonly string[] ServiceLineOptions = ["نصب گردیده", "نگردیده"];

    /// <summary>
    /// آیا این گزینه‌ی بند ۳ باید تیک بخورد؟
    /// </summary>
    /// <param name="optionIndex">اندیس در <see cref="ServiceLineOptions"/>.</param>
    /// <param name="installed">
    /// انتخاب کاربر: <c>true</c> نصب گردیده، <c>false</c> نگردیده،
    /// <c>null</c> تعیین‌نشده.
    /// </param>
    /// <remarks>
    /// نگاشت اندیس به معنا <b>اینجا</b> است نه در رندرر، تا اگر روزی ترتیب یا
    /// واژه‌های گزینه‌ها عوض شد، تیک روی گزینه‌ی اشتباه نیفتد — همان درسی که
    /// <see cref="NoteBlank"/> از حدس‌زدن پرکننده از روی شماره‌ی بند گرفت.
    /// </remarks>
    public static bool IsServiceLineOptionTicked(int optionIndex, bool? installed) =>
        installed is { } value && (value ? optionIndex == 0 : optionIndex == 1);

    /// <summary>بندهای پس از گزینه‌ی علمک.</summary>
    public static readonly NoteLine[] After =
    [
        new("۵- متراژ کل لوله کشی {0} متر می باشد.", NoteBlank.TotalLengthM),

        // «اینجانب مجری پروژه فوق» ثابت است و جای خالی ندارد؛ تعهد بر عهده‌ی
        // مجری است و نامش از فرم مشخصات مجری می‌آید، نه دست‌نویس.
        new("۶- اینجانب مجری پروژه فوق تعهد می نمایم سیستم لوله کشی به مدت ۴۸ " +
            "ساعت تحت فشار ۳۰ پوند قرار گرفته و کلیه انشعابات دارای دودکش " +
            "مستقل و استاندارد می باشد.")
    ];

    /// <summary>
    /// بند ۳ — «ساختمان … طبقه … واحد است.» با دو جای خالی.
    /// </summary>
    /// <remarks>
    /// تنها بندی است که دو جای خالی دارد، پس <see cref="NoteLine"/> (یک جای خالی)
    /// نیست و جدا ساخته می‌شود؛ مقدار ناشناخته همان <see cref="EmptyBlank"/> می‌شود.
    /// </remarks>
    public static string BuildingLine(ProjectMetadata metadata)
    {
        string floors = Fill(new NoteLine("{0}", NoteBlank.FloorCount), new DrawingSummary(), metadata);
        string units = Fill(new NoteLine("{0}", NoteBlank.UnitCount), new DrawingSummary(), metadata);
        return $"۳- ساختمان{floors}طبقه{units}واحد است.";
    }

    /// <summary>تعهدنامه‌ی اجناس — در فایل اصلی زیر جدول ظرفیت نشسته بود.</summary>
    public const string MaterialsUndertaking =
        "شرکت مجری متعهد می گردد کلیه اجناس مصرفی لوله و اتصالات از نوع استاندارد " +
        "شرکت ملی گاز ایران بوده و هرگونه مسئولیتی را در این مورد به عهده می گیرد.";

    /// <summary>جای خالیِ پرنشده — فاصله‌ای که دستی روی کاغذ پر می‌شود.</summary>
    public const string EmptyBlank = " ......... ";

    /// <summary>
    /// متن بند با جای خالیِ پرشده از داده‌ی نقشه.
    /// </summary>
    /// <remarks>
    /// مقداری که برنامه نمی‌داند، <see cref="EmptyBlank"/> می‌شود تا کاربر روی
    /// کاغذ بنویسدش — همان رفتاری که بقیه‌ی کادر عنوان دارد. عدد ساختگی روی
    /// سندی که مهر و امضا می‌شود، بدتر از جای خالی است.
    /// </remarks>
    public static string Fill(NoteLine note, DrawingSummary summary, ProjectMetadata metadata)
    {
        string? value = note.Blank switch
        {
            NoteBlank.TotalLengthM =>
                summary.TotalLengthM.ToString("0.##", CultureInfo.InvariantCulture),
            NoteBlank.FloorCount => metadata.FloorCount?.ToString(CultureInfo.InvariantCulture),
            NoteBlank.UnitCount => metadata.UnitCount?.ToString(CultureInfo.InvariantCulture),
            _ => null
        };

        string filled = string.IsNullOrWhiteSpace(value) ? EmptyBlank : $" {value} ";
        return note.Text.Replace("{0}", filled);
    }
}
