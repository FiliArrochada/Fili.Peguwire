using System.Text;
using Fili.Peguwire.AgentSetup;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Settings › Agents: what each row says and does (docs/design/22 §L step 3).</summary>
public class AgentSetupViewModelTests
{
    readonly FakeComputer _pc = new();
    readonly List<SetupPreview> _shown = [];
    bool _yes = true;

    AgentSetupViewModel Tab() => new([("dev-box", _pc)], new LinuxReporter(), p =>
    {
        _shown.Add(p);
        return Task.FromResult(_yes);
    });

    [Fact]
    public async Task Each_agent_is_listed_with_how_its_reporting_stands()
    {
        _pc.Dirs.Add("/home/dev/.claude");
        var tab = Tab();
        await tab.LoadOnceAsync();

        var computer = Assert.Single(tab.Computers);
        Assert.Equal("", computer.Status);
        Assert.Equal(["Claude Code", "Codex", "Gemini CLI", "OpenCode", "Copilot CLI", "Kilo CLI", "Qwen Code", "Droid", "Grok Build", "Kimi Code", "Mistral Vibe", "Cursor CLI", "Kiro CLI", "Pi", "Junie", "Goose", "OpenHands CLI", "Hermes Agent", "Cline", "Reasonix", "Antigravity CLI"], computer.Agents.Select(a => a.Title));
        var claude = computer.Agents[0];
        Assert.Equal(("not reporting", true, false), (claude.StateText, claude.CanSetUp, claude.CanRemove));
        Assert.Equal("Claude Code, not reporting", claude.AccessibleName);
        Assert.Equal("/home/dev/.claude/settings.json", claude.Path);
        Assert.Equal(("not found on this computer", false), (computer.Agents[1].StateText, computer.Agents[1].CanSetUp));
    }

    [Fact]
    public async Task Set_up_shows_the_change_first_and_makes_it_only_on_yes()
    {
        _pc.Dirs.Add("/home/dev/.codex");
        _pc.Files["/home/dev/.codex/config.toml"] = "model = \"gpt-5\"\n"u8.ToArray();
        var tab = Tab();
        await tab.LoadOnceAsync();
        var codex = tab.Computers[0].Agents.Single(a => a.Agent == SetupAgent.Codex);

        _yes = false;
        await codex.SetUpCommand.ExecuteAsync(null);
        Assert.Equal("model = \"gpt-5\"\n", _pc.Text("/home/dev/.codex/config.toml"));
        Assert.False(_pc.Files.ContainsKey("/home/dev/.local/share/peguwire/bin/peguwire"));

        _yes = true;
        await codex.SetUpCommand.ExecuteAsync(null);

        var preview = _shown[^1];
        Assert.Equal("Set up reporting for Codex", preview.Title);
        Assert.Equal("Peguwire copies its reporter to /home/dev/.local/share/peguwire/bin/peguwire and makes this change to /home/dev/.codex/config.toml:", preview.Body);
        Assert.Equal(' ', preview.Diff[0].Kind); // the person's line, as context
        Assert.Contains(new DiffLine('+', "[[hooks.Stop]]"), preview.Diff);
        Assert.DoesNotContain(preview.Diff, l => l.Kind == '-');
        Assert.Contains("The file as it is now is copied to /home/dev/.local/share/peguwire/backup first.", preview.Notes);
        Assert.Contains(preview.Notes, n => n.StartsWith("Codex asks you to review", StringComparison.Ordinal));
        Assert.Equal(("reporting", false, true), (codex.StateText, codex.CanSetUp, codex.CanRemove));
        Assert.Equal("Done. Agents read their settings when they start: start Codex again to have it report.", codex.Message);

        await codex.RemoveCommand.ExecuteAsync(null);
        Assert.Equal("model = \"gpt-5\"\n", _pc.Text("/home/dev/.codex/config.toml"));
        Assert.Equal(("not reporting", true), (codex.StateText, codex.CanSetUp));
    }

    [Fact]
    public async Task A_file_it_cannot_change_safely_is_explained_and_never_shown_as_a_change()
    {
        _pc.Dirs.Add("/home/dev/.gemini");
        _pc.Files["/home/dev/.gemini/settings.json"] = "{\"hooks\": []}"u8.ToArray();
        var tab = Tab();
        await tab.LoadOnceAsync();
        var gemini = tab.Computers[0].Agents.Single(a => a.Agent == SetupAgent.Gemini);

        await gemini.SetUpCommand.ExecuteAsync(null);

        Assert.Empty(_shown);
        Assert.Equal("This file holds hooks in a shape Peguwire would have to rewrite: set them up by hand.", gemini.Message);
        Assert.True(gemini.HasMessage);
    }

