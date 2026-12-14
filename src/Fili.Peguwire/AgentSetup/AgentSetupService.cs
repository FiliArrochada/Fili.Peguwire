using System.Globalization;
using System.Text;
using System.Text.Json;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.AgentSetup;

/// <summary>A computer's files and shell, through its own Herdr Core (<c>file.*</c>, <c>machine.exec</c>).</summary>
public interface IComputerFiles
{
    /// <summary>What <paramref name="line"/> printed in the computer's shell; null when it failed there.</summary>
    Task<string?> ShellAsync(string line);

    /// <summary>A text file; null when there is none.</summary>
    Task<string?> ReadAsync(string path);

    /// <summary>Writes a file whole, making its folders (the core swaps it in, never half).</summary>
    Task WriteAsync(string path, byte[] data);

    /// <summary>Replaces each <c>Old</c>, found exactly once, with its <c>New</c>: all or none.</summary>
    Task EditAsync(string path, IReadOnlyList<FileEdit> edits);
}

/// <summary>The reporter program built for a platform (<c>win-x64</c>, <c>linux-arm64</c>, ...); null when this app does not carry it.</summary>
public interface IReporterBinaries
{
    byte[]? For(string rid);

    /// <summary>The version these reporters were built as; null when unknown (then nothing newer is told apart).</summary>
    Version? Version { get; }
}

/// <summary>
/// The reporters shipped beside the app, <c>reporters/&lt;rid&gt;/peguwire[.exe]</c> (the desktop's
/// build puts them there). A phone or a page carries none, so it offers no setup.
/// </summary>
public sealed class ShippedReporters(string? folder = null) : IReporterBinaries
{
    readonly string _folder = folder ?? Path.Combine(AppContext.BaseDirectory, "reporters");

