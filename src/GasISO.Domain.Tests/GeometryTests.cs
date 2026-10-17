using GasISO.Domain.Geometry;
using Xunit;

namespace GasISO.Domain.Tests;

public class GeometryTests
{
    [Theory]
    [InlineData(IsoDirection.XPlus, 30)]
    [InlineData(IsoDirection.YPlus, 150)]
    [InlineData(IsoDirection.XMinus, 210)]
    [InlineData(IsoDirection.YMinus, 330)]
    [InlineData(IsoDirection.ZPlus, 90)]
    [InlineData(IsoDirection.ZMinus, 270)]
    public void EachAxis_ProjectsToExpectedScreenAngle(IsoDirection dir, double expectedDeg) =>
        Assert.Equal(expectedDeg, IsoProjection.ScreenAngleDegrees(dir), 6);

    [Fact]
    public void Unproject_IsInverseOfProject()
    {
        var p = new Point3(120, -45, 0);
        var (sx, sy) = IsoProjection.Project(p);
        var back = IsoProjection.Unproject(sx, sy);

        Assert.Equal(p.X, back.X, 6);
        Assert.Equal(p.Y, back.Y, 6);
    }

    [Fact]
    public void Translate_PreservesTrueLength()
    {
        // طول واقعی باید مستقل از جهت باشد — مبنای اعداد روی نقشه.
        foreach (var dir in IsoDirectionExtensions.All)
        {
            var moved = Point3.Origin.Translate(dir, 350);
            Assert.Equal(350, Point3.Origin.DistanceTo(moved), 6);
        }
    }

    [Theory]
    [InlineData(100, -58, IsoDirection.XPlus)]    // بالا-راست
    [InlineData(-100, -58, IsoDirection.YPlus)]   // بالا-چپ
    [InlineData(0, -100, IsoDirection.ZPlus)]     // قائم بالا
    [InlineData(0, 100, IsoDirection.ZMinus)]     // قائم پایین
    public void Snap_PicksNearestIsoDirection(double dx, double dy, IsoDirection expected) =>
        Assert.Equal(expected, IsoProjection.SnapToNearestDirection(dx, dy));
}
