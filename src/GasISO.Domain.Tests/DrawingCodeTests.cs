using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// کد QR شماره‌ی نقشه — فیلد ۲۲، گوشه‌ی ناحیه‌ی ایزومتریک.
/// </summary>
/// <remarks>
/// ناظر و شرکت گاز برگه‌ی کاغذی در دست دارند؛ اسکن کد، شماره را بدون تایپ
/// دستی تحویل می‌دهد.
/// <para>
/// <b>چرا محتوا خودِ شماره است و نه لینک:</b> لینک به سامانه‌ی استعلام مفیدتر
/// بود، ولی چنین سروری هنوز وجود ندارد و کدی که به هیچ‌جا نمی‌رسد بدتر از
/// نبودنش است. این تست‌ها همان تصمیم را قفل می‌کنند.
/// </para>
/// </remarks>
public class DrawingCodeTests
{
    [Fact]
    public void Payload_IsTheDrawingNumberItself()
    {
        var meta = new ProjectMetadata { DrawingNumber = "1405-1234" };

        Assert.Equal("1405-1234", meta.DrawingCodePayload());
    }

    /// <summary>
    /// بدون شماره، کدی ساخته نمی‌شود.
    /// </summary>
    /// <remarks>
    /// همان قاعده‌ی <c>SiteLocation.QrPayload</c> که بدون مختصات <c>null</c>
    /// می‌دهد: کد خالی روی برگه، فضایی می‌گیرد که چیزی در آن نیست و خواننده را
    /// دنبال اطلاعاتی می‌فرستد که وجود ندارد. رندرر با دیدن <c>null</c> اصلاً
    /// فضا رزرو نمی‌کند و ناحیه‌ی ترسیم کامل می‌ماند.
    /// </remarks>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WithoutADrawingNumber_ThereIsNoCode(string? number)
    {
        Assert.Null(new ProjectMetadata { DrawingNumber = number }.DrawingCodePayload());
    }

    /// <summary>فاصله‌های اضافه نباید وارد کد شوند.</summary>
    /// <remarks>
    /// اسکنر عیناً همان بایت‌ها را تحویل می‌دهد؛ فاصله‌ی اول و آخر هنگام
    /// جای‌گذاری در سامانه‌ی شرکت گاز دردسر می‌شود.
    /// </remarks>
    [Fact]
    public void SurroundingSpace_IsTrimmedOut()
    {
        var meta = new ProjectMetadata { DrawingNumber = "  1405-1234  " };

        Assert.Equal("1405-1234", meta.DrawingCodePayload());
    }

    /// <summary>
    /// محتوا نباید نشانی وب باشد.
    /// </summary>
    /// <remarks>
    /// نگهبان صریحِ تصمیم: تا وقتی سامانه‌ی استعلام ساخته نشده، کد نباید لینک
    /// شود. رندرر PDF فقط برای محتوای <c>http(s)</c> پیوند قابل‌کلیک می‌سازد،
    /// پس اگر روزی کسی اینجا لینک بگذارد، برگه هم بی‌صدا پیوند می‌گیرد — و اگر
    /// آن سرور بالا نیامده باشد، کلیک به جایی نمی‌رسد.
    /// </remarks>
    [Fact]
    public void Payload_IsNotAWebLinkYet()
    {
        var payload = new ProjectMetadata { DrawingNumber = "1405-1234" }.DrawingCodePayload();

        Assert.NotNull(payload);
        Assert.DoesNotContain("http", payload, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// شماره‌ی فارسی هم دست‌نخورده منتقل می‌شود.
    /// </summary>
    /// <remarks>
    /// کاربر ممکن است شماره را با ارقام فارسی بنویسد. تبدیلش به لاتین وسوسه‌کننده
    /// است ولی اشتباه: کد باید <b>عیناً</b> همان چیزی را بدهد که روی برگه چاپ
    /// شده، وگرنه اسکن و چشم دو جواب متفاوت می‌دهند.
    /// </remarks>
    [Fact]
    public void PersianDigits_ArePassedThroughUnchanged()
    {
        var meta = new ProjectMetadata { DrawingNumber = "۱۴۰۵-۱۲۳۴" };

        Assert.Equal("۱۴۰۵-۱۲۳۴", meta.DrawingCodePayload());
    }

    /// <summary>
    /// کد از شماره می‌آید، نه از چیز دیگری.
    /// </summary>
    /// <remarks>
    /// اگر روزی کسی تاریخ یا متراژ را هم به بسته اضافه کند، همان اعداد دو بار
    /// روی یک برگه می‌نشینند و می‌توانند با هم تناقض پیدا کنند — خلاف قاعده‌ای
    /// که جدول ظرفیت چاپی هم بر پایه‌ی آن ساخته شده.
    /// </remarks>
    [Fact]
    public void OtherProjectFields_DoNotLeakIntoTheCode()
    {
        var meta = new ProjectMetadata
        {
            DrawingNumber = "77",
            OwnerName = "مالک آزمون",
            ApprovalDate = "1405/06/08",
            BankReceiptNumber = "9911",
            FloorCount = 3
        };

        Assert.Equal("77", meta.DrawingCodePayload());
    }
}
