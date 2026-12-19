using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>What only the view can do when a chord asks for it: open the palette, focus the sidebar, toggle the companion.</summary>
public sealed record ViewChords(Action OpenPalette, Action FocusSidebar, Action ToggleCompanion);

public partial class MainViewModel
{
    /// <summary>
    /// What <paramref name="chord"/> does here now, or null when it is not the app's, so the program gets it:
    /// none while the palette is open, the companion's only while there is one, and Alt+1–9 only while the
    /// focused pane has that many tabs (<see cref="TabNumber"/>).
    /// </summary>
    public Action? ChordAction(Chord chord, ViewChords view)
    {
        if (Palette.IsOpen)
            return null;
        return Chords.Find(chord.Key, chord.Modifiers) switch
        {
            ChordMap.Palette => view.OpenPalette,
            ChordMap.NewTerminal => () => NewTerminalCommand.Execute(null),
            ChordMap.NextNeedsYou => () => _ = JumpToNextNeedsYouAsync(),
            ChordMap.MarkRead => () => _ = MarkFocusedReadAsync(),
            ChordMap.FocusLeft => () => FocusPaneBy(-1, 0),
            ChordMap.FocusRight => () => FocusPaneBy(1, 0),
            ChordMap.FocusUp => () => FocusPaneBy(0, -1),
            ChordMap.FocusDown => () => FocusPaneBy(0, 1),
            ChordMap.Copy => () => _ = CopyFocusedAsync(),
            ChordMap.Paste => () => _ = PasteFocusedAsync(),
            ChordMap.SplitRight => () => _ = SplitFocusedAsync(SplitSide.Right),
            ChordMap.SplitDown => () => _ = SplitFocusedAsync(SplitSide.Bottom),
            ChordMap.ClosePane => () => _ = CloseFocusedPaneAsync(),
            ChordMap.NextPaneTab => () => _ = ShowNextTabAsync(1),
            ChordMap.PreviousPaneTab => () => _ = ShowNextTabAsync(-1),
            ChordMap.FocusSidebar => view.FocusSidebar,
            ChordMap.Pasture => () => SwitchPastureCommand.Execute(null),
            ChordMap.Companion when Companion is not null => view.ToggleCompanion,
            ChordMap.CompanionStop when Companion is { } companion => companion.Stop,
            ChordMap.CompanionTalk when Companion is { } companion => () => _ = companion.TalkAsync(),
            _ => TabNumber(chord) is { } n && n <= FocusedTabCount && FocusedTabCount > 1 ? () => _ = ShowTabNumberAsync(n) : null,
        };
    }

    /// <summary>
    /// Alt+1–9 (owner, ADR-0020): the focused pane's n-th tab. Taken only while that pane has n tabs, so a
    /// program that reads Alt+digit (readline, irssi) still gets it everywhere else.
    /// </summary>
    internal static int? TabNumber(Chord chord) =>
        chord.Modifiers == ChordModifiers.Alt && chord.Key is >= ChordKey.D1 and <= ChordKey.D9 ? chord.Key - ChordKey.D0 : null;
}
