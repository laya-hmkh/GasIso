using System.Windows;
using System.Windows.Controls;
using GasISO.App.Licensing;
using GasISO.App.Localization;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// زدن مهر روی نقشه‌ی ثبت‌شده (خودی یا دریافتی): بازرس، اتحادیه، یا مهر شرکت مجری
/// روی نقشه‌ای که بازرس طراحی و ثبت کرده.
/// </summary>
/// <remarks>
/// فقط انتخاب را برمی‌گرداند؛ پنجره‌ی اصلی <c>LicenseService.Endorse</c> را صدا
/// می‌زند و فایل را ذخیره می‌کند. مهرهای بازرس و اتحادیه از «مهرهای من» و مهرهای
/// شرکت از «مشخصات مجری» و دفترچه‌ی شرکت‌ها می‌آیند؛ هر مهری که در لایسنس نیست
/// غیرفعال نشان داده می‌شود — تا کاربر ببیند چرا.
/// </remarks>
public partial class StampDialog : Window
{
    private readonly LicenseService _license;
    private readonly ProjectMetadata _meta;
    private readonly OwnStampBook _book;
    private readonly Action _saveBook;
    private readonly ContractorInfo? _contractor;
    private readonly ContractorDirectory? _directory;

    public StampKind Kind { get; private set; }
    public OwnStamp? Stamp { get; private set; }
    public string? InspectorName { get; private set; }
    public string? InspectorCode { get; private set; }

    /// <summary>
    /// برای مهر شرکت: شرکتی که این مهر از آنِ اوست (مشخصات مجری یا دفترچه)، تا نام و
    /// آدرسش هم روی برگه بیاید؛ مهرِ «مهرهای من» به مشخصات مجری جاری نسبت داده می‌شود.
    /// </summary>
    public ContractorInfo? Company { get; private set; }

    internal StampDialog(LicenseService license, ProjectMetadata meta, OwnStampBook book, Action saveBook,
                         ContractorInfo? contractor = null, ContractorDirectory? directory = null)
    {
        InitializeComponent();
        _license = license;
        _meta = meta;
        _book = book;
        _saveBook = saveBook;
        _contractor = contractor;
        _directory = directory;

        var reg = meta.Registration!;
        string owner = LicenseService.OwnerName(meta);
        Lead.Text = $"نقشه‌ی {Bidi.Ltr(reg.DrawingNumber)} — ثبت «{owner}» در {LicenseService.Jalali(reg.RegisteredAtUtc)}.\n" +
                    "مهرهای زده‌شده: " + string.Join("، ", reg.Endorsements.Select(e =>
                        $"{StampRoles.Name(e.Kind)} ({StampedFor(e, meta)})"));

        foreach (var kind in license.StampableKinds(meta))
            KindBox.Items.Add(new ComboBoxItem { Content = "مهر " + StampRoles.Name(kind), Tag = kind });
        KindBox.SelectedIndex = 0;

        ShowCost();
    }

