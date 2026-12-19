using System.Text.Json;
using Fili.Peguwire.Common;
using HerdrNet;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Workspaces;

/// <summary>What every core document store shares, whatever its document.</summary>
internal static class CoreDocument
{
    /// <summary>Retries after the first conflicting write.</summary>
    internal const int ConflictRetries = 3;

    /// <summary>A document's <c>v</c>, read before the typed read so a reshaped newer document is named as such.</summary>
    internal static int? FormatOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty("v", out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
}

/// <summary>
/// One core document as a store keeps it (the layout, the flock, the saved templates; ADR-0006): the copy last
/// read or written and its version, read again on demand, and written read-modify-write with the version read,
/// re-reading and re-applying the pure edit on a conflict up to <see cref="CoreDocument.ConflictRetries"/> more
/// times. One operation at a time. A copy this build cannot read, or one a newer build wrote, is shown but never
/// written. Each store says how its document is read, which copies are too new, and when an edit changed nothing.
/// </summary>
internal sealed class CoreDocumentStore<TDocument> where TDocument : class
{
    /// <summary>The copy to show for <paramref name="value"/>, and whether it is unreadable (never written).</summary>
    internal delegate (TDocument Document, bool Unreadable) Reader(JsonElement value, ulong version, ILogger logger);

    sealed record Snapshot(TDocument Document, ulong Version, bool Loaded, bool Unreadable);

    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly string _what;
    readonly TDocument _empty;
    readonly Reader _read;
    readonly Func<TDocument, bool> _tooNew;
    readonly Func<TDocument, JsonElement> _toJson;
    readonly Func<TDocument, TDocument, bool> _same;
    readonly SemaphoreSlim _gate = new(1, 1);
    Snapshot _snapshot;

    /// <param name="what">The document as the log names it ("Layout document").</param>
    /// <param name="same">When an edit changed nothing, so nothing is written: the same instance by default.</param>
    internal CoreDocumentStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger logger, string what, TDocument empty,
        Reader read, Func<TDocument, bool> tooNew, Func<TDocument, JsonElement> toJson, Func<TDocument, TDocument, bool>? same = null)
    {
        (_documents, _ui, _logger, _what, _empty, _read, _tooNew, _toJson) = (documents, ui, logger, what, empty, read, tooNew, toJson);
        _same = same ?? ReferenceEquals;
        _snapshot = new Snapshot(empty, 0, false, false);
    }

    /// <summary>The document as last read or written: empty until <see cref="IsLoaded"/>.</summary>
    public TDocument Document => Volatile.Read(ref _snapshot).Document;

    /// <summary>The version of <see cref="Document"/> in the core.</summary>
    public ulong Version => Volatile.Read(ref _snapshot).Version;

    /// <summary>The document has been read at least once (since it was last forgotten).</summary>
    public bool IsLoaded => Volatile.Read(ref _snapshot).Loaded;

    /// <summary>Not a copy this build may write: unreadable, or from a newer build.</summary>
    public bool IsReadOnly => WriteBlocked(Volatile.Read(ref _snapshot));

    bool WriteBlocked(Snapshot s) => s.Unreadable || _tooNew(s.Document);

    /// <summary>Raised on the UI thread after <see cref="Document"/> or <see cref="IsLoaded"/> changed.</summary>
    public event Action? Changed;

    /// <summary>
    /// Forgets the document: its core is gone or no longer the one in use, until it is read again. Raised at once
    /// when <paramref name="now"/> (the caller is on the UI thread), otherwise posted to it.
    /// </summary>
    public void Forget(bool now)
    {
        Volatile.Write(ref _snapshot, new Snapshot(_empty, 0, false, false));
        if (now)
            Changed?.Invoke();
        else
            _ui.Post(() => Changed?.Invoke());
    }

    /// <summary>Reads the document again. Failures (not connected, a bad value) keep what is shown.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("{What} not read: {Message}", _what, e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> to the current document and stores it. On a conflict reads the document
    /// again and applies <paramref name="change"/> to that, so the change must be a function of its input. False
    /// when it could not be stored (not connected, read-only, too many conflicts).
    /// </summary>
    public async Task<bool> UpdateAsync(Func<TDocument, TDocument> change, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsLoaded)
                await LoadAsync(cancellationToken).ConfigureAwait(false);
            for (var attempt = 0; attempt <= CoreDocument.ConflictRetries; attempt++)
            {
                var current = Volatile.Read(ref _snapshot);
                if (WriteBlocked(current))
                {
                    _logger.LogDebug("{What} version {Version} is not one this build writes; not written", _what, current.Version);
                    return false;
                }

                var next = change(current.Document);
                if (_same(next, current.Document))
                    return true;
                if (await _documents.TrySetAsync(_toJson(next), current.Version, cancellationToken).ConfigureAwait(false) is { } version)
                {
                    Set(next, version, unreadable: false);
                    return true;
                }

                _logger.LogDebug("{What} changed since version {Version}; reading it again", _what, current.Version);
                await LoadAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger.LogWarning("{What} change not stored: the document kept changing ({Retries} conflicts)", _what, CoreDocument.ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("{What} change not stored: {Message}", _what, e.Message);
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
        var (document, unreadable) = _read(value, version, _logger);
        Set(document, version, unreadable);
    }

    void Set(TDocument document, ulong version, bool unreadable)
    {
        Volatile.Write(ref _snapshot, new Snapshot(document, version, true, unreadable));
        _ui.Post(() => Changed?.Invoke());
    }
}
