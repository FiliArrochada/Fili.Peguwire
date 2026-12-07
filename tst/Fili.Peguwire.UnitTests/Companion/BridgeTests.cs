using System.Buffers.Binary;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Fili.Peguwire.Command.Mcp;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// The tool bridge (ADR-0029; FR-25; D46): the app's end on a real pipe (a Unix socket on Linux), the
/// helper's end as <c>peguwire mcp --pipe</c> runs it. The hold runs on the real offered-tools check, fed
/// an init's tool list (in 1b it ran on a stand-in); only a check that breaks is a stand-in.
/// </summary>
public class BridgeTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A listener, its session served in the background, and a raw client already past the secret.</summary>
    sealed class Rig : IAsyncDisposable
    {
        public readonly BridgeListener Listener = BridgeListener.Open();
        public readonly InitCheck Check = new();
        public readonly BrokenCheck Broken = new();
        public readonly List<BridgeEnd> Ended = [];
        public readonly ToolBridgeSession Session;
        public readonly Task<BridgeEnd> Served;
        public Stream Client = Stream.Null;

        /// <summary>A rig on the real offered-tools check, or with <paramref name="broken"/> on one that breaks.</summary>
        public Rig(BridgeOptions? options = null, FakeData? data = null, bool broken = false)
        {
            Session = new ToolBridgeSession(new CompanionTools(data ?? new FakeData(), new CapturingLogger()), broken ? Broken : Check, new CapturingLogger(),
                end => { lock (Ended) Ended.Add(end); }, options);
            Served = Task.Run(async () =>
            {
                var connection = await Listener.AcceptAsync(Cancel);
                return await Session.RunAsync(connection, Listener.Key.Secret, Cancel);
            });
        }

        public async Task<Rig> Connected(byte[]? secret = null)
        {
            (Client, _) = await McpPipe.Connect(Listener.Name, Cancel);
            await BridgeWire.WriteAsync(Client, secret ?? Listener.Key.Secret, Cancel);
            return this;
        }

        /// <summary>The app's one-byte answer to the secret.</summary>
        public async Task Accepted()
        {
            var answer = await BridgeWire.ReadAsync(Client, Cancel);
            Assert.Equal(new[] { BridgeWire.Accepted }, answer);
        }

        public async Task Send(string json) => await BridgeWire.WriteAsync(Client, Encoding.UTF8.GetBytes(json), Cancel);

        /// <summary>The next message, or null if none came within <paramref name="ms"/> or the bridge closed.</summary>
        public async Task<JsonElement?> Next(int ms = 3000)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            limit.CancelAfter(ms);
            try
            {
                return await BridgeWire.ReadAsync(Client, limit.Token) is { } m ? JsonDocument.Parse(m).RootElement : null;
            }
            catch (Exception e) when (e is OperationCanceledException or IOException or InvalidDataException)
            {
                return null;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await Listener.DisposeAsync();
        }
    }

    const string Call = """{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"peguwire_advice","arguments":{}}}""";

    [Fact]
    public async Task ARightSecretIsAcceptedAndToolsAreListedBeforeTheCheck()
    {
        await using var rig = await new Rig().Connected();
        Assert.Equal(BridgeWire.Accepted, (await BridgeWire.ReadAsync(rig.Client, Cancel))![0]);
        await rig.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
        Assert.Equal("2025-06-18", (await rig.Next())!.Value.GetProperty("result").GetProperty("protocolVersion").GetString());
        await rig.Send("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        await rig.Send("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        var tools = (await rig.Next())!.Value.GetProperty("result").GetProperty("tools");
        Assert.Equal(ToolCatalog.Names, tools.EnumerateArray().Select(t => t.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task ACallBeforeTheCheckIsNotAnsweredUntilItPasses()
    {
        await using var rig = await new Rig().Connected();
        await rig.Accepted();
        rig.Session.BeginTurn();
        await rig.Send(Call);
        Assert.Null(await rig.Next(ms: 700)); // held: no answer while the check is pending
        rig.Check.Decide(ToolCheck.Passed);
        var answer = await rig.Next();
        Assert.Equal(7, answer!.Value.GetProperty("id").GetInt32());
        Assert.False(answer.Value.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [Fact]
    public async Task NoVerdictWithinTheTurnsLimitEndsTheTreeWithNoCallAnswered()
    {
        await using var rig = await new Rig(new BridgeOptions { TurnLimit = TimeSpan.FromMilliseconds(500) }).Connected();
        await rig.Accepted();
        rig.Session.BeginTurn();
        await rig.Send(Call);
        Assert.Null(await rig.Next(ms: 4000));
        Assert.Equal(BridgeEnd.HoldTimedOut, await rig.Served.WaitAsync(TimeSpan.FromSeconds(4), Cancel));
        Assert.Equal([BridgeEnd.HoldTimedOut], rig.Ended);
    }

    [Fact]
    public async Task AFailedCheckEndsTheTreeWithNoCallAnswered()
    {
        await using var rig = await new Rig().Connected();
        await rig.Accepted();
        rig.Session.BeginTurn();
        await rig.Send(Call);
        await Task.Delay(200, Cancel);
        rig.Check.Decide(ToolCheck.Failed);
        Assert.Null(await rig.Next());
        Assert.Equal(BridgeEnd.CheckFailed, await rig.Served.WaitAsync(TimeSpan.FromSeconds(4), Cancel));
        Assert.Equal([BridgeEnd.CheckFailed], rig.Ended);
    }

    [Fact]
    public async Task ACallHeldSeventySecondsByACardIsAnsweredAndTheTurnGoesOn()
    {
        // Phase 2's riskiest part: the consent card holds a call open for up to 60 s (a real Claude Code waited
        // 240 s, 15-phase2.md). The turn's 60 s clock stops while the card waits, so the turn is still running after.
        var data = new FakeData();
        data.Notes.Add(new NoteSnapshot("shop-api deploys on fridays", "typed", 1));
        var time = new ManualTime();
        using var clock = new Fili.Peguwire.Companion.Turns.TurnClock(TimeSpan.FromSeconds(60), time);
        var card = new FakeCard(fixedAnswer: null);
        await using var rig = await new Rig(data: data).Connected();
        await rig.Accepted();
        rig.Session.BeginTurn(Turn.With(new Fili.Peguwire.Companion.Consent.TurnConsent(card, "Anthropic", Fili.Peguwire.Companion.Consent.DataClasses.Notes, true), clock));
        rig.Check.Decide(ToolCheck.Passed);
        time.Advance(TimeSpan.FromSeconds(10));
        await rig.Send("""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"peguwire_notes","arguments":{}}}""");
        await card.ShownSignal.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        time.Advance(TimeSpan.FromSeconds(70));
        card.Answer(Fili.Peguwire.Companion.Consent.CardAnswer.Release);
        var answer = (await rig.Next())!.Value;
        Assert.Equal(4, answer.GetProperty("id").GetInt32());
        var text = answer.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Equal(1, JsonDocument.Parse(text).RootElement.GetProperty("items").GetArrayLength());

        await rig.Send(Call); // the turn has 50 s left: a further call is answered, not refused between turns
        var next = (await rig.Next())!.Value;
        Assert.False(next.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [Fact]
    public async Task TheLargestResultFitsInOneBridgeMessage()
    {
        // A backslash is escaped twice, once in the result and again in the answer that carries it, so it
        // doubles at each (a quote is written ", which grows by one byte only): the worst case for the
        // result's 16 KiB against the bridge's 64 KiB.
        var data = new FakeData();
        for (var i = 0; i < 40; i++)
            data.Notes.Add(new NoteSnapshot(new string('\\', 800), "typed", i));
        await using var rig = await new Rig(data: data).Connected();
        await rig.Accepted();
        rig.Session.BeginTurn(Turn.Local()); // notes may go: this is about the message's size
        rig.Check.Decide(ToolCheck.Passed);
        await rig.Send("""{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"peguwire_notes","arguments":{}}}""");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        limit.CancelAfter(5000);
        var answer = await BridgeWire.ReadAsync(rig.Client, limit.Token);
        Assert.NotNull(answer);
        Assert.InRange(answer.Length, 2 * 14 * 1024, BridgeWire.MaxMessage); // the doubling happened, and it fits
        var text = JsonDocument.Parse(answer).RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.True(JsonDocument.Parse(text).RootElement.GetProperty("truncated").GetBoolean());
        await rig.Send("""{"jsonrpc":"2.0","id":4,"method":"ping"}""");
        Assert.Equal(4, (await rig.Next())!.Value.GetProperty("id").GetInt32()); // and the bridge is still up
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task TheHelperTakesALineOfAtMostSixtyFourKibibytes(int over, bool taken)
    {
        var line = new byte[BridgeWire.MaxMessage + over + 1];
        line.AsSpan().Fill((byte)'x');
        line[^1] = (byte)'\n';
        var lines = new McpPipe.LineReader(new MemoryStream(line), BridgeWire.MaxMessage);
        if (taken)
            Assert.Equal(BridgeWire.MaxMessage, (await lines.NextAsync(Cancel))!.Length);
        else
            await Assert.ThrowsAsync<InvalidDataException>(async () => await lines.NextAsync(Cancel));
    }

    [Theory]
    [InlineData(true, false)]   // faulted while the call was held
    [InlineData(false, false)]  // cancelled while the call was held
    [InlineData(true, true)]    // already faulted when the call came
    [InlineData(false, true)]   // already cancelled when the call came
    public async Task ACheckThatBrokeIsAFailedCheck(bool faulted, bool before)
    {
        await using var rig = await new Rig(broken: true).Connected();
        await rig.Accepted();
        rig.Session.BeginTurn();
        void Break()
        {
            if (faulted) rig.Broken.Fault();
            else rig.Broken.Abandon();
        }
        if (before)
            Break();
        await rig.Send(Call);
        if (!before)
        {
            await Task.Delay(200, Cancel);
            Break();
        }
        Assert.Null(await rig.Next());
        Assert.Equal(BridgeEnd.CheckFailed, await rig.Served.WaitAsync(TimeSpan.FromSeconds(4), Cancel));
        Assert.Equal([BridgeEnd.CheckFailed], rig.Ended);
    }

    [Fact]
    public async Task ACallBetweenTurnsIsRefused()
    {
        await using var rig = await new Rig().Connected();
        await rig.Accepted();
        rig.Check.Decide(ToolCheck.Passed);
        await rig.Send(Call); // no turn yet
        Assert.Equal(-32600, (await rig.Next())!.Value.GetProperty("error").GetProperty("code").GetInt32());
        rig.Session.BeginTurn();
        await rig.Send(Call);
        Assert.True((await rig.Next())!.Value.TryGetProperty("result", out _));
        rig.Session.EndTurn();
        await rig.Send(Call);
        Assert.Equal(-32600, (await rig.Next())!.Value.GetProperty("error").GetProperty("code").GetInt32());
        Assert.Empty(rig.Ended);
    }

    [Fact]
    public async Task AWrongSecretGetsNothing()
    {
        await using var rig = await new Rig().Connected(new byte[BridgeKey.SecretBytes]);
        Assert.Null(await rig.Next());
        Assert.Equal(BridgeEnd.BadSecret, await rig.Served.WaitAsync(TimeSpan.FromSeconds(4), Cancel));
    }

    [Fact]
    public async Task ASecondConnectionIsRefused()
    {
        await using var rig = await new Rig().Connected();
        await rig.Accepted();
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            limit.CancelAfter(1500);
            var (second, _) = await McpPipe.Connect(rig.Listener.Name, limit.Token);
            await second.DisposeAsync();
        });
    }

    [Fact]
    public async Task AMessageOverSixtyFourKibibytesEndsTheBridge()
    {
        await using var rig = await new Rig().Connected();
        await rig.Accepted();
        var head = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(head, BridgeWire.MaxMessage + 1);
        await rig.Client.WriteAsync(head, Cancel);
        await rig.Client.FlushAsync(Cancel);
        Assert.Equal(BridgeEnd.Broken, await rig.Served.WaitAsync(TimeSpan.FromSeconds(4), Cancel));
        await Assert.ThrowsAsync<InvalidDataException>(async () => await BridgeWire.WriteAsync(Stream.Null, new byte[BridgeWire.MaxMessage + 1], Cancel));
    }

    [Fact]
    public async Task AServerThatIsNotTheAppGetsNoSecret()
    {
        // The squatter: a pipe whose server is this process, while the key names another.
        await using var listener = BridgeListener.Open();
        var received = Task.Run(async () =>
        {
            Stream c;
            try
            {
                c = await listener.AcceptAsync(Cancel);
            }
            catch (IOException)
            {
                return 0; // the helper connected and left before the accept completed: nothing sent
            }
            var buffer = new byte[64];
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            limit.CancelAfter(2000);
            try
            {
                return await c.ReadAsync(buffer, limit.Token);
            }
            catch (Exception e) when (e is OperationCanceledException or IOException)
            {
                return 0; // the helper hung up before the squatter could read: nothing sent
            }
        });
        var other = new BridgeKey(Environment.ProcessId + 1, listener.Key.Secret);
        var say = new StringWriter();
        var run = McpPipe.RunAsync(listener.Name, other.Encode(), Stream.Null, Stream.Null, McpPipe.Connect, say, Cancel);
        Assert.Equal(0, await received.WaitAsync(TimeSpan.FromSeconds(10), Cancel)); // not one byte reached the squatter
        Assert.Equal(McpPipe.Failed, await run.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
        Assert.DoesNotContain(Convert.ToBase64String(listener.Key.Secret), say.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAppThatNeverAnswersIsLeftWithinTheLimit()
    {
        // The right server, silent after the secret: the helper gives up rather than hold the agent's start.
        await using var listener = BridgeListener.Open();
        var silent = Task.Run(async () =>
        {
            var c = await listener.AcceptAsync(Cancel);
            await BridgeWire.ReadAsync(c, Cancel);
            return c; // kept open, never answered
        });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var code = await McpPipe.RunAsync(listener.Name, listener.Key.Encode(), Stream.Null, Stream.Null, McpPipe.Connect, new StringWriter(), Cancel)
            .WaitAsync(McpPipe.AnswerLimit + TimeSpan.FromSeconds(10), Cancel);
        Assert.Equal(McpPipe.Failed, code);
        Assert.True(clock.Elapsed < McpPipe.AnswerLimit + TimeSpan.FromSeconds(5));
        await (await silent).DisposeAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.123")]
    [InlineData("2.123.AAAA")]
    [InlineData("1.-5.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task TheHelperExitsWithoutItsKey(string? key)
    {
        var connected = false;
        var code = await McpPipe.RunAsync("none", key, Stream.Null, Stream.Null, (_, _) => { connected = true; throw new IOException(); }, TextWriter.Null, Cancel);
        Assert.Equal(McpPipe.Usage, code);
        Assert.False(connected);
    }

    [Fact]
    public async Task TheHelperExitsWhenTheAppsPipeIsMissing()
    {
        var key = BridgeKey.New(Environment.ProcessId).Encode();
        var name = OperatingSystem.IsWindows() ? "peguwire-companion-missing-" + Guid.NewGuid().ToString("N") : Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Assert.Equal(McpPipe.Failed, await McpPipe.RunAsync(name, key, Stream.Null, Stream.Null, McpPipe.Connect, TextWriter.Null, Cancel));
    }

    [Fact]
    public void TheKeyRoundTripsAndIsNewEachTime()
    {
        var a = BridgeKey.New(4242);
        var back = BridgeKey.Parse(a.Encode());
        Assert.Equal(4242, back!.Value.AppProcessId);
        Assert.Equal(a.Secret, back.Value.Secret);
        Assert.NotEqual(a.Secret, BridgeKey.New(4242).Secret);
    }

    [Fact]
    public async Task TheHelperCarriesAnAgentsLinesToTheToolsAndBack()
    {
        var data = new FakeData();
        data.Terminals.Add(FakeData.Agent(1, layout: "Build"));
        await using var listener = BridgeListener.Open();
        var check = new InitCheck();
        check.Decide(ToolCheck.Passed);
        var session = new ToolBridgeSession(new CompanionTools(data, new CapturingLogger()), check, new CapturingLogger(), _ => { });
        session.BeginTurn();
        var served = Task.Run(async () => await session.RunAsync(await listener.AcceptAsync(Cancel), listener.Key.Secret, Cancel));

        using var agentIn = new AnonymousPipeServerStream(PipeDirection.Out);
        using var helperIn = new AnonymousPipeClientStream(PipeDirection.In, agentIn.ClientSafePipeHandle);
        var output = new LineSink();
        var helper = McpPipe.RunAsync(listener.Name, listener.Key.Encode(), helperIn, output, McpPipe.Connect, TextWriter.Null, Cancel);

        var lines = """
            {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}
            {"jsonrpc":"2.0","method":"notifications/initialized"}
            {"jsonrpc":"2.0","id":2,"method":"tools/list"}
            {"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"peguwire_agents","arguments":{}}}
            """.Replace("\r\n", "\n") + "\n";
        await agentIn.WriteAsync(Encoding.UTF8.GetBytes(lines), Cancel);
        await agentIn.FlushAsync(Cancel);
        await output.WaitFor(3).WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        agentIn.Dispose(); // the agent ends: the helper's input closes

        Assert.Equal(McpPipe.Done, await helper.WaitAsync(TimeSpan.FromSeconds(5), Cancel));
        Assert.Equal(BridgeEnd.Closed, await served.WaitAsync(TimeSpan.FromSeconds(5), Cancel));
        var answers = output.Lines.Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.Equal([1, 2, 3], answers.Select(a => a.GetProperty("id").GetInt32()));
        var text = answers[2].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Equal("Build", JsonDocument.Parse(text).RootElement.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task OnWindowsThePipeIsTheCurrentUsersAndNoNetworkLogons()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows pipe");
            return;
        }
        await using var listener = BridgeListener.Open();
        var rules = new List<(bool IsInherited, bool Allow, string Who)>();
        foreach (PipeAccessRule r in listener.Pipe!.GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)))
            rules.Add((r.IsInherited, r.AccessControlType == AccessControlType.Allow, r.IdentityReference.Value));
        var me = WindowsIdentity.GetCurrent().User!.Value;
        var network = new SecurityIdentifier(WellKnownSidType.NetworkSid, null).Value;
        Assert.DoesNotContain(rules, r => r.IsInherited);
        Assert.Equal([me], rules.Where(r => r.Allow).Select(r => r.Who));
        Assert.Contains(rules, r => !r.Allow && r.Who == network);
    }

    [Fact]
    public void OnWindowsAPipeAlreadyThereIsNeverJoined()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows pipe");
            return;
        }
        // A squatter got the name first, allowing any number of instances: the listener refuses to be its second.
        var random = Guid.NewGuid().ToString("N");
        using var squatter = new NamedPipeServerStream($"peguwire-companion-{random}", PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances);
        Assert.ThrowsAny<Exception>(() => BridgeListener.Open(null, random));
    }

    [Fact]
    public async Task OnLinuxTheSocketsFolderAndModeAreTheUsersOnly()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix socket");
            return;
        }
        var parent = Directory.CreateTempSubdirectory("peguwire-bridge-test").FullName;
        try
        {
            // A folder left open by someone is made user-only again.
            Directory.CreateDirectory(Path.Combine(parent, BridgeListener.FolderName));
            File.SetUnixFileMode(Path.Combine(parent, BridgeListener.FolderName), (UnixFileMode)0b111_111_111);
            await using var listener = BridgeListener.Open(parent);
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, new DirectoryInfo(Path.GetDirectoryName(listener.Name)!).UnixFileMode);
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(listener.Name));
            Assert.StartsWith(Path.Combine(parent, BridgeListener.FolderName), listener.Name, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(parent, recursive: true);
        }
    }

    /// <summary>A stream the helper writes the agent's answers to, split into lines.</summary>
    sealed class LineSink : Stream
    {
        readonly List<byte> _pending = [];
        readonly List<string> _lines = [];
        readonly List<(int Count, TaskCompletionSource Done)> _waits = [];

        public IReadOnlyList<string> Lines { get { lock (_lines) return [.. _lines]; } }

        public Task WaitFor(int count)
        {
            lock (_lines)
            {
                if (_lines.Count >= count) return Task.CompletedTask;
                var t = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _waits.Add((count, t));
                return t.Task;
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            lock (_lines)
            {
                foreach (var b in buffer.AsSpan(offset, count))
                {
                    if (b == '\n') { _lines.Add(Encoding.UTF8.GetString([.. _pending])); _pending.Clear(); }
                    else _pending.Add(b);
                }
                foreach (var w in _waits.Where(w => _lines.Count >= w.Count)) w.Done.TrySetResult();
            }
        }

        public override void WriteByte(byte value) => Write([value], 0, 1);
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
