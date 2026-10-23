using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GasISO.App.Localization;
using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using SkiaSharp;

namespace GasISO.App;

/// <summary>
/// ترسیم دقیق و جابه‌جایی صفحه — کار کامل بدون ماوس.
/// </summary>
/// <remarks>
/// کاربرانی که روی لپ‌تاپ بدون ماوس کار می‌کنند نمی‌توانستند لوله بکشند
/// (کشیدن با ماوس بود) و نمی‌توانستند بوم را جابه‌جا کنند (درگ با دکمه‌ی وسط).
/// این بخش هر دو را با دکمه و صفحه‌کلید ممکن می‌کند، و مزیت دومی هم دارد:
/// طول <b>عدد دقیق</b> وارد می‌شود، نه تقریبِ حرکت ماوس.
/// </remarks>
public partial class MainWindow
{
    /// <summary>گره‌ای که لوله‌ی بعدی از آن شروع می‌شود.</summary>
    private Node? _anchor;

    /// <summary>جهت انتخاب‌شده برای لوله‌ی بعدی.</summary>
    private IsoDirection _direction = IsoDirection.XPlus;

    /// <summary>گام جابه‌جایی بوم با هر کلیک، بر حسب پیکسل.</summary>
    private const float PanStepPx = 80f;

    // ==================== جابه‌جایی و زوم ====================

