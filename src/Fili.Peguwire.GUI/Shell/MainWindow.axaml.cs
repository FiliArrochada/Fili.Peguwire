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
        Opened += (_, _) => FitToScreen();
        DataContextChanged += (_, _) =>
        {
            // The updater waits for this process; closing is the usual close (panes detach, nothing ends).
            if (ViewModel is { } vm)
            {
                vm.Updates.RestartRequested += Close;
                vm.StatusBar.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(StatusBarViewModel.NeedsYouCount) or nameof(StatusBarViewModel.DoneCount))
                        ShowBadge();
                };
            }
        };
        // The badge is drawn for the screen's scaling and in the theme's colours, and needs the taskbar button.
        Opened += (_, _) => ShowBadge(force: true);
        ScalingChanged += (_, _) => ShowBadge(force: true);
        ActualThemeVariantChanged += (_, _) => ShowBadge(force: true);
    }

    MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>A window taller or wider than its screen's working area shrinks to it (<see cref="WindowFit"/>).</summary>
    void FitToScreen()
    {
        if (WindowState != WindowState.Normal || Screens.ScreenFromVisual(this) is not { } screen)
            return;
        if (WindowFit.On(screen.WorkingArea, screen.Scaling, Width, Height, MinWidth, MinHeight) is not { } fit)
            return;
        Width = fit.Width;
        Height = fit.Height;
        Position = fit.Position;
    }

    /// <summary>The app icon's badge, where the head has one (the taskbar on Windows).</summary>
    public Common.IAppBadge? Badge { get; init; }

    (int NeedsYou, int Done) _badgeShown;

    /// <summary>Puts the counts on the app's icon (<see cref="AppBadgeArt"/>), only when they changed unless forced.</summary>
    void ShowBadge(bool force = false)
    {
        if (Badge is null || ViewModel is not { } vm || !IsVisible)
            return;
        var counts = (vm.StatusBar.NeedsYouCount, vm.StatusBar.DoneCount);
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
