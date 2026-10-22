using GasISO.Domain.Geometry;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// قاعده‌ی «حداکثر ۵۰٪ تغییر» روی نقشه‌ی ثبت‌شده.
/// </summary>
/// <remarks>
/// هدف قاعده گرفتن تقلب است — یک نقشه‌ی پولی که با دستکاری برای ساختمان دیگری
/// تحویل شود — نه گرفتن ویرایش معمولی. هر تست یکی از این دو سمت را می‌سنجد.
/// </remarks>
public class ChangeMeterTests
{
    /// <summary>زنجیره‌ای از <paramref name="pipes"/> لوله‌ی ۱۰۰ سانتی، بدون مصرف‌کننده.</summary>
    private static (GasNetwork Net, List<Node> Nodes) Chain(int pipes)
    {
        var net = new GasNetwork();
        var nodes = new List<Node> { net.AddNode(new Node { Position = Point3.Origin }) };
        for (int i = 1; i <= pipes; i++)
        {
            nodes.Add(net.AddNode(new Node { Position = Point3.Origin.Translate(IsoDirection.XPlus, i * 100) }));
            net.AddPipe(nodes[^2], nodes[^1]);
        }
        return (net, nodes);
    }

    private static Node AddTail(GasNetwork net, Node from, double lengthCm = 100)
    {
        var n = net.AddNode(new Node { Position = from.Position.Translate(IsoDirection.ZPlus, lengthCm) });
        net.AddPipe(from, n);
        return n;
    }

    [Fact]
    public void Untouched_IsZero()
    {
        var (net, _) = Chain(10);
        var baseline = DrawingBaseline.Capture(net);

        var report = ChangeMeter.Measure(baseline, net);

        Assert.Equal(0, report.Changed);
        Assert.Equal(0, report.Percent);
        Assert.False(report.ExceedsLimit);
    }

    [Fact]
    public void ExactlyFiftyPercent_IsAllowed()
    {
        var (net, nodes) = Chain(10);
        var baseline = DrawingBaseline.Capture(net);

        // ۵ لوله‌ی تازه روی نقشه‌ی ۱۰ لوله‌ای — دقیقاً ۵۰٪.
        var tip = nodes[^1];
        for (int i = 0; i < 5; i++) tip = AddTail(net, tip);

        var report = ChangeMeter.Measure(baseline, net);
        Assert.Equal(5, report.Added);
        Assert.Equal(50, report.Percent);
        Assert.False(report.ExceedsLimit);   // «تا ۵۰٪» یعنی خودِ ۵۰٪ مجاز است
    }

    [Fact]
    public void JustOverFiftyPercent_RequiresANewDrawing()
    {
        var (net, nodes) = Chain(10);
        var baseline = DrawingBaseline.Capture(net);

        var tip = nodes[^1];
        for (int i = 0; i < 6; i++) tip = AddTail(net, tip);

        var report = ChangeMeter.Measure(baseline, net);
        Assert.Equal(60, report.Percent);
        Assert.True(report.ExceedsLimit);
    }

    [Fact]
    public void Removals_Count()
    {
        var (net, _) = Chain(10);
        var baseline = DrawingBaseline.Capture(net);

        foreach (var p in net.Pipes.Take(6).ToList()) net.Remove(p);

        var report = ChangeMeter.Measure(baseline, net);
        Assert.Equal(6, report.Removed);
        Assert.True(report.ExceedsLimit);
    }

    [Fact]
    public void LengthChanges_Count()
    {
        var (net, nodes) = Chain(4);
        var baseline = DrawingBaseline.Capture(net);

        // کشیدن آخرین گره، طول آخرین لوله را از ۱۰۰ به ۳۵۰ می‌برد.
        nodes[^1].Position = nodes[^2].Position.Translate(IsoDirection.XPlus, 350);

        var report = ChangeMeter.Measure(baseline, net);
        Assert.Equal(1, report.Modified);
        Assert.Equal(25, report.Percent);
    }

    [Fact]
    public void RoundingNoise_IsNotAChange()
    {
        var (net, nodes) = Chain(4);
        var baseline = DrawingBaseline.Capture(net);

        nodes[^1].Position = nodes[^1].Position with { X = nodes[^1].Position.X + 0.4 };

        Assert.Equal(0, ChangeMeter.Measure(baseline, net).Changed);
    }

