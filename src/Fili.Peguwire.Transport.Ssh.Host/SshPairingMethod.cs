using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Principal;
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

    public int DefaultPort => 22;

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

    public string? Unavailable
    {
        get
        {
            if (!Answers(22))
                return Tr.PairUnavail_NoServer;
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

    public PairingOffer Offer(string deviceName, string host, int port)
    {
        var name = new string(deviceName.Trim().Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '-').ToArray()) is { Length: > 0 } n ? n : "device";
        var id = Guid.NewGuid().ToString("N")[..10];
        // Everything that can fail comes first: the key line is written last, so a failure leaves nothing behind.
        _ = Hc ?? throw new InvalidOperationException("hc was not found.");
        var hostKey = ServerKey.Read("127.0.0.1", 22); // what the running server shows (its key file is admin-only on Windows)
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
        else
        {
            var keep = Lines().Where(l => !l.Contains($" {Tag}{id}:", StringComparison.Ordinal) && !l.EndsWith($" {Tag}{id}", StringComparison.Ordinal)).ToList();
            File.WriteAllText(_ownFile, keep.Count == 0 ? "" : string.Join("\n", keep) + "\n");
        }

        _logger.LogInformation("Unpaired device {Id}", id);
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
