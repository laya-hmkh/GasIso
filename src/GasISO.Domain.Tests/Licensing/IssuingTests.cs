using GasISO.Domain.Licensing;
using GasISO.Issuing;
using Xunit;

namespace GasISO.Domain.Tests.Licensing;

/// <summary>
/// هسته‌ی صدور: ساخت لایسنس از درخواست، الگوها، سابقه و «مثل خرید قبلی».
/// </summary>
public class IssuingTests : IDisposable
{
    private static readonly DateTime T0 = LicenseFixture.T0;
    private readonly LicenseFixture _f = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"gasiso-issuer-{Guid.NewGuid():N}");

    public void Dispose()
    {
        _f.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>درخواست شرکتی که هر سه نوع مهر را فرستاده.</summary>
    private ActivationRequest Request(LicenseRole asked = LicenseRole.Company | LicenseRole.Inspector,
                                      Guid? customer = null) => new()
    {
        MachineId = _f.MachineId,
        CustomerName = "شرکت آزمون",
        CompanyCode = "117",
        Roles = asked,
        CustomerId = customer,
        Stamps = _f.StampsFor(LicenseRole.Company | LicenseRole.Union | LicenseRole.Inspector),
        RequestedAtUtc = T0
    };

    private static IssueSpec Spec(LicenseRole roles, ActivationRequest request, int days = 30, int tokens = 50) =>
        new(T0.ToLocalTime().Date, days, tokens, roles, Prefill.StampsFor(request, roles));

    [Fact]
    public void Build_KeepsOnlyTheStampsOfTheChosenRoles()
    {
        var request = Request();
        var license = Issuer.Build(request, Spec(LicenseRole.Union, request) with { Stamps = request.Stamps }, T0);

        Assert.Equal(LicenseRole.Union, license.Roles);
        Assert.All(license.Stamps, s => Assert.Equal(StampKind.Union, s.Kind));
        // و امضا و خواندن دوباره‌اش سالم است.
        Assert.Equal(LicenseRole.Union, LicenseCodec.Read(_f.Sign(license), _f.PublicKey).Roles);
    }

    /// <summary>نقش بی‌مهر صادر می‌شود (۱۴۰۵/۰۸/۱۵) — مهرش با تمدید می‌آید.</summary>
    [Fact]
    public void Build_AcceptsARoleWhoseStampIsNotInTheRequest()
    {
        var request = Request();
        request.Stamps.RemoveAll(s => s.Kind == StampKind.Inspector);

        var license = Issuer.Build(request, Spec(LicenseRole.Company | LicenseRole.Inspector, request), T0);
        var read = LicenseCodec.Read(_f.Sign(license), _f.PublicKey);
        Assert.True(read.HasRole(LicenseRole.Inspector));
        Assert.Empty(read.StampsOf(StampKind.Inspector));
    }

    /// <summary>
    /// کسی که برای چند شرکت و چند بازرس کار می‌کند: همه‌ی مهرهایشان در لایسنس؛
    /// اتحادیه فقط یکی (کارفرما، ۱۴۰۵/۰۸/۱۶).
    /// </summary>
    [Fact]
    public void Build_TakesManyCompanyAndInspectorStamps_ButOneUnionStamp()
    {
        var request = Request(LicenseRole.Company | LicenseRole.Inspector | LicenseRole.Union);
        request.Stamps.Add(new(new string('a', 64), StampKind.Company, "شرکت دوم"));
        request.Stamps.Add(new(new string('b', 64), StampKind.Inspector, "بازرس دوم"));
        request.Stamps.Add(new(new string('c', 64), StampKind.Union, "اتحادیه‌ی دوم"));
        var all = LicenseRole.Company | LicenseRole.Inspector | LicenseRole.Union;

        var spec = Spec(all, request);
        Assert.Single(spec.Stamps, s => s.Kind == StampKind.Union);

        var license = Issuer.Build(request, spec, T0);
        Assert.Equal(2, license.StampsOf(StampKind.Company).Count());
        Assert.Equal(2, license.StampsOf(StampKind.Inspector).Count());
        Assert.Single(license.StampsOf(StampKind.Union));

        Assert.Contains("اتحادیه فقط یک مهر", Assert.Throws<LicenseException>(() =>
            Issuer.Build(request, spec with { Stamps = request.Stamps }, T0)).Message);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(30, 0)]
    [InlineData(30, 20000)]
    public void Build_RefusesUnreasonableNumbers(int days, int tokens)
    {
        var request = Request();
        Assert.Throws<LicenseException>(() =>
            Issuer.Build(request, Spec(LicenseRole.Company, request, days, tokens), T0));
    }

    [Fact]
    public void Build_KindAndCustomer_ForNewRenewalAndTransfer()
    {
        var fresh = Issuer.Build(Request(), Spec(LicenseRole.Company, Request()), T0);
        Assert.NotEqual(Guid.Empty, fresh.CustomerId);
        Assert.Equal(IssueKind.New, Issuer.KindOf(Request(), null));

        var known = Guid.NewGuid();
        var renewal = Issuer.Build(Request(customer: known), Spec(LicenseRole.Company, Request()), T0);
        Assert.Equal(known, renewal.CustomerId);
        Assert.Equal(IssueKind.Renewal, Issuer.KindOf(Request(customer: known), null));

        var moved = Issuer.Build(Request(), Spec(LicenseRole.Company, Request()) with { TransferTo = known }, T0);
        Assert.Equal(known, moved.CustomerId);
        Assert.Equal(IssueKind.Transfer, Issuer.KindOf(Request(), known));
    }

    [Fact]
    public void Templates_DefaultThenSaveAndLoad()
    {
        var data = new IssuerData(_folder);
        Assert.Equal(IssuerData.Default, Assert.Single(data.LoadTemplates()));

        var mine = new IssueTemplate("اتحادیه‌ی سالانه", 365, 1000, LicenseRole.Union);
        data.SaveTemplates([IssuerData.Default, mine]);

        var loaded = new IssuerData(_folder).LoadTemplates();
        Assert.Equal(2, loaded.Count);
        Assert.Equal(mine, loaded[1]);
    }

    [Fact]
    public void Templates_RejectDuplicatesAndEmptyRoles()
    {
        var data = new IssuerData(_folder);
        Assert.Throws<LicenseException>(() => data.SaveTemplates([IssuerData.Default, IssuerData.Default]));
        Assert.Throws<LicenseException>(() => data.SaveTemplates([new IssueTemplate("بی‌نقش", 30, 5, LicenseRole.None)]));
    }

    /// <summary>
    /// مشتری تکراری: «مثل خرید قبلی» همان مدت، توکن و نقش‌ها را می‌دهد و شروع را
    /// به فردای پایان لایسنس قبلی می‌برد تا روزهای خریده‌شده نسوزند.
    /// </summary>
    [Fact]
    public void LikeLast_RepeatsThePreviousPurchase()
    {
        var data = new IssuerData(_folder);
        var request = Request();
        var first = Issuer.Build(request, Spec(LicenseRole.Company | LicenseRole.Inspector, request, 90, 120), T0);
        data.Record(first, IssueKind.New, 90, "سه‌ماهه", "a.gisolic");

        var renewalRequest = Request(customer: first.CustomerId);
        var last = data.LastFor(first.CustomerId)!;
        var spec = Prefill.FromLast(renewalRequest, last, T0.AddDays(80));

        Assert.Equal(90, spec.Days);
        Assert.Equal(120, spec.Tokens);
        Assert.Equal(LicenseRole.Company | LicenseRole.Inspector, spec.Roles);
        Assert.Equal(first.ValidUntilUtc.ToLocalTime().Date, spec.StartLocal);
        Assert.DoesNotContain(spec.Stamps, s => s.Kind == StampKind.Union);

        var second = Issuer.Build(renewalRequest, spec, T0.AddDays(80));
        Assert.Equal(first.CustomerId, second.CustomerId);
    }

    [Fact]
    public void History_ListsEachCustomerOnceWithTheLatestLicense()
    {
        var data = new IssuerData(_folder);
        var a = Issuer.Build(Request(), Spec(LicenseRole.Company, Request()), T0);
        data.Record(a, IssueKind.New, 30, null, null);
        var a2 = Issuer.Build(Request(customer: a.CustomerId), Spec(LicenseRole.Company, Request(), 60, 70), T0.AddDays(30));
        data.Record(a2, IssueKind.Renewal, 60, null, null);
        var b = Issuer.Build(Request(), Spec(LicenseRole.Union, Request()), T0.AddDays(1));
        data.Record(b, IssueKind.New, 30, null, null);

        var customers = data.Customers();
        Assert.Equal(2, customers.Count);
        Assert.Equal(70, customers.Single(c => c.CustomerId == a.CustomerId).Tokens);
        Assert.True(File.Exists(Path.Combine(_folder, IssuerData.CsvName)));
        Assert.Equal(4, File.ReadAllLines(Path.Combine(_folder, IssuerData.CsvName)).Length);
    }

    [Fact]
    public void SuggestedStart_IsTodayWhenThePreviousLicenseHasEnded()
    {
        var ended = new IssueRecord { ValidUntilUtc = T0.AddDays(-1) };
        Assert.Equal(T0.ToLocalTime().Date, Prefill.SuggestedStart(ended, T0));
        Assert.Equal(T0.ToLocalTime().Date, Prefill.SuggestedStart(null, T0));
    }

    /// <summary>
    /// انتقال به رایانه‌ی تازه از امروز شروع می‌شود، حتی اگر لایسنس قبلی هنوز روز
    /// دارد — مشتری همین حالا روی رایانه‌ی تازه کار دارد.
    /// </summary>
    [Fact]
    public void Transfer_StartsTodayEvenWhenThePreviousLicenseIsStillRunning()
    {
        var data = new IssuerData(_folder);
        var request = Request();
        var first = Issuer.Build(request, Spec(LicenseRole.Company, request, 90, 120), T0);
        data.Record(first, IssueKind.New, 90, null, "a.gisolic");
        var last = data.LastFor(first.CustomerId)!;

        var newPc = Request();
        var now = T0.AddDays(10);
        var likeLast = Prefill.FromLast(newPc, last, now, transferTo: first.CustomerId);
        var fromTemplate = Prefill.FromTemplate(newPc, IssuerData.Default, last, now, transferTo: first.CustomerId);

        Assert.Equal(now.ToLocalTime().Date, likeLast.StartLocal);
        Assert.Equal(now.ToLocalTime().Date, fromTemplate.StartLocal);
        Assert.Equal(first.CustomerId, Issuer.Build(newPc, likeLast, now).CustomerId);
    }

    [Theory]
    [InlineData("1405/08/14")]
    [InlineData("۱۴۰۵/۰۸/۱۴")]
    [InlineData("1405-8-14")]
    [InlineData("05/08/14")]
    public void ParseJalali_ReadsCommonForms(string text)
    {
        var day = Issuer.ParseJalali(text);
        Assert.NotNull(day);
        Assert.Equal("1405/08/14", Issuer.JalaliDate(day.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1405/13/01")]
    [InlineData("1405/07/31")]
    [InlineData("فردا")]
    public void ParseJalali_RejectsWhatIsNotADate(string text) => Assert.Null(Issuer.ParseJalali(text));

    [Fact]
    public void RequestedRoles_FallBackToTheStampKinds()
    {
        var asked = Request(LicenseRole.Union);
        Assert.Equal(LicenseRole.Union, Prefill.RequestedRoles(asked));

        var silent = Request(LicenseRole.None);
        Assert.Equal(LicenseRole.Company | LicenseRole.Union | LicenseRole.Inspector, Prefill.RequestedRoles(silent));
    }
}
