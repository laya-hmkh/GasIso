using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// برچسب استاندارد گره‌ها — همان حرفی که روی نقشه کنارشان نوشته می‌شود.
/// </summary>
/// <remarks>
/// <b>چرا مرجع واحد لازم بود:</b> این حرف‌ها از سه جای مستقل ساخته می‌شدند
/// (فرمان تغییر نوع گره، ابزار لوله، پنل ترسیم دقیق) و در دو جا کشیده
/// می‌شوند (بوم صفحه و برگه‌ی A3). شیر اصلاً برچسبی نداشت و کنتور فقط از یک
/// مسیر برچسب می‌گرفت.
/// </remarks>
public class NodeTagTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-nodetag-{Guid.NewGuid():N}");

    public NodeTagTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    // ==================== برچسب پیش‌فرض ====================

    [Theory]
    [InlineData(NodeKind.ServiceInlet, "R")]
    [InlineData(NodeKind.Meter, "M")]
    [InlineData(NodeKind.Valve, "V")]
    public void EachMarkedKind_HasItsStandardLetter(NodeKind kind, string expected)
    {
        Assert.Equal(expected, NodeTags.DefaultFor(kind));
    }

    [Theory]
    [InlineData(NodeKind.Junction)]
    [InlineData(NodeKind.Regulator)]
    public void PlainKinds_HaveNoLetter(NodeKind kind)
    {
        Assert.Null(NodeTags.DefaultFor(kind));
    }

    /// <summary>
    /// برچسب مصرف‌کننده همان کد استاندارد اوست.
    /// </summary>
    /// <remarks>
    /// جدول مصرف‌کننده‌های کادر عنوان با همین کد به نقشه وصل می‌شود؛ اگر
    /// حرف دیگری بنشیند، خواننده‌ی برگه نمی‌تواند ردیف جدول را روی نقشه پیدا کند.
    /// </remarks>
    [Fact]
    public void Consumer_IsLabelledWithItsCatalogueCode()
    {
        var consumer = TestData.Consumer("GC");

        Assert.Equal("GC", NodeTags.DefaultFor(NodeKind.Consumer, consumer));
        Assert.Null(NodeTags.DefaultFor(NodeKind.Consumer));
    }

    /// <summary>هیچ دو نوعی نباید حرف یکسان بگیرند.</summary>
    [Fact]
    public void Letters_AreDistinct()
    {
        var letters = Enum.GetValues<NodeKind>()
            .Select(k => NodeTags.DefaultFor(k))
            .Where(t => t is not null)
            .ToList();

        Assert.Equal(letters.Count, letters.Distinct().Count());
    }

    // ==================== برچسب مؤثر ====================

    [Fact]
    public void NodeWithoutATag_FallsBackToItsKindLetter()
    {
        Assert.Equal("V", NodeTags.Effective(new Node { Kind = NodeKind.Valve }));
        Assert.Equal("M", NodeTags.Effective(new Node { Kind = NodeKind.Meter }));
        Assert.Null(NodeTags.Effective(new Node { Kind = NodeKind.Junction }));
    }

    /// <summary>انتخاب کاربر بر پیش‌فرض مقدم است.</summary>
    [Fact]
    public void ExplicitTag_Wins()
    {
        var node = new Node { Kind = NodeKind.Valve, Tag = "V-12" };

        Assert.Equal("V-12", NodeTags.Effective(node));
    }

    /// <summary>
    /// نقشه‌ی ساخته‌شده پیش از برچسب‌دار شدن شیر باید همان <c>V</c> را بگیرد.
    /// </summary>
    /// <remarks>
    /// بدون این بازگشت، شیرهای نقشه‌های قدیمی علامت پاپیون می‌گرفتند ولی بدون
    /// حرف — یعنی همان نقشه روی دو نگارش برنامه دو جور چاپ می‌شد.
    /// </remarks>
    [Fact]
    public void ValveFromAnOlderFile_StillShowsItsLetter()
    {
        string json = """
        {
          "formatVersion": 1,
          "nodes": [
            { "id": "33333333-3333-3333-3333-333333333333",
              "x": 0, "y": 0, "z": 0, "kind": "Valve" }
          ],
          "pipes": [], "planElements": [], "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "old-valve.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);
        var valve = Assert.Single(back.Network.Nodes);

        Assert.Null(valve.Tag);                       // فایل دست‌نخورده می‌ماند
        Assert.Equal("V", NodeTags.Effective(valve)); // ولی روی نقشه دیده می‌شود
    }

    /// <summary>
    /// بازگشت به پیش‌فرض نباید چیزی در فایل بنویسد.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ی <c>PlanElement.ColorHex</c>: «پیش‌فرض نوع» یک وضعیت واقعی
    /// است، پس نباید هنگام ذخیره به مقدار صریح تبدیل شود — وگرنه اگر روزی حرفِ
    /// استاندارد عوض شود، نقشه‌های قدیمی روی حرف قدیمی جا می‌مانند.
    /// </remarks>
    [Fact]
    public void EffectiveTag_IsNotBakedIntoTheFile()
    {
        var network = new GasNetwork();
        network.AddNode(new Node { Kind = NodeKind.Valve, Position = Point3.Origin });

        var path = Path.Combine(_dir, "valve.giso");
        GisoFile.Save(path, new GisoDocument { Network = network });

        Assert.DoesNotContain("\"tag\"", File.ReadAllText(path));

        var back = GisoFile.Load(path, TestData.Table.Sizes);
        Assert.Null(Assert.Single(back.Network.Nodes).Tag);
    }

    // ==================== سازگاری با شمارش اتصالات ====================

    /// <summary>
    /// برچسب‌دار شدن شیر نباید برآورد اتصالات را عوض کند.
    /// </summary>
    /// <remarks>
    /// برچسب فقط نوشته‌ی روی نقشه است؛ شمارش شیر از <c>NodeKind</c> می‌آید.
    /// این تست مرز آن دو را قفل می‌کند.
    /// </remarks>
    [Fact]
    public void Labelling_DoesNotAffectFittingCounts()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });
        var valve = network.AddNode(new Node
        { Kind = NodeKind.Valve, Position = new Point3(100, 0, 0) });
        network.AddPipe(inlet, valve);

        int before = FittingEstimator.Estimate(network)[FittingKind.Valve];
        valve.Tag = NodeTags.Valve;
        int after = FittingEstimator.Estimate(network)[FittingKind.Valve];

        Assert.Equal(before, after);
        Assert.Equal(1, after);
    }
}
