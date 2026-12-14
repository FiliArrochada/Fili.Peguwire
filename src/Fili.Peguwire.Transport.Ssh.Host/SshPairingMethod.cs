using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;
using QRCoder;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>
/// Lets devices in through this machine's SSH server. Each device gets a fresh ed25519 key (made by
/// <c>ssh-keygen</c>, then forgotten here: only the device keeps it). Its public half goes into the
/// keys file sshd reads for this account, behind <c>restrict</c> and a forced <c>hc connect</c>: no
/// shell, no forwarding, nothing else. The line's comment, <c>peguwire-device:&lt;id&gt;:&lt;name&gt;</c>, is
/// how the device is listed and unpaired. Lines Peguwire did not write are never touched.
/// </summary>
/// <remarks>
/// For an administrator on Windows, sshd reads only <c>administrators_authorized_keys</c> (its default
/// <c>Match Group administrators</c>), which only an elevated program may change or even read: adding
/// and removing a device then asks Windows for permission (a UAC prompt, the person's to accept;
/// <see cref="AdminKeysScript"/>), and those devices are listed from the settings, where each is
/// recorded when added.
/// </remarks>
public sealed class SshPairingMethod : IPairingMethod
{
    internal const string Tag = "peguwire-device:";
    readonly HerdrOptions _options;
    readonly HcConnectHelper? _helper;
    readonly SettingsStore _settings;
    readonly ILogger _logger;
    readonly string _ownFile;

