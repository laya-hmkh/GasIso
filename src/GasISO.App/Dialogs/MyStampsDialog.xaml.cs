using System.Windows;
using System.Windows.Controls;
using GasISO.App.Licensing;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;

namespace GasISO.App.Dialogs;

/// <summary>
/// «مهرهای من» — مهر بازرس و اتحادیه‌ی این رایانه.
/// </summary>
/// <remarks>
/// روی نسخه‌ی کاری ویرایش می‌شود و فقط با «ذخیره» روی دفترچه می‌نشیند — همان
/// قاعده‌ی دیالوگ‌های مشخصات. بارگذاری هر نوع فقط وقتی مجاز است که لایسنسی نصب
/// نشده (برای ساخت درخواست) یا لایسنس نقش آن را دارد.
/// </remarks>
public partial class MyStampsDialog : Window
{
    private static readonly StampKind[] Kinds = [StampKind.Inspector, StampKind.Union];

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
            KindBox.Items.Add(new ComboBoxItem
            {
                Content = StampRoles.Name(kind),
                Tag = kind,
                IsEnabled = license.MayUpload(kind)
            });

        AddButton.IsEnabled = Kinds.Any(license.MayUpload);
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
                .FirstOrDefault(i => stamp is not null && (StampKind)i.Tag == stamp.Kind);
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
        bool allowed = _license.MayUpload(stamp.Kind);
        if (!allowed)
            picker.Lock($"لایسنس شما نقش «{StampRoles.Name(stamp.Kind)}» ندارد.");
        picker.Changed += (_, _) => Preview.Source = Thumbnails.Of(stamp.Image, 300);
        ImageSlot.Children.Add(picker);
        Preview.Source = Thumbnails.Of(stamp.Image, 300);

        bool inspector = stamp.Kind == StampKind.Inspector;
        InspectorFields.Visibility = inspector ? Visibility.Visible : Visibility.Collapsed;
        LabelCaption.Text = inspector ? "نام نمایشی (اختیاری)" : "نام اتحادیه";
        KindNote.Text = allowed
            ? ""
            : $"لایسنس نصب‌شده نقش «{StampRoles.Name(stamp.Kind)}» ندارد؛ این مهر را نمی‌توانید عوض کنید یا بزنید.";
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) ShowCurrent();
    }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Current is not { } stamp) return;
        if (KindBox.SelectedItem is not ComboBoxItem { Tag: StampKind kind }) return;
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
        var kind = Kinds.First(_license.MayUpload);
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

        if (_work.FirstOrDefault(s => s.Kind == StampKind.Inspector && !s.Image.IsEmpty &&
                                      s.InspectorName is null) is { } nameless)
        {
            Msg.Show("نام بازرس را برای مهر بازرس بنویسید — کنار مهر روی برگه چاپ می‌شود.",
                "مهرهای من", MessageBoxButton.OK, MessageBoxImage.Information);
            RefreshList(nameless);
            InspectorNameBox.Focus();
            return;
        }

        _book.Stamps = _work.Where(s => !s.Image.IsEmpty).ToList();
        DialogResult = true;
    }

    private static string? Trimmed(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
