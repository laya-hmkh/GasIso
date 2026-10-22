using GasISO.App.Localization;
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

    /// <summary>
    /// آیا سند جاری قابل ویرایش است؟ نادرست یعنی فقط‌خواندنی — بی‌لایسنس، لایسنس
    /// منقضی، نقشه‌ی پیش از لایسنس، یا نقشه‌ای که ثبتش تأیید نمی‌شود.
    /// </summary>
    public Func<bool> CanEdit { get; init; } = () => true;

    /// <summary>دلیل فقط‌خواندنی بودن، برای نوار وضعیت.</summary>
    public Func<string?> ReadOnlyReason { get; init; } = () => null;

    /// <summary>اجرای یک فرمان و به‌روزرسانی کامل وضعیت.</summary>
    /// <remarks>
    /// <b>دروازه‌ی همه‌ی تغییرات شبکه.</b> چون طبق قاعده‌ی معماری هر تغییر سند از
    /// پشته‌ی واگرد می‌گذرد، یک نگهبان اینجا همه‌ی مسیرها را می‌پوشاند — ابزار
    /// لوله، ترسیم دقیق، حذف، تغییر نوع گره و سایز دستی. رابط کاربری در حالت
    /// فقط‌خواندنی آن کنترل‌ها را از پیش غیرفعال می‌کند؛ این خط تور ایمنی دوم است.
    /// </remarks>
    /// <returns>درست اگر فرمان اجرا شد.</returns>
    public bool Do(IUndoableCommand command)
    {
        if (!CanEdit())
        {
            SetStatus(ReadOnlyReason() ?? Loc.T("License.ReadOnly.Generic"));
            return false;
        }

        History.Do(command);
        Resize();
        Invalidate();
        return true;
    }
}
