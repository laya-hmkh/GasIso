using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using GasISO.App.Licensing;
using GasISO.Domain.Licensing;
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
    private readonly ContractorInfo _contractor;
    private readonly string _stampName;

    /// <summary>مهری که کاربر برای این نقشه برگزید؛ <c>null</c> = ثبت بی‌مهر طراح.</summary>
    public DesignerChoice? Choice { get; private set; }

    /// <param name="designerKind">نقش طراح: شرکت، یا بازرسی که لایسنسش نقش شرکت ندارد.</param>
    /// <param name="choices">
    /// مهرهای طراح؛ آن‌ها که در لایسنس نیستند خاکستری و انتخاب‌نشدنی‌اند. اولین مهرِ لایسنس
    /// پیش‌فرض است؛ بی‌مهرِ لایسنس = ثبت بی‌مهر طراح.
    /// </param>
    /// <param name="notes">تذکرهایی که جلوی ثبت را نمی‌گیرند (مهر نیست یا در لایسنس نیست).</param>
    public RegisterDialog(ProjectMetadata meta, ContractorInfo contractor, int remaining, int quota,
                          StampKind designerKind, IReadOnlyList<DesignerChoice> choices, IReadOnlyList<string> notes)
    {
        InitializeComponent();

        _number = (meta.DrawingNumber ?? "").Trim();
        _contractor = contractor;

        Lead.Text =
            $"این نقشه برای اولین بار خروجی می‌گیرد و باید ثبت شود. یک توکن از " +
            $"لایسنس مصرف می‌شود ({remaining} از {quota} باقی‌مانده).";

        // Replaced this: NumberText.Text = _number;
        NumberText.Text = _number.Length > 0 ? _number : "بدون شماره";
        if (_number.Length == 0)
        {
            ConfirmCaption.Visibility = Visibility.Collapsed;
            ConfirmBox.Visibility = Visibility.Collapsed;
            MatchNote.Visibility = Visibility.Collapsed;
            RegisterButton.IsEnabled = true;
        }
        AddressText.Text = meta.OwnerAddress?.Trim() ?? "—";
        _stampName = designerKind == StampKind.Inspector ? "مهر بازرس" : "مهر شرکت";
        int usable = choices.Count(c => c.Licensed);
        if (usable == 0 && choices.Count > 0)
            // همه‌ی مهرها خاکستری‌اند: کادر خالی شکسته به نظر می‌رسید؛ گزینه‌ی روشن «بدون مهر».
            ChoiceBox.Items.Add(new ComboBoxItem { Content = "بدون مهر — مهر را پس از ثبت می‌زنید", Tag = null });
        foreach (var choice in choices)
            ChoiceBox.Items.Add(new ComboBoxItem
            {
                // مهر بارگذاری‌شده‌ای که هنوز در لایسنس نیست دیده می‌شود ولی انتخاب نمی‌شود،
                // تا کاربر بداند کجاست و چه باید بکند (۱۴۰۵/۰۸/۱۸).
                Content = choice.Licensed
                    ? choice.Label
                    : choice.Label + "  (در لایسنس شما نیست — با درخواست تمدید اضافه می‌شود)",
                Tag = choice,
                IsEnabled = choice.Licensed
            });
        if (usable > 1 || choices.Count > usable)
        {
            ChoiceCaption.Text = designerKind == StampKind.Inspector ? "بازرس این نقشه" : "شرکت این نقشه";
            ChoiceCaption.Visibility = Visibility.Visible;
            ChoiceBox.Visibility = Visibility.Visible;
        }
        if (usable > 0)
            ChoiceBox.SelectedIndex = choices.ToList().FindIndex(c => c.Licensed);   // ShowChoice را صدا می‌زند
        else
        {
            ShowChoice(null);
            if (ChoiceBox.Items.Count > 0) ChoiceBox.SelectedIndex = 0;   // «بدون مهر»
        }

        if (notes.Count > 0)
        {
            NotesText.Text = "• " + string.Join("\n• ", notes);
            NotesText.Visibility = Visibility.Visible;
        }

        if (usable == 0)
            FreezeNote.Text =
                "پس از ثبت، شماره‌ی نقشه، آدرس ملک، موقعیت و کروکی به هیچ وجه قابل تغییر نیستند. اگر یکی " +
                "اشتباه باشد، تنها راه، ثبت دوباره به‌عنوان نقشه‌ی تازه است — یعنی یک توکن دیگر. مهرها " +
                "را پس از ثبت با «مشخصات ‹ زدن مهر…» می‌زنید؛ مهری که زده شد دیگر عوض نمی‌شود.";
        else if (designerKind == StampKind.Inspector)
        {
            // بازرسی که خودش طراحی می‌کند: ثبت با مهر بازرس؛ مهر شرکت مجری را
            // شرکت بعداً با لایسنس خودش می‌زند.
            CompanyStampCaption.Text = "مهر بازرس";
            FreezeNote.Text =
                "پس از ثبت، شماره‌ی نقشه، آدرس ملک، موقعیت، کروکی و مهر بازرس (با نام و کدش) به هیچ وجه " +
                "قابل تغییر نیستند. اگر یکی اشتباه باشد، تنها راه، ثبت دوباره به‌عنوان نقشه‌ی تازه است — " +
                "یعنی یک توکن دیگر. مهر شرکت مجری و اتحادیه را هر کدام پس از ثبت با لایسنس خودشان می‌زنند.";
        }

        // کروکی و موقعیت هم زیر مُهر ثبت می‌روند؛ مهر اتحادیه و بازرس را هر کدام
        // جدا و با لایسنس خودشان پس از ثبت می‌زنند.
        SketchImage.Source = Thumbnail(meta.SiteSketch);
        if (meta.SiteSketch.IsEmpty) SketchCaption.Text = "کروکی — ندارد";
        LocationText.Text = meta.Location.HasValue ? meta.Location.Format() : "—";
    }

    private void OnChoiceChanged(object sender, SelectionChangedEventArgs e) =>
        ShowChoice((ChoiceBox.SelectedItem as ComboBoxItem)?.Tag as DesignerChoice);

    /// <summary>
    /// مهر برگزیده و مشخصاتی که همراهش روی برگه می‌آید: شرکتِ دفترچه با نام و کد خودش،
    /// بازرس با نام و کد خودش.
    /// </summary>
    private void ShowChoice(DesignerChoice? choice)
    {
        if (choice is { Licensed: false }) choice = null;   // خاکستری‌ها انتخاب نمی‌شوند
        Choice = choice;
        var company = choice?.Company ?? _contractor;
        CompanyText.Text = string.IsNullOrWhiteSpace(company.CompanyName)
            ? company.CompanyCode ?? "—"
            : $"{company.CompanyName}  (کد {company.CompanyCode ?? "—"})";

        CompanyStampImage.Source = choice is null ? null : Thumbnail(choice.Image);
        CompanyStampCaption.Text = choice is null
            ? _stampName + " — بدون مهر"
            : choice.Kind == StampKind.Inspector && choice.InspectorName is { } name
                ? $"{_stampName} — {name}"
                : _stampName;
    }

    private void OnConfirmChanged(object sender, TextChangedEventArgs e)
    {
        // Replaced this: bool match = Normalize(ConfirmBox.Text) == Normalize(_number) && _number.Length > 0;
        bool match = _number.Length == 0 || Normalize(ConfirmBox.Text) == Normalize(_number);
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