    public byte[]? For(string rid)
    {
        var path = Path.Combine(_folder, rid, rid.StartsWith("win", StringComparison.Ordinal) ? "peguwire.exe" : "peguwire");
        try
        {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The app's own version: the reporters ship built with it.</summary>
    public Version? Version { get; } = typeof(ShippedReporters).Assembly.GetName().Version;

    /// <summary>True when any reporter shipped (the Agents settings tab shows only then).</summary>
    public bool Any => Directory.Exists(_folder) && Directory.EnumerateFiles(_folder, "peguwire*", SearchOption.AllDirectories).Any();
}

/// <summary>Where things are on one computer, as its shell says.</summary>
public sealed record ComputerPlaces(bool Windows, string Rid, string Home, string Data, string Config,
    string? ClaudeDir, string? CodexDir, string? CopilotDir)
{
    public char Sep => Windows ? '\\' : '/';

    public string Join(params string[] parts) => string.Join(Sep, parts.Select((p, i) => i == 0 ? p.TrimEnd('/', '\\') : p.Trim('/', '\\')));

    /// <summary>Peguwire's own folder there: the reporter, the record of each setup, the backups.</summary>
    public string Peguwire => Windows ? Join(Data, "Peguwire") : Join(Data, "peguwire");

    public string Reporter => Join(Peguwire, "bin", Windows ? "peguwire.exe" : "peguwire");

    /// <summary>Beside the reporter: the SHA-256 of the copy installed, so a newer one is told without reading the program back.</summary>
    public string ReporterStamp => Join(Peguwire, "bin", "peguwire.sha256");

    /// <summary>
    /// Beside the reporter: the version of the app that installed it, so an older app leaves a newer copy
    /// alone (owner, 2026-12-14). Name and format (<c>major.minor.patch</c>) frozen once published.
    /// </summary>
    public string ReporterVersion => Join(Peguwire, "bin", "peguwire.version");

    /// <summary>The agent's own folder; it is installed (has run) when that exists.</summary>
    public string AgentDir(SetupAgent agent) => agent switch
    {
        SetupAgent.Claude => ClaudeDir ?? Join(Home, ".claude"),
        SetupAgent.Codex => CodexDir ?? Join(Home, ".codex"),
        SetupAgent.Gemini => Join(Home, ".gemini"),
        SetupAgent.OpenCode => Join(Config, "opencode"),
        SetupAgent.Kilo => Join(Config, "kilo"),
        SetupAgent.Qwen => Join(Home, ".qwen"),
        SetupAgent.Droid => Join(Home, ".factory"),
        SetupAgent.Grok => Join(Home, ".grok"),
        SetupAgent.Kimi => Join(Home, ".kimi-code"),
        SetupAgent.Vibe => Join(Home, ".vibe"),
        SetupAgent.Cursor => Join(Home, ".cursor"),
        SetupAgent.Kiro => Join(Home, ".kiro"),
        SetupAgent.Pi => Join(Home, ".pi", "agent"),
        SetupAgent.Junie => Join(Home, ".junie"),
        // Goose's own settings (installed when there); its hooks go in a plugin under ~/.agents.
        SetupAgent.Goose => Join(Config, "goose"),
        SetupAgent.OpenHands => Join(Home, ".openhands"),
        SetupAgent.Cline => Join(Home, ".cline"),
        SetupAgent.Hermes => Join(Home, ".hermes"),
        // Its home: %APPDATA%\reasonix on Windows (its CONFIG_PATHS), ~/.reasonix elsewhere.
        // Its own folder (installed when there); its hooks are in ~/.gemini/config, which it shares.
        SetupAgent.Antigravity => Join(Home, ".gemini", "antigravity-cli"),
        SetupAgent.Reasonix => Windows ? Join(Home, "AppData", "Roaming", "reasonix") : Join(Home, ".reasonix"),
        SetupAgent.Copilot => CopilotDir ?? Join(Home, ".copilot"),
        _ => throw new ArgumentOutOfRangeException(nameof(agent)),
    };

    /// <summary>The file setup changes (user-wide: every project of the person's).</summary>
    public string SettingsFile(SetupAgent agent) => agent switch
    {
        SetupAgent.Claude => Join(AgentDir(agent), "settings.json"),
        SetupAgent.Codex => Join(AgentDir(agent), "config.toml"),
        SetupAgent.Gemini or SetupAgent.Qwen or SetupAgent.Droid => Join(AgentDir(agent), "settings.json"),
        SetupAgent.Grok => Join(AgentDir(agent), "hooks", "peguwire.json"),
        SetupAgent.Kimi => Join(AgentDir(agent), "config.toml"),
        SetupAgent.Vibe => Join(AgentDir(agent), "hooks.toml"),
        SetupAgent.Cursor => Join(AgentDir(agent), "hooks.json"),
        SetupAgent.Kiro => Join(AgentDir(agent), "hooks", "peguwire.json"),
        SetupAgent.Pi => Join(AgentDir(agent), "extensions", "peguwire.js"),
        SetupAgent.Junie => Join(AgentDir(agent), "config.json"),
        SetupAgent.Goose => Join(Home, ".agents", "plugins", "peguwire", "hooks", "hooks.json"),
        SetupAgent.OpenHands => Join(AgentDir(agent), "hooks.json"),
        SetupAgent.Cline => Join(AgentDir(agent), "hooks", "TaskComplete"),
        SetupAgent.Hermes => Join(AgentDir(agent), "config.yaml"),
        SetupAgent.Reasonix => Join(AgentDir(agent), "settings.json"),
        SetupAgent.Antigravity => Join(Home, ".gemini", "config", "hooks.json"),
        SetupAgent.OpenCode or SetupAgent.Kilo => Join(AgentDir(agent), "plugin", "peguwire.js"),
        SetupAgent.Copilot => Join(AgentDir(agent), "hooks", "peguwire.json"),
        _ => throw new ArgumentOutOfRangeException(nameof(agent)),
    };

    /// <summary>Where <see cref="SetupPlans.Companion"/>'s file goes: beside the settings file, in the same plugin.</summary>
    public string? CompanionFile(SetupAgent agent) => agent switch
    {
        SetupAgent.Goose => Join(Home, ".agents", "plugins", "peguwire", ".goose-plugin", "plugin.json"),
        SetupAgent.Cline => Join(AgentDir(agent), "hooks", "TaskStart"),
        _ => null,
    };

    /// <summary>
    /// Where *Teach agents Peguwire* writes the agent's skill (design 21 §10.2): <c>peguwire/SKILL.md</c> in its
    /// own user-wide skills folder; null for an agent with no skills of its own (not offered). Antigravity's is
    /// under <c>~/.gemini/config</c>, apart from Gemini CLI's.
    /// </summary>
    public string? SkillFile(SetupAgent agent) => agent switch
    {
        SetupAgent.Claude or SetupAgent.Codex or SetupAgent.Copilot => Join(AgentDir(agent), "skills", Workspaces.AgentSkill.Name, "SKILL.md"),
        SetupAgent.OpenCode => Join(AgentDir(agent), "skills", Workspaces.AgentSkill.Name, "SKILL.md"),
        SetupAgent.Gemini => Join(Home, ".gemini", "skills", Workspaces.AgentSkill.Name, "SKILL.md"),
        SetupAgent.Antigravity => Join(Home, ".gemini", "config", "skills", Workspaces.AgentSkill.Name, "SKILL.md"),
        _ => null,
    };

    /// <summary>
    /// Beside the setup records: the SHA-256 of the skill Peguwire wrote for the agent, so a skill changed
    /// since is told apart and left alone. Name frozen once published.
    /// </summary>
    public string SkillRecord(SetupAgent agent) => Join(Peguwire, "setup", Name(agent) + ".skill.sha256");

    public string Record(SetupAgent agent) => Join(Peguwire, "setup", Name(agent) + ".json");

    public static string Name(SetupAgent agent) => agent.ToString().ToLowerInvariant();

    /// <summary>Run by <c>%COMSPEC% /d /s /c</c>: home, local app data, processor, and the agents' own overrides.</summary>
    public const string WindowsLine = "echo %USERPROFILE%^|%LOCALAPPDATA%^|%PROCESSOR_ARCHITECTURE%^|%CLAUDE_CONFIG_DIR%^|%CODEX_HOME%^|%COPILOT_HOME%^|%XDG_CONFIG_HOME%";

    /// <summary>Run by <c>sh -c</c>: the same, XDG folders with their defaults.</summary>
    public const string UnixLine = "printf '%s|%s|%s|%s|%s|%s|%s|%s' \"$HOME\" \"${XDG_DATA_HOME:-$HOME/.local/share}\" \"$(uname -m)\" \"$CLAUDE_CONFIG_DIR\" \"$CODEX_HOME\" \"$COPILOT_HOME\" \"${XDG_CONFIG_HOME:-$HOME/.config}\" \"$(uname -s)\"";

    /// <summary>The places from <see cref="WindowsLine"/>'s output; null when it was not Windows' shell.</summary>
    public static ComputerPlaces? FromWindows(string? output)
    {
        var f = (output ?? "").Trim().Split('|');
        if (f.Length != 7 || f[0].Length < 3 || f[0].Contains('%') || f[0].StartsWith('/') || f[1].Contains('%'))
            return null;
        string? Set(string v) => v.Length > 0 && !v.Contains('%') ? v : null;
        var rid = f[2].Equals("ARM64", StringComparison.OrdinalIgnoreCase) ? "win-arm64" : "win-x64";
        return new ComputerPlaces(true, rid, f[0], f[1], Set(f[6]) ?? f[0] + @"\.config", Set(f[3]), Set(f[4]), Set(f[5]));
    }

    /// <summary>The places from <see cref="UnixLine"/>'s output; null unless it names an absolute home.</summary>
    public static ComputerPlaces? FromUnix(string? output)
    {
        var f = (output ?? "").Split('|');
        if (f.Length != 8 || !f[0].StartsWith('/') || !f[1].StartsWith('/'))
            return null;
        string? Set(string v) => v.StartsWith('/') ? v : null;
        var arch = f[2].Trim() switch { "aarch64" or "arm64" => "arm64", "x86_64" or "amd64" => "x64", var other => other };
        var os = f[7].Trim() == "Darwin" ? "osx" : "linux";
        return new ComputerPlaces(false, $"{os}-{arch}", f[0], f[1], Set(f[6]) ?? f[0] + "/.config", Set(f[3]), Set(f[4]), Set(f[5]));
    }
}

/// <summary>How an agent's reporting stands on a computer.</summary>
public enum SetupState
{
    /// <summary>The agent's folder is not there: not installed, or never run.</summary>
    NotFound,
    NotSetUp,
    SetUp,
    /// <summary>Set up by Peguwire, but what it added was changed since: Remove would have to guess.</summary>
    Changed,
    /// <summary>
    /// Set up, by an older build that added less than this one would (design 27: the hook for a failed tool
    /// call): reporting works, and an *Update* adds the rest.
    /// </summary>
    Outdated,
}

/// <summary>What Peguwire did to one agent's settings: kept on that computer, so Remove works from any viewer.</summary>
public sealed record SetupRecord(SetupAgent Agent, string Path, bool Created, bool OwnFile, IReadOnlyList<Undo> Undo, string? Backup);

/// <summary>
/// Sets up reporting on one computer (docs/design/22 §L step 3, D9, D18): the reporter is copied
/// there, the agent's settings are backed up and changed by insertion only, and a record of the
/// change is kept there so Remove gives the file back byte for byte. Nothing happens without the
/// person's yes (the view shows the change first).
/// </summary>
public sealed partial class AgentSetupService(IComputerFiles files, IReporterBinaries binaries, TimeProvider? clock = null)
{
    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    ComputerPlaces? _places;

    /// <summary>The computer's places, asked once.</summary>
    public async Task<ComputerPlaces?> PlacesAsync() =>
        _places ??= ComputerPlaces.FromWindows(await files.ShellAsync(ComputerPlaces.WindowsLine).ConfigureAwait(false))
                    ?? ComputerPlaces.FromUnix(await files.ShellAsync(ComputerPlaces.UnixLine).ConfigureAwait(false));

    /// <summary>True when this app carries a reporter for that computer.</summary>
    public bool CanReport(ComputerPlaces places) => binaries.For(places.Rid) is not null;

    /// <summary>How <paramref name="agent"/>'s reporting stands.</summary>
    public async Task<SetupState> StateAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (await ReadRecordAsync(places, agent).ConfigureAwait(false) is { } record)
        {
            var text = await files.ReadAsync(record.Path).ConfigureAwait(false);
            var there = text is not null && (record.OwnFile ? SetupPlans.IsOurs(text) : SetupPlans.StillThere(text, record.Undo));
            if (!there || !await CompanionIsOursAsync(places, agent).ConfigureAwait(false))
                return SetupState.Changed;
            return UpdateOf(record, text!, places.Reporter) is null ? SetupState.SetUp : SetupState.Outdated;
        }
        return await ExistsAsync(places, places.AgentDir(agent)).ConfigureAwait(false) ? SetupState.NotSetUp : SetupState.NotFound;
    }

    /// <summary>The change setting up would make, from the file as it is now.</summary>
    public async Task<SetupPlan> PlanAsync(ComputerPlaces places, SetupAgent agent)
    {
        // Hook programs are made executable with chmod: not on Windows.
        if (places.Windows && SetupPlans.Executable(agent))
            return SetupPlan.Refuse(SetupProblem.NotOnThisSystem);
        // A companion file there already that is not Peguwire's is the person's: never written over.
        if (places.CompanionFile(agent) is { } companion && await files.ReadAsync(companion).ConfigureAwait(false) is { } there && !SetupPlans.IsOurs(there))
            return SetupPlan.Refuse(SetupProblem.NotOurs);
        return SetupPlans.Plan(agent, await files.ReadAsync(places.SettingsFile(agent)).ConfigureAwait(false), places.Reporter);
    }

    /// <summary>True when the agent has no companion file, or it is there and Peguwire's own.</summary>
    async Task<bool> CompanionIsOursAsync(ComputerPlaces places, SetupAgent agent) =>
        places.CompanionFile(agent) is not { } companion
        || await files.ReadAsync(companion).ConfigureAwait(false) is { } text && SetupPlans.IsOurs(text);

    /// <summary>
    /// The change an *Update* would make (<see cref="SetupState.Outdated"/>), from the file as it is now; a
    /// refusal when there is none to make or what Peguwire added was changed since.
    /// </summary>
    public async Task<SetupPlan> PlanUpdateAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (await ReadRecordAsync(places, agent).ConfigureAwait(false) is not { } record)
            return SetupPlan.Refuse(SetupProblem.Changed);
        var text = await files.ReadAsync(record.Path).ConfigureAwait(false);
        if (text is null || !(record.OwnFile ? SetupPlans.IsOurs(text) : SetupPlans.StillThere(text, record.Undo)))
            return SetupPlan.Refuse(SetupProblem.Changed);
        return UpdateOf(record, text, places.Reporter) is { } change ? new SetupPlan(change) : SetupPlan.Refuse(SetupProblem.AlreadySetUp);
    }

