using Avalonia.Media;
using Avalonia.Styling;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The colours that tell workspaces and computers apart (a workspace's lettered tile, a computer's
/// badge). They are kept apart from the status colours on purpose: red, orange, green and blue mean
/// needs you, a warning, done and working, so no identity colour is one of them, and a workspace never
/// looks like an alarm. Six hues, as many as <see cref="Connection.MachineBadge.Accents"/>, so a stored
/// badge colour keeps its meaning.
/// </summary>
/// <remarks>
/// The brushes are made once and recoloured when the theme changes (<see cref="Apply"/>), so a
/// binding that took one keeps showing the right colour after a switch. Each fill carries text of at
/// least 4.5:1 on it: white on the light theme's deeper tones, near-black on the dark theme's lighter ones.
/// </remarks>
public static class IdentityPalette
{
    /// <summary>Light-theme fills: teal, pink, brown, blue grey, olive, mauve.</summary>
    static readonly Color[] LightFills =
        [Color.Parse("#00796B"), Color.Parse("#C2185B"), Color.Parse("#6D4C41"), Color.Parse("#546E7A"), Color.Parse("#827717"), Color.Parse("#8E24AA")];

    /// <summary>Dark-theme fills: the same hues, lighter.</summary>
    static readonly Color[] DarkFills =
        [Color.Parse("#4DB6AC"), Color.Parse("#F48FB1"), Color.Parse("#BCAAA4"), Color.Parse("#B0BEC5"), Color.Parse("#DCE775"), Color.Parse("#CE93D8")];

    static readonly Color LightText = Colors.White;
    static readonly Color DarkText = Color.Parse("#1F1F1F");

    static readonly SolidColorBrush[] Fills = DarkFills.Select(c => new SolidColorBrush(c)).ToArray();
    static readonly SolidColorBrush[] Texts = DarkFills.Select(_ => new SolidColorBrush(DarkText)).ToArray();

    /// <summary>How many identity colours there are.</summary>
    public static int Count => Fills.Length;

    /// <summary>The fill for an accent index (any int; wrapped).</summary>
    public static IBrush Fill(int accent) => Fills[Index(accent)];

    /// <summary>The text colour that reads on <see cref="Fill"/>.</summary>
    public static IBrush Text(int accent) => Texts[Index(accent)];

    /// <summary>The fill colour for a variant, for tests and contrast checks.</summary>
    public static Color FillColor(int accent, bool light) => (light ? LightFills : DarkFills)[Index(accent)];

    /// <summary>The text colour on that fill for a variant.</summary>
    public static Color TextColor(bool light) => light ? LightText : DarkText;

    /// <summary>Recolours every brush for <paramref name="variant"/> (UI thread).</summary>
    public static void Apply(ThemeVariant? variant)
    {
        var light = IsLight(variant);
        for (var i = 0; i < Fills.Length; i++)
        {
            Fills[i].Color = FillColor(i, light);
            Texts[i].Color = TextColor(light);
        }
    }

    /// <summary>Light, or a variant that inherits from it; everything else (dark, high contrast) takes the dark set.</summary>
    internal static bool IsLight(ThemeVariant? variant)
    {
        for (var v = variant; v is not null; v = v.InheritVariant)
        {
            if (v == ThemeVariant.Light)
                return true;
            if (v == ThemeVariant.Dark)
                return false;
        }

        return false;
    }

    // As before the palette moved here: |accent| mod n, so a workspace keeps the slot it had.
    static int Index(int accent) => Math.Abs(accent % Fills.Length);
}
