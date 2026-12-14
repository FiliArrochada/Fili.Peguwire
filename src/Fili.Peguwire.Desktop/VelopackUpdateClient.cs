using System.Reflection;
using Fili.Peguwire.Updates;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// <see cref="IUpdateClient"/> over Velopack. The feed is the build's <c>UpdateUrl</c> assembly metadata
/// (MSBuild property <c>PeguwireUpdateUrl</c>): a GitHub repository URL uses its releases, anything else
/// is a plain Velopack feed (URL or folder). A download not applied by a restart applies at the next start.
/// </summary>
public sealed class VelopackUpdateClient : IUpdateClient
{
    readonly UpdateManager? _manager;
    readonly ILogger _logger;
    UpdateInfo? _found;

    public VelopackUpdateClient(ILogger<VelopackUpdateClient> logger)
    {
        _logger = logger;
        var feed = typeof(VelopackUpdateClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "UpdateUrl")?.Value;
        if (feed is not { Length: > 0 })
        {
            Unavailable = Tr.Updates_NoFeed;
            return;
        }

        try
        {
            var manager = feed.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
                ? new UpdateManager(new GithubSource(feed, null, false))
                : new UpdateManager(feed);
            if (!manager.IsInstalled)
            {
                Unavailable = Tr.Updates_NotInstalled;
                return;
            }

            _manager = manager;
            CurrentVersion = manager.CurrentVersion?.ToString();
        }
        catch (Exception e)
        {
            _logger.LogWarning("Updates unavailable: {Kind}", e.GetType().Name);
            Unavailable = Tr.Updates_SetupFailed;
        }
    }

    public string? Unavailable { get; }

    public string? CurrentVersion { get; }

    public async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        if (_manager is null)
            return null;
        _found = await _manager.CheckForUpdatesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Update check: {Version}", _found?.TargetFullRelease.Version.ToString() ?? "up to date");
        return _found?.TargetFullRelease.Version.ToString();
    }

    /// <summary>The found release's own notes, as <c>vpk pack --releaseNotes</c> put them in the feed: Markdown only.</summary>
    public string? Notes => _found?.TargetFullRelease.NotesMarkdown is { Length: > 0 } notes ? notes : null;

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) =>
        _manager is null || _found is null ? Task.CompletedTask : _manager.DownloadUpdatesAsync(_found, progress, cancellationToken);

    public void ApplyAfterExit(bool restart)
    {
        // The new version starts with this run's arguments (--session among them): without them it
        // would connect to another core than the one this window showed.
        if (_manager?.UpdatePendingRestart is { } pending)
            _manager.WaitExitThenApplyUpdates(pending, silent: !restart, restart, Environment.GetCommandLineArgs()[1..]);
    }

    public IReadOnlyList<string> FolderUsers()
    {
        if (_manager is null)
            return [];
        var users = FolderUsersNow();
        if (users.Count > 0)
            _logger.LogWarning("Update held back: {Count} other processes work in the install folder", users.Count);
        return users.Select(p => $"{p.Name} ({p.Pid})").ToList();
    }

    /// <summary>
    /// The processes working in the install folder and run from elsewhere, this one aside; none outside an installed
    /// build or off Windows (where a folder in use can still be renamed).
    /// </summary>
    internal static IReadOnlyList<RunningProcess> FolderUsersNow()
    {
        if (!OperatingSystem.IsWindows() || InstallFolderUsers.Root(AppContext.BaseDirectory) is not { } root)
            return [];
        return InstallFolderUsers.Within(root, WindowsLocalProcesses.All(), Environment.ProcessId, ignoreCase: true);
    }
}
