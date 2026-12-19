using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Fili.Peguwire.Shell;

/// <summary>
/// How much room a dialog takes: as much as its content asks (Fit), a tall form that scrolls itself
/// (Form: Settings), or a large reading area (Large: About).
/// </summary>
public enum DialogSize
{
    Fit,
    Form,
    Large,
}

/// <summary>
/// Where a dialog opens: a window of its own on the desktop (<see cref="WindowDialogHost"/>), an
/// overlay inside the one view on a phone or in a browser (<see cref="OverlayDialogHost"/>). A dialog
/// is built for its host: <c>build</c> gets the close action and returns the content.
/// </summary>
public interface IDialogHost
{
    /// <summary>
    /// True when the host puts the title above the content itself (an overlay card); a window shows
    /// it only in its small title bar, so a dialog repeats it as a heading there.
    /// </summary>
    bool ShowsTitle { get; }

    /// <summary>Shows the dialog until its content calls close; returns what close was given.</summary>
    Task<object?> ShowAsync(string title, Func<Action<object?>, Control> build, DialogSize size = DialogSize.Fit);
}

/// <summary>
/// Gives every dialog's content a key handler (tunnel) that runs <paramref name="chord"/> first: a chord that must
/// work wherever the person is, the companion's stop (FR-17), reaches a dialog in a window of its own too.
/// <paramref name="chord"/> returns true when it took the key. <paramref name="bar"/>, when it gives a control, is put
/// above the content: the stop's button, so a pointer or a screen reader reaches it in a dialog as the chord does.
/// </summary>
public sealed class ChordDialogHost(IDialogHost inner, Func<Avalonia.Input.KeyEventArgs, bool> chord, Func<Control?>? bar = null) : IDialogHost
{
    public bool ShowsTitle => inner.ShowsTitle;

    public Task<object?> ShowAsync(string title, Func<Action<object?>, Control> build, DialogSize size = DialogSize.Fit) =>
        inner.ShowAsync(title, close =>
        {
            Control content = build(close);
            if (bar?.Invoke() is { } top)
            {
                DockPanel.SetDock(top, Dock.Top);
                content = new DockPanel { Children = { top, content } };
            }
            content.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, (_, e) =>
            {
                if (!e.Handled && chord(e))
                    e.Handled = true;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            return content;
        }, size);
}

/// <summary>Reports a dialog that failed to open (its content threw) instead of losing it in a discarded task.</summary>
public sealed class ReportingDialogHost(IDialogHost inner, Action<Exception> failed) : IDialogHost
{
    public bool ShowsTitle => inner.ShowsTitle;

    public async Task<object?> ShowAsync(string title, Func<Action<object?>, Control> build, DialogSize size = DialogSize.Fit)
    {
        try
        {
            return await inner.ShowAsync(title, build, size);
        }
        catch (Exception e)
        {
            failed(e);
            return null;
        }
    }
}

/// <summary>Dialogs as modal windows over <paramref name="owner"/>.</summary>
public sealed class WindowDialogHost(Window owner) : IDialogHost
{
    /// <summary>A dialog window's own title bar and borders, in device-independent pixels, besides its content.</summary>
    const double WindowFrame = 48;

    public bool ShowsTitle => false;

    /// <summary>The dialogs open, newest last: a dialog opened from another is modal over that one.</summary>
    readonly List<Window> _open = [];

    public async Task<object?> ShowAsync(string title, Func<Action<object?>, Control> build, DialogSize size = DialogSize.Fit)
    {
        var parent = _open.Count > 0 ? _open[^1] : owner;
        var dialog = Build(parent, title, build, size);
        _open.Add(dialog);
        try
        {
            return await dialog.ShowDialog<object?>(parent);
        }
        finally
        {
            _open.Remove(dialog);
        }
    }

