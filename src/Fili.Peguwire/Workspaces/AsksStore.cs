using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// One core's open asks (core document <c>peguwire.asks</c>, design 21 §5), which <c>peguwire flag</c>
/// writes: read when the core connects and whenever it changes; an ask is cleared, for every viewer, by
/// a read-modify-write with the version read, again on a conflict. Asks a newer build wrote are shown but
/// never written. A note is never logged.
/// </summary>
public sealed class AsksStore
{
    internal const int ConflictRetries = CoreDocument.ConflictRetries;

    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    sealed record Snapshot(AsksDocument Document, ulong Version);

    Snapshot _snapshot = new(AsksDocument.Empty, 0);
    TerminalMirror? _mirror;

    /// <summary>The store over <paramref name="supervisor"/>'s core, following its connection.</summary>
    public AsksStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger? logger = null)
        : this(new CoreWorkspaceDocuments(supervisor, AsksDocument.Name), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
            else if (s.State != HerdrConnectionState.Connecting)
                Set(AsksDocument.Empty, 0); // gone with its core until read again
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal AsksStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>The open asks as last read.</summary>
    public AsksDocument Document => Volatile.Read(ref _snapshot).Document;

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

    void OnMirrorChanged(MirrorChange change)
    {
        if (change.Kind == MirrorChangeKind.DocumentChanged
            && change.Event?.AsDoc() is { Name: AsksDocument.Name } doc && doc.Version > Volatile.Read(ref _snapshot).Version)
            _ = RefreshAsync();
    }

    /// <summary>Reads the asks again.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
            Set(AsksDocument.Parse(value), version);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Asks not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Clears <paramref name="address"/>'s ask for every viewer (shown or dismissed). False when not stored:
    /// not connected, written by a newer build, or still changing after <see cref="ConflictRetries"/>.
    /// An ask made again meanwhile (another flag, newer than the one shown) is kept.
    /// </summary>
    public async Task<bool> ClearAsync(string address, long shownAt, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt <= ConflictRetries; attempt++)
            {
                var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
                var document = AsksDocument.Parse(value);
                Set(document, version);
                if (!document.Asks.TryGetValue(address, out var ask) || ask.At > shownAt)
                    return true;
                if (!document.Writable)
                    return false;
                var next = document.With(address, null);
                if (await _documents.TrySetAsync(next.ToJson(), version, cancellationToken).ConfigureAwait(false) is { } stored)
                {
                    Set(next, stored);
                    return true;
                }
            }
            _logger.LogWarning("An ask was not cleared: the asks kept changing ({Retries} conflicts)", ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("An ask was not cleared: {Message}", e.Message);
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    void Set(AsksDocument document, ulong version)
    {
        var before = Volatile.Read(ref _snapshot);
        Volatile.Write(ref _snapshot, new Snapshot(document, version));
        if (before.Version != version || !ReferenceEquals(before.Document, document) && before.Document.Asks.Count + document.Asks.Count > 0)
            _ui.Post(() => Changed?.Invoke());
    }
}
