using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// Core document <c>peguwire.leases</c> (design 39 §2, D116, C18): who holds each shared resource on this core, until
/// when, and who waits for it, first come first served. A lease records agreement among agents that use it: it enforces
/// nothing and never ends, pauses or slows a program (ADR-0009). It belongs to a terminal, never a role. A holder that
/// ended does not free it: its run may outlive its terminal, so the lease waits out its time (C18). A queue entry whose
/// terminal ended is dropped. Name and fields frozen once published. Every edit is pure, so a write that clashes is read
/// and applied again.
/// </summary>
public sealed record LeasesDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire.leases";

    /// <summary>The version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The longest lease name, in characters.</summary>
    public const int MaxName = 40;

    /// <summary>The most leases on a core, and terminals waiting for one (the core takes at most 1 MiB a document).</summary>
    public const int MaxLeases = 32, MaxQueue = 20;

    /// <summary>The shortest and the longest time a lease is taken for.</summary>
    public static readonly TimeSpan ShortestTtl = TimeSpan.FromMinutes(1), LongestTtl = TimeSpan.FromHours(24);

    /// <summary>The most free memory a lease may ask for, in GB: more is a typo, not a computer.</summary>
    public const double MaxMinFree = 4096;

    /// <summary>An empty document, as when the core has never stored one.</summary>
    public static readonly LeasesDocument Empty = new();

    /// <summary>Version.</summary>
    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>Every lease, by name.</summary>
    [JsonPropertyName("leases")]
    public IReadOnlyDictionary<string, Lease> Leases { get; init; } = new Dictionary<string, Lease>();

    /// <summary>Fields a newer build wrote, kept on every write.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>True when this build may write it (never one a newer build wrote).</summary>
    [JsonIgnore]
    public bool Writable => V <= SupportedVersion;

    /// <summary>
    /// Asks for lease <paramref name="name"/> for <paramref name="who"/>, for <paramref name="ttl"/> ms from
    /// <paramref name="now"/>. It is taken when nobody else holds it (a holder that ended still holds it until its time
    /// is up, C18), no live terminal waits ahead of <paramref name="who"/> whose own memory floor is met, and
    /// <paramref name="freeGb"/> (this computer's free memory, null when it cannot be read) is at least
    /// <paramref name="minFree"/>. Its holder asking again renews it. Otherwise it is refused with why, and with
    /// <paramref name="queue"/> the caller joins the end of the queue once, keeping its place there. Queue entries of
    /// terminals not in <paramref name="live"/> are dropped either way.
    /// </summary>
    public LeaseChange Take(string name, string who, long ttl, double minFree, double? freeGb, IReadOnlySet<string> live, long now, bool queue)
    {
        if (!IsName(name))
            return LeaseChange.No($"a lease's name is 1 to {MaxName} letters, digits, '.', '-' or '_'");
        if (ttl < (long)ShortestTtl.TotalMilliseconds || ttl > (long)LongestTtl.TotalMilliseconds)
            return LeaseChange.No($"--ttl is from {ShortestTtl.TotalMinutes:0} minute to {LongestTtl.TotalHours:0} hours");
        if (minFree < 0 || minFree > MaxMinFree || double.IsNaN(minFree))
            return LeaseChange.No($"--min-free is a number of GB from 0 to {MaxMinFree:0}");
        if (minFree > 0 && freeGb is null)
            return LeaseChange.No("this computer's free memory cannot be read here, so --min-free cannot be kept; take the lease without it");
        if (!Leases.ContainsKey(name) && Leases.Count >= MaxLeases)
            return LeaseChange.No($"a core holds at most {MaxLeases} leases");

        var lease = Leases.GetValueOrDefault(name) ?? new Lease();
        var waiting = lease.Queue.Where(e => live.Contains(e.Who)).ToList();
        lease = lease with { Queue = waiting };

        var held = lease.Holder is { } holder && holder != who && lease.Until > now;
        var ahead = waiting.TakeWhile(e => e.Who != who).Where(e => Met(e.MinFree, freeGb)).Select(e => e.Who).ToList();
        if (!held && ahead.Count == 0 && Met(minFree, freeGb))
        {
            var taken = lease with { Holder = who, At = now, Until = now + ttl, Queue = waiting.Where(e => e.Who != who).ToList() };
            return LeaseChange.Took(With(name, taken), taken.Until);
        }

        var why = held ? $"{name} is held by {lease.Holder} until {Clock(lease.Until)}"
            : ahead.Count > 0 ? $"{ahead.Count} ahead of you for {name}: {string.Join(", ", ahead)}"
            : $"this computer has {freeGb!.Value.ToString("0.0", CultureInfo.InvariantCulture)} GB free; you asked for {minFree.ToString("0.#", CultureInfo.InvariantCulture)}";
        if (!queue)
            return LeaseChange.No(why);
        if (waiting.All(e => e.Who != who))
        {
            if (waiting.Count >= MaxQueue)
                return LeaseChange.No($"{why}, and its queue holds at most {MaxQueue}");
            waiting.Add(new LeaseWait { Who = who, At = now, MinFree = minFree });
        }
        return LeaseChange.Waits(With(name, lease with { Queue = waiting }), why);
    }

    /// <summary>
    /// Gives lease <paramref name="name"/> back: refused while someone else holds it. Takes <paramref name="who"/> off
    /// every queue too, so a terminal that is done with leases leaves nothing behind.
    /// </summary>
    public LeaseChange Give(string name, string who, long now)
    {
        if (Leases.GetValueOrDefault(name) is { Holder: { } holder } held && holder != who && held.Until > now)
            return LeaseChange.No($"{name} is held by {holder} until {Clock(held.Until)}, not by you");
        var next = Leave(who);
        if (next.Leases.GetValueOrDefault(name) is { } lease && lease.Holder == who)
            next = next.With(name, lease with { Holder = null, Until = 0 });
        return LeaseChange.To(next);
    }

    /// <summary>This document with <paramref name="who"/> in no queue: a wait that ended without taking its lease.</summary>
    public LeasesDocument Leave(string who) => this with
    {
        Leases = Leases.ToDictionary(l => l.Key, l => l.Value.Queue.Any(e => e.Who == who)
            ? l.Value with { Queue = l.Value.Queue.Where(e => e.Who != who).ToList() }
            : l.Value),
    };

    /// <summary>Who holds lease <paramref name="name"/> at <paramref name="now"/>, or null when it is free (no holder, or its time is up).</summary>
    public string? HolderOf(string name, long now) =>
        Leases.GetValueOrDefault(name) is { Holder: { } holder } lease && lease.Until > now ? holder : null;

    /// <summary>When the next lease held at <paramref name="now"/> runs out, or null when none is held.</summary>
    public long? NextEnd(long now) => Leases.Values.Where(l => l.Holder is not null && l.Until > now).Select(l => (long?)l.Until).Min();

    LeasesDocument With(string name, Lease lease) =>
        this with { Leases = new Dictionary<string, Lease>(Leases) { [name] = lease } };

    static bool Met(double minFree, double? freeGb) => minFree <= 0 || freeGb >= minFree;

    /// <summary>A lease's name: 1 to <see cref="MaxName"/> ASCII letters, digits, <c>.</c>, <c>-</c> or <c>_</c>.</summary>
    public static bool IsName(string? name) =>
        name is { Length: > 0 and <= MaxName } && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

    static string Clock(long at) =>
        DateTimeOffset.FromUnixTimeMilliseconds(at).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The stored value read leniently: never written yet is empty; unreadable is never overwritten.</summary>
    public static LeasesDocument Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return Empty;
        try
        {
            var read = value.Deserialize(LeasesJsonContext.Default.LeasesDocument) ?? Empty;
            // The generator writes null over a default the JSON omits: a lease with no queue gets an empty one.
            return read with
            {
                Leases = (read.Leases ?? new Dictionary<string, Lease>())
                    .Where(l => IsName(l.Key) && l.Value is not null)
                    .ToDictionary(l => l.Key, l => l.Value with { Queue = (l.Value.Queue ?? []).Where(e => e is { Who.Length: > 0 }).ToList() }),
            };
        }
        catch (JsonException)
        {
            return Empty with { V = int.MaxValue };
        }
    }

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, LeasesJsonContext.Default.LeasesDocument);
}