    static Window Build(Window owner, string title, Func<Action<object?>, Control> build, DialogSize size)
    {
        var dialog = new Window
        {
            Title = title,
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            // Modal: minimised, it would hide while still blocking its owner. Only a resizable one may maximise.
            CanMinimize = false,
            CanMaximize = size != DialogSize.Fit,
        };
        // Never taller or wider than what is visible on the owner's screen (a 1366x768 laptop has 720 px
        // above the taskbar): a taller dialog put its title bar, and its close button, off the top.
        var screen = owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
        PixelRect? work = screen?.WorkingArea;
        var screenScale = screen?.Scaling ?? 1;
        if (work is { } area)
            (dialog.MaxWidth, dialog.MaxHeight) = (area.Width / screenScale - 16, area.Height / screenScale - WindowFrame);
        if (size != DialogSize.Fit)
        {
            (dialog.Width, dialog.Height) = size == DialogSize.Large ? (860, 560) : (600, 680);
            (dialog.MinWidth, dialog.MinHeight) = (480, 400);
            dialog.Height = Math.Min(dialog.Height, dialog.MaxHeight);
            dialog.MinHeight = Math.Min(dialog.MinHeight, dialog.MaxHeight);
        }
        else
        {
            dialog.SizeToContent = SizeToContent.WidthAndHeight;
            dialog.CanResize = false;
            // CenterOwner places the window once, at its first measured size; a dialog whose content
            // changes (pairing: the form, then a large QR code) then grew down and right, off centre.
            // Centre it again on each size change, unless the person has moved it since, and keep it
            // on the screen (a maximized owner starts above and left of it).
            PixelPoint? placed = null;
            dialog.SizeChanged += (_, e) =>
            {
                if (placed is { } where && dialog.Position != where)
                    return;
                var scale = dialog.RenderScaling;
                var (w, h) = ((int)(e.NewSize.Width * scale), (int)(e.NewSize.Height * scale));
                var (ow, oh) = ((int)(owner.Bounds.Width * owner.RenderScaling), (int)(owner.Bounds.Height * owner.RenderScaling));
                var centre = new PixelPoint(owner.Position.X + (ow - w) / 2, owner.Position.Y + (oh - h) / 2);
                if (work is { } area)
                {
                    var frame = (int)(WindowFrame * scale);
                    centre = new PixelPoint(
                        Math.Clamp(centre.X, area.X, Math.Max(area.X, area.Right - w)),
                        Math.Clamp(centre.Y, area.Y, Math.Max(area.Y, area.Bottom - h - frame)));
                }
                dialog.Position = centre;
                placed = centre;
            };
        }

        var content = build(result => dialog.Close(result));
        // A short dialog scrolls rather than outgrow the screen; a form or a reading area scrolls itself.
        dialog.Content = size == DialogSize.Fit
            ? new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
            : content;
        // Escape cancels, as in the overlay and as the window's close button does; it bubbles, so an open
        // drop-down or a field that takes Escape itself goes first. On the window, so it works with focus
        // nowhere too (a step that replaced the focused button).
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
            {
                e.Handled = true;
                dialog.Close(null);
            }
        };
        // A keyboard starts at the first field, as in the overlay (not at whatever is docked first).
        dialog.Opened += (_, _) => Dispatcher.UIThread.Post(() => DialogFocus.FirstField(dialog), DispatcherPriority.Loaded);
        return dialog;
    }
}

/// <summary>Where keyboard focus starts in a dialog.</summary>
static class DialogFocus
{
    /// <summary>
    /// The first field (a form docks its buttons first, so not simply the first stop), else the first
    /// button; nothing when the content already put focus inside (a confirmation's Cancel). Text that
    /// can only be selected is not a field, nor is a page's tab (Settings starts at its first setting).
    /// A form whose usual starting field is not its first marks it with class <c>first-field</c> (New
    /// terminal's folder, below the computer and workspace).
    /// </summary>
    public static void FirstField(Visual root)
    {
        var focused = TopLevel.GetTopLevel(root)?.FocusManager?.GetFocusedElement() as Visual;
        if (focused is not null && root.IsVisualAncestorOf(focused))
            return;
        var stops = root.GetVisualDescendants().OfType<InputElement>()
            .Where(e => e.Focusable && e.IsEffectivelyVisible && e.IsEffectivelyEnabled && e is not (TextBlock or TabItem)).ToList();
        (stops.FirstOrDefault(e => e.Classes.Contains("first-field"))
            ?? stops.FirstOrDefault(e => e is not Button || e is ToggleButton)
            ?? stops.FirstOrDefault())?.Focus(NavigationMethod.Tab);
    }
}

