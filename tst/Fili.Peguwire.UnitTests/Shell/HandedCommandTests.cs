using System.Text.Json;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A command an agent hands the person (<c>peguwire hand</c>, design 35 §4 item 4, D85): kept beside the asks only as
/// one whole line, shown word for word, and copied as it is; nothing in Peguwire runs it.
/// </summary>
public sealed class HandedCommandTests
{
    static AskNotice Notice(Ask ask, Func<string, Task>? copy) =>
        new("pc|t1|5", "lead", ask, () => Task.CompletedTask, () => Task.CompletedTask, copy: copy);

    [Fact]
    public void Only_a_whole_line_is_kept_never_a_cut_or_joined_one()
    {
        var command = "dotnet run \"H:/scratch/commit.cs\" -- --dry-run";
        var asks = AsksDocument.Empty
            .With("t1", new Ask { At = 5, Command = $"  {command}  " })
            .With("t2", new Ask { At = 6, Command = "git add .\ngit commit" })
            .With("t3", new Ask { At = 7, Command = new string('x', AsksDocument.MaxCommand + 1) });
        var read = AsksDocument.Parse(asks.ToJson());
        Assert.Equal(command, read.Asks["t1"].Command);
        Assert.Null(read.Asks["t2"].Command);
        Assert.Null(read.Asks["t3"].Command);
        Assert.True(AsksDocument.IsCommand(new string('x', AsksDocument.MaxCommand)));

        // What a build before handed commands wrote reads as before, and writes no command field.
        var old = AsksDocument.Parse(JsonDocument.Parse("""{"v":1,"asks":{"t4":{"at":3,"note":"look"}}}""").RootElement);
        Assert.Null(old.Asks["t4"].Command);
        Assert.DoesNotContain("command", old.ToJson().GetRawText());
    }

    [Fact]
    public async Task The_notice_shows_the_command_word_for_word_and_copies_it_as_it_is()
    {
        var copied = new List<string>();
        var command = "git -C \"repo\" push origin main";
        var notice = Notice(new Ask { At = 5, Command = command, Note = "the release" }, text => { copied.Add(text); return Task.CompletedTask; });

        Assert.True(notice.HasCommand);
        Assert.Equal(command, notice.Command);
        Assert.Equal(Fmt(Tr.Ask_CommandTitle, "lead"), notice.Title);
        Assert.Equal($"{Fmt(Tr.Ask_CommandTitle, "lead")}: {command}: the release: {Tr.Ask_CommandNever}", notice.Spoken);
        Assert.True(notice.Copy.CanExecute(null));
        await notice.Copy.ExecuteAsync(null);
        Assert.Equal([command], copied);
    }

    [Fact]
    public void An_ask_without_a_command_or_one_not_kept_whole_offers_no_copy()
    {
        var look = Notice(new Ask { At = 5 }, _ => Task.CompletedTask);
        Assert.False(look.HasCommand);
        Assert.False(look.Copy.CanExecute(null));
        Assert.Equal(Fmt(Tr.Ask_Title, "lead"), look.Title);

        // Written by something else as two lines: shown as a plain ask, never as something to paste.
        var joined = Notice(new Ask { At = 5, Command = "a\nb" }, _ => Task.CompletedTask);
        Assert.False(joined.HasCommand);
        Assert.Equal(Fmt(Tr.Ask_Title, "lead"), joined.Title);

        // A window with no clipboard: the command is shown, with no copy.
        var shownOnly = Notice(new Ask { At = 5, Command = "git push" }, null);
        Assert.True(shownOnly.HasCommand);
        Assert.False(shownOnly.Copy.CanExecute(null));
    }
}
