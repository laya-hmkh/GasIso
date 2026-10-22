using System.Text.Json.Serialization;
using GasISO.Domain.Model;

namespace GasISO.Domain.Licensing;

/// <summary>یک لوله در خط مبنا: شناسه، دو سر و طول.</summary>
public sealed record BaselinePipe(Guid Id, Guid FromId, Guid ToId, double LengthCm);

/// <summary>یک مصرف‌کننده در خط مبنا: شناسه‌ی گره و کد دستگاه.</summary>
public sealed record BaselineConsumer(Guid NodeId, string Code);

/// <summary>
/// تصویر نقشه در لحظه‌ی ثبت — مبنای سنجش «چقدر تغییر کرده».
/// </summary>
/// <remarks>
/// فقط چیزهایی که یک ساختمان را از ساختمان دیگر جدا می‌کنند ذخیره می‌شوند:
/// لوله‌ها با طولشان و مصرف‌کننده‌ها با نوعشان. جای گره روی صفحه، جای برچسب و
/// رنگ‌ها ذخیره نمی‌شوند؛ مرتب کردن ظاهر نقشه نباید سهمیه بخورد.
/// </remarks>
public sealed class DrawingBaseline
{
    public List<BaselinePipe> Pipes { get; init; } = [];
    public List<BaselineConsumer> Consumers { get; init; } = [];

    /// <summary>تعداد اجزای قابل سنجش — مخرج درصد تغییر.</summary>
    /// <remarks>
    /// <c>JsonIgnore</c> همان قاعده‌ی <c>EmbeddedImage.IsEmpty</c>: خاصیت محاسبه‌ای
    /// هم سریال می‌شود و کلید مرده‌ای در فایل نقشه می‌گذارد.
    /// </remarks>
    [JsonIgnore]
    public int Size => Pipes.Count + Consumers.Count;

    public static DrawingBaseline Capture(GasNetwork network) => new()
    {
        Pipes = network.Pipes
            .Select(p => new BaselinePipe(p.Id, p.From.Id, p.To.Id, Math.Round(p.LengthCm, 1)))
            .ToList(),
        Consumers = network.Nodes
            .Where(n => n.Kind == NodeKind.Consumer && n.Consumer is not null)
            .Select(n => new BaselineConsumer(n.Id, n.Consumer!.Code))
            .ToList()
    };
}

/// <summary>نتیجه‌ی مقایسه‌ی نقشه‌ی جاری با خط مبنای ثبت‌شده.</summary>
public sealed record ChangeReport(int BaselineSize, int Added, int Removed, int Modified)
{
    public int Changed => Added + Removed + Modified;

    /// <summary>
    /// نسبت تغییر به اندازه‌ی خط مبنا. می‌تواند از ۱ بیشتر شود — نقشه‌ای که دو برابر
    /// اندازه‌ی اولش جزء تازه گرفته، ۲۰۰٪ تغییر کرده است.
    /// </summary>
    public double Ratio => BaselineSize == 0
        ? (Changed == 0 ? 0 : 1)
        : (double)Changed / BaselineSize;

    /// <summary>درصد تغییر، گردشده — برای نمایش به کاربر.</summary>
    public int Percent => (int)Math.Round(Ratio * 100);

    /// <summary>آیا از سقف مجاز گذشته و نقشه باید به‌عنوان نقشه‌ی تازه ثبت شود؟</summary>
    public bool ExceedsLimit => Ratio > ChangeMeter.Limit;
}

/// <summary>
/// سنجش میزان تغییر یک نقشه‌ی ثبت‌شده — قاعده‌ی «حداکثر ۵۰٪».
/// </summary>
/// <remarks>
/// <b>هدف این قاعده:</b> جلوگیری از اینکه یک نقشه‌ی پولی با دستکاری برای
/// ساختمان دیگری تحویل شود. پس سنجه باید همان تقلب را بگیرد و ویرایش معمولی
/// (اصلاح یک طول، افزودن یک بخاری) را نگیرد.
/// <para>
/// <b>روش — تفاضل اجزا با شناسه‌ی پایدار:</b> هر لوله و گره از لحظه‌ی ساخت یک
/// <c>Guid</c> دارد که در فایل ذخیره می‌شود. پس دقیق معلوم است کدام اجزا
/// <b>همان‌اند</b>، کدام <b>عوض شده‌اند</b>، کدام <b>حذف</b> و کدام
/// <b>تازه‌اند</b>. درصد تغییر = (افزوده + حذف‌شده + تغییرکرده) ÷ اجزای خط مبنا.
/// </para>
/// <para>
/// <b>تجمعی نسبت به خط مبنا، نه نسبت به ذخیره‌ی قبلی.</b> اگر هر ویرایش با
/// ذخیره‌ی قبلی مقایسه می‌شد، ده ویرایش ۱۰ درصدی پشت سر هم یک ساختمان کاملاً
/// تازه می‌ساخت بی‌آنکه هیچ‌کدام از سقف بگذرد.
/// </para>
/// <para>
/// <b>«تا ۵۰٪» یعنی خودِ ۵۰٪ مجاز است</b>؛ فقط بیشتر از آن ثبت تازه می‌خواهد.
/// </para>
/// </remarks>
public static class ChangeMeter
{
    /// <summary>سقف تغییر مجاز روی یک نقشه‌ی ثبت‌شده.</summary>
    public const double Limit = 0.5;

    /// <summary>
    /// تغییر طول کمتر از این، تغییر شمرده نمی‌شود. گام ترسیم ۵ سانتی‌متر است،
    /// پس هر تغییر واقعی بزرگ‌تر از این است؛ این فقط خطای گرد کردن را جذب می‌کند.
    /// </summary>
    public const double LengthToleranceCm = 1.0;

    public static ChangeReport Measure(DrawingBaseline baseline, GasNetwork current)
    {
        int added = 0, removed = 0, modified = 0;

        // ---- لوله‌ها ----
        var nowPipes = current.Pipes.ToDictionary(p => p.Id);
        foreach (var was in baseline.Pipes)
        {
            if (!nowPipes.Remove(was.Id, out var now)) { removed++; continue; }

            // لوله‌ای که به گره‌ی دیگری وصل شده یا طولش عوض شده، تغییرکرده است.
            // جابه‌جایی کل یک شاخه بدون تغییر طول تغییر نیست — فقط چیدمان است.
            bool rewired = !SameEnds(was, now);
            bool resized = Math.Abs(now.LengthCm - was.LengthCm) > LengthToleranceCm;
            if (rewired || resized) modified++;
        }
        added += nowPipes.Count;

        // ---- مصرف‌کننده‌ها ----
        var nowConsumers = current.Nodes
            .Where(n => n.Kind == NodeKind.Consumer && n.Consumer is not null)
            .ToDictionary(n => n.Id, n => n.Consumer!.Code);

        foreach (var was in baseline.Consumers)
        {
            if (!nowConsumers.Remove(was.NodeId, out var code)) { removed++; continue; }
            if (!string.Equals(code, was.Code, StringComparison.Ordinal)) modified++;
        }
        added += nowConsumers.Count;

        return new ChangeReport(baseline.Size, added, removed, modified);
    }

    // جهت لوله مهم نیست: لوله‌ی A→B همان لوله‌ی B→A است.
    private static bool SameEnds(BaselinePipe was, Pipe now) =>
        (was.FromId == now.From.Id && was.ToId == now.To.Id) ||
        (was.FromId == now.To.Id && was.ToId == now.From.Id);
}
