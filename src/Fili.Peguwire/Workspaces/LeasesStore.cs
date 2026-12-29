using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// One core's leases (core document <c>peguwire.leases</c>, design 39 §2), which <c>peguwire lease</c> writes: read
/// when the core connects and whenever it changes, for the Board page's <i>Leases</i>. The app never writes it: a
/// lease is the agents' agreement, and the person changes nothing there.
/// </summary>
public sealed class LeasesStore
{
    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    sealed record Snapshot(LeasesDocument Document, ulong Version);

    Snapshot _snapshot = new(LeasesDocument.Empty, 0);
    TerminalMirror? _mirror;

    /// <summary>The store over <paramref name="supervisor"/>'s core, following its connection.</summary>
    public LeasesStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger? logger = null)
        : this(new CoreWorkspaceDocuments(supervisor, LeasesDocument.Name), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
            else if (s.State != HerdrConnectionState.Connecting)
                Set(LeasesDocument.Empty, 0); // gone with its core until read again
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal LeasesStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>The leases as last read.</summary>
    public LeasesDocument Document => Volatile.Read(ref _snapshot).Document;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed;

    void Follow(TerminalMirror? mirror)
    {
        if (_mirror is not null)
            _mirror.Changed -= OnMirrorChanged;
        _mirror = mirror;
        if (mirror is null)
            return;
        mirror.Changed += OnMirrorChanged;
        _ = RefreshAsync();
    }

    internal void OnMirrorChanged(MirrorChange change)
    {
        if (change.Kind == MirrorChangeKind.DocumentChanged
            && change.Event?.AsDoc() is { Name: LeasesDocument.Name } doc && doc.Version > Volatile.Read(ref _snapshot).Version)
            _ = RefreshAsync();
    }

    /// <summary>Reads the leases again.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
            Set(LeasesDocument.Parse(value), version);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Leases not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    void Set(LeasesDocument document, ulong version)
    {
        var before = Volatile.Read(ref _snapshot);
        Volatile.Write(ref _snapshot, new Snapshot(document, version));
        if (before.Version != version)
            _ui.Post(() => Changed?.Invoke());
    }
}
