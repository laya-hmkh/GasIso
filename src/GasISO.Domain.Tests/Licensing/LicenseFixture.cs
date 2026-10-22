using System.Security.Cryptography;
using GasISO.Domain.Geometry;
using GasISO.Domain.Licensing;
using GasISO.Domain.Model;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>مخزن لایسنس در حافظه — همان رفتار دیسک و رجیستری، بدون آن‌ها.</summary>
internal sealed class MemoryLicenseStore : ILicenseStore
{
    public string? License;
    public readonly Dictionary<Guid, List<string>> Ledgers = [];
    public readonly Dictionary<Guid, string> Mirrors = [];
    public readonly Dictionary<Guid, string> Clocks = [];

    public string? ReadLicense() => License;
    public void WriteLicense(string text) => License = text;

    public IReadOnlyList<string> ReadLedger(Guid c) =>
        Ledgers.TryGetValue(c, out var l) ? l.ToList() : [];

    public void AppendLedger(Guid c, string line)
    {
        if (!Ledgers.TryGetValue(c, out var l)) Ledgers[c] = l = [];
        l.Add(line);
    }

    public string? ReadMirror(Guid c) => Mirrors.GetValueOrDefault(c);
    public void WriteMirror(Guid c, string text) => Mirrors[c] = text;
    public string? ReadClock(Guid c) => Clocks.GetValueOrDefault(c);
    public void WriteClock(Guid c, string text) => Clocks[c] = text;
}

/// <summary>
/// صحنه‌ی آزمون لایسنس: یک صاحب نرم‌افزار با کلید خصوصی، یک دستگاه مشتری،
/// و مهرهای ثبت‌شده.
/// </summary>
internal sealed class LicenseFixture : IDisposable
{
    public static readonly DateTime T0 = new(2026, 10, 22, 8, 0, 0, DateTimeKind.Utc);

    public ECDsa IssuerKey { get; } = LicenseKeys.Generate();
    public ECDsa PublicKey { get; }
    public byte[] Secret { get; } = RandomNumberGenerator.GetBytes(32);
    public MemoryLicenseStore Store { get; } = new();

    public string MachineId { get; } = new MachineFingerprint("guid-A", "board-A", "cpu-A").Id;
    public Guid CustomerId { get; } = Guid.NewGuid();

    public EmbeddedImage CompanyStamp { get; } = EmbeddedImage.FromBytes([1, 2, 3, 4, 5], "company.png");
    public EmbeddedImage UnionStamp { get; } = EmbeddedImage.FromBytes([9, 8, 7, 6], "union.png");

    public LicenseFixture()
    {
        PublicKey = ECDsa.Create();
        PublicKey.ImportSubjectPublicKeyInfo(IssuerKey.ExportSubjectPublicKeyInfo(), out _);
    }

    public License NewLicense(
        DateTime? from = null, int days = Plans.MonthlyDays, int quota = Plans.MonthlyDrawings,
        string? machineId = null, Guid? customerId = null, bool withUnion = true) => new()
    {
        LicenseId = Guid.NewGuid(),
        CustomerId = customerId ?? CustomerId,
        CustomerName = "شرکت آزمون",
        CompanyCode = "117",
        MachineId = machineId ?? MachineId,
        ValidFromUtc = from ?? T0,
        ValidUntilUtc = (from ?? T0).AddDays(days),
        DrawingQuota = quota,
        IssuedAtUtc = from ?? T0,
        Stamps = withUnion
            ? [new(StampHash.Of(CompanyStamp)!, StampKind.Company, "مهر"),
               new(StampHash.Of(UnionStamp)!, StampKind.Union, "اتحادیه")]
            : [new(StampHash.Of(CompanyStamp)!, StampKind.Company, "مهر")]
    };

    public string Sign(License license) => LicenseCodec.Write(license, IssuerKey);

    public OfflineLicenseAuthority Authority(string? machineId = null) =>
        new(PublicKey, machineId ?? MachineId, Store, Secret);

    /// <summary>دستگاه با لایسنس فعال نصب‌شده.</summary>
    public OfflineLicenseAuthority Installed(License? license = null, DateTime? at = null)
    {
        var authority = Authority();
        authority.Install(Sign(license ?? NewLicense()), at ?? T0);
        return authority;
    }

    /// <summary>یک شبکه‌ی ساده: علمک → کنتور → n لوله‌ی پشت‌سرهم تا یک مصرف‌کننده.</summary>
    public static GasNetwork Network(int pipes = 4)
    {
        var net = new GasNetwork();
        var prev = net.AddNode(new Node { Kind = NodeKind.ServiceInlet, Position = Point3.Origin });
        for (int i = 1; i <= pipes; i++)
        {
            var next = net.AddNode(new Node
            {
                Position = Point3.Origin.Translate(IsoDirection.XPlus, i * 100),
                Kind = i == pipes ? NodeKind.Consumer : NodeKind.Junction,
                Consumer = i == pipes ? TestData.Consumer("GC") : null
            });
            net.AddPipe(prev, next);
            prev = next;
        }
        return net;
    }

    public RegistrationRequest Request(GasNetwork network, string number = "1405-0001",
                                       string address = "کرمانشاه، بلوار بهشتی") =>
        new(number, address, CompanyStamp, UnionStamp, network);

    public DrawingIdentity Identity(DrawingRegistration r) =>
        new(r.DrawingNumber, r.OwnerAddress, CompanyStamp,
            r.UnionStampSha256 is null ? null : UnionStamp);

    public void Dispose()
    {
        IssuerKey.Dispose();
        PublicKey.Dispose();
    }
}
