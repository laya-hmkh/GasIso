using System.Text.Json;
using GasISO.Domain.Model;

namespace GasISO.Domain.Sizing;

/// <summary>
/// بارگذاری داده‌های مرجع از پوشه‌ی <c>data/</c>.
/// این فایل‌ها منبع حقیقت‌اند و از <c>Guide/rule.xlsx</c> استخراج شده‌اند.
/// </summary>
public static class SizingDataLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<PipeSize> LoadPipeSizes(string dataDir)
    {
        var doc = Read(dataDir, "pipe-sizes.json");
        return doc.RootElement.GetProperty("sizes").EnumerateArray()
            .Select(e => new PipeSize(
                e.GetProperty("key").GetString()!,
                e.GetProperty("inch").GetDouble(),
                e.GetProperty("order").GetInt32(),
                e.GetProperty("color").GetString()!))
            .OrderBy(s => s.Order)
            .ToList();
    }

    public static IReadOnlyList<ConsumerType> LoadConsumers(string dataDir)
    {
        var doc = Read(dataDir, "consumers.json");
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .Select(e => new ConsumerType(
                e.GetProperty("code").GetString()!,
                e.GetProperty("nameFa").GetString()!,
                e.GetProperty("demand").GetDouble()))
            .ToList();
    }

    public static CapacityTable LoadCapacityTable(string dataDir)
    {
        var sizes = LoadPipeSizes(dataDir);
        var doc = Read(dataDir, "capacity-table.json");

        var rows = doc.RootElement.GetProperty("rows").EnumerateArray().Select(e =>
        {
            var caps = e.GetProperty("capacity");
            var dict = sizes.ToDictionary(s => s.Key, s => caps.GetProperty(s.Key).GetDouble());
            return new CapacityRow(e.GetProperty("lengthM").GetDouble(), dict);
        });

        return new CapacityTable(sizes, rows);
    }

    private static JsonDocument Read(string dataDir, string fileName)
    {
        var path = Path.Combine(dataDir, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"فایل داده‌ی مرجع پیدا نشد: {path}", path);
        return JsonDocument.Parse(File.ReadAllText(path));
    }
}
