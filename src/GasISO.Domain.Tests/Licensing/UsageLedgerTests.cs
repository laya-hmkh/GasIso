using System.Security.Cryptography;
using GasISO.Domain.Licensing;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>دفتر مصرف: هر دستکاری در ردیف‌ها باید زنجیره را بشکند.</summary>
public class UsageLedgerTests
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    private static readonly Guid License = Guid.NewGuid();

    private static List<string> ThreeEntries(out UsageLedger ledger)
    {
        ledger = UsageLedger.Empty(Key);
        var lines = new List<string>();
        for (int i = 1; i <= 3; i++)
            lines.Add(ledger.Append(License, Guid.NewGuid(), $"N-{i}", LicenseFixture.T0.AddHours(i)));
        return lines;
    }

    [Fact]
    public void Entries_RoundTrip()
    {
        var lines = ThreeEntries(out var original);

        var loaded = UsageLedger.Load(lines, Key);

        Assert.True(loaded.IsIntact);
        Assert.Equal(3, loaded.CountFor(License));
        Assert.Equal(original.Head, loaded.Head);
        Assert.True(loaded.ContainsNumber("N-2"));
        Assert.False(loaded.ContainsNumber("N-9"));
    }

    [Fact]
    public void EditedEntry_BreaksTheChain()
    {
        var lines = ThreeEntries(out _);
        lines[1] = lines[1].Replace("N-2", "N-X");

        Assert.False(UsageLedger.Load(lines, Key).IsIntact);
    }

    /// <summary>برداشتن یک ردیف از وسط — یعنی پس گرفتن یک توکن.</summary>
    [Fact]
    public void RemovedMiddleEntry_BreaksTheChain()
    {
        var lines = ThreeEntries(out _);
        lines.RemoveAt(1);

        Assert.False(UsageLedger.Load(lines, Key).IsIntact);
    }

    [Fact]
    public void LedgerFromAnotherCustomer_IsNotIntact()
    {
        var lines = ThreeEntries(out _);
        Assert.False(UsageLedger.Load(lines, RandomNumberGenerator.GetBytes(32)).IsIntact);
    }

    [Fact]
    public void GarbageLine_IsNotIntact_AndDoesNotThrow()
    {
        var lines = ThreeEntries(out _);
        lines.Add("{ not json");
        Assert.False(UsageLedger.Load(lines, Key).IsIntact);
    }

    [Fact]
    public void AppendingToABrokenLedger_IsRefused()
    {
        var lines = ThreeEntries(out _);
        lines.RemoveAt(0);
        var broken = UsageLedger.Load(lines, Key);

        Assert.Throws<LicenseException>(() =>
            broken.Append(License, Guid.NewGuid(), "N-4", LicenseFixture.T0));
    }

    [Fact]
    public void Mirror_MatchesItsLedger()
    {
        ThreeEntries(out var ledger);
        var mirror = LedgerMirror.Of(ledger, Key);

        Assert.True(mirror.IsAuthentic(Key));
        Assert.True(mirror.IsConsistentWith(ledger));
    }

    /// <summary>
    /// حمله‌ای که آینه برایش ساخته شده: برگرداندن نسخه‌ی قدیمی دفتر — با توکن
    /// مصرف‌نشده‌ی بیشتر. خودِ دفتر قدیمی زنجیره‌ی سالمی دارد؛ فقط آینه می‌فهمد.
    /// </summary>
    [Fact]
    public void RolledBackLedger_IsCaughtByTheMirror()
    {
        var lines = ThreeEntries(out var ledger);
        var mirror = LedgerMirror.Of(ledger, Key);

        var older = UsageLedger.Load(lines.Take(1), Key);

        Assert.True(older.IsIntact);
        Assert.False(mirror.IsConsistentWith(older));
    }

    /// <summary>
    /// برنامه درست میان نوشتن دفتر و نوشتن آینه بسته شد: دفتر یک ردیف جلوتر است.
    /// این دستکاری نیست و نباید مشتری را قفل کند.
    /// </summary>
    [Fact]
    public void LedgerAheadOfMirror_IsConsistent()
    {
        var lines = ThreeEntries(out _);
        var mirrorOfTwo = LedgerMirror.Of(UsageLedger.Load(lines.Take(2), Key), Key);

        Assert.True(mirrorOfTwo.IsConsistentWith(UsageLedger.Load(lines, Key)));
    }

    [Fact]
    public void ForgedMirror_IsNotAuthentic()
    {
        ThreeEntries(out var ledger);
        var mirror = LedgerMirror.Of(ledger, Key) with { Count = 0, Head = UsageLedger.Genesis };
        Assert.False(mirror.IsAuthentic(Key));
    }

    [Fact]
    public void Clock_DetectsRollBack_ButToleratesSmallDrift()
    {
        var clock = ClockRecord.Create(LicenseFixture.T0, Key);

        Assert.False(clock.IsRolledBack(LicenseFixture.T0.AddMinutes(-30)));   // همگام‌سازی ساعت
        Assert.True(clock.IsRolledBack(LicenseFixture.T0.AddDays(-2)));        // عقب کشیدن عمدی
    }

    [Fact]
    public void Clock_NeverMovesBackwards()
    {
        var clock = ClockRecord.Create(LicenseFixture.T0, Key);

        Assert.Same(clock, clock.Advance(LicenseFixture.T0.AddDays(-1), Key));
        Assert.Equal(LicenseFixture.T0.AddDays(1), clock.Advance(LicenseFixture.T0.AddDays(1), Key).LastSeenUtc);
    }

    [Fact]
    public void ForgedClock_IsNotAuthentic()
    {
        var clock = ClockRecord.Create(LicenseFixture.T0, Key) with { LastSeenUtc = LicenseFixture.T0.AddYears(-1) };
        Assert.False(clock.IsAuthentic(Key));
    }
}
