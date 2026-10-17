using GasISO.Domain.Model;

namespace GasISO.Domain.Geometry;

/// <summary>جای نهایی یک برچسب روی سطح ترسیم.</summary>
/// <param name="Origin">خط پایه‌ی متن (چپ، پایین) — همان چیزی که به رسم متن می‌رود.</param>
/// <param name="Bounds">کادر برچسب: برای آزمون برخورد ماوس و پرهیز برچسب‌های بعدی.</param>
/// <param name="Automatic">اگر <c>false</c>، کاربر خودش جایش را تعیین کرده است.</param>
public readonly record struct LabelBox(Point2 Origin, Rect2 Bounds, bool Automatic);

/// <summary>
/// جای‌گذاری هوشمند برچسب گره‌ها، تا زیر لوله یا روی هم نیفتند.
/// </summary>
/// <remarks>
/// <b>مسئله‌ای که حل می‌کند:</b> برچسب پیش‌تر با آفست ثابتِ بالا-راستِ گره کشیده
/// می‌شد. روی نقشه‌ی واقعی این یعنی برچسب مرتب روی لوله‌ی بالارونده یا روی عدد
/// طول می‌افتاد، و روی برگه‌ی چاپی — که رنگ به کمک نمی‌آید — خوانده نمی‌شد.
/// <para>
/// <b>روش:</b> برای هر برچسب چند جای نامزد گرد گره سنجیده و کم‌هزینه‌ترین
/// انتخاب می‌شود. هزینه از هم‌پوشانی با لوله‌ها، با برچسب‌های پیش‌تر جای‌گرفته و
/// با علامت گره‌ها ساخته می‌شود، به‌علاوه‌ی هزینه‌ی کوچکی برای دور شدن از جای
/// پیش‌فرض — تا وقتی همه‌ی نامزدها آزادند نتیجه همان چیدمان آشنای قبلی باشد و
/// نقشه‌ی کاربر بی‌دلیل به‌هم نریزد.
/// </para>
/// <para>
/// <b>جای‌گذاری دستی همیشه برنده است.</b> اگر کاربر برچسبی را کشیده باشد،
/// همان‌جا می‌ماند و فقط به‌عنوان «اشغال‌شده» به بقیه اعلام می‌شود — همان قاعده‌ی
/// <c>OverrideSize</c> و <c>PlanElement.ColorHex</c>: تصمیم صریح کاربر بر
/// محاسبه‌ی خودکار مقدم است.
/// </para>
/// <para>
/// <b>چرا در لایه‌ی دامنه:</b> ریاضی خالص است و هیچ وابستگی‌ای به SkiaSharp
/// ندارد؛ همین‌جا بودن یعنی تست خودکار دارد. هر دو رندرر — بوم صفحه و برگه‌ی
/// A3 — از همین تغذیه می‌شوند، وگرنه چیدمانی که کاربر می‌بیند با چیدمان چاپی
/// فرق می‌کند.
/// </para>
/// </remarks>
public static class LabelLayout
{
    /// <summary>
    /// جاهای نامزد به ترتیب <b>ترجیح</b>، در واحد شعاع.
    /// </summary>
    /// <remarks>
    /// اولی همان جای پیش‌فرض تاریخی (بالا-راست) است تا نقشه‌های موجود کمترین
    /// تغییر را ببینند. حلقه‌ی دوم دورتر است، برای گره‌های شلوغ که هیچ‌کدام از
    /// جاهای نزدیک آزاد نیست.
    /// </remarks>
    public static readonly (double Dx, double Dy)[] Candidates =
    [
        ( 1.0, -1.0), (-1.0, -1.0), ( 1.0,  1.0), (-1.0,  1.0),
        ( 1.4,  0.0), (-1.4,  0.0), ( 0.0, -1.3), ( 0.0,  1.3),
        ( 2.1, -1.6), (-2.1, -1.6), ( 2.1,  1.6), (-2.1,  1.6),
        ( 2.6,  0.0), (-2.6,  0.0)
    ];

