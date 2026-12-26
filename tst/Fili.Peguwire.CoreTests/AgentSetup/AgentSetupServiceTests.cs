using System.Text;
using System.Text.RegularExpressions;
using Fili.Peguwire.AgentSetup;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>Setting up and removing reporting on a computer, through what its core offers (docs/design/22 §L step 3).</summary>
public class AgentSetupServiceTests
{
    sealed class Binaries : IReporterBinaries
    {
        public byte[]? For(string rid) => rid is "linux-x64" or "win-x64" ? Encoding.ASCII.GetBytes("reporter-" + rid) : null;
        public Version? Version { get; init; } = new(1, 2, 0, 0);
    }

    static readonly DateTimeOffset Now = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    readonly FakeComputer _pc = new();
    AgentSetupService Service => new(_pc, new Binaries(), new Clock());

    [Fact]
    public void A_unix_computer_is_read_from_its_shell_with_the_agents_own_overrides()
    {
        var p = ComputerPlaces.FromUnix("/home/dev|/home/dev/.local/share|aarch64|/opt/claude||/home/dev/.copilot-x|/home/dev/.config|Linux")!;

        Assert.Equal(("linux-arm64", "/home/dev/.local/share/peguwire/bin/peguwire"), (p.Rid, p.Reporter));
        Assert.Equal("/opt/claude/settings.json", p.SettingsFile(SetupAgent.Claude));
        Assert.Equal("/home/dev/.codex/config.toml", p.SettingsFile(SetupAgent.Codex));
        Assert.Equal("/home/dev/.copilot-x/hooks/peguwire.json", p.SettingsFile(SetupAgent.Copilot));
        Assert.Equal("/home/dev/.config/opencode/plugin/peguwire.js", p.SettingsFile(SetupAgent.OpenCode));
        Assert.Equal("/home/dev/.local/share/peguwire/setup/gemini.json", p.Record(SetupAgent.Gemini));
        Assert.Equal("osx-arm64", ComputerPlaces.FromUnix("/Users/z|/Users/z/.local/share|arm64||||/Users/z/.config|Darwin")!.Rid);
    }

    [Fact]
    public void A_windows_computer_is_read_from_its_shell_and_unset_variables_are_not_paths()
    {
        var p = ComputerPlaces.FromWindows(@"C:\Users\zoe|C:\Users\zoe\AppData\Local|ARM64|%CLAUDE_CONFIG_DIR%|D:\codex|%COPILOT_HOME%|%XDG_CONFIG_HOME%" + "\r\n")!;

        Assert.Equal(("win-arm64", @"C:\Users\zoe\AppData\Local\Peguwire\bin\peguwire.exe"), (p.Rid, p.Reporter));
        Assert.Equal(@"C:\Users\zoe\.claude\settings.json", p.SettingsFile(SetupAgent.Claude));
        Assert.Equal(@"D:\codex\config.toml", p.SettingsFile(SetupAgent.Codex));
        Assert.Equal(@"C:\Users\zoe\.config\opencode\plugin\peguwire.js", p.SettingsFile(SetupAgent.OpenCode));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("%USERPROFILE%|%LOCALAPPDATA%|x|a|b|c|d")] // sh echoing the line back
    [InlineData("only|three|fields")]
    [InlineData(@"%USERPROFILE%|C:\Users\zoe\AppData\Local|AMD64|%A%|%B%|%C%|%D%")] // no home set: no place to guess
    public void Output_that_is_not_windows_shell_is_not_read_as_it(string? output) => Assert.Null(ComputerPlaces.FromWindows(output));

    [Theory]
    [InlineData(null)]
    [InlineData("relative|/x|x86_64|||||Linux")]
    [InlineData("/home/dev|/x|x86_64")]
    public void Output_that_is_not_a_unix_shell_is_not_read_as_it(string? output) => Assert.Null(ComputerPlaces.FromUnix(output));

