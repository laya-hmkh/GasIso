using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// حلقه در شبکه نباید بی‌صدا به سایز غلط روی برگه برسد.
/// </summary>
/// <remarks>
/// <b>چه شد که این تست‌ها نوشته شدند:</b> پیمایش بار تجمعی با یک مجموعه‌ی
/// <c>visited</c> کار می‌کند و فرض می‌گیرد شبکه درخت است. در یک حلقه، لوله‌ای که
/// دوم کشف می‌شود هرگز بار نمی‌گیرد و <c>Q = ۰</c> می‌ماند؛ بعد کوچک‌ترین سایز
/// جدول را می‌گرفت و با رنگ استاندارد ½ اینچ (مشکی) روی برگه‌ی A3 چاپ می‌شد،
/// در جدول متریال می‌نشست، و مهر و امضا می‌خورد — بی‌آنکه هیچ اخطاری بیاید.
/// <para>
/// و حلقه اتفاق نادری نیست: هر دو ابزار ترسیم عمداً می‌سازندش. توضیح خودِ کد در
/// <c>MainWindow.Precise</c> می‌گوید «تا حلقه بسته شود».
/// </para>
/// <para>
/// راه‌حل، جلوگیری نیست بلکه تشخیص است: لوله‌ی حلقه‌بند <b>بی‌سایز</b> می‌ماند
/// (خط‌چین خاکستری، همان رفتار شاخه‌ی جدا افتاده) و شمارشش در
/// <see cref="SizingResult.CyclePipeCount"/> می‌آید تا نوار وضعیت اخطار بدهد.
/// </para>
/// </remarks>
public class CycleDetectionTests
{
    /// <summary>لوله‌کشی دور یک راهرو — همان مثالی که اشکال را نشان داد.</summary>
    private static (GasNetwork Net, Pipe Closing) BuildRing()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 200, 0), Kind = NodeKind.Meter });

        var a = net.AddNode(new Node { Position = new Point3(0, 200, 400) });
        var b = net.AddNode(new Node { Position = new Point3(500, 200, 400) });
        var d = net.AddNode(new Node { Position = new Point3(500, 200, 0) });

        var burner = net.AddNode(new Node
        { Position = new Point3(0, 400, 400), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });
        var heater = net.AddNode(new Node
        { Position = new Point3(500, 400, 400), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("WWH") });
        var stove = net.AddNode(new Node
        { Position = new Point3(500, 400, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC") });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, a);
        net.AddPipe(a, b);
        net.AddPipe(b, d);
        var closing = net.AddPipe(d, meter);      // ← حلقه بسته می‌شود
        net.AddPipe(a, burner);
        net.AddPipe(b, heater);
        net.AddPipe(d, stove);

        return (net, closing);
    }

    [Fact]
    public void Ring_IsDetected()
    {
        var (net, closing) = BuildRing();

        var cycles = net.PipesFormingCycles();

        Assert.True(net.HasCycle);
        Assert.Single(cycles);
        Assert.Equal(closing.Id, cycles[0].Id);
    }

    /// <summary>هسته‌ی ماجرا: لوله‌ی حلقه‌بند دیگر ½ اینچ نمی‌گیرد.</summary>
    [Fact]
    public void PipeThatClosesTheRing_IsLeftUnsized()
    {
        var (net, closing) = BuildRing();

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(0, closing.CumulativeDemand);
        Assert.Null(closing.ComputedSize);
        Assert.Equal(1, result.CyclePipeCount);
    }

    /// <summary>بقیه‌ی شبکه باید مثل قبل سایز بگیرد؛ اخطار نباید نقشه را از کار بیندازد.</summary>
    [Fact]
    public void RestOfTheNetwork_IsStillSized()
    {
        var (net, closing) = BuildRing();

        TestData.Engine.SizeNetwork(net);

        foreach (var pipe in net.Pipes)
        {
            if (pipe.Id == closing.Id) continue;
            Assert.NotNull(pipe.ComputedSize);
        }
    }

    /// <summary>شبکه‌ی درختی سالم نباید اشتباهاً حلقه‌دار تشخیص داده شود.</summary>
    [Fact]
    public void HealthyTree_HasNoCycle()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var tee = net.AddNode(new Node { Position = new Point3(0, 150, 500) });
        var c1 = net.AddNode(new Node
        { Position = new Point3(600, 150, 500), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC") });
        var c2 = net.AddNode(new Node
        { Position = new Point3(0, 300, 500), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, tee);
        net.AddPipe(tee, c1);
        net.AddPipe(tee, c2);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.False(net.HasCycle);
        Assert.Equal(0, result.CyclePipeCount);
        Assert.All(net.Pipes, p => Assert.NotNull(p.ComputedSize));
    }

    /// <summary>لوله‌ای که دو سرش یک گره است، حلقه‌ی درجه‌یک است و باید گرفته شود.</summary>
    [Fact]
    public void SelfLoop_CountsAsCycle()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var cons = net.AddNode(new Node
        { Position = new Point3(0, 300, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, cons);
        var self = net.AddPipe(cons, cons);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(1, result.CyclePipeCount);
        Assert.Null(self.ComputedSize);
    }

    /// <summary>دو لوله‌ی موازی بین یک جفت گره هم حلقه‌اند.</summary>
    [Fact]
    public void ParallelDuplicatePipe_CountsAsCycle()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var cons = net.AddNode(new Node
        { Position = new Point3(0, 300, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });

        net.AddPipe(inlet, meter);
        net.AddPipe(meter, cons);
        var duplicate = net.AddPipe(meter, cons);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(1, result.CyclePipeCount);
        Assert.Null(duplicate.ComputedSize);
    }

    /// <summary>
    /// شبکه‌ی حلقه‌دارِ جدا افتاده هم‌زمان هر دو اخطار را می‌گیرد، بدون تداخل.
    /// </summary>
    [Fact]
    public void CycleAndDisconnectedBranch_AreBothReported()
    {
        var (net, closing) = BuildRing();

        var lone1 = net.AddNode(new Node { Position = new Point3(9000, 9000, 0) });
        var lone2 = net.AddNode(new Node
        { Position = new Point3(9000, 9200, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });
        var lonePipe = net.AddPipe(lone1, lone2);

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(1, result.CyclePipeCount);
        Assert.Equal(2, net.NodesDisconnectedFromInlet().Count);
        Assert.Null(closing.ComputedSize);
        Assert.Null(lonePipe.ComputedSize);
    }

    // ==================== حلقه‌ی دور ساختمان ====================

    /// <summary>
    /// حلقه‌ای که گره‌های میانی‌اش مصرف‌کننده ندارند — لوله‌کشی دور یک ساختمان.
    /// </summary>
    /// <remarks>
    /// <see cref="BuildRing"/> روی <b>هر</b> گره‌ی حلقه یک مصرف‌کننده آویزان دارد،
    /// و همان تصادف دو اشکال را می‌پوشاند: هیچ گرهی در درخت پوشا بن‌بست نمی‌شود،
    /// و طول میان‌بر آن‌قدر به طول مسیر واقعی نزدیک است که هر دو یک ستون جدول
    /// می‌دهند. این فیکسچر عمداً هیچ‌کدام را ندارد.
    /// </remarks>
    private static (GasNetwork Net, Pipe ShortLeg, Pipe LongLegA, Pipe LongLegB, Pipe Riser)
        BuildRingAroundBuilding()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = new Point3(0, 0, 0), Kind = NodeKind.ServiceInlet, Tag = "R" });

        // سه گوشه‌ی حلقه، هیچ‌کدام بدون مصرف‌کننده
        var a = net.AddNode(new Node { Position = new Point3(1000, 0, 0) });
        var b = net.AddNode(new Node { Position = new Point3(1000, 1000, 0) });
        var c = net.AddNode(new Node { Position = new Point3(0, 1000, 0) });

        var meter = net.AddNode(new Node
        { Position = new Point3(0, 1000, 50), Kind = NodeKind.Meter });
        var burner = net.AddNode(new Node
        {
            Position = new Point3(0, 1000, 100),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });

        // راه دور اول کشیده می‌شود، پس union-find میان‌بر را حلقه‌بند می‌شمارد.
        var longA = net.AddPipe(inlet, a);
        var longB = net.AddPipe(a, b);
        net.AddPipe(b, c);
        var shortLeg = net.AddPipe(c, inlet);

        net.AddPipe(c, meter);
        var riser = net.AddPipe(meter, burner);

        return (net, shortLeg, longA, longB, riser);
    }

    /// <summary>
    /// <c>L</c> نباید از میان‌بر حلقه حساب شود.
    /// </summary>
    /// <remarks>
    /// <c>LongestRunCm</c> گراف کامل را می‌پیمود در حالی که پیمایش بار لوله‌های
    /// حلقه‌بند را کنار می‌گذارد. نتیجه: <c>L</c> از مسیری حساب می‌شد که بار هرگز
    /// از آن رد نمی‌شود، ردیف کوتاه‌تری از جدول انتخاب می‌شد، ظرفیت‌های آن ردیف
    /// بزرگ‌ترند و <b>کل نقشه یک سایز کوچک‌تر</b> چاپ می‌شد.
    /// </remarks>
    [Fact]
    public void LongestRun_IgnoresTheCycleShortcut()
    {
        var (net, _, _, _, _) = BuildRingAroundBuilding();

        // میان‌بر: R→c→کنتور→مشعل = ۱۰۰۰ + ۵۰ + ۵۰ = ۱۱۰۰ سانتی‌متر
        // درخت بار: R→a→b→c→کنتور→مشعل = ۳۰۰۰ + ۵۰ + ۵۰ = ۳۱۰۰ سانتی‌متر
        Assert.Equal(3100, net.LongestRunCm(), precision: 6);
    }

    /// <summary>همان اشتباه، این‌بار از دید سایزی که روی برگه چاپ می‌شود.</summary>
    [Fact]
    public void CycleShortcut_DoesNotShrinkTheWholeDrawing()
    {
        var (net, _, _, _, riser) = BuildRingAroundBuilding();

        var result = TestData.Engine.SizeNetwork(net);

        Assert.Equal(31, result.LongestRunM, precision: 6);
        Assert.Equal(35, result.TableRowM);

        // بار ۶ مترمکعب بر ساعت در ردیف ۳۵ متر به ۱¼ اینچ می‌رسد، نه ۱ اینچ.
        Assert.Equal("1 1/4\"", riser.EffectiveSize?.Key);
    }

    /// <summary>
    /// همان حلقه، ولی میان‌بر <b>اول</b> کشیده شده — پس union-find یکی از اضلاع
    /// راه دور را حلقه‌بند می‌شمارد و بقیه‌ی آن راه در درخت پوشا بن‌بست می‌شود.
    /// </summary>
    /// <remarks>
    /// ترتیب ترسیم تعیین می‌کند کدام ضلع از پیمایش کنار گذاشته شود، و همین باعث
    /// می‌شود دو نقشه‌ی <b>فیزیکاً یکسان</b> رفتار متفاوتی نشان بدهند. هر دو
    /// ترتیب تست می‌شوند تا رفعِ اشکال به یکی از آن‌ها وابسته نماند.
    /// </remarks>
    private static (GasNetwork Net, Pipe DeadEndA, Pipe DeadEndB) BuildRingDrawnShortcutFirst()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = new Point3(0, 0, 0), Kind = NodeKind.ServiceInlet, Tag = "R" });
        var a = net.AddNode(new Node { Position = new Point3(1000, 0, 0) });
        var b = net.AddNode(new Node { Position = new Point3(1000, 1000, 0) });
        var c = net.AddNode(new Node { Position = new Point3(0, 1000, 0) });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 1000, 50), Kind = NodeKind.Meter });
        var burner = net.AddNode(new Node
        {
            Position = new Point3(0, 1000, 100),
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("B")
        });

        net.AddPipe(inlet, c);               // میان‌بر، اول کشیده می‌شود
        var deadEndA = net.AddPipe(inlet, a);
        var deadEndB = net.AddPipe(a, b);
        net.AddPipe(b, c);                   // ← این یکی حلقه را می‌بندد
        net.AddPipe(c, meter);
        net.AddPipe(meter, burner);

        return (net, deadEndA, deadEndB);
    }

    /// <summary>
    /// لوله‌ی روی حلقه که در درخت پوشا بن‌بست شده، نباید ½ اینچ بگیرد.
    /// </summary>
    /// <remarks>
    /// union-find فقط لوله‌ی <b>بستن</b> حلقه را علامت می‌زند. بقیه‌ی لوله‌های حلقه
    /// وارد درخت پوشا می‌شوند و اگر مصرف‌کننده‌ای زیرشان نباشد <c>Q = ۰</c> می‌مانند —
    /// همان ½ اینچِ دروغین، فقط این‌بار بدون خط‌چین خاکستری و بدون هیچ نشانه‌ای.
    /// این دو لوله فیزیکاً گاز همان مشعل را می‌برند.
    /// </remarks>
    [Fact]
    public void LoopPipeLeftWithoutLoad_IsUnsizedNotHalfInch()
    {
        var (net, deadEndA, deadEndB) = BuildRingDrawnShortcutFirst();

        TestData.Engine.SizeNetwork(net);

        // بار از میان‌بر می‌رود، پس این دو در درخت پوشا بن‌بست‌اند.
        Assert.Equal(0, deadEndA.CumulativeDemand);
        Assert.Equal(0, deadEndB.CumulativeDemand);

        // پیش از رفع، هر دو «1/2"» مشکی چاپ می‌شدند.
        Assert.Null(deadEndA.ComputedSize);
        Assert.Null(deadEndB.ComputedSize);
    }

    /// <summary>در این ترتیب هم شمارش اخطار با خط‌چین‌های روی صفحه یکی است.</summary>
    [Fact]
    public void CycleWarning_CountsDeadEndLoopPipesToo()
    {
        var (net, _, _) = BuildRingDrawnShortcutFirst();

        var result = TestData.Engine.SizeNetwork(net);

        // لوله‌ی بستن + دو لوله‌ی بن‌بستِ روی حلقه
        Assert.Equal(3, result.CyclePipeCount);
        Assert.Equal(net.Pipes.Count(p => p.EffectiveSize is null), result.CyclePipeCount);
    }

    /// <summary>شمارش اخطار باید با تعداد خط‌چین‌های خاکستری روی صفحه یکی باشد.</summary>
    [Fact]
    public void CycleWarning_CountsEveryPipeItLeftUnsized()
    {
        var (net, _, _, _, _) = BuildRingAroundBuilding();

        var result = TestData.Engine.SizeNetwork(net);

        int greyOnScreen = net.Pipes.Count(p => p.EffectiveSize is null);
        Assert.Equal(greyOnScreen, result.CyclePipeCount);
    }

    /// <summary>
    /// <see cref="GasNetwork.PipesOnCycles"/> کل حلقه را برمی‌گرداند، نه فقط لوله‌ی بستن.
    /// </summary>
    [Fact]
    public void PipesOnCycles_ReturnsTheWholeRing_NotJustTheClosingPipe()
    {
        var (net, _, _, _, riser) = BuildRingAroundBuilding();

        var onCycle = net.PipesOnCycles();

        // چهار ضلع حلقه، و نه لوله‌های آویزان از آن.
        Assert.Equal(4, onCycle.Count);
        Assert.DoesNotContain(onCycle, p => p.Id == riser.Id);
    }

    /// <summary>روی شبکه‌ی سالم هیچ لوله‌ای «روی حلقه» نیست.</summary>
    [Fact]
    public void PipesOnCycles_IsEmpty_ForAHealthyTree()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var tee = net.AddNode(new Node { Position = new Point3(0, 150, 0) });
        var c1 = net.AddNode(new Node
        { Position = new Point3(600, 150, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC") });
        var c2 = net.AddNode(new Node
        { Position = new Point3(0, 300, 0), Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B") });

        net.AddPipe(inlet, tee);
        net.AddPipe(tee, c1);
        net.AddPipe(tee, c2);

        Assert.Empty(net.PipesOnCycles());
    }
}
