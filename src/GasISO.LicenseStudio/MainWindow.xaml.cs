using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GasISO.Domain.Licensing;
using GasISO.Issuing;
using Microsoft.Win32;

namespace GasISO.LicenseStudio;

/// <summary>
/// پنجره‌ی صدور لایسنس: درخواست ← پایه (الگو / خرید قبلی) ← ویرایش ← صدور.
/// </summary>
/// <remarks>
/// همه‌ی قاعده‌ها در <see cref="Issuer"/> و <see cref="Prefill"/> است — همان که ابزار خط
/// فرمان به کار می‌برد؛ این پنجره فقط پر کردن و نشان دادن است. هر عدد پیش‌پرشده
/// ویرایش‌پذیر است و پیش‌نمایش با هر تغییر تازه می‌شود.
/// </remarks>
public partial class MainWindow : Window
{
    private const string PublicKeyName = "gasiso-license-public.pem";

    private readonly StudioSettings _settings = StudioSettings.Load();
    private IssuerData? _data;
    private ActivationRequest? _request;
    private string? _requestPath;

    /// <summary>آخرین خرید همین مشتری (تمدید) یا مشتری انتخاب‌شده (انتقال).</summary>
    private IssueRecord? _last;

    /// <summary>نام الگویی که پایه‌ی تصمیم‌های فعلی است — در سابقه ثبت می‌شود.</summary>
    private string? _template;

    private bool _loading;

    public MainWindow()
    {
        InitializeComponent();
        UseKey(_settings.KeyPath, remember: false);
        UpdateSummary();

        // «باز کردن با…» یا کشیدن فایل روی exe: درخواست یا لایسنس از خط فرمان.
        if (Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(File.Exists) is { } file)
            Loaded += (_, _) => OpenFile(file);
    }

    private void OpenFile(string path)
    {
        if (path.EndsWith(LicenseCodec.LicenseExtension, StringComparison.OrdinalIgnoreCase))
            Inspect(path);
        else
            OpenRequest(path);
    }

    // ==================== کلید ====================

