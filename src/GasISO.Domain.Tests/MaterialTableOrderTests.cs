using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// ترتیب ردیف‌های جدول «نوع اجناس بکار برده شده» — فیلد ۸ کادر عنوان.
/// </summary>
/// <remarks>
/// <b>چه شد که این تست نوشته شد:</b> متراژ به تفکیک سایز به‌صورت
/// <c>IReadOnlyDictionary&lt;string, double&gt;</c> برمی‌گشت و رندرر کادر عنوان
/// با <c>OrderBy(kv =&gt; kv.Key)</c> مرتبش می‌کرد. آن مرتب‌سازی <b>الفبایی روی
/// رشته</b> بود، نه بر حسب اینچ، و روی هر برگه‌ی چاپ‌شده این ترتیب می‌نشست:
/// <c>1 1/2" · 1 1/4" · 1" · 1/2" · 2 1/2" · 2" · 3" · 3/4" · 4"</c>
/// — یعنی نیم‌اینچ وسط جدول و سه‌چهارم نزدیک آخر.
/// <para>
/// نه کامپایلر می‌گرفتش نه تست، چون جدول <b>پر</b> بود و اعدادش هم درست؛ فقط
/// ترتیبش بی‌معنا بود و این با نگاه کردن به یک برگه‌ی شلوغ به چشم نمی‌آمد.
/// </para>
/// </remarks>
public class MaterialTableOrderTests
{
    /// <summary>
    /// شبکه‌ای که عمداً سایزهای بسیار متفاوتی می‌گیرد، تا ترتیب واقعاً سنجیده شود.
    /// بار از یک مشعل سنگین تا یک روشنایی کوچک تغییر می‌کند.
    /// </summary>
    private static GasNetwork BuildMixedSizes()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 200) });
        net.AddPipe(inlet, meter);

        // ستون فقرات، تا بار تجمعی بالا برود و سایزهای درشت هم ظاهر شوند.
        var spine = meter;
        foreach (var code in new[] { "B", "B", "B", "B", "WWH", "GC", "LI" })
        {
            var next = net.AddNode(new Node
            { Position = spine.Position.Translate(IsoDirection.XPlus, 150) });
            net.AddPipe(spine, next);

            var leaf = net.AddNode(new Node
            {
                Kind = NodeKind.Consumer,
                Consumer = TestData.Consumer(code),
                Position = next.Position.Translate(IsoDirection.ZPlus, 100)
            });
            net.AddPipe(next, leaf);
            spine = next;
        }
        return net;
    }

    [Fact]
    public void LengthBySize_IsOrderedByInch_NotAlphabetically()
    {
        var net = BuildMixedSizes();
        TestData.Engine.SizeNetwork(net);

        var rows = net.TotalLengthBySizeCm();

        Assert.True(rows.Count >= 3, "شبکه‌ی نمونه باید چند سایز مختلف بگیرد.");
        Assert.Equal(rows.OrderBy(x => x.Size.Inch).Select(x => x.Size.Key),
                     rows.Select(x => x.Size.Key));
    }

    /// <summary>
    /// همان ترتیب باید تا <see cref="DrawingSummary"/> — یعنی تا خودِ کادر عنوان — برسد.
    /// </summary>
    [Fact]
    public void DrawingSummary_KeepsTheCatalogOrder()
    {
        var net = BuildMixedSizes();
        TestData.Engine.SizeNetwork(net);

        var summary = DrawingSummary.Build(net);

        Assert.Equal(summary.LengthBySizeM.OrderBy(x => x.Size.Order).Select(x => x.Size.Key),
                     summary.LengthBySizeM.Select(x => x.Size.Key));
    }

    /// <summary>
    /// نگهبان صریحِ همان اشتباه: مرتب‌سازی الفبایی روی این کلیدها با ترتیب
    /// درست <b>یکی نیست</b>. اگر روزی کسی دوباره <c>OrderBy(Key)</c> بگذارد،
    /// این تست می‌گوید چرا نباید.
    /// </summary>
    [Fact]
    public void AlphabeticalOrder_WouldPutHalfInchInTheMiddle()
    {
        var keys = TestData.Table.Sizes.Select(s => s.Key).ToList();

        var alphabetical = keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

        Assert.NotEqual(keys, alphabetical);
        Assert.NotEqual(0, alphabetical.IndexOf("1/2\""));
    }

    /// <summary>متراژ هر ردیف باید جمع طول لوله‌های همان سایز باشد.</summary>
    [Fact]
    public void LengthBySize_SumsMatchTheTotal()
    {
        var net = BuildMixedSizes();
        TestData.Engine.SizeNetwork(net);

        double sum = net.TotalLengthBySizeCm().Sum(x => x.LengthCm);

        // همه‌ی لوله‌های این شبکه سایز می‌گیرند، پس جمع باید با متراژ کل یکی باشد.
        Assert.All(net.Pipes, p => Assert.NotNull(p.EffectiveSize));
        Assert.Equal(net.TotalLengthCm(), sum, precision: 6);
    }
}
