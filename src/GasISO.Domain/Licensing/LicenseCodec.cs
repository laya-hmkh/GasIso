using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GasISO.Domain.Licensing;

/// <summary>خطای لایسنس — پیام آن مستقیماً به کاربر نمایش داده می‌شود.</summary>
public sealed class LicenseException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>
/// پاکتی که محتوای امضاشده را حمل می‌کند.
/// </summary>
/// <remarks>
/// <b>چرا محتوا به‌صورت base64 نگه داشته می‌شود نه JSON باز:</b> امضا روی
/// <b>بایت‌ها</b> گرفته می‌شود. اگر JSON باز بود، هر بار خواندن و نوشتن دوباره
/// (ترتیب کلیدها، فاصله‌ها، نمایش عدد) می‌توانست بایت‌ها را عوض کند و امضای
/// سالم را نامعتبر کند. با base64، همان بایت‌هایی که امضا شده‌اند همان‌هایی‌اند
/// که سنجیده می‌شوند.
/// </remarks>
public sealed class SignedEnvelope
{
    public string Payload { get; init; } = "";
    public string Signature { get; init; } = "";

    /// <summary>شناسه‌ی کلید عمومی امضاکننده — تا «کلید اشتباه» از «فایل دستکاری‌شده» جدا شود.</summary>
    public string KeyId { get; init; } = "";

    /// <summary>امضای ECDSA P-256 با SHA-256، در قالب ثابت ۶۴ بایتی.</summary>
    public static SignedEnvelope Create(byte[] payload, ECDsa privateKey) => new()
    {
        Payload = Convert.ToBase64String(payload),
        Signature = Convert.ToBase64String(privateKey.SignData(
            payload, HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation)),
        KeyId = LicenseKeys.KeyIdOf(privateKey)
    };

    /// <summary>محتوای امضاشده، فقط اگر امضا با این کلید درست باشد.</summary>
    /// <exception cref="LicenseException">کلید اشتباه، امضای نادرست یا فایل آسیب‌دیده.</exception>
    public byte[] VerifiedPayload(ECDsa publicKey)
    {
        if (!string.Equals(KeyId, LicenseKeys.KeyIdOf(publicKey), StringComparison.Ordinal))
            throw new LicenseException(
                "این لایسنس برای این نرم‌افزار صادر نشده است.");

        byte[] data, signature;
        try
        {
            data = Convert.FromBase64String(Payload);
            signature = Convert.FromBase64String(Signature);
        }
        catch (FormatException ex)
        {
            throw new LicenseException("فایل لایسنس آسیب دیده است.", ex);
        }

        if (!publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256,
                                  DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new LicenseException(
                "امضای لایسنس معتبر نیست.\n" +
                "فایل پس از صدور تغییر کرده یا لایسنس اصل نیست.");

        return data;
    }
}

/// <summary>کار با کلیدهای ECDSA لایسنس.</summary>
public static class LicenseKeys
{
    /// <summary>
    /// اثرانگشت کوتاه کلید عمومی. از کلید خصوصی هم قابل گرفتن است، چون بخش
    /// عمومی‌اش را در خود دارد.
    /// </summary>
    public static string KeyIdOf(ECDsa key) =>
        Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()))[..16]
               .ToLowerInvariant();

    /// <summary>ساخت جفت‌کلید تازه — فقط برای ابزار صدور و تست‌ها.</summary>
    public static ECDsa Generate() => ECDsa.Create(ECCurve.NamedCurves.nistP256);

    /// <summary>بارگذاری کلید از متن PEM (عمومی یا خصوصی).</summary>
    public static ECDsa FromPem(string pem)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(pem);
            return key;
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            key.Dispose();
            throw new LicenseException("کلید لایسنس معتبر نیست.", ex);
        }
    }
}

/// <summary>
/// خواندن و نوشتن فایل لایسنس (<c>.gisolic</c>) و فایل درخواست (<c>.gisoreq</c>).
/// </summary>
public static class LicenseCodec
{
    public const string LicenseExtension = ".gisolic";
    public const string RequestExtension = ".gisoreq";

    public const string LicenseDialogFilter = "لایسنس GasISO (*.gisolic)|*.gisolic";
    public const string RequestDialogFilter = "درخواست فعال‌سازی GasISO (*.gisoreq)|*.gisoreq";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    // ==================== لایسنس ====================

    /// <summary>امضا و نوشتن لایسنس. فقط ابزار صدور این را صدا می‌زند.</summary>
    public static string Write(License license, ECDsa privateKey)
    {
        Validate(license);
        var payload = JsonSerializer.SerializeToUtf8Bytes(license, Options);
        return JsonSerializer.Serialize(SignedEnvelope.Create(payload, privateKey), Options);
    }

    /// <summary>خواندن و تأیید امضای لایسنس.</summary>
    /// <exception cref="LicenseException">هر مشکلی در فایل، امضا یا محتوا.</exception>
    public static License Read(string text, ECDsa publicKey)
    {
        SignedEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<SignedEnvelope>(text, Options);
        }
        catch (JsonException ex)
        {
            throw new LicenseException("فایل لایسنس معتبر نیست.", ex);
        }

