using System.Text;
using System.Text.Json;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// فایل لایسنس: امضا، تأیید، و ردِ هر چیزی که صاحب نرم‌افزار امضا نکرده.
/// </summary>
public class LicenseCodecTests
{
    [Fact]
    public void SignedLicense_RoundTrips()
    {
        using var f = new LicenseFixture();
        var original = f.NewLicense();

        var read = LicenseCodec.Read(f.Sign(original), f.PublicKey);

        Assert.Equal(original.LicenseId, read.LicenseId);
        Assert.Equal(original.CustomerId, read.CustomerId);
        Assert.Equal(original.MachineId, read.MachineId);
        Assert.Equal(original.ValidUntilUtc, read.ValidUntilUtc);
        Assert.Equal(original.DrawingQuota, read.DrawingQuota);
        Assert.Equal(2, read.Stamps.Count);
        Assert.Equal("شرکت آزمون", read.CustomerName);
    }

    /// <summary>
    /// مهم‌ترین تست این فایل: کاربر نمی‌تواند سهمیه یا تاریخ را در فایل عوض کند.
    /// </summary>
    [Fact]
    public void EditedPayload_IsRejected()
    {
        using var f = new LicenseFixture();
        var envelope = JsonSerializer.Deserialize<JsonElement>(f.Sign(f.NewLicense(quota: 50)));

        // سهمیه‌ی ۵۰ را در محتوای امضاشده به ۵۰۰۰ تغییر می‌دهیم، امضا دست نمی‌خورد.
        var payload = Encoding.UTF8.GetString(Convert.FromBase64String(envelope.GetProperty("payload").GetString()!));
        Assert.Contains("\"drawingQuota\": 50", payload);
        var forged = payload.Replace("\"drawingQuota\": 50", "\"drawingQuota\": 5000");

        var tampered = JsonSerializer.Serialize(new
        {
            payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(forged)),
            signature = envelope.GetProperty("signature").GetString(),
            keyId = envelope.GetProperty("keyId").GetString()
        });

