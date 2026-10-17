using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// جابه‌جایی برچسب باید در فایل بماند — نقشه‌ی تأییدشده باید سال‌ها بعد دقیقاً
/// همان‌طور که کاربر چیده بود باز شود. فایل‌های پیش از این قابلیت هم باید
/// بدون تغییر رفتار باز شوند.
/// </summary>
public class TagOffsetTests
{
    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), $"giso-tag-{Guid.NewGuid():N}.giso");

    [Fact]
    public void TagOffset_SurvivesSaveAndLoad()
    {
        var doc = new GisoDocument();
        var node = doc.Network.AddNode(new Node
        {
            Position = Point3.Origin,
            Kind = NodeKind.ServiceInlet,
            Tag = "R",
            TagOffsetX = 24,
            TagOffsetY = -13.5
        });
        doc.Network.AddPipe(node, doc.Network.AddNode(new Node
        { Position = new Point3(0, 100, 0) }));

        string path = TempPath();
        try
        {
            GisoFile.Save(path, doc);
            var loaded = GisoFile.Load(path, TestData.Table.Sizes);

            var back = loaded.Network.Nodes.Single(n => n.Tag == "R");
            Assert.Equal(24, back.TagOffsetX);
            Assert.Equal(-13.5, back.TagOffsetY);
        }
        finally { File.Delete(path); }
    }

    /// <summary>فایل نسخه‌ی اول کلید آفست را ندارد؛ باید صفر بخورد نه خطا.</summary>
    [Fact]
    public void FileWithoutTagOffset_LoadsWithZeroOffset()
    {
        string path = TempPath();
        var id = Guid.NewGuid();
        File.WriteAllText(path, $$"""
        {
          "formatVersion": 1,
          "savedAtUtc": "2026-01-01T00:00:00Z",
          "nodes": [
            { "id": "{{id}}", "x": 0, "y": 0, "z": 0, "kind": "ServiceInlet", "tag": "R" }
          ],
          "pipes": [],
          "planElements": [],
          "planLabels": []
        }
        """);
        try
        {
            var loaded = GisoFile.Load(path, TestData.Table.Sizes);
            var node = loaded.Network.Nodes.Single();

            Assert.Equal(0, node.TagOffsetX);
            Assert.Equal(0, node.TagOffsetY);
        }
        finally { File.Delete(path); }
    }
}
