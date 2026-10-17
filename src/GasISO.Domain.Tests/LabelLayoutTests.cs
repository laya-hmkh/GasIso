using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// جای‌گذاری هوشمند برچسب گره‌ها.
/// </summary>
/// <remarks>
/// برچسب پیش‌تر با آفست ثابتِ بالا-راست کشیده می‌شد و روی نقشه‌ی واقعی مرتب
/// روی لوله یا روی برچسب همسایه می‌افتاد — روی برگه‌ی چاپی که رنگ به کمک
/// نمی‌آید، یعنی ناخوانا.
/// </remarks>
public class LabelLayoutTests
{
    private static readonly (Point2 A, Point2 B)[] NoSegments = [];
    private static readonly Point2[] NoGlyphs = [];
    private static readonly Rect2[] NoTaken = [];

    // ==================== تلاقی پاره‌خط با کادر ====================

    [Fact]
    public void SegmentThroughTheBox_IsDetected()
    {
        var box = new Rect2(10, 10, 30, 20);

        Assert.True(LabelLayout.SegmentHitsRect(new Point2(0, 15), new Point2(40, 15), box));
        Assert.True(LabelLayout.SegmentHitsRect(new Point2(20, 0), new Point2(20, 40), box));
    }

    /// <summary>
    /// لوله‌ای که فقط گوشه‌ی برچسب را می‌برد هم باید گرفته شود.
    /// </summary>
    /// <remarks>
    /// همین حالت است که یک حرف را ناخوانا می‌کند و نمونه‌برداری روی طول خط
    /// معمولاً از قلمش می‌اندازد — دلیل انتخاب روش دقیق Liang–Barsky.
    /// </remarks>
    [Fact]
    public void SegmentClippingOnlyACorner_IsDetected()
    {
        var box = new Rect2(10, 10, 30, 20);

        Assert.True(LabelLayout.SegmentHitsRect(new Point2(5, 15), new Point2(15, 5), box));
    }

    [Fact]
    public void SegmentMissingTheBox_IsNotDetected()
    {
        var box = new Rect2(10, 10, 30, 20);

        Assert.False(LabelLayout.SegmentHitsRect(new Point2(0, 50), new Point2(40, 50), box));
        Assert.False(LabelLayout.SegmentHitsRect(new Point2(0, 0), new Point2(5, 5), box));
    }

    /// <summary>
    /// پاره‌خطی که <b>پیش از</b> کادر تمام می‌شود نباید برخورد شمرده شود.
    /// </summary>
    /// <remarks>
    /// دام کلاسیک این الگوریتم: امتداد بی‌نهایتِ خط از کادر می‌گذرد ولی خودِ
    /// پاره‌خط نه. لوله‌ها پاره‌خط‌اند، نه خط بی‌نهایت.
    /// </remarks>
    [Fact]
    public void SegmentStoppingShortOfTheBox_IsNotDetected()
    {
        var box = new Rect2(10, 10, 30, 20);

        Assert.False(LabelLayout.SegmentHitsRect(new Point2(0, 15), new Point2(5, 15), box));
    }

    [Fact]
    public void SegmentFullyInsideTheBox_IsDetected()
    {
        var box = new Rect2(10, 10, 30, 20);

        Assert.True(LabelLayout.SegmentHitsRect(new Point2(15, 14), new Point2(25, 16), box));
    }

    // ==================== انتخاب جا ====================

