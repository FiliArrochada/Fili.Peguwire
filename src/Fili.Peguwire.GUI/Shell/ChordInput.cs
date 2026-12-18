using Avalonia.Input;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Avalonia's keys to Peguwire's and back. <see cref="ChordKey"/> and <see cref="ChordModifiers"/> carry
/// Avalonia's own numbers, so each is a cast (<c>ChordKeyTests</c> checks that they still match).
/// </summary>
internal static class ChordInput
{
    public static ChordKey ToChord(this Key key) => (ChordKey)(int)key;

    public static ChordModifiers ToChord(this KeyModifiers modifiers) => (ChordModifiers)(int)modifiers;

    public static Key ToAvalonia(this ChordKey key) => (Key)(int)key;

    public static KeyModifiers ToAvalonia(this ChordModifiers modifiers) => (KeyModifiers)(int)modifiers;

    /// <summary>The key a key event pressed, with its modifiers.</summary>
    public static Chord ChordOf(KeyEventArgs e) => new(e.Key.ToChord(), e.KeyModifiers.ToChord());

    /// <summary>A shortcut as a menu item's <c>InputGesture</c> takes it.</summary>
    public static KeyGesture ToGesture(this Chord chord) => new(chord.Key.ToAvalonia(), chord.Modifiers.ToAvalonia());
}
