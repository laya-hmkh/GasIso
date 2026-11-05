using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GasISO.Domain.Licensing;
using GasISO.Issuing;

// ابزار صدور لایسنس GasISO — فقط برای صاحب نرم‌افزار.
//
//   gasiso-issuer keygen  <پوشه‌ی بیرون از مخزن>
//   gasiso-issuer issue   <درخواست.gisoreq> --key <private.pem>
//                         [--template <نام> | --like-last]
//                         [--roles company,union,inspector] [--days 30] [--tokens 50]
//                         [--from yyyy-MM-dd] [--out <لایسنس.gisolic>]
//                         [--customer-id <شناسه>]   ← فقط برای انتقال دستگاه
//   gasiso-issuer inspect <لایسنس.gisolic> --pub <public.pem>
//
// پنجره‌ی گرافیکی (gasiso-issuer-gui.exe) همین کارها را با الگو و سابقه‌ی مشتری
// آسان‌تر می‌کند؛ این ابزار پشتیبان است.
//
// کلید خصوصی با رمز عبور رمزنگاری می‌شود. رمز را می‌شود در متغیر محیطی
// GASISO_KEY_PASSWORD هم گذاشت؛ وگرنه پرسیده می‌شود.

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

try
{
    return args.FirstOrDefault() switch
    {
        "keygen" => KeyGen(args),
        "issue" => Issue(args),
        "inspect" => Inspect(args),
        _ => Usage()
    };
}
catch (LicenseException ex)
{
    Fail(ex.Message);
    return 2;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
{
    Fail(ex.Message);
    return 2;
}

// ==================== دستورها ====================

static int Usage()
{
    Console.WriteLine("""
        ابزار صدور لایسنس GasISO

          keygen  <پوشه>                  ساخت جفت‌کلید (یک‌بار برای همیشه)
          issue   <درخواست.gisoreq>       صدور لایسنس از روی درخواست مشتری
                  --key <private.pem>
                  [--template <نام> | --like-last]   پایه: الگو یا خرید قبلی مشتری
                  [--roles company,union,inspector]
                  [--days 30] [--tokens 50] [--from yyyy-MM-dd] [--out <فایل>]
                  [--customer-id <شناسه>]   برای انتقال به رایانه‌ی تازه
          inspect <لایسنس.gisolic>        نمایش و تأیید یک لایسنس
                  --pub <public.pem>
        """);
    return 1;
}

static int KeyGen(string[] args)
{
    var dir = Path.GetFullPath(args.ElementAtOrDefault(1) ?? throw new LicenseException("پوشه‌ی کلید را بدهید."));

    // مهم‌ترین نگهبان این ابزار: کلید خصوصی هرگز نباید وارد گیت شود. کلیدی که
    // یک بار push شد، برای همیشه در تاریخچه می‌ماند و همه‌ی لایسنس‌ها را بی‌ارزش
    // می‌کند — حتی اگر مخزن خصوصی باشد.
    if (InsideGitRepository(dir) is { } repo)
        throw new LicenseException(
            $"این پوشه داخل مخزن گیت است ({repo}).\n" +
            "کلید خصوصی هرگز نباید داخل مخزن باشد. پوشه‌ای بیرون از پروژه انتخاب کنید.");

    var privatePath = Path.Combine(dir, "gasiso-license-private.pem");
    var publicPath = Path.Combine(dir, "gasiso-license-public.pem");
    if (File.Exists(privatePath))
        throw new LicenseException(
            $"کلید خصوصی از قبل وجود دارد: {privatePath}\n" +
            "ساختن کلید تازه همه‌ی لایسنس‌های صادرشده را باطل می‌کند. اگر واقعاً می‌خواهید، " +
            "اول فایل قبلی را خودتان جابه‌جا کنید.");

    var password = Password("رمز عبور تازه برای کلید خصوصی: ", confirm: true);

    using var key = LicenseKeys.Generate();
    Directory.CreateDirectory(dir);

    File.WriteAllText(privatePath, key.ExportEncryptedPkcs8PrivateKeyPem(password,
        new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000)));
    File.WriteAllText(publicPath, key.ExportSubjectPublicKeyInfoPem());

    Console.WriteLine($"""

        ✔ جفت‌کلید ساخته شد — شناسه‌ی کلید: {LicenseKeys.KeyIdOf(key)}

          خصوصی: {privatePath}
          عمومی: {publicPath}

        ⚠ از کلید خصوصی و رمزش نسخه‌ی پشتیبان جداگانه بگیرید (مثلاً فلش در جای امن).
          اگر گم شود، دیگر هیچ لایسنسی نمی‌شود صادر کرد و همه‌ی مشتری‌ها باید
          نسخه‌ی تازه‌ی برنامه بگیرند.

        کلید عمومی زیر باید داخل برنامه قرار بگیرد (ProductKey.cs):

        {key.ExportSubjectPublicKeyInfoPem()}
        """);
    return 0;
}

