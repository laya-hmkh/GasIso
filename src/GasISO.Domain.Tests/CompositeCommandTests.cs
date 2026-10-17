using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// فرمان مرکب — پشتوانه‌ی پاک‌کنِ کشیدنی و «پاک کردن همه».
/// </summary>
/// <remarks>
/// <b>چرا لازم است:</b> این دو عمل ده‌ها حذف پشت سر هم انجام می‌دهند. اگر هر
/// حذف یک گام جدا در پشته بگذارد، برگرداندن یک حرکت ماوس ده‌ها <c>Ctrl+Z</c>
/// می‌خواهد — یعنی عملاً برنگشتنی. همان استدلالی که فرمان جابه‌جایی را به
/// <b>پایان</b> کشیدن برد.
/// </remarks>
public class CompositeCommandTests
{
    [Fact]
    public void EveryStep_RunsOnExecute()
    {
        var log = new List<string>();
        var composite = new CompositeCommand("گروهی",
        [
            new DelegateCommand("۱", () => log.Add("do1"), () => log.Add("undo1")),
            new DelegateCommand("۲", () => log.Add("do2"), () => log.Add("undo2"))
        ]);

        composite.Execute();

        Assert.Equal(["do1", "do2"], log);
    }

    /// <summary>
    /// بازگردانی باید <b>وارونه</b> باشد.
    /// </summary>
    /// <remarks>
    /// برای حذف‌های مستقل فرقی نمی‌کند، ولی تنها ترتیب درست برای فرمان‌های
    /// وابسته همین است و نباید به استقلالِ امروزِ فرمان‌ها تکیه کرد.
    /// </remarks>
    [Fact]
    public void Undo_RunsTheStepsBackwards()
    {
        var log = new List<string>();
        var composite = new CompositeCommand("گروهی",
        [
            new DelegateCommand("۱", () => { }, () => log.Add("undo1")),
            new DelegateCommand("۲", () => { }, () => log.Add("undo2")),
            new DelegateCommand("۳", () => { }, () => log.Add("undo3"))
        ]);

        composite.Undo();

        Assert.Equal(["undo3", "undo2", "undo1"], log);
    }

    [Fact]
    public void EmptyComposite_DoesNothingAndSaysSo()
    {
        var composite = new CompositeCommand("خالی", []);

        Assert.Equal(0, composite.Count);
        composite.Execute();
        composite.Undo();
    }

    /// <summary>پشته باید آن را <b>یک</b> گام ببیند، نه چند تا.</summary>
    [Fact]
    public void History_SeesItAsASingleStep()
    {
        var plan = new BuildingPlan();
        for (int i = 0; i < 12; i++)
            plan.Add(new PlanElement
            {
                Kind = PlanElementKind.Wall,
                Start = new Point2(i * 100, 0),
                End = new Point2(i * 100 + 100, 0)
            });

        var history = new UndoRedoStack();
        var steps = plan.Elements
            .Select(e => (IUndoableCommand)new DeletePlanElementCommand(plan, e))
            .ToList();

        history.Do(new CompositeCommand("پاک کردن همه", steps));

        Assert.True(plan.IsEmpty);
        Assert.Equal(1, history.Depth);

        history.Undo();

        Assert.Equal(12, plan.Elements.Count);
        Assert.Equal(0, history.Depth);
    }

    /// <summary>ازنو هم باید همه را با هم برگرداند.</summary>
    [Fact]
    public void RedoBringsTheWholeGroupBack()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement { Kind = PlanElementKind.Wall });
        plan.Add(new PlanElement { Kind = PlanElementKind.PipeRoute });
        plan.Add(new PlanLabel { Text = "آشپزخانه" });

        var history = new UndoRedoStack();
        var steps = plan.Elements
            .Select(e => (IUndoableCommand)new DeletePlanElementCommand(plan, e))
            .Concat(plan.Labels
                .Select(l => (IUndoableCommand)new DeletePlanLabelCommand(plan, l)))
            .ToList();

        history.Do(new CompositeCommand("پاک کردن", steps));
        Assert.True(plan.IsEmpty);

        history.Undo();
        Assert.Equal(2, plan.Elements.Count);
        Assert.Single(plan.Labels);

        history.Redo();
        Assert.True(plan.IsEmpty);
    }

    /// <summary>
    /// حذف‌شده‌ها باید <b>همان شیء</b> برگردند، نه کپی.
    /// </summary>
    /// <remarks>
    /// ویرایشگر پلان بین کلیک‌ها به شیء <c>PlanElement</c> ارجاع نگه می‌دارد
    /// (ابزار جابه‌جایی و رنگ). کپیِ تازه یعنی همان دسته «گره‌ی روح» که یک‌بار
    /// در ابزار لوله گرفتار شدیم.
    /// </remarks>
    [Fact]
    public void UndoRestoresTheSameInstances()
    {
        var plan = new BuildingPlan();
        var wall = plan.Add(new PlanElement { Kind = PlanElementKind.Wall });
        var route = plan.Add(new PlanElement { Kind = PlanElementKind.PipeRoute });

        var history = new UndoRedoStack();
        history.Do(new CompositeCommand("پاک کردن",
        [
            new DeletePlanElementCommand(plan, wall),
            new DeletePlanElementCommand(plan, route)
        ]));

        history.Undo();

        Assert.Same(wall, plan.Elements.Single(e => e.Kind == PlanElementKind.Wall));
        Assert.Same(route, plan.Elements.Single(e => e.Kind == PlanElementKind.PipeRoute));
    }
}
