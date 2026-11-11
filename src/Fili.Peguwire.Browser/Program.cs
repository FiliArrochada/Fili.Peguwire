using Avalonia;
using Avalonia.Browser;

namespace Fili.Peguwire.Browser;

/// <summary>The browser composition root.</summary>
/// <remarks>
/// Nothing here may block: the page's one thread cannot wait, and a GetAwaiter().GetResult() at
/// start throws before the first frame (a blank page and one line in the console).
/// </remarks>
static class Program
{
    static async Task Main(string[] args)
    {
        try
        {
            // Settings live in the site's storage: the page's file system is gone on reload.
            await SiteStorageMedium.LoadAsync().ConfigureAwait(true);
            var settings = new Settings.SettingsStore(new SiteStorageMedium());
            // The person's language first: the banner below is built now.
            Localization.Localizer.Instance.SetLanguage(settings.Current.Language);
            await AppBuilder.Configure<App>()
                .ConfigurePeguwire(PeguwireServices.BuildSingleView(Localization.Texts.Tr.Gate_Browser, settings: settings))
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
}