static int Issue(string[] args)
{
    var requestPath = args.ElementAtOrDefault(1) ?? throw new LicenseException("فایل درخواست را بدهید.");
    var request = LicenseCodec.ReadRequest(File.ReadAllText(requestPath));

    var keyPath = Option(args, "--key") ?? throw new LicenseException("مسیر کلید خصوصی را با --key بدهید.");
    var data = new IssuerData(Path.GetDirectoryName(Path.GetFullPath(keyPath))!);
    var now = DateTime.UtcNow;

    if (request.Stamps.Count > License.MaxStamps)
        throw new LicenseException(
            $"درخواست {request.Stamps.Count} مهر دارد؛ سقف هر لایسنس {License.MaxStamps} مهر است.");

    // انتقال به رایانه‌ی تازه: شناسه‌ی مشتری از ستون customerId دفتر صدور.
    Guid? transfer = null;
    if (Option(args, "--customer-id") is { } cid)
    {
        if (!Guid.TryParse(cid, out var parsed))
            throw new LicenseException("شناسه‌ی مشتری معتبر نیست (از ستون customerId دفتر صدور بردارید).");
        transfer = parsed;
    }

    // پایه: «مثل خرید قبلی»، یا یک الگو (پیش‌فرض: اولین الگو). گزینه‌های صریح رویش می‌نشینند.
    var customer = transfer ?? request.CustomerId;
    var last = customer is { } c ? data.LastFor(c) : null;
    IssueSpec spec;
    if (args.Contains("--like-last"))
    {
        if (last is null)
            throw new LicenseException("برای این مشتری خرید قبلی در سابقه نیست؛ --like-last را بردارید.");
        spec = Prefill.FromLast(request, last, now, transfer);
    }
    else
    {
        var templates = data.LoadTemplates();
        var name = Option(args, "--template");
        var template = name is null
            ? templates[0]
            : templates.FirstOrDefault(t => t.Name == name)
              ?? throw new LicenseException(
                  $"الگوی «{name}» نیست. الگوها: {string.Join("، ", templates.Select(t => t.Name))}");
        spec = Prefill.FromTemplate(request, template, last, now, transfer);
    }

    if (Option(args, "--roles") is { } rolesText)
    {
        var roles = ParseRoles(rolesText);
        spec = spec with { Roles = roles, Stamps = Prefill.StampsFor(request, roles) };
    }
    if (Option(args, "--days") is { } d) spec = spec with { Days = ParseInt(d, "--days") };
    if ((Option(args, "--tokens") ?? Option(args, "--quota")) is { } q) spec = spec with { Tokens = ParseInt(q, "--tokens") };
    if (Option(args, "--from") is { } f)
        spec = spec with { StartLocal = DateTime.ParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture) };

    var license = Issuer.Build(request, spec, now);
    var kind = Issuer.KindOf(request, transfer);

    Console.WriteLine($"""

        مشتری      : {license.CustomerName}  (کد شرکت {license.CompanyCode ?? "—"})
        نوع        : {Issuer.Describe(kind)}
        شناسه‌ی مشتری: {license.CustomerId}
        دستگاه     : {license.MachineId}
        نقش‌ها     : {StampRoles.Describe(license.Roles)}
        از          : {Issuer.Jalali(license.ValidFromUtc, withTime: true)}
        تا          : {Issuer.Jalali(license.ValidUntilUtc, withTime: true)}   ({spec.Days} روز)
        توکن       : {license.DrawingQuota}
        مهرها      : شرکت {license.StampsOf(StampKind.Company).Count()} · اتحادیه {license.StampsOf(StampKind.Union).Count()} · بازرس {license.StampsOf(StampKind.Inspector).Count()}
        الگو       : {spec.Template ?? "—"}
        """);

    Console.Write("صادر شود؟ (y/n) ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("لغو شد.");
        return 1;
    }

    using var key = Issuer.LoadPrivateKey(keyPath, Password("رمز عبور کلید خصوصی: ", confirm: false));
    var output = Option(args, "--out") ??
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(requestPath))!, Issuer.SuggestFileName(license));

    File.WriteAllText(output, LicenseCodec.Write(license, key));
    data.Record(license, kind, spec.Days, spec.Template, output);

    Console.WriteLine($"\n✔ لایسنس صادر شد: {output}");
    return 0;
}

