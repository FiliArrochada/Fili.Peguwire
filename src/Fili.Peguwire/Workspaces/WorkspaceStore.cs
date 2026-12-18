using System.Text.Json;
using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Workspaces;

/// <summary>Where the layout document is stored: the core's <c>doc.get</c>/<c>doc.set</c> (tests: in memory).</summary>
internal interface IWorkspaceDocuments
{
    /// <summary>The stored value (JSON null when never written) and its version (0 then).</summary>
    Task<(JsonElement Value, ulong Version)> GetAsync(CancellationToken cancellationToken);

    /// <summary>Writes if <paramref name="version"/> is still current: the new version, or null on a conflict.</summary>
    Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken);
}

/// <summary>Core document <paramref name="name"/> (the layout's by default) on the supervisor's current connection.</summary>
internal sealed class CoreWorkspaceDocuments(ConnectionSupervisor supervisor, string name = WorkspaceDocument.Name) : IWorkspaceDocuments
{
    HerdrConnection Core => supervisor.Current ?? throw new InvalidOperationException(Tr.Core_NotConnected);

    public async Task<(JsonElement Value, ulong Version)> GetAsync(CancellationToken cancellationToken)
    {
        var got = await Core.Documents.GetAsync(name, cancellationToken).ConfigureAwait(false);
        return (got.Value, got.Version);
    }

    public async Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken)
    {
        try
        {
            return (await Core.Documents.SetAsync(name, value, version, cancellationToken).ConfigureAwait(false)).Version;
        }
        catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Conflict)
        {
            return null;
        }
    }
}

/// <summary>
/// The layout document (ADR-0006, blueprint §3.5): read on every connection and whenever the mirror
/// reports a newer version (another viewer wrote it); written read-modify-write with the version
/// read, re-reading and re-applying on <c>conflict</c> up to three times. One operation at a time.
/// </summary>
public sealed class WorkspaceStore
{
    /// <summary>Retries after the first conflicting write.</summary>
    internal const int ConflictRetries = 3;

    sealed record Snapshot(WorkspaceDocument Document, ulong Version, bool Loaded);

    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    Snapshot _snapshot = new(WorkspaceDocument.Empty, 0, false);
    TerminalMirror? _mirror;

