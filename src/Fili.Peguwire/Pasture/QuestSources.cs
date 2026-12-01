using System.Text.Json;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Pasture;

/// <summary>One quest from a tracker (design 23 G13): its number there, its title, and whether the tracker says it is done.</summary>
public sealed record TrackerQuest(string Id, string Title, bool Done);

/// <summary>What reading a tracker gave: its quests, or why there are none (null: read, and these are all).</summary>
public sealed record TrackerRead(IReadOnlyList<TrackerQuest> Quests, string? Problem = null);

/// <summary>
/// A tracker a workspace's quests come from (design 23 G13: tracker-neutral, one source per tracker, chosen per
/// workspace), read with the person's own command-line tool on the workspace's computer, so Peguwire keeps no token
/// and makes no internet call of its own. Done is the tracker's own state (an issue closed), never Peguwire's guess;
/// nothing is written back.
/// </summary>
public interface IQuestSource
{
    /// <summary>The word kept in the flock for it (<c>github</c>), frozen once published.</summary>
    string Kind { get; }

    /// <summary>Its own name, never translated (GitHub).</summary>
    string Title { get; }

    /// <summary>The tool it is read with (<c>gh</c>).</summary>
    string Tool { get; }

    /// <summary>Whether <paramref name="where"/> names a project this source can read, in letters safe on a command line.</summary>
    bool IsValid(string where);

    /// <summary>The command line that lists <paramref name="where"/>'s issues; <paramref name="where"/> must be valid.</summary>
    string Line(string where);

    /// <summary>What the tool printed, as quests: open first (newest first), then done; anything else, none with a problem.</summary>
    TrackerRead Parse(string printed);
}

/// <summary>
/// A source that also knows verified events (design 23 G10): which keepsakes a workspace earned since it began following.
/// </summary>
public interface IKeepsakeSource
{
    /// <summary>
    /// The keepsakes <paramref name="workspace"/> earned from <paramref name="where"/> after <paramref name="sinceMs"/>,
    /// each by its event's id; none when the tool could not be run.
    /// </summary>
    Task<IReadOnlyList<(string Id, Keepsake Keepsake)>> EarnedAsync(string workspace, string where, long sinceMs, Func<string, Task<(int Code, string Output)?>> shell);
}

/// <summary>Reading any source: a bad place is never run, a failed run is a problem, never an empty list.</summary>
public static class QuestSourceReading
{
    /// <summary>
    /// Reads <paramref name="where"/>'s quests through <paramref name="shell"/>, a command line run on the workspace's
    /// computer (its code and what it printed; null when it could not be run).
    /// </summary>
    public static async Task<TrackerRead> ReadAsync(this IQuestSource source, string where, Func<string, Task<(int Code, string Output)?>> shell)
    {
        if (!source.IsValid(where))
            return new([], "invalid");
        var ran = await shell(source.Line(where)).ConfigureAwait(false);
        return ran is { Code: 0, Output: var output } ? source.Parse(output) : new([], "unread");
    }

    /// <summary>
    /// A JSON list of issues: each one's number in <paramref name="numberField"/> (a number, or a number written as text),
    /// its title in <c>title</c>, done when its <c>state</c> is <paramref name="closed"/> (any case). Entries missing either
    /// are skipped; anything but a list reads as none, with a problem.
    /// </summary>
    public static TrackerRead Issues(string json, string numberField, string closed)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return new([], "unread");
            var quests = new List<(TrackerQuest Quest, long Number)>();
            foreach (var issue in doc.RootElement.EnumerateArray())
            {
                if (issue.ValueKind != JsonValueKind.Object || !issue.TryGetProperty(numberField, out var n) || Number(n) is not { } number
                    || !issue.TryGetProperty("title", out var t) || t.ValueKind != JsonValueKind.String || t.GetString() is not { } title)
                    continue;
                var done = issue.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.String
                    && string.Equals(s.GetString(), closed, StringComparison.OrdinalIgnoreCase);
                quests.Add((new TrackerQuest($"#{number}", title, done), number));
            }
            return new([.. quests.OrderBy(q => q.Quest.Done).ThenByDescending(q => q.Number).Select(q => q.Quest)]);
        }
        catch (JsonException)
        {
            return new([], "unread");
        }

        static long? Number(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var n) => n,
            JsonValueKind.String when long.TryParse(value.GetString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) => n,
            _ => null,
        };
    }
}

