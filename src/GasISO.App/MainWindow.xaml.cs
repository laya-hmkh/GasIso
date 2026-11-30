using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GasISO.App.Diagnostics;
using GasISO.App.Dialogs;
using GasISO.App.Export;
using GasISO.App.Licensing;
using GasISO.App.Localization;
using GasISO.App.Rendering;
using GasISO.App.Tools;
using GasISO.Domain.Commands;
using GasISO.Domain.Licensing;
using LicenseException = GasISO.Domain.Licensing.LicenseException;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using GasISO.Domain.Sizing;
using Microsoft.Win32;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using Serilog;

namespace GasISO.App;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly IsoCanvasRenderer _renderer = new();
    private readonly UndoRedoStack _history = new();
    private readonly GasNetwork _network = new();

    private readonly SelectTool _selectTool = new()
    {
        // Shift گره را در راستای قائم می‌برد؛ بدون آن در صفحه‌ی افقی جاری.
        VerticalModifier = () => (Keyboard.Modifiers & ModifierKeys.Shift) != 0
    };
    private readonly PipeTool _pipeTool = new();

    private ToolContext _ctx = null!;
    private ITool _tool = null!;
    private SizingEngine? _engine;
    private IReadOnlyList<ConsumerType> _consumers = [];
    private IReadOnlyList<PipeSize> _sizes = [];

    private ProjectMetadata _metadata = new();
    private BuildingPlan _plan = new();
    private string? _currentPath;

    private readonly ContractorInfo _contractor;
    private readonly ContractorDirectory _contractorDirectory;

    /// <summary>«مهرهای من» — مهر بازرس و اتحادیه‌ی این رایانه.</summary>
    private readonly OwnStampBook _ownStamps;
    private readonly PersianText _persian = new();
    private readonly SheetExporter _exporter;

    /// <summary>لایسنس — تنها مرجع «قابل ویرایش است؟» و «خروجی مجاز است؟».</summary>
    private readonly LicenseService _license;

    /// <summary>
    /// دلیل فقط‌خواندنی بودن سند جاری، یا <c>null</c> اگر قابل ویرایش است. فارسی —
    /// برای دیالوگ‌ها، که همیشه فارسی‌اند.
    /// </summary>
    private string? _readOnlyReason;

    /// <summary>همان دلیل به زبان جاری رابط — برای نوار بالای بوم و نوار وضعیت.</summary>
    private string? _readOnlyBanner;

    /// <summary>مشخصات مجری در تنظیمات کاربر ذخیره می‌شود، نه در فایل نقشه.</summary>
    private static string ContractorPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "contractor.json");

    /// <summary>مهرهای بازرس و اتحادیه‌ی این رایانه.</summary>
    private static string OwnStampsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "my-stamps.json");

    /// <summary>دفترچه‌ی شرکت‌های مجری — چند شرکت، قابل بازیابی با کد.</summary>
    private static string ContractorDirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "contractors.json");

    /// <summary>عمق تاریخچه در لحظه‌ی آخرین ذخیره — مبنای تشخیص تغییر ذخیره‌نشده.</summary>
    private int _savedUndoDepth;

    private readonly RecoveryStore _recovery = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GasISO", "recovery"));

    private readonly DispatcherTimer _autoSaveTimer = new();

    /// <summary>عمق تاریخچه در آخرین ذخیره‌ی خودکار — تا وضعیت بدون تغییر دوباره نوشته نشود.</summary>
    private int _autoSavedDepth;

    /// <summary>
    /// شمارنده‌ی تغییرهایی که <b>از پشته‌ی واگرد عبور نمی‌کنند</b> — مشخصات پروژه،
    /// جدول اتصالات، ویرایشگر پلان، و سندِ بازیابی‌شده.
    /// </summary>
    /// <remarks>
    /// <b>چرا لازم شد:</b> «تغییر ذخیره‌نشده» فقط با <c>_history.Depth</c> سنجیده
    /// می‌شد و این سه دیالوگ عمق تاریخچه را تکان نمی‌دهند. برای <c>IsDirty</c>
    /// با گذاشتن <c>_savedUndoDepth = -1</c> دور زده شده بود، ولی
    /// <see cref="AutoSave"/> شرط دومی هم دارد — <c>Depth == _autoSavedDepth</c> —
    /// که همچنان برقرار می‌ماند و <b>ذخیره‌ی خودکار را رد می‌کرد</b>.
    /// <para>
    /// نتیجه‌اش این بود: کاربر نقشه را می‌کشید (ذخیره‌ی خودکار در عمق N)، بعد
    /// بیست دقیقه کادر عنوان و تصاویر و پلان را پر می‌کرد، و اگر برق می‌رفت
    /// فایل بازیابی <b>همان نسخه‌ی پیش از کادر عنوان</b> بود. کرش مدیریت‌شده را
    /// <c>CrashHandler</c> نجات می‌داد (چون فقط <c>IsDirty</c> را می‌بیند)، ولی
    /// قطع برق و بسته شدن ناگهانی را نه.
    /// </para>
    /// <para>
    /// حالا هر دو سنجه یک الگو دارند: «آنچه روی دیسک است» با «آنچه در حافظه
    /// است» مقایسه می‌شود، و هر دو منبعِ تغییر شمرده می‌شوند.
    /// </para>
    /// </remarks>
    private int _metadataRevision;
    private int _savedMetadataRevision;
    private int _autoSavedMetadataRevision;

    /// <summary>
    /// ثبت تغییری که از پشته‌ی واگرد نمی‌گذرد، تا سند «ذخیره‌نشده» شمرده شود
    /// و ذخیره‌ی خودکار هم آن را ببیند.
    /// </summary>
    private void MarkMetadataChanged()
    {
        _metadataRevision++;
        UpdateTitle();
    }

    /// <summary>آخرین L محاسبه‌شده — مبنای اعتبارسنجی سایز دستی.</summary>
    private double _lastLengthM;

    /// <summary>
    /// اخطارهای آخرین سایزبندی (شاخه‌ی جدا، حلقه، لوله‌ی پربار، …) — همان‌هایی که
    /// نوار وضعیت می‌گوید، برای پرسیدن دوباره پیش از خروجی.
    /// </summary>
    private List<string> _sizingWarnings = [];

    /// <summary>هنگام پرکردن برنامه‌ای کنترل‌ها، رویداد تغییر نباید فرمان بسازد.</summary>
    private bool _syncingUi;

    // وضعیت جابه‌جایی بوم با دکمه‌ی وسط ماوس
    private bool _panning;
    private Point _panStart;
    private SKPoint _panOrigin;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        LoadReferenceData();

        _contractor = ContractorInfo.Load(ContractorPath);
        _contractorDirectory = ContractorDirectory.Load(ContractorDirectoryPath);
        _ownStamps = OwnStampBook.Load(OwnStampsPath);
        _exporter = new SheetExporter(new SheetRenderer(_persian));

        _license = new LicenseService();
        // سند خالیِ آغازین زیر لایسنس ساخته شده — وگرنه «پیش از لایسنس» شمرده
        // و فقط‌خواندنی باز می‌شد.
        _metadata.CreatedUnderCustomer = _license.Status.License?.CustomerId;

        _ctx = new ToolContext(_network, _renderer, _history, new HitTester(_renderer))
        {
            Invalidate = () => Canvas.InvalidateVisual(),
            SetStatus = s => StatusText = s,
            Resize = ResizeNetwork,
            CanEdit = () => _readOnlyReason is null,
            ReadOnlyReason = () => _readOnlyBanner
        };

        // پس از آماده شدن _ctx و داده‌ها، تا ApplyLanguage به چیز نساخته دست نزند.
        ApplyLanguage();
        Loc.Current.PropertyChanged += (_, _) => ApplyLanguage();

        SetTool(_selectTool);
        UpdateLicenseState();

        _history.Changed += (_, _) =>
        {
            CommandManager.InvalidateRequerySuggested();
            UpdateTitle();
            UpdateLicenseText();   // درصد تغییر نقشه‌ی ثبت‌شده، زنده
            Canvas.InvalidateVisual();
        };

        UpdateTitle();

#if DEBUG
        TestCrashItem.Visibility = Visibility.Visible;
