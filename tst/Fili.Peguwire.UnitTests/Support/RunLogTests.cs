using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>The always-on log's switch (small or detailed, changed live), Settings' Log section and Copy diagnostics.</summary>
public sealed class RunLogTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-run-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    string File(string name) => Path.Combine(_dir, name);

    [Theory]
    [InlineData("Fili.Peguwire.Pairing.PairingCheck", LogLevel.Information, true)]
    [InlineData("Fili.Peguwire.Transport.LoggedCarrier", LogLevel.Information, true)]
    [InlineData("Fili.Peguwire.Transport.LoggedCarrier", LogLevel.Debug, false)]
    [InlineData("Fili.Peguwire.PairingSomethingElse", LogLevel.Information, false)]
    [InlineData("Fili.Peguwire.Shell.MainViewModel", LogLevel.Information, false)]
    [InlineData("Fili.Peguwire.Shell.MainViewModel", LogLevel.Warning, true)]
    [InlineData("HerdrNet.Transport.HcConnectTransport", LogLevel.Warning, false)]
    [InlineData("HerdrNet.Transport.HcConnectTransport", LogLevel.Error, true)]
    public void The_small_log_keeps_warnings_and_how_pairing_and_connections_went(string category, LogLevel level, bool kept) =>
        Assert.Equal(kept, new RunLog(File("x.log"), detailed: false).Allows(category, level));

    [Fact]
    public void Turned_detailed_mid_run_the_file_takes_everything_from_then_on()
    {
        var run = new RunLog(File("live.log"), detailed: false);
        var logger = new FileLoggerProvider(run.File, run: run).CreateLogger("Fili.Peguwire.Shell.MainViewModel");
        var failure = new IOException("could not read /home/zoe/x");

        logger.LogDebug("before");
        logger.LogWarning(failure, "small");
        run.Detailed = true;
        logger.LogDebug("after");
        logger.LogWarning(failure, "detailed");

        var lines = System.IO.File.ReadAllLines(run.File);
        Assert.Equal(3, lines.Length);
        Assert.DoesNotContain("zoe", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("after", lines[1], StringComparison.Ordinal);
        Assert.Contains("/home/zoe/x", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void The_home_folder_is_written_as_a_tilde_so_no_line_names_the_account()
    {
        var path = File("home.log");
        var home = Path.Combine(_dir, "Zoe");
        var logger = new FileLoggerProvider(path, home: home + Path.DirectorySeparatorChar, user: "Zoe").CreateLogger("HerdrNet.HerdrConnection");

        logger.LogWarning("Connection to {Command} ended", Path.Combine(home, "AppData", "hc.exe") + " connect");
        logger.LogWarning("Nothing listens at {Pipe}; Zoey, zoe2 and Amazoe stay", @"\\.\pipe\herdr-core-zoe-scratch.sock");

        var lines = System.IO.File.ReadAllLines(path);
        Assert.EndsWith($"Connection to {Path.Combine("~", "AppData", "hc.exe")} connect ended", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(@"Nothing listens at \\.\pipe\herdr-core-<user>-scratch.sock; Zoey, zoe2 and Amazoe stay", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_made_detailed_from_the_command_line_stays_detailed()
    {
        var run = new RunLog(File("forced.log"), detailed: false, forced: true);

        run.Detailed = false;

        Assert.True(run.Detailed);
        Assert.True(run.Allows("anything", LogLevel.Debug));
    }

    [Fact]
    public void The_tail_is_the_last_whole_lines()
    {
        var path = File("tail.log");
        System.IO.File.WriteAllLines(path, Enumerable.Range(1, 200).Select(i => $"line {i:000} {new string('.', 40)}"));
        var run = new RunLog(path, detailed: false);

        var tail = run.Tail(5);
        var cut = run.Tail(1000, maxBytes: 1000);

        Assert.Equal(["line 196", "line 197", "line 198", "line 199", "line 200"], tail.Select(l => l[..8]));
        Assert.All(cut, l => Assert.StartsWith("line ", l, StringComparison.Ordinal));
        Assert.Equal("line 200", cut[^1][..8]);
        Assert.Empty(new RunLog(File("none.log"), false).Tail(5));
    }

    [Fact]
    public void Diagnostics_name_each_computer_and_its_way_in_never_its_account()
    {
        var path = File("diag.log");
        System.IO.File.WriteAllLines(path, ["2026-12-02 18:00:46.000 WARN LoggedCarrier: Dial d1 ssh 192.0.2.23:22: failed"]);
        var desk = new PairedMachine("desk\nforged", "192.0.2.23", 22, "zoe", "ssh-ed25519 AAAA", "a1", "ssh");

        var text = Diagnostics.Build(
        [
            new DiagnosticsComputer("This computer", true, Diagnostics.Way(null, command: false)),
            new DiagnosticsComputer(desk.Name, false, Diagnostics.Way(desk, command: true)),
            new DiagnosticsComputer("vm", false, Diagnostics.Way(null, command: true)),
        ], new RunLog(path, detailed: false), DateTimeOffset.Now);

        Assert.Contains("  This computer: connected, this computer", text, StringComparison.Ordinal);
        Assert.Contains("  desk?forged: not connected, ssh 192.0.2.23:22", text, StringComparison.Ordinal);
        Assert.Contains("  vm: not connected, saved command", text, StringComparison.Ordinal);
        Assert.Contains("Log: small, diag.log", text, StringComparison.Ordinal);
        Assert.Contains("Dial d1 ssh 192.0.2.23:22: failed", text, StringComparison.Ordinal);
        Assert.DoesNotContain("zoe", text, StringComparison.Ordinal);
        Assert.DoesNotContain(_dir, text, StringComparison.Ordinal);
        Assert.EndsWith("Log: none this run", Diagnostics.Build([], null, DateTimeOffset.Now), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_keep_the_detailed_choice_only_where_there_is_a_log()
    {
        var saved = new List<AppSettings>();
        var withLog = new SettingsViewModel(new AppSettings(), saved.Add, mac: false) { Log = new RunLog(File("s.log"), false) };
        var without = new SettingsViewModel(new AppSettings { DetailedLog = true }, saved.Add, mac: false);

        withLog.DetailedLog = true;
        withLog.SaveCommand.Execute(null);
        without.DetailedLog = false;
        without.SaveCommand.Execute(null);

        Assert.True(withLog.HasLog);
        Assert.False(without.HasLog);
        Assert.Equal([true, true], saved.Select(s => s.DetailedLog));
    }
}