/// <summary>GitHub's issues, read with <c>gh</c> (its output checked against gh 2.x on 2026-12-01). Thirty newest.</summary>
public sealed partial class GitHubQuestSource : IQuestSource, IKeepsakeSource
{
    /// <summary>Merged pull requests, and green CI on a released tag: the releases' tags, then the successful push runs on them.</summary>
    public async Task<IReadOnlyList<(string Id, Keepsake Keepsake)>> EarnedAsync(string workspace, string where, long sinceMs, Func<string, Task<(int Code, string Output)?>> shell)
    {
        if (!IsValid(where))
            return [];
        var earned = new List<(string Id, Keepsake Keepsake)>();
        if (await shell(MergedLine(where)).ConfigureAwait(false) is { Code: 0, Output: var printed })
            earned.AddRange(Earned(workspace, where, sinceMs, ParseMerged(printed)));
        if (await shell(ReleasesLine(where)).ConfigureAwait(false) is { Code: 0, Output: var releases } && ParseReleaseTags(releases) is { Count: > 0 } tags
            && await shell(GreenRunsLine(where)).ConfigureAwait(false) is { Code: 0, Output: var runs })
            earned.AddRange(EarnedFromTags(workspace, where, sinceMs, tags, ParseGreenRuns(runs)));
        return earned;
    }

    public const string Name = "github";

    /// <summary>How many issues are read, newest first (every source reads as many).</summary>
    public const int Limit = 30;

    public string Kind => Name;

    public string Title => "GitHub";

    public string Tool => "gh";

