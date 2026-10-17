using System.Windows.Data;
using System.Windows.Markup;

namespace GasISO.App.Localization;

/// <summary>
/// افزونه‌ی نشانه‌گذاری برای متن‌های ترجمه‌شده در XAML:
/// <c>Header="{loc:Tr Menu.File}"</c>
/// </summary>
/// <remarks>
/// به‌جای مقدار ثابت، یک <see cref="Binding"/> به نمایه‌ی
/// <see cref="Loc.Current"/> برمی‌گرداند. به همین دلیل با تعویض زبان،
/// متن‌ها بدون راه‌اندازی مجدد به‌روز می‌شوند.
/// </remarks>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }

    public TrExtension(string key) => Key = key;

    /// <summary>کلید متن در فایل‌های زبان.</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = Loc.Current,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
