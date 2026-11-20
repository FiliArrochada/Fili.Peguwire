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
}

/// <summary>A program running on this device: its file name, arguments and folder.</summary>
public sealed record LocalProcess(string Name, IReadOnlyList<string> Argv, string Cwd);

/// <summary>Where nothing is read: phones, the browser, Linux and macOS (their cores report the program itself).</summary>
public sealed class NoLocalProcesses : ILocalProcesses
{
    public IReadOnlyList<LocalProcess> Under(int pid, string name) => [];
}