    /// <summary>روی نقشه‌ی خلوت، همان جای پیش‌فرضِ آشنا انتخاب شود.</summary>
    /// <remarks>
    /// اگر جای‌گذار روی نقشه‌ی بی‌برخورد هم چیدمان را عوض می‌کرد، هر نقشه‌ی
    /// موجود با یک به‌روزرسانی بی‌دلیل به‌هم می‌ریخت.
    /// </remarks>
    [Fact]
    public void WithNothingInTheWay_TheDefaultSpotIsUsed()
    {
        var at = new Point2(100, 100);

        var box = LabelLayout.Choose(at, width: 10, height: 8, radius: 8, glyphRadius: 9,
                                     NoSegments, NoGlyphs, NoTaken);

        var (dx, dy) = LabelLayout.Candidates[0];
        Assert.Equal(at.X + dx * 8, box.Origin.X, 6);
        Assert.Equal(at.Y + dy * 8 * 0.7, box.Origin.Y, 6);
        Assert.True(box.Automatic);
    }

    /// <summary>نگهبان اصلی: برچسب نباید روی لوله بنشیند اگر جای آزادی هست.</summary>
    [Fact]
    public void LabelMovesOffAPipeThatCrossesTheDefaultSpot()
    {
        var at = new Point2(100, 100);

        // لوله‌ای که دقیقاً از بالا-راستِ گره می‌گذرد
        var blocked = LabelLayout.Choose(at, 10, 8, 8, 9, NoSegments, NoGlyphs, NoTaken);
        var pipe = new[]
        {
            (A: new Point2(blocked.Bounds.Left - 20, blocked.Bounds.Top + 3),
             B: new Point2(blocked.Bounds.Right + 20, blocked.Bounds.Top + 3))
        };

        var moved = LabelLayout.Choose(at, 10, 8, 8, 9, pipe, NoGlyphs, NoTaken);

        Assert.False(LabelLayout.SegmentHitsRect(pipe[0].A, pipe[0].B, moved.Bounds));
        Assert.NotEqual(blocked.Origin, moved.Origin);
    }

    /// <summary>دو برچسب نباید روی هم بیفتند.</summary>
    [Fact]
    public void LabelAvoidsAnAlreadyPlacedLabel()
    {
        var at = new Point2(100, 100);

        var first = LabelLayout.Choose(at, 10, 8, 8, 9, NoSegments, NoGlyphs, NoTaken);
        var second = LabelLayout.Choose(at, 10, 8, 8, 9, NoSegments, NoGlyphs,
                                        new[] { first.Bounds });

        Assert.False(first.Bounds.Overlaps(second.Bounds));
    }

    /// <summary>برچسب نباید روی علامت خود گره بنشیند.</summary>
    [Fact]
    public void LabelKeepsClearOfANodeGlyph()
    {
        var at = new Point2(100, 100);

        var placed = LabelLayout.Choose(at, 10, 8, radius: 8, glyphRadius: 9,
                                        NoSegments, new[] { at }, NoTaken);

        Assert.True(placed.Bounds.DistanceTo(at) > 0);
    }

    /// <summary>
    /// وقتی همه‌جا گرفته است، باز هم یک جا برمی‌گردد.
    /// </summary>
    /// <remarks>
    /// روی نقشه‌ی بسیار شلوغ ممکن است هیچ جای بی‌برخوردی نباشد؛ نبودِ برچسب
    /// بدتر از برچسبِ کمی شلوغ است، پس کم‌هزینه‌ترین انتخاب می‌شود نه هیچ‌کدام.
    /// </remarks>
    [Fact]
    public void WithEveryCandidateBlocked_TheCheapestIsStillReturned()
    {
        var at = new Point2(100, 100);
        var wall = new[]
        {
            (A: new Point2(0, 0), B: new Point2(200, 0)),
            (A: new Point2(0, 100), B: new Point2(200, 100)),
            (A: new Point2(100, 0), B: new Point2(100, 200))
        };

        var placed = LabelLayout.Choose(at, 10, 8, 8, 9, wall, NoGlyphs, NoTaken);

        Assert.NotEqual(default, placed.Origin);
        Assert.True(placed.Bounds.Width > 0);
    }

