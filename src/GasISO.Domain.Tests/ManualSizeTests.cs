using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>سایز دستی لوله و اعتبارسنجی آن.</summary>
public class ManualSizeTests
{
    private static PipeSize Size(string key) =>
        TestData.Table.Sizes.First(s => s.Key == key);

    /// <summary>علمک → کنتور → مشعل شوفاژ (۶٫۰). طول ۵ متر.</summary>
    private static (GasNetwork Net, Pipe Service, Pipe Branch) Build()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 300) });
        var service = net.AddPipe(inlet, meter);

        var boiler = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("B"),
            Position = meter.Position.Translate(IsoDirection.ZPlus, 200)
        });
        var branch = net.AddPipe(meter, boiler);

        TestData.Engine.SizeNetwork(net);
        return (net, service, branch);
    }

    [Fact]
    public void OverrideSize_TakesPrecedenceOverComputed()
    {
        var (_, _, branch) = Build();
        var computed = branch.ComputedSize!.Key;

        branch.OverrideSize = Size("3\"");

        Assert.Equal("3\"", branch.EffectiveSize!.Key);
        // سایز محاسبه‌شده پاک نمی‌شود؛ فقط اولویتش پایین‌تر است.
        Assert.Equal(computed, branch.ComputedSize!.Key);
    }

    [Fact]
    public void ClearingOverride_RestoresComputedSize()
    {
        var (_, _, branch) = Build();
        var computed = branch.ComputedSize!.Key;

        branch.OverrideSize = Size("3\"");
        branch.OverrideSize = null;

        Assert.Equal(computed, branch.EffectiveSize!.Key);
    }

    [Fact]
    public void SetPipeSizeCommand_IsUndoable()
    {
        var (_, _, branch) = Build();
        var history = new UndoRedoStack();

        history.Do(new SetPipeSizeCommand(branch, Size("2\"")));
        Assert.Equal("2\"", branch.EffectiveSize!.Key);

        history.Undo();
        Assert.Null(branch.OverrideSize);

        history.Redo();
        Assert.Equal("2\"", branch.OverrideSize!.Key);
    }

    // ==================== اعتبارسنجی ====================

    [Fact]
    public void Validate_AcceptsAdequateSize()
    {
        var (_, _, branch) = Build();
        Assert.Null(TestData.Engine.Validate(5.0, branch, Size("2\"")));
    }

    [Fact]
    public void Validate_RejectsSizeBelowRequiredCapacity()
    {
        var (_, _, branch) = Build();
        // بار ۶٫۰ در طول ۵ متر: ظرفیت ½ اینچ ۳٫۲ است.
        var problem = TestData.Engine.Validate(5.0, branch, Size("1/2\""));

        Assert.NotNull(problem);
        Assert.Contains("کافی نیست", problem);
    }

    [Fact]
    public void Validate_RejectsServiceLineBelowOneInch()
    {
        var (_, service, _) = Build();
        var problem = TestData.Engine.Validate(5.0, service, Size("3/4\""));

        Assert.NotNull(problem);
        Assert.Contains("علمک", problem);
    }

    [Fact]
    public void Validate_ServiceLineRuleTakesPriorityOverCapacity()
    {
        // ¾ اینچ در طول ۵ متر ظرفیت ۶٫۸ دارد و برای بار ۶٫۰ کافی است،
        // ولی چون مسیر علمک است باید به‌خاطر قید ۱ اینچ رد شود.
        var (_, service, _) = Build();
        Assert.Equal(6.0, service.CumulativeDemand, 6);

        var problem = TestData.Engine.Validate(5.0, service, Size("3/4\""));
        Assert.Contains("علمک", problem);
    }

    [Fact]
    public void Validate_AcceptsOversizedPipe()
    {
        // بزرگ‌تر از نیاز، اشکال نیست.
        var (_, _, branch) = Build();
        Assert.Null(TestData.Engine.Validate(5.0, branch, Size("4\"")));
    }
}
