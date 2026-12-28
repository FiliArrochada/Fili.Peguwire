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
    internal const int ConflictRetries = CoreDocument.ConflictRetries;

    readonly CoreDocumentStore<FlockDocument> _doc;
    readonly TimeProvider _time;
    readonly ILogger _logger;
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
        _time = time;
        _logger = logger ?? NullLogger.Instance;
        _actions = actions;
        _doc = new(documents, ui, _logger, "Flock document", FlockDocument.Empty, Read,
            d => d.V > FlockDocument.SupportedVersion, d => d.ToJson());
    }

    public FlockDocument Document => _doc.Document;

    public ulong Version => _doc.Version;

    public bool IsLoaded => _doc.IsLoaded;

    /// <summary>
    /// A newer Peguwire wrote it, or it is not a flock this build can read: never written by this build,
    /// so a reshaped document from a newer version (or a hand edit) is left for whoever can read it.
    /// </summary>
    public bool IsReadOnly => _doc.IsReadOnly;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed
    {
        add => _doc.Changed += value;
        remove => _doc.Changed -= value;
    }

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

    internal void OnMirrorChanged(MirrorChange change)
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

    public Task RefreshAsync(CancellationToken cancellationToken = default) => _doc.RefreshAsync(cancellationToken);

    /// <inheritdoc cref="CoreDocumentStore{TDocument}.UpdateAsync"/>
    public Task<bool> UpdateAsync(Func<FlockDocument, FlockDocument> change, CancellationToken cancellationToken = default) =>
        _doc.UpdateAsync(change, cancellationToken);

    static (FlockDocument, bool) Read(JsonElement value, ulong version, ILogger logger)
    {
        try
        {
            return (FlockDocument.Parse(value), false);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Never start empty and write that back: it would destroy a flock a newer build reshaped.
            if (CoreDocument.FormatOf(value) is { } v and > FlockDocument.SupportedVersion)
                logger.LogWarning("Flock document version {Version} is format {Format}, newer than this build reads; left as it is", version, v);
            else
                logger.LogWarning("Flock document version {Version} is not a flock this build reads ({Message}); left as it is", version, e.Message);
            return (FlockDocument.Empty, true);
        }
    }
}