    /// <summary>
    /// <c>owner/name</c> in GitHub's own letters only: it goes into a command line, so nothing a shell would read
    /// (spaces, quotes, <c>;</c>, <c>$</c>, <c>&amp;</c>) ever passes.
    /// </summary>
    public bool IsValid(string where) => Repository().IsMatch(where);

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})/[A-Za-z0-9._-]{1,100}$")]
    private static partial Regex Repository();

    public string Line(string repository) =>
        IsValid(repository)
            ? $"gh issue list --repo {repository} --state all --limit {Limit} --json number,title,state"
            : throw new ArgumentException("not owner/name", nameof(repository));

    TrackerRead IQuestSource.Parse(string printed) => Parse(printed);

    /// <summary>What <c>gh issue list --json number,title,state</c> printed (state <c>OPEN</c> or <c>CLOSED</c>).</summary>
    public static TrackerRead Parse(string json) => QuestSourceReading.Issues(json, "number", "CLOSED");

    /// <summary>The command line listing <paramref name="repository"/>'s newest merged pull requests (G10's verified events).</summary>
    public string MergedLine(string repository) =>
        IsValid(repository)
            ? $"gh pr list --repo {repository} --state merged --limit {Limit} --json number,title,mergedAt"
            : throw new ArgumentException("not owner/name", nameof(repository));

    /// <summary>
    /// What <see cref="MergedLine"/> printed: each pull request's number, title and when it was merged (ms). Entries
    /// without a merge time are skipped; anything but the list reads as none.
    /// </summary>
    public static IReadOnlyList<(long Number, string Title, long MergedMs)> ParseMerged(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return [];
            var merged = new List<(long, string, long)>();
            foreach (var pr in doc.RootElement.EnumerateArray())
                if (pr.ValueKind == JsonValueKind.Object
                    && pr.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt64(out var number)
                    && pr.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
                    && pr.TryGetProperty("mergedAt", out var m) && m.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(m.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var at))
                    merged.Add((number, t.GetString()!, at.ToUnixTimeMilliseconds()));
            return merged;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// The keepsakes <paramref name="workspace"/> earned from <paramref name="repository"/>'s merged pull requests: those
    /// merged after <paramref name="sinceMs"/> (when it began following), each by its event id.
    /// </summary>
    public static IEnumerable<(string Id, Keepsake Keepsake)> Earned(string workspace, string repository, long sinceMs, IEnumerable<(long Number, string Title, long MergedMs)> merged) =>
        merged.Where(m => m.MergedMs > sinceMs)
            .Select(m => ($"github:{repository}#pr{m.Number}", new Keepsake { Workspace = workspace, At = m.MergedMs }));

    /// <summary>The command line listing <paramref name="repository"/>'s newest releases (their tags), newest first.</summary>
    public string ReleasesLine(string repository) =>
        IsValid(repository)
            ? $"gh release list --repo {repository} --limit {Limit} --json tagName,publishedAt"
            : throw new ArgumentException("not owner/name", nameof(repository));

    /// <summary>
    /// The command line listing <paramref name="repository"/>'s newest successful workflow runs started by a push; a tag's
    /// push runs with the tag's name as its branch (as GitHub's API has it, checked on a public project's release).
    /// </summary>
    public string GreenRunsLine(string repository) =>
        IsValid(repository)
            ? $"gh run list --repo {repository} --event push --status success --limit 100 --json databaseId,headBranch,createdAt"
            : throw new ArgumentException("not owner/name", nameof(repository));

    /// <summary>What <see cref="ReleasesLine"/> printed: the releases' tag names; anything else, none.</summary>
    public static IReadOnlySet<string> ParseReleaseTags(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind != JsonValueKind.Array ? new HashSet<string>()
                : doc.RootElement.EnumerateArray()
                    .Where(r => r.ValueKind == JsonValueKind.Object && r.TryGetProperty("tagName", out var t) && t.ValueKind == JsonValueKind.String)
                    .Select(r => r.GetProperty("tagName").GetString()!).ToHashSet(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new HashSet<string>();
        }
    }

    /// <summary>What <see cref="GreenRunsLine"/> printed: each run's branch (or tag) and when it started (ms); anything else, none.</summary>
    public static IReadOnlyList<(string Branch, long StartedMs)> ParseGreenRuns(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return [];
            var runs = new List<(string, long)>();
            foreach (var run in doc.RootElement.EnumerateArray())
                if (run.ValueKind == JsonValueKind.Object
                    && run.TryGetProperty("headBranch", out var b) && b.ValueKind == JsonValueKind.String
                    && run.TryGetProperty("createdAt", out var c) && c.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(c.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var at))
                    runs.Add((b.GetString()!, at.ToUnixTimeMilliseconds()));
            return runs;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// The keepsakes from green CI on a released tag (G10): a release's tag with a successful push run on it, started after
    /// <paramref name="sinceMs"/>; one per tag, however many workflows passed.
    /// </summary>
    public static IEnumerable<(string Id, Keepsake Keepsake)> EarnedFromTags(string workspace, string repository, long sinceMs,
        IReadOnlySet<string> tags, IEnumerable<(string Branch, long StartedMs)> greenRuns) =>
        greenRuns.Where(r => tags.Contains(r.Branch) && r.StartedMs > sinceMs)
            .GroupBy(r => r.Branch, StringComparer.Ordinal)
            .Select(g => ($"github:{repository}#tag:{g.Key}", new Keepsake { Workspace = workspace, At = g.Min(r => r.StartedMs) }));

    /// <summary>For tests and callers that hold the class: the same as the extension.</summary>
    public Task<TrackerRead> ReadAsync(string where, Func<string, Task<(int Code, string Output)?>> shell) =>
        QuestSourceReading.ReadAsync(this, where, shell);
}

/// <summary>
/// GitLab's issues (gitlab.com or the person's own), read with <c>glab</c> as it is set up on that computer: the
/// API's issue objects (<c>iid</c>, <c>title</c>, <c>state</c> <c>opened</c> or <c>closed</c>). Not yet run against a real
/// <c>glab</c>: read from its documentation.
/// </summary>
public sealed partial class GitLabQuestSource : IQuestSource, IKeepsakeSource
{
    /// <summary>The command line listing <paramref name="project"/>'s newest merged merge requests.</summary>
    public string MergedLine(string project) =>
        IsValid(project)
            ? $"glab mr list --repo {project} --merged --per-page {GitHubQuestSource.Limit} --output json"
            : throw new ArgumentException("not group/project", nameof(project));

    /// <summary>
    /// What <see cref="MergedLine"/> printed (the API's merge request objects: <c>iid</c>, <c>merged_at</c>): a keepsake for
    /// each merged after <paramref name="sinceMs"/>, by <c>gitlab:group/project!iid</c>.
    /// </summary>
    public static IReadOnlyList<(string Id, Keepsake Keepsake)> EarnedFromMerged(string workspace, string project, long sinceMs, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return [];
            var earned = new List<(string, Keepsake)>();
            foreach (var mr in doc.RootElement.EnumerateArray())
                if (mr.ValueKind == JsonValueKind.Object
                    && mr.TryGetProperty("iid", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt64(out var iid)
                    && mr.TryGetProperty("merged_at", out var m) && m.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(m.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var at)
                    && at.ToUnixTimeMilliseconds() > sinceMs)
                    earned.Add(($"gitlab:{project}!{iid}", new Keepsake { Workspace = workspace, At = at.ToUnixTimeMilliseconds() }));
            return earned;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<(string Id, Keepsake Keepsake)>> EarnedAsync(string workspace, string where, long sinceMs, Func<string, Task<(int Code, string Output)?>> shell) =>
        IsValid(where) && await shell(MergedLine(where)).ConfigureAwait(false) is { Code: 0, Output: var printed }
            ? EarnedFromMerged(workspace, where, sinceMs, printed)
            : [];

    public const string Name = "gitlab";

    public string Kind => Name;

    public string Title => "GitLab";

    public string Tool => "glab";

    /// <summary><c>group/project</c>, subgroups allowed (<c>group/sub/project</c>), in GitLab's own path letters only.</summary>
    public bool IsValid(string where) => Project().IsMatch(where);

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.-]{0,254}(?:/[A-Za-z0-9_][A-Za-z0-9_.-]{0,254}){1,20}$")]
    private static partial Regex Project();

    public string Line(string project) =>
        IsValid(project)
            ? $"glab issue list --repo {project} --all --per-page {GitHubQuestSource.Limit} --output json"
            : throw new ArgumentException("not group/project", nameof(project));

    public TrackerRead Parse(string printed) => QuestSourceReading.Issues(printed, "iid", "closed");
}

/// <summary>
/// Gitea's (and Forgejo's) issues, read with <c>tea</c> and its default login: <c>index</c>, <c>title</c>, <c>state</c>
/// <c>open</c> or <c>closed</c> (tea may write the index as text; both read). Not yet run against a real <c>tea</c>:
/// read from its documentation.
/// </summary>
public sealed partial class GiteaQuestSource : IQuestSource
{
    public const string Name = "gitea";

    public string Kind => Name;

    public string Title => "Gitea";

    public string Tool => "tea";

    /// <summary><c>owner/name</c> in Gitea's own letters only.</summary>
    public bool IsValid(string where) => Repository().IsMatch(where);

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.-]{0,39}/[A-Za-z0-9_.-]{1,100}$")]
    private static partial Regex Repository();

    public string Line(string repository) =>
        IsValid(repository)
            ? $"tea issues list --repo {repository} --state all --limit {GitHubQuestSource.Limit} --fields index,title,state --output json"
            : throw new ArgumentException("not owner/name", nameof(repository));

    public TrackerRead Parse(string printed) => QuestSourceReading.Issues(printed, "index", "closed");
}

/// <summary>
/// Jira's issues in a project, read with <c>jira</c> (jira-cli, set up on that computer with its server and login) and
/// its raw API answer. Done is the status's category <c>done</c> (G13: Jira's done is a category, never a status name).
/// Not yet run against a real <c>jira</c>: read from its documentation and Jira's search API.
/// </summary>
public sealed partial class JiraQuestSource : IQuestSource
{
    public const string Name = "jira";

    public string Kind => Name;

    public string Title => "Jira";

    public string Tool => "jira";

    /// <summary>A project key: a capital letter, then capitals, digits or <c>_</c> (Jira's own rule), at most 20.</summary>
    public bool IsValid(string where) => Key().IsMatch(where);

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]{1,19}$")]
    private static partial Regex Key();

    public string Line(string key) =>
        IsValid(key)
            ? $"jira issue list --project {key} --paginate 0:{GitHubQuestSource.Limit} --raw"
            : throw new ArgumentException("not a project key", nameof(key));

    /// <summary>
    /// Jira's search answer (<c>{"issues": [...]}</c>, or the list alone): each issue's <c>key</c> (<c>PEG-12</c>), its
    /// <c>fields.summary</c>, done when <c>fields.status.statusCategory.key</c> is <c>done</c>. Open first, then done,
    /// each in the order Jira gave.
    /// </summary>
    public TrackerRead Parse(string printed)
    {
        try
        {
            using var doc = JsonDocument.Parse(printed);
            var issues = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement
                : doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("issues", out var list) && list.ValueKind == JsonValueKind.Array ? list
                : default;
            if (issues.ValueKind != JsonValueKind.Array)
                return new([], "unread");
            var quests = new List<TrackerQuest>();
            foreach (var issue in issues.EnumerateArray())
            {
                if (issue.ValueKind != JsonValueKind.Object || !issue.TryGetProperty("key", out var k) || k.ValueKind != JsonValueKind.String
                    || !issue.TryGetProperty("fields", out var f) || f.ValueKind != JsonValueKind.Object
                    || !f.TryGetProperty("summary", out var s) || s.ValueKind != JsonValueKind.String)
                    continue;
                var done = f.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.Object
                    && status.TryGetProperty("statusCategory", out var category) && category.ValueKind == JsonValueKind.Object
                    && category.TryGetProperty("key", out var c) && c.ValueKind == JsonValueKind.String && c.GetString() == "done";
                quests.Add(new TrackerQuest(k.GetString()!, s.GetString()!, done));
            }
            return new([.. quests.Where(q => !q.Done), .. quests.Where(q => q.Done)]);
        }
        catch (JsonException)
        {
            return new([], "unread");
        }
    }
}

