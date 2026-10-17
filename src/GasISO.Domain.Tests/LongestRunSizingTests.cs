using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// سایزبندی بر پایه‌ی <b>طولانی‌ترین مسیر</b> — یک ردیف جدول برای همه‌ی شاخه‌ها.
/// </summary>
/// <remarks>
/// این تصمیم یک بار برگشت و دوباره برگردانده شد؛ همین فایل نگهبان آن است.
/// <para>
/// بین ۱۴۰۵/۰۶/۰۸ و ۱۴۰۵/۰۶/۱۰ برنامه هر پاره‌لوله را با طول خودش سایز
/// می‌داد، بر پایه‌ی مثال کاربر در <c>Guide/نظرات.pdf</c>: لوله‌ی ۱۵۰
/// سانتی‌متری با بار ۶ باید ¾ اینچ شود. کاربر بعداً گفت آن مثال اشتباه بوده و
/// همان لوله باید <b>۱ اینچ</b> شود — یعنی همان چیزی که دو ویدیوی آموزشی
/// می‌گویند. تست پیشین (<c>BranchLengthSizingTests</c>) حذف شد و این جایش آمد.
/// </para>
/// <para>
/// عددهای مرجع، از جدول ظرفیت: با <c>L = ۱۲٫۵</c> متر ردیف ۱۴ متر انتخاب
/// می‌شود که در آن ¾ اینچ ظرفیت ۴٫۳ دارد — برای بار ۶ کافی نیست — و ۱ اینچ
/// ظرفیت ۸٫۱. با روش غلطِ طول‌شاخه ردیف ۲ متر می‌آمد که ¾ اینچ در آن ۱۲٫۳
/// ظرفیت دارد و سایز را اشتباهاً کوچک می‌کرد.
/// </para>
/// </remarks>
public class LongestRunSizingTests
{
    /// <summary>
    /// مثال تصحیح‌شده‌ی کاربر: طولانی‌ترین مسیر ۱۲٫۵ متر، و یک شاخه‌ی کوتاه
    /// ۱۵۰ سانتی‌متری تا مشعل شوفاژ با بار ۶ مترمکعب بر ساعت.
    /// </summary>
    private static (GasNetwork Net, Pipe Short) BuildUserExample()
    {
        var net = new GasNetwork();

        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var tee = net.AddNode(new Node { Position = new Point3(0, 150, 500) });

        // مصرف‌کننده‌ی دور: مسیر ۱۵۰ + ۵۰۰ + ۶۰۰ = ۱۲۵۰ سانتی‌متر = ۱۲٫۵ متر
        var far = net.AddNode(new Node
        {
            Position = new Point3(600, 150, 500),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("GC")
        });

        // شاخه‌ی کوتاه ۱۵۰ سانتی‌متری تا مشعل شوفاژ (۶ مترمکعب بر ساعت)
        var burner = net.AddNode(new Node
        {
            Position = new Point3(0, 300, 500),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, tee);
        net.AddPipe(tee, far);
        var shortPipe = net.AddPipe(tee, burner);

        return (net, shortPipe);
    }

    /// <summary>شاخه‌ی ۱۵۰ سانتی‌متری با بار ۶ باید ۱ اینچ شود، نه ¾ اینچ.</summary>
    [Fact]
    public void ShortBranch_IsSizedByTheLongestRun_NotItsOwnLength()
    {
        var (net, shortPipe) = BuildUserExample();

        TestData.Engine.SizeNetwork(net);

        Assert.Equal(150, shortPipe.LengthCm, 6);
        Assert.Equal(6.0, shortPipe.CumulativeDemand, 6);

        // با طول خودِ لوله ¾ اینچ در می‌آمد؛ همان چیزی که کاربر گفت اشتباه بوده.
        Assert.Equal("1\"", shortPipe.ComputedSize!.Key);
    }

    /// <summary><c>L</c> و ردیف انتخاب‌شده باید همان‌هایی باشند که انتظار می‌رود.</summary>
    [Fact]
    public void LongestRun_DrivesTheChosenTableRow()
    {
        var (net, _) = BuildUserExample();

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(12.5, result.LongestRunM, 6);
        Assert.Equal(14, result.TableRowM, 6);
    }

    /// <summary>
    /// همه‌ی پاره‌لوله‌های شبکه با یک ردیف واحد سایز می‌گیرند، نه هرکدام با
    /// ردیف خودش.
    /// </summary>
    [Fact]
    public void EverySegment_UsesTheSameTableRow()
    {
        var (net, _) = BuildUserExample();

        var result = TestData.Engine.SizeNetwork(net);
        var row = TestData.Table.SelectRow(result.LongestRunM);

        Assert.All(net.Pipes, p =>
        {
            Assert.NotNull(p.ComputedSize);
            Assert.True(row.Capacity[p.ComputedSize!.Key] >= p.CumulativeDemand,
                $"لوله‌ی {p.LengthCm} سانتی‌متری با بار {p.CumulativeDemand} " +
                $"سایز {p.ComputedSize.Key} گرفته که در ردیف {result.TableRowM} متر کافی نیست.");
        });
    }

    /// <summary>قید ۱ اینچ مسیر علمک تا کنتور سر جایش است.</summary>
    [Fact]
    public void ServiceLineRule_StillHolds()
    {
        var (net, _) = BuildUserExample();

        TestData.Engine.SizeNetwork(net);

        var service = net.Pipes.Where(p => p.IsServiceLine).ToList();
        Assert.NotEmpty(service);
        Assert.All(service, p => Assert.True(p.ComputedSize!.Inch >= 1.0));
    }

    /// <summary>
    /// شاخه‌ی کوتاه و شاخه‌ی بلند با بار برابر، سایز برابر می‌گیرند — چون ردیف
    /// جدولشان یکی است. این دقیقاً تفاوت روش با نسخه‌ی برگشت‌خورده است.
    /// </summary>
    [Fact]
    public void EqualLoads_GetEqualSizes_RegardlessOfBranchLength()
    {
        var net = new GasNetwork();

        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var tee = net.AddNode(new Node { Position = new Point3(0, 150, 500) });

        var near = net.AddNode(new Node
        {
            Position = new Point3(0, 300, 500),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });
        var farAway = net.AddNode(new Node
        {
            Position = new Point3(600, 150, 500),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, tee);
        var shortBranch = net.AddPipe(tee, near);      // ۱۵۰ سانتی‌متر
        var longBranch = net.AddPipe(tee, farAway);    // ۶۰۰ سانتی‌متر

        TestData.Engine.SizeNetwork(net);

        Assert.Equal(150, shortBranch.LengthCm, 6);
        Assert.Equal(600, longBranch.LengthCm, 6);
        Assert.Equal(shortBranch.CumulativeDemand, longBranch.CumulativeDemand, 6);
        Assert.Equal(longBranch.ComputedSize!.Key, shortBranch.ComputedSize!.Key);
    }
}
