using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>پلان دست‌کشیده — برای نقشه‌های قدیمی که تصویر پلان ندارند.</summary>
public class BuildingPlanTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-plan-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    /// <summary>یک اتاق مستطیلی ۵۰۰×۴۰۰ با یک در و یک پنجره و یک متن.</summary>
    private static BuildingPlan BuildRoom()
    {
        var plan = new BuildingPlan();
        Point2[] corners =
        [
            new(0, 0), new(500, 0), new(500, 400), new(0, 400)
        ];

        for (int i = 0; i < corners.Length; i++)
            plan.Add(new PlanElement
            {
                Kind = PlanElementKind.Wall,
                Start = corners[i],
                End = corners[(i + 1) % corners.Length]
            });

        plan.Add(new PlanElement
        { Kind = PlanElementKind.Door, Start = new Point2(100, 0), End = new Point2(190, 0) });
        plan.Add(new PlanElement
        { Kind = PlanElementKind.Window, Start = new Point2(500, 120), End = new Point2(500, 260) });
        plan.Add(new PlanLabel { Position = new Point2(250, 200), Text = "آشپزخانه" });

        return plan;
    }

    [Fact]
    public void NewPlan_IsEmpty()
    {
        Assert.True(new BuildingPlan().IsEmpty);
        Assert.False(BuildRoom().IsEmpty);
    }

    [Fact]
    public void Bounds_CoverEveryElementAndLabel()
    {
        Assert.True(BuildRoom().TryGetBounds(out var min, out var max));

        Assert.Equal(0, min.X, 6);
        Assert.Equal(0, min.Y, 6);
        Assert.Equal(500, max.X, 6);
        Assert.Equal(400, max.Y, 6);
    }

    [Fact]
    public void Bounds_OfEmptyPlan_ReportFailure() =>
        Assert.False(new BuildingPlan().TryGetBounds(out _, out _));

    [Fact]
    public void ElementLength_IsEuclidean()
    {
        var wall = new PlanElement { Start = new Point2(0, 0), End = new Point2(300, 400) };
        Assert.Equal(500, wall.LengthCm, 6);
    }

    // ==================== فرمان‌ها ====================

    [Fact]
    public void AddElement_IsUndoable()
    {
        var plan = new BuildingPlan();
        var history = new UndoRedoStack();
        var wall = new PlanElement { Start = Point2.Zero, End = new Point2(100, 0) };

        history.Do(new AddPlanElementCommand(plan, wall));
        Assert.Single(plan.Elements);

        history.Undo();
        Assert.True(plan.IsEmpty);

        history.Redo();
        Assert.Single(plan.Elements);
    }

    [Fact]
    public void DeleteElement_RestoresSameInstanceOnUndo()
    {
        var plan = BuildRoom();
        var history = new UndoRedoStack();
        var target = plan.Elements[0];

        history.Do(new DeletePlanElementCommand(plan, target));
        Assert.DoesNotContain(target, plan.Elements);

        history.Undo();
        Assert.Contains(target, plan.Elements);
    }

    [Fact]
    public void LabelCommands_AreUndoable()
    {
        var plan = new BuildingPlan();
        var history = new UndoRedoStack();
        var label = new PlanLabel { Position = Point2.Zero, Text = "پذیرایی" };

        history.Do(new AddPlanLabelCommand(plan, label));
        Assert.Single(plan.Labels);

        history.Do(new DeletePlanLabelCommand(plan, label));
        Assert.Empty(plan.Labels);

        history.Undo();
        Assert.Equal("پذیرایی", plan.Labels[0].Text);
    }

    // ==================== ذخیره‌سازی ====================

    private GisoDocument DocumentWithPlan()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC"),
            Position = Point3.Origin.Translate(IsoDirection.XPlus, 200)
        });
        net.AddPipe(inlet, stove);

        return new GisoDocument { Network = net, Plan = BuildRoom() };
    }

    [Fact]
    public void Plan_SurvivesRoundTrip()
    {
        var original = DocumentWithPlan();
        GisoFile.Save(_path, original);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.Equal(original.Plan.Elements.Count, loaded.Plan.Elements.Count);
        Assert.Equal(original.Plan.Labels.Count, loaded.Plan.Labels.Count);

        foreach (var element in original.Plan.Elements)
        {
            var match = loaded.Plan.Elements.Single(e => e.Id == element.Id);
            Assert.Equal(element.Kind, match.Kind);
            Assert.Equal(element.Start, match.Start);
            Assert.Equal(element.End, match.End);
        }

        var label = loaded.Plan.Labels.Single();
        Assert.Equal("آشپزخانه", label.Text);
        Assert.Equal(new Point2(250, 200), label.Position);
    }

    [Fact]
    public void PlanElementKinds_ArePersistedByName()
    {
        GisoFile.Save(_path, DocumentWithPlan());
        var json = File.ReadAllText(_path);

        Assert.Contains("\"Door\"", json);
        Assert.Contains("\"Window\"", json);
    }

    [Fact]
    public void DrawingWithoutPlan_LoadsWithEmptyPlan()
    {
        var doc = DocumentWithPlan();
        doc.Plan.Clear();

        GisoFile.Save(_path, doc);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.True(loaded.Plan.IsEmpty);
    }

    [Fact]
    public void OlderFileWithoutPlanSection_StillLoads()
    {
        // فایل‌های ساخته‌شده پیش از افزوده شدن پلان نباید از کار بیفتند.
        File.WriteAllText(_path, """{"formatVersion": 1, "nodes": [], "pipes": []}""");
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.True(loaded.Plan.IsEmpty);
        Assert.Empty(loaded.Network.Nodes);
    }
}
