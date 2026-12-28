using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// One core's board (core document <c>peguwire.board</c>, design 38), which <c>peguwire board</c> writes: read
/// when the core connects and whenever it changes, for the Board page. The app never writes it, and never logs
/// a word of it.
/// </summary>
public sealed class BoardStore
{
    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    sealed record Snapshot(BoardDocument Document, ulong Version);

    Snapshot _snapshot = new(BoardDocument.Empty, 0);
    TerminalMirror? _mirror;

    /// <summary>The store over <paramref name="supervisor"/>'s core, following its connection.</summary>
    public BoardStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger? logger = null)
        : this(new CoreWorkspaceDocuments(supervisor, BoardDocument.Name), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
            else if (s.State != HerdrConnectionState.Connecting)
                Set(BoardDocument.Empty, 0); // gone with its core until read again
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal BoardStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// What <paramref name="board"/> holds, as the companion is told it (design 38 §3, D84): its lanes, the items still
    /// queued (given ones are someone's already), and the checks due at <paramref name="now"/>. Counts only.
    /// </summary>
    public static Companion.Tools.BoardCounts Counts(BoardDocument board, long now) =>
        new(board.Lanes.Count, board.Lanes.Sum(l => l.Queue.Count(i => i.GivenTo is null)), board.Due(now));

    /// <summary>The board as last read.</summary>
    public BoardDocument Document => Volatile.Read(ref _snapshot).Document;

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
            && change.Event?.AsDoc() is { Name: BoardDocument.Name } doc && doc.Version > Volatile.Read(ref _snapshot).Version)
            _ = RefreshAsync();
    }

    /// <summary>Reads the board again.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
            Set(BoardDocument.Parse(value), version);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Board not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    void Set(BoardDocument document, ulong version)
    {
        var before = Volatile.Read(ref _snapshot);
        Volatile.Write(ref _snapshot, new Snapshot(document, version));
        if (before.Version != version)
            _ui.Post(() => Changed?.Invoke());
    }
}
