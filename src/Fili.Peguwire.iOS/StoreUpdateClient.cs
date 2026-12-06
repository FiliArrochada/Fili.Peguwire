using Fili.Peguwire.Updates;
using Foundation;
using UIKit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.iOS;

/// <summary>
/// iOS installs apps only through the App Store (and TestFlight, which updates its own builds), so the
/// check asks the store's public lookup for this bundle id and the person's tap opens the store's page,
/// where the update is installed. An app not listed yet has nothing newer. A development build does not ask.
/// </summary>
public sealed class StoreUpdateClient : IUpdateClient
{
    /// <summary>The bundle id, the same on every head (permanent once published).</summary>
    const string BundleId = "com.filiarrochada.peguwire";

    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    Uri? _page;

    public StoreUpdateClient()
    {
#if DEBUG
        Unavailable = Tr.Updates_NotInstalled;
#endif
        CurrentVersion = NSBundle.MainBundle.ObjectForInfoDictionary("CFBundleShortVersionString")?.ToString();
    }

    public string? Unavailable { get; }

    public string? CurrentVersion { get; }

    public UpdateApply Apply => UpdateApply.Store;

    public async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        if (Unavailable is not null)
            return null;
        var listing = await AppStoreLookup.FindAsync(_http, BundleId, cancellationToken).ConfigureAwait(false);
        if (listing is null || !ReleaseVersion.IsNewer(listing.Version, CurrentVersion))
            return null;
        _page = listing.Page;
        return listing.Version;
    }

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAfterExit(bool restart)
    {
    }

    public IReadOnlyList<string> FolderUsers() => [];

    public Task<string?> ApplyNowAsync(CancellationToken cancellationToken)
    {
        if (_page is { } page && NSUrl.FromString(page.AbsoluteUri) is { } url)
            UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), null);
        return Task.FromResult<string?>(null);
    }
}
