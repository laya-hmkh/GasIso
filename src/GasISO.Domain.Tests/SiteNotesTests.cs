using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// پر شدن جاهای خالی ستون «توضیحات» کادر عنوان.
/// </summary>
/// <remarks>
/// <b>باگی که این تست‌ها قفلش می‌کنند:</b> پرکننده از روی <b>شماره‌ی بند</b>
/// حدس زده می‌شد (<c>Text.StartsWith("۵")</c>). وقتی بندهای «طبقه/واحد» حذف
/// شدند و بقیه دوباره شماره خوردند، آن شرط بی‌صدا از کار افتاد و متراژ کل روی
/// <b>هر برگه‌ی چاپ‌شده</b> به‌جای عدد «.........» می‌شد.
/// <para>
/// نه کامپایلر می‌گرفتش نه چشم: متن بند درست بود و فقط عددش نبود، و کادر
/// عنوان جاهای خالیِ پرنشدنی هم دارد پس خالی بودنش عادی به نظر می‌رسید.
/// </para>
/// </remarks>
public class SiteNotesTests
{
    private static DrawingSummary SummaryWithLength(double metres)
    {
        var network = new GasNetwork();
        var inlet = network.AddNode(new Node
        { Kind = NodeKind.ServiceInlet, Position = Point3.Origin, Tag = "R" });
        var consumer = network.AddNode(new Node
        {
            Kind = NodeKind.Consumer,
            Position = new Point3(metres * 100, 0, 0),
            Consumer = TestData.Consumer("GC")
        });
        network.AddPipe(inlet, consumer);

        return DrawingSummary.Build(network);
    }

    // ==================== خودِ بندها ====================

    /// <summary>
    /// دقیقاً یک بند باید متراژ کل را بخواهد — نه صفر تا، نه دو تا.
    /// </summary>
    /// <remarks>
    /// صفر یعنی همان باگ برگشته و عدد روی برگه نمی‌نشیند؛ دو تا یعنی یک عدد
    /// در دو جای برگه تکرار شده و می‌تواند با هم تناقض پیدا کند.
    /// </remarks>
    [Fact]
    public void ExactlyOneNote_AsksForTheTotalLength()
    {
        var all = SiteNotes.Before.Concat(SiteNotes.After);

        Assert.Single(all, n => n.Blank == NoteBlank.TotalLengthM);
    }

    /// <summary>هر بندی که جای خالی دارد باید منبعش را هم گفته باشد، و برعکس.</summary>
    [Fact]
    public void PlaceholderAndBlankSource_AlwaysAgree()
    {
        foreach (var note in SiteNotes.Before.Concat(SiteNotes.After))
        {
            bool hasPlaceholder = note.Text.Contains("{0}");
            bool hasSource = note.Blank != NoteBlank.None;

            Assert.True(hasPlaceholder == hasSource,
                $"بند «{note.Text}» جای خالی و منبعش با هم نمی‌خوانند.");
        }
    }

    /// <summary>
    /// هیچ بندی نباید جای خالی دوم داشته باشد.
    /// </summary>
    /// <remarks>
    /// <c>Fill</c> فقط <c>{0}</c> را می‌شناسد. <c>{1}</c>ی که کسی اضافه کند
    /// خام روی برگه‌ی رسمی چاپ می‌شود — پیش‌تر یک <c>Replace("{1}", …)</c>ی
    /// وجود داشت که به هیچ بندی وصل نبود.
    /// </remarks>
    [Fact]
    public void NoNote_HasASecondPlaceholder()
    {
        Assert.All(SiteNotes.Before.Concat(SiteNotes.After),
            n => Assert.DoesNotContain("{1}", n.Text));
    }

    // ==================== پر کردن ====================

    /// <summary>نگهبان اصلی: متراژ کل باید واقعاً روی برگه بنشیند.</summary>
    [Fact]
    public void TotalLengthNote_IsFilledWithTheRealNumber()
    {
        var summary = SummaryWithLength(12.5);
        var note = SiteNotes.After.First(n => n.Blank == NoteBlank.TotalLengthM);

        string filled = SiteNotes.Fill(note, summary, new ProjectMetadata());

        Assert.Contains("12.5", filled);
        Assert.DoesNotContain("{0}", filled);
        Assert.DoesNotContain(SiteNotes.EmptyBlank, filled);
    }

    /// <summary>متن بند نباید هنگام پر شدن دستکاری شود.</summary>
    [Fact]
    public void FillingChangesOnlyTheBlank()
    {
        var note = SiteNotes.After.First(n => n.Blank == NoteBlank.TotalLengthM);

        string filled = SiteNotes.Fill(note, SummaryWithLength(4), new ProjectMetadata());

        Assert.StartsWith("۵- متراژ کل لوله کشی", filled);
        Assert.EndsWith("متر می باشد.", filled);
    }

