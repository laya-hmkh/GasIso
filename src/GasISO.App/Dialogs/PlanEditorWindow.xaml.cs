using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GasISO.App.Export;
using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace GasISO.App.Dialogs;

/// <summary>
/// ویرایشگر پلان ساختمان — برای نقشه‌های قدیمی که تصویر پلان ندارند.
/// </summary>
/// <remarks>
/// پنجره‌ی جداگانه است چون پلان فضای مختصات و ابزارهای متفاوتی از ایزومتریک
/// دارد؛ ادغام هر دو در یک بوم، هر دو را پیچیده می‌کرد.
/// <para>
/// روی نسخه‌ی کاری کار می‌کند و فقط با «تأیید» نتیجه به سند اصلی منتقل می‌شود،
/// تا «انصراف» واقعاً همه‌چیز را برگرداند.
/// </para>
/// </remarks>
public partial class PlanEditorWindow : Window, INotifyPropertyChanged
{
    /// <summary>گام گرد کردن طول و مختصات، بر حسب سانتی‌متر.</summary>
    private const double StepCm = 10;

    /// <summary>شعاع چسبیدن به نقاط موجود، بر حسب پیکسل.</summary>
    private const float SnapPx = 12f;

    /// <summary>شعاع پاک‌کن بر حسب پیکسل — همان دایره‌ای که زیر نشانگر دیده می‌شود.</summary>
    /// <remarks>
    /// از شعاع کلیکِ ابزارهای دیگر (۷ پیکسل) بزرگ‌تر است: پاک‌کن با کشیدن کار
    /// می‌کند و کاربر انتظار ندارد نشانگر دقیقاً روی خط باشد. کوچک‌تر بودنش
    /// یعنی باید چند بار روی یک خط کشید تا بگیرد.
    /// </remarks>
    private const float EraserRadiusPx = 11f;

    /// <summary>هر کلیک روی «−» یا «+»، تصویر پس‌زمینه را این‌قدر کوچک/بزرگ می‌کند.</summary>
    private const double BackdropScaleStep = 1.08;

    private readonly BuildingPlan _plan = new();
    private readonly UndoRedoStack _history = new();
    private readonly PlanRenderer _renderer;
    private readonly PersianText _text;

    private string _tool = "wall";
    private Point2? _anchor;
    private Point2 _preview;
    private bool _hasPreview;

    /// <summary>
    /// رنگ فعال پالت. <c>null</c> یعنی «پیش‌فرض نوع» — همان حالتی که خط‌ها پیش
    /// از افزوده شدن رنگ داشتند، و همان چیزی که فایل‌های قدیمی دارند.
    /// </summary>
    private string? _color;

    // وضعیت کشیدن ابزار جابه‌جایی
    private PlanElement? _dragElement;
    private PlanLabel? _dragLabel;
    private PlanSymbol? _dragSymbol;
    private Point2 _dragFromStart, _dragFromEnd;
    private SKPoint _dragPressAt;
    private bool _dragMoved;

    // ---- پاک‌کن کشیدنی ----
    /// <summary>حذف‌های همین کشیدن؛ در پایان همه با هم یک گام واگرد می‌شوند.</summary>
    /// <remarks>
    /// اگر هر حذف جدا در پشته بنشیند، برگرداندن یک حرکت ماوس ده‌ها
    /// <c>Ctrl+Z</c> می‌خواهد — یعنی عملاً برنگشتنی.
    /// </remarks>
    private readonly List<IUndoableCommand> _erased = [];
    private bool _erasing;

    // ---- پس‌زمینه‌ی روگرفت ----
    /// <summary>تصویر پلانِ رمزگشایی‌شده، یا <c>null</c> اگر نقشه تصویری ندارد.</summary>
    private readonly SKImage? _backdropImage;

    /// <summary>نسخه‌ی کاری جای‌گذاری تصویر؛ فقط با «تأیید» به سند برمی‌گردد.</summary>
    private readonly PlanBackdrop _backdrop;

    private bool _backdropDragging;
    private SKPoint _backdropPressAt;
    private double _backdropFromX, _backdropFromY;

    /// <summary>هنگام پرکردن برنامه‌ای کنترل‌ها، رویدادشان نباید مقدار را دوباره بنویسد.</summary>
    private bool _syncingBackdropUi;

    /// <summary>
    /// تا پایان سازنده false می‌ماند و هر رویداد رابط را رد می‌کند.
    /// </summary>
    /// <remarks>
    /// <b>تله‌ای که واقعاً گرفتار شد:</b> XAML کامپایل‌شده، گیرنده‌ی رویدادها را
    /// در <c>Connect</c> و <b>پیش از</b> مقداردهی خصوصیت‌ها وصل می‌کند. پس
    /// <c>IsChecked="True"</c> روی چک‌باکس و <c>Value="0.55"</c> روی اسلایدر،
    /// همان وسط <c>InitializeComponent()</c> شلیک می‌شوند — وقتی نه
    /// <c>_backdrop</c> ساخته شده و نه فیلد <c>Canvas</c> مقدار گرفته.
    /// نتیجه‌اش <c>NullReferenceException</c> بود و ویرایشگر اصلاً باز نمی‌شد.
    /// <para>
    /// ابزارهای قدیمی نوار بالا تصادفاً جان سالم به در برده‌اند، چون شرط
    /// <c>Tag: string</c> دارند و <c>Tag</c> در XAML پس از <c>IsChecked</c>
    /// نوشته شده. تکیه بر ترتیب صفت‌ها شکننده است؛ این پرچم صریح است.
    /// </para>
    /// </remarks>
    private bool _loaded;

