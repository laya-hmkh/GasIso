using GasISO.Domain.Model;
using GasISO.Domain.Sizing;

namespace GasISO.Domain.Tests;

/// <summary>دسترسی مشترک به داده‌های مرجع پوشه‌ی <c>data/</c>.</summary>
public static class TestData
{
    public static string DataDir { get; } = ResolveDataDir();

    public static CapacityTable Table { get; } = SizingDataLoader.LoadCapacityTable(DataDir);

    public static IReadOnlyList<ConsumerType> Consumers { get; } =
        SizingDataLoader.LoadConsumers(DataDir);

    public static SizingEngine Engine { get; } = new(Table);

    public static ConsumerType Consumer(string code) =>
        Consumers.FirstOrDefault(c => c.Code == code)
        ?? throw new InvalidOperationException($"مصرف‌کننده با کد {code} در داده‌ها نیست.");

    public static double Demand(string code, int count = 1) => Consumer(code).Demand * count;

    /// <summary>از پوشه‌ی خروجی تست به سمت بالا می‌گردد تا <c>data/</c> را پیدا کند.</summary>
    private static string ResolveDataDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "data");
            if (File.Exists(Path.Combine(candidate, "capacity-table.json"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("پوشه‌ی data پیدا نشد.");
    }
}
