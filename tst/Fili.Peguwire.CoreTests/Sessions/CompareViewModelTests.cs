using Fili.Peguwire.Agents;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

/// <summary>The *Agents* window as shown (design 25): its cells, its order, and its project names.</summary>
public sealed class CompareViewModelTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(100_000_000_000);

    static ArchivedEntry E(string agent, string session, int turns, string? project = null, string core = "c1", long start = 1, long ctx = 0)
    {
        var end = Now.ToUnixTimeMilliseconds() - (long)TimeSpan.FromDays(1).TotalMilliseconds;
        return new(core, new HistoryEntry
        {
            Agent = agent, Session = session, Turns = turns, Start = start, End = end, Project = project,
            CtxSum = ctx > 0 ? ctx * turns : null, CtxTurns = ctx > 0 ? turns : null,
        });
    }

    static IEnumerable<ArchivedEntry> Five(string agent, int turns, string? project = null, long start = 1, long ctx = 0) =>
        Enumerable.Range(0, 5).Select(i => E(agent, $"{agent}{project}{i}", turns, project, start: start + i, ctx: ctx));

    static CompareViewModel Vm(IEnumerable<ArchivedEntry> entries, Dictionary<string, string>? names = null, Action<string, string?>? save = null) =>
        new([.. entries], [("c1", "This computer")], names ?? [], save, Now) { Tab = (int)CompareViewModel.Tabs.Agents };

    [Fact]
    public void Rows_are_in_name_order_until_a_heading_sorts_them_and_a_third_click_puts_name_order_back()
    {
        var vm = Vm([.. Five("opencode", 30), .. Five("claude", 10), .. Five("codex", 20)]);
        string[] Agents() => [.. vm.Table.Rows.Select(r => r.Cells[0].Text)];
        var turns = 2; // agent, sessions, then turns per session

        Assert.Equal(["claude", "codex", "opencode"], Agents());
        vm.SortBy(turns);
        Assert.Equal(["claude", "codex", "opencode"], Agents());
        vm.SortBy(turns);
        Assert.Equal(["opencode", "codex", "claude"], Agents());
        Assert.Equal((turns, true), vm.Sorted);
        vm.SortBy(turns);
        Assert.Null(vm.Sorted);
        Assert.Equal(["claude", "codex", "opencode"], Agents());
    }

    [Fact]
    public void A_column_sorted_keeps_too_few_and_not_reported_last_either_way()
    {
        var vm = Vm([.. Five("claude", 10), E("codex", "x", 99), .. Five("gemini", 20)]);
        var turns = 2;

        vm.SortBy(turns);
        Assert.Equal(["claude", "gemini", "codex"], vm.Table.Rows.Select(r => r.Cells[0].Text));
        vm.SortBy(turns);
        Assert.Equal(["gemini", "claude", "codex"], vm.Table.Rows.Select(r => r.Cells[0].Text));
    }

    [Fact]
    public void A_cell_shows_its_median_in_its_unit_and_says_in_full_what_it_is()
    {
        var vm = Vm([.. Five("claude", 10, ctx: 84_000)]);
        var ctx = vm.Table.Rows.Single().Cells[2 + AgentStats.SessionMeasures.ToList().IndexOf(Measure.CtxPerRequest)];

        Assert.Equal("84k", ctx.Text);
        Assert.Equal("Median 84k; middle half 84k to 84k; from 5 sessions", ctx.Tip);
        Assert.Equal("45s", CompareViewModel.Value(Measure.ActivePerTurn, 45_000));
        Assert.Equal("3m", CompareViewModel.Value(Measure.ActivePerTurn, 200_000));
        Assert.Equal("US$0.034", CompareViewModel.Value(Measure.CostPerTurn, 0.0341));
        Assert.Equal("Not reported", CompareViewModel.Cell(new Stat(StatKind.NotReported, 0), Measure.CostPerTurn).Tip);
        Assert.Equal("", CompareViewModel.Cell(new Stat(StatKind.NotReported, 0), Measure.CostPerTurn).Text); // drawn as an X
        Assert.Equal("too few (3)", CompareViewModel.Cell(new Stat(StatKind.TooFew, 3), Measure.Turns).Text);
    }

    [Fact]
    public void An_unnamed_project_is_numbered_by_when_it_began_and_a_name_given_is_kept_and_can_be_taken_back()
    {
        var saved = new Dictionary<string, string?>();
        var vm = Vm([.. Five("claude", 10, "late", start: 50), .. Five("claude", 10, "early", start: 1)], save: (k, n) => saved[k] = n);
        vm.Tab = (int)CompareViewModel.Tabs.Projects;

        Assert.Equal(["Project 1", "Project 2"], vm.Table.Rows.Select(r => r.Cells[0].Text));
        Assert.Equal("Project 2", vm.ProjectName("c1", "late"));

        var late = vm.Table.Rows.Single(r => r.Source.Project == ("c1", "late")).Source;
        vm.Rename(late, "  api  ");
        Assert.Equal(["api", "Project 1"], vm.Table.Rows.Select(r => r.Cells[0].Text));
        Assert.Equal("api", saved["c1/late"]);

        vm.Rename(vm.Table.Rows[0].Source, " ");
        Assert.Null(saved["c1/late"]);
        Assert.Equal("Project 2", vm.ProjectName("c1", "late"));
    }

    [Fact]
    public void Each_agent_has_its_own_colour_in_every_tab_and_only_an_agent_s_name_has_one()
    {
        string[] known = ["claude", "codex", "gemini", "opencode", "copilot"];
        Assert.Equal(known.Length, known.Select(CompareViewModel.AgentAccent).Distinct().Count());
        Assert.Equal(CompareViewModel.AgentAccent("aider"), CompareViewModel.AgentAccent("aider")); // the same every time
        Assert.InRange(CompareViewModel.AgentAccent("aider"), 0, 5);

        var vm = Vm([.. Five("codex", 10, "p"), .. Five("claude", 10, "p")]);
        int? AccentOf(string agent) => vm.Table.Rows.SelectMany(r => r.Cells).Single(c => c.Text == agent).Accent;
        var onAgents = (AccentOf("claude"), AccentOf("codex"));
        vm.Tab = (int)CompareViewModel.Tabs.Projects;
        Assert.Equal(onAgents, (AccentOf("claude"), AccentOf("codex")));
        Assert.Equal((CompareViewModel.AgentAccent("claude"), CompareViewModel.AgentAccent("codex")), onAgents);
        // A project's name and every number stay uncoloured.
        Assert.All(vm.Table.Rows, r => Assert.Equal(1, r.Cells.Count(c => c.Accent is not null)));
    }

    [Fact]
    public void The_fresh_starts_tab_says_how_many_it_has_and_another_tab_says_when_there_is_nothing()
    {
        var vm = Vm([]);
        Assert.Equal("No finished agent sessions in this period yet.", vm.Notice);

        vm.Tab = (int)CompareViewModel.Tabs.Fresh;
        Assert.Equal("0 fresh starts on record. A value needs 5 per agent.", vm.Notice);
    }
}