/// <summary>
/// Dialogs inside the view: a scrim over everything, the dialog in a card with its title. Escape
/// cancels (closes with null), as a window's close button would. Dialogs stack. On a narrow view (a
/// phone) a short dialog takes the full width, and a form or a reading area the whole screen; Tab
/// stays inside the dialog, and focus goes back where it was when it closes.
/// </summary>
public sealed class OverlayDialogHost(Panel layer) : IDialogHost
{
    /// <summary>Narrower than this (a phone), dialogs fill the width, or the screen.</summary>
    public const double CompactWidth = 600;

    public bool ShowsTitle => true;

    /// <summary>
    /// The person uses a touch screen: a dialog takes focus on its card, with no ring and no field focused
    /// (a focused field would raise the on-screen keyboard over the dialog before anything is asked).
    /// </summary>
    public bool Touch { get; set; }

    /// <summary>The open dialogs' cancels, newest last.</summary>
    readonly List<Action> _cancels = [];

    /// <summary>A dialog is open: Escape is its own.</summary>
    public bool HasDialog => _cancels.Count > 0;

    /// <summary>Cancels the dialog on top (as Escape would; Android's Back); false when none is open.</summary>
    public bool CancelTop()
    {
        if (_cancels.Count == 0)
            return false;
        _cancels[^1]();
        return true;
    }

    public Task<object?> ShowAsync(string title, Func<Action<object?>, Control> build, DialogSize size = DialogSize.Fit)
    {
        var done = new TaskCompletionSource<object?>();
        Panel? frame = null;
        var returnTo = TopLevel.GetTopLevel(layer)?.FocusManager?.GetFocusedElement();
        Action? cancel = null;
        void Close(object? result)
        {
            if (frame is null || !layer.Children.Remove(frame))
                return;
            _cancels.Remove(cancel!);
            layer.IsVisible = layer.Children.Count > 0;
            (returnTo as InputElement)?.Focus();
            done.TrySetResult(result);
        }

        var content = build(Close);
        var card = new Border
        {
            Classes = { "paper", "elevation8" },
            Padding = new Thickness(0, 16, 0, 0),
            Margin = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = size == DialogSize.Large ? 900 : 640,
            Child = new DockPanel
            {
                Children =
                {
                    Top(new TextBlock { Text = title, Classes = { "h6" }, Margin = new Thickness(24, 0, 24, 4), TextWrapping = TextWrapping.Wrap }),
                    // A form or a reading area scrolls itself; a short dialog scrolls here on a small screen.
                    size == DialogSize.Fit
                        ? new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
                        : content,
                },
            },
        };
        var compact = layer.Bounds.Width is > 0 and < CompactWidth;
        if (size != DialogSize.Fit || compact)
            card.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (size != DialogSize.Fit)
            card.VerticalAlignment = VerticalAlignment.Stretch;
        // A form or a reading area on a phone is a screen of its own (Material's full-screen dialog).
        if (size != DialogSize.Fit && compact)
            (card.Margin, card.CornerRadius) = (default, default);

        var scrim = new Border
        {
            Background = layer.TryFindResource("PeguScrimBrush", out var brush) && brush is IBrush b ? b : new SolidColorBrush(Colors.Black, 0.45),
        };
        frame = new Panel { Children = { scrim, card } };
        // Tab and Shift+Tab go round the dialog, never to what is behind the scrim.
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
        frame.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
            {
                Close(null);
                e.Handled = true;
            }
        }, RoutingStrategies.Bubble);
        layer.Children.Add(frame);
        layer.IsVisible = true;
        _cancels.Add(cancel = () => Close(null));
        // Into the dialog, unless its content already put focus somewhere in it (a confirmation's Cancel):
        // with a keyboard, its first field (a form docks its buttons first, so not simply the first stop);
        // on a touch screen, the card itself.
        Dispatcher.UIThread.Post(() =>
        {
            var focused = TopLevel.GetTopLevel(card)?.FocusManager?.GetFocusedElement() as Visual;
            if (focused is not null && card.IsVisualAncestorOf(focused))
                return;
            if (Touch)
            {
                card.Focusable = true;
                card.Focus(NavigationMethod.Unspecified);
                return;
            }
            DialogFocus.FirstField(card);
        }, DispatcherPriority.Loaded);
        return done.Task;
    }

    static Control Top(Control c)
    {
        DockPanel.SetDock(c, Dock.Top);
        return c;
    }
}
