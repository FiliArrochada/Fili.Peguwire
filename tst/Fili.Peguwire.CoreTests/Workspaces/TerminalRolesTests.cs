using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>
/// A terminal's role, label <c>peguwire.role</c> (design 35 §4.2, D86): what it may be, and who holds it. The
/// verbs that use a role are tested in UnitTests' <c>RoleTests</c>, beside the command.
/// </summary>
public sealed class TerminalRolesTests
{
    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    [Theory]
    [InlineData(" Lead ", "lead")]
    [InlineData("db-2", "db-2")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("a", "a")]
    [InlineData("zed", "zed")]
    [InlineData("ba-z09", "ba-z09")]
    [InlineData("b`", null)]
    [InlineData("b{", null)]
    [InlineData("b/", null)]
    [InlineData("b:", null)]
    [InlineData("`b", null)]
    [InlineData("{b", null)]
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
    public void A_role_is_a_letter_then_letters_digits_or_hyphens(string? text, string? role) =>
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
    public void Two_holders_with_addresses_of_one_length_give_the_lower_one()
    {
        var holder = TerminalRoles.Holder(new[] { "t5", "t3", "t7" }.Select(a => new Terminal { Address = a, State = "live", Labels = Role("lead") }),
            "lead", t => t.Labels, t => t.IsLive, t => t.Address);

        Assert.Equal("t3", holder?.Address);
    }
}
