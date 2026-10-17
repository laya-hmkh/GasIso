namespace GasISO.Domain.Model;

/// <summary>سایز اسمی لوله به اینچ، همراه کد رنگ استاندارد نقشه.</summary>
public sealed record PipeSize(string Key, double Inch, int Order, string ColorHex)
{
    public override string ToString() => Key;
}
