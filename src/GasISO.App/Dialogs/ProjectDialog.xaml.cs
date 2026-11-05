using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GasISO.Domain.Model;
using Serilog;

namespace GasISO.App.Dialogs;

public partial class ProjectDialog : Window
{
    private readonly ProjectMetadata _meta;

    /// <summary>موقعیت خوانده‌شده از لینک؛ تا «تأیید» زده نشود روی سند نمی‌نشیند.</summary>
    private SiteLocation _location = new();

    // تصویرها هم مثل موقعیت، روی نسخه‌ی کاری ویرایش می‌شوند و فقط با «تأیید»
    // روی سند می‌نشینند.
    //
    // پیش‌تر ImagePicker مستقیم روی شیء داخل ProjectMetadata می‌نوشت: انتخاب یا
    // حذف یک مهر با «انصراف» برنمی‌گشت، و چون علامت‌گذاری «ذخیره‌نشده» فقط در
    // OnOk انجام می‌شد، برنامه بدون هشدار بسته می‌شد و تغییر بی‌صدا از بین
    // می‌رفت. همان قاعده‌ای که PlanEditorWindow از اول داشت.
    private readonly EmbeddedImage _ownerSignature;
    private EmbeddedImage _siteSketch;
    private readonly EmbeddedImage _planImage;
    private readonly EmbeddedImage _approverStamp;

    /// <summary>مجموع ظرفیت مصرف‌کننده‌های نقشه — یکی از دو ورودی انتخاب نوع کنتور.</summary>
    private readonly double _totalDemandM3H;

    /// <summary>هنگام پرکردن برنامه‌ای کمبوی کنتور، رویدادش نباید کاری کند.</summary>
    private bool _syncingMeter;

    /// <summary>نقشه ثبت شده؟ آن‌وقت شماره و آدرس منجمدند.</summary>
    private readonly bool _frozen;

    /// <summary>شماره‌ی نقشه از اولین تأیید قفل است — ثبت‌شده یا نه.</summary>
    private readonly bool _numberLocked;

    /// <summary>موقعیت و کروکی از اولین تأیید قفل‌اند — ثبت‌شده یا نه.</summary>
    private readonly bool _locationLocked;

    /// <summary>مهر بازرس زده شده؟ آن‌وقت نام و کد بازرس هم زیر مُهرند.</summary>
    private readonly bool _inspectorStamped;

