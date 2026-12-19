using Avalonia.Media;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// A palette swap for a sheet (design 23 G12: a look picked in Settings): each listed colour
/// becomes another, every other pixel is left as drawn, so the outline, faces and eyes never change. <see cref="Key"/>
/// is the word kept in settings, frozen once published.
/// </summary>
public sealed record SpriteDye(string Key, IReadOnlyDictionary<Color, Color> Swaps);

/// <summary>
/// The looks a person can pick, as dyes over the CC0 sheets (modifying them is allowed): the shepherd's shirt (Mini
/// World's farmer is a template whose shirt is undyed grey). Looks only: no dye means anything, and none is said to a
/// screen reader.
/// </summary>
public static class PastureDyes
{
    /// <summary>The farmer template's undyed shirt and trousers, lightest first.</summary>
    static readonly Color[] Shirt =
    [
        Color.FromRgb(244, 244, 244), Color.FromRgb(198, 198, 198), Color.FromRgb(177, 177, 177),
        Color.FromRgb(166, 166, 166), Color.FromRgb(129, 129, 129),
    ];

    static SpriteDye Dye(string key, Color[] from, params Color[] to) =>
        new(key, from.Zip(to).ToDictionary(p => p.First, p => p.Second));

    /// <summary>The shirts besides the template's undyed one, in the order the house offers them.</summary>
    public static IReadOnlyList<SpriteDye> Shirts { get; } =
    [
        Dye("blue", Shirt, Color.FromRgb(140, 176, 232), Color.FromRgb(84, 122, 196), Color.FromRgb(72, 106, 176), Color.FromRgb(62, 92, 158), Color.FromRgb(44, 64, 116)),
        Dye("red", Shirt, Color.FromRgb(236, 140, 128), Color.FromRgb(196, 72, 60), Color.FromRgb(176, 62, 52), Color.FromRgb(158, 54, 46), Color.FromRgb(114, 38, 34)),
        Dye("green", Shirt, Color.FromRgb(150, 210, 132), Color.FromRgb(86, 152, 74), Color.FromRgb(74, 134, 64), Color.FromRgb(64, 118, 56), Color.FromRgb(44, 84, 40)),
        Dye("brown", Shirt, Color.FromRgb(214, 172, 128), Color.FromRgb(156, 108, 68), Color.FromRgb(138, 94, 58), Color.FromRgb(124, 84, 52), Color.FromRgb(88, 58, 36)),
    ];

    /// <summary>Swaps <paramref name="dye"/>'s colours into an RGBA sheet in place; only opaque pixels of a listed colour change.</summary>
    public static void Apply(byte[] rgba, SpriteDye dye)
    {
        var swaps = dye.Swaps.ToDictionary(s => s.Key.R << 16 | s.Key.G << 8 | s.Key.B, s => s.Value);
        for (var i = 0; i < rgba.Length; i += 4)
            if (rgba[i + 3] == 255 && swaps.TryGetValue(rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2], out var to))
                (rgba[i], rgba[i + 1], rgba[i + 2]) = (to.R, to.G, to.B);
    }

    /// <summary>The shirt a setting's word names; null (undyed) for none, or a word this build does not know.</summary>
    public static SpriteDye? ShirtOf(string? key) => Shirts.FirstOrDefault(d => d.Key == key);
}
