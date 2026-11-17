using Renci.SshNet;

namespace Fili.Peguwire.Transport.Ssh;

/// <summary>Reads an SSH server's own key without logging in, the way a phone will first see it.</summary>
public static class ServerKey
{
    /// <summary>
    /// The server's key of <paramref name="algorithm"/> as in <c>known_hosts</c> (<c>ssh-ed25519 AAAA…</c>).
    /// The connection stops right after the server shows its key: nothing is sent to log in.
    /// </summary>
    public static string Read(string host, int port, string algorithm = "ssh-ed25519")
    {
        var info = new ConnectionInfo(host, port, "peguwire-probe", new NoneAuthenticationMethod("peguwire-probe")) { Timeout = TimeSpan.FromSeconds(10) };
        foreach (var other in info.HostKeyAlgorithms.Keys.Where(k => k != algorithm).ToList())
            info.HostKeyAlgorithms.Remove(other);
        string? seen = null;
        using var client = new SshClient(info);
        client.HostKeyReceived += (_, e) =>
        {
            seen = $"{e.HostKeyName} {Convert.ToBase64String(e.HostKey)}";
            e.CanTrust = false; // stop here
        };
        try
        {
            client.Connect();
        }
        catch (Renci.SshNet.Common.SshException)
        {
            // Expected: the key was refused on purpose once read.
        }

        return seen ?? throw new InvalidOperationException($"The SSH server did not show an {algorithm} key.");
    }
}
