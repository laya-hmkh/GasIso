using System.Windows;
using System.Windows.Controls;
using GasISO.App.Licensing;
using GasISO.App.Localization;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// زدن مهر بازرس یا اتحادیه روی نقشه‌ی ثبت‌شده (خودی یا دریافتی).
/// </summary>
/// <remarks>
/// فقط انتخاب را برمی‌گرداند؛ پنجره‌ی اصلی <c>LicenseService.Endorse</c> را صدا
/// می‌زند و فایل را ذخیره می‌کند. فهرست مهرها از «مهرهای من» است و هر مهری که
/// در لایسنس نیست غیرفعال نشان داده می‌شود — تا کاربر ببیند چرا.
/// </remarks>
public partial class StampDialog : Window
{
    private readonly LicenseService _license;
    private readonly ProjectMetadata _meta;
    private readonly OwnStampBook _book;
    private readonly Action _saveBook;

    public StampKind Kind { get; private set; }
    public OwnStamp? Stamp { get; private set; }
    public string? InspectorName { get; private set; }
    public string? InspectorCode { get; private set; }

    internal StampDialog(LicenseService license, ProjectMetadata meta, OwnStampBook book, Action saveBook)
    {
        InitializeComponent();
        _license = license;
        _meta = meta;
        _book = book;
        _saveBook = saveBook;

        var reg = meta.Registration!;
        string owner = LicenseService.OwnerName(meta);
        Lead.Text = $"نقشه‌ی {Bidi.Ltr(reg.DrawingNumber)} — ثبت «{owner}» در {LicenseService.Jalali(reg.RegisteredAtUtc)}.\n" +
                    "مهرهای زده‌شده: " + string.Join("، ", reg.Endorsements.Select(e =>
                        $"{StampRoles.Name(e.Kind)} ({e.CustomerName})"));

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
        foreach (var stamp in _book.Of(kind))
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
                : _book.Of(Kind).Any()
                    ? $"هیچ‌کدام از مهرهای {StampRoles.Name(Kind)} شما در لایسنس نیست. مهری را که در درخواست فرستاده‌اید بارگذاری کنید، یا لایسنس تازه بگیرید."
                    : $"هنوز مهر {StampRoles.Name(Kind)} بارگذاری نکرده‌اید — «مهرهای من…».";
        StampButton.IsEnabled = stamp is not null;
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
        if (Kind == StampKind.Inspector && name is null)
        {
            Problem.Text = "نام بازرس را بنویسید — کنار مهر روی برگه چاپ می‌شود و پس از زدن مهر قفل است.";
            InspectorNameBox.Focus();
            return;
        }

        Stamp = stamp;
        InspectorName = Kind == StampKind.Inspector ? name : null;
        InspectorCode = Kind == StampKind.Inspector ? code : null;
        DialogResult = true;
    }
}