/// <summary>
/// Azure DevOps work items in a project, read with <c>az boards query</c> (the Azure CLI's devops extension, signed in on
/// that computer): <c>organization/project</c>, the thirty last changed. Its output has each item's state but not the
/// state's category, so done is the states the standard processes count as completed: Done (Basic, Scrum), Closed
/// (Agile, CMMI) and Removed. Not yet run against a real <c>az</c>: read from its documentation.
/// </summary>
public sealed partial class AzureDevOpsQuestSource : IQuestSource
{
    public const string Name = "azuredevops";

    /// <summary>The states counted as done (G13's mapping, per process).</summary>
    public static readonly IReadOnlySet<string> DoneStates = new HashSet<string>(["Done", "Closed", "Removed"], StringComparer.OrdinalIgnoreCase);

    public string Kind => Name;

    public string Title => "Azure DevOps";

    public string Tool => "az";

    /// <summary><c>organization/project</c>, letters, digits, <c>.</c>, <c>_</c> and <c>-</c> only (no spaces: they would need quoting in every shell).</summary>
    public bool IsValid(string where) => Place().IsMatch(where);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9-]{0,49}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}$")]
    private static partial Regex Place();

    public string Line(string where)
    {
        if (!IsValid(where))
            throw new ArgumentException("not organization/project", nameof(where));
        var (organization, project) = (where[..where.IndexOf('/')], where[(where.IndexOf('/') + 1)..]);
        return $"az boards query --organization https://dev.azure.com/{organization} --project {project} --output json "
            + $"--wiql \"SELECT TOP {GitHubQuestSource.Limit} [System.Id], [System.Title], [System.State] FROM WorkItems WHERE [System.TeamProject] = '{project}' ORDER BY [System.ChangedDate] DESC\"";
    }

    /// <summary>
    /// What <c>az boards query</c> printed: a list of work items, each with <c>fields</c> holding <c>System.Id</c>,
    /// <c>System.Title</c> and <c>System.State</c>. Open first, then done, each in the order given.
    /// </summary>
    public TrackerRead Parse(string printed)
    {
        try
        {
            using var doc = JsonDocument.Parse(printed);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return new([], "unread");
            var quests = new List<TrackerQuest>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("fields", out var f) || f.ValueKind != JsonValueKind.Object
                    || !f.TryGetProperty("System.Id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var number)
                    || !f.TryGetProperty("System.Title", out var t) || t.ValueKind != JsonValueKind.String)
                    continue;
                var done = f.TryGetProperty("System.State", out var s) && s.ValueKind == JsonValueKind.String && DoneStates.Contains(s.GetString()!);
                quests.Add(new TrackerQuest($"#{number}", t.GetString()!, done));
            }
            return new([.. quests.Where(q => !q.Done), .. quests.Where(q => q.Done)]);
        }
        catch (JsonException)
        {
            return new([], "unread");
        }
    }
}

/// <summary>The trackers this build reads, by the word the flock keeps.</summary>
public static class QuestSources
{
    public static IReadOnlyList<IQuestSource> All { get; } =
        [new GitHubQuestSource(), new GitLabQuestSource(), new GiteaQuestSource(), new JiraQuestSource(), new AzureDevOpsQuestSource()];

    /// <summary>The source for <paramref name="kind"/>; null for one this build does not know (kept, not read).</summary>
    public static IQuestSource? Of(string? kind) => All.FirstOrDefault(s => s.Kind == kind);
}
