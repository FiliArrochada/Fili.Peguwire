using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// The Pasture in a window of its own (docs/design/20, D2), to keep beside the work: on a second
/// screen or a corner of this one. Its title says how many need the shepherd, so a taskbar shows it
/// too. Closing it ends nothing; it only stops watching.
/// </summary>
public sealed class PastureWindow : Window
{
    readonly PastureViewModel _pasture;

    /// <summary>
    /// <paramref name="host"/> opens a sheep's terminal in the main window and brings that forward, and
    /// moves a sheep dragged to another paddock. It opens at <paramref name="place"/> when that is still
    /// on a screen, and <paramref name="savePlace"/> hears where it was when it closes.
    /// </summary>
    public PastureWindow(PastureViewModel pasture, IPastureHost host,
        WindowPlace? place = null, bool onTop = false, Action<WindowPlace>? savePlace = null)
    {
        _pasture = pasture;
        Width = place?.Width ?? 720;
        Height = place?.Height ?? 480;
        MinWidth = 240;
        MinHeight = 200;
        Topmost = onTop;
        if (place is not null)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(place.X, place.Y);
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        Content = new PastureView(pasture, host);
        UpdateTitle();
        pasture.PropertyChanged += OnPastureChanged;
        // A screen unplugged since: back to the middle of one there is, never off every screen.
        Opened += (_, _) =>
        {
            if (place is not null && !OnAScreen(new PixelRect(Position, PixelSize.FromSize(ClientSize, DesktopScaling))))
                Position = Screens.Primary is { } screen
                    ? screen.WorkingArea.Center - new PixelPoint((int)(Width * DesktopScaling / 2), (int)(Height * DesktopScaling / 2))
                    : default;
        };
        Closing += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
                savePlace?.Invoke(new WindowPlace { X = Position.X, Y = Position.Y, Width = Width, Height = Height });
        };
        // The shepherd stays out while either Peguwire window is active (design 23 G15).
        Activated += (_, _) => pasture.PastureWindowActive(true);
        Deactivated += (_, _) => pasture.PastureWindowActive(false);
        Closed += (_, _) =>
        {
            pasture.PropertyChanged -= OnPastureChanged;
            pasture.PastureWindowActive(false);
        };
    }

    /// <summary>Whether enough of <paramref name="rect"/> lies on a screen to grab its title bar.</summary>
    bool OnAScreen(PixelRect rect) =>
        Screens.All.Any(s => s.WorkingArea.Intersect(rect) is { Width: >= 100, Height: >= 40 });

    void OnPastureChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PastureViewModel.NeedsYouCount))
            UpdateTitle();
    }

    void UpdateTitle() => Title = _pasture.NeedsYouCount > 0
        ? $"{Tr.Pasture_Title} — {Count(_pasture.NeedsYouCount, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}"
        : Tr.Pasture_Title;
}
