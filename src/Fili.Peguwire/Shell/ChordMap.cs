using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>An app action that has a shortcut (<c>06</c> §5).</summary>
/// <param name="Id">Stable id, the key in <c>settings.json</c>.</param>
/// <param name="Default">The default gesture on Windows and Linux, as <see cref="Chord.Parse"/> reads it.</param>
/// <param name="MacDefault">The default on macOS (Cmd where the others use Ctrl+Shift); null: the same.</param>
public sealed record ChordAction(string Id, string Default, string? MacDefault = null)
{
    /// <summary>What the settings window calls it, in the current language.</summary>
    public string Title => Id switch
    {
        ChordMap.Palette => Tr.Main_CommandPalette,
        ChordMap.NewTerminal => Tr.Main_NewTerminal,
        ChordMap.FocusLeft => Tr.Chord_FocusLeft,
        ChordMap.FocusRight => Tr.Chord_FocusRight,
        ChordMap.FocusUp => Tr.Chord_FocusUp,
        ChordMap.FocusDown => Tr.Chord_FocusDown,
        ChordMap.NextNeedsYou => Tr.Palette_NextNeedsYou,
        ChordMap.MarkRead => Tr.Palette_MarkRead,
        ChordMap.Copy => Tr.Palette_Copy,
        ChordMap.Paste => Tr.Palette_Paste,
        ChordMap.SplitRight => Tr.Main_SplitRight,
        ChordMap.SplitDown => Tr.Main_SplitDown,
        ChordMap.ClosePane => Tr.Chord_ClosePane,
        ChordMap.NextPaneTab => Tr.Chord_NextTab,
        ChordMap.PreviousPaneTab => Tr.Chord_PreviousTab,
        ChordMap.FocusSidebar => Tr.Chord_FocusSidebar,
        ChordMap.Pasture => Tr.Palette_Pasture,
        ChordMap.Companion => Tr.Companion_Title,
        ChordMap.CompanionStop => Tr.Companion_Stop,
        ChordMap.CompanionTalk => Tr.Voice_Talk,
        _ => Id,
    };

    /// <summary>The default on the given platform.</summary>
    public string DefaultFor(bool mac) => mac ? MacDefault ?? Default : Default;
}

/// <summary>
/// The app's shortcuts: defaults with the person's overrides. These keys are taken before the terminal
/// sees them and never reach the program, so each needs Ctrl or Alt (or Cmd on macOS): a plain key or
/// Shift+key is typing. Ending a program has no action here, so it can never get a shortcut (ADR-0009).
/// </summary>
public sealed class ChordMap
{
    public const string Palette = "palette";
    public const string NewTerminal = "newTerminal";
    public const string FocusLeft = "focusLeft";
    public const string FocusRight = "focusRight";
    public const string FocusUp = "focusUp";
    public const string FocusDown = "focusDown";
    public const string NextNeedsYou = "nextNeedsYou";
    public const string MarkRead = "markRead";
    public const string Copy = "copy";
    public const string Paste = "paste";
    public const string SplitRight = "splitRight";
    public const string SplitDown = "splitDown";
    public const string ClosePane = "closePane";
    public const string NextPaneTab = "nextPaneTab";
    public const string PreviousPaneTab = "previousPaneTab";
    public const string FocusSidebar = "focusSidebar";
    public const string Pasture = "pasture";
    public const string Companion = "companion";
    public const string CompanionStop = "companionStop";
    public const string CompanionTalk = "companionTalk";

    /// <summary>The companion's actions: taken, listed and offered only where the companion is on (<see cref="Actions"/>).</summary>
    public static bool IsCompanion(string id) => id is Companion or CompanionStop or CompanionTalk;

