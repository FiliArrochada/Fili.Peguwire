using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>A terminal's role, label <c>peguwire.role</c> (design 35 §4.2, D86): what it may be, and who holds it.</summary>
public sealed class RoleTests
{
    readonly LayoutVerbsTests.MemoryCore _core = new();
    readonly StringWriter _out = new(), _err = new();

    public RoleTests()
    {
        // t1 named "lead" with no role; t2 ended, once the lead; t3 the lead now.
        _core.Terminals.Add(new Terminal { Address = "t1", Name = "lead", State = "live" });
        _core.Terminals.Add(new Terminal { Address = "t2", State = "finished", Reason = "stopped_by_restart", Argv = ["pwsh.exe"], Labels = Role("lead") });
        _core.Terminals.Add(new Terminal { Address = "t3", Name = "api", State = "live", Labels = Role("lead") });
    }

    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    Task<int> Run(params string[] args) =>
        new LayoutVerbs(_core, _out, _err, "t1", json: false, () => 1234, name => Path.Join("C:", "bin", name)).RunAsync(args, default);

    [Theory]
    [InlineData(" Lead ", "lead")]
    [InlineData("db-2", "db-2")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("2nd", null)]
    [InlineData("t7", null)]
    [InlineData("t", "t")]
    [InlineData("t7b", "t7b")]
    [InlineData("-lead", null)]
    [InlineData("the lead", null)]
    [InlineData("lead/1", null)]
    [InlineData("chefe-é", null)]
    [InlineData("abcdefghijabcdefghijabcdefghijabc", null)]
    public void A_role_is_a_letter_then_letters_digits_or_hyphens(string text, string? role) =>
        Assert.Equal(role, TerminalRoles.Normalize(text));

    [Fact]
    public void A_role_names_its_live_holder_and_two_holders_give_every_viewer_the_same_one()
    {
        var terminals = new[] { ("t12", true), ("t3", false), ("t9", true) };

        var holder = TerminalRoles.Holder(terminals.Select(t => new Terminal { Address = t.Item1, State = t.Item2 ? "live" : "finished", Labels = Role("lead") }),
            "lead", t => t.Labels, t => t.IsLive, t => t.Address);

        Assert.Equal("t9", holder?.Address);
    }

    [Fact]
    public async Task A_verb_reaches_a_terminal_by_its_role_ahead_of_a_name()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("name", "lead", "Lead agent"));

        Assert.Equal("Lead agent", _core.Layout.Names["t3"]);
        Assert.False(_core.Layout.Names.ContainsKey("t1"));
    }

    [Fact]
    public async Task Ls_shows_each_role()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("ls"));

        var lines = _out.ToString().Split('\n');
        Assert.Contains(lines, l => l.Contains("t3  api  role lead", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("t1", StringComparison.Ordinal) && l.Contains("role", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Again_leaves_a_role_another_live_terminal_holds_now()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("again", "t2"));

        var started = Assert.Single(_core.Started);
        Assert.False(started.Labels?.ContainsKey(TerminalRoles.Label) ?? false);
    }

    [Fact]
    public async Task Again_carries_a_role_nobody_took()
    {
        _core.Terminals.RemoveAt(2);

        Assert.Equal(LayoutVerbs.Done, await Run("again", "t2"));

        Assert.Equal("lead", Assert.Single(_core.Started).Labels![TerminalRoles.Label]);
    }
}
