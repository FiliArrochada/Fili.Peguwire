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
/// The layout document (ADR-0006, blueprint Â§3.5): read on every connection and whenever the mirror
/// reports a newer version (another viewer wrote it); written read-modify-write with the version
/// read, re-reading and re-applying on <c>conflict</c> up to three times (<see cref="CoreDocumentStore{T}"/>).
/// One operation at a time.
/// </summary>
public sealed class WorkspaceStore
{
    /// <summary>Retries after the first conflicting write.</summary>
    internal const int ConflictRetries = CoreDocument.ConflictRetries;

    readonly CoreDocumentStore<WorkspaceDocument> _doc;
    readonly ILogger _logger;
    TerminalMirror? _mirror;

    public WorkspaceStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger<WorkspaceStore> logger)
        : this(new CoreWorkspaceDocuments(supervisor), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State != HerdrConnectionState.Connected)
                return;
            Connected(supervisor.Mirror);
        };
        if (supervisor.Mirror is { } mirror)
            Connected(mirror);
    }

    internal WorkspaceStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
        // Only a newer build's layout is never written: one that is not a layout at all is replaced by the next write.
        _doc = new(documents, ui, _logger, "Layout document", WorkspaceDocument.Empty, Read,
            d => d.V > WorkspaceDocument.SupportedVersion, d => d.ToJson());
    }

    /// <summary>The document as last read or written. Empty until <see cref="IsLoaded"/>.</summary>
    public WorkspaceDocument Document => _doc.Document;

    /// <summary>The version of <see cref="Document"/> in the core.</summary>
    public ulong Version => _doc.Version;

    /// <summary>The document has been read at least once.</summary>
    public bool IsLoaded => _doc.IsLoaded;

    /// <summary>A newer Peguwire wrote it: shown, never written by this build.</summary>
    public bool IsReadOnly => _doc.IsReadOnly;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed
    {
        add => _doc.Changed += value;
        remove => _doc.Changed -= value;
    }

    /// <summary>
    /// Forgets the document now (UI thread): its core is no longer the one in use. The next connection
    /// reads its own core's document.
    /// </summary>
    public void Clear()
    {
        Follow(null);
        _doc.Forget(now: true);
    }

    /// <summary>
    /// A connection is up: follow its mirror, then read the layout and empty the panes of terminals gone while
    /// nobody watched (D111). The mirror raised its first snapshot before the connection was reported, so that
    /// snapshot is read here, never heard.
    /// </summary>
    void Connected(TerminalMirror? mirror)
    {
        Follow(mirror);
        _ = RefreshThenForgetGoneAsync(mirror?.Terminals);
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
            // A missed (the first snapshot comes before the store follows: Connected): documents may have
            // changed too, and terminals may have gone while nobody watched.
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
    public Task RefreshAsync(CancellationToken cancellationToken = default) => _doc.RefreshAsync(cancellationToken);

    /// <inheritdoc cref="CoreDocumentStore{TDocument}.UpdateAsync"/>
    public Task<bool> UpdateAsync(Func<WorkspaceDocument, WorkspaceDocument> change, CancellationToken cancellationToken = default) =>
        _doc.UpdateAsync(change, cancellationToken);

    static (WorkspaceDocument, bool) Read(JsonElement value, ulong version, ILogger logger)
    {
        try
        {
            return (WorkspaceDocument.Parse(value), false);
        }
        catch (JsonException e) when (CoreDocument.FormatOf(value) is { } v and > WorkspaceDocument.SupportedVersion)
        {
            // A newer build reshaped it: shown as nothing, and kept its format so it is never written over.
            logger.LogWarning("Layout document version {Version} is format {Format}, newer than this build reads ({Message}); left as it is", version, v, e.Message);
            return (WorkspaceDocument.Empty with { V = v }, false);
        }
        catch (JsonException e)
        {
            // Not ours to understand: start over, and the next write replaces it.
            logger.LogWarning("Layout document version {Version} is not a layout ({Message}); starting empty", version, e.Message);
            return (WorkspaceDocument.Empty, false);
        }
    }
}
