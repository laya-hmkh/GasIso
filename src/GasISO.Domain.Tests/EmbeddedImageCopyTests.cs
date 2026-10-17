using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// <see cref="EmbeddedImage.Copy"/> — پایه‌ی «انصراف واقعاً برمی‌گرداند».
/// </summary>
/// <remarks>
/// دیالوگ‌های مشخصات پروژه و مجری تصویر را مستقیم روی شیء داخل سند می‌نوشتند.
/// انتخاب یا حذف یک مهر با «انصراف» برنمی‌گشت، و چون علامت «ذخیره‌نشده» فقط در
/// <c>OnOk</c> گذاشته می‌شد، برنامه بدون هشدار بسته می‌شد و تغییر بی‌صدا از بین
/// می‌رفت. حالا دیالوگ‌ها روی کپی کار می‌کنند.
/// </remarks>
public class EmbeddedImageCopyTests
{
    private static EmbeddedImage Sample() =>
        EmbeddedImage.FromBytes([1, 2, 3, 4], "stamp.png");

    [Fact]
    public void Copy_CarriesTheSameContent()
    {
        var original = Sample();

        var copy = original.Copy();

        Assert.Equal(original.FileName, copy.FileName);
        Assert.Equal(original.Data, copy.Data);
        Assert.False(copy.IsEmpty);
    }

    [Fact]
    public void Copy_IsADifferentObject()
    {
        var original = Sample();

        Assert.NotSame(original, original.Copy());
    }

    /// <summary>هسته‌ی ماجرا: ویرایش کپی نباید به اصل برسد — یعنی «انصراف».</summary>
    [Fact]
    public void EditingTheCopy_LeavesTheOriginalUntouched()
    {
        var original = Sample();
        var working = original.Copy();

        working.Data = [9, 9];
        working.FileName = "other.jpg";

        Assert.Equal([1, 2, 3, 4], original.Data);
        Assert.Equal("stamp.png", original.FileName);
    }

    /// <summary>حذف روی کپی هم نباید اصل را خالی کند.</summary>
    [Fact]
    public void ClearingTheCopy_LeavesTheOriginalUntouched()
    {
        var original = Sample();
        var working = original.Copy();

        working.Data = null;
        working.FileName = null;

        Assert.True(working.IsEmpty);
        Assert.False(original.IsEmpty);
    }

    [Fact]
    public void Copy_OfAnEmptyImage_IsStillEmpty()
    {
        var copy = new EmbeddedImage().Copy();

        Assert.True(copy.IsEmpty);
        Assert.Null(copy.FileName);
    }

    /// <summary>
    /// رکورد دفترچه‌ی مجری نباید مهرش را با مشخصات نقشه‌ی جاری به اشتراک بگذارد.
    /// </summary>
    /// <remarks>
    /// <c>ContractorDialog.Clone</c> فیلدهای متنی را کپی می‌کرد ولی
    /// <c>Stamp = c.Stamp</c> فقط ارجاع را می‌برد. توضیح خودِ متد می‌گفت «اگر
    /// خودِ شیء ذخیره شود، ویرایش بعدی بی‌سروصدا رکورد دفترچه را هم عوض می‌کند» —
    /// که برای متن‌ها رعایت شده بود و برای مهر نه.
    /// </remarks>
    [Fact]
    public void ContractorDirectoryEntry_DoesNotShareItsStampWithTheLiveInfo()
    {
        var live = new ContractorInfo { CompanyCode = "11", CompanyName = "شرکت الف" };
        live.Stamp.Data = [1, 2, 3];

        var directory = new ContractorDirectory();
        directory.Save(new ContractorInfo
        {
            CompanyCode = live.CompanyCode,
            CompanyName = live.CompanyName,
            Stamp = live.Stamp.Copy()
        });

        // کاربر بعداً مهر همین نقشه را عوض می‌کند
        live.Stamp.Data = [7, 7, 7];

        Assert.Equal([1, 2, 3], directory.Find("11")!.Stamp.Data);
    }
}
