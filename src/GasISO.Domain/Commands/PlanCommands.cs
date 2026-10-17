using GasISO.Domain.Geometry;
using GasISO.Domain.Model;

namespace GasISO.Domain.Commands;

/// <summary>افزودن یک دیوار، در یا پنجره به پلان.</summary>
public sealed class AddPlanElementCommand(BuildingPlan plan, PlanElement element)
    : IUndoableCommand
{
    public string Title => $"افزودن {PlanElement.PersianName(element.Kind)}";
    public void Execute() => plan.Add(element);
    public void Undo() => plan.Remove(element);
}

/// <summary>حذف یک جزء پلان.</summary>
public sealed class DeletePlanElementCommand(BuildingPlan plan, PlanElement element)
    : IUndoableCommand
{
    public string Title => $"حذف {PlanElement.PersianName(element.Kind)}";
    public void Execute() => plan.Remove(element);
    public void Undo() => plan.Add(element);
}

/// <summary>افزودن یک متن به پلان.</summary>
public sealed class AddPlanLabelCommand(BuildingPlan plan, PlanLabel label) : IUndoableCommand
{
    public string Title => "افزودن متن";
    public void Execute() => plan.Add(label);
    public void Undo() => plan.Remove(label);
}

/// <summary>حذف یک متن از پلان.</summary>
public sealed class DeletePlanLabelCommand(BuildingPlan plan, PlanLabel label) : IUndoableCommand
{
    public string Title => "حذف متن";
    public void Execute() => plan.Remove(label);
    public void Undo() => plan.Add(label);
}

/// <summary>جابه‌جایی یک جزء پلان — هر دو سر با هم حرکت می‌کنند.</summary>
public sealed class MovePlanElementCommand(
    PlanElement element, Point2 fromStart, Point2 fromEnd, Point2 toStart, Point2 toEnd)
    : IUndoableCommand
{
    public string Title => $"جابه‌جایی {PlanElement.PersianName(element.Kind)}";

    public void Execute()
    {
        element.Start = toStart;
        element.End = toEnd;
    }

    public void Undo()
    {
        element.Start = fromStart;
        element.End = fromEnd;
    }
}

/// <summary>جابه‌جایی یک متن روی پلان.</summary>
public sealed class MovePlanLabelCommand(PlanLabel label, Point2 from, Point2 to)
    : IUndoableCommand
{
    public string Title => "جابه‌جایی متن";
    public void Execute() => label.Position = to;
    public void Undo() => label.Position = from;
}

/// <summary>افزودن یک نماد (علمک، کنتور یا شیر) به پلان.</summary>
public sealed class AddPlanSymbolCommand(BuildingPlan plan, PlanSymbol symbol) : IUndoableCommand
{
    public string Title => $"افزودن {PlanSymbol.PersianName(symbol.Kind)}";
    public void Execute() => plan.Add(symbol);
    public void Undo() => plan.Remove(symbol);
}

/// <summary>حذف یک نماد از پلان.</summary>
public sealed class DeletePlanSymbolCommand(BuildingPlan plan, PlanSymbol symbol)
    : IUndoableCommand
{
    public string Title => $"حذف {PlanSymbol.PersianName(symbol.Kind)}";
    public void Execute() => plan.Remove(symbol);
    public void Undo() => plan.Add(symbol);
}

/// <summary>جابه‌جایی یک نماد روی پلان.</summary>
public sealed class MovePlanSymbolCommand(PlanSymbol symbol, Point2 from, Point2 to)
    : IUndoableCommand
{
    public string Title => $"جابه‌جایی {PlanSymbol.PersianName(symbol.Kind)}";
    public void Execute() => symbol.Position = to;
    public void Undo() => symbol.Position = from;
}

/// <summary>تغییر رنگ یک خط پلان.</summary>
/// <param name="to">رنگ تازه، یا <c>null</c> برای برگشت به پیش‌فرضِ نوع خط.</param>
public sealed class RecolorPlanElementCommand(PlanElement element, string? from, string? to)
    : IUndoableCommand
{
    public string Title => $"رنگ {PlanElement.PersianName(element.Kind)}";
    public void Execute() => element.ColorHex = to;
    public void Undo() => element.ColorHex = from;
}
