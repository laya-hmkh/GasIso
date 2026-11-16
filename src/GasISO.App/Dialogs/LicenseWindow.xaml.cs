using System.IO;
using System.Windows;
using System.Windows.Media;
using GasISO.App.Licensing;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Microsoft.Win32;
using Serilog;

namespace GasISO.App.Dialogs;

/// <summary>
/// وضعیت لایسنس، کد دستگاه، ساخت درخواست فعال‌سازی و نصب لایسنس.
/// </summary>
public partial class LicenseWindow : Window
{
    private readonly LicenseService _license;
    private readonly ContractorInfo _contractor;
    private readonly ContractorDirectory _directory;
    private readonly OwnStampBook _own;
    private readonly string _ownPath;

    /// <summary>آیا در این پنجره لایسنسی نصب شد؟ پنجره‌ی اصلی باید وضعیتش را تازه کند.</summary>
    public bool Installed { get; private set; }

    internal LicenseWindow(LicenseService license, ContractorInfo contractor, ContractorDirectory directory,
                           OwnStampBook own, string ownPath)
    {
        InitializeComponent();
        _license = license;
        _contractor = contractor;
        _directory = directory;
        _own = own;
        _ownPath = ownPath;

        // نقش‌های پیشنهادی: همان‌های لایسنس فعلی (تمدید)؛ وگرنه شرکت، که رایج‌ترین است.
        var roles = license.Status.License?.Roles ?? LicenseRole.Company;
        RoleInspector.IsChecked = roles.HasFlag(LicenseRole.Inspector);
        RoleUnion.IsChecked = roles.HasFlag(LicenseRole.Union);
        RoleCompany.IsChecked = roles.HasFlag(LicenseRole.Company);

        MachineIdBox.Text = license.MachineId;
        NameBox.Text = license.Status.License?.CustomerName ?? contractor.CompanyName ?? "";
        CodeBox.Text = license.Status.License?.CompanyCode ?? contractor.CompanyCode ?? "";
        DevWarning.Visibility = ProductKey.IsDevelopment ? Visibility.Visible : Visibility.Collapsed;

        ShowStatus();
        ShowRequestStamps();
    }

    // ==================== وضعیت ====================

