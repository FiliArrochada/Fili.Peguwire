using System.Text.Json;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.Command.Layout;

/// <summary>What the layout verbs need of a core: its terminals, labels and documents (tests: in memory).</summary>
internal interface ILayoutCore
{
    /// <summary>This core's terminals, finished ones included.</summary>
    Task<IReadOnlyList<Terminal>> TerminalsAsync(CancellationToken cancel);

    /// <summary>Sets labels on a terminal; an empty value removes one.</summary>
    Task LabelAsync(string address, IReadOnlyDictionary<string, string> labels, CancellationToken cancel);

    /// <summary>A document's value (JSON null when never written) and its version (0 then).</summary>
    Task<(JsonElement Value, ulong Version)> GetAsync(string name, CancellationToken cancel);

    /// <summary>Writes if <paramref name="version"/> is still current; false on a conflict.</summary>
    Task<bool> TrySetAsync(string name, JsonElement value, ulong version, CancellationToken cancel);

    /// <summary>
    /// A document on a machine linked to this core (<paramref name="machine"/>, as <c>hc machine ls</c> names it),
    /// through this core (D95). Only <c>mail</c> calls it, to leave a message where its terminal reads it.
    /// </summary>
    Task<(JsonElement Value, ulong Version)> GetOnAsync(string name, string machine, CancellationToken cancel);

    /// <summary>Writes a linked machine's document if <paramref name="version"/> is still current there; false on a conflict.</summary>
    Task<bool> TrySetOnAsync(string name, JsonElement value, ulong version, string machine, CancellationToken cancel);

    /// <summary>Starts a terminal; its address, or the core's reason it did not start. Only <c>again</c> calls it.</summary>
    Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options, CancellationToken cancel);

    /// <summary>
    /// Removes an ended terminal's record (<c>terminal.rm</c>); null when done, else the core's reason. Only
    /// <c>again</c> calls it, for the ended record its new terminal replaced (D88, ADR-0009's second amendment).
    /// </summary>
    Task<string?> RemoveAsync(string address, CancellationToken cancel);

    /// <summary>
    /// Starts hearing changes to <paramref name="documents"/> and to <paramref name="terminal"/> (the core's events,
    /// never a poll). Only <c>inbox --wait</c> and <c>lease take --wait</c> call it, before their first read, so no change
    /// is missed.
    /// </summary>
    Task<ILayoutChanges> WatchAsync(IReadOnlyCollection<string> documents, string? terminal, CancellationToken cancel);
}

/// <summary>Changes as the core announces them; what changed is read again, never taken from the event.</summary>
internal interface ILayoutChanges : IAsyncDisposable
{
    /// <summary>Waits for the next change: true when one came, false when the connection ended.</summary>
    Task<bool> NextAsync(CancellationToken cancel);
}

/// <summary>A Herdr Core, over its own connection.</summary>
internal sealed class HerdrLayoutCore(HerdrConnection core) : ILayoutCore
{
    public async Task<IReadOnlyList<Terminal>> TerminalsAsync(CancellationToken cancel) =>
        (await core.Terminals.ListAsync(all: true, cancellationToken: cancel).ConfigureAwait(false)).Terminals;

    public Task LabelAsync(string address, IReadOnlyDictionary<string, string> labels, CancellationToken cancel) =>
        core.Terminals.LabelAsync(address, labels, cancel);

    public async Task<(JsonElement Value, ulong Version)> GetAsync(string name, CancellationToken cancel)
    {
        var got = await core.Documents.GetAsync(name, cancel).ConfigureAwait(false);
        return (got.Value, got.Version);
    }

    public async Task<bool> TrySetAsync(string name, JsonElement value, ulong version, CancellationToken cancel)
    {
        try
        {
            await core.Documents.SetAsync(name, value, version, cancel).ConfigureAwait(false);
            return true;
        }
        catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Conflict)
        {
            return false;
        }
    }

    public async Task<(JsonElement Value, ulong Version)> GetOnAsync(string name, string machine, CancellationToken cancel)
    {
        var got = await core.Documents.GetAsync(name, machine, cancel).ConfigureAwait(false);
        return (got.Value, got.Version);
    }

    public async Task<bool> TrySetOnAsync(string name, JsonElement value, ulong version, string machine, CancellationToken cancel)
    {
        try
        {
            await core.Documents.SetAsync(name, value, version, machine, cancel).ConfigureAwait(false);
            return true;
        }
        catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Conflict)
        {
            return false;
        }
    }

    public async Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options, CancellationToken cancel)
    {
        try
        {
            return ((await core.Terminals.RunAsync(options, cancel).ConfigureAwait(false)).Address, null);
        }
        catch (HerdrRpcException e)
        {
            return (null, e.Message);
        }
    }

    public async Task<string?> RemoveAsync(string address, CancellationToken cancel)
    {
        try
        {
            await core.Terminals.RemoveAsync(address, cancel).ConfigureAwait(false);
            return null;
        }
        catch (HerdrRpcException e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Subscribes to everything and keeps what <see cref="Wakes"/> says. The core's own filters are not used: before
    /// 0.1.22 it has no <c>docs</c> filter and ignores one, and its <c>terminal</c> filter then keeps every document's
    /// change out, so a wait heard nothing (found live on 0.1.21).
    /// </summary>
    public async Task<ILayoutChanges> WatchAsync(IReadOnlyCollection<string> documents, string? terminal, CancellationToken cancel) =>
        new Changes(await core.Events.SubscribeAsync(cancellationToken: cancel).ConfigureAwait(false), documents, terminal);

    /// <summary>
    /// Whether a notification is a change <c>inbox --wait</c> reads again for: one of <paramref name="documents"/> changed on
    /// this core, anything happened to <paramref name="terminal"/> (it ended, or its role changed), or the subscriber
    /// fell behind and got a fresh snapshot. Heartbeats, other documents and other terminals are not.
    /// </summary>
    internal static bool Wakes(HerdrNotification notification, IReadOnlyCollection<string> documents, string? terminal) => notification switch
    {
        HerdrMissed => true,
        HerdrEvent { Machine: null, Type: HerdrEventTypes.Doc } doc => DocName(doc) is { } name && documents.Contains(name),
        HerdrEvent { Machine: null } other => terminal is not null && other.Terminal == terminal,
        _ => false,
    };

    static string? DocName(HerdrEvent doc)
    {
        try
        {
            return doc.AsDoc()?.Name;
        }
        catch (HerdrProtocolException)
        {
            return null;
        }
    }

    /// <summary>A subscription's changes for one wait; the end of its channel is the end of the connection.</summary>
    sealed class Changes(EventSubscription subscription, IReadOnlyCollection<string> documents, string? terminal) : ILayoutChanges
    {
        IAsyncEnumerator<HerdrNotification>? _events;

        public async Task<bool> NextAsync(CancellationToken cancel)
        {
            _events ??= subscription.ReadAllAsync(cancel).GetAsyncEnumerator(cancel);
            while (await _events.MoveNextAsync().ConfigureAwait(false))
                if (Wakes(_events.Current, documents, terminal))
                    return true;
            return false;
        }

        public async ValueTask DisposeAsync()
        {
            if (_events is not null)
                await _events.DisposeAsync().ConfigureAwait(false);
            await subscription.DisposeAsync().ConfigureAwait(false);
        }
    }
}
