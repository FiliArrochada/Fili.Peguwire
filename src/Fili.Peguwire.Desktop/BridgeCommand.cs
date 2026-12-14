using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Rdp;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Web;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// <c>Fili.Peguwire.Desktop bridge [--settings FILE] &lt;computer&gt; [hc's line]</c>: carries Herdr Core's
/// connection to a computer this desktop paired with (<see cref="ComputerBridge"/>) over stdin and
/// stdout, for <c>hc machine add --via</c>. No window, no host, no updater; the same settings and keys
/// as the app, and the same ways in.
/// </summary>
static class BridgeCommand
{
    public static bool IsRun(string[] args) => args is [ComputerBridge.Verb, ..];

    public static int Run(string[] args)
    {
        var rest = args.Skip(1).ToList();
        var settingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Peguwire", "settings.json");
        if (rest.IndexOf("--settings") is var at and >= 0 && at + 1 < rest.Count)
        {
            settingsFile = rest[at + 1];
            rest.RemoveRange(at, 2);
        }

        var settings = new SettingsStore(settingsFile);
        Localization.Localizer.Instance.SetLanguage(settings.Current.Language);
        var secrets = DesktopSecretStores.For(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsFile))!, "keys"));
        List<IPairingTransport> transports = [new SshTransport(), new WebTransport(), new RelayTransport()];
        if (OperatingSystem.IsWindows())
            transports.Add(new RdpTransport());

        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();
        // hc reads what a --via command says as UTF-8; Console.Error would write the console's code page
        // (cp850 on a Portuguese Windows), which garbles every accented letter.
        using var stderr = new StreamWriter(Console.OpenStandardError(), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true };
        return ComputerBridge.RunAsync(rest.ElementAtOrDefault(0), rest.ElementAtOrDefault(1), settings.Current.Connections, secrets, transports,
            stdin, stdout, stderr).GetAwaiter().GetResult();
    }
}
