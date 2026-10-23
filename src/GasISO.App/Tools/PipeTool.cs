using GasISO.App.Localization;
using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;

namespace GasISO.App.Tools;

/// <summary>
/// ابزار ترسیم لوله. مانند polyline کار می‌کند: کلیک برای شروع، و کلیک‌های بعدی
/// لوله‌های پشت‌سرهم می‌سازند. جهت روی شش محور ایزومتریک قفل می‌شود.
/// </summary>
public sealed class PipeTool : ITool
{
    /// <summary>طول‌ها به مضرب این مقدار (سانتی‌متر) گرد می‌شوند.</summary>
    public double LengthStepCm { get; set; } = 5;

    /// <summary>
    /// شعاع چسبیدن به گره‌های موجود، بر حسب پیکسل.
    /// از شعاع انتخابِ ابزار Select کمی بزرگ‌تر است چون خطای اینجا گران‌تر
    /// تمام می‌شود: کلیکِ لغزیده به‌جای اتصال، شاخه‌ی جدا افتاده می‌سازد.
    /// </summary>
    public float NodeSnapPx { get; set; } = 18f;

    private Node? _anchor;
    private bool _hasPreview;
    private Point3 _previewEnd;
    private Node? _snapTarget;

    /// <summary>
    /// گره‌های زنجیره‌ی جاری به ترتیب. تنها چیزی است که می‌داند «قبلی» کجا بود،
    /// پس پس از واگرد می‌شود لنگر را عقب برد و ترسیم را همان‌جا ادامه داد.
    /// </summary>
    private readonly List<Node> _trail = [];

    public string NameKey => "Tool.Pipe";
    public string HintKey => "Hint.Pipe";

    public void Activate(ToolContext ctx) => Reset();

    public void Deactivate(ToolContext ctx)
    {
        Reset();
        // hover این ابزار نباید روی ابزار بعدی جا بماند.
        ctx.Hover = HitResult.None;
    }

    public void OnRightClick(ToolContext ctx) => OnCancel(ctx);

    /// <summary>
    /// اگر واگرد گره‌ی لنگر را از شبکه برداشته، زنجیره‌ی نیمه‌کاره رها می‌شود.
    /// در غیر این صورت ترسیم بدون وقفه ادامه پیدا می‌کند.
    /// </summary>
    public void OnHistoryChanged(ToolContext ctx)
    {
        if (_anchor is null) return;
        if (ctx.Network.Nodes.Contains(_anchor)) return;

        // لنگر با واگرد حذف شده. زنجیره را عقب می‌رویم تا اولین گره‌ای که هنوز
        // در شبکه هست — این‌طور ترسیم بدون کلیک دوباره از همان‌جا ادامه می‌یابد.
        while (_trail.Count > 0 && !ctx.Network.Nodes.Contains(_trail[^1]))
            _trail.RemoveAt(_trail.Count - 1);

        _anchor = _trail.Count > 0 ? _trail[^1] : null;
        _hasPreview = false;
        _snapTarget = null;
        ctx.Hover = HitResult.None;

        ctx.SetStatus(Loc.T(_anchor is null ? "Status.AnchorDropped" : "Status.AnchorMovedBack"));
        ctx.Invalidate();
    }

    public void OnCancel(ToolContext ctx)
    {
        Reset();
        ctx.Invalidate();
    }

    private void Reset()
    {
        _anchor = null;
        _hasPreview = false;
        _snapTarget = null;
        _trail.Clear();
    }

    /// <summary>ثبت لنگر تازه در زنجیره.</summary>
    private void SetAnchor(Node node)
    {
        _anchor = node;
        if (_trail.LastOrDefault() != node) _trail.Add(node);
    }

