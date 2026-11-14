using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Ctrl and Alt for a touch keyboard, which has neither: tapped in the key row, each is held for the
/// next key (from the row, or a letter typed on the touch keyboard) and then let go, as a phone's
/// Shift is. Tapped again before that, it lets go.
/// </summary>
public sealed partial class TouchKeys : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHeld))]
    private bool _ctrl;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHeld))]
    private bool _alt;

    /// <summary>A modifier waits for the next key.</summary>
    public bool IsHeld => Ctrl || Alt;

    /// <summary>The held modifiers, now let go: they apply to one key only.</summary>
    public KeyModifiers Take()
    {
        var modifiers = (Ctrl ? KeyModifiers.Control : KeyModifiers.None) | (Alt ? KeyModifiers.Alt : KeyModifiers.None);
        (Ctrl, Alt) = (false, false);
        return modifiers;
    }

    /// <summary>
    /// The key a touch keyboard's text stands for, when a modifier is held: a letter, a digit or a space
    /// (Ctrl+C, Alt+B). Anything else is typed as it is, and the modifier stays held.
    /// </summary>
    public static (Key Key, string Symbol)? KeyFor(string? text)
    {
        if (text is not { Length: 1 })
            return null;
        var c = text[0];
        return c switch
        {
            >= 'a' and <= 'z' => (Key.A + (c - 'a'), text),
            >= 'A' and <= 'Z' => (Key.A + (c - 'A'), char.ToLowerInvariant(c).ToString()),
            >= '0' and <= '9' => (Key.D0 + (c - '0'), text),
            ' ' => (Key.Space, text),
            _ => null,
        };
    }
}
