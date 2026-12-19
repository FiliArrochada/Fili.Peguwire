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
    internal const int ConflictRetries = CoreDocument.ConflictRetries;

    readonly CoreDocumentStore<SavedTemplatesDocument> _doc;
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

    internal SavedTemplatesStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null) =>
        _doc = new(documents, ui, logger ?? NullLogger.Instance, "Saved templates", SavedTemplatesDocument.Empty, Read,
            d => d.V > SavedTemplatesDocument.SupportedVersion, d => d.ToJson(), (a, b) => a.SameAs(b));

    public SavedTemplatesDocument Document => _doc.Document;

    /// <summary>Read from its core (since it last connected).</summary>
    public bool IsLoaded => _doc.IsLoaded;

    /// <summary>Not a copy this build may write: unreadable, or from a newer build.</summary>
    public bool IsReadOnly => _doc.IsReadOnly;

    /// <summary>Raised on the UI thread after <see cref="Document"/> or <see cref="IsLoaded"/> changed.</summary>
    public event Action? Changed
    {
        add => _doc.Changed += value;
        remove => _doc.Changed -= value;
    }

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
            && change.Event?.AsDoc() is { Name: SavedTemplatesDocument.Name } doc && doc.Version > _doc.Version)
            _ = RefreshAsync();
    }

    /// <summary>Its core went away: what it held no longer counts until it is read again.</summary>
    internal void Lost() => _doc.Forget(now: false);

    public Task RefreshAsync(CancellationToken cancellationToken = default) => _doc.RefreshAsync(cancellationToken);

    /// <inheritdoc cref="CoreDocumentStore{TDocument}.UpdateAsync"/>
    public Task<bool> UpdateAsync(Func<SavedTemplatesDocument, SavedTemplatesDocument> change, CancellationToken cancellationToken = default) =>
        _doc.UpdateAsync(change, cancellationToken);

    static (SavedTemplatesDocument, bool) Read(JsonElement value, ulong version, ILogger logger)
    {
        if (SavedTemplatesDocument.Readable(value))
            return (SavedTemplatesDocument.Parse(value), false);
        // Never start empty and write that back: it would destroy what a newer build or a hand edit made.
        logger.LogWarning("Saved templates version {Version} are not in a shape this build reads; left as they are", version);
        return (SavedTemplatesDocument.Empty, true);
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
