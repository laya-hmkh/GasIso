using System.Windows;
using System.Windows.Controls;
using GasISO.App.Licensing;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// «مهرهای من» — مهر شرکت، بازرس و اتحادیه‌ی این رایانه.
/// </summary>
/// <remarks>
/// روی نسخه‌ی کاری ویرایش می‌شود و فقط با «ذخیره» روی دفترچه می‌نشیند — همان
/// قاعده‌ی دیالوگ‌های مشخصات. بارگذاری هر نوع همیشه آزاد است — مهر نقشی که لایسنس
/// فعلی ندارد با درخواست تمدید فرستاده می‌شود (وگرنه هیچ مشتری‌ای نمی‌توانست نقش
/// تازه بخواهد). <i>زدن</i> مهر فقط با نقش و مهرِ ثبت‌شده در لایسنس است.
/// <para>
/// مهر شرکت هم اینجا می‌آید (درخواست کارفرما، ۱۴۰۵/۰۸/۱۵) — کنار مهر «مشخصات مجری»
/// که برای سازگاری با فایل‌ها و دفترچه‌ی شرکت‌های قبلی می‌ماند. ثبت هر کدام را که در
/// لایسنس است برمی‌دارد، اول مهر مشخصات مجری.
/// </para>
/// </remarks>
public partial class MyStampsDialog : Window
{
    private static readonly StampKind[] Kinds = [StampKind.Company, StampKind.Inspector, StampKind.Union];

    private readonly OwnStampBook _book;
    private readonly LicenseService _license;
    private readonly List<OwnStamp> _work;
    private bool _loading;

    internal MyStampsDialog(OwnStampBook book, LicenseService license)
    {
        InitializeComponent();
        _book = book;
        _license = license;
        _work = book.Stamps.Select(Copy).ToList();

        foreach (var kind in Kinds)
            KindBox.Items.Add(new ComboBoxItem { Content = StampRoles.Name(kind), Tag = kind });
        RefreshList(_work.FirstOrDefault());
    }

    private static OwnStamp Copy(OwnStamp s) => new()
    {
        Kind = s.Kind,
        Label = s.Label,
        Image = s.Image.Copy(),
        InspectorName = s.InspectorName,
        InspectorCode = s.InspectorCode
    };

    private OwnStamp? Current => (StampList.SelectedItem as ListBoxItem)?.Tag as OwnStamp;

