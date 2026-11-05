using System.Windows;
using System.Windows.Controls;
using GasISO.App.Export;
using GasISO.Domain.Model;
using Microsoft.Win32;

namespace GasISO.App.Dialogs;

/// <summary>
/// یک ردیف انتخاب تصویر: نام فایل جاری، دکمه‌ی انتخاب و دکمه‌ی حذف.
/// در دیالوگ‌های مشخصات پروژه و مجری استفاده می‌شود.
/// </summary>
public sealed class ImagePicker : StackPanel
{
    private readonly EmbeddedImage _target;
    private readonly TextBlock _status;
    private readonly Button _browse;
    private readonly Button _clear;

    public ImagePicker(string caption, EmbeddedImage target)
    {
        _target = target;
        Orientation = Orientation.Horizontal;

        Children.Add(new TextBlock
        {
            Text = caption,
            Width = 110,
            VerticalAlignment = VerticalAlignment.Center
        });

        var browse = _browse = new Button { Content = "انتخاب…", Padding = new Thickness(10, 3, 10, 3) };
        browse.Click += OnBrowse;
        Children.Add(browse);

        var clear = _clear = new Button
        {
            Content = "حذف",
            Padding = new Thickness(10, 3, 10, 3),
            Margin = new Thickness(6, 0, 0, 0)
        };
        clear.Click += OnClear;
        Children.Add(clear);

        _status = new TextBlock
        {
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = System.Windows.Media.Brushes.Gray,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 170
        };
        Children.Add(_status);

        UpdateStatus();
    }

    /// <summary>
    /// قفل کردن انتخاب و حذف، با دلیلی که روی هر دو دکمه دیده می‌شود — برای کروکیِ
    /// قفل‌شده یا مهری که نقشش در لایسنس نیست.
    /// </summary>
    /// <summary>پس از انتخاب یا حذف تصویر.</summary>
    public event EventHandler? Changed;

    public void Lock(string reason)
    {
        _browse.IsEnabled = false;
        _clear.IsEnabled = false;
        ToolTipService.SetShowOnDisabled(this, true);
        ToolTip = reason;
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = ImageLoader.DialogFilter,
            Title = "انتخاب تصویر"
        };
        if (dialog.ShowDialog() != true) return;

        var loaded = ImageLoader.Load(dialog.FileName, out var error);
        if (loaded is null)
        {
            Msg.Show(error ?? "بارگذاری تصویر ناموفق بود.", "GasISO",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // مقدار روی همان شیء نوشته می‌شود تا ارجاع بیرونی معتبر بماند.
        _target.Data = loaded.Data;
        _target.FileName = loaded.FileName;
        UpdateStatus();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        _target.Data = null;
        _target.FileName = null;
        UpdateStatus();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateStatus() =>
        _status.Text = _target.IsEmpty
            ? "— تصویری انتخاب نشده —"
            : $"{_target.FileName}  ({_target.Data!.Length / 1024} KB)";
}
