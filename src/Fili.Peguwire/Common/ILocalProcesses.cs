namespace Fili.Peguwire.Common;

/// <summary>
/// The programs running under a process on this device, for what an agent ran in a terminal whose
/// core reports only its shell (Windows has no process groups, so Herdr Core's foreground is the shell
/// whatever runs in it, and its folder is the one at the last prompt). Only the desktop head on Windows
/// reads them; elsewhere there are none.
/// </summary>
public interface ILocalProcesses
{
    /// <summary>
    /// The processes under <paramref name="pid"/>, nearest first, when <paramref name="pid"/> is a live
    /// process named <paramref name="name"/> on this device (else none: the number is someone else's).
    /// Read-only; empty when anything cannot be read.
    /// </summary>
    IReadOnlyList<LocalProcess> Under(int pid, string name);

    /// <summary>
    /// The Claude Code conversation <paramref name="agent"/> (a Claude found by <see cref="Under"/>) is in,
    /// from the file Claude keeps while it runs (<see cref="ClaudeSessions.FromSessionFile"/>); null when
    /// there is none, it is another process's, or nothing is read here.
    /// </summary>
    string? ClaudeConversation(LocalProcess agent) => null;
}

/// <summary>
/// A program running on this device: its file name, arguments and folder; when it started, and of its
/// environment only the variables in <see cref="LocalProcess.Variables"/> (null: not read); its own
/// process number and its parent's (0: not known), so what an agent started can be told from the agent.
/// </summary>
public sealed record LocalProcess(string Name, IReadOnlyList<string> Argv, string Cwd,
    DateTimeOffset? Started = null, IReadOnlyDictionary<string, string>? Environment = null, int Pid = 0, int Parent = 0)
{
    /// <summary>
    /// The only environment variables read: the Claude Code conversation a process is in, and the folder
    /// a Claude keeps its files in (<see cref="ClaudeSessions"/>).
    /// </summary>
    public static readonly IReadOnlySet<string> Variables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ClaudeSessions.Variable, ClaudeSessions.ConfigVariable,
    };
}

/// <summary>Where nothing is read: phones, the browser, Linux and macOS (their cores report the program itself).</summary>
public sealed class NoLocalProcesses : ILocalProcesses
{
    public IReadOnlyList<LocalProcess> Under(int pid, string name) => [];
}
