using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Bridge;

/// <summary>What the offered-tools check found for one agent process.</summary>
public enum ToolCheck
{
    Passed,
    Failed,
}

/// <summary>
/// The offered-tools check of one agent process, as the bridge waits on it (D46). <see cref="Verdict"/>
/// completes once the process's init has been checked; until then no tool call is answered.
/// </summary>
public interface IToolCheckGate
{
    Task<ToolCheck> Verdict { get; }
}

/// <summary>Why a bridge connection ended.</summary>
public enum BridgeEnd
{
    /// <summary>The helper closed between messages: the agent ended.</summary>
    Closed,
    BadSecret,
    /// <summary>A message out of bounds, or cut short.</summary>
    Broken,
    /// <summary>The offered-tools check failed while a call waited: the tree is to be ended (D46).</summary>
    CheckFailed,
    /// <summary>No verdict within the turn's limit while a call waited: the tree is to be ended (D46, FR-33).</summary>
    HoldTimedOut,
    Cancelled,
}

/// <summary>A request the bridge answered with a refusal.</summary>
public enum BridgeRefusal
{
    BetweenTurns,
    UnknownTool,
    Malformed,
    UnknownMethod,
}

/// <summary>Bounds of one bridge connection.</summary>
public sealed record BridgeOptions
{
    /// <summary>A turn's wall limit (FR-33, provisional): a held call waits no longer than the turn may run.</summary>
    public TimeSpan TurnLimit { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long the helper has to send its secret.</summary>
    public TimeSpan HelloLimit { get; init; } = TimeSpan.FromSeconds(5);

    public string ServerVersion { get; init; } = "1";
}

/// <summary>
/// The app's end of one agent process's bridge (ADR-0029): checks the secret, then speaks MCP over
/// <see cref="BridgeWire"/> messages, serving <see cref="ICompanionTools"/>.
/// <list type="bullet">
/// <item><c>initialize</c> and <c>tools/list</c> are answered at once: the agent lists its tools before its
/// init, and the check reads that list.</item>
/// <item><b>Held until checked (D46).</b> A <c>tools/call</c> is answered only once
/// <see cref="IToolCheckGate.Verdict"/> is <see cref="ToolCheck.Passed"/>. It waits at most until the turn's
/// limit; a failed check (one that faulted or was cancelled included) or no verdict in time answers nothing,
/// asks for the tree to be ended and closes. Messages are served one at a time, so while a call is held
/// nothing else the agent sends is read, a <c>ping</c> or a cancellation included, and a closed pipe is
/// noticed only after the hold: whatever stops a turn must not count on this loop to see it.</item>
/// <item>Calls are answered only while a turn runs (<see cref="BeginTurn"/>, <see cref="EndTurn"/>); a call
/// between turns is refused.</item>
/// </list>
/// Nothing a brain sent is logged: methods, outcomes and counts only (NFR-11).
/// </summary>
public sealed class ToolBridgeSession(
    ICompanionTools tools,
    IToolCheckGate gate,
    ILogger log,
    Action<BridgeEnd> endTree,
    BridgeOptions? options = null,
    TimeProvider? time = null)
{
    /// <summary>The MCP revisions this server speaks; it answers with the agent's when listed, else the newest.</summary>
    static readonly string[] Revisions = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

    readonly BridgeOptions _options = options ?? new BridgeOptions();
    readonly TimeProvider _time = time ?? TimeProvider.System;
    readonly Lock _turn = new();
    CompanionTurn? _current;
    TurnClock? _ownClock;
    int _calls;
    int _reads;

    /// <summary>Read tools answered without error: the self-test's evidence that the agent reached Peguwire (D29).</summary>
    public int ReadsAnswered => Volatile.Read(ref _reads);

    /// <summary>
    /// A turn starts: calls are answered (once checked) until <see cref="EndTurn"/> or the turn's clock runs out.
    /// With no <paramref name="turn"/>, one with the options' limit and nothing released.
    /// </summary>
    public void BeginTurn(CompanionTurn? turn = null)
    {
        TurnClock? old;
        lock (_turn)
        {
            old = _ownClock;
            _ownClock = turn is null ? new TurnClock(_options.TurnLimit, _time) : null;
            _current = turn ?? new CompanionTurn(_ownClock!);
        }
        old?.Dispose();
    }

    public void EndTurn()
    {
        TurnClock? old;
        lock (_turn)
        {
            old = _ownClock;
            (_current, _ownClock) = (null, null);
        }
        old?.Dispose();
    }

    /// <summary>The running turn, while its clock has time left.</summary>
    CompanionTurn? Running()
    {
        lock (_turn)
            return _current is { } t && !t.Clock.Expired.IsCancellationRequested ? t : null;
    }

    /// <summary>Serves one connection to its end. The caller owns <paramref name="connection"/>.</summary>
    public async Task<BridgeEnd> RunAsync(Stream connection, ReadOnlyMemory<byte> secret, CancellationToken cancel)
    {
        var clock = Stopwatch.StartNew();
        var end = await ServeAsync(connection, secret, cancel).ConfigureAwait(false);
        if (end is BridgeEnd.CheckFailed or BridgeEnd.HoldTimedOut)
            endTree(end);
        CompanionLog.BridgeEnded(log, end, _calls, clock.ElapsedMilliseconds);
        return end;
    }

    async Task<BridgeEnd> ServeAsync(Stream connection, ReadOnlyMemory<byte> secret, CancellationToken cancel)
    {
        try
        {
            using (var hello = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                hello.CancelAfter(_options.HelloLimit);
                byte[]? given;
                try
                {
                    given = await BridgeWire.ReadAsync(connection, hello.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
                {
                    return BridgeEnd.BadSecret;
                }
                if (given is null || !CryptographicOperations.FixedTimeEquals(given, secret.Span))
                    return BridgeEnd.BadSecret;
            }
            await BridgeWire.WriteAsync(connection, new[] { BridgeWire.Accepted }, cancel).ConfigureAwait(false);

            while (true)
            {
                var message = await BridgeWire.ReadAsync(connection, cancel).ConfigureAwait(false);
                if (message is null)
                    return BridgeEnd.Closed;
                var (answer, end) = await AnswerAsync(message, cancel).ConfigureAwait(false);
                if (end is { } stop)
                    return stop;
                if (answer is not null)
                    await BridgeWire.WriteAsync(connection, answer, cancel).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return BridgeEnd.Cancelled;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ObjectDisposedException)
        {
            return BridgeEnd.Broken;
        }
    }

    /// <summary>The answer to one message (null for a notification), or how the connection ends.</summary>
    async Task<(byte[]? Answer, BridgeEnd? End)> AnswerAsync(byte[] message, CancellationToken cancel)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(message);
        }
        catch (JsonException)
        {
            CompanionLog.Refused(log, BridgeRefusal.Malformed);
            return (Error(null, -32700, "Parse error"), null);
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("method", out var m) || m.ValueKind != JsonValueKind.String)
            {
                // A response or something else: this server asks the agent nothing, so there is nothing to match.
                CompanionLog.Refused(log, BridgeRefusal.Malformed);
                return (null, null);
            }
            JsonElement? id = root.TryGetProperty("id", out var i) && i.ValueKind is JsonValueKind.Number or JsonValueKind.String ? i.Clone() : null;
            if (id is null)
                return (null, null); // a notification (notifications/initialized, cancelled): nothing to answer
            root.TryGetProperty("params", out var p);

            switch (m.GetString())
            {
                case "initialize":
                    return (Result(id, w => Initialize(w, p)), null);
                case "ping":
                    return (Result(id, _ => { }), null);
                case "tools/list":
                    return (Result(id, ToolsList), null);
                case "tools/call":
                    return await CallAsync(id.Value, p, cancel).ConfigureAwait(false);
                default:
                    CompanionLog.Refused(log, BridgeRefusal.UnknownMethod);
                    return (Error(id, -32601, "Method not found"), null);
            }
        }
    }

    async Task<(byte[]? Answer, BridgeEnd? End)> CallAsync(JsonElement id, JsonElement p, CancellationToken cancel)
    {
        Interlocked.Increment(ref _calls);
        if (Running() is not { } turn)
        {
            CompanionLog.Refused(log, BridgeRefusal.BetweenTurns);
            return (Error(id, -32600, "No turn is running."), null);
        }

        // D46: nothing is answered until this process's offered tools have been checked.
        var waited = !gate.Verdict.IsCompleted;
        var held = Stopwatch.StartNew();
        ToolCheck verdict;
        try
        {
            using var hold = CancellationTokenSource.CreateLinkedTokenSource(cancel, turn.Clock.Expired);
            verdict = await gate.Verdict.WaitAsync(hold.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested && turn.Clock.Expired.IsCancellationRequested)
        {
            CompanionLog.CallHeld(log, held.ElapsedMilliseconds, ToolCheck.Failed);
            return (null, BridgeEnd.HoldTimedOut);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancel.IsCancellationRequested)
        {
            // A check that faulted or was cancelled is not a pass: the tree ends as on a failed check.
            verdict = ToolCheck.Failed;
        }
        if (waited)
            CompanionLog.CallHeld(log, held.ElapsedMilliseconds, verdict);
        if (verdict != ToolCheck.Passed)
            return (null, BridgeEnd.CheckFailed);
        if (Running() is null)
        {
            CompanionLog.Refused(log, BridgeRefusal.BetweenTurns);
            return (Error(id, -32600, "No turn is running."), null);
        }

        var name = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        if (!ToolCatalog.TryFind(name, out var tool))
        {
            CompanionLog.Refused(log, BridgeRefusal.UnknownTool);
            return (Result(id, w => Content(w, new ToolResult(true, "No such tool."))), null);
        }
        JsonElement? args = p.TryGetProperty("arguments", out var a) ? a : null;
        var result = await tools.CallAsync(tool, args, turn, cancel).ConfigureAwait(false);
        if (!result.IsError && !ToolCatalog.Proposes(tool))
            Interlocked.Increment(ref _reads);
        return (Result(id, w => Content(w, result)), null);
    }

    void Initialize(Utf8JsonWriter w, JsonElement p)
    {
        var asked = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("protocolVersion", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        w.WriteString("protocolVersion", Array.IndexOf(Revisions, asked) >= 0 ? asked : Revisions[0]);
        w.WriteStartObject("capabilities");
        w.WriteStartObject("tools");
        w.WriteBoolean("listChanged", false);
        w.WriteEndObject();
        w.WriteEndObject();
        w.WriteStartObject("serverInfo");
        w.WriteString("name", ToolCatalog.ServerName);
        w.WriteString("version", _options.ServerVersion);
        w.WriteEndObject();
    }

    void ToolsList(Utf8JsonWriter w)
    {
        w.WriteStartArray("tools");
        foreach (var t in tools.List)
        {
            w.WriteStartObject();
            w.WriteString("name", t.Name);
            w.WriteString("description", t.Description);
            w.WritePropertyName("inputSchema");
            w.WriteRawValue(t.InputSchema);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    static void Content(Utf8JsonWriter w, ToolResult result)
    {
        w.WriteStartArray("content");
        w.WriteStartObject();
        w.WriteString("type", "text");
        w.WriteString("text", result.Text);
        w.WriteEndObject();
        w.WriteEndArray();
        w.WriteBoolean("isError", result.IsError);
    }

    static byte[] Result(JsonElement? id, Action<Utf8JsonWriter> fill) => Message(id, w =>
    {
        w.WriteStartObject("result");
        fill(w);
        w.WriteEndObject();
    });

    static byte[] Error(JsonElement? id, int code, string text) => Message(id, w =>
    {
        w.WriteStartObject("error");
        w.WriteNumber("code", code);
        w.WriteString("message", text);
        w.WriteEndObject();
    });

    static byte[] Message(JsonElement? id, Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("jsonrpc", "2.0");
            w.WritePropertyName("id");
            if (id is { } given) given.WriteTo(w);
            else w.WriteNullValue();
            body(w);
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }
}
