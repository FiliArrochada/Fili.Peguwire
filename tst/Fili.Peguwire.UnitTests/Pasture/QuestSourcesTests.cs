using System.Text.Json;
using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>Tracker quests (design 23 G13): GitHub's issues read with gh on the workspace's computer, done as GitHub says.</summary>
public class QuestSourcesTests
{
    readonly GitHubQuestSource _github = new();

    [Theory]
    [InlineData("FiliArrochada/peguwire", true)]
    [InlineData("a/b.c-d_e", true)]
    [InlineData("owner", false)]
    [InlineData("owner/name/extra", false)]
    [InlineData("owner/name; rm -rf ~", false)]
    [InlineData("owner/$(whoami)", false)]
    [InlineData("owner/name && calc", false)]
    [InlineData("owner/\"name\"", false)]
    [InlineData("-owner/name", false)] // never read as a flag
    [InlineData("", false)]
    public void Only_owner_and_name_in_GitHubs_own_letters_reach_the_command_line(string where, bool valid)
    {
        Assert.Equal(valid, _github.IsValid(where));
        if (valid)
            Assert.Equal($"gh issue list --repo {where} --state all --limit {GitHubQuestSource.Limit} --json number,title,state", _github.Line(where));
        else
            Assert.Throws<ArgumentException>(() => _github.Line(where));
    }

    [Fact]
    public void Issues_read_open_first_newest_first_and_closed_ones_are_done()
    {
        var read = GitHubQuestSource.Parse("""
            [{"number":3,"title":"Old open","state":"OPEN"},{"number":9,"title":"Fixed","state":"CLOSED"},
             {"number":7,"title":"New open","state":"OPEN"},{"number":"x","title":"Broken"},{"title":"No number"}]
            """);

        Assert.Null(read.Problem);
        Assert.Equal(["#7", "#3", "#9"], read.Quests.Select(q => q.Id));
        Assert.Equal([false, false, true], read.Quests.Select(q => q.Done));
        Assert.Equal("New open", read.Quests[0].Title);
    }

    [Theory]
    [InlineData("group/project", true)]
    [InlineData("group/sub/project", true)]
    [InlineData("g_1/my.project-2", true)]
    [InlineData("project", false)]
    [InlineData("group/project; calc", false)]
    [InlineData("group/$(id)", false)]
    [InlineData("-group/project", false)]
    [InlineData("group//project", false)]
    public void GitLab_takes_a_group_and_project_with_subgroups_and_nothing_a_shell_reads(string where, bool valid)
    {
        var gitlab = new GitLabQuestSource();

        Assert.Equal(valid, gitlab.IsValid(where));
        if (valid)
            Assert.Equal($"glab issue list --repo {where} --all --per-page 30 --output json", gitlab.Line(where));
    }

    [Theory]
    [InlineData("owner/name", true)]
    [InlineData("owner/name/more", false)]
    [InlineData("owner/na me", false)]
    [InlineData("owner/name|calc", false)]
    public void Gitea_takes_an_owner_and_name_only(string where, bool valid)
    {
        var gitea = new GiteaQuestSource();

        Assert.Equal(valid, gitea.IsValid(where));
        if (valid)
            Assert.Equal($"tea issues list --repo {where} --state all --limit 30 --fields index,title,state --output json", gitea.Line(where));
    }

    [Fact]
    public void GitLab_and_Gitea_issues_read_with_their_own_numbers_and_closed_words()
    {
        var gitlab = new GitLabQuestSource().Parse("""[{"id":901,"iid":5,"title":"Open one","state":"opened"},{"id":902,"iid":8,"title":"Shut one","state":"closed"}]""");
        var gitea = new GiteaQuestSource().Parse("""[{"index":"3","title":"Open","state":"open"},{"index":"11","title":"Shut","state":"closed"}]""");

        Assert.Equal([("#5", false), ("#8", true)], gitlab.Quests.Select(q => (q.Id, q.Done))); // the project's own number, not the global id
        Assert.Equal([("#3", false), ("#11", true)], gitea.Quests.Select(q => (q.Id, q.Done))); // a number written as text reads too
        Assert.Equal(["github", "gitlab", "gitea", "jira", "azuredevops"], QuestSources.All.Select(s => s.Kind)); // frozen words
    }

