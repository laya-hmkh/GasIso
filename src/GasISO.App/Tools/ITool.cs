using SkiaSharp;

namespace GasISO.App.Tools;

/// <summary>یک ابزار تعاملی بوم. رفتار ماوس و صفحه‌کلید را در حالت خودش مدیریت می‌کند.</summary>
public interface ITool
{
    /// <summary>کلید نام ابزار در فایل‌های زبان.</summary>
    /// <remarks>
    /// کلید نگه داشته می‌شود نه خودِ متن، وگرنه با تعویض زبان، نام و راهنمای
    /// ابزار روی زبان قبلی جا می‌ماند.
    /// </remarks>
    string NameKey { get; }

    /// <summary>کلید راهنمای کوتاه ابزار در فایل‌های زبان.</summary>
    string HintKey { get; }

    void Activate(ToolContext ctx) { }
    void Deactivate(ToolContext ctx) { }

    /// <summary>
    /// پس از Undo یا Redo صدا زده می‌شود.
    /// </summary>
    /// <remarks>
    /// ابزارها بین کلیک‌ها به شیء <c>Node</c> ارجاع نگه می‌دارند. واگرد می‌تواند
    /// همان گره را از شبکه بیرون ببرد بی‌آنکه ارجاع ابزار خبردار شود؛ ادامه‌ی
    /// ترسیم آن‌وقت لوله‌ای می‌سازد که سرش به گره‌ای وصل است که دیگر وجود ندارد.
    /// هر ابزاری که حالت میان‌کلیکی دارد باید اینجا آن را اعتبارسنجی کند.
    /// </remarks>
    void OnHistoryChanged(ToolContext ctx) { }

    void OnMouseDown(ToolContext ctx, SKPoint cursor) { }
    void OnMouseMove(ToolContext ctx, SKPoint cursor) { }

    /// <summary>رها شدن دکمه‌ی چپ — پایان کشیدن.</summary>
    void OnMouseUp(ToolContext ctx, SKPoint cursor) { }
    void OnRightClick(ToolContext ctx) { }
    void OnCancel(ToolContext ctx) { }

    /// <summary>ترسیم پیش‌نمایش ابزار روی بوم (مثلاً لوله‌ی در حال کشیدن).</summary>
    void DrawPreview(ToolContext ctx, SKCanvas canvas) { }
}
