using Avalonia.Input;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>An app action that has a shortcut (<c>06</c> §5).</summary>
/// <param name="Id">Stable id, the key in <c>settings.json</c>.</param>
/// <param name="Default">The default gesture on Windows and Linux, as <see cref="KeyGesture.Parse"/> reads it.</param>
/// <param name="MacDefault">The default on macOS (Cmd where the others use Ctrl+Shift); null: the same.</param>
public sealed record ChordAction(string Id, string Default, string? MacDefault = null)
{
    /// <summary>What the settings window calls it, in the current language.</summary>
    public string Title => Id switch
    {
        ChordMap.Palette => Tr.Main_CommandPalette,
        ChordMap.NewTerminal => Tr.Main_NewTerminal,
        ChordMap.NextTab => Tr.Palette_NextTab,
        ChordMap.PreviousTab => Tr.Palette_PreviousTab,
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
        ChordMap.FocusSidebar => Tr.Chord_FocusSidebar,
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
    public const string NextTab = "nextTab";
    public const string PreviousTab = "previousTab";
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
    public const string FocusSidebar = "focusSidebar";

    /// <summary>
    /// Every action, in settings order. Ctrl+Tab stays Ctrl on macOS too, as in Mac browsers. Splits
    /// follow Windows Terminal (Alt+Shift+Plus/Minus) and iTerm (Cmd+D, Cmd+Shift+D). Closing a pane
    /// only detaches its terminal.
    /// </summary>
    public static IReadOnlyList<ChordAction> Actions { get; } =
    [
        new(Palette, "Ctrl+Shift+P", "Cmd+Shift+P"),
        new(NewTerminal, "Ctrl+Shift+T", "Cmd+Shift+T"),
        new(NextTab, "Ctrl+Tab"),
        new(PreviousTab, "Ctrl+Shift+Tab"),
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
        // Out of the terminal by keyboard (Esc in the sidebar goes back).
        new(FocusSidebar, "Ctrl+Shift+E", "Cmd+Shift+E"),
    ];

    /// <summary>The defaults on this platform.</summary>
    public static ChordMap Default { get; } = new(new Dictionary<string, string>());

    readonly bool _mac;
    readonly Dictionary<string, KeyGesture> _byId = [];
    readonly Dictionary<(Key, KeyModifiers), string> _byKeys = [];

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
            var fallback = KeyGesture.Parse(action.DefaultFor(_mac));
            KeyGesture gesture;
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

            if (_byKeys.TryAdd((gesture.Key, gesture.KeyModifiers), action.Id))
                _byId[action.Id] = gesture;
        }
    }

    /// <summary>The action bound to this key, if any.</summary>
    public string? Find(Key key, KeyModifiers modifiers) => _byKeys.GetValueOrDefault((key, modifiers));

    /// <summary>The gesture shown for an action ("Ctrl+Shift+P", "Cmd+Shift+P"); null when it has none.</summary>
    public string? Gesture(string id) => _byId.TryGetValue(id, out var g) ? Format(g, _mac) : null;

    /// <summary>
    /// Whether these modifiers make a key an app shortcut rather than typing: Ctrl or Alt, or Cmd on
    /// macOS (the Windows key belongs to the OS).
    /// </summary>
    public static bool HasCommandModifier(KeyModifiers modifiers, bool? mac = null) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0
        || ((mac ?? PlatformDefaults.IsMac) && modifiers.HasFlag(KeyModifiers.Meta));

    /// <summary>Parses a gesture for an app shortcut; null with a reason when it cannot be one.</summary>
    public static KeyGesture? Validate(string text, out string? error, bool? mac = null)
    {
        var isMac = mac ?? PlatformDefaults.IsMac;
        KeyGesture gesture;
        try
        {
            gesture = KeyGesture.Parse(text.Trim());
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            error = Fmt(Tr.Chord_NotAShortcut, isMac ? "Cmd" : "Ctrl");
            return null;
        }

        if (gesture.Key == Key.None)
        {
            error = Tr.Chord_NeedsKey;
            return null;
        }

        if (!HasCommandModifier(gesture.KeyModifiers, isMac))
        {
            error = isMac ? Tr.Chord_NeedsModifierMac : Tr.Chord_NeedsModifier;
            return null;
        }

        error = null;
        return gesture;
    }

    /// <summary>A gesture written the way <see cref="KeyGesture.Parse"/> reads it back (Meta as Cmd on macOS).</summary>
    public static string Format(KeyGesture gesture, bool? mac = null) =>
        string.Join("+", new[]
        {
            gesture.KeyModifiers.HasFlag(KeyModifiers.Control) ? "Ctrl" : null,
            gesture.KeyModifiers.HasFlag(KeyModifiers.Meta) ? (mac ?? PlatformDefaults.IsMac) ? "Cmd" : "Meta" : null,
            gesture.KeyModifiers.HasFlag(KeyModifiers.Alt) ? "Alt" : null,
            gesture.KeyModifiers.HasFlag(KeyModifiers.Shift) ? "Shift" : null,
            gesture.Key.ToString(),
        }.OfType<string>());
}