    /// <summary>هم‌پوشانی با لوله گران‌ترین خطاست: عدد روی خط اصلاً خوانده نمی‌شود.</summary>
    public const double PipeCost = 100;

    /// <summary>هم‌پوشانی با برچسب دیگر — هر دو ناخوانا می‌شوند.</summary>
    public const double LabelCost = 60;

    /// <summary>هم‌پوشانی با علامت گره (پاپیون شیر، خطوط کنتور، نقطه).</summary>
    public const double GlyphCost = 40;

    /// <summary>هزینه‌ی دور شدن از جای پیش‌فرض، به ازای هر پله‌ی نامزد.</summary>
    public const double DriftCost = 1;

    /// <summary>محاسبه‌ی جای برچسب همه‌ی گره‌های برچسب‌دار.</summary>
    /// <param name="toSurface">تبدیل نقطه‌ی مدل به مختصات سطح ترسیم.</param>
    /// <param name="measure">عرض متن در همان سطح — با قلم واقعی، نه تخمین.</param>
    public static IReadOnlyDictionary<Guid, LabelBox> Place(
        GasNetwork network,
        Func<Point3, Point2> toSurface,
        Func<string, double> measure,
        double textHeight,
        double radius,
        double glyphRadius)
    {
        var result = new Dictionary<Guid, LabelBox>();

        // لوله‌ها و گره‌ها یک بار تبدیل می‌شوند، نه به ازای هر نامزد.
        var segments = network.Pipes
            .Select(p => (A: toSurface(p.From.Position), B: toSurface(p.To.Position)))
            .ToList();
        var glyphs = network.Nodes.Select(n => toSurface(n.Position)).ToList();

        var taken = new List<Rect2>();

        // ترتیب پایدار لازم است: با ترتیب متغیر، دو بار رندرِ یک نقشه دو چیدمان
        // می‌داد و برچسب‌ها با هر حرکت ماوس می‌پریدند.
        foreach (var node in network.Nodes)
        {
            var tag = NodeTags.Effective(node);
            if (string.IsNullOrEmpty(tag)) continue;

            var at = toSurface(node.Position);
            double width = measure(tag);

            var box = node.TagOffsetX != 0 || node.TagOffsetY != 0
                ? Manual(at, node.TagOffsetX, node.TagOffsetY, width, textHeight, radius)
                : Choose(at, width, textHeight, radius, glyphRadius, segments, glyphs, taken);

            result[node.Id] = box;
            taken.Add(box.Bounds);
        }
        return result;
    }

    /// <summary>جای‌گذاری دستی کاربر — بدون هیچ قضاوتی پذیرفته می‌شود.</summary>
    public static LabelBox Manual(Point2 at, double offsetX, double offsetY,
                                  double width, double height, double radius)
    {
        var origin = new Point2(at.X + radius + offsetX, at.Y - radius * 0.7 + offsetY);
        return new LabelBox(origin, BoxOf(origin, width, height), Automatic: false);
    }

    /// <summary>کم‌هزینه‌ترین جای آزاد گرد گره.</summary>
    public static LabelBox Choose(
        Point2 at, double width, double height, double radius, double glyphRadius,
        IReadOnlyList<(Point2 A, Point2 B)> segments,
        IReadOnlyList<Point2> glyphs,
        IReadOnlyList<Rect2> taken)
    {
        Point2 bestOrigin = default;
        Rect2 bestBox = default;
        double bestCost = double.MaxValue;

        for (int i = 0; i < Candidates.Length; i++)
        {
            var (dx, dy) = Candidates[i];

            // نامزدهای سمت چپ باید عرض متن را هم عقب بروند، وگرنه متن به گره
            // برمی‌گردد و رویش می‌افتد.
            var origin = new Point2(
                at.X + dx * radius - (dx < 0 ? width : 0),
                at.Y + dy * radius * 0.7);

            var box = BoxOf(origin, width, height);
            double cost = i * DriftCost;

            foreach (var (a, b) in segments)
                if (SegmentHitsRect(a, b, box)) cost += PipeCost;

            foreach (var other in taken)
                if (other.Overlaps(box)) cost += LabelCost;

            foreach (var g in glyphs)
                if (box.DistanceTo(g) <= glyphRadius) cost += GlyphCost;

            if (cost < bestCost)
            {
                bestCost = cost;
                bestOrigin = origin;
                bestBox = box;

                // بی‌برخورد؛ از این بهتر نمی‌شود و نامزدهای بعدی فقط دورترند.
                if (cost <= i * DriftCost) break;
            }
        }
        return new LabelBox(bestOrigin, bestBox, Automatic: true);
    }

