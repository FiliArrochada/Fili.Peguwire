using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using HerdrNet;
using HerdrNet.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A core on the far end of an in-memory pipe, for code that takes a real <see cref="HerdrConnection"/>. It
/// answers hello on a plain line, then requests in frames (<c>[channel u32 LE][kind u8][len u32 LE][payload]</c>,
/// JSON-RPC as data on channel 0): <c>doc.get</c>/<c>doc.set</c> with versions as the core keeps them (0 for
/// never written, a stale write refused), and <c>terminal.attach</c> on channel <see cref="StreamChannel"/>.
/// Every other frame the client sends is kept, in order, for the test to read; the test sends its own.
/// </summary>
sealed class ScriptedCore : IAsyncDisposable
{
    public const uint StreamChannel = 5;
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Frame kinds of protocol generation 1.</summary>
    public enum Kind : byte { Data = 0, Credit = 1, Close = 2, Resize = 3, Focus = 4, Facts = 5, AutomaticInput = 6 }

    readonly Pipe _toCore = new();
    readonly Pipe _toClient = new();
    readonly SemaphoreSlim _writing = new(1, 1);
    readonly Dictionary<string, (string Json, ulong Version)> _documents = new(StringComparer.Ordinal);
    readonly Channel<(uint Channel, Kind Kind, byte[] Payload)> _frames = Channel.CreateUnbounded<(uint, Kind, byte[])>();
    readonly Task _serving;

    public ScriptedCore() => _serving = Task.Run(ServeAsync);

    /// <summary>Every call the client made, by method name, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>When set, every <c>doc.get</c> answers this error kind instead.</summary>
    public string? FailGets { get; set; }

    /// <summary>
    /// Answers for methods it does not serve itself, and for <c>terminal.attach</c> in place of its own, by method
    /// name: from the call's parameters, a result's JSON or an error. Each call's parameters are kept in <see cref="Requests"/>.
    /// </summary>
    public Dictionary<string, Func<JsonElement, Scripted>> Answers { get; } = new(StringComparer.Ordinal);

    /// <summary>Every call answered from <see cref="Answers"/>: its method and its parameters' JSON, in order.</summary>
    public List<(string Method, string Params)> Requests { get; } = [];

    /// <summary>A scripted answer: a result's JSON, or an error's kind and hint.</summary>
    public sealed record Scripted(string? Result, string? Error = null, string Hint = "")
    {
        public static Scripted Fails(string kind, string hint = "") => new(null, kind, hint);
    }

    /// <summary>A terminal as the core sends one, at <paramref name="address"/>.</summary>
    public static string TerminalJson(string address, string state = "live") =>
        $$"""{"address":"{{address}}","labels":{},"argv":["sh"],"cwd":"/","state":"{{state}}","created_ms":1,"screen":"exact","cols":80,"rows":24,"turn":0,"title":"","reported":false,"keep":false}""";

    public void Put(string name, string json)
    {
        lock (_documents)
            _documents[name] = (json, _documents.GetValueOrDefault(name).Version + 1);
    }

    public (string Json, ulong Version)? Document(string name)
    {
        lock (_documents)
            return _documents.TryGetValue(name, out var d) ? d : null;
    }

    /// <summary>The client's end, once: the core serves one connection.</summary>
    public IHerdrTransport Transport => new StreamTransport(new Duplex(_toClient.Reader.AsStream(), _toCore.Writer.AsStream()), "scripted core");

