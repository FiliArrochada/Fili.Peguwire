using Avalonia;
using Avalonia.iOS;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Web;
using Foundation;
using Microsoft.Extensions.DependencyInjection;

namespace Fili.Peguwire.iOS;

/// <summary>
/// The iOS composition root, as on Android: the services, a Keychain for the pairing key, and SSH to
/// the paired computer. A pairing link (<c>peguwire-pair:</c>, from the Camera app's QR scan) reaches
/// the app as an Avalonia activation (Info.plist registers the scheme).
/// </summary>
[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        var services = PeguwireServices.BuildSingleView(unavailable: null, platform: s =>
        {
            s.AddSingleton<ISecretStore, KeychainSecretStore>();
            s.AddSingleton<IPairingTransport, SshTransport>();
            s.AddSingleton<IPairingTransport, WebTransport>();
            s.AddSingleton<IPairingTransport, RelayTransport>();
            s.AddSingleton<ComputerPairing>();
            s.AddSingleton<IComputerPairing>(p => p.GetRequiredService<ComputerPairing>());
            // The App Store is the only way an iOS app updates: the check asks it, the tap opens it.
            s.AddSingleton<Updates.IUpdateClient, StoreUpdateClient>();
        });
        services.GetRequiredService<ComputerPairing>().StartIfPaired();
        return base.CustomizeAppBuilder(builder).ConfigurePeguwire(services);
    }
}
