using GasISO.App.Rendering;
using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Tools;

/// <summary>
/// ابزار انتخاب — کلیک برای انتخاب گره یا لوله، و کشیدن برای جابه‌جایی.
/// </summary>
/// <remarks>
/// <b>چرا کشیدن گره در صفحه‌ی افقی است:</b> نقطه‌ی روی صفحه در تصویر ایزومتریک
/// به یک <b>خط</b> در فضا نگاشت می‌شود نه یک نقطه، پس کشیدن دوبعدی به‌تنهایی
/// مقصد سه‌بعدی را تعیین نمی‌کند. قاعده این است: کشیدن ساده گره را در همان
/// صفحه‌ی ارتفاع جاری می‌برد و با <c>Shift</c> فقط در راستای قائم بالا و پایین
/// می‌رود. این‌طور هیچ حرکتی مبهم نیست و کاربر همیشه می‌داند چه اتفاقی می‌افتد.
/// </remarks>
public sealed class SelectTool : ITool
{
    /// <summary>جابه‌جایی‌ها به مضرب این مقدار (سانتی‌متر) گرد می‌شوند.</summary>
    public double StepCm { get; set; } = 5;

    /// <summary>حرکت کمتر از این مقدار پیکسل، کلیک است نه کشیدن.</summary>
    private const float DragThresholdPx = 3f;

    /// <summary>وقتی true است، گره در راستای قائم جابه‌جا می‌شود.</summary>
    public Func<bool> VerticalModifier { get; init; } = () => false;

    private Node? _dragNode;
    private Node? _dragTag;
    private Point3 _startPosition;
    private double _startTagX, _startTagY;
    private SKPoint _pressAt;
    private bool _moved;

    public string NameKey => "Tool.Select";
    public string HintKey => "Hint.Select";

    public void Activate(ToolContext ctx) => Cancel();
    public void Deactivate(ToolContext ctx) => Cancel();

    public void OnMouseDown(ToolContext ctx, SKPoint cursor)
    {
        _pressAt = cursor;
        _moved = false;
        _dragNode = null;
        _dragTag = null;

        // در حالت فقط‌خواندنی فقط انتخاب ممکن است، نه کشیدن. کشیدن گره را پیش از
        // ثبت فرمان «زنده» جابه‌جا می‌کند؛ اگر بعد دروازه‌ی ToolContext.Do فرمان را
        // رد می‌کرد، گره همان‌جا جابه‌جاشده و بدون واگرد می‌ماند.
        if (!ctx.CanEdit())
        {
            ctx.Selection = ctx.HitTester.Test(cursor, ctx.Viewport, ctx.Network);
            ctx.Invalidate();
            return;
        }

        // برچسب بر گره اولویت دارد: روی نقشه‌ی شلوغ برچسب بیرون گره است و اگر
        // گره اول گرفته شود، برچسب عملاً قابل جابه‌جایی نمی‌ماند.
        _dragTag = TagUnder(ctx, cursor);
        if (_dragTag is not null)
        {
            // برچسبِ خودکار آفست صفر دارد ولی جای دیگری دیده می‌شود؛ اگر از صفر
            // شروع کنیم، همان لحظه‌ی گرفتن می‌پرد. پس نقطه‌ی شروع از جای
            // *دیده‌شده* گرفته می‌شود.
            //
            // ولی روی خودِ گره نوشته نمی‌شود: پیش‌تر همین‌جا آفست ثبت می‌شد و اگر
            // کاربر فقط کلیک می‌کرد و نمی‌کشید، آن مقدار می‌ماند — تغییری روی
            // سند، بیرون از پشته‌ی واگرد و بدون علامت «ذخیره‌نشده»، خلاف قاعده‌ی
            // «هر تغییر روی سند باید از UndoRedoStack عبور کند». حالا گره تا
            // شروع واقعی کشیدن دست‌نخورده می‌ماند.
            (_startTagX, _startTagY) =
                _dragTag.TagOffsetX == 0 && _dragTag.TagOffsetY == 0
                    ? ctx.Renderer.TagOffsetOf(_dragTag, ctx.Viewport)
                    : (_dragTag.TagOffsetX, _dragTag.TagOffsetY);

            ctx.Selection = new HitResult(_dragTag, null);
            ctx.Invalidate();
            return;
        }

        ctx.Selection = ctx.HitTester.Test(cursor, ctx.Viewport, ctx.Network);

        if (ctx.Selection.Node is { } node)
        {
            _dragNode = node;
            _startPosition = node.Position;
        }
        ctx.Invalidate();
    }

