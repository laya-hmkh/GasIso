using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GasISO.Domain.Licensing;
using GasISO.Issuing;

namespace GasISO.LicenseStudio;

/// <summary>افزودن، ویرایش، حذف و مرتب کردن الگوهای صدور.</summary>
/// <remarks>سنجش نهایی (نام تکراری، عدد نامعقول، بی‌نقش) با <see cref="IssuerData.SaveTemplates"/> است.</remarks>
public partial class TemplatesWindow : Window
{
    private sealed class Row
    {
        public string Name = "";
        public string Days = "30";
        public string Tokens = "50";
        public LicenseRole Roles = LicenseRole.Company;
        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? "— بی‌نام —" : Name;
    }

    private readonly List<Row> _rows;
    private bool _loading;

    public IReadOnlyList<IssueTemplate> Result { get; private set; } = [];

    public TemplatesWindow(IReadOnlyList<IssueTemplate> templates)
    {
        InitializeComponent();
        _rows = templates.Select(t => new Row
        {
            Name = t.Name,
            Days = t.Days.ToString(CultureInfo.InvariantCulture),
            Tokens = t.Tokens.ToString(CultureInfo.InvariantCulture),
            Roles = t.Roles
        }).ToList();
        Refresh(_rows.FirstOrDefault());
    }

    private Row? Current => List.SelectedItem as Row;

    private void Refresh(Row? select)
    {
        _loading = true;
        List.Items.Clear();
        foreach (var r in _rows) List.Items.Add(r);
        List.SelectedItem = select;
        _loading = false;
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        var r = Current;
        Editor.IsEnabled = r is not null;
        _loading = true;
        NameBox.Text = r?.Name ?? "";
        DaysBox.Text = r?.Days ?? "";
        TokensBox.Text = r?.Tokens ?? "";
        RoleInspector.IsChecked = r?.Roles.HasFlag(LicenseRole.Inspector) == true;
        RoleUnion.IsChecked = r?.Roles.HasFlag(LicenseRole.Union) == true;
        RoleCompany.IsChecked = r?.Roles.HasFlag(LicenseRole.Company) == true;
        _loading = false;
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) ShowCurrent();
    }

    private void OnEdited(object sender, RoutedEventArgs e)
    {
        if (_loading || Current is not { } r) return;
        r.Name = NameBox.Text;
        r.Days = DaysBox.Text;
        r.Tokens = TokensBox.Text;
        r.Roles = (RoleInspector.IsChecked == true ? LicenseRole.Inspector : LicenseRole.None) |
                  (RoleUnion.IsChecked == true ? LicenseRole.Union : LicenseRole.None) |
                  (RoleCompany.IsChecked == true ? LicenseRole.Company : LicenseRole.None);
        List.Items.Refresh();
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var r = new Row { Name = "الگوی تازه" };
        _rows.Add(r);
        Refresh(r);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (Current is not { } r) return;
        int at = _rows.IndexOf(r);
        _rows.Remove(r);
        Refresh(_rows.ElementAtOrDefault(Math.Min(at, _rows.Count - 1)));
    }

    private void OnUp(object sender, RoutedEventArgs e)
    {
        if (Current is not { } r) return;
        int at = _rows.IndexOf(r);
        if (at <= 0) return;
        (_rows[at - 1], _rows[at]) = (_rows[at], _rows[at - 1]);
        Refresh(r);
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (_rows.Count == 0)
        {
            Ui.Info("دست‌کم یک الگو لازم است.");
            return;
        }

        var result = new List<IssueTemplate>();
        foreach (var r in _rows)
        {
            if (!int.TryParse(r.Days.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int days) ||
                !int.TryParse(r.Tokens.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int tokens))
            {
                Ui.Info($"مدت یا توکن الگوی «{r}» عدد نیست.");
                Refresh(r);
                return;
            }
            result.Add(new IssueTemplate(r.Name.Trim(), days, tokens, r.Roles));
        }

        Result = result;
        DialogResult = true;
    }
}