    public void OnMouseDown(ToolContext ctx, SKPoint cursor)
    {
        // رابط کاربری در حالت فقط‌خواندنی این ابزار را غیرفعال می‌کند؛ این نگهبان
        // برای وقتی است که لایسنس وسط کار منقضی شده و ابزار هنوز فعال است.
        // پیش از ساختن هر گره‌ای سنجیده می‌شود، وگرنه لنگر به گره‌ای اشاره می‌کرد
        // که هرگز وارد شبکه نشده.
        if (!ctx.CanEdit())
        {
            ctx.SetStatus(ctx.ReadOnlyReason() ?? Loc.T("License.ReadOnly.Generic"));
            return;
        }

        // شروع زنجیره
        if (_anchor is null)
        {
            SetAnchor(ctx.HitTester.NearestNode(cursor, ctx.Viewport, ctx.Network, NodeSnapPx)
                      ?? CreateStartNode(ctx, cursor));
            ctx.Selection = new HitResult(_anchor, null);
            ctx.Invalidate();
            return;
        }

        // ادامه‌ی زنجیره
        var target = ctx.HitTester.NearestNode(cursor, ctx.Viewport, ctx.Network, NodeSnapPx);
        if (ReferenceEquals(target, _anchor)) return;

        if (target is not null)
        {
            // اتصال به گره‌ی موجود؛ گره‌ی تازه‌ای ساخته نمی‌شود.
            ctx.Do(new AddPipeCommand(ctx.Network, _anchor, target, newNode: null));
            SetAnchor(target);
        }
        else
        {
            var end = SnapEnd(ctx, cursor);

            // طولِ گردشده می‌تواند صفر شود — در بزرگ‌نمایی زیاد، جایی بین شعاع
            // چسبیدن و نصف گام گرد کردن. آن‌وقت گره‌ی تازه دقیقاً روی لنگر
            // می‌نشیند و لوله‌ای با طول صفر ساخته می‌شود: روی نقشه دیده نمی‌شود،
            // ولی دو گره‌ی روی هم و یک لوله‌ی پوچ در شبکه می‌گذارد. همان نگهبانی
            // که MainWindow.Precise با شرط length <= 0 دارد.
            if (_anchor.Position.DistanceTo(end) < LengthStepCm / 2.0)
            {
                ctx.SetStatus(Loc.T("Precise.Length"));
                return;
            }

            var node = new Node { Position = end };
            ctx.Do(new AddPipeCommand(ctx.Network, _anchor, node, node));
            SetAnchor(node);
        }

        ctx.Selection = new HitResult(_anchor, null);
    }

    /// <summary>اولین گره‌ی شبکه به‌طور خودکار علمک می‌شود.</summary>
    private Node CreateStartNode(ToolContext ctx, SKPoint cursor)
    {
        bool needsInlet = ctx.Network.ServiceInlet is null;
        var node = new Node
        {
            Position = SnapPointToGrid(ctx.Renderer.ToModel(cursor, ctx.Viewport)),
            Kind = needsInlet ? NodeKind.ServiceInlet : NodeKind.Junction,
            Tag = needsInlet ? NodeTags.ServiceInlet : null
        };

        ctx.Do(new DelegateCommand("افزودن گره",
            () => ctx.Network.AddNode(node),
            () => ctx.Network.Remove(node)));

        if (needsInlet) ctx.SetStatus(Loc.T("Status.InletCreated"));
        return node;
    }

    public void OnMouseMove(ToolContext ctx, SKPoint cursor)
    {
        // پیش از اولین کلیک هم باید معلوم باشد به کدام گره می‌چسبیم. بدون این
        // بازخورد، شروع زنجیره از یک نقطه‌ی موجود کورکورانه است و کلیکِ لغزیده
        // بی‌صدا یک گره‌ی جدا می‌سازد که شبکه را دوپاره می‌کند.
        if (_anchor is null)
        {
            _hasPreview = false;
            _snapTarget = ctx.HitTester.NearestNode(cursor, ctx.Viewport, ctx.Network, NodeSnapPx);

            var hit = new HitResult(_snapTarget, null);
            if (hit != ctx.Hover)
            {
                ctx.Hover = hit;
                ctx.Invalidate();
            }
            return;
        }

        _snapTarget = ctx.HitTester.NearestNode(cursor, ctx.Viewport, ctx.Network, NodeSnapPx);
        _previewEnd = _snapTarget?.Position ?? SnapEnd(ctx, cursor);
        _hasPreview = true;

        ctx.SetStatus(Loc.T("Status.PipeLength",
            $"{_anchor.Position.DistanceTo(_previewEnd):0}"));
        ctx.Invalidate();
    }

