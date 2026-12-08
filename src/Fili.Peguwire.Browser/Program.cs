using System.Globalization;
using Avalonia;
using Avalonia.Browser;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Relay.Browser;
using Fili.Peguwire.Transport.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Fili.Peguwire.Browser;

/// <summary>The browser composition root.</summary>
/// <remarks>
/// Nothing here may block: the page's one thread cannot wait, and a GetAwaiter().GetResult() at
/// start throws before the first frame (a blank page and one line in the console).
/// A page reaches a core only through a computer's web gateway or a relay (ADR-0019), whichever served
/// it; a pairing code pasted in <i>Get access</i> gives it the token, as on a phone. Through a relay,
/// TLS to the computer runs in managed code (<see cref="ManagedRelayTls"/>): a page has no SslStream.
/// </remarks>
static class Program
{
    static async Task Main(string[] args)
    {
        try
        {
            FollowBrowserLanguage(args);
            // Settings live in the site's storage: the page's file system is gone on reload.
            await SiteStorageMedium.LoadAsync().ConfigureAwait(true);
            var settings = new Settings.SettingsStore(new SiteStorageMedium());
            Localization.Localizer.Instance.SetLanguage(settings.Current.Language);
            var services = PeguwireServices.BuildSingleView(unavailable: null, settings: settings, platform: s =>
            {
                s.AddSingleton<ISecretStore, SiteSecretStore>();
                s.AddSingleton<IPairingTransport, WebTransport>();
                s.AddSingleton<IPairingTransport>(new RelayTransport(new ManagedRelayTls()));
                s.AddSingleton<ComputerPairing>();
                s.AddSingleton<IComputerPairing>(p => p.GetRequiredService<ComputerPairing>());
                // The page's address, from main.js: its server's version file sits beside it.
                if (args.Length > 0 && Uri.TryCreate(args[0], UriKind.Absolute, out var page))
                    s.AddSingleton<Updates.IUpdateClient>(new PageUpdateClient(page));
#if PEGUWIRE_COMPANION
                // The companion, in a development build made with -p:PeguwireCompanion=true (design 29 phase 6): BR5
                // only, its store in the site's storage under a budget the settings and tokens can live beside.
                s.AddSingleton(new Companion.CompanionOptions
                {
                    Medium = new Companion.Store.KeyValueMedium(new SiteKeyValueStorage(), Companion.Store.KeyValueMedium.PageBudget,
                        Localization.Texts.Tr.Companion_SiteStorage),
                });
#endif
            });
            // Before the first view: the carrier is set, and a paired page starts connecting.
            services.GetRequiredService<ComputerPairing>().StartIfPaired();
            await AppBuilder.Configure<App>()
                .ConfigurePeguwire(services)
                .StartBrowserAppAsync("out")
                .ConfigureAwait(true);
        }
        catch (Exception e)
        {
            // The developer console is all a browser shows of a failed start; rethrown so the runtime reports it too.
            Console.WriteLine("Peguwire failed to start.");
            Console.WriteLine(e.ToString());
            throw;
        }
    }

    /// <summary>
    /// The browser's language (<c>navigator.language</c>, which <c>main.js</c> passes after the page's address) as
    /// the page's culture, so <i>Same as the system</i> follows the browser: the runtime leaves it invariant, and
    /// the language then fell back to English in every browser. An unknown tag leaves it as it was.
    /// </summary>
    static void FollowBrowserLanguage(string[] args)
    {
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
            return;
        try
        {
            var culture = CultureInfo.GetCultureInfo(args[1].Trim());
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            //No action: the runtime leaves the culture invariant, and the language then fell back to English in every browser.
        }
    }
}
