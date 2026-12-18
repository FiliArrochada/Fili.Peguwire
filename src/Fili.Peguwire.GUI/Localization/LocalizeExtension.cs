using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace Fili.Peguwire.Localization;

/// <summary>Binds a property to one string in the current language: <c>Text="{loc:Localize Main_Settings}"</c>.</summary>
/// <remarks>
/// Shorthand for <c>{Binding Current.Main_Settings, Source={x:Static loc:Localizer.Instance}}</c>. The
/// key is a string, so a typo is not a compile error: <c>LocalizationTests</c> reads every view and
/// fails on a key <c>IMessages</c> does not have.
/// </remarks>
public sealed class LocalizeExtension : MarkupExtension
{
    public LocalizeExtension()
    {
    }

    public LocalizeExtension(string key) => Key = key;

    /// <summary>A member of <c>IMessages</c>, such as <c>Main_Settings</c>.</summary>
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"Current.{Key}") { Source = Localizer.Instance, Mode = BindingMode.OneWay };
}
