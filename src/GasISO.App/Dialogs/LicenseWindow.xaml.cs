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

    /// <summary>آیا در این پنجره لایسنسی نصب شد؟ پنجره‌ی اصلی باید وضعیتش را تازه کند.</summary>
    public bool Installed { get; private set; }

    internal LicenseWindow(LicenseService license, ContractorInfo contractor, ContractorDirectory directory)
    {
        InitializeComponent();
        _license = license;
        _contractor = contractor;
        _directory = directory;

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
            LicenseState.QuotaExhausted => ("سهمیه‌ی نقشه تمام شده", Color.FromRgb(0xC2, 0x6A, 0x00)),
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
                : "ثبت نقشه‌ی تازه و خروجی گرفتن ممکن است.",
            LicenseState.QuotaExhausted =>
                "نقشه‌های ثبت‌شده هنوز ویرایش و دوباره چاپ می‌شوند، ولی نقشه‌ی تازه‌ای ثبت نمی‌شود.",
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
        StampsText.Text =
            $"{license.Stamps.Count(x => x.Kind == StampKind.Company)} مهر شرکت، " +
            $"{license.Stamps.Count(x => x.Kind == StampKind.Union)} مهر اتحادیه";
    }

    private void ShowRequestStamps()
    {
        var request = _license.CreateRequest("x", null, _contractor, _directory);
        int company = request.Stamps.Count(x => x.Kind == StampKind.Company);
        int union = request.Stamps.Count(x => x.Kind == StampKind.Union);

        RequestStampsText.Text = request.Stamps.Count == 0
            ? "⚠ هیچ مهری پیدا نشد. اول در «مشخصات مجری» مهر شرکت را بارگذاری کنید — " +
              "بدون آن، لایسنس هیچ مهری ندارد و هیچ نقشه‌ای ثبت نمی‌شود."
            : $"همراه درخواست: {company} مهر شرکت و {union} مهر اتحادیه" +
              (request.Stamps.Count > License.MaxStamps
                  ? $"\n⚠ بیش از سقف {License.MaxStamps} مهر — چند شرکت را از دفترچه حذف کنید."
                  : "");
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
            Msg.Show("نام شرکت را بنویسید.", "درخواست فعال‌سازی",
                MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        var request = _license.CreateRequest(NameBox.Text, CodeBox.Text, _contractor, _directory);

        if (request.Stamps.Count == 0 &&
            Msg.Show(
                "هیچ مهری همراه این درخواست نیست، پس لایسنس هیچ مهری نخواهد داشت و " +
                "نمی‌توانید نقشه‌ای ثبت کنید.\n\nبا این حال درخواست ساخته شود؟",
                "درخواست فعال‌سازی", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        if (request.Stamps.Count > License.MaxStamps)
        {
            Msg.Show(
                $"این درخواست {request.Stamps.Count} مهر دارد؛ سقف هر لایسنس {License.MaxStamps} مهر است.\n" +
                "شرکت‌هایی را که دیگر لازم ندارید از دفترچه‌ی «مشخصات مجری» حذف کنید.",
                "درخواست فعال‌سازی", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            Log.Information("Activation request written to {Path} ({Stamps} stamps)",
                            dialog.FileName, request.Stamps.Count);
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
                $"تا {LicenseService.Jalali(status.License.ValidUntilUtc)} · {status.Remaining} نقشه",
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
