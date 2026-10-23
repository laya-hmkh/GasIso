using GasISO.Domain.Licensing;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// گره زدن لایسنس به دستگاه: کپی روی رایانه‌ی دیگر باز نشود، ولی تعویض یک قطعه
/// لایسنس مشتری را باطل نکند.
/// </summary>
public class MachineFingerprintTests
{
    private static string Id(string? guid, string? board, string? cpu) =>
        new MachineFingerprint(guid, board, cpu).Id;

    [Fact]
    public void SameHardware_GivesSameId()
    {
        Assert.Equal(Id("g", "b", "c"), Id("g", "b", "c"));
        // فاصله و حروف بزرگ و کوچک در سریال‌ها اثری ندارد.
        Assert.Equal(Id("ab-12", "x y", "c"), Id(" AB-12 ", "XY", "C"));
    }

    [Fact]
    public void Id_DoesNotRevealRawSerials()
    {
        var id = Id("4c4c4544-0053-3110", "BSN12345", "BFEBFBFF000906EA");

        Assert.DoesNotContain("BSN12345", id, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("4c4c4544", id, StringComparison.OrdinalIgnoreCase);
        Assert.Matches("^m1-[0-9a-f]{10}-[0-9a-f]{10}-[0-9a-f]{10}$", id);
    }

    [Fact]
    public void SameMachine_Matches()
    {
        Assert.True(MachineFingerprint.Matches(Id("g", "b", "c"), Id("g", "b", "c")));
    }

    /// <summary>نصب دوباره‌ی ویندوز یا ارتقای پردازنده، لایسنس را باطل نمی‌کند.</summary>
    [Theory]
    [InlineData("NEW", "b", "c")]
    [InlineData("g", "NEW", "c")]
    [InlineData("g", "b", "NEW")]
    public void OneChangedComponent_StillMatches(string guid, string board, string cpu)
    {
        Assert.True(MachineFingerprint.Matches(Id("g", "b", "c"), Id(guid, board, cpu)));
    }

    /// <summary>کپی روی رایانه‌ی دیگر — دو یا سه جزء فرق دارند.</summary>
    [Theory]
    [InlineData("X", "Y", "c")]
    [InlineData("X", "b", "Z")]
    [InlineData("X", "Y", "Z")]
    public void AnotherMachine_DoesNotMatch(string guid, string board, string cpu)
    {
        Assert.False(MachineFingerprint.Matches(Id("g", "b", "c"), Id(guid, board, cpu)));
    }

    /// <summary>
    /// مادربردهای ارزان سریالی مثل «To be filled by O.E.M.» دارند. اگر شمرده
    /// می‌شد، دو رایانه‌ی مختلف با یک مادربرد ارزان یک جزء «مشترک» داشتند.
    /// </summary>
    [Theory]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("Default string")]
    [InlineData("System Serial Number")]
    [InlineData("0")]
    [InlineData("")]
    [InlineData(null)]
    public void PlaceholderSerials_AreTreatedAsMissing(string? placeholder)
    {
        Assert.Equal(Id("g", null, "c"), Id("g", placeholder, "c"));
    }

    [Fact]
    public void MissingComponents_NeverCountAsAMatch()
    {
        // هر دو سریال مادربرد ندارند و بقیه فرق دارد: نباید «یکی» شمرده شوند.
        Assert.False(MachineFingerprint.Matches(Id("g1", null, "c1"), Id("g2", null, "c2")));
    }

    /// <summary>
    /// اگر دستگاه اصلی فقط دو جزء خوانا داشت، هر دو باید بخوانند — یکی کافی نیست.
    /// </summary>
    [Fact]
    public void WithTwoReadableComponents_BothMustMatch()
    {
        var licensed = Id("g", null, "c");

        Assert.True(MachineFingerprint.Matches(licensed, Id("g", null, "c")));
        Assert.False(MachineFingerprint.Matches(licensed, Id("g", null, "OTHER")));
    }

    /// <summary>
    /// اگر فقط یک جزء خوانا بود، همان کافی است — وگرنه لایسنسی صادر می‌شد که
    /// روی همان دستگاه هم هرگز باز نمی‌شد.
    /// </summary>
    [Fact]
    public void WithOneReadableComponent_ThatOneSuffices()
    {
        var licensed = Id("g", null, null);
        Assert.True(MachineFingerprint.Matches(licensed, Id("g", null, null)));
        Assert.False(MachineFingerprint.Matches(licensed, Id("other", null, null)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("m2-0123456789-0123456789-0123456789")]
    [InlineData("m1-short-0123456789-0123456789")]
    public void MalformedIds_NeverMatch(string bad)
    {
        var good = Id("g", "b", "c");
        Assert.False(MachineFingerprint.Matches(bad, good));
        Assert.False(MachineFingerprint.Matches(good, bad));
    }
}