    public Task<HerdrConnection> ConnectAsync() => HerdrConnection.ConnectAsync(Transport, cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>The next frame the client sent that is no request, of <paramref name="kind"/>; others before it are passed over.</summary>
    public async Task<byte[]> NextAsync(Kind kind)
    {
        using var limit = new CancellationTokenSource(Timeout);
        while (true)
        {
            var frame = await _frames.Reader.ReadAsync(limit.Token);
            if (frame.Kind == kind)
                return frame.Payload;
        }
    }

    /// <summary>The next frame the client sent that is no request, if one comes within <paramref name="wait"/>.</summary>
    public async Task<(uint Channel, Kind Kind, byte[] Payload)?> NextOrNoneAsync(TimeSpan wait)
    {
        // Waits without reading: a read given up on would still take the next frame.
        using var limit = new CancellationTokenSource(wait);
        try
        {
            await _frames.Reader.WaitToReadAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        return _frames.Reader.TryRead(out var frame) ? frame : null;
    }

    public Task SendAsync(uint channel, Kind kind, byte[] payload) => WriteAsync(Frame(channel, kind, payload));

    /// <summary>
    /// The channel every <c>events.subscribe</c> is answered on: each subscriber gets the same events, as a core
    /// sends them (one JSON-RPC <c>event</c> notification a line).
    /// </summary>
    public const uint EventChannel = 3;

    long _seq;

    /// <summary>Sends an event to the subscribers: <paramref name="data"/> is its JSON, <paramref name="terminal"/> the terminal it is about.</summary>
    public Task SendEventAsync(string type, string data, string? terminal = null)
    {
        var seq = Interlocked.Increment(ref _seq);
        var about = terminal is null ? "" : $",\"terminal\":\"{terminal}\"";
        var line = $$$"""{"jsonrpc":"2.0","method":"event","params":{"seq":{{{seq}}},"type":"{{{type}}}"{{{about}}},"data":{{{data}}}}}""" + "\n";
        return SendAsync(EventChannel, Kind.Data, Encoding.UTF8.GetBytes(line));
    }

    /// <summary>Writes a document as another writer would, then says so to the subscribers, as a core does.</summary>
    public Task PutAndAnnounceAsync(string name, string json)
    {
        Put(name, json);
        return SendEventAsync("doc", $$"""{"name":"{{name}}","version":{{Document(name)!.Value.Version}}}""");
    }

    async Task WriteAsync(byte[] bytes)
    {
        await _writing.WaitAsync();
        try
        {
            await _toClient.Writer.WriteAsync(bytes);
        }
        finally
        {
            _writing.Release();
        }
    }

    async Task ServeAsync()
    {
        var reader = _toCore.Reader;
        var plain = true;
        while (true)
        {
            var read = await reader.ReadAsync();
            var buffer = read.Buffer;
            while (true)
            {
                byte[]? request;
                if (plain)
                {
                    if (!TryLine(ref buffer, out request))
                        break;
                }
                else
                {
                    if (!TryFrame(ref buffer, out var channel, out var kind, out var payload))
                        break;
                    if (channel != 0 || kind != Kind.Data)
                    {
                        _frames.Writer.TryWrite((channel, kind, payload));
                        continue;
                    }
                    request = payload;
                }

                using var parsed = JsonDocument.Parse(request);
                if (Answer(parsed.RootElement) is not { } answer)
                    continue;
                var bytes = Encoding.UTF8.GetBytes(answer);
                await WriteAsync(plain ? bytes.Append((byte)'\n').ToArray() : Frame(0, Kind.Data, bytes));
                plain = false; // hello answered framed: everything after it is frames
            }

            reader.AdvanceTo(buffer.Start, buffer.End);
            if (read.IsCompleted)
                return;
        }
    }

    string? Answer(JsonElement request)
    {
        if (!request.TryGetProperty("id", out var idElement))
            return null;
        var id = idElement.GetInt64();
        var method = request.GetProperty("method").GetString()!;
        lock (Calls)
            Calls.Add(method);
        var parameters = request.TryGetProperty("params", out var p) ? p : default;
        lock (_documents)
            return Answer(id, method, parameters);
    }

    string Answer(long id, string method, JsonElement parameters)
    {
        switch (method)
        {
            case "hello":
                return Result(id, """{"generation":1,"version":"0.1.22","core":{"id":"c0ffee","name":"scripted"},"framed":true,"methods":["hello","doc.get","doc.set","terminal.attach","events.subscribe"],"features":["automatic_input","resize_notifications"]}""");
            case "doc.get" when FailGets is { } kind:
                return Error(id, kind);
            case "doc.get":
            {
                var name = parameters.GetProperty("name").GetString()!;
                var (json, version) = _documents.TryGetValue(name, out var d) ? d : ("null", 0UL);
                return Result(id, $$"""{"value":{{json}},"version":{{version}}}""");
            }
            case "doc.set":
            {
                var name = parameters.GetProperty("name").GetString()!;
                var current = _documents.GetValueOrDefault(name).Version;
                if (parameters.GetProperty("version").GetUInt64() != current)
                    return Error(id, "conflict");
                _documents[name] = (parameters.GetProperty("value").GetRawText(), current + 1);
                return Result(id, $$"""{"version":{{current + 1}}}""");
            }
            case "events.subscribe" when !Answers.ContainsKey(method):
                return Result(id, $$"""{"seq":{{Interlocked.Read(ref _seq)}},"terminals":[],"channel":{{EventChannel}}}""");
            case "terminal.attach" when !Answers.ContainsKey(method):
            {
                var terminal = TerminalJson(parameters.GetProperty("terminal").GetString()!);
                return Result(id, $$"""{"channel":{{StreamChannel}},"terminal":{{terminal}},"resize_notifications":true,"automatic_input":true}""");
            }
            case var _ when Answers.TryGetValue(method, out var answer):
            {
                lock (Requests)
                    Requests.Add((method, parameters.ValueKind == JsonValueKind.Undefined ? "" : parameters.GetRawText()));
                var scripted = answer(parameters);
                return scripted.Error is { } kind ? Error(id, kind, scripted.Hint) : Result(id, scripted.Result!);
            }
            default:
                return Error(id, "method_not_found");
        }
    }

    static string Result(long id, string result) => $$"""{"jsonrpc":"2.0","id":{{id}},"result":{{result}}}""";

    static string Error(long id, string kind, string hint = "") =>
        $$$$"""{"jsonrpc":"2.0","id":{{{{id}}}},"error":{"code":-32000,"message":"{{{{kind}}}}","data":{"kind":"{{{{kind}}}}","hint":"{{{{hint}}}}"}}}""";

    static byte[] Frame(uint channel, Kind kind, byte[] payload)
    {
        var frame = new byte[9 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, channel);
        frame[4] = (byte)kind;
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(5), (uint)payload.Length);
        payload.CopyTo(frame.AsSpan(9));
        return frame;
    }

    static bool TryLine(ref ReadOnlySequence<byte> buffer, out byte[]? line)
    {
        line = null;
        if (buffer.PositionOf((byte)'\n') is not { } end)
            return false;
        line = buffer.Slice(0, end).ToArray();
        buffer = buffer.Slice(buffer.GetPosition(1, end));
        return true;
    }

    static bool TryFrame(ref ReadOnlySequence<byte> buffer, out uint channel, out Kind kind, out byte[] payload)
    {
        (channel, kind, payload) = (0, Kind.Data, []);
        if (buffer.Length < 9)
            return false;
        Span<byte> header = stackalloc byte[9];
        buffer.Slice(0, 9).CopyTo(header);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(header[5..]);
        if (buffer.Length < 9 + length)
            return false;
        (channel, kind) = (BinaryPrimitives.ReadUInt32LittleEndian(header), (Kind)header[4]);
        payload = buffer.Slice(9, length).ToArray();
        buffer = buffer.Slice(9 + length);
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        await _toClient.Writer.CompleteAsync();
        await _toCore.Writer.CompleteAsync();
        await _serving.WaitAsync(Timeout);
    }

    sealed class Duplex(Stream read, Stream write) : Stream
    {
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => read.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => read.ReadAsync(buffer, cancellationToken);
        public override void Write(byte[] buffer, int offset, int count) => write.Write(buffer, offset, count);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => write.WriteAsync(buffer, cancellationToken);
        public override void Flush() => write.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => write.FlushAsync(cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                read.Dispose();
                write.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
