using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Companion.Brain.OpenAi;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>A model server on loopback that answers each request with the next scripted reply and keeps what it was sent.</summary>
sealed class FakeModelServer : IAsyncDisposable
{
    readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    readonly Queue<(int Status, string Body, string Headers)> _replies = new();
    readonly CancellationTokenSource _stop = new();
    readonly Task _serving;

    public FakeModelServer()
    {
        _listener.Start();
        _serving = Task.Run(ServeAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public Uri Address => new($"http://127.0.0.1:{Port}/v1");

    /// <summary>Each request as received: its first line, headers and body.</summary>
    public List<(string Line, string Headers, string Body)> Requests { get; } = [];

    /// <summary>Connections accepted, whether or not a request came.</summary>
    public int Connections;

    /// <summary>Holds every reply until released (for the stop).</summary>
    public TaskCompletionSource? Hold { get; set; }

    public FakeModelServer Reply(string body, int status = 200, string? location = null, string? retryAfter = null)
    {
        _replies.Enqueue((status, body,
            (location is null ? "" : $"Location: {location}\r\n") + (retryAfter is null ? "" : $"Retry-After: {retryAfter}\r\n")));
        return this;
    }

    public static string Answer(string text, int input = 10, int output = 2) =>
        new JsonObject
        {
            ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = text } }),
            ["usage"] = new JsonObject { ["prompt_tokens"] = input, ["completion_tokens"] = output },
        }.ToJsonString();

    public static string Calls(params (string Name, string Arguments)[] calls) =>
        new JsonObject
        {
            ["choices"] = new JsonArray(new JsonObject
            {
                ["message"] = new JsonObject
                {
                    ["role"] = "assistant",
                    ["content"] = null,
                    ["tool_calls"] = new JsonArray([.. calls.Select((c, i) => (JsonNode)new JsonObject
                    {
                        ["id"] = $"call_{i}", ["type"] = "function",
                        ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.Arguments },
                    })]),
                },
            }),
            ["usage"] = new JsonObject { ["prompt_tokens"] = 20, ["completion_tokens"] = 5 },
        }.ToJsonString();

    async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
            Interlocked.Increment(ref Connections);
            _ = Task.Run(() => HandleAsync(client));
        }
    }

    async Task HandleAsync(TcpClient client)
    {
        using var _ = client;
        var stream = client.GetStream();
        var buffer = new List<byte>();
        var chunk = new byte[8192];
        int headerEnd;
        while ((headerEnd = IndexOf(buffer, "\r\n\r\n"u8)) < 0)
        {
            var n = await stream.ReadAsync(chunk);
            if (n == 0)
                return;
            buffer.AddRange(chunk.AsSpan(0, n).ToArray());
        }
        var head = Encoding.ASCII.GetString([.. buffer.Take(headerEnd)]);
        var length = head.Split("\r\n").Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            .Select(p => int.Parse(p[1].Trim(), System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault();
        while (buffer.Count < headerEnd + 4 + length)
        {
            var n = await stream.ReadAsync(chunk);
            if (n == 0)
                break;
            buffer.AddRange(chunk.AsSpan(0, n).ToArray());
        }
        var lines = head.Split("\r\n", 2);
        lock (Requests)
            Requests.Add((lines[0], lines.ElementAtOrDefault(1) ?? "", Encoding.UTF8.GetString([.. buffer.Skip(headerEnd + 4)])));
        if (Hold is { } hold)
            await hold.Task.WaitAsync(_stop.Token).ContinueWith(_ => { }, TaskScheduler.Default);
        (int Status, string Body, string Headers) reply;
        lock (_replies)
            reply = _replies.Count > 0 ? _replies.Dequeue() : (500, "{}", "");
        var body = Encoding.UTF8.GetBytes(reply.Body);
        var response = $"HTTP/1.1 {reply.Status} X\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n"
            + reply.Headers + "\r\n";
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
            await stream.WriteAsync(body);
        }
        catch (IOException)
        {
            // the client went away (the stop)
        }
    }

    static int IndexOf(List<byte> haystack, ReadOnlySpan<byte> needle)
    {
        for (var i = 0; i + needle.Length <= haystack.Count; i++)
        {
            var match = true;
            for (var j = 0; j < needle.Length && match; j++)
                match = haystack[i + j] == needle[j];
            if (match)
                return i;
        }
        return -1;
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        await _serving.ContinueWith(_ => { }, TaskScheduler.Default);
        _stop.Dispose();
    }
}

