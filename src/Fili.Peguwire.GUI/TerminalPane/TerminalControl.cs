using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.TerminalPane;

/// <summary>What an <see cref="ITerminalView"/> does to its control on the GUI's side: one place, for every view.</summary>
internal static class TerminalControl
{
    /// <summary>Names the control where keyboard focus lands (the control calls itself just "Terminal").</summary>
    public static void SetAccessibleName(Control control, string name)
    {
        if (AutomationProperties.GetName(control) != name)
            AutomationProperties.SetName(control, name);
    }

    /// <summary>Raises a key's press and release on the control, as the keyboard would.</summary>
    public static void PressKey(Control control, ChordKey key, ChordModifiers modifiers, string? symbol)
    {
        control.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent, Key = key.ToAvalonia(), KeyModifiers = modifiers.ToAvalonia(), KeySymbol = symbol, Source = control,
        });
        control.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyUpEvent, Key = key.ToAvalonia(), KeyModifiers = modifiers.ToAvalonia(), KeySymbol = symbol, Source = control,
        });
    }
}
