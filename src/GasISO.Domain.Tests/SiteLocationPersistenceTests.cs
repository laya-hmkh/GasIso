using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// موقعیت ملک باید داخل خود فایل بماند — نقشه‌ای که برای شرکت گاز فرستاده
/// می‌شود نباید بدون لوکیشن برسد.
/// </summary>
public class SiteLocationPersistenceTests
{
    private static GisoDocument Minimal(SiteLocation location)
    {
        var doc = new GisoDocument();
        var a = doc.Network.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var b = doc.Network.AddNode(new Node { Position = new Point3(0, 200, 0) });
        doc.Network.AddPipe(a, b);
        doc.Metadata.Location = location;
        return doc;
    }

    [Fact]
    public void Location_SurvivesSaveAndLoad()
    {
        var doc = Minimal(SiteLocation.TryParse(
            "https://neshan.org/maps/@35.700100,51.337800,16z")!);

        string path = Path.Combine(Path.GetTempPath(), $"giso-loc-{Guid.NewGuid():N}.giso");
        try
        {
            GisoFile.Save(path, doc);
            var loaded = GisoFile.Load(path, TestData.Table.Sizes);

            Assert.True(loaded.Metadata.Location.HasValue);
            Assert.Equal(35.7001, loaded.Metadata.Location.Latitude!.Value, 4);
            Assert.Equal(51.3378, loaded.Metadata.Location.Longitude!.Value, 4);
            Assert.Contains("neshan.org", loaded.Metadata.Location.SourceUrl);
        }
        finally { File.Delete(path); }
    }

    /// <summary>نقشه‌ی بدون موقعیت باید بی‌خطا باز شود، نه اینکه صفر بخورد.</summary>
    [Fact]
    public void DocumentWithoutLocation_LoadsAsEmpty()
    {
        var doc = Minimal(new SiteLocation());

        string path = Path.Combine(Path.GetTempPath(), $"giso-loc-{Guid.NewGuid():N}.giso");
        try
        {
            GisoFile.Save(path, doc);
            var loaded = GisoFile.Load(path, TestData.Table.Sizes);

            Assert.False(loaded.Metadata.Location.HasValue);
        }
        finally { File.Delete(path); }
    }
}
