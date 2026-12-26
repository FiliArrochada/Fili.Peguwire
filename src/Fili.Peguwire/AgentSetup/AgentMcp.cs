using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.AgentSetup;

/// <summary>How Peguwire's MCP server stands in an agent's settings on a computer (D104).</summary>
public enum McpState
{
    /// <summary>Not offered for the agent, or its settings file is not there (the agent never started).</summary>
    NotFound,
    NotAdded,
    /// <summary>Added by Peguwire and still there as it was written.</summary>
    Added,
    /// <summary>Added by Peguwire, but changed since: Remove would have to guess.</summary>
    Changed,
    /// <summary>A server of Peguwire's name the person added (by hand or <c>claude mcp add</c>): theirs, left alone.</summary>
    Theirs,
}

/// <summary>What adding the server would change: the file as read and as it will be, and how to undo it.</summary>
public sealed record McpChange(SetupAgent Agent, string Path, SettingsChange Change);

/// <summary>
/// Settings › Agents › *Peguwire's tools* (D104): Peguwire's MCP server, <c>peguwire mcp</c>, added to an agent's
/// user-wide MCP settings through that computer's core, as reporting is set up: shown and confirmed first,
/// inserted only, and taken out byte for byte by Remove, from a record kept on that computer
/// (<see cref="ComputerPlaces.McpRecord"/>). The program it runs is copied there as for reporting.
/// </summary>
public sealed partial class AgentSetupService
{
    /// <summary>How the server stands for <paramref name="agent"/>.</summary>
    public async Task<McpState> McpStateAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (SetupPlans.Kind(agent).Mcp is not { } mcp || await McpFileAsync(places, agent).ConfigureAwait(false) is not { } file)
            return McpState.NotFound;
        var text = file.Text;
        if (await ReadMcpRecordAsync(places, agent).ConfigureAwait(false) is { } record)
            return text is not null && UndoOf(mcp, text, record) is not null ? McpState.Added : McpState.Changed;
        if (text is null)
            return await MayCreateAsync(places, agent, mcp).ConfigureAwait(false) ? McpState.NotAdded : McpState.NotFound;
        return mcp.Plan(text, places.Reporter).Problem is SetupProblem.AlreadySetUp or SetupProblem.NotOurs ? McpState.Theirs : McpState.NotAdded;
    }

    /// <summary>What adding the server would insert, from the file as it is now; or why there is nothing to.</summary>
    public async Task<(McpChange? Change, SetupProblem Problem)> PlanMcpAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (SetupPlans.Kind(agent).Mcp is not { } mcp || await McpFileAsync(places, agent).ConfigureAwait(false) is not { } file)
            return (null, SetupProblem.NotOnThisSystem);
        if (file.Text is null && !await MayCreateAsync(places, agent, mcp).ConfigureAwait(false))
            return (null, SetupProblem.Unreadable);
        var plan = mcp.Plan(file.Text, places.Reporter);
        return plan.Change is { } change ? (new McpChange(agent, file.Path, change), SetupProblem.None) : (null, plan.Problem);
    }

    /// <summary>The settings file is missing and Peguwire may make it: the agent makes it only with a first server, and its folder is there.</summary>
    async Task<bool> MayCreateAsync(ComputerPlaces places, SetupAgent agent, McpSettings mcp) =>
        mcp.CreatesFile && await ExistsAsync(places, places.AgentDir(agent)).ConfigureAwait(false);

    /// <summary>
    /// The agent's MCP settings file and its text (null text when it is not there): <see cref="ComputerPlaces.McpFile"/>,
    /// or the agent's other file (<see cref="McpSettings.OtherFile"/>) when only that one is there. Null when not offered.
    /// </summary>
    async Task<(string Path, string? Text)?> McpFileAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (places.McpFile(agent) is not { } path || SetupPlans.Kind(agent).Mcp is not { } mcp)
            return null;
        var text = await files.ReadAsync(path).ConfigureAwait(false);
        if (text is null && mcp.OtherFile?.Invoke(places, places.AgentDir(agent)) is { } other
            && await files.ReadAsync(other).ConfigureAwait(false) is { } otherText)
            return (other, otherText);
        return (path, text);
    }

    /// <summary>
    /// Adds a server planned by <see cref="PlanMcpAsync"/> (and shown): the program first, then the insertion, then
    /// its record. The agent rewrites its file often, so the edit is anchored on the text around the insertion
    /// rather than the whole file; had that changed since it was read, the core finds no match and writes nothing.
    /// </summary>
    public async Task AddMcpAsync(ComputerPlaces places, McpChange change)
    {
        await InstallReporterAsync(places).ConfigureAwait(false);
        var created = change.Change.Before is null;
        string? madeFolder = null;
        if (change.Change.Before is null or "")
        {
            // A file Peguwire writes whole (made, or there and empty): only while it is still as it was read.
            if (await files.ReadAsync(change.Path).ConfigureAwait(false) != change.Change.Before)
                throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
            // The highest folder writing it makes (Junie's mcp/), taken out again by Remove when empty. It stops at
            // the agent's own folder at the latest: a file is made only where that one exists (MayCreateAsync).
            for (var folder = Parent(places, change.Path);
                 folder is not null && !await ExistsAsync(places, folder).ConfigureAwait(false);
                 folder = Parent(places, folder))
                madeFolder = folder;
            await files.WriteAsync(change.Path, System.Text.Encoding.UTF8.GetBytes(change.Change.After)).ConfigureAwait(false);
        }
        else
            await files.EditAsync(change.Path, [Anchored(change.Change.Before!, change.Change.After)]).ConfigureAwait(false);
        // What the agent may have written meanwhile is kept; a second server list it made meanwhile would not be: taken out again.
        var now = await files.ReadAsync(change.Path).ConfigureAwait(false);
        if (now is null || !SetupPlans.StillThere(now, change.Change.Undo) || !SetupPlans.Kind(change.Agent).Mcp!.OneServer(now))
        {
            if (now is not null && SetupPlans.StillThere(now, change.Change.Undo))
                await files.EditAsync(change.Path, change.Change.Undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
            throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
        }
        var record = new SetupRecord(change.Agent, change.Path, created, OwnFile: false, change.Change.Undo, Backup: null, madeFolder);
        await files.WriteAsync(places.McpRecord(change.Agent), Serialize(record)).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the server out: what was inserted is removed, then the record. <see cref="SetupProblem.Changed"/> when
    /// it is no longer there as written: left alone.
    /// </summary>
    public async Task<SetupProblem> RemoveMcpAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (await ReadMcpRecordAsync(places, agent).ConfigureAwait(false) is not { } record)
            return SetupProblem.None;
        if (await files.ReadAsync(record.Path).ConfigureAwait(false) is { } text)
        {
            if (SetupPlans.Kind(agent).Mcp is not { } mcp || UndoOf(mcp, text, record) is not { } undo)
                return SetupProblem.Changed;
            // A file Peguwire made, holding nothing else: deleted, as it was not there before.
            if (record.Created && SetupPlans.Undo(text, undo) is { Length: 0 })
            {
                await DeleteAsync(places, record.Path).ConfigureAwait(false);
                // The folders Add made for it, each only while empty (rmdir takes only an empty one).
                if (record.MadeFolder is { } made)
                    for (var folder = Parent(places, record.Path); folder is not null && folder.Length >= made.Length; folder = Parent(places, folder))
                        await files.ShellAsync(places.Windows ? $"rmdir \"{folder}\" 2>nul" : $"rmdir {Sh(folder)} 2>/dev/null; true").ConfigureAwait(false);
            }
            else
                await files.EditAsync(record.Path, undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
        }
        await DeleteAsync(places, places.McpRecord(agent)).ConfigureAwait(false);
        return SetupProblem.None;
    }

    /// <summary>
    /// How to take the server out of <paramref name="text"/>: the recorded undo while it matches, else the server
    /// alone where the agent added its own servers beside it (<see cref="McpSettings.Alone"/>); null when changed.
    /// </summary>
    static IReadOnlyList<Undo>? UndoOf(McpSettings mcp, string text, SetupRecord record) =>
        mcp.Out is { } custom ? custom(text, record.Undo)
        : SetupPlans.StillThere(text, record.Undo) ? record.Undo
        : mcp.Alone?.Invoke(text, record.Undo) is { } alone ? [alone]
        : null;

    async Task<SetupRecord?> ReadMcpRecordAsync(ComputerPlaces places, SetupAgent agent) =>
        await files.ReadAsync(places.McpRecord(agent)).ConfigureAwait(false) is { } text ? Deserialize(text) : null;

    /// <summary>
    /// An insertion (<paramref name="after"/> is <paramref name="before"/> with text inserted in one place) as an
    /// edit of the smallest stretch around it found once in <paramref name="before"/>.
    /// </summary>
    internal static FileEdit Anchored(string before, string after)
    {
        var at = 0;
        while (at < before.Length && before[at] == after[at])
            at++;
        var inserted = after.Substring(at, after.Length - before.Length);
        for (var reach = 16; ; reach *= 2)
        {
            var (start, end) = (Math.Max(0, at - reach), Math.Min(before.Length, at + reach));
            var old = before[start..end];
            if ((start == 0 && end == before.Length) || Count(before, old) == 1)
                return new FileEdit(old, before[start..at] + inserted + before[at..end]);
        }
    }

    static int Count(string text, string piece)
    {
        var n = 0;
        for (var i = text.IndexOf(piece, StringComparison.Ordinal); i >= 0; i = text.IndexOf(piece, i + 1, StringComparison.Ordinal))
            n++;
        return n;
    }
}
