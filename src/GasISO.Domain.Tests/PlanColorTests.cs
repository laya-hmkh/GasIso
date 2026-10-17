using GasISO.Domain.Commands;
using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// رنگ دلخواه خطوط پلان.
/// </summary>
/// <remarks>
/// رنگ روی <b>هر خط جداگانه</b> می‌نشیند، نه روی نوع خط. <c>null</c> یعنی
/// «پیش‌فرض نوع» و یک وضعیت واقعی است، نه نبودِ داده: فایل‌های ساخته‌شده پیش از
/// این قابلیت همین را دارند و باید دقیقاً مثل قبل رسم شوند.
/// </remarks>
public class PlanColorTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), $"giso-plancolor-{Guid.NewGuid():N}");

    public PlanColorTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
    }

    // ==================== پالت ====================

    [Fact]
    public void Palette_StartsWithTheDefaultOption()
    {
        Assert.Null(PlanPalette.Swatches[0].Hex);
        Assert.NotEmpty(PlanPalette.Swatches[0].NameFa);
    }

    [Fact]
    public void Palette_ColorsAreWellFormedAndUnique()
    {
        var colors = PlanPalette.Swatches.Skip(1).Select(s => s.Hex!).ToList();

        Assert.All(colors, c =>
        {
            Assert.StartsWith("#", c);
            Assert.Equal(7, c.Length);
            Assert.True(int.TryParse(c[1..], System.Globalization.NumberStyles.HexNumber,
                                     null, out _), $"رنگ نامعتبر: {c}");
        });
        Assert.Equal(colors.Count, colors.Distinct().Count());
        Assert.Equal(colors.Count, PlanPalette.Swatches.Skip(1)
                                              .Select(s => s.NameFa).Distinct().Count());
    }

    /// <summary>
    /// هر رنگ پالت باید روی کاغذ سفید خوانا باشد. برگه‌ی خروجی سند فنی چاپی
    /// است؛ رنگ روشن در چاپ محو می‌شود.
    /// </summary>
    [Fact]
    public void Palette_EveryColorIsDarkEnoughForWhitePaper()
    {
        foreach (var (hex, name) in PlanPalette.Swatches.Skip(1))
        {
            int r = Convert.ToInt32(hex![1..3], 16);
            int g = Convert.ToInt32(hex[3..5], 16);
            int b = Convert.ToInt32(hex[5..7], 16);

            // روشنایی ادراکی (ITU-R BT.601)
            double luma = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;

            Assert.True(luma < 0.6,
                $"رنگ «{name}» ({hex}) با روشنایی {luma:0.00} برای چاپ روی سفید روشن است.");
        }
    }

    [Fact]
    public void Palette_KnowsItsOwnColours()
    {
        Assert.True(PlanPalette.IsKnown(null));
        Assert.True(PlanPalette.IsKnown(PlanPalette.Swatches[3].Hex));
        Assert.False(PlanPalette.IsKnown("#ABCDEF"));
    }

    // ==================== رنگ مؤثر ====================

    [Theory]
    [InlineData(PlanElementKind.Wall)]
    [InlineData(PlanElementKind.Door)]
    [InlineData(PlanElementKind.Window)]
    [InlineData(PlanElementKind.PipeRoute)]
    public void ElementWithoutColor_FallsBackToItsKindDefault(PlanElementKind kind)
    {
        var element = new PlanElement { Kind = kind };

        Assert.Null(element.ColorHex);
        Assert.Equal(PlanPalette.DefaultFor(kind), PlanPalette.EffectiveColor(element));
    }

    [Fact]
    public void ElementWithColor_UsesIt()
    {
        var element = new PlanElement { Kind = PlanElementKind.Wall, ColorHex = "#1E8449" };

        Assert.Equal("#1E8449", PlanPalette.EffectiveColor(element));
    }

    /// <summary>
    /// هیچ دو نوع خطی نباید پیش‌فرض یکسان داشته باشند.
    /// </summary>
    /// <remarks>
    /// فهرست از خود enum ساخته می‌شود نه دستی: نوع تازه‌ای که اضافه شود
    /// (مثل «مسیر لوله») باید همین‌جا خودش سنجیده شود، وگرنه بی‌صدا رنگ
    /// پیش‌فرض دیوار را می‌گیرد و روی نقشه از دیوار تشخیص داده نمی‌شود.
    /// </remarks>
    [Fact]
    public void KindDefaults_AreDistinct()
    {
        var kinds = Enum.GetValues<PlanElementKind>();
        var defaults = kinds.Select(PlanPalette.DefaultFor).ToList();

        Assert.Equal(kinds.Length, defaults.Distinct().Count());
    }

    // ==================== فرمان برگشت‌پذیر ====================

    [Fact]
    public void Recolor_IsUndoable()
    {
        var element = new PlanElement { Kind = PlanElementKind.Wall };
        var history = new UndoRedoStack();

        history.Do(new RecolorPlanElementCommand(element, element.ColorHex, "#B03A2E"));
        Assert.Equal("#B03A2E", element.ColorHex);

        history.Undo();
        Assert.Null(element.ColorHex);

        history.Redo();
        Assert.Equal("#B03A2E", element.ColorHex);
    }

    /// <summary>برگرداندن خط به پیش‌فرض نوع هم باید یک گام برگشت‌پذیر باشد.</summary>
    [Fact]
    public void RecolorBackToDefault_IsUndoable()
    {
        var element = new PlanElement { Kind = PlanElementKind.Door, ColorHex = "#6C3483" };
        var history = new UndoRedoStack();

        history.Do(new RecolorPlanElementCommand(element, element.ColorHex, null));
        Assert.Null(element.ColorHex);
        Assert.Equal(PlanPalette.DefaultFor(PlanElementKind.Door),
                     PlanPalette.EffectiveColor(element));

        history.Undo();
        Assert.Equal("#6C3483", element.ColorHex);
    }

    // ==================== ماندگاری در فایل ====================

    [Fact]
    public void Colors_SurviveASaveAndLoadRoundTrip()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.Wall,
            Start = new Point2(0, 0), End = new Point2(400, 0),
            ColorHex = "#1E8449"
        });
        plan.Add(new PlanElement
        {
            Kind = PlanElementKind.Door,
            Start = new Point2(0, 0), End = new Point2(0, 90)
            // بدون رنگ — باید null بماند
        });

        var path = Path.Combine(_dir, "colors.giso");
        GisoFile.Save(path, new GisoDocument { Plan = plan });
        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Equal(2, back.Plan.Elements.Count);
        Assert.Equal("#1E8449", back.Plan.Elements[0].ColorHex);
        Assert.Null(back.Plan.Elements[1].ColorHex);
    }

    /// <summary>
    /// خطوط بدون رنگ نباید فایل نقشه را شلوغ کنند.
    /// </summary>
    [Fact]
    public void ElementsWithoutColor_WriteNoColorKey()
    {
        var plan = new BuildingPlan();
        plan.Add(new PlanElement
        { Kind = PlanElementKind.Wall, Start = Point2.Zero, End = new Point2(100, 0) });

        var path = Path.Combine(_dir, "nocolor.giso");
        GisoFile.Save(path, new GisoDocument { Plan = plan });

        Assert.DoesNotContain("colorHex", File.ReadAllText(path));
    }

    /// <summary>
    /// فایل ساخته‌شده پیش از این قابلیت باید بدون تغییر رفتار باز شود.
    /// </summary>
    [Fact]
    public void FileFromBeforeThisFeature_LoadsWithDefaultColors()
    {
        string json = """
        {
          "formatVersion": 1,
          "nodes": [], "pipes": [],
          "planElements": [
            { "id": "11111111-1111-1111-1111-111111111111",
              "kind": "Wall", "x1": 0, "y1": 0, "x2": 300, "y2": 0 }
          ],
          "planLabels": []
        }
        """;
        var path = Path.Combine(_dir, "legacy.giso");
        File.WriteAllText(path, json);

        var back = GisoFile.Load(path, TestData.Table.Sizes);

        var element = Assert.Single(back.Plan.Elements);
        Assert.Null(element.ColorHex);
        Assert.Equal(PlanPalette.DefaultFor(PlanElementKind.Wall),
                     PlanPalette.EffectiveColor(element));
    }

    /// <summary>هر رنگ پالت باید سالم رفت‌وبرگشت کند.</summary>
    [Fact]
    public void EveryPaletteColor_RoundTrips()
    {
        var plan = new BuildingPlan();
        foreach (var (hex, _) in PlanPalette.Swatches)
            plan.Add(new PlanElement
            {
                Kind = PlanElementKind.Wall,
                Start = Point2.Zero, End = new Point2(100, 0),
                ColorHex = hex
            });

        var path = Path.Combine(_dir, "all-colors.giso");
        GisoFile.Save(path, new GisoDocument { Plan = plan });
        var back = GisoFile.Load(path, TestData.Table.Sizes);

        Assert.Equal(PlanPalette.Swatches.Select(s => s.Hex),
                     back.Plan.Elements.Select(e => e.ColorHex));
    }
}
