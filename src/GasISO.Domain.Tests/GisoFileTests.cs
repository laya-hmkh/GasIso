using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// تست‌های قالب فایل. مهم‌ترینشان رفت‌وبرگشت است: هرچه ذخیره شد باید
/// دقیقاً همان بازگردد، وگرنه کاربر بی‌صدا کارش را از دست می‌دهد.
/// </summary>
public class GisoFileTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-test-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    private static GisoDocument BuildDocument()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        {
            Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin
        });
        var meter = net.AddNode(new Node
        {
            Kind = NodeKind.Meter, Tag = "M",
            Position = Point3.Origin.Translate(IsoDirection.XPlus, 300)
        });
        net.AddPipe(inlet, meter);

        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Tag = "GC", Consumer = TestData.Consumer("GC"),
            Position = meter.Position.Translate(IsoDirection.ZPlus, 250)
        });
        var branch = net.AddPipe(meter, stove);
        branch.OverrideSize = TestData.Table.Sizes.First(s => s.Key == "1\"");

        return new GisoDocument
        {
            Network = net,
            Metadata = new ProjectMetadata
            {
                FloorCount = 4,
                UnitCount = 8,
                OwnerName = "علی رضایی",
                OwnerAddress = "بلوار سجاد، پلاک ۱۲",
                HeatedAreaM2 = 180.5,
                TotalAreaM2 = 240,
                DrawingNumber = "۳۱۰۱۲",
                Installation = InstallationType.Concealed,
                ApprovalDate = "۱۴۰۵/۰۶/۰۲",
                ApproverName = "مهندس احمدی",
                InspectorName = "مهندس کریمی",
                ApproverStamp = EmbeddedImage.FromBytes([1, 2, 3], "approve.png"),
                InspectorStamp = EmbeddedImage.FromBytes([4, 5, 6], "inspect.png"),
                Fittings = new FittingCounts
                {
                    Elbow = new JointCount { Welded = 12, Threaded = 4 },
                    Tee = new JointCount { Welded = 3 },
                    Valve = new JointCount { Threaded = 2 }
                }
            },
            View = new ViewState { Scale = 0.75, PanX = 120, PanY = -60 }
        };
    }

    [Fact]
    public void RoundTrip_PreservesNetworkTopology()
    {
        var original = BuildDocument();
        GisoFile.Save(_path, original);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.Equal(original.Network.Nodes.Count, loaded.Network.Nodes.Count);
        Assert.Equal(original.Network.Pipes.Count, loaded.Network.Pipes.Count);

        // هویت گره‌ها باید حفظ شود تا لوله‌ها به همان گره‌ها وصل بمانند.
        foreach (var node in original.Network.Nodes)
        {
            var match = loaded.Network.Nodes.Single(n => n.Id == node.Id);
            Assert.Equal(node.Kind, match.Kind);
            Assert.Equal(node.Tag, match.Tag);
            Assert.Equal(node.Position.X, match.Position.X, 6);
            Assert.Equal(node.Position.Y, match.Position.Y, 6);
            Assert.Equal(node.Position.Z, match.Position.Z, 6);
        }

        foreach (var pipe in original.Network.Pipes)
        {
            var match = loaded.Network.Pipes.Single(p => p.Id == pipe.Id);
            Assert.Equal(pipe.From.Id, match.From.Id);
            Assert.Equal(pipe.To.Id, match.To.Id);
            Assert.Equal(pipe.LengthCm, match.LengthCm, 6);
        }
    }

    [Fact]
    public void RoundTrip_PreservesConsumersAndOverrideSize()
    {
        var original = BuildDocument();
        GisoFile.Save(_path, original);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        var consumer = loaded.Network.Nodes.Single(n => n.Kind == NodeKind.Consumer);
        Assert.NotNull(consumer.Consumer);
        Assert.Equal("GC", consumer.Consumer!.Code);
        Assert.Equal(0.7, consumer.Consumer.Demand, 6);

        var overridden = loaded.Network.Pipes.Single(p => p.OverrideSize is not null);
        Assert.Equal("1\"", overridden.OverrideSize!.Key);
    }

    [Fact]
    public void RoundTrip_PreservesMetadataAndView()
    {
        var original = BuildDocument();
        GisoFile.Save(_path, original);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.Equal(4, loaded.Metadata.FloorCount);
        Assert.Equal(8, loaded.Metadata.UnitCount);
        Assert.Equal("علی رضایی", loaded.Metadata.OwnerName);
        Assert.Equal(180.5, loaded.Metadata.HeatedAreaM2);
        Assert.Equal(InstallationType.Concealed, loaded.Metadata.Installation);

        // فیلد ۹ — جدول اتصالات باید کامل برگردد.
        Assert.Equal(12, loaded.Metadata.Fittings.Elbow.Welded);
        Assert.Equal(4, loaded.Metadata.Fittings.Elbow.Threaded);
        Assert.Equal(16, loaded.Metadata.Fittings.Elbow.Total);
        Assert.Equal(3, loaded.Metadata.Fittings.Tee.Welded);
        Assert.Equal(2, loaded.Metadata.Fittings.Valve.Threaded);
        Assert.Equal(0, loaded.Metadata.Fittings.Coupling.Total);

        // فیلدهای ۲۳ تا ۲۶ — تأیید و بازرسی
        Assert.Equal("۱۴۰۵/۰۶/۰۲", loaded.Metadata.ApprovalDate);
        Assert.Equal("مهندس احمدی", loaded.Metadata.ApproverName);
        Assert.Equal("مهندس کریمی", loaded.Metadata.InspectorName);
        Assert.Equal([1, 2, 3], loaded.Metadata.ApproverStamp.Data);
        Assert.Equal([4, 5, 6], loaded.Metadata.InspectorStamp.Data);
        Assert.Equal(0.75, loaded.View.Scale, 6);
        Assert.Equal(120, loaded.View.PanX, 6);
    }

    [Fact]
    public void LoadedNetwork_SizesIdenticallyToOriginal()
    {
        var original = BuildDocument();
        var before = TestData.Engine.SizeNetwork(original.Network);

        GisoFile.Save(_path, original);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);
        var after = TestData.Engine.SizeNetwork(loaded.Network);

        Assert.Equal(before.LongestRunM, after.LongestRunM, 6);
        Assert.Equal(before.TableRowM, after.TableRowM, 6);

        foreach (var pipe in original.Network.Pipes)
        {
            var match = loaded.Network.Pipes.Single(p => p.Id == pipe.Id);
            Assert.Equal(pipe.EffectiveSize?.Key, match.EffectiveSize?.Key);
            Assert.Equal(pipe.CumulativeDemand, match.CumulativeDemand, 6);
        }
    }

    [Fact]
    public void EnumsArePersistedByName_NotOrdinal()
    {
        GisoFile.Save(_path, BuildDocument());
        var json = File.ReadAllText(_path);

        // اگر عدد ذخیره شود، جابه‌جا شدن ترتیب اعضای enum فایل‌های قدیمی را خراب می‌کند.
        Assert.Contains("\"ServiceInlet\"", json);
        Assert.Contains("\"Concealed\"", json);
    }

    [Fact]
    public void PersianText_IsStoredReadable_NotEscaped()
    {
        GisoFile.Save(_path, BuildDocument());
        Assert.Contains("علی رضایی", File.ReadAllText(_path));
    }

    [Fact]
    public void CorruptFile_ThrowsFriendlyError()
    {
        File.WriteAllText(_path, "{ this is not valid json");
        var ex = Assert.Throws<GisoFileException>(
            () => GisoFile.Load(_path, TestData.Table.Sizes));
        Assert.Contains("معتبر نیست", ex.Message);
    }

    [Fact]
    public void FutureFormatVersion_IsRejectedWithUpgradeHint()
    {
        File.WriteAllText(_path, """{"formatVersion": 999, "nodes": [], "pipes": []}""");
        var ex = Assert.Throws<GisoFileException>(
            () => GisoFile.Load(_path, TestData.Table.Sizes));
        Assert.Contains("به‌روزرسانی", ex.Message);
    }

    [Fact]
    public void DanglingPipeReference_IsRejected()
    {
        File.WriteAllText(_path, """
        {
          "formatVersion": 1,
          "nodes": [],
          "pipes": [{
            "id": "11111111-1111-1111-1111-111111111111",
            "fromId": "22222222-2222-2222-2222-222222222222",
            "toId": "33333333-3333-3333-3333-333333333333"
          }]
        }
        """);
        var ex = Assert.Throws<GisoFileException>(
            () => GisoFile.Load(_path, TestData.Table.Sizes));
        Assert.Contains("ناسازگار", ex.Message);
    }

    [Fact]
    public void Save_DoesNotLeaveTempFileBehind()
    {
        GisoFile.Save(_path, BuildDocument());
        Assert.False(File.Exists(_path + ".tmp"));
    }
}
