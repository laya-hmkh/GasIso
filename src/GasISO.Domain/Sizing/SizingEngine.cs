using GasISO.Domain.Model;

namespace GasISO.Domain.Sizing;

/// <summary>
/// موتور سایزبندی لوله گاز.
/// </summary>
/// <remarks>
/// الگوریتم (اعتبارسنجی‌شده در برابر هر دو مثال ویدیوهای مرجع):
/// <list type="number">
/// <item><b><c>L</c> = طولانی‌ترین مسیر از علمک تا دورترین نقطه‌ی مصرف.</b>
/// یک ردیف جدول از روی همین <c>L</c> انتخاب می‌شود و <b>همان یک ردیف برای
/// همه‌ی پاره‌لوله‌های شبکه</b> به کار می‌رود — روشِ هر دو ویدیوی آموزشی.
/// <para>
/// <b>تاریخچه — دوباره عوضش نکنید:</b> بین ۱۴۰۵/۰۶/۰۸ و ۱۴۰۵/۰۶/۱۰ این روش
/// موقتاً به «طول خودِ هر پاره‌لوله» تغییر کرده بود، بر پایه‌ی مثال عددی کاربر
/// در <c>Guide/نظرات.pdf</c> (لوله‌ی ۱۵۰ سانتی‌متری با بار ۶ → ¾ اینچ).
/// کاربر بعداً اعلام کرد آن مثال <b>اشتباه</b> بوده و همان لوله باید ۱ اینچ
/// شود؛ پس روش طولانی‌ترین مسیر برگردانده شد و تست
/// <c>BranchLengthSizingTests</c> حذف شد.
/// </para>
/// <para>
/// <b>پیامد ایمنی:</b> این روش همیشه سایز بزرگ‌تر یا مساویِ روشِ طول‌شاخه
/// می‌دهد، یعنی در جهت ایمن است.
/// </para></item>
/// <item>ردیف = اولین <c>L/N</c> که <c>&gt;= L</c> باشد.</item>
/// <item><c>Q</c> هر پاره‌لوله = مجموع تجمعی بار پایین‌دست (بدون ضریب هم‌زمانی).</item>
/// <item>سایز = اولین ستون از چپ که ظرفیتش <c>&gt;= Q</c> باشد.</item>
/// <item>کلکتور: <c>Q = بار هر واحد × تعداد واحد</c>.</item>
/// <item>قید سخت: از علمک تا کنتور هرگز کمتر از ۱ اینچ.</item>
/// </list>
/// </remarks>
public sealed class SizingEngine(CapacityTable table)
{
    /// <summary>حداقل سایز مجاز مسیر علمک تا کنتور، به اینچ.</summary>
    public const double ServiceLineMinInch = 1.0;

    public CapacityTable Table { get; } = table;

    /// <summary>
    /// کوچک‌ترین سایز کافی، یا <c>null</c> اگر حتی بزرگ‌ترین ستون جدول هم کم بیاورد.
    /// </summary>
    /// <remarks>
    /// <b>چرا نسخه‌ی بدون استثنا لازم شد:</b> <see cref="SizeNetwork"/> روی همه‌ی
    /// لوله‌ها حلقه می‌زند. اگر یک لوله‌ی پربار استثنا پرتاب کند، حلقه همان‌جا
    /// می‌شکند و صدا‌زننده کل سایزبندی را دور می‌ریزد — یعنی <b>یک</b> لوله‌ی
    /// مشکل‌دار، سایز و رنگ <b>همه‌ی</b> نقشه را پاک می‌کند و مهندس نمی‌فهمد
    /// اشکال کجاست. با برگرداندن <c>null</c>، همان یک لوله بی‌سایز می‌ماند و
    /// بقیه‌ی نقشه سالم سایز می‌گیرد.
    /// <para>
    /// خطای انتخاب <b>ردیف</b> فرق دارد و همچنان استثنا می‌دهد: ردیف از
    /// <c>L</c> می‌آید و برای همه‌ی شاخه‌ها یکی است، پس اگر انتخاب نشود هیچ
    /// لوله‌ای قابل سایزبندی نیست و پاک کردن کل سایزها درست است.
    /// </para>
    /// </remarks>
    /// <param name="minInch">حداقل سایز مجاز؛ برای اعمال قیدهایی مانند مسیر علمک تا کنتور.</param>
    public PipeSize? TrySelectSize(double lengthM, double q, double? minInch = null)
    {
        var row = Table.SelectRow(lengthM);

        foreach (var size in Table.Sizes)
        {
            if (minInch is not null && size.Inch < minInch) continue;
            if (row.Capacity.TryGetValue(size.Key, out var cap) && cap >= q) return size;
        }
        return null;
    }