static LicenseRole ParseRoles(string text)
{
    var roles = LicenseRole.None;
    foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        roles |= part.ToLowerInvariant() switch
        {
            "company" or "شرکت" => LicenseRole.Company,
            "union" or "اتحادیه" => LicenseRole.Union,
            "inspector" or "بازرس" => LicenseRole.Inspector,
            _ => throw new LicenseException($"نقش «{part}» شناخته نیست (company, union, inspector).")
        };
    return roles;
}

static int ParseInt(string text, string option) =>
    int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
        ? n
        : throw new LicenseException($"مقدار {option} عدد نیست: {text}");

static int Inspect(string[] args)
{
    var path = args.ElementAtOrDefault(1) ?? throw new LicenseException("فایل لایسنس را بدهید.");
    var pubPath = Option(args, "--pub") ?? throw new LicenseException("مسیر کلید عمومی را با --pub بدهید.");

    using var pub = LicenseKeys.FromPem(File.ReadAllText(pubPath));
    var license = LicenseCodec.Read(File.ReadAllText(path), pub);

    Console.WriteLine($"""
        ✔ امضا معتبر است

        شناسه‌ی لایسنس : {license.LicenseId}
        شناسه‌ی مشتری  : {license.CustomerId}
        مشتری           : {license.CustomerName}
        دستگاه          : {license.MachineId}
        نقش‌ها          : {StampRoles.Describe(license.Roles)}
        از / تا          : {Issuer.Jalali(license.ValidFromUtc, true)} / {Issuer.Jalali(license.ValidUntilUtc, true)}
        توکن            : {license.DrawingQuota}
        مهرها           : {license.Stamps.Count}
        """);
    foreach (var s in license.Stamps)
        Console.WriteLine($"   {StampRoles.Name(s.Kind),-8} {s.Sha256[..12]}…  {s.Label}");
    return 0;
}

// ==================== کمکی ====================

static string? Option(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string? InsideGitRepository(string dir)
{
    for (var d = new DirectoryInfo(dir); d is not null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")))
            return d.FullName;
    return null;
}

static string Password(string prompt, bool confirm)
{
    if (Environment.GetEnvironmentVariable("GASISO_KEY_PASSWORD") is { Length: > 0 } fromEnv)
        return fromEnv;

    var first = ReadHidden(prompt);
    if (first.Length < 8)
        throw new LicenseException("رمز عبور باید دست‌کم ۸ نویسه باشد.");

    if (confirm && ReadHidden("تکرار رمز عبور: ") != first)
        throw new LicenseException("دو رمز عبور یکی نیستند.");

    return first;
}

static string ReadHidden(string prompt)
{
    Console.Write(prompt);
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

    var sb = new StringBuilder();
    while (true)
    {
        var k = Console.ReadKey(intercept: true);
        if (k.Key == ConsoleKey.Enter) break;
        if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) sb.Length--; continue; }
        sb.Append(k.KeyChar);
    }
    Console.WriteLine();
    return sb.ToString();
}

static void Fail(string message)
{
    var old = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine("✖ " + message);
    Console.ForegroundColor = old;
}