    /// <summary>Makes an *Update* planned by <see cref="PlanUpdateAsync"/> (and shown): as a setup, keeping whether Peguwire made the file.</summary>
    public async Task ApplyUpdateAsync(ComputerPlaces places, SetupAgent agent, SettingsChange change)
    {
        var record = await ReadRecordAsync(places, agent).ConfigureAwait(false) ?? throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
        await ApplyAsync(places, agent, change, record.Created, record).ConfigureAwait(false);
    }

    /// <summary>
    /// What setting up afresh would change in <paramref name="text"/>, a file Peguwire set up (its pieces all
    /// there): null when nothing. Never an insertion into what an older build inserted (that piece's undo
    /// would no longer match): Peguwire's pieces are taken out, which gives back the person's own file as it
    /// is now, and this build's setup is planned on that. Its undo is again from the person's file, so Remove
    /// still gives it back byte for byte. A file Peguwire writes whole is simply this build's version.
    /// </summary>
    internal static SettingsChange? UpdateOf(SetupRecord record, string text, string reporter)
    {
        if (record.OwnFile)
            return SetupPlans.Plan(record.Agent, text, reporter).Change is { } own ? own : null;
        if (SetupPlans.Undo(text, record.Undo) is not { } theirs)
            return null;
        var plan = SetupPlans.Plan(record.Agent, record.Created && theirs.Length == 0 ? null : theirs, reporter);
        return plan.Change is { } fresh && fresh.After != text ? fresh with { Before = text } : null;
    }

