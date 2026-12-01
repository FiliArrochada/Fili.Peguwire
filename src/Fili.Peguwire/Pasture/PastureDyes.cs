using Avalonia.Media;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// A palette swap for a sheet (design 23 G12: looks picked in the house and on a sheep's card): each listed colour
/// becomes another, every other pixel is left as drawn, so the outline, faces and eyes never change. <see cref="Key"/>
/// is the word kept in settings or the flock, frozen once published.
/// </summary>
public sealed record SpriteDye(string Key, IReadOnlyDictionary<Color, Color> Swaps);

/// <summary>
/// The looks a person can pick, as dyes over the CC0 sheets (modifying them is allowed): a sheep's fleece, and the
/// shepherd's shirt (Mini World's farmer is a template whose shirt is undyed grey). Looks only: no dye means anything,
/// and none is said to a screen reader.
/// </summary>
public static class PastureDyes
{
    /// <summary>Mini World's fleece, lightest first: white, cream, the two greys of its shading, and its darkest wool.</summary>
    static readonly Color[] Fleece =
    [
        Color.FromRgb(255, 255, 255), Color.FromRgb(255, 255, 239), Color.FromRgb(212, 212, 212),
        Color.FromRgb(188, 189, 184), Color.FromRgb(136, 136, 136),
    ];

    /// <summary>The farmer template's undyed shirt and trousers, lightest first.</summary>
    static readonly Color[] Shirt =
    [
        Color.FromRgb(244, 244, 244), Color.FromRgb(198, 198, 198), Color.FromRgb(177, 177, 177),
        Color.FromRgb(166, 166, 166), Color.FromRgb(129, 129, 129),
    ];

    static SpriteDye Dye(string key, Color[] from, params Color[] to) =>
        new(key, from.Zip(to).ToDictionary(p => p.First, p => p.Second));

    /// <summary>The fleeces besides the sheet's white, in the order the card offers them.</summary>
    public static IReadOnlyList<SpriteDye> Fleeces { get; } =
    [
        Dye("brown", Fleece, Color.FromRgb(184, 136, 96), Color.FromRgb(176, 128, 88), Color.FromRgb(150, 106, 70), Color.FromRgb(132, 92, 60), Color.FromRgb(98, 68, 44)),
        Dye("black", Fleece, Color.FromRgb(96, 92, 102), Color.FromRgb(90, 86, 96), Color.FromRgb(74, 70, 80), Color.FromRgb(62, 58, 68), Color.FromRgb(46, 44, 52)),
    ];

    /// <summary>The shirts besides the template's undyed one, in the order the house offers them.</summary>
    public static IReadOnlyList<SpriteDye> Shirts { get; } =
    [
        Dye("blue", Shirt, Color.FromRgb(140, 176, 232), Color.FromRgb(84, 122, 196), Color.FromRgb(72, 106, 176), Color.FromRgb(62, 92, 158), Color.FromRgb(44, 64, 116)),
        Dye("red", Shirt, Color.FromRgb(236, 140, 128), Color.FromRgb(196, 72, 60), Color.FromRgb(176, 62, 52), Color.FromRgb(158, 54, 46), Color.FromRgb(114, 38, 34)),
        Dye("green", Shirt, Color.FromRgb(150, 210, 132), Color.FromRgb(86, 152, 74), Color.FromRgb(74, 134, 64), Color.FromRgb(64, 118, 56), Color.FromRgb(44, 84, 40)),
        Dye("brown", Shirt, Color.FromRgb(214, 172, 128), Color.FromRgb(156, 108, 68), Color.FromRgb(138, 94, 58), Color.FromRgb(124, 84, 52), Color.FromRgb(88, 58, 36)),
    ];

    /// <summary>
    /// Just shorn (design 23 §D: one frame when its compactions rose): the wool's colours taken to a shorn sheep's
    /// pink-cream. A fact's picture, not a look anyone picks.
    /// </summary>
    public static SpriteDye Shorn { get; } =
        Dye("shorn", Fleece, Color.FromRgb(246, 222, 208), Color.FromRgb(240, 214, 200), Color.FromRgb(218, 190, 178), Color.FromRgb(200, 170, 160), Color.FromRgb(150, 120, 112));

    /// <summary>The breeds a card offers besides plain, frozen words: curly wool, a black face (and legs).</summary>
    public static IReadOnlyList<string> Breeds { get; } = [Curly, BlackFaced];

    /// <summary>The breed words kept in the flock.</summary>
    public const string Curly = "curly", BlackFaced = "blackface";

    /// <summary>A black-faced breed: the face's tan and its pale yellows taken dark, the eyes, nose and wool as drawn.</summary>
    public static SpriteDye BlackFace { get; } = new("blackface", new Dictionary<Color, Color>
    {
        [Color.FromRgb(235, 204, 162)] = Color.FromRgb(88, 76, 70),
        [Color.FromRgb(255, 246, 187)] = Color.FromRgb(108, 96, 90),
        [Color.FromRgb(252, 255, 203)] = Color.FromRgb(100, 90, 84),
        [Color.FromRgb(255, 255, 232)] = Color.FromRgb(116, 104, 98),
    });

    static readonly Dictionary<(SpriteDye, SpriteDye), SpriteDye> Combined = [];

    /// <summary>
    /// Both dyes at once (they swap different colours), the same instance each time for the same pair, so a sheet made
    /// with it is kept once; either alone when the other is null.
    /// </summary>
    public static SpriteDye? Both(SpriteDye? first, SpriteDye? second)
    {
        if (first is null || second is null)
            return first ?? second;
        if (!Combined.TryGetValue((first, second), out var both))
            Combined[(first, second)] = both = new($"{first.Key}+{second.Key}", first.Swaps.Concat(second.Swaps).ToDictionary(s => s.Key, s => s.Value));
        return both;
    }

    /// <summary>Swaps <paramref name="dye"/>'s colours into an RGBA sheet in place; only opaque pixels of a listed colour change.</summary>
    public static void Apply(byte[] rgba, SpriteDye dye)
    {
        var swaps = dye.Swaps.ToDictionary(s => s.Key.R << 16 | s.Key.G << 8 | s.Key.B, s => s.Value);
        for (var i = 0; i < rgba.Length; i += 4)
            if (rgba[i + 3] == 255 && swaps.TryGetValue(rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2], out var to))
                (rgba[i], rgba[i + 1], rgba[i + 2]) = (to.R, to.G, to.B);
    }

    /// <summary>The fleece a flock's word names; null (white) for none, or a word this build does not know.</summary>
    public static SpriteDye? FleeceOf(string? key) => Fleeces.FirstOrDefault(d => d.Key == key);

    /// <summary>The shirt a setting's word names; null (undyed) for none, or a word this build does not know.</summary>
    public static SpriteDye? ShirtOf(string? key) => Shirts.FirstOrDefault(d => d.Key == key);
}
