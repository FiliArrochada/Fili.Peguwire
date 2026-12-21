using System.Collections;
using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// Containment (ADR-0028, 05 § The BR1 child; D14, D29, D46; FR-28): the real <c>peguwire spawn</c>, job or
/// group, configuration, environment and bridge, around a stand-in for Claude Code (StubAgent) that does
/// what each test tells it. No test here spends a turn of anyone's quota.
/// </summary>
[Collection(nameof(AgentProcessCollection))]
public class ContainmentTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    static string Exe(string name) => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);

    static readonly string Stub = Exe("Fili.Peguwire.StubAgent");
    static readonly string Helper = Exe("peguwire");

    /// <summary>A scratch tree: the agent's folder (made by the run), the run folder with the stand-in's orders, and its outputs.</summary>
    sealed class Rig : IDisposable
    {
        readonly TempFolder _dir = new();
        public string Root => _dir.Path;
        public string Folder => Path.Combine(Root, "agent");
        public string Run => Path.Combine(Root, "run");
        public FakeData Data { get; } = new();

        public Rig(params string[] orders)
        {
            Directory.CreateDirectory(Run);
            File.WriteAllLines(Path.Combine(Run, "stub.txt"), orders);
        }

        public ClaudeCodeOptions Options => new()
        {
            Agent = Stub, Helper = Helper, Folder = Folder, RunFolder = Run,
            InitLimit = TimeSpan.FromSeconds(15), TurnLimit = TimeSpan.FromSeconds(40),
        };

        public Task<AgentRunResult> RunAsync(string words = "hello", ClaudeCodeOptions? options = null, CancellationToken? stop = null) =>
            ClaudeCodeRun.RunAsync(options ?? Options, words, new CompanionTools(Data, new CapturingLogger()), new CapturingLogger(), stop ?? Cancel);

        public string[] Lines(string file) => File.Exists(Path.Combine(Run, file)) ? File.ReadAllLines(Path.Combine(Run, file)) : [];

        public int? Pid(string role) => Lines("pids.txt").Select(l => l.Split(' ')).Where(p => p[0] == role).Select(p => (int?)int.Parse(p[1])).FirstOrDefault();

        public void Dispose()
        {
            foreach (var role in new[] { "agent", "grandchild" })
                if (Pid(role) is { } pid)
                    EndOurs(pid);
            _dir.Dispose();
        }
    }

    /// <summary>Whether <paramref name="pid"/> runs, within a short wait for it to end.</summary>
    static async Task<bool> StillRuns(int pid, int ms = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (Alive(pid))
        {
            if (clock.ElapsedMilliseconds > ms)
                return true;
            await Task.Delay(100, Cancel);
        }
        return false;
    }

    static bool Alive(int pid)
    {
        try
        {
            // Linux: a process ended but not yet reaped by its new parent is a zombie, which runs nothing.
            if (!OperatingSystem.IsWindows() && File.Exists($"/proc/{pid}/stat"))
            {
                var stat = File.ReadAllText($"/proc/{pid}/stat");
                return stat[stat.LastIndexOf(')') + 2] != 'Z';
            }
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Ends a process this test started, by the pid it recorded (never by name).</summary>
    static void EndOurs(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.ProcessName.StartsWith("Fili.Peguwire.StubAgent", StringComparison.Ordinal))
                p.Kill();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    [Fact]
    public async Task ACheckedTurnCompletesAndLeavesNothing()
    {
        using var rig = new Rig();
        var result = await rig.RunAsync();
        Assert.Equal(AgentRunEnd.Completed, result.End);
        Assert.Equal("done", result.Answer);
        Assert.Equal("2.1.337", result.Version);
        Assert.Equal(1, result.ReadsAnswered);
        Assert.InRange(result.InitMs, 0, 15_000);
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
        Assert.Empty(Directory.EnumerateFiles(rig.Run, "mcp-*.json")); // the configuration is gone
        Assert.Empty(Directory.EnumerateFiles(rig.Run, "run-*.rec"));
    }

    [Theory]
    [InlineData("tools=extra")]                 // a built-in left on
    [InlineData("tools=short")]                 // one of Peguwire's missing
    [InlineData("tools=none")]                  // no list at all
    [InlineData("tools=extra", "call=early")]   // a call already waiting on the bridge when init comes
    public async Task AnyOtherToolSetEndsTheTreeAtInitAndNoCallIsAnswered(params string[] orders)
    {
        using var rig = new Rig([.. orders, "hold=30000"]);
        var result = await rig.RunAsync();
        Assert.Equal(AgentRunEnd.CheckFailed, result.End);
        Assert.Equal(0, result.ReadsAnswered);
        Assert.Equal(0, rig.Data.Reads); // not one tool read anything
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Fact]
    public async Task ACallBeforeInitIsHeldAndAnsweredOnceTheCheckPasses()
    {
        using var rig = new Rig("call=early");
        var result = await rig.RunAsync();
        Assert.Equal((AgentRunEnd.Completed, 1), (result.End, result.ReadsAnswered));
    }

    [Theory]
    [InlineData("reinit=extra", AgentRunEnd.CheckFailed)]  // a second init offering a built-in
    [InlineData("rogue=yes", AgentRunEnd.OtherToolAsked)]  // the model asking for a tool off the allow-list
    public async Task WhatComesAfterInitIsCheckedToo(string order, AgentRunEnd expected)
    {
        using var rig = new Rig(order, "call=no", "hold=30000");
        var result = await rig.RunAsync();
        Assert.Equal(expected, result.End);
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Theory]
    [InlineData(true)]   // the agent by a bare name, found on the PATH: not the file hashed
    [InlineData(false)]  // the helper by a bare name
    public async Task AnAgentOrHelperNotGivenByFullPathIsNeverStarted(bool agent)
    {
        using var rig = new Rig();
        var result = await rig.RunAsync(options: agent ? rig.Options with { Agent = Path.GetFileName(Stub) } : rig.Options with { Helper = Path.GetFileName(Helper) });
        Assert.Equal(AgentRunEnd.StartFailed, result.End);
        Assert.Empty(rig.Lines("args.txt"));
    }

    [Theory]
    [InlineData("CLAUDE.local.md", false)]
    [InlineData(".claude/CLAUDE.md", false)]
    [InlineData(".claude/rules", true)]
    public async Task OtherInstructionFilesAboveTheFolderAreRefused(string name, bool folder)
    {
        using var rig = new Rig();
        var path = Path.Combine(rig.Root, name.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(folder ? path : Path.GetDirectoryName(path)!);
        if (!folder)
            File.WriteAllText(path, "x");
        var result = await rig.RunAsync();
        Assert.Equal((AgentRunEnd.FolderRefused, FolderRefusal.InstructionsAbove), (result.End, result.Folder));
        Assert.Empty(rig.Lines("args.txt"));
    }

    [Fact]
    public async Task NoInitInTimeEndsTheTree()
    {
        using var rig = new Rig("init=no");
        var clock = Stopwatch.StartNew();
        var result = await rig.RunAsync(options: rig.Options with { InitLimit = TimeSpan.FromSeconds(3) });
        Assert.Equal(AgentRunEnd.NoInit, result.End);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15)); // at the init limit, not the turn's
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Fact]
    public async Task AnotherVersionAtInitEndsTheTree()
    {
        using var rig = new Rig("initversion=9.9.9", "hold=30000");
        var result = await rig.RunAsync(options: rig.Options with { ExpectedVersion = "2.1.337" });
        Assert.Equal(AgentRunEnd.VersionChanged, result.End);
        Assert.Equal(0, rig.Data.Reads);
        Assert.False(await StillRuns(rig.Pid("agent")!.Value));
    }

    [Fact]
    public async Task TheAgentGetsTheAllowListedEnvironmentAndTheMarkerOnly()
    {
        using var rig = new Rig();
        var from = new Hashtable();
        foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
            from[e.Key] = e.Value;
        // What the app's environment may hold and the agent must never get.
        from["HC_SESSION"] = "scratch";
        from["SSH_ASKPASS"] = "askpass";
        from[BridgeKey.Variable] = "1.1.key";
        from["PEGUWIRE_TEST_TOKEN"] = "token";
        from[AgentEnvironment.ApiKey] = "a-key";
        var result = await rig.RunAsync(options: rig.Options with { From = from });
        Assert.Equal(AgentRunEnd.Completed, result.End);
        var names = rig.Lines("env.txt");
        Assert.Contains(AgentEnvironment.RunMarker, names);
        Assert.All(names, n => Assert.True(AgentEnvironment.Allowed.Contains(n) || n == AgentEnvironment.RunMarker, n));
        Assert.DoesNotContain(AgentEnvironment.ApiKey, names); // a subscription profile: the person's key stays theirs
    }

    [Fact]
    public async Task AnApiKeyProfilePassesThePersonsOwnKey()
    {
        using var rig = new Rig();
        var from = new Hashtable();
        foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
            from[e.Key] = e.Value;
        from[AgentEnvironment.ApiKey] = "a-key";
        await rig.RunAsync(options: rig.Options with { From = from, ApiKeyProfile = true });
        Assert.Contains(AgentEnvironment.ApiKey, rig.Lines("env.txt"));
    }

    [Fact]
    public async Task ThePersonsWordsGoOverInputNeverInAnArgument()
    {
        const string words = "CANARYwords7c1";
        using var rig = new Rig();
        await rig.RunAsync(words);
        Assert.DoesNotContain(rig.Lines("args.txt"), a => a.Contains(words, StringComparison.Ordinal));
        var input = Assert.Single(rig.Lines("input.txt"));
        Assert.Equal(words, JsonDocument.Parse(input).RootElement.GetProperty("message").GetProperty("content").GetString());
    }

    [Fact]
    public async Task TheAgentRunsWithTheProductionFlags()
    {
        using var rig = new Rig();
        await rig.RunAsync();
        var args = rig.Lines("args.txt");
        Assert.Equal(["-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--tools", "",
            "--setting-sources", "project", "--strict-mcp-config", "--mcp-config"], args[..12]);
        Assert.Equal(["--allowedTools", string.Join(",", ToolCatalog.AllowList)], args[13..]);
        Assert.DoesNotContain(args, a => a.Contains("skip-permissions", StringComparison.Ordinal) || a.Contains("bypass", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AStopEndsTheWholeTree()
    {
        using var rig = new Rig("grandchild=yes", "call=no", "hold=60000");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var run = rig.RunAsync(stop: stop.Token);
        var clock = Stopwatch.StartNew();
        while (rig.Pid("grandchild") is null && clock.Elapsed < TimeSpan.FromSeconds(20))
            await Task.Delay(100, Cancel);
        var (agent, grandchild) = (rig.Pid("agent")!.Value, rig.Pid("grandchild")!.Value);
        await stop.CancelAsync();
        Assert.Equal(AgentRunEnd.Stopped, (await run.WaitAsync(TimeSpan.FromSeconds(15), Cancel)).End);
        Assert.False(await StillRuns(agent), "the agent outlived the stop");
        Assert.False(await StillRuns(grandchild), "the grandchild outlived the stop"); // Windows: the job; Linux: the group signal
    }

    [Fact]
    public async Task AFolderHoldingAnythingIsRefusedBeforeAnyStart()
    {
        using var rig = new Rig();
        Directory.CreateDirectory(rig.Folder);
        File.WriteAllText(Path.Combine(rig.Folder, "CLAUDE.md"), "x");
        var result = await rig.RunAsync();
        Assert.Equal((AgentRunEnd.FolderRefused, FolderRefusal.NotEmpty), (result.End, result.Folder));
        Assert.Empty(rig.Lines("args.txt")); // nothing started
    }

    [Fact]
    public async Task AnInstructionFileAboveTheFolderIsRefused()
    {
        using var rig = new Rig();
        File.WriteAllText(Path.Combine(rig.Root, "CLAUDE.md"), "x");
        var result = await rig.RunAsync();
        Assert.Equal((AgentRunEnd.FolderRefused, FolderRefusal.InstructionsAbove), (result.End, result.Folder));
        Assert.Empty(rig.Lines("args.txt"));
    }

    [Fact]
    public void TheConfigurationCarriesTheKeyOnlyInTheHelpersEnvironment()
    {
        using var dir = new TempFolder();
        var task = Task.Run(async () =>
        {
            await using var listener = BridgeListener.Open();
            var path = McpConfigFile.Write(dir.Path, Helper, listener);
            var server = JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("mcpServers").GetProperty(ToolCatalog.ServerName);
            Assert.Equal(Helper, server.GetProperty("command").GetString());
            Assert.Equal(["mcp", "--pipe", listener.Name], server.GetProperty("args").EnumerateArray().Select(a => a.GetString()));
            Assert.Equal(listener.Key.Encode(), server.GetProperty("env").GetProperty(BridgeKey.Variable).GetString());
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }, Cancel);
        task.GetAwaiter().GetResult();
    }

    [Fact]
    public void TheSweepRemovesOnlyConfigurationsWhoseAppIsGone()
    {
        using var dir = new TempFolder();
        var gone = Path.Combine(dir.Path, $"mcp-{int.MaxValue - 7}-00.json");
        var mine = Path.Combine(dir.Path, $"mcp-{Environment.ProcessId}-00.json");
        var other = Path.Combine(dir.Path, "notes.json");
        foreach (var f in new[] { gone, mine, other })
            File.WriteAllText(f, "{}");
        Assert.Equal(1, McpConfigFile.Sweep(dir.Path));
        Assert.False(File.Exists(gone));
        Assert.True(File.Exists(mine));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void OnLinuxARecordThatCannotBeReadStopsNoSweep()
    {
        if (OperatingSystem.IsWindows())
            return;
        using var dir = new TempFolder();
        var record = Path.Combine(dir.Path, $"run-{int.MaxValue - 7}-1.rec");
        File.WriteAllText(record, "1 m 0");
        File.SetUnixFileMode(record, UnixFileMode.None);
        var gone = Path.Combine(dir.Path, $"mcp-{int.MaxValue - 7}-00.json");
        File.WriteAllText(gone, "{}");
        Assert.Equal((1, 0), ClaudeCodeRun.SweepLeftovers(dir.Path, new CapturingLogger())); // no throw; the configuration still goes
        Assert.False(File.Exists(gone));
    }

    [Fact]
    public void OnWindowsAFolderIsMadeTheUsersAlone()
    {
        if (!OperatingSystem.IsWindows())
            return;
        using var dir = new TempFolder();
        var folder = Path.Combine(dir.Path, "f");
        Directory.CreateDirectory(folder); // inherits the temporary folder's access list
        Assert.Equal(FolderRefusal.None, UserOnlyFolder.Ensure(folder));
        var me = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        Assert.True(UserOnlyFolder.IsUserOnly(new DirectoryInfo(folder).GetAccessControl(), me));
    }

    /// <summary>
    /// A folder the user owns but holds only Modify on (a drive whose root gives Authenticated Users Modify):
    /// the owner may rewrite the access list, not the owner, so making it user-only must not touch the owner.
    /// </summary>
    [Fact]
    public void OnWindowsAFolderTheUserMayOnlyModifyIsMadeTheUsersAlone()
    {
        if (!OperatingSystem.IsWindows())
            return;
        using var dir = new TempFolder();
        var folder = new DirectoryInfo(Path.Combine(dir.Path, "f"));
        folder.Create();
        var me = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var modifyOnly = new System.Security.AccessControl.DirectorySecurity();
        modifyOnly.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(me,
            System.Security.AccessControl.FileSystemRights.Modify | System.Security.AccessControl.FileSystemRights.Synchronize,
            System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
            System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow));
        modifyOnly.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
            new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null),
            System.Security.AccessControl.FileSystemRights.ReadAndExecute, System.Security.AccessControl.AccessControlType.Allow));
        modifyOnly.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        folder.SetAccessControl(modifyOnly);

        Assert.Equal(FolderRefusal.None, UserOnlyFolder.Ensure(folder.FullName));
        Assert.True(UserOnlyFolder.IsUserOnly(folder.GetAccessControl(), me));
    }

    /// <summary>The desktop asks for its folder at every start: one that cannot be made is refused, never thrown.</summary>
    [Fact]
    public void AFolderThatCannotBeMadeIsRefusedNotThrown()
    {
        using var dir = new TempFolder();
        var file = Path.Combine(dir.Path, "companion");
        File.WriteAllText(file, "a file in the folder's place");
        Assert.Equal(FolderRefusal.NotMade, UserOnlyFolder.Ensure(file));
        Assert.Equal(FolderRefusal.NotMade, UserOnlyFolder.Ensure(Path.Combine(file, "store")));
    }

    [Fact]
    public async Task OnLinuxAFolderIsMadeTheUsersAlone()
    {
        if (OperatingSystem.IsWindows())
            return;
        using var dir = new TempFolder();
        var folder = Path.Combine(dir.Path, "f");
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, (UnixFileMode)0b111_101_101);
        Assert.Equal(FolderRefusal.None, UserOnlyFolder.Ensure(folder));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData(-1)]  // Windows: the app went before saying go (input closed)
    [InlineData(2)]   // Windows: a byte that is not the go-ahead
    [InlineData(0)]   // Linux: spawn's parent is not the app it names
    public async Task SpawnStartsNothingWithoutTheAppsGoAhead(int sent)
    {
        if (OperatingSystem.IsWindows() != (sent != 0))
            return; // Linux has no go-ahead: spawn checks its parent instead
        using var rig = new Rig();
        var start = new ProcessStartInfo(Helper) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, WorkingDirectory = rig.Run };
        // On Linux it names an app that is not its parent (process 1 is never this test).
        var app = OperatingSystem.IsWindows() ? Environment.ProcessId : 1;
        foreach (var a in new[] { "spawn", app.ToString(), "--", Stub, "--mcp-config", Path.Combine(rig.Run, "none.json") })
            start.ArgumentList.Add(a);
        using var spawn = Process.Start(start)!;
        if (sent > 0)
        {
            spawn.StandardInput.BaseStream.WriteByte((byte)sent);
            spawn.StandardInput.BaseStream.Flush();
        }
        spawn.StandardInput.Close();
        await spawn.WaitForExitAsync(Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        Assert.Equal(12, spawn.ExitCode);
        Assert.Empty(rig.Lines("args.txt"));
    }

    [Theory]
    [InlineData(true, 0, 2)]   // in the group, with the marker, started with the agent: the whole group ends,
                               // its member that dropped the marker too
    [InlineData(false, 0, 0)]  // no marker: a reused group id, not ours (ADR-0009)
    [InlineData(true, 1, 0)]   // started before the agent the record names: not ours
    public async Task OnLinuxTheSweepEndsOnlyWhatCarriesTheRunsMark(bool marked, long later, int ended)
    {
        if (OperatingSystem.IsWindows())
            return;
        using var dir = new TempFolder();
        const string Marker = "m0123456789abcdef";
        // A group of its own, as an agent has: peguwire spawn makes it, then becomes the stand-in, asleep, with
        // a child of its own whose environment no longer carries the marker.
        var childFile = Path.Combine(dir.Path, "child.pid");
        var start = new ProcessStartInfo(Helper) { UseShellExecute = false };
        foreach (var a in new[] { "spawn", Environment.ProcessId.ToString(), "--", Stub, "family", childFile })
            start.ArgumentList.Add(a);
        start.Environment.Clear(); // as an agent's: the allow-list, and the mark only when this row wants it
        foreach (var (k, v) in AgentEnvironment.For(Environment.GetEnvironmentVariables(), Marker, apiKeyProfile: false))
            if (marked || k != AgentEnvironment.RunMarker)
                start.Environment[k] = v;
        using var sleeper = Process.Start(start)!;
        var child = 0;
        try
        {
            var clock = Stopwatch.StartNew();
            while ((RunRecords.GroupOf(sleeper.Id) != sleeper.Id || !File.Exists(childFile) || File.ReadAllText(childFile).Length == 0)
                   && clock.Elapsed < TimeSpan.FromSeconds(10))
                await Task.Delay(50, Cancel);
            Assert.Equal(sleeper.Id, RunRecords.GroupOf(sleeper.Id));
            child = int.Parse(File.ReadAllText(childFile));
            Assert.Equal(sleeper.Id, RunRecords.GroupOf(child));
            // The record a crashed app (a process id no one has) left for that group.
            File.WriteAllText(Path.Combine(dir.Path, $"run-{int.MaxValue - 7}-{sleeper.Id}.rec"),
                $"{sleeper.Id} {Marker} {RunRecords.StartTime(sleeper.Id)!.Value + later}");
            Assert.Equal(ended, RunRecords.Sweep(dir.Path));
            if (ended == 0)
            {
                Assert.True(Alive(sleeper.Id), "a process not proven ours was ended"); // left alone
                Assert.True(Alive(child), "a process not proven ours was ended");
            }
            else
            {
                Assert.False(await StillRuns(sleeper.Id), "the marked member outlived the sweep");
                Assert.False(await StillRuns(child), "the member without the marker outlived the sweep");
            }
            Assert.Empty(Directory.EnumerateFiles(dir.Path, "run-*.rec")); // the record is done with either way
        }
        finally
        {
            if (!sleeper.HasExited)
                sleeper.Kill();
            if (child > 0 && Alive(child))
                Process.GetProcessById(child).Kill();
        }
    }

    [Fact]
    public async Task AHardKillOfTheAppEndsTheAgentAndOnLinuxTheSweepEndsTheRest()
    {
        using var rig = new Rig("grandchild=yes", "call=no", "hold=600000");
        var start = new ProcessStartInfo(Stub) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "app", Stub, Helper, rig.Folder, rig.Run })
            start.ArgumentList.Add(a);
        using var app = Process.Start(start)!;
        try
        {
            var clock = Stopwatch.StartNew();
            while (rig.Pid("grandchild") is null && clock.Elapsed < TimeSpan.FromSeconds(30))
                await Task.Delay(100, Cancel);
            var (agent, grandchild) = (rig.Pid("agent")!.Value, rig.Pid("grandchild")!.Value);
            app.Kill(entireProcessTree: false); // the app alone, hard: no close, no cleanup
            await app.WaitForExitAsync(Cancel);

            Assert.False(await StillRuns(agent), "the agent outlived the app");
            Assert.False(await StillRuns(rig.Pid("helper")!.Value), "the helper outlived the app"); // its input closed with the agent
            if (OperatingSystem.IsWindows())
            {
                Assert.False(await StillRuns(grandchild), "the grandchild outlived the app"); // the job closed with the app
                return;
            }
            // Linux (F3, R4): the grandchild outlives the crash, until the sweep at the next start.
            Assert.True(Alive(grandchild), "the grandchild ended before the sweep");
            Assert.Equal(1, RunRecords.Sweep(rig.Run));
            Assert.False(await StillRuns(grandchild), "the grandchild outlived the sweep");
        }
        finally
        {
            if (!app.HasExited)
                app.Kill();
        }
    }
}

/// <summary>Tests that start agent process trees run one at a time.</summary>
[CollectionDefinition(nameof(AgentProcessCollection), DisableParallelization = true)]
public sealed class AgentProcessCollection;
