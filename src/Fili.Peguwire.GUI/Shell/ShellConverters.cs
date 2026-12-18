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
    /// <summary>
    /// Every ComboBox's <c>SelectedItem</c> binding (<c>ComboBoxTests</c>): a list replaced under a ComboBox clears its
    /// selection and would write null into the choice, breaking whatever reads it. The null never reaches the
    /// view model, which chooses from the new list itself.
    /// </summary>
    public static readonly IValueConverter KeepChoice = new KeepChoiceConverter();

    sealed class KeepChoiceConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            value ?? Avalonia.Data.BindingOperations.DoNothing;
    }

    /// <summary>
    /// A menu item's shortcut as the palette and tooltips say it (<see cref="ChordMap.Shown"/>): Avalonia's own
    /// text names a punctuation key by its enum ("OemPlus").
    /// </summary>
    public static readonly IValueConverter ChordText = new FuncValueConverter<KeyGesture?, string?>(gesture =>
        gesture is null ? null : ChordMap.Shown(new Chord(gesture.Key.ToChord(), gesture.KeyModifiers.ToChord())));

    /// <summary>A view model's shortcut as a menu item's <c>InputGesture</c>; null shows none.</summary>
    public static readonly IValueConverter Gesture = new FuncValueConverter<Chord?, KeyGesture?>(chord => chord?.ToGesture());

    /// <summary>A stored theme word (<c>system</c>, <c>light</c>, <c>dark</c>, <c>high-contrast</c>) in the current language; the stored value is unchanged.</summary>
    public static readonly IValueConverter ThemeName = new FuncValueConverter<string?, string?>(word => word switch
    {
        Settings.Themes.System => Localization.Texts.Tr.Theme_System,
        Settings.Themes.Light => Localization.Texts.Tr.Theme_Light,
        Settings.Themes.Dark => Localization.Texts.Tr.Theme_Dark,
        Settings.Themes.HighContrast => Localization.Texts.Tr.Theme_HighContrast,
        _ => word,
    });

    /// <summary>A stored word shown as a label: "dark" reads "Dark". The stored value is unchanged.</summary>
    public static readonly IValueConverter Capitalized = new FuncValueConverter<string?, string?>(s =>
        s is { Length: > 0 } ? char.ToUpperInvariant(s[0]) + s[1..] : s);

    /// <summary>
    /// A pane note shows (has text, at foot, banner shown) unless it would sit at the foot under the
    /// connection banner, which already says what happened (and the row says how the terminal ended),
    /// or while the pane's own computer is away (every value from the fourth on true: its card shown),
    /// which says so and offers Reconnect.
    /// </summary>
    public static readonly IMultiValueConverter PaneNoteVisible = new FuncMultiValueConverter<object?, bool>(values =>
    {
        var v = values.Select(x => x is true).ToArray();
        return v.Length >= 3 && v[0] && !(v[1] && v[2]) && !(v.Length > 3 && v.Skip(3).All(x => x));
    });

    /// <summary>A pane note's place: its foot when true, else its top.</summary>
    public static readonly IValueConverter FootOrTop = new FuncValueConverter<bool, VerticalAlignment>(foot =>
        foot ? VerticalAlignment.Bottom : VerticalAlignment.Top);

    /// <summary>An ended terminal's name in a sidebar row is struck through (the name's run only, not its address).</summary>
    public static readonly IValueConverter Struck = new FuncValueConverter<bool, TextDecorationCollection?>(ended =>
        ended ? TextDecorations.Strikethrough : null);

    /// <summary>The current workspace's group header is bold.</summary>
    public static readonly IValueConverter CurrentWeight = new FuncValueConverter<bool, FontWeight>(current => current ? FontWeight.Bold : FontWeight.Normal);

    /// <summary>A sidebar row's icon button says what a press does: Collapse when it is open, Expand when shut.</summary>
    public static readonly IValueConverter ExpandWord = new FuncValueConverter<bool, string>(open =>
        open ? Localization.Texts.Tr.Main_Collapse : Localization.Texts.Tr.Main_Expand);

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
    /// A faint wash of <see cref="StateBrush"/>'s colour, behind a count drawn in that colour (the agent
    /// groups' pills): light enough that the number keeps its contrast.
    /// </summary>
    public static readonly IValueConverter StateTint = new FuncValueConverter<TerminalDisplayState, IBrush?>(state =>
        StateBrush.Convert(state, typeof(IBrush), null, System.Globalization.CultureInfo.InvariantCulture) is ISolidColorBrush solid
            ? new SolidColorBrush(solid.Color, 0.16)
            : null);

    /// <summary>
    /// A terminal state's pixel art (<see cref="Icons.StateArt"/>), drawn in <see cref="StateBrush"/>'s colour:
    /// needs you a hopping exclamation mark, working three circling blocks, done a check, idle an empty
    /// square, ended a filled one. None for no status, which shows nothing.
    /// </summary>
    public static readonly IValueConverter StateArt = new FuncValueConverter<TerminalDisplayState, Icons.PixelArt?>(StatePixelArt);

    internal static Icons.PixelArt? StatePixelArt(TerminalDisplayState state) => state switch
    {
        TerminalDisplayState.NeedsYou => Icons.StateArt.NeedsYou,
        TerminalDisplayState.Working => Icons.StateArt.Working,
        TerminalDisplayState.Done => Icons.StateArt.Done,
        TerminalDisplayState.Idle => Icons.StateArt.Idle,
        TerminalDisplayState.Ended => Icons.StateArt.Ended,
        _ => null,
    };

    /// <summary>A count shown only when there is something to count.</summary>
    public static readonly IValueConverter Positive = new FuncValueConverter<int, bool>(n => n > 0);

    /// <summary>What runs in a pane: a robot for a program that reports its status (an agent), else a terminal.</summary>
    public static readonly IValueConverter ProgramIcon = new FuncValueConverter<bool, Geometry>(agent =>
        PeguIcons.Get(agent ? MaterialIconKind.Robot : MaterialIconKind.ConsoleLine));

    /// <summary>The status bar's connection glyph: a screen while connected, a crossed-out one otherwise.</summary>
    public static readonly IValueConverter ConnectionIcon = new FuncValueConverter<bool, Geometry>(connected =>
        PeguIcons.Get(connected ? MaterialIconKind.MonitorSmall : MaterialIconKind.MonitorOff));

    /// <summary>The tree's heading in words, for its fold toggle's name: computers when it shows them, else workspaces.</summary>
    public static readonly IValueConverter TreeHeading = new FuncValueConverter<bool, string>(computers =>
        computers ? Localization.Texts.Tr.Main_Computers : Localization.Texts.Tr.Main_Workspaces);

    /// <summary>The status bar's usage warning glyph (design 22 D21): a warning sign near a limit, a stop sign once at it.</summary>
    public static readonly IValueConverter UsageGlyph = new FuncValueConverter<bool, Geometry>(limited =>
        PeguIcons.Get(limited ? MaterialIconKind.CancelOctagonOutline : MaterialIconKind.AlertOutline));

    /// <summary>A workspace tile's or a computer badge's colour, from <see cref="IdentityPalette"/> (never a status colour).</summary>
    public static readonly IValueConverter AccentBrush = new FuncValueConverter<int, IBrush?>(IdentityPalette.Fill);

    /// <summary>The letter on a tile or badge: the palette's text colour for that fill, at least 4.5:1.</summary>
    public static readonly IValueConverter AccentTextBrush = new FuncValueConverter<int, IBrush?>(IdentityPalette.Text);

    /// <summary>The focused pane's border takes the primary's non-text tone: 3:1 against the canvas, quieter than the fill.</summary>
    public static readonly IValueConverter FocusBrush = new FuncValueConverter<bool, IBrush?>(focused =>
        Application.Current is { } app && app.TryGetResource(focused ? "FiliPrimaryNonTextBrush" : "FiliDividerBrush", app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);
}
