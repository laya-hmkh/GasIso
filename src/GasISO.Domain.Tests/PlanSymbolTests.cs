using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// نمادهای علمک، کنتور و شیر روی پلان — گزارش کارفرما.
/// </summary>
/// <remarks>
/// پیش‌تر تنها راه نشان دادن کنتور روی پلان، تایپ کردن حرف «m» به‌صورت
/// <b>متن</b> بود. حالا نماد واقعی گذاشته می‌شود، از همان مرجعی که نقشه‌ی
/// ایزومتریک از آن تغذیه می‌کند.
/// </remarks>
public class PlanSymbolTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-sym-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    private static PlanSymbol Symbol(PlanSymbolKind kind, double x, double y) =>
        new() { Kind = kind, Position = new Point2(x, y) };

    // ==================== مدل ====================

    [Fact]
    public void EmptyPlan_BecomesNonEmptyWithASymbol()
    {
        var plan = new BuildingPlan();
        Assert.True(plan.IsEmpty);

        plan.Add(Symbol(PlanSymbolKind.Meter, 100, 100));

        Assert.False(plan.IsEmpty);
    }

    /// <summary>
    /// نماد باید در محدوده بیاید، وگرنه هنگام جا دادن پلان در کادر برگه
    /// بیرون می‌افتد.
    /// </summary>
    [Fact]
    public void Bounds_IncludeSymbols()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        { Kind = PlanElementKind.Wall, Start = Point2.Zero, End = new Point2(100, 0) });
        plan.Add(Symbol(PlanSymbolKind.ServiceInlet, -400, 250));

        Assert.True(plan.TryGetBounds(out var min, out var max));
        Assert.Equal(-400, min.X);
        Assert.Equal(250, max.Y);
    }

    [Fact]
    public void Clear_RemovesSymbolsToo()
    {
        var plan = new BuildingPlan();
        plan.Add(Symbol(PlanSymbolKind.Valve, 0, 0));

        plan.Clear();

        Assert.Empty(plan.Symbols);
        Assert.True(plan.IsEmpty);
    }

    /// <summary>نماد از همان مرجع علامت‌های ایزومتریک تغذیه می‌شود.</summary>
    [Theory]
    [InlineData(PlanSymbolKind.ServiceInlet, NodeKind.ServiceInlet)]
    [InlineData(PlanSymbolKind.Meter, NodeKind.Meter)]
    [InlineData(PlanSymbolKind.Valve, NodeKind.Valve)]
    public void SymbolKind_MapsToTheMatchingNodeKind(PlanSymbolKind kind, NodeKind expected) =>
        Assert.Equal(expected, new PlanSymbol { Kind = kind }.ToNodeKind());

    // ==================== زاویه در امتداد مسیر لوله ====================

    /// <summary>نماد باید در امتداد مسیر لوله بنشیند، نه صاف.</summary>
    [Fact]
    public void Angle_FollowsTheNearestPipeRoute()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = new Point2(0, 0),
            End = new Point2(100, 100)          // ۴۵ درجه
        });
        var symbol = plan.Add(Symbol(PlanSymbolKind.Valve, 50, 50));

        Assert.Equal(45, plan.SymbolAngleDegrees(symbol), precision: 3);
    }

    /// <summary>بدون مسیر لوله، نماد صاف کشیده می‌شود — نه اینکه خطا بدهد.</summary>
    [Fact]
    public void Angle_IsZeroWithoutAPipeRoute()
    {
        var plan = new BuildingPlan();
        var symbol = plan.Add(Symbol(PlanSymbolKind.Meter, 50, 50));

        Assert.Equal(0, plan.SymbolAngleDegrees(symbol));
    }

    /// <summary>
    /// دیوار زاویه نمی‌دهد: نماد شیر و کنتور روی <b>لوله</b> می‌نشیند.
    /// </summary>
    [Fact]
    public void Angle_IgnoresWalls()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.Wall,
            Start = new Point2(0, 0),
            End = new Point2(100, 100)
        });
        var symbol = plan.Add(Symbol(PlanSymbolKind.Valve, 50, 50));

        Assert.Equal(0, plan.SymbolAngleDegrees(symbol));
    }

    /// <summary>مسیر لوله‌ی دور، «مسیرِ این نماد» نیست.</summary>
    [Fact]
    public void Angle_IgnoresDistantPipeRoutes()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = new Point2(0, 0),
            End = new Point2(100, 100)
        });
        var far = plan.Add(Symbol(PlanSymbolKind.Valve, 5000, 5000));

        Assert.Equal(0, plan.SymbolAngleDegrees(far));
    }

    /// <summary>نماد هرگز وارونه نمی‌شود — همان قاعده‌ی برچسب لوله.</summary>
    [Fact]
    public void Angle_NeverTurnsUpsideDown()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.PipeRoute,
            Start = new Point2(100, 0),
            End = new Point2(0, 0)              // رو به چپ: ۱۸۰ درجه
        });
        var symbol = plan.Add(Symbol(PlanSymbolKind.Meter, 50, 0));

        double angle = plan.SymbolAngleDegrees(symbol);
        Assert.InRange(angle, -90, 90);
    }

    // ==================== واگرد ====================

    [Fact]
    public void AddAndDelete_AreUndoable()
    {
        var plan = new BuildingPlan();
        var history = new UndoRedoStack();
        var symbol = Symbol(PlanSymbolKind.Meter, 10, 20);

        history.Do(new AddPlanSymbolCommand(plan, symbol));
        Assert.Single(plan.Symbols);

        history.Undo();
        Assert.Empty(plan.Symbols);

        history.Redo();
        Assert.Single(plan.Symbols);

        history.Do(new DeletePlanSymbolCommand(plan, symbol));
        Assert.Empty(plan.Symbols);

        history.Undo();
        Assert.Single(plan.Symbols);
    }

    [Fact]
    public void Move_IsUndoable()
    {
        var plan = new BuildingPlan();
        var history = new UndoRedoStack();
        var symbol = plan.Add(Symbol(PlanSymbolKind.Valve, 0, 0));

        history.Do(new MovePlanSymbolCommand(symbol, Point2.Zero, new Point2(300, 400)));
        Assert.Equal(new Point2(300, 400), symbol.Position);

        history.Undo();
        Assert.Equal(Point2.Zero, symbol.Position);
    }

    // ==================== قالب فایل ====================

    [Fact]
    public void Symbols_SurviveSaveAndLoad()
    {
        var plan = new BuildingPlan();
        plan.Add(Symbol(PlanSymbolKind.ServiceInlet, -250, 700));
        plan.Add(Symbol(PlanSymbolKind.Meter, -100, 700));
        plan.Add(Symbol(PlanSymbolKind.Valve, 300, 120));

        GisoFile.Save(_path, new GisoDocument { Plan = plan });
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes).Plan;

        Assert.Equal(3, loaded.Symbols.Count);
        Assert.Equal(PlanSymbolKind.ServiceInlet, loaded.Symbols[0].Kind);
        Assert.Equal(new Point2(-100, 700), loaded.Symbols[1].Position);
        Assert.Equal(PlanSymbolKind.Valve, loaded.Symbols[2].Kind);
    }

    /// <summary>
    /// نوع نماد با <b>نام</b> ذخیره می‌شود، نه عدد.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ی <c>NodeKind</c>: با عدد، جابه‌جا شدن ترتیب اعضا در آینده
    /// کنتور را بی‌صدا به شیر تبدیل می‌کرد.
    /// </remarks>
    [Fact]
    public void SymbolKind_IsStoredByName()
    {
        var plan = new BuildingPlan();
        plan.Add(Symbol(PlanSymbolKind.Meter, 0, 0));

        GisoFile.Save(_path, new GisoDocument { Plan = plan });

        Assert.Contains("Meter", File.ReadAllText(_path));
    }

    /// <summary>نقشه‌ی قدیمی بدون این کلید، بدون تغییر رفتار باز می‌شود.</summary>
    [Fact]
    public void OlderPlanWithoutSymbols_LoadsEmpty()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        { Kind = PlanElementKind.Wall, Start = Point2.Zero, End = new Point2(100, 0) });

        GisoFile.Save(_path, new GisoDocument { Plan = plan });
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes).Plan;

        Assert.Empty(loaded.Symbols);
        Assert.Single(loaded.Elements);
    }

    /// <summary>
    /// نماد پلان سند محاسباتی نیست — نه متراژ می‌سازد نه سایزبندی.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ای که برای «مسیر لوله» ثبت شد. اگر روزی نماد وارد محاسبه شود،
    /// دو منبع حقیقت برای یک عدد ساخته می‌شود.
    /// </remarks>
    [Fact]
    public void PlanSymbols_ChangeNoLengthOrSizing()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(300, 0, 0) });
        net.AddPipe(inlet, meter);
        net.AddPipe(meter, net.AddNode(new Node
        {
            Kind = NodeKind.Consumer,
            Consumer = TestData.Consumer("GC"),
            Position = new Point3(300, 200, 0)
        }));

        TestData.Engine.SizeNetwork(net);
        var before = DrawingSummary.Build(net);

        var plan = new BuildingPlan();
        plan.Add(Symbol(PlanSymbolKind.Meter, 9999, 9999));
        plan.Add(Symbol(PlanSymbolKind.Valve, -9999, -9999));

        TestData.Engine.SizeNetwork(net);
        var after = DrawingSummary.Build(net);

        Assert.Equal(before.TotalLengthM, after.TotalLengthM);
        Assert.Equal(before.LongestRunM, after.LongestRunM);
    }
}