    private void OnPan(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string dir }) return;

        // جهت دکمه، جهت حرکت <b>دید</b> است. برای دیدن بالای نقشه، محتوا باید
        // پایین برود، پس جابه‌جایی بوم در جهت مثبت است.
        var (dx, dy) = dir switch
        {
            "left" => (PanStepPx, 0f),
            "right" => (-PanStepPx, 0f),
            "up" => (0f, PanStepPx),
            "down" => (0f, -PanStepPx),
            _ => (0f, 0f)
        };

        _renderer.PanOffset = new SKPoint(
            _renderer.PanOffset.X + dx, _renderer.PanOffset.Y + dy);
        Canvas.InvalidateVisual();
    }

    /// <summary>زوم پلکانی حول مرکز بوم.</summary>
    private void OnZoomStep(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string dir }) return;

        double factor = dir == "in" ? 1.25 : 1 / 1.25;
        var center = new SKPoint(ViewportSize.Width / 2, ViewportSize.Height / 2);
        var before = _renderer.ToModel(center, ViewportSize);

        _renderer.Scale = Math.Clamp(_renderer.Scale * factor, ViewState.MinScale, ViewState.MaxScale);

        var after = _renderer.ToScreen(before, ViewportSize);
        _renderer.PanOffset = new SKPoint(
            _renderer.PanOffset.X + (center.X - after.X),
            _renderer.PanOffset.Y + (center.Y - after.Y));

        Canvas.InvalidateVisual();
    }

    // ==================== ترسیم دقیق ====================

    private void OnDirection(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        if (!Enum.TryParse<IsoDirection>(tag, out var dir)) return;

        SetDirection(dir);
    }

    private void SetDirection(IsoDirection dir)
    {
        _direction = dir;
        SetDirectionLabel();
        LengthBox.Focus();
        LengthBox.SelectAll();
    }

    /// <summary>
    /// نوشتن نام جهت جاری. جدا شده تا با تعویض زبان هم تازه شود —
    /// وگرنه برچسب روی زبان قبلی جا می‌ماند.
    /// </summary>
    private void SetDirectionLabel() => DirectionLabel.Text = Loc.T("Dir." + _direction);

    /// <summary>
    /// تعیین نقطه‌ی شروع در مبدأ.
    /// </summary>
    /// <remarks>
    /// اگر گره‌ای از پیش در مبدأ باشد همان انتخاب می‌شود، نه اینکه گره‌ی تازه
    /// رویش ساخته شود — دو گره روی هم، در نقشه دیده نمی‌شوند ولی شبکه را
    /// دوپاره می‌کنند و سایزبندی را خراب می‌کنند.
    /// </remarks>
    private void OnStartAtOrigin(object sender, RoutedEventArgs e)
    {
        var atOrigin = _network.Nodes
            .FirstOrDefault(n => n.Position.DistanceTo(Point3.Origin) < 0.5);

        if (atOrigin is not null)
        {
            SetAnchor(atOrigin);
            return;
        }

        bool needsInlet = _network.ServiceInlet is null;
        var node = new Node
        {
            Position = Point3.Origin,
            Kind = needsInlet ? NodeKind.ServiceInlet : NodeKind.Junction,
            Tag = needsInlet ? NodeTags.ServiceInlet : null
        };

        _ctx.Do(new DelegateCommand(Loc.T("Precise.Start"),
            () => _network.AddNode(node),
            () => _network.Remove(node)));

        SetAnchor(node);
        if (needsInlet) StatusText = Loc.T("Status.InletCreated");
        ZoomExtents();
    }

    private void OnAddPipe(object sender, RoutedEventArgs e) => AddPipeFromInput();

    /// <summary>زدن Enter در کادر طول، همان افزودن لوله است.</summary>
    private void OnLengthKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddPipeFromInput();
        e.Handled = true;
    }

    private void AddPipeFromInput()
    {
        if (_anchor is null)
        {
            // روی نقشه‌ی خالی، اولین لوله از مبدأ ساخته می‌شود. روی نقشه‌ی پر، ساختن از
            // مبدأ شاخه‌ای جدا افتاده می‌ساخت؛ پس از کاربر می‌خواهیم نقطه‌ی شروع را بگوید.
            if (_network.Nodes.Count > 0)
            {
                StatusText = Loc.T("Precise.PickStart");
                return;
            }
            OnStartAtOrigin(this, new RoutedEventArgs());
            if (_anchor is null) return;
        }

        double length = ParseLength(LengthBox.Text);
        if (length <= 0)
        {
            StatusText = Loc.T("Precise.Length");
            LengthBox.Focus();
            LengthBox.SelectAll();
            return;
        }

        var end = _anchor.Position.Translate(_direction, length);

        // اگر گره‌ای دقیقاً همان‌جا هست، به آن وصل شو تا حلقه بسته شود
        // و گره تکراری ساخته نشود.
        var existing = _network.Nodes.FirstOrDefault(n => n.Position.DistanceTo(end) < 0.5);

        if (existing is not null)
        {
            _ctx.Do(new AddPipeCommand(_network, _anchor, existing, newNode: null));
            SetAnchor(existing);
        }
        else
        {
            var node = new Node { Position = end };
            _ctx.Do(new AddPipeCommand(_network, _anchor, node, node));
            SetAnchor(node);
        }

        StatusText = Loc.T("Status.PipeLength", $"{length:0}");
        LengthBox.Focus();
        LengthBox.SelectAll();
    }

    /// <summary>
    /// پذیرش ارقام فارسی و عربی، تا کاربر مجبور به تغییر صفحه‌کلید نباشد.
    /// ورودی ناخوانا یا نامتناهی صفر برمی‌گردد تا نگهبان بالادست ردش کند.
    /// </summary>
    /// <remarks>
    /// <b>چرا <c>IsFinite</c>:</b> از دات‌نت ۳ به بعد <c>double.TryParse</c> نام‌های
    /// <c>NaN</c> و <c>Infinity</c> را می‌شناسد و <c>true</c> برمی‌گرداند — حتی با
    /// <c>NumberStyles.Float</c>. سه حرف تایپ‌شده در کادر طول کافی بود تا گره‌ای با
    /// مختصات <c>NaN</c> ساخته شود، چون نگهبان بعدی <c>length &lt;= 0</c> است و
    /// <b>هر مقایسه‌ای با NaN نادرست است</b>، پس از آن رد می‌شد. نتیجه‌اش کرشِ
    /// ذخیره‌ی خودکار بود، چون <c>System.Text.Json</c> از نوشتن NaN امتناع می‌کند.
    /// <c>1E400</c> هم به همین شکل به بی‌نهایت سرریز می‌کند.
    /// </remarks>
    private static double ParseLength(string text)
    {
        var chars = text.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '۰' && chars[i] <= '۹') chars[i] = (char)(chars[i] - '۰' + '0');
            else if (chars[i] >= '٠' && chars[i] <= '٩') chars[i] = (char)(chars[i] - '٠' + '0');
            else if (chars[i] == '٫') chars[i] = '.';
        }
        return double.TryParse(new string(chars),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v)
            && double.IsFinite(v) ? v : 0;
    }

    // ==================== پیمایش گره‌ها ====================

    private void OnNextNode(object sender, RoutedEventArgs e) => StepAnchor(+1);
    private void OnPreviousNode(object sender, RoutedEventArgs e) => StepAnchor(-1);

    /// <summary>
    /// چرخش بین گره‌ها برای انتخاب نقطه‌ی شروع بدون ماوس — لازمه‌ی گرفتن انشعاب.
    /// </summary>
    private void StepAnchor(int step)
    {
        if (_network.Nodes.Count == 0) return;

        int index = _anchor is null ? -1 : _network.Nodes.ToList().IndexOf(_anchor);
        index = ((index + step) % _network.Nodes.Count + _network.Nodes.Count)
                % _network.Nodes.Count;

        var node = _network.Nodes[index];
        SetAnchor(node);

        // گره‌ی فعال باید دیده شود، وگرنه پیمایش کور است.
        _ctx.Selection = new Tools.HitResult(node, null);
        SyncSelectionToUi();
    }

    /// <summary>
    /// پس از Undo/Redo، لنگر ترسیم دقیق ممکن است به گره‌ای اشاره کند که دیگر
    /// در شبکه نیست. حلقه‌ی نارنجی آن‌وقت روی نقطه‌ای می‌ماند که وجود ندارد و
    /// «افزودن لوله» شاخه‌ای جدا از شبکه می‌سازد.
    /// </summary>
    private void ValidatePreciseAnchor()
    {
        if (_anchor is null) return;
        if (_network.Nodes.Contains(_anchor)) return;
        SetAnchor(null);
    }

    /// <summary>تعیین نقطه‌ی شروع و به‌روزرسانی نمایش آن.</summary>
    private void SetAnchor(Node? node)
    {
        _anchor = node;
        _renderer.AnchorNode = node;

        AnchorText = node is null
            ? Loc.T("Precise.NoAnchor")
            : $"{Loc.T("Precise.Anchor")}: " +
              $"X={node.Position.X:0}  Y={node.Position.Y:0}  Z={node.Position.Z:0}";

        Canvas.InvalidateVisual();
    }
}
