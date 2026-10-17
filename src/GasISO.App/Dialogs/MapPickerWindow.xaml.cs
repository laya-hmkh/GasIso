using System.IO;
using System.Windows;
using System.Windows.Input;
using GasISO.App.Maps;
using GasISO.Domain.Model;
using Serilog;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace GasISO.App.Dialogs;

/// <summary>
/// انتخاب موقعیت ملک روی نقشه.
/// </summary>
/// <remarks>
/// نقشه با همان بوم SkiaSharp برنامه کشیده می‌شود، نه WebView2 — رابط یکدست
/// می‌ماند و نصب‌کننده وابستگی تازه نمی‌گیرد. نقطه‌ی انتخاب‌شده در همان
/// <see cref="SiteLocation"/> برمی‌گردد که دکمه‌های «باز کردن در نشان/بلد/
/// گوگل‌مپ» از آن لینک می‌سازند.
/// </remarks>
public partial class MapPickerWindow : Window
{
    private readonly TileCache _tiles;
    private readonly MapView _map;

    private bool _panning;
    private Point _panFrom;

    /// <summary>ابعاد تصویر کروکی — نسبتش با کادر کروکی روی برگه می‌خواند.</summary>
    private const int SketchWidth = 900;
    private const int SketchHeight = 620;

    /// <summary>نقطه‌ی انتخاب‌شده؛ فقط در صورت ثبت معتبر است.</summary>
    public SiteLocation Result { get; private set; } = new();

    /// <summary>
    /// تصویر نما برای درج در بلوک «کروکی محل»، یا <c>null</c> اگر کاربر نخواسته.
    /// </summary>
    public EmbeddedImage? Sketch { get; private set; }

    public MapPickerWindow(SiteLocation? current)
    {
        InitializeComponent();

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GasISO");

        _tiles = new TileCache(appData)
        {
            // کاشی روی نخ دیگری می‌رسد؛ ترسیم مجدد باید روی نخ رابط بیفتد.
            TileArrived = () => Dispatcher.BeginInvoke(() => Canvas.InvalidateVisual()),

            // بدون این پیام، کاربر در قطعی فقط یک کادر خاکستری خالی می‌بیند و
            // نمی‌داند برنامه خراب است یا اینترنت.
            ServiceReachableChanged = reachable =>
                Dispatcher.BeginInvoke(() => ShowServiceState(reachable))
        };
        _map = new MapView(_tiles);

        if (current is { HasValue: true })
        {
            _map.CenterLatitude = current.Latitude!.Value;
            _map.CenterLongitude = current.Longitude!.Value;
            _map.PinLatitude = current.Latitude;
            _map.PinLongitude = current.Longitude;
            OkButton.IsEnabled = true;
            ShowPin();
        }

        Closed += (_, _) => _tiles.Dispose();
    }

    private SKSize Viewport => new((float)Canvas.ActualWidth, (float)Canvas.ActualHeight);

    private static SKPoint CursorOf(MouseEventArgs e, IInputElement target)
    {
        var p = e.GetPosition(target);
        return new SKPoint((float)p.X, (float)p.Y);
    }

    // ==================== ترسیم ====================

    private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
    {
        var viewport = Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        // مانند بوم اصلی: بوم به اندازه‌ی ضریب مقیاس نمایشگر بزرگ می‌شود و
        // همه‌چیز در DIP کشیده می‌شود، وگرنه روی نمایشگر ۱۵۰٪ کلیک و تصویر
        // از هم واگرا می‌شوند.
        var canvas = e.Surface.Canvas;
        canvas.Save();
        canvas.Scale(e.Info.Width / viewport.Width, e.Info.Height / viewport.Height);
        _map.Render(canvas, viewport);
        canvas.Restore();
    }

    // ==================== ورودی ====================

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        Canvas.Focus();
        if (e.ChangedButton != MouseButton.Left) return;

        _panning = true;
        _panFrom = e.GetPosition(Canvas);
        Canvas.CaptureMouse();
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;

