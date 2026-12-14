using System.Security.Cryptography;
using System.Text;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.AgentSetup;

/// <summary>How an agent's Peguwire skill stands on a computer (design 21 §10.5 Q3).</summary>
public enum TeachState
{
    /// <summary>The agent reads no skills, or its folder is not there.</summary>
    NotFound,
    NotTaught,
    Taught,
    /// <summary>Taught by an older build, whose text this one would change: *Update* offered.</summary>
    Outdated,
    /// <summary>A skill of that name Peguwire did not write, or one changed since it did: left alone.</summary>
    Changed,
}

/// <summary>What teaching would write: the file as read (null: none) and as it will be.</summary>
public sealed record SkillChange(SetupAgent Agent, string Path, string? Before, string After);

/// <summary>
/// *Teach agents Peguwire* (design 21 §10): a skill file written whole into an agent's skills folder, through
/// that computer's core, beside reporting and independent of it. The SHA-256 of what was written is kept on
/// that computer (<see cref="ComputerPlaces.SkillRecord"/>), so a file changed since is told apart, left alone
/// and never deleted. The <c>peguwire</c> program the skill names is copied there as for reporting.
/// </summary>
public sealed partial class AgentSetupService
{
    /// <summary>The skill this build writes.</summary>
    public string SkillText => AgentSkill.Text(binaries.Version);

    /// <summary>How <paramref name="agent"/>'s skill stands.</summary>
    public async Task<TeachState> TeachStateAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (places.SkillFile(agent) is not { } path)
            return TeachState.NotFound;
        var text = await files.ReadAsync(path).ConfigureAwait(false);
        if (text is null)
            return await ExistsAsync(places, places.AgentDir(agent)).ConfigureAwait(false) ? TeachState.NotTaught : TeachState.NotFound;
        if (!await IsAsWrittenAsync(places, agent, text).ConfigureAwait(false))
            return TeachState.Changed;
        return text == SkillText || IsNewer(text) ? TeachState.Taught : TeachState.Outdated;
    }

    /// <summary>The version that wrote the skill there, for the row; null when none is there or it says none.</summary>
    public async Task<Version?> TaughtVersionAsync(ComputerPlaces places, SetupAgent agent) =>
        places.SkillFile(agent) is { } path && await files.ReadAsync(path).ConfigureAwait(false) is { } text ? AgentSkill.VersionOf(text) : null;

    /// <summary>A skill a newer build wrote: never replaced by this one.</summary>
    bool IsNewer(string text) =>
        binaries.Version is { } ours && AgentSkill.VersionOf(text) is { } theirs && theirs > new Version(ours.ToString(3));

    /// <summary>True when <paramref name="text"/> is Peguwire's and what it wrote, byte for byte.</summary>
    async Task<bool> IsAsWrittenAsync(ComputerPlaces places, SetupAgent agent, string text) =>
        AgentSkill.IsOurs(text)
        && (await files.ReadAsync(places.SkillRecord(agent)).ConfigureAwait(false))?.Trim() == Hash(text);

    static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>What teaching (or updating) would write; a refusal when there is nothing to, or the file is not Peguwire's as written.</summary>
    public async Task<(SkillChange? Change, SetupProblem Problem)> PlanTeachAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (places.SkillFile(agent) is not { } path)
            return (null, SetupProblem.NotOnThisSystem);
        var text = await files.ReadAsync(path).ConfigureAwait(false);
        if (text is null)
            return (new SkillChange(agent, path, null, SkillText), SetupProblem.None);
        if (!AgentSkill.IsOurs(text))
            return (null, SetupProblem.NotOurs);
        if (!await IsAsWrittenAsync(places, agent, text).ConfigureAwait(false))
            return (null, SetupProblem.Changed);
        if (text == SkillText || IsNewer(text))
            return (null, SetupProblem.AlreadySetUp);
        return (new SkillChange(agent, path, text, SkillText), SetupProblem.None);
    }

    /// <summary>
    /// Writes a skill planned by <see cref="PlanTeachAsync"/> (and shown): the program first, then the file,
    /// then its record. A file that changed since it was read is not written over (the core refuses the edit).
    /// </summary>
    public async Task TeachAsync(ComputerPlaces places, SkillChange change)
    {
        await InstallReporterAsync(places).ConfigureAwait(false);
        if (change.Before is { Length: > 0 } read)
            await files.EditAsync(change.Path, [new FileEdit(read, change.After)]).ConfigureAwait(false);
        else
        {
            // A file that appeared since it was read is the person's, never written over.
            if ((await files.ReadAsync(change.Path).ConfigureAwait(false) ?? "") != (change.Before ?? ""))
                throw new InvalidOperationException(Tr.Setup_ChangedWhileShown);
            await files.WriteAsync(change.Path, Encoding.UTF8.GetBytes(change.After)).ConfigureAwait(false);
        }
        await files.WriteAsync(places.SkillRecord(change.Agent), Encoding.ASCII.GetBytes(Hash(change.After))).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the skill out: the file is deleted only when it is still what Peguwire wrote, then its folder when
    /// empty, then the record. <see cref="SetupProblem.Changed"/> when the file was changed: left alone.
    /// </summary>
    public async Task<SetupProblem> UnteachAsync(ComputerPlaces places, SetupAgent agent)
    {
        if (places.SkillFile(agent) is not { } path)
            return SetupProblem.None;
        if (await files.ReadAsync(path).ConfigureAwait(false) is { } text)
        {
            if (!await IsAsWrittenAsync(places, agent, text).ConfigureAwait(false))
                return SetupProblem.Changed;
            await DeleteAsync(places, path).ConfigureAwait(false);
            // Its folder, only when nothing else is in it (rmdir takes only an empty one).
            var folder = path[..path.LastIndexOf(places.Sep)];
            await files.ShellAsync(places.Windows ? $"rmdir \"{folder}\" 2>nul" : $"rmdir {Sh(folder)} 2>/dev/null; true").ConfigureAwait(false);
        }
        await DeleteAsync(places, places.SkillRecord(agent)).ConfigureAwait(false);
        return SetupProblem.None;
    }
}
