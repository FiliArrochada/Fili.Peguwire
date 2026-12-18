using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Fili.Peguwire.Icons;

/// <summary>
/// A language's flag country (<see cref="Translations.ITranslations.FlagCountry"/>: <c>gb</c>, <c>pt</c>) to its
/// bundled picture, <c>Assets/Flags/&lt;country&gt;.png</c>: flagcdn's public-domain 160 px PNGs, shipped with the
/// app rather than fetched, one per translation. Each is decoded once. A flag never stands alone: the language's
/// name is beside it, or in its tooltip and accessible name.
/// </summary>
public sealed class FlagConverter : IValueConverter
{
    public static FlagConverter Instance { get; } = new();

    static readonly ConcurrentDictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } country ? Flag(country) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();

    /// <summary>The flag of <paramref name="country"/>; null when the app has none (a test checks every language has one).</summary>
    public static Bitmap? Flag(string country) => Cache.GetOrAdd(country, c =>
    {
        var uri = Uri(c);
        return AssetLoader.Exists(uri) ? new Bitmap(AssetLoader.Open(uri)) : null;
    });

    /// <summary>Where <paramref name="country"/>'s flag is bundled.</summary>
    public static Uri Uri(string country) => new($"avares://Fili.Peguwire.GUI/Assets/Flags/{country.ToLowerInvariant()}.png");
}
