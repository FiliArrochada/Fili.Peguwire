using System.Reflection;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace Fili.Peguwire.Updates;

/// <summary>
/// Updates Peguwire itself, never Herdr Core (ADR-0003): the core updates itself with <c>hc update</c>.
/// </summary>
public interface IUpdateClient
{
    /// <summary>
    /// Why this run cannot update (a development build, or a build with no release feed); null when it can.
    /// </summary>
    string? Unavailable { get; }

    /// <summary>The installed version; null outside an installed build.</summary>
    string? CurrentVersion { get; }

    /// <summary>The newer version on the feed, or null when this one is the latest.</summary>
    Task<string?> CheckAsync(CancellationToken cancellationToken);

    /// <summary>Downloads the version <see cref="CheckAsync"/> found (progress 0–100).</summary>
    Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken);

    /// <summary>
    /// Starts the updater, which waits for this process to exit, applies the download and, with
    /// <paramref name="restart"/>, starts the new version with this run's arguments. The caller then
    /// closes the window as usual (panes detach; programs keep running).
    /// </summary>
    void ApplyAfterExit(bool restart);
}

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
            Unavailable = "This build has no release feed.";
            return;
        }

        try
        {
            var manager = feed.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
                ? new UpdateManager(new GithubSource(feed, null, false))
                : new UpdateManager(feed);
            if (!manager.IsInstalled)
            {
                Unavailable = "Not an installed copy (a development build).";
                return;
            }

            _manager = manager;
            CurrentVersion = manager.CurrentVersion?.ToString();
        }
        catch (Exception e)
        {
            _logger.LogWarning("Updates unavailable: {Kind}", e.GetType().Name);
            Unavailable = "Updates could not be set up.";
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

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) =>
        _manager is null || _found is null ? Task.CompletedTask : _manager.DownloadUpdatesAsync(_found, progress, cancellationToken);

    public void ApplyAfterExit(bool restart)
    {
        // The new version starts with this run's arguments (--session among them): without them it
        // would connect to another core than the one this window showed.
        if (_manager?.UpdatePendingRestart is { } pending)
            _manager.WaitExitThenApplyUpdates(pending, silent: !restart, restart, Environment.GetCommandLineArgs()[1..]);
    }
}