    /// <param name="helper">
    /// The hc connect helper, at a path that outlives updates: an administrator's key on Windows runs it
    /// instead of a bare <c>hc connect</c> (ADR-0022). None, or not there: a bare one.
    /// </param>
    public SshPairingMethod(IOptions<HerdrOptions> options, SettingsStore settings, ILogger<SshPairingMethod> logger, HcConnectHelper? helper = null)
    {
        _options = options.Value;
        _helper = helper;
        _settings = settings;
        _logger = logger;
        _ownFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "authorized_keys");
    }

    /// <summary>Windows' keys file for administrators.</summary>
    internal static string AdminFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ssh", "administrators_authorized_keys");

    public string Kind => SshCode.Kind;

    public string Name => Tr.Pair_MethodSsh;

    public string Explain => Fmt(Tr.Pair_Explain, ForcedCommand);

    /// <summary>Where the key line goes, and Windows' permission prompt for an administrator.</summary>
    public IReadOnlyList<string> Notes => AdministratorKeysElsewhere()
        ? [Fmt(Tr.Pair_AddsLine, AdminFile), Tr.Pair_AdminNote]
        : [Fmt(Tr.Pair_AddsLine, _ownFile)];

    /// <summary>The port this machine's SSH server listens on (its configuration), which every local check uses too.</summary>
    public int DefaultPort => SshdConfig.Port();

    string Session => _options.Session ?? Environment.GetEnvironmentVariable("HC_SESSION") ?? "default";

    /// <summary>What a paired device's key may run, as the person reads it.</summary>
    public string ForcedCommand => KeyCommand.Replace("\\\"", "\"", StringComparison.Ordinal);

    /// <summary>
    /// What a paired device's key may run, as it goes between <c>command="</c> and <c>"</c> (quotes
    /// only when a path needs them; sshd runs it through the account's shell). An administrator on
    /// Windows gets the <see cref="HcConnectHelper"/>: sshd gives that login an elevated token,
    /// and a core a bare <c>hc connect</c> started from it would turn the desktop away (ADR-0022).
    /// </summary>
    internal string KeyCommand => _helper is not null && File.Exists(_helper.Executable) && Hc is { } hc && AdministratorKeysElsewhere()
        ? $"{InKey(_helper.Executable)} --hc {InKey(hc)} --session {Session}"
        : $"{InKey(Hc ?? "hc")} connect --session {Session}";

    static string InKey(string path) => path.Contains(' ') ? $"\\\"{path}\\\"" : path;

    /// <summary>
    /// The elevated step that gives the administrators' file's device lines today's <see cref="KeyCommand"/>
    /// (devices paired before the helper); null when there is nothing to change.
    /// </summary>
    internal string? AdminKeysUpgrade() =>
        _helper is not null && _settings.Current.AdminDevices is { Count: > 0 } && AdministratorKeysElsewhere()
            ? AdminKeysScript.SetCommand(AdminFile, Tag, KeyCommand)
            : null;

    string? Hc => HcLocator.Find(_options.HcPath);

    /// <summary>No SSH server answers: names the port the check tried, the one in the server's configuration.</summary>
    internal static string NoServer(int port) => Fmt(Tr.PairUnavail_NoServer, port);

    public string? Unavailable
    {
        get
        {
            if (DefaultPort is var port && !Answers(port))
                return NoServer(port);
            if (Hc is null)
                return Tr.PairUnavail_NoHc;
            if (FindKeygen() is null)
                return Tr.PairUnavail_NoKeygen;
            return null;
        }
    }

    /// <summary>
    /// Windows only: this account is an administrator and sshd reads administrators' keys from
    /// <c>administrators_authorized_keys</c>, so a line in the account's own file is never read.
    /// Membership counts whether or not this process is elevated: unelevated, UAC leaves the group in
    /// the token as deny-only, and <c>IsInRole</c> then says no (the check missed it, and a device was
    /// "paired" with a key sshd ignored).
    /// </summary>
    internal static bool AdministratorKeysElsewhere()
    {
        if (!OperatingSystem.IsWindows())
            return false;
        const string administrators = "S-1-5-32-544";
        using var identity = WindowsIdentity.GetCurrent();
        if (!identity.Claims.Any(c => c.Value == administrators
                && c.Type is System.Security.Claims.ClaimTypes.GroupSid or System.Security.Claims.ClaimTypes.DenyOnlySid))
            return false;
        var config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ssh", "sshd_config");
        try
        {
            // No file: sshd's built-in configuration, which has the block.
            return !File.Exists(config) || SshdConfig.SendsAdministratorsElsewhere(File.ReadLines(config));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    public string DefaultHost => LocalNetwork.Address();

    /// <summary>The server turns this account away (sshd_config's user and group lines).</summary>
    public IReadOnlyList<string> Warnings => WarningsFor(SshdConfig.Access(), Environment.UserName);

    internal static IReadOnlyList<string> WarningsFor(SshdAccess access, string user) => access switch
    {
        SshdAccess.DeniedByName => [Fmt(Tr.Pair_SshdDenies, user)],
        SshdAccess.NotListed => [Fmt(Tr.Pair_SshdNotListed, user)],
        SshdAccess.LimitedByGroup => [Fmt(Tr.Pair_SshdGroups, user)],
        _ => [],
    };

    public IReadOnlyList<LocalNetwork.LocalAddress> Addresses => LocalNetwork.Addresses();

    public AddressNote? DescribeAddress(string host) => Describe(host, LocalNetwork.Addresses(), Categories(), Firewall);

    (DateTime At, int Profile, FirewallJudgment Value) _firewall = (DateTime.MinValue, 0, FirewallJudgment.Unknown);

    /// <summary>Windows Firewall's verdict on SSH from a network of <paramref name="category"/>, read again at most every few seconds.</summary>
    FirewallJudgment Firewall(NetworkCategory category)
    {
        if (!OperatingSystem.IsWindows())
            return FirewallJudgment.Unknown;
        var profile = WindowsFirewall.ProfileOf(category);
        if (_firewall.Profile != profile || DateTime.UtcNow - _firewall.At > TimeSpan.FromSeconds(5))
            _firewall = (DateTime.UtcNow, profile, WindowsFirewall.Read(profile) is { } read
                ? WindowsFirewall.Judge(read.Profile, read.Rules, profile, DefaultPort)
                : FirewallJudgment.Unknown);
        return _firewall.Value;
    }

    /// <summary>How long a code waits with nothing reaching the server before that is said.</summary>
    internal static readonly TimeSpan NothingAfter = TimeSpan.FromSeconds(20);

    string? _lastSeen;

    /// <summary>What sshd logged of other machines since the code was shown (Windows): the latest attempt, or that none came.</summary>
    public AddressNote? ServerNote(DateTimeOffset since, TimeSpan waited)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var attempts = SshdEvents.Since(since);
        if (attempts?.LastOrDefault() is { } last && $"{last.From} {last.Outcome}" is var seen && seen != _lastSeen)
        {
            _lastSeen = seen;
            _logger.LogInformation("The SSH server saw {From}: {Outcome}", last.From, last.Outcome);
        }

        return Note(attempts, waited);
    }

    /// <summary>The words for what sshd saw: the latest attempt's address, time and outcome; nothing after <see cref="NothingAfter"/> warns.</summary>
    internal static AddressNote? Note(IReadOnlyList<SshdAttempt>? attempts, TimeSpan waited)
    {
        if (attempts is null)
            return null;
        if (attempts.LastOrDefault() is not { } last)
            return waited >= NothingAfter ? new(Tr.Pair_ServerSawNothing, true) : null;
        var at = last.At.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.CurrentCulture);
        return last.Outcome switch
        {
            SshdOutcome.LetIn => new(Fmt(Tr.Pair_ServerSawLetIn, last.From, at), false),
            SshdOutcome.KeyRefused => new(Fmt(Tr.Pair_ServerSawRefused, last.From, at), true),
            SshdOutcome.UnknownAccount => new(Fmt(Tr.Pair_ServerSawUnknown, last.From, at), true),
            _ => new(Fmt(Tr.Pair_ServerSawReached, last.From, at), false),
        };
    }

    (DateTime At, IReadOnlyDictionary<string, NetworkCategory> Value) _categories;

    /// <summary>Windows' network categories, read again at most every few seconds (the box asks at each keystroke).</summary>
    IReadOnlyDictionary<string, NetworkCategory> Categories()
    {
        if (!OperatingSystem.IsWindows())
            return new Dictionary<string, NetworkCategory>();
        if (DateTime.UtcNow - _categories.At > TimeSpan.FromSeconds(5))
            _categories = (DateTime.UtcNow, NetworkCategories.ByAdapter());
        return _categories.Value;
    }

    /// <summary>Where <paramref name="host"/> is, in English for the log: its adapter and network category, or that it is no address here.</summary>
    internal static string WhereInLog(string host, IReadOnlyList<LocalNetwork.LocalAddress> addresses, IReadOnlyDictionary<string, NetworkCategory> categories,
        Func<NetworkCategory, FirewallJudgment> firewall) =>
        addresses.FirstOrDefault(a => a.Address == host.Trim()) is { } here
            ? categories.TryGetValue(here.AdapterId, out var c)
                ? $"on {SafeText.OneLine(here.Adapter, 100)}, {c.ToString().ToLowerInvariant()} network, firewall {firewall(c).Verdict.ToString().ToLowerInvariant()}"
                : $"on {SafeText.OneLine(here.Adapter, 100)}, unknown network"
            : "not an address of this computer";

    /// <summary>
    /// What <paramref name="host"/> is here: an address of this machine names its adapter and its
    /// network, and warns when Windows Firewall keeps SSH out from there (<paramref name="firewall"/>;
    /// unknown, a Public network still warns, as OpenSSH's rule lets in Private networks only by
    /// default). An address of no adapter here may be a forwarded one; a name says nothing (it may
    /// resolve anywhere).
    /// </summary>
    internal static AddressNote? Describe(string host, IReadOnlyList<LocalNetwork.LocalAddress> addresses, IReadOnlyDictionary<string, NetworkCategory> categories,
        Func<NetworkCategory, FirewallJudgment> firewall)
    {
        host = host.Trim();
        if (host.Length == 0)
            return null;
        if (addresses.FirstOrDefault(a => a.Address == host) is not { } here)
            return System.Net.IPAddress.TryParse(host, out _) ? new(Fmt(Tr.Pair_AddressElsewhere, host), false) : null;
        var adapter = SafeText.OneLine(here.Adapter, 100);
        if (!categories.TryGetValue(here.AdapterId, out var category))
            return new(Fmt(Tr.Pair_AddressOn, host, adapter), false);
        var judged = firewall(category);
        var isPublic = category == NetworkCategory.Public;
        return judged.Verdict switch
        {
            FirewallVerdict.Closed => isPublic
                ? new(Fmt(Tr.Pair_AddressPublicClosed, host, adapter), true)
                : new(Fmt(Tr.Pair_AddressFirewallClosed, host, adapter), true),
            FirewallVerdict.OpenFromSome => new(Fmt(Tr.Pair_AddressFirewallSome, host, adapter, SafeText.OneLine(judged.From, 100)), false),
            FirewallVerdict.Open or FirewallVerdict.Off => isPublic
                ? new(Fmt(Tr.Pair_AddressPublicOpen, host, adapter), false)
                : new(Fmt(Tr.Pair_AddressOnPrivate, host, adapter), false),
            _ => isPublic
                ? new(Fmt(Tr.Pair_AddressOnPublic, host, adapter), true)
                : new(Fmt(Tr.Pair_AddressOnPrivate, host, adapter), false),
        };
    }

    public PairingOffer Offer(string deviceName, string host, int port)
    {
        var name = new string(deviceName.Trim().Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '-').ToArray()) is { Length: > 0 } n ? n : "device";
        var id = Guid.NewGuid().ToString("N")[..10];
        // Everything that can fail comes first: the key line is written last, so a failure leaves nothing behind.
        _ = Hc ?? throw new InvalidOperationException("hc was not found.");
        // What the running server shows (its key file is admin-only on Windows), on its own port: the code's
        // port may be a forwarded one that means nothing here.
        var hostKey = ServerKey.Read("127.0.0.1", DefaultPort);
        _logger.LogInformation("Offering SSH at {Host}:{Port} (the server listens on {Local}; {Where}; account {Access})",
            SafeText.OneLine(host, 253), port, DefaultPort, WhereInLog(host, LocalNetwork.Addresses(), Categories(), Firewall), SshdConfig.Access());
        var (privateKey, publicKey) = MakeKey(id);
        var code = new SshCode(_settings.Current.ComputerName, host, port, Environment.UserName, hostKey, privateKey, id);
        var link = code.ToLink();
        var offer = new PairingOffer(id, link, Fmt(Tr.Pair_Warning, code.User, code.Host), Modules(link));
        var line = $"restrict,command=\"{KeyCommand}\" {publicKey} {Tag}{id}:{name}";
        if (AdministratorKeysElsewhere())
        {
            // The person accepts (or refuses) Windows' prompt; recorded only once the line is in.
            RunElevated(AdminKeysScript.Append(AdminFile, line));
            _settings.Update(s => s with { AdminDevices = [.. s.AdminDevices ?? [], new PairedDevice(id, name)] });
        }
        else
            AppendLine(line);
        _logger.LogInformation("Let in device {Id}", id);
        return offer;
    }

    /// <summary>Devices in this account's own keys file, and those added to the administrators' file (recorded in the settings).</summary>
    public IReadOnlyList<PairedDevice> Devices() =>
        [.. Lines().Select(l => l.Split(' ').LastOrDefault(w => w.StartsWith(Tag, StringComparison.Ordinal)))
            .OfType<string>()
            .Select(tag => tag[Tag.Length..].Split(':', 2))
            .Select(p => new PairedDevice(p[0], p.Length > 1 ? p[1] : "device")),
         .. _settings.Current.AdminDevices ?? []];

    public void Unpair(string id)
    {
        if (_settings.Current.AdminDevices?.Any(p => p.Id == id) == true)
        {
            RunElevated(AdminKeysScript.Remove(AdminFile, Tag, id));
            _settings.Update(s => s with { AdminDevices = [.. (s.AdminDevices ?? []).Where(p => p.Id != id)] });
        }
        else if (File.Exists(_ownFile))
        {
            var text = File.ReadAllText(_ownFile);
            var kept = WithoutDevice(text, id);
            if (kept != text)
                ReplaceKeysFile(_ownFile, kept);
        }

        _logger.LogInformation("Unpaired device {Id}", id);
    }

    static bool IsDeviceLine(string line, string id) =>
        line.Contains($" {Tag}{id}:", StringComparison.Ordinal) || line.EndsWith($" {Tag}{id}", StringComparison.Ordinal);

    /// <summary>
    /// <paramref name="text"/> without device <paramref name="id"/>'s lines. Every other byte stays as it
    /// was (line endings, blank lines): lines without Peguwire's tag are never touched.
    /// </summary>
    internal static string WithoutDevice(string text, string id)
    {
        var kept = new StringBuilder(text.Length);
        for (var start = 0; start < text.Length;)
        {
            var end = text.IndexOf('\n', start);
            var next = end < 0 ? text.Length : end + 1;
            if (!IsDeviceLine(text[start..next].TrimEnd('\n').TrimEnd('\r'), id))
                kept.Append(text, start, next - start);
            start = next;
        }
        return kept.ToString();
    }

    /// <summary>
    /// Puts <paramref name="text"/> in place of the keys file at <paramref name="path"/>: written beside it,
    /// then swapped in, so a write that fails (a full disk) leaves the file as it was instead of cut short,
    /// which would take every key of the account with it. The file keeps its mode (Unix) or its access
    /// rules (Windows' ReplaceFile), which sshd checks.
    /// </summary>
    internal static void ReplaceKeysFile(string path, string text)
    {
        var temp = path + ".peguwire-new";
        // ReadAllText drops a byte-order mark; a file that had one gets it back.
        var bom = new UTF8Encoding(true).GetPreamble();
        var head = new byte[bom.Length];
        int read;
        using (var file = File.OpenRead(path))
            read = file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        var hadBom = read == bom.Length && head.AsSpan().SequenceEqual(bom);
        try
        {
            File.WriteAllText(temp, text, new UTF8Encoding(hadBom));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temp, File.GetUnixFileMode(path));
            File.Replace(temp, path, destinationBackupFileName: null);
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (IOException)
            {
                // Left beside it; sshd never reads that name.
            }
            throw;
        }
    }

    IEnumerable<string> Lines() => File.Exists(_ownFile) ? File.ReadAllLines(_ownFile).Where(l => l.Length > 0) : [];

    void AppendLine(string line)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_ownFile)!);
        var existing = File.Exists(_ownFile) ? File.ReadAllText(_ownFile) : "";
        var separator = existing.Length > 0 && !existing.EndsWith('\n') ? "\n" : "";
        File.AppendAllText(_ownFile, separator + line + "\n");
    }

    void RunElevated(string script) => Elevated.Run(script, _logger, Tr.Pair_AdminDeclined, Tr.Pair_AdminFailed);

    /// <summary>A fresh ed25519 key pair through ssh-keygen, in a folder deleted straight after.</summary>
    static (string Private, string Public) MakeKey(string id)
    {
        var dir = Directory.CreateTempSubdirectory("peguwire-pair-");
        try
        {
            var file = Path.Combine(dir.FullName, "key");
            var start = new ProcessStartInfo(FindKeygen() ?? throw new InvalidOperationException("ssh-keygen was not found."))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = Common.ChildFolder.Path,
            };
            foreach (var a in new[] { "-q", "-t", "ed25519", "-N", "", "-C", $"{Tag}{id}", "-f", file })
                start.ArgumentList.Add(a);
            using var keygen = Process.Start(start)!;
            keygen.WaitForExit(15000);
            if (keygen.ExitCode != 0)
                throw new InvalidOperationException("ssh-keygen could not make a key.");
            var pub = File.ReadAllText(file + ".pub").Trim().Split(' ');
            return (File.ReadAllText(file), $"{pub[0]} {pub[1]}");
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    static string? FindKeygen()
    {
        var name = OperatingSystem.IsWindows() ? "ssh-keygen.exe" : "ssh-keygen";
        var system = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", name)
            : Path.Combine("/usr/bin", name);
        return File.Exists(system) ? system
            : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists);
    }

    static bool Answers(int port)
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync("127.0.0.1", port).Wait(TimeSpan.FromSeconds(1)) && client.Connected;
        }
        catch (Exception e) when (e is SocketException or AggregateException)
        {
            return false;
        }
    }

    static bool[,] Modules(string text)
    {
        using var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.L);
        var rows = data.ModuleMatrix;
        var modules = new bool[rows.Count, rows.Count];
        for (var y = 0; y < rows.Count; y++)
            for (var x = 0; x < rows.Count; x++)
                modules[y, x] = rows[y][x];
        return modules;
    }
}