        if (envelope is null || envelope.Payload.Length == 0)
            throw new LicenseException("فایل لایسنس خالی است.");

        var payload = envelope.VerifiedPayload(publicKey);

        License? license;
        try
        {
            license = JsonSerializer.Deserialize<License>(payload, Options);
        }
        catch (JsonException ex)
        {
            // امضا درست بود ولی محتوا خوانده نشد — یعنی نگارش ناسازگار، نه دستکاری.
            throw new LicenseException(
                "این لایسنس با نگارش تازه‌تری از ابزار صدور ساخته شده است. " +
                "لطفاً برنامه را به‌روزرسانی کنید.", ex);
        }

        if (license is null)
            throw new LicenseException("فایل لایسنس خالی است.");

        if (license.FormatVersion > License.CurrentFormatVersion)
            throw new LicenseException(
                "این لایسنس با نگارش تازه‌تری از ابزار صدور ساخته شده است. " +
                "لطفاً برنامه را به‌روزرسانی کنید.");

        if (license.FormatVersion < License.CurrentFormatVersion)
            throw new LicenseException(
                "این لایسنس قدیمی است و نقش (شرکت، اتحادیه، بازرس) ندارد.\n" +
                "برای لایسنس تازه با پشتیبانی تماس بگیرید.");

        Validate(license);
        return license;
    }

    /// <summary>قواعدی که هر لایسنس باید داشته باشد — هم هنگام صدور، هم هنگام خواندن.</summary>
    /// <remarks>
    /// هنگام خواندن هم سنجیده می‌شوند، با اینکه امضا درست است: اگر روزی ابزار صدور
    /// باگی داشت و لایسنس نامعقولی امضا کرد، برنامه نباید آن را بپذیرد.
    /// </remarks>
    public static void Validate(License license)
    {
        if (license.LicenseId == Guid.Empty || license.CustomerId == Guid.Empty)
            throw new LicenseException("لایسنس شناسه ندارد.");

        if (string.IsNullOrWhiteSpace(license.MachineId))
            throw new LicenseException("لایسنس به هیچ دستگاهی گره نخورده است.");

        if (license.ValidUntilUtc <= license.ValidFromUtc)
            throw new LicenseException("بازه‌ی زمانی لایسنس نامعتبر است.");

        if (license.DrawingQuota <= 0)
            throw new LicenseException("تعداد توکن لایسنس صفر است.");

        if (license.DrawingQuota > License.MaxQuota)
            throw new LicenseException($"تعداد توکن لایسنس بیش از {License.MaxQuota} است.");

        if ((license.Roles & ~(LicenseRole.Company | LicenseRole.Union | LicenseRole.Inspector)) != 0 ||
            license.Roles == LicenseRole.None)
            throw new LicenseException("لایسنس هیچ نقشی (شرکت، اتحادیه، بازرس) ندارد.");

        foreach (var role in StampRoles.All)
        {
            var kind = StampRoles.KindOf(role);
            bool has = license.HasRole(role);
            bool stamps = license.Stamps.Any(s => s.Kind == kind);
            if (has && !stamps)
                throw new LicenseException($"لایسنس نقش «{StampRoles.Name(role)}» دارد ولی هیچ مهری برای آن ندارد.");
            if (!has && stamps)
                throw new LicenseException($"لایسنس مهر «{StampRoles.Name(role)}» دارد ولی نقشش را ندارد.");
        }

        if (license.Stamps.Count > License.MaxStamps)
            throw new LicenseException(
                $"لایسنس بیش از {License.MaxStamps} مهر دارد.");

        foreach (var stamp in license.Stamps)
            if (!IsSha256Hex(stamp.Sha256))
                throw new LicenseException("هش یکی از مهرهای لایسنس نامعتبر است.");

        if (license.Stamps.Select(s => (s.Kind, s.Sha256)).Distinct().Count() != license.Stamps.Count)
            throw new LicenseException("یک مهر بیش از یک بار در لایسنس آمده است.");
    }

    // ==================== درخواست فعال‌سازی ====================

    public static string WriteRequest(ActivationRequest request) =>
        JsonSerializer.Serialize(request, Options);

    /// <exception cref="LicenseException">فایل درخواست خوانده نشد.</exception>
    public static ActivationRequest ReadRequest(string text)
    {
        ActivationRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<ActivationRequest>(text, Options);
        }
        catch (JsonException ex)
        {
            throw new LicenseException("فایل درخواست فعال‌سازی معتبر نیست.", ex);
        }

        if (request is null || string.IsNullOrWhiteSpace(request.MachineId))
            throw new LicenseException("فایل درخواست فعال‌سازی کد دستگاه ندارد.");

        foreach (var stamp in request.Stamps)
            if (!IsSha256Hex(stamp.Sha256))
                throw new LicenseException("هش یکی از مهرهای درخواست نامعتبر است.");

        return request;
    }

    private static bool IsSha256Hex(string? s) =>
        s is { Length: 64 } && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
