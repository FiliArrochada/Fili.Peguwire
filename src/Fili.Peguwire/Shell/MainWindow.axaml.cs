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
        DataContextChanged += (_, _) =>
        {
            // The updater waits for this process; closing is the usual close (panes detach, nothing ends).
            if (ViewModel is { } vm)
                vm.Updates.RestartRequested += Close;
        };
    }

    MainViewModel? ViewModel => DataContext as MainViewModel;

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
