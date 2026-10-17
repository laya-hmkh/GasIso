using GasISO.Domain.Model;

namespace GasISO.App.Export;

/// <summary>
/// متن ثابت تعهدات که در ستون «مشخصات پروژه» کادر عنوان چاپ می‌شود.
/// </summary>
/// <remarks>
/// جدا از رندرر نگه داشته شده تا اصلاح واژه‌ها نیازی به دست زدن به کد ترسیم
/// نداشته باشد. این متن <b>حقوقی</b> است و به مبحث ۲۲ مقررات ملی ساختمان
/// ارجاع می‌دهد؛ تغییر واژگانش باید با همان دقتی انجام شود که برای جدول ظرفیت
/// لازم است — نه سرخود.
/// <para>
/// بند سوم عمداً به سه تکه شکسته شده چون وسطش سه مربع انتخاب دارد که برداری
/// کشیده می‌شوند، نه با نویسه‌ی <c>☐</c> که قلم برنامه آن را ندارد.
/// </para>
/// </remarks>
public static class Obligations
{
    public const string First =
        "۱- طبق مبحث ۲۲ مقررات ملی ساختمان مسئولیت های ناشی از نظارت لوله کشی گاز " +
        "۲ سال می باشد و مالک بهره بردار و یا مسئول نگهداری ساختمان موظف است هر " +
        "۲ سال یکبار نسبت به درخواست بازرسی مجدد لوله کشی توسط ناظرین گاز سازمان " +
        "نظام مهندسی ساختمان اقدام نماید.";

    public const string Second =
        "۲- هر گونه استفاده از دستگاه گازسوز غیر استاندارد، عدم نصب توسط نصاب مجاز، " +
        "دستکاری لوله کشی و اضافه نمودن انشعاب غیر قانونی بوده و مسئولیت آن به " +
        "عهده ی مالک یا بهره بردار می باشد.";

    public const string ThirdLead =
        "۳- در این ملک الزاماتی بایست:";

    /// <summary>
    /// گزینه‌های بند سوم، به ترتیبی که روی برگه چاپ می‌شوند.
    /// </summary>
    /// <remarks>
    /// <b>هویت</b> گزینه از لایه‌ی دامنه می‌آید (<see cref="RequiredAppliance"/>)
    /// و در فایل نقشه با <b>نام</b> ذخیره می‌شود؛ اینجا فقط واژه‌های چاپی است.
    /// این جدایی لازم است چون متن حقوقی صریحاً قابل ویرایش اعلام شده، و اگر
    /// انتخاب کاربر به همان رشته گره می‌خورد، اصلاح یک واژه تیک‌های نقشه‌های
    /// ذخیره‌شده را بی‌صدا از کار می‌انداخت.
    /// </remarks>
    public static readonly IReadOnlyList<RequiredAppliance> Appliances =
    [
        RequiredAppliance.FannedWaterHeater,
        RequiredAppliance.FannedPackage,
        RequiredAppliance.FluelessHeater
    ];

    /// <summary>واژه‌ی چاپی هر گزینه‌ی بند سوم.</summary>
    public static string NameOf(RequiredAppliance appliance) => appliance switch
    {
        RequiredAppliance.FannedWaterHeater => "آبگرمکن فن دار",
        RequiredAppliance.FannedPackage => "پکیج فن دار",
        RequiredAppliance.FluelessHeater => "بخاری بدون دودکش",
        _ => appliance.ToString()
    };

    /// <summary>واژه‌های گزینه‌ها — برای اندازه‌گیری ارتفاع متن.</summary>
    public static IEnumerable<string> Options => Appliances.Select(NameOf);

    public const string ThirdTail =
        "استاندارد مطابق ظرفیت طرح قرار گرفته و مالک متعهد گردیده جهت بهره برداری " +
        "از خدمات نصاب مجاز استفاده نموده و همچنین هرگونه تغییر در نوع دستگاه، " +
        "هواکش و یا دودکش های آن بایستی مجدداً به تایید دستگاه نظارت رسانیده شود.";
}
