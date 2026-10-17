using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// خواندن فایل نقشه نباید بی‌صدا داده دور بیندازد یا فایل بی‌ربط را باز کند.
/// </summary>
/// <remarks>
/// سه اشکالی که این تست‌ها قفلشان می‌کنند، در آزمون فشار پیش از تحویل پیدا شدند.
/// هرکدام روی سندی که قرار است سال‌ها بعد همان اعداد را بازتولید کند، آرام و
/// بی‌سروصدا خراب می‌کرد.
/// </remarks>
public class FileIntegrityTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-integrity-{Guid.NewGuid():N}");

    public FileIntegrityTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    private string Write(string json)
    {
        var path = Path.Combine(_dir, $"{Guid.NewGuid():N}.giso");
        File.WriteAllText(path, json);
        return path;
    }

    // ==================== JSON بی‌ربط ====================

    /// <summary>
    /// پیش‌تر یک JSON معتبر ولی بی‌ربط، نقشه‌ی خالی برمی‌گرداند و کاربر فکر
    /// می‌کرد محتوای فایلش پریده است.
    /// </summary>
    [Theory]
    [InlineData("{\"hello\":\"world\"}")]
    [InlineData("{}")]
    [InlineData("{\"nodes\":[],\"pipes\":[]}")]
    public void ValidJsonWithoutFormatVersion_IsRejected(string json)
    {
        var ex = Assert.Throws<GisoFileException>(
            () => GisoFile.Load(Write(json), TestData.Table.Sizes));

        Assert.Contains("GasISO", ex.Message);
    }

    /// <summary>فایل سالمِ نسخه‌ی ۱ باید همچنان باز شود.</summary>
    [Fact]
    public void GenuineFile_StillOpens()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
        var path = Path.Combine(_dir, "genuine.giso");

        GisoFile.Save(path, new GisoDocument { Network = net });
        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Single(back.Network.Nodes);
        Assert.Empty(back.Warnings);
    }

    // ==================== شناسه‌ی تکراری ====================

    /// <summary>
    /// دو گره با یک شناسه، لوله‌ها را به گره‌ی اشتباه وصل می‌کند — نقشه بی‌صدا
    /// کج می‌شود.
    /// </summary>
    [Fact]
    public void DuplicateNodeId_IsRejected()
    {
        const string id = "44444444-4444-4444-4444-444444444444";
        string json = "{\"formatVersion\":1,\"nodes\":[" +
                      $"{{\"id\":\"{id}\",\"x\":0,\"y\":0,\"z\":0,\"kind\":\"ServiceInlet\"}}," +
                      $"{{\"id\":\"{id}\",\"x\":100,\"y\":0,\"z\":0,\"kind\":\"Meter\"}}]," +
                      "\"pipes\":[]}";

        var ex = Assert.Throws<GisoFileException>(
            () => GisoFile.Load(Write(json), TestData.Table.Sizes));

        Assert.Contains("شناسه‌ی یکسان", ex.Message);
    }

    // ==================== سایز دستی ناشناخته ====================

    /// <summary>
    /// سایز دستی، تصمیم آگاهانه‌ی مهندس است. اگر کلیدش شناخته نشود نقشه باز
    /// می‌شود ولی <b>کاربر باید بفهمد</b> چه چیزی از دست رفت.
    /// </summary>
    [Fact]
    public void UnknownOverrideSize_OpensWithAWarning()
    {
        var net = new GasNetwork();
        var a = net.AddNode(new Node { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
        var b = net.AddNode(new Node { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var pipe = net.AddPipe(a, b);
        pipe.OverrideSize = new PipeSize("6\"", 6.0, 99, "#123456");

        var path = Path.Combine(_dir, "unknown-size.giso");
        GisoFile.Save(path, new GisoDocument { Network = net });

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        // نقشه باز می‌شود — گروگان گرفتن کار کاربر درست نیست …
        Assert.Equal(2, back.Network.Nodes.Count);
        Assert.Null(back.Network.Pipes[0].OverrideSize);

        // … ولی بی‌صدا هم نمی‌گذرد.
        var warning = Assert.Single(back.Warnings);
        Assert.Contains("6\"", warning);
    }

    /// <summary>سایز دستیِ شناخته‌شده نباید اخطار بدهد.</summary>
    [Fact]
    public void KnownOverrideSize_LoadsWithoutWarning()
    {
        var net = new GasNetwork();
        var a = net.AddNode(new Node { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
        var b = net.AddNode(new Node { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
        var pipe = net.AddPipe(a, b);
        pipe.OverrideSize = TestData.Table.Sizes.First(s => s.Key == "2\"");

        var path = Path.Combine(_dir, "known-size.giso");
        GisoFile.Save(path, new GisoDocument { Network = net });

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Equal("2\"", back.Network.Pipes[0].OverrideSize?.Key);
        Assert.Empty(back.Warnings);
    }

    // ==================== چند علمک ====================

    /// <summary>
    /// دو علمک یعنی دو ریشه؛ شاخه‌ی دومی جدا افتاده می‌ماند. اخطار کلیِ
    /// «گره جدا افتاده» علت را نمی‌گفت و کاربر دنبال گره‌ی سرگردانی می‌گشت که
    /// وجود نداشت.
    /// </summary>
    [Fact]
    public void MultipleServiceInlets_AreCounted()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
        net.AddNode(new Node { Position = new Point3(500, 0, 0), Kind = NodeKind.ServiceInlet });
        net.AddNode(new Node { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });

        Assert.Equal(2, net.ServiceInletCount);
    }

    [Fact]
    public void SingleServiceInlet_CountsAsOne()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
        net.AddNode(new Node { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });

        Assert.Equal(1, net.ServiceInletCount);
    }
}