    private void ShowStatus()
    {
        var s = _license.Status;
        var now = DateTime.UtcNow;

        (string title, Color color) = s.State switch
        {
            LicenseState.Active => ("لایسنس فعال است", Color.FromRgb(0x1E, 0x84, 0x49)),
            LicenseState.QuotaExhausted => ("توکن‌های لایسنس تمام شده", Color.FromRgb(0xC2, 0x6A, 0x00)),
            LicenseState.Missing => ("لایسنسی نصب نشده — حالت نمایش", Color.FromRgb(0x5D, 0x6D, 0x7E)),
            _ => ("لایسنس غیرفعال — حالت نمایش", Color.FromRgb(0xB0, 0x00, 0x20))
        };

        StateTitle.Text = title;
        StateTitle.Foreground = new SolidColorBrush(color);
        StateBanner.Background = new SolidColorBrush(Color.FromArgb(0x18, color.R, color.G, color.B));
        StateBanner.BorderBrush = new SolidColorBrush(color);
        StateBanner.BorderThickness = new Thickness(1);

        StateDetail.Text = s.State switch
        {
            LicenseState.Missing =>
                "برنامه نقشه‌ها را باز می‌کند و نشان می‌دهد، ولی ویرایش، ثبت و خروجی " +
                "بدون لایسنس ممکن نیست." + (s.Detail is null ? "" : "\n\n" + s.Detail),
            LicenseState.Active => s.DaysLeft(now) <= 3
                ? $"فقط {s.DaysLeft(now)} روز تا پایان دوره مانده — برای تمدید درخواست بفرستید."
                : s.License is { CanDraw: true }
                    ? "ثبت نقشه‌ی تازه، زدن مهر و خروجی گرفتن ممکن است. هر نقشه‌ای که ثبت کنید یا مهر بزنید یک توکن."
                    : "نقشه‌هایی را که برایتان فرستاده‌اند باز کنید و مهر خودتان را بزنید — هر نقشه یک توکن.",
            LicenseState.QuotaExhausted =>
                "نقشه‌های ثبت‌شده هنوز ویرایش و دوباره چاپ می‌شوند، ولی نقشه‌ی تازه‌ای ثبت یا مهر نمی‌شود.",
            _ => LicensePolicy.Describe(s.State) + (s.Detail is null ? "" : "\n\n" + s.Detail)
        };

        var license = s.License;
        DetailsGrid.Visibility = license is null ? Visibility.Collapsed : Visibility.Visible;
        if (license is null) return;

        CustomerText.Text = license.CompanyCode is null
            ? license.CustomerName
            : $"{license.CustomerName}  (کد {license.CompanyCode})";

        // لایسنسی که روی این رایانه به کار نمی‌آید (مال دستگاه دیگر، منقضی، دستکاری)
        // نباید «۳۰ روز مانده» و «۳۰ باقی‌مانده» نشان دهد — کاربر فکر می‌کرد هنوز
        // اعتبار دارد. بازه‌ی تاریخ می‌ماند، چون برای تماس با پشتیبانی به کار می‌آید.
        bool usable = s.State is LicenseState.Active or LicenseState.QuotaExhausted;
        PeriodText.Text =
            $"{LicenseService.Jalali(license.ValidFromUtc)} تا {LicenseService.Jalali(license.ValidUntilUtc)}" +
            (usable ? $"  —  {s.DaysLeft(now)} روز مانده" : "");
        QuotaText.Text = usable ? $"{s.Used} از {s.Quota} مصرف شده · {s.Remaining} باقی‌مانده" : "—";
        QuotaBar.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
        QuotaBar.Value = s.Quota == 0 ? 0 : (double)s.Used / s.Quota;
        // چک‌باکس واقعیِ فقط‌نمایشی، نه نویسه‌های ☑/☐ — آن دو از دو قلم متفاوت می‌آمدند و
        // مربع خالی کوچک‌تر از تیک‌خورده دیده می‌شد (۱۴۰۵/۰۸/۱۸).
        RolesPanel.Children.Clear();
        foreach (var r in StampRoles.All)
            RolesPanel.Children.Add(new System.Windows.Controls.CheckBox
            {
                Content = StampRoles.Name(r),
                IsChecked = license.HasRole(r),
                IsHitTestVisible = false,
                Focusable = false,
                Margin = new Thickness(0, 0, 14, 0)
            });
        StampsText.Text = string.Join("، ", StampRoles.All
            .Where(license.HasRole)
            .Select(r => $"{license.StampsOf(StampRoles.KindOf(r)).Count()} مهر {StampRoles.Name(r)}"));
    }

    private LicenseRole RequestedRoles =>
        (RoleInspector.IsChecked == true ? LicenseRole.Inspector : LicenseRole.None) |
        (RoleUnion.IsChecked == true ? LicenseRole.Union : LicenseRole.None) |
        (RoleCompany.IsChecked == true ? LicenseRole.Company : LicenseRole.None);

    private void OnRolesChanged(object sender, RoutedEventArgs e) => ShowRequestStamps();

    /// <summary>
    /// کمبودهای درخواست: برای هر نقش تیک‌خورده دست‌کم یک مهر از همان نوع لازم است.
    /// </summary>
    /// <summary>کمبودهایی که جلوی ساخت درخواست را می‌گیرند.</summary>
    private static List<string> RequestProblems(ActivationRequest request)
    {
        var problems = new List<string>();
        if (request.Roles == LicenseRole.None)
            problems.Add("دست‌کم یک نقش را تیک بزنید.");
        if (request.Stamps.Count > License.MaxStamps)
            problems.Add($"بیش از سقف {License.MaxStamps} مهر — چند شرکت را از دفترچه حذف کنید.");
        return problems;
    }

    /// <summary>
    /// نقش بی‌مهر: درخواست ساخته می‌شود (تصمیم کارفرما، ۱۴۰۵/۰۸/۱۵) و لایسنسش کار می‌کند،
    /// فقط مهر آن نقش روی برگه نمی‌آید تا با تمدید اضافه شود.
    /// </summary>
    private static List<string> RequestNotes(ActivationRequest request) =>
        [.. StampRoles.All
            .Where(r => request.Roles.HasFlag(r) && !request.Stamps.Any(s => s.Kind == StampRoles.KindOf(r)))
            .Select(r => $"مهر {StampRoles.Name(r)} بارگذاری نشده (اختیاری) — «مهرهای من…». " +
                         "بی‌آن هم کار می‌کند؛ مهر را بعداً با تمدید اضافه کنید.")];

