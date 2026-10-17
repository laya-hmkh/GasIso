using GasISO.Domain.Geometry;

namespace GasISO.Domain.Model;

/// <summary>نقش یک گره در شبکه‌ی گاز.</summary>
public enum NodeKind
{
    /// <summary>گره اتصال ساده (زانو، سه‌راه، …)</summary>
    Junction,
    /// <summary>علمک — نقطه‌ی شروع انشعاب از شبکه‌ی شهری</summary>
    ServiceInlet,
    /// <summary>رگلاتور (فشارشکن)</summary>
    Regulator,
    /// <summary>کنتور</summary>
    Meter,
    /// <summary>شیر</summary>
    Valve,
    /// <summary>مصرف‌کننده‌ی نهایی</summary>
    Consumer
}

/// <summary>یک گره در نقشه.</summary>
public sealed class Node
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Point3 Position { get; set; }
    public NodeKind Kind { get; set; } = NodeKind.Junction;

    /// <summary>در صورتی که <see cref="Kind"/> برابر <see cref="NodeKind.Consumer"/> باشد.</summary>
    public ConsumerType? Consumer { get; set; }

    /// <summary>برچسب نمایشی روی نقشه (مثلاً R، GC، RC).</summary>
    public string? Tag { get; set; }

    /// <summary>
    /// جابه‌جایی برچسب نسبت به گره، بر حسب پیکسل صفحه.
    /// </summary>
    /// <remarks>
    /// روی نقشه‌ی شلوغ، برچسب پیش‌فرض روی لوله یا برچسب همسایه می‌افتد و کاربر
    /// باید بتواند کنارش بزند. واحد پیکسل است نه سانتی‌متر، چون برچسب توضیح
    /// نقشه است نه جزئی از هندسه‌ی لوله‌کشی؛ با زوم نباید بزرگ و کوچک شود.
    /// </remarks>
    public double TagOffsetX { get; set; }
    public double TagOffsetY { get; set; }

    public override string ToString() => $"{Kind}{(Tag is null ? "" : $" [{Tag}]")} @ {Position}";
}

/// <summary>یک پاره‌لوله بین دو گره.</summary>
public sealed class Pipe
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Node From { get; init; }
    public required Node To { get; init; }

    /// <summary>سایز پیشنهادی موتور سایزبندی.</summary>
    public PipeSize? ComputedSize { get; set; }

    /// <summary>سایز دستی کاربر — در صورت مقداردهی بر <see cref="ComputedSize"/> اولویت دارد.</summary>
    public PipeSize? OverrideSize { get; set; }

    public PipeSize? EffectiveSize => OverrideSize ?? ComputedSize;

    /// <summary>طول واقعی لوله به سانتی‌متر.</summary>
    public double LengthCm => From.Position.DistanceTo(To.Position);

    /// <summary>بار تجمعی پایین‌دست این لوله (مترمکعب بر ساعت).</summary>
    public double CumulativeDemand { get; set; }

    /// <summary>
    /// آیا این لوله روی مسیر علمک تا کنتور است؟ چنین لوله‌ای طبق ضوابط
    /// هرگز نباید کمتر از ۱ اینچ باشد. مقدارش در هر بار سایزبندی محاسبه می‌شود.
    /// </summary>
    public bool IsServiceLine { get; set; }

    public override string ToString() => $"{LengthCm:0} cm  Q={CumulativeDemand:0.##}  {EffectiveSize}";
}
