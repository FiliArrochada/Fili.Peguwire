using System.Collections.Concurrent;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Material.Icons;

namespace Fili.Peguwire.Icons;

/// <summary>
/// A Material Design glyph as a <see cref="Geometry"/>, for a <c>PathIcon</c>'s <c>Data</c>:
/// <c>&lt;PathIcon Data="{icons:PeguIcon Cog}" /&gt;</c>.
/// </summary>
/// <remarks>
/// <para>
/// Drawn as a <c>PathIcon</c> rather than an icon control of its own, so the theme's icon classes
/// reach it: <c>small</c>, <c>medium</c> and <c>large</c> for the size, a colour class for the
/// colour, and the sizing a <c>Button.icon</c> gives the icon inside it. The path data comes from
/// the Material.Icons package, which carries no Avalonia code.
/// </para>
/// <para>
/// An icon never stands alone: every icon-only control also has a <c>ToolTip.Tip</c> and an
/// <c>AutomationProperties.Name</c> in words, and a state icon sits beside its word.
/// </para>
/// </remarks>
public sealed class PeguIconExtension : MarkupExtension
{
    public PeguIconExtension()
    {
    }

    public PeguIconExtension(MaterialIconKind kind) => Kind = kind;

    public MaterialIconKind Kind { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) => PeguIcons.Get(Kind);
}

/// <summary>The geometry behind <see cref="PeguIconExtension"/>, for code that picks a glyph.</summary>
public static class PeguIcons
{
    private static readonly ConcurrentDictionary<MaterialIconKind, Geometry> Cache = new();

    public static Geometry Get(MaterialIconKind kind) =>
        Cache.GetOrAdd(kind, static k => Geometry.Parse(MaterialIconDataProvider.GetData(k)));

    /// <summary>For a glyph a view model picks: <c>Data="{Binding Kind, Converter={x:Static icons:PeguIcons.KindToGeometry}}"</c>.</summary>
    public static readonly Avalonia.Data.Converters.IValueConverter KindToGeometry =
        new Avalonia.Data.Converters.FuncValueConverter<MaterialIconKind, Geometry>(Get);
}
