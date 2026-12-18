using System.Text.Json;
using Fili.Peguwire.Common;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Templates;

/// <summary>
/// One core's copy of the saved templates (core document <c>peguwire.templates</c>, design 33 §4.5): read when the
/// core connects and whenever another viewer wrote it; written read-modify-write with the version read, re-applying
/// the pure edit on a conflict, as the layout document. A copy this build cannot read, or one a newer build wrote,
/// is never written.
/// </summary>
public sealed class SavedTemplatesStore
{
    internal const int ConflictRetries = 3;

    sealed record Snapshot(SavedTemplatesDocument Document, ulong Version, bool Loaded, bool Unreadable = false);

    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    Snapshot _snapshot = new(SavedTemplatesDocument.Empty, 0, false);
    TerminalMirror? _mirror;

    /// <summary>The store over <paramref name="supervisor"/>'s core, following its connection.</summary>
    public SavedTemplatesStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger? logger = null)
        : this(new CoreWorkspaceDocuments(supervisor, SavedTemplatesDocument.Name), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
            else if (s.State != HerdrConnectionState.Connecting)
                Lost();
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal SavedTemplatesStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    public SavedTemplatesDocument Document => Volatile.Read(ref _snapshot).Document;

    /// <summary>Read from its core (since it last connected).</summary>
    public bool IsLoaded => Volatile.Read(ref _snapshot).Loaded;

    /// <summary>Not a copy this build may write: unreadable, or from a newer build.</summary>
    public bool IsReadOnly => WriteBlocked(Volatile.Read(ref _snapshot));

    static bool WriteBlocked(Snapshot s) => s.Unreadable || s.Document.V > SavedTemplatesDocument.SupportedVersion;

    /// <summary>Raised on the UI thread after <see cref="Document"/> or <see cref="IsLoaded"/> changed.</summary>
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
            && change.Event?.AsDoc() is { Name: SavedTemplatesDocument.Name } doc && doc.Version > Volatile.Read(ref _snapshot).Version)
            _ = RefreshAsync();
    }

    /// <summary>Its core went away: what it held no longer counts until it is read again.</summary>
    internal void Lost()
    {
        Volatile.Write(ref _snapshot, new Snapshot(SavedTemplatesDocument.Empty, 0, false));
        _ui.Post(() => Changed?.Invoke());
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
            _logger.LogDebug("Saved templates not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> (a pure function of the document) and stores it, re-reading and re-applying
    /// on a conflict. False when not stored (not connected, read-only, too many conflicts).
    /// </summary>
    public async Task<bool> UpdateAsync(Func<SavedTemplatesDocument, SavedTemplatesDocument> change, CancellationToken cancellationToken = default)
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
                if (next.SameAs(current.Document))
                    return true;
                if (await _documents.TrySetAsync(next.ToJson(), current.Version, cancellationToken).ConfigureAwait(false) is { } version)
                {
                    Set(next, version);
                    return true;
                }

                await LoadAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger.LogWarning("Saved templates not stored: the document kept changing ({Retries} conflicts)", ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("Saved templates not stored: {Message}", e.Message);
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
        if (SavedTemplatesDocument.Readable(value))
            Set(SavedTemplatesDocument.Parse(value), version);
        else
        {
            // Never start empty and write that back: it would destroy what a newer build or a hand edit made.
            _logger.LogWarning("Saved templates version {Version} are not in a shape this build reads; left as they are", version);
            Set(SavedTemplatesDocument.Empty, version, unreadable: true);
        }
    }

    void Set(SavedTemplatesDocument document, ulong version, bool unreadable = false)
    {
        Volatile.Write(ref _snapshot, new Snapshot(document, version, true, unreadable));
        _ui.Post(() => Changed?.Invoke());
    }
}

/// <summary>
/// The saved templates across every connected computer (design 33 §4.5): what this device shows is every loaded
/// copy merged, and each writable copy that differs from that is brought to it, so a template saved on one computer
/// reaches the others as they connect. Saving or deleting writes to every connected copy.
/// </summary>
public sealed class SavedTemplatesSync
{
    readonly Func<IReadOnlyList<SavedTemplatesStore>> _stores;
    readonly TimeProvider _clock;
    readonly HashSet<SavedTemplatesStore> _watched = [];
    readonly Lock _lock = new();
    int _requests;
    Task _run = Task.CompletedTask;

    public SavedTemplatesSync(Func<IReadOnlyList<SavedTemplatesStore>> stores, TimeProvider? clock = null)
    {
        _stores = stores;
        _clock = clock ?? TimeProvider.System;
        Watch();
    }

    /// <summary>Every loaded copy, merged: what is shown, a copy from a newer build included.</summary>
    public SavedTemplatesDocument Merged => MergeOf(_stores().Where(s => s.IsLoaded));

    /// <summary>The copies this build may write, merged: what is written, so a newer build's copy is shown but never spread.</summary>
    SavedTemplatesDocument Writable => MergeOf(WritableStores());

    IEnumerable<SavedTemplatesStore> WritableStores() => _stores().Where(s => s.IsLoaded && !s.IsReadOnly);

    static SavedTemplatesDocument MergeOf(IEnumerable<SavedTemplatesStore> stores) =>
        stores.Select(s => s.Document).Aggregate(SavedTemplatesDocument.Empty, (a, b) => a.Merge(b));

    /// <summary>The templates to offer: every connected computer's, merged.</summary>
    public IReadOnlyList<SavedTemplate> Shown => Merged.Shown;

    /// <summary>Raised on the UI thread after what <see cref="Shown"/> holds may have changed.</summary>
    public event Action? Changed;

    /// <summary>Starts watching copies that came since (a computer was added).</summary>
    public void Watch()
    {
        foreach (var store in _stores())
            if (_watched.Add(store))
                store.Changed += OnStoreChanged;
    }

    void OnStoreChanged()
    {
        Changed?.Invoke();
        _ = KeepInStepAsync();
    }

    /// <summary>
    /// Brings every writable, loaded copy to the merge of all of them. Calls while one runs fold into one more run;
    /// a copy already the same is not written, so copies that agree stop writing. A call made while a run goes on
    /// gets that run, which then goes round once more for it.
    /// </summary>
    public Task KeepInStepAsync()
    {
        lock (_lock)
        {
            if (Interlocked.Increment(ref _requests) != 1)
                return _run;
            return _run = RunAsync();
        }
    }

    async Task RunAsync()
    {
        await Task.Yield();
        int served;
        do
        {
            served = Volatile.Read(ref _requests);
            var merged = Writable;
            foreach (var store in WritableStores())
                if (!store.Document.Merge(merged).SameAs(store.Document))
                    await store.UpdateAsync(d => d.Merge(merged)).ConfigureAwait(false);
        }
        while (Interlocked.Add(ref _requests, -served) > 0);
    }

    /// <summary>Saves <paramref name="template"/> on every connected computer; false when no copy took it.</summary>
    public Task<bool> SaveAsync(SavedTemplate template) =>
        WriteAsync(d => d.Save(template, _clock.GetUtcNow().ToUnixTimeMilliseconds()));

    /// <summary>Deletes template <paramref name="id"/> on every connected computer; false when no copy took it.</summary>
    public Task<bool> DeleteAsync(string id) =>
        WriteAsync(d => d.Delete(id, _clock.GetUtcNow().ToUnixTimeMilliseconds()));

    /// <summary>The change made once, on the merge, then merged into each copy: every copy gets the same record.</summary>
    async Task<bool> WriteAsync(Func<SavedTemplatesDocument, SavedTemplatesDocument> change)
    {
        var next = change(Writable);
        var any = false;
        foreach (var store in WritableStores().ToList())
            any |= await store.UpdateAsync(d => d.Merge(next)).ConfigureAwait(false);
        return any;
    }
}
