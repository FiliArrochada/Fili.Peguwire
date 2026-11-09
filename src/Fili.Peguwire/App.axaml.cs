using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fili.Peguwire;

public partial class App : Application
{
    readonly IServiceProvider? _services;

    /// <summary>For the XAML previewer.</summary>
    public App()
    {
    }

    public App(IServiceProvider services) => _services = services;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (_services is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ApplyTheme(_services.GetRequiredService<SettingsStore>().Current.Theme);
            desktop.MainWindow = new MainWindow { DataContext = _services.GetRequiredService<MainViewModel>() };
            // Only now: touching Dispatcher.UIThread from another thread before Avalonia starts binds it there.
            _services.GetService<Common.UiLagMonitor>()?.Start();
            _services.GetRequiredService<Updates.UpdatesViewModel>().Start();
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Sets the app theme from a <see cref="Themes"/> word (null: dark). The terminals keep their own colours.</summary>
    public static void ApplyTheme(string? theme)
    {
        if (Current is { } app)
            app.RequestedThemeVariant = theme switch
            {
                Themes.System => ThemeVariant.Default,
                Themes.Light => ThemeVariant.Light,
                _ => ThemeVariant.Dark,
            };
    }
}
