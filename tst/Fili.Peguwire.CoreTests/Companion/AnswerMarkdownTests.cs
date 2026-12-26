using Fili.Peguwire.Companion;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The Markdown subset a brain's answer is shown with (D97): bold, italics, code and lists; the rest as written.</summary>
public sealed class AnswerMarkdownTests
{
    static string Show(string text) => string.Join("|", AnswerMarkdown.Inline(text).Select(s => s.Style == AnswerStyle.None ? s.Text : $"{s.Style}:{s.Text}"));

    [Theory]
    [InlineData("**helper** wants you", "Bold:helper| wants you")]
    [InlineData("__helper__ wants you", "Bold:helper| wants you")]
    [InlineData("an *italic* word", "an |Italic:italic| word")]
    [InlineData("an _italic_ word", "an |Italic:italic| word")]
    [InlineData("run `git push` now", "run |Code:git push| now")]
    [InlineData("**bold with *italic* inside**", "Bold:bold with |Bold, Italic:italic|Bold: inside")]
    [InlineData("**`code`** in bold", "Bold, Code:code| in bold")]
    [InlineData("`**not bold**`", "Code:**not bold**")]
    public void Bold_italics_and_code_are_shown(string text, string expected) => Assert.Equal(expected, Show(text));

    [Theory]
    [InlineData("snake_case_name stays")]                   // underscores inside a word
    [InlineData("see my_dir_")]                             // one ending a word, and nothing after it
    [InlineData("2 * 3 * 4")]                               // marks beside spaces
    [InlineData("3 * 4*5")]                                 // a space after the opening mark
    [InlineData("an ** empty ** pair")]
    [InlineData("one *open mark")]
    [InlineData("a ` lone backtick")]
    [InlineData("[the guide](https://example.com/guide)")] // a link stays text, address and all
    [InlineData("# Not a heading")]
    [InlineData("> not a quote")]
    public void Anything_else_stays_as_written(string text) => Assert.Equal(text, Show(text));

    [Fact]
    public void An_escaped_mark_is_the_mark_itself() => Assert.Equal(@"*not italic*", Show(@"\*not italic\*"));

    [Fact]
    public void Lists_keep_their_marker_and_depth_and_plain_lines_stay_whole()
    {
        var lines = AnswerMarkdown.Parse("Two need you:\r\n- **helper** runs\n  * nested\n3. third\n10) tenth\n-not a list\n");
        Assert.Equal(
            [(null, 0, "Two need you:"), ("•", 0, "helper runs"), ("•", 1, "nested"), ("3.", 0, "third"), ("10)", 0, "tenth"), (null, 0, "-not a list"), (null, 0, "")],
            lines.Select(l => (l.Marker, l.Depth, string.Concat(l.Spans.Select(s => s.Text)))).ToArray());
        Assert.Equal(AnswerStyle.Bold, lines[1].Spans[0].Style);
        Assert.Equal(AnswerMarkdown.MaxDepth, AnswerMarkdown.Parse(new string(' ', 20) + "- deep")[0].Depth);
    }

    [Fact]
    public void What_is_said_aloud_has_no_marks()
    {
        Assert.Equal("Two need you:\n• helper runs x\n  • nested",
            AnswerMarkdown.Plain("Two need you:\n- **helper** runs `x`\n  - nested"));
        Assert.Equal("helper wants you to run a command", AnswerMarkdown.Plain("**helper** wants you to *run* a `command`"));
    }
}
