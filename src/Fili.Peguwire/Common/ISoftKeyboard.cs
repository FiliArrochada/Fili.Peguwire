namespace Fili.Peguwire.Common;

/// <summary>
/// The on-screen keyboard of a touch platform. Avalonia shows it only when a text control gains focus,
/// so once the person hides it a tap on the terminal that still has focus brings nothing back: the head
/// shows it again through the platform. Desktop heads register none.
/// </summary>
public interface ISoftKeyboard
{
    /// <summary>Shows the keyboard for the focused control (UI thread).</summary>
    void Show();
}
