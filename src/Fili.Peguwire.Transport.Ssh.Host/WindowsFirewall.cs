using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>What Windows Firewall does with an SSH connection coming in from a network.</summary>
public enum FirewallVerdict
{
    /// <summary>Its rules could not be read: nothing is claimed.</summary>
    Unknown,

    /// <summary>The firewall is off for that network.</summary>
    Off,

    Open,

    /// <summary>Let in only from some remote addresses (<see cref="FirewallJudgment.From"/>).</summary>
    OpenFromSome,

    Closed,
}

/// <summary>A verdict, and for <see cref="FirewallVerdict.OpenFromSome"/> the addresses let in, as the rules say them.</summary>
public sealed record FirewallJudgment(FirewallVerdict Verdict, string? From = null)
{
    public static readonly FirewallJudgment Unknown = new(FirewallVerdict.Unknown);
}

/// <summary>One firewall rule, as much of it as decides an SSH connection.</summary>
/// <param name="Protocol">6 TCP, 256 any.</param>
/// <param name="LocalPorts">"" or "*" any; else ports and ranges, comma separated.</param>
/// <param name="Application">Null or "" any program; else the program's path.</param>
/// <param name="Profiles">Bits: 1 domain, 2 private, 4 public.</param>
/// <param name="RemoteAddresses">"" or "*" anyone; else who it lets in.</param>
/// <param name="Package">Null or "" any program; else the app package (its SID) the rule is for alone.</param>
/// <param name="Service">Null, "" or "*" any; else the one service the rule is for.</param>
/// <param name="Owner">Null or "" none; else the account owning the rule. Windows gives one to the rules an app package's
/// capabilities make (the package id often reads empty there), and none to a rule a person or program adds.</param>
public sealed record FirewallRule(bool Enabled, bool Inbound, bool Allow, int Protocol, string LocalPorts, string? Application, int Profiles, string RemoteAddresses,
    string? Package = null, string? Service = null, string? Owner = null);

/// <summary>A firewall profile's switches: on, every inbound connection blocked, and what happens when no rule says.</summary>
public sealed record FirewallProfile(bool On, bool BlockAllInbound, bool AllowByDefault);

/// <summary>
/// Whether Windows Firewall lets an SSH connection in from a network of a given category: its rules
/// read without elevation (the firewall policy's COM object), judged for sshd on its port. A block
/// rule for everyone wins over any allow, as in Windows; with no rule, the profile's default action
/// decides. Another firewall (an antivirus suite's) is not seen.
/// </summary>
public static class WindowsFirewall
{
    public const int DomainProfile = 1, PrivateProfile = 2, PublicProfile = 4;

    public static int ProfileOf(NetworkCategory category) => category switch
    {
        NetworkCategory.Domain => DomainProfile,
        NetworkCategory.Private => PrivateProfile,
        _ => PublicProfile,
    };

    public static FirewallJudgment Judge(FirewallProfile profile, IEnumerable<FirewallRule> rules, int profileBit, int port)
    {
        if (!profile.On)
            return new(FirewallVerdict.Off);
        if (profile.BlockAllInbound)
            return new(FirewallVerdict.Closed);
        var applying = rules.Where(r => r.Enabled && r.Inbound && (r.Profiles & profileBit) != 0 && LetsSshdIn(r, port)).ToList();
        if (applying.Any(r => !r.Allow && FromAnyone(r)))
            return new(FirewallVerdict.Closed);
        var allows = applying.Where(r => r.Allow).ToList();
        if (allows.Any(FromAnyone))
            return new(FirewallVerdict.Open);
        if (allows.Count > 0)
            return new(FirewallVerdict.OpenFromSome, string.Join(", ", allows.Select(r => r.RemoteAddresses).Distinct()));
        return new(profile.AllowByDefault ? FirewallVerdict.Open : FirewallVerdict.Closed);
    }

    static bool FromAnyone(FirewallRule rule) => rule.RemoteAddresses is "" or "*";

    static bool LetsSshdIn(FirewallRule rule, int port) =>
        rule.Protocol is 6 or 256
        && Covers(rule.LocalPorts, port)
        && (string.IsNullOrEmpty(rule.Application) || rule.Application == "*"
            || ProgramName(rule.Application).Equals("sshd.exe", StringComparison.OrdinalIgnoreCase))
        // A packaged app's rule (Windows ships many that allow everything) is for that package's processes only.
        && string.IsNullOrEmpty(rule.Package) && string.IsNullOrEmpty(rule.Owner)
        && (string.IsNullOrEmpty(rule.Service) || rule.Service == "*" || rule.Service.Equals("sshd", StringComparison.OrdinalIgnoreCase));

    // A rule's program is a Windows path whatever system judges it: Path.GetFileName splits on '/' alone off Windows.
    static string ProgramName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];

    internal static bool Covers(string ports, int port) =>
        ports is "" or "*" || ports.Split(',').Select(p => p.Trim()).Any(p =>
            p.Split('-') is [var low, var high]
                ? int.TryParse(low, out var l) && int.TryParse(high, out var h) && port >= l && port <= h
                : int.TryParse(p, out var n) && n == port);

    // LocalAppPackageId and LocalUserOwner are INetFwRule3's: a rule object without them has neither.
    static string? Optional(Func<string?> read)
    {
        try { return read(); }
        catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return null; }
    }

    /// <summary>The profile's switches and every rule, read without elevation; null when the policy cannot be read.</summary>
    [SupportedOSPlatform("windows")]
    public static (FirewallProfile Profile, IReadOnlyList<FirewallRule> Rules)? Read(int profileBit)
    {
        try
        {
            if (Type.GetTypeFromProgID("HNetCfg.FwPolicy2") is not { } type)
                return null;
            dynamic policy = Activator.CreateInstance(type)!;
            var profile = new FirewallProfile((bool)policy.FirewallEnabled[profileBit], (bool)policy.BlockAllInboundTraffic[profileBit],
                (int)policy.DefaultInboundAction[profileBit] == 1);
            var rules = new List<FirewallRule>();
            foreach (dynamic rule in policy.Rules)
                rules.Add(new FirewallRule((bool)rule.Enabled, (int)rule.Direction == 1, (int)rule.Action == 1, (int)rule.Protocol,
                    (string?)rule.LocalPorts ?? "", (string?)rule.ApplicationName, (int)rule.Profiles, (string?)rule.RemoteAddresses ?? "",
                    Optional(() => (string?)rule.LocalAppPackageId), (string?)rule.serviceName, Optional(() => (string?)rule.LocalUserOwner)));
            return (profile, rules);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or NotSupportedException
                                      or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return null;
        }
    }
}
