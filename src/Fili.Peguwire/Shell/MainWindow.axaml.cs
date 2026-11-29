using Avalonia.Controls;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The desktop window around <see cref="MainView"/>: the drawn title bar, the window's activity (P8),
/// dialogs as windows, and closing, which detaches every pane first. Nothing ends (ADR-0009).
/// </summary>
public partial class MainWindow : Window
{
    bool _detached;

    public MainWindow()
    {
        InitializeComponent();
        if (Common.PlatformDefaults.ExtendIntoTitleBar)
        {
            // The tab bar and the sidebar's top band are the title bar: same height, drag on empty space.
            ExtendClientAreaTitleBarHeightHint = 44;
            ExtendClientAreaToDecorationsHint = true;
        }
        View.Dialogs = new WindowDialogHost(this);
        Closing += OnClosing;
        Activated += (_, _) => ViewModel?.WindowActive(true);
        Deactivated += (_, _) => ViewModel?.WindowActive(false);
        // A window that opens without the focus (started at sign-in, behind another) gets no Deactivated:
        // without this it would count as in front, mark what it shows read and keep its alerts to itself.
        Opened += (_, _) => ViewModel?.WindowActive(IsActive);
        DataContextChanged += (_, _) =>
        {
            // The updater waits for this process; closing is the usual close (panes detach, nothing ends).
            if (ViewModel is { } vm)
            {
                vm.Updates.RestartRequested += Close;
                vm.PastureRequested += ShowPasture;
                // Keep on top, changed in Settings, applies to an open Pasture at once.
                vm.SettingsApplied += _ => _pasture?.Topmost = vm.PastureOnTop;
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(MainViewModel.NeedsYouCount) or nameof(MainViewModel.DoneCount))
                        ShowBadge();
                };
            }
        };
        // The badge is drawn for the screen's scaling and in the theme's colours, and needs the taskbar button.
        Opened += (_, _) => ShowBadge(force: true);
        ScalingChanged += (_, _) => ShowBadge(force: true);
        ActualThemeVariantChanged += (_, _) => ShowBadge(force: true);
        // Opened with the main window when the person asked (Settings), after it, so it comes up beside.
        Opened += (_, _) =>
        {
            if (ViewModel is { PastureAtStart: true })
                Avalonia.Threading.Dispatcher.UIThread.Post(ShowPasture, Avalonia.Threading.DispatcherPriority.Background);
        };
        Closed += (_, _) => _pasture?.Close();
    }

    Pasture.PastureWindow? _pasture;

    /// <summary>The Pasture's window: one, brought forward if open; a sheep opens its terminal here.</summary>
    void ShowPasture()
    {
        if (ViewModel is not { } vm)
            return;
        if (_pasture is null)
        {
            _pasture = new Pasture.PastureWindow(vm.Pasture, new Pasture.MainPastureHost(vm, Activate),
                vm.PasturePlace, vm.PastureOnTop, vm.SavePasturePlace);
            _pasture.Closed += (_, _) => _pasture = null;
            _pasture.Show();
        }
        _pasture.Activate();
    }

    MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>The app icon's badge, where the head has one (the taskbar on Windows).</summary>
    public Common.IAppBadge? Badge { get; init; }

    (int NeedsYou, int Done) _badgeShown;

    /// <summary>Puts the counts on the app's icon (<see cref="AppBadgeArt"/>), only when they changed unless forced.</summary>
    void ShowBadge(bool force = false)
    {
        if (Badge is null || ViewModel is not { } vm || !IsVisible)
            return;
        var counts = (vm.NeedsYouCount, vm.DoneCount);
        if (!force && counts == _badgeShown)
            return;
        _badgeShown = counts;
        Badge.Show(this, AppBadgeArt.Png(counts.NeedsYouCount, counts.DoneCount, RenderScaling),
            AppBadgeArt.Description(counts.NeedsYouCount, counts.DoneCount));
    }

    /// <summary>
    /// Reads the graphics renderer's name once OpenGL draws this window, then removes the probe
    /// (automatic rendering, <see cref="Settings.Rendering"/>). Without OpenGL it never answers.
    /// </summary>
    public void ProbeRenderer(Action<string?> found)
    {
        RendererProbe? probe = null;
        probe = new RendererProbe(renderer =>
        {
            Root.Children.Remove(probe!);
            found(renderer);
        })
        {
            Width = 1,
            Height = 1,
            IsHitTestVisible = false,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
        };
        Root.Children.Add(probe);
    }

    /// <summary>Closing detaches first (CLOSE on every pane's stream), then closes for real. Nothing ends.</summary>
    async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_detached || ViewModel is not { } vm)
            return;
        e.Cancel = true;
        _detached = true;
        try
        {
            await vm.CloseAsync();
            vm.Updates.Closing(); // a ready update applies once this process has exited
        }
        finally
        {
            Close();
        }
    }
}
