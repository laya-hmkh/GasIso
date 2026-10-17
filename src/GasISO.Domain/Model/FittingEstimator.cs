using GasISO.Domain.Geometry;

namespace GasISO.Domain.Model;

/// <summary>برآورد پیشنهادی تعداد اتصالات از روی هندسه‌ی نقشه.</summary>
/// <remarks>
/// طبق راهنما، فیلد ۹ دستی است. این برآورد فقط یک <b>پیشنهاد</b> است تا کاربر
/// مجبور نباشد از صفر بشمارد؛ عدد نهایی همیشه دست اوست.
/// <para>
/// آنچه از هندسه در می‌آید: زانویی، تبدیل، سه‌راهی، شیر.
/// <b>بوشن قابل استخراج نیست</b> چون به طول شاخه‌های لوله‌ی موجود بستگی دارد،
/// نه به شکل نقشه؛ همیشه صفر پیشنهاد می‌شود و دستی وارد می‌گردد.
/// </para>
/// <para>
/// <b>شیر فقط از روی گره‌های شیرِ رسم‌شده شمرده می‌شود.</b> پیش‌تر یک شیر هم
/// به ازای <i>هر مصرف‌کننده</i> اضافه می‌شد، با این استدلال که هر مصرف‌کننده
/// طبق ضوابط شیر قطع اختصاصی دارد. ولی کاربران آن شیرها را <b>خودشان روی نقشه
/// می‌کشند</b>، پس افزودن خودکارش دوباره‌شماری بود: روی نقشه‌ای با ۷ شیر و ۵
/// مصرف‌کننده، عدد ۱۲ پیشنهاد می‌شد. گزارش کاربر همین بود.
/// </para>
/// </remarks>
public static class FittingEstimator
{
    /// <summary>برآورد تعداد کل هر نوع اتصال (بدون تفکیک جوشی و دنده‌ای).</summary>
    public static IReadOnlyDictionary<FittingKind, int> Estimate(GasNetwork network)
    {
        int elbows = 0, reducers = 0, tees = 0;
        var incident = BuildIncidence(network);

        foreach (var node in network.Nodes)
        {
            var pipes = incident[node.Id];
            if (pipes.Count < 2) continue;

            // تبدیل **پیش از** تفکیک سه‌راهی/زانویی شمرده می‌شود، چون تغییر سایز
            // به شمار لوله‌های گره ربطی ندارد — به‌ویژه سر انشعاب رخ می‌دهد.
            reducers += ReducersAt(pipes);

            // اتصال n راهه معادل n-2 سه‌راهی است: ۳ لوله → ۱ سه‌راهی، ۴ لوله → ۲ سه‌راهی.
            if (pipes.Count >= 3)
            {
                tees += pipes.Count - 2;
                continue;
            }

            // تغییر جهت → زانویی. فقط گره دقیقاً دو لوله‌ای؛ سه‌راهی خودش
            // تغییر جهت را در بر دارد و نباید دوباره زانویی شمرده شود.
            var a = node.Position.AxisTo(Other(pipes[0], node).Position);
            var b = node.Position.AxisTo(Other(pipes[1], node).Position);
            if (a is not null && b is not null && a != b.Value.Opposite())
                elbows++;
        }

        return new Dictionary<FittingKind, int>
        {
            [FittingKind.Elbow] = elbows,
            [FittingKind.Reducer] = reducers,
            [FittingKind.Tee] = tees,
            // فقط شیرهایی که کاربر روی نقشه گذاشته — نه یکی به ازای هر مصرف‌کننده.
            [FittingKind.Valve] = network.Nodes.Count(n => n.Kind == NodeKind.Valve),
            [FittingKind.Coupling] = 0
        };
    }

    /// <summary>
    /// شمار تبدیل‌های لازم در یک گره: هر لوله‌ای که از بزرگ‌ترین سایز آن گره
    /// کوچک‌تر است، یک تبدیل می‌خواهد.
    /// </summary>
    /// <remarks>
    /// <b>چرا این حساب و نه «دو لوله با سایز متفاوت»:</b> نسخه‌ی پیشین تبدیل را
    /// فقط در گره‌های <b>دقیقاً دو لوله‌ای</b> می‌شمرد و گره‌های سه‌راهی را با
    /// <c>continue</c> رد می‌کرد. ولی روی نقشه‌ی واقعی گاز، تغییر سایز تقریباً
    /// همیشه <b>سر همان انشعاب</b> می‌افتد: ستون فقرات ۱ اینچ می‌ماند و شاخه‌ی
    /// ½ اینچ از آن جدا می‌شود. نتیجه این بود که روی نقشه‌ای با سه تغییر سایز،
    /// عدد پیشنهادی <b>صفر</b> در می‌آمد. گزارش کاربر همین بود.
    /// <para>
    /// شمارش بر پایه‌ی «کوچک‌تر از بزرگ‌ترین» است نه «تعداد سایزهای متمایز منهای
    /// یک»، چون سه‌راهیِ ۱ اینچ با <b>دو</b> شاخه‌ی ½ اینچ، دو تبدیل لازم دارد
    /// نه یکی.
    /// </para>
    /// <para>
    /// لوله‌ی بی‌سایز کنار گذاشته می‌شود: سایزی که محاسبه نشده نباید تغییر سایز
    /// جعلی بسازد — همان قاعده‌ای که لوله‌ی بی‌سایز را روی نقشه هم بی‌عدد می‌گذارد.
    /// </para>
    /// </remarks>
    private static int ReducersAt(IReadOnlyList<Pipe> pipes)
    {
        double largest = double.NegativeInfinity;
        foreach (var pipe in pipes)
            if (pipe.EffectiveSize is { } size && size.Inch > largest) largest = size.Inch;

        if (double.IsNegativeInfinity(largest)) return 0;

        int smaller = 0;
        foreach (var pipe in pipes)
            if (pipe.EffectiveSize is { } size && size.Inch < largest) smaller++;

        return smaller;
    }

    /// <summary>
    /// لوله‌های متصل به هر گره، در یک گذر.
    /// </summary>
    /// <remarks>
    /// <c>GasNetwork.PipesAt</c> برای هر گره کل فهرست لوله‌ها را می‌پیماید، یعنی
    /// این برآورد <c>O(گره × لوله)</c> می‌شد. همان هزینه‌ی درجه‌دومی که یک‌بار
    /// در پیمایش بار گرفتار شد و با <c>BuildAdjacency</c> برداشته شد؛ اینجا هم
    /// همان کار انجام می‌شود، چون برآورد در مسیر خروجی PDF قرار دارد.
    /// </remarks>
    private static Dictionary<Guid, List<Pipe>> BuildIncidence(GasNetwork network)
    {
        var map = new Dictionary<Guid, List<Pipe>>(network.Nodes.Count);
        foreach (var node in network.Nodes) map[node.Id] = [];

        foreach (var pipe in network.Pipes)
        {
            if (map.TryGetValue(pipe.From.Id, out var from)) from.Add(pipe);

            // لوله‌ی خودحلقه نباید دو بار شمرده شود.
            if (pipe.From.Id != pipe.To.Id && map.TryGetValue(pipe.To.Id, out var to))
                to.Add(pipe);
        }
        return map;
    }

    private static Node Other(Pipe pipe, Node node) => pipe.From == node ? pipe.To : pipe.From;
}
