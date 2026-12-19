using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The parts every dialog built in code is made of, alike everywhere: the heading where the host shows no title,
/// the padding (token <c>PeguDialogPadding</c>, following the theme), the button row at the right, OK and Cancel.
/// </summary>
internal static class DialogParts
{
    /// <summary>
    /// The title as a heading on <paramref name="body"/>, where <paramref name="host"/> does not show it: an overlay's
    /// card heads itself, a window only names it in its small title bar.
    /// </summary>
    public static void AddHeading(Panel body, IDialogHost host, string title, double maxWidth = double.PositiveInfinity)
    {
        if (!host.ShowsTitle)
            body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap, MaxWidth = maxWidth });
    }

    /// <summary>A dialog's body, padded as every dialog is.</summary>
    public static StackPanel Body(double spacing, double maxWidth = double.PositiveInfinity)
    {
        var body = new StackPanel { Spacing = spacing, MaxWidth = maxWidth };
        body.Bind(Layoutable.MarginProperty, body.GetResourceObservable("PeguDialogPadding"));
        return body;
    }

    /// <summary>Buttons in a row at the right, the last the one that acts.</summary>
    public static StackPanel Buttons(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.AddRange(buttons);
        return row;
    }

    /// <summary>*OK*, which closes the dialog (Enter and Escape too), focused once shown.</summary>
    public static Button Ok(Action<object?> close)
    {
        var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, IsCancel = true, Classes = { "filled", "primary" } };
        ok.Click += (_, _) => close(null);
        FocusWhenShown(ok);
        return ok;
    }

    /// <summary>*Cancel* (Escape); the default too, so Enter cancels, unless <paramref name="isDefault"/> is false.</summary>
    public static Button Cancel(Action onClick, bool isDefault = true)
    {
        var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, IsDefault = isDefault, Classes = { "text" } };
        cancel.Click += (_, _) => onClick();
        return cancel;
    }

    /// <summary>Focuses <paramref name="control"/> once it is on screen, in a window or an overlay alike.</summary>
    public static void FocusWhenShown(Control control, Action? then = null) =>
        control.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            control.Focus();
            then?.Invoke();
        });
}
