using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fili.Peguwire;

/// <summary>
/// The tokens a view built in code reads (Themes/Tokens.axaml and the theme's), looked up from where it sits,
/// so no font size, radius or font family is a literal in a view. Each falls back to the token's own value where none
/// is found (a control not yet in a tree, a test without the theme).
/// </summary>
public static class TokenOf
{
    /// <summary>The theme's caption size: small text, such as a program's own words framed in a dialog.</summary>
    public static double CaptionFontSize(Control at) => Find(at, "FiliCaptionFontSize", 12d);

    /// <summary>The smallest text (<c>PeguBadgeFontSize</c>), for a long code a person copies rather than reads.</summary>
    public static double BadgeFontSize(Control at) => Find(at, "PeguBadgeFontSize", 10d);

    /// <summary>The theme's radius for chips, badges, tiles, inputs and framed text.</summary>
    public static CornerRadius Radius(Control at) => Find(at, "FiliCornerRadius", new CornerRadius(4));

    /// <summary>The platform's terminal font, for a program's own words shown as they are.</summary>
    public static FontFamily TerminalFont => new(Common.PlatformDefaults.TerminalFont);

    static T Find<T>(Control at, string key, T fallback) => at.TryFindResource(key, out var value) && value is T found ? found : fallback;
}
