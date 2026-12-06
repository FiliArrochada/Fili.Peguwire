using System.Text.Json;
using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// One core's flock (core document <c>peguwire.flock</c>, design 23 §P): read when the mirror starts or
/// says another viewer wrote it; written read-modify-write with the version read, re-applying the pure
/// edit on a conflict (as the layout document). It also keeps the flock in step with the core's terminals
/// (<see cref="SyncAsync"/>): labels each terminal whose agent reported with its sheep id, then reconciles.
/// Every viewer does the same, and the ids are derived from the terminals, so they agree.
/// </summary>
public sealed class FlockStore
{
    internal const int ConflictRetries = 3;

    /// <param name="Unreadable">The stored value is not a flock this build can read: shown empty, never written.</param>
    sealed record Snapshot(FlockDocument Document, ulong Version, bool Loaded, bool Unreadable = false);

    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly TimeProvider _time;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    Snapshot _snapshot = new(FlockDocument.Empty, 0, false);
    TerminalMirror? _mirror;
    int _requests;
    readonly ITerminalActions? _actions;

    public FlockStore(ConnectionSupervisor supervisor, ITerminalActions actions, IUiDispatcher ui, ILogger<FlockStore> logger)
        : this(new CoreWorkspaceDocuments(supervisor, FlockDocument.Name), ui, TimeProvider.System, logger, actions)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal FlockStore(IWorkspaceDocuments documents, IUiDispatcher ui, TimeProvider time, ILogger? logger = null, ITerminalActions? actions = null)
    {
        _documents = documents;
        _ui = ui;
        _time = time;
        _logger = logger ?? NullLogger.Instance;
        _actions = actions;
    }

    public FlockDocument Document => Volatile.Read(ref _snapshot).Document;

    public ulong Version => Volatile.Read(ref _snapshot).Version;

    public bool IsLoaded => Volatile.Read(ref _snapshot).Loaded;

    /// <summary>
    /// A newer Peguwire wrote it, or it is not a flock this build can read: never written by this build,
    /// so a reshaped document from a newer version (or a hand edit) is left for whoever can read it.
    /// </summary>
    public bool IsReadOnly => Volatile.Read(ref _snapshot) is var s && WriteBlocked(s);

    static bool WriteBlocked(Snapshot snapshot) =>
        snapshot.Unreadable || snapshot.Document.V > FlockDocument.SupportedVersion;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed;

    /// <summary>The sheep whose terminal is <paramref name="terminal"/>, if it has one: its id and record (null until stored).</summary>
    public (string Id, Sheep? Sheep)? SheepOf(Terminal terminal) =>
        FlockDocument.SheepIdOf(terminal) is { } id ? (id, Document.Sheep.GetValueOrDefault(id)) : null;

    void Follow(TerminalMirror? mirror)
    {
        if (_mirror is not null)
            _mirror.Changed -= OnMirrorChanged;
        // A mirror is handed over started: its first snapshot (Reset) is already in, before anyone could listen.
        _mirror = mirror;
        if (mirror is null)
            return;
        mirror.Changed += OnMirrorChanged;
        _ = SyncAsync(mirror.Terminals.Values);
    }

    void OnMirrorChanged(MirrorChange change)
    {
        if (change.Kind == MirrorChangeKind.DocumentChanged)
        {
            if (change.Event?.AsDoc() is { Name: FlockDocument.Name } doc && doc.Version > Version)
                _ = RefreshAsync();
            return;
        }

        if (_mirror is { } mirror)
            _ = SyncAsync(mirror.Terminals.Values);
    }

    /// <summary>
    /// Labels every terminal that has a sheep but not its label, then reconciles the flock with
    /// <paramref name="terminals"/> (all of this core's). Calls while one runs fold into one more run.
    /// </summary>
    internal async Task SyncAsync(IEnumerable<Terminal> terminals)
    {
        // Each run serves every request made before it read the terminals; one made meanwhile runs it again.
        if (Interlocked.Increment(ref _requests) != 1)
            return;
        int served;
        do
        {
            served = Volatile.Read(ref _requests);
            try
            {
                var now = (_mirror?.Terminals.Values ?? terminals).ToList();
                if (_actions is { } actions)
                    foreach (var (address, id) in FlockDocument.Unlabelled(now))
                        if (await actions.LabelAsync(address, new Dictionary<string, string> { [FlockDocument.SheepLabel] = id }).ConfigureAwait(false) is { } error)
                            _logger.LogDebug("Sheep label not set on {Address}: {Error}", address, error);
                var at = _time.GetUtcNow().ToUnixTimeMilliseconds();
                await UpdateAsync(d => d.Reconcile(now, at)).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                _logger.LogDebug("Flock not kept in step: {Message}", e.Message);
            }
        }
        while (Interlocked.Add(ref _requests, -served) > 0);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Flock document not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> (a pure function of the document) and stores it, re-reading and
    /// re-applying on a conflict. False when not stored (not connected, read-only, too many conflicts).
    /// </summary>
    public async Task<bool> UpdateAsync(Func<FlockDocument, FlockDocument> change, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsLoaded)
                await LoadAsync(cancellationToken).ConfigureAwait(false);
            for (var attempt = 0; attempt <= ConflictRetries; attempt++)
            {
                var current = Volatile.Read(ref _snapshot);
                if (WriteBlocked(current))
                    return false;
                var next = change(current.Document);
                if (ReferenceEquals(next, current.Document))
                    return true;
                if (await _documents.TrySetAsync(next.ToJson(), current.Version, cancellationToken).ConfigureAwait(false) is { } version)
                {
                    Set(next, version);
                    return true;
                }

                await LoadAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger.LogWarning("Flock change not stored: the document kept changing ({Retries} conflicts)", ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("Flock change not stored: {Message}", e.Message);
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
        try
        {
            Set(FlockDocument.Parse(value), version);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Never start empty and write that back: it would destroy a flock a newer build reshaped.
            if (FormatOf(value) is { } v and > FlockDocument.SupportedVersion)
                _logger.LogWarning("Flock document version {Version} is format {Format}, newer than this build reads; left as it is", version, v);
            else
                _logger.LogWarning("Flock document version {Version} is not a flock this build reads ({Message}); left as it is", version, e.Message);
            Set(FlockDocument.Empty, version, unreadable: true);
        }
    }

    /// <summary>The document's <c>v</c>, read before the typed read so a reshaped newer flock is named as such.</summary>
    static int? FormatOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty("v", out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    void Set(FlockDocument document, ulong version, bool unreadable = false)
    {
        Volatile.Write(ref _snapshot, new Snapshot(document, version, true, unreadable));
        _ui.Post(() => Changed?.Invoke());
    }
}
