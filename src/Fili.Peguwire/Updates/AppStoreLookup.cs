using System.Text.Json;

namespace Fili.Peguwire.Updates;

/// <summary>What the App Store lists for a bundle id: its version and the page that installs it.</summary>
public sealed record StoreListing(string Version, Uri Page);

/// <summary>
/// The App Store's public lookup (<c>itunes.apple.com/lookup?bundleId=</c>), for a head whose only way to
/// update is its store: no key, no account. An app not listed yet answers no results.
/// </summary>
public static class AppStoreLookup
{
    public static Uri LookupUri(string bundleId) => new($"https://itunes.apple.com/lookup?bundleId={Uri.EscapeDataString(bundleId)}");

    /// <summary>The first result's version and page; null when the store lists nothing usable.</summary>
    public static StoreListing? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var r in results.EnumerateArray())
        {
            if (r.ValueKind == JsonValueKind.Object
                && r.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String
                && ReleaseVersion.Clean(v.GetString()) is { } version
                && r.TryGetProperty("trackViewUrl", out var u) && u.ValueKind == JsonValueKind.String
                && Uri.TryCreate(u.GetString(), UriKind.Absolute, out var page) && page.Scheme == "https")
                return new StoreListing(version, page);
        }

        return null;
    }

    public static async Task<StoreListing?> FindAsync(HttpClient http, string bundleId, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(LookupUri(bundleId), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }
}
