using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// لوله‌ای که از علمک قابل دسترسی نیست بار صفر می‌گیرد و موتور برایش
/// کوچک‌ترین سایز را انتخاب می‌کند — روی برگه به‌شکل «½ اینچ» چاپ می‌شود در
/// حالی که ممکن است مصرف‌کننده‌ی سنگینی پشتش باشد. این همان چیزی است که
/// کاربر در فایل اشکالات گزارش کرده.
/// </summary>
public class UnreachablePipeSizingTests
{
    private static (GasNetwork Net, Pipe Fed, Pipe Orphan) Build()
    {
        var net = new GasNetwork();

        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 200, 0), Kind = NodeKind.Meter });
        var heater = net.AddNode(new Node
        {
            Position = new Point3(0, 600, 0),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("WWH")          // ۲٫۵
        });
        net.AddPipe(inlet, meter);
        var fed = net.AddPipe(meter, heater);

        // شاخه‌ی جدا افتاده با مشعل ۵ مترمکعبی
        var loose = net.AddNode(new Node { Position = new Point3(900, 0, 0) });
        var burner = net.AddNode(new Node
        {
            Position = new Point3(900, 400, 0),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B-SH")         // ۵
        });
        var orphan = net.AddPipe(loose, burner);

        return (net, fed, orphan);
    }

    /// <summary>لوله‌ی جدا افتاده نباید سایز بگیرد — نه کوچک‌ترین سایز.</summary>
    [Fact]
    public void UnreachablePipe_GetsNoSizeAtAll()
    {
        var (net, _, orphan) = Build();

        TestData.Engine.SizeNetwork(net);

        Assert.Null(orphan.ComputedSize);
    }

    /// <summary>لوله‌های سالم باید مثل همیشه سایز بگیرند.</summary>
    [Fact]
    public void ReachablePipes_AreStillSized()
    {
        var (net, fed, _) = Build();

        TestData.Engine.SizeNetwork(net);

        Assert.NotNull(fed.ComputedSize);
    }

    /// <summary>
    /// مصرف ۵ در ردیف ۱۴ متر: ½"=۲ و ¾"=۴٫۳ کافی نیستند، پس ۱ اینچ.
    /// این عدد از خود جدول ظرفیت می‌آید و ثابت می‌کند ½ اینچ برای بار ۵ غلط است.
    /// </summary>
    [Fact]
    public void LoadOfFive_AtFourteenMetres_NeedsOneInch()
    {
        var size = TestData.Engine.SelectSize(lengthM: 14, q: 5);

        Assert.Equal("1\"", size.Key);
    }
}