    private double _scale = 0.35;
    private SKPoint _pan;
    private bool _panning;
    private Point _panStart;
    private SKPoint _panOrigin;

    /// <summary>پلان نهایی؛ فقط در صورت تأیید معتبر است.</summary>
    public BuildingPlan Result => _plan;

    /// <summary>جای‌گذاری تازه‌ی تصویر پس‌زمینه؛ فقط در صورت تأیید معتبر است.</summary>
    public PlanBackdrop Backdrop => _backdrop;

    /// <param name="planImage">
    /// تصویر پلان نقشه، برای نمایش زیر بوم و روگرفت. <c>null</c> یا خالی یعنی
    /// نقشه تصویری ندارد و کل نوار پس‌زمینه پنهان می‌ماند.
    /// </param>
    /// <param name="backdrop">
    /// جای‌گذاری فعلی تصویر. روی <b>کپی</b> کار می‌شود تا «انصراف» جابه‌جایی و
    /// بزرگ‌نمایی تصویر را هم برگرداند، نه فقط خطوط را.
    /// </param>
    /// <param name="readOnlyReason">
    /// اگر سند فقط‌خواندنی است: پلان دیده و حتی روی کپی ویرایش می‌شود، ولی «تأیید»
    /// غیرفعال است و چیزی به سند برنمی‌گردد.
    /// </param>
    public PlanEditorWindow(BuildingPlan existing, PersianText text,
                            EmbeddedImage? planImage = null, PlanBackdrop? backdrop = null,
                            string? readOnlyReason = null)
    {
        InitializeComponent();
        DataContext = this;

        _text = text;
        _renderer = new PlanRenderer(text);

        _backdrop = backdrop?.Clone() ?? new PlanBackdrop();

        // مقدار خرابِ فایل (مثلاً مقیاس صفر) نباید بوم را قفل کند؛ به پیش‌فرض
        // سالم برمی‌گردد — همان رفتاری که برای داده‌ی ناشناخته‌ی دیگر داریم.
        if (!_backdrop.IsUsable) ResetBackdrop();

        _backdropImage = Export.ImageLoader.Decode(planImage);
        Closed += (_, _) => _backdropImage?.Dispose();

        // کپی کار می‌کنیم تا انصراف واقعاً چیزی را تغییر نداده باشد.
        // هر فیلد تازه‌ای که به PlanElement اضافه شود باید اینجا هم بیاید،
        // وگرنه صرفِ باز کردن ویرایشگر آن را پاک می‌کند.
        foreach (var e in existing.Elements)
            _plan.Add(new PlanElement
            {
                Id = e.Id,
                Kind = e.Kind,
                Start = e.Start,
                End = e.End,
                ColorHex = e.ColorHex
            });
        foreach (var l in existing.Labels)
            _plan.Add(new PlanLabel { Id = l.Id, Position = l.Position, Text = l.Text });
        foreach (var y in existing.Symbols)
            _plan.Add(new PlanSymbol { Id = y.Id, Kind = y.Kind, Position = y.Position });

        _history.Changed += (_, _) =>
        {
            CommandManager.InvalidateRequerySuggested();
            Canvas.InvalidateVisual();
        };

        BuildSwatches();
        ShowBackdropControls();
        StatusText = "ابزار: دیوار — کلیک برای شروع و ادامه، Esc پایان زنجیره";

        // از این لحظه به بعد رویدادهای رابط واقعی‌اند، نه پس‌لرزه‌ی بارگذاری XAML.
        if (readOnlyReason is not null)
        {
            OkButton.IsEnabled = false;
            OkButton.ToolTip = readOnlyReason;
            Title += " — فقط‌خواندنی";
        }

        _loaded = true;
    }

    // ==================== پس‌زمینه‌ی روگرفت ====================

    /// <summary>نوار پس‌زمینه فقط با داشتن تصویر معنا دارد.</summary>
    /// <remarks>
    /// نمایش دکمه‌هایی که به هیچ تصویری وصل نیستند، کاربر را دنبال قابلیتی
    /// می‌فرستد که وجود ندارد؛ ابزار «جابه‌جایی تصویر» هم نباید در گروه
    /// ابزارها بماند.
    /// </remarks>
    private void ShowBackdropControls()
    {
        if (_backdropImage is null)
        {
            BackdropBar.Visibility = Visibility.Collapsed;
            return;
        }

        BackdropBar.Visibility = Visibility.Visible;
        SyncBackdropUi();
    }

    /// <summary>نوشتن مقدارهای جاری در کنترل‌ها، بدون شلیک رویدادهایشان.</summary>
    private void SyncBackdropUi()
    {
        if (_backdropImage is null) return;

        _syncingBackdropUi = true;
        try
        {
            BackdropVisible.IsChecked = _backdrop.Visible;
            BackdropOpacity.Value = Math.Clamp(_backdrop.Opacity, 0.1, 1.0);
            BackdropWidthBox.Text = $"{_backdrop.WidthM(_backdropImage.Width):0.##}";
        }
        finally
        {
            _syncingBackdropUi = false;
        }
    }

    private void ResetBackdrop()
    {
        _backdrop.CmPerPixel = 1.0;
        _backdrop.CenterXCm = 0;
        _backdrop.CenterYCm = 0;
        _backdrop.Visible = true;
        _backdrop.Opacity = 0.55;
    }

    private void OnBackdropReset(object sender, RoutedEventArgs e)
    {
        ResetBackdrop();
        SyncBackdropUi();
        StatusText = "پس‌زمینه به حالت پیش‌فرض برگشت.";
        Canvas.InvalidateVisual();
    }

