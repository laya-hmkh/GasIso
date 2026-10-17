using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// ذخیره‌ی خودکار و بازیابی پس از کرش.
/// قرارداد اصلی: وجود فایل بازیابی یعنی جلسه‌ی قبل سالم بسته نشده است.
/// </summary>
public class RecoveryStoreTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), $"gasiso-rec-{Guid.NewGuid():N}");

    private RecoveryStore Store => new(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static GisoDocument BuildDocument()
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 300) });
        net.AddPipe(inlet, meter);

        var stove = net.AddNode(new Node
        {
            Kind = NodeKind.Consumer, Consumer = TestData.Consumer("GC"),
            Position = meter.Position.Translate(IsoDirection.ZPlus, 250)
        });
        net.AddPipe(meter, stove);

        return new GisoDocument
        {
            Network = net,
            Metadata = new ProjectMetadata { OwnerName = "علی رضایی" }
        };
    }

    [Fact]
    public void FreshInstall_HasNothingToRecover() =>
        Assert.False(Store.TryPeek(out _));

    [Fact]
    public void AfterAutoSave_RecoveryIsAvailable()
    {
        var store = Store;
        Assert.True(store.TrySave(BuildDocument(), @"C:\drawings\plan.giso"));

        Assert.True(store.TryPeek(out var info));
        Assert.Equal(@"C:\drawings\plan.giso", info.OriginalPath);
        Assert.Equal("plan.giso", info.DisplayName);
    }

    [Fact]
    public void UnsavedDrawing_RecoversWithoutAPath()
    {
        var store = Store;
        store.TrySave(BuildDocument(), originalPath: null);

        Assert.True(store.TryPeek(out var info));
        Assert.Null(info.OriginalPath);
        Assert.Equal("نقشه‌ی بی‌نام", info.DisplayName);
    }

    [Fact]
    public void RecoveredDocument_MatchesWhatWasAutoSaved()
    {
        var store = Store;
        var original = BuildDocument();
        store.TrySave(original, null);

        var loaded = store.Load(TestData.Table.Sizes);

        Assert.Equal(original.Network.Nodes.Count, loaded.Network.Nodes.Count);
        Assert.Equal(original.Network.Pipes.Count, loaded.Network.Pipes.Count);
        Assert.Equal("علی رضایی", loaded.Metadata.OwnerName);

        // مهم‌تر از همه: نقشه‌ی بازیابی‌شده باید همان سایزها را بدهد.
        var before = TestData.Engine.SizeNetwork(original.Network);
        var after = TestData.Engine.SizeNetwork(loaded.Network);
        Assert.Equal(before.LongestRunM, after.LongestRunM, 6);
        Assert.Equal(before.ServiceLinePipeCount, after.ServiceLinePipeCount);
    }

    [Fact]
    public void Clear_RemovesEverything_SoNextStartupIsQuiet()
    {
        var store = Store;
        store.TrySave(BuildDocument(), null);
        Assert.True(store.TryPeek(out _));

        store.Clear();

        Assert.False(store.TryPeek(out _));
        Assert.False(File.Exists(store.DocumentPath));
        Assert.False(File.Exists(store.MetaPath));
    }

    [Fact]
    public void Clear_OnEmptyStore_DoesNotThrow()
    {
        Store.Clear();
        Assert.False(Store.TryPeek(out _));
    }

    [Fact]
    public void MissingMetaFile_StillOffersRecovery()
    {
        var store = Store;
        store.TrySave(BuildDocument(), @"C:\drawings\plan.giso");
        File.Delete(store.MetaPath);

        // خودِ نقشه مهم‌تر از اطلاعات جانبی است؛ نبود meta نباید بازیابی را لغو کند.
        Assert.True(store.TryPeek(out var info));
        Assert.Null(info.OriginalPath);
        Assert.True(info.SavedAtUtc > DateTime.MinValue);
    }

    [Fact]
    public void CorruptMetaFile_StillOffersRecovery()
    {
        var store = Store;
        store.TrySave(BuildDocument(), null);
        File.WriteAllText(store.MetaPath, "{ not json");

        Assert.True(store.TryPeek(out _));
    }

    [Fact]
    public void RepeatedAutoSave_OverwritesInPlace()
    {
        var store = Store;
        store.TrySave(BuildDocument(), null);

        var second = BuildDocument();
        second.Metadata.OwnerName = "زهرا محمدی";
        store.TrySave(second, null);

        Assert.Equal("زهرا محمدی", store.Load(TestData.Table.Sizes).Metadata.OwnerName);
        Assert.Single(Directory.GetFiles(_dir, "*.giso"));
    }

    [Fact]
    public void AutoSaveCreatesItsDirectory_WhenMissing()
    {
        Assert.False(Directory.Exists(_dir));
        Assert.True(Store.TrySave(BuildDocument(), null));
        Assert.True(Directory.Exists(_dir));
    }

    [Fact]
    public void AutoSave_LeavesNoTempFileBehind()
    {
        var store = Store;
        store.TrySave(BuildDocument(), null);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }
}