/// <summary>Project names from this computer's folders (design 25 Q1): matched by id, never reversed, never a path.</summary>
public sealed class ProjectNamesTests
{
    static readonly byte[] Salt = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];

    [Fact]
    public void A_folder_worked_in_here_names_its_project_by_its_last_name_and_never_over_a_name_kept()
    {
        var api = ProjectId.Of(@"C:\src\Api", Salt, windows: true);
        var web = ProjectId.Of(@"C:\src\Web", Salt, windows: true);

        var learnt = ProjectNames.Learn("c1", Salt, [@"C:\src\Api\", @"c:/src/api", @"C:\src\Web", null, ""], windows: true,
            new Dictionary<string, string> { [$"c1/{web}"] = "front end" });

        Assert.Equal(new Dictionary<string, string> { [$"c1/{api}"] = "Api" }, learnt);
    }

    [Theory]
    [InlineData(@"C:\src\app\", true, "app")]
    [InlineData(@"C:\", true, @"C:\")]
    [InlineData("/home/me/app", false, "app")]
    [InlineData("/", false, "/")]
    public void A_folder_s_last_name(string folder, bool windows, string name) =>
        Assert.Equal(name, ProjectNames.LastName(folder, windows));

    [Fact]
    public void The_salt_is_looked_for_beside_the_reporter_as_setup_put_it()
    {
        Assert.Equal(@"D:\Local\Peguwire\bin\project.salt", ProjectNames.LocalSaltFile(true, v => v == "LOCALAPPDATA" ? @"D:\Local" : null));
        Assert.EndsWith("/data/peguwire/bin/project.salt", ProjectNames.LocalSaltFile(false, v => v == "XDG_DATA_HOME" ? "/data" : null));
    }
}
