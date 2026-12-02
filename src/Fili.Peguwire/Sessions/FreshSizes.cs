using System.Text.Json.Nodes;
using Fili.Peguwire.Agents;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// How big a fresh session of each agent is on each computer (design 22 D21 step 3, 22d step 3): the
/// context of the first request of its sessions seen from their start (history entry field
/// <c>baseCtx</c>; for history written before it, the context after the first turn, <c>firstCtx</c>),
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
    /// Per agent, the median size of its <see cref="Sample"/> latest sessions that have one (entries in
    /// the order they ended, as the archive keeps them); an even count takes the mean of the middle two.
    /// The size is <c>baseCtx</c>, the first request's context, once any session of that agent has one:
    /// <c>firstCtx</c> holds the first turn's work too (more than twice as much, live 2026-12-02), and a
    /// session started from a handoff does that work at once, so the two are never mixed. Until then,
    /// <c>firstCtx</c>. Entries without a positive size are left out.
    /// </summary>
    internal static IReadOnlyDictionary<string, long> Measure(JsonArray entries)
    {
        var byAgent = new Dictionary<string, (List<long> Base, List<long> First)>();
        foreach (var e in entries)
        {
            if (HistoryEntry.Read(e) is not { Agent: { } agent } entry)
                continue;
            if (!byAgent.TryGetValue(agent, out var lists))
                byAgent[agent] = lists = ([], []);
            if (entry.BaseCtx is >= 1 and { } baseCtx)
                lists.Base.Add(baseCtx);
            if (entry.FirstCtx is >= 1 and { } first)
                lists.First.Add(first);
        }
        return byAgent.Where(p => p.Value.Base.Count + p.Value.First.Count > 0)
            .ToDictionary(p => p.Key, p => Median((p.Value.Base.Count > 0 ? p.Value.Base : p.Value.First).TakeLast(Sample).Order().ToList()));
    }

    /// <summary>
    /// What a cache read costs against fresh input: a tenth, as Anthropic and OpenAI bill it (their price
    /// pages, 2026; Google bills about a quarter). Only a share: no agent reports its prices.
    /// </summary>
    public const double CacheReadWeight = 0.1;

    /// <summary>What writing the cache costs against fresh input (Anthropic's five-minute cache): a fresh session pays it once for its own prefix.</summary>
    public const double CacheWriteWeight = 1.25;

    /// <summary>
    /// The cue is offered only when a fresh start pays back within this many requests (a turn makes one
    /// per tool call, so about a turn or two of work): a smaller saving is not worth a handoff.
    /// </summary>
    public const int PaysBackWithin = 20;

    /// <summary>
    /// After how many requests a fresh start of <paramref name="fresh"/> tokens pays back, for a session
    /// that sends <paramref name="used"/> now, <paramref name="cacheRead"/> of them read from the cache;
    /// null when it saves nothing. Each request costs (uncached + <see cref="CacheReadWeight"/> x cached)
    /// input, the fresh session's with the same share cached. The switch costs one request at the present
    /// size (the turn that writes the handoff makes at least one) and the fresh session's first, which
    /// writes its cache (<see cref="CacheWriteWeight"/>). Unknown cache: nothing counted as cached.
    /// </summary>
    public static int? PaybackRequests(long used, long? cacheRead, long fresh)
    {
        if (used <= 0 || fresh <= 0 || fresh >= used)
            return null;
        var cached = Math.Clamp((double)(cacheRead ?? 0) / used, 0, 1);
        var perToken = 1 - (1 - CacheReadWeight) * cached; // what one token in the context costs, each request
        var saving = (used - fresh) * perToken;
        var switching = used * perToken + fresh * CacheWriteWeight;
        return (int)Math.Ceiling(switching / saving);
    }

    static long Median(List<long> sorted) => sorted.Count % 2 == 1
        ? sorted[sorted.Count / 2]
        : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}
