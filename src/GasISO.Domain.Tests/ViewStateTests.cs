using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// وضعیت نما تنها بخشی از فایل نقشه بود که هیچ نگهبانی نداشت.
/// </summary>
/// <remarks>
/// <c>ParseLength</c>، <c>ProjectDialog.ParseDouble</c>، <c>SiteLocation.Build</c> و
/// <c>PlanBackdrop.IsUsable</c> همگی <c>IsFinite</c> را می‌سنجند، ولی
/// <c>ViewState</c> مستقیم از فایل روی رندرر می‌نشست. یک <c>.giso</c> با
/// <c>"scale": 0</c> سالم باز می‌شد و بعد <c>ToModel</c> بر صفر تقسیم می‌کرد:
/// مختصات <c>Infinity</c> و <c>NaN</c>، گره‌ی بعدی با همان مختصات، و دو دقیقه
/// بعد شکستن ذخیره‌ی خودکار — همان چرخه‌ی کرشی که <see cref="NonFiniteNumberTests"/>
/// از یک درِ دیگر بسته بود.
/// </remarks>
public class ViewStateTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-view-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    private static GisoDocument DocumentWith(ViewState view)
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = Point3.Origin.Translate(IsoDirection.XPlus, 300) });
        net.AddPipe(inlet, meter);

        return new GisoDocument { Network = net, View = view };
    }

    private GisoDocument RoundTrip(ViewState view)
    {
        GisoFile.Save(_path, DocumentWith(view));
        return GisoFile.Load(_path, TestData.Table.Sizes);
    }

    [Theory]
    [InlineData(0)]              // تقسیم بر صفر در ToModel
    [InlineData(-1)]             // نقشه‌ی آینه‌ای
    [InlineData(1e9)]            // زوم نجومی
    public void OutOfRangeScale_IsClampedOnLoad(double scale)
    {
        var loaded = RoundTrip(new ViewState { Scale = scale });

        Assert.InRange(loaded.View.Scale, ViewState.MinScale, ViewState.MaxScale);
    }

    [Fact]
    public void ReasonableScale_IsKeptExactly()
    {
        var loaded = RoundTrip(new ViewState { Scale = 0.75, PanX = 120, PanY = -60 });

        Assert.Equal(0.75, loaded.View.Scale);
        Assert.Equal(120, loaded.View.PanX);
        Assert.Equal(-60, loaded.View.PanY);
    }

    /// <summary>
    /// <c>System.Text.Json</c> اجازه‌ی نوشتن NaN را نمی‌دهد، پس چنین مقداری فقط
    /// از راه دستکاری دستی می‌آید. نگهبان مستقیم روی مدل سنجیده می‌شود.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteScale_FallsBackToTheDefault(double scale)
    {
        var view = new ViewState { Scale = scale };

        view.Sanitize();

        Assert.Equal(ViewState.DefaultScale, view.Scale);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NonFinitePan_FallsBackToZero(double bad)
    {
        var view = new ViewState { PanX = bad, PanY = bad };

        view.Sanitize();

        Assert.Equal(0, view.PanX);
        Assert.Equal(0, view.PanY);
    }

    /// <summary>
    /// چرا این مهم است: با مقیاس صفر، تبدیل مختصات بوم به مدل نامتناهی می‌شود.
    /// </summary>
    [Fact]
    public void ZeroScale_WouldProduceNonFiniteModelCoordinates()
    {
        // همان ریاضی IsoCanvasRenderer.ToModel، بدون وابستگی به SkiaSharp.
        const double zero = 0;
        double x = (100 - 400 - 0) / zero;

        Assert.False(double.IsFinite(x));

        // و پس از اصلاح، دیگر نامتناهی نمی‌شود.
        var view = new ViewState { Scale = zero };
        view.Sanitize();
        Assert.True(double.IsFinite((100 - 400 - 0) / view.Scale));
    }

    /// <summary>نقشه به‌خاطر یک عدد زومِ خراب نباید غیرقابل باز شدن شود.</summary>
    [Fact]
    public void BrokenViewState_DoesNotBlockOpeningTheDrawing()
    {
        var loaded = RoundTrip(new ViewState { Scale = 0 });

        Assert.Equal(2, loaded.Network.Nodes.Count);
        Assert.Single(loaded.Network.Pipes);
        Assert.Empty(loaded.Warnings);
    }
}