        var now = e.GetPosition(Canvas);
        _map.PanBy((float)(now.X - _panFrom.X), (float)(now.Y - _panFrom.Y), Viewport);
        _panFrom = now;
        Canvas.InvalidateVisual();
    }

    /// <summary>
    /// رها کردن بدون حرکت یعنی کلیک، و کلیک پین می‌گذارد.
    /// </summary>
    /// <remarks>
    /// اگر پین را روی <c>MouseDown</c> می‌گذاشتیم، هر بار جابه‌جا کردن نقشه هم
    /// نقطه را عوض می‌کرد و کاربر بی‌آنکه بخواهد موقعیت را از دست می‌داد.
    /// </remarks>
    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_panning) return;

        _panning = false;
        Canvas.ReleaseMouseCapture();

        var up = e.GetPosition(Canvas);
        if (Math.Abs(up.X - _panFrom.X) > 2 || Math.Abs(up.Y - _panFrom.Y) > 2) return;

        var (lat, lon) = _map.ToLatLon(CursorOf(e, Canvas), Viewport);
        _map.PinLatitude = lat;
        _map.PinLongitude = lon;
        OkButton.IsEnabled = true;

        ShowPin();
        Canvas.InvalidateVisual();
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _map.ZoomAt(CursorOf(e, Canvas), e.Delta > 0 ? 1 : -1, Viewport);
        Canvas.InvalidateVisual();
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => StepZoom(+1);
    private void OnZoomOut(object sender, RoutedEventArgs e) => StepZoom(-1);

    private void StepZoom(int delta)
    {
        var centre = new SKPoint(Viewport.Width / 2, Viewport.Height / 2);
        _map.ZoomAt(centre, delta, Viewport);
        Canvas.InvalidateVisual();
    }

    // ==================== پرش به یک نقطه ====================

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        GoToTypedPoint();
        e.Handled = true;
    }

    private void OnGoTo(object sender, RoutedEventArgs e) => GoToTypedPoint();

    /// <summary>
    /// پریدن به مختصات یا لینکی که کاربر نوشته.
    /// </summary>
    /// <remarks>
    /// جست‌وجوی نام مکان عمداً نیست: هر سرویس جست‌وجوی آدرس یا کلید API می‌خواهد
    /// یا سیاست استفاده‌ی سخت‌گیرانه دارد. چسباندن لینک همان کار را بدون
    /// وابستگی انجام می‌دهد.
    /// </remarks>
    private void GoToTypedPoint()
    {
        if (SiteLocation.TryParse(SearchBox.Text) is not { } found)
        {
            StatusText.Text = "از این متن مختصاتی خوانده نشد. لینک نشان، بلد یا گوگل‌مپ را بچسبانید، یا مختصات را به شکل «35.700100, 51.337800» بنویسید.";
            return;
        }

        _map.CenterLatitude = found.Latitude!.Value;
        _map.CenterLongitude = found.Longitude!.Value;
        _map.PinLatitude = found.Latitude;
        _map.PinLongitude = found.Longitude;
        if (_map.Zoom < 15) _map.Zoom = 17;

        OkButton.IsEnabled = true;
        ShowPin();
        Canvas.InvalidateVisual();
    }

    /// <summary>پیام در دسترس نبودن سرویس نقشه.</summary>
    private void ShowServiceState(bool reachable)
    {
        if (!reachable)
        {
            StatusText.Text = "نقشه در دسترس نیست — اینترنت را بررسی کنید. "
                            + "به‌محض وصل شدن، نقشه خودش کامل می‌شود. "
                            + "می‌توانید مختصات یا لینک را هم مستقیم در کادر بالا بنویسید.";
            return;
        }
        ShowPin();
    }

    private void ShowPin()
    {
        if (_map.PinLatitude is not { } lat || _map.PinLongitude is not { } lon)
        {
            StatusText.Text = "روی محل ملک کلیک کنید تا پین گذاشته شود. "
                            + "با کشیدن، نقشه جابه‌جا می‌شود و با غلتک ماوس زوم.";
            return;
        }

        var preview = new SiteLocation { Latitude = lat, Longitude = lon };
        StatusText.Text = $"نقطه‌ی انتخاب‌شده:  {preview.Format()}   ·   زوم {_map.Zoom}";
    }

    private async void OnOk(object sender, RoutedEventArgs e)
    {
        if (_map.PinLatitude is not { } lat || _map.PinLongitude is not { } lon) return;

        if (UseAsSketch.IsChecked == true) await CaptureSketchAsync();

        Result = new SiteLocation
        {
            Latitude = lat,
            Longitude = lon,
            // منشأ عدد ثبت می‌شود تا بعداً معلوم باشد از کجا آمده.
            SourceUrl = new SiteLocation { Latitude = lat, Longitude = lon }
                .UrlFor(MapProvider.Neshan)
        };
        DialogResult = true;
    }

    /// <summary>
    /// عکس‌برداری از نما برای کروکی.
    /// </summary>
    /// <remarks>
    /// کادر کروکی از نمای روی صفحه بزرگ‌تر است، پس چند کاشی تازه لازم می‌شود.
    /// کوتاه منتظر می‌مانیم تا برسند، وگرنه تصویر با لکه‌های خالی ثبت می‌شود.
    /// انتظار سقف دارد تا اگر شبکه قطع بود، پنجره قفل نشود — نبودِ کروکی بهتر
    /// از معطل ماندن کاربر است.
    /// </remarks>
    private async Task CaptureSketchAsync()
    {
        OkButton.IsEnabled = false;
        StatusText.Text = "در حال آماده کردن تصویر کروکی…";

        // یک بار رندر بی‌مصرف، تا کاشی‌های این ابعاد درخواست شوند.
        _map.Snapshot(SketchWidth, SketchHeight);

        for (int i = 0; i < 30 && _tiles.PendingCount > 0; i++)
            await Task.Delay(100);

        // JPEG نه PNG: کاشی نقشه تصویر عکس‌گونه است و شفافیت لازم ندارد؛ PNG
        // چند برابر بزرگ‌تر در می‌آمد و مستقیم داخل فایل نقشه می‌نشست.
        var jpeg = _map.Snapshot(SketchWidth, SketchHeight, SKEncodedImageFormat.Jpeg, 82);

        if (jpeg is not null && jpeg.Length <= EmbeddedImage.MaxBytes)
        {
            Sketch = EmbeddedImage.FromBytes(jpeg, "map-sketch.jpg");
        }
        else if (jpeg is not null)
        {
            // تنها مسیر ورود تصویر به سند که سقف حجم را بررسی نمی‌کرد همین بود؛
            // ImageLoader از اول آن را داشت. کروکی نداشتن بهتر از فایل نقشه‌ی
            // ورم‌کرده است، و کاربر می‌تواند تصویر را دستی بگذارد.
            Log.Warning("Map sketch {Size} KB exceeds the embedded-image cap; dropped",
                        jpeg.Length / 1024);
            StatusText.Text = "تصویر کروکی بیش از حد بزرگ شد و ثبت نشد. "
                            + "می‌توانید تصویر را دستی در مشخصات پروژه بگذارید.";
        }

        OkButton.IsEnabled = true;
    }
}
