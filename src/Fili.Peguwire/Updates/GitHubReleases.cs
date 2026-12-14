using System.Reflection;
using System.Text.Json;

namespace Fili.Peguwire.Updates;

/// <summary>A file attached to a release; <see cref="Sha256"/> (lowercase hex) when the feed states it.</summary>
public sealed record ReleaseAsset(string Name, Uri Url, long Size, string? Sha256);

/// <summary>
/// The newest published release: its version (the tag without its <c>v</c>), files and, when its page has any,
/// its notes as Markdown without the page's download table (<see cref="GitHubReleases.NotesOf"/>).
/// </summary>
public sealed record LatestRelease(string Version, IReadOnlyList<ReleaseAsset> Assets, string? Notes = null)
{
    public ReleaseAsset? Asset(string name) => Assets.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Reads the newest release of the build's feed for a head that updates itself from GitHub rather than
/// through Velopack (the phone's APK). The feed is the build's <c>UpdateUrl</c> (MSBuild
/// <c>PeguwireUpdateUrl</c>, set by the release build): a GitHub repository URL is read through GitHub's
/// API (<c>releases/latest</c>: drafts and pre-releases left out); any other URL is taken as a document in
/// the same shape, which a mirror or a test can serve.
/// </summary>
public static class GitHubReleases
{
    /// <summary>The build's release feed, or null in a build made without one (every development build).</summary>
    public static string? FeedUrl { get; } = typeof(GitHubReleases).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "UpdateUrl")?.Value is { Length: > 0 } url ? url : null;

    /// <summary>Where the newest release is described for <paramref name="feed"/>; null when it is not an http(s) URL.</summary>
    public static Uri? LatestUri(string? feed)
    {
        if (!Uri.TryCreate(feed?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return null;
        if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            return uri;
        var path = uri.AbsolutePath.Trim('/').Split('/');
        if (path.Length < 2 || path[0].Length == 0 || path[1].Length == 0)
            return null;
        var repo = path[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? path[1][..^4] : path[1];
        return new Uri($"https://api.github.com/repos/{Uri.EscapeDataString(path[0])}/{Uri.EscapeDataString(repo)}/releases/latest");
    }

    /// <summary>Reads GitHub's release document; null when it names no version.</summary>
    public static LatestRelease? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String
            || ReleaseVersion.Clean(tag.GetString()) is not { } version)
            return null;
        var assets = new List<ReleaseAsset>();
        if (root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in list.EnumerateArray())
            {
                if (a.ValueKind != JsonValueKind.Object
                    || Text(a, "name") is not { Length: > 0 } name
                    || !Uri.TryCreate(Text(a, "browser_download_url"), UriKind.Absolute, out var url)
                    || url.Scheme is not ("https" or "http"))
                    continue;
                var size = a.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var n) ? n : 0;
                // GitHub states each file's digest as "sha256:<hex>".
                var sha = Text(a, "digest") is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && d.Length == 7 + 64
                    ? d[7..].ToLowerInvariant()
                    : null;
                assets.Add(new ReleaseAsset(name, url, size, sha));
            }
        }

        return new LatestRelease(version, assets, NotesOf(Text(root, "body")));
    }

    /// <summary>
    /// A release page's notes as an installed copy shows them: the page is the version's notes with the
    /// release's <c>## Download</c> table after them (build/release-notes.cs), which is cut off, as the
    /// desktop's feed carries the notes alone. Null when nothing is left.
    /// </summary>
    internal static string? NotesOf(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        var text = "\n" + body.ReplaceLineEndings("\n");
        var download = text.IndexOf("\n## Download\n", StringComparison.Ordinal);
        if (download < 0 && text.EndsWith("\n## Download", StringComparison.Ordinal))
            download = text.Length - "\n## Download".Length;
        var notes = (download < 0 ? text : text[..download]).Trim();
        return notes.Length > 0 ? notes : null;
    }

    /// <summary>Fetches and reads the newest release for <paramref name="feed"/>.</summary>
    public static async Task<LatestRelease?> LatestAsync(HttpClient http, string feed, CancellationToken cancellationToken)
    {
        var uri = LatestUri(feed) ?? throw new InvalidOperationException("The release feed is not a web address.");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        // GitHub refuses a request without one; a generic name, nothing about the person.
        request.Headers.UserAgent.ParseAdd("Peguwire");
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }

    static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
