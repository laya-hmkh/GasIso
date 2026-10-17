using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

public class FittingEstimatorTests
{
    private static Node At(GasNetwork net, Point3 p, NodeKind kind = NodeKind.Junction) =>
        net.AddNode(new Node { Position = p, Kind = kind });

    private static int Count(GasNetwork net, FittingKind kind) =>
        FittingEstimator.Estimate(net)[kind];

    [Fact]
    public void StraightRun_HasNoElbows()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 250));
        net.AddPipe(a, b);
        net.AddPipe(b, c);

        Assert.Equal(0, Count(net, FittingKind.Elbow));
    }

    [Fact]
    public void DirectionChange_CountsAsElbow()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, b.Position.Translate(IsoDirection.ZPlus, 100));
        net.AddPipe(a, b);
        net.AddPipe(b, c);

        Assert.Equal(1, Count(net, FittingKind.Elbow));
    }

    [Fact]
    public void ThreeWayJunction_IsOneTee()
    {
        var net = new GasNetwork();
        var hub = At(net, Point3.Origin);
        foreach (var d in new[] { IsoDirection.XPlus, IsoDirection.YPlus, IsoDirection.ZPlus })
            net.AddPipe(hub, At(net, Point3.Origin.Translate(d, 100)));

        Assert.Equal(1, Count(net, FittingKind.Tee));
        // گره سه‌راهی نباید هم‌زمان زانویی شمرده شود.
        Assert.Equal(0, Count(net, FittingKind.Elbow));
    }

    [Fact]
    public void FourWayJunction_IsTwoTees()
    {
        var net = new GasNetwork();
        var hub = At(net, Point3.Origin);
        foreach (var d in new[] { IsoDirection.XPlus, IsoDirection.XMinus,
                                  IsoDirection.YPlus, IsoDirection.ZPlus })
            net.AddPipe(hub, At(net, Point3.Origin.Translate(d, 100)));

        // اتصال n راهه معادل n-2 سه‌راهی است.
        Assert.Equal(2, Count(net, FittingKind.Tee));
    }

    [Fact]
    public void SizeChange_CountsAsReducer()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, b.Position.Translate(IsoDirection.XPlus, 100));

        var p1 = net.AddPipe(a, b);
        var p2 = net.AddPipe(b, c);
        p1.OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1\"");
        p2.OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1/2\"");

        Assert.Equal(1, Count(net, FittingKind.Reducer));
    }

    [Fact]
    public void SameSizeStraightRun_HasNoReducer()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, b.Position.Translate(IsoDirection.XPlus, 100));

        var size = TestData.Table.Sizes.First(s => s.Key == "1\"");
        net.AddPipe(a, b).OverrideSize = size;
        net.AddPipe(b, c).OverrideSize = size;

        Assert.Equal(0, Count(net, FittingKind.Reducer));
    }

    [Fact]
    public void BendWithSizeChange_CountsAsBothElbowAndReducer()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, b.Position.Translate(IsoDirection.ZPlus, 100));

        net.AddPipe(a, b).OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1\"");
        net.AddPipe(b, c).OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1/2\"");

        var est = FittingEstimator.Estimate(net);
        Assert.Equal(1, est[FittingKind.Elbow]);
        Assert.Equal(1, est[FittingKind.Reducer]);
    }

    [Fact]
    public void Valves_AreCountedFromNodeKind()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var v = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100), NodeKind.Valve);
        net.AddPipe(a, v);

        Assert.Equal(1, Count(net, FittingKind.Valve));
    }

    // ==================== گزارش کارفرما: تبدیل صفر شمرده می‌شد ====================

    /// <summary>
    /// شکل واقعی نقشه‌ی گاز: ستون فقرات ۱ اینچ که شاخه‌ی ½ اینچ از آن جدا می‌شود.
    /// تغییر سایز دقیقاً روی همان گره سه‌راهی می‌افتد.
    /// </summary>
    /// <remarks>
    /// نسخه‌ی پیشین گره‌های ۳+ لوله‌ای را با <c>continue</c> رد می‌کرد و اصلاً
    /// سایزها را نگاه نمی‌کرد، پس روی چنین نقشه‌ای <b>صفر</b> تبدیل پیشنهاد
    /// می‌داد — گزارش کارفرما.
    /// </remarks>
    [Fact]
    public void SizeChange_AtABranch_CountsAsReducer()
    {
        var net = new GasNetwork();
        var hub = At(net, Point3.Origin);
        var up = At(net, Point3.Origin.Translate(IsoDirection.XMinus, 100));
        var on = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var branch = At(net, Point3.Origin.Translate(IsoDirection.ZPlus, 100));

        var inch1 = TestData.Table.Sizes.First(s => s.Key == "1\"");
        var half = TestData.Table.Sizes.First(s => s.Key == "1/2\"");

        net.AddPipe(up, hub).OverrideSize = inch1;
        net.AddPipe(hub, on).OverrideSize = inch1;
        net.AddPipe(hub, branch).OverrideSize = half;   // ← شاخه‌ی کوچک‌تر

        var est = FittingEstimator.Estimate(net);
        Assert.Equal(1, est[FittingKind.Reducer]);
        Assert.Equal(1, est[FittingKind.Tee]);
    }

    /// <summary>سه‌راهیِ ۱ اینچ با دو شاخه‌ی ½ اینچ، دو تبدیل لازم دارد نه یکی.</summary>
    [Fact]
    public void TwoSmallerBranches_CountAsTwoReducers()
    {
        var net = new GasNetwork();
        var hub = At(net, Point3.Origin);
        var up = At(net, Point3.Origin.Translate(IsoDirection.XMinus, 100));

        var inch1 = TestData.Table.Sizes.First(s => s.Key == "1\"");
        var half = TestData.Table.Sizes.First(s => s.Key == "1/2\"");

        net.AddPipe(up, hub).OverrideSize = inch1;
        net.AddPipe(hub, At(net, Point3.Origin.Translate(IsoDirection.ZPlus, 100)))
           .OverrideSize = half;
        net.AddPipe(hub, At(net, Point3.Origin.Translate(IsoDirection.YPlus, 100)))
           .OverrideSize = half;

        Assert.Equal(2, Count(net, FittingKind.Reducer));
    }

    /// <summary>سه‌راهی هم‌سایز هیچ تبدیلی نمی‌خواهد.</summary>
    [Fact]
    public void SameSizeBranch_HasNoReducer()
    {
        var net = new GasNetwork();
        var hub = At(net, Point3.Origin);
        var size = TestData.Table.Sizes.First(s => s.Key == "1\"");

        foreach (var d in new[] { IsoDirection.XPlus, IsoDirection.XMinus, IsoDirection.ZPlus })
            net.AddPipe(hub, At(net, Point3.Origin.Translate(d, 100))).OverrideSize = size;

        Assert.Equal(0, Count(net, FittingKind.Reducer));
    }

    /// <summary>لوله‌ی بی‌سایز نباید تغییر سایز جعلی بسازد.</summary>
    [Fact]
    public void UnsizedPipe_DoesNotCreateAReducer()
    {
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        var c = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 200));

        net.AddPipe(a, b).OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1\"");
        net.AddPipe(b, c);   // بی‌سایز

        Assert.Equal(0, Count(net, FittingKind.Reducer));
    }

    [Fact]
    public void Couplings_AreNeverEstimated()
    {
        // بوشن به طول شاخه‌های لوله بستگی دارد، نه به شکل نقشه.
        var net = new GasNetwork();
        var a = At(net, Point3.Origin);
        var b = At(net, Point3.Origin.Translate(IsoDirection.XPlus, 100));
        net.AddPipe(a, b);

        Assert.Equal(0, Count(net, FittingKind.Coupling));
    }

    [Fact]
    public void EndpointsAndEmptyNetwork_ProduceNoFittings()
    {
        var est = FittingEstimator.Estimate(new GasNetwork());
        Assert.All(Enum.GetValues<FittingKind>(), k => Assert.Equal(0, est[k]));
    }

    [Fact]
    public void FittingCounts_TotalsAcrossJointTypes()
    {
        var counts = new FittingCounts();
        counts.Elbow.Welded = 12;
        counts.Elbow.Threaded = 4;

        Assert.Equal(16, counts.Elbow.Total);
        Assert.False(counts.IsEmpty);
        Assert.True(new FittingCounts().IsEmpty);
    }
}