    /// <summary>
    /// مرتب کردن ظاهر نقشه — جابه‌جا کردن کل یک شاخه بدون تغییر طول — تغییر نیست.
    /// چیدمان روی صفحه مال ساختمان دیگر نمی‌شود.
    /// </summary>
    [Fact]
    public void MovingWithoutResizing_IsNotAChange()
    {
        var (net, _) = Chain(4);
        var baseline = DrawingBaseline.Capture(net);

        foreach (var n in net.Nodes) n.Position = n.Position with { Z = n.Position.Z + 500 };

        Assert.Equal(0, ChangeMeter.Measure(baseline, net).Changed);
    }

    [Fact]
    public void Rewiring_Counts()
    {
        var (net, nodes) = Chain(4);
        var baseline = DrawingBaseline.Capture(net);

        // لوله‌ی آخر حذف و با همان شناسه به گره‌ی دیگری وصل می‌شود.
        var last = net.Pipes[^1];
        net.Remove(last);
        var stray = net.AddNode(new Node { Position = nodes[^2].Position.Translate(IsoDirection.YPlus, 100) });
        net.Add(new Pipe { Id = last.Id, From = nodes[^2], To = stray });

        Assert.Equal(1, ChangeMeter.Measure(baseline, net).Modified);
    }

    [Fact]
    public void ReversedPipe_IsTheSamePipe()
    {
        var (net, _) = Chain(2);
        var baseline = DrawingBaseline.Capture(net);

        var p = net.Pipes[0];
        net.Remove(p);
        net.Add(new Pipe { Id = p.Id, From = p.To, To = p.From });

        Assert.Equal(0, ChangeMeter.Measure(baseline, net).Changed);
    }

    [Fact]
    public void ConsumerChanges_Count()
    {
        var net = LicenseFixture.Network(pipes: 3);   // ۳ لوله + ۱ مصرف‌کننده
        var baseline = DrawingBaseline.Capture(net);
        Assert.Equal(4, baseline.Size);

        var consumer = net.Nodes.Single(n => n.Kind == NodeKind.Consumer);
        consumer.Consumer = TestData.Consumer("B");   // اجاق ← مشعل

        var report = ChangeMeter.Measure(baseline, net);
        Assert.Equal(1, report.Modified);
        Assert.Equal(25, report.Percent);
    }

    /// <summary>
    /// مهم‌ترین تست این فایل: سنجش <b>تجمعی</b> است. دو ویرایش ۳۰ درصدی پشت سر
    /// هم ۶۰٪ است، نه دو بار ۳۰٪. اگر با ذخیره‌ی قبلی مقایسه می‌شد، با ویرایش‌های
    /// کوچک پیاپی یک ساختمان کاملاً تازه ساخته می‌شد.
    /// </summary>
    [Fact]
    public void ChangesAccumulate_AgainstTheRegisteredBaseline()
    {
        var (net, nodes) = Chain(10);
        var baseline = DrawingBaseline.Capture(net);

        var tip = nodes[^1];
        for (int i = 0; i < 3; i++) tip = AddTail(net, tip);
        Assert.False(ChangeMeter.Measure(baseline, net).ExceedsLimit);   // ۳۰٪

        for (int i = 0; i < 3; i++) tip = AddTail(net, tip);
        var report = ChangeMeter.Measure(baseline, net);                  // ۶۰٪
        Assert.True(report.ExceedsLimit);
        Assert.Equal(60, report.Percent);
    }

    /// <summary>
    /// پاک کردن همه و کشیدن از نو، حتی با همان شکل، ۲۰۰٪ است: شناسه‌ها تازه‌اند.
    /// </summary>
    [Fact]
    public void RedrawingFromScratch_IsAFullChange()
    {
        var (net, _) = Chain(5);
        var baseline = DrawingBaseline.Capture(net);

        var (fresh, _) = Chain(5);

        var report = ChangeMeter.Measure(baseline, fresh);
        Assert.Equal(5, report.Removed);
        Assert.Equal(5, report.Added);
        Assert.True(report.ExceedsLimit);
    }

    [Fact]
    public void EmptyBaseline_AnythingIsAFullChange()
    {
        var baseline = DrawingBaseline.Capture(new GasNetwork());
        var (net, _) = Chain(1);

        Assert.Equal(0, ChangeMeter.Measure(baseline, new GasNetwork()).Ratio);
        Assert.True(ChangeMeter.Measure(baseline, net).ExceedsLimit);
    }
}