    private void ShowCost()
    {
        var s = _license.Status;
        CostText.Text = _license.EndorsementCostsToken(_meta)
            ? $"یک توکن از لایسنس شما مصرف می‌شود ({s.Remaining} از {s.Quota} باقی‌مانده)."
            : "توکن تازه‌ای مصرف نمی‌شود — توکن این نقشه را قبلاً داده‌اید.";
    }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e) => FillStamps();

    private void FillStamps()
    {
        StampBox.Items.Clear();
        if (KindBox.SelectedItem is not ComboBoxItem { Tag: StampKind kind }) return;
        Kind = kind;

        var license = _license.Status.License;
        foreach (var stamp in CandidatesOf(kind))
        {
            bool allowed = license?.AllowsStamp(StampHash.Of(stamp.Image), kind) == true;
            StampBox.Items.Add(new ComboBoxItem
            {
                Content = allowed ? stamp.Display : stamp.Display + "  (در لایسنس شما نیست)",
                Tag = stamp,
                IsEnabled = allowed
            });
        }
        StampBox.SelectedItem = StampBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.IsEnabled);

        bool inspector = kind == StampKind.Inspector;
        foreach (UIElement el in new UIElement[] { InspectorNameBox, InspectorCodeBox, InspectorNameCaption, InspectorCodeCaption })
            el.Visibility = inspector ? Visibility.Visible : Visibility.Collapsed;

        ShowStamp();
    }

    private void OnStampChanged(object sender, SelectionChangedEventArgs e) => ShowStamp();

    private void ShowStamp()
    {
        var stamp = (StampBox.SelectedItem as ComboBoxItem)?.Tag as OwnStamp;
        Preview.Source = Thumbnails.Of(stamp?.Image, 300);

        if (stamp is not null && Kind == StampKind.Inspector)
        {
            InspectorNameBox.Text = stamp.InspectorName ?? "";
            InspectorCodeBox.Text = stamp.InspectorCode ?? "";
        }

        Problem.Text = KindBox.Items.Count == 0
            ? "مهری برای زدن نمانده است."
            : stamp is not null
                ? ""
                : Kind == StampKind.Company && !CandidatesOf(Kind).Any()
                    ? "هنوز مهر شرکت بارگذاری نکرده‌اید — «مهرهای من…» یا «مشخصات ‹ مشخصات مجری»."
                : CandidatesOf(Kind).Any()
                    ? $"هیچ‌کدام از مهرهای {StampRoles.Name(Kind)} شما در لایسنس نیست. مهری را که در درخواست فرستاده‌اید بارگذاری کنید، یا لایسنس تازه بگیرید."
                    : $"هنوز مهر {StampRoles.Name(Kind)} بارگذاری نکرده‌اید — «مهرهای من…».";
        StampButton.IsEnabled = stamp is not null;
    }

    /// <summary>
    /// مهرهای قابل انتخاب برای یک نوع از «مهرهای من»؛ شرکت از مشخصات مجری و دفترچه‌ی
    /// شرکت‌ها هم (هر تصویر یک بار).
    /// </summary>
    private IEnumerable<OwnStamp> CandidatesOf(StampKind kind)
    {
        if (kind != StampKind.Company) return _book.Of(kind);

        var companies = new List<ContractorInfo>();
        if (_contractor is not null) companies.Add(_contractor);
        if (_directory is not null) companies.AddRange(_directory.Companies);
        return companies
            .Where(c => !c.Stamp.IsEmpty)
            .Select(c => new OwnStamp
            {
                Kind = StampKind.Company,
                Label = c.CompanyName ?? c.CompanyCode ?? "شرکت",
                Image = c.Stamp
            })
            .Concat(_book.Of(StampKind.Company))
            .DistinctBy(s => StampHash.Of(s.Image))
            .ToList();
    }

    private ContractorInfo? CompanyOf(EmbeddedImage image)
    {
        string? hash = StampHash.Of(image);
        var companies = new List<ContractorInfo>();
        if (_contractor is not null) companies.Add(_contractor);
        if (_directory is not null) companies.AddRange(_directory.Companies);

        return companies.FirstOrDefault(c => !c.Stamp.IsEmpty && StampHash.Of(c.Stamp) == hash)
               ?? (string.IsNullOrWhiteSpace(_contractor?.CompanyName) ? null : _contractor);
    }

    /// <summary>
    /// مهر شرکت به نام شرکتِ روی برگه؛ اگر کس دیگری با لایسنس خودش زده (یک نفر برای چند
    /// شرکت، ۱۴۰۵/۰۸/۱۶)، نام دارنده‌ی لایسنس هم کنارش — وگرنه «شرکت (شرکت الف)» برای
    /// مهرِ «شرکت ب» گمراه‌کننده بود.
    /// </summary>
    private static string StampedFor(StampEndorsement e, ProjectMetadata meta)
    {
        string? sheet = meta.Contractor?.CompanyName?.Trim();
        return e.Kind == StampKind.Company && !string.IsNullOrEmpty(sheet) && sheet != e.CustomerName
            ? $"{sheet}، با لایسنس {e.CustomerName}"
            : e.CustomerName;
    }

    private void OnMyStamps(object sender, RoutedEventArgs e)
    {
        var dialog = new MyStampsDialog(_book, _license) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _saveBook();
        FillStamps();
    }

    private void OnStamp(object sender, RoutedEventArgs e)
    {
        if ((StampBox.SelectedItem as ComboBoxItem)?.Tag is not OwnStamp stamp) return;

        string? name = string.IsNullOrWhiteSpace(InspectorNameBox.Text) ? null : InspectorNameBox.Text.Trim();
        string? code = string.IsNullOrWhiteSpace(InspectorCodeBox.Text) ? null : InspectorCodeBox.Text.Trim();
        // نام بازرس اختیاری است (۱۴۰۵/۰۸/۱۵).

        Stamp = stamp;
        InspectorName = Kind == StampKind.Inspector ? name : null;
        InspectorCode = Kind == StampKind.Inspector ? code : null;
        Company = Kind == StampKind.Company ? CompanyOf(stamp.Image) : null;
        DialogResult = true;
    }
}