    /// <summary>قفل کردن نقطه‌ی پایان روی نزدیک‌ترین محور ایزومتریک و گرد کردن طول.</summary>
    private Point3 SnapEnd(ToolContext ctx, SKPoint cursor)
    {
        var anchorScreen = ctx.Renderer.ToScreen(_anchor!.Position, ctx.Viewport);
        double dx = cursor.X - anchorScreen.X;
        double dy = cursor.Y - anchorScreen.Y;

        var dir = IsoProjection.SnapToNearestDirection(dx, dy);

        // تصویر بردار یکه‌ی هر محور ایزومتریک طول ۱ دارد، پس تصویر اسکالر
        // مستقیماً همان طول مدل است.
        var (ux, uy, uz) = dir.UnitVector();
        var (px, py) = IsoProjection.Project(new Point3(ux, uy, uz));
        double lengthPx = dx * px + dy * py;

        double lengthCm = Math.Max(0, lengthPx / ctx.Renderer.Scale);
        lengthCm = Math.Round(lengthCm / LengthStepCm) * LengthStepCm;

        return _anchor.Position.Translate(dir, lengthCm);
    }

    private Point3 SnapPointToGrid(Point3 p) => new(
        Math.Round(p.X / LengthStepCm) * LengthStepCm,
        Math.Round(p.Y / LengthStepCm) * LengthStepCm,
        Math.Round(p.Z / LengthStepCm) * LengthStepCm);

    public void DrawPreview(ToolContext ctx, SKCanvas canvas)
    {
        // پیش از اولین کلیک فقط حلقه‌ی چسبیدن کشیده می‌شود — تا کاربر ببیند
        // کلیک بعدی به گره‌ی موجود وصل می‌شود یا گره‌ی تازه می‌سازد.
        if (_anchor is null)
        {
            if (_snapTarget is not null)
                DrawSnapRing(canvas, ctx.Renderer.ToScreen(_snapTarget.Position, ctx.Viewport));
            return;
        }

        if (!_hasPreview) return;

        var a = ctx.Renderer.ToScreen(_anchor.Position, ctx.Viewport);
        var b = ctx.Renderer.ToScreen(_previewEnd, ctx.Viewport);

        using var dash = SKPathEffect.CreateDash([6f, 4f], 0);
        using var paint = new SKPaint
        {
            Color = new SKColor(0x22, 0x88, 0xCC, 0xCC),
            StrokeWidth = 2.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            PathEffect = dash
        };
        canvas.DrawLine(a, b, paint);

        // نشانگر چسبیدن به گره‌ی موجود
        if (_snapTarget is not null) DrawSnapRing(canvas, b);

        double lengthCm = _anchor.Position.DistanceTo(_previewEnd);
        if (lengthCm >= 1)
        {
            using var text = new SKPaint
            {
                Color = new SKColor(0x11, 0x55, 0x88),
                IsAntialias = true,
                TextSize = 12,
                TextAlign = SKTextAlign.Center
            };
            canvas.DrawText($"{lengthCm:0}", (a.X + b.X) / 2, (a.Y + b.Y) / 2 - 8, text);
        }
    }

    /// <summary>حلقه‌ی «به این گره می‌چسبد» — تنها بازخورد پیش از کلیک.</summary>
    private static void DrawSnapRing(SKCanvas canvas, SKPoint at)
    {
        using var ring = new SKPaint
        {
            Color = SKColors.DodgerBlue,
            StrokeWidth = 2,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke
        };
        canvas.DrawCircle(at, 9f, ring);
    }
}
