using GasISO.Domain.Geometry;

namespace GasISO.Domain.Model;

/// <summary>نوع جزء پلان.</summary>
/// <remarks>
/// عضو تازه همیشه به <b>انتهای</b> فهرست اضافه می‌شود. فایل نقشه enum را با
/// نام ذخیره می‌کند نه عدد، پس ترتیب برای خواندن فایل‌های قدیمی اهمیتی ندارد؛
/// ولی همین قاعده باعث می‌شود اگر روزی جایی به ترتیب تکیه شد، چیزی نشکند.
/// </remarks>
public enum PlanElementKind
{
    /// <summary>دیوار</summary>
    Wall,
    /// <summary>در</summary>
    Door,
    /// <summary>پنجره</summary>
    Window,

    /// <summary>مسیر لوله‌کشی روی پلان.</summary>
    /// <remarks>
    /// <b>این خط سند محاسباتی نیست.</b> سایزبندی و متراژ همچنان فقط از شبکه‌ی
    /// ایزومتریک (<c>GasNetwork</c>) می‌آید؛ این فقط نمایش مسیر روی پلان
    /// ساختمان است تا مجری بداند لوله از کجای ساختمان رد می‌شود. اگر روزی
    /// طول این خطوط وارد متراژ شود، دو منبع حقیقت برای یک عدد ساخته می‌شود و
    /// همان دسته خرابی برمی‌گردد که کل این پروژه از آن پرهیز دارد.
    /// </remarks>
    PipeRoute
}

/// <summary>یک پاره‌خط روی پلان — دیوار، در یا پنجره.</summary>
public sealed class PlanElement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public PlanElementKind Kind { get; set; } = PlanElementKind.Wall;
    public Point2 Start { get; set; }
    public Point2 End { get; set; }

    /// <summary>
    /// رنگ دلخواه این خط به شکل <c>#RRGGBB</c>، یا <c>null</c> برای رنگ
    /// پیش‌فرضِ نوع خط.
    /// </summary>
    /// <remarks>
    /// <b>چرا nullable و نه یک رنگ همیشه‌پر:</b> اگر هر خط رنگ صریح داشت،
    /// نقشه‌های قدیمی باید هنگام خواندن رنگ می‌گرفتند و از آن پس اگر روزی رنگ
    /// پیش‌فرض دیوار عوض می‌شد، دیگر تغییر نمی‌کردند. با <c>null</c> «پیش‌فرض
    /// نوع» یک وضعیت واقعی می‌ماند، فایل‌های قدیمی بدون تغییر باز می‌شوند، و
    /// فایل نقشه هم برای خطوطی که رنگ دلخواه ندارند شلوغ نمی‌شود.
    /// </remarks>
    public string? ColorHex { get; set; }

    public double LengthCm => Start.DistanceTo(End);

    public static string PersianName(PlanElementKind kind) => kind switch
    {
        PlanElementKind.Wall => "دیوار",
        PlanElementKind.Door => "در",
        PlanElementKind.Window => "پنجره",
        PlanElementKind.PipeRoute => "مسیر لوله",
        _ => kind.ToString()
    };

    public override string ToString() => $"{PersianName(Kind)} {LengthCm:0} cm";
}

/// <summary>
/// رنگ‌های در دسترس برای خطوط پلان.
/// </summary>
/// <remarks>
/// <b>چرا پالت ثابت و نه انتخابگر آزاد رنگ:</b> خروجی این برنامه سند فنی چاپی
/// روی کاغذ سفید A3 است. با انتخابگر آزاد، کاربر می‌تواند رنگ روشنی بردارد که
/// در چاپ محو می‌شود یا رنگی که با <b>کد رنگ استاندارد سایز لوله</b> اشتباه
/// گرفته شود. همه‌ی رنگ‌های زیر روی سفید تیره و خوانا هستند.
/// <para>
/// <c>null</c> در ابتدای فهرست عمدی است: گزینه‌ی «پیش‌فرض نوع» تا کاربر بتواند
/// خطی را به ظاهر استاندارد برگرداند.
/// </para>
/// </remarks>
public static class PlanPalette
{
    /// <summary>رنگ پیش‌فرض هر نوع خط، وقتی رنگ دلخواهی انتخاب نشده باشد.</summary>
    public static string DefaultFor(PlanElementKind kind) => kind switch
    {
        PlanElementKind.Wall => "#222222",
        PlanElementKind.Door => "#8B5A2B",
        PlanElementKind.Window => "#2E74B5",
        // بنفش عمداً انتخاب شده: به هیچ‌کدام از نُه رنگ استاندارد سایز لوله
        // نزدیک نیست. رنگ قرمز، مسیر لوله را روی برگه شبیه لوله‌ی ¾ اینچ
        // (#E71224) نشان می‌داد و همان اشتباهی را می‌ساخت که کد رنگ باید از
        // آن جلوگیری کند.
        PlanElementKind.PipeRoute => "#8E24AA",
        _ => "#222222"
    };

