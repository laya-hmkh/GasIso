using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// شاخه‌ای که به‌خطای چسبیدن ماوس از شبکه جدا افتاده باشد، بی‌صدا با کوچک‌ترین
/// سایز محاسبه می‌شود چون پیمایش بار از علمک هرگز به آن نمی‌رسد. نقشه سایزخورده
/// به نظر می‌رسد ولی غلط است — پس شبکه باید بتواند این حالت را گزارش کند.
/// </summary>
public class DisconnectedNetworkTests
{
    /// <summary>علمک → کنتور → مشعل، به‌همراه یک شاخه‌ی کاملاً جدا با اجاق گاز.</summary>
    private static (GasNetwork Network, Pipe Orphan) BuildSplitNetwork()
    {
        var net = new GasNetwork();

        var inlet = net.AddNode(new Node
        { Position = new Point3(0, 0, 0), Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 200, 0), Kind = NodeKind.Meter });
        var boiler = net.AddNode(new Node
        {
            Position = new Point3(0, 500, 0),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, boiler);

        // شاخه‌ی جدا افتاده — دقیقاً همان چیزی که کلیک خارج از شعاع چسبیدن می‌سازد.
        var stray = net.AddNode(new Node { Position = new Point3(900, 0, 0) });
        var stove = net.AddNode(new Node
        {
            Position = new Point3(900, 300, 0),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("GC")
        });
        var orphan = net.AddPipe(stray, stove);

        return (net, orphan);
    }

    [Fact]
    public void DisconnectedBranch_GetsZeroDemand_AndIsThereforeUndersized()
    {
        var (net, orphan) = BuildSplitNetwork();
        net.ComputeCumulativeDemands();

        // این همان خرابی خاموش است: اجاق گاز روی شاخه هست ولی بارش دیده نمی‌شود.
        Assert.Equal(0, orphan.CumulativeDemand);
    }

    [Fact]
    public void NodesDisconnectedFromInlet_AreReported()
    {
        var (net, _) = BuildSplitNetwork();

        var orphans = net.NodesDisconnectedFromInlet();

        Assert.Equal(2, orphans.Count);
        Assert.Contains(orphans, n => n.Consumer?.Code == "GC");
    }

    [Fact]
    public void FullyConnectedNetwork_ReportsNoOrphans()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 200, 0), Kind = NodeKind.Meter });
        net.AddPipe(inlet, meter);

        Assert.Empty(net.NodesDisconnectedFromInlet());
    }

    /// <summary>بدون علمک، هنوز چیزی برای سنجیدن نیست و نباید استثنا پرتاب شود.</summary>
    [Fact]
    public void NetworkWithoutInlet_ReportsNoOrphans()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = Point3.Origin });

        Assert.Empty(net.NodesDisconnectedFromInlet());
    }
}
