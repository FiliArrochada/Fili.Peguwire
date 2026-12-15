using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Brain.Local;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>An engine already running: a Unix socket that relays each connection to a <see cref="FakeModelServer"/>.</summary>
sealed class SocketEngine : ILocalEngine
{
    readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    readonly CancellationTokenSource _stop = new();
    readonly string _folder = Directory.CreateTempSubdirectory("peguwire-br6-").FullName;

    public SocketEngine(int port)
    {
        Socket = Path.Combine(_folder, "engine.sock");
        _listener.Bind(new UnixDomainSocketEndPoint(Socket));
        _listener.Listen();
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                Socket client;
                try
                {
                    client = await _listener.AcceptAsync(_stop.Token);
                }
                catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException)
                {
                    return;
                }
                _ = Task.Run(async () =>
                {
                    using var inner = new TcpClient();
                    await inner.ConnectAsync(IPAddress.Loopback, port);
                    await using var a = new NetworkStream(client, ownsSocket: true);
                    await using var b = inner.GetStream();
                    await Task.WhenAny(a.CopyToAsync(b), b.CopyToAsync(a));
                });
            }
        });
    }

    public string Socket { get; }

    public int Starts;

    public Task<string?> EnsureAsync(string model, CancellationToken cancel)
    {
        Starts++;
        return Task.FromResult<string?>(Socket);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Dispose();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>BR6 (ADR-0032): the fact check (D55, D56), the clock fields, the pinned download (D61), the brain over its socket.</summary>
public sealed class LocalBrainTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    const long Now = 1_800_000_000_000; // 2027-01-15 08:00 UTC

    static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    static string Agents(long since) => new JsonObject
    {
        ["untrusted"] = true,
        ["items"] = new JsonArray(new JsonObject
        {
            ["terminal"] = "t1", ["name"] = "api-server", ["agent"] = "claude", ["state"] = "blocked",
            ["waitingSeconds"] = 430, ["waitingSince"] = since,
            ["windows"] = new JsonArray(new JsonObject { ["name"] = "five_hour", ["minutes"] = 300, ["percentUsed"] = 82 }),
        }),
    }.ToJsonString();

    static readonly string[] Vocabulary = ["api-server", "frontend", "claude", "codex", "desk"];

    static FactVerdict Check(string answer, string words = "who needs me?") =>
        FactCheck.Check(answer, words, [Agents(Now - 430_000)], Vocabulary, Now, Utc);

    [Theory]
    [InlineData("api-server (claude) needs you: it has waited 7 minutes.")]
    [InlineData("api-server has waited 430 seconds; its five-hour window is 82% used.")]
    [InlineData("api-server has needed you since 07:52.")]
    [InlineData("1 terminal needs you: api-server.")]
    [InlineData("api-server's five-hour window has 18% left.")]
    public void An_answer_traced_to_the_turns_results_passes(string answer) => Assert.True(Check(answer).Passed);

    [Theory]
    [InlineData("api-server has waited 12 minutes.", "number")]
    [InlineData("api-server's window is 91% used.", "number")]
    [InlineData("api-server has needed you since 09:15.", "clock")]
    [InlineData("frontend needs you.", "name")]
    [InlineData("codex in api-server needs you.", "name")]
    public void An_answer_naming_what_the_tools_did_not_show_is_refused_with_its_kind_only(string answer, string kind)
    {
        var verdict = Check(answer);
        Assert.False(verdict.Passed);
        Assert.Equal(kind, Assert.Single(verdict.Offending));
    }

    [Fact]
    public void The_persons_own_words_may_be_repeated() =>
        Assert.True(Check("I can't tell what frontend did in the last 45 minutes.", "what did frontend do in the last 45 minutes?").Passed);

    [Fact]
    public void Clock_fields_are_added_beside_every_time_and_wait_and_the_frozen_names_stay()
    {
        var added = JsonNode.Parse(ClockFields.Add(Agents(Now - 430_000), Now, Utc))!;
        var item = added["items"]![0]!;
        Assert.Equal("07:52", (string?)item["waitingSinceClock"]);
        Assert.Equal(7, (int?)item["waitingMinutes"]);
        Assert.Equal(430, (int?)item["waitingSeconds"]);
        Assert.Equal("08:00", (string?)added["nowClock"]);
        Assert.Null(item["windows"]![0]!["minutesClock"]); // 300 minutes is not a time
    }

    sealed class BytesHandler(byte[] body) : HttpMessageHandler
    {
        public int Requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
        }
    }

    static LocalModel Pinned(byte[] bytes) => new(new LocalModelInfo("test", bytes.Length, "MIT", "a test"), new Uri("https://example.invalid/m.gguf"),
        Convert.ToHexStringLower(SHA256.HashData(bytes)), "m.gguf");

    [Fact]
    public async Task A_download_is_kept_only_when_its_hash_is_the_pinned_one()
    {
        var folder = Directory.CreateTempSubdirectory("peguwire-br6-").FullName;
        try
        {
            var good = "a model file"u8.ToArray();
            var tampered = "a model fild"u8.ToArray(); // same length, one byte changed
            var store = new LocalModelStore(folder, Pinned(good), new BytesHandler(tampered));
            Assert.Equal(LocalDownload.HashMismatch, await store.DownloadAsync(new Progress<double>(), Cancel));
            Assert.False(store.Downloaded);
            Assert.Empty(Directory.GetFiles(folder)); // nothing kept, not even the partial file

            store = new LocalModelStore(folder, Pinned(good), new BytesHandler(good));
            Assert.Equal(LocalDownload.Done, await store.DownloadAsync(new Progress<double>(), Cancel));
            Assert.True(store.Downloaded);
            Assert.Equal(good, await File.ReadAllBytesAsync(store.Path, Cancel));

            store.Remove();
            Assert.False(store.Downloaded);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void BR6_is_offered_only_with_its_engine_enough_memory_and_the_model_downloaded()
    {
        var folder = Directory.CreateTempSubdirectory("peguwire-br6-").FullName;
        try
        {
            var bytes = "m"u8.ToArray();
            using var engine = new SocketEngine(1);
            using var none = new LocalBrainSetup(folder, null, 16L << 30, new FakeData(), Pinned(bytes));
            using var small = new LocalBrainSetup(folder, engine, 6L << 30, new FakeData(), Pinned(bytes));
            using var ready = new LocalBrainSetup(folder, engine, 8L << 30, new FakeData(), Pinned(bytes));
            Assert.Equal(LocalUnavailable.NoEngine, none.Why);
            Assert.Equal(LocalUnavailable.TooLittleMemory, small.Why);
            Assert.Equal(LocalUnavailable.None, ready.Why);
            Assert.Null(ready.Brain); // not downloaded yet

            Directory.CreateDirectory(Path.GetDirectoryName(ready.ModelPath)!);
            File.WriteAllBytes(ready.ModelPath, bytes);
            Assert.Null(small.Brain);
            var brain = Assert.IsType<LocalBrain>(ready.Brain);
            Assert.False(brain.Capabilities.Path.LeavesDevice);
            Assert.Equal(BrainKinds.Local, brain.Capabilities.Kind);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    static FakeData World()
    {
        var data = new FakeData { Now = Now };
        data.Terminals.Add(new TerminalSnapshot { Computer = "desk", Address = "w1:t1", Number = 1, LayoutName = "api-server" });
        data.Terminals.Add(new TerminalSnapshot { Computer = "desk", Address = "w1:t2", Number = 2, LayoutName = "frontend" });
        return data;
    }

    sealed class AgentsTools : ICompanionTools
    {
        public IReadOnlyList<ToolSpec> List => ToolCatalog.All;

        public ValueTask<ToolResult> CallAsync(ToolId tool, System.Text.Json.JsonElement? arguments, Fili.Peguwire.Companion.Turns.CompanionTurn turn, CancellationToken cancel) =>
            ValueTask.FromResult(new ToolResult(false, Agents(Now - 430_000)));
    }

    [Fact]
    public async Task Over_its_socket_the_brain_shows_a_checked_answer_and_withholds_one_naming_what_the_tools_did_not_show()
    {
        await using var server = new FakeModelServer()
            .Reply(FakeModelServer.Calls(("peguwire_agents", "{}")))
            .Reply(FakeModelServer.Answer("api-server needs you since 07:52."))
            .Reply(FakeModelServer.Calls(("peguwire_agents", "{}")))
            .Reply(FakeModelServer.Answer("frontend needs you since 07:52."));
        using var engine = new SocketEngine(server.Port);
        using var brain = new LocalBrain(engine, "model.gguf", World(), Utc);

        var shown = await brain.TurnAsync("who needs me?", new AgentsTools(), Turn.Local(), Cancel);
        Assert.Equal(BrainFailure.None, shown.Failure);
        Assert.Equal("api-server needs you since 07:52.", shown.Text);

        var withheld = await brain.TurnAsync("who needs me?", new AgentsTools(), Turn.Local(), Cancel);
        Assert.Equal(BrainFailure.Unchecked, withheld.Failure);
        Assert.Null(withheld.Text);

        Assert.Equal(4, server.Requests.Count);
        Assert.StartsWith("POST /v1/chat/completions", server.Requests[0].Line, StringComparison.Ordinal);
        Assert.Contains("waitingSinceClock", server.Requests[1].Body, StringComparison.Ordinal); // the model read the clock fields
    }
}