    /// <summary>
    /// Every action, in settings order. Splits follow Windows Terminal (Alt+Shift+Plus/Minus) and iTerm
    /// (Cmd+D, Cmd+Shift+D). Closing a pane only detaches its terminal. An override saved for an action
    /// that is gone (the workspace tabs', <c>nextTab</c> and <c>previousTab</c>, ADR-0018) is ignored, so
    /// Ctrl+Tab reaches the program again; a pane's tabs (ADR-0020) have ids of their own, so such an
    /// override never comes back. Alt+1–9 (a pane's n-th tab) is not here: it is taken only while the
    /// focused pane has that many tabs, and reaches the program otherwise (<c>MainView.OnChord</c>).
    /// </summary>
    public static IReadOnlyList<ChordAction> Actions { get; } =
    [
        new(Palette, "Ctrl+Shift+P", "Cmd+Shift+P"),
        new(NewTerminal, "Ctrl+Shift+T", "Cmd+Shift+T"),
        new(FocusLeft, "Ctrl+Shift+Left", "Cmd+Shift+Left"),
        new(FocusRight, "Ctrl+Shift+Right", "Cmd+Shift+Right"),
        new(FocusUp, "Ctrl+Shift+Up", "Cmd+Shift+Up"),
        new(FocusDown, "Ctrl+Shift+Down", "Cmd+Shift+Down"),
        new(NextNeedsYou, "Ctrl+Shift+N", "Cmd+Shift+N"),
        new(MarkRead, "Ctrl+Shift+R", "Cmd+Shift+R"),
        new(Copy, "Ctrl+Shift+C", "Cmd+C"),
        new(Paste, "Ctrl+Shift+V", "Cmd+V"),
        new(SplitRight, "Alt+Shift+OemPlus", "Cmd+D"),
        new(SplitDown, "Alt+Shift+OemMinus", "Cmd+Shift+D"),
        new(ClosePane, "Ctrl+Shift+W", "Cmd+Shift+W"),
        // A pane's tabs (ADR-0020, owner): as in browsers and editors; macOS's own is Cmd+Shift+] and [.
        new(NextPaneTab, "Ctrl+PageDown", "Cmd+Shift+OemCloseBrackets"),
        new(PreviousPaneTab, "Ctrl+PageUp", "Cmd+Shift+OemOpenBrackets"),
        // Out of the terminal by keyboard (Esc in the sidebar goes back).
        new(FocusSidebar, "Ctrl+Shift+E", "Cmd+Shift+E"),
        // The Pasture or the panes (docs/design/20): H for the herd, the same key both ways.
        new(Pasture, "Ctrl+Shift+H", "Cmd+Shift+H"),
        // The companion (design 29, owner decision 2): K for its panel; the stop on the full stop, free today
        // (Ctrl+Shift+Esc would open Windows' Task Manager). Reach the program while the companion is off.
        new(Companion, "Ctrl+Shift+K", "Cmd+Shift+K"),
        new(CompanionStop, "Ctrl+Shift+OemPeriod", "Cmd+Shift+OemPeriod"),
        // Push to talk (design 29 phase 5): M for the microphone.
        new(CompanionTalk, "Ctrl+Shift+M", "Cmd+Shift+M"),
    ];

    /// <summary>The defaults on this platform.</summary>
    public static ChordMap Default { get; } = new(new Dictionary<string, string>());

    readonly bool _mac;
    readonly Dictionary<string, Chord> _byId = [];
    readonly Dictionary<(ChordKey, ChordModifiers), string> _byKeys = [];

    /// <summary>
    /// The defaults with <paramref name="overrides"/> (action id → gesture). An override that does not
    /// parse, lacks a command modifier, or names an unknown action is ignored; an empty one turns the
    /// action off. When two actions end up on one gesture, the first in <see cref="Actions"/> order keeps it.
    /// </summary>
    /// <param name="mac">macOS rules and defaults; null: this machine's.</param>
    public ChordMap(IReadOnlyDictionary<string, string> overrides, bool? mac = null)
    {
        _mac = mac ?? PlatformDefaults.IsMac;
        foreach (var action in Actions)
        {
            var fallback = Chord.Parse(action.DefaultFor(_mac));
            Chord gesture;
            if (overrides.TryGetValue(action.Id, out var text))
            {
                if (text.Trim().Length == 0)
                    continue; // turned off
                gesture = Validate(text, out _, _mac) ?? fallback;
            }
            else
            {
                gesture = fallback;
            }

            if (_byKeys.TryAdd((gesture.Key, gesture.Modifiers), action.Id))
                _byId[action.Id] = gesture;
        }
    }

