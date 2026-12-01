using Fili.Peguwire.Pasture;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's paddocks and sheep, built from the sidebar's tree.</summary>
public class PastureViewModelTests
{
    static Terminal Agent(string address, string? status = "working", string? workspace = null, bool pinned = false)
    {
        var t = TerminalDisplayRulesTests.T(address, status, reported: true, pinned: pinned);
        return workspace is null ? t : t with
        {
            Labels = new Dictionary<string, string>(t.Labels) { [WorkspaceDocument.WorkspaceLabel] = workspace },
        };
    }

    static readonly WorkspaceDocument TwoWorkspaces =
        WorkspaceDocument.Empty.AddWorkspace("w-a", "Api", "t-a").AddWorkspace("w-b", "Web", "t-b");

    sealed class Field
    {
        public readonly WorkspaceTreeViewModel Tree = new();
        public readonly PastureViewModel Pasture = new();
        public readonly Dictionary<string, TerminalItemViewModel> Items = [];

        public void Show(WorkspaceDocument document, params Terminal[] terminals)
        {
            var rows = terminals.Select(t =>
            {
                if (Items.TryGetValue(t.Address, out var row))
                    row.Update(t);
                else
                    Items[t.Address] = row = new TerminalItemViewModel(t);
                return row;
            }).ToList();
            Tree.Sync(document, rows, null);
            Pasture.Sync([(null, Tree)]);
        }

        public PaddockViewModel Paddock(string? workspace) => Pasture.Paddocks.Single(p => p.WorkspaceId == workspace);

        public int SpotOf(string address) => Pasture.Paddocks.SelectMany(p => p.Sheep).Single(s => s.Item.Address == address).Spot;
    }

    [Fact]
    public void Each_workspace_is_a_paddock_in_document_order_then_the_hillside()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-b"), Agent("t2", workspace: "w-a"), Agent("t3"));

