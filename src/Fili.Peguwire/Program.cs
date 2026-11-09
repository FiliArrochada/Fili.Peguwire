using Avalonia;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using HerdrNet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Velopack;

namespace Fili.Peguwire;

internal static class Program
{
    // Synchronous and STA: Avalonia on Windows needs it.
    //   Fili.Peguwire [--profile NAME | --local] [--session NAME] [--hc PATH] [--transport auto|direct|hc-connect] [--log FILE]
    // --profile connects through a saved connection (ssh box hc connect); --local to this machine's core,
    // whatever the settings start with. --session overrides the saved session for this run only (a
    // scratch core while developing) and means this machine.
    [STAThread]
    public static int Main(string[] args)
    {
        // First, before anything else: the installer and updater run the app with their own arguments
        // (install, update, uninstall hooks) and expect it to exit. A downloaded update is not applied at
        // start (that would restart the app on its own, without this run's arguments): it applies on
        // Restart to update, or quietly when the window closes (UpdatesViewModel).
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        // --local is a bare switch: the configuration reads switches as key/value pairs.
        var local = args.Contains("--local");
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [.. args.Where(a => a != "--local")], DisableDefaults = false });
        var settings = new SettingsStore();
        var session = builder.Configuration["session"] ?? settings.Current.Session;
        var hcPath = builder.Configuration["hc"] ?? settings.Current.HcPath;

        ConnectionProfile? profile = null;
        if (builder.Configuration["profile"] is { Length: > 0 } asked)
        {
            profile = settings.Current.FindConnection(asked);
            if (profile?.Arguments is null)
            {
                Console.Error.WriteLine(profile is null ? $"No connection called {asked} in the settings." : $"The connection {asked} has no usable command.");
                return 2;
            }
        }
        else if (!local && builder.Configuration["session"] is null)
        {
            profile = settings.Current.FindConnection(settings.Current.StartWith) is { Arguments: not null } start ? start : null;
        }

        // The defaults would also write warnings to the Windows Event Log; the debugger's output is enough.
        // Nothing logged ever holds terminal bytes or call parameters.
        builder.Logging.ClearProviders();
        builder.Logging.AddDebug();
        if (builder.Configuration["log"] is { Length: > 0 } logFile)
        {
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddProvider(new FileLoggerProvider(logFile));
            builder.Services.AddSingleton<UiLagMonitor>();
        }

        builder.Services.AddHerdr(o =>
        {
            o.Session = session;
            o.HcPath = hcPath;
            o.Command = profile?.Arguments;
            o.Transport = builder.Configuration["transport"] switch
            {
                "direct" => HerdrTransportPreference.Direct,
                "hc-connect" => HerdrTransportPreference.HcConnect,
                _ => HerdrTransportPreference.DirectThenHcConnect,
            };
            o.Connection = new HerdrConnectionOptions
            {
                RequiredMethods = [HerdrMethods.TerminalAttach, HerdrMethods.EventsSubscribe, HerdrMethods.TerminalList,
                                   HerdrMethods.DocGet, HerdrMethods.DocSet, HerdrMethods.TerminalLabel],
            };
        });
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(new ActiveConnection(profile));
        builder.Services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        builder.Services.AddSingleton<ConnectionViewModel>();
        builder.Services.AddSingleton<IMachineSource, CoreMachineSource>();
        builder.Services.AddSingleton<MachinesViewModel>();
        builder.Services.AddSingleton<TerminalListViewModel>();
        builder.Services.AddSingleton<Workspaces.WorkspaceStore>();
        builder.Services.AddSingleton<ITerminalActions, CoreTerminalActions>();
        // Each pane reads the font when it opens: a saved change shows when the panes reattach.
        builder.Services.AddSingleton<Func<ITerminalView>>(() => new DevolutionsTerminalView(settings.Current.FontFace, settings.Current.FontSize));
        builder.Services.AddSingleton<Updates.IUpdateClient, Updates.VelopackUpdateClient>();
        builder.Services.AddSingleton<Updates.UpdatesViewModel>();
        builder.Services.AddSingleton<MainViewModel>();

        using var host = builder.Build();
        host.Start(); // starts the connection supervisor
        try
        {
            return BuildAvaloniaApp(host.Services).StartWithClassicDesktopLifetime(args);
        }
        catch (Exception e)
        {
            host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Fili.Peguwire.Program").LogCritical(e, "The app failed");
            throw;
        }
        finally
        {
            // Disposes the connection: CLOSE on any stream still open. Every program keeps running.
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
    }

    static AppBuilder BuildAvaloniaApp(IServiceProvider services) =>
        AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .LogToTrace();

    /// <summary>Used by the XAML previewer, which needs a parameterless builder.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
