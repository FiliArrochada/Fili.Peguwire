using Fili.Peguwire.Agents;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Brain.Local;
using Fili.Peguwire.Companion.Brain.OpenAi;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Voice.Whisper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The companion on the desktop (16 § 3c), in every build (D71). Its folder is in the local (never roaming) data
/// folder, outside the install (<see cref="CompanionSetup.DesktopRoot"/>), made user-only; a folder that cannot be made so turns the companion off. Claude Code is offered as a brain only once
/// its containment self-test passed for the version found (owner decision 3); the person starts that test.
/// </summary>
static class DesktopCompanion
{
#if DEBUG
    const bool IsDebug = true;
#else
    const bool IsDebug = false;
#endif

    /// <summary>
    /// The companion's folder: the person's own, or beside a settings file named for this run
    /// (<paramref name="settingsFile"/>, from <c>--settings</c>), so a trial run never writes among their notes.
    /// </summary>
    public static string RootFor(string? settingsFile) =>
        settingsFile is { Length: > 0 } ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsFile))!, "companion") : CompanionSetup.DesktopRoot;

    /// <param name="root">The companion's folder (<see cref="RootFor"/>).</param>
    /// <param name="script">
    /// <c>--companion-script &lt;file&gt;</c>: a scripted brain for acceptance runs (F2), offered after BR5; debug builds only.
    /// </param>
    /// <param name="engine">
    /// <c>--companion-engine &lt;folder&gt;</c>: a folder holding llama.cpp's <c>llama-server</c>, for BR6 (ADR-0032);
    /// debug builds only, until a build carries the engine (D68). Without it BR6 is not shown at all (on hold, D73).
    /// </param>
    public static void Register(IServiceCollection services, string root, string? script = null, string? engine = null)
    {
        var store = Path.Combine(root, "store");
        if (UserOnlyFolder.Ensure(root) != FolderRefusal.None || UserOnlyFolder.Ensure(store) != FolderRefusal.None)
            return; // no companion rather than a store others could read
        var claude = new ClaudeOffer(root);
        services.AddSingleton(claude);
        services.AddSingleton(new CompanionOptions
        {
            StoreFolder = store,
            Claude = claude.Offered,
            ClaudeFound = () => claude.Found,
            ClaudeSelfTest = claude.SelfTestAsync,
            Scripted = IsDebug && script is { Length: > 0 } ? ScriptedBrain.FromFile(script) : null,
            // BR3: a model server the person runs, reached without a key; null when the address is refused (FR-29).
            MakeServer = (address, model) => ModelBrain.Make(BrainKinds.Server, address, model),
            // BR2: a provider reached with the person's key, kept in this desktop's secret store (DPAPI, the keyring);
            // where there is none, BR2 is not offered.
            MakeKeyed = (address, model, key) => ModelBrain.Make(BrainKinds.Keyed, address, model, key),
            // BR6: a model on this computer, its engine a child process on a socket in the user-only folder (ADR-0032).
            MakeLocal = IsDebug && engine is { Length: > 0 } ? (folder, data) => Local(folder, engine, data) : null,
        });
    }

    /// <param name="recordings">
    /// <c>--companion-microphone &lt;folder&gt;</c>: recorded phrases (.wav) to hear instead, one a press, for acceptance on a
    /// machine without a microphone; debug builds only.
    /// </param>
    /// <returns>The system's default microphone: Windows' own, or ALSA's default device on Linux.</returns>
    public static IMicrophone Microphone(string? recordings) =>
        IsDebug && recordings is { Length: > 0 } ? new RecordedMicrophone(recordings)
        : OperatingSystem.IsWindows() ? new WindowsMicrophone()
        : OperatingSystem.IsLinux() ? new AlsaMicrophone()
        : throw new PlatformNotSupportedException();

    static LocalBrainSetup? Local(string folder, string engineFolder, ICompanionData data)
    {
        var local = Path.Combine(folder, "local");
        if (UserOnlyFolder.Ensure(local) != FolderRefusal.None)
            return null; // no BR6 rather than a socket others could reach
        var executable = Path.Combine(engineFolder, OperatingSystem.IsWindows() ? "llama-server.exe" : "llama-server");
        var engine = File.Exists(executable) ? new ProcessEngine(new EngineOptions { Executable = executable, Folder = local }) : null;
        return new LocalBrainSetup(folder, engine, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, data);
    }
}