    /// <param name="totalDemandM3H">
    /// مجموع ظرفیت مصرف‌کننده‌ها، از خود نقشه. برای نمایش زنده‌ی نوع کنتور لازم
    /// است: کاربر زیربنا را همین‌جا وارد می‌کند و باید بلافاصله ببیند کنتور چه
    /// می‌شود، نه اینکه تا خروجی PDF صبر کند.
    /// </param>
    /// <param name="readOnlyReason">
    /// اگر سند فقط‌خواندنی است، دلیلش. دیالوگ باز می‌شود تا مشخصات دیده شوند،
    /// ولی «تأیید» غیرفعال است.
    /// </param>
    public ProjectDialog(ProjectMetadata meta, double totalDemandM3H = 0, string? readOnlyReason = null)
    {
        InitializeComponent();
        _meta = meta;
        _totalDemandM3H = totalDemandM3H;
        _frozen = meta.Registration is not null;
        _numberLocked = _frozen || meta.DrawingNumberLocked;
        _locationLocked = _frozen || meta.LocationLocked;
        _inspectorStamped = meta.Registration?.EndorsementOf(Domain.Licensing.StampKind.Inspector) is not null;

        _ownerSignature = meta.OwnerSignature.Copy();
        _siteSketch = meta.SiteSketch.Copy();
        _planImage = meta.PlanImage.Copy();
        _approverStamp = meta.ApproverStamp.Copy();

        OwnerBox.Text = meta.OwnerName ?? "";
        AddressBox.Text = meta.OwnerAddress ?? "";
        OwnerPhoneBox.Text = meta.OwnerPhone ?? "";
        FloorsBox.Text = meta.FloorCount?.ToString() ?? "";
        UnitsBox.Text = meta.UnitCount?.ToString() ?? "";
        HeatedBox.Text = meta.HeatedAreaM2?.ToString(CultureInfo.CurrentCulture) ?? "";
        TotalBox.Text = meta.TotalAreaM2?.ToString(CultureInfo.CurrentCulture) ?? "";
        DrawingNoBox.Text = meta.DrawingNumber ?? "";
        ReceiptBox.Text = meta.BankReceiptNumber ?? "";

        ConcealedRadio.IsChecked = meta.Installation == InstallationType.Concealed;
        ExposedRadio.IsChecked = meta.Installation == InstallationType.Exposed;

        // فیلدهای ۲۳، ۲۴، ۲۶
        ApprovalDateBox.Text = meta.ApprovalDate ?? "";
        ApproverBox.Text = meta.ApproverName ?? "";
        InspectorBox.Text = meta.InspectorName ?? "";
        InspectorCodeBox.Text = meta.InspectorCode ?? "";

        // فیلد ۲۴ — یک جایگاه واحد «مهر و امضا»، همان‌طور که روی برگه هم یک کادر
        // بیشتر ندارد. مهر بازرس (فیلد ۲۵) اینجا بارگذاری نمی‌شود: آن را خود بازرس
        // با لایسنس خودش و فرمان «زدن مهر…» روی نقشه‌ی ثبت‌شده می‌زند.
        ApprovalImages.Children.Add(
            new ImagePicker("مهر و امضای تأییدکننده", _approverStamp));
        InspectorStampNote.Text = meta.Registration?.EndorsementOf(Domain.Licensing.StampKind.Inspector) is { } e
            ? $"مهر بازرس زده شده است ({e.CustomerName}، {Licensing.LicenseService.Jalali(e.AtUtc)}). " +
              "نام و کد بازرس همراه آن مُهر شده‌اند و قابل تغییر نیستند."
            : "مهر بازرس پس از ثبت نقشه با «مشخصات ‹ زدن مهر…» زده می‌شود — فقط با لایسنسی که نقش «بازرس» دارد.";

        // فیلدهای ۶/۲۰، ۷ و تصویر پلان
        RefreshImageSlots();

        // فیلد ۷ — موقعیت جغرافیایی
        _location = new SiteLocation
        {
            Latitude = meta.Location.Latitude,
            Longitude = meta.Location.Longitude,
            SourceUrl = meta.Location.SourceUrl
        };
        LocationLinkBox.Text = _location.SourceUrl ?? "";
        ShowLocation();

        // فیلد ۲۲ و آدرس ملک — پس از ثبت منجمدند.
        ShowLocks(readOnlyReason);

        // بند ۳ توضیحات و بند ۳ تعهدات — گزینه‌های تیک‌دار کادر عنوان.
        ShowServiceLineChoice();
        BuildApplianceBoxes();

        // نوع کنتور — پس از پر شدن کادر زیربنا، چون مقدارش را می‌خواند.
        BuildMeterTypeList();
        ShowMeterType();

        // زیربنای حرارتی یکی از دو ورودی است؛ با تایپ کاربر، نتیجه تازه می‌شود.
        // اتصال اینجا انجام می‌شود نه در XAML، تا رویداد وسط InitializeComponent
        // به فیلدهای هنوز-تهی نرسد — همان تله‌ای که ویرایشگر پلان یک بار خورد.
        HeatedBox.TextChanged += (_, _) => ShowMeterType();
    }

    // ==================== قفل‌ها ====================

