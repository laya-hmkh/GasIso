using GasISO.Domain.Model;

namespace GasISO.Domain.Sizing;

/// <summary>یک ردیف جدول ظرفیت: طول معادل و ظرفیت هر سایز در آن طول.</summary>
public sealed record CapacityRow(double LengthM, IReadOnlyDictionary<string, double> Capacity);

/// <summary>
/// جدول ظرفیت لوله بر پایه‌ی مبحث ۱۷ (استخراج‌شده از rule.xlsx).
/// ردیف‌ها بر حسب طول صعودی و ستون‌ها بر حسب سایز صعودی مرتب‌اند.
/// </summary>
public sealed class CapacityTable
{
    private readonly IReadOnlyList<CapacityRow> _rows;

    public IReadOnlyList<PipeSize> Sizes { get; }

    /// <summary>همه‌ی ردیف‌ها — برای چاپ خود جدول روی برگه.</summary>
    public IReadOnlyList<CapacityRow> Rows => _rows;

    public CapacityTable(IReadOnlyList<PipeSize> sizes, IEnumerable<CapacityRow> rows)
    {
        Sizes = sizes.OrderBy(s => s.Order).ToList();
        _rows = rows.OrderBy(r => r.LengthM).ToList();
        if (_rows.Count == 0) throw new ArgumentException("جدول ظرفیت خالی است.", nameof(rows));
    }

    public double MaxLengthM => _rows[^1].LengthM;

    /// <summary>اولین ردیفی که طولش بزرگ‌تر یا مساوی <paramref name="lengthM"/> باشد.</summary>
    public CapacityRow SelectRow(double lengthM)
    {
        foreach (var row in _rows)
            if (row.LengthM >= lengthM) return row;

        throw new SizingException(
            $"طول {lengthM:0.##} متر از بیشترین مقدار جدول ({MaxLengthM:0} متر) بیشتر است.");
    }
}

/// <summary>خطای دامنه‌ای موتور سایزبندی — پیام آن مستقیماً به کاربر نمایش داده می‌شود.</summary>
public sealed class SizingException(string message) : Exception(message);
