using System.Globalization;
using System.Text.Json;

namespace Fili.Peguwire.Pasture;

public sealed record ValleyYard
{
    public Dictionary<int, string> Props { get; init; } = [];
    public ValleyMemento? Memento { get; init; }
}

public sealed record ValleyMemento(string Tag, DateOnly Date, string? RunUrl);

internal static class ValleyMilestone
{
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(15),
        DefaultRequestHeaders = { { "User-Agent", "Peguwire" }, { "Accept", "application/vnd.github+json" } },
    };

    public static Task<ValleyMemento?> VerifyAsync(string link, string tag, CancellationToken cancellationToken) =>
        VerifyAsync(Client, link, tag, cancellationToken);

    internal static async Task<ValleyMemento?> VerifyAsync(HttpClient client, string link, string tag, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "github.com" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || tag.Length is 0 or > 250 ||
            tag.Split('/').Any(part => part is "" or "." or ".."))
            return null;
        var parts = uri.AbsolutePath.Trim('/').Split('/');
        if (parts is not [var owner, var repo, "actions", "runs", var id] || !Slug(owner) || !Slug(repo) ||
            !long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var runId) || runId <= 0)
            return null;
        var api = $"https://api.github.com/repos/{owner}/{repo}";
        using var run = await ReadAsync(client, $"{api}/actions/runs/{runId}", cancellationToken);
        if (run is null || Text(run.RootElement, "status") != "completed" || Text(run.RootElement, "conclusion") != "success" ||
            Text(run.RootElement, "event") is not ("push" or "release") ||
            Text(run.RootElement, "head_branch") != tag ||
            Text(run.RootElement, "head_sha") is not { Length: 40 } commit || !commit.All(Uri.IsHexDigit) ||
            !DateTimeOffset.TryParse(Text(run.RootElement, "updated_at"), CultureInfo.InvariantCulture, out var date))
            return null;

        var reference = string.Join("/", tag.Split('/').Select(Uri.EscapeDataString));
        using var tagged = await ReadAsync(client, $"{api}/commits/refs/tags/{reference}", cancellationToken);
        if (tagged is null || !string.Equals(Text(tagged.RootElement, "sha"), commit, StringComparison.OrdinalIgnoreCase))
            return null;
        return new(tag, DateOnly.FromDateTime(date.UtcDateTime), $"https://github.com/{owner}/{repo}/actions/runs/{runId}");
    }

    static bool Slug(string value) => value.Length > 0 && value is not ("." or "..") &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    static string? Text(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    static async Task<JsonDocument?> ReadAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }
}