    [Fact]
    public void NoteWithoutABlank_IsReturnedUnchanged()
    {
        var note = SiteNotes.Before[0];

        Assert.Equal(note.Text,
            SiteNotes.Fill(note, SummaryWithLength(3), new ProjectMetadata()));
    }

    /// <summary>
    /// مقداری که برنامه نمی‌داند، جای خالی می‌ماند تا دستی نوشته شود.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ی «بوشن هرگز برآورد نمی‌شود»: عدد ساختگی روی سندی که مهر و
    /// امضا می‌شود، بدتر از نبود عدد است.
    /// </remarks>
    [Fact]
    public void UnknownValue_LeavesAFillableBlank()
    {
        var note = new NoteLine("تعداد طبقات {0} است.", NoteBlank.FloorCount);

        string filled = SiteNotes.Fill(note, SummaryWithLength(2), new ProjectMetadata());

        Assert.Contains(SiteNotes.EmptyBlank, filled);
        Assert.DoesNotContain("{0}", filled);
    }

    [Fact]
    public void KnownProjectValues_AreFilledIn()
    {
        var metadata = new ProjectMetadata { FloorCount = 5, UnitCount = 12 };
        var summary = SummaryWithLength(2);

        Assert.Contains("5",
            SiteNotes.Fill(new NoteLine("{0}", NoteBlank.FloorCount), summary, metadata));
        Assert.Contains("12",
            SiteNotes.Fill(new NoteLine("{0}", NoteBlank.UnitCount), summary, metadata));
    }

    /// <summary>
    /// عدد باید با ارقام لاتین و نقطه‌ی اعشار نوشته شود.
    /// </summary>
    /// <remarks>
    /// شکل‌دهنده‌ی فارسی متن را راست‌به‌چپ می‌چیند و
    /// <c>PersianText.OrderDigitRuns</c> دنباله‌های عددی را بر همین اساس درست
    /// می‌کند. اگر جداکننده‌ی اعشار به فرهنگ سیستم وابسته بماند، روی ویندوز
    /// فارسی «۱۲٫۵» در می‌آید و از آن مسیر رد نمی‌شود.
    /// </remarks>
    [Fact]
    public void FilledNumber_UsesInvariantFormatting()
    {
        var note = SiteNotes.After.First(n => n.Blank == NoteBlank.TotalLengthM);

        string filled = SiteNotes.Fill(note, SummaryWithLength(7.25), new ProjectMetadata());

        Assert.Contains("7.25", filled);
        Assert.DoesNotContain("٫", filled);
    }

    // ==================== متن دست‌نخورده ====================

    /// <summary>
    /// متن عیناً از برگه‌ی نمونه‌ی کارفرماست (<c>new-appeariance</c>، ۱۴۰۵/۰۸/۲۵) و
    /// اصلاحش تصمیم کاربر است.
    /// </summary>
    /// <remarks>
    /// تا پیش از نمونه، بند متراژ «متر مربع» بود چون فایل اصلی همین را نوشته بود؛
    /// نمونه‌ی کارفرما «متر» نوشته. این تست جلوی «اصلاح» سرخودانه را می‌گیرد.
    /// </remarks>
    [Fact]
    public void SourceWording_IsPreservedVerbatim()
    {
        var note = SiteNotes.After.First(n => n.Blank == NoteBlank.TotalLengthM);

        Assert.Equal("۵- متراژ کل لوله کشی {0} متر می باشد.", note.Text);
        Assert.Equal("۴- علمک شرکت ملی گاز", SiteNotes.ServiceLineLead);
        Assert.Equal(["نصب گردیده", "نگردیده"], SiteNotes.ServiceLineOptions);
    }

    // ==================== بند ساختمان ====================

    [Fact]
    public void BuildingLine_FillsFloorsAndUnits()
    {
        string line = SiteNotes.BuildingLine(new ProjectMetadata { FloorCount = 3, UnitCount = 6 });

        Assert.Equal("۳- ساختمان 3 طبقه 6 واحد است.", line);
    }

    [Fact]
    public void BuildingLine_LeavesBlanksWhenUnknown()
    {
        string line = SiteNotes.BuildingLine(new ProjectMetadata());

        Assert.StartsWith("۳- ساختمان", line);
        Assert.Equal(2, line.Split(SiteNotes.EmptyBlank.Trim()).Length - 1);
    }
}