    public WorkspaceStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger<WorkspaceStore> logger)
        : this(new CoreWorkspaceDocuments(supervisor), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State != HerdrConnectionState.Connected)
                return;
            Follow(supervisor.Mirror);
            _ = RefreshAsync();
        };
        if (supervisor.Mirror is { } mirror)
        {
            Follow(mirror);
            _ = RefreshAsync();
        }
    }

    internal WorkspaceStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>The document as last read or written. Empty until <see cref="IsLoaded"/>.</summary>
    public WorkspaceDocument Document => Volatile.Read(ref _snapshot).Document;

    /// <summary>The version of <see cref="Document"/> in the core.</summary>
    public ulong Version => Volatile.Read(ref _snapshot).Version;

    /// <summary>The document has been read at least once.</summary>
    public bool IsLoaded => Volatile.Read(ref _snapshot).Loaded;

    /// <summary>A newer Peguwire wrote it: shown, never written by this build.</summary>
    public bool IsReadOnly => Document.V > WorkspaceDocument.SupportedVersion;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed;

    /// <summary>
    /// Forgets the document now (UI thread): its core is no longer the one in use. The next connection
    /// reads its own core's document.
    /// </summary>
    public void Clear()
    {
        Follow(null);
        Volatile.Write(ref _snapshot, new Snapshot(WorkspaceDocument.Empty, 0, false));
        Changed?.Invoke();
    }

    void Follow(TerminalMirror? mirror)
    {
        if (_mirror is not null)
            _mirror.Changed -= OnMirrorChanged;
        _mirror = mirror;
        if (mirror is not null)
            mirror.Changed += OnMirrorChanged;
    }

    void OnMirrorChanged(MirrorChange change)
    {
        if (change.Kind == MirrorChangeKind.Reset)
        {
            // The first snapshot, or a missed: documents may have changed too, and terminals may have gone
            // while nobody watched.
            var terminals = _mirror?.Terminals;
            _ = RefreshThenForgetGoneAsync(terminals);
            return;
        }

        if (change is { Kind: MirrorChangeKind.Removed, Address: { } removed })
        {
            _ = ForgetGoneAsync(a => a != removed);
            return;
        }

        if (change is { Kind: MirrorChangeKind.DocumentChanged, Event: { } e }
            && e.AsDoc() is { Name: WorkspaceDocument.Name } doc && doc.Version > Version)
            _ = RefreshAsync();
    }

    async Task RefreshThenForgetGoneAsync(IReadOnlyDictionary<string, Terminal>? terminals)
    {
        await RefreshAsync().ConfigureAwait(false);
        if (terminals is not null)
            await ForgetGoneAsync(terminals.ContainsKey).ConfigureAwait(false);
    }

    /// <summary>
    /// Empties the panes of this core's terminals that are gone (<see cref="WorkspaceDocument.ForgetGone"/>),
    /// whoever removed them: the core reuses a removed terminal's address. Writes only when one is named.
    /// </summary>
    internal async Task ForgetGoneAsync(Func<string, bool> exists)
    {
        if (!IsLoaded || ReferenceEquals(Document.ForgetGone(exists), Document))
            return;
        if (!await UpdateAsync(d => d.ForgetGone(exists)).ConfigureAwait(false))
            _logger.LogDebug("Panes of removed terminals not emptied");
    }

    /// <summary>Reads the document again. Failures (not connected, a bad value) keep what is shown.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Layout document not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> to the current document and stores it. On a conflict reads the
    /// document again and applies <paramref name="change"/> to that, so the change must be a function of
    /// its input. False when it could not be stored (not connected, read-only, too many conflicts).
    /// </summary>
    public async Task<bool> UpdateAsync(Func<WorkspaceDocument, WorkspaceDocument> change, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsLoaded)
                await LoadAsync(cancellationToken).ConfigureAwait(false);
            for (var attempt = 0; attempt <= ConflictRetries; attempt++)
            {
                var current = Volatile.Read(ref _snapshot);
                if (current.Document.V > WorkspaceDocument.SupportedVersion)
                {
                    _logger.LogWarning("Layout document has version {Version}, newer than this build reads ({Supported}); not written",
                        current.Document.V, WorkspaceDocument.SupportedVersion);
                    return false;
                }

                var next = change(current.Document);
                if (ReferenceEquals(next, current.Document))
                    return true;
                if (await _documents.TrySetAsync(next.ToJson(), current.Version, cancellationToken).ConfigureAwait(false) is { } version)
                {
                    Set(next, version);
                    return true;
                }

                _logger.LogDebug("Layout document changed since version {Version}; reading it again", current.Version);
                await LoadAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger.LogWarning("Layout change not stored: the document kept changing ({Retries} conflicts)", ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("Layout change not stored: {Message}", e.Message);
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    async Task LoadAsync(CancellationToken cancellationToken)
    {
        var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
        var current = Volatile.Read(ref _snapshot);
        if (current.Loaded && current.Version == version)
            return;
        WorkspaceDocument document;
        try
        {
            document = WorkspaceDocument.Parse(value);
        }
        catch (JsonException e) when (FormatOf(value) is { } v and > WorkspaceDocument.SupportedVersion)
        {
            // A newer build reshaped it: shown as nothing, and kept its format so it is never written over.
            _logger.LogWarning("Layout document version {Version} is format {Format}, newer than this build reads ({Message}); left as it is", version, v, e.Message);
            document = WorkspaceDocument.Empty with { V = v };
        }
        catch (JsonException e)
        {
            // Not ours to understand: start over, and the next write replaces it.
            _logger.LogWarning("Layout document version {Version} is not a layout ({Message}); starting empty", version, e.Message);
            document = WorkspaceDocument.Empty;
        }

        Set(document, version);
    }

    /// <summary>The document's <c>v</c>, read before the typed read so a reshaped newer layout is named as such.</summary>
    static int? FormatOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty("v", out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    void Set(WorkspaceDocument document, ulong version)
    {
        Volatile.Write(ref _snapshot, new Snapshot(document, version, true));
        _ui.Post(() => Changed?.Invoke());
    }
}
