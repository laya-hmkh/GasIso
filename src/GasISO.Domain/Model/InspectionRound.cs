namespace GasISO.Domain.Model;

/// <summary>نتیجه‌ی یک نوبت بازرسی.</summary>
public enum InspectionOutcome
{
    /// <summary>این نوبت هنوز انجام نشده — روی برگه خالی می‌ماند.</summary>
    None,

    /// <summary>تأیید — «تأیید می‌باشد» و «قبول».</summary>
    Approved,

    /// <summary>اشکال دارد — فهرست اشکالات و «مردود».</summary>
    Defects
}

/// <summary>
/// یک ردیف «شرح اشکالات / تأییدیه» در صفحه‌ی دوم برگه (فرم بازرسی).
/// </summary>
/// <remarks>
/// فرم نمونه‌ی کارفرما (<c>new-appeariance/page-2.jpg</c>، ۱۴۰۵/۰۸/۲۵) چهار ردیف
/// نوبت بازرسی دارد. هر نوبتی که تکمیل شود، مهر بازرس در خانه‌ی «مهر و امضاء» آن
/// ردیف و متن اشکالات یا «تأیید» جلویش چاپ می‌شود. مهر ثابت است و به نتیجه ربطی
/// ندارد. فقط لایسنس دارای نقش «بازرس» این بخش را پر می‌کند.
/// <para>
/// مثل مشخصات تأییدکننده، <b>زیر مُهر ثبت نیست</b>: بازرسی پس از ثبت و روی
/// نقشه‌ی دریافتی انجام می‌شود و نباید نقشه را «دستکاری‌شده» کند.
/// </para>
/// </remarks>
public sealed class InspectionRound
{
    /// <summary>تعداد ردیف‌های فرم.</summary>
    public const int Count = 4;

    public InspectionOutcome Outcome { get; set; }

    /// <summary>اشکالات، هر کدام یک بند؛ فقط وقتی نتیجه «اشکال دارد» است چاپ می‌شوند.</summary>
    public List<string> Defects { get; set; } = [];

    /// <summary>نام بازرسِ این نوبت.</summary>
    public string? InspectorName { get; set; }

    /// <summary>شماره‌ی کارمندی بازرس.</summary>
    public string? EmployeeNumber { get; set; }

    /// <summary>تاریخ بازرسی (شمسی، متن آزاد).</summary>
    public string? Date { get; set; }

    /// <summary>این نوبت تکمیل شده و روی برگه چاپ می‌شود؟</summary>
    public bool IsComplete => Outcome != InspectionOutcome.None;

    /// <summary>اشکالات بی‌متن کنار گذاشته می‌شوند.</summary>
    public IReadOnlyList<string> CleanDefects =>
        Defects.Where(d => !string.IsNullOrWhiteSpace(d)).Select(d => d.Trim()).ToList();

    public InspectionRound Copy() => new()
    {
        Outcome = Outcome,
        Defects = [.. Defects],
        InspectorName = InspectorName,
        EmployeeNumber = EmployeeNumber,
        Date = Date
    };

    /// <summary>
    /// همیشه دقیقاً <see cref="Count"/> ردیف: فایل قدیمی بی‌این بخش، یا فایلی با
    /// ردیف کم و زیاد، به همان چهار ردیف فرم برمی‌گردد.
    /// </summary>
    public static List<InspectionRound> Normalize(IEnumerable<InspectionRound?>? rounds)
    {
        var list = (rounds ?? []).Take(Count).Select(r => r ?? new InspectionRound()).ToList();
        while (list.Count < Count) list.Add(new InspectionRound());
        return list;
    }
}