    [Fact]
    public void Merged_pull_requests_earn_a_keepsake_each_once_and_only_after_following_began()
    {
        // gh 2.x's own output for the merged line (2026-12-01).
        var merged = GitHubQuestSource.ParseMerged("""
            [{"mergedAt":"2026-11-26T19:38:30Z","number":15175,"title":"Add WordPress Studio support to `gh skill`"},{"mergedAt":"2026-11-26T16:03:43Z","number":15173,"title":"chore(deps): Bump github.com/sigstore/sigstore-go from 1.4.0 to 1.4.1"},{"number":1,"title":"No merge time"}]
            """);
        Assert.Equal([15175L, 15173L], merged.Select(m => m.Number));
        Assert.Equal(DateTimeOffset.Parse("2026-11-26T19:38:30Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds(), merged[0].MergedMs);
        Assert.Equal($"gh pr list --repo cli/cli --state merged --limit 30 --json number,title,mergedAt", _github.MergedLine("cli/cli"));
        Assert.Empty(GitHubQuestSource.ParseMerged("oops"));

        // Followed between the two merges: only the later one earns.
        var since = DateTimeOffset.Parse("2026-11-26T18:00:00Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds();
        var earned = GitHubQuestSource.Earned("w-a", "cli/cli", since, merged).ToList();
        Assert.Equal(["github:cli/cli#pr15175"], earned.Select(e => e.Id));

        var flock = FlockDocument.Empty.WithKeepsakes(earned);
        Assert.Equal(1, flock.KeepsakesOf("w-a"));
        Assert.Same(flock, flock.WithKeepsakes(earned)); // once, ever
        Assert.Equal(0, flock.KeepsakesOf("w-b"));
        Assert.Equal(merged[0].MergedMs, FlockDocument.Parse(flock.ToJson()).Keepsakes!["github:cli/cli#pr15175"].At);
        Assert.DoesNotContain("WordPress", flock.ToJson().GetRawText()); // no title kept: an agent may have written it
        Assert.Equal(since, FlockDocument.Parse(FlockDocument.Empty.WithQuestSource("w-a", "github", "cli/cli", since).ToJson()).QuestSourceOf("w-a")!.Since);
    }

    [Fact]
    public void Green_CI_on_a_released_tag_earns_one_keepsake_per_tag_after_following_began()
    {
        // gh 2.x's own output on a public project (2026-12-01): its releases, and its release workflow's runs, the tag's
        // push run carrying the tag's name as its branch.
        var tags = GitHubQuestSource.ParseReleaseTags("""[{"publishedAt":"2026-11-22T22:59:48Z","tagName":"16.0.0"},{"publishedAt":"2026-07-15T16:26:10Z","tagName":"15.2.0"}]""");
        var runs = GitHubQuestSource.ParseGreenRuns("""
            [{"conclusion":"success","createdAt":"2026-11-22T22:55:06Z","databaseId":45080355946,"event":"push","headBranch":"16.0.0"},
             {"createdAt":"2026-11-22T23:01:00Z","databaseId":45080355999,"headBranch":"16.0.0"},
             {"createdAt":"2026-11-26T19:38:33Z","databaseId":45885155288,"headBranch":"trunk"},
             {"createdAt":"2026-01-01T00:00:00Z","databaseId":1,"headBranch":"15.2.0"}]
            """);
        Assert.Equal(["15.2.0", "16.0.0"], tags.Order());
        Assert.Equal(4, runs.Count);
        Assert.Equal("gh release list --repo o/n --limit 30 --json tagName,publishedAt", _github.ReleasesLine("o/n"));
        Assert.Equal("gh run list --repo o/n --event push --status success --limit 100 --json databaseId,headBranch,createdAt", _github.GreenRunsLine("o/n"));

        var since = DateTimeOffset.Parse("2026-06-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds();
        var earned = GitHubQuestSource.EarnedFromTags("w", "BurntSushi/ripgrep", since, tags, runs).ToList();

        // 16.0.0 once for its two green runs; trunk is a branch; 15.2.0's run was before following.
        Assert.Equal(["github:BurntSushi/ripgrep#tag:16.0.0"], earned.Select(e => e.Id));
        Assert.Equal(DateTimeOffset.Parse("2026-11-22T22:55:06Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds(), earned[0].Keepsake.At);
        Assert.Empty(GitHubQuestSource.ParseReleaseTags("nope"));
        Assert.Empty(GitHubQuestSource.ParseGreenRuns("""{"message":"Not Found"}"""));
    }

    [Theory]
    [InlineData("PEG", true)]
    [InlineData("AB_12", true)]
    [InlineData("peg", false)]
    [InlineData("P", false)]
    [InlineData("PEG; calc", false)]
    [InlineData("PEG-1", false)]
    public void Jira_takes_a_project_key_and_its_done_is_the_status_category(string key, bool valid)
    {
        var jira = new JiraQuestSource();

        Assert.Equal(valid, jira.IsValid(key));
        if (!valid)
            return;
        Assert.Equal($"jira issue list --project {key} --paginate 0:30 --raw", jira.Line(key));
        // Jira's search answer: a status named "Shipped" is done only because its category is.
        var read = jira.Parse("""
            {"issues":[
              {"key":"PEG-3","fields":{"summary":"Shipped one","status":{"name":"Shipped","statusCategory":{"key":"done"}}}},
              {"key":"PEG-7","fields":{"summary":"In review","status":{"name":"Done-ish","statusCategory":{"key":"indeterminate"}}}},
              {"key":"PEG-9","fields":{"summary":"New one","status":{"statusCategory":{"key":"new"}}}},
              {"key":"PEG-10","fields":{}}]}
            """);
        Assert.Equal([("PEG-7", false), ("PEG-9", false), ("PEG-3", true)], read.Quests.Select(q => (q.Id, q.Done)));
        Assert.NotNull(jira.Parse("""{"errorMessages":["no"]}""").Problem);
    }

    [Theory]
    [InlineData("contoso/Fabrikam", true)]
    [InlineData("contoso/My.Project_2", true)]
    [InlineData("contoso", false)]
    [InlineData("contoso/My Project", false)] // a space would need quoting in every shell
    [InlineData("contoso/x' OR 1=1", false)]
    [InlineData("contoso/x\"", false)]
    public void Azure_DevOps_takes_an_organization_and_project_and_counts_completed_states_as_done(string where, bool valid)
    {
        var azure = new AzureDevOpsQuestSource();

        Assert.Equal(valid, azure.IsValid(where));
        if (!valid)
            return;
        var project = where.Split('/')[1];
        Assert.Equal($"az boards query --organization https://dev.azure.com/contoso --project {project} --output json "
            + $"--wiql \"SELECT TOP 30 [System.Id], [System.Title], [System.State] FROM WorkItems WHERE [System.TeamProject] = '{project}' ORDER BY [System.ChangedDate] DESC\"", azure.Line(where));
        var read = azure.Parse("""
            [{"id":5,"fields":{"System.Id":5,"System.Title":"Active one","System.State":"Active"}},
             {"id":6,"fields":{"System.Id":6,"System.Title":"Closed one","System.State":"Closed"}},
             {"id":7,"fields":{"System.Id":7,"System.Title":"Scrum done","System.State":"Done"}},
             {"id":8,"fields":{"System.Id":8,"System.Title":"Resolved, not closed","System.State":"Resolved"}}]
            """);
        Assert.Equal([("#5", false), ("#8", false), ("#6", true), ("#7", true)], read.Quests.Select(q => (q.Id, q.Done)));
    }

    [Fact]
    public void GitLab_merge_requests_merged_after_following_earn_keepsakes()
    {
        var gitlab = new GitLabQuestSource();
        var since = DateTimeOffset.Parse("2026-06-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds();

        var earned = GitLabQuestSource.EarnedFromMerged("w", "group/project", since, """
            [{"id":100,"iid":4,"merged_at":"2026-11-01T10:00:00.000Z","state":"merged"},
             {"id":101,"iid":2,"merged_at":"2026-01-01T10:00:00.000Z","state":"merged"},
             {"id":102,"iid":5,"merged_at":null,"state":"opened"}]
            """);

        Assert.Equal(["gitlab:group/project!4"], earned.Select(e => e.Id));
        Assert.Equal("glab mr list --repo group/project --merged --per-page 30 --output json", gitlab.MergedLine("group/project"));
        Assert.Empty(GitLabQuestSource.EarnedFromMerged("w", "group/project", since, "nope"));
    }

    [Fact]
    public void Keepsakes_are_capped_the_oldest_going_first()
    {
        var flock = FlockDocument.Empty.WithKeepsakes(Enumerable.Range(0, FlockDocument.KeepsakesKept + 1)
            .Select(i => ($"e{i}", new Keepsake { Workspace = "w", At = i })));

        Assert.Equal(FlockDocument.KeepsakesKept, flock.Keepsakes!.Count);
        Assert.DoesNotContain("e0", flock.Keepsakes.Keys);
    }

    [Fact]
    public void What_the_real_gh_printed_reads_as_quests()
    {
        // gh 2.x's own output for this line on a public repository (2026-12-01), keys in its order, one closed issue added.
        var read = GitHubQuestSource.Parse("""
            [{"number":15197,"state":"OPEN","title":"Use the OS proxy settings (system proxy, PAC, WPAD) and support proxy authentication"},{"number":15188,"state":"OPEN","title":"`gh search prs --locked=false` silently ignores the requested search filter"},{"number":15184,"state":"CLOSED","title":"Report bug"}]
            """);

        Assert.Equal(["#15197", "#15188", "#15184"], read.Quests.Select(q => q.Id));
        Assert.Equal([false, false, true], read.Quests.Select(q => q.Done));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"message":"Not Found"}""")]
    public void Anything_but_the_list_reads_as_none_with_a_problem(string printed)
    {
        var read = GitHubQuestSource.Parse(printed);

        Assert.Empty(read.Quests);
        Assert.NotNull(read.Problem);
    }

    [Fact]
    public async Task A_failed_gh_or_a_bad_repository_is_a_problem_and_a_bad_one_never_runs()
    {
        var ran = new List<string>();
        Task<(int, string)?> Fails(string line)
        {
            ran.Add(line);
            return Task.FromResult<(int, string)?>((1, "gh: not logged in"));
        }

        Assert.NotNull((await _github.ReadAsync("owner/name", Fails)).Problem);
        Assert.NotNull((await _github.ReadAsync("owner/name", _ => Task.FromResult<(int, string)?>(null))).Problem);
        Assert.NotNull((await _github.ReadAsync("bad; echo", Fails)).Problem);
        Assert.Single(ran); // the bad one was never run
        Assert.Same(_github.Kind, QuestSources.Of("github")?.Kind);
        Assert.Null(QuestSources.Of("redmine")); // kept, not read, by this build
    }

    [Fact]
    public void A_workspace_follows_one_tracker_kept_in_the_flock_and_stops()
    {
        var flock = FlockDocument.Empty;

        var following = flock.WithQuestSource("w-a", "github", " owner/name ");
        var read = FlockDocument.Parse(following.ToJson());

        Assert.Equal(("github", "owner/name"), (read.QuestSourceOf("w-a")!.Kind, read.QuestSourceOf("w-a")!.Where));
        Assert.Null(read.QuestSourceOf("w-b"));
        Assert.NotEqual(flock, following);
        Assert.Same(following, following.WithQuestSource("w-a", "github", "owner/name"));
        Assert.Null(following.WithQuestSource("w-a", null, null).QuestSources); // none left: no field
        Assert.Same(flock, flock.WithQuestSource("w-a", null, null));
        var unknown = FlockDocument.Parse(JsonDocument.Parse("""{"v":1,"questSources":{"w":{"kind":"jira","where":"PEG"}}}""").RootElement);
        Assert.Equal("jira", unknown.WithName("x", "y").QuestSourceOf("w")!.Kind);
    }
}
