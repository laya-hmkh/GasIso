using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// نگهبان اعداد نامتناهی: <c>NaN</c> و <c>Infinity</c> نباید به فایل برسند و
/// اگر رسیدند نباید برنامه را بکشند.
/// </summary>
/// <remarks>
/// <b>چه شد که این تست‌ها نوشته شدند:</b> کادر «طول» در پنل ترسیم دقیق متن
/// <c>NaN</c> را می‌پذیرفت، چون از دات‌نت ۳ به بعد <c>double.TryParse</c> این نام
/// را می‌شناسد. نگهبان بعدی شرط <c>length &lt;= 0</c> بود و هر مقایسه‌ای با NaN
/// نادرست است، پس گره‌ای با مختصات NaN ساخته می‌شد. دو دقیقه بعد تایمر
/// ذخیره‌ی خودکار شلیک می‌کرد، <c>System.Text.Json</c> استثنا می‌داد، و چون
/// <c>GisoFile.Save</c> فقط خطاهای ورودی/خروجی را می‌گرفت، دیالوگ کرش بالا
/// می‌آمد — هر دو دقیقه یک بار. بدتر از آن،
/// <c>CrashHandler.TryEmergencySave</c> همان مسیر را صدا می‌زد و دقیقاً به همان
/// دلیل می‌شکست: شبکه‌ی ایمنی درست وقتی لازم بود کار نمی‌کرد.
/// <para>
/// دفاع در چهار لایه ساخته شد و هر لایه تست خودش را دارد. نگهبان‌های لایه‌ی
/// ورودی (<c>ParseLength</c> و <c>ParseDouble</c>) در پروژه‌ی WPF و private‌اند
/// و از اینجا دیده نمی‌شوند؛ آن دو با اجرای واقعی برنامه سنجیده شدند.
/// </para>
/// </remarks>
public class NonFiniteNumberTests
{
    private static readonly double[] NotFinite =
        [double.NaN, double.PositiveInfinity, double.NegativeInfinity];

    /// <summary>
    /// خودِ رفتار دات‌نت که سرچشمه‌ی ماجراست — اگر روزی عوض شد، بدانیم.
    /// </summary>
    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("1E400")]
    public void DotNet_ParsesNonFiniteText_WhichIsWhyGuardsAreNeeded(string text)
    {
        bool parsed = double.TryParse(text,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value);

        Assert.True(parsed);
        Assert.False(double.IsFinite(value));

        // و دلیل اینکه شرط `<= 0` کافی نبود:
        if (double.IsNaN(value)) Assert.False(value <= 0);
    }

    /// <summary>ذخیره‌ی مختصات نامتناهی باید خطای قابل نمایش بدهد، نه کرش.</summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Save_WithNonFiniteCoordinate_ThrowsGisoFileException(double bad)
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = new Point3(bad, 0, 0), Kind = NodeKind.ServiceInlet });

        string path = Path.Combine(Path.GetTempPath(), $"giso-nonfinite-{Guid.NewGuid():N}.giso");
        try
        {
            var ex = Assert.Throws<GisoFileException>(
                () => GisoFile.Save(path, new GisoDocument { Network = net }));

            // پیام باید به کاربر بگوید کجا را نگاه کند، نه فقط متن استثنای دات‌نت.
            Assert.Contains("نامعتبر", ex.Message);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
        }
    }

    /// <summary>عدد نامتناهی در مشخصات پروژه هم همان‌طور مهار می‌شود.</summary>
    [Fact]
    public void Save_WithNonFiniteAreaInMetadata_ThrowsGisoFileException()
    {
        var meta = new ProjectMetadata { HeatedAreaM2 = double.NaN };
        string path = Path.Combine(Path.GetTempPath(), $"giso-nonfinite-{Guid.NewGuid():N}.giso");
        try
        {
            Assert.Throws<GisoFileException>(
                () => GisoFile.Save(path, new GisoDocument { Metadata = meta }));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
        }
    }

    /// <summary>پس از شکست ذخیره، فایل موقت نباید کنار نقشه‌ی کاربر بماند.</summary>
    [Fact]
    public void Save_WhenItFails_LeavesNoTempFile()
    {
        var net = new GasNetwork();
        net.AddNode(new Node { Position = new Point3(double.NaN, 0, 0) });

        string path = Path.Combine(Path.GetTempPath(), $"giso-temp-{Guid.NewGuid():N}.giso");
        try
        {
            Assert.Throws<GisoFileException>(
                () => GisoFile.Save(path, new GisoDocument { Network = net }));

            Assert.False(File.Exists(path + ".tmp"),
                "فایل .tmp پس از شکست ذخیره باقی مانده است.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
        }
    }

    /// <summary>
    /// مهم‌ترین تست این فایل: ذخیره‌ی خودکار در هیچ حالتی نباید استثنا بدهد.
    /// </summary>
    /// <remarks>
    /// این متد هم از تایمر ذخیره‌ی خودکار صدا زده می‌شود و هم از
    /// <c>CrashHandler.TryEmergencySave</c>. اگر استثنا بدهد، برنامه در چرخه‌ی
    /// کرش می‌افتد و ذخیره‌ی اضطراری هم بی‌اثر می‌شود.
    /// </remarks>
    [Fact]
    public void AutoSave_WithUnsaveableDocument_ReturnsFalseAndNeverThrows()
    {
        var net = new GasNetwork();
        net.AddNode(new Node
        { Position = new Point3(double.NaN, 0, 0), Kind = NodeKind.ServiceInlet });

        string dir = Path.Combine(Path.GetTempPath(), $"giso-recovery-{Guid.NewGuid():N}");
        try
        {
            var store = new RecoveryStore(dir);

            bool saved = store.TrySave(new GisoDocument { Network = net }, null);

            Assert.False(saved);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    /// <summary>سند سالم پس از این تغییرات همچنان درست ذخیره می‌شود.</summary>
    [Fact]
    public void AutoSave_WithHealthyDocument_StillSucceeds()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"giso-recovery-{Guid.NewGuid():N}");
        try
        {
            var store = new RecoveryStore(dir);
            var net = new GasNetwork();
            var inlet = net.AddNode(new Node
            { Position = Point3.Origin, Kind = NodeKind.ServiceInlet });
            var meter = net.AddNode(new Node
            { Position = new Point3(0, 150, 0), Kind = NodeKind.Meter });
            net.AddPipe(inlet, meter);

            Assert.True(store.TrySave(new GisoDocument { Network = net }, @"C:\x\y.giso"));
            Assert.True(store.TryPeek(out var info));
            Assert.Equal(@"C:\x\y.giso", info.OriginalPath);
            Assert.Equal(2, store.Load(TestData.Table.Sizes).Network.Nodes.Count);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    /// <summary>مختصات نامتناهی نباید از خواندن لینک نقشه بیرون بیاید.</summary>
    [Fact]
    public void SiteLocation_RejectsNonFiniteCoordinates()
    {
        // الگوی حروف امروز اجازه‌ی «NaN» را نمی‌دهد؛ نگهبان برای تغییر آینده است.
        Assert.Null(SiteLocation.TryParse("NaN, NaN"));
        Assert.Null(SiteLocation.TryParse("Infinity, Infinity"));

        foreach (double bad in NotFinite)
        {
            var loc = new SiteLocation { Latitude = bad, Longitude = 51.4 };
            // HasValue تنها null بودن را می‌سنجد؛ چنین شیئی فقط با ساخت دستی
            // می‌آید، نه از TryParse. اینجا فقط تأیید می‌کنیم که TryParse راهش نمی‌دهد.
            Assert.True(loc.HasValue);
        }
    }
}
