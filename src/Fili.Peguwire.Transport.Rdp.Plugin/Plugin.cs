using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Fili.Peguwire.Transport.Rdp.Plugin;

// The client side of a dynamic virtual channel (tsvirtualchannels.h, Windows SDK 10.0.26100).

[GeneratedComInterface, Guid("A1230201-1439-4e62-a414-190d0ac3d40e")]
internal partial interface IWTSPlugin
{
    void Initialize(IWTSVirtualChannelManager channelManager);

    void Connected();

    void Disconnected(uint code);

    void Terminated();
}

[GeneratedComInterface, Guid("A1230205-d6a7-11d8-b9fd-000bdbd1f198")]
internal unsafe partial interface IWTSVirtualChannelManager
{
    void CreateListener(byte* name, uint flags, IWTSListenerCallback callback, out IWTSListener listener);
}

[GeneratedComInterface, Guid("A1230206-9a39-4d58-8674-cdb4dff4e73b")]
internal partial interface IWTSListener
{
    void GetConfiguration(out nint propertyBag);
}

[GeneratedComInterface, Guid("A1230203-d6a7-11d8-b9fd-000bdbd1f198")]
internal partial interface IWTSListenerCallback
{
    void OnNewChannelConnection(IWTSVirtualChannel channel, nint data, out int accept, out IWTSVirtualChannelCallback? callback);
}

[GeneratedComInterface, Guid("A1230204-d6a7-11d8-b9fd-000bdbd1f198")]
internal unsafe partial interface IWTSVirtualChannelCallback
{
    void OnDataReceived(uint size, byte* buffer);

    void OnClose();
}

[GeneratedComInterface, Guid("A1230207-d6a7-11d8-b9fd-000bdbd1f198")]
internal unsafe partial interface IWTSVirtualChannel
{
    void Write(uint size, byte* buffer, nint reserved);

    void Close();
}

/// <summary>
/// What the plug-in logs, only when <c>PEGUWIRE_RDP_LOG</c> names a file (a live test): events and
/// counts, never a byte.
/// </summary>
internal static class Log
{
    static readonly string? File = Environment.GetEnvironmentVariable("PEGUWIRE_RDP_LOG");
    static readonly Lock Gate = new();

    public static Action<string>? Writer => File is null ? null : Write;

    public static void Write(string line)
    {
        if (File is null)
            return;
        try
        {
            lock (Gate)
                System.IO.File.AppendAllText(File, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>The plug-in mstsc holds for one connection: it listens for the session's channel.</summary>
[GeneratedComClass]
internal sealed partial class Plugin : IWTSPlugin
{
    readonly Listener _callback = new();
    IWTSListener? _listener;

    public unsafe void Initialize(IWTSVirtualChannelManager channelManager)
    {
        var name = new byte[RdpWire.ChannelName.Length + 1];
        System.Text.Encoding.ASCII.GetBytes(RdpWire.ChannelName, name);
        fixed (byte* p = name)
            channelManager.CreateListener(p, 0, _callback, out _listener);
        Log.Write("listening for the session's channel");
    }

    public void Connected() => Log.Write("connected");

    public void Disconnected(uint code) => Log.Write($"disconnected ({code})");

    public void Terminated() => Log.Write("terminated");
}

[GeneratedComClass]
internal sealed partial class Listener : IWTSListenerCallback
{
    public void OnNewChannelConnection(IWTSVirtualChannel channel, nint data, out int accept, out IWTSVirtualChannelCallback? callback)
    {
        accept = 1;
        callback = new ChannelCallback(channel);
    }
}

/// <summary>One channel from the session, handed to <see cref="RdpPipeBridge"/>.</summary>
[GeneratedComClass]
internal sealed partial class ChannelCallback : IWTSVirtualChannelCallback
{
    readonly RdpPipeBridge _bridge;

    public ChannelCallback(IWTSVirtualChannel channel)
    {
        _bridge = new RdpPipeBridge(message => Send(channel, message), () => Close(channel), Log.Writer);
    }

    static unsafe void Send(IWTSVirtualChannel channel, ReadOnlyMemory<byte> message)
    {
        fixed (byte* p = message.Span)
            channel.Write((uint)message.Length, p, 0);
    }

    static void Close(IWTSVirtualChannel channel)
    {
        try
        {
            channel.Close();
        }
        catch (COMException)
        {
            // Closed already, from the session's side.
        }
    }

    public unsafe void OnDataReceived(uint size, byte* buffer) => _bridge.Received(new ReadOnlySpan<byte>(buffer, (int)size));

    public void OnClose() => _bridge.Closed();
}

/// <summary>The DLL's exports.</summary>
internal static unsafe class Exports
{
    static readonly StrategyBasedComWrappers Wrappers = new();

    /// <summary>mstsc, with the add-in's <c>Name</c> set to this DLL's path, asks for the plug-in here.</summary>
    [UnmanagedCallersOnly(EntryPoint = "VirtualChannelGetInstance")]
    static int VirtualChannelGetInstance(Guid* iid, uint* count, void** objects)
    {
        try
        {
            var plugin = typeof(IWTSPlugin).GUID;
            if (*iid != plugin)
                return unchecked((int)0x80004002); // E_NOINTERFACE
            *count = 1;
            if (objects is null)
                return 0;
            var unknown = Wrappers.GetOrCreateComInterfaceForObject(new Plugin(), CreateComInterfaceFlags.None);
            try
            {
                return Marshal.QueryInterface(unknown, in plugin, out *(nint*)objects);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }
        catch (Exception e)
        {
            Log.Write("VirtualChannelGetInstance failed: " + e.GetType().Name);
            return e.HResult;
        }
    }

    // A NativeAOT library cannot be unloaded.
    [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
    static int DllCanUnloadNow() => 1; // S_FALSE
}