#endif

        _autoSaveTimer.Interval = TimeSpan.FromSeconds(RecoveryStore.IntervalSeconds);
        _autoSaveTimer.Tick += (_, _) => AutoSave();
        _autoSaveTimer.Start();

        // در خطای مهلک، گیرنده‌ی خطا پیش از هر پیامی کار کاربر را نجات می‌دهد.
        if (Application.Current is App app)
            app.CrashHandler.EmergencySave = () =>
                IsDirty && _recovery.TrySave(BuildDocument(), _currentPath);

        // بررسی بازیابی پس از نمایش پنجره، تا پیام صاحب درست داشته باشد.
        Loaded += (_, _) => OnFirstShown();
    }

    // ==================== ذخیره‌ی خودکار ====================

    /// <summary>
    /// نوشتن وضعیت جاری در فایل بازیابی. فقط وقتی چیزی از آخرین بار عوض شده باشد.
    /// </summary>
    private void AutoSave()
    {
        // هر دو منبع تغییر سنجیده می‌شوند: پشته‌ی واگرد، و تغییرهایی که از آن
        // عبور نمی‌کنند (کادر عنوان، اتصالات، پلان).
        if (!IsDirty) return;
        if (_history.Depth == _autoSavedDepth &&
            _metadataRevision == _autoSavedMetadataRevision) return;

        var document = BuildDocument();
        if (_recovery.TrySave(document, _currentPath))
        {
            _autoSavedDepth = _history.Depth;
            _autoSavedMetadataRevision = _metadataRevision;
            StatusText = Loc.T("Status.AutoSaved", $"{DateTime.Now:HH:mm}");
        }
        else
        {
            StatusText = Loc.T("Status.AutoSaveFailed");
        }
    }

    /// <summary>
    /// کارهای پس از نمایش پنجره: اول فایلی که با دوبار کلیک باز شده،
    /// وگرنه بررسی نقشه‌ی بازیابی‌شده.
    /// </summary>
    /// <remarks>
    /// ترتیب مهم است — اگر کاربر عمداً فایلی را باز کرده، پرسیدن درباره‌ی
    /// بازیابی جلسه‌ی قبل گیج‌کننده است و روی خواسته‌اش را می‌پوشاند.
    /// </remarks>
    private void OnFirstShown()
    {
        if (Application.Current is App { StartupFile: { } path })
            LoadFile(path);
        else
            OfferRecovery();

        // پس از باز شدن فایل یا بازیابی، تا کاربر اول کارش را ببیند. بدون لایسنس
        // فعال، برنامه در حالت نمایش است و باید بداند چرا و چه باید بکند.
        if (!_license.LicenseAllowsEditing) ShowLicenseWindow();
    }

    /// <summary>بارگذاری یک نقشه از مسیر داده‌شده.</summary>
    private void LoadFile(string path)
    {
        try
        {
            AdoptDocument(GisoFile.Load(path, _sizes));
            _currentPath = path;
            UpdateTitle();
            Log.Information("Opened from command line {Path}", path);
            StatusText = Loc.T("Status.Opened", Path.GetFileName(path));
        }
        catch (GisoFileException ex)
        {
            Log.Warning(ex, "Command-line open failed for {Path}", path);
            Msg.Show(ex.Message, "باز کردن نقشه",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// اگر از جلسه‌ی قبل نقشه‌ی بازیابی‌شده‌ای مانده باشد، پیشنهاد بازگردانی می‌دهد.
    /// وجود این فایل یعنی برنامه بار قبل سالم بسته نشده است.
    /// </summary>
    private void OfferRecovery()
    {
        if (!_recovery.TryPeek(out var info)) return;

        var when = info.SavedAtUtc.ToLocalTime();
        var answer = Msg.Show(
            $"به‌نظر می‌رسد برنامه بار قبل درست بسته نشده است.\n\n" +
            $"نقشه: {info.DisplayName}\n" +
            $"آخرین ذخیره‌ی خودکار: {when:yyyy/MM/dd HH:mm}\n\n" +
            "این نسخه بازیابی شود؟",
            "بازیابی نقشه", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            _recovery.Clear();
            return;
        }

        try
        {
            var document = _recovery.Load(_sizes);
            AdoptDocument(document);

            // مسیر اصلی نگه داشته می‌شود تا Ctrl+S همان‌جا بنویسد،
            // ولی سند «تغییرکرده» می‌ماند چون روی دیسک ذخیره نشده است.
            _currentPath = info.OriginalPath;
            MarkMetadataChanged();

            Log.Information("Recovered autosave from {When}", info.SavedAtUtc);
            StatusText = Loc.T("Status.Recovered");
        }
        catch (GisoFileException ex)
        {
            Msg.Show($"بازیابی ناموفق بود.\n{ex.Message}", "GasISO",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            _recovery.Clear();
        }
    }

    /// <summary>
    /// اعمال زبان جاری: جهت چیدمان، عنوان پنجره و فهرست‌هایی که متن ترجمه‌شده دارند.
    /// </summary>
    private void ApplyLanguage()
    {
        FlowDirection = Loc.Current.FlowDirection;
        LangPersian.IsChecked = Loc.Current.IsPersian;
        LangEnglish.IsChecked = !Loc.Current.IsPersian;

        // فهرست‌ها متن ثابت دارند و باید دوباره ساخته شوند.
        RepopulateLocalizedLists();

        UpdateTitle();
        SetAnchor(_anchor);
        SetDirectionLabel();
        if (_tool is not null)
        {
            ToolHint = Loc.T(_tool.HintKey);
            // پیام گذرای نوار وضعیت هم به زبان تازه، وگرنه «ابزار: انتخاب» در رابط انگلیسی می‌ماند.
            StatusText = Loc.T("Status.Tool", Loc.T(_tool.NameKey));
        }
        ResizeNetwork();
        SyncSelectionToUi();
        UpdateLicenseState();
    }

    // ==================== داده‌های مرجع ====================

    private void LoadReferenceData()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        try
        {
            var table = SizingDataLoader.LoadCapacityTable(dataDir);
            _engine = new SizingEngine(table);
            _sizes = table.Sizes;
            _consumers = SizingDataLoader.LoadConsumers(dataDir);
            // کد رنگ سایزها جدول جداگانه‌ای ندارد: خودِ PipeSize با متراژ به
            // رندرر می‌رسد، پس نوار رنگ و ترتیب هر دو از یک منبع می‌آیند.
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Reference data failed to load from {Dir}", dataDir);
            Msg.Show($"بارگذاری داده‌های مرجع ناموفق بود.\n{ex.Message}",
                "GasISO", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// ساخت دوباره‌ی فهرست‌هایی که متنشان ترجمه می‌شود.
    /// انتخاب جاری حفظ می‌شود تا تعویض زبان کار کاربر را به هم نریزد.
    /// </summary>
    private void RepopulateLocalizedLists()
    {
        _syncingUi = true;
        try
        {
            var kind = (NodeKindBox.SelectedItem as ComboBoxItem)?.Tag;
            var consumer = (ConsumerBox.SelectedItem as ComboBoxItem)?.Tag;
            var size = (PipeSizeBox.SelectedItem as ComboBoxItem)?.Tag;

            NodeKindBox.Items.Clear();
            foreach (var k in Enum.GetValues<NodeKind>())
                NodeKindBox.Items.Add(new ComboBoxItem { Content = KindName(k), Tag = k });

            ConsumerBox.Items.Clear();
            ConsumerBox.Items.Add(new ComboBoxItem
            { Content = Loc.T("Consumer.None"), Tag = null });
            // کد استاندارد اول می‌آید — همان چیزی که روی نقشه کنار گره نوشته می‌شود.
            foreach (var c in _consumers)
                ConsumerBox.Items.Add(new ComboBoxItem
                { Content = $"{c.Code} — {c.NameFa} ({c.Demand})", Tag = c });

            PipeSizeBox.Items.Clear();
            PipeSizeBox.Items.Add(new ComboBoxItem
            { Content = Loc.T("Size.Auto"), Tag = null });
            foreach (var s in _sizes)
                PipeSizeBox.Items.Add(new ComboBoxItem { Content = s.Key, Tag = s });

            SelectByTag(NodeKindBox, kind);
            SelectByTag(ConsumerBox, consumer);
            SelectByTag(PipeSizeBox, size);
        }
        finally
        {
            _syncingUi = false;
        }
    }

    private static string KindName(NodeKind kind) => Loc.T("NodeKind." + kind);

    // ==================== سایزبندی ====================

    /// <summary>پس از هر تغییر، کل شبکه دوباره سایزبندی می‌شود.</summary>
    private void ResizeNetwork()
    {
        if (_engine is null) return;

        if (_network.ServiceInlet is null || _network.Pipes.Count == 0)
        {
            InvalidateSizes(Loc.T("Status.NetworkIncomplete"));
            return;
        }

        // بدون مصرف‌کننده، L و Q هر دو صفر می‌شوند و سایزبندی معنا ندارد.
        if (!_network.Nodes.Any(n => n.Kind == NodeKind.Consumer))
        {
            InvalidateSizes(Loc.T("Status.NoConsumer"));
            return;
        }

        try
        {
            var result = _engine.SizeNetwork(_network);
            _lastLengthM = result.LongestRunM;

            // شاخه‌ی جدا افتاده از علمک بی‌صدا بار صفر می‌گیرد و کوچک‌ترین سایز
            // را برمی‌دارد. بدون این اخطار، نقشه سایزخورده به نظر می‌رسد ولی نیست.
            int orphans = _network.NodesDisconnectedFromInlet().Count;

            // هر سه اخطار یک الگو دارند: چیزی که نقشه را نامعتبر می‌کند ولی با
            // چشم دیده نمی‌شود، باید در نوار وضعیت گفته شود.
            // چند علمک پیش از «گره جدا افتاده» می‌آید: وقتی دو علمک هست، شاخه‌ی
            // دومی جدا افتاده شمرده می‌شود و اخطار کلی، کاربر را دنبال گره‌ی
            // سرگردانی می‌فرستد که وجود ندارد. علت واقعی باید اول گفته شود.
            int inlets = _network.ServiceInletCount;

            var warnings = new List<string>();
            if (!result.HasMeter) warnings.Add(Loc.T("Status.NoMeterWarning"));
            if (inlets > 1) warnings.Add(Loc.T("Status.MultipleInlets", $"{inlets}"));
            if (orphans > 0) warnings.Add(Loc.T("Status.DisconnectedNodes", $"{orphans}"));
            if (result.CyclePipeCount > 0)
                warnings.Add(Loc.T("Status.NetworkHasCycle", $"{result.CyclePipeCount}"));
            // لوله‌ی پربار بی‌سایز مانده و خط‌چین خاکستری کشیده می‌شود؛
            // بدون این جمله، کاربر فقط یک خط بی‌رنگ می‌بیند و علتش را نمی‌داند.
            if (result.OverloadedPipeCount > 0)
                warnings.Add(Loc.T("Status.OverloadedPipes", $"{result.OverloadedPipeCount}"));

            _sizingWarnings = warnings;
            SizingSummary = string.Join("  ·  ",
                warnings.Prepend(Loc.T("Status.Sizing", $"{result.LongestRunM:0.##}")));
        }
        catch (SizingException ex)
        {
            InvalidateSizes(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            InvalidateSizes(ex.Message);
        }
    }

    /// <summary>
    /// پاک کردن سایزهای محاسبه‌شده وقتی سایزبندی معتبر نیست.
    /// رنگ لوله باید همیشه نمایانگر یک محاسبه‌ی معتبر باشد، نه نتیجه‌ی کهنه.
    /// </summary>
    private void InvalidateSizes(string reason)
    {
        foreach (var pipe in _network.Pipes)
        {
            pipe.ComputedSize = null;
            pipe.CumulativeDemand = 0;
        }
        _lastLengthM = 0;
        _sizingWarnings = [reason];
        SizingSummary = reason;
    }

    // ==================== ابزارها ====================

    private void SetTool(ITool tool)
    {
        _tool?.Deactivate(_ctx);
        _tool = tool;
        _tool.Activate(_ctx);
        ToolHint = Loc.T(tool.HintKey);
        StatusText = Loc.T("Status.Tool", Loc.T(tool.NameKey));
        Canvas.InvalidateVisual();
    }

    private void OnToolChanged(object sender, RoutedEventArgs e)
    {
        if (_ctx is null || sender is not RadioButton { Tag: string tag }) return;
        SetTool(tag == "pipe" ? _pipeTool : _selectTool);
    }

    // ==================== ورودی بوم ====================

    private SKPoint CursorOf(MouseEventArgs e)
    {
        var p = e.GetPosition(Canvas);
        return new SKPoint((float)p.X, (float)p.Y);
    }

    /// <summary>
    /// اندازه‌ی بوم در DIP — همان فضایی که <see cref="CursorOf"/>،
    /// آزمون برخورد و <see cref="OnPaintSurface"/> همگی در آن کار می‌کنند.
    /// </summary>
    private SKSize ViewportSize =>
        new((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        Canvas.Focus();
        _ctx.Viewport = ViewportSize;

        if (e.ChangedButton == MouseButton.Middle)
        {
            _panning = true;
            _panStart = e.GetPosition(Canvas);
            _panOrigin = _renderer.PanOffset;
            Canvas.CaptureMouse();
            return;
        }

        if (e.ChangedButton == MouseButton.Right)
        {
            _tool.OnRightClick(_ctx);
            return;
        }

        if (e.ChangedButton == MouseButton.Left)
        {
            _tool.OnMouseDown(_ctx, CursorOf(e));
            SyncSelectionToUi();
        }
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        _ctx.Viewport = ViewportSize;

        if (_panning)
        {
            var now = e.GetPosition(Canvas);
            _renderer.PanOffset = new SKPoint(
                _panOrigin.X + (float)(now.X - _panStart.X),
                _panOrigin.Y + (float)(now.Y - _panStart.Y));
            Canvas.InvalidateVisual();
            return;
        }

        var model = _renderer.ToModel(CursorOf(e), ViewportSize);
        CursorText = $"X={model.X:0} Y={model.Y:0} Z={model.Z:0} cm";

        _tool.OnMouseMove(_ctx, CursorOf(e));
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _panning = false;
            Canvas.ReleaseMouseCapture();
            return;
        }

        if (e.ChangedButton != MouseButton.Left) return;

        _ctx.Viewport = ViewportSize;
        _tool.OnMouseUp(_ctx, CursorOf(e));
        SyncSelectionToUi();
    }

    /// <summary>زوم حول موقعیت نشانگر.</summary>
    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var cursor = CursorOf(e);
        var before = _renderer.ToModel(cursor, ViewportSize);

        double factor = e.Delta > 0 ? 1.1 : 1 / 1.1;
        _renderer.Scale = Math.Clamp(_renderer.Scale * factor, ViewState.MinScale, ViewState.MaxScale);

        // نقطه‌ی زیر نشانگر باید ثابت بماند
        var after = _renderer.ToScreen(before, ViewportSize);
        _renderer.PanOffset = new SKPoint(
            _renderer.PanOffset.X + (cursor.X - after.X),
            _renderer.PanOffset.Y + (cursor.Y - after.Y));

        Canvas.InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // میان‌برهای تک‌حرفی نباید با Ctrl+S / Ctrl+N و مانند آن‌ها تداخل کنند.
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None)
        {
            base.OnKeyDown(e);
            return;
        }

        // ...و نباید هنگام تایپ در کادر متنی هم شلیک کنند.
        //
        // WPF کلیدهای حرفی را برای TextBox به‌عنوان «مدیریت‌شده» علامت نمی‌زند، پس
        // رویداد تا اینجا بالا می‌آید. آزمون واقعی نشان داد S و P و F و Esc در حالی
        // که فوکوس روی «کادر طول» است شلیک می‌کنند: ابزار عوض می‌شود یا نما به کل
        // نقشه می‌پرد، وسط تایپ کردن یک عدد. (Delete خطری ندارد؛ خودِ TextBox
        // می‌بلعدش، وگرنه گره‌ی انتخاب‌شده حذف می‌شد.)
        //
        // با صفحه‌کلید فارسی هم همین است: e.Key همچنان Key.S است، هر حرفی که
        // روی صفحه چاپ شود.
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)
        {
            base.OnKeyDown(e);
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                _tool.OnCancel(_ctx);
                SyncSelectionToUi();
                e.Handled = true;
                break;

            case Key.Delete:
                DeleteSelection();
                e.Handled = true;
                break;

            case Key.F:
                ZoomExtents();
                e.Handled = true;
                break;

            case Key.S:
                ToolSelect.IsChecked = true;
                e.Handled = true;
                break;

            case Key.P:
                ToolPipe.IsChecked = true;
                e.Handled = true;
                break;
        }
        base.OnKeyDown(e);
    }

    // ==================== ترسیم ====================

    /// <summary>
    /// <b>همه‌ی مختصات بوم در واحد مستقل از دستگاه (DIP) است، نه پیکسل دستگاه.</b>
    /// </summary>
    /// <remarks>
    /// <c>SKElement</c> روی نمایشگر با مقیاس بالا بافری به اندازه‌ی <b>پیکسل
    /// دستگاه</b> می‌سازد (روی ۱۵۰٪ یعنی ۱٫۵ برابر)، ولی WPF مختصات ماوس را
    /// همیشه در DIP می‌دهد. اگر با اندازه‌ی بافر ترسیم کنیم و با DIP آزمون
    /// برخورد بگیریم، تصویر و فضای کلیک با ضریب مقیاس نمایشگر از هم واگرا
    /// می‌شوند و خطا هرچه از مرکز بوم دورتر شویم بزرگ‌تر می‌شود.
    /// <para>
    /// راه‌حل: بوم Skia را به اندازه‌ی همان ضریب بزرگ می‌کنیم و بعد با مختصات
    /// DIP ترسیم می‌کنیم. تصویر همچنان با تفکیک کامل دستگاه رندر می‌شود (چون
    /// برداری است)، ولی همه‌ی محاسبات — ماوس، ابزارها، <c>PanOffset</c> و
    /// <c>Scale</c> ذخیره‌شده در <c>.giso</c> — در یک فضای مستقل از دستگاه
    /// می‌مانند و فایل بین دو رایانه با مقیاس متفاوت جابه‌جا می‌شود.
    /// </para>
    /// </remarks>
    private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
    {
        var viewport = ViewportSize;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        _ctx.Viewport = viewport;

        _renderer.SelectedNode = _ctx.Selection.Node;
        _renderer.SelectedPipe = _ctx.Selection.Pipe;
        _renderer.HoverNode = _ctx.Hover.Node;
        _renderer.HoverPipe = _ctx.Hover.Pipe;

        var canvas = e.Surface.Canvas;
        canvas.Save();
        // نسبت واقعی بافر به DIP گرفته می‌شود نه عدد DPI، تا گِرد کردنِ داخلی
        // SKElement هنگام ساخت بافر دقیقاً جبران شود.
        canvas.Scale(e.Info.Width / viewport.Width, e.Info.Height / viewport.Height);

        _renderer.Render(canvas, viewport, _network);
        _tool.DrawPreview(_ctx, canvas);

        canvas.Restore();
    }

    // ==================== عملیات ویرایش ====================

    private void DeleteSelection()
    {
        if (_ctx.Selection.Node is { } node)
            _ctx.Do(new DeleteNodeCommand(_network, node));
        else if (_ctx.Selection.Pipe is { } pipe)
            _ctx.Do(new DeletePipeCommand(_network, pipe));
        else
            return;

        _ctx.Selection = HitResult.None;
        SyncSelectionToUi();
    }

    private void OnDeleteSelection(object sender, RoutedEventArgs e) => DeleteSelection();

    private void OnNodeKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingUi) return;
        if (_ctx?.Selection.Node is not { } node) return;
        if (NodeKindBox.SelectedItem is not ComboBoxItem { Tag: NodeKind kind }) return;
        if (node.Kind == kind) return;

        var consumer = kind == NodeKind.Consumer ? node.Consumer : null;

        // فهرست برچسب‌ها یک مرجع دارد: NodeTags. سه جای مستقل برچسب می‌سازند و
        // دو جا آن را می‌کشند؛ کپی محلی یعنی روزی یکی‌شان عقب می‌ماند.
        _ctx.Do(new SetNodeKindCommand(
            node, kind, consumer, NodeTags.DefaultFor(kind, consumer)));
        SyncSelectionToUi();
    }

    private void OnConsumerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingUi) return;
        if (_ctx?.Selection.Node is not { } node) return;
        if (ConsumerBox.SelectedItem is not ComboBoxItem item) return;

        var consumer = item.Tag as ConsumerType;
        if (ReferenceEquals(node.Consumer, consumer)) return;

        var kind = consumer is null ? NodeKind.Junction : NodeKind.Consumer;
        _ctx.Do(new SetNodeKindCommand(
            node, kind, consumer, NodeTags.DefaultFor(kind, consumer)));
        SyncSelectionToUi();
    }

    /// <summary>
    /// تعیین سایز دستی لوله. اگر سایز انتخابی کافی نباشد هشدار داده می‌شود،
    /// ولی جلوی کاربر گرفته نمی‌شود — تصمیم نهایی با مهندس است.
    /// </summary>
    private void OnPipeSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingUi) return;
        if (_ctx?.Selection.Pipe is not { } pipe) return;
        if (PipeSizeBox.SelectedItem is not ComboBoxItem item) return;

        var chosen = item.Tag as PipeSize;
        if (ReferenceEquals(pipe.OverrideSize, chosen)) return;

        _ctx.Do(new SetPipeSizeCommand(pipe, chosen));
        SyncSelectionToUi();
    }

    /// <summary>نمایش هشدار در صورت ناکافی بودن سایز دستی.</summary>
    private void UpdatePipeSizeNote(Pipe pipe)
    {
        string? problem = null;

        if (pipe.OverrideSize is { } manual && _engine is not null && _lastLengthM > 0)
            problem = _engine.Validate(_lastLengthM, pipe, manual);

        if (problem is null)
        {
            PipeSizeNote.Visibility = Visibility.Collapsed;
            return;
        }

        PipeSizeNote.Text = "! " + problem;
        PipeSizeNote.Visibility = Visibility.Visible;
    }

    /// <summary>همگام‌سازی نوار ابزار و پنل خصوصیات با انتخاب جاری.</summary>
    private void SyncSelectionToUi()
    {
        var node = _ctx.Selection.Node;
        var pipe = _ctx.Selection.Pipe;

        // گره‌ی انتخاب‌شده نقطه‌ی شروع ترسیم دقیق هم می‌شود. پیش‌تر این دو جدا بودند:
        // کاربر گره را انتخاب می‌کرد، «افزودن لوله» می‌زد و لوله از مبدأ ساخته می‌شد —
        // شاخه‌ای جدا افتاده که سایزبندی را خراب می‌کرد.
        if (node is not null && node != _anchor && _network.Nodes.Contains(node))
            SetAnchor(node);

        // پرکردن برنامه‌ای کنترل‌ها نباید رویداد تغییر را به فرمان تبدیل کند.
        _syncingUi = true;

        NodeKindBox.IsEnabled = node is not null && _readOnlyReason is null;
        ConsumerBox.IsEnabled = node is not null && _readOnlyReason is null;
        PipeSizeBox.IsEnabled = _readOnlyReason is null;
        PipeSizePanel.Visibility = pipe is not null ? Visibility.Visible : Visibility.Collapsed;

        if (pipe is not null)
        {
            SelectByTag(PipeSizeBox, pipe.OverrideSize);
            UpdatePipeSizeNote(pipe);
        }

        if (node is null)
        {
            // بی‌گره، کادرها خالی می‌مانند — نه مقدار گره‌ی قبلی (حتی از نقشه‌ی قبلی)،
            // که به نظر می‌رسید به چیزی روی بوم مربوط است.
            NodeKindBox.SelectedIndex = -1;
            ConsumerBox.SelectedIndex = -1;
        }

        if (node is not null)
        {
            SelectByTag(NodeKindBox, node.Kind);
            SelectByTag(ConsumerBox, node.Consumer);

            SelectionInfo =
                $"{Loc.T("Prop.Node")}: {KindName(node.Kind)}\n" +
                $"{Loc.T("Prop.Position")}: X={node.Position.X:0}  " +
                $"Y={node.Position.Y:0}  Z={node.Position.Z:0} cm\n" +
                (node.Consumer is null
                    ? ""
                    : $"{Loc.T("Prop.Consumption")}: {node.Consumer.Demand} m³/h\n") +
                $"{Loc.T("Prop.ConnectedPipes")}: {_network.PipesAt(node).Count()}";
        }
        else if (pipe is not null)
        {
            SelectionInfo =
                $"{Loc.T("Prop.Pipe")}\n" +
                $"{Loc.T("Prop.Length")}: {pipe.LengthCm:0} cm\n" +
                $"{Loc.T("Prop.Demand")}: {pipe.CumulativeDemand:0.##} m³/h\n" +
                $"{Loc.T("Prop.Size")}: {pipe.EffectiveSize?.Key ?? "—"}" +
                (pipe.OverrideSize is not null
                    ? "  (" + Loc.T("Prop.Manual", pipe.ComputedSize?.Key ?? "—") + ")"
                    : "  (" + Loc.T("Prop.Automatic") + ")") +
                (pipe.IsServiceLine
                    ? "\n! " + Loc.T("Prop.ServiceLineNote")
                    : "");
        }
        else
        {
            SelectionInfo = Loc.T("Panel.NothingSelected");
        }

        _syncingUi = false;
        Canvas.InvalidateVisual();
    }

    private static void SelectByTag(ComboBox box, object? tag)
    {
        foreach (var obj in box.Items)
            if (obj is ComboBoxItem item && Equals(item.Tag, tag))
            {
                box.SelectedItem = item;
                return;
            }
        box.SelectedItem = null;
    }

    // ==================== نما ====================

    /// <summary>تنظیم زوم و جابه‌جایی تا کل نقشه در کادر جا شود.</summary>
    private void ZoomExtents()
    {
        if (_network.Nodes.Count == 0) return;

        var pts = _network.Nodes
            .Select(n => Domain.Geometry.IsoProjection.Project(n.Position))
            .ToList();

        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X);
        double minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);

        double w = maxX - minX;
        double h = maxY - minY;

        // نقشه‌ای که فقط یک نقطه دارد گستره ندارد؛ محاسبه‌ی مقیاس روی آن
        // زوم را به بیشینه می‌برد و کاربر فکر می‌کند نقشه ناپدید شده است.
        // در این حالت فقط روی نقطه مرکز می‌گیریم و مقیاس دست نمی‌خورد.
        const double minimumExtent = 20;
        if (w > minimumExtent || h > minimumExtent)
        {
            const double margin = 80;
            double scale = Math.Min(
                (Canvas.ActualWidth - margin) / Math.Max(w, minimumExtent),
                (Canvas.ActualHeight - margin) / Math.Max(h, minimumExtent));

            _renderer.Scale = Math.Clamp(scale, ViewState.MinScale, ViewState.MaxScale);
        }
        _renderer.PanOffset = new SKPoint(
            (float)(-(minX + maxX) / 2 * _renderer.Scale),
            (float)(-(minY + maxY) / 2 * _renderer.Scale));

        Canvas.InvalidateVisual();
    }

    private void OnZoomExtents(object sender, RoutedEventArgs e) => ZoomExtents();

    private void OnToggleGrid(object sender, RoutedEventArgs e)
    {
        _renderer.ShowGrid = (sender as MenuItem)?.IsChecked ?? true;
        Canvas.InvalidateVisual();
    }

    private void OnToggleLengths(object sender, RoutedEventArgs e)
    {
        _renderer.ShowLengths = (sender as MenuItem)?.IsChecked ?? true;
        Canvas.InvalidateVisual();
    }

    private void OnToggleSizes(object sender, RoutedEventArgs e)
    {
        _renderer.ShowSizes = (sender as MenuItem)?.IsChecked ?? true;
        Canvas.InvalidateVisual();
    }

    // ==================== فرمان‌های منو ====================

    private void OnUndo(object sender, ExecutedRoutedEventArgs e)
    {
        _history.Undo();
        AfterHistoryChange();
    }

    private void OnRedo(object sender, ExecutedRoutedEventArgs e)
    {
        _history.Redo();
        AfterHistoryChange();
    }

    /// <summary>
    /// کار مشترک پس از Undo و Redo.
    /// </summary>
    /// <remarks>
    /// نکته‌ی مهم: پاک کردن انتخاب کافی نیست. ابزار فعال و پنل ترسیم دقیق هر
    /// دو بین کلیک‌ها به شیء <c>Node</c> ارجاع نگه می‌دارند و واگرد می‌تواند
    /// همان گره را از شبکه بردارد. اگر اعتبارسنجی نشوند، ادامه‌ی ترسیم از
    /// گره‌ای شروع می‌شود که دیگر وجود ندارد و شاخه‌ی تازه به شبکه نمی‌چسبد.
    /// </remarks>
    private void AfterHistoryChange()
    {
        _tool.OnHistoryChanged(_ctx);
        ValidatePreciseAnchor();
        ResizeNetwork();
        _ctx.Selection = HitResult.None;
        SyncSelectionToUi();
        Canvas.InvalidateVisual();
    }

    // در حالت فقط‌خواندنی واگرد هم بسته است: اگر لایسنس وسط کار منقضی شود، پشته
    // هنوز فرمان دارد و واگرد بی‌دروازه سند را عوض می‌کرد.
    private void OnCanUndo(object sender, CanExecuteRoutedEventArgs e) =>
        e.CanExecute = _history.CanUndo && _readOnlyReason is null;
    private void OnCanRedo(object sender, CanExecuteRoutedEventArgs e) =>
        e.CanExecute = _history.CanRedo && _readOnlyReason is null;

    // ==================== فایل ====================

    private void OnNew(object sender, ExecutedRoutedEventArgs e)
    {
        if (!ConfirmDiscardChanges()) return;

        _network.Clear();
        _metadata = new ProjectMetadata { CreatedUnderCustomer = _license.Status.License?.CustomerId };
        _plan = new BuildingPlan();
        _currentPath = null;
        ResetAfterLoad();
    }

    private void OnOpen(object sender, ExecutedRoutedEventArgs e)
    {
        if (!ConfirmDiscardChanges()) return;

        var dialog = new OpenFileDialog
        {
            Filter = GisoFile.DialogFilter,
            DefaultExt = GisoFile.Extension,
            InitialDirectory = DefaultFolder,
            Title = Loc.T("Dialog.OpenTitle")
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var doc = GisoFile.Load(dialog.FileName, _sizes);
            AdoptDocument(doc);

            _currentPath = dialog.FileName;
            UpdateTitle();
            Log.Information("Opened {Path} ({Nodes} nodes, {Pipes} pipes)",
                dialog.FileName, _network.Nodes.Count, _network.Pipes.Count);
            StatusText = Loc.T("Status.Opened", Path.GetFileName(_currentPath));
        }
        catch (GisoFileException ex)
        {
            Log.Warning(ex, "Open failed for {Path}", dialog.FileName);
            Msg.Show(ex.Message, "باز کردن نقشه",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSave(object sender, ExecutedRoutedEventArgs e) => Save(asNew: false);
    private void OnSaveAs(object sender, ExecutedRoutedEventArgs e) => Save(asNew: true);

    /// <returns>درست اگر ذخیره انجام شد.</returns>
    private bool Save(bool asNew)
    {
        var path = _currentPath;

        if (asNew || path is null)
        {
            var dialog = new SaveFileDialog
            {
                Filter = GisoFile.DialogFilter,
                DefaultExt = GisoFile.Extension,
                AddExtension = true,
                InitialDirectory = DefaultFolder,
                Title = Loc.T("Dialog.SaveTitle"),
                FileName = Path.GetFileName(path) ?? "نقشه‌ی گاز" + GisoFile.Extension
            };
            if (dialog.ShowDialog(this) != true) return false;
            path = dialog.FileName;
        }

        try
        {
            GisoFile.Save(path, BuildDocument());

            _currentPath = path;
            _savedUndoDepth = _history.Depth;
            _savedMetadataRevision = _metadataRevision;
            Log.Information("Saved {Path} ({Nodes} nodes, {Pipes} pipes)",
                path, _network.Nodes.Count, _network.Pipes.Count);

            // نقشه روی دیسک امن است؛ نسخه‌ی بازیابی دیگر لازم نیست.
            _recovery.Clear();
            _autoSavedDepth = _history.Depth;
            _autoSavedMetadataRevision = _metadataRevision;
            UpdateTitle();
            StatusText = Loc.T("Status.Saved", Path.GetFileName(path));
            return true;
        }
        catch (GisoFileException ex)
        {
            Msg.Show(ex.Message, "ذخیره‌ی نقشه",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    /// <summary>
    /// پوشه‌ی پیشنهادی برای گفتگوهای ذخیره و باز کردن.
    /// بدون این، ویندوز آخرین پوشه‌ی استفاده‌شده را نگه می‌دارد و کاربر ممکن است
    /// در جایی مثل «شبکه» گیر کند که اصلاً اجازه‌ی نوشتن ندارد.
    /// </summary>
    private string DefaultFolder
    {
        get
        {
            if (_currentPath is not null)
            {
                var dir = Path.GetDirectoryName(_currentPath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) return dir;
            }
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }
    }

    /// <summary>ساخت سند از وضعیت جاری — مبنای ذخیره‌ی دستی و خودکار.</summary>
    private GisoDocument BuildDocument() => new()
    {
        Network = _network,
        Plan = _plan,
        Metadata = _metadata,
        View = new ViewState
        {
            Scale = _renderer.Scale,
            PanX = _renderer.PanOffset.X,
            PanY = _renderer.PanOffset.Y
        }
    };

    /// <summary>جایگزینی وضعیت جاری با یک سند بارگذاری‌شده.</summary>
    /// <summary>
    /// نشاندن یک سند خوانده‌شده در پنجره. تنها قیف ورود سند است — چه از خط فرمان،
    /// چه از بازیابی، چه از دیالوگ باز کردن.
    /// </summary>
    private void AdoptDocument(GisoDocument document)
    {
        _network.Clear();
        foreach (var node in document.Network.Nodes) _network.AddNode(node);
        foreach (var pipe in document.Network.Pipes) _network.Add(pipe);

        _plan = document.Plan;
        _metadata = document.Metadata;
        _renderer.Scale = document.View.Scale;
        _renderer.PanOffset = new SKPoint((float)document.View.PanX, (float)document.View.PanY);

        ResetAfterLoad();
        ReportLoadWarnings(document);
    }

    /// <summary>
    /// آنچه هنگام خواندن فایل درست نبود ولی مانع باز شدن نقشه نشد.
    /// </summary>
    /// <remarks>
    /// پیام‌رسانی با کادر گفتگو است نه نوار وضعیت، چون این‌ها از دست رفتن داده‌اند
    /// و باید دیده شوند. روی فایل سالم هیچ‌وقت ظاهر نمی‌شود.
    /// </remarks>
    private void ReportLoadWarnings(GisoDocument document)
    {
        if (document.Warnings.Count == 0) return;

        foreach (var warning in document.Warnings)
            Log.Warning("Load warning: {Warning}", warning);

        Msg.Show(
            string.Join("\n\n", document.Warnings),
            "باز کردن نقشه", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>پاک‌سازی وضعیت پس از بارگذاری یا ساخت نقشه‌ی تازه.</summary>
    private void ResetAfterLoad()
    {
        _history.Clear();
        _savedUndoDepth = 0;
        _autoSavedDepth = 0;
        _savedMetadataRevision = _metadataRevision;
        _autoSavedMetadataRevision = _metadataRevision;
        _ctx.Selection = HitResult.None;
        _ctx.Hover = HitResult.None;
        _tool.OnCancel(_ctx);
        // نقطه‌ی شروع ترسیم دقیق هم مثل واگرد باید اعتبارسنجی شود: پس از «جدید» یا
        // «باز کردن» به گره‌ای از نقشه‌ی قبلی اشاره می‌کرد و «افزودن لوله» لوله‌ای
        // به گره‌ی بیرون از شبکه می‌ساخت — نقشه‌ی تازه بی‌علمک می‌ماند.
        ValidatePreciseAnchor();
        ResizeNetwork();
        UpdateLicenseState();
        SyncSelectionToUi();
        UpdateTitle();
    }

    /// <summary>آیا از آخرین ذخیره تغییری رخ داده است؟</summary>
    private bool IsDirty => _history.Depth != _savedUndoDepth
                         || _metadataRevision != _savedMetadataRevision;

    private void UpdateTitle()
    {
        string name = _currentPath is null
            ? Loc.T("Doc.Untitled")
            : Path.GetFileName(_currentPath);
        Title = $"{(IsDirty ? "• " : "")}{name} — GasISO";
    }

    /// <summary>
    /// پرسش پیش از دور ریختن تغییرات ذخیره‌نشده.
    /// </summary>
    /// <returns>درست اگر می‌توان ادامه داد.</returns>
    private bool ConfirmDiscardChanges()
    {
        if (!IsDirty) return true;

        var answer = Msg.Show(
            Loc.T("Confirm.DiscardChanges"),
            "GasISO", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

        return answer switch
        {
            MessageBoxResult.Yes => Save(asNew: false),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void OnExit(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ConfirmDiscardChanges())
        {
            e.Cancel = true;
            base.OnClosing(e);
            return;
        }

        // بستن سالم — نبودِ فایل بازیابی همان چیزی است که دفعه‌ی بعد
        // نشان می‌دهد کرشی رخ نداده است.
        _autoSaveTimer.Stop();
        _recovery.Clear();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _persian.Dispose();
        base.OnClosed(e);
    }

    // ==================== مشخصات ====================

    private void OnContractorForm(object sender, RoutedEventArgs e)
    {
        // بارگذاری مهر شرکت همیشه آزاد است — بی‌نقش شرکت با درخواست بعدی (تمدید)
        // فرستاده می‌شود. زدنش روی نقشه فقط با نقش و مهرِ ثبت‌شده در لایسنس است.
        var dialog = new ContractorDialog(_contractor, _contractorDirectory,
                                          frozenSince: _metadata.Registration?.RegisteredAtUtc) { Owner = this };
        bool confirmed = dialog.ShowDialog() == true;

        // دفترچه در هر حال نوشته می‌شود: «حذف شرکت» تأیید جداگانه‌ی خودش را
        // دارد و همان‌جا انجام شده. اگر فقط با «تأیید» ذخیره می‌شد، حذف تا
        // پایان همین جلسه به نظر انجام‌شده می‌آمد و دفعه‌ی بعد برمی‌گشت.
        SaveContractorDirectory();

        if (!confirmed) return;

        _contractor.Save(ContractorPath);
        // نقشه‌ی ثبت‌شده با برش منجمد مجری چاپ می‌شود، نه با این تغییرات.
        StatusText = Loc.T(_metadata.Contractor is null ? "Status.ContractorSaved" : "Status.ContractorSavedFrozen");
    }

    /// <summary>
    /// ذخیره‌ی دفترچه‌ی شرکت‌ها.
    /// </summary>
    /// <remarks>
    /// شکست ذخیره نباید کار کاربر را متوقف کند — مشخصات همین نقشه از قبل ثبت
    /// شده و دفترچه فقط راحتی دفعه‌ی بعد است.
    /// </remarks>
    private void SaveContractorDirectory()
    {
        try
        {
            _contractorDirectory.SaveTo(ContractorDirectoryPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Saving contractor directory failed");
        }
    }

    /// <summary>
    /// ویرایشگر پلان — برای نقشه‌های قدیمی که تصویر پلان ندارند.
    /// </summary>
    private void OnPlanEditor(object sender, RoutedEventArgs e)
    {
        // تصویر پلانِ همین نقشه زیر بوم ویرایشگر می‌رود تا کاربر دیوارها و
        // مسیر لوله را رویش روگرفت کند؛ جای‌گذاری‌اش هم برمی‌گردد تا دفعه‌ی
        // بعد تصویر سر جای خودش باشد، وگرنه ادامه‌ی کار ممکن نیست.
        var editor = new PlanEditorWindow(
            _plan, _persian, _metadata.PlanImage, _metadata.PlanBackdrop, _readOnlyReason) { Owner = this };
        if (editor.ShowDialog() != true) return;

        _plan = editor.Result;
        _metadata.PlanBackdrop = editor.Backdrop;
        MarkMetadataChanged();

        StatusText = _plan.IsEmpty
            ? Loc.T("Status.PlanEmpty")
            : Loc.T("Status.PlanSummary",
                _plan.Elements.Count, _plan.Labels.Count);
    }

    private void OnFittingsForm(object sender, RoutedEventArgs e)
    {
        // برآورد از روی نقشه‌ی سایزبندی‌شده انجام می‌شود تا «تبدیل» درست شمرده شود.
        ResizeNetwork();
        var suggested = FittingEstimator.Estimate(_network);

        var dialog = new FittingsDialog(_metadata.Fittings, suggested, _readOnlyReason) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        MarkMetadataChanged();
        StatusText = Loc.T("Status.FittingsUpdated");
    }

    private void OnProjectForm(object sender, RoutedEventArgs e)
    {
        // مجموع ظرفیت از نقشه می‌آید و ورودی انتخاب نوع کنتور است؛ دیالوگ
        // باید بتواند نتیجه را همان‌جا نشان دهد.
        ResizeNetwork();
        double demand = DrawingSummary.Build(_network, _metadata).TotalDemand;

        bool inspector = _license.Status.License?.HasRole(LicenseRole.Inspector) == true;
        var dialog = new ProjectDialog(_metadata, demand, _readOnlyReason, inspectorRole: inspector,
                                       approvalOnly: inspector && _license.LicenseAllowsEditing &&
                                                     _license.Classify(_metadata) == DrawingLicenseState.Received)
                     { Owner = this };
        if (dialog.ShowDialog() != true) return;

        // اطلاعات پروژه بخشی از سند است، پس تغییرش سند را ذخیره‌نشده می‌کند.
        MarkMetadataChanged();
        StatusText = Loc.T("Status.ProjectUpdated");
    }

    // ==================== خروجی ====================

    /// <summary>خلاصه‌ی نقشه پس از اجرای سایزبندی، برای کادر عنوان.</summary>
    private DrawingSummary BuildSummary()
    {
        ResizeNetwork();
        // فراداده لازم است: نوع کنتور از زیربنای حرارتی و انتخاب دستی کاربر می‌آید.
        return DrawingSummary.Build(_network, _metadata);
    }

    /// <summary>
    /// اگر نقشه ناقص است، تصمیم را به کاربر می‌سپارد.
    /// </summary>
    /// <remarks>
    /// <b>جلوی کاربر گرفته نمی‌شود</b> — همان قاعده‌ی سایز دستی و ذخیره‌ی فایل:
    /// برنامه اشکال را می‌گوید، تصمیم با مهندس است. ولی این پرسش واقعی است، نه
    /// یک اطلاع‌رسانی: پیش‌تر متد همیشه <c>true</c> برمی‌گرداند و شرط
    /// <c>if (!EnsureExportable(...)) return;</c> در هر دو صداکننده مرده بود،
    /// پس نقشه‌ی بدون علمک یا بدون مصرف‌کننده هم PDF می‌گرفت — با
    /// <c>L = ۰</c> و متراژ صفر در فیلدهای ۳ و ۱۵ — و کاربر راهی برای برگشتن
    /// نداشت جز اینکه فایل ساخته‌شده را دور بیندازد.
    /// </remarks>
    /// <returns>درست اگر باید ادامه داد.</returns>
    /// <param name="registers">
    /// این خروجی نقشه را ثبت می‌کند؟ آن‌وقت اشکال‌ها گران‌اند: یک نقشه از سهمیه
    /// می‌رود و شماره قفل می‌شود. پیش از لایسنس، شبکه‌ای که همه‌ی شاخه‌هایش از
    /// علمک جدا افتاده بود «کامل» شمرده و بی‌پرسش ثبت می‌شد — فقط وجود علمک و
    /// لوله و مصرف‌کننده سنجیده می‌شد، نه اخطارهای سایزبندی.
    /// </param>
    private bool EnsureExportable(DrawingSummary summary, bool registers)
    {
        string? question = !summary.IsComplete
            ? Loc.T("Dialog.IncompleteExport", summary.IncompleteReason)
            : _sizingWarnings.Count > 0
                ? Loc.T("Dialog.ExportWarnings", "• " + string.Join("\n• ", _sizingWarnings))
                : null;
        if (question is null) return true;

        if (registers) question += "\n\n" + Loc.T("Dialog.ExportRegisters");

        return Msg.Show(question, "GasISO", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                        registers ? MessageBoxResult.No : MessageBoxResult.Yes)
            == MessageBoxResult.Yes;
    }

    private void OnExportPdfCommand(object sender, ExecutedRoutedEventArgs e) => Export(pdf: true);
    private void OnExportPdf(object sender, RoutedEventArgs e) => Export(pdf: true);
    private void OnExportImage(object sender, RoutedEventArgs e) => Export(pdf: false);

    /// <summary>
    /// خروجی PDF یا تصویر — <b>یک مسیر، یک دروازه‌ی لایسنس</b>.
    /// </summary>
    /// <remarks>
    /// تا ۱٫۵ دو متد تقریباً یکسان بود و فقط مسیر PDF شماره را قفل می‌کرد؛ یعنی
    /// خروجی تصویر یک در پشتی بود. با لایسنس، آن در پشتی یعنی برگه‌ی بی‌توکن، پس
    /// هر دو از همین‌جا می‌گذرند.
    /// <para>
    /// <b>ترتیب گام‌ها عمدی است:</b> اول چیزهایی که هزینه‌ای ندارند (ناقص بودن
    /// نقشه، کمبودهای ثبت، انتخاب مسیر فایل) و آخر از همه ثبت — تا اگر کاربر وسط
    /// کار پشیمان شد، توکنی نسوخته باشد.
    /// </para>
    /// </remarks>
    private void Export(bool pdf)
    {
        var summary = BuildSummary();

        var decision = _license.DecideExport(_metadata, _network);
        UpdateLicenseState();

        switch (decision.Verdict)
        {
            case ExportVerdict.Blocked:
                Msg.Show(decision.Reason, "خروجی", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;

            case ExportVerdict.RequiresNewRegistration:
                BeginNewRegistration(decision);
                return;
        }

        bool registers = decision.Verdict == ExportVerdict.RequiresRegistration;
        if (!EnsureExportable(summary, registers)) return;
        if (registers && !PrepareRegistration()) return;

        var dialog = new SaveFileDialog
        {
            Filter = pdf ? SheetExporter.PdfFilter : SheetExporter.JpgFilter,
            DefaultExt = pdf ? ".pdf" : ".jpg",
            AddExtension = true,
            InitialDirectory = DefaultFolder,
            Title = Loc.T(pdf ? "Dialog.ExportPdfTitle" : "Dialog.ExportImageTitle"),
            FileName = SuggestExportName(pdf ? ".pdf" : ".jpg")
        };
        if (dialog.ShowDialog(this) != true) return;

        if (decision.Verdict == ExportVerdict.RequiresRegistration && !CompleteRegistration()) return;

        // نقشه‌ی ثبت‌شده با مشخصات منجمد مجری چاپ می‌شود، نه تنظیمات امروز.
        var contractor = _metadata.Contractor ?? _contractor;

        try
        {
            if (pdf)
                _exporter.ExportPdf(dialog.FileName, _network, summary, _metadata, contractor,
                                    _plan, _engine?.Table, consumers: _consumers);
            else
                _exporter.ExportImage(dialog.FileName, _network, summary, _metadata, contractor,
                                      _plan, _engine?.Table, consumers: _consumers);

            Log.Information("Exported {Kind} {Path} (drawing {Number}, change {Change}%)",
                            pdf ? "PDF" : "image", dialog.FileName, _metadata.DrawingNumber,
                            decision.Change?.Percent ?? 0);
            // خروجی تصویری صفحه‌ی دوم (فرم بازرسی) را در فایل جداگانه‌ای کنار اولی می‌نویسد.
            StatusText = Loc.T(pdf ? "Status.ExportedPdf" : "Status.ExportedImage",
                               pdf ? Path.GetFileName(dialog.FileName)
                                   : Path.GetFileName(dialog.FileName) + " + " +
                                     Path.GetFileName(SheetExporter.SecondPagePath(dialog.FileName)));
            OfferToOpen(dialog.FileName);
        }
        catch (ExportException ex)
        {
            Log.Error(ex, "Export failed");
            Msg.Show(ex.Message, pdf ? "خروجی PDF" : "خروجی تصویر",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ==================== ثبت نقشه ====================

    /// <summary>
    /// پیش‌شرط‌های ثبت، پیش از هر پنجره‌ی دیگری.
    /// </summary>
    /// <remarks>
    /// <b>نقشه باید پیش از ثبت روی دیسک باشد.</b> ثبت یک توکن مصرف می‌کند و گواهی‌اش
    /// داخل فایل نقشه می‌نشیند. اگر نقشه‌ی بی‌نام ثبت می‌شد و کاربر بعد ذخیره نمی‌کرد،
    /// توکن رفته بود و گواهی‌اش هیچ‌جا نبود.
    /// </remarks>
    private bool PrepareRegistration()
    {
        if (_currentPath is null)
        {
            Msg.Show(
                "این اولین خروجی این نقشه است و نقشه باید ثبت شود.\n" +
                "پیش از ثبت، نقشه را ذخیره کنید.",
                "ثبت نقشه", MessageBoxButton.OK, MessageBoxImage.Information);
            if (!Save(asNew: true)) return false;
        }

        var problems = _license.RegistrationProblems(_metadata, _network);
        if (problems.Count == 0) return true;

        Msg.Show(
            "این نقشه هنوز آماده‌ی ثبت نیست:\n\n• " + string.Join("\n• ", problems) +
            // Replaced this: "\n\nشماره‌ی نقشه و آدرس ملک در «مشخصات ‹ مشخصات پروژه» وارد می‌شوند.",
            "\n\nآدرس ملک در «مشخصات ‹ مشخصات پروژه» وارد می‌شود (شماره‌ی نقشه اختیاری است).",
            "ثبت نقشه", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    /// <summary>
    /// تأیید کاربر، مصرف توکن، منجمد کردن مشخصات مجری و ذخیره‌ی فوری فایل.
    /// </summary>
    private bool CompleteRegistration()
    {
        var status = _license.Status;
        var choices = _license.DesignerChoices(_contractor, _contractorDirectory, _ownStamps);
        var confirm = new RegisterDialog(_metadata, _contractor, status.Remaining, status.Quota,
                                         status.License?.DesignerKind ?? StampKind.Company, choices,
                                         _license.RegistrationNotes(_contractor, _ownStamps, choices))
                      { Owner = this };
        if (confirm.ShowDialog() != true) return false;
        var designer = confirm.Choice;

        // مهر بازرس و اتحادیه‌ی بی‌رکورد روی سند (از فایل‌های پیش از نقش‌ها) پس از
        // ثبت «دستکاری» شمرده می‌شد؛ کنار گذاشته می‌شوند و مهر بازرس، اگر لایسنس
        // نقشش را دارد، پس از ثبت درست زده می‌شود.
        var pendingInspector = _metadata.InspectorStamp;
        var pendingUnion = _metadata.UnionStamp;
        _metadata.InspectorStamp = new EmbeddedImage();
        _metadata.UnionStamp = new EmbeddedImage();

        DrawingRegistration registration;
        try
        {
            registration = _license.Register(_metadata, _network, designer);
        }
        catch (LicenseException ex)
        {
            Log.Warning(ex, "Registration failed");
            _metadata.InspectorStamp = pendingInspector;
            _metadata.UnionStamp = pendingUnion;
            Msg.Show(ex.Message, "ثبت نقشه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // سند با گواهی هم‌شکل می‌شود (فاصله‌های اضافه‌ی شماره و آدرس برداشته
        // می‌شوند) تا سنجش هویت در باز کردن بعدی دقیقاً همان را ببیند.
        _metadata.Registration = registration;
        // Replaced this: _metadata.DrawingNumber = registration.DrawingNumber;
        _metadata.DrawingNumber = string.IsNullOrEmpty(registration.DrawingNumber) ? null : registration.DrawingNumber;
        _metadata.OwnerAddress = registration.OwnerAddress;
        // شرکتِ برگزیده از دفترچه، مشخصات خودش را روی برگه می‌آورد (کسی که برای چند
        // شرکت نقشه می‌کشد)؛ وگرنه مشخصات مجری جاری.
        _metadata.Contractor = (designer?.Company ?? _contractor).Snapshot();
        // روی سند فقط همان مهر شرکتی می‌ماند که رکورد ثبت دارد. ثبت بازرس یا ثبت بی‌مهر:
        // مهر شرکت روی سند نمی‌ماند — رکوردی ندارد و سند را «دستکاری‌شده» نشان می‌داد؛
        // بعداً با «زدن مهر…» زده می‌شود.
        _metadata.Contractor.Stamp = registration.EndorsementOf(StampKind.Company) is not null &&
                                     designer is { Kind: StampKind.Company } d
            ? d.Image.Copy()
            : new EmbeddedImage();
        _metadata.DrawingNumberLocked = true;
        _metadata.LocationLocked = true;
        MarkMetadataChanged();

        // مهر بازرسِ همین شرکت: رایگان، چون توکن این نقشه همین حالا داده شد.
        if (!pendingInspector.IsEmpty && _license.StampableKinds(_metadata).Contains(StampKind.Inspector))
        {
            try
            {
                _license.Endorse(_metadata, StampKind.Inspector, pendingInspector,
                                 _metadata.InspectorName, _metadata.InspectorCode);
            }
            catch (LicenseException ex)
            {
                Log.Information(ex, "Pending inspector stamp not endorsed");
            }
        }

        // فوری روی دیسک — توکن مصرف شده و گواهی‌اش نباید فقط در حافظه بماند.
        if (!Save(asNew: false))
        {
            Log.Error("Registered drawing {Number} could not be saved", registration.DrawingNumber);
            Msg.Show(
                "نقشه ثبت شد ولی ذخیره‌ی فایل ناموفق بود.\n\n" +
                "حتماً همین حالا با «ذخیره با نام دیگر» آن را جای دیگری ذخیره کنید؛ " +
                "گواهی ثبت فقط داخل فایل نقشه نگه داشته می‌شود.",
                "ثبت نقشه", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        UpdateLicenseState();
        StatusText = Loc.T("Status.Registered", Bidi.Ltr(registration.DrawingNumber), _license.Status.Remaining);

        // شرکتی که نقش بازرس هم دارد: پیشنهاد زدن مهر بازرس، بی‌توکن تازه.
        if (_license.StampableKinds(_metadata) is { Count: > 0 } kinds &&
            Msg.Show(
                "نقشه ثبت شد.\n\nلایسنس شما نقش " + string.Join(" و ", kinds.Select(k => StampRoles.Name(k))) +
                " را هم دارد. همین حالا مهرش را بزنید؟ توکن تازه‌ای مصرف نمی‌شود.",
                "ثبت نقشه", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes)
            ShowStampDialog();
        return true;
    }

    /// <summary>
    /// نقشه‌ای که بیش از ۵۰٪ تغییر کرده: تبدیل به نقشه‌ی تازه با شماره‌ی تازه.
    /// </summary>
    /// <remarks>
    /// <b>نسخه‌ی ثبت‌شده‌ی قبلی دست نمی‌خورد.</b> نقشه‌ی تازه با «ذخیره با نام
    /// دیگر» در فایل جدا ساخته می‌شود؛ بعد گواهی ثبت و مشخصات منجمد از آن برداشته
    /// می‌شود تا شماره‌ی تازه (از نظام مهندسی) و آدرس واردشدنی باشند. خروجی بعدی
    /// آن را مثل هر نقشه‌ی تازه‌ای ثبت می‌کند — با یک توکن. شماره‌ی قبلی در دفتر
    /// مصرف است و دوباره پذیرفته نمی‌شود.
    /// </remarks>
    private void BeginNewRegistration(ExportDecision decision)
    {
        var answer = Msg.Show(
            decision.Reason + "\n\n" +
            "برای خروجی باید به‌عنوان نقشه‌ی تازه ثبت شود: شماره‌ی تازه از نظام مهندسی، " +
            "و یک توکن از لایسنس.\n\n" +
            "نسخه‌ی ثبت‌شده‌ی قبلی دست‌نخورده می‌ماند و این نقشه در فایل جداگانه‌ای ذخیره " +
            "می‌شود. ادامه می‌دهید؟",
            "نقشه‌ی تازه", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        var previousPath = _currentPath;
        var previousNumber = _metadata.DrawingNumber;

        // جدا کردن پیش از ذخیره، تا فایل تازه هرگز گواهی ثبتِ قدیمی را حمل نکند.
        var registration = _metadata.Registration;
        var frozen = _metadata.Contractor;
        var (union, inspector, numberLocked, inspections) =
            (_metadata.UnionStamp, _metadata.InspectorStamp, _metadata.DrawingNumberLocked, _metadata.Inspections);
        _metadata.Registration = null;
        _metadata.Contractor = null;
        _metadata.DrawingNumber = null;
        _metadata.DrawingNumberLocked = false;
        // مهرهای اتحادیه و بازرس مال نقشه‌ی قبلی‌اند؛ نقشه‌ی تازه دوباره مهر می‌خورد.
        // موقعیت و کروکی همان ملک‌اند و قفل می‌مانند.
        _metadata.UnionStamp = new EmbeddedImage();
        _metadata.InspectorStamp = new EmbeddedImage();
        // نوبت‌های بازرسی (صفحه‌ی دوم برگه) هم مال نقشه‌ی قبلی‌اند.
        _metadata.Inspections = [];
        _metadata.CreatedUnderCustomer = _license.Status.License?.CustomerId;
        _currentPath = null;

        if (!Save(asNew: true))
        {
            // انصراف: همه‌چیز به نقشه‌ی ثبت‌شده‌ی قبلی برمی‌گردد.
            _metadata.Registration = registration;
            _metadata.Contractor = frozen;
            _metadata.DrawingNumber = previousNumber;
            (_metadata.UnionStamp, _metadata.InspectorStamp, _metadata.DrawingNumberLocked, _metadata.Inspections) =
                (union, inspector, numberLocked, inspections);
            _currentPath = previousPath;
            UpdateLicenseState();
            return;
        }

        Log.Information("Drawing {Old} forked into a new drawing at {Path}", previousNumber, _currentPath);
        UpdateLicenseState();
        StatusText = Loc.T("Status.Forked");

        Msg.Show(
            "نقشه‌ی تازه ساخته شد.\n\n" +
            "حالا شماره‌ی تازه‌ی نقشه را در «مشخصات پروژه» وارد کنید و دوباره خروجی بگیرید.",
            "نقشه‌ی تازه", MessageBoxButton.OK, MessageBoxImage.Information);
        OnProjectForm(this, new RoutedEventArgs());
    }

    // ==================== لایسنس ====================

    /// <summary>
    /// همگام کردن رابط کاربری با وضعیت لایسنس و جایگاه سند جاری.
    /// </summary>
    /// <remarks>
    /// پس از هر رویدادی که یکی از این دو را عوض می‌کند صدا زده می‌شود: باز کردن و
    /// ساختن نقشه، نصب لایسنس، ثبت، و هر بار خروجی (که وضعیت لایسنس را تازه
    /// می‌سنجد — برنامه ممکن است از دیروز باز مانده و مهلت وسط کار تمام شده باشد).
    /// </remarks>
    private void UpdateLicenseState()
    {
        _readOnlyReason = _license.ReadOnlyReason(_metadata);
        _readOnlyBanner = _license.ReadOnlyReason(_metadata, localized: true);
        bool editable = _readOnlyReason is null;

        ToolPipe.IsEnabled = editable;
        if (!editable && ToolPipe.IsChecked == true) ToolSelect.IsChecked = true;
        PreciseEditPanel.IsEnabled = editable;

        ReadOnlyBanner.Visibility = editable ? Visibility.Collapsed : Visibility.Visible;
        ReadOnlyText.Text = _readOnlyBanner ?? "";
        UpdateLicenseText();

        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>بخش لایسنس نوار وضعیت: وضعیت اشتراک و، برای نقشه‌ی ثبت‌شده، درصد تغییر.</summary>
    private void UpdateLicenseText()
    {
        string? drawing = _readOnlyReason is null ? _license.DrawingLine(_metadata, _network) : null;
        LicenseText = drawing is null ? _license.StatusLine() : _license.StatusLine() + "  ·  " + drawing;
    }

    private void OnLicense(object sender, RoutedEventArgs e) => ShowLicenseWindow();

    // ==================== زدن مهر ====================

    private void OnStamp(object sender, RoutedEventArgs e) => ShowStampDialog();

    /// <summary>
    /// زدن مهر بازرس یا اتحادیه روی نقشه‌ی ثبت‌شده — خودی یا دریافتی — و ذخیره‌ی فوری.
    /// </summary>
    /// <remarks>
    /// مهر یک توکن از لایسنس زننده می‌برد (مگر این مشتری توکن همین نقشه را قبلاً
    /// داده باشد) و رکوردش داخل فایل نقشه است؛ پس مثل ثبت، فایل همان لحظه ذخیره
    /// می‌شود تا توکن بی‌گواهی نسوزد.
    /// </remarks>
    private void ShowStampDialog()
    {
        _license.Refresh();
        string? why =
            !_license.LicenseAllowsEditing ? LicensePolicy.Describe(_license.Status.State)
            : _metadata.Registration is null
                ? "این نقشه هنوز ثبت نشده است. مهرها روی نقشه‌ی ثبت‌شده زده می‌شوند؛ " +
                  "طراح (شرکت یا بازرس) با اولین خروجی آن را ثبت می‌کند."
            : _license.Classify(_metadata) == DrawingLicenseState.Unverified ? LicensePolicy.UnverifiedReason
            : _license.StampableKinds(_metadata).Count == 0
                ? "مهری برای زدن نمانده است: یا مهر نقش‌های شما قبلاً روی این نقشه زده شده، " +
                  $"یا لایسنس شما نقش لازم را ندارد (نقش‌ها: {StampRoles.Describe(_license.Status.License!.Roles)})."
            : null;
        if (why is not null)
        {
            Msg.Show(why, "زدن مهر", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new StampDialog(_license, _metadata, _ownStamps, SaveOwnStamps,
                                     _contractor, _contractorDirectory) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Stamp is not { } stamp) return;

        try
        {
            _license.Endorse(_metadata, dialog.Kind, stamp.Image, dialog.InspectorName, dialog.InspectorCode);
            // مهر شرکت با نام و آدرس همان شرکت روی برگه می‌آید (نقشه‌ی طراحی‌شده‌ی بازرس).
            if (dialog.Kind == StampKind.Company && dialog.Company is { } company)
                _metadata.Contractor?.CopyDetailsFrom(company);
        }
        catch (LicenseException ex)
        {
            Log.Warning(ex, "Stamping failed");
            Msg.Show(ex.Message, "زدن مهر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MarkMetadataChanged();
        if (!Save(asNew: false))
            Msg.Show(
                "مهر زده شد ولی ذخیره‌ی فایل ناموفق بود.\n\n" +
                "حتماً همین حالا با «ذخیره با نام دیگر» آن را ذخیره کنید؛ رکورد مهر فقط داخل فایل نقشه است.",
                "زدن مهر", MessageBoxButton.OK, MessageBoxImage.Error);

        UpdateLicenseState();
        StatusText = Loc.T("Status.Stamped", Loc.T("Stamp.Kind." + dialog.Kind), _license.Status.Remaining);
    }

    private void SaveOwnStamps()
    {
        try
        {
            _ownStamps.Save(OwnStampsPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Saving own stamps failed");
        }
    }

    private void ShowLicenseWindow()
    {
        var window = new LicenseWindow(_license, _contractor, _contractorDirectory,
                                       _ownStamps, OwnStampsPath) { Owner = this };
        window.ShowDialog();
        if (!window.Installed) return;

        // لایسنس تازه: سند خالیِ بی‌نامی که پیش از نصب باز بود، از این به بعد
        // «زیر لایسنس ساخته شده» است، وگرنه فقط‌خواندنی می‌ماند.
        if (_currentPath is null && _metadata.Registration is null && _network.Pipes.Count == 0)
            _metadata.CreatedUnderCustomer = _license.Status.License?.CustomerId;

        UpdateLicenseState();
        SyncSelectionToUi();
    }

    private string SuggestExportName(string extension)
    {
        string stem = _currentPath is not null
            ? Path.GetFileNameWithoutExtension(_currentPath)
            : _metadata.DrawingNumber ?? "نقشه‌ی گاز";
        return stem + extension;
    }

    private void OfferToOpen(string path)
    {
        if (Msg.Show(Loc.T("Dialog.OpenExported"), "GasISO",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Msg.Show($"باز کردن فایل ممکن نشد:\n{ex.Message}", "GasISO");
        }
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e) => AppLog.OpenFolder();

    /// <summary>
    /// مشخصات و راه ارتباطی صاحب نرم‌افزار.
    /// </summary>
    /// <remarks>
    /// نگارش برنامه هم نشان داده می‌شود: وقتی کاربر زنگ می‌زند، اولین چیزی که
    /// پشتیبانی لازم دارد همین است و پرسیدنش از پای تلفن وقت می‌گیرد.
    /// <para>
    /// متن‌ها در فایل‌های زبان‌اند نه اینجا، تا تغییر شماره‌ی تماس نیازی به
    /// کامپایل دوباره نداشته باشد.
    /// </para>
    /// </remarks>
    private void OnAbout(object sender, RoutedEventArgs e)
    {
        string version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "?";

        Msg.Show(
            Loc.T("About.Product") + "\n" +
            Loc.T("About.Version", version) + "\n\n" +
            Loc.T("About.Owner") + "\n" +
            Loc.T("About.Phone"),
            Loc.T("About.Title"), MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnLanguagePersian(object sender, RoutedEventArgs e) =>
        SwitchLanguage(AppLanguage.Persian);

    private void OnLanguageEnglish(object sender, RoutedEventArgs e) =>
        SwitchLanguage(AppLanguage.English);

    /// <summary>تعویض زبان بدون راه‌اندازی مجدد، و ماندگار کردن انتخاب.</summary>
    private void SwitchLanguage(AppLanguage language)
    {
        Loc.Current.Language = language;
        Loc.Current.SaveChoice();
        Log.Information("UI language switched to {Language}", language);
    }

    /// <summary>
    /// پرتاب عمدی خطا برای آزمودن مسیر گزارش خطا.
    /// فقط در ساخت Debug دیده می‌شود؛ در نسخه‌ی نهایی پنهان است.
    /// </summary>
    private void OnTestCrash(object sender, RoutedEventArgs e) =>
        throw new InvalidOperationException("آزمون عمدی گزارش خطا — این یک خطای واقعی نیست.");

    private void OnHelp(object sender, RoutedEventArgs e) =>
        Msg.Show(
            "ابزارها:\n" +
            "  S — انتخاب\n" +
            "  P — لوله\n\n" +
            "ترسیم لوله: کلیک برای شروع، کلیک‌های بعدی زنجیره می‌سازند.\n" +
            "جهت روی شش محور ایزومتریک قفل می‌شود و طول به مضرب ۵ سانتی‌متر گرد می‌گردد.\n" +
            "نزدیک شدن به گره‌ی موجود، به آن می‌چسبد.\n\n" +
            "راست‌کلیک یا Esc — پایان زنجیره\n" +
            "Delete — حذف انتخاب\n" +
            "Ctrl+Z / Ctrl+Y — واگرد / ازنو\n" +
            "درگ با دکمه‌ی وسط — جابه‌جایی\n" +
            "چرخ ماوس — زوم\n" +
            "F — نمایش کل نقشه",
            "راهنمای GasISO");

    // ==================== اطلاع‌رسانی تغییرات ====================

    private string _anchorText = "";

    /// <summary>نمایش نقطه‌ی فعال ترسیم دقیق.</summary>
    public string AnchorText { get => _anchorText; private set => Set(ref _anchorText, value); }

    private string _statusText = "";
    private string _cursorText = "";
    private string _sizingSummary = "";
    private string _selectionInfo = "";
    private string _toolHint = "";

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string CursorText { get => _cursorText; private set => Set(ref _cursorText, value); }
    public string SizingSummary { get => _sizingSummary; private set => Set(ref _sizingSummary, value); }
    public string SelectionInfo { get => _selectionInfo; private set => Set(ref _selectionInfo, value); }
    public string ToolHint { get => _toolHint; private set => Set(ref _toolHint, value); }

    private string _licenseText = "";
    public string LicenseText { get => _licenseText; private set => Set(ref _licenseText, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
