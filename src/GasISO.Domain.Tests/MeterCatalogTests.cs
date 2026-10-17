using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// انتخاب نوع کنتور از جدول تعرفه‌ی ۱۴۰۵ (گاز فشار ضعیف).
/// </summary>
/// <remarks>
/// قاعده: یک‌بار از روی ظرفیت، یک‌بار از روی زیربنای حرارتی، و بزرگ‌ترِ آن دو.
/// <para>
/// <b>جدول یک بار اصلاح شد.</b> نسخه‌ی اول «G2.5 و G4» را یک ردیف می‌گرفت
/// (۰٫۱ تا ۶ مترمکعب، ۱۵۰ متر مربع). جدول اصلاح‌شده‌ی کارفرما آن را به دو کلاس
/// شکسته و برای <c>G2.5</c> کران ۴ مترمکعب و ۶۰ متر مربع گذاشته است.
/// </para>
/// </remarks>
public class MeterCatalogTests
{
    // ==================== خودِ جدول ====================

    [Fact]
    public void Table_MatchesTheReferenceDocument()
    {
        var expected = new (string Name, double MaxDemand, double MaxArea)[]
        {
            ("G2.5",   4,   60),
            ("G4",     6,  150),
            ("G6",    10,  450),
            ("G10",   16,  750),
            ("G16",   25, 1100),
            ("G25",   40, 1800),
            ("G40",   65, 3000),
            ("G65",  100, 4500)
        };

        Assert.Equal(expected.Length, MeterCatalog.Classes.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            var actual = MeterCatalog.Classes[i];
            Assert.Equal(expected[i].Name, actual.Name);
            Assert.Equal(expected[i].MaxDemand, actual.MaxDemandM3H);
            Assert.Equal(expected[i].MaxArea, actual.MaxAreaM2);
        }
    }

    /// <summary>
    /// هر دو ستون باید صعودی باشند، وگرنه «بزرگ‌تر» بی‌معنا می‌شود.
    /// </summary>
    /// <remarks>
    /// انتخاب با مقایسه‌ی <c>MaxDemandM3H</c> انجام می‌شود؛ اگر ظرفیت و زیربنا
    /// هم‌جهت نباشند، آن مقایسه دیگر «کلاس بزرگ‌تر» را نمی‌دهد.
    /// </remarks>
    [Fact]
    public void BothColumns_AscendTogether()
    {
        for (int i = 1; i < MeterCatalog.Classes.Count; i++)
        {
            Assert.True(MeterCatalog.Classes[i].MaxDemandM3H >
                        MeterCatalog.Classes[i - 1].MaxDemandM3H);
            Assert.True(MeterCatalog.Classes[i].MaxAreaM2 >
                        MeterCatalog.Classes[i - 1].MaxAreaM2);
        }
    }

    /// <summary>بازه‌های ظرفیت باید پیوسته باشند — بدون شکاف بین ردیف‌ها.</summary>
    [Fact]
    public void DemandRanges_AreContiguous()
    {
        for (int i = 1; i < MeterCatalog.Classes.Count; i++)
            Assert.Equal(MeterCatalog.Classes[i - 1].MaxDemandM3H + 0.1,
                         MeterCatalog.Classes[i].MinDemandM3H, precision: 6);
    }

    // ==================== انتخاب ====================

    [Theory]
    [InlineData(0.5, "G2.5")]
    [InlineData(4.0, "G2.5")]
    [InlineData(4.1, "G4")]
    [InlineData(6.0, "G4")]
    [InlineData(6.1, "G6")]
    [InlineData(10.0, "G6")]
    [InlineData(16.0, "G10")]
    [InlineData(100.0, "G65")]
    public void ByDemand_PicksTheSmallestAdequateClass(double demand, string expected) =>
        Assert.Equal(expected, MeterCatalog.ByDemand(demand)?.Name);

    [Theory]
    [InlineData(50, "G2.5")]
    [InlineData(60, "G2.5")]
    [InlineData(61, "G4")]
    [InlineData(150, "G4")]
    [InlineData(151, "G6")]
    [InlineData(450, "G6")]
    [InlineData(4500, "G65")]
    public void ByArea_PicksTheSmallestAdequateClass(double area, string expected) =>
        Assert.Equal(expected, MeterCatalog.ByArea(area)?.Name);

    /// <summary>
    /// نمونه‌ی خودِ کارفرما: مجموع مصرف ۴٫۷ و زیربنایی بین ۱۵۰ و ۴۵۰.
    /// </summary>
    /// <remarks>
    /// ظرفیت به‌تنهایی <c>G4</c> می‌دهد، ولی زیربنا <c>G6</c> می‌خواهد و
    /// بزرگ‌تر برنده است. یادداشت روی نقشه‌ی کارفرما هم <c>G6</c> بود.
    /// </remarks>
    [Fact]
    public void AreaCanOutrankDemand_TheCustomersWorkedExample()
    {
        var selection = MeterCatalog.Select(totalDemandM3H: 4.7, heatedAreaM2: 300);

        Assert.Equal("G4", selection.ByDemand?.Name);
        Assert.Equal("G6", selection.ByArea?.Name);
        Assert.Equal("G6", selection.Class?.Name);
        Assert.Null(selection.Problem);
    }

    /// <summary>و در جهت عکس: ظرفیت سنگین با زیربنای کوچک.</summary>
    [Fact]
    public void DemandCanOutrankArea()
    {
        var selection = MeterCatalog.Select(totalDemandM3H: 30, heatedAreaM2: 80);

        Assert.Equal("G25", selection.ByDemand?.Name);
        Assert.Equal("G4", selection.ByArea?.Name);
        Assert.Equal("G25", selection.Class?.Name);
    }

