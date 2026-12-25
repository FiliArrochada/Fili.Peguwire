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
        if (places.McpFile(agent) is not { } path || SetupPlans.Kind(agent).Mcp is not { } mcp)
            return McpState.NotFound;
        var text = await files.ReadAsync(path).ConfigureAwait(false);
        if (await ReadMcpRecordAsync(places, agent).ConfigureAwait(false) is { } record)
            return text is not null && SetupPlans.StillThere(text, record.Undo) ? McpState.Added : McpState.Changed;
        if (text is null)
            return McpState.NotFound;
        return mcp.Plan(text, places.Reporter).Problem is SetupProblem.AlreadySetUp or SetupProblem.NotOurs ? McpState.Theirs : McpState.NotAdded;
    }

    /// <summary>What adding the server would insert, from the file as it is now; or why there is nothing to.</summary>
    public async Task<(McpChange? Change, SetupProblem Problem)> PlanMcpAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (places.McpFile(agent) is not { } path || SetupPlans.Kind(agent).Mcp is not { } mcp)
            return (null, SetupProblem.NotOnThisSystem);
        var plan = mcp.Plan(await files.ReadAsync(path).ConfigureAwait(false), places.Reporter);
        return plan.Change is { } change ? (new McpChange(agent, path, change), SetupProblem.None) : (null, plan.Problem);
    }

    /// <summary>
    /// Adds a server planned by <see cref="PlanMcpAsync"/> (and shown): the program first, then the insertion, then
    /// its record. The agent rewrites its file often, so the edit is anchored on the text around the insertion
    /// rather than the whole file; had that changed since it was read, the core finds no match and writes nothing.
    /// </summary>
    public async Task AddMcpAsync(ComputerPlaces places, McpChange change)
    {
        await InstallReporterAsync(places).ConfigureAwait(false);
        var before = change.Change.Before ?? "";
        await files.EditAsync(change.Path, [Anchored(before, change.Change.After)]).ConfigureAwait(false);
        // What the agent may have written meanwhile is kept; a second server list it made meanwhile would not be: taken out again.
        var now = await files.ReadAsync(change.Path).ConfigureAwait(false);
        if (now is null || !SetupPlans.StillThere(now, change.Change.Undo) || !OneServerList(now))
        {
            if (now is not null && SetupPlans.StillThere(now, change.Change.Undo))
                await files.EditAsync(change.Path, change.Change.Undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
            throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
        }
        var record = new SetupRecord(change.Agent, change.Path, Created: false, OwnFile: false, change.Change.Undo, Backup: null);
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
            if (!SetupPlans.StillThere(text, record.Undo))
                return SetupProblem.Changed;
            await files.EditAsync(record.Path, record.Undo.Select(u => new FileEdit(u.Find, u.Replace)).ToList()).ConfigureAwait(false);
        }
        await DeleteAsync(places, places.McpRecord(agent)).ConfigureAwait(false);
        return SetupProblem.None;
    }

    /// <summary>One <c>mcpServers</c> at the top, holding one server of Peguwire's name: no list or server twice.</summary>
    internal static bool OneServerList(string text) =>
        JsonTextTree.Parse(text) is JObject root && root.Properties.Count(p => p.Name == "mcpServers") == 1
        && root.Find("mcpServers")!.Value is JObject servers && servers.Properties.Count(p => p.Name == SetupPlans.McpServerName) == 1;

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