        var ex = Assert.Throws<LicenseException>(() => LicenseCodec.Read(tampered, f.PublicKey));
        Assert.Contains("امضا", ex.Message);
    }

    /// <summary>لایسنسی که با کلید دیگری امضا شده — مثلاً کلید خودساخته‌ی کرکر.</summary>
    [Fact]
    public void LicenseSignedWithAnotherKey_IsRejected()
    {
        using var f = new LicenseFixture();
        using var forger = LicenseKeys.Generate();

        var forged = LicenseCodec.Write(f.NewLicense(quota: 9999), forger);

        var ex = Assert.Throws<LicenseException>(() => LicenseCodec.Read(forged, f.PublicKey));
        Assert.Contains("صادر نشده", ex.Message);
    }

    /// <summary>
    /// کرکر کلید خودش را می‌سازد ولی شناسه‌ی کلید اصلی را جعل می‌کند. امضا باز هم
    /// نمی‌خواند — شناسه‌ی کلید فقط برای پیام بهتر است، نه برای امنیت.
    /// </summary>
    [Fact]
    public void ForgedKeyIdDoesNotHelp()
    {
        using var f = new LicenseFixture();
        using var forger = LicenseKeys.Generate();

        var envelope = JsonSerializer.Deserialize<JsonElement>(LicenseCodec.Write(f.NewLicense(), forger));
        var withRealKeyId = JsonSerializer.Serialize(new
        {
            payload = envelope.GetProperty("payload").GetString(),
            signature = envelope.GetProperty("signature").GetString(),
            keyId = LicenseKeys.KeyIdOf(f.PublicKey)
        });

        var ex = Assert.Throws<LicenseException>(() => LicenseCodec.Read(withRealKeyId, f.PublicKey));
        Assert.Contains("امضا", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"payload\":\"!!!\",\"signature\":\"???\",\"keyId\":\"x\"}")]
    public void GarbageFiles_GiveAUserMessage_NotACrash(string text)
    {
        using var f = new LicenseFixture();
        Assert.Throws<LicenseException>(() => LicenseCodec.Read(text, f.PublicKey));
    }

    [Fact]
    public void MoreThanAHundredStamps_IsRefusedAtIssue()
    {
        using var f = new LicenseFixture();
        var license = f.NewLicense(roles: LicenseRole.Company);
        license.Stamps.Clear();
        for (int i = 0; i <= License.MaxStamps; i++)
            license.Stamps.Add(new(i.ToString("x64"), StampKind.Company));

        Assert.Equal(License.MaxStamps + 1, license.Stamps.Count);
        var ex = Assert.Throws<LicenseException>(() => f.Sign(license));
        Assert.Contains("100", ex.Message);
    }

    [Fact]
    public void ExactlyAHundredStamps_IsAllowed()
    {
        using var f = new LicenseFixture();
        var license = f.NewLicense(roles: LicenseRole.Company);
        license.Stamps.Clear();
        for (int i = 0; i < License.MaxStamps; i++)
            license.Stamps.Add(new(i.ToString("x64"), StampKind.Company));

        var read = LicenseCodec.Read(f.Sign(license), f.PublicKey);
        Assert.Equal(License.MaxStamps, read.Stamps.Count);
    }

    [Fact]
    public void InvalidLicenses_AreRefusedAtIssue()
    {
        using var f = new LicenseFixture();

        Assert.Throws<LicenseException>(() => f.Sign(f.NewLicense(quota: 0)));
        Assert.Throws<LicenseException>(() => f.Sign(f.NewLicense(days: 0)));
        Assert.Throws<LicenseException>(() => f.Sign(f.NewLicense(machineId: " ")));

        var badHash = f.NewLicense();
        badHash.Stamps.Add(new("not-a-hash", StampKind.Company));
        Assert.Throws<LicenseException>(() => f.Sign(badHash));

        var duplicate = f.NewLicense();
        duplicate.Stamps.Add(duplicate.Stamps[0]);
        Assert.Throws<LicenseException>(() => f.Sign(duplicate));
    }

    [Fact]
    public void StampAllowance_ChecksKindToo()
    {
        using var f = new LicenseFixture();
        var license = f.NewLicense();
        var company = StampHash.Of(f.CompanyStamp);

        Assert.True(license.AllowsStamp(company, StampKind.Company));
        // مهر شرکت به‌جای مهر اتحادیه پذیرفته نمی‌شود.
        Assert.False(license.AllowsStamp(company, StampKind.Union));
        Assert.False(license.AllowsStamp(null, StampKind.Company));
    }

    [Fact]
    public void StampHash_IsStableAndIgnoresFileName()
    {
        var a = EmbeddedImage.FromBytes([1, 2, 3], "a.png");
        var b = EmbeddedImage.FromBytes([1, 2, 3], "b.jpg");
        var c = EmbeddedImage.FromBytes([1, 2, 4], "a.png");

        Assert.Equal(StampHash.Of(a), StampHash.Of(b));
        Assert.NotEqual(StampHash.Of(a), StampHash.Of(c));
        Assert.Null(StampHash.Of(new EmbeddedImage()));
        Assert.Matches("^[0-9a-f]{64}$", StampHash.Of(a)!);
    }

    [Fact]
    public void ActivationRequest_RoundTrips()
    {
        using var f = new LicenseFixture();
        var request = new ActivationRequest
        {
            MachineId = f.MachineId,
            CustomerName = "شرکت آزمون",
            CustomerId = f.CustomerId,
            Stamps = f.NewLicense().Stamps,
            RequestedAtUtc = LicenseFixture.T0
        };

        var read = LicenseCodec.ReadRequest(LicenseCodec.WriteRequest(request));

        Assert.Equal(f.MachineId, read.MachineId);
        Assert.Equal(f.CustomerId, read.CustomerId);
        Assert.Equal(2, read.Stamps.Count);
    }

    [Fact]
    public void ActivationRequest_WithoutMachineId_IsRejected()
    {
        Assert.Throws<LicenseException>(() =>
            LicenseCodec.ReadRequest(LicenseCodec.WriteRequest(new ActivationRequest())));
    }
}
