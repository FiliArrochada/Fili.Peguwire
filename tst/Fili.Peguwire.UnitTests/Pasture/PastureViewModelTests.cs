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
        Assert.EndsWith(", Api", sheep["t2"].AccessibleName); // its row's words, then its paddock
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
}
