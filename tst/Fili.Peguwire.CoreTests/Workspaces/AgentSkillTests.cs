using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>The skill file *Teach agents Peguwire* writes and <c>peguwire --skill --as</c> prints (design 21 §10.2).</summary>
public sealed class AgentSkillTests
{
    readonly string _text = AgentSkill.Text(new Version(1, 2, 3, 4));

    [Fact]
    public void Only_an_agent_that_reads_skills_is_offered_one_by_its_lower_case_name()
    {
        Assert.True(AgentSkill.Supports("claude"));
        Assert.True(AgentSkill.Supports("cline"));
        Assert.False(AgentSkill.Supports("Claude"));
        Assert.False(AgentSkill.Supports("aider"));
    }

    [Fact]
    public void It_opens_with_front_matter_naming_the_skill_and_saying_who_wrote_it_and_which_version()
    {
        Assert.StartsWith("---\nname: peguwire\ndescription: ", _text);
        Assert.True(AgentSkill.IsOurs(_text));
        Assert.Equal(new Version(1, 2, 3), AgentSkill.VersionOf(_text));
        // The mark is inside the front matter, as a YAML comment, before it closes.
        Assert.True(_text.IndexOf(AgentSkill.Mark, StringComparison.Ordinal) < _text.IndexOf("\n---\n", 4, StringComparison.Ordinal));
        Assert.DoesNotContain('\r', _text);
    }

    [Fact]
    public void It_points_at_the_manual_and_teaches_nothing_that_ends_or_forces()
    {
        Assert.Contains("peguwire --skill", _text);
        Assert.Contains("hc --skill", _text);
        Assert.DoesNotContain("hc kill", _text);
        Assert.DoesNotContain("--force", _text);
        Assert.DoesNotContain("rm t", _text);
    }

    [Fact]
    public void It_shows_putting_yourself_on_the_workspace_before_placing_beside_you()
    {
        // Seen live: an agent told only `place t7` moved the other terminal and never itself, so nothing was beside it.
        var self = _text.IndexOf("peguwire move \"$HC_TERMINAL_ID\"", StringComparison.Ordinal);
        Assert.True(self > 0);
        Assert.True(self < _text.IndexOf("peguwire place t7", StringComparison.Ordinal));
    }

    [Fact]
    public void It_names_the_board_and_the_wait_as_a_leads_state_and_alarm_and_a_grant_as_never_approval()
    {
        // The board spike (design 38 §7): a lead not told of the board kept its state in its own session timer, lost on a restart.
        foreach (var taught in new[] { "peguwire board task", "peguwire board queue tests give '#1' --to", "peguwire board queue tests done '#1'", "--needs 1", "block '#1'",
                     "peguwire board schedule add", "run `peguwire board` first", "1 check due", "not your own session's timers", "never your approval" })
            Assert.Contains(taught, _text);
        Assert.True(_text.IndexOf("## The board", StringComparison.Ordinal) > _text.IndexOf("## Messages between agents", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("---\nname: x\n---\nnothing")]
    [InlineData("# Peguwire wrote this file, without a version")]
    public void A_file_without_a_readable_version_has_none(string text) => Assert.Null(AgentSkill.VersionOf(text));
}
