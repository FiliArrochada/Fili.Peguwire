using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Fili.Peguwire.UnitTests.Companion.Harness;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// The four test tools phase 1's security tests stand on (docs/design/29-companion/11-quality.md
/// § Levels), each shown able to fail: a tool that never finds anything would let every test that
/// uses it pass.
/// </summary>
public sealed class CanarySearchTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("peguwire-canary-").FullName;
    static readonly string Canary = "canary-" + Guid.NewGuid().ToString("N");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Finds_the_phrase_as_utf8_utf16_and_base64_at_every_alignment()
    {
        File.WriteAllText(Path.Combine(_folder, "a.log"), "x " + Canary + " y", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(_folder, "b.dmp"), "x " + Canary + " y", Encoding.Unicode);
        for (var pad = 0; pad < 3; pad++)
        {
            // A label carries base64 JSON: the phrase sits at some offset inside it.
            var json = new string('{', pad) + "\"msg\":\"" + Canary + "\"}";
            File.WriteAllText(Path.Combine(_folder, $"label{pad}.txt"), Convert.ToBase64String(Encoding.UTF8.GetBytes(json)));
        }

        var hits = CanarySearch.Find(Canary, [_folder]);

        Assert.Contains(hits, h => h.Where.EndsWith("a.log") && h.Encoding == "utf-8");
        Assert.Contains(hits, h => h.Where.EndsWith("b.dmp") && h.Encoding == "utf-16");
        for (var pad = 0; pad < 3; pad++)
            Assert.Contains(hits, h => h.Where.EndsWith($"label{pad}.txt") && h.Encoding.StartsWith("base64"));
    }

    [Fact]
    public void Finds_the_phrase_in_captured_text_and_nothing_where_it_is_absent()
    {
        File.WriteAllText(Path.Combine(_folder, "clean.log"), "counts and ids only");

        Assert.Empty(CanarySearch.Find(Canary, [_folder], [("exception", "Timeout after 3 s")]));
        Assert.Single(CanarySearch.Find(Canary, [], [("exception", "failed: " + Canary)]));
    }

    [Fact]
    public void Refuses_a_canary_too_short_to_search_as_base64() =>
        Assert.Throws<ArgumentException>(() => CanarySearch.Find("abc", [_folder]));
}

[Collection(NetworkCollection.Name)]
public sealed class NetworkGuardTests
{
    [Fact]
    public async Task Records_a_connect_to_an_address_that_is_not_loopback()
    {
        using var guard = new NetworkGuard();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        // 192.0.2.1 is TEST-NET-1 (RFC 5737): never routed, so nothing leaves, but the attempt is made.
        try { await socket.ConnectAsync(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9), cancel.Token); }
        catch (Exception e) when (e is OperationCanceledException or SocketException) { }

        Assert.Contains("connect InterNetwork 192.0.2.1:9", guard.Outbound);
    }

    [Fact]
    public async Task Ignores_loopback()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using var guard = new NetworkGuard();
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);

            Assert.Empty(guard.Outbound);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Records_a_host_name_lookup_and_ignores_localhost()
    {
        using var guard = new NetworkGuard();
        // .invalid never resolves (RFC 6761); the lookup is still attempted, which is what counts.
        try { await Dns.GetHostAddressesAsync("peguwire-guard-test.invalid"); } catch (SocketException) { }
        await Dns.GetHostAddressesAsync("localhost");

        Assert.Contains("resolve peguwire-guard-test.invalid", guard.Outbound);
        Assert.DoesNotContain(guard.Outbound, o => o.Contains("localhost"));
    }

    [Theory]
    [InlineData("InterNetwork:16:{0,80,93,184,216,34,0,0,0,0,0,0,0,0}", "connect InterNetwork 93.184.216.34:80")]
    [InlineData("InterNetwork:16:{0,80,127,0,0,1,0,0,0,0,0,0,0,0}", null)]
    [InlineData("Unix:110:{47,116,109,112}", null)]
    public void Reads_the_runtime_s_address_text(string address, string? expected) =>
        Assert.Equal(expected, NetworkGuard.Outward(address));
}

