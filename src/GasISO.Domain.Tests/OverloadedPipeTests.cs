using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Sizing;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// لوله‌ای که بارش از بزرگ‌ترین ستون جدول هم بیشتر است.
/// </summary>
/// <remarks>
/// <b>باگی که این تست‌ها قفلش می‌کنند:</b> پیش‌تر <c>SizeNetwork</c> برای چنین
/// لوله‌ای <c>SizingException</c> پرتاب می‌کرد، حلقه‌ی سایزبندی وسط کار
/// می‌شکست، و صدا‌زننده سایز <b>همه‌ی</b> لوله‌ها را پاک می‌کرد. یعنی یک لوله‌ی
/// پربار، کل نقشه را بی‌رنگ و بی‌عدد می‌کرد و هیچ نشانه‌ای نمی‌ماند که کدام
/// لوله مشکل دارد.
/// <para>
/// رفتار درست همان چیزی است که برای شاخه‌ی جدا افتاده و لوله‌ی حلقه‌بند تثبیت
/// شده: <b>همان یک لوله</b> بی‌سایز می‌ماند، بقیه‌ی نقشه سالم سایز می‌گیرد، و
/// اخطارش در نوار وضعیت می‌آید.
/// </para>
/// </remarks>
public class OverloadedPipeTests
{
    /// <summary>
    /// شبکه‌ای با باری سنگین‌تر از بزرگ‌ترین ستون جدول.
    /// </summary>
    /// <remarks>
    /// بیشترین ظرفیت جدول در کوتاه‌ترین ردیف، ستون ۴ اینچ است (۸۰۱٫۹). با
    /// انبوهی مشعل (هرکدام ۶) از آن رد می‌شویم بی‌آنکه <c>L</c> از جدول بیرون
    /// بزند — وگرنه خرابیِ دیگری سنجیده می‌شد.
    /// </remarks>
    private static (GasNetwork Network, Pipe Trunk, Pipe Branch) BuildOverloaded()
    {
        var network = new GasNetwork();

        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin, Tag = "R" });
        var meter = network.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(100, 0, 0) });
        var manifold = network.AddNode(new Node { Position = new Point3(200, 0, 0) });

        var trunk = network.AddPipe(inlet, meter);
        network.AddPipe(meter, manifold);

        // ۱۴۰ مشعل × ۶ = ۸۴۰ مترمکعب بر ساعت، بالاتر از ۸۰۱٫۹
        for (int i = 0; i < 140; i++)
        {
            var burner = network.AddNode(new Node
            {
                Kind = NodeKind.Consumer,
                Position = new Point3(200, 0, 50 + i),
                Consumer = TestData.Consumer("B")
            });
            network.AddPipe(manifold, burner);
        }

        // یک شاخه‌ی سبک، تا معلوم شود بقیه‌ی نقشه سالم سایز می‌گیرد.
        var light = network.AddNode(new Node
        {
            Kind = NodeKind.Consumer,
            Position = new Point3(300, 0, 0),
            Consumer = TestData.Consumer("GC")
        });
        var branch = network.AddPipe(manifold, light);

        return (network, trunk, branch);
    }

    [Fact]
    public void OverloadedPipe_IsLeftUnsized_NotThrown()
    {
        var (network, trunk, _) = BuildOverloaded();

        var result = TestData.Engine.SizeNetwork(network);

        Assert.True(result.OverloadedPipeCount > 0);
        Assert.Null(trunk.ComputedSize);
    }

    /// <summary>
    /// <b>قلب این رفع اشکال:</b> بقیه‌ی نقشه باید سالم سایز بگیرد.
    /// </summary>
    [Fact]
    public void RestOfTheNetwork_IsStillSized()
    {
        var (network, _, branch) = BuildOverloaded();

        TestData.Engine.SizeNetwork(network);

        Assert.NotNull(branch.ComputedSize);

        // لوله‌های مصرف‌کننده‌های تکی هم باید سایز داشته باشند.
        int sized = network.Pipes.Count(p => p.ComputedSize is not null);
        Assert.True(sized > network.Pipes.Count / 2,
            $"فقط {sized} لوله از {network.Pipes.Count} سایز گرفت.");
    }

    /// <summary>شمارش باید دقیق باشد تا پیام نوار وضعیت دروغ نگوید.</summary>
    [Fact]
    public void OverloadedCount_MatchesTheUnsizedPipes()
    {
        var (network, _, _) = BuildOverloaded();

        var result = TestData.Engine.SizeNetwork(network);

        int unsized = network.Pipes.Count(p => p.ComputedSize is null);
        Assert.Equal(unsized, result.OverloadedPipeCount);
    }

    /// <summary>شبکه‌ی سالم نباید هیچ لوله‌ی پرباری گزارش کند.</summary>
    [Fact]
    public void HealthyNetwork_ReportsNoOverload()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin, Tag = "R" });
        var meter = network.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(200, 0, 0) });
        var burner = network.AddNode(new Node
        {
            Kind = NodeKind.Consumer,
            Position = new Point3(200, 0, 300),
            Consumer = TestData.Consumer("B")
        });
        network.AddPipe(inlet, meter);
        network.AddPipe(meter, burner);

        var result = TestData.Engine.SizeNetwork(network);

        Assert.Equal(0, result.OverloadedPipeCount);
        Assert.All(network.Pipes, p => Assert.NotNull(p.ComputedSize));
    }

    // ==================== TrySelectSize ====================

    [Fact]
    public void TrySelectSize_ReturnsNullInsteadOfThrowing()
    {
        Assert.Null(TestData.Engine.TrySelectSize(lengthM: 2, q: 100_000));
        Assert.NotNull(TestData.Engine.TrySelectSize(lengthM: 2, q: 5));
    }

    /// <summary>نسخه‌ی استثنادار باید دست‌نخورده بماند — جای دیگری به آن تکیه دارد.</summary>
    [Fact]
    public void SelectSize_StillThrowsForCallersThatWantIt()
    {
        Assert.Throws<SizingException>(
            () => TestData.Engine.SelectSize(lengthM: 2, q: 100_000));
    }

    /// <summary>
    /// طولِ بیرون از جدول همچنان استثنا می‌دهد.
    /// </summary>
    /// <remarks>
    /// این خرابی از جنس دیگری است: ردیف از <c>L</c> می‌آید و برای همه‌ی شاخه‌ها
    /// یکی است، پس اگر انتخاب نشود <b>هیچ</b> لوله‌ای قابل سایزبندی نیست و پاک
    /// کردن کل سایزها درست است — برخلاف لوله‌ی پربار که موضعی است.
    /// </remarks>
    [Fact]
    public void LengthBeyondTheTable_StillThrows()
    {
        Assert.Throws<SizingException>(
            () => TestData.Engine.TrySelectSize(lengthM: 5_000, q: 1));
    }
}