    [Fact]
    public async Task Setting_up_copies_the_reporter_backs_up_changes_and_remove_gives_every_byte_back()
    {
        var before = "\uFEFF{\r\n  \"model\": \"opus\"\r\n}\r\n";
        _pc.Files["/home/dev/.claude/settings.json"] = Encoding.UTF8.GetBytes(before);
        _pc.Dirs.Add("/home/dev/.claude");
        var service = Service;
        var places = (await service.PlacesAsync())!;
        Assert.Equal(SetupState.NotSetUp, await service.StateAsync(places, SetupAgent.Claude));

        var plan = await service.PlanAsync(places, SetupAgent.Claude);
        await service.ApplyAsync(places, SetupAgent.Claude, plan.Change!);

        Assert.Equal("reporter-linux-x64", Encoding.ASCII.GetString(_pc.Files["/home/dev/.local/share/peguwire/bin/peguwire"]));
        Assert.Contains("chmod 755 '/home/dev/.local/share/peguwire/bin/peguwire'", _pc.Shell);
        Assert.Equal(Encoding.UTF8.GetBytes(before), _pc.Files["/home/dev/.local/share/peguwire/backup/claude-20261129-140000-settings.json"]);
        Assert.Equal(plan.Change!.After, _pc.Text("/home/dev/.claude/settings.json"));
        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Claude));

        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, SetupAgent.Claude));

        Assert.Equal(Encoding.UTF8.GetBytes(before), _pc.Files["/home/dev/.claude/settings.json"]);
        Assert.False(_pc.Files.ContainsKey("/home/dev/.local/share/peguwire/setup/claude.json"));
        Assert.Equal(SetupState.NotSetUp, await service.StateAsync(places, SetupAgent.Claude));
    }

    const string Backups = "/home/dev/.local/share/peguwire/backup/";

    [Fact]
    public async Task A_backup_is_kept_in_a_folder_of_the_persons_own_and_only_the_newest_three_stay()
    {
        _pc.Files["/home/dev/.claude/settings.json"] = Encoding.UTF8.GetBytes("{\"env\":{\"KEY\":\"secret\"}}\n");
        _pc.Dirs.Add("/home/dev/.claude");
        foreach (var name in new[] { "claude-20261101-090000-settings.json", "claude-20261120-090000-settings.json",
                     "claude-20261110-090000-settings.json", "claude-20261125-090000-settings.json",
                     "gemini-20261101-090000-settings.json", "notes.txt" })
            _pc.Files[Backups + name] = "old"u8.ToArray();
        var service = Service;
        var places = (await service.PlacesAsync())!;

        await service.ApplyAsync(places, SetupAgent.Claude, (await service.PlanAsync(places, SetupAgent.Claude)).Change!);

        // The folder is the person's alone before anything is written in it, and the file too.
        Assert.Contains("mkdir -p -m 700 '/home/dev/.local/share/peguwire/backup' && chmod 700 '/home/dev/.local/share/peguwire/backup'", _pc.Shell);
        Assert.Contains($"chmod 600 '{Backups}claude-20261129-140000-settings.json'", _pc.Shell);
        // Claude's newest three (today's and the two before); another agent's and anything not Peguwire's stay.
        Assert.Equal(
            ["claude-20261120-090000-settings.json", "claude-20261125-090000-settings.json", "claude-20261129-140000-settings.json",
             "gemini-20261101-090000-settings.json", "notes.txt"],
            _pc.Files.Keys.Where(k => k.StartsWith(Backups, StringComparison.Ordinal)).Select(k => k[Backups.Length..]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Without_a_private_folder_for_the_backup_nothing_is_changed()
    {
        var before = Encoding.UTF8.GetBytes("{\"env\":{\"KEY\":\"secret\"}}\n");
        _pc.Files["/home/dev/.claude/settings.json"] = before;
        _pc.Fails = line => line.StartsWith("mkdir", StringComparison.Ordinal);
        var service = Service;
        var places = (await service.PlacesAsync())!;

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.ApplyAsync(places, SetupAgent.Claude, (await service.PlanAsync(places, SetupAgent.Claude)).Change!));

        Assert.Equal(before, _pc.Files["/home/dev/.claude/settings.json"]);
        Assert.DoesNotContain(_pc.Files.Keys, k => k.StartsWith(Backups, StringComparison.Ordinal));
    }

    const string GooseHooks = "/home/dev/.agents/plugins/peguwire/hooks/hooks.json";
    const string GooseManifest = "/home/dev/.agents/plugins/peguwire/.goose-plugin/plugin.json";

    [Fact]
    public async Task Goose_gets_a_plugin_of_peguwires_own_and_remove_takes_all_of_it_away()
    {
        var service = Service;
        var places = (await service.PlacesAsync())!;
        Assert.Equal(GooseHooks, places.SettingsFile(SetupAgent.Goose));

        await service.ApplyAsync(places, SetupAgent.Goose, (await service.PlanAsync(places, SetupAgent.Goose)).Change!);

        Assert.Equal(SetupPlans.Companion(SetupAgent.Goose, places.Reporter), _pc.Text(GooseManifest));
        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Goose));
        // Without its manifest Goose loads no plugin: not set up as it was.
        _pc.Files.Remove(GooseManifest);
        Assert.Equal(SetupState.Changed, await service.StateAsync(places, SetupAgent.Goose));
        _pc.Files[GooseManifest] = Encoding.UTF8.GetBytes(SetupPlans.Companion(SetupAgent.Goose, places.Reporter)!);
        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Goose));

        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, SetupAgent.Goose));
        Assert.False(_pc.Files.ContainsKey(GooseHooks));
        Assert.False(_pc.Files.ContainsKey(GooseManifest));
        Assert.Contains("rmdir '/home/dev/.agents/plugins/peguwire/.goose-plugin' '/home/dev/.agents/plugins/peguwire/hooks' '/home/dev/.agents/plugins/peguwire' 2>/dev/null; true", _pc.Shell);
    }

    [Fact]
    public async Task Cline_gets_two_executable_hook_programs_and_remove_takes_both_away()
    {
        const string end = "/home/dev/.cline/hooks/TaskComplete", start = "/home/dev/.cline/hooks/TaskStart";
        var service = Service;
        var places = (await service.PlacesAsync())!;
        Assert.Equal(end, places.SettingsFile(SetupAgent.Cline));

        await service.ApplyAsync(places, SetupAgent.Cline, (await service.PlanAsync(places, SetupAgent.Cline)).Change!);

        Assert.EndsWith("report cline TaskComplete\n", _pc.Text(end));
        Assert.EndsWith("report cline TaskStart\n", _pc.Text(start));
        Assert.Contains($"chmod 755 '{end}' '{start}'", _pc.Shell);
        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Cline));

        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, SetupAgent.Cline));
        Assert.False(_pc.Files.ContainsKey(end));
        Assert.False(_pc.Files.ContainsKey(start));
        // Its hooks folder is Cline's: only Goose's plugin folders are taken away.
        Assert.DoesNotContain(_pc.Shell, s => s.StartsWith("rmdir", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cline_is_not_set_up_on_windows_where_its_hooks_cannot_be_made_programs()
    {
        var places = ComputerPlaces.FromWindows(@"C:\Users\zoe|C:\Users\zoe\AppData\Local|AMD64|%CLAUDE_CONFIG_DIR%|%CODEX_HOME%|%COPILOT_HOME%|%XDG_CONFIG_HOME%")!;
        Assert.Equal(SetupProblem.NotOnThisSystem, (await Service.PlanAsync(places, SetupAgent.Cline)).Problem);
    }

    [Fact]
    public async Task A_manifest_of_the_persons_own_where_goose_s_would_go_is_never_written_over_or_deleted()
    {
        var theirs = Encoding.UTF8.GetBytes("{\"name\": \"peguwire\", \"version\": \"9\"}\n");
        _pc.Files[GooseManifest] = theirs;
        var service = Service;
        var places = (await service.PlacesAsync())!;

        Assert.Equal(SetupProblem.NotOurs, (await service.PlanAsync(places, SetupAgent.Goose)).Problem);
        // Even a change planned before it appeared.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyAsync(places, SetupAgent.Goose, SetupPlans.Plan(SetupAgent.Goose, null, places.Reporter).Change!));
        Assert.Equal(theirs, _pc.Files[GooseManifest]);
    }

    [Theory]
    [InlineData(SetupAgent.Claude, "/home/dev/.claude/settings.json")]
    [InlineData(SetupAgent.Codex, "/home/dev/.codex/config.toml")]
    [InlineData(SetupAgent.OpenCode, "/home/dev/.config/opencode/plugin/peguwire.js")]
    [InlineData(SetupAgent.Copilot, "/home/dev/.copilot-x/hooks/peguwire.json")]
    public async Task A_file_setup_made_is_deleted_again_by_remove(SetupAgent agent, string path)
    {
        var service = Service;
        var places = (await service.PlacesAsync())!;

        await service.ApplyAsync(places, agent, (await service.PlanAsync(places, agent)).Change!);
        Assert.True(_pc.Files.ContainsKey(path));
        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, agent));

        Assert.False(_pc.Files.ContainsKey(path));
        Assert.DoesNotContain(_pc.Files.Keys, k => k.Contains("/backup/")); // nothing was there to back up
    }

    [Fact]
    public async Task Once_what_setup_added_is_changed_remove_touches_nothing_and_says_so()
    {
        _pc.Files["/home/dev/.gemini/settings.json"] = "{\"model\": \"pro\"}"u8.ToArray();
        var service = Service;
        var places = (await service.PlacesAsync())!;
        await service.ApplyAsync(places, SetupAgent.Gemini, (await service.PlanAsync(places, SetupAgent.Gemini)).Change!);
        var edited = _pc.Text("/home/dev/.gemini/settings.json")!.Replace("report gemini Stop", "x").Replace("report gemini AfterAgent", "report gemini AfterAgent2");
        _pc.Files["/home/dev/.gemini/settings.json"] = Encoding.UTF8.GetBytes(edited);

        Assert.Equal(SetupState.Changed, await service.StateAsync(places, SetupAgent.Gemini));
        Assert.Equal(SetupProblem.Changed, await service.RemoveAsync(places, SetupAgent.Gemini));
        Assert.Equal(edited, _pc.Text("/home/dev/.gemini/settings.json"));
        Assert.Equal("/home/dev/.local/share/peguwire/backup/gemini-20261129-140000-settings.json", await service.BackupOfAsync(places, SetupAgent.Gemini));
    }

    /// <summary>
    /// Makes the file and record as the build before design 27 left them: <paramref name="ev"/>'s hook (its
    /// entry in each piece Peguwire inserted) was not part of a setup then.
    /// </summary>
    async Task AsAnOlderBuildSetItUp(ComputerPlaces places, SetupAgent agent, string path, string ev)
    {
        string Without(string text) => Regex.Replace(text, $@",\s*""{ev}"": \[\{{""hooks"": \[\{{[^\]]*\]\}}\]", "");
        var record = AgentSetupService.Deserialize(_pc.Text(places.Record(agent))!)!;
        var older = Without(_pc.Text(path)!);
        Assert.NotEqual(_pc.Text(path), older); // the entry was there to take out
        _pc.Files[path] = Encoding.UTF8.GetBytes(older);
        _pc.Files[places.Record(agent)] = AgentSetupService.Serialize(record with { Undo = [.. record.Undo.Select(u => u with { Find = Without(u.Find) })] });
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_setup_by_an_older_build_is_updated_by_insertion_and_remove_still_gives_every_byte_back()
    {
        const string path = "/home/dev/.claude/settings.json";
        var before = "﻿{\r\n  \"model\": \"opus\"\r\n}\r\n";
        _pc.Files[path] = Encoding.UTF8.GetBytes(before);
        _pc.Dirs.Add("/home/dev/.claude");
        var service = Service;
        var places = (await service.PlacesAsync())!;
        var current = (await service.PlanAsync(places, SetupAgent.Claude)).Change!.After;
        await service.ApplyAsync(places, SetupAgent.Claude, (await service.PlanAsync(places, SetupAgent.Claude)).Change!);
        await AsAnOlderBuildSetItUp(places, SetupAgent.Claude, path, "PostToolUseFailure");
        var older = _pc.Text(path);
        Assert.Equal(SetupState.Outdated, await service.StateAsync(places, SetupAgent.Claude));

        var update = (await service.PlanUpdateAsync(places, SetupAgent.Claude)).Change!;
        Assert.Equal((older, current), (update.Before, update.After));
        await service.ApplyUpdateAsync(places, SetupAgent.Claude, update);

        Assert.Equal(current, _pc.Text(path));
        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Claude));
        // The backup is still the person's own file: an update makes none over it.
        Assert.Equal(Encoding.UTF8.GetBytes(before), _pc.Files[Backups + "claude-20261129-140000-settings.json"]);
        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, SetupAgent.Claude));
        Assert.Equal(Encoding.UTF8.GetBytes(before), _pc.Files[path]);
    }

    [Fact]
    public async Task A_file_an_older_build_made_is_updated_and_still_deleted_by_remove()
    {
        const string path = "/home/dev/.gemini/settings.json";
        _pc.Dirs.Add("/home/dev/.gemini");
        var service = Service;
        var places = (await service.PlacesAsync())!;
        await service.ApplyAsync(places, SetupAgent.Gemini, (await service.PlanAsync(places, SetupAgent.Gemini)).Change!);
        await AsAnOlderBuildSetItUp(places, SetupAgent.Gemini, path, "AfterTool");
        Assert.Equal(SetupState.Outdated, await service.StateAsync(places, SetupAgent.Gemini));

        await service.ApplyUpdateAsync(places, SetupAgent.Gemini, (await service.PlanUpdateAsync(places, SetupAgent.Gemini)).Change!);
        Assert.Contains("report gemini AfterTool", _pc.Text(path));

        Assert.Equal(SetupProblem.None, await service.RemoveAsync(places, SetupAgent.Gemini));
        Assert.False(_pc.Files.ContainsKey(path));
    }

    [Fact]
    public async Task A_setup_this_build_made_needs_no_update()
    {
        _pc.Files["/home/dev/.claude/settings.json"] = "{\"model\": \"opus\", \"hooks\": {\"Stop\": [{\"hooks\": []}]}}"u8.ToArray();
        _pc.Dirs.Add("/home/dev/.claude");
        var service = Service;
        var places = (await service.PlacesAsync())!;
        await service.ApplyAsync(places, SetupAgent.Claude, (await service.PlanAsync(places, SetupAgent.Claude)).Change!);

        Assert.Equal(SetupState.SetUp, await service.StateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.AlreadySetUp, (await service.PlanUpdateAsync(places, SetupAgent.Claude)).Problem);
    }

    [Fact]
    public async Task A_file_changed_between_showing_the_change_and_the_yes_is_not_overwritten()
    {
        _pc.Files["/home/dev/.claude/settings.json"] = "{\"model\": \"opus\"}"u8.ToArray();
        var service = Service;
        var places = (await service.PlacesAsync())!;
        var plan = await service.PlanAsync(places, SetupAgent.Claude);
        _pc.Files["/home/dev/.claude/settings.json"] = "{\"model\": \"sonnet\"}"u8.ToArray(); // the person, meanwhile

        await Assert.ThrowsAsync<HerdrRpcException>(() => service.ApplyAsync(places, SetupAgent.Claude, plan.Change!));

        Assert.Equal("{\"model\": \"sonnet\"}", _pc.Text("/home/dev/.claude/settings.json"));
        Assert.False(_pc.Files.ContainsKey("/home/dev/.local/share/peguwire/setup/claude.json"));
    }

    [Fact]
    public async Task A_file_peguwire_writes_whole_changed_meanwhile_is_not_overwritten_either()
    {
        // An earlier setup's hooks file (another reporter path), which setting up again replaces whole.
        const string hooks = "/home/dev/.copilot-x/hooks/peguwire.json";
        _pc.Files[hooks] = Encoding.UTF8.GetBytes(SetupPlans.Plan(SetupAgent.Copilot, null, "/old/peguwire").Change!.After);
        var service = Service;
        var places = (await service.PlacesAsync())!;
        var plan = await service.PlanAsync(places, SetupAgent.Copilot);
        Assert.True(plan.Change!.OwnFile);
        // The person points it at their own build meanwhile. (file.edit finds the text read anywhere in the
        // file, so text only added around it would be kept beside the new content, not caught.)
        var mine = _pc.Text(hooks)!.Replace("/old/peguwire", "/opt/mine/peguwire");
        _pc.Files[hooks] = Encoding.UTF8.GetBytes(mine);

        await Assert.ThrowsAsync<HerdrRpcException>(() => service.ApplyAsync(places, SetupAgent.Copilot, plan.Change!));

        Assert.Equal(mine, _pc.Text(hooks));
    }

    [Fact]
    public async Task A_file_that_appeared_after_it_was_read_is_not_overwritten()
    {
        const string plugin = "/home/dev/.config/opencode/plugin/peguwire.js";
        var service = Service;
        var places = (await service.PlacesAsync())!;
        var plan = await service.PlanAsync(places, SetupAgent.OpenCode); // not there yet
        _pc.Files[plugin] = "// the person's own plugin"u8.ToArray();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApplyAsync(places, SetupAgent.OpenCode, plan.Change!));

        Assert.Equal("// the person's own plugin", _pc.Text(plugin));
    }

    const string Reporter = "/home/dev/.local/share/peguwire/bin/peguwire";
    const string Stamp = "/home/dev/.local/share/peguwire/bin/peguwire.sha256";

    [Fact]
    public async Task A_reporter_set_up_by_an_older_app_is_replaced_silently_and_only_once()
    {
        // Set up by an older build: its own copy, and no stamp (older builds wrote none).
        var service = Service;
        var places = (await service.PlacesAsync())!;
        await service.ApplyAsync(places, SetupAgent.Codex, (await service.PlanAsync(places, SetupAgent.Codex)).Change!);
        _pc.Files[Reporter] = "an older reporter"u8.ToArray();
        _pc.Files.Remove(Stamp);
        var settings = _pc.Text("/home/dev/.codex/config.toml");

        Assert.True(await Service.RefreshReporterAsync());

        Assert.Equal("reporter-linux-x64", _pc.Text(Reporter));
        Assert.Equal(2, _pc.Shell.Count(l => l == $"chmod 755 '{Reporter}'")); // the setup's, then the refresh's
        Assert.Equal(settings, _pc.Text("/home/dev/.codex/config.toml")); // the agent's own settings untouched
        Assert.False(await Service.RefreshReporterAsync()); // stamped: the same copy is not written again
    }

    const string VersionFile = "/home/dev/.local/share/peguwire/bin/peguwire.version";

    [Fact]
    public async Task A_reporter_a_newer_app_installed_is_left_alone_and_an_older_ones_replaced()
    {
        var service = Service;
        var places = (await service.PlacesAsync())!;
        await service.ApplyAsync(places, SetupAgent.Codex, (await service.PlanAsync(places, SetupAgent.Codex)).Change!);
        // This app's version, with the stamp of the copy written with it.
        Assert.Equal("1.2.0 " + _pc.Text(Stamp), _pc.Text(VersionFile));

        // A newer app (a laptop updated first) put its own copy there.
        _pc.Files[Reporter] = "a newer reporter"u8.ToArray();
        _pc.Files[Stamp] = "0123"u8.ToArray();
        _pc.Files[VersionFile] = "1.3.0 0123"u8.ToArray();
        Assert.False(await Service.RefreshReporterAsync());
        Assert.Equal("a newer reporter", _pc.Text(Reporter));

        // The same version, built elsewhere: left too, or the two would undo each other at every connection.
        _pc.Files[VersionFile] = "1.2.0 0123"u8.ToArray();
        Assert.False(await Service.RefreshReporterAsync());

        // An app from before the version file replaced that copy, leaving the newer app's file: the file no
        // longer speaks for the copy there, an older one, which is replaced.
        _pc.Files[Reporter] = "an older reporter"u8.ToArray();
        _pc.Files[Stamp] = "4567"u8.ToArray();
        _pc.Files[VersionFile] = "1.3.0 0123"u8.ToArray();
        Assert.True(await Service.RefreshReporterAsync());
        Assert.Equal("reporter-linux-x64", _pc.Text(Reporter));

        // An older app's copy (its version, or none at all) is replaced.
        _pc.Files[Reporter] = "an older reporter"u8.ToArray();
        _pc.Files[Stamp] = "0123"u8.ToArray();
        _pc.Files[VersionFile] = "1.1.9 0123"u8.ToArray();
        Assert.True(await Service.RefreshReporterAsync());
        Assert.Equal("reporter-linux-x64", _pc.Text(Reporter));
        Assert.Equal("1.2.0 " + _pc.Text(Stamp), _pc.Text(VersionFile));
        _pc.Files.Remove(VersionFile);
        _pc.Files[Stamp] = "0123"u8.ToArray();
        Assert.True(await Service.RefreshReporterAsync());
    }

    [Fact]
    public async Task A_computer_where_nothing_was_set_up_gets_no_reporter()
    {
        Assert.False(await Service.RefreshReporterAsync());

        Assert.False(_pc.Files.ContainsKey(Reporter));
    }

    [Fact]
    public async Task An_agent_whose_folder_is_missing_is_not_found()
    {
        var service = Service;
        Assert.Equal(SetupState.NotFound, await service.StateAsync((await service.PlacesAsync())!, SetupAgent.Codex));
    }

    [Fact]
    public async Task On_windows_paths_use_backslashes_and_files_are_deleted_by_del()
    {
        var pc = new FakeComputer(windows: true);
        var service = new AgentSetupService(pc, new Binaries(), new Clock());
        var places = (await service.PlacesAsync())!;

        await service.ApplyAsync(places, SetupAgent.Copilot, (await service.PlanAsync(places, SetupAgent.Copilot)).Change!);
        // Inside a JSON string: its quotes escaped.
        Assert.Contains("\\\"C:/Users/zoe/AppData/Local/Peguwire/bin/peguwire.exe\\\" report copilot sessionStart", pc.Text(@"C:\Users\zoe\.copilot\hooks\peguwire.json"));
        Assert.DoesNotContain(pc.Shell, s => s.StartsWith("chmod", StringComparison.Ordinal));
        await service.RemoveAsync(places, SetupAgent.Copilot);

        Assert.False(pc.Files.ContainsKey(@"C:\Users\zoe\.copilot\hooks\peguwire.json"));
        Assert.Contains(@"del /f /q ""C:\Users\zoe\AppData\Local\Peguwire\setup\copilot.json""", pc.Shell);
    }

    [Fact]
    public async Task A_computer_the_app_carries_no_reporter_for_cannot_report()
    {
        var places = ComputerPlaces.FromUnix("/Users/z|/Users/z/.local/share|arm64||||/Users/z/.config|Darwin")!;
        Assert.False(Service.CanReport(places));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.ApplyAsync(places, SetupAgent.Claude, SetupPlans.Plan(SetupAgent.Claude, null, places.Reporter).Change!));
    }

    [Fact]
    public void A_record_reads_back_as_written_and_a_strange_one_is_not_trusted()
    {
        var record = new SetupRecord(SetupAgent.Codex, "/p", false, false, [new Undo("a\r\n\"b\"", "")], "/b");
        Assert.Equivalent(record, AgentSetupService.Deserialize(Encoding.UTF8.GetString(AgentSetupService.Serialize(record))));
        Assert.Null(AgentSetupService.Deserialize("{\"v\": 2}"));
        Assert.Null(AgentSetupService.Deserialize("not json"));
    }

    [Theory]
    [InlineData("/home/o'brien/x", "'/home/o'\\''brien/x'")]
    [InlineData("/a b/$HOME", "'/a b/$HOME'")]
    public void A_path_reaches_sh_as_one_word(string path, string expected) => Assert.Equal(expected, AgentSetupService.Sh(path));
}
