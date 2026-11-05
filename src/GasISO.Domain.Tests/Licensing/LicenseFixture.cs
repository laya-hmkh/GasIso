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
    public EmbeddedImage InspectorStamp { get; } = EmbeddedImage.FromBytes([4, 4, 2, 2], "inspector.png");

    public LicenseFixture()
    {
        PublicKey = ECDsa.Create();
        PublicKey.ImportSubjectPublicKeyInfo(IssuerKey.ExportSubjectPublicKeyInfo(), out _);
    }

    public const int Days = 30;
    public const int Quota = 50;

    /// <summary>نقش‌های پیش‌فرض صحنه: شرکتی که با بازرس کار می‌کند.</summary>
    public const LicenseRole CompanyRoles = LicenseRole.Company | LicenseRole.Inspector;

    public License NewLicense(
        DateTime? from = null, int days = Days, int quota = Quota,
        string? machineId = null, Guid? customerId = null,
        LicenseRole roles = CompanyRoles, string name = "شرکت آزمون") => new()
    {
        LicenseId = Guid.NewGuid(),
        CustomerId = customerId ?? CustomerId,
        CustomerName = name,
        CompanyCode = "117",
        MachineId = machineId ?? MachineId,
        ValidFromUtc = from ?? T0,
        ValidUntilUtc = (from ?? T0).AddDays(days),
        DrawingQuota = quota,
        Roles = roles,
        IssuedAtUtc = from ?? T0,
        Stamps = StampsFor(roles)
    };

    public List<LicensedStamp> StampsFor(LicenseRole roles)
    {
        var stamps = new List<LicensedStamp>();
        if (roles.HasFlag(LicenseRole.Company)) stamps.Add(new(StampHash.Of(CompanyStamp)!, StampKind.Company, "مهر"));
        if (roles.HasFlag(LicenseRole.Union)) stamps.Add(new(StampHash.Of(UnionStamp)!, StampKind.Union, "اتحادیه"));
        if (roles.HasFlag(LicenseRole.Inspector)) stamps.Add(new(StampHash.Of(InspectorStamp)!, StampKind.Inspector, "بازرس"));
        return stamps;
    }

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
        new(number, address, null, null, CompanyStamp, network);

    /// <summary>هویت سند درست پس از ثبت (و مهرهایی که روی آن زده شده).</summary>
    public DrawingIdentity Identity(DrawingRegistration r, string? inspectorDetails = null) =>
        new(r.DrawingNumber, r.OwnerAddress, null, null,
            CompanyStamp,
            r.EndorsementOf(StampKind.Union) is null ? null : UnionStamp,
            r.EndorsementOf(StampKind.Inspector) is null ? null : InspectorStamp,
            inspectorDetails ?? r.EndorsementOf(StampKind.Inspector)?.Details);

    /// <summary>
    /// طرف دیگری با رایانه، مشتری و لایسنس خودش — ولی همان برنامه (همان کلید
    /// عمومی و همان راز). مثلاً اتحادیه‌ای که فایل نقشه‌ی شرکت را می‌گیرد.
    /// </summary>
    public (OfflineLicenseAuthority Authority, Guid CustomerId) Party(
        LicenseRole roles, string name, int quota = Quota)
    {
        var machine = new MachineFingerprint("guid-" + name, "board-" + name, "cpu-" + name).Id;
        var customer = Guid.NewGuid();
        var authority = new OfflineLicenseAuthority(PublicKey, machine, new MemoryLicenseStore(), Secret);
        authority.Install(Sign(NewLicense(machineId: machine, customerId: customer, roles: roles,
                                          name: name, quota: quota)), T0);
        return (authority, customer);
    }

    public void Dispose()
    {
        IssuerKey.Dispose();
        PublicKey.Dispose();
    }
}
