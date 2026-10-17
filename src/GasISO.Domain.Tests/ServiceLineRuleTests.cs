using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// قید ضوابط: «سایز لوله از سر علمک R تا کنتور هیچوقت نباید از ۱ اینچ کمتر شود».
/// </summary>
/// <remarks>
/// این تست‌ها عمداً <see cref="Sizing.SizingEngine.SizeNetwork"/> — یعنی همان مسیری
/// که برنامه واقعاً استفاده می‌کند — را می‌سنجند، نه متد کمکی را جداگانه.
/// نسخه‌ی اول این قید پیاده و تست شده بود ولی <c>SizeNetwork</c> هرگز صدایش نمی‌زد،
/// و تستِ متدِ تنها این را نگرفت.
/// </remarks>
public class ServiceLineRuleTests
{
    /// <summary>علمک → کنتور → مصرف‌کننده‌ی کم‌مصرف (اجاق ۰٫۷).</summary>
    private static (GasNetwork Net, Pipe Service, Pipe After) BuildMeteredRun()
    {
        var net = new GasNetwork();

        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });

        var meter = net.AddNode(new Node
        {
            Kind = NodeKind.Meter, Tag = "M",
            Position = Point3.Origin.Translate(IsoDirection.XPlus, 300)
        });
        var service = net.AddPipe(inlet, meter);

        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Tag = "GC", Consumer = TestData.Consumer("GC"),
            Position = meter.Position.Translate(IsoDirection.ZPlus, 200)
        });
        var after = net.AddPipe(meter, stove);

        return (net, service, after);
    }

    [Fact]
    public void ServiceLine_IsNeverBelowOneInch_ThroughSizeNetwork()
    {
        var (net, service, after) = BuildMeteredRun();
        TestData.Engine.SizeNetwork(net);

        // بار فقط ۰٫۷ است؛ بدون قید، ½ اینچ کفایت می‌کرد.
        Assert.Equal(0.7, service.CumulativeDemand, 6);
        Assert.Equal("1\"", service.ComputedSize!.Key);

        // پایین‌دست کنتور قید ندارد و باید کوچک‌ترین سایز کافی را بگیرد.
        Assert.Equal("1/2\"", after.ComputedSize!.Key);
    }

    [Fact]
    public void OnlyPipesUpstreamOfMeter_AreMarkedAsServiceLine()
    {
        var (net, service, after) = BuildMeteredRun();
        TestData.Engine.SizeNetwork(net);

        Assert.True(service.IsServiceLine);
        Assert.False(after.IsServiceLine);
    }

    [Fact]
    public void EveryPipeBeforeTheMeter_IsConstrained()
    {
        // علمک → گره میانی → کنتور: هر دو لوله باید مقید باشند.
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var mid = net.AddNode(new Node
        { Position = Point3.Origin.Translate(IsoDirection.XPlus, 150) });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = mid.Position.Translate(IsoDirection.ZPlus, 150) });

        var first = net.AddPipe(inlet, mid);
        var second = net.AddPipe(mid, meter);

        var lamp = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("LI"),
            Position = meter.Position.Translate(IsoDirection.YPlus, 100)
        });
        net.AddPipe(meter, lamp);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.True(first.IsServiceLine);
        Assert.True(second.IsServiceLine);
        Assert.Equal("1\"", first.ComputedSize!.Key);
        Assert.Equal("1\"", second.ComputedSize!.Key);
        Assert.Equal(2, result.ServiceLinePipeCount);
    }

    [Fact]
    public void MultipleMeters_AllServiceRunsAreConstrained()
    {
        // علمک → کلکتور → دو کنتور، هر کدام با یک مصرف‌کننده‌ی کوچک.
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var collector = net.AddNode(new Node
        { Position = Point3.Origin.Translate(IsoDirection.XPlus, 200) });
        var trunk = net.AddPipe(inlet, collector);

        foreach (var dir in new[] { IsoDirection.YPlus, IsoDirection.ZPlus })
        {
            var meter = net.AddNode(new Node
            { Kind = NodeKind.Meter, Position = collector.Position.Translate(dir, 150) });
            net.AddPipe(collector, meter);

            var stove = net.AddNode(new Node
            {
                Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC"),
                Position = meter.Position.Translate(dir, 150)
            });
            net.AddPipe(meter, stove);
        }

        TestData.Engine.SizeNetwork(net);

        Assert.True(trunk.IsServiceLine);
        // سه لوله مقید: تنه + دو انشعاب تا کنتورها.
        Assert.Equal(3, net.Pipes.Count(p => p.IsServiceLine));
        Assert.All(net.Pipes.Where(p => p.IsServiceLine),
            p => Assert.True(p.ComputedSize!.Inch >= 1.0));
    }

    [Fact]
    public void LargeLoad_ServiceLineStillFollowsCapacityTable()
    {
        // قید فقط کفِ سایز است؛ نباید مانع بزرگ‌تر شدن لوله شود.
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 300) });
        var service = net.AddPipe(inlet, meter);

        // سه مشعل شوفاژ = ۱۸ مترمکعب بر ساعت. در طول ۵ متر (ردیف ۶ جدول)
        // ظرفیت ۱ اینچ ۱۲٫۹ است، پس باید به ۱¼ اینچ برود.
        for (int i = 1; i <= 3; i++)
        {
            var boiler = net.AddNode(new Node
            {
                Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B"),   // ۶٫۰
                Position = meter.Position.Translate(IsoDirection.ZPlus, 100 * i)
            });
            net.AddPipe(meter, boiler);
        }

        TestData.Engine.SizeNetwork(net);

        Assert.Equal(18.0, service.CumulativeDemand, 6);
        Assert.Equal("1 1/4\"", service.ComputedSize!.Key);
    }

    [Fact]
    public void NetworkWithoutMeter_ReportsWarning()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC"),
            Position = Point3.Origin.Translate(IsoDirection.XPlus, 300)
        });
        net.AddPipe(inlet, stove);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.False(result.HasMeter);
        Assert.Equal(0, result.ServiceLinePipeCount);
        Assert.NotNull(result.Warning);
    }

    [Fact]
    public void ResizingTwice_DoesNotAccumulateServiceLineFlags()
    {
        var (net, _, after) = BuildMeteredRun();
        TestData.Engine.SizeNetwork(net);
        TestData.Engine.SizeNetwork(net);

        Assert.False(after.IsServiceLine);
        Assert.Equal(1, net.Pipes.Count(p => p.IsServiceLine));
    }
}
