using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fili.Peguwire.Companion.Bridge;

namespace Fili.Peguwire.Command.Mcp;

/// <summary>
/// <c>peguwire mcp --pipe &lt;name&gt;</c> (ADR-0029): the stdio MCP server an agent starts, which holds no
/// tool of its own and forwards every line to the app over the bridge, and every answer back.
/// <list type="number">
/// <item>The key comes from <see cref="BridgeKey.Variable"/> in its environment; without it, it exits.</item>
/// <item>It connects to the pipe (the socket on Linux) and checks that the server is the app's process
/// before it sends anything, so a squatter gets no secret.</item>
/// <item>It sends the secret, and stops unless the app accepts it.</item>
/// <item>Then each line from the agent is a message to the app, each message from the app a line back,
/// up to <see cref="BridgeWire.MaxMessage"/>. It ends when the agent closes its input (0) or the app's
/// side goes (1).</item>
/// </list>
/// What it says on stderr is fixed words, never a message's content.
/// </summary>
internal static class McpPipe
{
    internal const int Done = 0;
    internal const int Failed = 1;
    internal const int Usage = 2;

    /// <summary>A connection to the app's end, and the process id serving it (null when it cannot be told).</summary>
    internal delegate Task<(Stream Stream, int? ServerProcessId)> Connector(string name, CancellationToken cancel);

    static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(3);

    /// <summary>How long the helper waits for the app to accept its secret.</summary>
    internal static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(3);

    internal static int Run(string[] args)
    {
        if (args is not ["mcp", "--pipe", { Length: > 0 } name])
        {
            Console.Error.WriteLine("peguwire mcp --pipe <name>: started by Peguwire for its companion, not by hand.");
            return Usage;
        }
        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();
        return RunAsync(name, Environment.GetEnvironmentVariable(BridgeKey.Variable), stdin, stdout, Connect, Console.Error, CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    internal static async Task<int> RunAsync(string name, string? keyValue, Stream input, Stream output, Connector connect, TextWriter say, CancellationToken cancel)
    {
        if (BridgeKey.Parse(keyValue) is not { } key)
        {
            say.WriteLine("peguwire mcp: no bridge key.");
            return Usage;
        }

        Stream pipe;
        int? server;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(ConnectLimit);
            (pipe, server) = await connect(name, limit.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or SocketException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            say.WriteLine("peguwire mcp: Peguwire's bridge is not there.");
            return Failed;
        }

        await using (pipe.ConfigureAwait(false))
        {
            if (server != key.AppProcessId)
            {
                say.WriteLine("peguwire mcp: the bridge is not served by Peguwire.");
                return Failed;
            }
            try
            {
                // The app answers at once; an end that keeps silent must not hold the agent's tool start open.
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                limit.CancelAfter(AnswerLimit);
                await BridgeWire.WriteAsync(pipe, key.Secret, limit.Token).ConfigureAwait(false);
                if (await BridgeWire.ReadAsync(pipe, limit.Token).ConfigureAwait(false) is not [BridgeWire.Accepted])
                {
                    say.WriteLine("peguwire mcp: Peguwire refused the bridge.");
                    return Failed;
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException
                || (e is OperationCanceledException && !cancel.IsCancellationRequested))
            {
                say.WriteLine("peguwire mcp: Peguwire refused the bridge.");
                return Failed;
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            var up = Task.Run(() => UpAsync(input, pipe, stop.Token), CancellationToken.None);
            var down = Task.Run(() => DownAsync(pipe, output, stop.Token), CancellationToken.None);
            var first = await Task.WhenAny(up, down).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
            var code = await first.ConfigureAwait(false);
            if (code != Done)
                say.WriteLine("peguwire mcp: the bridge ended.");
            return code;
        }
    }

    /// <summary>The agent's lines to the app. Its input closing ends the helper normally.</summary>
    static async Task<int> UpAsync(Stream input, Stream pipe, CancellationToken cancel)
    {
        var lines = new LineReader(input, BridgeWire.MaxMessage);
        try
        {
            while (await lines.NextAsync(cancel).ConfigureAwait(false) is { } line)
                if (line.Length > 0)
                    await BridgeWire.WriteAsync(pipe, line, cancel).ConfigureAwait(false);
            return Done;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or OperationCanceledException or ObjectDisposedException)
        {
            return Failed;
        }
    }

    /// <summary>The app's answers to the agent, one line each.</summary>
    static async Task<int> DownAsync(Stream pipe, Stream output, CancellationToken cancel)
    {
        try
        {
            while (await BridgeWire.ReadAsync(pipe, cancel).ConfigureAwait(false) is { } message)
            {
                await output.WriteAsync(message, cancel).ConfigureAwait(false);
                output.WriteByte((byte)'\n');
                await output.FlushAsync(cancel).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or OperationCanceledException or ObjectDisposedException)
        {
        }
        return Failed; // the app's side went first
    }

    internal static async Task<(Stream Stream, int? ServerProcessId)> Connect(string name, CancellationToken cancel)
    {
        if (OperatingSystem.IsWindows())
        {
            var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync(cancel).ConfigureAwait(false);
                return (pipe, ServerOf(pipe));
            }
            catch
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(name), cancel).ConfigureAwait(false);
            return (new NetworkStream(socket, ownsSocket: true), PeerOf(socket));
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    [SupportedOSPlatform("windows")]
    internal static int? ServerOf(NamedPipeClientStream pipe) =>
        GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var id) ? (int)id : null;

    /// <summary>The peer's process id from <c>SO_PEERCRED</c> (struct ucred: pid, uid, gid).</summary>
    internal static int? PeerOf(Socket socket)
    {
        const int SolSocket = 1, SoPeerCred = 17;
        Span<byte> cred = stackalloc byte[12];
        return socket.GetRawSocketOption(SolSocket, SoPeerCred, cred) == 12 ? BitConverter.ToInt32(cred) : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetNamedPipeServerProcessId(nint pipe, out uint serverProcessId);

    /// <summary>Lines of at most <c>max</c> bytes, without their end; a longer line is an error, not a cut.</summary>
    internal sealed class LineReader(Stream input, int max)
    {
        readonly byte[] _buffer = new byte[max + 2];
        int _start, _end;

        public async ValueTask<byte[]?> NextAsync(CancellationToken cancel)
        {
            while (true)
            {
                var nl = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
                if (nl >= 0)
                {
                    var stop = nl > _start && _buffer[nl - 1] == '\r' ? nl - 1 : nl;
                    if (stop - _start > max)
                        throw new InvalidDataException("A line from the agent is too long.");
                    var line = _buffer[_start..stop];
                    _start = nl + 1;
                    return line;
                }
                if (_start > 0)
                {
                    Buffer.BlockCopy(_buffer, _start, _buffer, 0, _end - _start);
                    _end -= _start;
                    _start = 0;
                }
                if (_end == _buffer.Length)
                    throw new InvalidDataException("A line from the agent is too long.");
                var n = await input.ReadAsync(_buffer.AsMemory(_end), cancel).ConfigureAwait(false);
                if (n == 0)
                    return _end > _start ? Last() : null;
                _end += n;
            }
        }

        byte[] Last()
        {
            var line = _buffer[_start.._end];
            _start = _end;
            return line.Length > max ? throw new InvalidDataException("A line from the agent is too long.") : line;
        }
    }
}
