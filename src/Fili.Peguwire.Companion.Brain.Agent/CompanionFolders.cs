using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// Where the companion's agent runs keep their per-process files (05 § The BR1 child, FR-28): the user-only
/// runtime folder, never the shared temporary folder. Windows: local app data. Linux: <c>$XDG_RUNTIME_DIR</c>,
/// else the user's cache. One place, so every turn and the sweep at the app's start agree.
/// </summary>
public static class CompanionFolders
{
    /// <summary>The run folder: MCP configuration files and, on Linux, run records.</summary>
    public static string Run => Path.Combine(RuntimeRoot(), "Peguwire", "companion-run");

    static string RuntimeRoot()
    {
        if (OperatingSystem.IsWindows())
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime && Path.IsPathFullyQualified(runtime))
            return runtime;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
    }

    /// <summary>
    /// The sweep at the app's start (FR-28): what a crashed run left in <paramref name="runFolder"/> is removed
    /// (its configuration files; on Linux its agents' leftovers), off the calling thread. A folder that does not
    /// exist is left so: nothing ran, and nothing is made.
    /// </summary>
    public static Task<(int Configs, int Processes)> SweepAtStartAsync(string runFolder, ILogger log) =>
        Directory.Exists(runFolder)
            ? Task.Run(() => ClaudeCodeRun.SweepLeftovers(runFolder, log))
            : Task.FromResult((0, 0));
}