    private void OnPickKey(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "کلید خصوصی (gasiso-license-private.pem)",
            Filter = "کلید خصوصی (*.pem)|*.pem",
            InitialDirectory = _data?.Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyComputer)
        };
        if (dialog.ShowDialog(this) == true) UseKey(dialog.FileName, remember: true);
    }

    private void UseKey(string? path, bool remember)
    {
        if (path is null || !File.Exists(path))
        {
            _data = null;
            KeyText.Text = "کلید خصوصی انتخاب نشده";
            KeyText.Foreground = Brushes.Firebrick;
            KeyDetail.Text = "«انتخاب کلید خصوصی…» را بزنید (فایل gasiso-license-private.pem روی فلش).";
            RefreshTemplates();
            RefreshCustomers();
            return;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        _data = new IssuerData(folder);
        _settings.KeyPath = path;
        if (remember) _settings.Save();

        string keyId = "—";
        var pub = Path.Combine(folder, PublicKeyName);
        if (File.Exists(pub))
        {
            try
            {
                using var key = LicenseKeys.FromPem(File.ReadAllText(pub));
                keyId = LicenseKeys.KeyIdOf(key);
            }
            catch (Exception ex) when (ex is LicenseException or IOException or ArgumentException)
            {
                keyId = "کلید عمومی خوانده نشد";
            }
        }

        KeyText.Text = "کلید: " + path;
        KeyText.Foreground = Brushes.Black;
        KeyDetail.Text = $"شناسه‌ی کلید {keyId} · سابقه و الگوها در همین پوشه · {_data.History().Count} صدور ثبت‌شده";
        if (InsideGitRepository(folder) is { } repo)
        {
            KeyDetail.Text += $"\n⚠ این پوشه داخل مخزن گیت است ({repo}) — کلید خصوصی هرگز نباید آنجا باشد.";
            KeyDetail.Foreground = Brushes.Firebrick;
        }

        RefreshTemplates();
        RefreshCustomers();
        if (_request is not null) ShowRequest();
    }

    private static string? InsideGitRepository(string dir)
    {
        for (var d = new DirectoryInfo(dir); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")))
                return d.FullName;
        return null;
    }

    // ==================== درخواست ====================

    private void OnOpenRequest(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "فایل درخواست مشتری",
            Filter = LicenseCodec.RequestDialogFilter
        };
        if (dialog.ShowDialog(this) == true) OpenRequest(dialog.FileName);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        OpenFile(files[0]);
    }

    private void OpenRequest(string path)
    {
        if (_data is null)
        {
            Ui.Info("اول کلید خصوصی را انتخاب کنید — سابقه و الگوها کنار آن‌اند.");
            return;
        }

        ActivationRequest request;
        try
        {
            request = LicenseCodec.ReadRequest(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is LicenseException or IOException or UnauthorizedAccessException)
        {
            Ui.Warn("درخواست خوانده نشد:\n" + ex.Message);
            return;
        }

        if (request.Stamps.Count > License.MaxStamps)
        {
            Ui.Warn($"درخواست {request.Stamps.Count} مهر دارد؛ سقف هر لایسنس {License.MaxStamps} مهر است.");
            return;
        }

        _request = request;
        _requestPath = path;
        TransferBox.IsChecked = false;
        ShowRequest();
    }

    private void ShowRequest()
    {
        if (_request is not { } r || _data is null) return;

        RequestGrid.Visibility = Visibility.Visible;
        SpecPanel.IsEnabled = true;
        CustomerText.Text = r.CompanyCode is null ? r.CustomerName : $"{r.CustomerName}  (کد {r.CompanyCode})";
        MachineText.Text = r.MachineId;
        AskedRolesText.Text = StampRoles.Describe(Prefill.RequestedRoles(r)) +
                              $"   ·   نسخه‌ی برنامه {r.AppVersion ?? "—"} · {Issuer.Jalali(r.RequestedAtUtc, true)}";

        // انتقال فقط برای رایانه‌ای که هنوز لایسنس ندارد (درخواستش شناسه‌ی مشتری ندارد).
        var customers = _data.Customers();
        TransferBox.IsEnabled = r.CustomerId is null && customers.Count > 0;
        _loading = true;
        TransferCustomer.Items.Clear();
        foreach (var c in customers)
            TransferCustomer.Items.Add(new ComboBoxItem
            {
                Content = $"{c.CustomerName}  —  تا {Issuer.Jalali(c.ValidUntilUtc)}",
                Tag = c
            });
        // پیشنهاد: هم‌نام با درخواست.
        TransferCustomer.SelectedItem = TransferCustomer.Items.Cast<ComboBoxItem>()
            .FirstOrDefault(i => ((IssueRecord)i.Tag).CustomerName == r.CustomerName) ??
            TransferCustomer.Items.Cast<ComboBoxItem>().FirstOrDefault();
        _loading = false;
        TransferCustomer.IsEnabled = TransferBox.IsChecked == true;

        BuildStampList();
        ApplyDefaultBase();
    }

    private Guid? TransferTo =>
        TransferBox.IsChecked == true && (TransferCustomer.SelectedItem as ComboBoxItem)?.Tag is IssueRecord c
            ? c.CustomerId
            : null;

    private void OnTransferChanged(object sender, RoutedEventArgs e)
    {
        TransferCustomer.IsEnabled = TransferBox.IsChecked == true;
        ApplyDefaultBase();
    }

    private void OnTransferCustomerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && TransferBox.IsChecked == true) ApplyDefaultBase();
    }

    /// <summary>
    /// پایه‌ی پیش‌فرض: مشتری تکراری ← «مثل خرید قبلی»؛ مشتری تازه ← اولین الگو با
    /// نقش‌هایی که خودش خواسته.
    /// </summary>
    private void ApplyDefaultBase()
    {
        if (_request is not { } r || _data is null) return;

        var customer = TransferTo ?? r.CustomerId;
        _last = customer is { } id ? _data.LastFor(id) : null;
        var kind = Issuer.KindOf(r, TransferTo);

        KindText.Text = Issuer.Describe(kind) + kind switch
        {
            IssueKind.Renewal when _last is null =>
                "  —  ⚠ شناسه‌ی مشتری این درخواست در سابقه‌ی این کلید نیست (سابقه‌ی پوشه‌ی دیگری؟).",
            IssueKind.Renewal => $"  —  شناسه‌ی مشتری {r.CustomerId}",
            IssueKind.Transfer => "  —  نقشه‌های ثبت‌شده‌ی قبلی مشتری روی رایانه‌ی تازه معتبر می‌مانند.",
            _ => "  —  شناسه‌ی مشتری تازه ساخته می‌شود."
        };
        LastText.Text = _last is null
            ? ""
            : $"خرید قبلی: {Issuer.Jalali(_last.IssuedAtUtc)} · {_last.Days} روز · {_last.Tokens} توکن · " +
              $"{StampRoles.Describe(_last.Roles)} · تا {Issuer.Jalali(_last.ValidUntilUtc)}" +
              (_last.Template is null ? "" : $" · الگوی «{_last.Template}»");
        LikeLastButton.IsEnabled = _last is not null;

        if (_last is not null)
        {
            ApplySpec(Prefill.FromLast(r, _last, DateTime.UtcNow, TransferTo), "پایه: مثل خرید قبلی");
            return;
        }

        var templates = _data.LoadTemplates();
        var asked = Prefill.RequestedRoles(r);
        var template = templates.FirstOrDefault(t => t.Roles == asked) ?? templates[0];
        var spec = Prefill.FromTemplate(r, template, null, DateTime.UtcNow, TransferTo);
        // مشتری تازه: نقش‌ها همان که خواسته، مگر الگو دقیقاً همان را داشته باشد.
        spec = spec with { Roles = asked, Stamps = Prefill.StampsFor(r, asked) };
        ApplySpec(spec, $"پایه: الگوی «{template.Name}» با نقش‌های درخواستی");
    }

    // ==================== الگوها ====================

    private void RefreshTemplates()
    {
        _loading = true;
        TemplateBox.Items.Clear();
        TemplateBox.Items.Add(new ComboBoxItem { Content = "— الگو —", Tag = null });
        if (_data is not null)
        {
            try
            {
                foreach (var t in _data.LoadTemplates())
                    TemplateBox.Items.Add(new ComboBoxItem
                    {
                        Content = $"{t.Name}  ({t.Days} روز، {t.Tokens} توکن، {StampRoles.Describe(t.Roles)})",
                        Tag = t
                    });
            }
            catch (LicenseException ex)
            {
                Ui.Warn(ex.Message);
            }
        }
        TemplateBox.SelectedIndex = 0;
        _loading = false;
    }

    private void OnTemplatePicked(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _request is not { } r) return;
        if ((TemplateBox.SelectedItem as ComboBoxItem)?.Tag is not IssueTemplate t) return;
        ApplySpec(Prefill.FromTemplate(r, t, _last, DateTime.UtcNow, TransferTo), $"پایه: الگوی «{t.Name}»");
    }

    private void OnLikeLast(object sender, RoutedEventArgs e)
    {
        if (_request is { } r && _last is not null)
            ApplySpec(Prefill.FromLast(r, _last, DateTime.UtcNow, TransferTo), "پایه: مثل خرید قبلی");
    }

    private void OnSaveTemplate(object sender, RoutedEventArgs e)
    {
        if (_data is null) return;
        if (!int.TryParse(Digits(DaysBox.Text), out int days) || !int.TryParse(Digits(TokensBox.Text), out int tokens))
        {
            Ui.Info("اول مدت و توکن را درست وارد کنید.");
            return;
        }

        var name = PromptWindow.Ask(this, "نام الگو", "مثلاً «سالانه‌ی اتحادیه» یا «سه‌ماهه‌ی شرکت»", _template ?? "");
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();

        try
        {
            var templates = _data.LoadTemplates().ToList();
            int at = templates.FindIndex(t => t.Name == name);
            var fresh = new IssueTemplate(name, days, tokens, SelectedRoles);
            if (at >= 0)
            {
                if (!Ui.Ask($"الگوی «{name}» هست. با مقادیر فعلی جایگزین شود؟")) return;
                templates[at] = fresh;
            }
            else
            {
                templates.Add(fresh);
            }
            _data.SaveTemplates(templates);
            _template = name;
            RefreshTemplates();
            UpdateSummary();
        }
        catch (Exception ex) when (ex is LicenseException or IOException or UnauthorizedAccessException)
        {
            Ui.Warn(ex.Message);
        }
    }

    private void OnManageTemplates(object sender, RoutedEventArgs e)
    {
        if (_data is null) return;
        try
        {
            var window = new TemplatesWindow(_data.LoadTemplates()) { Owner = this };
            if (window.ShowDialog() != true) return;
            _data.SaveTemplates(window.Result);
            RefreshTemplates();
        }
        catch (Exception ex) when (ex is LicenseException or IOException or UnauthorizedAccessException)
        {
            Ui.Warn(ex.Message);
        }
    }

    // ==================== تصمیم‌ها ====================

    private LicenseRole SelectedRoles =>
        (RoleInspector.IsChecked == true ? LicenseRole.Inspector : LicenseRole.None) |
        (RoleUnion.IsChecked == true ? LicenseRole.Union : LicenseRole.None) |
        (RoleCompany.IsChecked == true ? LicenseRole.Company : LicenseRole.None);

    private void BuildStampList()
    {
        StampsPanel.Children.Clear();
        if (_request is not { } r) return;

        foreach (var role in StampRoles.All)
        {
            var kind = StampRoles.KindOf(role);
            var stamps = r.Stamps.Where(s => s.Kind == kind).ToList();
            StampsPanel.Children.Add(new TextBlock
            {
                Text = $"مهر {StampRoles.Name(kind)} ({stamps.Count})",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, StampsPanel.Children.Count == 0 ? 0 : 6, 0, 2),
                Tag = role
            });
            if (stamps.Count == 0)
                StampsPanel.Children.Add(new TextBlock
                {
                    Text = "   — در درخواست نیست —",
                    Foreground = Brushes.Gray,
                    Tag = role
                });
            foreach (var s in stamps)
            {
                var box = new CheckBox
                {
                    Content = $"{(string.IsNullOrWhiteSpace(s.Label) ? "بی‌نام" : s.Label)}   ·   {s.Sha256[..12]}…",
                    Tag = s,
                    IsChecked = true,
                    Margin = new Thickness(14, 2, 0, 2)
                };
                box.Checked += OnSpecChanged;
                box.Unchecked += OnSpecChanged;
                StampsPanel.Children.Add(box);
            }
        }
    }

    private void ApplySpec(IssueSpec spec, string baseText)
    {
        _loading = true;
        try
        {
            RoleInspector.IsChecked = spec.Roles.HasFlag(LicenseRole.Inspector);
            RoleUnion.IsChecked = spec.Roles.HasFlag(LicenseRole.Union);
            RoleCompany.IsChecked = spec.Roles.HasFlag(LicenseRole.Company);

            foreach (var box in StampsPanel.Children.OfType<CheckBox>())
            {
                var s = (LicensedStamp)box.Tag;
                box.IsChecked = spec.Stamps.Any(x => x.Kind == s.Kind && x.Sha256 == s.Sha256);
            }

            StartBox.Text = Issuer.JalaliDate(spec.StartLocal);
            DaysBox.Text = spec.Days.ToString(CultureInfo.InvariantCulture);
            TokensBox.Text = spec.Tokens.ToString(CultureInfo.InvariantCulture);
            _template = spec.Template;
            BaseText.Text = baseText + " — هر عددی را می‌توانید عوض کنید.";
        }
        finally
        {
            _loading = false;
        }
        UpdateSummary();
    }

    private void OnSpecChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        // نقش تازه‌تیک‌خورده: مهرهای آن نقش هم به‌طور پیش‌فرض می‌آیند.
        if (sender is CheckBox { Tag: null, IsChecked: true } roleBox)
        {
            var kind = roleBox == RoleInspector ? StampKind.Inspector
                     : roleBox == RoleUnion ? StampKind.Union
                     : StampKind.Company;
            foreach (var box in StampsPanel.Children.OfType<CheckBox>())
                if (((LicensedStamp)box.Tag).Kind == kind) box.IsChecked = true;
        }
        UpdateSummary();
    }

    private void OnSpecTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_loading) UpdateSummary();
    }

    private static string Digits(string s) => new(s.Trim().Select(c => c switch
    {
        >= '۰' and <= '۹' => (char)(c - '۰' + '0'),
        >= '٠' and <= '٩' => (char)(c - '٠' + '0'),
        _ => c
    }).ToArray());

    /// <summary>تصمیم‌های فعلی پنجره، یا دلیل ناتمام بودنشان.</summary>
    private (IssueSpec? Spec, string? Problem) ReadSpec()
    {
        if (Issuer.ParseJalali(StartBox.Text) is not { } start)
            return (null, "روز شروع را به شکل ۱۴۰۵/۰۸/۱۴ بنویسید.");
        if (!int.TryParse(Digits(DaysBox.Text), NumberStyles.None, CultureInfo.InvariantCulture, out int days))
            return (null, "مدت (روز) را بنویسید.");
        if (!int.TryParse(Digits(TokensBox.Text), NumberStyles.None, CultureInfo.InvariantCulture, out int tokens))
            return (null, "تعداد توکن را بنویسید.");

        var roles = SelectedRoles;
        var stamps = StampsPanel.Children.OfType<CheckBox>()
            .Where(b => b.IsChecked == true)
            .Select(b => (LicensedStamp)b.Tag)
            .Where(s => roles.HasFlag(StampRoles.RoleOf(s.Kind)))
            .ToList();

        return (new IssueSpec(start, days, tokens, roles, stamps, TransferTo, _template), null);
    }

    private void UpdateSummary()
    {
        // مهرهای نقشِ تیک‌نخورده کم‌رنگ می‌شوند تا معلوم باشد در لایسنس نمی‌آیند.
        var roles = SelectedRoles;
        foreach (UIElement child in StampsPanel.Children)
        {
            var role = child switch
            {
                CheckBox { Tag: LicensedStamp s } => StampRoles.RoleOf(s.Kind),
                FrameworkElement { Tag: LicenseRole r } => r,
                _ => LicenseRole.None
            };
            child.IsEnabled = roles.HasFlag(role);
            child.Opacity = roles.HasFlag(role) ? 1 : 0.45;
        }

        IssueButton.IsEnabled = false;
        if (_request is not { } request)
        {
            ShowSummary("درخواستی باز نشده است.", ok: null);
            return;
        }

        var (spec, problem) = ReadSpec();
        StartNote.Text = Issuer.ParseJalali(StartBox.Text) is { } day
            ? (day.Date == DateTime.Today ? "امروز — از همین لحظه" : day.Date < DateTime.Today ? "گذشته — از همین لحظه" : "")
            : "";
        EndNote.Text = spec is not null && spec.Days > 0
            ? "پایان: " + Issuer.Jalali(Issuer.StartUtc(spec.StartLocal, DateTime.UtcNow).AddDays(spec.Days), true)
            : "";

        if (spec is null)
        {
            ShowSummary(problem!, ok: false);
            return;
        }

        try
        {
            var license = Issuer.Build(request, spec, DateTime.UtcNow);
            var kind = Issuer.KindOf(request, spec.TransferTo);
            ShowSummary(
                $"{license.CustomerName}  —  {Issuer.Describe(kind)}\n" +
                $"نقش‌ها: {StampRoles.Describe(license.Roles)}\n" +
                $"از {Issuer.Jalali(license.ValidFromUtc, true)} تا {Issuer.Jalali(license.ValidUntilUtc, true)}  ({spec.Days} روز)\n" +
                $"توکن: {license.DrawingQuota}\n" +
                "مهرها: " + string.Join("، ", StampRoles.All.Where(license.HasRole)
                    .Select(r => $"{license.StampsOf(StampRoles.KindOf(r)).Count()} {StampRoles.Name(r)}")) +
                (spec.Template is null ? "" : $"\nپایه: الگوی «{spec.Template}» (در سابقه ثبت می‌شود)") +
                NoStampNote(license),
                ok: true);
            IssueButton.IsEnabled = _data is not null;
        }
        catch (LicenseException ex)
        {
            ShowSummary(ex.Message, ok: false);
        }
    }

    /// <summary>نقش بی‌مهر مجاز است، ولی صادرکننده باید بداند مهرش چاپ نمی‌شود.</summary>
    private static string NoStampNote(License license)
    {
        var bare = StampRoles.All.Where(r => license.HasRole(r) && !license.StampsOf(StampRoles.KindOf(r)).Any())
                                 .Select(StampRoles.Name).ToList();
        return bare.Count == 0
            ? ""
            : $"\n⚠ بدون مهر: {string.Join("، ", bare)} — کار می‌کند ولی این مهر روی برگه نمی‌آید تا با تمدید اضافه شود.";
    }

    private void ShowSummary(string text, bool? ok)
    {
        SummaryText.Text = text;
        var color = ok switch
        {
            true => Color.FromRgb(0x1E, 0x84, 0x49),
            false => Color.FromRgb(0xB0, 0x3A, 0x2E),
            null => Color.FromRgb(0x88, 0x88, 0x88)
        };
        SummaryText.Foreground = ok == false ? new SolidColorBrush(color) : Brushes.Black;
        SummaryBorder.BorderBrush = new SolidColorBrush(color);
        SummaryBorder.Background = new SolidColorBrush(Color.FromArgb(0x12, color.R, color.G, color.B));
    }

    // ==================== صدور ====================

    private void OnIssue(object sender, RoutedEventArgs e)
    {
        if (_request is not { } request || _data is null || _settings.KeyPath is not { } keyPath) return;
        var (spec, problem) = ReadSpec();
        if (spec is null)
        {
            Ui.Info(problem!);
            return;
        }
        if (PasswordBox.Password.Length == 0)
        {
            Ui.Info("رمز کلید خصوصی را بنویسید.");
            PasswordBox.Focus();
            return;
        }

        License license;
        try
        {
            license = Issuer.Build(request, spec, DateTime.UtcNow);
        }
        catch (LicenseException ex)
        {
            Ui.Warn(ex.Message);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "ذخیره‌ی لایسنس",
            Filter = LicenseCodec.LicenseDialogFilter,
            DefaultExt = LicenseCodec.LicenseExtension,
            AddExtension = true,
            FileName = Issuer.SuggestFileName(license),
            InitialDirectory = Path.GetDirectoryName(Path.GetFullPath(_requestPath!))
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            using (var key = Issuer.LoadPrivateKey(keyPath, PasswordBox.Password))
                File.WriteAllText(dialog.FileName, LicenseCodec.Write(license, key));
            _data.Record(license, Issuer.KindOf(request, spec.TransferTo), spec.Days, spec.Template, dialog.FileName);
        }
        catch (Exception ex) when (ex is LicenseException or IOException or UnauthorizedAccessException)
        {
            Ui.Warn(ex.Message);
            return;
        }
        finally
        {
            PasswordBox.Clear();
        }

        RefreshCustomers();
        UseKey(keyPath, remember: false);
        Ui.Info($"لایسنس صادر و در سابقه ثبت شد:\n\n{dialog.FileName}\n\n" +
                "این فایل را برای مشتری بفرستید؛ با «وارد کردن لایسنس» نصبش می‌کند.");
    }

    // ==================== مشتریان ====================

    private sealed record CustomerRow(string Name, string Roles, string Until, int Days, int Tokens,
                                      string Template, int Count, Guid CustomerId);

    private void RefreshCustomers()
    {
        CustomersList.Items.Clear();
        if (_data is null) return;
        var history = _data.History();
        foreach (var c in _data.Customers())
            CustomersList.Items.Add(new CustomerRow(
                c.CompanyCode is null ? c.CustomerName : $"{c.CustomerName} ({c.CompanyCode})",
                StampRoles.Describe(c.Roles), Issuer.Jalali(c.ValidUntilUtc), c.Days, c.Tokens,
                c.Template ?? "—", history.Count(h => h.CustomerId == c.CustomerId), c.CustomerId));
    }

    private void OnCopyCustomerId(object sender, RoutedEventArgs e)
    {
        if (CustomersList.SelectedItem is not CustomerRow row) return;
        try
        {
            Clipboard.SetText(row.CustomerId.ToString());
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Ui.Info(row.CustomerId.ToString());
        }
    }

    private void OnOpenDataFolder(object sender, RoutedEventArgs e)
    {
        if (_data is not null)
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_data.Folder}\"") { UseShellExecute = true });
    }

    // ==================== بازرسی ====================

    private void OnInspect(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "فایل لایسنس", Filter = LicenseCodec.LicenseDialogFilter };
        if (dialog.ShowDialog(this) == true) Inspect(dialog.FileName);
    }

    private void Inspect(string path)
    {
        Tabs.SelectedIndex = 2;
        if (_data is null || !File.Exists(Path.Combine(_data.Folder, PublicKeyName)))
        {
            InspectText.Text = $"کلید عمومی ({PublicKeyName}) کنار کلید خصوصی پیدا نشد.";
            return;
        }

        try
        {
            using var pub = LicenseKeys.FromPem(File.ReadAllText(Path.Combine(_data.Folder, PublicKeyName)));
            var l = LicenseCodec.Read(File.ReadAllText(path), pub);
            InspectText.Text =
                $"✔ امضا معتبر است\n\n" +
                $"مشتری: {l.CustomerName}{(l.CompanyCode is null ? "" : $"  (کد {l.CompanyCode})")}\n" +
                $"شناسه‌ی مشتری: {l.CustomerId}\n" +
                $"شناسه‌ی لایسنس: {l.LicenseId}\n" +
                $"دستگاه: {l.MachineId}\n" +
                $"نقش‌ها: {StampRoles.Describe(l.Roles)}\n" +
                $"از {Issuer.Jalali(l.ValidFromUtc, true)} تا {Issuer.Jalali(l.ValidUntilUtc, true)}\n" +
                $"توکن: {l.DrawingQuota}\n" +
                $"صادرشده در: {Issuer.Jalali(l.IssuedAtUtc, true)} · پایه: {l.Plan}\n\n" +
                $"مهرها ({l.Stamps.Count}):\n" +
                string.Join("\n", l.Stamps.Select(s => $"   {StampRoles.Name(s.Kind)} — {s.Label ?? "بی‌نام"} — {s.Sha256[..16]}…"));
        }
        catch (Exception ex) when (ex is LicenseException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            InspectText.Text = "✘ " + ex.Message;
        }
    }
}
