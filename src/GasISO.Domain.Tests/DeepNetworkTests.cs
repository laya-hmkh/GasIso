using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// نقشه‌ی عمیق نباید پشته را سرریز کند.
/// </summary>
/// <remarks>
/// <b>چه شد که این تست نوشته شد:</b> <c>ComputeCumulativeDemands</c> بازگشتی بود
/// و به ازای هر لوله یک قاب پشته می‌گرفت. با جست‌وجوی دودویی در فرآیندهای جدا،
/// آستانه بین <b>۲۹۳۷ و ۳۰۰۰ لوله در یک زنجیره</b> پیدا شد.
/// <c>StackOverflowException</c> در دات‌نت قابل گرفتن نیست: نه <c>try/catch</c>،
/// نه <c>CrashHandler</c>، نه ذخیره‌ی خودکار — فرآیند بی‌صدا می‌میرد و کار
/// ذخیره‌نشده‌ی کاربر می‌رود.
/// <para>
/// حالا پیمایش دو گذری و حلقه‌ای است و مصرف پشته‌اش ثابت. عدد ۲۰٬۰۰۰ در این
/// تست خیلی فراتر از هر نقشه‌ی واقعی است، ولی عمداً چند برابر آستانه‌ی قبلی
/// انتخاب شده تا اگر کسی روزی پیمایش را دوباره بازگشتی کرد، همین‌جا بگیرد نه
/// در دست کاربر.
/// </para>
/// </remarks>
public class DeepNetworkTests
{
    /// <summary>زنجیره‌ی خطی: علمک → کنتور → n گره → یک مصرف‌کننده.</summary>
    private static GasNetwork BuildChain(int links, double segCm = 10)
    {
        var net = new GasNetwork();
        var prev = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });

        var meter = net.AddNode(new Node
        { Position = new Point3(0, segCm, 0), Kind = NodeKind.Meter });
        net.AddPipe(prev, meter);
        prev = meter;

        for (int i = 1; i <= links; i++)
        {
            var next = net.AddNode(new Node { Position = new Point3(0, segCm * (i + 1), 0) });
            net.AddPipe(prev, next);
            prev = next;
        }

        var leaf = net.AddNode(new Node
        {
            Position = new Point3(0, segCm * (links + 2), 0),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("LI")
        });
        net.AddPipe(prev, leaf);
        return net;
    }

    [Fact]
    public void VeryDeepChain_DoesNotOverflowTheStack()
    {
        var net = BuildChain(20_000);

        net.ComputeCumulativeDemands();

        // بار مصرف‌کننده‌ی انتهایی باید تا علمک بالا آمده باشد
        double leafDemand = TestData.Consumer("LI").Demand;
        Assert.All(net.Pipes, p => Assert.Equal(leafDemand, p.CumulativeDemand, 6));
    }

    [Fact]
    public void VeryDeepChain_StillMarksTheServiceLine()
    {
        var net = BuildChain(20_000);

        net.ComputeCumulativeDemands();

        // فقط لوله‌ی علمک→کنتور روی مسیر علمک است؛ بقیه پس از کنتورند.
        Assert.Equal(1, net.Pipes.Count(p => p.IsServiceLine));
    }

    [Fact]
    public void VeryDeepChain_ReportsTheFullRunLength()
    {
        var net = BuildChain(1_000, segCm: 10);

        // ۱۰۰۲ لوله × ۱۰ سانتی‌متر
        Assert.Equal(10_020, net.LongestRunCm(), 6);
        Assert.Empty(net.NodesDisconnectedFromInlet());
        Assert.False(net.HasCycle);
    }

    /// <summary>
    /// عرض زیاد هم مثل عمق زیاد باید بی‌دردسر باشد — ستاره‌ای با هزاران شاخه.
    /// </summary>
    [Fact]
    public void VeryWideNetwork_IsHandled()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 100, 0), Kind = NodeKind.Meter });
        net.AddPipe(inlet, meter);

        const int branches = 5_000;
        for (int i = 0; i < branches; i++)
        {
            var leaf = net.AddNode(new Node
            {
                Position = new Point3(i + 1, 200, 0),
                Kind = NodeKind.Consumer,
                Consumer = TestData.Consumer("LI")
            });
            net.AddPipe(meter, leaf);
        }

        net.ComputeCumulativeDemands();

        var serviceLine = net.Pipes.Single(p => p.IsServiceLine);
        Assert.Equal(TestData.Consumer("LI").Demand * branches, serviceLine.CumulativeDemand, 6);
    }
}
