using GasISO.App.Rendering;
using GasISO.Domain.Commands;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Tools;

/// <summary>سرویس‌هایی که هر ابزار برای کار کردن لازم دارد.</summary>
public sealed class ToolContext(
    GasNetwork network,
    IsoCanvasRenderer renderer,
    UndoRedoStack history,
    HitTester hitTester)
{
    public GasNetwork Network { get; } = network;
    public IsoCanvasRenderer Renderer { get; } = renderer;
    public UndoRedoStack History { get; } = history;
    public HitTester HitTester { get; } = hitTester;

    public SKSize Viewport { get; set; }

    /// <summary>گره یا لوله‌ی انتخاب‌شده.</summary>
    public HitResult Selection { get; set; }

    /// <summary>گره یا لوله‌ی زیر نشانگر.</summary>
    public HitResult Hover { get; set; }

    /// <summary>درخواست ترسیم مجدد بوم.</summary>
    public Action Invalidate { get; init; } = () => { };

    /// <summary>نمایش پیام در نوار وضعیت.</summary>
    public Action<string> SetStatus { get; init; } = _ => { };

    /// <summary>اجرای مجدد سایزبندی پس از هر تغییر در شبکه.</summary>
    public Action Resize { get; init; } = () => { };

    /// <summary>اجرای یک فرمان و به‌روزرسانی کامل وضعیت.</summary>
    public void Do(IUndoableCommand command)
    {
        History.Do(command);
        Resize();
        Invalidate();
    }
}