/// <summary>A lease edit's outcome: the next document, whether the lease was taken (and until when), and why not.</summary>
public sealed record LeaseChange(LeasesDocument? Next, long? Until, string? Refused)
{
    public static LeaseChange To(LeasesDocument next) => new(next, null, null);
    public static LeaseChange Took(LeasesDocument next, long until) => new(next, until, null);
    public static LeaseChange Waits(LeasesDocument next, string why) => new(next, null, why);
    public static LeaseChange No(string why) => new(null, null, why);
}

/// <summary>One lease: its holder (a terminal's address), since and until when, and who waits for it, in order.</summary>
public sealed record Lease
{
    [JsonPropertyName("holder")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Holder { get; init; }

    /// <summary>When its holder took it, Unix milliseconds.</summary>
    [JsonPropertyName("at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long At { get; init; }

    /// <summary>When it runs out, Unix milliseconds; 0 when it has no holder.</summary>
    [JsonPropertyName("until")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Until { get; init; }

    /// <summary>The terminals waiting for it, first come first.</summary>
    [JsonPropertyName("queue")]
    public IReadOnlyList<LeaseWait> Queue { get; init; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A terminal waiting for a lease: who, since when, and the free memory it needs in GB (0: none).</summary>
public sealed record LeaseWait
{
    [JsonPropertyName("who")]
    public string Who { get; init; } = "";

    [JsonPropertyName("at")]
    public long At { get; init; }

    [JsonPropertyName("min_free")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double MinFree { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSerializable(typeof(LeasesDocument))]
internal sealed partial class LeasesJsonContext : JsonSerializerContext;
