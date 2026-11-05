using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// تأیید ثبت نقشه — لحظه‌ای که یک توکن مصرف می‌شود و سه چیز برای همیشه منجمد.
/// </summary>
/// <remarks>
/// <b>چرا شماره باید دوباره تایپ شود:</b> شماره‌ی نقشه را نظام مهندسی می‌دهد و
/// پس از ثبت به هیچ وجه قابل تغییر نیست. اگر با یک غلط تایپی ثبت شود، تنها راه
/// ثبت تازه است — یعنی یک توکن دیگر. دکمه‌ی «بله» برای چنین تصمیمی کافی نیست؛
/// کاربر عادت دارد پنجره‌های تأیید را بی‌خواندن بزند. دوباره نوشتن شماره او را
/// وادار می‌کند خودِ شماره را ببیند.
/// <para>
/// مهرها با تصویر نشان داده می‌شوند، نه فقط با نام: کسی که دفترچه‌ی چند شرکت
/// دارد باید ببیند <i>کدام</i> مهر منجمد می‌شود.
/// </para>
/// </remarks>
public partial class RegisterDialog : Window
{
    private readonly string _number;

    public RegisterDialog(ProjectMetadata meta, ContractorInfo contractor, int remaining, int quota)
    {
        InitializeComponent();

        _number = (meta.DrawingNumber ?? "").Trim();

        Lead.Text =
            $"این نقشه برای اولین بار خروجی می‌گیرد و باید ثبت شود. یک توکن از " +
            $"لایسنس مصرف می‌شود ({remaining} از {quota} باقی‌مانده).";

        NumberText.Text = _number;
        AddressText.Text = meta.OwnerAddress?.Trim() ?? "—";
        CompanyText.Text = string.IsNullOrWhiteSpace(contractor.CompanyName)
            ? contractor.CompanyCode ?? "—"
            : $"{contractor.CompanyName}  (کد {contractor.CompanyCode ?? "—"})";

        CompanyStampImage.Source = Thumbnail(contractor.Stamp);

        // کروکی و موقعیت هم زیر مُهر ثبت می‌روند؛ مهر اتحادیه و بازرس را هر کدام
        // جدا و با لایسنس خودشان پس از ثبت می‌زنند.
        SketchImage.Source = Thumbnail(meta.SiteSketch);
        if (meta.SiteSketch.IsEmpty) SketchCaption.Text = "کروکی — ندارد";
        LocationText.Text = meta.Location.HasValue ? meta.Location.Format() : "—";
    }

    private void OnConfirmChanged(object sender, TextChangedEventArgs e)
    {
        bool match = Normalize(ConfirmBox.Text) == Normalize(_number) && _number.Length > 0;
        RegisterButton.IsEnabled = match;

        MatchNote.Text = ConfirmBox.Text.Length == 0
            ? ""
            : match ? "✔ شماره یکی است." : "شماره هنوز یکی نیست.";
        MatchNote.Foreground = match
            ? System.Windows.Media.Brushes.SeaGreen
            : System.Windows.Media.Brushes.Gray;
    }

    private void OnRegister(object sender, RoutedEventArgs e) => DialogResult = true;

    /// <summary>
    /// ارقام فارسی و لاتین یکی شمرده می‌شوند — شماره ممکن است با صفحه‌کلید فارسی
    /// وارد شده باشد و تأییدش با لاتین. فاصله‌ها هم نادیده گرفته می‌شوند.
    /// </summary>
    private static string Normalize(string s)
    {
        var chars = s.Where(c => !char.IsWhiteSpace(c)).Select(c => c switch
        {
            >= '۰' and <= '۹' => (char)(c - '۰' + '0'),
            >= '٠' and <= '٩' => (char)(c - '٠' + '0'),
            _ => char.ToUpperInvariant(c)
        });
        return new string(chars.ToArray());
    }

    private static BitmapImage? Thumbnail(EmbeddedImage image)
    {
        if (image.IsEmpty) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(image.Data!);
            bmp.DecodePixelWidth = 192;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException)
        {
            return null;   // تصویر خراب نباید جلوی ثبت را بگیرد؛ هشش همچنان سنجیده می‌شود
        }
    }
}