    [Fact]
    public async Task Remove_after_the_person_changed_the_hooks_leaves_the_file_and_names_the_backup()
    {
        _pc.Dirs.Add("/home/dev/.claude");
        _pc.Files["/home/dev/.claude/settings.json"] = "{\"model\": \"opus\"}"u8.ToArray();
        var tab = Tab();
        await tab.LoadOnceAsync();
        var claude = tab.Computers[0].Agents[0];
        await claude.SetUpCommand.ExecuteAsync(null);
        var edited = _pc.Text("/home/dev/.claude/settings.json")!.Replace("report claude Stop", "report claude Stop2");
        _pc.Files["/home/dev/.claude/settings.json"] = Encoding.UTF8.GetBytes(edited);
        await claude.RefreshAsync();
        Assert.Equal(("changed since it was set up", true), (claude.StateText, claude.CanRemove));

        await claude.RemoveCommand.ExecuteAsync(null);

        Assert.Equal(edited, _pc.Text("/home/dev/.claude/settings.json"));
        Assert.Contains("/home/dev/.local/share/peguwire/backup/claude-", claude.Message);
    }

    [Fact]
    public async Task A_computer_the_app_has_no_reporter_for_says_so_and_lists_nothing()
    {
        var tab = new AgentSetupViewModel([("win-box", new FakeComputer(windows: true))], new LinuxReporter(), _ => Task.FromResult(true));
        await tab.LoadOnceAsync();

        Assert.Equal("Peguwire carries no reporter for this computer's system (win-x64).", tab.Computers[0].Status);
        Assert.Empty(tab.Computers[0].Agents);
    }

    [Fact]
    public async Task The_tab_looks_once_and_clears_the_advice_log_only_where_one_is_kept()
    {
        var tab = Tab();
        await tab.LoadOnceAsync();
        var asked = _pc.Shell.Count;
        await tab.LoadOnceAsync();
        Assert.Equal(asked, _pc.Shell.Count);                               // the second showing asks nothing

        Assert.False(tab.CanClearAdvice);
        await tab.ClearAdviceLogCommand.ExecuteAsync(null);
        Assert.Equal("", tab.AdviceMessage);

        var cleared = 0;
        var kept = new AgentSetupViewModel([], new LinuxReporter(), _ => Task.FromResult(true)) { ClearAdvice = () => { cleared++; return Task.CompletedTask; } };
        Assert.True(kept.CanClearAdvice);
        await kept.ClearAdviceLogCommand.ExecuteAsync(null);
        Assert.Equal(1, cleared);
        Assert.Equal(Tr.Setup_AdviceCleared, kept.AdviceMessage);
    }

    [Fact]
    public async Task A_computer_whose_system_cannot_be_told_says_so_and_offers_nothing()
    {
        _pc.Fails = line => line == ComputerPlaces.UnixLine || line == ComputerPlaces.WindowsLine;
        var tab = Tab();
        await tab.LoadOnceAsync();

        Assert.Equal(Tr.Setup_Unknown, tab.Computers[0].Status);
        Assert.Empty(tab.Computers[0].Agents);
        Assert.False(tab.Computers[0].CanTeachAll);
        await tab.Computers[0].TeachAllCommand.ExecuteAsync(null);
        Assert.Empty(_shown);
    }

    [Fact]
    public async Task Teach_shows_the_skill_first_writes_it_only_on_yes_and_remove_takes_it_away()
    {
        _pc.Dirs.Add("/home/dev/.claude");
        var tab = Tab();
        await tab.LoadOnceAsync();
        var computer = tab.Computers[0];
        var claude = computer.Agents[0];
        Assert.True(claude.HasSkill);
        Assert.Equal((true, true, false, false), (claude.ShowsSkill, claude.CanTeach, claude.CanUpdateSkill, claude.CanRemoveSkill));
        Assert.Equal($"Claude Code, {Tr.Teach_Skill}, {Tr.Teach_NotTaught}", claude.SkillAccessibleName);
        Assert.True(computer.CanTeachAll);
        Assert.False(computer.Agents[1].ShowsSkill);                         // Codex is not on this computer

        _yes = false;
        await claude.TeachSkillCommand.ExecuteAsync(null);
        Assert.Null(_pc.Text(claude.SkillPath));
        var preview = Assert.Single(_shown);
        Assert.Equal(Tr.Teach_Go, preview.Action);
        Assert.Equal([Fmt(Tr.Teach_Writes, claude.SkillPath)], preview.Notes);
        Assert.All(preview.Diff, l => Assert.Equal('+', l.Kind));           // a new file, all of it shown
        Assert.False(claude.IsBusy);

        _yes = true;
        await claude.TeachSkillCommand.ExecuteAsync(null);
        Assert.NotNull(_pc.Text(claude.SkillPath));
        Assert.Equal(Fmt(Tr.Teach_Done, "Claude Code"), claude.Message);
        Assert.Equal((TeachState.Taught, false, true), (claude.Teach, claude.CanTeach, claude.CanRemoveSkill));
        Assert.False(computer.CanTeachAll);

        await claude.RemoveSkillCommand.ExecuteAsync(null);
        Assert.Null(_pc.Text(claude.SkillPath));
        Assert.Equal("", claude.Message);
        Assert.Equal((TeachState.NotTaught, true), (claude.Teach, claude.CanTeach));
        Assert.True(computer.CanTeachAll);
    }

