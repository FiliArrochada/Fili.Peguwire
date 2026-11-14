using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Terminals;
using Material.Icons;

namespace Fili.Peguwire.Shell;

/// <summary>Converters the shell's bindings use.</summary>
public static class ShellConverters
{
    /// <summary>A stored theme word (<c>system</c>, <c>light</c>, <c>dark</c>) in the current language; the stored value is unchanged.</summary>
    public static readonly IValueConverter ThemeName = new FuncValueConverter<string?, string?>(word => word switch
    {
        Settings.Themes.System => Localization.Texts.Tr.Theme_System,
        Settings.Themes.Light => Localization.Texts.Tr.Theme_Light,
        Settings.Themes.Dark => Localization.Texts.Tr.Theme_Dark,
        _ => word,
    });

    /// <summary>A stored word shown as a label: "dark" reads "Dark". The stored value is unchanged.</summary>
    public static readonly IValueConverter Capitalized = new FuncValueConverter<string?, string?>(s =>
        s is { Length: > 0 } ? char.ToUpperInvariant(s[0]) + s[1..] : s);

    /// <summary>
    /// A pane note shows (has text, at foot, banner shown) unless it would sit at the foot under the
    /// connection banner, which already says what happened (and the row says how the terminal ended),
    /// or while the pane's own computer is away (fourth value): its card says so and offers Reconnect.
    /// </summary>
    public static readonly IMultiValueConverter PaneNoteVisible = new FuncMultiValueConverter<object?, bool>(values =>
    {
        var v = values.Select(x => x is true).ToArray();
        return v.Length >= 3 && v[0] && !(v[1] && v[2]) && !(v.Length > 3 && v[3]);
    });

    /// <summary>A pane note's place: its foot when true, else its top.</summary>
    public static readonly IValueConverter FootOrTop = new FuncValueConverter<bool, VerticalAlignment>(foot =>
        foot ? VerticalAlignment.Bottom : VerticalAlignment.Top);

    /// <summary>The current workspace's group header is bold.</summary>
    public static readonly IValueConverter CurrentWeight = new FuncValueConverter<bool, FontWeight>(current => current ? FontWeight.Bold : FontWeight.Normal);

    /// <summary>Panes in a split get a border; a single pane is only the terminal.</summary>
    public static readonly IValueConverter SplitBorder = new FuncValueConverter<bool, Thickness>(split => split ? new Thickness(1) : default);

    /// <summary>A divider's pointer: left-right for an upright one, up-down for a flat one.</summary>
    public static readonly IValueConverter DividerCursor = new FuncValueConverter<bool, Cursor>(vertical =>
        new Cursor(vertical ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth));

    /// <summary>A machine's dot: primary when connected, the error colour when not (its line also says it in words).</summary>
    public static readonly IValueConverter MachineDot = new FuncValueConverter<bool, IBrush?>(connected =>
        Application.Current is { } app && app.TryGetResource(connected ? "FiliPrimaryBrush" : "FiliErrorTextBrush", app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);

    /// <summary>
    /// A terminal state's colour: needs you in the error colour, working in the info colour (activity, not
    /// caution: the warning colour is the connection banner's), done in the success colour, the rest quiet.
    /// The state is always also written out, so colour is never the only cue.
    /// </summary>
    public static readonly IValueConverter StateBrush = new FuncValueConverter<TerminalDisplayState, IBrush?>(state =>
        Application.Current is { } app && app.TryGetResource(state switch
        {
            TerminalDisplayState.NeedsYou => "FiliErrorTextBrush",
            TerminalDisplayState.Working => "FiliInfoTextBrush",
            TerminalDisplayState.Done => "FiliSuccessTextBrush",
            _ => "FiliTextSecondaryBrush",
        }, app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);

    /// <summary>
    /// A terminal state's glyph, drawn in <see cref="StateBrush"/>'s colour: needs you an alert, working a
    /// clock in progress, done a check, idle an empty circle, ended a struck-through one. A shape as well as a
    /// colour, and still beside the word wherever there is room for it.
    /// </summary>
    public static readonly IValueConverter StateIcon = new FuncValueConverter<TerminalDisplayState, Geometry?>(state =>
        StateIconKind(state) is { } kind ? PeguIcons.Get(kind) : null);

    /// <summary>The glyph <see cref="StateIcon"/> draws for a state; none for no status, which shows nothing.</summary>
    internal static MaterialIconKind? StateIconKind(TerminalDisplayState state) => state switch
    {
        TerminalDisplayState.NeedsYou => MaterialIconKind.AlertCircle,
        TerminalDisplayState.Working => MaterialIconKind.ProgressClock,
        TerminalDisplayState.Done => MaterialIconKind.CheckCircle,
        TerminalDisplayState.Idle => MaterialIconKind.CircleOutline,
        TerminalDisplayState.Ended => MaterialIconKind.MinusCircleOutline,
        _ => null,
    };

    /// <summary>The status bar's connection glyph: a screen while connected, a crossed-out one otherwise.</summary>
    public static readonly IValueConverter ConnectionIcon = new FuncValueConverter<bool, Geometry>(connected =>
        PeguIcons.Get(connected ? MaterialIconKind.MonitorSmall : MaterialIconKind.MonitorOff));

    /// <summary>A workspace tile's or a computer badge's colour, from <see cref="IdentityPalette"/> (never a status colour).</summary>
    public static readonly IValueConverter AccentBrush = new FuncValueConverter<int, IBrush?>(IdentityPalette.Fill);

    /// <summary>The letter on a tile or badge: the palette's text colour for that fill, at least 4.5:1.</summary>
    public static readonly IValueConverter AccentTextBrush = new FuncValueConverter<int, IBrush?>(IdentityPalette.Text);

    /// <summary>The focused pane's border takes the primary colour.</summary>
    public static readonly IValueConverter FocusBrush = new FuncValueConverter<bool, IBrush?>(focused =>
        Application.Current is { } app && app.TryGetResource(focused ? "FiliPrimaryBrush" : "FiliDividerBrush", app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);
}