    private void RefreshList(OwnStamp? select)
    {
        _loading = true;
        try
        {
            StampList.Items.Clear();
            foreach (var stamp in _work)
                StampList.Items.Add(new ListBoxItem { Content = stamp.Display, Tag = stamp });

            foreach (ListBoxItem item in StampList.Items)
                if (ReferenceEquals(item.Tag, select)) { StampList.SelectedItem = item; break; }
        }
        finally
        {
            _loading = false;
        }
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        var stamp = Current;
        Editor.IsEnabled = stamp is not null;
        RemoveButton.IsEnabled = stamp is not null;
        ImageSlot.Children.Clear();

        _loading = true;
        try
        {
            KindBox.SelectedItem = KindBox.Items.Cast<ComboBoxItem>()
                .FirstOrDefault(i => stamp is not null && i.Tag is StampKind k && k == stamp.Kind);
            LabelBox.Text = stamp?.Label ?? "";
            InspectorNameBox.Text = stamp?.InspectorName ?? "";
            InspectorCodeBox.Text = stamp?.InspectorCode ?? "";
        }
        finally
        {
            _loading = false;
        }

        if (stamp is null)
        {
            Preview.Source = null;
            InspectorFields.Visibility = Visibility.Collapsed;
            KindNote.Text = "";
            return;
        }

        var picker = new ImagePicker("تصویر مهر", stamp.Image);
        bool hasRole = _license.LicenseHasRoleOf(stamp.Kind);
        picker.Changed += (_, _) => Preview.Source = Thumbnails.Of(stamp.Image, 300);
        ImageSlot.Children.Add(picker);
        Preview.Source = Thumbnails.Of(stamp.Image, 300);

        bool inspector = stamp.Kind == StampKind.Inspector;
        InspectorFields.Visibility = inspector ? Visibility.Visible : Visibility.Collapsed;
        LabelCaption.Text = stamp.Kind switch
        {
            StampKind.Inspector => "نام نمایشی (اختیاری)",
            StampKind.Company => "نام شرکت",
            _ => "نام اتحادیه"
        };
        KindNote.Text = hasRole
            ? ""
            : $"لایسنس فعلی نقش «{StampRoles.Name(stamp.Kind)}» ندارد: این مهر با درخواست بعدی (تمدید) فرستاده " +
              "می‌شود و پس از گرفتن لایسنسِ دارای این نقش می‌توانید آن را بزنید.";
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) ShowCurrent();
    }

    /// <summary>
    /// اتحادیه یکی است و یک مهر دارد؛ شرکت و بازرس هر چند تا — کسی که برای چند شرکت
    /// یا چند بازرس مهر می‌زند (کارفرما، ۱۴۰۵/۰۸/۱۶).
    /// </summary>
    private bool HasOtherUnion(OwnStamp except) =>
        _work.Any(s => !ReferenceEquals(s, except) && s.Kind == StampKind.Union);

    private void OnKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Current is not { } stamp) return;
        if (KindBox.SelectedItem is not ComboBoxItem { Tag: StampKind kind }) return;
        if (kind == StampKind.Union && HasOtherUnion(stamp))
        {
            Msg.Show("اتحادیه فقط یک مهر دارد و «مهر اتحادیه» از قبل در فهرست هست. برای عوض کردنش، همان را انتخاب و تصویر تازه بگذارید.", "مهرهای من", MessageBoxButton.OK, MessageBoxImage.Information);
            ShowCurrent();   // نوع قبلی برمی‌گردد
            return;
        }
        stamp.Kind = kind;
        RefreshList(stamp);
    }

    private void OnFieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || Current is not { } stamp) return;
        stamp.Label = Trimmed(LabelBox.Text);
        stamp.InspectorName = Trimmed(InspectorNameBox.Text);
        stamp.InspectorCode = Trimmed(InspectorCodeBox.Text);
        if (StampList.SelectedItem is ListBoxItem item) item.Content = stamp.Display;
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        // پیش‌فرض: نوعی که لایسنس نقشش را دارد؛ کاربر می‌تواند عوضش کند.
        var kind = Kinds.FirstOrDefault(k => _license.LicenseHasRoleOf(k) &&
                                             !(k == StampKind.Union && _work.Any(s => s.Kind == StampKind.Union)),
                                        StampKind.Inspector);
        var stamp = new OwnStamp { Kind = kind };
        _work.Add(stamp);
        RefreshList(stamp);
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (Current is not { } stamp) return;
        if (Msg.Show($"«{stamp.Display}» از مهرهای من حذف شود؟", "مهرهای من",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        _work.Remove(stamp);
        RefreshList(_work.FirstOrDefault());
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        // مهر بی‌تصویر به کاری نمی‌آید و فقط فهرست درخواست را گمراه می‌کرد.
        var empty = _work.Where(s => s.Image.IsEmpty).ToList();
        if (empty.Count > 0 &&
            Msg.Show($"{empty.Count} مهر تصویر ندارد و ذخیره نمی‌شود. ادامه می‌دهید؟", "مهرهای من",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) != MessageBoxResult.Yes)
            return;

        // نام بازرس اختیاری است (۱۴۰۵/۰۸/۱۵): بی‌آن، کنار مهر فقط چیزی چاپ نمی‌شود.

        _book.Stamps = _work.Where(s => !s.Image.IsEmpty).ToList();
        DialogResult = true;
    }

    private static string? Trimmed(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
