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

    /// <summary>
    /// Other processes working in the install folder, run from elsewhere (<see cref="InstallFolderUsers"/>), as
    /// <c>name (pid)</c>: while any runs, the update cannot replace the folder. Empty when none, or
    /// where this cannot be known.
    /// </summary>
    IReadOnlyList<string> FolderUsers();
}

/// <summary>For heads whose updates come from a store or the page itself: nothing to check here.</summary>
public sealed class NoUpdateClient(string why) : IUpdateClient
{
    public string? Unavailable { get; } = why;

    public string? CurrentVersion => null;

    public Task<string?> CheckAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAfterExit(bool restart)
    {
    }

    public IReadOnlyList<string> FolderUsers() => [];
}