    [Fact]
    public async Task A_skill_the_person_changed_is_never_written_over_or_removed()
    {
        _pc.Dirs.Add("/home/dev/.claude");
        var tab = Tab();
        await tab.LoadOnceAsync();
        var claude = tab.Computers[0].Agents[0];
        await claude.TeachSkillCommand.ExecuteAsync(null);
        var mine = _pc.Text(claude.SkillPath) + "\nMy own line.\n";
        _pc.Files[claude.SkillPath] = Encoding.UTF8.GetBytes(mine);
        await claude.RefreshAsync();
        Assert.Equal((TeachState.Changed, false, true), (claude.Teach, claude.CanTeach, claude.CanRemoveSkill));

        await claude.RemoveSkillCommand.ExecuteAsync(null);

        Assert.Equal(mine, _pc.Text(claude.SkillPath));
        Assert.Equal(Fmt(Tr.Teach_ChangedSince, claude.SkillPath), claude.Message);
        Assert.True(claude.HasMessage);
    }

    [Fact]
    public async Task Teach_all_lists_every_file_under_one_question_and_writes_them_only_on_yes()
    {
        foreach (var dir in new[] { "/home/dev/.claude", "/home/dev/.codex", "/home/dev/.gemini", "/home/dev/.copilot-x" })
            _pc.Dirs.Add(dir);
        var tab = Tab();
        await tab.LoadOnceAsync();
        var computer = tab.Computers[0];
        var teachable = computer.Agents.Where(a => a.CanTeach).ToList();
        Assert.True(teachable.Count >= 2, "the test needs two agents to teach");

        _yes = false;
        await computer.TeachAllCommand.ExecuteAsync(null);
        var preview = Assert.Single(_shown);
        Assert.Equal(teachable.Select(a => Fmt(Tr.Teach_Writes, a.SkillPath)), preview.Notes);
        Assert.Equal(Tr.Teach_Go, preview.Action);
        Assert.All(teachable, a => Assert.Null(_pc.Text(a.SkillPath)));
        Assert.True(computer.CanTeachAll);

        _yes = true;
        await computer.TeachAllCommand.ExecuteAsync(null);
        Assert.All(teachable, a => Assert.NotNull(_pc.Text(a.SkillPath)));
        Assert.All(teachable, a => Assert.Equal(TeachState.Taught, a.Teach));
        Assert.False(computer.CanTeachAll);
        Assert.Equal("", computer.TeachAllMessage);

        await computer.TeachAllCommand.ExecuteAsync(null);                  // nothing left to teach: no question
        Assert.Equal(2, _shown.Count);
    }

    [Fact]
    public async Task Claude_Codes_status_line_is_said_to_be_kept()
    {
        _pc.Dirs.Add("/home/dev/.claude");
        _pc.Files["/home/dev/.claude/settings.json"] = "{\"statusLine\": {\"type\": \"command\", \"command\": \"x\"}}"u8.ToArray();
        var tab = Tab();
        await tab.LoadOnceAsync();
        _yes = false;

        await tab.Computers[0].Agents[0].SetUpCommand.ExecuteAsync(null);

        Assert.Contains(Tr.Setup_StatusLineKept, Assert.Single(_shown).Notes);
        Assert.Null(_shown[0].Action);
    }

    // ---- the change as shown ---------------------------------------------------------------------

    [Fact]
    public void A_diff_shows_added_and_removed_lines_with_two_lines_around_them()
    {
        var before = "a\nb\nc\nd\ne\nf\ng\nh\n";
        var after = "a\nb\nc\nd\nX\ne\nf\ng\nh\n";

        // Lines left out at either end show nothing; between two changes, a gap.
        Assert.Equal([new(' ', "c"), new(' ', "d"), new('+', "X"), new(' ', "e"), new(' ', "f")], TextDiff.Lines(before, after));
        Assert.Equal([new(' ', "a"), new('+', "1"), new(' ', "b"), new(' ', "c"), new('…', ""), new(' ', "f"), new(' ', "g"), new('+', "2"), new(' ', "h")],
            TextDiff.Lines(before, "a\n1\nb\nc\nd\ne\nf\ng\n2\nh\n"));
        Assert.Equal([new('-', "x"), new('+', "y")], TextDiff.Lines("x", "y"));
    }

    [Fact]
    public void A_new_file_is_all_added_and_line_ends_and_a_bom_do_not_count_as_changes()
    {
        Assert.All(TextDiff.Lines(null, "{\n}\n"), l => Assert.Equal('+', l.Kind));
        Assert.Empty(TextDiff.Lines("\uFEFFa\r\nb\r\n", "a\nb\n"));
    }
}