    /// <summary>انتخاب کوچک‌ترین سایز کافی برای بار <paramref name="q"/> در طول <paramref name="lengthM"/>.</summary>
    /// <param name="minInch">حداقل سایز مجاز؛ برای اعمال قیدهایی مانند مسیر علمک تا کنتور.</param>
    /// <exception cref="SizingException">اگر هیچ سایزی کفایت نکند.</exception>
    public PipeSize SelectSize(double lengthM, double q, double? minInch = null) =>
        TrySelectSize(lengthM, q, minInch)
        ?? throw new SizingException(
            $"هیچ سایزی برای بار {q:0.##} مترمکعب بر ساعت در طول {lengthM:0.##} متر کفایت نمی‌کند.");

    /// <summary>سایز مسیر علمک تا کنتور، با اعمال قید حداقل ۱ اینچ.</summary>
    public PipeSize SelectServiceLineSize(double lengthM, double q) =>
        SelectSize(lengthM, q, ServiceLineMinInch);

    /// <summary>سایز کلکتور برای <paramref name="unitCount"/> واحد با بار یکسان.</summary>
    public PipeSize SelectCollectorSize(double lengthM, double demandPerUnit, int unitCount) =>
        SelectSize(lengthM, demandPerUnit * unitCount);

    /// <summary>
    /// بررسی اینکه آیا سایز انتخاب‌شده برای این لوله کافی است.
    /// وقتی کاربر سایز را دستی تغییر می‌دهد، پیش از پذیرش با این سنجیده می‌شود.
    /// </summary>
    /// <returns>پیام اشکال، یا <c>null</c> اگر سایز مناسب باشد.</returns>
    public string? Validate(double lengthM, Pipe pipe, PipeSize size)
    {
        if (pipe.IsServiceLine && size.Inch < ServiceLineMinInch)
            return $"مسیر علمک تا کنتور نباید کمتر از {ServiceLineMinInch:0} اینچ باشد.";

        var row = Table.SelectRow(lengthM);
        if (!row.Capacity.TryGetValue(size.Key, out var capacity))
            return $"سایز {size.Key} در جدول ظرفیت نیست.";

        if (capacity < pipe.CumulativeDemand)
            return $"ظرفیت {size.Key} در طول {lengthM:0.##} متر برابر {capacity:0.##} "
                 + $"مترمکعب بر ساعت است و برای بار {pipe.CumulativeDemand:0.##} کافی نیست.";

        return null;
    }

    /// <summary>
    /// سایزبندی کامل یک شبکه: محاسبه‌ی <c>L</c> و بارهای تجمعی، سپس تعیین سایز هر پاره‌لوله.
    /// نتیجه در <see cref="Pipe.ComputedSize"/> ثبت می‌شود.
    /// </summary>
    public SizingResult SizeNetwork(GasNetwork network)
    {
        network.ComputeCumulativeDemands();

        // طولانی‌ترین مسیر تا دورترین نقطه‌ی مصرف. هم فیلد ۱۵ کادر عنوان است و
        // هم مبنای انتخاب ردیف جدول برای <b>همه‌ی</b> شاخه‌ها.
        double longestRunM = network.LongestRunCm() / 100.0;
        var row = Table.SelectRow(longestRunM);

        // لوله‌ای که از علمک قابل دسترسی نیست، بار واقعی‌اش هرگز شمرده نشده و
        // Q آن صفر مانده. اگر سایزبندی شود، کوچک‌ترین سایز را می‌گیرد و روی برگه
        // «½ اینچ» چاپ می‌شود در حالی که ممکن است مشعل سنگینی پشتش باشد — عددی
        // که مهندس به آن اعتماد می‌کند و غلط است. چنین لوله‌ای باید بی‌سایز بماند
        // تا هم رنگش دروغ نگوید و هم اخطار شبکه‌ی دوپاره معنا پیدا کند.
        var reachable = network.ReachableFromInlet();

        // همان استدلال، برای لوله‌ای که حلقه می‌بندد. پیمایش بار فرض می‌گیرد شبکه
        // درخت است؛ در حلقه، لوله‌ای که دوم کشف می‌شود هرگز بار نمی‌گیرد و Q آن
        // صفر می‌ماند. اگر سایزبندی شود، ½ اینچِ مشکی روی برگه می‌نشیند — عددی که
        // درست به نظر می‌رسد و نیست. بی‌سایز می‌ماند و اخطارش در نوار وضعیت می‌آید.
        //
        // ولی union-find از هر حلقه فقط *یک* لوله را علامت می‌زند. بقیه‌ی لوله‌های
        // همان حلقه وارد درخت پوشا می‌شوند، و اگر گره‌ای از حلقه مصرف‌کننده‌ای زیرش
        // نداشته باشد به شاخه‌ی بن‌بست تبدیل می‌شود: Q آن‌ها هم صفر می‌ماند و همان
        // ½ اینچِ دروغین را می‌گیرند، فقط این‌بار بدون هیچ نشانه‌ای. پس هر لوله‌ی
        // *روی* حلقه که بارش صفر مانده هم بی‌سایز می‌شود.
        var closingPipes = network.PipesFormingCycles();
        var closingIds = closingPipes.Count == 0 ? null : closingPipes.Select(p => p.Id).ToHashSet();
        var onCycleIds = closingPipes.Count == 0
            ? null
            : network.PipesOnCycles().Select(p => p.Id).ToHashSet();

        int serviceLineCount = 0;
        int overloadedCount = 0;
        int cycleUnsizedCount = 0;
        foreach (var pipe in network.Pipes)
        {
            if (reachable is not null &&
                !(reachable.Contains(pipe.From.Id) && reachable.Contains(pipe.To.Id)))
            {
                pipe.ComputedSize = null;
                continue;
            }

            if (closingIds is not null && closingIds.Contains(pipe.Id))
            {
                pipe.ComputedSize = null;
                cycleUnsizedCount++;
                continue;
            }

            // لوله‌ی روی حلقه که در درخت پوشا بن‌بست شده و باری نگرفته. سایز
            // دادنش یعنی چاپ ½ اینچ روی لوله‌ای که واقعاً گاز می‌برد.
            if (onCycleIds is not null && onCycleIds.Contains(pipe.Id) &&
                pipe.CumulativeDemand <= 0)
            {
                pipe.ComputedSize = null;
                cycleUnsizedCount++;
                continue;
            }

            // همه‌ی شاخه‌ها با همان یک ردیفِ L سایز می‌گیرند، نه با طول خودشان.
            // قید ضوابط: مسیر علمک تا کنتور هرگز کمتر از ۱ اینچ نمی‌شود.
            double? minInch = pipe.IsServiceLine ? ServiceLineMinInch : null;
            if (pipe.IsServiceLine) serviceLineCount++;

            // باری سنگین‌تر از بزرگ‌ترین ستون جدول، لوله را بی‌سایز می‌گذارد —
            // همان رفتار شاخه‌ی جدا افتاده و لوله‌ی حلقه‌بند. پیش‌تر اینجا استثنا
            // پرتاب می‌شد و صدا‌زننده سایز *همه‌ی* لوله‌ها را پاک می‌کرد: یک
            // لوله‌ی پربار، کل نقشه را بی‌رنگ و بی‌عدد می‌کرد و مهندس هیچ نشانه‌ای
            // نداشت که کدام لوله مشکل دارد.
            pipe.ComputedSize = TrySelectSize(longestRunM, pipe.CumulativeDemand, minInch);
            if (pipe.ComputedSize is null) overloadedCount++;
        }

        return new SizingResult(longestRunM, row.LengthM, network.HasMeter,
                                serviceLineCount, cycleUnsizedCount, overloadedCount);
    }
}

