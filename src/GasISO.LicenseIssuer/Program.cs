using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GasISO.Domain.Licensing;

// ابزار صدور لایسنس GasISO — فقط برای صاحب نرم‌افزار.
//
//   gasiso-issuer keygen  <پوشه‌ی بیرون از مخزن>
//   gasiso-issuer issue   <درخواست.gisoreq> --key <private.pem> [--days 30] [--quota 50]
//                                           [--from yyyy-MM-dd] [--out <لایسنس.gisolic>]
//                                           [--customer-id <شناسه>]   ← فقط برای انتقال دستگاه
//   gasiso-issuer inspect <لایسنس.gisolic> --pub <public.pem>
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
                  [--days 30] [--quota 50] [--from yyyy-MM-dd] [--out <فایل>]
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
    int days = int.Parse(Option(args, "--days") ?? Plans.MonthlyDays.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    int quota = int.Parse(Option(args, "--quota") ?? Plans.MonthlyDrawings.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    var from = Option(args, "--from") is { } f
        ? DateTime.SpecifyKind(DateTime.ParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateTimeKind.Local).ToUniversalTime()
        : DateTime.UtcNow;

    if (request.Stamps.Count > License.MaxStamps)
        throw new LicenseException(
            $"درخواست {request.Stamps.Count} مهر دارد؛ سقف هر لایسنس {License.MaxStamps} مهر است.");

    // انتقال به رایانه‌ی تازه: روی دستگاه جدید هنوز لایسنسی نیست، پس درخواست
    // شناسه‌ی مشتری ندارد. بدون این گزینه، ابزار او را مشتری تازه می‌شمرد و همه‌ی
    // نقشه‌های ثبت‌شده‌ی قبلی‌اش روی رایانه‌ی جدید «تأییدنشده» و فقط‌خواندنی
    // می‌شدند — چون مُهر ثبت به شناسه‌ی مشتری گره خورده است. شناسه را صاحب
    // نرم‌افزار از issued-licenses.csv برمی‌دارد.
    Guid? overrideCustomer = null;
    if (Option(args, "--customer-id") is { } cid)
    {
        if (!Guid.TryParse(cid, out var parsed))
            throw new LicenseException("شناسه‌ی مشتری معتبر نیست (از ستون customerId دفتر صدور بردارید).");
        if (request.CustomerId is { } existing && existing != parsed)
            throw new LicenseException(
                $"این درخواست از قبل شناسه‌ی مشتری دیگری دارد ({existing}).\n" +
                "--customer-id فقط برای رایانه‌ای است که هنوز لایسنس ندارد.");
        overrideCustomer = parsed;
    }

    var customerId = overrideCustomer ?? request.CustomerId;
    bool renewal = customerId is not null;
    var license = new License
    {
        LicenseId = Guid.NewGuid(),
        // تمدید و انتقال همان شناسه‌ی مشتری را نگه می‌دارند تا نقشه‌های ثبت‌شده‌ی
        // قبلی معتبر بمانند.
        CustomerId = customerId ?? Guid.NewGuid(),
        Plan = Plans.Monthly,
        CustomerName = request.CustomerName,
        CompanyCode = request.CompanyCode,
        MachineId = request.MachineId,
        ValidFromUtc = from,
        ValidUntilUtc = from.AddDays(days),
        DrawingQuota = quota,
        Stamps = request.Stamps,
        IssuedAtUtc = DateTime.UtcNow
    };

    var pc = new PersianCalendar();
    string Jalali(DateTime utc)
    {
        var d = utc.ToLocalTime();
        return $"{pc.GetYear(d)}/{pc.GetMonth(d):00}/{pc.GetDayOfMonth(d):00} {d:HH:mm}";
    }

    Console.WriteLine($"""

        مشتری      : {license.CustomerName}  (کد شرکت {license.CompanyCode ?? "—"})
        نوع        : {(overrideCustomer is not null ? "انتقال به رایانه‌ی تازه" : renewal ? "تمدید" : "مشتری تازه")}
        شناسه‌ی مشتری: {license.CustomerId}
        دستگاه     : {license.MachineId}
        از          : {Jalali(license.ValidFromUtc)}
        تا          : {Jalali(license.ValidUntilUtc)}   ({days} روز)
        سهمیه      : {quota} نقشه
        مهر شرکت   : {license.Stamps.Count(s => s.Kind == StampKind.Company)}
        مهر اتحادیه: {license.Stamps.Count(s => s.Kind == StampKind.Union)}
        """);

    Console.Write("صادر شود؟ (y/n) ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("لغو شد.");
        return 1;
    }

    using var key = LoadPrivateKey(keyPath);
    var output = Option(args, "--out") ??
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(requestPath))!,
                     Safe(license.CustomerName) + "-" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) +
                     LicenseCodec.LicenseExtension);

    File.WriteAllText(output, LicenseCodec.Write(license, key));
    AppendIssueLog(keyPath, license);

    Console.WriteLine($"\n✔ لایسنس صادر شد: {output}");
    return 0;
}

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
        از / تا (UTC)    : {license.ValidFromUtc:yyyy-MM-dd HH:mm} / {license.ValidUntilUtc:yyyy-MM-dd HH:mm}
        سهمیه           : {license.DrawingQuota}
        مهرها           : {license.Stamps.Count}
        """);
    foreach (var s in license.Stamps)
        Console.WriteLine($"   {s.Kind,-8} {s.Sha256[..12]}…  {s.Label}");
    return 0;
}

// ==================== کمکی ====================

static ECDsa LoadPrivateKey(string path)
{
    var pem = File.ReadAllText(path);
    var password = Password("رمز عبور کلید خصوصی: ", confirm: false);
    var key = ECDsa.Create();
    try
    {
        key.ImportFromEncryptedPem(pem, password);
        return key;
    }
    catch (CryptographicException)
    {
        key.Dispose();
        throw new LicenseException("رمز عبور کلید خصوصی نادرست است.");
    }
}

/// <summary>
/// دفتر صدور، کنار کلید خصوصی — تنها سابقه‌ی صاحب نرم‌افزار از اینکه به چه کسی
/// چه لایسنسی داده. برای انتقال دستگاه و پاسخ به مشتری لازم می‌شود.
/// </summary>
static void AppendIssueLog(string keyPath, License l)
{
    var log = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(keyPath))!, "issued-licenses.csv");
    if (!File.Exists(log))
        File.WriteAllText(log, "issuedAtUtc,licenseId,customerId,customer,companyCode,machineId,validFromUtc,validUntilUtc,quota,stamps\n");

    File.AppendAllText(log, string.Join(',',
        l.IssuedAtUtc.ToString("O", CultureInfo.InvariantCulture), l.LicenseId, l.CustomerId,
        Csv(l.CustomerName), Csv(l.CompanyCode ?? ""), l.MachineId,
        l.ValidFromUtc.ToString("O", CultureInfo.InvariantCulture),
        l.ValidUntilUtc.ToString("O", CultureInfo.InvariantCulture),
        l.DrawingQuota, l.Stamps.Count) + "\n");
}

static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

static string Safe(string name)
{
    var invalid = Path.GetInvalidFileNameChars();
    var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
    return clean.Length == 0 ? "customer" : clean;
}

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