    private void OnBackdropVisibilityChanged(object sender, RoutedEventArgs e)
    {
        if (!_loaded || _syncingBackdropUi) return;
        _backdrop.Visible = BackdropVisible.IsChecked == true;
        Canvas.InvalidateVisual();
    }

    private void OnBackdropOpacityChanged(object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_loaded || _syncingBackdropUi) return;
        _backdrop.Opacity = e.NewValue;
        Canvas.InvalidateVisual();
    }

    private void OnBackdropWidthKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitBackdropWidth();
        e.Handled = true;
    }

    private void OnBackdropWidthCommitted(object sender, RoutedEventArgs e) =>
        CommitBackdropWidth();

    /// <summary>اعمال عرض تایپ‌شده روی مقیاس تصویر.</summary>
    /// <remarks>
    /// اگر ورودی رد شود، کادر به مقدار واقعی برمی‌گردد نه اینکه متن نامعتبر
    /// بماند — وگرنه کاربر فکر می‌کند اعمال شده. نگهبان <c>IsFinite</c> داخل
    /// <c>PlanBackdrop.TrySetWidthM</c> است، همان‌جا که کران‌ها تعریف شده‌اند.
    /// </remarks>
    private void CommitBackdropWidth()
    {
        if (!_loaded || _syncingBackdropUi || _backdropImage is null) return;

        double widthM = ParseNumber(BackdropWidthBox.Text);
        if (!_backdrop.TrySetWidthM(widthM, _backdropImage.Width))
        {
            StatusText = "عرض واردشده معتبر نیست؛ مقدار قبلی نگه داشته شد.";
            SyncBackdropUi();
            return;
        }

        SyncBackdropUi();
        Canvas.InvalidateVisual();
    }

    private void OnBackdropScale(object sender, RoutedEventArgs e)
    {
        if (_backdropImage is null) return;
        if (sender is not Button { Tag: string dir }) return;

        double factor = dir == "in" ? BackdropScaleStep : 1 / BackdropScaleStep;

        // کران‌ها همان‌جایی‌اند که مدل تعریفشان کرده؛ اینجا فقط رعایت می‌شوند.
        _backdrop.CmPerPixel = Math.Clamp(
            _backdrop.CmPerPixel * factor,
            PlanBackdrop.MinCmPerPixel, PlanBackdrop.MaxCmPerPixel);

        SyncBackdropUi();
        Canvas.InvalidateVisual();
    }

    /// <summary>ارقام فارسی و عربی هم پذیرفته می‌شوند — قاعده‌ی بقیه‌ی کادرهای عددی برنامه.</summary>
    private static double ParseNumber(string text)
    {
        var chars = text.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '۰' && chars[i] <= '۹')
                chars[i] = (char)(chars[i] - '۰' + '0');
            else if (chars[i] >= '٠' && chars[i] <= '٩')
                chars[i] = (char)(chars[i] - '٠' + '0');
            else if (chars[i] == '٫') chars[i] = '.';
        }
        return double.TryParse(new string(chars),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    }

    // ==================== پالت رنگ ====================

    /// <summary>
    /// ساخت دکمه‌های نمونه‌رنگ از روی <see cref="PlanPalette"/>.
    /// </summary>
    /// <remarks>
    /// در کد ساخته می‌شوند نه در XAML، تا پالت فقط یک مرجع داشته باشد: لایه‌ی
    /// دامنه. اگر رنگی به فهرست اضافه شود، همین‌جا خودش ظاهر می‌شود.
    /// </remarks>
    private void BuildSwatches()
    {
        foreach (var (hex, nameFa) in PlanPalette.Swatches)
        {
            var button = new RadioButton
            {
                GroupName = "PlanColor",
                Tag = hex,
                ToolTip = nameFa,
                IsChecked = hex == _color,
                Margin = new Thickness(2, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                // ظاهر دکمه‌ی رادیویی کنار می‌رود و خودِ مربع رنگ جایش می‌نشیند.
                Template = (ControlTemplate)Resources["SwatchTemplate"],
                Content = hex is null
                    ? null
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex))
            };
            button.Checked += OnColorChosen;
            Swatches.Items.Add(button);
        }
    }

    private void OnColorChosen(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: var tag }) return;

        _color = tag as string;

        // انتخاب رنگ به‌تنهایی ابزار را عوض نمی‌کند: کاربر ممکن است بخواهد
        // خطِ بعدی را با این رنگ بکشد، نه اینکه خط موجودی را رنگ بزند.
        var name = PlanPalette.Swatches.First(s => s.Hex == _color).NameFa;
        StatusText = _tool == "paint"
            ? $"ابزار: رنگ ({name}) — روی خط موردنظر کلیک کنید"
            : $"رنگ خط‌های تازه: {name}";
    }

    // ==================== تبدیل مختصات ====================

    private SKSize Viewport => new((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);

    private SKPoint ToCanvas(Point2 p) => new(
        (float)(p.X * _scale) + Viewport.Width / 2 + _pan.X,
        (float)(p.Y * _scale) + Viewport.Height / 2 + _pan.Y);

    private Point2 ToModel(SKPoint p) => new(
        (p.X - Viewport.Width / 2 - _pan.X) / _scale,
        (p.Y - Viewport.Height / 2 - _pan.Y) / _scale);

    private static Point2 SnapToStep(Point2 p) => new(
        Math.Round(p.X / StepCm) * StepCm,
        Math.Round(p.Y / StepCm) * StepCm);

    /// <summary>نزدیک‌ترین نقطه‌ی انتهایی موجود، برای بستن اتاق‌ها.</summary>
    private Point2? SnapToExisting(SKPoint cursor)
    {
        Point2? best = null;
        float bestDist = SnapPx;

        foreach (var e in _plan.Elements)
            foreach (var candidate in new[] { e.Start, e.End })
            {
                float d = SKPoint.Distance(cursor, ToCanvas(candidate));
                if (d <= bestDist) { bestDist = d; best = candidate; }
            }
        return best;
    }

    /// <summary>در حالت قفل، پاره‌خط روی نزدیک‌ترین محور افقی یا عمودی می‌نشیند.</summary>
    private Point2 ApplyOrtho(Point2 from, Point2 to)
    {
        if (OrthoBox.IsChecked != true) return to;

        return Math.Abs(to.X - from.X) >= Math.Abs(to.Y - from.Y)
            ? new Point2(to.X, from.Y)
            : new Point2(from.X, to.Y);
    }

    private Point2 ResolvePoint(SKPoint cursor, Point2? from)
    {
        if (SnapToExisting(cursor) is { } existing) return existing;

        var raw = ToModel(cursor);
        var snapped = SnapToStep(raw);
        return from is { } anchor ? SnapToStep(ApplyOrtho(anchor, snapped)) : snapped;
    }

    // ==================== ابزارها ====================

    private void OnToolChanged(object sender, RoutedEventArgs e)
    {
        // بدون این شرط، «IsChecked=True»ی ToolWall همان وسط بارگذاری XAML شلیک
        // می‌کند و به فیلد هنوز-تهیِ Canvas می‌رسد. تا امروز فقط به این دلیل
        // نمی‌ترکید که Tag در XAML بعد از IsChecked نوشته شده بود.
        if (!_loaded) return;
        if (sender is not RadioButton { Tag: string tag }) return;

        _tool = tag;
        _anchor = null;
        _hasPreview = false;

        StatusText = tag switch
        {
            "wall" => "ابزار: دیوار — کلیک برای شروع و ادامه، Esc پایان زنجیره",
            "door" => "ابزار: در — دو کلیک برای دو سر بازشو",
            "window" => "ابزار: پنجره — دو کلیک برای دو سر بازشو",
            "pipe" => "ابزار: مسیر لوله — کلیک برای شروع و ادامه، Esc پایان زنجیره",
            "inlet" => "ابزار: علمک — روی محل علمک کلیک کنید",
            "meter" => "ابزار: کنتور — روی محل کنتور کلیک کنید؛ نماد در امتداد مسیر لوله می‌چرخد",
            "valve" => "ابزار: شیر — روی محل شیر کلیک کنید؛ نماد در امتداد مسیر لوله می‌چرخد",
            "label" => "ابزار: متن — کلیک کنید تا متن بپرسد",
            "move" => "ابزار: جابه‌جایی — جزء یا متن را بگیرید و بکشید",
            "paint" => "ابزار: رنگ — رنگ را از پالت بردارید و روی خط کلیک کنید",
            "erase" => "ابزار: پاک‌کن — روی خط‌ها بکشید تا پاک شوند",
            "backdrop" => "ابزار: جابه‌جایی تصویر — تصویر پس‌زمینه را بگیرید و بکشید",
            _ => ""
        };
        Canvas.InvalidateVisual();
    }

    private void OnMouseDownCanvas(object sender, MouseButtonEventArgs e)
    {
        Canvas.Focus();
        var cursor = CursorOf(e);

        if (e.ChangedButton == MouseButton.Middle)
        {
            _panning = true;
            _panStart = e.GetPosition(Canvas);
            _panOrigin = _pan;
            Canvas.CaptureMouse();
            return;
        }

        if (e.ChangedButton == MouseButton.Right)
        {
            CancelChain();
            return;
        }

        if (e.ChangedButton != MouseButton.Left) return;

        switch (_tool)
        {
            case "label": PlaceLabel(cursor); break;
            case "inlet": PlaceSymbol(cursor, PlanSymbolKind.ServiceInlet); break;
            case "meter": PlaceSymbol(cursor, PlanSymbolKind.Meter); break;
            case "valve": PlaceSymbol(cursor, PlanSymbolKind.Valve); break;
            case "erase": BeginErase(cursor); break;
            case "paint": PaintAt(cursor); break;
            case "move": BeginDrag(cursor); break;
            case "backdrop": BeginBackdropDrag(cursor); break;
            default: PlaceSegment(cursor); break;
        }
    }

    // ==================== جابه‌جایی تصویر پس‌زمینه ====================

    /// <summary>
    /// کشیدن تصویر پس‌زمینه.
    /// </summary>
    /// <remarks>
    /// <b>چرا در پشته‌ی واگرد ثبت نمی‌شود:</b> جای‌گذاری تصویر از جنس نما است نه
    /// از جنس نقشه — مثل زوم و پن که در <c>ViewState</c> ذخیره می‌شوند ولی
    /// واگرد ندارند. هیچ خطی از پلان با آن تغییر نمی‌کند، و چون ابزار جداگانه
    /// دارد، تصادفی هم اتفاق نمی‌افتد. «انصراف» همچنان برش می‌گرداند، چون
    /// ویرایشگر روی <b>کپی</b> کار می‌کند.
    /// </remarks>
    private void BeginBackdropDrag(SKPoint cursor)
    {
        if (_backdropImage is null) return;

        _backdropDragging = true;
        _backdropPressAt = cursor;
        _backdropFromX = _backdrop.CenterXCm;
        _backdropFromY = _backdrop.CenterYCm;
    }

    private void BackdropDragTo(SKPoint cursor)
    {
        // جابه‌جایی در فضای مدل حساب می‌شود نه پیکسل، تا در هر زوم یکسان بماند.
        var from = ToModel(_backdropPressAt);
        var to = ToModel(cursor);

        _backdrop.CenterXCm = _backdropFromX + (to.X - from.X);
        _backdrop.CenterYCm = _backdropFromY + (to.Y - from.Y);

        StatusText = $"تصویر: X={_backdrop.CenterXCm:0}  Y={_backdrop.CenterYCm:0} cm";
        Canvas.InvalidateVisual();
    }

    // ==================== پاک‌کن ====================

    /// <summary>
    /// شروع پاک کردن. پاک‌کن با <b>کشیدن</b> کار می‌کند، نه فقط با تک‌کلیک.
    /// </summary>
    /// <remarks>
    /// حذف‌ها بلافاصله اجرا می‌شوند تا کاربر نتیجه را زیر نشانگر ببیند، ولی در
    /// پشته ثبت نمی‌شوند؛ <see cref="EndErase"/> همه را با هم یک گام می‌کند.
    /// </remarks>
    private void BeginErase(SKPoint cursor)
    {
        _erasing = true;
        _erased.Clear();
        EraseUnder(cursor);
    }

    /// <summary>پاک کردن هرچه در شعاع پاک‌کن است — چند تا هم اگر روی هم بودند.</summary>
    private void EraseUnder(SKPoint cursor)
    {
        // فهرست‌ها کپی می‌شوند: حذف در حین پیمایش، خودِ پیمایش را می‌شکند.
        foreach (var label in _plan.Labels.ToList())
        {
            if (SKPoint.Distance(cursor, ToCanvas(label.Position)) > EraserRadiusPx + 3f)
                continue;

            Apply(new DeletePlanLabelCommand(_plan, label));
        }

        foreach (var symbol in _plan.Symbols.ToList())
        {
            if (SKPoint.Distance(cursor, ToCanvas(symbol.Position)) > EraserRadiusPx + 3f)
                continue;

            Apply(new DeletePlanSymbolCommand(_plan, symbol));
        }

        foreach (var element in _plan.Elements.ToList())
        {
            if (DistanceToSegment(cursor, ToCanvas(element.Start), ToCanvas(element.End))
                > EraserRadiusPx) continue;

            Apply(new DeletePlanElementCommand(_plan, element));
        }

        void Apply(IUndoableCommand command)
        {
            command.Execute();
            _erased.Add(command);
            Canvas.InvalidateVisual();
        }
    }

    /// <summary>
    /// پایان پاک کردن: همه‌ی حذف‌های این کشیدن یک گام واگرد می‌شوند.
    /// </summary>
    /// <remarks>
    /// حذف‌ها اول برگردانده و بعد از راه فرمان دوباره اجرا می‌شوند — همان
    /// الگویی که <c>SelectTool</c> برای جابه‌جایی گره به کار می‌برد. این‌طور
    /// پشته دقیقاً یک ورودی می‌گیرد و وضعیت هم دست‌نخورده می‌ماند.
    /// </remarks>
    private void EndErase()
    {
        _erasing = false;
        if (_erased.Count == 0) return;

        for (int i = _erased.Count - 1; i >= 0; i--) _erased[i].Undo();

        _history.Do(new CompositeCommand(
            _erased.Count == 1 ? "پاک کردن" : $"پاک کردن {_erased.Count} جزء",
            _erased.ToList()));

        StatusText = $"{_erased.Count} جزء پاک شد. با Ctrl+Z یکجا برمی‌گردد.";
        _erased.Clear();
    }

    private void PlaceSegment(SKPoint cursor)
    {
        var point = ResolvePoint(cursor, _anchor);

        if (_anchor is null)
        {
            _anchor = point;
            Canvas.InvalidateVisual();
            return;
        }

        if (point.DistanceTo(_anchor.Value) < 1) return;   // کلیک تکراری

        var kind = _tool switch
        {
            "door" => PlanElementKind.Door,
            "window" => PlanElementKind.Window,
            "pipe" => PlanElementKind.PipeRoute,
            _ => PlanElementKind.Wall
        };

        _history.Do(new AddPlanElementCommand(_plan, new PlanElement
        {
            Kind = kind,
            Start = _anchor.Value,
            End = point,
            ColorHex = _color
        }));

        // دیوار و مسیر لوله زنجیره‌ای‌اند — هر دو مسیر پیوسته‌اند و شکستنشان
        // به کلیک‌های جدا، کاربر را وادار می‌کرد هر پاره را دو بار کلیک کند.
        // در و پنجره تک‌بازشو هستند.
        _anchor = kind is PlanElementKind.Wall or PlanElementKind.PipeRoute ? point : null;
        _hasPreview = false;
    }

    /// <summary>
    /// گذاشتن یک نماد روی پلان.
    /// </summary>
    /// <remarks>
    /// یک کلیک کافی است و زاویه پرسیده نمی‌شود: نماد در زمان ترسیم خودش را با
    /// نزدیک‌ترین مسیر لوله هم‌راستا می‌کند (<c>BuildingPlan.SymbolAngleDegrees</c>).
    /// اگر مسیر لوله بعداً بازکشیده شود، نماد هم با آن می‌چرخد.
    /// </remarks>
    private void PlaceSymbol(SKPoint cursor, PlanSymbolKind kind)
    {
        // به نقاط موجود می‌چسبد، تا نماد دقیقاً روی سر مسیر لوله بنشیند.
        var position = SnapToExisting(cursor) ?? SnapToStep(ToModel(cursor));

        _history.Do(new AddPlanSymbolCommand(_plan, new PlanSymbol
        {
            Kind = kind,
            Position = position
        }));

        StatusText = $"{PlanSymbol.PersianName(kind)} گذاشته شد.";
    }

    private void PlaceLabel(SKPoint cursor)
    {
        var position = SnapToStep(ToModel(cursor));
        var input = new TextInputDialog("متن پلان", "نام اتاق یا توضیح:") { Owner = this };
        if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.Value)) return;

        _history.Do(new AddPlanLabelCommand(_plan, new PlanLabel
        {
            Position = position,
            Text = input.Value.Trim()
        }));
    }

    /// <summary>رنگ فعال پالت را روی خط زیر نشانگر می‌گذارد.</summary>
    /// <remarks>
    /// متن‌ها عمداً رنگ نمی‌گیرند: نام اتاق باید همیشه خوانا بماند و رنگی کردنش
    /// کمکی به تفکیک نقشه نمی‌کند. اگر کاربر روی متن کلیک کند، از کنارش رد
    /// می‌شویم و خطِ زیرش را می‌گیریم.
    /// </remarks>
    private void PaintAt(SKPoint cursor)
    {
        foreach (var element in _plan.Elements)
        {
            var a = ToCanvas(element.Start);
            var b = ToCanvas(element.End);
            if (DistanceToSegment(cursor, a, b) > 7f) continue;

            // رنگ تکراری نباید یک گام بی‌اثر در پشته‌ی واگرد بگذارد.
            if (element.ColorHex == _color)
            {
                StatusText = $"این {PlanElement.PersianName(element.Kind)} از قبل همین رنگ است.";
                return;
            }

            _history.Do(new RecolorPlanElementCommand(element, element.ColorHex, _color));
            return;
        }
    }

    // ==================== جابه‌جایی ====================

    /// <summary>گرفتن متن یا جزء زیر نشانگر. متن اولویت دارد چون کوچک‌تر است.</summary>
    private void BeginDrag(SKPoint cursor)
    {
        _dragElement = null;
        _dragLabel = null;
        _dragSymbol = null;
        _dragMoved = false;
        _dragPressAt = cursor;

        // نماد پیش از خط گرفته می‌شود: کوچک است و معمولاً روی مسیر لوله نشسته،
        // پس اگر خط اول گرفته شود عملاً قابل جابه‌جایی نمی‌ماند — همان قاعده‌ای
        // که برچسب گره را بر گره اولویت داد.
        foreach (var symbol in _plan.Symbols)
            if (SKPoint.Distance(cursor, ToCanvas(symbol.Position)) <= 14f)
            {
                _dragSymbol = symbol;
                _dragFromStart = symbol.Position;
                return;
            }

        foreach (var label in _plan.Labels)
            if (SKPoint.Distance(cursor, ToCanvas(label.Position)) <= 14f)
            {
                _dragLabel = label;
                _dragFromStart = label.Position;
                return;
            }

        foreach (var element in _plan.Elements)
            if (DistanceToSegment(cursor, ToCanvas(element.Start), ToCanvas(element.End)) <= 7f)
            {
                _dragElement = element;
                _dragFromStart = element.Start;
                _dragFromEnd = element.End;
                return;
            }
    }

    /// <summary>کشیدن در حال انجام — مستقیم روی مدل، بدون ثبت در پشته‌ی واگرد.</summary>
    private void DragTo(SKPoint cursor)
    {
        if (!_dragMoved && SKPoint.Distance(cursor, _dragPressAt) < 3f) return;
        _dragMoved = true;

        // جابه‌جایی در فضای مدل حساب می‌شود نه پیکسل، تا در هر زوم یکسان بماند.
        var from = ToModel(_dragPressAt);
        var to = ToModel(cursor);
        double dx = to.X - from.X, dy = to.Y - from.Y;

        if (_dragSymbol is not null)
        {
            _dragSymbol.Position = SnapToStep(
                new Point2(_dragFromStart.X + dx, _dragFromStart.Y + dy));
        }
        else if (_dragLabel is not null)
        {
            _dragLabel.Position = SnapToStep(
                new Point2(_dragFromStart.X + dx, _dragFromStart.Y + dy));
        }
        else if (_dragElement is not null)
        {
            // هر دو سر با یک بردار حرکت می‌کنند تا طول و زاویه دست‌نخورده بماند.
            var s = SnapToStep(new Point2(_dragFromStart.X + dx, _dragFromStart.Y + dy));
            _dragElement.Start = s;
            _dragElement.End = new Point2(
                s.X + (_dragFromEnd.X - _dragFromStart.X),
                s.Y + (_dragFromEnd.Y - _dragFromStart.Y));
        }
        Canvas.InvalidateVisual();
    }

    /// <summary>
    /// پایان کشیدن. فرمان یک‌بار در انتها ثبت می‌شود، وگرنه هر حرکت ماوس یک
    /// گام واگرد می‌سازد و یک Ctrl+Z کار کاربر را برنمی‌گرداند.
    /// </summary>
    private void EndDrag()
    {
        if (_dragMoved && _dragSymbol is { } symbol)
        {
            var to = symbol.Position;
            symbol.Position = _dragFromStart;
            _history.Do(new MovePlanSymbolCommand(symbol, _dragFromStart, to));
        }
        else if (_dragMoved && _dragLabel is { } label)
        {
            var to = label.Position;
            label.Position = _dragFromStart;
            _history.Do(new MovePlanLabelCommand(label, _dragFromStart, to));
        }
        else if (_dragMoved && _dragElement is { } element)
        {
            var toStart = element.Start;
            var toEnd = element.End;
            element.Start = _dragFromStart;
            element.End = _dragFromEnd;
            _history.Do(new MovePlanElementCommand(
                element, _dragFromStart, _dragFromEnd, toStart, toEnd));
        }

        _dragElement = null;
        _dragLabel = null;
        _dragSymbol = null;
        _dragMoved = false;
    }

    private void OnMouseMoveCanvas(object sender, MouseEventArgs e)
    {
        var cursor = CursorOf(e);

        if (_panning)
        {
            var now = e.GetPosition(Canvas);
            _pan = new SKPoint(
                _panOrigin.X + (float)(now.X - _panStart.X),
                _panOrigin.Y + (float)(now.Y - _panStart.Y));
            Canvas.InvalidateVisual();
            return;
        }

        var model = ToModel(cursor);
        CursorText = $"X={model.X:0} Y={model.Y:0} cm";

        if (_tool == "backdrop")
        {
            if (_backdropDragging) BackdropDragTo(cursor);
            return;
        }

        if (_tool == "erase")
        {
            // دایره‌ی پاک‌کن باید همیشه دنبال نشانگر بیاید، حتی وقتی دکمه
            // پایین نیست؛ وگرنه کاربر نمی‌داند چه چیزی در بردش قرار می‌گیرد.
            if (_erasing) EraseUnder(cursor);
            _hasPreview = false;
            Canvas.InvalidateVisual();
            return;
        }

        if (_tool == "move")
        {
            if (_dragElement is not null || _dragLabel is not null || _dragSymbol is not null)
                DragTo(cursor);
            return;
        }

        if (_anchor is null || _tool == "label")
        {
            _hasPreview = false;
            return;
        }

        _preview = ResolvePoint(cursor, _anchor);
        _hasPreview = true;
        StatusText = $"طول: {_anchor.Value.DistanceTo(_preview):0} سانتی‌متر";
        Canvas.InvalidateVisual();
    }

    private void OnMouseUpCanvas(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            if (_tool == "move") EndDrag();
            else if (_tool == "erase") EndErase();
            else if (_tool == "backdrop") _backdropDragging = false;
            return;
        }

        if (e.ChangedButton != MouseButton.Middle) return;
        _panning = false;
        Canvas.ReleaseMouseCapture();
    }

    private void OnMouseWheelCanvas(object sender, MouseWheelEventArgs e)
    {
        var cursor = CursorOf(e);
        var before = ToModel(cursor);

        _scale = Math.Clamp(_scale * (e.Delta > 0 ? 1.1 : 1 / 1.1), 0.02, 6);

        var after = ToCanvas(before);
        _pan = new SKPoint(_pan.X + (cursor.X - after.X), _pan.Y + (cursor.Y - after.Y));
        Canvas.InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled && Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Escape)
        {
            CancelChain();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private void CancelChain()
    {
        _anchor = null;
        _hasPreview = false;
        Canvas.InvalidateVisual();
    }

    private SKPoint CursorOf(MouseEventArgs e)
    {
        var p = e.GetPosition(Canvas);
        return new SKPoint((float)p.X, (float)p.Y);
    }

    private static float DistanceToSegment(SKPoint p, SKPoint a, SKPoint b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6f) return SKPoint.Distance(p, a);

        float t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0f, 1f);
        return SKPoint.Distance(p, new SKPoint(a.X + t * dx, a.Y + t * dy));
    }

    // ==================== ترسیم ====================

    /// <summary>
    /// همانند بوم اصلی، همه چیز در DIP ترسیم می‌شود و بوم Skia به اندازه‌ی
    /// ضریب مقیاس نمایشگر بزرگ می‌شود. <c>ToCanvas</c> و <c>ToModel</c> با
    /// <see cref="Viewport"/> کار می‌کنند که DIP است؛ اگر با اندازه‌ی بافر
    /// ترسیم شود، روی نمایشگر ۱۲۵٪ یا ۱۵۰٪ نشانگر از دیوارها فاصله می‌گیرد.
    /// </summary>
    private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
    {
        var viewport = Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        var canvas = e.Surface.Canvas;
        canvas.Clear(new SKColor(0xFA, 0xFA, 0xFB));

        canvas.Save();
        canvas.Scale(e.Info.Width / viewport.Width, e.Info.Height / viewport.Height);

        // ترتیب عمدی است: تصویر روگرفت زیر همه‌چیز، بعد شبکه‌ی متریک، بعد
        // خطوط کشیده‌شده. اگر تصویر بالای شبکه بنشیند، مرجع اندازه‌گیری را
        // می‌پوشاند؛ اگر بالای خطوط بنشیند، کار خود کاربر را می‌پوشاند.
        DrawBackdrop(canvas);
        DrawGrid(canvas, viewport);
        _renderer.Render(canvas, _plan, ToCanvas);
        DrawPreview(canvas);
        DrawEraser(canvas);

        canvas.Restore();
    }

    /// <summary>
    /// تصویر پلان زیر بوم، برای روگرفت دیوارها و مسیر لوله.
    /// </summary>
    /// <remarks>
    /// با <c>Opacity</c> کم‌رنگ کشیده می‌شود تا خطوط تازه رویش خوانا بمانند.
    /// اگر تصویر با تمام قدرت کشیده شود، دیوارِ نازکِ تازه‌کشیده روی عکسِ
    /// پرجزئیات گم می‌شود و کاربر نمی‌فهمد کجا را کشیده و کجا نه.
    /// </remarks>
    private void DrawBackdrop(SKCanvas canvas)
    {
        if (_backdropImage is null || !_backdrop.Visible || !_backdrop.IsUsable) return;

        double halfW = _backdropImage.Width * _backdrop.CmPerPixel / 2.0;
        double halfH = _backdropImage.Height * _backdrop.CmPerPixel / 2.0;

        var topLeft = ToCanvas(new Point2(
            _backdrop.CenterXCm - halfW, _backdrop.CenterYCm - halfH));
        var bottomRight = ToCanvas(new Point2(
            _backdrop.CenterXCm + halfW, _backdrop.CenterYCm + halfH));

        byte alpha = (byte)Math.Clamp(_backdrop.Opacity * 255.0, 0, 255);

        using var paint = new SKPaint
        {
            // آلفای رنگِ قلم، تصویر را کم‌رنگ می‌کند؛ خودِ رنگ سفیدِ خنثی است.
            Color = SKColors.White.WithAlpha(alpha),
            FilterQuality = SKFilterQuality.Medium,
            IsAntialias = true
        };
        canvas.DrawImage(_backdropImage,
            new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y), paint);

        // کادر نازک دور تصویر: بدون آن، لبه‌ی عکسِ کم‌رنگ روی زمینه‌ی روشن
        // پیدا نیست و «جابه‌جایی تصویر» به حدس زدن تبدیل می‌شود.
        using var frame = new SKPaint
        {
            Color = new SKColor(0x99, 0xA5, 0xAD, 0xAA),
            StrokeWidth = 1,
            Style = SKPaintStyle.Stroke
        };
        canvas.DrawRect(
            new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y), frame);
    }

    /// <summary>دایره‌ی پاک‌کن زیر نشانگر — تنها راه فهمیدن بردِ آن پیش از کشیدن.</summary>
    private void DrawEraser(SKCanvas canvas)
    {
        if (_tool != "erase" || !Canvas.IsMouseOver) return;

        var p = Mouse.GetPosition(Canvas);

        using var ring = new SKPaint
        {
            Color = new SKColor(0xD3, 0x2F, 0x2F, 0xCC),
            StrokeWidth = 1.4f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };
        canvas.DrawCircle((float)p.X, (float)p.Y, EraserRadiusPx, ring);
    }

    /// <summary>شبکه‌ی مربعی — پلان برخلاف ایزومتریک، دستگاه مختصات متعامد دارد.</summary>
    private void DrawGrid(SKCanvas canvas, SKSize viewport)
    {
        using var paint = new SKPaint
        {
            Color = new SKColor(0xE4, 0xE7, 0xEA),
            StrokeWidth = 1,
            Style = SKPaintStyle.Stroke
        };

        const double spacing = 100;   // یک متر
        double stepPx = spacing * _scale;
        if (stepPx < 4) return;       // در زوم کم، شبکه فقط شلوغی است

        var origin = ToCanvas(Point2.Zero);
        for (double x = origin.X % stepPx; x < viewport.Width; x += stepPx)
            canvas.DrawLine((float)x, 0, (float)x, viewport.Height, paint);
        for (double y = origin.Y % stepPx; y < viewport.Height; y += stepPx)
            canvas.DrawLine(0, (float)y, viewport.Width, (float)y, paint);
    }

    private void DrawPreview(SKCanvas canvas)
    {
        if (_anchor is null) return;

        var a = ToCanvas(_anchor.Value);

        using var dot = new SKPaint
        { Color = SKColors.DodgerBlue, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawCircle(a, 4f, dot);

        if (!_hasPreview) return;

        var b = ToCanvas(_preview);
        using var dash = SKPathEffect.CreateDash([6f, 4f], 0);
        using var line = new SKPaint
        {
            Color = new SKColor(0x22, 0x88, 0xCC, 0xCC),
            StrokeWidth = 2f,
            Style = SKPaintStyle.Stroke,
            PathEffect = dash,
            IsAntialias = true
        };
        canvas.DrawLine(a, b, line);

        double length = _anchor.Value.DistanceTo(_preview);
        if (length < 1) return;

        using var label = new SKPaint
        {
            Color = new SKColor(0x11, 0x55, 0x88),
            TextSize = 12,
            TextAlign = SKTextAlign.Center,
            IsAntialias = true
        };
        canvas.DrawText($"{length:0}", (a.X + b.X) / 2, (a.Y + b.Y) / 2 - 6, label);
    }

    // ==================== فرمان‌ها ====================

    private void OnUndo(object sender, ExecutedRoutedEventArgs e) { _history.Undo(); CancelChain(); }
    private void OnRedo(object sender, ExecutedRoutedEventArgs e) { _history.Redo(); CancelChain(); }
    private void OnCanUndo(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = _history.CanUndo;
    private void OnCanRedo(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = _history.CanRedo;

    private void OnClearAll(object sender, RoutedEventArgs e)
    {
        if (_plan.IsEmpty) return;
        if (MessageBox.Show("کل پلان پاک شود؟", "GasISO",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return;

        // یک فرمان مرکب، نه ده‌ها فرمان جدا: پیش‌تر هر جزء یک گام در پشته
        // می‌گذاشت و «واگرد» فقط آخرین خط را برمی‌گرداند، در حالی که کاربر
        // انتظار داشت کل پاک کردن برگردد.
        var steps = _plan.Elements
            .Select(e => (IUndoableCommand)new DeletePlanElementCommand(_plan, e))
            .Concat(_plan.Labels
                .Select(l => (IUndoableCommand)new DeletePlanLabelCommand(_plan, l)))
            .Concat(_plan.Symbols
                .Select(y => (IUndoableCommand)new DeletePlanSymbolCommand(_plan, y)))
            .ToList();

        _history.Do(new CompositeCommand("پاک کردن همه", steps));
        CancelChain();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    // ==================== اطلاع‌رسانی ====================

    private string _statusText = "";
    private string _cursorText = "";

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string CursorText { get => _cursorText; private set => Set(ref _cursorText, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
