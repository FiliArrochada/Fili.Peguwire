using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// How big a fresh session of each agent is on each computer (design 22 D21 step 3): the context
/// after the first turn of its sessions seen from their start (history entry field <c>firstCtx</c>),
/// measured, never guessed. A session's size depends on what that computer loads into every agent
/// (instructions, tools), so it is kept per core. <see cref="HistoryArchive"/> fills it from the
/// archive; the rows read it to say what a fresh start would bring each turn down to.
/// </summary>
public sealed class FreshSizes
{
    /// <summary>The one every list reads, filled by the app's archive.</summary>
    public static FreshSizes Shared { get; } = new();

    /// <summary>How many of an agent's latest measured sessions make its size: enough that one odd start does not decide it.</summary>
    public const int Sample = 5;

    readonly Lock _lock = new();
    Dictionary<string, IReadOnlyDictionary<string, long>> _byCore = [];

    /// <summary>Raised, on any thread, when a computer's sizes changed.</summary>
    public event Action? Changed;

    /// <summary>A fresh <paramref name="agent"/> session's tokens on core <paramref name="coreId"/>; null when none was measured there.</summary>
    public long? Of(string? coreId, string? agent)
    {
        if (coreId is null || agent is null)
            return null;
        lock (_lock)
            return _byCore.TryGetValue(coreId, out var sizes) && sizes.TryGetValue(agent, out var size) ? size : null;
    }

    /// <summary>Takes core <paramref name="coreId"/>'s sizes from its archived <paramref name="entries"/>.</summary>
    public void Set(string coreId, JsonArray entries)
    {
        var sizes = Measure(entries);
        lock (_lock)
        {
            if (_byCore.TryGetValue(coreId, out var old) && old.Count == sizes.Count && sizes.All(s => old.GetValueOrDefault(s.Key) == s.Value))
                return;
            _byCore = new(_byCore) { [coreId] = sizes };
        }
        Changed?.Invoke();
    }

    /// <summary>
    /// Per agent, the median <c>firstCtx</c> of its <see cref="Sample"/> latest sessions that have one
    /// (entries in the order they ended, as the archive keeps them); an even count takes the mean of
    /// the middle two. Entries without a positive size are left out.
    /// </summary>
    internal static IReadOnlyDictionary<string, long> Measure(JsonArray entries)
    {
        var byAgent = new Dictionary<string, List<long>>();
        foreach (var e in entries)
        {
            if (e is not JsonObject o || o["agent"] is not JsonValue a || a.GetValueKind() != JsonValueKind.String
                || o["firstCtx"] is not JsonValue f || f.GetValueKind() != JsonValueKind.Number || !f.TryGetValue(out double size) || size < 1)
                continue;
            var agent = a.GetValue<string>();
            if (!byAgent.TryGetValue(agent, out var list))
                byAgent[agent] = list = [];
            list.Add((long)size);
        }
        return byAgent.ToDictionary(p => p.Key, p => Median(p.Value.TakeLast(Sample).Order().ToList()));
    }

    static long Median(List<long> sorted) => sorted.Count % 2 == 1
        ? sorted[sorted.Count / 2]
        : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}
