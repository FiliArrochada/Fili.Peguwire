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

    /// <summary>
    /// The release notes of the version <see cref="CheckAsync"/> found, as Markdown (never HTML: the repo's
    /// release-notes rule); null where the feed carries none or the head cannot read them.
    /// </summary>
    string? Notes => null;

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

    /// <summary>How a ready update is put in place; <see cref="UpdateApply.Restart"/> unless the head says otherwise.</summary>
    UpdateApply Apply => UpdateApply.Restart;

    /// <summary>
    /// For every <see cref="Apply"/> but <see cref="UpdateApply.Restart"/>: puts the update in place now, at the
    /// person's request (Android's installer, a reload, the store). Completes with what to tell the person when
    /// it stopped short (a permission to give, an install cancelled), or null; a successful install may never
    /// complete, as the system replaces this process.
    /// </summary>
    Task<string?> ApplyNowAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}

/// <summary>How a head puts a ready update in place, which also names the button that offers it.</summary>
public enum UpdateApply
{
    /// <summary>The desktop: an updater replaces the app once the window closes, then starts it again.</summary>
    Restart,

    /// <summary>A phone that installs packages: the system's installer asks the person, then replaces the app.</summary>
    Install,

    /// <summary>A page: its server already holds the new files, and a reload loads them.</summary>
    Reload,

    /// <summary>A platform whose updates only its store gives: the store's page opens.</summary>
    Store,
}

/// <summary>For heads that cannot update at all: nothing to check here.</summary>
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
