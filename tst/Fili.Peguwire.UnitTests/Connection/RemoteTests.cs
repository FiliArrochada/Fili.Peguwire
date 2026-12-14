using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

public class CommandLineTests
{
    [Theory]
    [InlineData("ssh box hc connect", new[] { "ssh", "box", "hc", "connect" })]
    [InlineData("  ssh   -p 2222  dev@127.0.0.1 hc connect --session work ", new[] { "ssh", "-p", "2222", "dev@127.0.0.1", "hc", "connect", "--session", "work" })]
    [InlineData("\"C:\\Program Files\\OpenSSH\\ssh.exe\" box hc connect", new[] { @"C:\Program Files\OpenSSH\ssh.exe", "box", "hc", "connect" })]
    [InlineData(@"C:\Windows\System32\OpenSSH\ssh.exe -i C:\keys\id box", new[] { @"C:\Windows\System32\OpenSSH\ssh.exe", "-i", @"C:\keys\id", "box" })]
    [InlineData("ssh box 'hc connect --session \"a b\"'", new[] { "ssh", "box", "hc connect --session \"a b\"" })]
    [InlineData("say \"he said \\\"hi\\\"\"", new[] { "say", "he said \"hi\"" })]
    [InlineData("a''b \"\"", new[] { "ab", "" })]
    public void Splits_like_a_shell_but_keeps_windows_paths(string line, string[] expected) =>
        Assert.Equal(expected, CommandLine.Split(line));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("ssh 'box")]
    [InlineData("ssh \"box")]
    public void Nothing_to_run_or_an_open_quote_is_null(string? line) => Assert.Null(CommandLine.Split(line));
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
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"));
    string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Profiles_round_trip_and_find_by_name_ignoring_case()
    {
        new SettingsStore(FilePath).Update(s => s with { Connections = [new("vm", "ssh -p 2222 dev@127.0.0.1 hc connect") { Badge = "V", Accent = 4 }] });

        var read = new SettingsStore(FilePath).Current;
        Assert.Equal(["ssh", "-p", "2222", "dev@127.0.0.1", "hc", "connect"], read.FindConnection("VM")!.Arguments);
        Assert.Equal(("V", 4), (read.FindConnection("vm")!.Badge, read.FindConnection("vm")!.Accent));
        Assert.DoesNotContain("arguments", File.ReadAllText(FilePath)); // computed, never stored
    }

    [Fact]
    public void A_write_applies_to_what_another_window_wrote_since()
    {
        var first = new SettingsStore(FilePath);
        var second = new SettingsStore(FilePath);
        _ = first.Current;
        _ = second.Current; // both have read the (missing) file

        first.Update(s => s with { Theme = Themes.Light });
        second.Update(s => s with { LastViewByCore = new() { ["core"] = new("w", "t") } });

        var both = new SettingsStore(FilePath).Current;
        Assert.Equal(Themes.Light, both.Theme); // not lost to the second window's older copy
        Assert.Equal(new LastView("w", "t"), both.LastViewByCore["core"]);
    }

    [Fact]
    public void The_window_checks_names_commands_and_badges()
    {
        var vm = new SettingsViewModel(new AppSettings { Connections = [new("vm", "ssh vm hc connect")] }, _ => { }, mac: false);

        vm.AddConnectionCommand.Execute(null);
        var added = vm.Connections[1];
        Assert.Null(vm.Build());
        Assert.Equal("Give it a name.", added.Error);

        added.Name = "VM";
        added.Command = "ssh other hc connect";
        Assert.Null(vm.Build());
        Assert.Equal("That name is taken.", added.Error);

        added.Name = "other";
        added.Command = "ssh 'other";
        Assert.Null(vm.Build());
        Assert.Equal("A quote is not closed.", added.Error);

        added.Command = "ssh other hc connect";
        added.Badge = "o-1";
        Assert.Null(vm.Build());
        Assert.Equal("A badge is up to three letters or digits.", added.Error);

        added.Badge = "ot";
        added.Accent = AccentChoice.Of(2);
        vm.LocalBadge = "me";
        vm.Sidebar = vm.SidebarChoices[1];
        var saved = vm.Build()!;
        Assert.Equal(["vm", "other"], saved.Connections.Select(c => c.Name));
        Assert.Equal(("OT", 2), (saved.Connections[1].Badge, saved.Connections[1].Accent));
        Assert.Equal((null, null), (saved.Connections[0].Badge, saved.Connections[0].Accent));   // blank and automatic
        Assert.Equal(("ME", null), (saved.LocalBadge, saved.LocalAccent));
        Assert.Equal(SidebarLooks.OneList, saved.Sidebar);

        vm.Connections[0].RemoveCommand.Execute(null);
        Assert.Equal(["other"], vm.Build()!.Connections.Select(c => c.Name));
    }

    [Fact]
    public void A_badge_from_settings_replaces_the_initials_and_blank_gives_them_back()
    {
        var machine = new Machine(Machine.ProfileKey("scratch-b"), new ActiveConnection(new("scratch-b", "x")), null!, null!,
            new TerminalListViewModel(new InlineDispatcher()), null!, null!, null!);

        machine.SetBadge("bx", 3);
        Assert.Equal(("BX", 3), (machine.Badge.Text, machine.Badge.Accent));

        machine.SetBadge(" ", null);
        Assert.Equal(("SB", MachineBadge.AccentOf("profile:scratch-b")), (machine.Badge.Text, machine.Badge.Accent));
    }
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

    [Fact]
    public void A_dropped_remote_line_offers_reconnect_and_says_it_may_start_the_core()
    {
        var vm = Create(new ConnectionProfile("vm", "ssh vm hc connect"), out _);

        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, new HerdrConnectionException("ssh exited"), 1, null));

        Assert.Equal("Reconnect", vm.ActionText);
        Assert.True(vm.HasBanner);
        Assert.Contains("Lost the connection to vm: ssh exited.", vm.Banner);
        Assert.Contains("starts Herdr Core there if it was stopped", vm.Banner);
        Assert.Equal("Disconnected from vm", vm.Footer);
    }

    [Fact]
    public void An_error_with_no_words_still_gives_a_reason_never_an_empty_one()
    {
        var vm = Create(new ConnectionProfile("vm", "ssh vm hc connect"), out _);

        // A browser's socket error can carry no message: "vm: ." read as a reason left out by mistake.
        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, new HerdrConnectionException(" "), 1, null));
        Assert.Contains("Lost the connection to vm: no reason was given. Its terminals", vm.Banner);

        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connecting, new HerdrConnectionException(""), 1, null));
        Assert.StartsWith("Cannot reach vm: no reason was given", vm.Banner);

        // No error at all: no reason clause.
        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, null, 1, null));
        Assert.Contains("Lost the connection to vm. Its terminals", vm.Banner);
    }

    [Fact]
    public void A_remote_core_never_shows_the_install_banner()
    {
        var vm = Create(new ConnectionProfile("vm", "ssh vm hc connect"), out _);
        vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.NotInstalled, null, 1, null));
        Assert.False(vm.IsNotInstalled); // installing hc here would not help a core over there
    }
}