    /// <summary>رنگ مؤثر یک خط — دلخواه کاربر، وگرنه پیش‌فرض نوعش.</summary>
    public static string EffectiveColor(PlanElement element) =>
        element.ColorHex ?? DefaultFor(element.Kind);

    /// <summary>رنگ‌های پالت، به‌همراه نامشان. <c>null</c> یعنی پیش‌فرض نوع.</summary>
    public static IReadOnlyList<(string? Hex, string NameFa)> Swatches { get; } =
    [
        (null,      "پیش‌فرض نوع"),
        ("#222222", "مشکی"),
        ("#B03A2E", "آجری"),
        ("#D35400", "نارنجی"),
        ("#B7950B", "خردلی"),
        ("#1E8449", "سبز"),
        ("#117A8B", "فیروزه‌ای"),
        ("#2E74B5", "آبی"),
        ("#6C3483", "بنفش"),
        ("#5D6D7E", "خاکستری")
    ];

    /// <summary>آیا این رشته یک رنگ مجاز پالت است؟</summary>
    public static bool IsKnown(string? hex) =>
        hex is null || Swatches.Any(s => s.Hex == hex);
}

/// <summary>یک متن روی پلان — معمولاً نام اتاق.</summary>
public sealed class PlanLabel
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Point2 Position { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>
/// نمادهایی که روی پلان گذاشته می‌شوند.
/// </summary>
/// <remarks>
/// <b>عمداً فقط همین سه تا:</b> علمک، کنتور و شیر. اینها اجزائی‌اند که مجری
/// باید <b>جایشان در ساختمان</b> را بداند. مصرف‌کننده و اتصال ساده اینجا نیستند:
/// جای مصرف‌کننده از نقشه‌ی ایزومتریک و کد کنارش معلوم است، و آوردنشان به پلان
/// دو منبع حقیقت برای یک چیز می‌ساخت.
/// <para>
/// enum جدا از <see cref="NodeKind"/> است تا قالب فایل نتواند نماد بی‌معنایی
/// مثل «سه‌راه» یا «مصرف‌کننده» روی پلان بپذیرد. عضو تازه به <b>انتهای</b>
/// فهرست اضافه شود.
/// </para>
/// </remarks>
public enum PlanSymbolKind
{
    /// <summary>علمک</summary>
    ServiceInlet,
    /// <summary>کنتور</summary>
    Meter,
    /// <summary>شیر</summary>
    Valve
}

/// <summary>
/// یک نماد نقطه‌ای روی پلان — علمک، کنتور یا شیر.
/// </summary>
/// <remarks>
/// <b>چرا زاویه ذخیره نمی‌شود:</b> نماد باید در امتداد مسیر لوله بنشیند، و
/// مسیر لوله ممکن است بعداً جابه‌جا یا بازکشیده شود. اگر زاویه ذخیره می‌شد،
/// نماد روی زاویه‌ی کهنه جا می‌ماند و کاربر باید دستی درستش می‌کرد. به‌جایش
/// زاویه در زمان ترسیم از نزدیک‌ترین مسیر لوله حساب می‌شود — همان کاری که
/// <c>NodeSymbol.PipeAngle</c> روی نقشه‌ی ایزومتریک می‌کند.
/// </remarks>
public sealed class PlanSymbol
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public PlanSymbolKind Kind { get; set; }
    public Point2 Position { get; set; }

    public static string PersianName(PlanSymbolKind kind) => kind switch
    {
        PlanSymbolKind.ServiceInlet => "علمک",
        PlanSymbolKind.Meter => "کنتور",
        PlanSymbolKind.Valve => "شیر",
        _ => kind.ToString()
    };

    /// <summary>
    /// نوع گره‌ی متناظر، تا نماد از همان مرجعی کشیده شود که ایزومتریک از آن
    /// تغذیه می‌شود (<c>Rendering/NodeSymbol</c>) و برچسبش از <see cref="NodeTags"/>.
    /// </summary>
    public NodeKind ToNodeKind() => Kind switch
    {
        PlanSymbolKind.ServiceInlet => NodeKind.ServiceInlet,
        PlanSymbolKind.Meter => NodeKind.Meter,
        PlanSymbolKind.Valve => NodeKind.Valve,
        _ => NodeKind.Junction
    };

    public override string ToString() => $"{PersianName(Kind)} @ {Position}";
}

