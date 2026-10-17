namespace GasISO.Domain.Model;

/// <summary>نوع مصرف‌کننده‌ی گازسوز و ظرفیت استاندارد آن (مترمکعب بر ساعت).</summary>
public sealed record ConsumerType(string Code, string NameFa, double Demand)
{
    public override string ToString() => $"{Code} ({Demand} m³/h)";
}
