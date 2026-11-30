using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>What a click on a system notification opens, and what a link from anywhere else cannot do.</summary>
public class NotificationLinkTests
{
    [Theory]
    [InlineData("local/t5")]
    [InlineData("profile:my pc/vm/t7")]
    [InlineData("local/t1 \"--session\" x")]
    public void A_terminal_goes_through_its_link_unchanged(string terminal)
    {
        var link = NotificationLink.For(terminal);
        Assert.StartsWith("filiarrochada-peguwire:open/", link);
        Assert.DoesNotContain(link, c => c is '"' or ' ' or '\n');
        Assert.True(NotificationLink.TryRead(link, out var back));
        Assert.Equal(terminal, back);
    }

    [Fact]
    public void A_notification_naming_no_terminal_only_shows_the_window()
    {
        Assert.Equal("filiarrochada-peguwire:show", NotificationLink.For(null));
        Assert.True(NotificationLink.TryRead("filiarrochada-peguwire:show", out var terminal));
        Assert.Null(terminal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com/")]
    [InlineData("filiarrochada-peguwire:open/")]
    [InlineData("filiarrochada-peguwire:open/t1\" --session x")]
    [InlineData("filiarrochada-peguwire:open/t1 x")]
    [InlineData("filiarrochada-peguwire:remove/t1")]
    [InlineData("peguwire-pair:1:ssh:abc")]
    public void Anything_else_is_not_a_notification_link(string? link) =>
        Assert.False(NotificationLink.TryRead(link, out _));

    [Fact]
    public void A_link_too_long_for_any_terminal_is_not_one() =>
        Assert.False(NotificationLink.TryRead("filiarrochada-peguwire:open/" + new string('a', 2000), out _));

    [Fact]
    public void A_start_from_a_link_is_a_plain_start_carrying_it()
    {
        var link = NotificationLink.For("local/t5");
        string[] args = ["--open", link];
        Assert.Equal(link, NotificationLink.FromArguments(ref args));
        Assert.Empty(args);
    }

    [Theory]
    // A quote in a link could add arguments to the line Windows runs: then it is a plain start, link dropped.
    [InlineData("--open", "filiarrochada-peguwire:open/local%2Ft5", "--session", "x")]
    [InlineData("--session", "x", "--open", "filiarrochada-peguwire:open/local%2Ft5")]
    [InlineData("--open", "https://example.com/")]
    [InlineData("--open")]
    public void A_line_with_anything_beside_the_link_is_a_plain_start_with_none(params string[] given)
    {
        var args = given;
        Assert.Null(NotificationLink.FromArguments(ref args));
        Assert.Empty(args);
    }

    [Fact]
    public void Any_other_start_keeps_its_arguments()
    {
        string[] args = ["--session", "scratch"];
        Assert.Null(NotificationLink.FromArguments(ref args));
        Assert.Equal(["--session", "scratch"], args);
    }

    [Fact]
    public void The_running_app_hears_the_link_and_a_plain_start_hears_none()
    {
        var link = NotificationLink.For("local/t5");
        Assert.Equal(link, SingleInstance.LinkIn(SingleInstance.Message(link)));
        Assert.Equal("show", SingleInstance.Message(null));
        Assert.Null(SingleInstance.LinkIn("show"));
        Assert.Equal("show", SingleInstance.Message("https://example.com/"));
        Assert.Null(SingleInstance.LinkIn("show https://example.com/"));
    }
}