/// <summary>
/// پلان ساختمان که کاربر با دست می‌کشد.
/// </summary>
/// <remarks>
/// طبق راهنما، برای ساختمان‌های جدید تصویر پلان درج می‌شود و برای نقشه‌های
/// قدیمی کاربر باید بتواند پلان را در خود برنامه بکشد. این مدل مربوط به حالت دوم است.
/// </remarks>
public sealed class BuildingPlan
{
    private readonly List<PlanElement> _elements = [];
    private readonly List<PlanLabel> _labels = [];
    private readonly List<PlanSymbol> _symbols = [];

    public IReadOnlyList<PlanElement> Elements => _elements;
    public IReadOnlyList<PlanLabel> Labels => _labels;

    /// <summary>نمادهای نقطه‌ای پلان — علمک، کنتور و شیر.</summary>
    public IReadOnlyList<PlanSymbol> Symbols => _symbols;

    public bool IsEmpty =>
        _elements.Count == 0 && _labels.Count == 0 && _symbols.Count == 0;

    public PlanElement Add(PlanElement element)
    {
        if (!_elements.Contains(element)) _elements.Add(element);
        return element;
    }

    public PlanLabel Add(PlanLabel label)
    {
        if (!_labels.Contains(label)) _labels.Add(label);
        return label;
    }

    public PlanSymbol Add(PlanSymbol symbol)
    {
        if (!_symbols.Contains(symbol)) _symbols.Add(symbol);
        return symbol;
    }

    public void Remove(PlanElement element) => _elements.Remove(element);
    public void Remove(PlanLabel label) => _labels.Remove(label);
    public void Remove(PlanSymbol symbol) => _symbols.Remove(symbol);

    public void Clear()
    {
        _elements.Clear();
        _labels.Clear();
        _symbols.Clear();
    }

    /// <summary>
    /// زاویه‌ی نمایش یک نماد روی صفحه، بر حسب درجه — در امتداد نزدیک‌ترین مسیر لوله.
    /// </summary>
    /// <remarks>
    /// قرینه‌ی <c>NodeSymbol.PipeAngle</c> روی نقشه‌ی ایزومتریک: علامت باید «روی
    /// خط» بنشیند، نه عمود یا زاویه‌دار روی آن. اگر مسیر لوله‌ای نزدیک نباشد،
    /// صفر برمی‌گردد و نماد صاف کشیده می‌شود.
    /// <para>
    /// فقط <see cref="PlanElementKind.PipeRoute"/> شمرده می‌شود، نه دیوار: نماد
    /// شیر و کنتور روی <b>لوله</b> می‌نشیند و هم‌راستا شدنش با دیوارِ پشت سرش
    /// گمراه‌کننده بود.
    /// </para>
    /// </remarks>
    /// <param name="maxDistanceCm">
    /// دورتر از این فاصله، مسیر لوله دیگر «مسیرِ این نماد» شمرده نمی‌شود.
    /// </param>
    public double SymbolAngleDegrees(PlanSymbol symbol, double maxDistanceCm = 60)
    {
        double best = maxDistanceCm;
        Point2? from = null, to = null;

        foreach (var element in _elements)
        {
            if (element.Kind != PlanElementKind.PipeRoute) continue;

            double d = DistanceToSegment(symbol.Position, element.Start, element.End);
            if (d > best) continue;

            best = d;
            from = element.Start;
            to = element.End;
        }

        if (from is not { } a || to is not { } b) return 0;

        double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180.0 / Math.PI;

        // متن و نماد هرگز وارونه نشوند — همان قاعده‌ی برچسب لوله.
        if (angle > 90) angle -= 180;
        else if (angle < -90) angle += 180;

        return angle;
    }

    private static double DistanceToSegment(Point2 p, Point2 a, Point2 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double lengthSq = dx * dx + dy * dy;
        if (lengthSq < 1e-9) return p.DistanceTo(a);

        double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSq, 0, 1);
        return p.DistanceTo(new Point2(a.X + t * dx, a.Y + t * dy));
    }

    /// <summary>محدوده‌ی اشغال‌شده‌ی پلان — برای جا دادن آن در کادر برگه.</summary>
    /// <returns><c>false</c> اگر پلان خالی باشد.</returns>
    public bool TryGetBounds(out Point2 min, out Point2 max)
    {
        min = max = Point2.Zero;
        if (IsEmpty) return false;

        var xs = new List<double>();
        var ys = new List<double>();

        foreach (var e in _elements)
        {
            xs.Add(e.Start.X); xs.Add(e.End.X);
            ys.Add(e.Start.Y); ys.Add(e.End.Y);
        }
        foreach (var l in _labels)
        {
            xs.Add(l.Position.X);
            ys.Add(l.Position.Y);
        }
        foreach (var s in _symbols)
        {
            xs.Add(s.Position.X);
            ys.Add(s.Position.Y);
        }

        min = new Point2(xs.Min(), ys.Min());
        max = new Point2(xs.Max(), ys.Max());
        return true;
    }
}
