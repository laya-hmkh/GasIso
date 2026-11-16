using System.Text.Json;
using System.Text.Json.Serialization;
using GasISO.Domain.Licensing;

namespace GasISO.Domain.Model;

/// <summary>
/// یک مهر شرکت، بازرس یا اتحادیه‌ی این رایانه — همان که دارنده‌ی آن نقش روی نقشه‌ها می‌زند.
/// </summary>
/// <remarks>
/// مهر شرکت در «مشخصات مجری» و دفترچه‌ی شرکت‌ها هم می‌تواند باشد (همراه نام و کد
/// و مدیرعامل روی برگه)؛ هر دو جا پذیرفته‌اند.
/// </remarks>
public sealed class OwnStamp
{
    public StampKind Kind { get; set; } = StampKind.Union;

    /// <summary>نام نمایشی — نام اتحادیه یا نام بازرس.</summary>
    public string? Label { get; set; }

    public EmbeddedImage Image { get; set; } = new();

    /// <summary>برای مهر بازرس: نام و کد بازرس که کنار مهر روی برگه چاپ می‌شوند.</summary>
    public string? InspectorName { get; set; }

    public string? InspectorCode { get; set; }

    public string Display =>
        string.IsNullOrWhiteSpace(Label) ? StampRoles.Name(Kind) : $"{StampRoles.Name(Kind)} — {Label}";
}

/// <summary>
/// «مهرهای من» — مهرهای شرکت، بازرس و اتحادیه‌ی این رایانه، در <c>%APPDATA%\GasISO\my-stamps.json</c>.
/// </summary>
public sealed class OwnStampBook
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public List<OwnStamp> Stamps { get; set; } = [];

    public IEnumerable<OwnStamp> Of(StampKind kind) =>
        Stamps.Where(s => s.Kind == kind && !s.Image.IsEmpty);

    public static OwnStampBook Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new OwnStampBook();
            return JsonSerializer.Deserialize<OwnStampBook>(File.ReadAllText(path), Options) ?? new OwnStampBook();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // نبودِ این فایل نباید جلوی باز شدن برنامه را بگیرد.
            return new OwnStampBook();
        }
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
    }
}
