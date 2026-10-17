namespace GasISO.Domain.Geometry;

/// <summary>شش جهت مجاز روی شبکه‌ی ایزومتریک.</summary>
public enum IsoDirection
{
    /// <summary>محور X مثبت — روی صفحه ۳۰ درجه بالا-راست</summary>
    XPlus,
    /// <summary>محور X منفی — روی صفحه ۳۰ درجه پایین-چپ</summary>
    XMinus,
    /// <summary>محور Y مثبت — روی صفحه ۳۰ درجه بالا-چپ</summary>
    YPlus,
    /// <summary>محور Y منفی — روی صفحه ۳۰ درجه پایین-راست</summary>
    YMinus,
    /// <summary>قائم رو به بالا</summary>
    ZPlus,
    /// <summary>قائم رو به پایین</summary>
    ZMinus
}

public static class IsoDirectionExtensions
{
    public static (double X, double Y, double Z) UnitVector(this IsoDirection d) => d switch
    {
        IsoDirection.XPlus  => (1, 0, 0),
        IsoDirection.XMinus => (-1, 0, 0),
        IsoDirection.YPlus  => (0, 1, 0),
        IsoDirection.YMinus => (0, -1, 0),
        IsoDirection.ZPlus  => (0, 0, 1),
        IsoDirection.ZMinus => (0, 0, -1),
        _ => throw new ArgumentOutOfRangeException(nameof(d))
    };

    public static IsoDirection Opposite(this IsoDirection d) => d switch
    {
        IsoDirection.XPlus  => IsoDirection.XMinus,
        IsoDirection.XMinus => IsoDirection.XPlus,
        IsoDirection.YPlus  => IsoDirection.YMinus,
        IsoDirection.YMinus => IsoDirection.YPlus,
        IsoDirection.ZPlus  => IsoDirection.ZMinus,
        IsoDirection.ZMinus => IsoDirection.ZPlus,
        _ => throw new ArgumentOutOfRangeException(nameof(d))
    };

    public static IReadOnlyList<IsoDirection> All { get; } = Enum.GetValues<IsoDirection>();
}
