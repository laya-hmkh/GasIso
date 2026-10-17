namespace GasISO.Domain.Model;

/// <summary>انواع اتصالات جدول «نوع اجناس بکار برده شده» — فیلد ۹ کادر عنوان.</summary>
public enum FittingKind
{
    /// <summary>زانویی</summary>
    Elbow,
    /// <summary>تبدیل</summary>
    Reducer,
    /// <summary>بوشن</summary>
    Coupling,
    /// <summary>سه‌راهی</summary>
    Tee,
    /// <summary>شیر</summary>
    Valve
}

/// <summary>نوع اتصال — ستون‌های جدول اتصالات.</summary>
public enum JointType
{
    /// <summary>جوشی</summary>
    Welded,
    /// <summary>دنده‌ای</summary>
    Threaded
}

/// <summary>تعداد یک نوع اتصال به تفکیک جوشی و دنده‌ای.</summary>
public sealed class JointCount
{
    public int Welded { get; set; }
    public int Threaded { get; set; }

    public int Total => Welded + Threaded;
}

/// <summary>
/// جدول اتصالات — فیلد ۹.
/// طبق راهنما این مقادیر <b>دستی</b> ثبت می‌شوند، ولی برنامه برای انواعی که
/// از هندسه‌ی نقشه قابل استخراج‌اند مقدار پیشنهادی می‌دهد (<see cref="FittingEstimator"/>).
/// </summary>
public sealed class FittingCounts
{
    public JointCount Elbow { get; set; } = new();
    public JointCount Reducer { get; set; } = new();
    public JointCount Coupling { get; set; } = new();
    public JointCount Tee { get; set; } = new();
    public JointCount Valve { get; set; } = new();

    public JointCount this[FittingKind kind] => kind switch
    {
        FittingKind.Elbow => Elbow,
        FittingKind.Reducer => Reducer,
        FittingKind.Coupling => Coupling,
        FittingKind.Tee => Tee,
        FittingKind.Valve => Valve,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>آیا کاربر هیچ عددی وارد نکرده است؟</summary>
    public bool IsEmpty => Enum.GetValues<FittingKind>().All(k => this[k].Total == 0);

    public static string PersianName(FittingKind kind) => kind switch
    {
        FittingKind.Elbow => "زانویی",
        FittingKind.Reducer => "تبدیل",
        FittingKind.Coupling => "بوشن",
        FittingKind.Tee => "سه‌راهی",
        FittingKind.Valve => "شیر",
        _ => kind.ToString()
    };
}
