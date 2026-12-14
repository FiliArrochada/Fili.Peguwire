using System.Text.Json;

namespace Fili.Peguwire.Updates;

/// <summary>
/// What the server of a page (a computer's web gateway, a relay) holds now: the version its files are, from
/// <see cref="VersionFile"/>, and that version's notes, from <see cref="NotesFile"/> (build/pack.cs writes it
/// with the notes it gives the desktop's feed: Markdown only). Both are fetched past every cache. A server
/// without the version file (a development publish) holds nothing to compare; without the notes file, no notes.
/// </summary>
public static class PageRelease
{
    /// <summary>Written beside <c>index.html</c> by the publish (Fili.Peguwire.Browser.csproj).</summary>
    public const string VersionFile = "peguwire-version.json";

    /// <summary>Written beside <c>index.html</c> by build/pack.cs, when the version has notes.</summary>
    public const string NotesFile = "peguwire-notes.md";

    static readonly HttpRequestOptionsKey<IDictionary<string, object>> FetchOptions = new("WebAssemblyFetchOptions");

    /// <summary>
    /// The served version when it is another than <paramref name="current"/> (older included: the server's
    /// files are the page's truth), with its notes; null when the server's version is this one or unknown.
    /// </summary>
    public static async Task<(string Version, string? Notes)?> CheckAsync(HttpClient http, Uri page, string? current, CancellationToken cancellationToken)
    {
        if (await FetchAsync(http, new Uri(page, VersionFile), cancellationToken).ConfigureAwait(true) is not { } json)
            return null;
        using var doc = JsonDocument.Parse(json);
        var served = doc.RootElement.ValueKind == JsonValueKind.Object
                     && doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String
            ? ReleaseVersion.Clean(v.GetString())
            : null;
        if (served is null || current is null || string.Equals(served, current, StringComparison.OrdinalIgnoreCase))
            return null;
        // The notes are only a help: a server that cannot give them, or not in time (HttpClient's timeout is a
        // cancellation nobody asked for), still offers the update. A check called off stops here too.
        string? notes;
        try
        {
            notes = await FetchAsync(http, new Uri(page, NotesFile), cancellationToken).ConfigureAwait(true);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            notes = null;
        }

        return (served, string.IsNullOrWhiteSpace(notes) ? null : notes.ReplaceLineEndings("\n").Trim());
    }

    /// <summary>The file's text; null when the server has no such file.</summary>
    static async Task<string?> FetchAsync(HttpClient http, Uri uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        // fetch's own cache left out too (the option the browser handler reads); the server says no-cache anyway.
        request.Options.Set(FetchOptions, new Dictionary<string, object> { ["cache"] = "no-store" });
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(true);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true);
    }
}
