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

    /// <summary>Starts a terminal; its address, or the core's reason it did not start. Only <c>again</c> calls it.</summary>
    Task<(string? Address, string? Error)> RunAsync(TerminalRunOptions options, CancellationToken cancel);

    /// <summary>
    /// Removes an ended terminal's record (<c>terminal.rm</c>); null when done, else the core's reason. Only
    /// <c>again</c> calls it, for the ended record its new terminal replaced (D88, ADR-0009's second amendment).
    /// </summary>
    Task<string?> RemoveAsync(string address, CancellationToken cancel);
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
}
