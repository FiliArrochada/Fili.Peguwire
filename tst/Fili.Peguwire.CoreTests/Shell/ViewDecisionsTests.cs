using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>What the main view decides through plain code: the sidebar's width, Alt+digit, and what its confirmations say.</summary>
[Collection(nameof(LanguageSwitch))] // the texts are compared in the language in use
public sealed class ViewDecisionsTests
{
    [Theory]
    [InlineData(1000, 0, SidebarWidths.Max)]    // before the first layout: the fixed bounds only
    [InlineData(100, 0, SidebarWidths.Min)]
    [InlineData(500, 700, 340)]                  // the panes keep their 360
    [InlineData(250, 700, 250)]
    [InlineData(500, 400, SidebarWidths.Min)]    // too narrow for both: still the least
    public void The_sidebar_stays_within_its_bounds_and_leaves_the_panes_their_room(double wanted, double view, double width) =>
        Assert.Equal(width, SidebarWidths.Clamp(wanted, view));

    [Theory]
    [InlineData(ChordKey.D3, ChordModifiers.Alt, 3)]
    [InlineData(ChordKey.D1, ChordModifiers.Alt, 1)]
    [InlineData(ChordKey.D9, ChordModifiers.Alt, 9)]
    [InlineData(ChordKey.D0, ChordModifiers.Alt, null)]
    [InlineData(ChordKey.D3, ChordModifiers.Control, null)]
    [InlineData(ChordKey.D3, ChordModifiers.Alt | ChordModifiers.Shift, null)]
    public void Only_Alt_and_a_digit_from_one_to_nine_names_a_tab(ChordKey key, ChordModifiers modifiers, int? tab) =>
        Assert.Equal(tab, MainViewModel.TabNumber(new Chord(key, modifiers)));

    [Fact]
    public void Every_menu_glyph_is_named_as_an_icon_the_view_draws() =>
        Assert.All(Enum.GetValues<MenuGlyph>().Where(g => g != MenuGlyph.None),
            g => Assert.True(Enum.TryParse<Material.Icons.MaterialIconKind>(g.ToString(), out _), g.ToString()));

    static TerminalItemViewModel Row(string? program, string? cwd) => new(T("t1") with
    {
        Cwd = cwd ?? "",
        Foreground = program is null ? null : new ForegroundProcess { Pid = 400, Name = program, Argv = [program], Cwd = cwd ?? "" },
    });

    [Fact]
    public void Ending_names_the_program_running_and_its_folder()
    {
        var row = Row("vim", "/home/u/work");

        var question = Questions.End(row);

        Assert.Equal(Fmt(Tr.End_Title, row.Address, row.Title), question.Title);
        Assert.Equal(Fmt(Tr.End_Body, "vim", Fmt(Tr.End_Where, "/home/u/work")), question.Body);
    }

    [Fact]
    public void Ending_a_terminal_whose_program_has_no_name_says_its_row_and_no_folder_when_none_is_known()
    {
        var row = Row(program: null, cwd: null);

        Assert.Equal(Fmt(Tr.End_Body, row.Detail, ""), Questions.End(row).Body);
    }

    [Fact]
    public void A_paste_of_several_lines_says_so_and_a_single_large_one_says_its_size()
    {
        Assert.Equal(new Question(Fmt(Tr.Paste_Lines, 2, "t1"), Tr.Paste_NotBracketed), Questions.Paste("t1", 2, 40));
        Assert.Equal(new Question(Fmt(Tr.Paste_Chars, 9000, "t1"), Tr.Paste_Large), Questions.Paste("t1", 1, 9000));
    }

    [Fact]
    public void Start_fresh_is_refused_when_what_runs_is_unknown_or_cannot_be_typed_safely()
    {
        var row = Row("claude", "/home/u/work");
        var safe = new StartFresh.Plan("handoff.md", "write it", "/home/u/work", ["claude"], Line: "claude", Typed: true, ReadLater: null);

        Assert.Equal(Fmt(Tr.Handoff_NotKnown, row.Title), Questions.StartFreshRefused(row, null));
        Assert.Equal(Fmt(Tr.Notice_UnsafeCommand, row.Title), Questions.StartFreshRefused(row, safe with { Line = null }));
        Assert.Null(Questions.StartFreshRefused(row, safe));
        Assert.Equal(new Question(Fmt(Tr.Handoff_Title, row.Title), Fmt(Tr.Handoff_Body, row.Title, "handoff.md")), Questions.Handoff(row, safe));
    }
}