    /// <summary>
    /// Makes <paramref name="change"/> (planned by <see cref="PlanAsync"/> and shown to the person):
    /// copies the reporter, backs the file up, writes. If the file changed since it was read, the core
    /// refuses the edit and nothing is written (<see cref="HerdrException"/>).
    /// </summary>
    public async Task ApplyAsync(ComputerPlaces places, SetupAgent agent, SettingsChange change) =>
        await ApplyAsync(places, agent, change, change.Before is null, updating: null).ConfigureAwait(false);

    /// <summary>
    /// As <see cref="ApplyAsync(ComputerPlaces, SetupAgent, SettingsChange)"/>. <paramref name="created"/>: Peguwire
    /// made the file (Remove deletes it). <paramref name="updating"/>: the setup an *Update* replaces, whose backup
    /// of the person's own file is kept (a new one would hold Peguwire's older pieces).
    /// </summary>
    async Task ApplyAsync(ComputerPlaces places, SetupAgent agent, SettingsChange change, bool created, SetupRecord? updating)
    {
        await InstallReporterAsync(places).ConfigureAwait(false);
        var path = places.SettingsFile(agent);
        var backup = updating?.Backup;
        if (updating is null && change.Before is { Length: > 0 } before)
        {
            var stamp = _clock.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var folder = places.Join(places.Peguwire, "backup");
            backup = places.Join(folder, $"{ComputerPlaces.Name(agent)}-{stamp}-{Path.GetFileName(path.Replace('\\', '/'))}");
            // A settings file may hold keys. On Unix a file the core writes comes readable by the group
            // (seen: 664), so the folder is made the person's alone first, or nothing is written; on
            // Windows it is under local app data, the person's own.
            if (!places.Windows && await files.ShellAsync($"mkdir -p -m 700 {Sh(folder)} && chmod 700 {Sh(folder)}").ConfigureAwait(false) is null)
                throw new InvalidOperationException("the backup folder could not be made private");
            await files.WriteAsync(backup, Encoding.UTF8.GetBytes(before)).ConfigureAwait(false);
            if (!places.Windows)
                await files.ShellAsync($"chmod 600 {Sh(backup)}").ConfigureAwait(false);
            await PruneBackupsAsync(places, agent, folder).ConfigureAwait(false);
        }

        // The whole file as read is the edit's "old": had anything changed it since, the core finds no match and
        // writes nothing. A file Peguwire writes whole too (an earlier version of its own; design 22d step 4).
        if (change.Before is { Length: > 0 } read)
            await files.EditAsync(path, [new FileEdit(read, change.After)]).ConfigureAwait(false);
        else
        {
            // Missing or empty when read: one that appeared or filled since is the person's, never written over.
            // (The core has no create-only write, so this narrows the race rather than closing it.)
            if ((await files.ReadAsync(path).ConfigureAwait(false) ?? "") != (change.Before ?? ""))
                throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
            await files.WriteAsync(path, Encoding.UTF8.GetBytes(change.After)).ConfigureAwait(false);
        }

        // Its companion (Goose's plugin manifest, Cline's TaskStart) after it, never over one of the person's
        // (PlanAsync refused that).
        var companion = places.CompanionFile(agent);
        if (companion is not null && SetupPlans.Companion(agent, places.Reporter) is { } companionText)
        {
            var there = await files.ReadAsync(companion).ConfigureAwait(false);
            if (there is not null && !SetupPlans.IsOurs(there))
                throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
            if (there != companionText)
                await files.WriteAsync(companion, Encoding.UTF8.GetBytes(companionText)).ConfigureAwait(false);
        }
        // Programs the agent runs: a file the core writes is not executable (seen: 664), and one that is not
        // runs nothing. No record is kept until they are.
        if (SetupPlans.Executable(agent) && !places.Windows)
        {
            var programs = companion is null ? Sh(path) : $"{Sh(path)} {Sh(companion)}";
            if (await files.ShellAsync($"chmod 755 {programs}").ConfigureAwait(false) is null)
                throw new InvalidOperationException("the hook programs could not be made executable");
        }

        var record = new SetupRecord(agent, path, created, change.OwnFile, change.Undo, backup);
        await files.WriteAsync(places.Record(agent), Serialize(record)).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes reporting out again: what was inserted is removed, a file Peguwire made is deleted. Null
    /// when done; else why not (the file changed where Peguwire wrote: the backup is named then).
    /// </summary>
    public async Task<SetupProblem> RemoveAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (await ReadRecordAsync(places, agent).ConfigureAwait(false) is not { } record)
            return SetupProblem.None;
        var text = await files.ReadAsync(record.Path).ConfigureAwait(false);
        if (text is not null)
        {
            if (record.OwnFile || record.Created)
            {
                // Made by Peguwire: deleted, unless someone has made it theirs since.
                var restored = record.OwnFile ? (SetupPlans.IsOurs(text) ? "" : null) : SetupPlans.Undo(text, record.Undo);
                if (restored is null)
                    return SetupProblem.Changed;
                if (restored.Length == 0)
                    await DeleteAsync(places, record.Path).ConfigureAwait(false);
                else
                    await files.EditAsync(record.Path, record.Undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
            }
            else
            {
                if (!SetupPlans.StillThere(text, record.Undo))
                    return SetupProblem.Changed;
                await files.EditAsync(record.Path, record.Undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
            }
        }
        if (places.CompanionFile(agent) is { } companion && await files.ReadAsync(companion).ConfigureAwait(false) is { } own && SetupPlans.IsOurs(own))
        {
            await DeleteAsync(places, companion).ConfigureAwait(false);
            // Goose's plugin folders go too, when nothing else is in them (rmdir takes only an empty one).
            if (!places.Windows && agent == SetupAgent.Goose)
            {
                var manifestDir = Path.GetDirectoryName(companion)!.Replace('\\', '/');
                var hooksDir = Path.GetDirectoryName(record.Path)!.Replace('\\', '/');
                var pluginDir = Path.GetDirectoryName(manifestDir)!.Replace('\\', '/');
                await files.ShellAsync($"rmdir {Sh(manifestDir)} {Sh(hooksDir)} {Sh(pluginDir)} 2>/dev/null; true").ConfigureAwait(false);
            }
        }
        await DeleteAsync(places, places.Record(agent)).ConfigureAwait(false);
        return SetupProblem.None;
    }

    /// <summary>How many backups of each agent's settings are kept: the newest, which Remove names, and a few before it.</summary>
    public const int BackupsKept = 3;

    /// <summary>
    /// Deletes all but the newest <see cref="BackupsKept"/> of <paramref name="agent"/>'s backups (every
    /// setup made one, and none was ever deleted). Only Peguwire's own files in its own folder, by the
    /// names it gives them (<c>&lt;agent&gt;-&lt;yyyyMMdd-HHmmss&gt;-&lt;file&gt;</c>), whose time orders them.
    /// </summary>
    async Task PruneBackupsAsync(ComputerPlaces places, SetupAgent agent, string folder)
    {
        var listing = await files.ShellAsync(places.Windows ? $"dir /b \"{folder}\"" : $"ls -1 -- {Sh(folder)}").ConfigureAwait(false);
        var prefix = ComputerPlaces.Name(agent) + "-";
        var ours = (listing ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && BackupName().IsMatch(n[prefix.Length..]))
            .Order(StringComparer.Ordinal).ToList();
        foreach (var old in ours.Take(Math.Max(0, ours.Count - BackupsKept)))
            await DeleteAsync(places, places.Join(folder, old)).ConfigureAwait(false);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d{8}-\d{6}-[^\\/]+$")]
    private static partial System.Text.RegularExpressions.Regex BackupName();

    /// <summary>The backup Remove points the person to when it cannot undo by itself.</summary>
    public async Task<string?> BackupOfAsync(ComputerPlaces places, SetupAgent agent) =>
        (await ReadRecordAsync(places, agent).ConfigureAwait(false))?.Backup;

    /// <summary>Copies the reporter there (every setup: an update brings its new one), makes it runnable and stamps it.</summary>
    async Task InstallReporterAsync(ComputerPlaces places)
    {
        var bytes = binaries.For(places.Rid) ?? throw new InvalidOperationException($"no reporter for {places.Rid}");
        await files.WriteAsync(places.Reporter, bytes).ConfigureAwait(false);
        // A new file arrives without execute permission on Unix (seen: mode 664).
        if (!places.Windows && await files.ShellAsync($"chmod 755 {Sh(places.Reporter)}").ConfigureAwait(false) is null)
            throw new InvalidOperationException("chmod failed");
        await files.WriteAsync(places.ReporterStamp, Encoding.ASCII.GetBytes(Stamp(bytes))).ConfigureAwait(false);
        // The version with the stamp of the copy it came with: an app from before this file replaces the copy
        // but not the file, and the stamps then differ, so the file says nothing about the copy there.
        if (binaries.Version is { } version)
            await files.WriteAsync(places.ReporterVersion, Encoding.ASCII.GetBytes($"{version.ToString(3)} {Stamp(bytes)}")).ConfigureAwait(false);
    }

    /// <summary>The version of the app that installed the copy there, when <c>peguwire.version</c> speaks for that copy.</summary>
    async Task<Version?> InstalledByAsync(ComputerPlaces places, string? stamp)
    {
        var parts = (await files.ReadAsync(places.ReporterVersion).ConfigureAwait(false))?.Trim().Split(' ');
        return parts is [var number, var itsStamp] && itsStamp == stamp && Version.TryParse(number, out var version) ? version : null;
    }

    static string Stamp(byte[] reporter) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(reporter));

    /// <summary>
    /// Replaces the reporter on that computer with this app's when it differs (owner, 2026-12-02, D23:
    /// silently): an agent set up there keeps running the copy it was set up with, so without this a fix in
    /// the reporter would reach it only through Remove and Set up. Only Peguwire's own program file and its
    /// stamp are written, never an agent's settings; and only where an agent was set up (a setup record),
    /// so a computer that never opted in gets nothing. True when it was replaced. A copy in use refuses the
    /// write on Windows (a hook running it): it is tried again at the next connection.
    /// </summary>
    public async Task<bool> RefreshReporterAsync()
    {
        if (await PlacesAsync().ConfigureAwait(false) is not { } places || binaries.For(places.Rid) is not { } bytes)
            return false;
        // Set up to report, or taught (the skill names this copy).
        var setUp = false;
        foreach (var agent in Enum.GetValues<SetupAgent>())
            setUp |= await ReadRecordAsync(places, agent).ConfigureAwait(false) is not null
                     || (places.SkillFile(agent) is not null && await files.ReadAsync(places.SkillRecord(agent)).ConfigureAwait(false) is not null);
        var stamp = (await files.ReadAsync(places.ReporterStamp).ConfigureAwait(false))?.Trim();
        if (!setUp || stamp == Stamp(bytes))
            return false;
        // Replaced only by a newer app's (owner, 2026-12-14): a laptop updated before this desktop keeps its
        // copy, and two builds of one version do not undo each other at every connection. No version that
        // speaks for the copy there: an older app's.
        if (binaries.Version is { } ours && await InstalledByAsync(places, stamp).ConfigureAwait(false) is { } theirs
            && theirs >= new Version(ours.ToString(3)))
            return false;
        await InstallReporterAsync(places).ConfigureAwait(false);
        return true;
    }

    async Task<bool> ExistsAsync(ComputerPlaces places, string dir) =>
        (await files.ShellAsync(places.Windows ? $"if exist \"{dir}\\\" (echo 1) else (echo 0)" : $"[ -d {Sh(dir)} ] && echo 1 || echo 0").ConfigureAwait(false))?.Trim() == "1";

    Task DeleteAsync(ComputerPlaces places, string path) =>
        files.ShellAsync(places.Windows ? $"del /f /q \"{path}\"" : $"rm -f -- {Sh(path)}");

    /// <summary>A word for <c>sh</c>: single-quoted, its own quotes closed and escaped.</summary>
    internal static string Sh(string value) => "'" + value.Replace("'", "'\\''") + "'";

    async Task<SetupRecord?> ReadRecordAsync(ComputerPlaces places, SetupAgent agent)
    {
        var text = await files.ReadAsync(places.Record(agent)).ConfigureAwait(false);
        return text is null ? null : Deserialize(text);
    }

    internal static byte[] Serialize(SetupRecord r)
    {
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteNumber("v", 1);
            w.WriteString("agent", ComputerPlaces.Name(r.Agent));
            w.WriteString("path", r.Path);
            w.WriteBoolean("created", r.Created);
            w.WriteBoolean("ownFile", r.OwnFile);
            if (r.Backup is { } backup)
                w.WriteString("backup", backup);
            w.WriteStartArray("undo");
            foreach (var u in r.Undo)
            {
                w.WriteStartObject();
                w.WriteString("find", u.Find);
                w.WriteString("replace", u.Replace);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return buffer.ToArray();
    }

    /// <summary>A record this app can trust; null for anything else (then Remove does nothing rather than guess).</summary>
    internal static SetupRecord? Deserialize(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var r = doc.RootElement;
            if (r.GetProperty("v").GetInt32() != 1 || !Enum.TryParse<SetupAgent>(r.GetProperty("agent").GetString(), ignoreCase: true, out var agent))
                return null;
            var undo = r.GetProperty("undo").EnumerateArray()
                .Select(u => new Undo(u.GetProperty("find").GetString()!, u.GetProperty("replace").GetString()!)).ToList();
            return new SetupRecord(agent, r.GetProperty("path").GetString()!, r.GetProperty("created").GetBoolean(), r.GetProperty("ownFile").GetBoolean(),
                undo, r.TryGetProperty("backup", out var b) ? b.GetString() : null);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// <summary><see cref="IComputerFiles"/> through a computer's core connection.</summary>
public sealed class CoreComputerFiles(ConnectionSupervisor supervisor) : IComputerFiles
{
    HerdrConnection Core => supervisor.Current ?? throw new HerdrException("not connected");

    public async Task<string?> ShellAsync(string line)
    {
        var result = await Core.Machines.ExecAsync(new ExecOptions { Line = line, Timeout = TimeSpan.FromSeconds(15) }).ConfigureAwait(false);
        return result.Code == 0 ? Encoding.UTF8.GetString(result.Stdout) : null;
    }

    public async Task<string?> ReadAsync(string path)
    {
        try
        {
            return (await Core.Files.ReadAsync(path).ConfigureAwait(false)).Text;
        }
        catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.NotFound)
        {
            return null;
        }
    }

    public Task WriteAsync(string path, byte[] data) => Core.Files.WriteAsync(path, data);

    public Task EditAsync(string path, IReadOnlyList<FileEdit> edits) => Core.Files.EditAsync(path, edits);
}
