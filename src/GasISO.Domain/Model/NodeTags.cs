namespace GasISO.Domain.Model;

/// <summary>
/// برچسب استاندارد هر نوع گره — همان حرفی که روی نقشه کنارش نوشته می‌شود.
/// </summary>
/// <remarks>
/// <b>چرا یک مرجع واحد:</b> این حرف‌ها از سه جای مستقل بیرون می‌آیند — فرمان
/// تغییر نوع گره، ابزار لوله هنگام ساختن اولین گره، و پنل ترسیم دقیق — و در
/// دو جای دیگر <b>خوانده</b> می‌شوند: بوم صفحه و برگه‌ی A3. اگر هر کدام
/// فهرست خودش را داشته باشد، روزی یکی‌شان عقب می‌ماند و نقشه‌ی روی صفحه با
/// نقشه‌ی چاپی فرق می‌کند — همان اشتباهی که درباره‌ی علامت شیر یک‌بار نزدیک
/// بود تکرار شود.
/// </remarks>
public static class NodeTags
{
    /// <summary>علمک</summary>
    public const string ServiceInlet = "R";

    /// <summary>کنتور</summary>
    public const string Meter = "M";

    /// <summary>شیر</summary>
    public const string Valve = "V";

    /// <summary>
    /// برچسب پیش‌فرض این نوع گره، یا <c>null</c> اگر نوعش برچسبی ندارد.
    /// </summary>
    /// <param name="consumer">
    /// برای مصرف‌کننده، برچسب همان <b>کد استاندارد</b> اوست (GC، RC، …) تا
    /// جدول مصرف‌کننده‌های کادر عنوان و خودِ نقشه با یک نگاه به هم وصل شوند.
    /// </param>
    public static string? DefaultFor(NodeKind kind, ConsumerType? consumer = null) => kind switch
    {
        NodeKind.ServiceInlet => ServiceInlet,
        NodeKind.Meter => Meter,
        NodeKind.Valve => Valve,
        NodeKind.Consumer => consumer?.Code,
        _ => null
    };

    /// <summary>
    /// برچسبی که واقعاً باید کشیده شود: انتخاب کاربر، وگرنه پیش‌فرض نوع.
    /// </summary>
    /// <remarks>
    /// بازگشت به پیش‌فرض لازم است چون نقشه‌های ساخته‌شده پیش از اینکه شیر
    /// برچسب بگیرد، گره‌های شیرِ <b>بدون</b> برچسب دارند. بدون این، آن نقشه‌ها
    /// علامت شیر را می‌گرفتند ولی حرف <c>V</c> کنارش نبود و با نقشه‌های تازه
    /// فرق می‌کردند.
    /// <para>
    /// هر جایی که برچسب را <b>می‌کشد</b> باید از همین‌جا بگیرد، و آزمون برخورد
    /// ماوس هم همین‌طور — وگرنه جای دیده‌شده و جای قابل‌گرفتن از هم جدا می‌افتند.
    /// </para>
    /// </remarks>
    public static string? Effective(Node node) =>
        string.IsNullOrEmpty(node.Tag) ? DefaultFor(node.Kind, node.Consumer) : node.Tag;
}
