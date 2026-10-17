using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// «مسیر لوله» روی پلان — نوع تازه‌ی خط که کاربر روی تصویر پلان روگرفت می‌کند.
/// </summary>
/// <remarks>
/// این خط <b>سند محاسباتی نیست</b>: متراژ و سایزبندی همچنان فقط از شبکه‌ی
/// ایزومتریک می‌آید. تست‌های اینجا همین مرز را هم قفل می‌کنند، چون اگر روزی
/// طول این خطوط وارد متراژ شود، دو منبع حقیقت برای یک عدد ساخته می‌شود.
/// </remarks>
public class PipeRouteTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-piperoute-{Guid.NewGuid():N}");

    public PipeRouteTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    // ==================== خود نوع ====================

    [Fact]
    public void PipeRoute_HasAPersianName()
    {
        Assert.Equal("مسیر لوله", PlanElement.PersianName(PlanElementKind.PipeRoute));
    }

    /// <summary>
    /// عضو تازه باید در <b>انتهای</b> enum باشد.
    /// </summary>
    /// <remarks>
    /// فایل نقشه enum را با نام ذخیره می‌کند، پس ترتیب برای خواندن مهم نیست؛
    /// ولی افزودن به وسط، هر جایی را که روزی به عدد تکیه کند بی‌صدا می‌شکند.
    /// </remarks>
    [Fact]
    public void PipeRoute_IsTheLastMemberOfTheEnum()
    {
        var kinds = Enum.GetValues<PlanElementKind>();

        Assert.Equal(PlanElementKind.PipeRoute, kinds[^1]);
        Assert.Equal(0, (int)PlanElementKind.Wall);
    }

    // ==================== رنگ ====================

    [Fact]
    public void PipeRoute_HasItsOwnDefaultColor()
    {
        var others = new[]
        {
            PlanPalette.DefaultFor(PlanElementKind.Wall),
            PlanPalette.DefaultFor(PlanElementKind.Door),
            PlanPalette.DefaultFor(PlanElementKind.Window)
        };

        Assert.DoesNotContain(PlanPalette.DefaultFor(PlanElementKind.PipeRoute), others);
    }

    /// <summary>
    /// رنگ پیش‌فرض مسیر لوله هم مثل رنگ‌های پالت باید روی کاغذ سفید خوانا باشد.
    /// </summary>
    [Fact]
    public void PipeRouteDefaultColor_IsDarkEnoughForWhitePaper()
    {
        string hex = PlanPalette.DefaultFor(PlanElementKind.PipeRoute);

        int r = Convert.ToInt32(hex[1..3], 16);
        int g = Convert.ToInt32(hex[3..5], 16);
        int b = Convert.ToInt32(hex[5..7], 16);
        double luma = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;

        Assert.True(luma < 0.6, $"رنگ مسیر لوله ({hex}) با روشنایی {luma:0.00} روشن است.");
    }

    /// <summary>
    /// رنگ مسیر لوله نباید با هیچ‌کدام از نُه رنگ استاندارد سایز لوله یکی باشد.
    /// </summary>
    /// <remarks>
    /// روی همان برگه، کد رنگ سایز لوله معنای دقیق دارد. اگر خطِ «مسیر» دقیقاً
    /// رنگ یک سایز را بگیرد، خواننده‌ی نقشه آن را سایز می‌خواند — همان دسته
    /// خطایی که کد رنگ قرار بود از آن جلوگیری کند.
    /// </remarks>
    [Fact]
    public void PipeRouteColor_ClashesWithNoPipeSizeColor()
    {
        var sizeColors = TestData.Table.Sizes
            .Select(s => s.ColorHex.ToUpperInvariant())
            .ToHashSet();

        Assert.DoesNotContain(
            PlanPalette.DefaultFor(PlanElementKind.PipeRoute).ToUpperInvariant(), sizeColors);
    }

    [Fact]
    public void PipeRoute_AcceptsAPaletteColorLikeAnyOtherLine()
    {
        var element = new PlanElement { Kind = PlanElementKind.PipeRoute };
        Assert.Equal(PlanPalette.DefaultFor(PlanElementKind.PipeRoute),
                     PlanPalette.EffectiveColor(element));

        element.ColorHex = "#1E8449";
        Assert.Equal("#1E8449", PlanPalette.EffectiveColor(element));
    }

    // ==================== ماندگاری ====================

    /// <summary>مسیر لوله باید با <b>نام</b> ذخیره شود، نه عدد.</summary>
    [Fact]
    public void PipeRoute_IsPersistedByName()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = new Point2(0, 0),
            End = new Point2(250, 0)
        });

        var path = Path.Combine(_dir, "route.giso");
        GisoFile.Save(path, new GisoDocument { Plan = plan });

        Assert.Contains("\"kind\": \"PipeRoute\"", File.ReadAllText(path));
    }

    [Fact]
    public void PipeRoute_SurvivesASaveAndLoadRoundTrip()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.Wall,
            Start = Point2.Zero, End = new Point2(400, 0)
        });
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = new Point2(20, 20), End = new Point2(380, 20),
            ColorHex = "#B03A2E"
        });

        var path = Path.Combine(_dir, "mixed.giso");
        GisoFile.Save(path, new GisoDocument { Plan = plan });
        var back = GisoFile.Load(path, TestData.Table.Sizes);

        var route = Assert.Single(
            back.Plan.Elements, e => e.Kind == PlanElementKind.PipeRoute);

        Assert.Equal(new Point2(20, 20), route.Start);
        Assert.Equal(new Point2(380, 20), route.End);
        Assert.Equal("#B03A2E", route.ColorHex);
        Assert.Equal(360, route.LengthCm, 3);
    }

    /// <summary>نقشه‌های پیش از این قابلیت باید بدون تغییر رفتار باز شوند.</summary>
    [Fact]
    public void FileFromBeforePipeRoutes_StillLoads()
    {
        string json = """
        {
          "formatVersion": 1,
          "nodes": [], "pipes": [],
          "planElements": [
            { "id": "22222222-2222-2222-2222-222222222222",
              "kind": "Wall", "x1": 0, "y1": 0, "x2": 500, "y2": 0 }
          ],
          "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "legacy.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        var element = Assert.Single(back.Plan.Elements);
        Assert.Equal(PlanElementKind.Wall, element.Kind);
        Assert.DoesNotContain(back.Plan.Elements, e => e.Kind == PlanElementKind.PipeRoute);
    }

    // ==================== مرز با محاسبات ====================

    /// <summary>
    /// مسیر لوله‌ی پلان نباید هیچ اثری روی متراژ یا سایزبندی داشته باشد.
    /// </summary>
    /// <remarks>
    /// نگهبان صریح: متراژ فیلد ۳ کادر عنوان و سایز هر لوله فقط از
    /// <c>GasNetwork</c> می‌آید. اگر روزی کسی طول خطوط پلان را هم جمع بزند،
    /// همین تست می‌افتد.
    /// </remarks>
    [Fact]
    public void PipeRouteOnThePlan_ChangesNoLengthOrSizing()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin, Tag = "R" });
        var meter = network.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(300, 0, 0) });
        var burner = network.AddNode(new Node
        {
            Kind = NodeKind.Consumer,
            Position = new Point3(300, 0, 200),
            Consumer = TestData.Consumer("B")
        });
        network.AddPipe(inlet, meter);
        network.AddPipe(meter, burner);

        var before = TestData.Engine.SizeNetwork(network);
        var summaryBefore = DrawingSummary.Build(network);

        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = Point2.Zero, End = new Point2(9999, 0)
        });

        var after = TestData.Engine.SizeNetwork(network);
        var summaryAfter = DrawingSummary.Build(network);

        Assert.Equal(before.LongestRunM, after.LongestRunM);
        Assert.Equal(summaryBefore.TotalLengthM, summaryAfter.TotalLengthM);
        Assert.Equal(5.0, summaryAfter.TotalLengthM, 3);
    }
}