    public void OnMouseMove(ToolContext ctx, SKPoint cursor)
    {
        if (_dragNode is null && _dragTag is null)
        {
            var hit = ctx.HitTester.Test(cursor, ctx.Viewport, ctx.Network);
            if (hit != ctx.Hover)
            {
                ctx.Hover = hit;
                ctx.Invalidate();
            }
            return;
        }

        if (!_moved && SKPoint.Distance(cursor, _pressAt) < DragThresholdPx) return;
        _moved = true;

        if (_dragTag is not null)
        {
            _dragTag.TagOffsetX = _startTagX + (cursor.X - _pressAt.X);
            _dragTag.TagOffsetY = _startTagY + (cursor.Y - _pressAt.Y);
        }
        else
        {
            _dragNode!.Position = TargetPosition(ctx, cursor);
            ctx.SetStatus($"X={_dragNode.Position.X:0}  Y={_dragNode.Position.Y:0}  Z={_dragNode.Position.Z:0}");
        }
        ctx.Invalidate();
    }

    public void OnMouseUp(ToolContext ctx, SKPoint cursor)
    {
        // فرمان در پایان کشیدن ثبت می‌شود، نه در هر حرکت ماوس — وگرنه پشته‌ی
        // واگرد پر از صدها گام ریز می‌شود و یک Ctrl+Z کار کاربر را برنمی‌گرداند.
        if (_moved && _dragTag is { } tagNode)
        {
            double x = tagNode.TagOffsetX, y = tagNode.TagOffsetY;
            tagNode.TagOffsetX = _startTagX;
            tagNode.TagOffsetY = _startTagY;
            ctx.Do(new MoveNodeTagCommand(tagNode, _startTagX, _startTagY, x, y));
        }
        else if (_moved && _dragNode is { } node)
        {
            var final = node.Position;
            node.Position = _startPosition;
            ctx.Do(new MoveNodeCommand(node, _startPosition, final));
        }

        Cancel();
    }

    public void OnCancel(ToolContext ctx)
    {
        // کشیدن نیمه‌کاره باید بی‌اثر برگردد، نه اینکه همان‌جا رها شود.
        if (_moved && _dragTag is { } tagNode)
        {
            tagNode.TagOffsetX = _startTagX;
            tagNode.TagOffsetY = _startTagY;
        }
        else if (_moved && _dragNode is { } node)
        {
            node.Position = _startPosition;
        }

        Cancel();
        ctx.Selection = HitResult.None;
        ctx.Invalidate();
    }

    /// <summary>پس از واگرد، گره‌ی در حال کشیدن ممکن است دیگر وجود نداشته باشد.</summary>
    public void OnHistoryChanged(ToolContext ctx) => Cancel();

    private void Cancel()
    {
        _dragNode = null;
        _dragTag = null;
        _moved = false;
    }

    /// <summary>
    /// گرهی که برچسبش زیر نشانگر است.
    /// </summary>
    /// <remarks>
    /// کادر برچسب از <b>آخرین رندر</b> خوانده می‌شود، نه از یک فرمول جدا: جای
    /// برچسب حالا به کل شبکه بستگی دارد (تا روی لوله و برچسب دیگر نیفتد) و با
    /// فرمول تک‌گرهی قابل بازتولید نیست. دو منبع یعنی جای دیده‌شده و جای
    /// قابل‌گرفتن از هم جدا بیفتند.
    /// </remarks>
    private static Node? TagUnder(ToolContext ctx, SKPoint cursor)
    {
        foreach (var node in ctx.Network.Nodes)
            if (ctx.Renderer.TryGetLabel(node, out var label) &&
                label.Bounds.Contains(cursor.X, cursor.Y))
                return node;

        return null;
    }

    /// <summary>مقصد گره: صفحه‌ی افقی جاری، یا راستای قائم با Shift.</summary>
    private Point3 TargetPosition(ToolContext ctx, SKPoint cursor)
    {
        var start = _startPosition;

        if (VerticalModifier())
        {
            // تصویر بردار یکه‌ی قائم طول ۱ دارد، پس تصویر اسکالر همان طول مدل است.
            var (px, py) = IsoProjection.Project(new Point3(0, 0, 1));
            var origin = ctx.Renderer.ToScreen(start, ctx.Viewport);
            double dz = ((cursor.X - origin.X) * px + (cursor.Y - origin.Y) * py)
                        / ctx.Renderer.Scale;
            return new Point3(start.X, start.Y, Snap(start.Z + dz));
        }

        var onPlane = ctx.Renderer.ToModel(cursor, ctx.Viewport, start.Z);
        return new Point3(Snap(onPlane.X), Snap(onPlane.Y), start.Z);
    }

    private double Snap(double v) => Math.Round(v / StepCm) * StepCm;
}