    /// <summary>The action bound to this key, if any.</summary>
    public string? Find(ChordKey key, ChordModifiers modifiers) => _byKeys.GetValueOrDefault((key, modifiers));

    /// <summary>The key bound to an action, for a menu item's shortcut column; null when it has none.</summary>
    public Chord? KeyOf(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The gesture shown for an action ("Ctrl+Shift+P", "Cmd+Shift+P"); null when it has none.</summary>
    public string? Gesture(string id) => _byId.TryGetValue(id, out var g) ? Shown(g, _mac) : null;

    /// <summary>
    /// Whether these modifiers make a key an app shortcut rather than typing: Ctrl or Alt, or Cmd on
    /// macOS (the Windows key belongs to the OS).
    /// </summary>
    public static bool HasCommandModifier(ChordModifiers modifiers, bool? mac = null) =>
        (modifiers & (ChordModifiers.Control | ChordModifiers.Alt)) != 0
        || ((mac ?? PlatformDefaults.IsMac) && modifiers.HasFlag(ChordModifiers.Meta));

    /// <summary>Parses a gesture for an app shortcut; null with a reason when it cannot be one.</summary>
    public static Chord? Validate(string text, out string? error, bool? mac = null)
    {
        var isMac = mac ?? PlatformDefaults.IsMac;
        Chord gesture;
        try
        {
            gesture = Chord.Parse(text.Trim());
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            error = Fmt(Tr.Chord_NotAShortcut, isMac ? "Cmd" : "Ctrl");
            return null;
        }

        if (gesture.Key == ChordKey.None)
        {
            error = Tr.Chord_NeedsKey;
            return null;
        }

        if (!HasCommandModifier(gesture.Modifiers, isMac))
        {
            error = isMac ? Tr.Chord_NeedsModifierMac : Tr.Chord_NeedsModifier;
            return null;
        }

        error = null;
        return gesture;
    }

    /// <summary>A gesture written the way <see cref="Chord.Parse"/> reads it back (Meta as Cmd on macOS).</summary>
    public static string Format(Chord gesture, bool? mac = null) =>
        string.Join("+", new[]
        {
            gesture.Modifiers.HasFlag(ChordModifiers.Control) ? "Ctrl" : null,
            gesture.Modifiers.HasFlag(ChordModifiers.Meta) ? (mac ?? PlatformDefaults.IsMac) ? "Cmd" : "Meta" : null,
            gesture.Modifiers.HasFlag(ChordModifiers.Alt) ? "Alt" : null,
            gesture.Modifiers.HasFlag(ChordModifiers.Shift) ? "Shift" : null,
            gesture.Key.ToString(),
        }.OfType<string>());

    /// <summary>
    /// A gesture as a person reads it ("Alt+Shift+=", not "Alt+Shift+OemPlus"): <see cref="Format"/> with
    /// the key printed on the keycap. Only for showing; settings keep <see cref="Format"/>'s text.
    /// </summary>
    public static string Shown(Chord gesture, bool? mac = null)
    {
        var written = Format(gesture, mac);
        var key = gesture.Key.ToString();
        return written[..^key.Length] + KeyCap(gesture.Key);
    }

    static string KeyCap(ChordKey key) => key switch
    {
        >= ChordKey.D0 and <= ChordKey.D9 => ((char)('0' + (key - ChordKey.D0))).ToString(),
        ChordKey.OemPlus => "=",
        ChordKey.OemMinus => "-",
        ChordKey.OemComma => ",",
        ChordKey.OemPeriod => ".",
        ChordKey.OemOpenBrackets => "[",
        ChordKey.OemCloseBrackets => "]",
        ChordKey.OemSemicolon => ";",
        ChordKey.OemQuotes => "'",
        ChordKey.OemQuestion => "/",
        ChordKey.OemPipe or ChordKey.OemBackslash => "\\",
        ChordKey.OemTilde => "`",
        _ => key.ToString(),
    };
}
