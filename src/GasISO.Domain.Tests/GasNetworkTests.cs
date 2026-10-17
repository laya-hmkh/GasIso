using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

public class GasNetworkTests
{
    /// <summary>
    /// شبکه‌ی نمونه: علمک → کنتور، سپس دو شاخه —
    /// یکی به اجاق (۰٫۷) و یکی به دو بخاری (۰٫۶ + ۰٫۶).
    /// </summary>
    private static GasNetwork BuildSample()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 200) });
        net.AddPipe(inlet, meter);

        var split = net.AddNode(new Node { Position = meter.Position.Translate(IsoDirection.ZPlus, 100) });
        net.AddPipe(meter, split);

        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Tag = "GC", Consumer = TestData.Consumer("GC"),
            Position = split.Position.Translate(IsoDirection.YPlus, 300)
        });
        net.AddPipe(split, stove);

        var h1 = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Tag = "H", Consumer = TestData.Consumer("H"),
            Position = split.Position.Translate(IsoDirection.XPlus, 150)
        });
        net.AddPipe(split, h1);

        var h2 = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Tag = "H", Consumer = TestData.Consumer("H"),
            Position = h1.Position.Translate(IsoDirection.XPlus, 150)
        });
        net.AddPipe(h1, h2);

        return net;
    }

    [Fact]
    public void LongestRun_ReachesFarthestConsumer()
    {
        // مسیر اجاق:      200 + 100 + 300       = 600
        // مسیر بخاری دوم: 200 + 100 + 150 + 150 = 600
        Assert.Equal(600, BuildSample().LongestRunCm(), 6);
    }

    [Fact]
    public void CumulativeDemand_SumsDownstreamLoads()
    {
        var net = BuildSample();
        net.ComputeCumulativeDemands();

        var serviceLine = net.Pipes.First();
        // کل شبکه: اجاق ۰٫۷ + دو بخاری ۱٫۲ = ۱٫۹
        Assert.Equal(1.9, serviceLine.CumulativeDemand, 6);

        // لوله‌ی بین دو بخاری فقط بار بخاری دوم را می‌برد.
        var lastLeg = net.Pipes.Last();
        Assert.Equal(0.6, lastLeg.CumulativeDemand, 6);
    }

    [Fact]
    public void SizeNetwork_AssignsSizeToEveryPipe()
    {
        var net = BuildSample();
        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(6.0, result.LongestRunM, 6);
        Assert.All(net.Pipes, p => Assert.NotNull(p.ComputedSize));
    }

    [Fact]
    public void ConsumerCounts_GroupsByCode()
    {
        var counts = BuildSample().ConsumerCounts();
        Assert.Equal(2, counts["H"]);
        Assert.Equal(1, counts["GC"]);
    }

    [Fact]
    public void Network_WithoutServiceInlet_ThrowsClearError()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = Point3.Origin });
        Assert.Throws<InvalidOperationException>(() => net.LongestRunCm());
    }
}
