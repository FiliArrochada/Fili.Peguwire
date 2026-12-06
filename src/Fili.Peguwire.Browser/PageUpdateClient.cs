using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Fili.Peguwire.Updates;

namespace Fili.Peguwire.Browser;

/// <summary>
/// The page's updates. Whoever serves the page (a computer's web gateway, a relay) is updated with its own
/// release and then holds the new page's files; this page keeps running the old ones until it reloads. So
/// the check reads <c>peguwire-version.json</c> beside the page (written by the publish, never cached) and
/// offers <i>Reload to update</i> when it names another version than the one running; the reload is the
/// person's, as a restart is on the desktop. A page served without that file (a development publish) has
/// nothing to compare and finds no update.
/// </summary>
sealed partial class PageUpdateClient(Uri page) : IUpdateClient
{
    /// <summary>The file the publish writes beside <c>index.html</c> (Fili.Peguwire.Browser.csproj).</summary>
    internal const string VersionFile = "peguwire-version.json";

    static readonly HttpRequestOptionsKey<IDictionary<string, object>> FetchOptions = new("WebAssemblyFetchOptions");

    readonly HttpClient _http = new();

    public string? Unavailable => null;

    public string? CurrentVersion { get; } = ReleaseVersion.Clean(
        typeof(PageUpdateClient).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public UpdateApply Apply => UpdateApply.Reload;

    public async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(page, VersionFile));
        // fetch's own cache left out too (the option the browser handler reads); the server says no-cache anyway.
        request.Options.Set(FetchOptions, new Dictionary<string, object> { ["cache"] = "no-store" });
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(true);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        var served = doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String
            ? ReleaseVersion.Clean(v.GetString())
            : null;
        // The server's files are the page's truth: any other version, older included, means this one is stale.
        return served is not null && CurrentVersion is not null && !string.Equals(served, CurrentVersion, StringComparison.OrdinalIgnoreCase)
            ? served
            : null;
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