/// <summary>Claude Code as the companion's brain: found on the PATH, with this app's own reporter as its helper.</summary>
sealed class ClaudeOffer
{
    readonly ClaudeCodeBrain? _brain;
    readonly SelfTestBook _book;
    volatile IBrain? _offered;

    public ClaudeOffer(string root, ILogger? log = null)
    {
        _book = new SelfTestBook(Path.Combine(root, "selftest.json"));
        if (FindOnPath(OperatingSystem.IsWindows() ? "claude.exe" : "claude") is not { } agent || Helper() is not { } helper)
            return;
        _brain = new ClaudeCodeBrain(new ClaudeCodeOptions { Agent = agent, Helper = helper, Folder = Path.Combine(root, "agent"), RunFolder = CompanionFolders.Run },
            Path.Combine(root, "selftest"), _book, log ?? NullLogger.Instance);
        _ = Task.Run(() => RefreshAsync(CancellationToken.None));
    }

    /// <summary>Claude Code and the helper were found.</summary>
    public bool Found => _brain is not null;

    /// <summary>The brain, once the version found passed its self-test; null until then.</summary>
    public IBrain? Offered() => _offered;

    /// <summary>Starts Claude Code for its version only once a version passed: most people never choose it.</summary>
    async Task RefreshAsync(CancellationToken cancel)
    {
        try
        {
            if (_brain is null || !_book.AnyPassed() || await _brain.VersionAsync(cancel).ConfigureAwait(false) is not { } version)
                return;
            _offered = _book.StateOf(version) == SelfTestState.Passed ? new ClaudeCodeBrainAdapter(_brain) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _offered = null;
        }
    }

    /// <summary>
    /// The self-test the person starts (one real turn of fixed words, D29), with tools that read nothing: no data of
    /// theirs goes with it. True when it passed and Claude Code is now offered.
    /// </summary>
    public async Task<bool> SelfTestAsync(CancellationToken cancel)
    {
        if (_brain is null || await _brain.VersionAsync(cancel).ConfigureAwait(false) is not { } version)
            return false;
        await _brain.SelfTestAsync(version, new CompanionTools(new NothingToRead(), NullLogger.Instance), cancel).ConfigureAwait(false);
        await RefreshAsync(cancel).ConfigureAwait(false);
        return _offered is not null;
    }

    static string? FindOnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified).Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists);

    /// <summary>This app's own reporter for this system (shipped in <c>reporters/&lt;rid&gt;</c>), never one on the PATH.</summary>
    static string? Helper()
    {
        var rid = System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier;
        var path = Path.Combine(AppContext.BaseDirectory, "reporters", rid, OperatingSystem.IsWindows() ? "peguwire.exe" : "peguwire");
        return File.Exists(path) ? path : null;
    }

    /// <summary>The self-test's data: nothing at all.</summary>
    sealed class NothingToRead : ICompanionData
    {
        public long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        public string? PreferredAgent => null;
        public ValueTask<IReadOnlyList<TerminalSnapshot>> TerminalsAsync(CancellationToken cancel) => new([]);
        public ValueTask<IReadOnlyList<HistoryEntry>> HistoryAsync(CancellationToken cancel) => new([]);
        public ValueTask<IReadOnlyList<AdviceSnapshot>> AdviceAsync(CancellationToken cancel) => new([]);
        public ValueTask<IReadOnlyList<NoteSnapshot>> NotesAsync(CancellationToken cancel) => new([]);
        public ValueTask<string?> FolderOfAsync(string computer, string? terminal, string? project, CancellationToken cancel) => new((string?)null);
        public ValueTask<IReadOnlyList<string>> AgentsSetUpAsync(string computer, CancellationToken cancel) => new([]);
        public string? StartCommand(string computer, string agent, string task) => null;
    }
}