    /// <summary>نامزدهای سمت چپ باید عرض متن را عقب بروند، وگرنه متن روی گره می‌افتد.</summary>
    [Fact]
    public void LeftHandCandidates_AccountForTextWidth()
    {
        var at = new Point2(100, 100);
        const double width = 30;

        // بالا-راست را با یک لوله می‌بندیم تا نامزد بالا-چپ انتخاب شود.
        var blocked = LabelLayout.Choose(at, width, 8, 8, 9, NoSegments, NoGlyphs, NoTaken);
        var pipe = new[]
        {
            (A: new Point2(blocked.Bounds.Left - 5, blocked.Bounds.Top + 3),
             B: new Point2(blocked.Bounds.Right + 5, blocked.Bounds.Top + 3))
        };

        var moved = LabelLayout.Choose(at, width, 8, 8, 9, pipe, NoGlyphs, NoTaken);

        // هر جایی که انتخاب شود، کادرش نباید روی خود گره بیفتد.
        Assert.False(moved.Bounds.Contains(at));
    }

    // ==================== جای‌گذاری دستی ====================

    /// <summary>تصمیم صریح کاربر بر محاسبه‌ی خودکار مقدم است.</summary>
    [Fact]
    public void ManualOffset_IsHonouredEvenOverAPipe()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });
        inlet.TagOffsetX = 40;
        inlet.TagOffsetY = -25;

        var boxes = LabelLayout.Place(network, Flatten, _ => 12, 8, 8, 9);

        var box = boxes[inlet.Id];
        Assert.False(box.Automatic);
        Assert.Equal(8 + 40, box.Origin.X, 6);
        Assert.Equal(-8 * 0.7 - 25, box.Origin.Y, 6);
    }

    // ==================== روی شبکه ====================

    [Fact]
    public void OnlyLabelledNodes_GetABox()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });
        var junction = network.AddNode(new Node
        { Kind = NodeKind.Junction, Position = new Point3(100, 0, 0) });
        network.AddPipe(inlet, junction);

        var boxes = LabelLayout.Place(network, Flatten, _ => 10, 8, 8, 9);

        Assert.True(boxes.ContainsKey(inlet.Id));      // علمک برچسب R دارد
        Assert.False(boxes.ContainsKey(junction.Id));  // اتصال ساده ندارد
    }

    /// <summary>
    /// دو بار اجرا روی یک شبکه باید دقیقاً یک چیدمان بدهد.
    /// </summary>
    /// <remarks>
    /// بوم با هر حرکت ماوس دوباره کشیده می‌شود. اگر چیدمان پایدار نبود،
    /// برچسب‌ها مدام می‌پریدند و نقشه غیرقابل کار می‌شد.
    /// </remarks>
    [Fact]
    public void Placement_IsStableAcrossRuns()
    {
        var network = BusyNetwork();

        var first = LabelLayout.Place(network, Flatten, _ => 10, 8, 8, 9);
        var second = LabelLayout.Place(network, Flatten, _ => 10, 8, 8, 9);

        Assert.Equal(first.Count, second.Count);
        foreach (var (id, box) in first)
            Assert.Equal(box.Origin, second[id].Origin);
    }

    /// <summary>روی یک شبکه‌ی واقعی، هیچ دو برچسبی نباید روی هم بیفتند.</summary>
    [Fact]
    public void NoTwoLabelsOverlap_OnARealNetwork()
    {
        var boxes = LabelLayout.Place(BusyNetwork(), Flatten, _ => 10, 8, 8, 9);
        var all = boxes.Values.Select(b => b.Bounds).ToList();

        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                Assert.False(all[i].Overlaps(all[j]),
                    $"برچسب {i} و {j} روی هم افتادند: {all[i]} / {all[j]}");
    }

    // ==================== لغزاندن عدد روی لوله ====================

    /// <summary>روی لوله‌ی خلوت، عدد وسط می‌ماند — همان جای همیشگی.</summary>
    /// <remarks>
    /// اگر جای‌گذار روی نقشه‌ی بی‌برخورد هم عدد را جابه‌جا می‌کرد، ظاهر هر
    /// نقشه‌ای که تا امروز کشیده شده بی‌دلیل عوض می‌شد.
    /// </remarks>
    [Fact]
    public void OnAnUncrowdedPipe_TheNumberStaysAtTheMiddle()
    {
        var network = new GasNetwork();
        var a = network.AddNode(new Node { Position = Point3.Origin });
        var b = network.AddNode(new Node { Position = new Point3(500, 0, 0) });
        var pipe = network.AddPipe(a, b);

        var t = LabelLayout.PlacePipeLabels(
            network, Flatten, _ => (12.0, 20.0), 10,
            new Dictionary<Guid, LabelBox>());

        Assert.Equal(0.5, t[pipe.Id], 6);
    }

    /// <summary>نگهبان اصلی: عدد باید از برچسب گره کنار بکشد.</summary>
    [Fact]
    public void NumberSlidesAwayFromANodeLabel()
    {
        var network = new GasNetwork();
        var a = network.AddNode(new Node { Position = Point3.Origin });
        var b = network.AddNode(new Node { Position = new Point3(500, 0, 0) });
        var pipe = network.AddPipe(a, b);

        var pa = Flatten(a.Position);
        var pb = Flatten(b.Position);

        // مانعی دقیقاً روی وسط لوله
        var middle = LabelLayout.PipeLabelBounds(pa, pb, 0.5, 12, 20);
        var blocking = new Dictionary<Guid, LabelBox>
        {
            [Guid.NewGuid()] = new(new Point2(middle.Left, middle.Bottom), middle, true)
        };

        var t = LabelLayout.PlacePipeLabels(
            network, Flatten, _ => (12.0, 20.0), 10, blocking);

        Assert.NotEqual(0.5, t[pipe.Id]);
        Assert.False(middle.Overlaps(
            LabelLayout.PipeLabelBounds(pa, pb, t[pipe.Id], 12, 20)));
    }

    /// <summary>
    /// عدد هرگز از یک‌پنجم ابتدایی/انتهایی لوله فراتر نمی‌رود.
    /// </summary>
    /// <remarks>
    /// عددی که به سرِ لوله بچسبد، معلوم نیست مال کدام لوله است — و ابهام روی
    /// نقشه‌ی مهرشده از هم‌پوشانی بدتر است.
    /// </remarks>
    [Fact]
    public void NumberNeverSlidesPastTheEnds()
    {
        Assert.All(LabelLayout.AlongPipe, t => Assert.InRange(t, 0.2, 0.8));
    }

    /// <summary>لوله‌ی کوتاه‌تر از حد، اصلاً عدد نمی‌گیرد.</summary>
    [Fact]
    public void TooShortAPipe_GetsNoNumber()
    {
        var network = new GasNetwork();
        var a = network.AddNode(new Node { Position = Point3.Origin });
        var b = network.AddNode(new Node { Position = new Point3(3, 0, 0) });
        var pipe = network.AddPipe(a, b);

        var t = LabelLayout.PlacePipeLabels(
            network, Flatten, _ => (12.0, 20.0), minLength: 50,
            new Dictionary<Guid, LabelBox>());

        Assert.False(t.ContainsKey(pipe.Id));
    }

    /// <summary>
    /// کادر عدد در امتداد لوله می‌چرخد، پس کادر محیطی‌اش هم باید بچرخد.
    /// </summary>
    [Fact]
    public void RotatedLabelBounds_FollowThePipeDirection()
    {
        var a = new Point2(0, 0);

        // لوله‌ی افقی: عرض روی X، ارتفاع روی Y
        var flat = LabelLayout.PipeLabelBounds(a, new Point2(100, 0), 0.5, 40, 10);
        Assert.Equal(40, flat.Width, 3);
        Assert.Equal(10, flat.Height, 3);

        // لوله‌ی قائم: جای عرض و ارتفاع عوض می‌شود
        var upright = LabelLayout.PipeLabelBounds(a, new Point2(0, 100), 0.5, 40, 10);
        Assert.Equal(10, upright.Width, 3);
        Assert.Equal(40, upright.Height, 3);
    }

    /// <summary>روی شبکه‌ی شلوغ، هیچ دو عددی نباید روی هم بیفتند.</summary>
    [Fact]
    public void NoTwoPipeNumbersOverlap_OnACrowdedNetwork()
    {
        var network = CrowdedRisers();
        var nodes = LabelLayout.Place(network, Flatten, _ => 10, 8, 8, 9);

        var t = LabelLayout.PlacePipeLabels(
            network, Flatten, _ => (14.0, 18.0), 10, nodes);

        var boxes = network.Pipes
            .Where(p => t.ContainsKey(p.Id))
            .Select(p => LabelLayout.PipeLabelBounds(
                Flatten(p.From.Position), Flatten(p.To.Position), t[p.Id], 14, 18))
            .ToList();

        int clashes = 0;
        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
                if (boxes[i].Overlaps(boxes[j])) clashes++;

        Assert.Equal(0, clashes);
    }

    /// <summary>چیدمان عددها هم باید بین دو اجرا یکسان بماند.</summary>
    [Fact]
    public void PipeNumberPlacement_IsStableAcrossRuns()
    {
        var network = CrowdedRisers();
        var nodes = LabelLayout.Place(network, Flatten, _ => 10, 8, 8, 9);

        var first = LabelLayout.PlacePipeLabels(network, Flatten, _ => (14.0, 18.0), 10, nodes);
        var second = LabelLayout.PlacePipeLabels(network, Flatten, _ => (14.0, 18.0), 10, nodes);

        Assert.Equal(first.Count, second.Count);
        foreach (var (id, t) in first) Assert.Equal(t, second[id], 9);
    }

    /// <summary>پنج رایزر کوتاه کنار هم — همان حالتی که عددها را روی هم می‌انداخت.</summary>
    private static GasNetwork CrowdedRisers()
    {
        var network = new GasNetwork();
        var spine = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });

        var previous = spine;
        for (int i = 0; i < 5; i++)
        {
            var tee = network.AddNode(new Node { Position = new Point3(60 * (i + 1), 0, 0) });
            network.AddPipe(previous, tee);

            var top = network.AddNode(new Node
            {
                Kind = NodeKind.Consumer,
                Position = new Point3(60 * (i + 1), 0, 60),
                Consumer = TestData.Consumer("GC")
            });
            network.AddPipe(tee, top);
            previous = tee;
        }
        return network;
    }

    // ==================== ابزار ====================

    /// <summary>تصویر ساده‌ی سه‌بعدی به دوبعدی، برای اینکه تست به رندرر وابسته نشود.</summary>
    private static Point2 Flatten(Point3 p)
    {
        var (x, y) = IsoProjection.Project(p);
        return new Point2(x, y);
    }

    private static GasNetwork BusyNetwork()
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });
        var meter = network.AddNode(new Node
        { Kind = NodeKind.Meter, Position = new Point3(60, 0, 0) });
        var valve = network.AddNode(new Node
        { Kind = NodeKind.Valve, Position = new Point3(60, 0, 60) });

        network.AddPipe(inlet, meter);
        network.AddPipe(meter, valve);

        // چند مصرف‌کننده‌ی نزدیک به هم — همان حالتی که برچسب‌ها را روی هم می‌انداخت
        for (int i = 0; i < 5; i++)
        {
            var c = network.AddNode(new Node
            {
                Kind = NodeKind.Consumer,
                Position = new Point3(60 + i * 25, 0, 120),
                Consumer = TestData.Consumer("GC")
            });
            network.AddPipe(valve, c);
        }
        return network;
    }
}
