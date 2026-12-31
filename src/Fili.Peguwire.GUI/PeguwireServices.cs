using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using HerdrNet;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire;

/// <summary>What a head decided before the services are built: which settings, and which core.</summary>
/// <param name="Settings">The settings file this run reads and writes.</param>
/// <param name="Profile">The saved connection to use, or null for this machine's core.</param>
/// <param name="Session">The core's session name on this machine (null: the default).</param>
/// <param name="HcPath">Where <c>hc</c> is (null: found on the PATH).</param>
/// <param name="Transport">How to reach a local core.</param>
/// <param name="AllComputers">
/// Show every saved computer besides the primary (a desktop not asked for one computer,
/// docs/design/16); false: only the primary.
/// </param>
/// <param name="TestRun">
/// Started with <c>--session</c>: a test run on a scratch core, which leaves every computer's reporter alone (D123).
/// </param>
public sealed record PeguwireStart(SettingsStore Settings, ConnectionProfile? Profile, string? Session, string? HcPath,
    HerdrTransportPreference Transport = HerdrTransportPreference.DirectThenHcConnect, bool AllComputers = false, bool TestRun = false);

/// <summary>The services every head shares. A head adds logging and its own platform services after this.</summary>
public static class PeguwireServices
{
    /// <summary>
    /// Registers the connection, the view models and the stand-ins for platform services
    /// (<see cref="IWindowLauncher"/>, <see cref="Updates.IUpdateClient"/>): a head replaces those it has.
    /// </summary>
    public static IServiceCollection AddPeguwire(this IServiceCollection services, PeguwireStart start)
    {
        var settings = start.Settings;
        services.AddHerdr(o =>
        {
            o.Session = start.Session;
            o.HcPath = start.HcPath;
            o.Command = start.Profile?.Arguments;
            o.Transport = start.Transport;
            o.Connection = MachineFactory.ConnectionOptions();
        });
        // A head that can run a command and show its questions (ICommandEnvironment, the desktop) lets a
        // one-computer --profile run's ssh ask too (ADR-0016).
        services.AddOptions<HerdrOptions>().PostConfigure<IServiceProvider>((o, p) =>
        {
            if (start.Profile is { } profile)
                MachineFactory.AskThrough(o, profile.Name, p.GetService<ICommandEnvironment>());
        });
        services.AddSingleton<SshQuestions>();
        services.AddSingleton(settings);
        services.AddSingleton(start);
        // A phone's or a page's core is always on another machine: its folders are not this device's.
        services.AddSingleton(p => new ActiveConnection(start.Profile, Elsewhere: !(p.GetService<CoreAccess>() ?? CoreAccess.Available).OnComputer));
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<ConnectionViewModel>();
        services.AddSingleton<IMachineSource, CoreMachineSource>();
        services.AddSingleton<MachinesViewModel>();
        services.AddSingleton<TerminalListViewModel>();
        services.AddSingleton<Workspaces.WorkspaceStore>();
        services.AddSingleton<ITerminalActions, CoreTerminalActions>();
        services.AddSingleton<Pasture.FlockStore>();
        // The window's computers (docs/design/16): the primary is made of the services above; on a
        // desktop showing every computer, each saved connection gets its own (MachineFactory).
        services.AddSingleton<MachineFactory>();
        services.AddSingleton(p => new Machine(start.Profile is { } profile ? Machine.ProfileKey(profile.Name) : Machine.LocalKey,
            p.GetRequiredService<ActiveConnection>(), p.GetRequiredService<ConnectionSupervisor>(), p.GetRequiredService<ConnectionViewModel>(),
            p.GetRequiredService<TerminalListViewModel>(), p.GetRequiredService<Workspaces.WorkspaceStore>(),
            p.GetRequiredService<MachinesViewModel>(), p.GetRequiredService<ITerminalActions>(),
            p.GetRequiredService<Pasture.FlockStore>()));
        services.AddSingleton(p => start.AllComputers
            ? new MachineRegistry(p.GetRequiredService<Machine>(), () => settings.Current.Connections, p.GetRequiredService<MachineFactory>().Create,
                (profile, off) => settings.Update(s => s with { Connections = ConnectionProfile.Turned(s.Connections, profile, off) }))
            : new MachineRegistry(p.GetRequiredService<Machine>()));
        // Each pane reads the font when it opens: a saved change shows when the panes reattach.
        services.AddSingleton<Func<ITerminalView>>(() => new DevolutionsTerminalView(settings.Current.FontFace, settings.Current.FontSize));
        services.AddSingleton<IWindowLauncher, NoWindowLauncher>();
        services.AddSingleton<ILocalProcesses, NoLocalProcesses>();
        // Built when first asked for: by then the app speaks the person's language.
        services.AddSingleton<Updates.IUpdateClient>(_ => new Updates.NoUpdateClient(Tr.Updates_Store));
        services.AddSingleton<Updates.UpdatesViewModel>();
        services.AddSingleton<MainViewModel>();
        // A companion's proposals (design 29): one book, confirmed only through the gate, by a button.
        services.AddSingleton(_ => new Companion.Proposals.ProposalBook());
        services.AddSingleton<Companion.Proposals.ConsentGate>();
        services.TryAddSingleton(CoreAccess.Available);
        return services;
    }

    /// <summary>
    /// The services of a single-view head (phone, browser): this platform's settings file, logging to
    /// the debug output, and the reason it cannot reach a core, if it cannot. The connection is not
    /// started here: a head that can reach a core starts it (<see cref="StartConnection"/>). A head
    /// whose file system does not last (the browser) passes its own <paramref name="settings"/>.
    /// </summary>
    public static IServiceProvider BuildSingleView(string? unavailable, Action<IServiceCollection>? platform = null, SettingsStore? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddDebug());
        services.AddSingleton(new CoreAccess(unavailable, OnComputer: false));
        services.AddPeguwire(new PeguwireStart(settings ?? new SettingsStore(), Profile: null, Session: null, HcPath: null));
        platform?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>Starts the connection supervisor without a generic host (what <c>host.Start()</c> does on the desktop).</summary>
    public static Task StartConnection(IServiceProvider services, CancellationToken cancellationToken = default) =>
        Task.WhenAll(services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().Select(s => s.StartAsync(cancellationToken)));

    /// <summary>Hands <paramref name="services"/> to the <see cref="App"/> Avalonia is about to create.</summary>
    public static Avalonia.AppBuilder ConfigurePeguwire(this Avalonia.AppBuilder builder, IServiceProvider services)
    {
        App.HeadServices = services;
        return builder;
    }
}
