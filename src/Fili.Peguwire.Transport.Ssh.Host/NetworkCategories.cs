using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>How Windows counts a network, which decides what its firewall lets in from there.</summary>
public enum NetworkCategory
{
    Public = 0,
    Private = 1,
    Domain = 2,
}

/// <summary>
/// The category Windows gives the network each adapter is on (Network List Manager, readable without
/// elevation). OpenSSH's firewall rule lets connections in from Private networks only by default, so
/// an address on a Public one is a likely reason a device never reaches sshd.
/// </summary>
[SupportedOSPlatform("windows")]
public static class NetworkCategories
{
    /// <summary>Each connected adapter's category, by its id as <c>NetworkInterface.Id</c> gives it (<c>{GUID}</c>); empty when Windows will not say.</summary>
    public static IReadOnlyDictionary<string, NetworkCategory> ByAdapter()
    {
        var result = new Dictionary<string, NetworkCategory>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var connections = ((INetworkListManager)new NetworkListManagerClass()).GetNetworkConnections();
            while (connections.Next(1, out var connection, out var fetched) == 0 && fetched == 1)
            {
                var category = connection.GetNetwork().GetCategory();
                if (Enum.IsDefined(typeof(NetworkCategory), category))
                    result["{" + connection.GetAdapterId().ToString().ToUpperInvariant() + "}"] = (NetworkCategory)category;
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or NotSupportedException)
        {
            // No list (a service stopped, built-in COM off): nothing is known, nothing is warned.
        }

        return result;
    }

    [ComImport, Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    class NetworkListManagerClass;

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface INetworkListManager
    {
        [DispId(1)] object GetNetworks(int flags);
        [DispId(2)] object GetNetwork(Guid id);
        [DispId(3)] IEnumNetworkConnections GetNetworkConnections();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IEnumNetworkConnections
    {
        [DispId(-4)] object NewEnum { get; }
        [PreserveSig] int Next(int count, out INetworkConnection connection, out int fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface INetworkConnection
    {
        [DispId(1)] INetwork GetNetwork();
        [DispId(2)] bool IsConnectedToInternet { get; }
        [DispId(3)] bool IsConnected { get; }
        [DispId(4)] int GetConnectivity();
        [DispId(5)] Guid GetConnectionId();
        [DispId(6)] Guid GetAdapterId();
        [DispId(7)] int GetDomainType();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface INetwork
    {
        [DispId(1)] string GetName();
        [DispId(2)] void SetName(string name);
        [DispId(3)] string GetDescription();
        [DispId(4)] void SetDescription(string description);
        [DispId(5)] Guid GetNetworkId();
        [DispId(6)] int GetDomainType();
        [DispId(7)] object GetNetworkConnections();
        [DispId(8)] void GetTimeCreatedAndConnected(out uint lowCreated, out uint highCreated, out uint lowConnected, out uint highConnected);
        [DispId(9)] bool IsConnectedToInternet { get; }
        [DispId(10)] bool IsConnected { get; }
        [DispId(11)] int GetConnectivity();
        [DispId(12)] int GetCategory();
        [DispId(13)] void SetCategory(int category);
    }
}