    [Fact]
    public void EqualOutcome_PicksThatClass()
    {
        var selection = MeterCatalog.Select(totalDemandM3H: 8, heatedAreaM2: 400);
        Assert.Equal("G6", selection.Class?.Name);
    }

    // ==================== خطاها ====================

    /// <summary>
    /// فراتر از جدول، طرح دیگر گاز فشار ضعیف نیست.
    /// </summary>
    /// <remarks>واژه‌های پیام از خودِ کارفرما است.</remarks>
    [Theory]
    [InlineData(120, 300)]      // ظرفیت بیرون از جدول
    [InlineData(5, 5000)]       // زیربنا بیرون از جدول
    [InlineData(120, 5000)]     // هر دو
    public void BeyondTheTable_ReportsHighPressure(double demand, double area)
    {
        var selection = MeterCatalog.Select(demand, area);

        Assert.Null(selection.Class);
        Assert.Equal(MeterCatalog.OutOfRange, selection.Problem);
    }

    /// <summary>
    /// نبودِ زیربنا حدس زده نمی‌شود.
    /// </summary>
    /// <remarks>
    /// انتخاب با یک ورودی، کنتوری می‌سازد که ممکن است کوچک‌تر از لازم باشد و
    /// روی سند مهرشده بنشیند. تصمیم صریح کارفرما: خطا، نه حدس.
    /// </remarks>
    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    public void MissingArea_IsAnError(double? area)
    {
        var selection = MeterCatalog.Select(totalDemandM3H: 4.7, heatedAreaM2: area);

        Assert.Null(selection.Class);
        Assert.NotNull(selection.Problem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void MissingDemand_IsAnError(double demand)
    {
        var selection = MeterCatalog.Select(demand, heatedAreaM2: 300);

        Assert.Null(selection.Class);
        Assert.NotNull(selection.Problem);
    }

    // ==================== بازخوانی انتخاب دستی ====================

    [Fact]
    public void ByName_IsCaseAndWhitespaceTolerant()
    {
        Assert.Equal("G6", MeterCatalog.ByName("G6")?.Name);
        Assert.Equal("G6", MeterCatalog.ByName(" g6 ")?.Name);
        Assert.Null(MeterCatalog.ByName("G7"));
        Assert.Null(MeterCatalog.ByName(null));
        Assert.Null(MeterCatalog.ByName("   "));
    }

    // ==================== از راه DrawingSummary ====================

    private static GasNetwork NetworkDemanding(string code, int count)
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Tag = "R", Position = Point3.Origin });
        var meter = net.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(0, 200, 0) });
        net.AddPipe(inlet, meter);

        for (int i = 1; i <= count; i++)
            net.AddPipe(meter, net.AddNode(new Node
            {
                Kind = NodeKind.Consumer,
                Consumer = TestData.Consumer(code),
                Position = new Point3(i * 300, 200, 0)
            }));
        return net;
    }

    [Fact]
    public void Summary_ComputesMeterTypeFromDemandAndHeatedArea()
    {
        // مشعل شوفاژ ۶ مترمکعب × ۲ = ۱۲ ⇒ G10 از روی ظرفیت
        var net = NetworkDemanding("B", 2);
        var meta = new ProjectMetadata { HeatedAreaM2 = 200 };   // ⇒ G6 از روی زیربنا

        var summary = DrawingSummary.Build(net, meta);

        Assert.Equal(12, summary.TotalDemand);
        Assert.Equal("G10", summary.Meter.Class?.Name);
        Assert.False(summary.MeterIsManual);
    }

    /// <summary>زیربنای <b>کل</b> نباید مبنا باشد — تصمیم صریح کارفرما.</summary>
    [Fact]
    public void Summary_UsesHeatedAreaNotTotalArea()
    {
        var net = NetworkDemanding("GC", 1);           // ۰٫۷ ⇒ G2.5 از روی ظرفیت
        var meta = new ProjectMetadata { HeatedAreaM2 = 100, TotalAreaM2 = 4000 };

        // اگر زیربنای کل مبنا بود G65 در می‌آمد.
        Assert.Equal("G4", DrawingSummary.Build(net, meta).Meter.Class?.Name);
    }

    [Fact]
    public void Summary_ManualOverrideWins()
    {
        var net = NetworkDemanding("GC", 1);
        var meta = new ProjectMetadata { HeatedAreaM2 = 100, MeterTypeOverride = "G25" };

        var summary = DrawingSummary.Build(net, meta);

        Assert.Equal("G25", summary.Meter.Class?.Name);
        Assert.True(summary.MeterIsManual);
    }

    /// <summary>کلید ناشناخته به محاسبه برمی‌گردد، نه اینکه کنتور را حذف کند.</summary>
    [Fact]
    public void Summary_UnknownOverrideFallsBackToTheTable()
    {
        var net = NetworkDemanding("GC", 1);
        var meta = new ProjectMetadata { HeatedAreaM2 = 100, MeterTypeOverride = "G7" };

        var summary = DrawingSummary.Build(net, meta);

        Assert.Equal("G4", summary.Meter.Class?.Name);
        Assert.False(summary.MeterIsManual);
    }

    /// <summary>بدون فراداده، نوع کنتور تعیین نمی‌شود ولی خلاصه ساخته می‌شود.</summary>
    [Fact]
    public void Summary_WithoutMetadata_LeavesMeterUndetermined()
    {
        var summary = DrawingSummary.Build(NetworkDemanding("GC", 1));

        Assert.Null(summary.Meter.Class);
        Assert.NotNull(summary.Meter.Problem);
    }
}
