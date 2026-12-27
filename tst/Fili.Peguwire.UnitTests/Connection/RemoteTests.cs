using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the GUI (its service registration), which the core tests do not reference.
public class CommandLineTests
{
}

/// <summary>A phone or a page has no core of its own: whatever it reaches is another machine, so its folders mean nothing there.</summary>
public class CoreElsewhereTests
{
    static SettingsStore Scratch() => new(Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"), "settings.json"));

    [Fact]
    public void A_single_view_head_counts_the_core_it_reaches_as_another_machine()
    {
        using var services = (ServiceProvider)PeguwireServices.BuildSingleView(null, settings: Scratch());
        Assert.True(services.GetRequiredService<ActiveConnection>().IsRemote);
    }

    [Fact]
    public void A_desktop_on_its_own_core_is_local_and_a_profile_is_remote()
    {
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddPeguwire(new PeguwireStart(Scratch(), Profile: null, Session: null, HcPath: null));
        using var services = collection.BuildServiceProvider();
        Assert.False(services.GetRequiredService<ActiveConnection>().IsRemote);
        Assert.True(new ActiveConnection(new ConnectionProfile("box", "ssh box hc connect")).IsRemote);
    }
}

public sealed class ConnectionSettingsTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-remote-");
    string FilePath => Path.Combine(_dir.Path, "settings.json");

    public void Dispose() => _dir.Dispose();

}

public sealed class RemoteConnectionViewModelTests
{
    static ConnectionViewModel Create(ConnectionProfile? profile, out ConnectionSupervisor supervisor)
    {
        var options = new HerdrOptions { Command = profile?.Arguments };
        supervisor = new ConnectionSupervisor(options);
        var dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"));
        return new ConnectionViewModel(supervisor, Options.Create(options), new SettingsStore(Path.Combine(dir, "settings.json")), new InlineDispatcher(),
            new ActiveConnection(profile));
    }

}

public sealed class MachinesViewModelTests
{
    static MachineView Machine(string name, string state, string? why = null) =>
        new() { Name = name, Target = $"me@{name}", Id = name, Host = name + ".lan", Version = "0.1.18", State = state, Why = why };

}