    private void ShowRequestStamps()
    {
        var request = _license.CreateRequest("x", null, RequestedRoles, _contractor, _directory, _own);
        var problems = RequestProblems(request);
        var notes = RequestNotes(request);

        string stamps = string.Join("، ", StampRoles.All
            .Where(r => request.Roles.HasFlag(r))
            .Select(r => $"{request.Stamps.Count(s => s.Kind == StampRoles.KindOf(r))} مهر {StampRoles.Name(r)}"));

        RequestStampsText.Text = problems.Count > 0
            ? "⚠ " + string.Join("\n⚠ ", problems)
            : "همراه درخواست: " + stamps + string.Concat(notes.Select(n => "\nⓘ " + n));
        RequestStampsText.Foreground = new SolidColorBrush(problems.Count > 0
            ? Color.FromRgb(0xB0, 0x3A, 0x2E)
            : notes.Count > 0 ? Color.FromRgb(0x7A, 0x5B, 0x00) : Color.FromRgb(0x55, 0x55, 0x55));
    }

    private void OnMyStamps(object sender, RoutedEventArgs e)
    {
        var dialog = new MyStampsDialog(_own, _license) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        try
        {
            _own.Save(_ownPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Saving own stamps failed");
            Msg.Show($"ذخیره‌ی مهرها ممکن نشد:\n{ex.Message}", "مهرهای من",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        ShowRequestStamps();
    }

    // ==================== کارها ====================

    private void OnCopyMachineId(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_license.MachineId);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // کلیپ‌بورد گاهی موقتاً در دست برنامه‌ی دیگری است؛ کاربر می‌تواند دستی بردارد.
            MachineIdBox.SelectAll();
            MachineIdBox.Focus();
        }
    }

    private void OnCreateRequest(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            Msg.Show("نام دارنده‌ی لایسنس را بنویسید: نام شرکت، نام اتحادیه، یا نام بازرس.", "درخواست فعال‌سازی",
                MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        var request = _license.CreateRequest(NameBox.Text, CodeBox.Text, RequestedRoles,
                                             _contractor, _directory, _own);

        // فقط نبودِ نقش جلوی درخواست را می‌گیرد؛ نقش بی‌مهر مجاز است.
        if (RequestProblems(request) is { Count: > 0 } problems)
        {
            Msg.Show("این درخواست هنوز کامل نیست:\n\n• " + string.Join("\n• ", problems),
                "درخواست فعال‌سازی", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = LicenseCodec.RequestDialogFilter,
            DefaultExt = LicenseCodec.RequestExtension,
            AddExtension = true,
            FileName = "درخواست-" + string.Concat(NameBox.Text.Trim().Split(Path.GetInvalidFileNameChars())) +
                       LicenseCodec.RequestExtension,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, LicenseCodec.WriteRequest(request));
            Log.Information("Activation request written to {Path} ({Roles}, {Stamps} stamps)",
                            dialog.FileName, request.Roles, request.Stamps.Count);
            Msg.Show(
                "فایل درخواست ساخته شد. آن را برای پشتیبانی بفرستید:\n\n" + dialog.FileName,
                "درخواست فعال‌سازی", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Msg.Show($"ذخیره‌ی فایل ممکن نشد:\n{ex.Message}", "درخواست فعال‌سازی",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnImportLicense(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = LicenseCodec.LicenseDialogFilter,
            DefaultExt = LicenseCodec.LicenseExtension
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var status = _license.Install(File.ReadAllText(dialog.FileName));
            Installed = true;
            ShowStatus();

            Msg.Show(
                $"لایسنس نصب شد.\n\n{status.License!.CustomerName}\n" +
                $"نقش‌ها: {StampRoles.Describe(status.License.Roles)}\n" +
                $"تا {LicenseService.Jalali(status.License.ValidUntilUtc)} · {status.Remaining} توکن",
                "لایسنس", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (LicenseException ex)
        {
            Log.Warning(ex, "License import failed for {Path}", dialog.FileName);
            Msg.Show(ex.Message, "نصب لایسنس", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Msg.Show($"خواندن فایل ممکن نشد:\n{ex.Message}", "نصب لایسنس",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