/// <summary>Tools that answer from a script and keep what they were asked; nothing real behind them.</summary>
sealed class ScriptedTools : ICompanionTools
{
    public List<(ToolId Tool, string? Arguments)> Calls { get; } = [];

    public IReadOnlyList<ToolSpec> List => ToolCatalog.All;

    public ValueTask<ToolResult> CallAsync(ToolId tool, JsonElement? arguments, CompanionTurn turn, CancellationToken cancel)
    {
        Calls.Add((tool, arguments?.GetRawText()));
        return ValueTask.FromResult(new ToolResult(false, $$"""{"untrusted":true,"items":["canary-tool-result-{{Calls.Count}}"]}"""));
    }
}

/// <summary>BR2 and BR3 over the OpenAI-compatible API (design 29 phase 4b; FR-29, FR-33, NFR-7; 05 § BR2 and BR3 transport).</summary>
public sealed class ModelBrainTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    static ModelBrain Brain(Uri address, string? key = null, Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null) =>
        new(BrainKinds.Server, new ModelEndpoint(address, "small-model", key), resolve);

    [Fact]
    public async Task The_tools_go_as_functions_each_call_goes_through_the_tools_and_the_answer_comes_back_with_its_usage()
    {
        await using var server = new FakeModelServer()
            .Reply(FakeModelServer.Calls(("peguwire_agents", "{}"), ("not_ours", "{}")))
            .Reply(FakeModelServer.Answer("t1 needs you.", input: 30, output: 4));
        using var brain = Brain(server.Address);
        var tools = new ScriptedTools();

        var answer = await brain.TurnAsync("who needs me?", tools, Turn.Local(), Cancel);

        Assert.Equal((BrainFailure.None, "t1 needs you."), (answer.Failure, answer.Text));
        Assert.Equal((50L, 9L), (answer.Usage!.InputTokens!.Value, answer.Usage.OutputTokens!.Value));
        Assert.Equal(ToolId.Agents, Assert.Single(tools.Calls).Tool); // the unknown name is never called
        Assert.Equal(2, server.Requests.Count);
        var first = JsonNode.Parse(server.Requests[0].Body)!;
        Assert.Equal(ToolCatalog.Names.Order(), first["tools"]!.AsArray().Select(t => t!["function"]!["name"]!.GetValue<string>()).Order());
        Assert.Equal("small-model", first["model"]!.GetValue<string>());
        Assert.StartsWith("POST /v1/chat/completions ", server.Requests[0].Line, StringComparison.Ordinal);
        var second = JsonNode.Parse(server.Requests[1].Body)!["messages"]!.AsArray();
        var results = second.Where(m => m!["role"]!.GetValue<string>() == "tool").Select(m => m!["content"]!.GetValue<string>()).ToList();
        Assert.Contains("canary-tool-result-1", results[0], StringComparison.Ordinal);
        Assert.Contains("No such tool", results[1], StringComparison.Ordinal);
        Assert.DoesNotContain("Authorization", server.Requests[0].Headers, StringComparison.OrdinalIgnoreCase); // no key, none sent
    }

    [Fact]
    public async Task A_redirect_is_never_followed()
    {
        await using var elsewhere = new FakeModelServer().Reply(FakeModelServer.Answer("moved"));
        await using var server = new FakeModelServer().Reply("{}", status: 307, location: elsewhere.Address + "/chat/completions");
        using var brain = Brain(server.Address);

        var answer = await brain.TurnAsync("who needs me?", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.BrainError, answer.Failure);
        Assert.Equal(0, elsewhere.Connections); // the words never reached the other host
    }

    [Fact]
    public async Task A_key_goes_only_over_https_so_plain_http_with_a_key_sends_nothing()
    {
        await using var server = new FakeModelServer().Reply(FakeModelServer.Answer("never"));
        using var brain = Brain(server.Address, key: "canary-key-123");

        Assert.Equal(EndpointRefusal.KeyNeedsHttps, brain.Endpoint.Check());
        var answer = await brain.TurnAsync("who needs me?", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.StartFailed, answer.Failure);
        Assert.Equal(0, server.Connections);
        Assert.Equal(BrainCost.PersonsKey, brain.Capabilities.Cost);
        Assert.Equal(EndpointRefusal.None, new ModelEndpoint(new Uri("https://models.example/v1"), "m", "k").Check());
        Assert.True(new ModelEndpoint(server.Address, "m").PlainHttp); // allowed without a key, warned
    }

    [Fact]
    public async Task A_name_for_this_computer_is_judged_on_the_address_it_resolves_to_at_each_connection()
    {
        await using var server = new FakeModelServer().Reply(FakeModelServer.Answer("first")).Reply(FakeModelServer.Answer("second"));
        var answers = new Queue<IPAddress>([IPAddress.Loopback, IPAddress.Parse("10.0.0.5")]);
        using var brain = Brain(new Uri($"http://localhost:{server.Port}/v1"), resolve: (_, _) => Task.FromResult<IPAddress[]>([answers.Dequeue()]));

        Assert.True(brain.Endpoint.NamesThisComputer);
        Assert.Equal("first", (await brain.TurnAsync("one", new ScriptedTools(), Turn.Local(), Cancel)).Text);
        // The same name now resolves to another host: refused before any connection, the consent did not cover it.
        await Task.Delay(10, Cancel);
        using var fresh = Brain(new Uri($"http://localhost:{server.Port}/v1"), resolve: (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Parse("10.0.0.5")]));
        Assert.Equal(BrainFailure.PathOff, (await fresh.TurnAsync("two", new ScriptedTools(), Turn.Local(), Cancel)).Failure);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task A_name_for_this_computer_is_refused_if_any_address_is_elsewhere_and_each_loopback_address_is_tried()
    {
        await using var server = new FakeModelServer().Reply(FakeModelServer.Answer("reached"));
        // ::1 first, where nothing listens (the server is on 127.0.0.1 only): the next address is tried.
        using var both = Brain(new Uri($"http://localhost:{server.Port}/v1"), resolve: (_, _) => Task.FromResult<IPAddress[]>([IPAddress.IPv6Loopback, IPAddress.Loopback]));
        Assert.Equal("reached", (await both.TurnAsync("one", new ScriptedTools(), Turn.Local(), Cancel)).Text);

        // Loopback first but another host after it: refused before any connection.
        using var mixed = Brain(new Uri($"http://localhost:{server.Port}/v1"), resolve: (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Loopback, IPAddress.Parse("10.0.0.5")]));
        Assert.Equal(BrainFailure.PathOff, (await mixed.TurnAsync("two", new ScriptedTools(), Turn.Local(), Cancel)).Failure);
        Assert.Single(server.Requests);
    }

    [Fact]
    public void Every_model_path_counts_as_leaving_the_device_and_its_destination_is_the_address()
    {
        using var local = Brain(new Uri("http://127.0.0.1:8080/v1"));
        using var lan = Brain(new Uri("http://192.168.1.20:8080/v1"));

        Assert.True(local.Capabilities.Path.LeavesDevice); // a loopback server may forward elsewhere: consent still asked
        Assert.True(local.Endpoint.NamesThisComputer);
        Assert.False(lan.Endpoint.NamesThisComputer);
        Assert.Equal("http://192.168.1.20:8080", lan.Capabilities.Path.Destination);
        Assert.NotEqual(local.Capabilities.Path, lan.Capabilities.Path); // another address is another consent
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("""{"choices":[]}""")]
    [InlineData("""{"choices":[{"message":{"role":"assistant","content":""}}]}""")]
    [InlineData("""{"choices":[{"message":{"role":"assistant","content":{"nested":"object"}}}]}""")]
    [InlineData("""{"usage":"x","choices":[1]}""")]                                    // shapes that would throw if indexed
    [InlineData("""{"choices":[{"message":{"role":"assistant","tool_calls":["s",{"function":"s"}]}}],"usage":{"prompt_tokens":[1]}}""")]
    public async Task A_malformed_or_empty_reply_is_a_typed_failure_never_shown_as_words(string reply)
    {
        await using var server = new FakeModelServer().Reply(reply);
        using var brain = Brain(server.Address);

        var answer = await brain.TurnAsync("who needs me?", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.BrainError, answer.Failure);
        Assert.Null(answer.Text);
    }

    [Fact]
    public async Task A_rate_limit_is_quota_used_up_with_the_reset_it_gave_and_the_usage_so_far()
    {
        var time = new ManualTime();
        await using var server = new FakeModelServer()
            .Reply(FakeModelServer.Calls(("peguwire_agents", "{}")))
            .Reply("""{"error":{"message":"canary-provider-words"}}""", status: 429, retryAfter: "120");
        using var brain = new ModelBrain(BrainKinds.Keyed, new ModelEndpoint(server.Address, "small-model"), time: time);

        var answer = await brain.TurnAsync("who needs me?", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.QuotaUsed, answer.Failure);
        Assert.Equal(time.GetUtcNow().AddSeconds(120), answer.ResetsAt);
        Assert.Null(answer.Text); // the provider's own words are never shown
        Assert.Equal((20L, 5L), (answer.Usage!.InputTokens!.Value, answer.Usage.OutputTokens!.Value)); // the round before it still counted
    }

    // ManualTime starts at 2026-01-01T00:00:00Z.
    [Theory]
    [InlineData("Thu, 01 Jan 2026 01:00:00 GMT", "{}", 3600.0)]                     // HTTP's date form
    [InlineData(null, """[{"error":{"code":429,"status":"RESOURCE_EXHAUSTED","details":[{"@type":"type.googleapis.com/google.rpc.RetryInfo","retryDelay":"23s"}]}}]""", 23.0)] // Gemini's
    [InlineData(null, """{"error":{"details":[{"retryDelay":"1.5s"}]}}""", 1.5)]
    [InlineData(null, "{}", null)]                                                // no reset given
    [InlineData(null, "not json", null)]
    [InlineData("Wed, 31 Dec 2025 23:00:00 GMT", "{}", null)]                     // already past
    [InlineData("999999999", "{}", null)]                                         // past any believable wait
    [InlineData(null, """{"retryDelay":"soon"}""", null)]
    public async Task A_rate_limits_reset_is_read_only_from_what_the_provider_said(string? retryAfter, string body, double? seconds)
    {
        var time = new ManualTime();
        await using var server = new FakeModelServer().Reply(body, status: 429, retryAfter: retryAfter);
        using var brain = new ModelBrain(BrainKinds.Keyed, new ModelEndpoint(server.Address, "small-model"), time: time);

        var answer = await brain.TurnAsync("hi", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.QuotaUsed, answer.Failure);
        Assert.Equal(seconds is { } s ? time.GetUtcNow().AddSeconds(s) : null, answer.ResetsAt);
    }

    [Fact]
    public async Task Another_refusal_stays_a_brain_error_with_no_reset()
    {
        await using var server = new FakeModelServer().Reply("""{"error":{"details":[{"retryDelay":"23s"}]}}""", status: 503, retryAfter: "60");
        using var brain = Brain(server.Address);

        var answer = await brain.TurnAsync("hi", new ScriptedTools(), Turn.Local(), Cancel);

        Assert.Equal((BrainFailure.BrainError, (DateTimeOffset?)null), (answer.Failure, answer.ResetsAt));
    }

    [Fact]
    public async Task A_model_that_keeps_calling_tools_is_ended_at_the_cap()
    {
        await using var server = new FakeModelServer();
        for (var i = 0; i < ModelBrain.MaxRounds + 2; i++)
            server.Reply(FakeModelServer.Calls(("peguwire_agents", "{}")));
        using var brain = Brain(server.Address);
        var tools = new ScriptedTools();

        var answer = await brain.TurnAsync("loop", tools, Turn.Local(), Cancel);

        Assert.Equal(BrainFailure.BrainError, answer.Failure);
        Assert.Equal(ModelBrain.MaxRounds, server.Requests.Count);
        Assert.Equal(ModelBrain.MaxRounds, tools.Calls.Count);
    }

    [Fact]
    public async Task Nothing_listening_is_missing_and_the_stop_cancels_the_request()
    {
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }
        using var nobody = Brain(new Uri($"http://127.0.0.1:{port}/v1"));
        Assert.Equal(BrainFailure.Missing, (await nobody.TurnAsync("hi", new ScriptedTools(), Turn.Local(), Cancel)).Failure);

        await using var server = new FakeModelServer { Hold = new TaskCompletionSource() };
        server.Reply(FakeModelServer.Answer("late"));
        using var brain = Brain(server.Address);
        using var stop = new CancellationTokenSource();
        var running = brain.TurnAsync("hi", new ScriptedTools(), Turn.Local(), stop.Token);
        while (server.Requests.Count == 0)
            await Task.Delay(10, Cancel);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
        server.Hold.SetResult();
    }
}