    // ==================== برچسب لوله (طول و سایز) ====================

    /// <summary>
    /// جاهای نامزد روی طول لوله، به ترتیب ترجیح. <c>۰٫۵</c> یعنی وسط لوله.
    /// </summary>
    /// <remarks>
    /// از وسط شروع می‌شود و متقارن به دو طرف می‌رود، ولی از <c>۰٫۲</c> و
    /// <c>۰٫۸</c> جلوتر نمی‌رود: عددی که به سرِ لوله بچسبد، معلوم نیست مال
    /// کدام لوله است — و ابهام از هم‌پوشانی بدتر است.
    /// </remarks>
    public static readonly double[] AlongPipe = [0.5, 0.38, 0.62, 0.28, 0.72, 0.2, 0.8];

    /// <summary>هزینه‌ی دور شدن از وسط لوله، به ازای هر پله.</summary>
    public const double SlideCost = 3;

    /// <summary>
    /// لغزاندن عدد طول و سایز در امتداد <b>خودِ لوله</b>، تا روی عدد لوله‌ی
    /// همسایه یا روی برچسب گره نیفتد.
    /// </summary>
    /// <remarks>
    /// <b>چرا لغزاندن و نه جابه‌جا کردن به طرف دیگر خط:</b> طول بالای خط و سایز
    /// زیر آن می‌نشیند و این جفت‌شدن معنا دارد؛ به‌هم زدنش ظاهر <b>هر نقشه‌ای که
    /// تا امروز کشیده شده</b> را عوض می‌کرد. لغزاندن در امتداد همان لوله، عدد را
    /// سر جای خودش نگه می‌دارد و فقط از شلوغی دور می‌کند.
    /// <para>
    /// کادر برچسب چرخیده است (در امتداد لوله)، ولی برای سنجش هم‌پوشانی از
    /// <b>کادر محیطیِ هم‌راستا با محور</b> استفاده می‌شود. محافظه‌کارانه است —
    /// گاهی برخوردی می‌بیند که واقعاً نیست — و همین درست است: نتیجه‌اش کمی
    /// فاصله‌ی بیشتر است، نه عددِ ناخوانا.
    /// </para>
    /// </remarks>
    /// <param name="measure">عرض و ارتفاع بلوک برچسب (طول + سایز) روی سطح ترسیم.</param>
    /// <param name="minLength">لوله‌ی کوتاه‌تر از این اصلاً برچسب نمی‌گیرد.</param>
    /// <param name="nodeLabels">برچسب گره‌ها، که پیش‌تر جای گرفته‌اند.</param>
    /// <returns>نسبت روی طول لوله، برای لوله‌هایی که برچسب می‌گیرند.</returns>
    public static IReadOnlyDictionary<Guid, double> PlacePipeLabels(
        GasNetwork network,
        Func<Point3, Point2> toSurface,
        Func<Pipe, (double Width, double Height)> measure,
        double minLength,
        IReadOnlyDictionary<Guid, LabelBox> nodeLabels)
    {
        var result = new Dictionary<Guid, double>();

        // برچسب گره‌ها مانع ثابت‌اند: پیش‌تر جای گرفته‌اند و جابه‌جا نمی‌شوند.
        var taken = nodeLabels.Values.Select(l => l.Bounds).ToList();
        var glyphs = network.Nodes.Select(n => toSurface(n.Position)).ToList();

        foreach (var pipe in network.Pipes)
        {
            var a = toSurface(pipe.From.Position);
            var b = toSurface(pipe.To.Position);
            if (a.DistanceTo(b) < minLength) continue;

            var (width, height) = measure(pipe);
            double best = AlongPipe[0];
            Rect2 bestBox = default;
            double bestCost = double.MaxValue;

            for (int i = 0; i < AlongPipe.Length; i++)
            {
                double t = AlongPipe[i];
                var box = PipeLabelBounds(a, b, t, width, height);

                double cost = i * SlideCost;
                foreach (var other in taken)
                    if (other.Overlaps(box)) cost += LabelCost;

                // نشستن روی گره — چه خودی چه همسایه — عدد را ناخوانا می‌کند.
                foreach (var g in glyphs)
                    if (box.Contains(g)) cost += GlyphCost;

                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = t;
                    bestBox = box;
                    if (cost <= i * SlideCost) break;   // بی‌برخورد
                }
            }

            result[pipe.Id] = best;
            taken.Add(bestBox);
        }
        return result;
    }

    /// <summary>
    /// کادر محیطیِ هم‌راستا با محور، برای بلوک برچسبی که در امتداد لوله چرخیده.
    /// </summary>
    /// <remarks>
    /// نیم‌بُعدهای مستطیل چرخیده روی هر محور جمع می‌شوند: عرض در امتداد لوله و
    /// ارتفاع عمود بر آن، هر کدام تصویرشان روی X و Y.
    /// </remarks>
    public static Rect2 PipeLabelBounds(Point2 a, Point2 b, double t,
                                        double width, double height)
    {
        var centre = new Point2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

        double dx = b.X - a.X, dy = b.Y - a.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-9) return BoxOf(centre, width, height);

        double ux = dx / len, uy = dy / len;
        double halfW = width / 2, halfH = height / 2;

        double extentX = Math.Abs(halfW * ux) + Math.Abs(halfH * uy);
        double extentY = Math.Abs(halfW * uy) + Math.Abs(halfH * ux);

        return new Rect2(centre.X - extentX, centre.Y - extentY,
                         centre.X + extentX, centre.Y + extentY);
    }

    /// <summary>کادر متن از روی خط پایه — بالا صعود حرف، پایین نزول آن.</summary>
    public static Rect2 BoxOf(Point2 origin, double width, double height) => new(
        origin.X - height * 0.12,
        origin.Y - height * 0.82,
        origin.X + width + height * 0.12,
        origin.Y + height * 0.22);

    /// <summary>
    /// آیا پاره‌خط با کادر تلاقی دارد؟
    /// </summary>
    /// <remarks>
    /// روش Liang–Barsky: پاره‌خط به بازه‌ی <c>[0,1]</c> پارامتری و با چهار نوار
    /// کادر بریده می‌شود. دقیق است و برخلاف نمونه‌برداری روی طول خط، لوله‌ای را
    /// که فقط گوشه‌ی برچسب را قطع می‌کند از قلم نمی‌اندازد — و چنین لوله‌ای
    /// دقیقاً همان چیزی است که یک حرف را ناخوانا می‌کند.
    /// </remarks>
    public static bool SegmentHitsRect(Point2 a, Point2 b, Rect2 box)
    {
        double t0 = 0, t1 = 1;
        double dx = b.X - a.X, dy = b.Y - a.Y;

        Span<(double P, double Q)> slabs =
        [
            (-dx, a.X - box.Left), (dx, box.Right - a.X),
            (-dy, a.Y - box.Top), (dy, box.Bottom - a.Y)
        ];

        foreach (var (p, q) in slabs)
        {
            if (Math.Abs(p) < 1e-9)
            {
                if (q < 0) return false;   // موازی این نوار و بیرون آن
                continue;
            }

            double r = q / p;
            if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
        }
        return true;
    }
}
