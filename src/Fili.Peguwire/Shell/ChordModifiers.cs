namespace Fili.Peguwire.Shell;

/// <summary>
/// The modifiers held with a key, without Avalonia: the same flags as <c>Avalonia.Input.KeyModifiers</c>,
/// so the GUI converts by cast (<c>ChordKeyTests</c>). Meta is Cmd on macOS and the Windows key elsewhere.
/// </summary>
[Flags]
public enum ChordModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Meta = 8,
}
