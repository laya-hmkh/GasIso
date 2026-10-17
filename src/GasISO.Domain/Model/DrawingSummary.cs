using GasISO.Domain.Sizing;

namespace GasISO.Domain.Model;

/// <summary>یک ردیف جدول مصرف‌کننده‌ها در کادر عنوان — فیلد ۱۸.</summary>
/// <param name="Code">علامت اختصاری، مثلاً <c>GC</c>.</param>
/// <param name="NameFa">نام فارسی مصرف‌کننده.</param>
/// <param name="UnitDemand">ظرفیت استاندارد هر دستگاه (مترمکعب بر ساعت).</param>
/// <param name="Count">تعداد شمرده‌شده از روی نقشه.</param>
public sealed record ConsumerLine(string Code, string NameFa, double UnitDemand, int Count)
{
    /// <summary>مصرف کل این نوع = ظرفیت × تعداد.</summary>
    public double TotalDemand => UnitDemand * Count;
}

/// <summary>
/// همه‌ی مقادیری که کادر عنوان به‌صورت خودکار از نقشه می‌گیرد.
/// شماره‌ی فیلدها با <c>data/titleblock-fields.json</c> مطابقت دارد.
/// </summary>
public sealed class DrawingSummary
{
    /// <summary>فیلد ۳ — متراژ کل لوله‌کشی بر حسب متر.</summary>
    public double TotalLengthM { get; init; }

    /// <summary>
    /// فیلد ۸ — متراژ لوله به تفکیک سایز اینچ بر حسب متر،
    /// <b>به ترتیب صعودی سایز</b> (همان ترتیب کاتالوگ، نه الفبایی).
    /// </summary>
    public IReadOnlyList<(PipeSize Size, double LengthM)> LengthBySizeM { get; init; } = [];

    /// <summary>فیلد ۱۵ — دورترین نقطه‌ی مصرف (L) بر حسب متر.</summary>
    public double LongestRunM { get; init; }

    /// <summary>فیلد ۱۸ — تعداد و مصرف هر نوع مصرف‌کننده.</summary>
    public IReadOnlyList<ConsumerLine> Consumers { get; init; } = [];

    /// <summary>فیلد ۱۹ — جمع کل مصرف بر حسب مترمکعب بر ساعت.</summary>
    public double TotalDemand => Consumers.Sum(c => c.TotalDemand);

    /// <summary>فیلد ۱۹ — جمع تعداد مصرف‌کننده‌ها.</summary>
    public int TotalConsumerCount => Consumers.Sum(c => c.Count);

    /// <summary>
    /// فیلد ۹ — تعداد پیشنهادی اتصالات از روی هندسه‌ی نقشه.
    /// عدد نهایی دستی است؛ این فقط پیشنهاد است.
    /// </summary>
    public IReadOnlyDictionary<FittingKind, int> SuggestedFittings { get; init; } =
        new Dictionary<FittingKind, int>();

    /// <summary>آیا نقشه برای تولید خروجی به‌قدر کافی کامل است؟</summary>
    public bool IsComplete { get; init; }

    /// <summary>در صورت ناقص بودن، دلیلش برای نمایش به کاربر.</summary>
    public string? IncompleteReason { get; init; }

    /// <summary>
    /// نوع کنتور — انتخاب دستی کاربر، وگرنه محاسبه از جدول.
    /// </summary>
    /// <remarks>
    /// <c>Class</c> برابر <c>null</c> یعنی قابل تعیین نبود و <c>Problem</c>
    /// می‌گوید چرا. روی برگه در آن حالت «—» چاپ می‌شود، نه عددی حدسی.
    /// </remarks>
    public MeterSelection Meter { get; init; } = new(null, null);

    /// <summary>آیا نوع کنتور را کاربر دستی انتخاب کرده است؟</summary>
    public bool MeterIsManual { get; init; }

    /// <summary>
    /// ساخت خلاصه از روی شبکه. سایزبندی باید از پیش اجرا شده باشد.
    /// </summary>
    /// <param name="metadata">
    /// مشخصات پروژه، برای انتخاب نوع کنتور (زیربنای حرارتی و انتخاب دستی).
    /// بدون آن، نوع کنتور تعیین نمی‌شود.
    /// </param>
    public static DrawingSummary Build(GasNetwork network, ProjectMetadata? metadata = null)
    {
        string? reason = null;
        if (network.ServiceInlet is null) reason = "علمک تعریف نشده است.";
        else if (network.Pipes.Count == 0) reason = "هیچ لوله‌ای ترسیم نشده است.";
        else if (!network.Nodes.Any(n => n.Kind == NodeKind.Consumer))
            reason = "هیچ مصرف‌کننده‌ای تعریف نشده است.";

        var consumers = network.Nodes
            .Where(n => n.Kind == NodeKind.Consumer && n.Consumer is not null)
            .GroupBy(n => n.Consumer!.Code)
            .Select(g =>
            {
                var first = g.First().Consumer!;
                return new ConsumerLine(first.Code, first.NameFa, first.Demand, g.Count());
            })
            .OrderByDescending(c => c.TotalDemand)
            .ToList();

        // نوع کنتور از مجموع ظرفیت مصرف‌کننده‌ها و زیربنای حرارتی می‌آید؛ هر
        // کدام بزرگ‌تر بود. انتخاب دستی کاربر بر هر دو مقدم است.
        double totalDemand = consumers.Sum(c => c.TotalDemand);
        var manual = MeterCatalog.ByName(metadata?.MeterTypeOverride);
        var meter = manual is not null
            ? new MeterSelection(manual, null)
            : MeterCatalog.Select(totalDemand, metadata?.HeatedAreaM2);

        return new DrawingSummary
        {
            Meter = meter,
            MeterIsManual = manual is not null,
            TotalLengthM = network.TotalLengthCm() / 100.0,
            LengthBySizeM = network.TotalLengthBySizeCm()
                .Select(e => (e.Size, LengthM: e.LengthCm / 100.0)).ToList(),
            LongestRunM = reason is null ? network.LongestRunCm() / 100.0 : 0,
            SuggestedFittings = FittingEstimator.Estimate(network),
            Consumers = consumers,
            IsComplete = reason is null,
            IncompleteReason = reason
        };
    }
}
