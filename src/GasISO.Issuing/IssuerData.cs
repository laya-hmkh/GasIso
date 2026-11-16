using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GasISO.Domain.Licensing;

namespace GasISO.Issuing;

/// <summary>یک الگوی صدور — برای پر کردن سریع مدت، توکن و نقش‌ها.</summary>
public sealed record IssueTemplate(string Name, int Days, int Tokens, LicenseRole Roles);

/// <summary>یک سطر سابقه‌ی صدور — همه‌ی آنچه برای «مثل خرید قبلی» لازم است.</summary>
public sealed record IssueRecord
{
    public DateTime IssuedAtUtc { get; init; }
    public Guid LicenseId { get; init; }
    public Guid CustomerId { get; init; }
    public string CustomerName { get; init; } = "";
    public string? CompanyCode { get; init; }
    public string MachineId { get; init; } = "";
    public IssueKind Kind { get; init; }
    public DateTime ValidFromUtc { get; init; }
    public DateTime ValidUntilUtc { get; init; }
    public int Days { get; init; }
    public int Tokens { get; init; }
    public LicenseRole Roles { get; init; }
    public List<LicensedStamp> Stamps { get; init; } = [];
    public string? Template { get; init; }
    public string? File { get; init; }
}

/// <summary>
/// داده‌های صاحب نرم‌افزار، <b>کنار کلید خصوصی</b>: دفتر صدور، سابقه و الگوها.
/// </summary>
/// <remarks>
/// کنار کلید است تا با همان فلش پشتیبان‌گیری شود: کلیدی که بی‌سابقه برگردد،
/// انتقال دستگاه مشتری‌های قدیمی را ناممکن می‌کند (شناسه‌ی مشتری فقط در سابقه است).
/// <list type="bullet">
/// <item><c>issued-licenses.csv</c> — برای باز کردن در اکسل.</item>
/// <item><c>issued-licenses.jsonl</c> — سابقه‌ی کامل، مبنای «مثل خرید قبلی».</item>
/// <item><c>templates.json</c> — الگوها.</item>
/// </list>
/// </remarks>
public sealed class IssuerData(string folder)
{
    public const string CsvName = "issued-licenses.csv";
    public const string HistoryName = "issued-licenses.jsonl";
    public const string TemplatesName = "templates.json";

    private static readonly JsonSerializerOptions LineOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions FileOptions = new(LineOptions) { WriteIndented = true };

    public string Folder { get; } = Path.GetFullPath(folder);

    private string PathOf(string name) => Path.Combine(Folder, name);

    /// <summary>الگوی پیش‌فرض اولین اجرا — همان پلن ماهانه‌ی پیشین.</summary>
    public static readonly IssueTemplate Default = new("ماهانه‌ی شرکت", 30, 50, LicenseRole.Company);

    // ==================== الگوها ====================

    public IReadOnlyList<IssueTemplate> LoadTemplates()
    {
        var path = PathOf(TemplatesName);
        if (!File.Exists(path)) return [Default];
        try
        {
            var list = JsonSerializer.Deserialize<List<IssueTemplate>>(File.ReadAllText(path), FileOptions);
            return list is { Count: > 0 } ? list : [Default];
        }
        catch (JsonException ex)
        {
            throw new LicenseException($"فایل الگوها خوانده نشد ({TemplatesName}).", ex);
        }
    }

    public void SaveTemplates(IEnumerable<IssueTemplate> templates)
    {
        var list = templates.ToList();
        foreach (var t in list)
        {
            if (string.IsNullOrWhiteSpace(t.Name))
                throw new LicenseException("نام الگو خالی است.");
            if (t.Days is < 1 or > License.MaxDays || t.Tokens is < 1 or > License.MaxQuota)
                throw new LicenseException($"مدت یا توکن الگوی «{t.Name}» نامعقول است.");
            if (t.Roles == LicenseRole.None)
                throw new LicenseException($"الگوی «{t.Name}» هیچ نقشی ندارد.");
        }
        if (list.Select(t => t.Name.Trim()).Distinct().Count() != list.Count)
            throw new LicenseException("دو الگو هم‌نام‌اند.");

        WriteAtomically(PathOf(TemplatesName), JsonSerializer.Serialize(list, FileOptions));
    }

    // ==================== سابقه ====================

