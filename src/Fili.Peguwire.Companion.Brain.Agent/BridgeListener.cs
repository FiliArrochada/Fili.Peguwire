using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Fili.Peguwire.Companion.Bridge;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// The app's end of one agent process's bridge (ADR-0029, 05 § The pipe): made new for each agent process,
/// with a random name and its own <see cref="BridgeKey"/>, and it takes <b>one</b> connection, ever.
/// <list type="bullet">
/// <item>Windows: a named pipe, first instance only (so a squatter's earlier pipe makes this fail, and
/// the helper's identity check refuses the squatter), one instance, the current user allowed and network
/// logons denied, remote clients rejected.</item>
/// <item>Linux: a Unix socket in a user-only folder (<c>$XDG_RUNTIME_DIR</c>, else the user's cache, never
/// the shared temporary folder), the folder this user's and 0700, the socket 0600, removed once its
/// connection is taken. A socket's path holds at most 108 bytes: under a very long home folder
/// <see cref="Open"/> fails, closed, and the turn fails with it.</item>
/// </list>
/// </summary>
public sealed class BridgeListener : IAsyncDisposable
{
    /// <summary>The folder under the runtime folder that holds the sockets, and the per-process MCP files (1c).</summary>
    public const string FolderName = "peguwire-companion";

    readonly NamedPipeServerStream? _pipe;

    /// <summary>The Windows pipe, for tests that read its access list.</summary>
    internal NamedPipeServerStream? Pipe => _pipe;
    readonly Socket? _socket;
    Stream? _connection;
    int _taken;

    /// <summary>What <c>peguwire mcp --pipe</c> is given: the pipe's name, or the socket's path.</summary>
    public string Name { get; }

    /// <summary>The app's process id and the secret, for the helper's environment only.</summary>
    public BridgeKey Key { get; }

    BridgeListener(string name, BridgeKey key, NamedPipeServerStream? pipe, Socket? socket)
    {
        Name = name;
        Key = key;
        _pipe = pipe;
        _socket = socket;
    }

    /// <summary>A new listener for one agent process. <paramref name="folder"/> replaces the runtime folder (tests).</summary>
    public static BridgeListener Open(string? folder = null) =>
        Open(folder, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));

    /// <summary>A listener with a chosen name: tests only, to put a squatter there first.</summary>
    internal static BridgeListener Open(string? folder, string random)
    {
        var key = BridgeKey.New(Environment.ProcessId);
        if (OperatingSystem.IsWindows())
        {
            var name = $"peguwire-companion-{random}";
            return new BridgeListener(name, key, WindowsPipe(name), null);
        }
        var dir = UserOnlyFolder(folder ?? RuntimeFolder());
        var path = Path.Combine(dir, $"{random}.sock");
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(path));
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            socket.Listen(1);
        }
        catch
        {
            socket.Dispose();
            File.Delete(path);
            throw;
        }
        return new BridgeListener(path, key, null, socket);
    }

    [SupportedOSPlatform("windows")]
    static NamedPipeServerStream WindowsPipe(string name)
    {
        var me = WindowsIdentity.GetCurrent().User!;
        var security = new PipeSecurity();
        security.SetOwner(me);
        security.AddAccessRule(new PipeAccessRule(me, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

        // Made here rather than through NamedPipeServerStreamAcl, which never sets PIPE_REJECT_REMOTE_CLIENTS.
        // First instance only: fails if any pipe of this name exists. One instance: a second client finds it busy.
        const uint PipeAccessDuplex = 0x3, FirstPipeInstance = 0x00080000, Overlapped = 0x40000000;
        const uint RejectRemoteClients = 0x8; // with PIPE_TYPE_BYTE, PIPE_READMODE_BYTE, PIPE_WAIT (all 0)
        var descriptor = security.GetSecurityDescriptorBinaryForm();
        var block = Marshal.AllocHGlobal(descriptor.Length);
        try
        {
            Marshal.Copy(descriptor, 0, block, descriptor.Length);
            var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = block };
            var handle = CreateNamedPipeW($@"\\.\pipe\{name}", PipeAccessDuplex | FirstPipeInstance | Overlapped,
                RejectRemoteClients, 1, 0, 0, 0, ref attributes);
            if (handle.IsInvalid)
            {
                var error = Marshal.GetLastPInvokeError();
                handle.Dispose();
                throw new IOException("The companion's bridge pipe could not be made.", error);
            }
            return new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, handle);
        }
        finally
        {
            Marshal.FreeHGlobal(block);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SecurityAttributes
    {
        public int Length;
        public nint Descriptor;
        public int Inherit;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafePipeHandle CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maxInstances,
        uint outBuffer, uint inBuffer, uint defaultTimeout, ref SecurityAttributes attributes);

    /// <summary>The user-only runtime folder: <c>$XDG_RUNTIME_DIR</c>, else the user's cache; never the shared temporary folder.</summary>
    public static string RuntimeFolder() =>
        Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } run && Path.IsPathRooted(run)
            ? run
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");

    /// <summary>
    /// The bridge's folder under <paramref name="parent"/>, owned by this user and made, or made again, 0700.
    /// .NET reads no owner on Unix, so ownership is proven by the kernel's own rule: only a folder's owner
    /// may change its mode, and the mode is set every time. (Root may change any mode; Peguwire does not
    /// run as root.) Another user's folder therefore fails here, closed; making one takes root, so no test
    /// does.
    /// </summary>
    [UnsupportedOSPlatform("windows")]
    static string UserOnlyFolder(string parent)
    {
        const UnixFileMode userOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        var dir = Path.Combine(parent, FolderName);
        var info = Directory.CreateDirectory(dir, userOnly);
        if (info.LinkTarget is not null)
            throw new IOException("The companion's bridge folder is a link.");
        try
        {
            File.SetUnixFileMode(dir, userOnly);
        }
        catch (UnauthorizedAccessException)
        {
            throw new IOException("The companion's bridge folder is not this user's.");
        }
        if (new DirectoryInfo(dir).UnixFileMode != userOnly)
            throw new IOException("The companion's bridge folder is not user-only.");
        return dir;
    }

    /// <summary>Waits for the one connection; a second call, or a second client, gets nothing.</summary>
    public async Task<Stream> AcceptAsync(CancellationToken cancel)
    {
        if (Interlocked.Exchange(ref _taken, 1) != 0)
            throw new InvalidOperationException("This bridge has taken its connection.");
        if (_pipe is not null)
        {
            await _pipe.WaitForConnectionAsync(cancel).ConfigureAwait(false);
            return _connection = _pipe;
        }
        var client = await _socket!.AcceptAsync(cancel).ConfigureAwait(false);
        // No second connection: the listening socket and its file go now.
        _socket.Dispose();
        File.Delete(Name);
        return _connection = new NetworkStream(client, ownsSocket: true);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null && _connection != _pipe)
            await _connection.DisposeAsync().ConfigureAwait(false);
        if (_pipe is not null)
            await _pipe.DisposeAsync().ConfigureAwait(false);
        if (_socket is not null)
        {
            _socket.Dispose();
            File.Delete(Name);
        }
    }
}
