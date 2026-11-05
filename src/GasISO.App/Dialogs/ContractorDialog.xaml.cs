using System.Windows;
using System.Windows.Controls;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// ثبت و انتخاب مشخصات شرکت مجری.
/// </summary>
/// <remarks>
/// کاربران گزارش کردند یک نفر برای چند شرکت نقشه می‌کشد و هر بار باید همه‌ی
/// فیلدها را دستی پر کند. حالا شرکت‌ها در دفترچه‌ای ذخیره می‌شوند و انتخاب کد،
/// همه‌ی مشخصات را یکجا برمی‌گرداند.
/// </remarks>
public partial class ContractorDialog : Window
{
    private readonly ContractorInfo _info;
    private readonly ContractorDirectory _directory;
    private bool _loading;

    /// <summary>
    /// نسخه‌ی کاری مهر و امضا؛ فقط با «تأیید» روی مشخصات مجری می‌نشیند.
    /// </summary>
    /// <remarks>
    /// <c>ImagePicker</c> پیش‌تر مستقیم روی <c>_info.Stamp</c> می‌نوشت، پس
    /// انتخاب یا حذف مهر با «انصراف» برنمی‌گشت — همان اشکالی که در
    /// <c>ProjectDialog</c> هم بود.
    /// </remarks>
    private EmbeddedImage _stamp;

    /// <summary>
    /// اگر لایسنس نقش «شرکت» ندارد، دلیلش — آن‌وقت مهر شرکت بارگذاری نمی‌شود.
    /// </summary>
    /// <remarks>
    /// مهر اتحادیه از ۲٫۰ اینجا نیست: آن را خود اتحادیه با لایسنس خودش روی نقشه‌ی
    /// ثبت‌شده می‌زند («مشخصات ‹ زدن مهر…»).
    /// </remarks>
    private readonly string? _stampLock;

    /// <param name="frozenSince">
    /// اگر نقشه‌ی باز ثبت شده، زمان ثبتش. آن نقشه با مشخصات مجریِ همان لحظه چاپ
    /// می‌شود و تغییرات این پنجره فقط به نقشه‌های تازه می‌رسد — کاربر باید بداند.
    /// </param>
    /// <param name="stampLock">اگر بارگذاری مهر شرکت مجاز نیست، دلیلش.</param>
    public ContractorDialog(ContractorInfo info, ContractorDirectory directory, DateTime? frozenSince = null,
                            string? stampLock = null)
    {
        InitializeComponent();
        _info = info;
        _directory = directory;
        _stamp = info.Stamp.Copy();
        _stampLock = stampLock;

        if (frozenSince is { } when)
        {
            FrozenNote.Visibility = Visibility.Visible;
            FrozenNoteText.Text =
                $"نقشه‌ی باز در {Licensing.LicenseService.Jalali(when)} ثبت شده و با مشخصات و مهرهای " +
                "همان روز چاپ می‌شود. تغییرات این پنجره برای نقشه‌های تازه است.";
        }

        ShowFields(info);
        RefreshImageSlots();
        RefreshPicker(info.CompanyCode);
    }

    // ==================== دفترچه ====================

    /// <summary>نمایش «کد — نام» برای هر شرکت، چون کد به‌تنهایی گویا نیست.</summary>
    private static string Caption(ContractorInfo c) =>
        string.IsNullOrWhiteSpace(c.CompanyName)
            ? c.CompanyCode ?? ""
            : $"{c.CompanyCode} — {c.CompanyName}";

