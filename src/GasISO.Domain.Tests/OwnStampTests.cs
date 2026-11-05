using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// «مهرهای من» و قفل‌های تازه‌ی سند (موقعیت، مهر اتحادیه روی سند) — ماندگاری روی دیسک.
/// </summary>
public class OwnStampTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"gasiso-own-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static EmbeddedImage Image(byte seed) => EmbeddedImage.FromBytes([seed, 1, 2, 3], $"s{seed}.png");

    [Fact]
    public void Book_SurvivesSaveAndLoad()
    {
        var path = Path.Combine(_folder, "my-stamps.json");
        new OwnStampBook
        {
            Stamps =
            [
                new OwnStamp { Kind = StampKind.Inspector, Image = Image(1), InspectorName = "رضا احمدی", InspectorCode = "۴۴" },
                new OwnStamp { Kind = StampKind.Union, Label = "اتحادیه‌ی تهران", Image = Image(2) }
            ]
        }.Save(path);

        var loaded = OwnStampBook.Load(path);
        Assert.Equal(2, loaded.Stamps.Count);
        var inspector = Assert.Single(loaded.Of(StampKind.Inspector));
        Assert.Equal("رضا احمدی", inspector.InspectorName);
        Assert.Equal(StampHash.Of(Image(1)), StampHash.Of(inspector.Image));
        Assert.Equal("اتحادیه — اتحادیه‌ی تهران", Assert.Single(loaded.Of(StampKind.Union)).Display);
    }

    [Fact]
    public void MissingOrBrokenFile_LoadsEmpty()
    {
        Assert.Empty(OwnStampBook.Load(Path.Combine(_folder, "none.json")).Stamps);

        Directory.CreateDirectory(_folder);
        var broken = Path.Combine(_folder, "broken.json");
        File.WriteAllText(broken, "{ not json");
        Assert.Empty(OwnStampBook.Load(broken).Stamps);
    }

    [Fact]
    public void StampWithoutImage_IsNotOffered() =>
        Assert.Empty(new OwnStampBook { Stamps = [new OwnStamp { Kind = StampKind.Union }] }.Of(StampKind.Union));

    /// <summary>قفل موقعیت و مهر اتحادیه‌ی روی سند باید در فایل نقشه بمانند.</summary>
    [Fact]
    public void LocationLockAndUnionStamp_SurviveTheDrawingFile()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "d.giso");
        GisoFile.Save(path, new GisoDocument
        {
            Metadata = new ProjectMetadata { LocationLocked = true, UnionStamp = Image(7) }
        });

        var meta = GisoFile.Load(path, TestData.Table.Sizes).Metadata;
        Assert.True(meta.LocationLocked);
        Assert.Equal(StampHash.Of(Image(7)), StampHash.Of(meta.UnionStamp));
    }
}
