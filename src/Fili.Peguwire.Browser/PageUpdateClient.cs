using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using Fili.Peguwire.Updates;

namespace Fili.Peguwire.Browser;

/// <summary>
/// The page's updates. Whoever serves the page (a computer's web gateway, a relay) is updated with its own
/// release and then holds the new page's files; this page keeps running the old ones until it reloads. So
/// the check reads the version file beside the page (<see cref="PageRelease"/>, never cached) and offers
/// <i>Reload to update</i> when it names another version than the one running, with that version's notes
/// when the server has them; the reload is the person's, as a restart is on the desktop. A page served
/// without that file (a development publish) has nothing to compare and finds no update.
/// </summary>
sealed partial class PageUpdateClient(Uri page) : IUpdateClient
{
    readonly HttpClient _http = new();

    public string? Unavailable => null;

    public string? CurrentVersion { get; } = ReleaseVersion.Clean(
        typeof(PageUpdateClient).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public UpdateApply Apply => UpdateApply.Reload;

    public string? Notes { get; private set; }

    public async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        var found = await PageRelease.CheckAsync(_http, page, CurrentVersion, cancellationToken).ConfigureAwait(true);
        Notes = found?.Notes;
        return found?.Version;
    }

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAfterExit(bool restart)
    {
    }

    public IReadOnlyList<string> FolderUsers() => [];

    public Task<string?> ApplyNowAsync(CancellationToken cancellationToken)
    {
        // The files are served with no-cache, so the reload asks for every one again.
        Reload();
        return Task.FromResult<string?>(null);
    }

    [JSImport("reload", SiteStorageMedium.Module)]
    private static partial void Reload();
}