/// <summary>خلاصه‌ی نتیجه‌ی سایزبندی شبکه.</summary>
/// <param name="LongestRunM">طول محاسبه‌شده تا دورترین نقطه‌ی مصرف (متر) — فیلد ۱۵ کادر عنوان.</param>
/// <param name="TableRowM">ردیف جدول که برای همه‌ی شاخه‌ها استفاده شد.</param>
/// <param name="HasMeter">آیا شبکه کنتور دارد؟</param>
/// <param name="ServiceLinePipeCount">تعداد لوله‌هایی که قید حداقل ۱ اینچ بر آن‌ها اعمال شد.</param>
/// <param name="CyclePipeCount">
/// تعداد لوله‌هایی که <b>به‌خاطر حلقه</b> بی‌سایز مانده‌اند. بیشتر از صفر یعنی
/// شبکه درخت نیست و کاربر باید حلقه را باز کند.
/// <para>
/// شامل هر دو دسته است: لوله‌ای که حلقه را می‌بندد، و لوله‌ی روی حلقه‌ای که در
/// درخت پوشا بن‌بست شده و باری نگرفته. عدد عمداً با شمار خط‌چین‌های خاکستریِ
/// روی صفحه یکی است، وگرنه کاربر خط بی‌رنگی می‌بیند که اخطار توضیحش نمی‌دهد.
/// </para>
/// </param>
/// <param name="OverloadedPipeCount">
/// تعداد لوله‌هایی که بارشان از بزرگ‌ترین ستون جدول هم بیشتر است و بی‌سایز
/// مانده‌اند. بیشتر از صفر یعنی طرح از ظرفیت جدول فراتر رفته و باید بازنگری
/// شود — ولی بقیه‌ی نقشه همچنان معتبر سایزبندی شده است.
/// </param>
public sealed record SizingResult(
    double LongestRunM, double TableRowM, bool HasMeter,
    int ServiceLinePipeCount, int CyclePipeCount = 0, int OverloadedPipeCount = 0)
{
    /// <summary>
    /// بدون کنتور، قید حداقل ۱ اینچِ مسیر علمک قابل اعمال نیست و نقشه
    /// ممکن است مورد تأیید قرار نگیرد.
    /// </summary>
    public string? Warning => HasMeter
        ? null
        : "کنتور تعریف نشده — قید حداقل ۱ اینچ مسیر علمک اعمال نشد.";
}