    /// <summary>
    /// نشان دادن آنچه منجمد یا فقط‌خواندنی است.
    /// </summary>
    /// <remarks>
    /// <b>شماره‌ی نقشه پس از ثبت به هیچ وجه قابل تغییر نیست</b> — تصمیم صریح
    /// کارفرما. نگارش ۱٫۵ دکمه‌ی «تغییر شماره…» داشت که با یک پیام هشدار قفل را
    /// باز می‌کرد؛ از ۲٫۰ آن دکمه حذف شده، چون شماره حالا بخشی از گواهی ثبتی است که
    /// یک توکن پایش پرداخت شده. آدرس ملک هم به همین دلیل منجمد است.
    /// </remarks>
    private void ShowLocks(string? readOnlyReason)
    {
        Freeze(AddressBox, _frozen, "این نقشه ثبت شده و آدرس ملک قابل تغییر نیست.");
        Freeze(DrawingNoBox, _numberLocked,
            "شماره‌ی نقشه قفل است و به هیچ وجه تغییر نمی‌کند. برای شماره‌ی دیگر، نقشه‌ی تازه بسازید.");
        Freeze(InspectorBox, _inspectorStamped, "نام بازرس همراه مهرش مُهر شده است.");
        Freeze(InspectorCodeBox, _inspectorStamped, "کد بازرس همراه مهرش مُهر شده است.");

        // موقعیت و کروکی: پس از اولین انتخاب و تأیید، کروکی تازه = نقشه‌ی تازه.
        if (_locationLocked)
        {
            const string why = "موقعیت و کروکی این نقشه قفل است. برای موقعیت یا کروکی دیگر، نقشه‌ی تازه بسازید.";
            Freeze(LocationLinkBox, true, why);
            PickOnMapButton.IsEnabled = false;
            ClearLocation.IsEnabled = false;
            LocationLockNote.Text = why;
            LocationLockNote.Visibility = Visibility.Visible;
        }

        OkButton.IsEnabled = readOnlyReason is null;

        string? text = readOnlyReason
            ?? (_meta.Registration is { } reg
                ? $"این نقشه در {Licensing.LicenseService.Jalali(reg.RegisteredAtUtc)} ثبت شده است. " +
                  "شماره‌ی نقشه، آدرس ملک، موقعیت، کروکی و مهرهای مجری قابل تغییر نیستند."
                : _numberLocked
                    ? "شماره‌ی نقشه قفل است؛ برای شماره‌ی دیگر نقشه‌ی تازه بسازید."
                    : null);

        LockBanner.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        if (text is null) return;

        var color = readOnlyReason is null
            ? System.Windows.Media.Color.FromRgb(0x2E, 0x74, 0xB5)
            : System.Windows.Media.Color.FromRgb(0xB0, 0x3A, 0x2E);
        LockBannerText.Text = text;
        LockBannerText.Foreground = new System.Windows.Media.SolidColorBrush(color);
        LockBanner.BorderBrush = new System.Windows.Media.SolidColorBrush(color);
        LockBanner.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromArgb(0x14, color.R, color.G, color.B));
    }

    private static void Freeze(TextBox box, bool frozen, string reason)
    {
        box.IsReadOnly = frozen;
        box.Background = frozen ? System.Windows.Media.Brushes.WhiteSmoke : System.Windows.Media.Brushes.White;
        box.ToolTip = frozen ? reason : null;
    }

    /// <summary>
    /// پرسش قفل پیش از اولین تأییدِ شماره و موقعیت/کروکی. پیش‌فرض «نه» — قفل
    /// برگشت ندارد.
    /// </summary>
    /// <returns>کدام قفل‌ها باید روی سند بنشینند؛ <c>null</c> یعنی کاربر پشیمان شد.</returns>
    private (bool Number, bool Location)? ConfirmLocks()
    {
        bool number = !_numberLocked && Trimmed(DrawingNoBox.Text) is not null;
        bool location = !_locationLocked && (_location.HasValue || !_siteSketch.IsEmpty);
        if (!number && !location) return (false, false);

        var lines = new List<string>();
        if (number)
            lines.Add("شماره‌ی نقشه:\n   " + Trimmed(DrawingNoBox.Text) +
                      "\n   پس از تأیید به هیچ وجه قابل تغییر نیست؛ شماره‌ی دیگر یعنی نقشه‌ی تازه.");
        if (location)
            lines.Add("موقعیت و کروکی محل:\n   پس از تأیید قابل تغییر نیستند؛ موقعیت یا کروکی " +
                      "دیگر یعنی نقشه‌ی تازه.");

        var answer = Msg.Show(
            string.Join("\n\n", lines) + "\n\nدرست وارد شده‌اند و قفل شوند؟",
            "قفل مشخصات نقشه", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return answer == MessageBoxResult.Yes ? (number, location) : null;
    }

    // ==================== گزینه‌های تیک‌دار ====================

    /// <summary>
    /// بند ۳ توضیحات — تک‌انتخابی، به‌علاوه‌ی حالت «تعیین‌نشده».
    /// </summary>
    /// <remarks>
    /// «تعیین‌نشده» یک گزینه‌ی واقعی است، نه نبودِ انتخاب: روی برگه هر دو مربع
    /// خالی می‌مانند تا مجری روی کاغذ تیک بزند. بدون این گزینه، کاربر پس از
    /// یک انتخاب اشتباه راهی برای برگشتن نداشت.
    /// </remarks>
    private void ShowServiceLineChoice()
    {
        ServiceLineInstalledRadio.IsChecked = _meta.ServiceLineInstalled == true;
        ServiceLineNotInstalledRadio.IsChecked = _meta.ServiceLineInstalled == false;
        ServiceLineUnsetRadio.IsChecked = _meta.ServiceLineInstalled is null;
    }

    private bool? ReadServiceLineChoice() =>
        ServiceLineInstalledRadio.IsChecked == true ? true
        : ServiceLineNotInstalledRadio.IsChecked == true ? false
        : null;

    /// <summary>
    /// بند ۳ تعهدات — چندانتخابی؛ چک‌باکس‌ها از فهرست گزینه‌ها ساخته می‌شوند.
    /// </summary>
    /// <remarks>
    /// در کد ساخته می‌شوند نه در XAML، تا فهرست فقط یک مرجع داشته باشد
    /// (<c>Obligations.Appliances</c>) — همان قاعده‌ی پالت رنگ پلان و کمبوی
    /// نوع کنتور. افزودن گزینه‌ی تازه به بند، خودش اینجا ظاهر می‌شود.
    /// </remarks>
    private void BuildApplianceBoxes()
    {
        ApplianceBoxes.Children.Clear();

        foreach (var appliance in Export.Obligations.Appliances)
            ApplianceBoxes.Children.Add(new CheckBox
            {
                Content = Export.Obligations.NameOf(appliance),
                Tag = appliance,
                IsChecked = _meta.RequiredAppliances.Contains(appliance),
                Margin = new Thickness(0, 3, 0, 3)
            });
    }

    private List<RequiredAppliance> ReadApplianceChoices() =>
        ApplianceBoxes.Children.OfType<CheckBox>()
            .Where(b => b.IsChecked == true)
            .Select(b => (RequiredAppliance)b.Tag)
            .ToList();

    // ==================== نوع کنتور ====================

    /// <summary>
    /// پر کردن کمبوی نوع کنتور: «خودکار» به‌علاوه‌ی همه‌ی کلاس‌های جدول.
    /// </summary>
    /// <remarks>
    /// فهرست از <see cref="MeterCatalog"/> ساخته می‌شود نه از XAML، تا اگر روزی
    /// جدول ردیف تازه‌ای بگیرد خودش اینجا ظاهر شود — همان قاعده‌ی پالت رنگ پلان.
    /// </remarks>
    private void BuildMeterTypeList()
    {
        _syncingMeter = true;
        try
        {
            MeterTypeBox.Items.Clear();
            MeterTypeBox.Items.Add(new ComboBoxItem { Content = "خودکار (از جدول)", Tag = null });

            foreach (var meterClass in MeterCatalog.Classes)
                MeterTypeBox.Items.Add(new ComboBoxItem
                { Content = meterClass.Name, Tag = meterClass.Name });

            MeterTypeBox.SelectedIndex = 0;

            // کلید ناشناخته به «خودکار» برمی‌گردد، نه اینکه ردیف جعلی بسازد.
            if (MeterCatalog.ByName(_meta.MeterTypeOverride)?.Name is { } saved)
                foreach (ComboBoxItem item in MeterTypeBox.Items)
                    if ((item.Tag as string) == saved) { MeterTypeBox.SelectedItem = item; break; }
        }
        finally
        {
            _syncingMeter = false;
        }
    }

    private void OnMeterTypeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingMeter) return;
        ShowMeterType();
    }

    /// <summary>
    /// توضیح کنار کمبو: نتیجه‌ی جدول، یا دلیل تعیین‌نشدنش.
    /// </summary>
    /// <remarks>
    /// در حالت دستی هم نتیجه‌ی جدول نشان داده می‌شود، تا مهندس بداند از محاسبه
    /// چقدر فاصله گرفته — همان کاری که پنل سایز لوله می‌کند
    /// (<c>3/4" (دستی، محاسبه: 1")</c>).
    /// </remarks>
    private void ShowMeterType()
    {
        var auto = MeterCatalog.Select(_totalDemandM3H, ParseDouble(HeatedBox.Text));
        bool manual = (MeterTypeBox.SelectedItem as ComboBoxItem)?.Tag is string;

        if (auto.Class is { } computed)
        {
            MeterTypeNote.Text = manual
                ? $"محاسبه‌ی جدول: {computed.Name}"
                : $"ظرفیت {_totalDemandM3H:0.##} m³/h — {computed.Name}";
            return;
        }

        MeterTypeNote.Text = manual
            ? auto.Problem ?? ""
            : "! " + (auto.Problem ?? "");
    }

    /// <summary>ساخت دوباره‌ی کادرهای تصویر — پس از پر شدن خودکار کروکی لازم است.</summary>
    /// <remarks>
    /// مهر و امضای مالک <b>یک</b> جایگاه است، نه دو تا: روی برگه هم یک کادر
    /// بیشتر ندارند و کاربر معمولاً یک تصویر اسکن‌شده دارد که هر دو در آن است.
    /// </remarks>
    private void RefreshImageSlots()
    {
        ImageSlots.Children.Clear();
        ImageSlots.Children.Add(new ImagePicker("مهر و امضای مالک", _ownerSignature));
        var sketch = new ImagePicker("کروکی محل", _siteSketch);
        if (_locationLocked)
            sketch.Lock("کروکی این نقشه قفل است. برای کروکی دیگر، نقشه‌ی تازه بسازید.");
        ImageSlots.Children.Add(sketch);
        ImageSlots.Children.Add(new ImagePicker("تصویر پلان", _planImage));
    }

    // ==================== موقعیت روی نقشه ====================

    private void OnLocationLinkChanged(object sender, TextChangedEventArgs e)
    {
        // خالی کردن کادر یعنی «هنوز چیزی نچسبانده‌ام»، نه «موقعیت را پاک کن»؛
        // پاک کردن دکمه‌ی خودش را دارد تا تصادفی اتفاق نیفتد.
        if (string.IsNullOrWhiteSpace(LocationLinkBox.Text))
        {
            ShowLocation();
            return;
        }

        if (SiteLocation.TryParse(LocationLinkBox.Text) is { } parsed)
            _location = parsed;

        ShowLocation(unreadable: SiteLocation.TryParse(LocationLinkBox.Text) is null);
    }

    private void ShowLocation(bool unreadable = false)
    {
        bool has = _location.HasValue;

        OpenNeshan.IsEnabled = has;
        OpenBalad.IsEnabled = has;
        OpenGoogle.IsEnabled = has;

        LocationStatus.Text = unreadable
            ? "از این متن مختصاتی خوانده نشد. لینک کامل را بچسبانید یا مختصات را به شکل «35.700100, 51.337800» بنویسید."
            : has
                ? $"موقعیت ثبت شد:  {_location.Format()}"
                : "هنوز موقعیتی ثبت نشده است.";
    }

    private void OnOpenMap(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        if (!Enum.TryParse<MapProvider>(tag, out var provider)) return;
        if (_location.UrlFor(provider) is not { } url) return;

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            // نبودن مرورگر پیش‌فرض نباید دیالوگ را از کار بیندازد.
            Log.Warning(ex, "Opening map link failed: {Url}", url);
            LocationStatus.Text = "باز کردن مرورگر ممکن نشد. مختصات: " + _location.Format();
        }
    }

    private void OnPickOnMap(object sender, RoutedEventArgs e)
    {
        var picker = new MapPickerWindow(_location.HasValue ? _location : null) { Owner = this };
        if (picker.ShowDialog() != true) return;

        _location = picker.Result;
        LocationLinkBox.Text = _location.SourceUrl ?? "";

        // کروکی روی نسخه‌ی کاری می‌نشیند، نه مستقیم روی سند: «انصراف» این
        // دیالوگ باید آن را هم برگرداند.
        if (picker.Sketch is { IsEmpty: false } sketch)
        {
            _siteSketch = sketch;
            RefreshImageSlots();
        }

        ShowLocation();
    }

    private void OnClearLocation(object sender, RoutedEventArgs e)
    {
        _location = new SiteLocation();
        LocationLinkBox.Text = "";
        ShowLocation();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        // پرسش قفل پیش از نوشتن هر چیزی: «نه» دیالوگ را باز نگه می‌دارد تا اصلاح شود.
        if (ConfirmLocks() is not { } locks) return;

        _meta.OwnerName = Trimmed(OwnerBox.Text);
        // فیلدهای منجمد حتی اگر کادرشان به هر دلیلی عوض شده باشد نوشته نمی‌شوند —
        // نگهبان دوم پشت IsReadOnly.
        if (!_frozen) _meta.OwnerAddress = Trimmed(AddressBox.Text);
        _meta.OwnerPhone = Trimmed(OwnerPhoneBox.Text);
        _meta.FloorCount = ParseInt(FloorsBox.Text);
        _meta.UnitCount = ParseInt(UnitsBox.Text);
        _meta.HeatedAreaM2 = ParseDouble(HeatedBox.Text);
        _meta.TotalAreaM2 = ParseDouble(TotalBox.Text);
        if (!_numberLocked)
        {
            _meta.DrawingNumber = Trimmed(DrawingNoBox.Text);
            if (locks.Number) _meta.DrawingNumberLocked = true;
        }
        _meta.BankReceiptNumber = Trimmed(ReceiptBox.Text);
        _meta.ApprovalDate = Trimmed(ApprovalDateBox.Text);
        _meta.ApproverName = Trimmed(ApproverBox.Text);
        if (!_inspectorStamped)
        {
            _meta.InspectorName = Trimmed(InspectorBox.Text);
            _meta.InspectorCode = Trimmed(InspectorCodeBox.Text);
        }

        _meta.Installation = ConcealedRadio.IsChecked == true ? InstallationType.Concealed
                           : ExposedRadio.IsChecked == true ? InstallationType.Exposed
                           : null;

        // گزینه‌های تیک‌دار برگه و نوع کنتور. تا نسخه‌ی ۲.۰.۰ این سه سطر نبودند:
        // دیالوگ تیک‌ها را نشان می‌داد ولی هرگز روی سند نمی‌نوشت، پس روی برگه‌ی
        // چاپی همه‌ی مربع‌ها خالی می‌ماندند و کنتور دستی هم نادیده گرفته می‌شد.
        _meta.ServiceLineInstalled = ReadServiceLineChoice();
        _meta.RequiredAppliances = ReadApplianceChoices();
        _meta.MeterTypeOverride = (MeterTypeBox.SelectedItem as ComboBoxItem)?.Tag as string;

        if (!_locationLocked)
        {
            _meta.Location = _location;
            _meta.SiteSketch = _siteSketch;
            if (locks.Location) _meta.LocationLocked = true;
        }

        // تصویرها تازه اینجا روی سند می‌نشینند.
        _meta.OwnerSignature = _ownerSignature;
        _meta.PlanImage = _planImage;
        _meta.ApproverStamp = _approverStamp;

        DialogResult = true;
    }

    private static string? Trimmed(string s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>ورودی نامعتبر به null تبدیل می‌شود، نه اینکه دیالوگ خطا بدهد.</summary>
    private static int? ParseInt(string s) =>
        int.TryParse(Normalize(s), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
            ? v : null;

    /// <summary>مثل <see cref="ParseInt"/>، به‌علاوه‌ی رد کردن NaN و بی‌نهایت.</summary>
    /// <remarks>
    /// <c>double.TryParse</c> برای متن‌های «NaN» و «Infinity» و برای سرریز نمایی
    /// مثل <c>1E400</c> مقدار نامتناهی برمی‌گرداند و <c>true</c> می‌دهد. چنین
    /// عددی اگر در مشخصات پروژه بنشیند، هنگام ذخیره‌ی فایل نقشه
    /// <c>System.Text.Json</c> استثنا می‌دهد و برنامه کرش می‌کند.
    /// همین نگهبان در <c>MainWindow.Precise.ParseLength</c> هم هست.
    /// </remarks>
    private static double? ParseDouble(string s) =>
        double.TryParse(Normalize(s), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            && double.IsFinite(v) ? v : null;

    /// <summary>ارقام فارسی و عربی به لاتین تبدیل می‌شوند تا کاربر مجبور به تغییر صفحه‌کلید نباشد.</summary>
    private static string Normalize(string s)
    {
        var chars = s.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '۰' && chars[i] <= '۹')          // ۰-۹ فارسی
                chars[i] = (char)(chars[i] - '۰' + '0');
            else if (chars[i] >= '٠' && chars[i] <= '٩')     // ٠-٩ عربی
                chars[i] = (char)(chars[i] - '٠' + '0');
            else if (chars[i] == '٫') chars[i] = '.';             // ممیز عربی
        }
        return new string(chars);
    }
}