public sealed class MachinesViewModelTests
{
    sealed class FakeMachines : IMachineSource
    {
        public IReadOnlyList<MachineView>? Machines { get; set; } = [];
        public List<string> Dialled { get; } = [];
        public MachineView? DialResult { get; set; }

        public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult(Machines);

        public Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default)
        {
            Dialled.Add(machine);
            return DialResult is { } r ? Task.FromResult(r) : Task.FromException<MachineView>(new HerdrConnectionException("ssh: no route to host"));
        }
    }

    static MachineView Machine(string name, string state, string? why = null) =>
        new() { Name = name, Target = $"me@{name}", Id = name, Host = name + ".lan", Version = "0.1.18", State = state, Why = why };

    [Fact]
    public async Task Lists_on_connect_then_polls_until_disconnected()
    {
        var source = new FakeMachines { Machines = [Machine("rohan", "connected"), Machine("gondor", "unreachable", "ssh: timeout")] };
        var ui = new InlineDispatcher();
        var vm = new MachinesViewModel(source, ui, NullLogger.Instance);

        vm.ConnectionChanged(true);
        await Task.Yield();

        Assert.True(vm.HasMachines);
        Assert.Equal("Machines · 1 not connected", vm.Header);
        var gondor = vm.Items[1];
        Assert.Equal(("gondor.lan · unreachable · hc 0.1.18", "ssh: timeout", true, false), (gondor.Detail, gondor.Why, gondor.CanReconnect, gondor.IsConnected));
        Assert.Equal(MachinesViewModel.PollInterval, Assert.Single(ui.Due).Delay);

        source.Machines = [Machine("rohan", "connected")];
        ui.FireDue();
        await Task.Yield();
        Assert.Equal("rohan", Assert.Single(vm.Items).Name);
        Assert.Equal("Machines", vm.Header);

        vm.ConnectionChanged(false); // the polling stops with the connection; the list stays (last known)
        Assert.Equal(0, ui.FireDue());
        Assert.Single(vm.Items);
    }

    [Fact]
    public void A_machine_whose_programs_stop_at_logout_says_how_to_keep_them()
    {
        var vm = new MachinesViewModel(new FakeMachines(), new InlineDispatcher(), NullLogger.Instance);
        vm.Apply([
            Machine("rohan", "connected") with { KeepsRunningAfterLogout = false, LogoutLingerUser = "me" },
            Machine("gondor", "connected") with { KeepsRunningAfterLogout = false },
            Machine("shire", "connected") with { KeepsRunningAfterLogout = true, LogoutLingerUser = "me" },
            Machine("bree", "connected"), // before 0.1.21, or not known: nothing to say
        ]);

        Assert.Equal("Programs stop when the last login of me ends; to keep them: loginctl enable-linger me", vm.Items[0].LogoutNote);
        Assert.Equal("Programs stop when the last login ends", vm.Items[1].LogoutNote);
        Assert.Equal(("", ""), (vm.Items[2].LogoutNote, vm.Items[3].LogoutNote));

        vm.Apply([Machine("rohan", "connected") with { KeepsRunningAfterLogout = true }]); // lingering turned on
        Assert.Equal("", vm.Items[0].LogoutNote);
    }

    [Fact]
    public async Task Reconnect_dials_only_on_request_and_shows_why_it_failed()
    {
        var source = new FakeMachines { Machines = [Machine("gondor", "needs_login")] };
        var vm = new MachinesViewModel(source, new InlineDispatcher(), NullLogger.Instance);
        vm.ConnectionChanged(true);
        await Task.Yield();
        Assert.Empty(source.Dialled); // listing never dials

        var gondor = vm.Items[0];
        Assert.Equal("gondor.lan · needs a login (hc machine login) · hc 0.1.18", gondor.Detail);
        await vm.ReconnectCommand.ExecuteAsync(gondor);
        Assert.Equal(["gondor"], source.Dialled);
        Assert.Equal("gondor: ssh: no route to host", vm.Error);

        source.DialResult = Machine("gondor", "connected");
        await vm.ReconnectCommand.ExecuteAsync(gondor);
        Assert.True(gondor.IsConnected);
        Assert.Equal(("", "Machines"), (vm.Error, vm.Header));
    }
}