        Assert.Equal(["w-a", "w-b", null], field.Pasture.Paddocks.Select(p => p.WorkspaceId));
        Assert.Equal(["Api", "Web"], field.Pasture.Paddocks.Take(2).Select(p => p.Name));
        Assert.True(field.Paddock(null).IsHillside);
        Assert.Null(field.Paddock(null).Accent); // the hillside marks no sheep
        Assert.NotNull(field.Paddock("w-a").Accent);
    }

    [Fact]
    public void A_plain_shell_is_no_sheep_and_an_empty_hillside_is_not_shown()
    {
        var field = new Field();
        var shell = TerminalDisplayRulesTests.T("t9"); // never reported

        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), shell);

        Assert.DoesNotContain(field.Pasture.Paddocks, p => p.IsHillside);
        Assert.Single(field.Paddock("w-a").Sheep);
        Assert.False(field.Paddock("w-b").HasSheep); // an empty workspace stays, as an empty paddock
    }

    [Fact]
    public void Each_sheep_takes_its_state_pose_and_picture()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Agent("t1", "working", "w-a"), Agent("t2", "blocked", "w-a"), Agent("t3", "idle", "w-a"));

        var sheep = field.Paddock("w-a").Sheep.ToDictionary(s => s.Item.Address);
        Assert.Same(PastureArt.Grazing, sheep["t1"].Pose);
        Assert.Same(PastureArt.Calling, sheep["t2"].Pose);
        Assert.Same(PastureArt.Standing, sheep["t3"].Pose);
        Assert.Same(Icons.StateArt.NeedsYou, sheep["t2"].Bubble);
        Assert.EndsWith(", Api", sheep["t3"].AccessibleName); // its row's words, then its paddock
        Assert.EndsWith($", Api, {Localization.Texts.Tr.Pasture_DogBeside}", sheep["t2"].AccessibleName); // then the dog, beside the one waiting
    }

    [Fact]
    public void Sheep_keep_their_spots_when_their_state_or_pin_changes()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), Agent("t2", workspace: "w-a"), Agent("t3", workspace: "w-a"));
        Assert.Equal([0, 1, 2], new[] { "t1", "t2", "t3" }.Select(field.SpotOf));

        // Pinning t3 moves it to the top of the sidebar; in the field it stays where it stood.
        field.Show(TwoWorkspaces, Agent("t3", "blocked", "w-a", pinned: true), Agent("t1", workspace: "w-a"), Agent("t2", workspace: "w-a"));

        Assert.Equal([0, 1, 2], new[] { "t1", "t2", "t3" }.Select(field.SpotOf));
    }

    [Fact]
    public void A_newcomer_takes_the_lowest_free_spot_left_by_one_that_went()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), Agent("t2", workspace: "w-a"), Agent("t3", workspace: "w-a"));

        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), Agent("t3", workspace: "w-a"), Agent("t4", workspace: "w-a"));

        Assert.Equal(1, field.SpotOf("t4"));
        Assert.Equal(["t1", "t4", "t3"], field.Paddock("w-a").Sheep.Select(s => s.Item.Address)); // spot order
    }

    [Fact]
    public void A_sheep_moved_to_another_workspace_takes_a_spot_in_its_new_paddock()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), Agent("t2", workspace: "w-b"));

        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-b"), Agent("t2", workspace: "w-b"));

        Assert.False(field.Paddock("w-a").HasSheep);
        Assert.Equal([0, 1], new[] { "t2", "t1" }.Select(field.SpotOf));
    }

    [Fact]
    public void The_signs_and_the_pasture_count_the_sheep_that_need_you()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Agent("t1", "blocked", "w-a"), Agent("t2", "error", "w-a"), Agent("t3", "blocked"), Agent("t4", "working", "w-b"));

        Assert.Equal(2, field.Paddock("w-a").NeedsYouCount);
        Assert.Equal("Api — 2 need action", field.Paddock("w-a").Header);
        Assert.Equal("Web", field.Paddock("w-b").Header);
        Assert.Equal(3, field.Pasture.NeedsYouCount);
        Assert.True(field.Pasture.HasSheep);
    }

    [Fact]
    public void A_workspace_removed_from_the_document_takes_its_paddock_away()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"));

        field.Show(TwoWorkspaces.RemoveWorkspace("w-b"), Agent("t1", workspace: "w-a"));

        Assert.Equal(["w-a"], field.Pasture.Paddocks.Select(p => p.WorkspaceId));
    }

    [Fact]
    public void A_sheep_has_a_lamb_for_each_terminal_its_agent_started_that_still_runs_and_reports_nothing()
    {
        var field = new Field();
        Terminal[] all =
        [
            Agent("t1", "working", "w-a"),
            TerminalDisplayRulesTests.T("t2"), // started by t1, running, a plain program: a lamb
            TerminalDisplayRulesTests.T("t3") with { State = TerminalStates.Finished }, // started by t1, ended: gone
            Agent("t4", "idle", "w-a"), // started by t1, but an agent: a sheep in its own right
        ];
        field.Show(TwoWorkspaces, all);
        var sheep = SheepOf(field, "t1");
        Assert.Equal(0, sheep.Lambs);

        field.Items["t1"].Started = [field.Items["t2"], field.Items["t3"], field.Items["t4"]];
        field.Show(TwoWorkspaces, all);

        Assert.Equal(1, sheep.Lambs);
        var words = Localization.Texts.Fmt(Localization.Texts.Tr.Pasture_LambOne, 1, field.Items["t2"].Title);
        Assert.Contains(words, sheep.AccessibleName);
        Assert.Contains(words, sheep.Tip);
        Assert.Equal(0, SheepOf(field, "t4").Lambs);

        // Its own terminal ended: resting in the barn, no lambs.
        all[0] = Ended("t1", "w-a");
        field.Show(TwoWorkspaces, all);
        var resting = field.Pasture.Barns.Single().Sheep.Single(s => s.Item.Address == "t1");
        Assert.Equal(0, resting.Lambs);
        Assert.DoesNotContain(words, resting.AccessibleName);
    }

    static Terminal Reporting(string address, double? percent = null, int compactions = 0, bool limited = false)
    {
        var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        var ctx = percent is { } p ? $",\"ctx\":{{\"pct\":{p.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}" : "";
        var stop = limited ? $",\"rateLimitedAt\":{now - 60_000},\"limits\":[{{\"name\":\"5h\",\"minutes\":300,\"pct\":100,\"resetsAt\":{now + 3_600_000}}}]" : "";
        return AgentReportTests.WithReport(Agent(address, "idle", "w-a"), $"{{\"v\":1,\"agent\":\"claude\",\"compactions\":{compactions}{ctx}{stop}}}");
    }

    [Theory]
    [InlineData(null, 0)] // nothing reported: as drawn, never a "zero" look
    [InlineData(10.0, 0)]
    [InlineData(49.9, 0)]
    [InlineData(50.0, 1)]
    [InlineData(79.9, 1)]
    [InlineData(80.0, 2)]
    [InlineData(100.0, 2)]
    public void A_sheep_s_fleece_follows_how_full_its_agent_says_its_context_is(double? percent, int wool)
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Reporting("t1", percent));

        Assert.Equal(wool, SheepOf(field, "t1").Wool);
    }

    [Fact]
    public void A_sheep_is_shorn_when_its_compactions_rise_but_not_for_those_it_had_when_first_seen()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Reporting("t1", 90, compactions: 2));
        var sheep = SheepOf(field, "t1");
        Assert.Equal(0, sheep.Shearings);

        field.Show(TwoWorkspaces, Reporting("t1", 20, compactions: 3));
        Assert.Equal((1, 0), (sheep.Shearings, sheep.Wool)); // shorn, and short after

        field.Show(TwoWorkspaces, Reporting("t1", 25, compactions: 3));
        Assert.Equal(1, sheep.Shearings);
    }

    [Fact]
    public void A_rate_limited_sheep_has_a_trough_and_says_until_when()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Reporting("t1", limited: true), Reporting("t2"));

        var sheep = SheepOf(field, "t1");
        Assert.True(sheep.RateLimited);
        Assert.False(SheepOf(field, "t2").RateLimited);
        Assert.NotEqual("", sheep.Item.RateLimitedText);
        Assert.Contains(sheep.Item.RateLimitedText, sheep.Tip);
        Assert.Contains(sheep.Item.RateLimitedText, sheep.AccessibleName);
    }

    static Terminal Waiting(string address, long? since, string? kind = null, string? workspace = null) =>
        Agent(address, "blocked", workspace) is var t ? t with { StatusMs = since, Status = t.Status! with { Kind = kind } } : null!;

    SheepViewModel SheepOf(Field field, string address) => field.Pasture.Paddocks.SelectMany(p => p.Sheep).Single(s => s.Item.Address == address);

    [Fact]
    public void The_dog_sits_by_the_sheep_that_has_needed_you_longest_in_any_paddock()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Waiting("t1", 3000, workspace: "w-a"), Waiting("t2", 1000, workspace: "w-b"), Agent("t3", "working", "w-a"));

        Assert.Equal("t2", field.Pasture.DogBeside?.Item.Address);
        Assert.Equal([false, true, false], new[] { "t1", "t2", "t3" }.Select(a => SheepOf(field, a).HasDog));
        Assert.EndsWith(Localization.Texts.Tr.Pasture_DogBeside, SheepOf(field, "t2").AccessibleName);
        Assert.EndsWith(Localization.Texts.Tr.Pasture_DogBeside, SheepOf(field, "t2").Tip);
        Assert.DoesNotContain(Localization.Texts.Tr.Pasture_DogBeside, SheepOf(field, "t1").AccessibleName);
    }

    [Fact]
    public void A_wait_of_unknown_length_is_not_taken_for_a_long_one()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Waiting("t1", null), Waiting("t2", 5000));

        Assert.Equal("t2", field.Pasture.DogBeside?.Item.Address);
    }

    [Fact]
    public void The_dog_leaves_once_its_sheep_is_answered_and_is_gone_when_none_waits()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Waiting("t1", 1000), Waiting("t2", 2000));

        field.Show(TwoWorkspaces, Agent("t1", "working"), Waiting("t2", 2000));
        Assert.Equal(("t2", false), (field.Pasture.DogBeside?.Item.Address, SheepOf(field, "t1").HasDog));
        Assert.DoesNotContain(Localization.Texts.Tr.Pasture_DogBeside, SheepOf(field, "t1").AccessibleName);

        field.Show(TwoWorkspaces, Agent("t1", "working"), Agent("t2", "idle"));
        Assert.Null(field.Pasture.DogBeside);
        Assert.DoesNotContain(field.Pasture.Paddocks.SelectMany(p => p.Sheep), s => s.HasDog);
    }

    [Fact]
    public void Only_a_sheep_waiting_to_be_allowed_something_stands_at_the_gate()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Waiting("t1", 1, SheepViewModel.PermissionKind), Waiting("t2", 2, "question"), Waiting("t3", 3), Agent("t4", "working"));

        Assert.Equal([true, false, false, false], new[] { "t1", "t2", "t3", "t4" }.Select(a => SheepOf(field, a).AtGate));
    }

    static Terminal Ended(string address, string? workspace = null) =>
        Agent(address, "done", workspace) with { State = TerminalStates.Finished };

    [Fact]
    public void An_ended_agent_leaves_its_paddock_for_the_barn_and_frees_its_spot()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", workspace: "w-a"), Agent("t2", workspace: "w-a"), Agent("t3"));

        field.Show(TwoWorkspaces, Ended("t1", "w-a"), Agent("t2", workspace: "w-a"), Ended("t3"));

        Assert.Equal(["t2"], field.Paddock("w-a").Sheep.Select(s => s.Item.Address));
        Assert.DoesNotContain(field.Pasture.Paddocks, p => p.IsHillside); // its only sheep went to the barn
        var barn = Assert.Single(field.Pasture.Barns);
        Assert.Equal(["t1", "t3"], barn.Sheep.Select(s => s.Item.Address));
        Assert.All(barn.Sheep, s => Assert.Same(PastureArt.LyingDown, s.Pose)); // resting, never shown dead
        Assert.Equal($"{Localization.Texts.Tr.Pasture_Barn} — {Localization.Texts.Fmt(Localization.Texts.Tr.Pasture_BarnMany, 2)}", barn.Header);

        // Started again (a new terminal, the same sheep): back in a paddock on the lowest free spot, the barn empty.
        field.Show(TwoWorkspaces, Agent("t4", workspace: "w-a"), Agent("t2", workspace: "w-a"));
        Assert.Equal(0, field.SpotOf("t4"));
        Assert.False(barn.HasSheep);
        Assert.Equal(Localization.Texts.Tr.Pasture_Barn, barn.Header);
    }

    [Fact]
    public void A_pasture_whose_agents_all_ended_still_has_sheep_in_its_barn()
    {
        var field = new Field();

        field.Show(TwoWorkspaces, Ended("t1", "w-a"));

        Assert.True(field.Pasture.HasSheep); // not "no agents yet": they are in the barn
        Assert.Equal(0, field.Pasture.NeedsYouCount);
        Assert.Null(field.Pasture.DogBeside); // the dog never goes into the barn
    }

    string? ShepherdAt(Field field) =>
        field.Pasture.Paddocks.SelectMany(p => p.Sheep).Concat(field.Pasture.Barns.SelectMany(b => b.Sheep))
            .Where(s => s.HasShepherd).Select(s => s.Item.Address).SingleOrDefault();

    [Fact]
    public void The_shepherd_stands_by_the_sheep_you_work_with_and_waits_at_the_house_while_you_are_away()
    {
        var field = new Field();
        field.Show(TwoWorkspaces, Agent("t1", "idle", "w-a"), Agent("t2", "working", "w-b"), Ended("t3"));
        Assert.True(field.Pasture.ShepherdHome); // nothing looked at yet

        // The focused pane's terminal: the shepherd stands by its sheep, and only by it.
        field.Pasture.Watch(field.Items["t2"], mainActive: true);
        Assert.Equal(("t2", false), (ShepherdAt(field), field.Pasture.ShepherdHome));
        Assert.Same(SheepOf(field, "t2"), field.Pasture.ShepherdBeside);

        // A card opened in the Pasture wins over the focused pane, the barn's too; closed, back to the pane.
        var resting = field.Pasture.Barns.Single().Sheep.Single();
        field.Pasture.ShowingCard(resting, open: true);
        Assert.Equal("t3", ShepherdAt(field));
        field.Pasture.ShowingCard(resting, open: false);
        Assert.Equal("t2", ShepherdAt(field));

        // No Peguwire window active: at the house. The Pasture's own window counts as one.
        field.Pasture.Watch(field.Items["t2"], mainActive: false);
        Assert.Equal((null, true), (ShepherdAt(field), field.Pasture.ShepherdHome));
        field.Pasture.PastureWindowActive(true);
        Assert.Equal("t2", ShepherdAt(field));
        field.Pasture.PastureWindowActive(false);
        Assert.Null(ShepherdAt(field));

        // A pane whose terminal is no sheep (a plain shell), or none at all: at the house too.
        field.Pasture.Watch(null, mainActive: true);
        Assert.True(field.Pasture.ShepherdHome);

        // It follows the sheep through a refresh, and leaves with it.
        field.Pasture.Watch(field.Items["t1"], mainActive: true);
        field.Show(TwoWorkspaces, Agent("t1", "working", "w-a"), Agent("t2", "working", "w-b"));
        Assert.Equal("t1", ShepherdAt(field));
        field.Show(TwoWorkspaces, Agent("t2", "working", "w-b"));
        Assert.True(field.Pasture.ShepherdHome);
    }
}
