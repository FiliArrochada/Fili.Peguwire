using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>Which terminal started which (docs/design/22 MVP+1), only from the core's <c>parent</c>.</summary>
public class TerminalLineageTests
{
    static Dictionary<string, Terminal> Of(params Terminal[] terminals) => terminals.ToDictionary(t => t.Address);

    static Terminal Child(string address, string parent, string? name = null) => T(address) with { Parent = parent, Name = name };

    [Fact]
    public void A_parent_lists_its_children_by_number_and_each_child_its_parent()
    {
        var places = TerminalLineage.Of(Of(T("t1"), Child("t12", "t1"), Child("t3", "t1"), T("t4")));

        Assert.Equal(["t3", "t12"], places["t1"].Children);
        Assert.Null(places["t1"].Parent);
        Assert.Equal(("t1", 0), (places["t3"].Parent, places["t3"].Children.Count));
        Assert.False(places.ContainsKey("t4")); // neither started nor started anything
    }

    [Fact]
    public void A_parent_not_listed_is_not_named()
    {
        // Removed since, or on a core this list does not show: nothing to say rather than a bare address.
        var places = TerminalLineage.Of(Of(Child("t5", "t2")));

        Assert.Empty(places);
    }

    [Fact]
    public void Another_machines_terminal_has_its_parent_on_that_machine()
    {
        var places = TerminalLineage.Of(Of(T("t1"), T("vm/t1"), Child("vm/t2", "t1")));

        Assert.Equal("vm/t1", places["vm/t2"].Parent);
        Assert.False(places.ContainsKey("t1")); // this computer's t1 started nothing
    }

    [Fact]
    public void A_terminal_naming_itself_as_parent_is_no_lineage()
    {
        Assert.Empty(TerminalLineage.Of(Of(Child("t1", "t1"))));
    }

    [Fact]
    public void Rows_say_who_started_them_and_whom_they_started_by_title()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());

        list.Sync(Of(T("t1") with { Name = "lead" }, Child("t2", "t1", "tests"), Child("t3", "t1", "lint")));

        Assert.Equal("started tests, lint", list.Find("t1")!.LineageText);
        Assert.Equal(["t2", "t3"], list.Find("t1")!.Started.Select(s => s.Address)); // the rows themselves, for the Pasture's lambs
        var child = list.Find("t2")!;
        Assert.Empty(child.Started);
        Assert.Equal("started by lead", child.LineageText);
        Assert.Contains("started by lead", child.RowTip);
        Assert.Contains("started by lead", child.AccessibleName);
    }

    [Fact]
    public void A_name_given_in_Peguwire_is_followed_by_the_rows_that_name_it()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        list.Sync(Of(T("t1"), Child("t2", "t1")));

        list.Find("t1")!.SetDisplayName("planner"); // the layout document's names arrive after the sync

        Assert.Equal("started by planner", list.Find("t2")!.LineageText);
    }

    [Fact]
    public void A_child_gone_takes_its_line_with_it()
    {
        var list = new TerminalListViewModel(new InlineDispatcher());
        list.Sync(Of(T("t1"), Child("t2", "t1")));

        list.Sync(Of(T("t1")));

        Assert.Equal("", list.Find("t1")!.LineageText);
        Assert.DoesNotContain("started", list.Find("t1")!.RowTip);
        Assert.Empty(list.Find("t1")!.Started);
    }
}