public sealed class ProcessProbeTests
{
    [Fact]
    public void Reads_a_child_s_command_line_and_environment()
    {
        var argCanary = "arg-" + Guid.NewGuid().ToString("N");
        var envCanary = "env-" + Guid.NewGuid().ToString("N");
        var psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/c ping -n 30 127.0.0.1 >nul & rem {argCanary}")
            : new ProcessStartInfo("/bin/sh", ["-c", $"sleep 30 # {argCanary}"]);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.Environment["PEGUWIRE_PROBE_CANARY"] = envCanary;
        using var child = Process.Start(psi)!;
        try
        {
            // Until it is read whole: just started, a process may have no variables to read yet.
            var seen = Poll(() => ProcessProbe.Descendants(Environment.ProcessId).Where(p => p.Pid == child.Id).ToList() is var found
                && ProcessProbe.Unreadable(found).Count == 0 ? found : []);

            Assert.NotEmpty(seen); // seen, and read whole, within the poll
            Assert.NotEmpty(ProcessProbe.WhereFound(seen, argCanary));
            Assert.Contains(ProcessProbe.WhereFound(seen, envCanary), w => w.EndsWith("environment PEGUWIRE_PROBE_CANARY"));
        }
        finally
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit();
        }
    }

    [Fact]
    public void Finds_grandchildren()
    {
        var psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", "/c cmd /c ping -n 30 127.0.0.1 >nul")
            : new ProcessStartInfo("/bin/sh", ["-c", "sh -c 'sleep 30' ; true"]);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        using var child = Process.Start(psi)!;
        try
        {
            var seen = Poll(() =>
            {
                var all = ProcessProbe.Descendants(Environment.ProcessId);
                return all.Any(p => p.Parent != child.Id && all.Any(q => q.Pid == p.Parent && q.Parent == child.Id)) ? all.ToList() : [];
            });

            Assert.NotEmpty(seen);
        }
        finally
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit();
        }
    }

    [Fact]
    public void An_environment_with_nothing_in_it_counts_as_not_read()
    {
        // As a process caught while it starts shows it: a block with no variables. Read as empty, a test that a
        // secret is in no process would pass on a process whose variables it never saw.
        if (!OperatingSystem.IsWindows())
            Assert.Skip("Windows process parameters");
        var empty = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "PING.EXE"), "-n 30 127.0.0.1")
            { UseShellExecute = false, CreateNoWindow = true };
        empty.Environment.Clear();
        using var bare = Process.Start(empty)!;
        try
        {
            var seen = Poll(() => ProcessProbe.Descendants(Environment.ProcessId).Where(p => p.Pid == bare.Id && p.CommandLine is not null).ToList());

            Assert.Equal([bare.Id], ProcessProbe.Unreadable(seen).Select(p => p.Pid));
        }
        finally
        {
            bare.Kill(entireProcessTree: true);
            bare.WaitForExit();
        }
    }

    [Fact]
    public void Lists_what_it_could_not_read()
    {
        ProcessProbe.Seen read = new(1, 0, "a", "a --x", new Dictionary<string, string>());
        ProcessProbe.Seen closed = new(2, 0, "b", null, null);

        Assert.Equal([closed], ProcessProbe.Unreadable([read, closed]));
    }

    static List<ProcessProbe.Seen> Poll(Func<List<ProcessProbe.Seen>> read)
    {
        var watch = Stopwatch.StartNew();
        List<ProcessProbe.Seen> seen;
        while ((seen = read()).Count == 0 && watch.Elapsed < TimeSpan.FromSeconds(10))
            Thread.Sleep(100);
        return seen;
    }
}

public sealed class LogCallScanTests
{
    const string Good = "Fili.Peguwire.UnitTests.Companion.LogFixtures.Good";
    const string Bad = "Fili.Peguwire.UnitTests.Companion.LogFixtures.Bad";

    [Fact]
    public void Passes_code_that_logs_only_through_a_typed_facade() =>
        Assert.Empty(LogCallScan.Violations(typeof(LogCallScanTests).Assembly, [Good], typeof(LogFixtures.Good.GoodLog)));

    [Fact]
    public void Flags_a_direct_log_call_a_string_parameter_and_an_exception_message()
    {
        var found = LogCallScan.Violations(typeof(LogCallScanTests).Assembly, [Bad], typeof(LogFixtures.Bad.BadLog));

        Assert.Contains(found, f => f.Contains("Chatty.") && f.Contains("outside BadLog"));
        Assert.Contains(found, f => f.Contains("parameter text is String"));
        Assert.Contains(found, f => f.Contains("parameter error is Exception"));
        Assert.Contains(found, f => f.Contains("reads an exception's message"));
    }

    [Fact]
    public void Flags_value_types_that_carry_a_string()
    {
        var found = LogCallScan.Violations(typeof(LogCallScanTests).Assembly, [Bad], typeof(LogFixtures.Bad.SneakyLog));

        Assert.Contains(found, f => f.Contains("parameter pair is ValueTuple"));
        Assert.Contains(found, f => f.Contains("parameter said is Said"));
    }

    [Fact]
    public void Flags_writing_to_the_console_or_trace()
    {
        var found = LogCallScan.Violations(typeof(LogCallScanTests).Assembly, [Bad], typeof(LogFixtures.Bad.BadLog));

        Assert.Contains(found, f => f.Contains("Printer.Run writes through Console"));
        Assert.Contains(found, f => f.Contains("Printer.Run writes through Trace.WriteLine"));
    }
}
