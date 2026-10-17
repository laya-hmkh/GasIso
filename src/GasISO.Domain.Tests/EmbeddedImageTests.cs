using System.Text;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// تصاویر داخل فایل نقشه جاسازی می‌شوند تا نقشه هنگام فرستادن برای شرکت گاز
/// یا همکار، ناقص نرسد. این تست‌ها همان را تضمین می‌کنند.
/// </summary>
public class EmbeddedImageTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-img-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    /// <summary>یک PNG کوچک و معتبر برای آزمون.</summary>
    private static byte[] SampleBytes(byte seed) =>
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, seed, 0x00, 0xFF, 0x42];

    private GisoDocument BuildWithImages()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC"),
            Position = Point3.Origin.Translate(IsoDirection.XPlus, 200)
        });
        net.AddPipe(inlet, stove);

        return new GisoDocument
        {
            Network = net,
            Metadata = new ProjectMetadata
            {
                OwnerSignature = EmbeddedImage.FromBytes(SampleBytes(1), "sign.png"),
                SiteSketch = EmbeddedImage.FromBytes(SampleBytes(2), "کروکی.png"),
                PlanImage = EmbeddedImage.FromBytes(SampleBytes(3), "plan.jpg")
            }
        };
    }

    [Fact]
    public void Images_SurviveRoundTrip_ByteForByte()
    {
        GisoFile.Save(_path, BuildWithImages());
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.Equal(SampleBytes(1), loaded.Metadata.OwnerSignature.Data);
        Assert.Equal(SampleBytes(2), loaded.Metadata.SiteSketch.Data);
        Assert.Equal(SampleBytes(3), loaded.Metadata.PlanImage.Data);
    }

    [Fact]
    public void OriginalFileNames_ArePreserved()
    {
        GisoFile.Save(_path, BuildWithImages());
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.Equal("sign.png", loaded.Metadata.OwnerSignature.FileName);
        Assert.Equal("کروکی.png", loaded.Metadata.SiteSketch.FileName);
    }

    [Fact]
    public void Images_AreStoredAsBase64_NotRawBytes()
    {
        GisoFile.Save(_path, BuildWithImages());
        var json = File.ReadAllText(_path);

        // System.Text.Json بایت‌ها را base64 می‌کند؛ فایل باید متنی و سالم بماند.
        Assert.Contains(Convert.ToBase64String(SampleBytes(1)), json);
    }

    [Fact]
    public void DrawingWithoutImages_LoadsWithEmptySlots()
    {
        var doc = BuildWithImages();
        doc.Metadata.OwnerSignature = new EmbeddedImage();
        doc.Metadata.SiteSketch = new EmbeddedImage();
        doc.Metadata.PlanImage = new EmbeddedImage();

        GisoFile.Save(_path, doc);
        var loaded = GisoFile.Load(_path, TestData.Table.Sizes);

        Assert.True(loaded.Metadata.OwnerSignature.IsEmpty);
        Assert.True(loaded.Metadata.SiteSketch.IsEmpty);
        Assert.True(loaded.Metadata.PlanImage.IsEmpty);
    }

    [Fact]
    public void ContractorStamp_RoundTripsThroughItsOwnFile()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gasiso-c-{Guid.NewGuid():N}.json");
        try
        {
            new ContractorInfo
            {
                CompanyName = "شرکت گازرسان شرق",
                Stamp = EmbeddedImage.FromBytes(SampleBytes(9), "stamp.png")
            }.Save(file);

            var loaded = ContractorInfo.Load(file);

            Assert.Equal("شرکت گازرسان شرق", loaded.CompanyName);
            Assert.Equal(SampleBytes(9), loaded.Stamp.Data);
            Assert.Equal("stamp.png", loaded.Stamp.FileName);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void MissingContractorFile_YieldsEmptyStamp_NotCrash()
    {
        var loaded = ContractorInfo.Load(
            Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.json"));

        Assert.True(loaded.Stamp.IsEmpty);
        Assert.Null(loaded.CompanyName);
    }

    [Fact]
    public void CorruptContractorFile_DoesNotBlockStartup()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gasiso-bad-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, "{ broken", Encoding.UTF8);
            var loaded = ContractorInfo.Load(file);
            Assert.True(loaded.Stamp.IsEmpty);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