    public IReadOnlyList<IssueRecord> History()
    {
        var path = PathOf(HistoryName);
        if (!File.Exists(path)) return [];

        var records = new List<IssueRecord>();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                if (JsonSerializer.Deserialize<IssueRecord>(line, LineOptions) is { } r) records.Add(r);
            }
            catch (JsonException)
            {
                // سطر خراب نباید کل سابقه را بی‌استفاده کند؛ CSV هم نسخه‌ی دوم است.
            }
        }
        return records;
    }

    /// <summary>آخرین لایسنس این مشتری، یا <c>null</c>.</summary>
    public IssueRecord? LastFor(Guid customerId) =>
        History().Where(r => r.CustomerId == customerId).MaxBy(r => r.IssuedAtUtc);

    /// <summary>هر مشتری یک بار، با آخرین لایسنسش — تازه‌ترین بالا.</summary>
    public IReadOnlyList<IssueRecord> Customers() =>
        History().GroupBy(r => r.CustomerId)
                 .Select(g => g.MaxBy(r => r.IssuedAtUtc)!)
                 .OrderByDescending(r => r.IssuedAtUtc)
                 .ToList();

    /// <summary>ثبت یک صدور در سابقه و دفتر CSV.</summary>
    public void Record(License license, IssueKind kind, int days, string? template, string? file)
    {
        Directory.CreateDirectory(Folder);

        var record = new IssueRecord
        {
            IssuedAtUtc = license.IssuedAtUtc,
            LicenseId = license.LicenseId,
            CustomerId = license.CustomerId,
            CustomerName = license.CustomerName,
            CompanyCode = license.CompanyCode,
            MachineId = license.MachineId,
            Kind = kind,
            ValidFromUtc = license.ValidFromUtc,
            ValidUntilUtc = license.ValidUntilUtc,
            Days = days,
            Tokens = license.DrawingQuota,
            Roles = license.Roles,
            Stamps = license.Stamps,
            Template = template,
            File = file is null ? null : Path.GetFileName(file)
        };
        File.AppendAllText(PathOf(HistoryName),
            JsonSerializer.Serialize(record, LineOptions) + "\n", Encoding.UTF8);

        var csv = PathOf(CsvName);
        if (!File.Exists(csv))
            File.WriteAllText(csv,
                "issuedAtUtc,licenseId,customerId,customer,companyCode,machineId,kind,validFromUtc,validUntilUtc,tokens,roles,stamps\n",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        File.AppendAllText(csv, string.Join(',',
            license.IssuedAtUtc.ToString("O", CultureInfo.InvariantCulture), license.LicenseId, license.CustomerId,
            Csv(license.CustomerName), Csv(license.CompanyCode ?? ""), license.MachineId, kind,
            license.ValidFromUtc.ToString("O", CultureInfo.InvariantCulture),
            license.ValidUntilUtc.ToString("O", CultureInfo.InvariantCulture),
            license.DrawingQuota, Csv(license.Roles.ToString()), license.Stamps.Count) + "\n", Encoding.UTF8);
    }

    private static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

    private static void WriteAtomically(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text, Encoding.UTF8);
        File.Move(temp, path, overwrite: true);
    }
}

/// <summary>پیش‌پر کردن تصمیم‌ها از الگو یا خرید قبلی — هر عدد بعداً ویرایش‌پذیر است.</summary>
public static class Prefill
{
    /// <summary>
    /// روز شروع پیشنهادی: در تمدیدی که لایسنس قبلی هنوز تمام نشده، فردای پایانش
    /// (تا روزهای خریده‌شده نسوزند)؛ وگرنه امروز. انتقال به رایانه‌ی تازه همیشه از
    /// امروز است — مشتری همین حالا لازمش دارد و باقی‌مانده را صاحب نرم‌افزار می‌دهد.
    /// </summary>
    public static DateTime SuggestedStart(IssueRecord? last, DateTime nowUtc)
    {
        var today = nowUtc.ToLocalTime().Date;
        if (last is null || last.ValidUntilUtc <= nowUtc) return today;
        var end = last.ValidUntilUtc.ToLocalTime();
        return end.Date > today ? end.Date : today;
    }

    /// <summary>مهرهای درخواست که زیر نقش‌های انتخاب‌شده‌اند.</summary>
    /// <summary>مهرهای درخواست برای این نقش‌ها — از اتحادیه فقط اولی (اتحادیه یک مهر دارد).</summary>
    public static List<LicensedStamp> StampsFor(ActivationRequest request, LicenseRole roles)
    {
        var union = request.Stamps.FirstOrDefault(s => s.Kind == StampKind.Union);
        return request.Stamps
            .Where(s => roles.HasFlag(StampRoles.RoleOf(s.Kind)))
            .Where(s => s.Kind != StampKind.Union || ReferenceEquals(s, union))
            .ToList();
    }

    public static IssueSpec FromTemplate(ActivationRequest request, IssueTemplate template,
                                         IssueRecord? last, DateTime nowUtc, Guid? transferTo = null) =>
        new(SuggestedStart(transferTo is null ? last : null, nowUtc), template.Days, template.Tokens, template.Roles,
            StampsFor(request, template.Roles), transferTo, template.Name);

    /// <summary>
    /// «مثل خرید قبلی»: همان مدت، توکن و نقش‌ها. مهرها از درخواست تازه می‌آیند
    /// (مشتری ممکن است مهری اضافه یا عوض کرده باشد).
    /// </summary>
    public static IssueSpec FromLast(ActivationRequest request, IssueRecord last, DateTime nowUtc,
                                     Guid? transferTo = null) =>
        new(SuggestedStart(transferTo is null ? last : null, nowUtc), last.Days, last.Tokens, last.Roles,
            StampsFor(request, last.Roles), transferTo, last.Template);

    /// <summary>
    /// نقش‌هایی که پیش از هر الگو پیشنهاد می‌شوند: آنچه مشتری خواسته، و اگر نخواسته
    /// (درخواست قدیمی)، نقش هر نوع مهری که فرستاده.
    /// </summary>
    public static LicenseRole RequestedRoles(ActivationRequest request)
    {
        if (request.Roles != LicenseRole.None) return request.Roles;
        var roles = LicenseRole.None;
        foreach (var s in request.Stamps) roles |= StampRoles.RoleOf(s.Kind);
        return roles;
    }
}