    private void RefreshPicker(string? selectedCode)
    {
        _loading = true;
        try
        {
            CompanyPicker.Items.Clear();
            CompanyPicker.Items.Add(new ComboBoxItem
            { Content = "— شرکت تازه —", Tag = null });

            foreach (var company in _directory.Companies)
                CompanyPicker.Items.Add(new ComboBoxItem
                { Content = Caption(company), Tag = company });

            CompanyPicker.SelectedIndex = 0;
            if (_directory.Find(selectedCode) is { } match)
                foreach (ComboBoxItem item in CompanyPicker.Items)
                    if (ReferenceEquals(item.Tag, match)) { CompanyPicker.SelectedItem = item; break; }
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnCompanyPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (CompanyPicker.SelectedItem is not ComboBoxItem { Tag: ContractorInfo picked }) return;

        ShowFields(picked);

        // تصویر هم باید از همان شرکت بیاید، وگرنه مهر شرکت قبلی روی نقشه‌ی
        // شرکت تازه می‌نشیند — خطایی که روی سند رسمی گران تمام می‌شود.
        //
        // کپی گرفته می‌شود نه خودِ شیء: وگرنه ویرایش بعدی مهر، بی‌سروصدا رکورد
        // دفترچه را هم عوض می‌کند — همان چیزی که Clone قرار بود جلویش را بگیرد.
        _stamp = picked.Stamp.Copy();
        RefreshImageSlots();
    }

    private void OnRemoveCompany(object sender, RoutedEventArgs e)
    {
        if (CompanyPicker.SelectedItem is not ComboBoxItem { Tag: ContractorInfo picked }) return;

        var answer = Msg.Show(
            $"شرکت «{Caption(picked)}» از دفترچه حذف شود؟",
            "حذف شرکت", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        _directory.Remove(picked.CompanyCode);
        RefreshPicker(null);
    }

    // ==================== فیلدها ====================

    private void ShowFields(ContractorInfo c)
    {
        CodeBox.Text = c.CompanyCode ?? "";
        NameBox.Text = c.CompanyName ?? "";
        CeoBox.Text = c.CeoName ?? "";
        AddressBox.Text = c.Address ?? "";
        PhoneBox.Text = c.Phone ?? "";
    }

    /// <summary>
    /// فیلد ۱۳ — مهر و امضای شرکت مجری، در یک جایگاه.
    /// </summary>
    /// <remarks>
    /// فرم رسمی هم آن را یک فیلد می‌داند و روی برگه هم یک کادر بیشتر نیست؛
    /// جایگاه دومِ «امضا» هرگز چاپ نمی‌شد و بارگذاری‌اش بی‌اثر بود.
    /// </remarks>
    private void RefreshImageSlots()
    {
        ImageSlots.Children.Clear();
        var stamp = new ImagePicker("مهر و امضای مجری", _stamp);
        if (_stampLock is not null) stamp.Lock(_stampLock);
        ImageSlots.Children.Add(stamp);
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        _info.CompanyCode = Trimmed(CodeBox.Text);
        _info.CompanyName = Trimmed(NameBox.Text);
        _info.CeoName = Trimmed(CeoBox.Text);
        _info.Address = Trimmed(AddressBox.Text);
        _info.Phone = Trimmed(PhoneBox.Text);
        _info.Stamp = _stamp;

        // بدون کد، بازیابی ممکن نیست؛ ولی جلوی کاربر گرفته نمی‌شود — مشخصات
        // همین نقشه ثبت می‌شود، فقط وارد دفترچه نمی‌رود.
        if (!_directory.Save(Clone(_info)) && !string.IsNullOrWhiteSpace(_info.CompanyName))
            Msg.Show(
                "برای اینکه این شرکت در دفترچه ذخیره شود و بعداً با یک انتخاب برگردد، "
                + "باید «کد شرکت» داشته باشد.\n\nمشخصات روی همین نقشه ثبت شد.",
                "کد شرکت خالی است", MessageBoxButton.OK, MessageBoxImage.Information);

        DialogResult = true;
    }

    /// <summary>
    /// نسخه‌ی جدا برای دفترچه.
    /// </summary>
    /// <remarks>
    /// اگر خودِ شیء ذخیره شود، ویرایش بعدیِ مشخصات همین نقشه، بی‌سروصدا
    /// رکورد دفترچه را هم عوض می‌کند.
    /// </remarks>
    private static ContractorInfo Clone(ContractorInfo c) => new()
    {
        CompanyCode = c.CompanyCode,
        CompanyName = c.CompanyName,
        CeoName = c.CeoName,
        Address = c.Address,
        Phone = c.Phone,

        // مهر هم باید کپی شود، نه ارجاع. با ارجاع، تعویض مهرِ همین نقشه رکورد
        // دفترچه را هم عوض می‌کرد — دقیقاً همان چیزی که این متد برای فیلدهای
        // متنی جلویش را می‌گیرد.
        Stamp = c.Stamp.Copy(),
        UnionStamp = c.UnionStamp.Copy()
    };

    /// <summary>رشته‌ی خالی به null تبدیل می‌شود تا در کادر عنوان «—» نمایش داده شود.</summary>
    private static string? Trimmed(string s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
