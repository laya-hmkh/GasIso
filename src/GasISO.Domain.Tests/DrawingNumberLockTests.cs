using GasISO.Domain.Model;
using GasISO.Domain.Persistence;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// قفل شماره‌ی نقشه پس از گرفتن خروجی PDF.
/// </summary>
/// <remarks>
/// از لحظه‌ی خروجی، نسخه‌ی کاغذی در دست ناظر و شرکت گاز است و کد QR روی همان
/// برگه همین شماره را حمل می‌کند. عوض شدن بعدی‌اش یعنی فایل و برگه‌ی
/// تحویل‌شده یکی نیستند — روی سندی که مهر و امضا می‌شود، تناقض.
/// <para>
/// قفل <b>راه برگشت دارد</b>؛ باز کردنش در رابط کاربری با تأیید صریح و پیام
/// هشدار انجام می‌شود. اینجا فقط ماندگاری وضعیت در فایل نقشه سنجیده می‌شود.
/// </para>
/// </remarks>
public class DrawingNumberLockTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"gasiso-lock-{Guid.NewGuid():N}.giso");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    private ProjectMetadata RoundTrip(ProjectMetadata meta)
    {
        GisoFile.Save(_path, new GisoDocument { Metadata = meta });
        return GisoFile.Load(_path, TestData.Table.Sizes).Metadata;
    }

    /// <summary>نقشه‌ی تازه قفل نیست.</summary>
    [Fact]
    public void NewDrawing_IsUnlocked() =>
        Assert.False(new ProjectMetadata().DrawingNumberLocked);

    /// <summary>
    /// قفل باید در فایل بماند، وگرنه بستن و باز کردن برنامه آن را دور می‌زد.
    /// </summary>
    [Fact]
    public void Lock_SurvivesSaveAndLoad()
    {
        var loaded = RoundTrip(new ProjectMetadata
        { DrawingNumber = "۳۱۰۱۲", DrawingNumberLocked = true });

        Assert.True(loaded.DrawingNumberLocked);
        Assert.Equal("۳۱۰۱۲", loaded.DrawingNumber);
    }

    /// <summary>نقشه‌ی قدیمی که این کلید را ندارد، باز باز می‌شود.</summary>
    [Fact]
    public void OlderDrawingWithoutTheKey_LoadsUnlocked() =>
        Assert.False(RoundTrip(new ProjectMetadata { DrawingNumber = "۹۹" })
                     .DrawingNumberLocked);

    /// <summary>باز کردن قفل هم باید بماند، وگرنه دفعه‌ی بعد دوباره قفل به نظر می‌رسید.</summary>
    [Fact]
    public void Unlock_SurvivesSaveAndLoad() =>
        Assert.False(RoundTrip(new ProjectMetadata
        { DrawingNumber = "۳۱۰۱۲", DrawingNumberLocked = false }).DrawingNumberLocked);

    /// <summary>
    /// قفل، محتوای کد QR را عوض نمی‌کند — فقط جلوی تغییرش را می‌گیرد.
    /// </summary>
    [Fact]
    public void Lock_DoesNotChangeTheQrPayload()
    {
        var meta = new ProjectMetadata { DrawingNumber = "۳۱۰۱۲" };
        var before = meta.DrawingCodePayload();

        meta.DrawingNumberLocked = true;

        Assert.Equal(before, meta.DrawingCodePayload());
    }
}
