using System.Windows;

namespace GasISO.App;

/// <summary>
/// پیام‌های برنامه — همان <see cref="MessageBox"/>، با چیدمان درست برای فارسی.
/// </summary>
/// <remarks>
/// پنجره‌ی پیام ویندوز بی‌پرچم، متن را چپ‌به‌راست می‌چیند: نقطه‌ی پایان جمله‌ی
/// فارسی به ابتدای سطر می‌پرید («.با پشتیبانی تماس بگیرید»)، علامت‌ها جابه‌جا
/// می‌شدند و متن چپ‌چین بود. پرچم‌های <c>RtlReading</c> و <c>RightAlign</c> این را
/// درست می‌کنند. فقط وقتی متن فارسی است اعمال می‌شوند تا پیام انگلیسی دست نخورد.
/// <para>همه‌ی پیام‌های برنامه باید از این‌جا بگذرند، نه از <c>MessageBox.Show</c>.</para>
/// </remarks>
public static class Msg
{
    public static MessageBoxResult Show(string? text, string caption = "",
        MessageBoxButton button = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.None,
        MessageBoxResult defaultResult = MessageBoxResult.None)
    {
        text ??= "";
        var options = IsRightToLeft(text) || IsRightToLeft(caption)
            ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign
            : MessageBoxOptions.None;
        return MessageBox.Show(text, caption, button, icon, defaultResult, options);
    }

    /// <summary>آیا متن حرف فارسی/عربی دارد؟</summary>
    private static bool IsRightToLeft(string text) =>
        text.Any(c => c is >= '؀' and <= 'ۿ' or >= 'ﭐ' and <= '﻿');
}
