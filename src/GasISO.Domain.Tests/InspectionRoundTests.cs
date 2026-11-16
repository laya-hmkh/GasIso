using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// صفحه‌ی دوم برگه — چهار نوبت «شرح اشکالات / تأییدیه».
/// </summary>
public class InspectionRoundTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-inspection-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void NewMetadata_HasExactlyFourEmptyRounds()
    {
        var meta = new ProjectMetadata();
        Assert.Equal(InspectionRound.Count, meta.Inspections.Count);
        Assert.All(meta.Inspections, r => Assert.False(r.IsComplete));
    }

    [Fact]
    public void Inspections_AreAlwaysNormalizedToFour()
    {
        var meta = new ProjectMetadata { Inspections = [new() { Outcome = InspectionOutcome.Approved }] };
        Assert.Equal(4, meta.Inspections.Count);
        Assert.True(meta.Inspections[0].IsComplete);

        meta.Inspections = Enumerable.Range(0, 7).Select(_ => new InspectionRound()).ToList();
        Assert.Equal(4, meta.Inspections.Count);

        meta.Inspections = null!;
        Assert.Equal(4, meta.Inspections.Count);
    }

    [Fact]
    public void RoundTrip_PreservesRounds()
    {
        var doc = new GisoDocument { Network = new GasNetwork(), Metadata = new ProjectMetadata() };
        doc.Metadata.Inspections[0] = new InspectionRound
        {
            Outcome = InspectionOutcome.Defects,
            Defects = ["فاصله‌ی شیر از کنتور کم است", "بست لوله نصب نشده"],
            InspectorName = "مهندس کریمی",
            EmployeeNumber = "۴۴۱",
            Date = "۱۴۰۵/۰۸/۲۵"
        };
        doc.Metadata.Inspections[1] = new InspectionRound { Outcome = InspectionOutcome.Approved };

        GisoFile.Save(_path, doc);
        var back = GisoFile.Load(_path, TestData.Table.Sizes).Metadata.Inspections;

        Assert.Equal(4, back.Count);
        Assert.Equal(InspectionOutcome.Defects, back[0].Outcome);
        Assert.Equal(["فاصله‌ی شیر از کنتور کم است", "بست لوله نصب نشده"], back[0].Defects);
        Assert.Equal("مهندس کریمی", back[0].InspectorName);
        Assert.Equal("۴۴۱", back[0].EmployeeNumber);
        Assert.Equal("۱۴۰۵/۰۸/۲۵", back[0].Date);
        Assert.Equal(InspectionOutcome.Approved, back[1].Outcome);
        Assert.False(back[2].IsComplete);
        Assert.False(back[3].IsComplete);
    }

    [Fact]
    public void OldFile_WithoutInspections_OpensWithFourEmptyRounds()
    {
        var doc = new GisoDocument { Network = new GasNetwork(), Metadata = new ProjectMetadata() };
        GisoFile.Save(_path, doc);

        // فایل نسخه‌ی پیشین: کلید inspections اصلاً نیست.
        var json = File.ReadAllText(_path);
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var metadata = node["metadata"]!.AsObject();
        var key = metadata.Select(p => p.Key)
                          .First(k => k.Equals("inspections", StringComparison.OrdinalIgnoreCase));
        metadata.Remove(key);
        File.WriteAllText(_path, node.ToJsonString());

        var back = GisoFile.Load(_path, TestData.Table.Sizes).Metadata.Inspections;
        Assert.Equal(4, back.Count);
        Assert.All(back, r => Assert.False(r.IsComplete));
    }

    [Fact]
    public void CleanDefects_DropsBlankLines()
    {
        var round = new InspectionRound { Defects = ["  اول ", "", "   ", "دوم"] };
        Assert.Equal(["اول", "دوم"], round.CleanDefects);
    }

    [Fact]
    public void Copy_IsIndependent()
    {
        var round = new InspectionRound { Outcome = InspectionOutcome.Defects, Defects = ["الف"] };
        var copy = round.Copy();
        copy.Defects.Add("ب");
        copy.Outcome = InspectionOutcome.Approved;

        Assert.Single(round.Defects);
        Assert.Equal(InspectionOutcome.Defects, round.Outcome);
    }
}
